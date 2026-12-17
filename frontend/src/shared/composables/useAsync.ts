import { onUnmounted, ref, shallowRef, type Ref, type ShallowRef } from 'vue';
import { ApiError } from '@/shared/api/errors';

export interface AsyncResource<T> {
  data: ShallowRef<T | null>;
  error: Ref<ApiError | null>;
  loading: Ref<boolean>;
  /** Runs the loader; a newer call aborts the previous one. Resolves to the data (or null on error). */
  load: () => Promise<T | null>;
}

/** Loads data with an AbortController per call; errors become ApiError (never thrown into the template). */
export function useAsync<T>(loader: (signal: AbortSignal) => Promise<T>, options: { immediate?: boolean } = {}): AsyncResource<T> {
  const data = shallowRef<T | null>(null);
  const error = ref<ApiError | null>(null) as Ref<ApiError | null>;
  const loading = ref(false);
  let controller: AbortController | undefined;

  async function load(): Promise<T | null> {
    controller?.abort();
    const mine = new AbortController();
    controller = mine;
    loading.value = true;
    error.value = null;
    try {
      const result = await loader(mine.signal);
      if (controller === mine) data.value = result;
      return result;
    } catch (e) {
      if (controller !== mine) return null;
      const err = e instanceof ApiError ? e : new ApiError({ kind: 'unknown', message: String(e), status: 0 });
      if (err.kind !== 'aborted') error.value = err;
      return null;
    } finally {
      if (controller === mine) loading.value = false;
    }
  }

  onUnmounted(() => controller?.abort());
  if (options.immediate !== false) void load();
  return { data, error, loading, load };
}

/** Polls `load` every `ms` while `active()` is true (dashboard and shell badges). */
export function usePolling(load: () => unknown, ms: number, active: () => boolean = () => true): void {
  const timer = setInterval(() => {
    if (active() && document.visibilityState !== 'hidden') void load();
  }, ms);
  onUnmounted(() => clearInterval(timer));
}
