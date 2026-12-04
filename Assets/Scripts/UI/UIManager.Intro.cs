using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 시작 화면 (사용자 12-04): 'Made with Unity' 다음, 게임을 켤 때마다 한 번 'Team_31'이 거친 결로 나타나고
// 'Bunker Lab'이 붓으로 한 글자씩 써진 뒤(뒤로 장미색 먹이 번진다) 서서히 걷히며 메인 메뉴가 드러난다. 약 7.6초, 아무 키나 누르면 건너뛴다.
// 글씨는 나눔붓글씨(OFL)로 미리 그린 시간 지도 그림(Resources/Intro/BunkerLab_WriteOn.png)과 BunkerLab/UIWriteOn 셰이더로 그린다.
// 게임 중 메인 메뉴로 돌아올 때는 나오지 않는다. 에디터에서는 다른 시험이 막히지 않게 기본으로 끄고, 메뉴 'BunkerLab/시작 화면 에디터에서도 보기'로 켠다
public partial class UIManager
{
    static bool introPlayed;
    // 촬영 하네스 등에서 에디터 설정과 상관없이 보이게 할 때
    public static bool ForceIntro;
    // 촬영용: 0보다 크면 한 프레임에 이만큼(초)씩만 흐른다 (프레임마다 사진을 찍어도 일정한 간격의 영상이 되게)
    public static float IntroDebugStep;
    public bool IsIntroPlaying { get; private set; }

    // 시간표 (초)
    const float IntroBgIn = 0.7f;                         // Unity 시작 화면 바탕색 → 더 어두운 바탕
    const float IntroTeamStart = 0.5f, IntroTeamSpan = 1.3f;
    const float IntroWriteStart = 1.4f, IntroWriteSpan = 3.8f;
    const float IntroBleedFrom = 1.8f, IntroBleedTo = 5.6f;
    const float IntroOutStart = 6.6f, IntroOutSpan = 1.0f; // 걷히며 메인 메뉴가 드러난다
    const float IntroSkipSpan = 0.35f;
    static readonly Color IntroSplashBg = new Color(0.137f, 0.122f, 0.125f, 1f); // Player Settings의 시작 화면 바탕색
    static readonly Color IntroBg = new Color(0.045f, 0.040f, 0.040f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetIntro() => introPlayed = false;

#if UNITY_EDITOR
    const string IntroEditorPref = "BunkerLab.StartupIntroInEditor";
    const string IntroMenu = "BunkerLab/시작 화면 에디터에서도 보기";

    [UnityEditor.MenuItem(IntroMenu)]
    static void ToggleIntroInEditor() => UnityEditor.EditorPrefs.SetBool(IntroEditorPref, !UnityEditor.EditorPrefs.GetBool(IntroEditorPref, false));

    [UnityEditor.MenuItem(IntroMenu, true)]
    static bool ToggleIntroInEditorCheck()
    {
        UnityEditor.Menu.SetChecked(IntroMenu, UnityEditor.EditorPrefs.GetBool(IntroEditorPref, false));
        return true;
    }
#endif

    // 메인 메뉴 씬이 처음 열릴 때 한 번 (OnSceneLoaded)
    void MaybePlayIntro()
    {
        if (introPlayed) return;
        introPlayed = true;
#if UNITY_EDITOR
        if (!ForceIntro && !UnityEditor.EditorPrefs.GetBool(IntroEditorPref, false)) return;
#endif
        var tex = Resources.Load<Texture2D>("Intro/BunkerLab_WriteOn");
        var shader = Shader.Find("BunkerLab/UIWriteOn");
        if (tex == null || shader == null) { Debug.LogWarning("시작 화면: 그림이나 셰이더가 없어 건너뜀"); return; }
        StartCoroutine(PlayIntro(tex, shader));
    }

    IEnumerator PlayIntro(Texture2D tex, Shader shader)
    {
        IsIntroPlaying = true;

        // 메뉴 위에 따로 그리는 캔버스 (메뉴 판·로딩 화면보다 위, 누름도 막는다)
        var go = new GameObject("StartupIntro", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var group = go.GetComponent<CanvasGroup>();
        var rt = (RectTransform)go.transform;

        var bg = NewRect("Bg", rt).gameObject.AddComponent<Image>();
        Stretch(bg.rectTransform);
        bg.color = IntroSplashBg;
        bg.raycastTarget = true;

        // 'Bunker Lab': 그림은 1080p 기준 픽셀 크기로 만들었다. 가운데에서 조금 아래
        var title = NewRect("Title", rt).gameObject.AddComponent<RawImage>();
        Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -22), new Vector2(tex.width, tex.height));
        title.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        title.texture = tex;
        title.raycastTarget = false;
        var mat = new Material(shader) { name = "IntroWriteOn" };
        mat.SetFloat("_Progress", 0f);
        mat.SetFloat("_Bleed", 0f);
        title.material = mat;

        // 'Team_31': 글자 윗선(그림 위 여백 64px 아래) 위 70px에 거친 결로
        float glyphTop = -22 + tex.height * 0.5f - 64;
        var team = NewText(rt, Spaced("Team_31"), 45, TextAnchor.MiddleCenter, new Color(0.62f, 0.60f, 0.57f, 0.9f), FontNotice);
        Place(team.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, glyphTop + 70), new Vector2(900, 70));
        team.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        var teamGrain = new GrainText(team);
        teamGrain.Set(-0.1f);

        float t = 0f, outAt = IntroOutStart, outSpan = IntroOutSpan;
        bool skipped = false;
        while (true)
        {
            // 아무 키·마우스 단추·패드 단추나 누르면 바로 걷힌다
            if (!skipped && t > 0.15f && t < outAt && AnyIntroSkipInput())
            {
                skipped = true;
                outAt = t;
                outSpan = IntroSkipSpan;
            }
            bg.color = Color.Lerp(IntroSplashBg, IntroBg, Ease(Mathf.Clamp01(t / IntroBgIn)));
            teamGrain.Set(RevealAt(t, IntroTeamStart, IntroTeamSpan));
            mat.SetFloat("_Progress", Mathf.Clamp((t - IntroWriteStart) / IntroWriteSpan, 0f, 1.02f));
            mat.SetFloat("_Bleed", Smooth01((t - IntroBleedFrom) / (IntroBleedTo - IntroBleedFrom)));
            float k = Mathf.Clamp01((t - outAt) / outSpan);
            group.alpha = 1f - Smooth01(k);
            if (k >= 1f) break;
            yield return null;
            t += IntroDebugStep > 0f ? IntroDebugStep : Mathf.Min(Time.unscaledDeltaTime, 0.1f); // 첫 프레임 로딩 끊김에 글씨가 건너뛰지 않게
        }

        Destroy(mat);
        Destroy(go);
        IsIntroPlaying = false;
    }

    static float Smooth01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    static bool AnyIntroSkipInput()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;
        var pad = Gamepad.current;
        if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) return true;
        return false;
    }
}
