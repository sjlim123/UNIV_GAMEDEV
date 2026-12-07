using System.Collections;
using UnityEngine;

// 공격 키(기본 좌클릭). 핫바에서 무기를 고르면 그 무기로(공격력·공격속도는 ItemDatabase), 아니면 주먹으로 친다.
// 부싯돌과 라이터를 들고 때리면 불이 붙어 5초 동안 모두 10만큼 탄다 (GameBalance.burnSeconds·burnDamage).
// 새총은 돌을 쏜다: 메겨 둔 발이 없으면 소지품의 돌 1개를 메겨 ShotsPerStone발을 쏠 수 있다.
// 맞히면 적이 빨갛게 번쩍이고 피가 튀며, 조준점에 X가 뜨고 화면이 아주 잠깐 멈칫한다 (HitEffects)
public class PlayerCombat : MonoBehaviour
{
    // 새총 돌이 날아가는 빠르기(m/s)
    const float SlingSpeed = 26f;

    public Camera cam;

    float cooldown;
    AudioSource source;

    public static PlayerCombat Instance { get; private set; }
    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    // 방망이 두 손 내리찍기 (아이템 사용 키, 기본 우클릭. 2026-12-03 사용자 요청). 수치는 임시: 서동건 님 테스트 뒤 밸런싱 세션이 조정한다
    public const float SmashDamageMultiplier = 1.6f; // 공격력 배율
    public const float SmashInterval = 1.6f;         // 다음 공격까지 (초, 부착물 손잡이가 줄인 비율도 똑같이 적용)
    public const float SmashNoise = 1.8f;            // 소음 (휘두르기 1.2)

    // 핫바에서 방망이를 들고 아이템 사용 키를 누르면 (PlayerHotbar.UseSelected)
    public void Smash(ItemDef bat)
    {
        if (bat == null || bat.Weapon != WeaponKind.Swing || cooldown > 0 || PlayerController.Instance.InputBlocked) return;
        Melee(bat, false, true);
    }

    void Start()
    {
        source = gameObject.AddComponent<AudioSource>();
        AudioCategory.Tag(source, SoundCategory.Effects);
        source.spatialBlend = 0;
    }

    void Update()
    {
        cooldown -= Time.deltaTime;
        if (!KeyBindings.Pressed(GameAction.Attack) || cooldown > 0 || PlayerController.Instance.InputBlocked) return;

        string id = PlayerHotbar.Instance != null ? PlayerHotbar.Instance.SelectedId : null;
        var weapon = id != null ? ItemDatabase.Get(id) : null;
        if (weapon != null && weapon.Weapon == WeaponKind.Sling) Shoot(weapon);
        else Melee(weapon != null && weapon.IsWeapon ? weapon : null, id == ItemDatabase.LighterId);
    }

    // weapon이 null이면 주먹 (lighter면 라이터 불을 들이댄다)
    void Melee(ItemDef weapon, bool lighter, bool smash = false)
    {
        var b = GameBalance.Data;
        cooldown = weapon != null ? GameManager.Instance.State.WeaponDelay(weapon) : b.playerAttackDelay; // 부착물(손잡이)이 공격속도를 올린다 (공격 사이 시간을 줄인다)
        if (smash && weapon != null) cooldown *= SmashInterval / Mathf.Max(0.01f, weapon.AttackDelay);
        // 손 몸짓이 무기가 닿는 순간과 휘두르는 소리 때를 알려 준다 (손이 없으면 예전 값)
        var timing = new PlayerHands.MeleeTiming { Contact = ContactDelay(weapon, smash), Whoosh = 0f };
        if (PlayerHands.Instance != null)
        {
            if (smash) timing = PlayerHands.Instance.PlaySmash();
            else if (weapon != null && weapon.Weapon == WeaponKind.Swing) timing = PlayerHands.Instance.PlaySwing();
            else if (weapon != null && weapon.Weapon == WeaponKind.Stab) timing = PlayerHands.Instance.PlaySlash(); // 단검: 대각선 베기를 번갈아
            else timing = PlayerHands.Instance.PlayPunch(); // 주먹·라이터 들이대기
        }
        float contact = timing.Contact;
        // 카메라는 손 몸짓이 휘두르는 쪽으로 함께 돌린다 (PlayerHands.Melee의 CAM 키. 12-03: 예전에는 누르는 순간 반대쪽으로 한 번 기울었다)
        // 휘두르는 소리는 무기가 빨라지는 때에 맞춘다
        var swing = EffectAudio.MeleeSwing(weapon);
        if (timing.Peak) WhooshAt(swing, smash ? 0.5f : 0.4f, timing.Whoosh); // 녹음의 가장 큰 순간을 그때에 (2026-12-04 모션 다듬기 4)
        else if (timing.Whoosh > 0f) StartCoroutine(OneShotLater(swing, smash ? 0.5f : 0.4f, timing.Whoosh));
        else source.PlayOneShot(swing, 0.4f);
        PlayerController.Instance.MakeNoise(smash ? SmashNoise : 1.2f);
        float damageMul = smash ? SmashDamageMultiplier : 1f;
        GameManager.Instance.UI.KickCrosshair();

        // 맨손 사거리는 보통 좀비의 공격 사거리(1.6m)보다 2% 길다 (먼저 닿을 수 있게)
        float range = weapon == null ? 1.6f * 1.02f : weapon.Weapon == WeaponKind.Stab ? 1.9f : 2.3f;
        bool struck = PlayerRaycast.SphereCast(cam.transform.position, 0.25f, cam.transform.forward, range, transform, QueryTriggerInteraction.Ignore, out var hit);
        var target = struck ? hit.collider.GetComponentInParent<IDamageable>() : null;
        // 가장 가까운 것이 쓰러진 몸이면, 몸을 건너뛰고 다시 찾아 그 너머(사거리 안)에 산 적이 있으면 그 적을 친다.
        // (앞에 쓰러진 몸 위로 휘둘러도 뒤의 좀비가 맞는다. 벽·물건이 먼저면 그대로 몸을 친다)
        if (target != null && IsDead(target)
            && PlayerRaycast.SphereCastPastBodies(cam.transform.position, 0.25f, cam.transform.forward, range, transform, QueryTriggerInteraction.Ignore, out var past))
        {
            var behind = past.collider.GetComponentInParent<IDamageable>();
            if (behind != null && !IsDead(behind)) { hit = past; target = behind; }
        }
        // 이미 쓰러진 몸(Ragdoll)은 적이 아니라 물건처럼 친다: 피해·처치 효과(마무리 소리·크게 흔들림·멈칫·느려짐·X) 없이 살 타격음과 작은 피.
        // 때리기 전에 본다 (이번 타격으로 쓰러뜨린 것은 처치로 친다)
        if (target != null && IsDead(target))
        {
            StartCoroutine(SurfaceHit(hit, weapon, range, contact));
            return;
        }
        // 산 적: 누른 순간 멈칫하고 공격 준비가 끊기며(예전과 같은 난이도), 피해·피·소리·X·화면 멈칫은 벽과 같이 무기가 닿는 순간
        // (11-29: 예전에는 모두 누른 순간이라 방망이가 내려오기도 전에 피가 튀었다. 피해까지 늦추면 그 사이 좀비·들개가 먼저 물어 싸움이 어려워졌다)
        if (target != null)
        {
            if (target is Zombie braceZombie) braceZombie.Brace(contact);
            else if (target is Animal braceAnimal) braceAnimal.Brace(contact);
            StartCoroutine(EnemyHit(target, hit, weapon, lighter, range, contact, damageMul, smash));
            return;
        }
        // 벽·물건·바닥을 쳤다. 벽에 몸을 붙이고 휘두르면 구가 처음부터 벽에 닿아 있어 구 판정이 벽을 건너뛰므로, 그때는 조준선 한 줄로 다시 찾는다
        else if (struck || PlayerRaycast.Raycast(cam.transform.position, cam.transform.forward, range, transform, QueryTriggerInteraction.Ignore, out hit))
        {
            var other = hit.collider.GetComponentInParent<IDamageable>();
            if (other == null || IsDead(other)) StartCoroutine(SurfaceHit(hit, weapon, range, contact));
        }
    }

    // 무기가 눈에 보이게 닿는 순간 (휘두르기 동작에서 잰 값): 주먹·라이터는 내지른 끝, 단검은 베는 중간, 방망이는 내려치는 호의 가운데.
    // 적도 벽도 이때 맞는다 (방망이가 닿기 전에 피·먼지가 튀지 않게)
    // 12-03: 손 몸짓(PlayerHands.Melee)이 돌려주는 값을 쓰고, 이것은 손이 없을 때만 쓴다
    static float ContactDelay(ItemDef weapon, bool smash = false) => weapon == null ? 0.09f : weapon.Weapon == WeaponKind.Stab ? 0.15f : smash ? 0.45f : 0.3f;

    // 산 적을 친다: 누른 순간 고른 적에게 무기가 닿는 순간(ContactDelay) 피해·소리·피·멈칫·X를 준다.
    // 맞은 자리는 그 적의 몸을 따라 움직인다. 그 사이 다른 공격(불·새총)에 먼저 쓰러졌으면 쓰러진 몸을 친 것으로 (살 타격음과 작은 피만),
    // 적이 사라지거나 사거리 밖으로 멀어지면(플레이어가 물러난 경우 등) 헛손질, 그 사이 플레이어가 죽었으면 아무 일도 없다
    IEnumerator EnemyHit(IDamageable target, RaycastHit hit, ItemDef weapon, bool lighter, float range, float contact, float damageMul, bool smash)
    {
        var b = GameBalance.Data;
        var col = hit.collider;
        var body = col.transform;
        var local = body.InverseTransformPoint(hit.point);
        var forward = cam.transform.forward;
        yield return new WaitForSeconds(contact);
        Trace("hit");

        var targetObj = target as Component;
        if (targetObj == null || body == null || !targetObj.gameObject.activeInHierarchy) yield break;
        if (GameManager.Instance == null || GameManager.Instance.State.Health <= 0) yield break;
        var point = body.TransformPoint(local);
        // 쓰러진 적은 몸통 충돌체가 꺼져 있다(bounds가 비어 있음) → 거리는 맞은 자리로 잰다. 조금 여유를 둔다 (휘두르는 동안 한 걸음쯤 움직이는 것은 맞는다)
        if (Vector3.Distance(point, cam.transform.position) > range + 0.8f) yield break;
        if (IsDead(target))
        {
            hit.point = point;
            StartCoroutine(SurfaceHit(hit, weapon, range, 0f));
            yield break;
        }
        bool armored = target is Zombie armoredZombie && armoredZombie.ArmorLeft; // 맞기 전에 본다 (이번 타격에 조각이 떨어질 수 있다)
        target.TakeDamage((weapon != null ? GameManager.Instance.State.WeaponDamage(weapon) : b.playerDamage) * damageMul, forward); // 부착물(머리)이 공격력을 더한다, 내리찍기는 배율
        bool killed = IsDead(target);
        // 무기마다 다른 타격음. 쓰러뜨리면 더 무거운 마무리 소리, 가죽 갑옷을 치면 가죽 소리에 살 소리를 작게 겹친다
        var armorClip = armored && !killed ? EffectAudio.ArmorHit(weapon) : null;
        if (armorClip != null)
        {
            source.PlayOneShot(armorClip, 0.9f);
            source.PlayOneShot(EffectAudio.MeleeHit(weapon, false), 0.4f);
        }
        else source.PlayOneShot(EffectAudio.MeleeHit(weapon, killed), 1f);
        if (PlayerController.Instance != null) PlayerController.Instance.Shake(killed ? 0.55f : 0.18f); // 처치 때는 크게 흔들린다
        // 타격감: 맞히면 아주 잠깐 멈칫, 처치하면 더 길게 멈칫하고 시야가 잠깐 조였다 풀린다
        // 무기마다 멈칫 길이가 다르다 (12-03: 무거운 것일수록 길게)
        bool bat = weapon != null && weapon.Weapon == WeaponKind.Swing, knife = weapon != null && weapon.Weapon == WeaponKind.Stab;
        CameraMotion.HitStop(smash ? (killed ? 0.1f : 0.07f) : bat ? (killed ? 0.08f : 0.05f) : knife ? (killed ? 0.06f : 0.03f) : (killed ? 0.07f : 0.035f));
        if (PlayerHands.Instance != null) PlayerHands.Instance.Impact(false); // 살을 치면 손이 조금 밀고 들어간다
        if (killed) CameraMotion.FovPunch(-5f);
        HitEffects.PlayerHit(targetObj, point, forward, killed);
        if (lighter && !killed)
        {
            var go = targetObj.gameObject;
            bool wasBurning = Burning.IsBurning(go);
            Burning.Apply(go, b.burnSeconds, b.burnDamage);
            // 처음 불을 붙일 때만, 게임을 켠 뒤 두 번까지만 알려 준다 (타고 있는 적을 다시 때릴 때마다 뜨지 않게. 불꽃이 보이면 충분하다)
            if (!wasBurning && burnNotices < 2)
            {
                burnNotices++;
                GameManager.Instance.UI.ShowMessage($"불이 붙었다! ({b.burnSeconds:0}초 동안 화상)", 1.6f);
            }
        }
    }

    // 벽·물건·바닥 타격: 재질에 맞는 먼지·조각·불꽃·자국(Vfx.Impact)과 소리(EffectAudio.Impact), 손에 오는 작은 반동
    // delay: 무기가 닿을 때까지 기다리는 시간 (이미 닿는 순간이면 0)
    IEnumerator SurfaceHit(RaycastHit hit, ItemDef weapon, float range, float delay)
    {
        var col = hit.collider;
        var origin = cam.transform.position;
        var forward = cam.transform.forward;
        // 구 판정의 법선은 모서리에서 기울어 있다. 조준선이 그 물체에 닿으면 그 점·면을, 아니면 구가 닿은 점으로 한 줄 쏴서 면을 다시 얻는다
        Vector3 point = hit.point, normal = hit.normal;
        int triangle = hit.triangleIndex;
        bool onCrosshair = col.Raycast(new Ray(origin, forward), out var face, range + 0.3f);
        if (onCrosshair || col.Raycast(new Ray(origin, (hit.point - origin).normalized), out face, range + 0.5f))
        {
            point = face.point;
            normal = face.normal;
            triangle = face.triangleIndex;
        }
        var kind = ImpactSurface.Classify(col, point, normal, triangle);
        bool fist = weapon == null;
        string id = weapon != null ? weapon.Id : null;
        // 세기: 맨손·라이터 0.35, 단검 0.75, 방망이 1, 못 방망이 1.1, 쇠 방망이 1.15
        float strength = fist ? 0.35f : weapon.Weapon == WeaponKind.Stab ? 0.75f : id == "alloy_bat" ? 1.15f : id == "spiked_bat" ? 1.1f : 1f;
        bool hardTool = id == "dagger" || id == "alloy_bat" || id == "spiked_bat";
        // 휘두른 방향 (긁힌 자국·홈이 이쪽으로 길다): 방망이는 오른쪽 위에서 왼쪽 아래로, 단검은 비스듬히, 주먹은 상관없다
        var along = weapon != null && weapon.Weapon == WeaponKind.Swing ? (-cam.transform.right * 0.55f - cam.transform.up * 0.85f) : (-cam.transform.right - cam.transform.up * 0.45f);
        // 렌더러 없는 투명 충돌 상자(울타리 밖 벽 등)면 먼지·조각·자국 없이 소리만 낸다 (허공에 먼지가 생기지 않게)
        // 쓰러진 적의 몸은 뼈마디 충돌체에 렌더러가 없을 수 있다 (피부 메시는 따로 있다) → 보이는 것으로 친다
        var victim = col.GetComponentInParent<IDamageable>();
        bool visible = (victim != null && IsDead(victim)) || ImpactSurface.Visible(col, point);
        // 자국은 움직이지 않는 면에만, 조준선이 직접 닿은 자리에만 남긴다 (문·상자·던진 물건은 자국이 허공에 남고, 구가 스친 모서리는 자국이 삐져나간다)
        bool mark = visible && onCrosshair && hit.rigidbody == null && col.GetComponentInParent<Interactable>() == null;

        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (delay > 0f) Trace("hit");
        if (col == null || !col.gameObject.activeInHierarchy) yield break;

        if (visible) Vfx.Impact(kind, point, normal, forward, along, strength, hardTool, mark, col);
        // 벽·물건을 치면 무기가 튕겨 나온다, 쓰러진 몸은 살처럼 (12-03). 늦게 닿은 몸(delay 0)은 손 몸짓이 이미 지나갔다
        if (delay > 0f && PlayerHands.Instance != null) PlayerHands.Instance.Impact(victim == null && kind != Vfx.ImpactKind.Flesh);
        // 12-03: 쓰러진 몸을 치면 녹음된 시체 타격음 (없으면 예전처럼 재질 소리 → 합성 FleshHit)
        var clip = victim != null && IsDead(victim) ? EffectAudio.Action("corpse_hit") : null;
        if (clip == null) clip = EffectAudio.Impact(kind, hardTool, fist);
        if (clip == null) clip = kind == Vfx.ImpactKind.Water ? ProceduralAudio.Splash() : ProceduralAudio.FleshHit();
        float volume = (fist ? 0.6f : 0.85f) * (kind == Vfx.ImpactKind.Flesh ? 0.7f : 1f);
        ProceduralAudio.PlayAt(clip, point, volume, Random.Range(0.94f, 1.06f), 0.6f, 25f, SoundCategory.Effects);
        if (PlayerController.Instance != null) PlayerController.Instance.Shake(fist ? 0.04f : weapon.Weapon == WeaponKind.Stab ? 0.06f : 0.1f);
        // 굴러다니는 물건(던진 아이템·떨어진 갑옷 조각)은 맞은 쪽으로 밀린다
        if (hit.rigidbody != null && !hit.rigidbody.isKinematic) hit.rigidbody.AddForceAtPosition(forward * 2.5f * strength, point, ForceMode.Impulse);
    }

    static int burnNotices;

    // 휘두르는 소리: 녹음에서 가장 큰 순간(PlayerHands.PeakOf)이 peakAt 초 뒤에 오게 낸다. 그러려면 이미 늦었으면 녹음 앞부분을 건너뛴다
    // (적어도 가장 큰 순간 앞 0.03초는 남겨 소리가 갑자기 터지지 않게)
    void WhooshAt(AudioClip clip, float volume, float peakAt)
    {
        if (clip == null) return;
        float peak = PlayerHands.PeakOf(clip, 0.1f);
        float start = peakAt - peak, skip = 0f;
        if (start < 0f)
        {
            skip = Mathf.Min(-start, Mathf.Max(0f, peak - 0.03f));
            start = 0f;
        }
        Trace("whoosh_peak", start + peak - skip);
        StartCoroutine(PlayLater(clip, volume, start, skip));
    }

    IEnumerator PlayLater(AudioClip clip, float volume, float delay, float skip)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        var src = ProceduralAudio.PlayAt(clip, Vector3.zero, volume, 1f, 0f);
        if (src == null || skip <= 0.005f) yield break;
        // 앞부분을 건너뛰면 소리가 중간 크기에서 갑자기 시작한다: 0.02초에 걸쳐 키운다
        float full = src.volume;
        src.volume = 0f;
        src.time = Mathf.Min(skip, clip.length - 0.01f);
        for (float t = 0f; t < 0.02f && src != null; t += Time.unscaledDeltaTime)
        {
            src.volume = full * (t / 0.02f);
            yield return null;
        }
        if (src != null) src.volume = full;
    }

#if UNITY_EDITOR
    // 편집기 시험용: 소리·판정이 나는 때를 기록한다 (이름, 지금부터 몇 초 뒤). 모션 다듬기의 싱크 측정에 쓴다
    public static System.Action<string, float> TestTrace;
    static void Trace(string what, float after = 0f) => TestTrace?.Invoke(what, after);
#else
    static void Trace(string what, float after = 0f) { }
#endif

    IEnumerator OneShotLater(AudioClip clip, float volume, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (clip != null) source.PlayOneShot(clip, volume);
    }

    // 새총 당김 → 튕김: 당기는 녹음의 가장 팽팽한 대목(0.4초 지점)부터 아주 짧게 들려주고, 0.06초 뒤 튕기는 소리와 함께 줄인다
    AudioSource slingDraw;

    IEnumerator SlingRelease(AudioClip draw, float snapAt)
    {
        if (slingDraw == null)
        {
            slingDraw = gameObject.AddComponent<AudioSource>();
            slingDraw.playOnAwake = false;
            slingDraw.spatialBlend = 0;
        }
        float vol = 0.3f * GameSettings.CategoryVolume(SoundCategory.Effects);
        slingDraw.Stop();
        slingDraw.clip = draw;
        slingDraw.volume = vol;
        slingDraw.time = Mathf.Min(0.4f, draw.length * 0.5f);
        slingDraw.Play();
        yield return new WaitForSeconds(snapAt);
        Trace("sling_snap");
        ProceduralAudio.Play2D(ProceduralAudio.SlingSnap(), 0.35f, 1.5f); // 고무줄이 튕기는 짧고 높은 소리
        for (float t = 0; t < 0.1f && slingDraw != null && slingDraw.clip == draw; t += Time.deltaTime)
        {
            slingDraw.volume = vol * (1f - t / 0.1f);
            yield return null;
        }
        if (slingDraw != null && slingDraw.clip == draw) slingDraw.Stop();
    }

    static bool IsDead(IDamageable t) => (t is Zombie z && z.IsDead) || (t is Animal a && a.IsDead);

    void Shoot(ItemDef sling)
    {
        var gm = GameManager.Instance;
        var s = gm.State;
        if (s.SlingShots <= 0)
        {
            if (!AdminMode.Items && !s.Carried.Remove(ItemDatabase.SlingAmmoId)) // 관리자 빌드: 돌이 없어도 메긴다 (AdminMode)
            {
                cooldown = 0.4f;
                gm.UI.ShowMessage("새총에 쓸 돌이 없다. 돌을 주워 오자.");
                source.PlayOneShot(ProceduralAudio.Click(), 0.4f);
                return;
            }
            s.SlingShots = s.ShotsPerStone(sling); // 가죽 주머니를 달면 더 쏜다
            gm.UI.ShowMessage($"돌을 새총에 메겼다. ({s.SlingShots}발)");
            var load = EffectAudio.Interact("sling_load"); // 12-03: 돌을 가죽 받침에 끼우는 딸깍 (예전엔 소리 없음)
            if (load != null) source.PlayOneShot(load, 0.5f);
        }
        if (!AdminMode.Items) s.SlingShots--; // 관리자 빌드: 메긴 돌이 줄지 않는다
        cooldown = s.WeaponDelay(sling);
        // 2026-12-04 모션 다듬기 4: 손이 고무줄을 끝까지 당겨 놓는 순간(release)에 돌이 날아가고 튕기는 소리가 난다 (전에는 돌은 누른 순간, 소리는 0.06초 뒤)
        float release = PlayerHands.Instance != null ? PlayerHands.Instance.PlayShoot().Contact : 0f;
        // 12-03: 고무줄을 당기는 소리(sling_draw)가 먼저 짧게 들리고 튕기는 소리가 이어진다
        var draw = EffectAudio.Interact("sling_draw");
        if (draw != null) StartCoroutine(SlingRelease(draw, release > 0f ? release : 0.06f));
        else if (release <= 0f) ProceduralAudio.Play2D(ProceduralAudio.SlingSnap(), 0.35f, 1.5f); // 고무줄이 튕기는 짧고 높은 소리
        PlayerController.Instance.MakeNoise(0.6f);
        if (release > 0f) StartCoroutine(LaunchLater(sling, release, draw == null));
        else Launch(sling);
    }

    IEnumerator LaunchLater(ItemDef sling, float delay, bool snap)
    {
        yield return new WaitForSeconds(delay);
        if (GameManager.Instance == null || GameManager.Instance.State.Health <= 0) yield break;
        if (snap) ProceduralAudio.Play2D(ProceduralAudio.SlingSnap(), 0.35f, 1.5f);
        Launch(sling);
    }

    // 돌을 쏜다 (조준은 쏘는 순간의 화면 가운데)
    void Launch(ItemDef sling)
    {
        var s = GameManager.Instance.State;
        Trace("stone");

        // 오른손 앞에서 조준한 곳(화면 가운데)을 향해 쏜다
        var c = cam.transform;
        var from = c.position + c.forward * 0.45f + c.right * 0.12f - c.up * 0.08f;
        Vector3 aim = c.position + c.forward * 40f;
        if (PlayerRaycast.SphereCast(c.position, 0.05f, c.forward, 40f, transform, QueryTriggerInteraction.Ignore, out var hit)) aim = hit.point;
        EnemyProjectile.LaunchFromPlayer(from, (aim - from).normalized * SlingSpeed, s.WeaponDamage(sling), transform); // 강화 고무줄이 공격력을 더한다
    }
}
