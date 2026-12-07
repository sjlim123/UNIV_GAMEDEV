using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// GameSceneBuilder의 한국 상가 파사드 (맵 개편 세션):
//  1층 통유리 상점(알루미늄 창틀·유리 또는 깨진 유리·내린 셔터·찢어진 어닝), 가로 간판(31·삼일 상호, 기운 것·떨어진 것·깜빡이는 것),
//  돌출 간판, 2층 이상 창문(흰 새시·유리·실외기), 옥상(난간·물탱크·옥탑방·안테나), 빗물 홈통, 계량기함, 찢어진 현수막.
// 상호는 팀 31 기준으로 새로 지었다 (참고 사진의 상호·브랜드는 쓰지 않는다)
public static partial class GameSceneBuilder
{
    // ---------- 상호 ----------

    struct KShop
    {
        public string name, sub;
        public Color bg, fg;
        public int logo; // 0 없음, 1 '31' 배지, 2 약국 십자, 3 둥근 점(컵·그릇)
        public KShop(string name, string sub, Color bg, Color fg, int logo) { this.name = name; this.sub = sub; this.bg = bg; this.fg = fg; this.logo = logo; }
    }

    static readonly KShop[] KShops =
    {
        new KShop("31편의점", "24시간 · 택배 · ATM", new Color(0.08f, 0.5f, 0.24f), Color.white, 1),
        new KShop("삼일약국", "처방 조제 · 의약품 · 건강식품", new Color(0.9f, 0.9f, 0.86f), new Color(0.05f, 0.4f, 0.2f), 2),
        new KShop("삼일국밥", "돼지국밥 · 순대국 · 24시", new Color(0.62f, 0.1f, 0.08f), new Color(0.96f, 0.9f, 0.78f), 3),
        new KShop("삼일커피", "SAMIL COFFEE · 디저트", new Color(0.16f, 0.14f, 0.13f), new Color(0.9f, 0.85f, 0.74f), 3),
        new KShop("삼일학원", "수학 · 영어 · 초중고 전문", new Color(0.1f, 0.25f, 0.55f), Color.white, 0),
        new KShop("31세탁", "드라이 · 수선 · 당일 완성", new Color(0.55f, 0.75f, 0.88f), new Color(0.1f, 0.2f, 0.4f), 1),
        new KShop("삼일공인중개사", "아파트 · 상가 · 원룸 임대", new Color(0.92f, 0.92f, 0.9f), new Color(0.12f, 0.2f, 0.5f), 0),
        new KShop("삼일치킨", "후라이드 · 양념 · 배달", new Color(0.9f, 0.72f, 0.12f), new Color(0.6f, 0.08f, 0.06f), 3),
        new KShop("삼일마트", "식료품 · 생활용품 · 야채", new Color(0.85f, 0.42f, 0.08f), Color.white, 0),
        new KShop("삼일PC", "PC · 게임 · 24시 오픈", new Color(0.08f, 0.06f, 0.12f), new Color(0.6f, 0.4f, 0.95f), 0),
        new KShop("삼일미용실", "커트 · 펌 · 염색", new Color(0.88f, 0.6f, 0.7f), new Color(0.3f, 0.1f, 0.2f), 0),
        new KShop("삼일분식", "떡볶이 · 김밥 · 라면", new Color(0.9f, 0.68f, 0.1f), new Color(0.65f, 0.1f, 0.08f), 3),
        new KShop("삼일철물", "공구 · 페인트 · 열쇠", new Color(0.35f, 0.38f, 0.36f), new Color(0.95f, 0.85f, 0.4f), 0),
        new KShop("31은행", "SAMIL BANK · 365 코너", new Color(0.1f, 0.15f, 0.38f), Color.white, 1),
        new KShop("삼일노래방", "노래 · 연습 · 24시", new Color(0.3f, 0.08f, 0.4f), new Color(0.98f, 0.8f, 0.3f), 0),
        new KShop("삼일정육점", "한우 · 돼지 · 닭", new Color(0.75f, 0.12f, 0.1f), Color.white, 0),
        new KShop("삼일만물상", "뭐든지 삽니다 · 팝니다", new Color(0.55f, 0.42f, 0.14f), new Color(0.98f, 0.92f, 0.7f), 0), // 잡상인 건물 (마지막 칸, 무작위 선택에서는 뺀다)
    };
    const int KTraderShop = 16;
    // 가로 간판 전화번호 칸 (2026-12-04 간판 비율 바로잡기): 상호마다 지어낸 번호 뒷자리와 작은 설명. KShops와 같은 순서, 난수 없음
    static readonly string[] KShopTel = { "2400", "1009", "8282", "3131", "5959", "7700", "5252", "9292", "0031", "8080", "4848", "6262", "3355", "0365", "4242", "8949", "1313" };
    static readonly string[] KShopService =
    {
        "택배 · ATM · 24시간", "야간 약국 · 휴일 조제", "포장 · 배달 · 단체 환영", "테이크아웃 · 원두 판매", "상담 환영 · 차량 운행",
        "수거 · 배달 · 수선", "매매 · 전세 · 월세 상담", "배달 · 포장 · 단체 주문", "배달 · 무료 주차", "단체석 · 금연석",
        "예약 우선 · 남녀 커트", "포장 · 배달 · 분식 전문", "출장 수리 · 열쇠 · 도어락", "ATM 24시간 · 대출 상담", "단체 룸 · 무료 음료",
        "선물 세트 · 택배 가능", "고물 · 중고 · 출장 매입",
    };
    // 켜 둔 간판(M_SignLit_*) 가운데 글자가 실제로 빛나는 상호 번호: 사용자가 고른 26.0.2.1 배포판 모습 (11-06 결정, 11-16 재확인, 커밋 231df5b).
    // 1 삼일약국 · 3 삼일커피 · 4 삼일학원 · 10 삼일미용실 · 13 31은행. KShops 순서를 바꾸면 이 번호도 함께 옮긴다. 난수와 무관한 상수다
    static readonly int[] KGlowingSigns = { 1, 3, 4, 10, 13 };
    // 빛나는 간판 재질의 전역 조명 표시(m_LightmapFlags). URP 재질 검증(에디터가 재질을 처음 그릴 때·인스펙터에 띄울 때 돈다)은
    // 이 표시가 0이면 _EMISSION을 끈다 (BaseShaderGUI.SetMaterialKeywords) — 예전 None(0)일 때 에디터를 닫으면 간판이 꺼진 채 저장되곤 했다.
    // 2026-12-06 사용자 결정(A안)으로 RealtimeEmissive(1)로 바꿨다. 실시간 GI·라이트맵을 쓰지 않아 화면은 같고, 다섯 재질이 어디서 불려도 켜진 채로 남는다
    const MaterialGlobalIlluminationFlags KGlowingSignGi = MaterialGlobalIlluminationFlags.RealtimeEmissive;

    // 돌출 간판 (세로): 글자와 층
    static readonly string[] KSideSigns = { "학원", "노래방", "PC방", "치과", "당구장", "헬스" };
    // 현수막 글귀
    static readonly string[][] KBanners =
    {
        new[] { "민방위 대피소 → 300m", "유사시 즉시 대피 · 삼일동 주민센터" },
        new[] { "삼일 1구역 재개발 확정", "삼일동 재개발 추진위원회" },
        new[] { "전 품목 31% 세일", "삼일마트 개업 기념 · 11월 한정" },
        new[] { "임대 문의 031-3131-0031", "1층 상가 · 사무실 · 원룸" },
    };

    static string KAllChars()
    {
        var sb = new System.Text.StringBuilder("버스정류장삼일시장0123456789·FABCNKSMIL%→-");
        foreach (var s in KShops) { sb.Append(s.name); sb.Append(s.sub); }
        sb.Append("☎");
        sb.Append(KVinylSyl); sb.Append("임대문의");
        foreach (var t in KShopTel) sb.Append(t);
        foreach (var t in KShopService) sb.Append(t);
        foreach (var s in KSideSigns) sb.Append(s);
        foreach (var b in KBanners) foreach (var line in b) sb.Append(line);
        return sb.ToString();
    }

    // ---------- 재질·그림 ----------

    static void KoreaShopMaterials()
    {
        // 그림을 모두 먼저 그린다 (글꼴 글자판 때문에 들여오기는 뒤에)
        var pretendard = KFontFor("Fonts/Pretendard-Bold", KAllChars());
        var dohyeon = KFontFor("Fonts/DoHyeon-Regular", KAllChars());
        var signPx = new List<Color32[]>();
        for (int i = 0; i < KShops.Length; i++) signPx.Add(SignPixels(KShops[i], i, dohyeon, pretendard));
        var sidePx = new List<Color32[]>();
        for (int i = 0; i < KSideSigns.Length; i++) sidePx.Add(SideSignPixels(KSideSigns[i], i, dohyeon));
        var bannerPx = new List<Color32[]>();
        for (int i = 0; i < KBanners.Length; i++) bannerPx.Add(BannerPixels(KBanners[i], i, dohyeon, pretendard));
        ShutterPixels(out var shA, out var shN);
        var vinylPx = VinylPixels(dohyeon, pretendard);
        var ledPx = LedBarPixels(pretendard);
        KReleaseFonts();
        kLedBars = 0;
        kLitSigns = 0;
        kT31Ready.Clear(); // 상호 입체 글자 판·재질 확인 기록 (한 번 생성 안에서만 쓴다)
        for (int i = 0; i < KShops.Length; i++)
        {
            var tex = KSaveTex("sign_" + i, signPx[i], KSignW, KSignRowH * 3, KTexKind.Color, false, npot: true); // 세 줄 그림판 (상호 · 전화번호 · 바탕)
            M["sign" + i] = KLitMat("M_Sign_" + i, tex, null, Color.white, 0.3f, 0f);
            var lit = KLitMat("M_SignLit_" + i, tex, null, Color.white, 0.3f, 0f);
            bool glow = System.Array.IndexOf(KGlowingSigns, i) >= 0; // 배포판 모습: KGlowingSigns 번호만 글자가 빛난다
            var gi = glow ? KGlowingSignGi : MaterialGlobalIlluminationFlags.None;
            if (!KKeep(lit))
            {
                // 새로 만들 때·게임 씬 전체 생성·컷씬 대체 경로: 나머지는 발광 그림·색은 두고 키워드만 끈다 (파일이 231df5b와 바이트까지 같게)
                if (glow) lit.EnableKeyword("_EMISSION");
                else lit.DisableKeyword("_EMISSION");
                lit.SetTexture("_EmissionMap", tex);
                lit.SetColor("_EmissionColor", new Color(1.1f, 1.05f, 0.95f));
                lit.globalIlluminationFlags = gi;
                EditorUtility.SetDirty(lit);
            }
            else if (lit.IsKeywordEnabled("_EMISSION") != glow || lit.globalIlluminationFlags != gi)
                KRepairSignGlow(lit, glow, gi); // 도시 씬만 생성: 있는 파일이 배포판 모습과 어긋날 때만 그 둘을 되돌려 저장한다 (지금 파일은 모두 맞다)
            M["signLit" + i] = lit;
        }
        for (int i = 0; i < KSideSigns.Length; i++)
            M["sideSign" + i] = KLitMat("M_SideSign_" + i, KSaveTex("sign_side_" + i, sidePx[i], 256, KSideSignH, KTexKind.Color, false, npot: true), null, Color.white, 0.3f, 0f);
        for (int i = 0; i < KBanners.Length; i++)
            M["banner" + i] = KPaintMat("M_Banner_" + i, KSaveTex("banner_" + i, bannerPx[i], 1024, 192, KTexKind.ColorAlpha, false), Color.white);
        // 2~4층 창문 시트지 글자 (알파 클립)와 '임대문의' LED 전광판 (빨간 점 글자, 깜빡임). 도시 씬이 만든다. 컷씬·메인 메뉴는 이 재질을 불러오지 않아 그 씬에는 없다 (2026-12-04)
        M["windowVinyl"] = KPaintMat("M_WindowVinyl", KSaveTex("window_vinyl", vinylPx, 1024, KVinylH, KTexKind.ColorAlpha, false, npot: true), Color.white);
        var ledTex = KSaveTex("led_bar", ledPx, KLedW, KLedH, KTexKind.Color, false, maxSize: 2048, npot: true);
        var led = KLitMat("M_LedBar", ledTex, null, Color.white, 0.6f, 0f);
        if (!KKeep(led))
        {
            led.EnableKeyword("_EMISSION");
            led.SetTexture("_EmissionMap", ledTex);
            led.SetColor("_EmissionColor", new Color(2.2f, 2.2f, 2.2f));
            led.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // None이면 URP가 불러올 때 _EMISSION을 꺼 버린다 (새 파일이라 예전 바이트를 지킬 까닭이 없다)
            EditorUtility.SetDirty(led);
        }
        M["ledBar"] = led;
        M["shutter"] = KLitMat("M_Shutter", KSaveTex("street_shutter", shA, 256, 256, KTexKind.Color), KSaveTex("street_shutter_normal", shN, 256, 256, KTexKind.Normal), new Color(0.6f, 0.6f, 0.58f), 0.3f, 0.45f);
        M["whitePaint"] = TexMat("M_WhitePaint", "dirty_concrete", new Color(0.8f, 0.8f, 0.78f), 0.3f);
        M["frameDark"] = TexMat("M_FrameDark", "rusty_metal_02", new Color(0.2f, 0.19f, 0.18f), 0.45f, 0.5f);
        M["acUnit"] = TexMat("M_AcUnit", "dirty_concrete", new Color(0.7f, 0.7f, 0.68f), 0.25f, 0.2f);
        M["awningRed"] = TexMat("M_AwningRed", "dirty_concrete", new Color(0.42f, 0.08f, 0.06f), 0.05f);
        M["awningGreen"] = TexMat("M_AwningGreen", "dirty_concrete", new Color(0.08f, 0.26f, 0.14f), 0.05f);
        M["tileStone"] = TexMat("M_TileStone", "concrete_floor_worn_001", new Color(0.3f, 0.3f, 0.3f), 0.35f);
    }

    // 가로 간판 그림판 1024×768 (2026-12-04 간판 비율 바로잡기): 256px 줄 셋, 위에서부터 [상호 칸 4:1] [전화번호 칸 4:1] [빈 바탕 4:1].
    // 간판 앞면(KSignFace)이 판 길이에 맞춰 칸을 원래 비율로 놓고 남는 길이는 바탕 칸을 이어 붙여 채운다 — 글자는 늘어나지 않는다.
    // 세 줄 모두 같은 바탕·때 무늬(가로 1024px마다 되풀이)를 줄 안의 높이로 그려, 바탕 칸과 상호·전화 칸이 맞닿는 곳이 이어진다.
    // 옆 테두리는 그리지 않는다 (판 양 끝은 틀이 막는다). 긁힘은 상호·전화 칸에만 (바탕 칸은 되풀이되므로 긁힘이 반복돼 보인다)
    const int KSignW = 1024, KSignRowH = 256;
    static Color32[] SignPixels(KShop shop, int index, KFont big, KFont small)
    {
        const int w = KSignW, rh = KSignRowH, h = rh * 3;
        var px = new Color[w * h];
        var r = new System.Random(900 + index);
        for (int row = 0; row < 3; row++)
            for (int j = 0; j < rh; j++)
                for (int i = 0; i < w; i++)
                {
                    var c = shop.bg;
                    float n = GrimeFbm(i, j, 1024, 6, 3, 2100 + index);
                    c *= 0.9f + 0.2f * n;
                    if (j < 8 || j >= rh - 8) c = new Color(0.12f, 0.12f, 0.12f);
                    px[(row * rh + j) * w + i] = c;
                }
        // 맨 위 줄: 상호 칸 (예전 그림과 같은 자리·크기, 줄 바닥 = 512)
        const int oy = rh * 2;
        float textX = 60f;
        if (shop.logo == 1)
        {
            KFillRect(px, w, h, 50, oy + 48, 210, oy + 208, new Color(0.96f, 0.96f, 0.94f));
            KText(px, w, h, big, "31", 128, 130f, oy + 128f, shop.bg * 0.9f, 0.5f, KTextMaxRequest);
            textX = 250f;
        }
        else if (shop.logo == 2)
        {
            KFillRect(px, w, h, 90, oy + 48, 170, oy + 208, new Color(0.08f, 0.55f, 0.25f));
            KFillRect(px, w, h, 50, oy + 88, 210, oy + 168, new Color(0.08f, 0.55f, 0.25f));
            textX = 250f;
        }
        else if (shop.logo == 3)
        {
            for (int j = 48; j < 208; j++)
                for (int i = 50; i < 210; i++)
                {
                    float dx = (i - 130f) / 80f, dy = (j - 128f) / 80f;
                    float d = dx * dx + dy * dy;
                    if (d < 1f && d > 0.55f) px[(oy + j) * w + i] = shop.fg;
                    else if (d <= 0.55f && d > 0.3f && j < 128) px[(oy + j) * w + i] = shop.fg;
                }
            textX = 250f;
        }
        float align = shop.logo == 0 ? 0.5f : 0f;
        float tx = shop.logo == 0 ? w * 0.5f : textX;
        KText(px, w, h, big, shop.name, shop.name.Length > 5 ? 112 : 128, tx, oy + 150f, shop.fg, align, KTextMaxRequest);
        KText(px, w, h, small, shop.sub, 32, tx, oy + 54f, Color.Lerp(shop.fg, shop.bg, 0.25f), align);
        // 가운데 줄: 전화번호 칸 (☎ 031-3131-xxxx + 작은 설명)
        KText(px, w, h, big, "☎ 031-3131-" + KShopTel[index], 104, w * 0.5f, rh + 146f, shop.fg, 0.5f, KTextMaxRequest);
        KText(px, w, h, small, KShopService[index], 32, w * 0.5f, rh + 50f, Color.Lerp(shop.fg, shop.bg, 0.25f), 0.5f);
        KWearRows(px, w, rh, 3, r, 0.55f);
        var res = new Color32[w * h];
        for (int k = 0; k < res.Length; k++) { px[k].a = 1f; res[k] = KC(px[k]); }
        return res;
    }

    // 줄마다 같은 때(아래로 흘러내린 때·바램)를 줄 안 높이로 입힌다. 긁힘은 바탕 줄(0)을 뺀 줄에만, 가로로 넘치면 반대쪽으로 이어 그린다
    static void KWearRows(Color[] px, int w, int rh, int rows, System.Random r, float amount)
    {
        var dirt = new Color(0.22f, 0.2f, 0.17f);
        for (int row = 0; row < rows; row++)
            for (int j = 0; j < rh; j++)
                for (int i = 0; i < w; i++)
                {
                    float n = GrimeFbm(i, j, 1024, 5, 4, 3000 + w);
                    float drip = GrimeFbm(i, j, 1024, 20, 2, 3100 + w);
                    float bottom = Mathf.Clamp01(1f - j / (float)rh * 2.2f) * (0.4f + 0.6f * drip);
                    float fade = Smooth01(0.58f, 0.85f, n) * 0.5f;
                    int k = (row * rh + j) * w + i;
                    var c = px[k];
                    var a = c.a;
                    c = Color.Lerp(c, dirt, Mathf.Clamp01(bottom * 0.55f + fade * 0.6f) * amount);
                    c.a = a;
                    px[k] = c;
                }
        for (int row = 1; row < rows; row++)
            for (int k = 0, n = 6 + r.Next(10); k < n; k++)
            {
                int x0 = r.Next(w), y0 = r.Next(rh), len = 20 + r.Next(120);
                float ang = (float)r.NextDouble() * Mathf.PI;
                for (int s = 0; s < len; s++)
                {
                    int x = ((x0 + Mathf.RoundToInt(Mathf.Cos(ang) * s)) % w + w) % w, y = y0 + Mathf.RoundToInt(Mathf.Sin(ang) * s);
                    if (y < 0 || y >= rh) continue;
                    int q = (row * rh + y) * w + x;
                    var c = px[q];
                    var a = c.a;
                    c = Color.Lerp(c, new Color(0.15f, 0.14f, 0.13f), 0.6f * amount);
                    c.a = a;
                    px[q] = c;
                }
            }
    }

    // 돌출 간판 256×908: 세로로 쌓은 글자, 맨 위 층 표시. 판(0.44×1.56m)과 같은 비율 (예전 256×1024는 글자가 1.13배 넓어 보였다)
    const int KSideSignH = 908;
    static Color32[] SideSignPixels(string text, int index, KFont big)
    {
        const int w = 256, h = KSideSignH;
        var px = new Color[w * h];
        var bgs = new[] { new Color(0.12f, 0.2f, 0.5f), new Color(0.5f, 0.1f, 0.5f), new Color(0.06f, 0.06f, 0.1f), new Color(0.9f, 0.9f, 0.88f), new Color(0.1f, 0.4f, 0.25f), new Color(0.75f, 0.15f, 0.1f) };
        var fgs = new[] { Color.white, new Color(0.98f, 0.8f, 0.3f), new Color(0.3f, 0.9f, 1f), new Color(0.1f, 0.3f, 0.6f), Color.white, Color.white };
        var bg = bgs[index % bgs.Length];
        var fg = fgs[index % fgs.Length];
        var r = new System.Random(1200 + index);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var c = bg * (0.9f + 0.2f * GrimeFbm(i, j, 1024, 5, 3, 2300 + index));
                if (i < 8 || i >= w - 8 || j < 8 || j >= h - 8) c = new Color(0.12f, 0.12f, 0.12f);
                px[j * w + i] = c;
            }
        KText(px, w, h, big, (2 + index % 3) + "F", 64, w * 0.5f, h - 90f, fg, 0.5f);
        float top = h - 200f, step = (h - 300f) / Mathf.Max(1, text.Length);
        for (int k = 0; k < text.Length; k++)
            KText(px, w, h, big, text[k].ToString(), 150, w * 0.5f, top - k * step - step * 0.25f, fg, 0.5f, KTextMaxRequest);
        KWear(px, w, h, r, 0.5f);
        var res = new Color32[w * h];
        for (int k = 0; k < res.Length; k++) { px[k].a = 1f; res[k] = KC(px[k]); }
        return res;
    }

    // 현수막 1024×192: 두 줄 글귀, 가장자리와 찢긴 자리는 알파 0
    static Color32[] BannerPixels(string[] lines, int index, KFont big, KFont small)
    {
        const int w = 1024, h = 192;
        var px = new Color[w * h];
        var bgs = new[] { new Color(0.92f, 0.9f, 0.82f), new Color(0.2f, 0.3f, 0.65f), new Color(0.85f, 0.15f, 0.12f), new Color(0.95f, 0.85f, 0.2f) };
        var fgs = new[] { new Color(0.1f, 0.1f, 0.12f), Color.white, Color.white, new Color(0.15f, 0.1f, 0.1f) };
        var bg = bgs[index % bgs.Length];
        var fg = fgs[index % fgs.Length];
        var r = new System.Random(1500 + index);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var c = bg * (0.85f + 0.25f * GrimeFbm(i, j, 1024, 5, 3, 2500 + index));
                c.a = 1f;
                px[j * w + i] = c;
            }
        KText(px, w, h, big, lines[0], 96, w * 0.5f, h * 0.62f, fg, 0.5f, KTextMaxRequest);
        KText(px, w, h, small, lines[1], 32, w * 0.5f, h * 0.2f, Color.Lerp(fg, bg, 0.2f), 0.5f);
        KWear(px, w, h, r, 0.4f);
        // 찢김: 오른쪽 아래가 너덜너덜, 가운데 구멍 하나, 가장자리 들쭉날쭉
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float e = GrimeFbm(i, j, 1024, 12, 2, 2600 + index);
                bool gone = false;
                if (i > w * 0.78f && j < h * (0.25f + 0.5f * e)) gone = true;
                if (i < 10 + 14 * e || i > w - 10 - 14 * e || j < 8 + 12 * e || j > h - 8 - 12 * e) gone = true;
                float hx = (i - w * 0.42f) / 70f, hy = (j - h * 0.3f) / 40f;
                if (hx * hx + hy * hy < 0.5f + e * 0.6f) gone = true;
                if (gone) px[j * w + i].a = 0f;
            }
        var res = new Color32[w * h];
        for (int k = 0; k < res.Length; k++) res[k] = KC(px[k]);
        return res;
    }

    // 창문 시트지 글자판 1024×640 (알파): 맨 아래 128px 줄은 전화번호 둘(흰·노랑, 512×128), 그 위 두 줄은 흰 글자 16칸, 맨 위 두 줄은 노란 글자 16칸 (칸 128×128).
    // 글자는 오려 붙인 시트지처럼 꽉 찬 색, 군데군데 벗겨진 자리는 알파 0. 칸 순서 = KVinylSyl
    const int KVinylH = 640;
    const string KVinylSyl = "학원노래방당구장호프부동산임대";
    static readonly string[] KVinylWords = { "학원", "노래방", "당구장", "호프", "부동산", "임대" };
    static Color32[] VinylPixels(KFont big, KFont small)
    {
        const int w = 1024, h = KVinylH;
        var px = new Color[w * h];
        var white = new Color(0.93f, 0.93f, 0.89f, 1f);
        var yellow = new Color(0.95f, 0.78f, 0.18f, 1f);
        var clear = new Color(white.r, white.g, white.b, 0f);
        for (int k = 0; k < px.Length; k++) px[k] = clear;
        // 글자는 KText로 불투명하게 그린 뒤, 바탕을 다시 투명하게: 알파는 글자 색과의 거리로 정한다
        var tmp = new Color[w * h];
        var bg = new Color(0f, 0f, 0f, 1f);
        for (int k = 0; k < tmp.Length; k++) tmp[k] = bg;
        KText(tmp, w, h, small, "031-3131-0031", 60, 256f, 64f, white, 0.5f);
        KText(tmp, w, h, small, "031-3131-4949", 60, 768f, 64f, yellow, 0.5f);
        for (int c = 0; c < KVinylSyl.Length; c++)
        {
            float cx = (c % 8) * 128 + 64f;
            KText(tmp, w, h, big, KVinylSyl[c].ToString(), 104, cx, 128 + (c / 8) * 128 + 62f, white, 0.5f, KTextMaxRequest);
            KText(tmp, w, h, big, KVinylSyl[c].ToString(), 104, cx, 384 + (c / 8) * 128 + 62f, yellow, 0.5f, KTextMaxRequest);
        }
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var t = tmp[j * w + i];
                float a = Mathf.Clamp01(Mathf.Max(t.r, Mathf.Max(t.g, t.b)) / 0.85f);
                // 벗겨짐: 큰 얼룩 무늬가 높은 자리는 시트지가 떨어져 나갔다
                float peel = GrimeFbm(i, j, 1024, 10, 3, 5100);
                if (peel > 0.7f) a *= Mathf.Clamp01((0.78f - peel) / 0.08f);
                var col = j >= 384 || (j < 128 && i >= 512) ? yellow : white;
                col *= 0.85f + 0.2f * GrimeFbm(i, j, 1024, 24, 2, 5200);
                px[j * w + i] = new Color(col.r, col.g, col.b, a > 0.5f ? 1f : 0f);
            }
        var res = new Color32[w * h];
        for (int k = 0; k < res.Length; k++) res[k] = KC(px[k]);
        return res;
    }

    // '임대문의' LED 전광판 그림 1280×128 (10:1, 판 2.0×0.2m): 검은 바탕에 빨간 점(4px 간격) 글자. 글자를 그린 뒤 점 자리마다 켜고 끈다
    const int KLedW = 1280, KLedH = 128;
    static int kLedBars; // 한 씬에 전광판은 하나 (사용자 결정 2026-12-04: 깜빡이는 전광판 하나 더)
    static bool kShopLetters; // 컷씬·메인 메뉴 거리(CsKoreaBuilding)의 간판에도 Tripo 입체 글자를 세운다 (2026-12-05 사용자 "컷씬 간판도 입체 글자", "메인 메뉴도 넣기") — 도시는 kTripoCity
    static int kLitSigns; // 도시 씬의 켜진 간판 차례 (짝수 = 불 들어와 깜빡, 홀수 = 꺼짐. 사용자 2026-12-04 "반정도 깜빡 반은 꺼짐")
    static Color32[] LedBarPixels(KFont font)
    {
        const int w = KLedW, h = KLedH, pitch = 6;
        var tmp = new Color[w * h];
        for (int k = 0; k < tmp.Length; k++) tmp[k] = Color.black;
        KText(tmp, w, h, font, "임대문의 031-3131-0031", 72, w * 0.5f, h * 0.5f, Color.white, 0.5f, KTextMaxRequest);
        var px = new Color[w * h];
        var off = new Color(0.05f, 0.03f, 0.03f);
        var on = new Color(1f, 0.12f, 0.05f);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int cx = (i / pitch) * pitch + pitch / 2, cy = (j / pitch) * pitch + pitch / 2;
                float dx = i - cx, dy = j - cy;
                bool dot = dx * dx + dy * dy <= 4.5f;
                bool lit = tmp[Mathf.Min(h - 1, cy) * w + Mathf.Min(w - 1, cx)].r > 0.45f;
                px[j * w + i] = dot ? (lit ? on : off) : new Color(0.015f, 0.015f, 0.015f);
            }
        var res = new Color32[w * h];
        for (int k = 0; k < res.Length; k++) { px[k].a = 1f; res[k] = KC(px[k]); }
        return res;
    }

    // 셔터 256px = 0.5m: 가로 골판 (높이 그림으로 노멀), 벗겨진 칠·녹
    static void ShutterPixels(out Color32[] albedo, out Color32[] normal)
    {
        const int N = 256;
        var px = new Color32[N * N];
        var hgt = new float[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float t = (y % 32) / 32f;
                float ridge = Mathf.Sin(t * Mathf.PI); // 골 하나 = 6.25cm
                float rust = Smooth01(0.6f, 0.9f, GrimeFbm(x, y, N, 4, 3, 2700));
                var c = new Color(0.6f, 0.6f, 0.58f) * (0.75f + 0.3f * ridge) * (0.85f + 0.3f * GrimeFbm(x, y, N, 16, 3, 2800));
                c = Color.Lerp(c, new Color(0.42f, 0.22f, 0.1f), rust * 0.7f);
                px[y * N + x] = KC(c);
                hgt[y * N + x] = ridge;
            }
        albedo = px;
        normal = KNormalFromHeight(hgt, N, 1.4f);
    }

    static void KFillRect(Color[] px, int w, int h, int x0, int y0, int x1, int y1, Color c)
    {
        for (int j = Mathf.Max(0, y0); j < Mathf.Min(h, y1); j++)
            for (int i = Mathf.Max(0, x0); i < Mathf.Min(w, x1); i++)
                px[j * w + i] = new Color(c.r, c.g, c.b, px[j * w + i].a);
    }

    // 간판 때: 아래쪽 흘러내린 때, 긁힘, 바랜 얼룩
    static void KWear(Color[] px, int w, int h, System.Random r, float amount)
    {
        var dirt = new Color(0.22f, 0.2f, 0.17f);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float n = GrimeFbm(i, j, 1024, 5, 4, 3000 + w);
                float drip = GrimeFbm(i, j, 1024, 20, 2, 3100 + w);
                float bottom = Mathf.Clamp01(1f - j / (float)h * 2.2f) * (0.4f + 0.6f * drip);
                float fade = Smooth01(0.58f, 0.85f, n) * 0.5f;
                var c = px[j * w + i];
                var a = c.a;
                c = Color.Lerp(c, dirt, Mathf.Clamp01(bottom * 0.55f + fade * 0.6f) * amount);
                c.a = a;
                px[j * w + i] = c;
            }
        for (int k = 0, n = 6 + r.Next(10); k < n; k++)
        {
            int x0 = r.Next(w), y0 = r.Next(h), len = 20 + r.Next(120);
            float ang = (float)r.NextDouble() * Mathf.PI;
            for (int s = 0; s < len; s++)
            {
                int x = x0 + Mathf.RoundToInt(Mathf.Cos(ang) * s), y = y0 + Mathf.RoundToInt(Mathf.Sin(ang) * s);
                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                var c = px[y * w + x];
                var a = c.a;
                c = Color.Lerp(c, new Color(0.15f, 0.14f, 0.13f), 0.6f * amount);
                c.a = a;
                px[y * w + x] = c;
            }
        }
    }

    // ---------- 1층 통유리 상점 ----------

    // 바깥 면 side(0 남 1 북 2 서 3 동)에서 벽 밖으로 나가는 로컬 z 부호
    static float KOutSign(int side) => side == 1 || side == 2 ? 1f : -1f;

    // 상점 상태: 0 유리 멀쩡(45%), 1 깨짐(35%), 2 셔터 내림(20%)
    static int KShopState(System.Random r)
    {
        double v = r.NextDouble();
        return v < 0.45 ? 0 : v < 0.8 ? 1 : 2;
    }

    // 상점 구멍: 문이 있는 면이면 문 옆의 더 긴 쪽(들)에, 아니면 가운데에 큰 통유리 구멍. (c는 방 모서리 기준, RoomWalls가 벽 두께만큼 옮긴다)
    static Op[] KShopOps(float len, float doorC)
    {
        var list = new List<Op>();
        if (doorC >= 0)
        {
            list.Add(DoorOp(doorC));
            float a0 = 0.35f, a1 = doorC - 0.7f - 0.25f, b0 = doorC + 0.7f + 0.25f, b1 = len - 0.35f;
            if (a1 - a0 >= 2.0f) list.Add(new Op((a0 + a1) / 2f, Mathf.Min(a1 - a0, 7f), 0.45f, 2.75f));
            if (b1 - b0 >= 2.0f) list.Add(new Op((b0 + b1) / 2f, Mathf.Min(b1 - b0, 7f), 0.45f, 2.75f));
        }
        else list.Add(new Op(len / 2f, Mathf.Min(len - 1.4f, 8f), 0.45f, 2.75f));
        return list.ToArray();
    }

    // 상점 구멍 꾸밈: 알루미늄 창틀, 유리(또는 깨진 유리), 바닥 돌 띠, 셔터 상자, (가끔) 내린 셔터·어닝. c는 벽 로컬 중심
    // state: 0 멀쩡한 유리, 1 깨짐, 2 셔터 내림
    static void KStorefront(Transform wall, float c, float w, float bottom, float top, float outSign, float t, int state, System.Random r)
    {
        var g = Group("Storefront", wall, new Vector3(c, 0, 0));
        float face = outSign * (t / 2f);
        float hgt = top - bottom;
        var frame = M["frameDark"];
        // 바닥 돌 띠 (바깥 면)
        Box("Base", g, new Vector3(0, bottom / 2f, face + outSign * 0.012f), new Vector3(w + 0.3f, bottom, 0.024f), M["tileStone"], 1f, false);
        // 창틀: 위·아래 가로대, 양 끝 세로대, 1.5m마다 중간 세로대, 2.1m 높이 가로대
        var bars = new List<CombineInstance>();
        float fz = outSign * Mathf.Max(t / 2f - 0.06f, 0.025f); // 얇은 가짜 벽(상가 빌딩 0.12)에서는 유리 앞면이 외벽 때 얼룩(+6~12mm)과 겹치지 않게 2.5cm 앞으로
        KPart(bars, new Vector3(w, 0.08f, 0.1f), 1f, new Vector3(0, bottom + 0.04f, fz), Quaternion.identity);
        KPart(bars, new Vector3(w, 0.08f, 0.1f), 1f, new Vector3(0, top - 0.04f, fz), Quaternion.identity);
        int cols = Mathf.Max(1, Mathf.RoundToInt(w / 1.5f));
        for (int i = 0; i <= cols; i++)
            KPart(bars, new Vector3(0.07f, hgt, 0.1f), 1f, new Vector3(-w / 2f + i * w / cols, bottom + hgt / 2f, fz), Quaternion.identity);
        if (top - bottom > 1.9f) KPart(bars, new Vector3(w, 0.06f, 0.1f), 1f, new Vector3(0, bottom + 1.75f, fz), Quaternion.identity);
        CombineInto(g, "Frame", bars, frame);
        if (state == 0)
        {
            Box("Glass", g, new Vector3(0, bottom + hgt / 2f, fz), new Vector3(w - 0.1f, hgt - 0.1f, 0.012f), M["shopGlass"], 1f, true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        else if (state == 1)
        {
            // 깨진 유리: 위 가로대에 매달린 조각, 아래 가로대 위에 선 조각, 바닥의 유리 가루. 막는 판정은 허리 높이까지
            var shards = new List<CombineInstance>();
            for (int i = 0, n = 4 + r.Next(5); i < n; i++)
            {
                float sx = KF(r, -w / 2f + 0.2f, w / 2f - 0.2f);
                bool hang = r.NextDouble() < 0.55;
                float sh = KF(r, 0.15f, 0.55f);
                KPart(shards, new Vector3(KF(r, 0.12f, 0.45f), sh, 0.01f), 1f, new Vector3(sx, hang ? top - 0.08f - sh / 2f : bottom + 0.08f + sh / 2f, fz), Quaternion.Euler(0, 0, KF(r, -20f, 20f)));
            }
            for (int i = 0; i < 12; i++)
                KPart(shards, new Vector3(KF(r, 0.04f, 0.14f), 0.006f, KF(r, 0.04f, 0.14f)), 1f, new Vector3(KF(r, -w / 2f, w / 2f), 0.004f, face + outSign * KF(r, 0.1f, 1.1f)), Quaternion.Euler(0, KF(r, 0, 360), 0));
            CombineInto(g, "Shards", shards, M["shopGlass"]);
            ColliderBox("ShardGuard", g, new Vector3(0, bottom + 0.35f, fz), new Vector3(w, 0.7f, 0.08f), Vector3.zero);
            ColliderBox("ShardGuardTop", g, new Vector3(0, top - 0.3f, fz), new Vector3(w, 0.6f, 0.08f), Vector3.zero);
        }
        else
        {
            // 내린 셔터: 구멍을 덮는 골판 (살짝 찌그러지고 아래 틈)
            var sh = Box("Shutter", g, new Vector3(0, bottom + hgt / 2f + 0.06f, face + outSign * 0.03f), new Vector3(w + 0.1f, hgt - 0.02f, 0.03f), M["shutter"], 0.5f, true, new Vector3(0, 0, KF(r, -1.5f, 1.5f)));
            Box("ShutterRail", g, new Vector3(-w / 2f - 0.07f, bottom + hgt / 2f, face + outSign * 0.03f), new Vector3(0.06f, hgt + 0.1f, 0.07f), frame, 1f, false);
            Box("ShutterRail", g, new Vector3(w / 2f + 0.07f, bottom + hgt / 2f, face + outSign * 0.03f), new Vector3(0.06f, hgt + 0.1f, 0.07f), frame, 1f, false);
        }
        // 셔터 상자 (위 가로대 위, 바깥으로 둥근 통)
        var box = new List<CombineInstance>();
        box.Add(new CombineInstance { mesh = KBuiltin(PrimitiveType.Cylinder), transform = Matrix4x4.TRS(new Vector3(0, top + 0.1f, face + outSign * 0.1f), Quaternion.Euler(0, 0, 90), new Vector3(0.26f, (w + 0.3f) / 2f, 0.26f)) });
        CombineInto(g, "ShutterBox", box, M["steelGrey"]);
        // 어닝 (5곳 중 2곳): 틀 + 기운 천, 한 폭은 찢어져 늘어졌다
        if (state != 2 && r.NextDouble() < 0.4)
        {
            var cloth = r.NextDouble() < 0.5 ? M["awningRed"] : M["awningGreen"];
            var aw = Group("Awning", g, new Vector3(0, top + 0.02f, face + outSign * 0.02f));
            var rods = new List<CombineInstance>();
            foreach (float x in new[] { -w / 2f + 0.1f, w / 2f - 0.1f })
                KRod(rods, new Vector3(x, 0, 0), new Vector3(x, -0.35f, outSign * 1.05f), 0.02f);
            KRod(rods, new Vector3(-w / 2f + 0.1f, -0.35f, outSign * 1.05f), new Vector3(w / 2f - 0.1f, -0.35f, outSign * 1.05f), 0.02f);
            CombineInto(aw, "Rods", rods, M["steelGrey"]);
            int strips = Mathf.Max(2, Mathf.RoundToInt(w / 0.9f));
            float sw = w / strips;
            int torn = r.Next(strips);
            for (int i = 0; i < strips; i++)
            {
                float x = -w / 2f + (i + 0.5f) * sw;
                if (i == torn)
                {
                    // 찢어진 폭: 틀에서 늘어진 천 (아래로)
                    Box("Torn", aw, new Vector3(x, -0.5f, outSign * 0.3f), new Vector3(sw - 0.04f, 0.015f, 0.9f), cloth, 1f, false, new Vector3(outSign * 70f, 0, KF(r, -6f, 6f)));
                    continue;
                }
                // 천은 틀(벽에서 0 → 1.05m 밖에서 -0.35)을 따라 바깥으로 내려간다: Euler(a)는 로컬 +z를 (0, -sin a, cos a)로 보내므로 a = outSign·18
                // (예전 -18은 바깥 끝이 들려 틀과 X자로 엇갈렸다). 콜라이더 없음, 난수 없음
                Box("Cloth", aw, new Vector3(x, -0.17f, outSign * 0.52f), new Vector3(sw - 0.04f, 0.015f, 1.1f), cloth, 1f, false, new Vector3(outSign * 18f, 0, 0));
            }
        }
    }

    // ---------- 상가 빌딩 (들어갈 수 없는 탑) ----------

    // 꽉 찬 덩어리 건물의 바깥 면에 붙는 1층 상점 칸: 면 밖 0.15m에 가짜 벽 좌표계를 두고 통유리 상점을 짓는다 (유리 뒤는 어두운 벽)
    static void KTowerShopfront(Transform g, int side, float x0, float z0, float w, float d, System.Random r)
    {
        float len = side < 2 ? w : d;
        float yaw = side < 2 ? 0f : -90f;
        var outN = KSideOut(side);
        var start = side == 0 ? new Vector3(x0, 0, z0) : side == 1 ? new Vector3(x0, 0, z0 + d) : side == 2 ? new Vector3(x0, 0, z0) : new Vector3(x0 + w, 0, z0);
        // 가짜 벽 두께 0.12: 창틀은 면에 반쯤 묻히고 유리는 면과 겹치지 않게 6mm씩 앞뒤로 나온다
        var fake = Group("ShopBay", g, start, yaw);
        float bay = Mathf.Min(len - 1.8f, 8f);
        KStorefront(fake, len / 2f, bay, 0.45f, 2.75f, KOutSign(side), 0.12f, KShopState(r), r);
        // 유리문 (칸 옆)
        float dx = len / 2f + bay / 2f + 0.55f;
        if (dx + 0.5f > len - 0.2f) dx = len / 2f - bay / 2f - 0.55f;
        float fz = KOutSign(side) * 0.1f;
        Box("DoorFrame", fake, new Vector3(dx, 1.15f, fz), new Vector3(1.0f, 2.3f, 0.06f), M["frameDark"], 1f, false);
        Box("DoorGlass", fake, new Vector3(dx, 1.15f, fz), new Vector3(0.84f, 2.14f, 0.012f), M["shopGlass"], 1f, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Box("DoorBar", fake, new Vector3(dx, 1.0f, fz + KOutSign(side) * 0.05f), new Vector3(0.7f, 0.035f, 0.035f), M["steelGrey"], 1f, false);
    }

    // 상가 빌딩 간판: 1층 큰 간판 + 층마다 창문 아래 가로 간판(면이 넓으면 둘로 나눔) + 돌출 간판 하나
    static void KTowerSigns(Transform g, int xSide, int zSide, float x0, float z0, float w, float d, int floors, System.Random r)
    {
        foreach (int side in new[] { zSide, xSide })
        {
            float len = side < 2 ? w : d;
            KSignBand(g, side, x0, z0, w, d, 2.95f, 3.95f, r.Next(KTraderShop), r.NextDouble() < 0.12 ? 2 : (r.NextDouble() < 0.3 ? 1 : 0), r.NextDouble() < 0.2, r, split: true);
            for (int f = 1; f < floors; f++)
            {
                float y0 = 3.5f + f * 3.2f + 0.05f, y1 = y0 + 0.8f;
                if (len > 9f && r.NextDouble() < 0.6)
                {
                    float cut = len * KF(r, 0.4f, 0.6f);
                    int s1 = r.Next(KTraderShop), s2 = (s1 + 1 + r.Next(KTraderShop - 1)) % KTraderShop; // 서로 다른 상호
                    KSignBand(g, side, x0, z0, w, d, y0, y1, s1, r.NextDouble() < 0.25 ? 1 : 0, r.NextDouble() < 0.08, r, 0.15f, cut - 0.1f, split: true);
                    KSignBand(g, side, x0, z0, w, d, y0, y1, s2, r.NextDouble() < 0.25 ? 1 : 0, r.NextDouble() < 0.08, r, cut + 0.1f, len - 0.15f, split: true);
                }
                else if (r.NextDouble() < 0.8)
                    KSignBand(g, side, x0, z0, w, d, y0, y1, r.Next(KTraderShop), r.NextDouble() < 0.25 ? 1 : 0, r.NextDouble() < 0.08, r, len * 0.1f, len * 0.9f, split: true);
            }
        }
        int ss = r.NextDouble() < 0.5 ? xSide : zSide;
        KSideSign(g, ss, (ss < 2 ? w : d) - 0.7f, 3.5f + 3.2f * (1 + r.Next(Mathf.Max(1, floors - 1))) + 0.6f, x0, z0, w, d, r.Next(KSideSigns.Length));
        // 한 씬에 하나: 1층 간판과 2층 창 사이(4.15~4.35m)에 '임대문의' LED 전광판. 건물 자리로 정한 따로 된 난수 (도시 난수 r은 그대로)
        if (kLedBars == 0 && M.ContainsKey("ledBar") && KRandom(g.TransformPoint(new Vector3(x0, 0, z0)), 77).NextDouble() < 0.3)
        {
            kLedBars++;
            KLedBar(g, zSide, (zSide < 2 ? w : d) * 0.5f, 4.25f, x0, z0, w, d);
        }
    }

    // LED 전광판: 2.0×0.2×0.08m 검은 함 + 빨간 점 글자 앞면 (깜빡임·가끔 스파크, 등은 없다)
    static void KLedBar(Transform g, int side, float along, float y, float X0, float Z0, float W, float D)
    {
        var outN = KSideOut(side);
        float yaw = side == 0 ? 0f : side == 1 ? 180f : side == 2 ? 90f : -90f; // 로컬 -z가 바깥을 본다 (KSignBand와 같은 규칙)
        var sg = Group("LedBar", g, FacePoint(side, along, y, X0, Z0, W, D) + outN * 0.06f, yaw);
        Box("Body", sg, Vector3.zero, new Vector3(2.06f, 0.24f, 0.08f), M["frameDark"], 1f, false);
        var q = new KQuads();
        q.Add(new Vector3(0, 0, -0.042f), Vector3.back, 2.0f, 0.2f, new Rect(0f, 0f, 1f, 1f));
        KQuadsInto(sg, "Face", q, M["ledBar"]);
        var face = sg.GetChild(sg.childCount - 1).GetComponent<MeshRenderer>();
        GameObjectUtility.SetStaticEditorFlags(face.gameObject, 0);
        var sf = sg.gameObject.AddComponent<SignFlicker>();
        sf.face = face;
        sf.sparkLocal = new Vector3(0.9f, -0.12f, -0.04f);
        sf.sparkNormal = Vector3.back;
        sf.sparkChance = 0.3f;
        var rods = new List<CombineInstance>();
        KRod(rods, new Vector3(0.9f, 0.05f, 0.04f), new Vector3(1.05f, 0.6f, 0.06f), 0.012f); // 늘어진 전원선
        CombineInto(sg, "Cable", rods, M["cable"]);
    }

    // ---------- 간판 ----------

    // 가로 간판: 바깥 면 side의 벽 위 (y 2.95~3.95) 전체 폭. kind: 0 걸림, 1 기움, 2 떨어짐(인도에 기대 누움). lit이면 켜진 재질 + 깜빡이는 등
    // a0~a1: 면을 따라 간판이 차지하는 구간 (a1 < 0이면 면 전체)
    // doorAlong: 면을 따라 잰 문 중심(음수면 문 없음). 떨어진 간판(kind 2)이 문 앞을 막지 않게 한다
    static void KSignBand(Transform g, int side, float X0, float Z0, float W, float D, float y0, float y1, int shop, int kind, bool lit, System.Random r, float a0 = 0f, float a1 = -1f, float doorAlong = -1f, bool split = false)
    {
        float faceLen = side < 2 ? W : D;
        if (a1 < 0f) a1 = faceLen;
        bool flat = false;
        if (kind == 2 && doorAlong >= 0f)
        {
            // 떨어진 간판이 문 앞을 막으면 안의 좀비가 못 나오고 플레이어도 못 들어간다: 문에서 2.4m 이상 떨어진 긴 쪽 구간에만 기대 눕히고,
            // 그 구간이 3m도 안 되면 인도 바깥쪽(벽에서 1.6~2.6m)에 납작하게 눕혀 벽을 따라 지나갈 길을 남긴다
            float left = doorAlong - 2.4f - a0, right = a1 - (doorAlong + 2.4f);
            if (Mathf.Max(left, right) >= 3f) { if (left >= right) a1 = doorAlong - 2.4f; else a0 = doorAlong + 2.4f; }
            else flat = true;
        }
        float len = a1 - a0;
        float mid = (a0 + a1) / 2f;
        var outN = KSideOut(side);
        var center = FacePoint(side, mid, (y0 + y1) / 2f, X0, Z0, W, D) + outN * 0.12f;
        // 로컬 -z(얼굴 쿼드가 보는 쪽)가 바깥 outN을 보게: Euler(0, t)는 -z를 (-sin t, 0, -cos t)로 보낸다 → 남 0, 북 180, 서 +90, 동 -90
        // (City.cs의 선반 backYaw와 같은 규칙. 예전 값은 서·동이 거꾸로라 그 벽의 간판 얼굴·걸이·등·스파크가 모두 벽 쪽을 봤다)
        float yaw = side == 0 ? 0f : side == 1 ? 180f : side == 2 ? 90f : -90f;
        // 떨어진 간판(kind 2)은 서·동에서도 예전 방향 그대로 둔다: 얼굴이 땅을 보고 누워 방향이 보이지 않는데, 몸통 판정이
        // 내비메시 굽기와 잔해·아이템·시체 배치의 물리 검사에 들어간다 (돌리면 판정 상자의 높낮이가 뒤집힌다)
        if (kind == 2 && side >= 2) yaw = -yaw;
        var sg = Group("Sign", g, center, yaw);
        float h = y1 - y0, dep = 0.22f;
        var mat = lit ? M["signLit" + shop] : M["sign" + shop];
        if (kind == 2)
        {
            // 떨어진 간판: 인도에 비스듬히 기대 누움 (벽에는 자국만)
            Box("Ghost", g, FacePoint(side, mid, (y0 + y1) / 2f, X0, Z0, W, D) + outN * 0.004f, side < 2 ? new Vector3(len - 0.3f, h - 0.1f, 0.006f) : new Vector3(0.006f, h - 0.1f, len - 0.3f), M["soot"], 1f, false);
            if (flat)
            {
                // 문 앞을 비우려고 인도 바깥쪽에 얼굴을 위로 납작하게 (벽과 간판 사이 1.6m 통로)
                sg.localPosition = FacePoint(side, mid + KF(r, -1f, 1f), 0, X0, Z0, W, D) + outN * 2.1f + Vector3.up * (dep / 2f + 0.02f);
                sg.localRotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(90f, KF(r, -8f, 8f), 0);
            }
            else
            {
                sg.localPosition = FacePoint(side, mid + KF(r, -1f, 1f), 0, X0, Z0, W, D) + outN * 0.9f;
                sg.localRotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(-62f, KF(r, -8f, 8f), 0);
                sg.localPosition += Vector3.up * 0.45f;
            }
        }
        else if (kind == 1)
        {
            // 한쪽 걸이가 빠져 기운 간판. 서·동은 위에서 방향을 180° 고쳤으므로 기울기 부호를 뒤집어 몸통이 예전 자리 그대로(같은 끝이 처지게) 남는다:
            // Ry(yaw+180)·Rz(-φ) = Ry(yaw)·Rz(φ)·Ry(180) — 얼굴·걸이·등·스파크만 길 쪽으로 돈다. 뽑는 수와 순서는 예전과 같다 (KF, NextDouble)
            sg.localRotation *= Quaternion.Euler(0, 0, KF(r, 7f, 14f) * (r.NextDouble() < 0.5 ? 1f : -1f) * (side >= 2 ? -1f : 1f));
            sg.localPosition += Vector3.up * -0.1f;
        }
        // 상가 빌딩(KTowerSigns, split)에 9.5m가 넘게 걸린 간판(kind 0)은 실제 거리처럼 간판 둘로 나눈다 (가로 간판은 10m·건물 폭 80% 이하): 오른쪽 것은 다른 세입자, 꺼진 간판.
        // 들어갈 수 있는 상점·잡상인 건물(City.cs·Ruins.cs)은 안의 가게와 간판이 한 집이라 나누지 않는다.
        // 나누는 자리·두 번째 상호는 간판 자리(높이 포함)로 정한 따로 된 난수에서 뽑는다 — 도시의 난수 r은 예전과 같은 수를 같은 차례로 쓴다.
        // 걸린 간판의 몸통에는 충돌이 없어(떨어진 간판 kind 2만 있다) 내비메시·배치는 그대로다
        var pr = KRandom(new Vector3(center.x + center.y * 13.7f, 0f, center.z - center.y * 7.1f), 71);
        float cut = split && kind == 0 && len > 9.5f && shop != KTraderShop ? (float)(0.42 + 0.16 * pr.NextDouble()) : 1f;
        int shop2 = (shop + 1 + pr.Next(KTraderShop - 1)) % KTraderShop;
        Renderer firstFace = null;
        // 켜진 간판 가운데 절반만 불이 들어온다 (도시 씬만, 도시 난수와 무관한 차례 세기). 꺼진 쪽도 아래에서 도시 난수는 예전처럼 뽑는다
        bool litOn = lit && kind != 2 && (!kTripoCity || (kLitSigns++ % 2) == 0);
        var letterTiers = new List<Renderer>(); // 약국 입체 글자 (켜진 간판이면 함께 깜빡인다)
        float px0 = 0f, pl0 = len; // 첫 조각(켜진 간판이면 빛나는 쪽)의 가운데·길이: 등과 스파크 자리를 그 조각에 맞춘다
        var trim = new List<CombineInstance>();
        for (int part = 0; part < (cut < 1f ? 2 : 1); part++)
        {
            // part 0 = 왼쪽(또는 전체), part 1 = 오른쪽. 두 조각의 몸통 사이는 0.5m 빈 벽
            float pa = part == 0 ? -len / 2f : -len / 2f + len * cut + 0.15f;
            float pb = cut >= 1f ? len / 2f : (part == 0 ? -len / 2f + len * cut - 0.15f : len / 2f);
            float pl = pb - pa, px = (pa + pb) / 2f;
            Box("Body", sg, new Vector3(px, 0, 0), new Vector3(pl - 0.2f, h, dep), M["tire"], 1f, kind == 2);
            var pmat = part == 0 ? mat : M["sign" + shop2];
            // 삼일약국(상호 1)은 Tripo 입체 글자: 앞면의 상호 칸은 바탕만 칠하고 그 앞에 글자를 세운다 (도시 씬만, 판·재질이 있을 때)
            // 상호마다 Tripo 입체 글자 (2026-12-05 사용자 "모든 가게들의 간판을 업그레이드"): 판·재질이 있는 상호만, 도시 씬과 컷씬·메인 메뉴 거리(kShopLetters, 12-05)
            int pshop = part == 0 ? shop : shop2;
            bool letters3d = (kTripoCity || kShopLetters) && kind != 2 && T31LettersReady(pshop);
            var fr = KSignFace(sg, px, pl - 0.26f, h - 0.06f, -dep / 2f - 0.002f, pmat, pr, letters3d, out float mainX, out float mainW);
            if (letters3d)
            {
                // 글자가 빛나는 것은 사용자가 정한 빛나는 상호(KGlowingSigns)만 — 나머지 켜진 간판은 판만 빛난다
                bool letLit = part == 0 && litOn && System.Array.IndexOf(KGlowingSigns, pshop) >= 0;
                var lt = T31ShopLetters(sg, pshop, px + mainX + mainW / 2f, mainW, h - 0.06f, -dep / 2f - 0.002f, letLit);
                if (lt != null && letLit) letterTiers.AddRange(lt); // 빛나지 않는 글자는 함께 깜빡이지 않는다 (판만 깜빡임: 꺼질 때 글자가 검게 죽지 않게)
            }
            if (part == 0) { firstFace = fr; px0 = px; pl0 = pl; }
            // 틀 (위·아래·양 끝)
            KPart(trim, new Vector3(pl - 0.16f, 0.04f, dep + 0.02f), 1f, new Vector3(px, h / 2f, 0), Quaternion.identity);
            KPart(trim, new Vector3(pl - 0.16f, 0.04f, dep + 0.02f), 1f, new Vector3(px, -h / 2f, 0), Quaternion.identity);
            foreach (float x in new[] { px - (pl - 0.2f) / 2f, px + (pl - 0.2f) / 2f })
                KPart(trim, new Vector3(0.04f, h + 0.02f, dep + 0.02f), 1f, new Vector3(x, 0, 0), Quaternion.identity);
            // 걸이 (벽 쪽 받침 둘)
            if (kind != 2)
                foreach (float x in new[] { px - pl * 0.35f, px + pl * 0.35f })
                    KPart(trim, new Vector3(0.06f, 0.06f, 0.14f), 1f, new Vector3(x, h / 2f - 0.1f, dep / 2f + 0.06f), Quaternion.identity);
        }
        CombineInto(sg, "Trim", trim, M["steelGrey"]);
        if (lit && kind != 2 && !litOn)
        {
            // 꺼진 간판: 도시 난수는 예전처럼 두 번 뽑고(스파크 자리·확률) 버린다. 앞면은 빛나지 않는 재질
            KF(r, -len * 0.35f, len * 0.35f);
            KF(r, 0.25f, 0.5f);
            if (firstFace != null) firstFace.sharedMaterial = M["sign" + shop];
        }
        else if (lit && kind != 2)
        {
            var l = PointLight("SignLight", sg, new Vector3(px0, -h / 2f - 0.2f, -0.7f), new Color(1f, 0.92f, 0.8f), 5f, 8f);
            Flicker(l, 0.45f, 11f, true);
            // 고장 난 전기: 글자 빛이 들어왔다 나가고 가끔 노란 스파크가 파지직 튄다 (런타임 SignFlicker)
            var sf = sg.gameObject.AddComponent<SignFlicker>();
            sf.face = firstFace;
            sf.lamp = l;
            sf.sparkLocal = new Vector3(px0 + KF(r, -len * 0.35f, len * 0.35f) / len * pl0, -h / 2f + 0.02f, -dep / 2f); // 뽑는 수는 예전 그대로, 첫 조각 안으로 옮긴다
            sf.sparkNormal = Vector3.back;
            sf.sparkChance = (float)KF(r, 0.25f, 0.5f);
            if (letterTiers.Count > 0) sf.extraFaces = letterTiers.ToArray();
        }
    }

    // 가로 간판 앞면: 그림판(SignPixels)의 칸을 원래 비율(4:1)로 놓고, 남는 길이는 바탕 칸을 4:1 조각으로 이어 붙인다. 글자는 늘어나지 않는다.
    //  - 판이 칸 하나보다 짧거나 비슷하면(≤1.06배) 상호 칸 하나를 판에 맞춘다 (칸보다 짧은 판에서는 그만큼 좁아진다: 문을 비킨 떨어진 간판 3m면 23%. 예전과 같다)
    //  - 상호 칸 둘 + 여백이 들어가는 긴 판(높이의 8.7배 이상)은 왼쪽에 상호, 남은 자리 가운데에 전화번호 칸
    //  - 그 사이는 상호 칸을 가운데 또는 왼쪽(간판 자리 난수 pr)에
    // 바탕 조각은 칸에서 멀어지는 쪽으로 이어 붙여 칸과 맞닿는 곳의 무늬가 이어진다 (칸 왼쪽은 u 1에서 끝나고, 오른쪽은 u 0에서 시작).
    // 한 메시(Face)로 합쳐 SignFlicker가 예전처럼 렌더러 하나를 깜빡인다. cx = 판 가운데 x, z = 앞면 깊이 (sg 로컬, 보는 쪽 -z)
    // blankMain: 상호 칸에 그림 대신 바탕만 (그 앞에 입체 글자를 세울 때). mainX·mainW: 상호 칸의 왼쪽 끝(판 가운데 기준)과 폭
    static Renderer KSignFace(Transform sg, float cx, float W, float H, float z, Material mat, System.Random pr, bool blankMain, out float mainX, out float mainW)
    {
        const float inset = 2f / (KSignRowH * 3); // 줄 경계에서 이웃 줄이 번지지 않게 2px 안쪽
        var mainUV = blankMain ? new Rect(0f, inset, 1f, 1f / 3f - 2f * inset) : new Rect(0f, 2f / 3f + inset, 1f, 1f / 3f - 2f * inset);
        var telUV = new Rect(0f, 1f / 3f + inset, 1f, 1f / 3f - 2f * inset);
        float bgV0 = inset, bgV1 = 1f / 3f - inset;
        var q = new KQuads();
        float tw = 4f * H; // 칸 하나·바탕 조각 하나의 폭
        bool left = pr.NextDouble() < 0.35; // 전화번호 칸이 없는 중간 길이 판에서 상호를 왼쪽에
        System.Action<float, float, Rect> Panel = (x0, wdt, uv) => q.Add(new Vector3(cx + x0 + wdt / 2f, 0, z), Vector3.back, wdt, H, uv);
        // 바탕 채우기: [a, b] 구간을 dir 쪽으로 이어 붙인다. dir +1 = a에서 시작해 오른쪽으로 (u 0부터), -1 = b에서 시작해 왼쪽으로 (u 1에서 끝)
        System.Action<float, float, int> Fill = (a, b, dir) =>
        {
            float g = b - a;
            if (g < 1e-4f) return;
            int full = Mathf.FloorToInt(g / tw);
            float rem = g - full * tw;
            for (int k = 0; k < full; k++)
            {
                float x0 = dir > 0 ? a + k * tw : b - (k + 1) * tw;
                Panel(x0, tw, new Rect(0f, bgV0, 1f, bgV1 - bgV0));
            }
            if (rem > 1e-4f)
            {
                float f = rem / tw;
                if (dir > 0) Panel(a + full * tw, rem, new Rect(0f, bgV0, f, bgV1 - bgV0));
                else Panel(a, rem, new Rect(1f - f, bgV0, f, bgV1 - bgV0));
            }
        };
        float L = -W / 2f, R = W / 2f;
        mainX = L; mainW = W;
        if (W <= tw * 1.06f) Panel(L, W, mainUV);
        else if (W >= 2f * tw + 0.7f * H)
        {
            float m0 = L + 0.35f * H, m1 = m0 + tw;
            // 전화번호 칸은 남은 자리 가운데쯤, 다만 상호 칸과의 사이가 바탕 조각의 정수배가 되게 (그래야 전화 칸 왼쪽 무늬가 이어진다. 남는 길이는 오른쪽 끝으로 간다)
            float t0 = m1 + Mathf.Floor(((m1 + R) / 2f - tw / 2f - m1) / tw + 0.5f) * tw;
            t0 = Mathf.Min(t0, R - tw);
            float t1 = t0 + tw;
            Fill(L, m0, -1);
            Panel(m0, tw, mainUV);
            mainX = m0; mainW = tw;
            Fill(m1, t0, +1);
            Panel(t0, tw, telUV);
            Fill(t1, R, +1);
        }
        else
        {
            float m0 = left ? Mathf.Min(L + 0.35f * H, R - tw) : -tw / 2f, m1 = m0 + tw; // 판이 짧아 여백이 안 나오면 칸이 판 밖으로 나가지 않게
            Fill(L, m0, -1);
            Panel(m0, tw, mainUV);
            mainX = m0; mainW = tw;
            Fill(m1, R, +1);
        }
        KQuadsPad24(q);
        KQuadsInto(sg, "Face", q, mat);
        var face = sg.GetChild(sg.childCount - 1).GetComponent<MeshRenderer>();
        GameObjectUtility.SetStaticEditorFlags(face.gameObject, 0); // 예전 앞면(Prim 사각형)처럼 정적 묶음에 넣지 않는다 (깜빡이는 간판이 재질 사본을 쓴다)
        return face;
    }

    // 돌출 간판: 바깥 면 side의 along 자리, y 높이에 벽에서 0.55m 나와 선다 (브래킷 둘)
    static void KSideSign(Transform g, int side, float along, float y, float X0, float Z0, float W, float D, int index)
    {
        var outN = KSideOut(side);
        var p = FacePoint(side, along, y, X0, Z0, W, D);
        var sg = Group("SideSign", g, p + outN * 0.45f, side < 2 ? 90f : 0f);
        Box("Body", sg, Vector3.zero, new Vector3(0.14f, 1.6f, 0.46f), M["tire"], 1f, false);
        foreach (float s in new[] { -1f, 1f })
        {
            var face = Prim(PrimitiveType.Quad, "Face", sg, new Vector3(s * 0.072f, 0, 0), new Vector3(0.44f, 1.56f, 1f), M["sideSign" + index], new Vector3(0, s > 0 ? -90f : 90f, 0));
            face.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        var rods = new List<CombineInstance>();
        var toWall = sg.InverseTransformDirection(-outN) * 0.42f;
        foreach (float dy in new[] { 0.55f, -0.55f })
            KRod(rods, new Vector3(0, dy, 0), toWall + new Vector3(0, dy, 0), 0.02f);
        CombineInto(sg, "Brackets", rods, M["steelGrey"]);
    }

    // ---------- 창문·실외기 ----------

    // 벽 구멍 창문 꾸밈 (2층): 흰 새시 틀 + 유리(막음). 깨진 창은 유리 대신 조각. 아래 실외기(절반)
    static void KWindowDress(Transform wall, float c, Op op, float outSign, float t, System.Random r)
    {
        var g = Group("WindowDress", wall, new Vector3(c, 0, 0));
        float fz = outSign * (t / 2f - 0.05f);
        float h = op.top - op.bottom, cy = (op.bottom + op.top) / 2f;
        var sash = new List<CombineInstance>();
        KPart(sash, new Vector3(op.w, 0.06f, 0.08f), 1f, new Vector3(0, op.bottom + 0.03f, fz), Quaternion.identity);
        KPart(sash, new Vector3(op.w, 0.06f, 0.08f), 1f, new Vector3(0, op.top - 0.03f, fz), Quaternion.identity);
        foreach (float x in new[] { -op.w / 2f + 0.03f, 0f, op.w / 2f - 0.03f })
            KPart(sash, new Vector3(0.06f, h, 0.08f), 1f, new Vector3(x, cy, fz), Quaternion.identity);
        KPart(sash, new Vector3(op.w + 0.1f, 0.05f, 0.16f), 1f, new Vector3(0, op.bottom - 0.025f, fz + outSign * 0.04f), Quaternion.identity); // 창턱
        CombineInto(g, "Sash", sash, M["whitePaint"]);
        bool broken = r.NextDouble() < 0.3;
        if (!broken) Box("Glass", g, new Vector3(0, cy, fz), new Vector3(op.w - 0.08f, h - 0.08f, 0.01f), M["glass"], 1f, true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        else
        {
            var shards = new List<CombineInstance>();
            for (int i = 0, n = 3 + r.Next(4); i < n; i++)
                KPart(shards, new Vector3(KF(r, 0.08f, 0.3f), KF(r, 0.1f, 0.35f), 0.01f), 1f, new Vector3(KF(r, -op.w / 2f + 0.12f, op.w / 2f - 0.12f), r.NextDouble() < 0.5 ? op.top - 0.2f : op.bottom + 0.2f, fz), Quaternion.Euler(0, 0, KF(r, -25f, 25f)));
            CombineInto(g, "Shards", shards, M["glass"]);
            ColliderBox("WindowGuard", g, new Vector3(0, cy, fz), new Vector3(op.w, h, 0.06f), Vector3.zero);
        }
        if (r.NextDouble() < 0.5) KAcUnit(g, new Vector3(KF(r, -op.w * 0.25f, op.w * 0.25f), op.bottom - 0.45f, outSign * (t / 2f + 0.18f)), outSign > 0 ? Quaternion.identity : Quaternion.Euler(0, 180f, 0), r);
    }

    // 실외기: 상자 + 앞면 팬 격자(로컬 +z, rot이 바깥을 보게 돌린다) + 받침 브래킷 + 배관
    // 간판 앞 잡동사니 정리 (2026-12-05 사용자 "간판쪽은 실외기를 제거하거나 위치를 이동"): 건물 하나를 다 지은 뒤 부른다.
    // 창 아래 1.2m에 다는 실외기(KUpperWindows)가 층마다 가로 간판 띠에 걸려 입체 글자·간판을 가렸고, 돌출 간판(SideSign)이 간판 띠 끝에 겹쳤다.
    // 간판은 제 좌표(기운 간판도 기운 그대로)의 상자로 겹침을 잰다 — 세계 축 상자로 재면 기운 간판이 벽 전체를 덮는 것으로 잡혔다 (12-05 검토).
    // 돌출 간판: 위아래로 가장 적게 옮기고(발밑 2.6m 위·지붕 0.3m 아래), 둘 데가 없으면 뺀다.
    // 실외기: 몸통(받침 팔·배관 제외)으로 재어 아래로(최대 1m, 간판 띠 밑 창 위 빈 벽)·옆으로(벽 모서리 0.45m 안)·위로 아주 조금(8cm, 위 창틀에 닿지 않게) 가운데 가장 적게 옮기고, 둘 데가 없으면 뺀다.
    // 난수를 쓰지 않는다 — 도시 난수 차례·배치는 그대로. 실외기 몸통 충돌체도 같이 옮겨지며 모두 2.4m보다 높은 벽에 붙어 길찾기에는 영향이 없다
    static int kClutterAcMoved, kClutterAcRemoved, kClutterSideMoved, kClutterSideRemoved;
    struct KSignBox { public Transform t; public Bounds lb; }
    static readonly Vector3[] kCorner = new Vector3[8];
    static void KCorners(Bounds b)
    {
        int i = 0;
        for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) for (int z = 0; z < 2; z++)
            kCorner[i++] = new Vector3(x == 0 ? b.min.x : b.max.x, y == 0 ? b.min.y : b.max.y, z == 0 ? b.min.z : b.max.z);
    }
    // t 아래 메시들을 space 좌표의 상자로 (space가 null이면 세계 축). skip 이름의 자식(과 그 아래)은 뺀다
    static bool KLocalBounds(Transform t, Transform space, string skip, out Bounds b)
    {
        b = new Bounds(); bool any = false;
        foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (skip != null) { bool under = false; for (var p = r.transform; p != null && p != t; p = p.parent) if (p.name == skip) { under = true; break; } if (under) continue; }
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            KCorners(mf.sharedMesh.bounds);
            for (int i = 0; i < 8; i++)
            {
                var w = r.transform.TransformPoint(kCorner[i]);
                var q = space != null ? space.InverseTransformPoint(w) : w;
                if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
            }
        }
        return any;
    }
    // above: 간판 윗변 위로 이만큼은 비운다 (실외기는 0.35m — 간판 바로 위에 얹힌 실외기는 길에서 올려다보면 글자를 가렸다, 12-05 후 사진)
    // front: 간판 앞(간판 좌표 -z)으로 이만큼은 비운다 (실외기는 1.2m — 컷씬 거리는 건물 사이가 1.3m라 맞은편 벽 실외기가 간판 바로 앞에 매달려 글자를 가렸다)
    static bool KHitsSign(Bounds wb, List<KSignBox> signs, float above = 0f, float front = 0f)
    {
        KCorners(wb);
        foreach (var s in signs)
        {
            var lb = new Bounds(s.t.InverseTransformPoint(kCorner[0]), Vector3.zero);
            for (int i = 1; i < 8; i++) lb.Encapsulate(s.t.InverseTransformPoint(kCorner[i]));
            var sb = s.lb;
            if (above > 0f) sb.max += new Vector3(0f, above, 0f);
            if (front > 0f) sb.min -= new Vector3(0f, 0f, front);
            if (lb.Intersects(sb)) return true;
        }
        return false;
    }
    static bool KHitsAny(Bounds b, List<Bounds> list, int skip = -1)
    {
        for (int i = 0; i < list.Count; i++) if (i != skip && list[i].Intersects(b)) return true;
        return false;
    }
    static void KClearSignClutter(Transform g, float X0, float Z0, float W, float D)
    {
        var signs = new List<KSignBox>();
        var props = new List<Bounds>();
        var sides = new List<Transform>();
        var acs = new List<Transform>();
        float roofTop = float.MinValue;
        // 이웃 건물도 본다 (같은 부모 아래 이미 지은 건물): 컷씬·메인 메뉴 거리는 건물이 붙어 있어 옆 건물 실외기가 이 건물 간판 앞에 걸렸다 (12-05 후 사진).
        // 이웃 건물의 실외기는 그 벽의 폭을 모르므로 위아래로만 옮기거나 뺀다. 돌출 간판은 이 건물 것만 옮긴다
        var scope = g.parent != null ? g.parent : g;
        foreach (var t in scope.GetComponentsInChildren<Transform>(true))
        {
            if (t == g || t == scope) continue;
            bool own = t.IsChildOf(g);
            if (t.name == "Sign" || t.name == "LedBar") { if (KLocalBounds(t, t, null, out var lb)) signs.Add(new KSignBox { t = t, lb = lb }); }
            else if (t.name == "SideSign") { if (own) sides.Add(t); else if (KLocalBounds(t, null, null, out var b)) props.Add(b); }
            else if (t.name == "AcUnit") acs.Add(t);
            else if (t.name == "Downpipe" || t.name == "Banner" || t.name == "MeterBox") { if (KLocalBounds(t, null, null, out var b)) props.Add(b); }
            else if ((t.name == "Mass" || t.name == "Upper") && t.parent == g) { if (KLocalBounds(t, null, null, out var b)) roofTop = Mathf.Max(roofTop, b.max.y); }
        }
        if (signs.Count == 0) return;
        float groundY = g.position.y;
        if (roofTop == float.MinValue) roofTop = groundY + 100f;
        // 1) 돌출 간판
        var sideB = new List<Bounds>();
        foreach (var s in sides)
        {
            if (!KLocalBounds(s, null, null, out var b)) continue;
            if (KHitsSign(b, signs))
            {
                float best = float.NaN;
                for (int k = 1; k <= 12 && float.IsNaN(best); k++)
                    foreach (float dy in new[] { -0.2f * k, 0.2f * k })
                    {
                        var nb = b; nb.center += Vector3.up * dy;
                        if (nb.min.y - groundY < 2.6f || nb.max.y > roofTop - 0.3f || KHitsSign(nb, signs) || KHitsAny(nb, props)) continue;
                        best = dy; break;
                    }
                if (float.IsNaN(best)) { Object.DestroyImmediate(s.gameObject); kClutterSideRemoved++; continue; }
                s.position += Vector3.up * best; b.center += Vector3.up * best; kClutterSideMoved++;
            }
            sideB.Add(b);
        }
        props.AddRange(sideB);
        // 2) 실외기 (몸통만 잰다: 받침 팔·배관 'Bracket'은 뺀다)
        var acB = new List<Bounds>();
        foreach (var a in acs) { KLocalBounds(a, null, "Bracket", out var b); b.Expand(-0.02f); acB.Add(b); }
        var moves = new List<Vector3>();
        for (int k = 1; k <= 20; k++) moves.Add(Vector3.down * (0.05f * k));
        moves.Add(Vector3.up * 0.04f); moves.Add(Vector3.up * 0.08f); // 위로는 아주 조금만 (위 창틀)
        for (int i = 0; i < acs.Count; i++)
        {
            var a = acs[i];
            var b = acB[i];
            if (!KHitsSign(b, signs, 0.35f, 1.2f) && !KHitsAny(b, sideB)) continue;
            var tw = a.right; tw.y = 0f; if (tw.sqrMagnitude > 1e-6f) tw.Normalize();
            bool ownAc = a.IsChildOf(g);
            var cand = new List<Vector3>(moves);
            if (ownAc) for (int k = 1; k <= 12; k++) { cand.Add(tw * (0.25f * k)); cand.Add(-tw * (0.25f * k)); }
            var tl = g.InverseTransformDirection(tw);
            bool alongX = Mathf.Abs(tl.x) > Mathf.Abs(tl.z);
            Vector3 bestMove = Vector3.zero; float bestLen = float.MaxValue;
            foreach (var mv in cand)
            {
                if (mv.magnitude >= bestLen) continue;
                var nb = b; nb.center += mv;
                var lp = g.InverseTransformPoint(a.position + mv);
                if (ownAc && (alongX ? (lp.x < X0 + 0.45f || lp.x > X0 + W - 0.45f) : (lp.z < Z0 + 0.45f || lp.z > Z0 + D - 0.45f))) continue; // 벽 모서리 안쪽
                if (nb.min.y - groundY < 2.4f) continue;
                if (KHitsSign(nb, signs, 0.35f, 1.2f) || KHitsAny(nb, props) || KHitsAny(nb, acB, i)) continue;
                bestMove = mv; bestLen = mv.magnitude;
            }
            if (bestLen < float.MaxValue) { a.position += bestMove; b.center += bestMove; acB[i] = b; kClutterAcMoved++; }
            else { Object.DestroyImmediate(a.gameObject); acB[i] = new Bounds(new Vector3(0, -9999f, 0), Vector3.zero); kClutterAcRemoved++; }
        }
    }

    static void KAcUnit(Transform parent, Vector3 pos, Quaternion rot, System.Random r)
    {
        var g = Group("AcUnit", parent, pos);
        g.localRotation = rot * Quaternion.Euler(0, 0, KF(r, -2f, 2f));
        const float outSign = 1f;
        Box("Body", g, Vector3.zero, new Vector3(0.78f, 0.54f, 0.3f), M["acUnit"], 1f, true);
        var fan = new GameObject("Fan");
        fan.transform.SetParent(g, false);
        fan.transform.localPosition = new Vector3(-0.12f, 0.02f, 0.155f);
        fan.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        fan.AddComponent<MeshFilter>().sharedMesh = KDisc("ac_fan", 0.2f, 20, 0.004f);
        fan.AddComponent<MeshRenderer>().sharedMaterial = M["grate"];
        GameObjectUtility.SetStaticEditorFlags(fan, StaticEditorFlags.BatchingStatic);
        var bits = new List<CombineInstance>();
        foreach (float x in new[] { -0.3f, 0.3f })
        {
            KBar(bits, new Vector3(0.04f, 0.04f, 0.34f), new Vector3(x, -0.29f, -outSign * 0.02f), Quaternion.identity); // 브래킷 팔은 뚜껑 없는 막대
            KRod(bits, new Vector3(x, -0.29f, outSign * 0.14f), new Vector3(x, -0.6f, -outSign * 0.16f), 0.015f);
        }
        KRod(bits, new Vector3(0.3f, 0.1f, -outSign * 0.16f), new Vector3(0.3f, 0.9f, -outSign * 0.17f), 0.02f);
        // 브래킷은 실외기마다 모양이 같다 (위 조각은 모두 상수): 묶음에 한 번만 넣고 같은 메시를 같이 쓴다 (예전에는 실외기마다 62정점 메시를 새로 만들었다).
        // 이름·자리·재질·정적 표시·그림자는 CombineInto와 같고 메시 이름만 다르다. 난수를 쓰지 않는다
        if (!meshCache.TryGetValue("ac_bracket", out var bracket))
        {
            bracket = new Mesh { name = "ac_bracket" };
            bracket.CombineMeshes(bits.ToArray(), true, true);
            bracket.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(bracket, meshContainer);
            meshCache["ac_bracket"] = bracket;
        }
        var bgo = new GameObject("Bracket");
        bgo.transform.SetParent(g, false);
        bgo.AddComponent<MeshFilter>().sharedMesh = bracket;
        bgo.AddComponent<MeshRenderer>().sharedMaterial = M["steelGrey"];
        GameObjectUtility.SetStaticEditorFlags(bgo, StaticEditorFlags.BatchingStatic);
        // 도시·102동: 몸통·팬을 품질별 실외기로 (뒷면을 벽 쪽에 붙이고 폭을 맞추고, 다리 끝을 예전 몸통 바닥에. 콜라이더는 그대로, 난수 안 씀).
        // 그림자는 드리우지 않는다: 467개라 그림자 그리기 부담이 크고, 높음·매우 높음 판의 둥근 철망·두꺼운 날개가 손전등 그림자로 팬 자리를 까맣게 덮었다 (11-23 검수)
        if (kTripoCity || kTripoApt)
        {
            var ach = TripoSwap(g, "ac_unit_01", new[] { "Body", "Fan" }, TripoFit.Width, TripoAlign.BackBottom);
            if (ach != null) foreach (var acr in ach.GetComponentsInChildren<MeshRenderer>(true)) acr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 코드 브래킷(받침 팔·배관) 겉모습을 뺀다: Tripo 실외기는 제 다리·배관이 있어 받침이 두 벌로 보였다 (11-23 재검수, 사용자 "둘 다 손보기"). 콜라이더는 원래 없다
            if (ach != null)
            {
                var br = g.Find("Bracket");
                if (br != null) { var brr = br.GetComponent<MeshRenderer>(); if (brr != null) Object.DestroyImmediate(brr); var brf = br.GetComponent<MeshFilter>(); if (brf != null) Object.DestroyImmediate(brf); }
            }
        }
    }

    // 위층 겉모습 창문 (들어갈 수 없는 층): 흰 틀 + 어두운 유리, 실외기 더러, 깨진 창 조금. FacadeWindows와 같은 자리·같은 수
    static void KUpperWindows(Transform g, float x0, float z0, float w, float d, float baseY, int floors, System.Random r)
    {
        var glass = new List<CombineInstance>();
        var sash = new List<CombineInstance>();
        var shards = new List<CombineInstance>();
        var vinylWins = new List<KVinylWin>();
        for (int f = 0; f < floors; f++)
        {
            float y = baseY + f * 3.2f + 1.7f;
            for (int side = 0; side < 4; side++)
            {
                float len = side < 2 ? w : d;
                int cols = Mathf.Max(1, Mathf.FloorToInt(len / 3f));
                for (int i = 0; i < cols; i++)
                {
                    if (r.NextDouble() < 0.06) continue;
                    float u = (i + 0.5f) * len / cols;
                    var outN = KSideOut(side);
                    var p = FacePoint(side, u, y, x0, z0, w, d) + outN * 0.03f;
                    var q = side < 2 ? Quaternion.identity : Quaternion.Euler(0, 90, 0);
                    bool broken = r.NextDouble() < 0.12;
                    if (!broken && f < 3) vinylWins.Add(new KVinylWin { f = f, side = side, p = p, outN = outN });
                    if (!broken) glass.Add(new CombineInstance { mesh = BoxMesh(new Vector3(1.04f, 1.44f, 0.04f), 1f), transform = Matrix4x4.TRS(p, q, Vector3.one) });
                    else
                        for (int s = 0; s < 3; s++)
                            shards.Add(new CombineInstance { mesh = BoxMesh(new Vector3(KF(r, 0.1f, 0.3f), KF(r, 0.12f, 0.35f), 0.03f), 1f), transform = Matrix4x4.TRS(p + q * new Vector3(KF(r, -0.4f, 0.4f), s == 0 ? 0.55f : -0.55f, 0), q * Quaternion.Euler(0, 0, KF(r, -25f, 25f)), Vector3.one) });
                    // 틀: 위·아래·좌·우·가운데
                    KBar(sash, new Vector3(1.14f, 0.05f, 0.08f), p + q * new Vector3(0, 0.75f, 0), q); // 틀은 뚜껑 없는 막대 (메시 용량)
                    KBar(sash, new Vector3(1.14f, 0.07f, 0.14f), p + q * new Vector3(0, -0.76f, 0), q);
                    foreach (float x in new[] { -0.55f, 0f, 0.55f })
                        KBar(sash, new Vector3(0.05f, 1.5f, 0.08f), p + q * new Vector3(x, 0, 0), q);
                    if (r.NextDouble() < 0.35) KAcUnit(g, p + outN * 0.18f + Vector3.up * -1.2f + q * new Vector3(KF(r, -0.2f, 0.2f), 0, 0), Quaternion.LookRotation(outN, Vector3.up), r);
                }
            }
        }
        CombineInto(g, "UpperGlass", glass, M["glass"]);
        CombineInto(g, "UpperSash", sash, M["whitePaint"]);
        CombineInto(g, "UpperShards", shards, M["glass"]);
        KWindowVinyl(g, x0, z0, vinylWins);
    }

    struct KVinylWin { public int f, side; public Vector3 p, outN; }

    // 2~4층 창문 시트지 (2026-12-04): 층·면마다 가끔 세입자 한 집 — 상호를 창 한 칸에 한 글자씩 (학·원), 가끔 빠진 글자, 가끔 아래쪽에 전화번호.
    // 창 자리는 KUpperWindows가 이미 뽑은 값만 쓰고(깨진 창은 뺀다), 고르는 수는 건물 자리로 정한 따로 된 난수 (도시 난수 r은 그대로).
    // 재질이 없는 씬(컷씬·메인 메뉴는 이 재질을 불러오지 않는다)에서는 하지 않는다
    static void KWindowVinyl(Transform g, float x0, float z0, List<KVinylWin> wins)
    {
        if (wins.Count == 0 || !M.TryGetValue("windowVinyl", out var mat) || mat == null) return;
        var vr = KRandom(g.TransformPoint(new Vector3(x0, 0, z0)), 75);
        var q = new KQuads();
        const float cw = 128f / 1024f, ch = 128f / KVinylH;
        for (int f = 0; f < 3; f++)
            for (int side = 0; side < 4; side++)
            {
                var row = wins.FindAll(v => v.f == f && v.side == side);
                if (row.Count == 0 || vr.NextDouble() > 0.45) continue;
                // 밖에서 볼 때 왼쪽 → 오른쪽 차례로 (면마다 따라 재는 방향이 달라 그대로 두면 '장구당'처럼 거꾸로 읽힌다)
                var rightDir = Vector3.Cross(row[0].outN, Vector3.up);
                row.Sort((a, b) => Vector3.Dot(a.p, rightDir).CompareTo(Vector3.Dot(b.p, rightDir)));
                string word = KVinylWords[vr.Next(KVinylWords.Length)];
                bool yellow = vr.NextDouble() < 0.35;
                if (row.Count >= word.Length)
                {
                    int start = vr.Next(row.Count - word.Length + 1);
                    for (int k = 0; k < word.Length; k++)
                    {
                        if (vr.NextDouble() < 0.1) continue; // 떨어져 나간 글자
                        int c = KVinylSyl.IndexOf(word[k]);
                        var v = row[start + k];
                        var uv = new Rect((c % 8) * cw, ((yellow ? 3 : 1) + c / 8) * ch, cw, ch);
                        q.Add(v.p + v.outN * 0.025f + Vector3.up * 0.14f, v.outN, 0.8f, 0.8f, uv);
                    }
                }
                if (vr.NextDouble() < 0.5)
                {
                    var v = row[vr.Next(row.Count)];
                    q.Add(v.p + v.outN * 0.025f + Vector3.up * -0.48f, v.outN, 0.92f, 0.23f, new Rect(yellow ? 0.5f : 0f, 0f, 0.5f, ch));
                }
            }
        KQuadsPad24(q);
        KQuadsInto(g, "WindowVinyl", q, mat);
    }

    // 정점이 꼭 24개(사각형 6장)인 메시는 FixCoplanarFaces가 상자로 보고 2mm 줄일 수 있다: 쓰지 않는 정점 하나를 더한다 (MqMesh·PkBuf와 같은 방식)
    static void KQuadsPad24(KQuads q)
    {
        if (q.v.Count != 24) return;
        q.v.Add(q.v[0]); q.n.Add(q.n[0]); q.uv.Add(q.uv[0]);
    }

    // ---------- 옥상·홈통·계량기 ----------

    // 옥상: 난간(파라펫)과 갓돌, 물탱크(선 것·쓰러진 것), 옥탑방(가끔), 안테나, 배관
    static void KRooftop(Transform g, float X0, float Z0, float W, float D, float roofY, System.Random r)
    {
        var top = Group("Rooftop", g, new Vector3(X0 + W / 2f, roofY, Z0 + D / 2f));
        const float ph = 0.9f, pt = 0.2f;
        var par = new List<CombineInstance>();
        KPart(par, new Vector3(W, ph, pt), 2f, new Vector3(0, ph / 2f, -D / 2f + pt / 2f), Quaternion.identity);
        KPart(par, new Vector3(W, ph, pt), 2f, new Vector3(0, ph / 2f, D / 2f - pt / 2f), Quaternion.identity);
        KPart(par, new Vector3(pt, ph, D - pt * 2f), 2f, new Vector3(-W / 2f + pt / 2f, ph / 2f, 0), Quaternion.identity);
        KPart(par, new Vector3(pt, ph, D - pt * 2f), 2f, new Vector3(W / 2f - pt / 2f, ph / 2f, 0), Quaternion.identity);
        CombineInto(top, "Parapet", par, M["dirty"]);
        var cap = new List<CombineInstance>();
        KPart(cap, new Vector3(W + 0.06f, 0.06f, pt + 0.06f), 1f, new Vector3(0, ph + 0.03f, -D / 2f + pt / 2f), Quaternion.identity);
        KPart(cap, new Vector3(W + 0.06f, 0.06f, pt + 0.06f), 1f, new Vector3(0, ph + 0.03f, D / 2f - pt / 2f), Quaternion.identity);
        KPart(cap, new Vector3(pt + 0.06f, 0.06f, D - pt * 2f), 1f, new Vector3(-W / 2f + pt / 2f, ph + 0.03f, 0), Quaternion.identity);
        KPart(cap, new Vector3(pt + 0.06f, 0.06f, D - pt * 2f), 1f, new Vector3(W / 2f - pt / 2f, ph + 0.03f, 0), Quaternion.identity);
        CombineInto(top, "Coping", cap, M["floor"]);
        // 물탱크: 쇠 받침 위 노란(또는 파란) 통. 셋 중 하나는 쓰러져 굴렀다
        var tankPos = new Vector3(KF(r, -W / 2f + 1.5f, W / 2f - 1.5f), 0, KF(r, -D / 2f + 1.5f, D / 2f - 1.5f));
        var tankMat = r.NextDouble() < 0.5 ? M["blastStripe"] : M["paintBlue"];
        var legs = new List<CombineInstance>();
        bool toppled = r.NextDouble() < 0.33;
        foreach (float sx in new[] { -0.6f, 0.6f })
            foreach (float sz in new[] { -0.6f, 0.6f })
                KPart(legs, new Vector3(0.08f, 0.9f, 0.08f), 1f, tankPos + new Vector3(sx, 0.45f, sz), Quaternion.identity);
        KPart(legs, new Vector3(1.5f, 0.06f, 0.06f), 1f, tankPos + new Vector3(0, 0.9f, -0.6f), Quaternion.identity);
        KPart(legs, new Vector3(1.5f, 0.06f, 0.06f), 1f, tankPos + new Vector3(0, 0.9f, 0.6f), Quaternion.identity);
        CombineInto(top, "TankStand", legs, M["steelGrey"]);
        var tank = Group("Tank", top, toppled ? tankPos + new Vector3(KF(r, 1.2f, 1.8f), 0.85f, KF(r, -0.6f, 0.6f)) : tankPos + Vector3.up * 0.95f);
        if (toppled) tank.localRotation = Quaternion.Euler(KF(r, 80f, 95f), KF(r, 0, 360), 0);
        var tk = new List<CombineInstance>();
        KCylAt(tk, new Vector3(0, 0.8f, 0), 0.85f, 1.6f, Quaternion.identity);
        KCylAt(tk, new Vector3(0, 1.62f, 0), 0.6f, 0.08f, Quaternion.identity);
        KCylAt(tk, new Vector3(0, 1.7f, 0), 0.2f, 0.1f, Quaternion.identity);
        CombineInto(tank, "Shell", tk, tankMat);
        // 옥탑방 (셋 중 하나): 작은 방 + 문 + 창
        if (r.NextDouble() < 0.33 && W > 8f && D > 8f)
        {
            var room = Group("RoofRoom", top, new Vector3(-W / 2f + 2.2f, 0, D / 2f - 2.0f));
            Box("Walls", room, new Vector3(0, 1.2f, 0), new Vector3(3.2f, 2.4f, 2.6f), M["wall"], 2f);
            Box("Roof", room, new Vector3(0, 2.46f, 0), new Vector3(3.5f, 0.12f, 2.9f), M["metal"], 1.5f, false);
            Box("Door", room, new Vector3(0.6f, 1.0f, 1.31f), new Vector3(0.85f, 2.0f, 0.04f), M["metal"], 1f, false);
            Box("Win", room, new Vector3(-0.8f, 1.4f, 1.31f), new Vector3(0.9f, 0.8f, 0.04f), M["glass"], 1f, false);
        }
        // 안테나·배관·환기구
        var misc = new List<CombineInstance>();
        var ant = new Vector3(W / 2f - 1.0f, 0, -D / 2f + 1.0f);
        KRod(misc, ant, ant + new Vector3(0, 3.2f, 0), 0.02f);
        foreach (float ay in new[] { 2.4f, 2.8f, 3.1f })
            KPart(misc, new Vector3(0.02f, 0.02f, 1.1f - (ay - 2.4f) * 0.8f), 1f, ant + new Vector3(0, ay, 0), Quaternion.identity);
        var vent = new Vector3(KF(r, -W / 2f + 1f, W / 2f - 1f), 0, KF(r, -D / 2f + 1f, 0));
        KCylAt(misc, vent + new Vector3(0, 0.5f, 0), 0.18f, 1.0f, Quaternion.identity);
        KSphereAt(misc, vent + new Vector3(0, 1.05f, 0), 0.26f);
        KRod(misc, new Vector3(-W / 2f + 0.4f, 0.15f, -D / 2f + 0.5f), new Vector3(W / 2f - 0.4f, 0.15f, -D / 2f + 0.5f), 0.05f);
        CombineInto(top, "Misc", misc, M["steelGrey"]);
    }

    // 빗물 홈통: 바깥 면 side의 along 자리에서 roofY부터 바닥까지 (브래킷 셋, 아래 굽은 끝)
    static void KDownpipe(Transform g, int side, float along, float X0, float Z0, float W, float D, float roofY)
    {
        var outN = KSideOut(side);
        var top = FacePoint(side, along, roofY, X0, Z0, W, D) + outN * 0.09f;
        var bottom = FacePoint(side, along, 0.3f, X0, Z0, W, D) + outN * 0.09f;
        var parts = new List<CombineInstance>();
        KRod(parts, top, bottom, 0.05f);
        KRod(parts, bottom, bottom + outN * 0.35f + Vector3.down * 0.25f, 0.05f);
        for (int i = 0; i < 3; i++)
            KPart(parts, new Vector3(0.14f, 0.06f, 0.1f), 1f, Vector3.Lerp(top, bottom, (i + 0.5f) / 3f) - outN * 0.04f, Quaternion.Euler(0, side < 2 ? 0 : 90, 0));
        CombineInto(g, "Downpipe", parts, M["steelGrey"]);
    }

    // 계량기함: 문 옆 벽에 붙은 작은 회색 상자 (창 하나)
    static void KMeterBox(Transform wall, float c, float outSign, float t)
    {
        var g = Group("MeterBox", wall, new Vector3(c, 1.5f, outSign * (t / 2f + 0.07f)));
        Box("Box", g, Vector3.zero, new Vector3(0.36f, 0.5f, 0.14f), M["acUnit"], 1f, false);
        Box("Window", g, new Vector3(0, 0.06f, outSign * 0.072f), new Vector3(0.16f, 0.12f, 0.004f), M["glass"], 1f, false);
    }

    // 현수막: 두 점 사이에 걸린 천 (줄로 묶임), 바람에 살짝 기움. a·b = 천의 양 끝 (부모 로컬, 높이 포함), outN = 글자가 보이는 쪽
    static void KBanner(Transform parent, Vector3 a, Vector3 b, Vector3 outN, int index, System.Random r)
    {
        var mid = (a + b) / 2f;
        float len = (b - a).magnitude;
        var dir = Vector3.Cross(outN, Vector3.up).normalized; // 로컬 +x 방향: 쿼드의 -z가 outN을 본다
        var g = Group("Banner", parent, mid, Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg);
        g.localRotation *= Quaternion.Euler(0, 0, KF(r, -3f, 3f));
        float h = len * 0.1875f;
        var cloth = Prim(PrimitiveType.Quad, "Cloth", g, Vector3.zero, new Vector3(len, h, 1f), M["banner" + index]);
        var mr = cloth.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        var back = Prim(PrimitiveType.Quad, "ClothBack", g, new Vector3(0, 0, 0.004f), new Vector3(len, h, 1f), M["banner" + index], new Vector3(0, 180f, 0));
        back.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var ropes = new List<CombineInstance>();
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sy in new[] { -1f, 1f })
                KRod(ropes, new Vector3(sx * len / 2f, sy * h / 2f, 0), new Vector3(sx * (len / 2f + 0.35f), sy * h / 2f + 0.1f, 0), 0.008f);
        CombineInto(g, "Ropes", ropes, M["cloth"]);
    }
}
