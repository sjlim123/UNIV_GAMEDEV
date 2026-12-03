using UnityEngine;
using UnityEngine.UI;

// 모서리 꺾쇠 (UI 개편 3, 2026-12-03): 들고 있는 칸을 테두리 대신 왼쪽 위 ┌ 와 오른쪽 아래 ┘ 두 모서리의 흰 선으로만 짚는다
// (사용자 예시 2: 아이템 그림 칸의 두 모서리에만 흰 꺾쇠). HUD 핫바와 소지품 창의 핫바 줄이 쓴다
public partial class UIManager
{
    // 꺾쇠 색: 아이콘(HudIcons.Tint)보다 조금 밝은 흰색 (가는 선이라 밝아야 보인다)
    static readonly Color BracketColor = new Color(0.94f, 0.92f, 0.88f);

    // 부모 바깥으로 outset만큼 띄운 두 꺾쇠. 팔 길이 arm, 굵기 thick. 그림 없는 사각형 4개라 어떤 크기에서도 선 굵기가 같다.
    // 꺼진 채로 돌려준다 (SetActive로 켠다). 칸 번호(왼쪽 위)·개수(오른쪽 아래) 글자와 겹치지 않게 칸 바깥에 그린다
    static GameObject CornerBrackets(RectTransform parent, float outset, float arm, float thick, Color c)
    {
        var root = NewRect("Brackets", parent);
        Stretch(root, -outset, -outset);
        Bracket(root, new Vector2(0, 1), new Vector2(arm, thick), c);   // 왼쪽 위: 가로
        Bracket(root, new Vector2(0, 1), new Vector2(thick, arm), c);   // 왼쪽 위: 세로
        Bracket(root, new Vector2(1, 0), new Vector2(arm, thick), c);   // 오른쪽 아래: 가로
        Bracket(root, new Vector2(1, 0), new Vector2(thick, arm), c);   // 오른쪽 아래: 세로
        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    static void Bracket(RectTransform parent, Vector2 corner, Vector2 size, Color c)
    {
        var rt = NewRect("Arm", parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = corner;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
    }
}
