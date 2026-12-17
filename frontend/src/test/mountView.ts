import { mount, flushPromises } from '@vue/test-utils';
import { createPinia, setActivePinia } from 'pinia';
import PrimeVue from 'primevue/config';
import ToastService from 'primevue/toastservice';
import ConfirmationService from 'primevue/confirmationservice';
import { createMemoryHistory, createRouter } from 'vue-router';
import type { Component } from 'vue';
import { createMockMdmsApi, createMockSimApi } from '@/mocks/adapter';
import { resetApiForTests } from '@/shared/api/createApi';
import type { HesSimApi, MdmsApi } from '@/shared/api/MdmsApi';
import type { MeResponse } from '@/shared/api/types';
import { useSessionStore } from '@/features/auth/stores/session';
import { i18n } from '@/shared/i18n';
import { DEMO_ACCOUNTS } from '@/mocks/data';

export interface MountOptions {
  user?: Partial<MeResponse> & { permissions?: string[] };
  api?: Partial<MdmsApi>;
  sim?: Partial<HesSimApi>;
  route?: string;
  props?: Record<string, unknown>;
}

/** Mounts a view with Pinia, i18n (en), PrimeVue, a memory router and the API test doubles; signs a user in. */
export async function mountView(component: Component, options: MountOptions = {}) {
  const pinia = createPinia();
  setActivePinia(pinia);
  const api = Object.assign(createMockMdmsApi(), options.api ?? {});
  const sim = Object.assign(createMockSimApi(), options.sim ?? {});
  resetApiForTests(api, sim);
  const session = useSessionStore();
  session.user = { ...DEMO_ACCOUNTS[0]!.user, ...options.user };
  session.accessToken = 'test';
  await api.login({ username: 'adm', password: 'Password1!' });
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:p(.*)*', component: { template: '<div />' } }] });
  await router.push(options.route ?? '/');
  i18n.global.locale.value = 'en';
  const wrapper = mount(component, {
    props: options.props,
    global: {
      plugins: [pinia, router, i18n, [PrimeVue, { unstyled: true }], ToastService, ConfirmationService],
      stubs: { EChart: { props: ['label'], template: '<div class="echart-stub" :aria-label="label" />' }, RouterLink: { props: ['to'], template: '<a><slot /></a>' } },
    },
  });
  await flushPromises();
  return { wrapper, api, sim, router, session };
}
