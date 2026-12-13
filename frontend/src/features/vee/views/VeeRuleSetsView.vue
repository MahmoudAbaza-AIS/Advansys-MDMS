<script setup lang="ts">
import { ref } from 'vue';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { RULE_VER, ruleHistory, veeRules } from '@/shared/static/fixtures';

const testNote = ref('');
const enabled = ref<Record<string, boolean>>(
  Object.fromEntries(veeRules.map((r) => [r.code, r.on])),
);

function runTest(): void {
  testNote.value =
    'Test on EM100003, D-1, rule set v' +
    RULE_VER +
    '. Nothing saved. KWH15 → Held · MISS: 12 intervals estimated then held.';
}
</script>

<template>
  <PageHeader
    title="VEE rules"
    :context="`Validation, estimation and editing rules run in sequence on every incoming channel-day. Rule set version v${RULE_VER}. Changes are versioned and audited.`"
    :reqs="['FR-VEE-001', 'FR-VEE-003', 'FR-VEE-007', 'NFR-MAINT-001']"
  />

  <div class="note" style="margin-bottom: 14px">
    Before VEE, ingestion checks each message: payload format and mandatory fields (reject), message
    ID idempotency (duplicate), and identical content for an existing meter-day (duplicate content).
    Rule thresholds here are illustrative until the business approves them (OD-06).
  </div>

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th class="n">#Seq</th>
          <th>Rule</th>
          <th>Applies to</th>
          <th>Severity</th>
          <th>On</th>
          <th>Parameters</th>
          <th />
        </tr>
      </thead>
      <tbody>
        <tr v-for="r in veeRules" :key="r.code">
          <td class="n">{{ r.seq }}</td>
          <td>
            <b class="mono">{{ r.code }}</b> {{ r.name }}<br />
            <span class="sm mut">{{ r.desc }}</span>
          </td>
          <td class="sm nw">{{ r.applies }}</td>
          <td>
            <StatusChip :status="r.sev" kind="severity" />
            <br v-if="r.stop" />
            <span v-if="r.stop" class="sm mut">stops chain</span>
          </td>
          <td>
            <input
              v-model="enabled[r.code]"
              type="checkbox"
              :disabled="r.lock"
              :aria-label="`Enable ${r.code}`"
            />
          </td>
          <td class="sm">{{ r.params }}</td>
          <td>
            <button type="button" class="btn sm" :disabled="r.lock">Edit</button>
          </td>
        </tr>
      </tbody>
    </table>
  </div>

  <div class="grid g2" style="margin-top: 18px">
    <div class="card">
      <h3>Test the rule set</h3>
      <p class="sm mut" style="margin-top: 0">
        Runs the current rules on a generated sample without saving anything.
      </p>
      <form class="fgrid" @submit.prevent="runTest">
        <label class="fld">Meter<input value="EM100003" list="dl-devi" /></label>
        <label class="fld">
          Scenario
          <select>
            <option value="">Clean day</option>
            <option value="miss" selected>Missing intervals</option>
            <option value="spike">Spike</option>
            <option value="neg">Negative value</option>
            <option value="zero">Zero day</option>
          </select>
        </label>
        <div class="full">
          <button type="submit" class="btn pri">Run test</button>
        </div>
      </form>
      <datalist id="dl-devi">
        <option value="EM100001" />
        <option value="EM100002" />
        <option value="EM100003" />
      </datalist>
      <div v-if="testNote" class="note" style="margin-top: 12px">{{ testNote }}</div>
    </div>
    <div class="card">
      <h3>Rule change history</h3>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th>Version</th>
              <th>Time</th>
              <th>User</th>
              <th>Rule</th>
              <th>Change</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="h in ruleHistory" :key="h.v + h.t">
              <td>v{{ h.v }}</td>
              <td class="mono sm nw">{{ h.t }}</td>
              <td class="sm">{{ h.user }}</td>
              <td class="mono">{{ h.code }}</td>
              <td class="sm">
                {{ h.ch }}
                <br v-if="h.r" />
                <span v-if="h.r" class="mut">Reason: {{ h.r }}</span>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </div>
</template>
