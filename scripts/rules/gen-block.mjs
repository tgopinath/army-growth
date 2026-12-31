// Generates firebase/ag.rules.jsonc: Army Growth's block of the shared gopinath-apps Realtime
// Database rules (ag_* keys only), between the ARMY GROWTH begin/end markers.
// The expressions are long, so they are composed here from small named pieces; edit this file and
// run `node scripts/rules/gen-block.mjs` (test-rules.sh does it first).
//
// What the rules guarantee (no Cloud Functions on this project):
//  - every write is by a signed-in guest, to their own nodes only (bases, ratings, rate stamp, applied marks)
//  - sizes and formats are capped (layout regex <= 122 chars, replay <= 3000 chars, names/city ids by pattern)
//  - a base version only moves by +1 and only together with a changed layout
//  - a raid record is write-once and its id is attacker_defender_version: one result per raider and base version
//  - a raid must match the defender's live base (version, layout, trophies) and the raider's rating, carry the
//    server time, a live season (ag_meta) and the current UTC week, keep stars consistent with destruction/HQ,
//    keep trophies/loot within the league formula's bounds, and come with the defender's log entry, the raider's
//    rating update and the rate-limit stamp in the same write (one raid per 20 s, 60 per UTC day)
//  - trophies change only by a raid record: +dt for the raider in the same write, or the recorded ddt for the
//    defender once (ag_dapplied), and a new month starts from at most the halved carry-over of the last month
//  - a city's weekly score grows only by the trophies of a winning raid by one of its members, once per raid
import { writeFileSync } from 'node:fs';

const W0 = 345600000;   // Monday 1970-01-05 00:00 UTC (ms)
const WEEK = 604800000;
const DAY = 86400000;
const NAME = '/^[A-Za-z]{2,10} [A-Za-z]{2,10} [0-9]{2}$/';
const CITY = '/^([a-z]{2,16})?$/';
const LAYOUT = '/^1:([WTMGSDPX][0-4][0-9][1-6])*$/';
const REPLAY = '/^[0-9a-zA-Z_-]*$/';

const and = (...xs) => xs.map((x) => `(${x})`).join(' && ');
const or = (...xs) => xs.map((x) => `(${x})`).join(' || ');
const int = (e) => `${e}.isNumber() && ${e}.val() % 1 === 0`;
const between = (e, lo, hi) => `${e}.val() >= ${lo} && ${e}.val() <= ${hi}`;
const liveSeason = (s) => `root.child('ag_meta/season/' + ${s} + '/a').val() <= now && now < root.child('ag_meta/season/' + ${s} + '/b').val()`;
const thisWeek = (w) => `${w} * ${WEEK} + ${W0} <= now && now < (${w} + 1) * ${WEEK} + ${W0}`;
const thisDay = (d) => `${d} * ${DAY} <= now && now < (${d} + 1) * ${DAY}`;

// ---------------------------------------------------------------- ag_raids/$id
const n = (k) => `newData.child('${k}')`;
const nv = (k) => `newData.child('${k}').val()`;
const NEWROOT = 'newData.parent().parent()';          // root after the write, seen from ag_raids/$id
const base = (k) => `root.child('ag_bases/' + ${nv('d')} + '/${k}').val()`;
const st = nv('st'), pct = nv('pct'), hq = nv('hq'), dt = nv('dt'), ddt = nv('ddt'), atr = nv('atr'), dtr = nv('dtr');
const starsMatch = or(
  and(`${st} == 0`, `${pct} < 50`, `${hq} == false`),
  and(`${st} == 1`, or(and(`${pct} >= 50`, `${pct} < 100`, `${hq} == false`), and(`${pct} < 50`, `${hq} == true`))),
  and(`${st} == 2`, `${pct} >= 50`, `${pct} < 100`, `${hq} == true`),
  and(`${st} == 3`, `${pct} == 100`, `${hq} == true`),
);
// League.AttackDelta / DefenseDelta / Loot bounds (integer division in C# truncates, hence +11 / +14).
const trophyBounds = or(
  and(`${st} == 0`, `${dt} <= -5`, `${dt} >= -35`, or(`-${dt} * 15 <= 314 + ${atr} - ${dtr}`, `-${dt} <= 5`), `${ddt} >= 3`, `${ddt} <= 18`, `${nv('l')} == 0`),
  and(`${st} >= 1`, `${dt} >= 5`, `${dt} <= 50`, or(`${dt} * 48 <= (371 + ${dtr} - ${atr}) * (${st} + 1) + 36`, `${dt} * 4 <= 10 * (${st} + 1) + 3`),
    `${ddt} == -${dt}`, `${nv('l')} >= 0`, `${nv('l')} <= 480`),
);
const raidValidate = and(
  `newData.hasChildren(['a','d','v','s','w','c','an','dn','st','pct','hq','dt','ddt','atr','dtr','l','b','r','e','sd','tr','dps','h','ts'])`,
  `${nv('a')} == auth.uid`,
  `${nv('d')} != auth.uid`,
  `$id == auth.uid + '_' + ${nv('d')} + '_' + ${nv('v')}`,
  `${base('v')} == ${nv('v')}`,
  `${base('l')} == ${nv('b')}`,
  `${base('t')} == ${dtr}`,
  `root.child('ag_rating/' + ${nv('s')} + '/' + auth.uid + '/t').val() == ${atr}`,
  `${NEWROOT}.child('ag_rating/' + ${nv('s')} + '/' + auth.uid + '/lr').val() == $id`,
  `${NEWROOT}.child('ag_rl/' + auth.uid + '/t').val() == now`,
  `${NEWROOT}.child('ag_def/' + ${nv('d')} + '/' + $id).exists()`,
  `${nv('ts')} == now`,
  liveSeason(nv('s')),
  thisWeek(nv('w')),
  or(`${nv('c')} == root.child('ag_players/' + auth.uid + '/c').val()`, and(`${nv('c')} == ''`, `!root.child('ag_players/' + auth.uid + '/c').exists()`)),
  starsMatch,
  trophyBounds,
);

// ---------------------------------------------------------------- ag_rating/$s/$uid
const RNEW = 'newData.parent().parent().parent()';        // root after the write, seen from $uid
const lr = nv('lr');
const raidNew = (k) => `${RNEW}.child('ag_raids/' + ${lr} + '/${k}').val()`;
const raidOld = (k) => `root.child('ag_raids/' + ${lr} + '/${k}').val()`;
const tNew = nv('t'), tOld = "data.child('t').val()";
const applyDelta = (d) => or(and(`${tOld} + ${d} >= 0`, `${tNew} == ${tOld} + ${d}`), and(`${tOld} + ${d} < 0`, `${tNew} == 0`));
const ratingValidate = and(
  `newData.hasChildren(['t','n','c'])`,
  or(
    // new month: from scratch (<= 400) or at most the halved carry-over of a previous month
    and('!data.exists()', `!newData.hasChild('lr')`, or(`${tNew} <= 400`,
      and(`newData.hasChild('p')`, `${tNew} * 2 <= root.child('ag_rating/' + ${nv('p')} + '/' + $uid + '/t').val() + 400`))),
    // name or city change: trophies untouched
    and('data.exists()', `${tNew} == ${tOld}`, `${lr} == data.child('lr').val()`),
    // attack: the raid record is written in this same update by this player, from these trophies
    and('data.exists()', `${lr} != data.child('lr').val()`, `!root.child('ag_raids/' + ${lr}).exists()`,
      `${raidNew('a')} == $uid`, `${raidNew('s')} == $s`, `${raidNew('atr')} == ${tOld}`, applyDelta(raidNew('dt'))),
    // defense: a raid on this player this month, applied once (ag_dapplied set to true in this update)
    and('data.exists()', `${lr} != data.child('lr').val()`, `${raidOld('d')} == $uid`, `${raidOld('s')} == $s`,
      `!root.child('ag_dapplied/' + $uid + '/' + ${lr}).exists()`, `${RNEW}.child('ag_dapplied/' + $uid + '/' + ${lr}).val() == true`,
      applyDelta(raidOld('ddt'))),
  ),
);

// ---------------------------------------------------------------- ag_city/$w/$c
const CNEW = 'newData.parent().parent().parent()';
const craid = (k) => `${CNEW}.child('ag_raids/' + ${nv('lr')} + '/${k}').val()`;
const cityValidate = and(
  `newData.hasChildren(['s','lr'])`,
  `$c.matches(/^[a-z]{2,16}$/)`,
  `${craid('a')} == auth.uid`,
  `${craid('w')} + '' == $w`,
  `${craid('c')} == $c`,
  `${craid('st')} >= 1`,
  `!root.child('ag_cityc/' + ${nv('lr')}).exists()`,
  `${CNEW}.child('ag_cityc/' + ${nv('lr')}).val() == true`,
  or(and('!data.exists()', `${nv('s')} == ${craid('dt')}`), and('data.exists()', `${nv('s')} == data.child('s').val() + ${craid('dt')}`)),
);

const block = {
  ag_meta: { '.read': 'auth != null', '.write': false },
  ag_players: {
    $uid: {
      '.read': 'auth != null',
      '.write': 'auth != null && auth.uid == $uid && newData.exists()',
      '.validate': and(`newData.hasChildren(['n','c','w'])`,
        or('!data.exists()', `data.child('c').val() == ${nv('c')}`, `data.child('c').val() == ''`, `data.child('w').val() < ${nv('w')}`)),
      n: { '.validate': `newData.isString() && newData.val().matches(${NAME})` },
      c: { '.validate': `newData.isString() && newData.val().matches(${CITY})` },
      w: { '.validate': and(int('newData'), thisWeek('newData.val()')) },
      $other: { '.validate': false },
    },
  },
  ag_bases: {
    '.read': 'auth != null',
    '.indexOn': ['t'],
    $uid: {
      '.write': 'auth != null && auth.uid == $uid && newData.exists()',
      '.validate': `newData.hasChildren(['v','l','t','s','n','c','ts'])`,
      v: { '.validate': and(int('newData'), or(`!data.exists() && newData.val() == 1`, 'newData.val() == data.val()', 'newData.val() == data.val() + 1')) },
      l: { '.validate': and('newData.isString()', 'newData.val().length <= 122', `newData.val().matches(${LAYOUT})`,
        or('!data.exists()', 'newData.val() == data.val()', `newData.parent().child('v').val() == data.parent().child('v').val() + 1`)) },
      t: { '.validate': `newData.isNumber() && newData.val() == newData.parent().parent().parent().child('ag_rating/' + newData.parent().child('s').val() + '/' + $uid + '/t').val()` },
      s: { '.validate': and('newData.isString()', liveSeason('newData.val()')) },
      n: { '.validate': `newData.isString() && newData.val().matches(${NAME})` },
      c: { '.validate': `newData.isString() && newData.val().matches(${CITY})` },
      ts: { '.validate': or('newData.val() == now', 'newData.val() == data.val()') },
      $other: { '.validate': false },
    },
  },
  ag_rating: {
    $s: {
      '.read': 'auth != null',
      '.indexOn': ['t'],
      $uid: {
        '.write': and('auth != null', 'auth.uid == $uid', 'newData.exists()', liveSeason('$s')),
        '.validate': ratingValidate,
        t: { '.validate': and(int('newData'), 'newData.val() >= 0', 'newData.val() <= 100000') },
        n: { '.validate': `newData.isString() && newData.val().matches(${NAME})` },
        c: { '.validate': `newData.isString() && newData.val().matches(${CITY})` },
        p: { '.validate': `newData.isString() && newData.val().matches(/^[0-9]{4}-[0-9]{2}$/)` },
        lr: { '.validate': 'newData.isString() && newData.val().length <= 160' },
        $other: { '.validate': false },
      },
    },
  },
  ag_raids: {
    $id: {
      '.read': `auth != null && (data.child('a').val() == auth.uid || data.child('d').val() == auth.uid)`,
      '.write': 'auth != null && !data.exists() && newData.exists()',
      '.validate': raidValidate,
      a: { '.validate': 'newData.isString()' },
      d: { '.validate': 'newData.isString() && newData.val().length <= 64' },
      v: { '.validate': and(int('newData'), 'newData.val() >= 1') },
      s: { '.validate': 'newData.isString()' },
      w: { '.validate': int('newData') },
      c: { '.validate': `newData.isString() && newData.val().matches(${CITY})` },
      an: { '.validate': `newData.isString() && newData.val().matches(${NAME})` },
      dn: { '.validate': 'newData.isString() && newData.val().length <= 40' },
      st: { '.validate': and(int('newData'), between('newData', 0, 3)) },
      pct: { '.validate': and(int('newData'), between('newData', 0, 100)) },
      hq: { '.validate': 'newData.isBoolean()' },
      dt: { '.validate': int('newData') },
      ddt: { '.validate': int('newData') },
      atr: { '.validate': and(int('newData'), 'newData.val() >= 0') },
      dtr: { '.validate': and(int('newData'), 'newData.val() >= 0') },
      l: { '.validate': int('newData') },
      b: { '.validate': 'newData.isString() && newData.val().length <= 122' },
      r: { '.validate': `newData.isString() && newData.val().length <= 3000 && newData.val().matches(${REPLAY})` },
      e: { '.validate': and(int('newData'), between('newData', 1, 2700)) },
      sd: { '.validate': int('newData') },
      tr: { '.validate': and(int('newData'), between('newData', 10, 400)) },
      dps: { '.validate': and(int('newData'), between('newData', 500, 40000)) },
      h: { '.validate': and(int('newData'), between('newData', 0, 4294967295)) },
      ts: { '.validate': 'newData.val() == now' },
      $other: { '.validate': false },
    },
  },
  ag_def: {
    $d: {
      '.read': 'auth != null && auth.uid == $d',
      '.indexOn': ['ts'],
      $id: {
        '.write': or(and('auth != null', '!data.exists()', 'newData.exists()', `$id.beginsWith(auth.uid + '_' + $d + '_')`),
          and('auth != null', 'auth.uid == $d', '!newData.exists()')),
        '.validate': and(`newData.hasChildren(['an','st','pct','dt','l','s','ts'])`,
          ...['st', 'pct', 'l', 's', 'an'].map((k) => `${nv(k)} == newData.parent().parent().parent().child('ag_raids/' + $id + '/${k}').val()`),
          `${nv('dt')} == newData.parent().parent().parent().child('ag_raids/' + $id + '/ddt').val()`,
          `${nv('ts')} == now`),
        // each field must equal the raid record (checked above); nothing else may be stored
        ...Object.fromEntries(['an', 'st', 'pct', 'dt', 'l', 's', 'ts'].map((k) => [k, { '.validate': true }])),
        $other: { '.validate': false },
      },
    },
  },
  ag_dapplied: {
    $uid: {
      '.read': 'auth != null && auth.uid == $uid',
      $id: {
        '.write': and('auth != null', 'auth.uid == $uid', '!data.exists()', 'newData.exists()', `root.child('ag_raids/' + $id + '/d').val() == $uid`),
        '.validate': 'newData.isBoolean()',
      },
    },
  },
  ag_rl: {
    $uid: {
      '.read': 'auth != null && auth.uid == $uid',
      '.write': 'auth != null && auth.uid == $uid && newData.exists()',
      '.validate': and(`newData.hasChildren(['t','d','n'])`, `${nv('t')} == now`,
        or('!data.exists()', `data.child('t').val() <= now - 20000`),
        int(n('d')), thisDay(nv('d')),
        or(and('data.exists()', `data.child('d').val() == ${nv('d')}`, `${nv('n')} == data.child('n').val() + 1`),
          and(or('!data.exists()', `data.child('d').val() != ${nv('d')}`), `${nv('n')} == 1`)),
        `${nv('n')} <= 60`),
      t: { '.validate': true },
      d: { '.validate': true },
      n: { '.validate': int('newData') },
      $other: { '.validate': false },
    },
  },
  ag_city: {
    '.read': 'auth != null',
    $w: {
      $c: {
        '.write': 'auth != null && newData.exists()',
        '.validate': cityValidate,
        s: { '.validate': int('newData') },
        lr: { '.validate': 'newData.isString() && newData.val().length <= 160' },
        $other: { '.validate': false },
      },
    },
  },
  ag_cityc: {
    $id: {
      '.write': `auth != null && !data.exists() && newData.exists() && $id.beginsWith(auth.uid + '_')`,
      '.validate': `newData.val() == true && newData.parent().parent().child('ag_raids/' + $id + '/a').val() == auth.uid`,
    },
  },
};

const BEGIN = '// ── ARMY GROWTH (begin)';
const END = '// ── ARMY GROWTH (end)';
const body = JSON.stringify(block, null, 2).slice(1, -1).trim().split('\n').map((l) => '    ' + l).join('\n');
const text = `    ${BEGIN}
    // Army Growth Arena (bases, raids, ranked league, city clash). Generated by
    // scripts/rules/gen-block.mjs in github.com/tgopinath/army-growth: edit that file, not this block.
    // Only this block belongs to Army Growth; merge-rules.mjs swaps it into the live rules.
${body}
    ${END}
`;
writeFileSync(new URL('../../firebase/ag.rules.jsonc', import.meta.url), text);
console.log('Wrote firebase/ag.rules.jsonc');
