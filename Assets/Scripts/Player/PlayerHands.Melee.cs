using UnityEngine;

// 근접 공격 몸짓 (2026-12-03, 멘토링 피드백 '칼·방망이 휘두르기가 로블록스처럼 삐걱이고 부자연스럽다').
// 예전 몸짓은 구간마다 sin·smoothstep을 이어 붙여, 방망이는 내려치는 순간 한 프레임 만에 0 → 초당 670도로 튀고 같은 길로 되돌아왔고(와이퍼),
// 단검은 구간마다 멈췄다. 이제 몸짓마다 키(표 시간, 값, 속도)를 3차 에르미트로 이어 속도가 끊기지 않는다:
// 준비(젖히기) → 짧게 버팀 → 빠르게 내려침(맞는 순간에 가장 빠르다) → 지나쳐 휘두름 → 화면 아래로 빠졌다가 돌아옴.
// 손목 자리(D, 화면 좌표 m), 손 돌림(R, 회전 벡터 도), 카메라(CAM, 도: x 숙임, y 오른쪽, z 왼쪽으로 갸웃), 왼손 몸통 돌림(YAW, 도)을 함께 움직인다.
// 팔뚝은 손목 이동의 65%만 따라가 팔꿈치가 어깨 쪽에 남는다 (손목만 도는 막대처럼 보이지 않게).
// 키 수치는 오프라인 시뮬레이터로 맞췄다: Docs/멘토링3_미리보기/31_휘두르기/설계안_최종.md
public partial class PlayerHands
{
    // ---------- 키와 트랙 ----------

    // 키 하나: 표 시간 t(초), 값 v, 속도 m(표 1초당). Auto면 이웃 키로 속도를 정한다 (값이 꺾이는 성분은 0: 넘치지 않는다)
    struct MKey { public float t; public Vector3 v, m; public bool Auto; }
    static MKey K(float t, Vector3 v, Vector3 m) => new MKey { t = t, v = v, m = m };
    static MKey K0(float t, Vector3 v) => new MKey { t = t, v = v, m = Vector3.zero };
    static MKey KA(float t, Vector3 v) => new MKey { t = t, v = v, Auto = true };
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    sealed class MTrack
    {
        readonly MKey[] k;

        public MTrack(params MKey[] keys)
        {
            k = keys;
            for (int i = 0; i < k.Length; i++)
            {
                if (!k[i].Auto) continue;
                if (i == 0 || i == k.Length - 1) { k[i].m = Vector3.zero; continue; }
                var a = k[i - 1]; var b = k[i]; var c = k[i + 1];
                var slope = (c.v - a.v) / (c.t - a.t);
                for (int j = 0; j < 3; j++)
                    if ((b.v[j] - a.v[j]) * (c.v[j] - b.v[j]) <= 0f) slope[j] = 0f;
                k[i].m = slope;
            }
        }

        public float End => k[k.Length - 1].t;

        int Seg(float s)
        {
            int i = 0;
            while (i < k.Length - 2 && s > k[i + 1].t) i++;
            return i;
        }

        public Vector3 Eval(float s)
        {
            if (s <= k[0].t) return k[0].v;
            if (s >= End) return k[k.Length - 1].v;
            int i = Seg(s);
            var a = k[i]; var b = k[i + 1];
            float h = b.t - a.t, u = (s - a.t) / h, u2 = u * u, u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * a.v + (u3 - 2 * u2 + u) * h * a.m + (-2 * u3 + 3 * u2) * b.v + (u3 - u2) * h * b.m;
        }

        // 표 1초당 변화 (맞는 순간 반동 방향을 정할 때)
        public Vector3 Vel(float s)
        {
            if (s <= k[0].t || s >= End) return Vector3.zero;
            int i = Seg(s);
            var a = k[i]; var b = k[i + 1];
            float h = b.t - a.t, u = (s - a.t) / h, u2 = u * u;
            return ((6 * u2 - 6 * u) * a.v + (3 * u2 - 4 * u + 1) * h * a.m + (-6 * u2 + 6 * u) * b.v + (3 * u2 - 2 * u) * h * b.m) / h;
        }
    }

    // 몸짓 하나: 표 길이 L에 빠르기 Speed를 곱한 것이 실제 길이. 맞는 순간·궤적·휘두르는 소리는 표 시간
    sealed class MeleeSpec
    {
        public float L, Speed = 1f, Contact, TrailFrom, TrailTo, Whoosh;
        public MTrack D, R, Cam, Yaw, LeftCounter;
        // 두 손 내리찍기: 왼손이 손잡이를 쥐는 정도(x), 왼손을 내리는 자리(화면 m), 손전등을 주머니에 넣어 둔 표 시간
        public MTrack LeftLock, LeftDip;
        public float PocketFrom = -1f, PocketTo = -1f;
        public float RecoilMove, RecoilTurn; // 벽을 쳤을 때 튕기는 크기 (m, 도)
        public float FleshSlow = 1f, FleshSlowTime; // 살을 쳤을 때 밀고 들어가며 느려지는 배율·시간 (초)
        public float RealTime => L * Speed;
        public float RealContact => Contact * Speed;
        public float RealWhoosh => Whoosh * Speed;
    }

    // ---------- 몸짓 표 ----------

    // 야구 배트 (한 손, Upright): 맞는 순간 0.30초 (예전과 같아 밸런스는 그대로)
    // 2026-12-04 사용자 "마지막 모션이 찌르기처럼 된다 → 위에서 아래로, 오른쪽에서 왼쪽 대각선 아래로 내리치게":
    //  - 전에는 손이 화면 가운데 높이까지만 올라갔고, 돌아올 때 방망이 끝이 뒤(카메라 쪽)를 본 채 손이 앞·위로 올라와 손잡이 끝으로 찌르는 것처럼 보였다.
    //  - 이제 손을 오른쪽 위(화면 안)로 더 들어 올렸다가 왼쪽 아래로 가르고, 끝은 내려치는 내내 앞·왼쪽을 본다. 손은 화면 아래로 빠지지 않고 왼쪽 아래에 남아 내리친 방망이가 보인다.
    //    돌아올 때는 끝이 앞(카메라 반대쪽)을 본 채 손이 내려갔다가 세워지며 든 자세가 된다 (1판은 같은 길로 크게 되돌아와 와이퍼처럼 보였다).
    //  - 키는 방망이 끝 방향(화면에서 본 각도·앞쪽 성분)에서 거꾸로 셈했다: 젖힘 50도·뒤 0.62 → 맞는 순간 128도·앞 0.42 → 끝 212도·앞 0.40 → 돌아옴 150도·앞 0.75
    static readonly MeleeSpec BatSwing = new MeleeSpec
    {
        L = 0.76f, Speed = 0.909f, Contact = 0.33f, TrailFrom = 0.25f, TrailTo = 0.43f, Whoosh = 0.209f,
        D = new MTrack(K0(0f, Vector3.zero),
            K(0.16f, V(0.095f, 0.190f, -0.095f), V(0.159f, 0.318f, -0.159f)),
            K0(0.22f, V(0.100f, 0.200f, -0.100f)),
            K(0.33f, V(-0.040f, 0.030f, 0.100f), V(-2.591f, -1.773f, 0.886f)),
            K0(0.44f, V(-0.280f, -0.060f, 0.030f)),
            K(0.50f, V(-0.320f, -0.120f, 0.000f), V(0.361f, -0.389f, -0.222f)),
            K(0.62f, V(-0.150f, -0.200f, -0.050f), V(1.231f, 0.462f, 0.000f)),
            K0(0.76f, Vector3.zero)),
        R = new MTrack(K0(0f, Vector3.zero),
            K(0.16f, V(-18.25f, -3.30f, -18.45f), V(-32.0f, -5.3f, -31.1f)),
            K0(0.22f, V(-20.09f, -3.33f, -19.57f)),
            K(0.33f, V(47.42f, 8.71f, 48.25f), V(466.1f, 276.7f, 938.4f)),
            K0(0.44f, V(48.27f, 37.26f, 118.07f)),
            K(0.50f, V(38.12f, 43.06f, 126.37f), V(80.2f, -89.1f, -170.6f)),
            K(0.62f, V(77.15f, 5.17f, 56.65f), V(-146.6f, -165.6f, -486.0f)),
            K0(0.76f, Vector3.zero)),
        Cam = new MTrack(K0(0f, Vector3.zero), KA(0.18f, V(-1.0f, 1.5f, -0.8f)), K0(0.24f, V(-1.1f, 1.6f, -0.9f)),
            KA(0.36f, V(1.5f, -2.0f, 1.8f)), K0(0.46f, V(1.8f, -2.6f, 2.4f)), K0(0.76f, Vector3.zero)),
        Yaw = new MTrack(K0(0f, Vector3.zero), KA(0.17f, V(7f, 0, 0)), K0(0.24f, V(8f, 0, 0)),
            KA(0.34f, V(-5f, 0, 0)), K0(0.46f, V(-9f, 0, 0)), K0(0.76f, Vector3.zero)),
        LeftCounter = new MTrack(K0(0f, Vector3.zero), KA(0.22f, V(0.03f, 0.04f, 0.04f)), KA(0.38f, V(-0.04f, -0.07f, -0.08f)), K0(0.76f, Vector3.zero)),
        RecoilMove = 0.03f, RecoilTurn = 10f, FleshSlow = 0.7f, FleshSlowTime = 0.08f,
    };

    // 단검 정방향 (오른쪽 위 → 왼쪽 아래): 맞는 순간 0.14초
    static readonly MeleeSpec SlashForehand = new MeleeSpec
    {
        L = 0.58f, Speed = 0.85f, Contact = 0.165f, TrailFrom = 0.11f, TrailTo = 0.245f, Whoosh = 0.09f,
        D = new MTrack(K0(0f, Vector3.zero),
            K0(0.095f, V(0.090f, 0.140f, -0.050f)),
            K(0.16f, V(-0.060f, 0.060f, 0.100f), V(-4.253f, -2.532f, 0.709f)),
            K0(0.245f, V(-0.330f, -0.110f, 0.020f)),
            K(0.29f, V(-0.340f, -0.125f, 0.010f), V(0f, 0f, -0.202f)),
            K(0.43f, V(-0.110f, -0.110f, -0.015f), V(1.019f, 0.185f, 0f)),
            K0(0.58f, Vector3.zero)),
        R = new MTrack(K0(0f, Vector3.zero),
            K0(0.10f, V(-42.79f, 15.42f, -8.15f)),
            K(0.16f, V(-18.95f, -0.79f, 43.59f), V(-90.5f, -501.3f, 1618.8f)),
            K0(0.255f, V(-80.54f, -28.64f, 128.04f)),
            K(0.29f, V(-78.66f, -27.69f, 126.81f), V(66.9f, 0f, -55.1f)),
            K(0.43f, V(-63.97f, -54.28f, 70.13f), V(167.2f, 0f, -433.6f)),
            K0(0.58f, Vector3.zero)),
        Cam = new MTrack(K0(0f, Vector3.zero), KA(0.10f, V(-0.4f, 0.8f, -0.5f)), KA(0.19f, V(0.6f, -1.0f, 0.9f)), K0(0.27f, V(0.7f, -1.2f, 1.1f)), K0(0.58f, Vector3.zero)),
        Yaw = new MTrack(K0(0f, Vector3.zero), K0(0.10f, V(4f, 0, 0)), KA(0.18f, V(-3f, 0, 0)), K0(0.26f, V(-5f, 0, 0)), K0(0.58f, Vector3.zero)),
        RecoilMove = 0.015f, RecoilTurn = 6f, FleshSlow = 0.8f, FleshSlowTime = 0.05f,
    };

    // 단검 역방향 (왼쪽 위 → 오른쪽 아래): 맞는 순간 0.157초
    static readonly MeleeSpec SlashBackhand = new MeleeSpec
    {
        L = 0.58f, Speed = 0.85f, Contact = 0.185f, TrailFrom = 0.135f, TrailTo = 0.27f, Whoosh = 0.11f,
        D = new MTrack(K0(0f, Vector3.zero),
            K0(0.12f, V(-0.210f, 0.130f, -0.100f)),
            K(0.185f, V(-0.160f, 0.030f, 0.050f), V(3.076f, -2.856f, 1.318f)),
            K0(0.27f, V(0.070f, -0.130f, 0.020f)),
            K(0.32f, V(0.080f, -0.145f, 0.010f), V(0f, 0f, -0.177f)),
            K(0.45f, V(0.040f, -0.080f, -0.010f), V(-0.308f, 0.552f, 0f)),
            K0(0.58f, Vector3.zero)),
        R = new MTrack(K0(0f, Vector3.zero),
            K0(0.125f, V(-56.40f, -26.07f, 29.86f)),
            K(0.185f, V(-16.56f, -14.55f, 12.92f), V(704.1f, 718.8f, -821.9f)),
            K0(0.28f, V(-4.51f, 65.75f, -69.22f)),
            K0(0.32f, V(-0.78f, 66.75f, -69.69f)),
            K(0.45f, V(-13.52f, 22.83f, -27.57f), V(0f, -231.1f, 256.4f)),
            K0(0.58f, Vector3.zero)),
        Cam = new MTrack(K0(0f, Vector3.zero), KA(0.125f, V(-0.4f, -0.8f, 0.5f)), KA(0.21f, V(0.6f, 1.0f, -0.9f)), K0(0.29f, V(0.7f, 1.2f, -1.1f)), K0(0.58f, Vector3.zero)),
        Yaw = new MTrack(K0(0f, Vector3.zero), K0(0.125f, V(-5f, 0, 0)), KA(0.20f, V(3f, 0, 0)), K0(0.28f, V(5f, 0, 0)), K0(0.58f, Vector3.zero)),
        RecoilMove = 0.015f, RecoilTurn = 6f, FleshSlow = 0.8f, FleshSlowTime = 0.05f,
    };

    // 주먹 (빈손): 맞는 순간 0.09초 (예전과 같다)
    static readonly MeleeSpec FistPunch = new MeleeSpec
    {
        L = 0.32f, Speed = 1f, Contact = 0.09f, TrailFrom = -1f, TrailTo = -1f, Whoosh = 0.05f,
        D = new MTrack(K0(0f, Vector3.zero), K0(0.05f, V(0.015f, -0.015f, -0.040f)),
            K(0.09f, V(-0.065f, 0.050f, 0.235f), V(-1.64f, 1.33f, 5.55f)),
            K0(0.105f, V(-0.075f, 0.058f, 0.265f)), KA(0.15f, V(-0.062f, 0.046f, 0.215f)), K0(0.32f, Vector3.zero)),
        R = new MTrack(K0(0f, Vector3.zero), K0(0.05f, V(4f, 0f, -6f)), KA(0.09f, V(-8f, -12f, 22f)),
            K0(0.105f, V(-9f, -14f, 25f)), KA(0.15f, V(-7f, -11f, 20f)), K0(0.32f, Vector3.zero)),
        Cam = new MTrack(K0(0f, Vector3.zero), KA(0.05f, V(-0.3f, 0.3f, 0f)), KA(0.11f, V(0.8f, -0.6f, 0.6f)), K0(0.32f, Vector3.zero)),
        Yaw = new MTrack(K0(0f, Vector3.zero), KA(0.05f, V(3f, 0, 0)), KA(0.11f, V(-5f, 0, 0)), K0(0.32f, Vector3.zero)),
        RecoilMove = 0.012f, RecoilTurn = 4f, FleshSlow = 0.85f, FleshSlowTime = 0.04f,
    };

    // 방망이 두 손 내리찍기 (아이템 사용 키, 기본 우클릭. 2026-12-03 사용자 요청): 1초, 맞는 순간 0.45초.
    // 오른손이 방망이를 머리 오른쪽 위·바깥(화면 밖)으로 들어 올려 버텼다가, 팔 → 손목 순서로 오른쪽 위에서 가운데를 비스듬히 가르며 내리찍고,
    // 아래로 지나쳐 화면 오른쪽 아래·가장자리를 따라 올라온다 (12-03 2판: 1판은 젖힐 때 팔이 카메라 앞을 덮었고 맞는 순간 방망이가 끝만 보였다)
    // 왼손은 손전등을 가슴 주머니에 꽂고(화면 아래로 내림, 불빛은 가슴에서 계속 비춘다) 0.08~0.22초에 손잡이를 감아쥐었다가 0.6~0.7초에 놓고 손전등을 다시 든다
    static readonly MeleeSpec BatSmash = new MeleeSpec
    {
        L = 1.00f, Speed = 1f, Contact = 0.45f, TrailFrom = 0.37f, TrailTo = 0.52f, Whoosh = 0.33f,
        D = new MTrack(K0(0f, Vector3.zero),
            K(0.14f, V(0.060f, 0.065f, -0.160f), V(0.039f, 0.631f, -0.910f)),
            K(0.26f, V(0.062f, 0.180f, -0.252f), V(0f, 0.163f, -0.160f)),
            K0(0.31f, V(0.060f, 0.185f, -0.257f)),
            K(0.395f, V(0.008f, 0.110f, -0.200f), V(-0.669f, -1.101f, 1.023f)),
            K(0.425f, V(-0.016f, 0.058f, -0.139f), V(-0.822f, -1.699f, 2.022f)),
            K(0.45f, V(-0.037f, 0.016f, -0.089f), V(-0.991f, -1.893f, 0.638f)),
            K0(0.58f, V(-0.170f, -0.235f, -0.040f)),
            K0(0.66f, V(-0.180f, -0.255f, -0.050f)),
            K(0.83f, V(-0.007f, -0.187f, -0.040f), V(0.074f, 0.584f, 0.094f)),
            K0(1.00f, Vector3.zero)),
        // 손이 맞기 직전에 약 145도 뒤집혀 맞는 순간 171도, 지나쳐 휘두르며 180도를 넘고 끝에는 한 바퀴(360도 = 든 자세)가 된다.
        // 0으로 되돌리면 방망이가 머리 위로 끌려 돌아오므로, 줄이거나 감싸지(wrap) 않는다 (AngleAxis는 360도도 그대로 든 자세)
        // (4단계부터는 0.66초 뒤를 PlayerHands.Attack.cs의 SmashDBack·SmashRBack이 맡는다: 손을 화면 아래 깊이 내린 뒤에 풀어 도는 모습이 거의 보이지 않게)
        R = new MTrack(K0(0f, Vector3.zero),
            K(0.14f, V(-6.41f, 3.11f, -0.74f), V(-65.5f, 40.9f, 0f)),
            K(0.26f, V(-19.68f, 27.66f, 4.27f), V(-35.6f, 0f, 0f)),
            K0(0.32f, V(-21.07f, 27.43f, 4.20f)),
            K(0.395f, V(6.73f, 19.99f, 15.08f), V(1032.0f, 766.6f, 569.4f)),
            K(0.425f, V(10.82f, 103.70f, 28.98f), V(-416.6f, 2432.9f, 699.6f)),
            K(0.45f, V(-19.91f, 160.17f, 57.66f), V(-1909.9f, 746.9f, 1446.4f)),
            K0(0.54f, V(-92.03f, 131.14f, 105.41f)),
            K0(0.66f, V(-99.34f, 126.78f, 105.80f)),
            K(0.83f, V(-142.41f, 181.84f, 151.73f), V(-253.5f, 323.9f, 270.2f)),
            K0(1.00f, V(-185.51f, 236.89f, 197.66f))),
        Cam = new MTrack(K0(0f, Vector3.zero), K0(0.30f, V(-1.5f, 0.8f, -0.8f)), K(0.42f, V(1.2f, -0.3f, 0.4f), V(23.9f, -8.6f, 10.0f)),
            K0(0.53f, V(4.0f, -1.2f, 1.5f)), K0(1.00f, Vector3.zero)),
        Yaw = new MTrack(K0(0f, Vector3.zero), K0(1f, Vector3.zero)),
        LeftDip = new MTrack(K0(0f, Vector3.zero), K0(0.09f, V(1f, 0, 0)), K0(0.66f, V(1f, 0, 0)), K0(1.00f, Vector3.zero)),
        // 왼손은 젖히는 동안 화면 아래에 있다가 내려치기 시작에 손잡이를 잡는다 (젖힐 때부터 쥐면 왼팔이 화면을 대각선으로 가렸다)
        LeftLock = new MTrack(K0(0f, Vector3.zero), K0(0.29f, Vector3.zero), K0(0.39f, V(1f, 0, 0)), K0(0.60f, V(1f, 0, 0)), K0(0.70f, Vector3.zero), K0(1f, Vector3.zero)),
        RecoilMove = 0.03f, RecoilTurn = 6f, FleshSlow = 0.7f, FleshSlowTime = 0.1f, // 돌림이 163도까지 가서 튕김은 6도만 (180도를 넘지 않게)
    };
    // 왼손이 쥐는 자리: 오른손 쥔 곳에서 손잡이 끝 쪽으로 7.5 cm (Tripo 방망이는 새끼손가락이 손잡이 끝 위)
    const float SmashHandleOffset = 0.075f;

    // ---------- 상태 ----------

    MeleeSpec melee;                 // 지금 하는 키 몸짓 (없으면 예전 몸짓)
    Vector3 moveD, moveR;            // 이번 프레임의 손목 이동·손 돌림 (팔뚝 따라가기, 끊길 때 이어 붙이기)
    Vector3 carryD, carryR;          // 몸짓을 끊고 새로 시작할 때 남은 자세 (0.1초에 걸쳐 0으로)
    float meleeEnv;                  // 몸짓 중인 정도 (달리기 팔 젓기를 줄인다)
    float meleeYaw;                  // 왼손 몸통 돌림 (도)
    Vector3 leftCounter;             // 빈 왼손이 반대로 젓는 자리
    float slowLeft, slowMul = 1f;    // 맞힌 뒤 밀고 들어가며 느려지는 남은 시간·배율
    float impactT = 99f;             // 벽을 친 뒤 지난 시간 (튕김)
    Vector3 recoilD, recoilR;        // 튕기는 방향·크기
    float lastSlashAt = -10f;

    // Peak가 true면 Whoosh는 휘두르는 소리의 가장 큰 순간이 올 때, false면 소리를 시작할 때 (예전)
    public struct MeleeTiming { public float Contact, Whoosh; public bool Peak; }

    static float S(MeleeSpec m, float moveT) => moveT * m.L;

    MeleeTiming StartMelee(Move m, MeleeSpec spec)
    {
        // 하던 키 몸짓이 끝나기 전에 다시 휘두르면, 남은 자세에서 이어서 시작한다 (한 프레임에 확 튀지 않게)
        if (melee != null && moveT < 1f) { carryD = moveD; carryR = moveR.magnitude > 180f ? moveR - 360f * moveR.normalized : moveR; } // 180도 넘는 돌림은 짧은 쪽으로
        else { carryD = Vector3.zero; carryR = Vector3.zero; }
        StartMove(m, spec.RealTime);
        melee = spec;
        slowLeft = 0f; slowMul = 1f; impactT = 99f;
        // 4단계(PlayerHands.Attack.cs): 휘두르는 소리는 녹음의 가장 큰 순간이 무기가 가장 빠른 때(맞기 WhooshLead 초 전)에 오게
        if (AttackSolve) return new MeleeTiming { Contact = spec.RealContact, Whoosh = Mathf.Max(0f, spec.RealContact - WhooshLead), Peak = true };
        return new MeleeTiming { Contact = spec.RealContact, Whoosh = spec.RealWhoosh };
    }

    // 키 몸짓을 손목·손 돌림·카메라에 얹는다 (ApplyMove가 부른다)
    void ApplyMelee(ref Vector3 wrist, ref Quaternion turn)
    {
        var m = melee;
        float s = S(m, moveT);
        bool back = MeleeBack(m, s); // 두 손 내리찍기 돌아오기: 화면 아래에서 돌림을 푼다 (PlayerHands.Attack.cs)
        var d = back ? SmashDBack.Eval(s) : m.D.Eval(s);
        var r = back ? SmashRBack.Eval(s) : m.R.Eval(s);
        // 끊고 다시 시작했으면 남은 자세를 0.1초(표)에 걸쳐 풀어 준다
        float carry = 1f - Ease(Mathf.Clamp01(s / 0.10f));
        d += carryD * carry;
        r += carryR * carry;
        // 벽을 치면 휘두르던 반대쪽으로 짧게 튕긴다 (x·e^(1-x), 0.04초에 가장 크다)
        float pulse = Pulse(impactT);
        d += recoilD * pulse;
        r += recoilR * pulse;
        moveD = d; moveR = r;
        wrist += d;
        float ang = r.magnitude;
        turn = ang > 1e-4f ? Quaternion.AngleAxis(ang, r / ang) : Quaternion.identity;
        tugTarget = m.Cam.Eval(s) + new Vector3(-0.8f * pulse, 0f, 0f);
        meleeYaw = m.Yaw.Eval(s).x;
        leftCounter = m.LeftCounter != null ? m.LeftCounter.Eval(s) : Vector3.zero;
        float real = moveT * m.RealTime;
        meleeEnv = Ease(Mathf.Clamp01(real / 0.08f)) * Ease(Mathf.Clamp01((m.RealTime - real) / 0.15f));
        if (m == FistPunch)
        {
            // 주먹: 0.04초에 쥐고 0.2초까지 쥔 채, 0.32초에 편다
            float fist = Mathf.Min(Mathf.Clamp01(s / 0.04f), 1f - Mathf.Clamp01((s - 0.2f) / 0.12f));
            HandRig.Blend(target, HandRig.Fist, fist, target);
        }
        AttackFingers(m, s);
    }

    static float Pulse(float t)
    {
        if (t >= 0.4f) return 0f;
        float x = t / 0.04f;
        return x * Mathf.Exp(1f - x);
    }

    // 몸짓이 없을 때 (끝났거나 예전 몸짓) 키 몸짓 상태를 비운다
    void ClearMelee()
    {
        melee = null;
        moveD = moveR = Vector3.zero;
        meleeEnv = 0f;
        meleeYaw = 0f;
        leftCounter = Vector3.zero;
    }

    // 키 몸짓 시간: 맞힌 뒤에는 잠깐 느려진다 (멈칫은 timeScale로 따로)
    float MeleeAdvance(float dt)
    {
        impactT += dt;
        if (slowLeft <= 0f) return dt;
        slowLeft -= dt;
        return dt * slowMul;
    }

    // 무기가 닿았다 (PlayerCombat이 맞는 순간 부른다). hard: 벽·물건 (튕긴다), 아니면 살 (조금 밀고 들어간다)
    public void Impact(bool hard)
    {
        if (melee == null || moveT >= 1f) return;
        if (hard)
        {
            slowLeft = 0.12f; slowMul = 0.4f;
            float s = S(melee, moveT);
            var vd = melee.D.Vel(s); var vr = melee.R.Vel(s);
            recoilD = vd.sqrMagnitude > 1e-6f ? -vd.normalized * melee.RecoilMove : Vector3.zero;
            recoilR = vr.sqrMagnitude > 1e-6f ? -vr.normalized * melee.RecoilTurn : Vector3.zero;
            impactT = 0f;
        }
        else
        {
            slowLeft = melee.FleshSlowTime; slowMul = melee.FleshSlow;
        }
    }

    // 키 몸짓 중이면 팔뚝이 손목 이동의 65%를 따라가 팔꿈치가 어깨 쪽에 남는다 (손목만 도는 막대처럼 보이지 않게)
    bool MeleeForearm(Quaternion rot, Quaternion turn, Quaternion bend, out Quaternion forearm, out Quaternion wristBend)
    {
        forearm = wristBend = Quaternion.identity;
        if (melee == null || moveT >= 1f) return false;
        var f = rot * Vector3.forward * HandRig.ForearmLength + (MeleeBack(melee, S(melee, moveT)) ? 0.35f : 0.65f) * moveD; // 내리찍기 돌아오기는 손을 깊이 내리므로 팔뚝은 덜 따라간다 (손목이 70도 넘게 꺾여 방망이가 늦게 따라오지 않게)
        forearm = Quaternion.LookRotation(f, turn * rot * Vector3.up);
        wristBend = Quaternion.Inverse(forearm) * turn * rot * bend;
        float a = Quaternion.Angle(Quaternion.identity, wristBend);
        if (a > MaxWristBend) wristBend = Quaternion.Slerp(Quaternion.identity, wristBend, MaxWristBend / a);
        return true;
    }

    bool MeleeTrail(out bool on)
    {
        on = false;
        if (melee == null) return false;
        float s = S(melee, moveT);
        on = moveT < 1f && melee.TrailFrom >= 0f && s >= melee.TrailFrom && s <= melee.TrailTo;
        return true;
    }

    // 왼손: 휘두르는 쪽 반대로 몸통이 돌아 왼팔도 함께 돈다 (카메라 위쪽 축, 가슴 아래 C를 중심으로). 켠 손전등은 불빛이 덜 흔들리게 절반만
    static readonly Vector3 TorsoPivot = new Vector3(0f, -0.45f, -0.12f);

    void MeleeLeft(ref Vector3 wrist, ref Quaternion forearm, bool holdingLight, bool lightOn)
    {
        if (melee == null) return;
        float yaw = meleeYaw * (lightOn ? 0.5f : 1f);
        if (Mathf.Abs(yaw) > 0.01f)
        {
            var q = Quaternion.AngleAxis(yaw, Vector3.up);
            wrist = TorsoPivot + q * (wrist - TorsoPivot);
            forearm = q * forearm;
        }
        wrist += leftCounter * (holdingLight ? 0.4f : 1f);
    }
    public MeleeTiming PlaySmash() => StartMelee(Move.Smash, BatSmash);

    // 두 손 내리찍기에서 왼손이 손잡이를 쥔 정도 (0~1)
    // 손전등을 주머니에 꽂은 정도 (왼손이 화면 아래로 내려간 정도, 0~1)
    float SmashDip() => melee == BatSmash && moveT < 1f ? Mathf.Clamp01(BatSmash.LeftDip.Eval(S(BatSmash, moveT)).x) : 0f;

    float SmashGrip() => melee == BatSmash && moveT < 1f ? Mathf.Clamp01(BatSmash.LeftLock.Eval(S(BatSmash, moveT)).x) : 0f;

    // 두 손 내리찍기의 왼손: 손전등을 든 손은 먼저 화면 아래로 내려 주머니에 꽂고(바꿔 들기와 같은 내림), 손잡이를 감아쥔다.
    // 쥐는 방향: 엄지 쪽(PowerAxis)이 방망이 끝을 향하고(두 엄지가 같은 쪽), 손의 -z가 방망이와 팔꿈치가 이루는 면에 놓인다 (도끼·야구 배트 쥐기)
    void SmashLeft(ref Vector3 wrist, ref Quaternion forearm, ref Quaternion bend, bool holdingLight)
    {
        if (melee != BatSmash || moveT >= 1f) return;
        float s = S(melee, moveT);
        if (holdingLight)
        {
            float dip = Mathf.Clamp01(melee.LeftDip.Eval(s).x);
            wrist += new Vector3(-0.03f, -0.22f, -0.08f) * dip;
            forearm = Quaternion.Euler(40f * dip, 0f, -10f * dip) * forearm;
        }
        float w = SmashGrip();
        if (w <= 0f || heldModel == null || heldSpec == null) return;
        var model = heldModel.transform;
        var g = handsRoot.InverseTransformDirection(model.TransformDirection(heldSpec.Axis)).normalized;
        var handle = handsRoot.InverseTransformPoint(model.TransformPoint(heldSpec.Point)) - g * SmashHandleOffset;
        var shoulderL = new Vector3(-ShoulderLocal.x, ShoulderLocal.y, ShoulderLocal.z);
        var elbowL = ElbowFor(shoulderL, handle, shoulderL + new Vector3(-0.35f, -0.6f, 0.1f));
        var rotL = Quaternion.LookRotation(g, elbowL - handle) * Quaternion.Inverse(Quaternion.LookRotation(PowerAxis, Vector3.back));
        var at = new Vector3(0.012f + left.PalmGap + heldSpec.Radius * heldSpec.Scale, 0f, 0.07f);
        BlendLeftLock(ref wrist, ref forearm, ref bend, handle - rotL * at, rotL, w);
    }

    // 손전등을 주머니에 꽂은 동안 불빛은 가슴에서 앞을 비춘다 (손전등 모델이 감춰지면 그 아래 불빛도 꺼지므로 잠시 옮긴다)
    Transform spotTip, chestLamp;

    void PocketLight(bool pocketed)
    {
        if (flashlight == null || flashlight.spot == null || spotTip == null) return;
        if (pocketed && chestLamp == null)
        {
            chestLamp = new GameObject("ChestLamp").transform;
            chestLamp.SetParent(handsRoot, false);
            chestLamp.localPosition = new Vector3(-0.08f, -0.32f, 0.12f);
            chestLamp.localRotation = Quaternion.Euler(6f, 0f, 0f);
        }
        var want = pocketed ? chestLamp : spotTip;
        var t = flashlight.spot.transform;
        if (t.parent == want) return;
        t.SetParent(want, false);
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
    }
}
