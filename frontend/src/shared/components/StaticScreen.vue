<script setup lang="ts">
defineProps<{
  title: string;
  context?: string;
  reqs?: string[];
}>();
</script>

<template>
  <header class="ph">
    <div>
      <h1>{{ title }}</h1>
      <p v-if="context">{{ context }}</p>
      <span v-if="reqs?.length" class="reqs">
        <span v-for="id in reqs" :key="id" class="rq">{{ id }}</span>
      </span>
    </div>
    <div v-if="$slots.actions" class="acts">
      <slot name="actions" />
    </div>
  </header>
  <slot />
</template>
