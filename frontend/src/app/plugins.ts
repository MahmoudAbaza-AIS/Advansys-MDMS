import type { App } from 'vue';
import { createPinia } from 'pinia';
import PrimeVue from 'primevue/config';
import ToastService from 'primevue/toastservice';
import ConfirmationService from 'primevue/confirmationservice';
import { i18n } from '@/shared/i18n';
import { createAppRouter } from '@/router';
import { primeVueOptions } from '@/shared/theme/primevue';

export function installPlugins(app: App) {
  const pinia = createPinia();
  const router = createAppRouter();

  app.use(pinia);
  app.use(router);
  app.use(i18n);
  app.use(PrimeVue, primeVueOptions);
  app.use(ToastService);
  app.use(ConfirmationService);

  return { router, pinia };
}
