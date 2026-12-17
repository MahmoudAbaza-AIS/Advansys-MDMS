<script setup lang="ts">
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import type { EChartsOption } from 'echarts';
import { useSessionStore } from '@/features/auth/stores/session';
import FeedPanel from '@/features/hes-feed/FeedPanel.vue';
import { getApi } from '@/shared/api/createApi';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import EChart from '@/shared/components/EChart.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync, usePolling } from '@/shared/composables/useAsync';
import { addDays, formatDate, formatInstant, formatNumber, formatPct } from '@/shared/formatting/format';
import { useSimFeed } from '@/features/hes-feed/simFeed';

/** Prototype dashboard (index.html 562-594) on GET /dashboard?days=30, /admin/audit and the HES simulator. */
const { t, locale } = useI18n();
const session = useSessionStore();
const feed = useSimFeed();
const dash = useAsync((s) => getApi().getDashboard(30, s));
const canAudit = computed(() => can(session.permissions, 'audit.view'));
const activity = useAsync((s) => getApi().listAudit({ page: 1, size: 8 }, s), { immediate: canAudit.value });
// Refresh every minute, and every 10 s while the HES feed runs (prototype live refresh).
usePolling(() => dash.load(), 60_000);
usePolling(() => dash.load(), 10_000, () => feed.running);

const d = computed(() => dash.data.value);
const d1 = computed(() => (d.value ? addDays(d.value.today, -1) : ''));

const rules = computed(() => {
  const rows = d.value?.openByRule ?? [];
  const max = Math.max(1, ...rows.map((r) => r.count));
  return rows.map((r) => ({ ...r, pct: (r.count / max) * 100 }));
});

function series(pick: (p: NonNullable<typeof d.value>['trend'][number]) => number | null, color: string, scale = 1): EChartsOption {
  const trend = d.value?.trend ?? [];
  return {
    xAxis: { type: 'category', data: trend.map((p) => formatDate(p.date, locale.value, 'short')), axisLabel: { fontSize: 10 } },
    yAxis: { type: 'value', splitLine: { lineStyle: { opacity: 0.25 } } },
    series: [
      {
        type: 'line',
        smooth: true,
        showSymbol: false,
        areaStyle: { opacity: 0.12, color },
        lineStyle: { color, width: 2 },
        itemStyle: { color },
        data: trend.map((p) => {
          const v = pick(p);
          return v === null ? null : Math.round((v / scale) * 100) / 100;
        }),
      },
    ],
  };
}

const css = (name: string) => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
const eOption = computed(() => series((p) => p.electricityKwh, css('--el'), 1000));
const wOption = computed(() => series((p) => p.waterM3, css('--wa')));
</script>

<template>
  <PageHeader :title="t('dashboard.title')" :context="d ? t('dashboard.subtitle', { date: formatDate(d.today, locale), d1: formatDate(d1, locale) }) : undefined">
    <template #actions>
      <RouterLink v-if="can(session.permissions, 'exc.view')" class="btn" to="/exceptions">{{ t('dashboard.openQueue') }}</RouterLink>
    </template>
  </PageHeader>

  <AsyncState v-if="dash.loading.value && !d" kind="loading" :message="t('states.loading')" />
  <AsyncState
    v-else-if="dash.error.value && !d"
    kind="error"
    :message="t(`errors.${dash.error.value.kind}`)"
    :correlation-id="dash.error.value.correlationId"
    :retry-label="t('errors.retry')"
    @retry="dash.load()"
  />

  <template v-if="d">
    <div class="grid g6" style="margin-bottom: 20px" data-testid="kpis">
      <div class="kpi e">
        <div class="l">{{ t('dashboard.kpi.eFinal') }}</div>
        <div class="v">{{ formatPct(d.electricityFinalPctYesterday, locale) }}</div>
        <div class="s">{{ t('dashboard.kpi.finalDetail') }}</div>
      </div>
      <div class="kpi w">
        <div class="l">{{ t('dashboard.kpi.wFinal') }}</div>
        <div class="v">{{ formatPct(d.waterFinalPctYesterday, locale) }}</div>
        <div class="s">{{ t('dashboard.kpi.finalDetail') }}</div>
      </div>
      <component :is="can(session.permissions, 'exc.view') ? 'RouterLink' : 'div'" class="kpi r" to="/exceptions">
        <div class="l">{{ t('dashboard.kpi.exceptions') }}</div>
        <div class="v">{{ formatNumber(d.openExceptions, locale) }}</div>
        <div class="s">{{ t('dashboard.kpi.exceptionsDetail', { errors: formatNumber(d.openErrors, locale), warnings: formatNumber(d.openWarnings, locale) }) }}</div>
      </component>
      <div class="kpi">
        <div class="l">{{ t('dashboard.kpi.held') }}</div>
        <div class="v">{{ formatNumber(d.heldDays, locale) }}</div>
        <div class="s">{{ t('dashboard.kpi.heldDetail') }}</div>
      </div>
      <div class="kpi ok">
        <div class="l">{{ t('dashboard.kpi.firstPass') }}</div>
        <div class="v">{{ formatPct(d.firstPassPctToday, locale) }}</div>
        <div class="s">{{ t('dashboard.kpi.firstPassDetail', { n: formatNumber(d.imdToday, locale) }) }}</div>
      </div>
      <div class="kpi">
        <div class="l">{{ t('dashboard.kpi.billing') }}</div>
        <div class="v">{{ formatNumber(d.deliveredLast30Days, locale) }}</div>
        <div class="s">{{ t('dashboard.kpi.billingDetail', { today: formatNumber(d.deliveredToday, locale), failed: formatNumber(d.failedDeliveries, locale) }) }}</div>
      </div>
    </div>

    <div class="grid gw" style="margin-bottom: 16px; align-items: start">
      <div class="grid">
        <div class="card">
          <div class="grid g2">
            <div>
              <h3>{{ t('dashboard.chartElectricity') }}</h3>
              <EChart :option="eOption" :label="t('dashboard.chartElectricity')" height="200px" />
            </div>
            <div>
              <h3>{{ t('dashboard.chartWater') }}</h3>
              <EChart :option="wOption" :label="t('dashboard.chartWater')" height="200px" />
            </div>
          </div>
        </div>
        <div class="card">
          <h3>{{ t('dashboard.byRule') }}</h3>
          <div v-for="r in rules" :key="r.ruleCode + r.severity" class="bar" style="grid-template-columns: minmax(0, 16em) minmax(0, 1fr) 3.2em">
            <span><span class="chip" :class="r.severity === 'ERROR' ? 'bad' : 'warn'">{{ r.ruleCode }}</span> {{ r.name }}</span>
            <span class="t"><i :style="{ width: `${r.pct}%` }" /></span>
            <b class="n">{{ formatNumber(r.count, locale) }}</b>
          </div>
          <p v-if="!rules.length" class="mut">{{ t('dashboard.byRuleEmpty') }}</p>
        </div>
      </div>
      <FeedPanel />
    </div>

    <div class="grid g2">
      <div class="card">
        <h3>{{ t('dashboard.district') }}</h3>
        <div v-for="x in d.districtsYesterday ?? []" :key="x.code" class="bar">
          <span>{{ x.name }}</span>
          <span class="t"><i :style="{ width: `${x.pct ?? 0}%`, background: 'var(--wa)' }" /></span>
          <b class="n">{{ formatPct(x.pct, locale) }}</b>
        </div>
        <p v-if="!(d.districtsYesterday ?? []).length" class="mut">{{ t('dashboard.districtEmpty') }}</p>
      </div>
      <div class="card">
        <h3>{{ t('dashboard.activity') }}</h3>
        <p v-if="!canAudit" class="sm mut">{{ t('dashboard.activityHidden') }}</p>
        <div v-else class="tl">
          <div v-for="a in activity.data.value?.items ?? []" :key="a.id">
            <b>{{ a.action }}</b> <bdi>{{ a.entityType }} {{ a.entityId }}</bdi><br />
            <span class="mut">{{ a.username }} · {{ formatInstant(a.occurredAtUtc, locale, session.timeZone) }}{{ a.note ? ` · ${a.note.slice(0, 80)}` : '' }}</span>
          </div>
          <p v-if="activity.data.value && !activity.data.value.items.length" class="mut">{{ t('states.empty') }}</p>
        </div>
      </div>
    </div>
  </template>
</template>
