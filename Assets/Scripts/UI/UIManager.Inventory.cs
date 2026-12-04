using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 소지품 창 (소지품 키, 기본 Tab — 12-05에 E에서 바꿈). UI 개편 4 (2026-12-03): 사용자 예시(롱 다크 소지품 화면)처럼
// (12-05 배치 바꿈: 왼쪽은 캐릭터(UIManager.InvPreview) + 장비 칸 세로(가방·방어구·외투) + 아래 소지 무게, 분류는 아이템 칸 위 가로 탭.
//  아래 옛 설명의 '왼쪽 분류 목록'은 가로 탭으로 옮겼다)
// 왼쪽은 소지 무게 + 분류 목록(전체·식량·의료·무기·도구·장비·재료·트럭 부품) + 아래 장비 칸(가방·방어구),
// 가운데는 그 분류의 아이템 칸 격자(칸마다 그림·개수·이름·무게, 고른 칸은 흰 모서리 꺾쇠), 아래 핫바 줄,
// 오른쪽은 고른 것의 큰 그림·이름·설명·개수와 무게 줄·쓰는 법과 사용·장착·버리기 버튼.
// 상태 %(내구도)는 이 게임에 없어 넣지 않았다 (사용자 12-03: 무게·개수만). 손전등만 배터리를 보여 준다.
// 장착 규칙은 GameState(Equip/Unequip), 장착 알림·소리는 PlayerHotbar(Equip/Unequip), 버리기는 PlayerHotbar.Drop
public partial class UIManager
{
    const float InventoryBlurInterval = 0.1f;
    // 간단히 보기: 목록 카드에는 그림·개수·이름·무게만, 나머지는 오른쪽 상세 칸에 (제작대 목록도 이 값을 본다)
    static readonly bool CompactItemCards = true;

    const int InvColumns = 5;
    const float InvCellW = 116, InvGap = 15;
    static readonly float InvCellH = 146;
    const float InvGridWidth = InvColumns * InvCellW + (InvColumns - 1) * InvGap;
    const float InvLeftW = 400;          // 왼쪽 줄 너비 (캐릭터 290 + 틈 14 + 장비 칸 96)
    const float InvWindowW = 1650;       // 창 너비 (캐릭터 자리 때문에 1440에서 넓혔다, 12-05)
    const float InvDetailW = 432;        // 오른쪽 상세 칸 안쪽 너비
    const float InvDoubleClick = 0.35f;

    GameObject invRoot;
    RawImage invBlur;
    RectTransform invEquip, invGrid, invDetail, invTabs;
    ScrollRect invScroll;
    UnityEngine.UI.Text invCount, invEmpty, invHead;
    NoticeBand invNoticeBand;
    float invBlurTimer;
    string invSignature;

    // 고른 분류 (0 전체 ~ 7 트럭 부품)
    int invTab;
    // 고른 것: 장비 칸(invSlot)이거나, 소지품 아이템(invItem = 지금 분류 목록의 invIndex번째)
    EquipSlot invSlot;
    string invItem;
    int invIndex;
    // 두 번 누르기 (바로 사용·장착·해제)
    string invClickKey;
    float invClickTime;

    // 소지품 창이 열려 있는가 (IsBlocking·Tab·Esc가 쓴다)
    public bool IsInventoryOpen => invRoot != null && invRoot.activeSelf;

    public void CloseInventory()
    {
        if (invRoot != null && invRoot.activeSelf) ProceduralAudio.Play2D(EffectAudio.Interact("bag_close") ?? ProceduralAudio.Rustle(), 0.35f, 1.1f); // 가방을 닫는 소리 (Interact/bag_close 녹음, 없으면 예전 부스럭. 2026-12-03)
        if (invRoot != null) invRoot.SetActive(false);
        HideInvStage();
        invClickKey = null;
        CancelItemDrag();
    }

    public void OpenInventory()
    {
        Tutorial.Hint(Tutorial.HintInventory, "아이템을 끌어 아래 핫바 칸에 놓으면 숫자 키로 바로 꺼낸다. 가방·방어구는 장비 칸을 두 번 눌러 입는다.");
        if (invRoot == null) BuildInventory();
        ClosePanel();
        // 열 때는 '전체' 분류에서 손에 든 아이템을 고른다 (없으면 첫 아이템)
        invTab = 0;
        var items = InvVisible(GameManager.Instance.State);
        var hb = PlayerHotbar.Instance;
        invSlot = EquipSlot.None;
        invItem = hb != null ? hb.SelectedId : null;
        invIndex = invItem != null ? Mathf.Max(0, items.FindIndex(kv => kv.Key == invItem)) : 0;
        invClickKey = null;

        if (!invRoot.activeSelf) ProceduralAudio.Play2D(EffectAudio.Interact("bag_open") ?? ProceduralAudio.Rustle(), 0.4f); // 가방을 여는 소리 (Interact/bag_open 녹음, 없으면 예전 부스럭. 2026-12-03)
        invRoot.SetActive(true);
        ShowInvStage(); // 캐릭터 무대 켜기 (UIManager.InvPreview)
        CaptureInventoryBlur();
        invBlurTimer = InventoryBlurInterval;
        RefreshInventory();
        invScroll.velocity = Vector2.zero;
        invGrid.anchoredPosition = Vector2.zero;
        ScrollInventoryTo(invIndex);
    }

    // 뒤 배경을 찍는다. 카메라가 없어 찍지 못하면 블러를 끄고 어두운 막만 보인다 (빈 RawImage는 하얗게 보이므로)
    void CaptureInventoryBlur()
    {
        UpdateBlur(invBlur);
        invBlur.enabled = Camera.main != null && invBlur.texture != null;
    }

    // 창이 켜져 있는 동안 매 프레임 (InventoryWindowTicker가 부른다)
    void TickInventory()
    {
        var gm = GameManager.Instance;
        if (gm == null || !IsInventoryOpen) return;
        // 죽거나 끝 화면 같은 다른 창이 뜨면 닫는다 (창을 열어 둬도 시간은 흐른다)
        if (gm.IsGameOver || gm.IsTransitioning || IsPanelOpen || IsWorkbenchOpen || IsTruckOpen || IsCutscenePlaying || PlayerController.Instance == null)
        {
            CloseInventory();
            return;
        }
        TickInvStage(); // 캐릭터 숨쉬기·돌리기
        // 일시정지 메뉴 등이 화면 크기가 바뀐 뒤 블러 텍스처를 새로 만들었으면 그것을 가리킨다 (지워진 텍스처는 하얗게 보이므로)
        if (invBlur.texture != blurResult)
        {
            invBlur.texture = blurResult;
            invBlur.enabled = blurResult != null && Camera.main != null;
        }
        // 뒤 배경은 0.1초마다 다시 찍는다 (일시정지 중에는 화면이 멈춰 있으니 찍지 않는다).
        // 창 밖에서 소지품이 바뀌었으면 (배터리 교체 등) 다시 그린다
        invBlurTimer -= Time.unscaledDeltaTime;
        if (invBlurTimer <= 0)
        {
            invBlurTimer = InventoryBlurInterval;
            if (!IsPaused) CaptureInventoryBlur();
            var s = gm.State;
            if (InventorySignature(s, s.Carried.Sorted()) != invSignature) RefreshInventory();
            DressInvActor(s);
        }
        // 창이 HUD 알림을 가리므로 같은 알림을 창 위쪽에 보여 준다
        SyncNoticeBand(invNoticeBand);
    }

    void BuildInventory()
    {
        var r = NewRect("Inventory", root);
        Stretch(r);
        invRoot = r.gameObject;
        // 일시정지 메뉴 바로 아래에 둔다 (창을 연 채로 일시정지돼도 메뉴가 위에 보이게)
        r.SetSiblingIndex(pauseRoot.transform.GetSiblingIndex());
        r.gameObject.AddComponent<InventoryWindowTicker>().Tick = TickInventory;

        invBlur = BlurBackdrop(r, new Color(0.02f, 0.025f, 0.03f, 0.34f));

        var glass = PlateWindow(r, "Glass"); // 가장자리가 번진 먹 판 (UI 개편 3)
        glass.gameObject.AddComponent<UIPopIn>();
        Place(glass, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(InvWindowW, 840));

        RedTitleBar(glass, new Vector2(30, -28), 48);
        var title = NewText(glass, "소지품", 38, TextAnchor.MiddleLeft, Text, FontTitle);
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(44, -24), new Vector2(170, 56));
        var close = PlateButton(glass, "닫기", "ESC", CloseInventory);
        Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(-36, -28), new Vector2(150, 44));
        var line = NewRect("Line", glass);
        line.anchorMin = new Vector2(0, 1);
        line.anchorMax = new Vector2(1, 1);
        line.pivot = new Vector2(0.5f, 1);
        line.anchoredPosition = new Vector2(0, -100);
        line.sizeDelta = new Vector2(-72, 2);
        line.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.1f);

        // 왼쪽: 캐릭터·장비 칸·소지 무게 (RefreshInventory에서 채운다)
        invEquip = NewRect("Left", glass);
        invEquip.anchorMin = new Vector2(0, 0);
        invEquip.anchorMax = new Vector2(0, 1);
        invEquip.pivot = new Vector2(0, 1);
        invEquip.offsetMin = new Vector2(36, 36);
        invEquip.offsetMax = new Vector2(36 + InvLeftW, -118);

        // 가운데: 분류 가로 탭 + 분류 이름·개수·무게 + 아이템 칸 격자 (휠로 스크롤) + 핫바 줄
        const float gridX = 36 + InvLeftW + 28;
        invTabs = NewRect("Tabs", glass);
        Place(invTabs, new Vector2(0, 1), new Vector2(gridX, -114), new Vector2(InvGridWidth, 40));
        invHead = NewText(glass, "", 26, TextAnchor.MiddleLeft, Text, FontTitle);
        Place(invHead.rectTransform, new Vector2(0, 1), new Vector2(gridX, -162), new Vector2(300, 40));
        invCount = NewText(glass, "", 17, TextAnchor.MiddleRight, PaleDim);
        Place(invCount.rectTransform, new Vector2(0, 1), new Vector2(gridX + InvGridWidth - 320, -162), new Vector2(320, 40));

        var view = NewRect("GridView", glass);
        view.anchorMin = new Vector2(0, 0);
        view.anchorMax = new Vector2(0, 1);
        view.pivot = new Vector2(0, 1);
        view.offsetMin = new Vector2(gridX - 8, 36 + InvBarHeight);
        view.offsetMax = new Vector2(gridX + InvGridWidth + 8, -206);
        view.gameObject.AddComponent<RectMask2D>();
        view.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.01f); // 휠 스크롤을 받는 영역
        invGrid = NewRect("Content", view);
        invGrid.anchorMin = new Vector2(0, 1);
        invGrid.anchorMax = new Vector2(1, 1);
        invGrid.pivot = new Vector2(0.5f, 1);
        invGrid.sizeDelta = Vector2.zero;
        var gl = invGrid.gameObject.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(InvCellW, InvCellH);
        gl.spacing = new Vector2(InvGap, InvGap);
        gl.padding = new RectOffset(8, 8, 8, 8); // 고른 칸의 꺾쇠가 칸 바깥으로 나오므로 둘레를 비운다
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gl.constraintCount = InvColumns;
        invGrid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        invScroll = view.gameObject.AddComponent<ScrollRect>();
        invScroll.content = invGrid;
        invScroll.viewport = view;
        invScroll.horizontal = false;
        invScroll.movementType = ScrollRect.MovementType.Clamped;
        invScroll.scrollSensitivity = 40;
        invEmpty = NewText(view, "", 22, TextAnchor.MiddleCenter, Dim);
        invEmpty.lineSpacing = 1.2f;
        Place(invEmpty.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -140), new Vector2(InvGridWidth, 90));
        // 핫바 줄은 격자 아래 가운데
        BuildInventoryHotbar(glass, gridX + (InvGridWidth - (GameState.HotbarSlots * InvBarSlot + (GameState.HotbarSlots - 1) * InvBarGap)) / 2f);

        // 오른쪽: 고른 것의 자세한 정보 (조금 밝은 먹 판 위, 테두리 없음)
        var card = NewRect("DetailCard", glass);
        var cardImg = card.gameObject.AddComponent<Image>();
        cardImg.sprite = UIStyle.InkPanel;
        cardImg.type = Image.Type.Sliced;
        cardImg.pixelsPerUnitMultiplier = 2f;
        cardImg.color = new Color(0.085f, 0.082f, 0.085f, 0.9f);
        cardImg.raycastTarget = false;
        card.anchorMin = Vector2.zero;
        card.anchorMax = Vector2.one;
        card.offsetMin = new Vector2(gridX + InvGridWidth + 24, 36);
        card.offsetMax = new Vector2(-36, -118);
        invDetail = NewRect("Detail", card);
        Stretch(invDetail, 24, 22);

        // HUD 알림을 대신 보여 주는 띠: 알림이 떠 있는 동안 제목 옆 자리를 덮는다 ('힌트 :' 머리글 고정, 두 줄까지)
        invNoticeBand = MakeNoticeBand(glass, new Vector2(0, 1), new Vector2(176, -27), new Vector2(1000, 48), false);

        invRoot.SetActive(false);
    }

    // 고른 것을 그대로 두고 왼쪽·격자·상세를 다시 만든다 (사용·장착·해제·버리기·분류 바꾸기 뒤에 부른다)
    void RefreshInventory()
    {
        if (!IsInventoryOpen) return;
        var s = GameManager.Instance.State;
        invSignature = InventorySignature(s, s.Carried.Sorted()); // 창 밖 변화 비교는 전체 목록으로 (TickInventory와 같게)
        var items = InvVisible(s);
        FixInventorySelection(items);

        ClearChildren(invEquip);
        ClearChildren(invTabs);
        ClearChildren(invGrid);
        ClearChildren(invDetail);

        LeftPanel(s);

        float kg = 0;
        foreach (var kv in items) kg += s.Carried.UnitWeight(kv.Key) * kv.Value;
        invHead.text = InvTabName(invTab);
        invCount.text = items.Count > 0 ? $"{items.Count}종   ·   {kg:0.0} kg" : "";
        invEmpty.text = s.Carried.Sorted().Count == 0
            ? "가진 것이 없다.\n<size=17>도시에서 주운 물건이 여기에 들어온다.</size>"
            : "이 분류에는 가진 것이 없다.";
        invEmpty.gameObject.SetActive(items.Count == 0);

        var hb = PlayerHotbar.Instance;
        string held = hb != null ? hb.SelectedId : null;
        for (int i = 0; i < items.Count; i++)
            ItemCard(items[i].Key, items[i].Value, i, invSlot == EquipSlot.None && i == invIndex, items[i].Key == held);

        RefreshInventoryHotbar(s);
        if (invSlot != EquipSlot.None) EquipDetail(s, invSlot);
        else if (invItem != null) ItemDetail(s, invItem, s.Carried.Count(invItem), invIndex, invItem == held);
        else
        {
            var t = NewText(invDetail, "아이템이나 장비 칸을 누르면\n여기에 자세히 보인다.", 20, TextAnchor.MiddleCenter, Dim);
            t.lineSpacing = 1.2f;
            Stretch(t.rectTransform);
        }
    }

    // 고른 아이템이 다 쓰이거나 버려져 없어지면 같은 자리(없으면 마지막)의 아이템을 고른다
    void FixInventorySelection(List<KeyValuePair<string, int>> items)
    {
        if (invSlot != EquipSlot.None) return; // 장비 칸은 비어도 고른 채로 둔다
        int i = invItem != null ? items.FindIndex(kv => kv.Key == invItem) : -1;
        if (i < 0 && items.Count > 0) i = Mathf.Clamp(invIndex, 0, items.Count - 1);
        invItem = i >= 0 ? items[i].Key : null;
        invIndex = Mathf.Max(i, 0);
    }

    // 소지품·장비·손에 든 것이 바뀌었는지 비교하는 글자
    static string InventorySignature(GameState s, List<KeyValuePair<string, int>> items)
    {
        var hb = PlayerHotbar.Instance;
        var sb = new StringBuilder();
        sb.Append(s.EquippedBackpack).Append('|').Append(s.EquippedArmor).Append('|').Append(hb != null ? hb.SelectedId : null).Append('|');
        foreach (var id in s.Hotbar) sb.Append(id).Append(';');
        foreach (var kv in items) sb.Append(kv.Key).Append(':').Append(kv.Value).Append(',');
        return sb.ToString();
    }

    // 고른 칸이 보이도록 격자를 내린다 (창을 열 때)
    void ScrollInventoryTo(int index)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(invGrid);
        float viewH = invScroll.viewport.rect.height;
        float maxY = Mathf.Max(0, invGrid.rect.height - viewH);
        float bottom = 8 + (index / InvColumns) * (InvCellH + InvGap) + InvCellH + 8;
        invGrid.anchoredPosition = new Vector2(invGrid.anchoredPosition.x, Mathf.Clamp(bottom - viewH, 0, maxY));
    }

    // ---------- 분류 ----------

    const int InvTabCount = 8;

    static string InvTabName(int tab)
    {
        switch (tab)
        {
            case 1: return "식량";
            case 2: return "의료";
            case 3: return "무기";
            case 4: return "도구";
            case 5: return "장비";
            case 6: return "재료";
            case 7: return "트럭 부품";
            default: return "전체";
        }
    }

    // 분류 아이콘 (Resources/HudIcons)
    static string InvTabIcon(int tab)
    {
        switch (tab)
        {
            case 1: return "meat";
            case 2: return "cross";
            case 3: return "blade";
            case 4: return "wrench";
            case 5: return "backpack";
            case 6: return "cog";
            case 7: return "wheel";
            default: return "all";
        }
    }

    // 아이템이 들어가는 분류 (1~7)
    static int InvTabOf(ItemDef def)
    {
        if (ItemDatabase.TruckParts.ContainsKey(def.Id)) return 7;
        if (def.IsWeapon || def.IsMod) return 3;
        if (def.Slot != EquipSlot.None || def.Id == ItemDatabase.WinterCoatId) return 5;
        switch (def.Category)
        {
            case ItemCategory.Food: return 1;
            case ItemCategory.Health: return 2;
            case ItemCategory.Equipment: return 4;
            default: return 6;
        }
    }

    // 지금 분류에 보이는 소지품 (정렬은 Carried.Sorted 그대로)
    List<KeyValuePair<string, int>> InvVisible(GameState s)
    {
        var all = s.Carried.Sorted();
        if (invTab == 0) return all;
        var list = new List<KeyValuePair<string, int>>();
        foreach (var kv in all)
            if (InvTabOf(ItemDatabase.Get(kv.Key)) == invTab) list.Add(kv);
        return list;
    }

    void SelectInvTab(int tab)
    {
        invTab = tab;
        invSlot = EquipSlot.None;
        invItem = null;
        invIndex = 0;
        invClickKey = null;
        RefreshInventory();
        invScroll.velocity = Vector2.zero;
        invGrid.anchoredPosition = Vector2.zero;
    }

    // ---------- 왼쪽: 캐릭터·장비 칸·소지 무게 (12-05) / 분류 가로 탭 ----------

    const float InvEquipX = 304, InvEquipCard = 96, InvEquipStep = 156;

    void LeftPanel(GameState s)
    {
        var p = invEquip;

        // 위: 캐릭터 그림 (UIManager.InvPreview)
        InvPreviewImage(p);

        // 캐릭터 오른쪽 세로: 장비 칸 셋 (가방·방어구·외투)
        EquipColumnCard(p, s, EquipSlot.Backpack, 0);
        EquipColumnCard(p, s, EquipSlot.Armor, 1);
        CoatColumnCard(p, s, 2);

        // 아래: 소지 무게 아이콘 + '0.9 / 5.0 kg' + 가는 막대 (90% 넘으면 장미색, 80%부터 걸음이 느려진다) + 최대 체력
        float w = s.Carried.Weight, cap = s.CarryCapacity;
        float ratio = cap > 0 ? Mathf.Clamp01(w / cap) : 1f;
        bool heavy = ratio >= 0.9f;
        var wi = NewRect("WeightIcon", p).gameObject.AddComponent<Image>();
        Place(wi.rectTransform, new Vector2(0, 0), new Vector2(0, 122), new Vector2(22, 22));
        wi.sprite = HudIcons.Get("weight");
        wi.color = heavy ? RosePoint : HudIcons.Tint;
        wi.raycastTarget = false;
        var wl = NewText(p, "소지 무게", 17, TextAnchor.MiddleLeft, PaleDim, FontSemiBold);
        Place(wl.rectTransform, new Vector2(0, 0), new Vector2(30, 118), new Vector2(170, 30));
        bool armor = s.HasArmor;
        int bonus = armor ? ItemDatabase.Get(s.EquippedArmor).HealthBonus : 0;
        var hp = NewText(p, armor ? $"최대 체력 {s.MaxHealth:0} (+{bonus})" : $"최대 체력 {s.MaxHealth:0}", 15, TextAnchor.MiddleRight, armor ? AddedColor : PaleDim, FontSemiBold);
        Place(hp.rectTransform, new Vector2(0, 0), new Vector2(InvLeftW - 200, 118), new Vector2(200, 30));
        var wv = NewText(p, $"{w:0.0} / {cap:0.0} kg", 24, TextAnchor.MiddleLeft, heavy ? RosePoint : Text, FontBold);
        Place(wv.rectTransform, new Vector2(0, 0), new Vector2(0, 80), new Vector2(InvLeftW, 34));
        var bar = NewRect("WeightBar", p);
        Place(bar, new Vector2(0, 0), new Vector2(0, 66), new Vector2(InvLeftW, 6));
        var bg = bar.gameObject.AddComponent<Image>();
        bg.color = new Color(1, 1, 1, 0.08f);
        bg.raycastTarget = false;
        if (ratio > 0)
        {
            var fill = NewRect("Fill", bar);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(ratio, 1);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var img = fill.gameObject.AddComponent<Image>();
            img.color = heavy ? RosePoint : new Color(HudIcons.Tint.r, HudIcons.Tint.g, HudIcons.Tint.b, 0.8f);
            img.raycastTarget = false;
        }
        float loadSpeed = PlayerController.LoadSpeedFor(w, cap);
        if (loadSpeed < 0.999f)
        {
            var slow = NewText(p, $"무거워서 이동 속도 {loadSpeed * 100:0}%", 15, TextAnchor.MiddleLeft, RosePoint, FontSemiBold);
            Place(slow.rectTransform, new Vector2(0, 0), new Vector2(0, 36), new Vector2(InvLeftW, 22));
        }

        // 분류 가로 탭 (아이템 칸 위): 아이콘 + 짧은 이름. 가진 것이 없는 분류는 흐리게
        var counts = new int[InvTabCount];
        foreach (var kv in s.Carried.Sorted())
        {
            counts[0]++;
            counts[InvTabOf(ItemDatabase.Get(kv.Key))]++;
        }
        for (int t = 0; t < InvTabCount; t++) InvCategoryTab(t, counts[t]);
    }

    static string InvTabShort(int tab) => tab == 7 ? "트럭" : InvTabName(tab);

    // 분류 탭 하나 (누르면 그 분류로). 고른 탭은 밝은 붓 자국 + 장미색 번짐 (예전 세로 목록과 같은 모양)
    void InvCategoryTab(int tab, int count)
    {
        bool sel = invTab == tab;
        const float gap = 4f;
        float w = (InvGridWidth - gap * (InvTabCount - 1)) / InvTabCount;
        var rt = NewRect("Cat" + tab, invTabs);
        Place(rt, new Vector2(0, 1), new Vector2(tab * (w + gap), 0), new Vector2(w, 40));
        ClickArea(rt);
        BrushLayer(rt, "Frame", new Vector4(4, 2, 8, 2), sel ? WithA(RoseInk, 0.85f) : Color.clear, new Vector2(4, -3));
        var brush = BrushLayer(rt, "Brush", new Vector4(4, 2, 8, 2), Color.white, default(Vector2), true);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = brush;
        var colors = b.colors;
        colors.normalColor = colors.selectedColor = sel ? BrushLight : new Color(0, 0, 0, 0);
        colors.highlightedColor = sel ? BrushLight : new Color(0.2f, 0.19f, 0.18f, 0.8f);
        colors.pressedColor = new Color(0.7f, 0.67f, 0.6f, 1f);
        colors.fadeDuration = 0.08f;
        b.colors = colors;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => SelectInvTab(tab));
        UIPress.Attach(b, 1.02f);
        BrushPressFlash(b);

        bool any = count > 0;
        var ic = NewRect("Icon", rt).gameObject.AddComponent<Image>();
        Place(ic.rectTransform, new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(20, 20));
        ic.sprite = HudIcons.Get(InvTabIcon(tab));
        ic.color = sel ? LabelOnLight : WithA(HudIcons.Tint, any ? 1f : 0.4f);
        ic.raycastTarget = false;
        var t = NewText(rt, InvTabShort(tab), 17, TextAnchor.MiddleLeft, sel ? LabelOnLight : any ? Text : WithA(Dim, 0.55f), FontTitle);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        Place(t.rectTransform, new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(w - 32, 40));
    }

    // 장비 칸 (가방·방어구): 위에 칸 이름, 그림 칸, 아래 장비 이름. 비어 있으면 흐린 그림. 누르면 오른쪽에 자세히, 두 번 누르면 해제·장착
    void EquipColumnCard(RectTransform parent, GameState s, EquipSlot slot, int row)
    {
        string id = s.Equipped(slot);
        bool has = id != null;
        float y = -row * InvEquipStep;
        EquipColumnLabel(parent, InvSlotName(slot), y);
        var rt = InvCard(parent, slot + "Card", invSlot == slot, () => ClickEquipSlot(slot));
        Place(rt, new Vector2(0, 1), new Vector2(InvEquipX, y - 24), new Vector2(InvEquipCard, InvEquipCard));
        var pic = NewRect("Icon", rt).gameObject.AddComponent<Image>();
        Stretch(pic.rectTransform, 10, 10);
        pic.sprite = ItemIcons.Get(has ? id : InvSlotIcon(slot));
        pic.preserveAspect = true;
        pic.color = has ? Color.white : new Color(1, 1, 1, 0.13f);
        pic.raycastTarget = false;
        EquipColumnName(parent, has ? ItemDatabase.Name(id) : "비어 있음", has, y);
    }

    // 외투 칸: 방한 외투는 장비 칸이 아니라 가지고 있으면 입은 것으로 친다 (PlayerCoatLook과 같은 규칙). 누르면 소지품의 외투를 고른다
    void CoatColumnCard(RectTransform parent, GameState s, int row)
    {
        string id = ItemDatabase.WinterCoatId;
        bool has = s.Carried.Count(id) > 0;
        float y = -row * InvEquipStep;
        EquipColumnLabel(parent, "외투", y);
        bool sel = invSlot == EquipSlot.None && invItem == id;
        var rt = InvCard(parent, "CoatCard", sel, () =>
        {
            if (!has) return;
            if (InvTabOf(ItemDatabase.Get(id)) != invTab && invTab != 0) invTab = 0;
            int i = InvVisible(GameManager.Instance.State).FindIndex(kv => kv.Key == id);
            ClickInventoryItem(id, Mathf.Max(0, i));
            ScrollInventoryTo(Mathf.Max(0, i)); // 긴 목록에서도 고른 외투가 보이게
        });
        Place(rt, new Vector2(0, 1), new Vector2(InvEquipX, y - 24), new Vector2(InvEquipCard, InvEquipCard));
        var pic = NewRect("Icon", rt).gameObject.AddComponent<Image>();
        Stretch(pic.rectTransform, 10, 10);
        pic.sprite = ItemIcons.Get(id);
        pic.preserveAspect = true;
        pic.color = has ? Color.white : new Color(1, 1, 1, 0.13f);
        pic.raycastTarget = false;
        EquipColumnName(parent, has ? ItemDatabase.Name(id) : "비어 있음", has, y);
    }

    void EquipColumnLabel(RectTransform parent, string label, float y)
    {
        var t = NewText(parent, label, 15, TextAnchor.MiddleLeft, PaleDim, FontSemiBold);
        Place(t.rectTransform, new Vector2(0, 1), new Vector2(InvEquipX, y), new Vector2(InvEquipCard, 22));
    }

    void EquipColumnName(RectTransform parent, string name, bool has, float y)
    {
        var t = NewText(parent, name, 14, TextAnchor.UpperCenter, has ? Text : WithA(Dim, 0.75f), FontSemiBold);
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 11;
        t.resizeTextMaxSize = 14;
        Place(t.rectTransform, new Vector2(0, 1), new Vector2(InvEquipX - 4, y - 24 - InvEquipCard - 4), new Vector2(InvEquipCard + 8, 22));
    }

    // ---------- 가운데: 아이템 칸 ----------

    // 아이템 칸 (롱 다크 예시처럼): 그림, 왼쪽 위 개수, 오른쪽 위 등급 점·핫바 번호, 이름(등급 색), 아래 무게 아이콘 + 무게
    void ItemCard(string id, int count, int index, bool selected, bool held)
    {
        var s = GameManager.Instance.State;
        var def = ItemDatabase.Get(id);
        var rc = ItemRarityInfo.Color(def.Rarity);
        int k = index;
        var rt = InvCard(invGrid, "Item", selected, () => ClickInventoryItem(id, k));
        // 끌어서 핫바 칸에 놓을 수 있다
        var drag = rt.gameObject.AddComponent<InvDragSource>();
        drag.Id = id;
        drag.UI = this;

        var pic = NewRect("Icon", rt).gameObject.AddComponent<Image>();
        Place(pic.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(84, 84));
        pic.sprite = ItemIcons.Get(id);
        pic.preserveAspect = true;
        pic.raycastTarget = false;

        if (count > 1) InvBadge(rt, "x" + count, 16, TextAnchor.UpperLeft, Pale);
        // 등급 점 (일반은 흐리게)
        var dot = NewRect("Rarity", rt).gameObject.AddComponent<Image>();
        Place(dot.rectTransform, new Vector2(1, 1), new Vector2(-8, -8), new Vector2(8, 8));
        dot.sprite = UIStyle.Dot;
        dot.color = def.Rarity == ItemRarity.Common ? new Color(1, 1, 1, 0.2f) : WithA(rc, 0.95f);
        dot.raycastTarget = false;
        // 핫바에 놓인 아이템은 그 칸 번호 (손에 든 것은 밝게)
        int bar = s.HotbarIndex(id);
        if (bar >= 0)
        {
            var hb = NewText(rt, (bar + 1).ToString(), 14, TextAnchor.MiddleRight, held ? BracketColor : PaleDim, FontMono);
            Place(hb.rectTransform, new Vector2(1, 1), new Vector2(-20, -2), new Vector2(30, 20));
        }

        var name = NewText(rt, def.Name, 14, TextAnchor.MiddleCenter, rc, FontSemiBold);
        // 긴 이름(부싯돌과 라이터 등)은 한 줄에 들어가게 글자를 줄인다
        name.verticalOverflow = VerticalWrapMode.Truncate;
        name.resizeTextForBestFit = true;
        name.resizeTextMinSize = 11;
        name.resizeTextMaxSize = 14;
        Place(name.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -98), new Vector2(InvCellW - 8, 20));

        var wIcon = NewRect("WeightIcon", rt).gameObject.AddComponent<Image>();
        Place(wIcon.rectTransform, new Vector2(0.5f, 0), new Vector2(-30, 9), new Vector2(13, 13));
        wIcon.sprite = HudIcons.Get("weight");
        wIcon.color = WithA(HudIcons.Tint, 0.75f);
        wIcon.raycastTarget = false;
        var kg = NewText(rt, $"{s.Carried.UnitWeight(id) * count:0.00} kg", 14, TextAnchor.MiddleLeft, PaleDim, FontSemiBold);
        Place(kg.rectTransform, new Vector2(0.5f, 0), new Vector2(12, 5), new Vector2(68, 22));
    }

    // ---------- 오른쪽: 상세 ----------

    // 상세 위의 큰 그림 (256px로 따로 찍은 그림). 개수는 왼쪽 위
    void DetailPicture(string id, int count, bool ghost = false)
    {
        var glow = NewRect("Glow", invDetail).gameObject.AddComponent<Image>();
        Place(glow.rectTransform, new Vector2(0.5f, 1), new Vector2(0, 30), new Vector2(260, 230));
        glow.sprite = UIStyle.Glow;
        glow.color = new Color(1, 1, 1, 0.05f);
        glow.raycastTarget = false;
        var pic = NewRect("Picture", invDetail).gameObject.AddComponent<Image>();
        Place(pic.rectTransform, new Vector2(0.5f, 1), Vector2.zero, new Vector2(170, 170));
        pic.sprite = ItemIcons.GetLarge(id);
        pic.preserveAspect = true;
        pic.color = ghost ? new Color(1, 1, 1, 0.14f) : Color.white;
        pic.raycastTarget = false;
        if (count > 1)
        {
            var c = NewText(invDetail, "x" + count, 22, TextAnchor.UpperLeft, Pale, FontSemiBold);
            Place(c.rectTransform, new Vector2(0, 1), new Vector2(0, -4), new Vector2(120, 30));
        }
    }

    // 개수·무게 줄 (롱 다크 예시의 상태·무게 띠 자리): 'x2   (무게 아이콘) 1.00 kg'. extra가 있으면 뒤에 (손전등 배터리)
    void DetailStats(int count, float kg, string extra)
    {
        var band = NewRect("Stats", invDetail);
        Place(band, new Vector2(0.5f, 1), new Vector2(0, -346), new Vector2(InvDetailW, 40));
        var bimg = band.gameObject.AddComponent<Image>();
        bimg.color = new Color(1, 1, 1, 0.05f);
        bimg.raycastTarget = false;
        var hl = band.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 10;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = true;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        StatText(band, "x" + count);
        StatGap(band, 28);
        var wi = NewRect("WeightIcon", band).gameObject.AddComponent<Image>();
        wi.sprite = HudIcons.Get("weight");
        wi.color = HudIcons.Tint;
        wi.raycastTarget = false;
        var le = wi.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = 17;
        le.minHeight = le.preferredHeight = 17;
        StatText(band, $"{kg:0.00} kg");
        if (extra != null)
        {
            StatGap(band, 28);
            StatText(band, extra);
        }
    }

    static void StatText(RectTransform band, string text)
    {
        var t = NewText(band, text, 19, TextAnchor.MiddleCenter, Text, FontSemiBold);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
    }

    static void StatGap(RectTransform band, float width)
    {
        var g = NewRect("Gap", band);
        var le = g.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = width;
    }

    // 소지품 아이템 상세: 큰 그림, 이름·등급·분류·무게, 설명, 개수·무게 줄, 쓰는 법·핫바, 사용/장착 + 버리기
    void ItemDetail(GameState s, string id, int count, int index, bool held)
    {
        var def = ItemDatabase.Get(id);
        var rc = ItemRarityInfo.Color(def.Rarity);

        DetailPicture(id, count);
        DetailHeader(def.Name, rc, def.Rarity, $"{InvTabName(InvTabOf(def))}   ·   개당 {def.Weight:0.0} kg");
        DetailDescription(def.Description);
        DetailStats(count, s.Carried.UnitWeight(def.Id) * count, id == "flashlight" ? $"배터리 {s.FlashlightCharge:0}%" : null);

        float y = -396;
        DetailRow(ref y, "쓰는 법", PlayerHotbar.ActionHint(id));
        int bar = s.HotbarIndex(id);
        // 넣고 빼는 법은 Tip 스위치가 켜져 있을 때만 덧붙인다
        DetailRow(ref y, "핫바", bar >= 0
            ? $"{bar + 1}번 칸" + (held ? "   ·   손에 들고 있다" : "") + (GameSettings.Tips ? "   ·   칸 Shift+클릭 = 빼기" : "")
            : GameSettings.Tips ? "없음 · 끌어다 놓기 / Shift+클릭" : "없음", bar >= 0 ? Text : Dim);

        // 무기: 부착물 칸 (칸마다 끼운 것, 빼기 단추). 부착물: 끼울 수 있는 무기와 끼우기 단추 (2026-11-30)
        if (def.IsWeapon) ModRows(s, def, ref y);
        if (def.IsMod) ModTargets(s, def, ref y); // 끼우기 단추가 위(사용·장착 자리)에 온다, 버리기는 그대로

        // 위: 사용 / 장착 (장비 칸에 다른 것이 있으면 바꿔 낀다)
        if (def.IsConsumable)
            DetailButton("사용", () => UseInventoryItem(id), true, true, new Vector2(0, 0), new Vector2(0, 62), new Vector2(InvDetailW, 58));
        else if (def.Slot != EquipSlot.None)
        {
            string old = s.Equipped(def.Slot);
            DetailButton(old != null ? "바꿔 장착" : "장착", () => EquipInventoryItem(id), true, true, new Vector2(0, 0), new Vector2(0, 62), new Vector2(InvDetailW, 58));
            if (old != null) DetailNote($"지금 {InvSlotName(def.Slot)} 칸의 {ColoredName(old)}{InvEun(ItemDatabase.Name(old))} 소지품으로 돌아온다", Dim);
        }

        // 아래: 버리기 (여러 개면 모두 버리기도)
        bool canDrop = PlayerHotbar.Instance != null;
        if (count > 1)
        {
            DetailButton("버리기", () => DropInventoryItem(id, 1), canDrop, false, new Vector2(0, 0), Vector2.zero, new Vector2((InvDetailW - 10) / 2f, 50));
            DetailButton($"모두 버리기 ({count})", () => DropInventoryItem(id, count), canDrop, false, new Vector2(1, 0), Vector2.zero, new Vector2((InvDetailW - 10) / 2f, 50));
        }
        else DetailButton("버리기", () => DropInventoryItem(id, 1), canDrop, false, new Vector2(0, 0), Vector2.zero, new Vector2(InvDetailW, 50));
    }

    // 장비 칸 상세: 장착한 것(효과·해제·벗어서 버리기) 또는 빈 칸(얻는 법·소지품의 장비 장착)
    void EquipDetail(GameState s, EquipSlot slot)
    {
        var b = GameBalance.Data;
        string id = s.Equipped(slot);

        if (id == null)
        {
            DetailPicture(InvSlotIcon(slot), 1, true);
            DetailHeader(InvSlotName(slot) + " 칸", Text, null, "비어 있음");
            DetailDescription(slot == EquipSlot.Backpack
                ? $"가방을 메면 들 수 있는 무게가 늘어난다 ({InvSlotItems(slot)}). 멘 가방은 무게에 들지 않는다."
                : $"방어구를 입으면 최대 체력이 늘어난다 ({InvSlotItems(slot)}). 입은 방어구는 무게에 들지 않는다.");
            float ey = -352;
            DetailRow(ref ey, "얻는 법", InvObtainHint(slot));
            string spare = FirstCarriedFor(s, slot);
            if (spare != null)
                DetailButton($"{ItemDatabase.Name(spare)} 장착", () => EquipInventoryItem(spare), true, true, new Vector2(0, 0), new Vector2(0, 62), new Vector2(InvDetailW, 58));
            else
                DetailNote($"소지품에 {(slot == EquipSlot.Backpack ? "멜" : "입을")} 장비가 없다", Dim, 80);
            return;
        }

        var def = ItemDatabase.Get(id);
        var rc = ItemRarityInfo.Color(def.Rarity);
        DetailPicture(id, 1);
        DetailHeader(def.Name, rc, def.Rarity, $"{InvTabName(InvTabOf(def))}   ·   {InvSlotName(slot)} 칸");
        DetailDescription(def.Description);

        float y = -352;
        DetailRow(ref y, "상태", slot == EquipSlot.Backpack ? "메고 있다 (무게 0 kg)" : "입고 있다 (무게 0 kg)", AddedColor);
        DetailRow(ref y, "효과", InvEquipEffect(slot, id), AddedColor);

        // 가방은 빼도 소지품을 감당할 수 있을 때만 뺀다
        string reason = PlayerHotbar.UnequipBlockReason(slot);
        bool can = reason == null;
        if (!can)
        {
            DetailRow(ref y, "해제", $"소지품을 {b.carryCapacity:0.#} kg 이하로 (지금 {s.Carried.Weight:0.0} kg)", Danger);
            DetailNote(reason, Danger);
        }
        DetailButton("해제", () => UnequipInventorySlot(slot), can, true, new Vector2(0, 0), new Vector2(0, 62), new Vector2(InvDetailW, 58));
        DetailButton("벗어서 버리기", () => DropEquipped(slot), can && PlayerHotbar.Instance != null, false, new Vector2(0, 0), Vector2.zero, new Vector2(InvDetailW, 50));
    }

    // 상세 위쪽: 이름(큰 글씨) + 등급 칩·분류 한 줄 + 구분선 (큰 그림 170 아래)
    void DetailHeader(string name, Color nameColor, ItemRarity? rarity, string meta)
    {
        var d = invDetail;
        var n = NewText(d, name, 32, TextAnchor.MiddleCenter, nameColor, FontTitle); // 상세 이름은 제목 글꼴 (F1)
        Place(n.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -176), new Vector2(InvDetailW, 42));

        var row = NewRect("Meta", d);
        Place(row, new Vector2(0.5f, 1), new Vector2(0, -218), new Vector2(InvDetailW, 28));
        var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 12;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = false;
        hl.childForceExpandHeight = true;
        if (rarity.HasValue)
        {
            // 등급 칩: 테두리 없이 옅은 등급 색 바탕 (UI 개편 4)
            var rc = ItemRarityInfo.Color(rarity.Value);
            var chip = NewRect("Rarity", row);
            var ci = chip.gameObject.AddComponent<Image>();
            ci.sprite = UIStyle.Fill;
            ci.type = Image.Type.Sliced;
            ci.color = new Color(rc.r, rc.g, rc.b, 0.2f);
            ci.raycastTarget = false;
            var cle = chip.gameObject.AddComponent<LayoutElement>();
            cle.minWidth = cle.preferredWidth = 72;
            var ct = NewText(chip, ItemRarityInfo.Name(rarity.Value), 16, TextAnchor.MiddleCenter, rc, FontSemiBold);
            Stretch(ct.rectTransform);
        }
        NewText(row, meta, 17, TextAnchor.MiddleLeft, Dim);

        InvLine(d, -254);
    }

    void DetailDescription(string text)
    {
        var desc = NewText(invDetail, text, 19, TextAnchor.UpperLeft, Text);
        desc.lineSpacing = 1.2f;
        Place(desc.rectTransform, new Vector2(0, 1), new Vector2(0, -266), new Vector2(InvDetailW, 72));
    }

    // 상세의 한 줄 (이름 / 값)
    void DetailRow(ref float y, string key, string value, Color? color = null)
    {
        var k = NewText(invDetail, key, 17, TextAnchor.MiddleLeft, Dim);
        Place(k.rectTransform, new Vector2(0, 1), new Vector2(0, y), new Vector2(78, 28));
        var v = NewText(invDetail, value, 18, TextAnchor.UpperLeft, color ?? Text);
        Place(v.rectTransform, new Vector2(0, 1), new Vector2(82, y - 4), new Vector2(InvDetailW - 82, 28));
        // 긴 값(무기의 쓰는 법 등)은 두 줄로 꺾이므로 그 높이만큼 다음 줄을 내린다
        float h = Mathf.Max(24f, v.preferredHeight);
        v.rectTransform.sizeDelta = new Vector2(InvDetailW - 82, h);
        y -= Mathf.Max(30f, h + 8f);
    }

    // 버튼 바로 위의 안내 한 줄 (예: 해제할 수 없는 이유)
    void DetailNote(string text, Color color, float bottom = 128)
    {
        var t = NewText(invDetail, text, 17, TextAnchor.MiddleCenter, color, FontSemiBold);
        Place(t.rectTransform, new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(InvDetailW, 28));
    }

    // 상세 아래쪽 버튼. primary면 주요 동작 버튼(밝은 붓 자국 + 장미색)으로 칠한다 (누를 수 없으면 그대로)
    Button DetailButton(string label, Action onClick, bool interactable, bool primary, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var btn = MakeButton(invDetail, label, onClick, interactable, primary ? 26 : 20);
        Place((RectTransform)btn.transform, anchor, pos, size);
        if (primary) AccentButton(btn);
        return btn;
    }

    // 무기 상세의 부착물 칸: '손잡이  천 감개 (간격 -10%)  [빼기]' / '머리  비어 있음'
    void ModRows(GameState s, ItemDef weapon, ref float y)
    {
        foreach (var slot in ItemDatabase.ModSlotsFor(weapon))
        {
            string mod = s.ModOn(weapon.Id, slot);
            float rowY = y;
            DetailRow(ref y, ItemDatabase.ModSlotName(slot), mod != null ? $"{ColoredName(mod)}  ({ModEffect(ItemDatabase.Get(mod))})" : "비어 있음 · 제작대에서 만든다", mod != null ? Text : Dim);
            if (mod != null)
            {
                string sl = slot;
                DetailButton("빼기", () =>
                {
                    if (!GameManager.Instance.State.DetachMod(weapon.Id, sl)) ShowMessage("너무 무겁다. 소지품을 비우고 빼자.");
                    RefreshInventory();
                }, true, false, new Vector2(1, 1), new Vector2(0, rowY + 1), new Vector2(64, 28));
            }
        }
    }

    // 부착물 상세: 끼울 수 있는 무기 줄 + 가진 무기마다 '○○에 끼우기' 단추 (최대 두 개)
    void ModTargets(GameState s, ItemDef mod, ref float y)
    {
        DetailRow(ref y, "효과", ModEffect(mod), AddedColor);
        var targets = new List<string>();
        foreach (var kv in s.Carried.Sorted())
        {
            var w = ItemDatabase.Get(kv.Key);
            if (ItemDatabase.Fits(mod, w)) targets.Add(w.Id);
        }
        DetailRow(ref y, "끼우는 곳", (mod.ModSlot == "band" || mod.ModSlot == "pouch" ? "새총" : "근접 무기") + " · " + ItemDatabase.ModSlotName(mod.ModSlot) + " 칸", Text);
        if (targets.Count == 0)
        {
            DetailNote("소지품에 끼울 무기가 없다", Dim, 80);
            return;
        }
        int n = Mathf.Min(2, targets.Count);
        for (int i = 0; i < n; i++)
        {
            string w = targets[i];
            string old = s.ModOn(w, mod.ModSlot);
            DetailButton($"{ItemDatabase.Name(w)}에 {(old != null ? "바꿔 " : "")}끼우기", () =>
            {
                GameManager.Instance.State.AttachMod(w, mod.Id);
                RefreshInventory();
            }, true, true, new Vector2(i == 0 ? 0 : 1, 0), new Vector2(0, 62), new Vector2(n == 1 ? InvDetailW : (InvDetailW - 10) / 2f, 58));
        }
    }

    static string ModEffect(ItemDef mod)
    {
        if (mod.ModDamage > 0) return $"공격력 +{mod.ModDamage:0}";
        if (mod.ModDelayCut > 0) return $"공격 간격 -{mod.ModDelayCut * 100:0}%";
        if (mod.ModShots > 0) return $"돌 1개 = +{mod.ModShots}발";
        return "";
    }

    // ---------- 누르기·동작 ----------

    // 첫 누름도 늘 기록한다 (고르지 않은 아이템을 두 번 눌러도 바로 사용·장착되게)
    void ClickInventoryItem(string id, int index)
    {
        // Shift+클릭: 핫바의 비어 있는 가장 앞 칸에 바로 넣는다
        if (ShiftHeld) { invSlot = EquipSlot.None; invItem = id; invIndex = index; QuickEquip(id); return; }
        bool twice = IsDoubleClick("item:" + id);
        invSlot = EquipSlot.None;
        invItem = id;
        invIndex = index;
        if (twice)
        {
            var def = ItemDatabase.Get(id);
            if (def.IsConsumable) { UseInventoryItem(id); return; }
            if (def.Slot != EquipSlot.None) { EquipInventoryItem(id); return; }
        }
        RefreshInventory();
    }

    void ClickEquipSlot(EquipSlot slot)
    {
        bool twice = IsDoubleClick("slot:" + slot);
        invSlot = slot;
        var s = GameManager.Instance.State;
        if (twice)
        {
            // 두 번 누르면 장착한 것은 해제, 빈 칸이면 소지품의 장비를 장착
            if (s.Equipped(slot) != null) { UnequipInventorySlot(slot); return; }
            string spare = FirstCarriedFor(s, slot);
            if (spare != null) { EquipInventoryItem(spare); return; }
        }
        RefreshInventory();
    }

    // 같은 것을 짧은 사이에 두 번 눌렀는가 (두 번째 누름을 쓰고 나면 다시 처음부터 센다)
    bool IsDoubleClick(string key)
    {
        float now = Time.unscaledTime;
        bool twice = invClickKey == key && now - invClickTime < InvDoubleClick;
        invClickKey = twice ? null : key;
        invClickTime = now;
        return twice;
    }

    void UseInventoryItem(string id)
    {
        var gm = GameManager.Instance;
        gm.UseItem(id, gm.State.Carried);
        RefreshInventory();
    }

    // 장착하면 그 장비 칸을 고른다 (바로 해제할 수 있게)
    void EquipInventoryItem(string id)
    {
        var slot = ItemDatabase.Get(id).Slot;
        if (PlayerHotbar.Equip(id)) invSlot = slot;
        RefreshInventory();
    }

    // 해제하면 소지품으로 돌아온 그 아이템을 고른다
    void UnequipInventorySlot(EquipSlot slot)
    {
        string id = GameManager.Instance.State.Equipped(slot);
        if (PlayerHotbar.Unequip(slot))
        {
            invSlot = EquipSlot.None;
            invItem = id;
        }
        RefreshInventory();
    }

    void DropInventoryItem(string id, int count)
    {
        var hb = PlayerHotbar.Instance;
        if (hb != null) hb.Drop(id, count);
        RefreshInventory();
    }

    // 장비 칸에서 벗어 바로 발 앞에 버린다 (해제할 수 없으면 버릴 수도 없다)
    void DropEquipped(EquipSlot slot)
    {
        var gm = GameManager.Instance;
        var s = gm.State;
        var hb = PlayerHotbar.Instance;
        string id = s.Equipped(slot);
        if (id == null || hb == null) return;
        if (!s.Unequip(slot)) ShowMessage(PlayerHotbar.UnequipBlockReason(slot));
        else
        {
            hb.Drop(id);
            ShowMessage($"{ColoredName(id)}{PlayerHotbar.Eul(ItemDatabase.Name(id))} 벗어서 버렸다.");
        }
        RefreshInventory();
    }

    // ---------- 도우미 ----------

    // 아이템·장비 칸 (UI 개편 4): 테두리 없는 어두운 칸, 마우스를 올리면 밝아지고, 고른 칸은 핫바처럼 흰 모서리 꺾쇠로 짚는다
    // (전에는 금색 테두리 + 어두운 금색 바탕)
    RectTransform InvCard(Transform parent, string name, bool selected, Action onClick, float bracketOutset = 4f)
    {
        var rt = NewRect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UIStyle.Fill;
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        var b = rt.gameObject.AddComponent<Button>();
        UIPress.Attach(b, 1.015f);
        b.targetGraphic = img;
        var colors = b.colors;
        colors.normalColor = selected ? new Color(0.17f, 0.163f, 0.157f, 0.96f) : new Color(0.075f, 0.072f, 0.075f, 0.92f);
        colors.highlightedColor = selected ? colors.normalColor : new Color(0.13f, 0.125f, 0.12f, 0.95f);
        colors.pressedColor = new Color(0.24f, 0.23f, 0.22f, 1f);
        colors.selectedColor = colors.normalColor;
        colors.fadeDuration = 0.08f;
        b.colors = colors;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => onClick());
        if (selected) CornerBrackets(rt, bracketOutset, 16f, 2f, BracketColor).SetActive(true);
        return rt;
    }

    // 칸 위의 작은 글자 (개수·핫바 번호)
    static UnityEngine.UI.Text InvBadge(RectTransform parent, string text, int size, TextAnchor anchor, Color color)
    {
        var t = NewText(parent, text, size, anchor, color, FontSemiBold);
        Stretch(t.rectTransform, 6, 3);
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
        return t;
    }

    static void InvLine(RectTransform parent, float y)
    {
        var line = NewRect("Line", parent);
        line.anchorMin = new Vector2(0, 1);
        line.anchorMax = new Vector2(1, 1);
        line.pivot = new Vector2(0.5f, 1);
        line.anchoredPosition = new Vector2(0, y);
        line.sizeDelta = new Vector2(0, 2);
        var img = line.gameObject.AddComponent<Image>();
        img.color = new Color(1, 1, 1, 0.1f);
        img.raycastTarget = false;
    }

    static string InvSlotName(EquipSlot slot) => slot == EquipSlot.Backpack ? "가방" : slot == EquipSlot.Armor ? "방어구" : "";

    // 장비의 효과 한 줄 (예: "들 수 있는 무게 +4 kg", "최대 체력 +40"). id가 없으면 그 칸 장비들의 범위
    static string InvEquipEffect(EquipSlot slot, string id)
    {
        var def = id != null ? ItemDatabase.Get(id) : null;
        if (slot == EquipSlot.Backpack) return def != null ? $"들 수 있는 무게 +{def.CarryBonus:0.#} kg" : $"들 수 있는 무게 {InvBonusRange(slot)} kg";
        return def != null ? $"최대 체력 +{def.HealthBonus}" : $"최대 체력 {InvBonusRange(slot)}";
    }

    static float InvBonus(ItemDef def) => def.Slot == EquipSlot.Backpack ? def.CarryBonus : def.HealthBonus;

    // 이 칸에 들어가는 장비들의 효과 범위 (예: "+2 ~ +8")
    static string InvBonusRange(EquipSlot slot)
    {
        float min = float.MaxValue, max = 0;
        foreach (var def in ItemDatabase.Items.Values)
        {
            if (def.Slot != slot) continue;
            min = Mathf.Min(min, InvBonus(def));
            max = Mathf.Max(max, InvBonus(def));
        }
        if (max <= 0) return "";
        return min >= max ? $"+{max:0.#}" : $"+{min:0.#} ~ +{max:0.#}";
    }

    // 이 칸에 들어가는 장비와 효과 (예: "낡은 가방 +2 · 일반 가방 +4 · 고급 가방 +8 kg")
    static string InvSlotItems(EquipSlot slot)
    {
        var parts = new List<string>();
        foreach (var def in ItemDatabase.Items.Values)
            if (def.Slot == slot) parts.Add($"{def.Name} +{InvBonus(def):0.#}");
        return string.Join(" · ", parts) + (slot == EquipSlot.Backpack ? " kg" : "");
    }

    // 받침이 있으면 "은", 없으면 "는"
    static string InvEun(string word)
    {
        string eul = PlayerHotbar.Eul(word);
        return eul == "을" ? "은" : eul == "를" ? "는" : "은(는)";
    }

    // 빈 칸에 흐리게 그릴 장비 그림 (그 칸에 들어가는 첫 아이템)
    static string InvSlotIcon(EquipSlot slot)
    {
        foreach (var def in ItemDatabase.Items.Values)
            if (def.Slot == slot) return def.Id;
        return null;
    }

    // 소지품에서 이 칸에 낄 수 있는 첫 장비
    static string FirstCarriedFor(GameState s, EquipSlot slot)
    {
        foreach (var kv in s.Carried.Sorted())
            if (ItemDatabase.Get(kv.Key).Slot == slot) return kv.Key;
        return null;
    }

    // 이 칸의 장비를 얻는 법 (예: "제작대: 가죽 2 + 밧줄 1")
    static string InvObtainHint(EquipSlot slot)
    {
        foreach (var r in ItemDatabase.Recipes)
        {
            if (ItemDatabase.Get(r.ResultId).Slot != slot) continue;
            var parts = new List<string>();
            foreach (var kv in r.Ingredients) parts.Add($"{ItemDatabase.Name(kv.Key)} {kv.Value}");
            return "제작대: " + string.Join(" + ", parts);
        }
        return "도시에서 찾아야 한다";
    }
}

// 창 루트에 붙여, 창이 켜져 있는 동안 매 프레임 Tick을 부른다 (코드에서 AddComponent로만 붙인다)
public class InventoryWindowTicker : MonoBehaviour
{
    public Action Tick;

    void Update() => Tick?.Invoke();
}
