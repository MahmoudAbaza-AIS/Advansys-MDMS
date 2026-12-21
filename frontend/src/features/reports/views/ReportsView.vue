<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import type { EChartsOption } from 'echarts';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import type {
  AgingRow, ConsumptionRow, CompletenessRow, DeviceDto, EstimatedEditedRow, InterfaceActivityRow, InterfaceMessage, InventoryRow, MeasurementDay, ValidationRow,
} from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import EChart from '@/shared/components/EChart.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { downloadBlob, downloadCsv, fetchAllPages } from '@/shared/download';
import { addDays, formatDate, formatNumber, formatPct, todayIn } from '@/shared/formatting/format';
import { cssVar } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/**
 * Prototype reports (index.html 840-856). Completeness, consumption, exception summary/ageing and validation come from
 * /reports/*. Meter inventory, interface activity and estimated/edited data use the proposed endpoints when present and
 * are otherwise derived from /devices, /admin/interfaces + /admin/interface-messages and /measurements.
 */
type ReportId = 'complete' | 'excsum' | 'ested' | 'inventory' | 'consumption' | 'ifact';
const REPORTS: ReportId[] = ['complete', 'excsum', 'ested', 'inventory', 'consumption', 'ifact'];

interface Table {
  head: string[];
  rows: (string | number | null)[][];
  numeric: number[];
  sub: string;
  source: 'api' | 'proposed' | 'derived';
  chart: { option: EChartsOption; label: string; unit: string } | null;
}

const { t, locale } = useI18n();
const session = useSessionStore();
const notify = useNotify();
const api = getApi();
const today = todayIn(session.timeZone);
const d1 = addDays(today, -1);

const reportId = ref<ReportId>('complete');
const date = ref(d1);
const from = ref(addDays(today, -30));
const to = ref(d1);
const days = ref(30);
const data = ref<Table | null>(null);
const error = ref<ApiError | null>(null);
const loading = ref(false);
const unavailable = ref('');
let seq = 0;

const usesRange = computed(() => ['ested', 'consumption', 'ifact', 'excsum'].includes(reportId.value));

watch(days, (n) => {
  from.value = addDays(today, -n);
  to.value = d1;
});

const fmt = (v: number | null | undefined, digits = 0) => (v === null || v === undefined ? null : formatNumber(v, locale.value, digits));
const svc = (s: string) => (s === 'E' || s === 'W' ? t(`service.${s}`) : s);

function bar(categories: string[], series: { name: string; data: (number | null)[]; color?: string }[], unit: string, label: string, horizontal = false): Table['chart'] {
  const cat = { type: 'category' as const, data: categories, axisLabel: { fontSize: 10, interval: 0, rotate: !horizontal && categories.length > 8 ? 30 : 0 } };
  const val = { type: 'value' as const, splitLine: { lineStyle: { opacity: 0.25 } } };
  return {
    label,
    unit,
    option: {
      xAxis: horizontal ? val : cat,
      yAxis: horizontal ? cat : val,
      series: series.map((s) => ({ type: 'bar', name: `${s.name} (${unit})`, data: s.data, itemStyle: s.color ? { color: s.color } : undefined, stack: series.length > 1 && horizontal ? 'total' : undefined })),
    },
  };
}

async function forbiddenAware<T>(allowed: boolean, call: () => Promise<T>): Promise<T | null> {
  if (!allowed) return null;
  try {
    return await call();
  } catch (e) {
    if (e instanceof ApiError && e.kind === 'forbidden') return null;
    throw e;
  }
}

async function completeness(): Promise<Table> {
  const rows: CompletenessRow[] = await api.reportCompleteness(date.value, date.value);
  return {
    head: [t('reports.col.date'), t('field.serviceType'), t('reports.col.expected'), t('reports.col.received'), t('reports.col.final'), t('reports.col.notFinal'), t('reports.col.missing'), t('reports.col.finalPct')],
    rows: rows.map((r) => [
      formatDate(r.date, locale.value),
      svc(r.serviceType),
      fmt(r.expectedChannelDays),
      fmt(r.receivedChannelDays),
      fmt(r.finalChannelDays),
      fmt(Math.max(0, r.receivedChannelDays - r.finalChannelDays)),
      fmt(Math.max(0, r.expectedChannelDays - r.receivedChannelDays)),
      formatPct(r.completenessPct, locale.value),
    ]),
    numeric: [2, 3, 4, 5, 6, 7],
    sub: t('reports.sub.complete', { date: formatDate(date.value, locale.value) }),
    source: 'api',
    chart: bar(
      rows.map((r) => svc(r.serviceType)),
      [
        { name: t('reports.col.final'), data: rows.map((r) => r.finalChannelDays), color: cssVar('--ok') },
        { name: t('reports.col.notFinal'), data: rows.map((r) => Math.max(0, r.receivedChannelDays - r.finalChannelDays)), color: cssVar('--warn') },
        { name: t('reports.col.missing'), data: rows.map((r) => Math.max(0, r.expectedChannelDays - r.receivedChannelDays)), color: cssVar('--red') },
      ],
      t('reports.unit.channelDays'),
      t('reports.chart.complete'),
    ),
  };
}

async function exceptionSummary(): Promise<Table> {
  const [validation, aging]: [ValidationRow[], AgingRow[]] = await Promise.all([api.reportValidation(from.value, to.value), api.reportExceptionAging()]);
  const buckets = ['0-1d', '1-3d', '3-7d', '>7d'];
  const severities = [...new Set(aging.map((a) => a.severity))];
  return {
    head: [t('exc.columns.rule'), t('exc.columns.severity'), t('reports.col.raised'), t('reports.col.open'), t('reports.col.resolved'), t('reports.col.waived')],
    rows: validation.map((r) => [r.ruleCode, t(`severity.${r.severity}`, r.severity), fmt(r.raised), fmt(r.openCount), fmt(r.resolved), fmt(r.waived)]),
    numeric: [2, 3, 4, 5],
    sub: t('reports.sub.excsum', { from: formatDate(from.value, locale.value), to: formatDate(to.value, locale.value) }),
    source: 'api',
    chart: bar(
      buckets,
      severities.map((s) => ({
        name: t(`severity.${s}`, s),
        color: cssVar(s === 'ERROR' ? '--red' : '--warn'),
        data: buckets.map((b) => aging.filter((a) => a.bucket === b && a.severity === s).reduce((n, a) => n + a.count, 0)),
      })),
      t('reports.unit.exceptions'),
      t('reports.chart.aging'),
      true,
    ),
  };
}

async function estimatedEdited(): Promise<Table | null> {
  const proposed = await api.reportEstimatedEdited(from.value, to.value);
  let rows: EstimatedEditedRow[];
  let source: Table['source'] = 'proposed';
  let truncated = false;
  if (proposed) rows = proposed;
  else {
    source = 'derived';
    const all = await forbiddenAware(can(session.permissions, 'meas.view'), () =>
      fetchAllPages<MeasurementDay>((page, size) => api.searchMeasurementsFull({ page, size, from: from.value, to: to.value, channel: 'all' })),
    );
    if (!all) return null;
    truncated = !all.complete;
    rows = all.items
      .filter((m) => m.estimatedCount > 0 || m.editedCount > 0)
      .map((m) => ({ meterNo: m.meterNo, channelCode: m.channelCode, readDate: m.readDate, estimatedCount: m.estimatedCount, editedCount: m.editedCount, estMethod: null, status: m.status, versionNo: m.versionNo }));
  }
  rows = [...rows].sort((a, b) => b.readDate.localeCompare(a.readDate));
  const byDate = new Map<string, { e: number; d: number }>();
  for (const r of rows) {
    const x = byDate.get(r.readDate) ?? { e: 0, d: 0 };
    x.e += r.estimatedCount;
    x.d += r.editedCount;
    byDate.set(r.readDate, x);
  }
  const dates = [...byDate.keys()].sort();
  return {
    head: [t('field.meterNo'), t('meas.columns.channel'), t('meas.columns.date'), t('reports.col.estimated'), t('reports.col.edited'), t('reports.col.method'), t('field.status'), t('meas.columns.version')],
    rows: rows.map((r) => [r.meterNo, r.channelCode, formatDate(r.readDate, locale.value), fmt(r.estimatedCount), fmt(r.editedCount), r.estMethod ?? t('common.none'), t(`statusLabel.${r.status}`, r.status), `v${r.versionNo}`]),
    numeric: [3, 4],
    sub: t('reports.sub.ested', { from: formatDate(from.value, locale.value), to: formatDate(to.value, locale.value) }) + (truncated ? ` ${t('reports.truncated')}` : ''),
    source,
    chart: bar(
      dates.map((x) => formatDate(x, locale.value, 'short')),
      [
        { name: t('reports.col.estimated'), data: dates.map((x) => byDate.get(x)!.e), color: cssVar('--q-e') },
        { name: t('reports.col.edited'), data: dates.map((x) => byDate.get(x)!.d), color: cssVar('--q-d') },
      ],
      t('reports.unit.intervals'),
      t('reports.chart.ested'),
    ),
  };
}

async function inventory(): Promise<Table | null> {
  const proposed = await api.reportMeterInventory();
  let rows: InventoryRow[];
  let source: Table['source'] = 'proposed';
  if (proposed) rows = proposed;
  else {
    source = 'derived';
    const all = await forbiddenAware(can(session.permissions, 'md.view'), () => fetchAllPages<DeviceDto>((page, size) => api.listDevices({ page, size })));
    if (!all) return null;
    const groups = new Map<string, InventoryRow>();
    for (const d of all.items) {
      const key = `${d.serviceType}|${d.configCode}|${d.manufacturer}|${d.model}`;
      const g = groups.get(key) ?? { serviceType: d.serviceType, configCode: d.configCode, manufacturer: d.manufacturer, model: d.model, installed: 0, inStock: 0, removed: 0, faulty: 0, retired: 0, total: 0 };
      if (d.status === 'INSTALLED') g.installed++;
      else if (d.status === 'IN_STOCK') g.inStock++;
      else if (d.status === 'REMOVED') g.removed++;
      else if (d.status === 'FAULTY') g.faulty++;
      else if (d.status === 'RETIRED') g.retired++;
      g.total++;
      groups.set(key, g);
    }
    rows = [...groups.values()].sort((a, b) => `${a.serviceType}${a.configCode}${a.model}`.localeCompare(`${b.serviceType}${b.configCode}${b.model}`));
  }
  const statuses: (keyof InventoryRow)[] = ['installed', 'inStock', 'removed', 'faulty', 'retired'];
  return {
    head: [t('field.serviceType'), t('field.configCode'), t('reports.col.model'), ...statuses.map((s) => t(`reports.inv.${s}`)), t('reports.col.total')],
    rows: rows.map((r) => [svc(r.serviceType), r.configCode, `${r.manufacturer} ${r.model}`, ...statuses.map((s) => fmt(r[s] as number)), fmt(r.total)]),
    numeric: [3, 4, 5, 6, 7, 8],
    sub: t('reports.sub.inventory', { n: formatNumber(rows.reduce((n, r) => n + r.total, 0), locale.value) }),
    source,
    chart: bar(
      rows.map((r) => `${r.configCode} · ${r.model}`),
      statuses.map((s) => ({ name: t(`reports.inv.${s}`), data: rows.map((r) => r[s] as number) })),
      t('reports.unit.meters'),
      t('reports.chart.inventory'),
      true,
    ),
  };
}

async function consumption(): Promise<Table> {
  const rows: ConsumptionRow[] = await api.reportConsumption(from.value, to.value);
  const span = Math.max(1, Math.round((Date.parse(`${to.value}T12:00:00Z`) - Date.parse(`${from.value}T12:00:00Z`)) / 86_400_000) + 1);
  const seriesFor = (s: 'E' | 'W') => rows.filter((r) => r.serviceType === s);
  const districts = [...new Set(rows.map((r) => r.districtName))];
  return {
    head: [t('field.districtCode'), t('field.serviceType'), t('reports.col.total'), t('usageDlg.unit'), t('reports.col.servicePoints'), t('reports.col.avgPerSpDay')],
    rows: rows.map((r) => [
      r.districtName,
      svc(r.serviceType),
      fmt(r.total, 1),
      r.uomCode,
      fmt(r.servicePoints),
      r.total === null || r.servicePoints === 0 ? null : fmt(r.total / r.servicePoints / span, 2),
    ]),
    numeric: [2, 4, 5],
    sub: t('reports.sub.consumption', { from: formatDate(from.value, locale.value), to: formatDate(to.value, locale.value) }),
    source: 'api',
    chart: {
      label: t('reports.chart.consumption'),
      unit: 'kWh / m³',
      option: {
        xAxis: { type: 'category', data: districts, axisLabel: { fontSize: 10 } },
        yAxis: [
          { type: 'value', name: `${svc('E')} (kWh)`, splitLine: { lineStyle: { opacity: 0.25 } } },
          { type: 'value', name: `${svc('W')} (m³)`, splitLine: { show: false } },
        ],
        series: (['E', 'W'] as const).map((s, i) => ({
          type: 'bar',
          name: `${svc(s)} (${s === 'E' ? 'kWh' : 'm³'})`,
          yAxisIndex: i,
          itemStyle: { color: cssVar(s === 'E' ? '--el' : '--wa') },
          data: districts.map((d) => seriesFor(s).find((r) => r.districtName === d)?.total ?? null),
        })),
      },
    },
  };
}

async function interfaceActivity(): Promise<Table | null> {
  const proposed = await api.reportInterfaceActivity(from.value, to.value);
  let rows: InterfaceActivityRow[];
  let source: Table['source'] = 'proposed';
  let truncated = false;
  if (proposed) rows = proposed;
  else {
    source = 'derived';
    const defs = await forbiddenAware(can(session.permissions, 'ing.view'), () => api.listInterfaces());
    if (!defs) return null;
    const start = Date.parse(`${from.value}T00:00:00Z`) - 86_400_000;
    const end = Date.parse(`${to.value}T00:00:00Z`) + 2 * 86_400_000;
    const all = await fetchAllPages<InterfaceMessage>((page, size) => api.listInterfaceMessages({ page, size }));
    truncated = !all.complete;
    // Business-date boundaries in the display time zone: compare local dates of the instants.
    const local = (iso: string) => new Intl.DateTimeFormat('en-CA', { timeZone: session.timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date(iso));
    const msgs = all.items.filter((m) => {
      const ts = Date.parse(m.createdAtUtc);
      if (ts < start || ts > end) return false;
      const ld = local(m.createdAtUtc);
      return ld >= from.value && ld <= to.value;
    });
    const count = (code: string, outcomes: string[]) => msgs.filter((m) => m.interfaceCode === code && outcomes.includes(m.outcome)).length;
    const codes = [...new Set([...defs.map((d) => d.code), ...msgs.map((m) => m.interfaceCode)])].sort();
    rows = codes.map((code) => ({
      interfaceCode: code,
      name: defs.find((d) => d.code === code)?.name ?? code,
      messages: msgs.filter((m) => m.interfaceCode === code).length,
      accepted: count(code, ['ACCEPTED']),
      rejected: count(code, ['REJECTED']),
      duplicate: count(code, ['DUPLICATE']),
      delivered: count(code, ['DELIVERED', 'ACKED']),
      failed: count(code, ['FAILED', 'DEAD']),
    }));
  }
  return {
    head: [t('ing.columns.interface'), t('reports.col.name'), t('reports.col.messages'), t('statusLabel.ACCEPTED'), t('statusLabel.REJECTED'), t('statusLabel.DUPLICATE'), t('statusLabel.DELIVERED'), t('statusLabel.FAILED')],
    rows: rows.map((r) => [r.interfaceCode, r.name, fmt(r.messages), fmt(r.accepted), fmt(r.rejected), fmt(r.duplicate), fmt(r.delivered), fmt(r.failed)]),
    numeric: [2, 3, 4, 5, 6, 7],
    sub: t('reports.sub.ifact', { from: formatDate(from.value, locale.value), to: formatDate(to.value, locale.value) }) + (truncated ? ` ${t('reports.truncated')}` : ''),
    source,
    chart: bar(
      rows.map((r) => r.interfaceCode),
      [
        { name: t('statusLabel.ACCEPTED'), data: rows.map((r) => r.accepted), color: cssVar('--ok') },
        { name: t('statusLabel.DELIVERED'), data: rows.map((r) => r.delivered), color: cssVar('--el') },
        { name: t('statusLabel.DUPLICATE'), data: rows.map((r) => r.duplicate), color: cssVar('--mut') },
        { name: t('statusLabel.REJECTED'), data: rows.map((r) => r.rejected), color: cssVar('--warn') },
        { name: t('statusLabel.FAILED'), data: rows.map((r) => r.failed), color: cssVar('--red') },
      ],
      t('reports.unit.messages'),
      t('reports.chart.ifact'),
    ),
  };
}

async function load(): Promise<void> {
  const mine = ++seq;
  loading.value = true;
  error.value = null;
  unavailable.value = '';
  if (usesRange.value && to.value < from.value) {
    data.value = null;
    unavailable.value = t('usage.calc.endBeforeStart');
    loading.value = false;
    return;
  }
  try {
    let result: Table | null;
    switch (reportId.value) {
      case 'complete': result = await completeness(); break;
      case 'excsum': result = await exceptionSummary(); break;
      case 'ested': result = await estimatedEdited(); break;
      case 'inventory': result = await inventory(); break;
      case 'consumption': result = await consumption(); break;
      default: result = await interfaceActivity();
    }
    if (mine !== seq) return;
    data.value = result;
    if (!result) unavailable.value = t('reports.unavailable', { report: t(`reports.names.${reportId.value}`) });
  } catch (e) {
    if (mine !== seq) return;
    data.value = null;
    error.value = e instanceof ApiError ? e : new ApiError({ kind: 'unknown', message: String(e), status: 0 });
  } finally {
    if (mine === seq) loading.value = false;
  }
}

watch([reportId, date, from, to, locale], () => void load(), { immediate: true });

const exporting = ref(false);
async function exportCsv(): Promise<void> {
  const tb = data.value;
  if (!tb) return;
  exporting.value = true;
  const name = `${reportId.value}-${today}.csv`;
  try {
    let blob: Blob | null = null;
    if (reportId.value === 'complete') blob = await api.reportCsv('completeness', date.value, date.value);
    else if (reportId.value === 'consumption') blob = await api.reportCsv('consumption', from.value, to.value);
    else if (reportId.value === 'excsum') blob = await api.reportCsv('validation', from.value, to.value);
    else if (reportId.value === 'inventory') blob = await api.proposedReportCsv('meter-inventory', null, null);
    else if (reportId.value === 'ested') blob = await api.proposedReportCsv('estimated-edited', from.value, to.value);
    else blob = await api.proposedReportCsv('interface-activity', from.value, to.value);
    if (blob) downloadBlob(blob, name);
    else downloadCsv(name, tb.head, tb.rows.map((r) => r.map((c) => c ?? '')));
    notify.ok(t('reports.exported'));
  } catch (e) {
    notify.error(e);
  } finally {
    exporting.value = false;
  }
}
</script>

<template>
  <PageHeader :title="t('reports.title')" :context="t('reports.subtitle')" :reqs="['FR-OPS-004', '9.1']" />

  <div class="filters">
    <select v-model="reportId" :aria-label="t('reports.select')" data-testid="report-select">
      <option v-for="r in REPORTS" :key="r" :value="r">{{ t(`reports.names.${r}`) }}</option>
    </select>
    <input v-if="reportId === 'complete'" v-model="date" type="date" :max="today" :aria-label="t('meas.columns.date')" />
    <template v-if="usesRange">
      <select v-if="reportId === 'ested' || reportId === 'consumption'" v-model.number="days" :aria-label="t('reports.period')">
        <option :value="7">{{ t('reports.lastDays', { n: 7 }) }}</option>
        <option :value="14">{{ t('reports.lastDays', { n: 14 }) }}</option>
        <option :value="30">{{ t('reports.lastDays', { n: 30 }) }}</option>
      </select>
      <label class="row sm" style="gap: 4px">{{ t('usage.calc.from') }} <input v-model="from" type="date" :max="today" /></label>
      <label class="row sm" style="gap: 4px">{{ t('usage.calc.to') }} <input v-model="to" type="date" :max="today" /></label>
    </template>
    <button type="button" class="btn" :disabled="!data || exporting" data-testid="report-export" @click="exportCsv">{{ t('reports.export') }}</button>
  </div>

  <AsyncState v-if="loading && !data" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="error" kind="error" :message="error.kind === 'validation' ? error.message : t(`errors.${error.kind}`)" :correlation-id="error.correlationId" :retry-label="t('errors.retry')" @retry="load()" />
  <div v-else-if="unavailable" class="card" data-testid="report-unavailable">
    <h3>{{ t(`reports.names.${reportId}`) }}</h3>
    <p class="note">{{ unavailable }}</p>
  </div>

  <div v-else-if="data" class="card" data-testid="report-result">
    <h3>
      {{ t(`reports.names.${reportId}`) }} <span class="tbd">TBD</span>
      <span v-if="data.source === 'derived'" class="chip warn sm" data-testid="report-derived">{{ t('reports.derived') }}</span>
    </h3>
    <p class="sm mut" style="margin-top: 0">{{ data.sub }}</p>
    <div v-if="reportId === 'excsum'" class="row" style="margin-bottom: 8px">
      <button type="button" class="btn sm" @click="api.reportCsv('exception-aging', null, null).then((b) => downloadBlob(b, `exception-aging-${today}.csv`)).catch((e) => notify.error(e))">
        {{ t('reports.exportAging') }}
      </button>
    </div>

    <section v-if="data.chart" style="margin-bottom: 12px">
      <h4>{{ data.chart.label }} ({{ data.chart.unit }})</h4>
      <EChart :option="(data.chart.option as EChartsOption)" :label="`${data.chart.label} (${data.chart.unit})`" :unit="data.chart.unit" height="260px" :table="true" />
    </section>

    <div class="scroll">
      <table data-testid="report-table">
        <thead>
          <tr><th v-for="(h, i) in data.head" :key="i" :class="{ n: data.numeric.includes(i) }">{{ h }}</th></tr>
        </thead>
        <tbody>
          <tr v-for="(row, i) in data.rows.slice(0, 200)" :key="i">
            <td v-for="(c, j) in row" :key="j" :class="{ n: data.numeric.includes(j) }">{{ c ?? t('common.none') }}</td>
          </tr>
          <tr v-if="!data.rows.length"><td :colspan="data.head.length" class="mut">{{ t('states.empty') }}</td></tr>
        </tbody>
      </table>
    </div>
    <p v-if="data.rows.length > 200" class="sm mut">{{ t('reports.showing', { n: formatNumber(data.rows.length, locale) }) }}</p>
  </div>
</template>
