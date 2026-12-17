<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { DEFECT_TYPES, type DefectType } from '@/shared/api/types';
import { formatDate, formatTime } from '@/shared/formatting/format';
import { useSessionStore } from '@/features/auth/stores/session';
import { useNotify } from '@/shared/ui/notify';
import { useSimFeed } from './simFeed';

/** Prototype feed card: start/stop, rate, send 20, collect all D-1, defect % and per-type toggles, latest messages. */
const props = withDefaults(defineProps<{ showMessages?: boolean }>(), { showMessages: true });

const { t, locale } = useI18n();
const feed = useSimFeed();
const session = useSessionStore();
const notify = useNotify();
const rate = ref(1);
const defectPct = ref(25);
const types = ref<DefectType[]>([...DEFECT_TYPES]);
let detach: (() => void) | undefined;

onMounted(() => (detach = feed.attach(props.showMessages)));
onUnmounted(() => detach?.());

watch(
  () => feed.settings,
  (s) => {
    if (!s) return;
    rate.value = s.ratePerSecond;
    defectPct.value = s.defectPercent;
    types.value = [...s.defectTypes];
  },
  { immediate: true },
);

const disabled = computed(() => !feed.canControl || feed.busy);
const title = computed(() => (feed.canControl ? undefined : t('app.notForRole')));

async function run(fn: () => Promise<unknown>, ok?: () => string): Promise<void> {
  try {
    await fn();
    if (ok) notify.ok(ok());
  } catch (e) {
    notify.error(e);
  }
}

const save = () => run(() => feed.save({ ratePerSecond: rate.value, defectPercent: defectPct.value, defectTypes: types.value }), () => t('dashboard.feed.saved'));
const send = () => run(async () => notify.ok(t('dashboard.feed.sent', { n: await feed.send(20) })));
const collect = () =>
  run(
    () => feed.collect(feed.status?.collectingDate ?? ''),
    () => t('dashboard.feed.collectStarted', { date: formatDate(feed.status?.collectingDate, locale.value) }),
  );
</script>

<template>
  <section class="card feed-panel" :aria-label="t('dashboard.feed.title')">
    <h3>{{ t('dashboard.feed.title') }}</h3>
    <p v-if="!feed.enabled" class="sm mut">{{ t('dashboard.feed.notConfigured') }}</p>
    <template v-else>
      <p class="sm" :class="feed.running ? 'ok-t' : 'mut'" data-testid="feed-state">
        {{
          feed.running
            ? t('dashboard.feed.running', { remaining: feed.status?.feed.remaining ?? 0, planned: feed.status?.feed.planned ?? 0, date: formatDate(feed.status?.collectingDate, locale) })
            : t('dashboard.feed.stopped')
        }}
      </p>
      <p v-if="feed.error" class="sm bad-t">{{ feed.error }}</p>
      <div class="row wrap" style="gap: 8px">
        <button type="button" class="btn" :class="feed.running ? 'red' : 'pri'" :disabled="disabled" :title="title" data-testid="feed-toggle" @click="run(feed.toggle)">
          {{ feed.running ? t('dashboard.feed.stop') : t('dashboard.feed.start') }}
        </button>
        <button type="button" class="btn" :disabled="disabled" :title="title" @click="send">{{ t('dashboard.feed.send') }}</button>
        <button type="button" class="btn" :disabled="disabled" :title="title" @click="collect">{{ t('dashboard.feed.collect') }}</button>
      </div>
      <form class="fgrid" style="margin-top: 12px" @submit.prevent="save">
        <label class="fld">
          {{ t('dashboard.feed.rate') }}
          <input v-model.number="rate" type="number" min="0.1" max="500" step="0.1" :disabled="disabled" />
        </label>
        <label class="fld">
          {{ t('dashboard.feed.defects') }} — {{ t('dashboard.feed.defectPct', { pct: defectPct }) }}
          <input v-model.number="defectPct" type="range" min="0" max="100" :disabled="disabled" />
        </label>
        <fieldset class="full defect-types" :disabled="disabled">
          <legend class="sm mut">{{ t('dashboard.feed.defects') }}</legend>
          <label v-for="d in DEFECT_TYPES" :key="d" class="row sm" style="gap: 6px">
            <input v-model="types" type="checkbox" :value="d" />
            {{ t(`defects.${d}`) }}
          </label>
        </fieldset>
        <div class="full">
          <button type="submit" class="btn sm" :disabled="disabled">{{ t('common.save') }}</button>
        </div>
      </form>
      <template v-if="showMessages">
        <h4 style="margin-top: 14px">{{ t('dashboard.feed.latest') }}</h4>
        <p v-if="feed.messages.length === 0" class="sm mut">{{ t('dashboard.feed.none') }}</p>
        <ol v-else class="stream">
          <li v-for="m in feed.messages.slice(0, 12)" :key="m.batchRef + m.sentAtUtc" class="sm">
            <span class="mono">{{ formatTime(m.sentAtUtc, locale, session.timeZone) }}</span>
            <bdi class="mono">{{ m.meterNo }}</bdi>
            <span>{{ formatDate(m.readDate, locale, 'short') }}</span>
            <span v-if="m.defect" class="chip warn">{{ t(`defects.${m.defect}`, m.defect) }}</span>
            <span v-if="m.isLate" class="chip">{{ t('dashboard.feed.late') }}</span>
          </li>
        </ol>
      </template>
    </template>
  </section>
</template>

<style scoped>
.defect-types {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(170px, 1fr));
  gap: 4px 12px;
  border: 1px solid var(--line);
  border-radius: 6px;
  padding: 8px 10px;
}
.stream {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 4px;
}
.stream li {
  display: flex;
  gap: 8px;
  align-items: center;
  flex-wrap: wrap;
  border-bottom: 1px solid var(--line);
  padding-bottom: 3px;
}
</style>
