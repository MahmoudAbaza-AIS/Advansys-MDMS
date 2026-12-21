<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import type { SearchHit, SearchResult } from '@/shared/api/types';
import { useSessionStore } from '@/features/auth/stores/session';
import AsyncState from '@/shared/components/AsyncState.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { hasDialog, useDialogs } from '@/shared/dialogs/dialogs';
import { formatDate } from '@/shared/formatting/format';

/** Prototype 360° search (index.html 858-869) on GET /api/v1/search. */
const { t, locale } = useI18n();
const route = useRoute();
const router = useRouter();
const session = useSessionStore();
const dialogs = useDialogs();
const q = ref(typeof route.query.q === 'string' ? route.query.q : '');
const result = ref<SearchResult | null>(null);
const loading = ref(false);
const error = ref<ApiError | null>(null);
let controller: AbortController | undefined;

const EXAMPLES = ['EM1000', 'SP-W-0000', 'EXC-', 'USG-'];

type GroupKey = 'meters' | 'servicePoints' | 'accounts' | 'exceptions' | 'imd' | 'usage' | 'messages';
const GROUPS: GroupKey[] = ['meters', 'servicePoints', 'accounts', 'exceptions', 'imd', 'usage', 'messages'];

/** Module list each kind falls back to when its detail dialog is not registered. */
const MODULE: Record<SearchHit['kind'], (h: SearchHit) => { path: string; query: Record<string, string> }> = {
  meter: (h) => ({ path: '/master/meters', query: { q: h.title } }),
  'service-point': (h) => ({ path: '/master/service-points', query: { q: h.title } }),
  account: (h) => ({ path: '/master/accounts', query: { q: h.title } }),
  exception: (h) => ({ path: '/exceptions', query: { q: h.title } }),
  imd: (h) => ({ path: '/ingestion', query: { tab: 'imd', q: h.title } }),
  usage: (h) => ({ path: '/usage', query: { q: h.title } }),
  message: (h) => ({ path: '/operations', query: { q: h.title } }),
};

const total = computed(() => (result.value ? GROUPS.reduce((n, g) => n + result.value![g].length, 0) : 0));

async function run(): Promise<void> {
  const text = q.value.trim();
  if (text.length < 2) {
    result.value = null;
    return;
  }
  controller?.abort();
  controller = new AbortController();
  loading.value = true;
  error.value = null;
  try {
    result.value = await getApi().search(text, 10, controller.signal);
  } catch (e) {
    if (!(e instanceof ApiError && e.kind === 'aborted')) error.value = e instanceof ApiError ? e : null;
  } finally {
    loading.value = false;
  }
}

function submit(): void {
  void router.replace({ query: q.value ? { q: q.value } : {} });
}

function example(text: string): void {
  q.value = text;
  submit();
}

function openHit(h: SearchHit): void {
  if (hasDialog(h.kind)) dialogs.open(h.kind, h.key, h.title);
  else void router.push(MODULE[h.kind](h));
}

watch(
  () => route.query.q,
  (v) => {
    q.value = typeof v === 'string' ? v : '';
    void run();
  },
  { immediate: true },
);
</script>

<template>
  <PageHeader :title="t('search.title')" :context="t('search.subtitle')" />

  <form class="card row wrap" role="search" style="gap: 10px; margin-bottom: 16px" @submit.prevent="submit">
    <input v-model="q" type="search" class="grow" :placeholder="t('search.placeholder')" :aria-label="t('search.title')" autofocus data-testid="search-input" />
    <button type="submit" class="btn pri">{{ t('search.submit') }}</button>
    <div class="sm mut full">
      {{ t('search.examples') }}:
      <button v-for="e in EXAMPLES" :key="e" type="button" class="linkbtn mono" @click="example(e)">{{ e }}</button>
    </div>
    <p v-if="!session.user?.piiVisible" class="sm mut full" style="margin: 0">{{ t('search.piiNote') }}</p>
  </form>

  <AsyncState v-if="loading" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="error" kind="error" :message="t(`errors.${error.kind}`)" :correlation-id="error.correlationId" :retry-label="t('errors.retry')" @retry="run" />
  <p v-else-if="q.trim().length > 0 && q.trim().length < 2" class="mut">{{ t('search.minChars') }}</p>
  <p v-else-if="result && total === 0" class="mut" data-testid="search-empty">{{ t('search.none', { q: result.query }) }}</p>

  <template v-if="result && !loading">
    <section v-for="g in GROUPS.filter((x) => result![x].length)" :key="g" class="card" style="margin-bottom: 14px" :data-testid="`search-group-${g}`">
      <h3>{{ t(`search.groups.${g}`) }} <span class="sm mut">({{ result[g].length }})</span></h3>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th>{{ t('search.columns.id') }}</th>
              <th>{{ t('search.columns.detail') }}</th>
              <th>{{ t('search.columns.status') }}</th>
              <th>{{ t('search.columns.date') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="h in result[g]" :key="h.kind + h.id" class="click" tabindex="0" @click="openHit(h)" @keydown.enter="openHit(h)">
              <td><bdi class="mono">{{ h.title }}</bdi></td>
              <td>{{ h.detail ?? t('common.none') }}</td>
              <td><span v-if="h.status" class="chip">{{ t(`statusLabel.${h.status}`, h.status) }}</span></td>
              <td>{{ h.date ? formatDate(h.date, locale) : '' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  </template>
</template>

<style scoped>
.grow {
  flex: 1 1 280px;
}
.full {
  flex-basis: 100%;
}
.linkbtn {
  background: none;
  border: 0;
  color: var(--brand);
  cursor: pointer;
  padding: 0 4px;
  text-decoration: underline;
}
</style>
