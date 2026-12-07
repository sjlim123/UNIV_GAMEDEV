using UnityEngine;

// 달리는 팔·점프하는 손 (2026-12-06 모션 다듬기 7, 사용자 "지금 뛰는거 방공호 나갈때 처럼", "점프하면 몸이 들렸다 내려오는 식으로 좀더 모션 강화").
// PlayerController.RunJumpMotion을 끄면 예전 (전후 비교용).
// 달리기: 빈손은 방공호 출발 연출(ShelterDeparture.RunHand)과 같은 어깨 진자로 젓는다 — 위팔이 어깨에서 앞 62°·뒤 40°로 흔들리고 팔꿈치는 앞 103°·뒤 75°로 굽으며,
//   주먹을 쥐고(앞으로 올 때 조금 더), 앞으로 올 때 손이 몸 가운데로 9 cm 모인다. 오른발을 디딜 때(짝수 발소리) 오른팔이 뒤 끝이고 왼팔이 앞 끝.
//   손은 아래팔과 나란히 놓여 손목이 꺾이지 않는다. 물건을 든 오른손·손전등을 든 왼손은 예전처럼 작게 젓는다.
//   휘두르기(meleeEnv)·바꿔 들기(lower, 왼손 swap)·붕대 감기·쓰기 거들기·두 손 내리찍기 동안은 그 몸짓이 팔을 맡는다.
// 점프: 몸이 먼저 떠오르니 오를 때 손이 처지고(최대 3.5 cm), 꼭대기에서 제자리, 내려올 때 떠오른다 (PlayerController.AirVelocity).
//   뛰는 순간과 착지에는 착지 스프링(LandDip)을 따라 머리보다 더 내려앉고 앞으로 숙여진다 (예전에는 5 mm만 따라가 보이지 않았다)
public partial class PlayerHands
{
    const float RunSwingF = 62f, RunSwingB = -40f, RunElbowF = 103f, RunElbowB = 75f, RunIn = 0.09f; // ShelterDeparture와 같은 값
    const float AirHandGain = 0.008f, AirHandMax = 0.035f, AirHandHz = 5f; // 공중 빠르기 1 m/s당 손이 처지는(뜨는) 거리, 그 최대, 따라가는 빠르기 (임계 감쇠)
    const float LandHandDrop = 0.2f, LandHandTilt = 15f; // 착지 스프링 1당 손이 머리보다 더 내려앉는 거리(m)·앞으로 숙는 각(도). 예전 0.05 m·0°
    readonly float[] runFist = new float[HandRig.PoseLength];
    float airHand, airHandVel;

    // 이 팔이 앞뒤 어디쯤인가: 0 뒤 끝 ~ 1 앞 끝 (pump와 같은 박자. 왼팔은 반대)
    float RunSwingK(int side) => 0.5f - 0.5f * Mathf.Cos(bobPhase) * side;

    // 오른팔을 어깨 진자로 젓는 정도: 빈손으로 달릴 때. 휘두르는 동안·바꿔 들며 손을 내린 동안은 줄인다
    float RunArmRight() => PlayerController.RunJumpMotion && heldSpec == null ? run * (1f - meleeEnv) * (1f - Ease(lower)) : 0f;

    // 왼팔(손전등을 넣어 둔 빈손): swap 꺼내거나 넣으며 내린 정도, wrap 붕대 감는 자세로 든 정도
    float RunArmLeft(float swap, float wrap) =>
        PlayerController.RunJumpMotion ? run * (1f - meleeEnv) * (1f - swap) * (1f - Ease(wrap)) * (1f - Mathf.Max(SmashGrip(), UseGrip())) : 0f;

    // 달리는 팔 한쪽 (화면 좌표: 손목 자리, 손 방향 +z 손가락·+y 엄지). ShelterDeparture.RunHand와 같은 식
    static void RunArm(float k, int side, out Vector3 wrist, out Quaternion hand)
    {
        float th = Mathf.Lerp(RunSwingB, RunSwingF, k) * Mathf.Deg2Rad, ph = Mathf.Lerp(RunElbowB, RunElbowF, k) * Mathf.Deg2Rad;
        var sh = new Vector3(ShoulderLocal.x * side, ShoulderLocal.y, ShoulderLocal.z);
        wrist = sh + 0.30f * new Vector3(0f, -Mathf.Cos(th), Mathf.Sin(th)) + HandRig.ForearmLength * new Vector3(0f, -Mathf.Cos(th + ph), Mathf.Sin(th + ph));
        wrist.x -= side * RunIn * k * k;
        var el = ElbowFor(sh, wrist, sh + new Vector3(0.35f * side, -0.6f, 0.1f));
        var fa = (wrist - el).normalized;
        var n0 = Vector3.ProjectOnPlane(sh - el, fa).normalized;
        hand = Quaternion.LookRotation(fa, n0);
    }

    // 자세(손목 자리, 팔뚝 방향 rot, 손목 꺾임 bend)를 달리는 팔로 w만큼 섞는다. 팔뚝은 어깨에서 굽힌 팔꿈치 쪽에서 온다 (LockRight·BlendLeftLock과 같은 식)
    void BlendRunArm(int side, float w, ref Vector3 wrist, ref Quaternion rot, ref Quaternion bend)
    {
        if (w <= 0f) return;
        RunArm(RunSwingK(side), side, out var rw, out var rh);
        var sh = new Vector3(ShoulderLocal.x * side, ShoulderLocal.y, ShoulderLocal.z);
        var elbow = ElbowFor(sh, rw, sh + new Vector3(0.35f * side, -0.6f, 0.1f));
        var fore = Quaternion.LookRotation(rw - elbow, rh * Vector3.up);
        var bendRot = Quaternion.Inverse(fore) * rh;
        wrist = Vector3.Lerp(wrist, rw, w);
        rot = Quaternion.Slerp(rot, fore, w);
        bend = Quaternion.Slerp(bend, bendRot, w);
    }

    // 달리는 주먹: 앞으로 올 때 조금 더 쥔다 (ShelterDeparture와 같은 값)
    void RunFist(float[] pose, float w, int side)
    {
        if (w <= 0f) return;
        HandRig.Blend(HandRig.Relaxed, HandRig.Fist, 0.55f + 0.15f * RunSwingK(side), runFist);
        HandRig.Blend(pose, runFist, w, pose);
    }

    // 점프하는 손 (손 전체, 화면 좌표): 공중 빠르기를 따라 처지고 뜨며, 착지 스프링을 따라 내려앉고 숙는다
    void JumpHands(float dt, out Vector3 pos, out float tilt)
    {
        pos = Vector3.zero;
        tilt = 0f;
        if (!PlayerController.RunJumpMotion)
        {
            airHand = airHandVel = 0f;
            return;
        }
        float want = Mathf.Clamp(-pc.AirVelocity * AirHandGain, -AirHandMax, AirHandMax);
        float w = 2f * Mathf.PI * AirHandHz;
        airHandVel = (airHandVel + dt * w * w * (want - airHand)) / (1f + 2f * w * dt + w * w * dt * dt); // 임계 감쇠, 암시적 적분 (프레임이 길어도 터지지 않는다)
        airHand += airHandVel * dt;
        pos = new Vector3(0f, airHand + pc.LandDip * LandHandDrop, 0f);
        tilt = -pc.LandDip * LandHandTilt;
    }
}
