# sign_shop_06_letters_01

- 무엇: '삼일공인중개사' 간판 입체 채널 글자 (로고 포함). KShops 6번 상호
- 만든 곳: 2026-12-05, 맵 개편 세션(31). 사용자 "이런식으로 모든 가게들의 간판을 업그레이드 하세요" (THE 31·삼일약국 시험 통과 뒤)
- 만든 방법: Higgsfield GPT Image 2.6 (high, 2k, 삼일약국 그림을 모양 참고) → 불 꺼진 회색 바탕 그림 → Tripo 웹 스튜디오 이미지→3D, H3.5 프리뷰 · 울트라 메시 · 텍스처 4K · PBR · 조명 제거, 70 크레딧. 스튜디오 쪽 bd76a4a8. 참고 그림 Docs/맵_리팩토링/간판_비율/08_상호별_참고그림/shop_06.png
- 받은 것: 면 수 설정이 들어가지 않아 약 490만 면으로 받음 → 블렌더 Decimate(collapse, UV 그대로)로 6만 면. 원본 GLB J:/UNIV_GAMEDEV/Blender_Model/signs_shops_1205/raw/sign_shop_06_letters.glb
- Blender 점검: 앞·뒤 그림 Docs/맵_리팩토링/간판_비율/09_상호별_Tripo (한글 획 깨끗함)
- 품질 4단계·재질·놓기: GameSceneBuilder.TripoThe31.cs (T31ShopLetters, 메뉴 'Tripo 품질별 판·재질 만들기 (THE 31 정문·경비실·약국 글자)')
- 권리: Tripo 유료 구독(웹 스튜디오) 중 만든 것. 상호·로고는 팀 31·삼일로 새로 지은 것 (실제 회사 이름·로고 없음)
