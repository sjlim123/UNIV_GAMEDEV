using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

// HUD 왼쪽 아래 상태 판(체력·갈증·배고픔·스테미너, 90% 크기)과 오른쪽 위 남은 시간 유리판, HUD 움직임.
// 시간 판은 뒤 화면을 흐려 비추는 어두운 유리(UIManager.HudGlass). 상태 판은 손전등 줄처럼 먹이 번진 자국 위에 놓인다 (2026-11-05 저녁).
// 상태 계기: 아이콘 + 크레파스로 그은 색 선(옛 막대의 1/3쯤 굵기, UIStyle.Crayon) + 옛 막대처럼 선을 나누는 10칸 눈금 자국 + 숫자(모노 글꼴). 빈 자리에는 옅은 밑선.
// 값이 줄면 깎인 만큼 종이색 선이 남았다가 따라 줄고, 오르면 반짝이며, 값이 낮아질수록 선·숫자가 서서히 붉어지고 25 언저리부터 아이콘 뒤가 붉게 고동친다. 맞으면 판이 흔들린다.
// 오른쪽 위 판(남은 시간·발전기 전력): 아이콘 + 머리글 + 큰 숫자 + 상태 판과 같은 크레파스 막대 + 아래 글. 막대 색은 값에 따라 그라데이션으로 섞인다
// (전력: 초록 → 호박 → 빨강, 남은 시간: 호박 → 주황 → 빨강). 1분 아래면 붉게 고동치고, 붉은 밤이면 막대가 붉게 차고 붉은 빛이 흐르며 경과 시간을 센다 (2026-12-11)
public partial class UIManager
{
    // 크레파스 막대 하나 (상태 판 네 줄과 오른쪽 위 판이 같이 쓴다). Icon·Halo·Value는 상태 판 줄에만 있다
    class StatBar
    {
        public RectTransform Fill, Chip;
        public Image FillImage, ChipImage, GuideImage, Icon, Halo;
        public UnityEngine.UI.Text Value;
        public Color Color, Tint; // Tint: 값에 따른 색을 시간에 따라 따라가는 지금 색 (FollowTint)
        public bool HasTint;
        public float Width = StatBarWidth;
        public float Shown = -1, ChipValue, ChipDelay, Glow;
        public int Number = int.MinValue;
    }

    // 계기 색 (크레파스): 체력은 붉은색, 갈증은 바랜 파랑, 배고픔은 구운 고기 같은 갈색, 스테미너는 노란색
    static readonly Color StatHealth = new Color(0.82f, 0.17f, 0.13f);
    static readonly Color StatThirst = new Color(0.42f, 0.62f, 0.86f);
    static readonly Color StatHunger = new Color(0.74f, 0.44f, 0.2f);
    static readonly Color StatStamina = new Color(0.88f, 0.7f, 0.2f);
    static readonly Color TileFill = new Color(0.07f, 0.065f, 0.06f, 0.9f);
    // 크레파스 선: 길이(값 100%), 선 그림의 높이(실제 선은 그 안의 8~10px, 사용자 요청으로 처음의 2배), 빈 자리의 옅은 밑선
    const float StatBarWidth = 250, StatStrokeH = 28, StatusScale = 0.9f;
    static readonly Color StatGuide = new Color(0.9f, 0.86f, 0.78f, 0.13f);

    // 오른쪽 위 막대의 값 → 색 (세 점 사이를 부드럽게 잇는다, Ramp3). 전력: 65% 위 초록, 35% 호박, 12% 아래 빨강. 남은 시간: 90% 위 호박, 40% 주황, 10% 아래 빨강
    static readonly Color PowerHigh = new Color(0.55f, 0.8f, 0.35f), PowerMid = new Color(0.92f, 0.66f, 0.26f), PowerLow = new Color(0.93f, 0.3f, 0.17f);
    static readonly Color TimeHigh = new Color(0.91f, 0.64f, 0.29f), TimeMid = new Color(0.95f, 0.45f, 0.18f), TimeLow = new Color(0.93f, 0.22f, 0.12f);
    // 붉은 밤 막대: 붉게 물든 화면 위에서도 읽히게 바탕보다 밝은 붉은색으로 고동치고, 그 위로 살구빛 빛이 흐른다
    static readonly Color RedNightDark = new Color(0.86f, 0.17f, 0.1f), RedNightBright = new Color(1f, 0.42f, 0.3f), RedNightSweep = new Color(1f, 0.84f, 0.58f);
    // 오른쪽 위 막대: 판 안쪽 너비(318 - 양쪽 14) 290px. 상태 판(90% 크기)과 같은 굵기로 보이게 0.9배로 줄인 줄 안에 322 길이로 긋는다
    const float TimeBarScale = StatusScale, TimeBarWidth = 290f / TimeBarScale, TimeSweepW = 80f;

    readonly StatBar[] statBars = new StatBar[4];
    RectTransform statusPanel, timePanel, hotbarTray, hotbarBar, toastRect;
    UnityEngine.UI.Text statusTag, timeLabel, timeValue, timeSub;
    Image timeIcon, timeFrame, timeSweep;
    StatBar timeBar;
    int timeMode = -1; // 0 방공호(전력), 1 탐험(남은 시간·붉은 밤). 바뀌면 막대를 새로 시작한다 (씬을 옮길 때 반짝이지 않게)
    float timeHurry, timeRed, timeOut; // 1분 아래·붉은 밤·정전의 무게 (0~1, 시간에 따라 서서히)
    float statusShake, hudIntro = 1f;
    string promptShown;

    void BuildStatusPanel(Transform h)
    {
        // 뒤에는 손전등·배터리 줄과 같은 먹 번진 자국 (뒤 화면을 흐려 비추는 유리) — 2026-11-05 저녁, 유리판에서 바꿈
        statusPanel = NewRect("Status", h);
        Place(statusPanel, new Vector2(0, 0), new Vector2(24, 24), new Vector2(376, 168));
        statusPanel.localScale = Vector3.one * StatusScale;
        var ink = NewRect("Ink", statusPanel).gameObject.AddComponent<Image>();
        Place(ink.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-4, -2), new Vector2(690, 340));
        ink.rectTransform.localRotation = Quaternion.Euler(0, 0, 2.5f);
        ink.sprite = UIStyle.InkWash;
        ink.material = GlassMaterial(); // (2026-11-06부터 null: 비추지 않는 보통 반투명 먹 자국)
        ink.color = new Color(0.08f, 0.08f, 0.09f, 0.62f);
        ink.raycastTarget = false;
        // 짐 경고: 판 바로 위에 작게
        statusTag = NewText(statusPanel, "", 16, TextAnchor.LowerLeft, Alert, FontSemiBold);
        Place(statusTag.rectTransform, new Vector2(0, 1), new Vector2(6, 4), new Vector2(370, 24));
        statusTag.rectTransform.pivot = new Vector2(0, 0);
        statusTag.rectTransform.anchoredPosition = new Vector2(6, 4);
        statusTag.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);

        statBars[0] = MakeStatBar(statusPanel, "heart", "체력", 0, StatHealth);
        statBars[1] = MakeStatBar(statusPanel, "bottle", "갈증", 1, StatThirst);
        statBars[2] = MakeStatBar(statusPanel, "meat", "배고픔", 2, StatHunger);
        statBars[3] = MakeStatBar(statusPanel, "bolt", "스테미너", 3, StatStamina);
        // 줄 사이의 얇은 가로 괘선: 세로로 훑을 때 어느 줄이 어느 계기인지 헷갈리지 않게 (종이 괘선처럼 옅게, 아이콘부터 숫자까지)
        for (int i = 1; i < 4; i++)
        {
            var rule = NewRect("Rule", statusPanel);
            rule.anchorMin = rule.anchorMax = new Vector2(0, 1);
            rule.pivot = new Vector2(0, 0.5f);
            rule.anchoredPosition = new Vector2(8, -26 - i * 36 + 18);
            rule.sizeDelta = new Vector2(358, 1);
            var ri = rule.gameObject.AddComponent<Image>();
            ri.color = new Color(Pale.r, Pale.g, Pale.b, 0.14f);
            ri.raycastTarget = false;
        }
    }

    // 줄 하나: [아이콘] 크레파스 선 (빈 자리엔 옅은 밑선, 깎인 자국은 종이색 선) 숫자. 아이콘 뒤의 붉은 빛은 25 아래일 때만 켜진다
    StatBar MakeStatBar(RectTransform parent, string icon, string label, int index, Color color)
    {
        float y = -26 - index * 36; // 줄 가운데 (판 위에서부터)
        var halo = NewRect(label + "Halo", parent);
        Place(halo, new Vector2(0, 1), new Vector2(23, y), new Vector2(48, 48));
        halo.pivot = new Vector2(0.5f, 0.5f);
        halo.anchoredPosition = new Vector2(23, y);
        var haloImg = halo.gameObject.AddComponent<Image>();
        haloImg.sprite = UIStyle.Glow;
        haloImg.color = Color.clear;
        haloImg.raycastTarget = false;
        // 아이콘: 한 가지 색 실루엣 (HudIcons, UI 개편 2). 보통은 회백색, 값이 낮아질수록 붉어지고 25 언저리부터 고동친다
        var ic = NewRect("Icon", parent);
        Place(ic, new Vector2(0, 1), new Vector2(23, y), new Vector2(26, 26));
        ic.pivot = new Vector2(0.5f, 0.5f);
        ic.anchoredPosition = new Vector2(23, y);
        var iconImg = ic.gameObject.AddComponent<Image>();
        iconImg.sprite = HudIcons.Get(icon);
        iconImg.color = HudIcons.Tint;
        iconImg.raycastTarget = false;

        var b = MakeCrayonBar(parent, label, 46, y, StatBarWidth, color);
        b.Halo = haloImg;
        b.Icon = iconImg;

        // 숫자 (모노 글꼴, 막대 끝 바로 옆에 왼쪽 정렬 — 막대 쪽으로 붙여 달라는 의견)
        b.Value = NewText(parent, "", 18, TextAnchor.MiddleLeft, Pale, FontMono);
        Place(b.Value.rectTransform, new Vector2(0, 1), new Vector2(304, y), new Vector2(62, 26));
        b.Value.rectTransform.pivot = new Vector2(0, 0.5f);
        b.Value.rectTransform.anchoredPosition = new Vector2(304, y);
        b.Value.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.75f);
        return b;
    }

    // 크레파스 막대 (x에서 시작, 길이 width, 줄 가운데 y): 옅은 밑선(전체 길이) → 깎인 자국(Chip, 종이색) → 색 선(Fill) → 10칸 눈금.
    // 선 셋은 같은 크레파스 그림이고 길이만 다르다. 상태 판 네 줄과 오른쪽 위 판이 같이 쓴다
    static StatBar MakeCrayonBar(RectTransform parent, string label, float x, float y, float width, Color color)
    {
        var b = new StatBar { Color = color, Width = width };
        b.GuideImage = CrayonStroke(parent, label + "Guide", x, y, width, StatGuide);
        b.ChipImage = CrayonStroke(parent, label + "Chip", x, y, width, new Color(Pale.r, Pale.g, Pale.b, 0.6f));
        b.Chip = b.ChipImage.rectTransform;
        b.FillImage = CrayonStroke(parent, label + "Fill", x, y, width, color);
        b.Fill = b.FillImage.rectTransform;
        // 10칸 눈금: 옛 막대의 눈금처럼 선을 나누는 어두운 짧은 크레파스 자국 (세로로 세운 짧은 선, 5칸째는 조금 길다). 선 위에 겹친다.
        // 자국의 굵기(세로 크기)는 색 선의 절반
        for (int i = 1; i < 10; i++)
        {
            var tick = NewRect("Tick", parent);
            tick.anchorMin = tick.anchorMax = new Vector2(0, 1);
            tick.pivot = new Vector2(0.5f, 0.5f);
            tick.anchoredPosition = new Vector2(x + width * i / 10f, y);
            tick.sizeDelta = new Vector2(i == 5 ? 28 : 20, StatStrokeH * 0.5f);
            tick.localRotation = Quaternion.Euler(0, 0, 90f);
            var ti = tick.gameObject.AddComponent<Image>();
            ti.sprite = UIStyle.Crayon;
            ti.type = Image.Type.Sliced;
            ti.color = new Color(0.04f, 0.03f, 0.03f, i == 5 ? 0.85f : 0.65f);
            ti.raycastTarget = false;
        }
        return b;
    }

    // 크레파스로 그은 선 하나 (왼쪽 x에서 시작, 길이 width). Tiled라 길이가 줄어도 결이 늘어나지 않고 끝이 뭉툭하게 남는다
    static Image CrayonStroke(RectTransform parent, string name, float x, float y, float width, Color color)
    {
        var rt = NewRect(name, parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(width, StatStrokeH);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UIStyle.Crayon;
        img.type = Image.Type.Tiled;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // 막대 길이를 한 프레임 진행한다: 부드럽게 따라가고, 줄면 종이색 자국을 남기고, 오르면 반짝(Glow)을 켠다
    static void StepCrayonBar(StatBar b, float target, float dt)
    {
        target = Mathf.Clamp01(target);
        if (b.Shown < 0) { b.Shown = b.ChipValue = target; b.ChipDelay = b.Glow = 0; b.HasTint = false; }
        if (target < b.Shown - 0.0001f)
        {
            if (b.Shown - target > 0.02f) b.ChipDelay = 0.45f; // 크게 깎이면 자국이 잠깐 머문다
            b.ChipValue = Mathf.Max(b.ChipValue, b.Shown);
        }
        else if (target > b.Shown + 0.02f) b.Glow = 1f;
        b.Shown = Mathf.MoveTowards(b.Shown, target, dt * Mathf.Max(0.6f, Mathf.Abs(target - b.Shown) * 8f));
        if (b.ChipDelay > 0) b.ChipDelay -= dt;
        else b.ChipValue = Mathf.MoveTowards(b.ChipValue, b.Shown, dt * 0.7f);
        b.ChipValue = Mathf.Max(b.ChipValue, b.Shown);
        b.Glow = Mathf.MoveTowards(b.Glow, 0, dt * 2.5f);
        // 선 길이 = 값. 아주 짧아도 크레파스 끝이 남게 최소 8px. 깎인 자국은 색 선보다 길 때만 보인다
        b.Fill.sizeDelta = new Vector2(Mathf.Max(8f, b.Shown * b.Width), StatStrokeH);
        b.Chip.sizeDelta = new Vector2(Mathf.Max(8f, b.ChipValue * b.Width), StatStrokeH);
        b.ChipImage.enabled = b.ChipValue > b.Shown + 0.002f;
    }

    // 값이 낮을 때의 경고 (문턱에서 뚝 바뀌지 않고 값에 따라 서서히): 40%부터 붉어지기 시작해 12%에서 가장 붉고,
    // 고동은 30%에서 켜지기 시작해 20%에서 다 켜진다 (예전의 '25 아래'를 가운데에 둔다). 값은 막대에 보이는 값(Shown)이라 시간에 따라서도 부드럽다
    static float LowWarn(float shown) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.40f, 0.12f, shown));
    static float LowBeat(float shown) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.30f, 0.20f, shown));
    static float Beat01(float speed) => 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed);

    // 세 점(낮음·가운데·높음) 사이를 SmoothStep으로 이은 값 → 색 (계단 없이)
    static Color Ramp3(float v, Color low, float lowAt, Color mid, float midAt, Color high, float highAt)
    {
        if (v <= midAt) return Color.Lerp(low, mid, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lowAt, midAt, v)));
        return Color.Lerp(mid, high, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(midAt, highAt, v)));
    }
    static Color PowerRamp(float v) => Ramp3(v, PowerLow, 0.12f, PowerMid, 0.35f, PowerHigh, 0.65f);
    static Color TimeRamp(float v) => Ramp3(v, TimeLow, 0.1f, TimeMid, 0.4f, TimeHigh, 0.9f);

    // 값에 따른 색이 크게 바뀌어도(전력이 한 번에 깎임 등) 한 프레임에 뚝 바뀌지 않고 0.25초쯤에 걸쳐 따라간다 (처음 한 번은 바로)
    static Color FollowTint(StatBar b, Color target, float dt)
    {
        b.Tint = b.HasTint ? Color.Lerp(b.Tint, target, 1 - Mathf.Exp(-dt * 4f)) : target;
        b.HasTint = true;
        return b.Tint;
    }

    // 색 선의 색: 값에 따른 색 + 오를 때 반짝(종이색 쪽으로) + 고동(경고색 쪽으로)
    static Color BarColor(StatBar b, Color tint, float pulse) => Color.Lerp(Color.Lerp(tint, Pale, b.Glow * 0.45f), Alert, 0.3f * pulse);

    // 상태 판 줄 하나: 막대 + 낮을수록 붉어지는 선·아이콘·숫자 + 고동치는 아이콘 뒤 붉은 빛
    void UpdateStatBar(StatBar b, float value, float max)
    {
        float dt = Time.unscaledDeltaTime;
        StepCrayonBar(b, max > 0 ? value / max : 0, dt);
        float warn = LowWarn(b.Shown), beat = LowBeat(b.Shown);
        float pulse = beat * Beat01(7f);
        b.FillImage.color = BarColor(b, FollowTint(b, Color.Lerp(b.Color, Alert, 0.35f * warn), dt), pulse);
        b.Halo.color = new Color(0.9f, 0.12f, 0.06f, 0.25f * beat + 0.45f * pulse);
        b.Icon.rectTransform.localScale = Vector3.one * (1 + b.Glow * 0.25f + pulse * 0.1f);
        b.Icon.color = Color.Lerp(HudIcons.Tint, Alert, 0.55f * warn + 0.35f * pulse);
        b.Value.color = Color.Lerp(Color.Lerp(Pale, Alert, warn), Pale, 0.3f * pulse);

        int n = Mathf.CeilToInt(value);
        if (n != b.Number)
        {
            b.Number = n;
            b.Value.text = n.ToString();
        }
    }

    void UpdateStatusPanel(GameState s)
    {
        var pc = PlayerController.Instance;
        UpdateStatBar(statBars[0], s.Health, s.MaxHealth);
        UpdateStatBar(statBars[1], s.Thirst, 100f);
        UpdateStatBar(statBars[2], s.Hunger, 100f);
        UpdateStatBar(statBars[3], pc != null ? pc.Stamina : 100f, GameBalance.Data.staminaMax);
        // 짐이 무거우면 스테미너가 빨리 닳는다고 알린다
        bool heavy = pc != null && pc.IsHeavy;
        string tag = heavy ? "짐이 무겁다 · 스테미너 소모 ↑" : "";
        if (statusTag.text != tag) statusTag.text = tag;
        if (heavy) statusTag.color = Color.Lerp(Alert, Accent, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f));

        // 맞으면 판이 흔들린다 + 처음 나타날 때 왼쪽에서 미끄러져 들어온다
        statusShake = Mathf.MoveTowards(statusShake, 0, Time.unscaledDeltaTime * 3f);
        var shake = statusShake > 0 ? new Vector2(Mathf.Sin(Time.unscaledTime * 70f), Mathf.Cos(Time.unscaledTime * 53f)) * 6f * statusShake : Vector2.zero;
        float intro = 1 - Ease(hudIntro);
        statusPanel.anchoredPosition = new Vector2(24 - 420 * intro, 24) + shake;
    }

    // ---------- 남은 시간 계기판 ----------

    void BuildTimePanel(Transform h)
    {
        timePanel = HudGlass(h, "Time", 18f);
        Place(timePanel, new Vector2(1, 1), new Vector2(-24, -24), new Vector2(318, 128));
        timeFrame = timePanel.Find("Frame").GetComponent<Image>();
        var tile = NewRect("IconTile", timePanel);
        Place(tile, new Vector2(0, 1), new Vector2(14, -14), new Vector2(36, 36));
        var tileImg = tile.gameObject.AddComponent<Image>();
        tileImg.sprite = UIStyle.Fill;
        tileImg.type = Image.Type.Sliced;
        tileImg.pixelsPerUnitMultiplier = 3;
        tileImg.color = TileFill;
        tileImg.raycastTarget = false;
        var ic = NewRect("Icon", tile);
        Stretch(ic, 6, 6);
        timeIcon = ic.gameObject.AddComponent<Image>();
        timeIcon.raycastTarget = false;
        timeLabel = NewText(timePanel, "", 17, TextAnchor.UpperLeft, PaleDim, FontSemiBold);
        Place(timeLabel.rectTransform, new Vector2(0, 1), new Vector2(60, -15), new Vector2(150, 24));
        timeValue = NewText(timePanel, "", 42, TextAnchor.UpperRight, Pale, FontMono);
        Place(timeValue.rectTransform, new Vector2(1, 1), new Vector2(-16, -6), new Vector2(200, 50));
        // 마지막 날의 '100 / 100'(너비 202.5)은 상자(200)보다 길다. 두 줄로 꺾이지 않고 왼쪽으로 넘치게 둔다 (머리글 '일차'는 85.5에서 끝나 닿지 않는다)
        timeValue.horizontalOverflow = HorizontalWrapMode.Overflow;
        timeValue.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
        // 막대: 상태 판과 같은 크레파스 막대 (20칸 네모 눈금에서 2026-12-11 바꿈). 줄 가운데 y=-72, 왼쪽 14에서 290px.
        // 상태 판이 0.9배라 같은 굵기·눈금으로 보이게 막대 줄도 0.9배로 줄이고 그 안에 322 길이로 긋는다
        var row = NewRect("Bar", timePanel);
        row.anchorMin = row.anchorMax = new Vector2(0, 1);
        row.pivot = new Vector2(0, 0.5f);
        row.anchoredPosition = new Vector2(14, -72);
        row.sizeDelta = new Vector2(TimeBarWidth, StatStrokeH);
        row.localScale = Vector3.one * TimeBarScale;
        timeBar = MakeCrayonBar(row, "Time", 0, -StatStrokeH / 2f, TimeBarWidth, PowerHigh);
        // 붉은 밤에 막대 위를 왼쪽에서 오른쪽으로 흐르는 밝은 붉은 빛 (옛 칸 눈금의 흐르는 붉은 칸 대신)
        timeSweep = CrayonStroke(row, "Sweep", 0, -StatStrokeH / 2f, TimeSweepW, Color.clear);
        timeSweep.enabled = false;
        timeSub = NewText(timePanel, "", 16, TextAnchor.UpperLeft, PaleDim);
        Place(timeSub.rectTransform, new Vector2(0, 1), new Vector2(14, -90), new Vector2(296, 30));
    }

    // ---------- 날씨 명판 (왼쪽 위, 도시에서만) ----------

    RectTransform weatherPanel;
    Image weatherIcon;
    UnityEngine.UI.Text weatherLabel;
    WeatherKind weatherShown = (WeatherKind)(-1);
    UnityEngine.UI.Text weatherHeat;
    Image weatherHeatIcon;

    void BuildWeatherPanel(Transform h)
    {
        weatherPanel = HudGlass(h, "Weather", 14f);
        Place(weatherPanel, new Vector2(0, 1), new Vector2(24, -24), new Vector2(172, 58));
        var tile = NewRect("IconTile", weatherPanel);
        Place(tile, new Vector2(0, 1), new Vector2(10, -9), new Vector2(40, 40));
        var tileImg = tile.gameObject.AddComponent<Image>();
        tileImg.sprite = UIStyle.Fill;
        tileImg.type = Image.Type.Sliced;
        tileImg.pixelsPerUnitMultiplier = 3;
        tileImg.color = TileFill;
        tileImg.raycastTarget = false;
        var ic = NewRect("Icon", tile);
        Stretch(ic, 2, 2);
        weatherIcon = ic.gameObject.AddComponent<Image>();
        weatherIcon.raycastTarget = false;
        weatherLabel = NewText(weatherPanel, "", 22, TextAnchor.MiddleLeft, Pale, FontTitle);
        Place(weatherLabel.rectTransform, new Vector2(0, 0.5f), new Vector2(60, 0), new Vector2(104, 30));
        // 한파 날 체온 줄 (날씨 이름 아래)
        // 온도계 아이콘(글 왼쪽에 붙은 자식이라 함께 켜지고 꺼진다) + '63% · 외투' (UI 개편 2: '체온' 글자 대신 온도계)
        weatherHeat = NewText(weatherPanel, "", 16, TextAnchor.MiddleLeft, PaleDim, FontSemiBold);
        Place(weatherHeat.rectTransform, new Vector2(0, 0.5f), new Vector2(80, -13), new Vector2(90, 20));
        var thermo = NewRect("Thermo", weatherHeat.rectTransform);
        Place(thermo, new Vector2(0, 0.5f), new Vector2(-21, 0), new Vector2(20, 20));
        weatherHeatIcon = thermo.gameObject.AddComponent<Image>();
        weatherHeatIcon.sprite = HudIcons.Get("thermo");
        weatherHeatIcon.raycastTarget = false;
        weatherHeat.gameObject.SetActive(false);
        weatherPanel.gameObject.SetActive(false);
    }

    void UpdateWeatherPanel()
    {
        bool show = Weather.Instance != null;
        if (weatherPanel.gameObject.activeSelf != show) weatherPanel.gameObject.SetActive(show);
        if (!show) return;
        var k = Weather.Current;
        var cold = ColdExposure.Instance;
        bool showHeat = cold != null;
        if (weatherHeat.gameObject.activeSelf != showHeat)
        {
            weatherHeat.gameObject.SetActive(showHeat);
            weatherLabel.rectTransform.anchoredPosition = new Vector2(60, showHeat ? 9 : 0);
        }
        if (showHeat)
        {
            weatherHeat.text = $"{Mathf.CeilToInt(cold.Heat)}%" + (cold.Indoors ? " · 실내" : cold.HasCoat ? " · 외투" : "");
            weatherHeat.color = cold.Heat <= 0 ? Alert : cold.Heat <= 30 ? Color.Lerp(Alert, PaleDim, 0.4f) : PaleDim;
            weatherHeatIcon.color = cold.Heat <= 30 ? weatherHeat.color : HudIcons.Tint;
        }
        if (k == weatherShown) return;
        weatherShown = k;
        weatherIcon.sprite = HudIcons.Get(k == WeatherKind.Fog ? "fog" : k == WeatherKind.Rain ? "rain" : k == WeatherKind.Snow ? "snow" : "sun");
        weatherIcon.color = HudIcons.Tint;
        weatherLabel.text = Weather.Name(k);
    }

    // ---------- 할 일 판 (왼쪽 위, 날씨 명판이 있으면 그 아래) ----------
    // 참고 이미지(2026-11-05 저녁, 사용자 제공) 꼴: 어두운 반투명 판 → 핏빛 띠에 목적 → 붉은 점이 찍힌 어두운 띠에 지금 있는 곳 →
    // 마름모 표식 + 할 일 + 오른쪽 진행 수치 세 줄(끝낸 일은 속이 찬 마름모와 바랜 글, 지금 할 일은 밝게, 다음 일은 옅게) → 지금 할 일 바로 아래 이유 한 줄.
    // 내용은 Tutorial이 정한다 (안내가 끝나면 트럭 부품 진행도와 남은 턴). Tip 스위치가 꺼지면 판 전체가 사라진다.
    // 판 아래쪽에는 늘 트럭에 필요한 부품 목록(부품마다 넣은 수 / 필요 수, 두 칸씩)이 붙는다 (2026-12-06: 희귀도 표시를 없애고 대신 둠)

    const int ObjRows = 3;
    const float ObjW = 400f;
    RectTransform objectivePanel;
    UnityEngine.UI.Text objArea, objWhy;
    readonly Image[] objMarks = new Image[ObjRows];
    readonly UnityEngine.UI.Text[] objTitles = new UnityEngine.UI.Text[ObjRows], objProgress = new UnityEngine.UI.Text[ObjRows];
    string objectiveShown;
    // 트럭 부품 목록: 구분선 + 머리글(오른쪽에 넣은 수 합계) + 부품마다 마름모·이름·넣은 수/필요 수
    Image truckLine;
    UnityEngine.UI.Text truckHead, truckTotal;
    Image[] truckMarks;
    UnityEngine.UI.Text[] truckNames, truckCounts;

    void BuildObjectivePanel(Transform h)
    {
        objectivePanel = NewRect("Objective", h);
        Place(objectivePanel, new Vector2(0, 1), new Vector2(24, -24), new Vector2(ObjW, 170));
        // 어두운 반투명 판 (뒤 화면을 흐려 비치는 유리) + 가장자리 그늘
        var back = NewRect("Back", objectivePanel).gameObject.AddComponent<Image>();
        Stretch(back.rectTransform);
        back.sprite = UIStyle.Fill;
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 2f;
        back.material = GlassMaterial();
        back.color = new Color(0.03f, 0.03f, 0.035f, 0.85f); // 안개·밝은 바닥 위에서도 글자가 읽히게
        back.raycastTarget = false;
        var shade = NewRect("Shade", objectivePanel).gameObject.AddComponent<Image>();
        Stretch(shade.rectTransform);
        shade.sprite = UIStyle.Vignette;
        shade.color = new Color(0, 0, 0, 0.35f);
        shade.raycastTarget = false;

        // 핏빛 띠 + 목적
        var band = NewRect("Band", objectivePanel);
        band.anchorMin = new Vector2(0, 1);
        band.anchorMax = new Vector2(1, 1);
        band.pivot = new Vector2(0.5f, 1);
        band.anchoredPosition = new Vector2(0, -8);
        band.sizeDelta = new Vector2(-16, 30);
        var bandImg = band.gameObject.AddComponent<Image>();
        bandImg.color = new Color(0.4f, 0.06f, 0.07f, 0.92f);
        bandImg.raycastTarget = false;
        var purpose = NewText(band, Tutorial.Purpose, 17, TextAnchor.MiddleLeft, Pale, FontSemiBold);
        Stretch(purpose.rectTransform, 12, 0);
        purpose.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);

        // 어두운 띠 + 붉은 점 + 지금 있는 곳
        var area = NewRect("Area", objectivePanel);
        area.anchorMin = new Vector2(0, 1);
        area.anchorMax = new Vector2(1, 1);
        area.pivot = new Vector2(0.5f, 1);
        area.anchoredPosition = new Vector2(0, -44);
        area.sizeDelta = new Vector2(-16, 22);
        var areaImg = area.gameObject.AddComponent<Image>();
        areaImg.color = new Color(0, 0, 0, 0.45f);
        areaImg.raycastTarget = false;
        var dot = NewRect("Dot", area).gameObject.AddComponent<Image>();
        Place(dot.rectTransform, new Vector2(0, 0.5f), new Vector2(-2, 0), new Vector2(10, 10));
        dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        dot.sprite = UIStyle.Dot;
        dot.color = new Color(0.85f, 0.12f, 0.1f);
        dot.raycastTarget = false;
        objArea = NewText(area, "", 16, TextAnchor.MiddleLeft, Pale, FontSemiBold);
        Stretch(objArea.rectTransform, 14, 0);

        // 할 일 줄 세 개: 마름모 + 제목 + 진행 수치 (자리는 UpdateObjectivePanel이 정한다)
        for (int i = 0; i < ObjRows; i++)
        {
            var mark = NewRect("Mark" + i, objectivePanel).gameObject.AddComponent<Image>();
            Place(mark.rectTransform, new Vector2(0, 1), new Vector2(22, -78), new Vector2(15, 15));
            mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            mark.sprite = UIStyle.Diamond;
            mark.raycastTarget = false;
            objMarks[i] = mark;
            var t = NewText(objectivePanel, "", 16, TextAnchor.MiddleLeft, Pale); // 한글은 16px 이상 (가독성)
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(40, -78), new Vector2(290, 22));
            t.rectTransform.pivot = new Vector2(0, 0.5f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);
            objTitles[i] = t;
            var p = NewText(objectivePanel, "", 14, TextAnchor.MiddleRight, PaleDim, FontMono);
            Place(p.rectTransform, new Vector2(1, 1), new Vector2(-16, -78), new Vector2(80, 22));
            p.rectTransform.pivot = new Vector2(1, 0.5f);
            objProgress[i] = p;
        }
        // 지금 할 일의 이유 (그 줄 바로 아래, 옅게)
        objWhy = NewText(objectivePanel, "", 16, TextAnchor.UpperLeft, PaleDim); // 이유 줄: 12px·옅은 색은 720p에서 뭉개졌다
        Place(objWhy.rectTransform, new Vector2(0, 1), new Vector2(40, -100), new Vector2(344, 30));

        // 트럭 부품 목록 (자리는 UpdateObjectivePanel이 할 일 줄 아래에 정한다)
        truckLine = NewRect("TruckLine", objectivePanel).gameObject.AddComponent<Image>();
        var lrt = truckLine.rectTransform;
        lrt.anchorMin = new Vector2(0, 1);
        lrt.anchorMax = new Vector2(1, 1);
        lrt.pivot = new Vector2(0.5f, 0.5f);
        lrt.sizeDelta = new Vector2(-32, 1);
        truckLine.color = new Color(PaleDim.r, PaleDim.g, PaleDim.b, 0.25f);
        truckLine.raycastTarget = false;
        truckHead = NewText(objectivePanel, "트럭에 필요한 부품", 16, TextAnchor.MiddleLeft, PaleDim, FontSemiBold);
        Place(truckHead.rectTransform, new Vector2(0, 1), new Vector2(16, -200), new Vector2(260, 22));
        truckHead.rectTransform.pivot = new Vector2(0, 0.5f);
        truckTotal = NewText(objectivePanel, "", 14, TextAnchor.MiddleRight, PaleDim, FontMono);
        Place(truckTotal.rectTransform, new Vector2(1, 1), new Vector2(-16, -200), new Vector2(80, 22));
        truckTotal.rectTransform.pivot = new Vector2(1, 0.5f);
        int parts = ItemDatabase.TruckParts.Count;
        truckMarks = new Image[parts];
        truckNames = new UnityEngine.UI.Text[parts];
        truckCounts = new UnityEngine.UI.Text[parts];
        for (int i = 0; i < parts; i++)
        {
            var mark = NewRect("TruckMark" + i, objectivePanel).gameObject.AddComponent<Image>();
            Place(mark.rectTransform, new Vector2(0, 1), new Vector2(22, -220), new Vector2(11, 11));
            mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            mark.sprite = UIStyle.Diamond;
            mark.raycastTarget = false;
            truckMarks[i] = mark;
            var t = NewText(objectivePanel, "", 16, TextAnchor.MiddleLeft, Pale);
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(36, -220), new Vector2(120, 22));
            t.rectTransform.pivot = new Vector2(0, 0.5f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);
            truckNames[i] = t;
            var p = NewText(objectivePanel, "", 14, TextAnchor.MiddleRight, PaleDim, FontMono);
            Place(p.rectTransform, new Vector2(0, 1), new Vector2(190, -220), new Vector2(48, 22));
            p.rectTransform.pivot = new Vector2(1, 0.5f);
            truckCounts[i] = p;
        }
    }

    void UpdateObjectivePanel()
    {
        if (objectivePanel.gameObject.activeSelf != GameSettings.Tips) objectivePanel.gameObject.SetActive(GameSettings.Tips);
        if (!GameSettings.Tips) return;
        objectivePanel.anchoredPosition = new Vector2(24, weatherPanel != null && weatherPanel.gameObject.activeSelf ? -92f : -24f);
        bool shelter = GameManager.Instance != null && GameManager.Instance.InShelter;
        var here = Destinations.Current ?? Destinations.Default; // 지금 있는 탐험 목적지 (목적지가 아닌 씬에서는 도시 줄)
        // 트럭에 넣은 부품 수가 바뀌어도 다시 그린다 (부품마다 0~7을 8진수 한 자리로)
        var st = GameManager.Instance != null ? GameManager.Instance.State : null;
        int truckKey = 0;
        if (st != null) foreach (var kv in ItemDatabase.TruckParts) truckKey = truckKey * 8 + Mathf.Min(st.Truck.Count(kv.Key), 7);
        string key = Tutorial.StepIndex + "|" + Tutorial.Line + "|" + shelter + "|" + here.Id + "|" + truckKey;
        if (key == objectiveShown) return;
        objectiveShown = key;

        objArea.text = shelter ? "방공호" : here.AreaLabel;
        int idx = Tutorial.StepIndex, n = Tutorial.Steps.Length;
        string line = Tutorial.Line;
        float y = -78f;
        for (int i = 0; i < ObjRows; i++)
        {
            string title = "", progress = "";
            int state = 2; // 0 끝낸 일, 1 지금 할 일, 2 다음 일
            bool show = true;
            if (Tutorial.Done)
            {
                // 안내가 끝나면: 트럭 부품 진행도 + 남은 날 (Tutorial.Line의 '남은 날 N'에서 숫자를 읽는다)
                var parts = Regex.Match(line, @"(\d+) / (\d+)");
                var turns = Regex.Match(line, @"남은 날 (\d+)");
                if (i == 0) { title = "트럭 부품을 만들어 정비소에 넣는다"; progress = parts.Success ? parts.Groups[1].Value + "/" + parts.Groups[2].Value : ""; state = 1; }
                else if (i == 1) { title = "남은 날"; progress = turns.Success ? turns.Groups[1].Value : ""; }
                else show = false;
            }
            else
            {
                // 끝낸 일 하나 · 지금 할 일 · 다음 일 하나 (처음엔 지금 할 일부터 셋)
                int k = Mathf.Clamp(idx - 1, 0, Mathf.Max(0, n - ObjRows)) + i;
                show = k < n;
                if (show)
                {
                    title = Tutorial.Steps[k].Title;
                    state = k < idx ? 0 : k == idx ? 1 : 2;
                    if (state == 1)
                    {
                        var m = Regex.Match(line, @"\((\d+) / (\d+)\)");
                        progress = m.Success ? m.Groups[1].Value + "/" + m.Groups[2].Value : "";
                    }
                }
            }
            objMarks[i].gameObject.SetActive(show);
            objTitles[i].gameObject.SetActive(show);
            objProgress[i].gameObject.SetActive(show);
            if (!show) continue;
            float a = state == 1 ? 1f : state == 0 ? 0.8f : 0.5f;
            var c = state == 1 ? Pale : new Color(PaleDim.r, PaleDim.g, PaleDim.b, a);
            objMarks[i].sprite = state == 0 ? UIStyle.DiamondFilled : UIStyle.Diamond;
            objMarks[i].color = c;
            objTitles[i].text = title;
            objTitles[i].color = c;
            objProgress[i].text = progress;
            objMarks[i].rectTransform.anchoredPosition = new Vector2(22, y);
            objTitles[i].rectTransform.anchoredPosition = new Vector2(40, y);
            objProgress[i].rectTransform.anchoredPosition = new Vector2(-16, y);
            if (state == 1)
            {
                objWhy.text = Tutorial.Why;
                objWhy.rectTransform.anchoredPosition = new Vector2(40, y - 13);
                y -= 24 + Mathf.Max(14f, objWhy.preferredHeight) + 4;
            }
            else y -= 24;
        }

        // 트럭에 필요한 부품 (안내 중에도, 끝난 뒤에도): 구분선 → 머리글·합계 → 두 칸씩 (다 넣은 부품은 속이 찬 초록 마름모)
        float lineY = y + 4f;
        truckLine.rectTransform.anchoredPosition = new Vector2(0, lineY);
        float headY = lineY - 16f;
        truckHead.rectTransform.anchoredPosition = new Vector2(16, headY);
        truckTotal.rectTransform.anchoredPosition = new Vector2(-16, headY);
        const float cellW = (ObjW - 16f) / 2f;
        float rowY = headY - 24f;
        int haveAll = 0, needAll = 0, col = 0, idx2 = 0;
        foreach (var kv in ItemDatabase.TruckParts)
        {
            int have = st != null ? Mathf.Min(st.Truck.Count(kv.Key), kv.Value) : 0;
            haveAll += have;
            needAll += kv.Value;
            bool done = have >= kv.Value;
            float x = col * cellW;
            var c = done ? AddedColor : have > 0 ? Pale : new Color(PaleDim.r, PaleDim.g, PaleDim.b, 0.85f);
            truckMarks[idx2].sprite = done ? UIStyle.DiamondFilled : UIStyle.Diamond;
            truckMarks[idx2].color = c;
            truckMarks[idx2].rectTransform.anchoredPosition = new Vector2(22 + x, rowY);
            truckNames[idx2].text = ItemDatabase.Name(kv.Key);
            truckNames[idx2].color = c;
            truckNames[idx2].rectTransform.anchoredPosition = new Vector2(36 + x, rowY);
            truckCounts[idx2].text = have + "/" + kv.Value;
            truckCounts[idx2].color = done ? AddedColor : PaleDim;
            truckCounts[idx2].rectTransform.anchoredPosition = new Vector2(cellW - 2 + x, rowY);
            idx2++;
            if (++col == 2) { col = 0; rowY -= 22f; }
        }
        if (col != 0) rowY -= 22f;
        truckTotal.text = Tutorial.Done ? "" : haveAll + "/" + needAll; // 안내가 끝나면 첫 할 일 줄이 같은 합계를 보여 주므로 한 번만
        y = rowY;
        objectivePanel.sizeDelta = new Vector2(ObjW, -y + 2);
    }

    // ---------- 해치 나침반 (도시에서만, 화면 위 가운데) ----------
    // 가는 띠 위에서 방공호 표식이 해치 방향으로 움직이고 거리를 적는다. 붉은 밤이면 붉게 깜빡인다

    RectTransform compass, compassMark;
    Image compassIcon;
    UnityEngine.UI.Text compassText;

    void BuildCompass(Transform h)
    {
        compass = NewRect("Compass", h);
        Place(compass, new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(440, 34));
        var line = NewRect("Line", compass);
        line.anchorMin = new Vector2(0, 0.5f);
        line.anchorMax = new Vector2(1, 0.5f);
        line.offsetMin = new Vector2(0, -1);
        line.offsetMax = new Vector2(0, 1);
        var li = line.gameObject.AddComponent<Image>();
        li.color = new Color(Pale.r, Pale.g, Pale.b, 0.3f);
        li.raycastTarget = false;
        var tick = NewRect("Tick", compass);
        Place(tick, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2, 12));
        var ti = tick.gameObject.AddComponent<Image>();
        ti.color = new Color(Pale.r, Pale.g, Pale.b, 0.55f);
        ti.raycastTarget = false;
        compassMark = NewRect("Mark", compass);
        Place(compassMark, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 34));
        var icon = NewRect("Icon", compassMark);
        Place(icon, new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(16, 16));
        compassIcon = icon.gameObject.AddComponent<Image>();
        compassIcon.sprite = HudIcons.Get("bunker");
        compassIcon.color = HudIcons.Tint;
        compassIcon.raycastTarget = false;
        compassText = NewText(compassMark, "", 13, TextAnchor.UpperCenter, Pale, FontMono);
        Place(compassText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -3), new Vector2(120, 16));
        compassText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
        compass.gameObject.SetActive(false);
    }

    void UpdateCompass()
    {
        bool show = GameSettings.Tips && CityDirector.Instance != null && Camera.main != null;
        if (compass.gameObject.activeSelf != show) compass.gameObject.SetActive(show);
        if (!show) return;
        var exit = CityDirector.Instance.ExitPoint; // 돌아갈 곳: 해치, 해치가 없는 맵은 씬이 정해 둔 자리
        if (exit == null) return;
        var cam = Camera.main.transform;
        var to = exit.position - cam.position;
        float dist = to.magnitude;
        to.y = 0;
        var fwd = cam.forward;
        fwd.y = 0;
        float angle = Vector3.SignedAngle(fwd, to, Vector3.up);
        compassMark.anchoredPosition = new Vector2(Mathf.Clamp(angle / 75f, -1f, 1f) * 200f, 0);
        compassText.text = $"{dist:0}m";
        bool red = CityDirector.Instance.IsRedNight;
        var c = red ? Color.Lerp(Alert, Pale, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) : HudIcons.Tint;
        float visible = Mathf.Abs(angle) > 75f ? 0.55f : 1f; // 시야 밖이면 가장자리에서 반투명
        compassIcon.color = new Color(c.r, c.g, c.b, visible);
        compassText.color = red ? c : Pale;
    }

    // 조작키 안내 줄(화면 아래 가운데, 핫바 위)은 2026-12-06 사용자 요청으로 뺐다. 조작키는 일시정지 → '조작법'(키 가이드)에서 본다.
    // 새 게임을 시작하면 그 안내를 한 번 띄운다 (Tutorial.HintKeyGuide, ShelterLights)

    static readonly string[] DangerNames = { "낮음", "보통", "높음", "매우 높음", "극도" };

    void UpdateTimePanel(GameManager gm, GameState s)
    {
        var city = CityDirector.Instance;
        float dt = Time.unscaledDeltaTime;
        string exitTo = (Destinations.Current ?? Destinations.Default).ExitTo; // 돌아갈 곳을 가리키는 말 ("해치로" / "골목으로")
        int mode = city != null ? 1 : 0;
        if (mode != timeMode)
        {
            // 방공호 ↔ 탐험: 막대를 그 자리 값에서 새로 시작한다 (앞 씬 값에서 자라며 반짝이거나 깎인 자국이 남지 않게)
            timeMode = mode;
            timeBar.Shown = -1;
            timeHurry = timeRed = timeOut = 0;
        }
        bool red = city != null && city.IsRedNight;
        float target, hurryTarget = 0, outTarget = 0;
        if (red)
        {
            // 붉은 밤: 지난 시간을 센다. 막대는 붉게 가득 차고 그 위로 붉은 빛이 흐른다
            int t = (int)city.RedNightElapsed;
            SetTimeTexts("moon", "시간 초과", $"+{t / 60}:{t % 60:00}", $"체력 -{GameBalance.Data.redNightDamage:0} / {GameBalance.Data.redNightInterval:0}초 · {exitTo} 돌아가자!");
            target = 1f;
            hurryTarget = 1f;
        }
        else if (city != null)
        {
            float left = Mathf.Max(0, city.TimeLeft), total = Mathf.Max(1, city.TimeLimit);
            int t = Mathf.CeilToInt(left);
            if (left <= 60) Tutorial.Hint(Tutorial.HintRedNight, $"남은 시간이 1분이다. 화면 위 나침반의 방공호 표식을 따라 {exitTo} 돌아가자.");
            int danger = Mathf.Clamp(Mathf.FloorToInt(city.Danger * DangerNames.Length), 0, DangerNames.Length - 1);
            SetTimeTexts("hourglass", "남은 시간", $"{t / 60:00}:{t % 60:00}", $"위험도 {DangerNames[danger]}   ·   {s.Turn}일차 / {GameState.MaxTurns}일");
            target = left / total;
            hurryTarget = left <= 60 ? 1f : 0f; // 1분 경고는 힌트·'1분' 알림과 같은 60초에 켜진다. 색은 아래 timeHurry가 0.5초에 걸쳐 서서히 섞는다
        }
        else
        {
            // 방공호: 며칠차인지와 발전기 전력. 큰 숫자는 영문 글꼴이라 '일차'는 머리글에 적는다.
            // 머리글은 짧게 둔다: 오른쪽 큰 숫자('10 / 100')가 왼쪽으로 122까지 오므로 '방공호 · 일차'(139.5에서 끝남)처럼 길면 끝 글자가 숫자에 가려진다
            float power = Mathf.Clamp(s.Power, 0, 100);
            if (power > 0 && power < 25) Tutorial.Hint(Tutorial.HintPower, "전력이 25% 아래로 떨어졌다. 발전기에 연료통을 넣자."); // 한 번만 (Tip 스위치를 따른다)
            SetTimeTexts("bunker", "일차", $"{s.Turn} / {GameState.MaxTurns}", power <= 0 ? "전력 0% · 정전! 방폭문이 열렸다" : $"발전기 전력 {power:0.#}%");
            target = power / 100f;
            outTarget = power <= 0 ? 1f : 0f;
        }

        // 경고의 무게는 시간에 따라 서서히 바뀐다 (한 프레임에 색이 뚝 바뀌지 않게). 막대 색은 막대에 보이는 값(Shown)으로 정해 값이 뛰어도 부드럽다
        timeHurry = Mathf.MoveTowards(timeHurry, hurryTarget, dt * 2f);
        timeRed = Mathf.MoveTowards(timeRed, red ? 1f : 0f, dt / 0.6f);
        timeOut = Mathf.MoveTowards(timeOut, outTarget, dt * 2f);
        StepCrayonBar(timeBar, target, dt);
        float shown = timeBar.Shown, beat01 = Beat01(6f);
        float hurryPulse = timeHurry * (1 - timeRed) * beat01; // 1분 아래 고동 (붉은 밤에는 붉은 밤의 고동으로 넘어간다)
        float barPulse = city != null ? hurryPulse : LowBeat(shown) * beat01; // 막대는 전력이 낮을 때도 상태 판처럼 고동친다
        Color tint = FollowTint(timeBar, city != null ? TimeRamp(shown) : PowerRamp(shown), dt);
        tint = Color.Lerp(tint, Color.Lerp(RedNightDark, RedNightBright, 0.6f * beat01), timeRed);
        timeBar.FillImage.color = BarColor(timeBar, tint, barPulse);
        // 정전: 빈 밑선이 흐리게 붉게 고동친다
        timeBar.GuideImage.color = Color.Lerp(StatGuide, new Color(Alert.r, Alert.g, Alert.b, 0.32f), timeOut * beat01);
        // 붉은 밤의 흐르는 빛: 왼쪽에서 오른쪽으로 지나가며 양 끝에서 옅어진다
        float phase = Mathf.Repeat(Time.unscaledTime * 0.8f, 1f);
        timeSweep.enabled = timeRed > 0.01f;
        if (timeSweep.enabled)
        {
            timeSweep.rectTransform.anchoredPosition = new Vector2(phase * (TimeBarWidth - TimeSweepW), -StatStrokeH / 2f);
            timeSweep.color = new Color(RedNightSweep.r, RedNightSweep.g, RedNightSweep.b, 0.95f * timeRed * Mathf.Sin(phase * Mathf.PI));
        }

        // 글자·아이콘·테두리: 1분 아래면 경고색으로 섞이며 고동치고, 붉은 밤이면 붉게 고동친다
        var redText = Color.Lerp(Alert, new Color(1f, 0.6f, 0.5f), beat01 * 0.5f);
        timeLabel.color = Color.Lerp(Color.Lerp(PaleDim, Alert, timeHurry), redText, timeRed);
        timeValue.color = Color.Lerp(Color.Lerp(Pale, Color.Lerp(Alert, Pale, hurryPulse * 0.35f), timeHurry), redText, timeRed);
        timeValue.rectTransform.localScale = Vector3.one * (1 + hurryPulse * 0.05f);
        timeIcon.color = Color.Lerp(HudIcons.Tint, Alert, Mathf.Max(timeHurry, timeOut));
        timeIcon.rectTransform.localScale = Vector3.one * (1 + timeBar.Glow * 0.15f);
        timeSub.color = Color.Lerp(PaleDim, Alert, timeOut);
        // 유리판 테두리는 경고 때만 붉게 켜진다
        float frameA = Mathf.Lerp(timeHurry * (0.4f + 0.4f * beat01), 0.5f + 0.4f * beat01, timeRed);
        timeFrame.color = new Color(Alert.r, Alert.g, Alert.b, frameA);
        float intro = 1 - Ease(hudIntro);
        timePanel.anchoredPosition = new Vector2(-24 + 360 * intro, -24);
    }

    void SetTimeTexts(string icon, string label, string value, string sub)
    {
        var sprite = HudIcons.Get(icon);
        if (timeIcon.sprite != sprite) timeIcon.sprite = sprite;
        if (timeLabel.text != label) timeLabel.text = label;
        if (timeValue.text != value) timeValue.text = value;
        if (timeSub.text != sub) timeSub.text = sub;
    }

    // ---------- HUD 움직임 ----------

    static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return 1 - (1 - t) * (1 - t) * (1 - t);
    }

    // 씬이 열리면 HUD가 가장자리에서 미끄러져 들어온다. 오른쪽 위 막대도 그 씬의 값에서 새로 시작한다
    // (같은 방공호로 다시 들어와도 앞 판의 값에서 깎이거나 반짝이지 않게)
    void RestartHudIntro() { hudIntro = 0f; timeMode = -1; }

    void AnimateHud()
    {
        float dt = Time.unscaledDeltaTime;
        hudIntro = Mathf.Min(1f, hudIntro + dt / 0.7f);
        float intro = 1 - Ease(hudIntro);
        if (hotbarTray != null) hotbarTray.anchoredPosition = new Vector2(0, 14 - 140 * intro);
        if (hotbarBar != null) hotbarBar.anchoredPosition = new Vector2(0, 30 - 140 * intro);
        if (flashBox != null) ((RectTransform)flashBox.transform).anchoredPosition = new Vector2(-28 + 320 * intro, 48);

        // 알림은 제자리에서 먹 자국이 스며 나오고 글이 거친 결로 채워진다 (UIManager.Notice.cs, 2026-12-03. 전에는 위에서 미끄러져 내려왔다)
        // 상호작용 안내([F] 띠)는 움직이지 않는다: 크기·투명도를 바꾸지 않고 글만 바뀐다 (2026-11-19, UIManager.SetPrompt)
        // 손에 든 아이템 이름·쓰는 법: 칸을 바꿔도 떠오르거나 사라지지 않고 그 자리에서 글만 바뀐다 (뜨고 사라지는 게 번잡하다는 의견)
        itemNameText.color = Pale;
        itemNameText.rectTransform.anchoredPosition = new Vector2(0, 112 - 140 * intro);
    }
}
