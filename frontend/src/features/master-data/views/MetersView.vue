<script setup lang="ts">
import { computed, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { meters as all } from '@/shared/static/fixtures';

const q = ref('');
const svc = ref('');
const st = ref('');

const rows = computed(() => {
  let a = [...all];
  if (svc.value) a = a.filter((d) => d.svc === svc.value);
  if (st.value) a = a.filter((d) => d.st === st.value);
  if (q.value) {
    const needle = q.value.toLowerCase();
    a = a.filter((d) =>
      `${d.id} ${d.serial} ${d.model} ${d.mfr} ${d.sp}`.toLowerCase().includes(needle),
    );
  }
  return a;
});
</script>

<template>
  <PageHeader
    title="Meters"
    context="Electricity and water meters with configuration, status and current installation. Duplicate IDs and missing mandatory fields are rejected."
    :reqs="['FR-MDM-001', 'FR-MDM-002', 'FR-MDM-006', 'FR-OPS-001']"
  >
    <template #actions>
      <button type="button" class="btn pri">New meter</button>
    </template>
  </PageHeader>

  <div class="filters">
    <input v-model="q" type="search" placeholder="Meter ID, serial, model, service point" />
    <select v-model="svc" aria-label="Service">
      <option value="">All services</option>
      <option value="E">Electricity</option>
      <option value="W">Water</option>
    </select>
    <select v-model="st" aria-label="Status">
      <option value="">All statuses</option>
      <option value="Active">Active</option>
      <option value="In Stock">In stock</option>
      <option value="Removed">Removed</option>
      <option value="Faulty">Faulty</option>
    </select>
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Meter</th>
          <th>Service</th>
          <th>Manufacturer / model</th>
          <th>Configuration</th>
          <th>Status</th>
          <th>Service point</th>
          <th>D-1 data</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="m in rows" :key="m.id" class="click">
          <td class="nw"><b>{{ m.id }}</b></td>
          <td>
            <span class="svc" :class="m.svc === 'E' ? 'e' : 'w'">
              {{ m.svc === 'E' ? 'Electricity' : 'Water' }}
            </span>
          </td>
          <td>{{ m.mfr }} {{ m.model }}</td>
          <td class="mono">{{ m.cfg }}</td>
          <td><StatusChip :status="m.st" /></td>
          <td class="nw">
            <template v-if="m.sp">{{ m.sp }}</template>
            <span v-else class="mut">—</span>
          </td>
          <td>
            <StatusChip v-if="m.sp && m.d1" :status="m.d1" />
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
