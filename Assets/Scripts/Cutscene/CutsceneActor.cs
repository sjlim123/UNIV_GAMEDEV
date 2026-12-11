using UnityEngine;

// 컷씬의 주인공 (평범한 시민). 게임의 절차적 캐릭터(CharacterModels.Civilian)로 몸을 짓고 관절을 코드로 움직인다.
// 자세는 손·발이 닿을 곳(두 마디 IK)과 몸통·머리 각도로 적는다: 앉기 → 일어서기 → 굳기 → 달리기 → 빠른 걸음.
// 두 자세 사이는 부드럽게 섞이고, 달리기·걷기는 걸음 주기(디딤·흔들기 구간이 나뉜 발 궤적, 몸 출렁임, 팔꿈치를 굽혀 흔드는 팔)로 매 프레임 만든다. 좌표는 사람 기준 (발밑 원점, +z 앞, +x 오른쪽, m).
// 손은 바깥 세계의 한 점에 붙일 수도 있다(LockHand: 문을 미는 손). 굳은 자세의 왼손은 머리의 입 위치를 따라가 입을 가린다
public class CutsceneActor : MonoBehaviour
{
    public enum Mode { Sit, Stand, Freeze, Shield, Run, Walk }

    public class Pose
    {
        public float Drop;                      // 엉덩이를 내린 높이 (앉을 때)
        public Vector3 Body, Head;              // 몸통·머리 회전 (도)
        public Vector3 HandL, ElbowL, HandR, ElbowR; // 손목이 닿을 곳, 팔꿈치가 향할 곳
        public Vector3 FootL, KneeL, FootR, KneeR;   // 발목이 닿을 곳, 무릎이 향할 곳
        public Vector3 HandRotL, HandRotR;      // 손목 회전 (도)
        public float MouthL;                    // 왼손으로 입을 가리는 정도 (0~1): 손바닥이 머리의 입 위치를 따라간다
        public Pose Clone() => (Pose)MemberwiseClone();

        public static Pose Mix(Pose a, Pose b, float t)
        {
            return new Pose
            {
                Drop = Mathf.Lerp(a.Drop, b.Drop, t),
                Body = Vector3.Lerp(a.Body, b.Body, t), Head = Vector3.Lerp(a.Head, b.Head, t),
                HandL = Vector3.Lerp(a.HandL, b.HandL, t), ElbowL = Vector3.Lerp(a.ElbowL, b.ElbowL, t),
                HandR = Vector3.Lerp(a.HandR, b.HandR, t), ElbowR = Vector3.Lerp(a.ElbowR, b.ElbowR, t),
                FootL = Vector3.Lerp(a.FootL, b.FootL, t), KneeL = Vector3.Lerp(a.KneeL, b.KneeL, t),
                FootR = Vector3.Lerp(a.FootR, b.FootR, t), KneeR = Vector3.Lerp(a.KneeR, b.KneeR, t),
                HandRotL = Vector3.Lerp(a.HandRotL, b.HandRotL, t), HandRotR = Vector3.Lerp(a.HandRotR, b.HandRotR, t),
                MouthL = Mathf.Lerp(a.MouthL, b.MouthL, t),
            };
        }
    }

    // 소파에 기대 앉아 왼팔은 등받이에 걸치고 오른손은 무릎 위 (리모컨).
    // 왼팔은 지금 등받이를 따라 거의 펴서 걸친다 (아래 2026-12-07 마지막 기록). 그 전 판들: 왼팔: 팔꿈치가 등받이 윗면(높이 약 1.0m, 어깨보다 조금 위)에 얹히고 아래팔이 등받이를 따라 바깥쪽으로 눕는다.
    // 팔꿈치 목표를 위쪽(y 1.25)에 두어 팔꿈치가 들리고, 손목은 등받이 뒤쪽 모서리 위에서 40° 굽혀 손이 등받이 뒤로 늘어진다
    // (예전 값은 팔꿈치가 아래로 처져 아래팔이 위를 향했고, 손만 등받이 위로 솟아 꺾여 보였다)
    // 2026-12-07 사용자 "소파 위에 팔 올려진 모습 뼈 꺾인 것처럼 괴랄": 주인공이 트리포 모델 몸이 된 뒤로 손목 40°가 등받이 모서리에서 손을 아래로 갈고리처럼 꺾었다.
    // 실행 중에 각도 일곱 가지를 찍어 비교한 결과(손목 꺾임 8°, 손을 앞으로 15° 돌림)가 손이 등받이 윗면에 편하게 얹혀 가장 자연스러웠다
    // 2026-12-07 사용자 "아직도 팔이 반대로 꺾여있다, 팔을 내리거나 펴는 게 해결책, 팔을 올릴 때 몸도 살짝 왼쪽이 들려야": 손목만으로는 안 됐다.
    // 팔꿈치 목표가 위(y 1.25)에 있어 팔꿈치가 하늘로 솟아 반대로 꺾여 보였다. 팔꿈치 목표를 아래 뒤쪽으로 옮겨 팔을 등받이 따라 거의 펴서 걸치고,
    // 몸을 왼쪽으로 5° 기울여(Body.z) 왼어깨를 들었다. 펴기 / 펴기+어깨 들기 / 방석 위 / 무릎 위 네 가지를 찍어 보여드린 뒤 사용자가 고른 판
    // 2026-12-11: 소파가 Tripo 모델이 되며 등쿠션 윗선이 예전 상자 윗면(1.01)보다 낮아져(0.975) 왼손목이 쿠션 위 약 5 cm에 떠 있었다.
    // 팔 모양은 그대로 두고 손 목표만 5.5 cm 내렸다 (HandL y 1.016 → 0.961). 실행 중에 여섯 가지(-3·-5·-4+앞4·-6+앞6·-3+앞7 cm)를 찍어 비교, 손이 쿠션에 얹히는 판
    public static readonly Pose Sit = new Pose
    {
        Drop = 0.43f,
        Body = new Vector3(-10, -6, -5), Head = new Vector3(5, -10, 0),
        HandL = new Vector3(-0.692f, 0.961f, -0.328f), ElbowL = new Vector3(-0.36f, 0.646f, -0.621f),
        HandR = new Vector3(0.16f, 0.6f, 0.3f), ElbowR = new Vector3(0.5f, 0.55f, -0.05f),
        FootL = new Vector3(-0.15f, 0.07f, 0.42f), KneeL = new Vector3(-0.15f, 0.95f, 0.7f),
        FootR = new Vector3(0.17f, 0.07f, 0.37f), KneeR = new Vector3(0.19f, 0.95f, 0.7f),
        HandRotL = new Vector3(-15, 0, 15), HandRotR = new Vector3(-20, 0, 0),
    };

    // 똑바로 선 자세, 팔은 힘을 빼고 내린다 (팔꿈치가 살짝 굽고 손은 허벅지 조금 앞에 느슨하게)
    public static readonly Pose Stand = new Pose
    {
        Drop = 0f,
        Body = Vector3.zero, Head = Vector3.zero,
        HandL = new Vector3(-0.245f, 0.86f, 0.1f), ElbowL = new Vector3(-0.55f, 1.05f, -0.38f),
        HandR = new Vector3(0.245f, 0.86f, 0.1f), ElbowR = new Vector3(0.55f, 1.05f, -0.38f),
        HandRotL = new Vector3(-8, 0, -6), HandRotR = new Vector3(-8, 0, 6),
        FootL = new Vector3(-0.1f, 0.08f, 0f), KneeL = new Vector3(-0.1f, 0.5f, 1f),
        FootR = new Vector3(0.1f, 0.08f, 0f), KneeR = new Vector3(0.1f, 0.5f, 1f),
    };

    // 속보를 보고 굳어 선 자세: 왼손으로 입을 막고(MouthL: 손바닥이 입 위로 간다) 오른팔은 뻣뻣하게 내린 채, 몸을 조금 웅크린다.
    // 입을 막는 팔은 팔꿈치가 가슴 앞 아래쪽으로 나와 위팔이 앞으로 들리고 아래팔이 비스듬히 올라간다
    // (예전에는 팔꿈치 목표가 엉덩이 높이 옆이라 위팔이 옆구리에 붙어 수직으로 늘어지고 아래팔만 곧게 서 경첩처럼 보였다, 12-03)
    public static readonly Pose Freeze = new Pose
    {
        Drop = 0.015f,
        Body = new Vector3(5, 0, 0), Head = new Vector3(-2, 0, 2),
        HandL = new Vector3(-0.06f, 1.5f, 0.14f), ElbowL = new Vector3(-0.3f, 0.82f, 0.4f),
        HandR = new Vector3(0.25f, 0.84f, 0.1f), ElbowR = new Vector3(0.5f, 1.1f, -0.2f),
        FootL = new Vector3(-0.15f, 0.08f, -0.03f), KneeL = new Vector3(-0.15f, 0.5f, 1f),
        FootR = new Vector3(0.14f, 0.08f, 0.07f), KneeR = new Vector3(0.14f, 0.5f, 1f),
        HandRotL = new Vector3(20, 0, -40),
        MouthL = 1f,
    };

    // 섬광에 오른팔로 눈을 가리고 몸을 뒤로 젖힌다
    public static readonly Pose Shield = new Pose
    {
        Drop = 0.03f,
        Body = new Vector3(-8, 0, 0), Head = new Vector3(-14, 0, 0),
        HandL = new Vector3(-0.3f, 0.95f, -0.1f), ElbowL = new Vector3(-0.6f, 1.0f, -0.4f),
        HandR = new Vector3(0.1f, 1.52f, 0.24f), ElbowR = new Vector3(0.55f, 1.25f, 0.15f),
        FootL = new Vector3(-0.17f, 0.08f, -0.12f), KneeL = new Vector3(-0.17f, 0.5f, 1f),
        FootR = new Vector3(0.15f, 0.08f, 0.1f), KneeR = new Vector3(0.15f, 0.5f, 1f),
        HandRotR = new Vector3(0, 0, 60),
    };

    // 일어서는 중간: 몸을 앞으로 숙이고 손으로 소파를 짚는다
    public static readonly Pose Rising = new Pose
    {
        Drop = 0.22f,
        Body = new Vector3(32, -4, 0), Head = new Vector3(-10, -8, 0),
        HandL = new Vector3(-0.36f, 0.6f, 0.0f), ElbowL = new Vector3(-0.6f, 0.9f, -0.3f),
        HandR = new Vector3(0.3f, 0.62f, 0.12f), ElbowR = new Vector3(0.6f, 0.9f, -0.2f),
        FootL = new Vector3(-0.14f, 0.08f, 0.25f), KneeL = new Vector3(-0.14f, 0.8f, 0.8f),
        FootR = new Vector3(0.16f, 0.08f, 0.2f), KneeR = new Vector3(0.18f, 0.8f, 0.8f),
    };

    public CharacterRig Rig { get; private set; }
    public Mode Current { get; private set; } = Mode.Sit;
    public float RunCadence = 1.5f;   // 달리기 한 주기(두 걸음)의 초당 횟수
    public float WalkCadence = 1.0f;  // 빠른 걸음 한 주기의 초당 횟수
    public float RunLean = 14f;       // 달릴 때 몸을 숙이는 각도
    public float Tremble;             // 굳어 떨리는 정도 (0~1)
    public float RunAmount;           // 0: 서 있음 ~ 1: 전력 질주 (달리기 자세 섞기)
    // 발이 땅을 디딜 때 (달리기 발소리용)
    public System.Action<Vector3> OnFootstep;
    // 연출이 직접 주는 값 (기본값이면 예전과 같다: 인트로는 쓰지 않는다)
    public float? PhaseOverride;          // 걸음 시계 (라디안). 값이 있으면 Tick이 phase를 적분하지 않고 이 값을 쓴다 (연출이 발 박자를 준다)
    public bool FeetWorld;                // 참이면 발의 수평 자리를 아래 월드 점으로 바꾼다 (높이·들림·무릎 방향은 걸음 자세 그대로)
    public Vector3 FootWorldL, FootWorldR;
    public float FootLiftL = -1f, FootLiftR = -1f; // FeetWorld일 때 0 이상이면 발 들림 높이(m)도 연출이 준다 (디딘 발 0)
    public Vector3 BodyAdd, HeadAdd;      // 몸통·머리 회전 덧붙임 (도), 숨쉬기 다음에 더한다
    public float DropAdd;                 // 엉덩이 추가 낮춤 (m): 발 목표는 그대로라 무릎이 굽는다
    public float CurlOverrideL = -1f, CurlOverrideR = -1f; // 0 이상이면 손가락 굽힘을 이 값으로
    public float Life;                    // 0보다 크면 선 자세에 생기를 더한다 (숨쉬기·몸무게 옮기기·둘러보기: Alive). 소지품 창의 내 모습이 1로 쓴다 (컷씬은 0 = 예전 그대로)
    public bool NaturalHands;             // 참이면 모델 몸 손가락을 손가락마다 다르게 굽히고 살짝 벌리며(CharacterRig.FingerStyle), 달릴 때 팔 젓기에 맞춰 쥐었다 푼다. 도입 컷씬이 켠다
    public bool FootProbe;                // 참이면 달릴 때 발마다 아래 땅 높이를 재어 계단을 딛는다 (도입 컷씬 3번 장면)
    public bool DynamicRun;               // 참이면 달리기를 급히 대피하는 사람의 전력 질주로 (SprintPose: 편 손, 크게 젓는 팔, 높은 무릎, 골반 돌림, 탄력 있는 출렁임). 도입 컷씬이 켠다 (12-11)
    public bool RealBackpack;             // 참이면 등의 가방을 Tripo 가방 모델 + 몸 겉면을 따라가는 어깨끈으로 (CutsceneBackpack). 도입 컷씬만 켠다 (12-11). 방공호 귀환·소지품 창은 예전 가방 그대로

    // 입을 가릴 때 손바닥이 입 앞에 떠 있는 거리, 입을 찾지 못할 때의 머리 기준 입 위치
    const float MouthGap = 0.016f;
    static readonly Vector3 MouthFallback = new Vector3(0, 0.061f, 0.096f);

    Transform model, backpack;
    CutsceneBackpack realPack; // RealBackpack일 때의 가방 (backpack은 그 뿌리)
    Pose stand = Stand, sit = Sit, freeze = Freeze, shield = Shield;   // 이 몸에 맞춘 자세 (관 몸이면 원래 값 그대로)
    Pose from, to;
    float blend = 1, blendTime = 1, phase, breath;
    float lifeT;      // 생기(Alive)의 시계: 몸무게 옮기기·둘러보기
    Vector3 hipShift; // 생기: 엉덩이를 옆으로 옮긴 거리 (발은 땅에 붙은 채, Apply가 몸에 준다)
    SkinnedPlayerDriver skinDriver; // 생기: 모델 몸이면 어깨·윗가슴 뼈로 숨쉰다 (SkinnedPlayerDriver.Breath)
    float lifeCurlL = -1f, lifeCurlR = -1f; // 생기: 이번 프레임 손가락 굽힘 (0 이상이면 ArmIK가 쓴다. 생기가 없으면 -1)
    // 자연스러운 달리기 (2026-12-07 도입 컷씬): 걸음 자세(GaitPose)가 이번 프레임에 계산한 발 기울기·발가락·쇄골·팔 앞뒤·옆 출렁임 (Tick이 달리기에 들어간 만큼 섞어 쓴다)
    float gaitPitchL, gaitPitchR, gaitToeL, gaitToeR, gaitClavL, gaitClavR, gaitSwL, gaitSwR, gaitHipX, gaitFollowL, gaitFollowR;
    float probeL, probeR; // 계단: 발 아래 땅 높이 (부드럽게 따라간다: 흔드는 발이 계단 모서리를 지날 때 16 cm씩 튀지 않게, 12-07 검토)
    float curlSmL = -1f, curlSmR = -1f, tickDt;  // 달리는 손가락 굽힘 (팔보다 조금 늦게 따라간다)
    float bagOff, bagVel, lastDrop, lastDropVel; // 가방 흔들림 (몸통 기준 위아래 m와 그 빠르기)
    readonly RaycastHit[] probeHits = new RaycastHit[8];
    Vector3 footWorldL, footWorldR;              // 이번 프레임 발목 목표 (월드): 달릴 때 발소리를 그 발에서 낸다
    bool lastLeftDown;
    float runClock;      // 전력 질주: 달리기에 들어간 뒤 흐른 시간 (출발하는 첫 걸음들은 더 숙인다)
    float gaitPelvis, pelvisNow; // 전력 질주: 이번 프레임 골반 돌림 (도, SprintPose가 채운다) / 달리기에 들어간 만큼 섞은 값
    float pelvisLeave;   // 전력 질주: 달리기에서 다른 자세로 바뀌는 순간의 골반 돌림 (섞이는 동안 0으로 줄인다)
    // 바깥 좌표에 붙인 손 (문 밀기): 손바닥 가운데 자리, 손 회전, 팔꿈치가 향할 곳, 섞는 정도
    Vector3 lockPalmL, lockPalmR, lockPoleL, lockPoleR;
    Quaternion lockRotL = Quaternion.identity, lockRotR = Quaternion.identity;
    float lockWL, lockWR;
    bool lockPoleOnL, lockPoleOnR;
    // 왼손 손가락·엄지 마디 (입을 가릴 때 더 감겨 손이 입과 뺨을 둥글게 감싼다): 마디, 쉬는 회전, 더 감는 각도
    readonly System.Collections.Generic.List<Transform> cupJoints = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Quaternion> cupRest = new System.Collections.Generic.List<Quaternion>();
    readonly System.Collections.Generic.List<float> cupDeg = new System.Collections.Generic.List<float>();

    // 몸을 짓는다. glow: 발광 재질 원본 (빌드에서 발광 셰이더가 빠지지 않게). variant: 0 집에서의 차림(인트로), 1 탐험 차림(1인칭과 같은 야상·반장갑·군화: 방공호로 돌아올 때)
    public void Build(Material glow = null, int variant = 0)
    {
        if (glow != null) ProcTex.GlowTemplate = glow;
        if (backpack != null) { Destroy(backpack.gameObject); backpack = null; realPack = null; } // 다시 지으면 옛 몸과 함께 사라진다
        Rig = CharacterModels.Build(transform, FigureKind.Civilian, variant);
        stand = FitPose(Rig, Stand); sit = FitPose(Rig, Sit); freeze = FitPose(Rig, Freeze); shield = FitPose(Rig, Shield);
        CollectCupJoints();
        model = Rig.Model;
        from = to = sit;
        blend = 1;
        Apply(sit);
    }

    // 왼손의 손가락·엄지 마디를 모은다 (Hand()가 지은 이름: …finger0 / …finger0b, …thumb / …thumbb; LiveFingers라 합쳐지지 않고 남아 있다).
    // 쉬는 감김과 같은 방향으로 더 감는다
    void CollectCupJoints()
    {
        cupJoints.Clear(); cupRest.Clear(); cupDeg.Clear();
        if (Rig == null || Rig.HandL == null) return;
        foreach (Transform c in Rig.HandL)
        {
            bool thumb = c.name.EndsWith("thumb");
            if (!thumb && !(c.name.Contains("finger") && !c.name.EndsWith("b"))) continue;
            AddCupJoint(c, thumb ? 10f : 8f);
            foreach (Transform d in c) if (d.name.EndsWith("b")) AddCupJoint(d, thumb ? 14f : 12f);
        }
    }

    void AddCupJoint(Transform t, float deg)
    {
        float z = t.localEulerAngles.z;
        if (z > 180f) z -= 360f;
        cupJoints.Add(t); cupRest.Add(t.localRotation); cupDeg.Add(z < 0 ? -deg : deg);
    }

    // 등에 멘 가방 (방공호로 달릴 때)
    public void SetBackpack(bool on)
    {
        // 도입 컷씬 (RealBackpack, 12-11 사용자 "컷씬 가방과 가방 끈이 이상합니다"): Tripo 가방 + 몸 겉면을 따라가는 어깨끈. 모델 몸이 아니거나 만들 수 없으면 아래 예전 가방
        if (backpack == null && RealBackpack)
        {
            // 처음 부를 때(장면 0, 컷씬 시작) 미리 만들어 숨겨 둔다. 몸 겉면을 재는 데 0.2~0.4초 걸려
            // 3번 장면으로 넘어가는 순간에 만들면 화면이 멈칫한다 (장면 0~2는 아래 SetActive(false)로 숨는다)
            realPack = CutsceneBackpack.Create(Rig, transform);
            if (realPack != null) backpack = realPack.transform;
        }
        if (backpack == null)
        {
            var mat = ProcTex.Get(ProcTex.Kind.Cloth, new Color(0.2f, 0.25f, 0.18f), 95, 0, 0.5f, new Color(0.12f, 0.15f, 0.1f));
            var strap = ProcTex.Get(ProcTex.Kind.Cloth, new Color(0.13f, 0.15f, 0.11f), 96, 0, 0.5f);
            backpack = new GameObject("Backpack").transform;
            backpack.SetParent(Rig.Body, false);
            // 가방 자리: 관 몸은 예전 값 그대로, 플레이어 모델 몸은 어깨 높이에 맞춰 높이를 줄이고 등 겉면에 붙인다
            float packZ = Rig.TorsoSurface == null ? -0.2f : SurfZ(Hy(0.27f), 0f, false) - 0.095f;
            Part(backpack, ProcMesh.Box("cs_pack", 0.34f, 0.44f, 0.17f, 5), mat, new Vector3(0, Hy(0.27f), packZ), Vector3.zero);
            Part(backpack, ProcMesh.Box("cs_packflap", 0.3f, 0.14f, 0.05f, 5), strap, new Vector3(0, Hy(0.44f), packZ), new Vector3(8, 0, 0));
            Part(backpack, ProcMesh.Box("cs_packpocket", 0.22f, 0.16f, 0.05f, 5), strap, new Vector3(0, Hy(0.14f), packZ - 0.1f), Vector3.zero);
            // 어깨끈: 가슴 앞에서 몸통 겉면을 타고 올라가 어깨를 넘어 등의 가방 윗모서리에 이어진다 (짧은 조각을 이어 붙인 띠)
            foreach (var s in new[] { -1f, 1f }) BuildStrap(strap, s * 0.1f, packZ);
            // 가슴 앞 가로 끈과 버클 (두 어깨끈을 잇는다)
            float chestZ = SurfZ(Hy(0.3f), 0f, true) + 0.012f;
            Part(backpack, ProcMesh.Box("cs_chest", 0.19f, 0.022f, 0.012f, 3), strap, new Vector3(0, Hy(0.3f), chestZ), Vector3.zero);
            Part(backpack, ProcMesh.Box("cs_buckle", 0.032f, 0.03f, 0.016f, 3), ProcTex.Plain(new Color(0.1f, 0.1f, 0.1f), 0.4f), new Vector3(0, Hy(0.3f), chestZ + 0.003f), Vector3.zero);
        }
        backpack.gameObject.SetActive(on);
    }

    // 몸통 관절 기준 높이: 관 몸 값(어깨 0.455)을 이 몸의 어깨 높이에 맞춘다
    float Hy(float y) => y * Rig.Shoulder.y / 0.455f;

    // 몸통 겉면 z (관 몸이면 관 몸통, 모델 몸이면 모델에서 잰 겉면)
    float SurfZ(float y, float x, bool front) => Rig.TorsoSurface != null ? Rig.TorsoSurface(y, x, front) : CharacterModels.TorsoSurfaceZ(y, x, front);

    // 어깨끈 하나 (x: 가로 자리): 가슴(y 0.17)에서 어깨 꼭대기(0.535)를 넘어 등의 가방 윗모서리(0.47, 가방 앞면)까지, 몸통 겉면에서 1.1cm 떠서 따라간다
    void BuildStrap(Material mat, float x, float packZ)
    {
        var pts = new System.Collections.Generic.List<Vector3>();
        foreach (var y in new[] { 0.17f, 0.25f, 0.33f, 0.4f, 0.45f, 0.49f, 0.515f })
            pts.Add(new Vector3(x, Hy(y), SurfZ(Hy(y), x, true) + 0.011f));
        float topZ = Rig.TorsoSurface == null ? -0.006f : (SurfZ(Hy(0.515f), x, true) + SurfZ(Hy(0.515f), x, false)) * 0.5f;
        pts.Add(new Vector3(x, Hy(0.535f) + (Rig.TorsoSurface == null ? 0f : 0.03f), topZ));
        foreach (var y in new[] { 0.515f, 0.49f })
            pts.Add(new Vector3(x, Hy(y), SurfZ(Hy(y), x, false) - 0.011f));
        pts.Add(new Vector3(x, Hy(0.47f), packZ + 0.082f));
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var a = pts[i];
            var b = pts[i + 1];
            var d = b - a;
            float len = d.magnitude;
            var go = new GameObject("cs_strapseg");
            go.transform.SetParent(backpack, false);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            go.AddComponent<MeshFilter>().sharedMesh = ProcMesh.Box($"cs_strapseg_{len:0.0000}", 0.046f, len + 0.014f, 0.016f, 3);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }

    static void Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 euler)
    {
        var go = new GameObject(mesh.name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // 자세의 손·팔꿈치 목표를 이 몸의 어깨 자리와 팔 길이에 맞춘다 (자세 값은 관 몸: 어깨 (±0.176, 1.375), 팔 0.57m 기준).
    // 관 몸이면 그대로. 팔이 짧은 모델 몸이 손 목표에 닿지 못해 팔이 곧게 뻗치거나(서기) 엉뚱한 쪽을 가리키는 것(눈 가리기)을 막는다
    static Pose FitPose(CharacterRig r, Pose src)
    {
        float ratio = (r.UpperArmLen + r.ForearmLen) / (CharacterModels.UpperArm + CharacterModels.Forearm);
        if (Mathf.Abs(ratio - 1f) < 1e-4f && Mathf.Abs(r.BodyY - CharacterModels.HipY) < 1e-4f && (r.Shoulder - new Vector3(0.176f, 0.455f, -0.005f)).sqrMagnitude < 1e-8f) return src;
        var p = src.Clone();
        Vector3 Fit(Vector3 v, float side)
        {
            var oldS = new Vector3(side * 0.176f, CharacterModels.HipY + 0.455f, -0.005f);
            var newS = new Vector3(side * r.Shoulder.x, r.BodyY + r.Shoulder.y, r.Shoulder.z);
            return newS + (v - oldS) * ratio;
        }
        // 앉으면 엉덩이를 내린 만큼(Drop) 어깨도 내려가 있다
        Vector3 Fit2(Vector3 v, float side) => Fit(v + new Vector3(0, src.Drop, 0), side) - new Vector3(0, src.Drop, 0);
        p.HandL = Fit2(src.HandL, -1); p.ElbowL = Fit2(src.ElbowL, -1);
        p.HandR = Fit2(src.HandR, 1); p.ElbowR = Fit2(src.ElbowR, 1);
        return p;
    }

    // 자세를 바꾼다 (transition초에 걸쳐 섞인다)
    public void Set(Mode mode, float transition = 0.8f)
    {
        from = Snapshot();
        if (mode == Mode.Run && Current != Mode.Run) runClock = 0f;
        pelvisLeave = pelvisNow;
        Current = mode;
        to = PoseOf(mode);
        blendTime = Mathf.Max(0.01f, transition);
        blend = 0;
    }

    // 손을 바깥 세계의 한 점에 붙인다: 손바닥 가운데가 palm에 놓이고 손이 rot을 향한다(HandRotation으로 만든다).
    // pole: 팔꿈치가 향할 곳 (null이면 자세의 것), weight: 자세의 손 위치와 섞는 정도 (0이면 풀린다)
    public void LockHand(bool left, Vector3 palm, Quaternion rot, Vector3? pole, float weight)
    {
        if (left) { lockPalmL = palm; lockRotL = rot; lockPoleOnL = pole.HasValue; if (pole.HasValue) lockPoleL = pole.Value; lockWL = Mathf.Clamp01(weight); }
        else { lockPalmR = palm; lockRotR = rot; lockPoleOnR = pole.HasValue; if (pole.HasValue) lockPoleR = pole.Value; lockWR = Mathf.Clamp01(weight); }
    }

    public void ReleaseHands()
    {
        lockWL = lockWR = 0;
    }

    // 손바닥이 palmNormal 쪽을 보고 손가락이 fingers 쪽을 가리키는 손의 회전.
    // 손 모델은 손가락이 -y로 뻗고, 손바닥은 왼손이 +x, 오른손이 -x를 본다 (팔을 내렸을 때 허벅지 쪽)
    public static Quaternion HandRotation(bool left, Vector3 palmNormal, Vector3 fingers)
    {
        Vector3 x = (left ? palmNormal : -palmNormal).normalized;
        Vector3 y = -Vector3.ProjectOnPlane(fingers, x).normalized;
        if (y.sqrMagnitude < 1e-6f) y = Vector3.ProjectOnPlane(Vector3.down, x).normalized;
        Vector3 z = Vector3.Cross(x, y);
        return Quaternion.LookRotation(z, y);
    }

    Pose PoseOf(Mode m)
    {
        switch (m)
        {
            case Mode.Sit: return sit;
            case Mode.Freeze: return freeze;
            case Mode.Shield: return shield;
            case Mode.Run: return RunPose(phase);
            case Mode.Walk: return WalkPose(phase);
            default: return stand;
        }
    }

    Pose Snapshot() => blend >= 1 ? Moving(to) : Pose.Mix(from, Moving(to), Ease(blend));

    Pose Moving(Pose rest) => Current == Mode.Run ? RunPose(phase) : Current == Mode.Walk ? WalkPose(phase) : rest;

    static float Ease(float t) => t * t * (3 - 2 * t);

    // 매 프레임 (연출기가 부른다). moving: 이번 프레임 실제로 움직인 거리 (달리기 주기를 맞춘다)
    public void Tick(float dt, float moving = 0)
    {
        if (Rig == null) return;
        breath += dt;
        tickDt = dt;
        if (Current == Mode.Run) runClock += dt;
        var rg = DynamicRun ? SprintGait : RunGait;
        if (PhaseOverride.HasValue) phase = PhaseOverride.Value;
        else if (Current == Mode.Run && rg.Natural && moving > 0f)
        {
            // 걸음 시계를 실제로 움직인 거리로 돌린다 (2026-12-07): 한 주기 길이 = 디딘 발이 뒤로 가는 거리 ÷ 디딤 비율이라,
            // 디딘 발이 몸과 같은 빠르기로 뒤로 가 땅에 붙어 있다 (예전에는 시간으로 돌아 처음 0.5초 가속하는 동안 발이 미끄러졌다).
            // 전력 질주는 보폭이 걸음마다 조금씩 다르다 (StrideMul: 걸음 시계로 정해지는 느린 잡음). 발 궤적도 같은 배율을 써서 디딘 발은 그대로 땅에 붙는다
            float sm = DynamicRun ? StrideMul(phase) : 1f;
            float cycleLen = (rg.StrideFront + rg.StrideBack) * sm * Mathf.Max(0.05f, RunAmount) / rg.Stance;
            phase += Mathf.PI * 2f * moving / Mathf.Max(0.05f, cycleLen);
        }
        else if (Current == Mode.Run) phase += dt * RunCadence * Mathf.PI * 2 * Mathf.Max(0.3f, RunAmount);
        else if (Current == Mode.Walk) phase += dt * WalkCadence * Mathf.PI * 2 * Mathf.Max(0.3f, RunAmount);
        if (blend < 1) blend = Mathf.Min(1, blend + dt / blendTime);

        hipShift = Vector3.zero;
        lifeCurlL = lifeCurlR = -1f;
        gaitPitchL = gaitPitchR = gaitToeL = gaitToeR = gaitClavL = gaitClavR = gaitSwL = gaitSwR = gaitHipX = gaitFollowL = gaitFollowR = gaitPelvis = 0f;
        Pose target = Moving(to); // 달리기면 GaitPose가 위의 gait 값들을 채운다
        var p = blend >= 1 ? target.Clone() : Pose.Mix(from, target, Ease(blend));
        float runW = Current == Mode.Run ? (blend >= 1 ? 1f : Ease(blend)) : 0f; // 달리기에 들어간 정도
        hipShift.x += gaitHipX * runW; // 달릴 때 엉덩이가 디딘 발 위로 옮겨 간다
        // 전력 질주의 골반 돌림 (Apply가 모델 루트를 돌린다). 달리기에서 다른 자세로 바뀌면 몸통(Body.y의 −골반)과 같은 빠르기로 0으로 줄인다
        // (12-11 검수: 한 프레임에 0으로 떨어지면 몸통이 최대 6° 한 번에 돌았다. 지금 인트로는 달리기로 끝나 화면에는 없었다)
        pelvisNow = Current == Mode.Run ? gaitPelvis * runW : (blend >= 1 ? 0f : pelvisLeave * (1f - Ease(blend)));

        // 숨쉬기: 몸통이 아주 조금 오르내린다
        float br = Mathf.Sin(breath * (Current == Mode.Run ? 6f : Current == Mode.Walk ? 3.5f : Current == Mode.Freeze ? 3.2f : 1.5f));
        p.Body += new Vector3(br * (Current == Mode.Freeze ? 0.9f : 0.6f), 0, 0);
        p.Head += new Vector3(-br * 0.4f, 0, 0);
        // 굳어서 떨린다 (입을 가린 손은 머리와 함께 떨린다)
        if (Tremble > 0)
        {
            float t = Time.time * 23f;
            var j = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, Mathf.PerlinNoise(t * 0.9f, t * 1.1f) - 0.5f) * (0.012f * Tremble);
            p.HandL += j;
            p.HandR += j * 0.5f;
            p.Head += new Vector3(j.x, j.y, j.z) * 120f * Tremble;
        }
        float inhale = Life > 0f && Current == Mode.Stand ? Alive(p, dt) : 0f;
        if (Life > 0f || skinDriver != null)
        {
            if (skinDriver == null && model != null) skinDriver = model.GetComponentInChildren<SkinnedPlayerDriver>(); // 모델 몸이면 어깨·가슴 뼈로도 숨쉰다
            if (skinDriver != null) skinDriver.Breath = inhale;
        }
        p.Body += BodyAdd;
        p.Head += HeadAdd;
        p.Drop += DropAdd;
        Apply(p);
        // 모델 몸에 넘기는 걸음 세부 (적·메뉴 몸은 이 값을 쓰지 않는다): 달리기에 들어간 만큼(runW) 섞고, 바깥 점에 손을 붙이는 동안(문 밀기)은 쇄골을 쉬게 한다
        // 흔드는 발은 땅이 아니라 정강이를 따라간다 (12-07 검토: 땅 기준 -30°로 두면 뒤꿈치를 높이 찬 정강이에 대해 발목이 40~52° 젖혀져 갈고리 발이 됐다).
        // 다리를 굽힌 뒤(Apply) 정강이 각을 읽어 흔들기 앞·가운데에 쓰고, 닿기 전에는 땅 기준(+8°)으로 돌아온다
        if (runW > 0f)
        {
            gaitPitchL = Mathf.Lerp(gaitPitchL, ShinFollowPitch(Rig.ShinL), gaitFollowL);
            gaitPitchR = Mathf.Lerp(gaitPitchR, ShinFollowPitch(Rig.ShinR), gaitFollowR);
        }
        Rig.FootPitchL = gaitPitchL * runW; Rig.FootPitchR = gaitPitchR * runW;
        Rig.ToeL = gaitToeL * runW; Rig.ToeR = gaitToeR * runW;
        Rig.ClavL = gaitClavL * runW * (1f - lockWL); Rig.ClavR = gaitClavR * runW * (1f - lockWR);
        Rig.TwistSplit = runW * Mathf.Clamp01(RunAmount);
        Rig.FingerStyle = NaturalHands ? 1f : 0f;
        Rig.FingerOpen = DynamicRun && Current == Mode.Run ? runW : 0f; // 달리는 편 손: 새끼 쪽이 조금 더 굽는다 (SkinnedPlayerDriver)
        UpdateBag(dt, runW, p.Drop);

        // 달리기·걷기: 발이 땅에 닿는 순간 (달리기는 닿은 그 발 자리에서 소리를 낸다)
        if (Current == Mode.Run || Current == Mode.Walk)
        {
            bool leftDown = Mathf.Sin(phase) > 0;
            if (leftDown != lastLeftDown && OnFootstep != null && blend > 0.3f)
                OnFootstep(Current == Mode.Run && rg.Natural ? (leftDown ? footWorldL : footWorldR) : transform.position);
            lastLeftDown = leftDown;
        }
    }

    // 가방이 걸음에 맞춰 살짝 늦게 튄다 (달릴 때만, 2026-12-07): 몸이 아래로 빨라지면 가방은 늦게 따라와 몸에 대해 위로 뜨고, 위아래 ±2 cm 흔들린다.
    // 감쇠 스프링(4.5 Hz)을 암시적으로 적분해 프레임이 길어도 터지지 않는다. 달리지 않으면 제자리로 돌아온다
    void UpdateBag(float dt, float runW, float drop)
    {
        if (backpack == null || !backpack.gameObject.activeSelf || dt <= 0f)
        {
            bagOff = bagVel = 0f; lastDrop = drop; lastDropVel = 0f;
            if (realPack != null) realPack.Bounce = 0f; // 다시 켜질 때 지난 튐 값이 남지 않게
            return;
        }
        float dropVel = (drop - lastDrop) / dt;
        float acc = Mathf.Clamp((dropVel - lastDropVel) / dt, -40f, 40f); // 몸이 아래로 빨라지는 정도 (m/s², +면 아래로)
        lastDrop = drop; lastDropVel = dropVel;
        const float w = 2f * Mathf.PI * 4.5f, z = 0.35f;
        bagVel = (bagVel + dt * (-w * w * bagOff + acc * runW)) / (1f + 2f * z * w * dt + w * w * dt * dt);
        bagOff = Mathf.Clamp(bagOff + bagVel * dt, -0.02f, 0.02f);
        if (realPack != null) { realPack.Bounce = bagOff; return; } // 도입 컷씬 가방은 스스로 뼈를 따라 놓고 위아래 튐만 받는다
        backpack.localPosition = new Vector3(0f, bagOff, 0f);
        // 앞뒤 돌림은 주지 않는다 (12-07 검토: 가방 루트가 척추 아래 관절이라 돌리면 가슴 앞 끈·버클이 가슴 속으로 들어간다). 위아래로만 튄다
        backpack.localRotation = Quaternion.identity;
    }

    // 길 위의 잔해 덩어리 (RubblePile의 Chunk 등): 땅으로 치지 않는다 (12-07 검토: 몸·발이 덩어리 위로 최대 66 cm 튀어 올랐다). 연출기(CutsceneDirector.Exit)도 쓴다
    public static bool IsDebris(Collider c)
    {
        string n = c.name;
        return n == "Chunk" || n == "Slab" || n.StartsWith("Rubble") || n.StartsWith("Debris");
    }

    // 발 아래 땅 높이 (사람 발밑 기준, m): 위에서 아래로 재어 가장 가까운 땅. 자기 몸·잔해는 뺀다. 없으면 0 (계단: 디딜 계단 높이에 발을 둔다)
    float ProbeGround(Vector3 footWorld)
    {
        var o = new Vector3(footWorld.x, transform.position.y + 0.6f, footWorld.z);
        int n = Physics.RaycastNonAlloc(o, Vector3.down, probeHits, 1.3f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = 0f;
        for (int i = 0; i < n; i++)
        {
            var h = probeHits[i];
            if (h.collider.transform.IsChildOf(transform) || IsDebris(h.collider)) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y - transform.position.y; }
        }
        return best < float.MaxValue ? Mathf.Clamp(y, -0.35f, 0.35f) : 0f;
    }

    // ---------- 생기 (선 자세) ----------
    // 2026-12-06, 사용자 "캐릭터 모델 보이는 부분 생기가 있도록, 살짝 몸이 숨쉬는 것까지 구현해서 마치 내 모습을 인벤토리에서 보는 것처럼" (Life = 1이면 아래 크기 그대로).
    // 같은 날 두 번째 요청 "참고 사진처럼 서 있고, 살아 있는 것처럼 생기 있게 대기하는 느낌으로" (자세만 참고: 곧게 선 몸, 팔은 몸 옆에 자연스럽게 내려 살짝 벌림, 발은 어깨너비):
    //  - 대기 자세: 선 자세(Stand)의 손·발 목표를 바꾼다. 손목은 지금 어깨 자리에서 팔 길이의 98.8%(팔꿈치 약 15°만 굽음), 바깥 9°·앞 4° 쪽에 두고
    //    팔꿈치는 뒤를 향한다 (Stand 그대로면 손 목표가 팔 길이의 93%라 팔꿈치가 43° 굽어 두 손이 엉덩이 앞으로 나와 갈고리처럼 보였다).
    //    손목 목표를 어깨에 맞춰 매 프레임 다시 잡으므로, 몸이 숨·몸무게 옮기기로 움직여도 팔꿈치 굽힘이 덜컥이지 않고 팔이 어깨에 매달린 채 따라간다.
    //    손은 힘을 뺀 채 손바닥이 허벅지를 본다. 발은 가운데 사이 30 cm (어깨너비).
    //  - 숨 (위의 숨쉬기와 같은 4.2초 박자): 들이쉬면 가슴이 펴지며 몸통이 조금 뒤로 서고(0.9°) 고개는 그만큼 숙여 시선은 그대로다.
    //    모델 몸이면 윗가슴이 펴지고 어깨(쇄골)가 올라가 팔이 통째로 따라 오른다 (SkinnedPlayerDriver.Breath). 돌려주는 값: 들이쉰 정도 (0~1)
    //  - 몸무게 옮기기 (9초): 엉덩이가 한쪽 다리 위로 1.2 cm 옮겨 가고 몸통은 반대로 1.2° 기울어 머리는 발 위에 남는다. 골반도 1.2° 돈다. 발은 땅에 붙은 채 다리가 받는다.
    //  - 내린 팔: 골반이 도는 것보다 조금 늦게 두 팔이 엇갈려 앞뒤로 1 cm 흔들리고, 따로 4 mm 안에서 떠돈다. 손가락은 천천히 조금 쥐었다 풀린다.
    //  - 둘러보기: 고개가 아주 천천히 좌우 4°·위아래 2.5° 안에서 움직인다 (펄린 잡음이라 되풀이되지 않는다).
    //  - 무릎을 8 mm 풀어 둔다 (곧게 편 다리는 엉덩이를 옮길 틈이 없다)
    const float IdleReach = 0.988f;                                       // 어깨~손목 거리 / 팔 길이
    static readonly Vector3 IdleArmDir = new Vector3(0.158f, -1f, 0.07f); // 오른팔 기준 손 방향 (바깥 9°, 앞 4°). 왼팔은 x를 뒤집는다
    static readonly Vector3 IdleElbowPole = new Vector3(0.05f, -0.2f, -0.4f); // 어깨 기준 팔꿈치가 향할 곳 (오른팔 기준: 뒤, 조금 바깥)
    const float IdleFootX = 0.15f;                                        // 발 가운데의 좌우 자리 (사이 30 cm)
    // 손가락 굽힘 (0 편 손 ~ 1 느슨한 주먹)과 쥐었다 푸는 폭. 12-06 영상을 본 사용자 "손은 펴지게": 0.5(반쯤 쥔 손) → 0.12(거의 편 손, 마디가 아주 조금만 굽는다)
    const float IdleCurl = 0.12f, IdleCurlMove = 0.06f;
    // 생기 크기 배율: 위 주석의 숫자(숨 0.9°·어깨 3°, 엉덩이 1.2 cm, 팔 1 cm, 고개 4°…)에 곱한다. 12-06 영상을 본 사용자 "조금 더 크게" → 1.5배
    const float IdleMotion = 1.5f;

    float Alive(Pose p, float dt)
    {
        lifeT += dt;
        float L = Life * IdleMotion;
        float inhale = 0.5f - 0.5f * Mathf.Sin(breath * 1.5f); // 1 = 다 들이쉼 (위의 숨쉬기가 몸통을 뒤로 세우는 때와 같다)
        float shift = Mathf.Sin(lifeT * 0.7f);                 // +1 = 몸무게가 오른다리에
        float twist = Mathf.Sin(lifeT * 0.7f + 0.8f);
        float lag = Mathf.Sin(lifeT * 0.7f - 0.1f);            // 골반 돌림(twist)보다 0.9 라디안(1.3초) 늦은 팔 흔들림
        float lookY = (Mathf.PerlinNoise(lifeT * 0.25f, 1.7f) - 0.5f) * 2f, lookX = (Mathf.PerlinNoise(lifeT * 0.2f, 4.2f) - 0.5f) * 2f; // 0.12·0.1이면 9초 동안 0.7°만 움직여 보이지 않았다
        p.Drop += 0.008f * L;
        hipShift = new Vector3(0.012f * shift * L, 0f, 0f);
        p.Body += new Vector3(-0.9f * inhale, 1.2f * twist, 1.2f * shift) * L;
        p.Head += new Vector3(0.4f * inhale + 2.5f * lookX, 4f * lookY - 1.2f * twist, -0.8f * shift) * L;

        // 대기 자세: 발은 어깨너비, 팔은 몸 옆에 내린다 (어깨는 지난 프레임 자리: 숨·몸무게 옮기기는 느려 한 프레임 차이는 보이지 않는다)
        p.FootL = new Vector3(-IdleFootX, 0.08f, 0f); p.KneeL = new Vector3(-IdleFootX, 0.5f, 1f);
        p.FootR = new Vector3(IdleFootX, 0.08f, 0f); p.KneeR = new Vector3(IdleFootX, 0.5f, 1f);
        float reach = (Rig.UpperArmLen + Rig.ForearmLen) * IdleReach;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var arm = i == 0 ? Rig.ArmL : Rig.ArmR;
            Vector3 sh = arm != null ? transform.InverseTransformPoint(arm.position)
                                     : new Vector3(side * Rig.Shoulder.x, Rig.BodyY + Rig.Shoulder.y - p.Drop, Rig.Shoulder.z);
            var dir = new Vector3(side * IdleArmDir.x, IdleArmDir.y, IdleArmDir.z).normalized;
            float swing = (0.010f * lag * side + 0.004f * (Mathf.PerlinNoise(lifeT * 0.3f, 7.1f + i * 3f) - 0.5f) * 2f) * L; // 두 팔은 엇갈린다
            var hand = sh + dir * reach + new Vector3(0f, 0f, swing);
            var pole = sh + new Vector3(side * IdleElbowPole.x, IdleElbowPole.y, IdleElbowPole.z);
            var rot = new Vector3(-6f, 0f, side * 4f);
            float curl = Mathf.Max(0f, IdleCurl + IdleCurlMove * (Mathf.PerlinNoise(lifeT * 0.35f, 11.3f + i * 5f) - 0.5f) * 2f * L);
            if (i == 0) { p.HandL = hand; p.ElbowL = pole; p.HandRotL = rot; lifeCurlL = curl; }
            else { p.HandR = hand; p.ElbowR = pole; p.HandRotR = rot; lifeCurlR = curl; }
        }
        return inhale * L;
    }

    // ---------- 걸음 (달리기·빠른 걸음) ----------
    // 한 주기 = 왼발 디딤 → 오른발 디딤 → 왼발 디딤. u = 그 발의 주기 위치(0~1): 0에 발이 땅에 닿고,
    // Stance까지는 땅을 딛고 뒤로 쓸려 가며(몸이 앞으로 나아가는 만큼), 나머지는 발을 들어 앞으로 옮긴다.
    // 달리기는 디딤이 짧아(34%) 두 발이 다 뜨는 순간이 있고, 걷기는 길어(62%) 늘 한 발은 땅에 있다
    struct Gait
    {
        public float Stance, HalfStride, Lift, Lean, BobDepth, BobAmp;
        public float ArmFwd, ArmBack, ElbowBase, ElbowExtra, ArmOut, HandIn;
        // 2026-12-07 자연스러운 달리기 (사용자 "뛰는 폼이 마치 레고"): Natural이면 발을 앞 StrideFront·뒤 StrideBack로 비대칭으로 딛고(발이 몸 가까이 떨어진다),
        // 뒤꿈치→발끝으로 구르며, 몸통 비틀림·기울기가 팔 젓기와 같은 박자이고, 엉덩이가 디딘 발 위로 옮겨 간다.
        // BobSign: 위아래 출렁임 방향 (-1 = 디딤 가운데 가장 높다: 걷기의 거꾸로 선 진자, +1 = 디딤 가운데 가장 낮다: 달리기). ArmLag: 아래팔·손목이 위팔보다 늦는 정도 (주기 비율)
        public bool Natural;
        public float StrideFront, StrideBack, BobSign, ArmLag;
    }

    static readonly Gait RunGait = new Gait
    {
        // 2026-12-07: 예전 값(디딤 34%·보폭 ±0.42·내려앉음 9 cm·출렁임 3 cm, 출렁임 방향이 거꾸로)은 발을 디딘 순간 다리가 닿지 않아(필요 거리 101%) 무릎이 막대처럼 펴지고,
        // 발이 땅에 있을 때 몸이 가장 높았다. 모델 다리(0.795 m)에 맞춰 디딤 22%(약 0.15초)·앞 22 cm·뒤 36 cm, 내려앉음 2 cm + 출렁임 4.5 cm(디딤 가운데 가장 낮다)
        Stance = 0.22f, HalfStride = 0.29f, Lift = 0.30f, Lean = 1f, BobDepth = 0.02f, BobAmp = 0.045f,
        // 팔: 어깨 앞 24°·뒤 44°, 팔꿈치 72~104° (출발 연출 1인칭 75~103°에 가깝게. 예전 18°·62~98°는 앞으로 오는 팔이 작았다)
        ArmFwd = 24f, ArmBack = 44f, ElbowBase = 72f, ElbowExtra = 32f, ArmOut = 0.09f, HandIn = 0.17f,
        Natural = true, StrideFront = 0.22f, StrideBack = 0.36f, BobSign = 1f, ArmLag = 0.1f,
    };

    static readonly Gait WalkGait = new Gait
    {
        Stance = 0.62f, HalfStride = 0.31f, Lift = 0.085f, Lean = 0.3f, BobDepth = 0.035f, BobAmp = 0.016f,
        ArmFwd = 32f, ArmBack = 26f, ElbowBase = 34f, ElbowExtra = 22f, ArmOut = 0.11f, HandIn = 0.15f,
        Natural = false, StrideFront = 0.31f, StrideBack = 0.31f, BobSign = -1f, ArmLag = 0.07f, // 걷기(방공호 귀환 연출)는 예전 그대로
    };

    Pose RunPose(float ph) => DynamicRun ? SprintPose(ph, SprintGait, RunLean) : GaitPose(ph, RunGait, RunLean);
    Pose WalkPose(float ph) => GaitPose(ph, WalkGait, 5f);

    // 발 하나의 자리: z(앞뒤), y(높이), lift(들린 정도 0~1), pitch(발 기울기 도, +면 발끝이 들림), toe(발가락 젖힘 도)
    static void Foot(float u, Gait g, float k, out float z, out float y, out float lift, out float pitch, out float toe, out float follow)
    {
        if (g.Natural)
        {
            NaturalFoot(u, g, k, out z, out y, out lift, out pitch, out toe, out follow);
            return;
        }
        pitch = toe = follow = 0f;
        float L = g.HalfStride * k;
        if (u < g.Stance)
        {
            // 디딤: 발이 땅에 붙은 채 몸 아래를 지나 뒤로 간다 (끝에 뒤꿈치가 살짝 들린다)
            float a = u / g.Stance;
            z = L * (1 - 2 * a);
            y = 0.08f + 0.014f * a * a * a * k;
            lift = 0;
            return;
        }
        // 흔들기: 뒤꿈치가 먼저 높이 올라오고(무릎이 접힌다) 발이 앞으로 나가며 내려와 닿는다
        float w = (u - g.Stance) / (1 - g.Stance);
        float e = w * w * (3 - 2 * w);
        z = -L + 2 * L * e;
        lift = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(w, 0.72f)), 1.3f);
        y = 0.08f + g.Lift * k * lift;
    }

    // 자연스러운 달리기의 발 (2026-12-07, Gait.Natural): 디딤 동안 발은 앞 Lf에서 뒤 Lb까지 몸 빠르기로 쓸려 가며(걸음 시계가 거리로 돌아 미끄러지지 않는다)
    // 뒤꿈치로 닿고(+8°, 디딤 15% 안에 평평) 디딤 뒤쪽 45%에서 뒤꿈치를 들어(최대 -25°) 앞꿈치로 밀어낸다. 발가락은 땅에 남아 젖혀지고(28°) 발목은 앞꿈치 지렛대만큼 올라간다.
    // 흔들기: 떼어진 발이 잠깐 더 뒤로 흐르며(디딤 빠르기의 35%) 무릎이 접혀 뒤꿈치가 높이 차오르고, 앞으로 나간 뒤 닿기 직전 살짝 뒤로 당긴다 (예전 곡선은 양 끝 빠르기가 0이라 발이 쿵 찍혔다).
    // 발끝은 닿기 직전 들린다(+8°). 디딤 끝 ↔ 흔들기 시작, 흔들기 끝 ↔ 디딤 시작에서 자리·각도·높이가 이어진다.
    // follow: 흔드는 발이 땅 대신 정강이를 따라가는 정도 (Tick이 다리를 굽힌 뒤 정강이 각으로 발 기울기를 다시 잡는다: 흔들기 앞·가운데 1, 닿기 전 0).
    // 뒤꿈치를 들 때 발은 앞꿈치(발목 앞 15.5 cm·아래 6 cm)를 축으로 돈다: 발목이 그만큼 올라가고 앞으로 나와 앞꿈치가 땅에서 미끄러지지 않는다 (12-07 검토: 예전 식은 4 cm 미끄러졌다)
    static void NaturalFoot(float u, Gait g, float k, out float z, out float y, out float lift, out float pitch, out float toe, out float follow)
    {
        const float BallL = 0.155f, BallH = 0.06f, HeelDeg = 25f, ToeDeg = 28f, LandDeg = 8f;
        float Lf = g.StrideFront * k, Lb = g.StrideBack * k;
        float phiMax = HeelDeg * k * Mathf.Deg2Rad;
        float dzMax = BallH * Mathf.Sin(phiMax) + BallL * (1f - Mathf.Cos(phiMax)), dyMax = BallH * (Mathf.Cos(phiMax) - 1f) + BallL * Mathf.Sin(phiMax);
        if (u < g.Stance)
        {
            float a = u / g.Stance;
            float heel = Mathf.SmoothStep(0f, 1f, (a - 0.55f) / 0.45f);
            float phi = HeelDeg * heel * k * Mathf.Deg2Rad;
            z = Lf - (Lf + Lb) * a + BallH * Mathf.Sin(phi) + BallL * (1f - Mathf.Cos(phi));
            y = 0.08f + BallH * (Mathf.Cos(phi) - 1f) + BallL * Mathf.Sin(phi);
            lift = 0f;
            pitch = (LandDeg * (1f - Mathf.SmoothStep(0f, 1f, a / 0.15f)) - HeelDeg * heel) * k;
            toe = ToeDeg * heel * k;
            follow = 0f;
            return;
        }
        float w = (u - g.Stance) / (1f - g.Stance);
        float T = 1f - g.Stance;
        float z0 = -Lb + dzMax;
        float v0 = -(Lf + Lb) / g.Stance * 0.35f * T, v1 = -0.25f * (Lf + Lb); // w 기준 시작·끝 접선 (Hermite)
        float w2 = w * w, w3 = w2 * w;
        z = (2f * w3 - 3f * w2 + 1f) * z0 + (w3 - 2f * w2 + w) * v0 + (-2f * w3 + 3f * w2) * Lf + (w3 - w2) * v1;
        lift = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(w, 0.75f)), 1.3f);
        y = 0.08f + dyMax * (1f - Mathf.SmoothStep(0f, 1f, w / 0.3f)) + g.Lift * k * lift;
        // 땅 기준 기울기: 뗀 각(-25°)을 지키다 흔들기 뒤쪽에서 닿을 각(+8°)으로. 앞·가운데는 정강이를 따라간다 (follow)
        pitch = (w < 0.5f ? -HeelDeg : Mathf.Lerp(-HeelDeg, LandDeg, Mathf.SmoothStep(0f, 1f, (w - 0.5f) / 0.4f))) * k;
        follow = Mathf.SmoothStep(0f, 1f, w / 0.15f) * (1f - Mathf.SmoothStep(0f, 1f, (w - 0.5f) / 0.35f));
        toe = ToeDeg * (1f - Mathf.SmoothStep(0f, 1f, w / 0.2f)) * k;
    }

    // 정강이를 따라가는 발 기울기 (도, 사람 기준): 정강이와 직각인 자리에서 15° 더 편다 (힘을 뺀 발목). 정강이가 뒤로 젖혀질수록(발목이 무릎보다 뒤) 발끝이 내려간다
    float ShinFollowPitch(Transform shin)
    {
        if (shin == null) return 0f;
        var d = transform.InverseTransformDirection(-shin.up); // 정강이 마디의 아래쪽(-y)이 발목 쪽 (Aim)
        float alpha = Mathf.Atan2(-d.z, -d.y) * Mathf.Rad2Deg;
        return -alpha - 15f;
    }

    Pose GaitPose(float ph, Gait g, float leanDeg)
    {
        float k = Mathf.Clamp01(RunAmount);
        float uL = Mathf.Repeat(ph / (Mathf.PI * 2), 1f), uR = Mathf.Repeat(uL + 0.5f, 1f);
        var p = stand.Clone();

        // 다리 (자연스러운 달리기는 발을 몸 가운데 쪽으로 모은다: 빨라질수록 ±11 → ±6 cm, 무릎도 안쪽으로)
        Foot(uL, g, k, out float zL, out float yL, out float liftL, out float pitchL, out float toeL, out float followL);
        Foot(uR, g, k, out float zR, out float yR, out float liftR, out float pitchR, out float toeR, out float followR);
        float fx = g.Natural ? Mathf.Lerp(0.11f, 0.06f, k) : 0.11f, kx = g.Natural ? Mathf.Lerp(0.14f, 0.09f, k) : 0.14f;
        p.FootL = new Vector3(-fx, yL, zL);
        p.FootR = new Vector3(fx, yR, zR);
        p.KneeL = new Vector3(-kx, 0.5f + 0.2f * liftL, 1.1f);
        p.KneeR = new Vector3(kx, 0.5f + 0.2f * liftR, 1.1f);

        // 몸: 걷기는 디딤 가운데서 가장 높고(BobSign -1, 예전 그대로), 달리기는 디딤 가운데서 가장 낮고 두 발이 뜰 때 가장 높다 (BobSign +1)
        float cyc = Mathf.Sin(uL * Mathf.PI * 2), cyc2 = Mathf.Cos(uL * Mathf.PI * 2);
        float bob = g.BobSign * Mathf.Cos((uL - g.Stance * 0.5f) * Mathf.PI * 4);
        float lean = leanDeg * g.Lean * k;
        p.Drop = g.BobDepth * k + g.BobAmp * k * (0.5f + 0.5f * bob);
        if (g.Natural)
        {
            // 몸통 비틀림은 팔 젓기와 같은 박자 (왼발이 닿을 때 왼어깨가 뒤), 옆기울기는 디딘 발 쪽으로 (디딤 가운데 최대).
            // 머리는 비틀림의 80%·기울기의 70%를 되돌려 앞을 보고, 숙인 몸에서 4~5° 아래를 본다. 엉덩이는 디딘 발 위로 1.5 cm
            float mid = Mathf.Cos((uL - g.Stance * 0.5f) * Mathf.PI * 2);
            float twist = -8f * cyc2 * k, roll = 2.5f * mid * k;
            p.Body = new Vector3(lean + 1.5f * bob * k, twist, roll);
            p.Head = new Vector3(-lean * 0.8f + 2f - 1.2f * bob * k, -0.8f * twist, -0.7f * roll);
            gaitHipX = -0.015f * mid * k;
            gaitPitchL = pitchL; gaitPitchR = pitchR; gaitToeL = toeL; gaitToeR = toeR; gaitFollowL = followL; gaitFollowR = followR;
            gaitSwL = -cyc2; gaitSwR = -Mathf.Cos(uR * Mathf.PI * 2);
            gaitClavL = gaitSwL * k; gaitClavR = gaitSwR * k;
        }
        else
        {
            p.Body = new Vector3(lean + 1.5f * bob * k, 6f * cyc * k, 2.5f * cyc2 * k);
            p.Head = new Vector3(-lean * 0.45f + 3f - 1.2f * bob * k, -4f * cyc * k, -1.5f * cyc2 * k);
        }

        // 팔: 같은 쪽 다리와 반대로. 어깨에서 흔들고 팔꿈치는 굽힌 채(달리기) 손은 안쪽으로 모인다. 아래팔·손목은 위팔보다 조금 늦게 따라온다 (채찍처럼)
        Arm(p, true, -Mathf.Cos(uL * Mathf.PI * 2), -Mathf.Cos((uL - g.ArmLag) * Mathf.PI * 2), g, k, lean);
        Arm(p, false, -Mathf.Cos(uR * Mathf.PI * 2), -Mathf.Cos((uR - g.ArmLag) * Mathf.PI * 2), g, k, lean);
        return p;
    }

    // 팔 하나. sw: -1(뒤) ~ 1(앞), swLag: 조금 늦은 흔들림 (팔꿈치 굽힘·손목에 쓴다). 어깨 자리는 몸통 기울기를 따라 돈다 (사람 기준 좌표)
    void Arm(Pose p, bool left, float sw, float swLag, Gait g, float k, float leanDeg)
    {
        float side = left ? -1f : 1f;
        float lean = leanDeg * Mathf.Deg2Rad;
        var sh = Rig.Shoulder; // 몸통 관절 기준 어깨 (몸통이 lean만큼 앞으로 숙는다)
        Vector3 shoulder;
        var yawQ = Quaternion.identity;
        if (g.Natural)
        {
            // 자연스러운 달리기: 어깨 자리는 몸통의 숙임·비틀림·기울기와 엉덩이 옆 출렁임을 모두 따라가고, 팔 흔들기 면도 몸통 비틀림을 탄다
            shoulder = new Vector3(gaitHipX, Rig.BodyY - p.Drop, 0f) + Quaternion.Euler(p.Body) * new Vector3(side * sh.x, sh.y, sh.z);
            yawQ = Quaternion.Euler(0f, p.Body.y, 0f);
        }
        else shoulder = new Vector3(side * sh.x, Rig.BodyY - p.Drop + sh.y * Mathf.Cos(lean) - sh.z * Mathf.Sin(lean), sh.y * Mathf.Sin(lean) + sh.z * Mathf.Cos(lean));
        float theta = (sw > 0 ? g.ArmFwd * sw : g.ArmBack * sw) * k * Mathf.Deg2Rad;
        float bend = (g.ElbowBase + g.ElbowExtra * (0.5f + 0.5f * swLag)) * Mathf.Deg2Rad * Mathf.Lerp(0.3f, 1f, k);
        // 팔은 몸통을 따라 다 숙지 않고 중력 쪽으로 늘어진다 (몸 기울기의 40%만 따라간다)
        float a = theta + lean * 0.4f;
        var upper = yawQ * new Vector3(side * g.ArmOut, -Mathf.Cos(a), Mathf.Sin(a)).normalized;
        float f = a + bend;
        var fore = yawQ * new Vector3(-side * g.HandIn * (0.5f + 0.5f * sw), -Mathf.Cos(f), Mathf.Sin(f)).normalized;
        var elbow = shoulder + upper * Rig.UpperArmLen;
        var wrist = elbow + fore * Rig.ForearmLen;
        // 서 있는 자세(k=0)의 손 자리와 섞어 멈춰 설 때 팔이 자연스럽게 내려온다
        var restHand = left ? stand.HandL : stand.HandR;
        var restElbow = left ? stand.ElbowL : stand.ElbowR;
        // 팔꿈치는 위에서 계산한 자리 그대로 (몸 옆으로 살짝만). 예전 바깥 28cm·뒤 18cm 기준점은 팔꿈치를 옆으로 벌려 들어 올려,
        // 짧은 모델 팔(위팔 25cm·아래팔 20cm)이 앞으로 뻗어 무언가를 잡으려는 것처럼 보였다 (12-03)
        var pole = elbow + new Vector3(side * 0.03f, -0.04f, -0.02f);
        var hand = Vector3.Lerp(restHand, wrist, Mathf.Clamp01(k * 1.5f));
        var elbowPole = Vector3.Lerp(restElbow, pole, Mathf.Clamp01(k * 1.5f));
        // 손목: 앞으로 올 때 손등이 젖혀지고 뒤로 갈 때 손바닥이 뒤를 본다. 멈춰 서면 힘을 뺀 손으로 돌아간다
        var restRot = left ? Stand.HandRotL : Stand.HandRotR;
        var rot = Vector3.Lerp(restRot, new Vector3(-16f - 16f * swLag, side * 5f, side * (7f + 3f * sw)), Mathf.Clamp01(k * 1.5f));
        if (left) { p.HandL = hand; p.ElbowL = elbowPole; p.HandRotL = rot; }
        else { p.HandR = hand; p.ElbowR = elbowPole; p.HandRotR = rot; }
    }

    // ---------- 전력 질주 (DynamicRun, 2026-12-11 도입 컷씬 3번 장면) ----------
    // 사용자 "방공호로 뛰어가는 장면에서 손이 어색합니다. 손을 펴주세요 그리고 좀더 역동적으로 달리기 모션을 만들어주세요 지금은 로봇이 뛰어가는것 같아요".
    // 예전 걸음(GaitPose + RunGait)은 매 주기 똑같은 사인 곡선이라 기계처럼 보였다. 급히 대피하는 사람의 전력 질주를 본떠:
    //  - 손: 반쯤 쥔 주먹(0.55~0.7) 대신 힘을 뺀 편 손(굽힘 0.2~0.28, 손가락이 살짝 오므라지고 새끼 쪽이 조금 더 굽고 엄지는 검지 옆에: CharacterRig.FingerOpen), 손바닥은 몸 안쪽을 보고 칼날처럼 앞뒤로 가른다
    //    (실행 중 뼈로 잰 손바닥 방향이 한 주기 내내 몸 안쪽. 손목을 비틀면 앞에서 손바닥이 아래·뒤를 봐 손을 흔드는 것처럼 보였다.
    //    12-11 검수: 굽힘 0.09~0.15의 쫙 편 손은 손가락이 부채처럼 벌어져 '안녕' 하는 손으로 보였다 → 조금 더 굽히고 손가락을 모은다)
    //  - 팔: 앞 26°·뒤 78°로 젓는다 (손목이 앞에서 입보다 20 cm쯤 아래, 뒤에서 엉덩이 뒤). 팔꿈치는 뒤에서 조금 펴지고(굽힘 78°) 앞에서 접힌다(108°:
    //    실행 중 뼈로 잰 앞 끝 팔꿈치 안쪽 각 약 90°. 자세 값과 뼈 각이 18°쯤 다르다).
    //    앞으로 빨리 차고 뒤에서 잠깐 머문다 (ArmWarp). 쇄골이 앞서고 팔꿈치·손목이 차례로 늦게 따라온다. 뒤로 갈 때는 팔이 조금 벌어져 손이 엉덩이를 스치지 않는다.
    //    12-11 검수: 앞 44°·팔꿈치 88°·손 모으기 0.08이면 앞으로 온 손이 몸 가운데를 넘어 입·코 높이까지 올라가 입을 가리는 것처럼, 가까이서는 손을 흔드는 것처럼 보였다
    //    → 앞을 26°로 낮추고 팔꿈치를 더 접고(앞으로 뻗어 무언가를 잡으려는 팔처럼 보이지 않게) 손을 덜 모은 뒤, 손목이 몸 가운데선에서 제 쪽 SprintMidline 안으로 넘어오지 않게 막는다
    //  - 다리: 흔드는 발의 궤적을 점 일곱 개의 곡선으로 (SprintFoot): 떼자마자 뒤꿈치가 엉덩이 쪽으로 차오르고(발목 약 0.5 m),
    //    무릎이 앞으로 높이 나온 뒤(허벅지 앞 70°) 정강이를 뻗어 몸 가까이(앞 16 cm) 당겨 딛는다. 디딤·밀어내기는 NaturalFoot과 같고 뒤 44 cm까지 쭉 민다 (허벅지 뒤 20°).
    //    보폭 합 60 cm(예전 58)·디딤 22%로 한 주기 2.73 m(예전 2.64 m): RunSpeed 4 m/s에서 초당 2.93걸음(예전 3.04). 발소리는 같은 걸음 시계로 발이 닿는 순간 나므로
    //    박자가 함께 바뀐다 (12-11 측정: 발소리 − 닿는 순간 +20~23 ms, 예전 +23~27 ms)
    //  - 몸: 19° 숙이고 출발하는 첫 걸음들은 더 (최대 +7°). 골반이 다리를 따라 ±6° 돌고(모델 루트), 어깨는 팔을 따라 반대로 ±10°, 머리는 앞을 지킨다.
    //    문에 손을 붙이는 동안은 숙임처럼 골반·어깨 돌림도 쉰다. 위아래 출렁임은 디딤에서 눌렸다가 떠 있을 때 튀어 오르는 꼴 (아래가 뾰족한 곡선)
    //  - 걸음마다 조금씩 다르게: 보폭 ±3%, 팔 크기 ±7%, 숙임 ±1°, 머리 ±1.5° (걸음 시계로 정해지는 펄린 잡음: Random을 쓰지 않아 늘 같은 영상이 나온다)
    // 발소리는 발이 닿는 그 순간에 난다 (Tick: 걸음 시계가 2π의 배수·홀수 배를 지날 때 = 발 궤적의 u = 0, 디딤 시작)
    static readonly Gait SprintGait = new Gait
    {
        Stance = 0.22f, HalfStride = 0.30f, Lift = 0.42f, Lean = 1f, BobDepth = 0.02f, BobAmp = 0.055f,
        ArmFwd = 26f, ArmBack = 78f, ElbowBase = 78f, ElbowExtra = 30f, ArmOut = 0.08f, HandIn = 0.03f,
        Natural = true, StrideFront = 0.16f, StrideBack = 0.44f, BobSign = 1f, ArmLag = 0.05f,
    };
    const float SprintLeanAdd = 5f, SprintStartLean = 7f, SprintPelvisDeg = 6f, SprintShoulderDeg = 10f;
    const float SprintMidline = 0.08f; // 손목이 몸 가운데선(배우 기준 x = 0)에서 제 쪽으로 이만큼(m)보다 안으로 넘어오지 않는다 (부드럽게 막는다)
    // 흔드는 발의 궤적 (흔들기 진행 w): 앞뒤 자리(m, 전력 질주 보폭 기준, 처음 점은 뗀 자리)와 들림(0~1, Lift를 곱한다)
    static readonly float[] SwingW = { 0f, 0.15f, 0.35f, 0.55f, 0.75f, 0.9f, 1f };
    static readonly float[] SwingZ = { 0f, -0.47f, -0.24f, 0.0f, 0.22f, 0.22f, 0.16f };
    static readonly float[] SwingLift = { 0f, 0.5f, 1f, 0.88f, 0.6f, 0.2f, 0f };
    readonly float[] swz = new float[7];

    // 걸음 시계로 정해지는 잡음 (-1~1). f: 걸음 시계 1 라디안에 펄린 좌표가 움직이는 만큼
    static float Noise(float ph, float f, float seed) => Mathf.PerlinNoise(ph * f, seed) * 2f - 1f;
    static float StrideMul(float ph) => 1f + 0.03f * Noise(ph, 0.09f, 5.3f);
    // 팔 젓기 시간 비틀기: 앞으로 가는 반 주기가 짧고(빨리 찬다) 뒤 끝에서 느려진다(잠깐 머문다). 0→0, 1→1
    static float ArmWarp(float u)
    {
        const float b = 0.25f, c = 0.2f, tau = Mathf.PI * 2f;
        return u - b * Mathf.Sin(tau * u) / tau + c * (1f - Mathf.Cos(tau * u)) / tau;
    }

    // 키 값을 지나는 부드러운 곡선 (Catmull-Rom 접선, 양 끝 접선은 따로 준다)
    static float Spline(float[] xs, float[] ys, float x, float m0, float m1)
    {
        int n = xs.Length;
        int i = 0;
        while (i < n - 2 && x > xs[i + 1]) i++;
        float h = xs[i + 1] - xs[i];
        float s = Mathf.Clamp01((x - xs[i]) / h);
        float mi = i == 0 ? m0 : (ys[i + 1] - ys[i - 1]) / (xs[i + 1] - xs[i - 1]);
        float mj = i + 1 == n - 1 ? m1 : (ys[i + 2] - ys[i]) / (xs[i + 2] - xs[i]);
        float s2 = s * s, s3 = s2 * s;
        return (2f * s3 - 3f * s2 + 1f) * ys[i] + (s3 - 2f * s2 + s) * h * mi + (-2f * s3 + 3f * s2) * ys[i + 1] + (s3 - s2) * h * mj;
    }

    // 전력 질주의 발: 디딤은 NaturalFoot 그대로 (보폭에 sm을 곱한다), 흔들기는 SwingZ·SwingLift 곡선
    void SprintFoot(float u, Gait g, float k, float sm, out float z, out float y, out float lift, out float pitch, out float toe, out float follow)
    {
        var gs = g;
        gs.StrideFront *= sm; gs.StrideBack *= sm;
        NaturalFoot(u, gs, k, out z, out y, out lift, out pitch, out toe, out follow);
        if (u < g.Stance) return;
        const float BallL = 0.155f, BallH = 0.06f, HeelDeg = 25f;
        float Lf = gs.StrideFront * k, Lb = gs.StrideBack * k;
        float phiMax = HeelDeg * k * Mathf.Deg2Rad;
        float dzMax = BallH * Mathf.Sin(phiMax) + BallL * (1f - Mathf.Cos(phiMax)), dyMax = BallH * (Mathf.Cos(phiMax) - 1f) + BallL * Mathf.Sin(phiMax);
        float w = (u - g.Stance) / (1f - g.Stance);
        float T = 1f - g.Stance;
        swz[0] = -Lb + dzMax;
        for (int i = 1; i < 6; i++) swz[i] = SwingZ[i] * sm * k;
        swz[6] = Lf;
        float v0 = -(Lf + Lb) / g.Stance * 0.35f * T, v1 = -0.25f * (Lf + Lb);
        z = Spline(SwingW, swz, w, v0, v1);
        lift = Mathf.Max(0f, Spline(SwingW, SwingLift, w, 4f, -1.2f));
        y = 0.08f + dyMax * (1f - Mathf.SmoothStep(0f, 1f, w / 0.3f)) + g.Lift * k * lift;
    }

    Pose SprintPose(float ph, Gait g, float leanDeg)
    {
        float k = Mathf.Clamp01(RunAmount);
        float uL = Mathf.Repeat(ph / (Mathf.PI * 2), 1f), uR = Mathf.Repeat(uL + 0.5f, 1f);
        float sm = StrideMul(ph);
        var p = stand.Clone();

        // 다리
        SprintFoot(uL, g, k, sm, out float zL, out float yL, out float liftL, out float pitchL, out float toeL, out float followL);
        SprintFoot(uR, g, k, sm, out float zR, out float yR, out float liftR, out float pitchR, out float toeR, out float followR);
        float fx = Mathf.Lerp(0.11f, 0.06f, k), kx = Mathf.Lerp(0.14f, 0.09f, k);
        p.FootL = new Vector3(-fx, yL, zL);
        p.FootR = new Vector3(fx, yR, zR);
        p.KneeL = new Vector3(-kx, 0.5f + 0.2f * liftL, 1.1f);
        p.KneeR = new Vector3(kx, 0.5f + 0.2f * liftR, 1.1f);

        // 출렁임: 한 걸음(반 주기) 안의 자리 s (0 = 발이 닿음). 디딤 가운데 조금 뒤(s 0.22)에 가장 낮고, 떠 있을 때 가장 높다.
        // 1.4제곱으로 아래를 뾰족하게: 디딤에서 짧게 눌렸다가 튀어 오르고 떠 있는 동안은 높이 머문다
        float s = Mathf.Repeat(uL * 2f, 1f);
        float squash = Mathf.Pow(0.5f + 0.5f * Mathf.Cos((s - 0.22f) * Mathf.PI * 2f), 1.4f);
        float squashLag = Mathf.Pow(0.5f + 0.5f * Mathf.Cos((s - 0.30f) * Mathf.PI * 2f), 1.4f); // 머리는 조금 늦게 따라간다
        p.Drop = g.BobDepth * k + g.BobAmp * k * squash;

        // 숙임: 19° + 출발하는 첫 걸음들 (달리기 1.3초까지 줄어든다) + 걸음마다 ±1°. 문에 손을 붙이는 동안은 연출의 숙임(RunLean)만
        float lockW = Mathf.Max(lockWL, lockWR);
        float start = SprintStartLean * (1f - Mathf.SmoothStep(0f, 1f, (runClock - 0.4f) / 0.9f));
        float lean = (leanDeg + (SprintLeanAdd + start + Noise(ph, 0.13f, 8.8f)) * (1f - lockW)) * g.Lean * k;

        // 골반은 다리를 따라 (앞으로 나간 다리 쪽 엉덩이가 앞으로: 왼발이 닿기 조금 전에 가장 많이), 어깨는 팔을 따라 반대로 조금 늦게.
        // 몸통 관절 회전은 골반 기준이라 (모델 루트가 골반만큼 돌아 있다) 어깨 돌림에서 골반 돌림을 뺀다.
        // 두 손을 문에 붙이는 동안은 돌림도 쉰다 (12-11 검수: 돌림 합 ±16°가 남으면 밀대에 붙인 팔이 그만큼 더 늘어난다)
        float tau = Mathf.PI * 2f;
        float twistW = k * (1f - lockW);
        float pelvis = SprintPelvisDeg * twistW * Mathf.Cos((uL + 0.03f) * tau);
        float shoulders = -SprintShoulderDeg * twistW * Mathf.Cos((uL - 0.04f) * tau) * (1f + 0.08f * Noise(ph, 0.1f, 3.7f));
        float mid = Mathf.Cos((uL - g.Stance * 0.5f) * tau);
        float roll = 2.5f * mid * k;
        p.Body = new Vector3(lean + 2.5f * (squash - 0.5f) * k, shoulders - pelvis, roll);
        // 머리: 시선은 앞을 지킨다 (어깨·골반 돌림을 90% 되돌리고, 숙인 몸에서 3° 아래를 본다). 출렁임은 조금 늦게 덜 되돌려 살짝 끄덕인다. 걸음마다 ±1.5°
        float headYaw = -0.9f * shoulders + 1.5f * Noise(ph, 0.11f, 12.4f) * k;
        float headPitch = -lean * 0.85f + 3f - 2f * (squashLag - 0.5f) * k + 1f * Noise(ph, 0.09f, 15.1f) * k;
        p.Head = new Vector3(headPitch, headYaw, -0.7f * roll);
        gaitPelvis = pelvis;
        gaitHipX = -0.015f * mid * k;
        gaitPitchL = pitchL; gaitPitchR = pitchR; gaitToeL = toeL; gaitToeR = toeR; gaitFollowL = followL; gaitFollowR = followR;

        // 팔: 쇄골이 조금 앞서고 위팔 → 팔꿈치 → 손목 순으로 늦게 따라온다
        for (int i = 0; i < 2; i++)
        {
            float u = i == 0 ? uL : uR;
            float amp = 1f + 0.07f * Noise(ph, 0.12f, 21.3f + i * 4.1f);
            float sw = -Mathf.Cos(ArmWarp(u) * tau);
            float swElbow = -Mathf.Cos(ArmWarp(Mathf.Repeat(u - g.ArmLag, 1f)) * tau);
            float swWrist = -Mathf.Cos(ArmWarp(Mathf.Repeat(u - g.ArmLag * 1.8f, 1f)) * tau);
            float swClav = -Mathf.Cos(ArmWarp(Mathf.Repeat(u + 0.04f, 1f)) * tau);
            SprintArm(p, i == 0, sw, swElbow, swWrist, amp, pelvis, g, k, lean);
            if (i == 0) { gaitSwL = swWrist; gaitClavL = swClav * k; }
            else { gaitSwR = swWrist; gaitClavR = swClav * k; }
        }
        return p;
    }

    // 전력 질주의 팔 하나. sw: 위팔 흔들림 (-1 뒤 ~ 1 앞), swElbow·swWrist: 늦게 따라오는 팔꿈치·손목. 어깨 자리는 골반·몸통 돌림과 숙임·기울기를 따라간다
    void SprintArm(Pose p, bool left, float sw, float swElbow, float swWrist, float amp, float pelvis, Gait g, float k, float leanDeg)
    {
        float side = left ? -1f : 1f;
        float lean = leanDeg * Mathf.Deg2Rad;
        var sh = Rig.Shoulder;
        var shoulder = new Vector3(gaitHipX, Rig.BodyY - p.Drop, 0f) + Quaternion.Euler(0f, pelvis, 0f) * (Quaternion.Euler(p.Body) * new Vector3(side * sh.x, sh.y, sh.z));
        var yawQ = Quaternion.Euler(0f, pelvis + p.Body.y, 0f);
        float theta = (sw > 0 ? g.ArmFwd * sw : g.ArmBack * sw) * amp * k * Mathf.Deg2Rad;
        // 팔꿈치 굽힘: 뒤에서 78°(조금 펴진다) → 앞에서 108°(접힌다)
        float bend = (g.ElbowBase + g.ElbowExtra * (0.5f + 0.5f * swElbow)) * Mathf.Deg2Rad * Mathf.Lerp(0.3f, 1f, k);
        float a = theta + lean * 0.4f;
        // 위팔·아래팔은 뒤로 갈 때 조금 벌어진다(손이 엉덩이를 스치지 않게). 앞으로 올 때 위팔을 몸 쪽으로 모으던 것(−0.05)은 뺐다 (12-11 검수: 손이 몸 가운데를 넘어 입 앞에 왔다)
        var upper = yawQ * new Vector3(side * (g.ArmOut + 0.12f * Mathf.Max(0f, -sw)), -Mathf.Cos(a), Mathf.Sin(a)).normalized;
        float f = a + bend;
        var fore = yawQ * new Vector3(-side * g.HandIn * (0.5f + 0.5f * swElbow) + side * 0.1f * Mathf.Max(0f, -swElbow), -Mathf.Cos(f), Mathf.Sin(f)).normalized;
        var elbow = shoulder + upper * Rig.UpperArmLen;
        var wrist = elbow + fore * Rig.ForearmLen;
        // 손목이 몸 가운데선을 넘지 않게: 제 쪽 SprintMidline보다 안으로 오면 부드럽게 막는다 (softplus, 넓이 3 cm. 멀리 떨어진 손은 그대로)
        const float soft = 0.03f;
        float inX = (side * wrist.x - SprintMidline) / soft;
        wrist.x = side * (SprintMidline + soft * (inX > 8f ? inX : Mathf.Log(1f + Mathf.Exp(inX))));
        var restHand = left ? stand.HandL : stand.HandR;
        var restElbow = left ? stand.ElbowL : stand.ElbowR;
        var pole = elbow + new Vector3(side * 0.03f, -0.04f, -0.02f);
        float kk = Mathf.Clamp01(k * 1.5f);
        var hand = Vector3.Lerp(restHand, wrist, kk);
        var elbowPole = Vector3.Lerp(restElbow, pole, kk);
        // 손목: 편 손이 아래팔을 곧게 이어 칼날처럼 (손바닥이 몸 안쪽, 비틀지 않는다). 꺾임은 몇 도 안에서만.
        // 손 관절의 x축이 손바닥 쪽 축이라(실행 중 뼈로 확인: 손가락 −y, 엄지 쪽 +z) x를 +로 돌리면 손가락이 새끼 쪽(앞 끝에서는 앞·아래)으로 기운다.
        // 앞 끝에서 +10°: 아래팔이 서 있어도 손가락이 위가 아니라 앞을 본다 (12-11 검수: 예전 −8°는 반대로 손가락을 위로 세워 손을 흔드는 것처럼 보였다)
        var restRot = left ? Stand.HandRotL : Stand.HandRotR;
        var rot = Vector3.Lerp(restRot, new Vector3(5f + 5f * swWrist, side * 3f, side * (2f - 4f * swWrist)), kk);
        if (left) { p.HandL = hand; p.ElbowL = elbowPole; p.HandRotL = rot; }
        else { p.HandR = hand; p.ElbowR = elbowPole; p.HandRotR = rot; }
    }

    void Apply(Pose p)
    {
        // 계단을 내려갈 때: 낮은 계단을 딛는 발이 닿게 엉덩이를 그 높이 차의 60%만큼 내린다 (지난 프레임의 발 아래 높이. 12-07 검토: 다리가 곧게 펴졌다)
        float stairDrop = FootProbe && Current == Mode.Run ? Mathf.Max(0f, -Mathf.Min(probeL, probeR)) * 0.6f : 0f;
        model.localPosition = new Vector3(hipShift.x, -p.Drop - stairDrop, hipShift.z); // hipShift: 생기(Alive)·달리기가 옮긴 엉덩이 (평소 0)
        if (DynamicRun)
        {
            // 전력 질주의 골반 돌림: 모델 루트(발밑 가운데)를 위 축으로 돌린다. 다리는 IK라 발은 제자리, 몸통은 SprintPose가 이만큼 되돌려 어깨를 따로 돌린다
            model.localRotation = Quaternion.Euler(0f, pelvisNow, 0f);
            Rig.PelvisYaw = pelvisNow;
        }
        Rig.Body.localRotation = Quaternion.Euler(p.Body);
        Rig.Head.localRotation = Quaternion.Euler(p.Head);
        var fwd = transform.forward;
        var right = transform.right;
        Vector3 P(Vector3 local) => transform.TransformPoint(local);
        // 자세의 발 목표는 발목 높이 0.08 기준이다 (몸마다 발목 높이만큼 올린다)
        var ankle = new Vector3(0, Rig.AnkleH - 0.08f, 0);
        Vector3 footL = p.FootL, footR = p.FootR; // 자세 값은 고치지 않는다 (정적 자세를 함께 쓴다)
        if (FeetWorld)
        {
            var l = transform.InverseTransformPoint(FootWorldL);
            var r = transform.InverseTransformPoint(FootWorldR);
            footL.x = l.x; footL.z = l.z;
            footR.x = r.x; footR.z = r.z;
            if (FootLiftL >= 0f) footL.y = 0.08f + FootLiftL;
            if (FootLiftR >= 0f) footR.y = 0.08f + FootLiftR;
        }
        // 계단: 달릴 때 발마다 그 아래 땅 높이만큼 발을 올리고 내린다 (몸은 연출이 발밑 한 점의 땅을 따라가게 둔다)
        if (FootProbe && Current == Mode.Run)
        {
            float kp = 1f - Mathf.Exp(-18f * Mathf.Max(0f, tickDt));
            probeL = Mathf.Lerp(probeL, ProbeGround(P(footL)), kp);
            probeR = Mathf.Lerp(probeR, ProbeGround(P(footR)), kp);
            footL.y += probeL;
            footR.y += probeR;
        }
        else probeL = probeR = 0f;
        footWorldL = P(footL); footWorldR = P(footR);
        Reach(Rig.LegL, Rig.ShinL, Rig.ThighLen, Rig.ShinLen, P(footL + ankle), P(p.KneeL), fwd, right);
        Reach(Rig.LegR, Rig.ShinR, Rig.ThighLen, Rig.ShinLen, P(footR + ankle), P(p.KneeR), fwd, right);
        ArmIK(true, P(p.HandL), P(p.ElbowL), p.HandRotL, p.MouthL);
        ArmIK(false, P(p.HandR), P(p.ElbowR), p.HandRotR, 0f);
    }

    // 팔 하나: 자세의 손목 자리에 '입 가리기'와 '바깥 점에 붙이기'를 섞어 굽히고, 손목을 돌린다
    void ArmIK(bool left, Vector3 wrist, Vector3 pole, Vector3 handRot, float mouth)
    {
        var upper = left ? Rig.ArmL : Rig.ArmR;
        var fore = left ? Rig.ForeL : Rig.ForeR;
        var hand = left ? Rig.HandL : Rig.HandR;
        var fwd = transform.forward;
        var worldRot = Quaternion.identity;
        float w = 0;
        if (mouth > 0)
        {
            // 머리의 입 위치: 손바닥이 입을 보고, 손가락은 (사람의) 오른쪽 위로 입을 가로지른다
            var mouthPos = Rig.Mouth != null ? Rig.Mouth.position : Rig.Head.TransformPoint(MouthFallback);
            var hf = Rig.Head.forward;
            var hr = Rig.Head.right;
            // 손바닥은 입을 보되 손가락 쪽이 얼굴에서 살짝 들리게 12° 기운다: 감긴 손가락이 다시 뺨 쪽으로 내려와 얼굴의 곡면을 감싼다
            var palmNormal = (-hf * 0.978f + hr * 0.208f).normalized;
            // 손가락은 비스듬히 위로 (가로로 눕히면 손목이 입 옆으로 올라가, 짧은 모델 팔의 팔꿈치가 어깨 높이로 들린다)
            var fingers = (hr * 0.8f + Rig.Head.up * 0.5f).normalized;
            worldRot = HandRotation(left, palmNormal, fingers);
            var palm = mouthPos + hf * MouthGap - hr * 0.01f - Rig.Head.up * 0.028f;
            wrist = Vector3.Lerp(wrist, palm - worldRot * new Vector3(0, -Rig.PalmDepth, 0), mouth);
            // 손은 가슴 앞을 지나 아래·앞에서 올라와 입에 닿는다 (예전에는 바깥·위로 돌아 손이 눈과 이마를 지나간 뒤 내려왔다)
            wrist += (-Rig.Head.up * 0.06f - Rig.Head.right * 0.03f + Rig.Head.forward * 0.11f) * Mathf.Sin(mouth * Mathf.PI);
            w = mouth;
        }
        float lw = left ? lockWL : lockWR;
        if (lw > 0)
        {
            var lr = left ? lockRotL : lockRotR;
            var lp = left ? lockPalmL : lockPalmR;
            wrist = Vector3.Lerp(wrist, lp - lr * new Vector3(0, -Rig.PalmDepth, 0), lw);
            if (left ? lockPoleOnL : lockPoleOnR) pole = Vector3.Lerp(pole, left ? lockPoleL : lockPoleR, lw);
            worldRot = w > 0 ? Quaternion.Slerp(worldRot, lr, lw) : lr;
            w = Mathf.Max(w, lw);
        }
        float a = Rig.UpperArmLen, b = Rig.ForearmLen;
        if (Rig.MaxArmStretch > 1f)
        {
            // 모델 몸은 팔이 조금 짧다: 바깥 점에 붙인 손(LockHand)이 닿지 않으면 팔을 늘여(최대 MaxArmStretch배) 문·바퀴에 손이 닿게 한다.
            // 붙이지 않은 손은 늘이지 않는다 (예전 자세 값이 닿지 않는다고 팔을 늘이면 선 자세에서 팔이 20% 길어진다, 검토 11-24)
            float need = Mathf.Clamp((wrist - upper.position).magnitude / ((a + b) * 0.995f), 1f, Rig.MaxArmStretch);
            float st = Mathf.Lerp(1f, need, left ? lockWL : lockWR);
            a *= st; b *= st;
            fore.localPosition = new Vector3(0, -a, 0);
            hand.localPosition = new Vector3(0, -b, 0);
        }
        Reach(upper, fore, a, b, wrist, pole, fwd, transform.right);
        var local = Quaternion.Euler(handRot);
        if (w > 0) local = Quaternion.Slerp(local, Quaternion.Inverse(fore.rotation) * worldRot, w);
        hand.localRotation = local;
        // 모델 몸 손가락 굽힘: 달리고 걸을 때 느슨한 주먹, 서고 앉으면 힘을 뺀 손, 입을 가리면 둥글게 감싼 손
        float curl;
        float lw2 = left ? lockWL : lockWR;
        if (Current == Mode.Run && NaturalHands)
        {
            // 달리는 손 (2026-12-07, 사용자 "손가락도 딱딱하고"): 팔이 앞으로 올 때 조금 더 쥐고(0.7) 뒤로 가면 푼다(0.55). 손가락은 팔보다 조금 늦게 따라간다 (초당 12).
            // 문을 밀 때(바깥 점에 손을 붙일 때)는 손바닥을 편다 (예전에는 달리는 내내 같은 주먹이고 문도 주먹으로 밀었다)
            float want = 0.55f + 0.15f * (0.5f + 0.5f * (left ? gaitSwL : gaitSwR));
            // 전력 질주 (12-11, 사용자 "손을 펴주세요"): 힘을 뺀 편 손. 앞으로 찰 때 가장 펴지고(0.2) 뒤에서 조금 굽는다(0.28), 걸음마다 ±0.02.
            // (처음 값 0.09~0.15는 손가락이 곧게 뻗어 부채처럼 벌어져 손을 흔드는 것처럼 보였다, 12-11 검수. 힘을 뺀 손은 손가락이 살짝 오므라진다)
            if (DynamicRun) want = 0.2f + 0.08f * (0.5f - 0.5f * (left ? gaitSwL : gaitSwR)) + 0.02f * Noise(phase, 0.1f, left ? 31.7f : 37.3f);
            float sm = left ? curlSmL : curlSmR;
            sm = sm < 0f ? want : sm + (want - sm) * (1f - Mathf.Exp(-12f * tickDt));
            if (left) curlSmL = sm; else curlSmR = sm;
            curl = Mathf.Lerp(sm, 0.15f, lw2);
        }
        else
        {
            if (left) curlSmL = -1f; else curlSmR = -1f;
            curl = Current == Mode.Run || Current == Mode.Walk ? 1f : 0.55f;
            curl = Mathf.Lerp(curl, 1f, lw2); // 바깥 점(바퀴 테두리)을 쥔 손은 주먹으로
        }
        curl = Mathf.Lerp(curl, 0.3f, mouth);
        float lifeCurl = left ? lifeCurlL : lifeCurlR; // 생기(Alive): 힘을 뺀 손이 천천히 조금 쥐었다 풀린다
        if (lifeCurl >= 0f) curl = lifeCurl;
        float curlOv = left ? CurlOverrideL : CurlOverrideR;
        if (curlOv >= 0f) curl = curlOv;
        if (left) Rig.CurlL = curl; else Rig.CurlR = curl;
        // 입을 가리는 왼손: 손가락·엄지 마디를 더 감아 손이 입과 뺨을 둥글게 감싼다
        if (left)
            for (int i = 0; i < cupJoints.Count; i++)
                if (cupJoints[i] != null) cupJoints[i].localRotation = cupRest[i] * Quaternion.Euler(0, 0, cupDeg[i] * mouth);
    }

    // 두 마디 팔다리를 목표 지점에 닿게 굽힌다 (코사인 법칙). pole: 팔꿈치·무릎이 향할 쪽 (월드 좌표). right: 사람의 오른쪽 (마디의 비틀림 기준)
    static void Reach(Transform upper, Transform lower, float a, float b, Vector3 target, Vector3 pole, Vector3 facing, Vector3 right)
    {
        Vector3 s = upper.position;
        Vector3 to = target - s;
        float d = Mathf.Clamp(to.magnitude, 0.05f, a + b - 0.002f);
        Vector3 u = to.normalized;
        Vector3 v = Vector3.ProjectOnPlane(pole - s, u);
        if (v.sqrMagnitude < 1e-6f) v = Vector3.ProjectOnPlane(facing, u);
        v.Normalize();
        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1f, 1f);
        Vector3 joint = s + a * (cos * u + Mathf.Sqrt(1 - cos * cos) * v);
        Aim(upper, joint - s, facing, right);
        Aim(lower, s + u * d - joint, facing, right);
    }

    // 마디의 아래쪽(-y)이 dir을 향하게 돌린다. 앞(+z)은 마디가 앞뒤로 흔들리는 면 안에서 '사람의 오른쪽'과 직각인 쪽
    // (팔이 수평으로 앞을 가리킬 때도 손바닥이 안쪽을 보고, 발끝은 정강이를 따라간다). 마디가 옆을 가리키면 몸이 보는 쪽으로 돌린다
    static void Aim(Transform joint, Vector3 dir, Vector3 facing, Vector3 right)
    {
        Vector3 down = dir.normalized;
        Vector3 c = Vector3.Cross(down, right);
        float s = c.magnitude;
        Vector3 f = Vector3.ProjectOnPlane(facing, down);
        Vector3 fwd = c + (f.sqrMagnitude > 1e-6f ? f.normalized * (1 - s) : Vector3.zero);
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(Vector3.up, down);
        if (fwd.sqrMagnitude < 1e-6f) fwd = facing;
        joint.rotation = Quaternion.LookRotation(fwd.normalized, -down);
    }
}
