<script setup lang="ts">
import { computed, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { D1, HIST_END, QN, measurements as all } from '@/shared/static/fixtures';

const date = ref(D1);
const q = ref('');
const svc = ref('');
const ch = ref('prim');
const st = ref('');

const rows = computed(() => {
  let a = [...all];
  if (svc.value) a = a.filter((r) => r.meter.startsWith(svc.value === 'E' ? 'EM' : 'WM'));
  if (ch.value === 'prim') a = a.filter((r) => r.channel === 'KWH15' || r.channel === 'M3H');
  else if (ch.value === 'reg') a = a.filter((r) => r.channel === 'KWH' || r.channel === 'M3');
  if (st.value) a = a.filter((r) => r.st === st.value);
  if (q.value) a = a.filter((r) => r.meter.toLowerCase().includes(q.value.toLowerCase()));
  return a;
});

const cnt = computed(() => {
  const o = { Final: 0, Pending: 0, Rejected: 0, Missing: 0 };
  for (const r of all) {
    if (r.st in o) o[r.st as keyof typeof o]++;
  }
  return o;
});
</script>

<template>
  <PageHeader
    title="Measurements"
    :context="`Final measurements by meter, channel and day, with value, unit, source and quality. Days up to ${HIST_END} come from the historical load; later days come from ingestion.`"
    :reqs="['FR-MEAS-003', 'FR-MEAS-004', 'FR-VEE-006', 'FR-OPS-001', 'FR-OPS-002']"
  />

  <div class="filters">
    <input v-model="date" type="date" aria-label="Measurement date" />
    <input v-model="q" type="search" placeholder="Meter ID" />
    <select v-model="svc" aria-label="Service">
      <option value="">All services</option>
      <option value="E">Electricity</option>
      <option value="W">Water</option>
    </select>
    <select v-model="ch" aria-label="Channel">
      <option value="prim">Main interval channel</option>
      <option value="reg">Registers</option>
      <option value="all">All channels</option>
    </select>
    <select v-model="st" aria-label="Status">
      <option value="">All statuses</option>
      <option value="Final">Final</option>
      <option value="Pending">Pending (held)</option>
      <option value="Rejected">Rejected</option>
      <option value="Missing">Missing</option>
    </select>
  </div>

  <div class="row" style="margin-bottom: 10px">
    <template v-for="(n, k) in cnt" :key="k">
      <StatusChip :status="String(k)" />
      <span class="sm" style="margin-right: 10px">{{ n }}</span>
    </template>
    <span class="sm mut">
      Quality:
      <template v-for="(label, code) in QN" :key="code">
        <span class="q" :class="`q${code}`" :title="label">{{ code }}</span>
        {{ label }} ·
      </template>
    </span>
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Meter</th>
          <th>Service point</th>
          <th>Channel</th>
          <th class="n">Value</th>
          <th>Quality</th>
          <th>Status</th>
          <th class="n">Version</th>
          <th>Source</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="(r, i) in rows" :key="i" class="click">
          <td class="nw"><b>{{ r.meter }}</b></td>
          <td class="nw">{{ r.sp }}</td>
          <td class="mono">{{ r.channel }}</td>
          <td class="n" :class="{ mut: r.st === 'Missing' }">
            {{ r.value }}{{ r.st !== 'Missing' ? ` ${r.uom}` : '' }}
          </td>
          <td class="nw">{{ r.quality }}</td>
          <td><StatusChip :status="r.st" /></td>
          <td class="n">{{ r.ver }}</td>
          <td class="sm mono">{{ r.source }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
