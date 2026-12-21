import { computed, onUnmounted, reactive, ref, shallowRef, watch, type Ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ApiError } from '@/shared/api/errors';
import type { Paged } from '@/shared/api/types';

export const DEFAULT_PAGE_SIZE = 25;
export const PAGE_SIZE_KEY = 'mdms.pageSize';
export const PAGE_SIZES = [10, 25, 50, 100] as const;

/** Rows per page chosen in Settings (stored in this browser); falls back to 25. */
export function preferredPageSize(): number {
  try {
    const n = Number(localStorage.getItem(PAGE_SIZE_KEY));
    return (PAGE_SIZES as readonly number[]).includes(n) ? n : DEFAULT_PAGE_SIZE;
  } catch {
    return DEFAULT_PAGE_SIZE;
  }
}

/**
 * Server-paged list with filters kept in the URL query (shareable, back-button friendly). Text filter `q` is debounced.
 * `filters` holds string values; empty strings are omitted from the request and the URL.
 */
export function usePagedList<T, F extends Record<string, string>>(
  loader: (query: F & { page: number; size: number }, signal: AbortSignal) => Promise<Paged<T>>,
  defaults: F,
) {
  const route = useRoute();
  const router = useRouter();
  const read = (k: string, d: string) => (typeof route.query[k] === 'string' ? (route.query[k] as string) : d);
  const filters = reactive({ ...defaults }) as F;
  for (const k of Object.keys(defaults)) (filters as Record<string, string>)[k] = read(k, defaults[k]!);
  const page = ref(Number(read('page', '1')) || 1);
  const defaultSize = preferredPageSize();
  const size = ref(Number(read('size', String(defaultSize))) || defaultSize);
  const data = shallowRef<Paged<T> | null>(null);
  const loading = ref(false);
  const error = ref<ApiError | null>(null) as Ref<ApiError | null>;
  let controller: AbortController | undefined;
  let debounce: ReturnType<typeof setTimeout> | undefined;

  const rows = computed(() => data.value?.items ?? []);
  const total = computed(() => data.value?.total ?? 0);
  const pages = computed(() => Math.max(1, Math.ceil(total.value / size.value)));

  async function load(): Promise<void> {
    controller?.abort();
    const mine = new AbortController();
    controller = mine;
    loading.value = true;
    error.value = null;
    const query = { ...(filters as F), page: page.value, size: size.value };
    for (const k of Object.keys(query)) if ((query as Record<string, unknown>)[k] === '') delete (query as Record<string, unknown>)[k];
    try {
      const r = await loader(query as F & { page: number; size: number }, mine.signal);
      if (controller === mine) data.value = r;
    } catch (e) {
      if (controller === mine && !(e instanceof ApiError && e.kind === 'aborted')) {
        error.value = e instanceof ApiError ? e : new ApiError({ kind: 'unknown', message: String(e), status: 0 });
      }
    } finally {
      if (controller === mine) loading.value = false;
    }
  }

  function syncUrl(): void {
    const q: Record<string, string> = {};
    for (const [k, v] of Object.entries(filters)) if (v && v !== defaults[k]) q[k] = v as string;
    if (page.value > 1) q.page = String(page.value);
    if (size.value !== defaultSize) q.size = String(size.value);
    void router.replace({ query: q });
  }

  watch(
    () => ({ ...filters }),
    (now, before) => {
      page.value = 1;
      if (debounce) clearTimeout(debounce);
      const delay = before && now.q !== before.q ? 300 : 0;
      debounce = setTimeout(() => {
        syncUrl();
        void load();
      }, delay);
    },
  );

  function go(p: number): void {
    page.value = Math.min(Math.max(1, p), pages.value);
    syncUrl();
    void load();
  }

  onUnmounted(() => {
    controller?.abort();
    if (debounce) clearTimeout(debounce);
  });
  void load();

  return { filters, page, size, rows, total, pages, loading, error, data, load, go };
}
