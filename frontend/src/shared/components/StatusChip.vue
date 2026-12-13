<script setup lang="ts">
import { computed } from 'vue';

const props = defineProps<{
  status: string;
  kind?: 'status' | 'severity';
}>();

/** Matches index.html `stC` / `sevC` chip classes. */
const tone = computed(() => {
  if (props.kind === 'severity') {
    return props.status === 'Error' ? 'bad' : 'warn';
  }
  const map: Record<string, string> = {
    Active: 'ok',
    'In Stock': 'mut',
    Removed: 'mut',
    Faulty: 'bad',
    Final: 'ok',
    Valid: 'ok',
    Pending: 'warn',
    Held: 'warn',
    Rejected: 'bad',
    Error: 'bad',
    Failed: 'bad',
    Duplicate: 'mut',
    'Duplicate content': 'mut',
    Received: 'mut',
    Accepted: 'ok',
    Delivered: 'ok',
    Calculated: 'info',
    Queued: 'info',
    Open: 'bad',
    Assigned: 'warn',
    'In Progress': 'info',
    Resolved: 'ok',
    Waived: 'mut',
    Closed: 'mut',
    'Pending install': 'warn',
    Warning: 'warn',
    'Not received': 'mut',
    Running: 'ok',
    Stopped: 'mut',
    Current: 'ok',
    Missing: 'bad',
    'Signed in': 'ok',
    TBD: 'warn',
  };
  return map[props.status] ?? '';
});
</script>

<template>
  <span class="chip" :class="tone">{{ status }}</span>
</template>
