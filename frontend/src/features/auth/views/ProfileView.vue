<script setup lang="ts">
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import PageHeader from '@/shared/components/PageHeader.vue';

const { t } = useI18n();
const session = useSessionStore();
</script>

<template>
  <PageHeader :title="t('nav.profile')" />
  <section class="card" v-if="session.user">
    <p>{{ t('auth.signedInAs', { name: session.user.displayName }) }}</p>
    <p>
      <strong>{{ t('auth.roles') }}:</strong>
      {{ session.user.roles.join(', ') }}
    </p>
    <p>
      <strong>{{ t('app.locale') }}:</strong>
      <span class="bidi-isolate">{{ session.locale }}</span>
    </p>
    <p>
      <strong>{{ t('app.timeZoneLabel') }}:</strong>
      {{ session.timeZone }}
    </p>
    <p>
      <strong>{{ t('auth.permissions') }}:</strong>
    </p>
    <ul>
      <li v-for="p in session.permissions" :key="p" class="bidi-isolate">{{ p }}</li>
    </ul>
    <p class="demo-hint">{{ t('auth.changePasswordUnsupported') }}</p>
  </section>
</template>
