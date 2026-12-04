using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tripo 아이템 모델 만들기 (2026-11-28, 설계: Docs/맵모델링_미리보기/21_아이템_재모델링/조사/설계_종합.md 1~6절). 게임 쪽은 Scripts/World/ItemVisuals.Tripo.cs.
// 아이템 하나씩: Assets/ThirdParty/Tripo/Models/item_<id>/ 에 Q3_매우높음/item_<id>_q3.fbx·_q3_diff.jpg와 spec.json을 두고 ItBuild("<id>")를 부른다.
//  1) spec.json(ItSpec)을 읽는다: 고칠 때 컴파일이 필요 없다 (다른 세션이 플레이 중이어도 스크립트를 건드리지 않는다)
//  2) 품질별 판은 기존 도구 TtMake로 원본 크기(긴 변 약 1)에서 만든다 (줄이기·굽기 문턱이 그 크기에 맞춰져 있다). 돌림(euler)만 꼭짓점에 넣고(ItNormalize),
//     아이템 크기 k와 자리는 프리팹의 Model 물체에 둔다 (모든 판·뗀 부분·표시가 같은 좌표라 다시 맞출 때 ItRefit만 다시 하면 된다)
//  3) 매우 높음(q3)을 목표 수로 줄여 TtSaveMesh로 다시 쓴다 (ItFinishQ3), 판마다 재질은 아이템 폴더에 (ItMaterials)
//  4) 스테이징 프리팹 item_<id>/item_<id>.prefab (ItPrefab): Model + 뗀 뚜껑 + 표시 빈 물체 + 손가락 모양 GripShapes
//  5) 사진(ItShots)과 점검(ItCheck)을 사용자가 통과시키면 ItPublish가 판·텍스처·재질을 item_<id>/Published에 복사하고 그 사본을 가리키는
//     Resources/Items/<id>.prefab을 쓴다 (그 전에는 게임·빌드에 나오지 않고, 낸 뒤에 ItBuild를 다시 해도 게임 모델은 다음 ItPublish까지 그대로)
// 기존 도구 TripoTiers.cs·TripoLow.cs·Tripo.cs는 고치지 않는다: 표(TtYaw·TtTexSizes·TtForceRebake·TtDeform·TtCut)에 아이템 줄을 그때그때 더할 뿐이고,
// 기존 메뉴는 TtTargets·TtStandUp만 돌므로 아이템을 건드리지 않는다. 도시·102동 생성 중이거나 막 끝났을 때는 만들지 않는다 (CityGuard가 새 재질을 되돌린다)
public static partial class GameSceneBuilder
{
    const string ItPublishDir = "Assets/Resources/Items";

    // ---------- spec.json (아이템 좌표 = 코드 모델 좌표: 바닥 y 0, m. models.md 3절) ----------
    // 긴 축 맞추기: axis(X·Y·Z)가 비면 안 한다. plus = 긴 축의 어느 끝을 +로 (thick = 단면이 굵은 끝: 방망이 몸통, thin = 가는 끝: 칼끝),
    // second = 둘째 주성분(가장 넓게 퍼진 옆 방향: 칼날 폭·망치 머리)을 맞출 축 (비면 긴 축만 최소 회전), after = 맞춘 뒤 더 돌리는 euler (손으로 고칠 때)
    // WorldOnly 부품: item_<item> 폴더의 스테이징 프리팹 Model을 복사한다 (그 부품의 spec.json fit·pin은 이 아이템 좌표로 쓴다). 부품은 게임 아이템 id가 아니라서 따로 내지 않는다
    [System.Serializable] public class ItWorldOnlyRow { public string item, name = "Part"; }
    [System.Serializable] public class ItAlignRow { public string axis = "", plus = "thick", second = ""; public float[] after; }
    [System.Serializable] public class ItFitRow { public string axis = "max"; public float size; }   // 균일 배율: 이 축(X·Y·Z·max)의 길이가 size m
    // 자리: 상자의 frac 비율 자리(또는 centroid에 적은 축은 창 안 꼭짓점의 가운데)를 to로 옮긴다. 창 lo~hi는 상자 비율
    [System.Serializable] public class ItPinRow { public float[] frac = { 0.5f, 0f, 0.5f }; public float[] to = { 0f, 0f, 0f }; public string centroid = ""; public float[] lo = { 0f, 0f, 0f }; public float[] hi = { 1f, 1f, 1f }; }
    // 라벨 띠: axis 방향 y0~y1 (아이템 좌표), center = 축이 지나는 대략의 점, rLimit > 0이면 그 반지름 밖 꼭짓점은 빼고 잰다 (붕대 끝자락), snap = 띠 자리 꼭짓점을 한 반지름으로
    [System.Serializable] public class ItLabelRow { public string axis = "Y"; public float[] center = { 0f, 0f, 0f }; public float y0, y1, rLimit; public bool snap; public float gap = 0.0003f; }
    // 쥐는 자리 표시: section = at을 지나는 손잡이 축(HeldItems 표의 Axis) 수직 단면 (두께 2·half) 꼭짓점의 가운데·평균 반지름. 창(windowCenter·Size)·rLimit으로 좁힌다 (연료통 손잡이).
    // manual = at, radius 그대로. at이 비면 표의 Point, radius > 0이면 잰 반지름 대신 쓴다. left = 왼손 손전등 표(HeldItems.LeftFlashlight).
    // axis·second를 적으면 표의 축 대신 (붕대처럼 새 모델이 옛 모델과 다른 방향으로 누울 때: 손에서는 표시의 방향을 따른다, HeldItems.Fit)
    [System.Serializable] public class ItGripRow { public string marker = "GripPoint"; public bool left; public string mode = "section"; public float[] at; public float half = 0.01f, rLimit, radius; public float[] windowCenter, windowSize, axis, second; }
    // 손가락 모양 (GripShapes 아래 빈 물체, 기본 도형 크기 규칙): bounds = 창 안 꼭짓점 상자, section = axis 방향 a0~a1 구간의 원통(가운데 + 90 % 반지름, pos = rLimit 기준선의 한 점), manual = pos·euler·scale
    [System.Serializable] public class ItShapeRow { public string kind = "Cube", from = "bounds", axis = "Y"; public float a0, a1, rLimit; public float[] windowCenter, windowSize, pos, euler, scale; }
    // 빈 표시: face(+X·-Y …)를 적으면 그 축 좌표는 q3 상자의 그 면 + gap (손전등 LightTip = +Z 면 1 cm 앞)
    [System.Serializable] public class ItMarkRow { public string name; public float[] pos = { 0f, 0f, 0f }, euler = { 0f, 0f, 0f }, scale = { 1f, 1f, 1f }; public string face = ""; public float gap; }
    // 따로 떼는 부분 (연료통 뚜껑): 아이템 좌표 상자 안에 세 꼭짓점이 다 든 면 → parent/name 물체, 품질별 판 넷 (size가 비면 없음)
    [System.Serializable] public class ItCutRow { public string parent = "Spout", name = "Cap"; public float[] center, size; }

    [System.Serializable]
    public class ItSpec
    {
        public string id;
        public float[] euler = { 0f, 0f, 0f };              // 원본을 아이템 축으로 세우는 돌림 (꼭짓점에 넣는다). Blender 점검 사진을 보고 손으로
        public ItAlignRow align = new ItAlignRow();          // euler 뒤에: 모델의 긴 축(주성분)을 아이템 축으로 (AI 모델이 비스듬히 누워 있을 때, 2026-11-29 2차 방망이)
        public float[] stretch = { 1f, 1f, 1f };            // 돌린 뒤 축마다 늘이기·줄이기 (막대기처럼 원본 비율이 너무 굵을 때만. 둥근 단면은 두 축을 같게)
        public ItFitRow fit = new ItFitRow();
        public ItPinRow pin = new ItPinRow();
        public int[] targets = { 300, 1000, 4000, 12000 };   // 삼각형 수 q0·q1·q2·q3 (q3 0 = 원본 그대로)
        public int[] tex = { 128, 256, 512, 1024 };          // 텍스처 q0·q1·q2 (TtMake), q3 = 원본 jpg의 최대 크기
        public int[] rebake = new int[0];                    // 늘 새로 굽는 판 (TtForceRebake: 천·막대처럼 얇은 것)
        public float tint = 0.85f, metallic, smoothness = 0.5f;
        public float lodK = 0.19f;                           // LOD0 높이 = min(0.25, lodK × 크기 m). 2.6 m(줍는 거리)·FOV 100에서도 가장 좋은 판
        public ItLabelRow label = new ItLabelRow();          // y1 <= y0 이면 라벨 없음
        public ItGripRow[] grips = new ItGripRow[0];
        public ItShapeRow[] shapes = new ItShapeRow[0];
        public ItMarkRow[] marks = new ItMarkRow[0];
        public ItCutRow cut = new ItCutRow();
        public ItWorldOnlyRow[] worldOnly = new ItWorldOnlyRow[0]; // 다른 아이템 폴더의 모델을 WorldOnly/<name>으로 (바닥·아이콘에만, 손에 들면 감춤: 라이터 옆 부싯돌, 2026-11-30)
        public ItWorldOnlyRow[] heldOnly = new ItWorldOnlyRow[0];  // 다른 아이템 폴더(item_<id>_held)의 모델을 HeldOnly/<name>으로 (손에 들 때만, 그때 Model은 꺼진다: 늘어진 고무줄·걸친 외투, 2026-12-05).
                                                                   // 그 부품은 아이템 좌표 그대로 만든다 (가운데 맞춤·바닥 0으로 내보내고 fit.size = 최대 길이, pin 0.5,0,0.5 → 0). 이 아이템의 grips·shapes는 manual로 (section은 Model을 잰다)
        public int dropShells; // 0 = 안 뺌. 면 수가 이 이하인 따로 떨어진 덩어리를 모든 판에서 뺀다 (꼭짓점을 0.01 mm 격자로 이어 잰다, 2026-12-03 전자기판의 떠 있는 부품)
    }

    struct ItFit { public float k; public Vector3 off; }
    // ItNormalize가 잰 배율·자리 (TtMake 안의 TtCut 판정이 아이템 좌표로 쓴다)
    static readonly Dictionary<string, ItFit> ItFitTable = new Dictionary<string, ItFit>();

    static string ItId(string item) => "item_" + item;
    static string ItDir(string item) => $"{TripoModelDir}/item_{item}";
    static string ItStaging(string item) => $"{ItDir(item)}/item_{item}.prefab";
    static Vector3 ItV(float[] a, Vector3 d) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : d;
    static int ItAxis(string a) => a == "X" || a == "x" ? 0 : a == "Z" || a == "z" ? 2 : 1;
    static Vector3 ItUnit(int a) { var v = Vector3.zero; v[a] = 1f; return v; }
    static bool ItHasLabel(ItSpec s) => s.label != null && s.label.y1 > s.label.y0;
    static bool ItHasCut(ItSpec s) => s.cut != null && s.cut.size != null && s.cut.size.Length >= 3 && s.cut.size[0] * s.cut.size[1] * s.cut.size[2] > 0f;
    static bool ItInBox(Vector3 p, float[] c, float[] sz) => c == null || sz == null || sz.Length < 3 || (Mathf.Abs(p.x - c[0]) <= sz[0] * 0.5f && Mathf.Abs(p.y - c[1]) <= sz[1] * 0.5f && Mathf.Abs(p.z - c[2]) <= sz[2] * 0.5f);

    // 축 A를 지나는 선(점 c)에서 p까지 수직 거리
    static Vector3 ItPerp(Vector3 p, Vector3 c, Vector3 A) { var d = p - c; return d - A * Vector3.Dot(d, A); }

    // 축 A에 수직인 면에서 점들에 원을 맞춘다 (최소제곱, Kasa). 돌려주는 가운데는 축 성분이 0인 점 (축 선 위의 한 점), r = 그 가운데에서의 평균 거리.
    // 꼭짓점 평균은 AI 메시의 꼭짓점이 한쪽에 몰리면 원의 가운데에서 몇 mm 벗어난다 (통조림 2.6 mm → 라벨이 그만큼 떠 보였다, 2026-11-29)
    static bool ItCircle(IList<Vector3> pts, Vector3 A, out Vector3 center, out float r)
    {
        center = Vector3.zero; r = 0f;
        if (pts == null || pts.Count < 8) return false;
        var U = Vector3.Cross(A, Mathf.Abs(A.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var V = Vector3.Cross(A, U);
        double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0, sz = 0, sxz = 0, syz = 0; int n = pts.Count;
        foreach (var p in pts)
        {
            double x = Vector3.Dot(p, U), y = Vector3.Dot(p, V), z = x * x + y * y;
            sx += x; sy += y; sxx += x * x; syy += y * y; sxy += x * y; sz += z; sxz += x * z; syz += y * z;
        }
        // [sxx sxy sx; sxy syy sy; sx sy n] (D E F) = -(sxz syz sz)
        double a11 = sxx, a12 = sxy, a13 = sx, a22 = syy, a23 = sy, a33 = n, b1 = -sxz, b2 = -syz, b3 = -sz;
        double det = a11 * (a22 * a33 - a23 * a23) - a12 * (a12 * a33 - a23 * a13) + a13 * (a12 * a23 - a22 * a13);
        if (System.Math.Abs(det) < 1e-30) return false;
        double D = (b1 * (a22 * a33 - a23 * a23) - a12 * (b2 * a33 - a23 * b3) + a13 * (b2 * a23 - a22 * b3)) / det;
        double E = (a11 * (b2 * a33 - b3 * a23) - b1 * (a12 * a33 - a23 * a13) + a13 * (a12 * b3 - b2 * a13)) / det;
        float cx = (float)(-D / 2), cy = (float)(-E / 2);
        center = U * cx + V * cy;
        double rs = 0; foreach (var p in pts) rs += ItPerp(p, center, A).magnitude;
        r = (float)(rs / n);
        return !float.IsNaN(r) && r > 0f;
    }

    static Bounds ItBounds(IList<Vector3> p)
    {
        var b = new Bounds(p.Count > 0 ? p[0] : Vector3.zero, Vector3.zero);
        foreach (var v in p) b.Encapsulate(v);
        return b;
    }

    public static ItSpec ItLoad(string item)
    {
        string path = $"{ItDir(item)}/spec.json";
        if (!File.Exists(path)) return null;
        ItSpec s;
        try { s = JsonUtility.FromJson<ItSpec>(File.ReadAllText(path)); }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[GameSceneBuilder] Tripo 아이템 {item}: {path}를 읽지 못함 ({e.GetType().Name}: {e.Message})");
            return null;
        }
        if (s != null && string.IsNullOrEmpty(s.id)) s.id = item;
        return s;
    }

    // spec.json이 있는 아이템 (폴더 item_<id>)
    static List<string> ItReady()
    {
        var ids = new List<string>();
        if (!Directory.Exists(TripoModelDir)) return ids;
        foreach (var d in Directory.GetDirectories(TripoModelDir, "item_*"))
            if (File.Exists(Path.Combine(d, "spec.json"))) ids.Add(Path.GetFileName(d).Substring(5));
        // 다른 아이템의 WorldOnly 부품(부싯돌)을 먼저 만든다: 그 아이템 프리팹이 부품의 스테이징 프리팹을 복사하므로
        var parts = new HashSet<string>();
        foreach (var id in ids) foreach (var pr in ItPartRows(ItLoad(id))) parts.Add(pr.Key.item);
        var ordered = new List<string>();
        foreach (var id in ids) if (parts.Contains(id)) ordered.Add(id);
        foreach (var id in ids) if (!parts.Contains(id)) ordered.Add(id);
        return ordered;
    }

    // WorldOnly·HeldOnly 부품 행을 함께 (부품 폴더 이름, 무리 이름)
    static IEnumerable<KeyValuePair<ItWorldOnlyRow, string>> ItPartRows(ItSpec s)
    {
        if (s == null) yield break;
        foreach (var w in s.worldOnly ?? new ItWorldOnlyRow[0]) if (w != null && !string.IsNullOrEmpty(w.item)) yield return new KeyValuePair<ItWorldOnlyRow, string>(w, "WorldOnly");
        foreach (var w in s.heldOnly ?? new ItWorldOnlyRow[0]) if (w != null && !string.IsNullOrEmpty(w.item)) yield return new KeyValuePair<ItWorldOnlyRow, string>(w, "HeldOnly");
    }

    // 원본(돌린 뒤) 점들에서 배율·자리: 균일 배율 (축마다 따로 하면 둥근 단면이 타원이 되어 라벨 띠·마개와 어긋난다)
    static ItFit ItSolveFit(IList<Vector3> p, ItSpec s)
    {
        var b = ItBounds(p);
        int ax = s.fit.axis == "max" || string.IsNullOrEmpty(s.fit.axis) ? (b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.y >= b.size.z ? 1 : 2) : ItAxis(s.fit.axis);
        float k = s.fit.size > 0f && b.size[ax] > 1e-6f ? s.fit.size / b.size[ax] : 1f;
        var src = b.min + Vector3.Scale(ItV(s.pin.frac, new Vector3(0.5f, 0f, 0.5f)), b.size);
        if (!string.IsNullOrEmpty(s.pin.centroid))
        {
            Vector3 lo = b.min + Vector3.Scale(ItV(s.pin.lo, Vector3.zero), b.size), hi = b.min + Vector3.Scale(ItV(s.pin.hi, Vector3.one), b.size);
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var v in p)
                if (v.x >= lo.x && v.y >= lo.y && v.z >= lo.z && v.x <= hi.x && v.y <= hi.y && v.z <= hi.z) { sum += v; n++; }
            if (n > 0)
                foreach (char c in s.pin.centroid.ToUpperInvariant()) if (c == 'X' || c == 'Y' || c == 'Z') src[c - 'X'] = sum[c - 'X'] / n;
        }
        return new ItFit { k = k, off = ItV(s.pin.to, Vector3.zero) - src * k };
    }

    // TtDeform 줄: 돌림만 꼭짓점·법선에 넣는다 (원본 크기 그대로: 줄이기·굽기 문턱이 그 크기에 맞다). 배율·자리를 재어 두고, 원하면 라벨 자리를 한 반지름으로 맞춘다.
    // 늘 글을 돌려준다 (null이 아니면 TtMake가 매우 높음도 고친 메시 _q3.asset으로 쓴다: 경계 상자가 돌린 메시에 꼭 맞는다)
    static string ItNormalize(ItSpec s, string fid, Vector3[] p, Vector3[] n)
    {
        var e = ItV(s.euler, Vector3.zero);
        var R = Quaternion.Euler(e);
        string aligned = "";
        if (s.align != null && !string.IsNullOrEmpty(s.align.axis))
        {
            var q = new Vector3[p.Length];
            for (int i = 0; i < p.Length; i++) q[i] = R * p[i];
            R = ItAlign(q, s.align, out aligned) * R;
        }
        var S = ItV(s.stretch, Vector3.one);
        bool st = S != Vector3.one && S.x > 0f && S.y > 0f && S.z > 0f;
        var Sinv = st ? new Vector3(1f / S.x, 1f / S.y, 1f / S.z) : Vector3.one;
        for (int i = 0; i < p.Length; i++)
        {
            p[i] = R * p[i]; n[i] = R * n[i];
            if (st) { p[i] = Vector3.Scale(p[i], S); n[i] = Vector3.Scale(n[i], Sinv).normalized; } // 법선은 역배율 (늘인 면에 맞게)
        }
        var f = ItSolveFit(p, s);
        ItFitTable[fid] = f;
        int snapped = ItHasLabel(s) && s.label.snap ? ItSnapBand(s, f, p) : 0;
        return $"돌림 {e}" + aligned + (st ? $", 늘이기 {S}" : "") + $", 배율 {f.k:F4}, 옮김 {f.off.ToString("F4")}" + (snapped > 0 ? $", 라벨 자리 꼭짓점 {snapped}개를 한 반지름으로" : "");
    }

    // 점들의 주성분으로 돌림을 구한다 (ItAlignRow 설명). 공분산 3×3의 고유벡터를 거듭제곱법으로 (첫째 → 빼고 둘째)
    static Quaternion ItAlign(Vector3[] p, ItAlignRow a, out string note)
    {
        note = "";
        if (p.Length < 10) return Quaternion.identity;
        Vector3 c = Vector3.zero; foreach (var v in p) c += v; c /= p.Length;
        double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var v0 in p) { var v = v0 - c; xx += v.x * v.x; xy += v.x * v.y; xz += v.x * v.z; yy += v.y * v.y; yz += v.y * v.z; zz += v.z * v.z; }
        System.Func<Vector3, Vector3> M = v => new Vector3((float)(xx * v.x + xy * v.y + xz * v.z), (float)(xy * v.x + yy * v.y + yz * v.z), (float)(xz * v.x + yz * v.y + zz * v.z));
        System.Func<Vector3, Vector3, Vector3> Power = (start, not) =>
        {
            var v = start.normalized;
            for (int it = 0; it < 200; it++) { var w = M(v); if (not != Vector3.zero) w -= not * Vector3.Dot(w, not); if (w.sqrMagnitude < 1e-20f) break; v = w.normalized; }
            return v;
        };
        var e1 = Power(new Vector3(0.577f, 0.578f, 0.577f), Vector3.zero);
        // 끝의 굵기: 긴 축 양 끝 15 % 구간의 축에서 평균 거리
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var v in p) { float t = Vector3.Dot(v - c, e1); lo = Mathf.Min(lo, t); hi = Mathf.Max(hi, t); }
        double rp = 0, rn = 0; int np = 0, nn = 0; float band = (hi - lo) * 0.15f;
        foreach (var v in p)
        {
            var d = v - c; float t = Vector3.Dot(d, e1); float r = (d - e1 * t).magnitude;
            if (t > hi - band) { rp += r; np++; } else if (t < lo + band) { rn += r; nn++; }
        }
        float thickPlus = np > 0 ? (float)(rp / np) : 0f, thickMinus = nn > 0 ? (float)(rn / nn) : 0f;
        bool wantThick = a.plus != "thin";
        if ((thickPlus < thickMinus) == wantThick) e1 = -e1;
        var T1 = ItUnit(ItAxis(a.axis));
        var Rq = Quaternion.FromToRotation(e1, T1);
        if (!string.IsNullOrEmpty(a.second))
        {
            var e2 = Power(Vector3.Cross(e1, Mathf.Abs(e1.y) < 0.9f ? Vector3.up : Vector3.right), e1);
            var T2 = ItUnit(ItAxis(a.second)); T2 = (T2 - T1 * Vector3.Dot(T2, T1)).normalized;
            if (T2.sqrMagnitude > 0.5f)
            {
                var r2 = Rq * e2; if (Vector3.Dot(r2, T2) < 0) r2 = -r2;
                Rq = Quaternion.FromToRotation(r2, T2) * Rq; // T1 축 둘레로만 돈다 (r2·T2 모두 T1에 수직)
            }
        }
        if (a.after != null && a.after.Length >= 3) Rq = Quaternion.Euler(ItV(a.after, Vector3.zero)) * Rq;
        note = $", 긴 축 맞춤 {a.axis}{(wantThick ? "(굵은 끝 +)" : "(가는 끝 +)")} 돌림 {Rq.eulerAngles.ToString("F1")} (끝 굵기 {thickPlus:F3}/{thickMinus:F3})";
        return Rq;
    }

    // 라벨 자리(y0~y1) 꼭짓점을 그 평균 반지름으로 옮긴다 (AI 메시 겉이 울퉁불퉁해 띠와의 틈이 판마다 달라지지 않게). 법선은 그대로
    static int ItSnapBand(ItSpec s, ItFit f, Vector3[] p)
    {
        var L = s.label; int a = ItAxis(L.axis); var A = ItUnit(a);
        var c0 = ItV(L.center, Vector3.zero);
        var idx = new List<int>(); Vector3 sum = Vector3.zero;
        for (int i = 0; i < p.Length; i++)
        {
            var w = p[i] * f.k + f.off;
            if (w[a] < L.y0 || w[a] > L.y1) continue;
            if (L.rLimit > 0f && ItPerp(w, c0, A).magnitude > L.rLimit) continue;
            idx.Add(i); sum += w;
        }
        if (idx.Count < 16) return 0;
        var c = sum / idx.Count;
        var band = new List<Vector3>(idx.Count); foreach (int i in idx) band.Add(p[i] * f.k + f.off);
        float r;
        if (!ItCircle(band, A, out c, out r)) { c = sum / idx.Count; float rs = 0f; foreach (var w in band) rs += ItPerp(w, c, A).magnitude; r = rs / idx.Count; }
        foreach (int i in idx)
        {
            var w = p[i] * f.k + f.off;
            var d = ItPerp(w, c, A);
            if (d.sqrMagnitude < 1e-12f) continue;
            w += d.normalized * r - d;
            p[i] = (w - f.off) / f.k;
        }
        return idx.Count;
    }

    static bool ItInCut(ItSpec s, string fid, Vector3 v)
    {
        if (!ItFitTable.TryGetValue(fid, out var f)) return false;
        return ItInBox(v * f.k + f.off, s.cut.center, s.cut.size);
    }

    // 기존 판 도구의 표에 이 아이템 줄을 더한다 (TtMake가 쓴다). TripoSpecs에는 넣지 않는다: 그러면 TtMake가 거기 yaw를 쓰고, 'Tripo 소품 재질' 메뉴가 아이템을 건드린다
    static void ItRegister(string item, ItSpec s)
    {
        string fid = ItId(item);
        TtYaw[fid] = 0f; // 돌림은 ItNormalize가 euler로 넣는다
        TtTexSizes[fid] = new[] { s.tex[0], s.tex[1], s.tex[2] };
        if (s.rebake != null && s.rebake.Length > 0) TtForceRebake[fid] = s.rebake; else TtForceRebake.Remove(fid);
        TtDeform[fid] = (p, n) => ItNormalize(s, fid, p, n);
        if (ItHasCut(s)) TtCut[fid] = v => ItInCut(s, fid, v); else TtCut.Remove(fid);
        if (s.dropShells > 0) TtTriFilter[fid] = (p, tr) => ItDropShells(fid, p, tr, s.dropShells); else TtTriFilter.Remove(fid);
    }

    // 떨어진 작은 덩어리 빼기: 같은 자리 꼭짓점을 이어 면을 덩어리로 묶고, 면 수가 limit 이하인 덩어리를 뺀다.
    // 빠진 면만 쓰던 꼭짓점은 남은 꼭짓점 하나의 자리로 옮긴다 (맞추기·굽기 경계 상자가 빠진 조각을 세지 않게)
    static int[] ItDropShells(string fid, Vector3[] p, int[] tri, int limit)
    {
        var weld = new Dictionary<Vector3Int, int>(); var wid = new int[p.Length];
        for (int i = 0; i < p.Length; i++) { var k = Vector3Int.RoundToInt(p[i] * 100000f); if (!weld.TryGetValue(k, out int w)) { w = weld.Count; weld[k] = w; } wid[i] = w; }
        var par = new int[weld.Count]; for (int i = 0; i < par.Length; i++) par[i] = i;
        System.Func<int, int> find = null; find = x => { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; };
        for (int t = 0; t < tri.Length; t += 3) { int a = find(wid[tri[t]]), b = find(wid[tri[t + 1]]), c = find(wid[tri[t + 2]]); par[b] = a; par[find(c)] = find(a); }
        var cnt = new Dictionary<int, int>(); for (int t = 0; t < tri.Length; t += 3) { int r = find(wid[tri[t]]); cnt[r] = (cnt.TryGetValue(r, out int c0) ? c0 : 0) + 1; }
        var keep = new List<int>(tri.Length); var used = new bool[p.Length]; int dropF = 0; var dropR = new HashSet<int>();
        for (int t = 0; t < tri.Length; t += 3)
        {
            int r = find(wid[tri[t]]);
            if (cnt[r] <= limit) { dropF++; dropR.Add(r); continue; }
            for (int k = 0; k < 3; k++) { keep.Add(tri[t + k]); used[tri[t + k]] = true; }
        }
        if (keep.Count > 0) { var anchor = p[keep[0]]; for (int i = 0; i < p.Length; i++) if (!used[i]) p[i] = anchor; }
        Debug.Log($"[GameSceneBuilder] {fid}: 떨어진 작은 덩어리 {dropR.Count}개 · 면 {dropF}개 뺌 (남은 면 {keep.Count / 3})");
        return keep.ToArray();
    }

    // 들여오기 설정: FBX는 재질·애니메이션 없이 (Tripo.cs와 같다), q3 jpg는 tex[3] 크기에 밉 제한을 받지 않게 (손에 든 q3은 '낮음'에서도 줄지 않는다, Docs/텍스처_규칙.md)
    static void ItConfigureImport(string fbx, string jpg, int size)
    {
        var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (mi != null && (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importAnimation || mi.importCameras || mi.importLights || mi.animationType != ModelImporterAnimationType.None))
        {
            mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.importCameras = false; mi.importLights = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.SaveAndReimport();
        }
        var ti = AssetImporter.GetAtPath(jpg) as TextureImporter;
        if (ti != null && (ti.maxTextureSize != size || !ti.sRGBTexture || !ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Compressed || ti.mipmapLimitGroupName != "" || !ti.ignoreMipmapLimit))
        {
            ti.maxTextureSize = size; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.textureCompression = TextureImporterCompression.Compressed;
            ti.mipmapLimitGroupName = ""; ti.ignoreMipmapLimit = true;
            ti.SaveAndReimport();
        }
    }

    // ---------- 만들기 ----------

    // 아이템 하나를 만든다 (원본 → 품질별 판 → 재질 → 스테이징 프리팹). 한 번에 하나씩: 편집기 메인 스레드를 오래 붙잡지 않게
    public static string ItBuild(string item)
    {
        string tag = $"[GameSceneBuilder] Tripo 아이템 {item}: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) return ItLogWarn(tag + "플레이 중에는 만들지 않는다");
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return ItLogWarn(tag + "스크립트 컴파일이나 에셋 들여오기가 끝난 뒤에 다시");
        var s = ItLoad(item);
        if (s == null) return ItLogWarn(tag + $"{ItDir(item)}/spec.json 없음");
        if (s.targets == null || s.targets.Length < 4 || s.tex == null || s.tex.Length < 4) return ItLogWarn(tag + "spec.json의 targets·tex는 4칸 (q0~q3)");
        string fid = ItId(item), q3Dir = $"{ItDir(item)}/{LpTierDir[3]}";
        string fbx = $"{q3Dir}/{fid}_q3.fbx", jpg = $"{q3Dir}/{fid}_q3_diff.jpg";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(fbx) == null) return ItLogWarn(tag + fbx + " 없음");
        if (!File.Exists(jpg)) return ItLogWarn(tag + jpg + " 없음");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        ItConfigureImport(fbx, jpg, s.tex[3]);
        ItRegister(item, s);
        string made = TtMake(fid, new[] { s.targets[0], s.targets[1], s.targets[2] });
        string q3 = ItFinishQ3(item, s);
        string clamp = ItClampBand(item, s);
        if (clamp != "") q3 += " / " + clamp;
        string mats = ItMaterials(item, s);
        string pre = ItPrefab(item, s);
        ItemVisuals.ClearTripoCache();
        string log = tag + made + " / q3: " + q3 + " / " + mats + " / " + pre + $" ({sw.ElapsedMilliseconds} ms)";
        Debug.Log(log);
        return log;
    }

    // 프리팹만 다시 (spec.json의 fit·pin·label·grips·shapes·marks를 고친 뒤. euler·targets·tex·cut을 고쳤으면 ItBuild)
    public static string ItRefit(string item)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return ItLogWarn("[GameSceneBuilder] Tripo 아이템: 플레이 중에는 하지 않는다");
        var s = ItLoad(item);
        if (s == null) return ItLogWarn($"[GameSceneBuilder] Tripo 아이템 {item}: spec.json 없음");
        string r = ItPrefab(item, s);
        ItemVisuals.ClearTripoCache();
        Debug.Log($"[GameSceneBuilder] Tripo 아이템 {item}: " + r);
        return r;
    }

    static string ItLogWarn(string msg) { Debug.LogWarning(msg); return msg; }

    // 매우 높음 판: TtMake가 쓴 돌린 원본(_q3.asset, 뚜껑을 뗐으면 _q3_part.asset과 둘)을 targets[3]으로 줄이고 TtSaveMesh로 다시 쓴다.
    // 뗀 모델은 본체와 뗀 부분을 합쳐 줄인 뒤 같은 상자로 다시 나눈다 (따로 줄이면 경계가 벌어진다). 법선 0·NaN은 ItCheck가 잡는다
    static string ItFinishQ3(string item, ItSpec s)
    {
        string fid = ItId(item), q3Dir = $"{ItDir(item)}/{LpTierDir[3]}";
        string mp = $"{q3Dir}/{fid}_q3.asset", pp = $"{q3Dir}/{fid}_q3_part.asset";
        var body = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
        if (body == null) return "_q3.asset 없음";
        bool cut = ItHasCut(s);
        var part = cut ? AssetDatabase.LoadAssetAtPath<Mesh>(pp) : null;
        var p = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var tri = new List<int>();
        foreach (var m in new[] { body, part })
        {
            if (m == null) continue;
            int o = p.Count;
            p.AddRange(m.vertices); n.AddRange(m.normals); u.AddRange(m.uv);
            foreach (int i in m.triangles) tri.Add(o + i);
        }
        int before = tri.Count / 3, target = s.targets[3];
        string how = "줄이지 않음";
        if (target > 0 && before > target * 1.15f)
        {
            var pa = p.ToArray(); var na = n.ToArray();
            var simp = new TtSimplifier(pa, u.ToArray(), tri.ToArray(), false, null);
            simp.Run(target);
            var idx = simp.Triangles();
            var map = new Dictionary<int, int>(); var p2 = new List<Vector3>(); var n2 = new List<Vector3>(); var u2 = new List<Vector2>(); var t2 = new List<int>(idx.Length);
            foreach (int w0 in idx)
            {
                if (!map.TryGetValue(w0, out int w))
                {
                    w = p2.Count; map[w0] = w;
                    p2.Add(pa[w0]); n2.Add(simp.Normal(w0, na[w0])); u2.Add(u[w0]);
                }
                t2.Add(w);
            }
            p = p2; n = n2; u = u2; tri = t2;
            how = $"{before} → {tri.Count / 3}";
        }
        if (!cut || part == null)
        {
            TtSaveMesh(mp, fid + "_q3", p, n, u, tri);
            return how;
        }
        if (!ItFitTable.ContainsKey(fid)) ItFitTable[fid] = ItSolveFit(p, s);
        var bodyT = new List<int>(); var partT = new List<int>();
        for (int i = 0; i + 2 < tri.Count; i += 3)
            (ItInCut(s, fid, p[tri[i]]) && ItInCut(s, fid, p[tri[i + 1]]) && ItInCut(s, fid, p[tri[i + 2]]) ? partT : bodyT).AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
        TtSaveMesh(mp, fid + "_q3", p, n, u, bodyT);
        TtSaveMesh(pp, fid + "_q3_part", p, n, u, partT);
        return how + $", 뗀 부분 {partT.Count / 3}면";
    }

    // 판마다 재질 M_item_<id>_q{n}.mat (아이템 폴더 안: Assets/Materials/Game에 두면 그 폴더의 다른 세션 재질 변경과 함께 커밋되기 쉽다).
    // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장하므로 102동 재질 메뉴(TripoAptMakeMaterials)와 같은 정리를 먼저 하고, 재질 파일만 저장한다
    static string ItMaterials(string item, ItSpec s)
    {
        string fid = ItId(item), dir = ItDir(item);
        var texPaths = new string[4]; var lost = new List<string>(); int fresh = 0;
        for (int q = 0; q < 4; q++)
        {
            texPaths[q] = q < 3 ? $"{dir}/{LpTierDir[q]}/{fid}_q{q}_diff.png" : $"{dir}/{LpTierDir[3]}/{fid}_q3_diff.jpg";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPaths[q]) == null) lost.Add(texPaths[q]);
            if (AssetDatabase.GetMainAssetTypeAtPath($"{dir}/M_{fid}_q{q}.mat") == null) fresh++;
        }
        if (lost.Count > 0) return "재질 못 만듦 (텍스처 없음: " + string.Join(", ", lost) + ")";
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0)
                Debug.LogWarning($"[GameSceneBuilder] Tripo 아이템 {item} 재질: 저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개 (새 재질 파일 때문에 유니티가 전체 저장을 하면 같이 저장될 수 있습니다): " + string.Join(", ", dirtyOthers));
            Debug.Log($"[GameSceneBuilder] Tripo 아이템 {item} 재질 만들기 전 정리: " + KPrecleanMaterials("item_" + item));
        }
        bool keepWas = kKeepMaterials;
        var made = new List<Material>();
        kKeepMaterials = false;
        try
        {
            for (int q = 0; q < 4; q++)
            {
                var m = LoadOrCreate($"M_{fid}_q{q}", Shader.Find("Universal Render Pipeline/Lit"), dir);
                made.Add(m);
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texPaths[q]);
                var tint = new Color(s.tint, s.tint, s.tint);
                m.SetTexture("_BaseMap", albedo); m.SetTexture("_MainTex", albedo);
                m.SetColor("_BaseColor", tint); m.SetColor("_Color", tint);
                m.SetFloat("_Smoothness", s.smoothness); m.SetFloat("_Metallic", s.metallic);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
        }
        finally
        {
            kKeepMaterials = keepWas;
            foreach (var m in made) { kCreated.Remove(m); kWritten.Remove(m); } // 다음 '씬만 생성'이 이 재질을 이번에 쓴 것으로 보지 않게 (TripoAptMakeMaterials와 같다)
        }
        return $"재질 4개 (새로 {fresh}개)";
    }

    // ---------- 프리팹 ----------

    // 라벨 띠 자리(y0~y1)에서 판마다 q3 원 반지름보다 바깥으로 나온 꼭짓점을 그 반지름으로 눌러 넣는다 (줄인 판 q0~q2는 몇 mm 튀어나온다).
    // 그래야 라벨을 q3 표면 바로 위(gap)에 붙여도 어느 판에서도 라벨을 뚫지 않는다: 라벨이 스티커처럼 얇게 보인다 (2026-11-29 사용자 "통조림 라벨이 휴지심 끼운 듯").
    // 판 메시 에셋을 고치고 그 에셋만 저장한다. label.y0·y1·center를 고쳤으면 ItBuild (ItRefit은 판을 다시 누르지 않는다)
    static string ItClampBand(string item, ItSpec s)
    {
        if (!ItHasLabel(s)) return "";
        var ms = ItTierMeshes(item, "");
        if (ms[3] == null) return "라벨 누르기: q3 없음";
        var src = new List<Vector3>(ms[3].vertices);
        var parts = ItHasCut(s) ? ItTierMeshes(item, "_part") : null;
        if (parts != null && parts[3] != null) src.AddRange(parts[3].vertices);
        var f = ItSolveFit(src, s);
        var L = s.label; int a = ItAxis(L.axis); var A = ItUnit(a); var c0 = ItV(L.center, Vector3.zero);
        // 원은 ItPrefab과 같은 점들(q3 본체 + 뗀 부분 q3)에서
        var band = new List<Vector3>();
        foreach (var w in ItItemPoints(f, ms[3], parts != null ? parts[3] : null)) if (w[a] >= L.y0 && w[a] <= L.y1 && (L.rLimit <= 0f || ItPerp(w, c0, A).magnitude <= L.rLimit)) band.Add(w);
        if (!ItCircle(band, A, out var c, out var r)) return "라벨 누르기: q3 띠 자리 꼭짓점 부족";
        var notes = new List<string>();
        var all = new List<Mesh>(ms); if (parts != null) all.AddRange(parts);
        for (int j = 0; j < all.Count; j++)
        {
            var m = all[j]; if (m == null) continue;
            string nm = j < 4 ? $"q{j}" : $"뗀 q{j - 4}";
            var v = m.vertices; var tri = m.triangles;
            var w = new Vector3[v.Length]; for (int i = 0; i < v.Length; i++) w[i] = v[i] * f.k + f.off;
            // 누를 꼭짓점: 띠 자리 안의 것은 모두, 띠 자리를 지나는 면의 바깥 꼭짓점은 rLimit 안의 것 (rLimit이 없으면 ItBandPush 이하로 나온 것). 깡통 테·배터리 어깨는 조금 눌리고, 붕대 끝자락처럼 rLimit 밖은 그대로
            var push = new bool[v.Length];
            for (int i = 0; i < v.Length; i++) if (w[i][a] >= L.y0 && w[i][a] <= L.y1) push[i] = true;
            for (int t = 0; t + 2 < tri.Length; t += 3)
            {
                float lo = Mathf.Min(w[tri[t]][a], Mathf.Min(w[tri[t + 1]][a], w[tri[t + 2]][a])), hi = Mathf.Max(w[tri[t]][a], Mathf.Max(w[tri[t + 1]][a], w[tri[t + 2]][a]));
                if (hi < L.y0 || lo > L.y1) continue;
                for (int e = 0; e < 3; e++) { int i = tri[t + e]; if (L.rLimit > 0f ? ItPerp(w[i], c0, A).magnitude <= L.rLimit : ItPerp(w[i], c, A).magnitude <= r + ItBandPush) push[i] = true; }
            }
            int moved = 0; float worst = 0f;
            for (int i = 0; i < v.Length; i++)
            {
                if (!push[i]) continue;
                if (L.rLimit > 0f && ItPerp(w[i], c0, A).magnitude > L.rLimit) continue;
                var d = ItPerp(w[i], c, A); float dr = d.magnitude;
                if (dr <= r || dr < 1e-6f) continue;
                worst = Mathf.Max(worst, dr - r);
                w[i] += d * (r / dr - 1f);
                v[i] = (w[i] - f.off) / f.k; moved++;
            }
            if (moved > 0)
            {
                m.vertices = v; m.RecalculateBounds();
                EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            }
            float over = ItSlabMaxR(w, tri, a, A, c, L.y0, L.y1, c0, L.rLimit) - r; // 눌러 넣은 뒤에도 띠 자리 면이 원 밖으로 나온 만큼
            if (moved > 0 || over > 0.0002f) notes.Add($"{nm} {moved}개 (최대 {worst * 1000f:F1} mm)" + (over > 0.0002f ? $", 남은 튀어나옴 {over * 1000f:F2} mm" : ""));
        }
        return $"라벨 자리 원 반지름 {r * 1000f:F1} mm" + (notes.Count > 0 ? ", 눌러 넣음 " + string.Join(", ", notes) : "");
    }

    // label.rLimit이 없을 때 띠 자리를 지나는 면의 바깥 꼭짓점을 누르는 한도 (m). 그보다 멀리 나온 꼭짓점은 일부러 띠 밖에 둔다
    const float ItBandPush = 0.002f;

    // 면을 띠 자리(축 좌표 y0~y1)로 잘라 낸 조각들의 축에서 가장 먼 거리 (거리는 면 위에서 볼록이라 잘린 다각형의 꼭짓점에서 가장 크다).
    // rLimit 밖 꼭짓점이 있는 면(붕대 끝자락)은 뺀다. 라벨 반지름이 꼭짓점만이 아니라 면까지 덮게 (2026-11-29 검토: 통조림 q0의 테에서 테까지 긴 면)
    static float ItSlabMaxR(Vector3[] w, int[] tri, int a, Vector3 A, Vector3 c, float y0, float y1, Vector3 c0, float rLimit)
    {
        float best = 0f;
        var poly = new List<Vector3>(8); var tmp = new List<Vector3>(8);
        for (int t = 0; t + 2 < tri.Length; t += 3)
        {
            var p0 = w[tri[t]]; var p1 = w[tri[t + 1]]; var p2 = w[tri[t + 2]];
            float lo = Mathf.Min(p0[a], Mathf.Min(p1[a], p2[a])), hi = Mathf.Max(p0[a], Mathf.Max(p1[a], p2[a]));
            if (hi < y0 || lo > y1) continue;
            if (rLimit > 0f && (ItPerp(p0, c0, A).magnitude > rLimit || ItPerp(p1, c0, A).magnitude > rLimit || ItPerp(p2, c0, A).magnitude > rLimit)) continue;
            poly.Clear(); poly.Add(p0); poly.Add(p1); poly.Add(p2);
            for (int side = 0; side < 2 && poly.Count > 0; side++)
            {
                tmp.Clear();
                for (int i = 0; i < poly.Count; i++)
                {
                    var P = poly[i]; var Q = poly[(i + 1) % poly.Count];
                    float dp = side == 0 ? P[a] - y0 : y1 - P[a], dq = side == 0 ? Q[a] - y0 : y1 - Q[a];
                    if (dp >= 0f) tmp.Add(P);
                    if ((dp >= 0f) != (dq >= 0f)) tmp.Add(Vector3.Lerp(P, Q, dp / (dp - dq)));
                }
                var sw = poly; poly = tmp; tmp = sw;
            }
            foreach (var P in poly) best = Mathf.Max(best, ItPerp(P, c, A).magnitude);
        }
        return best;
    }

    static Mesh[] ItTierMeshes(string item, string suffix)
    {
        string fid = ItId(item), dir = ItDir(item);
        var ms = new Mesh[4];
        for (int q = 0; q < 4; q++) ms[q] = AssetDatabase.LoadAssetAtPath<Mesh>($"{dir}/{LpTierDir[q]}/{fid}_q{q}{suffix}.asset");
        return ms;
    }

    static List<Vector3> ItItemPoints(ItFit f, params Mesh[] ms)
    {
        var list = new List<Vector3>();
        foreach (var m in ms) if (m != null) foreach (var v in m.vertices) list.Add(v * f.k + f.off);
        return list;
    }

    // LOD 칸 높이: 아이템이 작아 소품 높이(0.25·0.1·…)로는 가장 좋은 판이 거의 안 보인다. LOD0 = min(0.25, lodK × 크기 m), 마지막 칸은 아주 작게 (멀리서 사라지는 대신 낮음 판)
    static float[] ItLodHeights(ItSpec s, float worldSize)
    {
        float h0 = Mathf.Min(0.25f, Mathf.Max(0.004f, s.lodK * worldSize));
        return new[] { h0, h0 * 0.4f, Mathf.Max(0.0006f, h0 * 0.14f), 0.0005f };
    }

    // 판 넷(LOD 묶음 + QualityLod)을 parent 아래 name 물체로. 자식 q3·q2·q1·q0
    static GameObject ItTierGroup(Transform parent, string name, Mesh[] ms, Material[] mats, ItSpec s, float k, LODGroup sameAs)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        var lods = new LOD[4]; var tiers = new Renderer[4];
        for (int l = 0; l < 4; l++)
        {
            int q = 3 - l;
            var c = new GameObject("q" + q);
            c.transform.SetParent(g.transform, false);
            c.AddComponent<MeshFilter>().sharedMesh = ms[q];
            var r = c.AddComponent<MeshRenderer>();
            r.sharedMaterial = mats[q];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            tiers[q] = r;
        }
        var lg = g.AddComponent<LODGroup>();
        lg.fadeMode = LODFadeMode.None;
        for (int l = 0; l < 4; l++) lods[l] = new LOD(TripoLodHeights[l], new Renderer[] { tiers[3 - l] });
        lg.SetLODs(lods);
        lg.RecalculateBounds();
        // 뗀 부분은 본체와 같은 거리에서 판이 바뀌게 기준점·크기를 본체와 같게 (라디오 콘과 같다, TripoShelterProps.cs)
        if (sameAs != null) { lg.localReferencePoint = sameAs.localReferencePoint; lg.size = sameAs.size; }
        var h = ItLodHeights(s, lg.size * k);
        for (int l = 0; l < 4; l++) lods[l] = new LOD(h[l], new Renderer[] { tiers[3 - l] });
        lg.SetLODs(lods);
        var ql = g.AddComponent<QualityLod>();
        ql.tiers = tiers;
        ql.heights = (float[])h.Clone();
        return g;
    }

    static Transform ItMarker(Transform root, string name, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        var m = new GameObject(name).transform;
        m.SetParent(root, false);
        m.localPosition = pos; m.localRotation = rot; m.localScale = scale;
        return m;
    }

    // 스테이징 프리팹 item_<id>/item_<id>.prefab. 다시 부르면 덮어쓴다 (메시·재질은 이미 있어야 한다)
    static string ItPrefab(string item, ItSpec s)
    {
        string fid = ItId(item), dir = ItDir(item);
        var ms = ItTierMeshes(item, "");
        var mats = new Material[4];
        for (int q = 0; q < 4; q++)
        {
            mats[q] = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/M_{fid}_q{q}.mat");
            if (ms[q] == null || mats[q] == null) return $"프리팹 못 만듦 (q{q} 메시 또는 재질 없음)";
        }
        bool cut = ItHasCut(s);
        var parts = cut ? ItTierMeshes(item, "_part") : null;
        if (cut) foreach (var m in parts) if (m == null) return "프리팹 못 만듦 (뗀 부분 메시 없음)";
        // 배율·자리는 매번 q3에서 다시 잰다 (spec.json의 fit·pin을 고친 뒤 ItRefit만 해도 맞는다)
        var srcPts = new List<Vector3>(ms[3].vertices);
        if (cut) srcPts.AddRange(parts[3].vertices);
        var f = ItSolveFit(srcPts, s);
        var q3Pts = ItItemPoints(f, ms[3], cut ? parts[3] : null);
        var q3B = ItBounds(q3Pts);
        var notes = new List<string>();

        var root = new GameObject(item);
        try
        {
            var model = ItTierGroup(root.transform, ItemVisuals.TripoModelChild, ms, mats, s, f.k, null);
            model.transform.localScale = Vector3.one * f.k;
            model.transform.localPosition = f.off;
            if (cut)
            {
                var holder = new GameObject(string.IsNullOrEmpty(s.cut.parent) ? "Spout" : s.cut.parent).transform;
                holder.SetParent(root.transform, false);
                holder.localScale = Vector3.one * f.k;
                holder.localPosition = f.off;
                ItTierGroup(holder, string.IsNullOrEmpty(s.cut.name) ? "Cap" : s.cut.name, parts, mats, s, f.k, model.GetComponent<LODGroup>());
            }

            // 라벨 띠: 네 판 모두에서 띠 자리의 가장 바깥 꼭짓점 + gap, 다각형 변이 안으로 드는 만큼 키운다
            if (ItHasLabel(s))
            {
                var L = s.label; int a = ItAxis(L.axis); var A = ItUnit(a); var c0 = ItV(L.center, Vector3.zero);
                System.Func<Vector3, bool> inBand = w => w[a] >= L.y0 && w[a] <= L.y1 && (L.rLimit <= 0f || ItPerp(w, c0, A).magnitude <= L.rLimit);
                Vector3 sum = Vector3.zero; int cnt = 0;
                foreach (var w in q3Pts) if (inBand(w)) { sum += w; cnt++; }
                if (cnt < 16) notes.Add("라벨 자리에 꼭짓점이 거의 없음 (label.y0·y1·center 확인)");
                else
                {
                    // 띠 가운데·반지름 = q3 띠 자리에 맞춘 원 (낮은 판은 ItClampBand가 이 반지름 안으로 눌러 두었다). 다각형 변이 안으로 드는 만큼 키운다
                    var band = new List<Vector3>(cnt); foreach (var w in q3Pts) if (inBand(w)) band.Add(w);
                    Vector3 c; float R;
                    if (!ItCircle(band, A, out c, out R))
                    {
                        c = sum / cnt; R = 0f;
                        foreach (var w in ItItemPoints(f, ms[0], ms[1], ms[2], ms[3])) if (inBand(w)) R = Mathf.Max(R, ItPerp(w, c, A).magnitude);
                    }
                    else
                    {
                        // 네 판(뗀 부분 포함)에서 띠 자리를 지나는 면의 가장 바깥 (ItClampBand가 원 반지름 안으로 눌러 두어 보통 원 반지름 그대로)
                        R = 0f; foreach (var w in band) R = Mathf.Max(R, ItPerp(w, c, A).magnitude);
                        var tiers = new List<Mesh>(ms); if (parts != null) tiers.AddRange(parts);
                        foreach (var m in tiers)
                        {
                            if (m == null) continue;
                            var mv = m.vertices; var wv = new Vector3[mv.Length]; for (int i = 0; i < mv.Length; i++) wv[i] = mv[i] * f.k + f.off;
                            R = Mathf.Max(R, ItSlabMaxR(wv, m.triangles, a, A, c, L.y0, L.y1, c0, L.rLimit));
                        }
                    }
                    R = (R + L.gap) / Mathf.Cos(Mathf.PI / ItemVisuals.LabelSegments(item));
                    var basePt = c - A * Vector3.Dot(c, A) + A * L.y0;
                    ItMarker(root.transform, "LabelBand", basePt, Quaternion.FromToRotation(Vector3.up, A), new Vector3(2 * R, L.y1 - L.y0, 2 * R));
                    notes.Add($"라벨 반지름 {R * 1000f:F1} mm");
                }
            }

            // 쥐는 자리 (HeldItems 표의 축·둘째 방향, 새 메시의 단면에서 잰 가운데·반지름)
            foreach (var g in s.grips ?? new ItGripRow[0])
            {
                var hs = g.left ? HeldItems.LeftFlashlight : HeldItems.Get(item);
                var A = (g.axis != null && g.axis.Length >= 3 ? ItV(g.axis, hs.Axis) : hs.Axis).normalized;
                var second = g.second != null && g.second.Length >= 3 ? ItV(g.second, hs.Second) : hs.Second;
                var at = ItV(g.at, hs.Point);
                Vector3 pos = at; float r = g.radius > 0f ? g.radius : hs.Radius;
                if (g.mode != "manual")
                {
                    Vector3 sum = Vector3.zero; var pts = new List<Vector3>();
                    foreach (var w in q3Pts)
                    {
                        if (Mathf.Abs(Vector3.Dot(w - at, A)) > g.half) continue;
                        if (!ItInBox(w, g.windowCenter, g.windowSize)) continue;
                        if (g.rLimit > 0f && ItPerp(w, at, A).magnitude > g.rLimit) continue;
                        pts.Add(w); sum += w;
                    }
                    if (pts.Count < 8) notes.Add($"{g.marker}: 단면 꼭짓점 {pts.Count}개뿐 — 표의 자리 그대로");
                    else
                    {
                        var c = sum / pts.Count;
                        pos = c - A * Vector3.Dot(c - at, A); // 축 방향 자리는 at 그대로
                        if (g.radius <= 0f) { float rs = 0f; foreach (var w in pts) rs += ItPerp(w, pos, A).magnitude; r = rs / pts.Count; }
                    }
                }
                ItMarker(root.transform, g.marker, pos, Quaternion.LookRotation(A, second), Vector3.one * r);
                notes.Add($"{g.marker} {pos.ToString("F3")} r {r * 1000f:F1} mm");
            }

            // 빈 표시 (LightTip·SpoutTip·NeckPlug …)
            foreach (var mk in s.marks ?? new ItMarkRow[0])
            {
                if (string.IsNullOrEmpty(mk.name)) continue;
                var pos = ItV(mk.pos, Vector3.zero);
                if (!string.IsNullOrEmpty(mk.face) && mk.face.Length == 2)
                {
                    int a = ItAxis(mk.face.Substring(1)); bool plus = mk.face[0] == '+';
                    pos[a] = plus ? q3B.max[a] + mk.gap : q3B.min[a] - mk.gap;
                }
                ItMarker(root.transform, mk.name, pos, Quaternion.Euler(ItV(mk.euler, Vector3.zero)), ItV(mk.scale, Vector3.one));
            }

            // WorldOnly 부품 (손에 들면 TripoBuild가 복사하지 않는다) · HeldOnly 부품 (손에 들 때만, 그때 Model은 꺼진다)
            var partGroups = new Dictionary<string, Transform>();
            foreach (var pr in ItPartRows(s))
            {
                var w = pr.Key; string grp = pr.Value;
                if (!partGroups.TryGetValue(grp, out var wo)) { wo = new GameObject(grp).transform; wo.SetParent(root.transform, false); partGroups[grp] = wo; }
                var part = AssetDatabase.LoadAssetAtPath<GameObject>(ItStaging(w.item));
                var pm = part != null ? part.transform.Find(ItemVisuals.TripoModelChild) : null;
                if (pm == null) return $"프리팹 못 만듦 ({grp} {w.item}: {ItStaging(w.item)}의 Model 없음 — ItBuild(\"{w.item}\")를 먼저)";
                var copy = Object.Instantiate(pm.gameObject, wo, false); // 부품 Model의 배율·자리는 이미 이 아이템 좌표
                copy.name = string.IsNullOrEmpty(w.name) ? w.item : w.name;
                notes.Add($"{grp}/{copy.name} ← {w.item}");
            }

            // 손가락 모양
            if (s.shapes != null && s.shapes.Length > 0)
            {
                var gs = new GameObject("GripShapes").transform;
                gs.SetParent(root.transform, false);
                for (int i = 0; i < s.shapes.Length; i++)
                {
                    var sh = s.shapes[i];
                    string kind = sh.kind == "Cylinder" || sh.kind == "Sphere" || sh.kind == "Capsule" ? sh.kind : "Cube";
                    int a = ItAxis(sh.axis); var A = ItUnit(a);
                    var rot = kind == "Cylinder" || kind == "Capsule" ? Quaternion.FromToRotation(Vector3.up, A) : Quaternion.identity;
                    Vector3 pos, scale;
                    if (sh.from == "manual") { pos = ItV(sh.pos, Vector3.zero); rot = Quaternion.Euler(ItV(sh.euler, Vector3.zero)); scale = ItV(sh.scale, Vector3.one * 0.05f); }
                    else
                    {
                        var line = ItV(sh.pos, Vector3.zero);
                        var pts = new List<Vector3>();
                        foreach (var w in q3Pts)
                        {
                            if (!ItInBox(w, sh.windowCenter, sh.windowSize)) continue;
                            if (sh.from == "section" && (w[a] < sh.a0 || w[a] > sh.a1)) continue;
                            if (sh.rLimit > 0f && ItPerp(w, line, A).magnitude > sh.rLimit) continue;
                            pts.Add(w);
                        }
                        if (pts.Count < 8) { notes.Add($"손가락 모양 {i}: 꼭짓점 {pts.Count}개뿐 — 뺌"); continue; }
                        if (sh.from == "section")
                        {
                            Vector3 sum = Vector3.zero; foreach (var w in pts) sum += w;
                            var c = sum / pts.Count;
                            var rs = new List<float>(); foreach (var w in pts) rs.Add(ItPerp(w, c, A).magnitude);
                            rs.Sort();
                            float r = rs[Mathf.Clamp(Mathf.RoundToInt(rs.Count * 0.9f), 0, rs.Count - 1)];
                            pos = c - A * c[a] + A * (sh.a0 + sh.a1) * 0.5f;
                            scale = kind == "Cylinder" || kind == "Capsule" ? new Vector3(2 * r, (sh.a1 - sh.a0) * 0.5f, 2 * r) : new Vector3(2 * r, 2 * r, 2 * r);
                            if (kind == "Cube" || kind == "Sphere") scale[a] = sh.a1 - sh.a0;
                        }
                        else
                        {
                            var b = ItBounds(pts);
                            pos = b.center;
                            if (kind == "Cylinder" || kind == "Capsule")
                            {
                                Vector3 lx = rot * Vector3.right, lz = rot * Vector3.forward;
                                System.Func<Vector3, float> sup = d => Mathf.Abs(d.x) * b.size.x + Mathf.Abs(d.y) * b.size.y + Mathf.Abs(d.z) * b.size.z;
                                scale = new Vector3(sup(lx), b.size[a] * 0.5f, sup(lz));
                            }
                            else scale = b.size;
                        }
                    }
                    ItMarker(gs, kind + "_" + i, pos, rot, scale);
                }
            }

            string path = ItStaging(item);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            return $"프리팹 {path} (배율 {f.k:F4}, 크기 {q3B.size.ToString("F3")} m" + (notes.Count > 0 ? "; " + string.Join("; ", notes) : "") + ")";
        }
        finally { Object.DestroyImmediate(root); }
    }

    // ---------- 내기 · 씬에 놓기 ----------

    // 낸 판의 사본 폴더 (item_<id>/Published). ItBuild·ItRefit은 이 폴더를 쓰지 않는다: 내고 나서 다시 만들어도 게임 모델·표시는 다음 ItPublish까지 그대로
    static string ItPublishedDir(string item) => $"{ItDir(item)}/Published";

    // 사용자가 사진을 통과시킨 뒤에만: 점검(ItCheck)이 통과하면 판 메시·텍스처·재질을 Published 폴더에 복사하고, 스테이징 프리팹을 그 사본을 가리키게 바꿔
    // Resources/Items/<id>.prefab으로 쓴다 (있으면 같은 파일을 덮어써 GUID 유지). 그때의 spec.json도 Published/spec.json으로 남긴다 (모두 만들기 메뉴가 바뀌지 않은 아이템을 건너뛴다).
    // 되돌리기 = Resources/Items/<id>.prefab과 .meta를 지우면 코드 모델로 돌아간다
    public static string ItPublish(string item)
    {
        string tag = $"[GameSceneBuilder] Tripo 아이템 {item} 내기: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) return ItLogWarn(tag + "플레이 중에는 하지 않는다");
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return ItLogWarn(tag + "스크립트 컴파일이나 에셋 들여오기가 끝난 뒤에 다시");
        if (!ItemDatabase.Items.ContainsKey(item)) return ItLogWarn(tag + "게임 아이템 id가 아니다 (다른 아이템의 WorldOnly 부품은 그 아이템을 낼 때 함께 복사된다)");
        string check = ItCheck(item);
        if (check.StartsWith("FAIL", System.StringComparison.Ordinal)) return ItLogWarn(tag + "점검을 통과하지 못해 내지 않음 — " + check);
        if (!AssetDatabase.IsValidFolder(ItPublishDir)) return ItLogWarn(tag + ItPublishDir + " 폴더 없음");
        string pub = ItPublishedDir(item);
        if (!AssetDatabase.IsValidFolder(pub)) AssetDatabase.CreateFolder(ItDir(item), "Published");
        string dest = $"{ItPublishDir}/{item}.prefab";
        var remap = new Dictionary<Object, Object>();
        var go = PrefabUtility.LoadPrefabContents(ItStaging(item));
        try
        {
            var mfs = go.GetComponentsInChildren<MeshFilter>(true);
            var rs = go.GetComponentsInChildren<Renderer>(true);
            // 새 재질 파일이 생기면 URP가 전체 저장을 하므로 ItMaterials와 같은 정리를 먼저
            bool freshMat = false;
            foreach (var r in rs) foreach (var m in r.sharedMaterials) if (m != null && AssetDatabase.GetMainAssetTypeAtPath($"{pub}/{Path.GetFileName(AssetDatabase.GetAssetPath(m))}") == null) freshMat = true;
            if (freshMat)
            {
                var dirtyOthers = KDirtyNonMaterialAssets();
                if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개 (새 재질 파일 때문에 함께 저장될 수 있습니다): " + string.Join(", ", dirtyOthers));
                Debug.Log(tag + "재질 복사 전 정리: " + KPrecleanMaterials("item_pub_" + item));
            }
            foreach (var mf in mfs) if (mf.sharedMesh != null) mf.sharedMesh = (Mesh)ItPublishCopy(mf.sharedMesh, pub, remap);
            foreach (var r in rs)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = (Material)ItPublishCopy(mats[i], pub, remap);
                r.sharedMaterials = mats;
            }
            // 사본만 가리키는지 (스테이징 판을 하나라도 가리키면 내지 않는다)
            foreach (var mf in mfs) if (mf.sharedMesh != null && !AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith(pub + "/", System.StringComparison.Ordinal)) return ItLogWarn(tag + "메시 사본을 만들지 못함: " + AssetDatabase.GetAssetPath(mf.sharedMesh));
            foreach (var r in rs) foreach (var m in r.sharedMaterials) if (m != null && !AssetDatabase.GetAssetPath(m).StartsWith(pub + "/", System.StringComparison.Ordinal)) return ItLogWarn(tag + "재질 사본을 만들지 못함: " + AssetDatabase.GetAssetPath(m));
            PrefabUtility.SaveAsPrefabAsset(go, dest);
        }
        finally { PrefabUtility.UnloadPrefabContents(go); }
        File.Copy($"{ItDir(item)}/spec.json", $"{pub}/spec.json", true);
        AssetDatabase.ImportAsset($"{pub}/spec.json");
        var sPub = ItLoad(item);
        foreach (var pr in ItPartRows(sPub))
            {
                var w = pr.Key;
                if (File.Exists($"{ItDir(w.item)}/spec.json"))
                {
                    File.Copy($"{ItDir(w.item)}/spec.json", $"{pub}/{w.item}.spec.json", true);
                    AssetDatabase.ImportAsset($"{pub}/{w.item}.spec.json");
                }
            }
        ItemVisuals.ClearTripoCache();
        string log = tag + dest + $" (사본 {remap.Count}개 → {pub}; " + check + ")";
        Debug.Log(log);
        return log;
    }

    // 낸 판의 사본 하나 (같은 파일 이름으로 Published 폴더에). 있으면 내용을 덮어써 GUID를 지킨다. 재질은 텍스처도 사본을 가리키게 바꾼다
    static Object ItPublishCopy(Object src, string pub, Dictionary<Object, Object> remap)
    {
        if (remap.TryGetValue(src, out var done)) return done;
        string sp = AssetDatabase.GetAssetPath(src);
        if (string.IsNullOrEmpty(sp) || sp.StartsWith(pub + "/", System.StringComparison.Ordinal)) { remap[src] = src; return src; }
        string dp = $"{pub}/{Path.GetFileName(sp)}";
        Object dst;
        if (src is Texture2D)
        {
            bool isNew = AssetDatabase.GetMainAssetTypeAtPath(dp) == null;
            if (isNew) AssetDatabase.CopyAsset(sp, dp); // 들여오기 설정(.meta)까지 복사
            else
            {
                File.Copy(sp, dp, true);
                AssetDatabase.ImportAsset(dp, ImportAssetOptions.ForceUpdate);
                var si = AssetImporter.GetAtPath(sp) as TextureImporter; var di = AssetImporter.GetAtPath(dp) as TextureImporter;
                if (si != null && di != null)
                {
                    di.maxTextureSize = si.maxTextureSize; di.sRGBTexture = si.sRGBTexture; di.mipmapEnabled = si.mipmapEnabled; di.textureCompression = si.textureCompression;
                    di.alphaSource = si.alphaSource; di.mipmapLimitGroupName = si.mipmapLimitGroupName; di.ignoreMipmapLimit = si.ignoreMipmapLimit;
                    di.SaveAndReimport();
                }
            }
            dst = AssetDatabase.LoadAssetAtPath<Texture2D>(dp);
        }
        else
        {
            var old = AssetDatabase.LoadAssetAtPath(dp, src.GetType());
            if (old == null) { AssetDatabase.CopyAsset(sp, dp); old = AssetDatabase.LoadAssetAtPath(dp, src.GetType()); }
            else { EditorUtility.CopySerialized(src, old); EditorUtility.SetDirty(old); }
            dst = old;
            if (dst is Material m)
            {
                foreach (var prop in new[] { "_BaseMap", "_MainTex" })
                {
                    var t = m.HasProperty(prop) ? m.GetTexture(prop) : null;
                    if (t != null) m.SetTexture(prop, (Texture)ItPublishCopy(t, pub, remap));
                }
                EditorUtility.SetDirty(m);
                kCreated.Remove(m); kWritten.Remove(m);
            }
            if (dst != null) AssetDatabase.SaveAssetIfDirty(dst);
        }
        if (dst == null) dst = src; // 복사 실패: 부르는 쪽 확인에서 걸린다
        remap[src] = dst;
        return dst;
    }

    // 낸 뒤로 spec.json이 바뀌지 않았는가 (모두 만들기 메뉴가 건너뛴다. ItBuild를 직접 부르면 그래도 만든다: 스테이징만 바뀌고 낸 사본은 그대로)
    static bool ItUnchangedSincePublish(string item)
    {
        string a = $"{ItDir(item)}/spec.json", b = $"{ItPublishedDir(item)}/spec.json";
        if (!(File.Exists(a) && File.Exists(b) && File.ReadAllText(a) == File.ReadAllText(b))) return false;
        var s = ItLoad(item); // WorldOnly·HeldOnly 부품의 spec.json만 바뀌어도 다시 만든다
        foreach (var pr in ItPartRows(s))
            {
                var w = pr.Key;
                string pa = $"{ItDir(w.item)}/spec.json", pb = $"{ItPublishedDir(item)}/{w.item}.spec.json";
                if (!File.Exists(pa) || !File.Exists(pb) || File.ReadAllText(pa) != File.ReadAllText(pb)) return false;
            }
        return true;
    }

    // 씬 소품으로 아이템 모델을 놓는다 (선반 위 통조림 등, 설계 결정 4): 낸 프리팹의 Model만 복사한다. 없으면 null (부르는 쪽이 예전 도형을 그대로 둔다).
    // 라벨이 있는 아이템은 Model만으로는 글씨가 없다: 그런 소품은 ItemVisuals.Build(id, transform)을 부르는 작은 런타임 컴포넌트로 (나중 단계)
    public static GameObject ItPlace(Transform holder, string item)
    {
        if (holder == null) return null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ItPublishDir}/{item}.prefab");
        var model = prefab != null ? prefab.transform.Find(ItemVisuals.TripoModelChild) : null;
        if (model == null) return null;
        var go = Object.Instantiate(model.gameObject, holder, false);
        go.name = ItemVisuals.TripoModelChild;
        // LOD 묶음은 정적 묶기에서 뺀다 (TripoSwapRenderers와 같다: 묶으면 네 판의 꼭짓점이 묶음 버퍼에 복사된다)
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccludeeStatic);
        return go;
    }

    // ---------- 점검 ----------

    // 스테이징 프리팹 점검. 맨 앞이 "FAIL"이면 내지 않는다 (ItPublish). 실패: 프리팹·판·재질·표시 빠짐, 법선 0·NaN, 크기·자리가 spec.json과 다름.
    // 알림만: 열린 가장자리(구멍) 수 (아이템은 던지면 아무 자세로나 눕는다), 판 삼각형 수가 차례대로 줄지 않음, q3 텍스처 밉 제한 설정
    public static string ItCheck(string item)
    {
        var fail = new List<string>(); var warn = new List<string>(); var info = new List<string>();
        var s = ItLoad(item);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ItStaging(item));
        if (s == null) fail.Add("spec.json 없음");
        if (prefab == null) fail.Add("스테이징 프리팹 없음 (ItBuild)");
        if (s != null && prefab != null)
        {
            var model = prefab.transform.Find(ItemVisuals.TripoModelChild);
            var ql = model != null ? model.GetComponent<QualityLod>() : null;
            if (model == null || model.GetComponent<LODGroup>() == null || ql == null || ql.tiers == null || ql.tiers.Length < 4) fail.Add("Model(LODGroup + QualityLod 판 넷) 없음");
            else
            {
                var groups = new List<QualityLod> { ql }; var labels = new List<string> { "본체" };
                if (ItHasCut(s))
                {
                    var capPath = $"{(string.IsNullOrEmpty(s.cut.parent) ? "Spout" : s.cut.parent)}/{(string.IsNullOrEmpty(s.cut.name) ? "Cap" : s.cut.name)}";
                    var cap = prefab.transform.Find(capPath);
                    var cq = cap != null ? cap.GetComponent<QualityLod>() : null;
                    if (cq == null || cq.tiers == null || cq.tiers.Length < 4) fail.Add(capPath + " 없음");
                    else { groups.Add(cq); labels.Add(capPath); }
                }
                foreach (var grpName in new[] { "WorldOnly", "HeldOnly" })
                {
                    var woT = prefab.transform.Find(grpName);
                    if (woT != null)
                        foreach (Transform c in woT)
                        {
                            var wq = c.GetComponent<QualityLod>();
                            if (wq == null || wq.tiers == null || wq.tiers.Length < 4) fail.Add(grpName + "/" + c.name + " 판 넷 없음");
                            else { groups.Add(wq); labels.Add(grpName + "/" + c.name); }
                        }
                }
                // WorldOnly·HeldOnly 부품 복사본이 지금 그 부품의 스테이징 모델과 같은 배율·자리인가 (부품 spec만 고치고 이 아이템을 다시 안 만들면 다르다)
                foreach (var pr in ItPartRows(s))
                {
                    var w = pr.Key; string grp = pr.Value;
                    var copy = prefab.transform.Find(grp + "/" + (string.IsNullOrEmpty(w.name) ? w.item : w.name));
                    var part = AssetDatabase.LoadAssetAtPath<GameObject>(ItStaging(w.item));
                    var pm = part != null ? part.transform.Find(ItemVisuals.TripoModelChild) : null;
                    if (copy == null || pm == null) { fail.Add($"{grp} {w.item} 없음 (ItBuild(\"{w.item}\") 뒤 ItRefit(\"{item}\"))"); continue; }
                    if ((copy.localPosition - pm.localPosition).magnitude > 0.0005f || (copy.localScale - pm.localScale).magnitude > 0.0005f)
                        fail.Add($"{grp}/{copy.name}가 {w.item}의 지금 모델과 다름 — ItRefit(\"{item}\")");
                }
                for (int gi = 0; gi < groups.Count; gi++)
                {
                    var g = groups[gi]; string label = labels[gi];
                    var counts = new int[4];
                    for (int q = 0; q < 4; q++)
                    {
                        var r = g.tiers[q];
                        var mf = r != null ? r.GetComponent<MeshFilter>() : null;
                        var mesh = mf != null ? mf.sharedMesh : null;
                        if (mesh == null) { fail.Add($"{label} q{q} 메시 없음"); continue; }
                        if (r.sharedMaterial == null || r.sharedMaterial.GetTexture("_BaseMap") == null) fail.Add($"{label} q{q} 재질·텍스처 없음");
                        counts[q] = (int)(mesh.GetIndexCount(0) / 3);
                        int bad = 0; foreach (var nv in mesh.normals) { float l = nv.sqrMagnitude; if (float.IsNaN(l) || l < 1e-8f) bad++; }
                        if (bad > 0) fail.Add($"{label} q{q} 법선 0·NaN {bad}개 (블룸 번쩍임)");
                        int open = ItOpenEdges(mesh);
                        if (open > 0) warn.Add($"{label} q{q} 열린 가장자리 {open}개");
                    }
                    info.Add($"{label} 삼각형 {counts[0]}·{counts[1]}·{counts[2]}·{counts[3]}");
                    if (!(counts[0] < counts[1] && counts[1] < counts[2] && counts[2] <= counts[3])) warn.Add($"{label} 판 삼각형 수가 차례대로 늘지 않음");
                }
                // 크기·자리 (q3, 아이템 좌표)
                var m3 = ql.tiers[3] != null ? ql.tiers[3].GetComponent<MeshFilter>().sharedMesh : null;
                if (m3 != null)
                {
                    var src = new List<Vector3>(m3.vertices);
                    if (ItHasCut(s)) { var parts = ItTierMeshes(item, "_part"); if (parts[3] != null) src.AddRange(parts[3].vertices); }
                    var f = new ItFit { k = model.localScale.x, off = model.localPosition };
                    var b = ItBounds(ItItemPoints(f, m3));
                    info.Add($"크기 {b.size.ToString("F3")} m, 바닥 y {b.min.y:F4}");
                    // 프리팹의 배율·자리가 지금 spec.json(fit·pin)으로 잰 값과 같은가 (spec.json을 고치고 ItRefit을 안 했으면 다르다)
                    var want = ItSolveFit(src, s);
                    float dk = Mathf.Abs(want.k / Mathf.Max(1e-6f, f.k) - 1f), doff = (want.off - f.off).magnitude;
                    if (dk > 0.01f || doff > 0.001f) fail.Add($"크기·자리가 spec.json과 다름 (배율 차 {dk * 100f:F1} %, 자리 차 {doff * 1000f:F1} mm) — ItRefit");
                    // 뗀 부분(연료통 뚜껑): 판마다 있어야 하고(면 20개 이상), 꼭짓점의 90 % 이상이 cut 상자(+2 mm) 안이어야 한다.
                    // 상자가 빗나가면 뚜껑이 비거나 몸통 조각이 뚜껑으로 떨어져 나와 붓기에서 함께 사라진다.
                    // 붓기는 손에 든 모델(늘 q3, ItemVisuals.TripoBuild)에서만 뚜껑을 감추므로 q3만 실패, 낮은 판은 알림 (작은 뚜껑은 줄인 판에서 몸통 면과 합쳐져 떼어지지 않는다, 2026-11-29)
                    if (ItHasCut(s))
                    {
                        var parts = ItTierMeshes(item, "_part");
                        var grow = new[] { s.cut.size[0] + 0.004f, s.cut.size[1] + 0.004f, s.cut.size[2] + 0.004f };
                        for (int q = 0; q < 4; q++)
                        {
                            int pt = parts[q] != null ? (int)(parts[q].GetIndexCount(0) / 3) : 0;
                            var bad = q == 3 ? fail : warn;
                            if (pt < 20) { bad.Add($"뗀 부분 q{q} {(parts[q] == null ? "메시 없음" : "면 " + pt + "개뿐")} (cut 상자 확인)"); continue; }
                            var pp = ItItemPoints(f, parts[q]); int inside = 0;
                            foreach (var w in pp) if (ItInBox(w, s.cut.center, grow)) inside++;
                            float frac = inside / (float)Mathf.Max(1, pp.Count);
                            if (frac < 0.9f) bad.Add($"뗀 부분 q{q}: 꼭짓점의 {frac * 100f:F0} %만 cut 상자 안");
                        }
                    }
                }
                // q3 텍스처: 손에 든 판은 밉 제한을 받지 않아야 한다
                var ti = AssetImporter.GetAtPath($"{ItDir(item)}/{LpTierDir[3]}/{ItId(item)}_q3_diff.jpg") as TextureImporter;
                if (ti == null) fail.Add("q3 텍스처 없음");
                else if (!ti.ignoreMipmapLimit || ti.mipmapLimitGroupName != "") warn.Add("q3 텍스처가 밉 제한을 받는다 (Ignore Mipmap Limit 꺼짐 또는 묶음 있음)");
            }
            // 표시
            var need = new List<string>();
            if (ItHasLabel(s)) need.Add("LabelBand");
            foreach (var g in s.grips ?? new ItGripRow[0]) need.Add(g.marker);
            foreach (var mk in s.marks ?? new ItMarkRow[0]) if (!string.IsNullOrEmpty(mk.name)) need.Add(mk.name);
            if (s.shapes != null && s.shapes.Length > 0) need.Add("GripShapes");
            if (ItRequired.TryGetValue(item, out var req)) foreach (var n in req) if (!need.Contains(n)) need.Add(n);
            foreach (var n in need) if (prefab.transform.Find(n) == null) fail.Add("표시 없음: " + n);
            var gsT = prefab.transform.Find("GripShapes");
            if (gsT != null) info.Add($"손가락 모양 {gsT.childCount}개");
        }
        string head = fail.Count > 0 ? "FAIL " + string.Join("; ", fail) : "OK";
        string rep = head + (warn.Count > 0 ? " | 알림: " + string.Join("; ", warn) : "") + (info.Count > 0 ? " | " + string.Join("; ", info) : "");
        return rep;
    }

    // 아이템마다 꼭 있어야 하는 표시 (런타임 코드가 이름으로 찾는다)
    static readonly Dictionary<string, string[]> ItRequired = new Dictionary<string, string[]>
    {
        { "flashlight", new[] { "LightTip", "GripPointL" } },          // PlayerHands.Init: 불빛 자리, 왼손 손잡이
        { "fuel", new[] { "SpoutTip", "Spout/Cap", "NeckPlug" } },      // Generator.Pour: 주둥이 끝, 뚜껑 감추기, 연 목 안
        { "canned_food", new[] { "LabelBand" } }, { "battery", new[] { "LabelBand" } }, { "bandage", new[] { "LabelBand" } },
        { "flint_lighter", new[] { "FlameTip", "WorldOnly/Flint" } },   // PlayerHands.AddLighterFlame: 불꽃 자리, 바닥의 부싯돌 (2026-11-30)
        { "medkit", new[] { "LabelPlate" } },                         // ItemVisuals.Overlay: 앞면 '구급상자' 표지판
        { "band_strong", new[] { "GripPoint", "HeldOnly/Loop" } },      // 손에 든 고무줄: 양 끝 다리를 쥐는 자리, 늘어진 고리 (2026-12-05)
        { "grip_cloth", new[] { "GripPoint" } },
        { "winter_coat", new[] { "GripPoint", "HeldOnly/Draped" } },    // 손에 걸친 외투 (2026-12-05)                        // 천 감개: 구멍에 손가락을 넣어 쥐는 벽 (2026-12-05)
    };

    // 한 면에만 쓰이는 가장자리 수 (같은 자리 꼭짓점은 하나로: UV 이음매는 구멍이 아니다)
    static int ItOpenEdges(Mesh m)
    {
        var v = m.vertices; var t = m.triangles;
        var id = new int[v.Length]; var map = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < v.Length; i++)
        {
            var key = Vector3Int.RoundToInt(v[i] * 100000f);
            if (!map.TryGetValue(key, out int p)) { p = map.Count; map[key] = p; }
            id[i] = p;
        }
        var edges = new Dictionary<long, int>();
        for (int i = 0; i + 2 < t.Length; i += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = id[t[i + e]], b = id[t[i + (e + 1) % 3]];
                if (a == b) continue;
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                edges.TryGetValue(key, out int c); edges[key] = c + 1;
            }
        int open = 0; foreach (var c in edges.Values) if (c == 1) open++;
        return open;
    }

    // ---------- 사진 (전후 비교) ----------

    // 아이템마다 코드 모델·Tripo 모델(스테이징 프리팹이 있으면 그것, 없으면 낸 프리팹)을 같은 자리에서 찍는다: 바닥(3/4 위에서), 아이콘(아이콘과 같은 각도·정사영),
    // 손(1인칭 오른손, 손전등은 왼손), Tripo는 판 넷(q0~q3)도. 다른 세션이 연 씬은 건드리지 않게 미리보기 씬에서 찍는다 (편집 모드에서만).
    // 결과: outDir/<id>_<바닥|아이콘|손>_<코드|Tripo>.png, <id>_판q<n>.png
    public static string ItShots(string[] ids, string outDir = "Docs/맵모델링_미리보기/21_아이템_재모델링/사진")
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return ItLogWarn("[GameSceneBuilder] Tripo 아이템 사진: 플레이 중에는 찍지 않는다");
        Directory.CreateDirectory(outDir);
        var active = SceneManager.GetActiveScene();
        bool dirtyWas = active.isDirty;
        var scene = EditorSceneManager.NewPreviewScene();
        var srcWas = ItemVisuals.PrefabSource;
        bool useWas = ItemVisuals.UseTripoItems;
        var forcedWas = new HashSet<string>(ItemVisuals.ForceCode);
        var made = new List<string>(); var errors = new List<string>();
        GameObject camGo = null, key = null, fill = null;
        try
        {
            ItemVisuals.UseTripoItems = true;
            ItemVisuals.PrefabSource = id => AssetDatabase.LoadAssetAtPath<GameObject>(ItStaging(id)) ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{ItPublishDir}/{id}.prefab");
            camGo = ItInScene(new GameObject("ItShotCamera"), scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.enabled = false;
            cam.nearClipPlane = 0.01f; cam.farClipPlane = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            key = ItInScene(new GameObject("ItShotKey"), scene);
            var kl = key.AddComponent<Light>(); kl.type = LightType.Directional; kl.intensity = 2.2f; key.transform.rotation = Quaternion.Euler(40, -30, 0);
            fill = ItInScene(new GameObject("ItShotFill"), scene);
            var fl = fill.AddComponent<Light>(); fl.type = LightType.Directional; fl.intensity = 0.9f; fl.color = new Color(0.8f, 0.85f, 1f); fill.transform.rotation = Quaternion.Euler(10, 150, 0);

            foreach (var id in ids)
                foreach (bool tripo in new[] { false, true })
                {
                    // 코드(전) 사진은 모든 아이템을 코드 모델로: 손 사진의 왼손 손전등까지 (끝나면 finally에서 되돌린다)
                    ItemVisuals.UseTripoItems = tripo;
                    if (tripo) ItemVisuals.ForceCode.Remove(id); else ItemVisuals.ForceCode.Add(id);
                    if (tripo && ItemVisuals.TripoPrefab(id) == null) continue;
                    string v = tripo ? "Tripo" : "코드";
                    try
                    {
                        // 바닥: 3/4 위에서, 회색 바탕
                        var root = ItInScene(new GameObject("ItShotItem"), scene);
                        ItemVisuals.Build(id, root.transform, ItemUse.World);
                        ItFrame(cam, root, Quaternion.Euler(28, -35, 0), false, new Color(0.35f, 0.36f, 0.37f, 1f));
                        made.Add(ItRender(cam, 512, 512, $"{outDir}/{id}_바닥_{v}.png"));
                        if (tripo)
                            for (int q = 0; q < 4; q++)
                            {
                                ItemVisuals.SetTier(root.transform, q);
                                made.Add(ItRender(cam, 512, 512, $"{outDir}/{id}_판q{q}.png"));
                            }
                        Object.DestroyImmediate(root);
                        // 아이콘: ItemIcons.Render와 같은 각도 (아이템 Y 35°, 카메라 28° 아래로, 정사영, 투명 바탕)
                        root = ItInScene(new GameObject("ItShotIcon"), scene);
                        var item = new GameObject("Item").transform; item.SetParent(root.transform, false);
                        ItemVisuals.IconMode = true;
                        try { ItemVisuals.Build(id, item); } finally { ItemVisuals.IconMode = false; }
                        item.localRotation = Quaternion.Euler(0, 35, 0);
                        ItFrame(cam, root, Quaternion.Euler(28, 0, 0), true, new Color(0, 0, 0, 0));
                        made.Add(ItRender(cam, 256, 256, $"{outDir}/{id}_아이콘_{v}.png"));
                        Object.DestroyImmediate(root);
                        made.Add(ItHandShot(cam, scene, id, $"{outDir}/{id}_손_{v}.png"));
                    }
                    catch (System.Exception e) { errors.Add($"{id} {v}: {e.GetType().Name} {e.Message}"); }
                }
        }
        finally
        {
            ItemVisuals.ForceCode.Clear(); ItemVisuals.ForceCode.UnionWith(forcedWas);
            ItemVisuals.UseTripoItems = useWas;
            ItemVisuals.PrefabSource = srcWas;
            ItemVisuals.ClearTripoCache();
            if (camGo != null) Object.DestroyImmediate(camGo);
            if (key != null) Object.DestroyImmediate(key);
            if (fill != null) Object.DestroyImmediate(fill);
            EditorSceneManager.ClosePreviewScene(scene);
            if (!dirtyWas && active.isDirty) Debug.LogWarning("[GameSceneBuilder] Tripo 아이템 사진: 열린 씬 " + active.name + "에 '저장 안 됨' 표시가 생겼다. 저장하지 말고 다시 불러오세요 (사진용 물체는 다 지웠다)");
        }
        string log = $"[GameSceneBuilder] Tripo 아이템 사진 {made.Count}장 → {outDir}" + (errors.Count > 0 ? " / 실패: " + string.Join("; ", errors) : "");
        Debug.Log(log);
        return log;
    }

    static GameObject ItInScene(GameObject go, Scene scene) { SceneManager.MoveGameObjectToScene(go, scene); return go; }

    // 카메라를 root 아래 렌더러 전체가 들어오게 놓는다 (dir 쪽을 보며)
    static void ItFrame(Camera cam, GameObject root, Quaternion look, bool ortho, Color background)
    {
        var b = new Bounds(root.transform.position, Vector3.zero); bool first = true;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        var dir = look * Vector3.forward;
        float ext = Mathf.Max(0.01f, b.extents.magnitude);
        cam.orthographic = ortho;
        cam.backgroundColor = background;
        if (ortho) { cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y, b.extents.z) * 1.25f + 0.01f; cam.transform.position = b.center - dir * 3f; }
        else { cam.fieldOfView = 30f; cam.transform.position = b.center - dir * (ext / Mathf.Sin(15f * Mathf.Deg2Rad) * 1.1f); }
        cam.transform.rotation = Quaternion.LookRotation(dir);
    }

    static string ItRender(Camera cam, int w, int h, string path)
    {
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        // 처음 쓰는 셰이더 변형은 첫 렌더에서 건너뛴다 (ItemIcons와 같다): 비동기 컴파일을 끄고 두 번 찍는다
        bool asyncWas = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        try { cam.Render(); cam.Render(); }
        finally { ShaderUtil.allowAsyncCompilation = asyncWas; }
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return path;
    }

    // 1인칭 손: 편집 모드라 PlayerHands의 Awake·Start·Update는 돌지 않는다 (Instance도 그대로). Init + Preview는 손 모양 도구가 편집 모드에서 쓰는 길
    static string ItHandShot(Camera cam, Scene scene, string id, string path)
    {
        var player = ItInScene(new GameObject("ItShotPlayer"), scene);
        try
        {
            var camRoot = new GameObject("CameraRoot").transform;
            camRoot.SetParent(player.transform, false);
            camRoot.localPosition = new Vector3(0, 1.6f, 0);
            var hands = player.AddComponent<PlayerHands>();
            hands.Init(camRoot);
            hands.Preview(id == "flashlight" ? null : id, 0, 1f, true);
            cam.orthographic = false;
            cam.fieldOfView = 70f;
            cam.backgroundColor = new Color(0.35f, 0.36f, 0.37f, 1f);
            cam.transform.SetPositionAndRotation(camRoot.position, camRoot.rotation);
            return ItRender(cam, 640, 400, path);
        }
        finally { Object.DestroyImmediate(player); }
    }

    // ---------- 메뉴 (누를 때만 한다) ----------

    // 아이템마다 따로: 하나가 예외를 내도 기록하고 다음 아이템으로
    static List<string> ItEach(string what, System.Func<string, string> run)
    {
        var log = new List<string>();
        foreach (var id in ItReady())
        {
            try { log.Add(id + ": " + run(id)); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                log.Add($"{id}: {what} 실패 ({e.GetType().Name}: {e.Message})");
            }
        }
        return log;
    }

    // 낸 뒤로 spec.json이 그대로인 아이템은 건너뛴다 (다시 만들어도 낸 사본은 바뀌지 않지만, 쓸데없이 스테이징을 고쳐 쓰지 않게)
    [MenuItem("Tools/핵폭발 생존/Tripo 아이템: 만들기 (spec.json과 FBX가 있는 아이템 모두)")]
    static void ItBuildAllMenu()
    {
        // WorldOnly 부품(부싯돌)은 따로 내지 않으므로, 그 부품을 쓰는 아이템이 모두 그대로면 건너뛴다
        var owners = new Dictionary<string, List<string>>();
        foreach (var id in ItReady()) foreach (var pr in ItPartRows(ItLoad(id))) { var w = pr.Key; if (!owners.TryGetValue(w.item, out var l)) owners[w.item] = l = new List<string>(); l.Add(id); }
        System.Func<string, bool> unchanged = id => owners.TryGetValue(id, out var os) ? os.TrueForAll(o => ItUnchangedSincePublish(o)) : ItUnchangedSincePublish(id);
        var log = ItEach("만들기", id => unchanged(id) ? "낸 뒤로 spec.json이 그대로라 건너뜀 (다시 만들려면 ItBuild를 직접)" : ItBuild(id));
        Debug.Log("[GameSceneBuilder] Tripo 아이템 만들기: " + (log.Count == 0 ? "spec.json이 있는 아이템 없음" : string.Join(" / ", log)));
    }

    [MenuItem("Tools/핵폭발 생존/Tripo 아이템: 점검 (모두)")]
    static void ItCheckAllMenu()
    {
        var log = ItEach("점검", ItCheck);
        Debug.Log("[GameSceneBuilder] Tripo 아이템 점검: " + (log.Count == 0 ? "spec.json이 있는 아이템 없음" : string.Join(" / ", log)));
    }

    [MenuItem("Tools/핵폭발 생존/Tripo 아이템: 전후 사진 (모두)")]
    static void ItShotsAllMenu()
    {
        var log = ItEach("사진", id => ItShots(new[] { id }));
        Debug.Log("[GameSceneBuilder] Tripo 아이템 사진: " + (log.Count == 0 ? "spec.json이 있는 아이템 없음" : string.Join(" / ", log)));
    }
}
