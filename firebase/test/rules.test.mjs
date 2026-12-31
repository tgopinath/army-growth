// Realtime Database rules tests for Army Growth's block (ag_*), run on the emulator against the
// stand-in shared rules + our block:   sh scripts/rules/test-rules.sh
// Plain node:test + fetch, no npm packages. The trophy maths mirrors League.cs.
import { test, beforeEach } from 'node:test';
import assert from 'node:assert/strict';
import { seasonTable } from '../../scripts/rules/season-table.mjs';

const HOST = process.env.FIREBASE_DATABASE_EMULATOR_HOST || '127.0.0.1:9000';
const NS = 'demo-army-growth-default-rtdb';
const SV = { '.sv': 'timestamp' };
const W0 = 345600000, WEEK = 604800000, DAY = 86400000;
const STARTER = '1:S112P312W232G142M351T061D272W181W381T491'; // BaseRules.Starter

function token(uid) {
  const b64 = (o) => Buffer.from(JSON.stringify(o)).toString('base64url');
  const now = Math.floor(Date.now() / 1000);
  return b64({ alg: 'none', typ: 'JWT' }) + '.' + b64({
    sub: uid, user_id: uid, iat: now, exp: now + 3600, aud: 'demo-army-growth',
    iss: 'https://securetoken.google.com/demo-army-growth', firebase: { sign_in_provider: 'anonymous', identities: {} },
  }) + '.';
}

async function call(who, method, path, body, query = '') {
  const url = `http://${HOST}/${path}.json?ns=${NS}` + (who && who !== 'owner' ? `&auth=${token(who)}` : '') + query;
  const headers = { 'Content-Type': 'application/json' };
  if (who === 'owner') headers.Authorization = 'Bearer owner';
  const r = await fetch(url, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  const text = await r.text();
  return { status: r.status, body: text ? JSON.parse(text) : null };
}
const ok = async (p, why = '') => { const r = await p; assert.equal(r.status, 200, why + ' ' + JSON.stringify(r.body)); return r.body; };
const denied = async (p, why = 'expected the rules to refuse this') => { const r = await p; assert.notEqual(r.status, 200, why); };

// ---------------------------------------------------------------- League.cs, mirrored
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const trunc = Math.trunc;
const winBase = (a, d) => clamp(30 + trunc((d - a) / 12), 10, 50);
const lossBase = (a, d) => clamp(20 + trunc((a - d) / 15), 5, 35);
const attackDelta = (a, d, st) => (st <= 0 ? -lossBase(a, d) : trunc((winBase(a, d) * (Math.min(st, 3) + 1) + 3) / 4));
const defenseDelta = (a, d, st) => (st <= 0 ? trunc((lossBase(a, d) + 1) / 2) : -attackDelta(a, d, st));

const now = () => Date.now();
const SEASON = new Date().toISOString().slice(0, 7);
const PREV = (() => { const d = new Date(); d.setUTCDate(1); d.setUTCMonth(d.getUTCMonth() - 1); return d.toISOString().slice(0, 7); })();
const week = () => Math.floor((now() - W0) / WEEK);
const day = () => Math.floor(now() / DAY);

const ATT = 'attackerUid1', DEF = 'defenderUid2', THIRD = 'thirdUid3';
const NAMES = { [ATT]: 'Iron Falcon 42', [DEF]: 'Swift Tiger 17', [THIRD]: 'Bold Bear 99' };

async function rating(uid, t = 0, c = '') {
  await ok(call(uid, 'PUT', `ag_rating/${SEASON}/${uid}`, { t, n: NAMES[uid], c }), 'rating');
}
async function publish(uid, v = 1, layout = STARTER, t = 0, c = '') {
  await ok(call(uid, 'PUT', `ag_bases/${uid}`, { v, l: layout, t, s: SEASON, n: NAMES[uid], c, ts: SV }), 'base');
}

/** The multi-path update the game sends for a raid (ArenaService.CommitRaid). */
function raidUpdate({ att = ATT, def = DEF, v = 1, st = 2, pct = 80, hq = true, atr = 0, dtr = 0, layout = STARTER, n = 1, c = '', over = {}, drop = [] } = {}) {
  const id = `${att}_${def}_${v}`;
  const dt = over.dt ?? attackDelta(atr, dtr, st);
  const ddt = over.ddt ?? defenseDelta(atr, dtr, st);
  const l = over.l ?? (st > 0 ? Math.floor(120 * st / 3) : 0);
  const rec = {
    a: att, d: def, v, s: SEASON, w: week(), c, an: NAMES[att], dn: NAMES[def], st, pct, hq, dt, ddt, atr, dtr, l,
    b: layout, r: 'Ga0b', e: 600, sd: 7, tr: 40, dps: 3040, h: 123456, ts: SV, ...(over.rec || {}),
  };
  const upd = {
    [`ag_raids/${id}`]: rec,
    [`ag_def/${def}/${id}`]: { an: rec.an, st: rec.st, pct: rec.pct, dt: rec.ddt, l: rec.l, s: SEASON, ts: SV },
    [`ag_rl/${att}`]: { t: SV, d: day(), n },
    [`ag_rating/${SEASON}/${att}/t`]: Math.max(0, atr + rec.dt),
    [`ag_rating/${SEASON}/${att}/lr`]: id,
    ...(over.upd || {}),
  };
  for (const k of drop) delete upd[k];
  return { id, upd, rec };
}

async function arena() {
  await rating(ATT);
  await rating(DEF);
  await publish(DEF);
}

beforeEach(async () => {
  await ok(call('owner', 'PUT', '', null));
  await ok(call('owner', 'PUT', 'ag_meta/season', seasonTable(2025, 2031)));
});

// ---------------------------------------------------------------- basics

test('signed-out visitors can do nothing', async () => {
  await denied(call(null, 'GET', 'ag_bases'));
  await denied(call(null, 'PUT', `ag_rating/${SEASON}/x`, { t: 0, n: 'Iron Falcon 42', c: '' }));
  await denied(call(null, 'GET', `ag_city/${week()}`));
});

test('ag_meta is read-only for players', async () => {
  await ok(call(ATT, 'GET', 'ag_meta/season'));
  await denied(call(ATT, 'PUT', 'ag_meta/season/2099-01', { a: 0, b: 9e15 }));
});

test('player record: own only, patterns, city changes once a week', async () => {
  await ok(call(ATT, 'PUT', `ag_players/${ATT}`, { n: NAMES[ATT], c: 'chennai', w: week() }));
  await denied(call(DEF, 'PUT', `ag_players/${ATT}`, { n: NAMES[DEF], c: 'mumbai', w: week() }), 'someone else');
  await denied(call(ATT, 'PUT', `ag_players/${ATT}`, { n: NAMES[ATT], c: 'mumbai', w: week() }), 'second change this week');
  await denied(call(DEF, 'PUT', `ag_players/${DEF}`, { n: 'hello world', c: '', w: week() }), 'free text name');
  await denied(call(DEF, 'PUT', `ag_players/${DEF}`, { n: NAMES[DEF], c: 'Chennai!', w: week() }), 'city id pattern');
  await denied(call(DEF, 'PUT', `ag_players/${DEF}`, { n: NAMES[DEF], c: 'goa', w: week() + 1 }), 'future week');
  await ok(call(DEF, 'PUT', `ag_players/${DEF}`, { n: NAMES[DEF], c: 'goa', w: week() }));
  await denied(call(DEF, 'PUT', `ag_players/${DEF}`, { n: NAMES[DEF], c: 'goa', w: week(), x: 1 }), 'extra field');
});

// ---------------------------------------------------------------- ratings

test('a new month starts at most at the floor or the halved carry-over', async () => {
  await ok(call(ATT, 'PUT', `ag_rating/${SEASON}/${ATT}`, { t: 400, n: NAMES[ATT], c: '' }));
  await denied(call(DEF, 'PUT', `ag_rating/${SEASON}/${DEF}`, { t: 401, n: NAMES[DEF], c: '' }), 'no previous month');
  await ok(call('owner', 'PUT', `ag_rating/${PREV}/${DEF}`, { t: 2000, n: NAMES[DEF], c: '' }));
  await denied(call(DEF, 'PUT', `ag_rating/${SEASON}/${DEF}`, { t: 1300, n: NAMES[DEF], c: '', p: PREV }), 'more than the carry-over');
  await ok(call(DEF, 'PUT', `ag_rating/${SEASON}/${DEF}`, { t: 1200, n: NAMES[DEF], c: '', p: PREV }));
  await denied(call(THIRD, 'PUT', `ag_rating/${SEASON}/${ATT}`, { t: 0, n: NAMES[THIRD], c: '' }), 'someone else');
  await denied(call(THIRD, 'PUT', `ag_rating/2020-01/${THIRD}`, { t: 0, n: NAMES[THIRD], c: '' }), 'month not live');
  await denied(call(THIRD, 'PUT', `ag_rating/2099-01/${THIRD}`, { t: 0, n: NAMES[THIRD], c: '' }), 'future month');
});

test('trophies never change without a raid record', async () => {
  await arena();
  await denied(call(ATT, 'PATCH', `ag_rating/${SEASON}/${ATT}`, { t: 50 }), 'plain edit');
  await denied(call(ATT, 'PATCH', `ag_rating/${SEASON}/${ATT}`, { t: 50, lr: 'made_up_1' }), 'unknown raid');
  await ok(call(ATT, 'PATCH', `ag_rating/${SEASON}/${ATT}`, { c: 'pune' }), 'city change keeps trophies');
  const { id, upd } = raidUpdate();
  await ok(call(ATT, 'PATCH', '', upd));
  const t = await ok(call(ATT, 'GET', `ag_rating/${SEASON}/${ATT}/t`));
  await denied(call(ATT, 'PATCH', `ag_rating/${SEASON}/${ATT}`, { t: t + 30, lr: 'x' }), 'bump with a made-up raid');
  await denied(call(ATT, 'PATCH', `ag_rating/${SEASON}/${ATT}`, { t: t + 30, lr: id }), 'bump re-using a raid');
});

// ---------------------------------------------------------------- bases

test('bases: owner writes, trophies mirror the rating, versions move with the layout', async () => {
  await ok(call('owner', 'PUT', `ag_rating/${PREV}/${DEF}`, { t: 200, n: NAMES[DEF], c: '' }));
  await ok(call(DEF, 'PUT', `ag_rating/${SEASON}/${DEF}`, { t: 300, n: NAMES[DEF], c: '' }));
  await denied(call(DEF, 'PUT', `ag_bases/${DEF}`, { v: 1, l: STARTER, t: 999, s: SEASON, n: NAMES[DEF], c: '', ts: SV }), 'wrong trophies');
  await denied(call(DEF, 'PUT', `ag_bases/${DEF}`, { v: 2, l: STARTER, t: 300, s: SEASON, n: NAMES[DEF], c: '', ts: SV }), 'first version must be 1');
  await publish(DEF, 1, STARTER, 300);
  await denied(call(ATT, 'PUT', `ag_bases/${DEF}`, { v: 2, l: '1:', t: 300, s: SEASON, n: NAMES[ATT], c: '', ts: SV }), 'someone else');
  await denied(call(DEF, 'PATCH', `ag_bases/${DEF}`, { l: '1:W001' }), 'layout change without a new version');
  await denied(call(DEF, 'PATCH', `ag_bases/${DEF}`, { v: 3, l: '1:W001' }), 'version jump');
  await denied(call(DEF, 'PATCH', `ag_bases/${DEF}`, { v: 2, l: '1:Q001' }), 'bad piece');
  await denied(call(DEF, 'PATCH', `ag_bases/${DEF}`, { v: 2, l: '1:' + 'W001'.repeat(31) }), 'too long');
  await ok(call(DEF, 'PATCH', `ag_bases/${DEF}`, { v: 2, l: '1:W001', ts: SV }));
  const list = await ok(call(ATT, 'GET', 'ag_bases', undefined, '&orderBy=%22t%22&startAt=0&endAt=500&limitToFirst=20'));
  assert.ok(list[DEF], 'others can search bases by trophies');
});

// ---------------------------------------------------------------- raids

test('a valid raid saves in one write, readable by both players only', async () => {
  await arena();
  const { id, upd, rec } = raidUpdate();
  await ok(call(ATT, 'PATCH', '', upd));
  assert.equal((await ok(call(DEF, 'GET', `ag_raids/${id}`))).st, 2);
  assert.equal((await ok(call(ATT, 'GET', `ag_raids/${id}`))).dt, rec.dt);
  await denied(call(THIRD, 'GET', `ag_raids/${id}`), 'stranger');
  await denied(call(THIRD, 'GET', 'ag_raids'), 'no listing');
  const log = await ok(call(DEF, 'GET', `ag_def/${DEF}`, undefined, '&orderBy=%22ts%22&limitToLast=30'));
  assert.equal(log[id].dt, rec.ddt);
  await denied(call(ATT, 'GET', `ag_def/${DEF}`), 'only the defender reads the log');
  assert.equal(await ok(call(ATT, 'GET', `ag_rating/${SEASON}/${ATT}/t`)), rec.dt);
});

test('one raid result per raider and base version', async () => {
  await arena();
  await ok(call(ATT, 'PATCH', '', raidUpdate().upd));
  await ok(call('owner', 'PATCH', `ag_rl/${ATT}`, { t: now() - 60000 }));
  const t = await ok(call(ATT, 'GET', `ag_rating/${SEASON}/${ATT}/t`));
  await denied(call(ATT, 'PATCH', '', raidUpdate({ atr: t, n: 2 }).upd), 'same base version again');
  await ok(call(DEF, 'PATCH', `ag_bases/${DEF}`, { v: 2, l: '1:W001', ts: SV }));
  await ok(call(ATT, 'PATCH', '', raidUpdate({ v: 2, atr: t, layout: '1:W001', n: 2 }).upd), 'a new base version can be raided');
});

test('rate limit: one raid per 20 s and at most 60 a day', async () => {
  await arena();
  await rating(THIRD);
  await publish(THIRD);
  await ok(call(ATT, 'PATCH', '', raidUpdate().upd));
  const t = await ok(call(ATT, 'GET', `ag_rating/${SEASON}/${ATT}/t`));
  await denied(call(ATT, 'PATCH', '', raidUpdate({ def: THIRD, atr: t, n: 2 }).upd), 'too soon');
  await ok(call('owner', 'PATCH', `ag_rl/${ATT}`, { t: now() - 60000 }));
  await denied(call(ATT, 'PATCH', '', raidUpdate({ def: THIRD, atr: t, n: 5 }).upd), 'count must be +1');
  await ok(call('owner', 'PATCH', `ag_rl/${ATT}`, { n: 60 }));
  await denied(call(ATT, 'PATCH', '', raidUpdate({ def: THIRD, atr: t, n: 61 }).upd), 'daily cap');
  await ok(call('owner', 'PATCH', `ag_rl/${ATT}`, { d: day() - 1 }));
  await ok(call(ATT, 'PATCH', '', raidUpdate({ def: THIRD, atr: t, n: 1 }).upd), 'new day');
});

test('forged or inconsistent raids are refused', async () => {
  await arena();
  const cases = [
    ['stars without destruction', { rec: { st: 3, pct: 40, hq: false } }],
    ['too many trophies', { dt: 51, ddt: -51 }],
    ['more than the formula allows', { dt: 30, ddt: -30 }], // equal trophies, 1 star: at most 15
    ['defender delta mismatch', { ddt: -1 }],
    ['loot cap', { l: 481 }],
    ['loot on a loss', { rec: { st: 0, pct: 10, hq: false }, dt: -20, ddt: 10, l: 50 }],
    ['wrong attacker trophies', { rec: { atr: 100 } }],
    ['layout differs from the base', { rec: { b: '1:' } }],
    ['client timestamp', { rec: { ts: 12345 } }],
    ['wrong week', { rec: { w: week() - 1 } }],
    ['month not live', { rec: { s: '2020-01' } }],
    ['someone else as attacker', { rec: { a: THIRD } }],
    ['replay too long', { rec: { r: 'a'.repeat(3001) } }],
    ['troops out of range', { rec: { tr: 5000 } }],
    ['city not joined', { rec: { c: 'chennai' } }],
  ];
  for (const [why, over] of cases) {
    const { upd } = raidUpdate({ st: 1, pct: 60, hq: false, over });
    await denied(call(ATT, 'PATCH', '', upd), why);
  }
  for (const k of [`ag_def/${DEF}/${ATT}_${DEF}_1`, `ag_rl/${ATT}`, `ag_rating/${SEASON}/${ATT}/lr`]) {
    await denied(call(ATT, 'PATCH', '', raidUpdate({ drop: [k] }).upd), 'missing ' + k);
  }
  await denied(call(DEF, 'PATCH', '', raidUpdate({ att: DEF, def: DEF }).upd), 'raiding yourself');
  await ok(call(ATT, 'PATCH', '', raidUpdate({ st: 1, pct: 60, hq: false }).upd), 'a legit 1-star raid still passes');
});

test('a lost raid costs trophies and the defender gains', async () => {
  await ok(call(ATT, 'PUT', `ag_rating/${SEASON}/${ATT}`, { t: 300, n: NAMES[ATT], c: '' }));
  await rating(DEF, 100);
  await publish(DEF, 1, STARTER, 100);
  const { upd, rec } = raidUpdate({ st: 0, pct: 20, hq: false, atr: 300, dtr: 100 });
  await ok(call(ATT, 'PATCH', '', upd));
  assert.equal(await ok(call(ATT, 'GET', `ag_rating/${SEASON}/${ATT}/t`)), 300 + rec.dt);
  assert.ok(rec.ddt > 0);
});

// ---------------------------------------------------------------- defenses

test('the defender applies a raid once, and only their own', async () => {
  await rating(ATT);
  await rating(DEF, 200);
  await publish(DEF, 1, STARTER, 200);
  const { id, upd, rec } = raidUpdate({ dtr: 200 });
  await ok(call(ATT, 'PATCH', '', upd));
  const apply = (t) => ({ [`ag_rating/${SEASON}/${DEF}/t`]: t, [`ag_rating/${SEASON}/${DEF}/lr`]: id, [`ag_dapplied/${DEF}/${id}`]: true });
  await denied(call(DEF, 'PATCH', '', apply(200 + rec.ddt + 5)), 'wrong amount');
  await denied(call(DEF, 'PATCH', '', { [`ag_rating/${SEASON}/${DEF}/t`]: 200 + rec.ddt, [`ag_rating/${SEASON}/${DEF}/lr`]: id }), 'without the applied mark');
  await denied(call(THIRD, 'PATCH', '', { [`ag_dapplied/${THIRD}/${id}`]: true }), 'not their raid');
  await ok(call(DEF, 'PATCH', '', apply(200 + rec.ddt)));
  assert.equal(await ok(call(DEF, 'GET', `ag_rating/${SEASON}/${DEF}/t`)), 200 + rec.ddt);
  await denied(call(DEF, 'PATCH', '', apply(200 + 2 * rec.ddt)), 'twice');
  await denied(call(DEF, 'PUT', `ag_dapplied/${DEF}/${id}`, false), 'marks are write-once');
  await ok(call(DEF, 'DELETE', `ag_def/${DEF}/${id}`), 'the defender may clear their log');
  await denied(call(ATT, 'DELETE', `ag_raids/${id}`), 'raids are permanent');
});

test('a disputed raid can be marked without losing trophies', async () => {
  await arena();
  const { id, upd } = raidUpdate();
  await ok(call(ATT, 'PATCH', '', upd));
  await ok(call(DEF, 'PUT', `ag_dapplied/${DEF}/${id}`, false));
  assert.equal(await ok(call(DEF, 'GET', `ag_rating/${SEASON}/${DEF}/t`)), 0);
});

// ---------------------------------------------------------------- city clash

test("city score grows only by a member's raid win, once", async () => {
  await ok(call(ATT, 'PUT', `ag_players/${ATT}`, { n: NAMES[ATT], c: 'chennai', w: week() }));
  await rating(ATT, 0, 'chennai');
  await rating(DEF);
  await publish(DEF);
  const { id, upd, rec } = raidUpdate({ c: 'chennai' });
  await ok(call(ATT, 'PATCH', '', upd));
  const path = `ag_city/${week()}/chennai`;
  await denied(call(ATT, 'PATCH', '', { [path]: { s: rec.dt + 100, lr: id }, [`ag_cityc/${id}`]: true }), 'inflated');
  await denied(call(ATT, 'PATCH', '', { [`ag_city/${week()}/mumbai`]: { s: rec.dt, lr: id }, [`ag_cityc/${id}`]: true }), 'another city');
  await denied(call(ATT, 'PATCH', '', { [path]: { s: rec.dt, lr: id } }), 'without the once-mark');
  await denied(call(DEF, 'PATCH', '', { [path]: { s: rec.dt, lr: id }, [`ag_cityc/${id}`]: true }), 'not the raider');
  await ok(call(ATT, 'PATCH', '', { [path]: { s: rec.dt, lr: id }, [`ag_cityc/${id}`]: true }));
  await denied(call(ATT, 'PATCH', '', { [path]: { s: 2 * rec.dt, lr: id }, [`ag_cityc/${id}`]: true }), 'same raid twice');
  const board = await ok(call(THIRD, 'GET', `ag_city/${week()}`));
  assert.equal(board.chennai.s, rec.dt);
});

test('a lost raid adds nothing to the city', async () => {
  await ok(call(ATT, 'PUT', `ag_players/${ATT}`, { n: NAMES[ATT], c: 'pune', w: week() }));
  await ok(call(ATT, 'PUT', `ag_rating/${SEASON}/${ATT}`, { t: 300, n: NAMES[ATT], c: 'pune' }));
  await rating(DEF);
  await publish(DEF);
  const { id, upd } = raidUpdate({ st: 0, pct: 10, hq: false, atr: 300, c: 'pune' });
  await ok(call(ATT, 'PATCH', '', upd));
  await denied(call(ATT, 'PATCH', '', { [`ag_city/${week()}/pune`]: { s: 0, lr: id }, [`ag_cityc/${id}`]: true }));
});
