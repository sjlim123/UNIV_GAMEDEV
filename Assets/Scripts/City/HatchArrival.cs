using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 방공호로 돌아갈 때의 짧은 3인칭 연출 (인트로 컷씬과 같은 주인공 모델). 한 시계(tau)가 몸·손·바퀴·문짝·카메라·소리를 함께 움직인다.
// 주인공이 지친 듯 몸을 조금 낮춘 빠른 걸음으로 해치까지 걸어온다: 발은 땅에 박혀 미끄러지지 않고(디딘 발은 그 자리, 흔드는 발만 다음 자리로), 마지막 걸음이 문 앞에 닿는다.
// 무릎을 굽히고 몸을 숙여 두 손으로 바퀴 테를 걸어 쥐고(손가락이 테 바깥을 감는다), 한 번 힘을 준 뒤 손을 번갈아 바꿔 쥐며 210° 돌린다 (쥔 손은 테와 함께 가고 몸통·머리가 당기는 쪽으로 돈다).
// 멈춤쇠에 걸려 풀리면 왼쪽으로 두 걸음 옆걸음해 문짝 끝의 손잡이(레버)를 두 손으로 잡고, 뒤로 물러서며 당겨 연다. 비켜서며 손을 놓으면 문짝이 경첩 끝 멈춤쇠에 쿵 부딪는다.
// 그대로 문턱을 넘어 통로로 들어서며 오른손으로 문짝 안쪽을 잡아 끌어당기면 문이 쾅 닫히고 어두워진다.
// 카메라는 해치 옆 경첩 반대쪽 길가에서 손에 들린 듯 조금 흔들리며 보고, 바퀴를 돌리는 동안 다가갔다가 문을 당길 때 물러난다 (막히면 제자리).
// 소리는 녹음이 들리기 시작하는 순간이 그 동작의 프레임(발이 닿음·손이 닿음·바퀴 15°·멈춤쇠·문 쾅, 삐걱은 움직이기 시작할 때)에 오게 미리 낸다.
// GameManager.ReturnToShelter가 LoadRoutine 전에 Play를 기다린다
public class HatchArrival : MonoBehaviour
{
    // ===== 수치 (tools/sim_motion.py가 이 줄들을 읽어 같은 값으로 점검한다) =====
    const float StandDist = 0.49f;      // 문 가운데에서 발까지 (해치 바깥쪽)
    const float WheelRadius = 0.2f, TubeRadius = 0.017f;
    const float StartDist = 3.5f, MaxStartDist = 6f; // 걸어오기 시작하는 거리 (가까우면 물러난 곳에서, 너무 멀면 6 m 앞에서)
    const float WalkVmax = 1.6f, WalkAccT = 0.45f, WalkDecT = 0.8f, WalkCtrl = 1.0f; // 걸어오기: 문을 보며 끝나는 곡선 (제자리 돌기 없음)
    const float Stance = 0.58f, HipX = 0.11f;   // 걷기 디딤 몫 (발이 떨어지는 때: 0.58이면 디딘 발이 몸 앞뒤로 0.35 m씩만 간다), 발 가로 자리
    // 걸음 길이 = Min(StepMax, StepBase + StepK·v): 1.6 m/s에서 0.60 m, 약 2.5 걸음/초 (예전 0.50 m·3.2 걸음/초는 걷는 박자가 아니라 종종걸음)
    const float StepBase = 0.30f, StepK = 0.21f, StepMax = 0.60f;
    // 걸을 때 엉덩이: WalkCrouch만큼(음수: 걸음 자체의 낮춤을 조금 되올린다), 두 발이 벌어지는 디딤 순간(정수 σ)에 WalkDip 더 내려앉는다
    // (예전 0.10 m 내내 웅크려 디딤 가운데 무릎이 70° 넘게 굽었다. 이제 약 35°, 다리는 늘 0.785 m 안: sim A3b·A3d)
    const float WalkCrouch = -0.01f, WalkDip = 0.06f;
    const float StrainT = 0.40f, StrainDeg = -2.0f;
    const string StrokeDrv = "BPLRL";
    static readonly float[] StrokeDur = { 0.50f, 0.36f, 0.48f, 0.48f, 0.46f };
    static readonly float[] StrokeDeg = { -46f, 0f, -58f, -62f, -42f };
    static readonly float[] StrokeC = { 2.2f, 0f, 1.6f, 1.6f, 0.75f };
    static readonly float[] GripDeg = { 80f, -20f, -26f, 86f, -55f }; // R, L, L, R, L 순
    const float StopBounceHz = 6f, StopBounceTau = 0.05f, StopBounceE = 0.15f;
    const float SideVmax = 1.0f, SideAccT = 0.18f, SideDecT = 0.22f;   // 바퀴 → 레버 옆걸음 (두 걸음, 왼발 먼저)
    const float LeafRampT = 0.5f, LeafPeak = 70f, LeafCoast = 45f, LeafOpenDeg = 95f, LeafBounceE = 0.2f, LeafBounceHz = 4f, LeafBounceTau = 0.12f;
    const float LeverA0 = 0.24f, LeverA1 = 0.14f, LeverB0 = 0.10f, LeverB1 = 0.52f, LetGoL = 26f, LetGoR = 48f, SideOff0 = 18f;
    const float LeverR = 0.88f, LeverOut = 0.115f, LeverYL = 1.25f, LeverYR = 1.05f; // 레버: 경첩에서 0.88 m, 문짝 앞 0.115 m
    const float EnterVmax = 1.35f, EnterAccT = 0.45f, EnterDecT = 0.55f, EnterDepth = 1.25f, EnterCtrlOut = 0.75f, EnterCtrlSide = 0.05f;
    const float YankPeak = 110f, YankT = 0.25f, YankEnd = 70f, YankR = 0.36f, YankY = 1.30f;
    const float YankFollowTau = 0.05f, YankFadeT = 0.12f; // 끌어당긴 손은 문짝 속도로 떠나 처지고 몸과 함께 가며(문짝은 계속 닫힌다) 0.12초에 놓는다
    const float CamFov = 44f, DollyIn = 0.9f, DollyOut = 0.5f;

    // 플레이 시험용 (기본 꺼짐): 소리마다 들리기 시작한 시각, 디딘 발이 미끄러진 최대 거리를 Console에 남긴다
    public static bool LogSync;

    struct Grip { public bool Left; public float Tc, Tr, Deg; }
    class Cue
    {
        public System.Func<AudioClip> Pick;
        public AudioClip Clip;
        public Vector3 Pos;
        public bool Picked, Fired;
        public float Vol, Pitch, TEvent, Lead;
    }

    // 한 번 움직이는 구간 (걷기·옆걸음·당기며 물러서기·들어가기): 자리·빠르기·걸음 시계 σ (정수 = 발이 닿는다, 먼저 나가는 발이 홀수)
    class Mover
    {
        public float T0, T, Scale;
        public int N, Lead;              // Lead: 1 오른발 먼저, 0 왼발 먼저
        public bool FaceFixed;
        public Vector3 FaceDir;
        public System.Func<float, Vector3> FaceAt; // 몸이 보는 쪽 (null이면 가는 쪽): 뒷걸음질에서 발의 좌우를 정한다
        Vector3[] ps;
        float[] vs, st;
        float dt;
        public float End => T0 + T;

        public static float StepLen(float v) => Mathf.Min(StepMax, StepBase + StepK * v);
        public static float Cadence(float v) => Mathf.Max(0.8f, v / StepLen(v));

        // 길(거리 → 자리)을 시간에 따른 빠르기(올림·순항·내림)로 간다
        public Mover(float t0, System.Func<float, Vector3> pathByDist, float L, float vmax, float accT, float decT, int minSteps, int lead)
        {
            T0 = t0; Lead = lead;
            float cr = Mathf.Max(0f, (L - vmax * accT / 2f - vmax * decT / 2f) / vmax);
            T = accT + cr + decT;
            int n = Mathf.CeilToInt(T * 240f) + 1;
            dt = T / (n - 1);
            ps = new Vector3[n]; vs = new float[n]; st = new float[n];
            var ds = new float[n];
            for (int i = 0; i < n; i++)
            {
                float x = i * dt;
                vs[i] = x < accT ? vmax * Smooth(x / accT) : x < accT + cr ? vmax : vmax * (1f - Smooth((x - accT - cr) / decT));
                if (i > 0) ds[i] = ds[i - 1] + (vs[i] + vs[i - 1]) / 2f * dt;
            }
            float k = ds[n - 1] > 1e-5f ? L / ds[n - 1] : 1f;
            for (int i = 0; i < n; i++) { vs[i] *= k; ps[i] = pathByDist(ds[i] * k); }
            CountSteps(minSteps);
        }

        // 시간 → 자리 함수를 따라간다 (문을 당기며 물러서기: 문짝 각이 몸 자리를 정한다)
        public Mover(float t0, float t1, System.Func<float, Vector3> posAt, int minSteps, int lead)
        {
            T0 = t0; Lead = lead; T = t1 - t0;
            int n = Mathf.CeilToInt(T * 240f) + 1;
            dt = T / (n - 1);
            ps = new Vector3[n]; vs = new float[n]; st = new float[n];
            for (int i = 0; i < n; i++) ps[i] = posAt(t0 + i * dt);
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(0, i - 1), b = Mathf.Min(n - 1, i + 1);
                var d = ps[b] - ps[a]; d.y = 0;
                vs[i] = d.magnitude / ((b - a) * dt);
            }
            CountSteps(minSteps);
        }

        void CountSteps(int minSteps)
        {
            int n = st.Length;
            st[0] = 0f;
            for (int i = 1; i < n; i++) st[i] = st[i - 1] + (Cadence(vs[i]) + Cadence(vs[i - 1])) / 2f * dt;
            N = Mathf.Max(minSteps, Mathf.RoundToInt(st[n - 1]));
            Scale = N / Mathf.Max(1e-4f, st[n - 1]);
            for (int i = 0; i < n; i++) st[i] *= Scale; // 걸음 수가 정수가 되게 박자를 조금 고친다: 마지막 걸음이 끝 프레임에 닿는다
        }

        float Idx(float t, out int i)
        {
            float f = Mathf.Clamp((t - T0) / dt, 0f, ps.Length - 1.0001f);
            i = (int)f;
            return f - i;
        }
        public Vector3 Pos(float t) { float f = Idx(t, out int i); return Vector3.Lerp(ps[i], ps[i + 1], f); }
        public float Speed(float t) { float f = Idx(t, out int i); return Mathf.Lerp(vs[i], vs[i + 1], f); }
        public float Sigma(float t) { float f = Idx(t, out int i); return Mathf.Lerp(st[i], st[i + 1], f); }
        // 가는 방향 (수평). 거의 서 있으면 0
        public Vector3 Dir(float t)
        {
            Idx(t, out int i);
            int a = Mathf.Max(0, i - 2), b = Mathf.Min(ps.Length - 1, i + 3);
            var d = ps[b] - ps[a]; d.y = 0;
            return d.magnitude > 1e-4f ? d.normalized : Vector3.zero;
        }
        public float TimeOfStep(float n)
        {
            for (int i = 1; i < st.Length; i++)
                if (st[i] >= n) return T0 + (i - 1 + Mathf.InverseLerp(st[i - 1], st[i], n)) * dt;
            return End;
        }
    }

    Camera cam;
    CutsceneActor actor;
    Transform door, wheel, pivot, hatch;
    Vector3 outward, aRight, wheelC, doorBase, goal, hinge0, doorRight0, doorFwd0, stopPos, insidePos, camPos0, dollyDir, aimPoint, aimVel;
    Quaternion wheelRot0, pivotLocal0;
    float spin = 1f; // 바퀴 각도의 부호 (사람이 볼 때 시계 방향이 +가 되게 맞춘다)
    float floorY;
    bool dollyOk;
    // 계획
    Mover walk, side, pullBack, enter;
    float tArr, tRc, tLc, tStrain, tU, tLev, tP, tImp, tRelL, tRelR, tGo, tY0, tYrel, tShut, tFade, tEnd, leafCoastT;
    readonly float[] stT0 = new float[5], stW0 = new float[5];
    readonly List<Grip>[] grips = { new List<Grip>(), new List<Grip>() }; // [0] 왼손, [1] 오른손
    readonly List<Cue> cues = new List<Cue>();
    // 발 (월드에 박힌 자리)
    readonly Vector3[] feet = new Vector3[2], footLo = new Vector3[2], footTgt = new Vector3[2];
    readonly bool[] swing = new bool[2];
    readonly float[] sigLo = new float[2], lift = new float[2];
    readonly int[] nLand = new int[2];
    Mover lastMover;
    Vector3 rootPos;
    float bodySpeed; // 이번 프레임 몸 빠르기 (손가락 기본 굽힘에 쓴다)

    public static IEnumerator Play()
    {
        var go = new GameObject("HatchArrival");
        var a = go.AddComponent<HatchArrival>();
        yield return a.Run();
        Destroy(go);
    }

    IEnumerator Run()
    {
        var pc = PlayerController.Instance;
        var exit = FindAnyObjectByType<CityExit>();
        if (pc == null || exit == null) yield break;
        var gm = GameManager.Instance;
        door = exit.transform;
        hatch = door.parent;
        wheel = hatch != null ? hatch.Find("Wheel") : null;
        outward = door.forward; // 해치 문은 벙커 +Z 면에 있다 (바깥이 +Z)
        floorY = pc.transform.position.y;
        doorBase = new Vector3(door.position.x, floorY, door.position.z);
        aRight = Vector3.Cross(Vector3.up, -outward).normalized; // 문을 보고 선 사람의 오른쪽 = 경첩 쪽 (문짝의 -x)
        wheelC = wheel != null ? wheel.position : door.position + Vector3.up * 0.05f;
        wheelRot0 = wheel != null ? wheel.rotation : Quaternion.identity;
        if (Vector3.Dot(Radial(60f), aRight) < 0) spin = -1f;
        hinge0 = door.TransformPoint(new Vector3(-0.55f, -1.05f, 0));
        hinge0.y = floorY;
        doorRight0 = door.right;
        doorFwd0 = door.forward;

        // 주인공: 플레이어 자리에서 시작해 문 앞까지 걷는다. 너무 가까우면 조금 물러난 곳에서 시작한다
        var start = pc.transform.position;
        goal = doorBase + outward * StandDist;
        var toGoal = goal - start;
        toGoal.y = 0;
        if (toGoal.magnitude < StartDist) start = goal + (toGoal.magnitude > 0.1f ? -toGoal.normalized : outward) * StartDist;
        else if (toGoal.magnitude > MaxStartDist) start = goal - toGoal.normalized * MaxStartDist;
        start.y = floorY;
        var actorGo = new GameObject("ArrivalActor");
        actor = actorGo.AddComponent<CutsceneActor>();
        actor.Build(null, 1); // 탐험 차림: 1인칭 팔과 같은 야상·반장갑, 작업 바지·군화
        actor.SetBackpack(true);
        PlayerCoatLook.Dress(actorGo.transform); // 방한 외투를 입었으면 배우도 입는다 (2026-12-04. 12-06부터 외투 칸에 입었을 때)
        actorGo.transform.position = start;
        actor.OnFootstep = null; // 발소리는 이 연출이 발이 닿는 프레임에 낸다
        Plan(start);
        var d0 = walk.Dir(0f);
        actorGo.transform.rotation = Quaternion.LookRotation(d0.sqrMagnitude > 0 ? d0 : -outward, Vector3.up);
        var r0 = actorGo.transform.right;
        feet[0] = start - r0 * HipX; feet[1] = start + r0 * HipX;
        rootPos = start;
        actor.FeetWorld = true;
        actor.FootWorldL = feet[0]; actor.FootWorldR = feet[1];
        actor.Set(CutsceneActor.Mode.Stand, 0.01f);
        actor.Tick(0.02f, 0);
        MakeCues();

        // 카메라: 플레이어 카메라를 끄고 연출 카메라를 쓴다. 경첩 반대쪽(사람의 왼쪽) 길가에서 문과 사람을 본다.
        // 문은 경첩 쪽(카메라에서 먼 쪽)으로 열리니 열린 문짝 너머로 통로 안이 보인다
        var playerCam = pc.cameraRoot.GetComponent<Camera>();
        var listener = pc.cameraRoot.GetComponent<AudioListener>();
        if (PlayerHands.Instance != null) PlayerHands.Instance.SetHidden(true); // 1인칭 손은 3인칭 장면에 보이지 않게
        var camGo = new GameObject("ArrivalCam");
        cam = camGo.AddComponent<Camera>();
        if (playerCam != null)
        {
            cam.CopyFrom(playerCam);
            playerCam.enabled = false;
        }
        var camData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (camData == null) camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        cam.fieldOfView = CamFov;
        if (listener != null) listener.enabled = false;
        camGo.AddComponent<AudioListener>();
        camPos0 = doorBase + outward * 2.5f - aRight * 2.6f + Vector3.up * 1.5f; // 46° 옆에서: 바퀴를 잡은 두 손이 몸에 가리지 않는다
        dollyDir = (wheelC - camPos0).normalized;
        dollyOk = !Physics.SphereCast(camPos0, 0.25f, dollyDir, out _, DollyIn, ~0, QueryTriggerInteraction.Ignore); // 다가갈 길이 막히면 제자리
        aimPoint = doorBase + Vector3.up * 1.1f;
        cam.transform.position = camPos0;
        cam.transform.rotation = Quaternion.LookRotation(aimPoint - camPos0, Vector3.up);
        gm.UI.SetLetterbox(true);
        gm.StartCoroutine(gm.UI.Fade(0, 0.5f));

        bool faded = false, pivoted = false;
        for (float tau = 0f; ; tau += Time.deltaTime)
        {
            float dt = Time.deltaTime;
            // 바퀴·문짝 (손 목표보다 먼저)
            float W = WheelAt(tau);
            if (!pivoted)
            {
                SetWheel(W);
                if (tau >= tP)
                {
                    pivoted = true;
                    Vfx.DoorDebris(Vfx.DoorKind.Hatch, door.TransformPoint(new Vector3(-0.55f, 1.05f, 0)), door.TransformPoint(new Vector3(0.55f, 1.05f, 0)), outward, 1.5f);
                    MakePivot();
                    pivotLocal0 = pivot.localRotation;
                }
            }
            if (pivot != null) pivot.localRotation = pivotLocal0 * Quaternion.Euler(0, -LeafAt(tau), 0); // 경첩(문짝 -x)에서 바깥으로 돈다
            // 몸 (자리·발·방향·걸음 시계)
            Body(tau, dt, actorGo.transform);
            // 손
            Hand(true, tau);
            Hand(false, tau);
            actor.Tick(dt, 0);
            if (LogSync) LogFeet();
            // 카메라·소리·화면
            CamUpdate(tau, dt);
            FireCues(tau);
            if (!faded && tau >= tFade) { faded = true; gm.StartCoroutine(gm.UI.Fade(1, tEnd - 0.40f - tFade)); } // 문이 쾅 닫힐 때 반쯤 어둡고 0.35초 뒤 검다
            if (tau >= tEnd) break;
            yield return null;
        }
        gm.UI.SetLetterbox(false);
        if (LogSync) Debug.Log($"[귀환 발] 디딘 발이 미끄러진 최대 거리 {maxSlip * 1000f:F1} mm (발목 뼈 기준, 목표 거의 0)");
    }

    // 디딘 발(연출이 박은 자리)과 실제 발목 뼈의 수평 거리 변화 (같은 디딤 동안)
    float maxSlip;
    readonly Vector3[] plantedAt = new Vector3[2];
    readonly bool[] plantedOn = new bool[2];
    void LogFeet()
    {
        for (int k = 0; k < 2; k++)
        {
            var shin = k == 0 ? actor.Rig.ShinL : actor.Rig.ShinR;
            if (shin == null || swing[k]) { plantedOn[k] = false; continue; }
            var a = shin.TransformPoint(new Vector3(0, -actor.Rig.ShinLen, 0)); a.y = 0;
            if (!plantedOn[k]) { plantedOn[k] = true; plantedAt[k] = a; continue; }
            if ((feet[k] - footTgt[k]).sqrMagnitude < 1e-8f || !swing[k]) maxSlip = Mathf.Max(maxSlip, Vector3.Distance(a, plantedAt[k]));
        }
    }

    // ===================== 계획 =====================
    void Plan(Vector3 start)
    {
        // 1) 걸어오기: 문 쪽으로 휘어 들어와 문을 보고 멈춘다
        var ctrl = goal + outward * WalkCtrl;
        var walkPath = Bezier(start, ctrl, goal, out float walkL);
        walk = new Mover(0f, walkPath, walkL, WalkVmax, WalkAccT, WalkDecT, 1, 1);
        tArr = walk.End;
        // 2) 바퀴: 손이 닿고, 힘주고, 획들
        tRc = tArr + 0.22f; tLc = tArr + 0.32f; tStrain = tArr + 0.40f;
        float t = tStrain + StrainT, W = StrainDeg;
        for (int i = 0; i < StrokeDur.Length; i++) { stT0[i] = t; stW0[i] = W; t += StrokeDur[i]; W += StrokeDeg[i]; }
        tU = t;
        float End(int i) => stT0[i] + StrokeDur[i];
        AddGrip(false, tRc, stT0[2] + 0.05f, GripDeg[0]);
        AddGrip(true, tLc, End(0) + 0.02f, GripDeg[1]);
        AddGrip(true, End(1) - 0.02f, stT0[3] + 0.03f, GripDeg[2]);
        AddGrip(false, End(2) - 0.07f, stT0[4] + 0.03f, GripDeg[3]);
        AddGrip(true, End(3) - 0.08f, tU + 0.05f, GripDeg[4]);
        // 3) 옆걸음으로 레버 앞에 (왼발 먼저 두 걸음)
        var root0 = PullRoot(0f);
        float sideL = Vector3.Distance(goal, root0);
        side = new Mover(tU + 0.05f, d => Vector3.Lerp(goal, root0, d / Mathf.Max(1e-4f, sideL)), sideL, SideVmax, SideAccT, SideDecT, 2, 0) { FaceFixed = true, FaceDir = -outward };
        tLev = side.End;
        // 4) 당겨 열기 (문짝 각이 몸 자리를 정한다): 왼손은 26°, 오른손은 48°에서 놓는다. 문짝은 95° 멈춤쇠에 부딪는다
        tP = tLev + 0.10f;
        leafCoastT = (LeafOpenDeg - LeafPeak * LeafRampT / 2f) / ((LeafPeak + LeafCoast) / 2f);
        tImp = tP + LeafRampT + leafCoastT;
        tRelL = tP + OpenTimeOf(LetGoL);
        tRelR = tP + OpenTimeOf(LetGoR);
        var stopp = PullRoot(LetGoR);
        var dvRel = Quaternion.AngleAxis(-LetGoR, Vector3.up) * doorRight0;
        stopPos = stopp + dvRel * 0.10f;
        pullBack = new Mover(tP, tRelR + 0.4f, PullPos, 2, 1) { FaceAt = PullFace };
        // 5) 들어가기 (멈추지 않고 문턱을 넘는다)
        tGo = Mathf.Max(tRelR + 0.45f, tImp - 0.20f);
        insidePos = doorBase - outward * EnterDepth;
        var ectrl = doorBase + outward * EnterCtrlOut - aRight * EnterCtrlSide;
        var enterPath = Bezier(stopPos, ectrl, insidePos, out float enterL);
        enter = new Mover(tGo, enterPath, enterL, EnterVmax, EnterAccT, EnterDecT, 1, 1);
        tY0 = enter.End;
        for (float x = tGo; x < enter.End; x += 1f / 600f)
            if (Vector3.Dot(enter.Pos(x) - doorBase, outward) <= 0.30f) { tY0 = x; break; }
        tYrel = tY0 + YankT;
        tShut = tY0 + YankT + (LeafOpenDeg - YankPeak * YankT / 2f) / ((YankPeak + YankEnd) / 2f);
        tFade = tShut - 0.60f;
        tEnd = tShut + 0.75f;
    }

    void AddGrip(bool left, float tc, float tr, float deg) => grips[left ? 0 : 1].Add(new Grip { Left = left, Tc = tc, Tr = tr, Deg = deg });

    // 2차 베지어 (거리 → 자리 표)
    static System.Func<float, Vector3> Bezier(Vector3 p0, Vector3 c, Vector3 p1, out float length)
    {
        const int n = 400;
        var pts = new Vector3[n + 1];
        var arc = new float[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float u = (float)i / n;
            pts[i] = (1 - u) * (1 - u) * p0 + 2 * (1 - u) * u * c + u * u * p1;
            if (i > 0) arc[i] = arc[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
        }
        length = arc[n];
        return d =>
        {
            d = Mathf.Clamp(d, 0f, arc[n]);
            int lo = 0, hi = n;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (arc[m] < d) lo = m; else hi = m; }
            float f = arc[hi] > arc[lo] ? (d - arc[lo]) / (arc[hi] - arc[lo]) : 0f;
            return Vector3.Lerp(pts[lo], pts[hi], f);
        };
    }

    // ===================== 소리 (한 시계) =====================
    void MakeCues()
    {
        StepCues(walk, 0.6f);
        AddCue(ProceduralAudio.Clang, wheelC, 0.15f, 1.15f, tRc);   // 장갑 낀 손이 쇠 테에 닿는다
        AddCue(ProceduralAudio.Clang, wheelC, 0.12f, 1.25f, tLc);
        AddCue(ProceduralAudio.Latch, wheelC, 0.5f, 0.95f, stT0[0]); // 뻑뻑하던 바퀴가 풀려 나간다
        for (int i = 0; i < StrokeDur.Length - 1; i++)                 // 획마다 돌기 시작할 때 쇠가 울기 시작한다
            if (StrokeDrv[i] != 'P') AddCue(ProceduralAudio.Creak, wheelC, 0.30f, Random.Range(1.05f, 1.15f), stT0[i]);
        // 래칫 딸깍: 바퀴 각이 -15°의 배수를 지나는 시각을 미리 셈한다 (프레임 빠르기와 상관없이 눈금마다 하나, 마지막 -210°는 멈춤쇠 걸쇠)
        float wEnd = stW0[StrokeDur.Length - 1] + StrokeDeg[StrokeDur.Length - 1];
        for (int n = 1; -15f * n > wEnd + 1e-3f; n++)
        {
            float lo = tStrain, hi = tU, target = -15f * n;
            for (int k = 0; k < 40; k++) { float m = (lo + hi) / 2; if (WheelAt(m) > target) lo = m; else hi = m; }
            AddCue(ProceduralAudio.Click, wheelC, 0.16f, 0.6f, hi);
        }
        AddCue(ProceduralAudio.Latch, wheelC, 0.85f, 0.8f, tU);      // 멈춤쇠에 걸려 잠금이 풀린다
        AddCue(EffectAudio.DoorUnlatch, wheelC, 0.6f, 1.0f, tU);
        StepCues(side, 0.5f);
        AddCue(ProceduralAudio.Clang, LeverPoint(0f, LeverYL), 0.12f, 1.3f, tLev); // 두 손이 레버에
        AddCue(EffectAudio.DoorUnlatch, door.position, 0.7f, 0.85f, tP);           // 문틀에서 떨어진다
        AddCue(ProceduralAudio.Creak, door.position, 0.7f, 0.65f, tP);          // 문짝이 움직이기 시작하며 운다
        StepCues(pullBack, 0.55f);
        AddCue(EffectAudio.DoorStop, LeafPoint(new Vector3(0, 1.05f, 0) + doorRight0 * 1.1f + hinge0, LeafOpenDeg), 0.8f, 0.9f, tImp); // 멈춤쇠에 쿵
        StepCues(enter, 0.55f);
        AddCue(ProceduralAudio.Click, YankPoint(LeafOpenDeg), 0.12f, 0.5f, tY0);  // 문짝 안쪽을 잡는다
        AddCue(() => EffectAudio.World("heavy_slam") ?? ProceduralAudio.DoorSlam(), door.position, 0.9f, 0.9f, tShut); // 문이 쾅 닫힌다
        AddCue(RadioAudio.DoorBoom, door.position, 0.8f, 1.1f, tShut);
    }

    // 한 구간의 발이 닿는 시각마다 발소리 (문 안쪽은 벙커 바닥)
    void StepCues(Mover m, float vol)
    {
        for (int n = 1; n <= m.N; n++)
        {
            float tn = m.TimeOfStep(n);
            var p = m.Pos(tn);
            var surf = Vector3.Dot(p - doorBase, outward) < 0f ? Footsteps.Surface.Bunker : Footsteps.Surface.Asphalt;
            AddCue(() => Footsteps.Clip(surf), p, vol, Random.Range(0.92f, 1.06f), tn);
        }
    }

    void AddCue(System.Func<AudioClip> pick, Vector3 pos, float vol, float pitch, float tEvent)
    {
        cues.Add(new Cue { Pick = pick, Pos = pos, Vol = vol, Pitch = pitch, TEvent = tEvent });
    }

    // 사건 1초 전에 녹음을 고르고 들리기 시작하는 순간(ShelterDeparture.AttackOf: 첫 -6 dB 0.01초 창)을 잰다. 그만큼 먼저 내고, 늦었으면 그만큼 앞을 건너뛴다
    // (닿음·부딪힘은 그 순간에, 오래 우는 삐걱은 움직이기 시작하는 순간에 시작한다. 건너뛸 때는 첫 프레임 소리를 0으로 두어 딸깍 튀지 않게)
    readonly List<(AudioSource src, float vol)> fadeIns = new List<(AudioSource, float)>();
    void FireCues(float t)
    {
        for (int i = 0; i < fadeIns.Count; i++) if (fadeIns[i].src != null) fadeIns[i].src.volume = fadeIns[i].vol;
        fadeIns.Clear();
        for (int i = 0; i < cues.Count; i++)
        {
            var c = cues[i];
            if (c.Fired) continue;
            if (!c.Picked)
            {
                if (t < c.TEvent - 1f) continue;
                c.Clip = c.Pick();
                c.Lead = c.Clip != null ? ShelterDeparture.AttackOf(c.Clip) / c.Pitch : 0f;
                c.Picked = true;
            }
            if (t < c.TEvent - c.Lead) continue;
            c.Fired = true;
            if (c.Clip == null) continue;
            var src = ProceduralAudio.PlayAt(c.Clip, c.Pos, c.Vol, c.Pitch);
            float late = t - (c.TEvent - c.Lead);
            if (src != null && late * c.Pitch > 0.003f)
            {
                src.time = Mathf.Min(c.Clip.length - 0.01f, late * c.Pitch);
                fadeIns.Add((src, src.volume));
                src.volume = 0f;
            }
            if (LogSync && src != null)
            {
                float onAt = t + (ShelterDeparture.AttackOf(c.Clip) - src.time) / c.Pitch, pkAt = t + (PlayerHands.PeakOf(c.Clip, 0.05f) - src.time) / c.Pitch;
                Debug.Log($"[귀환 소리] {c.Clip.name} 동작 {c.TEvent:F3}s 소리 시작(-6 dB) {onAt:F3}s 차이 {(onAt - c.TEvent) * 60f:+0.00;-0.00} 프레임, 가장 큰 순간 {pkAt:F3}s (낸 때 {t:F3}s, 프레임 {Time.frameCount})");
            }
        }
    }

    // ===================== 곡선 =====================
    static float Sq(float x) => x * x;
    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static float Smoother(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6f - 15f) + 10f); }
    static float Pull(float u, float c) { u = Mathf.Clamp01(u); float w = 1f - u; return 1f - (c + 2f) * Mathf.Pow(w, c + 1f) + (c + 1f) * Mathf.Pow(w, c + 2f); }
    static float PullHit(float u, float k) { u = Mathf.Clamp01(u); return (u * u / 2f - k * u * u * u / 3f) / (0.5f - k / 3f); }
    static Vector3 Hermite(Vector3 p0, Vector3 v0, Vector3 p1, Vector3 v1, float T, float u)
    {
        u = Mathf.Clamp01(u);
        float u2 = u * u, u3 = u2 * u;
        return (2f * u3 - 3f * u2 + 1f) * p0 + (u3 - 2f * u2 + u) * T * v0 + (-2f * u3 + 3f * u2) * p1 + (u3 - u2) * T * v1;
    }
    static float Noise(float x, float seed) => Mathf.PerlinNoise(x, seed) * 2f - 1f;
    // 조금 넘쳤다 돌아오는 용수철 (0 → 1, 시작 속도 0, 22% 넘침)
    static float Spring(float x)
    {
        if (x <= 0f) return 0f;
        const float z = 0.43f, w = 12f;
        float r = Mathf.Sqrt(1f - z * z);
        return 1f - Mathf.Exp(-z * w * x) * (Mathf.Cos(w * r * x) + z / r * Mathf.Sin(w * r * x));
    }
    static float ShakeOne(float t, float te, float a) => t < te ? 0f : a * Mathf.Exp(-(t - te) / 0.12f) * Smooth((t - te) / 0.03f);

    // ===================== 바퀴·문짝 =====================
    float WheelAt(float t)
    {
        if (t < tStrain) return 0f;
        if (t < tStrain + StrainT) return StrainDeg * Smooth((t - tStrain) / StrainT);
        int last = StrokeDur.Length - 1;
        for (int i = 0; i <= last; i++)
        {
            if (t >= stT0[i] + StrokeDur[i]) continue;
            if (StrokeDrv[i] == 'P') return stW0[i];
            float u = (t - stT0[i]) / StrokeDur[i];
            return stW0[i] + StrokeDeg[i] * (i == last ? PullHit(u, StrokeC[i]) : Pull(u, StrokeC[i]));
        }
        float k = StrokeC[last];
        float vImp = StrokeDeg[last] / StrokeDur[last] * (1f - k) / (0.5f - k / 3f);
        float tb = t - tU, wb = 2f * Mathf.PI * StopBounceHz;
        return stW0[last] + StrokeDeg[last] + (-StopBounceE * vImp / wb) * Mathf.Sin(wb * tb) * Mathf.Exp(-tb / StopBounceTau);
    }

    // 당겨 여는 문짝 각 (밖으로): 당기는 동안 각속도가 오르고, 손을 놓은 뒤 줄며 95° 멈춤쇠에 부딪는다
    float OpenAngle(float tt)
    {
        if (tt <= 0f) return 0f;
        if (tt < LeafRampT) { float u = tt / LeafRampT; return LeafPeak * LeafRampT * (u * u * u - 0.5f * u * u * u * u); }
        float th0 = LeafPeak * LeafRampT / 2f, tc = tt - LeafRampT;
        if (tc < leafCoastT) { float a = (LeafCoast - LeafPeak) / leafCoastT; return th0 + LeafPeak * tc + a * tc * tc / 2f; }
        float tb = tc - leafCoastT, wb = 2f * Mathf.PI * LeafBounceHz;
        return LeafOpenDeg - LeafBounceE * LeafCoast / wb * Mathf.Sin(wb * tb) * Mathf.Exp(-tb / LeafBounceTau);
    }

    float OpenTimeOf(float th)
    {
        float lo = 0f, hi = 3f;
        for (int k = 0; k < 50; k++) { float m = (lo + hi) / 2; if (OpenAngle(m) < th) lo = m; else hi = m; }
        return hi;
    }

    // 끌어 닫는 각: 0.25초 당겨 -110°/s까지, 놓은 뒤 -70°/s로 줄며 문틀에 쾅
    float CloseAngle(float tt)
    {
        if (tt <= 0f) return LeafOpenDeg;
        if (tt < YankT) { float u = tt / YankT; return LeafOpenDeg - YankPeak * YankT * (u * u * u - 0.5f * u * u * u * u); }
        float th1 = LeafOpenDeg - YankPeak * YankT / 2f, tc = tt - YankT, T = th1 / ((YankPeak + YankEnd) / 2f);
        if (tc < T) { float a = (YankPeak - YankEnd) / T; return th1 - (YankPeak * tc - a * tc * tc / 2f); }
        return 0f;
    }

    float LeafAt(float t) => t < tP ? 0f : t < tY0 ? OpenAngle(t - tP) : CloseAngle(t - tY0);

    // 문짝 위 한 점(연출 시작 때 자리)이 문짝 각 th에서 있는 곳
    Vector3 LeafPoint(Vector3 p0, float th) => hinge0 + Quaternion.AngleAxis(-th, Vector3.up) * (p0 - hinge0);
    Vector3 LeafDir(float th) => Quaternion.AngleAxis(-th, Vector3.up) * doorRight0;   // 경첩 → 문짝 끝
    Vector3 LeafNormal(float th) => Quaternion.AngleAxis(-th, Vector3.up) * doorFwd0;  // 문짝 바깥 면
    Vector3 LeverPoint(float th, float y) => hinge0 + LeafDir(th) * LeverR + LeafNormal(th) * LeverOut + Vector3.up * y;
    Vector3 YankPoint(float th) => hinge0 + LeafDir(th) * YankR + Vector3.up * YankY - LeafNormal(th) * 0.055f; // 문짝 안쪽 면의 손바닥 자리

    // 당기는 동안 몸 자리: 레버 앞에서 문짝이 열리는 만큼 바깥으로 비켜선다 (문짝이 몸을 지나가지 않게)
    Vector3 PullRoot(float th)
    {
        float kb = Smoother((th - SideOff0) / (LetGoR - SideOff0));
        float ka = Smoother((th - 36f) / 12f);
        var p = LeverPoint(th, 0f) + LeafNormal(th) * (LeverA0 + (LeverA1 - LeverA0) * ka) + LeafDir(th) * (LeverB0 + (LeverB1 - LeverB0) * kb);
        p.y = floorY;
        return p;
    }

    // 당기며 물러서는 동안 레버를 본다
    Vector3 PullFace(float t)
    {
        var d = LeverPoint(LeafAt(t), 0f) - PullPos(t);
        d.y = 0;
        return d.sqrMagnitude > 1e-6f ? d.normalized : -outward;
    }

    Vector3 PullPos(float t)
    {
        if (t <= tRelR) return PullRoot(Mathf.Min(OpenAngle(t - tP), LetGoR));
        return PullRoot(LetGoR) + LeafDir(LetGoR) * (0.10f * Smooth((t - tRelR) / 0.4f));
    }

    void SetWheel(float deg)
    {
        if (wheel != null) wheel.rotation = Quaternion.AngleAxis(-spin * deg, outward) * wheelRot0;
    }

    // 바퀴 테두리 위 한 점의 방향 (deg: 12시 = 0, 사람이 볼 때 시계 방향 +)
    Vector3 Radial(float deg) => Quaternion.AngleAxis(-spin * deg, outward) * Vector3.up;

    // ===================== 몸 =====================
    Mover MoverAt(float t)
    {
        if (t <= walk.End) return walk;
        if (t >= side.T0 && t <= side.End) return side;
        if (t >= pullBack.T0 && t <= pullBack.End) return pullBack;
        if (t >= enter.T0 && t <= enter.End) return enter;
        return null;
    }

    void Body(float t, float dt, Transform root)
    {
        var m = MoverAt(t);
        if (m != lastMover)
        {
            if (lastMover != null) { for (int k = 0; k < 2; k++) if (swing[k]) { swing[k] = false; feet[k] = footTgt[k]; } }
            if (m != null) { nLand[0] = nLand[1] = 0; swing[0] = swing[1] = false; actor.Set(CutsceneActor.Mode.Walk, 0.25f); }
            else actor.Set(CutsceneActor.Mode.Stand, 0.3f);
            lastMover = m;
        }
        float v = 0f;
        Vector3 face;
        if (m != null)
        {
            rootPos = m.Pos(t);
            v = m.Speed(t);
            bodySpeed = v;
            PlantFeet(m, t);
            float s = m.Sigma(t);
            actor.PhaseOverride = Mathf.PI * (s + (m.Lead == 1 ? 0f : 1f)); // 먼저 나가는 발이 홀수 σ에 닿는다 (CutsceneActor: 왼발 2πk, 오른발 π(2k+1))
            actor.RunAmount = Mathf.Clamp01(v / WalkVmax);
            var dir = m.Dir(t);
            face = m.FaceFixed ? m.FaceDir : m.FaceAt != null ? m.FaceAt(t) : dir.sqrMagnitude > 0f ? dir : root.forward;
        }
        else
        {
            bodySpeed = 0f;
            actor.RunAmount = 0f;
            face = t < tLev ? -outward : root.forward;
        }
        if (t >= tP && t < tGo)
        {
            // 당기는 동안 레버를 본다
            var lv = LeverPoint(LeafAt(t), 0f) - rootPos;
            lv.y = 0;
            if (lv.sqrMagnitude > 1e-4f) face = lv.normalized;
        }
        face.y = 0;
        root.position = rootPos;
        if (face.sqrMagnitude > 1e-6f) root.rotation = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), 1f - Mathf.Exp(-dt * 12f));
        actor.FootWorldL = feet[0];
        actor.FootWorldR = feet[1];
        actor.FootLiftL = m != null && swing[0] ? lift[0] : 0f;
        actor.FootLiftR = m != null && swing[1] ? lift[1] : 0f;

        // 몸통·머리·엉덩이 덧붙임
        float kv = m != null ? Mathf.Min(1f, v / 0.8f) : 0f;
        float drop = 0.02f + (WalkCrouch - 0.02f) * kv + (m != null ? WalkDip * kv * (0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * m.Sigma(t))) : 0f); // 걸음마다 디딜 때 내려앉고 디딘 다리 위로 올라선다
        float wheelK = Spring(t - tArr) * (1f - Smooth((t - tU) / 0.4f));      // 바퀴 앞: 무릎을 굽히고 숙여 손을 본다 (조금 넘쳤다 선다)
        var body = new Vector3(12f * wheelK, 0, 0);
        var head = new Vector3(10f * wheelK, 0, 0);
        drop += 0.025f * wheelK;
        float ks = Smooth((t - tStrain) / 0.2f) * (1f - Smooth((t - stT0[0] - 0.1f) / 0.25f)); // 처음 힘줄 때 몸이 굳고 떨린다
        body.x += 2f * ks + 0.6f * ks * Noise(t * 19f, 0.4f);
        body.z += 0.5f * ks * Noise(t * 23f, 0.8f);
        for (int i = 0; i < StrokeDur.Length; i++)
        {
            if (StrokeDrv[i] == 'P') continue;
            float u = (t - stT0[i]) / StrokeDur[i];
            if (u <= 0f || u >= 1f) continue;
            float e = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.5f);
            char d = StrokeDrv[i];
            if (d == 'R' || d == 'B') { body.y -= 6f * e; body.z -= 2f * e; head.y -= 8f * e; }      // 오른손이 위로 넘겨 당기면 몸통이 왼쪽으로 돈다
            if (d == 'L' || d == 'B') { body.y += 5f * e; body.z += 3f * e; drop += 0.015f * e; head.y += 8f * e; } // 왼손이 끌어내리면 몸이 내려앉으며 돈다
            if (d == 'B') body.x -= 3f * e; // 두 손으로 풀어낼 때 몸을 뒤로 젖혀 당긴다
        }
        if (t >= tP)
        {
            // 당기며 뒤로 젖힌다 (놓으면 바로 선다)
            float back = (1f - Smooth((t - tRelR) / 0.5f));
            body.x -= 10f * Smooth(Mathf.Min(OpenAngle(t - tP), LetGoR) / 15f) * back;
            drop += 0.03f * Smooth((t - tP) / 0.3f) * back;
        }
        float twist = Smooth((t - (tY0 - 0.3f)) / 0.3f) * (1f - Smooth((t - tYrel - 0.1f) / 0.5f)); // 들어서며 문짝 쪽(오른쪽)으로 돌아 끌어당긴다
        body.y += 20f * twist;
        head.y += 25f * twist;
        actor.BodyAdd = body;
        actor.HeadAdd = head;
        actor.DropAdd = drop;
    }

    // 발을 땅에 박는 걸음: 디딘 발은 월드에 고정, 흔드는 발만 떼던 자리 → 내다본 닿을 자리로 (닿을 자리는 길에서 미리 안다)
    void PlantFeet(Mover m, float t)
    {
        float s = m.Sigma(t);
        for (int k = 0; k < 2; k++)
        {
            float sideSign = k == 0 ? -1f : 1f;
            int first = k == m.Lead ? 1 : 2;
            if (!swing[k])
            {
                float lastLand = nLand[k] > 0 ? nLand[k] : (k == m.Lead ? first - 2 : -0.64f); // 첫 디딤발은 0.6걸음에 뗀다
                int nxt = nLand[k] > 0 ? nLand[k] + 2 : first;
                if (s >= lastLand + 2f * Stance - 1e-5f && nxt <= m.N)
                {
                    swing[k] = true; footLo[k] = feet[k]; sigLo[k] = s; nLand[k] = nxt;
                    float tl = m.TimeOfStep(nxt);
                    var pl = m.Pos(tl);
                    float vl = m.Speed(tl);
                    var dl = m.Dir(tl);
                    if (dl.sqrMagnitude < 1e-6f) dl = m.Dir(t);
                    if (dl.sqrMagnitude < 1e-6f) dl = -outward;
                    float cadl = Mover.Cadence(Mathf.Max(vl, 1e-3f)) * m.Scale;
                    float lh = vl > 1e-3f ? vl * Stance / cadl : 0f;
                    var fc = m.FaceFixed ? m.FaceDir : m.FaceAt != null ? m.FaceAt(tl) : dl;
                    var rl = Vector3.Cross(Vector3.up, new Vector3(fc.x, 0, fc.z).normalized);
                    var tg = pl + dl * lh + rl * (HipX * sideSign);
                    tg.y = floorY;
                    footTgt[k] = tg;
                }
            }
            if (swing[k])
            {
                int n = nLand[k];
                float w = Mathf.Clamp01((s - sigLo[k]) / Mathf.Max(1e-5f, n - sigLo[k]));
                feet[k] = footLo[k] + (footTgt[k] - footLo[k]) * Smoother(w);
                feet[k].y = floorY;
                // 들림: 뒤꿈치가 먼저 올라오고 앞으로 나가며 내려온다 (CutsceneActor 걸음과 같은 꼴), 빠를수록 높이
                lift[k] = (0.03f + 0.07f * Mathf.Clamp01(m.Speed(t) / 1.2f)) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(w, 0.72f)), 1.3f);
                if (s >= n - 1e-5f) { swing[k] = false; feet[k] = footTgt[k]; lift[k] = 0f; }
            }
        }
    }

    // ===================== 손 =====================
    // 바퀴 테를 걸어 쥔 손: 테 관이 판에 70% 묻혀 손가락이 뒤로 못 들어가므로, 손바닥은 테 앞·바깥을 덮고 손가락은 문 쪽·바깥으로 감는다.
    // 손가락 방향은 손바닥 면 안에서 아래팔 쪽으로 55°까지 돌리고, 그래도 65° 넘게 꺾이면 손 전체를 15°까지 기울인다 (손목이 사람 범위 안)
    void WheelPose(bool left, float deg, out Vector3 palm, out Quaternion rot, out Vector3 pole)
    {
        var r = Radial(deg);
        var tube = wheelC + r * WheelRadius;
        var np = (-outward * 0.55f - r * 0.84f).normalized;
        var f0 = (-outward * 0.84f + r * 0.55f).normalized;
        palm = tube - np * (TubeRadius + 0.016f);
        var shp = (left ? actor.Rig.ArmL : actor.Rig.ArmR).position;
        pole = shp + aRight * (left ? -0.45f : 0.45f) + Vector3.down * 0.3f + outward * 0.05f;
        var f = f0;
        var fa = f0;
        for (int it = 0; it < 3; it++)
        {
            var wr = palm - f * actor.Rig.PalmDepth;
            fa = (wr - ActorElbow(shp, wr, pole)).normalized;
            var fp = Vector3.ProjectOnPlane(fa, np).normalized;
            float angF = Vector3.Angle(f0, fp);
            f = angF > 1e-3f ? Vector3.RotateTowards(f0, fp, Mathf.Min(angF, 55f) * Mathf.Deg2Rad, 0f) : f0;
        }
        float b0 = Vector3.Angle(fa, f);
        if (b0 > 65f)
        {
            var tilt = Quaternion.AngleAxis(Mathf.Min(15f, b0 - 65f), Vector3.Cross(f, fa));
            f = tilt * f; np = tilt * np;
        }
        rot = CutsceneActor.HandRotation(left, np, f);
    }

    Vector3 WheelPalm(float deg)
    {
        var r = Radial(deg);
        return wheelC + r * WheelRadius - (-outward * 0.55f - r * 0.84f).normalized * (TubeRadius + 0.016f);
    }

    Vector3 ActorElbow(Vector3 sh, Vector3 wr, Vector3 pole)
    {
        float a = actor.Rig.UpperArmLen, b = actor.Rig.ForearmLen;
        var to = wr - sh;
        float d = Mathf.Clamp(to.magnitude, 0.05f, a + b - 0.002f);
        var u = to.normalized;
        var v = Vector3.ProjectOnPlane(pole - sh, u).normalized;
        float c = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        return sh + a * (c * u + Mathf.Sqrt(1f - c * c) * v);
    }

    float RimDeg(Grip g, float t) => g.Deg + WheelAt(t) - WheelAt(g.Tc);
    Vector3 RimVel(Grip g, float t)
    {
        const float e = 1e-3f;
        return (WheelPalm(RimDeg(g, t + e)) - WheelPalm(RimDeg(g, t - e))) / (2f * e);
    }

    // 레버를 쥔 손: 왼손은 손바닥이 레버를 보고 손가락이 문짝 쪽으로 감고, 오른손은 손바닥이 문짝을 보고 손가락이 레버 너머로 건다 (두 엄지 위)
    void LeverPose(bool left, float th, out Vector3 palm, out Quaternion rot)
    {
        var bar = LeverPoint(th, left ? LeverYL : LeverYR);
        var dv = LeafDir(th);
        var n = LeafNormal(th);
        Vector3 palmN = left ? -dv : -n, fing = left ? -n : -dv;
        palm = bar - palmN * 0.023f;
        rot = CutsceneActor.HandRotation(left, palmN, fing);
    }

    // 한 손의 이번 프레임 (바퀴 쥐기·되가져오기 → 레버 → 문짝 안쪽 끌기). 쥐는 몫에 맞춰 손가락을 감는다
    void Hand(bool left, float t)
    {
        var gs = grips[left ? 0 : 1];
        var first = gs[0];
        var last = gs[gs.Count - 1];
        float tLeverEnd = left ? tRelL : tRelR;
        Vector3 palm = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        Vector3? pole = null;
        float w = 0f, gripCurl = 0.75f;
        var shp = (left ? actor.Rig.ArmL : actor.Rig.ArmR).position;
        var aR = actor.transform.right;
        float sd = left ? -1f : 1f;
        int cur = -1, prev = -1, next = -1;
        for (int k = 0; k < gs.Count; k++)
        {
            if (gs[k].Tc <= t && t <= gs[k].Tr) cur = k;
            if (gs[k].Tr <= t) prev = k;
            if (gs[k].Tc > t && next < 0) next = k;
        }
        if (t < last.Tr + 0.3f)
        {
            if (cur >= 0) { WheelPose(left, RimDeg(gs[cur], t), out palm, out rot, out var pl); pole = pl; w = 1f; }
            else if (t < first.Tc)
            {
                // 첫 뻗기: 테 앞에서 다가가 붙는다
                float u = (t - (first.Tc - 0.30f)) / 0.30f;
                WheelPose(left, first.Deg, out palm, out rot, out var pl);
                pole = pl;
                palm += outward * (0.08f * Sq(1f - Smoother(u)));
                w = Smooth(u / 0.83f);
            }
            else if (prev >= 0 && next >= 0)
            {
                // 되가져오기: 테 속도로 떠나 사람 쪽으로 7 cm 들렸다가 다음 자리의 테 속도로 닿는다
                var gp = gs[prev];
                var gn = gs[next];
                float tr = gp.Tr, tc = gn.Tc, u = (t - tr) / (tc - tr), b = Sq(Mathf.Sin(Mathf.PI * u));
                WheelPose(left, RimDeg(gp, tr), out var p0, out var r0, out _);
                WheelPose(left, gn.Deg, out var p1, out var r1, out var pl);
                palm = Hermite(p0, RimVel(gp, tr), p1, RimVel(gn, tc), tc - tr, u) + outward * (0.07f * b);
                rot = Quaternion.Slerp(r0, r1, Smoother(u));
                pole = pl;
                w = 1f;
            }
            else
            {
                // 바퀴를 놓고 손을 내린다
                float u = (t - last.Tr) / 0.3f;
                WheelPose(left, RimDeg(last, last.Tr), out palm, out rot, out var pl);
                palm += outward * (0.08f * Smooth(u));
                pole = pl;
                w = 1f - Smooth(u);
            }
        }
        else if (t >= tLev - 0.35f && t < tLeverEnd + 0.25f)
        {
            // 레버: 옆걸음 끝에 두 손이 닿고, 당기다 비켜서며 놓는다
            float th = Mathf.Min(LeafAt(t), left ? LetGoL : LetGoR);
            LeverPose(left, th, out palm, out rot);
            float ur = (t - (tLev - 0.35f)) / 0.35f;
            palm += outward * (0.06f * Sq(1f - Smoother(ur)));
            pole = shp + aR * (0.35f * sd) + Vector3.down * 0.35f - actor.transform.forward * 0.1f;
            w = Smooth(ur / 0.85f) * (1f - Smooth((t - tLeverEnd) / 0.25f));
            gripCurl = 0.9f;
        }
        else if (!left && t >= tY0 - 0.30f && t < tYrel + YankFadeT)
        {
            // 문턱에서 오른손이 문짝 안쪽 면을 잡아 끌어당긴다. 놓은 뒤에는 손이 문짝 속도로 떠나 YankFollowTau에 걸쳐 처진다 (문짝의 옛 자리로 팔을 뻗지 않게)
            float th = t <= tYrel ? LeafAt(t) : LeafAt(tYrel) + (LeafAt(tYrel + 1e-3f) - LeafAt(tYrel - 1e-3f)) / 2e-3f * YankFollowTau * (1f - Mathf.Exp(-(t - tYrel) / YankFollowTau));
            palm = YankPoint(th);
            if (t > tYrel) { var carry = enter.Pos(t) - enter.Pos(tYrel); carry.y = 0f; palm += carry; } // 놓은 손은 몸과 함께 간다 (sim A9c)
            rot = CutsceneActor.HandRotation(false, LeafNormal(th), Vector3.up);
            float ur = (t - (tY0 - 0.30f)) / 0.30f;
            palm -= LeafNormal(th) * (0.06f * Sq(1f - Smoother(ur)));
            pole = shp + aR * 0.4f + Vector3.down * 0.3f;
            w = Smooth(ur / 0.85f) * (1f - Smooth((t - tYrel) / YankFadeT));
            gripCurl = 0.8f;
        }
        actor.LockHand(left, palm, rot, pole, w);
        // 손가락: 닿기 0.06초 전부터 0.12초에 감고, 떼기 0.04초 전부터 0.08초에 편다 (공중에서는 0.3)
        float g = 0f;
        foreach (var gr in gs) g = Mathf.Max(g, Contact(t, gr.Tc, gr.Tr));
        g = Mathf.Max(g, Contact(t, tLev, tLeverEnd));
        if (!left) g = Mathf.Max(g, Contact(t, tY0, tYrel));
        float squeeze = 0f;
        if (cur >= 0)
            for (int i = 0; i < StrokeDur.Length; i++)
            {
                char d = StrokeDrv[i];
                if (d != 'B' && d != (left ? 'L' : 'R')) continue;
                float u = (t - stT0[i]) / StrokeDur[i];
                if (u > 0f && u < 1f) squeeze = Mathf.Max(squeeze, Mathf.Sin(Mathf.PI * u));
            }
        // 손가락 굽힘은 늘 이어진다: 손을 붙이는 무게 w만큼 (펴짐 0.3 → 쥠) 쪽으로, 나머지는 걸음에 맞춘 느슨한 손 (서면 0.55, 걸으면 0.8까지).
        // (예전에는 w가 0.01을 넘는 프레임에 주먹 1.0 ↔ 0.3이 한 번에 바뀌었다)
        float baseCurl = 0.55f + 0.25f * Mathf.Clamp01(bodySpeed / 1.0f);
        float curl = Mathf.Lerp(baseCurl, Mathf.Lerp(0.3f, gripCurl + 0.1f * squeeze, g), w);
        if (left) actor.CurlOverrideL = curl; else actor.CurlOverrideR = curl;
    }

    static float Contact(float t, float tc, float tr) => Smooth((t - (tc - 0.06f)) / 0.12f) * (1f - Smooth((t - (tr - 0.04f)) / 0.08f));

    // ===================== 카메라 =====================
    // 길가에서 손에 든 듯 조금 흔들리며 문과 사람 사이를 본다. 바퀴를 돌리는 동안 다가가고(시야 44 → 38) 당길 때 물러난다 (→ 42)
    void CamUpdate(float t, float dt)
    {
        float kIn = dollyOk ? Smoother((t - (tArr - 0.2f)) / (tU - (tArr - 0.2f))) : 0f;
        float kOut = dollyOk ? Smoother((t - tP) / 0.8f) : 0f;
        var pos = camPos0 + dollyDir * (DollyIn * kIn - DollyOut * kOut);
        var camRight = Vector3.Cross(Vector3.up, dollyDir).normalized;
        pos += camRight * (0.008f * Noise(t * 0.35f, 3.1f)) + Vector3.up * (0.008f * Noise(t * 0.31f, 7.7f));
        cam.fieldOfView = CamFov - 6f * kIn + 4f * kOut;
        var target = Vector3.Lerp(doorBase + Vector3.up * 1.1f, actor.Rig.Head.position, 0.55f);
        aimPoint = Vector3.SmoothDamp(aimPoint, target, ref aimVel, 0.25f, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
        var rot = Quaternion.LookRotation(aimPoint - pos, Vector3.up);
        float yaw = 0.35f * Noise(t * 0.35f, 1.3f) + 0.08f * Noise(t * 1.3f, 5.2f);
        float pitch = 0.35f * Noise(t * 0.33f, 2.4f) + 0.08f * Noise(t * 1.2f, 6.1f);
        float sh = ShakeOne(t, tU, 0.35f) + ShakeOne(t, tImp, 0.6f) + ShakeOne(t, tShut, 0.9f); // 멈춤쇠·문짝 쿵·문 쾅
        rot = rot * Quaternion.Euler(pitch + sh * Noise(t * 31f, 1.1f), yaw + 0.5f * sh * Noise(t * 29f, 0.6f), 0.75f * sh * Noise(t * 27f, 2.3f));
        cam.transform.SetPositionAndRotation(pos, rot);
    }

    // 문짝과 바퀴를 경첩 축(문짝 -x 아래 가장자리) 아래로 옮긴다. 축은 해치 그룹의 자식이다
    // (처음 버전은 문구멍용 검은 판을 이 축의 자식으로 잘못 붙여 1.5m 앞 허공에 세웠다. 이제 벙커 자체가 속이 비어 그 판이 필요 없다)
    void MakePivot()
    {
        pivot = new GameObject("HatchPivot").transform;
        pivot.SetParent(hatch, false);
        pivot.position = door.TransformPoint(new Vector3(-0.55f, -1.05f, 0));
        pivot.rotation = door.rotation;
        door.SetParent(pivot, true);
        if (wheel != null) wheel.SetParent(pivot, true);
        var col = door.GetComponent<Collider>();
        if (col != null) col.enabled = false;
    }
}
