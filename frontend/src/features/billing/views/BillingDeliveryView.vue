<script setup lang="ts">
import StaticScreen from '@/shared/components/StaticScreen.vue';
import { billing } from '@/shared/static/fixtures';
</script>

<template>
  <StaticScreen
    title="Billing delivery"
    context="Outbox entries for usage deliveries. Retry only eligible failures. Sample data against mock billing — credentials and payloads are not shown."
  >
    <template #actions>
      <button type="button" class="btn pri" disabled>Retry selected</button>
    </template>
    <div class="filters">
      <select aria-label="Status"><option>All statuses</option><option>Failed</option><option>Queued</option></select>
      <input type="search" placeholder="External reference or SP" />
    </div>
    <div class="scroll">
      <table>
        <thead>
          <tr>
            <th>Outbox</th><th>Service point</th><th>Usage version</th><th>Status</th>
            <th class="n">Attempts</th><th>Last error</th><th>Next retry</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="b in billing" :key="b.id" class="click">
            <td class="mono">{{ b.id }}</td>
            <td class="bidi-isolate">{{ b.sp }}</td>
            <td class="mono">{{ b.usageVer }}</td>
            <td><span class="chip" :class="b.st === 'Delivered' ? 'ok' : b.st === 'Failed' ? 'bad' : 'info'">{{ b.st }}</span></td>
            <td class="n">{{ b.attempts }}</td>
            <td class="sm">{{ b.lastError }}</td>
            <td class="nw">{{ b.nextRetry }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </StaticScreen>
</template>
