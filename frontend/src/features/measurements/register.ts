import { defineAsyncComponent } from 'vue';
import { registerDialog } from '@/shared/dialogs/dialogs';

/** Measurement data dialogs (prototype measurement editor, exception work panel, IMD and message dialogs). */
export function registerMeasurementDialogs(): void {
  registerDialog('measurement', defineAsyncComponent(() => import('./MeasurementDialog.vue')));
  registerDialog('exception', defineAsyncComponent(() => import('@/features/exceptions/ExceptionDialog.vue')));
  registerDialog('imd', defineAsyncComponent(() => import('@/features/ingestion/ImdDialog.vue')));
  registerDialog('message', defineAsyncComponent(() => import('@/features/ingestion/MessageDialog.vue')));
}
