<script setup lang="ts">
import { useI18n } from 'vue-i18n';
import { useRoute } from 'vue-router';
import PageHeader from '@/shared/components/PageHeader.vue';

const { t } = useI18n();
const route = useRoute();
</script>

<template>
  <PageHeader
    :title="route.meta.titleKey ? t(String(route.meta.titleKey)) : t('placeholders.title')"
    :context="t('placeholders.body')"
  />
  <section class="card" role="status">
    <p class="mut">{{ t('placeholders.body') }}</p>
  </section>
</template>
