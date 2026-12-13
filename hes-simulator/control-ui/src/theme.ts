import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';

// Advansys Light: navy #092055, royal #2050F0, cyan #00C0E0, neutral #EFEFEF.
export const colors = {
  navy: '#092055',
  royal: '#2050F0',
  cyan: '#00C0E0',
  neutral: '#EFEFEF',
};

export const AdvansysLight = definePreset(Aura, {
  semantic: {
    primary: {
      50: '#eef2fe',
      100: '#d9e2fd',
      200: '#b3c5fb',
      300: '#8aa6f8',
      400: '#5579f4',
      500: '#2050F0',
      600: '#1a42cc',
      700: '#1535a6',
      800: '#10287f',
      900: '#092055',
      950: '#06153a',
    },
  },
});
