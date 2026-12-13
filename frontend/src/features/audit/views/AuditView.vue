<script setup lang="ts">
import { computed, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { audit as all, users } from '@/shared/static/fixtures';

const q = ref('');
const user = ref('');
const ent = ref('');

const ents = [...new Set(all.map((x) => x.ent))].sort();

const rows = computed(() => {
  let a = [...all];
  if (user.value === 'system') a = a.filter((x) => x.user === 'system');
  else if (user.value) a = a.filter((x) => x.user === user.value);
  if (ent.value) a = a.filter((x) => x.ent === ent.value);
  if (q.value) {
    const needle = q.value.toLowerCase();
    a = a.filter((x) => `${x.act} ${x.id} ${x.note}`.toLowerCase().includes(needle));
  }
  return a;
});
</script>

<template>
  <PageHeader
    title="Audit log"
    context="Every data-changing and security-relevant action with user, role, time, action, affected record and before/after values."
    :reqs="['NFR-SEC-003', 'FR-VEE-004', 'NFR-MAINT-001']"
  >
    <template #actions>
      <button type="button" class="btn">Export CSV</button>
    </template>
  </PageHeader>

  <div class="filters">
    <input v-model="q" type="search" placeholder="Action, record or note" />
    <select v-model="user" aria-label="User">
      <option value="">All users</option>
      <option value="system">System</option>
      <option v-for="u in users" :key="u.user" :value="u.name">{{ u.name }}</option>
    </select>
    <select v-model="ent" aria-label="Record type">
      <option value="">All records</option>
      <option v-for="e in ents" :key="e" :value="e">{{ e }}</option>
    </select>
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Time</th>
          <th>User</th>
          <th>Role</th>
          <th>Action</th>
          <th>Record</th>
          <th>Note</th>
          <th>Before → after</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="x in rows" :key="x.t + x.id">
          <td class="mono sm nw">{{ x.t }}</td>
          <td class="sm nw">{{ x.user }}</td>
          <td class="mono sm">{{ x.role }}</td>
          <td>{{ x.act }}</td>
          <td class="sm">
            <span class="mut">{{ x.ent }}</span>
            <span class="mono"> {{ x.id }}</span>
          </td>
          <td class="sm">{{ x.note }}</td>
          <td class="sm">
            <template v-if="x.before != null || x.after != null">
              {{ x.before ?? '' }} → {{ x.after ?? '' }}
            </template>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
