import { describe, expect, it, vi } from 'vitest';
import { flushPromises } from '@vue/test-utils';
import { mountView } from '@/test/mountView';
import { useDialogs } from '@/shared/dialogs/dialogs';
import UsersView from './views/UsersView.vue';
import UserForm from './UserForm.vue';
import RolesView from './views/RolesView.vue';
import RoleForm from './RoleForm.vue';
import SettingsView from './views/SettingsView.vue';
import AuditView from '@/features/audit/views/AuditView.vue';
import AuditEntryDialog from '@/features/audit/AuditEntryDialog.vue';
import TraceabilityView from '@/features/audit/views/TraceabilityView.vue';
import { TRACE_ROWS } from '@/features/audit/traceability';
import { createMockMdmsApi } from '@/mocks/adapter';
import type { RoleDto } from '@/shared/api/types';

vi.mock('primevue/useconfirm', () => ({ useConfirm: () => ({ require: (o: { accept: () => void }) => o.accept() }) }));

describe('Users (/admin/users)', () => {
  it('lists users, marks locked accounts and unlocks them', async () => {
    const unlockUser = vi.fn(async () => true);
    const { wrapper } = await mountView(UsersView, { api: { unlockUser } });
    const text = wrapper.find('[data-testid="users-table"]').text();
    expect(text).toContain('Demo ADM (adm)');
    expect(text).toContain('Locked');
    await wrapper.find('[data-testid="unlock-ops"]').trigger('click');
    await flushPromises();
    expect(unlockUser).toHaveBeenCalledWith(2);
  });

  it('deactivates a user after confirmation through PUT /admin/users/{id}', async () => {
    const api = createMockMdmsApi();
    const saveUser = vi.fn(api.saveUser);
    const { wrapper } = await mountView(UsersView, { api: { saveUser } });
    const boxes = wrapper.findAll('[data-testid="users-table"] input[type="checkbox"]');
    await boxes[1]!.setValue(false);
    await flushPromises();
    expect(saveUser).toHaveBeenCalledWith(2, expect.objectContaining({ username: 'ops', isActive: false }), 1);
  });

  it('opens the add-user dialog and shows the proposed permission matrix', async () => {
    const { wrapper } = await mountView(UsersView);
    await wrapper.find('[data-testid="user-new"]').trigger('click');
    expect(useDialogs().top).toMatchObject({ kind: 'user-form', key: 'new' });
    expect(wrapper.find('[data-testid="matrix-proposed"]').text()).toContain('Q-04');
  });

  it('validates the password policy and creates a user', async () => {
    const saveUser = vi.fn(async () => 7);
    const { wrapper } = await mountView(UserForm, { props: { entryKey: 'new' }, api: { saveUser } });
    await wrapper.find('input[name="username"]').setValue('newuser');
    await wrapper.find('input[name="displayName"]').setValue('New User');
    await wrapper.find('input[name="password"]').setValue('short');
    await wrapper.find('[data-testid="user-form"]').trigger('submit');
    await flushPromises();
    expect(wrapper.text()).toContain('At least 10 characters');
    expect(saveUser).not.toHaveBeenCalled();
    await wrapper.find('input[name="password"]').setValue('StrongPass1');
    const role = wrapper.findAll('fieldset input[type="checkbox"]')[0]!;
    await role.setValue(true);
    await wrapper.find('[data-testid="user-form"]').trigger('submit');
    await flushPromises();
    expect(saveUser).toHaveBeenCalledWith(null, expect.objectContaining({ username: 'newuser', password: 'StrongPass1', roles: ['ADM'] }), null);
  });
});

describe('Roles (/admin/roles, /admin/permissions)', () => {
  it('lists roles and prevents deleting system roles', async () => {
    const { wrapper } = await mountView(RolesView);
    expect(wrapper.find('[data-testid="roles-table"]').text()).toContain('MDMS Administrator');
    expect((wrapper.find('[data-testid="role-delete-ADM"]').element as HTMLButtonElement).disabled).toBe(true);
    expect(wrapper.find('[data-testid="permission-matrix"] [data-origin="PROPOSED"]').exists()).toBe(true);
  });

  it('deletes a custom role after confirmation', async () => {
    const roles: RoleDto[] = [{ id: 9, code: 'CUST', name: 'Custom', description: null, isSystem: false, permissions: [], users: 0 }];
    const deleteRole = vi.fn(async () => true);
    const { wrapper } = await mountView(RolesView, { api: { listRoles: async () => roles, deleteRole } });
    await wrapper.find('[data-testid="role-delete-CUST"]').trigger('click');
    await flushPromises();
    expect(deleteRole).toHaveBeenCalledWith(9);
  });

  it('creates a custom role with selected permissions', async () => {
    const saveRole = vi.fn(async () => 10);
    const { wrapper } = await mountView(RoleForm, { props: { entryKey: 'new' }, api: { saveRole } });
    await wrapper.find('input[name="code"]').setValue('RPT');
    await wrapper.find('input[name="name"]').setValue('Reporting');
    await wrapper.findAll('fieldset input[type="checkbox"]')[0]!.setValue(true);
    await wrapper.find('[data-testid="role-form"]').trigger('submit');
    await flushPromises();
    expect(saveRole).toHaveBeenCalledWith(null, expect.objectContaining({ code: 'RPT', name: 'Reporting', permissions: ['md.edit'] }));
  });
});

describe('Settings (/admin/settings, /admin/retention)', () => {
  it('shows settings, the Cairo time zone, disabled retention and the Q-16 explanation', async () => {
    const { wrapper } = await mountView(SettingsView);
    expect(wrapper.find('[data-testid="app-settings"]').text()).toContain('display.time_zone');
    expect(wrapper.text()).toContain('Africa/Cairo');
    expect(wrapper.find('[data-testid="business-date-unavailable"]').text()).toContain('Q-16');
    expect(wrapper.find('[data-testid="demo-data"]').text()).toContain('not available');
    const enable = wrapper.findAll('input[type="checkbox"][aria-label$="Enabled"]');
    expect(enable.length).toBeGreaterThan(0);
    for (const box of enable) expect((box.element as HTMLInputElement).disabled).toBe(true);
    expect(wrapper.text()).toContain('Q-05');
  });

  it('saves an application setting', async () => {
    const updateSetting = vi.fn(async () => true);
    const { wrapper } = await mountView(SettingsView, { api: { updateSetting } });
    const input = wrapper.find('input[aria-label="billing.max_attempts"]');
    await input.setValue('9');
    await wrapper.find('[data-testid="setting-save-billing.max_attempts"]').trigger('click');
    await flushPromises();
    expect(updateSetting).toHaveBeenCalledWith('billing.max_attempts', '9');
  });

  it('changes retention only after confirmation', async () => {
    const updateRetention = vi.fn(async () => true);
    const { wrapper } = await mountView(SettingsView, { api: { updateRetention } });
    await wrapper.find('input[aria-label="mdm.interval_value Keep (days)"]').setValue('365');
    await wrapper.find('[data-testid="retention-save-mdm.interval_value"]').trigger('click');
    await flushPromises();
    expect(updateRetention).toHaveBeenCalledWith('mdm.interval_value', 365, false);
  });
});

describe('Audit log (/admin/audit)', () => {
  it('lists entries with before and after values, filters and verifies the chain', async () => {
    const { wrapper, api } = await mountView(AuditView);
    const listAudit = vi.spyOn(api, 'listAudit');
    const text = wrapper.find('[data-testid="audit-table"]').text();
    expect(text).toContain('USER_UPDATED');
    expect(text).toContain('{"isActive":true}');
    await wrapper.find('input[aria-label="User name (exact)"]').setValue('system');
    await new Promise((r) => setTimeout(r, 10));
    await flushPromises();
    expect(listAudit).toHaveBeenLastCalledWith(expect.objectContaining({ username: 'system' }), expect.anything());
    await wrapper.find('[data-testid="audit-verify"]').trigger('click');
    await flushPromises();
    expect(wrapper.find('[data-testid="audit-verification"]').text()).toContain('intact');
  });

  it('exports CSV from the audit rows when the export endpoint is absent', async () => {
    const createUrl = vi.fn(() => 'blob:audit');
    Object.assign(URL, { createObjectURL: createUrl, revokeObjectURL: vi.fn() });
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    const { wrapper } = await mountView(AuditView);
    await wrapper.find('[data-testid="audit-export"]').trigger('click');
    await flushPromises();
    expect(createUrl).toHaveBeenCalled();
    const blob = (createUrl.mock.calls as unknown as [Blob][])[0]![0];
    const text = await new Promise<string>((resolve) => {
      const reader = new FileReader();
      reader.onload = () => resolve(String(reader.result));
      reader.readAsText(blob);
    });
    expect(text).toContain('USER_UPDATED');
  });

  it('shows full before/after data and hashes of one entry', async () => {
    const { wrapper } = await mountView(AuditEntryDialog, { props: { entryKey: '1' } });
    const text = wrapper.find('[data-testid="audit-entry"]').text();
    expect(text).toContain('"isActive": true');
    expect(text).toContain('h1');
  });
});

describe('Requirements traceability', () => {
  it('lists the 37 SRS requirements recorded in the traceability document', async () => {
    const { wrapper } = await mountView(TraceabilityView);
    expect(TRACE_ROWS).toHaveLength(37);
    expect(wrapper.findAll('[data-testid="trace-table"] tbody tr')).toHaveLength(37);
    expect(wrapper.find('[data-testid="trace-table"]').text()).toContain('NFR-MAINT-001');
  });
});
