import type { Router } from 'vue-router';
import { can } from '@/shared/auth/capabilities';
import type { PermissionCode } from '@/shared/auth/permissions';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { NAV_GROUPS } from './navigation';

const SAFE_RETURN = /^\/(?!\/)/;

export function safeReturnPath(path: unknown): string {
  if (typeof path !== 'string' || !SAFE_RETURN.test(path) || path.startsWith('//')) {
    return '/dashboard';
  }
  return path;
}

/** The view permission of the module a path belongs to (from the sidebar definition). */
export function navPermission(path: string): PermissionCode | PermissionCode[] | undefined {
  for (const g of NAV_GROUPS) {
    for (const item of g.items) {
      if (path === item.to || path.startsWith(`${item.to}/`)) return item.permission;
    }
  }
  return undefined;
}

/** First module the user may open (landing page when the dashboard is not permitted). */
export function firstAllowedPath(permissions: readonly string[]): string {
  for (const g of NAV_GROUPS) {
    for (const item of g.items) {
      if (can(permissions, item.permission)) return item.to;
    }
  }
  return '/profile';
}

export function installGuards(router: Router): void {
  router.beforeEach(async (to) => {
    const session = useSessionStore();
    const isPublic = Boolean(to.meta.public);
    const requiresAuth = Boolean(to.meta.requiresAuth) || to.matched.some((r) => r.meta.requiresAuth);

    if (!isPublic && requiresAuth && !session.isAuthenticated && session.authMode === 'None') {
      try {
        await session.signInDemo(getApi());
      } catch {
        /* falls through to sign-in */
      }
    }

    if (!isPublic && requiresAuth && !session.isAuthenticated) {
      return { name: 'sign-in', query: { returnUrl: to.fullPath } };
    }

    if (to.name === 'sign-in' && session.isAuthenticated) {
      return safeReturnPath(to.query.returnUrl);
    }

    const permission = (to.meta.permission as PermissionCode | PermissionCode[] | undefined) ?? navPermission(to.path);
    if (permission && !can(session.permissions, permission)) {
      if (to.path === '/dashboard') return firstAllowedPath(session.permissions);
      return { name: 'forbidden', query: { from: to.fullPath } };
    }

    return true;
  });
}
