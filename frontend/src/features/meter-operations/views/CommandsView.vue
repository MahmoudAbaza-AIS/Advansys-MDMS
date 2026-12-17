<script setup lang="ts">
import { computed, reactive } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { RemoteCommand } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { usePagedList } from '@/shared/composables/usePagedList';
import { openMeter } from '@/shared/dialogs/openDetail';
import { formatInstant } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** Remote commands with four-eyes approval (decision 18/24, absent from the prototype) on /commands. */
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const notify = useNotify();
const api = getApi();
const TYPES = ['ON_DEMAND_READ', 'DISCONNECT', 'RECONNECT', 'TIME_SYNC'];
const list = usePagedList((q, s) => api.listCommands({ ...q, status: q.view === 'waiting' ? 'PENDING_APPROVAL' : q.status || undefined }, s), { q: '', status: '', view: '', meterNo: '' });
const form = reactive({ meterNo: '', commandType: 'ON_DEMAND_READ', reason: '' });
const canRequest = computed(() => can(session.permissions, 'cmd.request'));
const canApprove = computed(() => can(session.permissions, 'cmd.approve'));
const me = computed(() => session.user?.username ?? '');
const rows = computed(() => (list.filters.view === 'waiting' ? list.rows.value.filter((c) => c.requestedBy !== me.value) : list.rows.value));

async function run(fn: () => Promise<RemoteCommand>, ok: (c: RemoteCommand) => string): Promise<void> {
  try {
    const c = await fn();
    notify.ok(ok(c));
    await list.load();
  } catch (e) {
    notify.error(e);
  }
}

async function request(): Promise<void> {
  if (!form.meterNo.trim() || !form.reason.trim()) return notify.warn(t('common.required'));
  await run(() => api.requestCommand(form.meterNo.trim(), form.commandType, form.reason.trim()), (c) => t('cmd.requested', { no: c.commandNo }));
  form.reason = '';
}

function reject(c: RemoteCommand): void {
  const reason = window.prompt(t('cmd.rejectReason'))?.trim();
  if (!reason) return;
  void run(() => api.rejectCommand(c.id, c.rowVersion, reason), (x) => `${x.commandNo}: ${t(`statusLabel.${x.status}`, x.status)}`);
}
</script>

<template>
  <PageHeader :title="t('cmd.title')" :context="t('cmd.subtitle')" />
  <form v-if="canRequest" class="card row wrap" style="gap: 10px; align-items: end; margin-bottom: 14px" data-testid="cmd-request" @submit.prevent="request">
    <label class="fld">{{ t('events.columns.meter') }}<input v-model="form.meterNo" name="meterNo" /></label>
    <label class="fld">
      {{ t('cmd.type') }}
      <select v-model="form.commandType" name="commandType">
        <option v-for="x in TYPES" :key="x" :value="x">{{ t(`cmd.types.${x}`) }}</option>
      </select>
    </label>
    <label class="fld" style="flex: 1 1 240px">{{ t('cmd.reason') }}<input v-model="form.reason" name="reason" /></label>
    <button type="submit" class="btn pri">{{ t('cmd.request') }}</button>
    <p class="sm mut" style="flex-basis: 100%; margin: 0">{{ t('cmd.fourEyes') }}</p>
  </form>
  <div class="filters">
    <input v-model="list.filters.meterNo" type="search" :placeholder="t('events.columns.meter')" :aria-label="t('events.columns.meter')" />
    <select v-model="list.filters.view" :aria-label="t('cmd.waiting')">
      <option value="">{{ t('list.all') }}</option>
      <option v-if="canApprove" value="waiting">{{ t('cmd.waiting') }}</option>
    </select>
    <select v-if="list.filters.view !== 'waiting'" v-model="list.filters.status" :aria-label="t('cmd.columns.status')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="s in ['PENDING_APPROVAL', 'APPROVED', 'DISPATCHED', 'COMPLETED', 'FAILED', 'REJECTED', 'CANCELLED', 'EXPIRED']" :key="s" :value="s">{{ t(`statusLabel.${s}`) }}</option>
    </select>
  </div>
  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="cmd-table">
      <thead>
        <tr><th>{{ t('cmd.columns.no') }}</th><th>{{ t('cmd.columns.meter') }}</th><th>{{ t('cmd.columns.type') }}</th><th>{{ t('cmd.columns.status') }}</th><th>{{ t('cmd.columns.requestedBy') }}</th><th>{{ t('cmd.columns.at') }}</th><th>{{ t('cmd.columns.approvedBy') }}</th><th>{{ t('cmd.columns.result') }}</th><th /></tr>
      </thead>
      <tbody>
        <tr v-for="c in rows" :key="c.id">
          <td class="mono">{{ c.commandNo }}</td>
          <td><button type="button" class="linkbtn mono" @click="openMeter(router, c.meterNo)">{{ c.meterNo }}</button></td>
          <td>{{ t(`cmd.types.${c.commandType}`, c.commandType) }}<br /><span class="sm mut">{{ c.reason }}</span></td>
          <td><span class="chip" :class="statusTone(c.status === 'PENDING_APPROVAL' ? 'PENDING' : c.status === 'COMPLETED' ? 'DONE' : c.status)">{{ t(`statusLabel.${c.status}`, c.status) }}</span></td>
          <td>{{ c.requestedBy }}</td>
          <td>{{ formatInstant(c.requestedAtUtc, locale, session.timeZone) }}</td>
          <td>{{ c.approvedBy ?? '' }}{{ c.rejectedReason ? ` · ${c.rejectedReason}` : '' }}</td>
          <td class="sm">{{ c.resultCode ?? '' }} {{ c.resultText ?? '' }}</td>
          <td class="row" style="gap: 4px">
            <template v-if="c.status === 'PENDING_APPROVAL'">
              <button v-if="canApprove && c.requestedBy !== me" type="button" class="btn sm pri" :data-testid="`approve-${c.commandNo}`" @click="run(() => api.approveCommand(c.id, c.rowVersion), (x) => `${x.commandNo}: ${t(`statusLabel.${x.status}`, x.status)}`)">{{ t('cmd.approve') }}</button>
              <button v-if="canApprove && c.requestedBy !== me" type="button" class="btn sm" @click="reject(c)">{{ t('cmd.reject') }}</button>
              <button v-if="canRequest && c.requestedBy === me" type="button" class="btn sm" @click="run(() => api.cancelCommand(c.id, c.rowVersion), (x) => `${x.commandNo}: ${t(`statusLabel.${x.status}`, x.status)}`)">{{ t('cmd.cancel') }}</button>
            </template>
          </td>
        </tr>
        <tr v-if="!list.loading.value && rows.length === 0"><td colspan="9" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
