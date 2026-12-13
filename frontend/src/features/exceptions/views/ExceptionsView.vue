<script setup lang="ts">
import { computed, reactive, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import {
  exceptionAge,
  exceptions as allExceptions,
  users,
  veeRules,
} from '@/shared/static/fixtures';

const ACTIVE = ['Open', 'Assigned', 'In Progress'];

const q = ref('');
const st = ref('active');
const sev = ref('');
const rule = ref('');
const svc = ref('');
const mine = ref(false);
const selected = reactive<Record<string, boolean>>({});
const bulkUser = ref('u.dqa');const assignNote = ref('');

const workers = users.filter((u) => ['DQA', 'OPS', 'ADM'].includes(u.role) && u.active);

const filtered = computed(() => {
  let a = [...allExceptions];
  if (st.value === 'active') a = a.filter((e) => ACTIVE.includes(e.st));
  else if (st.value) a = a.filter((e) => e.st === st.value);
  if (sev.value) a = a.filter((e) => e.sev === sev.value);
  if (rule.value) a = a.filter((e) => e.rule === rule.value);
  if (svc.value) a = a.filter((e) => e.svc === svc.value);
  if (mine.value) a = a.filter((e) => e.assignee === 'Khaled Ramzy');
  if (q.value) {
    const needle = q.value.toLowerCase();
    a = a.filter((e) =>
      `${e.id} ${e.meter} ${e.sp} ${e.reason}`.toLowerCase().includes(needle),
    );
  }
  return a;
});

const selectedCount = computed(
  () => Object.keys(selected).filter((k) => selected[k]).length,
);

function selectPage(): void {
  for (const e of filtered.value) selected[e.id] = true;
}

function clearSelection(): void {
  for (const k of Object.keys(selected)) delete selected[k];
}

function assignSelected(): void {
  const who = workers.find((u) => u.user === bulkUser.value)?.name ?? bulkUser.value;
  assignNote.value = `Assigned ${selectedCount.value} exception(s) to ${who} (static preview).`;
  clearSelection();
}
</script>

<template>
  <PageHeader
    title="Exceptions"
    context="Work items raised by VEE and processing rules. Errors hold the measurement until resolved; warnings let it through for review. Lifecycle: Open → Assigned → In Progress → Resolved, Waived or Closed."
    :reqs="['FR-VEE-002', 'FR-VEE-005', 'FR-OPS-003', 'BR traceable until closed']"
  />

  <div class="filters">
    <input
      v-model="q"
      type="search"
      placeholder="Exception, meter, SP or reason"
    />
    <select v-model="st" aria-label="Status">
      <option value="active">Active (open, assigned, in progress)</option>
      <option value="">All statuses</option>
      <option value="Open">Open</option>
      <option value="Assigned">Assigned</option>
      <option value="In Progress">In progress</option>
      <option value="Resolved">Resolved</option>
      <option value="Waived">Waived</option>
      <option value="Closed">Closed</option>
    </select>
    <select v-model="sev" aria-label="Severity">
      <option value="">All severities</option>
      <option value="Error">Error</option>
      <option value="Warning">Warning</option>
    </select>
    <select v-model="rule" aria-label="Rule">
      <option value="">All rules</option>
      <option v-for="r in veeRules" :key="r.code" :value="r.code">{{ r.code }}</option>
    </select>
    <select v-model="svc" aria-label="Service">
      <option value="">All services</option>
      <option value="E">Electricity</option>
      <option value="W">Water</option>
    </select>
    <label class="nw sm">
      <input v-model="mine" type="checkbox" />
      Assigned to me
    </label>
  </div>

  <div class="row" style="margin-bottom: 10px">
    <span class="sm">{{ selectedCount }} selected</span>
    <select id="bulkU" v-model="bulkUser" aria-label="Assign to">
      <option v-for="u in workers" :key="u.user" :value="u.user">
        {{ u.name }} ({{ u.role }})
      </option>
    </select>
    <button
      type="button"
      class="btn sm"
      :disabled="!selectedCount"
      @click="assignSelected"
    >
      Assign selected
    </button>
    <button type="button" class="btn sm" @click="selectPage">Select page</button>
    <button type="button" class="btn sm" @click="clearSelection">Clear</button>
    <span v-if="assignNote" class="sm mut">{{ assignNote }}</span>
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th />
          <th>Exception</th>
          <th>Rule</th>
          <th>Severity</th>
          <th>Status</th>
          <th>Meter</th>
          <th>Date</th>
          <th>Reason</th>
          <th>Assignee</th>
          <th class="n">Age</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="e in filtered" :key="e.id" class="click">
          <td>
            <input
              v-model="selected[e.id]"
              type="checkbox"
              :aria-label="`Select ${e.id}`"
            />
          </td>
          <td class="mono nw">{{ e.id }}</td>
          <td class="mono">{{ e.rule }}</td>
          <td><StatusChip :status="e.sev" kind="severity" /></td>
          <td><StatusChip :status="e.st" /></td>
          <td class="nw">{{ e.meter }}</td>
          <td class="nw">{{ e.date }}</td>
          <td class="sm">{{ e.reason }}</td>
          <td class="sm nw">
            <template v-if="e.assignee">{{ e.assignee }}</template>
            <span v-else class="mut">—</span>
          </td>
          <td class="n sm">{{ exceptionAge(e.created) }}</td>
        </tr>
        <tr v-if="!filtered.length">
          <td colspan="10" class="empty">
            No exceptions match.
            {{ st === 'active' ? 'Start the live feed to generate more.' : '' }}
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
