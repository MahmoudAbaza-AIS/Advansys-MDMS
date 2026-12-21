<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import type { EChartsOption } from 'echarts';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import type { EstimationMethod, ExceptionResolution } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import EChart from '@/shared/components/EChart.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { openDetail, openMeasurement, openMeter, openServicePoint } from '@/shared/dialogs/openDetail';
import { formatDate, formatInstant, formatTime } from '@/shared/formatting/format';
import { cssVar, QUALITY_TOKEN, statusTone, type QualityFlag } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** Prototype exception work panel (index.html 757-783). Key = exception number. */
const props = defineProps<{ entryKey: string }>();
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const notify = useNotify();
const api = getApi();
const resolution = ref<ExceptionResolution>('ESTIMATED');
const method = ref<EstimationMethod>('INTERP');
const note = ref('');
const assignee = ref('');
const busy = ref(false);

const res = useAsync(async (signal) => {
  const page = await api.listExceptions({ q: props.entryKey, size: 5 }, signal);
  const hit = page.items.find((e) => e.exceptionNo === props.entryKey);
  if (!hit) throw new ApiError({ kind: 'not_found', message: 'not found', status: 404 });
  const detail = await api.getException(hit.id, signal);
  const day = detail.exception.mcId && can(session.permissions, 'meas.view') ? await api.getMeasurement(detail.exception.mcId, detail.exception.readDate, signal).catch(() => null) : null;
  const assignees = can(session.permissions, 'exc.assign') ? await api.listAssignees(signal).catch(() => []) : [];
  return { detail, day, assignees };
});

const e = computed(() => res.data.value?.detail.exception ?? null);
const isOpen = computed(() => ['OPEN', 'ASSIGNED', 'IN_PROGRESS'].includes(e.value?.status ?? ''));
const held = computed(() => res.data.value?.day?.day.status === 'PENDING');
const canWork = computed(() => can(session.permissions, 'exc.work'));

/** Resolutions offered: data actions need a measurement day; reprocess needs ing.reprocess; "no change" is blocked while held. */
const resolutions = computed<ExceptionResolution[]>(() => {
  const list: ExceptionResolution[] = [];
  if (e.value?.mcId) list.push('ACCEPTED', 'ESTIMATED', 'EDITED', 'REJECTED');
  if (e.value?.imdId && can(session.permissions, 'ing.reprocess')) list.push('REPROCESSED');
  list.push('REJECTED_AT_SOURCE');
  if (!held.value) list.push('NO_ACTION');
  return list;
});

const chart = computed<EChartsOption>(() => {
  const pts = res.data.value?.day?.intervals ?? [];
  return {
    xAxis: { type: 'category', data: pts.map((p) => formatTime(p.startUtc, locale.value, session.timeZone).slice(0, 5)), axisLabel: { fontSize: 10 } },
    yAxis: { type: 'value', splitLine: { lineStyle: { opacity: 0.25 } } },
    series: [{ type: 'bar', data: pts.map((p) => ({ value: p.value, itemStyle: { color: cssVar(QUALITY_TOKEN[(p.quality as QualityFlag) in QUALITY_TOKEN ? (p.quality as QualityFlag) : 'V']) } })) }],
  };
});

async function act(action: 'START' | 'COMMENT' | 'RESOLVE' | 'WAIVE' | 'CLOSE' | 'REOPEN'): Promise<void> {
  const x = e.value;
  if (!x) return;
  const needsNote = action === 'COMMENT' || action === 'WAIVE' || (action === 'RESOLVE' && ['REJECTED', 'REJECTED_AT_SOURCE'].includes(resolution.value));
  if (needsNote && !note.value.trim()) return notify.warn(t('excDlg.noteRequired'));
  busy.value = true;
  try {
    // Estimation resolves through the measurement editor command (method choice), then the exception closes with ESTIMATED.
    if (action === 'RESOLVE' && resolution.value === 'ESTIMATED' && x.mcId && res.data.value?.day) {
      const day = res.data.value.day.day;
      if (day.missingCount > 0) await api.estimateIntervals(x.mcId, x.readDate, day.versionNo, `${x.exceptionNo}: ${note.value}`.trim(), method.value);
      const fresh = await api.getException(x.id);
      if (!['OPEN', 'ASSIGNED', 'IN_PROGRESS'].includes(fresh.exception.status)) {
        notify.ok(t('excDlg.done', { status: t(`statusLabel.${fresh.exception.status}`) }));
        await res.load();
        return;
      }
      const status = await api.exceptionAction(x.id, fresh.exception.rowVersion, 'RESOLVE', 'ESTIMATED', note.value.trim() || null);
      notify.ok(t('excDlg.done', { status: t(`statusLabel.${status}`, status) }));
    } else {
      const status = await api.exceptionAction(x.id, x.rowVersion, action, action === 'RESOLVE' ? resolution.value : null, note.value.trim() || null);
      notify.ok(t('excDlg.done', { status: t(`statusLabel.${status}`, status) }));
    }
    note.value = '';
    await res.load();
  } catch (err) {
    notify.error(err);
  } finally {
    busy.value = false;
  }
}

async function assign(): Promise<void> {
  if (!e.value || !assignee.value) return;
  try {
    await api.assignExceptions([e.value.id], assignee.value);
    notify.ok(t('exc.bulk.assigned', { n: 1 }));
    await res.load();
  } catch (err) {
    notify.error(err);
  }
}

function openImd(): void {
  const x = e.value;
  if (x?.imdId) openDetail(router, 'imd', `${x.imdId}|${x.readDate}`, `IMD ${x.imdId}`, { path: '/ingestion', query: { tab: 'imd', q: x.meterNo } });
}
</script>

<template>
  <AsyncState v-if="res.loading.value && !res.data.value" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-if="e" class="grid" data-testid="exception-dialog">
    <dl class="facts">
      <div><dt>{{ t('exc.columns.rule') }}</dt><dd><span class="chip" :class="e.severity === 'ERROR' ? 'bad' : 'warn'">{{ e.ruleCode }}</span> {{ e.ruleName }}</dd></div>
      <div><dt>{{ t('exc.columns.severity') }}</dt><dd>{{ t(`severity.${e.severity}`, e.severity) }}{{ e.isBlocking ? ' · ⛔' : '' }}</dd></div>
      <div><dt>{{ t('exc.columns.status') }}</dt><dd><span class="chip" :class="statusTone(e.status)" data-testid="exc-status">{{ t(`statusLabel.${e.status}`, e.status) }}</span></dd></div>
      <div><dt>{{ t('exc.columns.meter') }}</dt><dd><button type="button" class="linkbtn" @click="openMeter(router, e.meterNo)">{{ e.meterNo }}</button></dd></div>
      <div v-if="e.spNo"><dt>{{ t('field.spNo') }}</dt><dd><button type="button" class="linkbtn" @click="openServicePoint(router, e.spNo)">{{ e.spNo }}</button></dd></div>
      <div><dt>{{ t('exc.columns.date') }}</dt><dd>{{ formatDate(e.readDate, locale) }}</dd></div>
      <div v-if="e.imdId"><dt>{{ t('excDlg.imd') }}</dt><dd><button type="button" class="linkbtn" @click="openImd">{{ e.imdId }}</button></dd></div>
      <div v-if="e.mcId"><dt>{{ t('excDlg.measurement') }}</dt><dd><button type="button" class="linkbtn" @click="openMeasurement(router, e.mcId, e.readDate, `${e.meterNo} ${e.readDate}`, e.meterNo)">{{ t('excDlg.openEditor') }}</button></dd></div>
      <div><dt>{{ t('exc.columns.assigned') }}</dt><dd>{{ e.assignedTo ?? t('common.none') }}</dd></div>
    </dl>
    <p><b>{{ e.message }}</b><br /><span class="sm mut">{{ e.detail }}</span></p>
    <p v-if="e.ruleDescription" class="note">{{ e.ruleDescription }}</p>
    <p v-if="e.resolutionCode" class="sm">{{ t('excDlg.resolution') }}: {{ t(`excDlg.resolutions.${e.resolutionCode}`, e.resolutionCode) }} — {{ e.resolutionNote }}</p>

    <EChart v-if="res.data.value?.day" :option="chart" :label="t('measDlg.chart')" :unit="res.data.value.day.day.uomCode" height="160px" />

    <section v-if="canWork || can(session.permissions, 'exc.assign')" class="card" data-testid="exc-actions">
      <div v-if="isOpen && can(session.permissions, 'exc.assign') && res.data.value?.assignees.length" class="row wrap" style="gap: 8px; margin-bottom: 10px">
        <select v-model="assignee" :aria-label="t('exc.bulk.assignTo')">
          <option value="" disabled>{{ t('exc.bulk.assignTo') }}</option>
          <option v-for="a in res.data.value.assignees" :key="a.username" :value="a.username">{{ a.displayName }} ({{ a.username }})</option>
        </select>
        <button type="button" class="btn" :disabled="!assignee" @click="assign">{{ t('excDlg.assign') }}</button>
      </div>
      <template v-if="canWork">
        <div class="fgrid">
          <label v-if="isOpen" class="fld">
            {{ t('excDlg.resolution') }}
            <select v-model="resolution" name="resolution">
              <option v-for="r in resolutions" :key="r" :value="r">{{ t(`excDlg.resolutions.${r}`) }}</option>
            </select>
          </label>
          <label v-if="isOpen && resolution === 'ESTIMATED'" class="fld">
            {{ t('measDlg.method') }}
            <select v-model="method" name="method">
              <option v-for="m in ['INTERP', 'HIST', 'PROFILE']" :key="m" :value="m">{{ t(`measDlg.methods.${m}`) }}</option>
            </select>
          </label>
          <label class="fld full">{{ t('excDlg.note') }}<input v-model="note" name="note" /></label>
        </div>
        <p v-if="held && isOpen" class="sm mut">{{ t('excDlg.heldHint') }}</p>
        <div class="row wrap" style="gap: 8px; margin-top: 8px">
          <button v-if="e.status === 'OPEN' || e.status === 'ASSIGNED'" type="button" class="btn" :disabled="busy" @click="act('START')">{{ t('excDlg.start') }}</button>
          <button v-if="isOpen" type="button" class="btn pri" :disabled="busy" data-testid="exc-resolve" @click="act('RESOLVE')">{{ t('excDlg.resolve') }}</button>
          <button v-if="isOpen && e.severity === 'WARNING'" type="button" class="btn" :disabled="busy" @click="act('WAIVE')">{{ t('excDlg.waive') }}</button>
          <button type="button" class="btn" :disabled="busy" @click="act('COMMENT')">{{ t('excDlg.comment') }}</button>
          <button v-if="e.status === 'RESOLVED' || e.status === 'WAIVED'" type="button" class="btn" :disabled="busy" @click="act('CLOSE')">{{ t('excDlg.close') }}</button>
          <button v-if="e.status === 'RESOLVED' || e.status === 'WAIVED'" type="button" class="btn" :disabled="busy" @click="act('REOPEN')">{{ t('excDlg.reopen') }}</button>
        </div>
      </template>
    </section>

    <section>
      <h3>{{ t('excDlg.history') }}</h3>
      <div class="tl">
        <div v-for="(h, i) in res.data.value!.detail.history" :key="i">
          <b>{{ h.action }}</b> {{ h.fromStatus ?? '' }} → {{ h.toStatus ?? '' }}<br />
          <span class="mut">{{ h.username }} · {{ formatInstant(h.atUtc, locale, session.timeZone) }}{{ h.note ? ` · ${h.note}` : '' }}</span>
        </div>
      </div>
    </section>
  </div>
</template>
