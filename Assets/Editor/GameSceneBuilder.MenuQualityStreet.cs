using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 메인 화면 품질 3단계(거리 소품을 이미 있는 Tripo 모델로)와 4단계(건물을 한국 상가 키트로). 뼈대와 규칙은 GameSceneBuilder.MenuQuality.cs.
// 이 파일의 것: 묶음 Mq_Buildings (Street 아래, 거리 좌표), 재질 열쇠 mqS*, 재질 파일 M_MenuSignLit_*,
// 예전 물체 WreckedCar 셋·Rubble 둘(Chunk)·Barrier 셋·FireBarrel·LampPost 둘·DeadTree 둘·Building 열넷 (모두 Street 바로 아래).
// 함께 쓰는 훅(TripoCar·TripoDrum·TripoCityRound1 등)의 조건은 고치지 않는다: TripoSwap·TcBoxSwap·TripoCarColliders를 여기서 바로 부른다.
// 난수: 예전 코드가 seed 5를 다 뽑은 뒤에 돈다 (자리 그대로). 키트는 자리에서 뽑는 KRandom을 쓰고, 전역 난수는 Pick 한 번뿐이다 (단계 난수)
public static partial class GameSceneBuilder
{
    // 열쇠, 재질 파일 이름(확장자 없이, Assets/Materials/Game), 파일이 없을 때 대신 읽는 M 열쇠 (null = 그 부분을 건너뛴다).
    // 글자가 빛나는 간판 다섯(KGlowingSigns)의 메뉴 전용 사본: 함께 쓰는 M_SignLit_*의 _EMISSION이 꺼져 있어도 메뉴에서는 켜져 보이게
    static readonly string[] kMqMatsStreet =
    {
        "mqSSignLit1", "M_MenuSignLit_1", null,
        "mqSSignLit3", "M_MenuSignLit_3", null,
        "mqSSignLit4", "M_MenuSignLit_4", null,
        "mqSSignLit10", "M_MenuSignLit_10", null,
        "mqSSignLit13", "M_MenuSignLit_13", null,
    };

    const int MqSBuildingBudget = 26000;      // Mq_Buildings 삼각형 한도 (architecture.md 10장)
    const bool MqSKitAllBuildings = false;    // 참이면 화면에 들지 않는 건물(서쪽 0~4, 동쪽 7)도 키트로 바꾼다 (보이지 않는 곳에 삼각형만 쓴다)
    const float MqSTreeMinHeight = 4.6f;      // 죽은 나무 모델의 최소 높이 (도시 가로수 4.2~5.6 m. 예전 원기둥 나무는 3.2~4 m)

    // 준비 메뉴: 빛나는 간판 다섯의 메뉴 전용 재질 (도시 간판 그림 sign_N.png를 읽기만 한다. 함께 쓰는 M_SignLit_*는 불러오지도 고치지도 않는다)
    static void MqPrepStreet(List<Material> made)
    {
        foreach (int i in KGlowingSigns)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CityGenDir}/sign_{i}.png");
            if (tex == null)
            {
                Debug.LogWarning($"[GameSceneBuilder] 메인 메뉴 품질 에셋(거리): 간판 그림이 없어 M_MenuSignLit_{i}를 만들지 않는다 ({CityGenDir}/sign_{i}.png, 도시 씬을 먼저)");
                continue;
            }
            var m = LoadOrCreate("M_MenuSignLit_" + i, Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.SetFloat("_Metallic", 0f);
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", new Color(1.1f, 1.05f, 0.95f)); // 도시 간판과 같은 값 (KoreaShopMaterials)
            m.EnableKeyword("_EMISSION");
            // RealtimeEmissive: URP가 재질을 불러올 때 _EMISSION을 끄지 않는다 (표시가 0이면 끈다, KGlowingSignGi 설명)
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            made.Add(m);
        }
    }

    // ================= 3단계: 거리 소품 =================

    // 차·잔해·서 있는 방호벽·드럼통·가로등·죽은 나무의 겉모습을 Tripo 모델로 (자리·콜라이더·빛·불꽃은 그대로).
    // 모델이나 재질이 하나라도 없으면 그 소품은 예전 모습 그대로 둔다 (MqTripoReady: 씬 생성이 재질 파일을 새로 만들지 않게)
    static void MqStage3Props(MqCtx c)
    {
        if (!kTripoMenu || c.street == null) return; // 메뉴 전용 표시 (뼈대가 단계가 도는 동안만 켠다. kTripoCity는 쓰지 않는다)
        MqNote(MqStreetProps(c.street, true, null));
    }

    // 3단계의 본체: street 바로 아래의 차·잔해·서 있는 방호벽·드럼통·가로등·죽은 나무를 Tripo 모델로 바꾸고 요약 한 줄을 돌려준다.
    // 메인 메뉴(MqStage3Props)와 컷씬 거리(GameSceneBuilder.TripoCutsceneStreet.cs, 2026-12-11)가 같이 쓴다. 난수는 하나도 뽑지 않는다.
    // carColliders: 참이면 차 콜라이더를 모델 상자 하나로 바꾸고 바닥 부품을 붙인다 (메뉴. TripoCarColliders). 거짓이면 차 콜라이더는 그대로 두고 부르는 쪽이 따로 한다 (컷씬)
    // burntExtra: 그을음 자국(Scorch)이 없어도 불탄 차로 볼 차 (컷씬: 불빛이 붙은 차). null이면 Scorch만 본다 (메뉴)
    static string MqStreetProps(Transform street, bool carColliders, System.Func<Transform, bool> burntExtra)
    {
        var ready = new Dictionary<string, bool>();
        bool Ready(string id)
        {
            if (!ready.TryGetValue(id, out bool ok)) ready[id] = ok = MqTripoReady(id);
            return ok;
        }
        int cars = 0, chunks = 0, chunksLeft = 0, barriers = 0, drums = 0, lamps = 0, trees = 0;

        // 차: 몸체(Body)를 Tripo 차로. TripoCar와 같은 값 (Tripo.cs:130. 그 함수는 kTripoCity·kTripoApt일 때만 돈다)
        foreach (var car in MqSKids(street, "WreckedCar"))
        {
            var body = car.Find("Body");
            if (body == null || body.Find("Tripo_wrecked_sedan_01") != null || body.Find("Tripo_wrecked_sedan_flipped_01") != null) continue;
            bool flipped = Vector3.Dot(body.up, Vector3.up) < 0f;   // 뒤집힌 차는 몸체째 Z 180°
            bool burnt = car.Find("Scorch") != null || (burntExtra != null && burntExtra(car)); // 불탄 차만 바닥 그을음 자국이 있다 (Streets.cs:163)
            string id = flipped ? "wrecked_sedan_flipped_01" : "wrecked_sedan_01";
            string matId = burnt ? id + "_burnt" : null;
            if (!Ready(matId ?? id)) continue;
            var h = TripoSwap(body, id, null, TripoFit.Length, flipped ? TripoAlign.Top : TripoAlign.Bottom, flipped ? 3.49f : 3.5f, matId);
            if (h == null) continue;
            if (h.transform.childCount > 0)
            {
                // 가운데는 몸체 원점(차 가운데)에 (열린 문·거울이 예전 겉모습 상자를 한쪽으로 늘려 놓았다)
                var model = h.transform.GetChild(0);
                var mb = TripoLocalBounds(h.transform, model.GetComponentsInChildren<MeshRenderer>());
                model.localPosition -= new Vector3(mb.center.x, 0f, mb.center.z);
            }
            cars++;
        }
        // 차 콜라이더를 모델 상자 하나로, 똑바로 선 차에는 바닥 부품과 기름 자국 (도시와 같다)
        if (cars > 0 && carColliders) TripoCarColliders(street);

        // 잔해 덩어리: 예전 재질로 모델을 고른다 (TcRubbleId의 규칙, M을 TryGetValue로 읽는다)
        foreach (var pile in MqSKids(street, "Rubble"))
            foreach (var t in MqSKids(pile, "Chunk"))
            {
                var r = t.GetComponent<MeshRenderer>();
                var mf = t.GetComponent<MeshFilter>();
                if (r == null || mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount != 24 || (t.lossyScale - Vector3.one).sqrMagnitude > 1e-4f) continue;
                var size = mf.sharedMesh.bounds.size;
                string id = MqSRubbleId(t, r.sharedMaterial, size);
                if (id != null && Ready(id) && TcBoxSwap(t, r, id, size) != null) chunks++;
                else chunksLeft++;
            }

        // 방호벽: 서 있는 것만 (쓰러진 것은 도시처럼 상자 그대로: 모델을 상자 축에 맞추면 땅에 반쯤 묻힌다, TripoCity2.cs:65)
        foreach (var t in MqSKids(street, "Barrier"))
        {
            var r = t.GetComponent<MeshRenderer>();
            var mf = t.GetComponent<MeshFilter>();
            if (r == null || mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount != 24) continue;
            if (Vector3.Dot(t.up, Vector3.up) <= 0.9f || !Ready("city_barrier_01")) continue;
            if (TcBoxSwap(t, r, "city_barrier_01", mf.sharedMesh.bounds.size) != null) barriers++;
        }

        // 불 드럼통 (불꽃·빛은 그대로)
        foreach (var fb in MqSKids(street, "FireBarrel"))
        {
            var barrel = fb.Find("Barrel");
            if (barrel == null || barrel.GetComponent<MeshRenderer>() == null || !Ready("steel_drum_01")) continue;
            if (TripoSwap(barrel, "steel_drum_01", null, TripoFit.Height, TripoAlign.Bottom) != null) drums++;
        }

        // 가로등: 기둥·등 머리만 (같은 치수·원점의 판이라 배율 1. 빛 판 Glow/Dark·점광·콜라이더는 그대로, City.cs:869)
        foreach (var lp in MqSKids(street, "LampPost"))
        {
            var pole = lp.Find("Pole");
            if (pole == null || pole.Find("Post") == null || pole.Find("Post").GetComponent<MeshRenderer>() == null || !Ready("lamp_post_01")) continue;
            if (TripoSwap(pole, "lamp_post_01", new[] { "Post", "Head" }, TripoFit.Height, TripoAlign.None, 1f) != null) lamps++;
        }

        // 죽은 나무: 줄기·가지를 통째로 (밑동을 예전 줄기 자리에. 줄기 콜라이더는 그대로)
        foreach (var tree in MqSKids(street, "DeadTree"))
        {
            if (tree.Find("Trunk") == null || tree.Find("Tripo_dead_tree_01") != null || !Ready("dead_tree_01")) continue;
            var h = TripoSwap(tree, "dead_tree_01", null, TripoFit.Height, TripoAlign.BottomTrunk);
            if (h == null) continue;
            MqSTreeHeight(h.transform, MqSTreeMinHeight);
            trees++;
        }

        return $"거리 소품 Tripo: 차 {cars}, 잔해 {chunks}{(chunksLeft > 0 ? $"(상자 그대로 {chunksLeft})" : "")}, 방호벽 {barriers}, 드럼통 {drums}, 가로등 {lamps}, 나무 {trees}";
    }

    // parent 바로 아래에서 이름이 꼭 같은 물체 (다른 단계가 Mq_ 묶음 아래에 같은 이름을 써도 걸리지 않는다)
    static List<Transform> MqSKids(Transform parent, string name)
    {
        var list = new List<Transform>();
        for (int i = 0; i < parent.childCount; i++)
            if (parent.GetChild(i).name == name) list.Add(parent.GetChild(i));
        return list;
    }

    // 잔해 상자에 놓을 모델 (TcRubbleId와 같은 규칙. 메뉴에서는 M["aptWall"] 등이 없을 수 있어 MqMat으로 읽는다). 잔해 재질이 아니면 null
    static string MqSRubbleId(Transform t, Material mat, Vector3 size)
    {
        if (mat == null) return null;
        int h = Mathf.Abs(Mathf.RoundToInt(t.position.x * 7.31f) * 31 + Mathf.RoundToInt(t.position.z * 5.17f) * 17 + Mathf.RoundToInt(t.position.y * 3.3f)) % 2;
        float flat = size.y / Mathf.Max(1e-3f, Mathf.Min(size.x, size.z));
        if (mat == MqMat("brick")) return "city_rubble_brick_01";
        if (mat == MqMat("asphalt")) return "city_rubble_asphalt_01";
        if (mat == MqMat("cracked")) return flat < 0.35f ? "city_rubble_slab_01" : "city_rubble_concrete_01";
        if (mat == MqMat("aptWall")) return flat < 0.3f ? "city_rubble_slab_01" : "city_rubble_wall_01";
        if (mat == MqMat("dirty")) return flat < 0.3f ? "city_rubble_slab_01" : h == 0 ? "city_rubble_wall_01" : "city_rubble_concrete_01";
        return null;
    }

    // 나무 모델이 minH보다 낮으면 그 높이까지 키운다 (밑동 자리와 바닥 높이는 그대로)
    static void MqSTreeHeight(Transform holder, float minH)
    {
        if (holder.childCount == 0) return;
        var model = holder.GetChild(0);
        var lod0 = model.Find("LOD0_q3");
        var rs = (lod0 != null ? lod0 : model).GetComponentsInChildren<MeshRenderer>();
        var b = TripoLocalBounds(holder, rs);
        if (b.size.y >= minH || b.size.y < 0.1f) return;
        model.localScale *= minH / b.size.y;
        var nb = TripoLocalBounds(holder, rs);
        var foot = TripoBaseCenter(holder, rs);
        model.localPosition += new Vector3(-foot.x, b.min.y - nb.min.y, -foot.z);
        var lg = model.GetComponent<LODGroup>();
        if (lg != null) lg.RecalculateBounds();
    }

    // ================= 4단계: 건물 =================

    // 화면에 드는 건물을 한국 상가 키트(CsKoreaBuilding)로 다시 짓는다: 자리·크기·덩어리 재질은 예전 값 그대로 (MqOldBuildings).
    // 26~52 m 밖 안개 속이라 가볍게: 길 쪽 면의 창·간판·실외기만 남기고, 보이는 높이 위의 것과 보이지 않는 옥상은 지운다. 간판 빛·콜라이더는 지운다
    static void MqStage4Buildings(MqCtx c)
    {
        var olds = MqOldBuildings(c.street);
        if (olds.Count == 0) { MqNote("건물: 예전 건물(Building/Mass)을 찾지 못해 그대로 둔다"); return; }
        string lack = MqSKitLack();
        if (lack.Length > 0) { MqNote("건물: 상가 키트 재질이 M에 없어 예전 상자 그대로 (" + lack + ")"); return; }

        var grp = MqGroup(c.street, "Buildings");
        var litOf = new Dictionary<Material, int>(); // 켜진 간판 재질 → 상호 번호
        for (int i = 0; i < KShops.Length; i++)
        {
            var lm = MqMat("signLit" + i);
            if (lm != null) litOf[lm] = i;
        }
        var built = new List<Transform>();
        var litUsed = new SortedSet<int>();
        var litOff = new SortedSet<int>();
        int kept = 0, lights = 0, cols = 0, menuLit = 0;
        for (int i = 0; i < olds.Count; i++)
        {
            var b = olds[i];
            if (!MqSKitAllBuildings && !MqSFaceSeen(b)) { kept++; continue; }
            int n0 = grp.childCount;
            Transform g;
            try
            {
                CsKoreaBuilding(grp, b.side, b.x0, b.z0, b.w, b.d, b.h);
                g = grp.GetChild(grp.childCount - 1);
            }
            catch (System.Exception e)
            {
                // 짓다 만 것은 지우고 예전 상자를 남긴다
                while (grp.childCount > n0) Object.DestroyImmediate(grp.GetChild(grp.childCount - 1).gameObject);
                MqNote($"건물 {i}: 키트로 짓다 멈춰 예전 상자 그대로 ({e.GetType().Name}: {e.Message})");
                kept++;
                continue;
            }
            g.name = "ShopBuilding";
            Object.DestroyImmediate(b.group.gameObject);
            var mass = g.Find("Mass");
            if (mass != null && b.mat != null) mass.GetComponent<MeshRenderer>().sharedMaterial = b.mat; // 덩어리 색은 예전 그대로 (키트는 단계 난수로 다시 골랐다)
            lights += MqStripLights(g);
            cols += MqStripColliders(g);
            MqSTrim(g, b, i);
            // 간판 얼굴: 서쪽(화면 왼쪽 끝, 67 m 밖)은 꺼진 재질로, 동쪽의 빛나는 다섯은 메뉴 전용 재질로
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name != "Face" || r.sharedMaterial == null || !litOf.TryGetValue(r.sharedMaterial, out int shop)) continue;
                if (b.side < 0f)
                {
                    var off = MqMat("sign" + shop);
                    if (off != null) r.sharedMaterial = off;
                    continue;
                }
                litUsed.Add(shop);
                if (System.Array.IndexOf(KGlowingSigns, shop) < 0) continue; // 나머지 번호는 원래 글자가 빛나지 않는다
                var own = MqHas("mqSSignLit" + shop) ? MqMat("mqSSignLit" + shop) : null;
                if (own != null) { r.sharedMaterial = own; menuLit++; }
                else if (!r.sharedMaterial.IsKeywordEnabled("_EMISSION")) litOff.Add(shop);
            }
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name != "Mass" && r.name != "Parapet") r.shadowCastingMode = ShadowCastingMode.Off; // 멀리 있는 잔 부품은 그림자를 드리우지 않는다 (메뉴 창이 열리면 씬을 두 번 그린다)
            MqSDropEmpty(g);
            built.Add(g);
        }

        // 한도를 넘으면 먼 건물부터 잔 부품을 덜어 낸다 (실외기 → 옥상 → 창틀)
        int fake = 0, tris = MqTris(grp, ref fake);
        string shed = "";
        foreach (string name in new[] { "AcUnit", "Rooftop", "UpperSash" })
        {
            if (tris <= MqSBuildingBudget) break;
            for (int k = built.Count - 1; k >= 0 && tris > MqSBuildingBudget; k--)
            {
                bool any = false;
                foreach (var t in MqSKids(built[k], name)) { Object.DestroyImmediate(t.gameObject); any = true; }
                if (!any) continue;
                fake = 0;
                tris = MqTris(grp, ref fake);
                shed += (shed.Length > 0 ? ", " : "") + name + "@" + k;
            }
        }

        string lit = litUsed.Count == 0 ? "없음" : string.Join("·", litUsed);
        MqNote($"건물: 상가 키트 {built.Count}채 (예전 상자 그대로 {kept}채: 화면에 들지 않음), 삼각형 {tris}/{MqSBuildingBudget}, 지운 간판 빛 {lights}·콜라이더 {cols}, 동쪽 켜진 간판 상호 번호 {lit} (메뉴 전용 재질 {menuLit}곳)"
            + (shed.Length > 0 ? ", 한도 때문에 덜어 냄: " + shed : "")
            + (litOff.Count > 0 ? $" — 빛나야 할 간판 M_SignLit_{string.Join("/", litOff)}에 _EMISSION이 꺼져 있다: 준비 메뉴(M_MenuSignLit_*)를 돌리거나 그 재질을 손봐야 켜져 보인다" : ""));
    }

    // 키트가 M에서 곧바로 읽는 열쇠 가운데 없는 것 (없으면 KeyNotFound로 멈춘다: 먼저 본다). 다 있으면 빈 글
    static string MqSKitLack()
    {
        var keys = new List<string> { "wall", "brick", "cracked", "glass", "whitePaint", "acUnit", "grate", "steelGrey", "frameDark", "tileStone", "shopGlass", "shutter",
            "awningRed", "awningGreen", "tire", "soot", "dirty", "floor", "blastStripe", "paintBlue", "metal" };
        for (int i = 0; i < KTraderShop; i++) { keys.Add("sign" + i); keys.Add("signLit" + i); }
        for (int i = 0; i < KSideSigns.Length; i++) keys.Add("sideSign" + i);
        var lost = new List<string>();
        foreach (string k in keys) if (MqMat(k) == null) lost.Add(k);
        return lost.Count > 8 ? string.Join(", ", lost.GetRange(0, 8)) + $" 외 {lost.Count - 8}" : string.Join(", ", lost);
    }

    // 길 쪽 면이 화면에 드는가 (architecture.md 5장: 동쪽 면은 월드 z 17.3부터, 서쪽 면은 z 67부터. 카메라 흔들림 몫으로 조금 넉넉히)
    static bool MqSFaceSeen(MqBld b)
    {
        float zEnd = b.z0 + b.d + 6f; // 월드 z
        return b.side > 0f ? zEnd > 16f : zEnd > 64f;
    }

    // 그 건물에서 화면에 드는 가장 높은 곳 (건물 묶음 기준 높이). 입구 아치가 위를 가린다: 월드 z → 보이는 높이 (view_table.txt, 길 쪽 면 x = 13)
    static float MqSSeenTop(MqBld b)
    {
        float[] zs = { 20f, 30f, 40f, 50f, 60f, 70f, 80f, 90f };
        float[] hs = { 5.9f, 12.4f, 17f, 21f, 24.3f, 27.2f, 30.6f, 34.2f };
        float z = b.z0 + b.d + 6f, h = hs[hs.Length - 1];
        if (z <= zs[0]) h = hs[0];
        else
            for (int i = 1; i < zs.Length; i++)
                if (z <= zs[i]) { h = Mathf.Lerp(hs[i - 1], hs[i], (z - zs[i - 1]) / (zs[i] - zs[i - 1])); break; }
        return h + 1.5f - 0.15f; // 흔들림 몫 1.5 m, 묶음은 인도 높이(0.15)에 있다
    }

    // 키트 건물 하나를 가볍게: 길 쪽 면 밖의 창·간판·실외기, 보이는 높이 위의 것, 보이지 않는 옥상을 지운다
    static void MqSTrim(Transform g, MqBld b, int index)
    {
        float roadX = b.side > 0f ? b.x0 : b.x0 + b.w;
        float top = MqSSeenTop(b);
        foreach (string name in new[] { "UpperGlass", "UpperSash", "UpperShards" })
        {
            var t = g.Find(name);
            if (t != null) MqSCullMesh(t, $"s_b{index}_{name}", p => Mathf.Abs(p.x - roadX) < 0.45f && p.y < top);
        }
        var gone = new List<GameObject>();
        for (int i = 0; i < g.childCount; i++)
        {
            var t = g.GetChild(i);
            var p = t.localPosition;
            float off = Mathf.Abs(p.x - roadX);
            if (t.name == "AcUnit" && (off > 0.5f || p.y - 0.3f > top)) gone.Add(t.gameObject);
            else if ((t.name == "Sign" || t.name == "Ghost") && (off > 1.5f || p.y - 0.5f > top)) gone.Add(t.gameObject); // 남쪽 면 간판은 옆 건물에 가려 1 m도 안 보인다
            else if (t.name == "SideSign" && (off > 1.5f || p.y - 0.8f > top)) gone.Add(t.gameObject);
            else if (t.name == "Rooftop" && p.y > top) gone.Add(t.gameObject);
        }
        foreach (var go in gone) Object.DestroyImmediate(go);
    }

    // 합친 메시에서 keep(꼭짓점, 물체 기준 좌표)이 세 꼭짓점 모두 참인 삼각형만 남긴 새 메시로 바꾼다 (MenuMeshes.asset에 넣는다. 예전 메시는 끝에 묶음에서 빠진다).
    // 남는 것이 없으면 물체를 지운다. 남은 삼각형 수를 돌려준다
    static int MqSCullMesh(Transform obj, string key, System.Func<Vector3, bool> keep)
    {
        var mf = obj.GetComponent<MeshFilter>();
        var mesh = mf != null ? mf.sharedMesh : null;
        if (mesh == null) return 0;
        var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var t = mesh.triangles;
        var ok = new bool[v.Length];
        for (int i = 0; i < v.Length; i++) ok[i] = keep(v[i]);
        var map = new int[v.Length];
        for (int i = 0; i < map.Length; i++) map[i] = -1;
        var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var nt = new List<int>();
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            if (!ok[t[i]] || !ok[t[i + 1]] || !ok[t[i + 2]]) continue;
            for (int k = 0; k < 3; k++)
            {
                int s = t[i + k];
                if (map[s] < 0)
                {
                    map[s] = nv.Count;
                    nv.Add(v[s]);
                    nn.Add(s < n.Length ? n[s] : Vector3.up);
                    nuv.Add(s < uv.Length ? uv[s] : Vector2.zero);
                }
                nt.Add(map[s]);
            }
        }
        if (nt.Count == 0) { Object.DestroyImmediate(obj.gameObject); return 0; }
        if (nt.Count == t.Length) return nt.Count / 3;
        mf.sharedMesh = MqMesh(key, nv, nn, nuv, nt);
        return nt.Count / 3;
    }

    // 콜라이더·빛을 지우고 남은 빈 물체(ShardGuard, WindowGuard 등)를 지운다
    static void MqSDropEmpty(Transform g)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            var gone = new List<GameObject>();
            foreach (var t in g.GetComponentsInChildren<Transform>(true))
                if (t != g && t.childCount == 0 && t.GetComponents<Component>().Length == 1) gone.Add(t.gameObject);
            if (gone.Count == 0) break;
            foreach (var go in gone) Object.DestroyImmediate(go);
        }
    }
}
