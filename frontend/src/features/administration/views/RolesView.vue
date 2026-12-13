<script setup lang="ts">
import StaticScreen from '@/shared/components/StaticScreen.vue';
</script>

<template>
  <StaticScreen
    title="Roles"
    context="Editable permission matrix grouped by domain. Built-in roles OPS, DQA, BIL, INT, AUD, ADM cannot be deleted. Grants shown are PROPOSED seed values."
  >
    <template #actions>
      <button type="button" class="btn pri" disabled>New role</button>
      <button type="button" class="btn" disabled>Save</button>
    </template>
    <div class="scroll">
      <table>
        <thead>
          <tr>
            <th>Permission</th>
            <th>OPS</th><th>DQA</th><th>BIL</th><th>INT</th><th>AUD</th><th>ADM</th>
          </tr>
        </thead>
        <tbody>
          <tr><td class="mono">md.edit</td><td>✓</td><td></td><td></td><td></td><td></td><td>✓</td></tr>
          <tr><td class="mono">meas.edit</td><td></td><td>✓</td><td></td><td></td><td></td><td>✓</td></tr>
          <tr><td class="mono">exc.work</td><td></td><td>✓</td><td></td><td></td><td></td><td>✓</td></tr>
          <tr><td class="mono">ing.reprocess</td><td></td><td></td><td></td><td>✓</td><td></td><td>✓</td></tr>
          <tr><td class="mono">usage.run</td><td></td><td></td><td>✓</td><td></td><td></td><td>✓</td></tr>
          <tr><td class="mono">audit.view</td><td></td><td></td><td></td><td></td><td>✓</td><td>✓</td></tr>
          <tr><td class="mono">admin.users</td><td></td><td></td><td></td><td></td><td></td><td>✓</td></tr>
        </tbody>
      </table>
    </div>
  </StaticScreen>
</template>
