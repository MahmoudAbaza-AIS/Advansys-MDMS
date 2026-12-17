import { createMockMdmsApi, createMockSimApi } from '@/mocks/adapter';
import { createHttpMdmsApi, createHttpSimApi } from './httpClient';
import { resolveApiMode, type HesSimApi, type MdmsApi } from './MdmsApi';

let singleton: MdmsApi | null = null;
let simSingleton: HesSimApi | null = null;
let tokenGetter: () => string | null = () => null;
let onUnauthorized: (() => void) | undefined;

export function configureApiSession(options: { getAccessToken: () => string | null; onUnauthorized?: () => void }): void {
  tokenGetter = options.getAccessToken;
  onUnauthorized = options.onUnauthorized;
  singleton = null;
}

export function getApi(): MdmsApi {
  if (singleton) return singleton;
  singleton =
    resolveApiMode() === 'mock'
      ? createMockMdmsApi()
      : createHttpMdmsApi({
          baseUrl: (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '',
          getAccessToken: () => tokenGetter(),
          onUnauthorized: () => onUnauthorized?.(),
        });
  return singleton;
}

/** HES simulator control API. Disabled (enabled = false) unless VITE_SIM_BASE_URL is set; the dev proxy serves /sim. */
export function getSimApi(): HesSimApi {
  if (simSingleton) return simSingleton;
  simSingleton =
    resolveApiMode() === 'mock' ? createMockSimApi() : createHttpSimApi(import.meta.env.VITE_SIM_BASE_URL as string | undefined);
  return simSingleton;
}

export function resetApiForTests(api?: MdmsApi, sim?: HesSimApi): void {
  singleton = api ?? null;
  simSingleton = sim ?? null;
}
