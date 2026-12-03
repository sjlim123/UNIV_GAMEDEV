using System.Collections.Generic;
using UnityEngine;

// 102동 옥탑 기계실 = 보스 방 (2026-12-01, 사용자 "보스전 진입식으로 해서 다른 공간으로 이동", "옥탑 기계실", "상자를 보스 방 안으로",
// "나갈수 있도록 하되 보스전은 매번 초기화"). 보스전 시험(옥상 걸을 곳 16 m², 물탱크 옆 폭 1.5 m)에서 피할 틈이 없어서 따로 넓은 방을 짓는다.
//  - 옥상: 중계기함이 있던 남쪽 끝(탑 기준 x 9.5, z -5.05)에 철문 틀. 문을 열면 화면이 어두워졌다가 기계실 안으로 (BossRoom, BossRoomDoor)
//  - 기계실: 옥상과 같은 높이(바닥 윗면 22.4)의 먼 곳(x 192~208, z -6~6)에 닫힌 방. 같은 높이라 떨어짐 판정(FallWatch)이 없고, 안개(0.03)에 가려 마당·옥상에서 보이지 않는다
//    안 16×12 m, 천장 4.2 m. FRP 판넬 물탱크 둘·기둥 둘(피할 자리), 승강기 권상기, 배관, 흐린 등과 비상등. 남쪽 벽의 철문으로 다시 옥상으로
//  - 통신 중계기함(RelayCabinet)은 탑에서 떼어 기계실 북쪽 벽으로 옮긴다 (남쪽을 본다). 보스는 그 앞(z 2.8)에 선다
// 난수를 쓰지 않는다 (마당·탑의 배치는 그대로). 내비메시는 Geometry 아래를 굽는 기존 굽기에 같이 들어간다
public static partial class GameSceneBuilder
{
    static readonly Vector3 BossRoomCentre = new Vector3(200f, 22.4f, 0f);
    const float BossRoomHalfX = 8f, BossRoomHalfZ = 6f, BossRoomHeight = 4.2f;

    static void Apt102BossRoom(Transform geo, Transform points)
    {
        // 옥상 지킴이 셋(G8 거대, G9 원거리, G8b 가죽)을 없앤다 (사용자 12-01 "옥상에서 없앰": 싸움은 기계실 웨이브 셋으로 몰아준다).
        // 탑이 다 지은 뒤 지우므로 탑의 난수는 그대로다
        foreach (var gname in new[] { "G8", "G9", "G8b" })
        {
            var gp = points != null ? points.Find(gname) : null;
            if (gp != null) Object.DestroyImmediate(gp.gameObject);
            else Debug.LogWarning("[GameSceneBuilder] Apt102: 옥상 지킴이 " + gname + "이 없다 (이미 빠졌거나 이름이 바뀌었다)");
        }
        var tower = geo.Find("Tower");
        if (tower == null) { Debug.LogError("[GameSceneBuilder] Apt102: 탑이 없어 옥탑 기계실을 짓지 않습니다"); return; }
        int stairSigns = TaExitSignStairs(tower); // 계단실 초록 등 → 비상구 유도등 (TripoExitSign.cs)
        Debug.Log($"[GameSceneBuilder] Apt102: 계단실 비상구 유도등 {stairSigns}곳");
        var cab = tower.Find("RelayCabinet");
        if (cab == null) { Debug.LogError("[GameSceneBuilder] Apt102: 통신 중계기함이 없어 옥탑 기계실을 짓지 않습니다"); return; }

        var c = BossRoomCentre;
        float y = c.y, x0 = c.x - BossRoomHalfX, x1 = c.x + BossRoomHalfX, z0 = c.z - BossRoomHalfZ, z1 = c.z + BossRoomHalfZ, top = y + BossRoomHeight;
        var room = Group("BossRoom", geo, Vector3.zero);
        var br = room.gameObject.AddComponent<BossRoom>();

        // 바닥·벽·천장 (벽 두께 0.3, 바깥쪽에 세운다)
        AptTSlab(room, "Floor", x0 - 0.3f, x1 + 0.3f, z0 - 0.3f, z1 + 0.3f, y);
        AptTBox("Wall_N", room, x0 - 0.3f, x1 + 0.3f, y, top, z1, z1 + 0.3f, M["aptWall"]);
        AptTBox("Wall_S", room, x0 - 0.3f, x1 + 0.3f, y, top, z0 - 0.3f, z0, M["aptWall"]);
        AptTBox("Wall_W", room, x0 - 0.3f, x0, y, top, z0, z1, M["aptWall"]);
        AptTBox("Wall_E", room, x1, x1 + 0.3f, y, top, z0, z1, M["aptWall"]);
        AptTBox("Ceiling", room, x0 - 0.3f, x1 + 0.3f, top, top + 0.3f, z0 - 0.3f, z1 + 0.3f, M["dirty"]);
        AptTNavCut(room, new Vector3(c.x, top + 0.8f, c.z), new Vector3(BossRoomHalfX * 2f + 1.6f, 1.4f, BossRoomHalfZ * 2f + 1.6f)); // 지붕 위에는 내비메시를 굽지 않는다
        // 벽 아래쪽 띠 (오래된 기계실의 회색 걸레받이)
        foreach (var (a, b, za, zb) in new[] { (x0, x1, z1 - 0.02f, z1), (x0, x1, z0, z0 + 0.02f) })
            AptTBox("Skirting", room, a, b, y, y + 0.9f, za, zb, M["steelGrey"], 3f, false);

        // FRP 판넬 물탱크 둘 (피할 자리): 서쪽은 북쪽에, 동쪽은 남쪽에. 판넬 줄눈은 흰 띠
        BossRoomTank(room, new Vector3(c.x - 5f, y, c.z + 1.5f));
        BossRoomTank(room, new Vector3(c.x + 5f, y, c.z - 1.5f));
        // 기둥 둘
        AptTBox("Pillar", room, c.x - 2.8f, c.x - 2.2f, y, top, c.z - 2.8f, c.z - 2.2f, M["aptWall"]);
        AptTBox("Pillar", room, c.x + 2.2f, c.x + 2.8f, y, top, c.z + 2.2f, c.z + 2.8f, M["aptWall"]);
        // 승강기 권상기 (북동 구석)와 제어반 (서쪽 벽)
        AptTBox("Hoist", room, x1 - 2.4f, x1 - 0.2f, y, y + 1.4f, z1 - 1.8f, z1 - 0.2f, M["steelGrey"]);
        AptTBox("HoistDrum", room, x1 - 1.9f, x1 - 0.7f, y + 1.4f, y + 2.0f, z1 - 1.5f, z1 - 0.5f, M["metal"]);
        AptTBox("ControlPanel", room, x0, x0 + 0.5f, y, y + 2.0f, c.z - 4.4f, c.z - 2.6f, M["steelGrey"]);
        AptTBox("ControlPanel", room, x0, x0 + 0.5f, y, y + 2.0f, c.z + 3.0f, c.z + 4.6f, M["steelGrey"]);

        // 배관: 껍데기 패스(Apt102BossRoomShell)가 켜져 있으면 거기서 걸이·플랜지·밸브가 달린 배관으로 짓는다 (못 지으면 그쪽에서 예전 원통을 부른다)
        if (!Apt102BossShell) BossRoomCodePipes(room);

        // 남쪽 벽의 철문 (안쪽 = 옥상으로 나간다)
        BossRoomDoorFrame(room, br, new Vector3(c.x, y, z0), 0f, true);
        // 옥상의 철문 (중계기함이 있던 자리, 북쪽을 본다 = 들어간다)
        var roofDoorPos = tower.TransformPoint(new Vector3(9.5f, y, -5.25f));
        BossRoomDoorFrame(room, br, roofDoorPos, 0f, false); // 기계실 묶음 아래에 둔다 (옥상 자리지만 방과 함께 다룬다)

        // 자리들
        br.insideSpot = Group("InsideSpot", room, new Vector3(c.x, y + 0.05f, z0 + 1.4f));                     // 철문 안쪽, 북쪽을 본다
        br.outsideSpot = Group("OutsideSpot", room, tower.TransformPoint(new Vector3(9.5f, y + 0.05f, -3.9f)));   // 옥상 철문 앞, 북쪽을 본다 (방 묶음이 두 자리를 다 든다)
        br.bossSpot = Group("BossSpot", room, new Vector3(c.x, y + 0.05f, c.z + 2.8f), 180f);                  // 중계기함 앞, 남쪽(문)을 본다
        // 웨이브 자리 (사용자 12-01: 1웨이브 감염자 둘 → 2웨이브 원거리 감염자 셋 → 3웨이브 보스). 모두 방 북쪽, 문(남쪽)을 본다
        var waveAt = new[] { new Vector3(-4f, 0, 4.5f), new Vector3(4f, 0, 4.6f), new Vector3(-6.4f, 0, 5f), new Vector3(0f, 0, 4.4f), new Vector3(6.8f, 0, 2.4f) };
        br.waveSpots = new Transform[waveAt.Length];
        for (int i = 0; i < waveAt.Length; i++) br.waveSpots[i] = Group("WaveSpot" + i, room, new Vector3(c.x + waveAt[i].x, y + 0.05f, c.z + waveAt[i].z), 180f);

        // 통신 중계기함을 기계실 북쪽 벽으로 (남쪽을 본다). 앞의 보상 자리·문짝·불빛 연결은 그대로 따라온다
        cab.SetParent(room, true);
        cab.SetPositionAndRotation(new Vector3(c.x, y, z1 - 0.3f), Quaternion.Euler(0, 180f, 0));
        br.cache = cab.GetComponentInChildren<LootCache>();

        // 불빛: 형광등 셋 (빛은 가운데 하나만: 씬의 빛 한도 20개, Apt102Probe B3) 과 철문 위 붉은 비상등
        foreach (var p in new[] { new Vector3(c.x - 4f, top - 0.1f, c.z - 3f), new Vector3(c.x + 1f, top - 0.1f, c.z + 1f), new Vector3(c.x + 5f, top - 0.1f, c.z + 4f) })
            Box("Lamp", room, p, new Vector3(1.2f, 0.06f, 0.18f), M["bulb"], 1f, false, null, false);
        PointLight("LampLight", room, new Vector3(c.x + 1f, top - 0.4f, c.z + 1f), new Color(1f, 0.86f, 0.62f), 6f, 18f); // 12-03 사용자 "C": 2.4/12 → 6/18 (빌드에서 적이 잘 안 보였다)
        // 철문 위 비상구 유도등 (12-03 사용자: Tripo 모델, 참고 사진). 초록빛이 문 둘레를 비춘다. 모델을 놓지 못하면 예전 붉은 비상등 상자 그대로
        if (TaExitSign(room, new Vector3(c.x, y + 2.52f, z0), 0f, 0.4f))
            PointLight("ExitSignLight", room, new Vector3(c.x, y + 2.15f, z0 + 1.1f), new Color(0.5f, 1f, 0.62f), 2.2f, 8f); // 유도등 바로 앞에 두면 그림이 날아간다: 문 앞 1.1 m, 조금 아래
        else
        {
            Box("EmergencyLamp", room, new Vector3(c.x, y + 2.6f, z0 + 0.08f), new Vector3(0.3f, 0.14f, 0.12f), M["redLamp"], 1f, false, null, false);
            PointLight("EmergencyLight", room, new Vector3(c.x, y + 2.5f, z0 + 0.5f), new Color(1f, 0.2f, 0.15f), 3f, 9f);
        }
        // 상자의 겉모습을 Tripo 모델로 (물탱크·권상기·제어반·철문·형광등, GameSceneBuilder.TripoBossRoom.cs). 방을 다 지은 뒤, 충돌체·이름·자리·빛은 그대로
        // 다른 곳에서 이미 불렀으면 다시 부르지 않는다 (두 번 부르면 모델이 겹쳐 놓인다). 철문 모델은 문짝 아래로 옮긴다 (조준 윤곽선)
        if (!BsTripoPlaced(room)) TaBossRoomModels(room);
        BsDoorOutline(room);
        // 벽·바닥·천장·배관·옥상 출입구의 껍데기 (GameSceneBuilder.Apt102BossRoomShell.cs). 겉모습만: 충돌체·빛·내비메시는 그대로
        Apt102BossRoomShell(room);
        Debug.Log($"[GameSceneBuilder] Apt102: 옥탑 기계실 (보스 방) {x1 - x0:0}×{z1 - z0:0} m, 중계기함을 안으로 옮김, 옥상 철문 {roofDoorPos}");
    }

    // 예전 원통 배관 (천장 아래로 물탱크를 잇는 굵은 관과 벽을 따라가는 관, 판정 없음). 껍데기 패스가 꺼져 있거나 새 배관을 짓지 못했을 때 쓴다
    static void BossRoomCodePipes(Transform room)
    {
        var c = BossRoomCentre;
        float y = c.y, x0 = c.x - BossRoomHalfX, x1 = c.x + BossRoomHalfX, z0 = c.z - BossRoomHalfZ, z1 = c.z + BossRoomHalfZ, top = y + BossRoomHeight;
        var pipes = new List<CombineInstance>();
        float py = top - 0.35f;
        KRod(pipes, new Vector3(x0 + 0.3f, py, c.z + 1.5f), new Vector3(x1 - 0.3f, py, c.z + 1.5f), 0.09f);
        KRod(pipes, new Vector3(c.x - 5f, py, c.z + 1.5f), new Vector3(c.x - 5f, y + 2.6f, c.z + 1.5f), 0.09f);
        KRod(pipes, new Vector3(c.x + 5f, py, c.z - 1.5f), new Vector3(c.x + 5f, y + 2.6f, c.z - 1.5f), 0.09f);
        KRod(pipes, new Vector3(c.x + 5f, py, c.z - 1.5f), new Vector3(c.x + 5f, py, c.z + 1.5f), 0.09f);
        KRod(pipes, new Vector3(x0 + 0.15f, y + 0.4f, z0 + 0.3f), new Vector3(x0 + 0.15f, y + 0.4f, z1 - 0.3f), 0.05f);
        KRod(pipes, new Vector3(x0 + 0.15f, y + 0.4f, z1 - 0.3f), new Vector3(x0 + 0.15f, top - 0.2f, z1 - 0.3f), 0.05f);
        KRod(pipes, new Vector3(x1 - 0.15f, y + 2.8f, z0 + 0.3f), new Vector3(x1 - 0.15f, y + 2.8f, z1 - 2.2f), 0.06f);
        CombineInto(room, "Pipes", pipes, M["steelGrey"]);
    }

    // FRP 판넬 물탱크 2.6×2.6×2.6 (흰 줄눈 띠)
    static void BossRoomTank(Transform room, Vector3 foot)
    {
        const float h = 2.6f, s = 1.3f;
        AptTBox("WaterTankPanel", room, foot.x - s, foot.x + s, foot.y, foot.y + h, foot.z - s, foot.z + s, M["paintBlue"]);
        for (int i = 1; i < 3; i++)
        {
            float yy = foot.y + h * i / 3f;
            AptTBox("TankSeam", room, foot.x - s - 0.02f, foot.x + s + 0.02f, yy - 0.03f, yy + 0.03f, foot.z - s - 0.02f, foot.z + s + 0.02f, M["paintW"], 3f, false);
        }
        AptTBox("TankLeg", room, foot.x - s - 0.05f, foot.x + s + 0.05f, foot.y, foot.y + 0.15f, foot.z - s - 0.05f, foot.z + s + 0.05f, M["steelGrey"], 3f, false);
    }

    // 철문 틀 + 문짝 (문짝에 BossRoomDoor). wallZ = 벽 면, 문은 +z를 본다 (yaw 0). inside면 기계실 안쪽 문
    static void BossRoomDoorFrame(Transform parent, BossRoom br, Vector3 wallFoot, float yaw, bool inside)
    {
        var g = Group(inside ? "ExitDoor" : "MachineRoomDoor", parent, wallFoot, yaw);
        const float w = 1.0f, h = 2.1f;
        if (!inside)
        {
            // 옥상: 난간 앞에 선 작은 출입구 (뒤판 + 지붕턱)
            Box("Back", g, new Vector3(0, 1.3f, 0.05f), new Vector3(w + 0.6f, 2.6f, 0.15f), M["aptWall"], 2f);
            Box("Hood", g, new Vector3(0, 2.66f, 0.35f), new Vector3(w + 0.7f, 0.12f, 0.6f), M["dirty"], 2f);
        }
        float zf = inside ? 0.06f : 0.16f;
        Box("PostL", g, new Vector3(-w / 2f - 0.08f, h / 2f, zf), new Vector3(0.16f, h + 0.1f, 0.2f), M["steelGrey"], 1f);
        Box("PostR", g, new Vector3(w / 2f + 0.08f, h / 2f, zf), new Vector3(0.16f, h + 0.1f, 0.2f), M["steelGrey"], 1f);
        Box("Lintel", g, new Vector3(0, h + 0.08f, zf), new Vector3(w + 0.32f, 0.16f, 0.2f), M["steelGrey"], 1f);
        var leaf = Box("Leaf", g, new Vector3(0, h / 2f, zf + 0.03f), new Vector3(w, h, 0.05f), M["metal"], 1.2f, true, null, false);
        Box("Handle", g, new Vector3(w / 2f - 0.12f, 1.0f, zf + 0.08f), new Vector3(0.04f, 0.18f, 0.04f), M["tire"], 1f, false, null, false);
        Box("Sign", g, new Vector3(0, 1.75f, zf + 0.06f), new Vector3(0.5f, 0.16f, 0.01f), M["blastStripe"], 1f, false, null, false);
        var door = leaf.AddComponent<BossRoomDoor>();
        door.room = br;
        door.inside = inside;
    }
}
