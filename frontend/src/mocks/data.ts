import type { Dashboard, MeResponse, SearchResult } from '@/shared/api/types';

/** Test-only demo accounts (the mock never runs in a build: resolveApiMode returns 'real' unless VITE_API_MODE=mock). */
export interface DemoAccount {
  username: string;
  password: string;
  user: MeResponse;
}

const ALL = [
  'md.view', 'md.edit', 'inst.edit', 'import.run', 'sync.write', 'ing.view', 'ing.reprocess', 'meas.view', 'meas.edit',
  'exc.view', 'exc.work', 'exc.assign', 'vee.view', 'vee.config', 'event.view', 'event.ack', 'cmd.view', 'cmd.request',
  'cmd.approve', 'usage.view', 'usage.run', 'out.send', 'report.view', 'audit.view', 'pii.view', 'admin.users',
  'admin.roles', 'admin.settings',
];

function account(username: string, role: string, permissions: string[]): DemoAccount {
  return {
    username,
    password: 'Password1!',
    user: {
      id: username.length,
      username,
      displayName: `Demo ${role} (${username})`,
      locale: 'en',
      roles: [role],
      permissions,
      piiVisible: permissions.includes('pii.view'),
      authMode: 'Jwt',
      timeZone: 'Africa/Cairo',
    },
  };
}

export const DEMO_ACCOUNTS: DemoAccount[] = [
  account('adm', 'ADM', ALL),
  account('ops', 'OPS', ['md.view', 'md.edit', 'inst.edit', 'import.run', 'ing.view', 'meas.view', 'exc.view', 'vee.view', 'event.view', 'event.ack', 'cmd.view', 'cmd.request', 'report.view']),
  account('dqa', 'DQA', ['md.view', 'ing.view', 'meas.view', 'meas.edit', 'exc.view', 'exc.work', 'exc.assign', 'vee.view', 'report.view']),
  account('bil', 'BIL', ['md.view', 'usage.view', 'usage.run', 'out.send', 'report.view']),
  account('int', 'INT', ['md.view', 'ing.view', 'ing.reprocess', 'sync.write', 'out.send', 'report.view']),
  account('aud', 'AUD', ['md.view', 'ing.view', 'meas.view', 'exc.view', 'vee.view', 'usage.view', 'report.view', 'audit.view']),
];

export function createDashboardFixture(today = '2026-12-16'): Dashboard {
  const base = new Date(`${today}T00:00:00Z`);
  const trend = Array.from({ length: 31 }, (_, i) => {
    const d = new Date(base.getTime() - (30 - i) * 86_400_000).toISOString().slice(0, 10);
    return { date: d, finalDays: 5600 + i, pendingDays: i % 7, electricityKwh: 18_000 + i * 10, waterM3: 1_200 + i };
  });
  return {
    timeZone: 'Africa/Cairo',
    today,
    meters: 2000,
    electricityMeters: 1400,
    waterMeters: 600,
    installedMeters: 2000,
    completenessYesterdayPct: 96.4,
    openExceptions: 12,
    blockingExceptions: 5,
    landingBacklog: 0,
    eventsAwaitingAck: 2,
    commandsAwaitingApproval: 1,
    outboxPending: 0,
    outboxDead: 0,
    trend,
    electricityFinalPctYesterday: 96.1,
    waterFinalPctYesterday: 97.2,
    openErrors: 5,
    openWarnings: 7,
    heldDays: 5,
    firstPassPctToday: 93.5,
    imdToday: 640,
    deliveredToday: 0,
    deliveredLast30Days: 1805,
    failedDeliveries: 0,
    openByRule: [
      { ruleCode: 'SUM', name: 'Interval vs register consistency', severity: 'WARNING', count: 4 },
      { ruleCode: 'MISS', name: 'Missing / invalid interval estimation', severity: 'ERROR', count: 3 },
      { ruleCode: 'SPK', name: 'Spike check', severity: 'WARNING', count: 3 },
      { ruleCode: 'REG', name: 'Register decrease / rollover', severity: 'ERROR', count: 2 },
    ],
    districtsYesterday: [
      { code: 'D01', name: 'Demo district 01', expectedChannelDays: 600, finalChannelDays: 580, pct: 96.7 },
      { code: 'D02', name: 'Demo district 02', expectedChannelDays: 590, finalChannelDays: 566, pct: 95.9 },
    ],
  };
}

export function createSearchFixture(q: string): SearchResult {
  const hit = q.toUpperCase();
  return {
    query: q,
    meters: hit.startsWith('EM') ? [{ kind: 'meter', id: 1, key: 'EM100001', title: 'EM100001', detail: 'E · M1 · SN-1', status: 'INSTALLED', date: null }] : [],
    servicePoints: [],
    accounts: [],
    exceptions: [],
    imd: [],
    usage: [],
    messages: [],
  };
}
