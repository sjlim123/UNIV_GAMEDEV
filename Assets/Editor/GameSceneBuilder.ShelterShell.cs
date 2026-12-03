using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 방공호 껍데기 패스 (맵 리팩토링 1라운드, 2026-12-03): 상자 벽·바닥·천장은 예전대로 다 지은 뒤, 그 위에 얇은 꾸밈만 얹는다.
// 걸레받이, 천장 모서리 띠, 천장 보, 거실↔복도 개구부 테두리, 얼룩 판, 스텐실 글자, 옛 통로 끝의 부서진 가장자리.
// 원칙: 콜라이더를 더하지 않는다 (길 찾기 지도 ShelterNavMesh·좀비 시야·플레이어 충돌이 그대로다). 방공호 난수(씨앗 7)를 뽑지 않는다.
// 복도 북쪽 벽(출구 문 뒤)에는 아무것도 붙이지 않는다: 출발 연출이 그 벽 조각을 통째로 끈다 (ShelterDeparture.BuildTunnel).
// 자리 기준 (Shelter.cs): 거실 x -5~5 · z -4~4 · 높이 3, 발전기실 x 5~10 · z -2.5~2.5 · 높이 3, 복도 x -1~1 · z 4~12 · 높이 2.6,
// 옛 통로 A x 1~6 · z 7~9, B x 4~6 · z 9~13 · 높이 2.6. 벽 두께 0.3 (안쪽 면 = 중심에서 0.15)
public static partial class GameSceneBuilder
{
    static void ShelterShellPass(Transform root, float t)
    {
        if (!M.ContainsKey("sWall") || M["sWall"] == null) return; // 껍데기 재질이 없으면 예전 모습 그대로
        kShellMeshes.Clear();
        var g = Group("Shell", root, Vector3.zero);
        float half = t / 2;
        int strips = 0, patches = 0;

        // ---- 문 위 벽 조각: 벽 높이 기준 그림(디테일)의 제 높이를 쓰게 UV를 올린다 ----
        int shifted = 0;
        var wallMats = new HashSet<Material> { M["sWall"], M["sCorr"], M["sTunnel"] };
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.name != "Above" || mf.sharedMesh == null || mf.sharedMesh.vertexCount != 24) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !wallMats.Contains(mr.sharedMaterial)) continue;
            float bottom = mf.transform.localPosition.y - mf.sharedMesh.bounds.size.y * 0.5f;
            if (bottom < 0.01f) continue;
            mf.sharedMesh = ShellBoxUvShift(mf.sharedMesh, bottom / 2.5f);
            shifted++;
        }

        // ---- 걸레받이 (높이 12 cm · 두께 2.5 cm, 윗모서리 깎음)와 천장 모서리 띠 (7 cm 빗면) ----
        const float bd = 0.025f, bh = 0.12f, bc = 0.012f, cs = 0.07f;
        var skirt = new[] { new Vector2(0, 0), new Vector2(bd, 0), new Vector2(bd, bh - bc), new Vector2(bd - bc, bh), new Vector2(0, bh) };
        var skirtHidden = new[] { true, false, false, false, true };
        var cove = new[] { new Vector2(0, 0), new Vector2(0, -cs), new Vector2(cs, 0) };
        var coveHidden = new[] { true, false, true };
        // 벽 한 면: from → to (안쪽 면 위), outDir = 방 안쪽. cuts = from에서 잰 거리 쌍 (걸레받이만 끊는다). ceil > 0이면 천장 띠도 단다
        System.Action<string, Vector3, Vector3, Vector3, float, float[]> Face = (name, from, to, outDir, ceil, cuts) =>
        {
            float len = (to - from).magnitude;
            var dir = (to - from) / len;
            foreach (var r in ShellRuns(0f, len, cuts ?? new float[0]))
                if (TrimStrip(name + "Skirt", g, from + dir * r.x, from + dir * r.y, outDir, skirt, skirtHidden, M["sBase"]) != null) strips++;
            if (ceil > 0f && TrimStrip(name + "Cove", g, from + Vector3.up * ceil, to + Vector3.up * ceil, outDir, cove, coveHidden, M["sCeil"]) != null) strips++;
        };
        float lx = 5 - half, lz = 4 - half; // 거실 안쪽 면
        Face("LivingS", new Vector3(-lx, 0, -lz), new Vector3(lx, 0, -lz), Vector3.forward, 3f, null);
        Face("LivingN", new Vector3(-lx, 0, lz), new Vector3(lx, 0, lz), Vector3.back, 3f, new[] { lx - 1.14f, lx + 1.14f }); // 복도 개구부 (폭 2.0 + 테두리)
        Face("LivingW", new Vector3(-lx, 0, -lz), new Vector3(-lx, 0, lz), Vector3.right, 3f, null);
        Face("LivingE", new Vector3(lx, 0, -lz), new Vector3(lx, 0, lz), Vector3.left, 3f, new[] { lz - 0.76f, lz + 0.76f }); // 발전기실 문 (폭 1.3 + 문틀)
        float gx0 = 5 + half, gx1 = 10 - half, gz = 2.5f - half; // 발전기실 안쪽 면
        Face("GenS", new Vector3(gx0, 0, -gz), new Vector3(gx1, 0, -gz), Vector3.forward, 3f, null);
        Face("GenN", new Vector3(gx0, 0, gz), new Vector3(gx1, 0, gz), Vector3.back, 3f, null);
        Face("GenE", new Vector3(gx1, 0, -gz), new Vector3(gx1, 0, gz), Vector3.left, 3f, null);
        // 서쪽 면: 미닫이문과 그 바닥 안내 턱이 z -2.37 ~ 0.82를 쓴다 (문짝이 남쪽으로 밀린다) → 그 구간은 걸레받이를 달지 않는다
        Face("GenW", new Vector3(gx0, 0, -gz), new Vector3(gx0, 0, gz), Vector3.right, 3f, new[] { 0f, gz + 0.83f });
        float cx = 1 - half, cz0 = 4 + half, cz1 = 12 - half; // 복도 안쪽 면 (북쪽 벽은 건드리지 않는다)
        Face("CorridorW", new Vector3(-cx, 0, cz0), new Vector3(-cx, 0, cz1), Vector3.right, 2.6f, null);
        Face("CorridorE", new Vector3(cx, 0, cz0), new Vector3(cx, 0, cz1), Vector3.left, 2.6f, new[] { 7.0f - cz0, 9.0f - cz0 }); // 방폭문과 줄무늬 문틀

        // ---- 천장 보 ----
        // 거실: 남북으로 넷 (전등 x -2.5 · 2.2 · 2.8, 화로 연통 x -2.37을 피한 자리). 발전기실: 동서로 둘 (전등 z 0, 굴뚝 z -0.45를 피한 자리)
        var beam = new[] { new Vector2(-0.15f, 0), new Vector2(-0.15f, -0.19f), new Vector2(-0.12f, -0.22f), new Vector2(0.12f, -0.22f), new Vector2(0.15f, -0.19f), new Vector2(0.15f, 0) };
        var beamHidden = new[] { false, false, false, false, false, true };
        // 거실 보는 조금 더 깊다 (밑면 2.74): 남쪽 벽을 따라가는 배관(Pipe1 아랫면 2.76)이 보를 꿰뚫고 지나가되 밑으로 삐져나오지 않게
        var beamDeep = new[] { new Vector2(-0.15f, 0), new Vector2(-0.15f, -0.23f), new Vector2(-0.12f, -0.26f), new Vector2(0.12f, -0.26f), new Vector2(0.15f, -0.23f), new Vector2(0.15f, 0) };
        foreach (float x in new[] { -3.75f, -1.25f, 1.25f, 3.75f })
            if (TrimStrip("Beam", g, new Vector3(x, 3f, -lz), new Vector3(x, 3f, lz), Vector3.right, beamDeep, beamHidden, M["sCeil"], 2.5f, false, true) != null) strips++;
        foreach (float z in new[] { -1.25f, 1.25f })
            if (TrimStrip("Beam", g, new Vector3(gx0, 3f, z), new Vector3(gx1, 3f, z), Vector3.forward, beam, beamHidden, M["sCeil"], 2.5f, false, true) != null) strips++;
        // 복도: 가로지르는 낮은 보 넷 (전등 z 8.2를 피한 자리, 배관 윗면 2.49보다 위)
        var rib = new[] { new Vector2(-0.1f, 0), new Vector2(-0.1f, -0.08f), new Vector2(-0.08f, -0.1f), new Vector2(0.08f, -0.1f), new Vector2(0.1f, -0.08f), new Vector2(0.1f, 0) };
        foreach (float z in new[] { 5.0f, 6.5f, 9.6f, 11.0f })
            if (TrimStrip("Rib", g, new Vector3(-cx, 2.6f, z), new Vector3(cx, 2.6f, z), Vector3.forward, rib, beamHidden, M["sCeil"], 2.5f, false, true) != null) strips++;

        // ---- 거실↔복도 개구부 테두리 (거실 쪽 면, 5 cm 튀어나온 콘크리트 띠) ----
        const float pw = 0.12f, pt = 0.07f;
        foreach (int s in new[] { -1, 1 })
            BevelBox("PortalJamb", g, new Vector3(s * (0.997f + pw / 2), (2.5f + pw) / 2, lz - 0.015f), new Vector3(pw, 2.5f + pw, pt), 0.012f, M["sBase"]);
        BevelBox("PortalLintel", g, new Vector3(0, 2.497f + pw / 2, lz - 0.016f), new Vector3(2f, pw, pt + 0.002f), 0.012f, M["sBase"]);

        // ---- 얼룩 (알파 판, 면에서 4~6 mm 띄운다) ----
        var stain = M["sStain"];
        System.Action<string, Vector3, Vector3, Vector3, float, float, Material, Rect> Patch = (name, c, n, up, w, h, mat, cell) =>
        {
            if (ShellPatch(name, g, c + n.normalized * 0.005f, n, up, w, h, mat, cell) != null) patches++;
        };
        // 천장의 젖은 얼룩
        Patch("CeilDamp", new Vector3(-3.0f, 3f, 2.2f), Vector3.down, Vector3.forward, 1.9f, 1.6f, stain, ShellCellDamp);
        Patch("CeilDamp", new Vector3(0.4f, 3f, -1.3f), Vector3.down, Vector3.right, 1.3f, 1.5f, stain, ShellCellDamp);
        Patch("CeilDamp", new Vector3(6.3f, 3f, 1.7f), Vector3.down, Vector3.forward, 1.2f, 1.1f, stain, ShellCellDamp);
        Patch("CeilDamp", new Vector3(0.25f, 2.6f, 6.0f), Vector3.down, Vector3.forward, 1.0f, 1.2f, stain, ShellCellDamp);
        // 벽을 타고 내린 자국 (천장 모서리 띠 바로 아래에서 시작)
        Patch("WallDrip", new Vector3(-lx, 2.25f, -2.4f), Vector3.right, Vector3.up, 0.9f, 1.4f, stain, ShellCellDrip);
        Patch("WallDrip", new Vector3(2.1f, 2.3f, -lz), Vector3.forward, Vector3.up, 0.8f, 1.3f, stain, ShellCellDrip);
        Patch("WallDrip", new Vector3(lx, 2.25f, 2.5f), Vector3.left, Vector3.up, 0.8f, 1.4f, stain, ShellCellDrip);
        Patch("WallDrip", new Vector3(8.4f, 2.3f, -gz), Vector3.forward, Vector3.up, 0.9f, 1.3f, stain, ShellCellDrip);
        Patch("WallDrip", new Vector3(-cx, 1.95f, 10.0f), Vector3.right, Vector3.up, 0.7f, 1.2f, stain, ShellCellDrip);
        // 바닥: 복도 어귀의 젖은 자리, 제작대 앞 기름 (화로 앞 그을음은 두지 않는다: 화로는 만들기 전까지 숨겨져 있다)
        Patch("FloorDamp", new Vector3(0.3f, 0f, 3.1f), Vector3.up, Vector3.forward, 1.5f, 1.3f, stain, ShellCellDamp);
        Patch("FloorOil", new Vector3(2.5f, 0f, 2.75f), Vector3.up, Vector3.right, 0.6f, 0.5f, M["sOil"], ShellCellOil);

        // ---- 스텐실 글자 ----
        var sten = M["sStencil"];
        // 복도 서쪽 벽: 대피소 이름과 안내 (동쪽을 본다)
        Patch("Stencil", new Vector3(-cx, 1.76f, 5.9f), Vector3.right, Vector3.up, 1.9f, 0.2375f, sten, ShellStencilName);
        Patch("Stencil", new Vector3(-cx, 1.52f, 5.9f), Vector3.right, Vector3.up, 1.9f, 0.2375f, sten, ShellStencilSub);
        // 거실 북쪽 벽, 개구부 왼쪽: 비상구 → (남쪽을 본다, 화살표가 개구부를 가리킨다)
        Patch("Stencil", new Vector3(-1.83f, 1.95f, lz), Vector3.back, Vector3.up, 1.3f, 0.325f, sten, ShellStencilExit); // 방 가운데에서도 읽히게 1.3배 (왼쪽 끝 -2.48: 화로 연통 -2.56을 비킨다)
        // 거실 동쪽 벽, 발전기실 문 위 (서쪽을 본다)
        Patch("Stencil", new Vector3(lx, 2.52f, 0f), Vector3.left, Vector3.up, 1.0f, 0.25f, sten, ShellStencilGen);
        // 복도 동쪽 벽, 방폭문 북쪽 옆 (서쪽을 본다)
        Patch("Stencil", new Vector3(cx, 1.7f, 10.0f), Vector3.left, Vector3.up, 1.5f, 0.1875f, sten, ShellStencilKeepOut);

        // ---- 옛 통로 끝의 무너진 구멍 (끝벽 z 13, 구멍 x 4.45~5.55 · y 0.6~1.9) ----
        var tunnel = root.Find("OldTunnel");
        if (tunnel != null) ShelterShellTunnelEnd(tunnel);

        int bad = ShellCheckMeshes(out int tris);
        Debug.Log($"[GameSceneBuilder] Shelter 껍데기: 띠·보 {strips}, 얼룩·글자 판 {patches}, 문 위 벽 UV {shifted}, 메시 {kShellMeshes.Count}개 · 삼각형 {tris}, 메시 문제 {bad}");
    }

    // 무너진 구멍: 네모난 구멍 둘레에 부서진 가장자리 조각을 두르고, 휜 철근과 잔해 덩어리를 더한다. 콜라이더 없음.
    // 잔해 덩어리(Chunk)는 예전 것과 같은 이름·재질의 상자라, 바로 뒤의 Tripo 작은 소품 패스가 잔해 모델로 바꾼다
    static void ShelterShellTunnelEnd(Transform tunnel)
    {
        var rnd = new System.Random(4107);
        System.Func<float, float, float> F = (a, b) => a + (float)rnd.NextDouble() * (b - a);
        var mat = M["sTunnel"];
        const float x0 = 4.45f, x1 = 5.55f, y0 = 0.6f, y1 = 1.9f, z = 13f;
        // 가장자리 조각: 변을 따라 걸으며 구멍 안으로 3~13 cm 들쭉날쭉 튀어나온다. 벽(두께 0.3)보다 2 cm 두꺼워 앞뒤로 1 cm씩 나온다
        System.Action<Vector3, Vector3, Vector3, float> Edge = (from, to, inward, startGap) =>
        {
            float len = (to - from).magnitude, s = startGap;
            var dir = (to - from) / len;
            while (s < len - 0.04f)
            {
                float w = Mathf.Min(F(0.1f, 0.26f), len - s), depth = F(0.03f, 0.13f);
                var c = from + dir * (s + w / 2) + inward * (depth / 2 - 0.02f);
                var size = Mathf.Abs(dir.x) > 0.5f ? new Vector3(w + 0.02f, depth + 0.04f, 0.32f) : new Vector3(depth + 0.04f, w + 0.02f, 0.32f);
                BevelBox("Rim", tunnel, c, size, F(0.008f, 0.02f), mat, 2.5f, new Vector3(0, 0, F(-9f, 9f)));
                s += w * F(0.8f, 1.0f);
            }
        };
        Edge(new Vector3(x0, y1, z), new Vector3(x1, y1, z), Vector3.down, 0f);
        Edge(new Vector3(x0, y0, z), new Vector3(x0, y1, z), Vector3.right, 0.05f);
        Edge(new Vector3(x1, y0, z), new Vector3(x1, y1, z), Vector3.left, 0.05f);
        Edge(new Vector3(x0, y0, z), new Vector3(x1, y0, z), Vector3.up, 0.05f);
        // 휜 철근: 위·옆 가장자리에서 구멍 안으로
        var bar = M["metal"];
        System.Action<Vector3, Vector3, float> Bar = (from, dir, len) =>
        {
            var p = from; var d = dir.normalized;
            for (int i = 0; i < 2; i++)
            {
                float seg = len * (i == 0 ? 0.55f : 0.45f);
                var q = p + d * seg;
                var go = Prim(PrimitiveType.Cylinder, "Rebar", tunnel, (p + q) / 2, new Vector3(0.022f, seg / 2 + 0.008f, 0.022f), bar);
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d);
                d = (d + new Vector3(F(-0.35f, 0.35f), F(-0.9f, -0.3f), F(-0.5f, 0.1f))).normalized;
                p = q;
            }
        };
        Bar(new Vector3(4.72f, y1 + 0.02f, z - 0.05f), new Vector3(0.1f, -1f, -0.25f), 0.42f);
        Bar(new Vector3(5.06f, y1 + 0.02f, z + 0.04f), new Vector3(-0.15f, -1f, -0.1f), 0.3f);
        Bar(new Vector3(5.34f, y1 + 0.02f, z - 0.02f), new Vector3(0.05f, -1f, -0.35f), 0.5f);
        Bar(new Vector3(x0 - 0.02f, 1.45f, z), new Vector3(1f, -0.35f, -0.3f), 0.34f);
        Bar(new Vector3(x1 + 0.02f, 1.2f, z + 0.03f), new Vector3(-1f, -0.5f, -0.2f), 0.28f);
        // 잔해 덩어리: 구멍 안 비탈 위와 끝벽 아래 (통로 가운데 길은 비워 둔다)
        var cracked = M["cracked"]; var dirty = M["dirty"];
        Box("Chunk", tunnel, new Vector3(4.72f, 0.86f, 13.22f), new Vector3(0.42f, 0.26f, 0.36f), cracked, 1.5f, false, new Vector3(-14, 20, 8));
        Box("Chunk", tunnel, new Vector3(5.3f, 0.92f, 13.38f), new Vector3(0.38f, 0.3f, 0.4f), dirty, 1.5f, false, new Vector3(-20, -35, -6));
        Box("Chunk", tunnel, new Vector3(5.02f, 1.0f, 13.56f), new Vector3(0.5f, 0.32f, 0.36f), cracked, 1.5f, false, new Vector3(-24, 6, 10));
        Box("Chunk", tunnel, new Vector3(4.36f, 0.16f, 12.2f), new Vector3(0.36f, 0.3f, 0.32f), dirty, 1.5f, false, new Vector3(6, 50, -8));
        Box("Chunk", tunnel, new Vector3(5.66f, 0.11f, 11.75f), new Vector3(0.3f, 0.22f, 0.28f), cracked, 1.5f, false, new Vector3(-6, -20, 5));
        Box("Chunk", tunnel, new Vector3(5.38f, 0.13f, 12.74f), new Vector3(0.4f, 0.26f, 0.3f), cracked, 1.5f, false, new Vector3(10, 75, 4));
    }
}
