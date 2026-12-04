# Kiroween 로그라이크 플레이 검수

2026년 12월 4일 기준. 아래 경로는 방 안에서 손으로 주문을 골라 실제 PC 모니터를 사이에 두고 몬스터와 싸우는 게임에 해당한다.

## 처음 실행해서 다시 도전하기까지

| 구간 | 플레이어가 하는 일과 화면에 나타나는 결과 | 확인할 소스 |
| --- | --- | --- |
| 시작과 보정 | PC가 달의 정원 그림을 먼저 띄운다. Quest에서는 실제 방을 보면서 모니터와 기준점을 지정한다. 최초 보정 또는 재접속에 걸리는 시간에는 전투가 진행되지 않는다. | [PC 시작](../BlackGate/Assets/BlackGate/Game/RogueBootPlate.cs) · [Quest 루프](../BlackGate/Assets/BlackGate/Game/Headset.cs) |
| 첫 선택 | 경기장과 카드가 준비되면 시계가 열린다. 세 불빛이 다른 시각에 유리를 통과해 방 쪽 카드에 닿는다. 오프닝이 끝난 후 한 장을 가리켜 핀치하거나 트리거를 누른다. PC 모의 입력은 1·2·3이다. | [오프닝과 경로](../BlackGate/Assets/BlackGate/World/RogueOpening.cs) · [입체 카드와 선택 영역](../BlackGate/Assets/BlackGate/World/RogueDraft.cs) |
| 웨이브 1~3 | 각 웨이브 앞에서 카드 세 장 중 하나를 선택한다. 이전에 배운 주문을 다시 선택하면 랭크가 오른다. 공격과 회수에 마나를 쓰며 유령·호박·망령을 5명, 7명, 9명씩 처치한다. 적이 실제 방에 넘어오면 피해를 받거나 주문으로 되돌려 보낼 수 있다. | [추첨·전투·런 상태](../BlackGate/Assets/BlackGate/Game/RogueGame.cs) · [양쪽 공간의 적중 처리](../BlackGate/Assets/BlackGate/Game/RogueRealmCombat.cs) |
| 보스 | 해골 왕의 손을 관찰하다가 상체 일부가 유리를 깨고 들어올 때 한 손 휘두르기를 피한다. 타점에 남으면 체력이 줄고, 회복 동작은 반격 기회가 된다. | [보스 타점 검증](../BlackGate/Assets/BlackGate/Editor/RogueRuleChecks.cs) · [종전 Windows 모니터 프레임](KingBurstOblique/contact-monitor.jpg) |
| 끝과 재도전 | 처치 수, 모니터 안에 도착한 회수 수, 보스 공격을 피한 횟수, 익힌 주문과 패시브의 랭크를 보여 준다. 웨이브 21마리와 보스를 처치하면 결과는 22마리다. 방패로 막은 공격은 회피 횟수에서 제외한다. 결과를 본 뒤 다시 시전하거나 PC에서 R을 누르면 기록을 비우고 새 덱으로 시작한다. | [결과 UI](../BlackGate/Assets/BlackGate/Game/RogueChoices.cs) · [런 재시작](../BlackGate/Assets/BlackGate/Game/RogueGame.cs) |

## 15장 중에서 무엇을 고르게 되는가

무작위 풀은 액티브 12장과 패시브 3장이다. 기본 공격 Palm Bolt는 시작할 때 갖고 있다. Gravity Well은 당기기 제스처에 배정되어 장착 중인 공격 주문과 함께 사용할 수 있다.

| 카드 | 실제 조작과 결과 |
| --- | --- |
| Soul Bombs | 손이 닿는 거리에 떠 있는 폭탄 세 개 중 하나를 잡아 던진다. 착탄 지점에 원형 광역 피해가 발생한다. [폭탄 상태와 투척](../BlackGate/Assets/BlackGate/Game/RogueSoulBombs.cs) |
| Moon Glaive | 방에서 던진 초승달이 안쪽 적을 베고 다른 지점으로 유리를 빠져나온다. 되돌아올 때 고리에 손을 넣으면 12 MP 중 6 MP를 돌려받는다. [왕복과 받기](../BlackGate/Assets/BlackGate/Game/MoonGlaive.cs) |
| Lantern Mine | 모니터 경계에 지뢰를 건다. 적이 다가오기 전에 심지를 겨눠 핀치하면 방 쪽에 먼저, 0.22초 뒤 화면 안에 폭발이 일어난다. [심지와 피해](../BlackGate/Assets/BlackGate/Game/RogueRealmCombat.cs) |
| Gravity Well · Wraith Lance · Hollow Nova | 방에 나온 적 전체를 포탈로 회수하거나, 하나를 안으로 밀어 넣거나, 여러 적을 한 점에 모아 안쪽에서 터뜨린다. |
| Chain Lightning · Cinder Bloom · Rime Needle · Witchfire Fan | 방과 모니터 사이로 번개를 잇거나 화면 안 적중에 맞춰 바깥으로 불꽃을 내보낸다. 얼음으로 바깥 적의 접근을 늦추거나 부채꼴 주문으로 밀어낼 수도 있다. |
| Soul Siphon · Mirror Aegis | 처치 보상으로 체력을 되찾거나 방에서 막은 공격을 모니터 안으로 반사한다. |
| Mana Spring · Overcharge · Moon Ward | 각각 마나 용량과 회복, 직격 피해, 최대 체력과 회복을 높인다. |

## 오프닝과 매체별 출력

[양쪽 출력 비교 영상](../Art/References/MoonCourt/opening.mp4) · [시점을 바꿔 보는 모션 시안](../Art/References/MoonCourt/opening.html) · [PC 대기 화면에 사용한 원본](../BlackGate/Assets/BlackGate/Resources/RogueOpening/MoonCourt.png)

| 준비 완료 이후 | 물리적 모니터 | Quest가 방에 더하는 효과 |
| --- | --- | --- |
| 0.00~1.10초 | 황동 달 시계의 눈금이 움직인다. | 패스스루로 실제 모니터가 보인다. |
| 1.10~2.41초 | 시계의 중앙이 열리며 경기장이 드러난다. 청록·금빛·보라색 불빛이 차례로 유리에 닿는다. | 같은 빛의 앞부분이 1.95초, 2.18초, 2.41초에 각각 방 쪽으로 넘어온다. |
| 2.77~4.40초 | 경기장을 볼 수 있다. 유리를 지나간 꼬리가 사라진다. | 세 카드가 차례로 점등된다. 4.40초에 선택 입력이 열린다. |

HTML은 게임의 비행 경로와 시간을 옮긴 모션 시안이다. 모니터 안쪽 경기장에는 종전 Windows 캡처를 사용했다. 점무늬는 헤드셋 패스스루가 차지하는 자리다. 시점 슬라이더로 방 쪽 카드와 화면 안쪽 무대의 깊이 차이를 볼 수 있다. 실제 게임은 보정된 화면 크기와 머리 위치에 따라 투영을 계산한다.

<details><summary>키 아트 제작 기록</summary>

내장 ImageGen으로 16:9 원화 한 장을 생성하고 PC 대기 화면과 비교 시안에서 동일한 PNG를 사용했다. 달의 눈금, 실제 경기장으로의 전환, 유리를 넘는 빛, 카드 선택은 런타임에서 처리한다.

Use case: stylized-concept. A polished PC game opening keyframe, widescreen 16:9 full bleed. Place viewer INSIDE the monitor's fantasy world: straight ahead across a gothic cloister bridge into a gigantic mechanical moon dial, in a friendly spooky Halloween magical roguelike. Game ready world key art, luxurious hand-painted 3D diorama with clear readable 3-dimensional shapes, exceptional material separation, flame-lit bronze scrollwork, oxidized teal copper dome, carved smoky blue limestone arches, pumpkins as tiny warm silhouettes around the parapets, inviting playful mystery, warm apricot and turquoise glass, restrained ultraviolet magic in shadows. Midground tiered stone arch frames a distinctive sealed brass astronomical clock with a large ivory crescent aligned at exact center of canvas (50% x, 48% y). Clock about 35% of frame height. Tiny points of moonlight inside the dial are about to wake. Symmetrical central vanishing point, asymmetry in overhead arches and a scattering of leaves. Punctuate the foreground corners with blurred lanterns, crisp hero dial, cinematic shafts with luminous edges and cobalt night negative space in upper third. Beautiful contemporary crafted animated-feature title-screen illustration, subtle fine paper grain and straight architectural details. Single cohesive image, no panels, no device or monitor bezel, desk, room, hands, headset, characters, cards, photoreal interior, typography, lettering, title, watermark, borders, HUD or UI. This will be an actual monitor standby illustration and the opening motion reference, so the centre is unobstructed and the floor reads as walkable.

</details>

## 무엇을 어디까지 검증했나

| 대상 | 결과와 범위 |
| --- | --- |
| 실행 경로 | 저장소의 배치 파일 10개를 전부 점검해 9개를 삭제했다. [플레이.cmd](../플레이.cmd) 하나에서 Quest 기본 실행과 `pc` 모의 실행을 고른다. 인수 처리와 실행 파일 누락을 포함한 다섯 경로를 대체 실행 대상으로 검사했다. |
| 최신 C# 컴파일 | Unity 6000.3.13f1의 캐시된 Bee 참조와 플랫폼 정의로 Windows·Android·Editor 런타임 소스 63개와 Editor 검사·빌드 소스 7개를 컴파일했다. 네 어셈블리 모두 오류·경고 0개였다. 패키지 생성·기기 설치와는 별도 검사다. |
| 게임 진행 | 독립 Mono 환경에서 인자 없는 규칙 검사 16개와 전체 [RogueRuleChecks.Run](../BlackGate/Assets/BlackGate/Editor/RogueRuleChecks.cs)을 실행했다. 서로 다른 시드의 정상 런 12회, 같은 시드 재현, 15장 등장, 마나 지불, 손에 잡았다 던지기, 왕복 무기 받기, 심지 점화, 피격과 회피, 결과 집계가 통과했다. 네이티브 회전 계산 일부, JSON 필드 왕복, 로그 출력에는 관리 코드 대역을 사용했다. Unity 직렬화와 Quest 입력은 실기기 검수 대상이다. |
| 투영과 에셋 | 오프닝 불빛을 모니터 크기와 카드 위치 60개 조합에서 표본 검사했다. 화면 사각형 안에서 한 번씩 통과했다. Moon Glaive는 48가지 투척 조건에서 왕복 96번이 사각형 안에 들어왔다. 새 에셋 GUID, 두 렌더 카탈로그의 셰이더 등록, 카드 이미지 15종을 확인했다. |
| 오프닝 시안 | 4개 구간 이동, 재생·정지·되감기, 머리 위치 3개, 궤도 위의 303개 위치를 검사했다. 마지막 모니터에는 카드 0장, Quest 합성에는 3장이 그려졌다. 영상은 H.264, 1600×900, 24 fps, 126프레임이다. 선택 화면을 읽을 수 있도록 연출 뒤에 약 0.85초를 덧붙였다. |
| 지난 Windows 플레이어 | 모의 손으로 3회의 드래프트, 21마리 처치, 마나 회수기, 보스 피격·회피·승리·패배·재도전을 거쳤다. 오프닝과 신규 주문 추가 전의 빌드에서 얻은 [당시 기록](RogueRun/PASSED.txt)이다. |

**기기 검수가 남은 동작.** 같은 소스의 Windows와 Quest 패키지를 설치하고, 고개를 좌우로 움직이며 유리 양쪽의 빛과 글레이브가 이어지는지 확인해야 한다. 핀치 한 번으로 카드 한 장만 선택되는지, 손 추적을 잃었다 복구한 직후 입력이 중복되는지, 보스가 손을 휘두르는 프레임에 양쪽 눈의 실루엣이 이어지는지는 실제 헤드셋을 쓰고 판단해야 한다. 최신 빌드의 Quest 프레임 시간도 미측정이다.

<details><summary>규칙 검사를 다시 실행하는 곳과 이번 출력</summary>

Unity Editor에서 `Black Gate → Check spell runs`를 실행하면 `BlackGate.EditorTools.RogueRuleChecks.Run()`이 게임의 상태 전이를 검사한다. 이번에는 같은 메서드를 독립 Mono 프로세스에서 호출했다. 아래는 그 실행의 마지막 출력이다.

```text
ROGUE BUST BURST PASSED: near-glass hold and uninterrupted lunge across left, centre and right head poses
ROGUE ROYAL REACH PASSED: 20 monitor/eye pairs, 1820 wrist samples, minimum head-to-hand distance 0.150 m
ROGUE RULES PASSED: 12 seeded full runs, repeat-seed replay, 15 draft cards, 12 active abilities, 3 passives, spell switching, impact timing, paid recall and legacy ranks
PASS Run
```

</details>
