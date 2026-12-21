import { defineAsyncComponent } from 'vue';
import { registerDialog } from '@/shared/dialogs/dialogs';

/** Downstream dialogs: usage transaction and the IF-03 master-data sync. */
export function registerDownstreamDialogs(): void {
  registerDialog('usage', defineAsyncComponent(() => import('./UsageDialog.vue')));
  registerDialog('sync', defineAsyncComponent(() => import('@/features/operations/SyncDialog.vue')));
  registerDialog('user-form', defineAsyncComponent(() => import('@/features/administration/UserForm.vue')));
  registerDialog('role-form', defineAsyncComponent(() => import('@/features/administration/RoleForm.vue')));
  registerDialog('audit-entry', defineAsyncComponent(() => import('@/features/audit/AuditEntryDialog.vue')));
}
