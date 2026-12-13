<script setup lang="ts">
import PageHeader from '@/shared/components/PageHeader.vue';
import { configurations } from '@/shared/static/fixtures';
</script>

<template>
  <PageHeader
    title="Device configurations"
    context="Each configuration defines the measuring components (channels) a meter carries. Every meter gets one measuring component per channel."
    :reqs="['FR-MDM-002', '5.1 Device Configuration', '5.1 Measuring Component']"
  />

  <div class="grid g3">
    <div v-for="c in configurations" :key="c.id" class="card">
      <h3>{{ c.name }}</h3>
      <div class="facts">
        <div>ID<b class="mono">{{ c.id }}</b></div>
        <div>
          Service
          <b>
            <span class="svc" :class="c.svc === 'E' ? 'e' : 'w'">
              {{ c.svc === 'E' ? 'Electricity' : 'Water' }}
            </span>
          </b>
        </div>
        <div>Meters<b>{{ c.meters }}</b></div>
        <div>Measuring components<b>{{ c.meters * c.channels.length }}</b></div>
      </div>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th>Channel</th>
              <th>Measurement</th>
              <th>UOM</th>
              <th>Type</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="ch in c.channels" :key="ch.code">
              <td class="mono">{{ ch.code }}</td>
              <td>{{ ch.mt }}</td>
              <td>{{ ch.uom }}</td>
              <td>{{ ch.type }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </div>

  <p class="note" style="margin-top: 16px">
    Measuring component ID = meter ID + "." + channel code, for example
    <span class="mono">EM100001.KWH15</span>. Register dial maximum: electricity 999999.9 kWh, water
    99999.999 m³ (used by the rollover rule).
  </p>
</template>
