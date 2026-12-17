<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useConfirm } from 'primevue/useconfirm';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { can } from '@/shared/auth/capabilities';
import FormField from '@/shared/components/FormField.vue';
import { useForm } from '@/shared/composables/useForm';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { useNotify } from '@/shared/ui/notify';
import { fromLocalInput, toLocalInput } from '../lookups';

/**
 * Record install / remove / exchange (prototype index.html 668-676, checks 932-942): date not after the business date,
 * reads and reason; the backend checks in-stock, same service, no overlap and removal after install. After the event the
 * meter's messages in error are offered for reprocessing (prototype "__ok: reprocess N IMD").
 * Key = 'mode|meterNo|spNo' (parts may be empty) or 'new'.
 */
const props = defineProps<{ entryKey: string }>();
type Mode = 'install' | 'remove' | 'exchange';
const { t } = useI18n();
const dialogs = useDialogs();
const session = useSessionStore();
const notify = useNotify();
const confirm = useConfirm();
const api = getApi();
const [m, meter, sp] = props.entryKey === 'new' ? ['install', '', ''] : props.entryKey.split('|');
const mode = ref<Mode>((m as Mode) || 'install');
const nowLocal = toLocalInput(new Date().toISOString(), session.timeZone);
const form = useForm({ date: nowLocal, meterNo: meter ?? '', spNo: sp ?? '', newMeterNo: '', read1: '', read2: '', reason: '' });
const v = form.values;
const openInstallId = ref<number | null>(null);

onMounted(async () => {
  if (mode.value !== 'install' && v.meterNo) await findOpen();
});

async function findOpen(): Promise<void> {
  const list = await api.listInstallations({ meterNo: v.meterNo.trim() });
  const open = list.find((i) => !i.effectiveToUtc && i.meterNo === v.meterNo.trim());
  openInstallId.value = open?.id ?? null;
  if (open) v.spNo = open.spNo;
}

const num = (s: string) => (s.trim() === '' ? null : Number(s));

function check(x: typeof v): Record<string, string> {
  const e: Record<string, string> = {};
  if (!x.date) e.date = t('common.required');
  else if (x.date > toLocalInput(new Date().toISOString(), session.timeZone)) e.date = t('instForm.dateFuture');
  if (!x.meterNo.trim()) e.meterNo = t('common.required');
  if (mode.value === 'install' && !x.spNo.trim()) e.spNo = t('common.required');
  if (mode.value === 'exchange' && !x.newMeterNo.trim()) e.newMeterNo = t('common.required');
  if (mode.value !== 'install' && !x.reason.trim()) e.reason = t('common.required');
  for (const k of ['read1', 'read2'] as const) if (x[k].trim() !== '' && Number.isNaN(Number(x[k]))) e[k] = t('common.required');
  return e;
}

async function run(x: typeof v): Promise<string> {
  const at = fromLocalInput(x.date, session.timeZone);
  if (mode.value === 'install') {
    await api.install({ meterNo: x.meterNo.trim(), spNo: x.spNo.trim(), effectiveFromUtc: at, startRead: num(x.read1), reason: x.reason.trim() || null });
    return x.meterNo.trim();
  }
  if (mode.value === 'remove') {
    if (openInstallId.value === null) await findOpen();
    if (openInstallId.value === null) throw new Error(t('instForm.notInstalled'));
    await api.remove(openInstallId.value, at, num(x.read1), x.reason.trim());
    return x.meterNo.trim();
  }
  await api.exchange({ oldMeterNo: x.meterNo.trim(), newMeterNo: x.newMeterNo.trim(), effectiveAtUtc: at, oldEndRead: num(x.read1), newStartRead: num(x.read2), reason: x.reason.trim() });
  return x.newMeterNo.trim();
}

async function offerReprocess(meterNo: string): Promise<void> {
  if (!can(session.permissions, 'ing.view')) return;
  const keys = await api.imdInError(meterNo).catch(() => []);
  if (keys.length === 0) return;
  if (!can(session.permissions, 'ing.reprocess')) {
    notify.info(t('instForm.reprocessNoPerm', { n: keys.length, meter: meterNo }));
    return;
  }
  confirm.require({
    message: t('instForm.reprocessPrompt', { n: keys.length, meter: meterNo }),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: async () => {
      try {
        const n = await api.reprocess(keys, `Installation recorded for ${meterNo}`);
        notify.ok(t('instForm.reprocessed', { n }));
      } catch (e) {
        notify.error(e);
      }
    },
  });
}

async function save(): Promise<void> {
  const meterNo = await form.submit(check, run, t('instForm.saved'));
  if (meterNo === null) return;
  dialogs.back();
  await offerReprocess(meterNo);
}

const read1Label = computed(() => (mode.value === 'install' ? t('instForm.startRead') : mode.value === 'remove' ? t('instForm.endRead') : t('instForm.oldEndRead')));
</script>

<template>
  <form class="fgrid" data-testid="install-form" @submit.prevent="save">
    <p v-if="form.formError.value" class="full bad-t" role="alert">{{ form.formError.value }}</p>
    <FormField :label="t('instForm.mode')">
      <select v-model="mode" name="mode" @change="mode !== 'install' && v.meterNo && findOpen()">
        <option value="install">{{ t('meter360.install') }}</option>
        <option value="remove">{{ t('meter360.remove') }}</option>
        <option value="exchange">{{ t('meter360.exchange') }}</option>
      </select>
    </FormField>
    <FormField :label="t('instForm.date')" :error="form.errors.date || form.errors.effectiveFromUtc || form.errors.effectiveToUtc || form.errors.effectiveAtUtc" required>
      <input v-model="v.date" type="datetime-local" name="date" :max="nowLocal" />
    </FormField>
    <FormField :label="mode === 'exchange' ? t('instForm.oldMeter') : t('field.meterNo')" :error="form.errors.meterNo || form.errors.oldMeterNo" required>
      <input v-model="v.meterNo" name="meterNo" autocomplete="off" @change="mode !== 'install' && findOpen()" />
    </FormField>
    <FormField :label="t('field.spNo')" :error="form.errors.spNo" :required="mode === 'install'">
      <input v-model="v.spNo" name="spNo" autocomplete="off" :disabled="mode !== 'install'" />
    </FormField>
    <FormField v-if="mode === 'exchange'" :label="t('instForm.newMeter')" :error="form.errors.newMeterNo" required>
      <input v-model="v.newMeterNo" name="newMeterNo" autocomplete="off" />
    </FormField>
    <FormField :label="`${read1Label} (${t('common.optional')})`" :error="form.errors.read1"><input v-model="v.read1" inputmode="decimal" name="read1" /></FormField>
    <FormField v-if="mode === 'exchange'" :label="`${t('instForm.newStartRead')} (${t('common.optional')})`" :error="form.errors.read2"><input v-model="v.read2" inputmode="decimal" name="read2" /></FormField>
    <FormField :label="mode === 'install' ? `${t('instForm.reason')} (${t('common.optional')})` : t('instForm.reason')" :error="form.errors.reason" :required="mode !== 'install'" :full="true">
      <input v-model="v.reason" name="reason" />
    </FormField>
    <div class="full row" style="gap: 8px">
      <button type="submit" class="btn pri" :disabled="form.saving.value" data-testid="install-save">{{ t('common.save') }}</button>
      <button type="button" class="btn" @click="dialogs.back()">{{ t('common.cancel') }}</button>
    </div>
  </form>
</template>
