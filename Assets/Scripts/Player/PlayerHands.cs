using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// 1인칭 손 (HandRig 두 개): 왼손은 꺼낸 손전등(F로 꺼내고 넣는다. 넣어 두면 빈손), 오른손은 핫바에서 고른 아이템을 아이템마다 다른 모양(HeldItems)으로 쥔다.
// 손가락은 쥔 물건 표면에 닿을 때까지 감는다(HandRig.Wrap). 바꿔 들 때는 손을 내렸다 올리며 펴진 손가락을 오므려 쥔다.
// 주먹·찌르기·휘두르기·새총·먹기·마시기·붕대 감기·구급상자·라이터 켜기·손전등 딸깍 같은 몸짓은 기본 자세 위에 얹는다.
// 구운 고기는 가로로 들고 세 번 뜯어 먹는다: 박자마다 고개가 오른쪽에서 왼쪽으로 홱 당겨진다 (화면 당김은 LateUpdate에서 카메라에 얹는다).
// 달리면 육상 선수처럼 양팔을 엇갈려 앞뒤로 크게 젓는다 (빈손은 손을 편 채, 물건을 들었으면 작게; 손전등을 켰으면 불빛이 흔들리지 않게 조금만).
// 연출(방공호 문 열기)에서는 SetStowed로 든 물건을 내려놓고(손이 내려갔다 빈손으로 올라온다) LockRight·LockLeft로 두 손을 바깥 세계의 한 점에 붙일 수 있다 (왼손은 든 손전등을 잠시 감춘다).
// 그때 팔뚝은 어깨(화면 오른쪽 아래)에서 굽힌 팔꿈치를 거쳐 손목으로 오게 두어, 손이 멀리 있어도 팔이 몸에서 떨어져 보이지 않는다.
// 조명 아래 플레이어 그림자는 그림자 전용 몸(PlayerShadowBody)이 이 팔들을 따라 움직이며 드리운다.
public partial class PlayerHands : MonoBehaviour
{
    public static PlayerHands Instance { get; private set; }

    // 손잡이를 쥔 손 안의 손잡이 축 (손 좌표): 새끼 쪽 손목 가까이에서 검지 뿌리 쪽으로 비스듬히 지난다
    static readonly Vector3 PowerAxis = new Vector3(0, 1f, 0.4f).normalized;

    PlayerController pc;
    PlayerFlashlight flashlight;
    PlayerHotbar hotbar;
    Transform handsRoot;
    HandRig right, left;

    // 오른손
    string heldId;
    GameObject heldModel;
    HeldSpec heldSpec;
    GameObject lighterFlame;
    readonly float[] gripPose = new float[HandRig.PoseLength]; // 쥔 손가락 (빈손이면 힘 뺀 손)
    readonly float[] fingers = new float[HandRig.PoseLength];  // 지금 손가락
    readonly float[] target = new float[HandRig.PoseLength];
    float lower = 1f; // 바꿔 들며 손을 내린 정도 (1 = 화면 아래)
    float grab = 1f;  // 올라오며 손가락을 오므린 정도
    bool flickPending;

    // 몸짓
    enum Move { None, Punch, Stab, Swing, Shoot, Use, Flick, Toss, SlashLR, SlashRL, Smash }
    bool slashRight; // 다음 베기는 오른쪽 위에서 시작하는가 (번갈아)
    Move move;
    float moveT = 1f, moveTime = 1f;
    UseGesture useKind;
    EffectAudio.UseCue[] useCues; // 지금 쓰는 몸짓의 소리 박자
    UseGesture queuedKind;        // 기다리는 사용(useQueued)의 몸짓
    bool handsAway;               // 침대에 눕거나 죽었거나 연출로 손이 감춰졌다 (쓰는 소리를 내지 않는다)
    string useItem; // 쓰는 몸짓 동안 손에 보일 아이템 (소지품 창에서 쓴 것도 손에 들려 보인다)
    string scriptItem; // 연출 동안 오른손에 들 아이템 (연료 붓기: 연료통). 손을 붙여도(LockRight) 감추지 않는다
    bool useQueued;

    // 왼손 (손전등)
    readonly float[] leftGrip = new float[HandRig.PoseLength];
    readonly float[] leftFingers = new float[HandRig.PoseLength];
    float lowerLeft = 1f, clickT = 1f;
    bool wasOn;
    bool leftHolds;      // 왼손이 지금 손전등을 들고 있는가 (꺼내기·넣기 동작이 끝난 상태)
    float leftSwap = 1f; // 꺼내거나 넣으며 왼손을 화면 아래로 내린 정도 (1 = 화면 밖)

    bool hidden; // 연출(3인칭 장면) 동안 손을 감춘다
    Vector3 sway, swayVel; // 시점을 돌릴 때 손이 늦게 따라오는 돌림 (도: x 끄덕, y 좌우, z 갸웃)과 그 빠르기
    float lastYaw, lastPitch; bool swayInit;
    float stepLag; // 손이 발 디딤보다 늦는 몫 (걸음 박자 단위)
    float bobPhase, run, pump; // pump: 달리기 팔 젓기 (-1 뒤 ~ 1 앞, 오른팔 기준. 왼팔은 반대)
    GameObject leftModel;      // 왼손 손전등 모델 (손전등이 없으면 감춘다)
    // 연출용 오른손 고정: 손목 자리·손 방향(월드), 섞는 정도, 손가락 모양
    Vector3 lockWrist;
    Quaternion lockRot = Quaternion.identity;
    float lockWeight;
    float[] lockFingers;
    bool stowed; // 연출 동안 든 물건을 내려놓고 빈손이 된다
    // 연출용 왼손 고정 (오른손과 같은 식)
    Vector3 lockWristL;
    Quaternion lockRotL = Quaternion.identity;
    float lockWeightL;
    float[] lockFingersL;
    // 1인칭 오른쪽 어깨 자리 (카메라 기준)와 손목이 꺾이는 한계
    static readonly Vector3 ShoulderLocal = new Vector3(0.19f, -0.27f, -0.08f);
    const float MaxWristBend = 70f;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        pc = GetComponent<PlayerController>();
        flashlight = GetComponent<PlayerFlashlight>();
        hotbar = GetComponent<PlayerHotbar>();
        Init(pc.cameraRoot);
        if (GetComponent<PlayerShadowBody>() == null) gameObject.AddComponent<PlayerShadowBody>();
    }

    // 손 둘과 손전등을 만든다 (편집기 미리보기에서도 부른다)
    public void Init(Transform cameraRoot)
    {
        handsRoot = new GameObject("Hands").transform;
        handsRoot.SetParent(cameraRoot, false);
        right = new HandRig(handsRoot, "RightArm", 1);
        left = new HandRig(handsRoot, "LeftArm", -1);
        System.Array.Copy(HandRig.Relaxed, gripPose, HandRig.PoseLength);
        System.Array.Copy(HandRig.Open, fingers, HandRig.PoseLength);

        // 왼손 손전등. 실제 불빛(Spot Light)도 렌즈 앞으로 옮겨 손을 따라 흔들린다
        var model = new GameObject("FlashlightModel").transform;
        leftModel = model.gameObject;
        ItemVisuals.Build("flashlight", model, ItemUse.Held);
        var spec = HeldItems.Fit(HeldItems.LeftFlashlight, model, "GripPointL"); // Tripo 모델이면 그 모델에서 잰 손잡이 (공용 표는 그대로)
        Attach(left, model, spec);
        SeatOnPalm(left, model, spec, "flashlight"); // 실제 겉면이 손바닥에 닿게 (PlayerHands.Grip.cs)
        ComputeGrip(left, model, spec, leftGrip, "flashlight");
        System.Array.Copy(leftGrip, leftFingers, HandRig.PoseLength);
        left.Apply(leftFingers);
        var tip = new GameObject("Tip").transform;
        tip.SetParent(model, false);
        tip.localPosition = ItemVisuals.Anchor(model, "LightTip", new Vector3(0, 0.028f, 0.125f)); // 렌즈 1 cm 앞 (Tripo 모델은 프리팹의 LightTip)
        if (flashlight != null && flashlight.spot != null)
        {
            spotTip = tip; // 두 손 내리찍기 동안 불빛을 가슴으로 옮겼다가 돌려놓을 자리
            flashlight.spot.transform.SetParent(tip, false);
            flashlight.spot.transform.localPosition = Vector3.zero;
            flashlight.spot.transform.localRotation = Quaternion.identity;
        }
        foreach (var r in handsRoot.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = ShadowCastingMode.Off;
        leftModel.SetActive(false); // 꺼내기 전에는 보이지 않는다 (PoseLeft가 꺼낼 때 켠다)
    }

    // 그림자 몸(PlayerShadowBody)이 따라갈 1인칭 팔: 화면에 보이면 true와 함께 팔꿈치·손목 자리와 손 방향 (월드 좌표)
    public bool ArmPose(bool rightArm, out Vector3 elbow, out Vector3 wrist, out Quaternion hand)
    {
        var rig = rightArm ? right : left;
        elbow = wrist = Vector3.zero;
        hand = Quaternion.identity;
        if (rig == null || handsRoot == null || !handsRoot.gameObject.activeInHierarchy || !rig.Elbow.gameObject.activeSelf) return false;
        elbow = rig.Elbow.position;
        wrist = rig.Wrist.position;
        hand = rig.Wrist.rotation;
        return true;
    }

    // ---------- 몸짓 시작 (다른 스크립트가 부른다) ----------

    // 공격 키: 빈손이면 주먹, 무언가 들었으면 그것으로 찌르듯 내민다 (단검·라이터)
    // 돌려주는 값: 무기가 닿는 순간과 휘두르는 소리를 낼 때 (초). PlayerCombat이 피해·소리를 여기에 맞춘다
    public MeleeTiming PlayPunch()
    {
        if (heldId == null) return StartMelee(Move.Punch, FistPunch);
        if (KeyedJab) return StartMelee(Move.Stab, ItemJab); // 살짝 당겼다 내지르고 지나쳤다 돌아온다 (PlayerHands.Attack.cs)
        StartMove(Move.Stab, 0.34f); // 무기가 아닌 것(라이터 등)은 예전처럼 내민다
        return new MeleeTiming { Contact = 0.10f, Whoosh = 0f };
    }
    public MeleeTiming PlaySwing() => StartMelee(Move.Swing, BatSwing);
    // 단검: 오른쪽 위→왼쪽 아래, 왼쪽 위→오른쪽 아래 대각선 베기를 번갈아. 1.2초 넘게 쉬었으면 첫 베기는 늘 오른쪽 위에서 (자연스러운 첫 동작)
    public MeleeTiming PlaySlash()
    {
        if (Time.time - lastSlashAt > 1.2f) slashRight = true;
        lastSlashAt = Time.time;
        var t = StartMelee(slashRight ? Move.SlashRL : Move.SlashLR, slashRight ? SlashForehand : SlashBackhand);
        slashRight = !slashRight;
        return t;
    }
    // 버리기: 손을 앞·아래로 휙 내리며 놓는다
    public void PlayToss()
    {
        if (KeyedToss) StartMelee(Move.Toss, TossFlick); // 곧바로 앞·아래로 휙 (PlayerHands.Attack.cs)
        else StartMove(Move.Toss, 0.32f);
    }
    // 새총: 돌려주는 Contact = 고무줄을 놓는 때 (초). PlayerCombat이 이때 돌을 쏘고 튕기는 소리를 낸다 (0이면 누른 순간)
    public MeleeTiming PlayShoot()
    {
        if (AttackSolve) return StartMelee(Move.Shoot, SlingRelease);
        StartMove(Move.Shoot, 0.35f);
        return new MeleeTiming();
    }

    // 아이템을 쓴다: 그 아이템을 손에 들고(핫바에 없어도) 아이템마다 다른 몸짓을 한다
    // 쓴 아이템마다 소리가 꼭 한 번은 난다: 몸짓을 시작하기 전에 다음 사용에 밀린 것, 연출 중(연료 붓기)이거나 손이 감춰져 몸짓을 못 하는 것은 첫 소리를 바로 낸다
    public void PlayUse(string id)
    {
        var kind = HeldItems.Get(id).Use;
        bool hadQueued = useQueued && useItem != null;
        if (hadQueued) EffectAudio.PlayUseNow(useItem, queuedKind);
        if (scriptItem != null || handsAway || stowed) // 내려놓은 동안(방공호 문 열기)도 몸짓을 시작할 수 없다
        {
            EffectAudio.PlayUseNow(id, kind);
            if (hadQueued) useItem = null; // 밀려난 아이템을 계속 들고 있지 않게 (하던 몸짓이 있으면 그대로 끝낸다)
            useQueued = false;
            return;
        }
        if (move == Move.Use) CutUse(); // 하던 몸짓의 남은 소리는 내지 않는다 (새 아이템으로 바꿔 드는 동안 엉뚱한 소리가 나지 않게. 한 소리도 안 났으면 첫 소리만)
        queuedKind = kind; // 몸짓 모양(useKind)은 새 아이템을 손에 들고 시작할 때 바꾼다
        useItem = id;
        useQueued = true;
    }

    void StartMove(Move m, float seconds)
    {
        // 쓰는 몸짓을 다른 몸짓(공격·버리기·쏘기)이 끊으면 남은 소리는 버리되, 아직 한 소리도 나기 전이면 첫 소리를 한 번 낸다
        // (구운 고기는 첫 소리가 0.45초(EffectAudio.MeatBiteAt)에 있어, 그 전에 끊기면 먹은 소리가 하나도 나지 않았다).
        // 새 쓰기 몸짓의 시작(UpdateSwap)은 뺀다: 거기서는 useCues가 이미 새 아이템 것이라 첫 소리가 두 번 난다
        if (m != Move.Use) CutUse();
        melee = null; // 키 몸짓이면 StartMelee가 이어서 정한다
        move = m;
        moveTime = seconds;
        moveT = 0;
    }

    // 하던 쓰기 몸짓의 남은 소리를 버린다. 첫 박자를 아직 안 지났으면 첫 소리만 바로 낸다
    // (박자 0에 소리가 있는 아이템(물·통조림·붕대·구급상자)은 몸짓을 시작한 그 프레임에 이미 났으므로 다시 나지 않는다). 손이 감춰졌으면 내지 않는다
    void CutUse()
    {
        if (move == Move.Use && moveT < 1f && useCues != null && useCues.Length > 0 && !handsAway && UseFirstPending())
            PlayFirstUse(); // (PlayerHands.Use.cs)
        useCues = null;
    }

    static float UseSeconds(UseGesture g) =>
        g == UseGesture.Drink ? (UseSolve ? 2.0f : 1.5f) : g == UseGesture.Eat ? 1.3f : g == UseGesture.EatMeat ? MeatEatSeconds : g == UseGesture.Bandage ? 1.4f : g == UseGesture.Medkit ? 1.1f : 0.8f;
    // 구운 고기 뜯어 먹기 길이 (초). 박자는 EffectAudio.MeatBiteAt (비율)이라 길이를 바꾸면 소리도 함께 옮겨진다
    const float MeatEatSeconds = 1.5f;

    // ---------- 매 프레임 ----------

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0 || handsRoot == null) return;
        var s = GameManager.Instance.State;

        // 침대에 누우면(그리고 쓰러져 죽으면, 3인칭 연출 동안) 손을 감춘다
        bool asleep = pc.SleepBlend > 0.05f || pc.IsDead || hidden;
        if (handsRoot.gameObject.activeSelf == asleep) handsRoot.gameObject.SetActive(!asleep);
        handsAway = asleep;

        string want = hotbar != null ? hotbar.SelectedId : null;
        if (want == "flashlight") want = null; // 손전등은 왼손 담당
        Vector2 look = Mouse.current != null && !pc.InputBlocked ? Mouse.current.delta.ReadValue() : Vector2.zero;
        Drive(dt, want, flashlight != null && flashlight.HandOut, flashlight != null && flashlight.AimOn, pc.IsRunning, pc.HorizontalSpeed, look);
    }

    // ---------- 고기 뜯기 화면 당김 ----------
    // 카메라(손의 부모)를 tug만큼(도: x 끄덕, y 좌우, z 갸웃) 더 돌린다. tugTarget은 매 프레임 PoseRight가 비우고 UseMove(EatMeat)가 채운다.
    // PlayerController는 Update마다 cameraRoot.localRotation을 새로 쓰는데 두 스크립트의 Update 순서는 정해져 있지 않다 (실행 순서 설정 없음).
    // 그래서 모든 Update가 끝난 뒤인 LateUpdate에서 한 번 곱한다: 다음 프레임에 PlayerController가 덮어쓰므로 쌓이지 않는다.
    // 멈춘 동안(dt 0)은 PlayerController도 카메라를 쓰지 않으니 이쪽도 얹지 않는다 (얹으면 매 프레임 쌓인다). 손은 카메라 자식이라 함께 돌아 화면에서는 배경만 홱 돈다
    Vector3 tugTarget, tug;

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0 || handsRoot == null || pc == null) return;
        tug = Vector3.Lerp(tug, handsAway ? Vector3.zero : tugTarget, 1 - Mathf.Exp(-dt * 60f)); // 끊겨도(공격 등) 튀지 않고 0.05초 안에 돌아온다
        if (tug.sqrMagnitude < 1e-4f || pc.CinematicBlend > 0f || pc.SleepBlend > 0f || pc.IsDead) return; // 연출·잠·죽음은 카메라를 월드 자리로 옮기므로 건드리지 않는다
        var cam = handsRoot.parent;
        if (cam != null) cam.localRotation *= Quaternion.Euler(tug);
    }

    void Drive(float dt, string want, bool hasLight, bool lightOn, bool running, float speed, Vector2 look)
    {
        if (useItem != null) want = useItem;
        if (stowed) want = null; // 연출: 든 것을 내려놓는다 (내렸다가 빈손으로 올라온다)
        if (scriptItem != null) want = scriptItem;
        UpdateSwap(dt, want);
        UpdateWall(dt);

        // 마우스를 돌리면 손이 살짝 늦게 따라오고, 걸으면 흔들리고, 가만히 있으면 숨쉬듯 오르내린다
        // (2026-12-04 모션 다듬기 2) 시점 흔들림: 전에는 마우스 이동량(프레임 수에 따라 달라진다)으로 손을 옆으로 밀기만 했다.
        // 이제 카메라가 도는 빠르기(초당 도)를 재서, 손 전체가 카메라를 축으로 조금 늦게 따라 돌고(든 물건이 기울며 끌려온다) 멈추면 살짝 지나쳤다 돌아온다
        float yawNow = pc.transform.eulerAngles.y, pitchNow = pc.Pitch;
        if (!swayInit) { lastYaw = yawNow; lastPitch = pitchNow; swayInit = true; }
        float yawVel = Mathf.DeltaAngle(lastYaw, yawNow) / dt, pitchVel = (pitchNow - lastPitch) / dt;
        lastYaw = yawNow; lastPitch = pitchNow;
        if (pc.InputBlocked || dt > 0.1f) yawVel = pitchVel = 0f; // 연출이 시점을 돌릴 때와 긴 멈춤 뒤에는 끌려가지 않는다
        var targetSway = new Vector3(Mathf.Clamp(-pitchVel * 0.010f, -2.5f, 2.5f), Mathf.Clamp(-yawVel * 0.012f, -3.5f, 3.5f), Mathf.Clamp(yawVel * 0.006f, -2f, 2f));
        const float swayW = 2f * Mathf.PI * 6f, swayZeta = 0.5f; // 6 Hz, 조금 덜 감쇠: 멈출 때 한 번 지나쳤다 돌아온다
        swayVel = (swayVel + dt * swayW * swayW * (targetSway - sway)) / (1f + 2f * swayZeta * swayW * dt + swayW * swayW * dt * dt);
        sway += swayVel * dt;
        // 발소리 박자에 맞춘다: 한 걸음(pc.Stride)마다 손이 한 번 내려앉고, 두 걸음에 팔이 한 번 왕복한다 (전에는 거리 2.6m마다라 달릴 때 발소리보다 느렸다)
        // 걸음: 발소리 박자(pc.StepPhase, 정수가 되는 순간 발소리)를 그대로 쓴다. 전에는 따로 적분해 조금씩 어긋났고 두 걸음에 한 번만 내려앉았다.
        // 손은 카메라의 자식이라 머리 흔들림을 이미 따라간다. 여기에 얹는 것은 손이 머리보다 조금 늦게(0.06초) 더 내려앉는 몫이다: 디딜 때 든 물건 끝이 살짝 숙여진다
        // 늦는 몫은 걷는 동안에만 부드럽게 따라간다: 순간 빠르기로 바로 셈하면 멈추거나 달리기로 바꾸는 프레임에 손이 5 mm쯤 튄다 (멈춘 뒤에는 w가 0으로 줄어 보이지 않는다)
        if (speed > 0.3f) stepLag = Mathf.Lerp(stepLag, 0.06f * speed / pc.Stride, 1f - Mathf.Exp(-dt * 8f));
        float w = pc.BobWeight, late = pc.StepPhase - stepLag;
        bobPhase = pc.StepPhase * Mathf.PI;
        var bob = new Vector3(Mathf.Sin(late * Mathf.PI) * 0.005f, -Mathf.Cos(late * Mathf.PI * 2f) * 0.006f, 0) * w;
        float stepPitch = Mathf.Cos(late * Mathf.PI * 2f) * 0.7f * w, stepRoll = Mathf.Sin(late * Mathf.PI) * 0.8f * w;
        // 숨: 카메라와 같은 박자로, 조금 늦게. 지치면 크게 (전에는 늘 같은 3 mm 사인이었다). 착지하면 손이 머리보다 조금 더 가라앉는다
        float tired = pc.Tired, br = pc.BreathPhase - 0.7f;
        var breath = new Vector3(Mathf.Sin(br * 0.37f + 1.3f) * 0.0012f, Mathf.Sin(br) * (0.0025f + tired * 0.006f) + (PlayerController.RunJumpMotion ? 0f : pc.LandDip * 0.05f), 0);
        JumpHands(dt, out var jump, out float jumpTilt); // 점프: 오를 때 처지고 내려올 때 뜨며, 착지하면 더 내려앉고 숙는다 (PlayerHands.Run.cs)
        handsRoot.localPosition = bob + breath + jump;
        handsRoot.localRotation = Quaternion.Euler(sway.x + stepPitch + Mathf.Sin(br - 0.3f) * (0.35f + tired * 0.9f) + jumpTilt, sway.y, sway.z + stepRoll);
        run = Mathf.MoveTowards(run, running ? 1f : 0f, dt * 4);
        // 팔 젓기: 발을 디디는 순간에 팔이 끝까지 간다 (오른발을 디딜 때 오른팔이 뒤, 왼팔이 앞). 두 걸음에 한 번 왕복 (전에는 네 걸음에 한 번이라 달리는 발소리보다 훨씬 느렸다).
        // 걸을 때도 달릴 때의 5분의 1만큼 젓는다
        pump = -Mathf.Cos(bobPhase) * Mathf.Max(run, 0.2f * w);

        if (moveT < 1f)
        {
            float before = moveT;
            moveT = Mathf.Min(1f, moveT + (melee != null ? MeleeAdvance(dt) : dt) / moveTime);
            if (moveT >= 1f && melee != null) ClearMelee();
            // 라이터: 엄지로 휠을 긁는 순간 불이 붙는다
            if (move == Move.Flick && before < 0.45f && moveT >= 0.45f && lighterFlame != null)
            {
                lighterFlame.SetActive(true);
                ProceduralAudio.Play2D(ProceduralAudio.LighterFlick(), 0.35f, 1.3f);
            }
            // 쓰는 몸짓: 박자를 지날 때마다 그 소리 (뚜껑 따기·꿀꺽·씹기·붕대 감기·구급상자 달그락, EffectAudio.Use)
            // (죽거나 침대에 누워 손이 감춰지면 남은 소리는 내지 않는다)
            if (move == Move.Use && useCues != null && !handsAway)
                UseSounds(before, moveT); // 녹음의 가장 큰 순간이 몸짓 박자에 오게 (PlayerHands.Use.cs)
        }
        // 다 쓰면 원래 들던 것으로 돌아간다. 쓰는 몸짓을 공격·버리기·쏘기가 끊었으면 그 몸짓이 끝날 때 돌아간다
        // (전에는 끝나는 몸짓이 '쓰기'일 때만 풀어서, 끊긴 뒤에는 쓴 아이템을 계속 들고 핫바를 바꿔도 손이 바뀌지 않았다).
        // 다음 사용이 기다리고 있으면 그 아이템을 계속 든다 (그래야 그 몸짓이 시작된다)
        if (moveT >= 1f && !useQueued && useItem != null) useItem = null;

        PoseRight(dt);
        UpdateTrail();
        // 붕대를 감는 동안은 왼팔을 화면 가운데로 들어 올린다 (오른손이 그 둘레를 둘둘 감는다)
        bool wrapping = move == Move.Use && useKind == UseGesture.Bandage && moveT > (UseSolve ? BandageBeats[0] : 0.08f) && moveT < 0.9f; // 새 몸짓은 찢은 뒤에 팔을 든다
        bandage = Mathf.MoveTowards(bandage, wrapping ? 1f : 0f, dt * 5f);
        PoseLeft(dt, hasLight, lightOn, bandage);
    }

    // ---------- 벽에 붙을 때 손 당기기 ----------
    // 벽에 바짝 붙으면 손이 벽 속으로 들어가 보였다 (몸은 벽에서 0.39 m까지 붙고, 손·든 물건은 카메라 앞 0.6~0.77 m까지 나온다).
    // 손 쪽으로 짧게 살펴 벽·가구가 가까우면 그만큼 손을 아래·몸 쪽으로 내린다 (바꿔 들 때 내리는 것과 같은 쪽. 바짝 붙으면 손이 화면 아래로 빠진다).
    // 뒤로만 당기면 든 물건이 카메라 바로 앞에 크게 걸렸다. 오른손은 바꿔 들 때처럼 앞으로 숙이고, 왼손은 손전등 불빛 방향이 바뀌지 않게 옮기기만 한다 (켠 손전등은 몸 쪽으로만 당긴다).
    // 적·떨어진 물건처럼 움직이는 것(Rigidbody·NavMeshAgent)은 세지 않는다: 붙어 싸울 때 손이 빠지면 안 된다
    float wallR, wallL; // 0 = 벽이 멀다, 1 = 다 당겼다
    static readonly RaycastHit[] wallHits = new RaycastHit[16];
    static readonly Vector3 WallPull = new Vector3(0.02f, -0.16f, -0.1f), WallPullLight = new Vector3(0f, -0.03f, -0.22f);
    const float WallTilt = 30f, WallFar = 0.8f, WallSpan = 0.35f;

    void UpdateWall(float dt)
    {
        var cam = handsRoot.parent;
        float c = WallAmount(cam, Vector3.forward);
        float r = Mathf.Max(c, WallAmount(cam, new Vector3(0.2f, -0.2f, 0.5f)));
        float l = Mathf.Max(c, WallAmount(cam, new Vector3(-0.2f, -0.2f, 0.5f)));
        float k = 1 - Mathf.Exp(-dt * 12);
        wallR = Mathf.Lerp(wallR, r, k);
        wallL = Mathf.Lerp(wallL, l, k);
    }

    // 카메라에서 localDir(카메라 기준) 쪽으로 가장 가까운 고정된 물체까지의 거리를 당길 양(0~1)으로
    float WallAmount(Transform cam, Vector3 localDir)
    {
        var dir = cam.TransformDirection(localDir.normalized);
        int n = Physics.SphereCastNonAlloc(cam.position, 0.06f, dir, wallHits, WallFar, ~0, QueryTriggerInteraction.Ignore);
        float d = WallFar;
        for (int i = 0; i < n; i++)
        {
            var h = wallHits[i];
            var col = h.collider;
            if (h.distance <= 0f || col == null) continue; // 처음부터 겹친 것 (자기 몸)
            if (col.attachedRigidbody != null || col.transform.IsChildOf(transform) || col.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() != null) continue;
            d = Mathf.Min(d, h.distance);
        }
        return Mathf.Clamp01((WallFar - d) / WallSpan);
    }

    // ---------- 스윙 궤적: 무기 끝에 달린 짧은 빛 꼬리, 휘두르거나 찌르는 동안만 남는다 ----------
    TrailRenderer trail;

    void AttachTrail(Transform model, HeldSpec spec)
    {
        var tip = new GameObject("SwingTrail").transform;
        tip.SetParent(model, false);
        tip.localPosition = spec.Point + spec.Axis.normalized * (0.32f / Mathf.Max(0.3f, spec.Scale));
        trail = tip.gameObject.AddComponent<TrailRenderer>();
        // 짧고 가는 꼬리 (12-03: 0.14초·3.5 cm는 휘두른 자리에 띠가 오래 남았다). 방망이는 조금 굵게
        bool bat = spec.Pose == HoldPose.Upright;
        trail.time = bat ? 0.08f : 0.06f;
        trail.startWidth = bat ? 0.05f : 0.02f;
        trail.endWidth = 0f;
        trail.minVertexDistance = 0.005f;
        trail.sharedMaterial = Resources.Load<Material>("Effects/M_WeatherRain");
        trail.startColor = new Color(1f, 0.92f, 0.75f, 0.7f);
        trail.endColor = new Color(1f, 0.6f, 0.3f, 0f);
        trail.emitting = false;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.generateLightingData = false;
    }

    void UpdateTrail()
    {
        if (trail == null) return;
        // 키 몸짓은 무기가 가장 빠른 구간(표의 TrailFrom~TrailTo)에만, 예전 찌르기는 예전처럼
        if (!MeleeTrail(out bool swinging)) swinging = move == Move.Stab && moveT > 0.1f && moveT < 0.65f;
        if (trail.emitting == swinging) return;
        if (swinging) trail.Clear();
        trail.emitting = swinging;
    }

    float bandage; // 왼팔을 붕대 감는 자세로 올린 정도 (0~1)
    static readonly Vector3 BandageWrist = new Vector3(0.0f, -0.15f, 0.36f);
    static readonly Quaternion BandageHand = HandRig.Look(new Vector3(1f, 0.12f, 0.25f), new Vector3(0.1f, 1f, -0.2f));

    // 손에 든 것이 바뀌면 손을 화면 아래로 내렸다가 새 물건을 들고 올라온다
    void UpdateSwap(float dt, string want)
    {
        SwapSound(want); // 꺼내는 소리를 손이 올라오는 박자에 (PlayerHands.Equip.cs)
        boxWant = want; // 두 손 들기: 오른손이 들러 가는 것 (PlayerHands.Carry.cs)
        if (want != heldId)
        {
            lower = Mathf.MoveTowards(lower, 1f, dt / SwapDown(dt)); // 쥐는 자세마다 다른 시간 (PlayerHands.Equip.cs. 예전 0.14)
            if (lower >= 1f && SwapSettled(dt)) SetHeld(want); // 다 내린 손이 실제로 바닥에 닿은 뒤에 바꾼다
            return;
        }
        lower = Mathf.MoveTowards(lower, 0f, dt / SwapUp(dt)); // 예전 0.24
        grab = Mathf.MoveTowards(grab, 1f, dt / GrabSeconds);
        if (lower > 0.05f) return;
        if (useQueued && useItem != null && useItem == heldId)
        {
            useQueued = false;
            useKind = queuedKind;
            useCues = EffectAudio.UseCues(useItem, useKind);
            StartMove(Move.Use, UseSeconds(useKind));
            PrepareUseCues(); // 소리마다 낼 때를 미리 셈한다 (PlayerHands.Use.cs)
        }
        else if (flickPending && moveT >= 1f)
        {
            flickPending = false;
            StartMove(Move.Flick, 0.4f);
        }
    }

    void SetHeld(string id)
    {
        if (heldModel != null) Kill(heldModel);
        heldModel = null;
        trail = null;
        lighterFlame = null;
        flickPending = false;
        heldId = id;
        heldSpec = id != null ? HeldItems.Get(id) : null;
        if (id == null) System.Array.Copy(HandRig.Relaxed, gripPose, HandRig.PoseLength);
        else
        {
            var model = new GameObject("Held_" + id).transform;
            ItemVisuals.Build(id, model, ItemUse.Held);
            heldSpec = HeldItems.Fit(heldSpec, model); // Tripo 모델이면 그 모델에서 잰 손잡이 (코드 모델이면 표 그대로)
            Attach(right, model, heldSpec);
            NudgeGrip(right, model, heldSpec); // 아이템마다 손 안 자리 보정 (GripShift·GripTwist, 0이면 그대로. PlayerHands.Grip.cs)
            SeatOnPalm(right, model, heldSpec, id); // 실제 겉면이 손바닥에 닿게 (PlayerHands.Grip.cs)
            ComputeGrip(right, model, heldSpec, gripPose, id);
            heldModel = model.gameObject;
            // 휘두르는 무기(세워 들거나 앞으로 겨누는 것)에는 끝에 궤적을 단다
            if (heldSpec.Grip == GripKind.Power && (heldSpec.Pose == HoldPose.Upright || heldSpec.Pose == HoldPose.Forward || heldSpec.Pose == HoldPose.Knife)) AttachTrail(model, heldSpec);
            // 라이터는 들고 나서 엄지로 켠다
            if (id == ItemDatabase.LighterId)
            {
                lighterFlame = AddLighterFlame(model);
                lighterFlame.SetActive(false);
                flickPending = true;
            }
        }
        // 펴진 손으로 올라오며 쥔다
        grab = 0;
        System.Array.Copy(HandRig.Open, fingers, HandRig.PoseLength);
        right.Apply(fingers);
    }

    static void Kill(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    // ---------- 쥐기 ----------

    // 아이템을 손에 놓는다: HeldSpec의 손잡이(또는 바닥)를 손 안의 쥐는 자리에 맞춘다
    static void Attach(HandRig rig, Transform model, HeldSpec spec)
    {
        float side = rig.Side;
        var point = spec.Point + spec.Axis.normalized * spec.Slide; // Slide: 손잡이 축을 따라 쥐는 자리를 옮긴다 (닭다리는 관절 혹 쪽으로)
        if (spec.AutoPoint)
        {
            // 아이템 바닥(Axis 반대쪽 끝)의 내 쪽 가장자리를 손바닥에 올린다. 아이템은 손가락 너머 앞으로 뻗어 손이 가려지지 않는다
            var b = LocalBounds(model);
            var up = spec.Axis.normalized;
            var fwd = Vector3.ProjectOnPlane(spec.Second, up).normalized;
            point = b.center - up * Support(b, up) - fwd * Support(b, fwd) * 0.8f;
        }
        float r = spec.Radius * spec.Scale;
        Vector3 at, axis, second;
        switch (spec.Grip)
        {
            case GripKind.Power: // 손바닥과 손가락 사이 홈
                at = new Vector3(-side * (0.012f + rig.PalmGap + r - 0.004f * Mathf.Clamp01(spec.Squeeze)), 0, 0.07f - 0.004f * Mathf.Clamp01(spec.Squeeze)); // 쥠이 세면 손잡이가 손바닥 쪽·손목 쪽으로 몇 mm 더 들어온다 (1 위로는 그대로: 손등 뚫림 막기)
                axis = PowerAxis;
                second = Vector3.forward;
                break;
            case GripKind.Hook: // 손잡이를 주먹으로 쥐고, 물건은 화면에서 똑바로 아래로 매달린다
            {
                at = HookAt(rig, spec); // Power와 같은 자리 (PlayerHands.Grip.cs)
                axis = PowerAxis;
                BasePose(spec.Pose == HoldPose.HangLow ? HoldPose.HangLow : HoldPose.Hook, out _, out var arm, out var wristBend); // 옆에 늘어뜨려 들어도 물건은 화면에서 똑바로 아래로
                if (PlacementFix && spec.HangHinge != 0) second = Quaternion.Inverse(Quaternion.Euler(spec.Euler) * arm * wristBend * HingeRot(spec)) * Vector3.up; // 아이템 돌림(Euler)과 경첩까지 넣은 최종 손 방향에서도 똑바로 아래로 (경첩 0이면 아래 0.8.0 식: Hook 행의 Euler는 y 돌림뿐이라 수식은 같지만 반올림이 달라 높음 판 꼭짓점 2개가 바뀌었다)
                else second = Quaternion.Inverse(arm * wristBend) * Vector3.up;
                break;
            }
            case GripKind.Edge: // 옆에서 쥐기: 물건의 내 쪽 긴 옆면을 손바닥에 대고(윗면은 화면 기준 수평), 엄지는 윗면에 얹고 손가락은 옆면을 감싸 밑을 건다
            {
                BasePose(HoldPose.Side, out _, out var arm, out var wristBend);
                var inv = Quaternion.Inverse(arm * wristBend); // 화면 → 손 좌표
                axis = inv * Vector3.up;
                second = new Vector3(-side, 0, 0); // 깊이 방향 = 손바닥 쪽: 옆면이 손바닥과 나란히 닿고 물건은 화면 가운데 쪽으로 뻗는다
                var b = LocalBounds(model);
                var up = spec.Axis.normalized;
                var fwd = Vector3.ProjectOnPlane(spec.Second, up).normalized;
                point = b.center + up * Support(b, up) - fwd * Support(b, fwd); // 손바닥 쪽 옆면의 윗모서리 가운데
                at = inv * new Vector3(0, EdgeAt.y, EdgeAt.z); // 높이·앞뒤는 화면 좌표로
                at.x = -side * (EdgeAt.x + rig.PalmGap); // 손바닥에서 띄우는 거리
                break;
            }
            default: // 손바닥 위 (손가락 뿌리 가까이)
                at = new Vector3(-side * (0.012f + rig.PalmGap), 0, 0.062f);
                axis = new Vector3(-side, 0, 0);
                second = Vector3.forward;
                break;
        }
        var rot = Quaternion.LookRotation(axis, second) * Quaternion.Inverse(Quaternion.LookRotation(spec.Axis, spec.Second));
        model.SetParent(rig.Wrist, false);
        model.localScale = Vector3.one * spec.Scale;
        model.localRotation = rot;
        model.localPosition = at - rot * (point * spec.Scale);
        if (spec.Hide != null)
            foreach (int i in spec.Hide)
                if (i < model.childCount) model.GetChild(i).gameObject.SetActive(false);
        foreach (var rd in model.GetComponentsInChildren<Renderer>())
            rd.shadowCastingMode = ShadowCastingMode.Off;
    }

    // 경계 상자가 dir 쪽으로 가운데에서 뻗은 길이
    static float Support(Bounds b, Vector3 dir) => Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.y) * b.extents.y + Mathf.Abs(dir.z) * b.extents.z;

    // 아이템 좌표의 경계 상자 (아직 아무 데도 붙이지 않은 원점의 아이템)
    static Bounds LocalBounds(Transform model)
    {
        var b = new Bounds();
        bool first = true;
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // 쥐는 모양마다 손가락 시작 자세와 최대로 굽히는 자세 (손가락마다 벌림, 뿌리, 가운데, 끝)
    static readonly float[] PowerStart = { 22, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, -3, 0, 0, 0, -6, 0, 0, 0 };
    static readonly float[] PowerMax = { 22, 40, 45, 55, 3, 100, 110, 80, 0, 100, 110, 80, -3, 100, 110, 80, -6, 100, 110, 80 };
    // 손바닥: 손가락은 받치듯 살짝 굽히고, 엄지는 아이템 위를 누른다
    static readonly float[] PalmStart = { 8, 0, 0, 0, 5, 0, 0, 0, 0, 0, 0, 0, -4, 0, 0, 0, -9, 0, 0, 0 };
    static readonly float[] PalmMax = { 8, 40, 45, 45, 5, 38, 46, 34, 0, 40, 48, 34, -4, 42, 50, 36, -9, 44, 52, 38 };

    static void ComputeGrip(HandRig rig, Transform model, HeldSpec spec, float[] pose, string id = null)
    {
        var shapes = HandRig.GripShapesOf(model, id); // 구운 실제 겉면이 있으면 그것, 없으면 근사 모양 (HandRig.Surface.cs)
        float[] start = PalmStart, max = PalmMax;
        int mask = 0b11111;
        if (spec.Grip == GripKind.Power) { start = PowerStart; max = PowerMax; }
        else if (spec.Grip == GripKind.Hook) { start = PowerStart; max = PowerMax; }
        else if (spec.Grip == GripKind.Edge) { start = EdgePose(EdgeThumbStart, EdgeFingerStart); max = EdgePose(EdgeThumbMax, EdgeFingerMax); }
        System.Array.Copy(start, pose, HandRig.PoseLength);
        if (spec.ThumbStart != null) System.Array.Copy(spec.ThumbStart, pose, Mathf.Min(4, spec.ThumbStart.Length)); // 엄지를 굽힌 채 시작 (닭다리: 펴면 끝이 먼저 살에 닿아 감지 못한다)
        rig.Wrap(pose, max, shapes, mask, 44, spec.Squeeze); // 쥠 세기: 아이템마다 (HeldSpec.Squeeze, 0이면 예전)
    }

    // ---------- 자세 ----------

    // 오른손 기준 자세 (화면 좌표: 손목 자리, 팔뚝 방향, 손목 꺾임). 왼손은 좌우를 뒤집어 쓴다
    static void BasePose(HoldPose pose, out Vector3 wrist, out Quaternion rot, out Quaternion bend)
    {
        bend = Quaternion.identity;
        switch (pose)
        {
            case HoldPose.Upright:
                // 손잡이를 세우고 끝을 살짝 어깨 뒤로 젖힌다 (팔뚝은 오른쪽 아래에서 앞으로)
                wrist = new Vector3(0.21f, -0.165f, 0.4f);
                rot = Aim(new Vector3(0.2f, 0.85f, -0.35f), new Vector3(-0.3f, 0.3f, 0.9f));
                break;
            case HoldPose.Hold:
                // 똑바로 세워 든다 (팔뚝은 오른쪽 아래에서 앞으로)
                wrist = new Vector3(0.2f, -0.185f, 0.4f);
                rot = Aim(new Vector3(0.02f, 1f, 0.08f), new Vector3(-0.3f, 0.3f, 0.9f));
                break;
            case HoldPose.Club:
                // 닭다리: 뼈 자루를 주먹에 감아쥐고 살이 위·조금 앞·바깥으로. 팔뚝을 Hold보다 옆으로 눕혀 손바닥이 나를 보니 손가락이 뼈 앞을 감싼다
                wrist = ClubWrist;
                rot = Aim(ClubGrip, ClubForearm);
                break;
            case HoldPose.Forward:
                // 손잡이 축이 화면 가운데(앞)를 겨눈다. 팔뚝은 아래에서 올라온다
                wrist = new Vector3(0.2f, -0.17f, 0.42f);
                rot = Aim(new Vector3(-0.03f, 0.04f, 1f), new Vector3(-0.45f, 0.85f, 0.2f));
                break;
            case HoldPose.Knife:
                // 단검: 손잡이를 주먹으로 쥐어 위·앞으로 세우고 칼날이 그 위로 뻗는다. 손가락은 앞을 보니 손등이 화면에 보인다
                wrist = KnifeWrist;
                rot = Aim(KnifeGrip, KnifeFingers);
                break;
            case HoldPose.Palm:
                // 손바닥을 위로, 조금 내 쪽으로 기울여 내민다
                wrist = new Vector3(0.16f, -0.2f, 0.36f);
                rot = HandRig.Look(new Vector3(-0.3f, 0.2f, 0.93f), new Vector3(0.92f, -0.1f, 0.35f));
                break;
            case HoldPose.Hook:
                // 양동이 들 듯: 가로로 누운 손잡이를 주먹으로 쥐고 앞으로 내밀어, 물건이 주먹 아래로 매달린다
                wrist = new Vector3(0.19f, -0.09f, 0.5f);
                rot = Aim(new Vector3(-1f, 0.05f, 0.25f), new Vector3(-0.25f, 0.4f, 0.88f));
                break;
            case HoldPose.HangLow:
                // 손잡이를 쥐고 오른쪽 아래 옆에 늘어뜨려 든다 (팔꿈치는 화면 밖 아래, 물건은 손 아래로 매달린다. PlayerHands.Grip.cs)
                wrist = HangWrist;
                rot = Aim(HangGrip, HangForearm);
                break;
            case HoldPose.Cradle:
                // 가슴 앞에서 손바닥을 위로 받쳐 안듯이 든다 (팔뚝은 화면 아래를 가로질러 오른쪽 아래로. PlayerHands.Grip.cs)
                wrist = CradleWrist;
                rot = CradleRot();
                break;
            case HoldPose.Side:
                // 옆에서 쥐기: 팔뚝은 오른쪽 아래에서 앞으로, 손바닥은 화면 가운데 쪽을 보고 엄지가 위. 손목을 새끼 쪽으로 꺾어 손가락이 앞·아래로 늘어진다
                wrist = SideWrist;
                rot = HandRig.Look(SideForearm, SideThumb);
                bend = Quaternion.AngleAxis(SideBend, Vector3.right);
                break;
            default: // Ready: 힘을 뺀 빈손 (느슨한 주먹, 손등이 바깥)
                wrist = ReadyWrist;
                rot = HandRig.Look(ReadyFingers, ReadyThumb);
                break;
        }
    }

    // 옆에서 쥐기(GripKind.Edge / HoldPose.Side) 수치 — 플레이 중에 바꿔 보며 맞출 수 있게 밖에 둔다.
    // 자세(화면 좌표): 손목 자리, 팔뚝 방향, 엄지 방향, 손목을 새끼 쪽으로 꺾는 각도(도)
    public static Vector3 SideWrist = new Vector3(0.19f, -0.15f, 0.36f), SideForearm = new Vector3(-0.35f, 0.4f, 0.85f), SideThumb = new Vector3(-0.15f, 0.85f, -0.3f);
    public static float SideBend = 40f;
    // EdgeAt: 물건의 손바닥 쪽 옆면 윗모서리 자리 — x 손바닥에서 띄우는 거리, y 손목 기준 높이(화면), z 손목 기준 앞뒤(화면)
    public static Vector3 EdgeAt = new Vector3(0.006f, -0.01f, 0.03f);
    // 엄지 [벌림, 뿌리, 가운데, 끝]: 윗면에 닿을 때까지 굽힌다. 손가락 넷 [뿌리, 가운데, 끝]: 옆면·밑면에 닿을 때까지 감는다
    public static Vector4 EdgeThumbStart = new Vector4(8, 5, 15, 15), EdgeThumbMax = new Vector4(8, 60, 70, 60);
    public static Vector3 EdgeFingerStart = new Vector3(0, 0, 0), EdgeFingerMax = new Vector3(95, 105, 80);

    static float[] EdgePose(Vector4 thumb, Vector3 finger)
    {
        var p = new float[HandRig.PoseLength];
        System.Array.Copy(PalmStart, p, HandRig.PoseLength);
        p[0] = thumb.x; p[1] = thumb.y; p[2] = thumb.z; p[3] = thumb.w;
        for (int f = 1; f < 5; f++) { p[f * 4 + 1] = finger.x; p[f * 4 + 2] = finger.y; p[f * 4 + 3] = finger.z; }
        return p;
    }

    // 단검 자세 (화면 좌표): 손목 자리, 손잡이 축 방향, 손가락 방향. 플레이 중에 바꿔 보며 맞출 수 있게 밖에 둔다
    public static Vector3 KnifeWrist = new Vector3(0.21f, -0.2f, 0.4f), KnifeGrip = new Vector3(0.05f, 0.9f, 0.45f), KnifeFingers = new Vector3(-0.3f, 0.05f, 0.95f);

    // 닭다리 자세 (화면 좌표): 손목 자리, 뼈 자루(손잡이 축) 방향, 팔뚝 방향. 자루는 위로 서고 끝이 조금 앞(0.25)·바깥(0.15)으로 기운다.
    // 팔뚝은 Hold보다 옆으로 눕혀(x -0.55) 손바닥이 나를 보게 한다: 손가락이 뼈 앞을 감싸 뼈가 주먹을 뚫고 지나가 보인다 (전에는 뼈가 손바닥 앞에 드러나 손가락 끝으로 꼬집어 든 것 같았다)
    public static Vector3 ClubWrist = new Vector3(0.2f, -0.18f, 0.4f), ClubGrip = new Vector3(0.15f, 0.93f, 0.25f), ClubForearm = new Vector3(-0.55f, 0.35f, 0.75f);
    // 구운 고기를 먹을 때 (가로로 눕혀 입 앞으로): 손목 이동(화면 m)과 손 돌림(도). z 94도로 살이 왼쪽을 향해 눕고, x -20도로 살 끝이 조금 멀어지며 들린다
    public static Vector3 MeatEatMove = new Vector3(-0.10f, 0.15f, -0.15f), MeatEatTurn = new Vector3(-20f, 0f, 94f);
    // 뜯을 때 화면 당김 (도: 끄덕·좌우·갸웃). Bite: 살을 입에 넣으며 고개가 살짝 오른쪽·아래로, Tear: 이로 문 채 고개가 왼쪽으로 홱 (왼쪽 귀가 내려가고 턱이 들린다)
    public static Vector3 MeatTugBite = new Vector3(1f, 1.2f, -0.6f), MeatTugTear = new Vector3(-1.2f, -5f, 2.4f);

    // 빈손: 손끝이 화면 가운데 쪽 앞을 보고, 엄지가 위, 손등이 바깥 위로 보인다
    static readonly Vector3 ReadyWrist = new Vector3(0.21f, -0.21f, 0.36f), ReadyFingers = new Vector3(-0.2f, 0.22f, 0.95f), ReadyThumb = new Vector3(-0.3f, 0.92f, -0.1f);

    // 손잡이를 쥔 손을 놓는다: 손 안의 손잡이 축(PowerAxis)이 grip 방향을, 팔뚝이 forearm 방향을 향하게
    static Quaternion Aim(Vector3 grip, Vector3 forearm) =>
        Quaternion.LookRotation(grip, forearm) * Quaternion.Inverse(Quaternion.LookRotation(PowerAxis, Vector3.forward));

    static float Ease(float t) => t * t * (3 - 2 * t);

    // 몸짓의 돌림(화면 좌표) 가운데 팔뚝이 맡는 몫. 나머지는 손목이 꺾여 맡는다 (팔뚝이 크게 돌면 소매가 화면을 가로지른다)
    const float ArmShare = 0.55f;

    void PoseRight(float dt)
    {
        tugTarget = Vector3.zero; // 고기를 뜯는 동안만 UseMove가 채운다 (LateUpdate가 카메라에 얹는다)
        BasePose(heldSpec != null ? heldSpec.Pose : HoldPose.Ready, out var wrist, out var rot, out var bend);
        if (heldSpec != null)
        {
            wrist += heldSpec.Offset;
            rot = Quaternion.Euler(heldSpec.Euler) * rot;
        }
        var h = HingeRot(heldSpec); // 매단 물건: 손잡이 축 둘레로 손과 팔을 돌린다. 손잡이의 화면 자리는 그대로 (PlayerHands.Grip.cs)
        if (h != Quaternion.identity) { var at = HookAt(right, heldSpec); var r2 = rot * h; wrist += rot * at - r2 * at; rot = r2; }
        CarryBase(ref wrist, ref rot, ref bend); // 두 손 들기: 상자 옆면을 누르는 오른손 자세, 내려다볼 때·벽 앞 (PlayerHands.Carry.cs)
        GrabPose(target); // 손가락이 차례로 감긴다 (PlayerHands.Equip.cs)
        float runArm = RunArmRight(); // 빈손으로 달리면 어깨 진자로 젓고 주먹을 쥔다 (PlayerHands.Run.cs)
        if (heldSpec == null && run > 0) HandRig.Blend(target, HandRig.Open, 0.85f * run * (1f - runArm), target); // 예전: 빈손으로 달리면 손을 편다
        RunFist(target, runArm, 1);
        var turn = Quaternion.identity;
        if (moveT < 1f) ApplyMove(ref wrist, ref turn);

        // 달리기: 양팔을 엇갈려 앞뒤로 젓는다 (빈손이면 크게, 물건을 들었으면 작게). 바꿔 들 때는 화면 아래로 내린다
        float l = SwapLegacy(); // 예전 길의 몫 (두 손 들기만). 나머지는 아래 SwapPose
        float pr = pump * (heldSpec == null ? 1f : Carrying ? 0.45f * CarryPump : 0.45f) * (1f - 0.7f * meleeEnv); // 휘두르는 동안은 달리기 팔 젓기를 줄인다. 두 손으로 든 상자는 더 작게
        wrist += new Vector3(-0.02f * pr - 0.025f * run, -0.04f * run + 0.085f * pr, 0.13f * pr - 0.02f * run) + new Vector3(0.03f, -0.2f, -0.08f) * l;
        rot = Quaternion.Euler((Carrying ? CarryRunTilt : 16f) * run + 45 * l - 28f * pr, -5f * pr, 9f * pr) * rot;
        SwapPose(ref wrist, ref rot); // 바꿔 드는 길: 쥐는 자세마다 다르다 (PlayerHands.Equip.cs)
        BlendRunArm(1, runArm, ref wrist, ref rot, ref bend); // 빈손 달리기: 방공호 출발 연출과 같은 어깨 진자 (PlayerHands.Run.cs)
        float wr = Ease(wallR); // 벽이 가까우면 아래·몸 쪽으로 내리고 앞으로 숙인다
        wrist += WallPull * wr;
        rot = Quaternion.Euler(WallTilt * wr, 0f, 0f) * rot;
        // 손은 turn만큼 돌고, 팔뚝은 그 일부만 돈다
        // (주먹·방망이·단검은 팔뚝이 손목 이동을 따라간다: MeleeForearm)
        if (!MeleeForearm(rot, turn, bend, out var forearm, out var wristBend))
        {
            forearm = Quaternion.Slerp(Quaternion.identity, turn, ArmShare) * rot;
            wristBend = Quaternion.Inverse(forearm) * turn * rot * bend;
        }
        // 연출로 손을 붙이면 든 물건은 잠시 감춘다 (연출이 직접 들게 한 물건은 그대로 보인다)
        bool showHeld = lockWeight <= 0.3f || (scriptItem != null && heldId == scriptItem);
        if (heldModel != null && heldModel.activeSelf != showHeld) heldModel.SetActive(showHeld);
        if (lockWeight > 0)
        {
            // 연출: 손목을 바깥 세계의 한 점에 붙인다 (카메라 기준 좌표로 바꿔서). 손은 시킨 방향을 보고,
            // 팔뚝은 어깨에서 굽힌 팔꿈치(코사인 법칙, 팔꿈치는 바깥 아래)를 거쳐 손목으로 온다. 손목은 사람만큼만 꺾인다
            var local = handsRoot.InverseTransformPoint(lockWrist);
            var localRot = Quaternion.Inverse(handsRoot.rotation) * lockRot;
            var elbow = ElbowFor(ShoulderLocal, local, ShoulderLocal + new Vector3(0.35f, -0.6f, 0.1f));
            var foreRot = Quaternion.LookRotation(local - elbow, localRot * Vector3.up);
            var bendRot = Quaternion.Inverse(foreRot) * localRot;
            float bendAngle = Quaternion.Angle(Quaternion.identity, bendRot);
            if (bendAngle > MaxWristBend) bendRot = Quaternion.Slerp(Quaternion.identity, bendRot, MaxWristBend / bendAngle);
            wrist = Vector3.Lerp(wrist, local, lockWeight);
            forearm = Quaternion.Slerp(forearm, foreRot, lockWeight);
            wristBend = Quaternion.Slerp(wristBend, bendRot, lockWeight);
            if (lockFingers != null) HandRig.Blend(target, lockFingers, lockWeight, target);
        }
        PlaceArm(right, ref springR, wrist, forearm, wristBend, dt, Mathf.Max(lockWeight, runArm)); // 완충 + 어깨 기준 팔뚝 (PlayerHands.Arm.cs). 달리는 팔은 발소리 박자에 늦지 않게 완충 없이

        float k = 1 - Mathf.Exp(-dt * 28);
        for (int i = 0; i < HandRig.PoseLength; i++) fingers[i] = Mathf.Lerp(fingers[i], target[i], k);
        right.Apply(fingers);
    }

    // 연출용: 오른손 손목을 월드의 wrist에 두고 손이 rot(월드: +z 손가락, +y 엄지)을 향하게 한다. fingers: 손가락 자세(없으면 지금 것). weight 0이면 풀린다
    public void LockRight(Vector3 wrist, Quaternion rot, float weight, float[] fingers = null)
    {
        lockWrist = wrist;
        lockRot = rot;
        lockWeight = Mathf.Clamp01(weight);
        lockFingers = fingers;
    }

    public Transform RightWrist => right != null ? right.Wrist : null;

    // 연출: 오른손에 id를 들게 한다 (null이면 풀려 단축칸 물건으로 돌아간다). 다 바꿔 들어 손이 올라오면 ScriptItemReady
    public void HoldForScript(string id)
    {
        scriptItem = id;
        if (id == null) return;
        // 연출이 손을 쓰면 쓰는 몸짓(마시기·먹기·붕대)은 그만둔다: 연료통으로 마시는 몸짓이 이어지지 않게, 끝나면 단축칸 물건으로 돌아가게.
        // 아직 시작하지 못한 사용은 첫 소리만 바로 낸다 (이미 먹은 아이템이 소리 없이 끝나지 않게)
        if (useQueued && useItem != null) EffectAudio.PlayUseNow(useItem, queuedKind);
        useQueued = false;
        useItem = null;
        if (move == Move.Use) { CutUse(); moveT = 1f; }
    }
    public bool ScriptItemReady => scriptItem != null && heldId == scriptItem && heldModel != null && lower <= 0.02f;
    // 손이 지금 눈에 띄게 움직이는가: 쓸 아이템을 기다리거나, 몸짓(쓰기·라이터 켜기·버리기·휘두르기)을 하거나,
    // 오른손을 바꿔 들며 내렸다 올리거나, 왼손이 손전등을 꺼내거나 넣는 중. 모두 시간이 지나면 끝난다 (moveT·lower·leftSwap은 0이나 1에 닿는다).
    // 소지품 창은 이 동안 뒤 배경을 매 프레임 찍는다 (UIManager.TickInventory. 12-06 사용자: 물·붕대를 쓰면 뒤가 끊겨 보인다)
    public bool IsGesturing => useQueued || moveT < 1f || (lower > 0.001f && lower < 0.999f) || (leftSwap > 0.001f && leftSwap < 0.999f);
    public Transform HeldModel => heldModel != null ? heldModel.transform : null;

    // 연출용: 왼손 손목을 월드의 wrist에 두고 손이 rot(월드: +z 손가락, +y 엄지)을 향하게 한다. 든 손전등은 잠시 감춘다. weight 0이면 풀린다
    public void LockLeft(Vector3 wrist, Quaternion rot, float weight, float[] fingers = null)
    {
        lockWristL = wrist;
        lockRotL = rot;
        lockWeightL = Mathf.Clamp01(weight);
        lockFingersL = fingers;
    }

    public Transform LeftWrist => left != null ? left.Wrist : null;

    // 연출: 왼손 손목을 바깥 세계의 한 점에 붙인다 (LockRight와 같은 식, 어깨는 화면 왼쪽 아래, 팔꿈치는 바깥 아래)
    void ApplyLeftLock(ref Vector3 wrist, ref Quaternion forearm, ref Quaternion bend)
    {
        if (lockWeightL <= 0) return;
        BlendLeftLock(ref wrist, ref forearm, ref bend, handsRoot.InverseTransformPoint(lockWristL), Quaternion.Inverse(handsRoot.rotation) * lockRotL, lockWeightL);
    }

    // 왼손 손목을 화면 좌표 local에 두고 손이 localRot을 향하게 weight만큼 섞는다 (팔꿈치는 바깥 아래, 손목은 사람만큼만 꺾인다)
    void BlendLeftLock(ref Vector3 wrist, ref Quaternion forearm, ref Quaternion bend, Vector3 local, Quaternion localRot, float weight)
    {
        var shoulder = new Vector3(-ShoulderLocal.x, ShoulderLocal.y, ShoulderLocal.z);
        var elbow = ElbowFor(shoulder, local, shoulder + new Vector3(-0.35f, -0.6f, 0.1f));
        var foreRot = Quaternion.LookRotation(local - elbow, localRot * Vector3.up);
        var bendRot = Quaternion.Inverse(foreRot) * localRot;
        float bendAngle = Quaternion.Angle(Quaternion.identity, bendRot);
        if (bendAngle > MaxWristBend) bendRot = Quaternion.Slerp(Quaternion.identity, bendRot, MaxWristBend / bendAngle);
        wrist = Vector3.Lerp(wrist, local, weight);
        forearm = Quaternion.Slerp(forearm, foreRot, weight);
        bend = Quaternion.Slerp(bend, bendRot, weight);
    }

    // 연출용: 든 물건을 내려놓는다(true) / 다시 든다(false). 손이 화면 아래로 내려갔다가 빈손으로 올라온다
    public void SetStowed(bool on)
    {
        stowed = on;
        // 내려놓는 동안은 기다리던 사용이 시작되지 못한다(want = null): 이미 먹은 아이템이 소리 없이 끝나지 않게 첫 소리만 바로 내고 비운다 (HoldForScript와 같다).
        // 이미 시작한 쓰는 몸짓은 그대로 끝낸다 (남은 소리도 나고, 몸짓이 끝나면 useItem이 비워진다)
        if (!on || !useQueued) return;
        if (useItem != null) EffectAudio.PlayUseNow(useItem, queuedKind);
        useQueued = false;
        useItem = null;
    }

    // 두 마디 팔의 팔꿈치 자리 (코사인 법칙): 어깨에서 위팔 0.3m, 손목까지 아래팔 길이. pole: 팔꿈치가 향할 쪽
    static Vector3 ElbowFor(Vector3 shoulder, Vector3 wrist, Vector3 pole)
    {
        const float a = 0.30f, b = HandRig.ForearmLength;
        var to = wrist - shoulder;
        float d = Mathf.Clamp(to.magnitude, 0.05f, a + b - 0.002f);
        var u = to.normalized;
        var v = Vector3.ProjectOnPlane(pole - shoulder, u);
        if (v.sqrMagnitude < 1e-6f) v = Vector3.ProjectOnPlane(Vector3.down, u);
        v.Normalize();
        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1f, 1f);
        return shoulder + a * (cos * u + Mathf.Sqrt(1 - cos * cos) * v);
    }

    // 3인칭 연출 동안 손을 감춘다 (씬이 바뀌면 새 손이 생기므로 되돌릴 필요는 없다)
    public void SetHidden(bool value) => hidden = value;
    public bool IsHidden => hidden; // 그림자 몸(PlayerShadowBody)도 3인칭 장면에서는 감춘다
    public HandRig Right => right;

    // 몸짓을 기본 자세 위에 얹는다 (손목을 화면 좌표로 옮기고, 손을 turn만큼 돌린다)
    void ApplyMove(ref Vector3 wrist, ref Quaternion turn)
    {
        if (melee != null) { ApplyMelee(ref wrist, ref turn); return; } // 주먹·방망이·단검 (PlayerHands.Melee.cs)
        float t = moveT;
        float p = Mathf.Sin(t * Mathf.PI);
        // 빨리 나갔다가 천천히 돌아오는 곡선
        float thrust = t < 0.3f ? Ease(t / 0.3f) : 1 - Ease((t - 0.3f) / 0.7f);
        Vector3 d = Vector3.zero, e = Vector3.zero;
        switch (move)
        {
            case Move.Stab:
                if (Carrying) { d = CarryShove * thrust * (1f - 0.6f * boxDown); e = CarryShoveTurn * thrust; break; } // 두 손으로 든 상자: 두 손으로 밀치기 (좌우 같게 앞뒤로만. 내려다볼 때는 팔이 덜 뻗게)
                d = new Vector3(-0.06f, 0.04f, 0.22f) * thrust;
                e = new Vector3(-6, -8, 0) * thrust;
                break;
            case Move.Toss:
                // 손을 앞·아래로 휙 내리며 손가락을 편다 (아이템은 PickupItem.Throw가 날린다)
                d = new Vector3(-0.02f, -0.06f, 0.14f) * thrust;
                e = new Vector3(38f, 0, 0) * thrust;
                HandRig.Blend(target, HandRig.Open, Mathf.Clamp01((t - 0.2f) * 3f), target);
                break;
            case Move.Shoot:
            {
                // 고무줄을 놓는 순간 손이 앞으로 튕겼다가 돌아온다
                float k = p * (1 - t);
                d = new Vector3(0, 0.02f, 0.06f) * k;
                e = new Vector3(-12 * k, 0, 0);
                break;
            }
            case Move.Flick:
                // 엄지로 라이터 휠을 긁어 내린다
                target[1] += 30 * p;
                target[2] += 40 * p;
                target[3] += 45 * p;
                e = new Vector3(0, 0, 5 * p);
                break;
            case Move.Use:
                UseMove(t, ref d, ref e);
                break;
        }
        wrist += d;
        turn = Quaternion.Euler(e);
    }

    // 쓰는 몸짓: 입·팔목 쪽으로 가져가서(r) 아이템마다 다른 동작을 하고 돌아온다
    void UseMove(float t, ref Vector3 d, ref Vector3 e)
    {
        if (UseKeyed(t, ref d, ref e)) return; // 박자에 맞춘 새 몸짓 (PlayerHands.Use.cs). 구운 고기는 아래 예전 몸짓
        float r = t < 0.25f ? Ease(t / 0.25f) : t > 0.8f ? 1 - Ease((t - 0.8f) / 0.2f) : 1f;
        float hold = Mathf.Clamp01((t - 0.25f) / 0.55f);
        float during = hold > 0 && hold < 1 ? 1f : 0f;
        switch (useKind)
        {
            case UseGesture.Drink:
            {
                // 병을 입에 대고 뒤로 기울여 꿀꺽꿀꺽
                float gulp = Mathf.Sin(hold * Mathf.PI * 6) * 4 * during;
                d = new Vector3(-0.11f, 0.13f, -0.15f) * r;
                e = new Vector3(-75 * r + gulp, 0, 15 * r);
                break;
            }
            case UseGesture.Eat:
            {
                // 입으로 가져가 세 번 베어 문다
                float bite = Mathf.Abs(Mathf.Sin(hold * Mathf.PI * 3)) * during;
                d = new Vector3(-0.11f, 0.1f, -0.14f) * r + new Vector3(0, 0.012f, 0.015f) * bite;
                e = new Vector3(-40 * r - 8 * bite, 0, 15 * r);
                break;
            }
            case UseGesture.EatMeat:
            {
                // 구운 고기: 가로로 눕혀(살이 왼쪽, 뼈를 쥔 주먹이 오른쪽) 입 앞으로 가져가 세 번 뜯어 먹는다 (0~0.22 들어 올리기, 0.84~1 내리기).
                // 박자마다 살을 입에 밀어 넣고(bite), 이로 문 채 주먹을 오른쪽 아래로 잡아채며 고기를 비튼다(tear). 고개(화면)는 그 반대로 왼쪽으로 홱 당겨진다
                float m = t < 0.22f ? Ease(t / 0.22f) : t > 0.84f ? 1 - Ease((t - 0.84f) / 0.16f) : 1f;
                MeatBites(t, out float bite, out float tear);
                d = (MeatEatMove + new Vector3(-0.012f, 0.008f, -0.022f) * bite + new Vector3(0.045f, -0.014f, 0.012f) * tear) * m;
                e = (MeatEatTurn + new Vector3(0, 0, -9f) * tear) * m;
                tugTarget = (MeatTugBite * bite + MeatTugTear * tear) * m;
                break;
            }
            case UseGesture.Bandage:
            {
                // 들어 올린 왼쪽 팔뚝 둘레를 오른손이 세 바퀴 둘둘 감는다 (팔뚝을 가로지르는 원 궤도)
                float a = hold * Mathf.PI * 6;
                d = new Vector3(-0.3f, 0.07f, -0.03f) * r + new Vector3(0, Mathf.Cos(a) * 0.05f, Mathf.Sin(a) * 0.045f) * during;
                e = new Vector3(-12 * r + Mathf.Cos(a) * 15 * during, 0, 28 * r + Mathf.Sin(a) * 22 * during);
                break;
            }
            case UseGesture.Medkit:
            {
                // 구급상자를 들어 올려 흔들어 연다
                float shake = Mathf.Sin(hold * Mathf.PI * 8) * during;
                d = new Vector3(-0.09f, 0.08f, -0.06f) * r + new Vector3(0, 0.006f, 0) * shake;
                e = new Vector3(-25 * r, 0, 6 * shake);
                break;
            }
            default:
                d = new Vector3(-0.12f, 0.1f, -0.12f) * r;
                e = new Vector3(-35 * r, -20 * r, 0);
                break;
        }
    }

    // 고기 뜯기 박자 (EffectAudio.MeatBiteAt, 소리와 같은 박자). 초로 재서 몸짓 길이를 바꿔도 홱 하는 빠르기는 같다.
    // bite: 박자 0.12초 전부터 살을 입에 밀어 넣어 박자에 꽉 물고 0.08초 동안 푼다. tear: 박자에 잡아채기 시작해 0.06초에 가장 세고 천천히 잦아든다 (x·e^(1−x))
    static void MeatBites(float t, out float bite, out float tear)
    {
        bite = tear = 0f;
        foreach (float at in EffectAudio.MeatBiteAt)
        {
            float s = (t - at) * MeatEatSeconds;
            if (s < -0.12f) continue;
            bite += s < 0f ? Ease((s + 0.12f) / 0.12f) : s < 0.08f ? 1f - Ease(s / 0.08f) : 0f;
            if (s > 0f)
            {
                float x = s / 0.06f;
                tear += x * Mathf.Exp(1f - x);
            }
        }
    }

    // 손잡이를 쥔 손을 놓는다: 손잡이(PowerAxis)가 grip 쪽을, 팔꿈치가 elbowSide 쪽을 향하고,
    // 손목은 새끼손가락 쪽으로 deviation도만큼 꺾인다 (음수면 엄지 쪽으로).
    // forearm = 팔뚝 방향, bend = 팔뚝에 대한 손 방향 (HandRig.Place에 그대로 넘긴다)
    static void GripAlong(Vector3 grip, Vector3 elbowSide, float deviation, out Quaternion forearm, out Quaternion bend)
    {
        float r = deviation * Mathf.Deg2Rad;
        var toElbow = new Vector3(0, -Mathf.Sin(r), -Mathf.Cos(r)); // 손 좌표에서 팔꿈치 쪽
        var hand = Quaternion.LookRotation(grip, elbowSide) * Quaternion.Inverse(Quaternion.LookRotation(PowerAxis, toElbow));
        bend = Quaternion.AngleAxis(deviation, Vector3.right);
        forearm = hand * Quaternion.Inverse(bend);
    }

    // 왼손 손전등 자세 (화면 좌표): 손등이 위로 오게 위에서 감아쥐고(오버핸드), 렌즈는 새끼손가락 쪽으로 나와 앞을 비춘다.
    // 팔뚝은 화면 왼쪽에서 들어오고 손목은 엄지 쪽으로 조금 꺾는다. 끄면 왼쪽 아래로 내려 바닥 쪽을 향한다
    static readonly Vector3 LeftOnWrist = new Vector3(-0.18f, -0.17f, 0.4f), LeftOnAim = new Vector3(0.12f, 0.06f, 1f), LeftOnElbow = new Vector3(-0.9f, -0.35f, -0.25f);
    static readonly Vector3 LeftOffWrist = new Vector3(-0.25f, -0.36f, 0.3f), LeftOffAim = new Vector3(0.05f, -0.75f, 0.65f), LeftOffElbow = new Vector3(-0.8f, -0.2f, -0.5f);
    const float LeftDeviation = -22f;

    // 왼손: 손전등을 꺼내면(IsOut) 화면 아래에서 들고 올라오고, 넣으면 내려가며 사라진다 (오른손의 바꿔 들기와 같은 식).
    // 꺼낸 채 켜면 들어 올려 앞을 비추고, 끄면 내린다. 켜고 끌 때 엄지로 버튼을 딸깍 누른다. 넣어 두면 빈손이 되어 달릴 때 오른손과 엇갈려 젓는다
    void PoseLeft(float dt, bool hasLight, bool on, float wrap)
    {
        if (hasLight != leftHolds)
        {
            if (!left.Elbow.gameObject.activeSelf) leftSwap = 1f; // 보이지 않던 손은 내릴 것도 없다
            leftSwap = Mathf.MoveTowards(leftSwap, 1f, dt / LeftDown(hasLight)); // 빈손이 손전등을 가지러 갈 때는 빨리 (예전 0.16)
            if (leftSwap >= 1f)
            {
                leftHolds = hasLight;
                if (leftModel != null) leftModel.SetActive(hasLight);
                lowerLeft = on ? 0.6f : 1f; // 꺼낼 때는 반쯤 내린 자세에서 올라오며 겨눈다
                wasOn = on;
                clickT = 1f;
            }
        }
        else leftSwap = Mathf.MoveTowards(leftSwap, 0f, dt / 0.26f);
        LeftClick(dt, hasLight); // 손이 올라온 뒤 딸깍, 엄지는 불이 바뀌기 직전에 누른다 (PlayerHands.Equip.cs)
        float swap = Ease(leftSwap);
        if (CarryLeft(dt, ref swap)) return; // 두 손 들기: 왼손을 상자 왼쪽 옆면에 (PlayerHands.Carry.cs)
        // 연출로 왼손을 붙이면 손전등은 잠시 감춘다. 두 손 내리찍기 동안은 주머니에 꽂아 감추고 불빛은 가슴에서 비춘다
        float smashGrip = SmashGrip();
        bool pocketed = leftHolds && Mathf.Max(SmashDip(), UseHideStep(dt)) > 0.7f; // 손이 화면 아래로 내려가 있는 동안 (내리찍기·쓰기 거들기, PlayerHands.Use.cs)
        bool hideLeft = lockWeightL > 0.3f || pocketed;
        if (leftModel != null && leftHolds && leftModel.activeSelf == hideLeft) leftModel.SetActive(!hideLeft);
        if (!CarryLampOwned) PocketLight(pocketed); // 두 손 상자를 들거나 바꿔 드는 동안은 불빛 자리를 PlayerHands.Carry.cs가 맡는다

        bool show = leftHolds || leftSwap < 1f || wrap > 0.001f || run > 0.01f || lockWeightL > 0f || smashGrip > 0f || UseGrip() > 0f;
        if (left.Elbow.gameObject.activeSelf != show) left.Elbow.gameObject.SetActive(show);
        if (!show) { springL.Valid = false; return; } // 다시 보일 때는 완충 없이 제자리에서 시작한다
        if (!leftHolds)
        {
            PoseLeftEmpty(dt, wrap, swap);
            return;
        }
        if (on != wasOn)
        {
            wasOn = on;
            if (ThumbFree) clickT = 0;
        }
        // 켠 채 달리면 불빛이 앞을 비추도록 조금만 내리고(화면 안에 남게), 끄면 내린다
        lowerLeft = Mathf.MoveTowards(lowerLeft, on ? run * 0.18f : 1f, dt * 4);
        clickT = Mathf.Min(1f, clickT + dt / 0.22f);

        float l = Ease(lowerLeft);
        float c = clickT < 1f ? Mathf.Sin(clickT * Mathf.PI) : 0;
        var wrist = Vector3.Lerp(LeftOnWrist, LeftOffWrist, l) + new Vector3(0, -0.006f, 0) * c;
        // 꺼진 손전등을 든 채 달리면 손을 화면 안으로 올려 함께 젓는다
        float carry = run * (on ? 0f : 1f);
        wrist = Vector3.Lerp(wrist, new Vector3(-0.2f, -0.2f, 0.37f), carry);
        // 손잡이 축(엄지 쪽)은 렌즈 반대쪽을 향한다
        GripAlong(-Vector3.Slerp(LeftOnAim.normalized, Vector3.Slerp(LeftOffAim.normalized, new Vector3(0.1f, -0.35f, 0.93f), carry).normalized, l), Vector3.Slerp(LeftOnElbow.normalized, LeftOffElbow.normalized, l), LeftDeviation, out var forearm, out var bend);
        // 달리기: 오른팔과 엇갈려 젓는다. 손전등을 켰으면 불빛이 흔들리지 않게 조금만
        float pl = -pump * (on ? 0.35f : 1f);
        wrist += new Vector3(0.02f * pl + 0.025f * run, -0.04f * run * (on ? 0.4f : 1f) + 0.085f * pl, 0.13f * pl - 0.02f * run);
        forearm = Quaternion.Euler(16f * run * (on ? 0.4f : 1f) - 28f * pl, 5f * pl, -9f * pl) * forearm;
        // 꺼내거나 넣는 중: 화면 왼쪽 아래로 내린다
        LeftSwap(swap, ref wrist, ref forearm);
        // 붕대를 감을 때: 왼팔을 화면 가운데 아래에 가로로 들고 손을 편다 (팔꿈치는 왼쪽 아래)
        float k = Ease(wrap);
        if (k > 0)
        {
            wrist = Vector3.Lerp(wrist, BandageWrist, k);
            forearm = Quaternion.Slerp(forearm, BandageHand, k);
            bend = Quaternion.Slerp(bend, Quaternion.identity, k);
        }
        // 벽이 가까우면 손을 거둔다 (불빛 방향은 그대로). 켠 손전등은 아래로 내리면 불빛이 화면 밑으로 빠져 벽을 못 비추므로 몸 쪽으로만 당긴다
        wrist += Vector3.Lerp(WallPullLight, new Vector3(-WallPull.x, WallPull.y, WallPull.z), l) * Ease(wallL);
        MeleeLeft(ref wrist, ref forearm, true, on); // 휘두르는 동안 몸통이 돌아 왼팔도 함께 돈다
        SmashLeft(ref wrist, ref forearm, ref bend, true); // 두 손 내리찍기: 손전등을 주머니에 꽂고 손잡이를 쥔다
        UseLeft(ref wrist, ref forearm, ref bend, true); // 쓰기 거들기: 뚜껑·고리·상자 뚜껑 (PlayerHands.Use.cs)
        ApplyLeftLock(ref wrist, ref forearm, ref bend);
        PlaceArm(left, ref springL, wrist, forearm, bend, dt, Mathf.Max(Mathf.Max(lockWeightL, smashGrip), UseGrip()));

        LeftFingersKeep();
        System.Array.Copy(leftGrip, leftFingers, HandRig.PoseLength);
        leftFingers[2] += 25 * c;
        leftFingers[3] += 30 * c;
        if (k > 0) HandRig.Blend(leftFingers, HandRig.Open, k, leftFingers);
        if (lockWeightL > 0 && lockFingersL != null) HandRig.Blend(leftFingers, lockFingersL, lockWeightL, leftFingers);
        if (smashGrip > 0f) HandRig.Blend(leftFingers, gripPose, smashGrip, leftFingers); // 방망이 손잡이를 감아쥔다 (오른손 쥔 모양, 두 손은 거울)
        UseLeftFingers(leftFingers);
        LeftFingersApply(dt);
    }

    // 손전등을 넣어 둔 왼손: 힘을 뺀 빈손(오른손 빈손의 거울). 달리면 오른손과 엇갈려 젓고 손을 편다. 붕대를 감을 때는 팔을 든다.
    // swap: 꺼내거나 넣으며 화면 아래로 내린 정도
    void PoseLeftEmpty(float dt, float wrap, float swap)
    {
        var wrist = new Vector3(-ReadyWrist.x, ReadyWrist.y, ReadyWrist.z);
        var forearm = HandRig.Look(new Vector3(-ReadyFingers.x, ReadyFingers.y, ReadyFingers.z), new Vector3(-ReadyThumb.x, ReadyThumb.y, ReadyThumb.z));
        float pl = -pump;
        wrist += new Vector3(0.02f * pl + 0.025f * run, -0.04f * run + 0.085f * pl, 0.13f * pl - 0.02f * run);
        forearm = Quaternion.Euler(16f * run - 28f * pl, 5f * pl, -9f * pl) * forearm;
        LeftSwap(swap, ref wrist, ref forearm);
        float k = Ease(wrap);
        if (k > 0)
        {
            wrist = Vector3.Lerp(wrist, BandageWrist, k);
            forearm = Quaternion.Slerp(forearm, BandageHand, k);
        }
        var bend = Quaternion.identity;
        float runArm = RunArmLeft(swap, wrap); // 빈손 달리기: 방공호 출발 연출과 같은 어깨 진자, 오른팔과 엇갈린다 (PlayerHands.Run.cs)
        BlendRunArm(-1, runArm, ref wrist, ref forearm, ref bend);
        wrist += new Vector3(-WallPull.x, WallPull.y, WallPull.z) * Ease(wallL); // 벽이 가까우면 아래·몸 쪽으로 내린다
        MeleeLeft(ref wrist, ref forearm, false, false);
        SmashLeft(ref wrist, ref forearm, ref bend, false);
        UseLeft(ref wrist, ref forearm, ref bend, false);
        ApplyLeftLock(ref wrist, ref forearm, ref bend);
        PlaceArm(left, ref springL, wrist, forearm, bend, dt, Mathf.Max(Mathf.Max(Mathf.Max(lockWeightL, SmashGrip()), UseGrip()), runArm));
        LeftFingersKeep();
        HandRig.Blend(HandRig.Relaxed, HandRig.Open, Mathf.Max(0.85f * run * (1f - runArm), k), leftFingers);
        RunFist(leftFingers, runArm, -1);
        if (lockWeightL > 0 && lockFingersL != null) HandRig.Blend(leftFingers, lockFingersL, lockWeightL, leftFingers);
        float smashGrip = SmashGrip();
        if (smashGrip > 0f) HandRig.Blend(leftFingers, gripPose, smashGrip, leftFingers);
        UseLeftFingers(leftFingers);
        LeftFingersApply(dt);
    }

    GameObject AddLighterFlame(Transform lighter)
    {
        var flame = new GameObject("Flame").transform;
        flame.SetParent(lighter, false);
        flame.localPosition = ItemVisuals.Anchor(lighter, "FlameTip", new Vector3(0.012f, 0.142f, 0)); // Tripo 라이터는 프리팹의 FlameTip (불 구멍 위), 코드 모델은 휠 위 예전 자리
        var outer = RuntimeVisuals.Part(PrimitiveType.Sphere, flame, Vector3.zero, new Vector3(0.022f, 0.05f, 0.022f), Color.white);
        outer.GetComponent<Renderer>().sharedMaterial = ProcTex.Glow(new Color(1f, 0.55f, 0.15f), new Color(3.2f, 1.3f, 0.25f));
        var inner = RuntimeVisuals.Part(PrimitiveType.Sphere, flame, new Vector3(0, -0.006f, 0), new Vector3(0.011f, 0.028f, 0.011f), Color.white);
        inner.GetComponent<Renderer>().sharedMaterial = ProcTex.Glow(new Color(1f, 0.95f, 0.7f), new Color(4f, 3.4f, 1.8f));
        foreach (var r in flame.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        var lg = new GameObject("FlameLight").AddComponent<Light>();
        lg.transform.SetParent(flame, false);
        lg.type = LightType.Point;
        lg.color = new Color(1f, 0.6f, 0.25f);
        lg.range = 2.8f;
        lg.intensity = 0.45f;
        lg.shadows = LightShadows.None;
        var flicker = lg.gameObject.AddComponent<FlickerLight>();
        flicker.baseIntensity = 0.45f;
        flicker.flickerAmount = 0.35f;
        flicker.speed = 14f;
        flame.gameObject.AddComponent<FlameWobble>();
        return flame.gameObject;
    }

    // ---------- 편집기 미리보기 (손 모양을 맞추는 도구에서 쓴다) ----------

    // 카메라 아래에 손을 만들고 id를 든 채 몸짓(move 0 없음, 1 주먹, 2 찌르기, 3 휘두르기, 4 새총, 5 쓰기, 6 라이터)을 t(0~1)만큼 진행한 모습으로 멈춘다
    public void Preview(string id, int moveIndex, float t, bool lightOn)
    {
        if (id == "flashlight") id = null;
        if (id != heldId) SetHeld(id);
        lower = 0;
        grab = 1;
        swapOut = false;
        swapAge = 10f; // 매단 물건의 흔들림이 미리보기에 섞이지 않게
        swapDir = 0f;
        run = 0;
        pump = 0;
        lockWeight = 0;
        stowed = false;
        move = (Move)moveIndex;
        if (move == Move.Use && id != null) useKind = HeldItems.Get(id).Use;
        useCues = null; // 미리보기 그림에서는 소리를 내지 않는다
        useOpens = useKind == UseGesture.Eat && id == "canned_food"; // (PlayerHands.Use.cs)
        moveT = move == Move.None ? 1f : t;
        if (lighterFlame != null) lighterFlame.SetActive(move != Move.Flick || t >= 0.45f);
        lowerLeft = lightOn ? 0 : 1;
        wasOn = lightOn;
        clickT = 1;
        leftHolds = true;
        leftSwap = 0;
        if (leftModel != null) leftModel.SetActive(true);
        handsRoot.localPosition = Vector3.zero;
        handsRoot.localRotation = Quaternion.identity;
        PoseRight(10f);
        PoseLeft(10f, true, lightOn, 0f);
        lowerLeft = lightOn ? 0 : 1;
        PoseLeft(0.0001f, true, lightOn, 0f);
    }
}
