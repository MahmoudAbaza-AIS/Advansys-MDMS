<script setup lang="ts">
withDefaults(
  defineProps<{
    label: string;
    value: string;
    hint?: string;
    to?: string;
    tone?: 'r' | 'e' | 'w' | 'ok' | '';
  }>(),
  { tone: '', hint: undefined, to: undefined },
);
</script>

<template>
  <RouterLink v-if="to" class="kpi" :class="tone" :to="to">
    <div class="l">{{ label }}</div>
    <div class="v">{{ value }}</div>
    <div v-if="hint" class="s">{{ hint }}</div>
  </RouterLink>
  <div v-else class="kpi" :class="tone" role="group" :aria-label="label">
    <div class="l">{{ label }}</div>
    <div class="v">{{ value }}</div>
    <div v-if="hint" class="s">{{ hint }}</div>
  </div>
</template>
