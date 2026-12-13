<script setup lang="ts">
import { computed } from 'vue';

const props = defineProps<{
  status: string;
  label: string;
}>();

const chipClass = computed(() => {
  const s = props.status.toLowerCase();
  if (s === 'valid') return 'ok';
  if (s === 'held') return 'warn';
  if (s === 'failed') return 'bad';
  if (s === 'duplicate') return 'mut';
  return 'info';
});
</script>

<template>
  <span class="chip" :class="chipClass">{{ label }}</span>
</template>
