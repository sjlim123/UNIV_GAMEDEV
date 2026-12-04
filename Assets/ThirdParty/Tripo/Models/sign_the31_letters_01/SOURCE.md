# sign_the31_letters_01

- 무엇: 'THE 31' 청동 입체 글자 (고정 핀 포함)
- 만든 곳: 2026-12-04, 맵 개편 세션(31). 사용자 "간판을 글자 및 led 효과 및 배경판으로 분리해서 퀄리티 업", "트리포 와 힉스필드 이용해서", "삼일 아파트는 THE 31 이런식으로 프리미엄 아파트 느낌", "모델 경비실을 새로 디자인 한 경비실 처럼".
- 만든 방법: Higgsfield GPT Image 2.6 (high, 2k) 참고 그림 hf_20261204_123600_2e96d4d1 → Tripo 웹 스튜디오 이미지→3D, H3.5 프리뷰 · 울트라 메시 · 텍스처 4K · PBR · 조명 제거 · 6만 면, 70 크레딧. 작업 52522e34-8db6-4a83-8341-74742506fc24 (스튜디오 쪽 cacd20ab-f543-4940-9546-2f7d8de057ef). 원본 삼각형 55914.
- 받은 것: 뷰어의 tripo_pbr_model_*_meshopt.glb (Color/ORM/NormalGL 4096). 원본은 J:/UNIV_GAMEDEV/Blender_Model/signs_pilot_1204/raw/. Q3는 glb_to_item.py (블렌더 5.3)로 FBX(메시·UV) + 색 2048 JPEG.
- Blender 점검: 6방향 그림 Docs/맵_리팩토링/간판_비율/05_Tripo_시험모델 (구멍·떨어진 조각·비침 없음).
- 품질 4단계·재질·놓기: GameSceneBuilder.TripoThe31.cs (메뉴 'Tripo 품질별 판·재질 만들기 (THE 31 정문·경비실·약국 글자)').
- 권리: Tripo 유료 구독(웹 스튜디오) 중 만든 것, 다른 Tripo 소품과 같다. 실제 회사 이름·로고는 쓰지 않았다 (팀 31·삼일).
