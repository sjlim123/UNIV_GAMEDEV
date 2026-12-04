using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 엔딩 연출 (2026-12-04, 사용자 "지금 게임처럼 먼저 코드로 만들고 다듬어 나간다"): 인트로 컷씬처럼 엔진 안에서 실시간으로,
// 다만 따로 씬을 짓지 않고 플레이어가 돌아다니던 도시(City 씬) 그대로를 무대로 쓴다.
//  · 탈출 성공 (EndingDirector.Escape.cs): 트럭이 마당을 빠져나와 해치 사거리 → 북쪽 길 → 검문소 철조망을 뚫고 북쪽 터널로. 감염자 떼가 쫓다 멈추고, 도시 위로 새벽이 밝는다
//  · 탈출 실패 (EndingDirector.Fail.cs): 100일째 밤, 방공호 해치 앞에서 카메라가 솟아오르며 네 갈래 길로 감염자 떼가 몰려들고, 문을 두드리다 암전
// 화면이 검을 때 시작해(GameManager.EndingRoutine) 준비(플레이어 감추기·게임 좀비 치우기·감염자 떼 짓기)를 마친 뒤 밝히고,
// 끝나면 소리와 화면을 어둡게 한 뒤 onDone을 부른다. Esc: 건너뛰기. 글(제목·날짜)은 끝 화면(UIManager.ShowEndScreen)이 쓴다
public partial class EndingDirector : MonoBehaviour
{
    public static EndingDirector Instance { get; private set; }

    EndingKind kind;
    System.Action onDone;
    bool playing, finishing;
    float clock;               // 연출 시작부터 (초)
    Camera cam;
    Vector3 camPos, camLook;
    float camFov = 45f, handheld = 0.4f, shake;
    readonly List<EndingZombie> crowd = new List<EndingZombie>();
    Transform crowdRoot;
    GameObject hintCanvas;
    CanvasGroup hintGroup;

    // 장면의 빛·안개 (연출이 매 프레임 정한다: 날씨·붉은 밤이 남긴 값을 덮는다)
    Color fogColor = new Color(0.16f, 0.17f, 0.17f), ambient = new Color(0.27f, 0.29f, 0.31f);
    float fogDensity = 0.03f;
    readonly List<Light> moons = new List<Light>();
    readonly List<Color> moonColor = new List<Color>();
    readonly List<float> moonIntensity = new List<float>();
    readonly List<Quaternion> moonRot = new List<Quaternion>();

    // 감염자 목소리: 소리를 낼 자리를 무리 속에서 골라 3D로 (무리 전체가 소리를 내면 목소리 수를 넘는다)
    readonly List<AudioSource> voices = new List<AudioSource>();
    float voiceTimer, voiceRate = 2f;
    AudioSource wind, rumble;
    float windVol = 0.32f, rumbleVol, audioFade = 1f; // 바람·우르릉 음량 (연출이 정한다). audioFade: 끝날 때 0으로
    Coroutine fadeIn;                                 // 시작할 때 밝아지는 화면 (Esc로 끝내면 멈춘다)

    public static bool Begin(EndingKind kind, System.Action onDone)
    {
        var go = new GameObject("EndingDirector");
        var d = go.AddComponent<EndingDirector>();
        d.kind = kind;
        d.onDone = onDone;
        Instance = d;
        d.StartCoroutine(d.Run());
        return true;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    IEnumerator Run()
    {
        var gm = GameManager.Instance;
        if (gm.UI.FadeAlpha < 0.99f) yield return gm.UI.Fade(1, 0.5f);
        gm.UI.SetRedNight(0);
        var pc = PlayerController.Instance;
        MakeCamera(pc != null && pc.cameraRoot != null ? pc.cameraRoot.GetComponent<Camera>() : Camera.main);
        PrepareWorld();
        CaptureLook();
        crowdRoot = new GameObject("EndingCrowd").transform;
        if (kind == EndingKind.Escape) yield return PrepareEscape();
        else yield return PrepareFail();
        BuildAudio();
        BuildHint();
        gm.UI.SetLetterbox(true);
        playing = true;
        clock = 0f;
        if (kind == EndingKind.Escape) BeginEscape(); else BeginFail();
        ApplyCamera(0f);
        ApplyLook();
        fadeIn = StartCoroutine(gm.UI.Fade(0, kind == EndingKind.Escape ? 0.9f : 2.2f));
        yield return fadeIn;
        fadeIn = null;
    }

    // 도시를 무대로: 플레이어(몸·손·손전등·발소리)를 감추고, 게임 좀비·들개·잡상인을 치우고, 장면의 소리를 끈다 (트럭 엔진은 그대로)
    void PrepareWorld()
    {
        var pc = PlayerController.Instance;
        if (pc != null) pc.gameObject.SetActive(false);
        foreach (var z in FindObjectsByType<Zombie>(FindObjectsSortMode.None)) Destroy(z.gameObject);
        foreach (var a in FindObjectsByType<Animal>(FindObjectsSortMode.None)) Destroy(a.gameObject);
        foreach (var t in FindObjectsByType<Trader>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
        var truck = EndingTruck.Instance;
        var scene = gameObject.scene;
        foreach (var src in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (src.gameObject.scene != scene) continue;              // GameManager·UIManager 소리는 그대로
            if (truck != null && src.transform.IsChildOf(truck.transform)) continue;
            src.Stop();
        }
        // 날씨(안개 판·빗줄기·눈)는 걷는다: 엔딩은 늘 맑은 밤. 안개·하늘빛은 연출이 덮는다 (LateUpdate)
        if (Weather.Instance != null) Destroy(Weather.Instance.gameObject);
    }

    void MakeCamera(Camera from)
    {
        var go = new GameObject("EndingCamera");
        cam = go.AddComponent<Camera>();
        if (from != null) cam.CopyFrom(from);
        cam.enabled = true;
        cam.tag = "MainCamera";
        cam.nearClipPlane = 0.08f;
        cam.farClipPlane = 900f;
        cam.useOcclusionCulling = false; // 굽힌 가림 정보는 길 높이 기준: 높이 올라간 카메라가 건물을 잘못 지운다
        cam.clearFlags = CameraClearFlags.SolidColor;
        var data = go.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (data == null) data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) l.enabled = false;
        go.AddComponent<AudioListener>();
        if (from != null) from.enabled = false;
    }

    void CaptureLook()
    {
        fogColor = RenderSettings.fogColor;
        // 날씨(안개·비 날)가 짙게 만든 안개는 쓰지 않는다: 엔딩은 늘 맑은 밤 (도시 빌더의 기본 0.03)
        fogDensity = Mathf.Clamp(RenderSettings.fogDensity, 0.02f, 0.03f);
        ambient = RenderSettings.ambientLight;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && l.enabled && l.gameObject.activeInHierarchy)
            {
                moons.Add(l); moonColor.Add(l.color); moonIntensity.Add(l.intensity); moonRot.Add(l.transform.rotation);
            }
        // 붉은 밤에 탈출했으면 장면 색이 붉게 남아 있다: 엔딩은 원래 밤 빛으로 (도시 빌더의 값)
        bool red = CityDirector.Instance != null && CityDirector.Instance.IsRedNight;
        if (red || fogColor.r > fogColor.g * 1.4f || RenderSettings.fogDensity > 0.035f) fogColor = new Color(0.16f, 0.17f, 0.17f);
        if (red || ambient.r > ambient.g * 1.4f) ambient = new Color(0.27f, 0.29f, 0.31f) * GameSettings.Brightness;
        for (int i = 0; i < moons.Count; i++)
            if (red || moonColor[i].r > moonColor[i].g * 1.4f)
            {
                moonColor[i] = new Color(0.55f, 0.62f, 0.75f);
                if (moons[i] != null) moons[i].color = moonColor[i]; // 붉은 달빛이 첫 장면부터 남지 않게
            }
    }

    // 지금 장면 모습 (연출이 매 프레임 덮어 쓴다)
    float lookFog = -1f, lookDawn;
    Color lookFogColor, lookAmbient;
    Material sky;

    void ApplyLook()
    {
        float density = lookFog > 0 ? lookFog : fogDensity;
        var fc = lookFogColor.a > 0 ? lookFogColor : fogColor;
        var amb = lookAmbient.a > 0 ? lookAmbient : ambient;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = density;
        RenderSettings.fogColor = fc;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = amb; // 잡아 둔 값은 이미 밝기 설정이 곱해져 있다. 연출이 정하는 값(lookAmbient)은 정할 때 곱한다
        if (cam != null)
        {
            if (lookDawn > 0.001f && sky != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.skybox = sky;
            }
            else
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = fc;
            }
        }
    }

    void Update()
    {
        if (!playing) return;
        float dt = Time.deltaTime;
        if (!finishing && EndingRun.SkipPressed())
        {
            EndingRun.Skipped = true;
            Finish(0.6f);
        }
        clock += dt;
        if (kind == EndingKind.Escape) UpdateEscape(dt); else UpdateFail(dt);
        for (int i = 0; i < crowd.Count; i++) if (crowd[i] != null) crowd[i].Tick(dt);
        UpdateVoices(dt);
        if (hintGroup != null)
        {
            var gm = GameManager.Instance;
            float want = clock > 1.5f && !finishing ? 0.55f : 0f;
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, want * (1f - gm.UI.FadeAlpha), dt * 2f);
        }
    }

    void LateUpdate()
    {
        if (!playing) return;
        ApplyCamera(Time.deltaTime);
        ApplyLook();
        // 바람·우르릉: 종류 음량(설정)과 끝날 때 줄임을 곱해 직접 맞춘다
        if (wind != null) wind.volume = windVol * GameSettings.CategoryVolume(SoundCategory.Ambient) * audioFade;
        if (rumble != null) rumble.volume = rumbleVol * GameSettings.CategoryVolume(SoundCategory.Ambient) * audioFade;
        // 연출 중에는 마우스 커서를 감춘다 (게임이 끝난 상태라 UIManager가 커서를 풀어 둔다. 끝 화면이 뜨면 다시 보인다)
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // 카메라: 연출이 정한 자리·시선 + 손으로 든 듯한 아주 작은 흔들림 + 충격 흔들림
    void ApplyCamera(float dt)
    {
        if (cam == null) return;
        shake = Mathf.MoveTowards(shake, 0f, dt * 0.8f);
        float t = Time.time;
        var jitter = new Vector3(Mathf.PerlinNoise(t * 0.35f, 1.3f) - 0.5f, Mathf.PerlinNoise(t * 0.31f, 7.1f) - 0.5f, 0f) * (0.09f * handheld)
                   + new Vector3(Mathf.PerlinNoise(t * 9f, 3f) - 0.5f, Mathf.PerlinNoise(t * 8f, 5f) - 0.5f, 0f) * (0.18f * shake);
        var rot = Quaternion.LookRotation((camLook - camPos).sqrMagnitude > 1e-6f ? camLook - camPos : Vector3.forward, Vector3.up);
        cam.transform.position = camPos + rot * jitter;
        cam.transform.rotation = rot * Quaternion.Euler(jitter.y * 6f, jitter.x * 6f, (Mathf.PerlinNoise(t * 0.2f, 9f) - 0.5f) * 1.2f * handheld);
        cam.fieldOfView = camFov;
    }

    // 끝: 소리·화면을 어둡게 하고 GameManager에 알린다
    void Finish(float fadeSeconds)
    {
        if (finishing) return;
        finishing = true;
        if (fadeIn != null) { StopCoroutine(fadeIn); fadeIn = null; } // 밝아지던 중이면 멈춘다 (두 페이드가 다투면 끝나지 않았다)
        StartCoroutine(FinishRoutine(fadeSeconds));
    }

    IEnumerator FinishRoutine(float fadeSeconds)
    {
        var gm = GameManager.Instance;
        var fadeOut = StartCoroutine(gm.UI.Fade(1, fadeSeconds));
        var et = EndingTruck.Instance;
        float m0 = et != null ? et.Master : 1f;
        for (float t = 0; t < fadeSeconds + 0.4f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Clamp01(t / (fadeSeconds + 0.4f));
            audioFade = k;
            if (et != null) et.SetMaster(m0 * k);
            yield return null;
        }
        audioFade = 0f;
        if (et != null) et.SetMaster(0f);
        yield return fadeOut;
        if (gm.UI.FadeAlpha < 0.99f) yield return gm.UI.Fade(1, 0.1f);
        if (kind == EndingKind.Fail && !EndingRun.Skipped) yield return FailAftermath();
        playing = false;
        foreach (var v in voices) if (v != null) v.Stop();
        if (wind != null) wind.Stop();
        if (rumble != null) rumble.Stop();
        if (hintCanvas != null) Destroy(hintCanvas);
        var cb = onDone;
        onDone = null;
        cb?.Invoke();
    }

    // ---------- 소리 ----------

    void BuildAudio()
    {
        wind = gameObject.AddComponent<AudioSource>();
        wind.clip = ProceduralAudio.Wind();
        wind.loop = true;
        wind.spatialBlend = 0f;
        wind.volume = 0f;
        wind.Play();
        rumble = gameObject.AddComponent<AudioSource>();
        rumble.clip = ProceduralAudio.Rumble();
        rumble.loop = true;
        rumble.spatialBlend = 0f;
        rumble.pitch = 0.6f;
        rumble.volume = 0f;
        rumble.Play();
        for (int i = 0; i < 10; i++)
        {
            var go = new GameObject("EndingVoice" + i);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            ProceduralAudio.Setup3D(src, 55f, 90);
            src.playOnAwake = false;
            voices.Add(src);
        }
    }

    // 카메라에서 가까운 감염자일수록 자주 소리를 낸다 (신음·울부짖음). rate: 1초에 몇 번
    void UpdateVoices(float dt)
    {
        if (crowd.Count == 0 || cam == null || finishing) return;
        voiceTimer -= dt * voiceRate;
        if (voiceTimer > 0f) return;
        voiceTimer = Random.Range(0.6f, 1.4f);
        AudioSource free = null;
        foreach (var v in voices) if (!v.isPlaying) { free = v; break; }
        if (free == null) return;
        EndingZombie pick = null;
        var cp = cam.transform.position;
        for (int tries = 0; tries < 6; tries++)
        {
            var z = crowd[Random.Range(0, crowd.Count)];
            if (z == null) continue;
            float dist = Vector3.Distance(z.transform.position, cp);
            if (dist < 50f && (pick == null || dist < Vector3.Distance(pick.transform.position, cp))) pick = z;
        }
        if (pick == null) return;
        AudioClip clip;
        float r = Random.value;
        if (pick.kind == ZombieKind.Normal) clip = r < 0.75f ? ZombieVoices.Groan() : ZombieVoices.Alert();
        else clip = EffectAudio.EnemyVoice(pick.kind, r < 0.7f ? "groan" : "alert") ?? ZombieVoices.Groan();
        if (clip == null) return;
        free.transform.position = pick.transform.position + Vector3.up * 1.6f;
        free.clip = clip;
        free.pitch = Random.Range(0.86f, 1.08f) * (pick.kind == ZombieKind.Heavy ? 0.85f : 1f);
        free.volume = Random.Range(0.55f, 0.9f);
        free.Play();
    }

    // ---------- 무리 ----------

    // 감염자 한 명. near: 카메라 가까이 서는 감염자 (높은 판·그림자)
    EndingZombie AddZombie(Vector3 pos, float yaw, bool near, int seed)
    {
        float r = Mathf.Abs(Mathf.Sin(seed * 12.9898f) * 43758.5453f) % 1f;
        var k = r < 0.62f ? ZombieKind.Normal : r < 0.8f ? ZombieKind.Leather : r < 0.9f ? ZombieKind.Ranged : ZombieKind.Heavy;
        int q = near ? Mathf.Clamp(GameSettings.DetailQ, 1, 2) : 0;
        pos.y = EndingRun.GroundY(pos, 0f);
        var z = EndingZombie.Spawn(crowdRoot, pos, yaw, k, q, near, seed);
        crowd.Add(z);
        return z;
    }

    // ---------- 건너뛰기 안내 ----------

    void BuildHint()
    {
        hintCanvas = new GameObject("EndingHint");
        var canvas = hintCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = hintCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        hintGroup = hintCanvas.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0f;
        hintGroup.blocksRaycasts = false;
        hintGroup.interactable = false;
        var go = new GameObject("Text");
        go.transform.SetParent(hintCanvas.transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0);
        rt.anchoredPosition = new Vector2(-48, 34);
        rt.sizeDelta = new Vector2(420, 44);
        var text = go.AddComponent<Text>();
        text.font = UIManager.FontTitle != null ? UIManager.FontTitle : UIManager.Font;
        text.fontSize = 22;
        text.alignment = TextAnchor.MiddleRight;
        text.color = new Color(0.86f, 0.84f, 0.8f);
        text.text = "건너뛰기 · ESC";
        text.raycastTarget = false;
    }

    // ---------- 도우미 ----------

    static float Smooth(float x) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(x));
    static float Window(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

    // 방향광(달) 바꾸기: k 0 = 원래 밤빛, 1 = 주어진 색·세기·방향
    void SetMoon(float k, Color color, float intensity, Quaternion rot)
    {
        for (int i = 0; i < moons.Count; i++)
        {
            if (moons[i] == null) continue;
            moons[i].color = Color.Lerp(moonColor[i], color, k);
            moons[i].intensity = Mathf.Lerp(moonIntensity[i], intensity, k);
            moons[i].transform.rotation = Quaternion.Slerp(moonRot[i], rot, k);
        }
    }
}
