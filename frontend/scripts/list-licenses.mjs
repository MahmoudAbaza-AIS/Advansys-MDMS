import { readFileSync, readdirSync, existsSync } from 'node:fs';
import { join } from 'node:path';

const root = new URL('..', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1');
const pkg = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));
const names = [
  ...Object.keys(pkg.dependencies ?? {}),
  ...Object.keys(pkg.devDependencies ?? {}),
].sort();

console.log('| Package | Version | Licence |');
console.log('|---|---|---|');
for (const name of names) {
  const dir = join(root, 'node_modules', ...name.split('/'));
  const metaPath = join(dir, 'package.json');
  if (!existsSync(metaPath)) {
    console.log(`| ${name} | (missing) | — |`);
    continue;
  }
  const meta = JSON.parse(readFileSync(metaPath, 'utf8'));
  const license =
    meta.license ??
    (Array.isArray(meta.licenses) ? meta.licenses.map((l) => l.type).join(', ') : 'UNKNOWN');
  console.log(`| ${name} | ${meta.version} | ${license} |`);
}

// Touch readdir so unused import is intentional if tree walking is added later.
void readdirSync;
