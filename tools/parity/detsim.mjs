// 결정적 비교: Math.random 을 mulberry32(seed) 로 바꾸고 이벤트 로그를 출력
function mulberry32(a){return function(){a|=0;a=a+0x6D2B79F5|0;let t=Math.imul(a^a>>>15,1|a);t=t+Math.imul(t^t>>>7,61|t)^t;return((t^t>>>14)>>>0)/4294967296;}}
Math.random = mulberry32(+process.argv[2] || 12345);
const { Game } = await import('../../shared/sim.js');
const G = new Game({});
G.applySettings({ innings: 9, rules: 'real' });
G.addPlayer('h', 'host'); G.players.get('h').team = 'spec';
G.start();
const out = [];
let t = 0;
while (G.phase !== 'over' && t < 7200) { G.tick(1 / 60); t += 1 / 60; for (const e of G.takeEvents()) out.push(`${e.e}@${e.at.toFixed(2)}`); }
out.push(`END ${G.score.join('-')} h${G.hits.join('-')} inn${G.inning}`);
console.log(out.join('\n'));
