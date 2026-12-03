using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 제작대 공구판 덧판 (맵 리팩토링 2라운드 b, 2026-12-04, 사용자 "제작대 뒷 판 구멍이 점점점 뭉개진 느낌, 확실하게 개선").
// Tripo 제작대의 공구판은 구멍이 울퉁불퉁한 면이고 그림도 흐리다. 모델은 그대로 두고, 그 판 앞면 3.5 mm 앞에
// 또렷한 타공 강판(1인치 간격 · 지름 6 mm 구멍) 한 장을 코드로 덧댄다. 걸린 렌치·톱은 판보다 4 cm쯤 튀어나와 있어 그대로 앞에 보인다.
// 자리는 적어 두지 않고 그때그때 잰다: 가장 좋은 판(LOD0_q3)의 점을 제작대 기준으로 읽어 판 앞면·범위·모델 테두리를 찾는다 (PgMeasure).
// 판 앞면은 품질 단계 판 네 개(q3~q0)를 모두 잰다: 낮음~높음 판(q0~q2, 기본 품질 '높음'이 q2)의 상자 판 앞면은 q3 앞면보다 2 cm쯤 방 쪽에 있다
// (GameSceneBuilder.TripoWorkbench.cs WbMeasure). q3만 재면 덧판이 그 상자 속에 묻혀 '매우 높음'에서만 보인다. 덧판은 가장 앞에 있는 판 앞면 기준으로 놓는다.
// 재지 못하거나 값이 이상하면 아무것도 만들지 않고 까닭을 적는다 (모델 모습 그대로).
// 원칙: 콜라이더·불빛 없음, 방공호 난수(씨앗 7)를 뽑지 않음, 함께 쓰는 재질은 건드리지 않음. Pegboard 물체(실행 중 콜라이더 자리)는 건드리지 않는다.
// 새 물체는 Shelter/Fixtures 아래 FxPegboard_*: 제작대 아래에 두면 상호작용 윤곽선·튜토리얼 표시 높이가 달라진다.
// 때·녹·긁힘은 디테일 맵(곱하기) 한 장에 그린다: 투명한 겹을 따로 두지 않아 구멍이 검은 그대로 또렷하고 그리는 횟수도 한 번이다.
// 계산·그림 코드는 GameSceneBuilder.ShelterPegboardCalc.cs, 근거와 수치는 작업 노트 pegboard.md
public static partial class GameSceneBuilder
{
    const string PgMatKey = "pgSheet";
    static string kPgSummary = "공구판 덧판 없음"; // ShelterFixturePass가 요약 줄에 붙인다

    // ShelterFixturePass가 소품 바꾸기 다음에 부른다
    static void ShelterPegboardPanel(Transform root)
    {
        kPgSummary = "공구판 덧판 없음";
        var fx = PkGroup(root);
        for (int i = fx.childCount - 1; i >= 0; i--) // 다시 불려도 하나만 남게
            if (fx.GetChild(i).name.StartsWith("FxPegboard", System.StringComparison.Ordinal)) Object.DestroyImmediate(fx.GetChild(i).gameObject);

        var bench = root.Find("Workbench");
        if (bench == null) { PgSkip("제작대가 없다"); return; }
        if ((bench.lossyScale - Vector3.one).sqrMagnitude > 1e-4f) { PgSkip("제작대 크기가 1이 아니다"); return; }
        var holder = bench.Find("Tripo_" + WbId);
        if (holder == null) { PgSkip("Tripo 제작대가 없다 (코드 제작대 그대로)"); return; }
        // 가장 좋은 판: Model/LOD0_q3, 없으면 받침 아래에서 점이 가장 많은 메시
        MeshFilter src = null;
        var lod = holder.Find("Model/LOD0_q3");
        if (lod != null) src = lod.GetComponent<MeshFilter>();
        if (src == null || src.sharedMesh == null)
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && (src == null || src.sharedMesh == null || mf.sharedMesh.vertexCount > src.sharedMesh.vertexCount)) src = mf;
        if (src == null || src.sharedMesh == null) { PgSkip("제작대 모델 메시가 없다"); return; }

        PgBenchMesh(bench, src, out var p, out var tri);
        var b = PgMeasure(p, tri);
        if (!b.ok) { PgSkip(b.why); return; }

        // 품질 단계 판 전부의 공구판 앞면 (Model 아래 LOD0_q3 ~ LOD3_q0. 플레이 중에는 QualityLod가 세부 묘사 품질에 맞는 판만 켠다).
        // 덧판은 그 가운데 방 쪽으로 가장 나온 앞면의 앞에 놓고, 옆면은 가장 깊은 앞면까지 내린다
        var tiers = new List<PgTier>(); var tierP = new List<Vector3[]>(); var tierT = new List<int[]>();
        foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Vector3[] q = p; int[] qt = tri;
            if (mf != src) PgBenchMesh(bench, mf, out q, out qt);
            tiers.Add(PgTierFace(mf.name, q, qt, b)); tierP.Add(q); tierT.Add(qt);
        }
        float frontD = b.faceD, deepD = b.faceD;
        foreach (var t in tiers) if (t.ok) { frontD = Mathf.Min(frontD, t.faceD); deepD = Mathf.Max(deepD, t.faceD); }

        var pl = PgLayout(b, frontD);
        if (!pl.ok) { PgSkip(pl.why); return; }
        // 판마다: 덧판 앞에 무엇이 남는지 (공구·테두리), 덧판이 판 속에 묻히지 않는지. 앞면을 재지 못한 판도 여기서 걸린다
        var ahead = new float[b.gw * b.gh];
        var tierLog = new List<string>();
        for (int k = 0; k < tiers.Count; k++)
        {
            var t = tiers[k];
            PgTierAhead(t, tierP[k], tierT[k], b, pl, ahead);
            if (t.cover > 0.4f) { PgSkip($"덧판이 {t.name} 판 속에 묻힌다 (덧판 넓이의 {t.cover * 100f:F0} %가 가려짐{(t.ok ? "" : ", " + t.why)})"); return; }
            tierLog.Add($"{t.name}: " + (t.ok ? $"판 앞면 깊이 {t.faceD:F4} (덧판이 {(t.faceD - pl.d) * 1000f:F1} mm 앞)" : $"판 앞면을 재지 못함 ({t.why})") +
                        $", 덧판 앞으로 나온 칸 {t.ahead}개 (가장 얕은 곳 {t.aheadMin * 1000f:F1} · 가운뎃값 {t.aheadMed * 1000f:F1} mm), 덧판 가장자리에 걸친 칸 {t.edge}개");
        }
        System.Func<float, float, float> Ahead = (x, y) =>
        {
            int i = Mathf.FloorToInt((x - b.x0) / PgCell), j = Mathf.FloorToInt((y - b.y0) / PgCell);
            return i < 0 || j < 0 || i >= b.gw || j >= b.gh ? 0f : ahead[j * b.gw + i];
        };
        var halo = PgHalo(b, pl, out int hw, out int hh);
        var mat = PgMaterial(pl, halo, hw, hh);
        if (mat == null) { PgSkip("재질·그림을 만들지 못했다"); return; }

        // 제작대 기준 (x, y, 깊이) → 월드
        System.Func<float, float, float, Vector3> P = (x, y, d) => bench.TransformPoint(new Vector3(x, y, b.side * d));
        var front = bench.TransformDirection(new Vector3(0f, 0f, -b.side)); // 방 쪽
        var right = bench.TransformDirection(Vector3.right); var up = bench.TransformDirection(Vector3.up);
        var asm = new PkAsm();

        // 1) 덧판 앞면: 9칸. 가운데 칸은 그림이 1인치 간격으로 이어 붙고, 가장자리 8칸은 구멍 줄 사이의 구멍 없는 띠만 쓴다 (가장자리에서 구멍이 잘리지 않는다)
        var sheet = asm.Of(PgMatKey);
        PgSheetGrid(pl, out var pos, out var uv);
        int v0 = sheet.v.Count;
        for (int k = 0; k < 16; k++) sheet.Add(P(pl.px0 + pos[k].x, pl.py0 + pos[k].y, pl.d), front, uv[k]);
        for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3; i++)
                sheet.Quad(v0 + j * 4 + i, v0 + j * 4 + i + 1, v0 + (j + 1) * 4 + i + 1, v0 + (j + 1) * 4 + i);
        // 2) 덧판 옆면 (두께): 가장자리에서 가장 깊은 판 앞면까지. 비스듬히 봐도 뜬 종이처럼 보이지 않게.
        //    그림은 가장자리의 구멍 없는 띠 안쪽으로 3 mm만 쓴다 (UV 넓이가 0이면 노멀 맵의 접선을 구하지 못한다)
        Vector2 c00 = uv[0], c10 = uv[3], c01 = uv[12], c11 = uv[15];
        float tileM = PgPitch * PgTileHoles;
        var inU = new Vector2(Mathf.Min(0.003f / tileM, pl.bandU * 0.8f), 0f); var inV = new Vector2(0f, Mathf.Min(0.003f / tileM, pl.bandV * 0.8f));
        PgEdge(sheet, P(pl.px0, pl.py0, pl.d), P(pl.px0, pl.py1, pl.d), P(pl.px0, pl.py1, deepD), P(pl.px0, pl.py0, deepD), -right, c00, c01, inU);
        PgEdge(sheet, P(pl.px1, pl.py0, pl.d), P(pl.px1, pl.py1, pl.d), P(pl.px1, pl.py1, deepD), P(pl.px1, pl.py0, deepD), right, c10, c11, -inU);
        PgEdge(sheet, P(pl.px0, pl.py0, pl.d), P(pl.px1, pl.py0, pl.d), P(pl.px1, pl.py0, deepD), P(pl.px0, pl.py0, deepD), -up, c00, c10, inV);
        PgEdge(sheet, P(pl.px0, pl.py1, pl.d), P(pl.px1, pl.py1, pl.d), P(pl.px1, pl.py1, deepD), P(pl.px0, pl.py1, deepD), up, c01, c11, -inV);

        // 3) 나사 머리 (둥근 머리 지름 9 mm): 네 귀와 위·아래 가운데의 구멍 없는 가장자리. 어느 판에서든 공구·테두리가 덧판 앞에 나와 있는 자리는 뺀다
        var steel = asm.Of("pkSteel");
        int screws = 0;
        foreach (var s in PgScrews(pl))
        {
            bool blocked = false;
            for (int dy = -1; dy <= 1 && !blocked; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (Ahead(pl.px0 + s.x + dx * 0.006f, pl.py0 + s.y + dy * 0.006f) > 0f) { blocked = true; break; }
            if (blocked) continue;
            const float r = 0.0045f;
            PkLathe(steel, P(pl.px0 + s.x, pl.py0 + s.y, pl.d), front, new[] { new Vector2(r, 0f), new Vector2(r, 0.0012f), new Vector2(r * 0.62f, 0.0026f), new Vector2(0f, 0.0026f) }, 8, true);
            screws++;
        }

        // 4) 모델에 테두리가 없는 변: 접은 강판 띠 (폭 12 mm, 덧판보다 4 mm 앞). 지금 모델은 네 변 모두 테두리가 있어 만들지 않는다
        float fd0 = deepD, fd1 = pl.d - 0.004f, fdc = (fd0 + fd1) * 0.5f, fth = fd0 - fd1;
        var rot = bench.rotation;
        float fx0 = b.x0 + (pl.frame[0] ? PgFrameW : 0f), fx1 = b.x1 - (pl.frame[1] ? PgFrameW : 0f);
        int strips = 0;
        if (pl.frame[0]) { PkBox(steel, P(b.x0 + PgFrameW * 0.5f, (b.y0 + b.y1) * 0.5f, fdc), rot, new Vector3(PgFrameW, b.y1 - b.y0, fth)); strips++; }
        if (pl.frame[1]) { PkBox(steel, P(b.x1 - PgFrameW * 0.5f, (b.y0 + b.y1) * 0.5f, fdc), rot, new Vector3(PgFrameW, b.y1 - b.y0, fth)); strips++; }
        if (pl.frame[2]) { PkBox(steel, P((fx0 + fx1) * 0.5f, b.y0 + PgFrameW * 0.5f, fdc), rot, new Vector3(fx1 - fx0, PgFrameW, fth)); strips++; }
        if (pl.frame[3]) { PkBox(steel, P((fx0 + fx1) * 0.5f, b.y1 - PgFrameW * 0.5f, fdc), rot, new Vector3(fx1 - fx0, PgFrameW, fth)); strips++; }

        int tris = sheet.Triangles + steel.Triangles;
        // 그림자는 던지지 않는다 (판에 붙은 얇은 덧판). 받기는 한다: 걸린 공구의 그림자가 덧판에 진다
        asm.Build("FxPegboard", fx, P((pl.px0 + pl.px1) * 0.5f, (pl.py0 + pl.py1) * 0.5f, pl.d), false, true);

        kPgSummary = $"공구판 덧판 {pl.W:F2} × {pl.H:F2} m · 구멍 {pl.nx} × {pl.ny} · 나사 {screws} · 삼각형 {tris} · 품질 단계 판 {tiers.Count}개 확인";
        if (tris > 600) Debug.LogWarning($"[GameSceneBuilder] Shelter 공구판: 삼각형 {tris}개 (한도 600)");
        Debug.Log($"[GameSceneBuilder] Shelter 공구판: {src.name} 점 {p.Length}개에서 잼 — 상판 {b.topY:F3} m, 판 앞면 깊이 {b.faceD:F4} (모델 맨 뒤에서 {(b.backD - b.faceD) * 1000f:F0} mm, 넓이 {b.faceArea:F2} m²), " +
                  $"앞면 x {b.x0:F3}~{b.x1:F3} · y {b.y0:F3}~{b.y1:F3}, 모델 테두리 왼 {b.rimL * 1000f:F0} · 오른 {b.rimR * 1000f:F0} · 아래 {b.rimB * 1000f:F0} · 위 {b.rimT * 1000f:F0} mm (높이 {b.rimDepth * 1000f:F1} mm). " +
                  $"덧판 x {pl.px0:F3}~{pl.px1:F3} · y {pl.py0:F3}~{pl.py1:F3} · 깊이 {pl.d:F4} (가장 앞에 있는 판 앞면 {frontD:F4}에서 {PgGap * 1000f:F1} mm 앞, {src.name} 앞면에서 {pl.lift * 1000f:F1} mm 앞, 옆면 깊이 {(deepD - pl.d) * 1000f:F1} mm), " +
                  $"구멍 없는 가장자리 {pl.bx * 1000f:F1} · {pl.by * 1000f:F1} mm, 테두리 띠 {strips}개. " +
                  $"{src.name}의 걸린 공구 칸 {pl.toolCells}개가 덧판 앞으로 가장 얕은 곳 {pl.toolMin * 1000f:F1} · 가운뎃값 {pl.toolMed * 1000f:F1} mm, 덧판에 묻힌 공구 칸(갈고리 뿌리 등) {pl.toolHidden}개 · 묻힌 칸 모두 {pl.buried}개. " +
                  "판마다 — " + string.Join(" / ", tierLog));
    }

    static void PgSkip(string why)
    {
        kPgSummary = "공구판 덧판 없음 (" + why + ")";
        Debug.LogWarning("[GameSceneBuilder] Shelter 공구판: 덧판을 만들지 않음 — " + why);
    }

    // 덧판 옆면 한 장: a → b는 덧판 가장자리, c·d는 모델 판 앞면 쪽. 그림은 가장자리의 구멍 없는 띠를 늘인다 (c·d는 띠 안쪽으로 uvIn만큼)
    static void PgEdge(PkBuf buf, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 uvA, Vector2 uvB, Vector2 uvIn)
    {
        int i = buf.Add(a, nrm, uvA);
        buf.Add(b, nrm, uvB); buf.Add(c, nrm, uvB + uvIn); buf.Add(d, nrm, uvA + uvIn);
        buf.Quad(i, i + 1, i + 2, i + 3);
    }

    // 메시의 점·삼각형을 제작대 기준으로 (에디터에서는 읽기 표시가 없는 메시도 읽힌다)
    static void PgBenchMesh(Transform bench, MeshFilter mf, out Vector3[] p, out int[] tri)
    {
        var toBench = bench.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        p = mf.sharedMesh.vertices; tri = mf.sharedMesh.triangles;
        for (int i = 0; i < p.Length; i++) p[i] = toBench.MultiplyPoint3x4(p[i]);
        if (toBench.determinant < 0f) // 거울상으로 놓였으면 감는 방향을 되돌린다 (위를 보는 면을 가리는 데 쓴다)
            for (int i = 0; i + 2 < tri.Length; i += 3) { int s = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = s; }
    }

    // 덧판 재질 M_Steel_ShelterPegboard (방공호 전용 새 파일. 앞부분 M_Steel을 타격 효과 표 ImpactSurface.cs가 쇠로 읽는다).
    // 그림 넷 (Assets/Generated/Shelter): 이어 붙는 색·노멀·마스크와, 덧판 한 장을 덮는 얼룩(디테일 맵).
    // 얼룩 그림의 표시에는 구멍 수·공구 자리 값이 들어 있다: 모델이 그대로면 다시 그리지 않는다. 만들다 멈추면 null (덧판을 만들지 않는다)
    static Material PgMaterial(PgPlan pl, float[] halo, int hw, int hh)
    {
        M.Remove(PgMatKey);
        try
        {
            var tileA = PgAniso(ShellTex("pegboard_r2b_tile", 1024, 1024, false, 1024, () => PgTilePixels(1024, 0, 7300), ver: PgTexVer), 12);
            var tileN = PgAniso(ShellTex("pegboard_r2b_tile_normal", 1024, 1024, true, 1024, () => PgTilePixels(1024, 1, 7300), ver: PgTexVer), 12);
            var tileM = PgAniso(ShellTex("pegboard_r2b_tile_mask", 512, 512, false, 512, () => PgTilePixels(512, 2, 7300), linear: true, ver: PgTexVer), 12);
            var wear = ShellTex("pegboard_r2b_wear", 2048, 1024, false, 2048, () => PgDetailPixels(pl, halo, hw, hh, 2048, 1024, 7400), repeat: false, srgb: false, ver: PgTexVer + "-" + PgPlanHash(pl, halo));
            if (tileA == null) return null; // 구멍 그림이 없으면 덧판이 밋밋한 판이 된다: 모델 모습 그대로 둔다

            var m = TexMat("M_Steel_ShelterPegboard", null, Color.white, 1f, 0f);
            m.SetTexture("_BaseMap", tileA);
            m.SetTexture("_MainTex", tileA);
            m.SetTexture("_BumpMap", tileN);
            m.SetFloat("_BumpScale", 1f);
            PgKeyword(m, "_NORMALMAP", tileN != null);
            // 마스크: 구멍 안은 번들거리지 않고(A) 둘레 빛이 덜 든다(G)
            m.SetTexture("_MetallicGlossMap", tileM);
            m.SetTexture("_OcclusionMap", tileM);
            m.SetFloat("_SmoothnessTextureChannel", 0);
            m.SetFloat("_Smoothness", tileM != null ? 1f : 0.34f);
            m.SetFloat("_OcclusionStrength", 0.85f);
            PgKeyword(m, "_METALLICSPECGLOSSMAP", tileM != null);
            PgKeyword(m, "_OCCLUSIONMAP", tileM != null);
            // 얼룩: UV0의 [-가장자리 띠, 구멍 수 / 8 + 가장자리 띠]를 한 장으로 덮게 배율·밀기를 잡는다
            m.SetTexture("_DetailAlbedoMap", wear);
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.SetTextureScale("_DetailAlbedoMap", pl.DetailScale);
            m.SetTextureOffset("_DetailAlbedoMap", pl.DetailOffset);
            PgKeyword(m, "_DETAIL_MULX2", wear != null);
            m.DisableKeyword("_DETAIL_SCALED");
            EditorUtility.SetDirty(m);
            M[PgMatKey] = m;
            return m;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[GameSceneBuilder] Shelter 공구판: 재질·그림을 만들다 멈춤 — " + e);
            M.Remove(PgMatKey);
            return null;
        }
    }

    static void PgKeyword(Material m, string keyword, bool on)
    {
        if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
    }

    // 비스듬히 봐도 구멍이 흐려지지 않게 이방성 필터를 올린다 (ShellTex는 6으로 들여온다). 이미 그 값이면 그대로
    static Texture2D PgAniso(Texture2D tex, int level)
    {
        if (tex == null) return null;
        string path = AssetDatabase.GetAssetPath(tex);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null || imp.anisoLevel == level) return tex;
        imp.anisoLevel = level;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
