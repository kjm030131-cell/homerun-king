// [makyu] 마구 대결: 투수가 화면에 한붓으로 그린 선 → 3D 공 궤적
//  · 화면의 선을 그대로 쓴다: 그린 '길이' 비율 = 홈까지 간 거리(깊이), 그린 '시간' 비율 = 비행 시간 → 빨리 그은 구간은 빠르게, 천천히 그은 구간은 느리게 날아감
//  · 각 점은 카메라 광선과 그 깊이(z) 평면의 교점 → 투수 시점에서 본 모습 = 실제로 날아가는 모습
//  · 시작점은 서버(cleanPath)가 릴리스 지점에 붙이고, 끝점(홈플레이트 위치)이 스트라이크/볼 판정 위치
//  · 선은 투수 화면에만 그림 (타자에게 궤적 미리보기 금지 원칙)
import * as THREE from 'three';
import { RELEASE, MK_N, mkFlightT, mkKmh, inZoneOf, ZONE } from '../../shared/sim.js';

// zone(): 지금 타자의 존 {x0,x1,y0,y1}
export function createMakyuDraw({ camera, zone = () => ZONE }) {
  const cv = document.createElement('canvas');
  cv.id = 'mkDraw';
  Object.assign(cv.style, { position: 'fixed', inset: '0', width: '100%', height: '100%', pointerEvents: 'none', zIndex: '6' });
  document.body.appendChild(cv);
  const g = cv.getContext('2d');
  const ray = new THREE.Raycaster(), ndc = new THREE.Vector2(), plane = new THREE.Plane(new THREE.Vector3(0, 0, 1), 0), hit = new THREE.Vector3();
  let view = camera; // 그리기 시작한 순간의 시점으로 고정 — 그리는 도중 카메라가 움직여도 그린 화면 그대로 해석
  let stroke = null, fade = null, raf = 0;
  const dpr = () => Math.min(2, devicePixelRatio || 1);
  function resize() { const k = dpr(); if (cv.width !== innerWidth * k || cv.height !== innerHeight * k) { cv.width = innerWidth * k; cv.height = innerHeight * k; } }
  const len = (pts) => { let L = 0; for (let i = 1; i < pts.length; i++) L += Math.hypot(pts[i].x - pts[i - 1].x, pts[i].y - pts[i - 1].y); return L; };

  function line(pts, alpha, live) {
    if (pts.length < 2) return;
    const k = dpr();
    g.save(); g.scale(k, k); g.lineCap = 'round'; g.lineJoin = 'round';
    // 빠르게 그은 구간 = 밝은 보라, 천천히 = 진한 보라 (속도 감 표시)
    for (let i = 1; i < pts.length; i++) {
      const a = pts[i - 1], b = pts[i], sp = Math.hypot(b.x - a.x, b.y - a.y) / Math.max(1, b.t - a.t); // px/ms
      const w = Math.min(1, sp / 2.2);
      g.strokeStyle = `rgba(${Math.round(150 + 105 * w)},${Math.round(90 + 120 * w)},255,${alpha})`;
      g.lineWidth = 9 - w * 3; g.shadowColor = 'rgba(200,140,255,0.9)'; g.shadowBlur = 14 * alpha;
      g.beginPath(); g.moveTo(a.x, a.y); g.lineTo(b.x, b.y); g.stroke();
    }
    if (live) { // 예상 구속(직선 기준)
      const el = (pts[pts.length - 1].t - pts[0].t) / 1000, kmh = mkKmh(mkFlightT(el)), e = pts[pts.length - 1];
      g.shadowBlur = 0; g.font = '700 15px Pretendard, system-ui, sans-serif'; g.fillStyle = '#fff'; g.fillText(`~${kmh}km/h`, e.x + 14, e.y - 12);
    }
    g.restore();
  }
  function hint() { // 시작점(투수 손) 표시
    const v = new THREE.Vector3(RELEASE[0], RELEASE[1], RELEASE[2]).project(camera);
    if (v.z > 1) return;
    const k = dpr(), x = (v.x + 1) / 2 * innerWidth, y = (1 - v.y) / 2 * innerHeight, t = performance.now() / 1000;
    g.save(); g.scale(k, k);
    g.strokeStyle = `rgba(213,139,255,${0.55 + 0.35 * Math.sin(t * 5)})`; g.lineWidth = 2.5;
    g.beginPath(); g.arc(x, y, 16 + 3 * Math.sin(t * 5), 0, Math.PI * 2); g.stroke();
    g.font = '700 13px Pretendard, system-ui, sans-serif'; g.fillStyle = 'rgba(255,255,255,0.9)'; g.textAlign = 'center'; g.fillText('여기서 그리기 시작', x, y - 26);
    g.restore();
  }
  // 확대창: 존이 작아서(특히 폰) 끝점을 맞추기 어려움 → 오른쪽 아래(숨긴 미니맵 자리)에 존을 크게 띄우고, 지금 손을 떼면 어디로 들어가는지 표시. 투수 화면에만 보임
  function lens(pts) {
    const e = pts[pts.length - 1], w = toWorld(e.x, e.y, 0), z = zone(), k = dpr();
    const R = Math.min(78, innerHeight * 0.17), cx = innerWidth - R - 16, cy = innerHeight - R - 14, sc = R / 0.62, my = (z.y0 + z.y1) / 2, mx = (z.x0 + z.x1) / 2;
    const inZ = inZoneOf(z, w[0], w[1]); let dx = (w[0] - mx) * sc, dy = -(w[1] - my) * sc; // 투수 뒤에서 보면 +x(3루)는 화면 오른쪽
    const L = Math.max(Math.abs(dx), Math.abs(dy)) / (R - 7); if (L > 1) { dx /= L; dy /= L; }
    g.save(); g.scale(k, k);
    g.fillStyle = 'rgba(12,23,54,0.82)'; g.strokeStyle = 'rgba(255,255,255,0.35)'; g.lineWidth = 1.5;
    g.beginPath(); g.rect(cx - R, cy - R, R * 2, R * 2); g.fill(); g.stroke();
    g.strokeStyle = inZ ? '#5be08f' : '#fff'; g.lineWidth = 2; g.strokeRect(cx + (z.x0 - mx) * sc, cy - (z.y1 - my) * sc, (z.x1 - z.x0) * sc, (z.y1 - z.y0) * sc);
    g.fillStyle = inZ ? '#5be08f' : '#ff8a80'; g.beginPath(); g.arc(cx + dx, cy + dy, 6, 0, Math.PI * 2); g.fill();
    g.font = '700 12px Pretendard, system-ui, sans-serif'; g.textAlign = 'center'; g.fillText(inZ ? '스트라이크' : '볼', cx, cy + R - 8);
    g.restore();
  }
  let hintOn = false;
  function draw() {
    raf = 0; resize(); g.clearRect(0, 0, cv.width, cv.height);
    if (stroke) { line(stroke.pts, 1, true); lens(stroke.pts); }
    else if (fade) { const a = 1 - (performance.now() - fade.t) / 1400; if (a <= 0) fade = null; else line(fade.pts, a, false); }
    else if (hintOn) hint();
    if (stroke || fade || hintOn) raf = requestAnimationFrame(draw);
  }
  const kick = () => { if (!raf) raf = requestAnimationFrame(draw); };

  // 화면 점(px) → 깊이 z 평면 위의 월드 점
  function toWorld(x, y, z, prev) {
    ndc.set(x / innerWidth * 2 - 1, -(y / innerHeight) * 2 + 1);
    ray.setFromCamera(ndc, view);
    plane.constant = -z;
    if (!ray.ray.intersectPlane(plane, hit)) return prev || [RELEASE[0], RELEASE[1], z];
    return [Math.max(-6, Math.min(6, hit.x)), Math.max(0.03, Math.min(6, hit.y)), z];
  }
  function build(pts) {
    const n = pts.length, cum = [0];
    for (let i = 1; i < n; i++) cum.push(cum[i - 1] + Math.hypot(pts[i].x - pts[i - 1].x, pts[i].y - pts[i - 1].y));
    const L = cum[n - 1] || 1, t0 = pts[0].t, t1 = pts[n - 1].t, out = [];
    let j = 0, prev = null;
    for (let k = 0; k < MK_N; k++) {
      const t = t0 + (t1 - t0) * k / (MK_N - 1);
      while (j < n - 2 && pts[j + 1].t < t) j++;
      const a = pts[j], b = pts[j + 1], f = b.t > a.t ? Math.min(1, Math.max(0, (t - a.t) / (b.t - a.t))) : 1;
      const x = a.x + (b.x - a.x) * f, y = a.y + (b.y - a.y) * f, u = (cum[j] + (cum[j + 1] - cum[j]) * f) / L;
      prev = toWorld(x, y, RELEASE[2] * (1 - u), prev);
      out.push(prev.map((v) => Math.round(v * 100) / 100));
    }
    return { pts: out, dur: (t1 - t0) / 1000 };
  }

  const onMove = (e) => {
    if (!stroke || e.pointerId !== stroke.id) return;
    const l = stroke.pts[stroke.pts.length - 1], p = { x: e.clientX, y: e.clientY, t: performance.now() };
    if (Math.hypot(p.x - l.x, p.y - l.y) >= 3) { stroke.pts.push(p); kick(); }
  };
  let onDone = null;
  function abort() { stroke = null; removeEventListener('pointermove', onMove); removeEventListener('pointerup', onUp); removeEventListener('pointercancel', onCancel); kick(); }
  // 전화·알림·제스처로 터치가 끊긴 것 = 던진 게 아님 → 그리던 선만 버림 (전엔 그대로 던져졌음)
  const onCancel = (e) => { if (stroke && e.pointerId === stroke.id) abort(); };
  const onUp = (e) => {
    if (!stroke || e.pointerId !== stroke.id) return;
    const s = stroke; abort();
    s.pts.push({ x: e.clientX, y: e.clientY, t: performance.now() });
    if (s.pts.length < 5 || len(s.pts) < 80) { kick(); onDone && onDone({ err: '선이 너무 짧아 · 투수 손에서 홈플레이트까지 한붓으로' }); return; }
    fade = { pts: s.pts, t: performance.now() }; kick();
    const r = build(s.pts);
    r.kmh = mkKmh(mkFlightT(r.dur));
    onDone && onDone(r);
  };
  return {
    get drawing() { return !!stroke; },
    // 투구 차례인지 (시작점 안내 표시)
    setActive(on) { if (on !== hintOn) { hintOn = on; kick(); } if (!on && stroke) abort(); },
    down(e, done) {
      if (stroke || e.button > 0) return; // 그리는 중 두 번째 손가락·오른쪽 버튼은 무시
      camera.updateMatrixWorld(); view = camera.clone();
      onDone = done; stroke = { id: e.pointerId, pts: [{ x: e.clientX, y: e.clientY, t: performance.now() }] }; fade = null;
      addEventListener('pointermove', onMove); addEventListener('pointerup', onUp); addEventListener('pointercancel', onCancel);
      kick();
    },
    build, // [qa]
  };
}
