using System.Collections.Generic;
using UnityEngine;

// 손에 드는 아이템의 실제 겉면 점들 (2026-12-05, 사용자 "실제로 움켜쥐는 건 안 되나요? 지금은 띄워 놓고 잡는 모양새만 잡는 느낌").
// 손가락은 이 점들에 닿을 때까지 감기고(HandRig.Surface), 물건은 겉면이 손바닥에 닿게 당겨진다(PlayerHands.Grip).
// Tripo 메시는 빌드에서 읽을 수 없게(isReadable 0) 가져오므로, 편집기에서 손에 든 모양(ItemUse.Held: q3 판·HeldOnly)의 삼각형 위에 고르게 점을 뿌려 미리 구워 둔다.
// 굽기: Tools/핵폭발 생존/손에 드는 아이템 겉면 굽기 (Editor/GripSurfaceBake.cs). 점은 아이템 뿌리 좌표 (손에 들 때 곱하는 Scale 전)
public class GripSurfaceData : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public string id;
        public byte[] packed; // 점마다 x·y·z를 16비트 정수로 (Unit m 단위, 작은 끝 먼저): 저장소 크기를 줄인다 (Vector3 글자 저장은 23 MB였다)
        [System.NonSerialized] public Vector3[] points;
    }

    public const float Unit = 0.0005f; // 0.5 mm, 아이템 좌표 ±16 m까지
    public float spacing = 0.006f; // 점 사이 거리 (아이템 좌표 m)

    public static byte[] Pack(Vector3[] pts)
    {
        var b = new byte[pts.Length * 6];
        for (int i = 0; i < pts.Length; i++)
            for (int a = 0; a < 3; a++)
            {
                int q = Mathf.Clamp(Mathf.RoundToInt(pts[i][a] / Unit), short.MinValue, short.MaxValue);
                b[i * 6 + a * 2] = (byte)(q & 0xff);
                b[i * 6 + a * 2 + 1] = (byte)((q >> 8) & 0xff);
            }
        return b;
    }

    static Vector3[] Unpack(byte[] b)
    {
        var pts = new Vector3[b.Length / 6];
        for (int i = 0; i < pts.Length; i++)
        {
            var v = Vector3.zero;
            for (int a = 0; a < 3; a++) v[a] = (short)(b[i * 6 + a * 2] | (b[i * 6 + a * 2 + 1] << 8)) * Unit;
            pts[i] = v;
        }
        return pts;
    }
    public List<Entry> entries = new List<Entry>();

    static GripSurfaceData loaded;
    static bool tried;

    public static GripSurfaceData Get()
    {
        if (!tried) { tried = true; loaded = Resources.Load<GripSurfaceData>("Items/GripSurface"); }
        return loaded;
    }

    public Vector3[] PointsOf(string id)
    {
        foreach (var e in entries)
            if (e.id == id)
            {
                if (e.points == null && e.packed != null) e.points = Unpack(e.packed);
                return e.points;
            }
        return null;
    }
}
