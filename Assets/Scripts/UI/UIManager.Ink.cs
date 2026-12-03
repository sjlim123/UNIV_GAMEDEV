using UnityEngine;
using UnityEngine.UI;

// 테두리 없는 먹·붓 자국 꾸밈 (UI 개편 3, 2026-12-03).
// 사용자: 메인 메뉴·창의 윤곽선·테두리가 딱딱하고 장난감 같다 → 예시 3처럼 붓 자국 위 목록 (시안 A '밝은 붓 자국'을 고름),
// 그리고 장미색 같은 붉은 계열을 포인트·그림자·번짐으로 써서 스릴·서바이벌 느낌을 살린다.
// 시안: Docs/UI개편_미리보기/3_핫바_메뉴/시안페이지 (https://claude.ai/artifact/Njyhzm9G4bPgU6TnAzuAjY)
public partial class UIManager
{
    static readonly Color RoseInk = new Color(0.59f, 0.09f, 0.16f);            // 장미색 번짐·얼룩 (알파는 쓰는 곳에서)
    static readonly Color RosePoint = new Color(0.80f, 0.30f, 0.36f);          // 작은 장미색 포인트 (창 제목 별·밑줄·머리글)
    static readonly Color RoseTagOnLight = new Color(0.50f, 0.08f, 0.14f, 0.95f); // 밝은 붓 위 영문 꼬리표
    static readonly Color BrushLight = new Color(0.87f, 0.84f, 0.78f, 0.94f);  // 고른 줄·강조 버튼의 밝은 붓 자국
    static readonly Color BrushDark = new Color(0.15f, 0.145f, 0.14f, 0.88f);   // 평소 버튼의 어두운 붓 자국
    static readonly Color LabelOnLight = new Color(0.09f, 0.075f, 0.065f);     // 밝은 붓 위 글자
    static readonly Color NoteOnLight = new Color(0.25f, 0.2f, 0.16f, 0.9f);   // 밝은 붓 위 설명 줄
    static readonly Color WindowInk = new Color(0.03f, 0.029f, 0.032f, 0.96f); // 창 바탕 먹
    static readonly Color RowInk = new Color(0.09f, 0.087f, 0.09f, 0.55f);     // 창 안 줄 바탕
    static readonly Color RowInkHover = new Color(0.15f, 0.14f, 0.135f, 0.78f);

    static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, a);

    // 붓 자국 한 겹: 부모 크기에서 outset(왼, 아래, 오른, 위)만큼 넓히고 shift만큼 민다. 누름은 받지 않는다.
    // solid면 가운데가 빈틈 없이 찬 버튼 몸통용 붓 자국 (밑의 장미색은 가장자리로만 비친다, 사용자 12-04)
    static Image BrushLayer(RectTransform parent, string name, Vector4 outset, Color color, Vector2 shift = default(Vector2), bool solid = false)
    {
        var rt = NewRect(name, parent);
        Stretch(rt);
        rt.offsetMin = new Vector2(-outset.x, -outset.y) + shift;
        rt.offsetMax = new Vector2(outset.z, outset.w) + shift;
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = solid ? UIStyle.BrushSolid : UIStyle.Brush;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // 먹 번짐 얼룩 (UIStyle.InkWash): 장미색 얼룩, 메뉴 뒤 먹 그늘. anchor = pivot
    static Image Stain(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var rt = NewRect(name, parent);
        Place(rt, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UIStyle.InkWash;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // UIPress가 누를 때 번지게 하는 빛(PressFlash, 네모)을 붓 자국 모양으로 바꾼다
    static void BrushPressFlash(Component button)
    {
        var f = button.transform.Find("PressFlash");
        if (f == null) return;
        var img = f.GetComponent<Image>();
        img.sprite = UIStyle.BrushSolid;
        img.type = Image.Type.Sliced;
    }

    // 누름을 받는 투명 바탕 (그림 없는 Image는 알파 0이어도 누름을 받는다)
    static Image ClickArea(RectTransform rt)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(0, 0, 0, 0);
        return img;
    }
}

// 마우스를 올린 동안만 글씨를 굵게 (메뉴 줄·큰 주요 버튼: 밝은 붓 자국 위의 어두운 명조가 흐려 보이지 않게, 2026-12-04).
// 누름을 받는 버튼 루트에 붙인다. 누를 수 없으면 반응하지 않는다
public class UIHoverBold : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    UnityEngine.UI.Text label;
    Selectable gate;

    public void Set(UnityEngine.UI.Text text, Selectable button)
    {
        label = text;
        gate = button;
    }

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
    {
        if (label != null && (gate == null || gate.IsInteractable())) label.fontStyle = FontStyle.Bold;
    }

    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
    {
        if (label != null) label.fontStyle = FontStyle.Normal;
    }

    void OnDisable()
    {
        if (label != null) label.fontStyle = FontStyle.Normal;
    }
}
