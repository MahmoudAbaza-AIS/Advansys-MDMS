<script setup lang="ts">
import { onMounted, watch } from 'vue';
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
import { useLookups } from '../lookups';

/** Prototype Service points list (index.html 604-609) on GET /service-points; PII masked without pii.view. */
const { t } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const lookups = useLookups();
const list = usePagedList((q, signal) => getApi().listServicePoints(q, signal), { q: '', serviceType: '', districtCode: '', status: '' });
watch(() => dialogs.stack.length, (n) => n === 0 && list.load());
onMounted(() => void lookups.ensure());
</script>

<template>
  <PageHeader :title="t('sp.title')" :context="t('sp.subtitle')">
    <template #actions>
      <button v-if="can(session.permissions, 'md.edit')" type="button" class="btn pri" data-testid="sp-new" @click="dialogs.open('sp-form', 'new', t('sp.new'))">{{ t('sp.new') }}</button>
    </template>
  </PageHeader>
  <p v-if="!session.user?.piiVisible" class="sm mut">{{ t('sp.masked') }}</p>

  <div class="filters">
    <input v-model="list.filters.q" type="search" :placeholder="t('list.text')" :aria-label="t('list.text')" />
    <select v-model="list.filters.serviceType" :aria-label="t('field.serviceType')">
      <option value="">{{ t('service.all') }}</option>
      <option value="E">{{ t('service.E') }}</option>
      <option value="W">{{ t('service.W') }}</option>
    </select>
    <select v-model="list.filters.districtCode" :aria-label="t('field.districtCode')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="x in lookups.lookups?.districts ?? []" :key="x.code" :value="x.code">{{ x.name }}</option>
    </select>
    <select v-model="list.filters.status" :aria-label="t('field.status')">
      <option value="">{{ t('list.all') }}</option>
      <option v-for="s in ['PENDING_INSTALL', 'ACTIVE', 'INACTIVE']" :key="s" :value="s">{{ t(`statusLabel.${s}`) }}</option>
    </select>
  </div>

  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :correlation-id="list.error.value.correlationId" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="sp-table">
      <thead>
        <tr>
          <th>{{ t('field.spNo') }}</th><th>{{ t('field.serviceType') }}</th><th>{{ t('field.customerName') }}</th><th>{{ t('field.addressLine') }}</th>
          <th>{{ t('field.districtCode') }}</th><th>{{ t('field.tariffCode') }}</th><th>{{ t('field.currentMeter') }}</th><th>{{ t('field.status') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="s in list.rows.value" :key="s.id" class="click" tabindex="0" @click="dialogs.open('service-point', s.spNo, s.spNo)" @keydown.enter="dialogs.open('service-point', s.spNo, s.spNo)">
          <td class="mono"><bdi>{{ s.spNo }}</bdi></td>
          <td><span class="chip" :class="s.serviceType === 'E' ? 'el' : 'wa'">{{ t(`service.${s.serviceType}`) }}</span></td>
          <td>{{ s.customerName ?? '•••' }}</td>
          <td>{{ s.addressLine ?? '•••' }}</td>
          <td>{{ s.districtCode }}</td>
          <td>{{ s.tariffCode }}</td>
          <td class="mono">{{ s.meterNo ?? '' }}</td>
          <td><span class="chip" :class="statusTone(s.status)">{{ t(`statusLabel.${s.status}`) }}</span></td>
        </tr>
        <tr v-if="!list.loading.value && list.rows.value.length === 0"><td colspan="8" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
