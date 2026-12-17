/**
 * OpenID Connect sign-in for a public browser client: authorization code flow with PKCE (S256), no client secret,
 * no third-party library. Works with Keycloak (default), Microsoft Entra ID and AD FS (decision 22). Tokens stay in
 * memory; only the PKCE verifier, state and return path are kept in sessionStorage for the redirect round trip.
 */
import type { AuthConfig } from '@/shared/api/types';

const STORAGE_KEY = 'mdms.oidc';

export interface OidcTokens {
  accessToken: string;
  refreshToken: string | null;
  expiresAtUtc: string;
  idToken: string | null;
}

interface Pending {
  verifier: string;
  state: string;
  returnUrl: string;
  tokenEndpoint: string;
  endSessionEndpoint: string | null;
  clientId: string;
}

interface Discovery {
  authorization_endpoint: string;
  token_endpoint: string;
  end_session_endpoint?: string;
}

export function base64Url(bytes: Uint8Array): string {
  let s = '';
  bytes.forEach((b) => (s += String.fromCharCode(b)));
  return btoa(s).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

export function randomString(byteLength = 32): string {
  const bytes = new Uint8Array(byteLength);
  crypto.getRandomValues(bytes);
  return base64Url(bytes);
}

export async function pkceChallenge(verifier: string): Promise<string> {
  const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(verifier));
  return base64Url(new Uint8Array(digest));
}

export function redirectUri(): string {
  return `${window.location.origin}/auth/callback`;
}

async function discover(authority: string): Promise<Discovery> {
  const res = await fetch(`${authority.replace(/\/$/, '')}/.well-known/openid-configuration`);
  if (!res.ok) throw new Error(`OIDC discovery failed (HTTP ${res.status})`);
  return (await res.json()) as Discovery;
}

function toTokens(body: Record<string, unknown>): OidcTokens {
  const expiresIn = Number(body.expires_in ?? 300);
  return {
    accessToken: String(body.access_token ?? ''),
    refreshToken: typeof body.refresh_token === 'string' ? body.refresh_token : null,
    idToken: typeof body.id_token === 'string' ? body.id_token : null,
    expiresAtUtc: new Date(Date.now() + expiresIn * 1000).toISOString(),
  };
}

async function postForm(url: string, form: Record<string, string>): Promise<OidcTokens> {
  const res = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams(form) });
  const body = (await res.json().catch(() => ({}))) as Record<string, unknown>;
  if (!res.ok || !body.access_token) throw new Error(String(body.error_description ?? body.error ?? `HTTP ${res.status}`));
  return toTokens(body);
}

/** Redirects the browser to the identity provider. */
export async function beginOidcSignIn(config: AuthConfig, returnUrl: string): Promise<void> {
  if (!config.authority || !config.clientId) throw new Error('OIDC authority or client id is not configured.');
  const disc = await discover(config.authority);
  const verifier = randomString(48);
  const state = randomString(16);
  const pending: Pending = {
    verifier,
    state,
    returnUrl,
    tokenEndpoint: disc.token_endpoint,
    endSessionEndpoint: disc.end_session_endpoint ?? null,
    clientId: config.clientId,
  };
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify(pending));
  const url = new URL(disc.authorization_endpoint);
  url.search = new URLSearchParams({
    response_type: 'code',
    client_id: config.clientId,
    redirect_uri: redirectUri(),
    scope: config.scopes || 'openid profile email',
    state,
    code_challenge: await pkceChallenge(verifier),
    code_challenge_method: 'S256',
  }).toString();
  window.location.assign(url.toString());
}

/** Completes the callback: validates state, exchanges the code for tokens (PKCE). */
export async function completeOidcSignIn(search: string): Promise<{ tokens: OidcTokens; returnUrl: string }> {
  const params = new URLSearchParams(search);
  const raw = sessionStorage.getItem(STORAGE_KEY);
  sessionStorage.removeItem(STORAGE_KEY);
  if (params.get('error')) throw new Error(params.get('error_description') ?? params.get('error') ?? 'OIDC error');
  if (!raw) throw new Error('No sign-in in progress.');
  const pending = JSON.parse(raw) as Pending;
  if (!params.get('code') || params.get('state') !== pending.state) throw new Error('Invalid sign-in response (state mismatch).');
  sessionStorage.setItem(`${STORAGE_KEY}.endpoints`, JSON.stringify({ tokenEndpoint: pending.tokenEndpoint, endSessionEndpoint: pending.endSessionEndpoint, clientId: pending.clientId }));
  const tokens = await postForm(pending.tokenEndpoint, {
    grant_type: 'authorization_code',
    code: params.get('code')!,
    redirect_uri: redirectUri(),
    client_id: pending.clientId,
    code_verifier: pending.verifier,
  });
  return { tokens, returnUrl: pending.returnUrl };
}

function endpoints(): { tokenEndpoint: string; endSessionEndpoint: string | null; clientId: string } | null {
  const raw = sessionStorage.getItem(`${STORAGE_KEY}.endpoints`);
  return raw ? (JSON.parse(raw) as { tokenEndpoint: string; endSessionEndpoint: string | null; clientId: string }) : null;
}

export async function refreshOidcTokens(refreshToken: string): Promise<OidcTokens> {
  const e = endpoints();
  if (!e) throw new Error('OIDC session endpoints unknown.');
  return postForm(e.tokenEndpoint, { grant_type: 'refresh_token', refresh_token: refreshToken, client_id: e.clientId });
}

/** Ends the identity-provider session when the provider supports RP-initiated logout. */
export function oidcLogoutUrl(idToken: string | null): string | null {
  const e = endpoints();
  if (!e?.endSessionEndpoint) return null;
  const url = new URL(e.endSessionEndpoint);
  url.search = new URLSearchParams({ client_id: e.clientId, post_logout_redirect_uri: `${window.location.origin}/sign-in`, ...(idToken ? { id_token_hint: idToken } : {}) }).toString();
  return url.toString();
}
