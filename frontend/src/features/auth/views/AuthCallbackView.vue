<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { safeReturnPath } from '@/router/guards';
import { completeOidcSignIn } from '../oidc';

/** OIDC redirect target: exchanges the authorization code (PKCE) and loads the MDMS user from /auth/me. */
const { t } = useI18n();
const router = useRouter();
const session = useSessionStore();
const failed = ref<string | null>(null);

onMounted(async () => {
  try {
    const { tokens, returnUrl } = await completeOidcSignIn(window.location.search);
    await session.signInOidc(getApi(), tokens);
    await router.replace(safeReturnPath(returnUrl));
  } catch (e) {
    failed.value = e instanceof Error ? e.message : String(e);
  }
});
</script>

<template>
  <div class="public-layout">
    <div class="sign-in-card" role="status">
      <h1 style="font-size: 22px">{{ t('auth.signInTitle') }}</h1>
      <p v-if="!failed">{{ t('auth.callbackWorking') }}</p>
      <template v-else>
        <p class="bad-t">{{ t('auth.callbackFailed') }}</p>
        <p class="sm mut">{{ failed }}</p>
        <RouterLink class="btn" to="/sign-in">{{ t('auth.backToSignIn') }}</RouterLink>
      </template>
    </div>
  </div>
</template>
