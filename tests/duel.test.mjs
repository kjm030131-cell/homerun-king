// [unity] 유니티 1:1 대전 중계(Duel DO): 방장↔참가자 문자열 전달 · 인원 알림 · 중복/없는 방 거절
import { test } from 'node:test';
import assert from 'node:assert/strict';

class FakeSock {
  constructor() { this.out = []; this.l = {}; this.peer = null; this.closed = false; this.code = 0; }
  accept() { }
  addEventListener(k, f) { (this.l[k] ||= []).push(f); }
  send(d) { if (this.closed) throw new Error('closed'); this.peer.out.push(d); }
  close(code) { this.closed = true; this.code = code; for (const f of this.l.close || []) f(); }
  emit(d) { for (const f of this.l.message || []) f({ data: d }); }
}
globalThis.WebSocketPair = class { constructor() { const a = new FakeSock(), b = new FakeSock(); a.peer = b; b.peer = a; return { 0: a, 1: b }; } };
const RealResponse = globalThis.Response;
globalThis.Response = class { constructor(body, init) { this.webSocket = init && init.webSocket; } };
const { Duel } = await import('../src/index.js');

test('Duel 중계: 없는 방 거절 → 방장·참가자 연결 → 양방향 전달 → 중복 거절 → 나가면 알림', async () => {
  const d = new Duel({});
  const ws = async (r) => (await d.fetch(new Request('https://x/ws/duel/AB12?r=' + r))).webSocket;
  const early = await ws('g');
  assert.equal(early.peer.code, 4005, '방장 없으면 참가 거절');
  const h = await ws('h');
  assert.equal(h.out.at(-1), 'PEER|1|0');
  const g = await ws('g');
  assert.equal(h.out.at(-1), 'PEER|1|1'); assert.equal(g.out.at(-1), 'PEER|1|1');
  g.peer.emit('HELLO|LG|0');
  assert.equal(h.out.at(-1), 'HELLO|LG|0');
  h.peer.emit('F|120;118~me~t=swing&pid=3');
  assert.equal(g.out.at(-1), 'F|120;118~me~t=swing&pid=3');
  assert.equal((await ws('h')).peer.code, 4003, '방장 중복');
  assert.equal((await ws('g')).peer.code, 4002, '참가자 중복');
  g.peer.close();
  assert.equal(h.out.at(-1), 'PEER|1|0');
  globalThis.Response = RealResponse;
});
