# Kiroween · 할로윈 MR 로그라이크

기본 게임은 실제 모니터를 마법 전투의 경계로 사용하는 할로윈 MR 로그라이크입니다. 매 런에서 무작위로 제시한 카드 세 장 중 한 장을 고릅니다. 손을 들어 짧게 뻗으면 손바닥에서 출발한 주문이 모니터 안으로 넘어가 유령, 잭오랜턴, 모자 쓴 망령을 맞힙니다.

**MR 데모에는 Windows PC와 Quest 3가 함께 필요합니다.** Windows 게임은 모니터 안쪽을, Quest 앱은 실제 방 쪽을 그립니다. Unity 에디터 설치 없이 실행할 수 있습니다. 저장소에서 받을 때는 Git LFS로 빌드 파일까지 내려받고 `Builds/Windows` 폴더 전체를 유지하세요. [Windows 게임 파일](Builds/Windows) · [Quest APK](Builds/Quest/BlackGate.apk) · [USB로 시작하기](#quest-setup)

[게임 흐름 20초 보기](QA/LanternGarden/windows-run.mp4) · [원래 안뜰과 새 조명 비교](QA/LanternGarden/court-comparison.jpg) · [Kiro IDE에서 이어서 만들기](KIRO.md)

- 엔진: Unity 6000.3.13f1 / URP 17.3 (Forward+) / OpenXR + Meta OpenXR / AR Foundation
- Unity 프로젝트: `BlackGate/`, 게임 코드: `BlackGate/Assets/BlackGate/`
- 로그라이크의 이전 Windows 검수 캡처는 `QA/RogueRun/`에 있습니다. [첫 카드 선택](QA/RogueRun/draft-1.jpg) · [보스전 승리](QA/RogueRun/victory.jpg)
- 05번 타이틀에서 보던 돌다리와 시계창이 그대로 전투 무대가 됩니다. 초롱 위로 불씨가 떠오르고, 유리를 넘어간 주문이 주변 돌에 주문색을 비춥니다. [Windows 전투 영상](Art/References/GhostHouse-05/courtyard-wave.mp4) · [전투 캡처](Art/References/GhostHouse-05/courtyard-wave.jpg) · [같은 시점에서 본 원본과 수정본](QA/LanternGarden/court-comparison.jpg)
- [Windows 빌드에서 찍은 손과 첫 주문](QA/LanternGarden/windows-first-cast.mp4)은 모의 손으로 플레이할 때의 화면입니다. [실행 파일의 모니터 카메라 캡처](QA/LanternGarden/windows-monitor.jpg)에서 안뜰만 볼 수도 있습니다.
- [움직이는 초롱 타이틀 · 모니터 영상](Art/References/GhostHouse-05/title-motion.mp4)은 게임의 타이틀 셰이더로 렌더링했습니다. 초롱이 고리에 매달려 흔들리고, 유령이 떠오르면 글자와 명판이 차례로 드러납니다.
- [플레이어 눈높이에서 본 네 유령 · 8초 영상](Art/References/GhostHouse-05/room-view.mp4)은 게임의 유령 메시와 좌표를 사용한 시뮬레이션입니다. 실제 방이 보일 영역은 회색으로 표시했습니다.
- [유령의 집 시작 화면과 방 안 동선 · 9초 영상](Art/References/GhostHouse-05/title-visitors.mp4)에서 왼쪽은 모니터, 오른쪽은 실제 게임 좌표를 위에서 본 모습입니다. [선택한 05번 타이틀](Art/References/GhostHouse-05/title-source.png)
- 첫 주문 세 장이 모니터에서 방으로 넘어오는 경로는 [카드 비행 시안](Art/References/MoonCourt/opening.html)에서 구간별로 볼 수 있습니다. [검수 기록](QA/roguelike-audit.md)
- Quest 3에 최신 APK를 설치하고 기기 내 파일을 대조했습니다. 손 추적, 모니터 정합, 패스스루 전투는 착용 검수 항목입니다. [기기 검수 현황](QA/roguelike-audit.md)
- [실행 및 검수 기록](QA/roguelike-audit.md) · [에셋 출처](ASSETS.md)

## 1. 바로 실행

PC와 Quest를 USB 데이터 케이블로 연결하고 `플레이.cmd`를 더블클릭하세요. 런처가 승인된 Quest를 찾고, 설치된 APK를 비교한 뒤, 헤드셋을 착용하면 게임을 엽니다. 헤드셋으로 모니터 전체를 바라보면 PC가 잠시 색 표식을 표시해 실제 화면 위치를 찾습니다. PC만 사용하는 모의 플레이는 `.\플레이.cmd pc`로 시작합니다. [최초 연결 및 보정](#quest-setup) · [Quest APK](Builds/Quest/BlackGate.apk) · [기기 검수 기록](QA/roguelike-audit.md)

| 환경 | 시작 방법 | 첫 조작 |
|---|---|---|
| 실제 모니터 + Quest | USB 디버깅을 허용한 Quest를 연결한 뒤 PC에서 `플레이.cmd`를 더블클릭합니다. 헤드셋을 쓰고 게임 모니터를 바라봅니다. [USB·Wi-Fi 연결](#quest-setup) | 모니터의 **START RUN**을 가리키고 핀치하거나 오른쪽 트리거를 누릅니다. 첫 주문은 이어서 나타난 MR 카드 세 장 중에서 고릅니다. |
| Windows PC만 사용 | 프로젝트 폴더의 PowerShell에서 `.\플레이.cmd pc`를 실행합니다. | **START RUN**을 클릭하거나 Space로 시작합니다. 이어서 `1`·`2`·`3`으로 카드를 고르고 클릭으로 공격합니다. 방향키로 둘러보고 `Home`으로 모니터를 다시 봅니다. |

한 런은 초롱 속 유령의 타이틀 화면, 첫 주문 선택, 세 웨이브의 마법 전투, 해골 왕 보스전, 승패 결과와 재도전으로 이어집니다. 승패 화면에는 처치 수(보스 포함 최대 22), 화면 안으로 돌려보낸 적 수, 회피한 보스 휘두르기 횟수, 습득한 주문 등급과 패시브가 표시됩니다. New Run으로 다시 시작하면 집계가 초기화됩니다.

### 한 런의 진행

모니터에는 05번 시안의 초롱 속 유령과 **START RUN**이 보입니다. 연결과 보정이 끝나면 Quest 패스스루 위로 유령 네 마리가 나타납니다. 방 안 유령의 얼굴에는 짙은 두 눈이 있습니다. 몸이 도는 것보다 먼저 눈길이 친구에게 가고, 방향을 바꾸면 옷자락이 한 박자 뒤따라옵니다. 민트색과 보라색 유령은 어깨 뒤까지 날아가며 술래를 바꿉니다. 작은 하늘색 유령은 꿀빛 유령 뒤에 숨었다가 양옆으로 얼굴을 내밉니다. 시작 전에는 이 장난을 계속 지켜볼 수 있습니다. 시작을 선택하면 제목이 실시간 안뜰로 녹아들고 유령들은 옆으로 흩어집니다. 안뜰에서 작은 불빛 세 개가 모입니다. 각각 이번에 뽑힌 카드의 색으로 빛나며 모니터를 건너 플레이어 앞의 MR 카드에 닿습니다. 이 연출은 4.4초간 진행되며, 0.3초가 지난 뒤 새로 핀치하거나 오른쪽 트리거 또는 PC의 `Space`를 누르면 바로 카드 선택으로 넘어갑니다. 선택은 손을 떼고 다시 누를 때 이루어집니다. 추적이 끊기거나 일시정지하면 연출 시계도 멈춥니다.

카드 선택이 열리면 손으로 가리킨 카드의 금색 테두리가 켜지고, 핀치하면 주문을 배웁니다. 다음 카드는 웨이브 사이에 도착합니다. 모니터 화면 안에는 가까운 황동 초롱, 아치 회랑, 먼 시계탑이 보입니다. 옆으로 고개를 기울이면 초롱 너머로 보이는 아치와 하늘이 달라집니다. 가운데 돌길은 유령을 겨눌 수 있도록 비워 두었습니다.

각 웨이브에서 5마리, 7마리, 9마리를 처치하면 해골 왕이 나타납니다. 현재 소스의 덱은 **직접 쓰는 마법 12종과 패시브 3종**, 총 15장입니다. 첫 세 장은 모두 마법이고, 다음 두 번의 선택에는 패시브가 최대 한 장씩 나옵니다. 웨이브마다 한 장을 배우고, 배운 공격 주문은 전투 중 바꿔 쓸 수 있습니다. 기본탄 Palm Bolt는 처음부터 무료입니다.

첫 웨이브에서는 정찰 유령이 모니터 옆으로 날아 나오는 동안 다음 적이 화면 안에서 접근합니다. 첫 선택에는 영혼폭탄·작살·공간 붕괴·반사 방패·중력 포탈 중 적어도 하나가 포함됩니다. 카드를 고르면 문양이 손바닥에 내려앉고 보정된 화면에 빛이 닿습니다.

| 전투에서 하고 싶은 일 | 주문과 효과 |
|---|---|
| 내 주변에 떠 있는 폭탄으로 무리를 공격하기 | **Soul Bombs**를 장착하면 플레이어 주변에 영혼폭탄 세 개가 떠다닙니다. 손 가까이의 폭탄을 집어 모니터 안으로 던지면 착탄점을 중심으로 충격파가 퍼집니다. 방에 나온 적을 겨누면 방에서도 터집니다. |
| 돌아오는 무기를 받아 마나 회복하기 | **Moon Glaive**는 모니터 안의 목표를 지나 방향을 틀고, 화면의 다른 지점으로 빠져나옵니다. 나갈 때와 돌아올 때 각각 적을 벨 수 있습니다. 돌아오는 순간 실제 방의 금색 고리에 손을 넣으면 마나 6을 회복합니다. PC에서는 이때 클릭합니다. |
| 밖의 몬스터를 안쪽 적에게 들이받히기 | **Wraith Lance**로 방에 나온 몬스터 한 마리를 걸어 모니터 안으로 밀어 넣습니다. **Hollow Nova**는 겨눈 지점으로 방에 나온 적을 최대 세 마리까지 모아 안쪽에서 폭발시킵니다. |
| 손앞의 위협을 역이용하기 | **Mirror Aegis**로 공격이 닿는 순간 막으면 반사탄이 모니터를 넘어 안쪽 적이나 해골 왕을 때립니다. **Lantern Mine**은 화면 경계에 설치합니다. 적이 다가오면 터지며, 먼저 터뜨리려면 켜진 도화선을 가리키고 핀치하거나 트리거를 누릅니다. PC에서는 도화선을 겨누고 `F`를 누릅니다. 방 쪽 폭발에 이어 화면 안에서도 충격파가 퍼집니다. |
| 방과 화면의 적을 함께 공격하기 | **Chain Lightning**은 양쪽 적을 번개로 연결합니다. **Cinder Bloom**은 화면 안에 적중하면 방에 있는 적에게 불길을 내뿜습니다. |
| 바깥쪽 적의 접근 저지하기 | **Rime Needle**이 적중하면 바깥쪽 적의 접근이 잠시 멎습니다. 세 방향으로 퍼지는 **Witchfire Fan**은 바깥의 적을 화면 쪽으로 밀어냅니다. |
| 생명 회복과 몬스터 회수 | **Soul Siphon**은 처치·보스 반격으로 생명을 회복하고, 방에서 처치하면 안쪽의 적에게도 에너지가 이어집니다. **Gravity Well**은 다른 주문을 장착한 동안에도 당기기 동작으로 탈출한 몬스터를 산 채로 회수합니다. |

패시브는 **Mana Spring**(마나 최대치·회복), **Overcharge**(직격 피해), **Moon Ward**(최대 체력·회복)입니다.

영혼폭탄을 발표에서 바로 보여주려면 이 소스를 빌드한 뒤 PC 실행 인수로 `-gate-rogue -gate-soul-bombs`를 사용합니다. 첫 세 장에 **Soul Bombs**가 들어오는 고정 시드를 사용하며, 평소처럼 MR에서 카드를 직접 선택합니다. PC 모의 실행은 `-gate-rogue-preview -gate-soul-bombs`입니다.

Quest에서는 패스스루에 보이는 본인의 손으로 주문을 쏩니다. PC 미리보기에서는 장갑을 낀 오른손으로 주문 발사와 회수 동작을 보여 줍니다. [발사 순간](QA/RogueRun/hand-cast.jpg) · [회수 순간](QA/RogueRun/recall.jpg)

이전 Windows 빌드에서 모의한 MR 시점으로 주문 다섯 종의 전이와 피해를 기록했습니다. 모니터 바깥의 검은 영역은 Quest 패스스루가 보이는 자리입니다. [주문별 검사 결과](QA/RealmMagic/effects.tsv) · [중력 포탈의 방 쪽 효과](QA/RealmMagic/Recall-75-room.jpg) · [카드 선택부터 보스 승리까지의 검사 결과](QA/RogueRun/PASSED.txt)

해골 왕의 이마가 처음 닿은 자리에 가는 금이 뻗고 그 아래 액정이 검게 번집니다. 다음 공격 때도 금은 처음 생긴 자리에 남습니다. [보스 공격 시 모니터 캡처](QA/KingBurstOblique/contact-monitor.jpg)

| 입력 | 게임 안에서 일어나는 일 |
|---|---|
| 검지로 카드를 가리키고 핀치 · 컨트롤러 트리거 · PC 1/2/3 | 카드 한 장을 선택합니다. 공격 주문은 바로 장착되고 중력 포탈은 당기기를 해금합니다. 패시브 효과는 즉시 적용됩니다. |
| 검지를 펴고 엄지와 중지를 맞대기 · 오른쪽 컨트롤러 A · PC E/마우스 휠 | 이번 런에서 배운 공격 주문 사이를 전환합니다. |
| Soul Bombs를 장착한 상태에서 핀치 유지 → 던지며 펴기 | 폭탄을 집어 겨눈 뒤 놓습니다. 가볍게 손가락을 펴면 조준한 방향을, 빠르게 던지면 손의 이동 방향을 사용합니다. 컨트롤러는 트리거를 잡았다 놓습니다. PC의 MR 모의 시점에서는 폭탄을 좌클릭한 채 조준하고 놓습니다. 모니터만 보는 PC 모드에서는 누르면 가까운 폭탄을 집습니다. |
| 손을 가슴 높이로 들고 목표를 향해 짧게 뻗기 · 컨트롤러 트리거 · PC 좌클릭 | 손에서 주문이 한 번 발사됩니다. 안쪽 적을 맞히려면 주문의 경로가 실제 화면 사각형을 통과해야 합니다. 마나가 부족하면 기본 탄환이 발사됩니다. |
| Gravity Well을 고른 뒤 손가락을 집고 몸 쪽으로 당기기 · 오른쪽 그립 · PC Q/우클릭 | 방으로 나온 몬스터가 있을 때 마나 24를 소모합니다. 머리부터 포탈을 넘어간 몬스터는 모니터 안에서 계속 싸웁니다. |
| 몸을 옆으로 기울이기 · PC A/D | 해골 왕이 두 손을 든 채 모니터 안에 멈춥니다. 이마가 유리를 깨면 한쪽 어깨와 오른팔을 밀어 내 한 번 크게 휘두릅니다. 아래 갈비뼈와 반대 손은 유리 안에 남습니다. 팔을 옆으로 피하고 **Counterspell now!**가 뜰 때 반격하세요. |
| 결과 화면에서 손을 뻗기 · PC R | 새 덱과 가득 찬 체력으로 다시 시작합니다. |

<details>
<summary>이전 방어전과 감옥 프로토타입의 진행 및 조작 기록</summary>

### 이전 시연

면접실에서 마지막 동작을 마친 뒤 G를 누르면 자동 포탈 시연을 볼 수 있습니다. 유령 12마리 단독 사냥은 Windows 플레이어에 `-gate-hunt`를 주어 실행합니다.

### 별도 모드 · 할로윈 방어전

방어전만 시연하려면 지도에서 **Monster defense** 또는 `B`를 누릅니다. 모니터 속에서 처음 여덟 마리가 모이고, 유리를 통과해 플레이어를 향해 다가옵니다. 잭오랜턴, 보랏빛 박쥐, 페퍼민트 골렘, 쪼개지는 포장 사탕, 꼬마 민트와 왕관을 쓴 호박 왕을 각각 다른 메시로 그립니다.

- 검지 또는 컨트롤러로 겨누면 자동 발사합니다. 몬스터가 몸에 닿으면 하트가 줄어듭니다. 처치하면 보석이 날아와 경험치가 쌓입니다.
- 레벨이 오르면 모니터에 강화 카드 세 장이 뜹니다. 카드를 가리킨 뒤 핀치하거나 트리거를 당겨 한 장을 선택합니다. PC에서는 클릭 또는 `1`·`2`·`3`을 사용합니다.
- 전투 시간 2분 30초에 호박 왕이 나타납니다. 보스를 처치하면 승리하고 하트 5개를 모두 잃으면 패배합니다. 결과 화면에서 `R`로 재시작하거나 `Enter`로 돌아갑니다.

웨이브, 피격, 보석과 11가지 강화는 Yonder의 전투 시뮬레이션을 사용합니다. 이 프로젝트의 PC가 전투를 진행하고, Quest는 손 입력을 보내며 최신 위치 스냅샷으로 실제 방 쪽을 렌더링합니다. [Yonder 원본 코드](https://github.com/PinousCEO/MetaVR_Hack/blob/53f978a9c1925333d04e89595a75dbe1238b6840/MetaVRHack/Assets/LivingPartner/Shared/Swarm.cs)

## 2. 보관된 공포 프로토타입

이 절은 이전 면접실·가고일 시나리오의 개발 기록입니다. 소스에서 이전 모드를 확인하려면 Windows 실행 파일에 `-gate-locks`를, 다섯 감옥 버전에는 `-gate-archive`를 지정합니다.

금속 다이얼 세 개를 클릭해 호박색 눈금을 위쪽 표시와 맞추고 링크를 엽니다. 감시망에는 방 다섯 곳의 카메라 기록과 중앙 포트가 보입니다. 면접실과 가고일 방은 차례로 입장할 수 있고 나머지 세 채널은 열람 전용입니다. 채널을 선택하고 같은 카드의 **Open channel**을 누르면 기록 화면이 실제 방으로 전환됩니다. 지도에서는 우하단 메신저가 동작하고, 방 안에서는 송수신이 끊깁니다.

면접실에서 마지막 질문에 Y로 답하면 남자가 의자를 짚고 앞으로 몸을 던져 손을 번갈아 디디며 모니터 밖으로 기어 나옵니다. 탈출 동작은 2.15초이며 끝에서 책상 쪽에 몸을 낮춥니다. PC와 Quest는 무음으로 시작하고 질문은 화면에서 읽습니다. 소리가 필요할 때만 PC의 일시정지 메뉴에서 음량을 올립니다.

| 방 | 플레이어가 시험하는 것 | 입력과 결과 |
|---|---|---|
| 면접실 `BLOCK_7A` | 옆으로 몸을 기울여도 남자가 내 눈을 따라오는가 | PC에서는 얼굴을 보며 `A` 또는 `D`를 잠시 누릅니다. 질문에 클릭 또는 `Y`·`N`으로 답합니다. 보인다고 답하면 남자가 모니터 밖으로 나옵니다. 부인하면 남자가 쓰러지고 첫 연결이 끊깁니다. |
| 가고일 `NODE_01` | 석상을 시야에 둔 채 옆 석판의 문양을 읽을 수 있는가 | `1`·`2`·`3` 또는 선택 버튼으로 현재 모양을 입력합니다. 틀리면 같은 문양을 다시 봅니다. 시선이 끊기면 석상이 사라집니다. 뒤에서 들리는 소리를 따라 돌아보면 실패합니다. PC에서는 방향키로 고개를 돌립니다. |

실패 화면에서 **RECONNECT TO MAP**을 누르면 실패한 방을 다시 열 수 있습니다. 앞서 끊은 연결은 보존됩니다. 두 개체를 처치하면 **CORE**를 열 수 있고 이번 플레이 구간이 끝납니다. 면접실 질문은 화면에 표시되며 현재 입력 수단은 키보드와 마우스입니다.

### 기존 다섯 감옥 데모

1. **첫 화면(암호 자물쇠)** — 배경은 첫 감옥의 실제 감시 영상이 블록 모자이크로 암호화된 것. 세 링을 돌려 표식을 홈에 맞출 때마다 영상이 선명해지고, 링크를 개통하면 모니터 패널에 첫 실금
2. **노드 그래프** — 다섯 감옥 카드(실시간 피드, 미방문은 모자이크). 카드를 열면 카드가 그대로 감옥 화면으로 커짐
3. **다섯 감옥** — 각각 표식 3개를 기록하면 `VERIFIED`, 그리고 그 존재가 방으로 넘어옴
4. **역방향 봉인(REVERSE)** — 다섯 기록이 모두 모이면 열림. 각 존재를 그 규칙을 거꾸로 써서 다시 유리 안으로 돌려보냄
5. **결과** — 시나리오 모드 A/B 에 따라 엔딩 2종

### 다섯 감옥과 대표 연출

| 노드 | 존재 | 규칙 | 대표 연출 |
|---|---|---|---|
| NODE_01 | **Gargoyle** | 보지 않는 동안에만 움직인다 | 화면에서 눈을 떼면 받침대가 비고, **의자 뒤에 서 있다** |
| BLOCK_7A | **Watcher** | **눈동자**가 내 실제 머리 위치를 따라온다(눈이 먼저, 고개는 늦게) | 불이 세 번 꺼질 때마다 가까워져 있다 → 유리를 침(패널 파손·피) → **양손이 화면을 뚫고 나와 모니터 좌우 끝을 움켜쥠** → 머리·어깨를 끌어냄 → 책상 위를 기어 옆으로 내려섬. PC는 아직 안쪽에 남은 몸, 헤드셋은 이미 나온 몸을 그림 |
| HASH_FRAGMENT | **Crawler** | 빈 감옥인 줄 알았는데 유리 바로 위에 붙어 있었다 | 바닥 판을 기록하는 순간 피드가 고정 카메라로 끊기고, **양쪽 발톱이 모니터 좌우를 쥔 채 머리가 화면 밖으로 나온다** → 모니터 위에 올라앉음 → 벽 → 천장 → 낙하 |
| MIRROR_1F | **Imitator** | 내 머리와 손을 그대로 따라 한다 | 표식을 기록하려면 내가 고개를 돌려야 한다. 끝나면 나보다 **먼저** 일어나 유리에 얼굴을 대고, 다음 순간 **내 옆에 같은 자세로 서 있다** |
| VOID_C4 | **Unlit** | 빛이 닿으면 멈추고 어둠에서 걷는다 | **내 손의 컨트롤러가 유일한 조명** — 빛이 모니터를 통과해 감옥 안을 비춘다. 마지막엔 **내 방의 불이 꺼지고** 어둠 속 어딘가에 서 있다 |

### MR 전용 연출 (헤드셋에서만 성립)

- 헤드 커플드 창: 머리를 움직이면 모니터가 진짜 창처럼 시차를 가짐 (오프축 투영)
- 면접실에서는 보정된 유리 평면에서 몸을 나눕니다. 화면 안쪽은 PC가, 바깥쪽은 Quest가 그립니다. 별도의 아카이브 연출에서 테두리를 잡을 때만 베젤 옆과 위로 돌아가는 손가락에 9 cm 두께를 적용합니다.
- 패스스루 암전(Veil): 방의 조명이 죽는 연출. 컨트롤러 손전등 원뿔과 모니터 빛만 뚫림
- 컨트롤러 손전등: 빔이 현실 방 → 유리 → 감옥 안으로 이어짐
- 현실 바닥 접지 그림자, 현실 책상 위 봉인 링
- 모니터 오클루더: 가상 존재가 실제 모니터 뒤로 가려짐
- Imitator 가 내 머리 방향·손 위치를 실시간 복제

## 3. 보관된 감옥 모드의 조작

### PC (헤드셋 없이 시뮬레이션)

| 입력 | 동작 |
|---|---|
| 마우스 | UI 클릭 / 손전등 조준 |
| `W A S D`, 우클릭 드래그 | 탐색형 감옥(Gargoyle, Crawler) 안 이동/시선 |
| `E` | 표식 기록 |
| `← → ↑ ↓` | 가상 머리 돌리기 (화면에서 눈 떼기) |
| `,` `.` | 가상 머리 좌우로 기울이기(lean) |
| `Home` | 머리 정면 복귀 |
| `V` | 개발자·아카이브 모드에서 가상 방 미리보기 전환 |
| `Tab` | 릴레이 메신저 창(오른쪽 아래) 접기/펴기 |
| `Esc` | 일시정지 (볼륨·밝기) |
| `F1` | 개발자 메뉴 (`-gate-dev` 일 때만) |

### Quest

- 오른손 트리거: 서베이 단계 기록 / 손전등은 컨트롤러 방향
- `B`: 서베이 처음부터

</details>

<a id="quest-setup"></a>

## 4. PC ↔ Quest 연결

**USB로 시작하는 방법**

1. 개발자 모드를 켠 Quest를 데이터 전송용 USB 케이블로 PC에 연결하고, 처음 나타나는 USB 디버깅 요청을 헤드셋에서 허용합니다. Windows에 Android SDK Platform-Tools 또는 Unity Android 모듈이 설치돼 있어야 합니다.
2. PC에서 `플레이.cmd`를 더블클릭하면 Windows 주 모니터를 사용합니다. Windows 디스플레이 설정에 표시된 번호를 지정하려면 `플레이.cmd 2`처럼 실행하세요. 런처가 해당 화면에 게임을 맞춰 열고, 승인된 USB Quest 한 대에 TCP 47610을 연결합니다. 설치된 APK가 저장소 빌드와 다를 때만 업데이트합니다. 헤드셋을 쓰고 잠금을 풀면 Quest 앱을 엽니다. USB로 플레이하는 동안은 케이블을 연결해 두세요.
3. 헤드셋에서 카메라 사용 요청을 허용하고 모니터의 네 모서리가 모두 보이게 바라봅니다. PC에 잠시 나타나는 색 표식을 Quest 카메라가 여러 프레임에서 확인하면 타이틀이 돌아옵니다. 현재 머리 위치를 좌석 기준으로 삼고, 지원되는 환경에서는 방의 깊이로 책상 높이를 확인합니다. 카메라 권한이나 유효한 측정값이 없으면 헤드셋이 수동 모서리 보정을 안내합니다.
4. `START RUN`을 가리켜 핀치하거나 오른쪽 트리거를 누릅니다. USB 설치나 앱 실행이 대기 중이면 `%TEMP%\Kiroween-QuestLink.log`에서 런처 상태를 확인할 수 있습니다.

**Wi-Fi로 시작하는 방법**

- PC와 Quest를 서로 통신할 수 있는 같은 로컬 네트워크에 연결합니다. Quest에는 저장소에서 제공하는 같은 버전의 APK를 설치합니다. PC 게임을 켜고 헤드셋 라이브러리의 **알 수 없는 출처 → Don't Look Away**를 엽니다.
- PC는 UDP 47611로 자신의 주소를 알립니다. 헤드셋이 이를 발견하면 TCP 47610의 WebSocket에 연결합니다. 최초 연결 때 PC 타이틀 하단의 `Wi-Fi pairing` 옆 여섯 자리 숫자를 헤드셋에 입력하세요. 각 숫자를 바라보고 핀치하거나 컨트롤러 트리거를 누르면 됩니다. 다음 연결부터는 저장한 인증 정보를 사용합니다.
- Windows 방화벽에서 연결 허용을 묻는다면 해당 로컬 네트워크의 PC 게임에 수신을 허용합니다. 무선 공유기의 기기 격리가 켜져 있으면 USB 연결을 사용할 수 있습니다. 이미 PC로 라우팅 가능한 네트워크에서 자동 발견만 실패한다면, PC의 사설 IPv4 주소 한 줄을 헤드셋의 `/sdcard/Android/data/com.pinous.blackgate.quest/files/pc-address.txt`에 저장하면 같은 페어링 절차로 접속합니다.

연결 후 PC가 진행 상태를 결정하고, Quest가 보고한 머리·손 자세와 보정 결과를 받아 게임 스냅샷을 돌려줍니다. 개발용 전송 검수는 Windows에서 `python Tools/test_yonder_session.py`로 실행합니다. USB 터널이 사용하는 루프백 경로, 무선 최초 페어링·재연결, 비컨 발견을 독립 포트로 검사합니다. [Yonder 원본 전송](https://github.com/PinousCEO/MetaVR_Hack/blob/53f978a9c1925333d04e89595a75dbe1238b6840/MetaVRHack/Assets/LivingPartner/Character/HostLink.cs)

## 5. 감옥 프로토타입 개발자 메뉴

Windows 실행 파일에 `-gate-dev`를 지정하고 `F1`로 엽니다.

- 체크포인트: 각 감옥 직전 / `ALL OUT`(다섯 모두 방에 있음)
- 패널: `FRACTURE`, `BLOOD + CRACK`
- 연출 단독 재생: `STATUE BEHIND`, `WATCHER EXIT`, `MONITOR PEEK`, `CEILING`, `DROP`, `MIRROR`, `BLACKOUT`
- 복귀(봉인) 연출: 존재별 버튼
- `MESSAGE`(릴레이 메시지 테스트), `SCENARIO A/B`(엔딩 분기 전환)

## 6. 시나리오/대사 바꾸기 (코드 수정 없음)

기본 플레이의 방 순서, 노드 지도, 지도에서 받는 대사, 방의 질문·선택지와 마지막 포트 문구는 [LockTrial.json](BlackGate/Assets/BlackGate/Resources/LockTrial.json)에서 바꿀 수 있습니다. `lockOrder`에서 면접실은 1, 가고일은 0입니다. 대사는 `linked`와 `lock.severed` 같은 진행 이벤트에 연결합니다. 시나리오 원고는 독립 문서입니다.

공통 문구와 기존 다섯 감옥 데모는 [Scenario.json](BlackGate/Assets/BlackGate/Resources/Scenario.json)을 사용합니다.

- `strings` : UI 문구 테이블
- `nodes` : 그래프에 보이는 노드(장식 노드 포함)
- `cells` : 다섯 감옥의 `code / name / ward / glyphs(표식 3개 이름) / brief`
- `lines` : 릴레이 대사. `on`(이벤트: `boot`, `linked`, `cell.enter`, `cell.learned`, `entity.room`, `cell.verified`, `all.out`, `reverse.open`, `contained`, `ending` …), `cell`(특정 감옥 한정), `mode`(A/B), `from`, `text`, `delay`, `replies`(선택지)
- `endings` : `mode` 별 엔딩 제목/본문
- `cipherKey` : 암호 다이얼 정답

감옥 **수**는 `Core/Wire.cs` 의 `Subject.Count = 5` 에 묶여 있습니다. 새 존재를 추가하려면 `World/` 에 Actor, `Game/Flow.cs` 에 `Tick…` 규칙, `World/Cells.cs` 에 방 하나를 더합니다.

## 7. 빌드와 검증

```sh
sh Tools/unity.sh BlackGate.EditorTools.GateBuild.ChecksAndWindows build-windows      # 에디터 체크 + Windows 빌드
sh Tools/unity.sh BlackGate.EditorTools.GateBuild.Quest build-quest Android            # Quest APK
./Builds/Windows/BlackGate.exe -gate-rehearsal -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile QA/rehearsal.log
./Builds/Windows/BlackGate.exe -gate-lock-test -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -logFile QA/lock-play.log
./Builds/Windows/BlackGate.exe -gate-defense-test -gate-monsters -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile QA/monster-world-play.log
./Builds/Windows/BlackGate.exe -gate-rogue-test -gate-film -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -logFile QA/rogue-play.log
./Builds/Windows/BlackGate.exe -gate-hunt-test -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -logFile QA/hunt-play.log
```

기존 로그라이크 캡처는 Windows 플레이어에 손과 머리 입력을 모의해 기록했습니다. 검은 여백은 실제 플레이에서 Quest 패스스루가 보이는 영역이며, 보라색 장갑은 PC 미리보기의 손 위치 표시입니다. 새 실행 파일에서 `-gate-rogue-test`를 주면 게임 규칙을 그대로 사용해 세 웨이브, 보스, 입력 복구, 패배와 재시작을 검사합니다. [카드 선택](QA/RogueRun/draft-1.jpg) · [보스전 승리](QA/RogueRun/victory.jpg)

이전 유령 사냥은 Windows 빌드에 손과 머리 입력을 모의로 넣어 검사했습니다. `-gate-hunt-test`는 공격하지 않고 기다리기, 빗맞히기, 포획, 해골의 돌진·피격·회피·반격, 승리와 패배, 재시작, 추적 복구, 마우스 클릭을 검사합니다. `-gate-film`을 함께 주면 승리까지 30fps 프레임을 기록합니다. [유령 사냥 검사 결과](QA/GhostHunt/PASSED.txt)

`-gate-motion [-gate-motion-only exit-room,peek,…]` 은 모든 연출을 30 Hz 고정 시계로 재생하며 0.2초마다 프레임을 `QA/Motion/` 에 남깁니다. `python Tools/motionsheet.py <이름>` 으로 한 장에 모아 **동작을 동작으로** 검수합니다(정지 화면 한 장으로는 어색함이 안 보입니다).

`-gate-rehearsal` 은 빌드된 플레이어에서 암호 → 다섯 감옥 → 역방향 봉인 → 엔딩 → 재시작까지 **실제로 플레이하면서** 상태를 단언하고,
`QA/Play/` 에 스크린샷과 `timing.txt`, `PASSED.txt`(또는 `FAILED.txt`)를 남깁니다.

새 두 방의 검증 캡처는 `QA/LockTrial/`에 있습니다. `-gate-motion-only exit-room,drop`을 지정한 동작 캡처는 `QA/MotionSelected/`에 기록합니다. 에디터 메뉴 **Black Gate → Check finger contacts and landing**에서 팔걸이와 손목 거리, PC·Quest 모델 간 관절 위치 차이, 크롤러의 낙하 연속성을 확인할 수 있습니다.

방 쪽 효과의 투명 영역은 Quest에서 실제 방이 보일 자리입니다. PC 검수에서는 헤드셋 전용 장면을 별도로 생성하고 좌우 눈 위치에서 각각 렌더링합니다. 유령과 PC 화면을 숨긴 상태에서도 불티와 기류가 보정한 모니터 테두리 바깥에 그려지는지 확인합니다. [모니터 외부의 효과](QA/GhostPortal/room-effects.png) · [포탈 검사 결과](QA/GhostPortal/PASSED.txt)

`-gate-defense-test`는 포탈에서 전투 진입, 모의 검지·핀치와 키보드 카드 선택, 피격, 승패, 재시작을 검사합니다. 이 리허설은 보스 구간의 시계와 체력을 테스트용으로 조정합니다. 별도로 원본 전투 시뮬레이션의 테스트 21개를 통과했고, 여기에는 정상 게임 시계와 보스 체력으로 끝까지 진행하는 케이스가 포함됩니다. 패스스루와 실제 손 인식은 기기 검수가 남아 있습니다. [웨이브 캡처](QA/MonsterDefense/wave-27.jpg) · [방어전 검사 결과](QA/MonsterDefense/PASSED.txt)

저장 위치는 `Builds/Windows/UserData/`입니다. 로그라이크는 실행할 때 새 런을 시작합니다. 면접실 시연은 `black-gate-locks.json`, 기존 다섯 감옥은 `black-gate.json`, 개발자 메뉴는 `black-gate-dev.json`을 사용합니다.
