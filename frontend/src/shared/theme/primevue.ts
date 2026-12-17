import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';

/** Advansys Light PrimeVue preset (decision 19): primary scale built on royal #2050F0 down to navy #092055. */
export const AdvansysPreset = definePreset(Aura, {
  semantic: {
    primary: {
      50: '#eef2fe',
      100: '#d9e2fd',
      200: '#b3c5fb',
      300: '#8aa6f8',
      400: '#5579f4',
      500: '#2050f0',
      600: '#1a42cc',
      700: '#1535a6',
      800: '#10287f',
      900: '#092055',
      950: '#06153a',
    },
  },
});

export const primeVueOptions = {
  theme: {
    preset: AdvansysPreset,
    // Layered, so the application stylesheet (tokens.css / prototype.css, unlayered) always wins over component defaults.
    options: { darkModeSelector: 'system', cssLayer: { name: 'primevue', order: 'primevue' } },
  },
  ripple: false,
};
