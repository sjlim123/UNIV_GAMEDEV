using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 껍데기 도우미 (맵 리팩토링 1라운드, 2026-12-03): 상자로만 지은 벽·바닥·천장 위에 얹는 얇은 꾸밈 메시.
// 모두 콜라이더가 없다 (길 찾기 지도·충돌·난수는 그대로). 상자(BoxMesh, 정점 24개)는 건드리지 않는다.
//  - TrimStrip: 단면(볼록 다각형)을 선분을 따라 뽑은 띠 (걸레받이, 천장 모서리 띠, 보)
//  - BevelBox: 모서리를 깎은 상자 (개구부 테두리, 부서진 가장자리 조각)
//  - ShellPatch: 알파 그림을 입힌 얇은 판 (얼룩, 스텐실 글자). 렌더러에 데칼 기능이 없어 판으로 대신한다
// 메시 이름(캐시 열쇠)은 mm까지 적는다 (BoxMesh는 cm로 반올림해 얇은 깎임이 뭉개진다).
public static partial class GameSceneBuilder
{
    // 이번 생성에서 껍데기 도우미가 만든 메시 (끝에 한 번 검사한다)
    static readonly List<Mesh> kShellMeshes = new List<Mesh>();

    class ShellBuf
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        // 볼록 다각형 한 장 (평평한 법선). hint 쪽이 바깥이 되게 감는 방향을 맞춘다
        public void Poly(Vector3[] p, Vector2[] uvs, Vector3 hint)
        {
            if (p.Length < 3) return;
            var nrm = Vector3.zero;
            for (int i = 1; i + 1 < p.Length; i++) nrm += Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]);
            if (nrm.sqrMagnitude < 1e-14f) return; // 넓이가 없는 면은 넣지 않는다
            bool flip = Vector3.Dot(nrm, hint) < 0f;
            nrm = (flip ? -nrm : nrm).normalized;
            int b = v.Count;
            for (int i = 0; i < p.Length; i++)
            {
                int k = flip ? p.Length - 1 - i : i;
                v.Add(p[k]); n.Add(nrm); uv.Add(uvs[k]);
            }
            for (int i = 1; i + 1 < p.Length; i++) { t.Add(b); t.Add(b + i); t.Add(b + i + 1); }
        }

        public Mesh ToMesh(string key)
        {
            var m = new Mesh { name = key };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(m, meshContainer);
            meshCache[key] = m;
            kShellMeshes.Add(m);
            return m;
        }
    }

    static string ShellKey(float f) => Mathf.RoundToInt(f * 1000f).ToString();
    static string ShellKey(Vector3 p) => ShellKey(p.x) + "," + ShellKey(p.y) + "," + ShellKey(p.z);

    static GameObject ShellObject(string name, Transform parent, Vector3 pos, Quaternion rot, Mesh mesh, Material mat, bool castShadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    // 단면을 a에서 b까지 곧게 뽑은 띠. 단면 좌표 = (outDir 쪽 거리, 위쪽 높이), a 기준. 단면은 볼록 다각형이고 차례는 아무 방향이나 된다.
    // hidden[i]가 참이면 i번째 변(점 i → 점 i+1)의 면은 만들지 않는다 (벽·천장에 붙어 안 보이는 면). caps: 양 끝 마구리
    static GameObject TrimStrip(string name, Transform parent, Vector3 a, Vector3 b, Vector3 outDir, Vector2[] profile, bool[] hidden, Material mat, float tile = 2.5f, bool caps = true, bool castShadows = false)
    {
        var axis = b - a;
        float len = axis.magnitude;
        if (len < 0.01f || profile == null || profile.Length < 3) return null;
        var dir = axis / len;
        outDir = outDir.normalized;
        var sb = new System.Text.StringBuilder("trim_");
        sb.Append(ShellKey(len)).Append('_').Append(ShellKey(dir)).Append('_').Append(ShellKey(outDir)).Append('_').Append(ShellKey(tile)).Append(caps ? "_c" : "_o");
        for (int i = 0; i < profile.Length; i++) sb.Append('_').Append(ShellKey(profile[i].x)).Append(',').Append(ShellKey(profile[i].y)).Append(hidden != null && hidden[i] ? "h" : "");
        string key = sb.ToString();
        if (!meshCache.TryGetValue(key, out var mesh))
        {
            var buf = new ShellBuf();
            var center = Vector2.zero;
            foreach (var p in profile) center += p;
            center /= profile.Length;
            System.Func<Vector2, float, Vector3> at = (p, s) => dir * s + outDir * p.x + Vector3.up * p.y;
            float run = 0f;
            for (int i = 0; i < profile.Length; i++)
            {
                var p0 = profile[i]; var p1 = profile[(i + 1) % profile.Length];
                float edge = (p1 - p0).magnitude;
                if (edge > 1e-5f && !(hidden != null && hidden[i]))
                {
                    var mid = (p0 + p1) * 0.5f - center;
                    var hint = outDir * mid.x + Vector3.up * mid.y;
                    buf.Poly(new[] { at(p0, 0f), at(p1, 0f), at(p1, len), at(p0, len) },
                        new[] { new Vector2(0f, run / tile), new Vector2(0f, (run + edge) / tile), new Vector2(len / tile, (run + edge) / tile), new Vector2(len / tile, run / tile) }, hint);
                }
                run += edge;
            }
            if (caps)
                foreach (float s in new[] { 0f, len })
                {
                    var pts = new Vector3[profile.Length]; var uvs = new Vector2[profile.Length];
                    for (int i = 0; i < profile.Length; i++) { pts[i] = at(profile[i], s); uvs[i] = profile[i] / tile; }
                    buf.Poly(pts, uvs, s == 0f ? -dir : dir);
                }
            if (buf.t.Count == 0) return null;
            mesh = buf.ToMesh(key);
        }
        return ShellObject(name, parent, a, Quaternion.identity, mesh, mat, castShadows);
    }

    // 모서리 12개를 bevel만큼 깎은 상자 (면 6 + 모서리 띠 12 + 꼭짓점 세모 8). 콜라이더 없음
    static GameObject BevelBox(string name, Transform parent, Vector3 pos, Vector3 size, float bevel, Material mat, float tile = 2.5f, Vector3? euler = null, bool castShadows = true)
    {
        var h = size * 0.5f;
        float bv = Mathf.Clamp(bevel, 0.001f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.45f);
        string key = "bevel_" + ShellKey(size) + "_" + ShellKey(bv) + "_" + ShellKey(tile);
        if (!meshCache.TryGetValue(key, out var mesh))
        {
            var buf = new ShellBuf();
            // 꼭짓점마다 세 점: 축 ax의 면 위에 놓인 점
            System.Func<int, int, int, int, Vector3> P = (ax, sx, sy, sz) => new Vector3(sx * (h.x - (ax == 0 ? 0f : bv)), sy * (h.y - (ax == 1 ? 0f : bv)), sz * (h.z - (ax == 2 ? 0f : bv)));
            // 평면 투영 UV: 법선이 가장 큰 축을 뺀 두 축
            System.Func<Vector3, Vector3, Vector2> UV = (p, nrm) =>
            {
                float axn = Mathf.Abs(nrm.x), ayn = Mathf.Abs(nrm.y), azn = Mathf.Abs(nrm.z);
                if (axn >= ayn && axn >= azn) return new Vector2((p.z + h.z) / tile, (p.y + h.y) / tile);
                if (ayn >= azn) return new Vector2((p.x + h.x) / tile, (p.z + h.z) / tile);
                return new Vector2((p.x + h.x) / tile, (p.y + h.y) / tile);
            };
            System.Action<Vector3[]> Add = pts =>
            {
                var hint = Vector3.zero;
                foreach (var p in pts) hint += p;
                var nrm = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
                if (Vector3.Dot(nrm, hint) < 0f) nrm = -nrm;
                var uvs = new Vector2[pts.Length];
                for (int i = 0; i < pts.Length; i++) uvs[i] = UV(pts[i], nrm);
                buf.Poly(pts, uvs, hint);
            };
            int[] sg = { -1, 1 };
            foreach (int s in sg)
            {
                Add(new[] { P(0, s, -1, -1), P(0, s, 1, -1), P(0, s, 1, 1), P(0, s, -1, 1) });
                Add(new[] { P(1, -1, s, -1), P(1, 1, s, -1), P(1, 1, s, 1), P(1, -1, s, 1) });
                Add(new[] { P(2, -1, -1, s), P(2, 1, -1, s), P(2, 1, 1, s), P(2, -1, 1, s) });
            }
            foreach (int s0 in sg)
                foreach (int s1 in sg)
                {
                    Add(new[] { P(0, s0, s1, -1), P(0, s0, s1, 1), P(1, s0, s1, 1), P(1, s0, s1, -1) }); // x면과 y면 사이 (z를 따라)
                    Add(new[] { P(0, s0, -1, s1), P(0, s0, 1, s1), P(2, s0, 1, s1), P(2, s0, -1, s1) }); // x면과 z면 사이 (y를 따라)
                    Add(new[] { P(1, -1, s0, s1), P(1, 1, s0, s1), P(2, 1, s0, s1), P(2, -1, s0, s1) }); // y면과 z면 사이 (x를 따라)
                }
            foreach (int sx in sg)
                foreach (int sy in sg)
                    foreach (int sz in sg)
                        Add(new[] { P(0, sx, sy, sz), P(1, sx, sy, sz), P(2, sx, sy, sz) });
            mesh = buf.ToMesh(key);
        }
        return ShellObject(name, parent, pos, Quaternion.Euler(euler ?? Vector3.zero), mesh, mat, castShadows);
    }

    // 알파 그림 판: center에 놓이고 normal 쪽을 본다 (그 면에서만 보인다). up = 그림의 위쪽, uv = 그림에서 쓸 칸 (없으면 전체)
    static GameObject ShellPatch(string name, Transform parent, Vector3 center, Vector3 normal, Vector3 up, float width, float height, Material mat, Rect? uv = null)
    {
        normal = normal.normalized;
        var right = Vector3.Cross(normal, up); // 그 면을 마주 본 사람의 오른쪽 (그림의 U가 오른쪽으로 커져 글자가 바로 읽힌다)
        if (right.sqrMagnitude < 1e-8f) return null;
        right.Normalize();
        var up2 = Vector3.Cross(right, normal).normalized;
        var rc = uv ?? new Rect(0f, 0f, 1f, 1f);
        string key = "patch_" + ShellKey(normal) + "_" + ShellKey(up2) + "_" + ShellKey(width) + "_" + ShellKey(height) + "_" + ShellKey(rc.xMin) + "," + ShellKey(rc.yMin) + "," + ShellKey(rc.xMax) + "," + ShellKey(rc.yMax);
        if (!meshCache.TryGetValue(key, out var mesh))
        {
            var buf = new ShellBuf();
            Vector3 dx = right * (width * 0.5f), dy = up2 * (height * 0.5f);
            buf.Poly(new[] { -dx - dy, dx - dy, dx + dy, -dx + dy },
                new[] { new Vector2(rc.xMin, rc.yMin), new Vector2(rc.xMax, rc.yMin), new Vector2(rc.xMax, rc.yMax), new Vector2(rc.xMin, rc.yMax) }, normal);
            mesh = buf.ToMesh(key);
        }
        return ShellObject(name, parent, center, Quaternion.identity, mesh, mat, false);
    }

    // 벽 상자의 옆면 UV를 세로로 vOffset만큼 올린 사본 (문 위 조각 'Above'가 벽 높이 기준 그림의 제 높이를 쓰게). 정점은 24개 그대로다
    static Mesh ShellBoxUvShift(Mesh box, float vOffset)
    {
        string key = box.name + "_v" + ShellKey(vOffset);
        if (meshCache.TryGetValue(key, out var cached)) return cached;
        var m = new Mesh { name = key };
        m.vertices = box.vertices;
        m.normals = box.normals;
        var uv = box.uv; var nr = box.normals;
        for (int i = 0; i < uv.Length; i++) if (Mathf.Abs(nr[i].y) < 0.5f) uv[i].y += vOffset;
        m.uv = uv;
        m.triangles = box.triangles;
        m.RecalculateTangents();
        m.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(m, meshContainer);
        meshCache[key] = m;
        return m;
    }

    // 구간 [s0, s1]에서 cuts(시작·끝 쌍)를 뺀 조각들
    static List<Vector2> ShellRuns(float s0, float s1, params float[] cuts)
    {
        var runs = new List<Vector2> { new Vector2(s0, s1) };
        for (int c = 0; c + 1 < cuts.Length; c += 2)
        {
            float c0 = Mathf.Min(cuts[c], cuts[c + 1]), c1 = Mathf.Max(cuts[c], cuts[c + 1]);
            var next = new List<Vector2>();
            foreach (var r in runs)
            {
                if (c1 <= r.x || c0 >= r.y) { next.Add(r); continue; }
                if (c0 > r.x + 0.01f) next.Add(new Vector2(r.x, c0));
                if (c1 < r.y - 0.01f) next.Add(new Vector2(c1, r.y));
            }
            runs = next;
        }
        return runs;
    }

    // 껍데기 메시 검사: 넓이 없는 삼각형, 길이 없는 법선. 문제 수를 돌려준다
    static int ShellCheckMeshes(out int tris)
    {
        int bad = 0; tris = 0;
        foreach (var m in kShellMeshes)
        {
            if (m == null) continue;
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            tris += t.Length / 3;
            for (int i = 0; i < n.Length; i++) if (n[i].sqrMagnitude < 0.5f) bad++;
            for (int i = 0; i + 2 < t.Length; i += 3)
                if (Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).sqrMagnitude < 1e-16f) bad++;
        }
        return bad;
    }
}
