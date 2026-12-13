<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { resolveApiMode } from '@/shared/api/MdmsApi';
import { can } from '@/shared/auth/capabilities';
import { LOCALE_CODES, LOCALE_LABELS, type LocaleCode } from '@/shared/i18n';
import { NAV_GROUPS } from '@/router/navigation';
import { BUSINESS_DATE, exceptions, imdRows } from '@/shared/static/fixtures';

const MOBILE_MQ = '(max-width: 900px)';
const STORAGE_KEY = 'mdms.navCollapsed';

const { t, locale } = useI18n();
const route = useRoute();
const router = useRouter();
const session = useSessionStore();
const apiMode = resolveApiMode();
const feedOn = ref(false);
const searchQ = ref('');

const chromeEl = ref<HTMLElement | null>(null);
const isMobile = ref(false);
/** Desktop: sidebar collapsed into the edge. */
const navCollapsed = ref(false);
/** Mobile: off-canvas drawer open. */
const drawerOpen = ref(false);

const exceptionBadge = computed(
  () => exceptions.filter((e) => ['Open', 'Assigned', 'In Progress'].includes(e.st)).length,
);
const ingestionBadge = computed(() => imdRows.filter((m) => m.st === 'Error').length);

const filteredGroups = computed(() =>
  NAV_GROUPS.map((g) => ({
    ...g,
    items: g.items.filter((item) => can(session.permissions, item.permission)),
  })).filter((g) => g.items.length > 0),
);

const navExpanded = computed(() => (isMobile.value ? drawerOpen.value : !navCollapsed.value));

const navToggleLabel = computed(() =>
  navExpanded.value ? t('app.closeNav') : t('app.openNav'),
);

let mq: MediaQueryList | undefined;
let chromeRo: ResizeObserver | undefined;

function applyChromeHeight(): void {
  const h = chromeEl.value?.offsetHeight ?? 58;
  document.documentElement.style.setProperty('--shell-top', `${h}px`);
}

function onMqChange(): void {
  const mobile = mq?.matches ?? false;
  isMobile.value = mobile;
  if (mobile) {
    drawerOpen.value = false;
  } else {
    drawerOpen.value = false;
  }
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

function closeDrawer(): void {
  drawerOpen.value = false;
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'Escape' && drawerOpen.value) {
    drawerOpen.value = false;
  }
}

watch(
  () => route.fullPath,
  () => {
    drawerOpen.value = false;
  },
);

watch(drawerOpen, (open) => {
  document.body.classList.toggle('nav-drawer-open', open && isMobile.value);
});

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
});

onUnmounted(() => {
  mq?.removeEventListener('change', onMqChange);
  chromeRo?.disconnect();
  window.removeEventListener('keydown', onKeydown);
  document.body.classList.remove('nav-drawer-open');
  document.documentElement.style.removeProperty('--shell-top');
});

async function onLocaleChange(event: Event): Promise<void> {
  const value = (event.target as HTMLSelectElement).value as LocaleCode;
  locale.value = value;
  await session.setLocale(getApi(), value);
}

async function onSignOut(): Promise<void> {
  await session.signOut(getApi());
  await router.push({ name: 'sign-in' });
}

function onSearch(): void {
  void router.push({ path: '/search', query: searchQ.value ? { q: searchQ.value } : {} });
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
    <div v-if="apiMode === 'mock'" class="mock-banner" role="status">
      {{ t('app.mockBanner') }}
    </div>

    <header class="top">
      <div class="tab" aria-hidden="true" />
      <button
        type="button"
        class="menu"
        :aria-label="navToggleLabel"
        :aria-expanded="navExpanded"
        aria-controls="nav"
        @click="toggleNav"
      >
        <span class="menu-icon" aria-hidden="true">{{ navExpanded ? '✕' : '☰' }}</span>
      </button>
      <div class="brand">
        <b>Nour Utilities MDMS</b>
        <span>Simulator · electricity &amp; water · HES excluded</span>
      </div>
      <form class="gsearch" role="search" @submit.prevent="onSearch">
        <input
          v-model="searchQ"
          type="search"
          placeholder="Search meter, service point, account, exception…"
          autocomplete="off"
        />
      </form>
      <div class="bdate">
        Business date <b>{{ BUSINESS_DATE }}</b>
      </div>
      <button
        type="button"
        class="pill"
        :class="{ on: feedOn }"
        @click="feedOn = !feedOn"
      >
        <i /><span class="lbl">Live feed</span>
        <span>{{ feedOn ? 'on' : 'off' }}</span>
      </button>
      <select
        id="who"
        :value="locale"
        :aria-label="t('app.locale')"
        @change="onLocaleChange"
      >
        <option v-for="code in LOCALE_CODES" :key="code" :value="code">
          {{ LOCALE_LABELS[code] }} — {{ session.user?.roles?.[0] ?? 'AUD' }}
        </option>
      </select>
      <details class="user-menu">
        <summary :aria-label="t('app.userMenu')">
          {{ session.user?.displayName ?? session.user?.username }}
        </summary>
        <div>
          <div class="sm mut" style="margin-bottom: 8px">{{ session.timeZone }}</div>
          <RouterLink to="/profile">{{ t('nav.profile') }}</RouterLink>
          <button type="button" class="btn sm" @click="onSignOut">
            {{ t('app.signOut') }}
          </button>
        </div>
      </details>
    </header>
  </div>

  <div class="shell" :class="{ 'nav-collapsed': !isMobile && navCollapsed }">
    <button
      v-if="isMobile && drawerOpen"
      type="button"
      class="nav-backdrop"
      :aria-label="t('app.closeNav')"
      @click="closeDrawer"
    />
    <nav
      id="nav"
      :class="{ open: isMobile && drawerOpen }"
      aria-label="Modules"
      :aria-hidden="!navExpanded ? true : undefined"
    >
      <template v-for="group in filteredGroups" :key="group.label">
        <h4>{{ group.label }}</h4>
        <RouterLink
          v-for="item in group.items"
          :key="item.to"
          :to="item.to"
          :class="{ on: route.path === item.to || route.path.startsWith(item.to + '/') }"
          :tabindex="navExpanded ? undefined : -1"
        >
          <span>{{ item.label }}</span>
          <em v-if="item.badge && badgeCount(item.badge) > 0">{{ badgeCount(item.badge) }}</em>
        </RouterLink>
      </template>
    </nav>
    <main id="main" tabindex="-1">
      <RouterView />
    </main>
  </div>
</template>
