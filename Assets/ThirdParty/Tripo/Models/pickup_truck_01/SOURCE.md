# pickup_truck_01 — 고장 난 픽업트럭

- 만든 곳: Tripo AI API (Holymolly Ltd), 2026-11-22, 맵 모델링 세션
- 만든 방법: 글 → 3D (text_to_model), 모델 v3.1-20260211, 게임용 저폴리(smart_low_poly), 면 제한 5000, 텍스처 standard (텍스처 모델 v3.5-20260815)
  - 작업 번호: 488d2baf-1412-4790-9a30-778db4d78e0d (생성, 30크레딧), 1ccfaec3-9a13-46a8-bfd9-78c87cc1bd7f (FBX 변환, 5크레딧)
  - 글: "Abandoned old small pickup truck being repaired, game prop. Conventional cab with hood in front, hood propped wide open showing an empty engine bay, all four wheels removed with empty wheel arches, open cargo bed. Faded dark blue paint, heavy rust, dents, dirt. Realistic proportions, generic design without any brand. Single object, no ground."
  - 빼는 글: "logo, brand badge, text, letters, license plate number, wheels, tires, ground plane, wooden blocks, people, fire"
- 파일
  - `pickup_truck_01.fbx`: Tripo FBX 변환 결과 (삼각형 7511개, 텍스처가 안에 들어 있지만 재질은 가져오지 않는다)
  - `pickup_truck_01_diff.jpg`: GLB에서 꺼낸 색 텍스처 원본 2048×2048. Unity에는 512로 들여온다 (Docs/텍스처_규칙.md 소품 규칙)
- 라이선스: Tripo API 약관(developers.tripo3d.ai/en/terms, 2025-07-11판) 5.2.2 — 유료 사용자는 만든 결과물의 권리를 가진다. 3.2 — 상업·비상업 용도로 쓸 수 있다. 무료 사용자는 5.2.1에 따라 Tripo가 권리를 가진다. 출처 표기 의무는 없다.

## 다시 만든 판 — 바퀴·엔진 없는 수리용 트럭 (2026-11-23)

- 왜: 처음 판(위)은 바퀴와 엔진이 붙어 나와 고치는 목표물(TruckSite)로 쓸 수 없었다. 사용자 "가로등·트럭 먼저" → "네, 둘 다" → "트럭 1만·가로등 직접"
- 만든 방법
  1. 위 처음 판을 Unity에서 비스듬히 찍었다 (`Docs/맵모델링_미리보기/10_가로등_트럭/참고그림/트럭_예전Tripo.png`)
  2. Tripo 그림 편집 (seedream_v5, 작업 130e1dda-37b1-4bea-8a7a-7d0ac07e9702, 5크레딧): 같은 차·칠·각도로 바퀴 4개와 엔진을 지우고 보닛을 연 그림
  3. 그림 → 3D (v3.1-20260211, 게임용 저폴리, 면 제한 10000, 텍스처 standard, 작업 d31b76aa-90a7-4275-9d9f-058470246fc6, 40크레딧)
  4. FBX 변환 (작업 06d399c7-c84e-487d-b1be-e32141f2f6f4, 5크레딧)
  - 앞선 실패: 면 제한 15000 판(작업 33e81d48, FBX 5a4b61f1, 45크레딧)은 짐칸 옆벽이 사라졌다. 얇은 판은 면 1만이 안전
- 파일: `Q3_매우높음/pickup_truck_01_q3.fbx`(삼각형 12,970) · `_q3_diff.jpg`(2048 → 1024, HighRes) · `_q3.prefab`. 낮음·중간·높음 `Q0_낮음`·`Q1_중간`·`Q2_높음/pickup_truck_01_q{n}.*` 삼각형 1,192 · 3,255 · 7,000 (도구 GameSceneBuilder.TripoTiers.cs). 방향: yaw 90°로 앞이 +Z
- 2026-11-23 사용자 통과. 재질 값·도시 넣기는 아직 (사진 Docs/맵모델링_미리보기/10_가로등_트럭)
- 권리 (11-23 사용자 확인): 모든 Tripo 작업은 사용자가 Tripo 유료 구독(Max 플랜)을 결제한 뒤에 했다 (API 크레딧은 구독과 별도 잔액이지만, 만든 때는 유료 구독 중). Tripo 약관(www.tripo3d.ai/terms, 2026-11-13판) 5.2.2 — 유료 구독 중이거나 유료 이용권으로 만든 결과물(Paid Content)은 사용자 것이고 구독이 끝나도 그대로다. 결제 영수증을 보관한다.

## 엔딩용 판 — 보닛 닫고 문 떼기 (2026-12-04)

- 왜: 사용자 결정 (12-04) "엔딩은 코드로 만들고 다듬는다, 트럭 문은 '가'(Blender에서 운전석 문을 떼어 실제로 여닫기)". 탈출 엔딩에서 1인칭으로 문을 열고 올라타 닫는다
- 만든 방법 (Blender 5.3, 크레딧 0): `Q3_매우높음/pickup_truck_01_q3.fbx`를 들여와
  1. 보닛(떨어진 조각)을 경첩을 축으로 52.4° 내려 닫고 14 mm(모델 단위) 내림, 보닛 받침 막대 지움
  2. 양쪽 문: 바깥 철판을 앞뒤 이음매(길이 축 −0.045 / 0.176)와 아래(−0.178)·창 아래 턱에서 잘라 떼고, 두께 9 mm(모델 단위) 판으로 만들어 안쪽 면·가장자리는 어두운 칠(실내 바닥 UV)로
  3. 차체 쪽 문틀·문턱: 바깥 철판 테두리와 실내 벽 테두리를 이어 막음 (어두운 칠)
  - 작업 파일(저장소 밖): `J:\UNIV_GAMEDEV\_ending\blender\truck_ending_v2.blend`, 확인 사진 `Docs/엔딩_제작/트럭_보닛닫기_문떼기_Blender확인.png`
- 파일: `Ending/pickup_truck_01_ending.fbx` (Body 12,642 · Door_NegY 844 · Door_PosY 844 면, 재질 없이 들여오고 실행 중 q3 재질을 쓴다, 읽기 켬) · `Assets/Resources/Ending/pickup_truck_01_ending.prefab` (q3 판과 같은 자리: FBX를 y 90° 돌림, 상자 오차 0)
- 쓰는 곳: `Assets/Scripts/Ending/EndingTruck.cs` (탈출 엔딩에서만 도시 트럭의 겉모습을 이것으로 바꿔 끼운다)
- 권리: 위 q3 판과 같다 (사용자 유료 구독 중 만든 Tripo 결과물을 사용자가 직접 고친 것)

## 엔딩용 운전석 안·바퀴 (2026-12-04)

- 왜: 사용자 (12-04) "트럭 외부 모델링 내부 모델링이 좀 필요할것 같습니다 모션과 모델링이 하나도 맞지 않습니다". 1인칭 탑승에서 손이 잡는 곳(문 안쪽 손잡이·열쇠·운전대 9시와 3시)에 실제 물건이 있게
- 만든 방법 (Blender 5.3, 크레딧 0, 코드로 모델링): 엔딩 판 몸통을 트럭 로컬 미터 좌표로 옮겨 놓고 그 안에 맞춰 대시보드·계기판 세 개·운전대(37° 누움)·열쇠·좌석·바닥·문 안쪽 판과 손잡이, 바퀴(타이어·휠·허브) 하나를 만들었다. 좌표 확인용 빈 점 MarkX/Y/Z
  - 작업 파일(저장소 밖): `J:\UNIV_GAMEDEV\_ending\blender\truck_interior_v2.blend` (v1에서 바퀴 고무 면 방향이 안쪽으로 뒤집혀 있어 밖에서 타이어가 안 보이고 휠만 보이던 것을 고침 — 12-04 사용자 "트럭 바퀴가 뚫려보이거나 투명하게 보이는 문제", 전후 `Docs/엔딩_제작/트럭바퀴_터널구멍_전후.jpg`)
- 파일: `Ending/pickup_truck_01_ending_parts.fbx` (Cab · SteeringWheel · Key · GaugeFaces · DoorInnerDriver · DoorInnerPassenger · TruckWheel, 재질 이름만 들여와 실행 중 게임 색으로) · `Assets/Resources/Ending/pickup_truck_01_ending_parts.prefab` (FBX를 y 180° 돌림, 빈 점 오차 0)
- 쓰는 곳: `Assets/Scripts/Ending/EndingTruck.cs` BuildParts (탈출 엔딩에서만. 바퀴는 네 바퀴 자리에 복제해 돌고 꺾인다)

## 덧댄 녹슨 철판 8장 (2026-12-04)

- 왜: 사용자 (12-04) "트럭 녹슨 철판들 트럭과 자연스럽게 붙도록 다듬을수 있을까요? 지금은 너무 장난감처럼 딱딱하게 트럭 옆에 뜬 느낌이에요". 예전 판은 2 cm 두께의 평평한 상자였다
- 만든 방법 (Blender 5.3, 크레딧 0, 코드로 모델링): 판마다 19×15 점을 엔딩 판 몸통(문 포함)에 옆으로 쏘아 맞힌 자리에 놓고(작은 홈은 건너가고 볼록한 곳은 몸에 붙게), 가장자리는 몸 쪽으로 눌러 붙이고, 모서리는 비스듬히 자르고 변은 조금씩 들쭉날쭉하게 했다. 두께 3 mm, 둘레 안쪽에 리벳을 약 7 cm 간격으로. 앞 펜더 판은 바퀴 구멍과 펜더 위 꺾인 곳을 피해 조금 내리고 줄였다
  - 품질 판별로 네 벌: 도시 트럭 몸통은 세부 묘사 품질에 따라 q0~q3 중 하나가 가까이 보이고 옆면이 판마다 다르다 (중간 q1은 펜더·짐칸 앞이 4~5 cm 안쪽). 그래서 같은 모양·리벳 자리의 철판을 엔딩 몸통(= q3), q2, q1, q0 몸통에 각각 투영해 네 벌 32장을 만들었다 (q0~q2 몸통은 Unity에서 트럭 좌표 그대로 꺼낸 OBJ). 판과 몸통 사이 틈(가운데, 중앙값/최대): 모든 판 6~8 mm / 최대 24 mm. 한 벌만 쓸 때 중간 판에서는 17~56 mm였다. q1 오른쪽 앞 펜더는 1.23 m 높이의 4 cm 턱을 피해 그 판만 조금 낮고 작다
  - 고친 것 (12-04 검토): 모서리를 비스듬히 자른 곳에서 두께를 줄 때 안쪽 면 꼭짓점이 몸통 안쪽으로 길게 밀려 운전석 문 판에 가시가 생겼다 → 안쪽 면은 바깥 면 바로 3 mm 안쪽으로
  - 작업 파일(저장소 밖): `J:\UNIV_GAMEDEV\_ending\blender\truck_plates_v2.blend` (v1은 한 벌), 전후 사진 `Docs/엔딩_제작/트럭_철판_전후.jpg`·`트럭_철판_품질별_전후.jpg`
- 파일: `Ending/pickup_truck_01_plates.fbx` (판 32장 = 8장 × 네 벌, 이름 끝 `_q0`·`_q1`·`_q2`, 끝이 없으면 q3·엔딩용. 모두 33,000면 남짓, 재질 없이 들여옴) · `Assets/Resources/Ending/pickup_truck_01_plates.prefab` (FBX를 y 180° 돌림, 빈 점 오차 0)
- 쓰는 곳: `Assets/Scripts/Ending/TruckPlates.cs` (도시 트럭 정비소 `TruckSite.Start`에서 예전 상자 판 대신 보이게 한다. 게임 중 다 고친 트럭과 엔딩 모두. `TruckPlateTiers`가 지금 세부 묘사 품질의 판에 맞는 한 벌만 켜고, 엔딩은 q3 벌로 고정. 재질은 예전 녹슨 쇠를 어둡게 한 복사본)
- 권리: 위 q3 판의 모양에 맞춰 새로 만든 것 (사용자 프로젝트용)
