import type { PermissionCode } from '@/shared/auth/permissions';
import type {
  DashboardSnapshot,
  ImdListItem,
  SessionUser,
} from '@/shared/api/types';

/** Demo accounts only — not production credentials. Password for all: `Password1!` */
export interface DemoAccount {
  username: string;
  password: string;
  user: SessionUser;
}

const ALL: PermissionCode[] = [
  'md.edit',
  'inst.edit',
  'import.run',
  'meas.edit',
  'ing.reprocess',
  'exc.work',
  'exc.assign',
  'vee.config',
  'event.ack',
  'cmd.request',
  'cmd.approve',
  'usage.run',
  'out.send',
  'report.view',
  'audit.view',
  'pii.view',
  'admin.users',
  'admin.roles',
  'admin.settings',
];

/** PROPOSED grants mirrored from database seed (Q-04). */
const ROLE_PERMS: Record<string, PermissionCode[]> = {
  OPS: ['md.edit', 'inst.edit', 'import.run', 'event.ack', 'cmd.request', 'cmd.approve', 'report.view'],
  DQA: ['meas.edit', 'exc.work', 'exc.assign', 'report.view'],
  BIL: ['usage.run', 'out.send', 'report.view'],
  INT: ['ing.reprocess', 'import.run', 'report.view'],
  AUD: ['report.view', 'audit.view'],
  ADM: ALL,
};

function demoUser(
  id: string,
  username: string,
  displayName: string,
  role: string,
): SessionUser {
  return {
    id,
    username,
    displayName,
    roles: [role],
    permissions: ROLE_PERMS[role] ?? [],
    locale: 'en',
    timeZone: 'Africa/Cairo',
    identityKind: 'demo',
  };
}

export const DEMO_ACCOUNTS: DemoAccount[] = [
  { username: 'ops', password: 'Password1!', user: demoUser('u-ops', 'ops', 'Ops Demo', 'OPS') },
  { username: 'dqa', password: 'Password1!', user: demoUser('u-dqa', 'dqa', 'DQA Demo', 'DQA') },
  { username: 'bil', password: 'Password1!', user: demoUser('u-bil', 'bil', 'Billing Demo', 'BIL') },
  { username: 'int', password: 'Password1!', user: demoUser('u-int', 'int', 'Integration Demo', 'INT') },
  { username: 'aud', password: 'Password1!', user: demoUser('u-aud', 'aud', 'Auditor Demo', 'AUD') },
  { username: 'adm', password: 'Password1!', user: demoUser('u-adm', 'adm', 'Admin Demo', 'ADM') },
];

export function createDashboardFixture(now = new Date()): DashboardSnapshot {
  const dates: string[] = [];
  for (let i = 13; i >= 0; i--) {
    const d = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() - i));
    dates.push(d.toISOString().slice(0, 10));
  }

  return {
    asOfUtc: now.toISOString(),
    timeZone: 'Africa/Cairo',
    meters: { electricity: 1400, water: 600 },
    completenessYesterday: {
      validatedChannelDays: 3820,
      installedChannels: 4000,
      ratio: 0.955,
    },
    openExceptions: { errors: 12, warnings: 34 },
    landingBacklog: 7,
    trend14Days: dates.map((businessDate, i) => ({
      businessDate,
      validated: 3600 + (i % 5) * 20,
      held: 40 + (i % 3) * 5,
      exceptions: 8 + (i % 4),
    })),
    validatedConsumption: dates.map((businessDate, i) => ({
      businessDate,
      electricityKwh: 125000 + i * 800,
      waterM3: 9800 + i * 40,
    })),
    needsAttention: [
      {
        kind: 'event',
        id: 'ev-1001',
        summary: 'Unacknowledged POWER_OUTAGE on EM100042',
        href: '/events?q=EM100042',
      },
      {
        kind: 'command',
        id: 'cmd-55',
        summary: 'DISCONNECT awaiting approval for EM100088',
        href: '/commands?waitingMine=1',
      },
    ],
    billing30Days: [
      { status: 'Delivered', count: 820 },
      { status: 'Queued', count: 14 },
      { status: 'Failed', count: 3 },
      { status: 'Retrying', count: 2 },
    ],
  };
}

export function createImdFixtures(): ImdListItem[] {
  const rows: ImdListItem[] = [
    {
      id: 'imd-1',
      receivedAtUtc: '2026-12-12T22:10:00Z',
      source: 'HES-E',
      meterNo: 'EM100001',
      commodity: 'electricity',
      channelCode: 'E_AI',
      businessDate: '2026-12-12',
      status: 'Valid',
      detail: null,
      correlationId: 'corr-a1',
      reprocessEligible: false,
    },
    {
      id: 'imd-2',
      receivedAtUtc: '2026-12-12T22:11:00Z',
      source: 'HES-E',
      meterNo: 'EM100002',
      commodity: 'electricity',
      channelCode: 'E_AI',
      businessDate: '2026-12-12',
      status: 'Held',
      detail: 'MISS: long gap',
      correlationId: 'corr-a2',
      reprocessEligible: false,
    },
    {
      id: 'imd-3',
      receivedAtUtc: '2026-12-12T22:12:00Z',
      source: 'HES-W',
      meterNo: 'WM200001',
      commodity: 'water',
      channelCode: 'W_VOL',
      businessDate: '2026-12-12',
      status: 'Failed',
      detail: 'Unknown meter',
      correlationId: 'corr-b1',
      reprocessEligible: true,
    },
    {
      id: 'imd-4',
      receivedAtUtc: '2026-12-12T22:13:00Z',
      source: 'HES-E',
      meterNo: 'EM100003',
      commodity: 'electricity',
      channelCode: 'E_AI',
      businessDate: '2026-12-12',
      status: 'Duplicate',
      detail: 'Same batch_ref',
      correlationId: 'corr-a3',
      reprocessEligible: false,
    },
    {
      id: 'imd-5',
      receivedAtUtc: '2026-12-12T22:14:00Z',
      source: 'HES-E',
      meterNo: 'EM100004',
      commodity: 'electricity',
      channelCode: 'E_AI',
      businessDate: '2026-12-11',
      status: 'Failed',
      detail: 'Not installed on business date',
      correlationId: 'corr-c1',
      reprocessEligible: true,
    },
    {
      id: 'imd-6',
      receivedAtUtc: '2026-12-12T22:15:00Z',
      source: 'Import',
      meterNo: 'WM200010',
      commodity: 'water',
      channelCode: 'W_VOL',
      businessDate: '2026-12-12',
      status: 'Pending',
      detail: null,
      correlationId: 'corr-d1',
      reprocessEligible: false,
    },
  ];
  return rows;
}
