using UnityEngine;

// 팔 놓기의 마지막 단계 (2026-12-04, 사용자 "모든 모델링 모션이 부자연스럽기 때문에 다듬어야 합니다. 특히 플레이어 팔 동작" — 모션 다듬기 1단계).
// 전에는 PoseRight·PoseLeft가 만든 손목 자리·팔뚝 방향을 HandRig.Place에 곧바로 넣었다. 두 가지가 어색했다:
//  1) 어깨가 없었다: 팔꿈치는 손목 뒤 0.27 m에 따라붙을 뿐이라, 손이 움직이면 팔뚝이 막대기처럼 통째로 떠다녔다.
//  2) 자세를 매 프레임 처음부터 다시 셈해 바로 썼다: 몸짓이 끊기거나 상태가 바뀌면 한 프레임에 튀었고, 멈출 때 여운이 없었다.
// 여기서 둘을 한꺼번에 다룬다 (손 자세를 만드는 쪽 코드는 그대로다):
//  - 완충(ArmSpring): 손목 자리와 손 방향을 감쇠 스프링이 따라간다. 튐이 사라지고 빠른 몸짓 끝에 아주 조금 지나쳤다 돌아온다.
//    휘두르는 동안은 더 빳빳하게(늦지 않게), 연출로 손을 바깥 세계에 붙일 때(Lock)와 두 손 내리찍기의 왼손은 완충 없이 그대로 간다.
//  - 어깨 기준 팔뚝: 화면 밖 어깨에서 위팔 0.3 m·아래팔 0.27 m 두 마디로 팔꿈치 자리를 구해(ElbowFor) 팔뚝이 그쪽에서 오게 한다.
//    손(과 든 물건)의 자리·방향은 바꾸지 않는다: 팔뚝이 돈 만큼 손목이 거꾸로 꺾인다. 손목이 사람보다 더 꺾여야 하면 팔뚝이 손을 따라간다.
public partial class PlayerHands
{
    // 시험·비교용: 끄면 예전처럼 곧바로 놓는다 (전후 장면을 같은 판에서 찍는다)
    public static bool ArmSolve = true;

    const float ShoulderShare = 0.6f;     // 팔뚝 방향에서 어깨 기준 풀이가 맡는 몫 (나머지는 자세가 정한 방향)
    const float ArmHz = 11f, ArmHzMelee = 22f; // 완충의 빠르기 (Hz). 휘두르는 동안은 손이 늦지 않게 두 배
    const float ArmDamping = 0.8f;        // 1 = 지나침 없음. 0.8이면 빠른 몸짓 끝에 1.5%쯤 지나쳤다 돌아온다
    const float ArmSnapDt = 0.2f;         // 이보다 긴 한 걸음(편집기 미리보기, 긴 멈춤)은 곧바로 놓는다

    // 손목 자리와 손 방향의 감쇠 스프링. 암시적 적분이라 프레임 시간이 길어도 터지지 않는다
    struct ArmSpring
    {
        public bool Valid;
        Vector3 pos, vel, spin; // spin: 각속도 (rad/s, 축 * 빠르기)
        Quaternion rot;

        public void Step(ref Vector3 wrist, ref Quaternion hand, float dt, float hz, float raw)
        {
            if (!Valid || dt > ArmSnapDt || raw >= 1f)
            {
                pos = wrist; rot = hand; vel = spin = Vector3.zero;
                Valid = true;
                return;
            }
            float w = 2f * Mathf.PI * hz;
            float div = 1f + 2f * ArmDamping * w * dt + w * w * dt * dt;
            vel = (vel + dt * w * w * (wrist - pos)) / div;
            pos += vel * dt;
            // 방향: 지금 방향에서 목표까지의 돌림을 벡터(축 * 각)로 바꿔 같은 식으로
            var d = hand * Quaternion.Inverse(rot);
            if (d.w < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
            d.ToAngleAxis(out float angle, out var axis);
            var err = angle > 0.001f && !float.IsNaN(axis.x) ? axis * (angle * Mathf.Deg2Rad) : Vector3.zero;
            spin = (spin + dt * w * w * err) / div;
            float turn = spin.magnitude * dt;
            if (turn > 1e-6f) rot = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, spin.normalized) * rot;
            if (raw > 0f)
            {
                pos = Vector3.Lerp(pos, wrist, raw);
                rot = Quaternion.Slerp(rot, hand, raw);
            }
            wrist = pos;
            hand = rot;
        }
    }

    ArmSpring springR, springL;

    // 팔 하나를 놓는다. wrist·forearm·bend는 PoseRight·PoseLeft가 만든 값 (손 방향 = forearm * bend).
    // raw: 0 = 완충을 다 쓴다, 1 = 완충 없이 그대로 (연출로 붙인 손, 방망이 손잡이를 쥔 왼손)
    void PlaceArm(HandRig rig, ref ArmSpring spring, Vector3 wrist, Quaternion forearm, Quaternion bend, float dt, float raw)
    {
        if (!ArmSolve)
        {
            spring.Valid = false;
            rig.Place(wrist, forearm, bend);
            return;
        }
        var hand = forearm * bend;
        spring.Step(ref wrist, ref hand, dt, Mathf.Lerp(ArmHz, ArmHzMelee, meleeEnv), Mathf.Clamp01(raw));
        var authored = hand * Quaternion.Inverse(bend); // 자세가 정한 팔뚝 방향 (완충을 거친 손 기준)

        // 어깨에서 두 마디로 온 팔꿈치 (팔꿈치는 바깥 아래를 향한다)
        var shoulder = new Vector3(rig.Side * ShoulderLocal.x, ShoulderLocal.y, ShoulderLocal.z);
        var elbow = ElbowFor(shoulder, wrist, shoulder + new Vector3(rig.Side * 0.35f, -0.6f, 0.1f));
        var along = wrist - elbow;
        var fore = authored;
        if (along.sqrMagnitude > 1e-6f)
            fore = Quaternion.Slerp(authored, Quaternion.LookRotation(along, hand * Vector3.up), ShoulderShare);
        // 손은 그대로: 팔뚝이 돈 만큼 손목이 꺾인다. 사람보다 더 꺾여야 하면 팔뚝 쪽이 손을 따라간다
        var newBend = Quaternion.Inverse(fore) * hand;
        float a = Quaternion.Angle(Quaternion.identity, newBend);
        if (a > MaxWristBend)
        {
            newBend = Quaternion.Slerp(Quaternion.identity, newBend, MaxWristBend / a);
            fore = hand * Quaternion.Inverse(newBend);
        }
        rig.Place(wrist, fore, newBend);
    }
}
