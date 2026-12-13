<script setup lang="ts">
import { useI18n } from 'vue-i18n';
import PageHeader from '@/shared/components/PageHeader.vue';

const { t } = useI18n();
</script>

<template>
  <PageHeader :title="t('errors.forbiddenTitle')" :context="t('errors.forbiddenBody')" />
  <p>
    <RouterLink to="/dashboard">{{ t('common.back') }}</RouterLink>
  </p>
</template>
