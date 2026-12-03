using System.Collections.Generic;
using UnityEngine;

// 제작대 공구판 덧판의 계산 부분 (맵 리팩토링 2라운드 b, 2026-12-04): 재기·자리 잡기·그림 그리기.
// 에디터 기능(AssetDatabase·Debug)을 쓰지 않는다: 유니티 밖에서도 같은 코드를 돌려 그림과 자리를 확인한다 (작업 노트 pegboard.md).
// 좌표: 제작대(Workbench) 기준 m. 깊이 d = side × z (공구판 쪽이 큰 값, 방 쪽이 작은 값). 튀어나온 높이 = 판 앞면 깊이 − 그 점의 깊이.
public static partial class GameSceneBuilder
{
    const float PgPitch = 0.0254f;      // 구멍 간격 (1인치)
    const float PgHoleR = 0.003f;       // 구멍 반지름 (지름 6 mm)
    const int PgTileHoles = 8;          // 그림 한 장 = 구멍 8 × 8 (20.32 cm)
    const float PgGap = 0.0035f;        // 덧판을 모델 판 앞면(품질 단계 판 가운데 방 쪽으로 가장 나온 것)에서 띄우는 거리
    const float PgInset = 0.010f;       // 모델 테두리 안쪽에서 들이는 거리
    const float PgEdgeMin = 0.005f;     // 구멍 없는 가장자리의 가장 좁은 폭 (첫 구멍 가장자리까지는 여기에 9.7 mm가 더 붙는다)
    const float PgBandMax = 0.0078f;    // 그림에서 구멍 줄 사이의 구멍 없는 띠 반폭 (12.7 − 3 − 눌린 테 1.5 − 여유 0.4 mm)
    const float PgCell = 0.004f;        // 튀어나온 높이 격자 한 칸
    const float PgFrameW = 0.012f;      // 모델에 테두리가 없는 변에 두르는 접은 강판 띠의 폭
    const float PgToolMin = 0.008f;     // 이보다 많이 튀어나온 칸을 걸린 공구로 본다
    const string PgTexVer = "pegboard-r2b-2"; // 그림 코드를 고치면 올린다

    // 잰 결과
    class PgBoard
    {
        public bool ok; public string why = "";
        public int side = 1;                 // 공구판이 제작대의 +z 쪽이면 1
        public float topY;                   // 상판 윗면
        public float faceD, backD;           // 판 앞면·모델 맨 뒤의 깊이
        public float faceArea;               // 앞면 봉우리의 넓이 (m²)
        public float x0, x1, y0, y1;         // 앞면 범위
        public float rimL, rimR, rimB, rimT; // 모델 테두리 폭 (없으면 0)
        public float rimDepth;               // 테두리가 앞면에서 튀어나온 높이 (가운뎃값)
        public int gw, gh; public float[] prot; // 튀어나온 높이 격자 (x0·y0에서 PgCell씩)
        public float Prot(float x, float y)
        {
            int i = Mathf.FloorToInt((x - x0) / PgCell), j = Mathf.FloorToInt((y - y0) / PgCell);
            return i < 0 || j < 0 || i >= gw || j >= gh ? 0f : prot[j * gw + i];
        }
    }

    // 놓을 자리
    class PgPlan
    {
        public bool ok; public string why = "";
        public float px0, px1, py0, py1;       // 덧판 범위 (제작대 기준 x·y)
        public float d;                        // 덧판 깊이
        public float lift;                     // 가장 좋은 판(Q3)의 앞면에서 덧판까지 (낮은 단계 판이 더 앞에 있으면 PgGap보다 크다)
        public int nx, ny;                     // 구멍 수
        public float bx, by;                   // 구멍 없는 가장자리 폭
        public float bandU, bandV;             // 가장자리가 쓰는 그림 폭 (그림 장 단위)
        public readonly bool[] frame = new bool[4]; // 테두리 띠를 두를 변: 왼·오른·아래·위
        public int toolCells, buried;          // 덧판 안의 (덧판 앞에 보이는) 공구 칸 수, 덧판에 묻히는 칸 수
        public int toolHidden;                 // 공구 칸 가운데 덧판에 묻히는 칸 수 (갈고리 뿌리 등)
        public float toolMin, toolMed, toolMax; // 공구 칸이 덧판 앞으로 나온 높이
        public float W => px1 - px0;
        public float H => py1 - py0;
        const float Tile = PgPitch * PgTileHoles;
        public float U1 => nx / (float)PgTileHoles;
        public float V1 => ny / (float)PgTileHoles;
        static float ToUv(float x, float len, float b, float band, float u1)
        {
            if (x < b) return -band * (1f - x / b);
            if (x <= len - b) return (x - b) / Tile;
            return u1 + band * ((x - (len - b)) / b);
        }
        static float FromUv(float u, float len, float b, float band, float u1)
        {
            if (u < 0f) return b * (1f + u / band);
            if (u <= u1) return b + u * Tile;
            return len - b + b * ((u - u1) / band);
        }
        // 덧판 왼쪽 아래에서 잰 m ↔ UV0
        public float XToU(float x) => ToUv(x, W, bx, bandU, U1);
        public float YToV(float y) => ToUv(y, H, by, bandV, V1);
        // 얼룩 그림(디테일 맵)의 0~1 ↔ 덧판 왼쪽 아래에서 잰 m. 얼룩 그림은 UV0의 [-band, U1 + band]를 한 장으로 덮는다
        public float SToX(float s) => FromUv(-bandU + s * (U1 + 2f * bandU), W, bx, bandU, U1);
        public float TToY(float t) => FromUv(-bandV + t * (V1 + 2f * bandV), H, by, bandV, V1);
        public float XToS(float x) => (XToU(x) + bandU) / (U1 + 2f * bandU);
        public float YToT(float y) => (YToV(y) + bandV) / (V1 + 2f * bandV);
        public Vector2 DetailScale => new Vector2(1f / (U1 + 2f * bandU), 1f / (V1 + 2f * bandV));
        public Vector2 DetailOffset => new Vector2(bandU / (U1 + 2f * bandU), bandV / (V1 + 2f * bandV));
    }

    // 품질 단계 판 하나(Q0~Q3)를 잰 결과: 덧판이 그 판에서도 판 앞·공구 뒤에 오는지 본다
    class PgTier
    {
        public string name = ""; public bool ok; public string why = "";
        public float faceD, faceArea;      // 그 판의 공구판 앞면 깊이·넓이
        public int ahead;                  // 덧판 범위 안에서 덧판보다 2 mm 넘게 앞에 나온 칸 (공구·테두리)
        public float aheadMin, aheadMed;   // 그 칸들이 덧판 앞으로 나온 높이
        public int edge;                   // 그 가운데 덧판 가장자리 12 mm 안의 칸 (테두리가 덧판을 덮는지)
        public float cover;                // 덧판 넓이 가운데 그 판이 앞에서 가리는 비율 (크면 덧판이 판 속에 묻힌 것)
    }

    static float PgS(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // ---------- 재기 ----------
    // p: 가장 좋은 판(Q3)의 점 (제작대 기준), tri: 삼각형. 실패하면 ok = false와 까닭
    static PgBoard PgMeasure(Vector3[] p, int[] tri)
    {
        var b = new PgBoard();
        if (p == null || tri == null || p.Length < 200 || tri.Length < 600) { b.why = "모델 메시가 비었다"; return b; }
        Vector3 mn = p[0], mx = p[0];
        foreach (var q in p) { mn = Vector3.Min(mn, q); mx = Vector3.Max(mx, q); }
        float H = mx.y - mn.y, Wd = mx.x - mn.x;
        if (H < 0.9f || H > 3f || Wd < 1f || Wd > 4f) { b.why = $"모델 크기가 제작대 같지 않다 (폭 {Wd:F2} · 높이 {H:F2})"; return b; }

        // 1) 상판 윗면: 높이 30~80 %에서 위를 보는 넓이가 가장 큰 1 cm 칸 (둘레 칸까지 넓이로 평균)
        int nb = Mathf.CeilToInt(H / 0.01f) + 1;
        var upA = new float[nb]; var upY = new float[nb];
        int nt = tri.Length / 3;
        var cen = new Vector3[nt]; var nrm = new Vector3[nt]; var area = new float[nt];
        for (int t = 0; t < nt; t++)
        {
            Vector3 a = p[tri[t * 3]], c1 = p[tri[t * 3 + 1]], c2 = p[tri[t * 3 + 2]];
            var n = Vector3.Cross(c1 - a, c2 - a);
            float ar = n.magnitude * 0.5f;
            cen[t] = (a + c1 + c2) / 3f; area[t] = ar;
            if (ar < 1e-12f) continue;
            nrm[t] = n / (ar * 2f);
            if (nrm[t].y > 0.9f)
            {
                int k = Mathf.Clamp((int)((cen[t].y - mn.y) / 0.01f), 0, nb - 1);
                upA[k] += ar; upY[k] += ar * cen[t].y;
            }
        }
        int ti = (int)(nb * 0.3f);
        for (int k = ti; k < (int)(nb * 0.8f); k++) if (upA[k] > upA[ti]) ti = k;
        float sa = 0f, sy = 0f;
        for (int k = Mathf.Max(0, ti - 1); k <= Mathf.Min(nb - 1, ti + 1); k++) { sa += upA[k]; sy += upY[k]; }
        if (sa < 0.3f) { b.why = $"상판을 찾지 못했다 (위를 보는 넓이 {sa:F2} m²)"; return b; }
        b.topY = sy / sa;

        // 2) 공구판이 어느 쪽인가: 상판보다 5 cm 넘게 높은 점들의 z 가운뎃값이 모델 가운데의 어느 쪽인지
        var zs = new List<float>();
        foreach (var q in p) if (q.y > b.topY + 0.05f) zs.Add(q.z);
        if (zs.Count < 200) { b.why = $"상판 위에 공구판 점이 없다 ({zs.Count}개)"; return b; }
        zs.Sort();
        b.side = zs[zs.Count / 2] > (mn.z + mx.z) * 0.5f ? 1 : -1;
        int sd = b.side;
        b.backD = sd > 0 ? mx.z : -mn.z;

        // 3) 판 앞면 (PgFacePeak)
        if (!PgFacePeak(p, tri, sd, b.topY, b.backD, out b.faceD, out b.faceArea)) { b.why = "공구판 앞면 봉우리가 없다"; return b; }
        float boardRect = Wd * (mx.y - b.topY);
        if (b.faceArea < boardRect * 0.35f) { b.why = $"공구판 앞면이 너무 좁다 ({b.faceArea:F2} m², 판 자리 {boardRect:F2} m²)"; return b; }
        if (b.backD - b.faceD > 0.08f) { b.why = $"공구판 앞면이 모델 뒤에서 너무 멀다 ({(b.backD - b.faceD) * 1000f:F0} mm)"; return b; }

        // 4) 앞면 범위: 그 깊이(±2 mm)의 평평한 면이 차지하는 x·y
        bool any = false;
        for (int t = 0; t < nt; t++)
        {
            if (area[t] < 1e-12f || Mathf.Abs(nrm[t].z) < 0.9f || cen[t].y < b.topY + 0.004f) continue;
            if (Mathf.Abs(sd * cen[t].z - b.faceD) > 0.002f) continue;
            for (int k = 0; k < 3; k++)
            {
                var q = p[tri[t * 3 + k]];
                if (!any) { b.x0 = b.x1 = q.x; b.y0 = b.y1 = q.y; any = true; }
                else { b.x0 = Mathf.Min(b.x0, q.x); b.x1 = Mathf.Max(b.x1, q.x); b.y0 = Mathf.Min(b.y0, q.y); b.y1 = Mathf.Max(b.y1, q.y); }
            }
        }
        b.y0 = Mathf.Max(b.y0, b.topY);
        if (!any || b.x1 - b.x0 < 0.6f || b.y1 - b.y0 < 0.3f) { b.why = $"공구판 앞면 범위가 이상하다 ({b.x1 - b.x0:F2} × {b.y1 - b.y0:F2})"; return b; }

        // 5) 앞면 앞으로 튀어나온 것(테두리·갈고리·공구)의 높이 격자: 삼각형 안을 반 칸 간격으로 찍어 칸마다 가장 큰 값
        b.gw = Mathf.CeilToInt((b.x1 - b.x0) / PgCell); b.gh = Mathf.CeilToInt((b.y1 - b.y0) / PgCell);
        b.prot = PgAheadGrid(p, tri, sd, b.faceD, b.x0, b.y0, b.y0, b.gw, b.gh);

        // 6) 모델 테두리: 변에서 안쪽으로, 줄의 60 % 넘게 얕게(1~40 mm) 튀어나온 줄이 이어지는 데까지 (공구는 변에 붙어 있지 않다)
        var rimCells = new List<float>();
        b.rimL = PgRim(b, 0, rimCells); b.rimR = PgRim(b, 1, rimCells); b.rimB = PgRim(b, 2, rimCells); b.rimT = PgRim(b, 3, rimCells);
        rimCells.Sort();
        b.rimDepth = rimCells.Count > 0 ? rimCells[rimCells.Count / 2] : 0f;
        b.ok = true;
        return b;
    }

    // 상판 위에서 앞뒤를 보는 평평한 면(|법선 z| > 0.9)의 넓이를 깊이 1 mm 칸에 모아 판 앞면을 찾는다 (맨 뒤 backD에서 15 cm 안).
    // 얇은 판은 앞면·뒷면 두 봉우리가 나온다: 가장 큰 봉우리의 60 %를 넘는 봉우리 가운데 방 쪽 것이 앞면. 감는 방향에 기대지 않는다
    static bool PgFacePeak(Vector3[] p, int[] tri, int sd, float topY, float backD, out float faceD, out float faceArea)
    {
        faceD = 0f; faceArea = 0f;
        const int NB = 150; const float bin = 0.001f;
        var fa = new float[NB]; var fd = new float[NB];
        for (int t = 0; t + 2 < tri.Length; t += 3)
        {
            Vector3 a = p[tri[t]], c1 = p[tri[t + 1]], c2 = p[tri[t + 2]];
            var n = Vector3.Cross(c1 - a, c2 - a);
            float ar = n.magnitude * 0.5f;
            if (ar < 1e-12f || Mathf.Abs(n.z) < 0.9f * ar * 2f) continue;
            var cen = (a + c1 + c2) / 3f;
            if (cen.y < topY + 0.03f) continue;
            float d = sd * cen.z;
            int k = (int)((backD - d) / bin);
            if (backD - d < 0f || k >= NB) continue;
            fa[k] += ar; fd[k] += ar * d;
        }
        // 봉우리 = 이웃 칸까지 더한 넓이 (면이 칸 경계에 걸쳐도 하나로)
        var pk = new float[NB]; float pkMax = 0f;
        for (int k = 0; k < NB; k++)
        {
            pk[k] = fa[k] + (k > 0 ? fa[k - 1] : 0f) + (k + 1 < NB ? fa[k + 1] : 0f);
            pkMax = Mathf.Max(pkMax, pk[k]);
        }
        if (pkMax <= 0f) return false;
        for (int k = NB - 2; k >= 1; k--) // 큰 k = 방 쪽
            if (pk[k] >= pkMax * 0.6f && fa[k] >= fa[k - 1] && fa[k] >= fa[k + 1])
            {
                faceArea = pk[k];
                faceD = (fd[k] + fd[k - 1] + fd[k + 1]) / pk[k];
                return true;
            }
        return false;
    }

    // 기준 깊이 refD보다 방 쪽으로 나온 것(테두리·갈고리·공구)의 높이 격자 (x0·y0에서 PgCell씩, 칸마다 가장 큰 값).
    // 삼각형 안을 반 칸 간격으로 찍는다. yMin 아래(상판과 그 아래)에만 있는 삼각형은 뺀다
    static float[] PgAheadGrid(Vector3[] p, int[] tri, int sd, float refD, float x0, float y0, float yMin, int gw, int gh)
    {
        var g = new float[gw * gh];
        for (int t = 0; t + 2 < tri.Length; t += 3)
        {
            Vector3 a = p[tri[t]], c1 = p[tri[t + 1]], c2 = p[tri[t + 2]];
            if (Vector3.Cross(c1 - a, c2 - a).magnitude * 0.5f < 1e-12f) continue;
            float dmin = Mathf.Min(sd * a.z, Mathf.Min(sd * c1.z, sd * c2.z));
            if (dmin > refD - 0.0008f) continue;                          // 기준 면이거나 그 뒤
            if (Mathf.Max(a.y, Mathf.Max(c1.y, c2.y)) < yMin) continue;   // 상판과 그 아래
            float edge = Mathf.Max((c1 - a).magnitude, Mathf.Max((c2 - a).magnitude, (c2 - c1).magnitude));
            int n = Mathf.Clamp(Mathf.CeilToInt(edge / (PgCell * 0.5f)), 1, 400);
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n - i; j++)
                {
                    var q = a + (c1 - a) * ((float)i / n) + (c2 - a) * ((float)j / n);
                    float pr = refD - sd * q.z;
                    if (pr < 0.0008f) continue;
                    int gx = Mathf.FloorToInt((q.x - x0) / PgCell), gy = Mathf.FloorToInt((q.y - y0) / PgCell);
                    if (gx < 0 || gy < 0 || gx >= gw || gy >= gh) continue;
                    if (pr > g[gy * gw + gx]) g[gy * gw + gx] = pr;
                }
        }
        return g;
    }

    // 품질 단계 판 하나의 공구판 앞면. 상판 높이·공구판 쪽·맨 뒤는 가장 좋은 판에서 잰 것을 그대로 쓴다 (판들은 같은 자리·배율로 놓인다)
    static PgTier PgTierFace(string name, Vector3[] p, int[] tri, PgBoard b)
    {
        var t = new PgTier { name = name };
        if (p == null || tri == null || p.Length < 8 || tri.Length < 36) { t.why = "메시가 비었다"; return t; }
        if (!PgFacePeak(p, tri, b.side, b.topY, b.backD, out t.faceD, out t.faceArea)) { t.why = "앞면 봉우리가 없다"; return t; }
        if (t.faceArea < b.faceArea * 0.5f) { t.why = $"앞면이 너무 좁다 ({t.faceArea:F2} m²)"; return t; }
        if (Mathf.Abs(t.faceD - b.faceD) > 0.05f) { t.why = $"앞면이 가장 좋은 판과 {(b.faceD - t.faceD) * 1000f:F0} mm 다르다"; return t; }
        t.ok = true;
        return t;
    }

    // 그 판에서 덧판 앞으로 나온 것: 공구가 앞에 남는지, 테두리가 덧판을 덮지 않는지, 덧판이 판 속에 묻히지 않는지.
    // all(가장 좋은 판의 격자와 같은 칸)에는 모든 판을 통틀어 덧판 앞으로 가장 많이 나온 높이를 모은다 (나사 자리를 고를 때 쓴다)
    static void PgTierAhead(PgTier t, Vector3[] p, int[] tri, PgBoard b, PgPlan pl, float[] all)
    {
        var g = PgAheadGrid(p, tri, b.side, pl.d, b.x0, b.y0, b.y0, b.gw, b.gh);
        var hs = new List<float>(); int cells = 0;
        for (int j = 0; j < b.gh; j++)
            for (int i = 0; i < b.gw; i++)
            {
                float h = g[j * b.gw + i];
                if (h > all[j * b.gw + i]) all[j * b.gw + i] = h;
                float x = b.x0 + (i + 0.5f) * PgCell, y = b.y0 + (j + 0.5f) * PgCell;
                if (x < pl.px0 || x > pl.px1 || y < pl.py0 || y > pl.py1) continue;
                cells++;
                if (h < 0.002f) continue;
                hs.Add(h);
                if (Mathf.Min(Mathf.Min(x - pl.px0, pl.px1 - x), Mathf.Min(y - pl.py0, pl.py1 - y)) < 0.012f) t.edge++;
            }
        hs.Sort();
        t.ahead = hs.Count;
        if (hs.Count > 0) { t.aheadMin = hs[0]; t.aheadMed = hs[hs.Count / 2]; }
        t.cover = cells > 0 ? hs.Count / (float)cells : 0f;
    }

    // 변 하나의 테두리 폭. edge: 0 왼 · 1 오른 · 2 아래 · 3 위
    static float PgRim(PgBoard b, int edge, List<float> cells)
    {
        bool col = edge < 2;
        int len = col ? b.gw : b.gh, other = col ? b.gh : b.gw;
        int lo = (int)(other * 0.15f), hi = (int)(other * 0.85f);
        int max = Mathf.Min(len / 4, Mathf.CeilToInt(0.12f / PgCell));
        int last = -1;
        var found = new List<float>();
        for (int k = 0; k < max; k++)
        {
            int line = edge == 0 || edge == 2 ? k : len - 1 - k;
            int hit = 0; var mine = new List<float>();
            for (int o = lo; o < hi; o++)
            {
                float pr = col ? b.prot[o * b.gw + line] : b.prot[line * b.gw + o];
                if (pr >= 0.001f && pr <= 0.04f) { hit++; mine.Add(pr); }
            }
            if (hit >= (hi - lo) * 0.6f) { last = k; found.AddRange(mine); }
            else if (k - last > 3) break; // 1.2 cm 넘게 끊기면 끝
        }
        if (last < 0) return 0f;
        cells.AddRange(found);
        return (last + 1) * PgCell;
    }

    // ---------- 자리 잡기 ----------
    // frontD: 품질 단계 판들의 공구판 앞면 가운데 방 쪽으로 가장 나온 깊이 (판이 하나뿐이면 b.faceD).
    // 덧판은 그 앞 PgGap에 놓는다: 어느 단계에서도 판 속에 묻히지 않는다
    static PgPlan PgLayout(PgBoard b, float frontD)
    {
        var pl = new PgPlan();
        float[] rim = { b.rimL, b.rimR, b.rimB, b.rimT };
        var inset = new float[4];
        for (int k = 0; k < 4; k++)
        {
            pl.frame[k] = rim[k] <= 0f;
            inset[k] = pl.frame[k] ? PgFrameW - 0.001f : rim[k] + PgInset; // 테두리가 없는 변: 두르는 띠 밑으로 1 mm 들어간다
        }
        pl.px0 = b.x0 + inset[0]; pl.px1 = b.x1 - inset[1]; pl.py0 = b.y0 + inset[2]; pl.py1 = b.y1 - inset[3];
        pl.d = Mathf.Min(b.faceD, frontD) - PgGap;
        pl.lift = b.faceD - pl.d;
        if (pl.W < 0.5f || pl.H < 0.25f) { pl.why = $"덧판 자리가 너무 작다 ({pl.W:F2} × {pl.H:F2})"; return pl; }
        pl.nx = Mathf.FloorToInt((pl.W - 2f * PgEdgeMin) / PgPitch);
        pl.ny = Mathf.FloorToInt((pl.H - 2f * PgEdgeMin) / PgPitch);
        pl.bx = (pl.W - pl.nx * PgPitch) * 0.5f;
        pl.by = (pl.H - pl.ny * PgPitch) * 0.5f;
        float tile = PgPitch * PgTileHoles;
        pl.bandU = Mathf.Min(pl.bx, PgBandMax) / tile;
        pl.bandV = Mathf.Min(pl.by, PgBandMax) / tile;

        // 걸린 공구가 덧판 앞에 남는지: 덧판 안에서 튀어나온 칸을 센다
        var tools = new List<float>();
        for (int j = 0; j < b.gh; j++)
            for (int i = 0; i < b.gw; i++)
            {
                float x = b.x0 + (i + 0.5f) * PgCell, y = b.y0 + (j + 0.5f) * PgCell;
                if (x < pl.px0 || x > pl.px1 || y < pl.py0 || y > pl.py1) continue;
                float pr = b.prot[j * b.gw + i];
                if (pr <= 0f) continue;
                bool under = pr < pl.lift + 0.002f;
                if (under) pl.buried++;
                if (pr < PgToolMin) continue;
                if (under) { pl.toolHidden++; continue; } // 갈고리 뿌리처럼 낮은 곳: 덧판을 뚫고 나온 것처럼 보인다
                tools.Add(pr - pl.lift);
            }
        tools.Sort();
        pl.toolCells = tools.Count;
        if (tools.Count > 0) { pl.toolMin = tools[0]; pl.toolMed = tools[tools.Count / 2]; pl.toolMax = tools[tools.Count - 1]; }
        if (tools.Count + pl.toolHidden > 20 && (tools.Count < pl.toolHidden || pl.toolMed < 0.008f))
        { pl.why = $"걸린 공구가 덧판에 묻힌다 (보이는 칸 {tools.Count} · 묻힌 칸 {pl.toolHidden}, 가운뎃값 {pl.toolMed * 1000f:F1} mm)"; return pl; }
        pl.ok = true;
        return pl;
    }

    // 덧판 앞면 9칸의 꼭짓점 16개 (가로 4 × 세로 4, 아래 줄부터). pos = 덧판 왼쪽 아래에서 잰 m, uv = UV0
    static void PgSheetGrid(PgPlan pl, out Vector2[] pos, out Vector2[] uv)
    {
        float[] xs = { 0f, pl.bx, pl.W - pl.bx, pl.W }, ys = { 0f, pl.by, pl.H - pl.by, pl.H };
        pos = new Vector2[16]; uv = new Vector2[16];
        for (int j = 0; j < 4; j++)
            for (int i = 0; i < 4; i++)
            {
                pos[j * 4 + i] = new Vector2(xs[i], ys[j]);
                uv[j * 4 + i] = new Vector2(pl.XToU(xs[i]), pl.YToV(ys[j]));
            }
    }

    // 나사 머리 자리 (덧판 왼쪽 아래에서 잰 m): 네 귀 + 위·아래 가운데. 구멍 없는 가장자리 한가운데에 온다
    static List<Vector2> PgScrews(PgPlan pl)
    {
        float mx = (pl.bx + PgPitch * 0.5f - PgHoleR) * 0.5f, my = (pl.by + PgPitch * 0.5f - PgHoleR) * 0.5f;
        // 가운데 나사는 구멍 칸 사이(칸 경계)에 맞춘다
        float midX = pl.bx + (pl.nx / 2) * PgPitch;
        return new List<Vector2>
        {
            new Vector2(mx, my), new Vector2(pl.W - mx, my), new Vector2(mx, pl.H - my), new Vector2(pl.W - mx, pl.H - my),
            new Vector2(midX, my), new Vector2(midX, pl.H - my),
        };
    }

    // 걸린 공구 둘레의 손때 자리: 덧판 범위를 PgCell 칸으로 나눈 격자에 공구 칸을 찍고 세 번 흐린다 (0~1)
    static float[] PgHalo(PgBoard b, PgPlan pl, out int hw, out int hh)
    {
        hw = Mathf.Max(1, Mathf.CeilToInt(pl.W / PgCell)); hh = Mathf.Max(1, Mathf.CeilToInt(pl.H / PgCell));
        var m = new float[hw * hh];
        for (int j = 0; j < hh; j++)
            for (int i = 0; i < hw; i++)
                m[j * hw + i] = b.Prot(pl.px0 + (i + 0.5f) * PgCell, pl.py0 + (j + 0.5f) * PgCell) >= PgToolMin ? 1f : 0f;
        var tmp = new float[hw * hh];
        const int r = 5;
        for (int pass = 0; pass < 3; pass++)
        {
            for (int j = 0; j < hh; j++)
                for (int i = 0; i < hw; i++)
                {
                    float s = 0f;
                    for (int k = -r; k <= r; k++) { int q = i + k; if (q >= 0 && q < hw) s += m[j * hw + q]; }
                    tmp[j * hw + i] = s / (2 * r + 1);
                }
            for (int j = 0; j < hh; j++)
                for (int i = 0; i < hw; i++)
                {
                    float s = 0f;
                    for (int k = -r; k <= r; k++) { int q = j + k; if (q >= 0 && q < hh) s += tmp[q * hw + i]; }
                    m[j * hw + i] = s / (2 * r + 1);
                }
        }
        return m;
    }

    // 얼룩 그림을 다시 그릴지 가르는 표시에 넣는 값 (구멍 수·가장자리·공구 자리가 같으면 같은 값)
    static string PgPlanHash(PgPlan pl, float[] halo)
    {
        uint h = 2166136261u;
        System.Action<int> add = v => { h = (h ^ (uint)v) * 16777619u; };
        add(pl.nx); add(pl.ny); add(Mathf.RoundToInt(pl.bx * 10000f)); add(Mathf.RoundToInt(pl.by * 10000f));
        if (halo != null) foreach (var v in halo) add((int)(v * 31f));
        return h.ToString("x8");
    }

    // ---------- 그림: 이어 붙는 구멍 판 (한 장 = 구멍 8 × 8) ----------
    // what: 0 = 색, 1 = 노멀, 2 = 마스크 (R 금속성 0 · G 가림 · A 매끈함)
    static Color32[] PgTilePixels(int S, int what, int seed)
    {
        int cell = S / PgTileHoles;
        float pxmm = cell / (PgPitch * 1000f);          // 1 mm가 몇 픽셀인지
        float R = PgHoleR * 1000f * pxmm;               // 구멍 반지름 (픽셀)
        float aa = 1.2f;                                // 구멍 가장자리를 무르게 하는 폭 (픽셀)
        var col = what != 1 ? new Color32[S * S] : null;
        var hgt = what == 1 ? new float[S * S] : null;
        var enamel = new Color(0.48f, 0.47f, 0.43f);    // 회백색 에나멜 칠. 0.63은 둘레의 모델 판·테두리(선형 약 0.1)보다 세 배 밝아 손전등 아래 허옇게 떴다: 선형 0.2쯤 (그래도 모델 판의 1.5~2배)
        var holeDark = new Color(0.022f, 0.021f, 0.02f);
        var holeWall = new Color(0.085f, 0.08f, 0.072f); // 구멍 아래쪽으로 비쳐 보이는 뒤 판
        System.Threading.Tasks.Parallel.For(0, S, j =>
        {
            float v = (j + 0.5f) / S;
            float cy = (j % cell) + 0.5f - cell * 0.5f;
            for (int i = 0; i < S; i++)
            {
                float u = (i + 0.5f) / S;
                float cx = (i % cell) + 0.5f - cell * 0.5f;
                float r = Mathf.Sqrt(cx * cx + cy * cy);
                float hole = Mathf.Clamp01(0.5f + (R - r) / aa);
                float fine = ShFbm(u, v, 96, 96, 2, seed + 1), mid = ShFbm(u, v, 8, 8, 3, seed + 2);
                float ring = (1f - PgS(R, R + 0.9f * pxmm, r)) * (1f - hole); // 구멍 둘레에 낀 때
                if (what == 0)
                {
                    var c = enamel * (0.945f + 0.07f * fine + 0.05f * (mid - 0.5f));
                    c = Color.Lerp(c, c * 0.78f, ring);
                    // 구멍 안: 위쪽은 판 그늘로 검고 아래쪽으로 뒤 판이 어렴풋이 비친다. 아래 가장자리에는 판 두께(잘린 면)가 밝게 보인다
                    float t = Mathf.Clamp01(0.5f - cy / (2f * R));
                    var inner = Color.Lerp(holeDark, holeWall, PgS(0.25f, 1f, t)) * (0.9f + 0.2f * fine);
                    float w = 0.7f * pxmm, down = -cy / Mathf.Max(r, 1e-3f);
                    float cres = PgS(R - w, R - 0.3f * w, r) * PgS(0.15f, 0.8f, down);
                    inner = Color.Lerp(inner, enamel * 0.5f, cres * 0.85f);
                    c = Color.Lerp(c, inner, hole);
                    c.a = 1f;
                    col[j * S + i] = c;
                }
                else if (what == 1)
                {
                    // 눌려 들어간 구멍 테: 구멍 가장자리에서 1.5 mm에 걸쳐 올라온다. 구멍 안은 평평
                    hgt[j * S + i] = PgS(R - 0.2f * pxmm, R + 1.3f * pxmm, r) + fine * 0.02f;
                }
                else
                {
                    float occ = Mathf.Lerp(1f, 0.3f, hole) * Mathf.Lerp(1f, 0.85f, ring);
                    float sm = Mathf.Lerp(0.36f + 0.08f * (fine - 0.5f), 0.03f, hole);
                    col[j * S + i] = new Color32(0, (byte)(occ * 255f), 0, (byte)Mathf.Max(8f, sm * 255f));
                }
            }
        });
        return what == 1 ? ShNormal(hgt, S, S, 2f, true) : col;
    }

    // 선 하나를 층에 그린다 (값은 덮임 0~1의 최댓값 × 세기)
    static void PgLine(float[] layer, int w, int h, float x0, float y0, float x1, float y1, float width, float power)
    {
        float dx = x1 - x0, dy = y1 - y0, len2 = Mathf.Max(1e-6f, dx * dx + dy * dy), half = width * 0.5f;
        int ax = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - half - 1f)), bx = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + half + 1f));
        int ay = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - half - 1f)), by = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + half + 1f));
        for (int y = ay; y <= by; y++)
            for (int x = ax; x <= bx; x++)
            {
                float t = Mathf.Clamp01(((x + 0.5f - x0) * dx + (y + 0.5f - y0) * dy) / len2);
                float ex = x + 0.5f - (x0 + dx * t), ey = y + 0.5f - (y0 + dy * t);
                float c = Mathf.Clamp01(half + 0.5f - Mathf.Sqrt(ex * ex + ey * ey)) * power;
                if (c > layer[y * w + x]) layer[y * w + x] = c;
            }
    }

    // ---------- 그림: 덧판 한 장을 덮는 얼룩 (디테일 맵, 0.5 = 그대로) ----------
    // 때·녹·긁힘·손때는 여기에만 그린다: 곱하기라 구멍은 검은 그대로 남고, 이어 붙는 무늬가 생기지 않는다
    static Color32[] PgDetailPixels(PgPlan pl, float[] halo, int hw, int hh, int W, int H, int seed)
    {
        float Wp = pl.W, Hp = pl.H;
        int nx = pl.nx, ny = pl.ny;
        System.Func<float, float, int> Cells = (len, size) => Mathf.Max(1, Mathf.RoundToInt(len / size));
        int cuB = Cells(Wp, 0.45f), cvB = Cells(Hp, 0.45f), cuM = Cells(Wp, 0.09f), cvM = Cells(Hp, 0.09f), cuF = Cells(Wp, 0.012f), cvF = Cells(Hp, 0.012f);
        int cuS = Cells(Wp, 0.02f), cuC = Cells(Wp, 0.014f), cvC = Cells(Hp, 0.014f);

        // 구멍마다: 녹이 피는지, 번진 반지름, 세기, 흘러내린 길이
        var rustR = new float[nx * ny]; var rustP = new float[nx * ny]; var drip = new float[nx * ny];
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                float hx = pl.bx + (i + 0.5f) * PgPitch, hy = pl.by + (j + 0.5f) * PgPitch;
                float damp = ShFbm(hx / Wp, hy / Hp, cuB, cvB, 2, seed + 9);
                float nearEdge = Mathf.Min(Mathf.Min(i, nx - 1 - i), Mathf.Min(j * 2, ny - 1 - j)); // 아래 변 둘레가 더 잘 슨다
                float prob = 0.02f + 0.24f * PgS(0.55f, 0.75f, damp) + (nearEdge < 2 ? 0.1f : 0f);
                if (GrimeHash(i, j, seed + 7) >= prob) continue;
                rustR[j * nx + i] = 0.006f + 0.012f * GrimeHash(i, j, seed + 8);
                rustP[j * nx + i] = 0.5f + 0.45f * GrimeHash(i, j, seed + 10);
                if (GrimeHash(i, j, seed + 11) < 0.55f) drip[j * nx + i] = 0.02f + 0.08f * GrimeHash(i, j, seed + 12);
            }

        // 긁힘: 공구 둘레에 몰리고 나머지는 흩어진다. 공구가 미끄러지는 쪽(아래·비스듬히)으로 조금 휜 세 토막.
        // 굵기 1.8~3.2 px (2048 기준 약 2~3 mm): '매우 높음' 아래 단계는 이 그림을 1024로 쓰므로 그때도 0.9 px 넘게 남는다
        var scr = new float[W * H];
        var rnd = new System.Random(seed);
        System.Func<float, float, float> Halo = (x, y) =>
        {
            if (halo == null) return 0f;
            float fx = Mathf.Clamp(x / PgCell - 0.5f, 0f, hw - 1.001f), fy = Mathf.Clamp(y / PgCell - 0.5f, 0f, hh - 1.001f);
            int ix = (int)fx, iy = (int)fy; float tx = fx - ix, ty = fy - iy;
            int ix1 = Mathf.Min(hw - 1, ix + 1), iy1 = Mathf.Min(hh - 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(halo[iy * hw + ix], halo[iy * hw + ix1], tx), Mathf.Lerp(halo[iy1 * hw + ix], halo[iy1 * hw + ix1], tx), ty);
        };
        int made = 0;
        for (int tries = 0; tries < 900 && made < 54; tries++)
        {
            float x = (float)rnd.NextDouble() * Wp, y = (float)rnd.NextDouble() * Hp;
            float ha = Halo(x, y);
            bool nearTool = ha > 0.1f && ha < 0.85f;
            if (!nearTool && rnd.NextDouble() > 0.12) continue;
            float ang = (-90f + ((float)rnd.NextDouble() - 0.5f) * (nearTool ? 100f : 170f)) * Mathf.Deg2Rad;
            float len = 0.02f + 0.1f * (float)rnd.NextDouble() * (float)rnd.NextDouble();
            float bend = ((float)rnd.NextDouble() - 0.5f) * 0.5f;
            float wpx = 1.8f + 1.4f * (float)rnd.NextDouble(), pw = 0.35f + 0.65f * (float)rnd.NextDouble();
            for (int sgm = 0; sgm < 3; sgm++)
            {
                float nxm = x + Mathf.Cos(ang) * len / 3f, nym = y + Mathf.Sin(ang) * len / 3f;
                PgLine(scr, W, H, pl.XToS(Mathf.Clamp(x, 0f, Wp)) * W, pl.YToT(Mathf.Clamp(y, 0f, Hp)) * H,
                    pl.XToS(Mathf.Clamp(nxm, 0f, Wp)) * W, pl.YToT(Mathf.Clamp(nym, 0f, Hp)) * H, wpx, pw);
                x = nxm; y = nym; ang += bend;
            }
            made++;
        }

        var grime = new Color(0.60f, 0.56f, 0.50f);     // 먼지·기름때 (곱하는 값)
        var grease = new Color(0.56f, 0.52f, 0.45f);    // 손때
        var rustLight = new Color(0.86f, 0.60f, 0.38f); // 옅은 녹물
        var rustDeep = new Color(0.46f, 0.25f, 0.14f);  // 짙은 녹
        var px = new Color32[W * H];
        System.Threading.Tasks.Parallel.For(0, H, j =>
        {
            float y = pl.TToY((j + 0.5f) / H), uy = y / Hp;
            for (int i = 0; i < W; i++)
            {
                float x = pl.SToX((i + 0.5f) / W), ux = x / Wp;
                float e = Mathf.Min(Mathf.Min(x, Wp - x), Mathf.Min(y, Hp - y));
                float big = ShFbm(ux, uy, cuB, cvB, 4, seed + 1), big2 = ShFbm(ux, uy, cuB, cvB, 3, seed + 21);
                float mid = ShFbm(ux, uy, cuM, cvM, 3, seed + 2), fine = ShFbm(ux, uy, cuF, cvF, 2, seed + 3);
                var f = Color.white * (0.94f + 0.13f * big);
                // 때: 넓은 얼룩, 상판 가까운 아래쪽, 가장자리
                float g = PgS(0.5f, 0.74f, big2) * 0.3f + PgS(0.24f, 0f, y) * (0.16f + 0.3f * mid) + PgS(0.035f, 0f, e) * 0.3f;
                f = Color.Lerp(f, f * grime, Mathf.Clamp01(g));
                // 위에서 흘러내린 물 자국 (가늘고 옅게)
                float streak = PgS(0.6f, 0.82f, ShFbm(ux, uy * 0.15f, cuS, 1, 2, seed + 5)) * PgS(0.15f * Hp, 0.9f * Hp, y) * (0.5f + 0.5f * mid);
                f = Color.Lerp(f, f * new Color(0.8f, 0.74f, 0.66f), streak * 0.5f);
                // 걸린 공구: 뒤는 덜 바랬고, 둘레에는 손때가 묻었다
                float ha = Halo(x, y);
                float smudge = PgS(0.06f, 0.3f, ha) * (1f - PgS(0.5f, 0.9f, ha)) * (0.3f + 0.6f * mid);
                f = Color.Lerp(f, f * grease, Mathf.Clamp01(smudge));
                f *= 1f + 0.05f * PgS(0.6f, 0.95f, ha);
                // 녹: 가장자리에서 번진 것
                float rust = PgS(0.012f + 0.03f * big, 0f, e) * PgS(0.42f, 0.62f, mid * 0.55f + big2 * 0.45f) * (y < 0.06f ? 1f : 0.6f);
                // 녹: 구멍에서 핀 것과 그 아래로 흘러내린 것
                int i0 = Mathf.FloorToInt((x - pl.bx) / PgPitch), j0 = Mathf.FloorToInt((y - pl.by) / PgPitch);
                for (int dj = -1; dj <= 5; dj++)
                {
                    int hj = j0 + dj; if (hj < 0 || hj >= ny) continue;
                    for (int di = -1; di <= 1; di++)
                    {
                        int hi = i0 + di; if (hi < 0 || hi >= nx) continue;
                        float rr = rustR[hj * nx + hi]; if (rr <= 0f) continue;
                        float hx = pl.bx + (hi + 0.5f) * PgPitch, hy = pl.by + (hj + 0.5f) * PgPitch;
                        float ddx = x - hx, ddy = y - hy, pw = rustP[hj * nx + hi];
                        if (dj <= 1)
                        {
                            float dd = Mathf.Sqrt(ddx * ddx + ddy * ddy) * (0.75f + 0.5f * mid);
                            rust = Mathf.Max(rust, PgS(rr, PgHoleR * 0.8f, dd) * pw);
                        }
                        float dl = drip[hj * nx + hi];
                        if (dl > 0f && ddy < 0f && -ddy < dl)
                        {
                            float k = -ddy / dl, wd = 0.0028f * (1f - k) + 0.0007f;
                            rust = Mathf.Max(rust, PgS(wd, wd * 0.3f, Mathf.Abs(ddx + (mid - 0.5f) * 0.002f)) * Mathf.Pow(1f - k, 0.7f) * pw * 0.65f);
                        }
                    }
                }
                // 작은 칠 벗겨짐 (드문드문, 얼룩진 자리에)
                float chip = PgS(0.73f, 0.77f, ShFbm(ux, uy, cuC, cvC, 3, seed + 13) + (fine - 0.5f) * 0.06f) * PgS(0.48f, 0.64f, big2);
                rust = Mathf.Max(rust, chip * 0.7f);
                var rc = Color.Lerp(rustLight, rustDeep, PgS(0.3f, 0.9f, rust)) * (0.88f + 0.24f * fine);
                f = Color.Lerp(f, f * rc, Mathf.Clamp01(rust));
                // 긁힘: 칠이 벗겨져 어두운 쇠가 보인다
                f = Color.Lerp(f, f * 0.58f, scr[j * W + i] * 0.85f);
                px[j * W + i] = ShDetail(f);
            }
        });
        return px;
    }
}
