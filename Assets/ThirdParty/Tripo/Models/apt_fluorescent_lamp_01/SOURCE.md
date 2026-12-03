# apt_fluorescent_lamp_01 — 천장 직부 형광등 (2등용)

- 만든 곳: Tripo AI 웹 스튜디오 (Holymolly Ltd), 2026-12-04, 맵 모델링 Tripo 세션 (사용자 "보스전 쪽도 트리포 이용해서 맵 퀄리티 향상", "5종 제작 승인", 생성 직전 "5종 생성 (350)")
- 만든 방법: 글 → 그림 (Nano Banana Pro, 1:1, 기본안·변형안 4장씩 8장 가운데 ①(c_0), 구독 무료 그림 횟수에서 0크레딧, 글자·로고 없음) → 고정밀 모델 H3.5 프리뷰 (텍스처 4K, 폴리곤 6만, 울트라 메시, 조명 제거, PBR, 8K 체험 끔) 70크레딧
  - 작업 번호: 3ad19a99-c07b-4be7-a75b-19d78943d505
  - 원본 삼각형 58,112개
- 받은 것: FBX(Blender 설정, 4K) zip 9.1 MB에서 FBX와 색 텍스처(basecolor)만. 색 텍스처는 4096 → 2048로 줄여 `Q3_매우높음/apt_fluorescent_lamp_01_q3_diff.jpg`. 원본은 `J:\UNIV_GAMEDEV\Blender_Model\apt_fluorescent_lamp_01\`
- 품질 4단계: 낮음 300 · 중간 800 · 높음 3,000 · 매우 높음 58,112 (모두 24.5° 바로 세운 메시, 매우 높음도 고친 메시 .asset), 텍스처 256 · 512 · 512 · 2048. 사진 `Docs/맵모델링_미리보기/22_보스방_모델/품질4단계.png`. 도구 `Assets/Editor/GameSceneBuilder.TripoBossRoom.cs` 메뉴 'Tripo 품질별 판·재질 만들기 (102동 보스 방)'
- 재질: `M_TR_apt_fluorescent_lamp_01_q0..q3` (URP Lit). 관만 빛남: 빛 텍스처 `{판 폴더}/apt_fluorescent_lamp_01_q{n}_emis.png` (색 텍스처의 거의 흰 곳 4~6 %), 세기 1.2, RealtimeEmissive
- Blender 점검 (2026-12-04, 창 없이 Blender 5.3): 구멍·비쳐 보임·떠 있는 조각 0. 사진 각도대로 약 25° 기울어 나와 판을 만들 때 바로 세움 (TtDeform). 사진 `Docs/맵모델링_미리보기/22_보스방_모델/블렌더_점검/`
- 넣은 곳: 삼일아파트 102동 옥탑 기계실(보스 방). 천장 형광등 3곳 (Lamp 상자 자리, 천장에 붙임, 그림자 없음). 관 부분만 스스로 빛남: 색 텍스처에서 거의 흰 곳만 골라 빛 텍스처(_emis)를 따로 굽는다. 가운데 점광원 LampLight는 그대로 (`TaBossRoomModels`)
- 권리: 사용자가 Tripo 유료 구독(Max 플랜)을 결제한 뒤 웹 스튜디오(studio.tripo3d.ai)에서 그 구독 크레딧으로 만들었다. Tripo 약관 5.2.2 — 유료 구독 중에 만든 결과물(Paid Content)은 사용자 것. 제조사 표시·글자는 없다
