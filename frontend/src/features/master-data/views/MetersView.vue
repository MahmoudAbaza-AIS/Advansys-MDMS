<script setup lang="ts">
import { watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import ListPager from '@/shared/components/ListPager.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { usePagedList } from '@/shared/composables/usePagedList';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { statusTone } from '@/shared/quality';

/** Prototype Meters list (index.html 597-603) on GET /devices. */
const { t } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const list = usePagedList((q, signal) => getApi().listDevices(q, signal), { q: '', serviceType: '', status: '' });
watch(() => dialogs.stack.length, (n) => n === 0 && list.load());
</script>

<template>
  <PageHeader :title="t('meters.title')" :context="t('meters.subtitle')">
    <template #actions>
      <button v-if="can(session.permissions, 'md.edit')" type="button" class="btn pri" data-testid="meter-new" @click="dialogs.open('meter-form', 'new', t('meters.new'))">{{ t('meters.new') }}</button>
    </template>
  </PageHeader>

  <div class="filters">
    <input v-model="list.filters.q" type="search" :placeholder="t('list.text')" :aria-label="t('list.text')" />
    <select v-model="list.filters.serviceType" :aria-label="t('field.serviceType')">
      <option value="">{{ t('service.all') }}</option>
      <option value="E">{{ t('service.E') }}</option>
      <option value="W">{{ t('service.W') }}</option>
    </select>
    <select v-model="list.filters.status" :aria-label="t('field.status')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="s in ['IN_STOCK', 'INSTALLED', 'REMOVED', 'FAULTY', 'RETIRED']" :key="s" :value="s">{{ t(`statusLabel.${s}`) }}</option>
    </select>
  </div>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :correlation-id="list.error.value.correlationId" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="meters-table">
      <thead>
        <tr>
          <th>{{ t('field.meterNo') }}</th><th>{{ t('field.serviceType') }}</th><th>{{ t('field.configCode') }}</th><th>{{ t('field.manufacturer') }} / {{ t('field.model') }}</th>
          <th>{{ t('field.serialNo') }}</th><th>{{ t('field.status') }}</th><th>{{ t('field.spNo') }}</th><th>{{ t('field.d1') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="d in list.rows.value" :key="d.id" class="click" tabindex="0" @click="dialogs.open('meter', d.meterNo, d.meterNo)" @keydown.enter="dialogs.open('meter', d.meterNo, d.meterNo)">
          <td class="mono"><bdi>{{ d.meterNo }}</bdi></td>
          <td><span class="chip" :class="d.serviceType === 'E' ? 'el' : 'wa'">{{ t(`service.${d.serviceType}`) }}</span></td>
          <td>{{ d.configCode }}</td>
          <td>{{ d.manufacturer }} {{ d.model }}</td>
          <td class="mono">{{ d.serialNo }}</td>
          <td><span class="chip" :class="statusTone(d.status)">{{ t(`statusLabel.${d.status}`) }}</span></td>
          <td class="mono">{{ d.spNo ?? '' }}</td>
          <td>
            <span v-if="d.status === 'INSTALLED'" class="chip" :class="d.d1Status ? statusTone(d.d1Status) : 'bad'">{{ t(`statusLabel.${d.d1Status ?? 'MISSING'}`) }}</span>
          </td>
        </tr>
        <tr v-if="!list.loading.value && list.rows.value.length === 0"><td colspan="8" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
