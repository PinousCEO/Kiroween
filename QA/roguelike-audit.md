# Kiroween 로그라이크 플레이 검수

2026년 12월 4일 기준. 아래 경로는 방 안에서 손으로 주문을 골라 실제 PC 모니터를 사이에 두고 몬스터와 싸우는 게임에 해당한다.

실제 Windows 게임에서 시작을 눌러 포탈이 열리고, 유령들이 건너간 뒤 MR 카드 한 장을 골라 첫 웨이브가 시작되는 흐름을 확인했다. 768×432 모니터 캡처에서 첫 유령은 건너간 뒤 0.50초에 128×131픽셀, 0.95초에 97×123픽셀이었다. 두 시점 사이에서 화면 안으로 84픽셀 이동했다. 마지막 유령도 건너간 뒤 1.25초까지 두 눈이 보였다. 네 시점 모두 해당 유령을 껐을 때 방 쪽에서 달라진 픽셀은 0개였다. [실제 모니터 화면](LanternGarden/portal-inside.png)

포탈을 열었을 때와 껐을 때 0.90초와 2.10초의 중앙 8,971픽셀 모두 안뜰 풍경이 유지됐고, 가장자리 영역의 76~84%가 달라졌다. 영상에서는 두 게임 카메라를 같은 시각에 기록했다. 모의 MR 화면 속 보정된 모니터 표면에 같은 프레임의 PC 출력을 놓아 경계를 통과하는 순간을 함께 볼 수 있다. `python Tools/review_court.py --portal-film`으로 다시 촬영할 수 있다. [시작 포탈 영상](LanternGarden/portal-into-the-courtyard.mp4)

앞선 빌드의 20초 영상에는 카드 선택·착탄·회수·승리와, 왼쪽으로 14cm 기울인 모의 시점에서 촬영한 보스가 담겨 있다. 검은 부분은 실제 방이 비칠 자리다. [이전 전투 영상](LanternGarden/windows-run.mp4)

## 처음 실행해서 다시 도전하기까지

| 구간 | 플레이어가 하는 일과 화면에 나타나는 결과 | 확인할 소스 |
| --- | --- | --- |
| 시작과 보정 | PC가 05번 초롱 유령 타이틀을 먼저 띄운다. Quest를 착용하고 게임 모니터 전체를 잠시 바라본다. 헤드셋 카메라가 화면을 찾으면 시작 버튼을 선택할 수 있다. 최초 보정 또는 재접속에 걸리는 시간에는 전투가 진행되지 않는다. | [PC 시작](../BlackGate/Assets/BlackGate/Game/RogueBootPlate.cs) · [Quest 루프](../BlackGate/Assets/BlackGate/Game/Headset.cs) |
| 유령의 집 타이틀 | 연결·보정 후 작은 유령 여덟 마리가 앉은 자리 주변을 돈다. 앞쪽 낮게 날아오는 유령은 어느 손의 검지로든 건드릴 수 있다. 모니터의 START RUN을 가리키거나 바라보며 핀치하면 시작한다. PC에서는 클릭·Space를 사용할 수 있다. | [선택된 타이틀](../Art/References/GhostHouse-05/title-source.png) · [방 안의 유령](../BlackGate/Assets/BlackGate/World/GhostHouseVisitors.cs) |
| 첫 선택 | 시작 입력 후 타이틀이 전투 안뜰로 이어지고 작은 불빛이 모인다. 세 불빛이 다른 시각에 유리를 통과해 방 쪽 카드에 닿는다. 오프닝이 끝난 후 한 장을 가리키거나 바라보며 엄지와 검지를 핀치한다. PC 모의 입력은 1·2·3이다. | [오프닝과 경로](../BlackGate/Assets/BlackGate/World/RogueOpening.cs) · [입체 카드와 선택 영역](../BlackGate/Assets/BlackGate/World/RogueDraft.cs) |
| 웨이브 1~3 | 각 웨이브 앞에서 카드 세 장 중 하나를 선택한다. 이전에 배운 주문을 다시 선택하면 랭크가 오른다. 장착한 주문에 마나를 쓰며 유령·호박·망령을 5명, 7명, 9명씩 처치한다. 적이 실제 방에 넘어오면 피해를 받거나 주문으로 되돌려 보낼 수 있다. | [추첨·전투·런 상태](../BlackGate/Assets/BlackGate/Game/RogueGame.cs) · [양쪽 공간의 적중 처리](../BlackGate/Assets/BlackGate/Game/RogueRealmCombat.cs) |
| 보스 | 해골 왕의 손을 관찰하다가 상체 일부가 유리를 깨고 들어올 때 한 손 휘두르기를 피한다. 타점에 남으면 체력이 줄고, 회복 동작은 반격 기회가 된다. | [보스 타점 검증](../BlackGate/Assets/BlackGate/Editor/RogueRuleChecks.cs) · [종전 Windows 모니터 프레임](KingBurstOblique/contact-monitor.jpg) |
| 끝과 재도전 | 처치 수, 모니터 안에 도착한 회수 수, 보스 공격을 피한 횟수, 익힌 주문과 패시브의 랭크를 보여 준다. 웨이브 21마리와 보스를 처치하면 결과는 22마리다. 방패로 막은 공격은 회피 횟수에서 제외한다. 결과를 본 뒤 다시 시전하거나 PC에서 R을 누르면 기록을 비우고 새 덱으로 시작한다. | [결과 UI](../BlackGate/Assets/BlackGate/Game/RogueChoices.cs) · [런 재시작](../BlackGate/Assets/BlackGate/Game/RogueGame.cs) |

## 14장 중에서 무엇을 고르게 되는가

무작위 풀은 액티브 11장과 패시브 3장이다. 기본 공격 Palm Bolt는 시작할 때 갖고 있다. 방 유령이 모니터로 들어가는 로비 포탈에는 카드나 마나가 필요하지 않다.

| 카드 | 실제 조작과 결과 |
| --- | --- |
| Soul Bombs | 손이 닿는 거리에 떠 있는 폭탄 세 개 중 하나를 잡아 던진다. 착탄 지점에 원형 광역 피해가 발생한다. [폭탄 상태와 투척](../BlackGate/Assets/BlackGate/Game/RogueSoulBombs.cs) |
| Moon Glaive | 방에서 던진 초승달이 안쪽 적을 베고 다른 지점으로 유리를 빠져나온다. 되돌아올 때 고리에 손을 넣으면 12 MP 중 6 MP를 돌려받는다. [왕복과 받기](../BlackGate/Assets/BlackGate/Game/MoonGlaive.cs) |
| Lantern Mine | 모니터 경계에 지뢰를 건다. 적이 다가오기 전에 심지를 겨눠 핀치하면 방 쪽에 먼저, 0.22초 뒤 화면 안에 폭발이 일어난다. [심지와 피해](../BlackGate/Assets/BlackGate/Game/RogueRealmCombat.cs) |
| Wraith Lance · Hollow Nova | 한 마리를 작살로 화면 안까지 밀어 넣거나, 여러 적을 한 점에 모아 안쪽에서 터뜨린다. |
| Chain Lightning · Cinder Bloom · Rime Needle · Witchfire Fan | 방과 모니터 사이로 번개를 잇거나 화면 안 적중에 맞춰 바깥으로 불꽃을 내보낸다. 얼음으로 바깥 적의 접근을 늦추거나 부채꼴 주문으로 밀어낼 수도 있다. |
| Soul Siphon · Mirror Aegis | 처치 보상으로 체력을 되찾거나 방에서 막은 공격을 모니터 안으로 반사한다. |
| Mana Spring · Overcharge · Moon Ward | 각각 마나 용량과 회복, 직격 피해, 최대 체력과 회복을 높인다. |

## START RUN 이후 카드 선택까지

[현재 전투 배경](../Art/References/GhostHouse-05/courtyard-wave.jpg) · [시점을 바꿔 보는 카드 비행 시안](../Art/References/MoonCourt/opening.html) · [이전 안뜰에서 기록한 카드 비행 영상](../Art/References/MoonCourt/opening.mp4)

| 준비 완료 이후 | 물리적 모니터 | Quest가 방에 더하는 효과 |
| --- | --- | --- |
| 시작 입력 후 0.00~1.10초 | 타이틀 화면이 0.65초 동안 실시간 안뜰로 녹아든다. 유리 위에 포탈이 열린다. | 유령들이 놀던 자리에서 한 마리씩 모니터를 향해 방향을 돌린다. |
| 약 1.7~3.75초 | 유령의 앞부분이 유리 안쪽에 나타나고, 건너간 유령은 안뜰의 서로 다른 길로 방향을 튼다. 입구 중앙으로 실제 안뜰과 유령이 보인다. | 아직 넘어가지 않은 옷자락과 빛 꼬리가 유리까지 따라 들어간다. |
| 약 2.2~5.3초 | 유령들이 안뜰을 가로지르며 플레이어를 돌아본 뒤 멀어져 간다. 각 유령은 경계 통과 뒤 약 2.38초간 안쪽 무대에서 비행한다. | 마지막 유령이 건너간 뒤 금빛 테두리가 닫힌다. |
| 4.05~6.55초 | 세 능력의 색을 띤 불빛이 안뜰에서 차례로 출발한다. | 각 불빛이 모니터 밖으로 나와 대응하는 카드를 밝힌다. 6.55초에 선택 입력이 열린다. |

HTML은 게임의 비행 경로와 시간을 옮긴 모션 시안이다. 모니터 안쪽에는 [새 안뜰의 기준 프레임](../BlackGate/Assets/BlackGate/Resources/RogueOpening/CourtStandby.jpg)이 보인다. 점무늬는 헤드셋 패스스루가 차지하는 자리다. 시점 슬라이더로 방 쪽 카드와 화면 안쪽 무대의 깊이 차이를 볼 수 있다. 실제 게임은 보정된 화면 크기와 머리 위치에 따라 3D 무대를 투영한다. 타이틀은 [선택한 05번 원본](../Art/References/GhostHouse-05/title-source.png)을 사용한다.

## 무엇을 어디까지 검증했나

### Yonder 연결과 화면 감지

**이전 화면 보정 빌드의 실기기 기록** — 150,601,284바이트, SHA-256 `259073b61c5e23f84b0751530cb16320409c89689548b27cc87892dd31756ad6`. ARM64 네이티브 링크 결과, 카메라·공간 데이터·패스스루 선언, Unity 에셋 85개와 기존 서명 인증서를 확인했다. Gradle 빌드가 114개 작업을 완료했고, `adb install -r` 후 Quest에 설치된 APK도 같은 해시였다.

Windows 정식 빌드에 화면 종횡비가 맞지 않는 치수를 버리는 수정을 반영했다. 관리 어셈블리의 4,570개 항목에서 바뀐 함수는 `GameDisplaySize` 하나였다.

- 실제 앱으로 USB 플레이를 실행했다. 일반 Android 카메라와 공간 데이터만 승인된 최초 실행에서는 프레임을 받을 수 없었다. 사용자의 동의를 받아 이 게임에 Horizon OS 헤드셋 카메라 권한을 추가한 뒤 게임을 다시 전경에 올렸다. Quest 3가 1728×1728 카메라 영상으로 디스플레이 2번의 색면을 읽었고, 게임 좌표계에 0.598×0.336m 화면을 고정했다. 세 프레임의 모서리 위치 편차는 2.8mm였다. 수작업으로 잰 절대 정합 오차는 별도로 측정해야 한다. 이어 깊이 센서의 책상 감지도 확인했다.
- 배포 Windows 게임 창을 Windows 설정의 디스플레이 2번에 띄우고 테두리 없는 1920×1080 창이 정확히 화면 네 모서리에 맞는지 Win32로 확인했다. 같은 게임과 실제 Quest 3의 Android 셸 사이에서 USB WebSocket 연결을 열고 추적 대기 입력을 보냈다. 게임 상태 46개가 헤드셋으로 돌아왔으며 화면 크기는 598×336mm, 종횡비는 1.7778이었다. 이 검사는 헤드셋 앱의 실제 카메라 입력을 포함하지 않는다.
- 이 PC의 이더넷과 Quest의 Wi-Fi는 서로 다른 서브넷이다. Quest에서 PC의 LAN 주소로 보낸 무선 TCP 연결은 시간 초과였다. 실제 Wi-Fi 플레이는 같은 공유기에서 별도 확인이 필요하다.
- 연결한 Quest 3의 Android 셸에서 USB 역방향 포트로 Windows에 메시지를 보내고, 같은 소켓으로 PC의 응답을 받았다. 게임용 TCP 47610의 USB 매핑도 기기에서 확인했다.
- Unity에 포함된 Mono에서 WebSocket 클라이언트와 호스트를 실행했다. 머리 데이터와 22KB 상태의 양방향 전송, 인증 전 입력 거부, 틀린 PIN, 최초 페어링, 저장한 토큰으로 재접속, 다른 프로그램 비컨 무시를 검사했다. `python Tools/test_yonder_session.py`로 반복할 수 있다.
- Windows 게임에 PC 모의 헤드셋을 붙여 확인하려면 Python과 Node.js 22 이상에서 `python Tools/fake_headset.py`를 실행한다. 기본 대상은 로컬 PC다. 무선 발견과 인증은 `--discover --pair`, 게임 모니터에 보정용 색면을 실제로 띄우는 검사는 `--marker`를 사용한다.
- Yonder 원본과 동일한 화면 검출기로 합성 영상 8건을 검사했다. Quest 보정 로직은 PC 색면 표시 확인, 서로 다른 프레임 세 장의 일치, 움직임, 깊이 데이터 부재, 취소 및 권한 거부 등 11개 조건을 별도로 통과했다. `dotnet run --project Tools/MonitorChecks -c Release`로 19개 검사를 재현할 수 있다. 실제 방에서의 오차와 정합은 착용 검수 항목이다.

### 기존 배포본 기록

USB 자동 인식 도입 전 APK는 150,505,678바이트이며 SHA-256은 `135e3b9e69ebfe5ccd5f052de3fc9498dbc0a2ea2e340241c6d6dd4a4146583a`다. Unity Android ARM64 빌드는 오류 0개로 종료됐다. 패키지 ID `com.pinous.blackgate.quest`, 최소 API 32·대상 API 34, OpenXR·핸드 트래킹 라이브러리, 패스스루 기능, 기존 APK와 동일한 서명 인증서를 검사했다. IL2CPP 메타데이터에서 `RogueRun`, `RogueOpening`, `RogueDraft`, `SoulBombs`, `RoyalWarden`을 확인했다.

Quest 3에서 USB 디버깅 승인을 받은 뒤 `adb install -r`로 설치했다. 헤드셋의 패키지 관리자에서 버전 0.1.0(코드 1)을 확인했고 기기 내 `base.apk`의 SHA-256이 배포 파일과 일치했다. 라이브러리에 표시되는 이름은 **Don't Look Away**다. 시스템 대화상자가 닫힌 뒤 실제 기기에서 Unity 앱이 열리고 OpenXR 세션이 `XR_SESSION_STATE_FOCUSED`에 도달했다.

기존 Gradle 캐시에는 PC 안뜰용 텍스처 8개가 남아 있었다. 새 Quest 플레이어가 생성한 데이터 목록과 대조해 이 8개를 제외하고 Gradle로 다시 패키징했다. 최종 APK의 나머지 639개 엔트리는 모두 첫 Unity 빌드와 SHA-256이 같았다. `python Tools/check_court_assets.py --apk Builds/Quest/BlackGate.apk`로 배포 파일에 해당 텍스처가 없음을 다시 검사할 수 있다. 패키징 뒤 편집한 타이틀 및 주문 조명 소스는 이 APK와 Windows 배포본의 검증 범위에서 제외한다.

| 대상 | 결과와 범위 |
| --- | --- |
| USB 자동 인식 도입 전 Windows 플레이어 | 최종 Unity 빌드의 배포 파일 197개를 대조했고 달라진 9개의 SHA-256을 확인했다. 비표시 Windows 데스크톱에서 D3D11 WARP로 1,541 게임 프레임을 실행했다. 세 번의 드래프트, 세 웨이브와 적 21마리, 마나를 쓰는 현실 적 회수, 보스의 피격·회피·승리, 재도전 패배와 추적 복구를 통과했다. 같은 PC의 헤드셋 모의 클라이언트가 UDP 스냅샷 1,459개를 수신했다. 손과 머리 입력은 모의했다. [최종 실행 결과](LanternGarden/windows-run.txt) · [첫 주문](LanternGarden/windows-first-cast.mp4) · [모니터 카메라](LanternGarden/windows-monitor.jpg) |
| Quest 렌더 경로의 Windows 검사 | 640×360에서 손바닥 주문이 유리에 걸쳐 있는 순간 모니터 쪽에 598픽셀, 방 쪽에 1,853픽셀이 추가됐다. 양쪽 눈의 방 전용 레이어 검사를 통과했다. 저장한 모의 좌안에서는 136,883픽셀(59.4%)이 투명해 안뜰 대신 패스스루가 합성될 자리가 남았다. [모의 좌안과 세 장의 카드](LanternGarden/simulated-card-layer.png) · [보스가 유리를 지나는 순간](LanternGarden/windows-boss.jpg) |
| 전투 안뜰 | 초반 돌다리와 고딕 회랑을 되살리고 원래 모니터 카메라에서 세 번 촬영했다. 첫 버전에서 돌 전체에 번지던 자줏빛을 줄였다. 두 번째에서 달과 구름이 따로 뜨고 왼쪽 탑에 하늘색 틈이 보이는 문제를 찾아 세 번째에서 수정했다. 석회암 줄눈, 금속 초롱과 돌의 질감이 보이는 구도에서 창유리와 난간에만 색을 더했다. [같은 시점의 전후 비교](LanternGarden/court-comparison.jpg) · [Windows 전투 영상](../Art/References/GhostHouse-05/courtyard-wave.mp4) |
| 모니터 안의 깊이 | 게임 시계를 고정하고 모의 눈을 오른쪽으로 6.5cm 옮겨 같은 안뜰을 다시 렌더했다. 두 사진을 폭 800픽셀로 맞춘 뒤 명암 패턴을 대조하면 가까운 초롱이 46픽셀, 그 뒤 초롱이 59픽셀, 원형창이 68픽셀, 가장 먼 아치가 73픽셀 옆으로 움직인다. 실물 모니터에서는 보정 오차까지 확인해야 한다. [정면](LanternGarden/windows-monitor.jpg) · [옆으로 기울인 시점](LanternGarden/windows-lean.jpg) |
| 첫 주문의 빛 | 같은 카메라·착탄 위치·게임 시각에서 석재의 주문광만 켰다 꺼서 두 프레임을 대조했다. 최종 빌드의 640×360 캡처에서 한 채널 이상 3/255 밝아진 픽셀은 34,270개였다. 적 근처 돌길 표본 17,630개 중 12,894개가 밝아졌다. 하늘 4,104개, 먼 시계탑 19,431개, 반대편 초롱 6,785개 표본은 모두 같은 노출을 유지했다. 최종 Windows 어셈블리의 광원 계산에 33개 검사를 적용해 베젤 바깥 조준, 모니터 평면 전후, 영혼폭탄 착탄과 잔광 소멸을 확인했다. [주문광을 켠 프레임](LanternGarden/court-spell-lit.png) · [주문광을 끈 같은 프레임](LanternGarden/court-spell-unlit.png) · [게임의 광원 계산](../BlackGate/Assets/BlackGate/World/LanternCourt.SpellLight.cs) |
| 시작 버튼 | 실제 Windows 빌드에서 정상 타이틀을 띄우고 Unity Input System에 마우스 입력을 보냈다. 버튼 밖 클릭은 타이틀을 유지했고 START RUN 클릭은 오프닝과 세 장의 제안으로 이어졌다. 한 장을 선택한 뒤 첫 웨이브가 열렸다. 같은 검사는 저장소에서 `python Tools/review_court.py --title --width 960`으로 다시 실행할 수 있다. |
| 실행 경로 | 저장소의 배치 파일 10개를 전부 점검해 9개를 삭제했다. [플레이.cmd](../플레이.cmd) 하나에서 Quest 기본 실행과 `pc` 모의 실행을 고른다. 인수 처리와 실행 파일 누락을 포함한 다섯 경로를 대체 실행 대상으로 검사했다. |
| 플랫폼별 컴파일 | Unity 6000.3.13f1의 Bee 참조와 플랫폼 정의로 Windows·Android·Editor 런타임 소스 65개와 에디터 검사·빌드 소스 8개를 컴파일했다. 네 어셈블리에서 오류·경고가 나오지 않았다. 안뜰의 표면·하늘·불씨와 그림자 패스는 선형 및 감마 변형 16종을 DXC로 검사했다. |
| 게임 진행 | 독립 Mono 환경에서 인자 없는 규칙 검사 18개와 전체 [RogueRuleChecks.Run](../BlackGate/Assets/BlackGate/Editor/RogueRuleChecks.cs)을 실행했다. 서로 다른 시드의 정상 런 12회, 같은 시드 재현, 14장 등장, 마나 지불, 손에 잡았다 던지기, 왕복 무기 받기, 심지 점화, 피격과 회피, 결과 집계가 통과했다. 네이티브 회전 계산 일부, JSON 필드 왕복, 셰이더 속성 이름 식별자와 로그 출력에는 관리 코드 대역을 사용했다. Unity 직렬화와 Quest 입력은 실기기 검수 대상이다. |
| 유령의 집 | 여덟 마리의 20초 비행 경로를 0.025초 간격으로 검사했다(6,408개 위치). 좌우와 어깨 뒤를 지나는지, 앞쪽 낮은 유령에게 손이 닿는지, 시작 전환에서 경로가 이어지는지 확인했다. 서로 다른 대기 시점 세 곳에서 시작해 여덟 마리 모두 모니터의 같은 구멍을 한 번씩 통과해 안쪽에 도착하는 과정도 검사했다. 양손 접촉·누른 채 유지·떼고 재접촉·빠르게 스쳐 지나가기·추적 재개를 합성 손끝 좌표로 검사했다. 메시의 2,592개 삼각형에 대해서도 면 방향, UV 이음새, 닫힌 표면과 변형 범위를 확인했다. [검사 코드](../BlackGate/Assets/BlackGate/Editor/GhostHouseChecks.cs) · [모니터 타이틀 영상](../Art/References/GhostHouse-05/title-motion.mp4) · [이전 네 마리 버전의 눈높이 시뮬레이션](../Art/References/GhostHouse-05/room-view.mp4) · [이전 동선의 위에서 본 영상](../Art/References/GhostHouse-05/title-visitors.mp4) |
| 투영과 에셋 | 오프닝 불빛을 모니터 크기와 카드 위치 60개 조합에서 표본 검사했다. 화면 사각형 안에서 한 번씩 통과했다. Moon Glaive는 48가지 투척 조건에서 왕복 96번이 사각형 안에 들어왔다. 새 에셋 GUID, 두 렌더 카탈로그의 셰이더 등록, 카드 이미지 15종을 확인했다. |
| 이전 4.4초 오프닝 시안 | 5개 구간 이동, 재생·정지·되감기, 머리 위치 3개, 궤도 위의 303개 위치를 검사했다. 마지막 모니터에는 카드 0장, Quest 합성에는 3장이 그려졌다. 1600×900, 24 fps 영상에서 처음·유리 통과·카드 선택 프레임을 비교해 같은 돌 아치와 등불이 이어지는지 확인했다. 연출 4.40초 뒤에 선택 화면을 0.85초 더 보여 준다. |
| 지난 Windows 플레이어 | 모의 손으로 3회의 드래프트, 21마리 처치, 마나 회수기, 보스 피격·회피·승리·패배·재도전을 거쳤다. 오프닝과 신규 주문 추가 전의 빌드에서 얻은 [당시 기록](RogueRun/PASSED.txt)이다. |

**기기 검수가 남은 동작.** 같은 소스의 Windows와 Quest 패키지를 설치한 뒤 타이틀이 열린 채 고개를 돌려 유령의 크기·거리·룸 좌표 고정을 확인해야 한다. 이어서 고개를 좌우로 움직이며 유리 양쪽의 빛과 글레이브가 이어지는지 확인해야 한다. 핀치 한 번으로 카드 한 장만 선택되는지, 손 추적을 잃었다 복구한 직후 입력이 중복되는지, 보스가 손을 휘두르는 프레임에 양쪽 눈의 실루엣이 이어지는지는 실제 헤드셋을 쓰고 판단해야 한다. 최신 빌드의 Quest 프레임 시간도 미측정이다.

<details><summary>규칙 검사를 다시 실행하는 곳과 이번 출력</summary>

Unity Editor에서 `Black Gate → Check spell runs`를 실행하면 `BlackGate.EditorTools.RogueRuleChecks.Run()`이 게임의 상태 전이를 검사한다. 이번에는 같은 메서드를 독립 Mono 프로세스에서 호출했다. 아래는 그 실행의 마지막 출력이다.

```text
ROGUE BUST BURST PASSED: near-glass hold and uninterrupted lunge across left, centre and right head poses
ROGUE ROYAL REACH PASSED: 20 monitor/eye pairs, 1820 wrist samples, minimum head-to-hand distance 0.150 m
ROGUE RULES PASSED: 12 seeded full runs, repeat-seed replay, 14 draft cards, 11 active abilities, 3 passives, spell switching, impact timing and legacy IDs
PASS Run
```

</details>
