import type { App } from 'vue';
import { createPinia } from 'pinia';
import PrimeVue from 'primevue/config';
import { i18n } from '@/shared/i18n';
import { createAppRouter } from '@/router';

export function installPlugins(app: App) {
  const pinia = createPinia();
  const router = createAppRouter();

  app.use(pinia);
  app.use(router);
  app.use(i18n);
  // Unstyled PrimeVue — visual system comes from index.html prototype CSS, not Aura.
  app.use(PrimeVue, { unstyled: true });

  return { router, pinia };
}
