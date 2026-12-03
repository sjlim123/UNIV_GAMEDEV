#if BUNKERLAB_ADMIN
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// 관리자 테스트 빌드의 창 (2026-12-03). BUNKERLAB_ADMIN을 넣고 만든 빌드에만 들어간다 (일반 빌드에는 이 파일 전체가 없다).
// 게임이 시작되면 저절로 생기고(씬이 바뀌어도 남는다), 화면 오른쪽 아래에 늘 'ADMIN' 표시를 띄운다.
// F1로 창을 열고 닫는다. 창이 열려 있으면 커서가 풀리고 이동·시점·공격이 멈춘다 (AdminMode.PanelOpen → UIManager.IsBlocking).
// 창: 무제한 네 묶음 켜고 끄기, 모든 아이템 1개씩, 상태 가득 채우기, 날짜 이동(게임의 하루 넘기기 GameManager.AdvanceTurn을 그대로 거친다), 날씨 고정
public class AdminPanel : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<AdminPanel>() != null) return;
        var go = new GameObject("AdminPanel");
        DontDestroyOnLoad(go);
        go.AddComponent<AdminPanel>();
        Debug.Log("[AdminMode] 관리자 테스트 빌드: F1 = 관리자 창");
    }

    bool open;
    Vector2 scroll;
    CursorLockMode savedLock;
    bool savedVisible;
    string note;
    float noteUntil;

    Font font;
    GUIStyle boxStyle, titleStyle, headStyle, labelStyle, smallStyle, buttonStyle, toggleStyle, tagStyle;
    Texture2D panelTex, tagTex;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.f1Key.wasPressedThisFrame) SetOpen(!open);
        // 창이 열린 동안 아래의 uGUI 단추가 같은 클릭을 받지 않게 EventSystem을 끈다 (씬이 바뀌어 새로 생긴 것도)
        if (open)
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && es.enabled) { es.enabled = false; mutedEs = es; }
        }
    }

    UnityEngine.EventSystems.EventSystem mutedEs;

    void SetOpen(bool value)
    {
        if (value == open) return;
        open = value;
        AdminMode.PanelOpen = value;
        // 게임은 UIManager.Update에서 매 프레임 커서를 정한다 (IsBlocking이면 풀고, 아니면 잠근다). 창이 IsBlocking에 들어가 있으니
        // 그 규칙이 알아서 풀고 되돌린다. 여기서는 열고 닫는 그 프레임에도 어긋나지 않게 직접 맞추고, 닫을 때 열기 전 상태로 되돌린다
        if (value)
        {
            savedLock = Cursor.lockState;
            savedVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = savedLock;
            Cursor.visible = savedVisible;
            if (mutedEs != null) mutedEs.enabled = true;
            mutedEs = null;
        }
    }

    void OnDisable()
    {
        AdminMode.PanelOpen = false;
        if (mutedEs != null) mutedEs.enabled = true;
    }

    void Note(string text)
    {
        note = text;
        noteUntil = Time.unscaledTime + 4f;
        var gm = GameManager.Existing;
        if (gm != null && gm.UI != null) gm.UI.ShowMessage("[관리자] " + text, 3f);
    }

    // ---------- 글꼴·모양 ----------

    static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    void MakeStyles()
    {
        if (boxStyle != null) return;
        // 한글이 나오는 글꼴 (게임 UI와 같은 Pretendard. 없으면 Windows 맑은 고딕)
        font = Resources.Load<Font>("Fonts/Pretendard-Regular");
        if (font == null) font = UIManager.Font;
        if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 16);
        panelTex = Solid(new Color(0.06f, 0.06f, 0.07f, 0.94f));
        tagTex = Solid(new Color(0.75f, 0.08f, 0.06f, 0.9f));

        boxStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(14, 14, 12, 12) };
        boxStyle.normal.background = panelTex;
        titleStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 22, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = new Color(1f, 0.55f, 0.45f);
        headStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, fontStyle = FontStyle.Bold };
        headStyle.normal.textColor = new Color(0.95f, 0.8f, 0.45f);
        labelStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15, wordWrap = true };
        labelStyle.normal.textColor = new Color(0.92f, 0.92f, 0.9f);
        smallStyle = new GUIStyle(labelStyle) { fontSize = 13 };
        smallStyle.normal.textColor = new Color(0.7f, 0.7f, 0.68f);
        buttonStyle = new GUIStyle(GUI.skin.button) { font = font, fontSize = 15, padding = new RectOffset(8, 8, 6, 6) };
        toggleStyle = new GUIStyle(GUI.skin.toggle) { font = font, fontSize = 15, wordWrap = true };
        toggleStyle.normal.textColor = toggleStyle.onNormal.textColor = new Color(0.92f, 0.92f, 0.9f);
        toggleStyle.hover.textColor = toggleStyle.onHover.textColor = Color.white;
        tagStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        tagStyle.normal.background = tagTex;
        tagStyle.normal.textColor = Color.white;
    }

    // ---------- 그리기 ----------

    void OnGUI()
    {
        MakeStyles();
        GUI.depth = -1000;
        // 1080p 기준 크기로 그린다 (4K에서도 같은 크기로 보이게)
        float k = Mathf.Max(0.75f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
        float w = Screen.width / k, h = Screen.height / k;

        // 늘 보이는 표시: 일반 빌드와 헷갈리지 않게
        GUI.Label(new Rect(w - 132, h - 34, 122, 26), open ? "ADMIN" : "ADMIN · F1", tagStyle);

        if (!open) return;
        var area = new Rect(20, 70, 470, Mathf.Min(h - 90, 820));
        GUILayout.BeginArea(area, boxStyle);
        scroll = GUILayout.BeginScrollView(scroll);
        DrawPanel();
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    void DrawPanel()
    {
        var gm = GameManager.Existing;
        var s = gm != null ? gm.State : null;

        GUILayout.Label("관리자 테스트 빌드", titleStyle);
        GUILayout.Label("F1로 닫는다. 일반 빌드에는 이 창과 아래 기능이 없다. 저장은 일반 빌드와 따로 (admin 폴더).", smallStyle);
        if (s != null)
        {
            string where = SceneManager.GetActiveScene().name;
            GUILayout.Label($"{s.Turn}일차 / {GameState.MaxTurns}일 · {where}", labelStyle);
            GUILayout.Label($"체력 {s.Health:0}/{s.MaxHealth:0} · 배고픔 {s.Hunger:0} · 갈증 {s.Thirst:0} · 전력 {s.Power:0}% · 손전등 {s.FlashlightCharge:0}%", smallStyle);
            var city = CityDirector.Instance;
            if (city != null) GUILayout.Label($"남은 탐험 시간 {Mathf.Max(0, city.TimeLeft):0}초" + (city.IsRedNight ? " · 붉은 밤" : ""), smallStyle);
        }

        GUILayout.Space(8);
        GUILayout.Label("무제한 (처음에 모두 켜짐)", headStyle);
        AdminMode.Vitals = GUILayout.Toggle(AdminMode.Vitals, " 체력·스태미나·체온: 피해를 받아도 죽지 않는다, 스테미너·체온이 줄지 않는다", toggleStyle);
        AdminMode.Upkeep = GUILayout.Toggle(AdminMode.Upkeep, " 배고픔·갈증·전력: 하루가 지나도 줄지 않는다", toggleStyle);
        AdminMode.Items = GUILayout.Toggle(AdminMode.Items, " 아이템·재료·내구도: 써도 줄지 않는다, 재료 없이 제작·제련, 연료 없이 발전기, 손전등 배터리·새총 돌 무한", toggleStyle);
        AdminMode.Expedition = GUILayout.Toggle(AdminMode.Expedition, " 탐험 시간: 제한시간이 멈춰 붉은 밤이 오지 않는다", toggleStyle);

        bool inGame = gm != null && s != null && PlayerController.Instance != null && !gm.IsGameOver && !gm.IsTransitioning;

        GUILayout.Space(8);
        GUILayout.Label("아이템·상태", headStyle);
        GUI.enabled = inGame;
        if (GUILayout.Button("모든 아이템 1개씩 받기 (들 수 없는 것은 창고로)", buttonStyle)) GiveAll(s);
        if (GUILayout.Button("체력·배고픔·갈증·전력·손전등·체온 가득 채우기", buttonStyle)) Fill(s);
        GUI.enabled = true;

        GUILayout.Space(8);
        GUILayout.Label("날짜 이동 (방공호에서만)", headStyle);
        GUILayout.Label("게임의 하루 넘기기를 그대로 거친다 (목적지 열림·날씨·적 속도가 그날에 맞는다). 3일차 이상으로 가면 처음 안내는 끝낸 것으로 한다. 앞으로만 간다.", smallStyle);
        bool canJump = CanJump(gm);
        GUILayout.BeginHorizontal();
        GUI.enabled = canJump;
        if (GUILayout.Button("+1일", buttonStyle)) JumpTo(gm, s.Turn + 1);
        DayButton(gm, s, canJump, 35, "35일차 (한파 시작)");
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        DayButton(gm, s, canJump, 67, "67일차 (102동)");
        DayButton(gm, s, canJump, 99, "99일차");
        GUILayout.EndHorizontal();
        GUI.enabled = true;

        GUILayout.Space(8);
        GUILayout.Label("날씨 (도시: 지금 바꾼다 · 방공호: 다음 탐험)", headStyle);
        GUILayout.BeginHorizontal();
        GUI.enabled = gm != null && !gm.IsTransitioning;
        WeatherButton(WeatherKind.Clear);
        WeatherButton(WeatherKind.Fog);
        WeatherButton(WeatherKind.Rain);
        WeatherButton(WeatherKind.Snow);
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (note != null && Time.unscaledTime < noteUntil)
        {
            GUILayout.Space(6);
            GUILayout.Label(note, labelStyle);
        }
    }

    void DayButton(GameManager gm, GameState s, bool canJump, int day, string text)
    {
        GUI.enabled = canJump && s != null && day > s.Turn;
        if (GUILayout.Button(text, buttonStyle)) JumpTo(gm, day);
        GUI.enabled = canJump;
    }

    void WeatherButton(WeatherKind kind)
    {
        if (!GUILayout.Button(Weather.Name(kind), buttonStyle)) return;
        Weather.Force(kind);
        Note(Weather.Instance != null ? $"날씨를 '{Weather.Name(kind)}'(으)로 바꿨다" : $"다음 탐험 날씨: {Weather.Name(kind)}");
    }

    // ---------- 기능 ----------

    // 가벼운 것부터 소지품에 넣고, 들 수 있는 무게를 넘는 것은 창고에 넣는다. 화로는 아이템이 아니라 방공호에 설치하는 것이라 뺀다
    void GiveAll(GameState s)
    {
        int hand = 0, box = 0;
        foreach (var def in ItemDatabase.Items.Values.OrderBy(d => d.Weight).ToList())
        {
            if (def.Id == ItemDatabase.FurnaceId) continue;
            if (s.CanCarry(def.Id)) { s.Carried.Add(def.Id); hand++; }
            else { s.Storage.Add(def.Id); box++; }
        }
        s.SyncHotbar();
        Note($"아이템 {hand + box}종을 받았다 (소지품 {hand} · 창고 {box})");
    }

    void Fill(GameState s)
    {
        s.Health = s.MaxHealth;
        s.Hunger = 100f;
        s.Thirst = 100f;
        s.Power = 100f;
        s.FlashlightCharge = 100f;
        if (ColdExposure.Instance != null) ColdExposure.Instance.Warm(100f);
        Note("상태를 가득 채웠다");
    }

    static bool CanJump(GameManager gm) =>
        gm != null && gm.State != null && gm.InShelter && PlayerController.Instance != null && !gm.IsGameOver && !gm.IsTransitioning && !gm.IsDying;

    // day일차가 될 때까지 하루씩 넘긴다 (GameManager.AdvanceTurn: 배고픔·갈증·전력 소모와 굶주림 피해는 무제한 묶음을 따른다).
    // 마지막 날을 넘기면 게임이 엔딩을 띄운다. 끝나면 저장한다 (방공호의 새 목적지 알림은 ShelterExit가 1초 안에 띄운다)
    void JumpTo(GameManager gm, int day)
    {
        if (!CanJump(gm)) return;
        var s = gm.State;
        if (day <= s.Turn) return;
        // 목적지는 처음 안내의 첫 귀환을 마쳐야 열린다 (Destinations.Unlocked). 안내가 없던 옛 저장(3일차 이후)과 같은 규칙으로 끝낸 것으로 한다
        if (day >= 3 && s.TutorialStep < Tutorial.Steps.Length) s.TutorialStep = Tutorial.Steps.Length;
        int from = s.Turn;
        while (s.Turn < day)
            if (!gm.AdvanceTurn(quiet: true)) return; // 죽었거나 마지막 날을 넘겼다: 게임이 처리한다
        gm.SaveGame();
        Note($"{from}일차 → {s.Turn}일차");
    }
}
#endif
