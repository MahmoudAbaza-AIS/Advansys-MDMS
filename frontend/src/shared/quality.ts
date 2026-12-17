import type { DailyValue } from '@/shared/api/types';

/** Quality flags (prototype V/E/D/R/P) and their CSS tokens. */
export type QualityFlag = 'V' | 'E' | 'D' | 'R' | 'P' | 'M';

export const QUALITY_TOKEN: Record<QualityFlag, string> = {
  V: '--q-v',
  E: '--q-e',
  D: '--q-d',
  R: '--q-r',
  P: '--q-p',
  M: '--line',
};

/** Worst quality of a day (prototype 30-day chart colour): R > P > D > E > V; M = no data. */
export function dayQuality(d: DailyValue | undefined): QualityFlag {
  if (!d) return 'M';
  if (d.status === 'REJECTED' || d.rejectedCount > 0) return 'R';
  if (d.status === 'PENDING' || d.missingCount > 0) return 'P';
  if (d.editedCount > 0) return 'D';
  if (d.estimatedCount > 0) return 'E';
  return 'V';
}

export function cssVar(name: string): string {
  return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || '#888';
}

/** Chip tone for common statuses (semantic colours from tokens.css). */
export function statusTone(status: string | null | undefined): '' | 'ok' | 'warn' | 'bad' {
  switch ((status ?? '').toUpperCase()) {
    case 'ACTIVE':
    case 'INSTALLED':
    case 'FINAL':
    case 'VALID':
    case 'DONE':
    case 'DELIVERED':
    case 'ACKED':
    case 'RESOLVED':
      return 'ok';
    case 'PENDING':
    case 'PENDING_INSTALL':
    case 'HELD':
    case 'PARTIAL':
    case 'OPEN':
    case 'ASSIGNED':
    case 'IN_PROGRESS':
    case 'WARNING':
      return 'warn';
    case 'FAULTY':
    case 'FAILED':
    case 'REJECTED':
    case 'ERROR':
    case 'DEAD':
      return 'bad';
    default:
      return '';
  }
}
