using System.Collections.Generic;
using UnityEngine;

// 실제 겉면에 닿는 손가락 (2026-12-05, 사용자 "실제로 움켜쥐는 건 안 되나요? 지금은 띄워 놓고 잡는 모양새만 잡는 느낌").
// 전에는 손가락이 근사 모양(GripShapes의 상자·원통, 없으면 경계 상자)에 닿으면 멈춰, 실제 모델 겉면에서 떠 있거나 파고들었다.
// 이제 미리 구운 겉면 점(GripSurfaceData)을 칸으로 나눠 두고, 손가락 마디가 가장 가까운 겉면 점에 닿을 때(마디 굵기만큼) 멈춘다.
// 겉면 자료가 없는 아이템(코드 모델 등)은 예전 근사 모양 그대로다
public partial class HandRig
{
    // 시험·비교용: 끄면 예전 근사 모양으로 쥔다
    public static bool SurfaceGrip = true;

    public sealed class GripSurface
    {
        public readonly Vector3[] Points;
        readonly float cell;
        readonly Dictionary<long, int> start = new Dictionary<long, int>();
        readonly Dictionary<long, int> count = new Dictionary<long, int>();
        readonly int[] order;

        public GripSurface(Vector3[] points, float cellSize)
        {
            Points = points;
            cell = Mathf.Max(0.004f, cellSize);
            int n = points.Length;
            var keys = new long[n];
            order = new int[n];
            for (int i = 0; i < n; i++) { keys[i] = Key(points[i]); order[i] = i; }
            System.Array.Sort(keys, order);
            for (int i = 0; i < n; i++)
            {
                if (i == 0 || keys[i] != keys[i - 1]) { start[keys[i]] = i; count[keys[i]] = 0; }
                count[keys[i]]++;
            }
        }

        long Key(Vector3 p) => Key(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));
        static long Key(int x, int y, int z) => ((long)(x + 4096) << 26) | ((long)(y + 4096) << 13) | (long)(z + 4096);

        // local(아이템 좌표)에서 r 안에 겉면 점이 있는가
        public bool Near(Vector3 local, float r)
        {
            int x0 = Mathf.FloorToInt((local.x - r) / cell), x1 = Mathf.FloorToInt((local.x + r) / cell);
            int y0 = Mathf.FloorToInt((local.y - r) / cell), y1 = Mathf.FloorToInt((local.y + r) / cell);
            int z0 = Mathf.FloorToInt((local.z - r) / cell), z1 = Mathf.FloorToInt((local.z + r) / cell);
            float r2 = r * r;
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                    {
                        long k = Key(x, y, z);
                        if (!start.TryGetValue(k, out int s)) continue;
                        int c = count[k];
                        for (int i = s; i < s + c; i++)
                            if ((Points[order[i]] - local).sqrMagnitude <= r2) return true;
                    }
            return false;
        }
    }

    static readonly Dictionary<string, GripSurface> surfaces = new Dictionary<string, GripSurface>();

    // id 아이템의 겉면 (구운 자료가 없으면 null)
    public static GripSurface SurfaceOf(string id)
    {
        if (!SurfaceGrip || string.IsNullOrEmpty(id)) return null;
        if (surfaces.TryGetValue(id, out var g)) return g;
        var data = GripSurfaceData.Get();
        var pts = data != null ? data.PointsOf(id) : null;
        g = pts != null && pts.Length > 8 ? new GripSurface(pts, Mathf.Max(0.008f, data.spacing * 2f)) : null;
        surfaces[id] = g;
        return g;
    }

    // 손가락이 닿는 모양: 겉면 자료가 있으면 그것 하나(뿌리 = 아이템 모델), 없으면 예전 근사 모양
    public static List<Shape> GripShapesOf(Transform root, string id)
    {
        var g = SurfaceOf(id);
        if (g == null) return ShapesOf(root);
        return new List<Shape> { new Shape { T = root, Kind = 3, Grid = g } };
    }

    static bool HitsSurface(Shape s, Vector3 world, float margin)
    {
        var local = s.T.InverseTransformPoint(world);
        float k = Mathf.Max(1e-4f, Mathf.Abs(s.T.lossyScale.x));
        return s.Grid.Near(local, margin / k);
    }
}
