using UnityEngine;
using UnityEngine.UI;

// 키 가이드 (사용자 12-04, 배틀그라운드 키 안내 그림 참고): 기능을 묶음(이동 · 행동·아이템 · 전투 · 소지품 창)으로 나눠
// '이름 + 키캡'을 세 칸씩 보여 준다. 키보드 키는 붓 자국 키캡, 마우스 버튼은 누르는 쪽만 밝힌 마우스 그림(HudIcons/mouse_*).
// 설정 → 컨트롤에서는 키캡을 누르고 새 키를 누르면 그 키가 바뀐다 (예전 긴 목록 대신). 메인 메뉴·일시정지의 '조작법' 창은 보기만 한다.
// 키 이름은 늘 KeyBindings에서 읽으므로 키를 바꾸면 여기와 화면 안내가 함께 바뀐다
public partial class UIManager
{
    static readonly Color GuideCellInk = new Color(1f, 1f, 1f, 0.035f);
    static readonly Color GuideCap = new Color(0.085f, 0.08f, 0.075f, 0.96f);
    static readonly Color GuideCapHover = new Color(0.3f, 0.28f, 0.26f, 1f);
    static readonly Color GuideHead = new Color(0.85f, 0.72f, 0.66f, 1f);
    const string GuideSubHex = "#8f8a83";

    // editable: 설정 → 컨트롤 (키캡을 눌러 바꾼다) / false: 조작법 창 (보기만)
    void KeyGuide(RectTransform c, bool editable)
    {
        var s = GuideSection(c, "이동", "MOVE");
        var r = GuideRow(s);
        GuideKeys(GuideCell(r, "이동"), editable, GameAction.MoveForward, GameAction.MoveLeft, GameAction.MoveBack, GameAction.MoveRight);
        GuideKeys(GuideCell(r, "달리기"), editable, GameAction.Run);
        GuideKeys(GuideCell(r, "앉기"), editable, GameAction.Crouch);
        r = GuideRow(s);
        GuideKeys(GuideCell(r, "점프"), editable, GameAction.Jump);
        GuideIcon(GuideCell(r, "시점 회전"), "mouse_move");
        GuideFixed(GuideCell(r, "일시정지 · 창 닫기"), "Esc");

        s = GuideSection(c, "행동 · 아이템", "ACTION");
        r = GuideRow(s);
        GuideKeys(GuideCell(r, "상호작용", "줍기·문·시설"), editable, GameAction.Interact);
        GuideKeys(GuideCell(r, "소지품"), editable, GameAction.Inventory);
        GuideKeys(GuideCell(r, "아이템 사용", "먹기·치료"), editable, GameAction.UseItem);
        r = GuideRow(s);
        GuideKeys(GuideCell(r, "아이템 버리기"), editable, GameAction.DropItem);
        GuideKeys(GuideCell(r, "손전등 켜기/끄기"), editable, GameAction.Flashlight);
        GuideKeys(GuideCell(r, "배터리 교체"), editable, GameAction.Reload);
        r = GuideRow(s);
        var hot = GuideCell(r, "핫바 칸 고르기", null, 3);
        GuideKeys(hot, editable, GameAction.Slot1, GameAction.Slot2, GameAction.Slot3, GameAction.Slot4, GameAction.Slot5, GameAction.Slot6, GameAction.Slot7, GameAction.Slot8);
        GuideWord(hot, "또는");
        GuideIcon(hot, "mouse_wheel");

        s = GuideSection(c, "전투", "COMBAT");
        r = GuideRow(s);
        GuideKeys(GuideCell(r, "공격", "휘두르기·쏘기"), editable, GameAction.Attack);
        GuideKeys(GuideCell(r, "두 손 내리찍기", "방망이"), editable, GameAction.UseItem);
        GuideKeys(GuideCell(r, "불붙이기", "라이터"), editable, GameAction.Attack);

        s = GuideSection(c, "소지품 창", "INVENTORY");
        r = GuideRow(s);
        var drag = GuideCell(r, "핫바로 옮기기", "아이템을 끌어다 놓기", 2);
        GuideIcon(drag, "mouse_left");
        GuideWord(drag, "끌기");
        var quick = GuideCell(r, "빠른 장착·해제");
        GuideFixed(quick, "Shift");
        GuideWord(quick, "+");
        GuideIcon(quick, "mouse_left");
    }

    // 묶음: 머리글('✦ 이동  MOVE') + 아래 줄들. 묶음 안 간격은 창 줄 간격보다 좁게
    RectTransform GuideSection(RectTransform parent, string title, string tag)
    {
        var sec = NewRect("Guide_" + tag, parent);
        var v = sec.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 6;
        v.padding = new RectOffset(0, 0, 0, 0);
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        var head = NewRect("Head", sec);
        var h = head.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 10;
        h.padding = new RectOffset(2, 0, 2, 0);
        h.childAlignment = TextAnchor.LowerLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        head.gameObject.AddComponent<LayoutElement>().minHeight = 26;
        var t = NewText(head, "<size=12><color=#B5333F>✦</color></size>  " + title, 19, TextAnchor.LowerLeft, GuideHead, FontTitle);
        t.fontStyle = FontStyle.Normal;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var en = NewText(head, tag, 12, TextAnchor.LowerLeft, Dim, FontMono);
        en.horizontalOverflow = HorizontalWrapMode.Overflow;
        return sec;
    }

    // 세 칸짜리 줄
    static RectTransform GuideRow(RectTransform section)
    {
        var row = NewRect("GuideRow", section);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 26;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 42;
        return row;
    }

    // 칸 하나: 옅은 먹 바탕 + 이름(작은 설명) + 오른쪽 키캡들. span은 차지하는 칸 수
    static RectTransform GuideCell(RectTransform row, string label, string sub = null, int span = 1)
    {
        var cell = NewRect("Cell", row);
        var bg = cell.gameObject.AddComponent<Image>();
        bg.sprite = UIStyle.Fill;
        bg.type = Image.Type.Sliced;
        bg.color = GuideCellInk;
        bg.raycastTarget = false;
        var h = cell.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 5;
        h.padding = new RectOffset(10, 6, 6, 6);
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        // 칸 너비는 내용과 상관없이 칸 수 비율로 나눈다 (LayoutElement가 칸의 레이아웃 그룹보다 우선)
        var le = cell.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = 1;
        le.flexibleWidth = span;

        string text = sub == null ? label : label + $"<size=13><color={GuideSubHex}>  {sub}</color></size>";
        var t = NewText(cell, text, 18, TextAnchor.MiddleLeft, Text);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var tle = t.gameObject.AddComponent<LayoutElement>();
        tle.flexibleWidth = 1;
        tle.minWidth = 0;
        tle.preferredHeight = 30;
        return cell;
    }

    // 동작의 지금 키 (마우스 왼쪽·오른쪽·휠 버튼이면 마우스 그림)
    void GuideKeys(RectTransform cell, bool editable, params GameAction[] actions)
    {
        foreach (var a in actions)
        {
            int code = KeyBindings.Get(a);
            bool waiting = editable && rebinding == a;
            string icon = waiting ? null : code == KeyBindings.MouseLeft ? "mouse_left" : code == KeyBindings.MouseRight ? "mouse_right" : code == KeyBindings.MouseMiddle ? "mouse_wheel" : null;
            var cap = icon != null ? GuideIcon(cell, icon) : GuideCapText(cell, waiting ? "키 입력…" : KeyBindings.Label(code), waiting);
            if (!editable) continue;
            var act = a;
            var g = cap.GetComponent<Graphic>();
            g.raycastTarget = true;
            var b = cap.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None; // 밝아지는 것은 UIHover가 맡는다 (색 배율로 키캡 색이 바뀌지 않게)
            b.targetGraphic = g;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { rebinding = act; RefreshPanel(); });
            if (!waiting)
            {
                var hover = cap.gameObject.AddComponent<UIHover>();
                hover.Gate = b;
                hover.Add(g, g.color, icon != null ? Color.white : GuideCapHover);
            }
            UIPress.Attach(b);
        }
    }

    // 늘 같은 키 (Esc·Shift 등, 바꿀 수 없다)
    static void GuideFixed(RectTransform cell, string key) => GuideCapText(cell, key, false);

    // 키캡: 칸 바탕보다 어두운 둥근 판 + 굵은 명조 글자 (처음엔 붓 자국이었으나 30px 높이에서는 붓 가장자리만 남아 칸과 구별되지 않았다). waiting이면 밝은 판 + 어두운 글자
    static RectTransform GuideCapText(RectTransform cell, string key, bool waiting)
    {
        var cap = NewRect("Key", cell);
        var img = cap.gameObject.AddComponent<Image>();
        img.sprite = UIStyle.Fill;
        img.type = Image.Type.Sliced;
        img.color = waiting ? BrushLight : GuideCap;
        img.raycastTarget = false;
        var t = NewText(cap, key, waiting ? 14 : 16, TextAnchor.MiddleCenter, waiting ? LabelOnLight : Pale, FontTitle);
        t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        Stretch(t.rectTransform, 4, 0);
        var le = cap.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = Mathf.Max(34f, t.preferredWidth + (waiting ? 24f : 18f));
        le.minHeight = le.preferredHeight = 30;
        return cap;
    }

    // 마우스 그림 (누르는 쪽만 밝다)
    static RectTransform GuideIcon(RectTransform cell, string name)
    {
        var rt = NewRect("Mouse", cell);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = HudIcons.Get(name);
        img.color = HudIcons.Tint;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = name == "mouse_move" ? 36 : 30;
        le.minHeight = le.preferredHeight = 34;
        return rt;
    }

    // 키캡 사이 작은 말 ('또는', '+', '끌기')
    static void GuideWord(RectTransform cell, string word)
    {
        var t = NewText(cell, word, 14, TextAnchor.MiddleCenter, Dim);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var le = t.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = t.preferredWidth + 4;
    }
}
