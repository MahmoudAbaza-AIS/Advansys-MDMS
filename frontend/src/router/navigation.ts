import type { PermissionCode } from '@/shared/auth/permissions';

export interface NavItem {
  to: string;
  /** i18n key under `nav.` */
  labelKey: string;
  /** View permission of the backend endpoint the screen reads (modules without it are hidden). */
  permission?: PermissionCode | PermissionCode[];
  badge?: 'exceptions' | 'ingestion';
}

export interface NavGroup {
  labelKey: string;
  items: NavItem[];
}

/**
 * Sidebar groups of the reference prototype (Overview · Master data · Measurement data · Downstream · Administration),
 * plus the screens the decisions require that the prototype lacks (accounts, imports, device events, remote commands,
 * billing delivery, roles).
 */
export const NAV_GROUPS: NavGroup[] = [
  {
    labelKey: 'overview',
    items: [
      { to: '/dashboard', labelKey: 'dashboard', permission: 'report.view' },
      { to: '/search', labelKey: 'search' },
    ],
  },
  {
    labelKey: 'masterData',
    items: [
      { to: '/master/meters', labelKey: 'meters', permission: 'md.view' },
      { to: '/master/service-points', labelKey: 'servicePoints', permission: 'md.view' },
      { to: '/master/installations', labelKey: 'installations', permission: 'md.view' },
      { to: '/master/configurations', labelKey: 'configurations', permission: 'md.view' },
      { to: '/master/accounts', labelKey: 'accounts', permission: 'md.view' },
      { to: '/master/imports', labelKey: 'imports', permission: 'md.view' },
    ],
  },
  {
    labelKey: 'measurementData',
    items: [
      { to: '/ingestion', labelKey: 'ingestion', permission: 'ing.view', badge: 'ingestion' },
      { to: '/measurements', labelKey: 'measurements', permission: 'meas.view' },
      { to: '/exceptions', labelKey: 'exceptions', permission: 'exc.view', badge: 'exceptions' },
      { to: '/vee/rule-sets', labelKey: 'vee', permission: 'vee.view' },
      { to: '/events', labelKey: 'events', permission: 'event.view' },
      { to: '/commands', labelKey: 'commands', permission: 'cmd.view' },
    ],
  },
  {
    labelKey: 'downstream',
    items: [
      { to: '/usage', labelKey: 'usage', permission: 'usage.view' },
      { to: '/billing/delivery', labelKey: 'billing', permission: 'usage.view' },
      { to: '/operations', labelKey: 'interfaces', permission: 'ing.view' },
      { to: '/reports', labelKey: 'reports', permission: 'report.view' },
    ],
  },
  {
    labelKey: 'administration',
    items: [
      { to: '/admin/users', labelKey: 'users', permission: 'admin.users' },
      { to: '/admin/roles', labelKey: 'roles', permission: 'admin.roles' },
      { to: '/audit', labelKey: 'audit', permission: 'audit.view' },
      { to: '/traceability', labelKey: 'traceability' },
      { to: '/admin/settings', labelKey: 'settings', permission: 'admin.settings' },
    ],
  },
];
