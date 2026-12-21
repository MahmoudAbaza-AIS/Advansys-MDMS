<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import type { EChartsOption } from 'echarts';
import { useSessionStore } from '@/features/auth/stores/session';
import { findDevice } from '@/features/master-data/lookups';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import type { EstimationMethod, MeasurementDetail } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import EChart from '@/shared/components/EChart.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { openException, openMeter } from '@/shared/dialogs/openDetail';
import { addDays, formatDate, formatInstant, formatNumber, formatTime, todayIn } from '@/shared/formatting/format';
import { cssVar, QUALITY_TOKEN, statusTone, type QualityFlag } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** Prototype measurement editor (index.html 728-744). Key = "mcId|yyyy-MM-dd". */
const props = defineProps<{ entryKey: string }>();
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const api = getApi();
const [mcText, initialDate] = props.entryKey.split('|');
const mcId = ref(Number(mcText));
const date = ref(initialDate ?? todayIn(session.timeZone));
const editing = ref(false);
const edits = ref<Record<number, string>>({});
const reason = ref('');
const method = ref<EstimationMethod>('INTERP');
const busy = ref(false);
const canEdit = computed(() => can(session.permissions, 'meas.edit'));
const today = todayIn(session.timeZone);

interface Loaded {
  detail: MeasurementDetail | null;
  channels: { id: number; channelCode: string }[];
  previousRegister: number | null;
}

const res = useAsync<Loaded>(async (signal) => {
  let detail: MeasurementDetail | null = null;
  try {
    detail = await api.getMeasurement(mcId.value, date.value, signal);
  } catch (e) {
    if (!(e instanceof ApiError && e.kind === 'not_found')) throw e;
  }
  const meterNo = detail?.day.meterNo ?? null;
  const dev = meterNo ? await findDevice(meterNo, signal) : null;
  const channels = dev ? (await api.getDevice(dev.id, signal)).channels.map((c) => ({ id: c.id, channelCode: c.channelCode })) : [];
  let previousRegister: number | null = null;
  if (detail?.register) {
    try {
      previousRegister = (await api.getMeasurement(mcId.value, addDays(date.value, -1), signal)).register?.value ?? null;
    } catch {
      previousRegister = null;
    }
  }
  dialogs.setTitle(detail ? `${detail.day.meterNo} · ${detail.day.channelCode} · ${formatDate(date.value, locale.value)}` : formatDate(date.value, locale.value));
  return { detail, channels, previousRegister };
});

const d = computed(() => res.data.value?.detail ?? null);
const isInterval = computed(() => d.value?.day.channelKind === 'I');

/** Original values per interval start from the change history (first change keeps the received value). */
const originals = computed(() => {
  const map = new Map<string, number | null>();
  for (const h of [...(d.value?.history ?? [])].sort((a, b) => a.changedAtUtc.localeCompare(b.changedAtUtc))) {
    if (!map.has(h.intervalStartUtc)) map.set(h.intervalStartUtc, h.oldValue);
  }
  return map;
});

const chart = computed<EChartsOption>(() => {
  const pts = d.value?.intervals ?? [];
  return {
    xAxis: { type: 'category', data: pts.map((p) => formatTime(p.startUtc, locale.value, session.timeZone).slice(0, 5)), axisLabel: { fontSize: 10 } },
    yAxis: { type: 'value', name: d.value?.day.uomCode ?? '', splitLine: { lineStyle: { opacity: 0.25 } } },
    series: [
      {
        type: 'bar',
        data: pts.map((p) => ({ value: p.value, itemStyle: { color: cssVar(QUALITY_TOKEN[(p.quality as QualityFlag) in QUALITY_TOKEN ? (p.quality as QualityFlag) : 'V']) } })),
      },
    ],
  };
});

function go(days: number): void {
  date.value = addDays(date.value, days);
  editing.value = false;
  void res.load();
}

function switchChannel(id: number): void {
  mcId.value = id;
  editing.value = false;
  void res.load();
}

async function act(fn: () => Promise<number>, message: (v: number) => string): Promise<void> {
  busy.value = true;
  try {
    const v = await fn();
    notify.ok(message(v));
    editing.value = false;
    edits.value = {};
    reason.value = '';
    await res.load();
  } catch (e) {
    notify.error(e);
  } finally {
    busy.value = false;
  }
}

function startEdit(): void {
  edits.value = Object.fromEntries((d.value?.intervals ?? []).map((p) => [p.seq, p.value === null ? '' : String(p.value)]));
  editing.value = true;
}

async function saveEdit(): Promise<void> {
  if (!d.value) return;
  if (!reason.value.trim()) return notify.warn(t('measDlg.reasonRequired'));
  const changed = d.value.intervals
    .filter((p) => (edits.value[p.seq] ?? '') !== (p.value === null ? '' : String(p.value)))
    .map((p) => ({ seq: p.seq, value: edits.value[p.seq]?.trim() === '' ? null : Number(edits.value[p.seq]) }));
  if (changed.length === 0) return notify.warn(t('measDlg.noChanges'));
  const day = d.value.day;
  await act(() => api.editIntervals(mcId.value, date.value, day.versionNo, changed, reason.value.trim()), (v) => t('measDlg.saved', { v }));
}

async function estimate(): Promise<void> {
  if (!d.value) return;
  if (!reason.value.trim()) return notify.warn(t('measDlg.reasonRequired'));
  const day = d.value.day;
  await act(() => api.estimateIntervals(mcId.value, date.value, day.versionNo, reason.value.trim(), method.value), (v) => t('measDlg.estimated', { v }));
}

async function accept(): Promise<void> {
  if (!d.value) return;
  const day = d.value.day;
  await act(() => api.acceptDay(mcId.value, date.value, day.versionNo, reason.value.trim() || null), () => t('measDlg.accepted'));
}

async function reject(): Promise<void> {
  if (!d.value) return;
  if (!reason.value.trim()) return notify.warn(t('measDlg.reasonRequired'));
  const day = d.value.day;
  await act(() => api.rejectDay(mcId.value, date.value, day.versionNo, reason.value.trim()), () => t('measDlg.rejected'));
}

const advance = computed(() => {
  const r = d.value?.register;
  const prev = res.data.value?.previousRegister ?? null;
  return r?.value !== null && r?.value !== undefined && prev !== null ? r.value - prev : null;
});
</script>

<template>
  <AsyncState v-if="res.loading.value && !res.data.value" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-if="res.data.value" class="grid" data-testid="measurement-dialog">
    <div class="row wrap" style="gap: 8px; align-items: center">
      <button type="button" class="btn sm" @click="go(-1)">‹ {{ t('measDlg.prev') }}</button>
      <b>{{ formatDate(date, locale) }}</b>
      <button type="button" class="btn sm" :disabled="date >= today" @click="go(1)">{{ t('measDlg.next') }} ›</button>
      <span v-if="res.data.value.channels.length" class="sm mut" style="margin-inline-start: 12px">{{ t('measDlg.channels') }}:</span>
      <button v-for="c in res.data.value.channels" :key="c.id" type="button" class="btn sm" :class="{ pri: c.id === mcId }" @click="switchChannel(c.id)">{{ c.channelCode }}</button>
    </div>

    <p v-if="!d" class="mut">{{ t('measDlg.missingDay') }}</p>
    <template v-else>
      <dl class="facts">
        <div><dt>{{ t('field.meterNo') }}</dt><dd><button type="button" class="linkbtn" @click="openMeter(router, d.day.meterNo)">{{ d.day.meterNo }}</button></dd></div>
        <div><dt>{{ t('meas.columns.channel') }}</dt><dd>{{ d.day.channelCode }} ({{ d.day.uomCode }})</dd></div>
        <div><dt>{{ t('field.status') }}</dt><dd><span class="chip" :class="statusTone(d.day.status)" data-testid="day-status">{{ t(`statusLabel.${d.day.status}`, d.day.status) }}</span></dd></div>
        <div><dt>{{ t('meas.columns.version') }}</dt><dd>v{{ d.day.versionNo }}</dd></div>
        <div><dt>{{ t('meas.columns.value') }}</dt><dd>{{ formatNumber(d.day.totalValue, locale, 3) }} {{ d.day.uomCode }}</dd></div>
        <div><dt>{{ t('meas.columns.quality') }}</dt><dd class="sm">E {{ d.day.estimatedCount }} · D {{ d.day.editedCount }} · R {{ d.day.rejectedCount }} · P {{ d.day.missingCount }}</dd></div>
      </dl>

      <section v-if="isInterval">
        <h3>{{ t('measDlg.chart') }}</h3>
        <EChart :option="chart" :label="t('measDlg.chart')" height="200px" />
      </section>

      <section v-if="canEdit" class="card" data-testid="meas-actions">
        <div class="fgrid">
          <label class="fld full">{{ t('measDlg.reason') }}<input v-model="reason" name="reason" /></label>
          <label v-if="isInterval" class="fld">
            {{ t('measDlg.method') }}
            <select v-model="method" name="method">
              <option v-for="m in ['INTERP', 'HIST', 'PROFILE']" :key="m" :value="m">{{ t(`measDlg.methods.${m}`) }}</option>
            </select>
          </label>
        </div>
        <div class="row wrap" style="gap: 8px; margin-top: 8px">
          <template v-if="isInterval">
            <button v-if="!editing" type="button" class="btn" :disabled="busy" @click="startEdit">{{ t('measDlg.edit') }}</button>
            <button v-else type="button" class="btn pri" :disabled="busy" data-testid="save-correction" @click="saveEdit">{{ t('measDlg.save') }}</button>
            <button v-if="editing" type="button" class="btn" @click="editing = false">{{ t('measDlg.cancelEdit') }}</button>
            <button type="button" class="btn" :disabled="busy || editing" data-testid="estimate" @click="estimate">{{ t('measDlg.estimate') }}</button>
          </template>
          <button v-if="d.day.status === 'PENDING'" type="button" class="btn" :disabled="busy || editing" data-testid="accept" @click="accept">{{ t('measDlg.accept') }}</button>
          <button v-if="d.day.status !== 'REJECTED'" type="button" class="btn red" :disabled="busy || editing" data-testid="reject" @click="reject">{{ t('measDlg.reject') }}</button>
        </div>
      </section>

      <section v-if="d.register" class="card">
        <h3>{{ t('measDlg.register') }}</h3>
        <dl class="facts">
          <div><dt>{{ t('measDlg.register') }}</dt><dd>{{ formatNumber(d.register.value, locale, 3) }} {{ d.day.uomCode }}</dd></div>
          <div><dt>{{ t('measDlg.previous') }}</dt><dd>{{ formatNumber(res.data.value.previousRegister, locale, 3) }}</dd></div>
          <div><dt>{{ t('measDlg.advance') }}</dt><dd>{{ formatNumber(advance, locale, 3) }}</dd></div>
          <div v-if="d.register.originalValue !== null && d.register.originalValue !== d.register.value"><dt>{{ t('measDlg.original') }}</dt><dd>{{ formatNumber(d.register.originalValue, locale, 3) }}</dd></div>
        </dl>
        <p v-if="d.register.isRollover" class="note">{{ t('measDlg.rollover') }}</p>
      </section>

      <section v-if="isInterval">
        <h3>{{ t('measDlg.values') }}</h3>
        <div class="scroll" style="max-height: 360px">
          <table class="sm">
            <thead><tr><th>#</th><th>{{ t('measDlg.time') }}</th><th>{{ t('meas.columns.value') }}</th><th>{{ t('meas.columns.quality') }}</th><th>{{ t('measDlg.original') }}</th></tr></thead>
            <tbody>
              <tr v-for="p in d.intervals" :key="p.seq">
                <td>{{ p.seq }}</td>
                <td class="mono">{{ formatTime(p.startUtc, locale, session.timeZone).slice(0, 5) }}</td>
                <td>
                  <input v-if="editing" v-model="edits[p.seq]" inputmode="decimal" :aria-label="`${t('meas.columns.value')} ${p.seq}`" style="width: 7em" />
                  <span v-else>{{ p.value === null ? t('common.none') : formatNumber(p.value, locale, 4) }}</span>
                </td>
                <td><i class="q" :class="`q${p.quality}`" :title="t(`meter360.quality.${p.quality}`, p.quality)">{{ p.quality }}</i></td>
                <td class="mut">{{ originals.has(p.startUtc) ? formatNumber(originals.get(p.startUtc) ?? null, locale, 4) : '' }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section>
        <h3>{{ t('measDlg.history') }}</h3>
        <p v-if="!d.history.length" class="sm mut">{{ t('states.empty') }}</p>
        <div v-else class="scroll" style="max-height: 240px">
          <table class="sm">
            <tbody>
              <tr v-for="(h, i) in d.history" :key="i">
                <td>{{ formatInstant(h.changedAtUtc, locale, session.timeZone) }}</td><td>{{ t(`changeType.${h.changeType}`, h.changeType) }}</td><td>v{{ h.versionNo }}</td>
                <td class="mono">{{ formatTime(h.intervalStartUtc, locale, session.timeZone).slice(0, 5) }}</td>
                <td>{{ h.oldValue ?? '—' }} → {{ h.newValue ?? '—' }} ({{ h.oldQuality ?? '' }}→{{ h.newQuality ?? '' }})</td>
                <td>{{ h.estMethod ?? '' }}</td><td>{{ h.reason ?? '' }}</td><td>{{ h.changedBy }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section v-if="d.exceptions.length">
        <h3>{{ t('meter360.exceptions') }}</h3>
        <table class="sm">
          <tbody>
            <tr v-for="e in d.exceptions" :key="e.id" class="click" tabindex="0" @click="openException(router, e.exceptionNo)">
              <td class="mono"><bdi>{{ e.exceptionNo }}</bdi></td><td><span class="chip" :class="e.severity === 'ERROR' ? 'bad' : 'warn'">{{ e.ruleCode }}</span></td>
              <td>{{ t(`statusLabel.${e.status}`, e.status) }}</td><td>{{ e.message }}</td>
            </tr>
          </tbody>
        </table>
      </section>
    </template>
  </div>
</template>
