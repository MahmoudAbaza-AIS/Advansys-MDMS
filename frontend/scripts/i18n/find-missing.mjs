// Lists translation keys referenced in src that are absent from en.json, and dynamic key expressions.
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { join, basename } from 'node:path';

const en = JSON.parse(readFileSync('src/shared/i18n/locales/en.json', 'utf8'));
function get(k) {
  let o = en;
  for (const p of k.split('.')) {
    if (o == null || typeof o !== 'object' || !(p in o)) return undefined;
    o = o[p];
  }
  return o;
}
const files = [];
(function walk(d) {
  for (const f of readdirSync(d)) {
    const p = join(d, f);
    if (statSync(p).isDirectory()) walk(p);
    else if (/\.(vue|ts)$/.test(f) && !f.endsWith('.test.ts')) files.push(p);
  }
})('src');
const miss = new Set();
const dyn = new Set();
const bt = String.fromCharCode(96);
for (const f of files) {
  const s = readFileSync(f, 'utf8');
  for (const m of s.matchAll(/(?:\bt|\$t|te)\(\s*'([A-Za-z0-9_.-]+)'/g)) if (typeof get(m[1]) !== 'string') miss.add(m[1]);
  const re = new RegExp('(?:\\bt|\\$t|te)\\(\\s*' + bt + '([^' + bt + ']*)' + bt, 'g');
  for (const m of s.matchAll(re)) {
    const prefix = m[1].split('${')[0];
    if (typeof get(prefix.replace(/\.$/, '')) !== 'object') dyn.add(`${m[1]}  <- ${basename(f)}`);
  }
  // keys passed as string literals to t elsewhere, e.g. arrays of decision keys
  for (const m of s.matchAll(/'((?:settings|roles|users|usage|reports|audit|trace|ops|billing|usageDlg)\.[A-Za-z0-9_.-]+)'/g)) {
    if (typeof get(m[1]) !== 'string') miss.add(m[1]);
  }
}
console.log([...miss].sort().join('\n'));
console.log('--- DYNAMIC');
console.log([...dyn].sort().join('\n'));
console.log('missing', miss.size);
for (const p of process.argv.slice(2)) console.log(p, JSON.stringify(get(p)));
