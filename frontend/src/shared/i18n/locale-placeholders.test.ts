import { describe, expect, it } from 'vitest';
import en from './locales/en.json';
import ar from './locales/ar.json';
import fr from './locales/fr.json';
import zh from './locales/zh-Hans.json';
import es from './locales/es.json';
import ur from './locales/ur.json';

type Tree = { [k: string]: string | Tree };

function flatten(tree: Tree, prefix = '', out: Record<string, string> = {}): Record<string, string> {
  for (const [k, v] of Object.entries(tree)) {
    if (typeof v === 'string') out[prefix + k] = v;
    else flatten(v, `${prefix}${k}.`, out);
  }
  return out;
}

const placeholders = (s: string) => [...s.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();

describe('locale placeholders', () => {
  const source = flatten(en as Tree);
  for (const [locale, messages] of Object.entries({ ar, fr, 'zh-Hans': zh, es, ur })) {
    it(`${locale} uses the same placeholders as English`, () => {
      const target = flatten(messages as Tree);
      const diff = Object.keys(source).filter((k) => k in target && placeholders(source[k]!).join(',') !== placeholders(target[k]!).join(','));
      expect(diff).toEqual([]);
    });
  }

  it('marks non-English locales as machine-assisted and needing native review', () => {
    for (const messages of [ar, fr, zh, es, ur] as { _meta: { review: string; translation: string } }[]) {
      expect(messages._meta.review).toBe('needs native review');
      expect(messages._meta.translation).toBe('machine-assisted');
    }
  });
});
