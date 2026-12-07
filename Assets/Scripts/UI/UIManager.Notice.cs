using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

// 알림·힌트·일차 제목 (UI 개편 1, 2026-12-03). 참고 영상('해변 도시 건설 부지')처럼 글이 먹 번진 자국 위에 거친 결로 스며 나온다.
// - 알림(위 가운데): 검은 띠 대신 상태 판·손전등 줄과 같은 먹 자국. 힌트·할 일 완료처럼 머리글이 있는 알림은 '✦ 힌트'를 위에 작게 둔다
// - 일차 제목(왼쪽 가운데): 씬에 들어와 화면이 밝아지면 한 번 '✦ 장소 / N 일 차'
// - 잠든 동안 날짜 화면의 'N일차'(UIManager.Rest)도 같은 글꼴·결로 나타난다
// 글꼴은 나눔명조(FontNotice). 나타날 때: 자국이 스며 나오고(0.35초) → 머리글이 서서히 → 큰 글이 왼쪽부터 거친 결로 채워진다(UIGrainText 셰이더).
// 사라질 때는 함께 흐려진다
public partial class UIManager
{
    // ---------- 거친 결로 나타나는 글 ----------
    static Shader grainShader;
    static bool grainShaderMissing;

    // 글 하나에 셰이더 재질을 하나 붙이고, 나타난 정도(-0.1 = 안 보임 ~ 1.1 = 다 보임)와 글의 화면 가로 범위를 넣는다.
    // 셰이더를 못 찾으면 아무것도 하지 않는다 (글은 그냥 보인다)
    sealed class GrainText
    {
        readonly UnityEngine.UI.Text text;
        readonly Material mat;

        public GrainText(UnityEngine.UI.Text text)
        {
            this.text = text;
            if (grainShader == null && !grainShaderMissing)
            {
                grainShader = Shader.Find("BunkerLab/UIGrainText");
                grainShaderMissing = grainShader == null;
            }
            if (grainShader == null) return;
            mat = new Material(grainShader) { name = "GrainText" };
            mat.SetTexture("_GrainTex", UIStyle.GrainTex);
            text.material = mat;
            Set(1.1f);
        }

        public void Set(float reveal)
        {
            if (mat == null) return;
            var rt = text.rectTransform;
            var r = rt.rect;
            float w = Mathf.Min(text.preferredWidth, r.width);
            int column = (int)text.alignment % 3; // 0 왼쪽, 1 가운데, 2 오른쪽 정렬
            float left = column == 0 ? r.xMin : column == 2 ? r.xMax - w : r.center.x - w * 0.5f;
            // 화면 픽셀로 바꾼다 (오버레이 캔버스는 카메라 없이)
            var canvas = text.canvas;
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float a = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(new Vector3(left, 0, 0))).x;
            float b = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(new Vector3(left + w, 0, 0))).x;
            mat.SetVector("_RevealX", new Vector4(a, b, 0, 0));
            mat.SetFloat("_Reveal", reveal);
            mat.SetFloat("_GrainScale", 1.8f * Mathf.Max(0.5f, Screen.height / 1080f));
        }
    }

    // 나타나는 시간표 (초): 자국 0~0.35, 머리글 0.15~0.5, 큰 글은 start부터 span 동안 왼쪽에서 오른쪽으로
    static float InkIn(float t) => Ease(Mathf.Clamp01(t / 0.35f));
    static float HeadIn(float t) => Ease(Mathf.Clamp01((t - 0.15f) / 0.35f));
    static float RevealAt(float t, float start, float span) => (t - start) / span * 1.2f - 0.1f;
    static readonly Color InkColor = new Color(0.012f, 0.011f, 0.010f, 1f); // 거의 검정 (푸른 기가 섞이면 따뜻한 방에서 보랏빛으로 보였다)
    static readonly Color HeadPale = new Color(0.82f, 0.79f, 0.73f, 1f);

    // 큰 제목은 글자 사이를 넓힌다 (uGUI 글에는 자간이 없어 빈칸을 넣는다). 숫자끼리는 붙여 둔다 ('12 일 차')
    static string Spaced(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length * 2);
        for (int i = 0; i < s.Length; i++)
        {
            if (i > 0 && !(char.IsDigit(s[i - 1]) && char.IsDigit(s[i]))) sb.Append(' ');
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    // 먹 자국 + 머리글 줄(별 + 글)을 만든다. 머리글 줄은 부모 위쪽에 붙는다
    Image NoticeInk(RectTransform parent, Vector2 growMin, Vector2 growMax)
    {
        var ink = NewRect("Ink", parent).gameObject.AddComponent<Image>();
        Stretch(ink.rectTransform);
        ink.rectTransform.offsetMin = growMin;
        ink.rectTransform.offsetMax = growMax;
        ink.sprite = UIStyle.InkWash;
        ink.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0);
        ink.raycastTarget = false;
        return ink;
    }

    // ---------- 알림 (위 가운데) ----------
    // 창 안 알림 띠(SyncNoticeBand)와 하네스는 숨긴 toastText의 원문을 그대로 읽는다
    Image toastInk, toastStar;
    RectTransform toastHeadRow;
    UnityEngine.UI.Text toastHead, toastBody;
    GrainText toastGrain;
    float toastAge;
    Color toastHeadColor;
    const float ToastHeadHeight = 30f;
    const float ToastMaxWidth = 980f, ToastMinWidth = 220f, ToastHeight = 46f;
    // '<color=#d8a523>힌트</color>  본문' 처럼 앞에 색 입힌 짧은 말이 있으면 그 말을 머리글로 뗀다 (힌트·할 일 완료)
    static readonly Regex ToastHeadRx = new Regex(@"^<color=(#[0-9A-Fa-f]{6,8})>([^<]{1,16})</color>\s+([\s\S]+)$");

    void BuildToast(Transform h)
    {
        var toast = NewRect("Toast", h);
        Place(toast, new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(520, ToastHeight));
        toastRect = toast;
        toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0;
        toastGroup.blocksRaycasts = false;
        toastInk = NoticeInk(toast, new Vector2(-150, -46), new Vector2(150, 40));
        toastText = NewText(toast, "", 20, TextAnchor.MiddleCenter, Text);
        toastText.enabled = false; // 원문만 담는다 (그리지 않는다)
        toastHeadRow = NewRect("Head", toast);
        toastHeadRow.anchorMin = new Vector2(0, 1);
        toastHeadRow.anchorMax = new Vector2(1, 1);
        toastHeadRow.pivot = new Vector2(0.5f, 1);
        toastHeadRow.offsetMin = new Vector2(0, -ToastHeadHeight);
        toastHeadRow.offsetMax = Vector2.zero;
        toastHead = NewText(toastHeadRow, "", 17, TextAnchor.MiddleCenter, Accent, FontNotice);
        Stretch(toastHead.rectTransform);
        toastHead.horizontalOverflow = HorizontalWrapMode.Overflow;
        toastStar = NewRect("Star", toastHeadRow).gameObject.AddComponent<Image>();
        Place(toastStar.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22));
        toastStar.sprite = UIStyle.Sparkle;
        toastStar.raycastTarget = false;
        toastHeadRow.gameObject.SetActive(false);
        toastBody = NewText(toast, "", 22, TextAnchor.MiddleCenter, Text, FontNotice);
        Stretch(toastBody.rectTransform, 24, 4);
        toastBody.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.85f);
        toastGrain = new GrainText(toastBody);
    }

    public void ShowMessage(string text, float duration = 2.5f)
    {
        // 떠 있는 같은 알림을 다시 띄우면 시간만 늘린다 (처음부터 다시 나타나지 않는다)
        bool again = text == toastText.text && toastTimer > 0;
        toastText.text = text;
        toastTimer = duration;
        if (again) return;
        toastAge = 0;
        var m = ToastHeadRx.Match(text);
        toastHeadRow.gameObject.SetActive(m.Success);
        if (m.Success)
        {
            toastHead.text = m.Groups[2].Value;
            if (!ColorUtility.TryParseHtmlString(m.Groups[1].Value, out toastHeadColor)) toastHeadColor = Accent;
            toastBody.text = m.Groups[3].Value;
        }
        else toastBody.text = text;
        FitToast();
    }

    // 알림을 글에 맞게 줄인다: 한 줄이면 글 너비만큼, 길면 최대 너비에서 줄을 접고 높이를 늘린다. 머리글이 있으면 그만큼 위로 키운다
    void FitToast()
    {
        if (toastRect == null) return;
        float need = toastBody.preferredWidth + 60f;
        float w = Mathf.Clamp(need, ToastMinWidth, ToastMaxWidth), h = ToastHeight;
        if (need > ToastMaxWidth)
        {
            var settings = toastBody.GetGenerationSettings(new Vector2(ToastMaxWidth - 48f, 0));
            h = Mathf.Max(ToastHeight, toastBody.cachedTextGeneratorForLayout.GetPreferredHeight(toastBody.text, settings) / toastBody.pixelsPerUnit + 18f);
        }
        bool head = toastHeadRow.gameObject.activeSelf;
        float hh = head ? ToastHeadHeight : 0f;
        toastRect.sizeDelta = new Vector2(w, h + hh);
        toastBody.rectTransform.offsetMax = new Vector2(-24, -4 - hh);
        if (head) toastStar.rectTransform.anchoredPosition = new Vector2(-(toastHead.preferredWidth * 0.5f + 16f), 0);
    }

    // ---------- 나중에 띄우는 알림 ----------
    // 화면에 보일 수 있을 때 띄울 알림. 바로 띄우면 출발·복귀 연출(HUD가 꺼짐)과 로딩에 가려지거나, 같은 순간 뜨는 다른 알림에 덮여 보이지 않는 것
    // (할 일 완료, 잡상인 힌트, 키 가이드 힌트)을 미뤄 둔다 (2026-12-06 점검). 떠 있는 알림이 없고, 화면이 밝고, 알림을 가리는 창(탐험 일지·패치 노트)·
    // 컷씬이 없고, 라디오 자막이 나오는 중이 아닐 때 하나씩 띄운다. wanted가 있으면 띄울 때 다시 물어 false면 버린다 (예: 그새 Tip을 껐다).
    // 띄운 뒤에도 지켜본다: 실제로 LaterSeenSeconds만큼 보이기 전에 다른 알림에 덮이거나 가려진 채 끝나면 맨 앞에 다시 넣어 다음 빈틈에 또 띄운다
    // (검수: 키 가이드 힌트가 0.8초 뒤 라디오 자막에, 줍기 완료가 다음 '획득'에 덮여 그 저장에서 다시 볼 수 없었다). 충분히 보였으면 onSeen을 부른다.
    // 메인 메뉴로 나가거나 새 게임·이어하기를 하면 버린다 (다른 판에 묵은 알림이 뜨지 않게)
    readonly List<(string text, float duration, Action onShow, Func<bool> wanted, Action onSeen)> laterMessages = new List<(string, float, Action, Func<bool>, Action)>();
    (string text, float duration, Action onShow, Func<bool> wanted, Action onSeen)? laterShown; // 띄우고 지켜보는 중인 것
    float laterVisible; // 그 알림이 실제로 보인 시간 (초)
    const float LaterSeenSeconds = 2f; // 이만큼 보였으면 본 것으로 친다 (글이 다 드러나는 데 약 1.1초)

    public void ShowMessageLater(string text, float duration = 2.5f, Action onShow = null, Func<bool> wanted = null, Action onSeen = null) =>
        laterMessages.Add((text, duration, onShow, wanted, onSeen));

    // 지금 떠 있는(또는 마지막으로 띄운) 알림 글
    public string CurrentMessage => toastText != null ? toastText.text : "";

    public void ClearLaterMessages()
    {
        laterMessages.Clear();
        laterShown = null;
    }

    // 지금 알림이 화면에 보일 수 있는가: HUD가 켜져 있고, 화면이 밝고, 알림을 가리는 창(탐험 일지·패치 노트)·컷씬·일시정지가 없다.
    // 소지품·제작대·트럭·일반 창은 제 알림 띠(SyncNoticeBand)로 같은 글을 보여 주므로 보이는 것으로 친다
    bool ToastCanBeSeen(GameManager gm) =>
        gm != null && !gm.IsTransitioning && !gm.IsGameOver && !IsPaused && hud != null && hud.activeSelf
        && FadeAlpha < 0.25f && (loadingRoot == null || !loadingRoot.activeSelf) && !IsCutscenePlaying && !IsJournalOpen && !IsPatchNotesOpen;

    void UpdateLaterMessages()
    {
        var gm = GameManager.Instance;
        // 1) 띄운 것을 지켜본다
        if (laterShown.HasValue)
        {
            var cur = laterShown.Value;
            if (toastText != null && toastText.text == cur.text && toastTimer > 0)
            {
                if (ToastCanBeSeen(gm)) laterVisible += Time.unscaledDeltaTime;
                if (laterVisible >= LaterSeenSeconds)
                {
                    laterShown = null;
                    cur.onSeen?.Invoke();
                }
            }
            else
            {
                // 충분히 보이기 전에 다른 글로 바뀌었거나, 가려진 채 시간이 다 됐다: 다음 빈틈에 다시
                laterShown = null;
                laterMessages.Insert(0, cur);
            }
        }
        // 2) 다음 것을 띄운다
        if (laterShown.HasValue || laterMessages.Count == 0 || toastTimer > 0) return;
        // 화면이 아직 어둡거나(로딩·검은 막), 알림을 가리는 창·컷씬이 떠 있거나, 라디오 자막이 이어지는 동안은 기다린다
        // (검수: 복귀 완료는 탐험 일지 밑에 깔렸고, 라디오 완료는 0.8초 뒤 첫 자막에 덮였다)
        if (!ToastCanBeSeen(gm) || Radio.SubtitlesOnAir) return;
        var m = laterMessages[0];
        laterMessages.RemoveAt(0);
        if (m.wanted != null && !m.wanted()) return; // 이제는 띄우지 않는다 (다음 것은 다음 프레임에)
        ShowMessage(m.text, m.duration);
        laterShown = m;
        laterVisible = 0f;
        m.onShow?.Invoke();
    }

    void UpdateToast()
    {
        float dt = Time.unscaledDeltaTime;
        if (toastTimer > 0)
        {
            toastTimer -= dt;
            toastAge += dt;
            toastGroup.alpha = Mathf.Clamp01(toastTimer * 2); // 사라질 때: 마지막 0.5초 동안 함께 흐려진다
        }
        if (toastGroup.alpha <= 0) return;
        float ink = InkIn(toastAge);
        toastInk.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.88f * ink);
        toastInk.rectTransform.localScale = Vector3.one * (1.04f - 0.04f * ink);
        float head = HeadIn(toastAge);
        toastHead.color = new Color(toastHeadColor.r, toastHeadColor.g, toastHeadColor.b, head);
        toastStar.color = new Color(1, 1, 1, head * 0.9f);
        toastGrain.Set(RevealAt(toastAge, 0.3f, 0.8f));
    }

    // ---------- 일차 제목 (왼쪽 가운데) ----------
    // 방공호·탐험 목적지에 들어와 로딩 화면과 검은 막이 걷히면 한 번 (메인 메뉴·컷씬 제외). DayBannerHold초 뒤 DayBannerFade초에 걸쳐 흐려진다
    RectTransform dayBannerRoot;
    CanvasGroup dayBannerGroup;
    Image dayBannerInk, dayBannerStar;
    UnityEngine.UI.Text dayBannerHead, dayBannerBig;
    GrainText dayBannerGrain;
    float dayBannerAge = -1f;
    string dayBannerPending;
    const float DayBannerHold = 3.6f, DayBannerFade = 0.8f;

    void BuildDayBanner(Transform h)
    {
        dayBannerRoot = NewRect("DayBanner", h);
        Place(dayBannerRoot, new Vector2(0, 0.5f), new Vector2(150, 90), new Vector2(620, 150));
        dayBannerGroup = dayBannerRoot.gameObject.AddComponent<CanvasGroup>();
        dayBannerGroup.alpha = 0;
        dayBannerGroup.blocksRaycasts = false;
        dayBannerInk = NoticeInk(dayBannerRoot, new Vector2(-130, -36), new Vector2(40, 26));
        dayBannerStar = NewRect("Star", dayBannerRoot).gameObject.AddComponent<Image>();
        Place(dayBannerStar.rectTransform, new Vector2(0, 1), new Vector2(4, -4), new Vector2(26, 26));
        dayBannerStar.sprite = UIStyle.Sparkle;
        dayBannerStar.raycastTarget = false;
        dayBannerHead = NewText(dayBannerRoot, "", 21, TextAnchor.MiddleLeft, HeadPale, FontNotice);
        Place(dayBannerHead.rectTransform, new Vector2(0, 1), new Vector2(38, -3), new Vector2(560, 28));
        dayBannerHead.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);
        dayBannerBig = NewText(dayBannerRoot, "", 70, TextAnchor.MiddleLeft, Text, FontNotice);
        Place(dayBannerBig.rectTransform, new Vector2(0, 1), new Vector2(0, -38), new Vector2(620, 104));
        dayBannerBig.horizontalOverflow = HorizontalWrapMode.Overflow;
        dayBannerBig.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.85f);
        dayBannerGrain = new GrainText(dayBannerBig);
        dayBannerRoot.gameObject.SetActive(false);
    }

    // OnSceneLoaded가 부른다. 장소 이름: 탐험 목적지는 그 이름, 방공호는 '방공호'. 그 밖의 씬이면 띄우지 않는다
    void RequestDayBanner(string sceneName)
    {
        var d = Destinations.ForScene(sceneName);
        dayBannerPending = d != null ? d.Name : sceneName == GameManager.ShelterScene ? "방공호" : null;
        dayBannerAge = -1f;
        if (dayBannerRoot != null) dayBannerRoot.gameObject.SetActive(false);
    }

    void UpdateDayBanner(GameManager gm, GameState s)
    {
        if (dayBannerRoot == null) return;
        if (dayBannerPending != null)
        {
            // 전환·로딩 화면·검은 막·컷씬·일시정지가 모두 걷힌 뒤 시작한다
            bool clear = !gm.IsTransitioning && FadeAlpha < 0.25f && (loadingRoot == null || !loadingRoot.activeSelf) && !IsCutscenePlaying && !IsPaused;
            if (!clear) return;
            dayBannerHead.text = dayBannerPending;
            dayBannerBig.text = Spaced($"{Mathf.Max(1, s.Turn)}일차");
            dayBannerPending = null;
            dayBannerAge = 0;
            dayBannerRoot.gameObject.SetActive(true);
        }
        if (dayBannerAge < 0) return;
        dayBannerAge += Time.unscaledDeltaTime;
        float t = dayBannerAge;
        float fade = t > DayBannerHold ? Mathf.Clamp01(1 - (t - DayBannerHold) / DayBannerFade) : 1f;
        dayBannerGroup.alpha = fade;
        float ink = InkIn(t);
        dayBannerInk.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.8f * ink);
        dayBannerInk.rectTransform.localScale = Vector3.one * (1.04f - 0.04f * ink);
        float head = HeadIn(t);
        dayBannerHead.color = new Color(HeadPale.r, HeadPale.g, HeadPale.b, head);
        dayBannerStar.color = new Color(1, 1, 1, head * 0.9f);
        dayBannerGrain.Set(RevealAt(t, 0.35f, 0.9f));
        if (fade <= 0)
        {
            dayBannerAge = -1f;
            dayBannerRoot.gameObject.SetActive(false);
        }
    }
}
