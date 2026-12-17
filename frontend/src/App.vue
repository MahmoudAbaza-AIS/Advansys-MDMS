<script setup lang="ts">
import { watch } from 'vue';
import { useI18n } from 'vue-i18n';
import Toast from 'primevue/toast';
import ConfirmDialog from 'primevue/confirmdialog';
import { applyDocumentLocale, isRtl } from '@/shared/i18n';

const { locale } = useI18n();

watch(locale, (value) => applyDocumentLocale(value), { immediate: true });
</script>

<template>
  <RouterView />
  <Toast :position="isRtl(locale) ? 'top-left' : 'top-right'" />
  <ConfirmDialog />
</template>
