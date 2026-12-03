using System.Collections.Generic;
using UnityEngine;

// 102동 옥탑 기계실(보스 방) 껍데기 패스 (맵 리팩토링, 2026-12-04, 사용자 "보스전 쪽도 맵 퀄리티 향상" + 코드로 지은 벽·바닥·천장·배관·기둥·옥상 출입구도 맞춘다).
// Apt102BossRoom이 방을 다 짓고 TaBossRoomModels(Tripo 모델)를 부른 뒤에 한 번 부른다. 상자 벽·바닥·천장은 예전대로 두고 그 위에 겉모습만 얹는다:
//  - 벽·기둥·바닥·천장 상자의 재질을 보스 방 전용 재질로 바꾼다 (허리 높이 2색 칠, 줄눈 바닥, 널 거푸집 천장). 회색 걸레받이 상자(Skirting)는 겉모습을 뗀다
//  - 천장 보(기둥 둘이 받치는 우물 정 자), 천장 모서리 띠, 걸레받이, 기둥 모서리쇠(빗금), 서쪽 벽 전선 받침(케이블 트레이)과 제어반으로 내려오는 전선관
//  - 배관: 예전 원통 묶음(Pipes) 대신 걸이·플랜지·밸브·벽 덮개가 달린 배관 (방공호 2라운드 배관 도우미 Pk*). 자리는 예전과 같고 천장 큰 관만 보 밑으로 10 cm 내렸다
//  - 얼룩·바닥 표시(빗금 테두리, 통행 선, 배수구)·스텐실 글자 판, 옥상 출입구의 처마 테·까치발·녹물·'기계실' 글자
// 원칙: 콜라이더·빛·내비메시 볼륨을 더하거나 고치지 않는다. 예전 물체의 이름·부모·자리는 그대로다. 난수는 쓰지 않는다 (자리는 모두 적어 둔 값).
// 새 물체는 모두 BossRoom/BsShell 아래의 메시 몇 개다 (재질마다 하나: 얇은 판끼리의 겹침 검사 B14와 타격 효과의 '가까운 렌더러 찾기'에 걸리지 않게).
// 메시는 PkBuf.ToMesh가 이 씬의 메시 묶음(Apt102Meshes.asset)에 넣는다. 정점이 꼭 24개인 메시는 만들지 않는다 (FixCoplanarFaces가 상자로 보고 줄인다).
// 재질·그림은 GameSceneBuilder.Apt102BossRoomShellTex.cs의 메뉴가 미리 만든다. 없으면 함께 쓰는 예전 재질을 읽기만 하고, 알파 판(얼룩·표시·글자)은 건너뛴다.
// 자리 계산·여유 거리의 근거는 작업 노트 bossroom.md
public static partial class GameSceneBuilder
{
    // false면 예전 모습 그대로 짓는다 (전후 사진의 '전'을 뽑을 때. 스크립트를 다시 읽으면 true로 돌아온다)
    public static bool Apt102BossShell = true;

    // 그림의 칸 (u0, v0) ~ (u1, v1). v는 아래가 0
    readonly struct BsCell
    {
        public readonly float u0, v0, u1, v1;
        public BsCell(float u0, float v0, float u1, float v1) { this.u0 = u0; this.v0 = v0; this.u1 = u1; this.v1 = v1; }
    }
    // 방공호 얼룩 그림 (shell_stains, 2×2 칸)
    static readonly BsCell BsOil = new BsCell(0f, 0.5f, 0.5f, 1f), BsDrip = new BsCell(0f, 0f, 0.5f, 0.5f), BsDamp = new BsCell(0.5f, 0f, 1f, 0.5f);
    // 표시 그림 (bossroom_marks)
    static readonly BsCell BsHazard = new BsCell(0f, 0.879f, 1f, 0.996f), BsYellow = new BsCell(0f, 0.8125f, 1f, 0.875f),
        BsTyre = new BsCell(0f, 0.5f, 0.5f, 0.75f), BsDrag = new BsCell(0.5f, 0.5f, 1f, 0.75f), BsDrain = new BsCell(0f, 0f, 0.5f, 0.5f),
        BsRustA = new BsCell(0.5f, 0f, 0.75f, 0.5f), BsRustB = new BsCell(0.75f, 0f, 1f, 0.5f);
    // 글자 그림 (bossroom_stencils, 1024×512)
    static readonly BsCell BsTxtRoom = new BsCell(0f, 0.75f, 0.5f, 1f), BsTxtNo1 = new BsCell(0.5f, 0.75f, 0.75f, 1f), BsTxtNo2 = new BsCell(0.75f, 0.75f, 1f, 1f),
        BsTxtKeepOut = new BsCell(0f, 0.5f, 1f, 0.75f), BsTxtHigh = new BsCell(0f, 0.25f, 0.5f, 0.5f), BsTxtNoStack = new BsCell(0.5f, 0.25f, 1f, 0.5f),
        BsTxtLift = new BsCell(0f, 0f, 1f, 0.25f);

    const float BsPipeDrop = 0.45f;   // 천장 큰 관의 가운데: 천장에서 45 cm 아래 (예전 35 cm. 보 밑면 30 cm 아래로 지나가게)
    const float BsBeamDepth = 0.3f, BsBeamHalf = 0.2f, BsBeamAt = 2.5f; // 보: 깊이 30 cm · 폭 40 cm, 가운데에서 ±2.5 m (기둥 자리)

    // 방의 안쪽 치수 (월드)
    class BsDim { public float x0, x1, z0, z1, y, top, cx, cz; }

    static BsDim BsRoomDim()
    {
        var c = BossRoomCentre;
        return new BsDim { cx = c.x, cz = c.z, y = c.y, top = c.y + BossRoomHeight, x0 = c.x - BossRoomHalfX, x1 = c.x + BossRoomHalfX, z0 = c.z - BossRoomHalfZ, z1 = c.z + BossRoomHalfZ };
    }

    static void Apt102BossRoomShell(Transform room)
    {
        if (room == null) return;
        const string tag = "[GameSceneBuilder] Apt102 보스 방 껍데기: ";
        if (!Apt102BossShell) { Debug.Log(tag + "꺼짐 (Apt102BossShell = false, 예전 모습 그대로)"); return; }
        bool piped = false;
        try
        {
            string lost = BsMaterialsBegin();
            if (lost.Length > 0) Debug.LogWarning(tag + "재질 파일이 없어 예전 재질로 대신하고 얼룩·표시·글자 판은 건너뛴다 (메뉴 '보스 방 껍데기 그림·재질 만들기 (102동)'을 먼저): " + lost);
            // 배관 도우미의 세는 값은 방공호 생성과 함께 쓴다 (그쪽도 패스를 시작할 때 비운다): 메시 이름이 실행마다 같게 여기서도 비우고 시작한다
            kPkMeshes.Clear();
            kPkParts = kPkHangers = kPkJoints = kPkPlates = kPkClips = kPkBoxes = kPkValves = 0;
            var d = BsRoomDim();
            var origin = new Vector3(d.cx, d.y, d.cz);
            var g = Group("BsShell", room, Vector3.zero);
            int swapped = 0, stripped = 0;
            BsStage(tag, "상자 재질 바꾸기", () => swapped = BsSurfaces(room, out stripped));
            BsStage(tag, "보·띠·모서리쇠·전선 받침 만들기", () =>
            {
                var asm = new PkAsm();
                BsStructure(asm, d);
                asm.Build("BsRoom", g, origin);
            });
            // 배관: 다 쌓은 뒤에 한 번에 만든다. 도중에 멈추면 예전 원통 배관으로 짓는다
            piped = BsStage(tag, "배관 만들기", () =>
            {
                var asm = new PkAsm();
                BsPipes(asm, d);
                asm.Build("BsPipes", g, origin);
            });
            if (!piped) BossRoomCodePipes(room);
            BsStage(tag, "얼룩·표시·글자 판 만들기", () =>
            {
                var asm = new PkAsm();
                BsDecals(asm, d);
                asm.Build("BsDecal", g, origin, false);
            });
            var roofDoor = room.Find("MachineRoomDoor");
            if (roofDoor != null)
                BsStage(tag, "옥상 출입구 꾸밈 만들기", () =>
                {
                    PkAsm solid = new PkAsm(), flat = new PkAsm();
                    BsRoofDoor(solid, flat, roofDoor);
                    solid.Build("BsRoof", g, roofDoor.position);
                    flat.Build("BsRoofDecal", g, roofDoor.position, false);
                });
            int bad = PkCheckMeshes(out int tris);
            Debug.Log(tag + $"재질 바꾼 상자 {swapped} · 겉모습 뗀 걸레받이 {stripped}, 물체 {kPkParts}개 · 메시 {kPkMeshes.Count}개 · 삼각형 {tris}, 걸이·고정쇠 {kPkHangers} · 이음 {kPkJoints} · 벽 덮개 {kPkPlates} · 밸브 {kPkValves}, 메시 문제 {bad}"
                + (piped ? "" : " — 배관은 예전 원통"));
        }
        catch (System.Exception e)
        {
            // 겉모습 패스 때문에 102동 생성이 통째로 멈추지 않게: 오류만 남기고, 배관이 없으면 예전 원통으로 짓는다
            Debug.LogError(tag + "패스가 도중에 멈춤 (지은 데까지만 남는다) — " + e);
            if (!piped && room.Find("Pipes") == null) BsStage(tag, "예전 원통 배관 짓기", () => BossRoomCodePipes(room));
        }
        finally { BsMaterialsEnd(); }
    }

    // Tripo 보스 방 모델(TaBossRoomModels)이 이미 놓였는가: 방 묶음 아래 어디든 그 다섯 모델의 받침이 있으면 true
    static bool BsTripoPlaced(Transform room)
    {
        if (room == null) return false;
        foreach (var t in room.GetComponentsInChildren<Transform>(true))
            foreach (var id in BrIds)
                if (t.name == "Tripo_" + id) return true;
        return false;
    }

    // 철문 둘: Tripo 문 받침은 문 묶음 아래(문짝 옆)에 놓이는데, 조준 윤곽선(InteractOutline)은 상호작용 물체(문짝 Leaf) 아래의 메시에만 붙는다.
    // 문짝의 겉모습이 지워졌으면 받침을 문짝의 자식으로 옮긴다 (자리·크기 그대로: 문짝은 배율 1이고 돌지 않는다. 받침에는 콜라이더가 없다)
    static void BsDoorOutline(Transform room)
    {
        if (room == null) return;
        foreach (var gname in new[] { "ExitDoor", "MachineRoomDoor" })
        {
            var g = room.Find(gname);
            var leaf = g != null ? g.Find("Leaf") : null;
            var holder = g != null ? g.Find("Tripo_" + BrDoorId) : null;
            if (leaf == null || holder == null || leaf.GetComponent<MeshRenderer>() != null) continue;
            holder.SetParent(leaf, true);
        }
    }

    // 한 단계가 멈춰도 나머지는 짓는다
    static bool BsStage(string tag, string what, System.Action body)
    {
        try { body(); return true; }
        catch (System.Exception e)
        {
            Debug.LogError(tag + what + " 도중에 멈춤 — " + e);
            return false;
        }
    }

    // 재질 열쇠가 없으면(알파 판 재질 파일 없음) 버려지는 통을 준다: 그 판은 만들어지지 않는다
    static PkBuf BsBuf(PkAsm asm, string key) => M.ContainsKey(key) ? asm.Of(key) : new PkBuf();

    // ---------- 메시 조각 ----------

    // 볼록 다각형 한 장 (평평한 법선, hint 쪽이 바깥)
    static void BsPoly(PkBuf b, Vector3[] p, Vector2[] uv, Vector3 hint)
    {
        var nrm = Vector3.zero;
        for (int i = 1; i + 1 < p.Length; i++) nrm += Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]);
        if (nrm.sqrMagnitude < 1e-14f) return;
        if (Vector3.Dot(nrm, hint) < 0f) nrm = -nrm;
        int first = b.Add(p[0], nrm, uv[0]);
        for (int i = 1; i < p.Length; i++) b.Add(p[i], nrm, uv[i]);
        for (int i = 1; i + 1 < p.Length; i++) b.Tri(first, first + i, first + i + 1);
    }

    // 단면(볼록 다각형)을 a에서 e까지 곧게 뽑은 띠. 단면 좌표 = (outDir 쪽 거리, 위쪽 높이). hidden[i]면 i번째 변의 면은 만들지 않는다. UV는 m / tile
    static void BsStrip(PkBuf b, Vector3 a, Vector3 e, Vector3 outDir, Vector2[] prof, bool[] hidden, float tile, bool caps)
    {
        var axis = e - a;
        float len = axis.magnitude;
        if (len < 0.01f) return;
        var dir = axis / len;
        outDir = outDir.normalized;
        var center = Vector2.zero;
        foreach (var p in prof) center += p;
        center /= prof.Length;
        System.Func<Vector2, float, Vector3> at = (p, s) => a + dir * s + outDir * p.x + Vector3.up * p.y;
        float run = 0f;
        for (int i = 0; i < prof.Length; i++)
        {
            Vector2 p0 = prof[i], p1 = prof[(i + 1) % prof.Length];
            float edge = (p1 - p0).magnitude;
            if (edge > 1e-5f && !(hidden != null && hidden[i]))
            {
                var mid = (p0 + p1) * 0.5f - center;
                BsPoly(b, new[] { at(p0, 0f), at(p1, 0f), at(p1, len), at(p0, len) },
                    new[] { new Vector2(0f, run / tile), new Vector2(0f, (run + edge) / tile), new Vector2(len / tile, (run + edge) / tile), new Vector2(len / tile, run / tile) },
                    outDir * mid.x + Vector3.up * mid.y);
            }
            run += edge;
        }
        if (!caps) return;
        foreach (float s in new[] { 0f, len })
        {
            var pts = new Vector3[prof.Length];
            var uvs = new Vector2[prof.Length];
            for (int i = 0; i < prof.Length; i++) { pts[i] = at(prof[i], s); uvs[i] = prof[i] / tile; }
            BsPoly(b, pts, uvs, s == 0f ? -dir : dir);
        }
    }

    // 그림 판 한 장: center에 놓이고 normal 쪽을 본다 (lift만큼 면에서 띄운다). up = 그림의 위쪽. 그림의 오른쪽 = 그 면을 마주 본 사람의 오른쪽 (글자가 바로 읽힌다)
    static void BsQuad(PkBuf b, Vector3 center, Vector3 normal, Vector3 up, float w, float h, BsCell c, float lift)
    {
        normal = normal.normalized;
        var right = Vector3.Cross(normal, up);
        if (right.sqrMagnitude < 1e-8f) return;
        right = right.normalized;
        var up2 = Vector3.Cross(right, normal).normalized;
        Vector3 o = center + normal * lift, dx = right * (w * 0.5f), dy = up2 * (h * 0.5f);
        BsPoly(b, new[] { o - dx - dy, o + dx - dy, o + dx + dy, o - dx + dy },
            new[] { new Vector2(c.u0, c.v0), new Vector2(c.u1, c.v0), new Vector2(c.u1, c.v1), new Vector2(c.u0, c.v1) }, normal);
    }

    // 줄: a → e를 따라 폭 width의 그림 판을 cellMeters(칸 한 장의 길이)마다 끊어 깐다. 칸의 가로가 줄 방향이다
    static void BsRun(PkBuf b, Vector3 a, Vector3 e, Vector3 normal, float width, BsCell c, float cellMeters, float lift)
    {
        var dir = e - a;
        float len = dir.magnitude;
        if (len < 0.01f) return;
        dir = dir / len;
        var up = Vector3.Cross(dir, normal.normalized);
        for (float s = 0f; s < len - 0.005f; s += cellMeters)
        {
            float l = Mathf.Min(cellMeters, len - s);
            BsQuad(b, a + dir * (s + l * 0.5f), normal, up, l, width, new BsCell(c.u0, c.v0, c.u0 + (c.u1 - c.u0) * l / cellMeters, c.v1), lift);
        }
    }

    // ---------- 1. 상자의 재질 ----------

    // 벽·기둥·바닥·천장 상자의 재질을 보스 방 전용으로 바꾸고 (파일을 불러온 것만), 회색 걸레받이 상자의 겉모습을 뗀다. 바꾼 수를 돌려준다 (stripped = 뗀 걸레받이 수).
    // 상자의 이름·자리·콜라이더는 그대로다. Tripo 형광등이 높이를 재는 Ceiling의 렌더러도 그대로 남는다
    static int BsSurfaces(Transform room, out int stripped)
    {
        int n = 0;
        stripped = 0;
        bool wall = kBsLoaded.Contains("bsWall"), floor = kBsLoaded.Contains("bsFloor"), ceil = kBsLoaded.Contains("bsCeil");
        foreach (Transform t in room)
        {
            var r = t.GetComponent<MeshRenderer>();
            if (r == null) continue;
            string name = t.name;
            if (wall && (name.StartsWith("Wall_") || name == "Pillar")) { r.sharedMaterial = M["bsWall"]; n++; }
            else if (floor && name == "Floor") { r.sharedMaterial = M["bsFloor"]; n++; }
            else if (ceil && name == "Ceiling") { r.sharedMaterial = M["bsCeil"]; n++; }
            else if (wall && name == "Skirting")
            {
                // 높이 90 cm 회색 띠: 벽의 아래쪽 칠이 대신한다 (콜라이더 없는 장식이었다. 물체는 남긴다)
                var mf = t.GetComponent<MeshFilter>();
                Object.DestroyImmediate(r);
                if (mf != null) Object.DestroyImmediate(mf);
                stripped++;
            }
        }
        return n;
    }

    // ---------- 2. 보·천장 띠·걸레받이·기둥 모서리쇠·전선 받침 ----------

    static void BsStructure(PkAsm asm, BsDim d)
    {
        PkBuf conc = asm.Of("bsCeil"), plinth = asm.Of("bsBase"), steel = asm.Of("bsSteel"), cable = asm.Of("bsCable");
        var marks = BsBuf(asm, "bsMarks");
        const float tile = 3f; // 콘크리트 재질은 상자와 같이 3 m에 한 장
        float bx0 = d.cx - BsBeamAt, bx1 = d.cx + BsBeamAt;

        // 천장 보: 남북 둘은 통으로, 동서 둘은 그 사이를 세 토막으로 (만나는 자리의 밑면이 겹치지 않게). 기둥 둘이 만나는 자리 둘을 받친다.
        // 밑면 3.9 m. 형광등(가장 가까운 것이 보 옆면에서 21 cm)·빛(그림자 없는 점광)·웨이브 자리 위 어디에도 걸리지 않는다
        float bd = BsBeamDepth, bh = BsBeamHalf, ch = 0.03f;
        var beam = new[] { new Vector2(-bh, 0f), new Vector2(-bh, -bd + ch), new Vector2(-bh + ch, -bd), new Vector2(bh - ch, -bd), new Vector2(bh, -bd + ch), new Vector2(bh, 0f) };
        var beamHidden = new[] { false, false, false, false, false, true };
        foreach (float x in new[] { bx0, bx1 })
            BsStrip(conc, new Vector3(x, d.top, d.z0), new Vector3(x, d.top, d.z1), Vector3.right, beam, beamHidden, tile, false);
        float lap = ch + 0.002f; // 남북 보의 깎은 밑모서리(3 cm) 속까지 들어간다: 토막 끝의 열린 단면이 그 세모 틈으로 보이지 않게
        float[] cut = { d.x0, bx0 - bh + lap, bx0 + bh - lap, bx1 - bh + lap, bx1 + bh - lap, d.x1 };
        foreach (float z in new[] { d.cz - BsBeamAt, d.cz + BsBeamAt })
            for (int k = 0; k < cut.Length; k += 2)
                BsStrip(conc, new Vector3(cut[k], d.top, z), new Vector3(cut[k + 1], d.top, z), Vector3.forward, beam, beamHidden, tile, false);

        // 천장 모서리 띠 (7 cm 빗면)
        const float cs = 0.07f;
        var cove = new[] { new Vector2(0f, 0f), new Vector2(0f, -cs), new Vector2(cs, 0f) };
        var coveHidden = new[] { true, false, true };
        BsStrip(conc, new Vector3(d.x0, d.top, d.z1), new Vector3(d.x1, d.top, d.z1), Vector3.back, cove, coveHidden, tile, false);
        BsStrip(conc, new Vector3(d.x0, d.top, d.z0), new Vector3(d.x1, d.top, d.z0), Vector3.forward, cove, coveHidden, tile, false);
        BsStrip(conc, new Vector3(d.x0, d.top, d.z0), new Vector3(d.x0, d.top, d.z1), Vector3.right, cove, coveHidden, tile, false);
        BsStrip(conc, new Vector3(d.x1, d.top, d.z0), new Vector3(d.x1, d.top, d.z1), Vector3.left, cove, coveHidden, tile, false);

        // 걸레받이 (높이 12 cm · 두께 2.5 cm, 윗모서리 깎음). 철문·중계기함·제어반 자리는 끊는다
        const float sd = 0.025f, sh = 0.12f, sc = 0.012f;
        var skirt = new[] { new Vector2(0f, 0f), new Vector2(sd, 0f), new Vector2(sd, sh - sc), new Vector2(sd - sc, sh), new Vector2(0f, sh) };
        var skirtHidden = new[] { true, false, false, false, true };
        System.Action<Vector3, Vector3, Vector3> Skirt = (a, e, outDir) => BsStrip(plinth, a, e, outDir, skirt, skirtHidden, tile, true);
        Skirt(new Vector3(d.x0, d.y, d.z1), new Vector3(d.cx - 0.55f, d.y, d.z1), Vector3.back);       // 북쪽 벽: 중계기함(폭 0.9) 양옆
        Skirt(new Vector3(d.cx + 0.55f, d.y, d.z1), new Vector3(d.x1, d.y, d.z1), Vector3.back);
        Skirt(new Vector3(d.x0, d.y, d.z0), new Vector3(d.cx - 0.68f, d.y, d.z0), Vector3.forward);    // 남쪽 벽: 철문 틀(폭 1.32) 양옆
        Skirt(new Vector3(d.cx + 0.68f, d.y, d.z0), new Vector3(d.x1, d.y, d.z0), Vector3.forward);
        Skirt(new Vector3(d.x0, d.y, d.z0), new Vector3(d.x0, d.y, d.cz - 4.42f), Vector3.right);      // 서쪽 벽: 제어반 둘(z -4.4~-2.6, 3.0~4.6) 사이
        Skirt(new Vector3(d.x0, d.y, d.cz - 2.58f), new Vector3(d.x0, d.y, d.cz + 2.98f), Vector3.right);
        Skirt(new Vector3(d.x0, d.y, d.cz + 4.62f), new Vector3(d.x0, d.y, d.z1), Vector3.right);
        Skirt(new Vector3(d.x1, d.y, d.z0), new Vector3(d.x1, d.y, d.z1), Vector3.left);

        // 기둥 모서리쇠: 네 모서리에 ㄱ자 강판 (높이 1.5 m, 두께 4 mm)과 그 위 빗금 칠. 기둥 면에서 6 mm 안쪽으로만 나온다
        foreach (int s in new[] { -1, 1 })
        {
            float px = d.cx + s * BsBeamAt, pz = d.cz + s * BsBeamAt;
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    PkBox(steel, new Vector3(px + sx * 0.302f, d.y + 0.75f, pz + sz * 0.267f), Quaternion.identity, new Vector3(0.004f, 1.5f, 0.074f));
                    PkBox(steel, new Vector3(px + sx * 0.265f, d.y + 0.75f, pz + sz * 0.302f), Quaternion.identity, new Vector3(0.07f, 1.5f, 0.004f));
                    BsRun(marks, new Vector3(px + sx * 0.304f, d.y + 0.015f, pz + sz * 0.267f), new Vector3(px + sx * 0.304f, d.y + 1.485f, pz + sz * 0.267f), new Vector3(sx, 0f, 0f), 0.07f, BsHazard, 0.56f, 0.0015f);
                    BsRun(marks, new Vector3(px + sx * 0.265f, d.y + 0.015f, pz + sz * 0.304f), new Vector3(px + sx * 0.265f, d.y + 1.485f, pz + sz * 0.304f), new Vector3(0f, 0f, sz), 0.07f, BsHazard, 0.56f, 0.0015f);
                }
        }

        // 서쪽 벽 전선 받침 (사다리꼴 케이블 트레이, 밑 3.3 m · 벽에서 7~33 cm): 남쪽 벽에서 들어와 제어반 둘 위를 지나 z 4.95에서 벽으로 들어간다.
        // 형광등(가장 가까운 것 x 195.4)·빛에서 멀고 보 밑면(3.9 m)·큰 관(밑 3.66 m)보다 낮다
        float tx = d.x0 + 0.2f, ty = d.y + 3.3f, tz0 = d.z0, tz1 = d.cz + 4.95f;
        // 옆판 둘. 벽 쪽(서쪽) 옆판은 전선이 벽으로 꺾여 들어가는 자리 앞(27 cm)에서 끝난다
        foreach (int s in new[] { -1, 1 })
            PkDuct(steel, new Vector3(tx + s * 0.13f, ty + 0.03f, tz0), new Vector3(tx + s * 0.13f, ty + 0.03f, s < 0 ? tz1 - 0.27f : tz1), 0.012f, 0.06f, Vector3.up);
        for (float z = tz0 + 0.15f; z < tz1 - 0.05f; z += 0.3f)
            PkDuct(steel, new Vector3(tx - 0.13f, ty + 0.012f, z), new Vector3(tx + 0.13f, ty + 0.012f, z), 0.03f, 0.012f, Vector3.up);
        PkBox(steel, new Vector3(tx, ty + 0.035f, d.z0 + 0.004f), Quaternion.identity, new Vector3(0.32f, 0.13f, 0.008f)); // 남쪽 벽을 뚫고 들어오는 자리의 테
        // 까치발: 팔 + 벽 판 + 빗대
        foreach (float bz in new[] { -5.2f, -3.6f, -2.0f, -0.4f, 1.0f, 2.8f, 4.4f })
        {
            float z = d.cz + bz;
            PkBox(steel, new Vector3(d.x0 + 0.17f, ty - 0.02f, z), Quaternion.identity, new Vector3(0.34f, 0.04f, 0.04f));
            PkBox(steel, new Vector3(d.x0 + 0.004f, ty - 0.11f, z), Quaternion.identity, new Vector3(0.008f, 0.26f, 0.07f));
            PkDuct(steel, new Vector3(d.x0 + 0.01f, ty - 0.22f, z), new Vector3(d.x0 + 0.3f, ty - 0.04f, z), 0.025f, 0.025f, Vector3.forward);
        }
        // 전선 셋 (검은 고무 피복): 받침 위에 누워 가다 북쪽 끝에서 벽으로 곧게 꺾여 들어간다 (벽 쪽 전선부터 8 cm 간격: 서로 지나치지 않는다)
        float[] cr = { 0.016f, 0.02f, 0.013f }, cxs = { -0.07f, 0f, 0.075f };
        for (int k = 0; k < 3; k++)
        {
            float x = tx + cxs[k], y = ty + 0.02f + cr[k];
            float zc = tz1 - 0.2f + 0.08f * k;
            PkTube(cable, PkPath(new[] { new Vector3(x, y, tz0), new Vector3(x, y, zc), new Vector3(d.x0 - 0.01f, y, zc) }, 0.05f), cr[k], 8);
        }
        // 제어반으로 내려오는 전선관 (강관 지름 2.8 cm): 제어반 윗면(2.0 m) 안쪽으로 들어간다. 제어반 상자의 발자국 안이라 걷는 자리로 나오지 않는다
        foreach (float cz in new[] { -4.15f, -2.85f, 3.25f, 4.35f })
        {
            var top = new Vector3(tx - 0.07f, ty + 0.01f, d.cz + cz);
            var foot = new Vector3(tx - 0.07f, d.y + 1.97f, d.cz + cz);
            PkTube(steel, new[] { top, foot }, 0.014f, 8);
            PkLocknut(steel, new Vector3(foot.x, d.y + 2.0f, foot.z), Vector3.up, 0.014f);
        }
    }

    // ---------- 3. 배관 ----------

    // 자리는 예전 원통 배관(BossRoomCodePipes)과 같다. 달라진 것:
    //  - 천장 큰 관(z +1.5)은 보 밑으로 지나가게 10 cm 내렸다 (가운데 3.75 m, 밑 3.66 m)
    //  - 서쪽 벽 아래 가는 관은 제어반 상자 속을 지나가던 토막을 없애고, 제어반 사이와 북쪽 끝에서 벽으로 꺾여 들어간다. 허공에서 끝나던 관 끝은 벽·천장 덮개로 마감
    //  - 물탱크로 내려오는 관은 탱크 지붕(Tripo 모델: 가운데 2.42 m · 판넬 골 2.385 m, 상자면 2.6 m) 가운데로 들어간다. 맨홀(가운데에서 0.6 m 옆)과 겹치지 않는다
    static void BsPipes(PkAsm asm, BsDim d)
    {
        PkBuf paint = asm.Of("bsPipe"), steel = asm.Of("bsSteel"), wheel = asm.Of("bsValve");
        float py = d.top - BsPipeDrop, mz = d.cz + 1.5f;
        const float rMain = 0.09f, rRise = 0.07f;

        // 천장 큰 관: 서쪽 벽 → 동쪽 벽
        PkTube(paint, new[] { new Vector3(d.x0, py, mz), new Vector3(d.x1, py, mz) }, rMain, 16);
        PkEscutcheon(steel, new Vector3(d.x0, py, mz), Vector3.right, rMain, 0.15f);
        PkEscutcheon(steel, new Vector3(d.x1, py, mz), Vector3.left, rMain, 0.15f);
        // 걸이: 보(x ±2.5, 폭 0.4)와 탱크 갈림(x ±5)을 피한 자리
        foreach (float hx in new[] { -6.8f, -3.6f, -1.0f, 1.8f, 3.8f, 6.6f }) PkHanger(steel, new Vector3(d.cx + hx, py, mz), Vector3.right, rMain, d.top);
        foreach (float fx in new[] { -3.0f, 0.2f }) PkFlange(steel, new Vector3(d.cx + fx, py, mz), Vector3.right, rMain, 0.13f);
        foreach (float wx in new[] { -6.2f, 1.2f, 7.2f }) PkWeldRing(paint, new Vector3(d.cx + wx, py, mz), Vector3.right, rMain);

        // 물탱크 둘: 큰 관의 갈림(티) → 밸브 → 탱크 지붕
        for (int k = 0; k < 2; k++)
        {
            float tx = d.cx + (k == 0 ? -5f : 5f), tz = d.cz + (k == 0 ? 1.5f : -1.5f);
            var roof = new Vector3(tx, d.y + 2.30f, tz); // 지붕 속 8~12 cm (품질 단계마다 지붕 높이가 조금 달라도 끝이 보이지 않게. 상자 탱크면 윗면 30 cm 속)
            PkCoupling(steel, new Vector3(tx, py, mz), Vector3.right, rMain, 0.26f, 0.012f, 16); // 티 몸통
            if (k == 0)
            {
                // 서쪽 탱크는 큰 관 바로 밑이다: 곧게 내려온다
                PkTube(paint, new[] { new Vector3(tx, py, tz), roof }, rRise, 14);
                PkCoupling(steel, new Vector3(tx, py - 0.14f, tz), Vector3.up, rRise, 0.05f, 0.012f, 14);
            }
            else
            {
                // 동쪽 탱크는 큰 관에서 3 m 남쪽: 천장 밑으로 가지 관이 와서 굽어 내려온다
                PkTube(paint, PkPath(new[] { new Vector3(tx, py, mz), new Vector3(tx, py, tz), roof }, 0.2f), rRise, 14);
                PkCoupling(steel, new Vector3(tx, py, mz - 0.14f), Vector3.forward, rRise, 0.05f, 0.012f, 14);
                foreach (float hz in new[] { -0.6f, 0.6f }) PkHanger(steel, new Vector3(tx, py, d.cz + hz), Vector3.forward, rRise, d.top);
            }
            // 게이트 밸브 (대와 핸드휠은 남쪽 = 철문 쪽을 본다. 끝이 관에서 26 cm: 탱크 발자국 안)
            PkGateValve(steel, wheel, new Vector3(tx, d.y + 3.05f, tz), Vector3.up, rRise, Vector3.back, 0.115f, 0.075f);
            // 탱크 지붕의 받침 테와 그 위 플랜지
            PkLathe(steel, new Vector3(tx, d.y + 2.36f, tz), Vector3.up, new[] { new Vector2(0.17f, 0f), new Vector2(0.17f, 0.125f), new Vector2(0.15f, 0.14f), new Vector2(rRise, 0.14f) }, 16); // 밑은 지붕 골(2.385)보다 낮다: 뜨지 않는다
            PkFlange(steel, new Vector3(tx, d.y + 2.64f, tz), Vector3.up, rRise, 0.115f, 0.009f, 6, 14);
        }

        // 서쪽 벽 아래 가는 관 (지름 10 cm, 바닥에서 0.4 m, 벽에서 15 cm): 제어반 사이 토막 + 북쪽 끝 토막(천장으로 올라간다)
        {
            const float r = 0.05f;
            float x = d.x0 + 0.15f, y = d.y + 0.4f;
            PkTube(paint, PkPath(new[] { new Vector3(d.x0, y, d.cz - 2.35f), new Vector3(x, y, d.cz - 2.35f), new Vector3(x, y, d.cz + 2.75f), new Vector3(d.x0, y, d.cz + 2.75f) }, 0.1f), r, 12);
            PkEscutcheon(steel, new Vector3(d.x0, y, d.cz - 2.35f), Vector3.right, r, 0.085f);
            PkEscutcheon(steel, new Vector3(d.x0, y, d.cz + 2.75f), Vector3.right, r, 0.085f);
            foreach (float cz in new[] { -1.3f, 0.2f, 1.7f }) PkWallClamp(steel, new Vector3(x, y, d.cz + cz), Vector3.forward, r, Vector3.left, 0.15f);
            PkCoupling(steel, new Vector3(x, y, d.cz - 0.5f), Vector3.forward, r);

            float zn = d.cz + 5.7f;
            PkTube(paint, PkPath(new[] { new Vector3(d.x0, y, d.cz + 4.85f), new Vector3(x, y, d.cz + 4.85f), new Vector3(x, y, zn), new Vector3(x, d.top, zn) }, 0.1f), r, 12);
            PkEscutcheon(steel, new Vector3(d.x0, y, d.cz + 4.85f), Vector3.right, r, 0.085f);
            PkEscutcheon(steel, new Vector3(x, d.top, zn), Vector3.down, r, 0.085f);
            foreach (float h in new[] { 1.5f, 3.0f }) PkWallClamp(steel, new Vector3(x, d.y + h, zn), Vector3.up, r, Vector3.left, 0.15f);
            PkCoupling(steel, new Vector3(x, d.y + 2.2f, zn), Vector3.up, r);
        }

        // 동쪽 벽 위 관 (지름 12 cm, 2.8 m, 벽에서 15 cm): 양 끝이 벽으로 꺾여 들어간다
        {
            const float r = 0.06f;
            float x = d.x1 - 0.15f, y = d.y + 2.8f;
            PkTube(paint, PkPath(new[] { new Vector3(d.x1, y, d.cz - 5.7f), new Vector3(x, y, d.cz - 5.7f), new Vector3(x, y, d.cz + 3.8f), new Vector3(d.x1, y, d.cz + 3.8f) }, 0.1f), r, 12);
            PkEscutcheon(steel, new Vector3(d.x1, y, d.cz - 5.7f), Vector3.left, r, 0.1f);
            PkEscutcheon(steel, new Vector3(d.x1, y, d.cz + 3.8f), Vector3.left, r, 0.1f);
            foreach (float cz in new[] { -4.6f, -2.8f, -0.4f, 0.9f, 2.6f }) PkWallClamp(steel, new Vector3(x, y, d.cz + cz), Vector3.forward, r, Vector3.right, 0.15f);
            PkFlange(steel, new Vector3(x, y, d.cz - 3.6f), Vector3.forward, r, 0.095f, 0.008f, 6, 14);
            PkCoupling(steel, new Vector3(x, y, d.cz + 1.8f), Vector3.forward, r);
        }
    }

    // ---------- 4. 얼룩·바닥 표시·글자 (알파 판) ----------

    // 바닥 판은 3~4.5 mm, 벽 판은 3~5 mm 띄운다 (얼룩 < 기름 < 표시 < 글자 차례로 겹친다). 모두 콜라이더 없는 판이라 걷는 자리·웨이브 자리를 막지 않는다
    static void BsDecals(PkAsm asm, BsDim d)
    {
        PkBuf stain = BsBuf(asm, "bsStain"), oil = BsBuf(asm, "bsOil"), marks = BsBuf(asm, "bsMarks"), text = BsBuf(asm, "bsStencil");
        const float lStain = 0.003f, lOil = 0.0035f, lMark = 0.004f, lText = 0.0045f;
        Vector3 up = Vector3.up, n = Vector3.forward;
        System.Func<float, float, Vector3> F = (x, z) => new Vector3(d.cx + x, d.y, d.cz + z);            // 바닥 위 점 (가운데 기준)
        System.Func<float, Vector3> Dir = deg => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0f, Mathf.Cos(deg * Mathf.Deg2Rad));

        // --- 바닥 ---
        // 권상기 둘레의 노랑·검정 빗금 테두리 (권상기 받침에서 30 cm 밖, 벽에 닿는 ㄴ자)
        float hx = d.x1 - 2.7f, hz = d.z1 - 2.1f;
        BsRun(marks, new Vector3(hx - 0.06f, d.y, hz), new Vector3(d.x1 - 0.02f, d.y, hz), up, 0.12f, BsHazard, 0.96f, lMark);
        BsRun(marks, new Vector3(hx, d.y, hz + 0.06f), new Vector3(hx, d.y, d.z1 - 0.02f), up, 0.12f, BsHazard, 0.96f, lMark);
        // 철문에서 방 가운데로 가는 통행 선 둘 (폭 1.6 m)
        foreach (int s in new[] { -1, 1 })
            BsRun(marks, F(s * 0.8f, -5.9f), F(s * 0.8f, -0.8f), up, 0.08f, BsYellow, 1.28f, lMark);
        // 제어반 앞 '적치 금지' 칸 (제어반에서 1 m)
        foreach (var pz in new[] { new Vector2(-4.4f, -2.6f), new Vector2(3.0f, 4.6f) })
        {
            float xa = d.x0 + 0.56f, xb = d.x0 + 1.5f;
            BsRun(marks, new Vector3(xb, d.y, d.cz + pz.x - 0.04f), new Vector3(xb, d.y, d.cz + pz.y + 0.04f), up, 0.08f, BsYellow, 1.28f, lMark);
            BsRun(marks, new Vector3(xa, d.y, d.cz + pz.x), new Vector3(xb - 0.04f, d.y, d.cz + pz.x), up, 0.08f, BsYellow, 1.28f, lMark);
            BsRun(marks, new Vector3(xa, d.y, d.cz + pz.y), new Vector3(xb - 0.04f, d.y, d.cz + pz.y), up, 0.08f, BsYellow, 1.28f, lMark);
            BsQuad(text, new Vector3(d.x0 + 1.03f, d.y, d.cz + (pz.x + pz.y) * 0.5f), up, Vector3.left, 1.0f, 0.25f, BsTxtNoStack, lText); // 방 안쪽(동쪽)에서 읽는다
        }
        // 물탱크 옆 배수구 덮개 (덮개 31 cm + 둘레 젖은 자국)
        BsQuad(marks, F(-3.25f, 1.5f), up, n, 0.5f, 0.5f, BsDrain, lMark);
        BsQuad(marks, F(3.25f, -1.5f), up, n, 0.5f, 0.5f, BsDrain, lMark);
        // 흐린 바퀴 자국·끌린 자국 (철문 앞, 권상기 가는 길, 방 가운데). 기둥·배수구 자리는 비킨다
        BsQuad(marks, F(1.7f, -3.2f), up, Dir(20f), 2.4f, 1.2f, BsTyre, lMark);
        BsQuad(marks, F(4.6f, 3.0f), up, Dir(-35f), 2.0f, 1.0f, BsDrag, lMark);
        BsQuad(marks, F(-1.6f, -0.4f), up, Dir(80f), 1.8f, 0.9f, BsDrag, lMark);
        // 젖은 얼룩 (배수구 쪽으로) · 기름 (권상기 앞·옆, 물탱크 발치)
        BsQuad(stain, F(-3.6f, 2.2f), up, n, 1.3f, 1.1f, BsDamp, lStain);
        BsQuad(stain, F(3.5f, -2.3f), up, Vector3.right, 1.2f, 1.0f, BsDamp, lStain);
        BsQuad(stain, new Vector3(d.x0 + 0.5f, d.y, d.cz - 2.3f), up, n, 0.9f, 0.8f, BsDamp, lStain);
        BsQuad(oil, new Vector3(d.x1 - 1.3f, d.y, d.z1 - 2.4f), up, n, 1.0f, 0.7f, BsOil, lOil);
        BsQuad(oil, new Vector3(d.x1 - 2.8f, d.y, d.z1 - 1.0f), up, Vector3.right, 0.6f, 0.6f, BsOil, lOil);
        BsQuad(oil, F(-6.35f, 0.15f), up, Vector3.right, 0.6f, 0.5f, BsOil, lOil);
        BsQuad(oil, F(-3.55f, 2.85f), up, n, 0.5f, 0.5f, BsOil, lOil);
        BsQuad(oil, F(6.4f, -2.9f), up, n, 0.6f, 0.5f, BsOil, lOil);
        BsQuad(oil, F(3.6f, -0.1f), up, Vector3.right, 0.5f, 0.45f, BsOil, lOil);

        // --- 벽 (판의 가운데 높이는 바닥에서 잰 값) ---
        Vector3 nN = Vector3.back, nS = Vector3.forward, nW = Vector3.right, nE = Vector3.left;
        // 북쪽 벽 (철문으로 들어오면 마주 보인다): 방 이름, 출입 금지 판, 권상기 안내 판. 모두 2.3 m 위라 그 앞에 선 적의 머리 위다
        BsQuad(text, new Vector3(d.cx, d.y + 3.05f, d.z1), nN, up, 1.8f, 0.45f, BsTxtRoom, 0.005f);
        BsQuad(text, new Vector3(d.cx - 4.1f, d.y + 2.5f, d.z1), nN, up, 3.6f, 0.45f, BsTxtKeepOut, 0.005f);
        BsQuad(text, new Vector3(d.x1 - 1.6f, d.y + 2.75f, d.z1), nN, up, 2.4f, 0.3f, BsTxtLift, 0.005f);
        // 서쪽 벽: 제어반 위 '고압 위험' 둘, 서쪽 물탱크 옆 '1호'
        BsQuad(text, new Vector3(d.x0, d.y + 2.32f, d.cz - 3.5f), nW, up, 1.0f, 0.25f, BsTxtHigh, 0.005f);
        BsQuad(text, new Vector3(d.x0, d.y + 2.32f, d.cz + 3.8f), nW, up, 1.0f, 0.25f, BsTxtHigh, 0.005f);
        BsQuad(text, new Vector3(d.x0, d.y + 1.9f, d.cz + 1.5f), nW, up, 0.8f, 0.4f, BsTxtNo1, 0.005f);
        // 동쪽 벽: 동쪽 물탱크 옆 '2호'
        BsQuad(text, new Vector3(d.x1, d.y + 1.9f, d.cz - 1.5f), nE, up, 0.8f, 0.4f, BsTxtNo2, 0.005f);
        // 관이 벽을 뚫는 자리 아래로 흘러내린 물 자국과 녹물
        BsQuad(stain, new Vector3(d.x0, d.y + 3.0f, d.cz + 1.5f), nW, up, 0.7f, 1.3f, BsDrip, lStain);
        BsQuad(stain, new Vector3(d.x1, d.y + 3.0f, d.cz + 1.5f), nE, up, 0.7f, 1.3f, BsDrip, lStain);
        BsQuad(stain, new Vector3(d.x1, d.y + 2.25f, d.cz - 5.7f), nE, up, 0.5f, 1.0f, BsDrip, lStain);
        BsQuad(stain, new Vector3(d.x1, d.y + 2.25f, d.cz + 3.8f), nE, up, 0.5f, 1.0f, BsDrip, lStain);
        BsQuad(stain, new Vector3(d.x0 + 0.6f, d.y + 3.4f, d.z1), nN, up, 0.8f, 1.4f, BsDrip, lStain);
        BsQuad(marks, new Vector3(d.x0, d.y + 3.1f, d.cz + 1.5f), nW, up, 0.3f, 1.0f, BsRustA, lMark);
        BsQuad(marks, new Vector3(d.x1, d.y + 3.1f, d.cz + 1.5f), nE, up, 0.3f, 1.0f, BsRustB, lMark);
        BsQuad(marks, new Vector3(d.x1, d.y + 2.3f, d.cz - 5.7f), nE, up, 0.22f, 0.8f, BsRustA, lMark);
        // 천장의 젖은 얼룩 (북서쪽 구석의 올라가는 관 둘레, 큰 관 걸이 옆)
        BsQuad(stain, new Vector3(d.x0 + 0.7f, d.top, d.z1 - 0.7f), Vector3.down, n, 1.2f, 1.1f, BsDamp, lStain);
        BsQuad(stain, new Vector3(d.cx - 1.0f, d.top, d.cz + 1.6f), Vector3.down, Vector3.right, 1.4f, 1.2f, BsDamp, lStain);
        BsQuad(stain, new Vector3(d.cx + 5.0f, d.top, d.cz + 0.2f), Vector3.down, n, 1.1f, 1.3f, BsDamp, lStain);
    }

    // ---------- 5. 옥상 출입구 (MachineRoomDoor: 뒤판 Back 1.6×2.6, 지붕턱 Hood 1.7×0.12×0.6) ----------

    // door의 로컬 좌표로 짓는다 (문은 +z를 본다). 철문 틀(폭 1.32, 높이 2.26)과 Tripo 문 모델의 상자 밖에만 붙인다. 모두 2.3 m 위이거나 뒤판에 붙은 판이다
    static void BsRoofDoor(PkAsm solid, PkAsm flat, Transform door)
    {
        PkBuf conc = solid.Of("bsCeil");
        PkBuf marks = BsBuf(flat, "bsMarks"), text = BsBuf(flat, "bsStencil"), stain = BsBuf(flat, "bsStain");
        var rot = door.rotation;
        System.Func<float, float, float, Vector3> P = (x, y, z) => door.position + rot * new Vector3(x, y, z);
        Vector3 fwd = rot * Vector3.forward, right = rot * Vector3.right, up = Vector3.up;
        const float tile = 3f;
        // 처마 테: 지붕턱(y 2.60~2.72, z 0.05~0.65, x ±0.85)의 앞과 양옆을 두른 콘크리트 턱 (위로 3.5 cm, 아래로 3.5 cm 더 내려와 물끊기가 된다)
        PkBox(conc, P(0f, 2.66f, 0.67f), rot, new Vector3(1.78f, 0.19f, 0.04f), tile);
        foreach (int s in new[] { -1, 1 })
            PkBox(conc, P(s * 0.87f, 2.66f, 0.36f), rot, new Vector3(0.04f, 0.19f, 0.62f), tile);
        // 까치발 둘: 뒤판 앞면(z 0.125)에서 지붕턱 밑을 받치는 세모 (x ±0.70~0.78, y 2.30~2.60, z ~0.50)
        foreach (int s in new[] { -1, 1 })
        {
            float xa = s * 0.70f, xb = s * 0.78f;
            Vector3 a0 = P(xa, 2.6f, 0.125f), a1 = P(xa, 2.6f, 0.5f), a2 = P(xa, 2.3f, 0.125f);
            Vector3 b0 = P(xb, 2.6f, 0.125f), b1 = P(xb, 2.6f, 0.5f), b2 = P(xb, 2.3f, 0.125f);
            var uvT = new[] { new Vector2(0f, 0.1f), new Vector2(0.125f, 0.1f), new Vector2(0f, 0f) };
            BsPoly(conc, new[] { a0, a1, a2 }, uvT, right * -s);
            BsPoly(conc, new[] { b0, b1, b2 }, uvT, right * s);
            BsPoly(conc, new[] { a2, b2, b1, a1 }, new[] { new Vector2(0f, 0f), new Vector2(0.027f, 0f), new Vector2(0.027f, 0.16f), new Vector2(0f, 0.16f) }, fwd - up); // 빗면 (앞·아래를 본다)
        }
        // 문 위 '기계실' 글자 (윗틀 2.26 m와 지붕턱 2.60 m 사이)
        BsQuad(text, P(0f, 2.43f, 0.125f), fwd, up, 0.84f, 0.21f, BsTxtRoom, 0.004f);
        // 지붕턱 끝에서 뒤판을 타고 내린 녹물과 물 자국 (문틀 바깥 14 cm 띠)
        BsQuad(marks, P(-0.73f, 1.95f, 0.125f), fwd, up, 0.13f, 1.3f, new BsCell(0.53f, 0f, 0.6f, 0.5f), 0.004f);
        BsQuad(marks, P(0.73f, 2.05f, 0.125f), fwd, up, 0.13f, 1.1f, new BsCell(0.8f, 0f, 0.87f, 0.5f), 0.004f);
        BsQuad(stain, P(-0.58f, 2.47f, 0.125f), fwd, up, 0.26f, 0.26f, new BsCell(0.1f, 0.25f, 0.4f, 0.5f), 0.003f);
        // 처마 테 앞면의 녹물 (처마 테 앞면 z 0.69)
        BsQuad(marks, P(0.45f, 2.66f, 0.69f), fwd, up, 0.3f, 0.19f, new BsCell(0.55f, 0.3f, 0.7f, 0.5f), 0.002f);
        BsQuad(marks, P(-0.3f, 2.66f, 0.69f), fwd, up, 0.24f, 0.19f, new BsCell(0.8f, 0.3f, 0.95f, 0.5f), 0.002f);
    }
}
