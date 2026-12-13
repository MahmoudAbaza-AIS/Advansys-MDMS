<script setup lang="ts">
import StaticScreen from '@/shared/components/StaticScreen.vue';
import { accounts } from '@/shared/static/fixtures';
</script>

<template>
  <StaticScreen
    title="Accounts"
    context="Customer accounts linked to service points. Contact fields are masked when your role lacks pii.view."
  >
    <template #actions>
      <button type="button" class="btn pri" disabled>New account</button>
    </template>
    <div class="filters">
      <input type="search" placeholder="Account number or name" />
      <select aria-label="Class"><option>All classes</option><option>Residential</option><option>Commercial</option></select>
    </div>
    <div class="scroll">
      <table>
        <thead>
          <tr><th>Account</th><th>Customer</th><th>Class</th><th>Phone</th><th>E-mail</th></tr>
        </thead>
        <tbody>
          <tr v-for="a in accounts" :key="a.id" class="click">
            <td class="mono nw bidi-isolate">{{ a.id }}</td>
            <td>{{ a.name }}</td>
            <td>{{ a.cls }}</td>
            <td class="mono">{{ a.phone }}</td>
            <td class="mono">{{ a.email }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </StaticScreen>
</template>
