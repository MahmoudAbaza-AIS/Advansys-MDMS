<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { useSimFeed } from '@/features/hes-feed/simFeed';
import { getApi } from '@/shared/api/createApi';
import { resolveApiMode } from '@/shared/api/MdmsApi';
import { can } from '@/shared/auth/capabilities';
import { useAsync, usePolling } from '@/shared/composables/useAsync';
import DialogHost from '@/shared/dialogs/DialogHost.vue';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { formatDate, todayIn } from '@/shared/formatting/format';
import { LOCALE_CODES, LOCALE_LABELS, type LocaleCode } from '@/shared/i18n';
import { NAV_GROUPS } from '@/router/navigation';
import { useNotify } from '@/shared/ui/notify';

const MOBILE_MQ = '(max-width: 900px)';
const STORAGE_KEY = 'mdms.navCollapsed';

const { t, locale } = useI18n();
const route = useRoute();
const router = useRouter();
const session = useSessionStore();
const feed = useSimFeed();
const dialogs = useDialogs();
const notify = useNotify();
const apiMode = resolveApiMode();
const searchQ = ref('');

const chromeEl = ref<HTMLElement | null>(null);
const isMobile = ref(false);
const navCollapsed = ref(false);
const drawerOpen = ref(false);

/** Business date (Q-16 PROPOSED): today in the display time zone; D-1 is the collection day. */
const businessDate = computed(() => todayIn(session.timeZone));

// Live badges: open exceptions and IMD in error (prototype), refreshed every 30 s.
const canExc = computed(() => can(session.permissions, 'exc.view'));
const canIng = computed(() => can(session.permissions, 'ing.view'));
const excSummary = useAsync((s) => getApi().getExceptionSummary(s), { immediate: canExc.value });
const backlog = useAsync((s) => getApi().getBacklog(s), { immediate: canIng.value });
usePolling(() => canExc.value && excSummary.load(), 30_000);
usePolling(() => canIng.value && backlog.load(), 30_000);
const exceptionBadge = computed(() =>
  (excSummary.data.value?.byStatus ?? []).filter((s) => ['OPEN', 'ASSIGNED', 'IN_PROGRESS'].includes(s.status)).reduce((a, s) => a + s.count, 0),
);
const ingestionBadge = computed(() => backlog.data.value?.imdInError ?? 0);

const groups = computed(() =>
  NAV_GROUPS.map((g) => ({ ...g, items: g.items.filter((item) => can(session.permissions, item.permission)) })).filter((g) => g.items.length > 0),
);
const navExpanded = computed(() => (isMobile.value ? drawerOpen.value : !navCollapsed.value));
const navToggleLabel = computed(() => (navExpanded.value ? t('app.closeNav') : t('app.openNav')));

let mq: MediaQueryList | undefined;
let chromeRo: ResizeObserver | undefined;
let detachFeed: (() => void) | undefined;

function applyChromeHeight(): void {
  document.documentElement.style.setProperty('--shell-top', `${chromeEl.value?.offsetHeight ?? 58}px`);
}

function onMqChange(): void {
  isMobile.value = mq?.matches ?? false;
  drawerOpen.value = false;
}

function toggleNav(): void {
  if (isMobile.value) {
    drawerOpen.value = !drawerOpen.value;
    return;
  }
  navCollapsed.value = !navCollapsed.value;
  try {
    localStorage.setItem(STORAGE_KEY, navCollapsed.value ? '1' : '0');
  } catch {
    /* private mode */
  }
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'Escape' && drawerOpen.value && !dialogs.top) drawerOpen.value = false;
}

watch(() => route.fullPath, () => (drawerOpen.value = false));
watch(drawerOpen, (open) => document.body.classList.toggle('nav-drawer-open', open && isMobile.value));

onMounted(() => {
  try {
    navCollapsed.value = localStorage.getItem(STORAGE_KEY) === '1';
  } catch {
    navCollapsed.value = false;
  }
  mq = window.matchMedia(MOBILE_MQ);
  onMqChange();
  mq.addEventListener('change', onMqChange);
  applyChromeHeight();
  if (chromeEl.value) {
    chromeRo = new ResizeObserver(() => applyChromeHeight());
    chromeRo.observe(chromeEl.value);
  }
  window.addEventListener('keydown', onKeydown);
  detachFeed = feed.attach(false);
});

onUnmounted(() => {
  mq?.removeEventListener('change', onMqChange);
  chromeRo?.disconnect();
  window.removeEventListener('keydown', onKeydown);
  document.body.classList.remove('nav-drawer-open');
  document.documentElement.style.removeProperty('--shell-top');
  detachFeed?.();
});

async function onLocaleChange(event: Event): Promise<void> {
  await session.setLocale(getApi(), (event.target as HTMLSelectElement).value as LocaleCode);
}

async function onSignOut(): Promise<void> {
  const providerLogout = await session.signOut(getApi());
  dialogs.closeAll();
  if (providerLogout) window.location.assign(providerLogout);
  else await router.push({ name: 'sign-in' });
}

function onSearch(): void {
  void router.push({ path: '/search', query: searchQ.value ? { q: searchQ.value } : {} });
}

async function toggleFeed(): Promise<void> {
  try {
    await feed.toggle();
  } catch (e) {
    notify.error(e);
  }
}

function badgeCount(kind?: 'exceptions' | 'ingestion'): number {
  if (kind === 'exceptions') return exceptionBadge.value;
  if (kind === 'ingestion') return ingestionBadge.value;
  return 0;
}
</script>

<template>
  <a class="skip-link" href="#main">{{ t('app.skipToContent') }}</a>

  <div ref="chromeEl" class="chrome">
    <div v-if="apiMode === 'mock'" class="mock-banner" role="status">{{ t('app.mockBanner') }}</div>

    <header class="top">
      <div class="tab" aria-hidden="true" />
      <button type="button" class="menu" :aria-label="navToggleLabel" :aria-expanded="navExpanded" aria-controls="nav" @click="toggleNav">
        <span class="menu-icon" aria-hidden="true">{{ navExpanded ? '✕' : '☰' }}</span>
      </button>
      <div class="brand">
        <b>{{ t('app.name') }}</b>
        <span>{{ t('app.tagline') }}</span>
      </div>
      <form class="gsearch" role="search" @submit.prevent="onSearch">
        <input v-model="searchQ" type="search" :placeholder="t('app.searchPlaceholder')" :aria-label="t('nav.search')" autocomplete="off" />
      </form>
      <div class="bdate">
        {{ t('app.businessDate') }} <b data-testid="business-date">{{ formatDate(businessDate, locale) }}</b>
      </div>
      <button
        v-if="feed.enabled"
        type="button"
        class="pill"
        :class="{ on: feed.running }"
        :disabled="!feed.canControl || feed.busy"
        :title="feed.canControl ? undefined : t('app.notForRole')"
        data-testid="feed-pill"
        @click="toggleFeed"
      >
        <i /><span class="lbl">{{ t('app.feed') }}</span>
        <span>{{ feed.running ? t('app.feedOn', { rate: feed.settings?.ratePerSecond ?? 0 }) : t('app.feedOff') }}</span>
      </button>
      <select id="lang" :value="locale" :aria-label="t('app.locale')" @change="onLocaleChange">
        <option v-for="code in LOCALE_CODES" :key="code" :value="code">{{ LOCALE_LABELS[code] }}</option>
      </select>
      <details class="user-menu">
        <summary :aria-label="t('app.userMenu')" data-testid="user-menu">
          {{ session.user?.displayName ?? session.user?.username }}
          <span class="sm mut">· {{ session.user?.roles?.join(', ') }}</span>
        </summary>
        <div>
          <div class="sm mut" style="margin-bottom: 8px">{{ session.timeZone }}</div>
          <RouterLink to="/profile">{{ t('nav.profile') }}</RouterLink>
          <button type="button" class="btn sm" @click="onSignOut">{{ t('app.signOut') }}</button>
        </div>
      </details>
    </header>
  </div>

  <div class="shell" :class="{ 'nav-collapsed': !isMobile && navCollapsed }">
    <button v-if="isMobile && drawerOpen" type="button" class="nav-backdrop" :aria-label="t('app.closeNav')" @click="drawerOpen = false" />
    <nav id="nav" :class="{ open: isMobile && drawerOpen }" :aria-label="t('app.modules')" :aria-hidden="!navExpanded ? true : undefined">
      <template v-for="group in groups" :key="group.labelKey">
        <h4>{{ t(`nav.${group.labelKey}`) }}</h4>
        <RouterLink
          v-for="item in group.items"
          :key="item.to"
          :to="item.to"
          :class="{ on: route.path === item.to || route.path.startsWith(item.to + '/') }"
          :tabindex="navExpanded ? undefined : -1"
        >
          <span>{{ t(`nav.${item.labelKey}`) }}</span>
          <em v-if="item.badge && badgeCount(item.badge) > 0" :data-testid="`badge-${item.badge}`">{{ badgeCount(item.badge) }}</em>
        </RouterLink>
      </template>
    </nav>
    <main id="main" tabindex="-1">
      <RouterView />
    </main>
  </div>
  <DialogHost />
</template>
