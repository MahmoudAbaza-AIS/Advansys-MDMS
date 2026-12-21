<script setup lang="ts">
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { ManualMessage } from '@/shared/api/types';
import AsyncState from '@/shared/components/AsyncState.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { can } from '@/shared/auth/capabilities';
import { formatDate, formatInstant } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { setComposeDraft } from './composeDraft';

/** Prototype interface message dialog (index.html 833-838). Key = message reference (batch_ref); IMD rows by correlation. */
const props = defineProps<{ entryKey: string }>();
const { t, locale } = useI18n();
const router = useRouter();
const session = useSessionStore();
const dialogs = useDialogs();
const api = getApi();

const res = useAsync(async (signal) => {
  const msgs = await api.listInterfaceMessages({ q: props.entryKey, size: 5 }, signal);
  let msg = msgs.items.find((m) => m.messageRef === props.entryKey) ?? null;
  if (!msg) {
    const byCorr = await api.listInterfaceMessages({ corrId: props.entryKey, size: 5 }, signal);
    msg = byCorr.items.find((m) => m.corrId === props.entryKey) ?? msgs.items[0] ?? byCorr.items[0] ?? null;
  }
  const imd = msg?.corrId ? await api.listImd({ corrId: msg.corrId, size: 20 }, signal) : null;
  return { msg, imd: imd?.items ?? [] };
});
const d = computed(() => res.data.value);

/** "Correct and resend": rebuild the message from the landed raw values and open Compose with it. */
async function correctAndResend(): Promise<void> {
  const rows = d.value?.imd ?? [];
  if (!rows.length) return;
  const details = await Promise.all(rows.map((r) => api.getImd(r.id, r.readDate)));
  const first = rows[0]!;
  const message: ManualMessage = {
    msgId: `${first.batchRef}-R`,
    meterId: first.meterNo,
    date: first.readDate,
    channels: details.map((x) => (x.raw.length ? { code: x.imd.channelCode, uom: x.imd.uomCode, values: x.raw.map((r) => r.value) } : { code: x.imd.channelCode, uom: x.imd.uomCode, reading: x.rawRegister })),
  };
  setComposeDraft(message);
  dialogs.closeAll();
  await router.push({ path: '/ingestion', query: { tab: 'compose' } });
}
</script>

<template>
  <AsyncState v-if="res.loading.value && !d" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-if="d?.msg" class="grid" data-testid="message-dialog">
    <dl class="facts">
      <div><dt>{{ t('ing.columns.message') }}</dt><dd class="mono"><bdi>{{ d.msg.messageRef }}</bdi></dd></div>
      <div><dt>{{ t('ing.columns.interface') }}</dt><dd>{{ d.msg.interfaceCode }}</dd></div>
      <div><dt>{{ t('ing.columns.outcome') }}</dt><dd><span class="chip" :class="statusTone(d.msg.outcome)">{{ t(`statusLabel.${d.msg.outcome}`, d.msg.outcome) }}</span></dd></div>
      <div><dt>{{ t('ing.columns.corr') }}</dt><dd class="mono sm"><bdi>{{ d.msg.corrId ?? '' }}</bdi></dd></div>
      <div><dt>{{ t('ing.columns.time') }}</dt><dd>{{ formatInstant(d.msg.createdAtUtc, locale, session.timeZone) }}</dd></div>
      <div><dt>{{ t('ing.columns.entity') }}</dt><dd>{{ d.msg.entityType }} {{ d.msg.entityRef }}</dd></div>
    </dl>
    <p v-if="d.msg.errorText" class="sm">{{ d.msg.errorText }}</p>
    <h3>{{ t('ing.msgDialog.imds') }}</h3>
    <p v-if="!d.imd.length" class="sm mut">{{ t('ing.msgDialog.noImd') }}</p>
    <table v-else class="sm">
      <tbody>
        <tr v-for="r in d.imd" :key="r.id" class="click" tabindex="0" @click="dialogs.open('imd', `${r.id}|${r.readDate}`, `IMD ${r.id}`)">
          <td class="mono">{{ r.id }}</td><td>{{ r.channelCode }}</td><td>{{ formatDate(r.readDate, locale) }}</td>
          <td><span class="chip" :class="statusTone(r.status)">{{ t(`statusLabel.${r.status}`, r.status) }}</span></td><td>{{ r.errorText ?? '' }}</td>
        </tr>
      </tbody>
    </table>
    <div v-if="d.imd.length" class="row"><button type="button" class="btn" data-testid="correct-resend" @click="correctAndResend">{{ t('ing.msgDialog.correct') }}</button></div>
    <p v-if="d.msg.interfaceCode === 'IF-04' && d.msg.entityRef && can(session.permissions, 'usage.view')">
      {{ t('usage.columns.txn') }}
      <button type="button" class="linkbtn" @click="dialogs.open('usage', d.msg.entityRef, d.msg.entityRef)">{{ d.msg.entityRef }}</button>
    </p>
  </div>
</template>
