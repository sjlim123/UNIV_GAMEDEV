using UnityEngine;

// 엔딩 연출의 감염자 한 명 (2026-12-04). 게임의 좀비(Zombie: 길 찾기·플레이어·소리 두 개가 붙는다)는 쓰지 않고,
// 같은 몸(CharacterModels.Build: Tripo 감염자·군인·거인·새총)에 걸음걸이만 옮겨 왔다 (Zombie.AnimateZombie/AnimateHeavy와 같은 관절 움직임).
// 연출(EndingDirector)이 목표 자리·속도를 정해 준다: 걸어가기(Walk), 서서 흔들리기(Idle), 두 팔로 문 두드리기(Pound).
// 쫓는 동안(Chase) 팔을 앞으로 뻗는다. 길 찾기 없이 곧장 간다 (연출이 길 위에 목표를 잡는다)
public class EndingZombie : MonoBehaviour
{
    public enum Act { Walk, Idle, Pound }

    public Act act = Act.Idle;
    public Vector3 goal;               // 걸어갈 곳 (Walk)
    public bool hasGoal;
    public float maxSpeed = 1.4f;      // m/s
    public float accel = 1.6f;
    public bool chase;                 // 팔을 앞으로 뻗고 몸을 숙인다
    public Act arriveAct = Act.Idle;   // 목표에 닿으면
    public float arriveRadius = 0.6f;
    public Vector3? face;              // 서 있을 때 바라볼 곳
    public ZombieKind kind = ZombieKind.Normal;
    public float Speed { get; private set; }
    public bool Arrived { get; private set; }

    CharacterRig rig;
    Transform body, head, armL, armR, foreL, foreR, legL, legR, shinL, shinR;
    bool heavy;
    float phase, sway, groundY, poundPhase;
    Vector3 modelBase;
    int groundTick;
    float yawRate = 140f;

    // 몸을 짓는다. quality: Tripo 판 (0 낮음 ~ 3 매우 높음). 무리 속 감염자는 0 (삼각형 약 6천), 카메라 가까이는 높게.
    // shadows: 그림자 (먼 무리는 끈다)
    public static EndingZombie Spawn(Transform parent, Vector3 pos, float yaw, ZombieKind kind, int quality, bool shadows, int seed)
    {
        var go = new GameObject("EndingZombie");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        var z = go.AddComponent<EndingZombie>();
        z.kind = kind;
        var state = Random.state;
        Random.InitState(seed);
        FigureKind figure;
        int variant = 0;
        switch (kind)
        {
            case ZombieKind.Leather: figure = FigureKind.Leather; break;
            case ZombieKind.Ranged: figure = FigureKind.Slingshot; break;
            case ZombieKind.Heavy: figure = FigureKind.Giant; break;
            default: figure = FigureKind.Zombie; variant = Random.Range(0, 4); break;
        }
        float scale = kind == ZombieKind.Heavy ? 1.35f : kind == ZombieKind.Leather ? 1.06f : 1f;
        go.transform.localScale = Vector3.one * scale * Random.Range(0.94f, 1.06f);
        z.rig = CharacterModels.Build(go.transform, figure, variant);
        z.phase = Random.Range(0f, 20f);
        z.sway = Random.Range(0f, 10f);
        Random.state = state;
        z.heavy = kind == ZombieKind.Heavy;
        var r = z.rig;
        if (r != null)
        {
            z.body = r.Body; z.head = r.Head;
            z.armL = r.ArmL; z.armR = r.ArmR; z.foreL = r.ForeL; z.foreR = r.ForeR;
            z.legL = r.LegL; z.legR = r.LegR; z.shinL = r.ShinL; z.shinR = r.ShinR;
            if (r.Model != null) z.modelBase = r.Model.localPosition;
        }
        foreach (var q in go.GetComponentsInChildren<QualityLod>(true)) q.Apply(quality);
        foreach (var sr in go.GetComponentsInChildren<Renderer>(true))
            sr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        z.groundY = pos.y;
        z.groundTick = Random.Range(0, 6);
        return z;
    }

    public void WalkTo(Vector3 to, float speed, Act then = Act.Idle)
    {
        goal = to;
        hasGoal = true;
        maxSpeed = speed;
        arriveAct = then;
        act = Act.Walk;
        Arrived = false;
    }

    // 연출이 매 프레임 부른다 (Update 대신: 연출이 멈추면 모두 멈춘다)
    public void Tick(float dt)
    {
        var p = transform.position;
        float targetSpeed = 0f;
        if (act == Act.Walk && hasGoal)
        {
            var to = goal - p; to.y = 0;
            float dist = to.magnitude;
            // 멈출 거리 안에 들면 천천히 선다
            float stopDist = Speed * Speed / (2f * Mathf.Max(0.5f, accel)) + arriveRadius;
            targetSpeed = dist > stopDist ? maxSpeed : Mathf.Lerp(0f, maxSpeed, Mathf.Clamp01((dist - arriveRadius) / Mathf.Max(0.01f, stopDist - arriveRadius)));
            if (dist > 0.05f) Turn(Quaternion.LookRotation(to / dist, Vector3.up), dt);
            if (dist <= arriveRadius && Speed < 0.3f)
            {
                act = arriveAct;
                Arrived = true;
            }
        }
        else if (face.HasValue)
        {
            var to = face.Value - p; to.y = 0;
            if (to.sqrMagnitude > 0.01f) Turn(Quaternion.LookRotation(to.normalized, Vector3.up), dt * 0.5f);
        }
        Speed = Mathf.MoveTowards(Speed, targetSpeed, dt * accel);
        if (Speed > 0.001f) p += transform.forward * Speed * dt;
        // 땅 높이 (인도 턱·마당 바닥). 여섯 프레임에 한 번 재고 그 사이는 부드럽게
        if (++groundTick >= 6)
        {
            groundTick = 0;
            groundY = EndingRun.GroundY(p, groundY, 1.2f, 3f);
        }
        p.y = Mathf.MoveTowards(p.y, groundY, dt * 2.5f);
        transform.position = p;
        Animate(dt);
    }

    // 부드럽게 돈다: 멀면 빨리, 가까워지면 천천히 (일정한 속도로 돌다 뚝 서면 뻣뻣해 보였다)
    void Turn(Quaternion want, float dt)
    {
        var next = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-dt * 4.5f));
        transform.rotation = Quaternion.RotateTowards(transform.rotation, next, yawRate * dt);
    }

    // ---------- 움직임 (Zombie.cs의 걸음걸이를 옮겨 왔다) ----------

    void Animate(float dt)
    {
        if (act == Act.Pound) { AnimatePound(dt); return; }
        if (heavy) AnimateHeavy(dt, Speed);
        else AnimateZombie(dt, Speed);
    }

    void SetKnees(float amplitude, float limp = 0f)
    {
        float l = Mathf.Max(0, -Mathf.Cos(phase)), r = Mathf.Max(0, Mathf.Cos(phase));
        if (shinL != null) shinL.localRotation = Quaternion.Euler(4 + l * amplitude * (1 - limp), 0, 0);
        if (shinR != null) shinR.localRotation = Quaternion.Euler(4 + r * amplitude, 0, 0);
    }

    void SetElbows(float left, float right)
    {
        if (foreL != null) foreL.localRotation = Quaternion.Euler(left, 0, 0);
        if (foreR != null) foreR.localRotation = Quaternion.Euler(right, 0, 0);
    }

    void SetLegs(float amplitude)
    {
        if (legL != null) legL.localRotation = Quaternion.Euler(Mathf.Sin(phase) * amplitude, 0, 0);
        if (legR != null) legR.localRotation = Quaternion.Euler(-Mathf.Sin(phase) * amplitude, 0, 0);
    }

    void AnimateZombie(float dt, float speed)
    {
        phase += dt * (1.2f + speed * 2.6f);
        sway += dt;
        float walk = Mathf.Clamp01(speed / 2f);
        SetLegs(28 * walk);
        SetKnees(40 * walk + 3, kind == ZombieKind.Normal ? 0.6f : 0.2f);
        SetElbows(-14 + Mathf.Sin(phase * 0.9f) * 6, -10 + Mathf.Sin(phase * 0.9f + 1.2f) * 6);
        float armBase = chase ? -85f : -60f + 25f * (1f - walk) * 0.6f;
        float aL = armBase + Mathf.Sin(phase * 0.7f) * 8;
        float aR = armBase + Mathf.Sin(phase * 0.7f + 1.5f) * 8;
        float lean = 12 + (chase ? 6 : 0);
        if (armL != null) armL.localRotation = Quaternion.Euler(aL, 0, -6);
        if (armR != null) armR.localRotation = Quaternion.Euler(aR, 0, 6);
        if (body != null) body.localRotation = Quaternion.Euler(lean + Mathf.Sin(phase * 2) * 2, Mathf.Sin(phase) * 6, Mathf.Sin(phase * 0.5f) * 5);
        if (head != null) head.localRotation = Quaternion.Euler(Mathf.Sin(sway * 0.9f) * 10, Mathf.Sin(sway * 0.6f) * 18, 18 + Mathf.Sin(sway * 1.1f) * 9);
        Bob(walk);
    }

    void AnimateHeavy(float dt, float speed)
    {
        phase += dt * (0.9f + speed * 1.5f);
        sway += dt;
        float swing = Mathf.Clamp01(speed / 2.5f);
        SetLegs(24 * swing);
        SetKnees(30 * swing + 8);
        SetElbows(-20, -25);
        float s = Mathf.Sin(phase);
        float armBase = chase ? -40f : -20f;
        if (armL != null) armL.localRotation = Quaternion.Euler(armBase + s * 10 * swing, 0, -12);
        if (armR != null) armR.localRotation = Quaternion.Euler(armBase - s * 10 * swing, 0, 12);
        if (body != null) body.localRotation = Quaternion.Euler(20 + Mathf.Abs(s) * 4, s * 8, s * 10 * (0.4f + swing));
        if (head != null) head.localRotation = Quaternion.Euler(10 + Mathf.Sin(sway * 0.5f) * 6, Mathf.Sin(sway * 0.3f) * 10, Mathf.Sin(sway * 0.4f) * 8);
        Bob(swing);
    }

    // 두 팔을 번갈아 치켜들었다 내려찍는다 (방공호 문을 두드린다). 몸이 앞으로 실렸다 돌아온다
    void AnimatePound(float dt)
    {
        poundPhase += dt * (heavy ? 4.2f : 5.6f);
        sway += dt;
        float a = Mathf.Sin(poundPhase), b = Mathf.Sin(poundPhase + Mathf.PI * 0.85f);
        float hitL = Mathf.Max(0, a), hitR = Mathf.Max(0, b);
        if (armL != null) armL.localRotation = Quaternion.Euler(-150f + 95f * hitL, 0, -10);
        if (armR != null) armR.localRotation = Quaternion.Euler(-150f + 95f * hitR, 0, 10);
        SetElbows(-30 + 20 * hitL, -30 + 20 * hitR);
        if (body != null) body.localRotation = Quaternion.Euler(10 + 10 * Mathf.Max(hitL, hitR), Mathf.Sin(sway * 1.3f) * 4, (hitL - hitR) * 5);
        if (head != null) head.localRotation = Quaternion.Euler(-6 + Mathf.Sin(sway * 2f) * 6, Mathf.Sin(sway * 0.8f) * 10, Mathf.Sin(sway * 1.1f) * 6);
        phase += dt * 0.6f;
        SetLegs(4);
        SetKnees(10);
        Bob(0);
    }

    // 다리를 질질 끌며 걸을 때 몸이 위아래로 출렁인다 (게임 좀비에는 없는 것: 무리가 한꺼번에 미끄러지듯 보이지 않게)
    void Bob(float walk)
    {
        if (rig == null || rig.Model == null) return;
        rig.Model.localPosition = modelBase + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * 0.035f * walk);
    }

    // 문을 두드리는 순간 (연출이 소리를 낼 때 쓴다): 팔이 내려와 닿는 박자
    public bool PoundHitThisFrame(float dt)
    {
        if (act != Act.Pound) return false;
        float before = poundPhase - dt * (heavy ? 4.2f : 5.6f);
        return Mathf.Floor((before + Mathf.PI * 0.5f) / (Mathf.PI * 2f)) != Mathf.Floor((poundPhase + Mathf.PI * 0.5f) / (Mathf.PI * 2f));
    }
}
