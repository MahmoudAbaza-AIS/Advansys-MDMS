<script setup lang="ts">
defineProps<{
  kind: 'loading' | 'empty' | 'noMatches' | 'error';
  message: string;
  correlationId?: string | null;
  retryLabel?: string;
}>();

defineEmits<{
  retry: [];
}>();
</script>

<template>
  <div
    class="async-state"
    :class="{ 'async-state--error': kind === 'error' }"
    role="status"
    :aria-live="kind === 'loading' ? 'polite' : 'assertive'"
  >
    <p>{{ message }}</p>
    <p v-if="correlationId" class="bidi-isolate">{{ correlationId }}</p>
    <button
      v-if="kind === 'error' && retryLabel"
      type="button"
      class="btn pri"
      @click="$emit('retry')"
    >
      {{ retryLabel }}
    </button>
  </div>
</template>
