using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 인트로 컷씬 거실 3종 (2026-12-11 Tripo 웹 스튜디오 H3.5 프리뷰, 임성진 "거실 3종 먼저" — 계획의 2차에서 남은 스탠드 조명·큰 화분·거실 탁자.
// 앞서 임성진이 "해당 작업 저에게 묻지 말고 모든 작업 쭉 작업후 … 영상으로"라고 맡겨, 그림 후보는 AI(Claude)가 추천한 것을 그대로 썼다). 작업 번호 Docs/맵모델링_미리보기/26_컷씬_장소/거실3종_작업번호.md
// 모두 Blender에서 실제 크기로 손봤고 앞 = +Z (각 모델 폴더 SOURCE.md). 그래서 배율은 1, 돌림은 놓을 때만 준다. 1·2차(GameSceneBuilder.TripoCutsceneRoom.cs, …Room2.cs)와 같은 방식:
//  - 메뉴 하나가 세 모델의 품질별 판 넷(Q0~Q3)과 재질 넷(M_TR_{id}_q0..q3)을 만든다 (1차의 CrBuildOne을 같이 쓴다). 컷씬 씬 생성 전에 한 번
//  - 놓기: Cs3LivingModels (CsBuildApartment 끝, 2차 Cs2LivingModels 다음). 모델이 없으면 그 물건은 예전 상자 그대로
//  - 코드가 참조하거나 움직이는 것(탁자 위 컵·잡지·과일 = 떨어지는 소품)은 남기고 겉모습만 바꾼다. 콜라이더가 있는 상자는 렌더러만 지워 안 보이는 콜라이더로 남기고 (CrRetire), 없는 상자는 지운다
//  - 큰 화분의 구 잎 여섯 개는 지어진 뒤에 지운다: 잎 반복문의 R()은 씬 전체가 함께 쓰는 난수를 쓰므로 그 호출은 그대로 둔다 (없애면 창밖 건물·거리 배치가 바뀐다)
public static partial class GameSceneBuilder
{
    const string Cr3LampId = "apt_floor_lamp_01", Cr3PlantId = "apt_big_plant_01", Cr3TableId = "apt_living_table_01";
    static readonly string[] Cr3Ids = { Cr3LampId, Cr3PlantId, Cr3TableId };
    // 낮음·중간·높음 목표 삼각형 수 (매우 높음 = Blender 판 그대로 5.5만~5.9만). 가구는 1·2차 값에서 시작해 12-11 품질 사진(Docs/맵모델링_미리보기/26_컷씬_장소/품질단계/)을 보고 정했다
    static readonly Dictionary<string, int[]> Cr3Targets = new Dictionary<string, int[]>
    {
        { Cr3LampId,  new[] { 1500, 4000, 12000 } },
        // 잎이 두께 있는 닫힌 껍질 수백 장이라 가구보다 넉넉히. 낮음 4,000은 줄인 몫이 잎에 몰려 화분 옆면이 우그러졌다 (12-11 품질 사진)
        { Cr3PlantId, new[] { 6000, 10000, 20000 } },
        { Cr3TableId, new[] { 2000, 4000, 12000 } },
    };
    // 새로 구워야 반듯한 판 (12-11 품질 사진으로 정함)
    static readonly Dictionary<string, int[]> Cr3Rebake = new Dictionary<string, int[]>
    {
        { Cr3LampId,  new[] { 1, 2 } }, // 이음매 지키기 4,000·12,000은 갓에 검은 구김 줄이 생기고 아래 테두리가 물결졌다 (새로 구운 낮음은 반듯했다)
        { Cr3TableId, new[] { 2 } },    // 이음매 지키기 12,000은 상판 가장자리와 다리가 들쭉날쭉했다
    };

    // 거실 좌표 (GameSceneBuilder.CutsceneScene.cs CsBuildApartment와 같은 값): 탁자 가운데 (CrSofaX, 0.62), 스탠드 조명 (-2.85, -0.95), 큰 화분 (3.35, 2.55)
    const float Cr3TableZ = 0.62f, Cr3LampX = -2.85f, Cr3LampZ = -0.95f, Cr3PlantX = 3.35f, Cr3PlantZ = 2.55f;
    // 탁자 모델을 코드 상판 자리에서 비켜 두는 만큼: 모델 다리는 상판 모서리에 있어 (코드 다리는 5 cm 안쪽) 사람이 일어선 자리(StandSpot)에서 돌아설 때
    // 오른발 앞끝이 오른쪽 앞 다리 모서리에 3 mm 묻혔다 (12-11 플레이 측정, 장 2 시작 1~3.4초). 1.5 cm 왼쪽(-x)·1 cm 안쪽(+z)으로 옮겨 약 1 cm 띄운다
    static readonly Vector3 Cr3TableShift = new Vector3(-0.015f, 0f, 0.01f);

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (컷씬 거실 3종: 스탠드 조명·큰 화분·거실 탁자)")]
    static void Cr3BuildAll()
    {
        foreach (var id in Cr3Ids) CrBuildOne(id);
    }

    // 거실 세 가지. CsBuildApartment가 다 지은 뒤(2차 Cs2LivingModels 다음) 부른다 (home = 거실 묶음)
    static void Cs3LivingModels(Transform home, CutsceneDirector d)
    {
        if (home == null) return;
        var log = new List<string>();

        // 거실 탁자: 원점 = 바닥 가운데, 긴 쪽 = X, 윗면 0.420 (Blender에서 윗면 꼭짓점을 한 평면으로) = 코드 상판 윗면. 앞뒤 대칭이라 돌리지 않는다.
        // 상판 상자(TableTop)는 콜라이더로 남긴다: 컵·잡지·과일(떨어지는 소품, 자리 그대로)이 그 위 0.42에 얹혀 있다. 다리 상자 넷은 콜라이더가 없어 지운다.
        // 모델은 Cr3TableShift만큼 비켜 두고, 남긴 상판 콜라이더의 윗면·가로·세로를 모델 상판에 맞춘다 (떨어지는 소품이 보이는 모서리에서 떨어지게)
        var tableHolder = CrHolder(home, Cr3TableId, new Vector3(CrSofaX, 0f, Cr3TableZ) + Cr3TableShift, 0f, Vector3.one, true);
        if (tableHolder != null)
        {
            log.Add("탁자 " + CrRetire(home, "TableTop", "TableLeg"));
            Transform top = null;
            foreach (Transform c in home) if (c.name == "TableTop") { top = c; break; }
            log.Add("콜라이더 " + Cr2FitColliderTop(top, tableHolder, 0.01f));
            log.Add(Cr2FitColliderFootprint(top, tableHolder, 0.005f));
        }

        // 스탠드 조명 (소파 왼쪽 뒤 구석): 원점 = 받침 바닥 가운데, 높이 1.74 (갓 윗면 = 코드 원통 갓 윗면). 둥근 꼴이라 앞은 방 쪽(180°).
        // 받침·기둥·갓 원기둥은 콜라이더가 없어 지운다. 갓은 지름 0.398로 코드(0.36)보다 조금 크다. 갓이 x -3.05~-2.65라 소파 모델(x -2.47부터)까지 18 cm 남는다
        if (CrHolder(home, Cr3LampId, new Vector3(Cr3LampX, 0f, Cr3LampZ), 180f, Vector3.one, true) != null)
            log.Add("스탠드 조명 " + CrRetire(home, "LampBase", "LampPole", "LampShade"));

        // 큰 화분 (창 오른쪽 구석): 원점 = 화분 바닥 가운데, 화분 지름 0.42, 잎까지 1.46. 앞 = 방 쪽(180°).
        // 화분 원기둥·구 잎 여섯 개는 콜라이더가 없어 지운다 (잎 반복문의 난수 호출은 위에서 이미 끝났다). 잎 퍼짐 x 2.98~3.72 · z 2.10~3.00 (동쪽 벽 3.8, 창틀 3.2)
        if (CrHolder(home, Cr3PlantId, new Vector3(Cr3PlantX, 0f, Cr3PlantZ), 180f, Vector3.one, true) != null)
            log.Add("큰 화분 " + CrRetire(home, "Pot", "Leaves"));

        if (log.Count > 0) Debug.Log("[GameSceneBuilder] 컷씬 거실 Tripo 3종: " + string.Join(" / ", log));
    }
}
