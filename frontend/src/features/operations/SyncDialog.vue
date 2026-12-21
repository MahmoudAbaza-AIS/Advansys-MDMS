<script setup lang="ts">
import { ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import type { SyncInput, SyncResult } from '@/shared/api/types';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** IF-03 master-data sync (POST /sync/master-data) with an editable sample payload that is clearly labelled demo. */
defineProps<{ entryKey: string }>();
const { t } = useI18n();
const notify = useNotify();

const DEMO_SYNC_PAYLOAD: SyncInput = {
  messageRef: 'SYNC-DEMO-001',
  accounts: [{ accountNo: 'A-DEMO-9001', customerName: 'Demo Customer', customerClass: 'R', status: 'ACTIVE' }],
  servicePoints: [
    { spNo: 'SP-DEMO-9001', serviceType: 'E', districtCode: 'D01', addressLine: '1 Demo Street', tariffCode: 'E-RES', accountNo: 'A-DEMO-9001', premiseClass: 'R' },
    // Intentionally incomplete so the per-record rejection path is visible, as in the prototype.
    { spNo: 'SP-DEMO-9002', serviceType: 'E', districtCode: '', addressLine: '', tariffCode: 'E-RES', premiseClass: 'R' },
  ],
  devices: [{ meterNo: 'EM-DEMO-9001', serialNo: 'SN-DEMO-9001', configCode: 'ELEC-1P', manufacturer: 'ExampleCo', model: 'X1' }],
};

const text = ref(JSON.stringify(DEMO_SYNC_PAYLOAD, null, 2));
const error = ref('');
const result = ref<SyncResult | null>(null);
const busy = ref(false);

async function run(): Promise<void> {
  error.value = '';
  let body: SyncInput;
  try {
    body = JSON.parse(text.value) as SyncInput;
  } catch {
    error.value = t('ops.sync.invalidJson');
    return;
  }
  busy.value = true;
  try {
    result.value = await getApi().syncMasterData(body);
    notify.ok(t('ops.sync.done', { created: result.value.created, updated: result.value.updated, rejected: result.value.rejected }));
  } catch (e) {
    if (e instanceof ApiError && e.kind === 'validation') error.value = e.message;
    else notify.error(e);
  } finally {
    busy.value = false;
  }
}
</script>

<template>
  <div class="grid" data-testid="sync-dialog">
    <p class="note"><span class="tbd">{{ t('ops.sync.demo') }}</span> {{ t('ops.sync.demoNote') }}</p>
    <label class="fld">
      {{ t('ops.sync.payload') }}
      <textarea v-model="text" class="mono" rows="18" spellcheck="false" data-testid="sync-payload" />
    </label>
    <p v-if="error" class="bad-t sm" role="alert">{{ error }}</p>
    <div class="row" style="gap: 8px">
      <button type="button" class="btn pri" :disabled="busy" data-testid="sync-run" @click="run">{{ t('ops.sync.run') }}</button>
      <button type="button" class="btn" @click="text = JSON.stringify(DEMO_SYNC_PAYLOAD, null, 2)">{{ t('ops.sync.reset') }}</button>
    </div>
    <section v-if="result" data-testid="sync-result">
      <h3>{{ t('ops.sync.result') }}</h3>
      <p class="sm">
        {{ t('ops.sync.summary', { created: result.created, updated: result.updated, unchanged: result.unchanged, rejected: result.rejected }) }}
        · <span class="mono">{{ result.corrId }}</span>
      </p>
      <table class="sm">
        <thead><tr><th>{{ t('ops.sync.entity') }}</th><th>{{ t('ops.sync.key') }}</th><th>{{ t('ing.columns.outcome') }}</th><th>{{ t('ing.columns.error') }}</th></tr></thead>
        <tbody>
          <tr v-for="(i, n) in result.items" :key="n">
            <td>{{ i.entity }}</td>
            <td class="mono"><bdi>{{ i.key }}</bdi></td>
            <td><span class="chip" :class="statusTone(i.outcome)">{{ t(`statusLabel.${i.outcome}`, i.outcome) }}</span></td>
            <td class="sm">{{ i.errors.map((e) => `${e.field}: ${e.message}`).join('; ') }}</td>
          </tr>
        </tbody>
      </table>
    </section>
  </div>
</template>
