<script setup lang="ts">
import { computed, onMounted, onUnmounted, reactive, ref, watch } from 'vue';
import Button from 'primevue/button';
import InputNumber from 'primevue/inputnumber';
import InputText from 'primevue/inputtext';
import MultiSelect from 'primevue/multiselect';
import Tabs from 'primevue/tabs';
import TabList from 'primevue/tablist';
import Tab from 'primevue/tab';
import TabPanels from 'primevue/tabpanels';
import TabPanel from 'primevue/tabpanel';
import DataTable from 'primevue/datatable';
import Column from 'primevue/column';
import Tag from 'primevue/tag';
import Toast from 'primevue/toast';
import ProgressBar from 'primevue/progressbar';
import { useToast } from 'primevue/usetoast';
import {
  ALL_DEFECTS,
  api,
  getApiKey,
  setApiKey,
  type CommandInfo,
  type DstDay,
  type EventInfo,
  type FeedSettings,
  type FleetMeter,
  type LogLine,
  type MessageInfo,
  type Scenario,
  type Status,
} from './api';

const toast = useToast();
const status = ref<Status | null>(null);
const loadError = ref<string | null>(null);
const busy = ref<string | null>(null);
const scenarios = ref<Scenario[]>([]);
const dstDays = ref<DstDay[]>([]);
const apiKey = ref(getApiKey());
const settings = reactive<FeedSettings>({
  ratePerSecond: 5,
  batchSize: 100,
  defectPercent: 10,
  defectTypes: [...ALL_DEFECTS],
  latePercent: 5,
  lateDelayMinutes: 20,
  correctionPercent: 30,
  eventsPerMeterPerDay: 0.02,
  commissionPerDay: 2,
  commandPollSeconds: 5,
  commandFailurePercent: 5,
});
const settingsLoaded = ref(false);
const backfill = reactive({ from: '', to: '', meters: null as number | null, defectPercent: 5 as number | null });
const commissionCount = ref(5);
const tab = ref('messages');
const messages = ref<MessageInfo[]>([]);
const commands = ref<CommandInfo[]>([]);
const events = ref<EventInfo[]>([]);
const fleet = ref<{ total: number; items: FleetMeter[] }>({ total: 0, items: [] });
const fleetQuery = ref('');
const log = ref<LogLine[]>([]);
const defectOptions = ALL_DEFECTS.map((d) => ({ label: d, value: d }));

const c = (name: string) => status.value?.counters?.[name] ?? 0;
const tiles = computed(() => [
  { label: 'Meters', value: status.value?.meters ?? 0 },
  { label: 'To send today', value: status.value?.feed.remaining ?? 0 },
  { label: 'Sent', value: c('sent') },
  { label: 'With defects', value: c('defects') },
  { label: 'Late', value: c('late') },
  { label: 'Corrections', value: c('corrections') },
  { label: 'Duplicates', value: c('duplicates') },
  { label: 'Events', value: c('events') },
  { label: 'Commands executed', value: c('commandsExecuted') },
]);
const backfillPct = computed(() => {
  const b = status.value?.backfill;
  return b && b.total > 0 ? Math.round((100 * b.done) / b.total) : 0;
});

async function guard<T>(label: string, action: () => Promise<T>, success?: (r: T) => string): Promise<T | undefined> {
  busy.value = label;
  try {
    const r = await action();
    if (success) toast.add({ severity: 'success', summary: label, detail: success(r), life: 4000 });
    return r;
  } catch (e) {
    toast.add({ severity: 'error', summary: label, detail: (e as Error).message, life: 6000 });
    return undefined;
  } finally {
    busy.value = null;
  }
}

async function refreshStatus() {
  try {
    status.value = await api.status();
    loadError.value = null;
    if (!settingsLoaded.value && status.value.settings) {
      Object.assign(settings, status.value.settings);
      settingsLoaded.value = true;
    }
  } catch (e) {
    loadError.value = (e as Error).message;
  }
}

async function refreshTab() {
  try {
    if (tab.value === 'messages') messages.value = await api.messages();
    else if (tab.value === 'commands') commands.value = await api.commands();
    else if (tab.value === 'events') events.value = await api.events();
    else if (tab.value === 'fleet') fleet.value = await api.fleet(0, 200, fleetQuery.value);
    else if (tab.value === 'log') log.value = await api.log();
  } catch {
    /* shown by the status error line */
  }
}

const startFeed = () => guard('Start feed', api.start, () => 'Feed started').then(refreshStatus);
const stopFeed = () => guard('Stop feed', api.stop, () => 'Feed stopped').then(refreshStatus);
const saveSettings = () => guard('Save settings', () => api.saveSettings({ ...settings }), () => 'Settings applied');
const runScenario = (name: string) => guard(`Scenario ${name}`, () => api.runScenario(name), (r) => r.summary).then(refreshStatus);
const startBackfill = () =>
  guard(
    'Back-fill',
    () => api.backfill({ from: backfill.from, to: backfill.to, meters: backfill.meters || null, defectPercent: backfill.defectPercent }),
    () => 'Back-fill started',
  ).then(refreshStatus);
const commission = () =>
  guard('Commission', () => api.commission(commissionCount.value), (r) => `${r.meters.length} meter(s): ${r.meters.map((m) => m.meterNo).join(', ')}`).then(refreshTab);

async function downloadMasterData() {
  const blob = await guard('Master data', api.masterdata);
  if (!blob) return;
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = 'hessim-masterdata.zip';
  a.click();
  URL.revokeObjectURL(url);
}

watch(apiKey, (v) => setApiKey(v));
watch(tab, refreshTab);

let timer: ReturnType<typeof setInterval> | undefined;
onMounted(async () => {
  await refreshStatus();
  const today = status.value?.today ?? new Date().toISOString().slice(0, 10);
  const y = new Date(`${today}T00:00:00Z`);
  y.setUTCDate(y.getUTCDate() - 1);
  backfill.to = y.toISOString().slice(0, 10);
  y.setUTCDate(y.getUTCDate() - 1);
  backfill.from = y.toISOString().slice(0, 10);
  try {
    scenarios.value = await api.scenarios();
    dstDays.value = await api.dstDays(Number(today.slice(0, 4)));
  } catch {
    /* reported via status */
  }
  await refreshTab();
  timer = setInterval(() => {
    void refreshStatus();
    void refreshTab();
  }, 3000);
});
onUnmounted(() => clearInterval(timer));
</script>

<template>
  <Toast />
  <header class="app-header">
    <h1>Advansys HES Simulator</h1>
    <div class="meta" v-if="status">
      <span>Today <b>{{ status.today }}</b> ({{ status.timeZone }})</span>
      <span>Collecting <b>{{ status.collectingDate }}</b></span>
      <span>Provider <b data-test="provider">{{ status.provider }}</b></span>
      <span>Seed <b>{{ status.seed }}</b></span>
    </div>
    <div class="actions">
      <Tag :severity="status?.feed.running ? 'success' : 'secondary'" :value="status?.feed.running ? 'Feed running' : 'Feed stopped'" />
      <Button label="Start feed" icon="pi pi-play" data-test="start" :disabled="!!status?.feed.running || !!busy" @click="startFeed" />
      <Button label="Stop feed" icon="pi pi-stop" severity="secondary" data-test="stop" :disabled="!status?.feed.running || !!busy" @click="stopFeed" />
      <InputText v-model="apiKey" placeholder="API key (optional)" type="password" size="small" aria-label="API key" />
    </div>
  </header>

  <main>
    <p v-if="loadError" class="error">Cannot reach the simulator API: {{ loadError }}</p>
    <p v-if="status?.databaseError" class="error">Database: {{ status.databaseError }}</p>
    <p v-if="status && !status.databaseConfigured" class="error">No database configured (Simulator:Database:ConnectionString).</p>

    <section class="tiles" aria-label="Counters">
      <div v-for="t in tiles" :key="t.label" class="tile">
        <div class="label">{{ t.label }}</div>
        <div class="value" :data-test="`tile-${t.label}`">{{ t.value.toLocaleString() }}</div>
      </div>
    </section>

    <section class="panels">
      <div class="panel">
        <h2>Feed settings</h2>
        <div class="form-grid">
          <label>Rate (messages/s)<InputNumber v-model="settings.ratePerSecond" :min="0.1" :max="10000" :maxFractionDigits="2" /></label>
          <label>Transaction size<InputNumber v-model="settings.batchSize" :min="1" :max="5000" /></label>
          <label>Defects %<InputNumber v-model="settings.defectPercent" :min="0" :max="100" :maxFractionDigits="2" /></label>
          <label>Late %<InputNumber v-model="settings.latePercent" :min="0" :max="100" :maxFractionDigits="2" /></label>
          <label class="wide">Defect types<MultiSelect v-model="settings.defectTypes" :options="defectOptions" optionLabel="label" optionValue="value" display="chip" /></label>
          <label>Late delay (min)<InputNumber v-model="settings.lateDelayMinutes" :min="0" :max="1440" /></label>
          <label>Corrections % of defects<InputNumber v-model="settings.correctionPercent" :min="0" :max="100" /></label>
          <label>Events per meter/day<InputNumber v-model="settings.eventsPerMeterPerDay" :min="0" :max="10" :maxFractionDigits="3" /></label>
          <label>New meters per day<InputNumber v-model="settings.commissionPerDay" :min="0" :max="1000" /></label>
          <label>Command polling (s)<InputNumber v-model="settings.commandPollSeconds" :min="1" :max="3600" /></label>
          <label>Command failures %<InputNumber v-model="settings.commandFailurePercent" :min="0" :max="100" /></label>
        </div>
        <Button label="Save settings" icon="pi pi-save" class="mt" style="margin-top: 0.75rem" :disabled="!!busy" @click="saveSettings" />
      </div>

      <div class="panel">
        <h2>Test scenarios</h2>
        <div class="scenarios">
          <div v-for="s in scenarios" :key="s.name" class="scenario">
            <Button :label="s.name" size="small" outlined :data-test="`scenario-${s.name}`" :disabled="!!busy" @click="runScenario(s.name)" />
            <small :title="`Expected in the MDMS: ${s.expectedInMdms}`">{{ s.sends }}</small>
          </div>
        </div>
      </div>

      <div class="panel">
        <h2>Back-fill</h2>
        <div class="form-grid">
          <label>From<input type="date" v-model="backfill.from" /></label>
          <label>To<input type="date" v-model="backfill.to" /></label>
          <label>Meters (empty = all)<InputNumber v-model="backfill.meters" :min="1" /></label>
          <label>Defects %<InputNumber v-model="backfill.defectPercent" :min="0" :max="100" /></label>
        </div>
        <Button label="Start back-fill" icon="pi pi-history" style="margin-top: 0.75rem" :disabled="!!busy || !!status?.backfill?.running" @click="startBackfill" />
        <div v-if="status?.backfill" style="margin-top: 0.75rem">
          <ProgressBar :value="backfillPct" />
          <small>
            Run {{ status.backfill.runId }}: {{ status.backfill.from }}..{{ status.backfill.to }}, {{ status.backfill.meters }} meters,
            {{ status.backfill.messages }} messages {{ status.backfill.running ? '(running)' : '(done)' }}
            <span v-if="status.backfill.error" class="error">{{ status.backfill.error }}</span>
          </small>
        </div>
        <p class="dst">
          Daylight-saving days {{ status?.today?.slice(0, 4) }}:
          <span v-for="d in dstDays" :key="d.date"> {{ d.date }} ({{ d.hours }} h, {{ d.quarterHours }} quarter-hours);</span>
          <span v-if="dstDays.length === 0"> none</span>
        </p>
        <Button label="Download matching MDMS master data (CSV)" icon="pi pi-download" text @click="downloadMasterData" />
      </div>
    </section>

    <section class="panel">
      <Tabs v-model:value="tab">
        <TabList>
          <Tab value="messages">Messages</Tab>
          <Tab value="commands">Commands</Tab>
          <Tab value="events">Events</Tab>
          <Tab value="fleet">Fleet</Tab>
          <Tab value="log">Activity log</Tab>
        </TabList>
        <TabPanels>
          <TabPanel value="messages">
            <DataTable :value="messages" size="small" scrollable scrollHeight="400px">
              <Column field="sentAtUtc" header="Sent (UTC)" />
              <Column field="batchRef" header="Message ID" />
              <Column field="meterNo" header="Meter" />
              <Column field="readDate" header="Day" />
              <Column field="intervals" header="Intervals" />
              <Column header="Flags">
                <template #body="{ data }">
                  <Tag v-if="data.isLate" value="late" severity="warn" />
                  <Tag v-if="data.isResend" value="resend" severity="info" />
                  <Tag v-if="data.defect" :value="data.defect" severity="danger" />
                </template>
              </Column>
              <Column field="origin" header="Origin" />
            </DataTable>
          </TabPanel>
          <TabPanel value="commands">
            <DataTable :value="commands" size="small" scrollable scrollHeight="400px">
              <Column field="commandRef" header="Command" />
              <Column field="commandType" header="Type" />
              <Column field="meterNo" header="Meter" />
              <Column field="status" header="Status" />
              <Column field="resultCode" header="Result" />
              <Column field="resultText" header="Text" />
              <Column field="resultBatchRef" header="Read batch" />
            </DataTable>
          </TabPanel>
          <TabPanel value="events">
            <DataTable :value="events" size="small" scrollable scrollHeight="400px">
              <Column field="occurredAtUtc" header="Occurred (UTC)" />
              <Column field="meterNo" header="Meter" />
              <Column field="eventCode" header="Event" />
              <Column field="severity" header="Severity" />
              <Column field="details" header="Details" />
            </DataTable>
          </TabPanel>
          <TabPanel value="fleet">
            <div class="actions" style="margin-bottom: 0.5rem">
              <InputText v-model="fleetQuery" placeholder="Search meter" size="small" @keyup.enter="refreshTab" />
              <InputNumber v-model="commissionCount" :min="1" :max="1000" size="small" />
              <Button label="Commission meters" icon="pi pi-plus" size="small" :disabled="!!busy" @click="commission" />
              <small>{{ fleet.total }} meters</small>
            </div>
            <DataTable :value="fleet.items" size="small" scrollable scrollHeight="400px">
              <Column field="meterNo" header="Meter" />
              <Column field="configCode" header="Config" />
              <Column field="model" header="Model" />
              <Column field="customerClass" header="Class" />
              <Column field="relayState" header="Relay" />
              <Column header="Notes">
                <template #body="{ data }">
                  <Tag v-if="data.isRollover" value="rollover" severity="warn" />
                  <Tag v-if="data.isCommissioned" value="commissioned" severity="info" />
                </template>
              </Column>
            </DataTable>
          </TabPanel>
          <TabPanel value="log">
            <DataTable :value="log" size="small" scrollable scrollHeight="400px">
              <Column field="atUtc" header="Time (UTC)" />
              <Column field="level" header="Level" />
              <Column field="text" header="Text" />
            </DataTable>
          </TabPanel>
        </TabPanels>
      </Tabs>
    </section>
  </main>
</template>
