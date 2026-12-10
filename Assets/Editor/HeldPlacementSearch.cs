using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 손에 든 자리 탐색·측정 (2026-12-10 손 뚫림 재설계, 계획: Docs/맵모델링_미리보기/23_아이콘_풍화_통일/새모델8종/손_정정/13_뚫림패치_1210/새설계_계획.md 1-9·4절).
// 편집기 전용 (빌드에 들어가지 않는다). 편집 모드 미리보기 씬에서 실제 길(SetHeld → Attach → NudgeGrip → SeatOnPalm → ComputeGrip → PoseRight → PlaceArm → BakeMesh)을 돌려 잰다.
//  - 뚫림: 손 꼭짓점마다 가장 가까운 아이템 삼각형(2 cm 안)의 법선으로 부호 있는 깊이를 잰다 (pose_audit/tool/pierce.cs.txt와 같은 식, + = 물건 안). 2 mm 넘게 들어가면 뚫림.
//    '자리 몫' = 팔뚝·손바닥·손등·엄지 뿌리, 시작 자세부터 안이던 손가락, 최대까지 감긴 손가락. '닿음 몫' = 겉면에 닿아 멈춘 손가락.
//  - 쥠 지표 G1~G6 (계획 4절): G1 굽힘, G2 감쌈, G3 닿음, G4 손잡이 자리·주먹 거리, G5 엄지~새끼 끝, G6 매단 물건 세로 오차. 매단 물건은 손목 꺾임·팔 길이·소매가 화면을 덮는 넓이도.
//  - 상태 (리플렉션): 0 쉬기, 1 달리기 pump +1, 2 pump −1, 3 바꿔 든 뒤 흔들림 정점 (swapAge 0.147 s), 4 벽 앞 (wallR 1).
//  - 탐색: 물건 자리(GripShift·GripTwist·Slide)는 0에서 시작하는 Hooke-Jeeves, 경첩(HangHinge)은 2.5° 격자 뒤 0.5°로 다듬기. 낮음(DetailQ 1)·높음(3) 판 둘 다.
// MCP execute_code에서 짧게 나눠 부른다: Measure(아이디들, ...), SearchStart(id) → SearchStep(초) 여러 번 → SearchReport(). 세부 묘사 품질(GameSettings.DetailQ)은 부르는 동안만 바꾸고 되돌린다
public static class HeldPlacementSearch
{
    const string MenuRoot = "Tools/핵폭발 생존/";
    public static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/맵모델링_미리보기/23_아이콘_풍화_통일/새모델8종/손_정정/14_뚫림재설계")).Replace('\\', '/');
    public static readonly string[] AllIds =
    {
        "alloy_armor", "alloy_bat", "alloy_plate", "backpack", "band_strong", "bandage", "baseball_bat", "battery", "canned_food", "circuit_board", "cloth", "cooked_meat",
        "copper_wire", "dagger", "flashlight", "flint_lighter", "fuel", "furnace", "grip_cloth", "grip_leather", "hammer", "head_nails", "head_plate", "hot_pack", "iron_armor",
        "iron_ingot", "large_backpack", "leather", "leather_armor", "medkit", "metal", "motor", "navigation", "old_backpack", "pouch_leather", "raw_meat", "rope", "rubber",
        "screw", "semiconductor", "slingshot", "spiked_bat", "stick", "stone", "stone_pouch", "water", "wheel", "winter_coat", "engine",
    };
    public static readonly string[] StateNames = { "쉬기", "pump+1", "pump-1", "흔들림", "벽앞" };
    public static readonly int[] Levels = { 1, 3 }; // 낮음 판(5,147 꼭짓점), 높음 판
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ---------- 메뉴 ----------

    [MenuItem(MenuRoot + "손 자리 보정 켜기·끄기")]
    static void TogglePlacementFix()
    {
        PlayerHands.PlacementFix = !PlayerHands.PlacementFix;
        Debug.Log("손 자리 보정 (PlayerHands.PlacementFix): " + (PlayerHands.PlacementFix ? "켬" : "끔 (0.8.0 식)"));
    }

    [MenuItem(MenuRoot + "손 자리 보정 켜기·끄기", true)]
    static bool TogglePlacementFixCheck()
    {
        Menu.SetChecked(MenuRoot + "손 자리 보정 켜기·끄기", PlayerHands.PlacementFix);
        return true;
    }

    // 49종 전부를 지금 행 값으로 잰 쥠 지표·뚫림 보고를 14_뚫림재설계/쥠측정_메뉴.txt에 쓴다 (몇 분 걸린다)
    [MenuItem(MenuRoot + "손에 든 자리 탐색")]
    static void MenuMeasureAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("플레이 중에는 재지 않는다"); return; }
        var text = Measure(string.Join(";", AllIds), "", true);
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(OutDir + "/쥠측정_메뉴.txt", text, new UTF8Encoding(false));
        Debug.Log("손에 든 자리 측정 → " + OutDir + "/쥠측정_메뉴.txt");
    }

    // ---------- 리플렉션 ----------

    const BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static FieldInfo Fld(Type t, string n)
    {
        var f = t.GetField(n, BF);
        if (f == null) throw new MissingFieldException(t.Name, n);
        return f;
    }
    static readonly Type PH = typeof(PlayerHands);
    static readonly FieldInfo fHeldId = Fld(PH, "heldId"), fHeldSpec = Fld(PH, "heldSpec"), fGripPose = Fld(PH, "gripPose"), fFingers = Fld(PH, "fingers"),
        fRun = Fld(PH, "run"), fPump = Fld(PH, "pump"), fSwapAge = Fld(PH, "swapAge"), fSwapDepth = Fld(PH, "swapDepth"), fSwapOut = Fld(PH, "swapOut"),
        fSwapDir = Fld(PH, "swapDir"), fLower = Fld(PH, "lower"), fWallR = Fld(PH, "wallR"), fArmSkin = Fld(typeof(HandRig), "armSkin"), fLengths = Fld(typeof(HandRig), "lengths");
    static readonly MethodInfo mPoseRight = PH.GetMethod("PoseRight", BF), mEdgePose = PH.GetMethod("EdgePose", BF);
    static float[] StaticArr(string n) => (float[])Fld(PH, n).GetValue(null);

    // ---------- 바꿀 값 ----------

    // 행에 넣을 값 (Shift m, Twist 도, Hinge 도는 그대로 넣는 값, Slide는 지금 행 Slide에 더하는 m)
    public struct Par
    {
        public Vector3 Shift, Twist;
        public float Hinge, Slide;
        public float this[int i]
        {
            get => i < 3 ? Shift[i] : i < 6 ? Twist[i - 3] : i == 6 ? Slide : Hinge;
            set { if (i < 3) Shift[i] = value; else if (i < 6) Twist[i - 3] = value; else if (i == 6) Slide = value; else Hinge = value; }
        }
        public string Key => string.Format(Inv, "{0:0.0000},{1:0.0000},{2:0.0000},{3:0.00},{4:0.00},{5:0.00},{6:0.0000},{7:0.00}", Shift.x, Shift.y, Shift.z, Twist.x, Twist.y, Twist.z, Slide, Hinge);
        public bool IsZero => Shift == Vector3.zero && Twist == Vector3.zero && Hinge == 0 && Slide == 0;
        public override string ToString() => string.Format(Inv, "shift({0:0.0},{1:0.0},{2:0.0})mm twist({3:0.0},{4:0.0},{5:0.0})° slide {6:0.0}mm hinge {7:0.0}°",
            Shift.x * 1000, Shift.y * 1000, Shift.z * 1000, Twist.x, Twist.y, Twist.z, Slide * 1000, Hinge);

        // "shift=x,y,z|twist=x,y,z|hinge=a|slide=s" (m·도)
        public static Par Parse(string text)
        {
            var p = new Par();
            if (string.IsNullOrEmpty(text)) return p;
            foreach (var part in text.Split('|'))
            {
                var kv = part.Split('='); if (kv.Length != 2) continue;
                string k = kv[0].Trim(), v = kv[1].Trim();
                if (k == "shift") p.Shift = V3(v); else if (k == "twist") p.Twist = V3(v);
                else if (k == "hinge") p.Hinge = float.Parse(v, Inv); else if (k == "slide") p.Slide = float.Parse(v, Inv);
            }
            return p;
        }
        static Vector3 V3(string v) { var a = v.Split(','); return new Vector3(float.Parse(a[0], Inv), float.Parse(a[1], Inv), float.Parse(a[2], Inv)); }
    }

    // ---------- 미리보기 씬 ----------

    sealed class Ctx : IDisposable
    {
        public Scene Scene;
        public GameObject Player;
        public Transform CamRoot;
        public PlayerHands Hands;
        readonly Func<string, GameObject> srcWas;
        readonly bool useWas;
        readonly int dqWas;

        public Ctx()
        {
            dqWas = GameSettings.DetailQ;
            srcWas = ItemVisuals.PrefabSource; useWas = ItemVisuals.UseTripoItems;
            Scene = EditorSceneManager.NewPreviewScene();
            ItemVisuals.UseTripoItems = true;
            var staging = typeof(GameSceneBuilder).GetMethod("ItStaging", BF);
            ItemVisuals.PrefabSource = id => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Items/" + id + ".prefab") ?? AssetDatabase.LoadAssetAtPath<GameObject>((string)staging.Invoke(null, new object[] { id }));
            Player = new GameObject("PlacementPlayer");
            SceneManager.MoveGameObjectToScene(Player, Scene);
            CamRoot = new GameObject("CameraRoot").transform; CamRoot.SetParent(Player.transform, false); CamRoot.localPosition = new Vector3(0, 1.6f, 0);
            Hands = Player.AddComponent<PlayerHands>();
            Hands.Init(CamRoot);
        }

        public void Dispose()
        {
            if (Player != null) UnityEngine.Object.DestroyImmediate(Player);
            ItemVisuals.PrefabSource = srcWas; ItemVisuals.UseTripoItems = useWas; ItemVisuals.ClearTripoCache();
            EditorSceneManager.ClosePreviewScene(Scene);
            GameSettings.DetailQ = dqWas;
        }
    }

    // ---------- 잰 값 ----------

    public class Meas
    {
        public int Level, State;
        public int N16, In16; public float Deep16;           // pierce.cs.txt와 같은 셈 (손목 16 cm, 2 mm 넘게)
        public int In30;                                     // 매단 물건: 소매 30 cm까지
        public int PlaceN, TouchN; public float PlaceSum, TouchSum, PlaceDeep, TouchDeep; // mm
        public Dictionary<string, int> Where = new Dictionary<string, int>();
        public float WristBend, Reach;
        // 쉬기 상태에서만
        public float Wrap = -1f;                             // G2
        public int Contacts = -1, ContactFingers = -1;       // G3
        public Vector3 GripLocal; public float FistDist;     // G4 (손 좌표 m)
        public float Span;                                   // G5 m
        public float Hang = -1f, HangRaw = -1f;              // G6 도
        public float Sleeve = -1f;                           // 소매·팔뚝이 화면을 덮는 몫 (0~1)
        public float ThumbPad = float.NaN;                   // 엄지 끝 마디의 겉면 밖 거리 (m, − = 안)
        public bool[] StartIn = new bool[5]; public float StartPen; // 시작 자세에서 겉면 1 mm 넘게 안인 손가락, 그 깊이 합 (mm)
        public bool ThumbIn;                                 // 엄지 꼭짓점이 2 mm 넘게 안
    }

    public class Res
    {
        public string Id; public Par P; public GripKind Grip; public bool Hung;
        public float[] Bend = new float[5];                  // G1 (뿌리+가운데+끝, 도)
        public bool[] AtMax = new bool[5];
        public List<Meas> M = new List<Meas>();
        public string Error;
        public Meas Get(int level, int state) { foreach (var m in M) if (m.Level == level && m.State == state) return m; return null; }
    }

    // ---------- 아이템 겉면 (손목 좌표 삼각형 격자) ----------

    sealed class TriGrid
    {
        // 격자는 손목 좌표(물건이 손목에 붙어 있어 상태가 바뀌어도 같다)로 고르고, 깊이는 pierce.cs.txt와 똑같이 월드 좌표로 셈한다 (같은 삼각형 순서, 같은 2 cm, 같은 반올림)
        const float Cell = 0.03f, Reach = 0.02f, Pad = 0.0205f;
        public readonly List<Vector3> A = new List<Vector3>(), B = new List<Vector3>(), C = new List<Vector3>(); // 손목 좌표
        readonly List<int> triMesh = new List<int>(), triA = new List<int>(), triB = new List<int>(), triC = new List<int>();
        readonly List<Transform> meshT = new List<Transform>(); readonly List<Vector3[]> meshV = new List<Vector3[]>(), meshW = new List<Vector3[]>();
        readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
        public int Count => A.Count;
        static long K(int x, int y, int z) => ((long)(x + 4096) << 26) | ((long)(y + 4096) << 13) | (long)(z + 4096);

        public TriGrid(Transform model, Transform wrist, float region)
        {
            var toWrist = wrist.worldToLocalMatrix;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(false))
            {
                var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled || mf.sharedMesh == null) continue;
                var v = mf.sharedMesh.vertices; var tri = mf.sharedMesh.triangles; var t = mf.transform; var wv = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) wv[i] = toWrist.MultiplyPoint3x4(t.TransformPoint(v[i]));
                int mi = meshT.Count; meshT.Add(t); meshV.Add(v); meshW.Add(new Vector3[v.Length]);
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 a = wv[tri[i]], b = wv[tri[i + 1]], c = wv[tri[i + 2]];
                    var mn = Vector3.Min(a, Vector3.Min(b, c)) - Vector3.one * Pad; var mx = Vector3.Max(a, Vector3.Max(b, c)) + Vector3.one * Pad;
                    if (mx.x < -region || mx.y < -region || mx.z < -region || mn.x > region || mn.y > region || mn.z > region) continue;
                    int id = A.Count; A.Add(a); B.Add(b); C.Add(c); triMesh.Add(mi); triA.Add(tri[i]); triB.Add(tri[i + 1]); triC.Add(tri[i + 2]);
                    int x0 = Mathf.FloorToInt(mn.x / Cell), y0 = Mathf.FloorToInt(mn.y / Cell), z0 = Mathf.FloorToInt(mn.z / Cell);
                    int x1 = Mathf.FloorToInt(mx.x / Cell), y1 = Mathf.FloorToInt(mx.y / Cell), z1 = Mathf.FloorToInt(mx.z / Cell);
                    for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++)
                    {
                        long k = K(x, y, z);
                        if (!cells.TryGetValue(k, out var list)) cells[k] = list = new List<int>();
                        list.Add(id);
                    }
                }
            }
        }

        // 지금 자세의 월드 꼭짓점 (pierce.cs.txt와 같은 t.TransformPoint). 손을 움직인 뒤 재기 전에 부른다
        public void Sync()
        {
            for (int m = 0; m < meshT.Count; m++) { var t = meshT[m]; var v = meshV[m]; var w = meshW[m]; for (int i = 0; i < v.Length; i++) w[i] = t.TransformPoint(v[i]); }
        }

        // 부호 있는 깊이 (m, + = 물건 안). local: 손목 좌표 (격자 칸 고르기), p: 같은 점의 월드 좌표. 2 cm 안에 삼각형이 없으면 false
        public bool Depth(Vector3 local, Vector3 p, out float depth)
        {
            depth = 0f;
            if (!cells.TryGetValue(K(Mathf.FloorToInt(local.x / Cell), Mathf.FloorToInt(local.y / Cell), Mathf.FloorToInt(local.z / Cell)), out var list)) return false;
            float best = Reach * Reach; int bi = -1; Vector3 bc = Vector3.zero, ba = Vector3.zero, bb = Vector3.zero, bcc = Vector3.zero;
            foreach (int i in list)
            {
                var w = meshW[triMesh[i]]; Vector3 a = w[triA[i]], b = w[triB[i]], c = w[triC[i]];
                var cp = Closest(p, a, b, c); float d = (p - cp).sqrMagnitude;
                if (d < best) { best = d; bi = i; bc = cp; ba = a; bb = b; bcc = c; }
            }
            if (bi < 0) return false;
            var n = Vector3.Cross(bb - ba, bcc - ba).normalized;
            depth = -Vector3.Dot(p - bc, n);
            return true;
        }

        static Vector3 Closest(Vector3 P, Vector3 A, Vector3 B, Vector3 C)
        {
            Vector3 ab = B - A, ac = C - A, ap = P - A; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return A;
            Vector3 bp = P - B; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0 && d4 <= d3) return B;
            float vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) return A + ab * (d1 / (d1 - d3));
            Vector3 cp = P - C; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0 && d5 <= d6) return C;
            float vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) return A + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4; if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return B + (C - B) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float den = 1f / (va + vb + vc); return A + ab * (vb * den) + ac * (vc * den);
        }
    }

    static readonly string[] FN = { "엄지", "검지", "중지", "약지", "새끼" }, JN = { "뿌리", "가운데", "끝" };
    static string BoneName(int b) => b == 0 ? "팔뚝" : b == 1 ? "손" : b >= 2 && b <= 16 ? FN[(b - 2) / 3] + JN[(b - 2) % 3] : "?";

    // ---------- 한 번 재기 ----------

    // id를 p 값으로 들려 levels × states를 잰다. 행 값은 잰 뒤 되돌린다
    public static Res Evaluate(string id, Par p, int[] levels, int[] states) { using (var ctx = new Ctx()) return Evaluate(ctx, id, p, levels, states); }

    static Res Evaluate(Ctx ctx, string id, Par p, int[] levels, int[] states)
    {
        var res = new Res { Id = id, P = p };
        var row = HeldItems.Get(id);
        Vector3 shift0 = row.GripShift, twist0 = row.GripTwist; float hinge0 = row.HangHinge, slide0 = row.Slide;
        try
        {
            row.GripShift = p.Shift; row.GripTwist = p.Twist; row.HangHinge = p.Hinge; row.Slide = slide0 + p.Slide;
            var hands = ctx.Hands;
            fHeldId.SetValue(hands, null);
            hands.Preview(id, 0, 1f, true);
            if ((string)fHeldId.GetValue(hands) != id) { res.Error = "손 또는 물건 없음 (Preview는 오른손 손전등을 빈손으로 바꾼다: pierce.cs.txt와 같다)"; return res; }
            var spec = (HeldSpec)fHeldSpec.GetValue(hands);
            var model = hands.HeldModel;
            var rig = hands.Right;
            var smr = (SkinnedMeshRenderer)fArmSkin.GetValue(rig);
            if (spec == null || model == null || smr == null) { res.Error = "손 또는 물건 없음"; return res; }
            res.Grip = spec.Grip;
            res.Hung = spec.Grip == GripKind.Hook && !spec.TwoHand;
            var grip = (float[])fGripPose.GetValue(hands);
            float[] max = spec.Grip == GripKind.Power || spec.Grip == GripKind.Hook ? StaticArr("PowerMax") : spec.Grip == GripKind.Edge
                ? (float[])mEdgePose.Invoke(null, new object[] { PlayerHands.EdgeThumbMax, PlayerHands.EdgeFingerMax }) : StaticArr("PalmMax");
            float[] start = spec.Grip == GripKind.Power || spec.Grip == GripKind.Hook ? (float[])StaticArr("PowerStart").Clone() : spec.Grip == GripKind.Edge
                ? (float[])mEdgePose.Invoke(null, new object[] { PlayerHands.EdgeThumbStart, PlayerHands.EdgeFingerStart }) : (float[])StaticArr("PalmStart").Clone();
            if (spec.ThumbStart != null) Array.Copy(spec.ThumbStart, start, Mathf.Min(4, spec.ThumbStart.Length));
            for (int f = 0; f < 5; f++)
            {
                res.Bend[f] = grip[f * 4 + 1] + grip[f * 4 + 2] + grip[f * 4 + 3];
                res.AtMax[f] = grip[f * 4 + 1] >= max[f * 4 + 1] - 0.05f && grip[f * 4 + 2] >= max[f * 4 + 2] - 0.05f && grip[f * 4 + 3] >= max[f * 4 + 3] - 0.05f;
            }
            float region = res.Hung ? 0.30f : 0.16f;
            var tris = new TriGrid(model, rig.Wrist, region + 0.03f);
            var lengths = (float[][])fLengths.GetValue(rig);
            int dqWas = GameSettings.DetailQ;
            try
            {
                foreach (int level in levels)
                {
                    GameSettings.DetailQ = level;
                    // 시작 자세 (계획 2절 a): 손가락이 처음부터 물건 안(1 mm 넘게)이면 '자리 몫'
                    var startIn = new bool[5]; float startPen = 0f;
                    SetState(hands, 0);
                    rig.Apply(start);
                    tris.Sync();
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    var bw = smr.sharedMesh.boneWeights;
                    {
                        var hv = baked.vertices; var m = smr.transform.localToWorldMatrix; var toW = rig.Wrist.worldToLocalMatrix;
                        for (int i = 0; i < hv.Length; i++)
                        {
                            int b = bw.Length == hv.Length ? bw[i].boneIndex0 : -1; if (b < 2 || b > 16) continue;
                            var wp = m.MultiplyPoint3x4(hv[i]); var lp = toW.MultiplyPoint3x4(wp);
                            if (tris.Depth(lp, wp, out float d) && d > 0.001f) { startIn[(b - 2) / 3] = true; startPen += (d - 0.001f) * 1000f; }
                        }
                    }
                    rig.Apply((float[])fFingers.GetValue(hands));
                    foreach (int st in states)
                    {
                        SetState(hands, st);
                        tris.Sync();
                        smr.BakeMesh(baked, true);
                        var ms = MeasureState(ctx, res, spec, model, rig, smr, baked, bw, tris, lengths, level, st, startIn, region);
                        ms.StartIn = startIn; ms.StartPen = startPen;
                        res.M.Add(ms);
                    }
                    UnityEngine.Object.DestroyImmediate(baked);
                }
            }
            finally { GameSettings.DetailQ = dqWas; }
            SetState(hands, 0);
        }
        catch (Exception e) { res.Error = e.GetType().Name + ": " + e.Message; }
        finally { row.GripShift = shift0; row.GripTwist = twist0; row.HangHinge = hinge0; row.Slide = slide0; }
        return res;
    }

    static void SetState(PlayerHands h, int state)
    {
        fRun.SetValue(h, state == 1 || state == 2 ? 1f : 0f);
        fPump.SetValue(h, state == 1 ? 1f : state == 2 ? -1f : 0f);
        fSwapOut.SetValue(h, false);
        fSwapDir.SetValue(h, 0f);
        fLower.SetValue(h, 0f);
        fSwapAge.SetValue(h, state == 3 ? 0.147f : 10f); // 흔들림 a·sin(2π·1.7·t)의 첫 정점
        fSwapDepth.SetValue(h, state == 3 ? 1f : 0f);
        fWallR.SetValue(h, state == 4 ? 1f : 0f);
        mPoseRight.Invoke(h, new object[] { 10f });
    }

    static Meas MeasureState(Ctx ctx, Res res, HeldSpec spec, Transform model, HandRig rig, SkinnedMeshRenderer smr, Mesh baked, BoneWeight[] bw, TriGrid tris,
        float[][] lengths, int level, int state, bool[] startIn, float region)
    {
        var ms = new Meas { Level = level, State = state };
        var hv = baked.vertices; var m = smr.transform.localToWorldMatrix; var wristT = rig.Wrist; var wrist = wristT.position; var toW = wristT.worldToLocalMatrix;
        bool rest = state == 0;
        var boneMin = new float[17]; for (int b = 0; b < 17; b++) boneMin[b] = float.PositiveInfinity;
        float palmMin = float.PositiveInfinity;
        var palmC = new Vector3(-rig.Side * (0.012f + rig.PalmGap), 0f, 0.05f);
        var bones = smr.bones;
        // G2 감쌈 준비 (Power·Hook): 손 좌표의 쥐는 자리·축
        Vector3 gp, ga = Vector3.zero; float gr = spec.Radius * spec.Scale;
        bool powerish = spec.Grip == GripKind.Power || spec.Grip == GripKind.Hook;
        if (powerish)
        {
            gp = toW.MultiplyPoint3x4(model.TransformPoint(spec.Point + spec.Axis.normalized * spec.Slide));
            ga = wristT.InverseTransformDirection(model.TransformDirection(spec.Axis)).normalized;
        }
        else
        {
            var bb = new Bounds(); bool first = true;
            for (int i = 0; i < tris.Count; i++) { if (first) { bb = new Bounds(tris.A[i], Vector3.zero); first = false; } bb.Encapsulate(tris.A[i]); }
            gp = bb.center;
        }
        var e1 = Vector3.Cross(ga, Mathf.Abs(ga.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var e2 = Vector3.Cross(ga, e1);
        var wrapBins = new bool[12];
        for (int i = 0; i < hv.Length; i++)
        {
            var w = m.MultiplyPoint3x4(hv[i]);
            float sq = (w - wrist).sqrMagnitude;
            if (sq >= region * region) continue;
            bool in16 = sq < 0.16f * 0.16f;
            int b = bw.Length == hv.Length ? bw[i].boneIndex0 : -1;
            var lp = toW.MultiplyPoint3x4(w);
            if (in16) ms.N16++;
            if (rest && powerish && b >= 1)
            {
                var d = lp - gp; float ax = Vector3.Dot(d, ga);
                if (Mathf.Abs(ax) <= 0.04f)
                {
                    var rad = d - ga * ax;
                    if (rad.magnitude <= gr + 0.01f)
                    {
                        float ang = Mathf.Atan2(Vector3.Dot(rad, e2), Vector3.Dot(rad, e1)) * Mathf.Rad2Deg; if (ang < 0) ang += 360f;
                        wrapBins[Mathf.Min(11, (int)(ang / 30f))] = true;
                    }
                }
            }
            if (!tris.Depth(lp, w, out float depth)) continue;
            if (rest && b >= 0 && b < 17) { boneMin[b] = Mathf.Min(boneMin[b], -depth); if (b == 1 && (lp - palmC).sqrMagnitude < 0.015f * 0.015f) palmMin = Mathf.Min(palmMin, -depth); }
            if (depth <= 0.002f) continue;
            if (in16) { ms.In16++; ms.Deep16 = Mathf.Max(ms.Deep16, depth); string tg = BoneName(b); ms.Where[tg] = (ms.Where.TryGetValue(tg, out int c) ? c : 0) + 1; }
            ms.In30++;
            if (!res.Hung && !in16) continue;
            int f = b >= 2 && b <= 16 ? (b - 2) / 3 : -1, j = b >= 2 && b <= 16 ? (b - 2) % 3 : -1;
            if (f == 0) ms.ThumbIn = true;
            bool place = f < 0 || (f == 0 && j == 0) || startIn[f] || res.AtMax[f];
            float mm = depth * 1000f;
            if (place) { ms.PlaceN++; ms.PlaceSum += mm; ms.PlaceDeep = Mathf.Max(ms.PlaceDeep, mm); }
            else { ms.TouchN++; ms.TouchSum += mm; ms.TouchDeep = Mathf.Max(ms.TouchDeep, mm); }
        }
        ms.WristBend = Quaternion.Angle(Quaternion.identity, wristT.localRotation);
        var hr = ctx.Hands.transform.Find("CameraRoot/Hands") ?? ctx.CamRoot;
        ms.Reach = (hr.InverseTransformPoint(wrist) - new Vector3(0.19f, -0.27f, -0.08f)).magnitude;
        if (!rest) return ms;
        // G2
        if (powerish) { int n = 0; foreach (var x in wrapBins) if (x) n++; ms.Wrap = n / 12f; }
        // G3: 15 마디 + 손바닥 가운데가 겉면 −2~+3 mm 안
        ms.Contacts = 0; ms.ContactFingers = 0;
        for (int f = 0; f < 5; f++)
        {
            bool any = false;
            for (int j = 0; j < 3; j++) { float d = boneMin[2 + f * 3 + j]; if (d >= -0.002f && d <= 0.003f) { ms.Contacts++; any = true; } }
            if (any) ms.ContactFingers++;
        }
        if (palmMin >= -0.002f && palmMin <= 0.003f) ms.Contacts++;
        ms.ThumbPad = boneMin[4];
        // G4: 쥐는 자리(손 좌표)와 주먹 가운데 (검지~새끼 가운데·끝 마디 뿌리)
        ms.GripLocal = gp;
        var fist = Vector3.zero;
        for (int f = 1; f < 5; f++) for (int j = 1; j < 3; j++) fist += toW.MultiplyPoint3x4(bones[2 + f * 3 + j].position);
        fist /= 8f;
        ms.FistDist = (fist - gp).magnitude;
        // G5: 엄지 끝 ~ 새끼 끝
        var thumbTip = toW.MultiplyPoint3x4(bones[2 + 0 * 3 + 2].TransformPoint(0, 0, lengths[0][2]));
        var pinkyTip = toW.MultiplyPoint3x4(bones[2 + 4 * 3 + 2].TransformPoint(0, 0, lengths[4][2]));
        ms.Span = (thumbTip - pinkyTip).magnitude;
        // G6: 매단 물건의 위(Second)가 화면 위(손잡이 축에 수직인 몫)와 이루는 각
        if (spec.Grip == GripKind.Hook)
        {
            var axisW = model.TransformDirection(spec.Axis).normalized;
            var upItem = model.TransformDirection(Vector3.ProjectOnPlane(spec.Second, spec.Axis)).normalized;
            var upScreen = Vector3.ProjectOnPlane(ctx.CamRoot.up, axisW).normalized;
            ms.Hang = Vector3.Angle(upItem, upScreen);
            ms.HangRaw = Vector3.Angle(upItem, ctx.CamRoot.up);
        }
        ms.Sleeve = SleeveCover(ctx.CamRoot, baked, smr, bw);
        return ms;
    }

    // 소매·팔뚝(뼈 0) 삼각형이 화면(세로 시야 60°, 16:9)을 덮는 몫: 96×54 칸의 가운데가 삼각형 안인 칸 수
    static float SleeveCover(Transform cam, Mesh baked, SkinnedMeshRenderer smr, BoneWeight[] bw)
    {
        const int GW = 96, GH = 54;
        var hv = baked.vertices; var tri = smr.sharedMesh.triangles; var m = smr.transform.localToWorldMatrix; var toCam = cam.worldToLocalMatrix;
        float ty = Mathf.Tan(30f * Mathf.Deg2Rad), tx = ty * 16f / 9f;
        var sp = new Vector2[hv.Length]; var ok = new bool[hv.Length];
        for (int i = 0; i < hv.Length; i++)
        {
            var c = toCam.MultiplyPoint3x4(m.MultiplyPoint3x4(hv[i]));
            if (c.z < 0.01f) continue;
            ok[i] = true;
            sp[i] = new Vector2((c.x / (c.z * tx) * 0.5f + 0.5f) * GW, (c.y / (c.z * ty) * 0.5f + 0.5f) * GH);
        }
        var cov = new bool[GW * GH];
        for (int t = 0; t < tri.Length; t += 3)
        {
            int a = tri[t], b = tri[t + 1], c = tri[t + 2];
            if (!ok[a] || !ok[b] || !ok[c]) continue;
            if (bw.Length != hv.Length || (bw[a].boneIndex0 != 0 && bw[b].boneIndex0 != 0 && bw[c].boneIndex0 != 0)) continue;
            Vector2 A = sp[a], B = sp[b], C = sp[c];
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), x1 = Mathf.Min(GW - 1, Mathf.FloorToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), y1 = Mathf.Min(GH - 1, Mathf.FloorToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
            float area = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
            if (Mathf.Abs(area) < 1e-9f) continue;
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
            {
                if (cov[y * GW + x]) continue;
                var P = new Vector2(x + 0.5f, y + 0.5f);
                float w0 = ((B.x - P.x) * (C.y - P.y) - (B.y - P.y) * (C.x - P.x)) / area;
                float w1 = ((C.x - P.x) * (A.y - P.y) - (C.y - P.y) * (A.x - P.x)) / area;
                float w2 = 1f - w0 - w1;
                if (w0 >= 0 && w1 >= 0 && w2 >= 0) cov[y * GW + x] = true;
            }
        }
        int n = 0; foreach (var v in cov) if (v) n++;
        return n / (float)(GW * GH);
    }

    // ---------- 보고 ----------

    static string F1(float v) => float.IsInfinity(v) || float.IsNaN(v) ? "-" : v.ToString("0.0", Inv);
    static string LevelName(int l) => l <= 1 ? "낮음" : "높음";

    public static string Line(Res r)
    {
        if (r.Error != null) return r.Id + " 오류: " + r.Error;
        var sb = new StringBuilder();
        sb.Append(r.Id).Append(" [").Append(r.Grip).Append(r.Hung ? "·매단" : "").Append("] ").Append(r.P.IsZero ? "행 그대로" : r.P.ToString());
        sb.Append(" | G1 굽힘 엄지 ").Append(F1(r.Bend[0])).Append(" 검지 ").Append(F1(r.Bend[1])).Append(" 중지 ").Append(F1(r.Bend[2])).Append(" 약지 ").Append(F1(r.Bend[3])).Append(" 새끼 ").Append(F1(r.Bend[4]))
          .Append(" 넷합 ").Append(F1(r.Bend[1] + r.Bend[2] + r.Bend[3] + r.Bend[4]));
        sb.Append(" 최대감김 [");
        for (int f = 0; f < 5; f++) if (r.AtMax[f]) sb.Append(FN[f]);
        sb.Append("]");
        foreach (int level in Levels)
        {
            var m = r.Get(level, 0); if (m == null) continue;
            sb.Append("\n  ").Append(LevelName(level)).Append(": 손 꼭짓점 ").Append(m.N16).Append(" 중 안쪽 ").Append(m.In16).Append(" · 가장 깊이 ").Append(F1(m.Deep16 * 1000f)).Append(" mm");
            if (r.Hung) sb.Append(" (30 cm ").Append(m.In30).Append(")");
            sb.Append(" | 자리 ").Append(m.PlaceN).Append("개 합 ").Append(F1(m.PlaceSum)).Append(" 최대 ").Append(F1(m.PlaceDeep))
              .Append(" · 닿음 ").Append(m.TouchN).Append("개 최대 ").Append(F1(m.TouchDeep)).Append(" mm");
            sb.Append(" | 시작안 [");
            for (int f = 0; f < 5; f++) if (m.StartIn[f]) sb.Append(FN[f]);
            sb.Append("] ").Append(F1(m.StartPen)).Append(" mm");
            sb.Append(" | G2 ").Append(m.Wrap < 0 ? "-" : m.Wrap.ToString("0.00", Inv));
            sb.Append(" | G3 닿음 ").Append(m.Contacts).Append(" 손가락 ").Append(m.ContactFingers);
            sb.Append(" | G4 쥠자리 (").Append(F1(m.GripLocal.x * 1000)).Append(",").Append(F1(m.GripLocal.y * 1000)).Append(",").Append(F1(m.GripLocal.z * 1000)).Append(") 주먹 ").Append(F1(m.FistDist * 1000)).Append(" mm");
            sb.Append(" | G5 ").Append(F1(m.Span * 1000)).Append(" mm");
            sb.Append(" | G6 ").Append(m.Hang < 0 ? "-" : m.Hang.ToString("0.00", Inv) + "°");
            sb.Append(" | 엄지볼 ").Append(F1(m.ThumbPad * 1000)).Append(" mm");
            sb.Append(" | 손목꺾임 ").Append(F1(m.WristBend)).Append("° 팔 ").Append(m.Reach.ToString("0.000", Inv)).Append(" m 소매 ").Append((m.Sleeve * 100f).ToString("0.0", Inv)).Append("%");
            if (m.Where.Count > 0) { sb.Append(" | 부위:"); foreach (var kv in m.Where) sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value); }
            if (r.Hung)
            {
                sb.Append("\n    상태별 자리 몫(개/합 mm)·손목꺾임:");
                foreach (var s in r.M) if (s.Level == level) sb.Append(' ').Append(StateNames[s.State]).Append(' ').Append(s.PlaceN).Append('/').Append(F1(s.PlaceSum)).Append('/').Append(F1(s.WristBend)).Append('°');
            }
        }
        return sb.ToString();
    }

    // ids: ';'로 나눈 아이디. rows: "id|shift=..|twist=..|hinge=..|slide=..;..." (없으면 행 그대로). allStates: 매단 물건은 다섯 상태
    public static string Measure(string ids, string rows, bool allStates)
    {
        var pars = new Dictionary<string, Par>();
        if (!string.IsNullOrEmpty(rows))
            foreach (var row in rows.Split(';'))
            {
                int k = row.IndexOf('|'); if (k <= 0) continue;
                pars[row.Substring(0, k).Trim()] = Par.Parse(row.Substring(k + 1));
            }
        var sb = new StringBuilder();
        using (var ctx = new Ctx())
            foreach (var raw in ids.Split(';'))
            {
                var id = raw.Trim(); if (id == "") continue;
                pars.TryGetValue(id, out var p);
                var spec = HeldItems.Get(id);
                bool hung = spec.Grip == GripKind.Hook && !spec.TwoHand;
                var r = Evaluate(ctx, id, p, Levels, allStates && hung ? new[] { 0, 1, 2, 3, 4 } : new[] { 0 });
                sb.AppendLine(Line(r));
            }
        return sb.ToString();
    }

    // ---------- 받아들이는 조건 (계획 4·6절) ----------

    public static List<string> Violations(Res b, Res c)
    {
        var v = new List<string>();
        if (c.Error != null) { v.Add("오류"); return v; }
        // G1
        for (int f = 1; f < 5; f++) if (c.Bend[f] < b.Bend[f] - 0.5f) v.Add("G1 " + FN[f]);
        if (c.Bend[1] + c.Bend[2] + c.Bend[3] + c.Bend[4] < b.Bend[1] + b.Bend[2] + b.Bend[3] + b.Bend[4] - 0.01f) v.Add("G1 넷합");
        foreach (int level in Levels)
        {
            var mb = b.Get(level, 0); var mc = c.Get(level, 0); if (mb == null || mc == null) continue;
            string L = LevelName(level) + " ";
            bool baseThumbIn = mb.StartIn[0] || mb.ThumbIn;
            if (c.Bend[0] < b.Bend[0] - 0.01f && !(baseThumbIn && mc.ThumbPad >= 0f && mc.ThumbPad <= 0.003f)) v.Add(L + "G1 엄지");
            if (mb.Wrap >= 0 && (mc.Wrap < mb.Wrap - 1e-4f || (mb.Wrap >= 0.75f && mc.Wrap < 0.75f))) v.Add(L + "G2");
            if (mc.Contacts < mb.Contacts) v.Add(L + "G3 닿음");
            if (mc.ContactFingers < mb.ContactFingers) v.Add(L + "G3 손가락");
            if (c.Grip == GripKind.Power || c.Grip == GripKind.Hook)
            {
                float allow = 0.001f + c.P.Shift.magnitude + Mathf.Abs(c.P.Slide);
                if ((mc.GripLocal - mb.GripLocal).magnitude > allow) v.Add(L + "G4 자리");
                if (mc.FistDist > mb.FistDist + 0.002f) v.Add(L + "G4 주먹");
            }
            if (mc.Span > mb.Span + 0.001f) v.Add(L + "G5");
            if (mc.Hang > 1f) v.Add(L + "G6");
            if (mc.In16 > mb.In16) v.Add(L + "뚫림 늘어남");
            if (c.Hung)
            {
                if (mb.Sleeve >= 0 && mc.Sleeve > mb.Sleeve * 1.1f + 1e-4f) v.Add(L + "소매");
                foreach (var s in c.M)
                {
                    if (s.Level != level) continue;
                    var sb = b.Get(level, s.State);
                    if (s.WristBend > Mathf.Max(60f, sb != null ? sb.WristBend : 0f) + 0.01f) v.Add(L + StateNames[s.State] + " 손목꺾임");
                    if (s.Reach > Mathf.Max(0.57f, sb != null ? sb.Reach : 0f) + 0.001f) v.Add(L + StateNames[s.State] + " 팔길이"); // 팔 길이 (위팔 0.3 + 아래팔 0.27). 기준이 이미 넘으면 기준보다 늘지 않게
                }
            }
        }
        return v;
    }

    // 작을수록 좋다: '자리 몫' 깊이 합(모든 판·상태) + 닿음 몫 조금 + (단단한 물건) 시작 자세 안 깊이·엄지 볼 + 조건 어김 1,000씩
    public static float Score(Res b, Res c, out List<string> viol)
    {
        viol = Violations(b, c);
        if (c.Error != null) return 1e9f;
        float s = 0f;
        foreach (var m in c.M)
        {
            s += m.PlaceSum + 0.05f * m.TouchSum;
            if (!c.Hung && m.State == 0)
            {
                s += 0.5f * m.StartPen;
                var mb = b.Get(m.Level, 0);
                if (mb != null && (mb.StartIn[0] || mb.ThumbIn) && !float.IsInfinity(m.ThumbPad))
                    s += 5f * Mathf.Max(0f, -m.ThumbPad * 1000f) + 5f * Mathf.Max(0f, m.ThumbPad * 1000f - 3f);
            }
        }
        return s + 1000f * viol.Count;
    }

    // ---------- 탐색 ----------

    struct Dim { public int I; public float Lo, Hi, Step, Min; }

    // 계획 1-7의 탐색 범위 (m·도). Par 칸: 0~2 shift, 3~5 twist, 6 slide, 7 hinge
    static List<Dim> PlaceDims(string id)
    {
        var d = new List<Dim>();
        void Add(int i, float lo, float hi) => d.Add(new Dim { I = i, Lo = lo, Hi = hi, Step = Mathf.Max(i < 3 || i == 6 ? 0.004f : 4f, (hi - lo) * 0.5f), Min = i < 3 || i == 6 ? 0.0005f : 0.5f }); // 첫 걸음은 범위의 반 (뚫림이 고르게 줄지 않아 작은 걸음으로는 먼 쪽 좋은 자리를 놓쳤다: 구급상자 y −20 mm)
        switch (id)
        {
            case "alloy_armor": case "iron_armor": case "leather_armor":
                Add(0, -0.008f, 0.008f); Add(1, -0.008f, 0.008f); Add(2, -0.008f, 0.008f); Add(4, -10f, 10f); break;
            case "medkit":
                Add(1, -0.020f, 0.005f); Add(2, -0.008f, 0.008f); break;
            case "metal": case "semiconductor":
                Add(1, -0.012f, 0.012f); Add(2, -0.008f, 0.008f); Add(3, -8f, 8f); Add(4, -8f, 8f); Add(5, -8f, 8f); break;
            case "hammer":
                Add(1, -0.012f, 0.012f); Add(3, -8f, 8f); Add(4, -8f, 8f); Add(5, -8f, 8f); break;
            case "stick": case "water": case "rope": case "grip_cloth": case "copper_wire":
                Add(1, -0.012f, 0.012f); Add(3, -8f, 8f); Add(4, -20f, 20f); Add(5, -8f, 8f); break;
            case "band_strong":
                Add(6, 0f, 0.015f); Add(2, -0.008f, 0.008f); break;
            default:
                Add(1, -0.008f, 0.008f); Add(2, -0.008f, 0.008f); Add(3, -8f, 8f); Add(4, -8f, 8f); Add(5, -8f, 8f); break;
        }
        return d;
    }

    static readonly HashSet<string> HingeIds = new HashSet<string> { "fuel", "backpack", "old_backpack", "large_backpack", "winter_coat", "alloy_armor", "iron_armor", "leather_armor" };
    static void HingeRange(string id, out float lo, out float hi)
    {
        if (id.EndsWith("_armor")) { lo = -15f; hi = 15f; } else { lo = -15f; hi = 70f; }
    }

    class Job
    {
        public string Id, Mode; // "hinge" 또는 "place"
        public int[] States;
        public Res Base, Best; public float BestScore; public List<string> BestViol = new List<string>();
        public Par X; public float FX; public float[] Steps; public List<Dim> Dims;
        public Queue<float> HingeQueue = new Queue<float>(); public bool Refined;
        public Dictionary<string, float> Cache = new Dictionary<string, float>();
        public Dictionary<string, Res> Results = new Dictionary<string, Res>();
        public int Evals, MaxEvals; public bool Done;
        public StringBuilder Log = new StringBuilder();
        public Par Fixed; // 경첩을 먼저 찾은 뒤 자리 탐색에 그대로 둔다
    }
    static Job job;

    // mode: "hinge" (매단 물건 경첩) / "place" (물건 자리 Hooke-Jeeves) / "" (매단 물건이면 hinge, 아니면 place). fixedRow: 그대로 둘 값 ("hinge=20" 등)
    public static string SearchStart(string id, string mode = "", int maxEvals = 300, string fixedRow = "")
    {
        var spec = HeldItems.Get(id);
        bool hung = spec.Grip == GripKind.Hook && !spec.TwoHand;
        if (string.IsNullOrEmpty(mode)) mode = HingeIds.Contains(id) && hung ? "hinge" : "place";
        job = new Job { Id = id, Mode = mode, MaxEvals = maxEvals, States = hung ? new[] { 0, 1, 2, 3, 4 } : new[] { 0 }, Fixed = Par.Parse(fixedRow) };
        using (var ctx = new Ctx())
        {
            job.Base = Evaluate(ctx, id, new Par(), Levels, job.States);
            if (job.Base.Error != null) { job.Done = true; return id + " 기준 오류: " + job.Base.Error; }
            job.X = job.Fixed;
            job.FX = Eval(ctx, job.X);
        }
        if (mode == "hinge")
        {
            HingeRange(id, out float lo, out float hi);
            for (float a = lo; a <= hi + 1e-3f; a += 2.5f) if (Mathf.Abs(a) > 1e-3f) job.HingeQueue.Enqueue(a);
        }
        else
        {
            job.Dims = PlaceDims(id);
            job.Steps = new float[job.Dims.Count];
            for (int i = 0; i < job.Dims.Count; i++) job.Steps[i] = job.Dims[i].Step;
        }
        return "탐색 시작 " + id + " (" + mode + ", 상태 " + job.States.Length + "개 × 두 판) 기준 점수 " + F1(job.FX) + "\n기준: " + Line(job.Base);
    }

    static float Eval(Ctx ctx, Par p)
    {
        string key = p.Key;
        if (job.Cache.TryGetValue(key, out float f)) return f;
        var r = Evaluate(ctx, job.Id, p, Levels, job.States);
        job.Evals++;
        f = Score(job.Base, r, out var viol);
        job.Cache[key] = f;
        job.Results[key] = r;
        if (job.Best == null || Better(r, f, job.Best, job.BestScore)) { job.Best = r; job.BestScore = f; job.BestViol = viol; }
        return f;
    }

    // 경첩: 자리 몫이 0인 것 가운데 가장 작은 |각| (조건을 지킨 것만), 없으면 점수가 낮은 것
    static bool Better(Res r, float f, Res best, float bestF)
    {
        if (job.Mode == "hinge")
        {
            bool z = f < 1000f && PlaceTotal(r) == 0, zb = bestF < 1000f && PlaceTotal(best) == 0;
            if (z && zb) return Mathf.Abs(r.P.Hinge) < Mathf.Abs(best.P.Hinge);
            if (z != zb) return z;
        }
        return f < bestF - 1e-4f;
    }

    static int PlaceTotal(Res r) { int n = 0; foreach (var m in r.M) n += m.PlaceN; return n; }

    // seconds 동안 탐색을 이어 간다 (MCP 호출이 짧게 끝나도록). 끝나면 Done
    public static string SearchStep(float seconds = 40f)
    {
        if (job == null) return "탐색이 없다 (SearchStart 먼저)";
        if (job.Done) return "끝남: " + Progress();
        var t0 = EditorApplication.timeSinceStartup;
        using (var ctx = new Ctx())
        {
            if (job.Mode == "hinge") HingeStep(ctx, t0, seconds);
            else PlaceStep(ctx, t0, seconds);
        }
        return Progress();
    }

    static bool OutOfTime(double t0, float seconds) => EditorApplication.timeSinceStartup - t0 > seconds || job.Evals >= job.MaxEvals;

    static void HingeStep(Ctx ctx, double t0, float seconds)
    {
        while (!OutOfTime(t0, seconds))
        {
            if (job.HingeQueue.Count == 0)
            {
                if (job.Refined) { job.Done = true; return; }
                job.Refined = true;
                float c = job.Best.P.Hinge;
                HingeRange(job.Id, out float lo, out float hi);
                for (float a = c - 2f; a <= c + 2f + 1e-3f; a += 0.5f) if (a >= lo - 1e-3f && a <= hi + 1e-3f && Mathf.Abs(a) > 1e-3f) job.HingeQueue.Enqueue(a);
                job.Log.AppendLine("다듬기: " + F1(c) + "° 둘레 0.5°");
                continue;
            }
            var p = job.Fixed; p.Hinge = job.HingeQueue.Dequeue();
            float f = Eval(ctx, p);
            var r = job.Results[p.Key];
            job.Log.AppendLine(string.Format(Inv, "  경첩 {0,6:0.0}° 점수 {1,8:0.0} 자리 {2}개 (쉬기 낮음 안쪽 {3})", p.Hinge, f, PlaceTotal(r), r.Get(1, 0) != null ? r.Get(1, 0).In16 : -1));
        }
        if (job.Evals >= job.MaxEvals) job.Done = true;
    }

    // Hooke-Jeeves: 지금 점(X)에서 칸마다 ±걸음을 시험하고(탐색), 나아지면 같은 방향으로 한 번 더 뛴다(패턴). 못 나아지면 걸음을 반으로
    static void PlaceStep(Ctx ctx, double t0, float seconds)
    {
        while (!OutOfTime(t0, seconds))
        {
            bool big = false;
            for (int i = 0; i < job.Steps.Length; i++) if (job.Steps[i] >= job.Dims[i].Min - 1e-6f) big = true; // 가장 작은 걸음(0.5 mm·0.5°)까지 시험한 뒤 끝
            if (!big) { job.Done = true; return; }
            var y = Explore(ctx, job.X, job.FX, out float fy, t0, seconds);
            if (fy < job.FX - 1e-4f)
            {
                // 패턴 이동
                while (!OutOfTime(t0, seconds))
                {
                    var z = new Par();
                    for (int k = 0; k < 8; k++) z[k] = y[k];
                    foreach (var d in job.Dims) z[d.I] = Mathf.Clamp(2f * y[d.I] - job.X[d.I], d.Lo, d.Hi);
                    job.X = y; job.FX = fy;
                    float fz = Eval(ctx, z);
                    var y2 = Explore(ctx, z, fz, out float fy2, t0, seconds);
                    if (fy2 < job.FX - 1e-4f) { y = y2; fy = fy2; job.Log.AppendLine("  패턴 → " + y2 + " 점수 " + F1(fy2)); }
                    else break;
                }
            }
            else if (!OutOfTime(t0, seconds))
            {
                for (int i = 0; i < job.Steps.Length; i++) job.Steps[i] *= 0.5f;
                job.Log.AppendLine("  걸음 반으로: " + string.Join(", ", Array.ConvertAll(job.Steps, s => s.ToString("0.####", Inv))));
            }
        }
        if (job.Evals >= job.MaxEvals) job.Done = true;
    }

    static Par Explore(Ctx ctx, Par x, float fx, out float fBest, double t0, float seconds)
    {
        var best = x; fBest = fx;
        for (int i = 0; i < job.Dims.Count && !OutOfTime(t0, seconds); i++)
        {
            var d = job.Dims[i];
            if (job.Steps[i] < d.Min - 1e-6f) continue;
            var cand = best; float fCand = fBest;
            foreach (float sgn in new[] { 1f, -1f }) // + 와 − 둘 다 재고 더 나은 쪽 (한쪽만 보면 반대쪽 먼 자리를 놓친다: 구급상자)
            {
                var y = best; y[d.I] = Mathf.Clamp(best[d.I] + sgn * job.Steps[i], d.Lo, d.Hi);
                if (Mathf.Approximately(y[d.I], best[d.I])) continue;
                float fy = Eval(ctx, y);
                if (fy < fCand - 1e-4f) { cand = y; fCand = fy; }
            }
            best = cand; fBest = fCand;
        }
        return best;
    }

    static string Progress() =>
        job.Id + " " + job.Mode + (job.Done ? " 끝남" : " 진행 중") + " · 시험 " + job.Evals + "/" + job.MaxEvals + " · 기준 점수 " + F1(job.Cache.TryGetValue(new Par().Key, out float f0) ? f0 : -1)
        + " · 가장 좋은 점수 " + F1(job.BestScore) + " (" + (job.Best != null ? job.Best.P.ToString() : "-") + ")" + (job.BestViol.Count > 0 ? " 어김: " + string.Join(", ", job.BestViol) : "");

    // 보고 + 붙여 넣을 행 (HeldItems.cs). path를 주면 파일에도 쓴다
    public static string SearchReport(string path = null)
    {
        if (job == null) return "탐색이 없다";
        var sb = new StringBuilder();
        sb.AppendLine("# 손에 든 자리 탐색: " + job.Id + " (" + job.Mode + ")");
        sb.AppendLine(Progress());
        sb.AppendLine("## 기준 (행 그대로)"); sb.AppendLine(Line(job.Base));
        if (job.Best != null) { sb.AppendLine("## 가장 좋은 후보"); sb.AppendLine(Line(job.Best)); }
        bool ok = job.Best != null && job.BestViol.Count == 0 && !job.Best.P.IsZero && job.BestScore < BaseScore();
        sb.AppendLine("## 행 텍스트" + (ok ? "" : " (조건을 어기거나 나아지지 않아 넣지 않는다: 0.8.0 행 그대로)"));
        if (job.Best != null) sb.AppendLine((ok ? "" : "// ") + RowText(job.Id, job.Best.P));
        sb.AppendLine("## 기록"); sb.Append(job.Log);
        var text = sb.ToString();
        if (!string.IsNullOrEmpty(path)) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, text, new UTF8Encoding(false)); }
        return text;
    }

    static float BaseScore() => job.Cache.TryGetValue(new Par().Key, out float f) ? f : float.MaxValue;

    public static string RowText(string id, Par p)
    {
        string s = "specs[\"" + id + "\"]";
        var parts = new List<string>();
        if (p.Shift != Vector3.zero) parts.Add(string.Format(Inv, "{0}.GripShift = new Vector3({1}f, {2}f, {3}f);", s, R(p.Shift.x, 4), R(p.Shift.y, 4), R(p.Shift.z, 4)));
        if (p.Twist != Vector3.zero) parts.Add(string.Format(Inv, "{0}.GripTwist = new Vector3({1}f, {2}f, {3}f);", s, R(p.Twist.x, 2), R(p.Twist.y, 2), R(p.Twist.z, 2)));
        if (p.Hinge != 0) parts.Add(string.Format(Inv, "{0}.HangHinge = {1}f;", s, R(p.Hinge, 2)));
        if (p.Slide != 0) parts.Add(string.Format(Inv, "{0}.Slide += {1}f;", s, R(p.Slide, 4)));
        return parts.Count == 0 ? "// " + id + ": 바꿀 값 없음" : string.Join(" ", parts);
    }
    static string R(float v, int d) => Math.Round(v, d).ToString(Inv);
}
