using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 102동 옥탑 기계실(보스 방)의 상자 겉모습을 Tripo 모델로 (2026-12-04, 사용자 "보스전 쪽도 트리포 이용해서 맵 퀄리티 향상", "5종 제작 승인").
// 계획·사진: Docs/맵모델링_미리보기/22_보스방_모델/계획.md. 웹 스튜디오 H3.5 프리뷰 5종, 다른 Tripo 소품과 같은 품질 4단계(LOD + QualityLod)다.
//  - 메뉴 하나가 다섯 모델의 품질별 판과 재질 스물을 만든다 (다른 모델의 판·재질은 건드리지 않는다). 102동 생성은 재질을 읽기만 하므로 생성 전에 한 번
//  - 놓기: TaBossRoomModels(room). 방 묶음(BossRoom) 아래의 상자를 이름으로 찾아 겉모습(렌더러·메시)만 지우고 그 상자에 맞춰 모델을 얹는다.
//    충돌체·이름·자리·빛은 그대로 (보스전 엄폐물이라 모델은 상자 밖으로 나가지 않는다). 모델이 없으면 그 상자는 예전 모습 그대로. 난수 없음
//  - 형광등은 관 부분만 스스로 빛난다: 색 텍스처에서 밝고 흰 곳만 골라 빛 텍스처(_emis)를 따로 굽는다 (비상구 유도등처럼 RealtimeEmissive)
public static partial class GameSceneBuilder
{
    const string BrTankId = "apt_frp_water_tank_01", BrHoistId = "apt_elevator_hoist_01", BrPanelId = "apt_control_panel_01",
        BrDoorId = "apt_machine_room_door_01", BrLampId = "apt_fluorescent_lamp_01";
    static readonly string[] BrIds = { BrTankId, BrHoistId, BrPanelId, BrDoorId, BrLampId };

    // 낮음·중간·높음 삼각형 수 (매우 높음 = 원본). 방 하나에 몇 개뿐인 큰 소품이라 넉넉히
    static readonly Dictionary<string, int[]> BrTargets = new Dictionary<string, int[]>
    {
        { BrTankId,  new[] { 1500, 4000, 12000 } },   // 이음매 지키기(UV 그대로)로 줄이면 판넬 면이 물결졌다 (12-04 품질 사진): 낮음·중간은 새로 굽는다 (BrRebake)
        { BrHoistId, new[] { 3000, 6000, 14000 } },
        { BrPanelId, new[] { 1200, 3000, 12000 } },  // UV 그대로 줄인 높음 6000·중간 3000은 윗면·옆면이 휘었다 (12-04 품질 사진): 낮음·중간은 새로 굽는다
        { BrDoorId,  new[] { 300, 800, 4000 } },
        { BrLampId,  new[] { 300, 800, 3000 } },
    };
    const float BrLampGlow = 1.2f;     // 형광등 관의 빛 세기 (빛 텍스처 × 이 값)
    const float BrLampLumaCut = 0.86f; // 이보다 밝고 채도가 낮은 곳을 관으로 본다 (원본 텍스처에서 관은 거의 흰색 6 %, 누렇게 바랜 갓은 0.6~0.8)

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (102동 보스 방)")]
    static void BrBuild()
    {
        const string tag = "[GameSceneBuilder] Tripo 보스 방: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return; }
        var made = new List<string>();
        TtForceRebake[BrTankId] = new[] { 0, 1 }; TtForceRebake[BrPanelId] = new[] { 0, 1 }; // 상자 꼴: 새로 구워야 면이 반듯하다
        TtDeform[BrLampId] = BrLevelLamp; // 형광등은 사진(아래에서 비스듬히 본 각도)대로 약 25° 기울어 나왔다: 판을 만들기 전에 바로 세운다
        foreach (var id in BrIds)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{id}/{LpTierDir[3]}/{id}_q3.fbx") == null) { made.Add(id + ": Q3 FBX 없음"); continue; }
            made.Add(TtMake(id, BrTargets[id]));
        }
        Debug.Log(tag + "판 " + string.Join(" / ", made));
        BrLampEmissionMaps();

        var lost = new List<string>();
        int fresh = 0;
        foreach (var id in BrIds)
            for (int q = 0; q < 4; q++)
            {
                string tex = $"{TripoModelDir}/{id}/{LpTierDir[q]}/{id}_q{q}_diff";
                if (AssetDatabase.GetMainAssetTypeAtPath(tex + ".png") == null && AssetDatabase.GetMainAssetTypeAtPath(tex + ".jpg") == null) lost.Add($"{id}_q{q}_diff");
                if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{id}_q{q}.mat") == null) fresh++;
            }
        if (lost.Count > 0) { Debug.LogWarning(tag + "텍스처가 없어 재질을 만들지 않았다: " + string.Join(", ", lost)); return; }
        // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장한다: 메모리에서 틀어진 다른 재질이 함께 저장되지 않게 먼저 정리한다 (유도등 메뉴와 같다)
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials("apt_bossroom_mats"));
        }
        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false;
        try
        {
            foreach (var id in BrIds)
                for (int q = 0; q < 4; q++)
                {
                    var m = TripoTierMat(id, q);
                    if (id == BrLampId)
                    {
                        var emis = BrLoadTex($"{TripoModelDir}/{id}/{LpTierDir[q]}/{id}_q{q}_emis");
                        m.EnableKeyword("_EMISSION");
                        m.SetTexture("_EmissionMap", emis);
                        m.SetColor("_EmissionColor", new Color(BrLampGlow, BrLampGlow, BrLampGlow, 1f));
                        // RealtimeEmissive: None이면 URP가 재질을 불러올 때 _EMISSION을 꺼서 관이 어두워진다 (유도등 12-03과 같다)
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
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
        Debug.Log(tag + $"재질 {mats.Count}개 (새로 만든 것 {fresh}개, 형광등 빛 세기 {BrLampGlow})");
    }

    static Texture2D BrLoadTex(string pathNoExt) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>(pathNoExt + ".png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(pathNoExt + ".jpg");

    // 형광등 판마다 색 텍스처에서 밝고 흰 곳(관)만 남긴 빛 텍스처 {id}_q{n}_emis.png를 굽는다. 텍스처 파일을 바이트로 읽으므로 들여오기 설정은 그대로다
    static void BrLampEmissionMaps()
    {
        for (int q = 0; q < 4; q++)
        {
            string dir = $"{TripoModelDir}/{BrLampId}/{LpTierDir[q]}";
            string src = File.Exists($"{dir}/{BrLampId}_q{q}_diff.png") ? $"{dir}/{BrLampId}_q{q}_diff.png" : $"{dir}/{BrLampId}_q{q}_diff.jpg";
            if (!File.Exists(src)) continue;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(src));
            var px = t.GetPixels32();
            int lit = 0;
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                float luma = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                float sat = mx > 1e-3f ? (mx - mn) / mx : 0f;
                float k = Mathf.Clamp01((luma - BrLampLumaCut) / 0.06f) * Mathf.Clamp01((0.2f - sat) / 0.1f);
                if (k > 0.5f) lit++;
                byte v = (byte)Mathf.RoundToInt(k * 255f);
                // 따뜻한 흰빛 (관 색을 그대로 쓰면 먼지 얼룩이 빛에 섞인다)
                px[i] = new Color32(v, (byte)(v * 0.95f), (byte)(v * 0.85f), 255);
            }
            var o = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
            o.SetPixels32(px);
            string dst = $"{dir}/{BrLampId}_q{q}_emis.png";
            File.WriteAllBytes(dst, o.EncodeToPNG());
            Object.DestroyImmediate(t); Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(dst);
            Debug.Log($"[GameSceneBuilder] Tripo 보스 방: 형광등 q{q} 빛 텍스처 {lit * 100f / px.Length:0.0}% 빛남");
        }
    }

    // 형광등 바로 세우기: 꼭짓점이 가장 길게 퍼진 축(길이)을 +Z로, 가장 얇은 축(두께)을 +Y로 돌린다 (가운데 기준, 크기 그대로).
    // 두께 축은 위(+Y) 쪽을 고른다: 등 갓(천장에 붙는 면)이 위, 관이 아래
    static string BrLevelLamp(Vector3[] p, Vector3[] n)
    {
        var c = Vector3.zero; foreach (var v in p) c += v; c /= Mathf.Max(1, p.Length);
        float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var v0 in p) { var v = v0 - c; xx += v.x * v.x; xy += v.x * v.y; xz += v.x * v.z; yy += v.y * v.y; yz += v.y * v.z; zz += v.z * v.z; }
        Vector3 Mul(Vector3 v) => new Vector3(xx * v.x + xy * v.y + xz * v.z, xy * v.x + yy * v.y + yz * v.z, xz * v.x + yz * v.y + zz * v.z);
        // 가장 큰 축: 거듭제곱법
        var e1 = new Vector3(0.3f, 0.2f, 1f).normalized;
        for (int i = 0; i < 64; i++) e1 = Mul(e1).normalized;
        // 그다음 큰 축 (e1에 수직인 면 안에서)
        var e2 = Vector3.ProjectOnPlane(new Vector3(1f, 0.1f, 0.2f), e1).normalized;
        for (int i = 0; i < 64; i++) e2 = Vector3.ProjectOnPlane(Mul(e2), e1).normalized;
        var e3 = Vector3.Cross(e1, e2).normalized; // 두께
        if (e3.y < 0f) e3 = -e3;
        if (e1.z < 0f) e1 = -e1;
        var rot = Quaternion.Inverse(Quaternion.LookRotation(e1, e3)); // e1 → +Z, e3 → +Y
        for (int i = 0; i < p.Length; i++) { p[i] = rot * (p[i] - c) + c; n[i] = rot * n[i]; }
        float tilt = Vector3.Angle(e3, Vector3.up);
        return $"바로 세움 {tilt:0.0}°";
    }

    // ---------- 놓기 ----------

    // 다섯 모델의 품질별 판 넷과 재질 넷이 다 있는가 (없으면 그 모델의 상자는 예전 모습 그대로)
    static bool BrReady(string id)
    {
        if (!TripoSpecs.ContainsKey(id)) return false;
        for (int q = 0; q < 4; q++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{id}/{LpTierDir[q]}/{id}_q{q}.prefab");
            var mf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return false;
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{id}_q{q}.mat") != typeof(Material)) return false;
        }
        return true;
    }

    // 방 묶음 BossRoom 아래 상자들의 겉모습을 모델로 바꾼다. Apt102BossRoom이 방을 다 지은 뒤 부른다
    static void TaBossRoomModels(Transform room)
    {
        if (!kTripoApt || room == null) return;
        var ready = new Dictionary<string, bool>();
        foreach (var id in BrIds) ready[id] = BrReady(id);
        var missing = new List<string>();
        foreach (var kv in ready) if (!kv.Value) missing.Add(kv.Key);
        if (missing.Count > 0) Debug.LogWarning("[GameSceneBuilder] Apt102 보스 방: 품질별 판·재질이 없어 상자 그대로 둔 모델 " + string.Join(", ", missing) + " (메뉴 'Tripo 품질별 판·재질 만들기 (102동 보스 방)'을 먼저)");
        var count = new Dictionary<string, int>();
        void add(string id) { count.TryGetValue(id, out int n); count[id] = n + 1; }

        var kids = new List<Transform>();
        foreach (Transform t in room) kids.Add(t);

        // 물탱크: 판넬 상자(2.6 정육면체)마다 그 발치의 줄눈 띠·받침도 함께 지운다
        if (ready[BrTankId])
        {
            int k = 0;
            foreach (var panel in kids.FindAll(t => t.name == "WaterTankPanel"))
            {
                var box = BrBox(room, panel);
                var parts = new List<Transform> { panel };
                foreach (var t in kids)
                    if ((t.name == "TankSeam" || t.name == "TankLeg") && Mathf.Abs(t.localPosition.x - box.center.x) < 0.2f && Mathf.Abs(t.localPosition.z - box.center.z) < 0.2f) parts.Add(t);
                // 두 탱크의 사다리가 다른 쪽을 보게 (문에서 들어오면 하나는 사다리, 하나는 옆면)
                if (BrPlace(room, BrTankId, box, k++ == 0 ? BrTankYaw0 : BrTankYaw1) != null) { BrStrip(parts); add(BrTankId); }
            }
        }

        // 권상기: 아래 받침·기계(Hoist)와 위 도르래(HoistDrum)를 합친 상자 안에 한 배율로 (모델 깊이가 폭의 0.49라 상자 깊이에 늘리면 도르래가 타원이 된다).
        // 폭 2.2에 맞추면 높이 약 1.82·깊이 약 1.08, 도르래는 폭 가운데에서 0.44 m 옆이라 위 도르래 상자(폭 1.2·깊이 1.0) 안에 든다
        if (ready[BrHoistId])
        {
            var hoist = kids.Find(t => t.name == "Hoist"); var drum = kids.Find(t => t.name == "HoistDrum");
            if (hoist != null)
            {
                var box = BrBox(room, hoist);
                if (drum != null) box.Encapsulate(BrBox(room, drum));
                if (BrPlace(room, BrHoistId, box, BrHoistYaw, true) != null) { BrStrip(new List<Transform> { hoist, drum }); add(BrHoistId); }
            }
        }

        // 제어반: 서쪽 벽에 붙은 둘 (폭 1.8·1.6, 앞이 방 안쪽 +X)
        if (ready[BrPanelId])
            foreach (var p in kids.FindAll(t => t.name == "ControlPanel"))
                if (BrPlace(room, BrPanelId, BrBox(room, p), 90f) != null) { BrStrip(new List<Transform> { p }); add(BrPanelId); }

        // 철문 둘: 문틀 기둥·윗틀·문짝·손잡이·표지를 합친 상자에 문 한 덩어리 (문짝 물체·BossRoomDoor·충돌체는 그대로, 문은 돌지 않는다)
        if (ready[BrDoorId])
            foreach (var g in kids.FindAll(t => t.name == "ExitDoor" || t.name == "MachineRoomDoor"))
            {
                var parts = new List<Transform>();
                foreach (var n in new[] { "PostL", "PostR", "Lintel", "Leaf", "Handle", "Sign" }) { var c = g.Find(n); if (c != null) parts.Add(c); }
                if (parts.Count == 0) continue;
                var box = BrBox(g, parts[0]);
                for (int i = 1; i < parts.Count; i++) box.Encapsulate(BrBox(g, parts[i]));
                if (BrPlace(g, BrDoorId, box, 0f) != null) { BrStrip(parts); add(BrDoorId); }
            }

        // 형광등 셋: 길이는 x, 천장에 붙인다 (상자는 천장 7 cm 아래에 떠 있었다. 판정 없는 장식)
        if (ready[BrLampId])
        {
            var ceil = kids.Find(t => t.name == "Ceiling");
            float ceilY = ceil != null ? BrBox(room, ceil).min.y : float.NaN;
            foreach (var l in kids.FindAll(t => t.name == "Lamp"))
            {
                var box = BrBox(room, l);
                float hgt = BrLampHeight;
                float topY = float.IsNaN(ceilY) ? box.max.y : ceilY;
                box = new Bounds(new Vector3(box.center.x, topY - hgt * 0.5f, box.center.z), new Vector3(box.size.x, hgt, box.size.z));
                var h = BrPlace(room, BrLampId, box, BrLampYaw);
                if (h != null)
                {
                    foreach (var r in h.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    BrStrip(new List<Transform> { l }); add(BrLampId);
                }
            }
        }

        var log = new List<string>();
        foreach (var kv in count) log.Add($"{kv.Key} {kv.Value}");
        Debug.Log("[GameSceneBuilder] Apt102 보스 방 Tripo 모델: " + (log.Count > 0 ? string.Join(", ", log) : "없음"));
    }

    // 모델을 놓을 때의 돌림 (모델 앞 = +Z). 사진으로 정한다
    const float BrTankYaw0 = 180f, BrTankYaw1 = 90f, BrHoistYaw = 180f, BrLampYaw = 90f; // 형광등은 바로 세운 뒤 길이가 +Z: 90°로 상자의 길이(x)에
    const float BrLampHeight = 0.08f;

    // t(상자 하나)의 겉모습 상자를 frame 기준 좌표로
    static Bounds BrBox(Transform frame, Transform t)
    {
        var r = t.GetComponent<MeshRenderer>();
        if (r != null) return TripoLocalBounds(frame, new Renderer[] { r });
        var col = t.GetComponent<BoxCollider>();
        var c = frame.InverseTransformPoint(t.TransformPoint(col != null ? col.center : Vector3.zero));
        return new Bounds(c, col != null ? col.size : Vector3.zero);
    }

    // 품질 4단계 모델을 frame 기준 상자 box에 축마다 맞춰 놓는다 (가운데 맞춤, 모델이 상자 밖으로 나가지 않는다). yaw는 0·90·180·270
    static Transform BrPlace(Transform frame, string id, Bounds box, float yaw, bool uniform = false)
    {
        var holder = new GameObject("Tripo_" + id).transform;
        holder.SetParent(frame, false);
        holder.localPosition = box.center;
        holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var go = TripoTierModel(holder, id, id, TripoSpecs[id].roll);
        if (go == null) { Object.DestroyImmediate(holder.gameObject); return null; }
        var rs = go.transform.Find("LOD0_q3").GetComponentsInChildren<MeshRenderer>();
        var nb = TripoLocalBounds(holder, rs);
        bool side = Mathf.Abs(Mathf.Repeat(yaw, 180f) - 90f) < 1f;   // 90·270: 모델의 x가 상자의 z
        var want = side ? new Vector3(box.size.z, box.size.y, box.size.x) : box.size;
        var sv = Vector3.one;
        for (int a = 0; a < 3; a++) sv[a] = nb.size[a] > 1e-4f ? want[a] / nb.size[a] : 1f;
        if (uniform) sv = Vector3.one * Mathf.Min(sv.x, Mathf.Min(sv.y, sv.z)); // 둥근 부분이 찌그러지지 않게 한 배율로 (상자 안에 들어오는 가장 큰 크기)
        go.transform.localScale = sv;
        nb = TripoLocalBounds(holder, rs);
        go.transform.localPosition -= nb.center;
        if (uniform) go.transform.localPosition += new Vector3(0f, (nb.size.y - box.size.y) * 0.5f, 0f); // 바닥에 세운다
        var lg = go.GetComponent<LODGroup>(); if (lg != null) lg.RecalculateBounds();
        foreach (var c in holder.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.OccludeeStatic); // 다른 Tripo 소품과 같다 (TcBoxFit)
        return holder;
    }

    // 예전 겉모습 지우기: 렌더러와 메시만 (물체·이름·콜라이더·컴포넌트는 남는다)
    static void BrStrip(List<Transform> parts)
    {
        foreach (var t in parts)
        {
            if (t == null) continue;
            var r = t.GetComponent<MeshRenderer>(); var mf = t.GetComponent<MeshFilter>();
            if (r != null) Object.DestroyImmediate(r);
            if (mf != null) Object.DestroyImmediate(mf);
        }
    }
}
