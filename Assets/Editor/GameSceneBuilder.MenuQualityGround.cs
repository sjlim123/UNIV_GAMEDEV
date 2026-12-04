using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 메인 화면 품질 2단계: 바닥 (도로 칠, 경계석, 보도블록, 모양 있는 웅덩이). 뼈대와 규칙은 GameSceneBuilder.MenuQuality.cs.
// 이 파일의 것: 묶음 Mq_Ground (Street 아래, 거리 좌표), 재질 열쇠 mqG*, 재질 파일 M_Menu{…}·M_PuddleMenu(웅덩이는 이름이 M_Puddle로 시작해야 한다), 그림 menu_ground_*,
// 예전 물체 Ground(MenuBackdrop 아래)·SidewalkL·SidewalkR·RoadLines·Crosswalk·Puddle 다섯 (Street 아래)
// 한국 길거리 도우미(KLine·KSlab·KPart·KDisc·KPolygon·Stain)는 도시 상태(RoadCenters 등)를 읽지 않고 M의 재질과 메시 묶음만 쓴다:
// 재질은 모두 MqMat으로 읽어, 한국 거리 재질이 없으면 예전 메뉴 재질로 대신하거나 그 조각을 건너뛴다. 난수는 쓰지 않는다 (자리는 모두 정해 둔 값)
public static partial class GameSceneBuilder
{
    // 열쇠, 재질 파일 이름(확장자 없이, Assets/Materials/Game), 파일이 없을 때 대신 읽는 M 열쇠 (null = 그 부분을 건너뛴다)
    static readonly string[] kMqMatsGround =
    {
        "mqGAsphalt", "M_MenuAsphalt", "wetAsphalt",
        "mqGPuddle", "M_PuddleMenu", "puddle",
        "mqGWet", "M_MenuWetFilm", null,
        "mqGPaver", "M_MenuPaver", "paver",
        "mqGKerb", "M_MenuKerb", "granite",
        "mqGPaintW", "M_MenuRoadPaintWhite", "paintW",
        "mqGPaintY", "M_MenuRoadPaintYellow", "paintY",
    };

    // 길: 경계석 안쪽 면 x ±7 (예전 인도 7~13), 인도 윗면 0.15. 거리 좌표 z = 월드 z - 6
    const float MqGRoadHalf = 7f, MqGKerbW = 0.2f, MqGKerbH = 0.16f, MqGGutterW = 0.35f;
    const float MqGPaintY = 0.004f, MqGPaintT = 0.006f; // 칠: 윗면 0.007 (도시와 같다)
    const float MqGCrossZ = 0.6f, MqGCrossLen = 3.2f;   // 횡단보도 가운데(예전 자리)와 길이
    // 젖은 막(물이 얇게 고인 자리): 월드 x -6.5~6.6, z 0.8~22 (입구 0.8까지는 터널 몫)
    const float MqGFilmX0 = -6.5f, MqGFilmX1 = 6.6f, MqGFilmZ0 = -5.2f, MqGFilmZ1 = 16f, MqGFilmY = 0.002f;

    // 예전 웅덩이 다섯 (Menu.cs:44, 거리 좌표 x·z, 크기 w·d, 지은 순서). yaw는 예전 물체에서 읽는다 (못 읽으면 seed 5의 계산값)
    static readonly float[] kMqGOldPuddles =
    {
        1.6f, -2.2f, 2.4f, 1.3f, -8.08f,
        -2.4f, 1.8f, 1.8f, 1.1f, -10.78f,
        3.8f, 4.5f, 2.8f, 1.6f, -11.85f,
        -0.8f, 9f, 3.2f, 1.4f, 6.27f,
        2.2f, 16f, 2.6f, 1.2f, -1.83f,
    };

    // 새 작은 웅덩이 (거리 좌표 x, z, 반지름 rx, rz, yaw, 높이): 입구 앞 낮은 자리 셋, 동쪽 도랑의 길쭉한 것, 먼 가로등 아래 둘
    static readonly float[] kMqGNewPuddles =
    {
        -0.9f, -3.4f, 0.6f, 0.42f, 20f, 0.012f,
        3.1f, -0.5f, 0.5f, 0.36f, -35f, 0.012f,
        0.6f, 3.6f, 0.55f, 0.4f, 60f, 0.012f,
        6.4f, 10.5f, 0.5f, 2.6f, 2f, 0.016f, // 도랑 띠(윗면 0.011) 위에 걸친다
        -3.4f, 20.5f, 1.3f, 0.75f, -15f, 0.012f,
        5.2f, 27.5f, 1.5f, 0.9f, 8f, 0.012f,
    };

    static float MqGStep(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // 준비 메뉴: 바닥 재질·그림을 만든다. 만든 재질은 made에 넣는다 (뼈대가 저장한다)
    static void MqPrepGround(List<Material> made)
    {
        const string tag = "[GameSceneBuilder] 메인 메뉴 품질 에셋(바닥): ";
        // 젖은 아스팔트: 예전 M_WetAsphalt(0.42, 0.44, 0.48)보다 조금 어둡고 매끈하게, 금 노멀만 얹는다 (색 디테일은 얹지 않는다: 밝기가 달라진다).
        // 색은 sRGB로 적는다: 이 값이 선형 밝기 0.82배 (0.34, 0.36, 0.40이면 0.66배로 너무 어둡다)
        var asphalt = TexMat("M_MenuAsphalt", "asphalt_02", new Color(0.38f, 0.40f, 0.44f), 0.66f);
        var crackN = AssetDatabase.LoadAssetAtPath<Texture2D>(CityGenDir + "/wall_cracks_normal.png");
        if (crackN != null)
        {
            asphalt.SetTexture("_DetailNormalMap", crackN);
            asphalt.SetFloat("_DetailAlbedoMapScale", 1f);
            asphalt.SetFloat("_DetailNormalMapScale", 0.8f);
            asphalt.SetTextureScale("_DetailAlbedoMap", new Vector2(0.45f, 0.45f)); // 바닥 상자 UV 1 = 5m → 금 무늬 11m마다
            asphalt.EnableKeyword("_DETAIL_MULX2");
            asphalt.DisableKeyword("_DETAIL_SCALED");
        }
        EditorUtility.SetDirty(asphalt);
        made.Add(asphalt);

        // 웅덩이: 함께 쓰는 M_Puddle과 같은 셰이더, 메뉴에서 빗방울 고리가 보이게 _RainAmp만 키운다 (이름이 M_Puddle로 시작해야 PuddleFx가 찾는다)
        var puddleShader = Shader.Find("BunkerLab/Puddle");
        if (puddleShader != null)
        {
            var p = LoadOrCreate("M_PuddleMenu", puddleShader);
            p.SetColor("_BaseColor", new Color(0.07f, 0.08f, 0.1f, 0.88f));
            p.SetFloat("_Smoothness", 0.95f);
            p.SetFloat("_WaveAmp", 0.0025f);
            p.SetFloat("_RippleAmp", 0.12f);
            p.SetFloat("_RainAmp", 0.04f);
            p.SetFloat("_SkyBoost", 1.1f);
            p.SetFloat("_EdgeFade", 0.35f);
            EditorUtility.SetDirty(p);
            made.Add(p);
        }
        else Debug.LogWarning(tag + "웅덩이 셰이더(BunkerLab/Puddle)가 없어 M_PuddleMenu를 만들지 않는다 (함께 쓰는 M_Puddle로 짓는다)");

        // 젖은 막: 물이 얇게 고인 자리만 어둡고 거울처럼 (알파 그림 한 장, 되풀이하지 않는다)
        var wet = MqTex("menu_ground_wet", 1024, 1024, false, 1024, () => MqGWetPixels(1024), alpha: true, repeat: false);
        if (wet != null) made.Add(ShellAlphaMat("M_MenuWetFilm", wet, 0.92f, -40)); // 큐 2960: 웅덩이(2970)보다 먼저
        else Debug.LogWarning(tag + "젖은 막 그림을 만들지 못해 M_MenuWetFilm을 건너뛴다");

        // 젖은 보도블록·경계석·도로 칠: 도시가 그려 둔 그림을 읽기만 한다 (없으면 건너뛰고 생성 때 도시 재질로 대신한다)
        var paverA = AssetDatabase.LoadAssetAtPath<Texture2D>(CityGenDir + "/street_paver.png");
        var paverN = AssetDatabase.LoadAssetAtPath<Texture2D>(CityGenDir + "/street_paver_normal.png");
        var granite = AssetDatabase.LoadAssetAtPath<Texture2D>(CityGenDir + "/street_granite.png");
        var paint = AssetDatabase.LoadAssetAtPath<Texture2D>(CityGenDir + "/street_paint.png");
        if (paverA != null) made.Add(KLitMat("M_MenuPaver", paverA, paverN, new Color(0.62f, 0.64f, 0.68f), 0.5f, 0f, 0.9f));
        if (granite != null) made.Add(KLitMat("M_MenuKerb", granite, null, new Color(0.6f, 0.62f, 0.66f), 0.55f, 0f));
        if (paint != null)
        {
            // 비에 젖어 조금 어둡고 반들거리는 칠 (밝은 흰색이 가로등·보정에 번지지 않게)
            foreach (var (name, tint) in new[] { ("M_MenuRoadPaintWhite", new Color(0.6f, 0.61f, 0.62f)), ("M_MenuRoadPaintYellow", new Color(0.62f, 0.46f, 0.1f)) })
            {
                var m = KPaintMat(name, paint, tint);
                m.SetFloat("_Smoothness", 0.45f);
                EditorUtility.SetDirty(m);
                made.Add(m);
            }
        }
        if (paverA == null || granite == null || paint == null)
            Debug.LogWarning(tag + "도시 길거리 그림(Assets/Generated/City/street_*.png)이 없어 일부 재질을 건너뛴다 ('도시 씬만 생성'을 먼저)");
    }

    // 젖은 막의 알파 그림: u = 월드 x (MqGFilmX0~X1), v = 거리 z (MqGFilmZ0~Z1). 큰 얼룩 + 바퀴 자국 + 길 가장자리 + 입구 앞 흘러내린 물
    static Color32[] MqGWetPixels(int N)
    {
        var px = new Color32[N * N];
        float[] ruts = { -6.05f, -4.45f, -2.55f, -0.95f, 0.95f, 2.55f, 4.45f, 6.05f }; // 차로 가운데 ±1.75·±5.25에서 바퀴 ±0.8
        for (int y = 0; y < N; y++)
        {
            float v = (y + 0.5f) / N, wz = Mathf.Lerp(MqGFilmZ0, MqGFilmZ1, v) + 6f;
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, wx = Mathf.Lerp(MqGFilmX0, MqGFilmX1, u);
                float big = ShFbm(u, v, 4, 6, 4, 5210), fine = ShFbm(u, v, 22, 36, 3, 5220);
                float pool = MqGStep(0.44f, 0.62f, big * 0.8f + fine * 0.2f);
                float rut = 0f;
                foreach (float xc in ruts) rut = Mathf.Max(rut, Mathf.Exp(-(wx - xc) * (wx - xc) / (0.22f * 0.22f)));
                rut *= MqGStep(0.35f, 0.7f, ShFbm(u, v, 3, 14, 3, 5230));
                float edge = MqGStep(4.6f, 6.4f, Mathf.Abs(wx));
                float mouth = (1f - MqGStep(0.8f, 6.5f, wz)) * (1f - MqGStep(2.4f, 3.6f, Mathf.Abs(wx)));
                float a = 0.1f + 0.55f * pool + 0.3f * rut + 0.4f * edge * (0.5f + 0.5f * fine) + 0.35f * mouth * (0.6f + 0.4f * fine);
                a = Mathf.Clamp01(a) * 0.66f;
                a *= MqGStep(0f, 0.02f, u) * MqGStep(0f, 0.02f, 1f - u) * MqGStep(0f, 0.02f, v) * MqGStep(0f, 0.25f, 1f - v); // 가장자리는 스며들 듯
                px[y * N + x] = new Color32(10, 11, 14, (byte)(a * 255f));
            }
        }
        return px;
    }

    // 2단계: 예전 인도·차선·횡단보도·네모 웅덩이를 지우고 새 바닥을 놓는다 (웅덩이 자리·크기·방향은 예전 값을 잇는다)
    static void MqStage2Ground(MqCtx c)
    {
        if (c.street == null) return;
        // 예전 웅덩이의 자리·방향·크기를 지우기 전에 읽는다 (다섯이 아니면 정해 둔 값)
        var olds = MqFindAll(c.street, "Puddle");
        var spec = (float[])kMqGOldPuddles.Clone();
        if (olds.Count == 5)
            for (int i = 0; i < 5; i++)
            {
                var t = olds[i];
                var mf = t.GetComponent<MeshFilter>();
                spec[i * 5] = t.localPosition.x;
                spec[i * 5 + 1] = t.localPosition.z;
                if (mf != null && mf.sharedMesh != null) { spec[i * 5 + 2] = mf.sharedMesh.bounds.size.x; spec[i * 5 + 3] = mf.sharedMesh.bounds.size.z; }
                spec[i * 5 + 4] = Mathf.DeltaAngle(0f, t.localEulerAngles.y);
            }
        else MqNote($"바닥: 예전 웅덩이가 {olds.Count}개라 정해 둔 자리·방향을 썼다");
        MqRemove(c.street, "SidewalkL", "SidewalkR", "RoadLines", "Crosswalk", "Puddle");

        // 길바닥: 물체는 그대로 두고 재질만 메뉴 전용 젖은 아스팔트로 (준비 메뉴를 돌리지 않았으면 예전 그대로)
        var ground = c.root != null ? c.root.Find("Ground") : null;
        var groundR = ground != null ? ground.GetComponent<MeshRenderer>() : null;
        if (groundR != null && MqHas("mqGAsphalt")) groundR.sharedMaterial = MqMat("mqGAsphalt");

        var g = MqGroup(c.street, "Ground");
        MqGSidewalks(g);
        MqGRoadPaint(g);
        MqGWetAndPuddles(g, spec);
        foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off; // 납작한 것뿐: 그림자를 드리우지 않는다
    }

    // 인도: 보도블록 판(예전 인도와 같은 자리·높이) + 화강석 경계석 + 도랑 띠 + 횡단보도 들머리 점자블록 + 빗물받이 + 나무 구덩이
    static void MqGSidewalks(Transform g)
    {
        var paver = MqMat("mqGPaver", "paver", "wetConcrete");
        var kerbMat = MqMat("mqGKerb", "granite", "wetConcrete");
        var gutter = MqMat("wetConcrete", "floor");
        float px0 = MqGRoadHalf + MqGKerbW, pw = 13f - px0; // 판은 경계석 뒤 7.2~13
        foreach (float sx in new[] { -1f, 1f })
        {
            // 콜라이더는 예전 인도 둘의 몫만큼만 둔다 (수가 늘지 않는다)
            KSlab("SidewalkPaver", g, new Vector3(sx * (px0 + pw / 2f), KSideY / 2f, 25f), new Vector3(pw, KSideY, 100f), paver, 2f, new Vector2(sx < 0 ? -13f : px0, -25f));
            Box("Gutter", g, new Vector3(sx * (MqGRoadHalf - MqGGutterW / 2f), 0.006f, 25f), new Vector3(MqGGutterW, 0.01f, 100f), gutter, 1f, false);
        }
        // 경계석: 동쪽은 보이는 구간(거리 z -6~26)을 1m 돌 하나씩, 그 밖과 서쪽(화면에 거의 안 나온다)은 긴 토막
        var kerb = new List<CombineInstance>();
        float kx = MqGRoadHalf + MqGKerbW / 2f;
        var stone = new Vector3(MqGKerbW, MqGKerbH, 0.98f);
        for (float s = -5.5f; s < 26f; s += 1f)
        {
            if (Mathf.Abs(s - 9.5f) < 0.1f || Mathf.Abs(s - 10.5f) < 0.1f) continue; // 빠진 돌 둘 (아래)
            KPart(kerb, stone, 1f, new Vector3(kx, MqGKerbH / 2f, s), Quaternion.identity);
        }
        KPart(kerb, stone, 1f, new Vector3(6.5f, MqGKerbW / 2f, 9.8f), Quaternion.Euler(0f, 28f, 90f));        // 길 쪽으로 넘어져 누운 돌
        KPart(kerb, stone, 1f, new Vector3(kx - 0.02f, 0.065f, 10.5f), Quaternion.Euler(4f, -6f, -11f));       // 제자리에서 기울어 내려앉은 돌
        KPart(kerb, new Vector3(MqGKerbW, MqGKerbH, 49f), 1f, new Vector3(kx, MqGKerbH / 2f, 50.5f), Quaternion.identity);
        KPart(kerb, new Vector3(MqGKerbW, MqGKerbH, 19f), 1f, new Vector3(kx, MqGKerbH / 2f, -15.5f), Quaternion.identity);
        KPart(kerb, new Vector3(MqGKerbW, MqGKerbH, 100f), 1f, new Vector3(-kx, MqGKerbH / 2f, 25f), Quaternion.identity);
        CombineInto(g, "Kerb", kerb, kerbMat);

        var tactile = MqMat("tactile");
        if (tactile != null)
            foreach (float sx in new[] { -1f, 1f })
                Box("Tactile", g, new Vector3(sx * 7.9f, KSideY + 0.003f, MqGCrossZ), new Vector3(1.2f, 0.006f, MqGCrossLen), tactile, 0.6f, false);
        var grate = MqMat("grate");
        if (grate != null)
            foreach (var (x, z) in new[] { (6.82f, 3.2f), (6.82f, 13.6f), (6.82f, 23f), (-6.82f, 30f) })
                Box("Drain", g, new Vector3(x, 0.016f, z), new Vector3(0.3f, 0.006f, 0.5f), grate, 0.5f, false);
        // 죽은 가로수 밑동의 철 덮개 (나무 자리 Menu.cs:70-71)
        var pit = MqMat("treeGrate");
        if (pit != null)
            foreach (var (x, z) in new[] { (9f, 6f), (-9f, 30f) })
                Box("TreePit", g, new Vector3(x, KSideY + 0.003f, z), new Vector3(1.3f, 0.006f, 1.3f), pit, 0.65f, false);
    }

    // 도로 칠: 가운데 황색 겹선, 흰 차로 점선, 횡단보도(예전 자리), 정지선, 직진 화살표 둘, 맨홀 둘
    static void MqGRoadPaint(Transform g)
    {
        const float y = MqGPaintY, t = MqGPaintT;
        var yellow = new List<CombineInstance>();
        var white = new List<CombineInstance>();
        float crossN = MqGCrossZ + MqGCrossLen / 2f; // 횡단보도 북쪽 끝 (거리 z 2.2)
        foreach (float dx in new[] { -0.17f, 0.17f }) KLine(yellow, 0f, dx, crossN + 1.2f, 72f, true, 0.12f, y, t);
        foreach (float dx in new[] { -3.5f, 3.5f })
            for (float s = 5f; s < 70f; s += 8f) KLine(white, 0f, dx, s, s + 3f, true, 0.12f, y, t);
        // 횡단보도: 줄무늬 13개 (0.5m, 틈 0.5m), x -6~6
        var stripe = BoxMesh(new Vector3(0.5f, t, MqGCrossLen), 1.5f);
        for (int k = 0; k < 13; k++)
            white.Add(new CombineInstance { mesh = stripe, transform = Matrix4x4.TRS(new Vector3(-6f + k, y, MqGCrossZ), Quaternion.identity, Vector3.one) });
        // 정지선: 입구 쪽(-z)으로 오는 차로 = 서쪽 차로 (우측통행). 입구 앞 남쪽에는 두지 않는다 (막다른 길)
        white.Add(new CombineInstance { mesh = BoxMesh(new Vector3(6.2f, t, 0.45f), 1.5f), transform = Matrix4x4.TRS(new Vector3(-3.5f, y, crossN + 0.85f), Quaternion.identity, Vector3.one) });
        // 직진 화살표: 서쪽 안 차로는 입구 쪽으로, 동쪽 안 차로는 멀어지는 쪽으로 (도시와 같은 모양)
        var shaft = KPolygon("arrow_s_shaft", new[] { new Vector2(-0.15f, -1.2f), new Vector2(0.15f, -1.2f), new Vector2(0.15f, 0.4f), new Vector2(-0.15f, 0.4f) }, t);
        var head = KPolygon("arrow_s_head", new[] { new Vector2(-0.5f, 0.4f), new Vector2(0.5f, 0.4f), new Vector2(0f, 1.3f) }, t);
        float ay = y - t / 2f + 0.0015f;
        foreach (var (x, z, yaw) in new[] { (-1.75f, 14f, 180f), (1.75f, 12f, 0f) })
        {
            var m = Matrix4x4.TRS(new Vector3(x, ay, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            white.Add(new CombineInstance { mesh = shaft, transform = m });
            white.Add(new CombineInstance { mesh = head, transform = m });
        }
        CombineInto(g, "RoadPaintYellow", yellow, MqMat("mqGPaintY", "paintY", "line"));
        CombineInto(g, "RoadPaintWhite", white, MqMat("mqGPaintW", "paintW", "crossPaint"));

        var cover = MqMat("manhole");
        if (cover != null)
        {
            var disc = KDisc("manhole", 0.33f, 24, 0.008f);
            foreach (var (x, z) in new[] { (2.4f, 7.1f), (-1.4f, 26f) })
                MqObject("Manhole", g, new Vector3(x, 0.003f, z), Quaternion.Euler(0f, z * 7f, 0f), disc, cover);
        }
    }

    // 젖은 막 한 장 + 웅덩이: 예전 다섯(자리·방향 그대로, 네모 대신 들쭉날쭉한 얼룩)과 새 작은 것 여섯
    static void MqGWetAndPuddles(Transform g, float[] old)
    {
        var film = MqMat("mqGWet");
        if (film != null)
        {
            var v = new List<Vector3> { new Vector3(MqGFilmX0, 0f, MqGFilmZ0), new Vector3(MqGFilmX1, 0f, MqGFilmZ0), new Vector3(MqGFilmX1, 0f, MqGFilmZ1), new Vector3(MqGFilmX0, 0f, MqGFilmZ1) };
            var n = new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var uv = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            var mesh = MqMesh("ground_wetfilm", v, n, uv, new List<int> { 0, 3, 2, 0, 2, 1 });
            MqObject("WetFilm", g, new Vector3(0f, MqGFilmY, 0f), Quaternion.identity, mesh, film, false, true);
        }
        var water = MqMat("mqGPuddle", "puddle");
        if (water == null) return;
        // 얼룩 메시는 반지름이 0.45~1(평균 0.72)이라 예전 상자의 반 크기보다 조금 크게 잡는다 (넓이는 예전과 비슷하다)
        for (int i = 0; i + 4 < old.Length; i += 5)
            MqGPuddle(g, new Vector3(old[i], 0.012f, old[i + 1]), old[i + 2] * 0.5f * 1.2f, old[i + 3] * 0.5f * 1.25f, water, 5201 + i / 5, old[i + 4]);
        var p = kMqGNewPuddles;
        for (int i = 0; i + 5 < p.Length; i += 6)
            MqGPuddle(g, new Vector3(p[i], p[i + 5], p[i + 1]), p[i + 2], p[i + 3], water, 5211 + i / 6, p[i + 4]);
    }

    // 웅덩이 하나 (KPuddle과 같은 얼룩 메시). 정적 배칭에서 뺀다: 합쳐지면 정점이 월드 좌표가 되어
    // 웅덩이 셰이더가 '가운데 꼭짓점'(물체 좌표 0)을 찾지 못하고 가장자리 흐림이 꺼진다 (Puddle.shader의 fanFog)
    static void MqGPuddle(Transform g, Vector3 pos, float rx, float rz, Material water, int seed, float yaw)
    {
        var go = Stain("Puddle", g, pos, rx, rz, water, seed, new Vector3(0f, yaw, 0f));
        GameObjectUtility.SetStaticEditorFlags(go, 0);
    }
}
