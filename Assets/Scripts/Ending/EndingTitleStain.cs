using UnityEngine;
using UnityEngine.UI;

// 탈출 실패 끝 화면: '탈출 실패' 제목 뒤에 장미색 먹 번짐을 깐다 (2026-12-04, 사용자 "글씨 뒤로 붉게 번지는 효과요 예를 들면 지금 메인 화면 같은 효과?").
// 메인 메뉴의 'BUNKER LAB' 제목(UIManager.TitleBlock)과 같은 방식: 글 너비에 맞춘 장미색 번짐(UIStyle.InkWash) + 그 뒤 옅고 큰 번짐 + 글자의 붉게 번진 그림자.
// 사용자가 시안 '가'(Docs/엔딩_제작/탈출실패_제목뒤번짐_시안.jpg)를 골랐다. UIManager.ShowEndScreen이 제목을 만든 직후 부른다 (탈출 실패 엔딩일 때만)
public static class EndingTitleStain
{
    static readonly Color RoseInk = new Color(0.59f, 0.09f, 0.16f); // UIManager.RoseInk와 같은 색

    public static bool ForFailEnding
    {
        get
        {
            var gm = GameManager.Instance;
            return gm != null && gm.IsEnding && EndingRun.Active && EndingRun.Kind == EndingKind.Fail;
        }
    }

    // head: 끝 화면 세로 목록 안의 제목 글. 제목을 틀(TitleHolder)로 감싸 틀이 목록 자리를 차지하고, 틀 안에 번짐 두 겹을 먼저 깐 뒤 제목을 올린다
    public static void Apply(Text head)
    {
        if (head == null) return;
        var list = head.transform.parent;
        var holder = new GameObject("TitleHolder", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(list, false);
        holder.SetSiblingIndex(head.transform.GetSiblingIndex());
        var oldLe = head.GetComponent<LayoutElement>();
        var le = holder.gameObject.AddComponent<LayoutElement>();
        le.minHeight = oldLe != null ? oldLe.minHeight : 116f;
        if (oldLe != null) oldLe.ignoreLayout = true;

        float w = head.preferredWidth, h = head.fontSize;
        Wash(holder, "TitleRoseWide", new Vector2(w * 1.9f, h * 2.4f), 0.10f);
        Wash(holder, "TitleRose", new Vector2(w * 1.35f + 60f, h * 1.5f), 0.38f);

        head.transform.SetParent(holder, false);
        var r = head.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        var rose = head.gameObject.AddComponent<Shadow>(); // 붉게 번진 그림자 (메인 메뉴 제목과 같은 자리)
        rose.effectColor = new Color(0.47f, 0.05f, 0.12f, 0.75f);
        rose.effectDistance = new Vector2(3, -4);
    }

    static void Wash(RectTransform holder, string name, Vector2 size, float alpha)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(holder, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UIStyle.InkWash;
        img.color = new Color(RoseInk.r, RoseInk.g, RoseInk.b, alpha);
        img.raycastTarget = false;
    }
}
