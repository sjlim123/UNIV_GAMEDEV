using UnityEngine;
using UnityEngine.Rendering;

// 그림자 전용 몸 (화면에는 그려지지 않고 그림자만 드리운다). 매 프레임 플레이어 움직임을 따라 자세를 잡는다:
// - 다리: 걸음 주기에 맞춰 발을 땅에 딛고 들어 옮긴다 (두 마디 IK). 걷기·달리기·앉아 걷기·뒷걸음·옆걸음, 공중에서는 다리를 접는다
// - 몸통·머리: 머리는 카메라(눈) 자리와 시선을 따라가고, 앉으면 엉덩이를 뒤로 빼며 몸을 숙인다
// - 팔: 1인칭 팔이 화면에 있으면 그 팔꿈치·손목을 그대로 따라가서 휘두르기·먹기 같은 몸짓도 그림자에 보인다.
//        팔이 없으면(손전등 없는 왼손) 걸음에 맞춰 흔든다
// 몸 모양 (2026-11-24부터): 플레이어 모델(Tripo, Resources/Player/player_shadow_body)의 뼈를 위 자세대로 돌린다.
//   모델 판은 세부 묘사 품질로 고른다 (낮음·중간 6천, 높음·매우 높음 2.4만 삼각형). 그림자를 끄면 몸도 끈다 (뼈 계산·스키닝 없음).
//   모델을 못 읽으면 예전처럼 캡슐로 만든 몸을 쓴다.
// 침대에서 잘 때·죽는 연출·3인칭 장면(손을 감출 때)에는 감춘다. PlayerHands가 붙인다
public class PlayerShadowBody : MonoBehaviour
{
    static readonly Color Cloth = new Color(0.2f, 0.22f, 0.18f);

    // 몸 치수 (캡슐 몸 기본값, 모델을 쓰면 모델 뼈 길이로 바뀐다)
    float thighLen = 0.45f, shinLen = 0.43f, ankleH = 0.07f, torsoLen = 0.55f;
    float upperArmLen = 0.29f, lowerArmLen = 0.27f;
    float standHip = 0.96f, crouchHip = 0.5f;
    Vector3 eyeToNeck = new Vector3(0, -0.12f, -0.1f);

    // 팔·다리 한 마디: from에서 to까지 뻗는 캡슐 (캡슐 몸)
    class Seg
    {
        public Transform T, Body;
        public float R;

        public Seg(Transform parent, float radius, PrimitiveType type = PrimitiveType.Capsule)
        {
            R = radius;
            T = new GameObject("Seg").transform;
            T.SetParent(parent, false);
            Body = RuntimeVisuals.Part(type, T, Vector3.zero, Vector3.one, Cloth, 0.2f, new Vector3(90, 0, 0)).transform;
        }

        public void Set(Vector3 from, Vector3 to, Vector3 upHint)
        {
            var d = to - from;
            float len = Mathf.Max(0.01f, d.magnitude);
            T.localPosition = from;
            T.localRotation = Quaternion.LookRotation(d / len, upHint);
            Body.localPosition = new Vector3(0, 0, len * 0.5f);
            Body.localScale = new Vector3(R * 2, (len + R) * 0.5f, R * 2);
        }
    }

    // 모델 뼈 하나: 바인드(T자세) 때 몸 기준 회전과, 겨누기용 바인드 방향
    class Bone
    {
        public Transform T;
        public Quaternion BindRel;           // 몸 기준 회전 (바인드)
        public Quaternion AimOffset;         // LookRotation(겨눌 방향, 위) 뒤에 곱한다
        public Quaternion BindLocal;         // 부모 기준 회전 (바인드)
        public Vector3 BindLocalPos;
        public float CurlRest, CurlGrip;     // 손가락 뼈: 늘어뜨릴 때·쥘 때 굽힘 (도)
    }

    PlayerController pc;
    PlayerHands hands;
    CharacterController cc;
    Transform root, spine, head;

    // 캡슐 몸
    Seg[] thigh = new Seg[2], shin = new Seg[2], foot = new Seg[2];
    Seg[] upper = new Seg[2], lower = new Seg[2];
    Transform[] hand = new Transform[2];

    // 모델 몸
    bool skinned;
    Transform model;
    SkinnedMeshRenderer[] tiers;
    int tierOn = -2;
    // 화면에 보이는 몸 (12-03 '몸 하나로 합치기', player_fp_body): 머리를 잘라 낸 몸통·다리와 왼팔·오른팔. 그림자는 드리우지 않는다
    // (그림자는 머리까지 있는 그림자 메시 Shadow_q*가 같은 뼈대로 드리운다). 1인칭 팔이 화면에 있는 쪽 팔은 감춘다
    public static bool FpVisible = true;       // 끄면 예전처럼 그림자만 (전후 사진용 스위치)
    SkinnedMeshRenderer visBody, visArmL, visArmR;
    Transform eyeLT, eyeRT;
    bool visOn;
    // 연출(출발·연료 붓기)에서 카메라가 걸어갈 때: 몸은 카메라 밑을 따라가며 그만큼 걷는다
    public static bool HideInCinematic;        // 연출이 몸을 감추고 싶을 때 (연료 붓기에서 몸통이 통을 가리면)
    // 연출이 주는 걸음 박자 (2026-12-04, 맵 모델링 세션의 출발·귀환 연출 요청): PlayerController.StepPhase와 같은 규칙 — 정수가 되는 순간 한 발을 디딘다 (짝수 오른발, 홀수 왼발).
    // 값이 있으면 연출 모드 다리가 이 박자로 디디고, 두 걸음 길이는 카메라가 그동안 간 거리로 셈한다 (디딘 발이 미끄러지지 않게). 연출이 카메라 출렁임·발소리와 같은 시계로 돌리고, 끝나면 null로 되돌린다.
    // null이면 예전처럼 카메라가 움직인 만큼 따로 걷는다
    public static float? CineStepPhase;
    // 연출이 주는 달리기 크기 (0~1, 기본 0. 사용자 "뛰어 들어갈 때 팔 다리 관절 이용 및 동작 크게"). 연출 모드에서만 쓴다:
    // 0 = 예전(달리기 키를 따른다), 1 = 달리기보다 크게 — 무릎을 높이 들고(발 들기 0.13 → 0.30 m), 팔을 크게 젓고(22 → 54도) 팔꿈치를 굽히며, 몸을 앞으로 기울인다
    public static float CineRunAmount;
    float cineStepLast = float.NaN, cineStepRate; // 지난 프레임 박자, 초당 걸음 수 (부드럽게)
    Vector3 cineLast, cineVel;
    bool cineHas;
    // 품질이 높으면(세부 묘사 높음 이상) 보이는 몸에 텍스처 1024 재질 (q2 재질, 같은 UV). 프리팹의 Vis_MatHi가 들고 있다
    Material visMatLo, visMatHi;
    int visMatOn = -1;
    static readonly RaycastHit[] footHits = new RaycastHit[8];
    Bone hips, chest, neckB, headB;
    Bone[] upLeg = new Bone[2], loLeg = new Bone[2], footB = new Bone[2];
    Bone[] upArm = new Bone[2], loArm = new Bone[2], handB = new Bone[2];
    Bone[][] fingers = new Bone[2][];
    Vector3[] curlAxis = new Vector3[2];     // 손가락을 손바닥 쪽으로 굽히는 축 (각 손가락 뼈 기준은 Bone마다)
    Vector3[][] fingerAxis = new Vector3[2][];
    Vector3 torsoBindDir;

    float phase, legYaw, moveAmount, air, crouch, hipBob;
    float runBig; // 평소 달리기를 연출만큼 크게 하는 정도 (0~1, PlayerController.RunJumpMotion)
    bool backward;
    // 제자리에서 돌기 (모션 다듬기 6): 전에는 발까지 몸과 함께 돌아 발이 바닥 위에서 턴테이블처럼 돌았다.
    // 이제 서 있는 동안 발은 바닥의 그 자리·방향에 남고(다리·엉덩이가 비틀린다), 몸이 TurnStart도 넘게 돌면 돈 쪽 발부터 한 발씩 TurnStep초에 들어 옮겨 딛는다.
    // 발을 내려놓는 순간 작은 발소리 (같은 프레임)
    const float TurnStart = 35f, TurnStep = 0.2f, TurnMax = 75f;
    readonly float[] footYaw = { float.NaN, float.NaN }; // 발이 놓인 방향 (월드, 도)
    readonly float[] footFrom = new float[2];
    readonly float[] footT = { -1f, -1f };                // 옮겨 딛는 중이면 0~1
    readonly float[] footLift = new float[2];
    bool wasStanding;
    Vector3 feetLastPos;
    readonly float[] armSwing = new float[2];
    readonly float[] grip = new float[2];
    // 그림자 팔이 무엇을 들고 있을 때 손목의 평소 자리 (어깨 기준: 옆, 아래, 앞). 1인칭 손의 평소 자리(armRest, 카메라 기준)와의 차이만 몸짓으로 더한다
    static readonly Vector3 ArmHold = new Vector3(-0.04f, -0.36f, 0.3f);
    readonly Vector3[] armRest = new Vector3[2];
    readonly bool[] armRestSet = new bool[2];

    void Start()
    {
        pc = GetComponent<PlayerController>();
        hands = GetComponent<PlayerHands>();
        cc = GetComponent<CharacterController>();
        root = new GameObject("ShadowBody").transform;
        root.SetParent(transform, false);
        var prefab = Resources.Load<GameObject>("Player/player_fp_body");
        if (prefab == null) prefab = Resources.Load<GameObject>("Player/player_shadow_body");
        if (prefab != null && BuildSkinned(prefab)) skinned = true;
        else BuildCapsules();
    }

    // ---------------- 모델 몸 ----------------

    bool BuildSkinned(GameObject prefab)
    {
        model = Instantiate(prefab, root, false).transform;
        model.name = "Model";
        model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity; model.localScale = Vector3.one;
        tiers = new SkinnedMeshRenderer[2];
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            r.enabled = false;
            if (r.name == "Vis_Body") { visBody = r; visMatLo = r.sharedMaterial; }
            else if (r.name == "Vis_ArmL") visArmL = r;
            else if (r.name == "Vis_ArmR") visArmR = r;
            if (r.name.StartsWith("Vis_"))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                continue;
            }
            if (r.name == "Shadow_q0") tiers[0] = r;
            else if (r.name == "Shadow_q1") tiers[1] = r;
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            r.receiveShadows = false;
        }
        var all = model.GetComponentsInChildren<Transform>(true);
        System.Func<string, Transform> find = n => { foreach (var t in all) if (t.name == n) return t; return null; };
        var hipsT = find("Hips"); var neckT = find("Neck"); var eyeL = find("Left_Eye"); var eyeR = find("Right_Eye");
        eyeLT = eyeL; eyeRT = eyeR;
        foreach (var mr in model.GetComponentsInChildren<MeshRenderer>(true))
            if (mr.name == "Vis_MatHi") { visMatHi = mr.sharedMaterial; mr.enabled = false; }
        if (tiers[0] == null || tiers[1] == null || hipsT == null || neckT == null || eyeL == null || eyeR == null)
        {
            Destroy(model.gameObject);
            return false;
        }

        // 키: 서 있을 때 모델 눈이 카메라 높이에 오게 키운다 (카메라 = 플레이어 발밑 + 키 - 0.15, 발밑은 바닥에서 피부 두께만큼 떠 있다)
        Vector3 eyeBind = (eyeL.position + eyeR.position) * 0.5f;
        float eyeH = root.InverseTransformPoint(eyeBind).y;
        float s = (pc.standHeight - 0.15f + cc.skinWidth) / Mathf.Max(0.1f, eyeH);
        model.localScale = Vector3.one * s;
        eyeBind = (eyeL.position + eyeR.position) * 0.5f;

        // 바인드 자세 기록 (아직 아무 뼈도 돌리지 않았다)
        System.Func<string, Bone> mk = n =>
        {
            var t = find(n);
            if (t == null) return null;
            return new Bone { T = t, BindRel = Quaternion.Inverse(root.rotation) * t.rotation, BindLocal = t.localRotation, BindLocalPos = t.localPosition };
        };
        System.Func<Vector3, Vector3> L = p => root.InverseTransformPoint(p);
        System.Func<Vector3, Vector3> LD = d => root.InverseTransformDirection(d);

        hips = mk("Hips"); chest = mk("UpperChest") ?? mk("Chest"); neckB = mk("Neck"); headB = mk("Head");
        torsoBindDir = (L(neckT.position) - L(hipsT.position)).normalized;
        torsoLen = (L(neckT.position) - L(hipsT.position)).magnitude;
        eyeToNeck = L(neckT.position) - L(eyeBind);

        string[] side = { "Left_", "Right_" };
        string[] fn = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
        string[] seg = { "Proximal", "Intermediate", "Distal" };
        for (int i = 0; i < 2; i++)
        {
            string p = side[i];
            upLeg[i] = mk(p + "UpperLeg"); loLeg[i] = mk(p + "LowerLeg"); footB[i] = mk(p + "Foot");
            upArm[i] = mk(p + "UpperArm"); loArm[i] = mk(p + "LowerArm"); handB[i] = mk(p + "Hand");
            if (upLeg[i] == null || loLeg[i] == null || footB[i] == null || upArm[i] == null || loArm[i] == null || handB[i] == null)
            {
                Destroy(model.gameObject);
                return false;
            }
            // 다리: 아래로 겨누고 무릎은 앞(+z)으로 굽는다
            Aim(upLeg[i], L(loLeg[i].T.position) - L(upLeg[i].T.position), Vector3.forward);
            Aim(loLeg[i], L(footB[i].T.position) - L(loLeg[i].T.position), Vector3.forward);
            // 팔: T자세로 옆으로 뻗고, 팔꿈치는 앞(+z)으로 굽는다
            Aim(upArm[i], L(loArm[i].T.position) - L(upArm[i].T.position), Vector3.forward);
            // 손: 손가락 쪽과 엄지 쪽
            var mid = find(p + "MiddleProximal"); var thumb = find(p + "ThumbDistal") ?? find(p + "ThumbProximal");
            Vector3 fDir = L(mid != null ? mid.position : handB[i].T.position + (handB[i].T.position - loArm[i].T.position)) - L(handB[i].T.position);
            Vector3 tDir = thumb != null ? Vector3.ProjectOnPlane(L(thumb.position) - L(handB[i].T.position), fDir.normalized) : Vector3.forward;
            if (tDir.sqrMagnitude < 1e-6f) tDir = Vector3.forward;
            Aim(handB[i], fDir, tDir);
            // 아래팔은 엄지 쪽을 위로 삼아 손과 같이 비튼다
            Aim(loArm[i], L(handB[i].T.position) - L(loArm[i].T.position), tDir);
            // 손바닥 쪽: 왼손은 엄지×손가락, 오른손은 그 반대 (1인칭 손: +z 손가락, +y 엄지, 손바닥 -x·Side와 같은 짝)
            Vector3 palm = (i == 0 ? Vector3.Cross(tDir, fDir) : Vector3.Cross(fDir, tDir)).normalized;
            curlAxis[i] = Vector3.Cross(fDir.normalized, palm).normalized;
            upperArmLen = (L(loArm[i].T.position) - L(upArm[i].T.position)).magnitude;
            lowerArmLen = (L(handB[i].T.position) - L(loArm[i].T.position)).magnitude;

            var fl = new System.Collections.Generic.List<Bone>(); var fa = new System.Collections.Generic.List<Vector3>();
            foreach (var f in fn)
                foreach (var sg in seg)
                {
                    var b = mk(p + f + sg);
                    if (b == null) continue;
                    float k = f == "Thumb" ? 0.45f : 1f;
                    b.CurlGrip = (sg == "Proximal" ? 50f : sg == "Intermediate" ? 62f : 42f) * k;
                    b.CurlRest = (sg == "Proximal" ? 12f : sg == "Intermediate" ? 16f : 10f) * k;
                    fl.Add(b);
                    fa.Add(b.T.InverseTransformDirection(root.TransformDirection(curlAxis[i])));
                }
            fingers[i] = fl.ToArray(); fingerAxis[i] = fa.ToArray();
        }

        thighLen = (L(loLeg[0].T.position) - L(upLeg[0].T.position)).magnitude;
        shinLen = (L(footB[0].T.position) - L(loLeg[0].T.position)).magnitude;
        ankleH = L(footB[0].T.position).y;
        float hipDrop = L(hips.T.position).y - L(upLeg[0].T.position).y;
        standHip = ankleH + (thighLen + shinLen) * 0.975f + hipDrop;
        crouchHip = Mathf.Min(0.5f, standHip * 0.55f);
        return true;
    }

    // 겨누기 준비: 바인드 때 이 뼈가 aimDir(몸 기준)을 향하고 up 쪽이 upDir이었다
    void Aim(Bone b, Vector3 aimDir, Vector3 upDir)
    {
        b.AimOffset = Quaternion.Inverse(Quaternion.LookRotation(aimDir, upDir)) * b.BindRel;
    }

    // 뼈를 몸 기준 aim 방향으로 겨눈다 (up은 굽는 쪽·비틀림)
    void PointBone(Bone b, Vector3 aim, Vector3 up)
    {
        if (aim.sqrMagnitude < 1e-8f) return;
        if (Vector3.Cross(aim, up).sqrMagnitude < 1e-8f) up = Vector3.ProjectOnPlane(Vector3.forward, aim.normalized) + Vector3.up * 0.01f;
        b.T.rotation = root.rotation * Quaternion.LookRotation(aim, up) * b.AimOffset;
    }

    // 몸 기준 회전 rel만큼 바인드에서 돌린다
    void TurnBone(Bone b, Quaternion rel)
    {
        b.T.rotation = root.rotation * rel * b.BindRel;
    }

    Vector3 Local(Transform t) => root.InverseTransformPoint(t.position);

    void ApplyTier()
    {
        int want = !GameSettings.Shadows ? -1 : GameSettings.DetailQ >= 2 ? 1 : 0;
        if (want == tierOn) return;
        tierOn = want;
        for (int i = 0; i < tiers.Length; i++) if (tiers[i] != null) tiers[i].enabled = i == want;
    }

    // ---------------- 캡슐 몸 (모델이 없을 때) ----------------

    void BuildCapsules()
    {
        // 몸통: 허리에서 가슴으로 넓어졌다가 어깨에서 좁아진다 (길이 torsoLen, 위쪽 +y)
        spine = new GameObject("Spine").transform;
        spine.SetParent(root, false);
        var torso = new GameObject("Torso");
        torso.transform.SetParent(spine, false);
        torso.AddComponent<MeshFilter>().sharedMesh = ProcMesh.Tube("shadow_torso", 2.4f, 14,
            -0.06f, 0.15f, 0.11f, 0f,
            0.08f, 0.15f, 0.1f, 0f,
            0.25f, 0.16f, 0.1f, 0f,
            0.42f, 0.19f, 0.11f, 0f,
            0.5f, 0.18f, 0.1f, 0f,
            0.56f, 0.1f, 0.07f, 0f,
            0.6f, 0.05f, 0.05f, 0f);
        torso.AddComponent<MeshRenderer>().sharedMaterial = RuntimeVisuals.Mat(Cloth, 0.2f);

        head = RuntimeVisuals.Part(PrimitiveType.Sphere, root, Vector3.zero, new Vector3(0.19f, 0.23f, 0.21f), Cloth, 0.2f).transform;

        for (int i = 0; i < 2; i++)
        {
            thigh[i] = new Seg(root, 0.075f);
            shin[i] = new Seg(root, 0.055f);
            foot[i] = new Seg(root, 0.045f);
            upper[i] = new Seg(root, 0.042f);
            lower[i] = new Seg(root, 0.032f);
            hand[i] = RuntimeVisuals.Part(PrimitiveType.Sphere, root, Vector3.zero, Vector3.one, Cloth, 0.2f).transform;
        }
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            r.receiveShadows = false;
        }
    }

    // ---------------- 제자리에서 돌기 ----------------

    // 이 발이 몸보다 덜 돈 각도 (도, 몸 기준. 0 = 몸과 같은 쪽)
    float FootOff(int i) => float.IsNaN(footYaw[i]) ? 0f : Mathf.Clamp(Mathf.DeltaAngle(footYaw[i], transform.eulerAngles.y), -TurnMax, TurnMax);

    void TurnFeet(bool standing, float dt)
    {
        float body = transform.eulerAngles.y;
        // 순간이동(보스 방 드나들기 등): 발을 새 방향에 바로 놓는다 (소리 없이)
        bool jumped = (transform.position - feetLastPos).sqrMagnitude > 1f;
        feetLastPos = transform.position;
        if (jumped) for (int i = 0; i < 2; i++) { footYaw[i] = body; footT[i] = -1f; footLift[i] = 0f; }
        // 옆·뒤로 걷다 멈추면 다리가 보던 방향(legYaw)을 놓인 발 방향으로 넘겨 그 자리에 둔다 (전에는 멈추며 발이 바닥 위에서 돌아왔다). 많이 틀어졌으면 아래에서 한 발씩 옮겨 딛는다
        if (standing && !wasStanding && !jumped)
        {
            float t = Mathf.Clamp(legYaw, -TurnMax, TurnMax);
            for (int i = 0; i < 2; i++) { footYaw[i] = body + t; footT[i] = -1f; }
            legYaw -= t;
        }
        wasStanding = standing;
        if (!standing)
        {
            // 걷거나 뛰거나 연출 중: 발은 0.17초 안에 몸 방향으로 (한 프레임에 홱 돌지 않게. 하던 옮겨 딛기는 그만두고 든 발은 내린다)
            for (int i = 0; i < 2; i++)
            {
                if (float.IsNaN(footYaw[i])) footYaw[i] = body;
                footYaw[i] = Mathf.MoveTowardsAngle(footYaw[i], body, 450f * dt);
                footT[i] = -1f;
                footLift[i] = Mathf.MoveTowards(footLift[i], 0f, dt * 8f);
            }
            return;
        }
        for (int i = 0; i < 2; i++)
        {
            if (float.IsNaN(footYaw[i])) footYaw[i] = body;
            // 너무 많이 돌면(마우스를 홱) 발이 끌려온다: 다리가 TurnMax보다 더 비틀리지 않게
            float off = Mathf.DeltaAngle(footYaw[i], body);
            if (Mathf.Abs(off) > TurnMax) footYaw[i] = body - Mathf.Sign(off) * TurnMax;
        }
        bool busy = footT[0] >= 0f || footT[1] >= 0f;
        float mean = 0.5f * (Mathf.DeltaAngle(footYaw[0], body) + Mathf.DeltaAngle(footYaw[1], body));
        if (!busy && Mathf.Abs(mean) > TurnStart)
        {
            // 돈 쪽 발부터 (오른쪽으로 돌면 오른발 = 다리 1)
            int first = mean > 0f ? 1 : 0;
            footT[first] = 0f; footFrom[first] = footYaw[first];
            footT[1 - first] = -0.5f; footFrom[1 - first] = footYaw[1 - first]; // 반 걸음 늦게
        }
        for (int i = 0; i < 2; i++)
        {
            footLift[i] = 0f;
            if (footT[i] < -0.75f) continue;
            if (footT[i] < 0f) { footT[i] += dt / TurnStep; if (footT[i] < 0f) continue; footT[i] = 0f; footFrom[i] = footYaw[i]; }
            footT[i] += dt / TurnStep;
            // 옮겨 딛는 동안 몸이 더 돌아도 시작 방향은 TurnMax 안에 둔다 (홱 돌리면 180도를 넘어 다리가 반대로 뒤집혔다)
            float from = Mathf.DeltaAngle(footFrom[i], body);
            if (Mathf.Abs(from) > TurnMax) footFrom[i] = body - Mathf.Sign(from) * TurnMax;
            float k = Mathf.Clamp01(footT[i]);
            footYaw[i] = footFrom[i] + Mathf.DeltaAngle(footFrom[i], body) * Mathf.SmoothStep(0f, 1f, k);
            footLift[i] = Mathf.Sin(Mathf.PI * k);
            if (footT[i] >= 1f)
            {
                footT[i] = -1f;
                footLift[i] = 0f;
                // 발을 내려놓는 순간 작은 발소리 (걸을 때 발소리의 3분의 1 크기. 앉아 있으면 앉아 걷는 발소리의 3분의 1)
                var clip = Footsteps.Clip(Footsteps.SurfaceUnder(transform.position, transform));
                if (clip != null) ProceduralAudio.Play2D(clip, (pc.IsCrouching ? 0.18f : 0.5f) * 0.9f / 3f, Random.Range(0.95f, 1.08f));
#if UNITY_EDITOR
                TestTurnStep?.Invoke(i);
#endif
            }
        }
    }
#if UNITY_EDITOR
    public static System.Action<int> TestTurnStep; // 편집기 시험용: 제자리 돌기에서 발을 내려놓을 때 (싱크 측정)
#endif

    // ---------------- 자세 ----------------

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (root == null || dt <= 0) return;
        bool hide = pc.SleepBlend > 0.05f || pc.IsDead || (hands != null && hands.IsHidden);
        if (root.gameObject.activeSelf == hide) root.gameObject.SetActive(!hide);
        if (hide) return;
        // 평소(연출·잠이 아닐 때)에는 몸이 카메라를 읽지 않는다: 발은 플레이어 발밑, 눈은 PlayerController가 정한 눈 자리(EyeLocal)
        bool modeA = pc.CinematicBlend <= 0f && pc.SleepBlend <= 0f;
        bool wantVis = skinned && FpVisible && visBody != null && pc.SleepBlend <= 0f && (modeA || !HideInCinematic);
        // 연출: 몸은 카메라(눈) 밑에 서서 카메라가 보는 쪽을 보고, 카메라가 움직인 만큼 걷는다
        Vector3 cineRootPos = Vector3.zero; Quaternion cineRootRot = Quaternion.identity; float cineEyeY = 0f;
        if (!modeA)
        {
            var camT = pc.cameraRoot;
            Vector3 eyeP = transform.InverseTransformPoint(camT.position);
            Vector3 f = transform.InverseTransformDirection(camT.forward); f.y = 0;
            if (f.sqrMagnitude > 1e-4f) cineRootRot = Quaternion.LookRotation(f.normalized, Vector3.up);
            cineRootPos = new Vector3(eyeP.x, -cc.skinWidth, eyeP.z);
            cineEyeY = eyeP.y + cc.skinWidth;
            Vector3 wp = transform.TransformPoint(cineRootPos);
            if (cineHas && (wp - cineLast).sqrMagnitude < 1f) cineVel = Vector3.Lerp(cineVel, (wp - cineLast) / dt, Mathf.Clamp01(dt * 10f));
            else cineVel = Vector3.zero; // 처음이거나 순간이동
            cineLast = wp; cineHas = true;
        }
        else cineHas = false;
        if (skinned)
        {
            ApplyTier();
            if (visOn != wantVis) { visOn = wantVis; visBody.enabled = wantVis; }
            int hi = GameSettings.DetailQ >= 2 && visMatHi != null ? 1 : 0;
            if (visBody != null && hi != visMatOn)
            {
                visMatOn = hi;
                var m = hi == 1 ? visMatHi : visMatLo;
                visBody.sharedMaterial = m;
                if (visArmL != null) visArmL.sharedMaterial = m;
                if (visArmR != null) visArmR.sharedMaterial = m;
            }
            if (tierOn < 0 && !visOn) return; // 그림자도 보이는 몸도 없으면 자세도 잡지 않는다
        }

        var balance = GameBalance.Data;
        // 플레이어 기준 이동 방향과 빠르기
        var v = transform.InverseTransformDirection(cc.velocity);
        v.y = 0;
        float speed = pc.HorizontalSpeed;
        bool grounded = pc.IsGrounded;
        if (!modeA)
        {
            v = Quaternion.Inverse(transform.rotation * cineRootRot) * cineVel; v.y = 0;
            speed = v.magnitude;
            grounded = true;
        }
        moveAmount = Mathf.MoveTowards(moveAmount, grounded ? Mathf.Clamp01(speed / Mathf.Max(0.1f, balance.WalkSpeed * 0.8f)) : 0f, dt * 5);
        air = Mathf.MoveTowards(air, grounded ? 0f : 1f, dt * 6);
        crouch = Mathf.Clamp01(Mathf.InverseLerp(pc.standHeight, pc.crouchHeight, cc.height));
        // 연출 카메라가 낮으면(연료 붓기) 그 눈높이에 맞게 앉는다
        if (!modeA) crouch = Mathf.Max(crouch, Mathf.Clamp01(Mathf.InverseLerp(pc.standHeight - 0.15f + cc.skinWidth, pc.crouchHeight - 0.15f + cc.skinWidth, cineEyeY)));

        // 다리는 가는 쪽을 본다. 뒤로 가면 뒷걸음, 옆으로 가면 엉덩이를 틀어 옆걸음
        if (speed > 0.3f)
        {
            float a = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            backward = Mathf.Abs(a) > 100f;
            float want = backward ? a - Mathf.Sign(a) * 180f : a;
            legYaw = Mathf.MoveTowardsAngle(legYaw, Mathf.Clamp(want, PlayerController.BodySolve ? -85f : -70f, PlayerController.BodySolve ? 85f : 70f), dt * 360f); // 옆걸음: 발이 가는 쪽을 거의 그대로 본다 (전에는 70도에서 막혀 발이 20도 비스듬히 미끄러졌다)
        }
        else legYaw = Mathf.MoveTowardsAngle(legYaw, 0, dt * 240f);
        TurnFeet(modeA && grounded && speed <= 0.3f && air < 0.01f && PlayerController.BodySolve, dt);
        float footOffMean = 0.5f * (FootOff(0) + FootOff(1));

        // 걸음 주기: 두 걸음(왼발+오른발)에 가는 거리
        // 평소에는 두 걸음이 발소리 한 번 간격(Stride)이고, 오른발이 발소리에 맞춰 디딘다 (발소리는 한 발에만 난다)
        // (2026-12-04 모션 다듬기 2) 평소에는 발소리 하나에 한 발을 디딘다: 두 걸음 = 발소리 둘. 다리 박자는 발소리 박자(pc.StepPhase)를 그대로 쓴다
        //  (전에는 발소리 하나에 두 걸음을 걸어 왼발은 소리 없이 디뎠고, 박자도 조금씩 당겨 맞추느라 어긋나 있는 때가 있었다)
        float cycle = modeA ? pc.Stride * 2f : pc.IsRunning ? 2.4f : Mathf.Lerp(1.5f, 1.0f, crouch);
        if (modeA) phase = Mathf.PI * pc.StepPhase + Mathf.PI * 1.5f; // 오른발(다리 1)은 phase 3π/2에, 왼발은 π/2에 디딘다
        else if (CineStepPhase.HasValue)
        {
            // 연출이 준 박자 그대로 디딘다. 두 걸음 길이(cycle)는 카메라 빠르기 ÷ 걸음 빠르기로 (안 움직이거나 박자가 멈추면 걷기 값)
            float p = CineStepPhase.Value;
            if (!float.IsNaN(cineStepLast) && dt > 0f) cineStepRate = Mathf.Lerp(cineStepRate, Mathf.Max(0f, (p - cineStepLast) / dt), 1f - Mathf.Exp(-dt * 10f));
            cineStepLast = p;
            if (cineStepRate > 0.2f && speed > 0.1f) cycle = Mathf.Clamp(2f * speed / cineStepRate, 0.6f, 3.2f);
            phase = Mathf.PI * p + Mathf.PI * 1.5f;
        }
        else if (grounded) phase += speed * dt / cycle * Mathf.PI * 2;
        if (!CineStepPhase.HasValue || modeA) { cineStepLast = float.NaN; cineStepRate = 0f; }
        // 발이 몸 앞뒤로 나가는 거리는 다리가 닿는 만큼만 (0.42 m). 발소리 간격(1.45 / 1.9 m)은 그보다 길어서, 디딘 발은 땅에 붙은 채 몸이 지나가고(stanceFrac) 남은 동안 길게 내딛는다
        float reach = Mathf.Min(cycle * 0.25f, 0.42f);
        float stride = reach * moveAmount;
        float stanceFrac = Mathf.Clamp(2f * reach / cycle, 0.05f, 0.5f); // 한 다리 주기에서 발이 땅에 있는 몫: 걷기 0.29, 달리기 0.22, 앉아 걷기 0.47
        float runK = pc.IsRunning ? 1f : 0f, bigRun = 0f; // 달리는 정도와 연출이 더 키운 몫 (CineRunAmount)
        if (!modeA) { bigRun = Mathf.Clamp01(CineRunAmount); runK = Mathf.Max(runK, bigRun); }
        // 모션 다듬기 7 (2026-12-06, 사용자 "지금 뛰는거 방공호 나갈때 처럼"): 평소 달리기도 출발 연출처럼 발을 더 높이 들고 엉덩이가 뒤에 남아 몸이 앞으로 기운다 (0.25초에 걸쳐)
        runBig = Mathf.MoveTowards(runBig, modeA && PlayerController.RunJumpMotion && pc.IsRunning ? 1f : 0f, dt * 4f);
        if (modeA) bigRun = runBig;
        float lift = (0.13f + 0.11f * runK + 0.06f * bigRun) * moveAmount;

        // 몸은 카메라(눈) 아래 바닥에 선다: 머리 흔들림·출발 연출로 카메라가 옆으로 가면 몸도 같이 간다.
        // 플레이어 발밑은 바닥에서 캐릭터 컨트롤러 피부 두께만큼 떠 있으니 몸은 그만큼 내린다
        var cam = pc.cameraRoot;
        float skin = cc.skinWidth;
        Vector3 eye; float pitch; Quaternion headRot;
        if (modeA)
        {
            // 평소: 발은 플레이어 발밑에 서고, 눈은 EyeLocal (걸음 흔들림은 무릎이 받는다). 머리는 시선의 일부만 숙이고 나머지는 눈을 굴리는 셈 (BodyFrame)
            root.localPosition = new Vector3(0, -skin, 0);
            root.localRotation = Quaternion.identity;
            var eyeL0 = pc.EyeLocal;
            eye = new Vector3(eyeL0.x, eyeL0.y + skin, eyeL0.z);
            pitch = pc.Pitch;
            headRot = Quaternion.Euler(BodyFrame.HeadPitch(pitch), 0, 0);
        }
        else
        {
            // 연출(출발·연료 붓기): 카메라가 옮겨 가므로 몸이 카메라 밑을 따라가며 카메라가 보는 쪽을 본다
            root.localPosition = cineRootPos;
            root.localRotation = cineRootRot;
            eye = new Vector3(0, cineEyeY, 0);
            Vector3 fwd = root.InverseTransformDirection(cam.forward);
            pitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            headRot = Quaternion.Euler(BodyFrame.HeadPitch(pitch), 0, 0);
        }
        Vector3 neck = eye + headRot * eyeToNeck;

        // 엉덩이: 서면 무릎이 거의 펴지는 높이, 앉으면 낮아지며 뒤로 빠진다. 걸으면 걸음마다 살짝 출렁인다
        hipBob = -Mathf.Abs(Mathf.Sin(phase)) * 0.035f * moveAmount;
        float hipY = Mathf.Lerp(standHip, crouchHip, crouch) + hipBob + air * 0.12f;
        hipY = Mathf.Min(hipY, neck.y - 0.3f);
        float dy = neck.y - hipY;
        float lean = Mathf.Sqrt(Mathf.Max(0, torsoLen * torsoLen - dy * dy));
        Vector3 pelvis = new Vector3(0, hipY, neck.z - lean + 0.05f * runK - 0.09f * bigRun - BodyFrame.BackPush(pitch)); // 연출이 크게 뛰면 엉덩이가 뒤에 남아 몸이 앞으로 기운다
        var up = (neck - pelvis).normalized;
        // 다리마다 놓인 방향이 다르다 (제자리 돌기): 아래 다리 반복에서 정한다
        float dir = backward ? -1f : 1f;

        Quaternion torsoRot;
        if (skinned)
        {
            torsoRot = Quaternion.FromToRotation(torsoBindDir, up);
            hips.T.position = root.TransformPoint(pelvis);
            TurnBone(hips, torsoRot * Quaternion.Euler(0, (legYaw - footOffMean) * 0.35f, 0)); // 발이 남아 있으면 엉덩이도 그쪽으로 조금 남는다
            if (chest != null) TurnBone(chest, torsoRot);
            if (neckB != null) TurnBone(neckB, Quaternion.Slerp(torsoRot, headRot, 0.5f));
            if (headB != null) TurnBone(headB, headRot);
            // 남은 오차 바로잡기: 모델 두 눈 가운데가 정확히 눈 자리(카메라)에 오게 엉덩이째 옮긴다. 다리는 아래에서 다시 풀어 발은 바닥에 그대로
            if (eyeLT != null && eyeRT != null)
            {
                Vector3 d = eye - root.InverseTransformPoint((eyeLT.position + eyeRT.position) * 0.5f);
                if (d.sqrMagnitude < 0.04f) hips.T.position += root.TransformVector(d);
            }
        }
        else
        {
            torsoRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, up).normalized, up);
            head.localPosition = eye + headRot * new Vector3(0, 0.03f, -0.08f);
            head.localRotation = headRot;
            spine.localPosition = pelvis;
            spine.localRotation = torsoRot;
            spine.localScale = new Vector3(1, Mathf.Max(0.6f, (neck - pelvis).magnitude / torsoLen), 1);
        }

        // 다리
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            float ph = phase + (i == 0 ? 0 : Mathf.PI);
            var yaw = Quaternion.Euler(0, legYaw - FootOff(i), 0); // 이 발이 놓인 방향 (제자리에서 돌면 몸보다 늦게 따라온다)
            Vector3 hip = skinned ? Local(upLeg[i].T) : pelvis + Quaternion.Euler(0, (legYaw - footOffMean) * 0.35f, 0) * new Vector3(side * 0.1f, -0.04f, 0);
            // 서면 발은 목·엉덩이 바로 아래 (눈은 목보다 앞이다), 앉으면 조금 앞으로
            Vector3 footRest = new Vector3(side * 0.11f, ankleH, Mathf.Lerp(Mathf.Min(0.02f, neck.z + 0.03f), -0.05f, crouch));
            // 디딘 순간(ph = π/2, 발소리)부터 stanceFrac 동안 발은 몸이 가는 빠르기 그대로 뒤로 간다: 땅 위에서 미끄러지지 않는다. 그 뒤 들어서 앞으로 내딛는다
            float gait = Mathf.Repeat((ph - Mathf.PI * 0.5f) / (Mathf.PI * 2f), 1f), footZ, footUp;
            if (gait < stanceFrac) { footZ = stride * (1f - 2f * gait / stanceFrac); footUp = 0f; }
            else { float sw = (gait - stanceFrac) / (1f - stanceFrac); footZ = -stride * Mathf.Cos(Mathf.PI * sw); footUp = Mathf.Sin(Mathf.PI * sw); }
            Vector3 swing = new Vector3(0, footUp * lift, dir * footZ);
            // 공중: 무릎을 굽혀 발을 끌어올린다 (한 발은 조금 앞)
            Vector3 tuck = new Vector3(side * 0.12f, 0.32f + hipY - standHip, i == 0 ? 0.12f : -0.1f);
            Vector3 ankle = Vector3.Lerp(yaw * (footRest + swing) + new Vector3(0f, footLift[i] * 0.07f, 0f), tuck, air);
            // 벽·가구 앞에서는 발(발끝까지)이 그 안으로 들어가지 않게 당긴다 (보이는 몸이 켜져 있을 때만)
            if (visOn && air < 0.5f) ankle = KeepFootOut(ankle);
            Vector3 fwd = yaw * Vector3.forward;
            Vector3 knee = Knee(hip, ankle, thighLen, shinLen, fwd);
            // 발끝: 발을 들 때 살짝 들린다
            float toeUp = footUp * 18f * moveAmount + air * 30f + footLift[i] * 12f;
            if (skinned)
            {
                // 비틀림 기준은 무릎 경첩 축(엉덩이 오른쪽)에서 얻는다: 허벅지가 수평을 넘어도 뼈가 반 바퀴 돌지 않는다
                Vector3 hinge = yaw * Vector3.right;
                PointBone(upLeg[i], knee - hip, Vector3.Cross(knee - hip, hinge));
                PointBone(loLeg[i], ankle - knee, Vector3.Cross(ankle - knee, hinge));
                TurnBone(footB[i], yaw * Quaternion.Euler(-toeUp, 0, 0));
                continue;
            }
            thigh[i].Set(hip, knee, fwd);
            shin[i].Set(knee, ankle, fwd);
            Vector3 toe = ankle + yaw * (Quaternion.Euler(-toeUp, 0, 0) * new Vector3(0, -0.035f, 0.2f));
            foot[i].Set(ankle - yaw * new Vector3(0, 0, 0.05f), toe, Vector3.up);
        }

        // 팔: 1인칭 팔이 보이면 그 자리를 그대로, 없으면 걸음에 맞춰 흔든다
        for (int i = 0; i < 2; i++)
        {
            bool rightArm = i == 1;
            float side = rightArm ? 1f : -1f;
            Vector3 shoulder = skinned ? Local(upArm[i].T) : pelvis + torsoRot * new Vector3(side * 0.19f, torsoLen * 0.86f * spine.localScale.y, 0);
            Vector3 elbow, wrist;
            Quaternion handRot;
            Vector3 e = Vector3.zero, w = Vector3.zero;
            Quaternion hr = Quaternion.identity;
            bool follow = hands != null && hands.ArmPose(rightArm, out e, out w, out hr);
            var visArm = rightArm ? visArmR : visArmL;
            if (visArm != null && visArm.enabled != (visOn && !follow)) visArm.enabled = visOn && !follow;
            if (follow)
            {
                // 1인칭 팔은 화면 아래에 보이게 눈(카메라) 바로 앞에 놓인다. 그 자리를 그대로 쓰면 그림자 몸이 두 손을 얼굴 앞에 든
                // '카메라를 든' 모양이 되고, 고개를 숙이면 팔도 따라 들린다 (12-03 피드백). 그래서 카메라 기준 자리를 몸(어깨) 기준으로 옮긴다:
                // 평소 자리는 가슴 앞 아래(ArmHold), 휘두르기·먹기 같은 몸짓은 1인칭 손이 평소 자리에서 움직인 만큼만 더하고, 고개 숙임은 조금만 따른다
                var camT = pc.cameraRoot;
                Vector3 wl = camT.InverseTransformPoint(w);
                if (!armRestSet[i]) { armRest[i] = wl; armRestSet[i] = true; }
                Vector3 gesture = wl - armRest[i];
                armRest[i] = Vector3.Lerp(armRest[i], wl, dt * (gesture.sqrMagnitude < 0.0064f ? 2f : 0.15f)); // 몸짓 중에는 평소 자리를 거의 옮기지 않는다
                var bodyRot = Quaternion.Euler(Mathf.Clamp(pitch, -60f, 60f) * 0.25f, 0, 0);
                wrist = shoulder + bodyRot * (new Vector3(side * ArmHold.x, ArmHold.y, ArmHold.z) + gesture * 0.9f);
                elbow = shoulder + new Vector3(side * 0.1f, -0.3f, -0.08f); // 팔꿈치는 몸 옆 아래로 굽힌다
                handRot = bodyRot * (Quaternion.Inverse(camT.rotation) * hr);
                if (!skinned) elbow = Knee(shoulder, wrist, upperArmLen, lowerArmLen, elbow - (shoulder + wrist) * 0.5f);
            }
            else
            {
                armRestSet[i] = false;
                // 걸으면 같은 쪽 다리와 반대로 흔든다. 달리면 팔꿈치를 굽혀 크게 흔든다
                float ph = phase + (rightArm ? Mathf.PI : 0);
                float run = runK;
                armSwing[i] = Mathf.Lerp(armSwing[i], -Mathf.Sin(ph) * dir * (22f + 18f * run + 14f * bigRun) * moveAmount, dt * 12);
                var armRot = torsoRot * Quaternion.Euler(armSwing[i], 0, side * 8f);
                elbow = shoulder + armRot * new Vector3(0, -upperArmLen, 0);
                float bend = 18f + 62f * run + 30f * crouch;
                wrist = elbow + armRot * (Quaternion.Euler(-bend, 0, 0) * new Vector3(0, -lowerArmLen, 0));
                var lowerDir = (wrist - elbow).normalized;
                // 늘어뜨린 손: 손가락은 아래팔 방향, 엄지는 앞
                handRot = Quaternion.LookRotation(lowerDir, Vector3.ProjectOnPlane(torsoRot * Vector3.forward, lowerDir));
            }

            if (skinned)
            {
                PoseArm(i, shoulder, elbow, wrist, handRot, follow, dt);
                continue;
            }
            if (follow)
            {
                upper[i].Set(shoulder, elbow, Vector3.up);
                // 1인칭 소매 안쪽으로 조금 가늘게 (1인칭 팔에 그림자 자국이 지지 않게)
                lower[i].Set(elbow, wrist, Vector3.up);
                hand[i].localPosition = wrist + handRot * new Vector3(side * 0.012f, 0, 0.045f);
                hand[i].localRotation = handRot;
                hand[i].localScale = new Vector3(0.022f, 0.06f, 0.08f);
                continue;
            }
            upper[i].Set(shoulder, elbow, Vector3.forward);
            lower[i].Set(elbow, wrist, Vector3.forward);
            var ld = (wrist - elbow).normalized;
            hand[i].localPosition = wrist + ld * 0.05f;
            hand[i].localRotation = Quaternion.LookRotation(ld, torsoRot * Vector3.right * side);
            hand[i].localScale = new Vector3(0.03f, 0.08f, 0.1f);
        }
    }

    // 모델 팔: 어깨에서 손목까지 두 마디 IK (팔꿈치는 1인칭 팔꿈치 쪽으로), 모자라면 팔을 조금 늘인다. 손은 1인칭 손 방향, 손가락은 쥔다
    void PoseArm(int i, Vector3 shoulder, Vector3 elbowHint, Vector3 wrist, Quaternion handRot, bool follow, float dt)
    {
        float reach = (wrist - shoulder).magnitude;
        float stretch = Mathf.Clamp(reach / ((upperArmLen + lowerArmLen) * 0.98f), 1f, 1.35f);
        loArm[i].T.localPosition = loArm[i].BindLocalPos * stretch;
        handB[i].T.localPosition = handB[i].BindLocalPos * stretch;
        float a = upperArmLen * stretch, b = lowerArmLen * stretch;
        Vector3 bendHint = elbowHint - (shoulder + wrist) * 0.5f;
        Vector3 elbow = Knee(shoulder, wrist, a, b, bendHint);
        Vector3 fingersDir = handRot * Vector3.forward, thumbDir = handRot * Vector3.up;
        Vector3 upperDir = elbow - shoulder;
        Vector3 bendDir = Vector3.ProjectOnPlane(wrist - elbow, upperDir.normalized);
        if (bendDir.sqrMagnitude < 1e-5f) bendDir = thumbDir;
        PointBone(upArm[i], upperDir, bendDir);
        PointBone(loArm[i], wrist - elbow, thumbDir);
        PointBone(handB[i], fingersDir, thumbDir);
        // 손가락: 1인칭 손이 무엇을 쥐고 있으면 주먹에 가깝게, 늘어뜨리면 살짝 굽힌다
        grip[i] = Mathf.MoveTowards(grip[i], follow ? 1f : 0f, dt * 4f);
        var fl = fingers[i]; var fa = fingerAxis[i];
        for (int k = 0; k < fl.Length; k++)
            fl[k].T.localRotation = fl[k].BindLocal * Quaternion.AngleAxis(Mathf.Lerp(fl[k].CurlRest, fl[k].CurlGrip, grip[i]), fa[k]);
    }

    // 발끝(발목 앞 0.2 m)까지 벽·가구에 닿지 않게 발목을 몸 쪽으로 당긴다 (몸 기준). 움직이는 것(적·물건)은 세지 않는다
    Vector3 KeepFootOut(Vector3 ankle)
    {
        var flat = new Vector3(ankle.x, 0, ankle.z);
        float len = flat.magnitude;
        if (len < 0.03f) return ankle;
        const float Toe = 0.2f, Gap = 0.03f;
        Vector3 o = root.TransformPoint(new Vector3(0, 0.22f, 0)), d = root.TransformDirection(flat / len);
        int n = Physics.SphereCastNonAlloc(o, 0.05f, d, footHits, len + Toe + Gap, ~0, QueryTriggerInteraction.Ignore);
        float room = len + Toe + Gap;
        for (int k = 0; k < n; k++)
        {
            var h = footHits[k];
            if (h.distance <= 0f || h.collider.attachedRigidbody != null || h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() != null) continue;
            room = Mathf.Min(room, h.distance);
        }
        float keep = Mathf.Max(0f, room - Toe - Gap);
        if (keep >= len) return ankle;
        float s = keep / len;
        return new Vector3(ankle.x * s, ankle.y, ankle.z * s);
    }

    // 두 마디 다리의 무릎 자리: 엉덩이~발목 거리에 맞춰 무릎을 앞(forward) 쪽으로 굽힌다
    static Vector3 Knee(Vector3 hip, Vector3 ankle, float a, float b, Vector3 forward)
    {
        var d = ankle - hip;
        float len = Mathf.Clamp(d.magnitude, 0.05f, a + b - 0.001f);
        var dirN = d.normalized;
        float cos = Mathf.Clamp((a * a + len * len - b * b) / (2 * a * len), -1f, 1f);
        float ang = Mathf.Acos(cos);
        var bendDir = Vector3.ProjectOnPlane(forward, dirN);
        if (bendDir.sqrMagnitude < 1e-6f) bendDir = Vector3.forward;
        bendDir.Normalize();
        return hip + (dirN * Mathf.Cos(ang) + bendDir * Mathf.Sin(ang)) * a;
    }
}
