# menu_tunnel_floor_01 — 메인 메뉴 방공호 입구 터널 바닥 판

- 만든 곳: Tripo AI 웹 스튜디오 (Holymolly Ltd), 2026-12-04, 맵 모델링 Tripo 세션 (메인 메뉴 품질 작업, 사용자 "바닥도 콘크리트 재질 새로 만드세요 트리포 이용해도 좋습니다. 품질을 최대로", 생성 직전 "⑤로 생성 (70)", 받기 전 "내려받기")
- 만든 방법: 글 → 그림 (Nano Banana Pro, 1:1, 기본안·변형안 4장씩 8장 가운데 ⑤(d_0), 구독 무료 그림 횟수에서 0크레딧, 글자·로고 없음) → 고정밀 모델 H3.5 프리뷰 (텍스처 4K, 폴리곤 6만, 울트라 메시, 조명 제거, PBR, 8K 체험 끔) 70크레딧
  - 작업 번호: fea0b6da-9eb4-4155-bb42-4c2c04818c39
  - 원본 삼각형 57,230개
- 받은 것: FBX(Blender 설정, 4K) zip 9.3 MB에서 FBX와 색 텍스처(basecolor)만. 넓은 판이라 색 텍스처는 4096 그대로 `Q3_매우높음/menu_tunnel_floor_01_q3_diff.jpg` (HighRes 묶음: '매우 높음'에서만 4096, 그 아래는 반). 원본은 `J:\UNIV_GAMEDEV\Blender_Model\menu_tunnel_floor_01\`
- 품질 4단계: 낮음 1,500 · 중간 3,996 · 높음 11,996 · 매우 높음 57,230 삼각형, 색 텍스처 512 · 1024 · 2048 · 4096. 낮음·중간·높음은 모양만 줄이고 텍스처를 새로 구움. 모든 단계 윗면보다 솟은 점 1,637개(최대 4 cm)를 윗면으로 눌렀다 (TmFlattenTop). 도구 `Assets/Editor/GameSceneBuilder.TripoMenuFloor.cs` 메뉴 'Tripo 품질별 판·재질 만들기 (메뉴 터널 바닥)'
- 재질: `M_TR_menu_tunnel_floor_01_q0..q3` (URP Lit)
- Blender 점검 (2026-12-04, 창 없이 Blender 5.3): 구멍·비쳐 보임·떠 있는 조각 0 (조각 2개, 작은 것은 본체에 붙음), 뒤집힌 면 4. 윗면: 줄눈 격자(가로 3 × 세로 4칸), 금, 보수 자국 2곳, 녹·기름 얼룩. 윗면보다 솟은 점은 판을 만들 때 윗면으로 누른다 (TmFlattenTop). 사진 `Docs/맵모델링_미리보기/25_메뉴_터널바닥/블렌더_점검/`
- 넣은 곳: 메인 메뉴 ShelterEntrance 터널 바닥 (터널 로컬 x ±2.21, z -4.8 ~ 0.55, y 0.01 ~ 0.04: 윗면이 예전 바닥면 0.04). TunnelFloor 물체의 렌더러만 끄고 충돌체는 그대로 (`TmMenuTunnelFloor`, 부르는 쪽은 MenuQualityTunnel.cs)
- 권리: 사용자가 Tripo 유료 구독(Max 플랜)을 결제한 뒤 웹 스튜디오(studio.tripo3d.ai)에서 그 구독 크레딧으로 만들었다. Tripo 약관 5.2.2 — 유료 구독 중에 만든 결과물(Paid Content)은 사용자 것. 글자·로고는 없다
