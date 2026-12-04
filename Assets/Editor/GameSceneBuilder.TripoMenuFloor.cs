using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 메인 메뉴 방공호 입구 터널 바닥 (2026-12-04 Tripo 웹 스튜디오 H3.5 프리뷰, 맵 모델링 세션 요청): 카메라에 보이는 구간을 한 판으로 덮는 오래된 콘크리트 바닥.
// 터널 바닥 물체(TunnelFloor)의 렌더러만 끄고 터널 아래에 모델을 단다. 충돌체·이름·자리는 그대로. 배수구 덮개는 메뉴 코드(MenuQualityTunnel)가 만든다.
// 맞춤 상자(터널 로컬): x ±2.21, z TmZ0..TmZ1, 윗면 y 0.04 (예전 바닥 윗면, 소품이 이 높이에 놓여 있다). 모델이 없으면 false를 돌려주고 아무것도 바꾸지 않는다
public static partial class GameSceneBuilder
{
    const string TmFloorId = "menu_tunnel_floor_01";
    const float TmHalfW = 2.21f, TmZ0 = -4.8f, TmZ1 = 0.55f, TmTopY = 0.04f;
    const float TmDepth = 0.03f; // 판 두께: 상자 y 0.01 ~ 0.04 (맵 모델링 세션과 맞춤, 12-04). 더 깊게(예: 0.43, 모델 비율) 하면 패인 곳이 살지만 판 옆면이 비탈 밑으로 내려간다
    const float TmYaw = 0f;     // 젖은 입구 쪽 끝이 터널 입구(+z)로 오게
    static readonly int[] TmTargets = { 1500, 4000, 12000 }; // 낮음·중간·높음 (매우 높음 = 원본 약 6만). 넓은 판이라 낮은 단계도 넉넉히

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (메뉴 터널 바닥)")]
    static void TmBuild()
    {
        const string tag = "[GameSceneBuilder] Tripo 메뉴 터널 바닥: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return; }
        string q3 = $"{TripoModelDir}/{TmFloorId}/{LpTierDir[3]}/{TmFloorId}_q3";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(q3 + ".fbx") == null) { Debug.LogWarning(tag + "Q3 FBX 없음"); return; }
        // 매우 높음 색 텍스처는 4096 그대로 ('매우 높음'에서만 원래 크기, 그 아래는 HighRes 묶음으로 반)
        var ti = AssetImporter.GetAtPath(q3 + "_diff.jpg") as TextureImporter;
        if (ti != null && (ti.maxTextureSize != 4096 || ti.mipmapLimitGroupName != HighResGroup || !ti.sRGBTexture || !ti.mipmapEnabled))
        {
            ti.maxTextureSize = 4096; ti.mipmapLimitGroupName = HighResGroup; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.alphaSource = TextureImporterAlphaSource.None;
            ti.SaveAndReimport();
        }
        // 넓고 납작한 판: 이음매를 지키며 줄이면 면이 휘었다 (방공호 문짝) → 낮음·중간·높음 모두 새로 굽는다. 큰 판이라 텍스처도 한 단계씩 크게
        TtForceRebake[TmFloorId] = new[] { 0, 1, 2 };
        TtTexSizes[TmFloorId] = new[] { 512, 1024, 2048 };
        TtDeform[TmFloorId] = TmFlattenTop; // 줄눈 턱·보수 자국이 윗면보다 4 cm쯤 솟아 있었다 → 윗면에 눌러 평평하게 (상자 윗면 = 실제 바닥면)
        Debug.Log(tag + "판 " + TtMake(TmFloorId, TmTargets));

        var lost = new List<string>();
        int fresh = 0;
        for (int q = 0; q < 4; q++)
        {
            string tex = $"{TripoModelDir}/{TmFloorId}/{LpTierDir[q]}/{TmFloorId}_q{q}_diff";
            if (AssetDatabase.GetMainAssetTypeAtPath(tex + ".png") == null && AssetDatabase.GetMainAssetTypeAtPath(tex + ".jpg") == null) lost.Add($"q{q}");
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{TmFloorId}_q{q}.mat") == null) fresh++;
        }
        if (lost.Count > 0) { Debug.LogWarning(tag + "텍스처가 없어 재질을 만들지 않았다: " + string.Join(", ", lost)); return; }
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials("menu_floor_mats"));
        }
        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false;
        try
        {
            for (int q = 0; q < 4; q++)
            {
                var m = TripoTierMat(TmFloorId, q);
                EditorUtility.SetDirty(m);
                mats.Add(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
        }
        finally
        {
            kKeepMaterials = keepWas;
            foreach (var m in mats) { kCreated.Remove(m); kWritten.Remove(m); }
        }
        Debug.Log(tag + $"재질 {mats.Count}개 (새로 만든 것 {fresh}개)");
    }

    // 메뉴 터널(ShelterEntrance)의 바닥 겉모습을 Tripo 모델로. 모델이 있으면 TunnelFloor의 렌더러를 끄고 모델을 단 뒤 true, 없으면 아무것도 바꾸지 않고 false.
    // 충돌체는 그대로 둔다. 부르는 쪽: MenuQualityTunnel.cs의 MqStage5Tunnel (맵 모델링 세션)
    static bool TmMenuTunnelFloor(Transform tunnel)
    {
        if (tunnel == null || !BrReady(TmFloorId)) return false;
        Transform floor = null;
        foreach (var t in tunnel.GetComponentsInChildren<Transform>(true)) if (t.name == "TunnelFloor") { floor = t; break; }
        var old = tunnel.Find("Tripo_" + TmFloorId);
        if (old != null) Object.DestroyImmediate(old.gameObject); // 두 번 부르면 하나만
        var box = new Bounds(new Vector3(0f, TmTopY - TmDepth * 0.5f, (TmZ0 + TmZ1) * 0.5f), new Vector3(TmHalfW * 2f, TmDepth, TmZ1 - TmZ0));
        var holder = BrPlace(tunnel, TmFloorId, box, TmYaw);
        if (holder == null) return false;
        foreach (var r in holder.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 바닥 판: 그림자는 받기만
        if (floor != null) { var fr = floor.GetComponent<MeshRenderer>(); if (fr != null) fr.enabled = false; }
        Debug.Log($"[GameSceneBuilder] 메뉴 터널 바닥: Tripo 판 {TmFloorId} (x ±{TmHalfW}, z {TmZ0}..{TmZ1}, 윗면 y {TmTopY}, 두께 {TmDepth}), TunnelFloor 렌더러 " + (floor != null ? "끔" : "없음"));
        return true;
    }

    // 윗면 평평하게 (점은 '앞 = +Z, 위 = +Y' 좌표). 판 윗면 = 위를 보는 점이 가장 많이 모인 높이 (판 길이의 0.1 % 칸).
    // 그보다 위로 솟은 점은 윗면 높이로 누른다: 상자 윗면(예전 바닥면 0.04)이 실제로 밟는 면이 되어 소품·발이 뜨지 않는다. 패인 곳·금은 그대로
    static string TmFlattenTop(Vector3[] p, Vector3[] n)
    {
        float minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var v in p) { minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y); minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z); }
        float len = maxZ - minZ, bin = len * 0.001f;
        var hist = new Dictionary<int, int>();
        for (int i = 0; i < p.Length; i++)
            if (n[i].y > 0.9f) { int k = Mathf.RoundToInt((p[i].y - minY) / bin); hist[k] = hist.TryGetValue(k, out var c) ? c + 1 : 1; }
        if (hist.Count == 0) return "윗면 평평하게: 위를 보는 점이 없어 그대로";
        int best = 0, bestN = -1;
        foreach (var kv in hist) if (kv.Value > bestN) { bestN = kv.Value; best = kv.Key; }
        float top = minY + best * bin, tol = len * 0.0015f;
        int moved = 0;
        for (int i = 0; i < p.Length; i++)
            if (p[i].y > top + tol) { p[i].y = top; moved++; }
        return $"윗면 평평하게: 윗면 높이 {(top - minY) / len * 100f:0.0}%(길이 대비), 솟은 점 {moved}개를 윗면으로 (솟았던 높이 {(maxY - top) / len * 100f:0.00}%)";
    }
}
