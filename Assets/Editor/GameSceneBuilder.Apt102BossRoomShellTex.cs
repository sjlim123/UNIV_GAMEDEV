using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 102동 옥탑 기계실(보스 방) 껍데기의 그림과 재질 (맵 리팩토링, 2026-12-04). 그림은 모두 코드로 그린다 (Assets/Generated/Apt102BossRoom).
// 102동 생성기는 재질·그림·글꼴을 만들지 않고 읽기만 한다 (지킴 검사가 새 재질 파일을 어긋난 것으로 센다).
// 그래서 여기 메뉴가 생성 전에 한 번 그림 넷과 재질 열하나를 만들어 두고, 생성 때는 BsMaterialsBegin이 파일을 불러 쓴다. 없으면 예전 재질로 짓는다.
// 함께 쓰는 재질(M_AptWall·M_ConcreteFloor·M_DirtyConcrete·M_SteelGrey 등)은 건드리지 않는다: 모두 새 이름의 파일이다.
// 이름 앞부분은 타격 효과(ImpactSurface.cs)의 판정을 잇는다: M_AptWall…·M_ConcreteFloor…·M_DirtyConcrete…·M_ConcreteWall… = 콘크리트(목록에 없음),
// M_RustyMetal…·M_PaintRed… = 쇠. 발소리(Footsteps.cs)는 바닥 물체 이름 "Floor"(건물 안)로 정해져 재질과 상관없다.
// 밝기 (사용자 12-03: 적이 잘 보이게 빛을 6/18로 올린 방): 벽·바닥·천장의 평균 알베도를 예전과 같게 맞췄다 (선형 값, 작업 노트 research.md)
//  - 벽: 바탕·색은 M_AptWall 그대로, 디테일 그림의 평균 배수 ≈ 1.0 (BsWallGain)
//  - 바닥: 방공호 바닥 디테일(평균 0.96)을 곱하는 만큼 색을 0.68 → 0.69로
//  - 천장: 예전 금 디테일(평균 0.40) 대신 방공호 천장 디테일(평균 0.405): 색 0.66 → 0.655
public static partial class GameSceneBuilder
{
    const string BsTexDir = "Assets/Generated/Apt102BossRoom";
    const string BsTexVersion = "bossroom-r3-1"; // 그림 코드를 고치면 올린다 (.meta의 userData와 견준다)
    const float BsPipeTint = 0.8f;               // 칠한 배관의 색 (sRGB 값)

    // M 열쇠, 재질 파일 이름, 파일이 없을 때 대신 읽는 M 열쇠 (null = 대신할 것 없음: 그 판은 만들지 않는다)
    static readonly string[] kBsMatTable =
    {
        "bsWall", "M_AptWall_BossRoom", "aptWall",
        "bsFloor", "M_ConcreteFloor_BossRoom", "floor",
        "bsCeil", "M_DirtyConcrete_BossRoom", "dirty",
        "bsBase", "M_ConcreteWall_BossRoomBase", "steelGrey",
        "bsPipe", "M_RustyMetal_BossRoomPipe", "steelGrey",
        "bsSteel", "M_RustyMetal_BossRoomSteel", "metal",
        "bsValve", "M_PaintRed_BossRoomValve", "paintRed",
        "bsCable", null, "tire",
        "bsStain", "M_BossRoomStain", null,
        "bsOil", "M_BossRoomOil", null,
        "bsMarks", "M_BossRoomMarks", null,
        "bsStencil", "M_BossRoomStencil", null,
    };
    // 이번 생성에서 파일로 불러온 열쇠 (대신 읽은 예전 재질은 들지 않는다)
    static readonly HashSet<string> kBsLoaded = new HashSet<string>();

    // 생성 때: 재질 파일을 불러 M에 잠깐 넣는다 (배관 도우미 PkAsm이 M에서 재질을 찾는다). 만들거나 고치지 않는다. 없는 파일 이름들을 돌려준다
    static string BsMaterialsBegin()
    {
        kBsLoaded.Clear();
        var lost = new List<string>();
        for (int i = 0; i < kBsMatTable.Length; i += 3)
        {
            string key = kBsMatTable[i], file = kBsMatTable[i + 1], fallback = kBsMatTable[i + 2];
            var m = file != null ? AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{file}.mat") : null;
            if (m != null)
            {
                // 불러올 때 URP 검증이 남긴 '저장 안 됨' 표시를 지운다 (파일은 그대로). 파일을 못 읽어도(다른 프로세스가 잡고 있음) 재질은 그대로 쓴다
                try { KSyncKept(m); }
                catch (System.Exception e) { Debug.LogWarning("[GameSceneBuilder] Apt102 보스 방 껍데기: 재질 표시를 맞추지 못함 " + file + " — " + e.Message); }
                M[key] = m;
                kBsLoaded.Add(key);
                continue;
            }
            if (file != null) lost.Add(file);
            if (fallback != null && M.TryGetValue(fallback, out var old) && old != null) M[key] = old;
            else M.Remove(key);
        }
        return string.Join(", ", lost);
    }

    // 생성 끝: 넣었던 열쇠를 뺀다 (다른 생성기가 M의 열쇠를 보고 갈라진다)
    static void BsMaterialsEnd()
    {
        for (int i = 0; i < kBsMatTable.Length; i += 3) M.Remove(kBsMatTable[i]);
    }

    // ================= 메뉴: 그림과 재질 만들기 (102동 생성 전에 한 번) =================

    [MenuItem("Tools/핵폭발 생존/보스 방 껍데기 그림·재질 만들기 (102동)")]
    static void BsBuildMaterials()
    {
        const string tag = "[GameSceneBuilder] 보스 방 껍데기: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return; }

        // 그림 넷 (새로 그린다)
        Texture2D wallA, wallN, marks, stencil;
        try
        {
            wallA = BsTex("bossroom_wall_detail", 1024, 1024, false, () => BsWallPixels(6100, 1024, 1024, 0), srgb: false);
            wallN = BsTex("bossroom_wall_detail_normal", 1024, 1024, true, () => BsWallPixels(6100, 1024, 1024, 1));
            marks = BsTex("bossroom_marks", 1024, 1024, false, () => BsMarksPixels(6200, 1024), alpha: true, repeat: false);
            stencil = BsTex("bossroom_stencils", 1024, 512, false, BsStencilPixels, alpha: true, repeat: false, keepSharp: true);
        }
        finally { KReleaseFonts(); }
        if (wallA == null || wallN == null || marks == null || stencil == null) { Debug.LogWarning(tag + "그림을 만들지 못해 재질을 만들지 않았다"); return; }
        // 방공호 1·2라운드 그림을 그대로 쓴다 (읽기만. 없으면 그 재질은 그림 없이)
        var floorA = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrimeDir}/shell_floor_detail.png");
        var floorN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrimeDir}/shell_floor_detail_normal.png");
        var floorS = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrimeDir}/shell_floor_smooth.png");
        var ceilA = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrimeDir}/shell_ceiling_detail.png");
        var ceilN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrimeDir}/shell_ceiling_detail_normal.png");
        var stains = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrimeDir}/shell_stains.png");
        var paintA = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrimeDir}/pipe_paint_r2a.png");
        var paintN = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrimeDir}/pipe_paint_r2a_normal.png");
        var lostTex = new List<string>();
        if (floorA == null) lostTex.Add("shell_floor_detail");
        if (ceilA == null) lostTex.Add("shell_ceiling_detail");
        if (stains == null) lostTex.Add("shell_stains");
        if (paintA == null) lostTex.Add("pipe_paint_r2a");
        if (lostTex.Count > 0) Debug.LogWarning(tag + "방공호 그림이 없다 (방공호 씬을 먼저 생성하세요). 바닥·천장 재질은 만들지 않고(생성 때 예전 재질 그대로: 디테일 없이 만들면 밝기가 어긋난다) 얼룩·기름 판은 빠진다: " + string.Join(", ", lostTex));

        int fresh = 0;
        for (int i = 0; i < kBsMatTable.Length; i += 3)
        {
            string file = kBsMatTable[i + 1];
            if (file == null || AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/{file}.mat") != null) continue;
            // 이번에 만들지 않는 것은 세지 않는다
            if ((file == "M_ConcreteFloor_BossRoom" && floorA == null) || (file == "M_DirtyConcrete_BossRoom" && ceilA == null)) continue;
            if ((file == "M_BossRoomStain" || file == "M_BossRoomOil") && stains == null) continue;
            fresh++;
        }
        // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장한다: 메모리에서 틀어진 다른 재질이 함께 저장되지 않게 먼저 정리한다 (Tripo 재질 메뉴와 같다)
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials("apt_bossroom_shell_mats"));
        }

        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false; // 있는 재질에도 값을 다시 쓴다
        try
        {
            const float tile = 3f; // AptTBox·AptTSlab 상자의 UV는 3 m에 한 장
            // 벽·기둥: 바탕과 색은 M_AptWall 그대로, 그 위에 허리 높이 2색 칠·거푸집 이음·폼타이 구멍을 한 겹 (가로 4 m × 세로 벽 높이 4.2 m에 한 장)
            mats.Add(ShellDetailMat("M_AptWall_BossRoom", "concrete_wall_008", new Color(0.8f, 0.76f, 0.7f), 0.1f, wallA, wallN, new Vector2(tile / BsWallSpan, tile / BsWallH), 1f));
            // 바닥: 줄눈·얼룩 디테일(5 m에 한 장)과 닳아 반들거리는 매끈함 그림
            // 색은 디테일을 곱한 밝기에 맞춘 값이라, 디테일 그림이 없으면 만들지 않는다 (생성 때 예전 재질로 대신한다)
            if (floorA != null)
            {
                var floor = ShellDetailMat("M_ConcreteFloor_BossRoom", "concrete_floor_worn_001", new Color(0.69f, 0.69f, 0.675f), 0.2f, floorA, floorN, new Vector2(tile / ShellFlatSpan, tile / ShellFlatSpan), 1f);
                if (floorS != null)
                {
                    floor.SetTexture("_MetallicGlossMap", floorS);
                    floor.EnableKeyword("_METALLICSPECGLOSSMAP");
                    floor.SetFloat("_SmoothnessTextureChannel", 0);
                    floor.SetFloat("_Smoothness", 1f);
                }
                mats.Add(floor);
            }
            // 천장·보: 널 거푸집 자국 (밝기는 예전 금 디테일과 같다)
            if (ceilA != null)
                mats.Add(ShellDetailMat("M_DirtyConcrete_BossRoom", "dirty_concrete", new Color(0.655f, 0.655f, 0.645f), 0.12f, ceilA, ceilN, new Vector2(tile / ShellFlatSpan, tile / ShellFlatSpan), 1f));
            // 걸레받이: 어둡게 칠한 콘크리트
            mats.Add(TexMat("M_ConcreteWall_BossRoomBase", "concrete_wall_008", new Color(0.3f, 0.3f, 0.285f), 0.22f));
            // 칠한 배관 (방공호 배관 그림: 바랜 녹회색 칠과 녹). 큰 관이 하나뿐인 빛(6/18)에서 41 cm라 흰색 그대로면 하얗게 뜨는 구간이 길다:
            // 색을 0.8(선형 0.60)로 눌러 평균 알베도 0.133 → 0.080 (예전 회색 강철 0.048). 사진에서 그래도 뜨면 0.62(= 예전 밝기)까지 낮춘다
            var paint = TexMat("M_RustyMetal_BossRoomPipe", null, new Color(BsPipeTint, BsPipeTint, BsPipeTint), 0.3f, 0.15f);
            if (paintA != null)
            {
                paint.SetTexture("_BaseMap", paintA);
                paint.SetTexture("_MainTex", paintA);
                if (paintN != null)
                {
                    paint.SetTexture("_BumpMap", paintN);
                    paint.SetFloat("_BumpScale", 1f);
                    paint.EnableKeyword("_NORMALMAP");
                }
            }
            else
            {
                paint.SetColor("_BaseColor", new Color(0.285f, 0.335f, 0.285f));
                paint.SetColor("_Color", new Color(0.285f, 0.335f, 0.285f));
            }
            mats.Add(paint);
            // 걸이·플랜지·볼트·전선 받침·기둥 모서리쇠: 칠 없는 녹슨 강철
            mats.Add(TexMat("M_RustyMetal_BossRoomSteel", "rusty_metal_02", new Color(0.56f, 0.5f, 0.45f), 0.26f, 0.45f));
            // 밸브 핸드휠: 바랜 붉은 칠
            mats.Add(TexMat("M_PaintRed_BossRoomValve", "rusty_metal_02", new Color(0.46f, 0.13f, 0.09f), 0.3f, 0.3f));
            // 알파 판: 얼룩(방공호 얼룩 그림), 기름(같은 그림, 번들거림), 바닥·벽 표시, 글자
            if (stains != null)
            {
                // 큐를 모두 다르게: 얼룩 2979 < 기름 2980 < 표시 2981 < 글자 2982 (같은 큐면 겹친 자리의 섞는 순서가 카메라 자리에 따라 바뀐다)
                mats.Add(ShellAlphaMat("M_BossRoomStain", stains, 0.08f, -21));
                mats.Add(ShellAlphaMat("M_BossRoomOil", stains, 0.7f, -20));
            }
            mats.Add(ShellAlphaMat("M_BossRoomMarks", marks, 0.15f, -19));
            mats.Add(ShellAlphaMat("M_BossRoomStencil", stencil, 0.1f, -18));
            foreach (var m in mats)
            {
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m); // 이 파일만 저장한다 (SaveAssets는 부르지 않는다)
            }
        }
        finally
        {
            kKeepMaterials = keepWas;
            // 이 메뉴가 만든 재질을 '이번에 만든 재질' 목록에 남기지 않는다: 남으면 다음 '씬만 생성'이 그 재질을 불러 쓰기에서 빼고 다시 쓴다
            foreach (var m in mats) { kCreated.Remove(m); kWritten.Remove(m); }
        }
        if (fresh > 0) Debug.LogWarning(tag + $"재질 파일 {fresh}개를 새로 만들었다. URP가 다음 에디터 틱에 프로젝트 전체를 저장한다 (저장하지 않은 다른 에셋도 함께 저장된다)");
        Debug.Log(tag + $"그림 4장 ({BsTexDir}), 재질 {mats.Count}개 (새로 만든 것 {fresh}개). 이어서 '삼일아파트 102동 씬만 생성'");
    }

    // 그림 한 장: 표시(BsTexVersion)가 같고 파일이 있으면 그대로 불러 쓰고, 아니면 paint로 그려 저장한다 (방공호의 ShellTex와 같은 방식, 폴더만 다르다)
    // keepSharp: 설정의 텍스처 품질(낮음·중간 = 밉 1~2단 건너뜀)을 타지 않는다. 작은 글자가 있는 글자 그림만
    static Texture2D BsTex(string name, int w, int h, bool normal, System.Func<Color32[]> paint, bool alpha = false, bool repeat = true, bool srgb = true, bool keepSharp = false)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Generated")) AssetDatabase.CreateFolder("Assets", "Generated");
        if (!AssetDatabase.IsValidFolder(BsTexDir)) AssetDatabase.CreateFolder("Assets/Generated", "Apt102BossRoom");
        string path = $"{BsTexDir}/{name}.png";
        string stamp = BsTexVersion + ":" + w + "x" + h;
        var old = AssetImporter.GetAtPath(path) as TextureImporter;
        if (old != null && old.userData == stamp && File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var px = paint();
        if (px == null || px.Length != w * h)
        {
            Debug.LogWarning("[GameSceneBuilder] 보스 방 껍데기 그림을 그리지 못함: " + name);
            return null;
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        var png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        if (KWriteIfChanged(path, png) || old == null) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        if (AssetImporter.GetAtPath(path) is TextureImporter imp)
        {
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = srgb && !normal; // 디테일 맵은 선형: sRGB로 들여오면 0.5 회색이 '그대로'가 아니라 0.43배가 된다
            imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.alphaIsTransparency = alpha;
            imp.mipmapEnabled = true;
            imp.ignoreMipmapLimit = keepSharp;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 6;
            imp.maxTextureSize = 1024;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.userData = stamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- 글자 (1024×512, 네 줄. v는 아래가 0) ----------
    //  맨 윗줄: '기계실' (왼쪽 반) · '1호' · '2호'          — 벽에 바로 찍은 크림색 스텐실
    //  둘째 줄: 흰 판에 붉은 글씨 '물탱크실 · 관계자 외 출입금지'
    //  셋째 줄: 노란 판에 검은 글씨 '고압 위험' (왼쪽 반) · 바닥용 노란 스텐실 '적치 금지' (오른쪽 반)
    //  넷째 줄: 흰 판 '승강기 권상기' (붉은 제목) + '운전 중 접근 금지 · 점검 시 전원 차단'
    // 낡음은 가볍게 (사용자 12-03: 방공호 스텐실이 너무 벗겨져 읽기 어려웠다): 벗겨짐 최대 30 %, 바램 0.9~1
    static Color32[] BsStencilPixels()
    {
        const int w = 1024, h = 512;
        var font = KFontFor("Fonts/DoHyeon-Regular", "기계실호물탱크관자외출입금지고압위험적치승강권상운전중접근점검시원차단");
        if (font == null || font.font == null) return null;
        var cream = new Color(0.88f, 0.85f, 0.74f);
        var red = new Color(0.62f, 0.09f, 0.06f);
        var dark = new Color(0.07f, 0.07f, 0.065f);
        var plateW = new Color(0.8f, 0.79f, 0.74f);
        var plateY = new Color(0.8f, 0.62f, 0.1f);
        var paintY = new Color(0.82f, 0.64f, 0.12f);
        var px = new Color[w * h];
        // 칸마다 바탕색을 글자색으로 깔아 둔다 (알파 0): 가장자리가 검게 번지지 않는다
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var bg = j >= 384 ? cream : j >= 256 ? plateW : j >= 128 ? (i < 512 ? plateY : paintY) : plateW;
                px[j * w + i] = new Color(bg.r, bg.g, bg.b, 0f);
            }
        // 판: 모서리를 굴린 네모 (칸 가장자리에서 6 px 안쪽)와 5 px 테두리 선
        System.Action<int, int, int, int, Color, Color> Plate = (xa, ya, xb, yb, fill, rim) =>
        {
            for (int j = ya; j < yb; j++)
                for (int i = xa; i < xb; i++)
                {
                    float dx = Mathf.Min(i - xa, xb - 1 - i), dy = Mathf.Min(j - ya, yb - 1 - j);
                    float d = Mathf.Min(dx, dy) - 6f;
                    if (dx < 16f && dy < 16f) d = 10f - Mathf.Sqrt((16f - dx) * (16f - dx) + (16f - dy) * (16f - dy));
                    float cover = Mathf.Clamp01(d + 0.5f);
                    if (cover <= 0f) continue;
                    var c = d < 5f ? rim : fill;
                    px[j * w + i] = new Color(c.r, c.g, c.b, cover);
                }
        };
        Plate(0, 256, 1024, 384, plateW, red);
        Plate(0, 128, 512, 256, plateY, dark);
        Plate(0, 0, 1024, 128, plateW, dark);
        // 글자: 폭이 maxW를 넘으면 그만큼 줄여 다시 그린다 (옆 칸으로 넘어가지 않게). KText는 색을 덮임만큼 섞으므로 덮임만 따로 층에 받는다
        var layer = new Color[w * h];
        int blank = 0; // 못 그린 줄 수 (KText는 글자판을 못 뜨면 0을 돌려준다)
        System.Action<string, int, float, float, float, Color> T = (text, size, cx, cy, maxW, color) =>
        {
            for (int pass = 0; pass < 2; pass++)
            {
                System.Array.Clear(layer, 0, layer.Length);
                float wide = KText(layer, w, h, font, text, size, cx, cy, new Color(1f, 1f, 1f, 1f), 0.5f, KTextMaxRequest);
                if (wide <= 0f) { blank++; return; }
                if (wide <= maxW) break;
                size = Mathf.Max(12, Mathf.FloorToInt(size * maxW / wide * 0.98f));
            }
            for (int k = 0; k < layer.Length; k++)
            {
                float a = layer[k].r;
                if (a <= 0f) continue;
                var old = px[k];
                px[k] = old.a <= 0f
                    ? new Color(color.r, color.g, color.b, a)
                    : new Color(Mathf.Lerp(old.r, color.r, a), Mathf.Lerp(old.g, color.g, a), Mathf.Lerp(old.b, color.b, a), Mathf.Max(old.a, a));
            }
        };
        T("기계실", 100, 256f, 448f, 470f, cream);
        T("1호", 100, 640f, 448f, 220f, cream);
        T("2호", 100, 896f, 448f, 220f, cream);
        T("물탱크실 · 관계자 외 출입금지", 66, 512f, 320f, 950f, red);
        T("고압 위험", 84, 256f, 192f, 440f, dark);
        T("적치 금지", 88, 768f, 192f, 470f, paintY);
        T("승강기 권상기", 46, 512f, 90f, 950f, red);
        T("운전 중 접근 금지 · 점검 시 전원 차단", 34, 512f, 38f, 950f, dark);
        // 빈 글자 그림에 표시(BsTexVersion)가 찍히면 다음 실행이 그대로 불러 쓴다: 저장하지 않고 그만둔다
        if (blank > 0) { Debug.LogWarning("[GameSceneBuilder] 보스 방 껍데기: 글자 " + blank + "줄을 그리지 못했다 (글꼴 글자판). 글자 그림을 저장하지 않는다"); return null; }
        // 낡음: 조금 벗겨지고 조금 바랬다
        var res = new Color32[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var c = px[j * w + i];
                if (c.a > 0f)
                {
                    float u = (i + 0.5f) / w, v = (j + 0.5f) / h;
                    float chip = Smooth01(0.66f, 0.76f, ShFbm(u, v, 40, 20, 4, 6301));
                    float fade = 0.9f + 0.1f * ShFbm(u, v, 6, 3, 3, 6302);
                    bool floorPaint = j >= 128 && j < 256 && i >= 512; // 바닥 글자는 밟혀서 조금 더 닳았다
                    c.a *= (1f - chip * (floorPaint ? 0.45f : 0.3f)) * fade;
                    float dirt = ShFbm(u, v, 12, 6, 3, 6303);
                    c.r *= 0.9f + 0.1f * dirt; c.g *= 0.9f + 0.1f * dirt; c.b *= 0.88f + 0.12f * dirt;
                }
                res[j * w + i] = KC(c);
            }
        return res;
    }

    #region 그림 (픽셀 계산만: 오프라인 모의 실행이 이 구역을 떼어 그대로 돌려 본다)

    const float BsWallSpan = 4f;   // 벽 디테일 한 장의 가로 길이 (m). 16 m·12 m 벽에 꼭 네 장·세 장
    const float BsWallH = 4.2f;    // 벽 높이 = 그림 한 장의 세로 길이 (m)
    const float BsDadoY = 1.2f;    // 벽 아래쪽 칠의 높이 (m)
    // 벽 디테일의 바탕 배수: 그림 전체 평균 밝기가 1.00이 되게 맞춘 값 (아래쪽 칠 0.78배, 위쪽 칠 1.10배. 오프라인 계산은 작업 노트 research.md)
    const float BsWallGain = 1.01f;

    // 벽 디테일. what: 0 = 색(선형, 0.5 회색이 '그대로'), 1 = 노멀
    static Color32[] BsWallPixels(int seed, int W, int H, int what)
    {
        var rnd = new System.Random(seed);
        float pxm = W / BsWallSpan, pym = H / BsWallH;
        var crack = new float[W * H];
        var scuff = new float[W * H];
        for (int i = 0; i < 2; i++)
            ShCrack(crack, W, H, rnd, (float)rnd.NextDouble() * W, (0.45f + 0.45f * (float)rnd.NextDouble()) * H, (float)rnd.NextDouble() * Mathf.PI * 2f, 18 + rnd.Next(14), 8f, 1.3f);
        for (int i = 0; i < 9; i++)
        {
            float sx0 = (float)rnd.NextDouble() * W, sy0 = (0.45f + 0.6f * (float)rnd.NextDouble()) * pym;
            float l = (0.12f + 0.4f * (float)rnd.NextDouble()) * pxm, tilt = ((float)rnd.NextDouble() - 0.5f) * 0.1f;
            ShLine(scuff, W, H, sx0, sy0, sx0 + l, sy0 + l * tilt, 1.2f + (float)rnd.NextDouble() * 2f);
        }
        // 천장에서 흘러내린 옅은 자국 (x m, 길이 m, 반폭 m, 세기)
        var drips = new List<Vector4>();
        for (int i = 0; i < 6; i++)
            drips.Add(new Vector4((float)rnd.NextDouble() * BsWallSpan, 0.3f + (float)rnd.NextDouble() * 0.9f, 0.012f + (float)rnd.NextDouble() * 0.026f, 0.18f + (float)rnd.NextDouble() * 0.26f));

        var dado = new Color(0.69f, 0.8f, 0.75f);        // 아래쪽 칠: 바랜 회녹색 (곱하는 값)
        var stripe = new Color(0.34f, 0.47f, 0.42f);     // 칠 윗선의 가는 진녹색 띠
        var upper = new Color(1.13f, 1.11f, 1.04f);      // 위쪽 칠: 누렇게 바랜 흰 칠
        var dripCol = new Color(0.7f, 0.63f, 0.53f);
        var rustCol = new Color(0.82f, 0.6f, 0.42f);
        var grimeCol = new Color(0.74f, 0.71f, 0.67f);
        float[] rows = { 0.6f, 1.8f, 3.0f, 3.9f };
        const float pitch = 0.5f; // 폼타이 구멍 간격

        var col = what == 0 ? new Color32[W * H] : null;
        var hgt = what == 1 ? new float[W * H] : null;
        System.Threading.Tasks.Parallel.For(0, H, j =>
        {
            float v = (j + 0.5f) / H, y = v * BsWallH;
            for (int i = 0; i < W; i++)
            {
                float u = (i + 0.5f) / W, x = u * BsWallSpan;
                float nBig = ShFbm(u, v, 4, 4, 3, seed + 1), nMid = ShFbm(u, v, 16, 17, 3, seed + 2);
                var f = Color.white * (BsWallGain * (0.94f + 0.12f * nBig));
                float hh = 0f;

                float edge = BsDadoY + (ShNoise(u, 0.5f, 48, 1, seed + 7) - 0.5f) * 0.008f;
                if (y < edge)
                {
                    // 아래쪽 칠: 군데군데 조금 벗겨지고 긁혔다
                    float peel = Smooth01(0.7f, 0.74f, ShFbm(u, v, 12, 13, 4, seed + 11)) * 0.9f;
                    peel = Mathf.Max(peel, Mathf.Clamp01(scuff[j * W + i]) * 0.8f);
                    float pa = 1f - peel;
                    f = ShMul(f, dado * (0.92f + 0.16f * nMid), pa);
                    hh += pa * 0.3f;
                }
                else if (y < edge + 0.035f)
                {
                    f = ShMul(f, stripe, 0.92f);
                    hh += 0.3f;
                }
                else
                {
                    float flake = Smooth01(0.72f, 0.78f, ShFbm(u, v, 14, 15, 4, seed + 13));
                    f = ShMul(f, upper * (0.96f + 0.08f * nMid), 1f - flake * 0.8f);
                    hh += (1f - flake) * 0.18f;
                    f = ShMul(f, new Color(0.96f, 0.92f, 0.82f), Smooth01(0.55f, 0.8f, nBig) * 0.35f); // 누런 얼룩
                }

                // 바닥 쪽 옅은 때, 천장 쪽 그늘
                float g = Mathf.Clamp01(1f - y / 0.3f);
                f = ShMul(f, grimeCol, g * g * (0.3f + 0.5f * nMid));
                float topBand = Mathf.Clamp01(1f - (BsWallH - y) / 0.25f);
                f = ShMul(f, new Color(0.8f, 0.78f, 0.74f), topBand * 0.5f);

                foreach (var d in drips)
                {
                    float top = BsWallH - y;
                    if (top > d.y) continue;
                    float t = top / d.y;
                    float wob = (ShNoise(d.x, v, 1, 24, seed + 21) - 0.5f) * 0.03f;
                    float dx = Mathf.Abs(x - d.x - wob);
                    if (dx > BsWallSpan * 0.5f) dx = BsWallSpan - dx;
                    float wdt = d.z * (1f - 0.6f * t);
                    float a = Smooth01(wdt, wdt * 0.25f, dx) * Mathf.Pow(1f - t, 0.8f) * d.w;
                    if (a > 0) f = ShMul(f, dripCol, a);
                }

                // 거푸집 이음: 세로 1 m마다, 가로 두 줄 (2.4 m · 3.6 m)
                float sx = Mathf.Abs(Mathf.Repeat(x + 0.5f, 1f) - 0.5f);
                float seam = Mathf.Max(Smooth01(0.007f, 0.002f, sx), Mathf.Max(Smooth01(0.007f, 0.002f, Mathf.Abs(y - 2.4f)), Smooth01(0.007f, 0.002f, Mathf.Abs(y - 3.6f))));
                f = ShMul(f, new Color(0.8f, 0.79f, 0.77f), seam * 0.7f);
                hh -= seam * 0.45f;

                // 폼타이 구멍과 그 아래 옅은 녹물 (이음에서 0.25 m 떨어진 줄)
                float hx = Mathf.Abs(Mathf.Repeat(x, pitch) - pitch * 0.5f);
                int col8 = Mathf.FloorToInt(Mathf.Repeat(x, BsWallSpan) / pitch);
                foreach (float ry in rows)
                {
                    float dy = y - ry;
                    float dd = Mathf.Sqrt(hx * hx + dy * dy);
                    float hole = Smooth01(0.014f, 0.008f, dd);
                    if (hole > 0) { f = ShMul(f, new Color(0.45f, 0.43f, 0.41f), hole); hh -= hole * 1.0f; }
                    float hsh = GrimeHash(col8, (int)(ry * 100), seed + 31);
                    if (hsh > 0.7f && dy < 0 && dy > -(0.08f + 0.22f * hsh))
                    {
                        float a = Smooth01(0.01f, 0.003f, hx) * (1f + dy / (0.08f + 0.22f * hsh)) * 0.4f;
                        f = ShMul(f, rustCol, a);
                    }
                }

                float cr = Mathf.Clamp01(crack[j * W + i]);
                if (cr > 0) { f = ShMul(f, new Color(0.5f, 0.49f, 0.48f), cr); hh -= cr * 0.9f; }

                if (what == 0) col[j * W + i] = ShDetail(f);
                else hgt[j * W + i] = hh;
            }
        });
        return what == 0 ? col : ShNormal(hgt, W, H, 2.0f, false);
    }

    // 바닥·벽 표시 그림 (알파, N×N. v는 아래가 0). 칸:
    //  v 0.875~1      노랑·검정 빗금 띠 (가로로 여덟 마디가 이어 붙는다)
    //  v 0.8125~0.875 노란 선 (가로로 이어 붙는다)
    //  v 0.5~0.75     바퀴 자국 (왼쪽 반) · 끌린 자국 (오른쪽 반)
    //  v 0~0.5        배수구 덮개 (왼쪽 반) · 녹물 자국 둘 (오른쪽 반을 다시 반씩)
    static Color32[] BsMarksPixels(int seed, int N)
    {
        var px = new Color32[N * N];
        var rnd = new System.Random(seed);
        var streaks = new List<Vector4>(); // 녹물: (x 0~1, 길이, 반폭, 세기), 칸마다 다섯
        for (int i = 0; i < 10; i++)
            streaks.Add(new Vector4(0.16f + 0.68f * (float)rnd.NextDouble(), 0.35f + 0.6f * (float)rnd.NextDouble(), 0.02f + 0.05f * (float)rnd.NextDouble(), 0.45f + 0.5f * (float)rnd.NextDouble()));
        var yellow = new Color(0.8f, 0.62f, 0.1f);
        var black = new Color(0.055f, 0.055f, 0.05f);
        System.Threading.Tasks.Parallel.For(0, N, j =>
        {
            float v = (j + 0.5f) / N;
            for (int i = 0; i < N; i++)
            {
                float u = (i + 0.5f) / N;
                Color c = new Color(0.4f, 0.32f, 0.1f, 0f);
                float a = 0f;
                if (v >= 0.875f)
                {
                    // 빗금: 45°, 한 마디 = N/8 px. 띠 위아래 가장자리 3.5 %는 알파를 줄여 이웃 칸이 번지지 않게
                    float yv = (v - 0.875f) / 0.125f;
                    float t = Mathf.Repeat(u * 8f + yv, 1f);
                    float wdt = 1.5f * 8f / N;
                    float d = t < 0.5f ? Mathf.Min(t, 0.5f - t) : -Mathf.Min(t - 0.5f, 1f - t);
                    float yel = Smooth01(-wdt, wdt, d);
                    float n1 = ShFbm(u, yv, 64, 8, 3, seed + 1), n2 = ShFbm(u, yv, 16, 2, 3, seed + 2);
                    c = Color.Lerp(black, yellow, yel) * (0.85f + 0.3f * n2);
                    float chip = Smooth01(0.64f, 0.72f, n1);
                    a = (1f - chip * 0.8f) * (0.88f + 0.1f * n2) * Smooth01(0f, 0.035f, Mathf.Min(yv, 1f - yv));
                }
                else if (v >= 0.8125f)
                {
                    float yv = (v - 0.8125f) / 0.0625f;
                    float n1 = ShFbm(u, yv, 48, 4, 3, seed + 3), n2 = ShFbm(u, yv, 12, 1, 3, seed + 4);
                    float cover = Smooth01(0.4f, 0.33f, Mathf.Abs(yv - 0.5f));
                    c = yellow * (0.85f + 0.3f * n2);
                    a = cover * (1f - Smooth01(0.6f, 0.7f, n1) * 0.8f) * (0.82f + 0.14f * n2);
                }
                else if (v >= 0.75f) a = 0f;
                else if (v >= 0.5f)
                {
                    float lu = Mathf.Repeat(u * 2f, 1f), lv = (v - 0.5f) / 0.25f;
                    float ends = Smooth01(0f, 0.14f, Mathf.Min(lu, 1f - lu)) * Smooth01(0f, 0.08f, Mathf.Min(lv, 1f - lv));
                    float n1 = ShFbm(lu, lv, 24, 12, 3, seed + 5 + (u < 0.5f ? 0 : 9));
                    if (u < 0.5f)
                    {
                        // 바퀴 자국 두 줄 (살짝 휜다), 트레드 무늬가 흐릿하게
                        float bend = 0.05f * Mathf.Sin(lu * Mathf.PI);
                        float track = Mathf.Max(Smooth01(0.075f, 0.045f, Mathf.Abs(lv - 0.32f - bend)), Smooth01(0.075f, 0.045f, Mathf.Abs(lv - 0.68f - bend)));
                        float tread = 0.6f + 0.4f * Smooth01(0.35f, 0.65f, Mathf.Repeat(lu * 26f + lv * 5f, 1f));
                        c = new Color(0.03f, 0.03f, 0.03f, 0f);
                        a = track * tread * ends * (0.2f + 0.3f * n1);
                    }
                    else
                    {
                        // 끌린 자국: 가는 밝은 긁힘 여섯 줄
                        float sc = 0f;
                        for (int k = 0; k < 6; k++)
                        {
                            float cy = 0.18f + 0.128f * k + 0.03f * Mathf.Sin(lu * 5f + k * 1.7f);
                            float along = Mathf.Repeat(lu + k * 0.37f, 1f);
                            float len = Smooth01(0f, 0.1f, along) * Smooth01(1f, 0.6f + 0.05f * k, along);
                            sc = Mathf.Max(sc, Smooth01(0.02f, 0.006f, Mathf.Abs(lv - cy)) * len);
                        }
                        c = new Color(0.5f, 0.48f, 0.44f, 0f);
                        a = sc * ends * (0.18f + 0.3f * n1);
                    }
                }
                else if (u < 0.5f)
                {
                    // 배수구 덮개: 무쇠 테와 살, 그 둘레의 젖은 얼룩
                    float pxx = (u * 2f - 0.5f) * 2f, pyy = (v * 2f - 0.5f) * 2f;
                    float r = Mathf.Max(Mathf.Abs(pxx), Mathf.Abs(pyy)), rr = Mathf.Sqrt(pxx * pxx + pyy * pyy);
                    float n1 = ShFbm(u * 2f, v * 2f, 20, 20, 3, seed + 20), n2 = ShFbm(u * 2f, v * 2f, 5, 5, 3, seed + 21);
                    if (r < 0.62f)
                    {
                        var iron = Color.Lerp(new Color(0.15f, 0.14f, 0.13f), new Color(0.26f, 0.15f, 0.09f), Smooth01(0.45f, 0.75f, n1));
                        bool frame = r > 0.5f;
                        float slot = Mathf.Repeat((pyy + 0.5f) * 6f, 1f);
                        bool bar = frame || slot < 0.42f || Mathf.Abs(pxx) < 0.04f;
                        c = bar ? iron * (0.8f + 0.4f * n2) : new Color(0.012f, 0.012f, 0.012f, 0f);
                        a = 1f;
                    }
                    else
                    {
                        c = new Color(0.07f, 0.06f, 0.05f, 0f);
                        a = Smooth01(0.98f, 0.66f, rr * (0.85f + 0.3f * n2)) * 0.38f * Smooth01(1f, 0.9f, r);
                    }
                }
                else
                {
                    // 녹물 자국: 위에서 아래로 흐른 줄 (칸 둘)
                    int cell = u < 0.75f ? 0 : 1;
                    float lu = (u - 0.5f - 0.25f * cell) * 4f, lv = v * 2f;
                    float n1 = ShFbm(lu, lv, 10, 20, 3, seed + 30 + cell);
                    for (int k = 0; k < 5; k++)
                    {
                        var s = streaks[cell * 5 + k];
                        float top = 1f - lv;
                        if (top > s.y) continue;
                        float t = top / s.y;
                        float wob = (ShNoise(s.x, lv, 1, 14, seed + 40 + k) - 0.5f) * 0.06f;
                        float wdt = s.z * (1f - 0.55f * t);
                        a = Mathf.Max(a, Smooth01(wdt, wdt * 0.2f, Mathf.Abs(lu - s.x - wob)) * Mathf.Pow(1f - t, 0.7f) * s.w);
                    }
                    a *= 0.8f * Smooth01(0f, 0.08f, Mathf.Min(lu, 1f - lu)) * Smooth01(0f, 0.05f, lv);
                    c = Color.Lerp(new Color(0.4f, 0.19f, 0.08f), new Color(0.22f, 0.11f, 0.055f), n1);
                }
                px[j * N + i] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(a) * 255f));
            }
        });
        return px;
    }

    #endregion
}
