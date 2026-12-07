using UnityEngine;

// 1인칭 이동: 이동키(기본 WASD), 마우스 시점, 달리기(스테미너 소모), 앉기, 점프. 조작키는 설정 → 컨트롤에서 바꾼다 (KeyBindings).
// 소지 무게가 들 수 있는 무게의 80%를 넘으면 100%까지 걸음이 서서히 느려지고 (GameBalance.slowLoadRatio·fullLoadSpeedMultiplier),
// 90%를 넘으면 달리기·점프에 스테미너를 더 쓴다 (GameBalance.heavyLoadRatio). 방공호 안에서는 둘 다 적용하지 않고, 스테미너 자체가 줄지 않는다.
// 발소리와 소음 수치, 카메라 움직임(걸음 흔들림·옆걸음 기울기·달릴 때 시야 넓어짐·점프 착지 출렁임·지친 숨)도 여기서 만든다.
// 침대에서 잘 때는 SetSleep으로 카메라를 침대에 눕힌다
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public static PlayerController Instance { get; private set; }

    public Transform cameraRoot;
    public float mouseSensitivity = 0.08f;
    public float standHeight = 1.8f;
    public float crouchHeight = 1.1f;

    CharacterController cc;
    Camera cam;
    AudioSource stepSource;
    const float FootstepVolume = 0.9f; // 플레이어 발소리 전체 크기 (11-27 피드백: 10% 줄임)
    float pitch, verticalVelocity, shake, extraNoise;
    // 걸음 박자 (2026-12-04 모션 다듬기 2, 사용자 "모션과 소리 싱크를 중요히"): 발소리 하나가 한 박자다. 머리 흔들림·손 흔들림·팔 젓기·다리가 모두 이 값 하나를 본다.
    // 전에는 발소리(걸음 길이마다), 머리 흔들림(2.62 m마다), 손 흔들림(따로 적분), 다리(발소리 쪽으로 조금씩 당김)가 저마다 따로 돌았다
    float stepPhase;   // 지난 발소리에서 다음 발소리까지 (0 ~ 1)
    int stepCount;     // 지금까지 난 발소리 수 (짝수 = 오른발, 홀수 = 왼발)
    float bobWeight, bobAmp = 0.028f, breathPhase;
    float staminaRegenTimer;
    bool exhausted; // 스테미너를 다 쓰면 일정량 찰 때까지 달릴 수 없다
    // 카메라 움직임: 착지 출렁임(스프링), 옆걸음 기울기, 시야 넓어짐, 공중에 있던 시간
    float landDip, landVelocity, strafeTilt, fovBoost, airTime, fallSpeed;
    bool wasGrounded = true;
    // 잠자기: 0 = 서 있음, 1 = 침대에 누움
    float sleepBlend;
    Transform sleepAnchor;
    // 연출(방공호 문 열고 나가기): 카메라를 anchor 자리·방향으로 옮긴다. 손은 그대로 보인다
    float cineBlend;
    Transform cineAnchor;

    public bool IsCrouching { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsGrounded => cc != null && cc.isGrounded;
    public float HorizontalSpeed { get; private set; }
    // 한 걸음 길이(m): 발소리 간격. 손 흔들림·팔 젓기(PlayerHands)가 같은 박자를 쓴다
    public float Stride => IsRunning ? 1.9f : IsCrouching ? 0.9f : 1.45f;
    // 0 ~ GameBalance.staminaMax. 달리면 줄고, 달리기 키를 떼고 있으면 staminaRegenInterval초마다 찬다
    public float Stamina { get; private set; }
    // 0 = 조용함, 0.25 = 앉아서 이동, 1 = 걷기, 2 = 달리기. 좀비가 이 값으로 소리를 듣는다
    public float Noise { get; private set; }
    // 잠든 정도 (손을 감추는 데 쓴다)
    public float SleepBlend => sleepBlend;
    // 1인칭 몸(PlayerShadowBody)이 읽는 값 (12-03): 몸은 카메라를 읽지 않고 이 값들로 자세를 잡아, 눈(EyeLocal)이 몸 머리의 눈 자리에 오게 한다
    public float Pitch => pitch;                          // 위아래 시선 (아래가 +)
    public float LandDip => landDip;                      // 착지 출렁임
    // 모션 다듬기 6 (2026-12-04, 사용자 "모든 모델링 모션이 부자연스럽기 때문에 다듬어야 합니다"): 몸·다리. 끄면 예전 (전후 비교용).
    // 착지: 눈이 0.4~1.4 cm만 가라앉아 보이지 않았다 → 3배 (1인칭 몸은 눈을 따라 내려가 무릎이 굽는다). 앉기·일어서기: 처음부터 가장 빠르다가 느려지던 곡선 → 천천히 시작해 부드럽게 멈춘다.
    // 맞았을 때 고개가 한 프레임에 꺾이던 것은 CameraMotion이, 제자리에서 돌 때 발이 바닥 위에서 돌던 것은 PlayerShadowBody가 고친다
    public static bool BodySolve = true;
    float heightVel;
    // 모션 다듬기 7 (2026-12-06, 사용자 "지금 뛰는거 방공호 나갈때 처럼", "점프하면 몸이 들렸다 내려오는 식으로 좀더 모션 강화"). 끄면 예전 (전후 비교용).
    // 달리기: 방공호 출발 연출(ShelterDeparture.CameraAt)의 달리는 머리를 같은 걸음 박자(StepPhase)로 얹는다 — 디딘 발 쪽으로 갸웃 ±1.8°·고개 돌림 ±0.8°,
    //   발이 닿은 직후 끄덕임 0.9°, 그리고 출발 연출과 같은 헐떡이는 숨소리. 팔(빈손일 때 어깨 진자)은 PlayerHands, 다리(더 높이 들고 앞으로 기울기)는 PlayerShadowBody가 이 값을 본다.
    // 점프: 뛰는 순간 무릎을 굽혔다 펴듯 눈이 가라앉았다 올라오며 고개가 살짝 숙여지고, 내려오는 동안 조금 내려다보며,
    //   착지하면 더 깊이(빨리 달릴수록 더) 가라앉고 고개가 숙여지며 덜컹한다. 손은 PlayerHands가 AirVelocity로 오를 때 처지고 내려올 때 떠오르게 한다.
    //   점프 높이·중력은 그대로다 (사용자가 '덜 뜨게'는 고르지 않았다)
    public static bool RunJumpMotion = true;
    // 갸웃·고개 돌림·끄덕임 (도): ShelterDeparture.CameraAt의 달리기 값(1.8·0.8·0.9)의 절반 (12-06 시험 빌드 피드백 "화면흔들림 좀 줄여야할듯")
    const float RunRoll = 0.9f, RunYaw = 0.4f, RunNod = 0.45f;
    const float LandKick = 0.5f;         // 착지 덜컹(고개가 한쪽으로 튀는 각)의 배율 (같은 피드백으로 절반)
    const float TakeoffKick = 1.0f;      // 뛰는 순간 착지 스프링에 넣는 충격 (예전 0.25: 눈 0.4 cm라 보이지 않았다 → 눈 1.6 cm, 고개 0.5°)
    const float LandBoost = 2f, LandRunBoost = 0.3f; // 착지 충격 배율 (제자리 점프 눈 2.3 → 4.5 cm), 달리다 착지하면 30% 더
    const float LandNod = 12f;           // 착지 스프링 1당 고개 숙임 (도, 예전 4: 제자리 점프 착지 0.25° → 1.5°)
    const float FallLook = 0.25f;        // 내려오는 빠르기 1 m/s당 내려다보는 각 (도, 4 m/s면 1°)
    const float BreathVolume = 0.35f;    // 헐떡이는 숨 크기 (ShelterDeparture와 같다)
    // 헐떡이는 숨은 스테미너가 BreathFrom 아래로 내려가면 들리기 시작해 BreathFull에서 다 커진다 (12-06 시험 빌드 피드백 "스테미너가 30 이하부터 들리게, 서서히").
    // 달리면 초당 10씩 닳으니 30 → 10이 2초. 방공호 안은 스테미너가 닳지 않으니 들리지 않는다
    const float BreathFrom = 30f, BreathFull = 10f;
    float runSway, airLook, breathLevel;
    bool jumping;
    AudioSource breathSource;
    // 점프·낙하 중 위아래 빠르기 (m/s, 위가 +). 땅에 있거나 계단·턱에서 잠깐 뜬 것은 0 (손이 덜컥이지 않게)
    public float AirVelocity { get; private set; }
    public float EyeBaseHeight => cc != null ? cc.height - 0.15f : standHeight - 0.15f; // 흔들림 없는 눈높이 (플레이어 발밑 기준)
    public float StepProgress => stepPhase; // 다음 발소리까지 (0 ~ 1)
    public float StepPhase => stepCount + stepPhase;      // 발소리 박자: 정수가 되는 순간 발소리가 난다 (짝수 오른발, 홀수 왼발)
    public float BobWeight => bobWeight;                  // 걷는 정도 (0 서 있음 ~ 1 걷는 중, 부드럽게 오르내린다)
    public float BreathPhase => breathPhase;              // 숨 박자 (라디안, 지치면 빨라진다)
    public float Tired => 1 - Mathf.Clamp01(Stamina / 30f); // 지친 정도 (0 ~ 1)
    public Vector3 EyeLocal { get; private set; }         // 흔들림(shake)을 뺀 눈 자리 (플레이어 기준)
#if UNITY_EDITOR
    public static Vector2 TestMove;                       // 에디터 시험 도구가 넣는 이동 입력 (빌드에는 없다)
    public static bool TestRun, TestJump;                 // 에디터 시험 도구가 넣는 달리기 키(누르고 있음)·점프 키(한 번 누르면 다음 Update에서 쓰고 지운다). 게임 뷰에 포커스가 없으면 키 입력이 무시되므로
#endif

    // 짐이 무거운가 (들 수 있는 무게의 heavyLoadRatio 이상)
    public bool IsHeavy
    {
        get
        {
            var gm = GameManager.Instance;
            if (gm.InShelter) return false; // 방공호 안에서는 짐 무게로 불이익이 없다
            var s = gm.State;
            float cap = s.CarryCapacity;
            return cap > 0 && s.Carried.Weight >= cap * GameBalance.Data.heavyLoadRatio;
        }
    }

    float StaminaCostMultiplier => IsHeavy ? GameBalance.Data.heavyStaminaMultiplier : 1f;

    // 짐 무게에 따른 이동 속도 배율: slowLoadRatio(80%)까지는 1, 거기서 100%까지 fullLoadSpeedMultiplier로 서서히 줄어든다
    public static float LoadSpeedFor(float weight, float capacity)
    {
        var b = GameBalance.Data;
        if (capacity <= 0) return b.fullLoadSpeedMultiplier;
        float t = Mathf.InverseLerp(b.slowLoadRatio, 1f, weight / capacity);
        return Mathf.Lerp(1f, b.fullLoadSpeedMultiplier, t);
    }

    // 지금 걸음에 쓰는 배율 (짐을 줍거나 버리면 1초쯤에 걸쳐 바뀐다)
    public float LoadSpeed { get; private set; } = 1f;
    bool slowedNotice, loadChecked;

    void UpdateLoadSpeed(float dt)
    {
        var s = GameManager.Instance.State;
        // 방공호 안에서는 짐이 아무리 무거워도 느려지지 않는다 (창고·제작대 사이를 오가며 정리하는 데 불편하지 않게)
        float target = GameManager.Instance.InShelter ? 1f : LoadSpeedFor(s.Carried.Weight, s.CarryCapacity);
        bool slowed = target < 0.999f;
        if (!loadChecked)
        {
            // 장면을 막 열었을 때는 알림 없이 바로 맞춘다
            loadChecked = true;
            LoadSpeed = target;
            slowedNotice = slowed;
            return;
        }
        LoadSpeed = Mathf.MoveTowards(LoadSpeed, target, dt * 0.5f);
        // 짐 때문에 느려지기 시작하면 한 번 알려 준다
        if (slowed && !slowedNotice) GameManager.Instance.UI.ShowMessage("짐이 무거워 걸음이 느려진다.", 2f);
        slowedNotice = slowed;
    }

    // 1인칭 연출 중(연료 붓기 등): 움직임·시선·상호작용·공격·바꿔 들기를 막는다 (창·일시정지는 그대로)
    public bool ScriptBusy;

    public bool InputBlocked
    {
        get
        {
            var gm = GameManager.Instance;
            return gm.UI.IsBlocking || gm.IsGameOver || gm.IsTransitioning || ScriptBusy;
        }
    }

    void Awake()
    {
        Instance = this;
        cc = GetComponent<CharacterController>();
        cam = cameraRoot != null ? cameraRoot.GetComponent<Camera>() : null;
        stepSource = gameObject.AddComponent<AudioSource>();
        AudioCategory.Tag(stepSource, SoundCategory.Effects);
        stepSource.spatialBlend = 0;
        // 달리며 헐떡이는 숨 (모션 다듬기 7). 음량은 Update가 정하고, 종류 음량(효과음)은 AudioCategory가 곱한다
        breathSource = gameObject.AddComponent<AudioSource>();
        AudioCategory.Tag(breathSource, SoundCategory.Effects);
        breathSource.spatialBlend = 0;
        breathSource.loop = true;
        breathSource.playOnAwake = false;
        breathSource.volume = 0f;
        Stamina = GameBalance.Data.staminaMax;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 화면 흔들림 세기 배율 (1 = 예전 세기)
    const float ShakeScale = 0.8f;

    public void Shake(float amount) => shake = Mathf.Max(shake, amount * ShakeScale);

    public void MakeNoise(float level) => extraNoise = Mathf.Max(extraNoise, level);

    // 잠자기 연출: anchor(침대 베개 위, 천장을 보는 방향)로 카메라를 옮긴다. blend 0 = 서 있음, 1 = 누움
    public void SetSleep(Transform anchor, float blend)
    {
        sleepAnchor = anchor;
        sleepBlend = Mathf.Clamp01(blend);
    }

    // 연출용 카메라: anchor(월드 자리·방향)로 옮긴다. blend 0 = 평소, 1 = anchor 그대로
    public void SetCinematic(Transform anchor, float blend)
    {
        cineAnchor = anchor;
        cineBlend = Mathf.Clamp01(blend);
    }

    public float CinematicBlend => cineBlend;

    // 죽음 연출: seconds초에 걸쳐 무릎이 꺾이듯 가라앉으며 옆으로 쓰러진다 (GameManager.DeathRoutine이 부른다)
    float deathBlend = -1f, deathSeconds = 1.7f; // 0 이상이면 쓰러지는 중/쓰러짐

    public bool IsDead => deathBlend >= 0f;

    public void PlayDeath(float seconds)
    {
        if (deathBlend >= 0f) return;
        deathBlend = 0f;
        deathSeconds = Mathf.Max(0.2f, seconds);
    }

    void UpdateStamina(bool runHeld, float dt, GameBalance balance)
    {
        // 방공호 안에서는 스테미너가 줄지 않는다 (창고·제작대 사이를 뛰어다녀도 된다)
        if (IsRunning && !GameManager.Instance.InShelter && !AdminMode.Vitals) // 관리자 빌드: 스테미너가 줄지 않는다 (AdminMode)
        {
            Stamina = Mathf.Max(0, Stamina - balance.staminaRunCostPerSecond * StaminaCostMultiplier * dt);
            if (Stamina <= 0) exhausted = true;
        }
        if (runHeld)
        {
            staminaRegenTimer = 0;
            return;
        }
        staminaRegenTimer += dt * ColdExposure.StaminaRegenMul; // 한파에 체온 0%면 절반 속도로 찬다
        while (staminaRegenTimer >= balance.staminaRegenInterval)
        {
            staminaRegenTimer -= balance.staminaRegenInterval;
            Stamina = Mathf.Min(balance.staminaMax, Stamina + balance.staminaRegenAmount);
        }
        if (exhausted && Stamina >= balance.staminaMinToRun) exhausted = false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        bool blocked = InputBlocked;
        var balance = GameBalance.Data;

        Vector2 move = Vector2.zero;
        bool jump = false;
        if (!blocked)
        {
            if (KeyBindings.Held(GameAction.MoveForward)) move.y += 1;
            if (KeyBindings.Held(GameAction.MoveBack)) move.y -= 1;
            if (KeyBindings.Held(GameAction.MoveRight)) move.x += 1;
            if (KeyBindings.Held(GameAction.MoveLeft)) move.x -= 1;
#if UNITY_EDITOR
            move += TestMove;
#endif
            if (KeyBindings.Pressed(GameAction.Crouch))
            {
                // 머리 위가 막혀 있으면 일어설 수 없다
                if (!IsCrouching) IsCrouching = true;
                else if (!Physics.SphereCast(transform.position + Vector3.up * crouchHeight * 0.5f, cc.radius * 0.9f, Vector3.up, out _, standHeight - crouchHeight * 0.5f, ~0, QueryTriggerInteraction.Ignore))
                    IsCrouching = false;
            }
            jump = KeyBindings.Pressed(GameAction.Jump);
#if UNITY_EDITOR
            jump |= TestJump;
            TestJump = false;
#endif
        }

        if (!blocked && mouse != null)
        {
            Vector2 d = mouse.delta.ReadValue() * mouseSensitivity * GameSettings.Sensitivity;
            if (GameSettings.InvertY) d.y = -d.y;
            transform.Rotate(0, d.x, 0);
            pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
        }

        bool runHeld = !blocked && KeyBindings.Held(GameAction.Run);
#if UNITY_EDITOR
        runHeld |= !blocked && TestRun;
#endif
        IsRunning = runHeld && !IsCrouching && move.y > 0 && !exhausted && Stamina > 0;
        UpdateStamina(runHeld, dt, balance);
        UpdateLoadSpeed(dt);
        float speed = (IsCrouching ? balance.CrouchSpeed : IsRunning ? balance.RunSpeed : balance.WalkSpeed) * LoadSpeed;

        Vector3 dir = transform.right * move.x + transform.forward * move.y;
        if (dir.sqrMagnitude > 1) dir.Normalize();
        bool grounded = cc.isGrounded;
        if (grounded && verticalVelocity < 0) verticalVelocity = -2f;

        // 점프: 땅에 서 있고 앉지 않았을 때. 스테미너를 쓰고, 짐이 무거우면 덜 뛴다
        if (jump && grounded && !IsCrouching)
        {
            float cost = GameManager.Instance.InShelter || AdminMode.Vitals ? 0f : balance.jumpStaminaCost * StaminaCostMultiplier; // 방공호 안에서는 점프도 스테미너를 쓰지 않는다 (관리자 빌드도)
            if (Stamina >= cost)
            {
                Stamina -= cost;
                float height = balance.jumpHeight * (IsHeavy ? 0.75f : 1f);
                verticalVelocity = Mathf.Sqrt(2f * 9.81f * Mathf.Max(0.05f, height));
                // 뛰는 순간의 '훅' 소리는 어색하다는 피드백(11-27)으로 뺐다: 점프는 착지할 때만 소리가 난다 (적이 듣는 소음은 그대로)
                MakeNoise(0.8f);
                landVelocity -= RunJumpMotion ? TakeoffKick : 0.25f; // 몸을 웅크렸다 뛰는 느낌 (눈이 가라앉았다 올라오고 고개가 살짝 숙여진다)
                jumping = true;
            }
            else GameManager.Instance.UI.ShowMessage("숨이 차서 뛸 수 없다.", 1.2f);
        }

        verticalVelocity -= 9.81f * dt;
        cc.Move((dir * speed + Vector3.up * verticalVelocity) * dt);

        // 착지: 공중에 있던 만큼 카메라가 푹 가라앉았다 올라오고 쿵 소리
        grounded = cc.isGrounded;
        if (!grounded)
        {
            airTime += dt;
            fallSpeed = Mathf.Max(fallSpeed, -verticalVelocity);
        }
        else if (!wasGrounded)
        {
            if (airTime > 0.18f)
            {
                float impact = Mathf.Clamp01(fallSpeed / 8f);
                if (RunJumpMotion)
                {
                    // 더 깊이 가라앉고(무릎이 굽는다), 빨리 달리다 내려설수록 더. 고개는 한쪽으로 짧게 덜컹 (CameraMotion이 0.1초쯤에 되돌린다)
                    // HorizontalSpeed는 아직 지난 프레임 값 = 내려서기 직전의 빠르기
                    float runK = Mathf.Clamp01(HorizontalSpeed / Mathf.Max(0.1f, balance.RunSpeed));
                    landVelocity -= (0.6f + impact * 1.6f) * LandBoost * (1f + LandRunBoost * runK);
                    CameraMotion.Roll((Random.value < 0.5f ? -1f : 1f) * LandKick * (0.5f + 0.8f * impact) * (1f + 0.5f * runK));
                }
                else landVelocity -= 0.6f + impact * 1.6f;
                stepSource.pitch = Random.Range(0.85f, 1.05f);
                stepSource.PlayOneShot(ProceduralAudio.PlayerLand(), 0.35f + impact * 0.5f);
                MakeNoise(0.8f + impact);
            }
            airTime = 0;
            fallSpeed = 0;
            jumping = false;
        }
        wasGrounded = grounded;
        // 공중: 점프했거나 0.15초 넘게 떠 있으면 위아래 빠르기를 손(PlayerHands)에 알리고, 내려오는 동안 조금 내려다본다
        AirVelocity = RunJumpMotion && !grounded && (jumping || airTime > 0.15f) ? verticalVelocity : 0f;
        airLook = Mathf.Lerp(airLook, Mathf.Clamp(-AirVelocity, 0f, 6f) * FallLook, 1f - Mathf.Exp(-dt * 6f));

        float targetHeight = IsCrouching ? crouchHeight : standHeight;
        if (BodySolve) cc.height = Mathf.SmoothDamp(cc.height, targetHeight, ref heightVel, 0.09f, Mathf.Infinity, dt); // 약 0.3초, 천천히 시작해 부드럽게 멈춘다
        else cc.height = Mathf.Lerp(cc.height, targetHeight, dt * 10);
        cc.center = new Vector3(0, cc.height / 2, 0);

        // 머리 흔들림과 발소리
        HorizontalSpeed = new Vector3(cc.velocity.x, 0, cc.velocity.z).magnitude;
        bool moving = HorizontalSpeed > 0.3f && grounded;
        // 흔들림 크기: 전에는 2.62 m에 한 번 출렁였고 이제 걸음(1.45 / 1.9 / 0.9 m)마다 출렁이므로, 눈이 움직이는 빠르기가 비슷하게 크기를 줄였다
        float bobAmount = IsCrouching ? 0.016f : IsRunning ? 0.045f : 0.028f;
        if (moving)
        {
            stepPhase += HorizontalSpeed * dt / Stride;
            if (stepPhase >= 1f)
            {
                stepPhase %= 1f;
                stepCount++;
                stepSource.pitch = Random.Range(0.92f, 1.08f);
                // 발밑 바닥에 맞는 실제 녹음 발소리 (Footsteps). 웅덩이를 밟으면 물 발소리 (물결과 물방울은 PuddleFx가 낸다)
                // FootstepVolume: 발소리가 조금 크다는 피드백(11-27)으로 전체를 10% 줄였다
                if (PuddleFx.Step(transform.position, IsCrouching ? 0.35f : IsRunning ? 1f : 0.6f, false, transform.forward))
                    stepSource.PlayOneShot(Footsteps.Clip(Footsteps.Surface.Water), (IsCrouching ? 0.3f : IsRunning ? 0.9f : 0.6f) * FootstepVolume);
                else
                    stepSource.PlayOneShot(Footsteps.Clip(Footsteps.SurfaceUnder(transform.position, transform)), (IsCrouching ? 0.18f : IsRunning ? 0.85f : 0.5f) * FootstepVolume);
            }
        }
        // 멈추면 박자는 그 자리에 두고 흔들림 크기만 0으로 줄인다 (다시 걸으면 이어진다). 걷기·달리기·앉기 사이의 크기도 부드럽게 바뀐다
        bobWeight = Mathf.Lerp(bobWeight, moving ? 1f : 0f, 1f - Mathf.Exp(-dt * 9f));
        bobAmp = Mathf.Lerp(bobAmp, bobAmount, 1f - Mathf.Exp(-dt * 8f));
        // 달리는 정도 (갸웃·고개 돌림·끄덕임의 크기): 걷기·달리기 사이를 부드럽게
        runSway = Mathf.Lerp(runSway, RunJumpMotion && IsRunning ? 1f : 0f, 1f - Mathf.Exp(-dt * 6f));
        // 헐떡이는 숨: 숨이 찬 만큼 (스테미너 30에서 들리기 시작해 10에서 다 커진다). 달리기를 멈춰도 스테미너가 30 위로 찰 때까지 이어지다 잦아든다
        // (다 써서 달릴 수 없을 때가 가장 헐떡인다). 방공호 안(스테미너가 닳지 않는다)·죽음·잠·연출 중에는 내지 않는다. 갑자기 바뀌지 않게 0.5초에 오르고 1초에 내린다
        bool breathOk = RunJumpMotion && !GameManager.Instance.InShelter && !IsDead && sleepBlend <= 0f && cineBlend <= 0f;
        float wantBreath = breathOk ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BreathFrom, BreathFull, Stamina)) : 0f;
        breathLevel = Mathf.MoveTowards(breathLevel, wantBreath, dt / (wantBreath > breathLevel ? 0.5f : 1f));
        float breathVol = BreathVolume * breathLevel;
        if (breathVol > 0.001f)
        {
            if (!breathSource.isPlaying)
            {
                if (breathSource.clip == null) breathSource.clip = ProceduralAudio.RunBreath();
                breathSource.time = Random.Range(0f, Mathf.Max(0f, breathSource.clip.length - 0.05f)); // 늘 같은 숨에서 시작하지 않게
                breathSource.Play();
            }
            breathSource.volume = breathVol;
        }
        else if (breathSource.isPlaying)
        {
            breathSource.Stop();
            breathSource.volume = 0f;
        }

        // 착지 출렁임 스프링
        landVelocity += (-landDip * 120f - landVelocity * 14f) * dt;
        landDip += landVelocity * dt;
        // 옆으로 걸으면 살짝 기운다. 달리면 시야가 넓어진다
        strafeTilt = Mathf.Lerp(strafeTilt, -move.x * (IsRunning ? 2.2f : 1.4f), dt * 6);
        fovBoost = Mathf.Lerp(fovBoost, IsRunning ? 6f : 0f, dt * 5);
        if (cam != null && sleepBlend <= 0) cam.fieldOfView = GameSettings.Fov + fovBoost;
        // 서 있을 땐 숨쉬듯 아주 조금, 지쳤으면 크게 들썩인다
        // (전에는 sin(시간 × 빠르기)라 지친 정도가 바뀌는 동안 숨이 덜컥거렸다: 빠르기를 적분한 박자를 쓴다. 손도 같은 박자로 숨쉰다)
        float tired = Tired;
        breathPhase += dt * (1.6f + tired * 2.4f);
        float breath = Mathf.Sin(breathPhase) * (0.004f + tired * 0.012f);

        shake = Mathf.MoveTowards(shake, 0, dt * 1.5f);
        Vector3 shakeOffset = Random.insideUnitSphere * shake * 0.08f;
        // 눈 자리는 여기 한 곳에서 정한다. 1인칭 몸(PlayerShadowBody)이 이 값에 머리를 맞춘다. 고개를 숙이면 목을 축으로 눈이 조금 내려가고 앞으로 나간다 (BodyFrame)
        // 걸음 흔들림: 발을 디디는 순간(발소리)에 눈이 가장 낮고 걸음 사이에 가장 높다. 좌우는 두 걸음에 한 번 (디딘 발 쪽으로 실린다)
        float bobY = -Mathf.Cos(stepPhase * Mathf.PI * 2f) * bobAmp * bobWeight;
        float bobX = Mathf.Sin(StepPhase * Mathf.PI) * bobAmp * 0.6f * bobWeight;
        EyeLocal = new Vector3(bobX, cc.height - 0.15f + bobY + landDip * (BodySolve ? 0.36f : 0.12f) + breath, 0)
                   + BodyFrame.PivotTravel(pitch);
        cameraRoot.localPosition = EyeLocal + shakeOffset;
        // 달리는 머리 (ShelterDeparture.CameraAt과 같은 식, 정수 StepPhase = 발소리 = 머리가 가장 낮다): 디딘 발 쪽으로 갸웃·고개 돌림, 발이 닿은 직후 끄덕임.
        // 착지 스프링은 고개도 숙이고(LandNod), 내려오는 동안은 조금 내려다본다(airLook)
        float sw = runSway * bobWeight, sideStep = Mathf.Sin(Mathf.PI * StepPhase) * sw;
        float nod = RunNod * sw * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(2f * Mathf.PI * (StepPhase - 0.06f))), 2f);
        float landNod = -landDip * (RunJumpMotion ? LandNod : 4f);
        cameraRoot.localRotation = Quaternion.Euler(pitch + shakeOffset.y * 20 + landNod + nod + airLook, RunYaw * sideStep, shakeOffset.x * 15 + strafeTilt + RunRoll * sideStep);

        // 잠자기: 침대에 누운 시점으로 옮긴다
        if (sleepBlend > 0 && sleepAnchor != null)
        {
            float k = Mathf.SmoothStep(0, 1, sleepBlend);
            cameraRoot.position = Vector3.Lerp(cameraRoot.position, sleepAnchor.position, k);
            cameraRoot.rotation = Quaternion.Slerp(cameraRoot.rotation, sleepAnchor.rotation, k);
        }

        // 연출: 카메라를 정해진 자리로
        if (cineBlend > 0 && cineAnchor != null)
        {
            float k = Mathf.SmoothStep(0, 1, cineBlend);
            cameraRoot.position = Vector3.Lerp(cameraRoot.position, cineAnchor.position, k);
            cameraRoot.rotation = Quaternion.Slerp(cameraRoot.rotation, cineAnchor.rotation, k);
        }

        // 죽음: 점점 빠르게 가라앉으며 옆으로 쓰러진다. 바닥에 닿는 순간 한 번 덜컹
        if (deathBlend >= 0f)
        {
            float before = deathBlend;
            deathBlend = Mathf.Min(1f, deathBlend + Time.unscaledDeltaTime / deathSeconds);
            float k = Mathf.Pow(deathBlend, 1.7f);
            if (before < 1f && deathBlend >= 1f) shake = Mathf.Max(shake, 0.5f);
            cameraRoot.localPosition = Vector3.Lerp(cameraRoot.localPosition, new Vector3(0.12f, 0.28f, 0.1f), k) + shakeOffset * k;
            cameraRoot.localRotation = Quaternion.Slerp(cameraRoot.localRotation, Quaternion.Euler(14f + shakeOffset.y * 20f, 0, 76f + shakeOffset.x * 15f), k);
            if (cam != null) cam.fieldOfView = GameSettings.Fov - 8f * k;
        }

        Noise = !moving ? 0 : IsCrouching ? 0.25f : IsRunning ? 2f : 1f;
        Noise = Mathf.Max(Noise, extraNoise);
        extraNoise = Mathf.MoveTowards(extraNoise, 0, dt * 1.5f);
    }
}
