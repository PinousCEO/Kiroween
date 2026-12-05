# 에셋 목록 · 출처 · 라이선스

현재 면접실 남자는 사용자가 제공한 Tripo 모델입니다. 이전 얼굴 스캔은 CC BY 3.0, 이전 의상과 신체는 MIT 라이선스입니다. 나머지 외부 3D 에셋은 CC0, 글꼴은 OFL입니다. 암호 다이얼의 조리개 표면은 OpenAI ImageGen으로 제작했고 사운드는 코드로 합성합니다.

원본은 `Art/src/`, 가공 스크립트는 `Tools/bl_build.py`(Blender 4.2 헤드리스), Unity 쪽 결과물은 `BlackGate/Assets/BlackGate/Art/` 입니다.

## 유령의 집 시작 화면

05번 초롱 그림에서 철제 초롱, 금빛 제목, 글자에 매달린 유령, 황동 시작 명판을 각각 분리했습니다. 원래 가려진 안뜰은 게임의 안뜰 캡처로 복원했습니다. 모니터 셰이더가 이 다섯 층을 합성하고 초롱 속 유령과 불티를 그립니다. 방 안 유령 네 마리는 눈 두 개와 둥근 주름 자락이 있는 입체 모델을 공유합니다. [분리 도구](Tools/bake_lantern_title.py) · [모니터 애니메이션](BlackGate/Assets/BlackGate/Shaders/LanternTitle.hlsl) · [방 안 유령 재질](BlackGate/Assets/BlackGate/Shaders/LanternVisitor.shader) [타이틀 원화](Art/References/GhostHouse-05/title-source.png) · [유령의 동작](BlackGate/Assets/BlackGate/World/GhostHouseVisitors.cs)

## 1. 캐릭터

### 면접실 남자

현재 PC와 Quest 카탈로그는 각각 InterviewerTripo.fbx와 InterviewerTripo_mobile.fbx를 사용합니다. 원본 FBX와 네 장의 질감 맵은 Model 폴더에 있습니다. Tools/bl_tripo_interview.py가 T포즈에 골격과 스킨 가중치, 손가락 관절, 눈 주변 변형을 추가합니다. 앉기와 모니터 통과는 Unity에서 양쪽 기기가 공유하는 시간과 보정 좌표로 재생합니다.

이전 버전에서는 Lee Perry-Smith / Infinite-Realities의 실제 얼굴 스캔에 Microsoft Rocketbox **Male Adult 07**의 셔츠·재킷·청바지·구두, 손과 안구를 결합했습니다. 감긴 상태로 촬영된 눈꺼풀을 분리해 안구 위에서 움직이게 했습니다. 원본 사진의 수염과 피부색, 스캔의 법선 맵을 사용합니다. 눈 깜박임, 질문할 때의 미간과 입가 변화는 얼굴 메시에서 보간합니다. [얼굴 원본 및 라이선스](https://github.com/mrdoob/three.js/tree/r180/examples/models/gltf/LeePerrySmith) · [의상과 몸 원본](https://github.com/microsoft/Microsoft-Rocketbox/tree/master/Assets/Avatars/Adults/Male_Adult_07) · [배포 크레디트](BlackGate/Assets/StreamingAssets/Interview-Credits.txt)

원본은 `Art/src/interview_man/`에 있습니다. `python Tools/interviewer_maps.py`로 재질을 변환하고 `Art/blender-4.2.0-windows-x64/blender.exe -b -P Tools/bl_interviewer.py`로 PC 및 Quest FBX를 생성합니다. 두 파일은 같은 골격과 두 얼굴 표정, 시선 추적용 안구를 공유합니다. 이전 Grab3D 조합은 원본 작업 파일에 보존돼 있습니다.

### 다른 감옥 (Grab3D, CC0)

원본 `.glb` 와 각 모델의 라이선스 문서(`*-LICENSE.txt`)가 `Art/src/grab3d/` 에 같이 들어 있습니다.
이 모델들은 **AI 보조(Meshy 계열)로 만들어진 CC0 모델**입니다. 실사 스캔이 아니므로 최종 상용 빌드에서는 교체 1순위입니다.

| 감옥 | 존재 | 원본 | 가공 |
|---|---|---|---|
| NODE_01 | Gargoyle | `dragon.glb` | 1.32 m 로 스케일, 석재 변환 셰이더 |
| HASH_FRAGMENT | Crawler | `horror-monster.glb` | 복셀 리메시 프록시로 본 히트 리깅 후 웨이트 전사 |
| MIRROR_1F | Imitator | `stylized-mannequin-rigged.glb` | 리그 정리 |
| VOID_C4 | Unlit | `human-muscles-rigged.glb` | 리그 정리, 젖은 생살 재질 |

미사용 후보(`griffin`, `werewolf`)도 `Art/src/grab3d/` 에 남아 있습니다.

이전 면접실 모델은 PC 191,509개, Quest 41,836개 삼각형을 사용했습니다. 다른 Quest 모델은 Crawler 약 90k, Gargoyle 80k, Imitator 60k, Unlit 80k입니다.

## 2. 소품 · 표면 (Poly Haven, CC0)

- 소품(`Art/src/ph_models/`): caged_hanging_light, hanging_industrial_lamp, industrial_caged_sconce, large_iron_gate, metal_office_desk, metal_stool_03, modular_airduct_rectangular_01, modular_industrial_pipes_01, old_bed_frame, power_box_01, security_camera_01, television_02, wheelchair_01, worn_metal_rack
- 표면 텍스처(`Art/src/ph_textures/`, diff/nor/arm): concrete_floor_damaged_01, concrete_wall_008, damaged_plaster, dirty_concrete, long_white_tiles, metal_plate_02, rock_boulder_dry, rusty_metal_04 등
- 휠체어의 좌우 발판, 행거와 미끄럼 방지 턱은 원본 소품에 맞춰 추가한 게임용 메시입니다. 손목은 원본 팔걸이 높이를 기준으로, 발목은 새 발판을 기준으로 배치합니다.

## 3. 폰트 (SIL OFL 1.1)

- IBM Plex Mono, IBM Plex Sans Condensed — `Tools/fetch_fonts.py` 로 받음, `Art/UI/` 에 포함

## 4. 코드로 만든 것 (외부 에셋 아님)

- 셰이더 전부: `BlackGate/Surface`(PBR+경계 절단), `Glass`(LCD 파손·피), `Glow`, `Screen`, `Occluder`, `Veil`(패스스루 암전), `Shade`(접지 그림자)
- 사운드 전부: `Game/Sound.cs` 에서 합성 (Tick, Deny, Record, Message, Static, Unfold, Crack, Slam, Glass, Scrape, Skitter, Shriek, Land, 루프)
- 애니메이션 전부: 절차적 퍼펫(`World/Puppet.cs`) + 키 포즈 타임라인. 모션 캡처 없음
- UI: UI Toolkit (`Art/UI/site.uss`, `gate.tss`)
- [다이얼 표면](BlackGate/Assets/BlackGate/Art/UI/optical-iris.png)은 내장 ImageGen으로 만든 투명 PNG입니다. 게임이 각 다이얼의 클릭, 회전 표시, 정렬 판정을 처리합니다. 감시망에 보이는 방은 Unity 카메라로 촬영합니다. [생성 프롬프트](Art/References/BlackGate-Opening/prompts.txt)

## 5. 참고 자료 (게임에 들어가지 않음)

- `Art/glass/` : 실제 깨진 LCD 사진(Wikimedia Commons). 패널 파손 셰이더를 맞춰 보는 **비교용 레퍼런스**일 뿐 빌드에 포함되지 않습니다.
- `Art/blender-4.2.0-windows-x64/` : 가공 도구

## 캐주얼 할로윈 시연

포탈 유령과 해골은 `World/GhostPortal.cs`, `World/PortalSkeleton.cs`, 방어전 캐릭터 여섯 종은 `World/SwarmStage.cs`에서 생성합니다. PC와 Quest가 같은 메시, 팔레트, 모니터 절단 규칙을 사용합니다. 이 시연의 캐릭터와 이펙트는 프로젝트 안에서 제작했습니다. Yonder에서 가져온 전투 규칙의 원본은 [Screen Scamps](https://github.com/PinousCEO/MetaVR_Hack/blob/53f978a9c1925333d04e89595a75dbe1238b6840/MetaVRHack/Assets/LivingPartner/Shared/Swarm.cs)입니다.

로그라이크의 호박과 마녀 망령은 `World/RogueFigures.cs`와 `World/RogueStage.cs`에서 메시를 만듭니다. 마법 궤적은 `World/SpellRibbons.cs`에 있습니다. 실제 헤드셋에서는 손과 방이 패스스루로 보입니다.

PC 모의 플레이용 오른손은 Unity XR Hands 1.10.0의 Hand Visualizer 샘플 손 모델을 사용합니다. 게임용 장갑 재질과 주문 동작을 입혔습니다. [Unity 패키지의 라이선스 고지](BlackGate/ThirdPartyNotices/unity-xr-hands-license.md)

- 해골 왕의 두개골, 아래턱, 흉곽, 팔과 손에는 BodyParts3D 4.0의 뼈 모델을 사용했습니다. 게임용으로 단순화하고 관절을 정렬했으며 뼈의 색과 골 안쪽의 그늘을 입혔습니다. 치아와 철관, 어깨 갑주, 낡은 천은 프로젝트에서 제작했습니다. `Resources/Ossuary/`에 뼈 메시가 있고 `World/RoyalWarden.cs`가 대기 자세와 휘두르기를 계산합니다. BodyParts3D, © The Database Center for Life Science licensed under CC Attribution 4.0 International. 빌드에도 출처와 변경 내역을 동봉합니다. [원본](https://dbarchive.biosciencedbc.jp/en/bodyparts3d/download.html) · [이용 조건](https://dbarchive.biosciencedbc.jp/en/bodyparts3d/lic.html)
- 안뜰의 돌길, 회랑과 시계탑은 실시간 3D 메시입니다. 시계탑의 납살 사이에는 색유리가 들어갑니다. 초롱 불씨와 날아가는 주문의 반사광은 게임 시계와 보정된 모니터 좌표에서 그립니다. [메시와 배치](BlackGate/Assets/BlackGate/World/LanternCourt.cs) · [안뜰 조명](BlackGate/Assets/BlackGate/Shaders/CourtSurface.shader) · [주문의 반사광](BlackGate/Assets/BlackGate/Shaders/CourtSpellLight.hlsl) · [초롱 불씨](BlackGate/Assets/BlackGate/Shaders/CourtWicks.shader)
- 실시간 안뜰은 Poly Haven의 수도원 바닥, 석조 벽, Rock Boulder Dry, Greg Zaal의 구름 파노라마와 NASA의 CGI Moon Kit를 사용합니다. 컬러 및 표면 요철·거칠기 데이터를 게임용으로 변환한 여덟 장은 Windows 카탈로그가 참조합니다. 05번 타이틀 레이어 복원에는 최초 안뜰의 동일 구도 사진을 사용했습니다. [에셋](BlackGate/Assets/BlackGate/Art/CourtStone) · [타이틀 복원용 캡처](Art/References/GhostHouse-05/title-court-source.jpg) · [바닥](https://polyhaven.com/a/monastery_stone_floor) · [벽](https://polyhaven.com/a/medieval_blocks_03) · [바위](https://polyhaven.com/a/rock_boulder_dry) · [구름](https://polyhaven.com/a/kloofendal_48d_partly_cloudy) · [Poly Haven 이용 조건](https://polyhaven.com/license) · [달 표면 제작진](https://svs.gsfc.nasa.gov/4720/)
- MR 증강 카드의 문양과 영문 인쇄면은 `Resources/RogueCards/`에 있습니다. `World/RogueDraft.cs`가 카드의 두께, 금속 테두리와 손 조준 영역을 구성합니다.

## 6. 교체 권장 순서

1. Unlit(해부 모형 느낌이 남음) → 전용 크리처 스캔/스컬프트
2. Imitator(마네킹) → 플레이어 체형에 맞춘 전용 모델
3. 면접실 남자의 발화에 맞는 입술·턱 연기 제작
4. 구 면접실·시설 모드의 합성음을 녹음 폴리/보이스로 교체
5. 모든 캐릭터 애니메이션 → 모션 캡처

교체 방법: 같은 이름의 FBX/PNG 를 `BlackGate/Assets/BlackGate/Art/Characters/` 에 넣고
`sh Tools/unity.sh BlackGate.EditorTools.GateAssets.Rebuild rebuild` 를 실행하면 머티리얼과 카탈로그가 다시 만들어집니다.

## 로그라이크 전투 효과음

게임은 `Resources/RogueFoley`의 47개 이벤트와 반복음 변주 18개를 사용한다. 종이·천·나무·유리·종은 Kenney, 유령 목소리는 qubodup, 번개와 영혼폭탄의 저음은 Gregor Quendel의 현장 녹음에서 편집했다. 클립별 피치·길이·겹침을 조정했다. 양쪽 플레이어에 원작자와 라이선스가 포함된다. [출처 및 라이선스](BlackGate/Assets/StreamingAssets/Halloween-Foley-Credits.txt)
