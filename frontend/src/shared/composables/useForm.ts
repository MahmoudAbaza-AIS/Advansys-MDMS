import { reactive, ref } from 'vue';
import { ApiError } from '@/shared/api/errors';
import { useNotify } from '@/shared/ui/notify';

/**
 * Form submission with client checks and server field errors (RFC 9457 `errors`, keys in camelCase).
 * `check` returns field → message for client-side rules; the server stays authoritative.
 */
export function useForm<T extends Record<string, unknown>>(initial: T) {
  const values = reactive({ ...initial }) as T;
  const errors = reactive<Record<string, string>>({});
  const formError = ref<string | null>(null);
  const saving = ref(false);
  const notify = useNotify();

  function clear(): void {
    for (const k of Object.keys(errors)) delete errors[k];
    formError.value = null;
  }

  async function submit<R>(check: (v: T) => Record<string, string>, action: (v: T) => Promise<R>, okMessage?: string): Promise<R | null> {
    clear();
    const client = check(values);
    if (Object.keys(client).length > 0) {
      Object.assign(errors, client);
      return null;
    }
    saving.value = true;
    try {
      const r = await action(values);
      if (okMessage) notify.ok(okMessage);
      return r;
    } catch (e) {
      if (e instanceof ApiError && (e.kind === 'validation' || e.kind === 'conflict')) {
        for (const [k, msgs] of Object.entries(e.fieldErrors)) errors[k.charAt(0).toLowerCase() + k.slice(1)] = msgs.join(' ');
        formError.value = e.message;
      } else {
        notify.error(e);
      }
      return null;
    } finally {
      saving.value = false;
    }
  }

  return { values, errors, formError, saving, submit, clear };
}
