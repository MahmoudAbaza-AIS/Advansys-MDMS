<script setup lang="ts">
import { computed, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { ApiError } from '@/shared/api/errors';
import { getApi } from '@/shared/api/createApi';
import { resolveApiMode } from '@/shared/api/MdmsApi';
import { safeReturnPath } from '@/router/guards';
import { LOCALE_CODES, LOCALE_LABELS, type LocaleCode } from '@/shared/i18n';
import { beginOidcSignIn } from '../oidc';

/** Sign-in for the configured mode (decision 22): Jwt (built-in users), Oidc (SSO, Keycloak default) or None (demo). */
const { t, locale } = useI18n();
const route = useRoute();
const router = useRouter();
const session = useSessionStore();
const mock = resolveApiMode() === 'mock';

const username = ref(mock ? 'adm' : '');
const password = ref(mock ? 'Password1!' : '');
const error = ref<string | null>(null);
const submitting = ref(false);
const mode = computed(() => session.authConfig?.mode ?? 'Jwt');
const returnUrl = computed(() => safeReturnPath(route.query.returnUrl));

async function signInJwt(): Promise<void> {
  if (submitting.value) return;
  submitting.value = true;
  error.value = null;
  try {
    await session.signIn(getApi(), username.value.trim(), password.value);
    await router.replace(returnUrl.value);
  } catch (err) {
    error.value = err instanceof ApiError && (err.kind === 'unauthorized' || err.kind === 'validation') ? err.message || t('auth.invalidCredentials') : t(`errors.${err instanceof ApiError ? err.kind : 'unknown'}`);
  } finally {
    submitting.value = false;
  }
}

async function signInSso(): Promise<void> {
  submitting.value = true;
  error.value = null;
  try {
    await beginOidcSignIn(session.authConfig!, returnUrl.value);
  } catch (err) {
    error.value = err instanceof Error ? err.message : t('errors.unknown');
    submitting.value = false;
  }
}

async function continueDemo(): Promise<void> {
  try {
    await session.signInDemo(getApi());
    await router.replace(returnUrl.value);
  } catch (err) {
    error.value = err instanceof ApiError ? t(`errors.${err.kind}`) : t('errors.unknown');
  }
}

function onLocale(e: Event): void {
  session.applyLocale((e.target as HTMLSelectElement).value as LocaleCode);
}
</script>

<template>
  <div class="public-layout">
    <div class="sign-in-card">
      <div class="row" style="justify-content: space-between; align-items: start; gap: 12px; margin-bottom: 12px">
        <div class="brand">
          <b>{{ t('app.name') }}</b>
          <span>{{ t('app.tagline') }}</span>
        </div>
        <select :value="locale" :aria-label="t('app.locale')" @change="onLocale">
          <option v-for="code in LOCALE_CODES" :key="code" :value="code">{{ LOCALE_LABELS[code] }}</option>
        </select>
      </div>
      <h1 style="font-size: 22px; margin-bottom: 10px">{{ t('auth.signInTitle') }}</h1>
      <p v-if="error" class="inline-error bad-t" role="alert">{{ error }}</p>

      <form v-if="mode === 'Jwt'" @submit.prevent="signInJwt">
        <label class="fld">
          {{ t('auth.username') }}
          <input v-model="username" name="username" autocomplete="username" required />
        </label>
        <label class="fld">
          {{ t('auth.password') }}
          <input v-model="password" name="password" type="password" autocomplete="current-password" required />
        </label>
        <div class="row" style="margin-top: 12px">
          <button type="submit" class="btn pri" :disabled="submitting">{{ t('auth.submit') }}</button>
        </div>
        <p v-if="mock" class="note" style="margin-top: 14px">{{ t('auth.demoHint') }}</p>
        <p v-else-if="session.authConfig?.demoMode" class="note" style="margin-top: 14px">{{ t('auth.demoSeedHint') }}</p>
      </form>

      <div v-else-if="mode === 'Oidc'">
        <p class="sm mut">{{ t('auth.ssoHint') }}</p>
        <button type="button" class="btn pri" :disabled="submitting" data-testid="sso" @click="signInSso">{{ t('auth.sso') }}</button>
      </div>

      <div v-else>
        <p class="note">{{ t('auth.demoMode') }}</p>
        <button type="button" class="btn pri" @click="continueDemo">{{ t('auth.continue') }}</button>
      </div>
    </div>
  </div>
</template>
