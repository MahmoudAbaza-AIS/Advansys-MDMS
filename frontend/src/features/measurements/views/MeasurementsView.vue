<script setup lang="ts">
import { watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { addDays, formatDate, formatNumber, todayIn } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';

/** Prototype Measurements (index.html 718-727) on GET /measurements (date, service, channel, status incl. Missing). */
const { t, locale } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const api = getApi();
const d1 = addDays(todayIn(session.timeZone), -1);
const list = usePagedList(
  (q, s) => api.searchMeasurementsFull({ ...q, from: q.date || undefined, to: q.date || undefined }, s),
  { q: '', date: d1, serviceType: '', channel: 'primary', status: '' },
);
const STATUSES = ['FINAL', 'PENDING', 'REJECTED', 'MISSING'];
const summary = useAsync(async (s) => {
  const f = list.filters;
  const counts = await Promise.all(
    STATUSES.map(async (st) => [st, (await api.searchMeasurementsFull({ from: f.date, to: f.date, serviceType: f.serviceType || undefined, channel: f.channel || undefined, status: st, size: 1 }, s)).total] as const),
  );
  return Object.fromEntries(counts) as Record<string, number>;
});
watch(() => [list.filters.date, list.filters.serviceType, list.filters.channel], () => void summary.load());
watch(() => dialogs.stack.length, (n) => n === 0 && (list.load(), summary.load()));

function open(m: { mcId: number; readDate: string; meterNo: string; channelCode: string }): void {
  dialogs.open('measurement', `${m.mcId}|${m.readDate}`, `${m.meterNo} · ${m.channelCode} · ${formatDate(m.readDate, locale.value)}`);
}
</script>

<template>
  <PageHeader :title="t('meas.title')" :context="t('meas.subtitle')" />
  <div class="row wrap" style="gap: 8px; margin-bottom: 10px" data-testid="meas-summary">
    <span class="sm mut">{{ t('meas.summary') }}:</span>
    <button v-for="st in STATUSES" :key="st" type="button" class="chip" :class="[statusTone(st === 'MISSING' ? 'ERROR' : st), { on: list.filters.status === st }]" @click="list.filters.status = list.filters.status === st ? '' : st">
      {{ t(`statusLabel.${st}`) }} {{ formatNumber(summary.data.value?.[st] ?? null, locale) }}
    </button>
    <span class="row sm" style="gap: 6px">
      <i v-for="q in ['V', 'E', 'D', 'R', 'P']" :key="q" class="q" :class="`q${q}`" :title="t(`meter360.quality.${q}`)">{{ q }}</i>
    </span>
  </div>
  <div class="filters">
    <input v-model="list.filters.date" type="date" :aria-label="t('meas.columns.date')" />
    <input v-model="list.filters.q" type="search" :placeholder="t('list.text')" :aria-label="t('list.text')" />
    <select v-model="list.filters.serviceType" :aria-label="t('field.serviceType')">
      <option value="">{{ t('service.all') }}</option>
      <option value="E">{{ t('service.E') }}</option>
      <option value="W">{{ t('service.W') }}</option>
    </select>
    <select v-model="list.filters.channel" :aria-label="t('meas.columns.channel')">
      <option value="primary">{{ t('meas.channel.primary') }}</option>
      <option value="register">{{ t('meas.channel.register') }}</option>
      <option value="all">{{ t('meas.channel.all') }}</option>
    </select>
  </div>
  <AsyncState v-if="list.error.value" kind="error" :message="list.error.value.message || t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="meas-table">
      <thead>
        <tr><th>{{ t('meas.columns.date') }}</th><th>{{ t('meas.columns.meter') }}</th><th>{{ t('meas.columns.channel') }}</th><th>{{ t('meas.columns.value') }}</th><th>{{ t('meas.columns.quality') }}</th><th>{{ t('meas.columns.status') }}</th><th>{{ t('meas.columns.version') }}</th></tr>
      </thead>
      <tbody>
        <tr v-for="m in list.rows.value" :key="`${m.mcId}-${m.readDate}`" class="click" tabindex="0" @click="open(m)" @keydown.enter="open(m)">
          <td>{{ formatDate(m.readDate, locale) }}</td>
          <td class="mono"><bdi>{{ m.meterNo }}</bdi></td>
          <td>{{ m.channelCode }}</td>
          <td>{{ m.status === 'MISSING' ? '' : `${formatNumber(m.totalValue, locale, 3)} ${m.uomCode}` }}</td>
          <td class="sm">
            <template v-if="m.status !== 'MISSING'">
              <i v-if="m.estimatedCount" class="q qE">E {{ m.estimatedCount }}</i>
              <i v-if="m.editedCount" class="q qD">D {{ m.editedCount }}</i>
              <i v-if="m.rejectedCount" class="q qR">R {{ m.rejectedCount }}</i>
              <i v-if="m.missingCount" class="q qP">P {{ m.missingCount }}</i>
              <i v-if="!m.estimatedCount && !m.editedCount && !m.rejectedCount && !m.missingCount" class="q qV">V</i>
            </template>
          </td>
          <td><span class="chip" :class="statusTone(m.status === 'MISSING' ? 'ERROR' : m.status)">{{ t(`statusLabel.${m.status}`, m.status) }}</span></td>
          <td>{{ m.versionNo ? `v${m.versionNo}` : '' }}</td>
        </tr>
        <tr v-if="!list.loading.value && list.rows.value.length === 0"><td colspan="7" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
