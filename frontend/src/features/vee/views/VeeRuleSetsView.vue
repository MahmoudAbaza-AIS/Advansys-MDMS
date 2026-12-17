<script setup lang="ts">
import { computed, reactive, ref, shallowRef } from 'vue';
import { useI18n } from 'vue-i18n';
import { useSessionStore } from '@/features/auth/stores/session';
import { getApi } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import type { Rule, RuleUpdate, TrialResult } from '@/shared/api/types';
import { can } from '@/shared/auth/capabilities';
import AsyncState from '@/shared/components/AsyncState.vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import { useAsync } from '@/shared/composables/useAsync';
import { addDays, formatInstant, todayIn } from '@/shared/formatting/format';
import { statusTone } from '@/shared/quality';
import { useNotify } from '@/shared/ui/notify';

/** Prototype VEE rules (index.html 786-801): ordered rules, enable toggles, versioned edits with reason, rule test, history. */
const { t, locale } = useI18n();
const session = useSessionStore();
const notify = useNotify();
const api = getApi();
const canConfig = computed(() => can(session.permissions, 'vee.config'));

const res = useAsync(async (s) => {
  const sets = await api.listRuleSets(s);
  const active = sets.find((x) => x.status === 'ACTIVE') ?? null;
  const rules = active ? await api.getRules(active.id, s) : [];
  return { sets, active, rules: [...rules].sort((a, b) => a.sequenceNo - b.sequenceNo) };
});

const toUpdate = (r: Rule): RuleUpdate => ({ ruleCode: r.ruleCode, sequenceNo: r.sequenceNo, severity: r.severity, isEnabled: r.isEnabled, stopsChain: r.stopsChain, params: r.params });
const params = (r: Rule): [string, string | number][] => {
  try {
    return Object.entries(JSON.parse(r.params || '{}') as Record<string, string | number>);
  } catch {
    return [];
  }
};

/** Saves changes as a new rule-set version (draft → rules → activate), reusing an open draft. */
async function saveVersion(changes: RuleUpdate[], reason: string): Promise<void> {
  let sets = await api.listRuleSets();
  let draft = sets.find((x) => x.status === 'DRAFT');
  if (!draft) {
    const id = await api.createRuleDraft(reason);
    sets = await api.listRuleSets();
    draft = sets.find((x) => x.id === id)!;
  }
  const rv = await api.updateRules(draft.id, draft.rowVersion, changes);
  await api.activateRuleSet(draft.id, rv);
  notify.ok(t('vee.saved', { v: draft.versionNo }));
  await res.load();
}

async function toggle(r: Rule): Promise<void> {
  const reason = window.prompt(t('vee.togglePrompt', { rule: r.ruleCode }))?.trim();
  if (!reason) return notify.warn(t('vee.reasonRequired'));
  try {
    await saveVersion([{ ...toUpdate(r), isEnabled: !r.isEnabled }], reason);
  } catch (e) {
    notify.error(e);
    await res.load();
  }
}

// ---- edit ----
const editing = shallowRef<Rule | null>(null);
const form = reactive({ sequenceNo: 0, severity: 'WARNING', isEnabled: true, stopsChain: false, reason: '', params: {} as Record<string, string> });
function edit(r: Rule): void {
  editing.value = r;
  Object.assign(form, { sequenceNo: r.sequenceNo, severity: r.severity, isEnabled: r.isEnabled, stopsChain: r.stopsChain, reason: '', params: Object.fromEntries(params(r).map(([k, v]) => [k, String(v)])) });
}
async function saveEdit(): Promise<void> {
  const r = editing.value;
  if (!r) return;
  if (!form.reason.trim()) return notify.warn(t('vee.reasonRequired'));
  const p = Object.fromEntries(Object.entries(form.params).map(([k, v]) => [k, v.trim() !== '' && !Number.isNaN(Number(v)) ? Number(v) : v]));
  try {
    await saveVersion([{ ruleCode: r.ruleCode, sequenceNo: form.sequenceNo, severity: r.isLocked ? r.severity : form.severity, isEnabled: r.isLocked ? true : form.isEnabled, stopsChain: form.stopsChain, params: JSON.stringify(p) }], form.reason.trim());
    editing.value = null;
  } catch (e) {
    notify.error(e);
  }
}

// ---- test ----
const testMeter = ref('EM100001');
const testDate = ref(addDays(todayIn(session.timeZone), -1));
const scenario = ref('landing');
const trial = shallowRef<TrialResult | null>(null);
const SCENARIOS = ['landing', 'normal', 'spike', 'gap', 'longgap', 'negative', 'zero', 'uom', 'count'];
async function runTest(): Promise<void> {
  const active = res.data.value?.active;
  if (!active) return;
  try {
    trial.value = await api.testRules(active.id, testMeter.value.trim(), testDate.value, scenario.value === 'landing' ? null : scenario.value);
  } catch (e) {
    trial.value = null;
    if (e instanceof ApiError && e.kind === 'not_found') notify.warn(e.message);
    else notify.error(e);
  }
}
</script>

<template>
  <PageHeader :title="t('vee.title')" :context="t('vee.subtitle')" />
  <AsyncState v-if="res.loading.value && !res.data.value" kind="loading" :message="t('states.loading')" />
  <AsyncState v-else-if="res.error.value" kind="error" :message="t(`errors.${res.error.value.kind}`)" :retry-label="t('errors.retry')" @retry="res.load()" />
  <template v-if="res.data.value">
    <div class="card scroll">
      <h3 v-if="res.data.value.active">v{{ res.data.value.active.versionNo }} · <span class="chip ok">{{ t('statusLabel.ACTIVE') }}</span></h3>
      <table data-testid="rules-table">
        <thead>
          <tr><th>{{ t('vee.columns.seq') }}</th><th>{{ t('vee.columns.rule') }}</th><th>{{ t('vee.columns.applies') }}</th><th>{{ t('vee.columns.severity') }}</th><th>{{ t('vee.columns.stops') }}</th><th>{{ t('vee.columns.params') }}</th><th>{{ t('vee.columns.enabled') }}</th><th /></tr>
        </thead>
        <tbody>
          <tr v-for="r in res.data.value.rules" :key="r.id">
            <td>{{ r.sequenceNo }}</td>
            <td><b>{{ r.ruleCode }}</b> {{ r.name }}<br /><span class="sm mut">{{ r.description }}</span></td>
            <td class="sm">{{ t(`vee.applies.${r.serviceType}`) }} · {{ t(`vee.applies.${r.channelKind}`) }}</td>
            <td><span class="chip" :class="r.severity === 'ERROR' ? 'bad' : 'warn'">{{ t(`severity.${r.severity}`, r.severity) }}</span></td>
            <td>{{ r.stopsChain ? '✓' : '' }}</td>
            <td class="sm mono">{{ params(r).map(([k, v]) => `${k}=${v}`).join(', ') }}</td>
            <td>
              <input type="checkbox" :checked="r.isEnabled" :disabled="r.isLocked || !canConfig" :aria-label="`${t('vee.columns.enabled')} ${r.ruleCode}`" :data-testid="`toggle-${r.ruleCode}`" @change.prevent="toggle(r)" />
              <span v-if="r.isLocked" class="sm mut"> {{ t('vee.locked') }}</span>
            </td>
            <td><button v-if="canConfig" type="button" class="btn sm" :data-testid="`edit-${r.ruleCode}`" @click="edit(r)">{{ t('common.edit') }}</button></td>
          </tr>
        </tbody>
      </table>
    </div>

    <section v-if="editing" class="card" style="margin-top: 14px" data-testid="rule-form">
      <h3>{{ t('vee.edit') }}: {{ editing.ruleCode }} {{ editing.name }}</h3>
      <div class="fgrid">
        <label class="fld">{{ t('vee.columns.seq') }}<input v-model.number="form.sequenceNo" type="number" min="1" /></label>
        <label class="fld">
          {{ t('vee.columns.severity') }}
          <select v-model="form.severity" :disabled="editing.isLocked">
            <option value="ERROR">{{ t('severity.ERROR') }}</option>
            <option value="WARNING">{{ t('severity.WARNING') }}</option>
          </select>
        </label>
        <label class="row" style="gap: 6px"><input v-model="form.isEnabled" type="checkbox" :disabled="editing.isLocked" />{{ t('vee.columns.enabled') }}</label>
        <label class="row" style="gap: 6px"><input v-model="form.stopsChain" type="checkbox" />{{ t('vee.columns.stops') }}</label>
        <template v-for="(_, k) in form.params" :key="k">
          <label class="fld">
            {{ k }}
            <select v-if="k === 'method'" v-model="form.params[k]">
              <option v-for="m in ['INTERP', 'HIST', 'PROFILE']" :key="m" :value="m">{{ t(`measDlg.methods.${m}`) }}</option>
            </select>
            <input v-else v-model="form.params[k]" inputmode="decimal" :name="`param-${k}`" />
          </label>
        </template>
        <label class="fld full">{{ t('vee.reason') }}<input v-model="form.reason" name="reason" /></label>
      </div>
      <div class="row" style="gap: 8px; margin-top: 8px">
        <button type="button" class="btn pri" data-testid="rule-save" @click="saveEdit">{{ t('vee.save') }}</button>
        <button type="button" class="btn" @click="editing = null">{{ t('common.cancel') }}</button>
      </div>
    </section>

    <section class="card" style="margin-top: 14px" data-testid="rule-test">
      <h3>{{ t('vee.test.title') }}</h3>
      <div class="row wrap" style="gap: 10px; align-items: end">
        <label class="fld">{{ t('vee.test.meter') }}<input v-model="testMeter" name="testMeter" /></label>
        <label class="fld">{{ t('vee.test.date') }}<input v-model="testDate" type="date" /></label>
        <label class="fld">
          {{ t('vee.test.scenario') }}
          <select v-model="scenario" name="scenario">
            <option v-for="s in SCENARIOS" :key="s" :value="s">{{ t(`vee.test.scenarios.${s}`) }}</option>
          </select>
        </label>
        <button type="button" class="btn pri" data-testid="run-test" @click="runTest">{{ t('vee.test.run') }}</button>
        <span class="sm mut">{{ t('vee.test.notSaved') }}</span>
      </div>
      <div v-for="c in trial?.channels ?? []" :key="c.channelCode" style="margin-top: 12px" data-testid="trial-channel">
        <h4>
          {{ c.channelCode }} · {{ t('vee.test.outcome') }} <span class="chip" :class="statusTone(c.outcome === 'FINAL' ? 'FINAL' : c.outcome === 'PENDING' ? 'PENDING' : 'REJECTED')">{{ c.outcome }}</span>
          <span class="sm mut"> E {{ c.estimated }} · R {{ c.rejected }} · P {{ c.missing }}{{ c.estimationMethod ? ` · ${c.estimationMethod}` : '' }}</span>
        </h4>
        <div class="grid g2">
          <table class="sm">
            <caption class="sm mut">{{ t('vee.test.trace') }}</caption>
            <tbody><tr v-for="s in c.trace ?? []" :key="s.ruleCode"><td>{{ s.ruleCode }}</td><td>{{ s.outcome }}</td></tr></tbody>
          </table>
          <table class="sm">
            <caption class="sm mut">{{ t('vee.test.findings') }}</caption>
            <tbody><tr v-for="(f, i) in c.findings" :key="i"><td><span class="chip" :class="f.severity === 'ERROR' ? 'bad' : 'warn'">{{ f.ruleCode }}</span></td><td>{{ f.message }}<br /><span class="mut">{{ f.detail }}</span></td></tr></tbody>
          </table>
        </div>
      </div>
    </section>

    <section class="card scroll" style="margin-top: 14px">
      <h3>{{ t('vee.history') }}</h3>
      <table class="sm" data-testid="rule-history">
        <thead><tr><th>{{ t('vee.historyColumns.version') }}</th><th>{{ t('vee.historyColumns.status') }}</th><th>{{ t('vee.historyColumns.reason') }}</th><th>{{ t('vee.historyColumns.by') }}</th><th>{{ t('vee.historyColumns.at') }}</th></tr></thead>
        <tbody>
          <tr v-for="s in res.data.value.sets" :key="s.id">
            <td>v{{ s.versionNo }}</td><td><span class="chip" :class="statusTone(s.status)">{{ t(`statusLabel.${s.status}`, s.status) }}</span></td><td>{{ s.changeReason ?? '' }}</td>
            <td>{{ s.activatedBy ?? s.createdBy }}</td><td>{{ formatInstant(s.activatedAtUtc ?? s.createdAtUtc, locale, session.timeZone) }}</td>
          </tr>
        </tbody>
      </table>
    </section>
  </template>
</template>
