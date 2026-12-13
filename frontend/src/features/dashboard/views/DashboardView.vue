<script setup lang="ts">
import { computed, ref } from 'vue';
import { use } from 'echarts/core';
import { CanvasRenderer } from 'echarts/renderers';
import { LineChart } from 'echarts/charts';
import { GridComponent, TooltipComponent } from 'echarts/components';
import VChart from 'vue-echarts';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import {
  BUSINESS_DATE,
  D1,
  audit,
  districtFinal,
  exceptions,
  inboundMessages,
} from '@/shared/static/fixtures';

use([CanvasRenderer, LineChart, GridComponent, TooltipComponent]);

const feedOn = ref(false);
const activeExc = exceptions.filter((e) => ['Open', 'Assigned', 'In Progress'].includes(e.st));
const errCount = activeExc.filter((e) => e.sev === 'Error').length;
const ruleBars = computed(() => {
  const by: Record<string, number> = {};
  for (const e of activeExc) by[e.rule] = (by[e.rule] ?? 0) + 1;
  const entries = Object.entries(by).sort((a, b) => b[1] - a[1]);
  const mx = Math.max(1, ...entries.map(([, n]) => n));
  return entries.map(([name, n]) => ({ name, n, pct: (n / mx) * 100 }));
});

const labels = Array.from({ length: 14 }, (_, i) => {
  const d = new Date(`${BUSINESS_DATE}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() - (14 - i));
  return `${String(d.getUTCMonth() + 1).padStart(2, '0')}-${String(d.getUTCDate()).padStart(2, '0')}`;
});

const eSeries = labels.map((_, i) => 38 + ((i * 3) % 7) + i * 0.4);
const wSeries = labels.map((_, i) => 210 + ((i * 5) % 11) + i * 1.2);

const eChart = {
  textStyle: { fontFamily: 'Inter, sans-serif' },
  grid: { left: 40, right: 8, top: 12, bottom: 24 },
  xAxis: { type: 'category', data: labels, axisLabel: { fontSize: 10 } },
  yAxis: { type: 'value', splitLine: { lineStyle: { color: '#0001' } } },
  series: [{ type: 'line', data: eSeries, showSymbol: false, itemStyle: { color: 'var(--el)' }, lineStyle: { color: '#b45f06' } }],
  tooltip: { trigger: 'axis' },
};
const wChart = {
  ...eChart,
  series: [{ type: 'line', data: wSeries, showSymbol: false, lineStyle: { color: '#2e6f8e' } }],
};
</script>

<template>
  <PageHeader
    :title="'Operations overview'"
    :context="`Business date ${BUSINESS_DATE}. Daily collection covers ${D1} (D-1). Everything here is simulated sample data.`"
    :reqs="['FR-OPS-003', 'FR-OPS-001']"
  >
    <template #actions>
      <RouterLink class="btn" to="/exceptions">Open exception queue</RouterLink>
    </template>
  </PageHeader>

  <div class="grid g6" style="margin-bottom: 20px">
    <div class="kpi e">
      <div class="l">Electricity D-1 final</div>
      <div class="v">95.5%</div>
      <div class="s">1337 of 1400 meters received</div>
    </div>
    <div class="kpi w">
      <div class="l">Water D-1 final</div>
      <div class="v">96.2%</div>
      <div class="s">577 of 600 meters received</div>
    </div>
    <div class="kpi r">
      <div class="l">Open exceptions</div>
      <div class="v">{{ activeExc.length }}</div>
      <div class="s">{{ errCount }} errors · {{ activeExc.length - errCount }} warnings</div>
    </div>
    <div class="kpi">
      <div class="l">Held measurements</div>
      <div class="v">40</div>
      <div class="s">waiting for VEE review</div>
    </div>
    <div class="kpi ok">
      <div class="l">First-pass VEE today</div>
      <div class="v">91%</div>
      <div class="s">48 channel records · 1 rejected · 1 duplicate msgs</div>
    </div>
    <div class="kpi">
      <div class="l">Billing deliveries</div>
      <div class="v">820</div>
      <div class="s">3 failed · 14 ready to send</div>
    </div>
  </div>

  <div class="grid gw" style="margin-bottom: 16px; align-items: start">
    <div class="grid">
      <div class="card">
        <h3>Consumption, last 30 days</h3>
        <div class="grid g2">
          <div>
            <div class="sm mut">Electricity, MWh/day</div>
            <VChart style="height: 200px" :option="eChart" autoresize />
          </div>
          <div>
            <div class="sm mut">Water, m³/day</div>
            <VChart style="height: 200px" :option="wChart" autoresize />
          </div>
        </div>
        <p class="sm mut" style="margin: 8px 0 0">
          The last day is D-1 and rises as meters report. The feed panel sends more data.
        </p>
      </div>
      <div class="card">
        <h3>Open exceptions by rule</h3>
        <div
          v-for="r in ruleBars"
          :key="r.name"
          class="bar"
          style="grid-template-columns: minmax(0, 15em) minmax(0, 1fr) 3.2em"
        >
          <span>{{ r.name }}</span>
          <span class="t"><i :style="{ width: `${r.pct}%` }" /></span>
          <b class="n">{{ r.n }}</b>
        </div>
        <p v-if="!ruleBars.length" class="mut">No open exceptions.</p>
      </div>
    </div>

    <div class="card">
      <h3>
        Meter data feed
        <StatusChip :status="feedOn ? 'Running' : 'Stopped'" />
      </h3>
      <p class="sm mut" style="margin: 0 0 10px">
        Simulates the approved meter data source sending each meter's day of data for {{ D1 }}.
        <b>42</b> installed meters have not reported yet. The HES itself is out of scope; only its
        output is simulated.
      </p>
      <div class="row" style="margin-bottom: 10px">
        <button type="button" class="btn" :class="{ pri: !feedOn }" @click="feedOn = !feedOn">
          {{ feedOn ? 'Stop feed' : 'Start feed' }}
        </button>
        <button type="button" class="btn">Send 20 now</button>
        <button type="button" class="btn">Collect all D-1</button>
      </div>
      <h3 style="font-size: 16px; margin: 14px 0 4px">Latest messages</h3>
      <div class="stream">
        <div v-for="m in inboundMessages.slice(0, 6)" :key="m.id">
          <span class="mono mut">{{ m.ts.slice(11) }}</span>
          <StatusChip :status="m.outcome === 'Accepted' ? m.res || 'Accepted' : m.outcome" />
          <span>
            {{ m.meter || '—' }} ·
            <span class="mut">{{ m.err || `${m.if}` }}</span>
          </span>
        </div>
      </div>
    </div>
  </div>

  <div class="grid g2">
    <div class="card">
      <h3>D-1 final by district</h3>
      <div v-for="d in districtFinal" :key="d.name" class="bar">
        <span>{{ d.name }}</span>
        <span class="t"><i :style="{ width: `${d.pct}%`, background: 'var(--sl)' }" /></span>
        <b class="n">{{ d.pct }}%</b>
      </div>
    </div>
    <div class="card">
      <h3>Recent activity</h3>
      <div class="tl">
        <div v-for="a in audit.slice(0, 8)" :key="a.t + a.id">
          <b>{{ a.act }}</b> {{ a.id }}<br />
          <span class="mut">{{ a.user }} · {{ a.t.slice(5) }}{{ a.note ? ` · ${a.note.slice(0, 80)}` : '' }}</span>
        </div>
      </div>
    </div>
  </div>
</template>
