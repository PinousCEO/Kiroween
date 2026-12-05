# Rogue Polish — Requirements

기준 문서: `.kiro/steering/game-direction.md`, `.kiro/steering/review-court.md`

## 원칙
- PC가 런 진행·피해·카드 추첨을 결정한다. Quest는 손 입력을 보내고 방 쪽 장면을 그린다.
- 모든 월드 좌표는 보정된 모니터를 원점으로 한다. z < 0이 방, z > 0이 화면 안.
- 오디오는 PC(`BlackGateGame`)와 Quest(`Headset`) 양쪽에서 `RogueSound.Tick(GateWire)`을 호출하되, 각 이벤트 클립은 한 쪽에서만 한 번 재생된다.
- 작업 중인 PC 화면을 점유하지 않는다. 결과는 파일로 남긴다.

---

## R1 — 효과음: 세 구간이 각각 들린다

**관찰 가능한 결과:**

- R1.1 손에서 주문이 출발하는 순간 (`cast.from` 위치, z < 0)에 발사음이 들린다.
- R1.2 주문이 모니터 경계를 통과하는 순간 (`seam` 위치, z ≈ 0)에 경계음이 들린다.
- R1.3 주문이 안쪽 적에게 착탄하는 순간 (`cast.to` 위치, z > 0)에 착탄음이 들린다.
- R1.4 유령·호박·레이스는 소리로 구별된다 (Wail / Bounce / Scythe).
- R1.5 같은 castId가 발사·경계·착탄 각각에서 최대 한 번씩만 재생된다.
- R1.6 PC 단독 플레이와 Quest 연결 플레이 모두에서 위 세 소리가 들린다.
- R1.7 추적이 끊기고 복구된 후 재접속 직전 이벤트가 `.45초` 창 밖이면 재생되지 않는다 (`Due()` 조건).

**구현 담당:** `RogueSound.cs` (이미 작성 완료), `Sound.cs` (CastSeam 합성 확인 필요)

---

## R2 — 시작 흐름: 핀치 한 번으로 정확히 한 번 시작

**관찰 가능한 결과:**

- R2.1 같은 빌드의 PC·Quest가 준비를 마쳤을 때 핀치 한 번으로 타이틀이 Opening으로 넘어간다.
- R2.2 이전 시드의 Quest APK (`readyArenaSeed != run.seed`)가 연결됐을 때 타이틀이 멈추지 않고, 플레이어에게 재보정을 요청한다.
- R2.3 Quest 없이 PC 단독 (`!live`)일 때 클릭·Space 한 번으로 시작된다.
- R2.4 Opening 중 `remoteReady` 조건이 false여도 PC는 최대 `RogueOpening.Duration` 이후 자동으로 Draft로 넘어간다 (무한 대기 없음).

**구현 담당:** `RogueGame.cs` → `TickRogueTitle`, `TickRogueRun`

---

## R3 — 입력 복구: 추적 단절 후 첫 새 입력만 먹힌다

**관찰 가능한 결과:**

- R3.1 카드 선택 중 추적이 끊겼다가 복구되면 복구 직후의 `pick` 이벤트는 무시된다.
- R3.2 Soul Bomb을 쥔 채 추적이 끊기면 폭탄이 떨어진다. 복구 후 첫 새 집기는 정상 동작한다.
- R3.3 보스 Windup 중 추적이 끊겼다가 복구되면 `DropSoulBomb`만 발생하고 카드 선택이나 투척은 발생하지 않는다.
- R3.4 재접속 후 `resumeRogueInput=true`인 첫 프레임은 모든 입력 시리얼을 갱신하고 무시한다.

**구현 담당:** `RogueGame.cs` → `TickRogueRun`, `ResetRogueInput`

---

## R4 — 보스: 예고와 타격이 구별된다

**관찰 가능한 결과:**

- R4.1 Windup → Charge 전환 시 `BossWindup` 음이 먼저, `BossSwipe` 음이 `SwipeDraw` 시각에 따로 들린다.
- R4.2 번개 공격 5타 (`CastingStorm`)에서 각 타격은 `StrikeTime(bolt)` 간격으로 순서대로 `CrownThunder` 음이 재생된다.
- R4.3 플레이어가 타격 레인에서 벗어나면 피격이 일어나지 않고 `BossDodge` 음이 들린다.
- R4.4 `PlayerHurt`는 한 번의 접촉에서 한 번만 재생된다 (`judgedSwipe != attacks` 조건).

**구현 담당:** `RogueGame.cs` → Boss(), `RogueSound.cs`, `HuntEffects.cs`

---

## R5 — 카드: 읽히고 색이 겹치지 않는다

**관찰 가능한 결과:**

- R5.1 세 장의 카드 이름과 한 줄 설명이 실제 선택 거리에서 읽힌다.
- R5.2 세 장이 서로 다른 액티브 주문일 때 각 카드 색이 올바른 카드 위에만 표시된다.
- R5.3 두 번째·세 번째 카드 색이 첫 번째 카드를 덮는 현상이 없다.

**구현 담당:** `RogueDraft.cs`, `SiteUI.cs` 카드 렌더

---

## R6 — 속성 기반 테스트

- R6.1 같은 시드와 입력 순서는 같은 카드 제안을 만든다.
- R6.2 한 번의 핀치·착탄·사망은 패킷 중복에도 한 번만 반영된다.
- R6.3 실패 시 재현 가능한 시드와 가장 짧은 입력 순서를 파일로 남긴다.
- R6.4 `RogueRuleChecks.Run()`이 통과한다 (기존 회귀 기준 유지).
