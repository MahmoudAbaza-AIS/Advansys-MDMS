<script setup lang="ts">
import { computed } from 'vue';
import { useSessionStore } from '@/features/auth/stores/session';
import PageHeader from '@/shared/components/PageHeader.vue';
import StatusChip from '@/shared/components/StatusChip.vue';
import { PERM_LABELS, ROLE_DEFS, users } from '@/shared/static/fixtures';

const session = useSessionStore();
const roleKeys = Object.keys(ROLE_DEFS);
const permKeys = Object.keys(PERM_LABELS);

const signedInName = computed(() => session.user?.displayName ?? '');

function hasPerm(role: string, perm: string): boolean {
  return ROLE_DEFS[role]?.p.includes(perm) ?? false;
}
</script>

<template>
  <PageHeader
    title="Users and roles"
    context="The six user classes from SRS 2.3. Switching user at the top right changes what you can see and do, and every change is audited under that user."
    :reqs="['2.3 User classes', 'FR-OPS-005', 'NFR-SEC-001']"
  />

  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>User</th>
          <th>Role</th>
          <th>Active</th>
          <th />
          <th />
        </tr>
      </thead>
      <tbody>
        <tr v-for="u in users" :key="u.user">
          <td>
            <b>{{ u.name }}</b><br />
            <span class="mono sm mut">{{ u.user }}</span>
          </td>
          <td>
            <select :aria-label="`Role for ${u.name}`" :value="u.role">
              <option v-for="k in roleKeys" :key="k" :value="k">{{ ROLE_DEFS[k].n }}</option>
            </select>
          </td>
          <td>
            <input type="checkbox" :checked="u.active" :aria-label="`Active ${u.name}`" />
          </td>
          <td>
            <StatusChip v-if="signedInName === u.name" status="Signed in" />
            <button v-else type="button" class="btn sm">Sign in as</button>
          </td>
          <td />
        </tr>
      </tbody>
    </table>
  </div>

  <form class="row" style="margin: 12px 0 22px" @submit.prevent>
    <input
      name="name"
      placeholder="Full name"
      required
      style="height: 38px; border: 1px solid var(--line); border-radius: 6px; padding: 0 10px; background: var(--card)"
    />
    <select
      name="role"
      style="height: 38px; border: 1px solid var(--line); border-radius: 6px; background: var(--card)"
    >
      <option v-for="k in roleKeys" :key="k" :value="k">{{ ROLE_DEFS[k].n }}</option>
    </select>
    <button type="submit" class="btn">Add user</button>
  </form>

  <h3 style="font-size: 20px; margin: 10px 0 8px">Permission matrix</h3>
  <div class="scroll">
    <table class="mx">
      <thead>
        <tr>
          <th>Permission</th>
          <th v-for="k in roleKeys" :key="k" :title="ROLE_DEFS[k].n">{{ k }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="p in permKeys" :key="p">
          <td>{{ PERM_LABELS[p] }}</td>
          <td v-for="k in roleKeys" :key="k">
            <b v-if="hasPerm(k, p)" class="ok-t">✓</b>
            <span v-else class="mut">·</span>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
  <p class="sm mut">
    {{ roleKeys.map((k) => `${k} = ${ROLE_DEFS[k].n}`).join(' · ') }}. Authentication is through the
    approved identity provider (IF-05, TBD); sign-in here is simulated.
  </p>
</template>
