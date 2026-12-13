import { describe, expect, it } from 'vitest';
import { isRtl, localeParityReport } from './index';

describe('locale parity', () => {
  it('has no missing or extra keys vs English', () => {
    const report = localeParityReport();
    for (const entry of report) {
      expect(entry.missing, `${entry.locale} missing`).toEqual([]);
      expect(entry.extra, `${entry.locale} extra`).toEqual([]);
    }
  });

  it('marks Arabic and Urdu as RTL', () => {
    expect(isRtl('ar')).toBe(true);
    expect(isRtl('ur')).toBe(true);
    expect(isRtl('en')).toBe(false);
    expect(isRtl('zh-Hans')).toBe(false);
  });
});
