<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { InstallationDto } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { openMeter, openServicePoint } from '@/shared/dialogs/openDetail';
import { formatInstant, todayIn } from '@/shared/formatting/format';
import { useNotify } from '@/shared/ui/notify';
import { toLocalInput } from '../lookups';

/** Prototype Installations (index.html 610-616): event list, "which meter was at SP on date", record event. */
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const list = usePagedList((q, signal) => getApi().searchInstallations(q, signal), { q: '', state: '', eventType: '' });
watch(() => dialogs.stack.length, (n) => n === 0 && list.load());

const filter = computed({
  get: () => list.filters.state || list.filters.eventType || '',
  set: (v: string) => {
    list.filters.state = v === 'current' || v === 'ended' ? v : '';
    list.filters.eventType = v === 'INSTALL' || v === 'EXCHANGE' ? v : '';
  },
});

const lookupSp = ref('');
const lookupDate = ref(todayIn(session.timeZone));
const lookupResult = ref<InstallationDto | null | undefined>(undefined);
const localDate = (iso: string) => toLocalInput(iso, session.timeZone).slice(0, 10);

async function lookup(): Promise<void> {
  if (!lookupSp.value.trim()) return;
  try {
    const all = await getApi().listInstallations({ spNo: lookupSp.value.trim() });
    const day = lookupDate.value;
    lookupResult.value = all.find((i) => localDate(i.effectiveFromUtc) <= day && (!i.effectiveToUtc || localDate(i.effectiveToUtc) > day)) ?? null;
  } catch (e) {
    notify.error(e);
  }
}
</script>

<template>
  <PageHeader :title="t('inst.title')" :context="t('inst.subtitle')">
    <template #actions>
      <button v-if="can(session.permissions, 'inst.edit')" type="button" class="btn pri" data-testid="inst-record" @click="dialogs.open('install-form', 'new', t('instForm.title'))">{{ t('inst.record') }}</button>
    </template>
  </PageHeader>

  <form class="card row wrap" style="gap: 10px; align-items: end; margin-bottom: 14px" @submit.prevent="lookup">
    <h3 class="full" style="flex-basis: 100%">{{ t('inst.lookup') }}</h3>
    <label class="fld">{{ t('field.spNo') }}<input v-model="lookupSp" data-testid="lookup-sp" /></label>
    <label class="fld">{{ t('meter360.columns.date') }}<input v-model="lookupDate" type="date" /></label>
    <button type="submit" class="btn">{{ t('inst.lookupFind') }}</button>
    <p v-if="lookupResult !== undefined" class="full" style="flex-basis: 100%" data-testid="lookup-result">
      <template v-if="lookupResult">
        <button type="button" class="linkbtn" @click="openMeter(router, lookupResult.meterNo)">{{ lookupResult.meterNo }}</button>
        {{ t('inst.lookupResult', { meter: '', from: formatInstant(lookupResult.effectiveFromUtc, locale, session.timeZone), to: lookupResult.effectiveToUtc ? t('inst.until', { to: formatInstant(lookupResult.effectiveToUtc, locale, session.timeZone) }) : '' }) }}
      </template>
      <span v-else class="mut">{{ t('inst.lookupNone') }}</span>
    </p>
  </form>

  <div class="filters">
    <input v-model="list.filters.q" type="search" :placeholder="t('list.text')" :aria-label="t('list.text')" />
    <select v-model="filter" :aria-label="t('inst.columns.event')">
      <option v-for="s in ['', 'current', 'ended', 'INSTALL', 'EXCHANGE']" :key="s" :value="s">{{ t(`inst.state.${s || 'all'}`) }}</option>
    </select>
  </div>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="inst-table">
      <thead>
        <tr>
          <th>{{ t('inst.columns.event') }}</th><th>{{ t('inst.columns.meter') }}</th><th>{{ t('inst.columns.sp') }}</th><th>{{ t('inst.columns.from') }}</th><th>{{ t('inst.columns.to') }}</th>
          <th>{{ t('inst.columns.startRead') }}</th><th>{{ t('inst.columns.endRead') }}</th><th>{{ t('inst.columns.replaced') }}</th><th>{{ t('inst.columns.reason') }}</th><th>{{ t('inst.columns.by') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="i in list.rows.value" :key="i.id">
          <td>{{ t(`inst.event.${i.eventType}`, i.eventType) }}</td>
          <td><button type="button" class="linkbtn mono" @click="openMeter(router, i.meterNo)">{{ i.meterNo }}</button></td>
          <td><button type="button" class="linkbtn mono" @click="openServicePoint(router, i.spNo)">{{ i.spNo }}</button></td>
          <td>{{ formatInstant(i.effectiveFromUtc, locale, session.timeZone) }}</td>
          <td>{{ i.effectiveToUtc ? formatInstant(i.effectiveToUtc, locale, session.timeZone) : '' }}</td>
          <td>{{ i.startRead ?? '' }}</td><td>{{ i.endRead ?? '' }}</td><td class="mono">{{ i.replacedMeterNo ?? '' }}</td>
          <td>{{ i.removalReason ?? i.installReason ?? '' }}</td><td>{{ i.createdBy ?? '' }}</td>
        </tr>
        <tr v-if="!list.loading.value && list.rows.value.length === 0"><td colspan="10" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
