import { defineStore } from 'pinia';
import { shallowRef } from 'vue';
import { getApi } from '@/shared/api/createApi';
import type { ConfigDto, DeviceDto, Lookups, ServicePointDto } from '@/shared/api/types';

/** Cached reference data (districts, tariffs, configurations) for filters and forms. */
export const useLookups = defineStore('lookups', () => {
  const lookups = shallowRef<Lookups | null>(null);
  const configs = shallowRef<ConfigDto[]>([]);
  let pending: Promise<void> | null = null;

  function ensure(): Promise<void> {
    if (lookups.value) return Promise.resolve();
    pending ??= Promise.all([getApi().getLookups(), getApi().listConfigs()])
      .then(([l, c]) => {
        lookups.value = l;
        configs.value = c;
      })
      .finally(() => (pending = null));
    return pending;
  }

  function invalidate(): void {
    lookups.value = null;
  }

  return { lookups, configs, ensure, invalidate };
});

/** Resolves a meter by its number (exact match). */
export async function findDevice(meterNo: string, signal?: AbortSignal): Promise<DeviceDto | null> {
  const page = await getApi().listDevices({ q: meterNo, size: 10 }, signal);
  return page.items.find((d) => d.meterNo.toLowerCase() === meterNo.toLowerCase()) ?? null;
}

/** Resolves a service point by its number (exact match). */
export async function findServicePoint(spNo: string, signal?: AbortSignal): Promise<ServicePointDto | null> {
  const page = await getApi().listServicePoints({ q: spNo, size: 10 }, signal);
  return page.items.find((s) => s.spNo.toLowerCase() === spNo.toLowerCase()) ?? null;
}

/** Primary channel of a service type (usage and charts). */
export const PRIMARY_CHANNEL: Record<string, string> = { E: 'E_AI', W: 'W_VOL' };

/** ISO date-time (UTC) → value for <input type="datetime-local"> in a time zone, and back. */
export function toLocalInput(isoUtc: string, timeZone: string): string {
  const d = new Date(isoUtc);
  const p = new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).formatToParts(d);
  const g = (t: string) => p.find((x) => x.type === t)?.value ?? '00';
  return `${g('year')}-${g('month')}-${g('day')}T${g('hour')}:${g('minute')}`;
}

export function fromLocalInput(local: string, timeZone: string): string {
  // Find the UTC instant whose wall time in `timeZone` equals `local` (two passes handle DST offsets).
  const target = Date.parse(`${local}:00Z`);
  let guess = target;
  for (let i = 0; i < 2; i++) {
    const shown = Date.parse(`${toLocalInput(new Date(guess).toISOString(), timeZone)}:00Z`);
    guess += target - shown;
  }
  return new Date(guess).toISOString();
}
