// Fails when a Vite mode used by an npm script has no `.env.<mode>` file, or when that file is git-ignored.
// Regression guard (Phase F, 2026-12-21): `.gitignore` once ignored `.env.*`, so a clean clone had no `.env.mock`,
// `vite --mode mock` ran in real-API mode, and the CI mock end-to-end job failed against a missing API.
// Usage: node scripts/check-mode-files.mjs   (exit 0 = PASS, 1 = FAIL)
import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const pkg = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));

const modes = new Set();
for (const command of Object.values(pkg.scripts ?? {})) {
  for (const m of String(command).matchAll(/--mode[= ]([\w-]+)/g)) modes.add(m[1]);
}

/** True when git says the path is ignored; false when not ignored or when git is unavailable. */
function ignored(path) {
  try {
    execFileSync('git', ['check-ignore', '-q', path], { cwd: root, stdio: 'ignore' });
    return true; // exit 0 = ignored
  } catch (e) {
    if (e.status === 1) return false; // exit 1 = not ignored
    return false; // not a git checkout (for example an extracted release); existence is still checked
  }
}

const problems = [];
for (const mode of [...modes].sort()) {
  const file = `.env.${mode}`;
  if (!existsSync(join(root, file))) problems.push(`${file} is missing (used by --mode ${mode})`);
  else if (ignored(file)) problems.push(`${file} is git-ignored, so a clean clone will not have it (used by --mode ${mode})`);
}

if (modes.size === 0) problems.push('no --mode found in package.json scripts; the check would be empty');

if (problems.length) {
  for (const p of problems) console.error(`FAIL: ${p}`);
  process.exit(1);
}
console.log(`PASS: mode files present and tracked for: ${[...modes].sort().join(', ')}`);
