<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { AuditEntry, AuditQuery } from '@/shared/api/types';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { downloadBlob, downloadCsv, fetchAllPages } from '@/shared/download';
import { formatInstant } from '@/shared/formatting/format';
import { useNotify } from '@/shared/ui/notify';

/**
 * Audit log (prototype index.html 878-882) on GET /admin/audit, with chain verification (GET /admin/audit/verify).
 * CSV: proposed GET /admin/audit/export, otherwise generated from the filtered rows of GET /admin/audit.
 * The audit API filters by exact user, action, record type and record id (no free-text search).
 */
const { t, locale } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const api = getApi();

const toQuery = (f: { username?: string; action?: string; entityType?: string; entityId?: string; from?: string; to?: string }): AuditQuery => ({
  username: f.username || undefined,
  action: f.action || undefined,
  entityType: f.entityType || undefined,
  entityId: f.entityId || undefined,
  fromUtc: f.from ? new Date(`${f.from}T00:00:00`).toISOString() : undefined,
  toUtc: f.to ? new Date(Date.parse(`${f.to}T00:00:00`) + 86_400_000).toISOString() : undefined,
});
const list = usePagedList<AuditEntry, Record<'username' | 'action' | 'entityType' | 'entityId' | 'from' | 'to', string>>((q, s) => api.listAudit({ ...toQuery(q), page: q.page, size: q.size }, s), {
  username: '', action: '', entityType: '', entityId: '', from: '', to: '',
});

const verification = ref<Awaited<ReturnType<typeof api.verifyAudit>> | null>(null);
const verifying = ref(false);
async function verify(): Promise<void> {
  verifying.value = true;
  try {
    verification.value = await api.verifyAudit();
    if (verification.value.valid) notify.ok(t('audit.verify.ok', { n: verification.value.rowsChecked }));
    else notify.warn(t('audit.verify.failed', { n: verification.value.problems.length }));
  } catch (e) {
    notify.error(e);
  } finally {
    verifying.value = false;
  }
}

const exporting = ref(false);
const exportNote = ref('');
const CSV_HEAD = ['id', 'occurredAtUtc', 'username', 'roleCodes', 'action', 'entityType', 'entityId', 'note', 'beforeData', 'afterData', 'clientIp', 'corrId', 'chainId', 'chainSeq', 'prevHash', 'rowHash'];
async function exportCsv(): Promise<void> {
  exporting.value = true;
  exportNote.value = '';
  const query = toQuery(list.filters);
  try {
    const server = await api.exportAudit(query);
    if (server) downloadBlob(server, 'audit.csv');
    else {
      const all = await fetchAllPages<AuditEntry>((page, size) => api.listAudit({ ...query, page, size }));
      downloadCsv(
        'audit.csv',
        CSV_HEAD,
        all.items.map((a) => CSV_HEAD.map((k) => (a as unknown as Record<string, unknown>)[k] ?? '')),
      );
      if (!all.complete) exportNote.value = t('audit.exportPartial', { n: all.items.length, total: all.total });
    }
    notify.ok(t('audit.exported'));
  } catch (e) {
    notify.error(e);
  } finally {
    exporting.value = false;
  }
}

function short(v: string | null): string {
  if (!v) return '';
  return v.length > 80 ? `${v.slice(0, 80)}…` : v;
}

const entityTypes = computed(() => [...new Set(list.rows.value.map((a) => a.entityType))].sort());
</script>

<template>
  <PageHeader :title="t('audit.title')" :context="t('audit.subtitle')" :reqs="['NFR-SEC-003', 'FR-VEE-004', 'NFR-MAINT-001']">
    <template #actions>
      <button type="button" class="btn" :disabled="verifying" data-testid="audit-verify" @click="verify">{{ t('audit.verify.button') }}</button>
      <button type="button" class="btn" :disabled="exporting" data-testid="audit-export" @click="exportCsv">{{ t('reports.export') }}</button>
    </template>
  </PageHeader>

  <div v-if="verification" class="note" role="status" data-testid="audit-verification" :class="{ 'bad-t': !verification.valid }">
    <b>{{ verification.valid ? t('audit.verify.ok', { n: verification.rowsChecked }) : t('audit.verify.failed', { n: verification.problems.length }) }}</b>
    · {{ t('audit.verify.chains', { n: verification.chains }) }} · {{ formatInstant(verification.checkedAtUtc, locale, session.timeZone) }}
    <ul v-if="verification.problems.length" class="sm">
      <li v-for="(p, i) in verification.problems" :key="i">{{ p }}</li>
    </ul>
  </div>
  <p v-if="exportNote" class="sm mut">{{ exportNote }}</p>

  <div class="filters">
    <input v-model="list.filters.username" type="search" :placeholder="t('audit.filters.user')" :aria-label="t('audit.filters.user')" list="audit-users" />
    <datalist id="audit-users"><option value="system" /></datalist>
    <input v-model="list.filters.action" type="search" :placeholder="t('audit.filters.action')" :aria-label="t('audit.filters.action')" />
    <input v-model="list.filters.entityType" type="search" :placeholder="t('audit.filters.entityType')" :aria-label="t('audit.filters.entityType')" list="audit-entities" />
    <datalist id="audit-entities"><option v-for="e in entityTypes" :key="e" :value="e" /></datalist>
    <input v-model="list.filters.entityId" type="search" :placeholder="t('audit.filters.entityId')" :aria-label="t('audit.filters.entityId')" />
    <label class="row sm" style="gap: 4px">{{ t('usage.calc.from') }} <input v-model="list.filters.from" type="date" /></label>
    <label class="row sm" style="gap: 4px">{{ t('usage.calc.to') }} <input v-model="list.filters.to" type="date" /></label>
  </div>
  <p class="sm mut">{{ t('audit.filters.hint') }}</p>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :correlation-id="list.error.value.correlationId" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="audit-table">
      <thead>
        <tr>
          <th>{{ t('audit.col.time') }}</th><th>{{ t('audit.col.user') }}</th><th>{{ t('audit.col.role') }}</th><th>{{ t('audit.col.action') }}</th>
          <th>{{ t('audit.col.record') }}</th><th>{{ t('audit.col.note') }}</th><th>{{ t('audit.col.change') }}</th><th />
        </tr>
      </thead>
      <tbody>
        <tr v-for="x in list.rows.value" :key="x.id">
          <td class="mono sm nw">{{ formatInstant(x.occurredAtUtc, locale, session.timeZone) }}</td>
          <td class="sm nw"><bdi>{{ x.username }}</bdi></td>
          <td class="mono sm">{{ x.roleCodes ?? '' }}</td>
          <td class="mono sm">{{ x.action }}</td>
          <td class="sm"><span class="mut">{{ x.entityType }}</span> <span class="mono"><bdi>{{ x.entityId ?? '' }}</bdi></span></td>
          <td class="sm">{{ x.note ?? '' }}</td>
          <td class="sm mono">
            <template v-if="x.beforeData != null || x.afterData != null"><bdi>{{ short(x.beforeData) }}</bdi> → <bdi>{{ short(x.afterData) }}</bdi></template>
          </td>
          <td><button type="button" class="btn sm" @click="dialogs.open('audit-entry', String(x.id), `${x.action} · ${x.entityType} ${x.entityId ?? ''}`)">{{ t('common.open') }}</button></td>
        </tr>
        <tr v-if="!list.loading.value && !list.rows.value.length"><td colspan="8" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
