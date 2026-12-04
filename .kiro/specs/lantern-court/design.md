# 안뜰이 그려지는 위치

| 책임 | 진입점 | 검토 방법 |
| --- | --- | --- |
| 장소와 깊이 | `World/LanternCourt.cs`, `World/CourtGeometry.cs` | 전경 돌길과 후경 성소가 실제로 다른 깊이에 있는지 모니터 기준 좌표를 확인한다. |
| 빛과 표면 | `Shaders/CourtSurface.shader`, `Shaders/MoonFair.shader`, `Shaders/CourtWicks.shader` | 바닥·벽·장식의 텍스처와 그림자를 유지하고, 전투 중앙과 좌우 초롱을 각각 비교한다. |
| 주문이 돌에 비치는 위치 | `World/LanternCourt.SpellLight.cs`, `Shaders/CourtSpellLight.hlsl` | 화면 안에 들어온 주문 위치와 색을 돌 표면에 전달한다. 같은 프레임에서 주문광만 끈 캡처와 비교해 하늘과 반대편 초롱까지 밝아지는지 확인한다. |
| 양쪽 장면의 소유권 | `World/RogueStage.cs`, `World/RogueDraft.cs` | 안뜰은 ScreenLayer에 그린다. 카드와 방으로 나온 몬스터는 보정한 모니터 앞 RoomLayer에 그린다. |
| 런과 타격 판정 | `Game/RogueGame.cs`, `Game/RogueRealmCombat.cs`, `World/RoyalWarden.cs` | 같은 PC 상태 스냅샷을 양쪽이 사용한다. 배경을 편집하며 데미지·손 제스처·보스 타이밍을 바꾸지 않는다. |
| 시험과 재현 | `Game/RogueRehearsal.cs`, `Editor/RogueRuleChecks.cs` | 정상 플레이에서 카드와 첫 주문을 본 뒤 전투·보스·재시작을 검사한다. 각 단계의 플랫폼·렌더 장치·입력을 기록한다. |

소스 경로는 모두 `BlackGate/Assets/BlackGate/` 기준이다. PC 카탈로그의 안뜰 재질 텍스처 키는 해당 이미지의 Unity GUID를 가리킨다. Quest 카탈로그에는 모니터 안뜰용 고해상도 맵을 싣지 않는다. 파일 이동이나 카탈로그 재생성으로 생기는 누락은 Kiro 훅에서 먼저 찾고, 조명의 최종 밝기와 손의 깊이감은 플레이어 캡처 및 실기기에서 판정한다.
