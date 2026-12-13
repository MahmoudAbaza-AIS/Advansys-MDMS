import type { PermissionCode } from '@/shared/auth/permissions';

export interface NavItem {
  to: string;
  /** Exact label as in index.html NAV. */
  label: string;
  permission?: PermissionCode | PermissionCode[];
  badge?: 'exceptions' | 'ingestion';
}

export interface NavGroup {
  label: string;
  items: NavItem[];
}

/**
 * Carbon copy of index.html `NAV` groups and labels.
 * Route paths map to Vue routes (prototype used hash keys).
 */
export const NAV_GROUPS: NavGroup[] = [
  {
    label: 'Overview',
    items: [
      { to: '/dashboard', label: 'Dashboard' },
      { to: '/search', label: '360° search' },
    ],
  },
  {
    label: 'Master data',
    items: [
      { to: '/master/meters', label: 'Meters' },
      { to: '/master/service-points', label: 'Service points' },
      { to: '/master/installations', label: 'Installations' },
      { to: '/master/configurations', label: 'Configurations' },
    ],
  },
  {
    label: 'Measurement data',
    items: [
      { to: '/ingestion', label: 'Ingestion', badge: 'ingestion' },
      { to: '/measurements', label: 'Measurements' },
      { to: '/exceptions', label: 'Exceptions', badge: 'exceptions' },
      { to: '/vee/rule-sets', label: 'VEE rules' },
    ],
  },
  {
    label: 'Downstream',
    items: [
      { to: '/usage', label: 'Usage & billing' },
      { to: '/operations', label: 'Interfaces' },
      { to: '/reports', label: 'Reports' },
    ],
  },
  {
    label: 'Administration',
    items: [
      { to: '/admin/users', label: 'Users & roles', permission: 'admin.users' },
      { to: '/audit', label: 'Audit log', permission: 'audit.view' },
      { to: '/traceability', label: 'Traceability', permission: 'audit.view' },
      { to: '/admin/settings', label: 'Settings', permission: 'admin.settings' },
    ],
  },
];
