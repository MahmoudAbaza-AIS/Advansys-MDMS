<script setup lang="ts">
import { ref, shallowRef } from 'vue';
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { ImportDetail, ImportType } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { usePagedList } from '@/shared/composables/usePagedList';
import { formatInstant, formatNumber } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** Master-data imports (decision 26): CSV / XLSX with templates and a row error report; history of jobs. */
const { t, locale } = useI18n();
const session = useSessionStore();
const notify = useNotify();
const TYPES: ImportType[] = ['ACCOUNT', 'SERVICE_POINT', 'DEVICE', 'INSTALL'];
const type = ref<ImportType>('DEVICE');
const file = ref<File | null>(null);
const running = ref(false);
const result = shallowRef<ImportDetail | null>(null);
const list = usePagedList((q, signal) => getApi().listImports(q, signal), { q: '' });
const canRun = () => can(session.permissions, 'import.run');

function pick(e: Event): void {
  file.value = (e.target as HTMLInputElement).files?.[0] ?? null;
}

async function run(): Promise<void> {
  if (!file.value) return;
  running.value = true;
  try {
    result.value = await getApi().runImport(type.value, file.value);
    notify.ok(`${result.value.job.jobNo}: ${t(`statusLabel.${result.value.job.status}`, result.value.job.status)}`);
    await list.load();
  } catch (e) {
    notify.error(e);
  } finally {
    running.value = false;
  }
}

async function template(format: 'csv' | 'xlsx'): Promise<void> {
  try {
    const blob = await getApi().importTemplate(type.value, format);
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `${type.value.toLowerCase()}-template.${format}`;
    a.click();
    URL.revokeObjectURL(a.href);
  } catch (e) {
    notify.error(e);
  }
}

async function show(id: number): Promise<void> {
  try {
    result.value = await getApi().getImport(id);
  } catch (e) {
    notify.error(e);
  }
}
</script>

<template>
  <PageHeader :title="t('imp.title')" :context="t('imp.subtitle')" />

  <form v-if="canRun()" class="card fgrid" style="margin-bottom: 14px" data-testid="import-form" @submit.prevent="run">
    <label class="fld">
      {{ t('imp.type') }}
      <select v-model="type" name="importType">
        <option v-for="x in TYPES" :key="x" :value="x">{{ t(`imp.types.${x}`) }}</option>
      </select>
    </label>
    <label class="fld">
      {{ t('imp.file') }}
      <input type="file" accept=".csv,.xlsx" name="file" @change="pick" />
    </label>
    <div class="full row wrap" style="gap: 8px">
      <button type="submit" class="btn pri" :disabled="!file || running">{{ t('imp.run') }}</button>
      <button type="button" class="btn" @click="template('csv')">{{ t('imp.template') }} CSV</button>
      <button type="button" class="btn" @click="template('xlsx')">{{ t('imp.template') }} XLSX</button>
    </div>
  </form>
  <p v-else class="sm mut">{{ t('imp.noPermission') }}</p>

  <section v-if="result" class="card" style="margin-bottom: 14px" data-testid="import-result">
    <h3>{{ t('imp.result', { job: result.job.jobNo }) }} <span class="chip" :class="statusTone(result.job.status)">{{ t(`statusLabel.${result.job.status}`, result.job.status) }}</span></h3>
    <p class="sm">
      {{ t('imp.columns.total') }} {{ formatNumber(result.job.totalRows, locale) }} · {{ t('imp.columns.created') }} {{ result.job.createdRows }} · {{ t('imp.columns.updated') }} {{ result.job.updatedRows }} ·
      {{ t('imp.columns.unchanged') }} {{ result.job.unchangedRows }} · {{ t('imp.columns.failed') }} {{ result.job.failedRows }}
    </p>
    <h4>{{ t('imp.errors') }}</h4>
    <p v-if="!result.errors.length" class="sm mut">{{ t('imp.none') }}</p>
    <div v-else class="scroll">
      <table>
        <thead><tr><th>{{ t('imp.columns.row') }}</th><th>{{ t('imp.columns.field') }}</th><th>{{ t('imp.columns.message') }}</th></tr></thead>
        <tbody><tr v-for="(e, i) in result.errors" :key="i"><td>{{ e.rowNo }}</td><td class="mono">{{ e.fieldName ?? '' }}</td><td>{{ e.message }}</td></tr></tbody>
      </table>
    </div>
  </section>

  <h3>{{ t('imp.history') }}</h3>
  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="imports-table">
      <thead>
        <tr>
          <th>{{ t('imp.columns.job') }}</th><th>{{ t('imp.columns.type') }}</th><th>{{ t('imp.columns.file') }}</th><th>{{ t('imp.columns.status') }}</th><th>{{ t('imp.columns.total') }}</th>
          <th>{{ t('imp.columns.created') }}</th><th>{{ t('imp.columns.updated') }}</th><th>{{ t('imp.columns.unchanged') }}</th><th>{{ t('imp.columns.failed') }}</th><th>{{ t('imp.columns.by') }}</th><th>{{ t('imp.columns.at') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="j in list.rows.value" :key="j.id" class="click" tabindex="0" @click="show(j.id)">
          <td class="mono">{{ j.jobNo }}</td><td>{{ t(`imp.types.${j.importType}`, j.importType) }}</td><td>{{ j.fileName }}</td>
          <td><span class="chip" :class="statusTone(j.status)">{{ t(`statusLabel.${j.status}`, j.status) }}</span></td>
          <td>{{ formatNumber(j.totalRows, locale) }}</td><td>{{ j.createdRows }}</td><td>{{ j.updatedRows }}</td><td>{{ j.unchangedRows }}</td><td>{{ j.failedRows }}</td>
          <td>{{ j.createdBy }}</td><td>{{ formatInstant(j.createdAtUtc, locale, session.timeZone) }}</td>
        </tr>
        <tr v-if="!list.loading.value && list.rows.value.length === 0"><td colspan="11" class="mut">{{ t('states.empty') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
