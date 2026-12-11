using System.Collections.Generic;
using UnityEngine;

// 도입 컷씬 3번 장면의 등에 멘 가방 (2026-12-11, 사용자 "컷씬 가방과 가방 끈이 이상합니다").
// 예전 가방(CutsceneActor.SetBackpack의 상자 셋 + 짧은 상자 조각을 이은 어깨끈)은 몸통 관절 하나에 굳게 붙어 있어
// 끈이 가슴 앞에 떠 있는 판자처럼 보이고, 어깨를 넘지 않고 쇄골 앞에서 끊기고, 아래 끝은 배 앞에서 허공에 끝났다. 가슴 띠는 가슴 속에 묻혀 안 보였고 가방은 등에서 떨어져 떠 있었다.
// 지금:
//  - 가방 몸: 아이템 '일반 가방' Tripo 모델(Resources/Items/backpack, 품질별 판)을 그대로 다시 쓴다. 모델의 등판 쪽 어깨끈(바닥에 둘 때 등판 뒤로 휘어 나온 고리)은
//    메는 사람의 등 속으로 들어가므로 그 삼각형만 뺀 사본 메시를 쓴다 (원본 에셋은 그대로).
//    등판이 등 겉면(바인드 자세에서 잰 가장 뒤)에서 4 mm 떨어지게 가슴·윗가슴 뼈의 가운데 자세로 매 프레임 놓는다 (몸 숙임·비틀림을 따라간다). 걸음 출렁임(Bounce)은 가방 위 축으로.
//  - 어깨끈: 플레이어 모델 메시(지금 그려지는 품질 판, 읽을 수 없으면 읽을 수 있는 가장 높은 판 = q3)의 실제 겉면을 바인드 자세에서 재어 길을 정한다:
//    가방 윗모서리 → 어깨 뒤 → 어깨 위(쇄골과 목 사이) → 가슴 앞 → 겨드랑이 아래 갈비 옆을 돌아 → 가방 아래 옆모서리.
//    겉면 점은 둘레 꼭짓점의 뼈 무게를 그대로 써서(메시와 같은 선형 스키닝) 매 프레임 움직이므로 어깨·가슴이 움직이면 끈도 겉면을 따라간다.
//    어깨·가슴 부분은 도톰한 띠(폭 5 cm, 두께 1 cm), 갈비 옆부터는 얇은 웨빙(폭 2.6 cm). 끈 안쪽 면이 겉면에서 약 1 cm 뜬다.
//  - 가슴 띠와 버클: 두 어깨끈을 가슴 높이에서 잇는다 (같은 스키닝).
// SkinnedPlayerDriver(뼈를 움직이는 LateUpdate)보다 늦게 돈다 (실행 순서 1000)
[DefaultExecutionOrder(1000)]
public class CutsceneBackpack : MonoBehaviour
{
    public float Bounce; // 가방이 걸음에 맞춰 늦게 튀는 만큼 (m, 가방 위 축). CutsceneActor.UpdateBag이 준다

    const float Gap = 0.010f;          // 끈 안쪽 면과 몸 겉면 사이
    const float BagGap = 0.004f;       // 가방 등판과 등 겉면(가방이 닿는 넓이에서 가장 뒤로 나온 곳) 사이
    const float PadW = 0.05f, PadT = 0.011f, WebW = 0.026f, WebT = 0.0035f, ChestW = 0.02f, ChestT = 0.004f;
    const float BagScale = 1f, BagTopY = 1.49f; // 가방 크기 배율 (원래 높이 0.45 m), 가방 윗면 높이 (배우 발밑 기준, 바인드 자세)
    const int Ring = 12;

    struct SkinPt
    {
        public int b0, b1, b2, b3; public float w0, w1, w2, w3;
        public Vector3 l0, l1, l2, l3;
        public float bagW; public Vector3 bagLocal;
    }
    class Strip
    {
        public SkinPt[] center, inner; public float[] width, thick;
        public Mesh mesh; public Vector3[] verts; public Vector2[] uvs;
    }

    Transform[] bones;
    Matrix4x4[] K;          // 뼈마다: 모델 바인드 좌표 → 뼈 좌표 (bindpose × 메시→모델의 역)
    int chestI = -1, upperI = -1;
    Transform bag, buckle;
    readonly List<(int strip, int idx, Transform t)> locks = new List<(int, int, Transform)>(); // 어깨 띠 아래 끝 사다리 버클 (띠 → 웨빙 이음)
    Vector3 bagPosM;        // 가방 뿌리(바닥 가운데)의 모델 바인드 좌표
    Matrix4x4 bagWorld;
    readonly List<Strip> strips = new List<Strip>();
    Vector3[] wc = new Vector3[64], wi = new Vector3[64];
    int buckleStrip = -1, buckleIdx;

    // 몸 메시 (바인드, 모델 좌표 m)와 뼈 무게. 읽을 수 없으면 false (부르는 쪽이 예전 가방을 만든다)
    Vector3[] P, N; BoneWeight[] W;
    bool[] skinBone; // 끈 점 무게에 쓸 뼈 (팔·손·다리·머리 뼈는 뺀다: 겨드랑이 둘레 꼭짓점의 위팔 무게를 따라가면 팔을 저을 때 끈이 같이 끌려 V자로 꺾였다)

    static readonly Dictionary<Mesh, Mesh> cropped = new Dictionary<Mesh, Mesh>();

    public static CutsceneBackpack Create(CharacterRig rig, Transform parent)
    {
        if (rig == null || rig.Model == null) return null;
        // 겉면을 재는 몸 메시: 지금 그려지는 품질 판(읽을 수 있으면), 아니면 읽을 수 있는 판 가운데 가장 높은 판.
        // (12-11 검수: q1(2만 꼭짓점)으로 재면 그려지는 q3(18만)의 옷 주름이 끈 속으로 최대 1 cm 솟았다.
        //  기본 설정 '높음'(DetailQ 2)에서 그려지는 q2 메시는 읽을 수 없어(리깅 FBX에서 복사) 예전에는 q1로 쟀다 → q3로 잰다.
        //  q2는 q3를 줄인 판이라 겉면이 거의 같고, 판마다 바인드 자세는 같다 (CharacterModels.Player.cs))
        SkinnedMeshRenderer smr = null, best = null; int bestQ = -1;
        foreach (var r in rig.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.sharedMesh == null || !r.sharedMesh.isReadable || !r.name.StartsWith("Body_q")) continue;
            int q = r.name[r.name.Length - 1] - '0';
            if (q > bestQ) { bestQ = q; best = r; }
            if (r.enabled && r.gameObject.activeInHierarchy) smr = r;
        }
        if (smr == null) smr = best;
        if (smr == null) return null;
        var prefab = ItemVisuals.TripoPrefab("backpack");
        if (prefab == null) return null;
        var go = new GameObject("Backpack");
        go.transform.SetParent(parent, false);
        var bp = go.AddComponent<CutsceneBackpack>();
        if (!bp.Init(rig, smr)) { Destroy(go); return null; }
        return bp;
    }

    bool Init(CharacterRig rig, SkinnedMeshRenderer smr)
    {
        var mesh = smr.sharedMesh;
        bones = smr.bones;
        var bind = mesh.bindposes;
        var m = rig.Model.worldToLocalMatrix * smr.transform.localToWorldMatrix; // 메시 → 모델 (바인드)
        var mInv = m.inverse;
        K = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            K[i] = bind[i] * mInv;
            if (bones[i] == null) continue;
            if (bones[i].name == "Chest") chestI = i;
            if (bones[i].name == "UpperChest") upperI = i;
        }
        if (chestI < 0 || upperI < 0) return false;
        // 몸통 둘레 꼭짓점만 (팔은 T자세라 어깨 높이 바깥에 있다)
        var v = mesh.vertices; var bw = mesh.boneWeights; var vn = mesh.normals;
        if (bw == null || bw.Length != v.Length || vn == null || vn.Length != v.Length) return false;
        var pl = new List<Vector3>(); var nl = new List<Vector3>(); var wl = new List<BoneWeight>();
        skinBone = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            string bn = bones[i].name;
            skinBone[i] = !(bn.Contains("Arm") || bn.Contains("Hand") || bn.Contains("Thumb") || bn.Contains("Index") || bn.Contains("Middle") || bn.Contains("Ring") || bn.Contains("Pinky")
                || bn.Contains("Leg") || bn.Contains("Foot") || bn.Contains("Toes") || bn.Contains("Head") || bn.Contains("Eye") || bn.Contains("Jaw"));
        }
        var headBone = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++) headBone[i] = bones[i] != null && (bones[i].name == "Head" || bones[i].name == "Neck" || bones[i].name.Contains("Eye") || bones[i].name.Contains("Jaw"));
        for (int i = 0; i < v.Length; i++)
        {
            var q = m.MultiplyPoint3x4(v[i]);
            if (q.y < 0.85f || q.y > 1.6f || Mathf.Abs(q.x) > 0.34f) continue;
            // 머리·목 꼭짓점은 뺀다 (어깨 위로 쏜 줄이 귀·머리카락에 걸려 끈이 머리 옆으로 솟았다)
            var b0 = bw[i];
            float hw = (headBone[b0.boneIndex0] ? b0.weight0 : 0f) + (headBone[b0.boneIndex1] ? b0.weight1 : 0f) + (headBone[b0.boneIndex2] ? b0.weight2 : 0f) + (headBone[b0.boneIndex3] ? b0.weight3 : 0f);
            if (hw > 0.5f) continue;
            pl.Add(q); nl.Add(m.MultiplyVector(vn[i]).normalized); wl.Add(bw[i]);
        }
        P = pl.ToArray(); N = nl.ToArray(); W = wl.ToArray();

        // 가방 몸: Tripo 모델 (어깨끈 고리를 뺀 사본 메시)
        bag = new GameObject("Bag").transform;
        bag.SetParent(transform, false);
        ItemVisuals.TripoBuild("backpack", bag, ItemUse.World);
        float panelZ = float.MinValue, bagH = 0.45f;
        foreach (var mf in bag.GetComponentsInChildren<MeshFilter>(true))
        {
            var toBag = bag.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            mf.sharedMesh = Crop(mf.sharedMesh, toBag, 0.093f);
            foreach (var p in mf.sharedMesh.vertices) { var q = toBag.MultiplyPoint3x4(p); if (q.z <= 0.093f) panelZ = Mathf.Max(panelZ, q.z); }
        }
        if (panelZ == float.MinValue) panelZ = 0.088f;
        foreach (var r in bag.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        bag.localScale = Vector3.one * BagScale;
        float bagBottom = BagTopY - bagH * BagScale;
        // 등 겉면: 가방이 닿는 넓이(가로 ±0.15, 가방 높이)에서 가장 뒤로 나온 곳
        float backZ = 0f;
        foreach (var q in P) if (Mathf.Abs(q.x) < 0.15f && q.y > bagBottom && q.y < BagTopY && q.z < backZ) backZ = q.z;
        // 가방 등판은 등에 거의 닿게 (BagGap). 12-11 검수: 끈과 같은 1 cm로 두면 달리는 동안 등과 등판 사이가 1.2~2.3 cm 떠 보였다
        bagPosM = new Vector3(0f, bagBottom, backZ - BagGap - panelZ * BagScale);
        float pz = backZ - Gap; // 가방 등판 z (모델)

        var strapMat = ProcTex.Get(ProcTex.Kind.Cloth, new Color(0.19f, 0.2f, 0.15f), 96, 0, 0.45f);
        var webMat = ProcTex.Get(ProcTex.Kind.Cloth, new Color(0.11f, 0.11f, 0.095f), 97, 0, 0.35f);
        int[] frontChest = new int[2];
        SkinPt[] chestEnds = new SkinPt[2];
        Vector3[] chestEndPos = new Vector3[2];
        for (int si = 0; si < 2; si++)
        {
            float sg = si == 0 ? -1f : 1f;
            var c = new List<Vector3>(); var n = new List<Vector3>(); var wd = new List<float>(); var th = new List<float>(); var bagW = new List<float>();
            // 가방 윗모서리 안 (등판 가까이)
            c.Add(new Vector3(sg * 0.095f, BagTopY - 0.03f, pz - 0.035f)); n.Add(Vector3.back); wd.Add(PadW * 0.85f); th.Add(PadT); bagW.Add(1f);
            // 어깨 넘기: 가슴 높이 가운데에서 위 축을 돌려 쏜다 (θ 0 = 위, +90 = 앞, -90 = 뒤)
            var A = new List<Vector3>(); var An = new List<Vector3>();
            for (float th0 = -32f; th0 <= 140.1f; th0 += 6f)
            {
                float drift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(55f, 140f, th0));
                var o = new Vector3(sg * (0.108f + 0.036f * drift), 1.30f, -0.03f);
                var d = new Vector3(0f, Mathf.Cos(th0 * Mathf.Deg2Rad), Mathf.Sin(th0 * Mathf.Deg2Rad));
                float t = Hit(o, d, 0.013f);
                if (t < 0f) continue;
                A.Add(o + d * t); An.Add(d);
            }
            Dilate(A, An);
            for (int i = 0; i < A.Count; i++)
            {
                c.Add(A[i]); n.Add(An[i]);
                float tEnd = Mathf.InverseLerp(A.Count - 4, A.Count - 1, i);
                wd.Add(Mathf.Lerp(PadW, PadW * 0.8f, tEnd)); th.Add(Mathf.Lerp(PadT, PadT * 0.7f, tEnd)); bagW.Add(0f);
            }
            // 가슴 띠 자리: 앞 겉면에서 높이 1.32에 가장 가까운 점
            int best = 0; float bd = 9f;
            for (int i = 0; i < c.Count; i++) if (n[i].z > 0.3f && Mathf.Abs(c[i].y - 1.32f) < bd) { bd = Mathf.Abs(c[i].y - 1.32f); best = i; }
            frontChest[si] = best;
            // 웨빙: 끈 아래 끝에서 갈비 옆을 돌아 가방 아래 옆모서리로 (가로로 돌려 쏜다, φ 0 = 앞, 90 = 옆)
            var F = A[A.Count - 1];
            float phi0 = Mathf.Atan2(Mathf.Abs(F.x), F.z + 0.02f) * Mathf.Rad2Deg;
            var B = new List<Vector3>(); var Bn = new List<Vector3>();
            for (int k = 1; k <= 9; k++)
            {
                float u = k / 9f;
                float phi = Mathf.Lerp(phi0, 128f, u);
                float y = Mathf.Lerp(F.y - 0.01f, bagBottom + 0.055f, u * u * (3f - 2f * u));
                var o = new Vector3(0f, y, -0.02f);
                var d = new Vector3(sg * Mathf.Sin(phi * Mathf.Deg2Rad), 0f, Mathf.Cos(phi * Mathf.Deg2Rad));
                float t = Hit(o, d, 0.012f);
                if (t < 0f) continue;
                B.Add(o + d * t); Bn.Add(d);
            }
            Dilate(B, Bn);
            for (int i = 0; i < B.Count; i++) { c.Add(B[i]); n.Add(Bn[i]); float tw = Mathf.InverseLerp(0, 2, i); wd.Add(Mathf.Lerp(PadW * 0.6f, WebW, tw)); th.Add(Mathf.Lerp(PadT * 0.5f, WebT, tw)); bagW.Add(0f); }
            // 가방 아래 옆모서리 안
            c.Add(new Vector3(sg * 0.15f, bagBottom + 0.04f, pz - 0.03f)); n.Add(new Vector3(sg, 0f, 0f)); wd.Add(WebW); th.Add(WebT); bagW.Add(1f);
            var s = MakeStrip(c, n, wd, th, bagW, si == 0 ? "StrapL" : "StrapR", strapMat, webMat, A.Count + 1);
            // 도톰한 띠가 끝나고 웨빙이 시작하는 자리에 작은 사다리 버클 (진짜 배낭의 길이 조절 고리. 띠 끝이 뭉툭하게 꺾여 보이던 이음을 가린다)
            var lk = new GameObject("LadderLock" + (si == 0 ? "L" : "R")).transform;
            lk.SetParent(transform, false);
            lk.gameObject.AddComponent<MeshFilter>().sharedMesh = ProcMesh.Box("cs_bp_ladder", 0.026f, 0.036f, 0.006f, 3);
            lk.gameObject.AddComponent<MeshRenderer>().sharedMaterial = ProcTex.Plain(new Color(0.07f, 0.07f, 0.07f), 0.45f);
            locks.Add((strips.Count - 1, A.Count + 1, lk));
            chestEnds[si] = s.center[frontChest[si]];
            chestEndPos[si] = c[frontChest[si]] + n[frontChest[si]] * (th[frontChest[si]] * 0.5f);
        }
        // 가슴 띠: 두 어깨끈 사이 (어깨끈 겉면 높이에서 시작해 가운데로)
        {
            var c = new List<Vector3>(); var n = new List<Vector3>(); var wd = new List<float>(); var th = new List<float>(); var bagW = new List<float>();
            var a = chestEndPos[0]; var b = chestEndPos[1];
            for (int k = 0; k <= 10; k++)
            {
                var g = Vector3.Lerp(a, b, k / 10f);
                var o = new Vector3(g.x, g.y, 0f);
                float t = Hit(o, Vector3.forward, 0.01f);
                float z = Mathf.Max(g.z, (t < 0f ? g.z : t) + Gap + ChestT * 0.5f);
                c.Add(new Vector3(g.x, g.y, z)); n.Add(Vector3.forward); wd.Add(ChestW); th.Add(ChestT); bagW.Add(0f);
            }
            MakeStrip(c, n, wd, th, bagW, "ChestStrap", webMat, webMat, 99, false);
            buckleStrip = strips.Count - 1; buckleIdx = 5;
            buckle = new GameObject("Buckle").transform;
            buckle.SetParent(transform, false);
            buckle.gameObject.AddComponent<MeshFilter>().sharedMesh = ProcMesh.Box("cs_bp_buckle", 0.04f, 0.026f, 0.01f, 3);
            buckle.gameObject.AddComponent<MeshRenderer>().sharedMaterial = ProcTex.Plain(new Color(0.07f, 0.07f, 0.07f), 0.45f);
        }
        P = null; N = null; W = null; // 다 썼다
        LateUpdate();
        return true;
    }

    // 점 구름 쏘기: o에서 d 방향 반지름 rad 원통 안의 꼭짓점 가운데 가장 멀리 나간 거리 (없으면 -1)
    float Hit(Vector3 o, Vector3 d, float rad)
    {
        float best = -1f, r2 = rad * rad;
        for (int i = 0; i < P.Length; i++)
        {
            var e = P[i] - o;
            float t = Vector3.Dot(e, d);
            if (t <= 0f) continue;
            if ((e - d * t).sqrMagnitude > r2) continue;
            if (t > best) best = t;
        }
        return best;
    }

    int Nearest(Vector3 q)
    {
        int bi = -1; float bd = float.MaxValue;
        for (int i = 0; i < P.Length; i++) { float d = (P[i] - q).sqrMagnitude; if (d < bd) { bd = d; bi = i; } }
        return bd < 0.05f * 0.05f ? bi : -1;
    }

    // 겉면 점들을 바깥으로 고른다: 옆 점 둘까지의 가장 바깥(옷 주름 오목한 곳에 끈이 빠지지 않게)을 쓰고 한 번 부드럽게
    static void Dilate(List<Vector3> pts, List<Vector3> dirs)
    {
        int n = pts.Count;
        if (n < 3) return;
        // 각 점의 방향 성분(바깥 거리)을 키운다: 이웃 점을 자기 방향에 투영한 값의 최대
        var outp = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float extra = 0f;
            for (int j = Mathf.Max(0, i - 2); j <= Mathf.Min(n - 1, i + 2); j++)
                extra = Mathf.Max(extra, Vector3.Dot(pts[j] - pts[i], dirs[i]));
            outp[i] = pts[i] + dirs[i] * extra;
        }
        for (int i = 0; i < n; i++)
        {
            var a = outp[Mathf.Max(0, i - 1)]; var b = outp[Mathf.Min(n - 1, i + 1)];
            var avg = (a + outp[i] * 2f + b) * 0.25f;
            // 부드럽게 한 뒤에도 원래보다 안으로 들어가지 않게
            float inward = Vector3.Dot(outp[i] - avg, dirs[i]);
            pts[i] = inward > 0f ? avg + dirs[i] * inward : avg;
        }
    }

    // 모델 좌표 점 → 뼈 무게 점 (가까운 꼭짓점 여섯의 무게를 거리로 섞어 큰 넷)
    SkinPt Skin(Vector3 q, float bagW)
    {
        var sp = new SkinPt { bagW = bagW, bagLocal = q - bagPosM };
        if (bagW >= 1f) return sp;
        const int N = 6;
        var idx = new int[N]; var dist = new float[N];
        for (int k = 0; k < N; k++) { idx[k] = -1; dist[k] = float.MaxValue; }
        for (int i = 0; i < P.Length; i++)
        {
            float d = (P[i] - q).sqrMagnitude;
            if (d >= dist[N - 1]) continue;
            int k = N - 1;
            while (k > 0 && dist[k - 1] > d) { dist[k] = dist[k - 1]; idx[k] = idx[k - 1]; k--; }
            dist[k] = d; idx[k] = i;
        }
        var acc = new Dictionary<int, float>();
        float tot = 0f;
        for (int k = 0; k < N; k++)
        {
            if (idx[k] < 0) continue;
            float wk = 1f / (Mathf.Sqrt(dist[k]) + 0.004f);
            var bw = W[idx[k]];
            void A(int b, float w) { if (w <= 0f || !skinBone[b]) return; acc[b] = (acc.TryGetValue(b, out var x) ? x : 0f) + w * wk; }
            A(bw.boneIndex0, bw.weight0); A(bw.boneIndex1, bw.weight1); A(bw.boneIndex2, bw.weight2); A(bw.boneIndex3, bw.weight3);
            tot += wk;
        }
        if (acc.Count == 0) acc[chestI] = 1f; // 둘레가 모두 팔 꼭짓점이면 가슴 뼈에 붙인다
        var list = new List<KeyValuePair<int, float>>(acc);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        float sum = 0f;
        for (int k = 0; k < Mathf.Min(4, list.Count); k++) sum += list[k].Value;
        int[] bi = new int[4]; float[] ww = new float[4]; Vector3[] ll = new Vector3[4];
        for (int k = 0; k < 4; k++)
        {
            if (k < list.Count && sum > 0f) { bi[k] = list[k].Key; ww[k] = list[k].Value / sum; ll[k] = K[bi[k]].MultiplyPoint3x4(q); }
        }
        sp.b0 = bi[0]; sp.b1 = bi[1]; sp.b2 = bi[2]; sp.b3 = bi[3];
        sp.w0 = ww[0]; sp.w1 = ww[1]; sp.w2 = ww[2]; sp.w3 = ww[3];
        sp.l0 = ll[0]; sp.l1 = ll[1]; sp.l2 = ll[2]; sp.l3 = ll[3];
        return sp;
    }

    // c: 끈 가운데선 위의 겉면 점 (모델 좌표), n: 바깥 방향. 가운데는 겉면에서 Gap + 두께/2 바깥
    Strip MakeStrip(List<Vector3> c, List<Vector3> n, List<float> wd, List<float> th, List<float> bagW, string name, Material pad, Material web, int webFrom, bool onSurface = true)
    {
        int cnt = c.Count;
        var s = new Strip { center = new SkinPt[cnt], inner = new SkinPt[cnt], width = wd.ToArray(), thick = th.ToArray() };
        for (int i = 0; i < cnt; i++)
        {
            var nn = n[i].normalized;
            var q = onSurface && bagW[i] < 1f ? c[i] + nn * (Gap + th[i] * 0.5f) : c[i];
            if (bagW[i] < 1f)
            {
                // 바인드 자세에서 끈 가운데와 두 가장자리가 몸 겉면(가장 가까운 꼭짓점의 면 방향)에서 떠 있는지 재어, 모자라면 바깥으로 민다
                // (12-11 검수: 띠 → 웨빙 이음 자리가 갈비 옆 겉면 속으로 최대 2 cm 들어가 있었다. 겉면을 쏜 방향(가로)과 실제 겉면 방향이 달라서)
                var t = c[Mathf.Min(cnt - 1, i + 1)] - c[Mathf.Max(0, i - 1)];
                var side = Vector3.Cross(nn, t).normalized * (wd[i] * 0.5f);
                float push = 0f;
                for (int e = -1; e <= 1; e++)
                {
                    var pt = q + side * e;
                    int vi = Nearest(pt);
                    if (vi < 0) continue;
                    float need = (e == 0 ? Gap : Gap * 0.6f) + th[i] * 0.5f;
                    push = Mathf.Max(push, need - Vector3.Dot(pt - P[vi], N[vi]));
                }
                if (push > 0f) q += nn * push;
            }
            s.center[i] = Skin(q, bagW[i]);
            s.inner[i] = Skin(q - nn * 0.03f, bagW[i]);
        }
        s.mesh = new Mesh { name = "cs_bp_" + name };
        s.mesh.MarkDynamic();
        s.verts = new Vector3[cnt * (Ring + 1)];
        s.uvs = new Vector2[cnt * (Ring + 1)];
        // 두 재질: 도톰한 띠(webFrom 앞) / 웨빙
        var trisA = new List<int>(); var trisB = new List<int>();
        for (int i = 0; i < cnt - 1; i++)
            for (int k = 0; k < Ring; k++)
            {
                int a = i * (Ring + 1) + k, b = a + 1, cc = a + Ring + 2, d = a + Ring + 1;
                var t = i < webFrom ? trisA : trisB;
                t.Add(a); t.Add(b); t.Add(cc); t.Add(a); t.Add(cc); t.Add(d);
            }
        s.mesh.vertices = s.verts;
        s.mesh.subMeshCount = 2;
        s.mesh.SetTriangles(trisA, 0);
        s.mesh.SetTriangles(trisB, 1);
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[] { pad, web };
        strips.Add(s);
        return s;
    }

    Vector3 World(in SkinPt p)
    {
        Vector3 v = Vector3.zero;
        if (p.bagW < 1f)
        {
            if (p.w0 > 0f) v += bones[p.b0].localToWorldMatrix.MultiplyPoint3x4(p.l0) * p.w0;
            if (p.w1 > 0f) v += bones[p.b1].localToWorldMatrix.MultiplyPoint3x4(p.l1) * p.w1;
            if (p.w2 > 0f) v += bones[p.b2].localToWorldMatrix.MultiplyPoint3x4(p.l2) * p.w2;
            if (p.w3 > 0f) v += bones[p.b3].localToWorldMatrix.MultiplyPoint3x4(p.l3) * p.w3;
        }
        if (p.bagW > 0f) v = Vector3.Lerp(v, bagWorld.MultiplyPoint3x4(p.bagLocal), p.bagW);
        return v;
    }

    void LateUpdate()
    {
        if (bones == null || bones[chestI] == null || bones[upperI] == null) return;
        // 가방: 가슴·윗가슴 뼈 자세의 가운데 (모델 바인드 → 월드는 뼈 행렬 × K)
        var Wc = bones[chestI].localToWorldMatrix * K[chestI];
        var Wu = bones[upperI].localToWorldMatrix * K[upperI];
        var rot = Quaternion.Slerp(Wc.rotation, Wu.rotation, 0.5f);
        var pos = Vector3.Lerp(Wc.MultiplyPoint3x4(bagPosM), Wu.MultiplyPoint3x4(bagPosM), 0.5f) + rot * Vector3.up * Bounce;
        bag.SetPositionAndRotation(pos, rot);
        bagWorld = Matrix4x4.TRS(pos, rot, Vector3.one);
        var toLocal = transform.worldToLocalMatrix;
        for (int si = 0; si < strips.Count; si++)
        {
            var s = strips[si];
            int cnt = s.center.Length;
            if (wc.Length < cnt) { wc = new Vector3[cnt]; wi = new Vector3[cnt]; }
            for (int i = 0; i < cnt; i++) { wc[i] = World(s.center[i]); wi[i] = World(s.inner[i]); }
            float vAcc = 0f;
            for (int i = 0; i < cnt; i++)
            {
                var t = (wc[Mathf.Min(cnt - 1, i + 1)] - wc[Mathf.Max(0, i - 1)]).normalized;
                var nrm = Vector3.ProjectOnPlane(wc[i] - wi[i], t).normalized;
                var side = Vector3.Cross(nrm, t).normalized;
                if (i > 0) vAcc += (wc[i] - wc[i - 1]).magnitude;
                float hw = s.width[i] * 0.5f, ht = s.thick[i] * 0.5f;
                for (int k = 0; k <= Ring; k++)
                {
                    float a = Mathf.PI * 2f * k / Ring;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float px = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.3f), py = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 0.45f);
                    var w = wc[i] + side * (px * hw) + nrm * (py * ht);
                    s.verts[i * (Ring + 1) + k] = toLocal.MultiplyPoint3x4(w);
                    s.uvs[i * (Ring + 1) + k] = new Vector2(k / (float)Ring, vAcc * 4f);
                }
                if (si == buckleStrip && i == buckleIdx && buckle != null)
                    buckle.SetPositionAndRotation(wc[i] + nrm * (ht + 0.003f), Quaternion.LookRotation(nrm, Vector3.Cross(t, nrm)));
                foreach (var lk in locks)
                    if (lk.strip == si && lk.idx == i && lk.t != null)
                        lk.t.SetPositionAndRotation(wc[i] + nrm * (ht + 0.0025f), Quaternion.LookRotation(nrm, Vector3.Cross(t, nrm)));
            }
            s.mesh.vertices = s.verts;
            s.mesh.uv = s.uvs;
            s.mesh.RecalculateNormals();
            s.mesh.RecalculateBounds();
        }
    }

    // 끈 메시는 실행 중에 만든 것이라 가방과 함께 지운다 (Tripo 가방 사본 메시는 원본마다 하나를 계속 다시 쓴다)
    void OnDestroy()
    {
        foreach (var s in strips)
            if (s.mesh != null) { if (Application.isPlaying) Destroy(s.mesh); else DestroyImmediate(s.mesh); }
        strips.Clear();
    }

    // 등판 쪽(z > zMax, 가방 좌표)으로 나온 삼각형을 뺀 사본 (같은 원본은 한 번만)
    static Mesh Crop(Mesh src, Matrix4x4 toBag, float zMax)
    {
        if (src == null || !src.isReadable) return src;
        if (cropped.TryGetValue(src, out var done) && done != null) return done;
        var v = src.vertices;
        var keep = new bool[v.Length];
        for (int i = 0; i < v.Length; i++) keep[i] = toBag.MultiplyPoint3x4(v[i]).z <= zMax;
        var m = Instantiate(src);
        m.name = src.name + "_worn";
        for (int sm = 0; sm < src.subMeshCount; sm++)
        {
            var t = src.GetTriangles(sm);
            var o = new List<int>(t.Length);
            for (int i = 0; i < t.Length; i += 3)
                if (keep[t[i]] && keep[t[i + 1]] && keep[t[i + 2]]) { o.Add(t[i]); o.Add(t[i + 1]); o.Add(t[i + 2]); }
            m.SetTriangles(o, sm);
        }
        cropped[src] = m;
        return m;
    }
}
