<script setup lang="ts">
defineProps<{ label: string; error?: string; hint?: string; full?: boolean; required?: boolean }>();
</script>

<template>
  <label class="fld" :class="{ full, 'has-error': !!error }">
    <span>{{ label }}<span v-if="required" class="bad-t" aria-hidden="true"> *</span></span>
    <slot />
    <small v-if="error" class="bad-t" role="alert">{{ error }}</small>
    <small v-else-if="hint" class="mut">{{ hint }}</small>
  </label>
</template>
