# sign_the31_booth_01

- 무엇: THE 31 새 디자인 경비실 (돌 마감·통유리·청동 지붕·LED 홈·화단)
- 만든 곳: 2026-12-04, 맵 개편 세션(31). 사용자 "간판을 글자 및 led 효과 및 배경판으로 분리해서 퀄리티 업", "트리포 와 힉스필드 이용해서", "삼일 아파트는 THE 31 이런식으로 프리미엄 아파트 느낌", "모델 경비실을 새로 디자인 한 경비실 처럼".
- 만든 방법: Higgsfield GPT Image 2.6 (high, 2k) 참고 그림 hf_20261204_125645_ec94d9b0 → Tripo 웹 스튜디오 이미지→3D, H3.5 프리뷰 · 울트라 메시 · 텍스처 4K · PBR · 조명 제거 · 6만 면, 70 크레딧. 작업 9bcaec36-fb30-4d38-ac61-c56b284d1ad7 (스튜디오 쪽 ca3d0f6a-b47d-4c15-b963-56f6c6f49dd1). 원본 삼각형 54656.
- 받은 것: 뷰어의 tripo_pbr_model_*_meshopt.glb (Color/ORM/NormalGL 4096). 원본은 J:/UNIV_GAMEDEV/Blender_Model/signs_pilot_1204/raw/. Q3는 glb_to_item.py (블렌더 5.3)로 FBX(메시·UV) + 색 2048 JPEG.
- Blender 점검: 6방향 그림 Docs/맵_리팩토링/간판_비율/05_Tripo_시험모델 (구멍·떨어진 조각·비침 없음).
- 품질 4단계·재질·놓기: GameSceneBuilder.TripoThe31.cs (메뉴 'Tripo 품질별 판·재질 만들기 (THE 31 정문·경비실·약국 글자)').
- 권리: Tripo 유료 구독(웹 스튜디오) 중 만든 것, 다른 Tripo 소품과 같다. 실제 회사 이름·로고는 쓰지 않았다 (팀 31·삼일).
