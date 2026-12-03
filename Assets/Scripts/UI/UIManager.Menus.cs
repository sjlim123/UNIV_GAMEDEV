using System;
using UnityEngine;
using UnityEngine.UI;

// 메인 메뉴, 일시정지 메뉴, 설정·조작법·제작진 창
// 배치: 왼쪽 위 제목(옆에 핏빛 세로 막대) + 왼쪽 세로 메뉴, 오른쪽 아래 큰 주요 버튼(메인 메뉴는 그 위에 최근 저장 정보 판), 오른쪽 아래 구석 버전
// 디자인(2026-11-05, 사용자 확정 '더러운 강판'): 3D 배경을 비네트와 왼쪽 그러데이션으로만 누르고, 버튼은 흙먼지·긁힘이 앉은 어두운 강판 위에
// 칠이 군데군데 벗겨진 가는 테두리와 오른쪽 끝 붉은 막대를 둔다. 마우스를 올리면 판이 밝아지고 막대가 빛난다. 일시정지는 멈춘 화면을 흐리게 깐다
public partial class UIManager
{
    const string GameTitle = "BUNKER LAB"; // 메인 메뉴 제목은 영문 (사용자 12-03. 전에는 '벙커랩')
    const string GameSubtitle = "NUCLEAR   SURVIVAL";
    const float MenuColumnWidth = 640; // (옛 유리 기둥 폭, FitMenuGlass가 쓴다)
    // 메뉴 판: 왼쪽 여백, 판 크기. 포인트 색은 핏빛 붉은색(제목 막대·버튼 끝 막대), 글자 강조는 호박색 그대로
    const float MenuLeft = 96, SlabW = 440, SlabH = 52;
    static readonly Color MenuRed = new Color(0.72f, 0.1f, 0.08f);
    static readonly Color PlateFill = new Color(0.075f, 0.075f, 0.08f, 0.92f);
    static readonly Color PlateHover = new Color(0.17f, 0.165f, 0.16f, 0.95f);
    static readonly Color InfoFill = new Color(0.3f, 0.28f, 0.18f, 0.82f);
    GameObject mainMenuRoot, pauseRoot;
    RawImage menuBlur, pauseBlur;
    UnityEngine.UI.Text pauseInfo;
    Button continueButton;
    // 오른쪽 아래 큰 주요 버튼(메인 메뉴: 저장이 있으면 이어하기, 없으면 새 게임)과 그 위의 흙색 정보 판(최근 저장, 저장이 있을 때만)
    UnityEngine.UI.Text primaryLabel, primaryNote, primaryInfoTitle;
    GameObject primaryInfo;
    int settingsTab;
    // 컨트롤 탭에서 새 키를 기다리는 동작 (없으면 null)
    GameAction? rebinding;
    public bool IsRebinding => rebinding.HasValue;

    public bool IsPaused { get; private set; }

    void BuildMenuLayers()
    {
        mainMenuRoot = BuildMainMenu();
        mainMenuRoot.SetActive(false);
        pauseRoot = BuildPauseMenu();
        pauseRoot.SetActive(false);
    }

    GameObject BuildMainMenu()
    {
        var m = NewRect("MainMenu", root);
        Stretch(m);
        MenuBackdrop(m, 0.7f);
        TitleBlock(m, GameTitle, GameSubtitle, 92, -96);

        float y = -318, step = SlabH + 10;
        MenuButton(m, "새 게임", "NEW GAME", new Vector2(MenuLeft, y), ConfirmNewGame);
        continueButton = MenuButton(m, "이어하기", "CONTINUE", new Vector2(MenuLeft, y -= step), () => OpenSlots(false), true, "");
        MenuButton(m, "설정", "SETTINGS", new Vector2(MenuLeft, y -= step), () => OpenSettings());
        MenuButton(m, "조작법", "CONTROLS", new Vector2(MenuLeft, y -= step), OpenControls);
        MenuButton(m, "제작진", "CREDITS", new Vector2(MenuLeft, y -= step), OpenCredits);
        MenuButton(m, "패치노트", "PATCH NOTES", new Vector2(MenuLeft, y -= step), OpenPatchNotes);
        MenuButton(m, "게임 종료", "QUIT", new Vector2(MenuLeft, y -= step + 14), () => GameManager.Instance.QuitGame());

        // 오른쪽 아래 큰 주요 버튼: 저장이 있으면 이어하기, 없으면 새 게임 (RefreshContinueButton이 글과 정보 판을 맞춘다)
        PrimaryButton(m, "새 게임", () => { if (SaveSystem.LatestSlot > 0) OpenSlots(false); else ConfirmNewGame(); }, out primaryLabel, out primaryNote, true);

        var credit = NewText(m, "Team_31   ·   Made with Unity 6", 15, TextAnchor.LowerLeft, new Color(1, 1, 1, 0.35f));
        Place(credit.rectTransform, new Vector2(0, 0), new Vector2(MenuLeft + 4, 26), new Vector2(500, 24));
        return m.gameObject;
    }

    GameObject BuildPauseMenu()
    {
        var p = NewRect("PauseMenu", root);
        Stretch(p);
        // 멈춘 게임 화면을 흐리게 깔고(막이 뒤 화면 클릭도 막는다) 어둡게 누른다
        pauseBlur = BlurBackdrop(p, new Color(0.02f, 0.022f, 0.026f, 0.4f));
        pauseBlur.enabled = false;
        MenuBackdrop(p, 0.5f);
        TitleBlock(p, "일시정지", "PAUSED", 64, -120);
        // 턴·장소 줄은 제목 묶음의 가로선 아래에 (부제·선과 겹치지 않게)
        pauseInfo = NewText(p, "", 18, TextAnchor.UpperLeft, Dim);
        Place(pauseInfo.rectTransform, new Vector2(0, 1), new Vector2(MenuLeft + 4, -256), new Vector2(480, 30));

        float y = -308, step = SlabH + 10;
        MenuButton(p, "설정", "SETTINGS", new Vector2(MenuLeft, y), () => OpenSettings());
        MenuButton(p, "조작법", "CONTROLS", new Vector2(MenuLeft, y -= step), OpenControls);
        MenuButton(p, "메인 메뉴로", "MAIN MENU", new Vector2(MenuLeft, y -= step), () => ConfirmLeaveExpedition("메인 메뉴로", () => GameManager.Instance.GoToMainMenu()));
        MenuButton(p, "게임 종료", "QUIT", new Vector2(MenuLeft, y -= step + 14), () => ConfirmLeaveExpedition("게임 종료", () => GameManager.Instance.QuitGame()));

        // 오른쪽 아래 큰 '계속하기'. 왼쪽 아래에는 Tip 스위치와 Esc 안내
        PrimaryButton(p, "계속하기", () => SetPaused(false), out _, out _);
        BuildTipSwitch(p, new Vector2(MenuLeft + 4, 70));
        // 한글이 든 줄은 프리텐다드로 (모노 글꼴에는 한글이 없어 PC마다 다른 OS 글꼴로 그려졌다), 15px·흐림 0.35 → 16px·0.7 (2026-11-19)
        var hint = NewText(p, "ESC   계속하기", 16, TextAnchor.LowerLeft, new Color(1, 1, 1, 0.7f), FontSemiBold);
        Place(hint.rectTransform, new Vector2(0, 0), new Vector2(MenuLeft + 4, 26), new Vector2(460, 24));
        return p.gameObject;
    }

    // 메뉴 뒤 배경: 화면 가장자리 비네트 + 왼쪽에서 오른쪽으로 옅어지는 어두운 막 (3D 배경이 오른쪽에 비친다)
    static void MenuBackdrop(RectTransform parent, float strength)
    {
        var vig = NewRect("Vignette", parent).gameObject.AddComponent<Image>();
        Stretch(vig.rectTransform);
        vig.sprite = UIStyle.Vignette;
        vig.color = new Color(0, 0, 0, 0.75f * strength);
        vig.raycastTarget = false;
        var shade = NewRect("Shade", parent).gameObject.AddComponent<Image>();
        shade.sprite = UIStyle.HorizontalFade;
        shade.color = new Color(0, 0, 0, strength);
        shade.raycastTarget = false;
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = new Vector2(0.6f, 1);
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
        // 메뉴 줄 뒤: 장미색 얼룩 위에 큰 먹 그늘 (테두리 없는 메뉴 글이 바탕에 묻히지 않게, UI 개편 3)
        float k = strength / 0.7f;
        Stain(parent, "MenuRose", new Vector2(0, 1), new Vector2(MenuLeft - 40, -300), new Vector2(720, 520), WithA(RoseInk, 0.11f * k));
        Stain(parent, "MenuInk", new Vector2(0, 1), new Vector2(MenuLeft - 150, -170), new Vector2(880, 760), new Color(0, 0, 0, 0.55f * k));
    }

    // 제목 묶음 (UI 개편 3): 큰 제목 뒤 장미색 번짐 + 붉게 번지는 그림자, 작은 영문 부제, 붓으로 그은 가는 선.
    // (전에는 왼쪽 핏빛 세로 막대 + 1px 선)
    static void TitleBlock(RectTransform parent, string title, string subtitle, int size, float top)
    {
        var t = NewText(parent, title, size, TextAnchor.LowerLeft, Text, FontTitle);
        // 제목 뒤 장미색 번짐: 제목 글 너비에 맞춘다 (영문 'BUNKER LAB'은 한글 '일시정지'보다 길다). 글보다 먼저 그려지게 앞으로 옮긴다
        var stain = Stain(parent, "TitleRose", new Vector2(0, 1), new Vector2(MenuLeft - 20, top + size * 0.05f), new Vector2(t.preferredWidth * 1.15f + 60f, size * 1.25f), WithA(RoseInk, 0.13f));
        stain.transform.SetSiblingIndex(t.transform.GetSiblingIndex());
        var rose = t.gameObject.AddComponent<Shadow>(); // 붉게 번진 그림자
        rose.effectColor = new Color(0.47f, 0.05f, 0.12f, 0.6f);
        rose.effectDistance = new Vector2(3, -4);
        var dark = t.gameObject.AddComponent<Shadow>();
        dark.effectColor = new Color(0, 0, 0, 0.75f);
        dark.effectDistance = new Vector2(0, -2);
        Place(t.rectTransform, new Vector2(0, 1), new Vector2(MenuLeft + 6, top), new Vector2(620, size + 28));
        var sub = NewText(parent, subtitle, 17, TextAnchor.UpperLeft, PaleDim, FontMono);
        Place(sub.rectTransform, new Vector2(0, 1), new Vector2(MenuLeft + 10, top - size - 30), new Vector2(620, 26));
        var line = NewRect("Rule", parent);
        Place(line, new Vector2(0, 1), new Vector2(MenuLeft + 4, top - size - 58), new Vector2(SlabW, 7));
        var li = line.gameObject.AddComponent<Image>();
        li.sprite = UIStyle.Brush;
        li.type = Image.Type.Sliced;
        li.color = new Color(0.92f, 0.89f, 0.83f, 0.32f);
        li.raycastTarget = false;
    }

    // ---------- Tip 스위치 (일시정지 메뉴): 'Tip' 글자 옆의 좌우 알약 스위치 ----------

    RectTransform tipKnob;
    Image tipTrack, tipKnobImg;
    UnityEngine.UI.Text tipState;
    const float TipSwitchW = 62, TipSwitchH = 30, TipKnob = 24;

    void BuildTipSwitch(Transform parent, Vector2 pos)
    {
        var row = NewRect("TipRow", parent);
        Place(row, new Vector2(0, 0), pos, new Vector2(460, 34));

        var label = NewText(row, "Tip", 24, TextAnchor.MiddleLeft, Text, FontTitle);
        Place(label.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(56, 34));
        label.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);

        // 알약 모양 홈 + 테두리 + 둥근 손잡이. 켜지면 홈이 메뉴의 핏빛 붉은색이 되고 손잡이가 오른쪽으로 간다
        var sw = NewRect("Switch", row);
        Place(sw, new Vector2(0, 0.5f), new Vector2(56, 0), new Vector2(TipSwitchW, TipSwitchH));
        tipTrack = sw.gameObject.AddComponent<Image>();
        tipTrack.sprite = UIStyle.Capsule;
        tipTrack.type = Image.Type.Sliced;
        tipTrack.pixelsPerUnitMultiplier = 32f / TipSwitchH; // 알약 양 끝이 정확한 반원 (작은 사각형 그림을 늘리면 흐리고 끝이 잘려 보였다)
        // (알약 테두리는 뺐다 — UI 개편 3)
        tipKnob = NewRect("Knob", sw);
        tipKnob.anchorMin = tipKnob.anchorMax = new Vector2(0, 0.5f);
        tipKnob.pivot = new Vector2(0.5f, 0.5f);
        tipKnob.sizeDelta = new Vector2(TipKnob, TipKnob);
        tipKnobImg = tipKnob.gameObject.AddComponent<Image>();
        tipKnobImg.sprite = UIStyle.Dot;
        tipKnobImg.raycastTarget = false;
        var knobRing = NewRect("Ring", tipKnob).gameObject.AddComponent<Image>(); // 손잡이 가장자리를 또렷하게
        Stretch(knobRing.rectTransform);
        knobRing.sprite = UIStyle.Ring;
        knobRing.color = new Color(0, 0, 0, 0.35f);
        knobRing.raycastTarget = false;
        tipKnob.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);

        var b = sw.gameObject.AddComponent<Button>();
        b.targetGraphic = tipTrack;
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() =>
        {
            GameSettings.Tips = !GameSettings.Tips;
            GameSettings.Save();
            ProceduralAudio.Play2D(ProceduralAudio.Click(), 0.45f, GameSettings.Tips ? 1.15f : 0.85f, SoundCategory.UI);
            UpdateTipSwitch(false);
        });
        UIPress.Attach(b, 1.04f);

        tipState = NewText(row, "", 16, TextAnchor.MiddleLeft, Dim);
        Place(tipState.rectTransform, new Vector2(0, 0.5f), new Vector2(56 + TipSwitchW + 12, 0), new Vector2(336, 34));
        UpdateTipSwitch(true);
    }

    // 스위치 색·글을 설정값에 맞춘다. 손잡이는 UpdateTipKnob에서 미끄러져 간다
    void UpdateTipSwitch(bool instant)
    {
        if (tipKnob == null) return;
        bool on = GameSettings.Tips;
        // 켜지면 핏빛 붉은색, 꺼지면 어두운 강판색 (2026-11-05 저녁: 호박색에서 메인 메뉴 팔레트로)
        tipTrack.color = on ? new Color(0.58f, 0.1f, 0.17f, 0.96f) : new Color(0.1f, 0.1f, 0.105f, 0.96f); // 켜짐: 장미색 (UI 개편 3)
        tipKnobImg.color = on ? Pale : new Color(0.5f, 0.49f, 0.46f);
        tipState.text = on ? "켜짐  ·  할 일 · 나침반 · 대상 불빛 · 힌트 · 조작키" : "꺼짐  ·  안내 없이 플레이";
        if (instant) tipKnob.anchoredPosition = new Vector2(TipKnobX(on), 0);
    }

    static float TipKnobX(bool on) => on ? TipSwitchW - TipKnob / 2f - 3f : TipKnob / 2f + 3f;

    void UpdateTipKnob()
    {
        if (tipKnob == null || pauseRoot == null || !pauseRoot.activeSelf) return;
        tipKnob.anchoredPosition = new Vector2(Mathf.Lerp(tipKnob.anchoredPosition.x, TipKnobX(GameSettings.Tips), Time.unscaledDeltaTime * 18f), 0);
    }

    // (옛 유리 기둥은 쓰지 않는다. 메인 메뉴 블러도 없으므로 FitMenuGlass는 바로 돌아간다)
    void FitMenuGlass()
    {
        if (menuBlur == null) return;
        float w = root.rect.width;
        if (w > 0) menuBlur.uvRect = new Rect(0, 0, Mathf.Clamp01(MenuColumnWidth / w), 1);
    }

    // ---------- 더러운 강판 ----------

    // 더러운 강판 꾸밈: 흙먼지(타일) → 긁힘·먼지 → 가장자리 그늘 → 군데군데 칠이 벗겨진 가는 테두리("WornFrame", 돌려준다. 호버가 색을 바꾼다).
    // tile < 1이면 흙먼지·긁힘 무늬가 커져 큰 판(창)에서 되풀이가 눈에 띄지 않는다
    static Image DirtyPlate(RectTransform rt, float dirt = 1f, float tile = 1f)
    {
        var dust = NewRect("Dust", rt).gameObject.AddComponent<Image>();
        Stretch(dust.rectTransform);
        dust.sprite = UIStyle.Dust;
        dust.type = Image.Type.Tiled;
        dust.pixelsPerUnitMultiplier = tile;
        dust.color = new Color(0.45f, 0.36f, 0.22f, 0.28f * dirt);
        dust.raycastTarget = false;
        var grime = NewRect("Grime", rt).gameObject.AddComponent<Image>();
        Stretch(grime.rectTransform);
        grime.sprite = UIStyle.Grime;
        grime.type = Image.Type.Tiled;
        grime.pixelsPerUnitMultiplier = tile;
        grime.color = new Color(1, 1, 1, 0.35f * dirt);
        grime.raycastTarget = false;
        var shade = NewRect("Shade", rt).gameObject.AddComponent<Image>();
        Stretch(shade.rectTransform);
        shade.sprite = UIStyle.Vignette;
        shade.color = new Color(0, 0, 0, 0.45f);
        shade.raycastTarget = false;
        var frame = NewRect("WornFrame", rt).gameObject.AddComponent<Image>();
        Stretch(frame.rectTransform);
        frame.sprite = UIStyle.WornFrame;
        frame.type = Image.Type.Tiled;
        frame.color = new Color(1, 1, 1, 0.3f);
        frame.raycastTarget = false;
        return frame;
    }

    // 오른쪽 끝의 붉은 막대와 그 빛 (빛을 돌려준다. 호버가 알파를 올린다)
    static Image RedBar(RectTransform rt, float inset, Vector2 size, float glowSize, float glowAlpha)
    {
        var glow = NewRect("RedGlow", rt).gameObject.AddComponent<Image>();
        Place(glow.rectTransform, new Vector2(1, 0.5f), new Vector2(-inset, 0), new Vector2(glowSize, glowSize));
        glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        glow.sprite = UIStyle.Glow;
        glow.color = new Color(MenuRed.r, MenuRed.g, MenuRed.b, glowAlpha);
        glow.raycastTarget = false;
        var bar = NewRect("RedBar", rt).gameObject.AddComponent<Image>();
        Place(bar.rectTransform, new Vector2(1, 0.5f), new Vector2(-inset, 0), size);
        bar.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        bar.color = MenuRed;
        bar.raycastTarget = false;
        return glow;
    }

    // 창 제목 왼쪽 표식 (일반 창·패치노트·소지품·제작대·트럭): 장미색 네 갈래 별 (UI 개편 3. 전에는 핏빛 세로 막대). pos = 옛 막대의 왼쪽 위
    static void RedTitleBar(RectTransform parent, Vector2 pos, float height)
    {
        var mark = NewRect("TitleMark", parent);
        Place(mark, new Vector2(0, 1), new Vector2(pos.x - 14, pos.y - height / 2f + 11), new Vector2(22, 22));
        var img = mark.gameObject.AddComponent<Image>();
        img.sprite = UIStyle.Sparkle;
        img.color = RosePoint;
        img.raycastTarget = false;
    }

    // 작은 강판 버튼 (창 '닫기', 컷씬 '다음', 끝 화면 '메인 메뉴로'): 더러운 강판 + 오른쪽 끝 붉은 막대, 왼쪽 이름(제목 글꼴) + 오른쪽 영문 꼬리표(모노).
    // 크기·자리는 부르는 쪽이 Place로 정한다. 자식 "RedGlow"는 다른 코드가 깜빡이게 쓸 수 있다 (컷씬 '다음')
    // (UI 개편 3) 판·테두리·붉은 막대 대신 붓 자국: 아래부터 장미색 번짐("RedGlow" — 컷씬 '다음'이 숨 쉬듯 빛나게 쓴다) → 어두운 붓 자국 →
    // 마우스를 올리면 밝은 붓 자국이 깔리고 글자가 어두워진다. barHeight는 옛 붉은 막대 높이라 쓰지 않는다
    Button PlateButton(Transform parent, string label, string tag, Action onClick, int fontSize = 20, float barHeight = 22f)
    {
        var rt = NewRect("PlateButton", parent);
        var area = ClickArea(rt);
        var rose = BrushLayer(rt, "RedGlow", new Vector4(6, 4, 10, 4), WithA(RoseInk, 0f), new Vector2(5, -4));
        BrushLayer(rt, "Brush", new Vector4(6, 4, 10, 4), BrushDark, default(Vector2), true);
        var light = BrushLayer(rt, "BrushLight", new Vector4(6, 4, 10, 4), WithA(BrushLight, 0f), default(Vector2), true);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = area;
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => onClick());
        UIPress.Attach(b, 1.02f);
        BrushPressFlash(b);
        bool hasTag = !string.IsNullOrEmpty(tag);
        var t = NewText(rt, label, fontSize, hasTag ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, Text, FontTitle);
        Stretch(t.rectTransform, 16, 0);
        t.rectTransform.offsetMax = new Vector2(-22, 0);
        t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
        var hover = rt.gameObject.AddComponent<UIHover>();
        hover.Gate = b;
        hover.Add(light, WithA(BrushLight, 0f), BrushLight)
             .Add(rose, WithA(RoseInk, 0f), WithA(RoseInk, 0.8f))
             .Add(t, Text, LabelOnLight);
        if (hasTag)
        {
            var tg = NewText(rt, tag, 11, TextAnchor.MiddleRight, PaleDim, FontMono);
            Stretch(tg.rectTransform, 16, 0);
            tg.rectTransform.offsetMax = new Vector2(-22, 0);
            hover.Add(tg, PaleDim, RoseTagOnLight);
        }
        return b;
    }

    // 메뉴 버튼: 더러운 강판 위에 한글 이름(왼쪽)과 영문 꼬리표(오른쪽), 오른쪽 끝 붉은 막대.
    // 마우스를 올리면 판이 밝아지고 테두리가 또렷해지며 막대가 붉게 빛난다. note가 null이 아니면 꼬리표 자리에 설명 줄(이어하기의 최근 저장)을 둔다
    // (UI 개편 3, 시안 A) 판·테두리·붉은 막대 없이 글자만. 마우스를 올리면 밝은 붓 자국이 깔리고 그 밑으로 장미색이 배어 나오며 글자가 어두워진다
    Button MenuButton(Transform parent, string label, string tag, Vector2 pos, Action onClick, bool interactable = true, string note = null)
    {
        var rt = NewRect("MenuButton", parent);
        Place(rt, new Vector2(0, 1), pos, new Vector2(SlabW, SlabH));
        var area = ClickArea(rt); // 누름을 받는 투명 바탕
        var rose = BrushLayer(rt, "Rose", new Vector4(18, 10, 34, 10), WithA(RoseInk, 0f), new Vector2(6, -5));
        var light = BrushLayer(rt, "Brush", new Vector4(14, 10, 30, 10), WithA(BrushLight, 0f), default(Vector2), true);

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = area;
        b.transition = Selectable.Transition.None; // 색은 UIHover가 바꾼다
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.interactable = interactable;
        if (onClick != null) b.onClick.AddListener(() => onClick());
        UIPress.Attach(b, 1.01f);
        BrushPressFlash(b);

        var t = NewText(rt, label, 28, TextAnchor.MiddleLeft, Text, FontTitle);
        Stretch(t.rectTransform, 22, 0);
        rt.gameObject.AddComponent<UIHoverBold>().Set(t, b); // 밝은 붓이 깔릴 때만 굵게
        t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.55f);
        var tg = NewText(rt, tag, 13, TextAnchor.MiddleRight, PaleDim, FontMono);
        Stretch(tg.rectTransform, 30, 0);
        UnityEngine.UI.Text nt = null;
        if (note != null)
        {
            tg.text = "";
            nt = NewText(rt, note, 14, TextAnchor.MiddleRight, PaleDim);
            nt.name = "Note";
            Stretch(nt.rectTransform, 30, 0);
        }

        var hover = rt.gameObject.AddComponent<UIHover>();
        hover.Gate = b;
        hover.Add(light, WithA(BrushLight, 0f), BrushLight)       // 0 밝은 붓 자국
             .Add(rose, WithA(RoseInk, 0f), WithA(RoseInk, 0.78f)) // 1 장미색 번짐
             .Add(t, Text, LabelOnLight)                           // 2 이름
             .Add(tg, PaleDim, RoseTagOnLight);                    // 3 꼬리표
        if (nt != null) hover.Add(nt, PaleDim, NoteOnLight);       // 4 설명 줄
        hover.Move = t.rectTransform;
        hover.MoveFrom = Vector2.zero;
        hover.MoveTo = new Vector2(6, 0);
        SetMenuButtonColors(hover, interactable);
        return b;
    }

    // 메뉴 버튼의 글자 색 (누를 수 있을 때 / 없을 때). UIHover 항목 순서: 0 밝은 붓, 1 장미색 번짐, 2 이름, 3 꼬리표, 4 설명
    static void SetMenuButtonColors(UIHover hover, bool on)
    {
        var off = new Color(1, 1, 1, 0.3f);
        hover.SetColors(2, on ? Text : off, on ? LabelOnLight : off);
        hover.SetColors(3, on ? PaleDim : off, on ? RoseTagOnLight : off);
        hover.SetColors(4, on ? PaleDim : off, on ? NoteOnLight : off);
    }

    // 오른쪽 아래 큰 주요 버튼: 더러운 강판 + 오른쪽 끝 붉은 막대, 이름은 막대 옆에 오른쪽 정렬.
    // info면 위에 흙색 정보 판(최근 저장: 제목 + noteText)을 붙인다 — RefreshContinueButton이 글을 채우고 저장이 없으면 감춘다
    Button PrimaryButton(RectTransform parent, string label, Action onClick, out UnityEngine.UI.Text labelText, out UnityEngine.UI.Text noteText, bool info = false)
    {
        // (UI 개편 3) 판·붉은 막대 없이 큰 글자 + 옅은 장미색 번짐 + 장미색 붓 밑줄. 마우스를 올리면 메뉴 줄처럼 밝은 붓 자국이 깔린다.
        // 위의 '최근 저장'도 판 없이 오른쪽 정렬 글 두 줄
        var rt = NewRect("PrimaryButton", parent);
        Place(rt, new Vector2(1, 0), new Vector2(-56, 68), new Vector2(380, 72));
        var area = ClickArea(rt);
        Stain(rt, "RoseStain", new Vector2(1, 0.5f), new Vector2(10, 0), new Vector2(330, 96), WithA(RoseInk, 0.2f));
        var rose = BrushLayer(rt, "Rose", new Vector4(-90, 6, 14, 6), WithA(RoseInk, 0f), new Vector2(6, -5));
        var light = BrushLayer(rt, "Brush", new Vector4(-90, 6, 10, 6), WithA(BrushLight, 0f), default(Vector2), true);
        var under = NewRect("Underline", rt);
        Place(under, new Vector2(1, 0), new Vector2(-24, 2), new Vector2(250, 7));
        var ui = under.gameObject.AddComponent<Image>();
        ui.sprite = UIStyle.Brush;
        ui.type = Image.Type.Sliced;
        ui.color = WithA(RosePoint, 0.85f);
        ui.raycastTarget = false;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = area;
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => onClick());
        UIPress.Attach(b, 1.03f);
        BrushPressFlash(b);

        labelText = NewText(rt, label, 40, TextAnchor.MiddleRight, Text, FontTitle);
        rt.gameObject.AddComponent<UIHoverBold>().Set(labelText, b); // 밝은 붓이 깔릴 때만 굵게
        Stretch(labelText.rectTransform, 28, 0);
        labelText.rectTransform.offsetMax = new Vector2(-30, 0);
        var rs = labelText.gameObject.AddComponent<Shadow>();
        rs.effectColor = new Color(0.47f, 0.05f, 0.12f, 0.55f);
        rs.effectDistance = new Vector2(2, -3);
        labelText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);

        var hover = rt.gameObject.AddComponent<UIHover>();
        hover.Gate = b;
        hover.Add(light, WithA(BrushLight, 0f), BrushLight)
             .Add(rose, WithA(RoseInk, 0f), WithA(RoseInk, 0.8f))
             .Add(labelText, Text, LabelOnLight);

        noteText = null;
        if (info)
        {
            var panel = NewRect("Info", parent);
            Place(panel, new Vector2(1, 0), new Vector2(-56, 68 + 72 + 4), new Vector2(380, 56));
            primaryInfoTitle = NewText(panel, "최근 저장", 18, TextAnchor.UpperRight, new Color(Text.r, Text.g, Text.b, 0.85f), FontTitle);
            Place(primaryInfoTitle.rectTransform, new Vector2(1, 1), new Vector2(-30, -2), new Vector2(340, 24));
            // 'SLOT n · n일차 · 날짜'에 한글이 섞여 모노 글꼴 대신 프리텐다드 SemiBold (2026-11-19)
            noteText = NewText(panel, "", 16, TextAnchor.UpperRight, PaleDim, FontSemiBold);
            Place(noteText.rectTransform, new Vector2(1, 1), new Vector2(-30, -28), new Vector2(340, 22));
            noteText.horizontalOverflow = HorizontalWrapMode.Overflow;
            primaryInfo = panel.gameObject;
        }
        return b;
    }

    // 메뉴 층을 다시 만든다 (설정 변경·디자인 손질용). 그리는 순서(창보다 아래)는 그대로 두고, 열려 있던 메인 메뉴는 다시 연다
    public void RebuildMenus()
    {
        bool menuOn = mainMenuRoot != null && mainMenuRoot.activeSelf;
        if (IsPaused) SetPaused(false);
        int mi = mainMenuRoot != null ? mainMenuRoot.transform.GetSiblingIndex() : -1;
        int pi = pauseRoot != null ? pauseRoot.transform.GetSiblingIndex() : -1;
        if (mainMenuRoot != null) DestroyImmediate(mainMenuRoot);
        if (pauseRoot != null) DestroyImmediate(pauseRoot);
        primaryInfo = null;
        primaryInfoTitle = primaryLabel = primaryNote = null;
        BuildMenuLayers();
        if (mi >= 0) mainMenuRoot.transform.SetSiblingIndex(mi);
        if (pi >= 0) pauseRoot.transform.SetSiblingIndex(pi);
        if (menuOn) ShowMainMenu();
    }

    public void ShowMainMenu()
    {
        mainMenuRoot.SetActive(true);
        RefreshContinueButton();
        ClosePanel();
        RefreshGlass();
    }

    void ConfirmNewGame() => OpenSlots(true);

    // 저장 슬롯 고르기 (유리 카드 3장). 새 게임이면 빈 슬롯은 바로 시작하고 찬 슬롯은 덮어쓸지 묻는다. 이어하기면 불러오거나 지운다
    void OpenSlots(bool newGame)
    {
        OpenPanel(newGame ? "새 게임 · 저장 슬롯" : "이어하기 · 저장 슬롯", c =>
        {
            Line(c, newGame ? "새 게임을 저장할 슬롯을 고르세요." : "불러올 게임을 고르세요.", 22, Dim);
            int latest = SaveSystem.LatestSlot;
            for (int i = 1; i <= SaveSystem.SlotCount; i++)
            {
                int slot = i;
                bool exists = SaveSystem.Exists(slot);
                var data = exists ? SaveSystem.LoadData(slot) : null;
                bool readable = data != null;
                var card = SlotCard(c, slot, exists, data, slot == latest);
                if (newGame)
                {
                    var b = SlotButton(card, exists ? "덮어쓰기" : "시작", () => { if (exists) ConfirmOverwrite(slot); else GameManager.Instance.NewGame(slot); }, true, 150);
                    if (!exists) AccentButton(b);
                }
                else
                {
                    AccentButton(SlotButton(card, "불러오기", () => GameManager.Instance.ContinueGame(slot), readable, 150));
                    if (exists) SlotButton(card, "삭제", () => ConfirmDeleteSlot(slot), true, 110);
                }
            }
        });
    }

    // 저장 슬롯 카드: 왼쪽 큰 번호, 가운데 요약(턴·체력·저장 시각 또는 "비어 있음"), 오른쪽 버튼 (SlotButton으로 붙인다)
    RectTransform SlotCard(RectTransform parent, int slot, bool exists, SaveData data, bool latest)
    {
        var card = Row(parent);
        var h = card.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(16, 18, 12, 12);
        h.spacing = 18;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childForceExpandHeight = false;
        var le = card.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 112;

        var c = exists ? Pale : Dim;
        var badge = Box(card, "Number", new Color(c.r, c.g, c.b, exists ? 0.14f : 0.05f), new Color(c.r, c.g, c.b, exists ? 0.6f : 0.22f));
        badge.GetComponent<Image>().raycastTarget = false;
        var badgeFrame = badge.Find("Frame");
        if (badgeFrame != null) badgeFrame.gameObject.SetActive(false); // 테두리 없이 (UI 개편 3)
        var ble = badge.gameObject.AddComponent<LayoutElement>();
        ble.minWidth = ble.preferredWidth = 80;
        ble.minHeight = ble.preferredHeight = 80;
        var num = NewText(badge, slot.ToString(), 40, TextAnchor.MiddleCenter, c, FontBold);
        Stretch(num.rectTransform);

        var info = NewRect("Info", card);
        var vl = info.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 2;
        vl.childAlignment = TextAnchor.MiddleLeft;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        var ile = info.gameObject.AddComponent<LayoutElement>();
        ile.flexibleWidth = 1;
        ile.minHeight = ile.preferredHeight = 86;

        string head = $"슬롯 {slot}" + (exists && latest ? "   <size=16><color=#d85a4a>· 최근 저장</color></size>" : "");
        SlotText(info, head, 26, exists ? Text : Dim, FontSemiBold);
        if (!exists) SlotText(info, "비어 있음", 20, Dim, null);
        else if (data == null) SlotText(info, "저장 파일이 손상됨", 20, Danger, null);
        else
        {
            SlotText(info, $"{data.Day}일차 / {GameState.MaxTurns}일   ·   체력 {Mathf.CeilToInt(data.health)}", 20, Text, null);
            SlotText(info, data.savedAt + (string.IsNullOrEmpty(data.gameVersion) ? "" : $"   ·   Ver {data.gameVersion}"), 17, Dim, null);
        }
        return card;
    }

    static void SlotText(RectTransform parent, string text, int size, Color color, Font font)
    {
        var t = NewText(parent, text, size, TextAnchor.MiddleLeft, color, font);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.gameObject.AddComponent<LayoutElement>().minHeight = size + 8;
    }

    Button SlotButton(RectTransform card, string label, Action onClick, bool interactable, float width)
    {
        var b = RowButton(card, label, onClick, interactable, width);
        var le = b.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 54;
        return b;
    }

    void ConfirmOverwrite(int slot)
    {
        OpenPanel("새 게임", c =>
        {
            Line(c, $"슬롯 {slot}의 저장된 게임({SaveSystem.Summary(slot)})이 지워집니다.\n처음부터 새로 시작할까요?", 26);
            Line(c, "");
            var row = Row(c, false);
            DangerButton(RowButton(row, "새로 시작", () => GameManager.Instance.NewGame(slot), true, 260));
            RowButton(row, "취소", () => OpenSlots(true), true, 200);
        });
    }

    void ConfirmDeleteSlot(int slot)
    {
        OpenPanel("저장 삭제", c =>
        {
            Line(c, $"슬롯 {slot}의 저장된 게임({SaveSystem.Summary(slot)})을 지울까요?\n지운 게임은 되돌릴 수 없습니다.", 26);
            Line(c, "");
            var row = Row(c, false);
            DangerButton(RowButton(row, "지우기", () => { SaveSystem.Delete(slot); RefreshContinueButton(); if (SaveSystem.AnyExists) OpenSlots(false); else ClosePanel(); }, true, 220));
            RowButton(row, "취소", () => OpenSlots(false), true, 200);
        });
    }

    // 탐험 도중 나가면 이어하기 때 가져간 물건을 잃는다는 것을 알린다 (방공호에서는 바로 나간다)
    void ConfirmLeaveExpedition(string title, Action leave)
    {
        if (GameManager.Instance.InShelter)
        {
            leave();
            return;
        }
        OpenPanel(title, c =>
        {
            Line(c, "탐험 도중에 나가면 진행 상황은 출발할 때로 돌아가고,\n이어할 때 가져간 물건을 모두 잃습니다.", 24);
            Line(c, "");
            var row = Row(c, false);
            DangerButton(RowButton(row, "나가기", () => { ClosePanel(); leave(); }, true, 220));
            RowButton(row, "취소", ClosePanel, true, 200);
        });
    }

    // 저장 파일이 있을 때만 '이어하기'를 누를 수 있고, 설명 줄에 턴과 저장 시각을 보여 준다. 오른쪽 아래 큰 버튼의 글과 정보 판도 맞춘다
    void RefreshContinueButton()
    {
        if (continueButton == null) return;
        int latest = SaveSystem.LatestSlot;
        bool has = latest > 0;
        continueButton.interactable = has;
        var note = continueButton.transform.Find("Note");
        if (note != null) note.GetComponent<UnityEngine.UI.Text>().text = has ? $"슬롯 {latest} · {SaveSystem.Summary(latest)}" : "저장된 게임 없음";
        var hover = continueButton.GetComponent<UIHover>();
        if (hover != null) SetMenuButtonColors(hover, has);
        if (primaryLabel != null) primaryLabel.text = has ? "이어하기" : "새 게임";
        if (primaryInfo != null) primaryInfo.SetActive(has);
        if (primaryNote != null) primaryNote.text = has ? $"SLOT {latest} · {SaveSystem.Summary(latest)}" : "";
    }

    public void HideMainMenu() => mainMenuRoot.SetActive(false);

    public void SetPaused(bool paused)
    {
        if (paused && (PlayerController.Instance == null || GameManager.Instance.IsGameOver)) paused = false;
        if (!paused && IsPanelOpen && IsPaused) ClosePanel();
        IsPaused = paused;
        pauseRoot.SetActive(paused);
        if (paused) RaisePauseLayer();
        Time.timeScale = paused ? 0f : 1f;
        AudioListener.pause = paused;
        if (!paused) return;

        // 지금 어디서 몇 턴째인지 제목 아래에 보여 주고, 멈춘 화면을 한 번 찍어 흐리게 깐다
        var gm = GameManager.Instance;
        var s = gm.State;
        pauseInfo.text = s == null ? "" : $"{s.Turn}일차 / {GameState.MaxTurns}일   ·   {(gm.InShelter ? "방공호" : (Destinations.Current ?? Destinations.Default).PauseLabel)}";
        UpdateTipSwitch(true);
        RefreshGlass();
    }

    // 일시정지 층을 맨 위로 (2026-11-06): 방공호 출입 연출의 레터박스 띠는 SetLetterbox가 맨 위로 올리므로, 그 뒤에 연 일시정지 창이
    // 위아래가 잘려 보였다. 일시정지에서 연 설정·조작법 창은 그 위에, 검은 페이드 막은 늘 맨 위에 둔다
    void RaisePauseLayer()
    {
        pauseRoot.transform.SetAsLastSibling();
        if (IsPanelOpen) panel.transform.SetAsLastSibling();
        if (fadeOverlay != null) fadeOverlay.transform.SetAsLastSibling();
    }

    // 일시정지가 열려 있는 동안 레터박스 띠가 다시 위로 올라오면(연출이 끝나며 SetLetterbox(false)) 또 올린다. UIManager.Update에서 매 프레임 부른다
    void KeepPauseOnTop()
    {
        if (!IsPaused || pauseRoot == null) return;
        int mine = pauseRoot.transform.GetSiblingIndex();
        bool below = (boxTop != null && mine < boxTop.GetSiblingIndex()) || (boxBottom != null && mine < boxBottom.GetSiblingIndex());
        if (below) RaisePauseLayer();
    }

    // ---------- 설정 ----------

    public void OpenSettings()
    {
        OpenPanel("설정", c =>
        {
            var tabs = Row(c, false);
            // 탭: 0 일반(마우스·조준점) · 1 그래픽 · 2 컨트롤(조작키) · 3 소리
            string[] names = { "일반", "그래픽", "컨트롤", "소리" };
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                var b = RowButton(tabs, names[i], () => { settingsTab = k; RefreshPanel(); }, true, 170);
                if (k == settingsTab) AccentButton(b);
            }
            Line(c, "", 8);

            if (settingsTab == 1)
            {
                // 그래픽 품질 = 아래 세부 항목을 한 번에 맞추는 묶음 (2026-11-22). 세부 항목을 따로 바꾸면 '사용자 지정'
                bool custom = GameSettings.Quality == GameSettings.CustomQuality;
                Choice(c, custom ? "그래픽 품질 (사용자 지정)" : "그래픽 품질", GameSettings.Level4Names, custom ? -1 : GameSettings.Quality, k => GameSettings.ApplyPreset(k));
                Selector(c, "렌더 해상도", $"{GameSettings.RenderScale * 100:0}%", d => GameSettings.RenderScale = Step(GameSettings.RenderScale, d * 0.1f, 0.5f, 1f));
                Selector(c, "밝기", $"{GameSettings.Brightness * 100:0}%", d => GameSettings.Brightness = Step(GameSettings.Brightness, d * 0.1f, 0.5f, 2f));
                Selector(c, "시야각 (FOV)", $"{GameSettings.Fov:0}", d => GameSettings.Fov = Mathf.Clamp(GameSettings.Fov + d * 5, 60, 100));
                int fps = GameSettings.FpsOptions[GameSettings.FpsIndex];
                Selector(c, "최대 FPS", fps == 0 ? "무제한" : fps.ToString(), d => GameSettings.FpsIndex = (GameSettings.FpsIndex + d + GameSettings.FpsOptions.Length) % GameSettings.FpsOptions.Length);
                Selector(c, "화면 모드", GameSettings.Fullscreen ? "전체 화면" : "창 모드", d => GameSettings.Fullscreen = !GameSettings.Fullscreen);
                OnOff(c, "FPS 표시", GameSettings.ShowFps, v => GameSettings.ShowFps = v);

                Line(c, "", 6);
                Line(c, "세부 그래픽", 22, Pale);
                Choice(c, "물질 품질", GameSettings.Level3Names, GameSettings.MaterialQ, k => { GameSettings.MaterialQ = k; GameSettings.MarkCustom(); });
                Choice(c, "텍스처 품질", GameSettings.Level4Names, GameSettings.TextureQ, k => { GameSettings.TextureQ = k; GameSettings.MarkCustom(); });
                Choice(c, "세부 묘사 품질", GameSettings.Level4Names, GameSettings.DetailQ, k => { GameSettings.DetailQ = k; GameSettings.MarkCustom(); });
                Choice(c, "UI 품질", GameSettings.Level3Names, GameSettings.UiQ, k => { GameSettings.UiQ = k; GameSettings.MarkCustom(); });
                OnOff(c, "비네트 효과", GameSettings.Vignette, v => { GameSettings.Vignette = v; GameSettings.MarkCustom(); });
                OnOff(c, "수직 동기화", GameSettings.VSync, v => GameSettings.VSync = v);
                // 선명도 향상(실험) = STP가 켜져 있으면 안티 앨리어싱을 STP가 맡는다: 줄을 잠근다 (보이지 않는 값을 바꾸지 않게)
                Selector(c, "안티 앨리어싱", GameSettings.SharpenExp ? "STP (실험)" : GameSettings.AntiAliasNames[GameSettings.AntiAlias], d => { GameSettings.AntiAlias = Cycle(GameSettings.AntiAlias, d, GameSettings.AntiAliasNames.Length); GameSettings.MarkCustom(); }, !GameSettings.SharpenExp);
                Selector(c, "이방성 필터링", GameSettings.AnisoNames[GameSettings.Aniso], d => { GameSettings.Aniso = Cycle(GameSettings.Aniso, d, GameSettings.AnisoNames.Length); GameSettings.MarkCustom(); });
                OnOff(c, "블룸 효과", GameSettings.Bloom, v => { GameSettings.Bloom = v; GameSettings.MarkCustom(); });
                OnOff(c, "왜곡", GameSettings.Distortion, v => { GameSettings.Distortion = v; GameSettings.MarkCustom(); });
                OnOff(c, "필름 그레인", GameSettings.FilmGrain, v => { GameSettings.FilmGrain = v; GameSettings.MarkCustom(); });
                OnOff(c, "그림자 활성화", GameSettings.Shadows, v => { GameSettings.Shadows = v; GameSettings.MarkCustom(); });
                Line(c, "물질: 주변 그림자(중간부터)·전구 그림자(높음)·그림자 부드러움 / 텍스처: 낮음 1/4, 중간 1/2, 매우 높음은 고해상도", 16, Dim);
                Line(c, "세부 묘사: 그림자 거리·단계·해상도, 파티클 양, 먼 아파트 창틀(낮음은 판) / UI: 핫바 유리 흐림 / 왜곡: 색수차", 16, Dim);
                Line(c, "저사양 PC: 그래픽 품질 '낮음' + 렌더 해상도 70%를 권장합니다. (그림자·블룸·필름 효과를 끕니다)", 17, Dim);
            }
            else if (settingsTab == 3)
            {
                Selector(c, "전체 음량", $"{GameSettings.Volume * 100:0}%", d => GameSettings.Volume = Step(GameSettings.Volume, d * 0.1f, 0f, 1f));
                Line(c, "", 4);
                Selector(c, "환경음 (바람·비·기계·라디오)", $"{GameSettings.VolumeAmbient * 100:0}%", d => GameSettings.VolumeAmbient = Step(GameSettings.VolumeAmbient, d * 0.1f, 0f, 1f));
                Selector(c, "효과음 (발소리·타격·아이템·문)", $"{GameSettings.VolumeEffects * 100:0}%", d => GameSettings.VolumeEffects = Step(GameSettings.VolumeEffects, d * 0.1f, 0f, 1f));
                Selector(c, "적·동물 소리 (감염자·들개·약탈자)", $"{GameSettings.VolumeEnemy * 100:0}%", d => GameSettings.VolumeEnemy = Step(GameSettings.VolumeEnemy, d * 0.1f, 0f, 1f));
                Selector(c, "인터페이스 (버튼·창)", $"{GameSettings.VolumeUI * 100:0}%", d => GameSettings.VolumeUI = Step(GameSettings.VolumeUI, d * 0.1f, 0f, 1f));
                Line(c, "전체 음량은 모든 소리에, 나머지는 그 종류에만 곱해집니다.", 17, Dim);
            }
            else if (settingsTab == 2)
            {
                Line(c, "바꿀 동작의 키를 누른 뒤, 새로 쓸 키(또는 마우스 버튼)를 누르세요. Esc는 취소. 다른 동작과 겹치면 서로 바뀝니다.", 17, Dim);
                foreach (var action in KeyBindings.All)
                {
                    var a = action;
                    var keyLine = Row(c);
                    RowLabel(keyLine, KeyBindings.ActionName(a));
                    bool waiting = rebinding == a;
                    var kb = RowButton(keyLine, waiting ? "키를 누르세요..." : KeyBindings.Label(a), () => { rebinding = a; RefreshPanel(); }, true, 240);
                    if (waiting) AccentButton(kb);
                }
                Line(c, "", 6);
                var keyRow = Row(c, false);
                RowButton(keyRow, "조작키만 기본값으로", () => { KeyBindings.ResetAll(); rebinding = null; RefreshPanel(); }, true, 260);
            }
            else
            {
                Selector(c, "마우스 감도", $"{GameSettings.Sensitivity:0.0}", d => GameSettings.Sensitivity = Step(GameSettings.Sensitivity, d * 0.1f, 0.2f, 3f));
                OnOff(c, "마우스 Y축 반전", GameSettings.InvertY, v => GameSettings.InvertY = v);
                Selector(c, "조준점 모양", GameSettings.CrosshairStyleNames[GameSettings.CrosshairStyle], d => GameSettings.CrosshairStyle = Cycle(GameSettings.CrosshairStyle, d, GameSettings.CrosshairStyleNames.Length));
                Selector(c, "조준점 색", GameSettings.CrosshairColorNames[GameSettings.CrosshairColor], d => GameSettings.CrosshairColor = Cycle(GameSettings.CrosshairColor, d, GameSettings.CrosshairColors.Length));
                Selector(c, "조준점 크기", GameSettings.CrosshairSizeNames[GameSettings.CrosshairSize], d => GameSettings.CrosshairSize = Mathf.Clamp(GameSettings.CrosshairSize + d, 0, GameSettings.CrosshairSizeNames.Length - 1));
            }

            Line(c, "", 8);
            var row = Row(c, false);
            // Tip 스위치는 이 설정 창이 아니라 일시정지 화면에 있으므로 '기본값으로'가 건드리지 않는다 (2026-11-20.
            // 전에는 Tip이 켜지는데 일시정지의 스위치 글은 '꺼짐'으로 남았다). 스위치 표시도 다시 맞춘다
            RowButton(row, "기본값으로", () => { bool tips = GameSettings.Tips; GameSettings.ResetToDefault(); GameSettings.Tips = tips; GameSettings.Save(); rebinding = null; ApplyAllSettings(); RefreshPanel(); UpdateTipSwitch(true); }, true, 200);
        }, "settings", true, () => rebinding = null);
    }

    static float Step(float value, float delta, float min, float max) => Mathf.Clamp(Mathf.Round((value + delta) * 10f) / 10f, min, max);

    static int Cycle(int value, int delta, int count) => (value + delta + count) % count;

    void Selector(RectTransform c, string label, string value, Action<int> change, bool interactable = true)
    {
        var row = Row(c);
        RowLabel(row, label);
        RowButton(row, "<", () => { change(-1); ApplyAllSettings(); RefreshPanel(); }, interactable, 54);
        var v = NewText(row, value, 22, TextAnchor.MiddleCenter, interactable ? Pale : Dim, FontTitle);
        var le = v.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = 170;
        RowButton(row, ">", () => { change(1); ApplyAllSettings(); RefreshPanel(); }, interactable, 54);
    }

    // 고르는 줄: 이름 + 단계 버튼들 (고른 것은 강조). current가 -1이면 아무것도 강조하지 않는다 (그래픽 품질 '사용자 지정')
    void Choice(RectTransform c, string label, string[] names, int current, Action<int> pick)
    {
        var row = Row(c);
        RowLabel(row, label);
        float w = names.Length >= 4 ? 100 : names.Length == 3 ? 132 : 150;
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            var b = RowButton(row, names[i], () => { pick(k); ApplyAllSettings(); RefreshPanel(); }, true, w);
            if (k == current) AccentButton(b);
        }
    }

    void OnOff(RectTransform c, string label, bool value, Action<bool> set) =>
        Choice(c, label, new[] { "켜짐", "꺼짐" }, value ? 0 : 1, k => set(k == 0));

    static void ApplyAllSettings()
    {
        GameSettings.Save();
        GameSettings.ApplyGlobal();
        GameSettings.ApplyScene();
        if (GameManager.Instance != null && GameManager.Instance.UI != null) GameManager.Instance.UI.ApplyCrosshair();
    }

    public void OpenControls()
    {
        OpenPanel("조작법", c =>
        {
            string K(GameAction a) => KeyBindings.Label(a);
            string[,] keys =
            {
                { $"{K(GameAction.MoveForward)} {K(GameAction.MoveLeft)} {K(GameAction.MoveBack)} {K(GameAction.MoveRight)}", "이동" }, { "마우스", "시점 회전" },
                { K(GameAction.Run), "달리기 (소리가 커진다 · 짐이 무거우면 스테미너가 빨리 준다)" }, { K(GameAction.Jump), "점프" },
                { K(GameAction.Crouch), "앉기 (조용히 숨기 · 낮은 틈 지나가기)" },
                { K(GameAction.Interact), "줍기 · 문 열기 · 시설 사용" }, { K(GameAction.Flashlight), "손전등 켜기/끄기" }, { K(GameAction.Reload), "배터리 교체 (손전등이 다 됐을 때)" }, { "1 ~ 8 / 휠", "핫바 칸 선택" },
                { K(GameAction.UseItem), "선택한 아이템 사용 (먹기·치료)" }, { K(GameAction.DropItem), "선택한 아이템 버리기" },
                { K(GameAction.Attack), "공격 (무기를 들면 더 세다 · 새총은 돌을 쏜다 · 라이터는 불을 붙인다)" },
                { K(GameAction.Inventory), "소지품 열기 (아이템을 핫바로 끌어다 놓기)" }, { "Esc", "일시정지 · 창 닫기" },
            };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                var row = Row(c);
                KeyCap(row, keys[i, 0]);
                RowLabel(row, keys[i, 1]);
            }
        }, "controls");
    }

    // 키 이름을 작은 강판 키캡으로 보여 준다 (조작법 창): 어두운 강판 + 칠이 벗겨진 테두리, 종이색 글자
    static void KeyCap(RectTransform row, string key)
    {
        var cap = NewRect("Key", row);
        var img = cap.gameObject.AddComponent<Image>();
        img.sprite = UIStyle.Brush; // 테두리 없는 어두운 붓 자국 (UI 개편 3)
        img.type = Image.Type.Sliced;
        img.color = new Color(0.17f, 0.165f, 0.16f, 0.92f);
        img.raycastTarget = false;
        var le = cap.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = 190;
        var t = NewText(cap, key, 20, TextAnchor.MiddleCenter, Pale, FontTitle);
        Stretch(t.rectTransform, 8, 0);
    }

    public void OpenCredits()
    {
        OpenPanel("제작진", c =>
        {
            Line(c, "Team_31", 30, Pale);
            Line(c, "기획 · 개발 · 테스트: Team_31");
            Line(c, "");
            Line(c, "사용한 무료 에셋", 22, PaleDim);
            Line(c, "· 텍스처 · 3D 모델: Poly Haven (CC0)");
            Line(c, "· 감염자 목소리: ianzazz, Darsycho, saturn91 — OpenGameArt (CC0)");
            Line(c, "· 발소리: Fantozzi, qubodup, Kenney, Ali_6868 (CC0)");
            Line(c, "· 군화·보도·건물 안·방공호·물 발소리 (CC BY 3.0, 일부는 섞어 고침):");
            Line(c, "   'footstep-concrete' — swuing, 'Water Footsteps' — EminYILDIRIM");
            Line(c, "   (Freesound 원본, OpenGameArt 묶음)");
            Line(c, "· 폰트 (SIL OFL 1.1): Pretendard — 길형진, Do Hyeon — 우아한형제들,");
            Line(c, "   Nanum Myeongjo — NHN·산돌커뮤니케이션, Share Tech Mono — Carrois Apostrophe");
            Line(c, "· 나머지 효과음, 모델 대부분, UI 그림: 코드로 제작");
            Line(c, "· 엔진: Unity 6 (URP)");
            Line(c, "");
            Line(c, "전체 목록과 출처: github.com/sjlim123/UNIV_GAMEDEV 의 Credits 폴더", 22, PaleDim);
        }, "credits");
    }
}
