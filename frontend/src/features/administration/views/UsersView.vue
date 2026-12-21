<script setup lang="ts">
import { computed, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useConfirm } from 'primevue/useconfirm';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { UserDto } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { formatInstant } from '@/shared/formatting/format';
import { useNotify } from '@/shared/ui/notify';
import PermissionMatrix from '../PermissionMatrix.vue';

/** Users (prototype index.html 872-876) on /admin/users; roles and active flag change through PUT /admin/users/{id}. */
const { t, locale } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const notify = useNotify();
const confirm = useConfirm();
const api = getApi();
const list = usePagedList((q, s) => api.listUsers(q, s), { q: '' });
const canRoles = computed(() => can(session.permissions, 'admin.roles'));
const roles = useAsync((s) => api.listRoles(s), { immediate: canRoles.value });
watch(() => dialogs.stack.length, (n) => n === 0 && list.load());

const isLocked = (u: UserDto) => !!u.lockedUntilUtc && Date.parse(u.lockedUntilUtc) > Date.now();

async function save(u: UserDto, patch: Partial<Pick<UserDto, 'isActive' | 'roles'>>, message: string): Promise<void> {
  try {
    await api.saveUser(
      u.id,
      { username: u.username, displayName: u.displayName, email: u.email, authSource: u.authSource === 'SSO' ? 'SSO' : 'LOCAL', isActive: patch.isActive ?? u.isActive, roles: patch.roles ?? u.roles, password: null },
      u.rowVersion,
    );
    notify.ok(message);
  } catch (e) {
    notify.error(e);
  }
  await list.load();
}

function changeRoles(u: UserDto, event: Event): void {
  const select = event.target as HTMLSelectElement;
  const chosen = [...select.selectedOptions].map((o) => o.value);
  void save(u, { roles: chosen }, t('users.rolesChanged', { name: u.displayName }));
}

function toggleActive(u: UserDto, event: Event): void {
  const input = event.target as HTMLInputElement;
  const next = input.checked;
  input.checked = u.isActive;
  confirm.require({
    header: next ? t('users.activate') : t('users.deactivate'),
    message: t(next ? 'users.activateConfirm' : 'users.deactivateConfirm', { name: u.displayName }),
    acceptLabel: t('common.confirm'),
    rejectLabel: t('common.cancel'),
    accept: () => void save(u, { isActive: next }, t(next ? 'users.activated' : 'users.deactivated', { name: u.displayName })),
  });
}

async function unlock(u: UserDto): Promise<void> {
  try {
    await api.unlockUser(u.id);
    notify.ok(t('users.unlocked', { name: u.displayName }));
    await list.load();
  } catch (e) {
    notify.error(e);
  }
}
</script>

<template>
  <PageHeader :title="t('users.title')" :context="t('users.subtitle')" :reqs="['2.3', 'FR-OPS-005', 'NFR-SEC-001']">
    <template #actions>
      <button type="button" class="btn pri" data-testid="user-new" @click="dialogs.open('user-form', 'new', t('users.add'))">{{ t('users.add') }}</button>
    </template>
  </PageHeader>

  <div class="filters">
    <input v-model="list.filters.q" type="search" :placeholder="t('users.searchPlaceholder')" :aria-label="t('users.searchPlaceholder')" />
  </div>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="users-table">
      <thead>
        <tr>
          <th>{{ t('users.user') }}</th>
          <th>{{ t('users.roles') }}</th>
          <th>{{ t('users.active') }}</th>
          <th>{{ t('users.authSource') }}</th>
          <th>{{ t('users.lastLogin') }}</th>
          <th>{{ t('users.lock') }}</th>
          <th>{{ t('common.actions') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="u in list.rows.value" :key="u.id">
          <td>
            <b>{{ u.displayName }}</b><br />
            <span class="mono sm mut"><bdi>{{ u.username }}</bdi></span>
            <span v-if="u.username === session.user?.username" class="chip ok" style="margin-inline-start: 6px">{{ t('users.signedIn') }}</span>
          </td>
          <td>
            <select
              v-if="roles.data.value"
              multiple
              size="3"
              :aria-label="t('users.rolesFor', { name: u.displayName })"
              @change="changeRoles(u, $event)"
            >
              <option v-for="r in roles.data.value" :key="r.code" :value="r.code" :selected="u.roles.includes(r.code)">{{ r.code }} — {{ r.name }}</option>
            </select>
            <span v-else class="mono">{{ u.roles.join(', ') }}</span>
          </td>
          <td>
            <input
              type="checkbox"
              :checked="u.isActive"
              :disabled="u.username === session.user?.username"
              :aria-label="t('users.activeFor', { name: u.displayName })"
              @change="toggleActive(u, $event)"
            />
          </td>
          <td>{{ u.authSource === 'SSO' ? t('users.sso') : t('users.local') }}</td>
          <td class="sm nw">{{ u.lastLoginUtc ? formatInstant(u.lastLoginUtc, locale, session.timeZone) : t('common.none') }}</td>
          <td class="sm">
            <span v-if="isLocked(u)" class="chip bad">{{ t('users.locked') }}</span>
            <span v-else-if="u.failedLoginCount" class="mut">{{ t('users.failedLogins', { n: u.failedLoginCount }) }}</span>
          </td>
          <td class="nw">
            <button type="button" class="btn sm" @click="dialogs.open('user-form', String(u.id), t('users.edit', { name: u.displayName }))">{{ t('common.edit') }}</button>
            <button v-if="isLocked(u) || u.failedLoginCount" type="button" class="btn sm" :data-testid="`unlock-${u.username}`" style="margin-inline-start: 6px" @click="unlock(u)">{{ t('users.unlock') }}</button>
          </td>
        </tr>
        <tr v-if="!list.loading.value && !list.rows.value.length"><td colspan="7" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>

  <template v-if="canRoles">
    <h3 style="font-size: 20px; margin: 18px 0 8px">{{ t('roles.matrix') }}</h3>
    <PermissionMatrix />
    <p class="sm"><RouterLink to="/admin/roles">{{ t('roles.manage') }}</RouterLink></p>
  </template>
  <p v-else class="sm mut" style="margin-top: 14px">{{ t('users.matrixHidden') }}</p>
  <p class="sm mut">{{ t('users.authNote') }}</p>
</template>
