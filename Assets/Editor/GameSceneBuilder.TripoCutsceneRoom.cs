using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 인트로 컷씬 1차 5종 (2026-12-11 Tripo 웹 스튜디오 H3.5 프리뷰, 사용자 "추천대로 1차 시작" · "추천대로 생성"):
// 거실 소파·벽걸이 TV 테두리·TV장·큰 창 샷시, 101동 현관 유리문 (한 모델, 왼쪽 짝은 거울상). 계획 Docs/맵모델링_미리보기/26_컷씬_장소/계획.md
// 모두 Blender에서 실제 크기로 손봤고 앞 = +Z (각 모델 폴더 SOURCE.md). 그래서 배율은 1, 돌림은 놓을 때만 준다.
//  - 메뉴 하나가 다섯 모델의 품질별 판 넷(Q0~Q3)과 재질 넷(M_TR_{id}_q0..q3)을 만든다 (다른 모델의 판·재질은 건드리지 않는다). 컷씬 씬 생성 전에 한 번
//  - 놓기: CsLivingModels(거실, CsBuildApartment 끝에서), CsExitDoorModels(현관 유리문, CsBuildExitBuilding에서). 모델이 없으면 그 물건은 예전 상자 그대로
//  - 원칙 (등갓과 같다): 코드가 참조하거나 움직이는 것(TV 화면 Quad, 창 유리, 소파 자리, 문 경첩 피벗과 유리)은 남기고 겉모습 상자만 바꾼다.
//    콜라이더가 있는 상자(떨어지는 소품·유리 조각 입자가 부딪힌다)는 렌더러만 지워 안 보이게 남기고, 콜라이더가 없는 상자는 지운다
public static partial class GameSceneBuilder
{
    const string CrSofaId = "apt_sofa_living_01", CrTvId = "apt_wall_tv_01", CrCabinetId = "apt_tv_cabinet_01", CrSashId = "apt_window_sash_01", CrDoorId = "apt_lobby_door_01";
    static readonly string[] CrIds = { CrSofaId, CrTvId, CrCabinetId, CrSashId, CrDoorId };
    // 낮음·중간·높음 목표 삼각형 수 (매우 높음 = Blender 판 그대로 5만 안팎). 가구 기본 {800, 3000, 12000}에서 모양에 맞춰 고쳤다
    static readonly Dictionary<string, int[]> CrTargets = new Dictionary<string, int[]>
    {
        { CrSofaId,    new[] { 1200, 4000, 14000 } }, // 쿠션·담요 주름이 많고 장면 1 내내 가까이 보인다
        { CrTvId,      new[] { 300, 1200, 5000 } },   // 얇은 판 (앞면은 Quad가 덮는다). 12-11 이 목표로 새로 구웠더니 낮음·중간 모두 2,894에서 더 줄지 않았다 (낮음 = 중간).
                                                       // 지금 들어 있는 판·SOURCE.md·크레딧의 2,894가 이 값으로 구운 것이라 목표를 바꾸지 않는다 (바꾸면 다시 구울 때 다른 수가 나온다)
        { CrCabinetId, new[] { 800, 3000, 12000 } },
        { CrSashId,    new[] { 1000, 4000, 12000 } }, // 가는 살이 많아 낮음도 너무 줄이지 않는다
        { CrDoorId,    new[] { 2000, 3000, 12000 } }, // 낮음 800은 새로 구울 때 위 유리 칸이 비스듬히 막히고 아래 칸에 세모 면이 생겼다 (12-11 품질 사진)
    };
    // 새로 구워야 반듯한 판 (12-11 품질 사진으로 정함: 이음매를 지키며 줄인 판이 구겨지거나 구멍이 난 것)
    static readonly Dictionary<string, int[]> CrRebake = new Dictionary<string, int[]>
    {
        { CrSofaId,    new[] { 1 } },    // 중간: 등쿠션 모서리가 우그러지고 흰 점이 생겼다
        { CrCabinetId, new[] { 1, 2 } }, // 중간: 상판·옆판이 녹은 것처럼 구겨졌다, 높음: 모서리가 조금 우그러졌다
        { CrSashId,    new[] { 1 } },    // 중간: 가는 살과 틀 가장자리가 울퉁불퉁했다
    };

    // 거실 좌표 (GameSceneBuilder.CutsceneScene.cs CsBuildApartment와 같은 값)
    const float CrN = 3.2f, CrTvX = -1.6f, CrSofaX = -1.25f, CrSofaZ = -0.5f, CrWinX = 1.7f;
    // TV: 모델 뒷면 = 벽에서 3 cm (예전 TvBody 뒷면과 같다). 모델 두께 2.97 cm라 화면 Quad를 예전 N-0.095에서 N-0.066으로 당겨 테두리 앞면(N-0.0594)보다 7 mm 앞에 둔다
    const float CrTvBackZ = CrN - 0.03f, CrTvScreenZ = CrN - 0.066f;
    // TV 테두리 안쪽 구멍의 가운데가 모델 원점에서 (+0.0055, +0.0065) 어긋나 있다 (Blender 측정): 구멍 가운데를 화면 Quad 가운데(TvX, 1.3)에 맞춘다
    static readonly Vector2 CrTvHoleOffset = new Vector2(0.0055f, 0.0065f);
    // 창 샷시: 모델 원점 = 틀 가운데, 벽 구멍 (x 0.2~3.2, 높이 0.55~2.4)의 가운데 (1.7, 1.475), 벽 두께 가운데 N+0.1
    // 모델 안 열린 칸 (모델 좌표, 돌리기 전): 왼쪽·오른쪽 x (+0.053~+1.324), (-1.328~-0.029), 높이 y -0.775~+0.810 (가로살은 그 안 +0.414~+0.495)
    static readonly Vector2[] CrSashOpenX = { new Vector2(0.053f, 1.324f), new Vector2(-1.328f, -0.029f) };
    static readonly Vector2 CrSashOpenY = new Vector2(-0.775f, 0.810f);
    const float CrSashGlassLip = 0.025f; // 유리는 열린 칸보다 사방 2.5 cm 크게 (틀 안에 묻힌다). 남는 유리 조각(GlassRemnant)이 틀 안쪽 가장자리에 붙는다
    // 유리 홈 깊이: 틀 안쪽 턱(위·아래·옆 모두)의 두께가 모델 z -0.033~-0.004 (12-11 Q3 메시 측정), 그 가운데 -0.018 → 180° 돌린 뒤 벽 가운데(N+0.1)에서 바깥으로 1.8 cm.
    // 예전 코드 유리 면(N+0.1)에 두면 남는 유리 조각이 위 가로대 앞(방 쪽)에 떠 가로대가 조각을 통해 비쳐 보였다 (12-11 검토)
    const float CrSashGlassZ = 0.018f;
    // 현관 유리문: 모델 원점 = 경첩 쪽 세로 모서리 아래 끝, 문짝은 원점에서 -X로 뻗는다. 코드 문짝의 경첩 모서리 = 피벗에서 side·0.03
    const float CrDoorHingeX = 0.03f;

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (컷씬 1차 5종: 소파·TV·TV장·창·현관문)")]
    static void CrBuildAll()
    {
        foreach (var id in CrIds) CrBuildOne(id);
    }

    // 한 모델의 품질별 판과 재질 (등갓 메뉴 AlBuild와 같은 순서). 결과를 글로 돌려준다
    static string CrBuildOne(string id)
    {
        string tag = "[GameSceneBuilder] Tripo 컷씬 " + id + ": ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return "playing"; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return "busy"; }
        string q3 = $"{TripoModelDir}/{id}/{LpTierDir[3]}/{id}_q3";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(q3 + ".fbx") == null) { Debug.LogWarning(tag + "Q3 FBX 없음"); return "no fbx"; }
        // 매우 높음 색 텍스처는 2048 ('매우 높음'에서만 원래 크기, 그 아래 품질은 HighRes 묶음으로 반) — 등갓과 같다
        var ti = AssetImporter.GetAtPath(q3 + "_diff.jpg") as TextureImporter;
        if (ti != null && (ti.maxTextureSize != 2048 || ti.mipmapLimitGroupName != HighResGroup || !ti.sRGBTexture || !ti.mipmapEnabled))
        {
            ti.maxTextureSize = 2048; ti.mipmapLimitGroupName = HighResGroup; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.alphaSource = TextureImporterAlphaSource.None;
            ti.SaveAndReimport();
        }
        // 목표·새로 굽기 표: 1차는 이 파일, 2차 6종은 GameSceneBuilder.TripoCutsceneRoom2.cs (Cr2Targets·Cr2Rebake), 거실 3종은 …Room3.cs (Cr3Targets·Cr3Rebake)
        if (CrRebake.TryGetValue(id, out var rb) || Cr2Rebake.TryGetValue(id, out rb) || Cr3Rebake.TryGetValue(id, out rb)) TtForceRebake[id] = rb; else TtForceRebake.Remove(id);
        string made = TtMake(id, CrTargets.TryGetValue(id, out var tg) ? tg : Cr2Targets.TryGetValue(id, out tg) ? tg : Cr3Targets[id]);
        Debug.Log(tag + "판 " + made);

        var lost = new List<string>();
        int fresh = 0;
        for (int q = 0; q < 4; q++)
        {
            string tex = $"{TripoModelDir}/{id}/{LpTierDir[q]}/{id}_q{q}_diff";
            if (AssetDatabase.GetMainAssetTypeAtPath(tex + ".png") == null && AssetDatabase.GetMainAssetTypeAtPath(tex + ".jpg") == null) lost.Add($"q{q}");
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{id}_q{q}.mat") == null) fresh++;
        }
        if (lost.Count > 0) { Debug.LogWarning(tag + "텍스처가 없어 재질을 만들지 않았다: " + string.Join(", ", lost)); return made + " / 텍스처 없음 " + string.Join(",", lost); }
        // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장한다: 메모리에서 틀어진 다른 재질이 함께 저장되지 않게 먼저 정리한다 (등갓·터널 바닥과 같다)
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials(id + "_mats"));
        }
        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false;
        try
        {
            for (int q = 0; q < 4; q++)
            {
                var m = TripoTierMat(id, q);
                EditorUtility.SetDirty(m);
                mats.Add(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
        }
        finally
        {
            kKeepMaterials = keepWas;
            foreach (var m in mats) { kCreated.Remove(m); kWritten.Remove(m); }
        }
        Debug.Log(tag + $"재질 {mats.Count}개 (새로 만든 것 {fresh}개)");
        return made + $" / 재질 {mats.Count} (새 {fresh})";
    }

    // ---------- 놓기 ----------

    // 모델 묶음 Tripo_{id}를 parent 아래 pos·yaw에 단다 (두 번 불러도 하나만 남는다). 움직이지 않는 가구는 다른 Tripo 소품처럼 OccludeeStatic만
    static Transform CrHolder(Transform parent, string id, Vector3 pos, float yaw, Vector3 scale, bool isStatic)
    {
        if (parent == null || !BrReady(id)) return null;
        var old = parent.Find("Tripo_" + id);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var holder = new GameObject("Tripo_" + id).transform;
        holder.SetParent(parent, false);
        holder.localPosition = pos;
        holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
        holder.localScale = scale;
        var go = TripoTierModel(holder, id, id, 0f); // 실제 크기로 손본 모델이라 배율 1
        if (go == null) { Object.DestroyImmediate(holder.gameObject); return null; }
        if (isStatic)
            foreach (var c in holder.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.OccludeeStatic);
        return holder;
    }

    // parent 바로 아래에서 이름이 names에 드는 상자의 겉모습을 없앤다: 콜라이더가 있으면 렌더러·메시만 지워 안 보이는 콜라이더로 남기고, 없으면 물체째 지운다
    static string CrRetire(Transform parent, params string[] names)
    {
        int hidden = 0, removed = 0;
        var list = new List<Transform>();
        foreach (Transform c in parent) if (System.Array.IndexOf(names, c.name) >= 0) list.Add(c);
        foreach (var t in list)
        {
            if (t.GetComponent<Collider>() != null)
            {
                var r = t.GetComponent<MeshRenderer>(); var mf = t.GetComponent<MeshFilter>();
                if (r != null) Object.DestroyImmediate(r);
                if (mf != null) Object.DestroyImmediate(mf);
                hidden++;
            }
            else { Object.DestroyImmediate(t.gameObject); removed++; }
        }
        return $"콜라이더만 남김 {hidden}, 지움 {removed}";
    }

    // CrRetire로 남긴 BoxCollider(렌더러 없음)의 윗면을 모델 윗면으로 낮춘다. 상자 바닥과 가로·세로 크기는 그대로.
    // 모델 가장 고운 판(Q3) 꼭짓점 중 상자 발자국(상자 좌표 x·z가 상자 안) 안에 드는 것의 가장 높은 상자 좌표 y를 새 윗면으로 쓴다. 모델이 더 높으면 그대로 둔다
    static string CrFitColliderTops(Transform parent, Transform holder, params string[] names)
    {
        MeshFilter best = null;
        foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && (best == null || mf.sharedMesh.vertexCount > best.sharedMesh.vertexCount)) best = mf;
        if (best == null) return "모델 메시 없음";
        var verts = best.sharedMesh.vertices;
        var toWorld = best.transform.localToWorldMatrix;
        var parts = new List<string>();
        foreach (Transform c in parent)
        {
            if (System.Array.IndexOf(names, c.name) < 0) continue;
            var bc = c.GetComponent<BoxCollider>();
            if (bc == null || c.GetComponent<MeshRenderer>() != null) continue;
            var toBox = c.worldToLocalMatrix;
            float top = float.NegativeInfinity;
            float bx0 = bc.center.x - bc.size.x * 0.5f, bx1 = bc.center.x + bc.size.x * 0.5f, bz0 = bc.center.z - bc.size.z * 0.5f, bz1 = bc.center.z + bc.size.z * 0.5f;
            float by0 = bc.center.y - bc.size.y * 0.5f, by1 = bc.center.y + bc.size.y * 0.5f;
            foreach (var v in verts)
            {
                var p = toBox.MultiplyPoint3x4(toWorld.MultiplyPoint3x4(v));
                if (p.x < bx0 || p.x > bx1 || p.z < bz0 || p.z > bz1) continue;
                if (p.y > top) top = p.y;
            }
            if (float.IsNegativeInfinity(top) || top >= by1) { parts.Add(c.name + " 그대로"); continue; }
            top = Mathf.Max(top, by0 + 0.02f * (by1 - by0)); // 납작해져 없어지지 않게 2%는 남긴다
            float oldTopY = c.TransformPoint(new Vector3(0f, by1, 0f)).y, newTopY = c.TransformPoint(new Vector3(0f, top, 0f)).y;
            bc.center = new Vector3(bc.center.x, (by0 + top) * 0.5f, bc.center.z);
            bc.size = new Vector3(bc.size.x, top - by0, bc.size.z);
            parts.Add($"{c.name} 윗면 {oldTopY:0.000}→{newTopY:0.000}");
        }
        return string.Join(", ", parts);
    }

    // 거실 네 가지. CsBuildApartment가 다 지은 뒤 부른다 (home = 거실 묶음 Home)
    static void CsLivingModels(Transform home, CutsceneDirector d)
    {
        if (home == null) return;
        var log = new List<string>();

        // 소파: 원점 = 바닥, 다리 넷의 가운데. 앉는 면 0.51 (코드 좌석과 같다), 뒷면 z -0.98 (-1.0 안쪽). 쿠션·담요가 모델에 있어 Pillow·Blanket 상자도 지운다
        var sofaHolder = CrHolder(home, CrSofaId, new Vector3(CrSofaX, 0f, CrSofaZ), 0f, Vector3.one, true);
        if (sofaHolder != null)
        {
            log.Add("소파 " + CrRetire(home, "SofaBase", "SeatL", "SeatR", "SofaBack", "BackCushionL", "BackCushionR", "ArmL", "ArmR", "SofaLeg", "Pillow", "Blanket"));
            // 남긴 콜라이더의 윗면을 모델 윗면에 맞춘다: 모델 등받이·팔걸이가 예전 상자보다 낮아, 그대로 두면 떨어지는 리모컨·유리 조각이 안 보이는 상자 위에 떠서 멈춘다 (12-11 검토)
            log.Add("콜라이더 " + CrFitColliderTops(home, sofaHolder, "SofaBase", "SeatL", "SeatR", "SofaBack", "ArmL", "ArmR"));
        }

        // 벽걸이 TV 테두리: 화면 쪽(+Z)이 방(-Z)을 보게 180°. 화면 Quad(d.tvScreen)는 코드 그대로 두고 테두리 앞으로 당긴다
        var hole = new Vector3(-CrTvHoleOffset.x, CrTvHoleOffset.y, 0f); // 180° 돌린 뒤 구멍 가운데의 어긋남
        if (CrHolder(home, CrTvId, new Vector3(CrTvX - hole.x, 1.3f - hole.y, CrTvBackZ), 180f, Vector3.one, true) != null)
        {
            log.Add("TV " + CrRetire(home, "TvBody"));
            if (d != null && d.tvScreen != null) { var p = d.tvScreen.localPosition; d.tvScreen.localPosition = new Vector3(p.x, p.y, CrTvScreenZ); }
        }

        // TV장: 원점 = 바닥 가운데, 앞(서랍) = +Z → 180°. 윗면 0.51 = 코드 상판 윗면 (액자·화분·사운드바가 그대로 얹힌다). 몸통·상판 콜라이더는 남긴다
        if (CrHolder(home, CrCabinetId, new Vector3(CrTvX, 0f, CrN - 0.25f), 180f, Vector3.one, true) != null)
            log.Add("TV장 " + CrRetire(home, "TvCabinet", "CabinetTop", "CabinetDrawer"));

        // 큰 창 샷시: 틀만 (유리 없음). 방 쪽(+Z)이 -Z를 보게 180°. 창턱(Sill, 콜라이더)은 그대로 둔다.
        // 유리판(d.windowPanes)은 코드 상자 그대로 두되 모델의 열린 칸에 맞춰 크기를 고친다: 충격 때 그 크기로 남는 유리 조각을 만든다
        if (CrHolder(home, CrSashId, new Vector3(CrWinX, 1.475f, CrN + 0.1f), 180f, Vector3.one, true) != null)
        {
            log.Add("창 " + CrRetire(home, "FrameTop", "FrameL", "FrameR", "Mullion", "Transom"));
            if (d != null && d.windowPanes != null)
                foreach (var pr in d.windowPanes)
                {
                    if (pr == null) continue;
                    var mf = pr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var t = pr.transform;
                    // 돌린 뒤 x = 창 가운데 - 모델 x. 창 가운데보다 왼쪽(작은 x) 유리 = 모델 +x 칸
                    var ox = t.localPosition.x < CrWinX ? CrSashOpenX[0] : CrSashOpenX[1];
                    float x0 = CrWinX - ox.y - CrSashGlassLip, x1 = CrWinX - ox.x + CrSashGlassLip;
                    float y0 = 1.475f + CrSashOpenY.x - CrSashGlassLip, y1 = 1.475f + CrSashOpenY.y + CrSashGlassLip;
                    var ms = mf.sharedMesh.bounds.size;
                    t.localPosition = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, CrN + 0.1f + CrSashGlassZ);
                    t.localScale = new Vector3((x1 - x0) / ms.x, (y1 - y0) / ms.y, 1f);
                }
        }
        if (log.Count > 0) Debug.Log("[GameSceneBuilder] 컷씬 거실 Tripo 1차: " + string.Join(" / ", log));
    }

    // 101동 현관 유리문 두 짝. 피벗(ExitDoorL/R)은 실행 중에 돌므로 모델은 피벗 자식, static 표시 없음.
    // 오른쪽 짝(side -1, 문짝이 -x로 뻗는다)은 모델 그대로, 왼쪽 짝(+x로 뻗는다)은 x 배율 -1 거울상. 유리(Glass)는 코드 판 그대로 (모델 문틀 두께 안)
    // 밀대: 모델 밀대 높이 1.128 (코드 1.07보다 5.8 cm 높다) → 손 자리(CutsceneDirector.Exit.cs PushL/R)도 1.128로 올렸다
    static void CsExitDoorModels(CutsceneDirector d)
    {
        if (d == null) return;
        var log = new List<string>();
        foreach (var (pivot, side) in new[] { (d.exitDoorL, 1f), (d.exitDoorR, -1f) })
        {
            if (pivot == null) continue;
            if (CrHolder(pivot, CrDoorId, new Vector3(side * CrDoorHingeX, 0f, 0f), 0f, new Vector3(-side, 1f, 1f), false) == null) continue;
            log.Add(pivot.name + " " + CrRetire(pivot, "RailTop", "RailBottom", "RailMid", "StileHinge", "StileFree", "PushBar", "BarMount", "Pull"));
        }
        if (log.Count > 0) Debug.Log("[GameSceneBuilder] 컷씬 현관 유리문 Tripo: " + string.Join(" / ", log));
    }
}
