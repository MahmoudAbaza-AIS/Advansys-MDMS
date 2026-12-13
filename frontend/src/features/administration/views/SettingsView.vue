<script setup lang="ts">
import { ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { BUSINESS_DATE, D1, HIST_END, HIST_START } from '@/shared/static/fixtures';

const pageSize = ref(25);
const note = ref('');

const openDecisions = [
  ['Time zone and DST', 'Africa/Cairo assumed for display; interval-ending convention and DST day length (92/100 intervals) not modelled', '5.2'],
  ['Retention and purge', 'No period assumed', '5.2'],
  ['Availability, RPO, RTO', 'TBD', 'NFR-AV-001, NFR-RES-001'],
  ['Volumes and sizing', 'Simulator: 350 meters', 'NFR-SCAL-001, OD-08'],
  ['Source protocol', 'Simulated JSON', 'OD-03'],
  ['Selected MDMS product', 'Not assumed (Oracle reference is functional only)', 'OD-02'],
];

function advance(): void {
  note.value = 'Business day advance is static in this build — wire to API when available.';
}
</script>

<template>
  <PageHeader
    title="Settings"
    context="Simulation controls, business date and demo data. Settings that the SRS leaves open (retention, time zone rules, SLAs) are listed as decisions, not assumed."
    :reqs="['5.2 Data quality and retention', 'NFR-RES-001']"
  />

  <div class="grid g2">
    <div class="card">
      <h3>Business date</h3>
      <p>
        Current business date <b>{{ BUSINESS_DATE }}</b>. Daily collection is for {{ D1 }}.
        Historical load covers {{ HIST_START }} to {{ HIST_END }}.
      </p>
      <p class="sm mut">
        Advancing the day opens a new D-1 collection. Meters that never reported for the old D-1 stay
        missing and show in the completeness report.
      </p>
      <button type="button" class="btn pri" @click="advance">Advance business day</button>
      <p v-if="note" class="sm mut">{{ note }}</p>
    </div>

    <div class="card">
      <h3>Demo data</h3>
      <p class="sm">Saved in this browser only (mock). Export to keep a copy or move it to another device.</p>
      <div class="row">
        <button type="button" class="btn">Export state (JSON)</button>
        <button type="button" class="btn">Import state</button>
        <button type="button" class="btn red">Reset demo data</button>
      </div>
    </div>

    <div class="card">
      <h3>Display</h3>
      <label class="fld">
        Rows per page
        <select v-model.number="pageSize">
          <option :value="10">10</option>
          <option :value="25">25</option>
          <option :value="50">50</option>
          <option :value="100">100</option>
        </select>
      </label>
    </div>

    <div class="card">
      <h3>Decisions still open in the SRS</h3>
      <table>
        <tbody>
          <tr v-for="r in openDecisions" :key="r[0]">
            <td><b>{{ r[0] }}</b></td>
            <td class="sm">{{ r[1] }}</td>
            <td class="mono sm">{{ r[2] }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
