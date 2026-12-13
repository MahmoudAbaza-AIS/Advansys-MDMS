import type { PermissionCode } from '@/shared/auth/permissions';

export interface RouteMetaAuth {
  public?: boolean;
  requiresAuth?: boolean;
  permission?: PermissionCode | PermissionCode[];
  titleKey?: string;
}
