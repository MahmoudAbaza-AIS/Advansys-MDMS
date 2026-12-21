<script setup lang="ts">
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import type { EChartsOption } from 'echarts';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import EChart from '@/shared/components/EChart.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { openException, openMeasurement, openServicePoint } from '@/shared/dialogs/openDetail';
import { addDays, formatDate, formatInstant, formatNumber, todayIn } from '@/shared/formatting/format';
import { cssVar, dayQuality, QUALITY_TOKEN, statusTone, type QualityFlag } from '@/shared/quality';
import { findDevice, PRIMARY_CHANNEL } from '../lookups';

/** Prototype meter 360° (index.html 623-634). Key = meter number. */
const props = defineProps<{ entryKey: string }>();
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const dialogs = useDialogs();
const api = getApi();
const today = todayIn(session.timeZone);
const from = addDays(today, -30);
const to = addDays(today, -1);

const res = useAsync(async (signal) => {
  const dev = await findDevice(props.entryKey, signal);
  if (!dev) throw new ApiError({ kind: 'not_found', message: t('meter360.notFound', { no: props.entryKey }), status: 404 });
  const detail = await api.getDevice(dev.id, signal);
  const primary = detail.channels.find((c) => c.channelCode === PRIMARY_CHANNEL[detail.device.serviceType]);
  const canMeas = can(session.permissions, 'meas.view');
  const canExc = can(session.permissions, 'exc.view');
  const [daily, recent, exceptions] = await Promise.all([
    primary && canMeas ? api.getDaily(primary.id, from, to, signal) : Promise.resolve([]),
    canMeas ? api.searchMeasurements({ meterNo: detail.device.meterNo, size: 10 }, signal) : Promise.resolve(null),
    canExc ? api.listExceptions({ meterNo: detail.device.meterNo, size: 10 }, signal) : Promise.resolve(null),
  ]);
  return { detail, primary, daily, recent, exceptions };
});

const d = computed(() => res.data.value);
const installed = computed(() => d.value?.detail.device.status === 'INSTALLED');
const flags: QualityFlag[] = ['V', 'E', 'D', 'R', 'P', 'M'];

const chart = computed<EChartsOption>(() => {
  const byDate = new Map((d.value?.daily ?? []).map((x) => [x.readDate, x]));
  const days = Array.from({ length: 30 }, (_, i) => addDays(from, i));
  return {
    xAxis: { type: 'category', data: days.map((x) => formatDate(x, locale.value, 'short')), axisLabel: { fontSize: 10 } },
    yAxis: { type: 'value', name: d.value?.primary?.uomCode ?? '', splitLine: { lineStyle: { opacity: 0.25 } } },
    tooltip: { trigger: 'axis', valueFormatter: (v) => (v === null || v === undefined ? t('meter360.noData') : formatNumber(Number(v), locale.value, 3)) },
    series: [
      {
        type: 'bar',
        data: days.map((x) => {
          const v = byDate.get(x);
          return { value: v?.totalValue ?? null, itemStyle: { color: cssVar(QUALITY_TOKEN[dayQuality(v)]) } };
        }),
      },
    ],
  };
});

function edit(): void {
  dialogs.open('meter-form', props.entryKey, t('meters.edit', { no: props.entryKey }));
}
function installAction(mode: 'install' | 'remove' | 'exchange'): void {
  dialogs.open('install-form', `${mode}|${props.entryKey}|${d.value?.detail.device.spNo ?? ''}`, t('instForm.title'));
}
</script>

<template>
  <AsyncState v-if="res.loading.value && !d" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="res.error.value.message || t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-if="d" class="grid" data-testid="meter-360">
    <div class="row wrap" style="gap: 8px">
      <button v-if="can(session.permissions, 'md.edit')" type="button" class="btn" @click="edit">{{ t('common.edit') }}</button>
      <template v-if="can(session.permissions, 'inst.edit')">
        <button v-if="!installed" type="button" class="btn pri" data-testid="meter-install" @click="installAction('install')">{{ t('meter360.install') }}</button>
        <button v-if="installed" type="button" class="btn" @click="installAction('remove')">{{ t('meter360.remove') }}</button>
        <button v-if="installed" type="button" class="btn" @click="installAction('exchange')">{{ t('meter360.exchange') }}</button>
      </template>
    </div>

    <dl class="facts">
      <div><dt>{{ t('field.meterNo') }}</dt><dd><bdi class="mono">{{ d.detail.device.meterNo }}</bdi></dd></div>
      <div><dt>{{ t('field.serviceType') }}</dt><dd>{{ t(`service.${d.detail.device.serviceType}`) }}</dd></div>
      <div><dt>{{ t('field.configCode') }}</dt><dd>{{ d.detail.device.configCode }}</dd></div>
      <div><dt>{{ t('field.manufacturer') }} / {{ t('field.model') }}</dt><dd>{{ d.detail.device.manufacturer }} {{ d.detail.device.model }}</dd></div>
      <div><dt>{{ t('field.serialNo') }}</dt><dd class="mono">{{ d.detail.device.serialNo }}</dd></div>
      <div><dt>{{ t('field.firmware') }}</dt><dd>{{ d.detail.device.firmware ?? t('common.none') }}</dd></div>
      <div><dt>{{ t('field.status') }}</dt><dd><span class="chip" :class="statusTone(d.detail.device.status)">{{ t(`statusLabel.${d.detail.device.status}`) }}</span></dd></div>
      <div>
        <dt>{{ t('field.spNo') }}</dt>
        <dd>
          <button v-if="d.detail.device.spNo" type="button" class="linkbtn" @click="openServicePoint(router, d.detail.device.spNo!)">{{ d.detail.device.spNo }}</button>
          <span v-else>{{ t('common.none') }}</span>
        </dd>
      </div>
      <div><dt>{{ t('field.source') }}</dt><dd>{{ d.detail.device.source }}</dd></div>
    </dl>

    <section v-if="can(session.permissions, 'meas.view')">
      <h3>{{ t('meter360.chart') }}</h3>
      <EChart :option="chart" :label="t('meter360.chart')" height="180px" />
      <div class="row wrap sm" style="gap: 10px">
        <span v-for="f in flags" :key="f" class="row" style="gap: 4px"><i class="q" :class="`q${f === 'M' ? 'M' : f}`" style="width: 12px; height: 12px" />{{ t(`meter360.quality.${f}`) }}</span>
      </div>
    </section>

    <section>
      <h3>{{ t('meter360.channels') }}</h3>
      <div class="scroll">
        <table>
          <thead><tr><th>{{ t('meter360.columns.code') }}</th><th>{{ t('meter360.columns.channel') }}</th><th>{{ t('meter360.columns.uom') }}</th><th>{{ t('meter360.columns.kind') }}</th><th>{{ t('meter360.columns.interval') }}</th><th>{{ t('meter360.columns.dialMax') }}</th></tr></thead>
          <tbody>
            <tr v-for="c in d.detail.channels" :key="c.id">
              <td class="mono"><bdi>{{ c.mcCode }}</bdi></td><td>{{ c.channelCode }}</td><td>{{ c.uomCode }}</td><td>{{ t(`cfg.kind.${c.channelKind}`) }}</td>
              <td>{{ c.intervalMinutes ? t('cfg.minutes', { n: c.intervalMinutes }) : '' }}</td><td>{{ c.dialMax !== null ? formatNumber(c.dialMax, locale, 3) : '' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <section>
      <h3>{{ t('meter360.installs') }}</h3>
      <div class="scroll">
        <table>
          <thead><tr><th>{{ t('inst.columns.event') }}</th><th>{{ t('inst.columns.sp') }}</th><th>{{ t('inst.columns.from') }}</th><th>{{ t('inst.columns.to') }}</th><th>{{ t('inst.columns.startRead') }}</th><th>{{ t('inst.columns.endRead') }}</th><th>{{ t('inst.columns.reason') }}</th></tr></thead>
          <tbody>
            <tr v-for="i in d.detail.installations" :key="i.id">
              <td>{{ t(`inst.event.${i.eventType}`, i.eventType) }}</td>
              <td><button type="button" class="linkbtn" @click="openServicePoint(router, i.spNo)">{{ i.spNo }}</button></td>
              <td>{{ formatInstant(i.effectiveFromUtc, locale, session.timeZone) }}</td>
              <td>{{ i.effectiveToUtc ? formatInstant(i.effectiveToUtc, locale, session.timeZone) : '' }}</td>
              <td>{{ i.startRead ?? '' }}</td><td>{{ i.endRead ?? '' }}</td><td>{{ i.removalReason ?? i.installReason ?? '' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <section v-if="d.recent">
      <h3>{{ t('meter360.recent') }}</h3>
      <div class="scroll">
        <table>
          <thead><tr><th>{{ t('meter360.columns.date') }}</th><th>{{ t('meter360.columns.channel') }}</th><th>{{ t('field.status') }}</th><th>{{ t('meter360.columns.total') }}</th><th>{{ t('meter360.columns.version') }}</th></tr></thead>
          <tbody>
            <tr v-for="m in d.recent.items" :key="m.id" class="click" tabindex="0" @click="openMeasurement(router, m.mcId, m.readDate, `${m.meterNo} ${m.channelCode} ${m.readDate}`, m.meterNo)">
              <td>{{ formatDate(m.readDate, locale) }}</td><td>{{ m.channelCode }}</td>
              <td><span class="chip" :class="statusTone(m.status)">{{ t(`statusLabel.${m.status}`, m.status) }}</span></td>
              <td>{{ formatNumber(m.totalValue, locale, 3) }} {{ m.uomCode }}</td><td>v{{ m.versionNo }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <section v-if="d.exceptions">
      <h3>{{ t('meter360.exceptions') }}</h3>
      <p v-if="!d.exceptions.items.length" class="sm mut">{{ t('states.empty') }}</p>
      <div v-else class="scroll">
        <table>
          <thead><tr><th>{{ t('common.id') }}</th><th>{{ t('meter360.columns.rule') }}</th><th>{{ t('field.status') }}</th><th>{{ t('meter360.columns.date') }}</th><th>{{ t('meter360.columns.message') }}</th></tr></thead>
          <tbody>
            <tr v-for="e in d.exceptions.items" :key="e.id" class="click" tabindex="0" @click="openException(router, e.exceptionNo)">
              <td class="mono"><bdi>{{ e.exceptionNo }}</bdi></td>
              <td><span class="chip" :class="e.severity === 'ERROR' ? 'bad' : 'warn'">{{ e.ruleCode }}</span></td>
              <td>{{ t(`statusLabel.${e.status}`, e.status) }}</td><td>{{ formatDate(e.readDate, locale) }}</td><td>{{ e.message }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  </div>
</template>
