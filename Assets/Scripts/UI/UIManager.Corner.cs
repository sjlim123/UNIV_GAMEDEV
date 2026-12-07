using UnityEngine;
using UnityEngine.UI;

// 모서리 꺾쇠 (UI 개편 3, 2026-12-03): 들고 있는 칸을 테두리 대신 왼쪽 위 ┌ 와 오른쪽 아래 ┘ 두 모서리의 흰 선으로만 짚는다
// (사용자 예시 2: 아이템 그림 칸의 두 모서리에만 흰 꺾쇠). HUD 핫바와 소지품 창의 핫바 줄·아이템 칸·제작대 카드가 쓴다.
// 2026-12-06 사용자: 꺾이는 곳을 둥글게, 흰 선은 서바이벌 게임처럼 조금 해지고 더럽게 → 사각형 4개 대신 UIStyle.WornBracket 그림 2장
public partial class UIManager
{
    // 꺾쇠 색: 아이콘(HudIcons.Tint)보다 조금 밝은 흰색 (가는 선이라 밝아야 보인다)
    static readonly Color BracketColor = new Color(0.94f, 0.92f, 0.88f);

    // 부모 바깥으로 outset만큼 띄운 두 꺾쇠. 팔 길이 arm, 굵기 thick (그림은 크기·굵기마다 따로 만들어 굵기가 늘 같다).
    // 꺼진 채로 돌려준다 (SetActive로 켠다). 칸 번호(왼쪽 위)·개수(오른쪽 아래) 글자와 겹치지 않게 칸 바깥에 그린다
    static GameObject CornerBrackets(RectTransform parent, float outset, float arm, float thick, Color c)
    {
        var root = NewRect("Brackets", parent);
        Stretch(root, -outset, -outset);
        CornerPiece(root, true, arm, thick, c);    // 왼쪽 위 ┌
        CornerPiece(root, false, arm, thick, c);   // 오른쪽 아래 ┘ (같은 모양을 180도 돌리고, 닳은 자리는 다르게)
        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    static void CornerPiece(RectTransform parent, bool topLeft, float arm, float thick, Color c)
    {
        var rt = NewRect(topLeft ? "TopLeft" : "BottomRight", parent);
        var corner = topLeft ? new Vector2(0, 1) : new Vector2(1, 0);
        rt.anchorMin = rt.anchorMax = corner;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(arm, arm);
        rt.anchoredPosition = topLeft ? new Vector2(arm / 2f, -arm / 2f) : new Vector2(-arm / 2f, arm / 2f);
        if (!topLeft) rt.localEulerAngles = new Vector3(0, 0, 180f);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UIStyle.WornBracket(arm, thick, topLeft ? 0 : 1);
        img.color = c;
        img.raycastTarget = false;
    }
}
