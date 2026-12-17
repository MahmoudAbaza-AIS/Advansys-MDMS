import { defineStore } from 'pinia';
import { computed, markRaw, ref, type Component } from 'vue';

/**
 * Dialog stack (prototype openM/closeM/back): detail dialogs open on top of each other; Back pops one level,
 * Escape / ✕ / backdrop close the whole stack. Detail views register themselves by kind.
 */
export interface DialogEntry {
  kind: string;
  key: string;
  title?: string;
}

const registry = new Map<string, Component>();

/** Registers the component that renders a dialog kind (props: `entryKey: string`). */
export function registerDialog(kind: string, component: Component): void {
  registry.set(kind, markRaw(component));
}

export function dialogComponent(kind: string): Component | undefined {
  return registry.get(kind);
}

export function hasDialog(kind: string): boolean {
  return registry.has(kind);
}

export const useDialogs = defineStore('dialogs', () => {
  const stack = ref<DialogEntry[]>([]);
  const top = computed(() => stack.value[stack.value.length - 1] ?? null);
  const canGoBack = computed(() => stack.value.length > 1);

  function open(kind: string, key: string, title?: string): void {
    stack.value = [...stack.value, { kind, key, title }];
  }

  function back(): void {
    stack.value = stack.value.slice(0, -1);
  }

  function closeAll(): void {
    stack.value = [];
  }

  function setTitle(title: string): void {
    const t = top.value;
    if (t) stack.value = [...stack.value.slice(0, -1), { ...t, title }];
  }

  return { stack, top, canGoBack, open, back, closeAll, setTitle };
});
