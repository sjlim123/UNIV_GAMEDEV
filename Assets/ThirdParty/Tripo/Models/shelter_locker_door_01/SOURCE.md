# shelter_locker_door_01 — 수납장 문짝 (두 장, 둘째는 좌우 반전)

- 만든 곳: Tripo AI 웹 스튜디오 (Holymolly Ltd), 2026-12-04, 맵 모델링 Tripo 세션 (맵 리팩토링 3라운드, 사용자 "3라운드 진행", 생성 직전 "추천 그림으로 생성 (280)")
- 만든 방법: 글 → 그림 (Nano Banana Pro, 1:1, 기본안·변형안 4장씩 8장 가운데 ①(c_0), 구독 무료 그림 횟수에서 0크레딧, 글자·로고 없음) → 고정밀 모델 H3.5 프리뷰 (텍스처 4K, 폴리곤 6만, 울트라 메시, 조명 제거, PBR, 8K 체험 끔) 70크레딧
  - 작업 번호: bdbbc813-3bd9-4dec-9545-42e335eabe92
  - 원본 삼각형 54,890개
- 받은 것: FBX(Blender 설정, 4K) zip 9.0 MB에서 FBX와 색 텍스처(basecolor)만. 색 텍스처는 4096 → 2048로 줄여 `Q3_매우높음/shelter_locker_door_01_q3_diff.jpg`. 원본은 `J:\UNIV_GAMEDEV\Blender_Model\shelter_locker_door_01\`
- 품질 4단계: 낮음 200 · 중간 600 · 높음 3,000 · 매우 높음 54,890 삼각형, 색 텍스처 256 · 512 · 512 · 2048. 낮음·중간·높음은 모양만 줄이고 텍스처를 새로 구움 (납작한 판이라 이음매를 지키며 줄이면 가장자리가 울퉁불퉁했다). 매우 높음 판도 뒷면을 평평하게 고친 메시 (TsFlattenBack: 판 뒤로 나온 점 2119개를 판 속으로). 도구 `Assets/Editor/GameSceneBuilder.TripoShelterDoors.cs` 메뉴 'Tripo 품질별 판·재질 만들기 (방공호 문짝)'
- 재질: `M_TR_shelter_locker_door_01_q0..q3` (URP Lit)
- Blender 점검 (2026-12-04, 창 없이 Blender 5.3): 구멍·비쳐 보임·떠 있는 조각 0 (조각 1개). Tripo가 뒷면에도 손잡이·환기 살을 만들어, 판을 만들 때 뒷면을 판 뒷면에 맞춰 평평하게 고침 (TtDeform TsFlattenBack). 사진 `Docs/맵모델링_미리보기/24_방공호_문짝/블렌더_점검/`
- 넣은 곳: 방공호. 수납장 문짝 둘 (Storage/DoorL·DoorR의 Leaf 자식, 0.848 × 1.88 × 0.078 m, z -0.015~+0.063, DoorR은 x 반전). 경첩 원통은 코드 부품 그대로 (`TsShelterDoors`). 충돌체·이름·자리·스크립트 참조는 그대로, 정적 플래그 없음 (움직이는 문)
- 권리: 사용자가 Tripo 유료 구독(Max 플랜)을 결제한 뒤 웹 스튜디오(studio.tripo3d.ai)에서 그 구독 크레딧으로 만들었다. Tripo 약관 5.2.2 — 유료 구독 중에 만든 결과물(Paid Content)은 사용자 것. 제조사 표시·글자는 없다
