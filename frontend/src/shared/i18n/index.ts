import { createI18n } from 'vue-i18n';
import ar from './locales/ar.json';
import en from './locales/en.json';
import es from './locales/es.json';
import fr from './locales/fr.json';
import ur from './locales/ur.json';
import zhHans from './locales/zh-Hans.json';

export const LOCALE_CODES = ['en', 'ar', 'fr', 'zh-Hans', 'es', 'ur'] as const;
export type LocaleCode = (typeof LOCALE_CODES)[number];

export const RTL_LOCALES: ReadonlySet<string> = new Set(['ar', 'ur']);

export const LOCALE_LABELS: Record<LocaleCode, string> = {
  en: 'English',
  ar: 'العربية',
  fr: 'Français',
  'zh-Hans': '简体中文',
  es: 'Español',
  ur: 'اردو',
};

const messages = {
  en,
  ar,
  fr,
  'zh-Hans': zhHans,
  es,
  ur,
};

export const i18n = createI18n({
  legacy: false,
  locale: 'en',
  fallbackLocale: 'en',
  messages,
  missingWarn: import.meta.env.DEV,
  fallbackWarn: import.meta.env.DEV,
});

export function isLocaleCode(value: string): value is LocaleCode {
  return (LOCALE_CODES as readonly string[]).includes(value);
}

export function isRtl(locale: string): boolean {
  return RTL_LOCALES.has(locale);
}

export function applyDocumentLocale(locale: string): void {
  const html = document.documentElement;
  html.lang = locale;
  html.dir = isRtl(locale) ? 'rtl' : 'ltr';
}

/** Flatten nested message keys for parity checks. */
export function flattenKeys(obj: unknown, prefix = ''): string[] {
  if (!obj || typeof obj !== 'object') return [];
  const out: string[] = [];
  for (const [k, v] of Object.entries(obj as Record<string, unknown>)) {
    const path = prefix ? `${prefix}.${k}` : k;
    if (v && typeof v === 'object' && !Array.isArray(v)) {
      out.push(...flattenKeys(v, path));
    } else {
      out.push(path);
    }
  }
  return out;
}

export function localeParityReport(): {
  locale: string;
  missing: string[];
  extra: string[];
}[] {
  const base = new Set(flattenKeys(en));
  return LOCALE_CODES.filter((c) => c !== 'en').map((locale) => {
    const keys = new Set(flattenKeys(messages[locale]));
    const missing = [...base].filter((k) => !keys.has(k));
    const extra = [...keys].filter((k) => !base.has(k));
    return { locale, missing, extra };
  });
}
