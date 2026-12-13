import { describe, expect, it } from 'vitest';
import { formatBusinessDate, formatPercent } from './dates';

describe('dates formatting', () => {
  it('leaves business dates as date-only strings', () => {
    expect(formatBusinessDate('2026-04-24')).toBe('2026-04-24');
  });

  it('does not present null completeness as zero', () => {
    expect(formatPercent(null)).toBe('—');
  });
});
