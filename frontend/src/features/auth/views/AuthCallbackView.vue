<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';

const { t } = useI18n();
const router = useRouter();
const message = ref(t('errors.unknown'));

onMounted(() => {
  // OIDC callback wiring awaits verified auth/config from the real API (see api-contract-gaps.md).
  message.value = t('placeholders.body');
  window.setTimeout(() => {
    void router.replace({ name: 'sign-in' });
  }, 1500);
});
</script>

<template>
  <div class="public-layout">
    <div class="sign-in-card" role="status">
      <h1>{{ t('auth.signInTitle') }}</h1>
      <p>{{ message }}</p>
    </div>
  </div>
</template>
