using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 도시 방공호 철문을 벽돌 아치에 맞게 둥글게 (12-04 사용자 "철문을 방공호 벽돌에 맞게 둥글게 깎을수있을까요?").
// BuildHatch가 공유 BulkheadDoor로 지은 네모 문짝·판·볼트·테두리를 이 해치에서만 다듬는다 (방공호 출구 등 다른 곳의 BulkheadDoor는 그대로):
//  문짝·판 윗부분을 벽돌 아치와 같은 중심(해치 로컬 y 1.6)의 반원으로, 테두리 위·옆 막대를 기둥 + 반원 띠로, 위쪽 볼트는 호를 따라 다시 박고,
//  반원 밖으로 나가던 맨 위 경첩·걸쇠는 안으로 내리고, 문 위 붉은 등은 벽돌 아치 머릿돌 앞으로 올린다.
// 문짝 충돌 상자·이름·CityExit·바퀴·레버·연출 좌표는 그대로 (문짝이 작아지기만 해서 열릴 때 닿는 곳이 없다). 메시는 정점 24개가 아니다
public static partial class GameSceneBuilder
{
    const float KbdSpringY = 1.6f; // 벽돌 아치 중심 높이 (BuildHatchMound의 BrickArch center y)

    static void KBunkerRoundDoor(Transform g)
    {
        var leaf = g.Find("HatchDoor");
        if (leaf == null) { Debug.LogWarning("[GameSceneBuilder] 방공호 철문 둥글게: HatchDoor가 없어 건너뜀"); return; }
        const float w = 1.1f, h = 2.1f, t = 0.08f;
        float hw = w / 2f, zf = t / 2f;
        var lp = leaf.localPosition;            // (0, 1.05, 1.53)
        float ys = KbdSpringY - lp.y;           // 문짝 로컬에서 반원이 시작하는 높이 (0.55)
        var dark = M["tire"];
        var rust = M["metal"];
        int removed = 0, added = 0;

        // 1) 문짝과 겉판: 윗부분 반원
        leaf.GetComponent<MeshFilter>().sharedMesh = KbdRoundSlab("hatch_leaf_round", hw, -h / 2f, ys, t, 1.2f);
        var panel = leaf.Find("Panel");
        if (panel != null) panel.GetComponent<MeshFilter>().sharedMesh = KbdRoundSlab("hatch_panel_round", hw - 0.1f, -(h / 2f - 0.1f), ys - panel.localPosition.y, 0.024f, 1.2f);

        // 2) 문짝 볼트: 반원 위쪽 것을 빼고 호를 따라 다시 (가장자리에서 5.5 cm 안)
        var kill = new List<GameObject>();
        foreach (Transform c in leaf) if (c.name == "Bolt" && c.localPosition.y > ys + 0.01f) kill.Add(c.gameObject);
        foreach (var go in kill) { Object.DestroyImmediate(go); removed++; }
        float rb = hw - 0.055f;
        int nb = Mathf.Max(6, Mathf.RoundToInt(Mathf.PI * rb / 0.15f));
        for (int i = 1; i < nb; i++) // 양 끝(반원 시작점)은 옆줄 볼트와 겹치니 뺀다
        {
            float a = Mathf.PI * i / nb;
            Prim(PrimitiveType.Cylinder, "Bolt", leaf, new Vector3(Mathf.Cos(a) * rb, ys + Mathf.Sin(a) * rb, zf + 0.005f), new Vector3(0.028f, 0.007f, 0.028f), dark, new Vector3(90, 0, 0));
            added++;
        }

        // 3) 위 걸쇠: 반원 꼭대기 안으로 (팔 끝이 문짝 밖으로 나가지 않게)
        foreach (Transform c in leaf)
            if (c.name == "Dog" && c.localPosition.y > ys) c.localPosition = new Vector3(0f, ys + hw - 0.15f, c.localPosition.z);

        // 4) 맨 위 경첩: 반원 시작점 아래로 (문짝 쪽 팔 + 문틀 쪽 블록·핀·덮개를 같은 만큼)
        float hingeTop = ys - 0.12f;
        foreach (Transform c in leaf)
            if (c.name == "HingeArm" && c.localPosition.y > ys - 0.05f)
            {
                float dy = hingeTop - c.localPosition.y;
                c.localPosition += new Vector3(0, dy, 0);
                foreach (Transform s in g)
                    if ((s.name == "HingeBlock" || s.name == "HingePin" || s.name == "HingeCap") && s.localPosition.y > lp.y + ys - 0.2f)
                        s.localPosition += new Vector3(0, dy, 0);
            }

        // 5) 테두리: 위 막대를 빼고 옆 막대는 반원 시작점까지, 그 위는 반원 띠. 테두리 볼트도 호를 따라
        float rz = lp.z + t / 2f + 0.02f;
        float rIn = hw + 0.02f, rOut = hw + 0.16f, rMid = (rIn + rOut) / 2f;
        var rimKill = new List<GameObject>();
        foreach (Transform c in g)
        {
            if (c.name == "RimTop") rimKill.Add(c.gameObject);
            else if (c.name == "RimBolt" && c.localPosition.y > KbdSpringY - 0.01f) rimKill.Add(c.gameObject);
            else if (c.name == "RimL" || c.name == "RimR")
            {
                float y0 = lp.y - h / 2f;
                c.GetComponent<MeshFilter>().sharedMesh = BoxMesh(new Vector3(0.14f, KbdSpringY - y0, 0.07f), 1f);
                c.localPosition = new Vector3(c.localPosition.x, (y0 + KbdSpringY) / 2f, c.localPosition.z);
            }
        }
        foreach (var go in rimKill) { Object.DestroyImmediate(go); removed++; }
        var band = new GameObject("RimArch");
        band.transform.SetParent(g, false);
        band.transform.localPosition = new Vector3(lp.x, KbdSpringY, rz);
        band.AddComponent<MeshFilter>().sharedMesh = KbdHalfRing("hatch_rim_arch", rIn, rOut, 0.07f, 1f);
        band.AddComponent<MeshRenderer>().sharedMaterial = rust;
        GameObjectUtility.SetStaticEditorFlags(band, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        added++;
        int nr = Mathf.Max(8, Mathf.RoundToInt(Mathf.PI * rMid / 0.16f));
        for (int i = 1; i < nr; i++)
        {
            float a = Mathf.PI * i / nr;
            Prim(PrimitiveType.Cylinder, "RimBolt", g, new Vector3(lp.x + Mathf.Cos(a) * rMid, KbdSpringY + Mathf.Sin(a) * rMid, rz + 0.04f), new Vector3(0.034f, 0.01f, 0.034f), dark, new Vector3(90, 0, 0));
            added++;
        }

        // 6) 붉은 등: 테두리 반원 꼭대기(y 2.31)와 겹치지 않게 벽돌 아치 머릿돌 앞으로 (빛도 같은 만큼)
        var lamp = g.Find("Lamp");
        float lampDy = 0f;
        if (lamp != null) { lampDy = 2.47f - lamp.localPosition.y; lamp.localPosition = new Vector3(lamp.localPosition.x, 2.47f, 1.62f); }
        var beacon = g.Find("BeaconLight");
        if (beacon != null) beacon.localPosition += new Vector3(0, lampDy, 0);

        Debug.Log($"[GameSceneBuilder] 방공호 철문 둥글게: 반원 중심 y {KbdSpringY}, 문짝 반지름 {hw:0.00}, 테두리 띠 {rIn:0.00}~{rOut:0.00} — 뺀 부품 {removed}, 새 부품 {added}, 등 {lampDy:+0.00;-0.00} m");
    }

    // 아래는 네모, 위는 반원(반지름 hw, 중심 (0, ys))인 두께 t 판. 앞(+z)·뒤·옆면. UV는 m 단위 / tile
    static Mesh KbdRoundSlab(string key, float hw, float yBottom, float ys, float t, float tile)
    {
        if (meshCache.TryGetValue(key, out var cached)) return cached;
        var outline = new List<Vector2> { new Vector2(-hw, yBottom), new Vector2(hw, yBottom) };
        const int seg = 24;
        for (int i = 0; i <= seg; i++) { float a = Mathf.PI * i / seg; outline.Add(new Vector2(Mathf.Cos(a) * hw, ys + Mathf.Sin(a) * hw)); }
        return KbdExtrude(key, outline, new Vector2(0f, (yBottom + ys) * 0.5f), t, tile);
    }

    // 반원 띠 (안 반지름 r0, 바깥 r1, 두께 t). 중심 원점, 위쪽 반
    static Mesh KbdHalfRing(string key, float r0, float r1, float t, float tile)
    {
        if (meshCache.TryGetValue(key, out var cached)) return cached;
        const int seg = 24;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float zf = t / 2f;
        System.Action<int, int, int, Vector3> T = (a, b, c, nrm) =>
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), nrm) < 0) { tri.Add(a); tri.Add(c); tri.Add(b); } else { tri.Add(a); tri.Add(b); tri.Add(c); }
        };
        foreach (float z in new[] { zf, -zf })
        {
            var nrm = new Vector3(0, 0, Mathf.Sign(z));
            int s0 = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * i / seg, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * r0, s * r0, z)); n.Add(nrm); uv.Add(new Vector2(c * r0 / tile, s * r0 / tile));
                v.Add(new Vector3(c * r1, s * r1, z)); n.Add(nrm); uv.Add(new Vector2(c * r1 / tile, s * r1 / tile));
            }
            for (int i = 0; i < seg; i++) { int a = s0 + i * 2; T(a, a + 1, a + 3, nrm); T(a, a + 3, a + 2, nrm); }
        }
        // 안·바깥 곡면
        foreach (var (r, sgn) in new[] { (r0, -1f), (r1, 1f) })
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.PI * i / seg, a1 = Mathf.PI * (i + 1) / seg;
                var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0); var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0);
                int k = v.Count; float u0 = r * a0 / tile, u1 = r * a1 / tile;
                v.Add(d0 * r + new Vector3(0, 0, zf)); v.Add(d1 * r + new Vector3(0, 0, zf)); v.Add(d1 * r - new Vector3(0, 0, zf)); v.Add(d0 * r - new Vector3(0, 0, zf));
                n.Add(d0 * sgn); n.Add(d1 * sgn); n.Add(d1 * sgn); n.Add(d0 * sgn);
                uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u1, t / tile)); uv.Add(new Vector2(u0, t / tile));
                var mid = (d0 + d1).normalized * sgn;
                T(k, k + 1, k + 2, mid); T(k, k + 2, k + 3, mid);
            }
        // 양 끝 (반원 시작점의 아래를 보는 면)
        foreach (float sx in new[] { -1f, 1f })
        {
            int k = v.Count;
            v.Add(new Vector3(sx * r0, 0, zf)); v.Add(new Vector3(sx * r1, 0, zf)); v.Add(new Vector3(sx * r1, 0, -zf)); v.Add(new Vector3(sx * r0, 0, -zf));
            for (int q = 0; q < 4; q++) n.Add(Vector3.down);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2((r1 - r0) / tile, 0)); uv.Add(new Vector2((r1 - r0) / tile, t / tile)); uv.Add(new Vector2(0, t / tile));
            T(k, k + 1, k + 2, Vector3.down); T(k, k + 2, k + 3, Vector3.down);
        }
        return KbdFinish(key, v, n, uv, tri);
    }

    // 볼록한 윤곽선(시계 반대 방향, xy)을 z로 t만큼 밀어 판을 만든다. 앞·뒤는 c에서 부채꼴, 옆은 변마다 평평한 면
    static Mesh KbdExtrude(string key, List<Vector2> o, Vector2 c, float t, float tile)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float zf = t / 2f;
        System.Action<int, int, int, Vector3> T = (a, b, cc, nrm) =>
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[cc] - v[a]), nrm) < 0) { tri.Add(a); tri.Add(cc); tri.Add(b); } else { tri.Add(a); tri.Add(b); tri.Add(cc); }
        };
        foreach (float z in new[] { zf, -zf })
        {
            var nrm = new Vector3(0, 0, Mathf.Sign(z));
            int ci = v.Count; v.Add(new Vector3(c.x, c.y, z)); n.Add(nrm); uv.Add(c / tile);
            int s0 = v.Count;
            foreach (var p in o) { v.Add(new Vector3(p.x, p.y, z)); n.Add(nrm); uv.Add(p / tile); }
            for (int i = 0; i < o.Count; i++) T(ci, s0 + i, s0 + (i + 1) % o.Count, nrm);
        }
        float run = 0f;
        for (int i = 0; i < o.Count; i++)
        {
            var a = o[i]; var b = o[(i + 1) % o.Count];
            var e = b - a; if (e.sqrMagnitude < 1e-10f) continue;
            var nrm = new Vector3(e.y, -e.x, 0).normalized; // 시계 반대 윤곽선의 바깥쪽
            int k = v.Count; float len = e.magnitude;
            v.Add(new Vector3(a.x, a.y, zf)); v.Add(new Vector3(b.x, b.y, zf)); v.Add(new Vector3(b.x, b.y, -zf)); v.Add(new Vector3(a.x, a.y, -zf));
            for (int q = 0; q < 4; q++) n.Add(nrm);
            uv.Add(new Vector2(run / tile, 0)); uv.Add(new Vector2((run + len) / tile, 0)); uv.Add(new Vector2((run + len) / tile, t / tile)); uv.Add(new Vector2(run / tile, t / tile));
            run += len;
            T(k, k + 1, k + 2, nrm); T(k, k + 2, k + 3, nrm);
        }
        return KbdFinish(key, v, n, uv, tri);
    }

    static Mesh KbdFinish(string key, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri)
    {
        var m = new Mesh { name = key };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateTangents(); m.RecalculateBounds();
        if (meshContainer != null) AssetDatabase.AddObjectToAsset(m, meshContainer);
        meshCache[key] = m;
        return m;
    }
}
