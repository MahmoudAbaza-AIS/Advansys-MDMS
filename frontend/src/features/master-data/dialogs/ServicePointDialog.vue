<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import type { EChartsOption } from 'echarts';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import type { DailyValue, InstallationDto } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import EChart from '@/shared/components/EChart.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { openException, openMeter, openUsage } from '@/shared/dialogs/openDetail';
import { addDays, formatDate, formatInstant, todayIn } from '@/shared/formatting/format';
import { cssVar, statusTone } from '@/shared/quality';
import { findDevice, findServicePoint, PRIMARY_CHANNEL, toLocalInput } from '../lookups';

/** Prototype service point 360° (index.html 635-646). Key = service point number. */
const props = defineProps<{ entryKey: string }>();
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const dialogs = useDialogs();
const api = getApi();
const today = todayIn(session.timeZone);
const from = addDays(today, -40);
const to = addDays(today, -1);
const onDate = ref(today);

/** Local business date of an instant in the display time zone. */
const localDate = (iso: string) => toLocalInput(iso, session.timeZone).slice(0, 10);

const res = useAsync(async (signal) => {
  const sp = await findServicePoint(props.entryKey, signal);
  if (!sp) throw new ApiError({ kind: 'not_found', message: t('sp360.notFound', { no: props.entryKey }), status: 404 });
  const installs = await api.listInstallations({ spNo: sp.spNo }, signal);
  // Each day uses the meter installed on that day: one daily series per installation in the window.
  const series: { meterNo: string; values: DailyValue[] }[] = [];
  if (can(session.permissions, 'meas.view')) {
    for (const inst of installs) {
      const start = localDate(inst.effectiveFromUtc);
      const end = inst.effectiveToUtc ? localDate(inst.effectiveToUtc) : to;
      if (end < from || start > to) continue;
      const dev = await findDevice(inst.meterNo, signal);
      if (!dev) continue;
      const detail = await api.getDevice(dev.id, signal);
      const primary = detail.channels.find((c) => c.channelCode === PRIMARY_CHANNEL[sp.serviceType]);
      if (!primary) continue;
      series.push({ meterNo: inst.meterNo, values: await api.getDaily(primary.id, start > from ? start : from, end < to ? end : to, signal) });
    }
  }
  const usage = can(session.permissions, 'usage.view') ? await api.listUsage({ spNo: sp.spNo, size: 10 }, signal) : null;
  const current = installs.find((i) => !i.effectiveToUtc)?.meterNo ?? null;
  const exceptions = current && can(session.permissions, 'exc.view') ? await api.listExceptions({ meterNo: current, size: 10 }, signal) : null;
  return { sp, installs, series, usage, exceptions };
});

const d = computed(() => res.data.value);

const chart = computed<EChartsOption>(() => {
  const days = Array.from({ length: 40 }, (_, i) => addDays(from, i));
  const total = new Map<string, number>();
  for (const s of d.value?.series ?? []) for (const v of s.values) if (v.totalValue !== null) total.set(v.readDate, (total.get(v.readDate) ?? 0) + v.totalValue);
  const exchanges = (d.value?.installs ?? []).filter((i) => i.eventType === 'EXCHANGE').map((i) => localDate(i.effectiveFromUtc)).filter((x) => x >= from && x <= to);
  const color = cssVar(d.value?.sp.serviceType === 'W' ? '--wa' : '--el');
  return {
    xAxis: { type: 'category', data: days.map((x) => formatDate(x, locale.value, 'short')), axisLabel: { fontSize: 10 } },
    yAxis: { type: 'value', splitLine: { lineStyle: { opacity: 0.25 } } },
    series: [
      {
        type: 'line',
        showSymbol: false,
        connectNulls: false,
        lineStyle: { color, width: 2 },
        itemStyle: { color },
        data: days.map((x) => (total.has(x) ? Math.round(total.get(x)! * 1000) / 1000 : null)),
        markLine: {
          symbol: 'none',
          label: { formatter: t('sp360.exchangeMarker') },
          lineStyle: { color: cssVar('--brand'), type: 'dashed' },
          data: exchanges.map((x) => ({ xAxis: formatDate(x, locale.value, 'short') })),
        },
      },
    ],
  };
});

/** "Meter on a given date" (prototype live lookup). */
const meterOnDate = computed<InstallationDto | null>(() => {
  const day = onDate.value;
  return (d.value?.installs ?? []).find((i) => localDate(i.effectiveFromUtc) <= day && (!i.effectiveToUtc || localDate(i.effectiveToUtc) > day)) ?? null;
});
const currentMeter = computed(() => d.value?.installs.find((i) => !i.effectiveToUtc)?.meterNo ?? null);
</script>

<template>
  <AsyncState v-if="res.loading.value && !d" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="res.error.value.message || t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-if="d" class="grid" data-testid="sp-360">
    <div class="row wrap" style="gap: 8px">
      <button v-if="can(session.permissions, 'md.edit')" type="button" class="btn" @click="dialogs.open('sp-form', d.sp.spNo, t('sp.edit', { no: d.sp.spNo }))">{{ t('common.edit') }}</button>
      <button v-if="!currentMeter && can(session.permissions, 'inst.edit')" type="button" class="btn pri" @click="dialogs.open('install-form', `install||${d.sp.spNo}`, t('instForm.title'))">
        {{ t('sp360.installMeter') }}
      </button>
      <button v-if="can(session.permissions, 'usage.run')" type="button" class="btn" @click="dialogs.closeAll(); router.push({ path: '/usage', query: { spNo: d.sp.spNo } })">{{ t('sp360.calculate') }}</button>
    </div>
    <p v-if="d.sp.masked" class="sm mut">{{ t('sp.masked') }}</p>

    <dl class="facts">
      <div><dt>{{ t('field.spNo') }}</dt><dd><bdi class="mono">{{ d.sp.spNo }}</bdi></dd></div>
      <div><dt>{{ t('field.serviceType') }}</dt><dd>{{ t(`service.${d.sp.serviceType}`) }}</dd></div>
      <div><dt>{{ t('field.status') }}</dt><dd><span class="chip" :class="statusTone(d.sp.status)">{{ t(`statusLabel.${d.sp.status}`) }}</span></dd></div>
      <div><dt>{{ t('field.customerName') }}</dt><dd>{{ d.sp.customerName ?? '•••' }}</dd></div>
      <div><dt>{{ t('field.addressLine') }}</dt><dd>{{ d.sp.addressLine ?? '•••' }}</dd></div>
      <div><dt>{{ t('field.districtCode') }}</dt><dd>{{ d.sp.districtCode }}</dd></div>
      <div><dt>{{ t('field.tariffCode') }}</dt><dd>{{ d.sp.tariffCode }}</dd></div>
      <div><dt>{{ t('field.accountNo') }}</dt><dd>{{ d.sp.accountNo ?? t('common.none') }}</dd></div>
      <div><dt>{{ t('field.premiseClass') }}</dt><dd>{{ t(`premise.${d.sp.premiseClass}`, d.sp.premiseClass) }}</dd></div>
      <div>
        <dt>{{ t('field.currentMeter') }}</dt>
        <dd>
          <button v-if="currentMeter" type="button" class="linkbtn" @click="openMeter(router, currentMeter)">{{ currentMeter }}</button>
          <span v-else>{{ t('common.none') }}</span>
        </dd>
      </div>
    </dl>

    <section v-if="can(session.permissions, 'meas.view')">
      <h3>{{ t('sp360.chart') }}</h3>
      <EChart :option="chart" :label="t('sp360.chart')" :unit="d.sp.serviceType === 'W' ? 'm³' : 'kWh'" height="200px" />
    </section>

    <section class="card">
      <h3>{{ t('sp360.onDate') }}</h3>
      <div class="row wrap" style="gap: 10px; align-items: center">
        <input v-model="onDate" type="date" :max="today" :aria-label="t('sp360.onDate')" data-testid="sp-on-date" />
        <span v-if="meterOnDate" data-testid="sp-on-date-result">
          <button type="button" class="linkbtn" @click="openMeter(router, meterOnDate.meterNo)">{{ meterOnDate.meterNo }}</button>
          ({{ formatInstant(meterOnDate.effectiveFromUtc, locale, session.timeZone) }})
        </span>
        <span v-else class="mut" data-testid="sp-on-date-result">{{ t('sp360.onDateNone') }}</span>
      </div>
    </section>

    <section>
      <h3>{{ t('meter360.installs') }}</h3>
      <div class="scroll">
        <table>
          <thead><tr><th>{{ t('inst.columns.event') }}</th><th>{{ t('inst.columns.meter') }}</th><th>{{ t('inst.columns.from') }}</th><th>{{ t('inst.columns.to') }}</th><th>{{ t('inst.columns.replaced') }}</th><th>{{ t('inst.columns.reason') }}</th></tr></thead>
          <tbody>
            <tr v-for="i in d.installs" :key="i.id">
              <td>{{ t(`inst.event.${i.eventType}`, i.eventType) }}</td>
              <td><button type="button" class="linkbtn" @click="openMeter(router, i.meterNo)">{{ i.meterNo }}</button></td>
              <td>{{ formatInstant(i.effectiveFromUtc, locale, session.timeZone) }}</td>
              <td>{{ i.effectiveToUtc ? formatInstant(i.effectiveToUtc, locale, session.timeZone) : '' }}</td>
              <td>{{ i.replacedMeterNo ?? '' }}</td><td>{{ i.removalReason ?? i.installReason ?? '' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <section v-if="d.usage">
      <h3>{{ t('sp360.usage') }}</h3>
      <p v-if="!d.usage.items.length" class="sm mut">{{ t('states.empty') }}</p>
      <div v-else class="scroll">
        <table>
          <thead><tr><th>{{ t('common.id') }}</th><th>{{ t('inst.columns.from') }}</th><th>{{ t('inst.columns.to') }}</th><th>{{ t('field.status') }}</th><th>{{ t('meter360.columns.version') }}</th></tr></thead>
          <tbody>
            <tr v-for="u in d.usage.items" :key="u.id" class="click" tabindex="0" @click="openUsage(router, u.txnNo)">
              <td class="mono"><bdi>{{ u.txnNo }}</bdi></td><td>{{ formatDate(u.periodStart, locale) }}</td><td>{{ formatDate(u.periodEnd, locale) }}</td>
              <td><span class="chip" :class="statusTone(u.status)">{{ t(`statusLabel.${u.status}`, u.status) }}</span></td><td>v{{ u.versionNo }}</td>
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
          <tbody>
            <tr v-for="e in d.exceptions.items" :key="e.id" class="click" tabindex="0" @click="openException(router, e.exceptionNo)">
              <td class="mono"><bdi>{{ e.exceptionNo }}</bdi></td>
              <td><span class="chip" :class="e.severity === 'ERROR' ? 'bad' : 'warn'">{{ e.ruleCode }}</span></td>
              <td>{{ formatDate(e.readDate, locale) }}</td><td>{{ e.message }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  </div>
</template>
