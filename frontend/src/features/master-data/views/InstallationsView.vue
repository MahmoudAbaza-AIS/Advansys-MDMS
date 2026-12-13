<script setup lang="ts">
import { computed, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { D1, installations as all, servicePoints } from '@/shared/static/fixtures';

const q = ref('');
const ty = ref('');
const whoSp = ref('SP-E-30006');
const whoD = ref('2026-11-22');
const whoHit = ref<(typeof all)[number] | null | undefined>(undefined);

const rows = computed(() => {
  let a = [...all].reverse();
  if (ty.value === 'open') a = a.filter((e) => !e.to);
  else if (ty.value === 'closed') a = a.filter((e) => !!e.to);
  else if (ty.value) a = a.filter((e) => e.type === ty.value);
  if (q.value) {
    const needle = q.value.toLowerCase();
    a = a.filter((e) => `${e.meter} ${e.sp} ${e.id}`.toLowerCase().includes(needle));
  }
  return a;
});

function lookUp(): void {
  whoHit.value =
    all.find(
      (e) =>
        e.sp === whoSp.value &&
        e.from <= whoD.value &&
        (!e.to || e.to > whoD.value),
    ) ?? null;
}
</script>

<template>
  <PageHeader
    title="Installations"
    context="Install, removal and exchange events with effective dates. These decide which meter belongs to a service point on any measurement day."
    :reqs="['FR-MDM-004', 'FR-MDM-005', 'BR effective dating']"
  >
    <template #actions>
      <button type="button" class="btn pri">Record event</button>
    </template>
  </PageHeader>

  <div class="card" style="margin-bottom: 16px">
    <h3>Which meter was at a service point on a date?</h3>
    <form class="row" @submit.prevent="lookUp">
      <input
        v-model="whoSp"
        list="dl-sp"
        placeholder="Service point, e.g. SP-E-30006"
        style="height: 38px; border: 1px solid var(--line); border-radius: 6px; padding: 0 10px; background: var(--card)"
      />
      <input
        v-model="whoD"
        type="date"
        style="height: 38px; border: 1px solid var(--line); border-radius: 6px; padding: 0 10px; background: var(--card)"
      />
      <button type="submit" class="btn">Look up</button>
    </form>
    <datalist id="dl-sp">
      <option v-for="s in servicePoints" :key="s.id" :value="s.id" />
    </datalist>
    <p v-if="whoHit" style="margin: 10px 0 0">
      On {{ whoD }} the meter at {{ whoSp }} was <b>{{ whoHit.meter }}</b>
      ({{ whoHit.type }}, from {{ whoHit.from }}{{ whoHit.to ? `, to ${whoHit.to}` : '' }}).
    </p>
    <p v-else-if="whoHit === null" style="margin: 10px 0 0">
      No meter was installed at {{ whoSp }} on {{ whoD }}.
    </p>
    <p v-else class="sm mut" style="margin: 10px 0 0">Try {{ whoSp }} around D-1 {{ D1 }}.</p>
  </div>

  <div class="filters">
    <input v-model="q" type="search" placeholder="Meter, service point or event ID" />
    <select v-model="ty" aria-label="Type">
      <option value="">All events</option>
      <option value="open">Current installations</option>
      <option value="closed">Ended installations</option>
      <option value="Install">Type: install</option>
      <option value="Exchange">Type: exchange</option>
    </select>
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Event</th>
          <th>Type</th>
          <th>Meter</th>
          <th>Service point</th>
          <th>From</th>
          <th>To</th>
          <th>Reason</th>
          <th>By</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="e in rows" :key="e.id">
          <td class="mono">{{ e.id }}</td>
          <td>{{ e.type }}</td>
          <td>{{ e.meter }}</td>
          <td>{{ e.sp }}</td>
          <td class="nw">{{ e.from }}</td>
          <td class="nw">
            <template v-if="e.to">{{ e.to }}</template>
            <StatusChip v-else status="Current" />
          </td>
          <td class="sm">{{ e.reason }}</td>
          <td class="sm">{{ e.by }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
