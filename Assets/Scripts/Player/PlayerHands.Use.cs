using UnityEngine;

// 아이템 쓰는 몸짓 다듬기 (2026-12-04 모션 다듬기 5단계. 사용자: "모든 모델링 모션이 부자연스럽기 때문에 다듬어야 합니다. 특히 플레이어 팔 동작",
// "모션과 소리 싱크를 중요히 작업해야 합니다").
// 전에는 마시기·먹기·붕대·구급상자·그 밖의 쓰기가 값 하나(r)로 들어 올렸다 내렸고, 가운데 동작은 사인파에 0/1 문(during)을 곱해 시작·끝에서 한 프레임에 튀었다.
// 뚜껑 따기·캔 따기·붕대 찢기·구급상자 열기 소리는 손이 아직 움직이기도 전인 0초에 났고, 소리는 모두 박자에 '시작'만 맞춰 녹음의 가장 큰 순간이 0.01~0.29초 늦었다.
// 여기서 다루는 것:
//  - 몸짓마다 박자(UseBeats)를 정하고, 동작의 고비(꿀꺽 기울임·씹기·감기의 당김·흔들기)가 정확히 그 박자에 오게 짠다. 가운데 동작은 부드럽게 들어오고 나간다 (튀지 않는다)
//  - 여는 동작은 손이 올라온 뒤: 물병·캔은 가슴 앞에서 왼손이 뚜껑을 비틀어 따고 / 고리를 당기고, 구급상자는 왼손이 뚜껑을 들어 연다 (손전등을 든 왼손은 그동안 주머니에, 불빛은 가슴에서)
//  - 소리는 녹음에서 가장 큰 순간(PeakOf)이 박자에 오게 미리 낸다. 그러려면 이미 늦었으면 소리가 시작되는 곳(OnsetOf)까지만 앞을 건너뛴다
// 구운 고기 뜯기(EatMeat)는 동작은 그대로 두고 소리만 같은 방식으로 맞춘다 (박자는 EffectAudio.MeatBiteAt).
public partial class PlayerHands
{
    // 시험·비교용: 끄면 예전 몸짓·예전 소리 박자
    public static bool UseSolve = true;

    // ---------- 박자 (몸짓 비율 0~1). EffectAudio.UseCues의 소리 순서와 같은 길이 ----------
    static readonly float[] DrinkBeats = { 0.34f, 0.62f, 0.71f, 0.80f, 0.90f };   // 뚜껑(두 번째로 비트는 끝에 '딱') → 꿀꺽 셋 → 하아 (12-05: 몸짓 2.0초, 뚜껑 열기를 천천히)
    static readonly float[] CanBeats = { 0.22f, 0.50f, 0.62f, 0.74f };            // 캔 따기 → 씹기 셋 (0.22: 가장 긴 따는 녹음 0.27초를 박자 전에 다 틀 수 있게)
    static readonly float[] ChewBeats = { 0.50f, 0.62f, 0.74f };                  // 씹기 셋 (따는 소리 없는 먹기)
    static readonly float[] BandageBeats = { 0.17f, 0.30f, 0.50f, 0.70f };        // 찢기 → 감아 당기기 셋 (0.17: 찢는 녹음의 가장 큰 순간 0.21초를 박자 전에 다 틀 수 있게)
    static readonly float[] MedkitBeats = { 0.24f, 0.45f, 0.62f };                // 뚜껑 열기 → 달그락 둘

    // 소리 박자를 미리 셈해 둔 것 (쓰는 몸짓을 시작할 때)
    float[] useAt;            // 소리를 낼 몸짓 비율 (박자 - 녹음의 가장 큰 순간까지)
    float[] useSkip;          // 늦어서 건너뛸 녹음 앞부분 (초)
    AudioClip[] useClip;
    float[] usePitch;
    bool[] usePlayed;
    bool useOpens;            // 통조림처럼 따는 소리가 있는 먹기 (시작할 때 정해 둔다: 끊겨 useCues가 비어도 몸짓이 바뀌지 않게)
    float useHide;            // 손전등을 주머니에 넣어 둔 정도 (끊겨도 화면 아래에서 0.26초에 걸쳐 올라오게)

    float[] BeatsFor(UseGesture g, int n)
    {
        if (!UseSolve) return null;
        float[] b = g == UseGesture.Drink ? DrinkBeats : g == UseGesture.Eat ? (n == CanBeats.Length ? CanBeats : ChewBeats)
            : g == UseGesture.Bandage ? BandageBeats : g == UseGesture.Medkit ? MedkitBeats : g == UseGesture.EatMeat ? EffectAudio.MeatBiteAt : null;
        return b != null && b.Length == n ? b : null;
    }

    // UpdateSwap: 쓰는 몸짓을 시작했다 (useCues·useKind·moveTime이 정해진 뒤)
    void PrepareUseCues()
    {
        useAt = null;
        useOpens = useKind == UseGesture.Eat && useCues != null && useCues.Length == CanBeats.Length;
        if (useCues == null || useCues.Length == 0) return;
        int n = useCues.Length;
        var beats = BeatsFor(useKind, n);
        useAt = new float[n]; useSkip = new float[n]; useClip = new AudioClip[n]; usePitch = new float[n]; usePlayed = new bool[n];
        for (int i = 0; i < n; i++)
        {
            useClip[i] = EffectAudio.UseClip(useCues[i].Sound);
            usePitch[i] = Random.Range(0.96f, 1.04f);
            if (beats == null) { useAt[i] = useCues[i].At; continue; } // 예전: 박자에 시작
            float lead = useClip[i] != null ? PeakOf(useClip[i]) / usePitch[i] : 0f;
            useAt[i] = beats[i] - lead / Mathf.Max(0.05f, moveTime); // 0보다 작으면 첫 프레임에, 늦은 만큼 앞을 건너뛰어 낸다 (UseSounds)
        }
    }

    // Drive: 몸짓 비율이 before → now로 지나는 동안 낼 소리
    void UseSounds(float before, float now)
    {
        if (useAt == null) { foreach (var cue in useCues) if (before <= cue.At && now > cue.At) EffectAudio.PlayUseCue(cue); return; }
        for (int i = 0; i < useAt.Length; i++)
        {
            if (usePlayed[i] || now <= 0f || now < useAt[i]) continue;
            // 늦게 낸 만큼(프레임 경계·박자 전에 틀 시간이 모자란 몫) 앞을 건너뛴다. 소리가 시작되는 곳(OnsetOf)까지만
            useSkip[i] = useClip[i] != null ? Mathf.Min(Mathf.Max(0f, (now - useAt[i]) * moveTime * usePitch[i]), OnsetOf(useClip[i])) : 0f;
            PlayUseIndex(i);
        }
    }

    void PlayUseIndex(int i)
    {
        usePlayed[i] = true;
        var clip = useClip[i];
        if (clip == null) return;
        var src = ProceduralAudio.PlayAt(clip, Vector3.zero, useCues[i].Volume, usePitch[i], 0f);
        if (src != null && useSkip[i] > 0.005f) src.time = Mathf.Min(useSkip[i], clip.length - 0.01f);
    }

    // CutUse: 끊긴 몸짓에서 아직 아무 소리도 나지 않았는가 / 첫 소리를 바로 낸다
    bool UseFirstPending() => useAt != null ? !usePlayed[0] : moveT <= useCues[0].At;
    void PlayFirstUse()
    {
        if (useAt != null) { useSkip[0] = 0f; PlayUseIndex(0); }
        else EffectAudio.PlayUseCue(useCues[0]);
    }

    // ---------- 몸짓 ----------

    static float Win(float t, float a, float b) => Ease(Mathf.Clamp01((t - a) / (b - a)));
    static float OutCubic(float x) { x = Mathf.Clamp01(x); float u = 1f - x; return 1f - u * u * u; }
    // 박자에 꼭대기가 오는 혹: 앞으로 rise만큼 빨리 오르고 뒤로 fall만큼 천천히 내려온다 (몸짓 비율)
    static float Bump(float t, float at, float rise, float fall)
    {
        if (t <= at - rise || t >= at + fall) return 0f;
        return t < at ? Ease((t - (at - rise)) / rise) : 1f - Ease((t - at) / fall);
    }
    float BeatBumps(float t, float[] beats, int from, float rise, float fall)
    {
        float s = 0f;
        for (int i = from; i < beats.Length; i++) s += Bump(t, beats[i], rise, fall);
        return s;
    }

    // UseMove 앞에서: 새 몸짓이면 true (예전 몸짓은 false를 돌려 그대로 간다)
    bool UseKeyed(float t, ref Vector3 d, ref Vector3 e)
    {
        if (!UseSolve) return false;
        switch (useKind)
        {
            case UseGesture.Drink: DrinkMove(t, ref d, ref e); return true;
            case UseGesture.Eat: EatMove(t, ref d, ref e); return true;
            case UseGesture.Bandage: BandageMove(t, ref d, ref e); return true;
            case UseGesture.Medkit: MedkitMove(t, ref d, ref e); return true;
            case UseGesture.Generic: GenericMove(t, ref d, ref e); return true;
            default: return false; // 구운 고기는 예전 몸짓 (이미 박자에 맞춰져 있다)
        }
    }

    // 가슴 앞(따는 자리) → 입 → 내림. 들어 올릴 때는 빨리 와서 부드럽게 서고, 내릴 때는 부드럽게
    static void PrepMouth(float t, float prepTo, float mouthFrom, float mouthTo, float downFrom, Vector3 prepD, Vector3 prepE, Vector3 mouthD, Vector3 mouthE, out Vector3 d, out Vector3 e)
    {
        float p = OutCubic(t / prepTo), m = Win(t, mouthFrom, mouthTo), dn = Win(t, downFrom, 0.97f);
        d = Vector3.Lerp(prepD * p, mouthD, m) * (1f - dn);
        e = Vector3.Lerp(prepE * p, mouthE, m) * (1f - dn);
    }

    static readonly Vector3 PrepBottleD = new Vector3(-0.12f, 0.07f, -0.07f), PrepBottleE = new Vector3(-6f, 0f, 8f);

    // 뚜껑 비틀기 (몸짓 비율, 2026-12-05 사용자 "물마실때 뚜껑 여는거 속도가 많이 이상합니다. 여는것 자체도 좀더 다듬어야"):
    // 전에는 0.05초 만에 홱 비틀었다 돌아오기를 두 번 해 떨리는 것처럼 보였고, 왼손이 위에서 덮어 소매가 화면 반을 가렸다.
    // 이제 왼손이 화면 왼쪽 아래에서 와서 뚜껑을 옆에서 감싸 쥐고, 한 번 비틀고(0.18초) 손을 풀어 되돌려 다시 쥐고(0.08초) 한 번 더 비틀어 '딱' 하고 열린 뒤 뚜껑을 들어 뗀다
    const float CapTwist1 = 0.13f, CapTwist1End = 0.22f, CapRegrip = 0.26f, CapTwist2 = 0.27f, CapTwist2End = 0.35f, CapLiftEnd = 0.40f;
    const float CapTurn = 55f; // 한 번 비틀 때 도는 각도

    // 지금 뚜껑을 비튼 각도 (되돌려 다시 쥐는 동안은 손만 돌아온다)와 손을 푼 정도
    static void CapStroke(float t, out float angle, out float loosen)
    {
        float s1 = Win(t, CapTwist1, CapTwist1End) * (1f - Win(t, CapTwist1End, CapRegrip));
        float s2 = Win(t, CapTwist2, CapTwist2End);
        angle = CapTurn * (s1 + s2);
        loosen = Bump(t, (CapTwist1End + CapRegrip) * 0.5f, 0.02f, 0.025f);
    }

    void DrinkMove(float t, ref Vector3 d, ref Vector3 e)
    {
        // 0~0.12 가슴 앞으로, 0.13~0.40 왼손이 뚜껑을 두 번 비틀어 따고 들어 뗌 (두 번째 끝에 '딱'), 0.42~0.54 입으로 기울임, 꿀꺽 셋(박자에 한 번씩 더 젖힘), 0.87~ 내림 ('하아')
        PrepMouth(t, 0.12f, 0.42f, 0.54f, 0.87f, PrepBottleD, PrepBottleE, new Vector3(-0.11f, 0.13f, -0.15f), new Vector3(-75f, 0f, 15f), out d, out e);
        CapStroke(t, out float cap, out _);
        float twisting = Mathf.Clamp01(cap / CapTurn) * (1f - Win(t, CapTwist2End, CapLiftEnd));
        e += new Vector3(0f, 4f, -4f) * twisting;  // 왼손이 비트는 반대로 병을 버티느라 손목이 조금 돌아간다
        d += new Vector3(0.006f, 0f, 0f) * twisting;
        float gulp = BeatBumps(t, DrinkBeats, 1, 0.035f, 0.05f) * (1f - Win(t, 0.85f, 0.88f)); // 0.87의 내림 앞에서 끝난다 (마지막 꿀꺽 0.80 + 0.05)
        e += new Vector3(-7f, 0f, 0f) * gulp;
        d += new Vector3(0f, 0.008f, 0.004f) * gulp;
        tugTarget += new Vector3(-1.1f, 0f, 0f) * gulp; // 삼킬 때 고개가 살짝 젖혀진다
    }

    void EatMove(float t, ref Vector3 d, ref Vector3 e)
    {
        bool opens = useOpens;
        // 따는 소리가 있으면(통조림) 가슴 앞에서 왼손이 고리를 당겨 따고, 입으로 가져가 세 번 베어 문다
        PrepMouth(t, 0.12f, opens ? 0.30f : 0.12f, opens ? 0.42f : 0.25f, 0.82f, PrepBottleD + new Vector3(0f, -0.01f, 0f), new Vector3(-12f, 0f, 8f),
            new Vector3(-0.11f, 0.10f, -0.14f), new Vector3(-40f, 0f, 15f), out d, out e);
        if (opens) d += new Vector3(0f, -0.012f, 0f) * Bump(t, CanBeats[0], 0.02f, 0.05f); // 고리를 당기는 힘에 캔이 살짝 내려간다
        float bite = BeatBumps(t, opens ? CanBeats : ChewBeats, opens ? 1 : 0, 0.04f, 0.06f) * (1f - Win(t, 0.80f, 0.84f));
        d += new Vector3(0f, 0.012f, 0.016f) * bite;
        e += new Vector3(-8f, 0f, 0f) * bite;
        tugTarget += new Vector3(1.2f, 0f, 0f) * bite; // 베어 물 때 고개가 끄덕
    }

    void BandageMove(float t, ref Vector3 d, ref Vector3 e)
    {
        // 0.17 찢기 (손이 오른쪽 아래로 홱), 0.2~0.8 들어 올린 왼팔 둘레를 세 바퀴: 위로 넘길 때 느리고 아래에서 당길 때 빠르다 (당기는 순간이 박자)
        float r = OutCubic(t / 0.2f) * (1f - Win(t, 0.82f, 0.97f));
        float tear = Bump(t, BandageBeats[0], 0.03f, 0.04f);
        d = new Vector3(-0.3f, 0.07f, -0.03f) * r + new Vector3(0.04f, -0.03f, 0f) * tear;
        e = new Vector3(-12f, 0f, 28f) * r + new Vector3(0f, 0f, -14f) * tear;
        float w = Win(t, 0.18f, 0.26f) * (1f - Win(t, 0.74f, 0.82f));
        float u = Mathf.Clamp01((t - 0.2f) / 0.6f);
        float a = 6f * Mathf.PI * u - 0.45f * Mathf.Sin(6f * Mathf.PI * u); // 박자(u = 1/6, 1/2, 5/6)에 a = π, 3π, 5π: 팔뚝 아래(cos = -1)를 가장 빠르게 지나며 몸 쪽으로 당긴다
        d += new Vector3(0f, Mathf.Cos(a) * 0.05f, Mathf.Sin(a) * 0.045f) * w;
        e += new Vector3(Mathf.Cos(a) * 15f, 0f, Mathf.Sin(a) * 22f) * w;
    }

    void MedkitMove(float t, ref Vector3 d, ref Vector3 e)
    {
        // 0~0.14 상자를 가슴 앞 아래로, 0.24 왼손이 뚜껑을 들어 엶, 0.45·0.62 상자를 흔들어 안의 물건이 달그락 (흔드는 끝이 박자), 0.85~ 내림
        float r = OutCubic(t / 0.14f) * (1f - Win(t, 0.85f, 0.97f));
        d = new Vector3(-0.08f, 0.06f, -0.05f) * r;
        e = new Vector3(-22f, 0f, 0f) * r;
        d += new Vector3(0f, -0.01f, 0f) * Bump(t, MedkitBeats[0], 0.03f, 0.06f);
        for (int i = 1; i < MedkitBeats.Length; i++)
        {
            // 흔들기: 박자 0.05초 앞에서 0으로 시작해 박자에 가장 크게 기울고, 5 Hz로 두어 번 잦아든다 (끝도 0: 튀지 않는다. 팔 완충(11 Hz)에 묻히지 않게 느리고 크게)
            float s = (t - MedkitBeats[i]) * 1.1f + 0.05f; // 초
            float k = s < 0f || s > 0.5f ? 0f : Mathf.Sin(2f * Mathf.PI * 5f * s) * Mathf.Exp(-6f * (s - 0.05f));
            d += new Vector3(0.016f, 0.005f, 0f) * k;
            e += new Vector3(0f, 0f, 11f) * k;
        }
    }

    void GenericMove(float t, ref Vector3 d, ref Vector3 e)
    {
        // 그 밖의 쓰기(핫팩 등): 가슴 앞으로 가져와 두 번 주물러 흔들고 내린다 (전에는 0.44초 동안 멈춰 있었다)
        float r = OutCubic(t / 0.25f) * (1f - Win(t, 0.78f, 0.97f));
        d = new Vector3(-0.12f, 0.1f, -0.12f) * r;
        e = new Vector3(-35f, -20f, 0f) * r;
        float k = Bump(t, 0.42f, 0.05f, 0.08f) - 0.7f * Bump(t, 0.58f, 0.05f, 0.08f);
        d += new Vector3(0.01f, 0.006f, 0f) * k;
        e += new Vector3(0f, 0f, 12f) * k;
    }

    // ---------- 왼손 거들기 (뚜껑 비틀기·고리 당기기·구급상자 뚜껑 열기) ----------

    // 왼손이 거드는 정도 (0~1)와 손전등을 주머니에 넣어 둔 정도
    float UseGrip()
    {
        if (!UseSolve || move != Move.Use || moveT >= 1f || heldModel == null) return 0f;
        float t = moveT;
        switch (useKind)
        {
            case UseGesture.Drink: return Win(t, 0.06f, 0.12f) * (1f - Win(t, CapLiftEnd - 0.02f, CapLiftEnd + 0.04f));
            case UseGesture.Eat: return useOpens ? Win(t, 0.08f, 0.14f) * (1f - Win(t, 0.27f, 0.32f)) : 0f;
            case UseGesture.Medkit: return Win(t, 0.10f, 0.17f) * (1f - Win(t, 0.33f, 0.40f));
            default: return 0f;
        }
    }

    float UseDip()
    {
        if (!UseSolve || move != Move.Use || moveT >= 1f) return 0f;
        float t = moveT;
        switch (useKind)
        {
            case UseGesture.Drink: return Win(t, 0f, 0.06f) * (1f - Win(t, CapLiftEnd + 0.04f, CapLiftEnd + 0.14f));
            case UseGesture.Eat: return useOpens ? Win(t, 0f, 0.08f) * (1f - Win(t, 0.33f, 0.43f)) : 0f;
            case UseGesture.Medkit: return Win(t, 0f, 0.10f) * (1f - Win(t, 0.40f, 0.50f));
            default: return 0f;
        }
    }

    // PoseLeft (pocketed 앞에서 한 번): 손전등을 넣어 둔 정도. 몸짓이 끊기거나 같은 것을 다시 써도 한 프레임에 튀어나오지 않고 0.26초에 걸쳐 올라온다
    float UseHideStep(float dt)
    {
        useHide = UseSolve ? Mathf.Max(UseDip(), Mathf.MoveTowards(useHide, 0f, dt / 0.26f)) : 0f;
        return useHide;
    }

    // PoseLeft·PoseLeftEmpty (SmashLeft 다음): 손전등을 든 손은 먼저 화면 아래로 내려 주머니에 꽂고, 물건 윗면을 손바닥으로 덮어 쥔다
    void UseLeft(ref Vector3 wrist, ref Quaternion forearm, ref Quaternion bend, bool holdingLight)
    {
        if (holdingLight)
        {
            float dip = useHide;
            if (dip > 0f)
            {
                wrist += new Vector3(-0.03f, -0.22f, -0.08f) * dip;
                forearm = Quaternion.Euler(40f * dip, 0f, -10f * dip) * forearm;
            }
        }
        float w = UseGrip();
        if (w <= 0f) return;
        // 빈 왼손은 화면 아래에서 올라와 붙고, 놓으면 화면 아래로 내려간다 (평소 자리에서 갑자기 나타나지 않게)
        if (!holdingLight)
        {
            float hide = (1f - w) * (1f - run);
            wrist += new Vector3(-0.03f, -0.22f, -0.08f) * hide;
            forearm = Quaternion.Euler(40f * hide, 0f, -10f * hide) * forearm;
        }
        // 물건 윗면 가운데와 물건의 위쪽: 물건 좌표에서 (시점을 숙여도 뚜껑에 맞게. 월드 위·월드 경계 상자는 물건이 기울면 어긋난다)
        if (!ItemTop(out var top, out var up)) return;
        float t = moveT;
        // 손바닥(+x 쪽)이 아래를 보고 손가락은 앞·오른쪽으로 (왼손)
        var palm = -up;                                                            // 손 +x
        var fingers = Vector3.ProjectOnPlane(new Vector3(0.5f, 0f, 0.87f), palm).normalized; // 손 +z
        var rot = Quaternion.LookRotation(fingers, Vector3.Cross(fingers, palm));  // 손 +y = z × x
        var at = new Vector3(0.012f + left.PalmGap, 0f, 0.055f);
        var pos = top + up * 0.012f - rot * at;
        if (useKind == UseGesture.Drink)
        {
            // 뚜껑을 옆에서 감싸 쥔다: 손바닥(+x)이 뚜껑(화면 오른쪽)을 보고, 손가락은 앞·위로 뚜껑을 감고 엄지는 위로 넘어간다. 팔뚝은 화면 왼쪽 아래에서 온다
            var palmN = Vector3.ProjectOnPlane(Vector3.right, up).normalized;
            var fz = Vector3.ProjectOnPlane(new Vector3(0.1f, 0.45f, 0.88f), palmN).normalized;
            rot = Quaternion.LookRotation(fz, Vector3.Cross(fz, palmN));
            var capC = top - up * 0.011f;                       // 뚜껑 가운데 (높이 약 2 cm의 반)
            pos = capC - palmN * 0.016f - rot * at;              // 손바닥이 뚜껑 옆면(반지름 약 1.6 cm)에 닿게
            CapStroke(t, out float angle, out _);
            var q = Quaternion.AngleAxis(-angle, up);            // 위에서 보아 시계 반대로 (뚜껑을 푸는 쪽)
            pos = capC + q * (pos - capC);
            rot = q * rot;
            pos += up * 0.045f * Win(t, CapTwist2End, CapLiftEnd); // 열린 뚜껑을 들어 뗀다
        }
        else if (useKind == UseGesture.Eat)
        {
            pos += up * 0.03f * Win(t, CanBeats[0] - 0.01f, CanBeats[0] + 0.05f); // 고리를 들어 올린다
        }
        else if (useKind == UseGesture.Medkit)
        {
            pos += (up * 0.05f + new Vector3(0f, 0f, -0.03f)) * Win(t, MedkitBeats[0] - 0.01f, MedkitBeats[0] + 0.07f); // 뚜껑을 들어 젖힌다
        }
        BlendLeftLock(ref wrist, ref forearm, ref bend, pos, rot, w);
    }

    // 들고 있는 물건의 윗면 가운데와 위쪽 (화면 좌표). 물건 좌표 경계 상자는 바꿔 들 때 한 번 잰다
    GameObject useTopFor;
    Vector3 useTopLocal, useUpLocal;

    bool ItemTop(out Vector3 top, out Vector3 up)
    {
        top = up = Vector3.zero;
        var mt = heldModel.transform;
        if (useTopFor != heldModel)
        {
            useTopFor = heldModel;
            useUpLocal = (heldSpec != null ? heldSpec.Axis : Vector3.up).normalized;
            var b = new Bounds(); bool first = true;
            foreach (var mf in heldModel.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; var rd = mf.GetComponent<Renderer>();
                if (mesh == null || rd == null || !rd.enabled) continue;
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var q = mt.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (first) { b = new Bounds(q, Vector3.zero); first = false; } else b.Encapsulate(q);
                }
            }
            if (first) { useTopFor = null; return false; }
            useTopLocal = b.center + useUpLocal * Support(b, useUpLocal);
        }
        top = handsRoot.InverseTransformPoint(mt.TransformPoint(useTopLocal));
        up = handsRoot.InverseTransformDirection(mt.TransformDirection(useUpLocal)).normalized;
        return true;
    }

    // 왼손 손가락: 뚜껑은 감아쥐고, 캔 고리는 손끝만 살짝 걸고, 구급상자 뚜껑은 편 손으로 누른다
    void UseLeftFingers(float[] pose)
    {
        float w = UseGrip();
        if (w <= 0f) return;
        if (useKind == UseGesture.Drink)
        {
            CapStroke(moveT, out _, out float loosen);
            HandRig.Blend(pose, HandRig.Fist, (0.6f - 0.35f * loosen) * w, pose); // 되돌려 다시 쥐는 동안 손가락을 조금 푼다
        }
        else if (useKind == UseGesture.Eat) HandRig.Blend(pose, HandRig.Fist, 0.25f * w, pose);
        else HandRig.Blend(pose, HandRig.Open, w, pose);
    }
}
