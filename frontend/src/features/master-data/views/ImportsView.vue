<script setup lang="ts">
import StaticScreen from '@/shared/components/StaticScreen.vue';
import { imports } from '@/shared/static/fixtures';
</script>

<template>
  <StaticScreen
    title="Imports"
    context="Load many records from CSV or Excel. Import in order: accounts → service points → meters → installations. Partial success lists row, field and reason."
  >
    <template #actions>
      <button type="button" class="btn" disabled>Download template</button>
      <button type="button" class="btn pri" disabled>Import file</button>
    </template>
    <div class="card" style="margin-bottom: 16px">
      <h3>New import</h3>
      <div class="fgrid">
        <label class="fld">Type
          <select disabled>
            <option>Accounts</option>
            <option>Service points</option>
            <option>Meters</option>
            <option>Installations</option>
          </select>
        </label>
        <label class="fld">File
          <input type="file" disabled accept=".csv,.xlsx" />
        </label>
      </div>
    </div>
    <div class="scroll">
      <table>
        <thead>
          <tr><th>Job</th><th>Type</th><th>File</th><th>When</th><th class="n">Succeeded</th><th class="n">Failed</th><th>Status</th></tr>
        </thead>
        <tbody>
          <tr v-for="j in imports" :key="j.id" class="click">
            <td class="mono">{{ j.id }}</td>
            <td>{{ j.type }}</td>
            <td class="mono">{{ j.file }}</td>
            <td class="nw">{{ j.when }}</td>
            <td class="n">{{ j.ok }}</td>
            <td class="n">{{ j.fail }}</td>
            <td><span class="chip" :class="j.st === 'Succeeded' ? 'ok' : 'warn'">{{ j.st }}</span></td>
          </tr>
        </tbody>
      </table>
    </div>
  </StaticScreen>
</template>
