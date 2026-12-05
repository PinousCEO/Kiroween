# Kiroween 효과음 검수표

생성일: 2026-12-04  
합성 도구: `Tools/synth_demo.py` (Sound.cs 헬퍼 Python 모방)  
WAV 경로: `QA/LanternGarden/sounds/`  
Unity 연결: `Game/RogueSound.cs` → `BlackGateGame.cs` (`rogueSound.Tick`)

## 판정 기준
- **합성 확인** — Python 합성기로 WAV 생성 후 파형 구조 코드 검토
- **코드 확인** — RogueSound.cs에서 이벤트 감지 로직과 Sound.Play 호출 추적
- **Quest 실기기 대기** — 헤드셋 착용 후 실제 공간감 확인 필요

---

## 1. 타이틀 / 카드 선택

| 이벤트 | Clip | 위치 | room | 판정 | 비고 |
|---|---|---|---|---|---|
| 타이틀 화면 진입 | TitleBeat | zero | false | **합성 확인** | phase != lastPhase → Title |
| 카드 세 장 등장 (Draft 진입) | CardReveal | zero | false | **합성 확인** | Opening→Draft 전환 |
| 카드 한 장 선택 | CardSelect | zero | false | **합성 확인** | Draft→Wave 전환 직전 |

## 2. Palm Bolt (기본 주문)

| 이벤트 | Clip | 위치 | room | 판정 |
|---|---|---|---|---|
| 발사 | CastBolt | cast.from (손, z<0) | true | **합성 확인** |
| 경계 통과 | CastImpact | cast.seam (z≈0) | false | **코드 확인** |
| 착탄 | CastImpact | cast.to (화면 안, z>0) | false | **합성 확인** |

## 3. 액티브 12종

| 카드 | 발사 Clip | 착탄/효과 Clip | 경계 Clip | 판정 |
|---|---|---|---|---|
| Cinder Bloom (Ember) | CastEmber | CastImpact | CastImpact | **합성 확인** |
| Rime Needle (Frost) | CastFrost | CastImpact | CastImpact | **합성 확인** |
| Chain Lightning (Chain) | CastChain | CastImpact | CastImpact | **합성 확인** |
| Gravity Well (Recall) | RecallCharge | RecallPull×N | — | **합성 확인** |
| Wraith Lance (Lance) | CastLance | CastImpact | CastImpact | **합성 확인** |
| Witchfire Fan (Fan) | CastFan | CastImpact | CastImpact | **합성 확인** |
| Hollow Nova (Nova) | CastNova | BombBurst | CastImpact | **합성 확인** |
| Soul Bombs (Echo) — 궤도 | BombOrbit ×0.5s | — | — | **합성 확인** |
| Soul Bombs — 집기 | BombGrab | — | — | **합성 확인** |
| Soul Bombs — 던지기 | BombThrow | BombBurst | — | **합성 확인** |
| Lantern Mine — 설치 | CastMine | — | — | **합성 확인** |
| Lantern Mine — 대기 | MineArmed | — | — | **합성 확인** |
| Lantern Mine — 폭발 | MineDetonate | — | — | **합성 확인** |
| Soul Siphon (Leech) | CastLeech | CastImpact | CastImpact | **합성 확인** |
| Mirror Aegis — 전개 | CastAegis | — | — | **합성 확인** |
| Mirror Aegis — 차단 | AegisBlock | AegisReflect | — | **합성 확인** |
| Moon Glaive — 던지기 | CastGlaive | CastImpact | CastImpact | **합성 확인** |
| Moon Glaive — 귀환 고리 | GlaiveReturn | — | — | **코드 확인** (mana 증가 감지) |

## 4. 패시브 3종

| 카드 | 소리 | 판정 | 비고 |
|---|---|---|---|
| Mana Spring | ManaRestore (회복 시) | **코드 확인** | 마나 25%→50% 임계 |
| Overcharge | (별도 없음) | — | 피해 보너스 패시브, 발사음으로 충분 |
| Moon Ward | (별도 없음) | — | 선택 시 CardSelect으로 충분 |

## 5. 적 등장 / 피격 / 처치

| 이벤트 | Clip | 위치 | room | 판정 |
|---|---|---|---|---|
| 유령 (Ghost) 등장 | GhostWail | enemy.Position | false | **합성 확인** |
| 호박 (Pumpkin) 방에 나옴 | PumpkinBounce | enemy.Position | true | **합성 확인** |
| 레이스 (Wraith) 방에 나옴 | WraithScythe | enemy.Position | true | **합성 확인** |
| 적 피격 (hp 감소) | EnemyHit | enemy.Position | inRoom | **합성 확인** |
| 적 처치 | EnemyDie | enemy.Position | inRoom | **합성 확인** |

## 6. 마나 / 웨이브

| 이벤트 | Clip | 판정 |
|---|---|---|
| 마나 부족 (dryAt 갱신) | ManaDry | **합성 확인** |
| 마나 회복 (25%→50%) | ManaRestore | **코드 확인** |
| 웨이브 시작 | WaveStart | **합성 확인** |
| 웨이브 클리어 | WaveEnd | **합성 확인** |

## 7. 보스 — 해골 왕

| 이벤트 | Clip | 위치 | 판정 |
|---|---|---|---|
| 등장 (Boss 페이즈 진입) | BossAppear | bossPos (z>0) | **합성 확인** |
| 예고 모션 (Windup) | BossWindup | bossPos | **합성 확인** |
| 유리 파손 (glassAt 첫 설정) | BossGlassBreak | bossPos | **합성 확인** |
| 손 휘두름 (Charge 진입) | BossSwipe | bossPos | **합성 확인** |
| 보스 피격 (hurtAt 갱신) | BossHit | bossPos | **합성 확인** |
| 플레이어 회피 (swipesDodged++) | BossDodge | zero | **합성 확인** |

## 8. 승패 / 재시작

| 이벤트 | Clip | 판정 |
|---|---|---|
| 승리 (Won 페이즈) | Victory | **합성 확인** |
| 패배 (Lost 페이즈) | Defeat | **합성 확인** |
| 재시작 (Over→Title) | NewRun | **합성 확인** |

---

## PC/Quest 중복 방지

- `Sound.Play()` 내부: `if (headset && !room) return;` — PC 소리는 헤드셋에서 재생 안 됨
- `RogueSound.Tick`은 PC(`BlackGateGame`)에서만 호출 — Quest는 `Headset.Sfx()`로 별도 처리
- castId `HashSet<int> playedCasts`로 같은 캐스트 중복 재생 방지
- 페이즈 전환 시 `playedCasts.Clear()`로 ID 충돌 방지

## 기본 음소거

- `Volume` setter에서 `sound == null` 조건으로 volume > 0 시에만 Sound·RogueSound 인스턴스 생성
- `AudioListener.pause = volume <= 0` — volume=0이면 Unity AudioListener 전체 정지

---

## Quest 실기기 대기 항목

- BombOrbit 공간감: 폭탄이 실제 머리 주변을 도는 느낌 (3D positional)
- RecallCharge/Pull: 방 여러 곳에서 소리가 모니터 한 점으로 모이는 감각
- GhostWail/WraithScythe: 방 쪽 패스스루에서 들리는 위치감
- BossGlassBreak: 화면 안에서 들리는 충격과 방 쪽 잔향 분리
- 전체 spatialBlend(0.75 ~ 1.0) 튜닝 — PC 스피커와 Quest 헤드셋 음량 균형

## 대표 시연 WAV (합성 확인)

`QA/LanternGarden/sounds/` 에 43개 WAV. 주요 시연 순서:
1. `TitleBeat.wav` → `CardReveal.wav` → `CardSelect.wav`
2. `CastBolt.wav` → `CastImpact.wav`
3. `BombGrab.wav` → `BombThrow.wav` → `BombBurst.wav`
4. `RecallCharge.wav` → `RecallPull.wav`
5. `WaveStart.wav` → `GhostWail.wav` → `EnemyHit.wav` → `EnemyDie.wav`
6. `BossAppear.wav` → `BossWindup.wav` → `BossGlassBreak.wav` → `BossSwipe.wav`
7. `Victory.wav`
