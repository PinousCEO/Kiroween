# Kiro로 안뜰 전투 이어서 개발하기

이 저장소에 설정한 Kiro 작업은 **첫 주문이 손에서 모니터를 넘어갈 때, 플레이어가 빛의 이동과 적중 지점을 놓치지 않는지 확인하고 수정하는 것**이다. 게임을 편집하는 세션과 최종 화면을 따로 보는 읽기 전용 리뷰어를 사용할 수 있다.

## Kiro IDE에서 시작

이 PC에는 Windows 사용자용 **Kiro IDE 1.4.154**가 설치돼 있다. 시작 메뉴의 바로가기와 AWS Kiro 서명을 확인했다. 새 PowerShell에서 `kiro "$([Environment]::GetFolderPath('MyDocuments'))\GitHub\Kiroween"`으로 프로젝트를 직접 열 수도 있다. [공식 IDE 사용 안내](https://kiro.dev/docs/ide/setup/)

1. Windows 시작 메뉴에서 **Kiro**를 열고 본인 계정으로 로그인한다. **File → Open Folder**에서 `Documents\GitHub\Kiroween`을 선택한다. 왼쪽 파일 목록에 `.kiro`와 `BlackGate`가 함께 보이는 위치다. [공식 설치](https://kiro.dev/docs/getting-started/installation/) · [프로젝트 열기](https://kiro.dev/docs/getting-started/first-project/)
2. [초반 안뜰과 현재 안뜰의 비교](QA/LanternGarden/court-comparison.jpg), [최종 Windows 전투 컷](Art/References/GhostHouse-05/courtyard-wave.jpg)을 연다. 두 이미지를 Kiro 채팅에 첨부하면 어느 구도와 색을 유지할지 같은 화면을 보면서 요청할 수 있다.
3. **Kiro → Specs → lantern-court**에서 `tasks.md`의 **1번**을 연다. 아래 ‘첫 세션에서 할 일’의 요청을 넣는다. 수정한 파일은 에디터의 변경 비교에서 보고, 새 캡처를 같은 카메라의 이전 컷과 나란히 확인한다. [Kiro Specs](https://kiro.dev/docs/specs/)

로컬 PC로 다른 게임을 하는 동안에는 Kiro Web에서 GitHub 저장소의 코드 검토·스펙 편집을 맡길 수도 있다. 웹 세션은 원격 복제본을 사용한다. 로컬 Unity 빌드와 실제 Quest의 손 추적·모니터 정합은 이 PC에서 확인한다. [클라우드 세션 사용법](https://kiro.dev/docs/cloud-sessions/)

### Kiro가 작업할 때마다 Allow를 묻는 경우

채팅의 `Allow`는 현재 작업 한 번을 승인한다. 지금 대화에서 일반 작업을 자동 승인하려면 입력칸의 권한 메뉴에서 `Approve for me`를 고른다. 이 PC의 IDE 1.4.154에서는 `Ctrl + Shift + P`로 `Kiro: Enable Approve For Me (Workspace)`를 실행하면 이 프로젝트에서 새로 시작하는 채팅에도 적용된다. [공식 자동 승인 안내](https://kiro.dev/docs/permissions/#approve-for-me)

이 프로젝트를 열고 있을 때 파일 수정·삭제와 셸 명령까지 일괄 허용하려면 `Kiro: Open Permissions (Workspace)`로 본인의 권한 파일을 연다. `policies:` 목록에 `allow-all`을 추가하고 채팅에서 `Accept file changes`를 선택한다. 이 권한은 개인 설정으로 저장된다. Kiro가 보호하는 `.git`이나 훅 파일을 수정할 때는 다시 물을 수 있다. [권한 프리셋과 예외](https://kiro.dev/docs/permissions/#policy-presets)

## 터미널에서 같은 프로젝트 열기

새 PowerShell에서 아래 세 줄을 실행한다. 첫 로그인 때 브라우저의 계정 선택과 승인은 본인이 한다. Google 계정을 쓰려면 `github` 대신 `google`을 선택한다. 이미 로그인했다면 두 번째 줄을 건너뛴다. CLI는 이 폴더를 작업공간으로 인식한다. [공식 로그인 안내](https://kiro.dev/docs/getting-started/authentication/)

```powershell
Set-Location (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'GitHub\Kiroween')
kiro-cli login --social github --use-device-flow
kiro-cli --v3
```

이 PC에는 AWS 서명과 공식 SHA-256을 확인한 Windows용 Kiro CLI 3.8.2가 설치돼 있다. 이미 열려 있던 셸에서 `kiro-cli`를 찾지 못하면 새 PowerShell을 열거나 `& "$env:LOCALAPPDATA\Kiro-Cli\kiro-cli.exe" --version`으로 확인한다. 다른 PC는 공식 다운로드의 Windows CLI를 사용한다. [설치](https://kiro.dev/docs/getting-started/installation/) · [폴더 열기](https://kiro.dev/docs/getting-started/first-project/)

로그인 후 같은 폴더에서 `kiro-cli agent validate --path .kiro/agents/court-reviewer.json`으로 리뷰어 설정을 확인하고 `kiro-cli agent list`에서 **court-reviewer**를 찾을 수 있다. 이 PC에서는 로그인 전 두 명령 모두 계정 인증 단계에서 멈추는 것을 확인했다.

## 첫 세션에서 할 일

IDE에서는 위 Specs 목록을 사용하고, CLI에서는 채팅에 `/spec`을 입력해 `lantern-court`를 선택한다. 처음 이 저장소를 신뢰할지 물으면 루트 경로와 훅의 명령을 확인한다. 첫 작업으로 아래 문장을 그대로 넣을 수 있다. [작업 목록](.kiro/specs/lantern-court/tasks.md) · [Kiro Specs](https://kiro.dev/docs/specs/)

> lantern-court의 1번 작업을 진행해 줘. 기존 돌다리와 아치가 보이는 원본, 이번 Windows 빌드의 첫 웨이브와 첫 주문을 같은 구도에서 비교해. 유령의 눈이나 첫 주문이 배경과 실제로 섞이는 구간을 찾아서, 원인이 되는 조명 또는 셰이더만 고쳐 줘. 방에 배경이 생기지 않는지도 확인해. 직접 본 프레임·변경 파일·검사 결과를 보여 줘. 내가 다른 게임을 하는 동안은 화면을 띄우지 말고 기존 캡처와 가벼운 검사부터 써 줘.

| Kiro 기능 | 이 게임에서 쓰는 방법 |
| --- | --- |
| Steering | 매 대화에 05번 초롱, 눈만 있는 유령, 원본 안뜰과 MR 경계 규칙을 제공한다. [게임 방향](.kiro/steering/game-direction.md) |
| Specs | 화면 깊이, 첫 주문 시인성, 좌우 눈의 패스스루를 각각 수용 기준으로 둔다. 편집·PC 재실행·Quest 실측에 다른 작업 항목을 쓴다. [요구사항](.kiro/specs/lantern-court/requirements.md) · [설계](.kiro/specs/lantern-court/design.md) |
| Agent Hook | Kiro가 안뜰 셰이더, 관련 코드, 카탈로그, 텍스처 메타데이터를 저장하면 PC의 텍스처·셰이더 GUID와 Quest 텍스처 분리를 검사한다. Python 표준 라이브러리만 쓰며 GPU·Unity를 열지 않는다. [훅](.kiro/hooks/court-assets.json) · [Kiro Hooks](https://kiro.dev/docs/hooks/) |
| 수동 시각 검수 | 채팅에서 `/review-court`를 선택하거나 메시지에 `#review-court`를 붙인다. 독립 검토가 필요하면 PowerShell에서 `kiro-cli --v3 --agent court-reviewer`로 읽기 전용 세션을 연다. 사용한 캡처 파일이나 이미지 첨부를 지정하고 다른 커밋 자료는 시점을 밝힌다. [검수 지침](.kiro/steering/review-court.md) · [Kiro 사용자 정의 에이전트](https://kiro.dev/docs/custom-agents/) |

## Kiro IDE에 붙여 넣을 효과음 제작 요청

미리듣기 43개를 만든 뒤 게임 이벤트를 검사했다. 후속 사운드 작업은 첫 타이틀의 잘못된 재생, 오프닝 흡입음, 손과 화면 사이의 발사·착탄 순서부터 재현할 수 있다. [효과음 재생 경로 검수](QA/roguelike-audit.md#효과음-재생-경로-검수)

> 이 저장소의 할로윈 MR 로그라이크에 실제 효과음을 제작하고 게임 이벤트에 연결해 줘. 플레이어는 Quest를 쓰고 맨손으로 마법을 쏘며, 실제 모니터가 방과 마법 세계를 나눈다. 따뜻한 초롱과 장난치는 유령을 살리고, 해골 왕의 손이 유리를 깨는 순간에는 공격 방향과 회피 타이밍이 귀로도 읽혀야 한다.
>
> 1. `BlackGate/Assets/BlackGate/Game/RogueGame.cs`의 카드 정의, 전투 부분 클래스, `Game/Sound.cs`, `BlackGateGame.Volume`과 Quest 쪽 음량 동기화를 먼저 읽어. 기존 재생기를 쓸 수 있는 부분을 살리고, Unity 합성이나 재생성 가능한 로컬 WAV로 직접 제작해. 프로젝트에 유료 호출을 추가하려면 별도 승인을 받아. 게임 창이나 내 스피커를 켜지 말고 미리듣기는 파일로 남겨.
> 2. 기본 Palm Bolt와 액티브 11종(Cinder Bloom, Rime Needle, Chain Lightning, Wraith Lance, Witchfire Fan, Hollow Nova, Soul Bombs, Lantern Mine, Soul Siphon, Mirror Aegis, Moon Glaive)을 전부 다뤄. 각 스킬은 조작과 결과를 소리로 구별할 수 있어야 해. 영혼폭탄은 궤도·잡기·던지기·원형 폭발, 글레이브는 출발·귀환·받기, 지뢰는 설치·기폭, 방패는 막기·반사가 들리게 해. 패시브 Mana Spring, Overcharge, Moon Ward는 획득과 강화 시점에 짧게 알리고 지속 효과가 프레임마다 울리지 않도록 해.
> 3. 타이틀에는 작은 유령 여덟 마리가 날아다녀. 손끝으로 건드리면 가볍게 톡, START RUN을 누르면 포탈이 열리고 방 여러 곳에서 개별 유령의 소리가 궤적을 따라 모니터 안쪽으로 날아가도록 해. 이 흡입음은 매 런 시작 연출에만 연결해. 이어서 MR 카드 등장·가리키기·선택, 장착 주문 전환, 마나 부족, 웨이브 시작·종료, 유령·호박·망령의 등장·탈출·피격·처치·회수, 보스의 공격 예고·유리 파손·휘두르기·명중·회피, 승패·재시작까지 연결해. 반복이 많은 소리에는 작은 변주와 동시 재생 제한을 둬. 보스의 공격 예고가 다른 소리에 묻히지 않게 해.
> 4. 손과 방 쪽은 Quest의 보정된 좌표에서, 모니터 안쪽은 PC에서 들려야 해. 경계를 통과하는 한 발이 같은 순간 두 기기에서 겹치거나 중간에 새로 발사된 것처럼 들리지 않게 해. PC 단독 모드에서도 전체 동작을 들을 수 있어야 해. 최초 실행은 무음으로 두고 플레이어가 효과음을 켜거나 끌 수 있게 해. 추적 소실·재접속·일시정지·재시작 때 지속음과 이전 이벤트를 정리해. 진행 중인 맨손 선택 수정은 보존해.
> 5. 기본탄, 선택 가능한 14장 각각, 몬스터 3종, 보스, 승패까지 실제 게임 이벤트를 실행해 보며 발생 횟수, 소리 위치, 중복 및 음소거 여부를 검증해. 특히 시작 포탈과 영혼폭탄 폭발은 이동 경로를 듣고 구분 가능한지 확인해. 간단한 미리듣기 파일과 검수표(이벤트·예상·실제·검증 환경)를 남기고, PC 모의 검증과 실제 Quest 청취 결과를 따로 기록해.

> 6. PC의 이전·현재 스냅샷이 같은 가변 게임 상태를 가리켜도 폭탄 잡기·던지기·피격 소리가 정확히 한 번 나는지 검사해. 초기 연결과 음소거 해제 때는 지난 이벤트 재생 0회, 새 카드 선택 1회, 시작 포탈 진입음은 유령마다 1회여야 해. 모니터 쪽과 Quest 방 쪽에서 각각 들린 이벤트를 따로 세어 줘.

## Kiro에 게임 전체 테스트 맡기기

`Kiroween` 폴더를 연 Kiro IDE 일반 채팅에 다음 요청을 넣는다.

> 이 게임을 발표 전에 끝까지 검수해 줘. README.md와 QA/roguelike-audit.md에서 기존 실행 방법과 테스트를 먼저 찾아. 타이틀에서 시작해 MR 카드 세 장 중 하나를 고르고, 10라운드에서 일반 적 80마리를 상대하고 해골 보스를 이기는 흐름과 패배 후 재시작하는 흐름을 각각 확인해. 액티브 11장과 패시브 3장의 동작, 마나 소모, 손에서 모니터 안으로 이어지는 마법, 시작 직후 방에 떠 있던 유령 여덟 마리가 모니터 포탈로 들어가는 연출, 보스의 피격과 회피, 추적 소실과 재연결도 검사해. 다른 Unity 빌드가 진행 중이거나 내가 PC로 게임 중이면 새 빌드나 게임 창을 띄우지 말고 기존 캡처와 가벼운 검사부터 실행해. 어떤 커밋과 빌드를 확인했는지 적어. 항목별로 이번에 직접 실행한 검사, 기존 기록에서 확인한 결과, 헤드셋에서 확인할 부분을 표시해. 문제가 재현되면 입력 순서, 예상 결과, 실제 결과, 해당 로그나 화면을 붙여 줘.

실기기를 연결한 뒤에는 같은 채팅에서 [Quest 연결과 보정](README.md#quest-setup)을 열고, 첫 카드 선택·모니터 양쪽의 주문 연결·보스 회피부터 직접 확인한다. 빌드 날짜와 헤드셋 모델을 기록하면 이전 실행 결과와 대조할 수 있다.

## 무엇을 검수할 수 있나

- **즉시 실행** — 저장소 루트에서 `python Tools/check_court_assets.py`. 원본 컬러·릴리프·하늘/달 맵 8개, 안뜰 셰이더 3개, 릴리프의 선형 임포트, Quest 카탈로그를 점검한다. 다른 편집기나 사람이 직접 저장했을 때도 이 명령으로 확인할 수 있다.
- **Windows 렌더** — 최신 캡처는 [모니터 카메라](QA/LanternGarden/windows-monitor.jpg), [손과 첫 주문](QA/LanternGarden/windows-first-cast.mp4), 비교 기준은 [원래 안뜰](Art/References/GhostHouse-05/title-court-source.jpg)이다. 실제 실행 파일의 검수 인수는 `-gate-rogue-test -gate-court-review`다. 자세한 결과는 [검수 기록](QA/roguelike-audit.md)에 있다. 모의 입력으로 캡처한 투명 좌우 눈은 방 쪽 렌더 구성을 검사할 수 있다.
- **내가 다시 촬영하려면** — Windows에서 Python과 pywin32를 준비하고 PC가 한가할 때 `python Tools/review_court.py`를 실행한다. 배포된 플레이어를 별도 비표시 데스크톱에서 WARP 소프트웨어 렌더러로 한 번 완주한다. 출력은 `%TEMP%\KiroweenReviews\` 아래 실행별 폴더의 `QA/RogueRun`, `QA/player.log`, `Frames`에 남는다. 시작 버튼은 `--title`, 보스가 화면을 넘는 PC·방 영상의 연속 프레임은 `--boss-film --width 960`으로 따로 찍을 수 있다. 이 검수는 직접 시작할 때만 실행한다. [재촬영 도구](Tools/review_court.py)
- **Quest 실측** — 실제 기기와 같은 소스의 실행 파일을 준비하고 [연결·보정 절차](README.md#quest-setup)를 따른다. 맨손으로 왼쪽·오른쪽 끝 카드를 각각 고르고 손을 놓은 다음, 첫 주문을 쏜다. 핀치 도중 선택 카드가 바뀌는지, 주문이 손끝에서 모니터 같은 위치로 이어지는지 기록한다. 보스가 휘두를 때는 실제 고개를 옆으로 옮겨 양쪽 눈에서 손목이 이어지고 회피 판정이 맞는지 본다. 헤드셋 모델·모니터 보정 크기·실측 프레임 시간도 기록한다. 기기를 쓸 수 없는 세션에서는 이 항목을 보류한다.

## 해커톤에서 Kiro 사용을 설명할 때

인수인계 당시 Codex가 이 설정·스펙·검수 스크립트를 썼고 Kiro IDE 및 CLI를 설치했다. IDE는 사용자용 설치 등록·서명·시작 메뉴 바로가기를, CLI는 버전 실행을 확인했고 Python 검수도 수행했다. 그 시점에는 Kiro 사용자 로그인이 필요했다. 이후 실제 Kiro 세션에서 처리한 작업마다 **사용한 기능, 발견한 문제, 실제 수정 커밋, 재현 가능한 검사나 화면**을 연결해 발표 자료에 남긴다. 예전 Yonder에서 가져온 모니터 보정이나 통신 코드는 [개발 기록](구현계획.md)과 구분한다. 대회는 CLI 사용을 허용하며 루트 `.kiro`, 실제 활용에 관한 설명과 기존 코드 공개를 요구한다. [2026 공식 규정](https://kiroween.devpost.com/rules)
