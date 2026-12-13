import { createMockMdmsApi } from '@/mocks/adapter';
import { createHttpMdmsApi } from './httpClient';
import { resolveApiMode, type MdmsApi } from './MdmsApi';

let singleton: MdmsApi | null = null;
let tokenGetter: () => string | null = () => null;
let onUnauthorized: (() => void) | undefined;

export function configureApiSession(options: {
  getAccessToken: () => string | null;
  onUnauthorized?: () => void;
}): void {
  tokenGetter = options.getAccessToken;
  onUnauthorized = options.onUnauthorized;
  singleton = null;
}

export function getApi(): MdmsApi {
  if (singleton) return singleton;
  const mode = resolveApiMode();
  if (mode === 'mock') {
    singleton = createMockMdmsApi();
  } else {
    const baseUrl = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '';
    singleton = createHttpMdmsApi({
      baseUrl,
      getAccessToken: () => tokenGetter(),
      onUnauthorized,
    });
  }
  return singleton;
}

export function resetApiForTests(api?: MdmsApi): void {
  singleton = api ?? null;
}
