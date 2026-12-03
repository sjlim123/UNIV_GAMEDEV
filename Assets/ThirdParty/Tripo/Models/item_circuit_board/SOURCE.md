# item_circuit_board — 전자기판 (초록 기판, 검은 칩 둘, 파란 콘덴서, 금색 줄 셋)

- 만든 곳: Tripo AI 웹 스튜디오 (Holymolly Ltd), 맵 모델링 세션의 아이템 재모델링 4차 (사용자 "총 4차에 걸쳐서", 4차 그림 후보에서 고른 그림 1번). 2026-12-03 생성
- 만든 방법: 글 → 그림 (Nano Banana Pro, 1:1, 구독 무료 그림 횟수에서 0크레딧, 그림 작업 abb90d34 image_0. 지금 게임 모델의 색·모양을 잇는 설명문, 글자 없음) → 고정밀 모델 H3.5 프리뷰 (텍스처 4K, 폴리곤 6만, 울트라 메시 품질 켬, 8K 체험 꺼짐) 70크레딧 (12-03 값: 1~3차와 같은 설정이 60 → 70)
  - 작업 번호: 6f0cee89-6ea3-4c82-bff0-b5fe0aabc827
  - 원본 삼각형 57,170개
- 받은 것: FBX(Blender 설정, 4K) zip에서 FBX와 색 텍스처만. 색 텍스처는 2048로 줄여 `Q3_매우높음/item_circuit_board_q3_diff.jpg`. 원본 zip은 `J:/UNIV_GAMEDEV/Blender_Model/item_circuit_board/` (저장소 밖)
- 품질 4단계 (삼각형 목표): 3,300 · 4,500 · 7,000 · 12,000. 손·아이콘은 늘 매우 높음 판
- Blender 점검 (창 없이 따로 띄운 Blender 5.3, 8각도): 구멍 0, 비쳐 보임 0화소, 떠 있는 조각 0. 결과 Docs/맵모델링_미리보기/21_아이템_재모델링/블렌더_점검 (낱장6, 점검6_*)
- 게임 넣기: `spec.json` → `Assets/Editor/GameSceneBuilder.TripoItems.cs` (만들기 → 점검·사진 → ItPublish가 `Published/`와 `Assets/Resources/Items/<id>.prefab`). 0.240 × 0.068 × 0.170 m, 금색 줄이 -Z. 원본의 떨어진 작은 조각(면 130개)은 새 spec.dropShells로 모든 판에서 뺐다
- 2026-12-03 사용자 통과 ("통과, 게임에 넣기"). 사진 Docs/맵모델링_미리보기/21_아이템_재모델링 (모델_4차_점검_*, 전후_4차_*, 품질4단계_4차, 플레이/플레이4_*)
- 권리: 사용자가 Tripo 유료 구독(Max 플랜)을 결제한 뒤 웹 스튜디오(studio.tripo3d.ai)에서 그 구독 크레딧으로 만들었다. Tripo 약관(www.tripo3d.ai/terms, 2026-11-13판) 5.2.2 — 유료 구독 중에 만든 결과물(Paid Content)은 사용자 것이고 구독이 끝나도 그대로다. 출처 표기 의무 없음.
