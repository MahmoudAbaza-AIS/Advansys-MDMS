/**
 * Permission codes seeded in mdm.app_permission (this build). Origin of role grants: PROPOSED (Q-04).
 * Do not infer access from role names — effective codes come from the server (or mock session).
 */
export const PERMISSIONS = [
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
] as const;

export type PermissionCode = (typeof PERMISSIONS)[number];

export function isPermissionCode(value: string): value is PermissionCode {
  return (PERMISSIONS as readonly string[]).includes(value);
}
