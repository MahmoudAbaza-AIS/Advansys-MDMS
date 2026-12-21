<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { getApi } from '@/shared/api/createApi';
import type { RoleDto, UserDto } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import { useSessionStore } from '@/features/auth/stores/session';
import FormField from '@/shared/components/FormField.vue';
import { useForm } from '@/shared/composables/useForm';
import { useDialogs } from '@/shared/dialogs/dialogs';
/** Add / edit user (POST or PUT /admin/users). Key = 'new' or the user id. */
const props = defineProps<{ entryKey: string }>();
const { t } = useI18n();
const dialogs = useDialogs();
const session = useSessionStore();
const api = getApi();
const isNew = props.entryKey === 'new';
const current = ref<UserDto | null>(null);
const roles = ref<RoleDto[]>([]);
const form = useForm({ username: '', displayName: '', email: '', authSource: 'LOCAL' as 'LOCAL' | 'SSO', isActive: true, roles: [] as string[], password: '' });
const v = form.values;
const isSelf = computed(() => current.value?.username === session.user?.username);

onMounted(async () => {
  if (can(session.permissions, 'admin.roles')) roles.value = await api.listRoles().catch(() => []);
  if (isNew) return;
  const page = await api.listUsers({ size: 500 });
  const u = page.items.find((x) => String(x.id) === props.entryKey);
  if (!u) return;
  current.value = u;
  Object.assign(v, { username: u.username, displayName: u.displayName, email: u.email ?? '', authSource: u.authSource === 'SSO' ? 'SSO' : 'LOCAL', isActive: u.isActive, roles: [...u.roles], password: '' });
});

function check(x: typeof v): Record<string, string> {
  const e: Record<string, string> = {};
  if (!x.username.trim()) e.username = t('common.required');
  if (!x.displayName.trim()) e.displayName = t('common.required');
  if (isNew && x.authSource === 'LOCAL' && !x.password) e.password = t('common.required');
  if (x.password && (x.password.length < 10 || !/[A-Z]/.test(x.password) || !/[a-z]/.test(x.password) || !/\d/.test(x.password))) e.password = t('users.passwordPolicy');
  if (x.email && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(x.email)) e.email = t('users.emailInvalid');
  return e;
}

async function save(): Promise<void> {
  const r = await form.submit(
    check,
    (x) =>
      api.saveUser(
        isNew ? null : Number(props.entryKey),
        {
          username: x.username.trim(),
          displayName: x.displayName.trim(),
          email: x.email.trim() || null,
          authSource: x.authSource,
          isActive: x.isActive,
          roles: [...x.roles],
          password: x.password || null,
        },
        current.value?.rowVersion ?? null,
      ),
    t('users.saved'),
  );
  if (r !== null) dialogs.back();
}
</script>

<template>
  <form class="fgrid" data-testid="user-form" @submit.prevent="save">
    <p v-if="form.formError.value" class="full bad-t" role="alert">{{ form.formError.value }}</p>
    <FormField :label="t('users.username')" :error="form.errors.username" required>
      <input v-model="v.username" name="username" :disabled="!isNew" autocomplete="off" />
    </FormField>
    <FormField :label="t('users.displayName')" :error="form.errors.displayName" required>
      <input v-model="v.displayName" name="displayName" autocomplete="off" />
    </FormField>
    <FormField :label="`${t('users.email')} (${t('common.optional')})`" :error="form.errors.email">
      <input v-model="v.email" name="email" type="email" autocomplete="off" />
    </FormField>
    <FormField :label="t('users.authSource')" :error="form.errors.authSource">
      <select v-model="v.authSource" name="authSource">
        <option value="LOCAL">{{ t('users.local') }}</option>
        <option value="SSO">{{ t('users.sso') }}</option>
      </select>
    </FormField>
    <FormField
      :label="isNew ? t('users.password') : t('users.newPassword')"
      :error="form.errors.password"
      :hint="v.authSource === 'SSO' ? t('users.ssoPassword') : t('users.passwordPolicy')"
      :required="isNew && v.authSource === 'LOCAL'"
    >
      <input v-model="v.password" name="password" type="password" autocomplete="new-password" />
    </FormField>
    <FormField :label="t('users.active')" :hint="isSelf ? t('users.selfDeactivate') : undefined">
      <input v-model="v.isActive" name="isActive" type="checkbox" :disabled="isSelf" />
    </FormField>
    <fieldset class="full" style="border: 1px solid var(--line); border-radius: 6px">
      <legend>{{ t('users.roles') }}</legend>
      <div class="check-list">
        <label v-for="r in roles" :key="r.code">
          <input v-model="v.roles" type="checkbox" :value="r.code" />
          <span class="mono">{{ r.code }}</span> — {{ r.name }}
        </label>
        <span v-if="!roles.length" class="sm mut">{{ v.roles.join(', ') || t('users.rolesUnavailable') }}</span>
      </div>
      <small v-if="form.errors.roles" class="bad-t" role="alert">{{ form.errors.roles }}</small>
    </fieldset>
    <div class="full row" style="gap: 8px">
      <button type="submit" class="btn pri" :disabled="form.saving.value" data-testid="user-save">{{ t('common.save') }}</button>
      <button type="button" class="btn" @click="dialogs.back()">{{ t('common.cancel') }}</button>
    </div>
  </form>
</template>
