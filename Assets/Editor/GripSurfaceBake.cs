using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 손에 드는 아이템의 겉면 점 굽기 (2026-12-05, 사용자 "실제로 움켜쥐는 건 안 되나요?"). 결과: Assets/Resources/Items/GripSurface.asset (GripSurfaceData).
// 아이템마다 손에 든 모양(ItemVisuals.Build ... ItemUse.Held: q3 판, HeldOnly)을 원점에 지어, 켜진 메시의 삼각형 위에 넓이에 맞춰 점을 고르게 뿌린다.
// 점은 아이템 뿌리 좌표 (손에 들 때 곱하는 Scale 전). 같은 칸(Spacing/2)에 겹친 점은 하나만 남긴다. 아이템 모델을 바꾸면 다시 굽는다
public static class GripSurfaceBake
{
    const string AssetPath = "Assets/Resources/Items/GripSurface.asset";
    const float Spacing = 0.006f;
    const int MaxPoints = 10000;

    [MenuItem("Tools/핵폭발 생존/손에 드는 아이템 겉면 굽기")]
    public static void BakeMenu() => Debug.Log(Bake());

    public static string Bake()
    {
        var ids = new List<string>();
        foreach (var o in Resources.LoadAll<GameObject>("Items")) ids.Add(o.name);
        ids.Add("flashlight");
        var data = ScriptableObject.CreateInstance<GripSurfaceData>();
        data.spacing = Spacing;
        var log = new System.Text.StringBuilder();
        var done = new HashSet<string>();
        foreach (var id in ids)
        {
            if (!done.Add(id)) continue;
            var root = new GameObject("GripBake_" + id).transform;
            try
            {
                ItemVisuals.Build(id, root, ItemUse.Held);
                var pts = Sample(root);
                if (pts.Count > 8)
                {
                    data.entries.Add(new GripSurfaceData.Entry { id = id, packed = GripSurfaceData.Pack(pts.ToArray()) });
                    log.Append(id).Append(' ').Append(pts.Count).Append("; ");
                }
            }
            catch (System.Exception ex) { log.Append(id).Append(" FAIL ").Append(ex.Message).Append("; "); }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        var old = AssetDatabase.LoadAssetAtPath<GripSurfaceData>(AssetPath);
        if (old != null)
        {
            old.spacing = data.spacing;
            old.entries = data.entries;
            EditorUtility.SetDirty(old);
            AssetDatabase.SaveAssetIfDirty(old);
        }
        else AssetDatabase.CreateAsset(data, AssetPath);
        return "GripSurface baked " + data.entries.Count + " items: " + log;
    }

    static List<Vector3> Sample(Transform root)
    {
        var raw = new List<Vector3>();
        var rng = new System.Random(12345);
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            var rd = mf.GetComponent<Renderer>();
            var mesh = mf.sharedMesh;
            if (rd == null || !rd.enabled || mesh == null || !mf.gameObject.activeInHierarchy) continue;
            var v = mesh.vertices;
            var tris = mesh.triangles;
            var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
            float area2 = Spacing * Spacing;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = v[tris[t]], b = v[tris[t + 1]], c = v[tris[t + 2]];
                raw.Add(a);
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                int n = Mathf.Min(400, Mathf.FloorToInt(area / area2));
                for (int k = 0; k < n; k++)
                {
                    float u = (float)rng.NextDouble(), w = (float)rng.NextDouble();
                    if (u + w > 1f) { u = 1f - u; w = 1f - w; }
                    raw.Add(a + (b - a) * u + (c - a) * w);
                }
            }
        }
        // 같은 칸에 겹친 점은 하나만 (칸이 Spacing/2라 겉면 모양은 그대로). 너무 많으면 칸을 키운다
        float cell = Spacing * 0.5f;
        List<Vector3> outPts;
        do
        {
            var seen = new HashSet<long>();
            outPts = new List<Vector3>();
            foreach (var p in raw)
            {
                long k = ((long)(Mathf.FloorToInt(p.x / cell) + 100000) * 200003L + (Mathf.FloorToInt(p.y / cell) + 100000)) * 200003L + (Mathf.FloorToInt(p.z / cell) + 100000);
                if (seen.Add(k)) outPts.Add(p);
            }
            cell *= 1.4f;
        } while (outPts.Count > MaxPoints);
        return outPts;
    }
}
