// Node.js implementation of deploy/scripts/seed-demo.sh for the Compose service demo-seed.
// It uses the simulator's per-file master-data endpoints, so it needs neither curl, unzip nor Python.
// Seeds a DEMO/TEST MDMS with synthetic data. Never run against production.
// Disabled unless MDMS_SEED_DEMO=true; refused when MDMS_ENVIRONMENT=Production.

const env = process.env;
const api = (env.MDMS_API_URL || 'http://127.0.0.1:5237').replace(/\/$/, '');
const sim = (env.MDMS_SIM_URL || 'http://127.0.0.1:5080').replace(/\/$/, '');
const days = Number.parseInt(env.MDMS_SEED_DAYS || '2', 10);
const admin = env.MDMS_ADMIN_USER || 'admin';

function fail(message) {
  console.error(`ERROR: ${message}`);
  process.exit(1);
}

if ((env.MDMS_ENVIRONMENT || 'Development') === 'Production') {
  if (env.MDMS_SEED_DEMO === 'true') fail('demo seeding is refused when MDMS_ENVIRONMENT=Production.');
  console.log('Demo seeding is disabled in Production.');
  process.exit(0);
}
if (env.MDMS_SEED_DEMO !== 'true') {
  console.log('Demo seeding skipped (MDMS_SEED_DEMO is not true).');
  process.exit(0);
}
if (!env.MDMS_ADMIN_PASSWORD) fail('MDMS_SEED_DEMO=true requires MDMS_ADMIN_PASSWORD');
if (!env.MDMS_DEMO_PASSWORD) fail('MDMS_SEED_DEMO=true requires MDMS_DEMO_PASSWORD (demo users)');
if (!Number.isInteger(days) || days < 1) fail('MDMS_SEED_DAYS must be a positive integer.');

const simHeaders = env.MDMS_SIM_API_KEY ? { 'X-Api-Key': env.MDMS_SIM_API_KEY } : {};

async function call(url, init = {}, allowFailure = false) {
  const response = await fetch(url, init);
  const text = await response.text();
  if (!response.ok && !allowFailure) fail(`${init.method || 'GET'} ${url} returned HTTP ${response.status}: ${text.slice(0, 300)}`);
  return { ok: response.ok, status: response.status, text };
}

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

const login = await call(`${api}/api/v1/auth/login`, {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ username: admin, password: env.MDMS_ADMIN_PASSWORD }),
});
const token = JSON.parse(login.text).accessToken;
const auth = { Authorization: `Bearer ${token}` };
const jsonHeaders = { ...auth, 'Content-Type': 'application/json' };

const put = (path, body) => call(`${api}${path}`, { method: 'PUT', headers: jsonHeaders, body: JSON.stringify(body) });
const post = (path, body, allowFailure = false) =>
  call(`${api}${path}`, { method: 'POST', headers: jsonHeaders, body: JSON.stringify(body) }, allowFailure);

console.log('== reference data');
for (let i = 1; i <= 10; i++) {
  const code = `D${String(i).padStart(2, '0')}`;
  await put('/api/v1/districts', { code, name: `Demo district ${i}`, governorate: 'Cairo' });
}
await put('/api/v1/tariffs', { code: 'E-RES', name: 'Electricity residential (demo)', serviceType: 'E' });
await put('/api/v1/tariffs', { code: 'E-COM', name: 'Electricity commercial (demo)', serviceType: 'E' });
await put('/api/v1/tariffs', { code: 'W-RES', name: 'Water residential (demo)', serviceType: 'W' });
await put('/api/v1/tariffs', { code: 'W-COM', name: 'Water commercial (demo)', serviceType: 'W' });

console.log('== demo users');
for (const [user, role] of [['ops', 'OPS'], ['ops2', 'OPS'], ['dqa', 'DQA'], ['bil', 'BIL'], ['int', 'INT'], ['aud', 'AUD']]) {
  const result = await post('/api/v1/admin/users', {
    username: user,
    displayName: `Demo ${role} (${user})`,
    authSource: 'LOCAL',
    isActive: true,
    roles: [role],
    password: env.MDMS_DEMO_PASSWORD,
  }, true);
  if (!result.ok) console.log(`   ${user} exists (unchanged)`);
}

console.log('== fleet master data from the simulator');
for (const [file, type] of [['accounts.csv', 'ACCOUNT'], ['service_points.csv', 'SERVICE_POINT'], ['devices.csv', 'DEVICE'], ['installs.csv', 'INSTALL']]) {
  const csv = await call(`${sim}/api/v1/sim/masterdata/${file}`, { headers: simHeaders });
  const form = new FormData();
  form.append('file', new Blob([csv.text], { type: 'text/csv' }), file);
  form.append('importType', type);
  const imported = await call(`${api}/api/v1/imports`, { method: 'POST', headers: auth, body: form });
  const job = JSON.parse(imported.text).job;
  console.log(`   ${type}: ${job.status} total=${job.totalRows} created=${job.createdRows} unchanged=${job.unchangedRows} failed=${job.failedRows}`);
}

console.log(`== back-fill ${days} day(s) through the simulator`);
const dayMs = 86_400_000;
const to = new Date(Date.now() - dayMs);
const from = new Date(to.getTime() - (days - 1) * dayMs);
const iso = (d) => d.toISOString().slice(0, 10);
const backfill = { from: iso(from), to: iso(to), defectPercent: 5 };
if (env.MDMS_SEED_METERS) backfill.meters = Number.parseInt(env.MDMS_SEED_METERS, 10);
await call(`${sim}/api/v1/sim/backfill`, {
  method: 'POST',
  headers: { ...simHeaders, 'Content-Type': 'application/json' },
  body: JSON.stringify(backfill),
});
console.log(`   requested ${backfill.from} .. ${backfill.to}`);

console.log('== waiting for the worker to drain the landing backlog');
for (let attempt = 0; attempt < 720; attempt++) {
  const backlog = JSON.parse((await call(`${api}/api/v1/ingestion/backlog`, { headers: auth })).text);
  const left = backlog.landing.filter((x) => x.status === 'NEW' || x.status === 'PICKED').reduce((sum, x) => sum + x.count, 0);
  console.log(`   landing NEW/PICKED: ${left}`);
  if (left === 0) break;
  await sleep(10_000);
}
console.log(`Done. Sign in at the web application with '${admin}' or a demo user.`);
