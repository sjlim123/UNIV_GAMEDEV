using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 방공호를 나설 때의 1인칭 연출 (3인칭 컷씬이 아니라 그대로 1인칭). 한 시계(tau)가 카메라·두 손·바퀴·문짝·소리를 같은 프레임에 움직인다 (Update, 실행 순서 -100: PlayerController·PlayerHands보다 먼저).
// 든 물건을 내려놓고 손전등도 넣은 뒤 문 앞으로 걸어가 무릎을 굽히고(눈 7 cm 낮춤) 바퀴 앞 38 cm에 선다.
// 두 손이 올라와 붉은 바퀴 테의 관(지름 34 mm)을 실제로 쥔다: 손등이 보이게 테 앞을 덮고 네 손가락은 갈고리로 테 바깥을 돌아 뒤로 감아 밀어 넣고,
// 손바닥 홈에 관이 놓이면 엄지가 테 안쪽에서 맞서 감는다 (테 뒤와 문짝 판 사이가 1.8~3.1 cm라 손가락은 판에 닿지 않게 감는다: tools/sim_motion.py D7·D7c).
// 뻑뻑한 바퀴에 한 번 힘을 주고(2.5°), 두 손으로 확 풀어낸 뒤 손을 번갈아 바꿔 쥐며(hand-over-hand) 모두 300° 돌린다. 쥔 손은 테와 함께 움직이고(미끄러짐 0),
// 쉬는 손은 엄지를 펴고 갈고리 손을 테 바깥으로 5 cm 빼낸 뒤 테 바깥을 따라 다음 자리로 가 다시 밀어 넣는다. 팔꿈치는 늘 굽어 있고 손목 꺾임은 사람 범위 안.
// 마지막 획이 멈춤쇠에 걸려 덜컥 서면, 한 걸음 들어서며 두 손바닥을 머리 높이의 문짝 판에 대고 밀어 연다 (문짝이 다 빨라질 때까지 민다). 문짝은 경첩 끝 멈춤쇠에 쾅 부딪고,
// 그 사이 문틈으로 뛰어 나간다: 걸음마다 머리가 내려앉고(발이 닿는 순간 가장 낮다) 기울며, 두 팔은 어깨에서 흔들리는 진자로(팔꿈치 75~105° 굽힘) 다리와 반대로 젓는다.
// 보이는 몸의 다리도 같은 걸음 시계(PlayerShadowBody.CineStepPhase)로 디딘다.
// 발소리·쥐는 소리·바퀴 딸깍(실제 각도 15°마다)·걸쇠·문 쾅은 녹음이 들리기 시작하는 순간이 그 동작의 프레임에 오게 미리 낸다 (삐걱은 움직이기 시작할 때).
// 씬에는 문 뒤에 벽이 있으므로(복도 북쪽 벽) 그 벽 조각을 잠시 감추고 통로를 코드로 세운다 (바닥·벽·천장은 복도의 재질을 그대로 쓴다. 못 찾으면 예전의 검은 통로).
// GameManager.StartExpedition이 LoadRoutine 전에 Play를 기다린다
[DefaultExecutionOrder(-100)]
public class ShelterDeparture : MonoBehaviour
{
    // ===== 수치 (tools/sim_motion.py가 이 줄들을 읽어 같은 값으로 점검한다) =====
    const float StandOff = 0.38f;       // 눈에서 바퀴 가운데까지 수평 거리 (m)
    const float EyeWorkDrop = 0.07f;    // 바퀴 앞에서 무릎을 굽혀 낮춘 눈높이
    const float EyeRunDrop = 0.03f;     // 달릴 때 눈높이
    const float LookUp = 0.28f;         // 바퀴 가운데보다 이만큼 위를 본다 (두 손이 다 화면에 든다)
    const float WheelRadius = 0.2f, TubeRadius = 0.017f; // 빌더(GameSceneBuilder.ShelterDoors)의 테 반지름·관 반지름
    const float StrainT = 0.42f, StrainDeg = -2.5f;      // 처음 힘줄 때 (뻑뻑해 조금만 밀린다)
    // 획: B 두 손, P 쉼(왼손 바꿔 쥐기), L 왼손, R 오른손. 마지막 획은 멈춤쇠에 걸린다 (끝 속도가 남는다)
    const string StrokeDrv = "BPLRLR";
    static readonly float[] StrokeDur = { 0.52f, 0.40f, 0.50f, 0.52f, 0.50f, 0.44f };
    static readonly float[] StrokeDeg = { -52.5f, 0f, -66f, -73f, -67f, -39f }; // 획 끝이 15° 눈금(래칫)에 걸치지 않게
    static readonly float[] StrokeC = { 2.2f, 0f, 1.6f, 1.6f, 1.6f, 0.75f };
    static readonly float[] GripDeg = { 80f, -35f, -22f, 89f, -22f, 85f }; // 쥐는 테 각도 (12시 0, 시계 +): R, L, L, R, L, R 순
    const float StopBounceHz = 6f, StopBounceTau = 0.05f, StopBounceE = 0.15f;
    const float ShoveDelay = 0.35f;     // 바퀴가 멈춘 뒤 문짝이 움직이기까지
    const float LeafRampT = 0.10f, LeafPeak = 210f, LeafImpact = 100f, LeafOpenDeg = 96f, LeafBounceE = 0.2f, LeafBounceHz = 4f, LeafBounceTau = 0.12f;
    static readonly Vector3 PushR = new Vector3(0.30f, 0.40f, -0.0529f), PushL = new Vector3(-0.28f, 0.42f, -0.0522f); // 문짝 판 겉면 (문 로컬, tools/leaf_depth.py 광선 측정)
    const float PushStep = 0.30f, PushTilt = -0.08f; // 바퀴가 멈추고 이만큼 뒤 들어서는 걸음과 함께 두 손바닥이 닿는다. 손가락은 위로, 몸 가운데 쪽으로 조금 (+면 바깥. 바깥으로 기울이면 손목이 자쪽으로 30° 꺾인다: sim D4b)
    const float RunDelay = 0.08f, RunSpeed = 2.3f, RunAccT = 0.75f, RunStride = 0.75f, RunS0 = 0.5f, RunPathX = 0.28f, RunLength = 2.35f, RunBob = 0.05f;
    const float ReleaseTau = 0.04f, RunBlendT = 0.25f; // 문짝에서 뗀 손이 문짝 속도로 떠나 처지는 시간, 달리는 팔로 섞이는 시간
    // 달리며 젓는 팔: 어깨 진자 (위팔이 앞 50°·뒤 -40°로 흔들리고, 팔꿈치는 앞 105°·뒤 75°로 굽는다. 앞으로 올 때 손이 몸 가운데로 9 cm)
    const float RunSwingF = 62f, RunSwingB = -40f, RunElbowF = 103f, RunElbowB = 75f, RunIn = 0.09f; // 12-04 플레이 사진: 앞 끝 주먹이 화면 아래 끝(눈 아래 약 28°)에 들어오게 (전에는 50·105로 39°, 화면 밖)
    // 1인칭 팔 (PlayerHands의 private 값 복사: 어깨·팔꿈치 방향·위팔·아래팔·관 축. tools/sim_motion.py C1이 살아 있는 PlayerHands.cs와 맞는지 본다)
    static readonly Vector3 ShoulderLocal = new Vector3(0.19f, -0.27f, -0.08f), ElbowPole = new Vector3(0.35f, -0.6f, 0.1f);
    const float UpperArm = 0.30f, Forearm = 0.27f;
    static readonly Vector3 PowerAxis = new Vector3(0f, 1f, 0.4f).normalized;
    // 쥔 손바닥의 법선: 문 쪽 SeatNpFront, 바퀴 축 쪽 SeatNpRadial. 손등이 보이게 테 앞을 덮고 네 손가락은 테 바깥을 돌아 뒤로 감는다
    // (테 뒤와 문짝 판 사이는 1.8~3.1 cm라 손가락이 테 뒤로 깊이 들어갈 수 없다: 0.55/0.84로 쥐면 가운데·약지가 판에 3.5 mm 묻혔다. 0.85면 손목이 76° 꺾인다. tools/release_search2.py, sweep_grip.py)
    const float SeatNpFront = 0.70f, SeatNpRadial = 0.714f;
    // 손가락 (엄지·검지·가운데·약지·새끼 × [벌림, 뿌리, 가운데, 끝]): 34 mm 관을 감싼 손 (HandRig.WrapFinger로 셈, tools/grip_sim.py).
    // 엄지는 휜 테(토러스)에 맞춰 다시 셈 (tools/thumb_search.py: 벌림 30°로 테 안쪽에서 맞선다). 힘줄 때는 더 굽히지 않고(관에 이미 닿아 있다) 손가락을 모은다
    static readonly float[] WrapPose = { 30, 35, 10, 25, 3, 41, 45, 33, 0, 48, 52, 38, -3, 48, 52, 38, -6, 45, 50, 36 };
    static readonly float[] SqueezePose = { 30, 35, 10, 25, 1, 41, 45, 33, 0, 48, 52, 38, -1, 48, 52, 38, -3, 45, 50, 36 };
    // 갈고리 쥐기: 네 손가락은 감은 채 테에 밀어 넣고 빼며 (판에 닿지 않는다), 엄지만 닿은 뒤 감고 놓기 전에 편다. 엄지를 펴면 관이 엄지 쪽 틈으로 빠진다
    // 엄지: 닿기 CloseLead 전부터 CloseT에 감고, 놓기 OpenLead 전부터 OpenT에 편다 (PlayerHands가 28/s로 따라온다)
    const float CloseLead = 0.04f, CloseT = 0.10f, OpenLead = 0.10f, OpenT = 0.08f;
    // 손이 테에서 빠지고 들어오는 쪽: 바깥(+반지름)에서 사람 쪽으로 SlideDeg
    const float SlideDeg = 15f;
    // 쉬는 손은 다른 손이 다음 획을 시작하고 ReleaseAfter 뒤에 놓는다. 마지막 손은 바퀴가 멈추고 LastRelease 뒤에 (0: 마지막 획은 엄지를 편 네 손가락 갈고리로 당겨 멈춤쇠에 건다.
    // 늦게 놓으면 들어서며 다가가는 어깨 때문에 테에서 빼는 손목이 자쪽으로 33° 꺾인다: sim D4b)
    const float ReleaseAfter = 0.04f, LastRelease = 0.0f;
    // 되가져오기 (m, 초): 테에서 UnhookOff 빼고(UnhookT), 테 바깥을 따라 가며 사람 쪽으로 ReturnLift 들고, 마지막 SetT는 곧게 밀어 넣는다. 첫 뻗기는 테 바깥 PreSeatOff에서 들어온다
    const float UnhookT = 0.08f, SetT = 0.09f, UnhookOff = 0.05f, ReturnLift = 0.04f, PreSeatOff = 0.08f;
    static readonly float[] PushThumb = { -5f, -10f, 5f, 0f }; // 문짝을 미는 편 손의 엄지 (HandRig.Open의 엄지는 판에 6 mm 묻힌다: tools/push_thumb.py)
    const float PushOpenT = 0.12f;    // 마지막에 테에서 빼낸 뒤 이 시간에 걸쳐 손가락을 편다 (테 가까이에서 펴면 손가락이 판에 묻힌다)
    const float PushArc = 0.08f;      // 빼낸 손이 문짝으로 올라가는 길이 사람 쪽으로 부푸는 정도 (m)

    // 플레이 시험용 (기본 꺼짐): 소리마다 들리기 시작한 시각, 손목 자리 오차·손목 꺾임 최대값, 걸음 시계와 다리 발 높이 CSV를 Console에 남긴다
    public static bool LogSync;

    struct Grip { public int Side; public float Tc, Tr, Deg; }
    // 소리 하나: 동작 사건 시각(TEvent)에 녹음이 들리기 시작하는 순간(AttackOf)이 오게 낸다
    class Cue
    {
        public System.Func<AudioClip> Pick;
        public AudioClip Clip;
        public Vector3 Pos;
        public bool Flat, Picked, Fired;
        public float Vol, Pitch, TEvent, Lead;
    }

    Transform exitGroup, door, wheel, pivot, camAnchor, tunnel;
    GameObject hiddenWall;
    PlayerController pc;
    PlayerHands hands;
    PlayerFlashlight fl;
    GameManager gm;
    AudioSource breath;
    bool lightWasOut;
    Vector3 front, pRight, wheelC, standAt, fromPos, hinge0, doorUp0, doorFwd0;
    Vector3 pushR0, pushL0, freeEdgeOpen;
    Quaternion wheelRot0, baseRot, fromRot, doorRot0, pivotLocal0;
    float spin = 1f;   // 바퀴 각도의 부호 (사람이 볼 때 시계 방향이 +가 되게 맞춘다)
    float floorY, eyeWork, eyeRun, palmGap = 0.0239f;
    // 한 시계
    float tau;
    bool active, done, faded, lightBack, debris;
    // 계획 (Plan에서 한 번 정한다)
    float A; int steps;
    float tRs, tRc, tLs, tLc, tStrain, tU, tS, tRun, tEnd, tFade, tLoff0, tLoff1, tRel, tImp, leafCoastT, wEnd;
    readonly float[] stT0 = new float[6], stW0 = new float[6];
    readonly List<Grip>[] sideGrips = { new List<Grip>(), new List<Grip>() }; // [0] 왼손, [1] 오른손
    float[] apContacts;
    readonly List<float> runContacts = new List<float>();
    readonly List<Cue> cues = new List<Cue>();
    readonly bool[] reachTaken = new bool[2];
    readonly Vector3[] reachLocal = new Vector3[2];
    readonly Quaternion[] reachLocalRot = new Quaternion[2];
    // 손가락 배열 (매 프레임 고쳐 쓴다)
    readonly float[] fingL = new float[HandRig.PoseLength], fingR = new float[HandRig.PoseLength], scratch = new float[HandRig.PoseLength];
    float[] reachPose, hookPose, airPose, pushPose;
    readonly List<(AudioSource src, float vol)> fadeIns = new List<(AudioSource, float)>();
    // 시험 기록
    readonly Vector3[] lastReq = new Vector3[2];
    readonly bool[] lastReqOn = new bool[2];
    float maxWristErr, maxBend;
    System.Text.StringBuilder legCsv;
    Transform footL, footR;

    public static IEnumerator Play()
    {
        var go = new GameObject("ShelterDeparture");
        var d = go.AddComponent<ShelterDeparture>();
        yield return d.Run();
        Destroy(go);
    }

    IEnumerator Run()
    {
        pc = PlayerController.Instance;
        hands = PlayerHands.Instance;
        var exit = FindAnyObjectByType<ShelterExit>();
        if (pc == null || exit == null) yield break;
        exitGroup = exit.transform.parent;
        door = exit.transform;
        wheel = exitGroup != null ? exitGroup.Find("Wheel") : null;
        gm = GameManager.Instance;
        gm.UI.SetLetterbox(true);
        if (hands != null) hands.SetStowed(true); // 든 물건을 내려놓는다 (손이 내려갔다 빈손으로 올라온다)
        fl = PlayerFlashlight.Instance;
        lightWasOut = fl != null && fl.IsOut;
        if (lightWasOut) fl.SetOut(false); // 두 손으로 돌려야 하므로 손전등도 넣는다 (나서며 다시 꺼낸다)
        if (hands != null && hands.Right != null) palmGap = hands.Right.PalmGap;

        front = -door.forward;                      // 문의 앞면은 -Z (복도 쪽)
        pRight = Vector3.Cross(Vector3.up, -front); // 문을 보고 선 사람의 오른쪽
        floorY = pc.transform.position.y;
        eyeWork = pc.EyeBaseHeight - EyeWorkDrop;   // 무릎을 굽힌다 (보이는 몸은 눈높이를 따라 웅크린다)
        eyeRun = pc.EyeBaseHeight - EyeRunDrop;
        wheelC = wheel != null ? wheel.position : door.position + front * 0.1f + Vector3.up * 0.05f;
        wheelRot0 = wheel != null ? wheel.rotation : Quaternion.identity;
        if (Vector3.Dot(Radial(60f), pRight) < 0) spin = -1f;
        standAt = new Vector3(wheelC.x, floorY + eyeWork, wheelC.z) + front * StandOff;
        baseRot = Quaternion.LookRotation(wheelC + Vector3.up * LookUp - standAt, Vector3.up); // 21.5° 내려다본다: 바퀴와 두 손이 화면 아래쪽 가운데
        // 문짝 (경첩·밀 자리·멈춤쇠에 닿는 끝): 연출 시작 때의 문 자세 기준
        doorRot0 = door.rotation;
        doorUp0 = door.up;
        doorFwd0 = door.forward;
        hinge0 = door.TransformPoint(new Vector3(-0.6f, -1.1f, 0));
        pushR0 = door.TransformPoint(PushR);
        pushL0 = door.TransformPoint(PushL);
        freeEdgeOpen = LeafPoint(door.TransformPoint(new Vector3(0.6f, 0f, 0f)), LeafOpenDeg);
        camAnchor = new GameObject("DepartureCam").transform;
        camAnchor.position = pc.cameraRoot.position;
        camAnchor.rotation = pc.cameraRoot.rotation;
        fromPos = camAnchor.position;
        fromRot = camAnchor.rotation;
        // 복도 램프 빛이 손과 바퀴에 닿는 느낌의 약한 보조광 (머리 위 왼쪽, 그림자 없음): 팔·손이 어둠에 묻히지 않는다
        var fill = new GameObject("DepartureFill").AddComponent<Light>();
        fill.transform.SetParent(camAnchor, false);
        fill.transform.localPosition = new Vector3(-0.25f, 0.3f, -0.1f);
        fill.type = LightType.Point;
        fill.color = new Color(1f, 0.82f, 0.66f);
        fill.intensity = 0.32f;
        fill.range = 2.6f;
        fill.shadows = LightShadows.None;
        BuildTunnel(front);

        Plan();
        MakeCues();
        // 손 모양: 갈고리(네 손가락은 감은 채, 엄지만 벌려 편다), 다가가는 손(펴진 채, 엄지는 벌린 채), 공중에서 조금 푼 손, 문짝을 미는 편 손
        hookPose = (float[])WrapPose.Clone();
        for (int j = 1; j < 4; j++) hookPose[j] = 0f;
        reachPose = new float[HandRig.PoseLength];
        HandRig.Blend(HandRig.Relaxed, HandRig.Open, 0.6f, reachPose);
        reachPose[0] = WrapPose[0];
        airPose = (float[])HandRig.Relaxed.Clone();
        for (int j = 0; j < 4; j++) airPose[j] = hookPose[j];
        pushPose = (float[])HandRig.Open.Clone();
        for (int j = 0; j < 4; j++) pushPose[j] = PushThumb[j];
        breath = gameObject.AddComponent<AudioSource>();
        breath.playOnAwake = false;
        breath.loop = true;
        breath.spatialBlend = 0f;
        breath.volume = 0f;
        breath.clip = ProceduralAudio.RunBreath();

        tau = 0f;
        active = true;
        Evaluate(0f);
        while (!done) yield return null;
    }

    void Update()
    {
        if (!active || done) return;
        if (LogSync) LogFrame();
        tau += Time.deltaTime;
        Evaluate(tau);
    }

    // 지난 프레임에 준 손목 자리와 PlayerHands가 실제로 놓은 자리 (이번 Update 앞 = 지난 프레임의 결과), 손목 꺾임, 다리 발 높이
    void LogFrame()
    {
        for (int i = 0; i < 2; i++)
        {
            var wt = i == 1 ? hands?.RightWrist : hands?.LeftWrist;
            if (wt == null || !lastReqOn[i]) continue;
            maxWristErr = Mathf.Max(maxWristErr, Vector3.Distance(wt.position, lastReq[i]));
            maxBend = Mathf.Max(maxBend, Quaternion.Angle(Quaternion.identity, wt.localRotation));
        }
        if (legCsv == null)
        {
            legCsv = new System.Text.StringBuilder("tau,CineStepPhase,leftFootY,rightFootY\n");
            foreach (var t in pc.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!n.Contains("foot") && !n.Contains("ankle")) continue;
                if (footL == null && n.Contains("left")) footL = t;
                if (footR == null && n.Contains("right")) footR = t;
            }
        }
        var ph = PlayerShadowBody.CineStepPhase;
        legCsv.Append(tau.ToString("F4")).Append(',').Append(ph.HasValue ? ph.Value.ToString("F4") : "").Append(',')
              .Append(footL != null ? footL.position.y.ToString("F4") : "").Append(',').Append(footR != null ? footR.position.y.ToString("F4") : "").Append('\n');
    }

    void OnDestroy()
    {
        // 중간에 끊겨도 보이는 몸이 연출 박자에 묶여 남지 않게
        PlayerShadowBody.CineStepPhase = null;
        PlayerShadowBody.CineRunAmount = 0f;
    }

    // ===================== 계획: 한 시계의 모든 시각 =====================
    void Plan()
    {
        float dist = Vector3.Distance(new Vector3(fromPos.x, 0, fromPos.z), new Vector3(standAt.x, 0, standAt.z));
        steps = Mathf.Clamp(Mathf.RoundToInt(dist / 0.65f), 1, 3);
        A = 1.5f * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(dist / 2f));
        tRs = Mathf.Max(0.45f, A - 0.35f); tRc = A + 0.20f;   // 오른손 뻗기 시작 / 테에 닿음
        tLs = Mathf.Max(0.60f, A - 0.20f); tLc = A + 0.32f;   // 왼손: 반 박자 늦게 (손전등 끄는 딸깍 뒤)
        tStrain = A + 0.40f;
        float t = tStrain + StrainT, W = StrainDeg;
        for (int i = 0; i < StrokeDur.Length; i++) { stT0[i] = t; stW0[i] = W; t += StrokeDur[i]; W += StrokeDeg[i]; }
        tU = t; wEnd = W;
        tS = tU + ShoveDelay;
        leafCoastT = (LeafOpenDeg - LeafPeak * LeafRampT / 2f) / ((LeafPeak + LeafImpact) / 2f);
        tImp = tS + LeafRampT + leafCoastT;
        tRun = tS + RunDelay;
        tEnd = tS + RunLength;
        tFade = tEnd - 1.10f;
        tLoff0 = tEnd - 0.85f; tLoff1 = tEnd - 0.65f;
        tRel = tS + LeafRampT; // 문짝이 다 빨라질 때까지 두 손바닥으로 민다
        // 쥐기 (닿는 시각, 놓는 시각, 테 각도): 처음 두 손 → 쉼 동안 왼손 → 획마다 쉬는 손이 다음 자리로
        float End(int i) => stT0[i] + StrokeDur[i];
        AddGrip(1, tRc, stT0[2] + ReleaseAfter, GripDeg[0]);
        AddGrip(-1, tLc, End(0) + 0.02f, GripDeg[1]);
        AddGrip(-1, End(1) - 0.02f, stT0[3] + ReleaseAfter, GripDeg[2]);
        AddGrip(1, End(2) - 0.07f, stT0[4] + ReleaseAfter, GripDeg[3]);
        AddGrip(-1, End(3) - 0.10f, stT0[5] + ReleaseAfter, GripDeg[4]);
        AddGrip(1, End(4) - 0.10f, tU + LastRelease, GripDeg[5]);
        // 다가가기 발이 닿는 시각 (steps·SmoothStep(t/A)가 정수)
        apContacts = new float[steps];
        for (int n = 1; n <= steps; n++)
        {
            float lo = 0f, hi = A;
            for (int k = 0; k < 50; k++) { float m = (lo + hi) / 2; if (steps * Smooth(m / A) < n) lo = m; else hi = m; }
            apContacts[n - 1] = hi;
        }
        // 달리기 발이 닿는 시각 (걸음 시계 s가 정수)
        runContacts.Clear();
        for (int n = 1; n < 40; n++)
        {
            float lo = tRun, hi = tEnd + 1f;
            if (RunS(hi) < n) break;
            for (int k = 0; k < 50; k++) { float m = (lo + hi) / 2; if (RunS(m) < n) lo = m; else hi = m; }
            runContacts.Add(hi);
        }
    }

    void AddGrip(int side, float tc, float tr, float deg) => sideGrips[side > 0 ? 1 : 0].Add(new Grip { Side = side, Tc = tc, Tr = tr, Deg = deg });

    // ===================== 소리 (한 시계) =====================
    // 모든 소리는 녹음이 들리기 시작하는 순간(AttackOf: 가장 큰 창의 -6 dB를 처음 넘는 0.01초 창)이 그 동작의 프레임에 오게 낸다:
    // 닿음·부딪힘(발·손·걸쇠·멈춤쇠·문 쾅)은 그 순간에, 오래 우는 쇠 소리(바퀴·문짝 삐걱)는 움직이기 시작하는 순간에 시작한다.
    // (가장 큰 순간에 맞추면 latch_0·heavy_slam_0·door_stop_0처럼 앞에 큰 소리가 먼저 있는 녹음이 동작보다 0.1~0.3초 먼저 들렸다)
    void MakeCues()
    {
        foreach (var tc in apContacts) AddCue(() => Footsteps.Clip(Footsteps.Surface.Bunker), Vector3.zero, true, 0.45f, Random.Range(0.94f, 1.06f), tc);
        AddCue(ProceduralAudio.Clang, wheelC, false, 0.18f, 1.15f, tRc);           // 장갑 낀 손이 쇠 테에 닿는다 (작게)
        AddCue(ProceduralAudio.Clang, wheelC, false, 0.14f, 1.25f, tLc);
        AddCue(ProceduralAudio.Latch, wheelC, false, 0.55f, 0.95f, stT0[0]);       // 뻑뻑하던 바퀴가 풀려 나간다
        for (int i = 0; i < StrokeDur.Length - 1; i++)                              // 획마다 돌기 시작할 때 쇠가 울기 시작한다
            if (StrokeDrv[i] != 'P') AddCue(ProceduralAudio.Creak, wheelC, false, 0.30f, Random.Range(1.05f, 1.15f), stT0[i]);
        // 래칫 딸깍: 바퀴 각이 -15°의 배수를 지나는 시각을 미리 셈한다 (프레임 빠르기와 상관없이 눈금마다 하나, 마지막 -300°는 멈춤쇠 걸쇠)
        for (int n = 1; -15f * n > wEnd + 1e-3f; n++)
        {
            float lo = tStrain, hi = tU, target = -15f * n;
            for (int k = 0; k < 40; k++) { float m = (lo + hi) / 2; if (WheelAt(m) > target) lo = m; else hi = m; }
            AddCue(ProceduralAudio.Click, wheelC, false, 0.16f, Random.Range(0.55f, 0.65f), hi);
        }
        AddCue(ProceduralAudio.Latch, wheelC, false, 0.9f, 0.8f, tU);              // 멈춤쇠에 걸린다 (잠금이 풀림)
        AddCue(EffectAudio.DoorUnlatch, wheelC, false, 0.6f, 1.0f, tU);
        AddCue(() => Footsteps.Clip(Footsteps.Surface.Bunker), Vector3.zero, true, 0.5f, Random.Range(0.94f, 1.04f), tU + PushStep); // 들어서는 걸음 = 두 손바닥이 닿는다
        AddCue(EffectAudio.DoorUnlatch, door.position, false, 0.7f, 0.85f, tS);    // 문틀에서 떨어진다
        AddCue(ProceduralAudio.Creak, door.position, false, 0.6f, 0.75f, tS);      // 문짝이 움직이기 시작하며 운다
        AddCue(() => EffectAudio.World("heavy_slam") ?? ProceduralAudio.DoorSlam(), freeEdgeOpen, false, 0.8f, 0.9f, tImp); // 멈춤쇠에 쾅
        foreach (var tc in runContacts)
            if (tc <= tEnd) AddCue(() => Footsteps.Clip(Footsteps.Surface.Bunker), Vector3.zero, true, 0.75f, Random.Range(0.94f, 1.08f), tc);
    }

    void AddCue(System.Func<AudioClip> pick, Vector3 pos, bool flat, float vol, float pitch, float tEvent)
    {
        cues.Add(new Cue { Pick = pick, Pos = pos, Flat = flat, Vol = vol, Pitch = pitch, TEvent = tEvent });
    }

    // 녹음이 들리기 시작하는 순간 (초): 0.01초 창(겹치지 않게, PlayerHands.PeakOf와 같은 창)의 에너지가 가장 큰 창의 25%(-6 dB)를 처음 넘는 창의 가운데
    static readonly Dictionary<AudioClip, float> attacks = new Dictionary<AudioClip, float>();
    public static float AttackOf(AudioClip clip)
    {
        if (clip == null) return 0f;
        if (attacks.TryGetValue(clip, out float a)) return a;
        a = 0f;
        try
        {
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int n = clip.samples, ch = Mathf.Max(1, clip.channels);
            var data = new float[n * ch];
            if (n > 0 && clip.loadState == AudioDataLoadState.Loaded && clip.GetData(data, 0))
            {
                int win = Mathf.Max(1, clip.frequency / 100), nw = n / win;
                var e = new float[nw];
                float best = 0f;
                for (int wi = 0; wi < nw; wi++)
                {
                    float s = 0f;
                    for (int k = wi * win * ch, end = (wi + 1) * win * ch; k < end; k++) s += data[k] * data[k];
                    e[wi] = s;
                    if (s > best) best = s;
                }
                for (int wi = 0; wi < nw; wi++)
                    if (e[wi] >= best * 0.25f) { a = (wi + 0.5f) * win / clip.frequency; break; }
            }
        }
        catch (System.Exception) { a = 0f; }
        attacks[clip] = a;
        return a;
    }

    // 사건 1초 전에 녹음을 고르고 들리기 시작하는 순간(AttackOf)을 잰다. 그만큼 먼저 내고, 늦었으면 그만큼 앞을 건너뛴다 (건너뛸 때는 첫 프레임 소리를 0으로 두어 딸깍 튀지 않게)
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
                c.Lead = c.Clip != null ? AttackOf(c.Clip) / c.Pitch : 0f;
                c.Picked = true;
            }
            if (t < c.TEvent - c.Lead) continue;
            c.Fired = true;
            if (c.Clip == null) continue;
            var src = ProceduralAudio.PlayAt(c.Clip, c.Pos, c.Vol, c.Pitch, c.Flat ? 0f : 1f);
            float late = t - (c.TEvent - c.Lead);
            if (src != null && late * c.Pitch > 0.003f)
            {
                src.time = Mathf.Min(c.Clip.length - 0.01f, late * c.Pitch);
                fadeIns.Add((src, src.volume));
                src.volume = 0f;
            }
            if (LogSync && src != null)
            {
                float onAt = t + (AttackOf(c.Clip) - src.time) / c.Pitch, pkAt = t + (PlayerHands.PeakOf(c.Clip, 0.05f) - src.time) / c.Pitch;
                Debug.Log($"[출발 소리] {c.Clip.name} 동작 {c.TEvent:F3}s 소리 시작(-6 dB) {onAt:F3}s 차이 {(onAt - c.TEvent) * 60f:+0.00;-0.00} 프레임, 가장 큰 순간 {pkAt:F3}s (낸 때 {t:F3}s, 프레임 {Time.frameCount})");
            }
        }
    }

    // ===================== 한 프레임 =====================
    void Evaluate(float t)
    {
        // 1) 카메라 (눈): 이번 프레임 자리를 PlayerController·PlayerHands보다 먼저 정한다
        CameraAt(t, out var camPos, out var camRot);
        camAnchor.SetPositionAndRotation(camPos, camRot);
        float blend = Mathf.Clamp01(t / 0.35f);
        pc.SetCinematic(camAnchor, blend);
        if (blend >= 1f) pc.cameraRoot.SetPositionAndRotation(camPos, camRot); // 어느 Update가 먼저 돌든 손이 이번 프레임 카메라로 풀린다

        // 2) 바퀴와 문짝
        float W = WheelAt(t);
        if (pivot == null)
        {
            SetWheel(W);
            if (t >= tS)
            {
                Vfx.DoorDebris(Vfx.DoorKind.Steel, door.TransformPoint(new Vector3(-0.6f, 1.1f, 0)), door.TransformPoint(new Vector3(0.6f, 1.1f, 0)), front, 1.4f);
                MakePivot();
                pivotLocal0 = pivot.localRotation;
            }
        }
        if (pivot != null) pivot.localRotation = pivotLocal0 * Quaternion.Euler(0, -LeafAt(t), 0);

        // 3) 두 손
        if (hands != null)
        {
            DriveHand(1, t, camPos, camRot);
            DriveHand(-1, t, camPos, camRot);
        }

        // 4) 보이는 몸의 다리: 같은 걸음 시계 (정수 = 발이 닿는다, 짝수 오른발)
        PlayerShadowBody.CineStepPhase = BodyStep(t);
        PlayerShadowBody.CineRunAmount = t >= tRun ? Mathf.Clamp01(RunSpeedAt(t) / RunSpeed) : 0f;

        // 5) 소리·숨·화면
        FireCues(t);
        if (t >= tRun)
        {
            if (breath.clip != null && !breath.isPlaying) breath.Play();
            breath.volume = 0.35f * Smooth((t - tRun) / 0.4f) * (1f - Smooth((t - (tEnd - 0.4f)) / 0.4f)) * GameSettings.CategoryVolume(SoundCategory.Effects);
        }
        if (t >= tRun) CameraMotion.FovPunch(4f * Smooth((t - tRun) / 0.5f) * Mathf.Clamp01(RunSpeedAt(t) / RunSpeed)); // 빨라지는 만큼 시야가 벌어진다 (FovPunch는 큰 값을 지키고, 줄면 CameraMotion이 7/s로 되돌린다)
        if (!faded && t >= tFade) { faded = true; gm.StartCoroutine(gm.UI.Fade(1, 0.95f)); } // 끝 0.15초 전에 다 검다 (그 뒤 레터박스를 내린다)
        if (!lightBack && t >= tLoff1)
        {
            lightBack = true;
            // 왼팔 Lock을 다 푼 뒤에 넣어 둔 손전등을 다시 꺼낸다 (도시에서 꺼낸 채 시작)
            // 다시 꺼냈을 때 50cm 앞 철문이 손전등에 하얗게 날아가지 않게 (넣을 때가 아니라 여기서 낮춘다: 끄는 딸깍이 손 동작에 맞춰 늦게 나므로, 넣을 때 낮추면 꺼지기 전 0.1~0.3초 동안 불이 30%로 어두워져 보였다)
            if (fl != null) fl.Dim = 0.3f;
            if (lightWasOut && fl != null && !fl.IsOut) fl.SetOut(true);
        }
        if (t >= tEnd)
        {
            gm.UI.SetLetterbox(false);
            PlayerShadowBody.CineStepPhase = null;
            PlayerShadowBody.CineRunAmount = 0f;
            if (breath != null) breath.Stop();
            if (LogSync)
            {
                Debug.Log($"[출발 손] 손목 자리 오차 최대 {maxWristErr * 1000f:F2} mm (목표 0.5 mm 밑), 손목 꺾임 최대 {maxBend:F1}° (70° 밑)");
                if (legCsv != null) Debug.Log("[출발 다리] 걸음 시계·발 높이 CSV (발소리 시각은 [출발 소리] 줄)\n" + legCsv);
            }
            if (hands != null)
            {
                // 화면이 검을 때 두 손을 놓는다 (예전처럼 Lock 0으로 끝난다)
                hands.LockRight(Vector3.zero, Quaternion.identity, 0f);
                hands.LockLeft(Vector3.zero, Quaternion.identity, 0f);
            }
            done = true;
            active = false;
            // 카메라·손·문은 씬이 바뀌며 사라진다 (복구하지 않는다)
        }
    }

    // ===================== 곡선 =====================
    static float Sq(float x) => x * x;
    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static float Smoother(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6f - 15f) + 10f); }
    // 힘주어 당기기: 속도 ∝ u(1-u)^c (두 끝 속도 0, 가장 빠른 때 u = 1/(1+c))
    static float Pull(float u, float c) { u = Mathf.Clamp01(u); float w = 1f - u; return 1f - (c + 2f) * Mathf.Pow(w, c + 1f) + (c + 1f) * Mathf.Pow(w, c + 2f); }
    // 멈춤쇠에 걸리는 당기기: 속도 ∝ u(1-k·u) (끝 속도가 남는다)
    static float PullHit(float u, float k) { u = Mathf.Clamp01(u); return (u * u / 2f - k * u * u * u / 3f) / (0.5f - k / 3f); }
    static Vector3 Hermite(Vector3 p0, Vector3 v0, Vector3 p1, Vector3 v1, float T, float u)
    {
        u = Mathf.Clamp01(u);
        float u2 = u * u, u3 = u2 * u;
        return (2f * u3 - 3f * u2 + 1f) * p0 + (u3 - 2f * u2 + u) * T * v0 + (-2f * u3 + 3f * u2) * p1 + (u3 - u2) * T * v1;
    }
    static float Noise(float x, float seed) => Mathf.PerlinNoise(x, seed) * 2f - 1f;

    // ===================== 바퀴·문짝·달리기 시계 =====================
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
        // 멈춤쇠에 부딪혀 조금 되튄다
        float k = StrokeC[last];
        float vImp = StrokeDeg[last] / StrokeDur[last] * (1f - k) / (0.5f - k / 3f);
        float tb = t - tU, wb = 2f * Mathf.PI * StopBounceHz;
        return wEnd + (-StopBounceE * vImp / wb) * Mathf.Sin(wb * tb) * Mathf.Exp(-tb / StopBounceTau);
    }

    // 문짝 각 (통로 쪽으로): 두 손이 미는 0.15초 동안 각속도가 오르고, 줄며 96°의 멈춤쇠에 쾅 부딪는다
    float LeafAt(float t)
    {
        float tt = t - tS;
        if (tt <= 0f) return 0f;
        if (tt < LeafRampT) { float u = tt / LeafRampT; return LeafPeak * LeafRampT * (u * u * u - 0.5f * u * u * u * u); }
        float th0 = LeafPeak * LeafRampT / 2f, tc = tt - LeafRampT;
        if (tc < leafCoastT) { float a = (LeafImpact - LeafPeak) / leafCoastT; return th0 + LeafPeak * tc + a * tc * tc / 2f; }
        float tb = tc - leafCoastT, wb = 2f * Mathf.PI * LeafBounceHz;
        return LeafOpenDeg - LeafBounceE * LeafImpact / wb * Mathf.Sin(wb * tb) * Mathf.Exp(-tb / LeafBounceTau);
    }

    // 문짝 위 한 점(연출 시작 때 자리)이 문짝 각 th에서 있는 곳
    Vector3 LeafPoint(Vector3 p0, float th) => hinge0 + Quaternion.AngleAxis(-th, doorUp0) * (p0 - hinge0);

    float RunSpeedAt(float t)
    {
        float tt = t - tRun;
        if (tt <= 0f) return 0f;
        float x = Mathf.Min(1f, tt / RunAccT);
        return RunSpeed * (1f - (1f - x) * (1f - x) * (1f - x));
    }

    float RunDist(float t)
    {
        float tt = t - tRun;
        if (tt <= 0f) return 0f;
        if (tt < RunAccT) { float x = tt / RunAccT; return RunSpeed * RunAccT * (x - (1f - Mathf.Pow(1f - x, 4f)) / 4f); }
        return RunSpeed * RunAccT * 0.75f + RunSpeed * (tt - RunAccT);
    }

    // 달리기 걸음 시계: 정수 = 발이 닿는다 = 발소리 = 머리가 가장 낮다 (짝수 오른발)
    float RunS(float t) => RunS0 + RunDist(t) / RunStride;

    // 보이는 몸의 걸음 시계: 다가가기 → (바퀴 앞에 선 채) → 들어서는 한 걸음 → 밀며 반 걸음 → 달리기. 달리기 구간은 RunS와 짝수만큼 차이 (팔 젓기와 같은 발)
    float BodyStep(float t)
    {
        float b0 = (steps + 1) % 2;
        if (t < A) return b0 + steps * Smooth(t / A);
        float tst0 = tU + 0.02f, tst1 = tU + PushStep;
        if (t < tst0) return b0 + steps;
        if (t < tst1) return b0 + steps + Smooth((t - tst0) / (tst1 - tst0));
        if (t < tRun) return b0 + steps + 1f + 0.5f * Smooth((t - tst1) / (tRun - tst1));
        return RunS(t) + b0 + steps + 1f;
    }

    // ===================== 카메라 (눈) =====================
    // 바탕 자세 + 시간에 대한 덧붙임 (모든 구간에서 이어진다). 흔들림도 camAnchor에 직접 (pc.Shake는 연출 중 보이지 않는다)
    void CameraAt(float t, out Vector3 pos, out Quaternion rot)
    {
        Vector3 basePos;
        Quaternion brot;
        if (t < A)
        {
            float u = t / A, E = Smooth(u), s = steps * E;
            float bob = -StepAmpApproach(s) * (0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * s)); // 발이 닿는 순간 가장 낮다
            float env = Mathf.Sin(Mathf.PI * u);
            basePos = Vector3.Lerp(fromPos, standAt, E) + Vector3.up * bob + pRight * (0.008f * Mathf.Sin(Mathf.PI * s) * env);
            brot = Quaternion.Slerp(fromRot, baseRot, E) * Quaternion.Euler(0, 0, 0.6f * Mathf.Sin(Mathf.PI * s) * env);
        }
        else
        {
            float ts = t - A; // 마지막 걸음에 내려앉은 머리가 튀지 않고 풀린다 (임계 감쇠)
            basePos = standAt + Vector3.up * (-0.026f * (1f + ts / 0.07f) * Mathf.Exp(-ts / 0.07f));
            brot = baseRot;
        }
        float pitch = 0, roll = 0, lean = 0, side = 0, yaw = 0, drop = 0;
        float kReach = Smooth((t - tRs) / (tLc - tRs)); // 손을 뻗으며 살짝 숙이고 다가선다
        pitch += 1.5f * kReach; lean += 0.012f * kReach;
        float ks = StrainEnv(t);                      // 처음 힘줄 때: 내려앉고 기울고 떨린다
        drop -= 0.012f * ks; roll += 1.2f * ks; pitch += 1.0f * ks;
        float trem = (0.0015f + 0.001f * ks) * ks;
        for (int i = 0; i < StrokeDur.Length; i++)
        {
            if (StrokeDrv[i] == 'P') continue;
            float u = (t - stT0[i]) / StrokeDur[i];
            if (u <= 0f || u >= 1f) continue;
            float e = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.5f);
            char d = StrokeDrv[i];
            if (d == 'R' || d == 'B') { yaw -= 2.5f * e; side -= 0.015f * e; drop += 0.004f * e; roll += 2f * e; }   // 오른손이 위로 넘겨 당긴다
            if (d == 'L' || d == 'B') { drop -= 0.018f * e; side -= 0.010f * e; roll += 3f * e; pitch += 1.5f * e; } // 왼손이 왼쪽 아래로 끌어내린다
            lean += 0.006f * e;
        }
        float kset = Smooth((t - tU - 0.02f) / 0.30f); // 풀린 뒤: 문짝(위)을 올려다보며 다가선다
        lean += 0.03f * kset; drop -= 0.010f * kset; pitch -= 10f * kset;
        float tst0 = tU + 0.02f, tst1 = tU + PushStep;    // 들어서는 한 걸음 (경첩 반대쪽으로 비스듬히): 발이 닿는 순간(= 손바닥이 닿는 순간) 머리가 가장 낮다
        if (t > tst0)
        {
            float us = Mathf.Clamp01((t - tst0) / (tst1 - tst0));
            lean += 0.16f * Smooth(us); side += 0.10f * Smooth(us);
            drop -= 0.012f * (us < 1f ? Sq(Mathf.Sin(Mathf.PI * us / 2f)) : (1f + (t - tst1) / 0.06f) * Mathf.Exp(-(t - tst1) / 0.06f));
        }
        float nx = Noise(t * 19f, 0.7f) * trem, nz = Noise(t * 23f, 0.3f) * trem;
        pos = basePos - front * (lean + nz) + pRight * (side + nx) + Vector3.up * drop;
        rot = brot * Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch, 0, 0) * Quaternion.Euler(0, 0, roll);
        if (t >= tS)
        {
            // 뛰어 나간다: 걸음 시계 s로 머리 출렁임(닿을 때 가장 낮다)·좌우 흔들림·기울기·끄덕임. 문짝이 도는 경첩 쪽을 피해 열리는 쪽으로 달린다
            float s = RunS(t), d = RunDist(t);
            float kx = Smoother(d / 1.2f), kr = Smoother((t - tS) / 0.55f);
            float bob = -StepAmpRun(s) * (0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * s));
            float sw = Smooth((t - tRun) / 0.3f);
            pos += -front * d + pRight * ((RunPathX - 0.10f) * kx + 0.018f * Mathf.Sin(Mathf.PI * s) * sw);
            pos.y = Mathf.Lerp(pos.y, floorY + eyeRun, kr) + bob;
            var runRot = Quaternion.LookRotation(-front - Vector3.up * Mathf.Tan(3f * Mathf.Deg2Rad), Vector3.up);
            float nod = 0.9f * sw * Sq(Mathf.Max(0f, Mathf.Cos(2f * Mathf.PI * (s - 0.06f))));
            rot = Quaternion.Slerp(rot, runRot, kr) * Quaternion.Euler(0, 0.8f * Mathf.Sin(Mathf.PI * s) * sw, 0) * Quaternion.Euler(nod, 0, 0) * Quaternion.Euler(0, 0, 1.8f * Mathf.Sin(Mathf.PI * s) * sw);
        }
        float sh = ShakeAt(t);
        rot = rot * Quaternion.Euler(0.8f * sh * Noise(t * 31f, 1.1f), 0, 0) * Quaternion.Euler(0, 0, 0.6f * sh * Noise(t * 27f, 2.3f));
        pos += pRight * (0.003f * sh * Noise(t * 29f, 0.4f)) + Vector3.up * (0.003f * sh * Noise(t * 33f, 0.9f));
    }

    float StrainEnv(float t) => Smooth((t - tStrain) / 0.2f) * (1f - Smooth((t - stT0[0] - 0.1f) / 0.25f));

    // 걸음마다 고정된 출렁임 크기 (반걸음 자리에서 바뀐다: 그 자리는 출렁임·기울기가 0이라 이어진다)
    float StepAmpApproach(float s)
    {
        int n = Mathf.FloorToInt(s + 0.5f);
        if (n <= 0 || n > apContacts.Length) return 0f;
        return 0.026f * Mathf.Sin(Mathf.PI * (apContacts[n - 1] / A) / 2f);
    }

    float StepAmpRun(float s)
    {
        int n = Mathf.FloorToInt(s + 0.5f);
        if (n <= 0 || n > runContacts.Count) return 0f;
        return RunBob * Smooth((runContacts[n - 1] - tS) / 0.3f);
    }

    // 짧은 흔들림: 바퀴가 멈춤쇠에 걸림 0.6, 문짝이 멈춤쇠에 쾅 1.0, 첫 걸음 0.5 (30 ms에 오르고 0.12초에 사그라든다)
    float ShakeAt(float t)
    {
        float sh = ShakeOne(t, tU, 0.6f) + ShakeOne(t, tImp, 1.0f);
        if (runContacts.Count > 0) sh += ShakeOne(t, runContacts[0], 0.5f);
        return sh;
    }

    static float ShakeOne(float t, float te, float a) => t < te ? 0f : a * Mathf.Exp(-(t - te) / 0.12f) * Smooth((t - te) / 0.03f);

    // ===================== 손 =====================
    // 바퀴 테의 deg 자리를 쥔 손 (파워 그립): 관이 손바닥 홈(손 좌표 G)에 놓이고, 손바닥은 문 쪽·바퀴 축 쪽을 보며(손등이 보인다), 네 손가락은 테 바깥을 돌아 뒤로 감는다
    void SeatPose(float deg, int side, out Vector3 wr, out Quaternion rot)
    {
        var r = Radial(deg);
        var P = wheelC + r * WheelRadius;
        var T = side > 0 ? Radial(deg - 90f) : Radial(deg + 90f);
        var Np = (-front * SeatNpFront - r * SeatNpRadial).normalized;
        var upv = side > 0 ? Vector3.Cross(T, Np) : Vector3.Cross(Np, T);
        rot = Quaternion.LookRotation(T, upv) * Quaternion.Inverse(Quaternion.LookRotation(PowerAxis, Vector3.forward));
        wr = P - rot * new Vector3(-side * (0.012f + palmGap + TubeRadius), 0f, 0.07f);
    }

    Vector3 SeatWrist(float deg, int side) { SeatPose(deg, side, out var w, out _); return w; }

    // 쥔 손의 테 각도: 닿은 자리에서 바퀴가 돈 만큼 (손과 테가 함께 간다)
    float RimDeg(Grip g, float t) => g.Deg + WheelAt(t) - WheelAt(g.Tc);

    Vector3 RimVel(Grip g, float t)
    {
        const float e = 1e-3f;
        return (SeatWrist(RimDeg(g, t + e), g.Side) - SeatWrist(RimDeg(g, t - e), g.Side)) / (2f * e);
    }

    // 문짝 판에 댄 손바닥 (문짝 각 th): 손바닥 겉면 가운데가 판에서 3 mm, 손가락은 위로 (PushTilt: 몸 가운데 쪽으로 조금)
    void PushPose(int side, float th, out Vector3 wr, out Quaternion rot)
    {
        var q = Quaternion.AngleAxis(-th, doorUp0);
        var Q = LeafPoint(side > 0 ? pushR0 : pushL0, th);
        var n = q * (-doorFwd0);                                            // 판의 사람 쪽 법선
        var fing = q * (doorRot0 * new Vector3(PushTilt * side, 1f, 0f).normalized);
        rot = FpHandRot(-n, fing, side < 0);
        wr = Q + n * 0.003f - rot * new Vector3(-side * (0.012f + palmGap), 0f, 0.06f);
    }

    // 달리며 젓는 팔 (카메라 기준): 어깨 진자. 위팔이 어깨에서 앞 RunSwingF°·뒤 RunSwingB°로 흔들리고 팔꿈치는 앞에서 RunElbowF°, 뒤에서 RunElbowB°로 굽는다.
    // 앞으로 올 때 손이 몸 가운데로 RunIn 모인다. 손은 아래팔과 나란히, 엄지는 어깨 쪽 (PlayerHands가 같은 팔꿈치를 풀므로 손목이 꺾이지 않는다).
    // pump = -cos(πs): 오른발(짝수 s)이 닿을 때 오른팔이 뒤 끝. amp: 빨라질수록 크게. k: 0 뒤 끝 ~ 1 앞 끝
    static void RunHand(float s, int side, float amp, out Vector3 local, out Quaternion localRot, out float k)
    {
        float q = -Mathf.Cos(Mathf.PI * s) * side * amp;
        k = 0.5f + 0.5f * q;
        float th = Mathf.Lerp(RunSwingB, RunSwingF, k) * Mathf.Deg2Rad, ph = Mathf.Lerp(RunElbowB, RunElbowF, k) * Mathf.Deg2Rad;
        var sh = new Vector3(ShoulderLocal.x * side, ShoulderLocal.y, ShoulderLocal.z);
        local = sh + UpperArm * new Vector3(0f, -Mathf.Cos(th), Mathf.Sin(th)) + Forearm * new Vector3(0f, -Mathf.Cos(th + ph), Mathf.Sin(th + ph));
        local.x -= side * RunIn * k * k;
        var el = ElbowFor(sh, local, sh + new Vector3(ElbowPole.x * side, ElbowPole.y, ElbowPole.z));
        var fa = (local - el).normalized;
        var n0 = Vector3.ProjectOnPlane(sh - el, fa).normalized;
        localRot = Quaternion.LookRotation(fa, n0);
    }

    // 팔뚝과 나란히 편 손목 (엄지 방향은 h를 따른다): 공중에서 옮길 때 손목이 꺾여 보이지 않게
    Quaternion Relaxed(Quaternion h, Vector3 wr, Vector3 camPos, Quaternion camRot, int side)
    {
        var sh = camPos + camRot * new Vector3(ShoulderLocal.x * side, ShoulderLocal.y, ShoulderLocal.z);
        var pole = sh + camRot * new Vector3(ElbowPole.x * side, ElbowPole.y, ElbowPole.z);
        var dir = wr - ElbowFor(sh, wr, pole);
        return dir.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(dir, h * Vector3.up) : h;
    }

    static Vector3 ElbowFor(Vector3 sh, Vector3 wr, Vector3 pole)
    {
        var to = wr - sh;
        float d = Mathf.Clamp(to.magnitude, 0.05f, UpperArm + Forearm - 0.002f);
        var u = to.normalized;
        var v = Vector3.ProjectOnPlane(pole - sh, u).normalized;
        float c = Mathf.Clamp((UpperArm * UpperArm + d * d - Forearm * Forearm) / (2f * UpperArm * d), -1f, 1f);
        return sh + UpperArm * (c * u + Mathf.Sqrt(1f - c * c) * v);
    }

    // 갈고리 손이 테에서 빠지고 들어오는 쪽: 바깥(+반지름)에서 사람 쪽으로 SlideDeg (엄지를 펴면 관이 엄지 쪽 틈으로 빠진다)
    Vector3 SlideDir(float deg)
    {
        float a = SlideDeg * Mathf.Deg2Rad;
        return (Radial(deg) * Mathf.Cos(a) + front * Mathf.Sin(a)).normalized;
    }

    float WheelRate(float t) => (WheelAt(t + 1e-3f) - WheelAt(t - 1e-3f)) / 2e-3f;

    static float Hermite1(float p0, float v0, float p1, float v1, float T, float u)
    {
        u = Mathf.Clamp01(u);
        float u2 = u * u, u3 = u2 * u;
        return (2f * u3 - 3f * u2 + 1f) * p0 + (u3 - 2f * u2 + u) * T * v0 + (-2f * u3 + 3f * u2) * p1 + (u3 - u2) * T * v1;
    }

    // 되가져오는 동안 테에서 뗀 정도: UnhookT에 빠지고 마지막 SetT에 밀어 넣는다
    static float ReturnEnv(float tr, float tc, float t) => Smooth((t - tr) / UnhookT) * (1f - Smooth((t - (tc - SetT)) / SetT));

    // 한 손의 이번 프레임: 뻗기 → 쥐기 → 되가져오기 … → 문짝으로 → 밀기 → 달리는 팔 (tools/sim_motion.py hand_targets와 같은 식)
    void DriveHand(int side, float t, Vector3 camPos, Quaternion camRot)
    {
        int hi = side > 0 ? 1 : 0;
        var gs = sideGrips[hi];
        var f = side > 0 ? fingR : fingL;
        var first = gs[0];
        var last = gs[gs.Count - 1];
        float ts = side > 0 ? tRs : tLs;
        float tPush = tU + PushStep; // 두 손바닥이 들어서는 걸음과 함께 문짝에 닿는다
        int cur = -1, prev = -1, next = -1;
        for (int k = 0; k < gs.Count; k++)
        {
            if (gs[k].Tc <= t && t <= gs[k].Tr) cur = k;
            if (gs[k].Tr <= t) prev = k;
            if (gs[k].Tc > t && next < 0) next = k;
        }
        Vector3 wr;
        Quaternion rot;
        float w = 1f;
        if (cur >= 0)
        {
            SeatPose(RimDeg(gs[cur], t), side, out wr, out rot);
            WheelFingers(side, t, f);
        }
        else if (t < first.Tc)
        {
            if (t < ts) { Lock(side, Vector3.zero, Quaternion.identity, 0f, null); return; }
            if (!reachTaken[hi])
            {
                // 뻗기 시작 때의 손 자리 (카메라 기준)에서 출발한다
                reachTaken[hi] = true;
                var wt = side > 0 ? hands.RightWrist : hands.LeftWrist;
                var inv = Quaternion.Inverse(camRot);
                reachLocal[hi] = wt != null ? inv * (wt.position - camPos) : new Vector3(0.21f * side, -0.30f, 0.30f);
                reachLocalRot[hi] = wt != null ? inv * wt.rotation : Quaternion.LookRotation(new Vector3(-0.2f * side, 0.22f, 0.95f), new Vector3(-0.3f * side, 0.92f, -0.1f));
            }
            var p0 = camPos + camRot * reachLocal[hi];
            var stRot = camRot * reachLocalRot[hi];
            SeatPose(first.Deg, side, out var wr1, out var h1);
            // 테 바깥 PreSeatOff까지 오며 갈고리를 만들고, 마지막 0.12초는 갈고리 손을 테에 곧게 밀어 넣는다 (손가락이 관 바깥을 돌아 뒤로 들어간다)
            var q = wr1 + SlideDir(first.Deg) * PreSeatOff;
            float tq = first.Tc - 0.12f;
            var vq = (wr1 - q) / 0.12f * 1.2f;
            wr = t < tq ? Hermite(p0, Vector3.zero, q, vq, tq - ts, (t - ts) / (tq - ts)) : Hermite(q, vq, wr1, Vector3.zero, 0.12f, (t - tq) / 0.12f);
            float ur = Mathf.Clamp01((t - ts) / (first.Tc - 0.05f - ts));
            rot = Quaternion.Slerp(stRot, h1, Smoother(ur));
            rot = Quaternion.Slerp(rot, Relaxed(rot, wr, camPos, camRot, side), 0.5f * Sq(Mathf.Sin(Mathf.PI * ur)));
            w = Smooth((t - ts) / 0.25f);
            WheelFingers(side, t, f);
        }
        else if (prev >= 0 && next >= 0)
        {
            // 되가져오기: 엄지를 편 갈고리 손을 테에서 UnhookOff 빼고, 테 바깥을 따라 다음 자리로 간다 (각을 잇는다: 길이 테 안으로 처지지 않는다).
            // 빠진 만큼 사람 쪽으로 ReturnLift 들고, 마지막 SetT는 곧게 밀어 넣는다. 테 속도로 떠나 다음 자리의 테 속도로 닿는다
            var gp = gs[prev];
            var gn = gs[next];
            float tr = gp.Tr, tc = gn.Tc, Tt = tc - tr, u = (t - tr) / Tt;
            float deg = Hermite1(RimDeg(gp, tr), WheelRate(tr), gn.Deg, WheelRate(tc), Tt, u);
            SeatPose(deg, side, out var ws, out var hs);
            float a = ReturnEnv(tr, tc, t), b = Sq(Mathf.Sin(Mathf.PI * u));
            wr = ws + SlideDir(deg) * (UnhookOff * a) + front * (ReturnLift * b * a);
            rot = hs * Quaternion.Euler(-8f * b, 0, 0);
            rot = Quaternion.Slerp(rot, Relaxed(rot, wr, camPos, camRot, side), 0.3f * b);
            WheelFingers(side, t, f);
        }
        else if (t < tPush)
        {
            // 바퀴를 놓고 밀 자리로: (1) 갈고리 손을 테에서 빼낸다 (UnhookT 동안 테 속도가 줄며 따라가다 멈춘다, 손 방향은 쥔 채)
            // (2) 빼낸 자리에서 머리 높이의 문짝으로 올라가며 손을 돌린다 (빼내기 끝의 속도 0에서 이어진다). 빼낸 뒤 손가락을 편다
            float tr = last.Tr, d0 = RimDeg(last, tr), om0 = WheelRate(tr);
            float tauU = Mathf.Min(t - tr, UnhookT), deg = d0 + om0 * tauU * (1f - tauU / (2f * UnhookT));
            SeatPose(deg, side, out var ws, out var hs);
            var S = ws + SlideDir(deg) * (UnhookOff * Smooth((t - tr) / UnhookT));
            float tm0 = tr + UnhookT;
            PushPose(side, 0f, out var w1, out var h1);
            float um = Mathf.Clamp01((t - tm0) / (tPush - tm0));
            wr = Hermite(S, Vector3.zero, w1, Vector3.zero, tPush - tm0, um) + front * (PushArc * Sq(Mathf.Sin(Mathf.PI * um)));
            rot = Quaternion.Slerp(hs, h1, Smoother(um));
            rot = Quaternion.Slerp(rot, Relaxed(rot, wr, camPos, camRot, side), 0.6f * Sq(Mathf.Sin(Mathf.PI * um)));
            WheelFingers(side, t, f);
            BlendInto(f, pushPose, Smooth((t - tm0) / Mathf.Max(0.06f, Mathf.Min(PushOpenT, tPush - 0.02f - tm0))));
        }
        else if (t < tRel)
        {
            PushPose(side, LeafAt(t), out wr, out rot); // 손바닥이 문짝과 함께 간다 (문짝이 다 빨라질 때까지)
            System.Array.Copy(pushPose, f, HandRig.PoseLength);
        }
        else
        {
            // 문짝을 떠나 달리는 팔로: 손은 문짝의 속도로 떠나 ReleaseTau에 걸쳐 처지고(문짝은 계속 간다) RunBlendT에 걸쳐 섞인다
            float s = RunS(t), v = RunSpeedAt(t);
            RunHand(s, side, 0.35f + 0.65f * Mathf.Clamp01(v / RunSpeed), out var pl, out var hl, out float kSwing);
            var wrun = camPos + camRot * pl;
            var hrun = camRot * hl;
            float kb = Smoother((t - tRel) / RunBlendT);
            if (kb < 1f)
            {
                float om = (LeafAt(tRel + 1e-3f) - LeafAt(tRel - 1e-3f)) / 2e-3f;
                float thh = LeafAt(tRel) + om * ReleaseTau * (1f - Mathf.Exp(-(t - tRel) / ReleaseTau));
                PushPose(side, thh, out var wp, out var hp);
                wr = Vector3.Lerp(wp, wrun, kb);
                rot = Quaternion.Slerp(hp, hrun, kb);
                rot = Quaternion.Slerp(rot, Relaxed(rot, wr, camPos, camRot, side), 0.8f * Mathf.Sin(Mathf.PI * kb));
            }
            else { wr = wrun; rot = hrun; }
            // 달리는 주먹: 앞으로 올 때 조금 더 쥔다
            HandRig.Blend(HandRig.Relaxed, HandRig.Fist, 0.55f + 0.15f * kSwing, scratch);
            System.Array.Copy(pushPose, f, HandRig.PoseLength);
            BlendInto(f, scratch, kb);
            if (side < 0 && t >= tLoff0)
            {
                // 왼팔은 화면 아래로 빠지며 놓는다 (그 뒤 손전등을 꺼낸다)
                float k = Smooth((t - tLoff0) / (tLoff1 - tLoff0));
                wr += camRot * new Vector3(0f, -0.25f * k, -0.10f * k);
                w = 1f - k;
            }
        }
        Lock(side, wr, rot, w, f);
    }

    // 바퀴 손가락: 네 손가락은 갈고리로 감은 채 (뻗는 동안 갈고리를 만든다), 엄지만 닿기 CloseLead 전부터 감고 놓기 OpenLead 전부터 편다.
    // 되가져오는 사이 공중에서 조금 푼다. 쥔 채 힘주면 손가락을 모은다 (관에 이미 닿아 있어 더 굽히지 않는다)
    void WheelFingers(int side, float t, float[] o)
    {
        var gs = sideGrips[side > 0 ? 1 : 0];
        if (t < gs[0].Tc)
        {
            float ts = side > 0 ? tRs : tLs;
            HandRig.Blend(reachPose, hookPose, Smooth((t - ts) / Mathf.Max(0.05f, gs[0].Tc - 0.12f - ts)), o);
        }
        else
        {
            float a = 0f, u = 0f;
            for (int k = 0; k + 1 < gs.Count; k++)
            {
                float tr = gs[k].Tr, tc = gs[k + 1].Tc;
                if (tr < t && t < tc) { a = ReturnEnv(tr, tc, t); u = (t - tr) / (tc - tr); }
            }
            HandRig.Blend(hookPose, airPose, 0.4f * a * Sq(Mathf.Sin(Mathf.PI * u)), o);
        }
        float g = 0f;
        foreach (var gr in gs)
        {
            float kc = Smooth((t - (gr.Tc - CloseLead)) / CloseT), ko = Smooth((t - (gr.Tr - OpenLead)) / OpenT);
            g = Mathf.Max(g, kc * (1f - ko));
        }
        float e = Effort(side, t);
        for (int i = 0; i < HandRig.PoseLength; i++) o[i] = Mathf.Lerp(o[i], Mathf.Lerp(WrapPose[i], SqueezePose[i], e), g);
    }

    // 쥔 손이 힘주는 정도 (0~1): 처음 힘줄 때와 그 손이 돌리는 획
    float Effort(int side, float t)
    {
        bool gripping = false;
        foreach (var g in sideGrips[side > 0 ? 1 : 0]) if (g.Tc <= t && t <= g.Tr) gripping = true;
        if (!gripping) return 0f;
        float e = StrainEnv(t);
        char me = side > 0 ? 'R' : 'L';
        for (int i = 0; i < StrokeDur.Length; i++)
        {
            if (StrokeDrv[i] != 'B' && StrokeDrv[i] != me) continue;
            float u = (t - stT0[i]) / StrokeDur[i];
            if (u > 0f && u < 1f) e += Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.5f);
        }
        return Mathf.Clamp01(e);
    }

    static void BlendInto(float[] o, float[] to, float k)
    {
        for (int i = 0; i < o.Length; i++) o[i] = Mathf.Lerp(o[i], to[i], k);
    }

    void Lock(int side, Vector3 wrist, Quaternion rot, float weight, float[] fingers)
    {
        lastReq[side > 0 ? 1 : 0] = wrist;
        lastReqOn[side > 0 ? 1 : 0] = weight >= 1f;
        if (side > 0) hands.LockRight(wrist, rot, weight, fingers);
        else hands.LockLeft(wrist, rot, weight, fingers);
    }

    // 바퀴 테두리 위 한 점의 방향 (deg: 12시 = 0, 사람이 볼 때 시계 방향 +)
    Vector3 Radial(float deg) => Quaternion.AngleAxis(-spin * deg, front) * Vector3.up;

    void SetWheel(float deg)
    {
        if (wheel != null) wheel.rotation = Quaternion.AngleAxis(-spin * deg, front) * wheelRot0;
    }

    // 1인칭 손의 회전: 손바닥이 palmNormal 쪽을 보고 손가락이 fingers 쪽을 가리킨다 (HandRig 손 좌표: +z 손가락, +y 엄지, 손바닥은 오른손 -x·왼손 +x)
    static Quaternion FpHandRot(Vector3 palmNormal, Vector3 fingers, bool left)
    {
        var x = (left ? palmNormal : -palmNormal).normalized;
        var z = Vector3.ProjectOnPlane(fingers, x).normalized;
        if (z.sqrMagnitude < 1e-6f) z = Vector3.ProjectOnPlane(Vector3.forward, x).normalized;
        return Quaternion.LookRotation(z, Vector3.Cross(z, x));
    }

    // 문짝과 바퀴를 왼쪽 가장자리의 경첩 피벗 아래로 옮긴다
    void MakePivot()
    {
        pivot = new GameObject("DoorPivot").transform;
        pivot.SetParent(door.parent, false);
        pivot.position = door.TransformPoint(new Vector3(-0.6f, -1.1f, 0));
        pivot.rotation = door.rotation;
        door.SetParent(pivot, true);
        if (wheel != null) wheel.SetParent(pivot, true);
        var col = door.GetComponent<Collider>();
        if (col != null) col.enabled = false;
    }

    // 문 너머의 어두운 통로: 북쪽 벽 조각을 감추고 검은 바닥·벽·천장과 끝의 희미한 빛을 둔다
    void BuildTunnel(Vector3 front)
    {
        // 문 바로 뒤의 벽 조각을 찾는다 (문 뒤 0.4m 안)
        var behind = door.position - front * 0.35f + Vector3.up * 0.2f;
        Material wallMat = null;
        foreach (var h in Physics.OverlapSphere(behind, 0.25f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.transform == door || h.transform.IsChildOf(door) || (exitGroup != null && h.transform.IsChildOf(exitGroup))) continue;
            var wallRenderer = h.GetComponent<MeshRenderer>();
            if (wallRenderer == null) continue;
            wallMat = wallRenderer.sharedMaterial; // 감춘 벽 조각의 재질 → 통로 벽·끝벽
            hiddenWall = h.gameObject;
            hiddenWall.SetActive(false);
            break;
        }
        // 복도 바닥·천장 (씬에 있는 물체에서 재질을 읽는다: 빌드에도 그대로 들어 있다). 못 찾으면 예전처럼 검은 재질
        var shelter = exitGroup != null ? exitGroup.parent : null;
        var floorRenderer = shelter != null && shelter.Find("CorridorFloor") != null ? shelter.Find("CorridorFloor").GetComponent<MeshRenderer>() : null;
        var ceilRenderer = shelter != null && shelter.Find("CorridorCeiling") != null ? shelter.Find("CorridorCeiling").GetComponent<MeshRenderer>() : null;
        Material floorMat = floorRenderer != null ? floorRenderer.sharedMaterial : null, ceilMat = ceilRenderer != null ? ceilRenderer.sharedMaterial : null;
        tunnel = new GameObject("DepartureTunnel").transform;
        tunnel.position = door.position - front * 0.2f;
        // 통로 바닥 높이: 복도 바닥 윗면보다 2 mm 아래 (겹치는 13 cm에서 두 바닥·두 천장이 같은 높이로 겹쳐 떨리지 않게). 복도 바닥을 못 찾으면 예전처럼 플레이어 발 높이
        float floorY = floorRenderer != null ? floorRenderer.bounds.max.y - 0.002f : pc.transform.position.y;
        tunnel.position = new Vector3(tunnel.position.x, floorY, tunnel.position.z);
        tunnel.rotation = Quaternion.LookRotation(-front, Vector3.up);
        var black = RuntimeVisuals.Mat(new Color(0.012f, 0.012f, 0.013f), 0.05f);
        var wet = RuntimeVisuals.Mat(new Color(0.05f, 0.05f, 0.055f), 0.6f);
        const float L = 6f, W = 1.9f, H = 2.6f;
        Part(tunnel, new Vector3(0, -0.05f, L / 2), new Vector3(W + 0.6f, 0.1f, L), floorMat != null ? floorMat : wet, floorMat != null);
        Part(tunnel, new Vector3(0, H + 0.05f, L / 2), new Vector3(W + 0.6f, 0.1f, L), ceilMat != null ? ceilMat : black, ceilMat != null);
        Part(tunnel, new Vector3(-W / 2 - 0.1f, H / 2, L / 2), new Vector3(0.2f, H, L), wallMat != null ? wallMat : black, wallMat != null);
        Part(tunnel, new Vector3(W / 2 + 0.1f, H / 2, L / 2), new Vector3(0.2f, H, L), wallMat != null ? wallMat : black, wallMat != null);
        Part(tunnel, new Vector3(0, H / 2, L + 0.1f), new Vector3(W + 0.6f, H, 0.2f), wallMat != null ? wallMat : black, wallMat != null);
        // 문틀 옆·위의 틈을 막는 검은 판 (복도 폭 2m, 문 1.2m). 왼쪽 판은 x −0.74까지만: 열린 문짝(경첩 쪽 x −0.69..−0.53)을 가로지르지 않고,
        // 문틀 기둥(x −0.75..−0.61) 뒤와 겹쳐 틈이 없다. 위 판은 그만큼 왼쪽으로 넓혔다 (x −0.74..0.70, 문짝 윗면 2.20보다 위)
        // 오른쪽 판은 문틀 안쪽 가장자리(x 0.60)부터: 통로 벽이 보이게 된 뒤로 문간 안쪽에 검은 띠 18 cm가 드러나지 않게
        Part(tunnel, new Vector3(-0.88f, 1.3f, 0.12f), new Vector3(0.28f, 2.6f, 0.06f), black);
        Part(tunnel, new Vector3(0.81f, 1.3f, 0.12f), new Vector3(0.42f, 2.6f, 0.06f), black);
        Part(tunnel, new Vector3(-0.02f, 2.45f, 0.12f), new Vector3(1.44f, 0.4f, 0.06f), black);
        // 끝의 희미한 푸른 빛과 천장에서 떨어지는 먼지
        var lg = new GameObject("FarLight").AddComponent<Light>();
        lg.transform.SetParent(tunnel, false);
        lg.transform.localPosition = new Vector3(0.3f, 1.6f, L - 0.6f);
        lg.type = LightType.Point;
        lg.color = new Color(0.45f, 0.55f, 0.7f);
        lg.intensity = 1.1f;
        lg.range = 5f;
        lg.shadows = LightShadows.None;
        var fl = lg.gameObject.AddComponent<FlickerLight>();
        fl.baseIntensity = 1.1f;
        fl.flickerAmount = 0.3f;
        fl.speed = 7f;
    }

    // metric: 크기 그대로의 상자 메시를 쓴다 (UV가 m 단위라 복도 재질의 그림이 늘어나지 않는다). 아니면 예전처럼 늘인 정육면체 (단색 재질)
    static void Part(Transform parent, Vector3 pos, Vector3 size, Material mat, bool metric = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        if (metric) go.GetComponent<MeshFilter>().sharedMesh = MetricBox(size);
        else go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // 씬 빌더의 상자와 같은 UV(2.5 m에 그림 한 장, 면마다 아래·왼쪽 모서리가 0)의 상자 메시
    static Mesh MetricBox(Vector3 s)
    {
        const float tile = 2.5f;
        var h = s * 0.5f;
        var verts = new Vector3[24];
        var norms = new Vector3[24];
        var uvs = new Vector2[24];
        var tris = new int[36];
        int f = 0;
        void Face(Vector3 n, Vector3 u, Vector3 v, float uLen, float vLen)
        {
            Vector3 c = Vector3.Scale(n, h), du = u * (uLen * 0.5f), dv = v * (vLen * 0.5f);
            int i = f * 4, t = f * 6;
            verts[i] = c - du - dv; verts[i + 1] = c + du - dv; verts[i + 2] = c + du + dv; verts[i + 3] = c - du + dv;
            for (int k = 0; k < 4; k++) norms[i + k] = n;
            uvs[i] = Vector2.zero; uvs[i + 1] = new Vector2(uLen / tile, 0); uvs[i + 2] = new Vector2(uLen / tile, vLen / tile); uvs[i + 3] = new Vector2(0, vLen / tile);
            tris[t] = i; tris[t + 1] = i + 1; tris[t + 2] = i + 2; tris[t + 3] = i; tris[t + 4] = i + 2; tris[t + 5] = i + 3;
            f++;
        }
        Face(Vector3.right, Vector3.back, Vector3.up, s.z, s.y);
        Face(Vector3.left, Vector3.forward, Vector3.up, s.z, s.y);
        Face(Vector3.up, Vector3.right, Vector3.back, s.x, s.z);
        Face(Vector3.down, Vector3.right, Vector3.forward, s.x, s.z);
        Face(Vector3.forward, Vector3.right, Vector3.up, s.x, s.y);
        Face(Vector3.back, Vector3.left, Vector3.up, s.x, s.y);
        var m = new Mesh { name = "DepartureTunnelBox" };
        m.vertices = verts;
        m.normals = norms;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateTangents();
        m.RecalculateBounds();
        return m;
    }
}
