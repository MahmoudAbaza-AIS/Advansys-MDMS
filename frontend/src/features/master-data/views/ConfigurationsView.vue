<script setup lang="ts">
import { useI18n } from 'vue-i18n';
import { getApi } from '@/shared/api/createApi';
import AsyncState from '@/shared/components/AsyncState.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { formatNumber } from '@/shared/formatting/format';

/** Prototype Configurations (index.html 617-620) on GET /configs (with meter and component counts). */
const { t, locale } = useI18n();
const res = useAsync((s) => getApi().listConfigs(s));
</script>

<template>
  <PageHeader :title="t('cfg.title')" :context="t('cfg.subtitle')" />
  <AsyncState v-if="res.loading.value && !res.data.value" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <div v-else class="grid g2">
    <section v-for="c in res.data.value ?? []" :key="c.id" class="card" :data-testid="`cfg-${c.code}`">
      <h3>
        {{ c.code }} — {{ c.name }}
        <span class="chip" :class="c.serviceType === 'E' ? 'el' : 'wa'">{{ t(`service.${c.serviceType}`) }}</span>
      </h3>
      <p class="sm mut">{{ t('cfg.meters', { n: formatNumber(c.meterCount, locale) }) }} · {{ t('cfg.components', { n: formatNumber(c.componentCount, locale) }) }}</p>
      <div class="scroll">
        <table>
          <thead><tr><th>{{ t('cfg.columns.channel') }}</th><th>{{ t('cfg.columns.type') }}</th><th>{{ t('cfg.columns.uom') }}</th><th>{{ t('cfg.columns.kind') }}</th><th>{{ t('cfg.columns.interval') }}</th><th>{{ t('cfg.columns.dialMax') }}</th></tr></thead>
          <tbody>
            <tr v-for="ch in c.channels" :key="ch.id">
              <td class="mono">{{ ch.channelCode }}</td><td>{{ ch.measurementType }}</td><td>{{ ch.uomCode }}</td><td>{{ t(`cfg.kind.${ch.channelKind}`) }}</td>
              <td>{{ ch.intervalMinutes ? t('cfg.minutes', { n: ch.intervalMinutes }) : '' }}</td><td>{{ ch.dialMax !== null ? formatNumber(ch.dialMax, locale, 3) : '' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  </div>
  <p class="note" style="margin-top: 14px">{{ t('cfg.note') }}</p>
</template>
