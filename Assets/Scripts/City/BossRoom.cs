using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 102동 보스 방 = 옥탑 기계실 (2026-12-01, 사용자 "보스전 진입식으로 해서 다른 공간으로 이동", "옥탑 기계실", "상자를 보스 방 안으로",
// "나갈수 있도록 하되 보스전은 매번 초기화").
// 옥상 남쪽 끝의 철문을 열면 화면이 어두워졌다가 기계실 안으로, 안의 철문으로 다시 옥상으로 나온다 (같은 높이의 먼 곳에 지은 방이라 떨어짐 판정이 없다).
// 싸움은 웨이브 셋 (사용자 12-01): 1웨이브 감염자 둘 → 2웨이브 원거리 감염자 셋 (공격 속도 75%) → 3웨이브 보스. 앞 웨이브를 다 쓰러뜨리면 5초 쉬고 다음.
// 쉬는 5초 동안 체력이 15 차오른다 (사용자 12-01 "웨이브 사이 회복하되 3초 말고 5초": 잘 피하는 대본으로도 통신 수리공 판은 회복 없이 128을 받았다).
// 나가면 남은 놈은 사라지고, 다시 들어오면 1웨이브부터 (보스는 처음 체력). 보스를 쓰러뜨렸으면 더는 아무것도 나오지 않는다.
// 웨이브 놈은 아무것도 떨어뜨리지 않는다 (드나들며 되풀이해 줍지 못하게). 통신 중계기함은 방 안쪽 벽에 있고, 보스가 살아 있으면 뜯을 수 없다 (LootCache.guard)
public class BossRoom : MonoBehaviour
{
    public static BossRoom Instance { get; private set; }

    public Transform outsideSpot; // 옥상 철문 앞 (나오면 여기, 철문을 등진다)
    public Transform insideSpot;  // 기계실 철문 안쪽 (들어가면 여기)
    public Transform bossSpot;    // 보스가 서는 자리 (중계기함 앞)
    public Transform[] waveSpots; // 1웨이브 0·1, 2웨이브 2·3·4
    public LootCache cache;

    public Zombie Boss { get; private set; }
    public bool PlayerInside { get; private set; }
    public int Wave { get; private set; } // 0 = 아직 (또는 밖), 1·2 = 감염자 웨이브, 3 = 보스
    public bool Cleared => Boss != null && Boss.IsDead;

    const float FadeSeconds = 0.35f, FirstWaveDelay = 1.5f, WaveRest = 5f;
    const float RestHeal = 15f; // 웨이브 사이 쉬는 동안 차오르는 체력 (5초에 걸쳐 고르게)
    const float WaveRangedAttackSpeed = 0.75f; // 사용자 12-01 "보스전 한정으로 원거리 공격자의 공격속도 75%"
    static readonly ZombieKind[][] Waves =
    {
        new[] { ZombieKind.Normal, ZombieKind.Normal },
        new[] { ZombieKind.Ranged, ZombieKind.Ranged, ZombieKind.Ranged },
    };

    readonly List<Zombie> waveZombies = new List<Zombie>();
    float nextWaveAt = -1f, bossAlertAt = -1f;
    bool busy, clearedTold;
    AudioSource hum; // 기계실 안에 있는 동안 낮게 웅웅거리는 기계 소리 (Interact/machine_hum_loop, 2026-12-03)
    const float HumVolume = 0.3f;

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    // CityDirector가 보스를 지은 뒤 알려 준다. 보스는 3웨이브까지 숨어 있다
    public void Register(Zombie boss)
    {
        Boss = boss;
        if (cache != null) cache.guard = boss;
        if (boss != null && !PlayerInside) boss.gameObject.SetActive(false);
    }

    public bool Busy => busy;

    public void Enter() { if (!busy) StartCoroutine(Move(true)); }
    public void Leave() { if (!busy) StartCoroutine(Move(false)); }

    IEnumerator Move(bool inside)
    {
        var gm = GameManager.Instance;
        var pc = PlayerController.Instance;
        if (gm == null || pc == null) yield break;
        busy = true;
        // 무거운 철문이 열리고 닫히는 녹음 (Interact/steel_door, 2026-12-03). 없으면 예전 문 쾅 소리
        var door = EffectAudio.Interact("steel_door");
        if (door != null) ProceduralAudio.PlayAt(door, pc.transform.position, 0.7f, Random.Range(0.95f, 1.03f));
        else ProceduralAudio.PlayAt(ProceduralAudio.DoorSlam(), pc.transform.position, 0.7f, 0.85f);
        yield return gm.UI.Fade(1f, FadeSeconds);

        // 들어갈 때도 나갈 때도 싸움을 처음으로 되돌린다 (보스를 쓰러뜨렸으면 그대로)
        ResetFight();
        var to = inside ? insideSpot : outsideSpot;
        if (to != null)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false; // 켜 둔 채로는 자리를 옮겨도 CharacterController가 제자리로 되돌린다
            pc.transform.SetPositionAndRotation(to.position, Quaternion.Euler(0, to.eulerAngles.y, 0));
            if (cc != null) cc.enabled = true;
        }
        PlayerInside = inside;
        if (inside && !Cleared && Boss != null) nextWaveAt = Time.time + FirstWaveDelay + FadeSeconds;
        yield return null; // 한 프레임 쉬어 카메라·그림자가 새 자리를 따라온 뒤에 밝힌다
        yield return gm.UI.Fade(0f, FadeSeconds);
        if (inside && !Cleared && Boss != null) gm.UI.ShowMessage("기계실 안 어둠 속에서 무언가 움직인다.", 2.5f);
        busy = false;
    }

    // 남은 웨이브 놈은 없애고, 보스는 처음 자리·처음 체력으로 돌려 숨긴다
    void ResetFight()
    {
        foreach (var z in waveZombies)
            if (z != null && !z.IsDead) Destroy(z.gameObject);
        waveZombies.Clear();
        Wave = 0;
        nextWaveAt = -1f;
        bossAlertAt = -1f;
        if (Boss != null && !Boss.IsDead)
        {
            if (bossSpot != null)
            {
                Boss.gameObject.SetActive(true); // 내비 에이전트가 켜진 채로 자리를 옮긴다
                Boss.ResetToSpot(bossSpot.position, bossSpot.rotation);
            }
            Boss.gameObject.SetActive(false);
        }
    }

    // 기계실 웅웅 소리: 안에 있는 동안 서서히 커지고, 나오면 서서히 줄어 멈춘다 (2D, 환경음 음량을 따른다)
    void UpdateHum()
    {
        if (hum == null)
        {
            if (!PlayerInside) return;
            var clip = EffectAudio.Interact("machine_hum_loop");
            if (clip == null) return;
            hum = gameObject.AddComponent<AudioSource>();
            AudioCategory.Tag(hum, SoundCategory.Ambient);
            hum.clip = clip;
            hum.loop = true;
            hum.playOnAwake = false;
            hum.spatialBlend = 0f;
            hum.volume = 0f;
        }
        // AudioCategory가 종류 음량을 곱하므로 기준 음량은 따로 둔다
        float target = PlayerInside ? HumVolume : 0f;
        float current = hum.isPlaying ? humLevel : 0f;
        humLevel = Mathf.MoveTowards(current, target, Time.deltaTime / 1.2f * HumVolume);
        if (humLevel > 0.001f && !hum.isPlaying) hum.Play();
        hum.volume = humLevel;
        if (humLevel <= 0.001f && hum.isPlaying) hum.Stop();
    }
    float humLevel;

    void Update()
    {
        UpdateHum();
        if (!PlayerInside || busy || Boss == null) return;
        if (Cleared)
        {
            if (!clearedTold)
            {
                clearedTold = true;
                GameManager.Instance?.UI.ShowMessage("기계실이 조용해졌다. 통신 중계기함을 뜯을 수 있다.", 3f);
                PlaySting("wave_clear", 0.6f); // 싸움이 끝났다
            }
            return;
        }
        if (nextWaveAt > 0f)
        {
            // 1·2웨이브 뒤 쉬는 동안 체력이 고르게 차오른다 (처음 들어와 1웨이브를 기다리는 동안은 아니다)
            var gm = GameManager.Instance;
            if (Wave >= 1 && gm != null && gm.State != null && gm.State.Health > 0f)
                gm.State.Health = Mathf.Min(gm.State.MaxHealth, gm.State.Health + RestHeal / WaveRest * Time.deltaTime);
            if (Time.time >= nextWaveAt) StartWave(Wave + 1);
            return;
        }
        // 보스가 스스로 플레이어를 알아보지 못했으면 (물탱크·기둥 뒤) 1.2초 뒤에 쫓게 한다
        if (bossAlertAt > 0f && Time.time >= bossAlertAt)
        {
            bossAlertAt = -1f;
            var pc = PlayerController.Instance;
            if (!Boss.IsChasing && pc != null) Boss.Alert(pc.transform.position);
        }
        // 1·2웨이브를 다 쓰러뜨렸으면 3초 쉬고 다음
        if (Wave >= 1 && Wave <= Waves.Length && AllDown())
        {
            nextWaveAt = Time.time + WaveRest;
            GameManager.Instance?.UI.ShowMessage("숨을 고른다… " + (Wave == Waves.Length ? "기계 뒤에서 묵직한 발소리가 다가온다." : "어둠 속에서 또 무언가 기어 나온다."), 3f);
            PlaySting("wave_clear", 0.6f); // 웨이브를 다 쓰러뜨렸다 → 쉬는 시간 (2026-12-03)
            // 글대로 보스 자리 쪽에서 묵직한 발소리가 한 번 울린다 (Action/boss_step)
            var step = Wave == Waves.Length && bossSpot != null ? EffectAudio.Action("boss_step") : null;
            if (step != null) ProceduralAudio.PlayAt3D(step, bossSpot.position, 0.7f, 0.9f);
        }
    }

    // 웨이브 시작·끝 알림 음 (Interact/wave_start·wave_clear, 2026-12-03). 2D, 녹음이 없으면 예전처럼 소리 없이
    static void PlaySting(string key, float volume)
    {
        var c = EffectAudio.Interact(key);
        if (c != null) ProceduralAudio.Play2D(c, volume);
    }

    bool AllDown()
    {
        foreach (var z in waveZombies)
            if (z != null && !z.IsDead) return false;
        return true;
    }

    void StartWave(int wave)
    {
        nextWaveAt = -1f;
        Wave = wave;
        var player = PlayerController.Instance;
        var target = player != null ? player.transform.position : (insideSpot != null ? insideSpot.position : transform.position);
        if (wave > Waves.Length)
        {
            // 3웨이브: 보스. 곧장 쫓게 하지 않고 스스로 플레이어를 알아보게 둔다: 처음 알아볼 때 보스 등장 연출(Zombie → CameraMotion.Cinematic, 이름)이 나온다
            Boss.gameObject.SetActive(true);
            if (bossSpot != null) Boss.ResetToSpot(bossSpot.position, bossSpot.rotation);
            bossAlertAt = Time.time + 1.2f;
            return;
        }
        var prefab = CityDirector.Instance != null ? CityDirector.Instance.zombiePrefab : null;
        if (prefab == null || waveSpots == null || waveSpots.Length == 0) { StartWave(Waves.Length + 1); return; }
        var kinds = Waves[wave - 1];
        int first = 0;
        for (int w = 0; w < wave - 1; w++) first += Waves[w].Length;
        int made = 0;
        for (int i = 0; i < kinds.Length; i++)
        {
            var spot = waveSpots[Mathf.Min(first + i, waveSpots.Length - 1)];
            if (spot == null || !NavMesh.SamplePosition(spot.position, out var hit, 1.5f, NavMesh.AllAreas)) continue;
            var go = Instantiate(prefab, hit.position, spot.rotation);
            var z = go.GetComponent<Zombie>();
            if (z == null) { Destroy(go); continue; }
            z.Configure(kinds[i]);
            z.noLoot = true;
            if (kinds[i] == ZombieKind.Ranged) z.attackSpeed = WaveRangedAttackSpeed;
            z.SetGuardPoint(hit.position);
            z.Alert(target);
            waveZombies.Add(z);
            made++;
        }
        if (made == 0) { StartWave(Waves.Length + 1); return; } // 하나도 세우지 못했으면 바로 보스
        PlaySting("wave_start", 0.6f); // 1·2웨이브가 나온다 (보스 웨이브는 이름 카드의 소리가 맡는다)
    }
}
