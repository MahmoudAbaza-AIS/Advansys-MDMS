<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { use } from 'echarts/core';
import { CanvasRenderer } from 'echarts/renderers';
import { BarChart, LineChart, ScatterChart } from 'echarts/charts';
import { GridComponent, LegendComponent, MarkLineComponent, MarkPointComponent, TooltipComponent, VisualMapComponent } from 'echarts/components';
import VChart from 'vue-echarts';
import type { EChartsOption } from 'echarts';
import { cssVar } from '@/shared/quality';

use([CanvasRenderer, LineChart, BarChart, ScatterChart, GridComponent, TooltipComponent, LegendComponent, MarkLineComponent, MarkPointComponent, VisualMapComponent]);

const props = withDefaults(
  defineProps<{
    option: EChartsOption;
    height?: string;
    label: string;
    /** Unit shown on the value axis and in the table alternative (for example kWh, m³, %). */
    unit?: string;
    /** Hide the accessible table alternative (only when the same values are already shown in a table next to the chart). */
    table?: boolean;
  }>(),
  { height: '220px', unit: undefined, table: true },
);

const { t } = useI18n();

/** Theme colours resolved from the CSS tokens so charts follow light/dark mode and the Advansys palette. */
const scheme = ref(0);
let mq: MediaQueryList | undefined;
const bump = () => (scheme.value += 1);
onMounted(() => {
  mq = window.matchMedia('(prefers-color-scheme: dark)');
  mq.addEventListener('change', bump);
});
onUnmounted(() => mq?.removeEventListener('change', bump));

function token(name: string): string {
  void scheme.value;
  if (name === '--font') return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || 'sans-serif';
  return cssVar(name);
}

type Axis = { type?: string; data?: unknown[]; name?: string };
type Series = { name?: string; type?: string; data?: unknown[]; yAxisIndex?: number };

const first = <T,>(v: T | T[] | undefined): T | undefined => (Array.isArray(v) ? v[0] : v);
const seriesList = computed<Series[]>(() => {
  const s = props.option.series as Series | Series[] | undefined;
  return Array.isArray(s) ? s : s ? [s] : [];
});
const xAxis = computed(() => first(props.option.xAxis as Axis | Axis[] | undefined));
const yAxis = computed(() => first(props.option.yAxis as Axis | Axis[] | undefined));
const unit = computed(() => props.unit ?? yAxis.value?.name ?? '');
const ariaLabel = computed(() => (unit.value && !props.label.includes(`(${unit.value})`) ? `${props.label} (${unit.value})` : props.label));

const themed = computed<EChartsOption>(() => {
  const series = seriesList.value.map((s, i) => ({ ...s, name: s.name ?? (seriesList.value.length === 1 ? props.label : `${props.label} ${i + 1}`) }));
  return {
    textStyle: { fontFamily: token('--font'), color: token('--mut') },
    grid: { left: 48, right: Array.isArray(props.option.yAxis) && props.option.yAxis.length > 1 ? 48 : 12, top: 36, bottom: 28, containLabel: true },
    tooltip: { trigger: 'axis', backgroundColor: token('--card'), borderColor: token('--line'), textStyle: { color: token('--ink') } },
    legend: { show: true, top: 0, type: 'scroll', textStyle: { color: token('--ink') } },
    ...props.option,
    // The unit sits beside the value axis, vertically centred, so it stays clear of the legend along the top.
    // An axis that names its own unit keeps that name, and every axis of a multi-axis chart is kept.
    ...valueAxes(props.option.yAxis as AxisOption | AxisOption[] | undefined, unit.value),
    series: series as EChartsOption['series'],
  } as EChartsOption;
});

type AxisOption = Axis & { nameLocation?: string; nameGap?: number; nameRotate?: number; position?: string };

/** Places each value-axis unit beside its axis. Returns no override when there is no value axis with a unit. */
function valueAxes(axis: AxisOption | AxisOption[] | undefined, fallbackUnit: string): { yAxis?: AxisOption | AxisOption[] } {
  if (!axis) return {};
  const list = Array.isArray(axis) ? axis : [axis];
  if (!list.some((a) => a.type !== 'category' && (a.name || (list.length === 1 && fallbackUnit)))) return {};
  const placed = list.map((a, i) => {
    if (a.type === 'category') return a;
    const name = a.name || (list.length === 1 ? fallbackUnit : '');
    if (!name) return a;
    const right = a.position === 'right' || (a.position === undefined && i > 0);
    return {
      nameLocation: 'middle',
      nameGap: right ? 48 : 40,
      nameRotate: right ? -90 : 90,
      ...a,
      name,
    };
  });
  return { yAxis: Array.isArray(axis) ? placed : placed[0] };
}

function valueOf(v: unknown): string | number | null {
  if (v === null || v === undefined) return null;
  if (typeof v === 'number' || typeof v === 'string') return v;
  if (Array.isArray(v)) return valueOf(v[v.length - 1]);
  if (typeof v === 'object' && 'value' in v) return valueOf((v as { value: unknown }).value);
  return null;
}

/** Accessible table alternative built from the same option the chart draws (MDMS-20). */
const tableRows = computed(() => {
  const cats = xAxis.value?.data;
  const horizontal = xAxis.value?.type === 'value';
  const categories = horizontal ? (yAxis.value?.data ?? []) : (cats ?? []);
  const count = Math.max(categories.length, ...seriesList.value.map((s) => s.data?.length ?? 0), 0);
  return Array.from({ length: count }, (_, i) => ({
    label: categories[i] !== undefined ? String(categories[i]) : String(i + 1),
    values: seriesList.value.map((s) => valueOf(s.data?.[i])),
  }));
});
const seriesNames = computed(() => seriesList.value.map((s, i) => s.name ?? (seriesList.value.length === 1 ? props.label : `${props.label} ${i + 1}`)));

defineExpose({ token });
</script>

<template>
  <div class="echart-wrap">
    <div class="echart" role="img" :aria-label="ariaLabel" :style="{ height }">
      <VChart :option="themed" autoresize />
    </div>
    <details v-if="table && tableRows.length" class="chart-table sm" data-testid="chart-table">
      <summary>{{ t('chart.tableAlternative') }}</summary>
      <div class="scroll">
        <table>
          <caption class="sr-only">{{ label }}<template v-if="unit"> ({{ unit }})</template></caption>
          <thead>
            <tr>
              <th scope="col">{{ xAxis?.type === 'value' ? t('chart.category') : (xAxis?.name || t('chart.category')) }}</th>
              <th v-for="n in seriesNames" :key="n" scope="col" class="n">{{ n }}<template v-if="unit"> ({{ unit }})</template></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(r, i) in tableRows" :key="i">
              <th scope="row">{{ r.label }}</th>
              <td v-for="(v, j) in r.values" :key="j" class="n">{{ v === null ? t('states.absent') : v }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </details>
  </div>
</template>
