using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 메인 화면 품질 1단계(조명·보정 + 전등갓)와 6단계(좀비 a·b, 빛줄기, 낮은 안개, 웅덩이 빗방울). 뼈대와 규칙은 GameSceneBuilder.MenuQuality.cs.
// 이 파일의 것: 묶음 Mq_Light·Mq_Fx (MenuBackdrop 아래), 재질 열쇠 mqL*, 재질 파일 M_Menu{Bulb,Shaft,Mist}, 그림 menu_light_shaft, 보정 파일 MenuQualityProfile.asset,
// 예전 물체 LampBulb·LampCord(지우고 Mq_Light 아래에 다시 짓는다), TunnelLamp(그대로 둔다), 주변광 값, MenuZombie의 variant, 런타임 MenuSceneFx 붙이기.
// 빛은 새로 만들지 않는다 (예전 수: 빛 6, 그림자 드리우는 빛 2). 새 렌더러는 모두 그림자를 드리우지 않는다
public static partial class GameSceneBuilder
{
    // 열쇠, 재질 파일 이름(확장자 없이, Assets/Materials/Game), 파일이 없을 때 대신 읽는 M 열쇠 (null = 그 부분을 건너뛴다)
    static readonly string[] kMqMatsLight =
    {
        "mqLBulb", "M_MenuBulb", "bulb",
        "mqLShaft", "M_MenuShaft", null,
        "mqLMist", "M_MenuMist", null,
    };

    // 전구 유리의 발광: 메뉴 전용 재질과 MenuSceneFx(깜빡임에 맞춰 어두워짐)가 이 값을 쓴다. 함께 쓰는 M_Bulb는 (2.5, 1.8, 1.0)에 밝은 바탕색이라
    // 4.5 cm 아래의 불빛(TunnelLamp)을 받아 유리가 1000배쯤으로 하얗게 날아갔다: 메뉴 전용 유리는 바탕색을 검게 해서 이 발광만 보인다
    static readonly Color MqLBulbEmission = new Color(1.45f, 1.0f, 0.52f);
    // 주변광: 예전 (0.1, 0.11, 0.15)보다 조금 어둡고 차갑게 — 터널 안(왼쪽 메뉴 글자 뒤)이 더 가라앉는다. 안개·달빛·반사 프로브 값은 그대로 둔다
    static readonly Color MqLAmbient = new Color(0.085f, 0.097f, 0.14f);
    const float MqLLampYaw = 40f;          // 전등갓을 돌려 놓는 각도 (녹 무늬가 카메라 쪽으로 오게, 사진을 보고 고른다)
    // 빛줄기 세기 (판마다 0.7~1배). 0.045에서 시작해 사진을 보고 올린다: 터널 바닥(밝기 0.018)이 어두워 0.085면 판 하나가 바닥보다 몇 배 밝게 더해져 파란 널빤지처럼 보일 수 있다
    const float MqLShaftAlpha = 0.045f;
    const float MqLMistAlpha = 0.11f;      // 낮은 안개 한 덩어리의 불투명도
    const string MqLSoftCircle = "Assets/Resources/Effects/T_SoftCircle.png"; // 날씨 안개가 쓰는 부드러운 원 그림 (읽기만)

    // 빛줄기 판: 입구 쪽 x, 아치에서 내려온 거리, 너비, 세기. 달빛 방향을 따라 바닥까지 뻗는다.
    // notes/light_sim.py로 확인: 시야각 70에서 화면 x 54~92 % (카메라 흔들림 포함 50 % 이상) — 왼쪽 46 %(메뉴 글자)에는 들어오지 않는다
    static readonly float[] kMqLShafts =
    {
        0.30f, 0.22f, 0.55f, 1.0f,
        0.85f, 0.20f, 0.75f, 0.8f,
        1.30f, 0.22f, 0.50f, 1.0f,
        1.62f, 0.22f, 0.55f, 0.7f,
    };

    // 준비 메뉴: 메뉴 전용 보정 파일(MqProfileBegin/Add/End)과 재질·그림을 만든다. 만든 재질은 made에 넣는다 (뼈대가 저장한다)
    static void MqPrepLight(List<Material> made)
    {
        // ---- 보정: 예전 MenuProfile(밝기 +0.95, 대비 16, 번짐 0.9 / 기준 0.85)에서 번짐 기준을 올리고 대비를 키운다. 어두운 곳은 차갑게, 밝은 곳은 따뜻하게 ----
        // 효과 종류는 예전 여섯 가지를 모두 남긴다 (GameSettings가 종류로 찾아 켜고 끄고, ColorAdjustments의 밝기를 기준값으로 읽는다)
        var p = MqProfileBegin();
        MqProfileAdd<Tonemapping>(p).mode.Override(TonemappingMode.ACES);
        var ca = MqProfileAdd<ColorAdjustments>(p);
        ca.postExposure.Override(0.8f);
        ca.contrast.Override(22f);
        ca.saturation.Override(-24f);
        ca.colorFilter.Override(new Color(0.88f, 0.92f, 1.04f));
        var st = MqProfileAdd<SplitToning>(p);
        st.shadows.Override(new Color(0.40f, 0.47f, 0.60f));    // 회색(0.5)보다 어두운 파랑: 그늘이 차가워지고 밝아지지는 않는다
        st.highlights.Override(new Color(0.62f, 0.52f, 0.40f)); // 전등·불빛 쪽은 따뜻하게
        st.balance.Override(-15f);
        var vg = MqProfileAdd<Vignette>(p);
        vg.intensity.Override(0.47f);
        vg.smoothness.Override(0.5f);
        var fg = MqProfileAdd<FilmGrain>(p);
        fg.type.Override(FilmGrainLookup.Medium3);
        fg.intensity.Override(0.45f);
        fg.response.Override(0.75f);
        var bl = MqProfileAdd<Bloom>(p);
        // 예전에 하얗게 날아간 까닭은 불빛을 코앞에서 받은 전구 유리(선형 1000쯤)가 상한 없이 번진 것: 상한(clamp 3.5)이 그것을 막는다.
        // 기준 1.05: 전구 유리(발광 1.45)와 가로등 불빛만 번진다. 안개 낀 입구(0.5 아래)는 번지지 않는다
        bl.threshold.Override(1.05f);
        bl.intensity.Override(0.55f);
        bl.scatter.Override(0.62f);
        bl.clamp.Override(3.5f);
        MqProfileAdd<ChromaticAberration>(p).intensity.Override(0.14f);
        MqProfileEnd(p);

        // ---- 전구 유리: 발광만 보이게 한다. 바탕색 검정 + 매끈함 0 + 반사광 끔 — 불빛(TunnelLamp)이 유리 표면에서 4.5 cm라 받은 빛이 남으면 발광 값·깜빡임이 묻힌다 ----
        var bulbMat = Emissive("M_MenuBulb", Color.black, MqLBulbEmission);
        bulbMat.SetFloat("_Smoothness", 0f);
        bulbMat.SetFloat("_SpecularHighlights", 0f); // URP 재질 검증이 이 값으로 키워드를 다시 정한다: 둘을 같이 적는다
        bulbMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        // RealtimeEmissive: URP가 재질을 불러오거나 들여올 때 _EMISSION을 끄지 않는다 (표시가 0이면 끈다, KGlowingSignGi 설명). 메뉴 전용 파일이라 값을 바꿔도 된다
        bulbMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(bulbMat);
        made.Add(bulbMat);

        // ---- 빛줄기: 더하기 섞기, 벽·바닥에 닿는 곳은 부드럽게 사라진다 (빛은 만들지 않는다) ----
        var shaftTex = MqTex("menu_light_shaft", 128, 256, false, 256, () => MqLShaftPixels(128, 256), alpha: true, repeat: false);
        if (shaftTex != null)
        {
            var shaft = ParticleMat("M_MenuShaft", new Color(0.60f, 0.70f, 0.92f, 1f), true);
            MqLParticleSetup(shaft, shaftTex, true, 0.9f, true);
            made.Add(shaft);
        }

        // ---- 낮은 안개: 알파 섞기, 땅에 닿는 곳은 부드럽게 ----
        var circle = AssetDatabase.LoadAssetAtPath<Texture2D>(MqLSoftCircle);
        if (circle != null)
        {
            var mist = ParticleMat("M_MenuMist", Color.white, false);
            MqLParticleSetup(mist, circle, false, 1.4f, false);
            made.Add(mist);
        }
        else Debug.LogWarning("[GameSceneBuilder] 메인 메뉴 품질 에셋: 부드러운 원 그림이 없어 낮은 안개 재질을 만들지 않는다 (" + MqLSoftCircle + ")");
    }

    // 입자 재질 마무리 (URP Particles/Unlit): 그림, 부드러운 가장자리(깊이 텍스처), 양면. 재질 검증이 다시 계산해도 같은 값이 나오게 거리·큐 값도 속성으로 적는다
    static void MqLParticleSetup(Material m, Texture2D tex, bool additive, float softFar, bool twoSided)
    {
        Vfx.Configure(m, additive, true, false);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_SoftParticlesNearFadeDistance", 0f);
        m.SetFloat("_SoftParticlesFarFadeDistance", softFar);
        m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / softFar, 0f, 0f));
        m.SetFloat("_QueueOffset", additive ? 2f : 0f);
        m.SetFloat("_Cull", twoSided ? 0f : 2f);
        EditorUtility.SetDirty(m);
    }

    // 빛줄기 그림 (알파만, 색은 흰색): 가로 = 판의 너비 (가는 줄기 여럿), 세로 = 길이 (v 0 = 입구 쪽, 1 = 바닥 쪽).
    // 입구 쪽 3분의 1은 비워 둔다: 화면에서 그 부분은 거리 풍경(좀비 머리 높이) 위에 겹친다. 줄기는 거리 바닥 높이부터 터널 바닥까지만 보인다
    static Color32[] MqLShaftPixels(int w, int h)
    {
        var r = new System.Random(52311);
        const int N = 7;
        var cx = new float[N]; var cw = new float[N]; var ck = new float[N];
        for (int i = 0; i < N; i++)
        {
            cx[i] = 0.12f + 0.76f * (float)r.NextDouble();
            cw[i] = 0.035f + 0.09f * (float)r.NextDouble();
            ck[i] = 0.45f + 0.55f * (float)r.NextDouble();
        }
        var across = new float[w];
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w, s = 0f;
            for (int i = 0; i < N; i++) { float d = (u - cx[i]) / cw[i]; s += ck[i] * Mathf.Exp(-d * d); }
            float env = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.5f); // 양옆 끝은 0
            across[x] = env * (0.3f + 0.7f * Mathf.Clamp01(s));
        }
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float along = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.33f, 0.78f, v)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.88f, 1f, v)));
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(across[x] * along)));
        }
        return px;
    }

    // 1단계: 보정 파일은 Menu.cs 고리(MqMenuProfile)가 이미 볼륨에 걸었다 (c.profileLoaded). 여기서는 주변광과 전구·전등갓
    static void MqStage1Light(MqCtx c)
    {
        RenderSettings.ambientLight = MqLAmbient;
        if (!c.profileLoaded) MqNote("조명: 메뉴 전용 보정 파일이 없어 번짐·대비는 예전 그대로 (준비 메뉴 먼저)");
        MqLLamp(c);
    }

    // 작업등: 맨 전구(LampBulb)와 줄(LampCord)을 지우고, 같은 자리에 전구 묶음(Glass·Cord·Socket)을 지어 갓 달린 천장 전등(shelter_ceiling_lamp_01)을 단다.
    // 불빛(TunnelLamp)은 손대지 않는다: 이름·자리·세기·그림자·깜빡임 그대로. 유리 가운데도 예전 자리 그대로 (0.5, 2.9, -2.6)
    static void MqLLamp(MqCtx c)
    {
        var g = MqGroup(c.root, "Light");
        var old = c.tunnel != null ? c.tunnel.Find("LampBulb") : null;
        Vector3 pos = old != null ? old.position : new Vector3(0.5f, TunnelWallH + TunnelRadius - 0.45f, -2.6f);
        if (c.tunnel != null) MqRemove(c.tunnel, "LampBulb", "LampCord");
        Light lamp = null;
        foreach (var l in c.root.GetComponentsInChildren<Light>(true)) if (l.name == "TunnelLamp") lamp = l;

        // 천장 면: 전구 위 둥근 천장의 높이. 줄·봉은 3 cm 더 올려 천장 속에서 끝난다 (예전 상자 아치든 새 매끈한 아치든 안쪽 면보다 위)
        float dx = Mathf.Min(Mathf.Abs(pos.x), TunnelRadius - 0.05f);
        float top = TunnelWallH + Mathf.Sqrt(TunnelRadius * TunnelRadius - dx * dx) + 0.03f - pos.y;

        var bulb = Group("Bulb", g, g.InverseTransformPoint(pos));
        var glass = Prim(PrimitiveType.Sphere, "Glass", bulb, Vector3.zero, Vector3.one * 0.11f, MqMat("mqLBulb", "bulb"));
        float half = Mathf.Max(0.02f, (top - 0.05f) * 0.5f);
        Prim(PrimitiveType.Cylinder, "Cord", bulb, new Vector3(0f, 0.05f + half, 0f), new Vector3(0.01f, half, 0.01f), MqMat("tire", "metal", "dirty"));
        Prim(PrimitiveType.Cylinder, "Socket", bulb, new Vector3(0f, 0.07f, 0f), new Vector3(0.04f, 0.03f, 0.04f), MqMat("metal", "dirty"));
        foreach (var r in bulb.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;

        // 전등갓: 모델의 소켓 아래 끝이 유리 꼭대기에 물린다 (방공호 천장 전등과 같은 도우미). 모델이 없으면 전구·소켓·줄 그대로
        bool shade = false;
        if (MqTripoReady(TpCeilingLamp))
        {
            try { shade = TpCeilingLampSwap(bulb, MqLLampYaw); }
            catch (System.Exception e) { Debug.LogWarning("[GameSceneBuilder] MainMenu 품질: 전등갓을 달다 멈춤 — 전구·줄 그대로: " + e.Message); }
        }
        if (shade)
        {
            // 모델은 천장 높이 2.6 m 방의 전구(천장 아래 25 cm)에 맞춘 길이라 여기서는 받침판이 천장에 닿지 않는다: 받침판 위로 봉을 이어 천장 속까지 올린다
            var holder = bulb.Find("Tripo_" + TpCeilingLamp);
            if (holder != null && MqLLampTop(holder, out var plate))
            {
                var lp = bulb.InverseTransformPoint(plate);
                float gap = top - lp.y;
                if (gap > 0.005f)
                {
                    var rod = Prim(PrimitiveType.Cylinder, "LampRod", bulb, new Vector3(lp.x, lp.y - 0.01f + (gap + 0.01f) * 0.5f, lp.z), new Vector3(0.014f, (gap + 0.01f) * 0.5f, 0.014f), MqMat("metal", "dirty"));
                    rod.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            else MqNote("조명: 전등갓 꼭대기를 찾지 못해 천장까지 잇는 봉을 놓지 않음");
        }
        else MqNote("조명: 전등갓 모델을 놓지 못해 전구·소켓·줄만");

        // 전구 유리가 불빛의 깜빡임을 따라 어두워진다 (렌더러에만 값을 준다. 함께 쓰는 M_Bulb로 대신했을 때도 실행 중에는 낮춘 발광이 된다). 빗방울은 6단계가 켠다
        var fx = g.GetComponent<MenuSceneFx>();
        if (fx == null) fx = g.gameObject.AddComponent<MenuSceneFx>();
        fx.puddleRain = false;
        if (lamp != null)
        {
            var fl = lamp.GetComponent<FlickerLight>();
            fx.bulbLight = lamp;
            fx.bulbGlass = glass.GetComponent<MeshRenderer>();
            fx.bulbBaseIntensity = fl != null ? fl.baseIntensity : lamp.intensity;
            fx.bulbEmission = MqLBulbEmission;
        }
        else MqNote("조명: TunnelLamp 불빛을 찾지 못함 (전구 유리는 재질 값 그대로 빛난다)");
    }

    // 전등 모델의 꼭대기(천장 받침판) 가운데, 월드 좌표. 가장 가벼운 판(q0)의 정점 가운데 맨 위 2 % 높이 안의 것들을 평균한다
    static bool MqLLampTop(Transform holder, out Vector3 topCentre)
    {
        topCentre = Vector3.zero;
        MeshFilter mf = null;
        foreach (var f in holder.GetComponentsInChildren<MeshFilter>())
            if (f.sharedMesh != null && (mf == null || f.sharedMesh.vertexCount < mf.sharedMesh.vertexCount)) mf = f;
        if (mf == null) return false;
        Vector3[] vs;
        try { vs = mf.sharedMesh.vertices; }
        catch (System.Exception) { vs = null; }
        if (vs == null || vs.Length == 0)
        {
            // 정점을 읽지 못하면 렌더러 상자의 윗면 가운데로 대신한다
            var b = mf.GetComponent<MeshRenderer>().bounds;
            topCentre = new Vector3(b.center.x, b.max.y, b.center.z);
            return true;
        }
        float hi = float.MinValue, lo = float.MaxValue;
        var world = new Vector3[vs.Length];
        for (int i = 0; i < vs.Length; i++)
        {
            world[i] = mf.transform.TransformPoint(vs[i]);
            hi = Mathf.Max(hi, world[i].y);
            lo = Mathf.Min(lo, world[i].y);
        }
        float lim = hi - (hi - lo) * 0.02f;
        Vector3 sum = Vector3.zero; int n = 0;
        foreach (var w in world) if (w.y >= lim) { sum += w; n++; }
        if (n == 0) return false;
        topCentre = new Vector3(sum.x / n, hi, sum.z / n);
        return true;
    }

    // 6단계: 좀비 둘을 a·b로 (variant 0·1), 빛줄기, 낮게 깔린 안개, 웅덩이 빗방울(MenuSceneFx)
    static void MqStage6Fx(MqCtx c)
    {
        // 좀비: 예전 값은 |round(z)| % 4 = 0·2라 둘 다 모델 a였다 (CharacterModels가 % 2로 고른다). 가까운 쪽부터 a·b — 자리·자세는 그대로, 런타임 코드는 고치지 않는다
        var zs = new List<CharacterFigure>(c.zombies);
        zs.Sort((a, b) => a.transform.position.z.CompareTo(b.transform.position.z));
        for (int i = 0; i < zs.Count; i++)
        {
            zs[i].variant = i % 2;
            if (i % 2 == 1)
            {
                // b는 자세도 다르게: 두 모델은 머리·피 자리만 달라 멀리서는 같은 그림자다. 팔을 늘어뜨리고 더 구부정하게, 고개는 반대로 (자리·방향은 그대로, PoseZombie는 고치지 않는다)
                zs[i].bodyPose = new Vector3(22f, 0f, -7f);
                zs[i].armLPose = new Vector3(-14f, 0f, -9f);
                zs[i].armRPose = new Vector3(-24f, 0f, 12f);
                zs[i].headPose = new Vector3(18f, -20f, -16f);
            }
            EditorUtility.SetDirty(zs[i]);
        }
        if (zs.Count != 2) MqNote($"효과: 메뉴 좀비가 {zs.Count}마리 (2마리로 알고 짰다)");

        var g = MqGroup(c.root, "Fx");
        MqLShafts(c, g);
        MqLMist(g);

        // 웅덩이 빗방울 무늬: PuddleFx가 매 프레임 끄는 전역 값을 그 뒤에 다시 켠다 (PuddleFx는 고치지 않는다). 1단계가 붙인 것이 있으면 그것을 쓴다
        var fx = c.root.GetComponentInChildren<MenuSceneFx>(true);
        if (fx == null) fx = g.gameObject.AddComponent<MenuSceneFx>();
        fx.puddleRain = true;
    }

    // 빛줄기: 입구 아치 바로 안쪽에서 달빛 방향으로 바닥까지 뻗는 얇은 판 넷 (판마다 삼각형 12개). 판은 달빛 방향을 축으로 카메라 쪽을 본다.
    // 빛(Light)은 없다: 더하기 섞기 재질뿐. 달빛이 입구로 들어오지 않는 각도면 놓지 않는다
    static void MqLShafts(MqCtx c, Transform g)
    {
        var mat = MqMat("mqLShaft");
        if (mat == null) { MqNote("효과: 빛줄기 재질이 없어 건너뜀 (준비 메뉴 먼저)"); return; }
        if (c.moon == null) return;
        Vector3 L = c.moon.transform.forward;
        if (L.y > -0.3f || L.z > -0.3f) { MqNote("효과: 달빛이 입구 안으로 들지 않는 각도라 빛줄기를 놓지 않음"); return; }

        const float z0 = 0.42f, yEnd = 0.10f; // 입구 테두리(z 0~0.5) 안쪽에서 시작해 바닥 조금 위에서 끝난다
        const int rows = 6;
        for (int k = 0; k + 3 < kMqLShafts.Length; k += 4)
        {
            float x0 = kMqLShafts[k], drop = kMqLShafts[k + 1], width = kMqLShafts[k + 2], strength = kMqLShafts[k + 3];
            float y0 = TunnelWallH + Mathf.Sqrt(TunnelRadius * TunnelRadius - x0 * x0) - drop;
            var a = new Vector3(x0, y0, z0);
            float len = (y0 - yEnd) / -L.y;
            var toCam = (MqCamPos - (a + L * (len * 0.5f))).normalized;
            var W = Vector3.Cross(L, toCam).normalized;   // 판의 너비 방향
            var N = Vector3.Cross(W, L).normalized;       // 카메라 쪽을 보는 면
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>(); var col = new List<Color32>();
            byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(MqLShaftAlpha * strength));
            for (int r = 0; r <= rows; r++)
            {
                float t = (float)r / rows;
                var p = a + L * (len * t);
                float w = width * (0.8f + 0.2f * t) * 0.5f;
                v.Add(p - W * w); v.Add(p + W * w);
                n.Add(N); n.Add(N);
                uv.Add(new Vector2(0f, t)); uv.Add(new Vector2(1f, t));
                col.Add(new Color32(255, 255, 255, alpha)); col.Add(new Color32(255, 255, 255, alpha));
                if (r == rows) break;
                int i = r * 2;
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i + 1); tris.Add(i + 3); tris.Add(i + 2);
            }
            var mesh = MqMesh("light_shaft_" + (k / 4), v, n, uv, tris);
            if (mesh.vertexCount == col.Count) mesh.SetColors(col); // 세기는 정점 색의 알파로 (재질은 하나)
            var go = MqObject("LightShaft", g, Vector3.zero, Quaternion.identity, mesh, mat, false, false);
            GameObjectUtility.SetStaticEditorFlags(go, 0); // 투명한 판 넷을 한 메시로 합치지 않는다 (멀고 가까운 순서가 판마다 따로 정해지게)
        }
    }

    // 낮게 깔린 안개: 입구 앞 거리(월드 x -5~9, z 3~27, 높이 0.15~0.55) 위를 바람 방향(+x, 비와 같다)으로 천천히 흐르는 납작하고 넓은 덩어리.
    // 터널 밖에만 있다: 카메라에서는 입구 구멍 안으로만 보인다. 입자 수는 그래픽 설정이 알아서 줄인다 (GameSettings: 씬의 입자 뿜는 양 × 배율)
    static void MqLMist(Transform g)
    {
        var mat = MqMat("mqLMist");
        if (mat == null) { MqNote("효과: 낮은 안개 재질이 없어 건너뜀 (준비 메뉴 먼저)"); return; }
        var go = new GameObject("LowMist");
        go.transform.SetParent(g, false);
        go.transform.localPosition = new Vector3(2f, 0.35f, 15f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0f);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(3.5f, 6f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startSizeZ = new ParticleSystem.MinMaxCurve(1f, 1f);
        main.startColor = new Color(0.56f, 0.62f, 0.76f, MqLMistAlpha);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 140;
        main.prewarm = true;
        var emission = ps.emission;
        emission.rateOverTime = 6f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 0.4f, 24f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = grad;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.maxParticleSize = 2f;
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }
}
