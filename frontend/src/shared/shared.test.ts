import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';
import { addDays, formatPct, todayIn } from './formatting/format';
import { PERMISSIONS } from './auth/permissions';
import { base64Url, pkceChallenge } from '@/features/auth/oidc';
import { useSessionStore } from '@/features/auth/stores/session';
import { createMockMdmsApi } from '@/mocks/adapter';
import { useDialogs } from './dialogs/dialogs';

describe('formatting', () => {
  it('computes the business date in the display time zone, not the browser zone', () => {
    // 2026-12-16 22:30 UTC is already 2026-12-17 in Cairo (UTC+2 in December).
    expect(todayIn('Africa/Cairo', new Date('2026-12-16T22:30:00Z'))).toBe('2026-12-17');
    expect(todayIn('UTC', new Date('2026-12-16T22:30:00Z'))).toBe('2026-12-16');
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28');
    expect(formatPct(96.4, 'en')).toBe('96.4%');
    expect(formatPct(null, 'en')).toBe('—');
  });
});

describe('permission catalogue', () => {
  it('equals the backend Perm constants (no drift)', () => {
    const cs = readFileSync(resolve(process.cwd(), '../backend/src/Advansys.Mdms.Application/Common/Abstractions.cs'), 'utf8');
    const backend = [...cs.matchAll(/public const string \w+ = "([a-z.]+)";/g)].map((m) => m[1]).sort();
    expect([...PERMISSIONS].sort()).toEqual(backend);
  });
});

describe('OIDC PKCE', () => {
  it('derives the S256 challenge of RFC 7636 appendix B', async () => {
    expect(await pkceChallenge('dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk')).toBe('E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM');
    expect(base64Url(new Uint8Array([251, 255]))).toBe('-_8');
  });
});

describe('session', () => {
  beforeEach(() => setActivePinia(createPinia()));

  it('keeps tokens in memory, schedules refresh, and revokes the refresh token on sign-out', async () => {
    vi.useFakeTimers();
    const api = createMockMdmsApi();
    const refresh = vi.spyOn(api, 'refresh');
    const logout = vi.spyOn(api, 'logout');
    const s = useSessionStore();
    await s.signIn(api, 'dqa', 'Password1!');
    expect(s.user?.roles).toEqual(['DQA']);
    expect(s.timeZone).toBe('Africa/Cairo');
    expect(localStorage.getItem('mdms.accessToken')).toBeNull();
    await vi.advanceTimersByTimeAsync(15 * 60_000);
    expect(refresh).toHaveBeenCalledWith('mock-refresh.dqa');
    await s.signOut(api);
    expect(logout).toHaveBeenCalledWith('mock-refresh.dqa');
    expect(s.isAuthenticated).toBe(false);
    vi.useRealTimers();
  });
});

describe('dialog stack', () => {
  beforeEach(() => setActivePinia(createPinia()));

  it('opens on top, goes back one level, and closes the whole stack', () => {
    const d = useDialogs();
    d.open('meter', 'EM1');
    d.open('exception', 'EXC-1');
    expect(d.canGoBack).toBe(true);
    d.back();
    expect(d.top?.key).toBe('EM1');
    d.open('imd', '1|2026-12-15');
    d.closeAll();
    expect(d.top).toBeNull();
  });
});
