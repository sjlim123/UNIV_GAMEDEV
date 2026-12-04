# item_old_backpack — 낡은 가방 (바랜 황갈색 캔버스, 앞주머니, 검은 손잡이)

- 만든 곳: Tripo AI 웹 스튜디오 (Holymolly Ltd), 맵 모델링 세션의 아이템 재모델링 3차 (사용자 "총 4차에 걸쳐서", 3차 그림 후보에서 고른 그림 5번). 2026-12-01 생성
- 만든 방법: 글 → 그림 (Nano Banana Pro, 1:1, 구독 무료 그림 횟수에서 0크레딧, 그림 작업 d60a4886 image_0. 지금 게임 모델의 색·모양을 잇는 설명문, 글자 없음) → 고정밀 모델 H3.5 프리뷰 (텍스처 4K, 폴리곤 6만, 8K 체험 꺼짐) 60크레딧
  - 작업 번호: 59ec1d50-53ee-4b94-b2eb-fd7384c3a58d
  - 원본 삼각형 56,730개
- 받은 것: FBX(Blender 설정, 4K) zip에서 FBX와 색 텍스처만. 색 텍스처는 2048로 줄여 `Q3_매우높음/item_old_backpack_q3_diff.jpg`. 원본 zip은 `J:/UNIV_GAMEDEV/Blender_Model/item_old_backpack/` (저장소 밖)
- 품질 4단계 (삼각형 목표): 1,500 · 4,000 · 10,000 · 24,000. 손·아이콘은 늘 매우 높음 판
- Blender 점검 (창 없이 따로 띄운 Blender 5.3, 8각도): 구멍 0, 비쳐 보임 0화소, 떠 있는 조각 0. 결과 Docs/맵모델링_미리보기/21_아이템_재모델링/블렌더_점검 (낱장5, 점검5_*)
- 게임 넣기: `spec.json` → `Assets/Editor/GameSceneBuilder.TripoItems.cs` (만들기 → 점검·사진 → ItPublish가 `Published/`와 `Assets/Resources/Items/<id>.prefab`). 세워 두고 앞주머니 -Z, 높이 0.41 m (세 가방 중 가장 작다). 손에서는 위 손잡이를 주먹에 걸어 매단다 (GripPoint 새 메시에서 잼). 아이콘은 PNG bag 그대로
- 2026-12-01 사용자 통과 ("통과, 게임에 넣기"). 사진 Docs/맵모델링_미리보기/21_아이템_재모델링 (모델_3차_점검_*, 전후_3차_*, 품질4단계_3차, 플레이/플레이3_*)
- 권리: 사용자가 Tripo 유료 구독(Max 플랜)을 결제한 뒤 웹 스튜디오(studio.tripo3d.ai)에서 그 구독 크레딧으로 만들었다. Tripo 약관(www.tripo3d.ai/terms, 2026-11-13판) 5.2.2 — 유료 구독 중에 만든 결과물(Paid Content)은 사용자 것이고 구독이 끝나도 그대로다. 출처 표기 의무 없음.

## 2026-12-04 겉면 다시 입히기 (아이콘 낡음 통일 시험)
- 사용자 요청 "전체 아이콘 풍화 통일해서 트리포로 제작해주세요" → 아이템 아이콘 49종, 모델 겉면 다시 입히기, 기준 '약간 낡음' (사용자 "딱 지금정도이거나 오히려 덜 낡은정도 이 사이가 좋겠네요")
- 참고 그림: 원래 그림 d60a4886 image_0을 Tripo 이미지 편집 (Nano Banana Pro, 구독 무료 그림 횟수, 0크레딧)으로 같은 설명문에 맞춰 고침 → a16368c2. 설명문은 Docs/맵모델링_미리보기/23_아이콘_풍화_통일/설명.md
- Tripo 웹 스튜디오 '텍스처' (그림 1장, 조명 제거 켬, 4K) 20크레딧, 텍스처 작업 1138a973-6d9b-4173-82ff-5ef859eb9e7b. 모양과 UV는 그대로 (Blender에서 예전 FBX와 UV 일치율 1.0), 색 텍스처만 새로: 4096 → 2048로 줄여 `Q3_매우높음/item_old_backpack_q3_diff.jpg`를 바꾸고 품질별 판을 다시 구움
- 받은 것: 스튜디오가 내보내기 때 읽는 텍스처 결과 GLB (`tripo_texture_*_meshopt.glb`, 4K 색·노멀). 원본은 `J:\UNIV_GAMEDEV\Blender_Model\item_old_backpack\retexture_20261204\` (저장소 밖)
- 권리: 위와 같다 (유료 구독 중 스튜디오 크레딧으로 만든 Paid Content)
