using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 메인 화면 품질 5단계: 터널 (매끈한 한 장짜리 아치, 방공호 껍데기 재질, Pk 배관, 스텐실 '삼일대피소'). 뼈대와 규칙은 GameSceneBuilder.MenuQuality.cs.
// 이 파일의 것: 묶음 Mq_Tunnel (ShelterEntrance 아래, 월드 좌표와 같다), 재질 열쇠 mqT*, 재질 파일 M_Menu{…}, 그림 menu_tunnel_*,
// 예전 물체 Floor·Wall·Vault·Rib·RibWall·Collar·CollarWall·Hazard·Pipe·PipeBracket (ShelterEntrance 바로 아래)를 지우고 새로 놓는다.
// 건드리지 않는 것: BuildMenuTunnel·Arch·터널 치수 상수, ShelterEntrance·Drip 이름, 빛 InnerRed·TunnelLamp, 전구 LampBulb·LampCord(조명 담당), Poly Haven 소품,
// 카메라 뒤라 보이지 않는 안쪽 끝 (BackWall·InnerDoor·InnerLamp)과 입구 밖의 방폭문 (BlastDoorHinge).
// 안쪽 치수는 예전 그대로 (벽 |x| 2.2 · 높이 1.15, 그 위 반지름 2.2 반원, 바닥 윗면 0.04, 입구 z 0, 입구 테두리 z 0~0.5).
// 화면 왼쪽 40 %(왼쪽 벽 z -4.3~-1)는 메뉴 글자 뒤: 왼쪽에는 껍데기·쇠 고리·걸레받이만 있고 글자·얼룩·배관·전선관은 모두 오른쪽이다.
// 난수를 뽑지 않는다. 콜라이더·빛을 만들지 않는다. 재질·그림 파일은 준비 메뉴(MqPrepTunnel)만 만든다
public static partial class GameSceneBuilder
{
    // 열쇠, 재질 파일 이름(확장자 없이, Assets/Materials/Game), 파일이 없을 때 대신 읽는 M 열쇠 (null = 그 부분을 건너뛴다)
    static readonly string[] kMqMatsTunnel =
    {
        "mqTVault", "M_MenuVault", "dirty",        // 벽·아치: 방공호 옛 통로와 같은 바탕·디테일, 밝기는 예전 메뉴 벽에 맞춤. 없으면 예전 벽 재질 (밝기가 같다)
        "mqTFloor", "M_MenuTunnelFloor", "sFloor", // 바닥: 방공호 바닥 디테일(줄눈·젖은 얼룩) + 비에 젖은 매끈함
    };

    const float MqTHalf = TunnelWallH + Mathf.PI * 0.5f * TunnelRadius; // 단면 반쪽 길이 (바닥 → 꼭대기, 4.606 m)
    const float MqTMouth = 0.5f;      // 입구 테두리 바깥 면 z (예전 Collar 끝)
    const float MqTFloorY = 0.04f;    // 바닥 윗면 (예전 Floor 상자 윗면: 소품이 이 높이에 놓여 있다)
    const float MqTRibDepth = 0.08f;  // 쇠 고리가 면에서 나온 길이 (예전: 아치 0.06, 벽 0.12 → 입구가 보이는 넓이는 거의 같다)
    const float MqTCollar = 0.7f;     // 입구 테두리 두께 (예전 Collar)
    static int kMqTPatch;             // 휘는 알파 판의 메시 이름에 붙이는 번호

    // ================= 준비 메뉴 =================

    // 준비 메뉴: 터널 재질·그림을 만든다 (아치 길이에 맞춘 디테일 그림 등). 만든 재질은 made에 넣는다 (뼈대가 저장한다)
    static void MqPrepTunnel(List<Material> made)
    {
        // 벽·아치 디테일: 방공호 옛 통로와 같은 그림 코드(맨 콘크리트, 거푸집 이음, 폼타이 구멍, 백화)를 단면 반쪽 길이 4.606 m에 맞춰 그린다.
        // 흘러내린 자국은 꼭대기에서 시작하고 때는 바닥 쪽에 낀다. 2.6 m짜리 방공호 그림을 쓰면 아치 중간에 윗단 이음이 생긴다
        const int W = 2048, H = 1024;
        var det = MqTex("menu_tunnel_vault_detail", W, H, false, 1024, () => ShellWallPixels(MqTHalf, false, 5210, W, H, 0), srgb: false);
        var nor = MqTex("menu_tunnel_vault_detail_normal", W, H, true, 1024, () => ShellWallPixels(MqTHalf, false, 5210, W, H, 1));
        // 색: 재질 색은 sRGB로 적고 Unity가 선형으로 바꾼다 (0.47 → 0.18). 예전 메뉴 벽(M_DirtyConcrete 0.66 × 금 디테일)의 평균 밝기(선형) 0.035에 맞춘다:
        // 0.18 × cracked_concrete_wall 0.435 × 디테일 0.44 = 0.035. 방공호 통로 색(0.6)이면 0.062로 1.8배 (왼쪽 메뉴 글자 뒤가 밝아진다), 0.30이면 0.013으로 0.39배 (너무 어둡다)
        var vault = ShellDetailMat("M_MenuVault", "cracked_concrete_wall", new Color(0.47f, 0.465f, 0.45f), 0.12f, det, nor, new Vector2(2.5f / ShellWallSpan, 2.5f / MqTHalf), 1f);
        made.Add(vault);

        // 바닥: 방공호 바닥 디테일 그림을 읽기만 한다 (줄눈 2.5 m, 젖은 얼룩, 금). 매끈함 그림은 메뉴 전용: 비가 들이쳐 젖은 자리가 넓다
        var fA = AssetDatabase.LoadAssetAtPath<Texture2D>(GrimeDir + "/shell_floor_detail.png");
        var fN = AssetDatabase.LoadAssetAtPath<Texture2D>(GrimeDir + "/shell_floor_detail_normal.png");
        var fS = MqTex("menu_tunnel_floor_smooth", 512, 512, false, 512, () => MqTFloorSmoothPixels(5230, 512), alpha: true, srgb: false);
        // 색: 예전 M_WetConcrete(0.46, 0.47, 0.5)의 평균 밝기(선형) 0.018에 맞춘다 (디테일이 0.96배)
        var floor = ShellDetailMat("M_MenuTunnelFloor", "concrete_floor_worn_001", new Color(0.47f, 0.48f, 0.5f), 1f, fA, fN, new Vector2(2.5f / ShellFlatSpan, 2.5f / ShellFlatSpan), 1f);
        if (fS != null)
        {
            floor.SetTexture("_MetallicGlossMap", fS);
            floor.EnableKeyword("_METALLICSPECGLOSSMAP");
            floor.SetFloat("_SmoothnessTextureChannel", 0);
            floor.SetFloat("_Smoothness", 1f);
        }
        else
        {
            floor.SetTexture("_MetallicGlossMap", null);
            floor.DisableKeyword("_METALLICSPECGLOSSMAP");
            floor.SetFloat("_Smoothness", 0.5f);
        }
        EditorUtility.SetDirty(floor);
        made.Add(floor);
    }

    // 터널 바닥 매끈함 (바탕 UV, 2.5 m에 한 장): R 금속성 0, A 매끈함 0.26~0.74. 평균은 예전 M_WetConcrete의 0.55에 가깝고, 고인 자리와 마른 자리가 섞인다
    static Color32[] MqTFloorSmoothPixels(int seed, int N)
    {
        var px = new Color32[N * N];
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                float u = (i + 0.5f) / N, v = (j + 0.5f) / N;
                float a = ShFbm(u, v, 4, 4, 4, seed), b = ShFbm(u, v, 22, 22, 3, seed + 3);
                float s = 0.3f + 0.42f * Smooth01(0.36f, 0.66f, a) + (b - 0.5f) * 0.08f;
                px[j * N + i] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(s) * 255f));
            }
        return px;
    }

    // ================= 5단계 =================

    // 5단계: 상자 토막 아치·벽·바닥·쇠 고리·배관을 지우고 매끈한 터널을 놓는다
    static void MqStage5Tunnel(MqCtx c)
    {
        var tn = c.tunnel;
        if (tn == null) { MqNote("터널: ShelterEntrance가 없어 건너뜀"); return; }
        // 재질을 먼저 확인한다: 하나라도 없으면 예전 터널을 그대로 둔다 (지운 뒤에 멈추면 터널이 빈다)
        var vault = MqMat("mqTVault", "dirty");
        var floor = MqMat("mqTFloor", "sFloor", "wetConcrete");
        var skirt = MqMat("sBase", "wall", "dirty");
        var steel = MqMat("pkSteel", "metal");
        if (vault == null || floor == null || skirt == null || steel == null)
        {
            MqNote("터널: 바탕 재질이 없어 예전 터널을 그대로 둠");
            return;
        }
        if (!MqHas("mqTVault")) MqNote("터널: M_MenuVault 없음 → 벽·아치는 예전 M_DirtyConcrete (준비 메뉴를 먼저 실행)");
        if (!MqHas("mqTFloor")) MqNote("터널: M_MenuTunnelFloor 없음 → 바닥은 " + (MqHas("sFloor") ? "방공호 바닥 재질 (예전보다 2배 밝다)" : "예전 M_WetConcrete"));

        // ---- 예전 물체 (ShelterEntrance 바로 아래의 것만. 조명 담당 묶음·소품 안쪽은 보지 않는다) ----
        var oldNames = new HashSet<string> { "Floor", "Wall", "Vault", "Rib", "RibWall", "Collar", "CollarWall", "Hazard", "Pipe", "PipeBracket" };
        var old = new List<GameObject>();
        foreach (Transform ch in tn) if (oldNames.Contains(ch.name)) old.Add(ch.gameObject);
        foreach (var go in old) Object.DestroyImmediate(go);

        var g = MqGroup(tn, "Tunnel");
        kMqTPatch = 0;

        MqTShell(g, vault);
        MqTFloor(g, floor, steel);
        bool tripoFloor = TmMenuTunnelFloor(tn); // 화면에 드는 바닥을 Tripo 판으로 (모델이 없으면 코드 바닥 그대로)
        if (!tripoFloor) MqNote("터널: Tripo 바닥 모델 없음 → 코드 바닥");
        int wetN = MqTWetEntrance(g); // 12-04 사용자 요청 "네, 젖게": 입구 쪽 바닥을 빗물에 젖어 번들거리게
        MqTSkirting(g, skirt);
        // 쇠 고리는 예전 메뉴와 같은 M_RustyMetal: 방공호 걸이 재질(pkSteel)은 선형 밝기가 0.40배라 화면을 두르는 고리가 거의 안 보이게 된다
        int ribs = MqTRibs(g, MqMat("metal", "pkSteel") ?? steel);
        MqTMouthBand(g);
        // 배관 도우미(PkMat)는 방공호 재질이 없으면 예전 재질을 M에서 바로 읽는다: 그 열쇠까지 없으면 배관·전선관을 건너뛴다
        int runs = 0, conduits = 0;
        if (MqMat("pkPaint", "metal") != null && MqMat("pkConduit", "tire") != null && MqMat("pkValve", "paintRed") != null)
        {
            runs = MqTPipes(g);
            conduits = MqTConduits(g);
        }
        else MqNote("터널: 배관 재질이 없어 배관·전선관을 건너뜀");
        int patches = MqTMarks(g);
        MqNote($"터널: 예전 물체 {old.Count}개 → 껍데기 1 · 바닥 3 (" + (tripoFloor ? "보이는 판 Tripo" : "모두 코드") + $") · 쇠 고리 {ribs} · 배관 {runs}줄 · 전선관 {conduits}줄 · 글자·얼룩 판 {patches} · 입구 젖음 {wetN}");
    }

    // ================= 단면 =================

    struct MqTPt
    {
        public float side, s;   // side: -1 왼쪽, +1 오른쪽. s: 그쪽 바닥(y 0)에서 면을 따라 잰 길이
        public Vector2 p, n;    // 단면 위의 점 (x, y)과 터널 안쪽을 보는 법선
    }

    // 단면 위의 점: side 쪽 바닥(y 0)에서 벽을 타고 올라 호를 따라 s(m) 간 자리. s = MqTHalf가 꼭대기
    static MqTPt MqTAt(float side, float s)
    {
        var q = new MqTPt { side = side, s = s };
        if (s <= TunnelWallH)
        {
            q.p = new Vector2(side * TunnelRadius, s);
            q.n = new Vector2(-side, 0f);
            return q;
        }
        float a = Mathf.Min((s - TunnelWallH) / TunnelRadius, Mathf.PI * 0.5f);
        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
        q.p = new Vector2(side * TunnelRadius * ca, TunnelWallH + TunnelRadius * sa);
        q.n = new Vector2(-side * ca, -sa);
        return q;
    }

    // 단면 표본: 왼쪽 바닥(높이 y0) → 꼭대기 → 오른쪽 바닥. 벽은 wallSegs칸, 호는 반쪽에 arcSegs칸. 꼭대기 점은 하나다
    static List<MqTPt> MqTSection(int wallSegs, int arcSegs, float y0 = 0f)
    {
        var half = new List<float>();
        for (int i = 0; i <= wallSegs; i++) half.Add(Mathf.Lerp(y0, TunnelWallH, (float)i / wallSegs));
        for (int i = 1; i <= arcSegs; i++) half.Add(TunnelWallH + Mathf.PI * 0.5f * TunnelRadius * i / arcSegs);
        var sec = new List<MqTPt>();
        for (int i = 0; i < half.Count; i++) sec.Add(MqTAt(-1f, half[i]));
        for (int i = half.Count - 2; i >= 0; i--) sec.Add(MqTAt(1f, half[i]));
        return sec;
    }

    // 왼쪽 바닥에서 단면을 따라 잰 이어진 길이 (좌우가 뒤집히지 않는 UV에 쓴다)
    static float MqTRun(MqTPt q) => q.side < 0f ? q.s : 2f * MqTHalf - q.s;

    // 단면을 따라가는 띠 한 장: (z0, 면에서 안쪽으로 d0)와 (z1, d1) 두 줄을 단면 끝에서 끝까지 잇는다. d가 음수면 면 바깥(콘크리트 속)이다.
    // 법선 = 안쪽 법선 × nIn + z축 × nZ (띠 폭 방향으로는 평평하고 단면을 따라서는 매끈하다). UV = (띠 폭 방향 uBase~, 단면 길이) / tile
    static void MqTSweep(PkBuf b, List<MqTPt> sec, float z0, float d0, float z1, float d1, float nIn, float nZ, float tile, float uBase = 0f)
    {
        float w = Mathf.Sqrt((z1 - z0) * (z1 - z0) + (d1 - d0) * (d1 - d0));
        int prev = -1;
        foreach (var q in sec)
        {
            var nrm = new Vector3(q.n.x * nIn, q.n.y * nIn, nZ);
            Vector2 p0 = q.p + q.n * d0, p1 = q.p + q.n * d1;
            float run = MqTRun(q) / tile;
            int a = b.Add(new Vector3(p0.x, p0.y, z0), nrm, new Vector2(uBase / tile, run));
            b.Add(new Vector3(p1.x, p1.y, z1), nrm, new Vector2((uBase + w) / tile, run));
            if (prev >= 0) b.Quad(prev, prev + 1, a + 1, a);
            prev = a;
        }
    }

    // ================= 껍데기 =================

    // 벽과 아치를 한 장으로 뽑은 안쪽 면 (z -14 ~ 0.47) + 입구 모서리 깎임 + 입구 테두리의 앞면·바깥면·뒷면. 메시 하나, 재질 하나.
    // UV: 가로 = z / 2.5, 세로 = 그쪽 바닥에서 잰 길이 / 2.5 (좌우가 꼭대기에서 만난다: 디테일 그림의 윗단이 꼭대기에 온다)
    static void MqTShell(Transform g, Material mat)
    {
        const float tile = 2.5f, cham = 0.03f;
        var sec = MqTSection(2, 24);
        float[] zs = { -TunnelLength, -11f, -8f, -6f, -5f, -4f, -3f, -2f, -1f, 0f, MqTMouth - cham };
        var b = new PkBuf();
        int prev = -1;
        foreach (float z in zs)
        {
            int row = b.v.Count;
            foreach (var q in sec) b.Add(new Vector3(q.p.x, q.p.y, z), new Vector3(q.n.x, q.n.y, 0f), new Vector2(z / tile, q.s / tile));
            if (prev >= 0)
                for (int i = 0; i + 1 < sec.Count; i++) b.Quad(prev + i, prev + i + 1, row + i + 1, row + i);
            prev = row;
        }
        // 입구 모서리 (3 cm 깎임) → 앞면 (z 0.5, 면에서 0.03 ~ 0.7 바깥) → 바깥면 (z 0.5 → 0) → 뒷면 (예전 껍데기 두께 0.3까지)
        const float k = 0.70710678f;
        MqTSweep(b, sec, MqTMouth - cham, 0f, MqTMouth, -cham, k, k, tile, MqTMouth - cham);
        MqTSweep(b, sec, MqTMouth, -cham, MqTMouth, -MqTCollar, 0f, 1f, tile, MqTMouth);
        MqTSweep(b, sec, MqTMouth, -MqTCollar, 0f, -MqTCollar, -1f, 0f, tile, MqTMouth + MqTCollar);
        MqTSweep(b, sec, 0f, -MqTCollar, 0f, -0.3f, 0f, -1f, tile, MqTMouth * 2f + MqTCollar);
        var mesh = MqMesh("tunnel_shell", b.v, b.n, b.uv, b.t);
        var go = MqObject("TunnelShell", g, Vector3.zero, Quaternion.identity, mesh, mat, true);
        // 안쪽 면만 있는 껍데기: 뒷면도 그림자를 드리워야 달빛이 아치를 뚫고 들어오지 않는다 (예전 상자 껍데기는 바깥 면이 막았다)
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
    }

    // ================= 바닥 =================

    // 바닥 판 (윗면 0.04, z -14 ~ 0.55) + 입구 밖으로 내려가는 턱 (z 0.55 ~ 0.8, 거리 바닥 속으로 1 cm 들어가 겹친 면이 없다) + 입구 배수 그레이팅.
    // UV = (x, z) / 2.5: 방공호 바닥 디테일의 줄눈이 터널 가운데(x 0)와 z 0 · -2.5 · -5 …에 온다
    static void MqTFloor(Transform g, Material mat, Material steel)
    {
        const float tile = 2.5f, hw = TunnelRadius + 0.01f, zLip = 0.55f, zEnd = 0.8f, yEnd = -0.012f, zSplit = -4.8f;
        float[] xs = { -hw, -1.1f, 0f, 1.1f, hw };
        // 바닥을 셋으로 나눈다 (12-04 사용자 요청: 화면에 드는 평평한 부분을 Tripo 판으로 덮는다, TmMenuTunnelFloor):
        // TunnelFloor = 화면에 드는 평평한 부분 (z -4.8 ~ 0.55), TunnelFloorInner = 카메라 뒤 안쪽 (z -14 ~ -4.8), TunnelApron = 입구 턱 비탈과 옆면
        System.Action<string, string, float[]> Slab = (name, key, zs) =>
        {
            var sb = new PkBuf();
            int prev = -1;
            foreach (float z in zs)
            {
                int row = sb.v.Count;
                foreach (float x in xs) sb.Add(new Vector3(x, MqTFloorY, z), Vector3.up, new Vector2(x / tile, z / tile));
                if (prev >= 0)
                    for (int i = 0; i + 1 < xs.Length; i++) sb.Quad(prev + i, prev + i + 1, row + i + 1, row + i);
                prev = row;
            }
            MqObject(name, g, Vector3.zero, Quaternion.identity, MqMesh(key, sb.v, sb.n, sb.uv, sb.t), mat, false);
        };
        Slab("TunnelFloorInner", "tunnel_floor_inner", new[] { -TunnelLength, -11f, -8f, -6f, zSplit });
        Slab("TunnelFloor", "tunnel_floor", new[] { zSplit, -4f, -3f, -2f, -1f, 0f, zLip });
        // 턱: 비탈면과 양 옆면
        var b = new PkBuf();
        float slope = Mathf.Sqrt((zEnd - zLip) * (zEnd - zLip) + (MqTFloorY - yEnd) * (MqTFloorY - yEnd));
        var sn = new Vector3(0f, zEnd - zLip, MqTFloorY - yEnd).normalized;
        int r0 = b.v.Count;
        foreach (float x in xs) b.Add(new Vector3(x, MqTFloorY, zLip), sn, new Vector2(x / tile, zLip / tile));
        int r1 = b.v.Count;
        foreach (float x in xs) b.Add(new Vector3(x, yEnd, zEnd), sn, new Vector2(x / tile, (zLip + slope) / tile));
        for (int i = 0; i + 1 < xs.Length; i++) b.Quad(r0 + i, r0 + i + 1, r1 + i + 1, r1 + i);
        foreach (float sx in new[] { -1f, 1f })
        {
            var nx = new Vector3(sx, 0f, 0f);
            int a = b.Add(new Vector3(sx * hw, yEnd, MqTMouth), nx, new Vector2(MqTMouth / tile, yEnd / tile));
            b.Add(new Vector3(sx * hw, MqTFloorY, MqTMouth), nx, new Vector2(MqTMouth / tile, MqTFloorY / tile));
            b.Add(new Vector3(sx * hw, MqTFloorY, zLip), nx, new Vector2(zLip / tile, MqTFloorY / tile));
            b.Add(new Vector3(sx * hw, yEnd, zEnd), nx, new Vector2(zEnd / tile, yEnd / tile));
            b.Quad(a, a + 1, a + 2, a + 3);
        }
        MqObject("TunnelApron", g, Vector3.zero, Quaternion.identity, MqMesh("tunnel_apron", b.v, b.n, b.uv, b.t), mat, false);

        // 배수 그레이팅: 입구 테두리 안(z 0.14 ~ 0.32)을 가로지르는 쇠 살. 밑은 어두운 판 (홈처럼 보인다)
        const float gz0 = 0.14f, gz1 = 0.32f, gx = 2.0f, gy = MqTFloorY + 0.002f, barH = 0.012f;
        var dark = MqMat("tire", "sBase");
        if (dark != null)
        {
            var d = new PkBuf();
            PkBox(d, new Vector3(0f, gy, (gz0 + gz1) * 0.5f), Quaternion.identity, new Vector3(gx * 2f, 0.004f, gz1 - gz0));
            MqObject("DrainBed", g, Vector3.zero, Quaternion.identity, MqMesh("tunnel_drain_bed", d.v, d.n, d.uv, d.t), dark, false);
        }
        var s = new PkBuf();
        float by = gy + 0.002f + barH * 0.5f;
        foreach (float z in new[] { gz0 + 0.01f, gz1 - 0.01f })
            PkBox(s, new Vector3(0f, by, z), Quaternion.identity, new Vector3(gx * 2f + 0.02f, barH, 0.02f));
        const int bars = 50;
        for (int i = 0; i < bars; i++)
        {
            float x = -gx + gx * 2f * (i + 0.5f) / bars;
            PkBox(s, new Vector3(x, by, (gz0 + gz1) * 0.5f), Quaternion.identity, new Vector3(0.03f, barH, gz1 - gz0 - 0.04f));
        }
        MqObject("DrainGrate", g, Vector3.zero, Quaternion.identity, MqMesh("tunnel_drain_grate", s.v, s.n, s.uv, s.t), steel, false);
    }

    // 걸레받이: 벽 밑을 따라가는 어두운 콘크리트 턱 (벽과 바닥이 만나는 금을 가린다). 양쪽 모두: 벽보다 밝지 않다
    static void MqTSkirting(Transform g, Material mat)
    {
        // 단면 (벽에서 나온 길이, 높이). 밑면과 벽 쪽 면은 만들지 않는다. 정점 22개 (24개가 아니다)
        var prof = new[] { new Vector2(0f, 0f), new Vector2(0.05f, 0f), new Vector2(0.05f, 0.1f), new Vector2(0.03f, 0.12f), new Vector2(0f, 0.12f) };
        var hidden = new[] { true, false, false, false, true };
        foreach (float side in new[] { -1f, 1f })
            TrimStrip("Skirting", g, new Vector3(side * TunnelRadius, MqTFloorY, -TunnelLength), new Vector3(side * TunnelRadius, MqTFloorY, MqTMouth),
                new Vector3(-side, 0f, 0f), prof, hidden, mat, 2.5f, true, false);
    }

    // ================= 쇠 고리 =================

    // 쇠 고리 (H형강 지보): 예전과 같은 자리 (z -0.8부터 1.6 m마다 여덟). 단면을 따라 매끈하게 뽑은 메시 하나를 함께 쓴다.
    // 단면: 안쪽 날개 (폭 0.20, 두께 0.018, 면에서 0.08) + 가운데 판 (두께 0.024). 발에는 받침판
    static int MqTRibs(Transform g, Material mat)
    {
        const float tile = 0.5f, fw = 0.10f, ft = 0.018f, web = 0.012f, d = MqTRibDepth;
        var sec = MqTSection(2, 18, MqTFloorY);
        var b = new PkBuf();
        MqTSweep(b, sec, -fw, d, fw, d, 1f, 0f, tile, 0f);                    // 날개 안쪽 면
        MqTSweep(b, sec, -fw, d - ft, -fw, d, 0f, -1f, tile, 0.2f);           // 날개 옆 (안쪽 끝)
        MqTSweep(b, sec, fw, d, fw, d - ft, 0f, 1f, tile, 0.22f);
        MqTSweep(b, sec, -fw, d - ft, -web, d - ft, -1f, 0f, tile, 0.24f);    // 날개 뒷면
        MqTSweep(b, sec, web, d - ft, fw, d - ft, -1f, 0f, tile, 0.33f);
        MqTSweep(b, sec, -web, 0f, -web, d - ft, 0f, -1f, tile, 0.42f);       // 가운데 판
        MqTSweep(b, sec, web, d - ft, web, 0f, 0f, 1f, tile, 0.48f);
        foreach (float side in new[] { -1f, 1f })
            PkBox(b, new Vector3(side * (TunnelRadius - 0.07f), MqTFloorY + 0.009f, 0f), Quaternion.identity, new Vector3(0.16f, 0.018f, 0.3f));
        var mesh = MqMesh("tunnel_rib", b.v, b.n, b.uv, b.t);
        int n = 0;
        foreach (float z in MqTRibZ())
        {
            MqObject("SteelRib", g, new Vector3(0f, 0f, z), Quaternion.identity, mesh, mat, true);
            n++;
        }
        return n;
    }

    // 쇠 고리 자리 (예전 BuildMenuTunnel의 반복과 같다: -0.8, -2.4, … -12.0)
    static List<float> MqTRibZ()
    {
        var list = new List<float>();
        for (float z = -0.8f; z > -TunnelLength + 0.5f; z -= 1.6f) list.Add(z);
        return list;
    }

    // ================= 입구 띠 =================

    // 노란 경고 띠: 입구 테두리 끝(방폭문이 닫히는 자리, z 0.40 ~ 0.47)을 한 바퀴 두른다. 예전에는 z 0.03 ~ 0.09였다 (그 자리에는 이제 대피소 이름이 온다).
    // 재질이 없으면 만들지 않는다
    static void MqTMouthBand(Transform g)
    {
        var mat = MqMat("blastStripe");
        if (mat == null) { MqNote("터널: M_BlastDoorStripe 없음 → 입구 경고 띠 건너뜀"); return; }
        const float z0 = 0.40f, z1 = MqTMouth - 0.03f, lift = 0.004f;
        var sec = MqTSection(2, 24, MqTFloorY);
        var b = new PkBuf();
        MqTSweep(b, sec, z0, lift, z1, lift, 1f, 0f, 1f, 0f);
        MqTSweep(b, sec, z0, 0f, z0, lift, 0f, -1f, 1f, 0.1f);
        MqTSweep(b, sec, z1, lift, z1, 0f, 0f, 1f, 1f, 0.12f);
        MqObject("MouthBand", g, Vector3.zero, Quaternion.identity, MqMesh("tunnel_mouth_band", b.v, b.n, b.uv, b.t), mat, false);
    }

    // ================= 배관 (오른쪽만) =================

    // 오른쪽 벽의 두 줄(예전 Pipe 둘의 자리: 높이 0.95 · 0.70)과 오른쪽 아치 어깨의 한 줄. 쇠 고리 안쪽 면에 고정쇠로 붙는다 (예전 원통은 쇠 고리를 꿰뚫었다).
    // 화면에 보이는 곳은 z -1.5 ~ 0.5: 굵은 관은 플랜지를 지나 벽으로, 가는 관은 게이트 밸브를 지나 바닥으로 들어간다. 카메라 뒤는 고정쇠를 한 칸씩 걸러 단다
    static int MqTPipes(Transform g)
    {
        float ribX = TunnelRadius - MqTRibDepth;   // 쇠 고리 안쪽 면 (벽 구간)
        float zBack = -TunnelLength + 0.01f;
        var ribZ = MqTRibZ();
        var fwd = Vector3.forward;
        int runs = 0;

        // ---- 굵은 관 (지름 14 cm, y 0.95): 안쪽 끝벽 → z -0.22에서 오른쪽 벽으로 ----
        {
            const float r = 0.07f, y = 0.95f, zTurn = -0.22f;
            float x = ribX - 0.02f - r;
            var asm = new PkAsm();
            PkBuf paint = asm.Of("pkPaint"), st = asm.Of("pkSteel");
            PkTube(paint, PkPath(new[] { new Vector3(x, y, zBack), new Vector3(x, y, zTurn), new Vector3(TunnelRadius + 0.015f, y, zTurn) }, 0.1f), r, 14);
            PkEscutcheon(st, new Vector3(TunnelRadius, y, zTurn), Vector3.left, r, 0.112f);
            PkEscutcheon(st, new Vector3(x, y, -TunnelLength), fwd, r, 0.105f);
            for (int i = 0; i < ribZ.Count; i++)
                if (i < 3 || i % 2 == 1) PkWallClamp(st, new Vector3(x, y, ribZ[i]), fwd, r, Vector3.right, ribX - x);
            PkFlange(st, new Vector3(x, y, -1.25f), fwd, r, 0.102f);
            PkFlange(st, new Vector3(x, y, -6.4f), fwd, r, 0.102f, 0.009f, 6, 12);
            foreach (float z in new[] { -0.55f, -3.2f }) PkWeldRing(paint, new Vector3(x, y, z), fwd, r);
            asm.Build("PipeMain", g, new Vector3(x, y, -1f));
            runs++;
        }

        // ---- 가는 관 (지름 10 cm, y 0.70): 안쪽 끝벽 → 게이트 밸브 (z -0.56, 손잡이는 터널 쪽) → z -0.34에서 바닥으로 ----
        {
            const float r = 0.05f, y = 0.70f, zTurn = -0.34f, zValve = -0.56f;
            float x = ribX - 0.02f - r;
            var asm = new PkAsm();
            PkBuf paint = asm.Of("pkPaint"), st = asm.Of("pkSteel");
            PkTube(paint, PkPath(new[] { new Vector3(x, y, zBack), new Vector3(x, y, zTurn), new Vector3(x, MqTFloorY - 0.015f, zTurn) }, 0.09f), r, 12);
            PkEscutcheon(st, new Vector3(x, MqTFloorY, zTurn), Vector3.up, r, 0.085f);
            PkEscutcheon(st, new Vector3(x, y, -TunnelLength), fwd, r, 0.08f);
            for (int i = 0; i < ribZ.Count; i++)
                if (i < 3 || i % 2 == 1) PkWallClamp(st, new Vector3(x, y, ribZ[i]), fwd, r, Vector3.right, ribX - x);
            PkGateValve(st, asm.Of("pkValve"), new Vector3(x, y, zValve), fwd, r, Vector3.left, 0.078f);
            foreach (float z in new[] { -1.3f, -4.8f }) PkCoupling(st, new Vector3(x, y, z), fwd, r);
            asm.Build("PipeSmall", g, new Vector3(x, y, -1f));
            runs++;
        }

        // ---- 아치 어깨의 관 (지름 9 cm, 호 40°): 쇠 고리 밑에 매달려 가다 z -0.30에서 아치 속으로 ----
        {
            const float r = 0.045f, ang = 40f * Mathf.Deg2Rad, zTurn = -0.30f;
            var radial = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);              // 호 중심에서 바깥쪽
            var o = new Vector3(0f, TunnelWallH, 0f);
            float rad = TunnelRadius - MqTRibDepth - 0.02f - r;
            var p = o + radial * rad;
            var asm = new PkAsm();
            PkBuf paint = asm.Of("pkPaint"), st = asm.Of("pkSteel");
            var end = o + radial * (TunnelRadius + 0.015f);
            PkTube(paint, PkPath(new[] { new Vector3(p.x, p.y, zBack), new Vector3(p.x, p.y, zTurn), new Vector3(end.x, end.y, zTurn) }, 0.07f), r, 12);
            var wall = o + radial * TunnelRadius;
            PkEscutcheon(st, new Vector3(wall.x, wall.y, zTurn), -radial, r, 0.075f);
            PkEscutcheon(st, new Vector3(p.x, p.y, -TunnelLength), fwd, r, 0.075f);
            for (int i = 0; i < ribZ.Count; i++)
                if (i < 3 || i % 2 == 1) PkWallClamp(st, new Vector3(p.x, p.y, ribZ[i]), fwd, r, radial, TunnelRadius - MqTRibDepth - rad);
            foreach (float z in new[] { -1.45f, -5.2f }) PkCoupling(st, new Vector3(p.x, p.y, z), fwd, r);
            asm.Build("PipeHaunch", g, new Vector3(p.x, p.y, -1f));
            runs++;
        }
        return runs;
    }

    // ================= 전선관 (오른쪽만) =================

    // 작업등 배선: 오른쪽 벽의 스위치함 (z -1.08, 바닥에서 면을 따라 1.42 m) → 아치를 타고 올라 x 0.5 줄 → 전등 받침 함 (0.5, 3.29, -2.6).
    // 스위치함으로 오는 선은 벽을 따라 안쪽 끝에서 온다. 전선관은 면에서 1.6 cm 떠서 쇠 고리의 가운데 판을 지나간다 (날개 밑으로 내려오지 않는다).
    // 전등 받침 함 밑은 y 3.266: 그 아래(3.24부터)는 조명 담당의 전등 자리
    static int MqTConduits(Transform g)
    {
        const float r = 0.011f, gap = 0.016f, bend = 0.04f, zBox = -1.08f, sBox = 1.42f, boxH = 0.125f, zLamp = -2.6f, xLamp = 0.5f, sFeed = 1.24f;
        var asm = new PkAsm();
        PkBuf con = asm.Of("pkConduit"), st = asm.Of("pkSteel");
        // 면에서 gap만큼 뜬 점 (오른쪽)
        System.Func<float, float, Vector3> At = (s, z) => { var q = MqTAt(1f, s); var p = q.p + q.n * gap; return new Vector3(p.x, p.y, z); };
        System.Func<float, Vector3> Out = s => { var q = MqTAt(1f, s); return new Vector3(-q.n.x, -q.n.y, 0f); };   // 면 쪽 (콘크리트 쪽)
        System.Func<float, Vector3> Up = s => { var q = MqTAt(1f, s); return new Vector3(q.n.y, -q.n.x, 0f); };      // 면을 따라 위쪽

        var box = MqTAt(1f, sBox);
        PkElecBox(con, st, new Vector3(box.p.x, box.p.y, zBox), new Vector3(box.n.x, box.n.y, 0f), Up(sBox), 0.085f, boxH, 0.034f, true);

        // (1) 스위치함 위 → 아치 → x 0.5 줄 → 전등 받침 함
        float sTop = sBox + boxH * 0.5f;
        float sLamp = TunnelWallH + TunnelRadius * Mathf.Acos(xLamp / (TunnelRadius - gap));
        var pts = new List<Vector3>();
        int steps = Mathf.CeilToInt((sLamp - sTop) / 0.2f);
        for (int i = 0; i <= steps; i++) pts.Add(At(Mathf.Lerp(sTop, sLamp, (float)i / steps), zBox));
        pts.Add(At(sLamp, zLamp + 0.025f));
        PkTube(con, PkPath(pts, bend), r, 8);
        PkLocknut(st, At(sTop, zBox), Up(sTop), r);
        foreach (float s in new[] { 2.1f, 3.0f, 3.9f }) PkSaddle(st, At(s, zBox), Up(s), r, Out(s), gap);
        foreach (float z in new[] { -1.55f, -2.1f }) PkSaddle(st, At(sLamp, z), Vector3.forward, r, Out(sLamp), gap);
        var rose = MqTAt(1f, TunnelWallH + TunnelRadius * Mathf.Acos(xLamp / TunnelRadius));
        PkCeilingRose(con, new Vector3(rose.p.x, rose.p.y + 0.008f, zLamp));

        // (2) 스위치함 밑 → 벽을 따라 안쪽 끝으로
        float sBot = sBox - boxH * 0.5f;
        PkTube(con, PkPath(new[] { At(sBot, zBox), At(sFeed, zBox), At(sFeed, -TunnelLength + 0.01f) }, bend), r, 8);
        PkLocknut(st, At(sBot, zBox), -Up(sBot), r);
        foreach (float z in new[] { -1.6f, -3.2f, -4.8f, -8f, -11.2f }) PkSaddle(st, At(sFeed, z), Vector3.forward, r, Out(sFeed), gap);
        asm.Build("LampConduit", g, new Vector3(box.p.x, box.p.y, zBox));
        return 2;
    }

    // ================= 글자·얼룩 (오른쪽과 바닥 가운데만) =================

    // 벽·아치 면을 따라 휘는 알파 판: side 쪽 면, 가운데 z = zc, 가로 w (z 방향), 세로는 바닥에서 면을 따라 s0 ~ s1. 면에서 lift만큼 띄운다.
    // 그림의 왼쪽은 그 면을 마주 본 사람의 왼쪽에 온다 (글자가 바로 읽힌다)
    static GameObject MqTWallPatch(string name, Transform parent, float side, float zc, float w, float s0, float s1, Material mat, Rect cell, float lift = 0.005f)
    {
        if (mat == null || s1 - s0 < 0.01f || w < 0.01f) return null;
        int rows = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 0.12f));
        float zA = zc + side * w * 0.5f, zB = zc - side * w * 0.5f;
        var b = new PkBuf();
        int prev = -1;
        for (int i = 0; i <= rows; i++)
        {
            float f = (float)i / rows;
            var q = MqTAt(side, Mathf.Lerp(s0, s1, f));
            var p = q.p + q.n * lift;
            var nrm = new Vector3(q.n.x, q.n.y, 0f);
            float v = Mathf.Lerp(cell.yMin, cell.yMax, f);
            int a = b.Add(new Vector3(p.x, p.y, zA), nrm, new Vector2(cell.xMin, v));
            b.Add(new Vector3(p.x, p.y, zB), nrm, new Vector2(cell.xMax, v));
            if (prev >= 0) b.Quad(prev, prev + 1, a + 1, a);
            prev = a;
        }
        var mesh = MqMesh("tunnel_patch_" + kMqTPatch++, b.v, b.n, b.uv, b.t);
        return MqObject(name, parent, Vector3.zero, Quaternion.identity, mesh, mat, false);
    }

    // 스텐실 '삼일대피소'(오른쪽 벽, 입구와 첫 쇠 고리 사이)와 얼룩. 방공호 1라운드 알파 재질을 읽기만 한다: 없으면 그 판은 만들지 않는다
    static int MqTMarks(Transform g)
    {
        int n = 0;
        // 글자: 그림에서 이름 줄만 잘라 쓴다 (shell_stencils 1024×512: 이름 줄 x 0.309~0.689). 안내 줄은 글자 높이 6 cm = 화면 11픽셀이라 뭉개져서 뺐다.
        // 자리: 판 z -0.57 ~ 0.40, 글자 z -0.55 ~ 0.38 (쇠 고리 날개는 -0.70부터이고 카메라가 흔들리면 그 뒤 -0.59까지를 가린다: 4 cm 남긴다. 경고 띠는 0.40부터), 배관 위 (굵은 관 윗면 1.02). 화면 82~89 %
        var sten = MqMat("sStencil");
        if (sten != null)
        {
            const float zc = -0.085f, w = 0.971f; // 글자 크기는 예전과 같다 (그림 0.40 너비 = 0.971 m, 글자 높이 0.19 m)
            if (MqTWallPatch("Stencil", g, 1f, zc, w, 1.29f, 1.513f, sten, new Rect(0.30f, 0.785f, 0.40f, 0.184f), 0.004f) != null) n++;
        }
        else MqNote("터널: M_ShelterStencil 없음 → 글자 건너뜀");

        var stain = MqMat("sStain");
        if (stain != null)
        {
            // 오른쪽 아치에서 흘러내린 자국 (글자 위)과 꼭대기 쪽 젖은 얼룩. 어깨 관의 벽 덮개(z -0.30)와 올라가는 전선관(z -1.08)을 비킨 자리
            if (MqTWallPatch("WallDrip", g, 1f, 0.07f, 0.56f, 1.65f, 3.05f, stain, ShellCellDrip) != null) n++;
            if (MqTWallPatch("WallDrip", g, 1f, -1.36f, 0.5f, 1.6f, 2.7f, stain, ShellCellDrip) != null) n++;
            if (MqTWallPatch("CeilDamp", g, 1f, -0.45f, 1.1f, 3.15f, 4.4f, stain, ShellCellDamp) != null) n++;
            // 바닥: 입구로 들이친 빗물이 마른 자리 (가운데 ~ 오른쪽)
            if (ShellPatch("FloorDamp", g, new Vector3(0.9f, MqTFloorY + 0.004f, -0.75f), Vector3.up, Vector3.forward, 2.2f, 1.7f, stain, ShellCellDamp) != null) n++;
        }
        var wet = MqMat("sOil");
        if (wet != null)
        {
            // 번들거리는 젖은 자리 (같은 얼룩 그림, 매끈한 재질)와 밸브 밑 기름 얼룩
            if (ShellPatch("FloorWet", g, new Vector3(0.45f, MqTFloorY + 0.006f, -0.45f), Vector3.up, Vector3.right, 1.1f, 2.4f, wet, ShellCellDamp) != null) n++;
            if (ShellPatch("FloorWet", g, new Vector3(1.25f, MqTFloorY + 0.006f, -1.55f), Vector3.up, Vector3.forward, 1.1f, 0.9f, wet, ShellCellDamp) != null) n++;
            if (ShellPatch("FloorOil", g, new Vector3(1.78f, MqTFloorY + 0.007f, -0.56f), Vector3.up, Vector3.forward, 0.5f, 0.4f, wet, ShellCellOil) != null) n++;
        }
        return n;
    }

    // 입구 쪽 바닥 젖음 (12-04 사용자 "네, 젖게"): 거리의 젖은 막(M_MenuWetFilm)을 같은 무늬 자리 그대로 터널 안 z -2.8까지 잇고,
    // 빗방울 무늬가 도는 작은 웅덩이 둘을 입구 가까이에. Tripo 판 윗면(0.04) 바로 위. 콜라이더 없음. 돌려주는 값 = 만든 물체 수
    static int MqTWetEntrance(Transform g)
    {
        int n = 0;
        const float x0 = -2.17f, x1 = 2.17f, z0 = -2.8f, z1 = 0.55f, y = MqTFloorY + 0.003f;
        var film = MqMat("mqGWet");
        if (film != null)
        {
            // UV는 거리 젖은 막과 같은 좌표 (MqGFilmX0..X1, Z0..Z1 → 0..1): 입구 턱에서 무늬가 끊기지 않는다
            System.Func<float, float, Vector2> UV = (x, z) => new Vector2((x - MqGFilmX0) / (MqGFilmX1 - MqGFilmX0), (z - MqGFilmZ0) / (MqGFilmZ1 - MqGFilmZ0));
            var v = new List<Vector3> { new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1) };
            var nr = new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var uv = new List<Vector2> { UV(x0, z0), UV(x1, z0), UV(x1, z1), UV(x0, z1) };
            MqObject("TunnelWetFilm", g, new Vector3(0f, y, 0f), Quaternion.identity, MqMesh("tunnel_wetfilm", v, nr, uv, new List<int> { 0, 3, 2, 0, 2, 1 }), film, false, true);
            n++;
        }
        var water = MqMat("mqGPuddle", "puddle");
        if (water != null)
        {
            MqGPuddle(g, new Vector3(0.55f, MqTFloorY + 0.006f, -0.35f), 0.55f, 0.38f, water, 5241, 18f);
            MqGPuddle(g, new Vector3(-1.15f, MqTFloorY + 0.006f, -1.25f), 0.42f, 0.30f, water, 5242, -32f);
            n += 2;
        }
        return n;
    }
}
