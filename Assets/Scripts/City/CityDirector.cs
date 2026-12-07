using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 도시 탐험 진행: 제한시간, 아이템 배치, 좀비 등장(시간이 갈수록 늘어남), 공포 사운드.
// 제한시간(기본 5분)이 지나면 붉은 밤: 하늘·안개·빛이 붉게 물들고 redNightInterval초마다 체력이 redNightDamage씩 준다 (해치로 돌아갈 때까지).
// 턴이 지날수록 새 종류의 좀비가 섞이고, 약탈자·잡상인은 탐험마다 확률로 나타난다.
public class CityDirector : MonoBehaviour
{
    // 제한시간·좀비 수·아이템 확률은 GameBalance 에셋에서 조정한다 (기획서: 약 5분)
    public static float DefaultTimeLimit => GameBalance.Data.expeditionSeconds;

    public static CityDirector Instance { get; private set; }

    public GameObject zombiePrefab;
    public GameObject dogPrefab;

    [Header("좀비 종류 가중치 (등장 턴이 지난 종류끼리만 고른다)")]
    public float normalWeight = 55f;
    public float leatherWeight = 22f;
    public float rangedWeight = 15f;
    public float heavyWeight = 8f;
    [Tooltip("2층 좀비 자리 중 탐험 시작 때 좀비를 세워 둘 비율")]
    [Range(0, 1)] public float upstairsFill = 0.25f;

    public enum WeatherMode { Random, Clear, Fog, Rain, None } // None = 날씨를 만들지 않는다 (실내 위주 맵)

    [Header("씬별 설정 (기본값이면 도시와 똑같다)")]
    public WeatherMode weatherMode = WeatherMode.Random;
    public float safeRadius = 0f;      // 0 이하 = GameBalance.safeRadius
    public int startZombies = -1;      // 음수 = GameBalance.startZombies
    public int maxZombies = -1;        // 음수 = GameBalance.maxZombies
    public int dogCount = -1;          // 음수 = GameBalance.dogCount
    public Transform exitPoint;        // 돌아갈 곳. 비우면 이 씬의 해치(CityExit)

    // 돌아갈 곳 (HUD 나침반이 가리킨다). exitPoint가 없으면 씬의 해치를 한 번 찾아 기억해 둔다. 둘 다 없으면 null
    Transform cachedExit;
    public Transform ExitPoint
    {
        get
        {
            if (exitPoint != null) return exitPoint;
            if (cachedExit == null)
            {
                var hatch = FindAnyObjectByType<CityExit>();
                if (hatch != null) cachedExit = hatch.transform;
            }
            return cachedExit;
        }
    }

    // 씬이 정해 둔 값이 있으면 그 값, 비워 두었으면 GameBalance 에셋의 값
    float SafeRadius => safeRadius > 0 ? safeRadius : balance.safeRadius;
    int StartZombies => startZombies >= 0 ? startZombies : balance.startZombies;
    int MaxZombies => maxZombies >= 0 ? maxZombies : balance.maxZombies;
    int DogCount => dogCount >= 0 ? dogCount : balance.dogCount;

    Destination dest; // 이 씬의 목적지 줄 (안내문, 늦게 서는 지킴이의 날짜). 표에 없는 씬이면 도시 줄을 쓴다

    GameBalance balance;
    float timeLimit;
    public float TimeLimit => timeLimit; // 이번 탐험의 제한시간(초)

    public float TimeLeft { get; private set; }
    public float Danger => Mathf.Clamp01(1 - TimeLeft / timeLimit); // 0 → 1로 점점 위험해짐
    public bool IsRedNight { get; private set; }
    public float RedNightElapsed { get; private set; }

    // 붉은 밤으로 바뀌기 전 장면 색 (서서히 붉게 섞는다)
    Color baseFog, baseAmbient, baseSky;
    Camera skyCam;
    readonly List<Light> sunLights = new List<Light>();
    readonly List<Color> sunColors = new List<Color>();
    float redNightBlend, redNightTimer, heartbeatVolume;

    readonly List<Zombie> zombies = new List<Zombie>(); // 거리를 돌아다니는 좀비 (최대 수에 포함)
    readonly List<Zombie> others = new List<Zombie>();  // 2층 지킴이·약탈자 (최대 수에 포함하지 않음)
    ZombieSpawnPoint[] zombiePoints;
    AudioSource wind, heartbeat;
    float spawnTimer, distantSoundTimer = 8f, traderHintTimer = -1f, raiderHintTimer = -1f;
    bool warned, ended;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        balance = GameBalance.Data;
        // 첫 좀비 추가 검사도 설정의 '초반 간격'을 따른다. 전에는 30초로 고정돼 zombieSpawnIntervalStart(50초)를 바꿔도 첫 번째만 안 바뀌었다
        // (2026-12-06 점검 12번). 그다음부터는 Update가 초반→막바지 간격 사이에서 정한다
        spawnTimer = balance.zombieSpawnIntervalStart;
        dest = Destinations.Current ?? Destinations.Default;
        // 엔딩 무대 (탈출 실패 연출이 도시를 다시 연다, EndingDirector): 도시 모양만 쓴다.
        // 좀비·들개·약탈자·전리품·날씨·바람 소리·도착 안내를 만들지 않고, 잡상인 노점도 감춘다 (Update는 게임이 끝나 있어 아무것도 안 한다)
        if (EndingRun.Active)
        {
            timeLimit = TimeLeft = 1f;
            foreach (var t in FindObjectsByType<Trader>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            return;
        }
        if (weatherMode == WeatherMode.Random) Weather.Begin(); // 이번 탐험의 날씨 (붉은 밤보다 먼저 적용된다)
        else if (weatherMode != WeatherMode.None)
        {
            // 씬이 날씨를 정해 두었다 (None이면 날씨를 아예 만들지 않는다)
            Weather.Force(weatherMode == WeatherMode.Fog ? WeatherKind.Fog : weatherMode == WeatherMode.Rain ? WeatherKind.Rain : WeatherKind.Clear);
            Weather.Begin();
        }
        timeLimit = Destinations.TimeLimit(Destinations.Current); // 102동은 10분, 도시는 GameBalance 값
        TimeLeft = timeLimit;
        zombiePoints = FindObjectsByType<ZombieSpawnPoint>(FindObjectsSortMode.None);
        int turn = GameManager.Instance.State.Turn;

        foreach (var p in FindObjectsByType<ItemSpawnPoint>(FindObjectsSortMode.None))
        {
            // 놓일 확률 = 자리마다 정한 확률(없으면 itemSpawnChance) × 전체 드롭 배율 itemDropMultiplier (2026-12-06: 1.03)
            float chance = (p.chance > 0 ? p.chance : balance.itemSpawnChance) * Mathf.Max(0f, balance.itemDropMultiplier);
            if (!p.guaranteed && Random.value > chance) continue;
            // 자리가 나올 것을 정해 두었으면 그 가운데 하나 (모르는 id면 예전처럼 뽑는다)
            bool listed = p.items != null && p.items.Length > 0;
            string id = listed ? p.items[Random.Range(0, p.items.Length)] : ItemDatabase.RollLoot(p.outdoor);
            if (listed && (string.IsNullOrEmpty(id) || !ItemDatabase.Items.ContainsKey(id))) id = ItemDatabase.RollLoot(p.outdoor);
            int n = p.amount > 0 ? p.amount : (id == "cloth" || id == "stick") && Random.value < 0.4f ? 2 : 1;
            PickupItem.Spawn(id, n, p.transform.position);
        }

        for (int i = 0; i < StartZombies; i++) SpawnZombie();
        SpawnUpstairsZombies(turn);
        SpawnBoss();
        // 들개도 등장 턴(dog.fromTurn)부터 (2026-12-06 점검: 출발 창은 이 값으로 '나오는 적'을 보여 주는데 생성은 날짜를 보지 않았다)
        if (turn >= balance.dog.fromTurn)
            for (int i = 0; i < DogCount; i++) Spawn(dogPrefab);

        // 약탈자: raider.fromTurn 턴부터, 탐험마다 raiderChance 확률로 1~2명
        if (turn >= balance.raider.fromTurn && Random.value < balance.raiderChance)
        {
            int n = Random.Range(1, 3), spawned = 0;
            for (int i = 0; i < n; i++)
            {
                var r = SpawnZombie(ZombieKind.Raider, false);
                if (r != null) { others.Add(r); spawned++; }
            }
            if (spawned > 0) raiderHintTimer = 12f;
        }

        // 잡상인: traderChance 확률로만 나타난다. 없으면 노점(인물·상자·등불)째로 끈다
        bool traderHere = Random.value < balance.traderChance;
        var traders = FindObjectsByType<Trader>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (!traderHere)
            foreach (var t in traders) t.gameObject.SetActive(false);
        else if (traders.Length > 0) traderHintTimer = 6f;

        wind = MakeLoop(ProceduralAudio.Wind(), 0.35f);
        heartbeat = MakeLoop(ProceduralAudio.Heartbeat(), 0f);
        GameManager.Instance.UI.ShowMessage(dest.Arrival, 5f);
    }

    void StartRedNight(GameManager gm)
    {
        IsRedNight = true;
        CameraMotion.LookUp(1.4f); // 붉은 밤이 오는 순간 하늘을 올려다본다 (연출 중에는 피해 없음)
        TimeLeft = 0;
        baseFog = RenderSettings.fogColor;
        baseAmbient = RenderSettings.ambientLight;
        skyCam = Camera.main;
        if (skyCam != null) baseSky = skyCam.backgroundColor;
        sunLights.Clear();
        sunColors.Clear();
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { sunLights.Add(l); sunColors.Add(l.color); }
        ProceduralAudio.Play2D(ProceduralAudio.Siren(), 0.5f, 0.8f);
        gm.UI.ShowMessage($"붉은 밤이 왔다! 체력이 계속 줄어든다. 어서 {dest.ExitTo} 돌아가자!", 5f);
        heartbeatVolume = 0.7f;
    }

    // 붉은 밤: 4초에 걸쳐 장면이 붉게 물들고, 정해진 간격마다 체력이 준다. 좀비는 계속 가장 많이 나온다
    void UpdateRedNight(GameManager gm, float dt)
    {
        RedNightElapsed += dt;
        redNightBlend = Mathf.Min(1f, redNightBlend + dt / 4f);
        float k = Mathf.SmoothStep(0, 1, redNightBlend);
        var red = new Color(0.32f, 0.03f, 0.02f);
        RenderSettings.fogColor = Color.Lerp(baseFog, red, k);
        RenderSettings.ambientLight = Color.Lerp(baseAmbient, new Color(0.35f, 0.05f, 0.04f) * (0.8f + 0.2f * Mathf.Sin(Time.time * 1.3f)), k);
        if (skyCam != null) skyCam.backgroundColor = Color.Lerp(baseSky, new Color(0.16f, 0.01f, 0.01f), k);
        for (int i = 0; i < sunLights.Count; i++)
            if (sunLights[i] != null) sunLights[i].color = Color.Lerp(sunColors[i], new Color(1f, 0.18f, 0.1f), k);
        gm.UI.SetRedNight(k);

        var b = GameBalance.Data;
        redNightTimer += dt;
        if (redNightTimer >= b.redNightInterval)
        {
            redNightTimer -= b.redNightInterval;
            gm.Damage(b.redNightDamage, "붉은 밤을 끝내 버티지 못했다.");
            ProceduralAudio.Play2D(ProceduralAudio.Heartbeat(), 0.6f, 0.9f);
        }
    }

    void OnDisable()
    {
        // 장면을 닫을 때 붉은 밤 화면을 지운다. GameManager.Instance는 없으면 새로 만들므로 쓰지 않는다 (플레이를 멈출 때 빈 GameManager가 남았다)
        var gm = GameManager.Existing;
        if (gm != null && gm.UI != null) gm.UI.SetRedNight(0);
    }

    AudioSource MakeLoop(AudioClip clip, float volume)
    {
        var src = gameObject.AddComponent<AudioSource>();
        AudioCategory.Tag(src, SoundCategory.Ambient);
        src.clip = clip;
        src.loop = true;
        src.volume = volume;
        src.spatialBlend = 0;
        src.Play();
        return src;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm.IsGameOver || gm.IsTransitioning) return;
        float dt = Time.deltaTime;

        if (!AdminMode.Expedition) TimeLeft -= dt; // 관리자 빌드: 제한시간이 멈춰 붉은 밤이 오지 않는다 (AdminMode)
        if (!warned && TimeLeft <= 60)
        {
            warned = true;
            ProceduralAudio.Play2D(ProceduralAudio.Siren(), 0.35f);
            gm.UI.ShowMessage($"1분 남았다. 서둘러 {dest.ExitTo} 돌아가야 한다!", 4f);
        }
        if (TimeLeft <= 0 && !ended)
        {
            ended = true;
            StartRedNight(gm);
        }
        if (IsRedNight) UpdateRedNight(gm, dt);

        // 잡상인·약탈자가 있다는 힌트 (시작 안내문이 지나간 뒤)
        if (traderHintTimer > 0)
        {
            traderHintTimer -= dt;
            // 다른 알림(도착 안내 뒤의 할 일 완료 등)을 덮지 않게, 떠 있는 알림이 사라진 뒤에 띄운다 (2026-12-06 검수).
            // 그새 방공호로 돌아갔으면 버린다 (이 도시가 아직 열려 있을 때만)
            if (traderHintTimer <= 0)
            {
                var here = this;
                gm.UI.ShowMessageLater("어딘가에서 잡상인의 목소리가 들린다.", 4f, null, () => here != null && Instance == here);
            }
        }
        if (raiderHintTimer > 0)
        {
            raiderHintTimer -= dt;
            if (raiderHintTimer <= 0) RaiderHint(gm);
        }

        // 시간이 갈수록 좀비가 더 자주, 더 많이 나타난다
        spawnTimer -= dt;
        if (spawnTimer <= 0)
        {
            spawnTimer = Mathf.Lerp(balance.zombieSpawnIntervalStart, balance.zombieSpawnIntervalEnd, Danger);
            zombies.RemoveAll(z => z == null || z.IsDead);
            others.RemoveAll(z => z == null || z.IsDead);
            if (zombies.Count < Mathf.RoundToInt(Mathf.Lerp(StartZombies, MaxZombies, Danger))) SpawnZombie();
        }

        // 쫓아오는 적이 가까울수록 심장 소리가 커진다
        var player = PlayerController.Instance;
        float threat = 0;
        if (player != null)
        {
            Vector3 pp = player.transform.position;
            threat = Mathf.Max(Threat(zombies, pp), Threat(others, pp));
            foreach (var a in Animal.All)
                if (a != null && a.IsChasing)
                    threat = Mathf.Max(threat, 1 - Vector3.Distance(a.transform.position, pp) / 20f);
        }
        heartbeatVolume = Mathf.MoveTowards(heartbeatVolume, threat * 0.9f, dt);
        heartbeat.volume = heartbeatVolume;
        heartbeat.pitch = 1 + threat * 0.5f;

        // 멀리서 들려오는 신음 소리
        distantSoundTimer -= dt;
        if (distantSoundTimer <= 0 && player != null)
        {
            distantSoundTimer = Random.Range(10f, 25f) * Mathf.Lerp(1f, 0.5f, Danger);
            // 소리 자리는 도시 내비메시 위(경계벽 안)에서만 고른다 — 맵 끝에서 벽 바깥에서 신음이 들리던 것을 막는다
            Vector3 pos;
            if (!DistantSoundSpot(player.transform.position, out pos)) return;
            // 녹음한 좀비 목소리 (예전 합성음 Groan/Scream은 더 쓰지 않는다)
            var clip = Random.value < 0.25f ? ProceduralAudio.ZombieScream() : ProceduralAudio.ZombieGroan();
            ProceduralAudio.PlayAt(clip, pos + Vector3.up, 0.8f, Random.Range(0.8f, 0.98f), 1f, 60f, SoundCategory.Ambient);
        }
    }

    // 플레이어에서 25~45m 떨어진 무작위 방향 가운데 내비메시(도시 안)에 있는 자리. 여섯 번 안에 못 찾으면 false (이번에는 소리를 내지 않는다)
    static bool DistantSoundSpot(Vector3 from, out Vector3 pos)
    {
        for (int i = 0; i < 6; i++)
        {
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(25f, 45f);
            if (NavMesh.SamplePosition(from + new Vector3(r.x, 0, r.y), out var hit, 6f, NavMesh.AllAreas)) { pos = hit.position; return true; }
        }
        pos = from;
        return false;
    }

    static float Threat(List<Zombie> list, Vector3 playerPos)
    {
        float threat = 0;
        foreach (var z in list)
            if (z != null && z.IsChasing)
                threat = Mathf.Max(threat, 1 - Vector3.Distance(z.transform.position, playerPos) / 20f);
        return threat;
    }

    // 약탈자 쪽에서 고함이 들리고 안내문이 뜬다
    void RaiderHint(GameManager gm)
    {
        var player = PlayerController.Instance;
        var raider = others.Find(z => z != null && !z.IsDead && z.Kind == ZombieKind.Raider);
        if (player == null || raider == null) return;
        gm.UI.ShowMessage("멀리서 사람의 고함 소리가 들린다. 약탈자가 있다.", 4f);
        var dir = raider.transform.position - player.transform.position;
        var pos = player.transform.position + Vector3.ClampMagnitude(dir, 30f) + Vector3.up;
        ProceduralAudio.PlayAt(ProceduralAudio.RaiderShout(), pos, 0.7f, Random.Range(0.95f, 1.05f), 1f, 60f, SoundCategory.Enemy);
    }

    // 지금 턴에 나올 수 있는 종류 중에서 가중치로 고른다
    ZombieKind PickKind(int turn)
    {
        // 일반 감염자도 등장 턴(zombie.fromTurn)을 따른다 (2026-12-06 점검). 아무 종류도 나올 날이 아니면 아래에서 일반 감염자로 돌아간다
        float wN = turn >= balance.zombie.fromTurn ? normalWeight : 0;
        float wL = turn >= balance.leatherZombie.fromTurn ? leatherWeight : 0;
        float wR = turn >= balance.rangedZombie.fromTurn ? rangedWeight : 0;
        float wH = turn >= balance.heavyZombie.fromTurn ? heavyWeight : 0;
        float r = Random.value * (wN + wL + wR + wH);
        if ((r -= wL) < 0) return ZombieKind.Leather;
        if ((r -= wR) < 0) return ZombieKind.Ranged;
        if ((r -= wH) < 0) return ZombieKind.Heavy;
        return ZombieKind.Normal;
    }

    void SpawnZombie() => SpawnZombie(PickKind(GameManager.Instance.State.Turn), true);

    Zombie SpawnZombie(ZombieKind kind, bool counted)
    {
        var go = Spawn(zombiePrefab);
        if (go == null) return null;
        var z = go.GetComponent<Zombie>();
        if (z == null) return null;
        z.Configure(kind);
        if (counted) zombies.Add(z);
        return z;
    }

    // 2층 좀비 자리마다 upstairsFill 확률로 좀비를 미리 세워 둔다 (반드시 나오지는 않는다. 기본 시작 좀비와 별개로, 전리품을 지킨다)
    void SpawnUpstairsZombies(int turn)
    {
        if (zombiePrefab == null) return;
        var points = new List<ZombieSpawnPoint>();
        foreach (var p in zombiePoints)
            if (p != null && p.upstairs) points.Add(p);
        var player = PlayerController.Instance;
        foreach (var point in points)
        {
            if (point.tier > 0 && turn < dest.LateTierTurn) continue; // 늦게 서는 지킴이 (도시에는 tier 0뿐이라 그대로다)
            // 반드시 서는 자리(guaranteed)는 비율도 안전 거리도 따지지 않고, 자리가 보는 쪽을 보고 선다
            if (!point.guaranteed && Random.value >= upstairsFill) continue;
            var pos = point.transform.position;
            if (!point.guaranteed && player != null && Vector3.Distance(pos, player.transform.position) < SafeRadius * 0.5f) continue;
            // 반경을 작게 잡아야 아래층 바닥에 붙지 않는다
            if (!NavMesh.SamplePosition(pos, out var hit, 1f, NavMesh.AllAreas)) continue;
            var rot = point.guaranteed ? Quaternion.Euler(0, point.transform.eulerAngles.y, 0) : Quaternion.Euler(0, Random.Range(0, 360f), 0);
            if (point.kind == SpawnKind.Dog)
            {
                if (dogPrefab != null) Instantiate(dogPrefab, hit.position, rot);
                continue;
            }
            var go = Instantiate(zombiePrefab, hit.position, rot);
            var z = go.GetComponent<Zombie>();
            if (z == null) continue;
            z.Configure(point.kind == SpawnKind.Any ? PickKind(turn) : Forced(point.kind));
            z.SetGuardPoint(hit.position);
            others.Add(z);
        }
    }

    // 102동 보스 (2026-11-28, 사용자 "갈 때마다 한 명 무작위" 기본안): 옥상 통신 중계기함 앞을 지킨다.
    // 소방관·관리소장·통신 수리공 가운데 지난번과 다른 하나 (기록은 목적지 기록 lastBoss에 저장). 쓰러뜨리면 보스마다 정해진 보상을 남긴다 (Zombie.BossLootFor)
    static readonly ZombieKind[] Bosses = { ZombieKind.BossFire, ZombieKind.BossChief, ZombieKind.BossTech };
    public Zombie Boss { get; private set; }

    void SpawnBoss()
    {
        if (dest != Destinations.Apt102 || zombiePrefab == null) return;
        var room = BossRoom.Instance;
        var cache = room != null && room.cache != null ? room.cache : FindFirstObjectByType<LootCache>();
        if (cache == null) return;
        var rec = GameManager.Instance.State.Record(dest.Id);
        var pool = new List<ZombieKind>();
        foreach (var k in Bosses) if (k.ToString() != rec.lastBoss) pool.Add(k);
        var kind = pool[Random.Range(0, pool.Count)];
        // 옥탑 기계실이 있으면 방이 정한 자리, 없으면 중계기함 앞 4 m쯤 (같은 층 바닥에 붙게 반경을 작게). 어느 쪽이든 상자를 등진다
        var front = room != null && room.bossSpot != null ? room.bossSpot.position : cache.transform.position + cache.transform.forward * 4f;
        if (!NavMesh.SamplePosition(front, out var hit, 2f, NavMesh.AllAreas) && !NavMesh.SamplePosition(cache.transform.position, out hit, 3f, NavMesh.AllAreas)) return;
        var look = hit.position - cache.transform.position; look.y = 0;
        var go = Instantiate(zombiePrefab, hit.position, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity);
        var z = go.GetComponent<Zombie>();
        if (z == null) { Destroy(go); return; }
        z.Configure(kind);
        z.SetGuardPoint(hit.position);
        others.Add(z);
        Boss = z;
        rec.lastBoss = kind.ToString();
        if (room != null) room.Register(z);
        else cache.guard = null; // 방이 없는 예전 씬은 예전처럼 늘 열 수 있다
    }

    // 자리가 정해 둔 종류 (Any·Dog는 여기까지 오지 않는다)
    static ZombieKind Forced(SpawnKind kind)
    {
        switch (kind)
        {
            case SpawnKind.Leather: return ZombieKind.Leather;
            case SpawnKind.Ranged: return ZombieKind.Ranged;
            case SpawnKind.Heavy: return ZombieKind.Heavy;
            case SpawnKind.Raider: return ZombieKind.Raider;
            default: return ZombieKind.Normal;
        }
    }

    GameObject Spawn(GameObject prefab)
    {
        if (prefab == null || zombiePoints.Length == 0) return null;
        var player = PlayerController.Instance;
        // 도시가 아닌 맵은 자리 대부분이 지킴이 몫이라 (102동은 21곳 중 15곳) 열두 번으로는 바깥 자리를 한 번도 못 뽑을 때가 있다.
        // 그런 맵에서만 더 여러 번 뽑는다. 도시는 열두 번 그대로다 (난수를 뽑는 횟수가 달라지면 안 된다)
        int tries = dest != null && dest != Destinations.City ? 48 : 12;
        for (int attempt = 0; attempt < tries; attempt++)
        {
            var point = zombiePoints[Random.Range(0, zombiePoints.Length)];
            // 2층 자리는 지킴이 좀비 몫이다 (거리 좀비·들개는 바깥에서 나온다)
            if (point.upstairs) continue;
            var p = point.transform.position;
            if (player != null && Vector3.Distance(p, player.transform.position) < SafeRadius) continue;
            if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
            return Instantiate(prefab, hit.position, Quaternion.Euler(0, Random.Range(0, 360f), 0));
        }
        return null;
    }
}
