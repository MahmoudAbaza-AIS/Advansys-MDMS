<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useConfirm } from 'primevue/useconfirm';
import { useSessionStore, DEFAULT_TIME_ZONE } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import type { RetentionDto, SettingDto } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { PAGE_SIZE_KEY, PAGE_SIZES, preferredPageSize } from '@/shared/composables/usePagedList';
import { formatDate, formatInstant, todayIn } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/**
 * Settings on /admin/settings and /admin/retention. Retention changes need explicit confirmation and stay disabled
 * unless a period is set (Q-05). There is no business-date override (Q-16) and no demo-seed endpoint.
 */
const { t, locale } = useI18n();
const session = useSessionStore();
const notify = useNotify();
const confirm = useConfirm();
const api = getApi();

const settings = useAsync((s) => api.listSettings(s));
const retention = useAsync((s) => api.listRetention(s));
const jobs = useAsync((s) => (can(session.permissions, 'ing.view') ? api.listJobs({ page: 1, size: 10 }, s) : Promise.resolve(null)));

const drafts = reactive<Record<string, string>>({});
watch(settings.data, (list) => {
  for (const s of list ?? []) drafts[s.settingKey] = s.settingValue;
});
const saving = ref('');

const timeZone = computed(() => settings.data.value?.find((s) => s.settingKey === 'display.time_zone')?.settingValue || DEFAULT_TIME_ZONE);
const businessDate = computed(() => todayIn(session.timeZone));
const businessDateSetting = computed(() => settings.data.value?.find((s) => s.settingKey === 'demo.business_date') ?? null);

const pageSize = ref(preferredPageSize());
watch(pageSize, (n) => {
  try {
    localStorage.setItem(PAGE_SIZE_KEY, String(n));
  } catch {
    /* private mode */
  }
  notify.info(t('settings.pageSizeSaved', { n }));
});

async function saveSetting(s: SettingDto): Promise<void> {
  // Number inputs yield numbers through v-model; the API stores every setting value as text.
  const value = String(drafts[s.settingKey] ?? '');
  if (value === s.settingValue) return;
  saving.value = s.settingKey;
  try {
    await api.updateSetting(s.settingKey, value);
    notify.ok(t('settings.saved', { key: s.settingKey }));
    await settings.load();
    if (s.settingKey === 'display.time_zone') await session.refreshMe(api).catch(() => undefined);
  } catch (e) {
    notify.error(e);
    drafts[s.settingKey] = s.settingValue;
  } finally {
    saving.value = '';
  }
}

// retention
const retDrafts = reactive<Record<string, { keepDays: string | number; isEnabled: boolean }>>({});
const keepText = (v: string | number | undefined) => String(v ?? '').trim();
watch(retention.data, (list) => {
  for (const r of list ?? []) retDrafts[r.tableName] = { keepDays: r.keepDays === null ? '' : String(r.keepDays), isEnabled: r.isEnabled };
});

function saveRetention(r: RetentionDto): void {
  const d = retDrafts[r.tableName];
  if (!d) return;
  const keepDays = keepText(d.keepDays) === '' ? null : Number(d.keepDays);
  if (keepDays !== null && (!Number.isInteger(keepDays) || keepDays < 1)) {
    notify.warn(t('settings.retention.invalid'));
    return;
  }
  if (d.isEnabled && keepDays === null) {
    notify.warn(t('settings.retention.periodRequired'));
    return;
  }
  confirm.require({
    header: t('settings.retention.confirmTitle'),
    message: t('settings.retention.confirm', {
      table: r.tableName,
      days: keepDays === null ? t('settings.retention.noPeriod') : String(keepDays),
      state: d.isEnabled ? t('settings.retention.enabled') : t('settings.retention.disabled'),
    }),
    acceptLabel: t('common.confirm'),
    rejectLabel: t('common.cancel'),
    acceptProps: { severity: d.isEnabled ? 'danger' : undefined },
    accept: async () => {
      try {
        await api.updateRetention(r.tableName, keepDays, d.isEnabled);
        notify.ok(t('settings.retention.saved', { table: r.tableName }));
        await retention.load();
      } catch (e) {
        notify.error(e);
      }
    },
  });
}

const openDecisions = ['Q-04', 'Q-05', 'Q-06', 'Q-07', 'Q-10', 'Q-16', 'Q-17', 'OD-02', 'OD-03', 'OD-08', 'NFR-AV-001'];
const jobPage = computed(() => jobs.data.value);
</script>

<template>
  <PageHeader :title="t('settings.title')" :context="t('settings.subtitle')" :reqs="['5.2', 'NFR-RES-001', 'NFR-MAINT-001']" />

  <div class="grid g2">
    <div class="card" data-testid="settings-business-date">
      <h3>{{ t('settings.businessDate.title') }}</h3>
      <p>
        {{ t('settings.businessDate.current') }} <b>{{ formatDate(businessDate, locale) }}</b>
        <span class="sm mut">({{ session.timeZone }})</span>
      </p>
      <template v-if="businessDateSetting">
        <label class="fld">
          {{ t('settings.businessDate.override') }}
          <input v-model="drafts[businessDateSetting.settingKey]" type="date" />
        </label>
        <button type="button" class="btn pri" :disabled="saving === businessDateSetting.settingKey" @click="saveSetting(businessDateSetting)">{{ t('common.save') }}</button>
      </template>
      <p v-else class="note" data-testid="business-date-unavailable">{{ t('settings.businessDate.unavailable') }}</p>
    </div>

    <div class="card">
      <h3>{{ t('settings.display.title') }}</h3>
      <p class="sm">{{ t('settings.display.timeZone') }}: <b class="mono">{{ timeZone }}</b></p>
      <label class="fld">
        {{ t('settings.display.pageSize') }}
        <select v-model.number="pageSize" data-testid="page-size">
          <option v-for="n in PAGE_SIZES" :key="n" :value="n">{{ n }}</option>
        </select>
      </label>
      <p class="sm mut">{{ t('settings.display.pageSizeNote') }}</p>
    </div>

    <div class="card" data-testid="demo-data">
      <h3>{{ t('settings.demo.title') }}</h3>
      <p class="note">{{ t('settings.demo.unavailable') }}</p>
    </div>

    <div class="card">
      <h3>{{ t('settings.decisions.title') }}</h3>
      <div class="scroll">
        <table>
          <tbody>
            <tr v-for="id in openDecisions" :key="id">
              <td class="mono sm nw"><b>{{ id }}</b></td>
              <td><b>{{ t(`settings.decisions.${id}.topic`) }}</b><br /><span class="sm">{{ t(`settings.decisions.${id}.handling`) }}</span></td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </div>

  <section class="card" style="margin-top: 16px" data-testid="app-settings">
    <h3>{{ t('settings.app.title') }}</h3>
    <AsyncState v-if="settings.error.value" kind="error" :message="t(`errors.${settings.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="settings.load()" />
    <div v-else class="scroll">
      <table>
        <thead>
          <tr><th>{{ t('settings.app.key') }}</th><th>{{ t('settings.app.value') }}</th><th>{{ t('settings.app.type') }}</th><th>{{ t('settings.app.description') }}</th><th>{{ t('settings.app.updated') }}</th><th /></tr>
        </thead>
        <tbody>
          <tr v-for="s in settings.data.value ?? []" :key="s.settingKey">
            <td class="mono">{{ s.settingKey }}</td>
            <td>
              <select v-if="s.valueType === 'BOOL'" v-model="drafts[s.settingKey]" :aria-label="s.settingKey">
                <option value="true">{{ t('common.yes') }}</option>
                <option value="false">{{ t('common.no') }}</option>
              </select>
              <input
                v-else
                v-model="drafts[s.settingKey]"
                :type="s.valueType === 'INT' || s.valueType === 'DECIMAL' ? 'number' : 'text'"
                :step="s.valueType === 'DECIMAL' ? 'any' : undefined"
                :placeholder="s.settingKey === 'display.time_zone' ? DEFAULT_TIME_ZONE : undefined"
                :aria-label="s.settingKey"
                dir="ltr"
              />
            </td>
            <td class="mono sm">{{ s.valueType }}</td>
            <td class="sm">{{ s.description ?? '' }}</td>
            <td class="sm nw">{{ s.updatedAtUtc ? `${formatInstant(s.updatedAtUtc, locale, session.timeZone)} · ${s.updatedBy ?? ''}` : '' }}</td>
            <td>
              <button type="button" class="btn sm" :disabled="saving === s.settingKey || String(drafts[s.settingKey] ?? '') === s.settingValue" :data-testid="`setting-save-${s.settingKey}`" @click="saveSetting(s)">{{ t('common.save') }}</button>
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>

  <section class="card" style="margin-top: 16px" data-testid="retention">
    <h3>{{ t('settings.retention.title') }}</h3>
    <p class="note"><span class="tbd">Q-05</span> {{ t('settings.retention.note') }}</p>
    <AsyncState v-if="retention.error.value" kind="error" :message="t(`errors.${retention.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="retention.load()" />
    <div v-else class="scroll">
      <table>
        <thead>
          <tr>
            <th>{{ t('settings.retention.table') }}</th><th>{{ t('settings.retention.keepDays') }}</th><th>{{ t('settings.retention.grain') }}</th>
            <th>{{ t('settings.retention.archive') }}</th><th>{{ t('settings.retention.enabledCol') }}</th><th>{{ t('settings.app.updated') }}</th><th />
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in retention.data.value ?? []" :key="r.tableName">
            <td class="mono">{{ r.tableName }}</td>
            <td>
              <input v-if="retDrafts[r.tableName]" v-model="retDrafts[r.tableName]!.keepDays" type="number" min="1" :placeholder="t('settings.retention.noPeriod')" :aria-label="`${r.tableName} ${t('settings.retention.keepDays')}`" style="width: 9em" />
            </td>
            <td>{{ r.partitionGrain }}</td>
            <td>{{ r.archiveBeforeDrop ? t('common.yes') : t('common.no') }}</td>
            <td>
              <label v-if="retDrafts[r.tableName]" class="row sm" style="gap: 4px">
                <input v-model="retDrafts[r.tableName]!.isEnabled" type="checkbox" :disabled="!keepText(retDrafts[r.tableName]!.keepDays)" :aria-label="`${r.tableName} ${t('settings.retention.enabledCol')}`" />
                {{ retDrafts[r.tableName]!.isEnabled ? t('settings.retention.enabled') : t('settings.retention.disabled') }}
              </label>
            </td>
            <td class="sm nw">{{ r.updatedAtUtc ? formatInstant(r.updatedAtUtc, locale, session.timeZone) : '' }}</td>
            <td><button type="button" class="btn sm" :data-testid="`retention-save-${r.tableName}`" @click="saveRetention(r)">{{ t('common.save') }}</button></td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>

  <section v-if="jobPage" class="card" style="margin-top: 16px">
    <h3>{{ t('settings.jobs.title') }}</h3>
    <div class="scroll">
      <table>
        <thead><tr><th>{{ t('settings.jobs.name') }}</th><th>{{ t('field.status') }}</th><th>{{ t('settings.jobs.started') }}</th><th>{{ t('settings.jobs.finished') }}</th><th class="n">{{ t('settings.jobs.items') }}</th><th>{{ t('ing.columns.error') }}</th></tr></thead>
        <tbody>
          <tr v-for="j in jobPage.items" :key="j.id">
            <td class="mono">{{ j.jobName }}</td>
            <td><span class="chip" :class="statusTone(j.status)">{{ t(`statusLabel.${j.status}`, j.status) }}</span></td>
            <td class="sm nw">{{ formatInstant(j.startedAtUtc, locale, session.timeZone) }}</td>
            <td class="sm nw">{{ j.finishedAtUtc ? formatInstant(j.finishedAtUtc, locale, session.timeZone) : '' }}</td>
            <td class="n">{{ j.itemsProcessed }}</td>
            <td class="sm">{{ j.errorText ?? '' }}</td>
          </tr>
          <tr v-if="!jobPage.items.length"><td colspan="6" class="mut">{{ t('states.empty') }}</td></tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
