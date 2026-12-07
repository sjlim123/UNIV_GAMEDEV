using UnityEngine;

public enum WeatherKind { Clear, Fog, Rain, Snow } // Snow = 한파 (35일차부터, 2026-11-30)

// 도시 날씨: 탐험마다 맑음·안개·비 중 하나를 고른다 (CityDirector.Start가 Weather.Begin을 부른다).
// 안개 농도·햇빛·하늘색을 바꾸고, 비와 안개 덩어리 입자를 플레이어 둘레에 띄운다 (카메라를 따라다닌다).
// 붉은 밤은 CityDirector가 이 위에 덮는다 (붉은 밤이 시작될 때의 안개색을 기준으로 삼으므로 날씨가 먼저 적용돼야 한다).
// HUD 왼쪽 위 날씨 명판은 UIManager.Hud가 Weather.Current를 읽어 그린다
public class Weather : MonoBehaviour
{
    public static Weather Instance { get; private set; }
    public static WeatherKind Current { get; private set; } = WeatherKind.Clear;

    public static string Name(WeatherKind k) => k == WeatherKind.Fog ? "안개" : k == WeatherKind.Rain ? "비" : k == WeatherKind.Snow ? "한파" : "맑음";
    public static int SnowFromDay => GameBalance.Data.snowFromDay; // 한파가 섞이기 시작하는 날 (사용자 11-30, 값은 GameBalance)

    // 날씨가 바꾸는 게임 규칙 (2026-11-30, 임시 수치. 값은 GameBalance): 비는 빗소리에 발소리가 묻혀 감염자가 덜 듣고, 안개는 감염자도 덜 본다
    public static float RainHearing => GameBalance.Data.rainHearingMultiplier;
    public static float FogSight => GameBalance.Data.fogSightMultiplier; // 0.73이면 안개 날 감염자 시야 11 m → 약 8 m
    public static float HearingMul => Instance != null && Current == WeatherKind.Rain ? RainHearing : 1f;
    public static float SightMul => Instance != null && Current == WeatherKind.Fog ? FogSight : 1f;
    public static string Rule(WeatherKind k) =>
        k == WeatherKind.Rain ? "빗소리에 발소리가 묻혀 감염자들이 덜 듣는다" :
        k == WeatherKind.Fog ? "앞이 잘 안 보이지만 감염자들도 덜 본다" :
        k == WeatherKind.Snow ? "눈보라가 친다. 바깥에 오래 있으면 몸이 언다" : "평소와 같다";

    // 그날의 날씨: 저장마다 정한 씨앗과 날짜로 정한다 (출발 창 예보와 도착한 도시가 늘 같다).
    // 확률은 GameBalance: 한파 전 맑음 40% · 안개 30% · 비 30%, 35일차부터 맑음 30% · 안개 22% · 비 20% · 한파 28%
    public static WeatherKind ForDay(int day, int seed)
    {
        uint h = (uint)(day * 73856093) ^ (uint)(seed * 19349663) ^ 0x9E3779B9u;
        h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
        float roll = (h % 10000) / 10000f;
        var b = GameBalance.Data;
        if (day >= b.snowFromDay) return Pick(roll, b.lateClearChance, b.lateFogChance, b.lateRainChance);
        return Pick(roll, b.weatherClearChance, b.weatherFogChance, 1f); // 한파 전에는 나머지가 모두 비
    }

    // 확률을 더해 가며 고른다 (맑음 → 안개 → 비 → 나머지는 한파). 경계는 roll과 같은 0.0001 눈금에 맞춘다:
    // 더한 값의 소수 오차(0.4 + 0.3 = 0.70000005)로 경계에 걸린 날의 날씨가 바뀌지 않게 (코드 상수였을 때와 결과가 같다)
    static WeatherKind Pick(float roll, float clear, float fog, float rain)
    {
        float c = Snap(clear), f = Snap(clear + fog), r = Snap(clear + fog + rain);
        return roll < c ? WeatherKind.Clear : roll < f ? WeatherKind.Fog : roll < r ? WeatherKind.Rain : WeatherKind.Snow;
    }
    static float Snap(float x) => Mathf.Round(x * 10000f) / 10000f;

    ParticleSystem rain, fog;
    AudioSource rainSound;
    // 안개·한파 날 깔리는 환경음 (Interact/fog_loop·blizzard_loop, 2026-12-03). 2D, 도시의 바람 소리(CityDirector) 위에 얹히게 작게.
    // 도시에 들어서면 서서히 커지고, 한파 날 건물 안에 들어가면(ColdExposure.Indoors) 눈보라가 줄어든다
    AudioSource ambience;
    float ambienceLevel;
    const float FogAmbienceVolume = 0.22f, BlizzardVolume = 0.34f, BlizzardIndoorVolume = 0.12f;
    Transform follow;

    public static void Begin()
    {
        if (Instance != null) return;
        new GameObject("Weather").AddComponent<Weather>();
    }

    // 다음 탐험(또는 지금 도시)의 날씨를 정해 둔다 (시험·연출용). 지금 도시에 날씨가 있으면 바꿔 끼운다
    static WeatherKind? forced;
    public static void Force(WeatherKind kind)
    {
        forced = kind;
        if (Instance == null) return;
        Instance.Undo();
        Destroy(Instance.gameObject);
        Instance = null;
        Begin();
    }

    void Awake()
    {
        Instance = this;
        if (forced.HasValue) { Current = forced.Value; forced = null; }
        else
        {
            var st = GameManager.Instance != null ? GameManager.Instance.State : null;
            if (st != null) Current = ForDay(st.Turn, st.WeatherSeed); // 출발 창에 예보한 그날의 날씨
            else { var b = GameBalance.Data; Current = Pick(Random.value, b.weatherClearChance, b.weatherFogChance, 1f); }
        }
        Apply();
    }

    // Apply가 바꾼 안개·빛·하늘을 되돌린다 (날씨를 바꿔 끼울 때)
    float baseDensity;
    Color baseFogColor, baseAmbient, baseSky;
    float baseBrightness = 1f; // baseAmbient를 잡을 때의 밝기 설정 (그 값이 곱해져 있다)
    readonly System.Collections.Generic.List<Light> suns = new System.Collections.Generic.List<Light>();
    readonly System.Collections.Generic.List<(float intensity, Color color)> sunBase = new System.Collections.Generic.List<(float, Color)>();

    void Undo()
    {
        RenderSettings.fogDensity = baseDensity;
        RenderSettings.fogColor = baseFogColor;
        // 잡을 때와 지금 밝기 설정이 다르면 지금 밝기로 맞춰 되돌린다. 그대로 되돌리면 탐험 중 밝기를 바꾼 뒤 날씨를 바꿔 끼울 때(관리자 창)
        // 새 Apply가 낡은 밝기의 값을 설정 기준으로 알려(RecaptureAmbient) 그 탐험 내내 주변광이 어긋났다 (2026-12-06 검수)
        RenderSettings.ambientLight = baseBrightness > 0f ? baseAmbient / baseBrightness * GameSettings.Brightness : baseAmbient;
        var cam = Camera.main;
        if (cam != null) cam.backgroundColor = baseSky;
        for (int i = 0; i < suns.Count; i++)
            if (suns[i] != null) { suns[i].intensity = sunBase[i].intensity; suns[i].color = sunBase[i].color; }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Apply()
    {
        baseDensity = RenderSettings.fogDensity;
        baseFogColor = RenderSettings.fogColor;
        baseAmbient = RenderSettings.ambientLight;
        baseBrightness = GameSettings.Brightness;
        var mainCam = Camera.main;
        if (mainCam != null) baseSky = mainCam.backgroundColor;
        suns.Clear();
        sunBase.Clear();
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { suns.Add(l); sunBase.Add((l.intensity, l.color)); }
        float sun = 1f;
        var sunTint = Color.white;
        switch (Current)
        {
            case WeatherKind.Clear:
                // 안개가 옅고 햇빛이 조금 더 따뜻하다
                RenderSettings.fogDensity *= 0.7f;
                sun = 1.1f;
                sunTint = new Color(1f, 0.97f, 0.9f);
                break;
            case WeatherKind.Fog:
                // 짙은 회색 안개: 멀리가 안 보이고 빛이 바랜다. 땅 위로 안개 덩어리가 흘러간다
                RenderSettings.fogDensity = Mathf.Max(RenderSettings.fogDensity * 2.2f, 0.06f);
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.56f, 0.57f, 0.58f), 0.7f);
                RenderSettings.ambientLight *= 0.85f;
                sun = 0.55f;
                sunTint = new Color(0.9f, 0.92f, 0.95f);
                fog = MakeFog();
                ambience = MakeAmbience("fog_loop");
                break;
            case WeatherKind.Rain:
                // 비: 푸르스름하고 어두운 하늘, 빗줄기, 빗소리
                RenderSettings.fogDensity *= 1.35f;
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.4f, 0.44f, 0.5f), 0.5f);
                RenderSettings.ambientLight *= 0.9f;
                sun = 0.7f;
                sunTint = new Color(0.82f, 0.88f, 1f);
                rain = MakeRain();
                rainSound = gameObject.AddComponent<AudioSource>();
                rainSound.clip = ProceduralAudio.Rain();
                rainSound.loop = true;
                rainSound.spatialBlend = 0;
                rainSound.volume = 0.32f;
                AudioCategory.Tag(rainSound, SoundCategory.Ambient);
                rainSound.Play();
                break;
            case WeatherKind.Snow:
                // 한파: 희푸른 안개, 차갑고 흐린 빛, 바람에 날리는 눈송이
                RenderSettings.fogDensity *= 1.4f;
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.42f, 0.46f, 0.55f), 0.5f); // 밤이라 너무 밝지 않게
                RenderSettings.ambientLight = RenderSettings.ambientLight * 0.9f + new Color(0.03f, 0.04f, 0.06f);
                sun = 0.6f;
                sunTint = new Color(0.82f, 0.9f, 1.05f);
                rain = MakeSnow();
                gameObject.AddComponent<ColdExposure>(); // 한파 날 체온 (3단계)
                ambience = MakeAmbience("blizzard_loop");
                break;
        }
        foreach (var l in suns)
            if (l != null) { l.intensity *= sun; l.color *= sunTint; }
        if (mainCam != null && Current != WeatherKind.Clear) mainCam.backgroundColor = Color.Lerp(mainCam.backgroundColor, RenderSettings.fogColor, 0.6f);
        // 날씨가 바꾼 주변광을 설정의 기준으로 알린다: 탐험 중 설정을 바꿔도(ApplyScene) 날씨의 빛이 그대로 남고 밝기 설정만 곱해진다
        GameSettings.RecaptureAmbient(RenderSettings.ambientLight);
    }

    // 반복 환경음 (녹음이 없으면 예전처럼 없음). 음량은 Update가 0에서부터 올린다
    AudioSource MakeAmbience(string key)
    {
        var clip = EffectAudio.Interact(key);
        if (clip == null) return null;
        var src = gameObject.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.spatialBlend = 0;
        src.volume = 0f;
        src.playOnAwake = false;
        AudioCategory.Tag(src, SoundCategory.Ambient);
        src.Play();
        src.time = Random.Range(0f, clip.length * 0.9f); // 매번 같은 곳에서 시작하지 않게
        return src;
    }

    void Update()
    {
        if (ambience == null) return;
        float target = Current == WeatherKind.Snow
            ? (ColdExposure.Instance != null && ColdExposure.Instance.Indoors ? BlizzardIndoorVolume : BlizzardVolume)
            : FogAmbienceVolume;
        ambienceLevel = Mathf.MoveTowards(ambienceLevel, target, Time.deltaTime * 0.12f); // 약 3초에 걸쳐 바뀐다
        ambience.volume = ambienceLevel; // AudioCategory가 이 값에 환경음 음량을 곱한다
    }

    // 빗줄기: 카메라 위 넓은 상자에서 떨어지는 늘인 빌보드 (바람에 살짝 비스듬히)
    ParticleSystem MakeRain()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.Euler(90, 0, 0); // 상자의 +z(뿜는 방향)가 아래를 보게
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop();
        var main = ps.main;
        main.startLifetime = 1.4f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(15f, 18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.026f);
        main.startColor = new Color(0.72f, 0.78f, 0.9f, 0.55f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 5000;
        main.prewarm = true;
        var emission = ps.emission;
        emission.rateOverTime = 2400f;
        // 세부 묘사 품질(파티클 양)을 따르게 원래 양을 등록한다. 날씨는 씬을 연 뒤(CityDirector.Start)에 생겨 GameSettings.CaptureScene이 모르므로
        // 낮음에서도 다 나왔다 (2026-12-06 점검). Play 전에 등록해야 미리 채우기(prewarm)도 줄인 양으로 한다
        GameSettings.RegisterParticles(ps, 2400f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(34f, 34f, 0.1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.045f;
        r.lengthScale = 1f;
        r.sharedMaterial = Resources.Load<Material>("Effects/M_WeatherRain");
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    // 눈송이: 천천히 내리며 바람에 옆으로 날린다 (비 입자와 같은 상자에서 뿜는다)
    ParticleSystem MakeSnow()
    {
        var go = new GameObject("Snow");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.Euler(90, 0, 0);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop();
        var main = ps.main;
        main.startLifetime = 9f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.startColor = new Color(0.9f, 0.94f, 1f, 0.9f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 6000;
        main.prewarm = true;
        var emission = ps.emission;
        emission.rateOverTime = 1100f;
        // 세부 묘사 품질(파티클 양)을 따르게 원래 양을 등록한다. 날씨는 씬을 연 뒤(CityDirector.Start)에 생겨 GameSettings.CaptureScene이 모르므로
        // 낮음에서도 다 나왔다 (2026-12-06 점검). Play 전에 등록해야 미리 채우기(prewarm)도 줄인 양으로 한다
        GameSettings.RegisterParticles(ps, 1100f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(34f, 34f, 0.1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.35f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = Resources.Load<Material>("Effects/M_VfxSpark"); // 밤에도 눈송이가 보이게 밝은 입자 재질
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    // 땅 위를 천천히 흘러가는 안개 덩어리: 크고 부드러운 빌보드가 서서히 나타났다 사라진다
    ParticleSystem MakeFog()
    {
        var go = new GameObject("GroundFog");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(7f, 12f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new Color(0.78f, 0.8f, 0.84f, 0.13f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 140;
        main.prewarm = true;
        var emission = ps.emission;
        emission.rateOverTime = 5.5f;
        // 세부 묘사 품질(파티클 양)을 따르게 원래 양을 등록한다. 날씨는 씬을 연 뒤(CityDirector.Start)에 생겨 GameSettings.CaptureScene이 모르므로
        // 낮음에서도 다 나왔다 (2026-12-06 점검). Play 전에 등록해야 미리 채우기(prewarm)도 줄인 양으로 한다
        GameSettings.RegisterParticles(ps, 5.5f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(46f, 2.4f, 46f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.maxParticleSize = 1.5f;
        r.sharedMaterial = Resources.Load<Material>("Effects/M_WeatherFog");
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    // 입자 뿜는 자리가 카메라를 따라간다 (비는 머리 위 높이, 안개는 땅 가까이)
    void LateUpdate()
    {
        if (follow == null)
        {
            var cam = Camera.main;
            if (cam != null) follow = cam.transform;
            if (follow == null) return;
        }
        var p = follow.position;
        if (rain != null) rain.transform.position = new Vector3(p.x, p.y + 16f, p.z);
        if (fog != null) fog.transform.position = new Vector3(p.x, 1.3f, p.z);
    }
}
