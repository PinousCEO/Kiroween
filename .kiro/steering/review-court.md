---
inclusion: manual
---
# 전투 안뜰 검수

1. QA/roguelike-audit.md에서 비교할 빌드와 캡처 방식을 확인한다. Art/References/GhostHouse-05/title-court-source.jpg의 돌길, 양옆 아치, 시계창 윤곽을 QA/LanternGarden/windows-monitor.jpg의 같은 위치와 비교한다. 같은 게임 시계에서 모의 눈을 6.5cm 옮긴 파일은 QA/LanternGarden/windows-lean.jpg다. 가까운 초롱과 먼 원형창의 이동량을 대조할 수 있다. 영상의 화면비나 카메라가 달라졌다면 해당 차이를 색보정 결과와 구분한다.
2. QA/LanternGarden/windows-first-cast.mp4에서 카드 선택 직후 손, 첫 주문의 꼬리, 첫 적의 눈을 순서대로 찾는다. 착탄 시 조명 때문에 적이 배경과 섞인다면 QA/LanternGarden/court-spell-lit.png와 court-spell-unlit.png의 같은 지점을 비교한다. 등불이나 장식이 어느 구간에서 주문을 덮는지 프레임이나 시각으로 보고한다. 영상을 읽을 수 있는 환경이면 프레임을 추출하고, 이미지만 볼 수 있으면 같은 실행에서 얻은 스틸을 사용한다.
3. BlackGate/Assets/BlackGate/Game/RogueRehearsal.cs의 CheckSpatialDraft와 양 눈 검사 결과와 QA/LanternGarden/simulated-card-layer.png의 좌안 캡처를 대조한다. 투명 영역에 안뜰이 섞이는지, 카드는 플레이어와 유리 사이에 있는지 확인한다. 실물 정합·패스스루 색과 지연은 실제 Quest를 착용한 기록이 있어야 판정할 수 있다.
4. 발견한 문제가 있다면 **장면과 근거 → 플레이 영향 → 한 가지 수정** 순서로 남긴다. 해당 버전에서 직접 본 항목, 이전 빌드에서 확인한 항목, 장치가 필요한 항목을 구별한다. 저장소의 과거 PASSED.txt만으로 방금 편집한 빌드를 승인하지 않는다.
