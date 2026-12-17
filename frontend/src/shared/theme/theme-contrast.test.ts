import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

/** Parses `--name: light-dark(#light, #dark)` pairs and plain `--name: #hex` tokens from tokens.css. */
function readTokens(): Record<string, { light: string; dark: string }> {
  const css = readFileSync(resolve(process.cwd(), 'src/shared/theme/tokens.css'), 'utf8');
  const out: Record<string, { light: string; dark: string }> = {};
  for (const m of css.matchAll(/--([a-z0-9-]+):\s*light-dark\((#[0-9a-f]{6}),\s*(#[0-9a-f]{6})\)/gi)) {
    out[m[1]!] = { light: m[2]!, dark: m[3]! };
  }
  for (const m of css.matchAll(/--([a-z0-9-]+):\s*(#[0-9a-f]{6});/gi)) {
    out[m[1]!] ??= { light: m[2]!, dark: m[2]! };
  }
  return out;
}

function luminance(hex: string): number {
  const c = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255);
  const [r, g, b] = c.map((v) => (v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4)) as [number, number, number];
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

export function contrast(a: string, b: string): number {
  const [x, y] = [luminance(a), luminance(b)].sort((p, q) => q - p) as [number, number];
  return (x + 0.05) / (y + 0.05);
}

const t = readTokens();
const TEXT = ['ink', 'mut', 'brand', 'red', 'warn', 'ok', 'info', 'el', 'wa', 'q-v', 'q-e', 'q-d', 'q-r', 'q-p'];
const CHIPS = ['q-v', 'q-e', 'q-d', 'q-r', 'q-p', 'red', 'warn'];

describe('Advansys theme tokens meet WCAG AA', () => {
  it('defines the Advansys brand colours', () => {
    expect(t.navy?.light).toBe('#092055');
    expect(t.royal?.light).toBe('#2050f0');
    expect(t.cyan?.light).toBe('#00c0e0');
    expect(t.grey?.light).toBe('#efefef');
  });

  for (const scheme of ['light', 'dark'] as const) {
    for (const surface of ['bg', 'card', 'hi']) {
      it.each(TEXT)(`%s text on --${surface} (${scheme}) >= 4.5:1`, (name) => {
        expect(contrast(t[name]![scheme], t[surface]![scheme])).toBeGreaterThanOrEqual(4.5);
      });
    }

    it.each(CHIPS)(`--bg text on --%s chip (${scheme}) >= 4.5:1`, (name) => {
      expect(contrast(t.bg![scheme], t[name]![scheme])).toBeGreaterThanOrEqual(4.5);
    });

    it(`primary button text (${scheme}) >= 4.5:1`, () => {
      expect(contrast(t['brand-ink']![scheme], t.brand![scheme])).toBeGreaterThanOrEqual(4.5);
    });
  }
});
