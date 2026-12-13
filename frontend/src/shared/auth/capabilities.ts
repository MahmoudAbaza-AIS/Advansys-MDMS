import type { PermissionCode } from './permissions';

/** Single capability check used by routes, navigation, and action wrappers. Backend 403 remains authoritative. */
export function can(
  permissions: readonly string[] | undefined | null,
  required: PermissionCode | PermissionCode[] | undefined,
): boolean {
  if (!required) {
    return true;
  }
  if (!permissions || permissions.length === 0) {
    return false;
  }
  const need = Array.isArray(required) ? required : [required];
  const set = new Set(permissions);
  return need.every((p) => set.has(p));
}

export function canAny(
  permissions: readonly string[] | undefined | null,
  required: PermissionCode[],
): boolean {
  if (required.length === 0) {
    return true;
  }
  if (!permissions || permissions.length === 0) {
    return false;
  }
  const set = new Set(permissions);
  return required.some((p) => set.has(p));
}
