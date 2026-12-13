<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import {
  exceptions,
  imdRows,
  meters,
  servicePoints,
  usage,
} from '@/shared/static/fixtures';

const route = useRoute();
const router = useRouter();
const q = ref(typeof route.query.q === 'string' ? route.query.q : '');

watch(
  () => route.query.q,
  (v) => {
    if (typeof v === 'string') q.value = v;
  },
);

const needle = computed(() => q.value.trim().toLowerCase());

const hits = computed(() => {
  const n = needle.value;
  if (!n) return null;
  return {
    meters: meters
      .filter((d) => `${d.id} ${d.serial}`.toLowerCase().includes(n))
      .slice(0, 15),
    sps: servicePoints
      .filter((s) => `${s.id} ${s.acct} ${s.district} ${s.cust}`.toLowerCase().includes(n))
      .slice(0, 15),
    exc: exceptions
      .filter((e) => `${e.id} ${e.meter}`.toLowerCase().includes(n))
      .slice(0, 10),
    imd: imdRows
      .filter((m) => `${m.id} ${m.meter} ${m.detail}`.toLowerCase().includes(n))
      .slice(0, 10),
    ut: usage.filter((u) => `${u.id} ${u.sp}`.toLowerCase().includes(n)).slice(0, 10),
  };
});

const anyHits = computed(() => {
  const h = hits.value;
  if (!h) return false;
  return h.meters.length + h.sps.length + h.exc.length + h.imd.length + h.ut.length > 0;
});

function search(): void {
  void router.replace({ query: q.value ? { q: q.value } : {} });
}

function example(ex: string): void {
  q.value = ex;
  search();
}
</script>

<template>
  <PageHeader
    title="360° search"
    context="Find meters, service points, customers, exceptions, IMD records, message or correlation IDs and usage transactions, then open the full 360° view. Customer names are not searchable for your role."
    :reqs="['FR-OPS-001', 'FR-OPS-005']"
  />

  <form class="filters" @submit.prevent="search">
    <input
      v-model="q"
      type="search"
      placeholder="Try EM100006, SP-E-30006, Maadi, EX-4001, CORR-…"
      style="flex: 1"
    />
    <button type="submit" class="btn pri">Search</button>
  </form>

  <div v-if="!needle" class="note">
    Examples:
    <button type="button" class="link" @click="example('SP-E-30006')">SP-E-30006</button>
    (meter exchange inside the history window) ·
    <button type="button" class="link" @click="example('WM200008')">WM200008</button>
    (register rollover) ·
    <button type="button" class="link" @click="example('Maadi')">Maadi</button> ·
    <button type="button" class="link" @click="example('EX-400')">EX-400</button>
  </div>

  <p v-else-if="!anyHits" class="empty">Nothing found for "{{ q }}".</p>

  <div v-else class="grid">
    <div v-if="hits!.meters.length" class="card">
      <h3>Meters</h3>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th>Meter</th>
              <th>Service</th>
              <th>Status</th>
              <th>Installed at</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="d in hits!.meters" :key="d.id" class="click">
              <td><b>{{ d.id }}</b></td>
              <td>
                <span class="svc" :class="d.svc === 'E' ? 'e' : 'w'">
                  {{ d.svc === 'E' ? 'Electricity' : 'Water' }}
                </span>
              </td>
              <td><StatusChip :status="d.st" /></td>
              <td>{{ d.sp || '—' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>

    <div v-if="hits!.sps.length" class="card">
      <h3>Service points</h3>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th>Service point</th>
              <th>Customer</th>
              <th>Account</th>
              <th>District</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="s in hits!.sps" :key="s.id" class="click">
              <td><b>{{ s.id }}</b></td>
              <td>{{ s.cust }}</td>
              <td class="mono">{{ s.acct }}</td>
              <td>{{ s.district }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>

    <div v-if="hits!.exc.length" class="card">
      <h3>Exceptions</h3>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th>Exception</th>
              <th>Rule</th>
              <th>Severity</th>
              <th>Status</th>
              <th>Meter</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="e in hits!.exc" :key="e.id" class="click">
              <td class="mono nw">{{ e.id }}</td>
              <td class="mono">{{ e.rule }}</td>
              <td><StatusChip :status="e.sev" kind="severity" /></td>
              <td><StatusChip :status="e.st" /></td>
              <td>{{ e.meter }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>

    <div v-if="hits!.imd.length" class="card">
      <h3>Initial measurement data</h3>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th>IMD</th>
              <th>Meter</th>
              <th>Channel</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="m in hits!.imd" :key="m.id" class="click">
              <td class="mono">{{ m.id }}</td>
              <td>{{ m.meter }}</td>
              <td class="mono">{{ m.channel }}</td>
              <td><StatusChip :status="m.st" /></td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>

    <div v-if="hits!.ut.length" class="card">
      <h3>Usage transactions</h3>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th>ID</th>
              <th>SP</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="u in hits!.ut" :key="u.id" class="click">
              <td class="mono">{{ u.id }}</td>
              <td>{{ u.sp }}</td>
              <td><StatusChip :status="u.st" /></td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </div>
</template>
