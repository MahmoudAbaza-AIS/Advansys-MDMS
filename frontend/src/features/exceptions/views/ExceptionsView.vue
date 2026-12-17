<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { formatDate, formatNumber } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** Prototype Exceptions queue (index.html 747-756): filters, bulk assign, age; rows open the work panel. */
const { t, locale } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const api = getApi();
const RULES = ['DEV', 'INST', 'UOM', 'CNT', 'NEG', 'SPK', 'MISS', 'ZERO', 'HILO', 'REG', 'SUM'];
const list = usePagedList(
  (q, s) =>
    api.listExceptions(
      {
        ...q,
        openOnly: q.state === 'active' ? true : undefined,
        status: q.state && q.state !== 'active' ? q.state : undefined,
        assignedTo: q.mine === '1' ? 'me' : undefined,
      },
      s,
    ),
  { q: '', state: 'active', severity: '', ruleCode: '', serviceType: '', mine: '' },
);
const selected = ref<number[]>([]);
const assignee = ref('');
const canAssign = computed(() => can(session.permissions, 'exc.assign'));
const assignees = useAsync((s) => api.listAssignees(s), { immediate: canAssign.value });
watch(() => dialogs.stack.length, (n) => n === 0 && list.load());
watch(() => list.rows.value, () => (selected.value = selected.value.filter((id) => list.rows.value.some((r) => r.id === id))));

const ageDays = (createdAtUtc: string) => Math.max(0, Math.floor((Date.now() - new Date(createdAtUtc).getTime()) / 86_400_000));

function selectPage(): void {
  selected.value = list.rows.value.filter((r) => ['OPEN', 'ASSIGNED', 'IN_PROGRESS'].includes(r.status)).map((r) => r.id);
}

async function assign(): Promise<void> {
  if (!assignee.value || !selected.value.length) return;
  try {
    const n = await api.assignExceptions(selected.value, assignee.value);
    notify.ok(t('exc.bulk.assigned', { n }));
    selected.value = [];
    await list.load();
  } catch (e) {
    notify.error(e);
  }
}
</script>

<template>
  <PageHeader :title="t('exc.title')" :context="t('exc.subtitle')" />
  <div class="filters">
    <input v-model="list.filters.q" type="search" :placeholder="t('list.text')" :aria-label="t('list.text')" />
    <select v-model="list.filters.state" :aria-label="t('exc.columns.status')">
      <option value="active">{{ t('exc.filters.active') }}</option>
      <option value="">{{ t('exc.filters.all') }}</option>
      <option v-for="s in ['OPEN', 'ASSIGNED', 'IN_PROGRESS', 'RESOLVED', 'WAIVED', 'CLOSED']" :key="s" :value="s">{{ t(`statusLabel.${s}`) }}</option>
    </select>
    <select v-model="list.filters.severity" :aria-label="t('exc.columns.severity')">
      <option value="">{{ t('list.all') }}</option>
      <option value="ERROR">{{ t('severity.ERROR') }}</option>
      <option value="WARNING">{{ t('severity.WARNING') }}</option>
    </select>
    <select v-model="list.filters.ruleCode" :aria-label="t('exc.columns.rule')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="r in RULES" :key="r" :value="r">{{ r }}</option>
    </select>
    <select v-model="list.filters.serviceType" :aria-label="t('field.serviceType')">
      <option value="">{{ t('service.all') }}</option>
      <option value="E">{{ t('service.E') }}</option>
      <option value="W">{{ t('service.W') }}</option>
    </select>
    <label class="row sm" style="gap: 4px"><input v-model="list.filters.mine" type="checkbox" true-value="1" false-value="" />{{ t('exc.filters.mine') }}</label>
  </div>

  <div v-if="canAssign" class="row wrap" style="gap: 8px; margin-bottom: 10px" data-testid="exc-bulk">
    <span class="sm">{{ t('exc.bulk.selected', { n: selected.length }) }}</span>
    <select v-model="assignee" :aria-label="t('exc.bulk.assignTo')">
      <option value="" disabled>{{ t('exc.bulk.assignTo') }}</option>
      <option v-for="a in assignees.data.value ?? []" :key="a.username" :value="a.username">{{ a.displayName }} ({{ a.username }})</option>
    </select>
    <button type="button" class="btn" :disabled="!assignee || !selected.length" data-testid="exc-assign" @click="assign">{{ t('exc.bulk.assign') }}</button>
    <button type="button" class="btn sm" @click="selectPage">{{ t('exc.bulk.selectPage') }}</button>
    <button type="button" class="btn sm" @click="selected = []">{{ t('exc.bulk.clear') }}</button>
  </div>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="exc-table">
      <thead>
        <tr>
          <th v-if="canAssign" />
          <th>{{ t('exc.columns.id') }}</th><th>{{ t('exc.columns.rule') }}</th><th>{{ t('exc.columns.severity') }}</th><th>{{ t('exc.columns.status') }}</th><th>{{ t('exc.columns.meter') }}</th>
          <th>{{ t('exc.columns.date') }}</th><th>{{ t('exc.columns.age') }}</th><th>{{ t('exc.columns.assigned') }}</th><th>{{ t('exc.columns.message') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="e in list.rows.value" :key="e.id" class="click" tabindex="0" @click="dialogs.open('exception', e.exceptionNo, e.exceptionNo)" @keydown.enter="dialogs.open('exception', e.exceptionNo, e.exceptionNo)">
          <td v-if="canAssign" @click.stop><input v-model="selected" type="checkbox" :value="e.id" :aria-label="e.exceptionNo" /></td>
          <td class="mono"><bdi>{{ e.exceptionNo }}</bdi></td>
          <td><span class="chip" :class="e.severity === 'ERROR' ? 'bad' : 'warn'">{{ e.ruleCode }}</span></td>
          <td>{{ t(`severity.${e.severity}`, e.severity) }}</td>
          <td><span class="chip" :class="statusTone(e.status)">{{ t(`statusLabel.${e.status}`, e.status) }}</span></td>
          <td class="mono"><bdi>{{ e.meterNo }}</bdi></td>
          <td>{{ formatDate(e.readDate, locale) }}</td>
          <td>{{ t('exc.age', { n: formatNumber(ageDays(e.createdAtUtc), locale) }) }}</td>
          <td>{{ e.assignedTo ?? '' }}</td>
          <td>{{ e.message }}</td>
        </tr>
        <tr v-if="!list.loading.value && list.rows.value.length === 0"><td :colspan="canAssign ? 10 : 9" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
