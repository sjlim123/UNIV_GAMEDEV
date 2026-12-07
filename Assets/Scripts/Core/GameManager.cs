using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// 턴·상태·씬 이동·게임오버를 관리한다. 어느 씬에서 플레이를 눌러도 자동으로 생긴다.
public class GameManager : MonoBehaviour
{
    public const string MenuScene = "MainMenu";
    public const string ShelterScene = "Shelter";
    public const string CityScene = "City";
    public const string CutsceneScene = "Cutscene"; // 새 게임 도입 컷씬 (실시간 3D)

    // 턴마다 줄어드는 양은 GameBalance 에셋에서 조정한다
    public static float HungerPerTurn => GameBalance.Data.hungerPerTurn;
    public static float ThirstPerTurn => GameBalance.Data.thirstPerTurn;
    public static float PowerPerTurn => GameBalance.Data.powerPerTurn;
    public static float StarveDamagePerTurn => GameBalance.Data.starveDamagePerTurn;
    public static float RestHeal => GameBalance.Data.restHeal;

    static GameManager instance;
    public static GameManager Instance
    {
        get
        {
            if (instance == null) new GameObject("GameManager").AddComponent<GameManager>();
            return instance;
        }
    }
    // 끄기·지우기(OnDisable/OnDestroy)에서 쓴다: 없으면 새로 만들지 않고 null.
    // 플레이를 멈추거나 게임을 끌 때 GameManager가 먼저 지워졌을 수 있다 (Instance는 그때 빈 GameManager를 새로 만든다)
    public static GameManager Existing => instance != null ? instance : null;

    public GameState State { get; private set; }
    public UIManager UI { get; private set; }
    public bool IsGameOver { get; private set; }
    public bool IsTransitioning { get; private set; }
    public bool IsDying { get; private set; } // 죽는 연출(쓰러짐 → 검은 화면 → 끝 화면)이 진행 중
    public bool IsEnding { get; private set; } // 엔딩 연출(트럭 탈출·100일째 탈출 실패)이 진행 중 (메인 메뉴가 열리면 꺼진다)

    Dictionary<string, int> expeditionStartItems;
    // 탐험 일지에 적을 기록
    float expeditionStartHealth, expeditionTimeLeft, expeditionRedNightSeconds;
    int expeditionZombieKills, expeditionDogKills;
    bool expeditionRedNight;
    AudioSource sfx; // 씬이 바뀌어도 끊기지 않는 소리 (문 덜컥, 잠자는 숨)
    int expeditionStartTurn;
    float starveTimer;
    float hurtVoiceAt = -10f, heartbeatTimer; // 맞을 때 신음(너무 잦지 않게), 체력이 낮을 때 심장 소리
    // 죽거나 엔딩을 본 뒤 메인 메뉴로 돌아가기까지(초). 그 전에 버튼을 눌러도 된다
    const float EndScreenSeconds = 8f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        instance = null;
        _ = Instance;
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        GameSettings.Load();
        GameSettings.ApplyGlobal();
        State = new GameState();
        UI = gameObject.AddComponent<UIManager>();
        sfx = gameObject.AddComponent<AudioSource>();
        AudioCategory.Tag(sfx, SoundCategory.Effects);
        sfx.spatialBlend = 0;
        sfx.playOnAwake = false;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        GameSettings.RestoreAssets();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        // 엔딩·죽음 끝 화면에서 나왔으면 메뉴 씬이 열린 이때 푼다 (나가는 동안 풀면 어두워지기 전에 게임 HUD가 잠깐 보였다)
        if (scene.name == MenuScene)
        {
            if (IsEnding) { IsEnding = false; EndingRun.Clear(); }
            IsGameOver = false;
        }
        UI.OnSceneLoaded(scene.name);
        GameSettings.CaptureScene();
        GameSettings.ApplyScene();
        // 방공호에 도착할 때마다 자동 저장
        if (scene.name == ShelterScene)
        {
            State.InExpedition = false;
            SaveGame();
        }
    }

    public bool InShelter => SceneManager.GetActiveScene().name == ShelterScene;

    // 배고픔이나 갈증이 0이면 starveInterval초마다 체력이 준다 (일시정지(timeScale 0)·컷씬·씬 이동 중에는 멈춘다. 소지품 등 창을 열어 두어도 계속 준다)
    void Update()
    {
        LowHealthHeartbeat();
        if (State == null || IsGameOver || IsTransitioning || PlayerController.Instance == null || UI.IsPaused) { starveTimer = 0; return; }
        if (AdminMode.Vitals) { starveTimer = 0; return; } // 관리자 빌드: 굶주림·갈증 피해 없음 (AdminMode)
        if (State.Hunger > 0 && State.Thirst > 0) { starveTimer = 0; return; }
        var b = GameBalance.Data;
        starveTimer += Time.deltaTime;
        if (starveTimer < b.starveInterval) return;
        starveTimer -= b.starveInterval;
        bool hungry = State.Hunger <= 0;
        // 다른 알림(할 일 완료·획득 등)이 떠 있으면 덮지 않는다: 3초마다 덮어써서 그 알림이 거의 보이지 않았다 (2026-12-06 검수). 피해는 그대로 준다
        string starve = hungry ? "굶주림으로 몸이 점점 약해진다... 무언가 먹어야 한다." : "목이 타들어 간다... 물을 마셔야 한다.";
        if (!UI.IsShowingMessage || UI.CurrentMessage == starve) UI.ShowMessage(starve, 2.5f);
        Damage(b.starveDamage, hungry ? "끝내 굶주림을 견디지 못했다." : "끝내 갈증을 견디지 못했다.");
    }

    // 체력이 30 아래면 (화면 가장자리가 붉게 뛰는 것과 함께) 심장 소리가 들린다. 낮을수록 빠르고 크다 (2026-12-03)
    void LowHealthHeartbeat()
    {
        // 탐험 씬(도시·102동)에는 CityDirector가 이미 위협에 따라 심장 소리를 낸다 → 두 박자가 겹치지 않게 방공호 등에서만 (검토 12-03)
        bool low = State != null && !IsGameOver && !IsTransitioning && PlayerController.Instance != null && !UI.IsPaused && State.Health > 0 && State.Health < 30f
            && CityDirector.Instance == null;
        if (!low) { heartbeatTimer = 0f; return; }
        heartbeatTimer -= Time.deltaTime;
        if (heartbeatTimer > 0f) return;
        float k = 1f - State.Health / 30f; // 0(체력 30) ~ 1(체력 0)
        heartbeatTimer = Mathf.Lerp(1.35f, 0.8f, k);
        var c = ProceduralAudio.Heartbeat(); // World/heartbeat 녹음, 없으면 예전 합성 소리
        if (c != null) ProceduralAudio.Play2D(c, Mathf.Lerp(0.25f, 0.55f, k), Mathf.Lerp(0.95f, 1.08f, k));
    }

    // 맞았을 때 플레이어 신음 (Interact/player_hurt, 없으면 World/hurt). 적에게 맞거나 크게 다치면 또렷하게,
    // 추위·굶주림처럼 조금씩 깎이는 피해는 작게 낸다. 너무 자주 겹치지 않게 간격을 둔다 (2026-12-03)
    void HurtVoice(float amount, bool fromEnemy)
    {
        // 적에게 맞은 것만 또렷하게. 불·굶주림·추위처럼 계속 닳는 피해는 작게, 드물게 (검토 12-03: 불은 0.5초마다, 굶주림은 3초마다 크게 신음했다)
        bool strong = fromEnemy;
        if (Time.unscaledTime - hurtVoiceAt < (strong ? 0.6f : 3.5f)) return;
        hurtVoiceAt = Time.unscaledTime;
        var c = EffectAudio.Interact("player_hurt");
        if (c == null) c = ProceduralAudio.PlayerHurt();
        if (c != null) ProceduralAudio.Play2D(c, strong ? 0.75f : 0.35f, Random.Range(0.95f, 1.05f));
    }

    // 방공호에 있을 때만 저장한다 (도시 탐험 도중 상태는 저장하지 않음). 새 게임·이어하기로 슬롯을 고르기 전에는 저장하지 않는다
    // (에디터에서 방공호 씬을 열어 둔 채 Play를 누르면 예전에는 슬롯 1이 새 게임으로 덮어써졌다)
    public void SaveGame()
    {
        if (IsGameOver || State == null || !SaveSystem.SlotChosen) return;
        // 정전으로 들어온 좀비도 함께 저장한다 (나갔다 들어와서 피할 수 없게)
        if (InShelter) State.ShelterInvaders = ShelterInvasion.Instance != null ? ShelterInvasion.Instance.InvaderCount : 0;
        SaveSystem.Save(State);
    }

    void OnApplicationQuit()
    {
        if (InShelter && !IsTransitioning) SaveGame();
    }

    // 하루 진행 (State.Turn = 며칠차, 1부터). 죽거나 마지막 날(MaxTurns일차)을 넘기면 false.
    // quiet면 굶주림·갈증 피해 알림을 띄우지 않는다 (잠잘 때: RestRoutine이 깬 뒤 알림에 그 말을 합쳐 한 번만 보인다)
    public bool AdvanceTurn(bool quiet = false)
    {
        var s = State;
        s.Turn++;
        if (!AdminMode.Upkeep) // 관리자 빌드: 하루가 지나도 배고픔·갈증·전력이 줄지 않는다 (AdminMode)
        {
            s.Hunger = Mathf.Max(0, s.Hunger - HungerPerTurn);
            s.Thirst = Mathf.Max(0, s.Thirst - ThirstPerTurn);
            if (s.Power > 0) s.Power = Mathf.Max(0, s.Power - PowerPerTurn);
        }

        bool starving = (s.Hunger <= 0 || s.Thirst <= 0) && !AdminMode.Vitals; // 관리자 빌드: 굶주림 피해 없음
        if (starving)
        {
            s.Health -= StarveDamagePerTurn;
            if (!quiet) UI.ShowMessage(s.Hunger <= 0 ? "굶주림으로 몸이 점점 약해진다..." : "목이 타들어 간다. 몸이 버티지 못한다...", 3.5f);
        }
        if (s.Health <= 0)
        {
            s.Health = 0;
            GameOver("사망", "굶주림과 갈증을 끝내 견디지 못했다.");
            return false;
        }
        if (s.Turn > GameState.MaxTurns)
        {
            s.Turn = GameState.MaxTurns; // 마지막 날을 넘겼다. 화면에 '101일차'가 보이지 않게 마지막 날에 둔다
            BeginEnding(EndingKind.Fail); // 100일이 지나도록 탈출하지 못했다: 탈출 실패 엔딩 (2026-11-26 사용자 결정)
            return false;
        }
        return true;
    }

    // 받는 피해 (방어구는 피해를 줄이지 않고 최대 체력을 늘린다)
    public void Damage(float amount, string cause)
    {
        if (IsGameOver || IsTransitioning) return;
        if (CameraMotion.Guarded) return; // 보스 등장·붉은 밤 같은 카메라 연출 중(과 직후 0.6초)에는 피해를 받지 않는다
        var from = UIManager.LastHitFrom; // FlashDamage가 비우기 전에 읽는다 (적의 공격일 때만 있다)
        if (!AdminMode.Vitals) State.Health -= amount; // 관리자 빌드: 맞은 연출은 그대로, 체력은 줄지 않는다 (AdminMode)
        UI.FlashDamage(Mathf.Clamp01(amount / 30f));
        if (from.HasValue) CameraMotion.HitFrom(from.Value, Mathf.Clamp(amount / 15f, 0.6f, 1.6f)); // 맞은 쪽에서 밀려나는 방향으로 고개가 튄다
        if (PlayerController.Instance != null) PlayerController.Instance.Shake(from.HasValue ? 0.2f : 0.35f);
        if (State.Health <= 0)
        {
            State.Health = 0;
            GameOver("사망", cause);
        }
        else if (amount > 0f) HurtVoice(amount, from.HasValue); // 죽는 순간의 비명은 DeathRoutine이 낸다
    }

    public bool UseItem(string id, Inventory from)
    {
        var def = ItemDatabase.Get(id);
        // 핫팩은 한파 날 체온이 있을 때만 쓴다 (헛되이 쓰지 않게)
        if (def.Warmth > 0 && def.Heal == 0 && def.Hunger == 0 && def.Thirst == 0 && ColdExposure.Instance == null)
        {
            UI.ShowMessage("지금은 춥지 않다. 한파 날 바깥에서 쓰자.");
            return false;
        }
        // 관리자 빌드: 써도 줄지 않는다 (AdminMode)
        if (!def.IsConsumable || !(AdminMode.Items ? from.Count(id) > 0 : from.Remove(id))) return false;
        var s = State;
        if (def.Warmth > 0 && ColdExposure.Instance != null) ColdExposure.Instance.Warm(def.Warmth);
        s.Health = Mathf.Clamp(s.Health + def.Heal, 1, s.MaxHealth);
        s.Hunger = Mathf.Min(100, s.Hunger + def.Hunger);
        s.Thirst = Mathf.Min(100, s.Thirst + def.Thirst);
        UI.ShowMessage($"{def.Name} 사용 ({def.Description})");
        // 손이 쓰는 몸짓을 하면 그 박자에 맞춰 아이템마다 다른 소리가 난다 (EffectAudio.Use). 녹음이 없거나 손이 없으면 예전 바스락 소리
        bool cued = PlayerHands.Instance != null && EffectAudio.UseCues(id, HeldItems.Get(id).Use).Length > 0;
        // 핫팩은 봉지를 찢어 흔드는 녹음 (Interact/hotpack, 2026-12-03). 없으면 예전 바스락
        var hot = !cued && id == ItemDatabase.HotPackId ? EffectAudio.Interact("hotpack") : null;
        if (hot != null) ProceduralAudio.Play2D(hot, 0.55f, Random.Range(0.97f, 1.03f));
        else if (!cued) ProceduralAudio.Play2D(ProceduralAudio.Rustle(), 0.5f);
        if (PlayerHands.Instance != null) PlayerHands.Instance.PlayUse(id);
        return true;
    }

    // 새 게임: 도입 컷씬(Cutscene 씬에서 실시간으로 재생)을 보여 준 뒤 저장을 지우고 방공호로.
    // 죽고 나서 '처음부터 다시'는 컷씬 없이 바로 시작한다
    public void NewGame(int slot, bool playIntro = true)
    {
        if (IsTransitioning) return;
        IsGameOver = false;
        UI.ClearLaterMessages(); // 앞 판에서 미뤄 둔 알림을 버린다
        SaveSystem.CurrentSlot = slot;
        SaveSystem.SlotChosen = true;
        State = new GameState();
        if (!playIntro) SaveSystem.Delete(slot);
        StartCoroutine(playIntro ? NewGameRoutine() : LoadRoutine(ShelterScene, false));
    }

    IEnumerator NewGameRoutine()
    {
        IsTransitioning = true;
        UI.ClosePanel();
        UI.SetPaused(false);
        yield return UI.Fade(1, 0.6f);
        SilenceScene(); // 메인 메뉴 배경의 바람·좀비 소리를 끈다
        bool done = false;
        if (Application.CanStreamedLevelBeLoaded(CutsceneScene))
        {
            // 로딩 화면 없이 검은 화면 뒤에서 컷씬 씬을 열고, 연출이 시작되면 화면을 밝힌다
            var op = SceneManager.LoadSceneAsync(CutsceneScene);
            while (!op.isDone) yield return null;
            yield return null;
            UI.PlayCutscene(() => done = true);
            yield return UI.Fade(0, 1.2f);
        }
        else
        {
            Debug.LogWarning("[GameManager] Cutscene 씬이 빌드 목록에 없어 컷씬을 건너뜁니다 (Tools > 핵폭발 생존 > 컷씬 씬 생성).");
            done = true;
        }
        while (!done) yield return null;
        // 컷씬 도중 게임을 꺼도 예전 저장이 남도록, 저장은 컷씬이 끝난 뒤에 지운다
        SaveSystem.Delete(SaveSystem.CurrentSlot);
        yield return LoadRoutine(ShelterScene, false, false, "방공호로 들어가는 중");
    }

    // 이어하기: 저장된 상태로 바로 방공호에서 시작 (컷씬 없음)
    // 지금 씬에서 나는 소리를 모두 끈다 (UIManager·GameManager의 소리는 그대로)
    static void SilenceScene()
    {
        MainMenuBackground.Silence();
        var scene = SceneManager.GetActiveScene();
        foreach (var src in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (src.gameObject.scene == scene) src.Stop();
    }

    public void ContinueGame(int slot)
    {
        if (IsTransitioning) return;
        var loaded = SaveSystem.Load(slot);
        if (loaded == null)
        {
            UI.OpenPanel("이어하기", c => UI.Line(c, "저장된 게임을 불러오지 못했다. 저장 파일이 손상되었을 수 있다."));
            return;
        }
        string notice = null;
        if (loaded.InExpedition)
        {
            // 탐험 도중 메뉴로 나가거나 게임을 껐다: 가져간 물건을 모두 잃고 방공호에서 다시 시작한다
            loaded.InExpedition = false;
            foreach (var kv in loaded.Carried.Sorted()) loaded.Carried.Remove(kv.Key, kv.Value);
            notice = "탐험 도중 정신을 잃었다가 간신히 방공호로 돌아왔다. 가져간 물건을 모두 잃었다.";
        }
        IsGameOver = false;
        UI.ClearLaterMessages(); // 앞 판에서 미뤄 둔 알림을 버린다
        SaveSystem.CurrentSlot = slot;
        SaveSystem.SlotChosen = true;
        State = loaded;
        StartCoroutine(ContinueRoutine(notice));
    }

    IEnumerator ContinueRoutine(string notice)
    {
        yield return LoadRoutine(ShelterScene, false);
        if (notice != null) UI.ShowMessage(notice, 6f);
    }

    public void GoToMainMenu()
    {
        if (IsTransitioning) return; // 버튼을 연달아 누르거나 씬을 옮기는 중에 또 부르면 메뉴 씬이 두 번 열린다
        if (IsDying) return; // 죽음 끝 화면이 밝아지는 동안은 받지 않는다 (엔딩처럼: 밝아지는 페이드와 메뉴로 가는 페이드가 다투지 않게. 2026-12-06 검수)
        if (InShelter) SaveGame();
        // 엔딩·죽음 끝 화면에서 나갈 때는 먼저 어둡게 한 뒤 씬을 옮기고, 끝(IsGameOver)은 메뉴 씬이 열릴 때 푼다 (OnSceneLoaded).
        // 여기서 풀면 어두워지는 0.7초 동안 끝 화면이 닫히고 그 아래 게임 HUD·체력 0의 붉은 맥박이 보이며 커서가 잠겼다
        // (엔딩은 예전부터 이렇게 했고, 죽음 끝 화면도 같은 길을 타게 했다: 2026-12-06 점검)
        StartCoroutine(IsEnding || IsGameOver ? EndingToMenu() : LoadRoutine(MenuScene, false));
    }

    // 엔딩·죽음 끝 화면에서 메뉴로: 먼저 어둡게 한 뒤 끝 화면을 닫는다 (바로 닫으면 어두워지는 동안 멈춘 장면과 게임 HUD가 비쳤다)
    IEnumerator EndingToMenu()
    {
        IsTransitioning = true;
        yield return UI.Fade(1, 0.6f);
        yield return LoadRoutine(MenuScene, false);
    }

    public void StartExpedition() => StartExpedition(null);

    // 목적지를 받아 탐험을 떠난다 (null이면 도시). 잠긴 목적지나 빌드 목록에 없는 씬이면 하루를 쓰지 않고 그만둔다
    public void StartExpedition(Destination dest)
    {
        if (IsTransitioning || IsGameOver) return;
        dest = dest ?? Destinations.Default;
        if (!Destinations.Unlocked(dest, State)) return;
        if (!Destinations.InBuild(dest))
        {
            Debug.LogError($"[GameManager] {dest.Scene} 씬이 빌드 목록에 없어 출발을 취소합니다.");
            UI.ShowMessage("그쪽 길은 지금 막혀 있다.", 3f);
            return;
        }
        expeditionStartItems = State.OnPersonSnapshot(); // 소지품 + 장비 칸 (도시에서 장비를 입고 벗어도 일지에 '쓴 것'으로 잡히지 않게, 2026-12-06)
        expeditionStartTurn = State.Turn;
        expeditionStartHealth = State.Health;
        expeditionZombieKills = expeditionDogKills = 0;
        if (!AdvanceTurn()) return;
        Tutorial.Notify("expedition");
        // 출발 직후 상태를 저장한다. 탐험 도중 게임을 끄면 이어하기 때 가져간 물건을 잃고 방공호에서 다시 시작한다
        State.InExpedition = true;
        State.Record(dest.Id).visits++;
        SaveGame();
        StartCoroutine(DepartRoutine(dest));
    }

    // 철문을 손으로 열고 나가는 1인칭 연출 뒤에 목적지 씬을 연다
    IEnumerator DepartRoutine(Destination dest)
    {
        IsTransitioning = true;
        UI.ClosePanel();
        UI.SetPaused(false);
        yield return ShelterDeparture.Play();
        yield return LoadRoutine(dest.Scene, false, true, dest.LoadingTitle, dest.LoadingTag);
    }

    // 탐험 중 쓰러뜨린 적 (탐험 일지에 적는다)
    public void NoteKill(bool dog)
    {
        if (dog) expeditionDogKills++;
        else expeditionZombieKills++;
    }

    public void ReturnToShelter()
    {
        if (IsTransitioning || IsGameOver) return;
        var city = CityDirector.Instance;
        expeditionRedNight = city != null && city.IsRedNight;
        expeditionTimeLeft = city != null ? Mathf.Max(0, city.TimeLeft) : 0;
        expeditionRedNightSeconds = city != null ? city.RedNightElapsed : 0;
        // 나갔다 돌아오기까지가 하루다: 날은 출발할 때(StartExpedition) 넘어가고, 돌아올 때는 넘기지 않는다 (2026-12-05 사용자 결정)
        Tutorial.Notify("return");
        StartCoroutine(ArriveRoutine());
    }

    // 주인공이 해치로 걸어 들어가는 3인칭 연출 뒤에 방공호 씬을 연다
    IEnumerator ArriveRoutine()
    {
        IsTransitioning = true;
        UI.ClosePanel();
        UI.SetPaused(false);
        yield return HatchArrival.Play();
        if (FindAnyObjectByType<CityExit>() == null) yield return ExpeditionExit.Leave(); // 해치가 없는 맵: 발소리 뒤 어두워진다
        yield return LoadRoutine(ShelterScene, true, true);
    }

    public void ExpeditionTimeUp()
    {
        GameOver("탐험 실패", "제한시간 안에 방공호로 돌아오지 못했다.\n도시의 어둠이 당신을 삼켰다.");
    }

    // 침대에서 잔다: 누워서(eye = 베개 위 눈 위치) 천장을 보며 화면이 천천히 어두워지고, 1턴이 지난 뒤 깨어 일어난다
    public void Rest(Transform eye = null)
    {
        if (IsTransitioning || IsGameOver) return;
        Tutorial.Notify("rest");
        StartCoroutine(RestRoutine(eye));
    }

    IEnumerator RestRoutine(Transform eye)
    {
        IsTransitioning = true;
        UI.ClosePanel();
        var pc = PlayerController.Instance;
        // 1) 눕는다. 매트리스·이불이 눌리는 소리 (Interact/bed_lie, 2026-12-03. 예전에는 소리 없음)
        BedSound("bed_lie");
        if (pc != null && eye != null)
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 1.1f)
            {
                pc.SetSleep(eye, t);
                yield return null;
            }
        if (pc != null && eye != null) pc.SetSleep(eye, 1);
        // 2) 숨이 느려지며 눈이 감긴다 (마인크래프트처럼 천천히 어두워진다)
        sfx.pitch = 1f;
        sfx.PlayOneShot(ProceduralAudio.SleepBreath(), 0.55f);
        // 잠드는 동안은 글자 없이 조용히 어두워진다 ('Z z z' 같은 만화풍 표시는 분위기에 맞지 않는다)
        yield return UI.Fade(1, 2.6f);
        // 깬 뒤 알림에 실제로 오른 체력을 적으려고 잠들기 직전 체력을 기억한다 (밤사이 굶주림 피해와 최대 체력에 막힌 몫이 빠진다)
        float healthBefore = State.Health;
        // 밤사이 굶주림·갈증 피해 알림은 여기서 띄우지 않는다 (quiet): 띄우면 검은 화면이 걷히는 동안 비쳐 보였다가 깬 뒤 알림이 같은 말을 또 했다
        bool alive = AdvanceTurn(quiet: true);
        if (IsEnding) yield break; // 마지막 밤이 지났다: 탈출 실패 엔딩(EndingRoutine)이 이 검은 화면에서 이어 간다
        // AdvanceTurn이 밤사이 굶주림·갈증 피해를 줬는가. 그 말은 깬 뒤 알림에 합친다
        bool starved = alive && (State.Hunger <= 0 || State.Thirst <= 0);
        if (alive)
        {
            State.Health = Mathf.Min(State.MaxHealth, State.Health + RestHeal);
            SaveGame();
            UI.ShowDayCard(State); // 검은 화면 가운데 'N일차' (UIManager.Rest)
        }
        // 살아서 깼으면 날짜 화면이 1일차부터 오늘까지 세어 올라가는 것을 다 보여 준 뒤 눈을 뜬다
        yield return new WaitForSecondsRealtime(alive ? UIManager.DayCardSeconds : 1.1f);
        UI.HideDayCard();
        if (!alive)
        {
            // 마지막 턴이 끝났다: 검은 화면을 걷어야 그 아래 끝 화면이 보인다 (걷지 않으면 8초 동안 까만 화면만 보인다).
            // 자다가 죽었으면 죽음 연출(DeathRoutine)이 알아서 걷는다
            if (!IsDying) yield return UI.Fade(0, 1.0f);
            IsTransitioning = false;
            yield break;
        }
        // 3) 눈을 뜨고 일어난다. 몸을 일으키는 소리 (Interact/bed_rise)
        yield return UI.Fade(0, 1.2f);
        BedSound("bed_rise");
        if (pc != null && eye != null)
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.9f)
            {
                pc.SetSleep(eye, 1 - t);
                yield return null;
            }
        if (pc != null) pc.SetSleep(null, 0);
        float gained = State.Health - healthBefore;
        string feel = !starved ? "잘 잤다." : State.Hunger <= 0 ? "굶주림으로 몸이 점점 약해진다..." : "목이 타들어 간다. 몸이 버티지 못한다...";
        string change = Mathf.Abs(gained) < 0.05f ? "체력 그대로" : gained > 0 ? $"체력 +{gained:0.#}" : $"체력 {gained:0.#}";
        // 굶주린 밤 뒤에도 3초 (굶주림 틱(Update, starveInterval)은 이제 다른 알림이 떠 있으면 덮지 않는다: 2026-12-06 검수)
        UI.ShowMessage($"{feel} {change}  ({State.Turn}일차 / {GameState.MaxTurns}일)", 3f);
        IsTransitioning = false;
    }

    // 침대에 눕고 일어나는 소리 (녹음이 없으면 예전처럼 소리 없이)
    void BedSound(string key)
    {
        var c = EffectAudio.Interact(key);
        if (c == null) return;
        sfx.pitch = 1f;
        sfx.PlayOneShot(c, 0.6f);
    }

    // 방공호 철문·해치가 덜컥 걸리는 소리
    void DoorClunk(float pitch)
    {
        sfx.pitch = pitch;
        sfx.PlayOneShot(ProceduralAudio.Latch(), 0.9f);
    }

    public void Restart() => NewGame(SaveSystem.CurrentSlot, false);

    // 트럭을 다 고쳐 탈출한다 (탈출 성공 엔딩). 시동 소리는 트럭에 올라타는 연출(TruckBoarding)이 낸다
    public void TruckEscape()
    {
        if (IsGameOver || IsTransitioning || !State.TruckComplete) return;
        BeginEnding(EndingKind.Escape);
    }

    // 엔딩 (2026-12-04): 저장을 지우고(연출 도중 게임을 꺼도 다시 피할 수 없게, 예전 엔딩과 같다) 엔딩 연출을 보여 준 뒤 끝 화면 → 메인 메뉴.
    // 탈출 성공: 도시에서 트럭에 1인칭으로 올라타 문을 닫고 시동 → 같은 도시에서 실시간 연출 (EndingDirector).
    // 탈출 실패(100일째): 어디서 맞든 검은 화면에서 도시를 엔딩 무대로 다시 연다 (EndingRun.Active: 좀비·전리품·날씨를 만들지 않는다) → 연출
    void BeginEnding(EndingKind kind)
    {
        if (IsGameOver) return;
        IsGameOver = true;
        IsEnding = true;
        SaveSystem.Delete();
        EndingRun.Active = true;
        EndingRun.Kind = kind;
        EndingRun.Day = State.Turn;
        EndingRun.Skipped = false;
        StartCoroutine(EndingRoutine(kind));
    }

    IEnumerator EndingRoutine(EndingKind kind)
    {
        IsTransitioning = true;
        UI.ClosePanel();
        UI.SetPaused(false);
        bool staged;
        if (kind == EndingKind.Escape)
        {
            yield return TruckBoarding.Play(); // 끝나면 검은 화면, 카메라는 운전석
            staged = CityDirector.Instance != null && EndingTruck.Instance != null;
        }
        else
        {
            if (UI.FadeAlpha < 0.99f) yield return UI.Fade(1, 1.4f);
            UI.SetLetterbox(false);
            SilenceScene();
            staged = Application.CanStreamedLevelBeLoaded(CityScene);
            if (staged)
            {
                var op = SceneManager.LoadSceneAsync(CityScene);
                while (!op.isDone) yield return null;
                yield return null;
            }
        }
        if (staged && !EndingRun.Skipped)
        {
            bool done = false;
            EndingDirector.Begin(kind, () => done = true);
            while (!done) yield return null;
        }
        if (UI.FadeAlpha < 0.99f) yield return UI.Fade(1, 0.6f);
        UI.SetLetterbox(false);
        yield return new WaitForSecondsRealtime(0.5f);
        EndingText(kind, out string title, out string body);
        if (kind == EndingKind.Fail)
        {
            // 탈출 실패: 죽음과 같은 짧은 음악 (Interact/death_sting)
            var sting = EffectAudio.Interact("death_sting");
            var stingSrc = sting != null ? ProceduralAudio.PlayAt(sting, Vector3.zero, 0.7f, 1f, 0f) : null;
            if (stingSrc != null) stingSrc.bypassListenerEffects = true;
        }
        const float fadeIn = 1.6f;
        UI.ShowEndScreen(title, body, EndScreenSeconds + fadeIn);
        StartCoroutine(ReturnToMenuAfter(EndScreenSeconds + fadeIn));
        yield return UI.Fade(0, fadeIn);
        IsTransitioning = false; // 끝 화면이 다 밝아진 뒤에 '메인 메뉴로'를 받는다 (밝아지는 중에 누르면 두 페이드가 다퉜다)
    }

    // 끝 화면의 글. 탈출 실패 글은 초안 (2026-12-04, 사용자 확인 전)
    void EndingText(EndingKind kind, out string title, out string body)
    {
        int max = GameState.MaxTurns;
        if (kind == EndingKind.Escape)
        {
            title = "탈출 성공";
            body = $"트럭에 시동을 걸었다. 낡은 엔진이 으르렁거리며 깨어난다.\n폐허가 된 도시를 뒤로하고, 라디오가 말한 삼일대피소로 향한다.\n\n탈출한 날: {EndingRun.Day}일차 / {max}일";
        }
        else
        {
            title = "탈출 실패";
            body = $"{max}일이 지나도록 트럭을 고치지 못했다.\n감염자 떼가 방공호로 몰려들었다.\n\n버틴 날: {max}일 / {max}일";
        }
    }

    // 끝 화면을 잠깐 보여 준 뒤 자동으로 메인 메뉴로 (그 사이 버튼을 눌러 먼저 나갔으면 아무것도 안 한다)
    IEnumerator ReturnToMenuAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (IsGameOver && !IsTransitioning && !InMenu) GoToMainMenu();
    }

    public bool InMenu => SceneManager.GetActiveScene().name == MenuScene;

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void GameOver(string title, string reason)
    {
        if (IsGameOver) return;
        IsGameOver = true;
        SaveSystem.Delete(); // 죽으면 저장도 사라진다
        StartCoroutine(DeathRoutine(title, $"{reason}\n\n버틴 날: {State.DaysSurvived}일 / {GameState.MaxTurns}일"));
    }

    // 죽음: 쓰러지며(카메라가 바닥으로 기울고, 색이 빠지고, 소리가 먹먹해진다) 화면이 검어진 뒤 끝 화면이 천천히 나타난다.
    // 자다가 죽어 이미 검은 화면이면 쓰러지는 부분은 건너뛴다
    IEnumerator DeathRoutine(string title, string body)
    {
        IsDying = true;
        UI.ClosePanel();
        const float fallSeconds = 1.7f, fadeIn = 1.4f;
        if (UI.FadeAlpha < 0.99f)
        {
            var pc = PlayerController.Instance;
            if (pc != null) pc.PlayDeath(fallSeconds);
            sfx.pitch = 0.75f;
            sfx.PlayOneShot(ProceduralAudio.PlayerHurt(), 0.9f);
            sfx.PlayOneShot(ProceduralAudio.Heartbeat(), 0.8f);
            var grade = new DeathGrade();
            for (float t = 0; t < fallSeconds; t += Time.unscaledDeltaTime)
            {
                grade.Apply(Mathf.Clamp01(t / fallSeconds));
                yield return null;
            }
            grade.Apply(1);
            sfx.pitch = 0.6f;
            sfx.PlayOneShot(ProceduralAudio.Heartbeat(), 0.5f);
            yield return UI.Fade(1, 1.3f);
            sfx.pitch = 1f;
        }
        yield return new WaitForSecondsRealtime(0.8f);
        // 끝 화면이 뜰 때 짧은 죽음 음악 (Interact/death_sting, 2026-12-03). 쓰러질 때 건 먹먹함(듣는 쪽 저음 필터)을 받지 않게 따로 낸다
        var sting = EffectAudio.Interact("death_sting");
        if (sting != null)
        {
            var src = ProceduralAudio.PlayAt(sting, Vector3.zero, 0.7f, 1f, 0f);
            src.bypassListenerEffects = true;
        }
        UI.ShowEndScreen(title, body, EndScreenSeconds + fadeIn);
        StartCoroutine(ReturnToMenuAfter(EndScreenSeconds + fadeIn));
        yield return UI.Fade(0, fadeIn);
        IsDying = false;
    }

    // 죽을 때 화면 색을 뺀다: 채도·노출이 떨어지고 가장자리가 어두워지며 소리가 먹먹해진다 (이 씬의 포스트 프로세싱 복사본만 바꾼다)
    class DeathGrade
    {
        readonly ColorAdjustments color;
        readonly Vignette vignette;
        readonly AudioLowPassFilter lowPass;
        readonly float saturation, exposure, edge;

        public DeathGrade()
        {
            var volume = FindAnyObjectByType<Volume>();
            var profile = volume != null ? volume.profile : null;
            if (profile != null)
            {
                if (profile.TryGet(out color)) { saturation = color.saturation.value; exposure = color.postExposure.value; }
                if (profile.TryGet(out vignette)) edge = vignette.intensity.value;
            }
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener != null)
            {
                lowPass = listener.GetComponent<AudioLowPassFilter>();
                if (lowPass == null) lowPass = listener.gameObject.AddComponent<AudioLowPassFilter>();
                lowPass.cutoffFrequency = 22000f;
            }
        }

        public void Apply(float k)
        {
            float e = k * k * (3 - 2 * k);
            if (color != null)
            {
                color.saturation.value = Mathf.Lerp(saturation, -85f, e);
                color.postExposure.value = exposure - 1.0f * e;
            }
            if (vignette != null)
            {
                // 설정에서 비네트 효과를 꺼도 죽는 순간의 가장자리 어두워짐은 보여 준다 (화면 연출이라, 2026-11-22). 꺼져 있었으면 0에서 시작
                if (e > 0f) vignette.active = true;
                vignette.intensity.value = Mathf.Lerp(GameSettings.Vignette ? edge : 0f, 0.8f, e);
            }
            if (lowPass != null) lowPass.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(380f), e));
        }
    }

    // door: 방공호를 나서거나 돌아올 때 문이 덜컥 열리고(떠날 때) 덜컥 닫힌다(도착했을 때). loadingTitle: 로딩 화면 제목 (없으면 씬에 맞게). loadingTag: 그 아래 영문 줄 (없으면 제목에 맞게)
    IEnumerator LoadRoutine(string scene, bool showResult, bool door = false, string loadingTitle = null, string loadingTag = null)
    {
        IsTransitioning = true;
        UI.ClosePanel();
        UI.SetPaused(false);
        if (door) DoorClunk(1f);
        yield return UI.Fade(1, 0.7f);
        // 검은 화면 대신 로딩 화면 (적어도 1.2초는 보여 준다)
        UI.ShowLoading(loadingTitle ?? (scene == ShelterScene ? "방공호로 돌아가는 중" : scene == CityScene ? "도시로 나가는 중" : "메인 메뉴로 나가는 중"), loadingTag);
        float shownAt = Time.unscaledTime;
        var op = SceneManager.LoadSceneAsync(scene);
        if (op == null)
        {
            // 빌드 목록에 없는 씬: 로딩 화면에 갇히지 않게 방공호로 되돌린다 (탐험 표시는 방공호 도착 때 지워진다)
            Debug.LogError($"[GameManager] {scene} 씬을 열 수 없습니다. 방공호로 돌아갑니다.");
            if (scene != ShelterScene) op = SceneManager.LoadSceneAsync(ShelterScene);
            if (op == null) { UI.HideLoading(); IsTransitioning = false; yield return UI.Fade(0, 1f); yield break; }
        }
        while (!op.isDone) yield return null;
        yield return null;
        while (Time.unscaledTime - shownAt < 1.2f) yield return null;
        UI.HideLoading();
        IsTransitioning = false;
        if (door) DoorClunk(0.82f);
        if (showResult) ShowExpeditionResult();
        yield return UI.Fade(0, 1.0f);
    }

    // 방공호에 돌아오면 양피지 수첩에 그날의 탐험을 적는다 (UIManager.Journal)
    void ShowExpeditionResult()
    {
        var r = new UIManager.ExpeditionReport
        {
            Turn = State.Turn,
            TurnsSpent = State.Turn - expeditionStartTurn,
            HealthBefore = expeditionStartHealth,
            HealthAfter = State.Health,
            ZombiesKilled = expeditionZombieKills,
            DogsKilled = expeditionDogKills,
            RedNight = expeditionRedNight,
            TimeLeft = expeditionTimeLeft,
            RedNightSeconds = expeditionRedNightSeconds,
        };
        var now = State.OnPersonSnapshot(); // 나갈 때와 같이 소지품 + 장비 칸으로 비교한다 (2026-12-06)
        var nowSorted = new Inventory();
        foreach (var kv in now) nowSorted.Add(kv.Key, kv.Value);
        foreach (var kv in nowSorted.Sorted()) // 일지 줄 차례는 전과 같이 분류 순
        {
            int before = expeditionStartItems != null && expeditionStartItems.TryGetValue(kv.Key, out var b) ? b : 0;
            if (kv.Value > before) r.Gained.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - before));
        }
        if (expeditionStartItems != null)
        {
            var startSorted = new Inventory();
            foreach (var kv in expeditionStartItems) startSorted.Add(kv.Key, kv.Value);
            foreach (var kv in startSorted.Sorted()) // '챙겨 온 것'과 같이 분류 순 (2026-12-06)
            {
                int left = now.TryGetValue(kv.Key, out var n) ? n : 0;
                if (left < kv.Value) r.Spent.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - left));
            }
        }
        UI.ShowExpeditionJournal(r);
    }
}
