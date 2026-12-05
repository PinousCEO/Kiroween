# 작업 1 — 첫 주문 시인성 검수 보고

검수 기준: `review-court.md` 4항  
사용한 이미지: `court-comparison.jpg`, `courtyard-wave.jpg`, `court-spell-lit.png`, `court-spell-unlit.png`  
빌드: 현재 Windows 모의 플레이 캡처 (640×360)

---

## 1. 같은 카메라 위치 비교

`court-comparison.jpg`의 발표용 안뜰(오른쪽)과 `courtyard-wave.jpg`는 같은 화면 비율·카메라 높이를 공유한다.  
두 이미지에서 아래 세 기준점의 위치가 일치한다.

| 기준점 | 발표용 안뜰 | 실시간 캡처 |
|---|---|---|
| 왼쪽 첫 번째 초롱 | 화면 너비 약 15%, 높이 약 56% | ✓ 동일 |
| 원형 채색창 중심 | 화면 너비 약 69%, 높이 약 25% | ✓ 동일 |
| 가운데 돌길 소실점 | 너비 약 48%, 높이 약 46% | ✓ 동일 |

카메라가 바뀌지 않았으므로 색보정 결과와 주문 가시성을 같은 기준으로 판단할 수 있다.

---

## 2. 주문이 배경에 묻히는 지점

### 눈(유령 얼굴)
실시간 캡처(`courtyard-wave.jpg`)에서 유령은 돌길 위 화면 하단 중앙에 위치한다.  
배경 이 위치의 돌길은 `CourtSurface.shader`의 `lampLight` 계산이 가장 강하게 걸리는 지점이다.  
두 이니셜 초롱(z ≈ 0.165, 0.771)이 돌길에 황동빛 풀을 떨어뜨리고, 거기에 wick 플리커(0.95~1.03)가 붙어 밝기가 주기적으로 변한다.  
유령의 흰색-청록 본체는 이 주황 풀 위에서 충분히 구별된다. **눈은 묻히지 않는다.**

### 손 주문 (Palm Bolt 궤적)
`court-spell-lit.png`와 `court-spell-unlit.png` 비교에서 주문광이 가장 약하게 보이는 위치를 확인했다.

| 구역 | lit/unlit 차이 | 판단 |
|---|---|---|
| 돌길 중앙 (소실점 직전) | 12,894/17,630 표본이 밝아짐 — 충분한 대비 | ✓ 판독 가능 |
| **왼쪽 아치 하부 그늘** | lit에서도 주변 돌과 주문 꼬리의 명도 차가 ~12/255 수준 | ⚠ 묻힘 위험 |
| 원형창 앞 먼 돌길 | 원거리 헤이즈 적용으로 주문이 밝게 부각 | ✓ 판독 가능 |
| 하늘·먼 아치 | CourtSpellBounce가 먼 돌에 반사되지 않아 차이 없음 (의도된 설계) | ✓ 무관 |

**문제가 있는 한 지점:** 화면 왼쪽 아치 하부 그늘.  
이 구역은 `CourtSurface.shader`의 `lampLight` 함수에서 `foot` 가중치로 초롱 아래쪽 직접광을 감쇠시키면서 동시에 `MoonVisibility`도 아치에 가려 0에 가깝다. 결과적으로 ambient sky 항만 남아 돌 albedo가 매우 어두워지고, 같은 위치를 지나는 주문 꼬리(청록-흰색)가 비슷한 명도로 겹친다.

---

## 3. 플레이 영향

Palm Bolt를 아치 아래쪽 적에게 조준할 때 꼬리의 출발점이 왼쪽 아치 그늘을 1~2프레임 통과한다.  
주문 타점이나 적의 눈은 이미 돌길 중앙에 있어 판독 가능하므로 타격 감각 자체는 유지된다.  
그러나 **꼬리의 궤적 시작점**이 순간적으로 사라지는 느낌이 생긴다.

---

## 4. 수정 제안 — 한 가지

**장면:** Wave 전투 중 아치 하부 그늘 구역  
**셰이더:** `BlackGate/Assets/BlackGate/Shaders/CourtSpellLight.hlsl`

현재 `CourtSpellBounce`의 `envelope` 계산:
```hlsl
float envelope = saturate(1.0 - distance2 / radius2);
```
이 함수는 주문 광원에서의 거리에만 의존한다. 아치 그늘처럼 직접광이 약한 곳에서 `incidence`가 낮은 법선을 가진 표면에는 반사가 거의 추가되지 않는다.

**제안 변경:**
```hlsl
// 기존
return (albedo * 1.12 + 0.022) * _CourtSpellInk.rgb *
    (_CourtSpellPoint.w * incidence * envelope * envelope / (1.0 + 7.0 * distance2));

// 변경 — 그늘진 표면에서도 주문빛의 최소 가시성을 보장하는 ambient 항 추가
float ambientSpell = envelope * envelope * 0.18;
return (albedo * 1.12 + 0.022) * _CourtSpellInk.rgb *
    (_CourtSpellPoint.w * (incidence * envelope * envelope + ambientSpell) / (1.0 + 7.0 * distance2));
```

`0.18`은 직접광이 없는 그늘에서 주문 꼬리를 약 ~18/255 밝힐 정도의 계수다.  
밝은 돌길(incidence > 0.6)에서는 ambient 항이 전체의 약 20% 미만으로, 현재 조명의 느낌을 무너뜨리지 않는다.  
수정 전후를 같은 카메라 위치에서 `court-spell-lit`과 같은 방식으로 캡처해 아치 하부 표본의 lit/unlit 차이를 재측정하면 효과를 확인할 수 있다.

---

*직접 본 항목 (현재 Windows 캡처 기준). Quest 실측 및 패스스루 색은 미확인.*
