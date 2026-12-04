using UnityEngine;

// 공격 몸짓 다듬기 (2026-12-04 모션 다듬기 4단계. 사용자: "모든 모델링 모션이 부자연스럽기 때문에 다듬어야 합니다. 특히 플레이어 팔 동작",
// "모션과 소리 싱크를 중요히 작업해야 합니다").
// 전에는 라이터·물건 내밀기, 버리기, 새총이 한 줄짜리 sin·smoothstep이라 준비도 여운도 없었고(같은 길로 나갔다 돌아왔다),
// 새총은 돌이 누른 프레임에 날아가는데 튕기는 소리는 0.06초 뒤에 났다. 두 손 내리찍기는 끝나고 돌아올 때 방망이가 손 안에서 반 바퀴 더 돌았다.
// 휘두르는 소리는 정해 둔 때에 '시작'만 맞췄다: 녹음마다 가장 큰 순간이 0.04~0.17초 뒤라 맞는 순간보다 최대 0.13초 늦게 울렸다.
// 여기서 다루는 것 (모두 PlayerHands.Melee.cs의 키 몸짓 틀을 그대로 쓴다):
//  - 물건 내밀기(ItemJab): 살짝 당겼다가 내지르고, 조금 지나쳤다 돌아온다. 맞는 순간 0.10초는 예전과 같다 (라이터 불 붙이기 밸런스 그대로)
//  - 버리기(TossFlick): 물건은 누른 순간 손을 떠나므로 준비 없이 바로 앞·아래로 휙 내리고, 손가락은 0.01~0.05초에 펴진다
//  - 새총(SlingRelease): 0.07초 동안 고무줄을 끝까지 당기며 갈래가 살짝 뒤로 젖혀지고, 놓는 순간 돌이 날아가고 튕기는 소리가 나며 갈래가 앞으로 튄다 (PlayerCombat이 이 때에 맞춰 쏜다)
//  - 두 손 내리찍기 돌아오기(SmashDBack·SmashRBack): 예전에는 손이 화면 아래 가장자리에 머문 채 방망이가 반 바퀴(167도) 풀리며 돌아가는 것이 0.3초 동안 보였다.
//    이제 손을 먼저 화면 아래 깊이(58 cm) 내리고, 내려간 뒤에 짧게 풀어 올라온다 (도는 모습이 보이는 시간이 약 5분의 1. 긴 방망이 끝은 잠깐 화면 오른쪽 아래를 지난다)
//  - 휘두르는 소리: 녹음에서 가장 큰 순간(PeakOf)이 무기가 맞기 WhooshLead 초 전(가장 빠른 때)에 오게 PlayerCombat이 낸다
// 두 손으로 드는 물건(엔진)의 밀치기·버리기는 PlayerHands.Carry.cs의 예전 몸짓 그대로다 (CarryOwnsMove).
public partial class PlayerHands
{
    // 시험·비교용: 끄면 예전 몸짓·예전 소리 박자 (전후 장면을 같은 판에서 찍는다)
    public static bool AttackSolve = true;

    // 휘두르는 소리가 가장 큰 때: 맞는 순간보다 이만큼 먼저 (무기가 가장 빠른 때. 맞는 소리와 겹쳐 묻히지 않게)
    public const float WhooshLead = 0.02f;

    // 두 손 물건은 예전 내밀기·버리기 (PlayerHands.Carry.cs의 밀치기·놓기)
    bool CarryOwnsMove => TwoHandHeld;
    bool KeyedJab => AttackSolve && !CarryOwnsMove;
    bool KeyedToss => AttackSolve && !CarryOwnsMove;

    // 무기가 아닌 것(라이터·병·통조림…)으로 내밀기: 맞는 순간 0.10초 (예전과 같다)
    static readonly MeleeSpec ItemJab = new MeleeSpec
    {
        L = 0.34f, Speed = 1f, Contact = 0.10f, TrailFrom = 0.035f, TrailTo = 0.17f, Whoosh = 0f, // 궤적: 망치·막대처럼 꼬리가 달린 것만 (내지르기~지나침)
        D = new MTrack(K0(0f, Vector3.zero), K0(0.035f, V(0.010f, -0.010f, -0.035f)),
            K(0.10f, V(-0.060f, 0.035f, 0.200f), V(-0.6f, 0.3f, 3.0f)),
            K0(0.125f, V(-0.070f, 0.040f, 0.235f)), KA(0.17f, V(-0.055f, 0.030f, 0.180f)), K0(0.34f, Vector3.zero)),
        R = new MTrack(K0(0f, Vector3.zero), K0(0.035f, V(4f, 3f, 0f)), KA(0.10f, V(-6f, -8f, 0f)),
            K0(0.125f, V(-7f, -9f, 0f)), KA(0.17f, V(-5f, -7f, 0f)), K0(0.34f, Vector3.zero)),
        Cam = new MTrack(K0(0f, Vector3.zero), KA(0.04f, V(-0.2f, 0.2f, 0f)), KA(0.11f, V(0.6f, -0.4f, 0.3f)), K0(0.34f, Vector3.zero)),
        Yaw = new MTrack(K0(0f, Vector3.zero), KA(0.04f, V(2f, 0, 0)), KA(0.11f, V(-3f, 0, 0)), K0(0.34f, Vector3.zero)),
        RecoilMove = 0.012f, RecoilTurn = 4f, FleshSlow = 0.85f, FleshSlowTime = 0.04f,
    };

    // 버리기: 물건은 누른 순간 날아간다(PlayerHotbar.Drop) → 준비 없이 바로 앞·아래로 휙, 손가락은 곧바로 편다. Contact = 손을 놓는 때
    static readonly MeleeSpec TossFlick = new MeleeSpec
    {
        L = 0.36f, Speed = 1f, Contact = 0.03f, TrailFrom = -1f, TrailTo = -1f, Whoosh = 0f,
        D = new MTrack(K0(0f, Vector3.zero), K(0.06f, V(-0.020f, -0.050f, 0.130f), V(-0.2f, -0.6f, 0.6f)),
            K0(0.12f, V(-0.025f, -0.075f, 0.150f)), KA(0.20f, V(-0.015f, -0.050f, 0.090f)), K0(0.36f, Vector3.zero)),
        R = new MTrack(K0(0f, Vector3.zero), K(0.06f, V(30f, 0f, -4f), V(300f, 0f, -30f)),
            K0(0.12f, V(40f, 0f, -5f)), KA(0.20f, V(25f, 0f, -3f)), K0(0.36f, Vector3.zero)),
        Cam = new MTrack(K0(0f, Vector3.zero), KA(0.06f, V(0.4f, 0f, 0f)), K0(0.36f, Vector3.zero)),
        Yaw = new MTrack(K0(0f, Vector3.zero), K0(0.36f, Vector3.zero)),
        RecoilMove = 0f, RecoilTurn = 0f,
    };

    // 새총: 0.07초 동안 끝까지 당기며 갈래 위쪽이 내 쪽으로 6도 젖혀지고, 놓는 순간(Contact) 돌이 날아가며 갈래가 앞으로 튀었다가 조금 지나쳐 가라앉는다
    static readonly MeleeSpec SlingRelease = new MeleeSpec
    {
        L = 0.40f, Speed = 1f, Contact = 0.07f, TrailFrom = -1f, TrailTo = -1f, Whoosh = 0f,
        D = new MTrack(K0(0f, Vector3.zero), K0(0.07f, V(0f, 0.005f, 0.020f)), K0(0.10f, V(0f, 0.030f, 0.070f)),
            KA(0.18f, V(0f, 0.012f, 0.035f)), K0(0.40f, Vector3.zero)),
        R = new MTrack(K0(0f, Vector3.zero), K0(0.07f, V(-6f, 0f, 0f)), K0(0.10f, V(9f, 0f, 2f)),
            KA(0.18f, V(-2f, 0f, 0f)), K0(0.40f, Vector3.zero)),
        Cam = new MTrack(K0(0f, Vector3.zero), K0(0.07f, V(-0.3f, 0f, 0f)), KA(0.10f, V(0.6f, 0f, 0f)), K0(0.40f, Vector3.zero)),
        Yaw = new MTrack(K0(0f, Vector3.zero), K0(0.40f, Vector3.zero)),
        RecoilMove = 0f, RecoilTurn = 0f,
    };

    // 두 손 내리찍기 돌아오기 (0.66초부터): 돌림은 0.74초까지 거의 그대로 두고 손을 화면 아래 58 cm까지 내린 뒤, 0.74~0.87초에 풀고(0) 1초에 든 자세로 올라온다.
    // 0.66초의 돌림 193도는 반대쪽 167도와 같은 자세라 그쪽으로 적어 이어 붙인다 (두 트랙이 같은 자세·속도 0에서 만난다. 예전 트랙도 같은 자세들을 지나 풀렸다)
    static readonly MTrack SmashDBack = new MTrack(K0(0.66f, V(-0.180f, -0.255f, -0.050f)),
        K0(0.73f, V(-0.100f, -0.550f, -0.120f)),
        K0(0.87f, V(-0.050f, -0.580f, -0.120f)),
        K0(1.00f, Vector3.zero));
    static readonly MTrack SmashRBack = new MTrack(K0(0.66f, V(86.24f, -110.06f, -91.85f)),
        K0(0.74f, V(83.65f, -106.76f, -89.09f)),
        K0(0.87f, Vector3.zero), K0(1.00f, Vector3.zero));
    const float SmashBackFrom = 0.66f;

    // ApplyMelee: 돌아오는 트랙을 쓰는가
    bool MeleeBack(MeleeSpec m, float s) => AttackSolve && m == BatSmash && s >= SmashBackFrom;

    // ApplyMelee: 몸짓마다 손가락 (버리기는 놓는 때에 편다)
    void AttackFingers(MeleeSpec m, float s)
    {
        if (m == TossFlick) HandRig.Blend(target, HandRig.Open, Mathf.Clamp01((s - 0.01f) / 0.04f), target);
    }
}
