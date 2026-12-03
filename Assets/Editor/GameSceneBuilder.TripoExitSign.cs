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
    const float ExitSignStairHeight = 0.3f;                      // 계단실 유도등의 높이 (m)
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
                // RealtimeEmissive: None(0)이면 URP가 재질을 불러올 때 _EMISSION을 꺼서 유도등이 어두워진다 (12-03 계단실 사진에서 확인, KoreaShops의 KGlowingSignGi 설명과 같다)
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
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

    // 계단실 일곱 곳의 초록 등(StairLamps/ExitLamp: 층계참 천장 끝의 작은 상자)을 유도등으로 바꾼다 (12-03 사용자 "계단실 등도 유도등으로").
    // 천장에서 내려 단 꼴로 둘을 등 맞대어 단다: 층계참에서 올려다볼 때도, 계단을 내려오며 볼 때도 그림이 보인다.
    // 초록 빛(ExitLight)과 상자 물체·이름은 그대로 두고 상자의 겉모습만 지운다 (못 놓은 자리는 상자 그대로). 난수·콜라이더 없음
    static int TaExitSignStairs(Transform tower)
    {
        if (!kTripoApt || tower == null) return 0;
        var lamps = tower.Find("StairLamps");
        if (lamps == null) return 0;
        var boxes = new List<Transform>();
        foreach (Transform t in lamps) if (t.name == "ExitLamp") boxes.Add(t);
        int n = 0;
        foreach (var t in boxes)
        {
            var mr = t.GetComponent<MeshRenderer>();
            if (mr == null) continue;
            var lp = tower.InverseTransformPoint(t.position);
            bool north = lp.z < 0f; // 북쪽으로 오르는 계단: 등은 발치의 남쪽 끝에 있고 층계참(남쪽)을 본다
            var centre = tower.TransformPoint(new Vector3(lp.x, lp.y - 0.12f, lp.z)); // 상자 가운데(발치 위 2.55)에서 내려 높이 0.3의 가운데가 2.43
            float yaw = tower.eulerAngles.y + (north ? 180f : 0f);
            bool front = TaExitSign(lamps, centre, yaw, ExitSignStairHeight);
            bool back = TaExitSign(lamps, centre, yaw + 180f, ExitSignStairHeight);
            if (!front && !back) continue;
            var mf = t.GetComponent<MeshFilter>();
            Object.DestroyImmediate(mr);
            if (mf != null) Object.DestroyImmediate(mf);
            n++;
        }
        return n;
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
