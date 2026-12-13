import { describe, expect, it } from 'vitest';
import { can, canAny } from './capabilities';

describe('can', () => {
  it('allows when no permission required', () => {
    expect(can([], undefined)).toBe(true);
    expect(can(undefined, undefined)).toBe(true);
  });

  it('denies when permissions missing', () => {
    expect(can([], 'md.edit')).toBe(false);
    expect(can(['report.view'], 'md.edit')).toBe(false);
  });

  it('allows when all required present', () => {
    expect(can(['md.edit', 'inst.edit'], 'md.edit')).toBe(true);
    expect(can(['md.edit', 'inst.edit'], ['md.edit', 'inst.edit'])).toBe(true);
  });

  it('requires every permission in an array', () => {
    expect(can(['md.edit'], ['md.edit', 'inst.edit'])).toBe(false);
  });
});

describe('canAny', () => {
  it('returns true when any listed permission is present', () => {
    expect(canAny(['exc.work'], ['exc.work', 'exc.assign'])).toBe(true);
  });
});
