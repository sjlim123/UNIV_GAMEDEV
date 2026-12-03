using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 1인칭 몸 (2026-12-03, 사용자 "C와 2단계": 몸 하나로 시야·몸·그림자를 맞춘다).
// 그림자 몸 프리팹(player_shadow_body: 뼈 67개 + 머리까지 있는 그림자 메시)에 화면에 보이는 몸을 더한 player_fp_body.prefab을 만든다.
// - 보이는 몸 메시는 방독면 모델 q1(2.4만)에서 머리·목·후드를 잘라 낸 것: 카메라가 머리 안(눈 자리)에 있으므로 머리는 그리지 않는다.
//   그림자는 머리가 있는 그림자 메시가 그대로 드리운다 (보이는 몸은 그림자를 드리우지 않는다)
// - 팔은 왼팔·오른팔 따로 (Vis_ArmL·Vis_ArmR): 1인칭 팔이 화면에 있으면 그쪽 몸 팔은 감춘다 (PlayerShadowBody)
// - q1 메시는 q2(리깅 메시)의 꼭짓점을 지우기만 해서 만들어 UV가 같다 → 품질이 높으면 q2 재질(텍스처 1024)을 같은 메시에 쓴다
// 결과: _1인칭몸/fp_body.asset·fp_arm_l.asset·fp_arm_r.asset, Resources/Player/player_fp_body.prefab (Vis_* 렌더러는 모두 꺼 둔다)
public static partial class GameSceneBuilder
{
    const string FbOut = "Assets/Resources/Player/player_fp_body.prefab";
    const string FbDir = PmDir + "_1인칭몸";

    // 머리로 치는 뼈 (가중치 합이 FbHeadW 이상이면 머리)
    static readonly string[] FbHeadBones = { "Neck", "Neck_Twist_A", "Head", "Left_Eye", "Right_Eye" };
    const float FbHeadW = 0.3f;
    // 모델 공간 (z 위, -y 앞, 키 ≈ 0.977). 목뼈 높이 - FbCollarDrop 위로, 목 축에서 FbCollarR 안이면 머리(후드·깃)로 친다
    const float FbCollarDrop = 0.022f, FbCollarR = 0.088f;
    // 두 눈 가운데에서 FbEyeR 안이면 머리
    const float FbEyeR = 0.095f;

    [MenuItem("Tools/핵폭발 생존/플레이어 모델: 1인칭 몸 만들기")]
    static void FbBuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[GameSceneBuilder] 플레이 중에는 하지 않는다"); return; }
        Debug.Log("[GameSceneBuilder] 1인칭 몸: " + FbBuild());
    }

    public static string FbBuild()
    {
        var shadowPf = AssetDatabase.LoadAssetAtPath<GameObject>(PsOut);
        if (shadowPf == null) return "그림자 몸 프리팹 없음 (먼저 '그림자 몸 프리팹 만들기')";
        var src = AssetDatabase.LoadAssetAtPath<Mesh>($"{PmDir}{LpTierDir[1]}/player_survivor_02_q1.asset");
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{PmDir}{LpTierDir[1]}/M_player_survivor_02_q1.mat");
        if (src == null || mat == null || !src.isReadable) return "q1 메시·재질 없음";
        if (!AssetDatabase.IsValidFolder(FbDir)) AssetDatabase.CreateFolder(PmDir.TrimEnd('/'), "_1인칭몸");

        var pf = Object.Instantiate(shadowPf); pf.name = "player_fp_body";
        SkinnedMeshRenderer shadowSmr = null;
        foreach (var r in pf.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == "Shadow_q1") shadowSmr = r;
        if (shadowSmr == null) { Object.DestroyImmediate(pf); return "Shadow_q1 없음"; }
        var bones = shadowSmr.bones;
        var names = new string[bones.Length];
        for (int i = 0; i < bones.Length; i++) names[i] = bones[i].name;

        // 꼭짓점마다 머리·왼팔·오른팔 가중치
        var bw = src.boneWeights; var v = src.vertices; int nv = v.Length;
        var bp = src.bindposes;
        System.Func<string, Vector3> bonePos = n => { int i = System.Array.IndexOf(names, n); return i >= 0 ? bp[i].inverse.MultiplyPoint3x4(Vector3.zero) : Vector3.zero; };
        Vector3 eyeMid = (bonePos("Left_Eye") + bonePos("Right_Eye")) * 0.5f, neckP = bonePos("Neck");
        var isHead = new bool[names.Length]; var armSide = new int[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            isHead[i] = System.Array.IndexOf(FbHeadBones, names[i]) >= 0;
            bool arm = names[i].Contains("UpperArm") || names[i].Contains("LowerArm") || names[i].EndsWith("_Hand") || names[i].Contains("Thumb") || names[i].Contains("Index") || names[i].Contains("Middle") || names[i].Contains("Ring") || names[i].Contains("Pinky");
            armSide[i] = !arm ? 0 : names[i].StartsWith("Left_") ? 1 : 2;
        }
        var head = new bool[nv]; var armW = new Vector2[nv];
        int headByW = 0, headByShape = 0;
        for (int k = 0; k < nv; k++)
        {
            var w = bw[k]; float hw = 0; var aw = Vector2.zero;
            FbAcc(w.boneIndex0, w.weight0, isHead, armSide, ref hw, ref aw);
            FbAcc(w.boneIndex1, w.weight1, isHead, armSide, ref hw, ref aw);
            FbAcc(w.boneIndex2, w.weight2, isHead, armSide, ref hw, ref aw);
            FbAcc(w.boneIndex3, w.weight3, isHead, armSide, ref hw, ref aw);
            armW[k] = aw;
            var p = v[k];
            bool byW = hw >= FbHeadW;
            bool byShape = (p - eyeMid).magnitude < FbEyeR
                           || (p.z > neckP.z - FbCollarDrop && new Vector2(p.x - neckP.x, p.y - neckP.y).magnitude < FbCollarR);
            head[k] = byW || byShape;
            if (byW) headByW++; else if (byShape) headByShape++;
        }

        // 삼각형 나누기: 머리 꼭짓점이 하나라도 있으면 뺀다. 세 꼭짓점의 팔 가중치 평균이 0.5 이상이면 그쪽 팔
        var tris = src.triangles;
        var body = new List<int>(); var armL = new List<int>(); var armR = new List<int>(); int dropped = 0;
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            if (head[a] || head[b] || head[c]) { dropped++; continue; }
            var aw = (armW[a] + armW[b] + armW[c]) / 3f;
            var list = aw.x >= 0.5f ? armL : aw.y >= 0.5f ? armR : body;
            list.Add(a); list.Add(b); list.Add(c);
        }

        var log = new List<string> { $"머리로 뺀 삼각형 {dropped:N0} (가중치 {headByW:N0} · 모양 {headByShape:N0} 꼭짓점)" };
        var parts = new (string go, string asset, List<int> t)[] { ("Vis_Body", "fp_body", body), ("Vis_ArmL", "fp_arm_l", armL), ("Vis_ArmR", "fp_arm_r", armR) };
        var lt = shadowSmr.transform;
        foreach (var part in parts)
        {
            var m = FbSubMesh(src, part.t, part.asset);
            string path = $"{FbDir}/{part.asset}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { PaOverwriteMesh(m, old); Object.DestroyImmediate(m); m = old; }
            else AssetDatabase.CreateAsset(m, path);
            var go = new GameObject(part.go);
            go.transform.SetParent(lt.parent, false);
            go.transform.localPosition = lt.localPosition; go.transform.localRotation = lt.localRotation; go.transform.localScale = lt.localScale;
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = m; smr.bones = bones; smr.rootBone = shadowSmr.rootBone; smr.sharedMaterial = mat;
            smr.quality = SkinQuality.Bone4;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 그림자는 머리까지 있는 그림자 메시가 드리운다
            smr.receiveShadows = true;
            smr.skinnedMotionVectors = false;
            smr.localBounds = PmRootBounds(smr, m); // 35% 넉넉히: 고개를 숙여 몸이 화면 가장자리에 걸려도 잘리지 않게
            smr.enabled = false;
            log.Add($"{part.go} 삼각형 {part.t.Count / 3:N0} · 꼭짓점 {m.vertexCount:N0}");
        }
        // 높은 품질에서 쓰는 재질 (q2 = 리깅 메시, q1과 UV가 같다, 텍스처 1024). 실행 중 PlayerShadowBody가 세부 묘사 품질로 바꿔 낀다
        var matHi = AssetDatabase.LoadAssetAtPath<Material>($"{PmDir}{LpTierDir[2]}/M_player_survivor_02_q2.mat");
        if (matHi != null)
        {
            var holder = new GameObject("Vis_MatHi");
            holder.transform.SetParent(lt.parent, false);
            var mr = holder.AddComponent<MeshRenderer>(); mr.sharedMaterial = matHi; mr.enabled = false;
            log.Add("높은 품질 재질 " + matHi.name);
        }
        PrefabUtility.SaveAsPrefabAsset(pf, FbOut);
        Object.DestroyImmediate(pf);
        return string.Join(" / ", log) + " → " + FbOut;
    }

    static void FbAcc(int bi, float w, bool[] isHead, int[] armSide, ref float hw, ref Vector2 aw)
    {
        if (w <= 0f) return;
        if (isHead[bi]) hw += w;
        if (armSide[bi] == 1) aw.x += w; else if (armSide[bi] == 2) aw.y += w;
    }

    // src에서 tris가 쓰는 꼭짓점만 모은 스킨 메시 (가중치·바인드 포즈·UV·법선·탄젠트 그대로)
    static Mesh FbSubMesh(Mesh src, List<int> tris, string name)
    {
        var map = new Dictionary<int, int>();
        var sv = src.vertices; var sn = src.normals; var st = src.tangents; var su = src.uv; var sw = src.boneWeights;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t4 = new List<Vector4>(); var u = new List<Vector2>(); var w = new List<BoneWeight>();
        var outT = new int[tris.Count];
        for (int i = 0; i < tris.Count; i++)
        {
            int o = tris[i];
            if (!map.TryGetValue(o, out int k))
            {
                k = v.Count; map[o] = k;
                v.Add(sv[o]); n.Add(sn[o]); if (st.Length == sv.Length) t4.Add(st[o]); u.Add(su[o]); w.Add(sw[o]);
            }
            outT[i] = k;
        }
        var m = new Mesh { name = name };
        m.indexFormat = v.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        m.SetVertices(v); m.SetNormals(n); if (t4.Count == v.Count) m.SetTangents(t4); m.SetUVs(0, u);
        m.boneWeights = w.ToArray(); m.bindposes = src.bindposes;
        m.SetTriangles(outT, 0);
        m.RecalculateBounds();
        return m;
    }
}
