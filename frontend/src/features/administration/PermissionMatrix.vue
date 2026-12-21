<script setup lang="ts">
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import { getApi } from '@/shared/api/createApi';
import AsyncState from '@/shared/components/AsyncState.vue';
import { useAsync } from '@/shared/composables/useAsync';

/** Permission matrix from GET /admin/roles and GET /admin/permissions, showing the origin of each grant (Q-04). */
defineProps<{ editableHint?: boolean }>();
const { t, te } = useI18n();
const api = getApi();
const res = useAsync(async (s) => {
  const [roles, permissions] = await Promise.all([api.listRoles(s), api.listPermissions(s)]);
  return { roles, permissions };
});

const categories = computed(() => {
  const groups = new Map<string, { code: string; description: string }[]>();
  for (const p of res.data.value?.permissions ?? []) {
    const list = groups.get(p.category) ?? [];
    list.push(p);
    groups.set(p.category, list);
  }
  return [...groups.entries()];
});

function grant(roleId: number, code: string): string | null {
  return res.data.value?.roles.find((r) => r.id === roleId)?.permissions.find((p) => p.code === code)?.origin ?? null;
}

function originLabel(origin: string): string {
  const key = `roles.origin.${origin}`;
  return te(key) ? t(key) : origin;
}
</script>

<template>
  <AsyncState v-if="res.loading.value && !res.data.value" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-else-if="res.data.value" data-testid="permission-matrix">
    <p class="note" data-testid="matrix-proposed">
      <span class="tbd">{{ t('roles.proposedBadge') }}</span>
      {{ t('roles.proposedNote') }}
    </p>
    <div class="scroll">
      <table class="mx">
        <thead>
          <tr>
            <th>{{ t('roles.permission') }}</th>
            <th v-for="r in res.data.value.roles" :key="r.id" :title="r.name">
              <span class="mono">{{ r.code }}</span>
              <span v-if="!r.isSystem" class="sm mut"> ({{ t('roles.custom') }})</span>
            </th>
          </tr>
        </thead>
        <tbody>
          <template v-for="[category, perms] in categories" :key="category">
            <tr><th :colspan="res.data.value.roles.length + 1" scope="rowgroup" style="text-align: start">{{ category }}</th></tr>
            <tr v-for="p in perms" :key="p.code">
              <td><span class="mono">{{ p.code }}</span><br /><span class="sm mut">{{ p.description }}</span></td>
              <td v-for="r in res.data.value.roles" :key="r.id" style="text-align: center">
                <template v-if="grant(r.id, p.code)">
                  <b class="ok-t" :aria-label="t('roles.granted')">✓</b>
                  <br />
                  <span class="chip sm" :class="grant(r.id, p.code) === 'PROPOSED' ? 'warn' : ''" :data-origin="grant(r.id, p.code)">{{ originLabel(grant(r.id, p.code)!) }}</span>
                </template>
                <span v-else class="mut" :aria-label="t('roles.notGranted')">·</span>
              </td>
            </tr>
          </template>
        </tbody>
      </table>
    </div>
    <p class="sm mut">
      {{ res.data.value.roles.map((r) => `${r.code} = ${r.name}`).join(' · ') }}.
      {{ t('roles.originLegend') }}
    </p>
  </div>
</template>
