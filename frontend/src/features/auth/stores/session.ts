import { defineStore } from 'pinia';
import { computed, ref, shallowRef } from 'vue';
import { can } from '@/shared/auth/capabilities';
import type { PermissionCode } from '@/shared/auth/permissions';
import type { MdmsApi } from '@/shared/api/MdmsApi';
import type { AuthConfig, SessionUser } from '@/shared/api/types';
import { applyDocumentLocale, type LocaleCode } from '@/shared/i18n';

/** Access token kept in memory only (prior-build guidance). Never persist raw tokens by default. */
export const useSessionStore = defineStore('session', () => {
  const user = ref<SessionUser | null>(null);
  const accessToken = ref<string | null>(null);
  const expiresAtUtc = ref<string | null>(null);
  const authConfig = shallowRef<AuthConfig | null>(null);
  const bootstrapped = ref(false);
  const localeOverride = ref<string | null>(null);

  const isAuthenticated = computed(() => user.value !== null);
  const permissions = computed(() => user.value?.permissions ?? []);
  const timeZone = computed(() => user.value?.timeZone ?? 'Africa/Cairo');
  const locale = computed(
    () => localeOverride.value ?? user.value?.locale ?? 'en',
  );

  function hasCapability(required?: PermissionCode | PermissionCode[]): boolean {
    return can(permissions.value, required);
  }

  function applyLocale(code: string): void {
    localeOverride.value = code;
    applyDocumentLocale(code);
    try {
      localStorage.setItem('mdms.locale', code);
    } catch {
      /* ignore quota / private mode */
    }
  }

  function clearSession(): void {
    user.value = null;
    accessToken.value = null;
    expiresAtUtc.value = null;
  }

  async function loadAuthConfig(api: MdmsApi): Promise<AuthConfig> {
    const cfg = await api.getAuthConfig();
    authConfig.value = cfg;
    return cfg;
  }

  async function signIn(
    api: MdmsApi,
    username: string,
    password: string,
  ): Promise<void> {
    const result = await api.login({ username, password });
    accessToken.value = result.accessToken;
    expiresAtUtc.value = result.expiresAtUtc;
    user.value = result.user;
    applyLocale(result.user.locale);
  }

  async function signOut(api: MdmsApi): Promise<void> {
    try {
      await api.logout();
    } finally {
      clearSession();
    }
  }

  async function refreshMe(api: MdmsApi): Promise<void> {
    if (!accessToken.value && authConfig.value?.mode !== 'None') {
      clearSession();
      return;
    }
    user.value = await api.getMe();
    applyLocale(user.value.locale);
  }

  function hydrateLocalePreference(): void {
    try {
      const stored = localStorage.getItem('mdms.locale');
      if (stored) {
        localeOverride.value = stored;
        applyDocumentLocale(stored);
      }
    } catch {
      /* ignore */
    }
  }

  async function setLocale(api: MdmsApi, code: LocaleCode): Promise<void> {
    applyLocale(code);
    if (user.value) {
      try {
        user.value = await api.setMyLocale(code);
      } catch {
        /* local preference already applied; server sync optional until contract verified */
      }
    }
  }

  return {
    user,
    accessToken,
    expiresAtUtc,
    authConfig,
    bootstrapped,
    isAuthenticated,
    permissions,
    timeZone,
    locale,
    hasCapability,
    applyLocale,
    clearSession,
    loadAuthConfig,
    signIn,
    signOut,
    refreshMe,
    hydrateLocalePreference,
    setLocale,
  };
});
