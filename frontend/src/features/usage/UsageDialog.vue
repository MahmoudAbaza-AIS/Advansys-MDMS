<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import type { EChartsOption } from 'echarts';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import type { DailyValue } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import EChart from '@/shared/components/EChart.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { openMeter, openServicePoint } from '@/shared/dialogs/openDetail';
import { findDevice, PRIMARY_CHANNEL } from '@/features/master-data/lookups';
import { addDays, formatDate, formatInstant, formatNumber } from '@/shared/formatting/format';
import { cssVar, statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/**
 * Prototype usage transaction dialog (index.html 815-823) on GET /usage/{id}. Key = transaction id, or the
 * transaction number (search results), which is resolved through GET /usage?q=.
 */
const props = defineProps<{ entryKey: string }>();
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const notify = useNotify();
const api = getApi();
const busy = ref(false);

async function resolveId(signal: AbortSignal): Promise<number> {
  if (/^\d+$/.test(props.entryKey)) return Number(props.entryKey);
  const page = await api.listUsage({ q: props.entryKey, size: 20 }, signal);
  const hit = page.items.find((u) => u.txnNo === props.entryKey);
  if (!hit) throw new ApiError({ kind: 'not_found', message: t('usageDlg.notFound', { no: props.entryKey }), status: 404 });
  return hit.id;
}

const res = useAsync(async (signal) => {
  const id = await resolveId(signal);
  const detail = await api.getUsage(id, signal);
  // Daily chart from the daily totals of each meter installed during the period (effective dating).
  let daily: { date: string; value: number | null; status: string }[] | null = null;
  if (can(session.permissions, 'meas.view') && can(session.permissions, 'md.view') && detail.devices.length) {
    const totals = new Map<string, { value: number; status: string }>();
    for (const dev of detail.devices) {
      const d = await findDevice(dev.meterNo, signal);
      if (!d) continue;
      const info = await api.getDevice(d.id, signal);
      const ch = info.channels.find((c) => c.channelCode === PRIMARY_CHANNEL[detail.txn.serviceType] && c.isActive);
      if (!ch) continue;
      const from = dev.fromDate > detail.txn.periodStart ? dev.fromDate : detail.txn.periodStart;
      const to = dev.toDate < detail.txn.periodEnd ? dev.toDate : detail.txn.periodEnd;
      if (to < from) continue;
      const values: DailyValue[] = await api.getDaily(ch.id, from, to, signal);
      for (const v of values) {
        if (v.totalValue === null) {
          if (!totals.has(v.readDate)) totals.set(v.readDate, { value: Number.NaN, status: v.status });
          continue;
        }
        const prev = totals.get(v.readDate);
        totals.set(v.readDate, { value: (prev && !Number.isNaN(prev.value) ? prev.value : 0) + v.totalValue, status: v.status });
      }
    }
    daily = [];
    for (let d = detail.txn.periodStart; d <= detail.txn.periodEnd; d = addDays(d, 1)) {
      const v = totals.get(d);
      daily.push({ date: d, value: v && !Number.isNaN(v.value) ? Math.round(v.value * 1000) / 1000 : null, status: v?.status ?? 'MISSING' });
    }
  }
  const payload = await api.getUsagePayload(id, signal).catch(() => null);
  return { detail, daily, payload };
});

const d = computed(() => res.data.value);
const txn = computed(() => d.value?.detail.txn ?? null);
const unit = computed(() => (txn.value?.serviceType === 'W' ? 'm³' : 'kWh'));

const canSend = computed(() => can(session.permissions, 'out.send'));
const canRun = computed(() => can(session.permissions, 'usage.run'));
const retryable = computed(() => (d.value?.detail.deliveries ?? []).filter((o) => o.status === 'FAILED' || o.status === 'DEAD'));

const chart = computed<EChartsOption>(() => {
  const rows = d.value?.daily ?? [];
  const color = cssVar(txn.value?.serviceType === 'W' ? '--wa' : '--el');
  return {
    xAxis: { type: 'category', data: rows.map((r) => formatDate(r.date, locale.value, 'short')), axisLabel: { fontSize: 10 } },
    yAxis: { type: 'value', splitLine: { lineStyle: { opacity: 0.25 } } },
    series: [{ type: 'bar', name: `${t('usageDlg.daily')} (${unit.value})`, itemStyle: { color }, data: rows.map((r) => r.value) }],
  };
});

/** Proposed payload (Q-06) assembled from the stored transaction when GET /usage/{id}/payload is not available. */
const payloadText = computed(() => {
  const x = d.value;
  if (!x) return '';
  if (x.payload !== null && x.payload !== undefined) {
    if (typeof x.payload === 'string') return x.payload;
    // GET /usage/{id}/payload wraps the billing JSON: { usageTxnId, txnNo, status, stored, contract, payload }.
    const wrapped = x.payload as { payload?: unknown; stored?: boolean; contract?: string };
    const body = wrapped && typeof wrapped === 'object' && 'payload' in wrapped && 'usageTxnId' in wrapped ? wrapped.payload : x.payload;
    return JSON.stringify(body, null, 2);
  }
  const tx = x.detail.txn;
  return JSON.stringify(
    {
      contract: 'advansys-mdms-determinants/0.1 (PROPOSED, Q-06)',
      transactionId: tx.txnNo,
      idempotencyKey: tx.idempotencyKey,
      servicePointId: tx.spNo,
      account: tx.accountNo,
      serviceType: tx.serviceType === 'E' ? 'ELECTRICITY' : 'WATER',
      periodStart: tx.periodStart,
      periodEnd: tx.periodEnd,
      version: tx.versionNo,
      determinants: x.detail.determinants.map((k) => ({ code: k.determinantCode, uom: k.uomCode, quantity: k.quantity, tou: k.touPeriodCode })),
      quality: { estimatedIntervals: tx.estimatedCount, editedIntervals: tx.editedCount, missingIntervals: tx.missingCount },
      meters: x.detail.devices.map((m) => m.meterNo),
      generatedAt: tx.calculatedAtUtc,
    },
    null,
    2,
  );
});

async function reload(): Promise<void> {
  await res.load();
}

async function send(): Promise<void> {
  if (!txn.value) return;
  busy.value = true;
  try {
    if (txn.value.status === 'CALCULATED') {
      await api.queueUsage(txn.value.id);
      notify.ok(t('usageDlg.queued'));
    } else {
      for (const o of retryable.value) await api.retryOutbox(o.id);
      notify.ok(t('usageDlg.retryQueued', { n: retryable.value.length }));
    }
    await reload();
  } catch (e) {
    notify.error(e);
    await reload();
  } finally {
    busy.value = false;
  }
}

async function recalculate(): Promise<void> {
  const tx = txn.value;
  if (!tx) return;
  busy.value = true;
  try {
    const r = await api.requestUsage({ spNo: tx.spNo, serviceType: null, periodStart: tx.periodStart, periodEnd: tx.periodEnd, autoQueue: false });
    notify.ok(t('usageDlg.recalcRequested', { no: r.requestNo }));
  } catch (e) {
    notify.error(e);
  } finally {
    busy.value = false;
  }
}

async function copyPayload(): Promise<void> {
  try {
    await navigator.clipboard.writeText(payloadText.value);
    notify.ok(t('common.copied'));
  } catch {
    notify.warn(t('usageDlg.copyFailed'));
  }
}
</script>

<template>
  <AsyncState v-if="res.loading.value && !d" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="res.error.value.kind === 'not_found' ? res.error.value.message : t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-if="d && txn" class="grid" data-testid="usage-dialog">
    <dl class="facts">
      <div><dt>{{ t('field.status') }}</dt><dd><span class="chip" :class="statusTone(txn.status)" data-testid="usage-status">{{ t(`statusLabel.${txn.status}`, txn.status) }}</span></dd></div>
      <div><dt>{{ t('field.spNo') }}</dt><dd><button type="button" class="linkbtn" @click="openServicePoint(router, txn.spNo)">{{ txn.spNo }}</button></dd></div>
      <div><dt>{{ t('field.accountNo') }}</dt><dd class="mono">{{ txn.accountNo ?? t('common.none') }}</dd></div>
      <div><dt>{{ t('usage.columns.period') }}</dt><dd>{{ formatDate(txn.periodStart, locale) }} → {{ formatDate(txn.periodEnd, locale) }}</dd></div>
      <div><dt>{{ t('usageDlg.meters') }}</dt><dd><template v-for="(m, i) in d.detail.devices" :key="m.meterNo + m.fromDate"><button type="button" class="linkbtn" @click="openMeter(router, m.meterNo)">{{ m.meterNo }}</button><span v-if="i < d.detail.devices.length - 1">, </span></template></dd></div>
      <div><dt>{{ t('usageDlg.idempotency') }}</dt><dd class="mono sm"><bdi>{{ txn.idempotencyKey }}</bdi></dd></div>
      <div><dt>{{ t('usage.columns.version') }}</dt><dd>v{{ txn.versionNo }}</dd></div>
      <div><dt>{{ t('usage.columns.calculated') }}</dt><dd>{{ formatInstant(txn.calculatedAtUtc, locale, session.timeZone) }} · {{ txn.calculatedBy }}</dd></div>
      <div><dt>{{ t('usageDlg.ack') }}</dt><dd class="mono">{{ d.detail.deliveries.find((o) => o.ackRef)?.ackRef ?? t('common.none') }}</dd></div>
    </dl>
    <p v-if="d.detail.devices.length > 1" class="note">{{ t('usageDlg.exchangeNote') }}</p>

    <div class="row wrap" style="gap: 8px">
      <button
        v-if="canSend"
        type="button"
        class="btn pri"
        data-testid="usage-send"
        :disabled="busy || !(txn.status === 'CALCULATED' || (txn.status === 'FAILED' && retryable.length))"
        @click="send"
      >
        {{ txn.status === 'FAILED' ? t('usageDlg.retry') : t('usageDlg.send') }}
      </button>
      <button v-if="canRun" type="button" class="btn" :disabled="busy" data-testid="usage-recalc" @click="recalculate">{{ t('usageDlg.recalculate') }}</button>
    </div>

    <div class="grid g2">
      <div>
        <h3>{{ t('usageDlg.determinants') }}</h3>
        <table class="sm" data-testid="usage-determinants">
          <thead><tr><th>{{ t('usageDlg.determinant') }}</th><th class="n">{{ t('usageDlg.quantity') }}</th><th>{{ t('usageDlg.unit') }}</th><th>{{ t('usageDlg.tou') }}</th></tr></thead>
          <tbody>
            <tr v-for="(k, i) in d.detail.determinants" :key="i">
              <td class="mono">{{ k.determinantCode }}</td>
              <td class="n">{{ formatNumber(k.quantity, locale, 3) }}</td>
              <td>{{ k.uomCode ?? '' }}</td>
              <td>{{ k.touPeriodCode ?? '' }}</td>
            </tr>
            <tr v-if="!d.detail.determinants.length"><td colspan="4" class="mut">{{ t('states.empty') }}</td></tr>
          </tbody>
        </table>
        <p class="sm mut">{{ t('usageDlg.qualityNote', { e: txn.estimatedCount, d: txn.editedCount, m: txn.missingCount }) }}</p>
      </div>
      <div>
        <h3>{{ t('usageDlg.daily') }} ({{ unit }})</h3>
        <EChart v-if="d.daily" :option="chart" :label="`${t('usageDlg.daily')} (${unit})`" :unit="unit" height="200px" />
        <p v-else class="sm mut">{{ t('usageDlg.dailyUnavailable') }}</p>
      </div>
    </div>

    <section v-if="d.detail.issues.length" data-testid="usage-issues">
      <h3>{{ t('usageDlg.issues', { n: d.detail.issues.length }) }}</h3>
      <ul class="sm">
        <li v-for="(i, n) in d.detail.issues" :key="n">
          <span v-if="i.issueDate">{{ formatDate(i.issueDate, locale) }}: </span><span class="mono">{{ i.issueCode }}</span> — {{ i.message }}
        </li>
      </ul>
    </section>

    <div class="grid g2" style="margin-top: 8px">
      <div>
        <h3>{{ t('usageDlg.payload') }} <span class="tbd">{{ d.payload == null ? t('usageDlg.proposed') : 'Q-06' }}</span></h3>
        <p v-if="d.payload == null" class="sm mut">{{ t('usageDlg.payloadDerived') }}</p>
        <pre id="usage-payload" class="mono note payload" data-testid="usage-payload">{{ payloadText }}</pre>
        <button type="button" class="btn sm" @click="copyPayload">{{ t('usageDlg.copyPayload') }}</button>
      </div>
      <div>
        <h3>{{ t('usageDlg.deliveryLog') }}</h3>
        <p v-if="!d.detail.deliveries.length" class="sm mut">{{ t('usageDlg.notSent') }}</p>
        <div v-else class="tl" data-testid="usage-deliveries">
          <div v-for="o in d.detail.deliveries" :key="o.id">
            <b><span class="chip" :class="statusTone(o.status)">{{ t(`statusLabel.${o.status}`, o.status) }}</span></b>
            <span v-if="o.ackRef"> · {{ o.ackRef }}</span>
            <span v-if="o.lastError" class="bad-t"> · {{ o.lastError }}</span>
            <br />
            <span class="mut">
              {{ formatInstant(o.ackedAtUtc ?? o.sentAtUtc ?? o.createdAtUtc, locale, session.timeZone) }} ·
              {{ t('billing.attempts') }}: {{ o.attemptCount }}
              <template v-if="o.nextAttemptUtc"> · {{ t('billing.nextRetry') }}: {{ formatInstant(o.nextAttemptUtc, locale, session.timeZone) }}</template>
            </span>
          </div>
        </div>
      </div>
    </div>
  </div>
</template>
