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

/** Accounts (decision 26, absent from the prototype) on GET /accounts; customer details masked without pii.view. */
const { t } = useI18n();
const session = useSessionStore();
const dialogs = useDialogs();
const list = usePagedList((q, signal) => getApi().listAccounts(q, signal), { q: '' });
watch(() => dialogs.stack.length, (n) => n === 0 && list.load());
const canEdit = () => can(session.permissions, 'md.edit') && (session.user?.piiVisible ?? false);
</script>

<template>
  <PageHeader :title="t('acc.title')" :context="t('acc.subtitle')">
    <template #actions>
      <button v-if="canEdit()" type="button" class="btn pri" @click="dialogs.open('account-form', 'new', t('acc.new'))">{{ t('acc.new') }}</button>
    </template>
  </PageHeader>
  <p v-if="!session.user?.piiVisible" class="sm mut">{{ t('acc.masked') }}</p>
  <div class="filters"><input v-model="list.filters.q" type="search" :placeholder="t('list.text')" :aria-label="t('list.text')" /></div>
  <AsyncState v-if="list.error.value" kind="error" :message="t(`errors.${list.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="list.load()" />
  <div v-else class="card scroll">
    <table data-testid="accounts-table">
      <thead><tr><th>{{ t('field.accountNo') }}</th><th>{{ t('field.customerName') }}</th><th>{{ t('field.phone') }}</th><th>{{ t('field.email') }}</th><th>{{ t('field.customerClass') }}</th><th>{{ t('field.status') }}</th><th>{{ t('field.source') }}</th></tr></thead>
      <tbody>
        <tr v-for="a in list.rows.value" :key="a.id" :class="{ click: canEdit() }" :tabindex="canEdit() ? 0 : undefined" @click="canEdit() && dialogs.open('account-form', String(a.id), t('acc.edit', { no: a.accountNo }))">
          <td class="mono"><bdi>{{ a.accountNo }}</bdi></td><td>{{ a.customerName ?? '•••' }}</td><td>{{ a.phone ?? (a.masked ? '•••' : '') }}</td><td>{{ a.email ?? (a.masked ? '•••' : '') }}</td>
          <td>{{ t(`premise.${a.customerClass}`, a.customerClass) }}</td><td><span class="chip" :class="statusTone(a.status)">{{ t(`statusLabel.${a.status}`) }}</span></td><td>{{ a.source }}</td>
        </tr>
        <tr v-if="!list.loading.value && list.rows.value.length === 0"><td colspan="7" class="mut">{{ t('states.noMatches') }}</td></tr>
      </tbody>
    </table>
    <ListPager :page="list.page.value" :pages="list.pages.value" :total="list.total.value" :loading="list.loading.value" @go="list.go" />
  </div>
</template>
