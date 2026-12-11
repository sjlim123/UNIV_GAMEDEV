using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 인트로 컷씬 2차 6종 (2026-12-11 Tripo 웹 스튜디오 H3.5 프리뷰, 임성진 "이러한 부분도 트리포로 만들어 넣고싶어요" — 책장·벽시계·스탠드 에어컨·TV장 위 액자·사운드바·화분 사진 첨부.
// 앞서 임성진이 "해당 작업 저에게 묻지 말고 모든 작업 쭉 작업후 … 영상으로"라고 맡겨, 그림 후보는 AI(Claude)가 추천한 것을 그대로 썼다). 작업 번호 Docs/맵모델링_미리보기/26_컷씬_장소/2차_작업번호.md
// 모두 Blender에서 실제 크기로 손봤고 앞 = +Z (각 모델 폴더 SOURCE.md). 그래서 배율은 1, 돌림은 놓을 때만 준다. 1차(GameSceneBuilder.TripoCutsceneRoom.cs)와 같은 방식:
//  - 메뉴 하나가 여섯 모델의 품질별 판 넷(Q0~Q3)과 재질 넷(M_TR_{id}_q0..q3)을 만든다 (1차의 CrBuildOne을 같이 쓴다). 컷씬 씬 생성 전에 한 번
//  - 놓기: Cs2LivingModels (CsBuildApartment 끝, 1차 CsLivingModels 다음). 모델이 없으면 그 물건은 예전 상자 그대로
//  - 코드가 참조하거나 움직이는 것은 남기고 겉모습만 바꾼다. 콜라이더가 있는 상자는 렌더러만 지워 안 보이는 콜라이더로 남기고 (CrRetire), 없는 상자는 지운다
//  - 책장의 책 상자는 지어진 뒤에 지운다: 책 반복문의 R()·Chance()·Pick()은 씬 전체가 함께 쓰는 난수를 쓰므로 그 호출은 그대로 둔다 (없애면 창밖 건물·거리 배치가 바뀐다)
public static partial class GameSceneBuilder
{
    const string Cr2ShelfId = "apt_bookshelf_01", Cr2ClockId = "apt_wall_clock_01", Cr2AirConId = "apt_stand_aircon_01",
                 Cr2PhotoId = "apt_photo_frame_01", Cr2SoundbarId = "apt_soundbar_01", Cr2PlantId = "apt_small_plant_01";
    static readonly string[] Cr2Ids = { Cr2ShelfId, Cr2ClockId, Cr2AirConId, Cr2PhotoId, Cr2SoundbarId, Cr2PlantId };
    // 낮음·중간·높음 목표 삼각형 수 (매우 높음 = Blender 판 그대로 5만~6만). 큰 가구는 1차 가구 {800, 3000, 12000}, 작은 소품은 {300, 1200, 5000}에서 시작해
    // 12-11 품질 사진(Docs/맵모델링_미리보기/26_컷씬_장소/품질단계/)을 보고 무너진 판만 올렸다
    static readonly Dictionary<string, int[]> Cr2Targets = new Dictionary<string, int[]>
    {
        { Cr2ShelfId,    new[] { 2000, 3000, 12000 } }, // 낮음 800은 새로 구워도 1,518에서 멈추고 판·책이 뒤엉켰다 (12-11 품질 사진)
        { Cr2ClockId,    new[] { 1200, 3000, 12000 } }, // 작은 소품 값 {300, 1200, 5000}은 테두리가 각지고 시침이 지워졌다. 5 m 밖에서는 중간 판이 쓰인다
        { Cr2AirConId,   new[] { 800, 3000, 12000 } },
        { Cr2PhotoId,    new[] { 600, 2000, 10000 } },
        { Cr2SoundbarId, new[] { 300, 2000, 8000 } },   // 높음 5,000(이음매 지키기 한계 4,688 근처)은 양 끝이 우그러졌다
        { Cr2PlantId,    new[] { 2000, 4000, 12000 } }, // 1,200 아래는 화분이 뾰족한 원뿔로 무너지고 5,000(이음매 지키기)은 화분 테두리가 찢어졌다
    };
    // 새로 구워야 반듯한 판 (12-11 품질 사진으로 정함)
    static readonly Dictionary<string, int[]> Cr2Rebake = new Dictionary<string, int[]>
    {
        { Cr2AirConId, new[] { 1 } },       // 중간: 이음매 지키기 3,000은 아래쪽이 울퉁불퉁했다
        { Cr2PhotoId,  new[] { 0, 1, 2 } }, // 이음매 지키기 2,000·10,000은 사진 위 모서리가 찢어져 검은 자국이 났다
    };

    // 벽시계: Tripo 그림의 바늘이 10시 15분이라 Blender에서 좌우를 뒤집었더니 1시 45분이 됐다 (10:15의 거울상). 시침만 돌리면 한 덩어리 메시가 찢어진다.
    // 문자판 눈금이 30°마다 같은 모양(숫자·글자 없음)이라 시계 전체를 (앞에서 보아) 시계 방향으로 30° 돌려도 문자판은 그대로 보이고 바늘만 2시 50분 자리로 간다
    // (시침 약 87°, 분침 약 301°. TV 화면 구석 시계 14:47과 3분 차이). 모델 좌표 Z축 +30° = 180° 돌린 뒤 방에서 보아 시계 방향 (12-11 씬 사진으로 확인, -30°는 12시 40분이 됐다)
    const float Cr2ClockRoll = 30f;
    // 사진 액자 (떨어지는 소품): 판 가운데 = 모델 원점(아래 앞 모서리 가운데)에서 높이 0.08, 뒤로 0.0122 (판 두께 1.87 cm의 반 + 뒤로 2.06° 기댄 만큼)
    static readonly Vector3 Cr2PhotoPlateCenter = new Vector3(0f, 0.08f, -0.0122f);
    const float Cr2CabinetTop = 0.51f; // TV장 윗면 (1차 TV장 모델 윗면 = 코드 상판 윗면)

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (컷씬 2차 6종: 책장·벽시계·에어컨·액자·사운드바·화분)")]
    static void Cr2BuildAll()
    {
        foreach (var id in Cr2Ids) CrBuildOne(id);
    }

    // 상자 콜라이더(렌더러 없음) 하나의 윗면을 모델 윗면에 맞춘다: 올리기도 하고 내리기도 한다 (차이가 maxMove 안일 때만). 상자 바닥과 가로·세로 크기는 그대로.
    // 모델 가장 고운 판(Q3) 꼭짓점 중 상자 발자국 안에 드는 것의 가장 높은 상자 좌표 y를 새 윗면으로 쓴다 (1차 CrFitColliderTops는 내리기만 한다)
    static string Cr2FitColliderTop(Transform box, Transform holder, float maxMove)
    {
        var bc = box != null ? box.GetComponent<BoxCollider>() : null;
        if (bc == null) return "콜라이더 없음";
        MeshFilter best = null;
        foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && (best == null || mf.sharedMesh.vertexCount > best.sharedMesh.vertexCount)) best = mf;
        if (best == null) return "모델 메시 없음";
        var verts = best.sharedMesh.vertices;
        var toWorld = best.transform.localToWorldMatrix;
        var toBox = box.worldToLocalMatrix;
        float bx0 = bc.center.x - bc.size.x * 0.5f, bx1 = bc.center.x + bc.size.x * 0.5f, bz0 = bc.center.z - bc.size.z * 0.5f, bz1 = bc.center.z + bc.size.z * 0.5f;
        float by0 = bc.center.y - bc.size.y * 0.5f, by1 = bc.center.y + bc.size.y * 0.5f;
        float top = float.NegativeInfinity;
        foreach (var v in verts)
        {
            var p = toBox.MultiplyPoint3x4(toWorld.MultiplyPoint3x4(v));
            if (p.x < bx0 || p.x > bx1 || p.z < bz0 || p.z > bz1) continue;
            if (p.y > top) top = p.y;
        }
        if (float.IsNegativeInfinity(top) || Mathf.Abs(top - by1) > maxMove || top <= by0) return box.name + " 그대로";
        float oldTopY = box.TransformPoint(new Vector3(0f, by1, 0f)).y, newTopY = box.TransformPoint(new Vector3(0f, top, 0f)).y;
        bc.center = new Vector3(bc.center.x, (by0 + top) * 0.5f, bc.center.z);
        bc.size = new Vector3(bc.size.x, top - by0, bc.size.z);
        return $"{box.name} 윗면 {oldTopY:0.000}→{newTopY:0.000}";
    }

    // 모델 가장 고운 판(Q3) 메시 하나 (꼭짓점이 가장 많은 것)
    static MeshFilter Cr2BestMesh(Transform holder)
    {
        MeshFilter best = null;
        foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && (best == null || mf.sharedMesh.vertexCount > best.sharedMesh.vertexCount)) best = mf;
        return best;
    }

    // 상자 콜라이더(렌더러 없음) 하나의 가로·세로(상자 좌표 x·z)를 모델에 맞춘다: 상자 높이 범위(위아래 pad 여유) 안에 드는 Q3 꼭짓점의 x·z 범위를 그대로 쓴다.
    // 높이(y)는 그대로. 보이는 모델 끝과 부딪히는 끝을 맞추려는 것 (12-11 검토: 책장 맨 윗판은 모델 폭 1.047인데 콜라이더가 0.98, 에어컨 콜라이더는 모델 안에 들어 있었다)
    static string Cr2FitColliderFootprint(Transform box, Transform holder, float pad)
    {
        var bc = box != null ? box.GetComponent<BoxCollider>() : null;
        if (bc == null) return "콜라이더 없음";
        var best = Cr2BestMesh(holder);
        if (best == null) return "모델 메시 없음";
        var toWorld = best.transform.localToWorldMatrix;
        var toBox = box.worldToLocalMatrix;
        float by0 = bc.center.y - bc.size.y * 0.5f, by1 = bc.center.y + bc.size.y * 0.5f;
        float padL = pad / Mathf.Max(1e-4f, box.lossyScale.y);
        float x0 = float.PositiveInfinity, x1 = float.NegativeInfinity, z0 = float.PositiveInfinity, z1 = float.NegativeInfinity;
        foreach (var v in best.sharedMesh.vertices)
        {
            var p = toBox.MultiplyPoint3x4(toWorld.MultiplyPoint3x4(v));
            if (p.y < by0 - padL || p.y > by1 + padL) continue;
            if (p.x < x0) x0 = p.x; if (p.x > x1) x1 = p.x; if (p.z < z0) z0 = p.z; if (p.z > z1) z1 = p.z;
        }
        if (float.IsInfinity(x0) || float.IsInfinity(z0)) return box.name + " 그대로";
        var oldW = Vector3.Scale(bc.size, box.lossyScale);
        bc.center = new Vector3((x0 + x1) * 0.5f, bc.center.y, (z0 + z1) * 0.5f);
        bc.size = new Vector3(x1 - x0, bc.size.y, z1 - z0);
        var newW = Vector3.Scale(bc.size, box.lossyScale);
        return $"{box.name} 가로·세로 {oldW.x:0.000}×{oldW.z:0.000}→{newW.x:0.000}×{newW.z:0.000}";
    }

    // 책장 안 선반 윗면 높이 (책장 묶음 좌표): y0~y1 사이에서 위를 보는 Q3 꼭짓점(옆판에서 떨어진 |z| < 0.4) 중 가장 높은 것. 없으면 NaN.
    // 그 아래 칸 책의 윗면도 위를 보지만 선반보다 낮으므로 가장 높은 값이 선반 윗면이다
    static float Cr2ShelfSurface(Transform shelf, Transform holder, float y0, float y1)
    {
        var best = Cr2BestMesh(holder);
        if (best == null) return float.NaN;
        var verts = best.sharedMesh.vertices; var normals = best.sharedMesh.normals;
        if (normals == null || normals.Length != verts.Length) return float.NaN;
        var toWorld = best.transform.localToWorldMatrix;
        float top = float.NaN;
        for (int i = 0; i < verts.Length; i++)
        {
            var p = shelf.InverseTransformPoint(toWorld.MultiplyPoint3x4(verts[i]));
            if (p.y < y0 || p.y > y1 || Mathf.Abs(p.z) > 0.4f) continue;
            if (shelf.InverseTransformDirection(toWorld.MultiplyVector(normals[i])).normalized.y < 0.9f) continue;
            if (float.IsNaN(top) || p.y > top) top = p.y;
        }
        return top;
    }

    // 거실 여섯 가지. CsBuildApartment가 다 지은 뒤(1차 CsLivingModels 다음) 부른다 (home = 거실 묶음)
    static void Cs2LivingModels(Transform home, CutsceneDirector d)
    {
        if (home == null) return;
        var log = new List<string>();

        // 책장 (서쪽 벽, 방 안 = 묶음의 +X): 원점 = 바닥 가운데, 앞(책) = +Z → 90°. 높이 1.90 (윗판 윗면 = 코드 윗판), 폭 1.047, 깊이 0.34.
        // 판·옆판·뒤판 상자는 콜라이더로 남기고(떨어지는 책 두 권·화병이 부딪힌다) 책 상자는 지운다. 맨 윗판 콜라이더는 윗면(1.900)과 가로·세로를 모델 윗판에 맞춘다
        var shelf = home.Find("Bookshelf");
        if (shelf != null)
        {
            var h = CrHolder(shelf, Cr2ShelfId, Vector3.zero, 90f, Vector3.one, true);
            if (h != null)
            {
                log.Add("책장 " + CrRetire(shelf, "Back", "SideA", "SideB", "Board", "Book"));
                Transform topBoard = null, upperBoard = null;
                foreach (Transform c in shelf)
                    if (c.name == "Board" && (topBoard == null || c.localPosition.y > topBoard.localPosition.y)) topBoard = c;
                foreach (Transform c in shelf)
                    if (c.name == "Board" && c != topBoard && (upperBoard == null || c.localPosition.y > upperBoard.localPosition.y)) upperBoard = c;
                log.Add("콜라이더 " + Cr2FitColliderTop(topBoard, h, 0.03f));
                log.Add(Cr2FitColliderFootprint(topBoard, h, 0.005f));
                // 모델 맨 위 칸이 비어 있어(그림 글 '맨 위 칸은 비움') 큰 어두운 빈칸으로 보였고, 위판에 얹은 코드 책 두 권·흰 화병은 만들다 만 것처럼 보였다 (12-11 검토).
                // 그 셋(떨어지는 소품 looseProps, 상자 크기·기울기·재질은 그대로)을 맨 위 칸 선반(약 1.54) 위로 옮긴다: 책 두 권은 왼쪽(-z)에 눕혀 겹치고 화병은 오른쪽(+z).
                // 떨어질 때 받쳐 줄 바로 아래 판 콜라이더(코드 1.4)를 그 선반 윗면으로 올린다 (두께 그대로). 충격파는 책장 쪽에서 대략 -x·-z로 밀어 칸 안 뒤판·옆판에 부딪힌다.
                // 장 2에서 책장은 화면 밖이라 떨어지는 연출은 원래도 보이지 않았다
                float shelfTop = Cr2ShelfSurface(shelf, h, 1.45f, 1.62f);
                var upperBc = upperBoard != null ? upperBoard.GetComponent<BoxCollider>() : null;
                if (!float.IsNaN(shelfTop) && upperBc != null)
                {
                    float oldTop = upperBoard.TransformPoint(new Vector3(0f, upperBc.center.y + upperBc.size.y * 0.5f, 0f)).y;
                    float topLocal = upperBoard.InverseTransformPoint(shelf.TransformPoint(new Vector3(0f, shelfTop, 0f))).y;
                    upperBc.center = new Vector3(upperBc.center.x, topLocal - upperBc.size.y * 0.5f, upperBc.center.z);
                    var looseBooks = new List<Transform>(); Transform vase = null;
                    foreach (Transform c in shelf) { if (c.name == "LooseBook") looseBooks.Add(c); else if (c.name == "Vase") vase = c; }
                    float stack = shelfTop;
                    float[] bookZ = { -0.2f, -0.19f };
                    for (int i = 0; i < looseBooks.Count; i++)
                    {
                        var bbc = looseBooks[i].GetComponent<BoxCollider>();
                        float half = bbc != null ? bbc.size.y * looseBooks[i].localScale.y * 0.5f : 0.0175f;
                        var lp = looseBooks[i].localPosition;
                        looseBooks[i].localPosition = new Vector3(0.01f, stack + half, i < bookZ.Length ? bookZ[i] : lp.z);
                        stack += half * 2f;
                    }
                    if (vase != null)
                    {
                        // 원기둥 기본 메시 높이 2 × 배율 y → 바닥을 선반 윗면에
                        var vp = vase.localPosition;
                        vase.localPosition = new Vector3(0.01f, shelfTop + vase.localScale.y, vp.z);
                    }
                    log.Add($"맨 위 칸 선반 {shelfTop:0.000}: 아래 판 콜라이더 윗면 {oldTop:0.000}→{shelfTop:0.000}, 책 {looseBooks.Count}권·화병 {(vase != null ? 1 : 0)}개를 칸 안으로");
                }
                else log.Add("맨 위 칸 선반을 못 찾아 책·화병은 위판 위 그대로");
            }
        }

        // 벽시계 (북쪽 벽, TV 왼쪽 위): 원점 = 뒷면 가운데, 앞(문자판) = +Z → 180°. 뒷면을 벽에서 4 mm. 시계 전체를 30° 돌려 2시 50분 (위 Cr2ClockRoll)
        var clockHolder = CrHolder(home, Cr2ClockId, new Vector3(-3.0f, 2.0f, CrN - 0.004f), 180f, Vector3.one, true);
        if (clockHolder != null)
        {
            clockHolder.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(0f, 0f, Cr2ClockRoll);
            log.Add("벽시계 " + CrRetire(home, "Clock", "ClockHandH", "ClockHandM"));
        }

        // 스탠드 에어컨 (북서쪽 구석): 원점 = 바닥 가운데, 앞(통풍구) = +Z → 180°로 방을 본다. 예전 상자 가운데 그대로 (뒤 벽까지 8.5 cm, 서쪽 벽까지 11 cm).
        // 몸통 상자는 콜라이더로 남기고 (충격파 유리 조각이 부딪힌다) 가로·세로를 모델(0.476 × 0.371)에 맞춘다. 그릴 상자는 지운다
        var acHolder = CrHolder(home, Cr2AirConId, new Vector3(-3.45f, 0f, CrN - 0.27f), 180f, Vector3.one, true);
        if (acHolder != null)
        {
            log.Add("에어컨 " + CrRetire(home, "AirCon", "AirConGrille"));
            log.Add(Cr2FitColliderFootprint(home.Find("AirCon"), acHolder, 0f));
        }

        // 사운드바 (TV 아래 TV장 위): 원점 = 바닥 가운데, 앞(그릴) = +Z → 180°. 높이 0.11 (TV 아래 끝 0.785까지 16 cm 남는다)
        if (CrHolder(home, Cr2SoundbarId, new Vector3(CrTvX, Cr2CabinetTop, CrN - 0.2f), 180f, Vector3.one, true) != null)
            log.Add("사운드바 " + CrRetire(home, "Soundbar"));

        // 작은 화분 (TV장 오른쪽 위): 원점 = 화분 바닥 가운데 → TV장 윗면 0.51. 거의 둥글어 앞은 방 쪽(180°)
        if (CrHolder(home, Cr2PlantId, new Vector3(CrTvX + 0.85f, Cr2CabinetTop, CrN - 0.25f), 180f, Vector3.one, true) != null)
            log.Add("화분 " + CrRetire(home, "SmallPot", "SmallPlant"));

        // 사진 액자 (TV장 왼쪽 위, 충격파에 떨어지는 소품 looseProps): 상자(PhotoFrame)의 Transform·콜라이더·기울기는 그대로 두고 (실행 중 그 자리·각도로 되돌린다)
        // 렌더러만 지우고 모델을 그 자식으로 단다. 상자는 앞으로 10° 숙여 있어 그대로 맞추면 받침이 뜬 채 앞으로 쏠린 액자가 된다:
        // 모델은 받침으로 서는 자세(뒤로 2.06°) 그대로 세우고 방을 보게 (상자와 같은 방향 8° + 180°), 판 가운데를 상자 가운데 위·아래 1 cm 안에 두며 바닥은 TV장 윗면에.
        // 떨어지면 모델이 상자와 함께 움직인다. 상자 판과 12° 어긋나 있고, 받침이 판 뒤로 7.8 cm 나오는데 물리 상자는 두께 2 cm라,
        // 뒤로 누우면 받침이 바닥이나 TV장에 최대 약 7 cm 묻힐 수 있다 (앞으로 엎어지면 판 끝이 1.7 cm쯤 뜨거나 묻힌다). 장 2·3에서 액자는 화면 밖이라 보이지 않는다.
        // 받침 크기의 BoxCollider를 하나 더 달면 막을 수 있지만 원래 상자의 떨어지는 동작이 바뀌므로 임성진의 판단을 기다린다
        Transform photo = null;
        foreach (Transform c in home) if (c.name == "PhotoFrame") { photo = c; break; }
        if (photo != null)
        {
            var ph = CrHolder(photo, Cr2PhotoId, Vector3.zero, 0f, Vector3.one, false);
            if (ph != null)
            {
                var fwd = home.InverseTransformDirection(photo.forward);
                float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                ph.rotation = home.rotation * Quaternion.Euler(0f, yaw + 180f, 0f);
                var lp = photo.localPosition;
                var target = home.TransformPoint(new Vector3(lp.x, Cr2CabinetTop + Cr2PhotoPlateCenter.y, lp.z));
                ph.position = target - ph.rotation * Cr2PhotoPlateCenter;
                log.Add("액자 " + CrRetire(home, "PhotoFrame") + $" (모델 방향 {yaw + 180f:0.0}°)");
            }
        }
        if (log.Count > 0) Debug.Log("[GameSceneBuilder] 컷씬 거실 Tripo 2차: " + string.Join(" / ", log));
    }
}
