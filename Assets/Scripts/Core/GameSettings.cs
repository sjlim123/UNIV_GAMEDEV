using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 설정 메뉴 값 (PlayerPrefs에 저장). 저사양 PC용 품질 조절도 여기서 한다.
// 그래픽 (2026-11-22 세부 옵션): '그래픽 품질'(Quality)은 아래 세부 항목을 한 번에 맞추는 묶음이다. 세부 항목을 하나라도 따로 바꾸면 Quality = 4(사용자 지정).
//   물질 품질(MaterialQ 0~2) · 텍스처 품질(TextureQ 0~3) · 세부 묘사 품질(DetailQ 0~3)
//   ('UI 품질'은 12-04에 뺐다: 그 값이 바꾸던 핫바 유리 재질이 더는 만들어지지 않아 어느 단계든 화면이 같았다)
//   비네트 · 블룸 · 왜곡(색수차·렌즈 왜곡) · 필름 그레인 · 그림자 · 안티 앨리어싱 · 이방성 필터링 · 선명도 향상 · 선명도 향상(실험: STP)
public static class GameSettings
{
    public static readonly string[] QualityNames = { "낮음", "중간", "높음", "매우 높음", "사용자 지정" };
    public const int CustomQuality = 4;
    public static readonly string[] Level3Names = { "낮음", "중간", "높음" };
    public static readonly string[] Level4Names = { "낮음", "중간", "높음", "매우 높음" };
    public static readonly string[] AntiAliasNames = { "꺼짐", "FXAA", "SMAA", "MSAA 2x", "MSAA 4x", "MSAA 8x" };
    public static readonly string[] AnisoNames = { "꺼짐", "2x", "4x", "8x", "16x" };
    // 최대 FPS 단계 (0 = 무제한). 2026-12-06 사용자: 30·60·144·240·무제한 (전에는 30·60·120·144·무제한)
    public static readonly int[] FpsOptions = { 30, 60, 144, 240, 0 };
    static readonly int[] OldFpsOptions = { 30, 60, 120, 144, 0 }; // 번호(set_fps)만 저장하던 예전 목록: 예전 저장을 값으로 옮길 때만 쓴다
    public static string FpsName(int fps) => fps <= 0 ? "무제한" : fps.ToString();
    public static int FpsLimit => FpsOptions[Mathf.Clamp(FpsIndex, 0, FpsOptions.Length - 1)];
    // 조준점: 모양·색·크기
    public static readonly string[] CrosshairStyleNames = { "점", "십자", "십자 + 점", "원", "원 + 점", "없음" };
    public static readonly string[] CrosshairColorNames = { "흰색", "초록", "노랑", "빨강", "하늘색" };
    public static readonly Color[] CrosshairColors =
    {
        // 흰색은 게임 분위기에 맞게 조금 바랜 뼈색 (11-27)
        new Color(0.925f, 0.886f, 0.808f), new Color(0.45f, 1f, 0.45f), new Color(1f, 0.88f, 0.3f), new Color(1f, 0.35f, 0.3f), new Color(0.45f, 0.85f, 1f),
    };
    public static readonly string[] CrosshairSizeNames = { "작게", "보통", "크게" };

    public static int Quality;        // 묶음: 0 낮음, 1 중간, 2 높음, 3 매우 높음, 4 사용자 지정
    public static int MaterialQ;      // 0 낮음, 1 중간, 2 높음: 주변 그림자(SSAO, 중간부터)·전구·불 그림자(높음)·부드러운 그림자(낮음은 단단하게)
    public static int TextureQ;       // 0 낮음(1/4), 1 중간(1/2), 2 높음(원본), 3 매우 높음(원본 + 고해상도 묶음)
    public static int DetailQ;        // 0~3: 그림자 거리·그림자 단계(캐스케이드)·해상도·파티클 양·아파트 창틀 카드·거리별 모델 판(LOD 묶음이 생기면)
    public static bool Vignette, Bloom, Distortion, FilmGrain, Shadows, Sharpen, SharpenExp;
    public static int AntiAlias;      // AntiAliasNames 번호
    public static int Aniso;          // AnisoNames 번호
    public static float RenderScale;  // 0.5 ~ 1.0
    public static float Brightness;   // 0.5 ~ 2.0
    public static float Fov;
    public static int FpsIndex;
    public static bool VSync, ShowFps, Fullscreen, InvertY;
    public static bool Tips;          // 안내(할 일 명판·나침반·대상 불빛·힌트·조작키) 켜기 — 일시정지 메뉴의 Tip 스위치
    public static float Sensitivity;  // 마우스 감도 배율
    public static float Volume;        // 전체 (AudioListener)
    public static float VolumeAmbient, VolumeEffects, VolumeEnemy, VolumeUI; // 종류별 (AudioCategory)
    public static int CrosshairStyle, CrosshairColor, CrosshairSize;

    static Color baseAmbient;
    static float baseExposure;
    static VolumeProfile profile;
    // 씬 볼륨의 원래 블룸·비네트 (끌 때 세기 0으로 덮어쓰고, 켤 때 되돌린다)
    static bool baseBloomActive, baseBloomOverride, baseVigActive, baseVigOverride;
    static float baseBloom, baseVig;
    static readonly Dictionary<Light, LightShadows> lightShadows = new Dictionary<Light, LightShadows>();
    static readonly Dictionary<ParticleSystem, float> particleRates = new Dictionary<ParticleSystem, float>();
    // 에디터 플레이가 끝날 때 되돌릴 원래 값 (URP 설정 파일·품질 설정은 플레이 중 바꾸면 파일에 남으므로)
    static bool assetsSaved;
    static float originalRenderScale, originalShadowDistance, originalLodBias;
    static int originalTextureLimit, originalMsaa, originalMaxLod, originalCascades, originalShadowRes;
    static bool originalOpaque, originalSsao;
    static UpscalingFilterSelection originalUpscale;
    static AnisotropicFiltering originalAniso;
    // '매우 높음' 전용 고해상도 텍스처 묶음 (방공호 벽·바닥, 벙커 정면, 제작대 때, Tripo 소품 Q3). 전체 단계에 더하는 값: 매우 높음 0(원본), 그 밖 1(반)
    const string HighResGroup = "HighRes";
    static bool highResSaved;
    static TextureMipmapLimitSettings originalHighRes;

    // 묶음(0~3)이 정하는 세부 값. 예전 4단계 품질을 바탕으로 했다 (낮음: 텍스처 반·그림자·블룸·필름 없음, 중간: FXAA·전구 그림자 끔, 높음·매우 높음: SMAA).
    // 11-22 일부러 바꾼 것 (저사양 최적화와 단계 구분): 낮음은 주변 그림자(SSAO)·핫바 유리 흐림을 끄고, 그림자 단계·해상도를 낮음 1단계 1024 / 중간 2단계,
    // 매우 높음은 그림자 해상도 4096. 이방성 필터링은 4x / 8x / 16x / 16x (예전에는 모든 단계가 강제 켬 + 기본 한계, 최소 9x)
    public static void ApplyPreset(int q)
    {
        q = Mathf.Clamp(q, 0, 3);
        Quality = q;
        MaterialQ = q == 0 ? 0 : q == 1 ? 1 : 2;
        TextureQ = q == 0 ? 1 : q == 3 ? 3 : 2;
        DetailQ = q;
        Vignette = true;
        Bloom = q >= 1;
        FilmGrain = q >= 1;
        Distortion = q >= 2;
        Shadows = q >= 1;
        AntiAlias = q == 0 ? 0 : q == 1 ? 1 : 2;
        Aniso = q == 0 ? 2 : q == 1 ? 3 : 4; // 낮음 4x · 중간 8x · 높음·매우 높음 16x (예전에는 모든 단계가 강제 켬 + 기본 한계(최소 9x))
        Sharpen = false;
        SharpenExp = false;
    }

    // 세부 항목 하나를 바꿨을 때: 묶음 표시를 '사용자 지정'으로 (모든 값이 어느 묶음과 똑같으면 그 묶음 이름으로)
    public static void MarkCustom()
    {
        int keepM = MaterialQ, keepT = TextureQ, keepD = DetailQ, keepAA = AntiAlias, keepAn = Aniso;
        bool keepV = Vignette, keepB = Bloom, keepDi = Distortion, keepG = FilmGrain, keepS = Shadows, keepSh = Sharpen, keepSx = SharpenExp;
        int match = CustomQuality;
        for (int q = 0; q < 4 && match == CustomQuality; q++)
        {
            ApplyPreset(q);
            if (MaterialQ == keepM && TextureQ == keepT && DetailQ == keepD && AntiAlias == keepAA && Aniso == keepAn
                && Vignette == keepV && Bloom == keepB && Distortion == keepDi && FilmGrain == keepG && Shadows == keepS && Sharpen == keepSh && SharpenExp == keepSx)
                match = q;
        }
        MaterialQ = keepM; TextureQ = keepT; DetailQ = keepD; AntiAlias = keepAA; Aniso = keepAn;
        Vignette = keepV; Bloom = keepB; Distortion = keepDi; FilmGrain = keepG; Shadows = keepS; Sharpen = keepSh; SharpenExp = keepSx;
        Quality = match;
    }

    public static void Load()
    {
        Quality = Mathf.Clamp(PlayerPrefs.GetInt("set_quality", 2), 0, CustomQuality);
        // 세부 값이 없는 예전 저장(2026-11-22 전)은 묶음에서 만든다
        ApplyPreset(Quality == CustomQuality ? 2 : Quality);
        if (PlayerPrefs.HasKey("set_detailQ"))
        {
            MaterialQ = Mathf.Clamp(PlayerPrefs.GetInt("set_materialQ", MaterialQ), 0, 2);
            TextureQ = Mathf.Clamp(PlayerPrefs.GetInt("set_textureQ", TextureQ), 0, 3);
            DetailQ = Mathf.Clamp(PlayerPrefs.GetInt("set_detailQ", DetailQ), 0, 3);
            Vignette = PlayerPrefs.GetInt("set_vignette", Vignette ? 1 : 0) == 1;
            Bloom = PlayerPrefs.GetInt("set_bloom", Bloom ? 1 : 0) == 1;
            Distortion = PlayerPrefs.GetInt("set_distortion", Distortion ? 1 : 0) == 1;
            FilmGrain = PlayerPrefs.GetInt("set_filmGrain", FilmGrain ? 1 : 0) == 1;
            Shadows = PlayerPrefs.GetInt("set_shadows", Shadows ? 1 : 0) == 1;
            // 선명도 향상·선명도 향상(실험)은 켜는 순간 화면이 멈춰 설정에서 뺐다 (0.4.0 뒤, 사용자 요청 11-24): 예전에 켜 둔 값도 늘 끈다
            Sharpen = false;
            SharpenExp = false;
            AntiAlias = Mathf.Clamp(PlayerPrefs.GetInt("set_antiAlias", AntiAlias), 0, AntiAliasNames.Length - 1);
            Aniso = Mathf.Clamp(PlayerPrefs.GetInt("set_aniso", Aniso), 0, AnisoNames.Length - 1);
            // 저장된 세부 값이 지금의 어느 묶음과 같은지 다시 따진다 (묶음 내용이 바뀌었거나 따로 바꾼 값이면 '사용자 지정')
            MarkCustom();
        }
        RenderScale = PlayerPrefs.GetFloat("set_renderScale", 1f);
        Brightness = PlayerPrefs.GetFloat("set_brightness", 1f);
        Fov = PlayerPrefs.GetFloat("set_fov", 70f);
        // 최대 FPS는 값(set_fpsLimit)으로 저장한다 (단계 목록이 바뀌어도 고른 값이 엉뚱하게 바뀌지 않게). 번호(set_fps)만 있던 예전 저장은
        // 예전 목록으로 값을 읽어 가장 가까운 단계로 옮긴다 (120 → 144)
        int fpsValue = PlayerPrefs.HasKey("set_fpsLimit") ? PlayerPrefs.GetInt("set_fpsLimit")
            : OldFpsOptions[Mathf.Clamp(PlayerPrefs.GetInt("set_fps", 1), 0, OldFpsOptions.Length - 1)];
        FpsIndex = NearestFps(fpsValue);
        VSync = PlayerPrefs.GetInt("set_vsync", 1) == 1;
        ShowFps = PlayerPrefs.GetInt("set_showFps", 0) == 1;
        Fullscreen = PlayerPrefs.GetInt("set_fullscreen", 1) == 1;
        InvertY = PlayerPrefs.GetInt("set_invertY", 0) == 1;
        Tips = PlayerPrefs.GetInt("set_tips", 1) == 1;
        Sensitivity = PlayerPrefs.GetFloat("set_sensitivity", 1f);
        Volume = PlayerPrefs.GetFloat("set_volume", 0.8f);
        VolumeAmbient = PlayerPrefs.GetFloat("set_volAmbient", 1f);
        VolumeEffects = PlayerPrefs.GetFloat("set_volEffects", 1f);
        VolumeEnemy = PlayerPrefs.GetFloat("set_volEnemy", 1f);
        VolumeUI = PlayerPrefs.GetFloat("set_volUI", 1f);
        CrosshairStyle = Mathf.Clamp(PlayerPrefs.GetInt("set_crossStyle", 0), 0, CrosshairStyleNames.Length - 1);
        // 11-27: 조준점을 서바이벌 게임 같은 작은 점으로 새로 그렸다. 예전에 고른 모양은 한 번만 새 점으로 바꾼다 (그 뒤에는 고른 대로)
        if (PlayerPrefs.GetInt("set_crossV2", 0) == 0)
        {
            CrosshairStyle = 0;
            PlayerPrefs.SetInt("set_crossStyle", 0);
            PlayerPrefs.SetInt("set_crossV2", 1);
        }
        CrosshairColor = Mathf.Clamp(PlayerPrefs.GetInt("set_crossColor", 0), 0, CrosshairColors.Length - 1);
        CrosshairSize = Mathf.Clamp(PlayerPrefs.GetInt("set_crossSize", 1), 0, CrosshairSizeNames.Length - 1);
    }

    public static void ResetToDefault()
    {
        PlayerPrefs.DeleteAll();
        KeyBindings.Reload();
        Load();
        Save();
    }

    public static void Save()
    {
        PlayerPrefs.SetInt("set_quality", Quality);
        PlayerPrefs.SetInt("set_materialQ", MaterialQ);
        PlayerPrefs.SetInt("set_textureQ", TextureQ);
        PlayerPrefs.SetInt("set_detailQ", DetailQ);
        PlayerPrefs.SetInt("set_vignette", Vignette ? 1 : 0);
        PlayerPrefs.SetInt("set_bloom", Bloom ? 1 : 0);
        PlayerPrefs.SetInt("set_distortion", Distortion ? 1 : 0);
        PlayerPrefs.SetInt("set_filmGrain", FilmGrain ? 1 : 0);
        PlayerPrefs.SetInt("set_shadows", Shadows ? 1 : 0);
        PlayerPrefs.SetInt("set_sharpen", Sharpen ? 1 : 0);
        PlayerPrefs.SetInt("set_sharpenExp", SharpenExp ? 1 : 0);
        PlayerPrefs.SetInt("set_antiAlias", AntiAlias);
        PlayerPrefs.SetInt("set_aniso", Aniso);
        PlayerPrefs.SetFloat("set_renderScale", RenderScale);
        PlayerPrefs.SetFloat("set_brightness", Brightness);
        PlayerPrefs.SetFloat("set_fov", Fov);
        PlayerPrefs.SetInt("set_fpsLimit", FpsLimit);
        PlayerPrefs.SetInt("set_vsync", VSync ? 1 : 0);
        PlayerPrefs.SetInt("set_showFps", ShowFps ? 1 : 0);
        PlayerPrefs.SetInt("set_fullscreen", Fullscreen ? 1 : 0);
        PlayerPrefs.SetInt("set_invertY", InvertY ? 1 : 0);
        PlayerPrefs.SetInt("set_tips", Tips ? 1 : 0);
        PlayerPrefs.SetFloat("set_sensitivity", Sensitivity);
        PlayerPrefs.SetFloat("set_volume", Volume);
        PlayerPrefs.SetFloat("set_volAmbient", VolumeAmbient);
        PlayerPrefs.SetFloat("set_volEffects", VolumeEffects);
        PlayerPrefs.SetFloat("set_volEnemy", VolumeEnemy);
        PlayerPrefs.SetFloat("set_volUI", VolumeUI);
        PlayerPrefs.SetInt("set_crossStyle", CrosshairStyle);
        PlayerPrefs.SetInt("set_crossColor", CrosshairColor);
        PlayerPrefs.SetInt("set_crossSize", CrosshairSize);
        PlayerPrefs.Save();
    }

    // 값에 가장 가까운 최대 FPS 단계 번호 (0 이하 = 무제한)
    static int NearestFps(int value)
    {
        int best = System.Array.IndexOf(FpsOptions, 0);
        if (value <= 0) return best < 0 ? FpsOptions.Length - 1 : best;
        best = -1;
        for (int i = 0; i < FpsOptions.Length; i++)
            if (FpsOptions[i] > 0 && (best < 0 || Mathf.Abs(FpsOptions[i] - value) < Mathf.Abs(FpsOptions[best] - value))) best = i;
        return Mathf.Max(0, best);
    }

    // 모니터 주사율 (Hz, 반올림). 읽지 못하면 60
    public static int MonitorHz()
    {
        double hz = Screen.currentResolution.refreshRateRatio.value;
        return hz > 1 ? Mathf.RoundToInt((float)hz) : 60;
    }

    // 소리 종류별 음량 (0~1)
    public static float CategoryVolume(SoundCategory c)
    {
        switch (c)
        {
            case SoundCategory.Ambient: return VolumeAmbient;
            case SoundCategory.Enemy: return VolumeEnemy;
            case SoundCategory.UI: return VolumeUI;
            default: return VolumeEffects;
        }
    }

    // 파티클·효과 개수 배율 (세부 묘사 품질). Vfx와 씬 파티클이 같이 쓴다
    public static float ParticleScale => DetailQ == 0 ? 0.3f : DetailQ == 1 ? 0.6f : 1f;

    // 화면 모드, FPS 제한, 음량, 렌더 해상도처럼 씬과 상관없는 설정 (URP 설정 파일·품질 설정·텍스처 단계)
    public static void ApplyGlobal()
    {
        // 수직 동기화: 켜면 모니터 주사율에 맞추고 최대 FPS는 쓰지 않는다. 끄면 최대 FPS(무제한이면 묶지 않음)를 따른다.
        // 빌드에서는 vSyncCount가 맡는다 (켜져 있으면 PC에서 targetFrameRate는 무시되므로 -1로 비운다).
        // 에디터 플레이는 Unity가 vSyncCount를 무시하고 게임 뷰의 'VSync (Game view only)'만 따른다. 그래서 전에는 켜고 꺼도 최대 FPS(기본 60)에
        // 묶인 채 아무 변화가 없었다 (2026-12-06 '수직 동기화가 작동하지 않는다'). 에디터에서는 주사율로 프레임을 묶어 빌드와 같은 빠르기로 보이게 한다
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        int fps = FpsLimit;
        if (VSync) Application.targetFrameRate = Application.isEditor ? MonitorHz() : -1;
        else Application.targetFrameRate = fps <= 0 ? -1 : fps;
        if (!Application.isEditor)
            Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        // 전체 음량을 100%로 둬도 실제 출력은 81% (처음 시작한 사람이 놀라지 않게 10%씩 두 번 낮춤, 사용자 요청)
        AudioListener.volume = Volume * 0.81f;

        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        SaveOriginals(urp);

        // 텍스처 품질: 낮음 1/4, 중간 1/2 (예전 '낮음'), 높음 원본, 매우 높음 원본 + 고해상도 묶음.
        // UI 그림(아이템 아이콘, 등급 배경)은 들여오기 설정에서 'Ignore Mipmap Limit'을 켜 두어 늘 원본으로 그린다
        QualitySettings.globalTextureMipmapLimit = TextureQ == 0 ? 2 : TextureQ == 1 ? 1 : 0;
        if (TextureMipmapLimitGroups.HasGroup(HighResGroup))
        {
            if (!highResSaved) { originalHighRes = QualitySettings.GetTextureMipmapLimitSettings(HighResGroup); highResSaved = true; }
            QualitySettings.SetTextureMipmapLimitSettings(HighResGroup, new TextureMipmapLimitSettings { limitBiasMode = TextureMipmapLimitBiasMode.OffsetGlobalLimit, limitBias = TextureQ >= 3 ? 0 : 1 });
        }

        // 이방성 필터링: 끔이면 꺼 두고, 그 밖에는 모든 텍스처에 그 배수를 강제로 (비스듬히 보이는 도로·바닥 무늬가 덜 번진다)
        if (Aniso <= 0) QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        else
        {
            int lv = 1 << Aniso; // 2·4·8·16
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(lv, lv);
        }

        // 세부 묘사 품질: 거리별 판 바꾸기(LOD 묶음). 낮을수록 가까이서 아래 판으로 내려가고, 낮음은 가장 좋은 판(LOD0)을 쓰지 않는다 (감염자 모델 LOD 3단계 등 모든 묶음).
        // 도시 Tripo 소품 8종의 '품질별 판'은 묶음마다 QualityLod가 따로 고른다 (ApplyScene). 전체 설정으로 하면 감염자 LOD까지 같이 내려가서 (11-23 검수)
        QualitySettings.lodBias = DetailQ == 0 ? 1f : DetailQ == 1 ? 1.5f : DetailQ == 2 ? 2f : 2.5f;
        QualitySettings.maximumLODLevel = DetailQ == 0 ? 1 : 0;

        if (urp != null)
        {
            urp.renderScale = RenderScale;
            urp.shadowDistance = DetailQ == 0 ? 15f : DetailQ == 1 ? 25f : DetailQ == 2 ? 40f : 60f; // 매우 높음: 그림자를 더 멀리까지
            // 그림자 단계(캐스케이드)·해상도: 낮음 1단계 1024, 중간 2단계 2048, 높음 4단계 2048(원래 값), 매우 높음 4단계 4096
            urp.shadowCascadeCount = DetailQ == 0 ? 1 : DetailQ == 1 ? 2 : 4;
            urp.mainLightShadowmapResolution = DetailQ == 0 ? 1024 : DetailQ == 3 ? 4096 : 2048;
            // 선명도 향상(실험) = STP 업스케일러 (MSAA와 같이 쓸 수 없어 MSAA를 끈다)
            urp.upscalingFilter = SharpenExp ? UpscalingFilterSelection.STP : originalUpscale;
            urp.msaaSampleCount = SharpenExp ? 1 : AntiAlias == 3 ? 2 : AntiAlias == 4 ? 4 : AntiAlias == 5 ? 8 : 1;
            // 물질 품질 중간부터 주변 그림자(SSAO). 낮음은 끈다 (가장 무거운 후처리 중 하나)
            foreach (var rd in urp.rendererDataList)
            {
                if (rd == null) continue;
                foreach (var f in rd.rendererFeatures)
                    if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") f.SetActive(MaterialQ >= 1);
            }
        }
        SharpenPass.Set(Sharpen, 0.5f);
    }

    static void SaveOriginals(UniversalRenderPipelineAsset urp)
    {
        if (assetsSaved) return;
        assetsSaved = true;
        originalTextureLimit = QualitySettings.globalTextureMipmapLimit;
        originalAniso = QualitySettings.anisotropicFiltering;
        originalLodBias = QualitySettings.lodBias;
        originalMaxLod = QualitySettings.maximumLODLevel;
        if (urp == null) return;
        originalRenderScale = urp.renderScale;
        originalShadowDistance = urp.shadowDistance;
        originalCascades = urp.shadowCascadeCount;
        originalShadowRes = urp.mainLightShadowmapResolution;
        originalOpaque = urp.supportsCameraOpaqueTexture;
        originalUpscale = urp.upscalingFilter;
        originalMsaa = urp.msaaSampleCount;
        originalSsao = true;
        foreach (var rd in urp.rendererDataList)
        {
            if (rd == null) continue;
            foreach (var f in rd.rendererFeatures)
                if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") originalSsao = f.isActive;
        }
    }

    // 에디터에서 플레이를 끝낼 때 URP 설정 파일과 품질·텍스처 단계를 원래대로 돌린다
    public static void RestoreAssets()
    {
        SharpenPass.Release();
        Texture.SetGlobalAnisotropicFilteringLimits(9, 16); // Unity 기본 한계 (강제 켬일 때 최소 9x, 최대 16x)
        if (!assetsSaved) return;
        QualitySettings.globalTextureMipmapLimit = originalTextureLimit;
        QualitySettings.anisotropicFiltering = originalAniso;
        QualitySettings.lodBias = originalLodBias;
        QualitySettings.maximumLODLevel = originalMaxLod;
        if (highResSaved && TextureMipmapLimitGroups.HasGroup(HighResGroup)) QualitySettings.SetTextureMipmapLimitSettings(HighResGroup, originalHighRes);
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = originalRenderScale;
            urp.shadowDistance = originalShadowDistance;
            urp.shadowCascadeCount = originalCascades;
            urp.mainLightShadowmapResolution = originalShadowRes;
            urp.supportsCameraOpaqueTexture = originalOpaque;
            urp.upscalingFilter = originalUpscale;
            urp.msaaSampleCount = originalMsaa;
            foreach (var rd in urp.rendererDataList)
            {
                if (rd == null) continue;
                foreach (var f in rd.rendererFeatures)
                    if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") f.SetActive(originalSsao);
            }
        }
    }

    // 씬이 열린 뒤 코드로 더하거나 바꾼 입자(SmokeFx의 드럼통 연기 등)도 세부 묘사 품질(ParticleScale)을 따르게 원래 양을 등록한다
    public static void RegisterParticles(ParticleSystem ps, float baseRate)
    {
        if (ps == null) return;
        particleRates[ps] = baseRate;
        var em = ps.emission;
        em.rateOverTimeMultiplier = baseRate * ParticleScale;
    }

    // 씬을 연 뒤 다른 스크립트가 주변광을 바꿨으면(날씨) 그 값을 새 기준으로 삼는다. current는 지금 화면의 주변광(밝기 설정이 이미 곱해진 값).
    // 이렇게 하지 않으면 탐험 중 설정을 하나만 바꿔도 ApplyScene이 날씨 전 값으로 덮어써 안개·비 오는 날이 밝아지고 한파의 푸른 기운이 사라졌다 (2026-12-06 점검)
    public static void RecaptureAmbient(Color current) => baseAmbient = Brightness > 0f ? current / Brightness : current;

    // 씬이 열릴 때 그 씬의 원래 밝기·그림자 값을 기억해 둔다
    public static void CaptureScene()
    {
        baseAmbient = RenderSettings.ambientLight;
        var volume = Object.FindAnyObjectByType<Volume>();
        profile = volume != null ? volume.profile : null; // 실행 중 복사본이라 원본 파일은 바뀌지 않는다
        baseExposure = profile != null && profile.TryGet<ColorAdjustments>(out var ca) ? ca.postExposure.value : 0f;
        if (profile != null && profile.TryGet<Bloom>(out var b0)) { baseBloomActive = b0.active; baseBloomOverride = b0.intensity.overrideState; baseBloom = b0.intensity.value; }
        if (profile != null && profile.TryGet<Vignette>(out var v0)) { baseVigActive = v0.active; baseVigOverride = v0.intensity.overrideState; baseVig = v0.intensity.value; }

        lightShadows.Clear();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            lightShadows[l] = l.shadows;
        particleRates.Clear();
        foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            particleRates[ps] = ps.emission.rateOverTimeMultiplier;

        // 씬에 미리 놓인 소리(웅웅거림·라디오 잡음·문 등)는 종류를 따로 정하지 않았으면 환경음으로 친다
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (src.gameObject.scene == scene && !AudioCategory.IsTagged(src)) AudioCategory.Tag(src, SoundCategory.Ambient);
    }

    public static void ApplyScene()
    {
        RenderSettings.ambientLight = baseAmbient * Brightness;
        if (profile != null)
        {
            if (profile.TryGet<ColorAdjustments>(out var ca)) ca.postExposure.value = baseExposure + Mathf.Log(Brightness, 2f);
            // 블룸·비네트: 씬 볼륨의 효과를 끄기만(active=false) 하면 URP 기본 프로필(SampleSceneProfile)의 약한 블룸 0.25·비네트 0.2가 그대로 남았다 (12-04 점검).
            // 끌 때는 효과를 켠 채 세기를 0으로 덮어써 기본 프로필까지 가린다 (세기 0이면 URP가 그 패스를 건너뛴다)
            if (profile.TryGet<Bloom>(out var bloom))
            {
                bloom.active = Bloom ? baseBloomActive : true;
                bloom.intensity.overrideState = Bloom ? baseBloomOverride : true;
                bloom.intensity.value = Bloom ? baseBloom : 0f;
            }
            if (profile.TryGet<FilmGrain>(out var grain)) grain.active = FilmGrain;
            if (profile.TryGet<ChromaticAberration>(out var chroma)) chroma.active = Distortion;
            if (profile.TryGet<LensDistortion>(out var lens)) lens.active = Distortion;
            if (profile.TryGet<Vignette>(out var vig))
            {
                vig.active = Vignette ? baseVigActive : true;
                vig.intensity.overrideState = Vignette ? baseVigOverride : true;
                vig.intensity.value = Vignette ? baseVig : 0f;
            }
        }

        // 그림자 끔: 전부 없음 / 켬: 물질 품질 낮음·중간은 점광원(전구·불) 그림자를 끄고(예전 '중간'과 같다), 낮음은 부드러운 그림자를 단단한 그림자로
        foreach (var kv in lightShadows)
        {
            if (kv.Key == null) continue;
            bool keep = Shadows && (MaterialQ >= 2 || kv.Key.type != LightType.Point);
            var mode = keep ? kv.Value : LightShadows.None;
            if (mode == LightShadows.Soft && MaterialQ == 0) mode = LightShadows.Hard;
            kv.Key.shadows = mode;
        }
        float particleScale = ParticleScale;
        foreach (var kv in particleRates)
        {
            if (kv.Key == null) continue;
            var em = kv.Key.emission;
            em.rateOverTimeMultiplier = kv.Value * particleScale;
        }
        FacadeDetail.ApplyAll(DetailQ); // 낮음: 도시 아파트 4층부터 창틀·유리·난간을 카드로 (중간 이상은 원래 메시)
        QualityLod.ApplyAll(DetailQ);   // 도시 Tripo 소품: 가까이서 쓰는 가장 좋은 판 = 세부 묘사 품질 (낮음 판 ~ 매우 높음 판)

        var cam = Camera.main;
        if (cam != null)
        {
            // 시야각 설정은 1인칭 카메라에만 (플레이어가 있는 씬). 메인 메뉴 배경처럼 씬이 구도를 정해 둔 카메라는 건드리지 않는다
            // (2026-12-06 점검: 메뉴 배경의 FOV 55가 늘 설정값 70으로 덮였다. 컷씬·엔딩은 매 프레임 제 값을 다시 써서 원래 상관없었다)
            if (PlayerController.Instance != null) cam.fieldOfView = Fov;
            var data = cam.GetUniversalAdditionalCameraData();
            // 계산이 깨진 점(NaN)을 검게 지운다: 그대로 두면 빛 번짐(블룸)이 한 점을 화면만 한 하얀 덩어리로 키워 번쩍인다 (11-27 '사진 플래시' 버그)
            data.stopNaN = true;
            bool msaaChoice = AntiAlias >= 3;
            data.antialiasing = SharpenExp ? AntialiasingMode.TemporalAntiAliasing
                : AntiAlias == 1 ? AntialiasingMode.FastApproximateAntialiasing
                : AntiAlias == 2 || (msaaChoice && !cam.allowMSAA) ? AntialiasingMode.SubpixelMorphologicalAntiAliasing // MSAA를 끈 카메라(컷씬)는 SMAA로
                : AntialiasingMode.None; // MSAA는 URP 설정의 표본 수로 (ApplyGlobal)
        }
    }
}
