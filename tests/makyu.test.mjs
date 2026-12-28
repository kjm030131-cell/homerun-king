// [makyu] 마구 투구: 투수가 그린 궤적대로 날아가고, 사람 타자는 평소처럼 치고, CPU 타자는 궤적을 읽어 침
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { Game, RELEASE, cleanPath, pitchPos, mkFlightT } from '../shared/sim.js';
const seeded = (s) => () => { s |= 0; s = (s + 0x6D2B79F5) | 0; let t = Math.imul(s ^ (s >>> 15), 1 | s); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
const L = (a, b, u) => a + (b - a) * u;
const mkPath = (lat, g = (t) => t) => Array.from({ length: 33 }, (_, i) => { const u = g(i / 32), [x, y] = lat(u); return [x, y, RELEASE[2] * (1 - u)]; });
const straight = (tx = 0, ty = 0.8) => mkPath((u) => [L(RELEASE[0], tx, u), L(RELEASE[1], ty, u)]);
// 막판에 꺾여 존으로 들어오는 공 (방향·시점 랜덤)
function late(R) {
  const tx = (R() - 0.5) * 0.36, ty = 0.55 + R() * 0.5, fx = (R() - 0.5) * 2.2, fy = 0.2 + R() * 2.2, bk = 0.55 + R() * 0.35;
  return mkPath((u) => { const k = Math.max(0, (u - bk) / (1 - bk)), w = k * k * (3 - 2 * k); return [L(RELEASE[0], fx, u) * (1 - w) + tx * w, L(RELEASE[1], fy, u) * (1 - w) + ty * w]; });
}
function duel() {
  const g = new Game({ emit: () => {}, sendTo: () => {} });
  g.addPlayer('a', '원정'); g.addPlayer('h', '홈');
  g.players.get('a').team = 'away'; g.players.get('h').team = 'home';
  g.applySettings({ mode: 'makyu', innings: 1, size: 1 }); g.start();
  return g;
}
const toPhase = (g, ph, max = 30) => { for (let t = 0; t < max && g.phase !== ph; t += 1 / 60) g.tick(1 / 60); };

test('궤적 정리: 시작은 릴리스, z 는 줄어들기만, 끝점 = 판정 위치 · 이상한 입력은 거절', () => {
  assert.equal(cleanPath([[0, 1, 2]]), null); assert.equal(cleanPath('x'), null); assert.equal(cleanPath(new Array(500).fill([0, 1, 1])), null);
  const raw = mkPath((u) => [L(-2, 0.1, u), L(3, 0.8, u)]); raw[10][2] = 99; raw[20][2] = 18;
  const P = cleanPath(raw);
  assert.equal(P.length, 33); assert.deepEqual(P[0], [RELEASE[0], RELEASE[1], RELEASE[2]]); assert.equal(P[32][2], 0);
  for (let i = 1; i < 33; i++) assert.ok(P[i][2] <= P[i - 1][2]);
  const q = pitchPos({ path: P }, 1); assert.ok(Math.abs(q[0] - P[32][0]) < 1e-9 && Math.abs(q[2]) < 1e-9);
  assert.ok(mkFlightT(0.2) < mkFlightT(1.5)); // 빨리 그리면 빠른 공
});

test('1:1 마구 투구: 투수가 그린 공이 그 궤적대로 · 사람 타자가 타이밍 맞추면 맞음', () => {
  const mr = Math.random; Math.random = seeded(3);
  try {
    const g2 = duel(); toPhase(g2, 'pitch');
    assert.equal(g2.pitcherCtrl(), 'h'); assert.equal(g2.batter.id, 'a');
    for (let i = 0; i < 80; i++) g2.tick(1 / 60); // 퀵 피치 금지 시간 지나고
    g2.handle('h', { t: 'mpitch', pts: straight(0.05, 0.75), dur: 0.5 });
    assert.equal(g2.phase, 'pitching'); assert.equal(g2.pitch.type, 'MK'); assert.equal(g2.pitch.tx, 0.05);
    assert.equal(g2.aiSwing, null); // 사람 타자 → CPU 스윙 없음
    while (g2.now < g2.pitch.arrive - 0.002) g2.tick(1 / 120);
    g2.handle('a', { t: 'swing', pid: g2.pitch.id, dt: 0, ax: 0, ay: 0, mode: 'contact' });
    assert.equal(g2.pitch.res, 'hit');
  } finally { Math.random = mr; }
});

test('CPU 타자 상대: 막판에 꺾이는 마구는 직구보다 잘 안 맞음 · 경기가 끝까지 진행', () => {
  const mr = Math.random; Math.random = seeded(11);
  try {
    const run = (gen) => {
      const R = seeded(5); let pitches = 0, contact = 0;
      const g = new Game({ emit: () => {}, sendTo: () => {} }); g.addPlayer('h', '홈'); g.players.get('h').team = 'home';
      g.applySettings({ mode: 'makyu', innings: 1, size: 1, diff: 1 }); g.start();
      for (let t = 0; t < 1500 && g.phase !== 'over'; t += 1 / 60) {
        g.tick(1 / 60);
        if (g.phase === 'pitch' && g.pitcherCtrl() === 'h' && g.now >= g.pitchReady) { g.handle('h', { t: 'mpitch', pts: gen(R), dur: 0.55 }); if (g.phase === 'pitching') pitches++; }
        if (g.phase === 'live' && g.pitch && g.pitch.res === 'hit' && !g.pitch._c) { g.pitch._c = 1; contact++; }
      }
      return { rate: contact / Math.max(1, pitches), pitches, over: g.phase === 'over' || g.half === 1 };
    };
    const a = run((R) => straight((R() - 0.5) * 0.3, 0.6 + R() * 0.4)), b = run(late);
    assert.ok(a.pitches > 5 && b.pitches > 5);
    assert.ok(a.over && b.over, '진행 멈춤');
    assert.ok(b.rate < a.rate, `직구 ${a.rate.toFixed(2)} · 마구 ${b.rate.toFixed(2)}`);
  } finally { Math.random = mr; }
});

test('마구 대결: 수비는 전부 CPU (사람 투수도 인플레이 땐 수비 조작 없음)', () => {
  const g = duel(); toPhase(g, 'pitch');
  assert.equal(g.isHum('h'), false); assert.equal(g.isHum('a'), false);
  assert.equal(g.pitcherCtrl(), 'h'); // 투구는 사람이 그대로
  // 크게 돌아 들어오는 출발 궤적이 뭉개지지 않음 (처음 15%만 릴리스 쪽 보정)
  const P = cleanPath(mkPath((u) => [L(RELEASE[0], 0, u) + Math.sin(u * Math.PI) * 3, L(RELEASE[1], 0.8, u)]));
  assert.ok(Math.max(...P.map((q) => Math.abs(q[0]))) > 2.5);
});

// ── [12-28] 점검에서 나온 버그 ──
const solo = (set = {}) => { const g = new Game({ emit: () => {}, sendTo: () => {} }); g.addPlayer('h', '홈'); g.players.get('h').team = 'home'; g.applySettings({ mode: 'makyu', innings: 1, size: 1, ...set }); g.start(); return g; };
const ready = (g) => { for (let t = 0; t < 40 && !(g.phase === 'pitch' && g.now >= g.pitchReady); t += 1 / 60) g.tick(1 / 60); };

test('구불구불 크게 그려도 구속은 그린 시간으로만 (300km/h·타구 과속 없음)', () => {
  const g = duel(); ready(g);
  g.handle('h', { t: 'mpitch', pts: mkPath((u) => [L(RELEASE[0], 0, u) + Math.sin(u * Math.PI * 8) * 3 * (1 - u), L(RELEASE[1], 0.8, u)]), dur: 0.2 });
  assert.equal(g.phase, 'pitching'); assert.ok(g.pitch.kmh <= 160, `${g.pitch.kmh}km/h`);
});
test('CPU 가 번트 자세면 번트를 댐 (풀스윙 X)', () => {
  const mr = Math.random; Math.random = seeded(21);
  try {
    let n = 0;
    for (let i = 0; i < 40; i++) { const g = solo(); ready(g); g.buntStance = true; g.handle('h', { t: 'mpitch', pts: straight(), dur: 0.8 }); if (g.aiSwing) { n++; assert.equal(g.aiSwing.mode, 'bunt'); } }
    assert.ok(n > 10);
  } finally { Math.random = mr; }
});
test('CPU 투수도 마구를 던짐 · 포지션을 뭘로 골라도 사람이 투수', () => {
  const g = duel(); g.players.get('h').conn = false; toPhase(g, 'pitching', 60);
  assert.equal(g.pitch.type, 'MK'); assert.equal(g.pitch.path.length, 33); assert.ok(g.pitch.kmh >= 55 && g.pitch.kmh <= 160);
  const g2 = new Game({ emit: () => {}, sendTo: () => {} }); g2.addPlayer('h', '홈'); g2.players.get('h').team = 'home'; g2.applySettings({ mode: 'makyu' }); g2.players.get('h').pos = 'CF'; g2.start();
  assert.equal(g2.pitcherCtrl(), 'h');
});
test('CPU 팀이 적응: 같은 막판 꺾기만 던지면 뒤로 갈수록 덜 헛침', () => {
  const mr = Math.random; Math.random = seeded(13);
  try {
    const R = seeded(6), g = solo({ diff: 2 }); let e0 = 0, n0 = 0, e1 = 0, n1 = 0;
    ready(g);
    for (let i = 0; i < 1200; i++) { if (i % 60 === 0) g.mkSeen = {}; const p = { path: cleanPath(late(R)), T: 0.55, arrive: 10, t0: 9 }; p.tx = p.path[32][0]; p.ty = p.path[32][1]; const s = g.mkCpuSwing(p); if (!s) continue; const e = Math.hypot(s.ax, s.ay); if (i % 60 < 3) { e0 += e; n0++; } else if (i % 60 > 20) { e1 += e; n1++; } }
    assert.ok(e1 / n1 < e0 / n0 * 0.75, `처음 ${(e0 / n0).toFixed(2)}m → 나중 ${(e1 / n1).toFixed(2)}m`);
  } finally { Math.random = mr; }
});
