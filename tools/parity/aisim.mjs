import { Game } from '../../shared/sim.js';
const N = +process.argv[2] || 200;
const agg = { runs: 0, hits: 0, hr: 0, k: 0, bb: 0, pa: 0, errs: 0, games: 0, inn: 0, sb:0 };
for (let g = 0; g < N; g++) {
  const G = new Game({});
  G.applySettings({ innings: 9, rules: 'real' });
  G.addPlayer('h', 'host'); G.players.get('h').team = 'spec';
  G.start();
  let t = 0;
  while (G.phase !== 'over' && t < 7200) { G.tick(1 / 60); t += 1 / 60; }
  agg.games++; agg.runs += G.score[0] + G.score[1]; agg.hits += G.hits[0] + G.hits[1]; agg.errs += G.errs[0] + G.errs[1]; agg.inn += G.inning;
  for (const s of G.stats.values()) { agg.hr += s.hr; agg.k += s.k; agg.bb += s.bb; agg.pa += s.pa; agg.sb += s.sb; }
}
const pg = (v) => (v / agg.games).toFixed(2);
console.log(JSON.stringify({ games: agg.games, runsPG: pg(agg.runs), hitsPG: pg(agg.hits), hrPG: pg(agg.hr), kPct: (agg.k / agg.pa * 100).toFixed(1), bbPct: (agg.bb / agg.pa * 100).toFixed(1), paPG: pg(agg.pa), errPG: pg(agg.errs), sbPG: pg(agg.sb) }));
