<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useConfirm } from 'primevue/useconfirm';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { OutboxDto } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { formatInstant } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';
import { retryAllFailedDeliveries } from '@/features/usage/bulk';

/** Billing delivery monitor on GET /outbox; retries use POST /outbox/{id}/retry. */
const STATUSES = ['PENDING', 'SENDING', 'SENT', 'ACKED', 'FAILED', 'DEAD'];
const { t, locale } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const confirm = useConfirm();
const api = getApi();
const canSend = computed(() => can(session.permissions, 'out.send'));
const list = usePagedList((q, s) => api.listOutbox({ ...q, status: q.status || undefined }, s), { q: '', status: '' });
const selected = ref<number[]>([]);
const busy = ref(false);
const retryable = (o: OutboxDto) => o.status === 'FAILED' || o.status === 'DEAD';

async function retry(ids: number[]): Promise<void> {
  busy.value = true;
  let ok = 0;
  let failed = 0;
  for (const id of ids) {
    try {
      await api.retryOutbox(id);
      ok++;
    } catch (e) {
      failed++;
      if (ids.length === 1) notify.error(e);
    }
  }
  if (failed && ids.length > 1) notify.warn(t('usage.bulk.retried', { n: ok }), t('usage.bulk.failed', { n: failed, detail: '' }));
  else if (ok) notify.ok(t('usage.bulk.retried', { n: ok }));
  selected.value = [];
  busy.value = false;
  await list.load();
}

function retryAll(): void {
  confirm.require({
    header: t('usage.retryAll'),
    message: t('usage.bulk.retryConfirm'),
    acceptLabel: t('common.confirm'),
    rejectLabel: t('common.cancel'),
    accept: async () => {
      busy.value = true;
      try {
        const r = await retryAllFailedDeliveries();
        if (r.done === 0 && r.failed === 0) notify.info(t('usage.bulk.nothing'));
        else notify.ok(t('usage.bulk.retried', { n: r.done }));
        await list.load();
      } catch (e) {
        notify.error(e);
      } finally {
        busy.value = false;
      }
    },
  });
}

/** The idempotency key starts with the service point number (service point | period start | period end | version). */
const spOf = (key: string) => key.split('|')[0] ?? '';
</script>

<template>
  <PageHeader :title="t('billing.title')" :context="t('billing.subtitle')" :reqs="['FR-OUT-003']">
    <template v-if="canSend" #actions>
      <button type="button" class="btn pri" :disabled="busy || !selected.length" data-testid="billing-retry-selected" @click="retry(selected)">
        {{ t('billing.retrySelected', { n: selected.length }) }}
      </button>
      <button type="button" class="btn" :disabled="busy" data-testid="billing-retry-all" @click="retryAll">{{ t('usage.retryAll') }}</button>
    </template>
  </PageHeader>

  <div class="filters">
    <input v-model="list.filters.q" type="search" :placeholder="t('billing.searchPlaceholder')" :aria-label="t('billing.searchPlaceholder')" />
    <select v-model="list.filters.status" :aria-label="t('field.status')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="s in STATUSES" :key="s" :value="s">{{ t(`statusLabel.${s}`, s) }}</option>
    </select>
  </div>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :correlation-id="list.error.value.correlationId" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="billing-table">
      <thead>
        <tr>
          <th v-if="canSend" />
          <th>{{ t('billing.outbox') }}</th>
          <th>{{ t('field.spNo') }}</th>
          <th>{{ t('billing.key') }}</th>
          <th>{{ t('billing.transaction') }}</th>
          <th>{{ t('field.status') }}</th>
          <th class="n">{{ t('billing.attempts') }}</th>
          <th>{{ t('billing.lastError') }}</th>
          <th>{{ t('billing.ack') }}</th>
          <th>{{ t('billing.nextRetry') }}</th>
          <th v-if="canSend" />
        </tr>
      </thead>
      <tbody>
        <tr v-for="o in list.rows.value" :key="o.id">
          <td v-if="canSend"><input v-if="retryable(o)" v-model="selected" type="checkbox" :value="o.id" :aria-label="t('billing.retryOne', { id: o.id })" /></td>
          <td class="mono">{{ o.id }}</td>
          <td><bdi>{{ spOf(o.idempotencyKey) }}</bdi></td>
          <td class="mono sm"><bdi>{{ o.idempotencyKey }}</bdi></td>
          <td>
            <button v-if="can(session.permissions, 'usage.view')" type="button" class="linkbtn" @click="dialogs.open('usage', String(o.usageTxnId), t('billing.transaction') + ' ' + o.usageTxnId)">{{ o.usageTxnId }}</button>
            <span v-else>{{ o.usageTxnId }}</span>
          </td>
          <td><span class="chip" :class="statusTone(o.status)">{{ t(`statusLabel.${o.status}`, o.status) }}</span></td>
          <td class="n">{{ o.attemptCount }}</td>
          <td class="sm">{{ o.lastError ?? '' }}</td>
          <td class="mono sm">{{ o.ackRef ?? '' }}</td>
          <td class="nw sm">{{ o.nextAttemptUtc ? formatInstant(o.nextAttemptUtc, locale, session.timeZone) : '' }}</td>
          <td v-if="canSend">
            <button v-if="retryable(o)" type="button" class="btn sm" :disabled="busy" :data-testid="`billing-retry-${o.id}`" @click="retry([o.id])">{{ t('usageDlg.retry') }}</button>
          </td>
        </tr>
        <tr v-if="!list.loading.value && !list.rows.value.length"><td :colspan="canSend ? 11 : 9" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
