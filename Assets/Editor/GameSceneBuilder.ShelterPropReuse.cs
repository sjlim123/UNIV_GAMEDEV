using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 남은 상자·원통 소품 손보기 (맵 리팩토링 2라운드, 2026-12-04). ShelterFixturePass(GameSceneBuilder.ShelterPipes.cs)가 Tripo 소품 패스 뒤에 부른다.
//  1) 선반 장식 깡통(Shelf/Can) → 아이템 모델 canned_food (낸 프리팹의 Model: 품질별 판 + QualityLod 그대로라 설정의 세부 묘사 단계가 그대로 먹는다)
//  2) 제작대 망치 → 아이템 모델 hammer. HammerHandle·HammerHead는 겉모습만 떼고 자리·크기 그대로 둔다 (Workbench.cs BuildHammerPivot이 읽는다)
//  3) 탁자 지도(Table/Map) → 접었다 편 종이 한 장 + 코드로 그린 대피 경로 약도 (글자 없음)
//  4) 탁자 컵(Table/Mug) → 손잡이 달린 법랑 컵 (Tripo 컵은 승인 대기라 그때까지 코드 메시)
// 원칙: 콜라이더·불빛을 더하지 않는다. 방공호 난수(씨앗 7)를 뽑지 않는다 (따로 둔 System.Random만). 함께 쓰는 재질·도우미는 읽기만 한다.
// 깡통 라벨은 없다: 라벨은 런타임(ItemVisuals.Overlay, private)이 그리는데 Assets/Scripts는 이번에 건드리지 않는다
public static partial class GameSceneBuilder
{
    static readonly string[] kPrMatKeys = { "prMap", "prMug" };
    const string PrItemHolder = "ItemProp_";   // Tripo_로 시작하지 않는다 (Tripo_* 물체는 판 이름·재질 이름 검사를 받는다, Apt102Probe)
    const float PrTableTop = 0.79f;            // 탁자 윗면 (Table 기준. Tripo 탁자도 상자 맞춤이라 같은 높이)
    const float PrBenchTop = 0.94f;            // 제작대 윗면 (Workbench 기준, TsFitWorkbenchTop)
    const float PrMapW = 0.6f, PrMapD = 0.45f; // 지도 종이 크기 (예전 상자와 같다)
    // 장식으로 놓는 아이템 모델의 LOD 칸 높이 (화면 높이 비율). 아이템 프리팹 값(0.023…)은 손에 든 물건 기준이라 방 어디서나 가장 좋은 판이 그려진다
    // (깡통 1만 2천 · 망치 1만 6천 삼각형). 장식에는 과해서 도시 소품(QualityLod 기본값)처럼 가까이에서만 좋은 판이 나오게 한다. 품질 단계 전환(QualityLod)은 그대로다.
    // 깡통(12 cm): 약 0.4 m 안 1만 2천 → 1 m 안 3천 → 3 m 안 1천 → 그 밖 300. 망치(30 cm): 약 0.5 m 안 1만 6천 → 1.3 m 안 5천 → 5 m 안 1천 5백 → 그 밖 500 (시야각 60° 기준)
    static readonly float[] kPrCanLod = { 0.25f, 0.1f, 0.035f, 0.0015f };
    static readonly float[] kPrHammerLod = { 0.5f, 0.2f, 0.05f, 0.0015f };

    static void ShelterPropReuse(Transform root)
    {
        ShelterPropMaterialsSafe();
        var rnd = new System.Random(2204);
        int before = kPkMeshes.Count;
        string cans = "", hammer = "", map = "", mug = "";
        try { cans = PrCans(root, rnd); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 소품: 선반 깡통을 바꾸다 멈춤 — " + e); }
        try { hammer = PrHammer(root); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 소품: 망치를 바꾸다 멈춤 — " + e); }
        try { map = PrMap(root); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 소품: 지도를 바꾸다 멈춤 — " + e); }
        try { mug = PrMug(root); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 소품: 컵을 바꾸다 멈춤 — " + e); }
        int tris = 0;
        for (int i = before; i < kPkMeshes.Count; i++) if (kPkMeshes[i] != null) tris += kPkMeshes[i].triangles.Length / 3;
        Debug.Log($"[GameSceneBuilder] Shelter 소품: {cans}, {hammer}, {map}, {mug} — 새 메시 {kPkMeshes.Count - before}개 · 삼각형 {tris}");
    }

    // ---------- 재질 ----------
    // 지도 종이 M_ShelterMapPaper: 타격 효과 표(ImpactSurface.cs)에 없는 이름이라 맞은 콜라이더 이름(Top → 나무)으로 읽힌다 (종이 밑의 탁자를 친 소리).
    // 컵 M_Steel_ShelterMug: 앞부분 M_Steel이 쇠로 읽힌다 (예전 M_RustyMetal과 같은 종류).
    // 만들다 멈추면 열쇠를 지워 예전 재질(cloth·metal)을 읽기만 한다
    static void ShelterPropMaterialsSafe()
    {
        foreach (var k in kPrMatKeys) M.Remove(k);
        try
        {
            // 그림 코드를 고치면 파일 이름의 r2a를 올린다 (ShellTex의 표시는 껍데기 그림과 함께 쓰는 값이라 건드리지 않는다)
            var mapA = ShellTex("table_map_r2a", 1024, 1024, false, 1024, () => ShelterMapPixels(6100, 1024, 1024), repeat: false);
            var paper = TexMat("M_ShelterMapPaper", null, new Color(0.9f, 0.88f, 0.84f), 0.08f, 0f);
            if (mapA != null) { paper.SetTexture("_BaseMap", mapA); paper.SetTexture("_MainTex", mapA); }
            else { paper.SetColor("_BaseColor", new Color(0.62f, 0.56f, 0.43f)); paper.SetColor("_Color", new Color(0.62f, 0.56f, 0.43f)); }
            EditorUtility.SetDirty(paper);
            M["prMap"] = paper;

            var mugA = ShellTex("mug_enamel_r2a", 256, 256, false, 256, () => ShelterMugPixels(6200, 256));
            var enamel = TexMat("M_Steel_ShelterMug", null, Color.white, 0.5f, 0f);
            if (mugA != null) { enamel.SetTexture("_BaseMap", mugA); enamel.SetTexture("_MainTex", mugA); }
            else { enamel.SetColor("_BaseColor", new Color(0.58f, 0.565f, 0.5f)); enamel.SetColor("_Color", new Color(0.58f, 0.565f, 0.5f)); }
            EditorUtility.SetDirty(enamel);
            M["prMug"] = enamel;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[GameSceneBuilder] Shelter 소품: 재질·그림을 만들다 멈춤 — 예전 재질로 짓는다: " + e);
            foreach (var k in kPrMatKeys) M.Remove(k);
        }
    }

    // ---------- 아이템 모델 ----------
    static bool PrItemReady(string item)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ItPublishDir}/{item}.prefab");
        return prefab != null && prefab.transform.Find(ItemVisuals.TripoModelChild) != null;
    }

    // 1) 선반 깡통. TripoShelterShelf가 이미 모델 판자 위로 올려 둔 뒤다. Can 물체와 이름은 그대로 두고(도시 쪽 ShelfItemPoint가 이름으로 지운다)
    //    겉모습만 떼고, 크기를 1로 되돌린 Can 아래에 모델을 단다. BuildShelf 안의 난수 차례는 건드리지 않는다
    static string PrCans(Transform root, System.Random rnd)
    {
        bool ready = PrItemReady("canned_food");
        int all = 0, done = 0;
        foreach (Transform shelf in root)
        {
            if (shelf.name != "Shelf") continue;
            var list = new List<Transform>();
            foreach (Transform c in shelf) if (c.name == "Can" && c.GetComponent<MeshRenderer>() != null) list.Add(c);
            all += list.Count;
            if (!ready) continue;
            foreach (var c in list)
            {
                // 원통 도형은 높이 2라서 바닥은 가운데에서 scale.y만큼 아래
                var foot = c.position - c.up * c.lossyScale.y;
                float yaw = (float)rnd.NextDouble() * 360f;
                var holder = new GameObject(PrItemHolder + "canned_food").transform;
                holder.SetParent(shelf, false);
                holder.position = foot;
                holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
                var model = ItPlace(holder, "canned_food");
                if (model == null) { Object.DestroyImmediate(holder.gameObject); continue; }
                PrPropLod(model, kPrCanLod);
                PkStripLook(c);
                c.localScale = Vector3.one;
                c.position = foot;
                holder.SetParent(c, true);
                done++;
            }
        }
        return ready ? $"깡통 {done}/{all} → canned_food" : $"깡통 {all}개 그대로 (canned_food 프리팹 없음)";
    }

    // 아이템 모델의 LOD 칸 높이를 장식용 값으로 (LODGroup과 QualityLod 둘 다: 플레이 중에는 QualityLod가 자기 heights로 다시 쓴다)
    static void PrPropLod(GameObject model, float[] heights)
    {
        var lg = model.GetComponent<LODGroup>();
        var ql = model.GetComponent<QualityLod>();
        if (lg == null || ql == null) return;
        var lods = lg.GetLODs();
        if (lods.Length != heights.Length) return;
        for (int l = 0; l < lods.Length; l++) lods[l].screenRelativeTransitionHeight = heights[l];
        lg.SetLODs(lods);
        ql.heights = (float[])heights.Clone();
    }

    // 2) 제작대 망치. Workbench.cs BuildHammerPivot: Find("HammerHandle")·Find("HammerHead")(제작대의 바로 아래 자식), handle.up과 handle.lossyScale.y(자루 반 길이)로
    //    쥐는 끝을 찾고 두 물체를 Hammer 축 아래로 옮긴다. 그래서 두 물체는 이름·부모·자리·크기 그대로 두고 겉모습만 뗀다.
    //    모델은 HammerHead(크기 1) 아래에 단다: 함께 Hammer 축으로 옮겨져 같이 휘둘린다. 움직이는 물건이라 정적 표시는 모두 끈다.
    //    크기: 아이템 망치는 자루 끝 z -0.17, 머리 가운데 z 0.175 (길이 0.345). 코드 망치는 쥐는 끝에서 머리 가운데까지 약 0.298 → 배율 약 0.86 (아래에서 잰다)
    static string PrHammer(Transform root)
    {
        var bench = root.Find("Workbench");
        var handle = bench != null ? bench.Find("HammerHandle") : null;
        var head = bench != null ? bench.Find("HammerHead") : null;
        if (handle == null || head == null) return "망치 그대로 (HammerHandle·HammerHead 없음)";
        if (!PrItemReady("hammer")) return "망치 그대로 (hammer 프리팹 없음)";
        if ((head.lossyScale - Vector3.one).sqrMagnitude > 1e-4f) return "망치 그대로 (HammerHead 크기가 1이 아님)";
        var along = handle.up;
        if (Vector3.Dot(head.position - handle.position, along) < 0f) along = -along;
        var grip = handle.position - along * handle.lossyScale.y;
        float reach = Vector3.Dot(head.position - grip, along);
        const float itemEnd = -0.17f, itemHead = 0.175f;
        float k = Mathf.Clamp(reach / (itemHead - itemEnd), 0.7f, 1f);
        var flat = new Vector3(along.x, 0f, along.z);
        if (flat.sqrMagnitude < 1e-4f) return "망치 그대로 (자루가 누워 있지 않음)";
        flat.Normalize();
        var holder = new GameObject(PrItemHolder + "hammer").transform;
        holder.SetParent(head, false);
        holder.rotation = Quaternion.LookRotation(flat, Vector3.up);
        holder.localScale = Vector3.one * k;
        // 모델 바닥(y 0)을 제작대 윗면 바로 위(2 mm)에, 머리 가운데를 HammerHead 자리에
        var at = head.position - flat * (itemHead * k);
        at.y = bench.position.y + PrBenchTop + 0.002f;
        holder.position = at;
        var model = ItPlace(holder, "hammer");
        if (model == null) { Object.DestroyImmediate(holder.gameObject); return "망치 그대로 (모델을 놓지 못함)"; }
        PrPropLod(model, kPrHammerLod);
        foreach (var t in holder.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        PkStripLook(handle);
        PkStripLook(head);
        return $"망치 → hammer (배율 {k:F3}, 쥐는 끝에서 머리까지 {reach:F3} m)";
    }

    // ---------- 지도 ----------
    // 3) 종이 한 장: 세 칸 × 두 칸으로 접었다 편 자국이 살짝 솟고, 의자 쪽 오른 귀퉁이가 말려 올라간다. 양면(뒷면은 그림의 빈 여백을 쓴다).
    //    Map 물체·이름·회전은 그대로, 메시와 재질만 바꾸고 높이를 탁자 윗면에 맞춘다
    static string PrMap(Transform root)
    {
        var map = root.Find("Table/Map");
        var mf = map != null ? map.GetComponent<MeshFilter>() : null;
        var mr = map != null ? map.GetComponent<MeshRenderer>() : null;
        if (mf == null || mr == null) return "지도 그대로 (Table/Map 없음)";
        const int nx = 18, nz = 12; // 접힌 선(1/3, 2/3, 1/2)이 꼭짓점 줄에 놓인다
        var b = new PkBuf();
        for (int side = 0; side < 2; side++)
        {
            int row = b.v.Count;
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float s = (float)i / nx, t = (float)j / nz;
                    const float e = 0.004f;
                    float dx = (PrMapHeight(s + e, t) - PrMapHeight(s - e, t)) / (2f * e * PrMapW);
                    float dz = (PrMapHeight(s, t + e) - PrMapHeight(s, t - e)) / (2f * e * PrMapD);
                    var nrm = new Vector3(-dx, 1f, -dz).normalized;
                    var p = new Vector3((s - 0.5f) * PrMapW, PrMapHeight(s, t), (t - 0.5f) * PrMapD);
                    // 뒷면: 그림 왼쪽 아래 여백의 작은 조각 (빈 종이 색)
                    b.Add(p, side == 0 ? nrm : -nrm, side == 0 ? new Vector2(s, t) : new Vector2(0.006f + s * 0.02f, 0.006f + t * 0.02f));
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int q = row + j * (nx + 1) + i;
                    b.Quad(q, q + 1, q + nx + 2, q + nx + 1);
                }
        }
        mf.sharedMesh = b.ToMesh("pr_TableMap_" + kPkMeshes.Count, Vector3.zero); // 예전 상자 메시는 함께 쓰는 것이라 지우지 않는다
        mr.sharedMaterial = SM("prMap", "cloth");
        var lp = map.localPosition;
        map.localPosition = new Vector3(lp.x, PrTableTop, lp.z);
        return $"지도 종이 (삼각형 {b.Triangles})";
    }

    // 종이 높이 (m, 탁자 윗면 기준). s: 가로 0~1 (Map의 +X), t: 세로 0~1 (Map의 +Z). 종이 밖은 가장자리 값으로 잇는다
    static float PrMapHeight(float s, float t)
    {
        s = Mathf.Clamp01(s); t = Mathf.Clamp01(t);
        float h = 0.003f;
        h += 0.0045f * Mathf.Max(0f, 1f - Mathf.Abs(s - 1f / 3f) / 0.30f);  // 솟은 접힌 선
        h += 0.0030f * Mathf.Max(0f, 1f - Mathf.Abs(t - 0.5f) / 0.45f);
        h += 0.0020f * Mathf.Max(0f, 1f - Mathf.Abs(s - 0.86f) / 0.14f);    // 오른쪽 칸이 살짝 뜬다
        float c1 = Mathf.Clamp01((s - 0.68f) / 0.32f) * Mathf.Clamp01((0.42f - t) / 0.42f); // 의자 쪽 오른 귀퉁이
        float c2 = Mathf.Clamp01((0.30f - s) / 0.30f) * Mathf.Clamp01((t - 0.62f) / 0.38f); // 맞은편 귀퉁이
        h += 0.024f * c1 * c1 + 0.011f * c2 * c2;
        float edge = 1f - Mathf.Clamp01(Mathf.Min(Mathf.Min(s, 1f - s), Mathf.Min(t, 1f - t)) / 0.12f);
        h += 0.0012f * (1f + Mathf.Sin(s * 19f + t * 7f)) * edge;           // 가장자리 물결
        return h;
    }

    // 그림 위의 선분 하나 (지도 단위). hw: 길의 반 너비, pad: 이 선분을 볼 둘레
    struct PrSeg
    {
        public Vector2 a, b;
        public float hw, x0, x1, y0, y1;
        public PrSeg(Vector2 a, Vector2 b, float hw, float pad)
        {
            this.a = a; this.b = b; this.hw = hw;
            x0 = Mathf.Min(a.x, b.x) - hw - pad; x1 = Mathf.Max(a.x, b.x) + hw + pad;
            y0 = Mathf.Min(a.y, b.y) - hw - pad; y1 = Mathf.Max(a.y, b.y) + hw + pad;
        }
        public bool Near(Vector2 p) => p.x >= x0 && p.x <= x1 && p.y >= y0 && p.y <= y1;
        public float Dist(Vector2 p)
        {
            var d = b - a;
            float k = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-8f, d.sqrMagnitude));
            return (p - (a + d * k)).magnitude;
        }
    }

    // 가장자리 덮임 0~1 (x: 선 안쪽이면 양수, px: 한 픽셀의 크기)
    static float PrAA(float x, float px) => Mathf.Clamp01(x / px + 0.5f);

    // 가장 가까운 선분까지의 거리 (edge면 길 가장자리까지: 길 안쪽은 음수). 둘레 밖이면 9
    static float PrMin(PrSeg[] segs, Vector2 p, bool edge)
    {
        float best = 9f;
        for (int k = 0; k < segs.Length; k++)
        {
            if (!segs[k].Near(p)) continue;
            float d = segs[k].Dist(p) - (edge ? segs[k].hw : 0f);
            if (d < best) best = d;
        }
        return best;
    }

    // 대피 경로 약도 (가로 4 × 세로 3 단위, 한 단위 = 종이 위 15 cm). 글자는 없다 (글꼴 처리를 피한다).
    // 인쇄: 비스듬한 동네 길 그물(큰길 둘은 노란 띠), 골목, 집 자리, 뒷산 등고선, 개천, 모눈. 손으로 더한 것: 연필 경로와 화살표, 막힌 길 가위표, 대피소에 붉은 동그라미.
    // 낡음: 접힌 자국, 얼룩, 가장자리 때, 컵 자국
    static Color32[] ShelterMapPixels(int seed, int W, int H)
    {
        var rnd = new System.Random(seed);
        const int NC = 8, NR = 6;
        float[] cx = { -0.2f, 0.5f, 1.15f, 1.8f, 2.45f, 3.0f, 3.5f, 4.2f };
        float[] ry = { -0.2f, 0.5f, 1.2f, 1.9f, 2.5f, 3.2f };
        var node = new Vector2[NC, NR];
        for (int i = 0; i < NC; i++)
            for (int j = 0; j < NR; j++)
            {
                bool inner = i > 0 && i < NC - 1 && j > 0 && j < NR - 1;
                float x = cx[i] + (inner ? ((float)rnd.NextDouble() - 0.5f) * 0.14f : 0f);
                float y = ry[j] + (inner ? ((float)rnd.NextDouble() - 0.5f) * 0.14f : 0f);
                x += 0.10f * (y - 1.5f);
                y += 0.07f * (x - 2f);
                node[i, j] = new Vector2(x, y);
            }
        var hill = new Vector2(0.62f, 2.42f);
        const float hillR = 0.6f;
        // 연필 경로가 지나는 교차점 (집 → 대피소)
        int[,] route = { { 1, 1 }, { 2, 1 }, { 2, 2 }, { 3, 2 }, { 4, 2 }, { 4, 3 }, { 5, 3 }, { 5, 4 } };
        int routeN = route.GetLength(0);
        bool OnRoute(int i0, int j0, int i1, int j1)
        {
            for (int r = 0; r + 1 < routeN; r++)
            {
                bool f = route[r, 0] == i0 && route[r, 1] == j0 && route[r + 1, 0] == i1 && route[r + 1, 1] == j1;
                bool g = route[r, 0] == i1 && route[r, 1] == j1 && route[r + 1, 0] == i0 && route[r + 1, 1] == j0;
                if (f || g) return true;
            }
            return false;
        }
        var roads = new List<PrSeg>(); var mains = new List<PrSeg>(); var thin = new List<PrSeg>();
        void Link(int i0, int j0, int i1, int j1, float hw, bool main)
        {
            bool skip = rnd.NextDouble() < 0.13; // 난수는 늘 한 번 뽑는다
            bool keep = main || OnRoute(i0, j0, i1, j1);
            Vector2 a = node[i0, j0], b = node[i1, j1];
            if (!keep && (skip || (a - hill).magnitude < hillR * 1.15f || (b - hill).magnitude < hillR * 1.15f)) return;
            var s = new PrSeg(a, b, hw, 0.03f);
            roads.Add(s);
            if (main) mains.Add(s); else thin.Add(s);
        }
        for (int j = 0; j < NR; j++)
            for (int i = 0; i + 1 < NC; i++) Link(i, j, i + 1, j, j == 2 ? 0.034f : 0.015f, j == 2);
        for (int i = 0; i < NC; i++)
            for (int j = 0; j + 1 < NR; j++) Link(i, j, i, j + 1, i == 4 ? 0.028f : 0.015f, i == 4);
        // 골목: 좁은 길에서 옆으로 빠져 한 번 꺾인다
        var alleys = new List<PrSeg>();
        for (int n = 0; n < 34 && thin.Count > 0; n++)
        {
            var s = thin[rnd.Next(thin.Count)];
            float f = 0.2f + 0.6f * (float)rnd.NextDouble();
            float side = rnd.NextDouble() < 0.5 ? 1f : -1f;
            float a0 = ((float)rnd.NextDouble() - 0.5f) * 0.6f, len0 = 0.15f + 0.17f * (float)rnd.NextDouble();
            float a1 = (0.6f + 0.6f * (float)rnd.NextDouble()) * (rnd.NextDouble() < 0.5 ? 1f : -1f), len1 = 0.1f + 0.1f * (float)rnd.NextDouble();
            var p0 = Vector2.Lerp(s.a, s.b, f);
            if ((p0 - hill).magnitude < hillR * 1.2f) continue;
            var d = (s.b - s.a).normalized;
            var dir = PrTurn(new Vector2(-d.y, d.x) * side, a0);
            var p1 = p0 + dir * len0;
            var p2 = p1 + PrTurn(dir, a1) * len1;
            alleys.Add(new PrSeg(p0, p1, 0f, 0.012f));
            alleys.Add(new PrSeg(p1, p2, 0f, 0.012f));
        }
        // 개천 (오른쪽 가장자리를 따라 굽이친다)
        Vector2[] sp = { new Vector2(3.95f, 3.1f), new Vector2(3.84f, 2.6f), new Vector2(3.72f, 2.1f), new Vector2(3.86f, 1.6f), new Vector2(3.98f, 1.15f), new Vector2(3.82f, 0.7f), new Vector2(3.74f, 0.3f), new Vector2(3.88f, -0.1f) };
        var stream = new List<PrSeg>();
        for (int n = 0; n + 1 < sp.Length; n++)
            for (int q = 0; q < 6; q++)
                stream.Add(new PrSeg(PrSpline(sp, n, q / 6f), PrSpline(sp, n, (q + 1) / 6f), 0f, 0.05f));
        // 손으로 더한 것
        Vector2 home = node[1, 1] + new Vector2(-0.10f, -0.09f), goal = node[5, 4] + new Vector2(0.085f, -0.08f);
        var pencil = new List<PrSeg>();
        var pts = new List<Vector2> { home };
        for (int r = 0; r < routeN; r++) pts.Add(node[route[r, 0], route[r, 1]]);
        pts.Add(goal);
        for (int n = 0; n + 1 < pts.Count; n++)
        {
            pencil.Add(new PrSeg(pts[n], pts[n + 1], 0f, 0.05f));
            if (n == 2 || n == 4 || n == 7) // 화살표
            {
                var d = (pts[n + 1] - pts[n]).normalized;
                var tip = Vector2.Lerp(pts[n], pts[n + 1], 0.62f);
                pencil.Add(new PrSeg(tip, tip - PrTurn(d, 0.45f) * 0.075f, 0f, 0.05f));
                pencil.Add(new PrSeg(tip, tip - PrTurn(d, -0.45f) * 0.075f, 0f, 0.05f));
            }
        }
        for (int n = 0; n < 14; n++) // 집에 친 작은 동그라미
        {
            float a0 = PkTau * n / 14f, a1 = PkTau * (n + 1) / 14f;
            pencil.Add(new PrSeg(home + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 0.05f, home + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 0.05f, 0f, 0.05f));
        }
        var blocked = Vector2.Lerp(node[5, 2], node[6, 2], 0.5f); // 막힌 길 가위표 (큰길 동쪽)
        pencil.Add(new PrSeg(blocked + new Vector2(-0.06f, -0.06f), blocked + new Vector2(0.06f, 0.06f), 0f, 0.05f));
        pencil.Add(new PrSeg(blocked + new Vector2(-0.06f, 0.06f), blocked + new Vector2(0.06f, -0.06f), 0f, 0.05f));
        var red = new List<PrSeg>();
        Vector2 Ring(float a) => goal + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.17f * (1f + 0.06f * Mathf.Sin(a * 2f + 0.7f)) + 0.012f * (a - 0.3f) / PkTau);
        for (int n = 0; n < 48; n++) // 한 바퀴 조금 넘게 돌아 끝이 겹친다
        {
            float a0 = 0.3f + PkTau * 1.12f * n / 48f, a1 = 0.3f + PkTau * 1.12f * (n + 1) / 48f;
            red.Add(new PrSeg(Ring(a0), Ring(a1), 0f, 0.05f));
        }
        PrSeg[] aRoads = roads.ToArray(), aMains = mains.ToArray(), aAlleys = alleys.ToArray(), aStream = stream.ToArray(), aPencil = pencil.ToArray(), aRed = red.ToArray();

        var col = new Color32[W * H];
        var paper = new Color(0.72f, 0.65f, 0.50f);
        var ink = new Color(0.17f, 0.15f, 0.14f);
        var roadFill = new Color(0.80f, 0.74f, 0.60f);
        var mainFill = new Color(0.80f, 0.66f, 0.36f);
        var house = new Color(0.36f, 0.32f, 0.30f);
        var water = new Color(0.42f, 0.55f, 0.62f);
        var contour = new Color(0.50f, 0.38f, 0.25f);
        var grid = new Color(0.35f, 0.42f, 0.48f);
        var graphite = new Color(0.20f, 0.20f, 0.23f);
        var crayon = new Color(0.62f, 0.10f, 0.08f);
        float px = 4f / W; // 한 픽셀의 크기 (지도 단위)
        System.Threading.Tasks.Parallel.For(0, H, j =>
        {
            float v = (j + 0.5f) / H;
            for (int i = 0; i < W; i++)
            {
                float u = (i + 0.5f) / W;
                var p = new Vector2(u * 4f, v * 3f);
                float big = ShFbm(u, v, 4, 3, 4, seed + 1), fine = ShFbm(u, v, 64, 48, 2, seed + 2);
                var c = paper * (0.88f + 0.2f * big + 0.06f * fine);
                var blank = c;
                // ---- 인쇄 (테두리 안쪽만) ----
                float inside = PrAA(Mathf.Min(Mathf.Min(p.x - 0.14f, 3.86f - p.x), Mathf.Min(p.y - 0.12f, 2.88f - p.y)), px);
                if (inside > 0f)
                {
                    // 뒷산: 초록빛 + 등고선
                    float hd = (p - hill).magnitude / hillR + (ShFbm(u, v, 7, 5, 3, seed + 3) - 0.5f) * 0.5f;
                    float onHill = 1f - Mathf.Clamp01((hd - 0.88f) / 0.1f);
                    // 동네: 옅은 분홍빛
                    c = Color.Lerp(c, new Color(c.r, c.g * 0.92f, c.b * 0.88f), (1f - onHill) * (0.35f + 0.5f * ShFbm(u, v, 9, 7, 2, seed + 4)));
                    c = Color.Lerp(c, new Color(c.r * 0.80f, c.g * 0.92f, c.b * 0.72f), onHill * 0.85f);
                    float fr = (1f - hd) / 0.17f; fr -= Mathf.Floor(fr);
                    c = Color.Lerp(c, contour, onHill * PrAA(0.0045f - Mathf.Min(fr, 1f - fr) * 0.17f * hillR, px) * 0.7f);
                    // 개천
                    float ds = PrMin(aStream, p, false);
                    c = Color.Lerp(c, water, PrAA(0.022f - ds, px) * 0.85f);
                    c = Color.Lerp(c, water * 0.6f, PrAA(0.004f - Mathf.Abs(ds - 0.022f), px) * 0.7f);
                    // 집 자리 (길·산·개천은 비운다)
                    float e = PrMin(aRoads, p, true);
                    if (onHill < 0.05f && ds > 0.045f && e > 0.006f)
                    {
                        // 길 그물처럼 조금 기운 칸마다 집 하나. 셋에 하나는 옆 칸까지 이어진 긴 집
                        const float cw = 0.068f, ch = 0.054f;
                        var q = PrTurn(p, -0.09f);
                        int ci = Mathf.FloorToInt(q.x / cw), cj = Mathf.FloorToInt(q.y / ch);
                        if (GrimeHash(ci, cj, seed + 20) < 0.8f)
                        {
                            float bx = (ci + 0.5f) * cw + (GrimeHash(ci, cj, seed + 21) - 0.5f) * 0.012f, by = (cj + 0.5f) * ch + (GrimeHash(ci, cj, seed + 22) - 0.5f) * 0.01f;
                            float hx = GrimeHash(ci, cj, seed + 25) > 0.66f ? cw : 0.015f + 0.013f * GrimeHash(ci, cj, seed + 23), hy = 0.011f + 0.01f * GrimeHash(ci, cj, seed + 24);
                            float inHouse = PrAA(Mathf.Min(hx - Mathf.Abs(q.x - bx), hy - Mathf.Abs(q.y - by)), px);
                            c = Color.Lerp(c, house, inHouse * PrAA(e - 0.01f, px) * 0.72f);
                        }
                    }
                    // 길: 채움 + 가장자리 선 (이어진 길은 한 덩어리로 보인다)
                    if (e < 0.02f)
                    {
                        float em = PrMin(aMains, p, true);
                        c = Color.Lerp(c, em < 0.002f ? mainFill : roadFill, PrAA(-e, px) * 0.9f);
                        c = Color.Lerp(c, ink, PrAA(0.0042f - Mathf.Abs(e), px) * 0.85f);
                    }
                    else c = Color.Lerp(c, ink, PrAA(0.0042f - PrMin(aAlleys, p, false), px) * 0.75f);
                    // 모눈
                    float gx = Mathf.Min(Mathf.Abs(p.x - 1f), Mathf.Min(Mathf.Abs(p.x - 2f), Mathf.Abs(p.x - 3f))), gy = Mathf.Min(Mathf.Abs(p.y - 1f), Mathf.Abs(p.y - 2f));
                    c = Color.Lerp(c, grid, PrAA(0.003f - Mathf.Min(gx, gy), px) * 0.3f);
                    // 대피소 표시: 검은 네모와 테두리
                    float sq = Mathf.Max(Mathf.Abs(p.x - goal.x), Mathf.Abs(p.y - goal.y));
                    c = Color.Lerp(c, ink, Mathf.Max(PrAA(0.036f - sq, px), PrAA(0.0045f - Mathf.Abs(sq - 0.056f), px)) * 0.92f);
                    c = Color.Lerp(blank, c, inside);
                }
                // 테두리 선
                float fd = Mathf.Min(Mathf.Min(Mathf.Abs(p.x - 0.14f), Mathf.Abs(3.86f - p.x)), Mathf.Min(Mathf.Abs(p.y - 0.12f), Mathf.Abs(2.88f - p.y)));
                bool inBox = p.x > 0.13f && p.x < 3.87f && p.y > 0.11f && p.y < 2.89f;
                if (inBox) c = Color.Lerp(c, ink, PrAA(0.006f - fd, px) * 0.85f);
                // ---- 낡음 ----
                float stain = Mathf.InverseLerp(0.52f, 0.78f, ShFbm(u, v, 3, 2, 3, seed + 9));
                c = Color.Lerp(c, new Color(c.r * 0.80f, c.g * 0.70f, c.b * 0.54f), stain * 0.6f);
                float fold = Mathf.Min(Mathf.Min(Mathf.Abs(p.x - 4f / 3f), Mathf.Abs(p.x - 8f / 3f)), Mathf.Abs(p.y - 1.5f));
                c *= 1f - 0.13f * (1f - Mathf.Clamp01(fold / 0.07f));                                   // 접힌 선 둘레의 때
                c = Color.Lerp(c, paper * 1.18f, PrAA(0.007f - fold, px) * (0.35f + 0.5f * fine));    // 닳아 허옇게 일어난 선
                float border = Mathf.Min(Mathf.Min(p.x, 4f - p.x), Mathf.Min(p.y, 3f - p.y));
                c *= Mathf.Lerp(0.70f, 1f, Mathf.Clamp01(border / 0.10f + (big - 0.5f) * 0.6f));
                float cup = Mathf.Abs((p - new Vector2(0.92f, 0.62f)).magnitude - 0.262f);                // 컵 자국 (컵 바닥 지름 약 8 cm)
                c = Color.Lerp(c, new Color(c.r * 0.74f, c.g * 0.60f, c.b * 0.44f), PrAA(0.013f - cup, px) * Mathf.Clamp01(ShFbm(u, v, 9, 7, 2, seed + 10) * 2.2f - 0.55f) * 0.7f);
                c = Color.Lerp(c, new Color(0.42f, 0.30f, 0.18f), Mathf.InverseLerp(0.86f, 0.97f, ShNoise(u, v, 110, 82, seed + 11)) * 0.3f); // 좀 얼룩
                // ---- 손으로 더한 것 (흔들리는 손) ----
                var pp = p + new Vector2(ShFbm(u, v, 18, 14, 2, seed + 30) - 0.5f, ShFbm(u, v, 18, 14, 2, seed + 31) - 0.5f) * 0.03f;
                float grain = ShNoise(u, v, 256, 192, seed + 32);
                c = Color.Lerp(c, graphite, PrAA(0.0095f - PrMin(aPencil, pp, false), px) * (0.5f + 0.5f * grain) * 0.85f);
                c = Color.Lerp(c, crayon, PrAA(0.012f - PrMin(aRed, pp, false), px) * (0.65f + 0.35f * grain) * 0.9f);
                c.a = 1f;
                col[j * W + i] = c;
            }
        });
        return col;
    }

    static Vector2 PrTurn(Vector2 d, float rad)
    {
        float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
        return new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
    }

    // 점들을 지나는 매끈한 곡선 (캣멀-롬)의 n번째 구간
    static Vector2 PrSpline(Vector2[] p, int n, float t)
    {
        Vector2 p0 = p[Mathf.Max(n - 1, 0)], p1 = p[n], p2 = p[n + 1], p3 = p[Mathf.Min(n + 2, p.Length - 1)];
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    // ---------- 컵 ----------
    // 4) 법랑 컵: 지름 8 cm, 높이 8.5 cm, 말린 테와 귀 모양 손잡이. Mug 물체·이름 그대로, 크기를 1로 되돌리고 바닥을 탁자 윗면에 놓는다
    static string PrMug(Transform root)
    {
        var mug = root.Find("Table/Mug");
        var mf = mug != null ? mug.GetComponent<MeshFilter>() : null;
        var mr = mug != null ? mug.GetComponent<MeshRenderer>() : null;
        if (mf == null || mr == null) return "컵 그대로 (Table/Mug 없음)";
        var b = new PkBuf();
        // 단면 (반지름, 높이)과 그림의 세로 자리: 바닥 → 바깥 벽 → 말린 테 → 안쪽 벽 → 안 바닥
        Vector2[] prof =
        {
            new Vector2(0f, 0f), new Vector2(0.034f, 0f), new Vector2(0.0385f, 0.004f), new Vector2(0.040f, 0.012f), new Vector2(0.040f, 0.077f),
            new Vector2(0.0418f, 0.0805f), new Vector2(0.0418f, 0.083f), new Vector2(0.040f, 0.085f), new Vector2(0.0382f, 0.083f),
            new Vector2(0.0376f, 0.077f), new Vector2(0.0372f, 0.008f), new Vector2(0.033f, 0.004f), new Vector2(0f, 0.004f),
        };
        float[] vs = { 0f, 0.04f, 0.07f, 0.10f, 0.52f, 0.56f, 0.60f, 0.63f, 0.66f, 0.70f, 0.90f, 0.93f, 1f };
        PrLathe(b, prof, vs, 20, 2f);
        // 손잡이: 의자 오른쪽(+X, -Z)을 본다. 두 끝은 컵 벽 두께 속(반지름 0.0376~0.040)에서 끝난다. 그림은 바깥 벽 자리를 쓴다
        var side = new Vector3(0.82f, 0f, -0.57f).normalized;
        Vector3 At(float r, float y) => side * r + Vector3.up * y;
        int first = b.v.Count;
        PkTube(b, PkPath(new[] { At(0.0392f, 0.066f), At(0.063f, 0.066f), At(0.063f, 0.028f), At(0.0392f, 0.024f) }, 0.013f, 18f), 0.0045f, 8, false, false, Vector3.Cross(side, Vector3.up));
        for (int i = first; i < b.uv.Count; i++) b.uv[i] = new Vector2(b.uv[i].x * 6f, 0.14f + b.uv[i].y * 2f);
        mf.sharedMesh = b.ToMesh("pr_TableMug_" + kPkMeshes.Count, Vector3.zero);
        mr.sharedMaterial = SM("prMug", "metal");
        mug.localScale = Vector3.one;
        var lp = mug.localPosition;
        mug.localPosition = new Vector3(lp.x, PrTableTop, lp.z);
        GameObjectUtility.SetStaticEditorFlags(mug.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return $"컵 (삼각형 {b.Triangles})";
    }

    // 회전체 (로컬 Y축): prof = (반지름, 높이) 점들, 진행 방향의 오른쪽이 바깥. vs = 점마다 그림의 세로 자리, 가로로는 turns번 감긴다.
    // 이웃 선분과 꺾임이 작으면 둥글게 잇는다
    static void PrLathe(PkBuf b, Vector2[] prof, float[] vs, int sides, float turns)
    {
        int n = prof.Length;
        var sn = new Vector2[n - 1];
        for (int i = 0; i + 1 < n; i++)
        {
            var d = prof[i + 1] - prof[i];
            sn[i] = new Vector2(d.y, -d.x).normalized;
        }
        for (int i = 0; i + 1 < n; i++)
        {
            Vector2 p0 = prof[i], p1 = prof[i + 1], n0 = sn[i], n1 = sn[i];
            if (i > 0 && Vector2.Dot(sn[i - 1], sn[i]) > 0.3f) n0 = (sn[i - 1] + sn[i]).normalized;
            if (i + 2 < n && Vector2.Dot(sn[i], sn[i + 1]) > 0.3f) n1 = (sn[i] + sn[i + 1]).normalized;
            int row = b.v.Count;
            for (int j = 0; j <= sides; j++)
            {
                float ang = PkTau * j / sides, s = turns * j / sides;
                var rad = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                b.Add(rad * p0.x + Vector3.up * p0.y, rad * n0.x + Vector3.up * n0.y, new Vector2(s, vs[i]));
                b.Add(rad * p1.x + Vector3.up * p1.y, rad * n1.x + Vector3.up * n1.y, new Vector2(s, vs[i + 1]));
            }
            for (int j = 0; j < sides; j++) { int q = row + j * 2; b.Quad(q, q + 1, q + 3, q + 2); }
        }
    }

    // 법랑 그림 (가로로 이어 붙는다). 세로: 0~0.10 바닥과 굽, 0.10~0.52 바깥 벽, 0.54~0.68 감색 테, 0.68~0.90 안쪽 벽, 0.90~1 안 바닥(찻물 자국)
    static Color32[] ShelterMugPixels(int seed, int S)
    {
        var col = new Color32[S * S];
        var enamel = new Color(0.60f, 0.585f, 0.52f);
        var navy = new Color(0.06f, 0.07f, 0.11f);
        var iron = new Color(0.09f, 0.06f, 0.05f);
        var rust = new Color(0.35f, 0.22f, 0.14f);
        var tea = new Color(0.20f, 0.13f, 0.08f);
        System.Threading.Tasks.Parallel.For(0, S, j =>
        {
            float v = (j + 0.5f) / S;
            for (int i = 0; i < S; i++)
            {
                float u = (i + 0.5f) / S;
                float n = ShFbm(u, v, 8, 8, 3, seed + 1), fine = ShFbm(u, v, 48, 48, 2, seed + 2);
                var c = enamel * (0.9f + 0.2f * n);
                if (v > 0.685f) c = Color.Lerp(c, new Color(0.50f, 0.46f, 0.36f), 0.35f);                         // 누렇게 뜬 안쪽
                c = Color.Lerp(c, tea, Mathf.Clamp01((v - 0.88f) / 0.05f) * 0.8f);                                 // 안 바닥 찻물
                c = Color.Lerp(c, tea, Mathf.Clamp01(1f - Mathf.Abs(v - 0.81f) / 0.012f) * 0.35f * (0.4f + n));    // 찻물 높이 줄
                float rim = Mathf.Clamp01((v - 0.53f) / 0.015f) * Mathf.Clamp01((0.685f - v) / 0.015f);
                c = Color.Lerp(c, navy, rim);
                // 이 빠진 자리: 테와 굽 둘레에 많다
                float near = Mathf.Max(1f - Mathf.Clamp01(Mathf.Abs(v - 0.60f) / 0.08f), 1f - Mathf.Clamp01(Mathf.Abs(v - 0.07f) / 0.05f));
                float thr = 0.83f - 0.17f * near, f = ShFbm(u, v, 12, 12, 3, seed + 5);
                float chip = Mathf.InverseLerp(thr, thr + 0.02f, f);
                c = Color.Lerp(c, rust, Mathf.InverseLerp(thr - 0.04f, thr, f) * (1f - chip) * 0.5f);
                c = Color.Lerp(c, iron * (0.8f + 0.6f * fine), chip);
                c.a = 1f;
                col[j * S + i] = c;
            }
        });
        return col;
    }
}
