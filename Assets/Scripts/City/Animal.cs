using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 들개: 떠돌다가 플레이어를 보거나 들으면 으르렁거리며 경고한 뒤 달려들어 문다.
// 수치(피·데미지·속도·공격 간격)는 GameBalance.dog. 죽이면 가죽 1개와 고기 1개를 떨어뜨린다.
// 소리(짖기·으르렁·깨갱·낑낑·킁킁·무는 으르렁)는 DogAudio가 녹음을 고르고(없으면 코드 합성), 12-03부터 발소리·헐떡임·이빨 딱·죽음·물러남 낑낑도 녹음으로 낸다.
// 죽으면 관절이 풀려 옆으로 힘없이 쓰러지고(Ragdoll), 핏자국이 번지며, 잠시 뒤 어두워지면서 가라앉아 사라진다(Gore)
[RequireComponent(typeof(NavMeshAgent))]
public class Animal : MonoBehaviour, IDamageable
{
    public static readonly List<Animal> All = new List<Animal>();

    // 다리 관절 (Awake에서 몸을 지을 때 채운다: 앞왼·앞오·뒤왼·뒤오의 위·아래)
    public Transform[] legs;
    Transform[] knees;
    Transform head, jaw, neck, tail, body;
    Vector3 neckRest; // 목 관절의 쉬는 자리 (몸마다 다르다: 예전 관 몸 (0, 0.05, 0.3), Tripo 개는 목 뼈 자리)
    CharacterRig rig;
    Vector3 modelRest; // 몸 전체(Model)의 쉬는 자리 — 물 때 앞으로 튀어 나간다
    float biteT = -1;  // 물기 동작이 시작된 뒤 지난 시간 (-1 = 안 무는 중)
    // 눈이 빛나는 재질의 원본 (빌드에 발광 셰이더가 들어가게 프리팹이 들고 있는다)
    public Material eyeTemplate;
    public float walkSpeed = 1.2f;
    [Tooltip("시야(m)")]
    public float sightRange = 14f;
    [Tooltip("플레이어 소음 1당 들리는 거리(m)")]
    public float hearingRange = 9f;
    public float biteRange = 1.3f;
    [Tooltip("달려들기 전에 으르렁거리며 경고하는 시간(초)")]
    public float warnTime = 1.4f;
    [Tooltip("한 마리가 달려들면 이 거리 안의 들개도 따라온다")]
    public float packRadius = 15f;

    enum State { Roam, Warn, Chase, Dead }

    State state;
    NavMeshAgent agent;
    AudioSource voice;
    EnemyStats stats;
    PlayerFlashlight playerLight;
    HitFlash flash;
    float health, wanderTimer, warnTimer, biteTimer, barkTimer, repathTimer, staggerTimer, lostTimer, animPhase, lunge, hitReact;
    float hitStun, hitSlow; // 맞고 굳은 시간, 그 뒤 느려지는 시간 (GameBalance.enemyHit*)
    float provokeCooldown; // 경고하다 물러난 뒤 다시 으르렁거리기까지 쉬는 시간
    float snuffleTimer;    // 배회하며 킁킁거리는 사이
    AudioSource feet, pant; // 12-03 녹음: 발소리, 쫓아올 때 헐떡임(반복)
    float stepDistance, pantLevel; // 발소리 사이 걸은 거리, 헐떡임 크기(0~1, 추격 상태에 따라 서서히)

    public bool IsDead => state == State.Dead;
    public float Health => health;                                    // 남은 체력 (HUD 체력바)
    public float MaxHealth => stats != null ? stats.health : 1f;
    public string DisplayName => stats != null ? stats.displayName : "들개";
    public bool IsChasing => state == State.Chase;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        stats = GameBalance.Data.dog;
        health = stats.health;
        // 발소리 (좀비 발소리처럼 걸은 거리마다), 헐떡임 반복음 (쫓아올 때만 서서히 커진다).
        // 소리 셋을 먼저 다 붙이고 Setup3D를 부른다 (Setup3D가 붙이는 AudioLowPassFilter 뒤에 AudioSource를 더하면 'Only custom filters can be played' 오류)
        voice = gameObject.AddComponent<AudioSource>();
        feet = gameObject.AddComponent<AudioSource>();
        pant = gameObject.AddComponent<AudioSource>();
        ProceduralAudio.Setup3D(voice, 36f, 64);
        ProceduralAudio.Setup3D(feet, 24f, 150);
        ProceduralAudio.Setup3D(pant, 22f, 120);
        pant.loop = true;
        pant.volume = 0;
        // 디자인 시트의 들개 몸을 짓는다 (예전 상자 모양 몸은 지운다)
        if (eyeTemplate != null) ProcTex.GlowTemplate = eyeTemplate;
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var c = transform.GetChild(i);
            if (c.name != "Model" && c.GetComponent<Renderer>() != null || c.name.StartsWith("Leg")) Destroy(c.gameObject);
        }
        rig = CharacterModels.Build(transform, FigureKind.Dog);
        legs = rig.Legs;
        knees = rig.Knees;
        head = rig.Head;
        jaw = rig.Jaw;
        neck = rig.Neck;
        if (neck != null) neckRest = neck.localPosition;
        if (rig.Model != null) modelRest = rig.Model.localPosition;
        tail = rig.Tail;
        body = rig.Body;
        flash = HitFlash.For(gameObject, rig.Renderers);
        animPhase = Random.value * 10;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        if (state == State.Dead) return;
        float dt = Time.deltaTime;
        UpdatePant(dt);
        var player = PlayerController.Instance;
        if (player == null || GameManager.Instance.IsGameOver || !agent.isOnNavMesh) { Animate(dt); return; }
        // 맞고 굳은 동안은 움직임·물기 간격·몸짓이 모두 멈춘다
        if (hitStun > 0)
        {
            hitStun -= dt;
            agent.isStopped = true;
            return;
        }

        float danger = CityDirector.Instance != null ? CityDirector.Instance.Danger : 0;
        Vector3 playerPos = player.transform.position;
        float dist = Vector3.Distance(transform.position, playerPos);
        staggerTimer -= dt;
        biteTimer -= dt;
        repathTimer -= dt;
        agent.isStopped = staggerTimer > 0 || state == State.Warn;

        switch (state)
        {
            case State.Roam:
                Roam(dt);
                provokeCooldown -= dt;
                if (dist < 50f && provokeCooldown <= 0 && Notices(player, dist)) Provoke(warnTime);
                break;

            case State.Warn:
                // 머리를 낮추고 으르렁거리며 노려본다. 그 사이 멀리 물러나면 쫓아오지 않는다
                FaceTowards(playerPos);
                warnTimer -= dt;
                if (dist > SightRange(player) * 1.3f) { state = State.Roam; provokeCooldown = 3f; Whimper(0.6f); } // 12-03: 물러나며 낑낑
                else if (warnTimer <= 0) StartChase();
                break;

            case State.Chase:
                agent.speed = GameBalance.Data.ToMetersPerSecond(stats.speed) * EnemyPace.DogMultiplier() * (1 + 0.2f * danger); // 턴이 지날수록 원래 속도에 가까워진다
                if (repathTimer <= 0) { agent.SetDestination(playerPos); repathTimer = 0.2f; }
                if (dist < biteRange + 0.5f) FaceTowards(playerPos);
                if (dist < biteRange && biteTimer <= 0 && staggerTimer <= 0 && Mathf.Abs(playerPos.y - transform.position.y) < 1.2f) Bite(playerPos, danger);
                // 오래 놓치거나 너무 멀어지면 포기한다
                lostTimer = Sees(player, dist, 360f) ? 0 : lostTimer + dt;
                if (lostTimer > 8f || dist > 40f) { state = State.Roam; wanderTimer = 0; Whimper(0.55f); } // 12-03: 쫓다 포기하며 낑낑
                barkTimer -= dt;
                if (barkTimer <= 0) { barkTimer = Random.Range(1.2f, 2.8f); Bark(1f, Random.Range(0.9f, 1.15f)); }
                break;
        }
        // 굳었다 풀린 뒤 다시 움직일 때 잠깐 느리다
        if (hitSlow > 0 && staggerTimer <= 0)
        {
            hitSlow -= dt;
            agent.speed *= GameBalance.Data.enemyHitSlow;
        }
        Steps(dt, dist);
        Animate(dt);
    }

    // 발소리 (12-03 녹음 dog_step): 좀비 Footsteps처럼 걸은 거리마다. 달릴 땐 보폭이 길고 소리가 크다. 녹음이 없으면 조용히(예전처럼)
    void Steps(float dt, float dist)
    {
        float speed = agent.enabled ? agent.velocity.magnitude : 0;
        if (speed < 0.15f || dist > 26f) return;
        bool running = speed > 2.5f;
        stepDistance += speed * dt;
        if (stepDistance < (running ? 1.1f : 0.5f)) return; // 달릴 땐 네 발이 한 번에 묻히게 성기게 (검토 12-03: 초당 7~8번)
        stepDistance = 0;
        // 웅덩이를 밟으면 첨벙 (물결·물방울은 PuddleFx)
        if (PuddleFx.Step(transform.position, running ? 0.6f : 0.35f, false))
        {
            feet.pitch = Random.Range(1.05f, 1.25f);
            feet.PlayOneShot(ProceduralAudio.Splash(), running ? 0.6f : 0.35f);
            return;
        }
        var step = DogAudio.Step();
        if (step == null) return;
        feet.pitch = Random.Range(0.9f, 1.1f);
        feet.PlayOneShot(step, running ? 0.6f : 0.4f);
    }

    // 헐떡임 (12-03 녹음 dog_pant, 반복): 쫓는 동안 서서히 커지고, 추격이 끝나면 서서히 잦아든다
    void UpdatePant(float dt)
    {
        if (pant == null) return;
        bool want = state == State.Chase && !(GameManager.Instance != null && GameManager.Instance.IsGameOver);
        pantLevel = Mathf.MoveTowards(pantLevel, want ? 1f : 0f, dt * (want ? 1.2f : 0.5f));
        if (pantLevel > 0.01f)
        {
            if (!pant.isPlaying)
            {
                var clip = DogAudio.Pant();
                if (clip == null) { pantLevel = 0; return; }
                pant.clip = clip;
                pant.pitch = Random.Range(0.92f, 1.08f);
                pant.time = Random.Range(0f, clip.length * 0.9f); // 무리의 헐떡임이 한꺼번에 겹치지 않게
                pant.Play();
            }
            pant.volume = pantLevel * 0.5f;
        }
        else if (pant.isPlaying) pant.Stop();
    }

    // 낑낑 (12-03 녹음 dog_whimper): 경고하다 물러나거나 쫓다 포기할 때. 녹음이 없으면 예전처럼 조용히
    void Whimper(float volume)
    {
        var c = DogAudio.Whimper();
        if (c == null) return;
        voice.pitch = Random.Range(0.92f, 1.08f);
        voice.PlayOneShot(c, volume);
    }

    void Roam(float dt)
    {
        agent.speed = walkSpeed;
        // 가끔 코를 킁킁거린다 (가까이 있을 때만 들린다)
        snuffleTimer -= dt;
        if (snuffleTimer <= 0)
        {
            snuffleTimer = Random.Range(7f, 16f);
            voice.pitch = Random.Range(0.9f, 1.1f);
            voice.PlayOneShot(DogAudio.Snuffle(), 0.55f);
        }
        wanderTimer -= dt;
        if (wanderTimer > 0) return;
        wanderTimer = Random.Range(4f, 9f);
        var r = Random.insideUnitCircle * 8f;
        if (NavMesh.SamplePosition(transform.position + new Vector3(r.x, 0, r.y), out var hit, 3f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
    }

    bool Notices(PlayerController p, float dist)
    {
        if (Sees(p, dist, 140f)) return true;
        return p.Noise > 0 && dist < hearingRange * p.Noise;
    }

    // 앉으면 덜 보이고, 손전등을 켜면 멀리서도 보인다
    float SightRange(PlayerController p)
    {
        float range = sightRange;
        if (p.IsCrouching) range *= 0.6f;
        if (playerLight == null) playerLight = p.GetComponent<PlayerFlashlight>();
        if (playerLight != null && playerLight.IsOn) range *= GameBalance.Data.flashlightVisibility;
        return range;
    }

    bool Sees(PlayerController p, float dist, float fov)
    {
        if (dist > SightRange(p)) return false;
        // 눈은 콜라이더 바깥(주둥이 쪽)에서 본다
        Vector3 eye = transform.position + Vector3.up * 0.72f + transform.forward * 0.55f;
        Vector3 target = p.cameraRoot.position;
        if (dist > 2f && Vector3.Angle(transform.forward, target - eye) > fov * 0.5f) return false;
        if (Physics.Linecast(eye, target, out var hit, ~0, QueryTriggerInteraction.Ignore))
            return hit.transform == p.transform || hit.transform.IsChildOf(p.transform);
        return true;
    }

    // 으르렁거리며 경고를 시작한다 (delay초 뒤 달려든다)
    void Provoke(float delay)
    {
        if (state != State.Roam) return;
        state = State.Warn;
        warnTimer = delay;
        if (agent.isOnNavMesh && agent.hasPath) agent.ResetPath();
        voice.pitch = Random.Range(0.9f, 1.1f);
        voice.PlayOneShot(DogAudio.Growl(Random.Range(0, 2)), 1f);
    }

    void StartChase()
    {
        if (state == State.Chase || state == State.Dead) return;
        state = State.Chase;
        lostTimer = 0;
        barkTimer = Random.Range(1f, 2f);
        Bark(1f, Random.Range(0.9f, 1.15f));
        // 무리의 다른 들개도 잠깐 으르렁거린 뒤 따라온다
        foreach (var other in All)
            if (other != this && Vector3.Distance(other.transform.position, transform.position) < packRadius)
                other.Provoke(Random.Range(0.5f, 0.9f));
    }

    void Bite(Vector3 playerPos, float danger)
    {
        biteTimer = stats.attackDelay;
        lunge = 1;
        biteT = 0;
        voice.pitch = Random.Range(0.9f, 1.1f);
        voice.PlayOneShot(DogAudio.Snarl(), 0.9f);
        voice.PlayOneShot(DogAudio.BiteSnap(), 1f); // 12-03: 녹음된 이빨 딱 (없으면 예전 합성 Snap)
        ProceduralAudio.PlayAt(ProceduralAudio.Hit(), playerPos, 0.6f, 1.1f);
        // 12-03: 문 채로 고개를 흔들며 살을 물어뜯는 소리 (예전엔 맞는 소리뿐)
        var tear = EffectAudio.Action("bite_tear");
        if (tear != null) ProceduralAudio.PlayAt(tear, playerPos + Vector3.up * 0.9f, 0.7f, Random.Range(0.95f, 1.08f));
        UIManager.LastHitFrom = transform.position;
        // 물린 자리에서 피가 개 쪽으로 튄다
        var bitePoint = Vector3.Lerp(head != null ? head.position : transform.position, playerPos + Vector3.up * 0.9f, 0.6f);
        HitEffects.Blood(bitePoint, (transform.position - playerPos).normalized + Vector3.up * 0.3f, 7);
        GameManager.Instance.Damage(stats.damage * EnemyPace.DamageMultiplier() * (1 + 0.2f * danger), "들개에게 물어뜯겼다.");
    }

    void Bark(float volume, float pitch)
    {
        voice.pitch = pitch;
        voice.PlayOneShot(DogAudio.Bark(Random.Range(0, 3)), volume);
    }

    void FaceTowards(Vector3 pos)
    {
        var dir = pos - transform.position;
        dir.y = 0;
        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 400 * Time.deltaTime);
    }

    // 플레이어가 휘두른 순간 (피해는 무기가 닿을 때 TakeDamage): 예전에 누른 순간 맞던 것과 같게 그 자리에서 멈칫해 물지 못한다
    public void Brace(float seconds)
    {
        if (state == State.Dead) return;
        staggerTimer = Mathf.Max(staggerTimer, seconds + 0.05f);
        if (agent.isOnNavMesh) agent.velocity = Vector3.zero;
    }

    // direction이 0이면 불에 타는 것처럼 계속 받는 피해: 움찔하거나 밀리지 않는다
    public void TakeDamage(float amount, Vector3 direction)
    {
        if (state == State.Dead) return;
        health -= amount;
        bool dot = direction == Vector3.zero;
        if (!dot)
        {
            staggerTimer = 0.35f;
            hitReact = 1;
            hitStun = GameBalance.Data.enemyHitStun;
            hitSlow = GameBalance.Data.enemyHitSlowSeconds;
            if (agent.isOnNavMesh) agent.velocity = Vector3.zero;
            if (agent.isOnNavMesh) agent.Move(new Vector3(direction.x, 0, direction.z).normalized * 0.4f);
            if (flash != null) flash.Flash(HitFlash.HitColor);
        }
        if (!dot || Random.value < 0.4f) // 깨갱
        {
            voice.pitch = Random.Range(0.9f, 1.1f);
            voice.PlayOneShot(DogAudio.Yelp(), dot ? 0.7f : 1f);
        }
        if (health <= 0)
        {
            StartCoroutine(Die());
            return;
        }
        StartChase(); // 경고 중이든 배회 중이든 맞으면 바로 달려든다
    }

    IEnumerator Die()
    {
        state = State.Dead;
        GameManager.Instance.NoteKill(true);
        agent.enabled = false;
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        if (flash != null) flash.enabled = false;
        voice.Stop();
        if (pant != null) pant.Stop();
        voice.pitch = Random.Range(0.92f, 1.05f);
        voice.PlayOneShot(DogAudio.Death(), 0.9f); // 12-03: 죽을 때 비명 녹음 (없으면 예전처럼 깨갱)
        if (jaw != null) jaw.localRotation = Quaternion.Euler(18, 0, 0);

        // 관절이 풀려 옆으로 힘없이 쓰러진다 (사람이 아니니 옆으로 넘어간다)
        var side = Vector3.Cross(Vector3.up, transform.forward).normalized * (Random.value < 0.5f ? 1f : -1f);
        var parts = Ragdoll.Dog(rig, side * 22f + Vector3.up * 3f);
        BodyImpact.Attach(parts, true, 1f); // 바닥에 닿는 순간 털썩 소리와 바닥 먼지
        var dropSide = Vector3.Cross(Vector3.up, transform.forward).normalized * 0.35f;
        // 가죽 1개, 고기 1개
        PickupItem.Spawn("leather", 2, transform.position + Vector3.up * 0.5f + dropSide);
        PickupItem.Spawn("raw_meat", 1, transform.position + Vector3.up * 0.5f - dropSide);
        PickupItem.PlayDropSound("leather", transform.position, 0.3f); // 12-03: 가죽·고기가 툭 떨어지는 소리 (예전엔 소리 없이 나타났다)

        float settle = 0;
        bool whined = false;
        while (settle < 3.5f && !(settle > 0.7f && Ragdoll.Settled(parts)))
        {
            settle += Time.deltaTime;
            if (!whined && settle > 0.45f) // 쓰러져 낑낑거리다 잠잠해진다
            {
                whined = true;
                voice.pitch = Random.Range(0.9f, 1.05f);
                voice.PlayOneShot(DogAudio.Whine(), 0.75f);
            }
            yield return null;
        }
        BodyImpact.Settled(parts); // 몸통이 바닥에 닿는 소리를 못 냈으면 여기서 작게
        var torso = body != null ? body.position : transform.position;
        Gore.BloodPool(torso, Random.Range(0.4f, 0.55f));
        yield return Gore.FadeAway(gameObject, rig != null ? rig.Model : transform, rig != null ? rig.Renderers : new Renderer[0], parts, 6f, 4.5f, 3f);
    }

    static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    // 걷기·달리기(다리 4개를 엇갈려 딛고 무릎을 굽힌다), 꼬리 흔들기, 경고할 땐 머리를 낮추고 이를 드러내며, 물 때 머리를 내밀고 턱을 벌린다
    void Animate(float dt)
    {
        float speed = agent.enabled ? agent.velocity.magnitude : 0;
        bool running = speed > 2.5f;
        animPhase += dt * (2 + speed * (running ? 2.6f : 3.5f));
        float amp = Mathf.Clamp01(speed / 2f) * (running ? 42f : 30f);
        lunge = Mathf.MoveTowards(lunge, 0, dt * 4);
        // 물기 (2026-11-28 사용자 "물 때 더 세게"): 0.07초 만에 몸을 던져 목을 쭉 빼고 → 문 채로 고개를 좌우로 세차게 흔들어 물어뜯고 → 0.55초에 돌아온다.
        // Tripo 개는 이빨이 위아래 턱에 붙은 한 덩어리라 턱을 벌리면 이빨이 늘어나 찢어져 보였다 (Blender·Unity 미리보기, ModelWork/Enemies/dog/tripo/check/_jaw4.jpg) → 턱 대신 머리·목·몸으로
        float thrust = 0, shake = 0;
        if (biteT >= 0)
        {
            biteT += dt;
            thrust = biteT < 0.07f ? Smooth01(biteT / 0.07f) : 1f - Smooth01((biteT - 0.07f) / 0.48f);
            float st = biteT - 0.07f;
            if (st > 0 && st < 0.42f) shake = Mathf.Sin(st * Mathf.PI * 2f * 9f) * (1f - st / 0.42f);
            if (biteT > 0.55f) biteT = -1;
        }
        if (rig != null && rig.Model != null) rig.Model.localPosition = modelRest + new Vector3(0, 0, thrust * 0.16f);
        hitReact = Mathf.MoveTowards(hitReact, 0, dt * 5);
        if (legs != null)
            for (int i = 0; i < legs.Length; i++)
            {
                // 걸을 땐 대각선 다리끼리, 달릴 땐 앞다리·뒷다리끼리 함께 (질주)
                float offset = running ? (i < 2 ? 0 : Mathf.PI) + (i % 2) * 0.4f : (i == 0 || i == 3 ? 0 : Mathf.PI);
                float ph = animPhase + offset;
                if (legs[i] != null) legs[i].localRotation = Quaternion.Euler(Mathf.Sin(ph) * amp, 0, 0);
                // 다리를 앞으로 옮길 때 무릎(앞다리) · 발목(뒷다리)을 굽힌다
                float lift = Mathf.Max(0, -Mathf.Cos(ph)) * Mathf.Clamp01(speed / 1.5f);
                if (knees != null && knees[i] != null) knees[i].localRotation = Quaternion.Euler(i < 2 ? lift * 55f : -lift * 40f, 0, 0);
            }
        // 몸이 걸음마다 오르내리고, 달리면 앞뒤로 출렁인다
        if (body != null)
            body.localRotation = Quaternion.Euler((running ? Mathf.Sin(animPhase * 2) * 4f : 0) - hitReact * 8f + thrust * 7f, shake * 4f, Mathf.Sin(animPhase) * 2f * Mathf.Clamp01(speed) - shake * 3f);
        bool warn = state == State.Warn;
        if (neck != null)
        {
            // 경고: 머리를 낮추고 앞으로 뺀다. 물기: 앞으로 쭉 내민다. 맞으면 움찔 젖힌다
            float pitch = (warn ? 22f : 0) - thrust * 22f + Mathf.Sin(animPhase * 0.5f) * 2f - hitReact * 18f;
            neck.localRotation = Quaternion.Euler(pitch, Mathf.Sin(animPhase * 0.23f) * (state == State.Roam ? 12f : 3f) + shake * 22f, 0);
            neck.localPosition = neckRest + new Vector3(0, 0, thrust * 0.12f);
        }
        if (head != null) head.localRotation = Quaternion.Euler((warn ? -12f : 0) + thrust * 6f, shake * 10f, (warn ? Mathf.Sin(Time.time * 18f) * 1.5f : 0) + shake * 16f);
        if (jaw != null)
        {
            // 예전 관 몸의 턱: 달려들며 크게 벌렸다가 딱 다물고 흔드는 동안 꽉 문다
            float biteJaw = biteT < 0 ? 0 : biteT < 0.05f ? 34f : biteT < 0.1f ? Mathf.Lerp(34f, -10f, (biteT - 0.05f) / 0.05f) : biteT < 0.45f ? -10f : -10f * (1f - (biteT - 0.45f) / 0.1f);
            float open = 10f + (warn ? 14f + Mathf.Sin(Time.time * 22f) * 2f : 0) + biteJaw + (running && biteT < 0 ? 8f : 0);
            jaw.localRotation = Quaternion.Euler(open, 0, 0);
        }
        if (tail != null)
        {
            // 배회할 땐 느슨하게 흔들고, 경고·추격 땐 뻣뻣하게 세운다
            float up = warn || state == State.Chase ? 35f : 0;
            tail.localRotation = Quaternion.Euler(-118 + up, Mathf.Sin(Time.time * (state == State.Roam ? 4f : 9f)) * (warn ? 6f : 18f), 0);
        }
    }
}
