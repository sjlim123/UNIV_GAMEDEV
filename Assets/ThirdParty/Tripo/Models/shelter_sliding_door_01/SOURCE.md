# shelter_sliding_door_01 — 발전기실 미닫이 철문짝

- 만든 곳: Tripo AI 웹 스튜디오 (Holymolly Ltd), 2026-12-04, 맵 모델링 Tripo 세션 (맵 리팩토링 3라운드, 사용자 "3라운드 진행", 생성 직전 "추천 그림으로 생성 (280)")
- 만든 방법: 글 → 그림 (Nano Banana Pro, 1:1, 기본안·변형안 4장씩 8장 가운데 ②(c_1), 구독 무료 그림 횟수에서 0크레딧, 글자·로고 없음) → 고정밀 모델 H3.5 프리뷰 (텍스처 4K, 폴리곤 6만, 울트라 메시, 조명 제거, PBR, 8K 체험 끔) 70크레딧
  - 작업 번호: 735caff0-d0e1-4622-8b68-8df24046e568
  - 원본 삼각형 56,526개
- 받은 것: FBX(Blender 설정, 4K) zip 9.2 MB에서 FBX와 색 텍스처(basecolor)만. 색 텍스처는 4096 → 2048로 줄여 `Q3_매우높음/shelter_sliding_door_01_q3_diff.jpg`. 원본은 `J:\UNIV_GAMEDEV\Blender_Model\shelter_sliding_door_01\`
- 품질 4단계: 낮음 300 · 중간 800 · 높음 4,000 · 매우 높음 56,526 삼각형, 색 텍스처 256 · 512 · 512 · 2048. 낮음·중간·높음은 모양만 줄이고 텍스처를 새로 구움 (납작한 판이라 이음매를 지키며 줄이면 가장자리가 울퉁불퉁했다). 도구 `Assets/Editor/GameSceneBuilder.TripoShelterDoors.cs` 메뉴 'Tripo 품질별 판·재질 만들기 (방공호 문짝)'
- 재질: `M_TR_shelter_sliding_door_01_q0..q3` (URP Lit)
- Blender 점검 (2026-12-04, 창 없이 Blender 5.3): 구멍·비쳐 보임·떠 있는 조각 0 (조각 1개). 뒷면에도 띠·창이 있다 (Tripo가 앞면을 따라 만듦, 뒤쪽 부조 2.6 cm → 맞춤 뒤 1.4 cm). 사진 `Docs/맵모델링_미리보기/24_방공호_문짝/블렌더_점검/`
- 넣은 곳: 방공호. 발전기실 미닫이 문짝 (GenDoor/Leaf의 자식, 맞춤 상자 1.54 × 2.30 × 0.09 m, 앞 = 발전기실 쪽). 손잡이·받침·행거·롤러·레일은 코드 부품 그대로 (`TsShelterDoors`). 충돌체·이름·자리·스크립트 참조는 그대로, 정적 플래그 없음 (움직이는 문)
- 권리: 사용자가 Tripo 유료 구독(Max 플랜)을 결제한 뒤 웹 스튜디오(studio.tripo3d.ai)에서 그 구독 크레딧으로 만들었다. Tripo 약관 5.2.2 — 유료 구독 중에 만든 결과물(Paid Content)은 사용자 것. 제조사 표시·글자는 없다
