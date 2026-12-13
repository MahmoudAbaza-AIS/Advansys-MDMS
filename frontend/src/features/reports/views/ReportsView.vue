<script setup lang="ts">
import { computed, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { D1, reportCatalog, reportSample } from '@/shared/static/fixtures';

const reportId = ref('complete');
const date = ref(D1);
const days = ref(14);

const current = computed(() => reportCatalog.find((r) => r.id === reportId.value)!);
const sample = computed(() => {
  if (reportId.value === 'complete') return reportSample.complete;
  return {
    sub: `${current.value.name} — sample rows for review (SRS leaves inventory TBD).`,
    head: ['Column A', 'Column B', 'Column C'],
    rows: [
      ['Sample', '1', 'ok'],
      ['Sample', '2', 'ok'],
    ],
  };
});
</script>

<template>
  <PageHeader
    title="Reports"
    context="Candidate reports for review. The SRS leaves the report inventory, fields, filters and formats TBD (FR-OPS-004, OD-10). Each table exports as CSV."
    :reqs="['FR-OPS-004', '9.1 Data reconciliation']"
  />

  <div class="filters">
    <select v-model="reportId" aria-label="Report">
      <option v-for="r in reportCatalog" :key="r.id" :value="r.id">{{ r.name }}</option>
    </select>
    <input
      v-if="reportId === 'complete'"
      v-model="date"
      type="date"
      aria-label="Date"
    />
    <select
      v-if="reportId === 'ested' || reportId === 'consumption'"
      v-model.number="days"
      aria-label="Period"
    >
      <option :value="7">Last 7 days</option>
      <option :value="14">Last 14 days</option>
      <option :value="30">Last 30 days</option>
    </select>
    <button type="button" class="btn">Export CSV</button>
  </div>

  <div class="card">
    <h3>{{ current.name }} <span class="tbd">TBD</span></h3>
    <p class="sm mut" style="margin-top: 0">{{ sample.sub }}</p>
    <div class="scroll">
      <table>
        <thead>
          <tr>
            <th v-for="h in sample.head" :key="h">{{ h }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="(row, i) in sample.rows" :key="i">
            <td v-for="(c, j) in row" :key="j" :class="{ n: j > 1 }">{{ c }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
