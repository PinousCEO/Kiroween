# Rogue Polish — Tasks

## Task 1 — Sound.cs: CastSeam·CrownThunder·PlayerHurt 합성 품질 검증 및 개선
**담당:** `Game/Sound.cs`  
**합격 조건:**
- `Build(Clip.CastSeam)` 가 0.1–0.3초 길이의 고음 경계 통과음을 반환한다.
- `Build(Clip.CrownThunder)` 가 1.0–2.0초 길이의 천둥 충격음을 반환한다.
- `Build(Clip.PlayerHurt)` 가 0.3–0.5초 길이의 피격음을 반환한다.
- Python synth_demo.py를 실행해 세 WAV를 `QA/LanternGarden/sounds/`에 추가한다.
- 기존 `RogueRuleChecks.Run()` 통과 유지.
_Requirements: R1_

## Task 2 — RogueSound.cs: 재접속 후 오디오 멎음 버그 수정
**담당:** `Game/RogueSound.cs`  
**현상:** `else if(now+.5f<lastTime)return;` — 재접속 시 `cueTime`이 뒤로 가면 `.5초` 이상 묵음.  
**수정:** `lastTime`을 `min(lastTime, now)`로 갱신하거나 역주행 허용 범위를 1초로 늘린다.  
**합격 조건:**
- `RogueSound` 단위 테스트: `cueTime`이 1초 뒤로 간 뒤 `.6초` 후 이벤트가 재생됨.
- `RogueRuleChecks.Run()` 통과.
_Requirements: R1.7_

## Task 3 — RogueGame.cs: Opening 무한 대기 방지
**담당:** `Game/RogueGame.cs` → `TickRogueRun`  
**현상:** `remoteReady=false`(이전 시드 Quest)인 채 Opening에 진입하면 `AdvanceOpening` skip이 `pick || Space`에만 걸려 자동 진행이 없음.  
**수정:** `remoteReady=false && age >= RogueOpening.Duration * 1.5f` 조건에서 `skip=true` 강제.  
**합격 조건:**
- `VerifyCourtOpening`: 이전 시드 Quest 시뮬레이션에서 6.6초 이내 Draft 진입.
- 같은 시드 Quest에서는 기존 동작 유지.
_Requirements: R2.4_

## Task 4 — RogueRuleChecks: 속성 기반 테스트 추가
**담당:** `Editor/RogueRuleChecks.cs`  
**추가할 케이스:**
1. `VerifyInputResumeAfterTracking`: Draft 중 `resumeRogueInput=true` 세운 뒤 pick → 카드 선택 안 됨, 다음 pick → 선택됨.
2. `VerifySoundDueNoDoublePlay`: 같은 stampValue로 `Due()` 두 번 → 두 번째는 false.
3. `VerifyThunderOnce`: 번개 공격에서 같은 bolt index가 한 번만 피해를 적용함.
**합격 조건:** `Run()` 전체 통과.
_Requirements: R3, R4, R6_

## Task 5 — 리허설 실행 및 전후 녹음 비교
**담당:** `Tools/review_court.py` + `Builds/Windows/BlackGate.exe`  
**절차:**
1. 수정 전 빌드로 `-gate-rogue-test` 실행, 첫 카드 선택~착탄 구간 캡처 → `QA/rogue-polish/before-audio.txt`
2. Task 1–3 적용 후 재빌드, 같은 구간 캡처 → `QA/rogue-polish/after-audio.txt`
3. 두 파일에 발사·경계·착탄 이벤트 타임스탬프 비교 기록.
**합격 조건:**
- before: 경계음(CastSeam) 타임스탬프 없음 또는 대기 없음.
- after: 발사→경계→착탄 세 타임스탬프가 순서대로 존재, 간격 50ms–400ms.
_Requirements: R1_

## Task 6 — 카드 색 겹침 검사 (시각)
**담당:** `World/RogueDraft.cs`  
**절차:** 세 장이 모두 다른 액티브일 때 카드 렌더를 `QA/rogue-polish/cards-three-colors.png`로 저장.  
**합격 조건:** 각 카드 중심 픽셀의 색조가 `CardInk` 색과 일치하고, 카드 0의 중심이 카드 2의 색으로 오염되지 않음.
_Requirements: R5_

---

## 출발점 기록

| 항목 | 근거 |
|---|---|
| 안뜰 에셋 검사 통과 | `QA/LanternGarden/windows-run.txt`, `QA/RogueRun/PASSED.txt` |
| `RogueRuleChecks.Run()` 통과 | `QA/roguelike-audit.md` Mono 실행 결과 |
| `VerifySpellLightNoCutoff` 추가 | 이번 Kiro 세션 (LanternCourt.SpellLight.cs 수정) |
| `RogueSound.cs` 재작성 | 이번 Kiro 세션 이전 커밋 이후 변경 (Due 패턴) |
| 번개 5타 보스 로직 | 이번 Kiro 세션 이전 커밋 이후 변경 (CastingStorm) |
| 카드 설명 단순화 | 이번 Kiro 세션 이전 커밋 이후 변경 |
