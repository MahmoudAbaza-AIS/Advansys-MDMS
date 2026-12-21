import { createApp } from 'vue';
import App from './App.vue';
import { installPlugins } from './app/plugins';
import { configureApiSession, getApi } from './shared/api/createApi';
import { useSessionStore } from './features/auth/stores/session';
import { applyDocumentLocale } from './shared/i18n';
import { registerMasterDataDialogs } from './features/master-data/register';
import { registerMeasurementDialogs } from './features/measurements/register';
import { registerDownstreamDialogs } from './features/usage/register';
import '@fontsource/manrope/400.css';
import '@fontsource/manrope/500.css';
import '@fontsource/manrope/600.css';
import '@fontsource/manrope/700.css';
import 'primeicons/primeicons.css';
import './shared/theme/app.css';

async function bootstrap(): Promise<void> {
  registerMasterDataDialogs();
  registerMeasurementDialogs();
  registerDownstreamDialogs();
  const app = createApp(App);
  const { router } = installPlugins(app);

  const session = useSessionStore();
  session.hydrateLocalePreference();
  applyDocumentLocale(session.locale);

  configureApiSession({
    getAccessToken: () => session.accessToken,
    onUnauthorized: () => {
      session.clearSession();
      void router.push({ name: 'sign-in', query: { returnUrl: router.currentRoute.value.fullPath } });
    },
  });

  try {
    await session.loadAuthConfig(getApi());
  } catch {
    /* Auth config unavailable — sign-in view surfaces mode when known */
  }

  session.bootstrapped = true;
  app.mount('#app');
}

void bootstrap();
