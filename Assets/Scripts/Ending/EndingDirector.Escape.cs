using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 탈출 성공 연출 (2026-12-04). 트럭은 정비소 마당 남서쪽 틈으로 나와 해치 사거리에서 북쪽 길(x ≈ -20.5, 오른쪽 차로)로 꺾어
// 북쪽 끝 사거리(z ≈ 66.5)에서 동쪽으로, 다시 북쪽 검문소의 철조망을 뚫고 북쪽 벽의 터널(빌더가 '엔딩에 쓸 자리'로 남겨 둔 곳)로 들어간다.
// 장면: ① 출발 (해치 사거리 길가에서 본다: 전조등이 카메라를 쓸고 지나간다) ② 추격 (트럭 뒤 위에서 따라간다: 길가의 감염자들이 달려든다)
// ③ 크레인 (북쪽 사거리 위로 솟아오르며 도시 곳곳에서 감염자 떼가 불빛을 쫓아 몰려드는 것을 본다. 트럭은 철조망을 뚫고 터널로, 떼는 검문소에서 멈춘다)
// ④ 새벽 (터널 속 불빛이 사라진 뒤 도시 위로 날이 밝는다). 트럭 길·감염자 자리는 도시 빌더의 좌표(길 가운데 ±69·±23, 해치 -23,-26.5, 터널 20,78.5)를 쓴다
public partial class EndingDirector
{
    // 트럭이 지나는 점 (월드 xz). 첫 점은 트럭이 서 있는 자리로 바꾼다
    static readonly Vector2[] EscapeRoute =
    {
        new Vector2(-6.65f, -3.95f),  // 0 정비소 (보닛이 서쪽)
        new Vector2(-9.3f, -4.5f),    // 1 서쪽으로 나가며 왼쪽으로 꺾기 시작 (작업등은 감춘다)
        new Vector2(-10.9f, -7.3f),   // 2 지붕 기둥 사이
        new Vector2(-11.1f, -11.6f),  // 3 남쪽 울타리 틈 (마당 간판 기둥과 전봇대 사이)
        new Vector2(-12.4f, -18.0f),  // 4 길로 내려선다
        new Vector2(-16f, -22f),      // 5 서쪽 (불 붙은 드럼통 남쪽으로 비켜)
        new Vector2(-22.8f, -21f),    // 6 해치 문 앞을 지나 북쪽으로
        new Vector2(-22.4f, -12f),    // 7
        new Vector2(-20.6f, 2f),      // 8 북쪽 길 오른쪽 차로로
        new Vector2(-20.5f, 22f),     // 9 가운데 사거리
        new Vector2(-20.5f, 40f),     // 10
        new Vector2(-20.5f, 58f),     // 11
        new Vector2(-20.2f, 62f),     // 12 (구간 길이를 고르게: 곡선이 한쪽으로 쏠리지 않게)
        new Vector2(-18.2f, 64.8f),   // 13 북쪽 사거리에서 동쪽으로
        new Vector2(-10f, 66.4f),     // 14 동쪽 길 (오른쪽 차로)
        new Vector2(10f, 66.5f),      // 15
        new Vector2(17.8f, 66.8f),    // 16 검문소 앞에서 북쪽으로
        new Vector2(20.2f, 70.5f),    // 17 철조망 (모래주머니 사이)
        new Vector2(20.2f, 78.5f),    // 18 터널 입구
        new Vector2(20.2f, 89f),      // 19 터널 속에서 선다
    };
    // 점마다 목표 속도 (m/s)
    static readonly float[] EscapeSpeed = { 0f, 3.2f, 4.2f, 5f, 6f, 6.5f, 5.5f, 8f, 11f, 13.5f, 13f, 11f, 8f, 7.5f, 9f, 11f, 7f, 6.5f, 6f, 0f };

    class Route
    {
        public readonly List<Vector3> pts = new List<Vector3>();
        public readonly List<float> len = new List<float>();
        public readonly List<float> wpS = new List<float>(); // 점마다 길 위 거리
        public float Length => len[len.Count - 1];

        public Route(Vector2[] wp)
        {
            // Catmull-Rom 곡선을 0.2 m 간격으로
            for (int i = 0; i < wp.Length - 1; i++)
            {
                Vector2 p0 = wp[Mathf.Max(0, i - 1)], p1 = wp[i], p2 = wp[i + 1], p3 = wp[Mathf.Min(wp.Length - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(p1, p2) / 0.2f));
                if (i == 0) Add(p1, true);
                else wpS.Add(len[len.Count - 1]);
                for (int k = 1; k <= n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    var p = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    Add(p, false);
                }
            }
            wpS.Add(len[len.Count - 1]);
        }

        void Add(Vector2 p, bool first)
        {
            var v = new Vector3(p.x, 0, p.y);
            if (first) { pts.Add(v); len.Add(0); wpS.Add(0); return; }
            len.Add(len[len.Count - 1] + Vector3.Distance(pts[pts.Count - 1], v));
            pts.Add(v);
        }

        public Vector3 At(float s, out Vector3 tangent)
        {
            s = Mathf.Clamp(s, 0, Length);
            int lo = 0, hi = len.Count - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (len[m] <= s) lo = m; else hi = m; }
            float seg = Mathf.Max(1e-4f, len[hi] - len[lo]);
            tangent = (pts[hi] - pts[lo]).normalized;
            return Vector3.Lerp(pts[lo], pts[hi], (s - len[lo]) / seg);
        }

        public float SpeedAt(float s, float[] speeds)
        {
            for (int i = 0; i < wpS.Count - 1; i++)
                if (s <= wpS[i + 1]) return Mathf.Lerp(speeds[i], speeds[i + 1], Mathf.InverseLerp(wpS[i], wpS[i + 1], s));
            return speeds[speeds.Length - 1];
        }

        // 길 위 s 둘레의 매끈한 방향: 앞뒤 h m 두 점을 잇는다 (0.2 m 토막의 방향을 그대로 쓰면 굽은 길에서 몸이 토막마다 툭툭 꺾였다)
        public Vector3 Dir(float s, float h = 1.2f)
        {
            var a = At(s - h, out var ta);
            var b = At(s + h, out _);
            var d = b - a;
            return d.sqrMagnitude > 1e-6f ? d.normalized : ta;
        }

        // 방향 변화 (도/m): 앞바퀴를 꺾는 정도. 앞뒤 1.5 m의 매끈한 방향으로 잰다
        public float Curvature(float s)
        {
            return Vector3.SignedAngle(Dir(s - 1.5f), Dir(s + 1.5f), Vector3.up) / 3f;
        }
    }

    // 감염자 하나의 추격 상태
    class Chaser
    {
        public EndingZombie z;
        public int mode;          // 0 서 있음 · 1 처음부터 걷는 중 · 2 쫓음 · 3 포기
        public float trigger = 14f, speed = 3f, giveUp = 20f, side;
        public Vector3 home;      // 포기한 뒤 멈춰 설 곳 (없으면 그 자리)
        public bool toCheckpoint; // 북쪽 검문소로 몰려가 멈춘다
        public Vector3 goalS;      // 쫓는 목표 (부드럽게 따라간다: 매 프레임 튀면 몸이 떨었다)
        public bool goalSet;
    }

    Route route;
    EndingTruck etruck;
    float truckS, truckV, truckYaw;
    bool truckGo, truckStopped, wireCut, tunnelEntered;
    float stopClock = -1f, e3Start = -1f;
    readonly List<Chaser> chasers = new List<Chaser>();
    readonly List<Renderer> wire = new List<Renderer>();
    int escShot;
    Vector3 shotCamFrom;
    float sCut1, sCut2, sWire, sTunnel;
    Vector3 checkpoint = new Vector3(20.04f, 0f, 70.5f);
    Vector3 tunnelMouth = new Vector3(20.2f, 0f, 78.5f);

    IEnumerator PrepareEscape()
    {
        etruck = EndingTruck.Instance;
        if (etruck == null) etruck = EndingTruck.Prepare(FindAnyObjectByType<TruckSite>());
        var wp = (Vector2[])EscapeRoute.Clone();
        if (etruck != null)
        {
            var p = etruck.transform.position;
            var f = etruck.transform.forward;
            wp[0] = new Vector2(p.x, p.z);
            wp[1] = new Vector2(p.x + f.x * 2.8f, p.z + f.z * 2.8f) + new Vector2(-0.2f, -0.55f);
        }
        route = new Route(wp);
        sCut1 = route.wpS[8] + 4f;                   // 북쪽 길에 들어서 조금 간 뒤 → 추격
        sCut2 = route.wpS[11] - 6f;                   // 북쪽 사거리 앞 → 크레인
        sWire = route.wpS[17] - 0.6f;
        sTunnel = route.wpS[18];
        if (etruck != null)
        {
            truckYaw = etruck.transform.eulerAngles.y;
            etruck.SetLights(1f);
        }
        ClearRoute();
        FindWire();
        // 새벽 하늘 (Skybox/Procedural: 인트로 컷씬 하늘과 같은 셰이더라 빌드에 들어 있다)
        var sh = Shader.Find("Skybox/Procedural");
        if (sh != null)
        {
            sky = new Material(sh) { name = "EndingDawnSky" };
            sky.SetFloat("_SunSize", 0.04f);
            sky.SetFloat("_SunSizeConvergence", 5f);
            sky.SetFloat("_AtmosphereThickness", 1.35f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
            sky.SetColor("_GroundColor", fogColor);
            sky.SetFloat("_Exposure", 0f);
        }
        yield return SpawnEscapeCrowd();
    }

    // 트럭 길 위의 부서진 차·잔해·바리케이드·잡동사니를 감춘다 (길 가운데 ±2.8 m, 높이 3 m 아래, 작은 물건만: 건물·울타리·땅은 그대로)
    void ClearRoute()
    {
        int hidden = 0;
        var keep = new HashSet<Transform>();
        if (etruck != null) keep.Add(etruck.transform);
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            var b = r.bounds;
            if (b.size.x > 7f || b.size.z > 7f || b.size.y > 4.5f || b.max.y < 0.25f || b.min.y > 3f) continue;
            if (!IsClutter(r.transform)) continue;
            if (etruck != null && r.transform.IsChildOf(etruck.transform)) continue;
            if (!NearRoute(b, 2.8f)) continue;
            r.enabled = false;
            foreach (var c in r.GetComponentsInParent<Collider>()) c.enabled = false;
            hidden++;
        }
        Debug.Log($"[EndingDirector] 트럭 길에서 감춘 물건 {hidden}개");
    }

    // 길 위 잡동사니인가: 이름에 이런 말이 든 것만 (부서진 차·잔해·바리케이드·드럼통·폴리헤이븐 소품)
    static readonly string[] ClutterWords = { "wreck", "rubble", "barrier", "barricade", "junk", "debris", "trash", "cone", "tire", "crate", "pallet", "cart", "scrap", "sack", "worklamp", "bollard", "drum" };
    static bool IsClutter(Transform t)
    {
        for (int i = 0; i < 5 && t != null; i++, t = t.parent)
        {
            if (t.name.Contains("FireBarrel")) return false; // 불 붙은 드럼통은 남긴다 (길이 비켜 간다)
            var n = t.name.ToLowerInvariant();
            foreach (var w in ClutterWords) if (n.Contains(w)) return true;
        }
        return false;
    }

    bool NearRoute(Bounds b, float r)
    {
        var c = new Vector3(b.center.x, 0, b.center.z);
        float ext = Mathf.Max(b.extents.x, b.extents.z);
        for (int i = 0; i < route.pts.Count; i += 4)
            if ((route.pts[i] - c).sqrMagnitude < (r + ext) * (r + ext)) return true;
        return false;
    }

    // 검문소의 철조망 (트럭이 뚫고 지나가면 감춘다)
    void FindWire()
    {
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var b = r.bounds;
            if (Mathf.Abs(b.center.x - checkpoint.x) > 3f || Mathf.Abs(b.center.z - checkpoint.z) > 1.5f) continue;
            for (var t = r.transform; t != null; t = t.parent)
                if (t.name.Contains("Wire")) { wire.Add(r); break; }
        }
    }

    IEnumerator SpawnEscapeCrowd()
    {
        int seed = 4100, made = 0;
        System.Func<Vector3, float, bool, Chaser> add = (pos, yaw, near) =>
        {
            var z = AddZombie(pos, yaw, near, seed++);
            var c = new Chaser { z = z, home = pos, side = Random.value < 0.5f ? -1f : 1f, speed = Random.Range(2.6f, 3.5f) };
            z.act = EndingZombie.Act.Idle;
            chasers.Add(c);
            made++;
            return c;
        };
        var rnd = new System.Random(77);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        // A: 해치 사거리 둘레 (첫 장면 카메라 가까이)
        var a = new[] { new Vector2(-26.5f, -19.5f), new Vector2(-28.4f, -22.6f), new Vector2(-17.5f, -28.6f), new Vector2(-11.5f, -27.4f), new Vector2(-27.6f, -14.8f), new Vector2(-24.8f, -32.2f), new Vector2(-8.4f, -25.6f), new Vector2(-30.5f, -26f) };
        foreach (var p in a) { var c = add(new Vector3(p.x, 0, p.y), R(0, 360), true); c.trigger = 16f; c.giveUp = 18f; }
        yield return null;
        // B: 북쪽 길 양쪽 인도와 왼쪽 차로 (z -8 ~ 58)
        for (float z = -6f; z < 58f; z += R(3.2f, 5.2f))
        {
            float x = rnd.NextDouble() < 0.45 ? R(-30f, -26.8f) : rnd.NextDouble() < 0.6 ? R(-17.2f, -15.8f) : R(-26.4f, -24.4f);
            var c = add(new Vector3(x, 0, z), R(0, 360), Mathf.Abs(z - 20f) < 8f);
            c.trigger = R(10f, 16f);
            if (made % 4 == 0) yield return null;
        }
        // C: 가운데 사거리 옆길에서 걸어 나오는 무리
        for (int i = 0; i < 14; i++)
        {
            bool west = i % 2 == 0;
            var pos = new Vector3(west ? R(-46f, -32f) : R(-12f, -2f), 0, R(19f, 27f));
            var c = add(pos, west ? 90f : -90f, false);
            c.mode = 1;
            c.z.WalkTo(new Vector3(west ? R(-27f, -24.5f) : R(-18.4f, -16.2f), 0, R(18f, 28f)), R(1.1f, 1.7f)); // 자기 쪽 인도까지 (트럭 차로를 건너지 않게)
            c.trigger = 18f;
            if (i % 4 == 0) yield return null;
        }
        // D: 북쪽 끝 길과 검문소 둘레 (트럭을 쫓아 검문소까지 몰려가 멈춘다)
        for (int i = 0; i < 26; i++)
        {
            var pos = i < 14 ? new Vector3(R(-12f, 12f), 0, rnd.NextDouble() < 0.5 ? R(71.5f, 74f) : R(59f, 62.5f)) : new Vector3(R(6f, 30f), 0, R(55f, 64f));
            var c = add(pos, R(0, 360), false);
            c.toCheckpoint = true;
            c.trigger = R(14f, 24f);
            if (i % 4 == 0) yield return null;
        }
        // E: 먼 무리 — 동쪽 길(x 23)과 가운데 길(z 23)에서 처음부터 검문소 쪽으로 걸어간다 (크레인·새벽 장면에서 보인다)
        for (int i = 0; i < 56; i++)
        {
            Vector3 pos = i < 30 ? new Vector3(R(18f, 28f), 0, R(-4f, 50f)) : new Vector3(R(-8f, 44f), 0, R(18f, 28f));
            var c = add(pos, 0f, false);
            c.mode = 1;
            c.toCheckpoint = true;
            c.trigger = 0f;
            c.z.WalkTo(CheckpointSpot(rnd), R(1.2f, 2.1f));
            if (i % 4 == 0) yield return null;
        }
        Debug.Log($"[EndingDirector] 탈출 연출 감염자 {made}명");
    }

    // 검문소 앞에 멈춰 설 자리 (모래주머니 앞, 터널을 바라본다)
    Vector3 CheckpointSpot(System.Random rnd)
    {
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        return new Vector3(checkpoint.x + R(-9f, 9f), 0, checkpoint.z - R(1.5f, 9f));
    }

    void BeginEscape()
    {
        escShot = 0;
        voiceRate = 1.6f;
        if (etruck != null) PlaceTruck(0f);
        // ① 출발: 해치 사거리 남쪽 길가 낮은 곳에서 마당 쪽을 본다
        camPos = new Vector3(-14.6f, EndingRun.GroundY(new Vector3(-14.6f, 0, -26.6f), 0f) + 0.85f, -26.6f);
        camLook = etruck != null ? etruck.transform.position + Vector3.up * 1.1f : new Vector3(-9f, 1f, -8f);
        camFov = 40f;
        handheld = 0.6f;
    }

    void UpdateEscape(float dt)
    {
        DriveTruck(dt);
        UpdateChasers(dt);
        var tp = etruck != null ? etruck.transform.position : new Vector3(-20f, 0, 10f);
        var tf = Quaternion.Euler(0, truckYaw, 0) * Vector3.forward; // 트럭의 기울기(출렁임)는 빼고 방향만: 카메라가 같이 떨지 않게

        if (escShot == 0 && truckS >= sCut1) { escShot = 1; camPos = tp - tf * 11f + Vector3.up * 3.8f; camLook = tp + tf * 9f; camPosVel = camLookVel = Vector3.zero; }
        if (escShot == 1 && truckS >= sCut2) { escShot = 2; e2Start = clock; shotCamFrom = new Vector3(-34f, 3.5f, 70.5f); camPos = shotCamFrom; camLook = tp + Vector3.up; camPosVel = camLookVel = Vector3.zero; } // 북쪽 끝 길 위에서 트럭을 따라간다
        if (escShot == 2 && stopClock > 0 && clock > stopClock + 2.2f) { escShot = 3; e3Start = clock; shotCamFrom = camPos; }

        switch (escShot)
        {
            case 0:
            {
                // 트럭을 따라 고개를 돌린다 (부드럽게 늦게)
                var want = tp + Vector3.up * 1.1f + tf * 1.5f;
                camLook = Vector3.SmoothDamp(camLook, want, ref camLookVel, 0.35f, Mathf.Infinity, dt);
                camPos += new Vector3(0.12f, 0, 0.05f) * dt;
                camFov = Mathf.Lerp(40f, 34f, Smooth(clock / 8f));
                handheld = 0.6f;
                break;
            }
            case 1:
            {
                // 트럭 뒤 위에서 따라간다 (속도가 붙으면 조금 뒤처진다)
                var want = tp - tf * (10f + truckV * 0.25f) + Vector3.up * (3.6f + truckV * 0.08f) + Vector3.Cross(Vector3.up, tf) * 1.4f;
                CamTo(want, tp + tf * 9f + Vector3.up * 0.8f, 0.45f, 0.3f, dt);
                camFov = Mathf.Lerp(camFov, 52f + truckV * 0.4f, dt * 2f);
                handheld = 0.9f;
                break;
            }
            case 2:
            {
                // 북쪽 끝 길을 따라 트럭을 쫓으며 조금 솟는다 (벽 높이 10 m보다 낮게: 벽 윗면·벽 너머 빈 땅이 보이지 않게).
                // 트럭이 검문소로 꺾어 터널로 들어가면 검문소 남쪽 길 위에서 터널 입구와 몰려드는 떼를 본다
                float k = Smooth((clock - e2Start) / 9f);
                var path = Vector3.Lerp(shotCamFrom, new Vector3(16f, 7f, 66.5f), k);
                var target = tunnelEntered ? tunnelMouth + Vector3.up * 3f : tp + Vector3.up * 1.2f;
                CamTo(path, target, 0.6f, tunnelEntered ? 0.9f : 0.35f, dt);
                camFov = Mathf.Lerp(camFov, 44f, dt);
                handheld = 0.45f;
                lookFog = Mathf.Lerp(fogDensity, 0.02f, k);
                rumbleVol = Mathf.Lerp(0f, 0.25f, k);
                voiceRate = 2.6f;
                break;
            }
            case 3:
            {
                // 새벽: 터널 속 불빛이 사라지고, 도시 위로 날이 밝는다. 카메라는 천천히 더 올라가며 북동쪽 지평선을 본다
                float t = clock - e3Start;
                float k = Smooth(t / 10f);
                // 검문소 앞 길에서 터널과 벽을 올려다본다: 벽(10 m) 위로 하늘만 보이고, 벽 너머 빈 땅은 벽에 가린다.
                // 멈춰 선 감염자들이 밝아 오는 하늘 아래 그림자로 남는다
                // 동쪽 길(x 23) 가운데로 물러나며 (전봇대·건물 사이가 아니라 길 위): 앞에 검문소의 떼, 가운데 벽과 터널, 위쪽에 하늘
                camPos = Vector3.Lerp(shotCamFrom, new Vector3(23f, 6f, 52f), Smooth(t / 12f));
                camLook = Vector3.Lerp(tunnelMouth + Vector3.up * 3f, new Vector3(20.5f, 7.5f, 86f), Smooth(t / 10f));
                camFov = 46f;
                handheld = 0.3f;
                Dawn(k);
                voiceRate = Mathf.Lerp(2.6f, 0.6f, k);
                rumbleVol = Mathf.Lerp(0.25f, 0.05f, k);
                windVol = Mathf.Lerp(0.32f, 0.2f, k);
                if (etruck != null) etruck.SetLights(Mathf.Lerp(1f, 0f, Smooth(t / 4f)));
                if (t > 11.5f) Finish(2.8f);
                break;
            }
        }
        if (stopClock < 0 && truckStopped) stopClock = clock;
        // 터널 속으로 들어가면 엔진 소리가 굴 속에서 멀어진다
        if (tunnelEntered && etruck != null && !finishing) etruck.SetMaster(etruck.Master * Mathf.Pow(0.4f, dt)); // 3초에 약 1/15
    }

    void DriveTruck(float dt)
    {
        if (etruck == null || route == null) return;
        if (!truckGo && clock > 1.4f) truckGo = true;
        float target = truckGo && !truckStopped ? route.SpeedAt(truckS + truckV * 0.6f, EscapeSpeed) : 0f;
        if (truckGo && truckS < 2f) target = Mathf.Max(target, 2.4f);
        bool braking = target < truckV - 0.6f;
        truckV = Mathf.MoveTowards(truckV, target, dt * (braking ? 5.5f : 3.2f));
        truckS += truckV * dt;
        // 마지막 몇 m: 남은 거리로 줄인 속도(제동 3 m/s²)로 서되, 아주 느리게 기어가지 않게 최소 0.8 m/s
        float left = route.Length - truckS;
        if (truckGo && !truckStopped && left < 12f) truckV = Mathf.Min(truckV, Mathf.Max(0.8f, Mathf.Sqrt(2f * 3f * left)));
        if (truckS >= route.Length - 0.05f || (tunnelEntered && left < 0.6f)) { truckS = Mathf.Min(truckS, route.Length); truckV = 0f; truckStopped = true; }
        PlaceTruck(dt);
        float steer = Mathf.Clamp(route.Curvature(truckS) * 3.5f * 0.9f, -32f, 32f);
        etruck.Drive(dt, truckV, steer, braking || truckStopped, truckGo ? Mathf.Clamp01((target - truckV) * 0.6f + 0.35f) : 0.1f);
        if (!wireCut && truckS >= sWire) CutWire();
        if (!tunnelEntered && truckS >= sTunnel) tunnelEntered = true;
    }

    void PlaceTruck(float dt)
    {
        var p = route.At(truckS, out _);
        var tan = route.Dir(truckS + 0.8f); // 조금 앞의 매끈한 방향 (모퉁이에서 몸이 늦게 돌아 미끄러지듯 보이지 않게)
        var t = etruck.transform;
        p.y = EndingRun.GroundY(new Vector3(p.x, t.position.y, p.z), t.position.y, 1.0f, 3f);
        if (dt > 0f) p.y = Mathf.MoveTowards(t.position.y, p.y, dt * 1.2f);
        float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
        truckYaw = dt > 0f ? Mathf.SmoothDampAngle(truckYaw, yaw, ref yawVel, 0.12f, 160f, dt) : yaw;
        // 무게가 실린다: 출발할 때 뒤로, 꺾을 때 바깥으로 살짝 기운다
        float pitch = -Mathf.Clamp(truckV - lastV, -0.3f, 0.3f) * 6f;
        rollSm = Mathf.Lerp(rollSm, Mathf.Clamp(route.Curvature(truckS) * truckV * 0.12f, -3f, 3f), dt > 0f ? 1f - Mathf.Exp(-dt * 4f) : 1f);
        float roll = rollSm;
        lastV = Mathf.Lerp(lastV, truckV, dt * 3f);
        t.SetPositionAndRotation(p, Quaternion.Euler(pitch, truckYaw, roll));
    }
    float lastV, yawVel, rollSm;
    Vector3 camPosVel, camLookVel;
    float e2Start = -1f;
    // 카메라를 부드럽게 (속도까지 이어지게) 목표로 옮긴다
    void CamTo(Vector3 pos, Vector3 look, float posTime, float lookTime, float dt)
    {
        if (dt <= 0f) return;
        camPos = Vector3.SmoothDamp(camPos, pos, ref camPosVel, posTime, Mathf.Infinity, dt);
        camLook = Vector3.SmoothDamp(camLook, look, ref camLookVel, lookTime, Mathf.Infinity, dt);
    }

    void CutWire()
    {
        wireCut = true;
        foreach (var r in wire) if (r != null) r.enabled = false;
        var at = checkpoint + Vector3.up * 0.6f;
        ProceduralAudio.PlayAt(ProceduralAudio.Clang(), at, 0.9f, 0.7f, 1f, 70f);
        ProceduralAudio.PlayAt(ProceduralAudio.Clang(), at + Vector3.right, 0.6f, 1.1f, 1f, 70f);
        var c = EffectAudio.World("door_burst");
        if (c != null) ProceduralAudio.PlayAt(c, at, 0.55f, 1.25f, 1f, 80f);
        if (etruck != null) Vfx.SparkBurst(at, etruck.transform.forward + Vector3.up * 0.5f, 26, 3f, 7f, 0.7f, 1.2f);
        shake = Mathf.Max(shake, 0.25f);
    }

    void UpdateChasers(float dt)
    {
        var tp = etruck != null ? etruck.transform.position : Vector3.zero;
        var tf = etruck != null ? etruck.transform.forward : Vector3.forward;
        foreach (var c in chasers)
        {
            if (c.z == null) continue;
            var zp = c.z.transform.position;
            float d = Vector3.Distance(new Vector3(zp.x, 0, zp.z), new Vector3(tp.x, 0, tp.z));
            switch (c.mode)
            {
                case 0:
                case 1:
                    if (!(c.toCheckpoint && c.mode == 0)) c.z.face = tp;
                    if (c.trigger > 0f && d < c.trigger && truckGo && !truckStopped) { c.mode = 2; c.z.chase = true; }
                    else if (c.mode == 1 && c.z.Arrived) { c.mode = c.toCheckpoint ? 3 : 0; c.z.face = c.toCheckpoint ? tunnelMouth : tp; }
                    break;
                case 2:
                {
                    // 트럭 뒤쪽(조금 옆)으로 달린다. 너무 멀어지면 포기하고 선다 (검문소 무리는 검문소까지 와서 선다)
                    // 트럭이 아직 지나가지 않았으면 자기 쪽 길가로 달려든다 (차로 한가운데로 뛰어들어 트럭과 겹치지 않게). 지나간 뒤에 뒤쫓는다
                    var right = Vector3.Cross(Vector3.up, tf);
                    float lz = Vector3.Dot(zp - tp, tf), lx = Vector3.Dot(zp - tp, right);
                    float sideOf = Mathf.Abs(lx) > 0.05f ? Mathf.Sign(lx) : c.side;
                    var goal = lz > -3.5f
                        ? tp + tf * lz + right * (sideOf * Mathf.Max(2.4f, Mathf.Abs(lx) - 1.2f))
                        : tp - tf * 3.5f + right * (c.side * 1.6f);
                    if (c.toCheckpoint && (tunnelEntered || truckS > sWire - 8f))
                    {
                        c.mode = 3;
                        c.z.WalkTo(CheckpointSpot(new System.Random(c.GetHashCode())), Mathf.Min(c.speed, 2.4f));
                        c.z.chase = true;
                        break;
                    }
                    if (!c.goalSet) { c.goalS = goal; c.goalSet = true; }
                    c.goalS = Vector3.Lerp(c.goalS, goal, 1f - Mathf.Exp(-dt * 3f));
                    c.z.WalkTo(c.goalS, c.speed);
                    c.z.arriveRadius = 1.5f;
                    if (d > c.giveUp && !c.toCheckpoint)
                    {
                        c.mode = 3;
                        c.z.WalkTo(zp + (goal - zp).normalized * Random.Range(1.5f, 4f), 1.2f);
                        c.z.chase = false;
                    }
                    break;
                }
                case 3:
                    if (c.z.Arrived) { c.z.face = c.toCheckpoint ? tunnelMouth : tp; c.z.chase = false; }
                    break;
            }
        }
    }

    // 새벽 (k 0 → 1): 밤 안개가 걷히고 북동쪽 지평선이 붉게 밝아 오며, 달빛이 해 뜨기 전의 낮고 따뜻한 빛으로
    void Dawn(float k)
    {
        lookDawn = k;
        var dawnFog = new Color(0.46f, 0.4f, 0.42f);
        lookFogColor = Color.Lerp(fogColor, dawnFog, k);
        lookFogColor.a = 1f;
        lookFog = Mathf.Lerp(0.016f, 0.011f, k);
        lookAmbient = Color.Lerp(ambient, new Color(0.42f, 0.38f, 0.42f) * GameSettings.Brightness, k);
        lookAmbient.a = 1f;
        var toSun = new Vector3(0.62f, 0.04f, 0.78f).normalized; // 북동쪽, 지평선 바로 위
        SetMoon(k, new Color(1f, 0.6f, 0.4f), 1.15f, Quaternion.LookRotation(-toSun, Vector3.up));
        if (sky != null)
        {
            sky.SetFloat("_Exposure", Mathf.Lerp(0.02f, 0.9f, k));
            sky.SetColor("_GroundColor", lookFogColor);
            if (moons.Count > 0) RenderSettings.sun = moons[0];
        }
    }
}
