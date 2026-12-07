using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 소지품 창 가운데 아래의 핫바 줄: 아이템 카드를 끌어다 1~8번 칸에 놓는다.
// 칸끼리 끌면 맞바꾸고, 칸의 아이템을 줄 밖으로 끌어 놓으면 핫바에서 뺀다 (소지품에는 그대로 있다).
// 가방·방어구·외투는 왼쪽 장비 칸에 끌어 놓으면 장착한다 (두 번 누르기와 같다. 2026-12-06 사용자)
// 넣고 뺄 때 알림 띠는 띄우지 않는다 (매번 뜨는 '핫바에 놓았다/뺐다'가 번잡하다는 의견, 2026-11-05). 넣지 못한 까닭만 알린다
public partial class UIManager
{
    const float InvBarSlot = 56, InvBarGap = 8, InvBarHeight = 104;

    readonly List<ItemSlotView> invBarSlots = new List<ItemSlotView>();
    readonly List<UnityEngine.UI.Text> invBarCounts = new List<UnityEngine.UI.Text>(), invBarKeys = new List<UnityEngine.UI.Text>();
    readonly List<Image> invBarGlows = new List<Image>();
    readonly List<GameObject> invBarBrackets = new List<GameObject>(); // 들고 있는 칸의 흰 모서리 꺾쇠 (HUD 핫바와 같게)
    RectTransform dragGhost;
    ItemSlotView dragView;
    string dragId;
    int dragFromSlot = -1, dragHover = -1;
    EquipSlot dragEquipHover = EquipSlot.None; // 끄는 동안 마우스가 올라가 있는 장비 칸 (금색 테두리용. 놓을 자리는 놓는 순간의 위치로 다시 본다)
    readonly Dictionary<EquipSlot, Image> equipGlows = new Dictionary<EquipSlot, Image>(); // 장비 칸의 금색 테두리 (창을 다시 그릴 때마다 새로 만든다)
    readonly Dictionary<EquipSlot, RectTransform> equipCards = new Dictionary<EquipSlot, RectTransform>(); // 장비 칸 카드 (놓는 자리를 위치로 판단할 때)
    readonly int[] invBarPopFrame = new int[GameState.HotbarSlots]; // 칸이 톡 튄 프레임 (그 프레임에는 줄이지 않아 1.2배가 한 번은 그대로 그려진다)

    public bool IsDraggingItem => dragId != null;

    void BuildInventoryHotbar(RectTransform glass, float gridX)
    {
        // ('핫바'라는 머리글은 두지 않는다 — 칸 번호만으로 충분하다)
        if (!CompactItemCards)
        {
            var tip = NewText(glass, "끌어다 칸에 놓기 · 칸 밖으로 끌면 빠짐 · Shift+클릭 = 빠른 장착·해제", 16, TextAnchor.MiddleRight, Dim);
            Place(tip.rectTransform, new Vector2(0, 0), new Vector2(gridX + InvGridWidth - 420, 36 + InvBarSlot + 8), new Vector2(420, 28));
        }
        for (int i = 0; i < GameState.HotbarSlots; i++)
        {
            var v = NewItemSlot(glass, "BarSlot" + i, 6);
            Place(v.Rect, new Vector2(0, 0), new Vector2(gridX + i * (InvBarSlot + InvBarGap), 36), new Vector2(InvBarSlot, InvBarSlot));
            v.Rect.pivot = Vector2.zero;
            v.Rect.anchoredPosition = new Vector2(gridX + i * (InvBarSlot + InvBarGap), 36);
            // 끌어 놓을 자리: 칸 전체가 마우스를 받는다
            v.Fill.raycastTarget = true;
            var glow = NewRect("DropGlow", v.Rect).gameObject.AddComponent<Image>();
            Stretch(glow.rectTransform, -4, -4);
            glow.sprite = UIStyle.Frame;
            glow.type = Image.Type.Sliced;
            glow.color = Accent;
            glow.raycastTarget = false;
            glow.enabled = false;
            invBarGlows.Add(glow);
            invBarBrackets.Add(CornerBrackets(v.Rect, 4f, 14f, 2f, BracketColor));
            var key = NewText(v.Rect, (i + 1).ToString(), 14, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.5f), FontSemiBold);
            Stretch(key.rectTransform, 5, 2);
            key.horizontalOverflow = HorizontalWrapMode.Overflow; // 키 이름이 길어도 줄을 꺾지 않는다
            invBarKeys.Add(key);
            var count = NewText(v.Rect, "", 14, TextAnchor.LowerRight, Text, FontSemiBold);
            Stretch(count.rectTransform, 5, 2);
            count.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            invBarCounts.Add(count);
            var target = v.Rect.gameObject.AddComponent<InvDropTarget>();
            target.Slot = i;
            target.UI = this;
            var source = v.Rect.gameObject.AddComponent<InvDragSource>();
            source.Slot = i;
            source.UI = this;
            invBarSlots.Add(v);
        }
    }

    void RefreshInventoryHotbar(GameState s)
    {
        var hb = PlayerHotbar.Instance;
        int held = hb != null ? hb.SelectedIndex : -1;
        for (int i = 0; i < invBarSlots.Count; i++)
        {
            string id = s.Hotbar[i];
            SetItemSlot(invBarSlots[i], id);
            invBarSlots[i].Fill.raycastTarget = true;
            int n = id != null ? s.Carried.Count(id) : 0;
            invBarCounts[i].text = n > 1 ? n.ToString() : "";
            bool heldHere = i == held && id != null;
            invBarBrackets[i].SetActive(heldHere);
            invBarSlots[i].Frame.enabled = !heldHere;
            invBarKeys[i].color = i == held ? BracketColor : new Color(1, 1, 1, 0.5f);
            invBarKeys[i].text = KeyBindings.ShortLabel(GameAction.Slot1 + i); // HUD 핫바와 같이 그 칸을 고르는 키 (2026-12-06 검수: 여기만 1~8로 고정이었다)
            invBarSlots[i].Rect.GetComponent<InvDragSource>().Id = id;
        }
    }

    // 핫바 칸이 톡 튄다 (놓거나 Shift+클릭으로 넣을 때). WatchItemDrag가 제 크기로 되돌린다
    void PopBarSlot(int i)
    {
        if (i < 0 || i >= invBarSlots.Count) return;
        invBarSlots[i].Rect.localScale = Vector3.one * 1.2f;
        invBarPopFrame[i] = Time.frameCount;
    }

    // ---------- 끌기 ----------

    public void BeginItemDrag(string id, int fromSlot, PointerEventData e)
    {
        if (id == null) return;
        dragId = id;
        dragFromSlot = fromSlot;
        if (dragGhost == null)
        {
            dragView = NewItemSlot(root, "DragGhost", 6);
            dragGhost = dragView.Rect;
            dragGhost.anchorMin = dragGhost.anchorMax = dragGhost.pivot = new Vector2(0.5f, 0.5f);
            dragGhost.sizeDelta = new Vector2(70, 70);
            var g = dragGhost.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            g.alpha = 0.9f;
        }
        SetItemSlot(dragView, id);
        foreach (var gr in dragGhost.GetComponentsInChildren<Graphic>()) gr.raycastTarget = false;
        dragGhost.SetAsLastSibling();
        dragGhost.gameObject.SetActive(true);
        dragGhost.localScale = Vector3.one * 1.15f;
        MoveDragGhost(e);
        dragEquipHover = EquipSlotAt(e.position); // 시작하자마자 장비 칸 위에 있으면 그 칸의 enter가 끌기 전에 와서 버려졌다 (2026-12-06 검토)
        ShowEquipGlows();
        // 핫바 칸도 같다: 칸에서 끌기를 시작하면 그 칸의 enter가 끌기 전에 와서 버려져 dragHover가 -1로 남았다 (2026-12-06 2차 검토)
        dragHover = HotbarSlotAt(e.position);
        for (int i = 0; i < invBarGlows.Count; i++) invBarGlows[i].enabled = i == dragHover;
        ProceduralAudio.Play2D(ProceduralAudio.Click(), 0.3f, 1.2f, SoundCategory.UI);
    }

    public void DragItem(PointerEventData e)
    {
        if (dragId == null) return;
        MoveDragGhost(e);
        dragGhost.localScale = Vector3.Lerp(dragGhost.localScale, Vector3.one, Time.unscaledDeltaTime * 12f);
    }

    void MoveDragGhost(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, e.position, null, out var local);
        dragGhost.localPosition = local;
    }

    public void HoverDropSlot(int slot, bool on)
    {
        if (dragId == null) return;
        dragHover = on ? slot : dragHover == slot ? -1 : dragHover;
        for (int i = 0; i < invBarGlows.Count; i++) invBarGlows[i].enabled = i == dragHover;
    }

    public void EndItemDrag(PointerEventData e)
    {
        if (dragId == null) return;
        if (IsPaused) { CancelItemDrag(); return; } // 일시정지 메뉴 뒤에서는 놓지 않는다 (2026-12-06 2차 검토)
        // 놓은 자리: 장비 칸이면 장착, 핫바 칸이면 그 칸에, 아니면 줄 밖
        InvDropTarget target = null;
        var over = e.pointerCurrentRaycast.gameObject;
        if (over != null)
        {
            var equip = over.GetComponentInParent<InvEquipDropTarget>();
            if (equip != null) { DropOnEquipSlot(equip.Slot); return; }
            target = over.GetComponentInParent<InvDropTarget>();
        }
        FinishItemDrag(target != null ? target.Slot : -1);
    }

    // ---------- 장비 칸에 끌어 놓기 ----------

    // 장비 칸 카드에 끌어 놓을 자리와 금색 테두리를 붙인다 (UIManager.Inventory의 EquipColumnCard가 부른다)
    void EquipDropTarget(RectTransform card, EquipSlot slot)
    {
        var glow = NewRect("DropGlow", card).gameObject.AddComponent<Image>();
        Stretch(glow.rectTransform, -4, -4);
        glow.sprite = UIStyle.Frame;
        glow.type = Image.Type.Sliced;
        glow.color = Accent;
        glow.raycastTarget = false;
        equipGlows[slot] = glow;
        equipCards[slot] = card;
        // 끄는 도중 창을 다시 그리면 옛 카드는 exit 없이 사라진다: 새 카드 위에 마우스가 있는지로 다시 정한다 (2026-12-06 검토)
        if (dragId != null)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool over = mouse != null && ScreenPointIn(card, mouse.position.ReadValue());
            if (over) dragEquipHover = slot;
            else if (dragEquipHover == slot) dragEquipHover = EquipSlot.None;
        }
        glow.enabled = GlowFor(slot);
        var target = card.gameObject.AddComponent<InvEquipDropTarget>();
        target.Slot = slot;
        target.UI = this;
    }

    // 끌고 있는 아이템이 이 장비 칸에 들어가는가
    bool DragFits(EquipSlot slot) => dragId != null && slot != EquipSlot.None && ItemDatabase.Get(dragId).Slot == slot;

    public void HoverEquipSlot(EquipSlot slot, bool on)
    {
        if (dragId == null) return;
        dragEquipHover = on ? slot : dragEquipHover == slot ? EquipSlot.None : dragEquipHover;
        ShowEquipGlows();
    }

    void ShowEquipGlows()
    {
        foreach (var kv in equipGlows)
            if (kv.Value != null) kv.Value.enabled = GlowFor(kv.Key);
    }

    // 이 장비 칸에 금색 테두리를 켜는가: 마우스가 올라가 있고, 칸이 맞고, 무게로도 장착할 수 있을 때 (2026-12-06 검토: 무게로 거절될 때도 켜졌다)
    bool GlowFor(EquipSlot slot)
    {
        if (slot != dragEquipHover || !DragFits(slot)) return false;
        var gm = GameManager.Instance;
        return gm == null || gm.State == null || gm.State.CanEquip(dragId);
    }

    // 화면 좌표가 이 칸 안에 있는가 (캔버스가 화면 덮개면 카메라 없이)
    static bool ScreenPointIn(RectTransform rt, Vector2 screen)
    {
        if (rt == null) return false;
        var canvas = rt.GetComponentInParent<Canvas>();
        if (canvas == null) return false; // 창을 다시 그리며 떼어 낸 옛 카드
        canvas = canvas.rootCanvas;
        var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return RectTransformUtility.RectangleContainsScreenPoint(rt, screen, cam);
    }

    // 화면 좌표 아래의 소지품 창 핫바 칸 (없으면 -1)
    int HotbarSlotAt(Vector2 screen)
    {
        for (int i = 0; i < invBarSlots.Count; i++)
            if (invBarSlots[i].Rect.gameObject.activeInHierarchy && ScreenPointIn(invBarSlots[i].Rect, screen)) return i;
        return -1;
    }

    // 화면 좌표 아래의 장비 칸 (없으면 None)
    EquipSlot EquipSlotAt(Vector2 screen)
    {
        foreach (var kv in equipCards)
            if (kv.Value != null && kv.Value.gameObject.activeInHierarchy && ScreenPointIn(kv.Value, screen)) return kv.Key;
        return EquipSlot.None;
    }

    // 장비 칸에 놓았다: 맞는 칸이면 장착 (두 번 누르기·장착 단추와 같다: 무게 검사·알림·그 장비 칸 고르기), 아니면 까닭을 알린다
    void DropOnEquipSlot(EquipSlot slot)
    {
        if (dragId == null) return;
        string id = dragId;
        bool fits = DragFits(slot);
        CancelItemDrag();
        if (fits) { EquipInventoryItem(id); return; }
        ShowMessage($"{ColoredName(id)}{PlayerHotbar.Eun(ItemDatabase.Name(id))} {InvSlotName(slot)} 칸에 넣을 수 없다.", 1.6f);
        RefreshInventory();
    }

    // 끌기를 끝낸다: slot이 0 이상이면 그 칸에 놓고, 핫바 칸에서 끌던 것을 줄 밖에 놓으면 뺀다. 끌던 그림은 반드시 치운다
    void FinishItemDrag(int slot)
    {
        if (dragId == null) return;
        var s = GameManager.Instance.State;
        if (slot >= 0)
        {
            if (dragFromSlot >= 0) s.SwapHotbar(dragFromSlot, slot);
            else s.SetHotbar(slot, dragId);
            ProceduralAudio.Play2D(ProceduralAudio.Click(), 0.45f, 0.9f, SoundCategory.UI);
            PopBarSlot(slot);
        }
        else if (dragFromSlot >= 0)
        {
            s.Hotbar[dragFromSlot] = null;
            ProceduralAudio.Play2D(ProceduralAudio.Rustle(), 0.35f, 1f, SoundCategory.UI);
        }
        CancelItemDrag();
        RefreshInventory();
    }

    // 끌던 카드가 목록을 다시 그리는 사이 사라지면 OnEndDrag가 오지 않아 그림이 남는다.
    // 그래서 매 프레임, 끄는 중인데 왼쪽 버튼이 떼어져 있으면 마지막으로 올라가 있던 칸에 놓은 것으로 끝낸다 (UIManager.Update가 부른다)
    void WatchItemDrag()
    {
        if (dragId != null && IsPaused)
        {
            // 끄는 도중 일시정지되면(빌드에서는 창이 포커스를 잃을 때 저절로) 보이지 않는 창 뒤에서 놓지 않고 끌기를 취소한다 (2026-12-06 2차 검토)
            CancelItemDrag();
        }
        else if (dragId != null)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed)
            {
                // 뗀 자리의 위치로 다시 본다: 장비 칸은 창을 다시 그릴 때 새로 만들어져 enter/exit로 쥔 값이 낡을 수 있고 (2026-12-06 검토),
                // 핫바 칸도 끌기를 시작한 칸은 enter가 오지 않아 제자리에 놓아도 '줄 밖'으로 쳐 빠졌다 (2026-12-06 2차 검토)
                var at = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
                var equip = mouse != null ? EquipSlotAt(at) : EquipSlot.None;
                if (equip != EquipSlot.None) DropOnEquipSlot(equip);
                else FinishItemDrag(mouse != null ? HotbarSlotAt(at) : dragHover);
            }
        }
        else if (dragGhost != null && dragGhost.gameObject.activeSelf) dragGhost.gameObject.SetActive(false);

        // 칸에 아이템을 놓을 때 1.2배로 톡 튄 칸을 제 크기로 부드럽게 되돌린다 (HUD 핫바와 같게).
        // 전에는 되돌리는 곳이 없어 놓은 칸이 커진 채 남았다 (2026-12-06 사용자 신고)
        // 튄 프레임에는 줄이지 않아 1.2배가 한 번은 그대로 그려지고, 지수로 줄여 프레임 속도와 상관없이 같은 빠르기다
        // (전에는 Clamp01(dt*14)라 초당 14프레임 아래에서는 튀기가 보이지 않았다. 2026-12-06 검토)
        float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        for (int i = 0; i < invBarSlots.Count; i++)
        {
            var rt = invBarSlots[i].Rect;
            float sc = rt.localScale.x;
            if (sc == 1f || invBarPopFrame[i] == Time.frameCount) continue;
            sc = Mathf.Abs(sc - 1f) < 0.001f ? 1f : Mathf.Lerp(sc, 1f, k);
            rt.localScale = Vector3.one * sc;
        }
    }

    // 창이 닫히면 끌던 것을 취소한다
    void CancelItemDrag()
    {
        dragId = null;
        dragFromSlot = -1;
        dragHover = -1;
        dragEquipHover = EquipSlot.None;
        foreach (var g in invBarGlows) g.enabled = false;
        ShowEquipGlows();
        if (dragGhost != null) dragGhost.gameObject.SetActive(false);
    }

    // ---------- Shift+클릭 빠른 장착·해제 ----------

    static bool ShiftHeld => UnityEngine.InputSystem.Keyboard.current != null &&
        (UnityEngine.InputSystem.Keyboard.current.leftShiftKey.isPressed || UnityEngine.InputSystem.Keyboard.current.rightShiftKey.isPressed);

    // 소지품의 아이템을 핫바의 비어 있는 가장 앞 칸(1번부터)에 넣는다
    public void QuickEquip(string id)
    {
        var s = GameManager.Instance.State;
        if (id == null) return;
        int already = s.HotbarIndex(id);
        if (already >= 0)
        {
            ShowMessage($"{ColoredName(id)}{PlayerHotbar.Eun(ItemDatabase.Name(id))} 이미 핫바 {already + 1}번 칸에 있다.", 1.6f);
            return;
        }
        int empty = System.Array.IndexOf(s.Hotbar, null);
        if (empty < 0)
        {
            ShowMessage("핫바가 가득 찼다. Shift+클릭으로 칸을 비우자.", 1.8f);
            return;
        }
        s.SetHotbar(empty, id);
        ProceduralAudio.Play2D(ProceduralAudio.Click(), 0.45f, 0.9f, SoundCategory.UI);
        PopBarSlot(empty);
        RefreshInventory();
    }

    // 핫바 칸을 비운다 (아이템은 소지품에 그대로)
    public void QuickUnequip(int slot)
    {
        var s = GameManager.Instance.State;
        if (slot < 0 || slot >= s.Hotbar.Length || s.Hotbar[slot] == null) return;
        string id = s.Hotbar[slot];
        s.Hotbar[slot] = null;
        ProceduralAudio.Play2D(ProceduralAudio.Rustle(), 0.35f, 1f, SoundCategory.UI);
        RefreshInventory();
    }
}

// 끌 수 있는 아이템 (소지품 카드 또는 핫바 칸). Slot이 0 이상이면 핫바 칸 — 핫바 칸은 Shift+클릭으로 바로 비운다
public class InvDragSource : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    public string Id;
    public int Slot = -1;
    public UIManager UI;

    public void OnBeginDrag(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left && Id != null) UI.BeginItemDrag(Id, Slot, e);
    }

    public void OnDrag(PointerEventData e) => UI.DragItem(e);

    public void OnEndDrag(PointerEventData e) => UI.EndItemDrag(e);

    public void OnPointerClick(PointerEventData e)
    {
        if (Slot < 0 || Id == null || e.button != PointerEventData.InputButton.Left || e.dragging) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) UI.QuickUnequip(Slot);
    }
}

// 아이템을 놓을 수 있는 핫바 칸 (끄는 동안 마우스를 올리면 금색 테두리)
public class InvDropTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public int Slot;
    public UIManager UI;

    public void OnPointerEnter(PointerEventData e) => UI.HoverDropSlot(Slot, true);

    public void OnPointerExit(PointerEventData e) => UI.HoverDropSlot(Slot, false);
}

// 장비를 끌어 놓을 수 있는 장비 칸 (가방·방어구·외투. 맞는 장비를 끌고 올라가면 금색 테두리)
public class InvEquipDropTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public EquipSlot Slot;
    public UIManager UI;

    public void OnPointerEnter(PointerEventData e) => UI.HoverEquipSlot(Slot, true);

    public void OnPointerExit(PointerEventData e) => UI.HoverEquipSlot(Slot, false);
}
