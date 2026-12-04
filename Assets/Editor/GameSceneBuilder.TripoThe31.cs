using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 'THE 31' 아파트 정문·경비실과 삼일약국 입체 글자 (2026-12-04, 사용자 "간판을 글자 및 led 효과 및 배경판으로 분리해서 퀄리티 업",
// "삼일 아파트는 THE 31 이런식으로 프리미엄 아파트 느낌", "모델 경비실을 새로 디자인 한 경비실 처럼", 불 켜진 간판은 "반정도 깜빡 반은 꺼짐").
// Higgsfield 그림 → Tripo 웹 스튜디오 H3.5 프리뷰 5종 (Docs/맵_리팩토링/간판_비율/04_THE31_참고그림, 05_Tripo_시험모델).
//  - 메뉴 하나가 다섯 모델의 품질별 판과 재질, 약국 글자의 빛 텍스처, LED·후광·위로 비추는 빛 재질을 만든다 (도시 생성은 재질을 읽기만 한다)
//  - 놓기 (도시 씬만, kTripoCity): 굽기 직전 TripoThe31Gates. 정문은 기둥 둘 사이에 맞춰 캐노피를 얹고 그 앞면에 글자·문양, LED 줄빛·후광·기둥 빛.
//    경비실은 예전 상자 자리·크기에 맞춰 새 모델을 얹는다 (몸통 충돌·안내 글은 그대로). 기둥 충돌은 보이는 돌기둥 크기로 넓힌다 (사용자가 길찾기가 조금 바뀌는 것을 알고 골랐다)
//  - 정문은 번갈아 하나는 불이 들어와 깜빡이고 하나는 꺼져 있다 (도시 난수와 무관한 차례 세기)
//  - 약국 글자는 KSignBand가 부른다 (T31PharmLetters). 난수를 쓰지 않는다
public static partial class GameSceneBuilder
{
    const string T31GateId = "sign_the31_gate_01", T31BoothId = "sign_the31_booth_01", T31LettersId = "sign_the31_letters_01",
        T31CrestId = "sign_the31_crest_01", T31PharmId = "sign_pharmacy_letters_01", T31PharmLitId = "sign_pharmacy_letters_01_lit";
    static readonly string[] T31Ids = { T31GateId, T31BoothId, T31LettersId, T31CrestId, T31PharmId };
    // 상호별 입체 글자 (KShops 차례 번호. 1 삼일약국은 위의 T31PharmId). Higgsfield 그림 → Tripo, Docs/맵_리팩토링/간판_비율/08_상호별_참고그림
    static readonly int[] T31ShopIdx = { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
    static string T31ShopId(int shop) => shop == 1 ? T31PharmId : $"sign_shop_{shop:00}_letters_01";
    static readonly Dictionary<int, bool> kT31Ready = new Dictionary<int, bool>();
    static bool T31LettersReady(int shop)
    {
        if (kT31Ready.TryGetValue(shop, out bool ok)) return ok;
        string id = T31ShopId(shop);
        ok = T31Ready(id) && T31Ready(id == T31PharmId ? T31PharmLitId : id + "_lit");
        kT31Ready[shop] = ok;
        return ok;
    }

    // 낮음·중간·높음 삼각형 수 (매우 높음 = 원본 5~5.7만)
    static readonly Dictionary<string, int[]> T31Targets = new Dictionary<string, int[]>
    {
        { T31GateId,    new[] { 2500, 7000, 18000 } },
        { T31BoothId,   new[] { 2500, 6000, 16000 } },
        { T31LettersId, new[] { 1500, 4000, 10000 } },
        { T31CrestId,   new[] { 1200, 3000, 8000 } },
        { T31PharmId,   new[] { 1500, 4000, 10000 } },
    };
    // 웹 스튜디오 GLB를 glb_to_item.py로 바꾼 FBX: 블렌더에서 앞이 +X였다. 판을 만들 때 앞이 +Z가 되게 돌리는 값 (미리보기로 확인)
    const float T31Yaw = 90f;
    // 정문 모델 치수 (블렌더 원본 단위, 기둥 높이 30~60 %를 잘라 잰 값, signs/measure_cols.py). 기둥 둘의 폭·깊이가 다르다:
    // 블렌더 -Y 쪽 기둥 = 유니티 +X 쪽 (가운데 -0.380, 폭 0.138, 깊이 0.216, 깊이 가운데 +0.017), +Y 쪽 = 유니티 -X 쪽 (0.378, 0.157, 0.169, +0.064). 깊이 가운데의 + = 앞
    const float T31GateHalfSpan = 0.3792f;
    static readonly float[] T31ColW = { 0.157f, 0.138f }, T31ColD = { 0.169f, 0.216f }, T31ColDc = { 0.064f, 0.017f }; // [0] = 유니티 -X 쪽, [1] = +X 쪽
    const float T31GateDcAvg = 0.0405f; // 두 기둥 깊이 가운데의 평균: 이 높이가 예전 돌기둥 줄(z 0)에 온다
    const float T31CanopyBottom = 0.789f, T31FasciaMid = 0.891f, T31FasciaH = 0.2036f;
    const float T31PharmGlow = 0.8f;   // 약국 글자 초록 면 빛 세기
    const float T31ShopGlow = 0.7f;    // 다른 상호 글자 빛 세기 (밝은 면이 제 색으로 빛난다)
    const float T31LedGlow = 2.0f;     // 캐노피 줄빛 세기
    static int kThe31Gates;            // 정문 차례 (짝수 = 불 들어옴·깜빡, 홀수 = 꺼짐)

    static void T31Specs()
    {
        void put(string id, TripoSpec s) { if (!TripoSpecs.ContainsKey(id)) TripoSpecs.Add(id, s); }
        put(T31GateId,    new TripoSpec(new Color(0.6f, 0.6f, 0.6f), 0.2f, 0.3f, T31Yaw));
        put(T31BoothId,   new TripoSpec(new Color(0.6f, 0.6f, 0.6f), 0.15f, 0.35f, T31Yaw, null, 0f, "_glass")); // 유리 칸을 어둡게 칠한 텍스처 (T31BoothGlass)
        put(T31LettersId, new TripoSpec(new Color(0.75f, 0.75f, 0.75f), 0.8f, 0.55f, T31Yaw));
        put(T31CrestId,   new TripoSpec(new Color(0.75f, 0.75f, 0.75f), 0.8f, 0.55f, T31Yaw));
        put(T31PharmId,   new TripoSpec(new Color(0.55f, 0.55f, 0.55f), 0.3f, 0.4f, T31Yaw));
        put(T31PharmLitId, new TripoSpec(new Color(0.55f, 0.55f, 0.55f), 0.3f, 0.4f, T31Yaw, T31PharmId));
        foreach (int i in T31ShopIdx)
        {
            string id = T31ShopId(i);
            // 아크릴 글자: 뒤 판(흰 바탕·금속 0)과 같은 밝기로 읽히게 거의 제 색 그대로, 금속은 아주 조금 (0.6·0.3이면 밤에 판보다 글자가 어둡게 묻혔다 — 12-05 전후 사진)
            put(id, new TripoSpec(new Color(0.95f, 0.95f, 0.95f), 0.05f, 0.45f, T31Yaw));
            put(id + "_lit", new TripoSpec(new Color(0.95f, 0.95f, 0.95f), 0.05f, 0.45f, T31Yaw, id));
        }
    }

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (THE 31 정문·경비실·약국 글자)")] // 상호 16곳 입체 글자도 함께 (2026-12-05)
    static void T31Build()
    {
        const string tag = "[GameSceneBuilder] Tripo THE 31: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return; }
        T31Specs();
        TtForceRebake[T31GateId] = new[] { 0, 1 }; TtForceRebake[T31BoothId] = new[] { 0, 1 }; // 상자 꼴: 새로 구워야 면이 반듯하다 (보스 방과 같다)
        var made = new List<string>();
        var shopIds = new List<string>();
        foreach (int i in T31ShopIdx) if (AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{T31ShopId(i)}/{LpTierDir[3]}/{T31ShopId(i)}_q3.fbx") != null) shopIds.Add(T31ShopId(i));
        foreach (var id in shopIds) if (!T31Targets.ContainsKey(id)) T31Targets[id] = new[] { 1500, 4000, 10000 };
        foreach (var id in shopIds) TtKeepParts.Add(id); // 낮은 판을 새로 구울 때 작은 글자 조각(ㅇ·획·로고)을 버리지 않는다
        TtKeepParts.Add(T31PharmId);
        var allIds = new List<string>(T31Ids); allIds.AddRange(shopIds);
        foreach (var id in allIds)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{id}/{LpTierDir[3]}/{id}_q3.fbx") == null) { made.Add(id + ": Q3 FBX 없음"); continue; }
            if (!File.Exists($"{TripoModelDir}/{id}/{LpTierDir[3]}/{id}_q3_diff.jpg")) { made.Add(id + ": Q3 색 텍스처(jpg) 없음"); continue; }
            // 판이 이미 있으면 다시 굽지 않는다 (다시 구우면 메시가 바뀌어 이미 만든 씬의 모습이 달라진다). 다시 만들려면 Q0 프리팹을 지우고 돌린다
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{id}/{LpTierDir[0]}/{id}_q0.prefab") != null) { made.Add(id + ": 판 있음 (그대로)"); continue; }
            made.Add(TtMake(id, T31Targets[id]));
        }
        Debug.Log(tag + "판 " + string.Join(" / ", made));
        T31PharmEmissionMaps();
        foreach (var id in shopIds) T31LetterEmissionMaps(id);
        T31BoothGlass();
        T31FxTextures();

        var lost = new List<string>();
        int fresh = 0;
        foreach (var id in allIds)
            for (int q = 0; q < 4; q++)
            {
                string tex = $"{TripoModelDir}/{id}/{LpTierDir[q]}/{id}_q{q}_diff";
                if (AssetDatabase.GetMainAssetTypeAtPath(tex + ".png") == null && AssetDatabase.GetMainAssetTypeAtPath(tex + ".jpg") == null) lost.Add($"{id}_q{q}_diff");
                if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{id}_q{q}.mat") == null) fresh++;
            }
        foreach (var n in new[] { "M_The31Led", "M_The31LedOff", "M_The31Halo", "M_The31Uplight" })
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/{n}.mat") == null) fresh++;
        for (int q = 0; q < 4; q++) if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{T31PharmLitId}_q{q}.mat") == null) fresh++;
        foreach (var id in shopIds) for (int q = 0; q < 4; q++) if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{id}_lit_q{q}.mat") == null) fresh++;
        if (lost.Count > 0) { Debug.LogWarning(tag + "텍스처가 없어 재질을 만들지 않았다: " + string.Join(", ", lost)); return; }
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials("the31_mats"));
        }
        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false;
        try
        {
            foreach (var id in allIds)
                for (int q = 0; q < 4; q++) mats.Add(TripoTierMat(id, q));
            foreach (var id in shopIds)
                for (int q = 0; q < 4; q++)
                {
                    var m = TripoTierMat(id + "_lit", q);
                    var emis = BrLoadTex($"{TripoModelDir}/{id}/{LpTierDir[q]}/{id}_q{q}_emis");
                    m.EnableKeyword("_EMISSION");
                    m.SetTexture("_EmissionMap", emis);
                    m.SetColor("_EmissionColor", new Color(T31ShopGlow, T31ShopGlow, T31ShopGlow, 1f));
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    mats.Add(m);
                }
            for (int q = 0; q < 4; q++)
            {
                var m = TripoTierMat(T31PharmLitId, q);
                var emis = BrLoadTex($"{TripoModelDir}/{T31PharmId}/{LpTierDir[q]}/{T31PharmId}_q{q}_emis");
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", emis);
                m.SetColor("_EmissionColor", new Color(T31PharmGlow, T31PharmGlow, T31PharmGlow, 1f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // None이면 URP가 불러올 때 _EMISSION을 끈다
                mats.Add(m);
            }
            mats.AddRange(T31FxMaterials());
            foreach (var m in mats) { EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); }
        }
        finally
        {
            kKeepMaterials = keepWas;
            foreach (var m in mats) { kCreated.Remove(m); kWritten.Remove(m); }
        }
        Debug.Log(tag + $"재질 {mats.Count}개 (새로 만든 것 {fresh}개 이상)");
    }

    // 약국 글자 판마다 색 텍스처에서 초록 면만 남긴 빛 텍스처 {id}_q{n}_emis.png (보스 방 형광등과 같은 방식, 고른 기준만 초록)
    static void T31PharmEmissionMaps()
    {
        for (int q = 0; q < 4; q++)
        {
            string dir = $"{TripoModelDir}/{T31PharmId}/{LpTierDir[q]}";
            string src = File.Exists($"{dir}/{T31PharmId}_q{q}_diff.png") ? $"{dir}/{T31PharmId}_q{q}_diff.png" : $"{dir}/{T31PharmId}_q{q}_diff.jpg";
            if (!File.Exists(src)) continue;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(src));
            var px = t.GetPixels32();
            int lit = 0;
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                float k = Mathf.Clamp01((c.g - Mathf.Max(c.r, c.b) * 1.25f) / 0.12f) * Mathf.Clamp01((c.g - 0.25f) / 0.15f);
                if (k > 0.5f) lit++;
                // 맑은 네온 초록 (텍스처 색을 그대로 쓰면 때가 빛에 섞인다)
                px[i] = new Color32((byte)(k * 64f), (byte)(k * 255f), (byte)(k * 115f), 255);
            }
            var o = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
            o.SetPixels32(px);
            string dst = $"{dir}/{T31PharmId}_q{q}_emis.png";
            File.WriteAllBytes(dst, o.EncodeToPNG());
            Object.DestroyImmediate(t); Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(dst);
            Debug.Log($"[GameSceneBuilder] Tripo THE 31: 약국 글자 q{q} 빛 텍스처 {lit * 100f / px.Length:0.0}% 빛남");
        }
    }

    // 상호 글자 판마다 빛 텍스처: 밝은 면(글자 앞면·로고)이 제 색으로 빛나고 어두운 옆면·깡통은 빛나지 않는다 (밝기 0.42 → 0.62에서 서서히)
    static void T31LetterEmissionMaps(string id)
    {
        for (int q = 0; q < 4; q++)
        {
            string dir = $"{TripoModelDir}/{id}/{LpTierDir[q]}";
            string src = File.Exists($"{dir}/{id}_q{q}_diff.png") ? $"{dir}/{id}_q{q}_diff.png" : $"{dir}/{id}_q{q}_diff.jpg";
            if (!File.Exists(src)) continue;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(src));
            var px = t.GetPixels32();
            int lit = 0;
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                float k = Mathf.Clamp01((mx - 0.42f) / 0.2f);
                if (k > 0.5f) lit++;
                px[i] = (Color32)new Color(c.r * k, c.g * k, c.b * k, 1f);
            }
            var o = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
            o.SetPixels32(px);
            string dst = $"{dir}/{id}_q{q}_emis.png";
            File.WriteAllBytes(dst, o.EncodeToPNG());
            Object.DestroyImmediate(t); Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(dst);
            if (q == 3) Debug.Log($"[GameSceneBuilder] Tripo 상호 글자 {id}: 빛 텍스처 {lit * 100f / px.Length:0.0}% 빛남");
        }
    }

    // 상호 입체 글자: 간판 무리 sg 안, 상호 칸(가운데 cx, 폭 w, 판 높이 H) 앞면(z, 보는 쪽 -z)에 세운다. 모델의 폭:높이 비율로 칸 폭의 92 %, 판 높이의 78 % 안에
    static Renderer[] T31ShopLetters(Transform sg, int shop, float cx, float w, float H, float z, bool litOn)
    {
        if (shop == 1) return T31PharmLetters(sg, cx, w, H, z, litOn);
        string id = T31ShopId(shop);
        float aspect = 4.25f;
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{id}/{LpTierDir[0]}/{id}_q0.prefab");
        var mf = pf != null ? pf.GetComponentInChildren<MeshFilter>() : null;
        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.bounds.size.y > 1e-4f) aspect = mf.sharedMesh.bounds.size.x / mf.sharedMesh.bounds.size.y;
        float height = Mathf.Min(H * 0.78f, w * 0.92f / Mathf.Max(0.5f, aspect));
        var holder = T31Fit(sg, id, litOn ? id + "_lit" : id, new Vector3(cx, 0.03f * H, z - 0.004f), height, -1f, out var tiers);
        if (holder == null) return null;
        // 가장 좋은 판(q3) 폭이 칸의 92 %를 넘으면 한 배율로 줄인다 (비율은 낮은 판에서 쟀다)
        var model = holder.Find("Model");
        var nb = TripoLocalBounds(sg, new Renderer[] { tiers[3] });
        if (model != null && nb.size.x > w * 0.92f)
        {
            float k = w * 0.92f / nb.size.x;
            model.localScale *= k; model.localPosition *= k;
            var lg0 = model.GetComponent<LODGroup>(); if (lg0 != null) lg0.RecalculateBounds();
        }
        // 멀리서는 글자를 그리지 않는다 (마지막 판이 화면 높이 1.5 % 아래면 사라짐 — 평평한 간판 면만 보인다)
        var ql = model != null ? model.GetComponent<QualityLod>() : null;
        if (ql != null && ql.heights != null && ql.heights.Length == 4) ql.heights[3] = 0.015f;
        var lg = model != null ? model.GetComponent<LODGroup>() : null;
        if (lg != null) { var lods = lg.GetLODs(); if (lods.Length == 4) { lods[3].screenRelativeTransitionHeight = 0.015f; lg.SetLODs(lods); } }
        return tiers;
    }

    // 경비실 유리: Tripo가 유리창을 밝은 회색(밝기 0.62~0.8, 채도 거의 0) 조각으로 칠해 밤에도 하얗게 보였다 (12-04 사진).
    // 판마다 그 조각만 어두운 푸른 유리색으로 바꾼 {id}_q{n}_diff_glass.png를 만든다 (돌·청동·나무는 그대로). 재질은 TripoSpecs의 tex "_glass"로 이 텍스처를 쓴다
    static void T31BoothGlass()
    {
        for (int q = 0; q < 4; q++)
        {
            string dir = $"{TripoModelDir}/{T31BoothId}/{LpTierDir[q]}";
            string src = File.Exists($"{dir}/{T31BoothId}_q{q}_diff.png") ? $"{dir}/{T31BoothId}_q{q}_diff.png" : $"{dir}/{T31BoothId}_q{q}_diff.jpg";
            if (!File.Exists(src)) continue;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(src));
            var px = t.GetPixels32();
            int glass = 0;
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                float luma = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                float sat = mx > 1e-3f ? (mx - mn) / mx : 0f;
                float k = Mathf.Clamp01((luma - 0.58f) / 0.06f) * Mathf.Clamp01((0.12f - sat) / 0.04f);
                if (k > 0.5f) glass++;
                // 어두운 유리 + 원래 밝기의 아주 옅은 흔적 (먼지·반사 느낌)
                var g = new Color(0.05f + 0.08f * luma, 0.065f + 0.09f * luma, 0.08f + 0.1f * luma);
                px[i] = (Color32)Color.Lerp(c, g, k);
            }
            var o = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
            o.SetPixels32(px);
            string dst = $"{dir}/{T31BoothId}_q{q}_diff_glass.png";
            File.WriteAllBytes(dst, o.EncodeToPNG());
            Object.DestroyImmediate(t); Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(dst);
            Debug.Log($"[GameSceneBuilder] Tripo THE 31: 경비실 q{q} 유리 칸 {glass * 100f / px.Length:0.0}% 어둡게");
        }
    }

    // 후광(둥근 사각형이 가장자리로 흐려짐)·위로 비추는 빛(아래가 밝고 위로 사라짐) 그림. 알파가 세기
    static void T31FxTextures()
    {
        const int hw = 256, hh = 128;
        var halo = new Color32[hw * hh];
        for (int j = 0; j < hh; j++)
            for (int i = 0; i < hw; i++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(i + 0.5f - hw * 0.5f) - hw * 0.32f) / (hw * 0.18f);
                float dy = Mathf.Max(0f, Mathf.Abs(j + 0.5f - hh * 0.5f) - hh * 0.22f) / (hh * 0.28f);
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a = a * a * (3f - 2f * a);
                halo[j * hw + i] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        KSaveTex("the31_halo", halo, hw, hh, KTexKind.ColorAlpha, false);
        const int uw = 64, uh = 256;
        var up = new Color32[uw * uh];
        for (int j = 0; j < uh; j++)
            for (int i = 0; i < uw; i++)
            {
                float v = j / (float)(uh - 1);                     // 0 아래 ~ 1 위
                float x = Mathf.Abs(i + 0.5f - uw * 0.5f) / (uw * 0.5f);
                float a = Mathf.Pow(1f - v, 2.2f) * Mathf.Clamp01(1f - x * x) * (0.65f + 0.35f * Mathf.Clamp01(1f - v * 8f));
                up[j * uw + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        KSaveTex("the31_uplight", up, uw, uh, KTexKind.ColorAlpha, false);
    }

    static List<Material> T31FxMaterials()
    {
        var list = new List<Material>();
        var led = LoadOrCreate("M_The31Led", Shader.Find("Universal Render Pipeline/Lit"));
        led.SetColor("_BaseColor", new Color(0.08f, 0.08f, 0.08f));
        led.SetFloat("_Smoothness", 0.5f);
        led.EnableKeyword("_EMISSION");
        led.SetColor("_EmissionColor", new Color(1f, 0.82f, 0.6f) * T31LedGlow);
        led.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        list.Add(led);
        var ledOff = LoadOrCreate("M_The31LedOff", Shader.Find("Universal Render Pipeline/Lit")); // 꺼진 정문: 불 꺼진 줄빛 홈 (빛 없음)
        ledOff.SetColor("_BaseColor", new Color(0.18f, 0.17f, 0.16f));
        ledOff.SetFloat("_Smoothness", 0.45f);
        ledOff.DisableKeyword("_EMISSION");
        list.Add(ledOff);
        var halo = ParticleMat("M_The31Halo", new Color(1f, 0.72f, 0.42f, 0.55f), true);
        var ht = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CityGenDir}/the31_halo.png");
        halo.SetTexture("_BaseMap", ht); halo.SetTexture("_MainTex", ht);
        list.Add(halo);
        var upl = ParticleMat("M_The31Uplight", new Color(1f, 0.78f, 0.5f, 0.5f), true);
        var ut = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CityGenDir}/the31_uplight.png");
        upl.SetTexture("_BaseMap", ut); upl.SetTexture("_MainTex", ut);
        list.Add(upl);
        return list;
    }

    static bool T31Ready(string id)
    {
        T31Specs();
        if (!TripoSpecs.ContainsKey(id)) return false;
        string src = TripoSpecs[id].src ?? id;
        for (int q = 0; q < 4; q++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{src}/{LpTierDir[q]}/{src}_q{q}.prefab");
            var mf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return false;
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{id}_q{q}.mat") != typeof(Material)) return false;
        }
        return true;
    }

    static Material T31Mat(string name)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
        if (m != null && kKeepMaterials) KSyncKept(m); // 도시 씬만 생성: 불러올 때 URP가 바꾼 값을 파일에 맞춘다 (다른 재질과 같다)
        return m;
    }

    // 모델 하나를 parent 아래 anchor에 세운다: 높이를 height로 (한 배율), 가운데를 anchor의 x·y에, 뒷면을 anchor.z에 붙이고 앞이 face(+1 = +Z, -1 = -Z)를 보게.
    // 돌려준 holder의 자식 Model에 품질별 판 4개
    static Transform T31Fit(Transform parent, string id, string matId, Vector3 anchor, float height, float face, out Renderer[] tiers)
    {
        tiers = null;
        var holder = new GameObject("Tripo_" + matId).transform;
        holder.SetParent(parent, false);
        holder.localPosition = anchor;
        holder.localRotation = Quaternion.Euler(0f, face > 0f ? 0f : 180f, 0f);
        var go = TripoTierModel(holder, id, matId, TripoSpecs[id].roll);
        if (go == null) { Object.DestroyImmediate(holder.gameObject); return null; }
        var rs = go.transform.Find("LOD0_q3").GetComponentsInChildren<MeshRenderer>();
        var nb = TripoLocalBounds(holder, rs);
        float s = nb.size.y > 1e-4f ? height / nb.size.y : 1f;
        go.transform.localScale = Vector3.one * s;
        nb = TripoLocalBounds(holder, rs);
        go.transform.localPosition -= new Vector3(nb.center.x, nb.center.y, nb.min.z); // 뒷면이 holder의 z 0 (붙는 면)
        var lg = go.GetComponent<LODGroup>(); if (lg != null) lg.RecalculateBounds();
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        var ql = go.GetComponent<QualityLod>();
        tiers = ql != null ? ql.tiers : go.GetComponentsInChildren<Renderer>();
        return holder;
    }

    static void T31StripRenderer(Transform t)
    {
        if (t == null) return;
        var r = t.GetComponent<MeshRenderer>(); var mf = t.GetComponent<MeshFilter>();
        if (r != null) Object.DestroyImmediate(r);
        if (mf != null) Object.DestroyImmediate(mf);
    }

    // 도시 씬: 아파트 정문(Gate)과 경비실(GuardBooth)마다. 굽기 직전에 부른다 (기둥 충돌을 넓히므로 굽기 전이어야 한다)
    static string TripoThe31Gates(Transform root)
    {
        if (!kTripoCity || root == null) return "Tripo 꺼짐";
        bool gateOk = T31Ready(T31GateId), boothOk = T31Ready(T31BoothId), lettersOk = T31Ready(T31LettersId), crestOk = T31Ready(T31CrestId);
        if (!gateOk && !boothOk) return "품질별 판·재질 없음 (메뉴 'Tripo 품질별 판·재질 만들기 (THE 31 정문·경비실·약국 글자)'을 먼저)";
        kThe31Gates = 0;
        int gates = 0, booths = 0, litGates = 0;
        var all = root.GetComponentsInChildren<Transform>(true);
        foreach (var t in all)
        {
            if (t == null) continue;
            if (t.name == "Gate" && gateOk && t.Find("Beam") != null && t.Find("GateSign") != null)
            {
                int g = T31PlaceGate(t, lettersOk, crestOk);
                if (g >= 0) gates++;
                if (g > 0) litGates++;
            }
            else if (t.name == "GuardBooth" && boothOk && t.Find("Body") != null && t.Find("Tripo_" + T31BoothId) == null)
            {
                if (T31PlaceBooth(t)) booths++;
            }
        }
        return $"정문 {gates} (불 들어와 깜빡 {litGates}, 꺼짐 {gates - litGates}), 경비실 {booths}";
    }

    // 돌려주는 값: -1 못 놓음, 0 꺼진 정문, 1 불 들어온 정문
    // 102동 씬 (kTripoApt): TripoAptPass가 부른다. 정문 하나 (경비실은 TripoAptPass가 T31PlaceBooth로 바꾼다)
    static string TripoThe31Apt102Gate(Transform root)
    {
        if (!kTripoApt || root == null || !T31Ready(T31GateId)) return "정문 그대로";
        kThe31Gates = 0;
        int n = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == "Gate" && t.Find("Beam") != null && t.Find("GateSign") != null && T31PlaceGate(t, T31Ready(T31LettersId), T31Ready(T31CrestId)) >= 0) n++;
        return $"THE 31 정문 {n}";
    }

    static int T31PlaceGate(Transform gate, bool lettersOk, bool crestOk)
    {
        var pillars = new List<Transform>();
        foreach (Transform c in gate) if (c.name == "Pillar") pillars.Add(c);
        if (pillars.Count != 2) return -1;
        float px = Mathf.Abs(pillars[0].localPosition.x);
        float s = px / T31GateHalfSpan;
        bool lit = (kThe31Gates % 2) == 0;

        // 캐노피·기둥: 기둥 가운데가 예전 돌기둥 가운데에, 바닥이 땅에
        var holder = new GameObject("Tripo_" + T31GateId).transform;
        holder.SetParent(gate, false);
        var go = TripoTierModel(holder, T31GateId, T31GateId, TripoSpecs[T31GateId].roll);
        if (go == null) { Object.DestroyImmediate(holder.gameObject); return -1; }
        kThe31Gates++;
        var rs = go.transform.Find("LOD0_q3").GetComponentsInChildren<MeshRenderer>();
        go.transform.localScale = Vector3.one * s;
        var nb = TripoLocalBounds(holder, rs);
        if (nb.size.z > nb.size.x) Debug.LogWarning("[GameSceneBuilder] THE 31 정문: 모델 폭이 z 쪽이다 — T31Yaw를 확인 (미리보기)");
        go.transform.localPosition -= new Vector3(nb.center.x, nb.min.y, nb.center.z + T31GateDcAvg * s);
        var lg = go.GetComponent<LODGroup>(); if (lg != null) lg.RecalculateBounds();
        nb = TripoLocalBounds(holder, rs);
        float H = nb.size.y, frontZ = nb.max.z, backZ = nb.min.z;
        float canopyY = nb.min.y + T31CanopyBottom * H, fasciaY = nb.min.y + T31FasciaMid * H, fasciaH = T31FasciaH * H;

        // 예전 돌기둥·보·표지는 겉모습만 지운다. 기둥 충돌은 보이는 돌기둥 크기로 (안으로 걸어 들어가지 않게)
        foreach (var p in pillars)
        {
            T31StripRenderer(p);
            int k = p.localPosition.x > 0f ? 1 : 0;
            var bc = p.GetComponent<BoxCollider>();
            if (bc != null)
            {
                // Box()는 크기를 메시에 넣고 축척 1 (충돌 상자 size = 0.8·2.6·0.8): 높이는 그대로, 폭·깊이·깊이 자리만 보이는 기둥에
                bc.size = new Vector3(T31ColW[k] * s, bc.size.y, T31ColD[k] * s);
                bc.center = new Vector3(0f, bc.center.y, (T31ColDc[k] - T31GateDcAvg) * s);
            }
        }
        T31StripRenderer(gate.Find("Beam"));
        T31StripRenderer(gate.Find("GateSign"));
        // 예전 돌기둥 바깥 면(z 0.4)에 붙어 있던 것(102동 게시판·벽보)은 새 돌기둥 앞면으로 옮긴다 (안에 묻히지 않게). 자리만 옮기고 충돌·안내 글은 그대로
        foreach (Transform c in gate)
        {
            if (c.name == "Pillar" || c.name.StartsWith("Tripo_")) continue;
            foreach (var p in pillars)
            {
                if (Mathf.Abs(c.localPosition.x - p.localPosition.x) > 0.6f || c.localPosition.z < 0.38f || c.localPosition.z > 0.6f) continue;
                int k = p.localPosition.x > 0f ? 1 : 0;
                float front = (T31ColDc[k] - T31GateDcAvg + T31ColD[k] * 0.5f) * s;
                c.localPosition += new Vector3(0f, 0f, front - 0.4f);
                break;
            }
        }

        // 앞면 글자 'THE 31'과 문양 (앞판 가운데 높이, 앞판보다 1cm 앞)
        Renderer[] letterTiers = null, crestTiers = null;
        float letterH = fasciaH * 0.62f;
        // 바깥(+z)에서 보면 +x가 왼쪽: 그림처럼 문양이 왼쪽, 글자가 오른쪽
        Transform lettersH = null;
        if (lettersOk) lettersH = T31Fit(holder, T31LettersId, T31LettersId, new Vector3(-0.55f * (s / 10.6f), fasciaY, frontZ + 0.01f), letterH, +1f, out letterTiers);
        if (crestOk) T31Fit(holder, T31CrestId, T31CrestId, new Vector3(1.45f * (s / 10.6f), fasciaY, frontZ + 0.01f), fasciaH * 0.78f, +1f, out crestTiers);

        // LED 줄빛: 캐노피 밑면 앞·뒤 가장자리 (불 꺼진 정문은 빛 없는 홈)
        var strip = new List<CombineInstance>();
        float len = nb.size.x - 0.4f;
        foreach (float z in new[] { frontZ - 0.12f, backZ + 0.12f })
            KPart(strip, new Vector3(len, 0.02f, 0.025f), 1f, new Vector3(nb.center.x, canopyY + 0.008f, z), Quaternion.identity);
        // 기둥 밑 위로 비추는 등 (작은 함)
        // 기둥마다 앞면 z (깊이 가운데 + 반 깊이)
        System.Func<Transform, float> colFront = p => { int k = p.localPosition.x > 0f ? 1 : 0; return (T31ColDc[k] - T31GateDcAvg + T31ColD[k] * 0.5f) * s + 0.004f; };
        foreach (var p in pillars)
            KPart(strip, new Vector3(0.28f, 0.05f, 0.08f), 1f, new Vector3(p.localPosition.x, 0.03f, colFront(p) + 0.05f), Quaternion.identity);
        CombineInto(holder, "LedStrip", strip, T31Mat(lit ? "M_The31Led" : "M_The31LedOff") ?? M["steelGrey"]);
        var ledR = holder.Find("LedStrip") != null ? holder.Find("LedStrip").GetComponent<MeshRenderer>() : null;
        if (ledR != null) { ledR.shadowCastingMode = ShadowCastingMode.Off; GameObjectUtility.SetStaticEditorFlags(ledR.gameObject, 0); }
        foreach (var c in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.OccludeeStatic);
        Debug.Log($"[GameSceneBuilder] THE 31 정문: 배율 {s:0.00}, 크기 {nb.size.x:0.00}×{nb.size.y:0.00}×{nb.size.z:0.00} m (모델 폭/배율 {nb.size.x / s:0.000}, 블렌더 0.981)");
        if (!lit) return 0;

        // 불 들어온 정문: 글자 뒤 후광, 기둥 앞면을 타고 오르는 빛, 캐노피 아래 등 하나 (같은 전기로 깜빡임)
        var extra = new List<Renderer>();
        var haloM = T31Mat("M_The31Halo"); var upM = T31Mat("M_The31Uplight");
        if (haloM != null && lettersH != null && letterTiers != null)
        {
            // 글자 크기에 맞춘 후광 (높이는 앞판 안)
            var lb = TripoLocalBounds(holder, new Renderer[] { letterTiers[3] });
            var hq = Prim(PrimitiveType.Quad, "Halo", holder, new Vector3(lb.center.x, fasciaY, frontZ + 0.006f), new Vector3(lb.size.x + 0.6f, Mathf.Min(letterH + 0.3f, fasciaH * 0.98f), 1f), haloM, new Vector3(0, 180f, 0));
            hq.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; extra.Add(hq.GetComponent<MeshRenderer>());
        }
        if (upM != null)
            foreach (var p in pillars)
            {
                int k = p.localPosition.x > 0f ? 1 : 0;
                var uq = Prim(PrimitiveType.Quad, "Uplight", holder, new Vector3(p.localPosition.x, 1.25f, colFront(p)), new Vector3(T31ColW[k] * s * 0.85f, 2.5f, 1f), upM, new Vector3(0, 180f, 0));
                uq.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; extra.Add(uq.GetComponent<MeshRenderer>());
            }
        // 캐노피 아래 등은 도시에만 (102동은 빛 한도 20을 이미 거의 다 쓴다: 그쪽은 줄빛·후광·기둥 빛만으로)
        var lamp = kTripoCity ? PointLight("GateLight", holder, new Vector3(0f, canopyY - 0.3f, frontZ * 0.4f), new Color(1f, 0.8f, 0.6f), 4f, 7f) : null;
        var sf = holder.gameObject.AddComponent<SignFlicker>();
        sf.face = ledR;
        sf.lamp = lamp;
        sf.extraFaces = extra.ToArray();
        sf.sparkLocal = new Vector3(nb.center.x + len * 0.3f, canopyY, frontZ - 0.12f);
        sf.sparkNormal = Vector3.down;
        sf.sparkChance = 0.3f;
        return 1;
    }

    static bool T31PlaceBooth(Transform booth)
    {
        var parts = new List<Transform>();
        foreach (Transform c in booth) if (c.name == "Body" || c.name == "Roof" || c.name == "Window" || c.name == "Door") parts.Add(c);
        var body = booth.Find("Body"); var roof = booth.Find("Roof");
        if (body == null) return false;
        var box = BrBox(booth, body); // 바닥 넓이는 몸통 충돌 상자 그대로 (모델 벽이 충돌 밖으로 나가지 않게), 높이만 지붕까지
        if (roof != null) { var rb = BrBox(booth, roof); float top = rb.max.y; box.SetMinMax(box.min, new Vector3(box.max.x, top, box.max.z)); }
        var h = BrPlace(booth, T31BoothId, box, 0f, true);
        if (h == null) return false;
        // 102동 경비실 몸통은 '살펴보기' 물체: 모델 받침을 몸통의 자식으로 두어야 조준할 때 윤곽선이 모델에 생긴다 (예전 TaGuardBooth와 같다)
        if (body.GetComponent<MonoBehaviour>() != null) h.SetParent(body, true);
        BrStrip(parts); // 몸통 충돌·이름·자리는 그대로, 겉모습만
        return true;
    }

    // 약국 간판 입체 글자: 간판 무리 sg 안, 상호 칸(가운데 cx, 폭 w, 판 높이 H) 앞면(z, 보는 쪽 -z)에 세운다. litOn이면 초록 면이 빛나는 재질
    static Renderer[] T31PharmLetters(Transform sg, float cx, float w, float H, float z, bool litOn)
    {
        float height = Mathf.Min(H * 0.78f, w * 0.92f / 4.25f); // 모델 폭:높이 = 4.25:1
        var holder = T31Fit(sg, T31PharmId, litOn ? T31PharmLitId : T31PharmId, new Vector3(cx, 0.03f * H, z - 0.004f), height, -1f, out var tiers);
        return holder != null ? tiers : null;
    }
}
