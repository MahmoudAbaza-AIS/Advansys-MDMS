<script setup lang="ts">
import { ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useConfirm } from 'primevue/useconfirm';
import { getApi } from '@/shared/api/createApi';
import type { RoleDto } from '@/shared/api/types';
import AsyncState from '@/shared/components/AsyncState.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { useNotify } from '@/shared/ui/notify';
import PermissionMatrix from '../PermissionMatrix.vue';

/** Roles: list, permission matrix with grant origin, create/edit/delete custom roles. System roles cannot be deleted. */
const { t } = useI18n();
const dialogs = useDialogs();
const confirm = useConfirm();
const notify = useNotify();
const api = getApi();
const roles = useAsync((s) => api.listRoles(s));
const matrixVersion = ref(0);
watch(
  () => dialogs.stack.length,
  (n) => {
    if (n === 0) {
      void roles.load();
      matrixVersion.value++;
    }
  },
);

function remove(r: RoleDto): void {
  confirm.require({
    header: t('roles.delete'),
    message: t('roles.deleteConfirm', { code: r.code }),
    acceptLabel: t('roles.delete'),
    rejectLabel: t('common.cancel'),
    acceptProps: { severity: 'danger' },
    accept: async () => {
      try {
        await api.deleteRole(r.id);
        notify.ok(t('roles.deleted', { code: r.code }));
        await roles.load();
        matrixVersion.value++;
      } catch (e) {
        notify.error(e);
      }
    },
  });
}
</script>

<template>
  <PageHeader :title="t('roles.title')" :context="t('roles.subtitle')" :reqs="['NFR-SEC-001', 'FR-OPS-005']">
    <template #actions>
      <button type="button" class="btn pri" data-testid="role-new" @click="dialogs.open('role-form', 'new', t('roles.new'))">{{ t('roles.new') }}</button>
    </template>
  </PageHeader>

  <AsyncState v-if="roles.error.value" kind="error" :message="t(`errors.${roles.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="roles.load()" />
  <div v-else class="card scroll" style="margin-bottom: 16px">
    <table data-testid="roles-table">
      <thead>
        <tr>
          <th>{{ t('roles.code') }}</th><th>{{ t('roles.name') }}</th><th>{{ t('roles.description') }}</th><th>{{ t('roles.type') }}</th>
          <th class="n">{{ t('roles.users') }}</th><th class="n">{{ t('roles.grants') }}</th><th>{{ t('common.actions') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="r in roles.data.value ?? []" :key="r.id">
          <td class="mono"><b>{{ r.code }}</b></td>
          <td>{{ r.name }}</td>
          <td class="sm">{{ r.description ?? '' }}</td>
          <td><span class="chip">{{ r.isSystem ? t('roles.system') : t('roles.custom') }}</span></td>
          <td class="n">{{ r.users }}</td>
          <td class="n">{{ r.permissions.length }}</td>
          <td class="nw">
            <button type="button" class="btn sm" @click="dialogs.open('role-form', String(r.id), t('roles.edit', { code: r.code }))">{{ t('common.edit') }}</button>
            <button
              type="button"
              class="btn sm red"
              style="margin-inline-start: 6px"
              :disabled="r.isSystem || r.users > 0"
              :title="r.isSystem ? t('roles.systemNoDelete') : r.users > 0 ? t('roles.inUse') : undefined"
              :data-testid="`role-delete-${r.code}`"
              @click="remove(r)"
            >
              {{ t('roles.delete') }}
            </button>
          </td>
        </tr>
      </tbody>
    </table>
  </div>

  <h3 style="font-size: 20px; margin: 10px 0 8px">{{ t('roles.matrix') }}</h3>
  <PermissionMatrix :key="matrixVersion" />
</template>
