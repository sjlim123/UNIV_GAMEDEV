# item_canned_food — 통조림 (흰 깡통, 따개 뚜껑)

- 만든 곳: Tripo AI 웹 스튜디오 (Holymolly Ltd), 맵 모델링 세션의 아이템 재모델링 1차 (사용자 "이제 모든 아이템을 재 모델링", "총 4차에 걸쳐서 1차 10종부터"). 2026-11-29 다시 생성
- 만든 방법: 글 → 그림 (Nano Banana Pro, 1:1, 구독 무료 그림 횟수에서 0크레딧, 그림 작업 9f7857e8 image_0 (후보 1번, 조사 전 초안). 예전 게임 통조림처럼 흰 몸통·빨간 줄의 따개 깡통, 글자 없음) → 고정밀 모델 H3.5 프리뷰 (텍스처 4K, 폴리곤 6만, 8K 체험 꺼짐) 60크레딧
  - 작업 번호: 54691455-1a27-4487-a040-e9755b0ae799
  - 원본 삼각형 57,954개
- 받은 것: FBX(Blender 설정, 4K) zip에서 FBX와 색 텍스처만. 색 텍스처는 2048로 줄여 `Q3_매우높음/item_canned_food_q3_diff.jpg`. 원본 zip은 `J:\UNIV_GAMEDEV\Blender_Model\item_canned_food\` (저장소 밖)
- 품질 4단계 (삼각형): 300 · 1,000 · 3,000 · 12,000. 손·아이콘은 늘 매우 높음 판
- Blender 점검 (창 없이 따로 띄운 Blender 5.3, 8각도): 구멍 0, 비쳐 보임 0화소, 떠 있는 조각 0. 결과 Docs/맵모델링_미리보기/21_아이템_재모델링/블렌더_점검
- 게임 넣기: `spec.json` (방향·크기·자리·라벨·쥐는 자리) → `Assets/Editor/GameSceneBuilder.TripoItems.cs` 메뉴 'Tripo 아이템: 만들기'(스테이징 프리팹 `item_canned_food.prefab`) → 통과 뒤 ItPublish가 `Published/` 사본과 `Assets/Resources/Items/canned_food.prefab`을 쓴다. 게임은 `ItemVisuals.Build`(`Assets/Scripts/World/ItemVisuals.Tripo.cs`)가 그 프리팹을 바닥·손·아이콘에 쓴다 (없으면 예전 코드 모델). 높이 0.12 m, 예전 라벨 글씨(참치·통조림 · 고단백 150g·BUNKER FOODS·바코드) 그대로를 표면 0.5 mm 위에 스티커처럼 (사용자 "통조림 글씨도 그대로", "휴지심 끼운 듯" → 붙임)
- 2026-11-29 사용자 통과 (게임 속 전후 사진: "통과, 게임에 넣기"). 사진 Docs/맵모델링_미리보기/21_아이템_재모델링
- 권리: 사용자가 Tripo 유료 구독(Max 플랜)을 결제한 뒤 웹 스튜디오(studio.tripo3d.ai)에서 그 구독 크레딧으로 만들었다. Tripo 약관(www.tripo3d.ai/terms, 2026-11-13판) 5.2.2 — 유료 구독 중에 만든 결과물(Paid Content)은 사용자 것이고 구독이 끝나도 그대로다. 출처 표기 의무 없음.

## 2026-12-04 겉면 다시 입히기 (아이콘 낡음 통일 시험)
- 사용자 요청 "전체 아이콘 풍화 통일해서 트리포로 제작해주세요" → 아이템 아이콘 49종, 모델 겉면 다시 입히기, 기준 '약간 낡음' (사용자 "딱 지금정도이거나 오히려 덜 낡은정도 이 사이가 좋겠네요")
- 참고 그림: 원래 그림 9f7857e8 image_0을 Tripo 이미지 편집 (Nano Banana Pro, 구독 무료 그림 횟수, 0크레딧)으로 같은 설명문에 맞춰 고침 → 9d6bd53b. 설명문은 Docs/맵모델링_미리보기/23_아이콘_풍화_통일/설명.md
- Tripo 웹 스튜디오 '텍스처' (그림 1장, 조명 제거 켬, 4K) 20크레딧, 텍스처 작업 87747136-b4ec-445f-8896-36f42e12b1d8. 모양과 UV는 그대로 (Blender에서 예전 FBX와 UV 일치율 1.0), 색 텍스처만 새로: 4096 → 2048로 줄여 `Q3_매우높음/item_canned_food_q3_diff.jpg`를 바꾸고 품질별 판을 다시 구움
- 받은 것: 스튜디오가 내보내기 때 읽는 텍스처 결과 GLB (`tripo_texture_*_meshopt.glb`, 4K 색·노멀). 원본은 `J:\UNIV_GAMEDEV\Blender_Model\item_canned_food\retexture_20261204\` (저장소 밖)
- 권리: 위와 같다 (유료 구독 중 스튜디오 크레딧으로 만든 Paid Content)
