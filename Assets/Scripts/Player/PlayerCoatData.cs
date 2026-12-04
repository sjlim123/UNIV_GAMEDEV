using UnityEngine;

// 방한 외투를 입은 몸 (2026-12-04, 사용자 "외투를 입었을 때 몸에도 보이게", "옷은 살짝 국방색 섞어" → 국방색 35%).
// 편집기 메뉴 '플레이어 모델: 방한 외투 판 만들기'(GameSceneBuilder.PlayerCoat)가 만든다: 같은 번호끼리 짝 (평상 재질 → 외투 재질).
// 1인칭 팔 hi·lo와 몸 q0~q3 (1인칭 몸·그림자 몸·연출 배우가 같은 재질을 쓴다). PlayerCoatLook이 바꿔 끼운다
public class PlayerCoatData : ScriptableObject
{
    public Material[] plain = new Material[0];
    public Material[] coat = new Material[0];
}
