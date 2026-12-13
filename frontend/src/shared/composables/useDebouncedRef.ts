import { customRef } from 'vue';

export function useDebouncedRef<T>(initial: T, delayMs = 300) {
  let value = initial;
  let timer: ReturnType<typeof setTimeout> | undefined;
  return customRef<T>((track, trigger) => ({
    get() {
      track();
      return value;
    },
    set(next) {
      value = next;
      if (timer) clearTimeout(timer);
      timer = setTimeout(() => trigger(), delayMs);
    },
  }));
}
