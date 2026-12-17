<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { getApi } from '@/shared/api/createApi';
import FormField from '@/shared/components/FormField.vue';
import { useForm } from '@/shared/composables/useForm';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { findDevice, useLookups } from '../lookups';

/** New / edit meter (prototype form index.html 650-659, checks 917-924). Key = 'new' or meter number. */
const props = defineProps<{ entryKey: string }>();
const { t } = useI18n();
const dialogs = useDialogs();
const lookups = useLookups();
const isNew = props.entryKey === 'new';
const id = ref<number | null>(null);
const rowVersion = ref<number | null>(null);
const status = ref('IN_STOCK');
const form = useForm({ meterNo: '', serialNo: '', configCode: '', manufacturer: '', model: '', firmware: '' });
const v = form.values;

onMounted(async () => {
  await lookups.ensure();
  if (isNew) return;
  const dev = await findDevice(props.entryKey);
  if (!dev) return;
  id.value = dev.id;
  rowVersion.value = dev.rowVersion;
  status.value = dev.status;
  Object.assign(v, { meterNo: dev.meterNo, serialNo: dev.serialNo, configCode: dev.configCode, manufacturer: dev.manufacturer, model: dev.model, firmware: dev.firmware ?? '' });
});

const configs = computed(() => lookups.configs.filter((c) => c.isActive));

function check(x: typeof v): Record<string, string> {
  const e: Record<string, string> = {};
  for (const k of ['meterNo', 'serialNo', 'configCode', 'manufacturer', 'model'] as const) if (!x[k].trim()) e[k] = t('common.required');
  return e;
}

async function save(): Promise<void> {
  const r = await form.submit(
    check,
    (x) => getApi().saveDevice(id.value, { meterNo: x.meterNo.trim(), serialNo: x.serialNo.trim(), configCode: x.configCode, manufacturer: x.manufacturer.trim(), model: x.model.trim(), firmware: x.firmware || null, status: isNew ? status.value : undefined }, rowVersion.value),
    t('meters.saved'),
  );
  if (r === null) return;
  dialogs.back();
  if (isNew) dialogs.open('meter', v.meterNo.trim(), v.meterNo.trim());
}
</script>

<template>
  <form class="fgrid" data-testid="meter-form" @submit.prevent="save">
    <p v-if="form.formError.value" class="full bad-t" role="alert">{{ form.formError.value }}</p>
    <FormField :label="t('field.meterNo')" :error="form.errors.meterNo" required>
      <input v-model="v.meterNo" name="meterNo" :disabled="!isNew" autocomplete="off" />
    </FormField>
    <FormField :label="t('field.serialNo')" :error="form.errors.serialNo" required>
      <input v-model="v.serialNo" name="serialNo" autocomplete="off" />
    </FormField>
    <FormField :label="t('field.configCode')" :error="form.errors.configCode" :hint="isNew ? undefined : t('meters.configLocked')" required>
      <select v-model="v.configCode" name="configCode" :disabled="!isNew">
        <option value="" disabled />
        <option v-for="c in configs" :key="c.code" :value="c.code">{{ c.code }} — {{ c.name }} ({{ t(`service.${c.serviceType}`) }})</option>
      </select>
    </FormField>
    <FormField :label="t('field.manufacturer')" :error="form.errors.manufacturer" required>
      <input v-model="v.manufacturer" name="manufacturer" />
    </FormField>
    <FormField :label="t('field.model')" :error="form.errors.model" required>
      <input v-model="v.model" name="model" />
    </FormField>
    <FormField :label="`${t('field.firmware')} (${t('common.optional')})`" :error="form.errors.firmware">
      <input v-model="v.firmware" name="firmware" />
    </FormField>
    <FormField :label="t('field.status')" :error="form.errors.status" :hint="t('meters.newStatusHint')">
      <select v-if="isNew" v-model="status" name="status">
        <option v-for="s in ['IN_STOCK', 'FAULTY', 'RETIRED']" :key="s" :value="s">{{ t(`statusLabel.${s}`) }}</option>
      </select>
      <input v-else :value="t(`statusLabel.${status}`)" disabled />
    </FormField>
    <div class="full row" style="gap: 8px">
      <button type="submit" class="btn pri" :disabled="form.saving.value">{{ t('common.save') }}</button>
      <button type="button" class="btn" @click="dialogs.back()">{{ t('common.cancel') }}</button>
    </div>
  </form>
</template>
