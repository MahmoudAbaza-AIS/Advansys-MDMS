// Merges message modules into src/shared/i18n/locales/*.json.
// Usage: node scripts/i18n/merge.mjs overview [--replace dashboard,ingestion]
// Objects are deep-merged; top-level keys listed in --replace are replaced instead of merged.
import { readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';

const [, , moduleName, flag, replaceList] = process.argv;
if (!moduleName) throw new Error('module name required');
const replace = new Set(flag === '--replace' && replaceList ? replaceList.split(',') : []);
const messages = (await import(`./${moduleName}.mjs`)).default;

function merge(target, source) {
  for (const [k, v] of Object.entries(source)) {
    if (v && typeof v === 'object' && !Array.isArray(v) && target[k] && typeof target[k] === 'object') merge(target[k], v);
    else target[k] = v;
  }
  return target;
}

for (const [locale, add] of Object.entries(messages)) {
  const file = resolve('src/shared/i18n/locales', `${locale}.json`);
  const current = JSON.parse(readFileSync(file, 'utf8'));
  for (const key of replace) if (key in add) delete current[key];
  for (const key of replace) if (!(key in add)) delete current[key];
  writeFileSync(file, JSON.stringify(merge(current, add), null, 2) + '\n', 'utf8');
  console.log(`${locale}: merged ${moduleName}`);
}
