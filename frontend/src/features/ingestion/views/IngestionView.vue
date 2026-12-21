<script setup lang="ts">
import { computed, onMounted, ref, shallowRef, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import FeedPanel from '@/features/hes-feed/FeedPanel.vue';
import { getApi, getSimApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import { DEFECT_TYPES, type InjectResult } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync, usePolling } from '@/shared/composables/useAsync';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { addDays, formatDate, formatInstant, formatNumber, todayIn } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';
import { composeDraft, csvTemplate, jsonTemplate, parseUpload } from '../composeDraft';

/** Prototype Ingestion (index.html 679-715): live feed, upload file, compose message, initial measurement data. */
type Tab = 'live' | 'upload' | 'compose' | 'imd';
const TABS: Tab[] = ['live', 'upload', 'compose', 'imd'];
const { t, locale } = useI18n();
const route = useRoute();
const router = useRouter();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const api = getApi();
const sim = getSimApi();
const tab = ref<Tab>(TABS.includes(route.query.tab as Tab) ? (route.query.tab as Tab) : 'live');
watch(tab, (v) => void router.replace({ query: { ...route.query, tab: v } }));
const yesterday = addDays(todayIn(session.timeZone), -1);
const canReprocess = computed(() => can(session.permissions, 'ing.reprocess'));

// ---- live feed ----
const today = useAsync((s) => api.ingestionToday(s));
const log = useAsync((s) => api.listInterfaceMessages({ size: 40 }, s));
usePolling(() => tab.value === 'live' && (today.load(), log.load()), 10_000);
const count = (o: string) => today.data.value?.outcomes.find((x) => x.status === o)?.count ?? 0;

// ---- upload ----
const uploadText = ref('');
const uploadResults = shallowRef<InjectResult[] | null>(null);
async function pickFile(e: Event): Promise<void> {
  const f = (e.target as HTMLInputElement).files?.[0];
  if (f) uploadText.value = await f.text();
}
async function processUpload(): Promise<void> {
  try {
    const msgs = parseUpload(uploadText.value);
    uploadResults.value = await sim.inject(msgs);
    notify.info(`${uploadResults.value.filter((r) => r.outcome === 'Sent').length} / ${uploadResults.value.length}`);
  } catch (e) {
    if (!(e instanceof ApiError)) notify.warn(t('ing.upload.parseError', { error: e instanceof Error ? e.message : String(e) }));
    else notify.error(e);
  }
}
function template(kind: 'csv' | 'json'): void {
  uploadText.value = kind === 'csv' ? csvTemplate('EM100001', yesterday) : jsonTemplate('EM100001', yesterday);
}

// ---- compose ----
const composeMeter = ref('EM100001');
const composeDate = ref(yesterday);
const composeDefect = ref('none');
const composeJson = ref('');
const composeResult = shallowRef<InjectResult | null>(null);
onMounted(() => {
  if (composeDraft.value) {
    composeJson.value = JSON.stringify(composeDraft.value, null, 2);
    composeDraft.value = null;
  }
});
async function generate(): Promise<void> {
  try {
    const r = await sim.compose(composeMeter.value.trim(), composeDate.value, composeDefect.value === 'none' ? null : composeDefect.value);
    composeJson.value = JSON.stringify(r.message, null, 2);
    composeResult.value = null;
  } catch (e) {
    notify.error(e);
  }
}
async function sendComposed(): Promise<void> {
  let msg: unknown;
  try {
    msg = JSON.parse(composeJson.value);
  } catch {
    notify.warn(t('ing.compose.invalidJson'));
    return;
  }
  try {
    composeResult.value = (await sim.inject([msg]))[0] ?? null;
  } catch (e) {
    notify.error(e);
  }
}
async function copy(): Promise<void> {
  await navigator.clipboard?.writeText(composeJson.value);
  notify.ok(t('common.copied'));
}

// ---- IMD ----
const imd = usePagedList((q, s) => api.listImd(q, s), { q: '', status: '' });
const STATUSES = ['VALID', 'HELD', 'FAILED', 'DUPLICATE', 'RECEIVED'];
const statusCounts = useAsync(async (s) => Object.fromEntries(await Promise.all(STATUSES.map(async (st) => [st, (await api.listImd({ status: st, size: 1 }, s)).total] as const))));
watch(() => dialogs.stack.length, (n) => n === 0 && tab.value === 'imd' && (imd.load(), statusCounts.load()));
async function reprocessAll(): Promise<void> {
  try {
    const keys = await api.imdInError(null);
    if (!keys.length) return notify.info(t('ing.imd.none'));
    notify.ok(t('ing.imd.reprocessed', { n: await api.reprocess(keys, 'Reprocess all in error') }));
    await Promise.all([imd.load(), statusCounts.load(), today.load()]);
  } catch (e) {
    notify.error(e);
  }
}
</script>

<template>
  <PageHeader :title="t('ing.title')" :context="t('ing.subtitle')" />
  <div class="tabs" role="tablist">
    <button v-for="x in TABS" :key="x" type="button" role="tab" :aria-selected="tab === x" :class="{ on: tab === x }" :data-testid="`tab-${x}`" @click="tab = x">{{ t(`ing.tabs.${x}`) }}</button>
  </div>

  <!-- Live feed -->
  <section v-if="tab === 'live'" class="grid" data-testid="ing-live">
    <div class="grid g4">
      <div class="kpi ok"><div class="l">{{ t('ing.today.ACCEPTED') }}</div><div class="v">{{ formatNumber(count('ACCEPTED'), locale) }}</div></div>
      <div class="kpi r"><div class="l">{{ t('ing.today.REJECTED') }}</div><div class="v">{{ formatNumber(count('REJECTED'), locale) }}</div></div>
      <div class="kpi"><div class="l">{{ t('ing.today.DUPLICATE') }}</div><div class="v">{{ formatNumber(count('DUPLICATE'), locale) }}</div></div>
      <div class="kpi r"><div class="l">{{ t('ing.today.inError') }}</div><div class="v">{{ formatNumber(today.data.value?.imdInError ?? 0, locale) }}</div></div>
    </div>
    <div class="grid gw" style="align-items: start">
      <div class="card scroll">
        <h3>{{ t('ing.log') }}</h3>
        <table class="sm">
          <thead><tr><th>{{ t('ing.columns.time') }}</th><th>{{ t('ing.columns.interface') }}</th><th>{{ t('ing.columns.message') }}</th><th>{{ t('ing.columns.outcome') }}</th><th>{{ t('ing.columns.error') }}</th></tr></thead>
          <tbody>
            <tr v-for="m in log.data.value?.items ?? []" :key="m.id" class="click" tabindex="0" @click="m.messageRef && dialogs.open('message', m.messageRef, m.messageRef)">
              <td>{{ formatInstant(m.createdAtUtc, locale, session.timeZone) }}</td><td>{{ m.interfaceCode }}</td><td class="mono"><bdi>{{ m.messageRef }}</bdi></td>
              <td><span class="chip" :class="statusTone(m.outcome)">{{ t(`statusLabel.${m.outcome}`, m.outcome) }}</span></td><td>{{ m.errorText ?? '' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <FeedPanel :show-messages="false" />
    </div>
  </section>

  <!-- Upload -->
  <section v-else-if="tab === 'upload'" class="card" data-testid="ing-upload">
    <p class="sm mut">{{ t('ing.upload.hint') }}</p>
    <p v-if="!sim.enabled" class="bad-t sm">{{ t('ing.upload.noSim') }}</p>
    <div class="row wrap" style="gap: 8px; margin-bottom: 8px">
      <label class="fld">{{ t('ing.upload.file') }}<input type="file" accept=".csv,.json,.txt" @change="pickFile" /></label>
      <button type="button" class="btn sm" @click="template('csv')">{{ t('ing.upload.templateCsv') }}</button>
      <button type="button" class="btn sm" @click="template('json')">{{ t('ing.upload.templateJson') }}</button>
    </div>
    <label class="fld full">{{ t('ing.upload.paste') }}<textarea v-model="uploadText" rows="8" class="mono" data-testid="upload-text" /></label>
    <button type="button" class="btn pri" :disabled="!uploadText.trim() || !sim.enabled" data-testid="upload-process" @click="processUpload">{{ t('ing.upload.process') }}</button>
    <template v-if="uploadResults">
      <h3 style="margin-top: 14px">{{ t('ing.upload.result') }}</h3>
      <table class="sm" data-testid="upload-results">
        <tbody>
          <tr v-for="r in uploadResults" :key="r.index">
            <td>{{ r.index }}</td><td class="mono">{{ r.msgId ?? '' }}</td>
            <td><span class="chip" :class="r.outcome === 'Sent' ? 'ok' : 'bad'">{{ r.outcome === 'Sent' ? t('statusLabel.SENT') : t('statusLabel.REJECTED') }}</span></td>
            <td>{{ r.errors.join('; ') }}</td>
          </tr>
        </tbody>
      </table>
    </template>
  </section>

  <!-- Compose -->
  <section v-else-if="tab === 'compose'" class="card" data-testid="ing-compose">
    <p class="sm mut">{{ t('ing.compose.hint') }}</p>
    <div class="row wrap" style="gap: 10px; align-items: end">
      <label class="fld">{{ t('ing.compose.meter') }}<input v-model="composeMeter" name="meter" /></label>
      <label class="fld">{{ t('ing.compose.date') }}<input v-model="composeDate" type="date" name="date" /></label>
      <label class="fld">
        {{ t('ing.compose.defect') }}
        <select v-model="composeDefect" name="defect">
          <option value="none">{{ t('ing.compose.none') }}</option>
          <option v-for="d in DEFECT_TYPES" :key="d" :value="d">{{ t(`defects.${d}`) }}</option>
        </select>
      </label>
      <button type="button" class="btn" :disabled="!sim.enabled" data-testid="compose-generate" @click="generate">{{ t('ing.compose.generate') }}</button>
    </div>
    <label class="fld full" style="margin-top: 10px">{{ t('ing.compose.payload') }}<textarea v-model="composeJson" rows="12" class="mono" data-testid="compose-json" /></label>
    <div class="row" style="gap: 8px">
      <button type="button" class="btn pri" :disabled="!composeJson.trim() || !sim.enabled" data-testid="compose-send" @click="sendComposed">{{ t('ing.compose.send') }}</button>
      <button type="button" class="btn" :disabled="!composeJson" @click="copy">{{ t('ing.compose.copy') }}</button>
    </div>
    <p v-if="composeResult" style="margin-top: 10px" data-testid="compose-result">
      <span class="chip" :class="composeResult.outcome === 'Sent' ? 'ok' : 'bad'">{{ composeResult.outcome === 'Sent' ? t('statusLabel.SENT') : t('statusLabel.REJECTED') }}</span>
      <span class="mono sm"> {{ composeResult.msgId }}</span> {{ composeResult.errors.join('; ') }}
    </p>
  </section>

  <!-- IMD -->
  <section v-else data-testid="ing-imd">
    <div class="row wrap" style="gap: 8px; margin-bottom: 10px">
      <button v-for="st in STATUSES" :key="st" type="button" class="chip" :class="[statusTone(st), { on: imd.filters.status === st }]" @click="imd.filters.status = imd.filters.status === st ? '' : st">
        {{ t(`statusLabel.${st}`) }} {{ formatNumber(statusCounts.data.value?.[st] ?? null, locale) }}
      </button>
    </div>
    <div class="filters">
      <input v-model="imd.filters.q" type="search" :placeholder="t('list.text')" :aria-label="t('list.text')" />
      <button v-if="canReprocess" type="button" class="btn" data-testid="reprocess-all" @click="reprocessAll">{{ t('ing.imd.reprocessAll') }}</button>
    </div>
    <AsyncState v-if="imd.error.value" kind="error" :message="t(`errors.${imd.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="imd.load()" />
    <div v-else class="card scroll">
      <table data-testid="imd-table">
        <thead>
          <tr><th>{{ t('common.id') }}</th><th>{{ t('ing.imd.columns.received') }}</th><th>{{ t('ing.imd.columns.meter') }}</th><th>{{ t('ing.imd.columns.channel') }}</th><th>{{ t('ing.imd.columns.date') }}</th><th>{{ t('ing.imd.columns.status') }}</th><th>{{ t('ing.imd.columns.version') }}</th><th>{{ t('ing.imd.columns.error') }}</th></tr>
        </thead>
        <tbody>
          <tr v-for="r in imd.rows.value" :key="r.id" class="click" tabindex="0" @click="dialogs.open('imd', `${r.id}|${r.readDate}`, `IMD ${r.id}`)">
            <td class="mono">{{ r.id }}</td><td>{{ formatInstant(r.receivedAtUtc, locale, session.timeZone) }}</td><td class="mono"><bdi>{{ r.meterNo }}</bdi></td><td>{{ r.channelCode }}</td>
            <td>{{ formatDate(r.readDate, locale) }}</td><td><span class="chip" :class="statusTone(r.status)">{{ t(`statusLabel.${r.status}`, r.status) }}</span></td>
            <td>{{ r.measurementVersion ? `v${r.measurementVersion}` : '' }}</td><td>{{ r.errorText ?? '' }}</td>
          </tr>
          <tr v-if="!imd.loading.value && imd.rows.value.length === 0"><td colspan="8" class="mut">{{ t('states.noMatches') }}</td></tr>
        </tbody>
      </table>
      <ListPager :page="imd.page.value" :pages="imd.pages.value" :total="imd.total.value" :loading="imd.loading.value" @go="imd.go" />
    </div>
  </section>
</template>
