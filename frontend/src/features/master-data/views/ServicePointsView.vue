<script setup lang="ts">
import { computed, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { DISTRICTS, servicePoints as all } from '@/shared/static/fixtures';

const q = ref('');
const svc = ref('');
const district = ref('');
const st = ref('');

const rows = computed(() => {
  let a = [...all];
  if (svc.value) a = a.filter((s) => s.svc === svc.value);
  if (st.value) a = a.filter((s) => s.st === st.value);
  if (district.value) a = a.filter((s) => s.district === district.value);
  if (q.value) {
    const needle = q.value.toLowerCase();
    a = a.filter((s) =>
      `${s.id} ${s.acct} ${s.cust} ${s.meter}`.toLowerCase().includes(needle),
    );
  }
  return a;
});
</script>

<template>
  <PageHeader
    title="Service points"
    context="Locations where electricity or water is supplied, with customer reference, tariff and the meter installed now. Customer names and addresses are masked for your role."
    :reqs="['FR-MDM-003', 'FR-MDM-006', 'FR-OPS-005']"
  >
    <template #actions>
      <button type="button" class="btn pri">New service point</button>
    </template>
  </PageHeader>

  <div class="filters">
    <input v-model="q" type="search" placeholder="SP ID, account, customer, address, meter" />
    <select v-model="svc" aria-label="Service">
      <option value="">All services</option>
      <option value="E">Electricity</option>
      <option value="W">Water</option>
    </select>
    <select v-model="district" aria-label="District">
      <option value="">All districts</option>
      <option v-for="d in DISTRICTS" :key="d" :value="d">{{ d }}</option>
    </select>
    <select v-model="st" aria-label="Status">
      <option value="">All statuses</option>
      <option value="Active">Active</option>
      <option value="Pending install">Pending install</option>
      <option value="Inactive">Inactive</option>
    </select>
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Service point</th>
          <th>Service</th>
          <th>Customer</th>
          <th>Account</th>
          <th>District</th>
          <th>Tariff</th>
          <th>Status</th>
          <th>Meter now</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="s in rows" :key="s.id" class="click">
          <td class="nw"><b>{{ s.id }}</b></td>
          <td>
            <span class="svc" :class="s.svc === 'E' ? 'e' : 'w'">
              {{ s.svc === 'E' ? 'Electricity' : 'Water' }}
            </span>
          </td>
          <td>{{ s.cust }}</td>
          <td class="mono">{{ s.acct }}</td>
          <td>{{ s.district }}</td>
          <td class="mono">{{ s.tariff }}</td>
          <td><StatusChip :status="s.st" /></td>
          <td class="nw">
            <template v-if="s.meter">{{ s.meter }}</template>
            <span v-else class="mut">none</span>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
