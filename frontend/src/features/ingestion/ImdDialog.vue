<script setup lang="ts">
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import type { EChartsOption } from 'echarts';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import EChart from '@/shared/components/EChart.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { openException, openMeasurement, openMeter } from '@/shared/dialogs/openDetail';
import { formatDate, formatInstant, formatNumber } from '@/shared/formatting/format';
import { cssVar, statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** Prototype IMD dialog (index.html 710-715). Key = "imdId|yyyy-MM-dd". */
const props = defineProps<{ entryKey: string }>();
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const notify = useNotify();
const [id, readDate] = props.entryKey.split('|');
const res = useAsync((signal) => getApi().getImd(Number(id), readDate!, signal));
const d = computed(() => res.data.value);

/** Raw payload chart: missing values marked at zero in the warning colour, negatives in the error colour. */
const chart = computed<EChartsOption>(() => {
  const raw = d.value?.raw ?? [];
  return {
    xAxis: { type: 'category', data: raw.map((r) => r.seq), axisLabel: { fontSize: 10 } },
    yAxis: { type: 'value', splitLine: { lineStyle: { opacity: 0.25 } } },
    series: [
      {
        type: 'bar',
        data: raw.map((r) => ({
          value: r.value ?? 0,
          itemStyle: { color: r.value === null ? cssVar('--q-p') : r.value < 0 ? cssVar('--q-r') : cssVar(d.value?.imd.channelCode.startsWith('W') ? '--wa' : '--el') },
        })),
      },
    ],
  };
});

async function reprocess(): Promise<void> {
  if (!d.value) return;
  try {
    const n = await getApi().reprocess([{ id: d.value.imd.hesBatchId, readDate: d.value.imd.readDate }], `Reprocess IMD ${d.value.imd.id}`);
    notify.ok(t('ing.imd.reprocessed', { n }));
  } catch (e) {
    notify.error(e);
  }
}
</script>

<template>
  <AsyncState v-if="res.loading.value && !d" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-if="d" class="grid" data-testid="imd-dialog">
    <div class="row wrap" style="gap: 8px">
      <button v-if="can(session.permissions, 'ing.reprocess')" type="button" class="btn pri" data-testid="imd-reprocess" @click="reprocess">{{ t('ing.imd.reprocess') }}</button>
      <button v-if="d.imd.mcId && can(session.permissions, 'meas.view')" type="button" class="btn" @click="openMeasurement(router, d.imd.mcId!, d.imd.readDate, `${d.imd.meterNo} ${d.imd.channelCode}`, d.imd.meterNo)">{{ t('excDlg.openEditor') }}</button>
    </div>
    <dl class="facts">
      <div><dt>{{ t('ing.imd.columns.message') }}</dt><dd class="mono"><bdi>{{ d.imd.batchRef }}</bdi></dd></div>
      <div><dt>{{ t('ing.columns.corr') }}</dt><dd class="mono sm"><bdi>{{ d.imd.corrId ?? '' }}</bdi></dd></div>
      <div><dt>{{ t('ing.imd.columns.meter') }}</dt><dd><button type="button" class="linkbtn" @click="openMeter(router, d.imd.meterNo)">{{ d.imd.meterNo }}</button></dd></div>
      <div><dt>{{ t('ing.imd.columns.channel') }}</dt><dd>{{ d.imd.channelCode }} ({{ d.imd.uomCode }})</dd></div>
      <div><dt>{{ t('ing.imd.columns.date') }}</dt><dd>{{ formatDate(d.imd.readDate, locale) }}</dd></div>
      <div><dt>{{ t('ing.imd.columns.status') }}</dt><dd><span class="chip" :class="statusTone(d.imd.status)">{{ t(`statusLabel.${d.imd.status}`, d.imd.status) }}</span></dd></div>
      <div><dt>{{ t('ing.imd.columns.received') }}</dt><dd>{{ formatInstant(d.imd.receivedAtUtc, locale, session.timeZone) }}</dd></div>
      <div v-if="d.landing"><dt>{{ t('ing.imdDialog.attempts') }}</dt><dd>{{ d.landing.attemptCount }}</dd></div>
    </dl>
    <p v-if="d.imd.errorText" class="bad-t">{{ d.imd.errorText }}</p>

    <section v-if="d.raw.length">
      <h3>{{ t('ing.imdDialog.raw') }}</h3>
      <EChart :option="chart" :label="t('ing.imdDialog.raw')" :unit="d.imd.uomCode" height="160px" />
    </section>
    <p v-else-if="d.rawRegister !== null">{{ t('ing.imdDialog.register') }}: <b>{{ formatNumber(d.rawRegister, locale, 3) }}</b> {{ d.imd.uomCode }}</p>

    <section>
      <h3>{{ t('ing.imdDialog.history') }}</h3>
      <div class="tl">
        <div v-for="h in d.history" :key="h.id">
          <b>{{ t(`statusLabel.${h.status}`, h.status) }}</b> · <bdi class="mono sm">{{ h.batchRef }}</bdi>{{ h.measurementVersion ? ` · v${h.measurementVersion}` : '' }}{{ h.reprocessCount ? ' · ↻' : '' }}<br />
          <span class="mut">{{ formatInstant(h.processedAtUtc ?? h.receivedAtUtc, locale, session.timeZone) }}{{ h.errorText ? ` · ${h.errorText}` : '' }}</span>
        </div>
      </div>
    </section>

    <section v-if="d.exceptions.length">
      <h3>{{ t('ing.imdDialog.exceptions') }}</h3>
      <table class="sm">
        <tbody>
          <tr v-for="e in d.exceptions" :key="e.id" class="click" tabindex="0" @click="openException(router, e.exceptionNo)">
            <td class="mono"><bdi>{{ e.exceptionNo }}</bdi></td><td><span class="chip" :class="e.severity === 'ERROR' ? 'bad' : 'warn'">{{ e.ruleCode }}</span></td>
            <td>{{ t(`statusLabel.${e.status}`, e.status) }}</td><td>{{ e.message }}</td>
          </tr>
        </tbody>
      </table>
    </section>
  </div>
</template>
