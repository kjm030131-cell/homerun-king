# 홈런왕 — Unity 6 이식판

웹판(three.js + Cloudflare Workers)을 **Unity 6 (URP)** 로 그대로 옮기는 프로젝트. 목표는 웹판의 규칙·물리·AI를 1:1로 유지하면서, 엔진의 렌더링·애니메이션 파이프라인으로 **트리플A 야구 게임 수준의 화질과 손맛**까지 끌어올리는 것.

![타격 화면](docs/unity-batting.jpg)

## 실행

1. Unity Hub → **Add** → 이 `unity/` 폴더 (Unity 6000.x)
2. 메뉴 **HomerunKing → 2. Build Batting Scene**
   - 저장소의 `assets-src/mixamo/*.fbx`(웹판과 공유)를 자동 복사 → Humanoid 리타깃 → 애니메이터·구장·선수 배치까지 코드로 생성
3. ▶ Play — 마우스로 PCI 이동, 좌클릭/Space 정타, 우클릭 강타

생성 산출물(애니메이션 사본, 머티리얼, 씬)은 git에 넣지 않고 빌더가 매번 재생성한다 → 저장소는 코드만, 재현성 100%.

## 구조

```
Assets/HomerunKing/
  Scripts/Core/       엔진 독립 로직 (웹 shared/sim.js 이식)
    Field.cs          구장 치수: 베이스 27.43m, 마운드 18.44m, 펜스 fenceR(φ)
    BallPhysics.cs    항력·마그누스·스핀 감쇠·바람 적분 (웹 integrate/aero)
    Pitches.cs        6구종 궤적 (조준선 + 브레이크 u^k)
    BattingModel.cs   타이밍×PCI 접촉 → 타구속도·발사각·방향
  Scripts/Gameplay/   MonoBehaviour (타석 루프, 입력, HUD)
  Editor/             절차적 씬 빌더 (원클릭 재현)
```

## 웹 → Unity 좌표

Unity는 왼손 좌표계 → `unity.x = -web.x`. 홈 원점, +Z 중견수, +X 1루.

## 로드맵

- [x] 타격 연습 루프 (투구 → 스윙 → 타구 물리 → 판정)
- [ ] `shared/sim.js` 전면 이식: 경기 규칙, 주루, 수비 AI, 송구, CPU 투타
- [ ] 트리플A 비주얼: 구장 스탠드·조명탑, 포스트프로세싱, 유니폼 캐릭터, 중계 카메라
- [ ] 애니메이션: 블렌드 트리·IK(배트·글러브), 루트모션 주루
- [ ] 멀티플레이 (웹 서버 권위 구조 계승)
