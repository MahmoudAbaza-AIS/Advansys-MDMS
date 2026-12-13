import { createApp } from 'vue';
import App from './App.vue';
import { installPlugins } from './app/plugins';
import { configureApiSession, getApi } from './shared/api/createApi';
import { useSessionStore } from './features/auth/stores/session';
import { applyDocumentLocale } from './shared/i18n';
import '@fontsource/inter/400.css';
import '@fontsource/inter/500.css';
import '@fontsource/inter/600.css';
import '@fontsource/inter/700.css';
import '@fontsource/source-serif-4/600.css';
import 'primeicons/primeicons.css';
import './shared/theme/app.css';

async function bootstrap(): Promise<void> {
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
