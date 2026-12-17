<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { getApi } from '@/shared/api/createApi';
import FormField from '@/shared/components/FormField.vue';
import { useForm } from '@/shared/composables/useForm';
import { useDialogs } from '@/shared/dialogs/dialogs';

/** New / edit account. Key = 'new' or account id. Customer details need pii.view to be shown and edited. */
const props = defineProps<{ entryKey: string }>();
const { t } = useI18n();
const dialogs = useDialogs();
const isNew = props.entryKey === 'new';
const rowVersion = ref<number | null>(null);
const masked = ref(false);
const form = useForm({ accountNo: '', customerName: '', phone: '', email: '', customerClass: 'R', status: 'ACTIVE' });
const v = form.values;

onMounted(async () => {
  if (isNew) return;
  const a = await getApi().getAccount(Number(props.entryKey));
  rowVersion.value = a.rowVersion;
  masked.value = a.masked;
  Object.assign(v, { accountNo: a.accountNo, customerName: a.customerName ?? '', phone: a.phone ?? '', email: a.email ?? '', customerClass: a.customerClass, status: a.status });
});

function check(x: typeof v): Record<string, string> {
  const e: Record<string, string> = {};
  if (!x.accountNo.trim()) e.accountNo = t('common.required');
  if (!x.customerName.trim()) e.customerName = t('common.required');
  if (x.email && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(x.email)) e.email = t('common.required');
  return e;
}

async function save(): Promise<void> {
  const r = await form.submit(
    check,
    (x) => getApi().saveAccount(isNew ? null : Number(props.entryKey), { accountNo: x.accountNo.trim(), customerName: x.customerName.trim(), phone: x.phone || null, email: x.email || null, customerClass: x.customerClass, status: x.status }, rowVersion.value),
    t('acc.saved'),
  );
  if (r !== null) dialogs.back();
}
</script>

<template>
  <p v-if="masked" class="sm mut">{{ t('acc.masked') }}</p>
  <form v-else class="fgrid" data-testid="account-form" @submit.prevent="save">
    <p v-if="form.formError.value" class="full bad-t" role="alert">{{ form.formError.value }}</p>
    <FormField :label="t('field.accountNo')" :error="form.errors.accountNo" required><input v-model="v.accountNo" name="accountNo" :disabled="!isNew" /></FormField>
    <FormField :label="t('field.customerName')" :error="form.errors.customerName" required><input v-model="v.customerName" name="customerName" /></FormField>
    <FormField :label="`${t('field.phone')} (${t('common.optional')})`" :error="form.errors.phone"><input v-model="v.phone" name="phone" type="tel" /></FormField>
    <FormField :label="`${t('field.email')} (${t('common.optional')})`" :error="form.errors.email"><input v-model="v.email" name="email" type="email" /></FormField>
    <FormField :label="t('field.customerClass')">
      <select v-model="v.customerClass" name="customerClass">
        <option v-for="p in ['R', 'C', 'I', 'G']" :key="p" :value="p">{{ t(`premise.${p}`) }}</option>
      </select>
    </FormField>
    <FormField :label="t('field.status')">
      <select v-model="v.status" name="status">
        <option v-for="s in ['ACTIVE', 'INACTIVE', 'CLOSED']" :key="s" :value="s">{{ t(`statusLabel.${s}`) }}</option>
      </select>
    </FormField>
    <div class="full row" style="gap: 8px">
      <button type="submit" class="btn pri" :disabled="form.saving.value">{{ t('common.save') }}</button>
      <button type="button" class="btn" @click="dialogs.back()">{{ t('common.cancel') }}</button>
    </div>
  </form>
</template>
