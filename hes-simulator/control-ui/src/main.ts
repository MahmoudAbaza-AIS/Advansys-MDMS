import { createApp } from 'vue';
import PrimeVue from 'primevue/config';
import ToastService from 'primevue/toastservice';
import '@fontsource/manrope/400.css';
import '@fontsource/manrope/600.css';
import '@fontsource/manrope/700.css';
import 'primeicons/primeicons.css';
import './style.css';
import App from './App.vue';
import { AdvansysLight } from './theme';

createApp(App)
  .use(PrimeVue, { theme: { preset: AdvansysLight, options: { darkModeSelector: false } } })
  .use(ToastService)
  .mount('#app');
