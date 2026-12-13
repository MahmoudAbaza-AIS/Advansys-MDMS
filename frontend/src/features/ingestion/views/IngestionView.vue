<script setup lang="ts">
import { computed, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import {
  BUSINESS_DATE,
  DEFECT_TYPES,
  imdRows,
  inboundMessages,
} from '@/shared/static/fixtures';

type IngTab = 'feed' | 'upload' | 'compose' | 'imd';

const route = useRoute();
const router = useRouter();

const tabs: { id: IngTab; label: string }[] = [
  { id: 'feed', label: 'Live feed' },
  { id: 'upload', label: 'Upload file' },
  { id: 'compose', label: 'Compose message' },
  { id: 'imd', label: 'Initial measurement data' },
];

const tab = computed<IngTab>(() => {
  const q = typeof route.query.tab === 'string' ? route.query.tab : 'feed';
  return tabs.some((t) => t.id === q) ? (q as IngTab) : 'feed';
});

function setTab(id: IngTab): void {
  void router.replace({ query: { ...route.query, tab: id === 'feed' ? undefined : id } });
}

const feedOn = ref(false);
const feedRate = ref(2);
const defectPct = ref(15);
const defectOn = ref<Record<string, boolean>>({
  miss: true,
  spike: true,
  neg: false,
  zero: false,
  uom: false,
  dup: true,
  fmt: false,
  unk: true,
  regdec: false,
  sum: false,
});

const d1 = computed(() => {
  const d = new Date(`${BUSINESS_DATE}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() - 1);
  return d.toISOString().slice(0, 10);
});

const todayMsgs = computed(() =>
  inboundMessages.filter((m) => m.ts.slice(0, 10) === BUSINESS_DATE),
);
const cntOutcome = (o: string) => todayMsgs.value.filter((m) => m.outcome === o).length;
const imdErrorCount = computed(() => imdRows.filter((m) => m.st === 'Error').length);

const imdQ = ref('');
const imdSt = ref('');
const imdSrc = ref('');
const filteredImd = computed(() => {
  let a = [...imdRows];
  if (imdSt.value) a = a.filter((m) => m.st === imdSt.value);
  if (imdSrc.value) a = a.filter((m) => m.src === imdSrc.value);
  if (imdQ.value) {
    const q = imdQ.value.toLowerCase();
    a = a.filter((m) =>
      `${m.id} ${m.meter} ${m.channel} ${m.detail}`.toLowerCase().includes(q),
    );
  }
  return a;
});
const imdCnt = (s: string) => imdRows.filter((m) => m.st === s).length;

const uploadText = ref('');
const uploadResult = ref<{ status: string; message: string } | null>(null);
const composeDev = ref('EM100002');
const composeDate = ref(d1.value);
const composeNote = ref('');

function loadTemplate(kind: 'csv' | 'json'): void {
  if (kind === 'csv') {
    uploadText.value = `msg_id,meter_id,date,channel,uom,reading,values
UP-SAMPLE-1,EM100001,${d1.value},KWH15,kWh,,0.12;0.11;0.13;… (96 values)
UP-SAMPLE-1,EM100001,${d1.value},KWH,kWh,12345.6,`;
  } else {
    uploadText.value = JSON.stringify(
      {
        msgId: 'UP-SAMPLE-1',
        meterId: 'EM100001',
        date: d1.value,
        channels: [
          { code: 'KWH15', uom: 'kWh', values: [0.12, 0.11, 0.13] },
          { code: 'KWH', uom: 'kWh', reading: 12345.6 },
        ],
      },
      null,
      2,
    );
  }
}

function processUpload(): void {
  uploadResult.value = uploadText.value.trim()
    ? {
        status: 'Accepted',
        message: 'Static preview — file would create IMD rows when the API is wired.',
      }
    : { status: 'Rejected', message: 'Paste or load a sample first.' };
}

function processCompose(): void {
  composeNote.value = `Queued static message for ${composeDev.value} @ ${composeDate.value}.`;
}
</script>

<template>
  <PageHeader
    title="Measurement ingestion"
    context="Messages from the approved meter data source land here as initial measurement data (IMD) and pass through VEE. Malformed payloads are rejected, repeated message IDs are ignored."
    :reqs="['FR-MEAS-001', 'FR-MEAS-002', 'FR-MEAS-005', 'FR-MEAS-006', 'FR-MEAS-007']"
  />

  <div class="tabs" role="tablist">
    <button
      v-for="t in tabs"
      :key="t.id"
      type="button"
      role="tab"
      :class="{ on: tab === t.id }"
      :aria-selected="tab === t.id"
      @click="setTab(t.id)"
    >
      {{ t.label }}
    </button>
  </div>

  <!-- Live feed -->
  <template v-if="tab === 'feed'">
    <div class="grid g2">
      <div class="card">
        <h3>
          Meter data feed
          <StatusChip :status="feedOn ? 'Running' : 'Stopped'" />
        </h3>
        <p class="sm mut" style="margin: 0 0 10px">
          Simulates the approved meter data source sending each meter's day of data for
          {{ d1 }}. <b>42</b> installed meters have not reported yet. The HES itself is out of
          scope; only its output is simulated.
        </p>
        <div class="row" style="margin-bottom: 10px">
          <button type="button" class="btn" :class="{ pri: !feedOn }" @click="feedOn = !feedOn">
            {{ feedOn ? 'Stop feed' : 'Start feed' }}
          </button>
          <label class="fld" style="flex-direction: row; align-items: center; gap: 6px">
            Rate
            <select v-model.number="feedRate">
              <option v-for="v in [0.5, 1, 2, 5, 10]" :key="v" :value="v">{{ v }} msg/s</option>
            </select>
          </label>
          <button type="button" class="btn">Send 20 now</button>
          <button type="button" class="btn">Collect all D-1</button>
        </div>
        <label class="fld" style="margin-bottom: 6px">
          Defect injection: <b style="color: var(--ink)">{{ defectPct }}%</b> of messages
          <input
            v-model.number="defectPct"
            type="range"
            min="0"
            max="100"
            step="5"
            style="height: auto; padding: 0"
          />
        </label>
        <div class="row sm">
          <label v-for="d in DEFECT_TYPES" :key="d.key" class="nw">
            <input v-model="defectOn[d.key]" type="checkbox" />
            {{ d.label }}
          </label>
        </div>
        <h3 style="font-size: 16px; margin: 14px 0 4px">Latest messages</h3>
        <div class="stream">
          <div v-for="m in inboundMessages.slice(0, 10)" :key="m.id">
            <span class="mono mut">{{ m.ts.slice(11) }}</span>
            <StatusChip :status="m.outcome === 'Accepted' ? m.res || 'Accepted' : m.outcome" />
            <span>
              {{ m.meter || '—' }} ·
              <span class="mut">{{ m.err || `channel(s) · ${m.if}` }}</span>
            </span>
          </div>
        </div>
      </div>

      <div class="card">
        <h3>Today's inbound messages</h3>
        <div class="grid g4" style="margin-bottom: 12px">
          <div class="kpi ok">
            <div class="l">Accepted</div>
            <div class="v">{{ cntOutcome('Accepted') }}</div>
          </div>
          <div class="kpi r">
            <div class="l">Rejected</div>
            <div class="v">{{ cntOutcome('Rejected') }}</div>
          </div>
          <div class="kpi">
            <div class="l">Duplicate</div>
            <div class="v">{{ cntOutcome('Duplicate') }}</div>
          </div>
          <div class="kpi">
            <div class="l">IMD in error</div>
            <div class="v">{{ imdErrorCount }}</div>
          </div>
        </div>
        <p class="sm mut">
          Message rules: every message needs msgId, meterId, a valid date not after the business
          date, and channels with a code, unit and values or a reading. A repeated msgId is a
          duplicate. Same content under a new msgId creates no new measurement; different content
          for the same meter-day creates a new version and keeps the old one in history.
        </p>
      </div>
    </div>

    <h3 style="font-size: 18px; margin: 18px 0 8px">Message log</h3>
    <div class="scroll">
      <table>
        <thead>
          <tr>
            <th>Time</th>
            <th>Interface</th>
            <th>Message ID</th>
            <th>Meter</th>
            <th>Date</th>
            <th>Outcome</th>
            <th>Detail</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="m in inboundMessages" :key="m.id" class="click">
            <td class="mono nw">{{ m.ts.slice(11) }}</td>
            <td class="mono">{{ m.if }}</td>
            <td class="mono sm">{{ m.msg }}</td>
            <td class="nw">{{ m.meter || '—' }}</td>
            <td class="nw">{{ m.date }}</td>
            <td><StatusChip :status="m.outcome" /></td>
            <td class="sm">{{ m.err || (m.res ? `VEE: ${m.res}` : '') }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </template>

  <!-- Upload -->
  <template v-else-if="tab === 'upload'">
    <div class="grid g2">
      <div class="card">
        <h3>Upload readings file</h3>
        <p class="sm mut" style="margin-top: 0">
          CSV or JSON. Each row or object is one channel of one meter-day; rows with the same
          msg_id form one message. Choose a file or paste its text below.
        </p>
        <input
          type="file"
          accept=".csv,.json,.txt"
          style="margin-bottom: 10px"
          @change="
            ($event.target as HTMLInputElement).files?.[0]?.text().then((t) => (uploadText = t))
          "
        />
        <label class="fld">
          File content
          <textarea v-model="uploadText" rows="10" placeholder="Paste CSV or JSON here" />
        </label>
        <div class="row" style="margin-top: 10px">
          <button type="button" class="btn pri" @click="processUpload">Process file</button>
          <span class="sm mut">Processed with source "File upload".</span>
        </div>
        <div v-if="uploadResult" class="row" style="margin-top: 10px; gap: 8px; align-items: center">
          <StatusChip :status="uploadResult.status" />
          <span class="sm">{{ uploadResult.message }}</span>
        </div>
      </div>
      <div class="card">
        <h3>Templates</h3>
        <p class="sm mut" style="margin-top: 0">
          Sample files for two real meters of this simulator, D-1. Load one into the box, change
          values, process it.
        </p>
        <div class="row" style="margin-bottom: 12px">
          <button type="button" class="btn" @click="loadTemplate('csv')">Load CSV sample</button>
          <button type="button" class="btn" @click="loadTemplate('json')">Load JSON sample</button>
        </div>
        <h3 style="font-size: 16px">CSV columns</h3>
        <pre class="mono note" style="white-space: pre-wrap">msg_id,meter_id,date,channel,uom,reading,values
values = interval values separated by ";" (96 for 15-min, 24 for hourly)
reading = register value (leave values empty)</pre>
        <h3 style="font-size: 16px">JSON message</h3>
        <pre class="mono note" style="white-space: pre-wrap">{
  "msgId": "…",
  "meterId": "EM100001",
  "date": "YYYY-MM-DD",
  "channels": [
    { "code": "KWH15", "uom": "kWh", "values": […96] },
    { "code": "REGKWH", "uom": "kWh", "reading": 12345.6 }
  ]
}</pre>
      </div>
    </div>
  </template>

  <!-- Compose -->
  <template v-else-if="tab === 'compose'">
    <div class="grid g2">
      <div class="card">
        <h3>Compose a test message</h3>
        <form class="fgrid" @submit.prevent="processCompose">
          <label class="fld">
            Meter
            <input v-model="composeDev" list="dl-dev" />
          </label>
          <label class="fld">
            Measurement date
            <input v-model="composeDate" type="date" />
          </label>
          <label class="fld full">
            Channels
            <select>
              <option>Primary interval + register (default)</option>
              <option>Interval only</option>
              <option>Register only</option>
            </select>
          </label>
          <div class="row full" style="margin-top: 10px">
            <button type="submit" class="btn pri">Generate &amp; process</button>
            <span v-if="composeNote" class="sm mut">{{ composeNote }}</span>
          </div>
        </form>
        <datalist id="dl-dev">
          <option value="EM100001" />
          <option value="EM100002" />
          <option value="WM200001" />
        </datalist>
      </div>
      <div class="card">
        <h3>What this does</h3>
        <p class="sm mut" style="margin-top: 0">
          Builds one IF-style message for the selected meter-day, applies the same validation and
          VEE path as the live feed, and records the outcome in the message log and IMD list.
        </p>
        <p class="sm">
          Business date <b>{{ BUSINESS_DATE }}</b> · default D-1 <b>{{ d1 }}</b>
        </p>
      </div>
    </div>
  </template>

  <!-- IMD -->
  <template v-else>
    <div class="row" style="margin-bottom: 10px">
      <template v-for="s in ['Final', 'Held', 'Error', 'Duplicate', 'Rejected']" :key="s">
        <StatusChip :status="s" />
        <span class="sm" style="margin-right: 10px">{{ imdCnt(s) }}</span>
      </template>
    </div>
    <div class="filters">
      <input
        v-model="imdQ"
        type="search"
        placeholder="IMD ID, meter, message ID, correlation ID"
      />
      <select v-model="imdSt" aria-label="Status">
        <option value="">All statuses</option>
        <option value="Final">Final</option>
        <option value="Held">Held</option>
        <option value="Error">Error</option>
        <option value="Duplicate">Duplicate</option>
        <option value="Rejected">Rejected</option>
      </select>
      <select v-model="imdSrc" aria-label="Source">
        <option value="">All sources</option>
        <option value="IF">Interface feed</option>
        <option value="UPLOAD">File upload</option>
        <option value="MANUAL">Manual message</option>
      </select>
      <button type="button" class="btn">Reprocess all in error</button>
    </div>
    <div class="scroll">
      <table>
        <thead>
          <tr>
            <th>IMD</th>
            <th>Received</th>
            <th>Source</th>
            <th>Meter</th>
            <th>Channel</th>
            <th>Date</th>
            <th>Status</th>
            <th>Detail</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="m in filteredImd" :key="m.id" class="click">
            <td class="mono nw">{{ m.id }}</td>
            <td class="mono nw sm">{{ m.rcv.slice(5) }}</td>
            <td class="sm">{{ m.srcLabel }}</td>
            <td class="nw">{{ m.meter }}</td>
            <td class="mono">{{ m.channel }}</td>
            <td class="nw">{{ m.date }}</td>
            <td><StatusChip :status="m.st" /></td>
            <td class="sm">{{ m.detail }}</td>
          </tr>
          <tr v-if="!filteredImd.length">
            <td colspan="8" class="empty">No IMD records match.</td>
          </tr>
        </tbody>
      </table>
    </div>
  </template>
</template>
