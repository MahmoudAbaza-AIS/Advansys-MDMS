<script setup lang="ts">
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import PageHeader from '@/shared/components/PageHeader.vue';
import { TRACE_ROWS, TRACE_SOURCE_DATE } from '../traceability';

/** Requirements traceability: static content matching docs/project/requirements-traceability.md (SRS requirements). */
const { t } = useI18n();
const router = useRouter();

function openRoute(name: string): void {
  if (name && router.hasRoute(name)) void router.push({ name });
}

function tone(status: string): string {
  if (status.startsWith('DONE')) return 'ok';
  if (status.startsWith('NOT STARTED')) return 'mut';
  return 'warn';
}
</script>

<template>
  <PageHeader :title="t('trace.title')" :context="t('trace.subtitle', { date: TRACE_SOURCE_DATE })" />

  <div class="scroll">
    <table data-testid="trace-table">
      <thead>
        <tr>
          <th>{{ t('trace.col.id') }}</th>
          <th>{{ t('trace.col.title') }}</th>
          <th>{{ t('trace.col.source') }}</th>
          <th>{{ t('trace.col.path') }}</th>
          <th>{{ t('trace.col.status') }}</th>
          <th>{{ t('trace.col.verification') }}</th>
          <th />
        </tr>
      </thead>
      <tbody>
        <tr v-for="r in TRACE_ROWS" :key="r.id">
          <td class="mono nw"><b>{{ r.id }}</b></td>
          <td>{{ r.title }}</td>
          <td class="sm">{{ r.source }}</td>
          <td class="sm">{{ r.path }}</td>
          <td><span class="chip" :class="tone(r.status)">{{ r.status }}</span></td>
          <td class="sm">{{ r.verification }}</td>
          <td>
            <button v-if="r.route && router.hasRoute(r.route)" type="button" class="btn sm" @click="openRoute(r.route)">{{ t('common.open') }}</button>
          </td>
        </tr>
      </tbody>
    </table>
  </div>

  <p class="note" style="margin-top: 14px">{{ t('trace.note') }}</p>
</template>
