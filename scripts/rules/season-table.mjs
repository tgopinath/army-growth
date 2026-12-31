// The league months the database accepts: ag_meta/season/{yyyy-MM} = {a: start ms, b: end ms} (UTC).
// The rules check raids and ratings against this table with the server clock (`now`), because
// database rules can't compute calendar months. Admin-only data: seed it once at deploy time
// (and extend it before 2031):
//   node scripts/rules/season-table.mjs > firebase/.build/ag_meta_season.json
//   npx -y firebase-tools@15 database:update /ag_meta/season firebase/.build/ag_meta_season.json \
//       --project gopinath-apps --instance gopinath-apps-default-rtdb
export function seasonTable(fromYear = 2026, toYear = 2030) {
  const out = {};
  for (let y = fromYear; y <= toYear; y++)
    for (let m = 0; m < 12; m++) {
      const id = `${y}-${String(m + 1).padStart(2, '0')}`;
      out[id] = { a: Date.UTC(y, m, 1), b: Date.UTC(y, m + 1, 1) };
    }
  return out;
}

if (import.meta.url === `file://${process.argv[1]}`) process.stdout.write(JSON.stringify(seasonTable(), null, 2) + '\n');
