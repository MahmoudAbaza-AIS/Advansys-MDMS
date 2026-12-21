<script setup lang="ts">
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { AuditEntry } from '@/shared/api/types';
import AsyncState from '@/shared/components/AsyncState.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { fetchAllPages } from '@/shared/download';
import { formatInstant } from '@/shared/formatting/format';
import { ApiError } from '@/shared/api/errors';

/** Full before/after values and hash-chain fields of one audit row. Key = audit id. */
const props = defineProps<{ entryKey: string }>();
const { t, locale } = useI18n();
const session = useSessionStore();
const res = useAsync(async (signal): Promise<AuditEntry> => {
  const id = Number(props.entryKey);
  // No single-row endpoint: look through the pages of the audit log (newest first).
  const all = await fetchAllPages<AuditEntry>((page, size) => getApi().listAudit({ page, size }, signal), 40);
  const hit = all.items.find((a) => a.id === id);
  if (!hit) throw new ApiError({ kind: 'not_found', message: t('audit.entry.notFound'), status: 404 });
  return hit;
});
const a = computed(() => res.data.value);

function pretty(v: string | null): string {
  if (v === null || v === undefined) return '';
  try {
    return JSON.stringify(JSON.parse(v), null, 2);
  } catch {
    return v;
  }
}
</script>

<template>
  <AsyncState v-if="res.loading.value && !a" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="res.error.value.message || t(`errors.${res.error.value.kind}`)" />
  <div v-if="a" class="grid" data-testid="audit-entry">
    <dl class="facts">
      <div><dt>{{ t('audit.col.time') }}</dt><dd>{{ formatInstant(a.occurredAtUtc, locale, session.timeZone) }}</dd></div>
      <div><dt>{{ t('audit.col.user') }}</dt><dd>{{ a.username }}</dd></div>
      <div><dt>{{ t('audit.col.role') }}</dt><dd>{{ a.roleCodes ?? '' }}</dd></div>
      <div><dt>{{ t('audit.col.action') }}</dt><dd class="mono">{{ a.action }}</dd></div>
      <div><dt>{{ t('audit.col.record') }}</dt><dd>{{ a.entityType }} <span class="mono">{{ a.entityId }}</span></dd></div>
      <div><dt>{{ t('audit.col.note') }}</dt><dd>{{ a.note ?? '' }}</dd></div>
      <div v-if="a.clientIp"><dt>{{ t('audit.entry.ip') }}</dt><dd class="mono">{{ a.clientIp }}</dd></div>
      <div><dt>{{ t('ing.columns.corr') }}</dt><dd class="mono sm">{{ a.corrId ?? '' }}</dd></div>
      <div><dt>{{ t('audit.entry.chain') }}</dt><dd class="mono sm">{{ a.chainId }} #{{ a.chainSeq }}</dd></div>
      <div><dt>{{ t('audit.entry.prevHash') }}</dt><dd class="mono sm" style="overflow-wrap: anywhere">{{ a.prevHash ?? t('common.none') }}</dd></div>
      <div><dt>{{ t('audit.entry.hash') }}</dt><dd class="mono sm" style="overflow-wrap: anywhere">{{ a.rowHash }}</dd></div>
    </dl>
    <div class="grid g2">
      <div>
        <h3>{{ t('audit.entry.before') }}</h3>
        <pre class="mono note payload">{{ pretty(a.beforeData) || t('common.none') }}</pre>
      </div>
      <div>
        <h3>{{ t('audit.entry.after') }}</h3>
        <pre class="mono note payload">{{ pretty(a.afterData) || t('common.none') }}</pre>
      </div>
    </div>
  </div>
</template>
