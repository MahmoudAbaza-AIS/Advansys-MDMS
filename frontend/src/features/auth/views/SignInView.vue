<script setup lang="ts">
import { ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute, useRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { ApiError } from '@/shared/api/errors';
import { getApi } from '@/shared/api/createApi';
import { resolveApiMode } from '@/shared/api/MdmsApi';
import { safeReturnPath } from '@/router/guards';

const { t } = useI18n();
const route = useRoute();
const router = useRouter();
const session = useSessionStore();

const username = ref('adm');
const password = ref('Password1!');
const error = ref<string | null>(null);
const submitting = ref(false);
const apiMode = resolveApiMode();

async function onSubmit(): Promise<void> {
  if (submitting.value) return;
  submitting.value = true;
  error.value = null;
  try {
    await session.signIn(getApi(), username.value.trim(), password.value);
    await router.replace(safeReturnPath(route.query.returnUrl));
  } catch (err) {
    if (err instanceof ApiError && err.kind === 'unauthorized') {
      error.value = t('auth.invalidCredentials');
    } else {
      error.value = t('errors.unknown');
    }
  } finally {
    submitting.value = false;
  }
}
</script>

<template>
  <div class="public-layout">
    <form class="sign-in-card" @submit.prevent="onSubmit">
      <div class="brand" style="margin-bottom: 12px">
        <b>Nour Utilities MDMS</b>
        <span>Simulator · electricity &amp; water · HES excluded</span>
      </div>
      <p v-if="error" class="inline-error bad-t" role="alert">{{ error }}</p>
      <label class="fld">
        {{ t('auth.username') }}
        <input v-model="username" name="username" autocomplete="username" required />
      </label>
      <label class="fld">
        {{ t('auth.password') }}
        <input
          v-model="password"
          name="password"
          type="password"
          autocomplete="current-password"
          required
        />
      </label>
      <div class="row" style="margin-top: 12px">
        <button type="submit" class="btn pri" :disabled="submitting">
          {{ t('auth.submit') }}
        </button>
      </div>
      <p v-if="apiMode === 'mock'" class="note" style="margin-top: 14px">{{ t('auth.demoHint') }}</p>
    </form>
  </div>
</template>
