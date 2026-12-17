import { defineStore } from 'pinia';
import { computed, ref, shallowRef } from 'vue';
import { can } from '@/shared/auth/capabilities';
import type { PermissionCode } from '@/shared/auth/permissions';
import type { MdmsApi } from '@/shared/api/MdmsApi';
import type { AuthConfig, MeResponse, TokenResponse } from '@/shared/api/types';
import { applyDocumentLocale, i18n, isLocaleCode, type LocaleCode } from '@/shared/i18n';
import { oidcLogoutUrl, refreshOidcTokens, type OidcTokens } from '../oidc';

export const DEFAULT_TIME_ZONE = 'Africa/Cairo';

/**
 * Session: access and refresh tokens are kept in memory only (never persisted). The access token is refreshed one
 * minute before it expires; a failed refresh ends the session. In None (demo) mode there are no tokens.
 */
export const useSessionStore = defineStore('session', () => {
  const user = ref<MeResponse | null>(null);
  const accessToken = ref<string | null>(null);
  const refreshToken = ref<string | null>(null);
  const expiresAtUtc = ref<string | null>(null);
  const authConfig = shallowRef<AuthConfig | null>(null);
  const bootstrapped = ref(false);
  const localeOverride = ref<string | null>(null);
  const idToken = ref<string | null>(null);
  let refreshTimer: ReturnType<typeof setTimeout> | undefined;

  const isAuthenticated = computed(() => user.value !== null);
  const permissions = computed(() => user.value?.permissions ?? []);
  const timeZone = computed(() => user.value?.timeZone || DEFAULT_TIME_ZONE);
  const locale = computed(() => localeOverride.value ?? user.value?.locale ?? 'en');
  const authMode = computed(() => authConfig.value?.mode ?? 'Jwt');

  function hasCapability(required?: PermissionCode | PermissionCode[]): boolean {
    return can(permissions.value, required);
  }

  function applyLocale(code: string): void {
    const next = isLocaleCode(code) ? code : 'en';
    localeOverride.value = next;
    i18n.global.locale.value = next;
    applyDocumentLocale(next);
    try {
      localStorage.setItem('mdms.locale', next);
    } catch {
      /* private mode */
    }
  }

  function clearSession(): void {
    if (refreshTimer) clearTimeout(refreshTimer);
    refreshTimer = undefined;
    user.value = null;
    accessToken.value = null;
    refreshToken.value = null;
    expiresAtUtc.value = null;
  }

  function acceptTokens(api: MdmsApi, t: TokenResponse): void {
    accessToken.value = t.accessToken;
    refreshToken.value = t.refreshToken;
    expiresAtUtc.value = t.expiresAtUtc;
    user.value = t.user;
    if (refreshTimer) clearTimeout(refreshTimer);
    const due = new Date(t.expiresAtUtc).getTime() - Date.now() - 60_000;
    refreshTimer = setTimeout(() => void refresh(api), Math.max(5_000, due));
  }

  async function refresh(api: MdmsApi): Promise<boolean> {
    if (!refreshToken.value) return false;
    try {
      if (authMode.value === 'Oidc') await acceptOidc(api, await refreshOidcTokens(refreshToken.value), false);
      else acceptTokens(api, await api.refresh(refreshToken.value));
      return true;
    } catch {
      clearSession();
      return false;
    }
  }

  /** OIDC: the identity provider's access token is the API bearer token; the user comes from /auth/me. */
  async function acceptOidc(api: MdmsApi, t: OidcTokens, loadUser = true): Promise<void> {
    accessToken.value = t.accessToken;
    refreshToken.value = t.refreshToken;
    idToken.value = t.idToken ?? idToken.value;
    expiresAtUtc.value = t.expiresAtUtc;
    if (loadUser) user.value = await api.getMe();
    if (refreshTimer) clearTimeout(refreshTimer);
    if (t.refreshToken) {
      const due = new Date(t.expiresAtUtc).getTime() - Date.now() - 30_000;
      refreshTimer = setTimeout(() => void refresh(api), Math.max(5_000, due));
    }
  }

  async function signInOidc(api: MdmsApi, tokens: OidcTokens): Promise<void> {
    await acceptOidc(api, tokens);
    if (user.value) applyLocale(localeOverride.value ?? user.value.locale);
  }

  async function loadAuthConfig(api: MdmsApi): Promise<AuthConfig> {
    const cfg = await api.getAuthConfig();
    authConfig.value = cfg;
    return cfg;
  }

  async function signIn(api: MdmsApi, username: string, password: string): Promise<void> {
    const result = await api.login({ username, password });
    acceptTokens(api, result);
    applyLocale(localeOverride.value ?? result.user.locale);
  }

  /** None (demo) mode: the API resolves the demo user without a token. */
  async function signInDemo(api: MdmsApi): Promise<void> {
    user.value = await api.getMe();
    applyLocale(localeOverride.value ?? user.value.locale);
  }

  /** Ends the session. Returns the identity provider's logout URL in OIDC mode (the caller navigates to it). */
  async function signOut(api: MdmsApi): Promise<string | null> {
    const logoutUrl = authMode.value === 'Oidc' ? oidcLogoutUrl(idToken.value) : null;
    try {
      if (authMode.value === 'Jwt') await api.logout(refreshToken.value);
    } catch {
      /* the local session ends anyway */
    } finally {
      clearSession();
      idToken.value = null;
    }
    return logoutUrl;
  }

  async function refreshMe(api: MdmsApi): Promise<void> {
    if (!accessToken.value && authMode.value !== 'None') {
      clearSession();
      return;
    }
    user.value = await api.getMe();
  }

  function hydrateLocalePreference(): void {
    try {
      const stored = localStorage.getItem('mdms.locale');
      if (stored) applyLocale(stored);
    } catch {
      /* ignore */
    }
  }

  async function setLocale(api: MdmsApi, code: LocaleCode): Promise<void> {
    applyLocale(code);
    if (user.value) {
      try {
        await api.setMyLocale(code);
        user.value = { ...user.value, locale: code };
      } catch {
        /* local preference already applied */
      }
    }
  }

  return {
    user,
    accessToken,
    refreshToken,
    expiresAtUtc,
    authConfig,
    authMode,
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
    signInDemo,
    signInOidc,
    signOut,
    refresh,
    refreshMe,
    hydrateLocalePreference,
    setLocale,
  };
});
