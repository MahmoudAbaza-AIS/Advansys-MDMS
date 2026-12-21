<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute } from 'vue-router';
import { useConfirm } from 'primevue/useconfirm';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync, usePolling } from '@/shared/composables/useAsync';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { addDays, formatDate, formatInstant, todayIn } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';
import { queueAllCalculated, retryAllFailedDeliveries, type BulkResult } from '../bulk';

/** Prototype Usage & billing (index.html 803-823) on /usage/requests, /usage and /outbox. */
const STATUSES = ['CALCULATED', 'HELD', 'QUEUED', 'DELIVERED', 'FAILED', 'BLOCKED', 'SUPERSEDED'];
const { t, locale } = useI18n();
const route = useRoute();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const confirm = useConfirm();
const api = getApi();

const today = todayIn(session.timeZone);
const yesterday = addDays(today, -1);
const canRun = computed(() => can(session.permissions, 'usage.run'));
const canSend = computed(() => can(session.permissions, 'out.send'));
const canSettings = computed(() => can(session.permissions, 'admin.settings'));

// previous calendar month as the default period
const prevMonthEnd = (() => {
  const d = new Date(`${today.slice(0, 7)}-01T12:00:00Z`);
  return addDays(d.toISOString().slice(0, 10), -1);
})();
const spNo = ref(typeof route.query.spNo === 'string' ? route.query.spNo : '');
const scope = ref<'one' | 'E' | 'W' | 'all'>(spNo.value ? 'one' : 'all');
const periodStart = ref(`${prevMonthEnd.slice(0, 7)}-01`);
const periodEnd = ref(prevMonthEnd);
const autoQueue = ref(false);
const formError = ref('');
const submitting = ref(false);

const days = computed(() => {
  if (!periodStart.value || !periodEnd.value) return 0;
  return Math.round((Date.parse(`${periodEnd.value}T12:00:00Z`) - Date.parse(`${periodStart.value}T12:00:00Z`)) / 86_400_000) + 1;
});

const list = usePagedList((q, s) => api.listUsage({ ...q, spNo: q.spNo || undefined, status: q.status || undefined }, s), { q: '', status: '', spNo: '' });
const requests = usePagedList((q, s) => api.listUsageRequests(q, s), { q: '' });
const settings = useAsync((s) => api.listSettings(s), { immediate: canSettings.value });
const allowEstimated = computed(() => settings.data.value?.find((x) => x.settingKey === 'billing.allow_estimated')?.settingValue ?? null);

watch(() => dialogs.stack.length, (n) => n === 0 && list.load());
usePolling(() => {
  if (requests.rows.value.some((r) => ['NEW', 'PICKED', 'RUNNING'].includes(r.status))) {
    void requests.load();
    void list.load();
  }
}, 5_000);

const busy = ref(false);

function validate(): string {
  if (scope.value === 'one' && !spNo.value.trim()) return t('usage.calc.spRequired');
  if (!periodStart.value || !periodEnd.value) return t('usage.calc.periodRequired');
  if (periodEnd.value < periodStart.value) return t('usage.calc.endBeforeStart');
  if (days.value > 62) return t('usage.calc.tooLong', { n: days.value });
  if (periodEnd.value >= today) return t('usage.calc.beforeBusinessDate', { date: formatDate(today, locale.value) });
  return '';
}

async function calculate(): Promise<void> {
  formError.value = validate();
  if (formError.value) return;
  submitting.value = true;
  try {
    const single = scope.value === 'one';
    const r = await api.requestUsage({
      spNo: single ? spNo.value.trim() : null,
      serviceType: !single && (scope.value === 'E' || scope.value === 'W') ? scope.value : null,
      periodStart: periodStart.value,
      periodEnd: periodEnd.value,
      autoQueue: autoQueue.value,
    });
    notify.ok(t('usage.calc.requested', { no: r.requestNo }));
    await requests.load();
  } catch (e) {
    notify.error(e);
  } finally {
    submitting.value = false;
  }
}

function reportBulk(r: BulkResult, key: string): void {
  if (r.failed) notify.warn(t(key, { n: r.done }), t('usage.bulk.failed', { n: r.failed, detail: r.errors.slice(0, 3).join('; ') }));
  else if (r.done === 0) notify.info(t('usage.bulk.nothing'));
  else notify.ok(t(key, { n: r.done }));
}

function sendAll(): void {
  confirm.require({
    header: t('usage.sendAll'),
    message: t('usage.bulk.sendConfirm'),
    acceptLabel: t('common.confirm'),
    rejectLabel: t('common.cancel'),
    accept: async () => {
      busy.value = true;
      try {
        reportBulk(await queueAllCalculated(), 'usage.bulk.queued');
        await list.load();
      } catch (e) {
        notify.error(e);
      } finally {
        busy.value = false;
      }
    },
  });
}

function retryAll(): void {
  confirm.require({
    header: t('usage.retryAll'),
    message: t('usage.bulk.retryConfirm'),
    acceptLabel: t('common.confirm'),
    rejectLabel: t('common.cancel'),
    accept: async () => {
      busy.value = true;
      try {
        reportBulk(await retryAllFailedDeliveries(), 'usage.bulk.retried');
        await list.load();
      } catch (e) {
        notify.error(e);
      } finally {
        busy.value = false;
      }
    },
  });
}

function open(id: number, txnNo: string): void {
  dialogs.open('usage', String(id), txnNo);
}
</script>

<template>
  <PageHeader
    :title="t('usage.title')"
    :context="t('usage.subtitle')"
    :reqs="['FR-OUT-001', 'FR-OUT-002', 'FR-OUT-003']"
  />

  <div class="grid g2" style="margin-bottom: 16px">
    <div class="card">
      <h3>{{ t('usage.calc.title') }}</h3>
      <form class="fgrid" data-testid="usage-calc" @submit.prevent="calculate">
        <label class="fld">
          {{ t('field.spNo') }}
          <input v-model="spNo" name="sp" :placeholder="t('usage.calc.spPlaceholder')" autocomplete="off" :disabled="!canRun" />
        </label>
        <label class="fld">
          {{ t('usage.calc.scope') }}
          <select v-model="scope" name="scope" :disabled="!canRun">
            <option value="one">{{ t('usage.calc.scopeOne') }}</option>
            <option value="E">{{ t('usage.calc.scopeE') }}</option>
            <option value="W">{{ t('usage.calc.scopeW') }}</option>
            <option value="all">{{ t('usage.calc.scopeAll') }}</option>
          </select>
        </label>
        <label class="fld">{{ t('usage.calc.from') }}<input v-model="periodStart" name="from" type="date" :max="yesterday" :disabled="!canRun" /></label>
        <label class="fld">{{ t('usage.calc.to') }}<input v-model="periodEnd" name="to" type="date" :max="yesterday" :disabled="!canRun" /></label>
        <label class="row sm full" style="gap: 6px">
          <input v-model="autoQueue" type="checkbox" name="autoQueue" :disabled="!canRun || !canSend" />
          {{ t('usage.calc.autoQueue') }}
        </label>
        <div class="row full wrap" style="margin-top: 10px; gap: 10px">
          <button type="submit" class="btn pri" :disabled="!canRun || submitting" data-testid="usage-calculate">{{ t('usage.calc.submit') }}</button>
          <span class="sm mut">{{ t('usage.calc.hint') }}</span>
        </div>
        <p v-if="formError" class="full bad-t sm" role="alert" data-testid="usage-calc-error">{{ formError }}</p>
        <p v-if="!canRun" class="full sm mut">{{ t('usage.calc.noPermission') }}</p>
      </form>
    </div>

    <div class="card" data-testid="usage-settings">
      <h3>{{ t('usage.settings.title') }}</h3>
      <dl class="facts">
        <div>
          <dt>{{ t('usage.settings.peak') }}</dt>
          <dd>{{ t('usage.settings.peakValue') }}</dd>
        </div>
        <div>
          <dt>{{ t('usage.settings.allowEstimated') }}</dt>
          <dd v-if="allowEstimated !== null">{{ allowEstimated === 'true' ? t('common.yes') : t('common.no') }} <span class="sm mut">(billing.allow_estimated)</span></dd>
          <dd v-else class="sm mut">{{ t('usage.settings.allowEstimatedHidden') }}</dd>
        </div>
      </dl>
      <p class="sm mut">{{ t('usage.settings.peakNote') }}</p>
      <p class="sm mut">{{ t('usage.settings.failureNote') }}</p>
      <p class="sm mut">{{ t('usage.settings.determinants') }}</p>
      <RouterLink v-if="canSettings" class="btn sm" to="/admin/settings">{{ t('usage.settings.openSettings') }}</RouterLink>
    </div>
  </div>

  <section class="card" style="margin-bottom: 16px" data-testid="usage-requests">
    <h3>{{ t('usage.requests.title') }}</h3>
    <AsyncState v-if="requests.error.value" kind="error" :message="t(`errors.${requests.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="requests.load()" />
    <div v-else class="scroll">
      <table>
        <thead>
          <tr>
            <th>{{ t('usage.requests.no') }}</th><th>{{ t('usage.requests.scope') }}</th><th>{{ t('usage.columns.period') }}</th><th>{{ t('field.status') }}</th>
            <th class="n">{{ t('usage.requests.txns') }}</th><th class="n">{{ t('usage.requests.held') }}</th><th>{{ t('usage.requests.by') }}</th><th>{{ t('usage.requests.at') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in requests.rows.value.slice(0, 10)" :key="r.id">
            <td class="mono"><bdi>{{ r.requestNo }}</bdi></td>
            <td>{{ r.spNo ?? (r.serviceType ? t(`service.${r.serviceType}`) : t('usage.calc.scopeAll')) }}</td>
            <td class="nw sm">{{ formatDate(r.periodStart, locale) }} → {{ formatDate(r.periodEnd, locale) }}</td>
            <td><span class="chip" :class="statusTone(r.status)">{{ t(`statusLabel.${r.status}`, r.status) }}</span><span v-if="r.errorText" class="sm bad-t"> {{ r.errorText }}</span></td>
            <td class="n">{{ r.txnCount }}</td>
            <td class="n">{{ r.heldCount }}</td>
            <td>{{ r.requestedBy }}</td>
            <td class="sm nw">{{ formatInstant(r.requestedAtUtc, locale, session.timeZone) }}</td>
          </tr>
          <tr v-if="!requests.loading.value && !requests.rows.value.length"><td colspan="8" class="mut">{{ t('usage.requests.empty') }}</td></tr>
        </tbody>
      </table>
    </div>
  </section>

  <div class="filters">
    <input v-model="list.filters.q" type="search" :placeholder="t('usage.searchPlaceholder')" :aria-label="t('usage.searchPlaceholder')" />
    <select v-model="list.filters.status" :aria-label="t('field.status')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="s in STATUSES" :key="s" :value="s">{{ t(`statusLabel.${s}`, s) }}</option>
    </select>
    <button v-if="canSend" type="button" class="btn" :disabled="busy" data-testid="usage-send-all" @click="sendAll">{{ t('usage.sendAll') }}</button>
    <button v-if="canSend" type="button" class="btn" :disabled="busy" data-testid="usage-retry-all" @click="retryAll">{{ t('usage.retryAll') }}</button>
  </div>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :correlation-id="list.error.value.correlationId" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="usage-table">
      <thead>
        <tr>
          <th>{{ t('usage.columns.txn') }}</th><th>{{ t('field.spNo') }}</th><th>{{ t('field.serviceType') }}</th><th>{{ t('usage.columns.period') }}</th>
          <th>{{ t('usage.columns.version') }}</th><th>{{ t('usage.columns.quality') }}</th><th>{{ t('field.status') }}</th><th>{{ t('usage.columns.calculated') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="u in list.rows.value" :key="u.id" class="click" tabindex="0" @click="open(u.id, u.txnNo)" @keydown.enter="open(u.id, u.txnNo)">
          <td class="mono nw"><bdi>{{ u.txnNo }}</bdi></td>
          <td class="nw"><bdi>{{ u.spNo }}</bdi></td>
          <td><span class="chip" :class="u.serviceType === 'E' ? 'el' : 'wa'">{{ t(`service.${u.serviceType}`) }}</span></td>
          <td class="nw sm">{{ formatDate(u.periodStart, locale) }} → {{ formatDate(u.periodEnd, locale) }}</td>
          <td>v{{ u.versionNo }}</td>
          <td class="sm nw">E {{ u.estimatedCount }} · D {{ u.editedCount }} · P {{ u.missingCount }}</td>
          <td>
            <span class="chip" :class="statusTone(u.status)">{{ t(`statusLabel.${u.status}`, u.status) }}</span>
            <span v-if="u.issueCount" class="sm mut"> {{ t('usage.issues', { n: u.issueCount }) }}</span>
          </td>
          <td class="sm nw">{{ formatInstant(u.calculatedAtUtc, locale, session.timeZone) }}</td>
        </tr>
        <tr v-if="!list.loading.value && !list.rows.value.length"><td colspan="8" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
