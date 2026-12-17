/**
 * Permission codes of this build (mdm.app_permission; backend `Perm` in Application/Common/Abstractions.cs).
 * Role grants are PROPOSED (Q-04) and admin-editable, so the UI never infers access from role names: the effective
 * codes come from /auth/me. The backend's 403 remains authoritative.
 */
export const PERMISSIONS = [
  'md.view',
  'md.edit',
  'inst.edit',
  'import.run',
  'sync.write',
  'ing.view',
  'ing.reprocess',
  'meas.view',
  'meas.edit',
  'exc.view',
  'exc.work',
  'exc.assign',
  'vee.view',
  'vee.config',
  'event.view',
  'event.ack',
  'cmd.view',
  'cmd.request',
  'cmd.approve',
  'usage.view',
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
