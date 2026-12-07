using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 화로 연통·숯, 발전기 배기관·주름 이음·굴뚝·전선관 꾸밈 (맵 리팩토링 2라운드, 2026-12-04). ShelterFixturePass(GameSceneBuilder.ShelterPipes.cs)가 부른다.
// Tripo 패스가 자리를 옮긴 뒤에 불리므로, 자리·굵기는 그때의 물체(Flue, ExhaustPipe, Collar ...)에서 읽는다 (숫자를 박아 두지 않는다).
// 원칙: 콜라이더·불빛을 더하지 않는다. 방공호 난수를 뽑지 않는다 (씨앗이 정해진 System.Random만). 함께 쓰는 재질·도우미는 읽기만 한다.
// - 화로: 새 물체는 모두 Furnace의 직계 자식 (설치 전에는 Furnace.RefreshBuilt가 직계 자식을 끈다. 설치 때는 화로째 0.6 m 들렸다 내려온다).
//   예전 원통(Flue·FlueCollar·FlueRing·CeilingFlange)은 이름·자리·크기 그대로 두고 겉모습만 뗀다. 숯(CoalBed·Coal)은 물체는 그대로, 메시만 바꾼다.
// - 발전기: 떨리는 쪽(배기관 띠·플랜지·주름 이음, 전선관 꺾임 함)은 Vibe 아래, 벽·천장에 붙은 쪽(굴뚝 테·조임 봉·천장 버팀·빗물막이, 벽 고정쇠·조임 너트)은 Generator 아래.
//   ExhaustPipe·Stack1~3·Collar·SightGlass1/2·Flange·Soot·ChimneySmoke와 M_ChimneyGlass는 건드리지 않는다 (굴뚝 속 지름 8 cm와 유리 구간 그대로).
// 근거와 지킨 약속은 작업 노트 flues.md에 있다
public static partial class GameSceneBuilder
{
    static readonly string[] kFlMatKeys = { "pkFlue", "pkFlueHot", "pkCoal" };
    const float FlLivingNorthWall = 3.85f; // 거실 북쪽 벽 안쪽 면 z (화로 뒤)
    const float FlGenEastWall = 9.85f;     // 발전기실 동쪽 벽 안쪽 면 x (배전함이 붙은 벽)
    const float FlGenCeil = 3f;            // 발전기실 천장 밑면

    // 연통·숯 재질 (방공호 전용, 새 파일 이름). 이름 앞부분 M_RustyMetal·M_Furnace는 타격 효과(ImpactSurface.cs)가 쇠로 읽는다 (예전 M_FurnaceCoal과 같다).
    // 만들다 멈추면 열쇠를 지워 예전 재질(metal·furnaceCoal)을 읽기만 한다
    static void ShelterFlueMaterialsSafe()
    {
        foreach (var k in kFlMatKeys) M.Remove(k);
        try
        {
            // 연통 윗마디: 검푸르게 변한 얇은 강판. 아랫마디·받침 테: 열에 그을려 검붉게 죽은 강판 (불빛을 덜 받는다)
            M["pkFlue"] = TexMat("M_RustyMetal_ShelterFlue", "rusty_metal_02", new Color(0.36f, 0.36f, 0.375f), 0.3f, 0.5f);
            M["pkFlueHot"] = TexMat("M_RustyMetal_ShelterFlueHot", "rusty_metal_02", new Color(0.215f, 0.17f, 0.15f), 0.16f, 0.3f);
            // 숯: 검은 껍질 사이로 벌건 속이 비치는 발광 그림 (그림 코드를 고치면 파일 이름의 r2a를 올린다). 발광 세기는 예전처럼 고정이다 (Furnace가 숯은 움직이지 않는다)
            var coal = Emissive("M_FurnaceCoal_ShelterLump", new Color(0.1f, 0.075f, 0.065f), new Color(1.8f, 0.4f, 0.08f));
            if (!kKeepMaterials)
            {
                var glow = ShellTex("coal_glow_r2a", 128, 128, false, 128, () => ShelterCoalGlowPixels(5200, 128));
                if (glow != null)
                {
                    coal.SetTexture("_EmissionMap", glow);
                    coal.SetColor("_EmissionColor", new Color(2.73f, 2.205f, 1.785f)); // 색은 그림에 들어 있다. 2026-12-06 사용자: 화로 5% 더 밝게 (예전 2.6, 2.1, 1.7)
                }
                coal.SetFloat("_Smoothness", 0.2f);
                EditorUtility.SetDirty(coal);
            }
            M["pkCoal"] = coal;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[GameSceneBuilder] Shelter: 연통·숯 재질을 만들다 멈춤 — 예전 재질로 짓는다: " + e);
            foreach (var k in kFlMatKeys) M.Remove(k);
        }
    }

    // 숯 발광 그림 (가로·세로 모두 이어 붙는다): 식은 껍질은 거의 검정, 갈라진 틈과 속은 검붉은색에서 주황까지
    static Color32[] ShelterCoalGlowPixels(int seed, int S)
    {
        var px = new Color32[S * S];
        var cold = new Color(0.03f, 0.006f, 0.002f);
        var red = new Color(0.55f, 0.075f, 0.012f);
        var orange = new Color(1f, 0.4f, 0.09f);
        var hot = new Color(1f, 0.68f, 0.28f);
        for (int j = 0; j < S; j++)
        {
            float v = (j + 0.5f) / S;
            for (int i = 0; i < S; i++)
            {
                float u = (i + 0.5f) / S;
                float big = ShFbm(u, v, 4, 4, 3, seed + 1), fine = ShFbm(u, v, 16, 16, 2, seed + 2);
                float heat = Mathf.Clamp01(Mathf.InverseLerp(0.4f, 0.62f, big) * 0.85f + (fine - 0.5f) * 0.9f);
                // 가는 금: 노이즈의 가운데 값 선을 따라 조금 더 밝다
                float crack = 1f - Mathf.Clamp01(Mathf.Abs(ShFbm(u, v, 9, 9, 2, seed + 3) - 0.5f) * 14f);
                heat = Mathf.Clamp01(heat + crack * 0.35f);
                Color c = heat < 0.45f ? Color.Lerp(cold, red, heat / 0.45f)
                    : heat < 0.85f ? Color.Lerp(red, orange, (heat - 0.45f) / 0.4f)
                    : Color.Lerp(orange, hot, (heat - 0.85f) / 0.15f);
                // 재가 앉은 점
                if (ShNoise(u, v, 48, 48, seed + 4) > 0.84f) c *= 0.45f;
                c.a = 1f;
                px[j * S + i] = c;
            }
        }
        return px;
    }

    static string FlKey(string key, string fallback) => M.TryGetValue(key, out var m) && m != null ? key : fallback;

    // 유니티 원통(높이 2, 지름 1)을 늘여 만든 물체의 가운데·반 길이·반지름 (Tripo 패스가 localScale.y로 길이를 맞춘 것을 그대로 읽는다)
    static bool FlCyl(Transform t, out Vector3 c, out float half, out float r)
    {
        c = Vector3.zero; half = 0f; r = 0f;
        if (t == null) return false;
        var s = t.lossyScale;
        c = t.position; half = Mathf.Abs(s.y); r = Mathf.Abs(s.x) * 0.5f;
        return half > 1e-4f && r > 1e-4f;
    }

    // 이름이 같은 직계 자식들
    static List<Transform> FlKids(Transform parent, string name)
    {
        var list = new List<Transform>();
        if (parent != null) foreach (Transform c in parent) if (c.name == name) list.Add(c);
        return list;
    }

    static int FlBuild(PkAsm asm, string name, Transform parent, Vector3 origin, bool castShadows, bool isStatic, ref int tris)
    {
        var made = asm.Build(name, parent, origin, castShadows, isStatic);
        foreach (var go in made) tris += go.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
        return made.Count;
    }

    // ShelterFixturePass가 배관·전선관 다음에 부른다
    static void ShelterFlueDetail(Transform root)
    {
        ShelterFlueMaterialsSafe();
        var rnd = new System.Random(41207); // 숯 모양 전용 (방공호 난수와 따로)
        int objs = 0, tris = 0, stripped = 0, coal = 0;
        try { FlFurnaceFlue(root, ref objs, ref tris, ref stripped); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 화로 연통을 만들다 멈춤 — " + e); }
        try { coal = FlFurnaceCoal(root, rnd, ref tris); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 화로 숯을 바꾸다 멈춤 — " + e); }
        try { FlGenExhaust(root, ref objs, ref tris, ref stripped); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 발전기 배기관·굴뚝 꾸밈을 만들다 멈춤 — " + e); }
        try { FlGenConduit(root, ref objs, ref tris); }
        catch (System.Exception e) { Debug.LogError("[GameSceneBuilder] Shelter 설비: 발전기 전선관 꾸밈을 만들다 멈춤 — " + e); }
        Debug.Log($"[GameSceneBuilder] Shelter 연통·굴뚝: 새 물체 {objs}개 · 숯 메시 {coal}개 바꿈 · 예전 원통 {stripped}개 뗌 · 삼각형 {tris}");
    }

    // ---- 화로 연통 (모두 Furnace 직계 자식) ----
    static void FlFurnaceFlue(Transform root, ref int objs, ref int tris, ref int stripped)
    {
        var f = root.Find("Furnace");
        if (f == null) return;
        var flues = FlKids(f, "Flue");
        if (flues.Count == 0 || flues[0].GetComponent<MeshRenderer>() == null) return;
        if (!FlCyl(flues[0], out var fc, out float fh, out float r)) return;
        var foot = new Vector3(fc.x, fc.y - fh, fc.z);
        float top = fc.y + fh;
        var collars = FlKids(f, "FlueCollar");
        var ringTs = FlKids(f, "FlueRing");
        var flanges = FlKids(f, "CeilingFlange");
        var rings = new List<float>();
        foreach (var t in ringTs) rings.Add(t.position.y);
        Vector3 right = f.right, front = -f.forward;
        right.y = 0f; front.y = 0f; right.Normalize(); front.Normalize();

        string kBody = FlKey("pkFlue", "metal"), kHot = FlKey("pkFlueHot", "metal");
        var low = new PkAsm(); var high = new PkAsm();
        PkBuf hot = low.Of(kHot), lowTrim = low.Of("pkSteel"), body = high.Of(kBody), highTrim = high.Of("pkSteel");

        // 받침 테: 예전 FlueCollar의 자리·크기 (Tripo 화로면 모델 윗판의 짧은 관을 감싼다)
        if (collars.Count > 0 && FlCyl(collars[0], out var cc, out float ch, out float cr))
            FlCollar(hot, lowTrim, new Vector3(foot.x, cc.y - ch, foot.z), ch * 2f, cr, r);
        float firstJoint = FlStovePipe(body, hot, highTrim, foot, top, r, rings, right, front);
        // 댐퍼 손잡이: 첫 이음 아래. 화로 몸통 콜라이더 위쪽이라 카메라가 닿지 않는다 (관 겉에서 5.7 cm)
        FlDamper(lowTrim, new Vector3(foot.x, Mathf.Min(foot.y + 0.42f, firstJoint - 0.12f), foot.z), r, (right + front * 0.6f).normalized);
        // 천장 테: 예전 CeilingFlange(지름 0.32)는 북쪽 벽 천장 몰딩에 닿았다. 반지름 0.15까지만
        float plateR = flanges.Count > 0 ? Mathf.Min(Mathf.Abs(flanges[0].lossyScale.x) * 0.5f, 0.15f) : 0.13f;
        FlCeilingPlate(body, highTrim, new Vector3(foot.x, top, foot.z), r, plateR, right, front);
        // 벽 버팀쇠: 화로 뒤 벽까지. Furnace 자식이라 화로가 없을 때는 함께 꺼진다
        Vector3 wallDir = -front;
        float gap = wallDir.z > 0.99f ? FlLivingNorthWall - foot.z : 0f;
        if (gap > r + 0.05f && gap < 0.45f) PkWallClamp(highTrim, new Vector3(foot.x, top - 0.3f, foot.z), Vector3.up, r, wallDir, gap, 14);

        objs += FlBuild(low, "FxFlueLow", f, foot, true, false, ref tris);
        objs += FlBuild(high, "FxFlueTop", f, new Vector3(foot.x, (firstJoint + top) * 0.5f, foot.z), true, false, ref tris);

        // 천장 그을음 (굴뚝 둘레 것과 같은 얼룩 판). 천장 테(두께 6 mm)보다 위(뒤)에 놓인다
        if (M.TryGetValue("sStain", out var sootMat) && sootMat != null)
        {
            var at = new Vector3(foot.x, top - 0.004f, foot.z) + front * 0.12f;
            if (ShellPatch("FlueSoot", f, f.InverseTransformPoint(at), Vector3.down, Vector3.forward, 0.7f, 0.7f, sootMat, ShellCellSoot) != null) { objs++; tris += 2; }
        }

        // 새 모습이 선 뒤에 예전 원통의 겉모습만 뗀다 (물체·이름·자리·크기는 그대로)
        foreach (var t in flues) if (PkStripLook(t)) stripped++;
        foreach (var t in collars) if (PkStripLook(t)) stripped++;
        foreach (var t in ringTs) if (PkStripLook(t)) stripped++;
        foreach (var t in flanges) if (PkStripLook(t)) stripped++;
    }

    // ---- 화로 숯: CoalBed·Coal 물체(이름·부모·자리·크기 그대로)의 상자 메시를 각진 덩어리로 바꾼다 ----
    static int FlFurnaceCoal(Transform root, System.Random rnd, ref int tris)
    {
        var f = root.Find("Furnace");
        if (f == null) return 0;
        int n = 0;
        M.TryGetValue("pkCoal", out var coalMat);
        foreach (Transform c in f)
        {
            bool bed = c.name == "CoalBed";
            if (!bed && c.name != "Coal") continue;
            var mf = c.GetComponent<MeshFilter>(); var mr = c.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) continue;
            var bounds = mf.sharedMesh.bounds; // 예전 상자 (크기가 메시에 들어 있다)
            var b = new PkBuf();
            if (bed) FlCoalBed(b, bounds.center, bounds.size, c.lossyScale, rnd);
            else FlLump(b, bounds.center, bounds.extents * 1.04f, rnd, 1, bounds.center.y - bounds.extents.y * 0.85f, 0.11f);
            if (b.Triangles == 0) continue;
            mf.sharedMesh = b.ToMesh("pk_Furnace" + c.name + "_" + kPkMeshes.Count, Vector3.zero);
            if (coalMat != null) mr.sharedMaterial = coalMat;
            tris += b.Triangles;
            n++;
        }
        return n;
    }

    // ---- 발전기 배기관(Vibe) · 주름 이음(Vibe) · 굴뚝(Generator) ----
    static void FlGenExhaust(Transform root, ref int objs, ref int tris, ref int stripped)
    {
        var g = root.Find("Generator");
        if (g == null) return;
        var vibe = g.Find("Vibe"); var chimney = g.Find("Chimney");
        Vector3 room = g.forward, side = g.right; // 방 쪽(앞면 +Z)과 옆
        room.y = 0f; side.y = 0f; room.Normalize(); side.Normalize();

        // 떨리는 쪽: ExhaustPipe는 그대로 두고 (Generator.Pour가 자리를 읽고, Tripo 패스가 길이를 늘였다) 띠·용접 자국·플랜지를 더한다.
        // 원판 다섯 장이던 주름 이음(Bellows)은 한 덩어리 주름관으로 바꾸고 예전 겉모습을 뗀다
        var pipes = FlKids(vibe, "ExhaustPipe");
        if (pipes.Count > 0 && FlCyl(pipes[0], out var pc, out float ph, out float pr))
        {
            var bellows = FlKids(vibe, "Bellows");
            float belB = float.MaxValue, belT = float.MinValue, belR = 0f;
            foreach (var t in bellows)
                if (t.GetComponent<MeshRenderer>() != null && FlCyl(t, out var bc, out float bh, out float br))
                { belB = Mathf.Min(belB, bc.y - bh); belT = Mathf.Max(belT, bc.y + bh); belR = Mathf.Max(belR, br); }
            bool hasBellows = belT - belB > 0.08f;
            var foot = new Vector3(pc.x, pc.y - ph, pc.z);
            var asm = new PkAsm();
            FlExhaust(asm.Of("pkSteel"), asm.Of("pkConduit"), foot, pc.y + ph, pr, hasBellows ? belB : pc.y + ph, hasBellows ? belT : pc.y + ph, belR, room);
            objs += FlBuild(asm, "FxExhaust", vibe, new Vector3(pc.x, pc.y + ph, pc.z), true, false, ref tris);
            if (hasBellows) foreach (var t in bellows) if (PkStripLook(t)) stripped++;
        }

        // 벽·천장에 붙은 쪽: 굴뚝. 관(Stack1~3)·유리·테(Collar)·천장 판(Flange)은 그대로 두고 둘레에 더한다
        if (chimney == null) return;
        var s1 = chimney.Find("Stack1"); var s2 = chimney.Find("Stack2"); var flange = chimney.Find("Flange");
        if (!FlCyl(s1, out var c1, out float h1, out float sr)) return;
        var cols = FlKids(chimney, "Collar");
        cols.Sort((p, q) => p.position.y.CompareTo(q.position.y));
        var axis = new Vector3(c1.x, 0f, c1.z);
        // 조각은 자리마다 따로 만든다: 상호작용 윤곽선(InteractOutline)이 메시마다 가운데에서 바깥으로 1 cm 밀기 때문에,
        // 높이가 다른 플랜지를 한 메시에 넣으면 테가 아니라 위아래로 어긋난 띠로 보인다. 높이가 붙은 것끼리만 묶는다
        var parts = new List<PkAsm>(); var partNames = new List<string>(); var partAt = new List<Vector3>();
        System.Func<string, float, PkBuf> Part = (name, y) =>
        {
            var a = new PkAsm();
            parts.Add(a); partNames.Add(name); partAt.Add(new Vector3(axis.x, y, axis.z));
            return a.Of("pkSteel");
        };
        float yMid = cols.Count > 1 ? cols[1].position.y : c1.y + h1, yHead = cols.Count > 3 ? cols[3].position.y : FlGenCeil - 0.07f;
        PkBuf lo = Part("FxChimneyFoot", c1.y - h1 + 0.02f);   // 굴뚝 밑 플랜지
        PkBuf mid = Part("FxChimneyMid", yMid);                // 첫 유리 구간 위 테 + 버팀 띠
        PkBuf hi = Part("FxChimneyHead", yHead);               // 둘째 유리 구간 위 테 + 빗물막이 갓
        PkBuf[] stays = { Part("FxChimneyStay1", FlGenCeil - 0.2f), Part("FxChimneyStay2", FlGenCeil - 0.2f) };
        // 굴뚝 밑 플랜지: 주름 이음 윗끝(떨린다)에서 7 mm 위
        FlRingFlange(lo, new Vector3(axis.x, c1.y - h1 + 0.02f, axis.z), sr, sr + 0.024f, 0.012f, 4, false, room);
        // 유리 구간마다: 위아래 테에 두른 플랜지 + 조임 봉 셋
        for (int i = 0; i + 1 < cols.Count; i += 2)
        {
            if (!FlCyl(cols[i], out var ca, out _, out float car) || !FlCyl(cols[i + 1], out var cb, out _, out _)) continue;
            FlGlassCage(Part("FxChimneyRing" + (i / 2 + 1), ca.y), i == 0 ? mid : hi, Part("FxChimneyRods" + (i / 2 + 1), (ca.y + cb.y) * 0.5f),
                        new Vector3(axis.x, ca.y, axis.z), cb.y, car, side, 60f);
        }
        // 천장 버팀 (Stack2 아랫부분의 띠에서 천장으로 벌어지는 띠쇠 둘). 발은 굴뚝 축에서 0.21 m 안 (천장 전선관은 0.25 m 밖을 지난다)
        if (FlCyl(s2, out var c2, out float h2, out _))
            FlYoke(mid, stays, new Vector3(axis.x, c2.y - h2 + 0.03f, axis.z), sr, FlGenCeil, side);
        // 빗물막이 갓: 천장 판 바로 아래, 맨 위 테보다 위
        if (FlCyl(flange, out var fl, out float flh, out _) && cols.Count > 0 && FlCyl(cols[cols.Count - 1], out var ct, out _, out _))
        {
            float yTop = fl.y - flh - 0.004f, drop = Mathf.Min(0.024f, yTop - ct.y - 0.015f);
            if (drop > 0.008f) FlStormCollar(hi, new Vector3(axis.x, yTop, axis.z), sr, drop, sr + 0.04f);
        }
        for (int i = 0; i < parts.Count; i++) objs += FlBuild(parts[i], partNames[i], g, partAt[i], true, true, ref tris);
    }

    // ---- 발전기 전선관: 꺾이는 자리의 함·이음(Vibe), 벽 고정쇠와 배전함 밑 조임 너트(Generator) ----
    static void FlGenConduit(Transform root, ref int objs, ref int tris)
    {
        var g = root.Find("Generator");
        if (g == null) return;
        var vibe = g.Find("Vibe");
        var runs = FlKids(vibe, "Conduit"); var ups = FlKids(vibe, "ConduitUp");
        if (ups.Count == 0 || ups[0].GetComponent<MeshRenderer>() == null) return;
        if (!FlCyl(ups[0], out var uc, out float uh, out float r)) return;
        float bottom = uc.y - uh, topY = uc.y + uh;

        // 떨리는 쪽: 누운 전선관과 선 전선관이 3 cm 떨어진 채 맞닿지 않던 자리에 꺾임 함(ㄱ자 함)을 둔다
        Vector3 dirH = Vector3.zero;
        if (runs.Count > 0 && FlCyl(runs[0], out var rc, out float rh, out _))
        {
            dirH = rc - uc; dirH.y = 0f;
            Vector3 runAxis = runs[0].up;
            if (dirH.sqrMagnitude > 1e-4f && Mathf.Abs(Vector3.Dot(runAxis, dirH.normalized)) > 0.9f)
            {
                dirH.Normalize();
                var corner = new Vector3(uc.x, rc.y, uc.z);
                var asm = new PkAsm();
                FlConduitBody(asm.Of("pkConduit"), asm.Of("pkSteel"), corner, dirH, r);
                float mid = Mathf.Min(0.26f, Vector3.Dot(rc - corner, dirH) + rh - 0.06f);
                if (mid > 0.12f) PkCoupling(asm.Of("pkSteel"), corner + dirH * mid, dirH, r, 0.04f, 0.005f, 8);
                objs += FlBuild(asm, "FxGenConduit", vibe, corner, false, false, ref tris);
            }
            else dirH = Vector3.zero;
        }

        // 벽에 붙은 쪽: 벽 고정쇠 둘 + 배전함 밑 조임 너트 (전선관은 2.7 mm까지 떨리지만 눈에 띄지 않는다)
        // 고정쇠 하나·너트 하나씩 따로 만든다 (굴뚝 꾸밈과 같은 까닭: 윤곽선이 메시 가운데에서 바깥으로 민다)
        Vector3 wallDir = dirH.sqrMagnitude > 0.5f ? -dirH : -g.forward;
        wallDir.y = 0f; wallDir.Normalize();
        float gap = wallDir.x > 0.99f ? FlGenEastWall - uc.x : 0f;
        int clamps = 0;
        if (gap > r + 0.02f && gap < 0.25f)
            foreach (float y in new[] { bottom + 0.27f, bottom + 0.56f })
            {
                if (y >= topY - 0.1f) continue;
                var clamp = new PkAsm();
                PkWallClamp(clamp.Of("pkSteel"), new Vector3(uc.x, y, uc.z), Vector3.up, r, wallDir, gap, 8);
                objs += FlBuild(clamp, "FxFuseClamp" + (++clamps), g, new Vector3(uc.x, y, uc.z), false, true, ref tris);
            }
        var fix = new PkAsm();
        FlGland(fix.Of("pkSteel"), new Vector3(uc.x, topY - 0.05f, uc.z), r); // 배전함 밑(예전 상자 밑 1.36 m = 전선관 윗끝 - 5 cm)
        objs += FlBuild(fix, "FxFuseGland", g, new Vector3(uc.x, topY - 0.05f, uc.z), false, true, ref tris);
    }

    // ==== 모양 (좌표만 받는 조각들. 월드 기준 m, 축은 모두 곧은 위쪽) ====

    static Vector3 FlAt(Vector3 axis, float y) => new Vector3(axis.x, y, axis.z);
    static Vector2 FlV(float r, float h) => new Vector2(r, h);

    // 둥근 머리 리벳: c = 면 위의 자리, axis = 면 밖 쪽
    static void FlRivet(PkBuf b, Vector3 c, Vector3 axis, float rad)
    {
        PkLathe(b, c, axis, new[] { FlV(rad, 0f), FlV(rad * 0.8f, rad * 0.45f), FlV(0f, rad * 0.62f) }, 6, true);
    }

    // 연통: foot(축 위, 아래 끝)에서 top까지. 마디는 rings 높이에서 나뉜다. 맨 아랫마디는 hot(그을린 재질), 그 위는 body.
    // 마디마다 세로 맞물림 이음(가는 띠)을 다른 방향에 두고, 마디 사이에는 볼록 테 + 겹친 소매 + 리벳 넷. 첫 이음 높이를 돌려준다
    static float FlStovePipe(PkBuf body, PkBuf hot, PkBuf trim, Vector3 foot, float top, float r, List<float> rings, Vector3 right, Vector3 front)
    {
        var up = Vector3.up;
        var cuts = new List<float> { foot.y };
        foreach (float y in rings) if (y > foot.y + 0.25f && y < top - 0.2f) cuts.Add(y);
        cuts.Sort();
        cuts.Add(top);
        float[] seamDeg = { 150f, 208f, 128f, 172f }; // 앞(0)에서 오른쪽으로 잰 각: 모두 뒤쪽 반
        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            var b = i == 0 ? hot : body;
            Vector3 p0 = FlAt(foot, cuts[i]), p1 = FlAt(foot, cuts[i + 1]);
            PkTube(b, new[] { p0, p1 }, r, 16, false, false, -front);
            float a = seamDeg[i % seamDeg.Length] * Mathf.Deg2Rad;
            var d = front * Mathf.Cos(a) + right * Mathf.Sin(a);
            PkDuct(b, p0 + d * (r + 0.0005f), p1 + d * (r + 0.0005f), 0.012f, 0.004f, d);
            if (i == 0) continue;
            // 마디 이음: 아랫마디 끝의 볼록 테, 그 위를 덮는 윗마디 소매
            PkLathe(body, p0, up, new[]
            {
                FlV(r, -0.02f), FlV(r + 0.006f, -0.013f), FlV(r + 0.006f, -0.006f), FlV(r + 0.0025f, -0.001f), FlV(r + 0.0025f, 0.045f), FlV(r, 0.052f),
            }, 16, true);
            for (int k = 0; k < 4; k++)
            {
                float f = (45f + 90f * k + 20f * i) * Mathf.Deg2Rad;
                var rd = front * Mathf.Cos(f) + right * Mathf.Sin(f);
                FlRivet(trim, p0 + up * 0.03f + rd * (r + 0.0025f), rd, 0.006f);
            }
        }
        return cuts.Count > 2 ? cuts[1] : top;
    }

    // 연통 받침 테: c = 밑면 가운데, 높이 h, 바깥 반지름 R, 연통 반지름 r. 아래 반은 곧은 통(모델의 짧은 관을 가린다), 위는 연통 쪽으로 좁아진다
    static void FlCollar(PkBuf b, PkBuf trim, Vector3 c, float h, float R, float r)
    {
        var up = Vector3.up;
        float neck = r + 0.012f;
        if (R < neck + 0.012f || h < 0.03f) { PkBand(b, c + up * (h * 0.5f), up, r, h, Mathf.Max(0.006f, R - r), 16); return; }
        PkLathe(b, c, up, new[]
        {
            FlV(R, 0f), FlV(R, h * 0.55f), FlV(R - 0.01f, h * 0.55f + 0.008f), FlV(neck + 0.004f, h - 0.006f), FlV(neck, h), FlV(r, h),
        }, 16);
        for (int k = 0; k < 6; k++)
        {
            float f = PkTau * (k + 0.5f) / 6f;
            var d = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
            FlRivet(trim, c + up * (h * 0.28f) + d * R, d, 0.007f);
        }
    }

    // 댐퍼 손잡이: 관을 가로지르는 가는 축 + 양쪽 받침 고리 + 끝의 둥근 고리 손잡이. dir = 손잡이가 나오는 쪽
    static void FlDamper(PkBuf b, Vector3 c, float r, Vector3 dir)
    {
        dir.y = 0f; dir.Normalize();
        PkTube(b, new[] { c - dir * (r + 0.01f), c + dir * (r + 0.028f) }, 0.0035f, 6, true, false);
        PkBand(b, c + dir * (r + 0.003f), dir, 0.0035f, 0.008f, 0.005f, 8);
        PkBand(b, c - dir * (r + 0.003f), dir, 0.0035f, 0.008f, 0.005f, 8);
        PkTorus(b, c + dir * (r + 0.028f + 0.0125f), Vector3.Cross(dir, Vector3.up), 0.0125f, 0.0035f, 12, 5);
    }

    // 천장 테: c = 연통 축이 천장과 만나는 점. 판 + 목 테 + 볼트 넷
    static void FlCeilingPlate(PkBuf b, PkBuf trim, Vector3 c, float r, float plateR, Vector3 right, Vector3 front)
    {
        PkEscutcheon(b, c, Vector3.down, r, plateR, 0.006f, 16);
        for (int k = 0; k < 4; k++)
        {
            float f = PkTau * (k + 0.5f) / 4f;
            var d = front * Mathf.Cos(f) + right * Mathf.Sin(f);
            PkBolt(trim, c + Vector3.down * 0.006f + d * (plateR - 0.018f), Vector3.down, 0.006f, 0.004f);
        }
    }

    // 각진 덩어리 (숯): 가운데 c, 반 크기 half. 정이십면체(detail 1이면 한 번 더 쪼갠다)의 꼭짓점을 들쭉날쭉 밀고 당긴다. 면마다 각지게.
    // floorY보다 아래로는 내려가지 않는다 (바닥에 놓인 면). uvTile = 그림 한 장의 길이
    static void FlLump(PkBuf b, Vector3 c, Vector3 half, System.Random rnd, int detail, float floorY, float uvTile)
    {
        const float t = 1.618034f;
        var vs = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < vs.Count; i++) vs[i] = vs[i].normalized;
        var fs = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        for (int d = 0; d < detail; d++)
        {
            var mid = new Dictionary<long, int>();
            var next = new List<int>();
            for (int i = 0; i < fs.Count; i += 3)
            {
                int a = fs[i], bb = fs[i + 1], cc = fs[i + 2];
                int ab = FlMid(vs, mid, a, bb), bc = FlMid(vs, mid, bb, cc), ca = FlMid(vs, mid, cc, a);
                next.AddRange(new[] { a, ab, ca, bb, bc, ab, cc, ca, bc, ab, bc, ca });
            }
            fs = next;
        }
        var rot = Quaternion.Euler((float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f);
        var ps = new Vector3[vs.Count];
        for (int i = 0; i < vs.Count; i++)
        {
            var q = rot * vs[i] * (0.7f + 0.38f * (float)rnd.NextDouble());
            var p = new Vector3(c.x + q.x * half.x, c.y + q.y * half.y, c.z + q.z * half.z);
            if (p.y < floorY) p.y = floorY;
            ps[i] = p;
        }
        var off = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
        for (int i = 0; i < fs.Count; i += 3)
        {
            Vector3 p0 = ps[fs[i]], p1 = ps[fs[i + 1]], p2 = ps[fs[i + 2]];
            var n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.sqrMagnitude < 1e-14f) continue;
            n.Normalize();
            if (Vector3.Dot(n, (p0 + p1 + p2) / 3f - c) < 0f) n = -n;
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            int k = b.Add(p0, n, FlUv(p0, ax, ay, az, uvTile) + off);
            b.Add(p1, n, FlUv(p1, ax, ay, az, uvTile) + off);
            b.Add(p2, n, FlUv(p2, ax, ay, az, uvTile) + off);
            b.Tri(k, k + 1, k + 2);
        }
    }

    static int FlMid(List<Vector3> vs, Dictionary<long, int> mid, int a, int b)
    {
        long key = a < b ? (long)a * 100000 + b : (long)b * 100000 + a;
        if (mid.TryGetValue(key, out int i)) return i;
        vs.Add(((vs[a] + vs[b]) * 0.5f).normalized);
        mid[key] = vs.Count - 1;
        return vs.Count - 1;
    }

    // 면이 가장 많이 보는 축을 뺀 두 좌표로 UV를 잡는다
    static Vector2 FlUv(Vector3 p, float ax, float ay, float az, float tile)
    {
        if (ay >= ax && ay >= az) return new Vector2(p.x, p.z) / tile;
        return ax >= az ? new Vector2(p.z, p.y) / tile : new Vector2(p.x, p.y) / tile;
    }

    // 숯 바닥: 예전 상자(가운데 c, 크기 size, 물체 배율 scale) 안에 낮은 판 + 잔 숯 덩이를 두 줄로 깐다.
    // 물체가 납작하게 눌려 있어도(Tripo 화로: 높이 0.58배) 덩이가 눌려 보이지 않게 배율을 되돌려 잡는다
    static void FlCoalBed(PkBuf b, Vector3 c, Vector3 size, Vector3 scale, System.Random rnd)
    {
        float sx = Mathf.Max(0.05f, Mathf.Abs(scale.x)), sy = Mathf.Max(0.05f, Mathf.Abs(scale.y)), sz = Mathf.Max(0.05f, Mathf.Abs(scale.z));
        float W = size.x * sx, D = size.z * sz;
        float bottom = c.y - size.y * 0.5f, slabTop = bottom + size.y * 0.62f, topY = c.y + size.y * 0.5f;
        PkBox(b, new Vector3(c.x, (bottom + slabTop) * 0.5f, c.z), Quaternion.identity, new Vector3(size.x, slabTop - bottom, size.z), 0.11f);
        int cols = Mathf.Max(3, Mathf.RoundToInt(W / 0.062f)), rows = D >= 0.1f ? 2 : 1;
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                // 크기는 월드 기준으로 고르고 물체 배율로 나눈다
                float hx = (0.024f + 0.011f * (float)rnd.NextDouble()) / sx, hz = (0.023f + 0.011f * (float)rnd.NextDouble()) / sz;
                float hy = (0.013f + 0.007f * (float)rnd.NextDouble()) / sy;
                float x = c.x - size.x * 0.5f + size.x * (i + 0.5f + ((float)rnd.NextDouble() - 0.5f) * 0.3f) / cols;
                float z = c.z - size.z * 0.5f + size.z * (j + 0.5f + ((float)rnd.NextDouble() - 0.5f) * 0.24f) / rows;
                x = Mathf.Clamp(x, c.x - size.x * 0.5f + hx * 0.9f, c.x + size.x * 0.5f - hx * 0.9f);
                z = Mathf.Clamp(z, c.z - size.z * 0.5f + hz * 0.9f, c.z + size.z * 0.5f - hz * 0.9f);
                float y = Mathf.Min(slabTop + hy * 0.25f, topY - hy * 0.8f); // 꼭대기가 예전 상자 윗면을 조금만 넘는다
                FlLump(b, new Vector3(x, y, z), new Vector3(hx, hy, hz), rnd, 0, bottom, 0.11f);
            }
    }

    // 배기관(떨리는 쪽) 꾸밈: 아래 끝 조임 띠, 가운데 용접 자국, 주름 이음 아래 플랜지, 주름 이음.
    // foot = 관 아래 끝(축 위), top = 관 윗끝, belB~belT = 주름 이음 구간(없으면 같은 값), belR = 주름 마루 반지름, side = 조임 귀가 나오는 쪽
    static void FlExhaust(PkBuf steel, PkBuf dark, Vector3 foot, float top, float r, float belB, float belT, float belR, Vector3 side)
    {
        var up = Vector3.up;
        side.y = 0f; side.Normalize();
        var tan = Vector3.Cross(up, side);
        var c = FlAt(foot, foot.y + 0.024f);
        PkBand(steel, c, up, r, 0.03f, 0.004f, 12);
        var lug = c + side * (r + 0.011f);
        PkBox(steel, lug, Quaternion.LookRotation(side, up), new Vector3(0.012f, 0.024f, 0.018f));
        PkBolt(steel, lug + tan * 0.006f, tan, 0.005f, 0.004f);
        PkBolt(steel, lug - tan * 0.006f, -tan, 0.005f, 0.005f);
        float upper = Mathf.Min(top, belB);
        PkWeldRing(steel, FlAt(foot, (foot.y + upper) * 0.5f), up, r);
        float fy = upper - 0.022f;
        if (fy > foot.y + 0.15f) PkFlange(steel, FlAt(foot, fy), up, r, r + 0.022f, 0.007f, 4, 12);
        if (belT - belB > 0.08f) FlBellows(dark, steel, FlAt(foot, belB), belT - belB, r, Mathf.Max(belR, r + 0.008f) + 0.003f, side);
    }

    // 주름 이음(주름관): bas = 아래 끝(축 위), 길이 len. 양 끝은 조임 소매(조임 나사 상자 하나씩), 가운데는 둥근 주름
    static void FlBellows(PkBuf dark, PkBuf steel, Vector3 bas, float len, float r, float crest, Vector3 side)
    {
        var up = Vector3.up;
        const float cuff = 0.018f;
        float cuffR = r + 0.007f, valley = r + 0.002f, L = len - cuff * 2f;
        PkLathe(dark, bas, up, new[] { FlV(r, 0f), FlV(cuffR, 0f), FlV(cuffR, cuff), FlV(valley, cuff) }, 12);
        int n = Mathf.Max(2, Mathf.RoundToInt(L / 0.032f));
        float p = L / n;
        var prof = new List<Vector2> { FlV(valley, cuff) };
        for (int i = 0; i < n; i++)
        {
            float y = cuff + p * i;
            prof.Add(FlV(valley, y + p * 0.12f)); prof.Add(FlV(crest, y + p * 0.4f)); prof.Add(FlV(crest, y + p * 0.6f)); prof.Add(FlV(valley, y + p * 0.88f));
        }
        prof.Add(FlV(valley, cuff + L));
        PkLathe(dark, bas, up, prof.ToArray(), 12, true);
        PkLathe(dark, bas + up * (len - cuff), up, new[] { FlV(valley, 0f), FlV(cuffR, 0f), FlV(cuffR, cuff), FlV(r, cuff) }, 12);
        var rot = Quaternion.LookRotation(side, up);
        PkBox(steel, bas + up * (cuff * 0.5f) + side * (cuffR + 0.003f), rot, new Vector3(0.016f, 0.01f, 0.008f));
        PkBox(steel, bas + up * (len - cuff * 0.5f) + side * (cuffR + 0.003f), rot, new Vector3(0.016f, 0.01f, 0.008f));
    }

    // 관 둘레의 납작한 플랜지 한 장: 가운데 c, 안 반지름 inner, 바깥 반지름 R, 두께 thick. 아래쪽에 너트 bolts개 (both면 위에도 볼트 머리)
    static void FlRingFlange(PkBuf b, Vector3 c, float inner, float R, float thick, int bolts, bool both, Vector3 from)
    {
        var up = Vector3.up;
        float h = thick * 0.5f;
        PkLathe(b, c, up, new[] { FlV(inner, -h), FlV(R, -h), FlV(R, h), FlV(inner, h) }, 12);
        from.y = 0f; from.Normalize();
        var tan = Vector3.Cross(up, from);
        for (int k = 0; k < bolts; k++)
        {
            float f = PkTau * (k + 0.5f) / bolts;
            var d = from * Mathf.Cos(f) + tan * Mathf.Sin(f);
            var p = c + d * ((inner + R) * 0.5f);
            PkBolt(b, p - up * h, Vector3.down, 0.0055f, 0.005f);
            if (both) PkBolt(b, p + up * h, up, 0.0055f, 0.004f);
        }
    }

    // 유리 구간 하나: 아래 테(c, 축 위)와 위 테(높이 yTop)에 플랜지를 두르고, 그 사이를 조임 봉 셋으로 잇는다 (유리 밖 2 cm).
    // collarR = 예전 테의 반지름 (테는 그대로 남아 플랜지 가운데의 목이 된다). startDeg = 첫 봉의 각 (side에서 잰다).
    // 아래 테(lowRing)·위 테(topRing)·봉(rods)을 따로 받는다 (윤곽선 때문에 높이가 다른 테는 다른 메시에 둔다)
    static void FlGlassCage(PkBuf lowRing, PkBuf topRing, PkBuf rods, Vector3 c, float yTop, float collarR, Vector3 side, float startDeg)
    {
        var up = Vector3.up;
        const float h = 0.007f;
        float R = collarR + 0.02f, rr = collarR + 0.011f;
        var cTop = FlAt(c, yTop);
        PkLathe(lowRing, c, up, new[] { FlV(collarR - 0.003f, -h), FlV(R, -h), FlV(R, h), FlV(collarR - 0.003f, h) }, 12);
        PkLathe(topRing, cTop, up, new[] { FlV(collarR - 0.003f, -h), FlV(R, -h), FlV(R, h), FlV(collarR - 0.003f, h) }, 12);
        side.y = 0f; side.Normalize();
        var tan = Vector3.Cross(up, side);
        for (int k = 0; k < 3; k++)
        {
            float f = (startDeg + 120f * k) * Mathf.Deg2Rad;
            var d = (side * Mathf.Cos(f) + tan * Mathf.Sin(f)) * rr;
            PkTube(rods, new[] { c + d - up * (h + 0.005f), cTop + d + up * (h + 0.005f) }, 0.003f, 5, true, true);
            PkBolt(topRing, cTop + d + up * h, up, 0.006f, 0.005f);
            PkBolt(lowRing, c + d - up * h, Vector3.down, 0.006f, 0.005f);
        }
    }

    // 천장 버팀: c(축 위)의 띠에서 양옆(±side) 천장으로 벌어지는 띠쇠 둘 + 천장 발판. 발판 끝은 축에서 0.207 m.
    // band = 띠와 조임 뭉치, stays[0·1] = 띠쇠와 발판 (한쪽씩 따로)
    static void FlYoke(PkBuf band, PkBuf[] stays, Vector3 c, float r, float ceilY, Vector3 side)
    {
        var up = Vector3.up;
        side.y = 0f; side.Normalize();
        PkBand(band, c, up, r, 0.028f, 0.004f, 12);
        foreach (int s in new[] { -1, 1 })
        {
            var d = side * s;
            PkBuf b = band, st = stays[s < 0 ? 0 : 1];
            var rot = Quaternion.LookRotation(d, up);
            PkBox(b, c + d * (r + 0.009f), rot, new Vector3(0.02f, 0.024f, 0.014f));
            PkBolt(b, c + d * (r + 0.016f), d, 0.005f, 0.004f);
            var foot = FlAt(c, ceilY) + d * 0.17f;
            PkDuct(st, c + d * (r + 0.008f), foot - up * 0.006f, 0.018f, 0.004f, up);
            var plate = foot + d * 0.012f - up * 0.0035f;
            PkBox(st, plate, rot, new Vector3(0.03f, 0.007f, 0.05f));
            PkBolt(st, plate + d * 0.012f - up * 0.0035f, Vector3.down, 0.006f, 0.004f);
        }
    }

    // 빗물막이 갓: top = 갓 꼭대기(축 위), 아래로 drop만큼 내려가며 반지름 R까지 벌어지는 얇은 원뿔
    static void FlStormCollar(PkBuf b, Vector3 top, float r, float drop, float R)
    {
        PkLathe(b, top - Vector3.up * drop, Vector3.up, new[]
        {
            FlV(r + 0.001f, drop), FlV(R, 0f), FlV(R + 0.002f, 0.003f), FlV(r + 0.003f, drop + 0.003f),
        }, 12);
    }

    // 전선관 꺾임 함(ㄱ자 함): corner = 선 전선관 축과 누운 전선관 축이 만나는 점, dirH = 누운 전선관이 가는 쪽. 옆 덮개 + 나사 둘 + 조임 너트 둘
    static void FlConduitBody(PkBuf body, PkBuf steel, Vector3 corner, Vector3 dirH, float r)
    {
        var up = Vector3.up;
        var rot = Quaternion.LookRotation(dirH, up);
        var across = Vector3.Cross(up, dirH);
        float w = Mathf.Max(0.042f, r * 2f + 0.012f);
        var c = corner + dirH * 0.008f;
        PkBox(body, c, rot, new Vector3(w, 0.05f, 0.07f));
        PkBox(steel, c + across * (w * 0.5f + 0.0015f), rot, new Vector3(0.003f, 0.042f, 0.062f));
        foreach (int s in new[] { -1, 1 })
            PkBolt(steel, c + across * (w * 0.5f + 0.003f) + dirH * (s * 0.024f), across, 0.004f, 0.002f);
        PkLocknut(steel, corner + up * 0.025f, up, r);
        PkLocknut(steel, corner + dirH * 0.043f, dirH, r);
    }

    // 배전함 밑 조임 너트(전선 글랜드): c = 함 밑면과 전선관 축이 만나는 점. 육각 너트 + 아래로 좁아지는 소매
    static void FlGland(PkBuf b, Vector3 c, float r)
    {
        var up = Vector3.up;
        PkLathe(b, c - up * 0.016f, up, new[] { FlV(r + 0.0005f, 0f), FlV(r + 0.011f, 0f), FlV(r + 0.011f, 0.016f), FlV(r + 0.0005f, 0.016f) }, 6);
        PkLathe(b, c - up * 0.04f, up, new[] { FlV(r + 0.0005f, 0f), FlV(r + 0.004f, 0.002f), FlV(r + 0.007f, 0.024f) }, 10);
    }
}
