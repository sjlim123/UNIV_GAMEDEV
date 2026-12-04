using System.Collections;
using UnityEngine;

// 탈출 엔딩의 앞부분: 고친 트럭에 1인칭으로 올라탄다 (2026-12-04, 사용자 "수리를 마치고 트럭에 타서 차 문을 닫는 동작까지").
// 사람의 눈으로 본 그대로: 운전석 문 앞에 서서 오른손으로 바깥 손잡이를 잡아 당기면 걸쇠가 풀리며 문이 바깥으로 열린다 (열리는 문을 피해 반걸음 물러섰다가
// 열린 문과 차 사이로 들어선다). 발판을 딛고 고개를 숙이며 운전석에 앉고, 몸을 왼쪽으로 내밀어 왼손으로 문 윗턱을 잡아 당겨 '쾅' 닫는다.
// 앞을 보고 오른손으로 열쇠를 돌리면 크랭크·털털거림 뒤에 엔진이 깨어나고 전조등이 켜진다. 두 손을 운전대에 얹고 화면이 어두워진다.
// 이 뒤는 같은 도시에서 연출 카메라가 이어 간다 (EndingDirector). Esc: 건너뛰기 (EndingRun.Skipped → 끝 화면으로)
// GameManager.EndingRoutine이 기다린다. 끝나면 화면은 검고 카메라는 운전석에 있다
public class TruckBoarding : MonoBehaviour
{
    const float DoorOpenDeg = 58f;   // 이만큼 열면 몸이 들어간다
    const float DoorRestDeg = 32f;   // 앉는 동안 문이 조금 되돌아와 선다: 앉은 채 몸을 내밀면 안쪽 손잡이에 손이 닿는다
    const float PalmDepth = 0.075f;  // 손목에서 손바닥 가운데까지 (1인칭 손)

    PlayerController pc;
    PlayerHands hands;
    EndingTruck truck;
    Transform T, camAnchor;
    float side, groundLocal, eye;
    bool skipped;
    float[] grip;

    public static IEnumerator Play()
    {
        var go = new GameObject("TruckBoarding");
        var b = go.AddComponent<TruckBoarding>();
        yield return b.Run();
        PlayerShadowBody.HideInCinematic = false;
        if (b.camAnchor != null) Destroy(b.camAnchor.gameObject); // 보조광과 함께 (트럭이 떠난 마당에 남지 않게)
        Destroy(go);
    }

    void Update()
    {
        if (!skipped && EndingRun.SkipPressed()) skipped = true;
    }

    // 연출 중에는 마우스 커서를 감춘다 (게임이 끝난 상태라 UIManager가 커서를 풀어 둔다)
    void LateUpdate()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    Coroutine bgFade; // 마지막에 어두워지는 화면 (Esc로 건너뛰면 멈추고 한 번만 어둡게)

    IEnumerator Run()
    {
        var gm = GameManager.Instance;
        pc = PlayerController.Instance;
        hands = PlayerHands.Instance;
        var site = FindAnyObjectByType<TruckSite>();
        gm.UI.SetLetterbox(true);
        // 짧게 어두워졌다가 운전석 문 앞에 선 채로 밝아진다 (트럭 반대편에서 눌렀어도 걸어 돌아가는 장면 없이)
        yield return gm.UI.Fade(1, 0.45f);
        if (pc == null || site == null) { EndingRun.Skipped = skipped; yield break; }
        if (hands != null) hands.SetStowed(true);
        var fl = PlayerFlashlight.Instance;
        if (fl != null && fl.IsOut) fl.SetOut(false); // 두 손을 쓴다
        truck = EndingTruck.Prepare(site);
        if (truck == null) { EndingRun.Skipped = skipped; yield break; }
        truck.SetLights(0.35f); // 다 고친 트럭: 전조등이 희미하게 켜져 있다 (시동을 걸면 밝아진다)
        T = site.transform;
        side = truck.Side;
        eye = pc.standHeight - 0.15f; // 웅크리고 있었어도 서서 탄다
        groundLocal = T.InverseTransformPoint(pc.transform.position).y;
        if (Mathf.Abs(groundLocal) > 0.6f) groundLocal = 0f;
        grip = new float[HandRig.PoseLength];
        HandRig.Blend(HandRig.Fist, HandRig.Relaxed, 0.35f, grip);

        camAnchor = new GameObject("BoardingCam").transform;
        // 손과 문이 어둠에 묻히지 않는 약한 보조광 (머리 위, 그림자 없음)
        var fill = new GameObject("BoardingFill").AddComponent<Light>();
        fill.transform.SetParent(camAnchor, false);
        fill.transform.localPosition = new Vector3(0.2f, 0.35f, 0.1f);
        fill.type = LightType.Point;
        fill.color = new Color(0.75f, 0.8f, 1f);
        fill.intensity = 0.35f;
        fill.range = 3f;
        fill.shadows = LightShadows.None;

        var H = truck.HandleLocal;
        var S0 = new Vector3(H.x + side * 0.72f, groundLocal + eye, H.z - 0.4f);   // 문 앞, 손잡이 조금 뒤 (문이 화면을 다 덮지 않게)
        var S1 = new Vector3(H.x + side * 0.98f, groundLocal + eye - 0.02f, H.z - 0.7f); // 열리는 문을 피해 반걸음 물러선다
        var d = truck.DoorClosed;
        var S2 = new Vector3((side < 0 ? d.min.x : d.max.x) + side * 0.34f, groundLocal + eye, d.min.z + d.size.z * 0.35f); // 열린 문과 차 사이
        var E = truck.SeatEyeLocal;
        Pose(S0, H + Vector3.down * 0.12f);
        pc.SetCinematic(camAnchor, 1f);
        yield return gm.UI.Fade(0, 0.6f);

        // 1) 오른손으로 손잡이를 잡는다 (손바닥을 위로, 손가락을 손잡이 뒤로 넣어)
        var pivot = truck.DoorPivot;
        Vector3 handleInPivot = pivot != null ? pivot.InverseTransformPoint(T.TransformPoint(H)) : H;
        System.Func<Vector3> handleW = () => pivot != null ? pivot.TransformPoint(handleInPivot) : T.TransformPoint(H);
        var into = T.right * -side;  // 문 쪽 (트럭 안쪽)
        var handRot = FpHandRot(Vector3.up, into + T.forward * 0.15f, false);
        Vector3 from = hands != null && hands.RightWrist != null ? hands.RightWrist.position : T.TransformPoint(S0) + Vector3.down * 0.4f;
        for (float t = 0; t < 0.6f && !skipped; t += Time.deltaTime)
        {
            float k = Smooth(t / 0.6f);
            var w = handleW() - into * 0.035f + Vector3.down * 0.025f - handRot * new Vector3(0, 0, PalmDepth);
            LockR(Vector3.Lerp(from, w, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.03f, handRot, k, HandRig.Open, grip, k);
            Pose(S0 + new Vector3(0, -0.01f * k, 0.02f * k), H + Vector3.down * 0.12f);
            yield return null;
        }
        if (skipped) { yield return SkipOut(); yield break; }
        ProceduralAudio.PlayAt(ProceduralAudio.Latch(), handleW(), 0.55f, 1.25f);
        ProceduralAudio.PlayAt(ProceduralAudio.Click(), handleW(), 0.35f, 0.9f);

        // 2) 당겨 연다: 문이 바깥으로 열리며 다가오니 반걸음 물러섰다가, 열린 문과 차 사이로 들어선다. 손은 팔이 다 펴지면 놓는다
        var creak = ProceduralAudio.PlayAt(ProceduralAudio.Creak(), handleW(), 0.35f, 1.25f, 1f, 14f);
        bool released = false;
        float holdW = 1f;
        const float OpenT = 1.5f;
        float prevK = -1f;
        for (float t = 0; t < OpenT && !skipped; t += Time.deltaTime)
        {
            float k = t / OpenT;
            truck.DoorAngle = DoorOpenDeg * (1f - Mathf.Pow(1f - Mathf.Clamp01(k * 1.15f), 2.2f));
            float back = Smooth(Mathf.Clamp01(k / 0.38f)), fwd = Smooth(Mathf.Clamp01((k - 0.42f) / 0.58f));
            var pos = Vector3.Lerp(Vector3.Lerp(S0, S1, back), S2, fwd) + Vector3.up * (Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * 0.018f);
            var look = Vector3.Lerp(H + Vector3.down * 0.12f, new Vector3(E.x, E.y - 0.45f, E.z + 0.3f), fwd);
            Pose(pos, look);
            var w = handleW() - into * 0.035f + Vector3.down * 0.025f - handRot * new Vector3(0, 0, PalmDepth);
            float reach = Vector3.Distance(camAnchor.position + camAnchor.right * 0.2f + Vector3.down * 0.3f, w);
            if (!released && reach > 0.68f) released = true;
            holdW = released ? Mathf.MoveTowards(holdW, 0f, Time.deltaTime * 4f) : 1f;
            LockR(w, handRot, holdW, grip, grip, 1f);
            if ((prevK < 0.2f && k >= 0.2f) || (prevK < 0.75f && k >= 0.75f))
                ProceduralAudio.Play2D(Footsteps.Clip(Footsteps.Surface.Asphalt), 0.45f, Random.Range(0.9f, 1.05f));
            prevK = k;
            yield return null;
        }
        if (creak != null) creak.Stop();
        LockR(Vector3.zero, Quaternion.identity, 0f, null, null, 0f);
        if (skipped) { yield return SkipOut(); yield break; }

        // 3) 올라탄다: 발판을 딛고(쇠 발판 소리), 고개를 숙여 문틀을 지나 운전석에 앉는다 (몸이 땅에 서 있게 그려지지 않게 1인칭 몸은 감춘다)
        PlayerShadowBody.HideInCinematic = true;
        var S3 = new Vector3((side < 0 ? d.min.x : d.max.x) - side * 0.02f, groundLocal + eye + 0.36f, d.center.z - 0.02f);
        const float ClimbT = 1.55f;
        bool stepped = false, sat = false;
        for (float t = 0; t < ClimbT && !skipped; t += Time.deltaTime)
        {
            float k = Smooth(t / ClimbT);
            var a = Vector3.Lerp(S2, S3, k);
            var b = Vector3.Lerp(S3, E, k);
            var pos = Vector3.Lerp(a, b, k);
            float duck = Mathf.Sin(Mathf.Clamp01((t / ClimbT - 0.25f) / 0.6f) * Mathf.PI);
            var look = Vector3.Lerp(new Vector3(E.x, E.y - 0.45f, E.z + 0.3f), E + new Vector3(0, -0.1f, 2f), Smooth(Mathf.Clamp01((t / ClimbT - 0.35f) / 0.65f)));
            Pose(pos, look, duck * 16f, -side * duck * 6f);
            truck.DoorAngle = Mathf.Lerp(DoorOpenDeg, DoorRestDeg, Smooth(Mathf.Clamp01((t / ClimbT - 0.45f) / 0.55f))); // 앉는 동안 문이 제 무게로 조금 되돌아온다
            if (!stepped && t > ClimbT * 0.22f) { stepped = true; ProceduralAudio.PlayAt(ProceduralAudio.Clang(), T.TransformPoint(S3) + Vector3.down * 1.6f, 0.18f, 1.7f); pc.Shake(0.05f); }
            if (!sat && t > ClimbT * 0.82f) { sat = true; ProceduralAudio.PlayAt(ProceduralAudio.Creak(), T.TransformPoint(E) + Vector3.down * 0.6f, 0.3f, 0.75f); ProceduralAudio.Play2D(ProceduralAudio.Rustle(), 0.4f); pc.Shake(0.06f); }
            yield return null;
        }
        if (skipped) { yield return SkipOut(); yield break; }

        // 4) 몸을 왼쪽(문 쪽)으로 내밀어 왼손으로 문 윗턱을 잡고 당겨 닫는다 (점점 빨라지다 '쾅', 차가 흔들린다)
        var lean = E + new Vector3(side * 0.42f, -0.24f, 0.14f);
        var climbLook = T.TransformPoint(E + new Vector3(0, -0.1f, 2f));
        System.Func<Vector3> gripW = () => pivot != null ? pivot.TransformPoint(truck.GripInPivot) : T.TransformPoint(E + new Vector3(side * 0.6f, -0.6f, 0.2f));
        // 문 안쪽 당김 손잡이(가로 막대)를 쥔다: 손바닥은 문 쪽, 손가락은 막대 아래로 감는다
        var lHandRot = FpHandRot(T.right * side, (Vector3.down * 0.6f + T.forward * 0.4f).normalized, true);
        Vector3 fromL = hands != null && hands.LeftWrist != null ? hands.LeftWrist.position : T.TransformPoint(E) + Vector3.down * 0.4f;
        const float ReachT = 0.75f;
        for (float t = 0; t < ReachT && !skipped; t += Time.deltaTime)
        {
            float k = Smooth(t / ReachT);
            var lookW = Vector3.Lerp(climbLook, Vector3.Lerp(gripW(), T.TransformPoint(lean + new Vector3(0, -0.2f, 1.2f)), 0.35f), Smooth(Mathf.Clamp01(t / (ReachT * 0.75f))));
            Pose(Vector3.Lerp(E, lean, k), lookW, 6f * k, -side * 7f * k, true);
            var w = gripW() - T.right * side * 0.03f - lHandRot * new Vector3(0, 0, PalmDepth * 0.6f);
            LockL(Vector3.Lerp(fromL, w, Smooth(Mathf.Clamp01((t - 0.15f) / (ReachT - 0.15f)))), lHandRot, k, HandRig.Open, grip, k);
            yield return null;
        }
        if (skipped) { yield return SkipOut(); yield break; }
        const float CloseT = 0.5f;
        var lookFwd = E + new Vector3(0, -0.15f, 2f);
        for (float t = 0; t < CloseT && !skipped; t += Time.deltaTime)
        {
            float k = t / CloseT;
            truck.DoorAngle = DoorRestDeg * (1f - k * k);
            var reachLook = T.InverseTransformPoint(Vector3.Lerp(gripW(), T.TransformPoint(lean + new Vector3(0, -0.2f, 1.2f)), 0.35f));
            Pose(Vector3.Lerp(lean, E, Smooth(k)), Vector3.Lerp(reachLook, lookFwd, Smooth(Mathf.Clamp01((k - 0.3f) / 0.7f))), 6f * (1 - k), -side * 7f * (1 - Smooth(k)));
            var w = gripW() - T.right * side * 0.03f - lHandRot * new Vector3(0, 0, PalmDepth * 0.6f);
            LockL(w, lHandRot, 1f, grip, grip, 1f);
            yield return null;
        }
        truck.DoorAngle = 0f;
        var doorAt = pivot != null ? pivot.position : T.TransformPoint(truck.HandleLocal);
        ProceduralAudio.PlayAt(ProceduralAudio.DoorSlam(), doorAt, 0.95f, 0.78f, 0.6f, 40f);
        ProceduralAudio.PlayAt(ProceduralAudio.Latch(), doorAt, 0.6f, 0.85f, 0.6f, 20f);
        pc.Shake(0.22f);
        for (float t = 0; t < 0.35f && !skipped; t += Time.deltaTime)
        {
            LockL(gripW() - T.right * side * 0.03f - lHandRot * new Vector3(0, 0, PalmDepth * 0.6f), lHandRot, 1f - t / 0.35f, grip, grip, 1f);
            Pose(E, lookFwd);
            yield return null;
        }
        LockL(Vector3.zero, Quaternion.identity, 0f, null, null, 0f);
        if (skipped) { yield return SkipOut(); yield break; }

        // 5) 오른손으로 열쇠를 돌린다: 크랭크·털털거림 뒤에 엔진이 깨어나고 (차체가 떨린다) 전조등이 밝아진다
        // 열쇠 머리를 엄지·검지로 집는다: 손바닥은 운전대 축 쪽(운전석 쪽), 손가락은 계기판 쪽
        var key = T.TransformPoint(truck.IgnitionLocal);
        var keyRot = FpHandRot(T.right * side, T.forward * 0.85f + Vector3.down * 0.15f, false);
        var keyLook = Vector3.Lerp(lookFwd, truck.IgnitionLocal + new Vector3(0, 0, 0.6f), 0.6f);
        Vector3 fromK = hands != null && hands.RightWrist != null ? hands.RightWrist.position : key + Vector3.down * 0.3f;
        for (float t = 0; t < 0.55f && !skipped; t += Time.deltaTime)
        {
            float k = Smooth(t / 0.55f);
            LockR(Vector3.Lerp(fromK, key - keyRot * new Vector3(0, 0, PalmDepth), k), keyRot, k, HandRig.Relaxed, grip, k);
            Pose(E, Vector3.Lerp(lookFwd, keyLook, k));
            yield return null;
        }
        if (skipped) { yield return SkipOut(); yield break; }
        truck.StartEngine();
        const float CrankT = 2.6f;
        var dash = new GameObject("DashGlow").AddComponent<Light>();
        dash.transform.SetParent(T, false);
        dash.transform.localPosition = truck.WheelCenterLocal + new Vector3(0, 0.05f, 0.25f);
        dash.type = LightType.Point;
        dash.color = new Color(1f, 0.62f, 0.3f);
        dash.range = 1.6f;
        dash.intensity = 0f;
        dash.shadows = LightShadows.None;
        for (float t = 0; t < CrankT && !skipped; t += Time.deltaTime)
        {
            float k = t / CrankT;
            float keyDeg = 38f * Smooth(Mathf.Clamp01(t / 0.25f)) * (k < 0.92f ? 1f : 1f - (k - 0.92f) / 0.08f);
            truck.TurnKey(keyDeg);   // 열쇠가 손과 함께 돈다
            truck.SetDash(k < 0.8f ? 0.25f * Mathf.PerlinNoise(t * 18f, 0.7f) : Smooth((k - 0.8f) / 0.2f)); // 크랭크 동안 계기판이 깜빡이다 시동이 걸리면 켜진다
            var turn = Quaternion.AngleAxis(-keyDeg, T.forward);
            LockR(key - turn * keyRot * new Vector3(0, 0, PalmDepth), turn * keyRot, 1f, grip, grip, 1f);
            if (Random.value < Time.deltaTime * (k < 0.85f ? 9f : 3f)) pc.Shake(k < 0.85f ? 0.03f : 0.09f);
            if (k > 0.82f) truck.SetLights(Mathf.Lerp(0.35f, 1f, Smooth((k - 0.82f) / 0.18f)));
            dash.intensity = k > 0.8f ? 0.45f : 0.1f * Mathf.PerlinNoise(t * 20f, 0.3f);
            Pose(E, Vector3.Lerp(keyLook, lookFwd, Smooth(Mathf.Clamp01((k - 0.6f) / 0.4f))));
            yield return null;
        }
        if (skipped) { yield return SkipOut(); yield break; }

        // 6) 두 손을 운전대에 얹고 앞을 본다. 화면이 어두워진다 (엔진은 계속 돈다)
        // 운전대 테의 9시·3시를 쥔다 (판이 누워 있어 아래쪽이 몸에 가깝다) (운전대 판은 운전자 쪽을 보고 37° 누웠다)
        var wc = T.TransformPoint(truck.WheelCenterLocal);
        var wn = T.TransformDirection(truck.WheelAxisLocal).normalized;   // 운전자 쪽
        var wheelRight = T.right;
        var wheelUp = Vector3.Cross(wheelRight, wn).normalized;           // 판 위의 '위' (12시 쪽)
        float wr = truck.SteeringRadius;
        var gripR = wc + wr * (wheelUp * 0.08f + wheelRight * 0.997f); // 3시
        var gripL = wc + wr * (wheelUp * 0.08f - wheelRight * 0.997f); // 9시
        var rR = FpHandRot(-wn, (wheelUp * 0.85f - wheelRight * 0.15f).normalized, false); // 손바닥은 운전대 판 쪽, 손가락은 테를 감아 위로
        var rL = FpHandRot(-wn, (wheelUp * 0.85f + wheelRight * 0.15f).normalized, true);
        var fromR2 = hands != null && hands.RightWrist != null ? hands.RightWrist.position : wc;
        var fromL2 = hands != null && hands.LeftWrist != null ? hands.LeftWrist.position : wc;
        bgFade = gm.StartCoroutine(gm.UI.Fade(1, 1.4f));
        for (float t = 0; t < 1.45f && !skipped; t += Time.deltaTime)
        {
            float k = Smooth(Mathf.Clamp01(t / 0.6f));
            LockR(Vector3.Lerp(fromR2, gripR + wn * 0.025f - rR * new Vector3(0, 0, PalmDepth * 0.55f), k), rR, 1f, grip, grip, 1f);
            LockL(Vector3.Lerp(fromL2, gripL + wn * 0.025f - rL * new Vector3(0, 0, PalmDepth * 0.55f), k), rL, k, HandRig.Relaxed, grip, k);
            Pose(E + Vector3.up * (Mathf.PerlinNoise(t * 9f, 0.5f) - 0.5f) * 0.006f, lookFwd + new Vector3(0, -0.4f * Smooth(t / 0.8f), 0)); // 살짝 내려다봐 9시·3시의 두 손이 함께 보이게
            yield return null;
        }
        if (skipped) { yield return SkipOut(); yield break; }
        while (gm.UI.FadeAlpha < 0.99f) yield return null;
        EndingRun.Skipped = false;
    }

    IEnumerator SkipOut()
    {
        var gm = GameManager.Instance;
        EndingRun.Skipped = true;
        if (bgFade != null) { gm.StopCoroutine(bgFade); bgFade = null; }
        if (gm.UI.FadeAlpha < 0.99f) yield return gm.UI.Fade(1, 0.5f);
        if (truck != null) truck.SetMaster(0f);
    }

    // 카메라: 트럭 로컬의 눈 자리에서 트럭 로컬의 한 점을 본다. pitch(아래 +)·roll(도)을 더한다. worldLook: look이 이미 월드 점
    void Pose(Vector3 posLocal, Vector3 lookLocal, float pitch = 0f, float roll = 0f, bool worldLook = false)
    {
        var p = T.TransformPoint(posLocal);
        var l = worldLook ? lookLocal : T.TransformPoint(lookLocal);
        var dir = l - p;
        if (dir.sqrMagnitude < 1e-6f) dir = T.forward;
        camAnchor.position = p;
        camAnchor.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(pitch, 0, roll);
    }

    void LockR(Vector3 wrist, Quaternion rot, float weight, float[] fingersFrom, float[] fingersTo, float fingerK)
    {
        if (hands == null) return;
        hands.LockRight(wrist, rot, weight, Fingers(fingersFrom, fingersTo, fingerK));
    }

    void LockL(Vector3 wrist, Quaternion rot, float weight, float[] fingersFrom, float[] fingersTo, float fingerK)
    {
        if (hands == null) return;
        hands.LockLeft(wrist, rot, weight, Fingers(fingersFrom, fingersTo, fingerK));
    }

    static float[] Fingers(float[] a, float[] b, float k)
    {
        if (a == null || b == null) return a ?? b;
        var buf = new float[HandRig.PoseLength];
        HandRig.Blend(a, b, Mathf.Clamp01(k), buf);
        return buf;
    }

    static float Smooth(float x) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(x));

    // 1인칭 손의 회전: 손바닥이 palmNormal 쪽을 보고 손가락이 fingers 쪽을 가리킨다 (ShelterDeparture와 같은 식: +z 손가락, +y 엄지)
    static Quaternion FpHandRot(Vector3 palmNormal, Vector3 fingers, bool left)
    {
        var x = (left ? palmNormal : -palmNormal).normalized;
        var z = Vector3.ProjectOnPlane(fingers, x).normalized;
        if (z.sqrMagnitude < 1e-6f) z = Vector3.ProjectOnPlane(Vector3.forward, x).normalized;
        return Quaternion.LookRotation(z, Vector3.Cross(z, x));
    }
}
