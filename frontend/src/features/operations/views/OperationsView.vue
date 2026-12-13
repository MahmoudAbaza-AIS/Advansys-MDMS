<script setup lang="ts">
import { computed, ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { BUSINESS_DATE, IFS, inboundMessages } from '@/shared/static/fixtures';

const iface = ref('');
const out = ref('');

const rows = computed(() => {
  let a = [...inboundMessages];
  if (iface.value) a = a.filter((m) => m.if === iface.value);
  if (out.value) a = a.filter((m) => m.outcome === out.value);
  return a;
});

function todayStats(id: string) {
  const t = inboundMessages.filter(
    (m) => m.if === id && m.ts.slice(0, 10) === BUSINESS_DATE,
  );
  const c = (o: string) => t.filter((m) => m.outcome === o).length;
  const bad = c('Rejected') + c('Failed');
  const last = inboundMessages.find((m) => m.if === id);
  return {
    total: t.length,
    ok: c('Accepted') + c('Delivered'),
    bad,
    dup: c('Duplicate'),
    last: last ? last.ts.slice(5, 16) : '—',
  };
}
</script>

<template>
  <PageHeader
    title="Interfaces"
    context="The draft interface inventory from SRS section 6. Protocols, formats and schedules are TBD; the simulator uses JSON messages to show controls: correlation IDs, outcomes, duplicates and retries."
    :reqs="['6 IF-01…IF-05', '6.1 Interface controls', 'FR-MEAS-006', 'FR-OUT-003']"
  />

  <div class="grid g3" style="margin-bottom: 18px">
    <div v-for="f in IFS" :key="f.id" class="card">
      <h3>
        <span class="mono">{{ f.id }}</span> {{ f.n }}
        <span class="tbd" title="Marked TBD in the SRS – shown here as a proposal">TBD</span>
      </h3>
      <div class="facts" style="grid-template-columns: repeat(2, minmax(0, 1fr))">
        <div>Direction<b>{{ f.src }} → {{ f.tgt }}</b></div>
        <div>Data<b>{{ f.data }}</b></div>
        <div>
          Today
          <b>
            {{ todayStats(f.id).total }} msgs · {{ todayStats(f.id).ok }} ok ·
            <span :class="{ 'bad-t': todayStats(f.id).bad }">{{ todayStats(f.id).bad }} failed</span>
            · {{ todayStats(f.id).dup }} dup
          </b>
        </div>
        <div>Last message<b>{{ todayStats(f.id).last }}</b></div>
        <div>Protocol / format<b>TBD (OD-03)</b></div>
        <div>Owner<b>TBD</b></div>
      </div>
      <RouterLink v-if="f.id === 'IF-01' || f.id === 'IF-02'" class="btn sm" to="/ingestion">
        Open ingestion
      </RouterLink>
      <button v-else-if="f.id === 'IF-03'" type="button" class="btn sm">Run master data sync</button>
      <button v-else-if="f.id === 'IF-04'" type="button" class="btn sm">Retry failed deliveries</button>
      <span v-else class="sm mut">Sign-ins are logged when you switch user.</span>
    </div>
  </div>

  <div class="filters">
    <select v-model="iface" aria-label="Interface">
      <option value="">All interfaces</option>
      <option v-for="f in IFS" :key="f.id" :value="f.id">{{ f.id }} {{ f.n }}</option>
    </select>
    <select v-model="out" aria-label="Outcome">
      <option value="">All outcomes</option>
      <option value="Accepted">Accepted</option>
      <option value="Rejected">Rejected</option>
      <option value="Duplicate">Duplicate</option>
      <option value="Delivered">Delivered</option>
      <option value="Failed">Failed</option>
    </select>
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Time</th>
          <th>Interface</th>
          <th>Message</th>
          <th>Correlation</th>
          <th>Meter / SP</th>
          <th>Outcome</th>
          <th>Detail</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="m in rows" :key="m.id" class="click">
          <td class="mono sm nw">{{ m.ts.slice(5) }}</td>
          <td class="mono">{{ m.if }}</td>
          <td class="mono sm">{{ m.msg }}</td>
          <td class="mono sm">{{ m.corr }}</td>
          <td class="nw">{{ m.meter || '—' }}</td>
          <td><StatusChip :status="m.outcome" /></td>
          <td class="sm">{{ m.err || m.res || '' }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
