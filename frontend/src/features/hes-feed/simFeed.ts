import { defineStore } from 'pinia';
import { computed, ref, shallowRef } from 'vue';
import { getSimApi } from '@/shared/api/createApi';
import type { SimMessage, SimSettings, SimStatus } from '@/shared/api/types';
import { useSessionStore } from '@/features/auth/stores/session';

/**
 * HES feed state shared by the header pill, the dashboard feed panel and the ingestion live-feed tab (prototype feed card).
 * Controls need `ing.reprocess` (PROPOSED mapping of the prototype's ing.run, Q-04). The simulator is a demo/test tool:
 * when VITE_SIM_BASE_URL is not set the controls are hidden.
 */
export const FEED_PERMISSION = 'ing.reprocess';

export const useSimFeed = defineStore('simFeed', () => {
  const api = getSimApi();
  const status = shallowRef<SimStatus | null>(null);
  const messages = shallowRef<SimMessage[]>([]);
  const error = ref<string | null>(null);
  const busy = ref(false);
  let timer: ReturnType<typeof setInterval> | undefined;
  let users = 0;

  const enabled = computed(() => api.enabled);
  const running = computed(() => status.value?.feed.running ?? false);
  const settings = computed<SimSettings | null>(() => status.value?.settings ?? null);
  const canControl = computed(() => useSessionStore().hasCapability(FEED_PERMISSION));

  async function refresh(withMessages = false): Promise<void> {
    if (!api.enabled) return;
    try {
      status.value = await api.status();
      if (withMessages) messages.value = (await api.messages()).slice(0, 40);
      error.value = null;
    } catch (e) {
      error.value = e instanceof Error ? e.message : String(e);
    }
  }

  /** Starts polling for a consumer; polling stops when the last consumer releases it. */
  function attach(withMessages = false): () => void {
    users += 1;
    void refresh(withMessages);
    if (!timer) timer = setInterval(() => void refresh(withMessages || running.value), 5_000);
    return () => {
      users -= 1;
      if (users <= 0 && timer) {
        clearInterval(timer);
        timer = undefined;
        users = 0;
      }
    };
  }

  async function act<T>(fn: () => Promise<T>): Promise<T> {
    busy.value = true;
    try {
      const r = await fn();
      await refresh(true);
      return r;
    } finally {
      busy.value = false;
    }
  }

  return {
    status,
    messages,
    error,
    busy,
    enabled,
    running,
    settings,
    canControl,
    refresh,
    attach,
    toggle: () => act(() => (running.value ? api.stop() : api.start())),
    save: (patch: Partial<SimSettings>) => act(() => api.updateSettings(patch)),
    send: (count: number) => act(() => api.send(count)),
    collect: (date: string) => act(() => api.backfill({ from: date, to: date })),
  };
});
