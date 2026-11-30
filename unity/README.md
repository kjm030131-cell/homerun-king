# 홈런왕 — Unity 6 이식판

웹판(three.js + Cloudflare Workers)을 **Unity 6 (URP)** 로 그대로 옮기는 프로젝트. 목표는 웹판의 규칙·물리·AI를 1:1로 유지하면서, 엔진의 렌더링·애니메이션 파이프라인으로 **트리플A 야구 게임 수준의 화질과 손맛**까지 끌어올리는 것.

![1대1 경기](docs/unity-game.jpg)

![메뉴](docs/unity-menu.jpg)

## 실행

1. Unity Hub → **Add** → 이 `unity/` 폴더 (Unity 6000.x)
2. `python3 tools/unity/bake_field.py` · `python3 tools/unity/make_sfx.py` (바닥 텍스처 굽기 · 효과음 합성)
3. 메뉴 **HomerunKing → Art → 설치** → **Art → 1. 선수 프리팹** → **3. 메뉴 + 1대1 경기 씬 만들기** → Menu 씬에서 ▶
4. (예전 타격 연습 프로토타입: **2. Build Batting Scene**)
   - 저장소의 `assets-src/mixamo/*.fbx`(웹판과 공유)를 자동 복사 → Humanoid 리타깃 → 애니메이터·구장·선수 배치까지 코드로 생성
3. ▶ Play — 마우스로 PCI 이동, 좌클릭/Space 정타, 우클릭 강타

생성 산출물(애니메이션 사본, 머티리얼, 씬)은 git에 넣지 않고 빌더가 매번 재생성한다 → 저장소는 코드만, 재현성 100%.

## 구조

```
Assets/HomerunKing/
  Scripts/Sim/        웹 shared/sim.js 1:1 이식 (Game·물리·AI, 엔진 독립)
  Scripts/Core/       타격 연습 프로토타입용 경량 모델
    Field.cs          구장 치수: 베이스 27.43m, 마운드 18.44m, 펜스 fenceR(φ)
    BallPhysics.cs    항력·마그누스·스핀 감쇠·바람 적분 (웹 integrate/aero)
    Pitches.cs        6구종 궤적 (조준선 + 브레이크 u^k)
    BattingModel.cs   타이밍×PCI 접촉 → 타구속도·발사각·방향
  Scripts/Gameplay/   MonoBehaviour (타석 루프, 입력, HUD)
  Editor/             절차적 씬 빌더 (원클릭 재현)
```

## 이식 검증: 웹과 비트 단위로 같은 야구

`Scripts/Sim/` 은 웹 `shared/sim.js`(규칙·물리·수비/주루 AI 2,667줄)를 C#으로 1:1 옮긴 것. 같다는 걸 두 단계로 확인한다.

1. **결정적 비교** — 양쪽 난수를 같은 mulberry32(seed)로 바꾸고 CPU 대 CPU 9이닝을 돌려 이벤트 로그를 줄 단위로 비교
   - `node tools/parity/detsim.mjs 12345 > js.txt` / Unity 메뉴 **HomerunKing → Test → 결정적 비교**
   - 결과: 이벤트 **1,893개 전부 일치**(시각 0.01초까지), 연장 11회 1-2 최종 스코어까지 동일
2. **통계 비교** — 무작위 시드로 50경기씩: 경기당 득점·안타·홈런, 삼진·볼넷 비율이 웹 분포 범위 안

이 덕분에 Unity 클라이언트를 기존 Cloudflare 서버(같은 sim.js 로 판정)에 그대로 붙여도 결과가 어긋나지 않는다.

## 웹 → Unity 좌표

Unity는 왼손 좌표계 → `unity.x = -web.x`. 홈 원점, +Z 중견수, +X 1루.

## 로드맵

- [x] 타격 연습 루프 (투구 → 스윙 → 타구 물리 → 판정)
- [x] 메인 메뉴 · 1대1 경기(이식 Sim 구동, 공격 = 타격 · 수비 = 투구) · 중계 HUD · 합성 효과음
- [x] 웹 에셋: 유니폼 선수(휴머노이드)·팀 색, 잠실 야간 구장, 애니메이션 타이밍 자동 측정(투구 릴리스·스윙 임팩트)
- [x] `shared/sim.js` 전면 이식: 경기 규칙, 주루, 수비 AI, 송구, CPU 투타 (웹과 결정적 일치 검증)
- [ ] 트리플A 비주얼: 구장 스탠드·조명탑, 포스트프로세싱, 유니폼 캐릭터, 중계 카메라
- [ ] 애니메이션: 블렌드 트리·IK(배트·글러브), 루트모션 주루
- [ ] 멀티플레이 (웹 서버 권위 구조 계승)
