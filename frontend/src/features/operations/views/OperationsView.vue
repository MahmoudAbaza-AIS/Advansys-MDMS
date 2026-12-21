<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useConfirm } from 'primevue/useconfirm';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { formatInstant, formatNumber } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';
import { retryAllFailedDeliveries } from '@/features/usage/bulk';

/** Prototype Interfaces (index.html 826-838) on GET /admin/interfaces and /admin/interface-messages. */
const OUTCOMES = ['ACCEPTED', 'REJECTED', 'DUPLICATE', 'DELIVERED', 'SENT', 'FAILED', 'DEAD'];
const { t, locale } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const confirm = useConfirm();
const api = getApi();

const interfaces = useAsync((s) => api.listInterfaces(s));
const list = usePagedList(
  (q, s) => api.listInterfaceMessages({ ...q, interfaceCode: q.interfaceCode || undefined, outcome: q.outcome || undefined, corrId: q.corrId || undefined }, s),
  { q: '', interfaceCode: '', outcome: '', corrId: '' },
);
const canSync = computed(() => can(session.permissions, 'sync.write'));
const canSend = computed(() => can(session.permissions, 'out.send'));
const busy = ref(false);

function retryFailed(): void {
  confirm.require({
    header: t('ops.retryFailed'),
    message: t('usage.bulk.retryConfirm'),
    acceptLabel: t('common.confirm'),
    rejectLabel: t('common.cancel'),
    accept: async () => {
      busy.value = true;
      try {
        const r = await retryAllFailedDeliveries();
        if (r.done === 0 && r.failed === 0) notify.info(t('usage.bulk.nothing'));
        else if (r.failed) notify.warn(t('usage.bulk.retried', { n: r.done }), t('usage.bulk.failed', { n: r.failed, detail: r.errors.slice(0, 3).join('; ') }));
        else notify.ok(t('usage.bulk.retried', { n: r.done }));
        await Promise.all([interfaces.load(), list.load()]);
      } catch (e) {
        notify.error(e);
      } finally {
        busy.value = false;
      }
    },
  });
}

function openMessage(id: number, ref: string | null, corr: string | null): void {
  // The message dialog looks the message up by its reference; messages without one are found by correlation id.
  const key = ref || corr || String(id);
  dialogs.open('message', key, ref || corr || String(id));
}

function filterInterface(code: string): void {
  list.filters.interfaceCode = list.filters.interfaceCode === code ? '' : code;
}
</script>

<template>
  <PageHeader :title="t('ops.title')" :context="t('ops.subtitle')" :reqs="['6 IF-01…IF-05', 'FR-MEAS-006', 'FR-OUT-003']" />

  <AsyncState v-if="interfaces.error.value" kind="error" :message="t(`errors.${interfaces.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="interfaces.load()" />
  <div v-else class="grid g3" style="margin-bottom: 18px" data-testid="interface-cards">
    <div v-for="f in interfaces.data.value ?? []" :key="f.code" class="card" :class="{ click: true }" :data-testid="`if-${f.code}`">
      <h3>
        <button type="button" class="linkbtn mono" :aria-label="t('ops.filterBy', { code: f.code })" @click="filterInterface(f.code)">{{ f.code }}</button>
        {{ f.name }}
        <span class="tbd" :title="t('ops.tbdTitle')">TBD</span>
      </h3>
      <dl class="facts" style="grid-template-columns: repeat(2, minmax(0, 1fr))">
        <div><dt>{{ t('ops.direction') }}</dt><dd>{{ f.sourceName }} → {{ f.targetName }} ({{ t(`ops.directions.${f.direction}`, f.direction) }})</dd></div>
        <div><dt>{{ t('ops.protocol') }}</dt><dd>{{ f.protocol }}</dd></div>
        <div>
          <dt>{{ t('ops.last24h') }}</dt>
          <dd>
            {{ t('ops.messages', { n: formatNumber(f.last24h, locale) }) }} ·
            <span :class="{ 'bad-t': f.failed24h > 0 }">{{ t('ops.failed', { n: formatNumber(f.failed24h, locale) }) }}</span>
          </dd>
        </div>
        <div><dt>{{ t('field.status') }}</dt><dd><span class="chip" :class="f.isActive ? 'ok' : ''">{{ f.isActive ? t('statusLabel.ACTIVE') : t('ops.inactive') }}</span></dd></div>
      </dl>
      <RouterLink v-if="f.code === 'IF-01' || f.code === 'IF-02'" class="btn sm" to="/ingestion">{{ t('ops.openIngestion') }}</RouterLink>
      <button v-else-if="f.code === 'IF-03' && canSync" type="button" class="btn sm" data-testid="if-sync" @click="dialogs.open('sync', 'IF-03', t('ops.sync.title'))">{{ t('ops.sync.run') }}</button>
      <span v-else-if="f.code === 'IF-03'" class="sm mut">{{ t('ops.sync.noPermission') }}</span>
      <button v-else-if="f.code === 'IF-04' && canSend" type="button" class="btn sm" :disabled="busy" data-testid="if-retry" @click="retryFailed">{{ t('ops.retryFailed') }}</button>
      <RouterLink v-else-if="f.code === 'IF-04'" class="btn sm" to="/billing/delivery">{{ t('billing.title') }}</RouterLink>
      <span v-else-if="f.code === 'IF-05'" class="sm mut">{{ t('ops.signInNote') }}</span>
    </div>
  </div>

  <h3>{{ t('ing.log') }}</h3>
  <div class="filters">
    <input v-model="list.filters.q" type="search" :placeholder="t('ops.searchPlaceholder')" :aria-label="t('ops.searchPlaceholder')" />
    <select v-model="list.filters.interfaceCode" :aria-label="t('ing.columns.interface')">
      <option value="">{{ t('ops.allInterfaces') }}</option>
      <option v-for="f in interfaces.data.value ?? []" :key="f.code" :value="f.code">{{ f.code }} {{ f.name }}</option>
    </select>
    <select v-model="list.filters.outcome" :aria-label="t('ing.columns.outcome')">
      <option value="">{{ t('ops.allOutcomes') }}</option>
      <option v-for="o in OUTCOMES" :key="o" :value="o">{{ t(`statusLabel.${o}`, o) }}</option>
    </select>
    <input v-model="list.filters.corrId" type="search" :placeholder="t('ing.columns.corr')" :aria-label="t('ing.columns.corr')" />
  </div>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="interface-messages">
      <thead>
        <tr>
          <th>{{ t('ing.columns.time') }}</th><th>{{ t('ing.columns.interface') }}</th><th>{{ t('ing.columns.message') }}</th><th>{{ t('ing.columns.corr') }}</th>
          <th>{{ t('ops.directionCol') }}</th><th>{{ t('ing.columns.entity') }}</th><th>{{ t('ing.columns.outcome') }}</th><th>{{ t('ing.columns.error') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr
          v-for="m in list.rows.value"
          :key="m.id"
          class="click"
          tabindex="0"
          @click="openMessage(m.id, m.messageRef, m.corrId)"
          @keydown.enter="openMessage(m.id, m.messageRef, m.corrId)"
        >
          <td class="mono sm nw">{{ formatInstant(m.createdAtUtc, locale, session.timeZone) }}</td>
          <td class="mono">{{ m.interfaceCode }}</td>
          <td class="mono sm"><bdi>{{ m.messageRef ?? '' }}</bdi></td>
          <td class="mono sm"><bdi>{{ m.corrId ?? '' }}</bdi></td>
          <td>{{ t(`ops.directions.${m.direction}`, m.direction) }}</td>
          <td class="nw">{{ m.entityRef ?? '' }}</td>
          <td><span class="chip" :class="statusTone(m.outcome)">{{ t(`statusLabel.${m.outcome}`, m.outcome) }}</span></td>
          <td class="sm">{{ m.errorText ?? '' }}</td>
        </tr>
        <tr v-if="!list.loading.value && !list.rows.value.length"><td colspan="8" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
