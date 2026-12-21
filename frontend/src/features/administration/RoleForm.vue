<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { getApi } from '@/shared/api/createApi';
import type { PermissionDto, RoleDto } from '@/shared/api/types';
import FormField from '@/shared/components/FormField.vue';
import { useForm } from '@/shared/composables/useForm';
import { useDialogs } from '@/shared/dialogs/dialogs';

/** Create / edit a role and its grants (POST /admin/roles, PUT /admin/roles/{id}). Key = 'new' or role id. */
const props = defineProps<{ entryKey: string }>();
const { t } = useI18n();
const dialogs = useDialogs();
const api = getApi();
const isNew = props.entryKey === 'new';
const role = ref<RoleDto | null>(null);
const permissions = ref<PermissionDto[]>([]);
const form = useForm({ code: '', name: '', description: '', permissions: [] as string[] });
const v = form.values;

onMounted(async () => {
  const [perms, roles] = await Promise.all([api.listPermissions(), api.listRoles()]);
  permissions.value = perms;
  if (isNew) return;
  const r = roles.find((x) => String(x.id) === props.entryKey) ?? null;
  role.value = r;
  if (r) Object.assign(v, { code: r.code, name: r.name, description: r.description ?? '', permissions: r.permissions.map((p) => p.code) });
});

const categories = computed(() => {
  const groups = new Map<string, PermissionDto[]>();
  for (const p of permissions.value) groups.set(p.category, [...(groups.get(p.category) ?? []), p]);
  return [...groups.entries()];
});

const originOf = (code: string) => role.value?.permissions.find((p) => p.code === code)?.origin ?? null;

function check(x: typeof v): Record<string, string> {
  const e: Record<string, string> = {};
  if (!x.code.trim()) e.code = t('common.required');
  else if (x.code.trim().length > 20) e.code = t('roles.codeLength');
  if (!x.name.trim()) e.name = t('common.required');
  return e;
}

async function save(): Promise<void> {
  const r = await form.submit(
    check,
    (x) => api.saveRole(isNew ? null : Number(props.entryKey), { code: x.code.trim(), name: x.name.trim(), description: x.description.trim() || null, permissions: [...x.permissions] }),
    t('roles.saved'),
  );
  if (r !== null) dialogs.back();
}
</script>

<template>
  <form class="fgrid" data-testid="role-form" @submit.prevent="save">
    <p v-if="form.formError.value" class="full bad-t" role="alert">{{ form.formError.value }}</p>
    <p class="full note"><span class="tbd">{{ t('roles.proposedBadge') }}</span> {{ t('roles.editNote') }}</p>
    <FormField :label="t('roles.code')" :error="form.errors.code" required>
      <input v-model="v.code" name="code" :disabled="!isNew" maxlength="20" autocomplete="off" />
    </FormField>
    <FormField :label="t('roles.name')" :error="form.errors.name" required>
      <input v-model="v.name" name="name" autocomplete="off" />
    </FormField>
    <FormField class="full" :label="`${t('roles.description')} (${t('common.optional')})`" full>
      <input v-model="v.description" name="description" />
    </FormField>
    <fieldset v-for="[category, perms] in categories" :key="category" class="full" style="border: 1px solid var(--line); border-radius: 6px">
      <legend>{{ category }}</legend>
      <div class="check-list">
        <label v-for="p in perms" :key="p.code" :title="p.description">
          <input v-model="v.permissions" type="checkbox" :value="p.code" />
          <span class="mono">{{ p.code }}</span>
          <span v-if="originOf(p.code)" class="chip sm" :class="originOf(p.code) === 'PROPOSED' ? 'warn' : ''">{{ originOf(p.code) }}</span>
        </label>
      </div>
    </fieldset>
    <div class="full row" style="gap: 8px">
      <button type="submit" class="btn pri" :disabled="form.saving.value" data-testid="role-save">{{ t('common.save') }}</button>
      <button type="button" class="btn" @click="dialogs.back()">{{ t('common.cancel') }}</button>
    </div>
  </form>
</template>
