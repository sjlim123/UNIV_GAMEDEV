using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 102동 옥탑 기계실의 비상구 유도등 (2026-12-03, 사용자 "비상구 등도 만들어서(트리포로 바로) 맵에 적용 및 밝기도 조정", 참고 사진: 흰 틀·초록 테두리·흰 문·초록 달리는 사람).
// Tripo 웹 스튜디오 H3.5 프리뷰 모델 apt_exit_sign_01. 다른 Tripo 소품과 같은 품질 4단계(LOD + QualityLod)다.
//  - 메뉴 하나가 이 모델의 품질별 판과 재질 넷을 만든다 (다른 모델의 판·재질은 건드리지 않는다). 생성 전에 한 번, 밝기(ExitSignGlow)를 고친 뒤에 다시
//  - 재질은 스스로 빛난다: 색 텍스처를 빛 텍스처로도 쓴다 (_EMISSION). 102동 생성은 재질을 쓰지 않으므로 이 메뉴가 미리 만들어 둔다
//  - 놓기: TaExitSign(부모, 벽면의 가운데 점, 돌림, 높이). 뒷면이 벽면에 닿고 그림이 holder의 +Z를 본다. 콜라이더 없음, 난수 없음
public static partial class GameSceneBuilder
{
    const string ExitSignId = "apt_exit_sign_01";
    static readonly int[] ExitSignTargets = { 300, 800, 4000 }; // 낮음·중간·높음 삼각형 수 (납작한 상자라 배전함과 같게)
    const float ExitSignGlow = 0.5f;                             // 빛 세기 (색 텍스처 × 이 값). 0.85에서는 블룸에 그림이 하얗게 날아갔다 (12-03 사진)

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (102동 비상구 유도등)")]
    static void ExitSignBuild()
    {
        const string tag = "[GameSceneBuilder] Tripo 비상구 유도등: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return; }
        // 품질별 판: 그림(달리는 사람)이 또렷해야 해서 높음 텍스처는 1024, 상자 꼴이라 높음 판은 새로 굽는다 (배전함과 같다)
        if (!TtTexSizes.ContainsKey(ExitSignId)) TtTexSizes[ExitSignId] = new[] { 256, 512, 1024 };
        if (!TtForceRebake.ContainsKey(ExitSignId)) TtForceRebake[ExitSignId] = new[] { 2 };
        string made = TtMake(ExitSignId, ExitSignTargets); // 판·텍스처·프리팹은 TtMake가 제 파일만 쓴다 (프로젝트 전체 저장은 하지 않는다)
        Debug.Log(tag + "판 " + made);

        var lost = new List<string>();
        int fresh = 0;
        for (int q = 0; q < 4; q++)
        {
            string tex = $"{TripoModelDir}/{ExitSignId}/{LpTierDir[q]}/{ExitSignId}_q{q}_diff";
            if (AssetDatabase.GetMainAssetTypeAtPath(tex + ".png") == null && AssetDatabase.GetMainAssetTypeAtPath(tex + ".jpg") == null) lost.Add($"{ExitSignId}_q{q}_diff");
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{ExitSignId}_q{q}.mat") == null) fresh++;
        }
        if (lost.Count > 0) { Debug.LogWarning(tag + "텍스처가 없어 재질을 만들지 않았다: " + string.Join(", ", lost)); return; }
        // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장한다: 메모리에서 틀어진 다른 재질이 함께 저장되지 않게 먼저 정리한다 (102동 새 모델 재질 메뉴와 같다)
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials("apt_exit_sign_mats"));
        }
        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false;
        try
        {
            for (int q = 0; q < 4; q++)
            {
                var m = TripoTierMat(ExitSignId, q);
                var albedo = m.GetTexture("_BaseMap");
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", albedo);
                m.SetColor("_EmissionColor", new Color(ExitSignGlow, ExitSignGlow, ExitSignGlow, 1f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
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
        Debug.Log(tag + $"재질 {mats.Count}개 (새로 만든 것 {fresh}개, 빛 세기 {ExitSignGlow})");
    }

    // 벽면의 한 점(wallPoint, 월드)에 유도등을 붙인다: 뒷면이 그 점에 닿고 그림은 yaw 0일 때 +Z를 본다. height = 유도등의 높이(m). 놓지 못하면 false
    static bool TaExitSign(Transform parent, Vector3 wallPoint, float yaw, float height)
    {
        if (!kTripoApt) return false;
        var holder = new GameObject("Tripo_" + ExitSignId).transform;
        holder.SetParent(parent, false);
        holder.SetPositionAndRotation(wallPoint, Quaternion.Euler(0f, yaw, 0f));
        var go = TripoTierModel(holder, ExitSignId, ExitSignId, 0f);
        if (go == null)
        {
            Debug.LogWarning("[GameSceneBuilder] Apt102: 비상구 유도등 모델을 놓지 못했다 (메뉴 'Tripo 품질별 판·재질 만들기 (102동 비상구 유도등)'을 먼저)");
            Object.DestroyImmediate(holder.gameObject);
            return false;
        }
        var lod0 = new Renderer[] { go.transform.Find("LOD0_q3").GetComponent<MeshRenderer>() };
        var b = TripoLocalBounds(holder, lod0);
        go.transform.localScale = Vector3.one * (height / Mathf.Max(0.001f, b.size.y));
        b = TripoLocalBounds(holder, lod0);
        go.transform.localPosition -= new Vector3(b.center.x, b.center.y, b.min.z); // 가운데를 점에, 뒷면을 벽면에
        var lg = go.GetComponent<LODGroup>(); if (lg != null) lg.RecalculateBounds();
        foreach (var t in holder.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccludeeStatic);
        foreach (var r in holder.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return true;
    }
}
