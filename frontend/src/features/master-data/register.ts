import { defineAsyncComponent } from 'vue';
import { registerDialog } from '@/shared/dialogs/dialogs';

/** Master data detail dialogs and forms on the dialog stack (prototype openM). */
export function registerMasterDataDialogs(): void {
  registerDialog('meter', defineAsyncComponent(() => import('./dialogs/MeterDialog.vue')));
  registerDialog('service-point', defineAsyncComponent(() => import('./dialogs/ServicePointDialog.vue')));
  registerDialog('meter-form', defineAsyncComponent(() => import('./forms/MeterForm.vue')));
  registerDialog('sp-form', defineAsyncComponent(() => import('./forms/ServicePointForm.vue')));
  registerDialog('install-form', defineAsyncComponent(() => import('./forms/InstallForm.vue')));
  registerDialog('account-form', defineAsyncComponent(() => import('./forms/AccountForm.vue')));
}
