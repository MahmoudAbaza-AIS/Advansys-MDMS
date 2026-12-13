<script setup lang="ts">
import StaticScreen from '@/shared/components/StaticScreen.vue';
import { commands } from '@/shared/static/fixtures';
</script>

<template>
  <StaticScreen
    title="Remote commands"
    context="Simulated Read now, Synchronise clock, Disconnect and Reconnect. Requester cannot approve their own command. Fixtures only — no real meter control."
  >
    <template #actions>
      <button type="button" class="btn pri" disabled>Request command</button>
    </template>
    <div class="filters">
      <input type="search" placeholder="Meter or command ID" />
      <select aria-label="Status"><option>All statuses</option><option>Pending approval</option></select>
      <label class="nw"><input type="checkbox" disabled /> Waiting for my approval</label>
    </div>
    <div class="scroll">
      <table>
        <thead>
          <tr>
            <th>Command</th><th>Requester</th><th>Approver</th><th>Meter</th>
            <th>Type</th><th>Status</th><th>Expiry</th><th>Result</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="c in commands" :key="c.id" class="click">
            <td class="mono">{{ c.id }}</td>
            <td>{{ c.requester }}</td>
            <td>{{ c.approver }}</td>
            <td class="bidi-isolate">{{ c.meter }}</td>
            <td class="mono">{{ c.type }}</td>
            <td><span class="chip" :class="c.st === 'Executed' ? 'ok' : c.st === 'Failed' ? 'bad' : 'warn'">{{ c.st }}</span></td>
            <td class="nw">{{ c.expiry }}</td>
            <td class="sm">{{ c.result }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </StaticScreen>
</template>
