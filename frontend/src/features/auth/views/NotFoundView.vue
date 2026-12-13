<script setup lang="ts">
import { useI18n } from 'vue-i18n';

const { t } = useI18n();
</script>

<template>
  <div class="public-layout">
    <div class="sign-in-card">
      <h1>{{ t('errors.notFoundTitle') }}</h1>
      <p>{{ t('errors.notFoundBody') }}</p>
      <RouterLink to="/dashboard">{{ t('common.back') }}</RouterLink>
    </div>
  </div>
</template>
