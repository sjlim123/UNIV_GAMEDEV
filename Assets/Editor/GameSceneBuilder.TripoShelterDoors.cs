using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 방공호 문짝 4종 (맵 리팩토링 3라운드, 2026-12-04 Tripo 웹 스튜디오 H3.5 프리뷰): 발전기실 미닫이 철문짝, 복도 방폭문 슬래브, 수납장 문짝(둘째 장은 좌우 반전), 출입구 격벽 문짝.
// 문짝 상자의 겉모습(렌더러)만 떼고 그 문짝의 자식으로 모델을 단다: 문이 움직이면 같이 움직이고, 상호작용 물체 아래라 윤곽선도 붙는다.
// 충돌체·이름·자리·스크립트 참조·NavMeshObstacle은 그대로. 핸드휠(Wheel)·문틀·레일·행거·롤러·발전기실 문 손잡이는 코드 부품이라 건드리지 않는다.
// 모델은 맞춤 상자(문짝 로컬, 사양서 Docs/맵_리팩토링/03_방공호_문/조사/model_spec.md)에 축마다 맞춰 놓는다. 모델이 없으면 그 문은 예전 모습 그대로 둔다
public static partial class GameSceneBuilder
{
    const string TsSlideId = "shelter_sliding_door_01", TsBlastId = "shelter_blast_door_01", TsLockerId = "shelter_locker_door_01", TsBulkId = "shelter_bulkhead_door_01";
    static readonly string[] TsIds = { TsSlideId, TsBlastId, TsLockerId, TsBulkId };
    // 품질별 삼각형 수 {낮음, 중간, 높음} (매우 높음 = 원본 약 5만~6만). TtTargets에 넣지 않는다 (자동차 메뉴가 다시 만든다)
    static readonly Dictionary<string, int[]> TsTargets = new Dictionary<string, int[]>
    {
        { TsSlideId,  new[] { 300, 800, 4000 } },
        { TsBlastId,  new[] { 400, 1000, 5000 } },
        { TsLockerId, new[] { 200, 600, 3000 } },  // 화면에 두 장
        { TsBulkId,   new[] { 600, 1500, 8000 } }, // 출발 연출에서 0.56 m 앞: 높음 텍스처 1024
    };

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (방공호 문짝)")]
    static void TsBuild()
    {
        const string tag = "[GameSceneBuilder] Tripo 방공호 문짝: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return; }
        // 납작한 판: 이음매를 지키며 줄이면 면이 휘었다 (보스 방 물탱크·제어반, 이 문짝들의 높음 판도 가장자리가 울퉁불퉁) → 낮음·중간·높음 모두 새로 굽는다
        foreach (var id in TsIds) TtForceRebake[id] = new[] { 0, 1, 2 };
        TtTexSizes[TsBulkId] = new[] { 256, 512, 1024 };
        TtDeform[TsLockerId] = TsFlattenBack; // 수납장 문짝: Tripo가 뒷면에도 앞면(손잡이·환기 살)을 그대로 만들었다 → 뒷면을 판 뒷면에 맞춰 평평하게
        var made = new List<string>();
        foreach (var id in TsIds)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{id}/{LpTierDir[3]}/{id}_q3.fbx") == null) { made.Add(id + ": Q3 FBX 없음"); continue; }
            made.Add(TtMake(id, TsTargets[id]));
        }
        Debug.Log(tag + "판 " + string.Join(" / ", made));

        var lost = new List<string>();
        int fresh = 0;
        foreach (var id in TsIds)
            for (int q = 0; q < 4; q++)
            {
                string tex = $"{TripoModelDir}/{id}/{LpTierDir[q]}/{id}_q{q}_diff";
                if (AssetDatabase.GetMainAssetTypeAtPath(tex + ".png") == null && AssetDatabase.GetMainAssetTypeAtPath(tex + ".jpg") == null) lost.Add($"{id}_q{q}_diff");
                if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{id}_q{q}.mat") == null) fresh++;
            }
        if (lost.Count > 0) { Debug.LogWarning(tag + "텍스처가 없어 재질을 만들지 않았다: " + string.Join(", ", lost)); return; }
        // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장한다: 메모리에서 틀어진 다른 재질이 함께 저장되지 않게 먼저 정리한다 (보스 방 메뉴와 같다)
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials("shelter_door_mats"));
        }
        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false;
        try
        {
            foreach (var id in TsIds)
                for (int q = 0; q < 4; q++)
                {
                    var m = TripoTierMat(id, q);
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

    // 방공호 씬을 만들 때 (kTripoShelter) 네 문짝의 겉모습을 Tripo 모델로. 수납장 문짝이 TripoShelterStorage 뒤, 길 찾기 지도 굽기 전에 부른다
    static void TsShelterDoors(Transform root)
    {
        if (!kTripoShelter || root == null) return;
        var done = new List<string>();
        var missing = new List<string>();
        foreach (var id in TsIds) if (!BrReady(id)) missing.Add(id);
        if (missing.Count > 0) Debug.LogWarning("[GameSceneBuilder] Shelter: Tripo 문짝 모델이 없어 예전 모습 그대로: " + string.Join(", ", missing));

        // 1) 발전기실 미닫이 문짝: 앞(모델 +Z) = 발전기실 쪽 = 문짝 로컬 -Z → yaw 180. 맞춤 상자 1.54 × 2.30 × 0.09 (벽 쪽 부조 1.5 cm, 문틀까지 2.0 cm)
        //    손잡이·받침·행거·롤러는 코드 부품이라 남긴다
        TsTry(done, "미닫이", TsSlideId, missing, () =>
        {
            var sd = root.GetComponentInChildren<SlidingDoor>(true);
            if (sd == null || sd.leaf == null) return 0;
            TsDoor(sd.leaf, TsSlideId, new Bounds(Vector3.zero, new Vector3(1.54f, 2.30f, 0.09f)), 180f, false, "Handle", "HandlePost", "Hanger", "Roller");
            return 1;
        });
        // 2) 방폭문 슬래브: 앞 = 복도 쪽 = 문짝 로컬 -Z → yaw 180. 1.70 × 2.25 × 0.27 (열리면 0.30 m 벽 속에 숨는다: |z| < 0.15)
        TsTry(done, "방폭문", TsBlastId, missing, () =>
        {
            var bd = root.GetComponentInChildren<BlastDoor>(true);
            if (bd == null || bd.leaf == null) return 0;
            TsDoor(bd.leaf, TsBlastId, new Bounds(Vector3.zero, new Vector3(1.70f, 2.25f, 0.27f)), 180f, false);
            return 1;
        });
        // 3) 수납장 문짝 둘: 앞 = 로컬 +Z → yaw 0. 0.848 × 1.88 × 0.078, z -0.015..+0.063 (뒷면은 몸체 앞 1.2 cm, 손잡이 4.8 cm 포함).
        //    모델 그대로 = 왼쪽 경첩 축(DoorL)의 문짝(보는 사람 오른쪽, 손잡이가 가운데 쪽). DoorR은 x를 뒤집는다. 경첩 원통(축 자식)은 남긴다
        TsTry(done, "수납장", TsLockerId, missing, () =>
        {
            var sb = root.GetComponentInChildren<StorageBox>(true);
            if (sb == null) return 0;
            int n = 0;
            foreach (var hinge in new[] { sb.doorL, sb.doorR })
            {
                var leaf = hinge != null ? hinge.Find("Leaf") : null;
                if (leaf == null) continue;
                TsDoor(leaf, TsLockerId, new Bounds(new Vector3(0f, 0f, 0.024f), new Vector3(0.848f, 1.88f, 0.078f)), 0f, hinge == sb.doorR);
                n++;
            }
            return n;
        });
        // 4) 출입구 격벽 문짝: 앞 = 복도 쪽 = 로컬 -Z → yaw 180. 1.20 × 2.20 × 0.16, z -0.100..+0.060 (뒷면은 벽 속 3 cm).
        //    핸드휠(Exit/Wheel)과 문틀·경첩 블록·핀·덮개·테두리 볼트(Exit 자식)는 건드리지 않는다
        TsTry(done, "격벽 문", TsBulkId, missing, () =>
        {
            var ex = root.GetComponentInChildren<ShelterExit>(true);
            if (ex == null) return 0;
            TsDoor(ex.transform, TsBulkId, new Bounds(new Vector3(0f, 0f, -0.02f), new Vector3(1.20f, 2.20f, 0.16f)), 180f, false);
            return 1;
        });
        Debug.Log("[GameSceneBuilder] Shelter: Tripo 문짝 — " + (done.Count > 0 ? string.Join(", ", done) : "없음"));
    }

    static void TsTry(List<string> done, string label, string id, List<string> missing, System.Func<int> body)
    {
        if (missing.Contains(id)) return;
        try
        {
            int n = body();
            if (n > 0) done.Add(n > 1 ? $"{label} {n}" : label);
            else Debug.LogWarning($"[GameSceneBuilder] Shelter: {label} 문짝을 찾지 못해 예전 모습 그대로");
        }
        catch (System.Exception e) { Debug.LogWarning($"[GameSceneBuilder] Shelter: {label} 문짝 Tripo 교체 실패 (예전 모습이 남을 수 있다): {e}"); }
    }

    // 문짝 하나: 모델을 문짝 자식으로 놓고(상자에 축마다 맞춤), 문짝과 그 꾸밈 자식의 MeshRenderer·MeshFilter를 뗀다 (keep 이름은 남김).
    // 움직이는 문이라 정적 플래그는 모두 끈다 (BrPlace는 OccludeeStatic을 켠다)
    static void TsDoor(Transform leaf, string id, Bounds box, float yaw, bool mirrorX, params string[] keep)
    {
        var old = new List<Transform>();
        foreach (var t in leaf.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Tripo_")) continue;
            bool kept = false;
            for (var p = t; p != null && p != leaf; p = p.parent) if (System.Array.IndexOf(keep, p.name) >= 0 || p.name.StartsWith("Tripo_")) { kept = true; break; }
            if (!kept) old.Add(t);
        }
        var holder = BrPlace(leaf, id, box, yaw);
        if (holder == null) throw new System.Exception(id + " 모델을 놓지 못했다");
        if (mirrorX)
        {
            holder.localScale = new Vector3(-1f, 1f, 1f); // 상자가 x 가운데라 뒤집어도 상자 안
            var lg = holder.GetComponentInChildren<LODGroup>(); if (lg != null) lg.RecalculateBounds();
        }
        foreach (var c in holder.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(c.gameObject, 0);
        BrStrip(old);
    }

    // 뒷면 평평하게 (점은 '앞 = +Z' 좌표, 뒷면 = -Z 쪽). 판 뒷면 = 뒤(-Z)를 보는 면의 넓이가 가장 많이 모인 깊이.
    // 그보다 뒤로 나온 점(뒷면의 손잡이·살)은 판 안쪽 살짝(높이의 0.2 %)으로 밀어 넣는다: 판 뒷면 바로 위에 겹치면 깜빡이므로 판 속에 숨긴다
    static string TsFlattenBack(Vector3[] p, Vector3[] n)
    {
        float minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var v in p) { minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y); minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z); }
        float h = maxY - minY, bin = h * 0.002f;
        var hist = new Dictionary<int, int>();
        for (int i = 0; i < p.Length; i++)
            if (n[i].z < -0.9f) { int k = Mathf.RoundToInt((p[i].z - minZ) / bin); hist[k] = hist.TryGetValue(k, out var c) ? c + 1 : 1; }
        if (hist.Count == 0) return "뒷면 평평하게: 뒤를 보는 점이 없어 그대로";
        int best = 0, bestN = -1;
        foreach (var kv in hist) if (kv.Value > bestN) { bestN = kv.Value; best = kv.Key; }
        float back = minZ + best * bin, tol = h * 0.003f, inside = back + h * 0.002f;
        int moved = 0;
        for (int i = 0; i < p.Length; i++)
            if (p[i].z < back - tol) { p[i].z = inside; moved++; }
        return $"뒷면 평평하게: 판 뒷면 깊이 {(back - minZ) / h * 100f:0.0}%(높이 대비), 그 뒤로 나온 점 {moved}개를 판 속으로";
    }
}
