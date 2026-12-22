// Native-language review packet (decision 21, Phase F WP-08).
// Writes to docs/project/evidence/i18n-review/:
//   00-glossary.csv            domain terms with the current translation in every locale (review these first)
//   <locale>.csv               key, English source, current translation, screen, screenshot, check flag
//   formats.md                 numbers, percentages, dates and times exactly as the app formats them (Africa/Cairo)
//   summary.md                 missing keys, extra keys and values still identical to English, per locale
// Does not change any locale file and never touches `_meta.review` (only reviewers may change it).
// Usage: node scripts/i18n/review-packet.mjs [--check]   (--check: exit 1 on missing keys or unexplained English)
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const frontend = join(here, '..', '..');
const localesDir = join(frontend, 'src', 'shared', 'i18n', 'locales');
const outDir = join(frontend, '..', 'docs', 'project', 'evidence', 'i18n-review');
const LOCALES = ['ar', 'ur', 'fr', 'es', 'zh-Hans'];

const read = (l) => JSON.parse(readFileSync(join(localesDir, `${l}.json`), 'utf8'));
const flatten = (o, p = '') =>
  Object.entries(o).flatMap(([k, v]) => (v && typeof v === 'object' ? flatten(v, `${p}${k}.`) : [[`${p}${k}`, String(v)]]));

/** Namespaces (first key segment) mapped to the screen where the text appears. */
const SCREENS = {
  app: 'Shell (header, navigation, footer)', auth: 'Sign-in', errors: 'Any screen (error messages)', states: 'Any screen (empty/loading states)',
  placeholders: 'Forms (placeholders)', common: 'Any screen (buttons, labels)', nav: 'Navigation menu', dashboard: 'Overview › Dashboard',
  defects: 'Overview › Dashboard (HES defects)', search: 'Overview › Search', list: 'Any list (paging, filters)', service: 'Master data (service types)',
  field: 'Master data forms (field labels)', statusLabel: 'Any list (status badges)', premise: 'Master data › Service points', meters: 'Master data › Meters',
  meter360: 'Master data › Meter 360°', sp: 'Master data › Service points', sp360: 'Master data › Service point 360°', inst: 'Master data › Installations',
  instForm: 'Master data › Installation form', cfg: 'Master data › Device configurations', acc: 'Master data › Accounts', imp: 'Master data › Imports',
  severity: 'Any list (severity)', ing: 'Measurement data › Ingestion', meas: 'Measurement data › Measurements', measDlg: 'Measurement data › Measurement editor',
  exc: 'Measurement data › Exceptions', excDlg: 'Measurement data › Exception dialog', vee: 'Measurement data › VEE rules', events: 'Measurement data › Device events',
  cmd: 'Measurement data › Remote commands', changeType: 'Measurement data › Change history', chart: 'Charts (all screens)', usage: 'Downstream › Usage',
  usageDlg: 'Downstream › Usage dialog', billing: 'Downstream › Billing delivery', ops: 'Downstream › Interfaces', reports: 'Downstream › Reports',
  users: 'Administration › Users', roles: 'Administration › Roles', settings: 'Administration › Settings', audit: 'Administration › Audit log',
  trace: 'Administration › Traceability',
};

/** Screenshots in docs/project/evidence/screenshots that show a namespace in a locale. */
const SHOTS = {
  dashboard: (l) => (l === 'ar' || l === 'ur' ? `overview-dashboard-${l}.png` : ''),
  app: (l) => (l === 'ar' || l === 'ur' ? `overview-dashboard-${l}.png` : ''),
  nav: (l) => (l === 'ar' || l === 'ur' ? `overview-dashboard-${l}.png` : ''),
  settings: (l) => (l === 'ar' || l === 'ur' ? `modules-settings-${l}.png` : ''),
};

/** Values allowed to equal English: product name, units, codes, formats and symbols. Each entry carries its reason. */
const SAME_AS_ENGLISH_OK = [
  [/^Advansys MDMS$/, 'product name'],
  [/^(kWh|kvarh|kW|kVA|MWh|m³|m3|L|V|A|Hz|%|UTC|ID|IMD|VEE|HES|MDMS|CSV|XLSX|JSON|API|REST|OIDC|SSO|JWT|PII|DST|SLA)$/i, 'unit, acronym or format name'],
  [/^[A-Z0-9_.:-]{1,12}$/, 'code (upper case, no spaces)'],
  [/^[\d\s.,:/%°+\-–—()#]*$/, 'numbers or symbols only'],
  [/^\{[\w.]+\}$/, 'placeholder only'],
  [/^(Keycloak|Microsoft Entra ID|AD FS|PostgreSQL|SQL Server|Oracle|ODBC|ECharts|Africa\/Cairo|Manrope)$/i, 'product or proper name'],
  [/^(English|العربية|Français|简体中文|Español|اردو)$/, 'language name shown in its own language'],
];

/**
 * Words spelled the same in English and the target language (cognates). Listed per locale so a reviewer can confirm
 * them; each still appears in the locale CSV with this reason. Probable anglicisms are NOT listed here and stay findings.
 */
const COGNATES = {
  fr: ['Modules', 'Actions', 'Page {page}', 'Installations', 'Configurations', 'Exceptions', 'Interfaces', 'Administration', 'Date', 'Configuration',
    'Service', 'District', 'Latitude', 'Longitude', 'Source', 'E-mail', 'Final', 'Info', 'Commercial', 'Total', 'Version', 'Message', '{n} min', 'Type',
    'Interface', 'Note', 'Exception {status}', 'Correction', 'Transactions', 'Transaction', '{n} messages', 'Messages', 'exceptions', 'messages', 'Local',
    'Code', 'Description', 'Permissions', 'Permission', 'Table', 'Action'],
  es: ['Roles', 'No', 'Interfaces', 'Firmware', 'Final', 'Error', 'Info', 'Industrial', 'Total', '{n} min', 'Original', '{n} d', 'Local'],
};

const why = (v, locale) => SAME_AS_ENGLISH_OK.find(([re]) => re.test(v.trim()))?.[1]
  ?? (COGNATES[locale]?.includes(v.trim()) ? 'cognate: same spelling in the target language, reviewer to confirm' : undefined);
const csv = (rows) => '﻿' + rows.map((r) => r.map((c) => `"${String(c ?? '').replaceAll('"', '""')}"`).join(',')).join('\r\n') + '\r\n';

const en = Object.fromEntries(flatten(read('en')).filter(([k]) => !k.startsWith('_meta.')));
const enKeys = Object.keys(en);
mkdirSync(outDir, { recursive: true });

const summary = [];
let problems = 0;
const data = {};
for (const l of LOCALES) {
  const raw = read(l);
  const t = Object.fromEntries(flatten(raw).filter(([k]) => !k.startsWith('_meta.')));
  data[l] = t;
  const missing = enKeys.filter((k) => !(k in t));
  const extra = Object.keys(t).filter((k) => !(k in en));
  const same = enKeys.filter((k) => k in t && t[k] === en[k] && en[k].trim() !== '');
  const unexplained = same.filter((k) => !why(en[k], l));
  problems += missing.length + unexplained.length;
  const rows = [['key', 'english', 'translation', 'screen', 'screenshot', 'check']];
  for (const k of enKeys) {
    const ns = k.split('.')[0];
    const shot = SHOTS[ns]?.(l) ?? '';
    let check = '';
    if (!(k in t)) check = 'MISSING';
    else if (t[k] === en[k] && en[k].trim() !== '') check = why(en[k], l) ? `same as English (${why(en[k], l)})` : 'SAME AS ENGLISH - review';
    rows.push([k, en[k], t[k] ?? '', SCREENS[ns] ?? ns, shot ? `../screenshots/${shot}` : '', check]);
  }
  writeFileSync(join(outDir, `${l}.csv`), csv(rows));
  summary.push({ l, keys: Object.keys(t).length, missing, extra, same, unexplained, meta: raw._meta ?? {} });
}

// Glossary: domain terms first, with the key each term is taken from.
const TERMS = [
  ['Meter', 'nav.meters'], ['Service point', 'nav.servicePoints'], ['Interval', 'meter360.columns.interval'], ['Exception', 'nav.exceptions'],
  ['Determinant', 'usageDlg.determinant'], ['IMD (interval meter data)', 'excDlg.imd'], ['VEE (validation, estimation, editing)', 'nav.vee'],
  ['Installation', 'nav.installations'], ['Account', 'nav.accounts'], ['Register read', 'field.register'], ['Estimation', 'excDlg.estimate'],
  ['Usage transaction', 'nav.usage'], ['Billing delivery', 'nav.billing'], ['Device event', 'nav.events'], ['Remote command', 'nav.commands'],
];
const g = [['term', 'source key', 'english', ...LOCALES]];
for (const [term, key] of TERMS) g.push([term, key in en ? key : `${key} (key not found)`, en[key] ?? '', ...LOCALES.map((l) => data[l][key] ?? '')]);
writeFileSync(join(outDir, '00-glossary.csv'), csv(g));

// Formats exactly as the app renders them.
const fmt = await import(pathToFileURL(join(frontend, 'src', 'shared', 'formatting', 'format.ts')).href);
const tz = 'Africa/Cairo';
const samples = [
  ['formatNumber(1234567.891, 2)', (l) => fmt.formatNumber(1234567.891, l, 2)],
  ['formatPct(96.4)', (l) => fmt.formatPct(96.4, l)],
  ['formatDate("2026-10-29")', (l) => fmt.formatDate('2026-10-29', l)],
  ['formatDate("2026-10-29", "short")', (l) => fmt.formatDate('2026-10-29', l, 'short')],
  ['formatInstant 2026-04-23T22:30Z (night of the April 2026 clock change)', (l) => fmt.formatInstant('2026-04-23T22:30:00Z', l, tz)],
  ['formatInstant 2026-10-29T21:30Z (25-hour day, 29 October 2026)', (l) => fmt.formatInstant('2026-10-29T21:30:00Z', l, tz)],
  ['formatTime 2026-12-21T08:05:09Z', (l) => fmt.formatTime('2026-12-21T08:05:09Z', l, tz)],
];
const all = ['en', ...LOCALES];
const f = [
  '# Number and date formats as rendered by the frontend',
  '',
  `Generated ${new Date().toISOString().slice(0, 10)} by \`frontend/scripts/i18n/review-packet.mjs\` with the app's own functions in`,
  '`src/shared/formatting/format.ts`, display time zone `Africa/Cairo`, on Node ' + process.version + ` (ICU ${process.versions.icu}).`,
  'Browsers use their own ICU data; Chrome and Node share the CLDR source, so differences are rare but possible.',
  '',
  `| Sample | ${all.join(' | ')} |`,
  `|---|${all.map(() => '---').join('|')}|`,
  ...samples.map(([name, fn]) => `| ${name} | ${all.map((l) => `\`${fn(l)}\``).join(' | ')} |`),
  '',
  'Questions for the Arabic and Urdu reviewers (generated from the output above):',
  ...['ar', 'ur'].map((l) => {
    const sample = fmt.formatNumber(1234567.891, l, 2);
    const digits = /[٠-٩]/.test(sample) ? 'Arabic-Indic digits (٠١٢…)' : /[۰-۹]/.test(sample) ? 'Extended Arabic-Indic digits (۰۱۲…)' : 'Western digits (0–9)';
    const tick = '`';
    return `- ${l}: numbers render with ${digits}, for example ${tick}${sample}${tick}. Is that wanted? The numbering system can be set per locale (for example ${tick}${l}-u-nu-arab${tick} or ${tick}${l}-u-nu-latn${tick}); stored values are unaffected.`;
  }),
  '- Date order, month names and the AM/PM markers come from CLDR for each locale. Please confirm they read naturally.',
  '- Times are shown in the display time zone (default Africa/Cairo); the two April and October samples show the clock-change days.',
];
writeFileSync(join(outDir, 'formats.md'), f.join('\n') + '\n');

const s = [
  '# Native-language review packet: summary',
  '',
  `Generated ${new Date().toISOString().slice(0, 10)} by \`frontend/scripts/i18n/review-packet.mjs\`. English keys: ${enKeys.length} (excluding \`_meta\`).`,
  'Files: `00-glossary.csv` (review first), one CSV per locale (UTF-8 with BOM, opens in Excel), `formats.md`.',
  'The `_meta.review` flag in each locale file is left unchanged; only the reviewers may change it.',
  '',
  '| Locale | Keys | Missing | Extra | Same as English | Of which unexplained | `_meta.review` |',
  '|---|---|---|---|---|---|---|',
  ...summary.map((x) => `| ${x.l} | ${x.keys} | ${x.missing.length} | ${x.extra.length} | ${x.same.length} | ${x.unexplained.length} | ${x.meta.review ?? '—'} |`),
  '',
  ...summary.flatMap((x) => (x.missing.length || x.unexplained.length || x.extra.length
    ? [`## ${x.l}`, '', ...x.missing.map((k) => `- MISSING \`${k}\``), ...x.extra.map((k) => `- EXTRA \`${k}\``), ...x.unexplained.map((k) => `- SAME AS ENGLISH \`${k}\`: "${en[k]}"`), '']
    : [])),
  `Result: ${problems === 0 ? 'PASS (no missing keys, no unexplained English values)' : `FAIL (${problems} finding(s))`}`,
];
writeFileSync(join(outDir, 'summary.md'), s.join('\n') + '\n');
console.log(s.slice(6, 6 + 2 + summary.length).join('\n'));
console.log(s.at(-1));
if (process.argv.includes('--check') && problems > 0) process.exit(1);
