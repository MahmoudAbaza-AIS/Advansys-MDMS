<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue';
import { use } from 'echarts/core';
import { CanvasRenderer } from 'echarts/renderers';
import { BarChart, LineChart, ScatterChart } from 'echarts/charts';
import { GridComponent, LegendComponent, MarkLineComponent, MarkPointComponent, TooltipComponent, VisualMapComponent } from 'echarts/components';
import VChart from 'vue-echarts';
import type { EChartsOption } from 'echarts';

use([CanvasRenderer, LineChart, BarChart, ScatterChart, GridComponent, TooltipComponent, LegendComponent, MarkLineComponent, MarkPointComponent, VisualMapComponent]);

const props = withDefaults(defineProps<{ option: EChartsOption; height?: string; label: string }>(), { height: '220px' });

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
  return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || '#888';
}

const themed = computed<EChartsOption>(() => ({
  textStyle: { fontFamily: token('--font'), color: token('--mut') },
  grid: { left: 48, right: 12, top: 16, bottom: 28, containLabel: false },
  tooltip: { trigger: 'axis', backgroundColor: token('--card'), borderColor: token('--line'), textStyle: { color: token('--ink') } },
  ...props.option,
}));

defineExpose({ token });
</script>

<template>
  <div class="echart" role="img" :aria-label="label" :style="{ height }">
    <VChart :option="themed" autoresize />
  </div>
</template>
