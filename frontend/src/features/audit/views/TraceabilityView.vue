<script setup lang="ts">
import { useRouter } from 'vue-router';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { REQS } from '@/shared/static/fixtures';

const router = useRouter();

function coverage(r: (typeof REQS)[number]): { text: string; tone: string } {
  if (!r[3]) return { text: 'Not simulatable in a browser – design / test evidence', tone: 'mut' };
  if (r[2] === 'TBD') return { text: 'Simulated as proposal', tone: 'warn' };
  return { text: 'Simulated', tone: 'ok' };
}

function openRoute(name: string): void {
  if (!name) return;
  void router.push({ name });
}
</script>

<template>
  <PageHeader
    title="Requirements traceability"
    context="Each SRS v0.3 requirement mapped to where this simulator shows it. Infrastructure requirements (encryption, availability, performance) need architecture and test evidence instead."
  />

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Requirement</th>
          <th>Statement</th>
          <th>Priority</th>
          <th>Coverage</th>
          <th />
        </tr>
      </thead>
      <tbody>
        <tr v-for="r in REQS" :key="r[0]">
          <td class="mono nw"><b>{{ r[0] }}</b></td>
          <td>{{ r[1] }}</td>
          <td>
            <StatusChip v-if="r[2] === 'TBD'" status="TBD" />
            <template v-else>{{ r[2] }}</template>
          </td>
          <td>
            <span class="chip" :class="coverage(r).tone">{{ coverage(r).text }}</span>
          </td>
          <td>
            <button
              v-if="r[3]"
              type="button"
              class="btn sm"
              @click="openRoute(r[3])"
            >
              Open
            </button>
          </td>
        </tr>
      </tbody>
    </table>
  </div>

  <p class="note" style="margin-top: 14px">
    Business rules (SRS 8) are applied in the engine: data is linked to meter and channel before
    processing; only validated data is final; estimates and edits are flagged; exceptions stay
    traceable until resolved, waived or closed; installation dates decide the meter for each day;
    downstream publication follows eligibility rules.
  </p>
</template>
