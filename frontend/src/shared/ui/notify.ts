import { useToast } from 'primevue/usetoast';
import { useI18n } from 'vue-i18n';
import { ApiError } from '@/shared/api/errors';

/** Toasts (prototype toast()): success/info/warn/error. API errors show the translated kind and the reference id. */
export function useNotify() {
  const toast = useToast();
  const { t } = useI18n();
  const life = 4500;
  return {
    ok: (summary: string, detail?: string) => toast.add({ severity: 'success', summary, detail, life }),
    info: (summary: string, detail?: string) => toast.add({ severity: 'info', summary, detail, life }),
    warn: (summary: string, detail?: string) => toast.add({ severity: 'warn', summary, detail, life: life * 2 }),
    error: (e: unknown, summary?: string) => {
      const err = e instanceof ApiError ? e : null;
      const detail = err
        ? [err.kind === 'validation' || err.kind === 'conflict' ? err.message : t(`errors.${err.kind}`), err.correlationId ? t('errors.correlation', { id: err.correlationId }) : '']
            .filter(Boolean)
            .join(' · ')
        : String(e);
      toast.add({ severity: 'error', summary: summary ?? t('errors.unknown'), detail, life: life * 2 });
    },
  };
}
