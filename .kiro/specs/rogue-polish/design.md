# Rogue Polish — Design

## 오디오 아키텍처

```
BlackGateGame.Update()
  └─ rogueSound.Tick(wire)        ← PC: 프레임마다 현재 GateWire 전달
       └─ Sound.Play(clip, pos, room, gain)
            ├─ room=false → PC 스피커 (spatialBlend 0.75)
            └─ room=true  → PC 스피커 (방 쪽 소리, headset=false면 같이 재생)

Headset.UpdateHeadset()
  └─ rogueSound.Tick(remote)      ← Quest: PC가 보낸 wire의 lead 보정 후 전달
       └─ Sound.Play(clip, pos, room, gain)
            ├─ headset=true, room=false → 스킵 (PC 소리는 Quest에서 재생 안 함)
            └─ headset=true, room=true  → Quest 스피커/헤드폰 (방 쪽 소리)
```

**중복 방지:** `RogueSound`는 PC와 Quest가 각자 독립 인스턴스를 가진다. `shots[i]`, `seams[i]`, `impacts[i]`는 `castId`를 기록해 같은 캐스트에서 같은 클립을 두 번 재생하지 않는다. `Due(stamp, now, ref seen)`은 `stamp`가 `.45초` 창 안에 있을 때만 `true`를 반환하고 `seen=stamp`로 기록한다.

## 시작 흐름

```
TickRogueTitle(run, t, pick, ignore)
  prepared = stage.RogueArenaReady
           && stage.RogueTitlePlaqueVisible
           && (!live || (head.reportsArenaReady && head.readyArenaSeed == run.seed))
```

**이전 시드 APK 처리:** `readyArenaSeed != run.seed` 조건을 `prepared=false`로 처리하므로 플레이어는 타이틀에 머문다. UI에 "Quest calibration needed" 같은 힌트를 주는 것은 R2.2의 UI 태스크에서 처리.

**Opening 무한 대기 방지:** `AdvanceOpening`의 `skip && age >= .30f` 경로 외에, `remoteReady=false` 상태가 `RogueOpening.Duration` 이상 지속되면 `skip=true`로 강제 전환. 이 로직이 현재 없으면 추가.

## 입력 복구

`ResetRogueInput()`은 `resumeRogueInput=true`를 세운다. 다음 `TickRogueRun` 호출에서 `ignore=true`인 프레임에 `RecordRogueInput()`이 현재 시리얼을 기록하고, 그 다음 프레임부터 새 입력이 들어온다.

```
TickRogueRun:
  bool ignore = resumeRogueInput || gripWasLive != live
  if (ignore && run.HoldingSoulBomb) run.DropSoulBomb(t)
  RecordRogueInput()   ← 현재 시리얼 저장 (ignore=true여도 기록)
  ...
  if (ignore) return   ← 입력 처리 건너뜀
```

## 보스 번개 공격

```
CastingStorm = true 일 때:
  while (thunderJudged < ThunderCount && age >= StrikeTime(thunderJudged)):
    strike = thunderJudged++
    if InThunderLane(size, strike, eye): Hurt(); return
  if thunderJudged == ThunderCount && judgedSwipe != attacks:
    swipesDodged++
```

`RogueSound` 에서:
```
int bolt = Min(ThunderCount-1, Floor((now - king.phaseAt - SwipeContact) / ThunderStep))
if bolt >= 0 && Due(king.phaseAt + StrikeTime(bolt), now, ref thunderStamp):
  Play(CrownThunder, ThunderMark(size, bolt), bolt==4 ? 1f : .82f)
```

## 카드 색 겹침 방지

`RogueDraft`에서 카드별 색은 `RogueRun.CardInk(augment)`로 가져온다. 렌더 순서가 카드 0→1→2 순으로 쌓이면 나중 카드가 앞 카드를 덮을 수 있다. 각 카드의 쿼드를 독립된 Z offset으로 배치하거나, 렌더링 레이어를 카드별로 분리.

## 테스트 전략

- `RogueRuleChecks.Run()` — 기존 회귀 기준
- `VerifySpellLightNoCutoff()` — 경계 광원 이중 플래시 (이번 세션 추가)
- 새 속성 기반 케이스: 시드 재현성, 입력 중복 방지, 추적 복구 후 첫 입력
- 리허설: `Builds/Windows/BlackGate.exe -gate-rogue-test -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -logFile QA/rogue-play.log`
