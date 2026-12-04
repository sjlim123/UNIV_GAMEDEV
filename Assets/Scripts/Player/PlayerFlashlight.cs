using UnityEngine;

// 손전등: 손전등 키(기본 Q)로 왼손에 꺼내 켜고, 다시 누르면 끄며 넣는다 (상호작용 키는 손전등을 건드리지 않는다. 핫바 우클릭도 같은 일을 한다).
// 켜 두면 배터리가 닳고, 다 닳으면 불이 꺼진 채 문구로 알린다. 저절로 갈아 끼우지 않는다: 장전 키(기본 R)를 눌러 여분 배터리로 직접 교체한다
// (SwapBelow% 아래로 떨어졌을 때만 — 멀쩡한 배터리를 실수로 버리지 않게).
// 꺼낸 상태는 GameState.FlashlightOut에 남아 씬을 옮기거나 저장해도 이어진다. 손 모양(꺼내는 동작·드는 자세)은 PlayerHands가 IsOut·IsOn을 읽어 만든다
public class PlayerFlashlight : MonoBehaviour
{
    public static PlayerFlashlight Instance { get; private set; }

    public Light spot;
    public float Dim = 1f; // 연출용 세기 배율 (출발 연출: 50cm 앞 철문을 비추면 하얗게 날아가므로 낮춘다). 씬이 바뀌면 새 플레이어라 되돌릴 필요 없다
    public float baseIntensity = 48f;

    // 배터리가 이만큼(%) 아래로 내려와야 갈아 끼울 수 있다
    public const float SwapBelow = 25f;

    bool on;
    float flickerSeed;

    public bool IsOn => on;

    // 딸깍 박자 (2026-12-04 모션 다듬기 3, 사용자 "모션과 소리 싱크를 중요히"). 전에는 키를 누른 프레임에 소리가 나고 불이 바뀌었다 (손이 아직 화면 밖일 때).
    // 이제 꺼낼 때는 손이 올라오기를 기다렸다가(PlayerHands가 HandReady로 알린다) 딸깍을 시작하고, 넣을 때는 딸깍이 끝난 뒤에 손이 내려간다.
    // 딸깍 하나: 엄지가 누르기 시작 -> ThumbLead 초 뒤 다 눌린 순간에 녹음의 가장 큰 순간이 오고 불이 바뀐다.
    // 손이 보이지 않으면(잠·연출) 예전처럼 바로 한다
    public const float ThumbLead = 0.11f; // 엄지가 버튼을 다 누르는 데 걸리는 시간 (PlayerHands 엄지 몸짓 0.22초의 절반)
    bool drawWait;          // 꺼내는 중: 손이 올라오기를 기다린다
    float drawWaitLeft;     // 손이 알리지 못하면 이 시간 뒤에 스스로 시작한다
    float flipIn = -1f;     // 불이 바뀔 때까지 남은 시간 (없으면 음수)
    float soundIn = -1f;    // 소리를 낼 때까지 남은 시간
    bool flipTo;
    const float PeakCap = 0.30f; // 딸깍 녹음의 가장 큰 순간을 이만큼까지 기다린다 (가장 긴 녹음 0.245초를 넣는 피치 0.9로 틀면 0.272초)
    public int ClickId { get; private set; } // 딸깍마다 +1 (PlayerHands가 딸깍 하나에 엄지를 한 번만 누르게)
    AudioClip drawClip;     // 꺼낼 때 낼 딸깍 (미리 골라 둔다: 손이 그 길이에 맞춰 시작을 알린다)
    float drawPitch = 1f;
    // 켜는 딸깍을 시작해서 불이 켜질 때까지 걸리는 시간 (PlayerHands가 손이 올라오는 때에 맞춰 HandReady를 부른다)
    public float DrawLead => Mathf.Max(ThumbLead, Mathf.Min(PlayerHands.PeakOf(drawClip) / Mathf.Max(0.5f, drawPitch), PeakCap));
    AudioClip flipClip;
    float flipVolume, flipPitch;
    public bool DrawWaiting => drawWait;
    public float FlipIn => flipIn;
    // 손 자세용: 겨눠 드는가 (켜는 딸깍을 기다리는 동안에도 겨눈다), 아직 손에 들고 있는가 (끄는 딸깍이 날 때까지는 든다)
    public bool AimOn => on || drawWait || (flipIn >= 0f && flipTo);
    public bool HandOut => IsOut || (flipIn >= 0f && !flipTo && Has);
    // 왼손에 꺼내 들고 있는가 (배터리가 다 됐으면 꺼진 채 들고 있다)
    public bool IsOut => Has && GameManager.Instance.State.FlashlightOut;

    static bool Has => GameManager.Instance != null && GameManager.Instance.State.Carried.Count("flashlight") > 0;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        flickerSeed = Random.value * 100;
        if (spot != null) spot.enabled = false;
        // 꺼낸 채 씬을 옮겨 왔으면(또는 저장을 이어 하면) 켜진 채로 시작한다
        var s = GameManager.Instance.State;
        on = Has && s.FlashlightOut && s.FlashlightCharge > 0;
    }

    // 손전등 키·핫바 우클릭: 꺼내며 켜거나, 끄며 넣는다. 손전등이 없으면 아무 일도 없다
    public void Toggle()
    {
        if (!Has) return;
        SetOut(!GameManager.Instance.State.FlashlightOut);
    }

    // 예전 이름 (연출 코드가 출발 때 넣었다가 다시 꺼내는 데 쓴다). Toggle과 같다 — 넣기/꺼내기를 꼭 집어 하려면 SetOut(false)/SetOut(true)
    public void ToggleOut() => Toggle();

    public void SetOut(bool value)
    {
        var s = GameManager.Instance.State;
        if (!Has) value = false;
        if (s.FlashlightOut == value) return;
        if (flipIn >= 0f) Flip(s); // 하던 딸깍은 바로 끝낸다
        s.FlashlightOut = value;
        bool timed = PlayerHands.Instance != null && PlayerHands.Instance.TimesLightClick;
        // 손전등 스위치 녹음 (Interact/flashlight_on, 2026-12-03): 켤 때·끌 때 딸깍 (끌 때는 조금 낮게). 없으면 예전 바스락 + 딸깍
        var sw = EffectAudio.Interact("flashlight_on");
        if (sw == null) ProceduralAudio.Play2D(ProceduralAudio.Rustle(), 0.4f, value ? 1.15f : 0.9f);
        if (value && timed)
        {
            // 손이 올라온 뒤에 딸깍 (HandReady). 그때까지 불은 꺼져 있다
            on = false;
            drawWait = true;
            drawWaitLeft = 0.45f;
            drawClip = sw != null ? sw : ProceduralAudio.Click();
            drawPitch = sw != null ? Random.Range(0.97f, 1.03f) : 1f;
        }
        else if (!value && drawWait)
        {
            drawWait = false; // 켜기도 전에 도로 넣었다: 딸깍 없이
            on = false;
        }
        else if (!value && timed && on)
        {
            // 끄는 딸깍이 난 뒤에 불이 꺼지고 손이 내려간다
            if (sw != null) BeginClick(false, sw, 0.42f, 0.9f);
            else BeginClick(false, ProceduralAudio.Click(), 0.35f, 1f);
        }
        else if (value)
        {
            on = s.FlashlightCharge > 0;
            if (sw != null) ProceduralAudio.Play2D(sw, on ? 0.5f : 0.35f, Random.Range(0.97f, 1.03f));
            else ProceduralAudio.Play2D(ProceduralAudio.Click(), on ? 0.5f : 0.35f);
            if (!on) Depleted(s);
        }
        else
        {
            if (sw != null) ProceduralAudio.Play2D(sw, 0.42f, 0.9f);
            on = false;
        }
    }

    // 손이 올라왔다 (PlayerHands.LeftClick. 못 알리면 Update가 0.45초 뒤에): 켜는 딸깍을 시작한다
    public void HandReady()
    {
        if (!drawWait) return;
        drawWait = false;
        var s = GameManager.Instance.State;
        if (!s.FlashlightOut) return;
        float volume = s.FlashlightCharge > 0 ? 0.5f : 0.35f;
        BeginClick(true, drawClip, volume, drawPitch);
    }

    // 딸깍 하나를 시작한다: 녹음의 가장 큰 순간(PlayerHands.PeakOf)이 엄지가 다 눌린 순간(ThumbLead 뒤)보다 이르면 소리를 그만큼 늦추고, 늦으면 불을 그만큼 늦춘다
    void BeginClick(bool to, AudioClip clip, float volume, float pitch)
    {
        ClickId++;
        float peak = Mathf.Min(PlayerHands.PeakOf(clip) / Mathf.Max(0.5f, pitch), PeakCap);
        flipTo = to;
        flipClip = clip;
        flipVolume = volume;
        flipPitch = pitch;
        soundIn = Mathf.Max(0f, ThumbLead - peak);
        flipIn = soundIn + peak;
        if (soundIn <= 0f) ClickSound();
    }

    void ClickSound()
    {
        soundIn = -1f;
        if (flipClip != null) ProceduralAudio.Play2D(flipClip, flipVolume, flipPitch);
        flipClip = null;
    }

    // 불이 바뀌는 순간
    void Flip(GameState s)
    {
        if (soundIn >= 0f) ClickSound();
        flipIn = -1f;
        if (!flipTo) { on = false; return; }
        on = s.FlashlightOut && s.FlashlightCharge > 0;
        if (!on && s.FlashlightOut) Depleted(s);
    }

    void Update()
    {
        var gm = GameManager.Instance;
        var s = gm.State;
        bool has = Has;
        float dt = Time.deltaTime;
        if (drawWait)
        {
            drawWaitLeft -= dt;
            if (drawWaitLeft <= 0f) HandReady();
        }
        if (flipIn >= 0f)
        {
            if (soundIn >= 0f) { soundIn -= dt; if (soundIn <= 0f) ClickSound(); }
            flipIn -= dt;
            if (flipIn < 0f) Flip(s);
        }
        if (!has)
        {
            drawWait = false;
            flipIn = soundIn = -1f;
            on = false;
            s.FlashlightOut = false;
        }

        bool blocked = PlayerController.Instance == null || PlayerController.Instance.InputBlocked;
        if (has && !blocked)
        {
            if (KeyBindings.Pressed(GameAction.Flashlight)) Toggle();
            if (KeyBindings.Pressed(GameAction.Reload)) TrySwapBattery(s);
        }
        if (!s.FlashlightOut && flipIn < 0f) on = false; // 끄는 딸깍이 나기 전까지는 켜져 있다
        if (AdminMode.Items) s.FlashlightCharge = 100f; // 관리자 빌드: 배터리가 닳지 않는다 (AdminMode)

        if (on)
        {
            s.FlashlightCharge -= 100f / GameBalance.Data.flashlightSecondsPerBattery * Time.deltaTime;
            if (s.FlashlightCharge <= 0)
            {
                // 다 됐다: 불이 꺼지고 (손에는 든 채) 갈아 끼우라고 알린다
                s.FlashlightCharge = 0;
                on = false;
                ProceduralAudio.Play2D(ProceduralAudio.Click(), 0.4f, 0.8f);
                Depleted(s);
            }
        }

        // 배터리가 얼마 안 남으면 깜빡인다
        float intensity = baseIntensity * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(s.FlashlightCharge / 40f));
        if (s.FlashlightCharge < 15f)
        {
            float n = Mathf.PerlinNoise(Time.time * 9f, flickerSeed);
            intensity *= n < 0.3f ? 0.1f : 1f;
        }
        if (spot == null) return;
        spot.enabled = on;
        spot.intensity = intensity * Dim;
    }

    // 배터리가 다 됐을 때 문구: 여분이 있으면 장전 키를 알려 준다
    void Depleted(GameState s)
    {
        string swap = s.Carried.Count("battery") > 0
            ? $"{KeyBindings.Label(GameAction.Reload)} 키를 눌러 배터리를 갈아 끼우자."
            : "여분 배터리가 없다.";
        GameManager.Instance.UI.ShowMessage("손전등 배터리가 다 됐다. " + swap, 3.5f);
    }

    // 장전 키: 여분 배터리로 갈아 끼운다 (SwapBelow% 아래일 때만). 꺼내 든 채였으면 바로 다시 켜진다
    public void TrySwapBattery(GameState s)
    {
        var ui = GameManager.Instance.UI;
        if (s.FlashlightCharge >= SwapBelow)
        {
            ui.ShowMessage($"배터리가 아직 {s.FlashlightCharge:0}% 남아 있다. {SwapBelow:0}% 아래로 떨어지면 갈아 끼울 수 있다.");
            return;
        }
        if (!s.Carried.Remove("battery"))
        {
            ui.ShowMessage("여분 배터리가 없다. 배터리를 찾거나 제작대에서 만들자.");
            return;
        }
        s.FlashlightCharge = 100;
        // 배터리 칸을 열고 갈아 끼우는 녹음 (Interact/battery_swap, 2026-12-03). 없으면 예전 바스락 + 딸깍
        var swap = EffectAudio.Interact("battery_swap");
        if (swap != null) ProceduralAudio.Play2D(swap, 0.55f, Random.Range(0.97f, 1.03f));
        else
        {
            ProceduralAudio.Play2D(ProceduralAudio.Rustle(), 0.45f, 1.05f);
            ProceduralAudio.Play2D(ProceduralAudio.Click(), 0.55f, 1.1f);
        }
        if (s.FlashlightOut && !drawWait && flipIn < 0f) on = true; // 꺼내는 중이면 딸깍이 켠다
        ui.ShowMessage("배터리를 갈아 끼웠다." + (s.FlashlightOut ? " 손전등이 다시 켜진다." : ""));
    }
}
