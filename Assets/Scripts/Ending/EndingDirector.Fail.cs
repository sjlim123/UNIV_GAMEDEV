using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 탈출 실패 연출 (2026-12-04, 사용자 11-26 "방공호를 중심으로 카메라가 위로 올라가고, 화면 가득 보이는 수많은 좀비가 방공호 쪽으로 몰려온 뒤 '탈출 실패'").
// 무대는 도시의 방공호 해치 (해치 사거리 -23,-23의 남쪽, 문은 북쪽을 본다).
// ① 고요 (8초): 해치 앞 낮은 곳. 붉은 경광등만 깜빡이고 바람 소리. 멀리서 신음이 들리기 시작하고 안개 속 길 끝에 그림자가 나타난다
// ② 크레인 (12초): 카메라가 해치 위로 솟아올라 사거리를 내려다본다. 네 갈래 길에서 감염자 떼가 방공호로 몰려든다 (약 220명)
// ③ 두드림 (11초): 앞줄이 철문을 두 팔로 두드리고 떼가 방공호를 에워싼다. 경광등이 흔들리고, 어두워진 뒤 철문이 뜯겨 나가는 소리
public partial class EndingDirector
{
    Transform hatchDoor;
    Vector3 doorBase, doorOut, doorRight, junction = new Vector3(-23f, 0f, -23f);
    readonly List<Light> beacons = new List<Light>();
    readonly List<float> beaconBase = new List<float>();
    readonly List<EndingZombie> pounders = new List<EndingZombie>();
    float poundSoundTimer;
    Vector3 failFrom;
    int failShot = -1;
    // 방공호 몸통 (해치 기준 로컬: 문 면이 +z). 블록하우스 약 6.5 × 4.9 m (GameSceneBuilder.KoreaBunker)
    const float BunkerHalfW = 3.4f, BunkerDepth = 5.2f;

    IEnumerator PrepareFail()
    {
        var exit = FindAnyObjectByType<CityExit>();
        if (exit != null)
        {
            hatchDoor = exit.transform;
            doorOut = Vector3.ProjectOnPlane(hatchDoor.forward, Vector3.up).normalized;
            doorBase = hatchDoor.position;
            doorBase.y = EndingRun.GroundY(doorBase + doorOut * 1.2f, 0f);
            var hatch = hatchDoor.parent != null ? hatchDoor.parent : hatchDoor;
            foreach (var l in hatch.GetComponentsInChildren<Light>(true))
            {
                if (l.color.r <= 0.6f || l.color.g >= 0.4f) continue;
                // 경광등의 깜빡임 스크립트는 끄고 연출이 직접 깜빡인다 (둘이 매 프레임 세기를 다투지 않게)
                var fl = l.GetComponent<FlickerLight>();
                beaconBase.Add(fl != null ? fl.baseIntensity : l.intensity);
                if (fl != null) fl.enabled = false;
                beacons.Add(l);
            }
        }
        else
        {
            doorBase = new Vector3(-23f, 0f, -25f);
            doorOut = Vector3.forward;
        }
        doorRight = Vector3.Cross(Vector3.up, doorOut);
        lookFog = fogDensity;
        yield return SpawnHorde();
    }

    // 방공호 둘레의 설 자리: 문 앞 부채꼴(앞줄은 문을 두드린다)과 몸통 옆·뒤 두세 줄
    List<Vector3> frontSlots = new List<Vector3>(), ringSlots = new List<Vector3>();

    void BuildSlots()
    {
        var face = doorBase + doorOut * 0.05f;
        for (int row = 0; row < 12; row++)
        {
            float r = 0.75f + row * 0.72f;
            int n = Mathf.Max(3, Mathf.RoundToInt((Mathf.PI * 0.75f * r) / 0.78f));
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(-70f, 70f, n == 1 ? 0.5f : i / (float)(n - 1));
                var dir = Quaternion.AngleAxis(a, Vector3.up) * doorOut;
                var p = face + dir * r;
                // 문 앞(몸통 폭 안쪽)이 아니면 몸통 앞면보다 앞에
                frontSlots.Add(p + new Vector3(Mathf.Sin(i * 7.1f + row) * 0.12f, 0, Mathf.Cos(i * 3.3f + row) * 0.12f));
            }
        }
        // 옆·뒤: 몸통 바깥 0.7 m부터 세 줄
        for (int row = 0; row < 3; row++)
        {
            float off = 0.7f + row * 0.75f;
            for (float d = -BunkerDepth - off; d <= -0.3f; d += 0.8f)
            {
                ringSlots.Add(doorBase + doorRight * (BunkerHalfW + off) + doorOut * d);
                ringSlots.Add(doorBase - doorRight * (BunkerHalfW + off) + doorOut * d);
            }
            for (float w = -BunkerHalfW - off; w <= BunkerHalfW + off; w += 0.8f)
                ringSlots.Add(doorBase + doorRight * w - doorOut * (BunkerDepth + off));
        }
    }

    IEnumerator SpawnHorde()
    {
        BuildSlots();
        var rnd = new System.Random(1004);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        int seed = 9100, made = 0;
        var used = new bool[frontSlots.Count];
        var usedRing = new bool[ringSlots.Count];
        // 길 갈래: 방향과 수. 뒤(남쪽) 갈래는 몸통 옆·뒤를 에워싼다
        var arms = new[] { (doorOut, 78, true), (doorRight, 52, true), (-doorRight, 52, true), (-doorOut, 38, false) };
        var spawns = new List<(Vector3 pos, bool front)>();
        foreach (var (dir, count, front) in arms)
        {
            var side = Vector3.Cross(Vector3.up, dir);
            for (int i = 0; i < count; i++)
            {
                float dist = Mathf.Lerp(13f, 72f, Mathf.Pow((float)rnd.NextDouble(), 0.8f));
                float lat = rnd.NextDouble() < 0.78 ? R(-5.6f, 5.6f) : R(6.2f, 8.8f) * (rnd.NextDouble() < 0.5 ? -1f : 1f);
                var basePt = front ? junction : doorBase - doorOut * (BunkerDepth * 0.5f);
                var pos = basePt + dir * (dist + (front ? 0f : 4f)) + side * lat;
                spawns.Add((pos, front));
            }
        }
        // 가까운 감염자부터, 방공호에 가까운 빈자리 몇 개 가운데 자기에게 가장 가까운 곳을 잡는다
        // (그냥 가장 가까운 빈자리를 고르면 먼저 온 무리가 바깥 줄을 차지해, 문 앞자리는 가장 늦게 오는 감염자 몫이 되었다)
        spawns.Sort((a, b) => Vector3.Distance(a.pos, doorBase).CompareTo(Vector3.Distance(b.pos, doorBase)));
        var frontOrder = new List<int>(); for (int i = 0; i < frontSlots.Count; i++) frontOrder.Add(i);
        frontOrder.Sort((a, b) => Vector3.Distance(frontSlots[a], doorBase).CompareTo(Vector3.Distance(frontSlots[b], doorBase)));
        var ringOrder = new List<int>(); for (int i = 0; i < ringSlots.Count; i++) ringOrder.Add(i);
        ringOrder.Sort((a, b) => Vector3.Distance(ringSlots[a], doorBase).CompareTo(Vector3.Distance(ringSlots[b], doorBase)));
        int pounding = 0;
        foreach (var (pos, front) in spawns)
        {
            var slots = front ? frontSlots : ringSlots;
            var taken = front ? used : usedRing;
            var order = front ? frontOrder : ringOrder;
            int best = -1, seen = 0;
            float bestD = float.MaxValue;
            foreach (int i in order)
            {
                if (taken[i]) continue;
                float dd = (slots[i] - pos).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = i; }
                if (++seen >= 6) break;
            }
            if (best < 0) continue;
            taken[best] = true;
            var to = slots[best] - pos; to.y = 0;
            bool near = Vector3.Distance(pos, doorBase) < 22f;
            var z = AddZombie(pos, Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to.normalized : doorOut, Vector3.up).eulerAngles.y, near, seed++);
            bool pound = front && Vector3.Distance(slots[best], doorBase) < 1.0f && pounding < 5;
            if (pound) pounding++;
            float speed = z.kind == ZombieKind.Heavy ? R(0.9f, 1.2f) : R(1.15f, 1.95f);
            if (rnd.NextDouble() < 0.12) speed = R(2.4f, 3.0f); // 몇몇은 달려온다
            if (pound) speed = Mathf.Max(speed, 1.7f);
            z.WalkTo(slots[best], speed, pound ? EndingZombie.Act.Pound : EndingZombie.Act.Idle);
            z.arriveRadius = 0.35f;
            z.chase = rnd.NextDouble() < 0.55;
            z.face = hatchDoor != null ? hatchDoor.position : doorBase;
            z.act = EndingZombie.Act.Idle; // 연출이 시작되면 걷기 시작한다 (BeginFail)
            if (pound) pounders.Add(z);
            made++;
            if (made % 5 == 0) yield return null;
        }
        Debug.Log($"[EndingDirector] 탈출 실패 연출 감염자 {made}명 (문 두드림 {pounding})");
    }

    void BeginFail()
    {
        failShot = 0;
        voiceRate = 0.5f;
        // 모두 처음부터 걷는다 (먼 무리는 안개 속에서 다가온다)
        foreach (var z in crowd) if (z != null) z.act = EndingZombie.Act.Walk;
        camPos = doorBase + doorOut * 6.6f + doorRight * 2.7f + Vector3.up * 1.05f;
        camLook = doorBase + Vector3.up * 1.3f + doorOut * 0.4f;
        camFov = 38f;
        handheld = 0.5f;
        failFrom = camPos;
        windVol = 0.42f;
    }

    void UpdateFail(float dt)
    {
        float t = clock;
        if (failShot == 0 && t > 8f) { failShot = 1; failFrom = doorBase + doorOut * 3.5f + Vector3.up * 3.2f; camPos = failFrom; }
        if (failShot == 1 && t > 20f) { failShot = 2; failFrom = camPos; }
        switch (failShot)
        {
            case 0:
            {
                // 고요: 문을 향해 아주 천천히 다가간다. 멀리 신음이 커진다
                float k = Smooth(t / 8f);
                camPos = Vector3.Lerp(failFrom, doorBase + doorOut * 5.2f + doorRight * 2.1f + Vector3.up * 1.0f, k);
                camLook = doorBase + Vector3.up * 1.3f + doorOut * 0.4f;
                voiceRate = Mathf.Lerp(0.3f, 1.4f, Smooth(t / 7f));
                break;
            }
            case 1:
            {
                // 크레인: 해치 위로 솟아올라 사거리 전체를 내려다본다 (안개가 엷어져 네 갈래 길 끝까지 보인다)
                float k = Smooth((t - 8f) / 12f);
                camPos = Vector3.Lerp(failFrom, junction + doorOut * 13f + doorRight * 9f + Vector3.up * 40f, k);
                camLook = Vector3.Lerp(doorBase + Vector3.up * 1.6f, junction - doorOut * 2.5f, Smooth((t - 8f) / 7f));
                camFov = Mathf.Lerp(38f, 52f, k);
                handheld = 0.35f;
                lookFog = Mathf.Lerp(fogDensity, 0.017f, Smooth((t - 8f) / 5f));
                voiceRate = Mathf.Lerp(1.4f, 4.5f, k);
                rumbleVol = Mathf.Lerp(0f, 0.3f, k);
                break;
            }
            case 2:
            {
                // 두드림: 내려오며 문을 본다. 앞줄이 철문을 두드리고, 경광등이 흔들린다. 27.5초에 어두워진다
                float k = Smooth((t - 20f) / 6f);
                var orbit = Quaternion.AngleAxis((t - 20f) * 2.2f, Vector3.up);
                var goal = doorBase + orbit * (doorOut * 9.5f + doorRight * 4.5f) + Vector3.up * 6.5f;
                camPos = Vector3.Lerp(failFrom, goal, k);
                camLook = Vector3.Lerp(junction - doorOut * 2.5f, doorBase + Vector3.up * 1.2f, k);
                camFov = Mathf.Lerp(52f, 44f, k);
                handheld = 0.55f;
                lookFog = Mathf.Lerp(0.017f, 0.022f, k);
                voiceRate = 5f;
                rumbleVol = 0.3f;
                if (t > 27.5f) Finish(2.4f);
                break;
            }
        }
        if (!finishing) Pounding(dt); // 어두워지는 동안·문이 뜯기는 소리 위로는 두드리지 않는다
        Beacon(t);
    }

    // 문을 두드리는 소리: 두드리는 감염자의 팔이 내려오는 박자에 쇳소리 (1초에 여섯 번 넘게 겹치지 않게)
    void Pounding(float dt)
    {
        poundSoundTimer -= dt;
        foreach (var z in pounders)
        {
            if (z == null || !z.PoundHitThisFrame(dt) || poundSoundTimer > 0f) continue;
            poundSoundTimer = 0.16f;
            var at = (hatchDoor != null ? hatchDoor.position : doorBase + Vector3.up) + doorRight * Random.Range(-0.5f, 0.5f);
            var clip = Random.value < 0.3f ? EffectAudio.Slam() : ProceduralAudio.Clang();
            if (clip != null) ProceduralAudio.PlayAt(clip, at, Random.Range(0.45f, 0.75f), Random.Range(0.55f, 0.75f), 1f, 60f);
            if (failShot == 2) shake = Mathf.Max(shake, 0.05f);
        }
    }

    void Beacon(float t)
    {
        for (int i = 0; i < beacons.Count; i++)
        {
            if (beacons[i] == null) continue;
            float flick = failShot == 2 && Mathf.PerlinNoise(t * 7f, i) > 0.62f ? 0.15f : 1f;
            beacons[i].intensity = beaconBase[i] * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 2.6f))) * flick;
        }
    }

    // 어두워진 뒤: 철문이 뜯겨 나가는 소리와 떼의 울부짖음 (끝 화면 전에)
    IEnumerator FailAftermath()
    {
        var door = EffectAudio.Interact("steel_door");
        if (door != null) ProceduralAudio.Play2D(door, 0.85f, 0.8f);
        yield return new WaitForSecondsRealtime(0.5f);
        var roar = EffectAudio.EnemyVoice(ZombieKind.Heavy, "roar") ?? ZombieVoices.Alert();
        if (roar != null) ProceduralAudio.Play2D(roar, 0.7f, 0.85f);
        var groan = ZombieVoices.Alert();
        if (groan != null) ProceduralAudio.Play2D(groan, 0.55f, 0.92f);
        yield return new WaitForSecondsRealtime(1.8f);
    }
}
