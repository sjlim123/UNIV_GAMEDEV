using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 인트로 컷씬 3번 장면 '방공호로'의 거리·현관 소품을 도시·메인 메뉴가 이미 쓰는 Tripo 모델로 (2026-12-11, 계획 Docs/맵모델링_미리보기/26_컷씬_장소/계획.md의 2차 '재사용', 새 모델·크레딧 없음).
// 임성진이 "1번 2번 까지 쭉 작업하세요"라고 맡겨 진행했다 (2번 = 컷씬 거리 소품 재사용).
// 방식: 컷씬 씬을 다 지은 뒤(BuildCutsceneScene 끝, FixCoplanarFaces 다음) CsStreetModels가 이름으로 찾아 겉모습만 바꾼다.
//  - 함께 쓰는 빌더(WreckedCar·RubblePile·LampPost·DeadTree·StreetTree·BuildBusStop·BuildHydrant·KAcUnit·KRooftop·BuildApartment·BuildMenuTunnel)는 고치지 않는다.
//    kTripoCity·kTripoApt도 켜지 않는다: 도시·메인 메뉴·102동 결과는 그대로다.
//  - 난수를 하나도 뽑지 않는다 (씬이 다 지어진 뒤라 거리 배치·건물 수·간판 자리는 예전과 같다).
//  - 콜라이더는 모두 그대로 둔다: 렌더러·메시만 지운다 (TripoSwap). 잔해 콜라이더 이름 Chunk(CutsceneActor.IsDebris)와 로비 바닥·층계참·계단 콜라이더가 그대로라
//    발 높이 레이(GroundBelow·ProbeGround) 결과가 같다. 차 콜라이더도 그대로 (메뉴처럼 모델 상자로 바꾸지 않는다), 바닥 부품·기름 자국만 붙인다.
//  - 빛(가로등·경광등·로비 형광등 빛·터널 작업등 빛·불빛)은 이름·자리 그대로. 모델은 보이는 것만이다. 실행 중 움직이는 collapseBlock·beaconHead는 건드리지 않는다.
//  - 재질은 불러 쓰기만 한다 (kKeepMaterials, try/finally). 모델이나 재질이 없으면 그 소품은 예전 모습 그대로.
// 바꾸는 것: 차 넷·잔해·서 있는 방호벽·가로등·죽은 나무 (메인 메뉴와 같은 MqStreetProps), 가로수·불탄 밑동, 버스 정류장(+쓰레기통), 소화전,
// 상가·101동 실외기, 상가·101동 옥상 물탱크, 터널 작업등(갓 달린 천장 전등), 101동 로비 천장 형광등. 방폭문·터널 바닥·전봇대·경광등은 3차.
// 검토 뒤 (같은 날): 로비 형광등 반사판을 빛나게, 광장 죽은 나무를 방공호 입구 옆으로, 뒤집힌 차 둘을 터널 카메라 쪽으로 12° 기울임 (CsSFixups).
public static partial class GameSceneBuilder
{
    // 거리 묶음(d.street)의 소품을 바꾼다. 요약 한 줄을 돌려준다
    static string CsStreetModels(Transform street)
    {
        if (street == null) return "거리 없음";
        bool keepWas = kKeepMaterials;
        kKeepMaterials = true; // 있는 재질에 값을 쓰지 않는다 (함께 쓰는 M_TR_* 재질 파일은 그대로)
        var log = new List<string>();
        var notes0 = kMqNotes.Count;
        try
        {
            // 1) 메인 메뉴와 같은 패스: 차·잔해·서 있는 방호벽·가로등·죽은 나무. 불빛(FireLight)이 붙은 차는 불탄 차 재질로
            var fires = new List<Vector3>();
            foreach (Transform c in street) if (c.name == "FireLight") fires.Add(c.position);
            System.Func<Transform, bool> burning = car =>
            {
                foreach (var f in fires)
                    if (new Vector2(f.x - car.position.x, f.z - car.position.z).sqrMagnitude < 1.5f * 1.5f) return true;
                return false;
            };
            log.Add(MqStreetProps(street, false, burning));
            log.Add("차 바닥 부품 " + CsSCarUndersides(street));
            log.Add(CsSStreetTrees(street));
            log.Add(CsSBusStopHydrant(street));
            log.Add(CsSAcUnits(street));
            log.Add(CsSTanks(street));
            log.Add(CsSTunnelLamp(street));
            log.Add(CsSLobbyLamp(street));
            log.Add(CsSFixups(street));
        }
        finally
        {
            kKeepMaterials = keepWas;
        }
        // 모델이 없어 건너뛴 것 (MqTripoReady가 적은 말)
        if (kMqNotes.Count > notes0)
        {
            log.Add(string.Join(" / ", kMqNotes.GetRange(notes0, kMqNotes.Count - notes0)));
            kMqNotes.RemoveRange(notes0, kMqNotes.Count - notes0);
        }
        return string.Join(" | ", log);
    }

    // 똑바로 선 Tripo 차 밑에 바닥 부품과 기름 자국 (TripoCarColliders의 뒷부분만. 콜라이더는 바꾸지 않는다)
    static int CsSCarUndersides(Transform street)
    {
        int n = 0;
        foreach (var holder in street.GetComponentsInChildren<Transform>(true))
        {
            if (holder.name != "Tripo_wrecked_sedan_01") continue;
            var car = holder.parent != null ? holder.parent.parent : null; // 받침 → Body → WreckedCar
            if (car == null || car.name != "WreckedCar" || holder.Find("Under") != null) continue;
            var rs = holder.GetComponentsInChildren<MeshRenderer>();
            if (rs.Length == 0) continue;
            TripoCarUnderside(car, holder, rs[0].sharedMaterial != null && rs[0].sharedMaterial.name.Contains("burnt"));
            n++;
        }
        return n;
    }

    // 가로수: 부러지지 않은 나무는 품질별 죽은 나무, 부러진 밑동은 불탄 밑동 (StreetTree 끝의 도시 규칙 그대로. 격자 덮개·흙·캡슐 콜라이더는 그대로)
    static string CsSStreetTrees(Transform street)
    {
        int trees = 0, stumps = 0;
        foreach (var g in MqSKids(street, "StreetTree"))
        {
            var trunk = g.Find("Trunk");
            var mf = trunk != null ? trunk.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null || g.Find("Tripo_dead_tree_01") != null || g.Find("Tripo_city_stump_01") != null) continue;
            bool stump = mf.sharedMesh.name.StartsWith("trunk_s", System.StringComparison.Ordinal); // 줄기 메시 이름 trunk_s.. = 부러진 밑동 (KLathe 열쇠)
            if (!stump)
            {
                if (MqTripoReady("dead_tree_01") && TripoSwap(g, "dead_tree_01", new[] { "Trunk" }, TripoFit.Height, TripoAlign.BottomTrunk) != null) trees++;
            }
            else
            {
                float h = mf.sharedMesh.bounds.max.y; // 밑동 높이 (줄기 메시 꼭대기)
                if (MqTripoReady("city_stump_01") && TripoSwap(g, "city_stump_01", new[] { "Trunk" }, TripoFit.Height, TripoAlign.BottomTrunk, Mathf.Min(h, 1.9f)) != null) stumps++;
            }
        }
        return $"가로수 {trees}·밑동 {stumps}";
    }

    // 버스 정류장 (틀·벤치·뒤 유리, 쓰레기통 둘)과 소화전 몸통. 도시와 같은 값 (BuildBusStop·BuildHydrant 끝, TripoCityRound2의 쓰레기통)
    static string CsSBusStopHydrant(Transform street)
    {
        int stops = 0, bins = 0, hydrants = 0;
        foreach (var g in MqSKids(street, "BusStop"))
        {
            if (g.Find("Tripo_bus_stop_01") == null && MqTripoReady("bus_stop_01")
                && TripoSwap(g, "bus_stop_01", new[] { "Frame", "BackGlass", "Shards" }, TripoFit.Width, TripoAlign.Bottom) != null) stops++;
            var binGroup = g.Find("Bins");
            if (binGroup == null) continue;
            var blueMat = MqMat("paintBlue");
            foreach (Transform t in binGroup)
            {
                if (t.name != "BinA" && t.name != "BinB") continue;
                var r = t.GetComponent<MeshRenderer>();
                var mf = t.GetComponent<MeshFilter>();
                if (r == null || mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount != 24) continue;
                bool blue = blueMat != null && r.sharedMaterial == blueMat;
                if (!MqTripoReady(blue ? "city_bin_01_blue" : "city_bin_01")) continue;
                var lids = new List<Renderer>();
                foreach (Transform c in binGroup)
                    if (c.name == "Lid" && Mathf.Abs(c.localPosition.x - t.localPosition.x) < 0.05f) lids.AddRange(c.GetComponents<MeshRenderer>());
                if (TripoSwapRenderers(t, "city_bin_01", new List<Renderer> { r }, TripoFit.Box, TripoAlign.Bottom, 0f, blue ? "city_bin_01_blue" : null, Vector3.zero) != null)
                {
                    TcStrip(lids);
                    bins++;
                }
            }
        }
        foreach (var g in MqSKids(street, "Hydrant"))
            if (g.Find("Tripo_fire_hydrant_01") == null && MqTripoReady("fire_hydrant_01")
                && TripoSwap(g, "fire_hydrant_01", new[] { "Body" }, TripoFit.Height, TripoAlign.Bottom) != null) hydrants++;
        return $"정류장 {stops}·쓰레기통 {bins}·소화전 {hydrants}";
    }

    // 실외기: 상가 빌딩과 101동 겉면 (KAcUnit 끝의 도시 규칙 그대로: 몸통·팬을 품질별 실외기로, 그림자 끔, 코드 브래킷 겉모습 뺌. 콜라이더는 원래 없다).
    // 거실 창밖 먼 아파트 둘(102·103동, 200 m 밖)은 거리 묶음 밖이라 그대로
    static string CsSAcUnits(Transform street)
    {
        if (!MqTripoReady("ac_unit_01")) return "실외기 0 (모델 없음)";
        int n = 0;
        var list = new List<Transform>();
        foreach (var t in street.GetComponentsInChildren<Transform>(true)) if (t.name == "AcUnit") list.Add(t);
        foreach (var g in list)
        {
            if (g.Find("Tripo_ac_unit_01") != null || g.Find("Body") == null) continue;
            var ach = TripoSwap(g, "ac_unit_01", new[] { "Body", "Fan" }, TripoFit.Width, TripoAlign.BackBottom);
            if (ach == null) continue;
            foreach (var acr in ach.GetComponentsInChildren<MeshRenderer>(true)) acr.shadowCastingMode = ShadowCastingMode.Off;
            var br = g.Find("Bracket");
            if (br != null) TcStrip(new List<Renderer>(br.GetComponents<MeshRenderer>()));
            n++;
        }
        return "실외기 " + n;
    }

    // 옥상 물탱크: 상가 옥상(Tank/Shell)과 101동 옥탑(합친 메시 Tank). TripoCityRound2와 같은 규칙
    static string CsSTanks(Transform street)
    {
        int n = 0;
        var blueMat = MqMat("paintBlue");
        var todo = new List<KeyValuePair<Transform, MeshRenderer>>();
        foreach (var r in street.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r == null || !r.enabled) continue;
            var t = r.transform; var mf = t.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || t.parent == null) continue;
            bool isBox = mf.sharedMesh.vertexCount == 24 && (t.lossyScale - Vector3.one).sqrMagnitude < 1e-4f;
            var size = mf.sharedMesh.bounds.size;
            if (isBox) continue;
            if ((t.name == "Shell" && t.parent.name == "Tank") || (t.name == "Tank" && size.y > 1.8f && size.y < 2.2f && size.x > 1.4f && size.x < 1.9f))
                todo.Add(new KeyValuePair<Transform, MeshRenderer>(t.name == "Shell" ? t.parent : t, r));
        }
        foreach (var kv in todo)
        {
            bool blue = blueMat != null && kv.Value.sharedMaterial == blueMat;
            if (!MqTripoReady(blue ? "city_water_tank_01_blue" : "city_water_tank_01")) continue;
            if (TcTankSwap(kv.Key, kv.Value, blue) != null) n++;
        }
        return "물탱크 " + n;
    }

    // 터널 작업등: 맨 전구(LampBulb)·줄(LampCord)을 지우고, 같은 자리에 전구 유리(Glass)를 둔 묶음에 갓 달린 천장 전등(shelter_ceiling_lamp_01)을 단다.
    // 메인 메뉴 1단계(MqLLamp)와 같은 모양·각도. 불빛(TunnelLamp)은 그대로. 전구 유리는 예전 전구 재질(M_Bulb) 그대로
    static string CsSTunnelLamp(Transform street)
    {
        var tunnel = street.Find("ShelterEntrance");
        var old = tunnel != null ? tunnel.Find("LampBulb") : null;
        if (old == null || tunnel.Find("Bulb") != null) return "작업등 그대로";
        if (!MqTripoReady(TpCeilingLamp)) return "작업등 그대로 (모델 없음)";
        var oldR = old.GetComponent<MeshRenderer>();
        var glassMat = oldR != null ? oldR.sharedMaterial : MqMat("bulb");
        var local = tunnel.InverseTransformPoint(old.position);
        var bulb = Group("Bulb", tunnel, local);
        var glass = Prim(PrimitiveType.Sphere, "Glass", bulb, Vector3.zero, Vector3.one * 0.11f, glassMat);
        glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        bool ok;
        try { ok = TpCeilingLampSwap(bulb, MqLLampYaw); }
        catch (System.Exception e) { Debug.LogWarning("[GameSceneBuilder] 컷씬 거리: 작업등 갓을 달다 멈춤 — " + e.Message); ok = false; }
        if (!ok)
        {
            Object.DestroyImmediate(bulb.gameObject);
            return "작업등 그대로 (갓을 놓지 못함)";
        }
        // 받침판 위로 봉을 이어 터널 천장 속까지 (메뉴와 같다: 모델은 천장 2.6 m 방에 맞춘 길이)
        float dx = Mathf.Min(Mathf.Abs(local.x), TunnelRadius - 0.05f);
        float top = TunnelWallH + Mathf.Sqrt(TunnelRadius * TunnelRadius - dx * dx) + 0.03f - local.y;
        var holder = bulb.Find("Tripo_" + TpCeilingLamp);
        if (holder != null && MqLLampTop(holder, out var plate))
        {
            var lp = bulb.InverseTransformPoint(plate);
            float gap = top - lp.y;
            if (gap > 0.005f)
            {
                var rod = Prim(PrimitiveType.Cylinder, "LampRod", bulb, new Vector3(lp.x, lp.y - 0.01f + (gap + 0.01f) * 0.5f, lp.z), new Vector3(0.014f, (gap + 0.01f) * 0.5f, 0.014f), MqMat("metal", "dirty"));
                rod.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        foreach (var name in new[] { "LampBulb", "LampCord" })
        {
            var t = tunnel.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject); // 둘 다 콜라이더가 없다 (Prim 기본)
        }
        return "작업등 1";
    }

    // 101동 로비 천장 형광등: 흰 상자(FluorescentPanel, 콜라이더 없음)를 형광등 모델로 (102동 보스 방과 같은 BrPlace·돌림). 불빛(LobbyLight)은 그대로
    static string CsSLobbyLamp(Transform street)
    {
        var g = street.Find("ExitBuilding");
        var panel = g != null ? g.Find("FluorescentPanel") : null;
        var r = panel != null ? panel.GetComponent<MeshRenderer>() : null;
        if (r == null || g.Find("Tripo_" + BrLampId) != null) return "로비 형광등 그대로";
        if (!MqTripoReady(BrLampId)) return "로비 형광등 그대로 (모델 없음)";
        var bulbMat = r.sharedMaterial; // 예전 판의 재질 (M_Bulb). 지우기 전에 받아 둔다
        if (CsSLobbyLampPlace(g, BrBox(g, panel), bulbMat) == null) return "로비 형광등 그대로 (놓지 못함)";
        TcStrip(new List<Renderer> { r });
        return "로비 형광등 1";
    }

    // 상자 box(ExitBuilding 기준, 윗면 = 로비 천장 아랫면)에 형광등 모델을 놓고 갓 안쪽 빛판을 단다. 길이·폭·가운데는 상자 그대로, 두께만 CsSLobbyLampH
    // 두께 (2026-12-11 검토 뒤): 보스 방 두께 8 cm로 두면 카메라가 사람 쪽으로 빠르게 돌 때(프레임 1086~1094) 초점이 흐려지며 가는 관은 빛 번짐에 묻히고,
    // 불빛이 닿지 않는 갓 옆면(8 cm)만 남아 빛 번짐 한가운데 검은 판처럼 보였다. 얇은 등(4.5 cm)으로 옆면을 줄인다
    const float CsSLobbyLampH = 0.045f;
    static Transform CsSLobbyLampPlace(Transform g, Bounds box, Material glowMat)
    {
        float topY = box.max.y;
        box = new Bounds(new Vector3(box.center.x, topY - CsSLobbyLampH * 0.5f, box.center.z), new Vector3(box.size.x, CsSLobbyLampH, box.size.z));
        var h = BrPlace(g, BrLampId, box, BrLampYaw);
        if (h == null) return null;
        foreach (var mr in h.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;
        CsSLobbyLampGlow(g, h, glowMat);
        return h;
    }

    // 형광등 모델(품질별 판)의 렌더러만 (빛판 LampGlow는 뺀다)
    static List<Renderer> CsSLampModelRenderers(Transform holder)
    {
        var list = new List<Renderer>();
        foreach (var mr in holder.GetComponentsInChildren<MeshRenderer>(true)) if (mr.name != "LampGlow") list.Add(mr);
        return list;
    }

    // 갓 안쪽 반사판을 빛나게 (2026-12-11 검토 뒤): 불빛(LobbyLight)이 등 밑면 바로 2 cm 밑이라 갓 안쪽은 거의 비치지 않고 관만 빛났다.
    // 반사판 바로 밑(모델 두께의 65 %. 반사판은 밑면에서 두께의 71~81 %, 관은 그 아래)에 예전 판 재질의 얇은 판을 둬, 관 사이·관 둘레 반사판이 하얗게 빛나게 한다.
    // 관과 갓 테두리·끝 뚜껑은 앞에 있어 그대로 보인다. 콜라이더 없음, 그림자 끔. 재질은 예전 판 재질 그대로 (새 재질 없음)
    const float CsSGlowAt = 0.65f;
    static void CsSLobbyLampGlow(Transform g, Transform holder, Material mat)
    {
        if (g == null || holder == null || mat == null || holder.Find("LampGlow") != null) return;
        MeshFilter mf = null;
        foreach (var m in holder.GetComponentsInChildren<MeshFilter>(true)) if (m.name.StartsWith("LOD0")) { mf = m; break; }
        if (mf == null || mf.sharedMesh == null) return;
        float ymin = float.MaxValue, ymax = float.MinValue;
        foreach (var p in mf.sharedMesh.vertices)
        {
            float y = g.InverseTransformPoint(mf.transform.TransformPoint(p)).y;
            ymin = Mathf.Min(ymin, y); ymax = Mathf.Max(ymax, y);
        }
        var box = TripoLocalBounds(g, CsSLampModelRenderers(holder).ToArray());
        // 모델 길이(x) 1.2 m 가운데 1.1 m, 폭 0.3 m 가운데 0.25 m (테두리 안쪽)
        var glow = Prim(PrimitiveType.Cube, "LampGlow", g, new Vector3(box.center.x, ymin + (ymax - ymin) * CsSGlowAt, box.center.z),
            new Vector3(box.size.x - 0.1f, 0.002f, box.size.z - 0.05f), mat);
        glow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        glow.transform.SetParent(holder, true);
        GameObjectUtility.SetStaticEditorFlags(glow, StaticEditorFlags.OccludeeStatic);
    }

    // ---- 검토 뒤 고친 것 셋 (2026-12-11). 씬이 다 지어지고 위 바꾸기가 끝난 뒤. 난수를 뽑지 않는다 ----
    static string CsSFixups(Transform street)
    {
        return CsSMoveTree(street) + " · " + CsSTiltFlipped(street);
    }

    // 광장 죽은 나무 (9, 6): 달리는 남자를 따라가는 카메라(사람 오른쪽 2.3 m) 시선 뒤에 놓여, 프레임 1208~1245에 줄기가 머리 바로 뒤로 솟고
    // 가지가 머리 양옆으로 퍼져 머리에서 뿔이 자란 것처럼 보였다. 길을 따라 1.5~2 m 옮기면 겹치는 때가 몇 프레임 늦어질 뿐이라
    // (카메라가 사람과 같이 움직인다), 남자가 지나간 뒤 터널 장면(7.0초)으로 넘어가기 전에 겹치지 않는 곳으로 옮긴다:
    // 같은 광장 인도, 방공호 입구 오른쪽 옆 (9.5, 1.0), 돌림 -30°. 녹화 카메라 기록으로 매 프레임 나무 메시 점을 화면에 비춰 보니
    // 머리·몸과 겹치는 프레임이 0 (둘레 0.25 m 옮겨도 0), 가지와 방공호 벽 사이 1.1 m 이상. 콜라이더(Trunk 캡슐)도 같이 옮긴다 (사람 길에서 6 m 넘게 떨어짐).
    // Tripo 모델로 바뀐 나무만 옮긴다 (모델이 없으면 예전 가는 십자 나무 그대로)
    static readonly Vector3 CsSTreeFrom = new Vector3(9f, 0.15f, 6f), CsSTreeTo = new Vector3(9.5f, 0.15f, 1.0f);
    const float CsSTreeYaw = -30f;
    static string CsSMoveTree(Transform street)
    {
        foreach (var t in MqSKids(street, "DeadTree"))
        {
            if ((t.localPosition - CsSTreeFrom).sqrMagnitude > 0.05f * 0.05f || t.Find("Tripo_dead_tree_01") == null) continue;
            t.localPosition = CsSTreeTo;
            t.localRotation = Quaternion.Euler(0f, t.localEulerAngles.y + CsSTreeYaw, 0f);
            return "광장 나무 옮김";
        }
        return "광장 나무 그대로";
    }

    // 뒤집힌 차 둘 (z36, z56): 터널 안 카메라(1.3 m 높이, 40~60 m 밖)에서는 옆면만 보여, 어둠 속에서 위 차체와 아래 지붕 기둥이 다리 달린 탁자처럼 읽혔다
    // (도시에서 쓰는 같은 모델. 예전 코드 차는 바퀴 넷이 위로 솟아 바로 읽혔다). 모델만 터널 카메라 쪽으로 12° 기울여 위를 향한 차 밑바닥과 바퀴 넷이 보이게 한다.
    // 가장 낮은 점(모델 메시 기준)은 예전 높이 그대로 땅에 닿게 하고, 카메라 반대쪽이 조금 들린다 (터널 카메라에서는 차 뒤라 안 보인다).
    // 차 콜라이더(예전 코드 세단 크기)와 불빛·연기 자리는 그대로
    static readonly Vector3 CsSTunnelCam = new Vector3(0.95f, 1.32f, -2.65f); // CutsceneDirector.UpdateShot3 터널 카메라 (1.0, 1.35, -2.8) → (0.9, 1.3, -2.5)의 가운데
    const float CsSFlipTilt = 12f;
    static string CsSTiltFlipped(Transform street)
    {
        int n = 0;
        var cam = street.TransformPoint(CsSTunnelCam);
        foreach (var h in street.GetComponentsInChildren<Transform>(true))
        {
            if (h.name != "Tripo_wrecked_sedan_flipped_01") continue;
            if (Vector3.Angle(h.up, Vector3.down) > 3f) continue; // 이미 기울였다
            MeshFilter mf = null;
            foreach (var m in h.GetComponentsInChildren<MeshFilter>(true)) if (m.name.StartsWith("LOD0")) { mf = m; break; }
            if (mf == null || mf.sharedMesh == null) continue;
            var v = mf.sharedMesh.vertices;
            float low0 = float.MaxValue;
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            foreach (var p in v) { var w = mf.transform.TransformPoint(p); low0 = Mathf.Min(low0, w.y); lo = Vector3.Min(lo, w); hi = Vector3.Max(hi, w); }
            var c = (lo + hi) * 0.5f;
            var to = cam - c; to.y = 0f;
            if (to.sqrMagnitude < 1e-4f) continue;
            to.Normalize();
            h.RotateAround(new Vector3(c.x, low0, c.z), Vector3.Cross(Vector3.up, to), CsSFlipTilt);
            float low1 = float.MaxValue;
            foreach (var p in v) low1 = Mathf.Min(low1, mf.transform.TransformPoint(p).y);
            h.position += Vector3.up * (low0 - low1);
            n++;
        }
        return "뒤집힌 차 기울임 " + n;
    }

    // ---- 지금 열린 컷씬 씬에 한 번 (2026-12-11. '컷씬 씬 생성'을 다시 돌리지 않고 이 패스만). 저장은 부르는 쪽이 SaveScene으로 한다 ----
    // 차 바닥 부품·기름 자국 메시는 씬의 메시 묶음(CutsceneSceneMeshes.asset)에 더하고 그 파일만 저장한다. 결과 한 줄을 돌려준다
    public static string CsStreetApplyOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "플레이 중";
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != SceneDir + "/Cutscene.unity") return "컷씬 씬이 열려 있지 않음: " + scene.path;
        var dir = Object.FindAnyObjectByType<CutsceneDirector>();
        if (dir == null || dir.street == null) return "CutsceneDirector·거리 없음";
        foreach (var t in dir.street.GetComponentsInChildren<Transform>(true))
            if (t.name == "Tripo_wrecked_sedan_01" || t.name == "Tripo_wrecked_sedan_flipped_01") return "이미 바뀌어 있음";
        // M 열쇠: 이 에디터에서 씬 생성을 돌리지 않았으면 비어 있다. 잔해 모델 고르기(MqSRubbleId)·파랑 판별에 쓰는 재질만 파일에서 불러온다 (만들거나 고치지 않는다)
        var keys = new Dictionary<string, string> { { "brick", "M_Brick" }, { "asphalt", "M_Asphalt" }, { "cracked", "M_CrackedWall" }, { "dirty", "M_DirtyConcrete" },
            { "aptWall", "M_AptWall" }, { "paintBlue", "M_PaintBlue" }, { "metal", "M_RustyMetal" }, { "bulb", "M_Bulb" } };
        var added = new List<string>();
        var holderPath = GenDir + "/CutsceneSceneMeshes.asset";
        var holderAsset = AssetDatabase.LoadMainAssetAtPath(holderPath);
        if (holderAsset == null) return "메시 묶음 없음: " + holderPath;
        var containerWas = meshContainer;
        var cacheWas = meshCache;
        string result;
        try
        {
            foreach (var kv in keys)
            {
                if (M.TryGetValue(kv.Key, out var have) && have != null) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{kv.Value}.mat");
                if (m == null) continue;
                M[kv.Key] = m;
                added.Add(kv.Key);
            }
            meshContainer = holderAsset;
            meshCache = new Dictionary<string, Mesh>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(holderPath))
                if (o is Mesh mesh && !meshCache.ContainsKey(mesh.name)) meshCache[mesh.name] = mesh;
            result = CsStreetModels(dir.street);
            EditorUtility.SetDirty(holderAsset);
            AssetDatabase.SaveAssetIfDirty(holderAsset);
        }
        finally
        {
            foreach (var k in added) M.Remove(k);
            meshContainer = containerWas;
            meshCache = cacheWas;
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return result;
    }

    // ---- 이미 거리 소품을 바꾼 열린 컷씬 씬에 검토 뒤 고친 것만 (2026-12-11: 로비 형광등 반사판 빛, 광장 나무 옮김, 뒤집힌 차 기울임) ----
    // 위 CsStreetModels 끝과 같은 함수를 부른다 (다음 '컷씬 씬 생성'도 같은 결과). 저장은 부르는 쪽이 SaveScene으로 한다
    public static string CsStreetFixOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "플레이 중";
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != SceneDir + "/Cutscene.unity") return "컷씬 씬이 열려 있지 않음: " + scene.path;
        var dir = Object.FindAnyObjectByType<CutsceneDirector>();
        if (dir == null || dir.street == null) return "CutsceneDirector·거리 없음";
        var g = dir.street.Find("ExitBuilding");
        var holder = g != null ? g.Find("Tripo_" + BrLampId) : null;
        if (holder == null) return "로비 형광등 모델 없음 (거리 소품을 먼저 바꿔야 함)";
        var bulbMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Bulb.mat"); // 예전 판 재질 그대로
        string lamp, result;
        bool keepWas = kKeepMaterials;
        kKeepMaterials = true; // CsStreetModels와 같이: 있는 재질에 값을 쓰지 않는다
        try
        {
            var hb = TripoLocalBounds(g, CsSLampModelRenderers(holder).ToArray()); // 첫 적용 때 놓은 자리 (길이·폭·가운데 = 예전 판, 윗면 = 천장)
            if (Mathf.Abs(hb.size.y - CsSLobbyLampH) > 0.003f)
            {
                // 두께가 달라 처음부터 다시 놓는다 (같은 상자, 같은 함수 = 다음 '컷씬 씬 생성'과 같은 결과)
                Object.DestroyImmediate(holder.gameObject);
                lamp = CsSLobbyLampPlace(g, hb, bulbMat) != null ? "로비 형광등 다시 놓음" : "로비 형광등 못 놓음";
            }
            else
            {
                bool had = holder.Find("LampGlow") != null;
                CsSLobbyLampGlow(g, holder, bulbMat);
                lamp = had ? "로비 형광등 그대로" : "빛판 1";
            }
            result = lamp + " · " + CsSFixups(dir.street);
        }
        finally
        {
            kKeepMaterials = keepWas;
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return result;
    }
}
