<script setup lang="ts">
import { computed, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { servicePoints, usage as all } from '@/shared/static/fixtures';

const q = ref('');
const st = ref('');
const peak0 = ref(18);
const peak1 = ref(22);
const allowEst = ref(false);
const billFail = ref(10);

const rows = computed(() => {
  let a = [...all];
  if (st.value) a = a.filter((u) => u.st === st.value);
  if (q.value) {
    const needle = q.value.toLowerCase();
    a = a.filter((u) => `${u.id} ${u.sp}`.toLowerCase().includes(needle));
  }
  return a;
});
</script>

<template>
  <PageHeader
    title="Usage and billing determinants"
    context="Calculates usage per service point and period from final measurements, following meter installation dates, then sends determinants to billing (IF-04). The SRS leaves usage calculation and downstream consumers TBD; this is a proposal to review."
    :reqs="['FR-OUT-001', 'FR-OUT-002', 'FR-OUT-003', 'BR downstream eligibility']"
  />

  <div class="grid g2" style="margin-bottom: 16px">
    <div class="card">
      <h3>Calculate usage</h3>
      <form class="fgrid" @submit.prevent>
        <label class="fld">
          Service point
          <input list="dl-sp-ut" placeholder="Leave empty for a batch run" />
        </label>
        <label class="fld">
          Batch scope
          <select>
            <option value="one">Only the service point above</option>
            <option value="E">All electricity service points</option>
            <option value="W">All water service points</option>
            <option value="all">All service points</option>
          </select>
        </label>
        <label class="fld">Period start<input type="date" value="2026-11-01" /></label>
        <label class="fld">Period end<input type="date" value="2026-11-30" /></label>
        <datalist id="dl-sp-ut">
          <option v-for="s in servicePoints" :key="s.id" :value="s.id" />
        </datalist>
        <div class="row full" style="margin-top: 10px">
          <button type="submit" class="btn pri">Calculate</button>
          <span class="sm mut">
            Data must be final for every day; held, rejected or missing days make the transaction
            not eligible.
          </span>
        </div>
      </form>
    </div>
    <div class="card">
      <h3>Calculation settings</h3>
      <div class="fgrid">
        <label class="fld">
          Peak period starts (hour)
          <input v-model.number="peak0" type="number" min="0" max="23" />
        </label>
        <label class="fld">
          Peak period ends (hour)
          <input v-model.number="peak1" type="number" min="1" max="24" />
        </label>
        <label class="row sm full">
          <input v-model="allowEst" type="checkbox" />
          Allow estimated intervals in billing determinants
        </label>
        <label class="fld">
          Simulated billing failure rate (%)
          <input v-model.number="billFail" type="number" min="0" max="100" />
        </label>
      </div>
      <p class="sm mut">
        Electricity determinants: total, peak and off-peak kWh, maximum 15-minute demand (kW),
        reactive kVArh and average power factor. Water: total m³. Values are examples until OD-07 is
        decided.
      </p>
    </div>
  </div>

  <div class="filters">
    <input v-model="q" type="search" placeholder="Transaction, SP or account" />
    <select v-model="st" aria-label="Status">
      <option value="">All statuses</option>
      <option value="Calculated">Calculated</option>
      <option value="Not eligible">Not eligible</option>
      <option value="Delivered">Delivered</option>
      <option value="Failed">Failed</option>
      <option value="Duplicate blocked">Duplicate blocked</option>
    </select>
    <button type="button" class="btn">Send all calculated</button>
    <button type="button" class="btn">Retry all failed</button>
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Transaction</th>
          <th>Service point</th>
          <th>Service</th>
          <th>Period</th>
          <th class="n">Usage</th>
          <th>Quality</th>
          <th>Status</th>
          <th>Calculated</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="u in rows" :key="u.id" class="click">
          <td class="mono nw">{{ u.id }}</td>
          <td class="nw">{{ u.sp }}</td>
          <td>
            <span class="svc" :class="u.svc === 'E' ? 'e' : 'w'">
              {{ u.svc === 'E' ? 'Electricity' : 'Water' }}
            </span>
          </td>
          <td class="nw sm">{{ u.period }}</td>
          <td class="n">{{ u.usage }}</td>
          <td class="sm nw">{{ u.quality || '—' }}</td>
          <td>
            <StatusChip :status="u.st" />
            <span v-if="u.issues" class="sm mut"> {{ u.issues }} issue(s)</span>
          </td>
          <td class="mono sm nw">{{ u.calc }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
