using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 도시 북쪽 터널 입구 머리벽의 앞면 판 (12-04, 엔딩 크레인 장면에서 사용자 지적 "구멍 주위가 부들부들한 텍스처").
// 예전에는 아치 토막 16개(토막마다 돌아 결이 다르고 6% 겹침)와 옆 기둥·위 블록의 앞면이 같은 z에서 겹쳐 깜빡였다.
// 앞면을 이 판 한 장으로 덮는다: 바깥 네모(x ±halfW, y 0~top) 안에 아래는 네모(x ±rad, y 0~H), 위는 반원(반지름 rad, 중심 (0, H))인 구멍.
// 앞(+z)만 보이는 평면, UV는 x/tile·y/tile 평면 투영이라 옆 기둥·위 블록과 같은 결로 이어진다. 콜라이더 없음 (뒤 덩어리들이 막는다)
public static partial class GameSceneBuilder
{
    static void KTunnelFacePlate(Transform t, float rad, float H, float halfW, float top, float z, Material mat, float tile)
    {
        string key = $"tunnel_face_{rad:0.00}_{H:0.00}_{halfW:0.00}_{top:0.00}";
        if (!meshCache.TryGetValue(key, out var m))
        {
            var v = new List<Vector3>(); var tri = new List<int>();
            System.Action<Vector2, Vector2, Vector2, Vector2> Quad = (a, b, c, d) =>
            {
                int k = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                // +z를 보는 면 (BoxMesh와 같은 감기: Cross(b-a, c-a)가 법선 쪽)
                if (Vector3.Cross((Vector3)(b - a), (Vector3)(c - a)).z > 0) { tri.Add(k); tri.Add(k + 1); tri.Add(k + 2); tri.Add(k); tri.Add(k + 2); tri.Add(k + 3); }
                else { tri.Add(k); tri.Add(k + 2); tri.Add(k + 1); tri.Add(k); tri.Add(k + 3); tri.Add(k + 2); }
            };
            // 아래 양옆: 구멍 옆 네모
            foreach (float s in new[] { -1f, 1f })
                Quad(new Vector2(s * rad, 0), new Vector2(s * halfW, 0), new Vector2(s * halfW, H), new Vector2(s * rad, H));
            // 위: 반원 둘레의 점에서 중심 반대쪽으로 바깥 네모까지 뻗은 띠 (모서리 각도를 넣어 네모 모서리가 정확히 덮이게)
            var angles = new List<float>();
            const int seg = 48;
            for (int i = 0; i <= seg; i++) angles.Add(Mathf.PI * i / seg);
            float corner = Mathf.Atan2(top - H, halfW);
            angles.Add(corner); angles.Add(Mathf.PI - corner);
            angles.Sort();
            System.Func<float, Vector2> Outer = a =>
            {
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float tx = Mathf.Abs(c) > 1e-5f ? halfW / Mathf.Abs(c) : float.MaxValue;
                float ty = s > 1e-5f ? (top - H) / s : float.MaxValue;
                float d = Mathf.Min(tx, ty);
                return new Vector2(c * d, H + s * d);
            };
            for (int i = 0; i + 1 < angles.Count; i++)
            {
                float a0 = angles[i], a1 = angles[i + 1];
                if (a1 - a0 < 1e-5f) continue;
                var i0 = new Vector2(Mathf.Cos(a0) * rad, H + Mathf.Sin(a0) * rad);
                var i1 = new Vector2(Mathf.Cos(a1) * rad, H + Mathf.Sin(a1) * rad);
                Quad(i0, Outer(a0), Outer(a1), i1);
            }
            var verts = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            foreach (var p in v) { verts.Add(new Vector3(p.x, p.y, 0f)); n.Add(Vector3.forward); uv.Add(new Vector2(p.x / tile, p.y / tile)); }
            m = new Mesh { name = key };
            m.SetVertices(verts); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            if (meshContainer != null) AssetDatabase.AddObjectToAsset(m, meshContainer);
            meshCache[key] = m;
        }
        var go = new GameObject("HeadwallFace");
        go.transform.SetParent(t, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
    }
}
