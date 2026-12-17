/**
 * Locale-aware formatting. Business dates (yyyy-MM-dd) are calendar dates in the display time zone and are never
 * parsed as browser-local midnight; instants are formatted in the display time zone (default Africa/Cairo).
 */

const NONE = '—';

export function formatNumber(value: number | null | undefined, locale: string, maximumFractionDigits = 0): string {
  if (value === null || value === undefined || Number.isNaN(value)) return NONE;
  return new Intl.NumberFormat(locale, { maximumFractionDigits }).format(value);
}

/** `pct` is already a percentage (96.4 → "96.4 %" style per locale). */
export function formatPct(pct: number | null | undefined, locale: string): string {
  if (pct === null || pct === undefined || Number.isNaN(pct)) return NONE;
  return new Intl.NumberFormat(locale, { style: 'percent', maximumFractionDigits: 1 }).format(pct / 100);
}

/** Formats a business date for display without time-zone conversion. */
export function formatDate(isoDate: string | null | undefined, locale: string, style: 'medium' | 'short' = 'medium'): string {
  if (!isoDate || !/^\d{4}-\d{2}-\d{2}$/.test(isoDate)) return isoDate ?? NONE;
  const d = new Date(`${isoDate}T12:00:00Z`);
  return new Intl.DateTimeFormat(locale, style === 'short' ? { month: 'short', day: 'numeric', timeZone: 'UTC' } : { year: 'numeric', month: 'short', day: 'numeric', timeZone: 'UTC' }).format(d);
}

export function formatInstant(isoUtc: string | null | undefined, locale: string, timeZone: string): string {
  if (!isoUtc) return NONE;
  const d = new Date(isoUtc);
  if (Number.isNaN(d.getTime())) return isoUtc;
  return new Intl.DateTimeFormat(locale, { year: 'numeric', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit', timeZone }).format(d);
}

export function formatTime(isoUtc: string | null | undefined, locale: string, timeZone: string): string {
  if (!isoUtc) return NONE;
  const d = new Date(isoUtc);
  if (Number.isNaN(d.getTime())) return isoUtc;
  return new Intl.DateTimeFormat(locale, { hour: '2-digit', minute: '2-digit', second: '2-digit', timeZone }).format(d);
}

/** Today's business date in a time zone (Q-16 PROPOSED: the business date is today in the display time zone). */
export function todayIn(timeZone: string, now: Date = new Date()): string {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(now);
  const get = (t: string) => parts.find((p) => p.type === t)?.value ?? '';
  return `${get('year')}-${get('month')}-${get('day')}`;
}

export function addDays(isoDate: string, days: number): string {
  const d = new Date(`${isoDate}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}
