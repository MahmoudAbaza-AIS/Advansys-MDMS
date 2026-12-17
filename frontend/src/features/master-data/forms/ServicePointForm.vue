<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { ServiceType } from '@/shared/api/types';
import FormField from '@/shared/components/FormField.vue';
import { useForm } from '@/shared/composables/useForm';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { findServicePoint, useLookups } from '../lookups';

/** New / edit service point (prototype index.html 660-667, checks 925-931). Key = 'new' or service point number. */
const props = defineProps<{ entryKey: string }>();
const { t } = useI18n();
const dialogs = useDialogs();
const lookups = useLookups();
const session = useSessionStore();
const isNew = props.entryKey === 'new';
const id = ref<number | null>(null);
const rowVersion = ref<number | null>(null);
const masked = ref(false);
const installed = ref(false);
const form = useForm({ spNo: '', serviceType: 'E' as ServiceType, districtCode: '', addressLine: '', tariffCode: '', accountNo: '', premiseClass: 'R', status: 'PENDING_INSTALL' });
const v = form.values;
const pii = computed(() => session.user?.piiVisible ?? false);

onMounted(async () => {
  await lookups.ensure();
  if (isNew) return;
  const sp = await findServicePoint(props.entryKey);
  if (!sp) return;
  id.value = sp.id;
  rowVersion.value = sp.rowVersion;
  masked.value = sp.masked;
  installed.value = !!sp.meterNo;
  Object.assign(v, { spNo: sp.spNo, serviceType: sp.serviceType, districtCode: sp.districtCode, addressLine: sp.addressLine ?? '', tariffCode: sp.tariffCode, accountNo: sp.accountNo ?? '', premiseClass: sp.premiseClass, status: sp.status });
});

// Tariff codes carry the service type as prefix in the demo data (E-RES, W-COM); the backend checks the real service type.
const tariffs = computed(() => (lookups.lookups?.tariffs ?? []).filter((x) => x.code.startsWith(`${v.serviceType}-`) || !/^[EW]-/.test(x.code)));

function check(x: typeof v): Record<string, string> {
  const e: Record<string, string> = {};
  if (!x.spNo.trim()) e.spNo = t('common.required');
  if (!x.districtCode) e.districtCode = t('common.required');
  if (!x.tariffCode) e.tariffCode = t('common.required');
  if (!masked.value && !x.addressLine.trim()) e.addressLine = t('common.required');
  if (installed.value && x.status !== 'ACTIVE') e.status = t('sp.installedActive');
  return e;
}

async function save(): Promise<void> {
  const r = await form.submit(
    check,
    (x) =>
      getApi().saveServicePoint(
        id.value,
        { spNo: x.spNo.trim(), serviceType: x.serviceType, districtCode: x.districtCode, addressLine: x.addressLine.trim(), tariffCode: x.tariffCode, accountNo: x.accountNo.trim() || null, premiseClass: x.premiseClass, status: x.status },
        rowVersion.value,
      ),
    t('sp.saved'),
  );
  if (r === null) return;
  dialogs.back();
  if (isNew) dialogs.open('service-point', v.spNo.trim(), v.spNo.trim());
}
</script>

<template>
  <form class="fgrid" data-testid="sp-form" @submit.prevent="save">
    <p v-if="form.formError.value" class="full bad-t" role="alert">{{ form.formError.value }}</p>
    <p v-if="masked" class="full sm mut">{{ t('sp.masked') }}</p>
    <FormField :label="t('field.spNo')" :error="form.errors.spNo" required><input v-model="v.spNo" name="spNo" :disabled="!isNew" /></FormField>
    <FormField :label="t('field.serviceType')" :error="form.errors.serviceType" required>
      <select v-model="v.serviceType" name="serviceType" :disabled="!isNew">
        <option value="E">{{ t('service.E') }}</option>
        <option value="W">{{ t('service.W') }}</option>
      </select>
    </FormField>
    <FormField :label="t('field.districtCode')" :error="form.errors.districtCode" required>
      <select v-model="v.districtCode" name="districtCode">
        <option value="" disabled />
        <option v-for="x in lookups.lookups?.districts ?? []" :key="x.code" :value="x.code">{{ x.name }}</option>
      </select>
    </FormField>
    <FormField :label="t('field.tariffCode')" :error="form.errors.tariffCode" required>
      <select v-model="v.tariffCode" name="tariffCode">
        <option value="" disabled />
        <option v-for="x in tariffs" :key="x.code" :value="x.code">{{ x.code }} — {{ x.name }}</option>
      </select>
    </FormField>
    <FormField :label="t('field.addressLine')" :error="form.errors.addressLine" :full="true" :required="!masked">
      <input v-model="v.addressLine" name="addressLine" :disabled="masked || !pii" />
    </FormField>
    <FormField :label="`${t('field.accountNo')} (${t('common.optional')})`" :error="form.errors.accountNo"><input v-model="v.accountNo" name="accountNo" /></FormField>
    <FormField :label="t('field.premiseClass')" :error="form.errors.premiseClass">
      <select v-model="v.premiseClass" name="premiseClass">
        <option v-for="p in ['R', 'C', 'I', 'G']" :key="p" :value="p">{{ t(`premise.${p}`) }}</option>
      </select>
    </FormField>
    <FormField :label="t('field.status')" :error="form.errors.status" :hint="installed ? t('sp.installedActive') : undefined">
      <select v-model="v.status" name="status">
        <option v-for="s in ['PENDING_INSTALL', 'ACTIVE', 'INACTIVE']" :key="s" :value="s">{{ t(`statusLabel.${s}`) }}</option>
      </select>
    </FormField>
    <div class="full row" style="gap: 8px">
      <button type="submit" class="btn pri" :disabled="form.saving.value">{{ t('common.save') }}</button>
      <button type="button" class="btn" @click="dialogs.back()">{{ t('common.cancel') }}</button>
    </div>
  </form>
</template>
