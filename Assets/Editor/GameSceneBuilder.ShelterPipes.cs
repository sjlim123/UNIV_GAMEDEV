using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 배관 도우미 (맵 리팩토링 2라운드, 2026-12-03): 코드로 만드는 배관·이음쇠·걸이·전선관·전기함의 메시 조각.
// 모두 콜라이더가 없다. 조각은 PkBuf(재질 하나의 메시)에 쌓고, PkAsm이 재질마다 물체 하나로 만들어 ShelterMeshes.asset에 넣는다.
// 좌표는 월드 기준 m. UV는 PkTile(m)에 그림 한 장이 들어가게 잡는다 (관 둘레·길이 모두 같은 밀도).
// 법선은 조각마다 바깥을 보게 넣고, 삼각형 감는 방향은 법선에 맞춰 자동으로 고른다. 넓이 없는 삼각형은 넣지 않는다.
// 정점이 꼭 24개인 메시는 만들지 않는다 (FixCoplanarFaces·ShelterShellPass가 24개짜리를 상자로 본다).
public static partial class GameSceneBuilder
{
    const float PkTile = 0.5f;          // 그림 한 장의 길이 (m)
    const float PkTau = Mathf.PI * 2f;

    // 이번 생성에서 배관 도우미가 만든 메시 (끝에 한 번 검사한다)와 세는 값
    static readonly List<Mesh> kPkMeshes = new List<Mesh>();
    static int kPkParts, kPkHangers, kPkJoints, kPkPlates, kPkClips, kPkBoxes, kPkValves;

    // 재질 하나의 메시 조각 모음
    class PkBuf
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        public int Add(Vector3 p, Vector3 nrm, Vector2 st)
        {
            v.Add(p);
            n.Add(nrm.sqrMagnitude > 1e-10f ? nrm.normalized : Vector3.up);
            uv.Add(st);
            return v.Count - 1;
        }

        // 세모 하나: 세 정점 법선의 합 쪽이 앞면이 되게 감는다. 넓이가 없으면 넣지 않는다
        public void Tri(int a, int b, int c)
        {
            var cr = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (cr.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(cr, n[a] + n[b] + n[c]) < 0f) { int s = b; b = c; c = s; }
            t.Add(a); t.Add(b); t.Add(c);
        }

        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        // 평평한 네모 한 장 (법선 nrm, 꼭짓점은 둘레 차례). UV는 m / tile
        public void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nrm, float tile = PkTile)
        {
            float w = (p1 - p0).magnitude / tile, h = (p3 - p0).magnitude / tile;
            int i = Add(p0, nrm, new Vector2(0, 0));
            Add(p1, nrm, new Vector2(w, 0)); Add(p2, nrm, new Vector2(w, h)); Add(p3, nrm, new Vector2(0, h));
            Quad(i, i + 1, i + 2, i + 3);
        }

        public int Triangles => t.Count / 3;

        // origin을 뺀 좌표로 메시를 만든다 (물체를 origin에 놓는다)
        public Mesh ToMesh(string key, Vector3 origin)
        {
            var vs = new List<Vector3>(v.Count + 1);
            foreach (var p in v) vs.Add(p - origin);
            var ns = new List<Vector3>(n); var us = new List<Vector2>(uv);
            if (vs.Count == 24) { vs.Add(vs[0]); ns.Add(ns[0]); us.Add(us[0]); } // 정점 24개는 상자로 오해받는다: 쓰지 않는 정점 하나를 더한다
            var m = new Mesh { name = key };
            if (vs.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(vs);
            m.SetNormals(ns);
            m.SetUVs(0, us);
            m.SetTriangles(t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            if (meshContainer != null) AssetDatabase.AddObjectToAsset(m, meshContainer);
            if (meshCache != null) meshCache[key] = m;
            kPkMeshes.Add(m);
            return m;
        }
    }

    // 한 덩어리(배관 한 줄, 전선관 한 줄 등): 재질 열쇠마다 PkBuf 하나. Build가 재질마다 물체 하나를 만든다 (이름 = name_열쇠)
    class PkAsm
    {
        readonly List<string> keys = new List<string>();
        readonly List<PkBuf> bufs = new List<PkBuf>();

        // matKey: M 사전의 열쇠. pkPaint·pkSteel·pkConduit·pkValve는 방공호 전용 재질 (없으면 예전 재질로 대신한다, PkMat)
        public PkBuf Of(string matKey)
        {
            int i = keys.IndexOf(matKey);
            if (i >= 0) return bufs[i];
            keys.Add(matKey); bufs.Add(new PkBuf());
            return bufs[bufs.Count - 1];
        }

        // parent 아래에 물체를 만든다. 좌표는 월드 기준으로 쌓았으므로 물체는 월드 origin에 회전 없이 놓인다 (부모가 돌아가 있어도 된다).
        // isStatic: 정적 배칭·가림 대상 표시 (움직이는 부모 아래면 거짓)
        public List<GameObject> Build(string name, Transform parent, Vector3 origin, bool castShadows = true, bool isStatic = true)
        {
            var made = new List<GameObject>();
            for (int i = 0; i < keys.Count; i++)
            {
                if (bufs[i].t.Count == 0) continue;
                string tag = keys[i].StartsWith("pk") ? keys[i].Substring(2) : keys[i];
                string objName = name + "_" + tag;
                var mesh = bufs[i].ToMesh("pk_" + objName + "_" + kPkMeshes.Count, origin);
                var go = new GameObject(objName);
                go.transform.SetParent(parent, false);
                go.transform.position = origin;
                go.transform.rotation = Quaternion.identity;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = PkMat(keys[i]);
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                made.Add(go);
                kPkParts++;
            }
            return made;
        }
    }

    // 배관 재질 열쇠 → 재질. 방공호 전용 재질이 없으면(만들다 멈춤) 함께 쓰는 예전 재질을 읽기만 한다
    static Material PkMat(string key)
    {
        switch (key)
        {
            case "pkPaint": return SM(key, "metal");
            case "pkSteel": return SM(key, "metal");
            case "pkConduit": return SM(key, "tire");
            case "pkValve": return SM(key, "paintRed");
        }
        return M[key];
    }

    // axis에 수직인 두 방향. u는 hint(기본 위쪽)에 가장 가까운 쪽
    static void PkFrame(Vector3 axis, out Vector3 u, out Vector3 w, Vector3? hint = null)
    {
        var a = axis.normalized;
        var h = hint ?? Vector3.up;
        u = h - a * Vector3.Dot(h, a);
        if (u.sqrMagnitude < 1e-4f) { h = Mathf.Abs(a.z) < 0.9f ? Vector3.forward : Vector3.right; u = h - a * Vector3.Dot(h, a); }
        u.Normalize();
        w = Vector3.Cross(a, u);
    }

    // 꺾인 선의 모서리를 반지름 bend의 호로 바꾼 점 목록. 호는 stepDeg도마다 점 하나. 이웃 선분 길이의 49 %까지만 깎는다
    static List<Vector3> PkPath(IList<Vector3> pts, float bend, float stepDeg = 15f)
    {
        var res = new List<Vector3>();
        if (pts == null || pts.Count == 0) return res;
        res.Add(pts[0]);
        for (int i = 1; i + 1 < pts.Count; i++)
        {
            Vector3 p = pts[i], din = p - pts[i - 1], dout = pts[i + 1] - p;
            float lin = din.magnitude, lout = dout.magnitude;
            if (lin < 1e-5f || lout < 1e-5f) continue;
            din /= lin; dout /= lout;
            float ang = Vector3.Angle(din, dout) * Mathf.Deg2Rad;
            if (bend <= 0f || ang < 0.02f || ang > Mathf.PI - 0.02f) { res.Add(p); continue; }
            float tan = Mathf.Tan(ang * 0.5f);
            float d = Mathf.Min(bend * tan, Mathf.Min(lin, lout) * 0.49f);
            float rad = d / tan;
            var side = (dout - din * Vector3.Dot(dout, din)).normalized; // 꺾이는 쪽
            var o = p - din * d + side * rad;
            int steps = Mathf.Max(2, Mathf.CeilToInt(ang * Mathf.Rad2Deg / stepDeg));
            for (int k = 0; k <= steps; k++)
            {
                float f = ang * k / steps;
                res.Add(o + (-side * Mathf.Cos(f) + din * Mathf.Sin(f)) * rad);
            }
        }
        if (pts.Count > 1) res.Add(pts[pts.Count - 1]);
        return res;
    }

    // 둥근 관: path(PkPath로 다듬은 점들)를 따라 반지름 r, 둘레 sides각. 이음매(UV 솔기)는 seam 쪽(기본 위)에 둔다.
    // capStart·capEnd: 끝을 막는 원판. 길이를 돌려준다
    static float PkTube(PkBuf b, IList<Vector3> path, float r, int sides = 12, bool capStart = false, bool capEnd = false, Vector3? seam = null, float tile = PkTile)
    {
        var p = new List<Vector3>();
        foreach (var q in path) if (p.Count == 0 || (q - p[p.Count - 1]).sqrMagnitude > 1e-10f) p.Add(q);
        if (p.Count < 2) return 0f;
        int n = p.Count;
        var tan = new Vector3[n];
        for (int i = 0; i < n; i++) tan[i] = (p[Mathf.Min(i + 1, n - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
        PkFrame(tan[0], out var nu, out _, seam);
        float uSpan = PkTau * r / tile, run = 0f;
        int prev = -1;
        for (int i = 0; i < n; i++)
        {
            if (i > 0)
            {
                run += (p[i] - p[i - 1]).magnitude;
                nu = Quaternion.FromToRotation(tan[i - 1], tan[i]) * nu; // 비틀림 없이 옮긴다
                nu = (nu - tan[i] * Vector3.Dot(nu, tan[i])).normalized;
            }
            var nw = Vector3.Cross(tan[i], nu);
            // 꺾이는 점에서는 단면이 두 선분의 이등분면에 놓이므로 반지름을 조금 키워 굵기를 지킨다
            float k = 1f;
            if (i > 0 && i < n - 1)
            {
                float c = Vector3.Dot((p[i] - p[i - 1]).normalized, tan[i]);
                k = 1f / Mathf.Max(0.7f, c);
            }
            int row = b.v.Count;
            for (int j = 0; j <= sides; j++)
            {
                float a = PkTau * j / sides;
                var dir = nu * Mathf.Cos(a) + nw * Mathf.Sin(a);
                b.Add(p[i] + dir * (r * k), dir, new Vector2(uSpan * j / sides, run / tile));
            }
            if (prev >= 0)
                for (int j = 0; j < sides; j++) b.Quad(prev + j, prev + j + 1, row + j + 1, row + j);
            prev = row;
        }
        if (capStart) PkDisc(b, p[0], -tan[0], r, sides, tile);
        if (capEnd) PkDisc(b, p[n - 1], tan[n - 1], r, sides, tile);
        return run;
    }

    // 원판 (법선 nrm 쪽을 본다)
    static void PkDisc(PkBuf b, Vector3 c, Vector3 nrm, float r, int sides = 12, float tile = PkTile)
    {
        nrm.Normalize();
        PkFrame(nrm, out var u, out var w);
        int ci = b.Add(c, nrm, Vector2.zero);
        int first = b.v.Count;
        for (int j = 0; j <= sides; j++)
        {
            float a = PkTau * j / sides;
            var d = u * Mathf.Cos(a) + w * Mathf.Sin(a);
            b.Add(c + d * r, nrm, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r / tile));
        }
        for (int j = 0; j < sides; j++) b.Tri(ci, first + j, first + j + 1);
    }

    // 회전체: 축(o에서 axis 쪽) 둘레로 단면 prof를 돌린다. prof = (반지름, 축 방향 거리) 점들.
    // 단면을 따라갈 때 진행 방향의 오른쪽(= (dh, -dr))이 바깥이다: 예) 아랫면 → 옆면 → 윗면 차례는 (r0,0) → (r1,0) → (r1,h) → (r0,h).
    // smooth가 거짓이면 단면 선분마다 각진 모서리, 참이면 선분 사이를 둥글게 잇는다. 둘레는 늘 둥글다 (sides 6이면 육각 볼트 머리)
    static void PkLathe(PkBuf b, Vector3 o, Vector3 axis, Vector2[] prof, int sides = 12, bool smooth = false, float tile = PkTile)
    {
        var a = axis.normalized;
        PkFrame(a, out var u, out var w);
        int n = prof.Length;
        var sn = new Vector2[Mathf.Max(0, n - 1)];
        for (int i = 0; i + 1 < n; i++)
        {
            var d = prof[i + 1] - prof[i];
            sn[i] = d.sqrMagnitude < 1e-12f ? Vector2.zero : new Vector2(d.y, -d.x).normalized;
        }
        float run = 0f;
        for (int i = 0; i + 1 < n; i++)
        {
            Vector2 p0 = prof[i], p1 = prof[i + 1];
            float len = (p1 - p0).magnitude;
            if (len < 1e-6f) continue;
            Vector2 n0 = sn[i], n1 = sn[i];
            if (smooth)
            {
                if (i > 0) { var s = sn[i - 1] + sn[i]; if (s.sqrMagnitude > 1e-4f) n0 = s.normalized; }
                if (i + 2 < n) { var s = sn[i] + sn[i + 1]; if (s.sqrMagnitude > 1e-4f) n1 = s.normalized; }
            }
            float uSpan = PkTau * Mathf.Max(p0.x, p1.x) / tile;
            int row = b.v.Count;
            for (int j = 0; j <= sides; j++)
            {
                float ang = PkTau * j / sides;
                var rad = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                float s = uSpan * j / sides;
                b.Add(o + a * p0.y + rad * p0.x, rad * n0.x + a * n0.y, new Vector2(s, run / tile));
                b.Add(o + a * p1.y + rad * p1.x, rad * n1.x + a * n1.y, new Vector2(s, (run + len) / tile));
            }
            for (int j = 0; j < sides; j++) { int q = row + j * 2; b.Quad(q, q + 1, q + 3, q + 2); }
            run += len;
        }
    }

    // 도넛 고리 (핸드휠 테 등): 가운데 c, 축 axis, 큰 반지름 R, 굵기 반지름 r
    static void PkTorus(PkBuf b, Vector3 c, Vector3 axis, float R, float r, int segs = 20, int sides = 8, float tile = PkTile)
    {
        var a = axis.normalized;
        PkFrame(a, out var u, out var w);
        int prev = -1;
        for (int i = 0; i <= segs; i++)
        {
            float f = PkTau * i / segs;
            var rad = u * Mathf.Cos(f) + w * Mathf.Sin(f);
            int row = b.v.Count;
            for (int j = 0; j <= sides; j++)
            {
                float g = PkTau * j / sides;
                var d = rad * Mathf.Cos(g) + a * Mathf.Sin(g);
                b.Add(c + rad * R + d * r, d, new Vector2(PkTau * R * i / segs, PkTau * r * j / sides) / tile);
            }
            if (prev >= 0)
                for (int j = 0; j < sides; j++) b.Quad(prev + j, prev + j + 1, row + j + 1, row + j);
            prev = row;
        }
    }

    // 상자: 가운데 c, 회전 rot, 크기 size (rot의 x·y·z 방향 길이). 각진 면 6장
    static void PkBox(PkBuf b, Vector3 c, Quaternion rot, Vector3 size, float tile = PkTile)
    {
        Vector3 x = rot * Vector3.right * (size.x * 0.5f), y = rot * Vector3.up * (size.y * 0.5f), z = rot * Vector3.forward * (size.z * 0.5f);
        if (size.x < 1e-4f || size.y < 1e-4f || size.z < 1e-4f) return;
        b.Face(c + x - y - z, c + x - y + z, c + x + y + z, c + x + y - z, x, tile);
        b.Face(c - x - y - z, c - x - y + z, c - x + y + z, c - x + y - z, -x, tile);
        b.Face(c + y - x - z, c + y + x - z, c + y + x + z, c + y - x + z, y, tile);
        b.Face(c - y - x - z, c - y + x - z, c - y + x + z, c - y - x + z, -y, tile);
        b.Face(c + z - x - y, c + z + x - y, c + z + x + y, c + z - x + y, z, tile);
        b.Face(c - z - x - y, c - z + x - y, c - z + x + y, c - z - x + y, -z, tile);
    }

    // 네모 전선관·덕트: a에서 b2까지, 폭 w(up에 수직) · 높이 h(up 쪽). 양 끝도 막는다
    static void PkDuct(PkBuf b, Vector3 a, Vector3 b2, float w, float h, Vector3 up, float tile = PkTile)
    {
        var d = b2 - a;
        float len = d.magnitude;
        if (len < 1e-4f) return;
        PkFrame(d, out var u, out _, up);
        PkBox(b, (a + b2) * 0.5f, Quaternion.LookRotation(d / len, u), new Vector3(w, h, len), tile);
    }

    // 육각 볼트 머리·너트: 밑면 가운데 c에서 axis 쪽으로 높이 h, 꼭짓점 반지름 r
    static void PkBolt(PkBuf b, Vector3 c, Vector3 axis, float r, float h)
    {
        PkLathe(b, c, axis, new[] { new Vector2(r, 0f), new Vector2(r, h), new Vector2(0f, h) }, 6);
    }

    // 플랜지 이음 (맞댄 원판 두 장 + 둘레 볼트): 가운데 c, 관 축 axis, 관 반지름 pipeR, 플랜지 반지름 R, 원판 한 장 두께 thick, 볼트 수 bolts
    static void PkFlange(PkBuf b, Vector3 c, Vector3 axis, float pipeR, float R, float thick = 0.009f, int bolts = 6, int sides = 16)
    {
        const float gap = 0.0015f;
        float e = thick + gap;
        PkLathe(b, c, axis, new[]
        {
            new Vector2(pipeR, -e), new Vector2(R, -e), new Vector2(R, -gap), new Vector2(R - 0.004f, -gap),
            new Vector2(R - 0.004f, gap), new Vector2(R, gap), new Vector2(R, e), new Vector2(pipeR, e),
        }, sides);
        var a = axis.normalized;
        PkFrame(a, out var u, out var w);
        float br = Mathf.Clamp((R - pipeR) * 0.3f, 0.003f, 0.008f), ring = (R + pipeR) * 0.5f;
        for (int i = 0; i < bolts; i++)
        {
            float f = PkTau * (i + 0.5f) / bolts;
            var p = c + (u * Mathf.Cos(f) + w * Mathf.Sin(f)) * ring;
            PkBolt(b, p + a * e, a, br, br * 0.9f);
            PkBolt(b, p - a * e, -a, br, br * 1.3f);
        }
        kPkJoints++;
    }

    // 소켓 이음 (나사 이음쇠): 길이 len, 바깥 반지름 = 관 반지름 + lip. 양 끝 모서리를 깎는다
    static void PkCoupling(PkBuf b, Vector3 c, Vector3 axis, float pipeR, float len = 0.06f, float lip = 0.008f, int sides = 12)
    {
        float h = len * 0.5f, ch = Mathf.Min(lip, 0.004f), R = pipeR + lip;
        PkLathe(b, c, axis, new[]
        {
            new Vector2(pipeR, -h), new Vector2(R - ch, -h), new Vector2(R, -h + ch), new Vector2(R, h - ch), new Vector2(R - ch, h), new Vector2(pipeR, h),
        }, sides);
        kPkJoints++;
    }

    // 용접 자국 (둥근 띠)
    static void PkWeldRing(PkBuf b, Vector3 c, Vector3 axis, float pipeR, float width = 0.012f, float height = 0.004f, int sides = 12)
    {
        float h = width * 0.5f;
        PkLathe(b, c, axis, new[]
        {
            new Vector2(pipeR - 0.001f, -h), new Vector2(pipeR + height * 0.75f, -h * 0.45f), new Vector2(pipeR + height, 0f),
            new Vector2(pipeR + height * 0.75f, h * 0.45f), new Vector2(pipeR - 0.001f, h),
        }, sides, true);
        kPkJoints++;
    }

    // 벽·천장 덮개 (관이 벽으로 들어가는 자리): c = 관 축이 벽면과 만나는 점, normal = 벽에서 방 쪽. 판 반지름 plateR, 두께 thick + 목 테
    static void PkEscutcheon(PkBuf b, Vector3 c, Vector3 normal, float pipeR, float plateR, float thick = 0.006f, int sides = 16)
    {
        float neck = pipeR + Mathf.Max(0.006f, pipeR * 0.2f);
        PkLathe(b, c, normal, new[]
        {
            new Vector2(plateR, 0f), new Vector2(plateR, thick * 0.6f), new Vector2(plateR - thick * 0.5f, thick), new Vector2(neck, thick),
            new Vector2(neck, thick + 0.012f), new Vector2(pipeR, thick + 0.012f),
        }, sides);
        kPkPlates++;
    }

    // 관 끝 마개 (나사 마개): c = 관 끝, axis = 관 밖 쪽
    static void PkEndCap(PkBuf b, Vector3 c, Vector3 axis, float pipeR, int sides = 12)
    {
        float R = pipeR + 0.007f, L = Mathf.Max(0.03f, pipeR * 0.8f);
        PkLathe(b, c, axis, new[]
        {
            new Vector2(pipeR, -L), new Vector2(R, -L), new Vector2(R, 0f), new Vector2(R * 0.82f, R * 0.22f), new Vector2(R * 0.45f, R * 0.34f), new Vector2(0f, R * 0.38f),
        }, sides);
        kPkPlates++;
    }

    // 관을 감싸는 띠 (걸이·고정쇠가 함께 쓴다)
    static void PkBand(PkBuf b, Vector3 c, Vector3 axis, float pipeR, float width, float thick, int sides)
    {
        float h = width * 0.5f, R = pipeR + thick;
        PkLathe(b, c, axis, new[] { new Vector2(pipeR, -h), new Vector2(R, -h), new Vector2(R, h), new Vector2(pipeR, h) }, sides);
    }

    // 천장 걸이: 관을 감싼 띠 + 위쪽 조임 귀 + 전산 볼트(가는 봉) + 천장 받침판. c = 관 가운데, ceilY = 천장 밑면 높이
    static void PkHanger(PkBuf b, Vector3 c, Vector3 axis, float pipeR, float ceilY, int sides = 12)
    {
        var a = axis.normalized;
        const float bandT = 0.004f, bandW = 0.028f, rodR = 0.005f;
        PkBand(b, c, a, pipeR, bandW, bandT, sides);
        float top = c.y + pipeR + bandT;
        float lug = Mathf.Min(0.022f, Mathf.Max(0.006f, ceilY - top - 0.004f));
        PkFrame(a, out var up, out var side);
        PkBox(b, new Vector3(c.x, top + lug * 0.5f - 0.002f, c.z), Quaternion.LookRotation(a, up), new Vector3(0.012f, lug + 0.004f, bandW * 0.8f));
        // 조임 볼트 (귀를 가로지른다)
        PkBolt(b, new Vector3(c.x, top + lug * 0.5f, c.z) + side * 0.006f, side, 0.005f, 0.004f);
        PkBolt(b, new Vector3(c.x, top + lug * 0.5f, c.z) - side * 0.006f, -side, 0.005f, 0.005f);
        float rod0 = top + lug;
        if (ceilY - rod0 > 0.004f)
        {
            PkTube(b, new[] { new Vector3(c.x, rod0, c.z), new Vector3(c.x, ceilY, c.z) }, rodR, 6);
            if (ceilY - rod0 > 0.03f) PkBolt(b, new Vector3(c.x, ceilY - 0.006f, c.z), Vector3.down, 0.011f, 0.008f); // 받침판 아래 너트
        }
        // 천장 받침판
        PkLathe(b, new Vector3(c.x, ceilY, c.z), Vector3.down, new[] { new Vector2(0.028f, 0f), new Vector2(0.028f, 0.005f), new Vector2(0f, 0.005f) }, 10);
        kPkHangers++;
    }

    // 벽 고정쇠 (벽을 따라가는 관): 띠 + 벽까지의 받침 + 벽 판 + 볼트 둘. wallDir = 관에서 벽 쪽, gap = 관 가운데에서 벽면까지
    static void PkWallClamp(PkBuf b, Vector3 c, Vector3 axis, float pipeR, Vector3 wallDir, float gap, int sides = 12)
    {
        var a = axis.normalized;
        var wd = (wallDir - a * Vector3.Dot(wallDir, a)).normalized;
        var across = Vector3.Cross(a, wd);
        const float bandT = 0.004f, bandW = 0.026f, plateT = 0.005f;
        float R = pipeR + bandT;
        PkBand(b, c, a, pipeR, bandW, bandT, sides);
        var rot = Quaternion.LookRotation(a, across); // x = 벽 쪽 또는 그 반대, y = 가로, z = 관 축
        float plateW = 2f * R + 0.05f;
        PkBox(b, c + wd * (gap - plateT * 0.5f), rot, new Vector3(plateT, plateW, bandW + 0.014f));
        float stand = gap - plateT - R * 0.8f;
        if (stand > 0.002f) PkBox(b, c + wd * (R * 0.8f + stand * 0.5f), rot, new Vector3(stand, Mathf.Min(0.03f, R * 1.2f), bandW * 0.7f));
        foreach (int s in new[] { -1, 1 })
            PkBolt(b, c + wd * (gap - plateT) + across * (s * (R + 0.013f)), -wd, 0.006f, 0.004f);
        kPkHangers++;
    }

    // 새들 (전선관 고정쇠): 가는 관을 벽·천장에 붙잡는 띠와 날개. wallDir = 관에서 면 쪽, gap = 관 가운데에서 면까지
    static void PkSaddle(PkBuf b, Vector3 c, Vector3 axis, float r, Vector3 wallDir, float gap)
    {
        var a = axis.normalized;
        var wd = (wallDir - a * Vector3.Dot(wallDir, a)).normalized;
        var across = Vector3.Cross(a, wd);
        const float w = 0.014f, tabT = 0.003f;
        PkBand(b, c, a, r, w, 0.003f, 8);
        var rot = Quaternion.LookRotation(a, across);
        float tabW = 2f * r + 0.034f;
        PkBox(b, c + wd * (gap - tabT * 0.5f), rot, new Vector3(tabT, tabW, w));
        float stand = gap - tabT - r;
        if (stand > 0.002f) PkBox(b, c + wd * (r + stand * 0.5f), rot, new Vector3(stand, r * 1.6f, w * 0.8f));
        foreach (int s in new[] { -1, 1 })
            PkBolt(b, c + wd * (gap - tabT) + across * (s * (r + 0.011f)), -wd, 0.004f, 0.0025f);
        kPkClips++;
    }

    // 전선관이 함으로 들어가는 자리의 조임 너트: c = 함 면, axis = 함 밖 쪽 (전선관 방향)
    static void PkLocknut(PkBuf b, Vector3 c, Vector3 axis, float r)
    {
        PkLathe(b, c, axis, new[] { new Vector2(r + 0.007f, 0f), new Vector2(r + 0.007f, 0.008f), new Vector2(r + 0.003f, 0.008f), new Vector2(r + 0.003f, 0.02f), new Vector2(r, 0.02f) }, 6);
    }

    // 게이트 밸브 + 핸드휠: 가운데 c, 관 축 axis, 관 반지름 pipeR, stem = 밸브 대가 나가는 쪽 (축에 수직).
    // body: 몸통·플랜지 (무쇠), wheel: 핸드휠. 축 방향 반 길이 = 0.07 + 플랜지, 대 끝까지 = pipeR × 1.45 + 0.155
    static void PkGateValve(PkBuf body, PkBuf wheel, Vector3 c, Vector3 axis, float pipeR, Vector3 stem, float flangeR, float wheelR = 0.06f)
    {
        var a = axis.normalized;
        var s = (stem - a * Vector3.Dot(stem, a)).normalized;
        const float L = 0.07f;
        float bR = pipeR * 1.45f;
        // 몸통 (관 축 둘레의 볼록한 통)
        PkLathe(body, c, a, new[]
        {
            new Vector2(pipeR, -L), new Vector2(bR * 0.82f, -L * 0.72f), new Vector2(bR, -L * 0.3f), new Vector2(bR, L * 0.3f), new Vector2(bR * 0.82f, L * 0.72f), new Vector2(pipeR, L),
        }, 14, true);
        PkFlange(body, c - a * (L + 0.009f), a, pipeR, flangeR, 0.008f, 6, 14);
        PkFlange(body, c + a * (L + 0.009f), a, pipeR, flangeR, 0.008f, 6, 14);
        // 덮개(보닛)와 대
        float h0 = bR * 0.5f, h1 = bR + 0.02f;
        PkLathe(body, c, s, new[]
        {
            new Vector2(bR * 0.72f, h0), new Vector2(bR * 0.72f, h1), new Vector2(bR * 0.95f, h1), new Vector2(bR * 0.95f, h1 + 0.012f), new Vector2(bR * 0.45f, h1 + 0.012f),
            new Vector2(bR * 0.45f, h1 + 0.06f), new Vector2(bR * 0.3f, h1 + 0.07f), new Vector2(0.008f, h1 + 0.07f), new Vector2(0.008f, h1 + 0.135f), new Vector2(0f, h1 + 0.135f),
        }, 12);
        PkFrame(s, out var u, out var w, a);
        for (int i = 0; i < 4; i++)
        {
            float f = PkTau * (i + 0.5f) / 4;
            PkBolt(body, c + s * (h1 + 0.012f) + (u * Mathf.Cos(f) + w * Mathf.Sin(f)) * (bR * 0.78f), s, 0.006f, 0.005f);
        }
        // 핸드휠: 테 + 살 넷 + 가운데 통
        var wc = c + s * (h1 + 0.115f);
        PkTorus(wheel, wc, s, wheelR, 0.007f, 20, 6);
        PkLathe(wheel, wc - s * 0.01f, s, new[] { new Vector2(0f, 0f), new Vector2(0.016f, 0f), new Vector2(0.016f, 0.02f), new Vector2(0f, 0.02f) }, 8);
        for (int i = 0; i < 4; i++)
        {
            float f = PkTau * i / 4;
            var d = u * Mathf.Cos(f) + w * Mathf.Sin(f);
            PkTube(wheel, new[] { wc + d * 0.012f, wc + d * wheelR }, 0.0045f, 5, false, false, s);
        }
        kPkValves++;
    }

    // 전기함 (스위치함·접속함): c = 함 뒷면 가운데 (벽·천장 면 위), normal = 면에서 방 쪽, up = 함의 위쪽 (normal에 수직).
    // 크기 w(가로) × h(up 쪽) × d(튀어나온 깊이). body: 함 몸통, trim: 덮개판·나사. toggle이 참이면 똑딱 스위치 손잡이를 단다
    static void PkElecBox(PkBuf body, PkBuf trim, Vector3 c, Vector3 normal, Vector3 up, float w, float h, float d, bool toggle = false)
    {
        var nrm = normal.normalized;
        PkFrame(nrm, out var u, out _, up);
        var rot = Quaternion.LookRotation(nrm, u); // x = 가로, y = 위, z = 방 쪽
        var right = rot * Vector3.right;
        PkBox(body, c + nrm * (d * 0.5f), rot, new Vector3(w, h, d));
        const float lid = 0.003f;
        PkBox(trim, c + nrm * (d + lid * 0.5f), rot, new Vector3(w + 0.006f, h + 0.006f, lid));
        foreach (int sx in new[] { -1, 1 })
            foreach (int sy in new[] { -1, 1 })
                PkBolt(trim, c + nrm * (d + lid) + right * (sx * (w * 0.5f - 0.009f)) + u * (sy * (h * 0.5f - 0.009f)), nrm, 0.004f, 0.002f);
        if (toggle)
        {
            var f = c + nrm * (d + lid);
            PkLathe(trim, f, nrm, new[] { new Vector2(0.011f, 0f), new Vector2(0.011f, 0.004f), new Vector2(0f, 0.004f) }, 8);
            // 손잡이 끝은 덮개에서 약 1.8 cm (함 깊이 + 덮개 0.3 cm + 1.8 cm가 벽에서 나온 길이)
            PkBox(body, f + nrm * 0.009f + u * 0.004f, rot * Quaternion.Euler(-28f, 0f, 0f), new Vector3(0.008f, 0.008f, 0.016f));
        }
        kPkBoxes++;
    }

    // 천장 전등 받침 함 (둥근 천장 박스): c = 천장면 위 점, 아래를 본다.
    // 깊이 3.4 cm: 전선관 밑(천장에서 2.7 cm)보다 깊어서 전선관이 함 옆면으로 들어가고 끝(전등 축에서 2.5 cm)은 함 속에 숨는다
    static void PkCeilingRose(PkBuf b, Vector3 c, float r = 0.048f, float h = 0.034f)
    {
        PkLathe(b, c, Vector3.down, new[] { new Vector2(r, 0f), new Vector2(r, h * 0.7f), new Vector2(r - h * 0.3f, h), new Vector2(0f, h) }, 14);
        kPkBoxes++;
    }

    // 배관 메시 검사: 넓이 없는 삼각형, 길이 없는 법선, 정점이 꼭 24개인 메시. 문제 수를 돌려준다
    static int PkCheckMeshes(out int tris)
    {
        int bad = 0; tris = 0;
        foreach (var m in kPkMeshes)
        {
            if (m == null) continue;
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            tris += t.Length / 3;
            if (v.Length == 24) bad++;
            for (int i = 0; i < n.Length; i++) if (n[i].sqrMagnitude < 0.5f) bad++;
            for (int i = 0; i + 2 < t.Length; i += 3)
                if (Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).sqrMagnitude < 1e-16f) bad++;
        }
        return bad;
    }
}

// 방공호 설비 패스 (맵 리팩토링 2라운드, 2026-12-03): 원통 하나로만 서 있던 천장 배관과 옛 통로 배관의 겉모습을
// 걸이·플랜지·이음쇠·벽 덮개·굽은 관·밸브가 달린 배관으로 바꾸고, 없던 전선관·스위치함·접속함을 더한다.
// 원칙: 콜라이더·불빛을 더하지 않는다. 방공호 난수(씨앗 7)를 뽑지 않는다. 함께 쓰는 재질은 읽기만 한다.
// 예전 배관 물체(Pipe1~4, OldTunnel/Pipe 둘)는 이름·자리 그대로 두고 겉모습(렌더러)만 뗀다.
// 복도 북쪽 벽(z 11.85~)에는 아무것도 붙이지 않는다: 출발 연출이 그 벽 조각을 통째로 끈다 (ShelterDeparture.BuildTunnel).
// 새 물체는 모두 Shelter/Fixtures 아래에 둔다 (배전함 위 전선관도: Generator 아래에 두면 상호작용 윤곽선이 어긋난다).
// 자리 계산의 근거는 작업 노트 kit.md에 있다
public static partial class GameSceneBuilder
{
    static readonly string[] kPkMatKeys = { "pkPaint", "pkSteel", "pkConduit", "pkValve" };

    // 배관 재질 (방공호 전용, 새 파일 이름). 이름 앞부분 M_RustyMetal·M_Steel·M_PaintRed는 타격 효과(ImpactSurface.cs)가 쇠로 읽는다.
    // 만들다 멈추면 열쇠를 지워 PkMat이 예전 재질을 읽게 한다
    static void ShelterPipeMaterialsSafe()
    {
        foreach (var k in kPkMatKeys) M.Remove(k);
        try
        {
            // 칠한 배관: 바랜 녹회색 칠이 군데군데 벗겨져 녹이 드러난다 (그림 한 장 = 0.5 m, 코드로 그린다. 그림 코드를 고치면 파일 이름의 r2a를 올린다)
            var paintA = ShellTex("pipe_paint_r2a", 512, 512, false, 512, () => ShelterPipePaintPixels(5100, 512, 0));
            var paintN = ShellTex("pipe_paint_r2a_normal", 512, 512, true, 512, () => ShelterPipePaintPixels(5100, 512, 1));
            var paint = TexMat("M_RustyMetal_ShelterPipe", null, Color.white, 0.3f, 0.15f);
            if (paintA != null)
            {
                paint.SetTexture("_BaseMap", paintA);
                paint.SetTexture("_MainTex", paintA);
                if (paintN != null)
                {
                    paint.SetTexture("_BumpMap", paintN);
                    paint.SetFloat("_BumpScale", 1f);
                    paint.EnableKeyword("_NORMALMAP");
                }
            }
            else
            {
                paint.SetColor("_BaseColor", new Color(0.36f, 0.42f, 0.36f));
                paint.SetColor("_Color", new Color(0.36f, 0.42f, 0.36f));
            }
            EditorUtility.SetDirty(paint);
            M["pkPaint"] = paint;
            // 걸이·플랜지·볼트·옛 통로 배관: 칠 없는 녹슨 강철 (M_RustyMetal보다 어둡고 덜 번들거린다)
            M["pkSteel"] = TexMat("M_RustyMetal_ShelterHanger", "rusty_metal_02", new Color(0.56f, 0.5f, 0.45f), 0.26f, 0.45f);
            // 전선관·전기함: 어두운 아연 도금 강관
            M["pkConduit"] = TexMat("M_Steel_ShelterConduit", "rusty_metal_02", new Color(0.2f, 0.205f, 0.2f), 0.34f, 0.5f);
            // 밸브 핸드휠: 바랜 붉은 칠
            M["pkValve"] = TexMat("M_PaintRed_ShelterValve", "rusty_metal_02", new Color(0.46f, 0.13f, 0.09f), 0.3f, 0.3f);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[GameSceneBuilder] Shelter: 배관 재질·그림을 만들다 멈춤 — 예전 재질로 짓는다: " + e);
            foreach (var k in kPkMatKeys) M.Remove(k);
        }
    }

    // 칠한 배관 그림 (가로·세로 모두 이어 붙는다). what: 0 = 색, 1 = 노멀
    static Color32[] ShelterPipePaintPixels(int seed, int S, int what)
    {
        var col = what == 0 ? new Color32[S * S] : null;
        var hgt = what == 1 ? new float[S * S] : null;
        var paint = new Color(0.40f, 0.47f, 0.40f);   // 바랜 녹회색 칠
        var pale = new Color(0.50f, 0.54f, 0.46f);    // 빛바랜 자리
        var primer = new Color(0.47f, 0.33f, 0.24f);  // 벗겨진 가장자리의 밑칠
        var rustA = new Color(0.30f, 0.16f, 0.08f);
        var rustB = new Color(0.16f, 0.09f, 0.055f);
        System.Threading.Tasks.Parallel.For(0, S, j =>
        {
            float v = (j + 0.5f) / S;
            for (int i = 0; i < S; i++)
            {
                float u = (i + 0.5f) / S;
                float big = ShFbm(u, v, 3, 3, 3, seed + 1), mid = ShFbm(u, v, 12, 12, 3, seed + 2), fine = ShFbm(u, v, 48, 48, 2, seed + 3);
                // 벗겨진 자리: 큰 덩어리 몇 군데 + 잔 흠
                float chip = ShFbm(u, v, 5, 5, 4, seed + 4) * 0.78f + mid * 0.22f;
                float peel = Mathf.InverseLerp(0.62f, 0.65f, chip);
                float edge = Mathf.InverseLerp(0.59f, 0.62f, chip) * (1f - peel);
                float pit = Mathf.InverseLerp(0.80f, 0.86f, ShNoise(u, v, 64, 64, seed + 5)) * (1f - peel);
                // 세로(관 길이 방향)로 긴 긁힘·때
                float streak = ShFbm(u, v, 40, 3, 2, seed + 6);
                var c = Color.Lerp(paint, pale, Mathf.Clamp01(big * 1.5f - 0.35f));
                c *= 0.86f + 0.2f * mid + 0.08f * fine;
                c = Color.Lerp(c, c * 0.72f, Mathf.InverseLerp(0.55f, 0.8f, streak) * 0.6f);
                c = Color.Lerp(c, primer * (0.85f + 0.3f * fine), edge * 0.8f);
                var rust = Color.Lerp(rustA, rustB, Mathf.Clamp01(mid * 1.4f - 0.2f)) * (0.8f + 0.5f * fine);
                c = Color.Lerp(c, rust, Mathf.Max(peel, pit * 0.85f));
                if (col != null)
                {
                    c.a = 1f;
                    col[j * S + i] = c;
                }
                else hgt[j * S + i] = (1f - Mathf.Max(peel, pit)) * 0.9f + fine * 0.25f + edge * 0.15f - peel * mid * 0.35f;
            }
        });
        return what == 0 ? col : ShNormal(hgt, S, S, 1.6f, true);
    }

    // 설비 물체를 두는 묶음 (없으면 만든다). 다른 2라운드 조각(연통·소품)도 벽·천장에 붙는 것은 여기에 둔다
    static Transform PkGroup(Transform root)
    {
        var g = root.Find("Fixtures");
        return g != null ? g : Group("Fixtures", root, Vector3.zero);
    }

    // 예전 원통 배관: 물체·이름·자리는 그대로 두고 겉모습(렌더러·메시 필터)만 뗀다 (Tripo 패스의 TcStrip과 같은 방식)
    static bool PkStripLook(Transform t)
    {
        var r = t != null ? t.GetComponent<MeshRenderer>() : null;
        if (r == null) return false;
        var mf = t.GetComponent<MeshFilter>();
        Object.DestroyImmediate(r);
        if (mf != null) Object.DestroyImmediate(mf);
        return true;
    }

    // BuildShelterSceneCore가 Tripo 소품 패스 뒤, 길 찾기 지도를 굽기 전에 한 번 부른다
    static void ShelterFixturePass(Transform root)
    {
        kPkMeshes.Clear();
        kPkParts = kPkHangers = kPkJoints = kPkPlates = kPkClips = kPkBoxes = kPkValves = 0;
        ShelterPipeMaterialsSafe();
        var fx = PkGroup(root);
        int hidden = 0, runs = 0, conduits = 0;

        // 1단계: 천장 배관 넷 + 옛 통로 배관 둘
        try { ShelterPipeRuns(root, fx, out hidden, out runs); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 배관을 만들다 멈춤 — " + e); }
        // 2단계: 전선관·스위치함·접속함
        try { conduits = ShelterConduits(root, fx); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 전선관을 만들다 멈춤 — " + e); }

        // ---- 이어 붙이는 자리 (다른 파일에서 만든다) ----
        // 화로 연통·발전기 배기관과 굴뚝 꾸밈: GameSceneBuilder.ShelterFlues.cs
        try { ShelterFlueDetail(root); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 연통·굴뚝 꾸밈을 만들다 멈춤 — " + e); }
        // 남은 상자·원통 소품을 있는 모델로 바꾸기: GameSceneBuilder.ShelterPropReuse.cs
        try { ShelterPropReuse(root); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 소품 바꾸기를 하다 멈춤 — " + e); }
        // 제작대 공구판 앞에 덧대는 타공 강판: GameSceneBuilder.ShelterPegboard.cs
        try { ShelterPegboardPanel(root); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 공구판 덧판을 만들다 멈춤 — " + e); }

        int bad = PkCheckMeshes(out int tris);
        Debug.Log($"[GameSceneBuilder] Shelter 설비: 배관 {runs}줄 (예전 원통 {hidden}개 뗌) · 걸이·고정쇠 {kPkHangers} · 이음 {kPkJoints} · 벽 덮개·마개 {kPkPlates} · 밸브 {kPkValves}, " +
                  $"전선관 {conduits}줄 · 새들 {kPkClips} · 전기함 {kPkBoxes}, {kPgSummary}, 물체 {kPkParts}개, 메시 {kPkMeshes.Count}개 · 삼각형 {tris}, 메시 문제 {bad}");
    }

    // 1단계. 자리 기준: 거실 안쪽 면 x ±4.85 · z ±3.85 · 천장 3.0 (보 밑면 2.74, x ±1.25 · ±3.75 폭 0.3),
    // 복도 안쪽 면 x ±0.85 · 천장 2.6 (낮은 보 밑면 2.5, z 5.0 · 6.5 · 9.6 · 11.0), 옛 통로 천장 2.6 · 동쪽 벽 안쪽 면 x 5.85 · 끝벽 안쪽 면 z 12.85
    static void ShelterPipeRuns(Transform root, Transform fx, out int hidden, out int runs)
    {
        hidden = 0; runs = 0;
        // 예전 원통의 겉모습은 그 줄의 새 관을 만든 바로 뒤에 뗀다: 중간에 멈춰도 아직 못 만든 줄은 예전 모습으로 남는다
        var tunnel = root.Find("OldTunnel");

        const float ceil = 3f, lx = 4.85f, lz = 3.85f;
        float[] hangX = { -4.4f, -2.5f, -0.6f, 0.6f, 2.5f, 4.2f }; // 보(x ±1.25 · ±3.75)와 남쪽 벽 비상등(x ±0.15)을 피한 자리

        // ---- Pipe1: 남쪽 벽을 따라가는 굵은 관 (지름 12 cm, 예전 그대로 y 2.82 · z -3.6, 밑면 2.76). 양 끝은 벽 덮개 ----
        {
            const float r = 0.06f, y = 2.82f, z = -3.6f;
            var asm = new PkAsm();
            PkBuf paint = asm.Of("pkPaint"), steel = asm.Of("pkSteel");
            PkTube(paint, new[] { new Vector3(-lx, y, z), new Vector3(lx, y, z) }, r, 14);
            PkEscutcheon(steel, new Vector3(-lx, y, z), Vector3.right, r, 0.095f);
            PkEscutcheon(steel, new Vector3(lx, y, z), Vector3.left, r, 0.095f);
            foreach (float x in hangX) PkHanger(steel, new Vector3(x, y, z), Vector3.right, r, ceil);
            PkFlange(steel, new Vector3(-3.1f, y, z), Vector3.right, r, 0.08f); // 플랜지 반지름 8 cm: 밑이 보 밑면(2.74)과 같은 높이
            foreach (float x in new[] { -1.9f, 0.35f, 3.2f }) PkWeldRing(paint, new Vector3(x, y, z), Vector3.right, r);
            // 게이트 밸브: 천장까지 18 cm뿐이라 대가 아래를 본다 (핸드휠 밑 2.58 m)
            PkGateValve(steel, asm.Of("pkValve"), new Vector3(1.9f, y, z), Vector3.right, r, Vector3.down, 0.08f);
            asm.Build("FxPipe1", fx, new Vector3(0, y, z));
            runs++;
            if (PkStripLook(root.Find("Pipe1"))) hidden++;
        }

        // ---- Pipe2 + Pipe4: 가는 관 둘이 남동쪽 구석에서 굽은 관으로 이어진다 (예전에는 서로 겹쳐 지나갔다).
        //      Pipe2 y 2.9 · z -3.3 (지름 7 cm) → x 4.8에서 북쪽으로 굽음 → 줄임 이음쇠 → 5 cm 내려와 Pipe4 자리 y 2.85 (지름 6 cm) → 북쪽 벽 ----
        {
            const float r2 = 0.035f, y2 = 2.9f, z2 = -3.3f, r4 = 0.03f, x4 = 4.8f, y4 = 2.85f, zJoin = -3.05f;
            var asm = new PkAsm();
            PkBuf paint = asm.Of("pkPaint"), steel = asm.Of("pkSteel");
            PkTube(paint, PkPath(new[] { new Vector3(-lx, y2, z2), new Vector3(x4, y2, z2), new Vector3(x4, y2, zJoin) }, 0.09f), r2, 12);
            PkEscutcheon(steel, new Vector3(-lx, y2, z2), Vector3.right, r2, 0.045f); // 천장 모서리 띠(y 2.93부터)에 덜 묻히게 작게 (관 윗면이 2.935라 다 피하지는 못한다)
            foreach (float x in hangX) PkHanger(steel, new Vector3(x, y2, z2), Vector3.right, r2, ceil);
            foreach (float x in new[] { -3.0f, 0.4f, 3.1f }) PkCoupling(steel, new Vector3(x, y2, z2), Vector3.right, r2);
            PkCoupling(steel, new Vector3(x4, y2, zJoin), Vector3.forward, r2, 0.07f, 0.011f); // 줄임 이음쇠

            var asm4 = new PkAsm();
            paint = asm4.Of("pkPaint"); steel = asm4.Of("pkSteel");
            PkTube(paint, PkPath(new[] { new Vector3(x4, y2, zJoin), new Vector3(x4, y2, -2.92f), new Vector3(x4, y4, -2.62f), new Vector3(x4, y4, lz) }, 0.15f), r4, 12);
            PkEscutcheon(steel, new Vector3(x4, y4, lz), Vector3.back, r4, 0.05f);
            // 벽 고정쇠: 발전기실 글자(z ±0.5)와 벽 얼룩 판(z 2.1~2.9)을 피한 자리. 판은 y 2.79~2.91 (2.65 아래로 내려오지 않는다)
            foreach (float z in new[] { -2.0f, -0.9f, 0.9f, 1.9f, 3.2f }) PkWallClamp(steel, new Vector3(x4, y4, z), Vector3.forward, r4, Vector3.right, lx - x4);
            foreach (float z in new[] { -1.45f, 1.4f }) PkCoupling(steel, new Vector3(x4, y4, z), Vector3.forward, r4);
            // 두 줄은 한 줄로 이어지므로 둘 다 모양이 다 쌓인 뒤에 함께 만든다
            asm.Build("FxPipe2", fx, new Vector3(0, y2, z2));
            asm4.Build("FxPipe4", fx, new Vector3(x4, y4, 0));
            runs += 2;
            if (PkStripLook(root.Find("Pipe2"))) hidden++;
            if (PkStripLook(root.Find("Pipe4"))) hidden++;
        }

        // ---- Pipe3: 복도 동쪽 벽을 따라가는 관 (지름 8 cm, x 0.75 · y 2.45).
        //      남쪽 끝: 문간(z 4.0)에 떠 있던 끝을 없애고 z 4.30에서 동쪽 벽으로 굽어 들어간다. 북쪽 끝: 북쪽 벽에 닿기 전(z 11.55)에 천장으로 올라간다.
        //      올라가기 전에 5 cm 서쪽(x 0.70)으로 비킨다: 천장 모서리 띠(x 0.78~0.85 빗면)에 관과 천장 덮개(반지름 6.5 cm → x 0.765)가 묻히지 않게 ----
        {
            const float r = 0.04f, x = 0.75f, y = 2.45f, cx = 0.85f, cCeil = 2.6f, xUp = 0.70f;
            var asm = new PkAsm();
            PkBuf paint = asm.Of("pkPaint"), steel = asm.Of("pkSteel");
            PkTube(paint, PkPath(new[] { new Vector3(cx, y, 4.30f), new Vector3(x, y, 4.30f), new Vector3(x, y, 11.22f), new Vector3(xUp, y, 11.40f), new Vector3(xUp, y, 11.55f), new Vector3(xUp, cCeil, 11.55f) }, 0.07f), r, 12);
            PkEscutcheon(steel, new Vector3(cx, y, 4.30f), Vector3.left, r, 0.068f);
            PkEscutcheon(steel, new Vector3(xUp, cCeil, 11.55f), Vector3.down, r, 0.065f);
            // 걸이: 낮은 보(z 5.0 · 6.5 · 9.6 · 11.0)를 피한 자리. 방폭문 위(z 7.04~8.96)에서도 띠는 관에서 8 mm만 나온다 (문 위 보 윗면 2.36, 띠 밑 2.40)
            foreach (float z in new[] { 4.75f, 6.0f, 7.5f, 8.9f, 10.3f }) PkHanger(steel, new Vector3(x, y, z), Vector3.forward, r, cCeil);
            foreach (float z in new[] { 5.5f, 9.25f }) PkCoupling(steel, new Vector3(x, y, z), Vector3.forward, r);
            PkFlange(steel, new Vector3(x, y, 10.65f), Vector3.forward, r, 0.072f, 0.008f, 6, 14);
            asm.Build("FxPipe3", fx, new Vector3(x, y, 8f));
            runs++;
            if (PkStripLook(root.Find("Pipe3"))) hidden++;
        }

        // ---- 옛 통로 배관: 칠 없는 녹슨 관. 예전 두 토막(1.9 m 떨어져 끝이 허공에 떠 있었다)을 굽은 관 하나로 잇는다.
        //      서쪽 끝은 방폭문 위 보(윗면 2.36)에 닿지 않게 x 1.45에서 천장으로 올라가고, 북쪽 끝은 끝벽으로 들어간다 ----
        if (tunnel != null)
        {
            const float r = 0.035f, y = 2.4f, tCeil = 2.6f;
            var asm = new PkAsm();
            var steel = asm.Of("pkSteel");
            PkTube(steel, PkPath(new[] { new Vector3(1.45f, tCeil, 7.4f), new Vector3(1.45f, y, 7.4f), new Vector3(5.6f, y, 7.4f), new Vector3(5.6f, y, 12.85f) }, 0.1f), r, 12,
                seam: Vector3.right); // 내려오는 첫 토막에서 솔기를 동쪽에 두면 첫 굽이에서 위로 돌아 두 토막 모두 관 위쪽(천장 쪽)에 놓인다
            PkEscutcheon(steel, new Vector3(1.45f, tCeil, 7.4f), Vector3.down, r, 0.06f);
            PkEscutcheon(steel, new Vector3(5.6f, y, 12.85f), Vector3.back, r, 0.06f);
            foreach (float x in new[] { 2.3f, 3.5f, 4.7f }) PkHanger(steel, new Vector3(x, y, 7.4f), Vector3.right, r, tCeil);
            foreach (float z in new[] { 8.3f, 9.6f, 10.9f, 12.1f }) PkHanger(steel, new Vector3(5.6f, y, z), Vector3.forward, r, tCeil);
            PkFlange(steel, new Vector3(3.0f, y, 7.4f), Vector3.right, r, 0.064f, 0.008f, 6, 14);
            PkCoupling(steel, new Vector3(5.6f, y, 10.2f), Vector3.forward, r);
            asm.Build("FxTunnelPipe", fx, new Vector3(5.6f, y, 7.4f));
            runs++;
            foreach (Transform c in tunnel) if (c.name == "Pipe" && PkStripLook(c)) hidden++;
        }
    }

    // 발전기실 배전함(Generator/WallBox)의 윗면 높이와 가운데 z (월드). Tripo 모델이 달렸으면 그 모델, 아니면 코드 상자의 렌더러 범위.
    // 범위가 벽 배전함답지 않으면(윗면 1.5~2.2 m, z 0.25~0.65 밖) 거짓
    static bool PkFuseBoxTop(Transform root, out float top, out float z)
    {
        top = 0f; z = 0f;
        var box = root.Find("Generator/WallBox");
        if (box == null) return false;
        bool any = false;
        var b = new Bounds();
        foreach (var rn in box.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = rn.bounds; any = true; }
            else b.Encapsulate(rn.bounds);
        }
        if (!any) return false;
        top = b.max.y; z = b.center.z;
        return top > 1.5f && top < 2.2f && z > 0.25f && z < 0.65f;
    }

    // 2단계: 전선관 (지름 2.2 cm 어두운 강관). 벽에서는 면에서 1.6 cm, 천장에서는 1.6 cm 아래에 가운데가 온다.
    // 벽에서 천장으로는 천장 모서리 띠(7 cm 빗면)를 비켜 45°로 넘어간다. 돌려주는 값 = 전선관 줄 수
    static int ShelterConduits(Transform root, Transform fx)
    {
        const float r = 0.011f, gap = 0.016f, bend = 0.04f;
        int count = 0;

        // 전선관 한 줄 + 새들. saddles = (자리, 관 축, 면 쪽)
        System.Action<PkAsm, Vector3[]> Run = (asm, pts) => { PkTube(asm.Of("pkConduit"), PkPath(pts, bend), r, 8); count++; };
        System.Action<PkAsm, Vector3, Vector3, Vector3, float> Clip = (asm, c, axis, wallDir, g) => PkSaddle(asm.Of("pkSteel"), c, axis, r, wallDir, g);

        // ---- 거실: 복도 개구부 동쪽 옆 벽의 스위치함 → 위 접속함 → (1) 천장을 타고 남쪽으로 전등 둘, (2) 개구부 위를 지나 서쪽 전등 ----
        {
            const float wz = 3.85f, cz = wz - gap, cy = 3f - gap, sx = 1.52f; // 북쪽 벽 안쪽 면, 벽 전선관 z, 천장 전선관 y, 스위치함 x (보 x 1.10~1.40 옆, 공구함 위)
            var asm = new PkAsm();
            PkBuf con = asm.Of("pkConduit"), steel = asm.Of("pkSteel");
            // 스위치함 (바닥에서 1.35 m. 함 3.4 cm + 덮개 + 손잡이 끝까지 벽에서 5.5 cm: 눈높이 설비는 6 cm 안)과 접속함 (보 밑면 2.74 아래, 개구부 테두리 윗면 2.617 위)
            PkElecBox(con, steel, new Vector3(sx, 1.35f, wz), Vector3.back, Vector3.up, 0.085f, 0.125f, 0.034f, true);
            PkElecBox(con, steel, new Vector3(sx, 2.68f, wz), Vector3.back, Vector3.up, 0.11f, 0.10f, 0.05f);
            Run(asm, new[] { new Vector3(sx, 1.4125f, cz), new Vector3(sx, 2.63f, cz) });
            PkLocknut(steel, new Vector3(sx, 1.4125f, cz), Vector3.up, r);
            PkLocknut(steel, new Vector3(sx, 2.63f, cz), Vector3.down, r);
            foreach (float y in new[] { 1.75f, 2.25f }) Clip(asm, new Vector3(sx, y, cz), Vector3.up, Vector3.forward, gap);

            // (1) 접속함 위 → 천장 → 남쪽으로 z -2.4까지 (보 옆 12 cm) → 동쪽 전등(2.2, -2.4). 가는 길의 z 2.8에서 갈라져 전등(2.8, 2.8)으로
            Run(asm, new[] { new Vector3(sx, 2.73f, cz), new Vector3(sx, 2.87f, cz), new Vector3(sx, cy, cz - 0.114f), new Vector3(sx, cy, -2.4f), new Vector3(2.175f, cy, -2.4f) });
            PkLocknut(steel, new Vector3(sx, 2.73f, cz), Vector3.up, r);
            PkElecBox(con, steel, new Vector3(sx, 3f, 2.8f), Vector3.down, Vector3.forward, 0.075f, 0.075f, 0.036f);
            Run(asm, new[] { new Vector3(sx + 0.0375f, cy, 2.8f), new Vector3(2.775f, cy, 2.8f) });
            foreach (float z in new[] { 3.3f, 2.3f, 1.4f, 0.5f, -0.4f, -1.3f, -2.1f }) Clip(asm, new Vector3(sx, cy, z), Vector3.forward, Vector3.up, gap);
            Clip(asm, new Vector3(2.15f, cy, 2.8f), Vector3.right, Vector3.up, gap);
            Clip(asm, new Vector3(1.85f, cy, -2.4f), Vector3.right, Vector3.up, gap);
            PkCeilingRose(con, new Vector3(2.8f, 3f, 2.8f));
            PkCeilingRose(con, new Vector3(2.2f, 3f, -2.4f));

            // (2) 접속함 옆 → 벽을 따라 서쪽으로 (y 2.68: 보 밑, 개구부 테두리 위) → x -2.15에서 천장으로 → 남쪽으로 z 0.5 → 전등(-2.5, 0.5).
            //     화로 연통 천장 테(x -2.72~-2.40)를 25 cm 비킨 자리
            const float wx = -2.15f, wy = 2.68f;
            Run(asm, new[] { new Vector3(sx - 0.055f, wy, cz), new Vector3(wx, wy, cz), new Vector3(wx, 2.87f, cz), new Vector3(wx, cy, cz - 0.114f), new Vector3(wx, cy, 0.5f), new Vector3(-2.475f, cy, 0.5f) });
            PkLocknut(steel, new Vector3(sx - 0.055f, wy, cz), Vector3.left, r);
            foreach (float x in new[] { 0.8f, -0.1f, -0.9f, -1.75f }) Clip(asm, new Vector3(x, wy, cz), Vector3.right, Vector3.forward, gap);
            foreach (float z in new[] { 3.2f, 2.3f, 1.4f }) Clip(asm, new Vector3(wx, cy, z), Vector3.forward, Vector3.up, gap);
            PkCeilingRose(con, new Vector3(-2.5f, 3f, 0.5f));
            asm.Build("FxConduitLiving", fx, new Vector3(sx, 2.68f, wz), false);
        }

        // ---- 복도: 서쪽 벽 위쪽의 작은 접속함(z 4.42) → 벽을 따라 북쪽으로 (y 2.44: 낮은 보 밑면 2.5 아래, 2.3 m 위) → 전등(0, 8.2) 자리에서 천장으로 ----
        {
            const float wx = -0.85f, cx = wx + gap, y = 2.44f, cy = 2.6f - gap, zl = 8.2f;
            var asm = new PkAsm();
            PkBuf con = asm.Of("pkConduit"), steel = asm.Of("pkSteel");
            PkElecBox(con, steel, new Vector3(wx, y, 4.42f), Vector3.right, Vector3.up, 0.09f, 0.09f, 0.045f);
            Run(asm, new[] { new Vector3(cx, y, 4.465f), new Vector3(cx, y, zl), new Vector3(cx + 0.144f, cy, zl), new Vector3(-0.025f, cy, zl) });
            PkLocknut(steel, new Vector3(cx, y, 4.465f), Vector3.forward, r);
            foreach (float z in new[] { 5.3f, 6.2f, 7.1f, 7.9f }) Clip(asm, new Vector3(cx, y, z), Vector3.forward, Vector3.left, gap);
            Clip(asm, new Vector3(-0.4f, cy, zl), Vector3.right, Vector3.up, gap);
            PkCeilingRose(con, new Vector3(0f, 2.6f, zl));
            asm.Build("FxConduitCorridor", fx, new Vector3(wx, y, 4.42f), false);
        }

        // ---- 발전기실: 배전함(동쪽 벽) 위로 올라가는 전선관 → 천장 → 전등(7.5, 0). 모두 Fixtures에 둔다:
        //      Generator 아래에 두면 상호작용 윤곽선이 1.2 m짜리 ㄱ자 메시를 가운데 기준으로 밀어 새들·너트 위아래에 어긋난 띠로 보인다 (InteractOutline).
        //      배전함 윗면·가운데 z는 물체에서 읽는다 (Tripo 모델이면 윗면 1.78 · z 0.451, 코드 상자면 1.64 · 0.5). 못 읽으면 Tripo 모델 값.
        //      굴뚝 천장 테(가운데 x 8.68 · z 0.19, 반지름 0.13)를 12 cm 넘게 비켜 지나간다 ----
        {
            const float ex = 9.85f, rx = ex - 0.03f, cy = 3f - gap; // 동쪽 벽 안쪽 면, 올라가는 관 x (배전함 깊이 안)
            float boxTop = 1.78f, fz = 0.451f;
            if (PkFuseBoxTop(root, out float bt, out float bz)) { boxTop = bt; fz = bz; }
            var joint = new Vector3(rx - 0.19f, cy, fz); // 천장에 올라와 7 cm 더 간 자리에서 천장 쪽 관과 이음쇠로 만난다
            var riser = new PkAsm();
            Run(riser, new[] { new Vector3(rx, boxTop - 0.02f, fz), new Vector3(rx, 2.87f, fz), new Vector3(rx - 0.114f, cy, fz), joint });
            PkLocknut(riser.Of("pkSteel"), new Vector3(rx, boxTop - 0.005f, fz), Vector3.up, r);
            foreach (float y in new[] { 2.1f, 2.6f }) Clip(riser, new Vector3(rx, y, fz), Vector3.up, Vector3.right, 0.03f);
            riser.Build("FxFuseRiser", fx, new Vector3(rx, 2.3f, fz), false);

            var asm = new PkAsm();
            PkBuf con = asm.Of("pkConduit"), steel = asm.Of("pkSteel");
            Run(asm, new[] { joint, new Vector3(7.5f, cy, fz), new Vector3(7.5f, cy, 0.025f) });
            PkCoupling(steel, joint, Vector3.right, r, 0.035f, 0.005f, 8);
            foreach (float x in new[] { 9.3f, 8.05f }) Clip(asm, new Vector3(x, cy, fz), Vector3.right, Vector3.up, gap);
            PkCeilingRose(con, new Vector3(7.5f, 3f, 0f));
            asm.Build("FxConduitGen", fx, new Vector3(7.5f, 3f, 0f), false);
        }
        return count;
    }
}
