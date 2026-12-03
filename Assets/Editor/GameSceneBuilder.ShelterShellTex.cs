using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 방공호 껍데기 재질과 그림 (맵 리팩토링 1라운드, 2026-12-03). 그림은 모두 코드로 그린다 (내려받는 것 없음, Assets/Generated/Shelter).
// 방공호 전용 재질을 새 이름으로 만든다: 도시·102동이 함께 쓰는 M_ConcreteWall 등은 건드리지 않는다.
// 이름 앞부분(M_ConcreteWall·M_CrackedWall·M_ConcreteFloor·M_DirtyConcrete)은 그대로 두어 발소리(Footsteps.cs)·타격 효과(ImpactSurface.cs)의 판정이 바뀌지 않는다.
// 바탕은 예전과 같은 Poly Haven 색·요철(2.5 m에 한 장, 410 px/m)이고, 그 위에 '디테일 맵'으로 큰 그림을 한 겹 곱한다:
//  - 벽: 가로 5 m × 세로 벽 높이에 한 장. 벽 아래쪽 칠(허리 높이 2색 도장)과 벗겨짐, 바닥 쪽 때, 천장에서 흘러내린 물 자국, 거푸집 이음·폼타이 구멍, 가는 금
//  - 바닥: 5 m × 5 m. 줄눈, 젖은 얼룩, 금, 먼지
//  - 천장: 5 m × 5 m. 널 거푸집 자국, 물 얼룩 테, 그을음
// 디테일 맵은 0.5 회색이 '그대로'이고 색을 곱한다 (URP Lit _DETAIL_MULX2). 벽 상자의 UV는 바닥에서 0으로 시작하므로 세로 배율 = 2.5 / 벽 높이로 맞춘다.
public static partial class GameSceneBuilder
{
    // 그림을 다시 그릴지 가르는 표시 (그림 코드를 고치면 올린다). .meta의 userData에 적어 두고 같으면 다시 그리지 않는다
    const string ShellTexVersion = "shell-r1-2";
    const float ShellWallSpan = 5f;   // 벽 디테일 한 장의 가로 길이 (m)
    const float ShellFlatSpan = 5f;   // 바닥·천장 디테일 한 장의 한 변 (m)
    const float ShellDadoY = 1.15f;   // 벽 아래쪽 칠의 높이 (m)
    // 벽·천장 밝기: 예전 방공호 벽·천장은 금 디테일 맵(sRGB 회색)이 곱해져 바탕의 0.42배로 보였다. 그 밝기를 잇되 조금 밝힌다 (아래쪽 칠이 어두워지는 만큼)
    const float ShellWallGain = 0.52f, ShellCeilGain = 0.46f;

    // 얼룩 그림(2×2 칸)의 칸: 기름, 그을음, 흘러내린 자국, 젖은 얼룩
    static readonly Rect ShellCellOil = new Rect(0f, 0.5f, 0.5f, 0.5f), ShellCellSoot = new Rect(0.5f, 0.5f, 0.5f, 0.5f), ShellCellDrip = new Rect(0f, 0f, 0.5f, 0.5f), ShellCellDamp = new Rect(0.5f, 0f, 0.5f, 0.5f);
    // 스텐실 그림(1024×512)의 칸
    static readonly Rect ShellStencilName = new Rect(0f, 0.75f, 1f, 0.25f), ShellStencilSub = new Rect(0f, 0.5f, 1f, 0.25f), ShellStencilExit = new Rect(0f, 0.25f, 0.5f, 0.25f), ShellStencilGen = new Rect(0.5f, 0.25f, 0.5f, 0.25f), ShellStencilKeepOut = new Rect(0f, 0f, 1f, 0.25f);

    static Material SM(string key, string fallback) => M.TryGetValue(key, out var m) && m != null ? m : M[fallback];

    static readonly string[] kShellMatKeys = { "sWall", "sCorr", "sTunnel", "sFloor", "sCeil", "sBase", "sStain", "sOil", "sStencil", "sVoid" };

    // 껍데기 재질을 만든다. 도중에 멈추면 열쇠를 모두 지워 예전 모습으로 짓게 한다 (씬·메시 묶음을 만들기 전에 부른다)
    static void ShelterShellMaterialsSafe()
    {
        foreach (var k in kShellMatKeys) M.Remove(k);
        try { ShelterShellMaterials(); }
        catch (System.Exception e)
        {
            Debug.LogError("[GameSceneBuilder] Shelter: 껍데기 재질·그림을 만들다 멈춤 — 예전 모습으로 짓는다: " + e);
            foreach (var k in kShellMatKeys) M.Remove(k);
            KReleaseFonts();
        }
    }

    static void ShelterShellMaterials()
    {
        var wallA = ShellTex("shell_wall_detail", 2048, 1024, false, 2048, () => ShellWallPixels(3.0f, true, 4100, 2048, 1024, 0), srgb: false);
        var wallN = ShellTex("shell_wall_detail_normal", 2048, 1024, true, 1024, () => ShellWallPixels(3.0f, true, 4100, 2048, 1024, 1));
        var corrA = ShellTex("shell_corridor_detail", 2048, 1024, false, 2048, () => ShellWallPixels(2.6f, true, 4200, 2048, 1024, 0), srgb: false);
        var corrN = ShellTex("shell_corridor_detail_normal", 2048, 1024, true, 1024, () => ShellWallPixels(2.6f, true, 4200, 2048, 1024, 1));
        var tunA = ShellTex("shell_tunnel_detail", 2048, 1024, false, 1024, () => ShellWallPixels(2.6f, false, 4300, 2048, 1024, 0), srgb: false);
        var tunN = ShellTex("shell_tunnel_detail_normal", 2048, 1024, true, 1024, () => ShellWallPixels(2.6f, false, 4300, 2048, 1024, 1));
        var floorA = ShellTex("shell_floor_detail", 1024, 1024, false, 1024, () => ShellFloorPixels(4400, 1024, 0), srgb: false);
        var floorN = ShellTex("shell_floor_detail_normal", 1024, 1024, true, 1024, () => ShellFloorPixels(4400, 1024, 1));
        var floorS = ShellTex("shell_floor_smooth", 512, 512, false, 512, () => ShellFloorSmoothPixels(4450, 512), linear: true);
        var ceilA = ShellTex("shell_ceiling_detail", 1024, 1024, false, 1024, () => ShellCeilingPixels(4500, 1024, 0), srgb: false);
        var ceilN = ShellTex("shell_ceiling_detail_normal", 1024, 1024, true, 1024, () => ShellCeilingPixels(4500, 1024, 1));
        var stains = ShellTex("shell_stains", 1024, 1024, false, 1024, () => ShellStainPixels(4600, 1024), alpha: true, repeat: false);
        var stencil = ShellTex("shell_stencils", 1024, 512, false, 1024, ShellStencilPixels, alpha: true, repeat: false, ver: "shell-r1-3");
        KReleaseFonts();

        const float tile = 2.5f;
        M["sWall"] = ShellDetailMat("M_ConcreteWall_Shelter", "concrete_wall_008", new Color(0.72f, 0.71f, 0.69f), 0.15f, wallA, wallN, new Vector2(tile / ShellWallSpan, tile / 3.0f), 1f);
        M["sCorr"] = ShellDetailMat("M_CrackedWall_Shelter", "cracked_concrete_wall", new Color(0.66f, 0.66f, 0.64f), 0.15f, corrA, corrN, new Vector2(tile / ShellWallSpan, tile / 2.6f), 1f);
        M["sTunnel"] = ShellDetailMat("M_CrackedWall_ShelterTunnel", "cracked_concrete_wall", new Color(0.6f, 0.59f, 0.57f), 0.12f, tunA, tunN, new Vector2(tile / ShellWallSpan, tile / 2.6f), 1f);
        M["sFloor"] = ShellDetailMat("M_ConcreteFloor_Shelter", "concrete_floor_worn_001", new Color(0.68f, 0.68f, 0.66f), 1f, floorA, floorN, new Vector2(tile / ShellFlatSpan, tile / ShellFlatSpan), 1f);
        if (floorS != null)
        {
            M["sFloor"].SetTexture("_MetallicGlossMap", floorS);
            M["sFloor"].EnableKeyword("_METALLICSPECGLOSSMAP");
            M["sFloor"].SetFloat("_SmoothnessTextureChannel", 0);
        }
        else M["sFloor"].SetFloat("_Smoothness", 0.2f);
        M["sCeil"] = ShellDetailMat("M_DirtyConcrete_Shelter", "dirty_concrete", new Color(0.62f, 0.62f, 0.6f), 0.12f, ceilA, ceilN, new Vector2(tile / ShellFlatSpan, tile / ShellFlatSpan), 1f);
        // 걸레받이·개구부 테두리: 어둡게 칠한 콘크리트 (디테일 없음)
        M["sBase"] = TexMat("M_ConcreteWall_ShelterBase", "concrete_wall_008", new Color(0.26f, 0.26f, 0.245f), 0.22f);
        M["sStain"] = ShellAlphaMat("M_ShelterStain", stains, 0.08f, -20);
        M["sOil"] = ShellAlphaMat("M_ShelterOil", stains, 0.72f, -19);
        M["sStencil"] = ShellAlphaMat("M_ShelterStencil", stencil, 0.1f, -18);
        // 무너진 구멍 너머: 빛을 받지 않는 검정 (손전등을 비춰도 회색 상자로 보이지 않게)
        var voidMat = LoadOrCreate("M_ShelterVoid", Shader.Find("Universal Render Pipeline/Unlit"));
        voidMat.SetColor("_BaseColor", new Color(0.004f, 0.004f, 0.004f, 1f));
        EditorUtility.SetDirty(voidMat);
        M["sVoid"] = voidMat;
    }

    static Material ShellDetailMat(string name, string baseTex, Color tint, float smoothness, Texture2D detail, Texture2D detailNormal, Vector2 detailScale, float detailNormalScale)
    {
        var m = TexMat(name, baseTex, tint, smoothness);
        if (detail != null)
        {
            m.SetTexture("_DetailAlbedoMap", detail);
            m.SetTexture("_DetailNormalMap", detailNormal);
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.SetFloat("_DetailNormalMapScale", detailNormalScale);
            m.SetTextureScale("_DetailAlbedoMap", detailScale);
            m.EnableKeyword("_DETAIL_MULX2");
            m.DisableKeyword("_DETAIL_SCALED");
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // 알파 섞기 재질 (URP Lit 투명). 큐는 3000 + queueOffset: 재질 검증이 다시 계산해도 같은 값이 나오게 _QueueOffset으로 준다
    static Material ShellAlphaMat(string name, Texture2D tex, float smoothness, int queueOffset)
    {
        var m = TexMat(name, null, Color.white, smoothness);
        m.SetTexture("_BaseMap", tex);
        m.SetTexture("_MainTex", tex);
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", 0);
        m.SetFloat("_BlendModePreserveSpecular", 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.SetFloat("_AlphaClip", 0);
        m.SetFloat("_QueueOffset", queueOffset);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("SHADOWCASTER", false);
        m.SetShaderPassEnabled("MOTIONVECTORS", false);
        m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
        EditorUtility.SetDirty(m);
        return m;
    }

    // 그림 한 장: 표시(ShellTexVersion)가 같고 파일이 있으면 그대로 불러 쓰고, 아니면 paint로 그려 저장한다
    // srgb: 색 그림이면 참. 디테일 맵은 거짓: 이 프로젝트는 선형 색 공간이라, sRGB로 들여오면 0.5 회색이 0.21로 읽혀 '그대로'가 아니라 0.43배가 된다
    static Texture2D ShellTex(string name, int w, int h, bool normal, int maxSize, System.Func<Color32[]> paint, bool alpha = false, bool repeat = true, bool linear = false, bool srgb = true, string ver = null)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Generated")) AssetDatabase.CreateFolder("Assets", "Generated");
        if (!AssetDatabase.IsValidFolder(GrimeDir)) AssetDatabase.CreateFolder("Assets/Generated", "Shelter");
        string path = $"{GrimeDir}/{name}.png";
        string stamp = (ver ?? ShellTexVersion) + ":" + w + "x" + h; // ver: 이 그림만 다시 그릴 때 따로 주는 표시
        var old = AssetImporter.GetAtPath(path) as TextureImporter;
        if (old != null && old.userData == stamp && File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var px = paint();
        if (px == null || px.Length != w * h)
        {
            Debug.LogWarning("[GameSceneBuilder] 방공호 껍데기 그림을 그리지 못함: " + name);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        var png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        if (KWriteIfChanged(path, png) || old == null) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        if (AssetImporter.GetAtPath(path) is TextureImporter imp)
        {
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = srgb && !normal && !linear;
            imp.alphaSource = alpha || linear ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.alphaIsTransparency = alpha;
            imp.mipmapEnabled = true;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 6;
            imp.maxTextureSize = maxSize;
            imp.mipmapLimitGroupName = maxSize > 1024 ? HighResGroup : ""; // 2048은 '매우 높음'에서만 (그 아래 단계는 1024)
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.userData = stamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- 노이즈 (가로·세로 칸 수가 달라도 이어지는 값 노이즈) ----------

    static float ShNoise(float u, float v, int cu, int cv, int seed)
    {
        float fx = u * cu, fy = v * cv;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float tx = fx - x0, ty = fy - y0;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        int xa = ((x0 % cu) + cu) % cu, xb = (xa + 1) % cu, ya = ((y0 % cv) + cv) % cv, yb = (ya + 1) % cv;
        float a = GrimeHash(xa, ya, seed), b = GrimeHash(xb, ya, seed), c = GrimeHash(xa, yb, seed), d = GrimeHash(xb, yb, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    static float ShFbm(float u, float v, int cu, int cv, int octaves, int seed)
    {
        float sum = 0, amp = 0.5f, total = 0;
        for (int o = 0; o < octaves; o++)
        {
            sum += ShNoise(u, v, cu << o, cv << o, seed + o * 17) * amp;
            total += amp;
            amp *= 0.5f;
        }
        return sum / total;
    }

    // 선을 층에 그린다 (가로로는 이어 붙는다). 값은 덮임 0~1의 최댓값
    static void ShLine(float[] layer, int w, int h, float x0, float y0, float x1, float y1, float width)
    {
        var a = new Vector2(x0, y0);
        var d = new Vector2(x1 - x0, y1 - y0);
        float len2 = Mathf.Max(1e-6f, d.sqrMagnitude), half = width / 2;
        int ya = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - half - 1)), yb = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + half + 1));
        int xa = Mathf.FloorToInt(Mathf.Min(x0, x1) - half - 1), xb = Mathf.CeilToInt(Mathf.Max(x0, x1) + half + 1);
        for (int y = ya; y <= yb; y++)
            for (int x = xa; x <= xb; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float k = Mathf.Clamp01(Vector2.Dot(p - a, d) / len2);
                float cov = Mathf.Clamp01(half - Vector2.Distance(p, a + d * k) + 0.5f);
                if (cov <= 0) continue;
                int xi = ((x % w) + w) % w;
                layer[y * w + xi] = Mathf.Max(layer[y * w + xi], cov);
            }
    }

    // 갈라지는 금 하나: (x, y)에서 angle 쪽으로 steps마디 걷는다
    static void ShCrack(float[] layer, int w, int h, System.Random rnd, float x, float y, float angle, int steps, float step, float width)
    {
        for (int i = 0; i < steps; i++)
        {
            angle += ((float)rnd.NextDouble() - 0.5f) * 0.9f;
            float nx = x + Mathf.Cos(angle) * step, ny = y + Mathf.Sin(angle) * step;
            if (ny < 2 || ny > h - 3) break;
            ShLine(layer, w, h, x, y, nx, ny, width * (1f - 0.5f * i / steps));
            if (i > 2 && rnd.NextDouble() < 0.12)
                ShCrack(layer, w, h, rnd, nx, ny, angle + ((rnd.NextDouble() < 0.5) ? 0.8f : -0.8f), steps / 3, step, width * 0.6f);
            x = nx; y = ny;
        }
    }

    static Color ShMul(Color f, Color tint, float a) => new Color(f.r * Mathf.Lerp(1f, tint.r, a), f.g * Mathf.Lerp(1f, tint.g, a), f.b * Mathf.Lerp(1f, tint.b, a), 1f);

    static Color32 ShDetail(Color f) => new Color32((byte)(Mathf.Clamp01(f.r * 0.5f) * 255f), (byte)(Mathf.Clamp01(f.g * 0.5f) * 255f), (byte)(Mathf.Clamp01(f.b * 0.5f) * 255f), 255);

    // 높이 그림 → 노멀 (가로는 이어 붙고 세로는 끝에서 멈춘다)
    static Color32[] ShNormal(float[] hgt, int w, int h, float strength, bool wrapY)
    {
        var nrm = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float l = hgt[y * w + (x + w - 1) % w], r = hgt[y * w + (x + 1) % w];
                int yd = wrapY ? (y + h - 1) % h : Mathf.Max(0, y - 1), yu = wrapY ? (y + 1) % h : Mathf.Min(h - 1, y + 1);
                float d = hgt[yd * w + x], u = hgt[yu * w + x];
                var v = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                nrm[y * w + x] = new Color32((byte)((v.x * 0.5f + 0.5f) * 255), (byte)((v.y * 0.5f + 0.5f) * 255), (byte)((v.z * 0.5f + 0.5f) * 255), 255);
            }
        return nrm;
    }

    // ---------- 벽 ----------
    // what: 0 = 색(디테일), 1 = 노멀. dado: 아래쪽 칠과 위쪽 흰 칠이 있는 방 (없으면 맨 콘크리트 = 옛 통로)
    static Color32[] ShellWallPixels(float wallH, bool dado, int seed, int W, int H, int what)
    {
        var rnd = new System.Random(seed);
        float pxm = W / ShellWallSpan, pym = H / wallH;
        var crack = new float[W * H];
        var scuff = new float[W * H];
        int cracks = dado ? 4 : 9;
        for (int i = 0; i < cracks; i++)
            ShCrack(crack, W, H, rnd, (float)rnd.NextDouble() * W, (0.25f + 0.7f * (float)rnd.NextDouble()) * H, (float)rnd.NextDouble() * Mathf.PI * 2f, 26 + rnd.Next(30), 9f, dado ? 1.6f : 2.2f);
        if (dado)
            for (int i = 0; i < 16; i++)
            {
                float x0 = (float)rnd.NextDouble() * W, y0 = (0.55f + 0.5f * (float)rnd.NextDouble()) * pym;
                float l = (0.15f + 0.5f * (float)rnd.NextDouble()) * pxm, tilt = ((float)rnd.NextDouble() - 0.5f) * 0.12f;
                ShLine(scuff, W, H, x0, y0, x0 + l, y0 + l * tilt, 1.5f + (float)rnd.NextDouble() * 3f);
            }
        // 천장에서 흘러내린 자국 (x m, 길이 m, 반폭 m, 세기)
        var drips = new List<Vector4>();
        int nDrips = dado ? 11 : 16;
        for (int i = 0; i < nDrips; i++)
            drips.Add(new Vector4((float)rnd.NextDouble() * ShellWallSpan, 0.25f + (float)rnd.NextDouble() * (dado ? 1.2f : 1.9f), 0.012f + (float)rnd.NextDouble() * 0.04f, 0.35f + (float)rnd.NextDouble() * 0.5f));

        var paint = new Color(0.66f, 0.80f, 0.63f);      // 아래쪽 칠 (바랜 국방색, 곱하는 값)
        var white = new Color(1.13f, 1.11f, 1.03f);      // 위쪽 흰 칠 (누렇게 바램)
        var dripCol = new Color(0.62f, 0.55f, 0.46f);
        var rustCol = new Color(0.80f, 0.56f, 0.38f);
        var grimeCol = new Color(0.55f, 0.52f, 0.48f);
        float[] rows = { 0.45f, 1.05f, 1.65f, 2.25f, 2.85f };
        const float pitch = ShellWallSpan / 8f; // 폼타이 구멍 간격 0.625 m
        float seamY = wallH * 0.5f + 0.42f;

        var col = what == 0 ? new Color32[W * H] : null;
        var hgt = what == 1 ? new float[W * H] : null;
        System.Threading.Tasks.Parallel.For(0, H, j =>
        {
            float v = (j + 0.5f) / H, y = v * wallH;
            for (int i = 0; i < W; i++)
            {
                float u = (i + 0.5f) / W, x = u * ShellWallSpan;
                float nBig = ShFbm(u, v, 5, 3, 3, seed + 1), nMid = ShFbm(u, v, 20, 12, 3, seed + 2);
                var f = Color.white * (ShellWallGain * (0.92f + 0.16f * nBig));
                float hh = 0f;

                if (dado)
                {
                    float edge = ShellDadoY + (ShNoise(u, 0.5f, 60, 1, seed + 7) - 0.5f) * 0.014f;
                    if (y < edge)
                    {
                        float low = Mathf.Clamp01(1f - y / 0.55f);
                        float peelN = ShFbm(u, v, 14, 9, 4, seed + 11);
                        float peel = Smooth01(0.60f - low * 0.20f, 0.65f - low * 0.20f, peelN);
                        peel = Mathf.Max(peel, Smooth01(0.80f, 0.84f, ShFbm(u, v, 90, 54, 2, seed + 12)));
                        peel = Mathf.Max(peel, Mathf.Clamp01(scuff[j * W + i]));
                        float pa = 1f - peel;
                        var pc = paint * (0.88f + 0.24f * nMid);
                        f = ShMul(f, pc, pa);
                        if (y > edge - 0.028f) f = ShMul(f, new Color(0.62f, 0.66f, 0.6f), pa * 0.85f); // 칠 윗선의 짙은 띠
                        hh += pa * 0.3f;
                    }
                    else
                    {
                        float flake = Smooth01(0.66f, 0.72f, ShFbm(u, v, 18, 11, 4, seed + 13));
                        f = ShMul(f, white * (0.95f + 0.1f * nMid), 1f - flake);
                        hh += (1f - flake) * 0.18f;
                        f = ShMul(f, new Color(0.95f, 0.9f, 0.78f), Smooth01(0.55f, 0.8f, nBig) * 0.5f); // 누런 얼룩
                    }
                }
                else
                {
                    f *= 0.9f;
                    f = ShMul(f, new Color(1.25f, 1.24f, 1.2f), Smooth01(0.66f, 0.8f, ShFbm(u, v, 9, 5, 4, seed + 14)) * 0.55f); // 백화 (하얗게 핀 자국)
                }

                // 바닥 쪽 때와 튄 자국, 천장 쪽 그늘
                float g = Mathf.Clamp01(1f - y / 0.42f);
                f = ShMul(f, grimeCol, g * g * (0.45f + 0.9f * nMid));
                float topBand = Mathf.Clamp01(1f - (wallH - y) / 0.3f);
                f = ShMul(f, new Color(0.7f, 0.67f, 0.62f), topBand * (0.5f + 0.5f * nMid));

                // 흘러내린 자국
                foreach (var d in drips)
                {
                    float top = wallH - y;
                    if (top > d.y) continue;
                    float t = top / d.y;
                    float wob = (ShNoise(d.x, v, 1, 24, seed + 21) - 0.5f) * 0.03f;
                    float dx = Mathf.Abs(x - d.x - wob);
                    if (dx > ShellWallSpan * 0.5f) dx = ShellWallSpan - dx;
                    float wdt = d.z * (1f - 0.6f * t);
                    float a = Smooth01(wdt, wdt * 0.25f, dx) * Mathf.Pow(1f - t, 0.8f) * d.w;
                    if (a > 0) f = ShMul(f, dripCol, a);
                }

                // 거푸집 이음: 세로 1.25 m마다, 가로 한 줄
                float sx = Mathf.Abs(Mathf.Repeat(x + 0.625f, 1.25f) - 0.625f);
                float seam = Mathf.Max(Smooth01(0.007f, 0.002f, sx), Smooth01(0.007f, 0.002f, Mathf.Abs(y - seamY)));
                f = ShMul(f, new Color(0.78f, 0.77f, 0.75f), seam * 0.8f);
                hh -= seam * 0.45f;

                // 폼타이 구멍과 그 아래 녹물
                float hx = Mathf.Abs(Mathf.Repeat(x, pitch) - pitch * 0.5f); // 구멍 줄은 이음(1.25 m마다)에서 0.31 m 떨어져 있다
                int col8 = Mathf.FloorToInt(Mathf.Repeat(x, ShellWallSpan) / pitch);
                foreach (float ry in rows)
                {
                    if (ry > wallH - 0.1f) continue;
                    float dy = y - ry;
                    float dd = Mathf.Sqrt(hx * hx + dy * dy);
                    float hole = Smooth01(0.014f, 0.008f, dd);
                    if (hole > 0) { f = ShMul(f, new Color(0.4f, 0.38f, 0.36f), hole); hh -= hole * 1.0f; }
                    float hsh = GrimeHash(col8, (int)(ry * 100), seed + 31);
                    if (hsh > 0.55f && dy < 0 && dy > -(0.1f + 0.3f * hsh))
                    {
                        float a = Smooth01(0.011f, 0.003f, hx) * (1f + dy / (0.1f + 0.3f * hsh)) * 0.55f;
                        f = ShMul(f, rustCol, a);
                    }
                }

                // 가는 금
                float cr = Mathf.Clamp01(crack[j * W + i]);
                if (cr > 0) { f = ShMul(f, new Color(0.45f, 0.44f, 0.43f), cr); hh -= cr * 0.9f; }

                if (what == 0) col[j * W + i] = ShDetail(f);
                else hgt[j * W + i] = hh;
            }
        });
        return what == 0 ? col : ShNormal(hgt, W, H, 2.2f, false);
    }

    // ---------- 바닥 ----------
    static Color32[] ShellFloorPixels(int seed, int N, int what)
    {
        var rnd = new System.Random(seed);
        var crack = new float[N * N];
        for (int i = 0; i < 5; i++)
            ShCrack(crack, N, N, rnd, (float)rnd.NextDouble() * N, (0.1f + 0.8f * (float)rnd.NextDouble()) * N, (float)rnd.NextDouble() * Mathf.PI * 2f, 30 + rnd.Next(30), 8f, 1.6f);
        // 떨어진 방울 얼룩 (x, y, 반지름 px, 세기)
        var spots = new List<Vector4>();
        for (int i = 0; i < 46; i++)
            spots.Add(new Vector4((float)rnd.NextDouble() * N, (float)rnd.NextDouble() * N, 3f + (float)rnd.NextDouble() * 14f, 0.25f + (float)rnd.NextDouble() * 0.45f));
        var col = what == 0 ? new Color32[N * N] : null;
        var hgt = what == 1 ? new float[N * N] : null;
        var damp = new Color(0.6f, 0.58f, 0.55f);
        System.Threading.Tasks.Parallel.For(0, N, j =>
        {
            float v = (j + 0.5f) / N;
            for (int i = 0; i < N; i++)
            {
                float u = (i + 0.5f) / N;
                float nBig = ShFbm(u, v, 4, 4, 3, seed + 1), nMid = ShFbm(u, v, 18, 18, 3, seed + 2);
                var f = Color.white * (0.9f + 0.2f * nBig);
                float hh = 0f;
                // 젖은 얼룩: 가장자리가 더 짙다 (말라붙은 테)
                float dn = ShFbm(u, v, 3, 3, 4, seed + 5);
                float wet = Smooth01(0.56f, 0.63f, dn);
                float rim = Smooth01(0.545f, 0.575f, dn) * (1f - Smooth01(0.575f, 0.61f, dn));
                f = ShMul(f, damp, wet * 0.6f);
                f = ShMul(f, new Color(0.62f, 0.56f, 0.48f), rim * 0.7f);
                // 먼지: 밝고 뿌연 자리
                f = ShMul(f, new Color(1.12f, 1.1f, 1.05f), Smooth01(0.55f, 0.8f, ShFbm(u, v, 7, 7, 3, seed + 6)) * 0.5f);
                // 줄눈: 2.5 m마다 (한 장에 가로세로 두 줄)
                float jx = Mathf.Abs(Mathf.Repeat(u * ShellFlatSpan + 1.25f, 2.5f) - 1.25f), jy = Mathf.Abs(Mathf.Repeat(v * ShellFlatSpan + 1.25f, 2.5f) - 1.25f);
                float joint = Mathf.Max(Smooth01(0.011f, 0.004f, jx), Smooth01(0.011f, 0.004f, jy));
                float jdirt = Mathf.Max(Smooth01(0.06f, 0.0f, jx), Smooth01(0.06f, 0.0f, jy)) * (0.3f + 0.7f * nMid);
                f = ShMul(f, new Color(0.45f, 0.43f, 0.4f), joint);
                f = ShMul(f, new Color(0.78f, 0.75f, 0.7f), jdirt * 0.6f);
                hh -= joint * 1.0f;
                foreach (var s in spots)
                {
                    float dx = Wrap(i - s.x, N), dy = Wrap(j - s.y, N);
                    float dd = Mathf.Sqrt(dx * dx + dy * dy) / s.z;
                    if (dd > 1.3f) continue;
                    float a = Smooth01(1.2f, 0.6f, dd * (0.8f + 0.4f * nMid)) * s.w;
                    f = ShMul(f, new Color(0.5f, 0.46f, 0.42f), a);
                }
                float cr = Mathf.Clamp01(crack[j * N + i]);
                if (cr > 0) { f = ShMul(f, new Color(0.4f, 0.39f, 0.38f), cr); hh -= cr * 0.9f; }
                if (what == 0) col[j * N + i] = ShDetail(f);
                else hgt[j * N + i] = hh;
            }
        });
        return what == 0 ? col : ShNormal(hgt, N, N, 2.4f, true);
    }

    // 바닥 매끈함 (바탕 UV, 2.5 m에 한 장): R 금속성 0, A 매끈함. 닳아 반들거리는 자리와 먼지 낀 자리가 섞인다
    static Color32[] ShellFloorSmoothPixels(int seed, int N)
    {
        var px = new Color32[N * N];
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                float u = (i + 0.5f) / N, v = (j + 0.5f) / N;
                float a = ShFbm(u, v, 5, 5, 4, seed), b = ShFbm(u, v, 22, 22, 3, seed + 3);
                float s = 0.1f + 0.34f * Smooth01(0.4f, 0.72f, a) + (b - 0.5f) * 0.1f;
                px[j * N + i] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(s) * 255f));
            }
        return px;
    }

    // ---------- 천장 ----------
    static Color32[] ShellCeilingPixels(int seed, int N, int what)
    {
        var rnd = new System.Random(seed);
        // 물 얼룩 테 (x, y, 반지름 px)
        var rings = new List<Vector3>();
        for (int i = 0; i < 6; i++)
            rings.Add(new Vector3((float)rnd.NextDouble() * N, (float)rnd.NextDouble() * N, 50f + (float)rnd.NextDouble() * 110f));
        const float plank = 0.2f; // 널 거푸집 폭 (m)
        int planks = Mathf.RoundToInt(ShellFlatSpan / plank);
        var col = what == 0 ? new Color32[N * N] : null;
        var hgt = what == 1 ? new float[N * N] : null;
        System.Threading.Tasks.Parallel.For(0, N, j =>
        {
            float v = (j + 0.5f) / N;
            for (int i = 0; i < N; i++)
            {
                float u = (i + 0.5f) / N;
                float nBig = ShFbm(u, v, 4, 4, 3, seed + 1), nMid = ShFbm(u, v, 16, 16, 3, seed + 2);
                var f = Color.white * (ShellCeilGain * (0.88f + 0.2f * nBig));
                float hh = 0f;
                // 널 자국: v 방향으로 나란한 널. 널마다 밝기가 조금 다르고, 널 길이 방향(u)으로 결이 흐른다
                float pv = v * planks;
                int pi = Mathf.FloorToInt(pv) % planks;
                float inP = pv - Mathf.Floor(pv);
                float gap = Smooth01(0.045f, 0.01f, Mathf.Min(inP, 1f - inP));
                float tone = 0.93f + 0.14f * GrimeHash(pi, 7, seed + 9);
                float grain = ShNoise(u, v, 6, 220, seed + 10 + pi);
                f *= tone * (0.96f + 0.08f * grain);
                f = ShMul(f, new Color(0.62f, 0.6f, 0.58f), gap * 0.9f);
                hh += (grain - 0.5f) * 0.25f - gap * 0.9f + GrimeHash(pi, 3, seed + 8) * 0.25f;
                // 물 얼룩: 누런 속과 짙은 테
                foreach (var r in rings)
                {
                    float dx = Wrap(i - r.x, N), dy = Wrap(j - r.y, N);
                    float dd = Mathf.Sqrt(dx * dx + dy * dy) / r.z * (0.82f + 0.36f * nMid);
                    if (dd > 1.25f) continue;
                    float inside = Smooth01(1.0f, 0.85f, dd) * 0.4f;
                    float edge = Smooth01(0.8f, 0.94f, dd) * (1f - Smooth01(0.96f, 1.08f, dd)) * 0.65f;
                    f = ShMul(f, new Color(0.86f, 0.78f, 0.62f), inside);
                    f = ShMul(f, new Color(0.6f, 0.5f, 0.38f), edge);
                }
                // 그을음·곰팡이 얼룩
                f = ShMul(f, new Color(0.55f, 0.55f, 0.54f), Smooth01(0.58f, 0.78f, ShFbm(u, v, 6, 6, 4, seed + 12)) * 0.6f);
                if (what == 0) col[j * N + i] = ShDetail(f);
                else hgt[j * N + i] = hh;
            }
        });
        return what == 0 ? col : ShNormal(hgt, N, N, 1.6f, true);
    }

    // ---------- 얼룩 (2×2 칸, 칸 가장자리는 알파 0) ----------
    static Color32[] ShellStainPixels(int seed, int N)
    {
        int C = N / 2;
        var px = new Color32[N * N];
        var rnd = new System.Random(seed);
        var streaks = new List<Vector4>();
        for (int i = 0; i < 9; i++)
            streaks.Add(new Vector4(0.12f + 0.76f * (float)rnd.NextDouble(), 0.3f + 0.6f * (float)rnd.NextDouble(), 0.012f + 0.03f * (float)rnd.NextDouble(), 0.4f + 0.5f * (float)rnd.NextDouble()));
        var drops = new List<Vector3>();
        for (int i = 0; i < 12; i++)
            drops.Add(new Vector3(0.12f + 0.76f * (float)rnd.NextDouble(), 0.12f + 0.76f * (float)rnd.NextDouble(), 0.012f + 0.03f * (float)rnd.NextDouble()));
        for (int cell = 0; cell < 4; cell++)
        {
            int ox = (cell % 2) * C, oy = cell < 2 ? C : 0; // 0 기름(왼쪽 위), 1 그을음(오른쪽 위), 2 흘러내림(왼쪽 아래), 3 젖은 얼룩(오른쪽 아래)
            for (int j = 0; j < C; j++)
                for (int i = 0; i < C; i++)
                {
                    float u = (i + 0.5f) / C, v = (j + 0.5f) / C;
                    float cx = u - 0.5f, cy = v - 0.5f;
                    float d = Mathf.Sqrt(cx * cx + cy * cy) * 2f; // 0 가운데 ~ 1 칸 가장자리
                    float n1 = ShFbm(u, v, 5, 5, 4, seed + cell * 50 + 1), n2 = ShFbm(u, v, 20, 20, 3, seed + cell * 50 + 2);
                    float border = Smooth01(0.0f, 0.06f, Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)));
                    Color c; float a;
                    if (cell == 0)
                    {
                        float dn = d * (0.78f + 0.7f * n1);
                        a = Smooth01(0.82f, 0.55f, dn) * 0.92f;
                        foreach (var dr in drops)
                        {
                            float ddx = u - dr.x, ddy = v - dr.y;
                            a = Mathf.Max(a, Smooth01(dr.z, dr.z * 0.5f, Mathf.Sqrt(ddx * ddx + ddy * ddy)) * 0.85f);
                        }
                        c = new Color(0.035f, 0.03f, 0.024f) * (0.7f + 0.6f * n2);
                    }
                    else if (cell == 1)
                    {
                        float dn = d * (0.8f + 0.45f * n1);
                        a = Mathf.Pow(Smooth01(0.95f, 0.05f, dn), 1.4f) * (0.7f + 0.3f * n2) * 0.9f;
                        c = new Color(0.02f, 0.018f, 0.016f);
                    }
                    else if (cell == 2)
                    {
                        a = 0f;
                        foreach (var s in streaks)
                        {
                            float top = 1f - v; // 위에서 잰 거리
                            if (top > s.y) continue;
                            float t = top / s.y;
                            float wob = (ShNoise(s.x, v, 1, 14, seed + 77) - 0.5f) * 0.05f;
                            float wdt = s.z * (1f - 0.55f * t);
                            a = Mathf.Max(a, Smooth01(wdt, wdt * 0.2f, Mathf.Abs(u - s.x - wob)) * Mathf.Pow(1f - t, 0.7f) * s.w);
                        }
                        a = Mathf.Max(a, Smooth01(0.12f, 0.0f, 1f - v) * 0.5f * Smooth01(0.3f, 0.6f, n1)); // 위쪽에 번진 띠
                        a *= 0.75f;
                        c = new Color(0.14f, 0.105f, 0.07f) * (0.8f + 0.4f * n2);
                    }
                    else
                    {
                        float dn = d * (0.75f + 0.6f * n1);
                        float inside = Smooth01(0.88f, 0.7f, dn) * 0.42f;
                        float edge = Smooth01(0.66f, 0.8f, dn) * (1f - Smooth01(0.82f, 0.92f, dn)) * 0.5f;
                        a = Mathf.Max(inside, edge);
                        c = Color.Lerp(new Color(0.16f, 0.13f, 0.09f), new Color(0.09f, 0.07f, 0.05f), edge * 2f);
                    }
                    a *= border;
                    px[(oy + j) * N + ox + i] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(a) * 255f));
                }
        }
        return px;
    }

    // ---------- 스텐실 글자 (1024×512, 네 줄) ----------
    static Color32[] ShellStencilPixels()
    {
        const int w = 1024, h = 512;
        const string chars = "삼일대피소민방위시설수용인원명비상구발전기실관계자외출입금지";
        var font = KFontFor("Fonts/DoHyeon-Regular", chars);
        if (font == null || font.font == null) return null;
        var cream = new Color(0.86f, 0.83f, 0.72f);
        var red = new Color(0.62f, 0.1f, 0.07f);
        var px = new Color[w * h];
        // 줄마다 바탕색을 글자색으로 깔아 둔다 (알파 0): 가장자리가 검게 번지지 않는다
        for (int j = 0; j < h; j++)
        {
            var bg = j < 128 ? red : cream;
            for (int i = 0; i < w; i++) px[j * w + i] = new Color(bg.r, bg.g, bg.b, 0f);
        }
        System.Action<string, int, float, float, Color> T = (text, size, x, cy, color) =>
        {
            // KText는 색을 덮임만큼 섞는다. 알파는 따로 층에 받아 옮긴다
            var layer = new Color[w * h];
            KText(layer, w, h, font, text, size, x, cy, new Color(1f, 1f, 1f, 1f), 0.5f, KTextMaxRequest);
            for (int k = 0; k < layer.Length; k++)
                if (layer[k].r > 0f) px[k] = new Color(color.r, color.g, color.b, Mathf.Max(px[k].a, layer[k].r));
        };
        T("삼일대피소", 104, w * 0.5f, 448f, cream);
        T("민방위 대피시설 · 수용 인원 24명", 54, w * 0.5f, 320f, cream);
        T("비상구", 84, 190f, 192f, cream);
        T("발전기실", 84, 768f, 192f, cream);
        T("관계자 외 출입금지", 80, w * 0.5f, 64f, red);
        // 비상구 화살표 (오른쪽을 가리킨다): 자루와 세모
        for (int j = 150; j < 234; j++)
            for (int i = 340; i < 480; i++)
            {
                float dy = Mathf.Abs(j + 0.5f - 192f);
                bool shaft = i < 420 && dy < 11f;
                bool head = i >= 420 && dy < (480f - i) * 0.68f;
                if (shaft || head) px[j * w + i] = new Color(cream.r, cream.g, cream.b, 1f);
            }
        // 낡음: 군데군데 벗겨지고 전체가 바랬다
        var res = new Color32[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var c = px[j * w + i];
                if (c.a > 0f)
                {
                    float u = (i + 0.5f) / w, v = (j + 0.5f) / h;
                    float chip = Smooth01(0.52f, 0.62f, ShFbm(u, v, 40, 20, 4, 4701));
                    float fade = 0.55f + 0.4f * ShFbm(u, v, 6, 3, 3, 4702);
                    // 읽혀야 하는 줄(대피소 이름, 안내 줄, 비상구)은 덜 벗겨지고 덜 바랬다: '삼'이 '산'으로 읽히거나 줄이 통째로 지워져 보이지 않게
                    bool keep = j >= 256 || (j >= 128 && i < 512);
                    if (keep)
                    {
                        chip = Smooth01(0.6f, 0.7f, ShFbm(u, v, 40, 20, 4, 4701));
                        float lo = j >= 384 ? 0.78f : j >= 256 ? 0.82f : 0.86f;
                        c.a *= (1f - chip * 0.45f) * (lo + (0.98f - lo) * ShFbm(u, v, 6, 3, 3, 4702));
                    }
                    else c.a *= (1f - chip * 0.9f) * fade;
                }
                res[j * w + i] = KC(c);
            }
        return res;
    }
}
