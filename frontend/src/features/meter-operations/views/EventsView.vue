<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { usePagedList } from '@/shared/composables/usePagedList';
import { openMeter } from '@/shared/dialogs/openDetail';
import { formatInstant } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** Device events (decision 18/24, absent from the prototype) on GET /events; acknowledgement with event.ack. */
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const notify = useNotify();
const api = getApi();
const list = usePagedList((q, s) => api.listEvents(q, s), { q: '', severity: '', status: '', meterNo: '' });
const selected = ref<number[]>([]);
const note = ref('');
const canAck = computed(() => can(session.permissions, 'event.ack'));

async function acknowledge(): Promise<void> {
  try {
    const n = await api.acknowledgeEvents(selected.value, note.value.trim() || null);
    notify.ok(t('events.acknowledged', { n }));
    selected.value = [];
    note.value = '';
    await list.load();
  } catch (e) {
    notify.error(e);
  }
}
</script>

<template>
  <PageHeader :title="t('events.title')" :context="t('events.subtitle')" />
  <div class="filters">
    <input v-model="list.filters.meterNo" type="search" :placeholder="t('events.columns.meter')" :aria-label="t('events.columns.meter')" />
    <select v-model="list.filters.severity" :aria-label="t('events.columns.severity')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="s in ['CRITICAL', 'WARNING', 'INFO']" :key="s" :value="s">{{ t(`severity.${s}`) }}</option>
    </select>
    <select v-model="list.filters.status" :aria-label="t('events.columns.status')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="s in ['NEW', 'ACKNOWLEDGED']" :key="s" :value="s">{{ t(`statusLabel.${s}`) }}</option>
    </select>
  </div>
  <div v-if="canAck" class="row wrap" style="gap: 8px; margin-bottom: 10px">
    <input v-model="note" :placeholder="t('events.note')" :aria-label="t('events.note')" />
    <button type="button" class="btn pri" :disabled="!selected.length" data-testid="ack" @click="acknowledge">{{ t('events.acknowledge') }} ({{ selected.length }})</button>
  </div>
  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="events-table">
      <thead>
        <tr><th v-if="canAck" /><th>{{ t('events.columns.time') }}</th><th>{{ t('events.columns.meter') }}</th><th>{{ t('events.columns.code') }}</th><th>{{ t('events.columns.severity') }}</th><th>{{ t('events.columns.status') }}</th><th>{{ t('events.columns.details') }}</th><th>{{ t('events.columns.ack') }}</th></tr>
      </thead>
      <tbody>
        <tr v-for="e in list.rows.value" :key="e.id">
          <td v-if="canAck"><input v-if="e.status === 'NEW'" v-model="selected" type="checkbox" :value="e.id" :aria-label="e.eventRef" /></td>
          <td>{{ formatInstant(e.occurredAtUtc, locale, session.timeZone) }}</td>
          <td><button type="button" class="linkbtn mono" @click="openMeter(router, e.meterNo)">{{ e.meterNo }}</button></td>
          <td>{{ e.eventCode }}</td>
          <td><span class="chip" :class="e.severity === 'CRITICAL' ? 'bad' : e.severity === 'WARNING' ? 'warn' : ''">{{ t(`severity.${e.severity}`, e.severity) }}</span></td>
          <td><span class="chip" :class="statusTone(e.status === 'ACKNOWLEDGED' ? 'RESOLVED' : 'OPEN')">{{ t(`statusLabel.${e.status}`, e.status) }}</span></td>
          <td class="sm">{{ e.details ?? '' }}</td>
          <td class="sm">{{ e.acknowledgedBy ?? '' }}{{ e.ackNote ? ` · ${e.ackNote}` : '' }}</td>
        </tr>
        <tr v-if="!list.loading.value && list.rows.value.length === 0"><td :colspan="canAck ? 8 : 7" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
