// Fills the LOCAL database emulator with sample Arena data for play-testing and screenshots:
// the season table, ~60 sample players across the leagues (ratings + bases) and this week's city
// scores. Refuses any host that isn't localhost. Run while the emulators are up, e.g.
//   npx -y firebase-tools@15 emulators:exec --config firebase/firebase.json --only database,auth \
//     --project demo-army-growth "node scripts/rules/seed-emulator.mjs && <run the game with -ag-emulator 127.0.0.1>"
import { seasonTable } from './season-table.mjs';

const HOST = process.env.FIREBASE_DATABASE_EMULATOR_HOST || '127.0.0.1:9000';
if (!/^(127\.0\.0\.1|localhost):\d+$/.test(HOST)) throw new Error('seed-emulator only talks to a local emulator');
const NS = 'demo-army-growth-default-rtdb';
const put = async (path, body) => {
  const r = await fetch(`http://${HOST}/${path}.json?ns=${NS}`, { method: 'PATCH', headers: { Authorization: 'Bearer owner' }, body: JSON.stringify(body) });
  if (!r.ok) throw new Error(path + ': ' + r.status + ' ' + (await r.text()));
};

const season = new Date().toISOString().slice(0, 7);
const week = Math.floor((Date.now() - 345600000) / 604800000);
const adj = ['Iron', 'Swift', 'Brave', 'Silent', 'Golden', 'Storm', 'Steel', 'Royal', 'Thunder', 'Shadow', 'Crimson', 'Arctic'];
const noun = ['Falcon', 'Tiger', 'Wolf', 'Cobra', 'Eagle', 'Rhino', 'Panther', 'Hawk', 'Lion', 'Bison', 'Shark', 'Bear'];
const cities = ['chennai', 'mumbai', 'delhi', 'bengaluru', 'hyderabad', 'kolkata', 'pune', 'coimbatore', 'madurai', 'kochi', 'london', 'dubai', 'singapore', 'newyork'];
const layouts = ['1:S112P312W232G142M351T061D272W181W381T491', '1:T011W231G341D252M361T471', '1:W021W321S142X242G352T081T481', '1:M101M301G221W242S342T171D282'];

await put('ag_meta', { season: seasonTable(2025, 2031) });
const ratings = {}, bases = {};
for (let i = 0; i < 60; i++) {
  const uid = 'sample' + String(i).padStart(3, '0');
  const t = Math.round(450 + Math.pow(i / 59, 1.6) * 2700);
  const n = `${adj[i % adj.length]} ${noun[(i * 7) % noun.length]} ${10 + ((i * 37) % 90)}`;
  const c = i % 5 === 4 ? '' : cities[(i * 3) % cities.length];
  ratings[uid] = { t, n, c };
  bases[uid] = { v: 1 + (i % 3), l: layouts[i % layouts.length], t, s: season, n, c, ts: Date.now() - i * 60000 };
}
await put(`ag_rating/${season}`, ratings);
await put('ag_bases', bases);
const scores = { chennai: 1840, mumbai: 2210, delhi: 1975, bengaluru: 1460, hyderabad: 1120, kolkata: 860, pune: 790, coimbatore: 655, madurai: 540, kochi: 410, london: 1290, dubai: 980, singapore: 720, newyork: 615 };
await put(`ag_city/${week}`, Object.fromEntries(Object.entries(scores).map(([k, s]) => [k, { s, lr: 'seed' }])));
console.log(`Seeded ${Object.keys(ratings).length} sample players for ${season} and ${Object.keys(scores).length} city scores for week ${week}.`);
