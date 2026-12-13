import type { Router } from 'vue-router';
import { can } from '@/shared/auth/capabilities';
import type { PermissionCode } from '@/shared/auth/permissions';
import { useSessionStore } from '@/features/auth/stores/session';

const SAFE_RETURN = /^\/(?!\/)/;

export function safeReturnPath(path: unknown): string {
  if (typeof path !== 'string' || !SAFE_RETURN.test(path) || path.startsWith('//')) {
    return '/dashboard';
  }
  return path;
}

export function installGuards(router: Router): void {
  router.beforeEach((to) => {
    const session = useSessionStore();
    const isPublic = Boolean(to.meta.public);
    const requiresAuth = Boolean(to.meta.requiresAuth) || to.matched.some((r) => r.meta.requiresAuth);

    if (!isPublic && requiresAuth && !session.isAuthenticated) {
      return {
        name: 'sign-in',
        query: { returnUrl: to.fullPath },
      };
    }

    if (to.name === 'sign-in' && session.isAuthenticated) {
      return safeReturnPath(to.query.returnUrl) || '/dashboard';
    }

    const permission = to.meta.permission as PermissionCode | PermissionCode[] | undefined;
    if (permission && !can(session.permissions, permission)) {
      return { name: 'forbidden' };
    }

    return true;
  });
}
