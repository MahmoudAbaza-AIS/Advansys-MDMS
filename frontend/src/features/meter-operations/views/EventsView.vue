<script setup lang="ts">
import StaticScreen from '@/shared/components/StaticScreen.vue';
import { events } from '@/shared/static/fixtures';
</script>

<template>
  <StaticScreen
    title="Device events"
    context="Events reported by the HES (or simulator). Occurrence time vs receipt time; bulk acknowledgement where permitted."
  >
    <template #actions>
      <button type="button" class="btn pri" disabled>Acknowledge selected</button>
    </template>
    <div class="filters">
      <input type="search" placeholder="Meter or event code" />
      <select aria-label="Severity"><option>All severities</option></select>
      <select aria-label="Acknowledged"><option>All</option><option>Unacknowledged</option></select>
    </div>
    <div class="scroll">
      <table>
        <thead>
          <tr><th>Event</th><th>Meter</th><th>Code</th><th>Severity</th><th>Occurred</th><th>Received</th><th>Ack</th></tr>
        </thead>
        <tbody>
          <tr v-for="e in events" :key="e.id" class="click">
            <td class="mono">{{ e.id }}</td>
            <td class="bidi-isolate">{{ e.meter }}</td>
            <td class="mono">{{ e.code }}</td>
            <td><span class="chip" :class="e.sev === 'Critical' ? 'bad' : e.sev === 'Warning' ? 'warn' : 'info'">{{ e.sev }}</span></td>
            <td class="nw">{{ e.occurred }}</td>
            <td class="nw">{{ e.received }}</td>
            <td>{{ e.ack }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </StaticScreen>
</template>
