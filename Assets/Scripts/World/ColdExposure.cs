using UnityEngine;

// 한파 날 체온 (2026-11-30, 날씨·추위 3단계, 수치는 임시): Weather가 한파일 때 날씨 오브젝트에 붙는다.
// 지붕 없는 바깥에 있으면 체온이 줄고, 건물 안(머리 위에 무언가 있으면)에서는 다시 오른다.
// 체온이 0이면 일정 간격으로 체력이 준다. 탐험마다 100에서 시작한다 (방공호는 따뜻하다). HUD 날씨 명판이 체온을 보여 준다
public class ColdExposure : MonoBehaviour
{
    public static ColdExposure Instance { get; private set; }

    // 수치는 GameBalance (2026-12-01 코드 상수에서 옮김, 임시 수치)
    public static float DrainPerSecond => GameBalance.Data.coldDrainPerSecond;     // 바깥: 0.6이면 약 2분 47초면 0
    public static float RecoverPerSecond => GameBalance.Data.coldRecoverPerSecond; // 건물 안
    public static float FreezeInterval => GameBalance.Data.coldFreezeInterval;     // 0일 때: 3초마다 체력 -3 (붉은 밤과 같은 세기)
    public static float FreezeDamage => GameBalance.Data.coldFreezeDamage;

    public float Heat { get; private set; } = 100f;
    // 체온 0%면 스태미나가 이 배율로 느리게 찬다 (임시 수치, 2026-12-01). PlayerController가 읽는다
    public const float FrozenStaminaRegenMul = 0.5f;
    public static float StaminaRegenMul => Instance != null && Instance.Heat <= 0f ? FrozenStaminaRegenMul : 1f;
    public bool Indoors { get; private set; }
    public static float CoatDrainMul => GameBalance.Data.coatColdDrainMultiplier; // 방한 외투를 입으면(외투 칸) 이 배율로 준다 (0.5 = 절반)
    public bool HasCoat { get; private set; }

    // 핫팩 등으로 체온을 올린다
    public void Warm(float amount) => Heat = Mathf.Min(100f, Heat + amount);

    float freezeTimer, roofTimer, shiverTimer;
    bool warnedLow, warnedZero;

    // 몸이 떨리며 이가 딱딱 부딪히는 소리 (Interact/shiver, 2026-12-03. 예전에는 소리 없음). 2D, 녹음이 없으면 소리 없이
    void Shiver(float volume)
    {
        var c = EffectAudio.Interact("shiver");
        if (c != null) ProceduralAudio.Play2D(c, volume, Random.Range(0.96f, 1.04f));
    }

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Update()
    {
        var gm = GameManager.Instance;
        var pc = PlayerController.Instance;
        if (gm == null || pc == null || gm.IsGameOver || gm.IsTransitioning) return;
        float dt = Time.deltaTime;

        roofTimer -= dt;
        if (roofTimer <= 0) { roofTimer = 0.25f; Indoors = HasRoof(pc.transform); }

        if (Indoors) Heat = Mathf.Min(100f, Heat + RecoverPerSecond * dt);
        HasCoat = gm.State.WearsCoat; // 외투 칸에 입었을 때만 (2026-12-06. 전에는 소지품에 있기만 해도)
        if (!Indoors) Heat = Mathf.Max(0f, Heat - DrainPerSecond * (HasCoat ? CoatDrainMul : 1f) * dt);
        if (AdminMode.Vitals) Heat = 100f; // 관리자 빌드: 체온이 줄지 않는다 (AdminMode)

        if (Heat > 60f) { warnedLow = false; warnedZero = false; }
        if (!warnedLow && Heat <= 50f) { warnedLow = true; gm.UI.ShowMessage("몸이 식고 있다. 건물 안으로 들어가 몸을 녹이자.", 4f); Shiver(0.35f); }
        if (Heat <= 0f)
        {
            if (!warnedZero) { warnedZero = true; gm.UI.ShowMessage("몸이 얼어붙는다! 체력이 계속 줄고 숨이 잘 돌아오지 않는다.", 4f); Shiver(0.5f); shiverTimer = 9f; }
            // 얼어붙은 동안에는 9~13초마다 다시 떤다 (경고를 띄운 뒤에만)
            shiverTimer -= dt;
            if (shiverTimer <= 0f) { shiverTimer = Random.Range(9f, 13f); Shiver(0.4f); }
            freezeTimer += dt;
            if (freezeTimer >= FreezeInterval) { freezeTimer = 0; gm.Damage(FreezeDamage, "추위를 끝내 버티지 못했다."); }
        }
        else freezeTimer = 0;
    }

    // 머리 위 25 m 안에 플레이어가 아닌 무언가(지붕·천장·윗층)가 있으면 실내로 본다
    static bool HasRoof(Transform player)
    {
        var from = player.position + Vector3.up * 1.9f;
        foreach (var h in Physics.RaycastAll(from, Vector3.up, 25f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(player)) return true;
        return false;
    }
}
