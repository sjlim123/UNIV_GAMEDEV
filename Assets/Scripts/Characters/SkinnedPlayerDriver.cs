using System.Collections.Generic;
using UnityEngine;

// 플레이어 모델 몸(CharacterModels.Player.cs)의 뼈를 게임 관절에서 매 프레임 따라 움직인다 (CutsceneActor가 관절을 돌린 뒤, LateUpdate).
// 관절의 쉬는 회전은 '팔다리가 -y로 곧게 내려가고 +z가 앞'이고 모델은 T자세라, 팔다리 뼈는 겨누기 짝(관절 회전 × 바인드 차이)으로 놓는다:
//   바인드 때 그 관절이 뼈 방향을 겨눴다면 가졌을 회전(-y = 뼈 방향, +z = 앞 또는 엄지 쪽)과 뼈의 바인드 회전 사이의 차이를 기억한다.
// 몸통: 척추 첫 마디가 몸통 관절 회전을 다 받고 위 마디(가슴·어깨)는 따라간다 (어깨 관절 자리가 모델 어깨와 꼭 맞게).
// 목 40% + 머리 60%, 발은 땅과 나란히(사람 방향), 손가락은 살짝 굽혀 둔다. 팔을 늘이면(LockHand가 멀 때) 아래팔·손 뼈 자리도 늘인다.
// 2026-12-07 도입 컷씬 달리기 (사용자 "손가락도 딱딱하고 뛰는 폼이 마치 레고"): CharacterRig의 새 값으로만 켠다 — 기본값이면 예전과 똑같다
// (이 드라이버는 적·메뉴 좀비·엔딩 좀비 몸도 쓴다: 그 몸들은 새 값을 건드리지 않는다).
//   FootPitch·Toe: 발을 뒤꿈치→발끝으로 굴리고 발가락을 젖힌다. TwistSplit: 몸통 비틀림(위 축 돌림만)을 척추·가슴·윗가슴에 3:3:4로 나눈다.
//   Clav: 쇄골이 팔 젓기를 따라 앞뒤로(±6°), 앞에서 조금 들린다. FingerStyle: 검지→새끼로 갈수록 더 굽고 살짝 부채꼴로 벌어진다.
public class SkinnedPlayerDriver : MonoBehaviour
{
    static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
    static readonly string[] Segs = { "Proximal", "Intermediate", "Distal" };
    static readonly string[] Next = { "Intermediate", "Distal", "DistalEnd" };
    static readonly float[] Curl = { 50f, 64f, 40f }; // 느슨한 주먹 (달리기·바퀴 쥐기). 문을 미는 순간은 짧아 그대로 둔다
    // FingerStyle 1일 때 손가락마다 굽힘 배율 (HandRig.Relaxed처럼 새끼 쪽이 더 굽는다)과 뿌리 마디 벌림 (도, +면 엄지 쪽으로). 주먹에 가까울수록 벌림은 0으로
    static readonly float[] StyleMul = { 1f, 0.88f, 1f, 1.12f, 1.25f };
    static readonly float[] StyleSpread = { 0f, 3f, 0f, -3f, -6f };
    const float ClavSwingDeg = 6f, ClavLiftDeg = 2.5f;
    // 편 손 (CharacterRig.FingerOpen): 손가락마다(엄지·검지·중지·약지·새끼) 뿌리·가운데·끝 마디에 더하는 굽힘 (도), 엄지 뿌리를 손바닥 쪽으로 모으는 각 (도)
    static readonly float[] OpenAdd = { 6f, 8f, 4f, 4f, 6f, 3f, 6f, 8f, 4f, 9f, 11f, 6f, 13f, 15f, 8f };
    const float OpenThumbIn = -16f; // (12-11 검수 뒤: 모으기 무게 wg가 1이라 예전 −20 × 0.75쯤과 같게)
    // 편 손: 뿌리 마디를 가운데 손가락 쪽으로 더 모은다 (도, +면 엄지 쪽. T자세에서 남은 부채꼴 벌림을 줄인다).
    // 12-11 검수: {0,-2,0,2,4}로는 가까이서 손가락이 부채처럼 벌어져 손을 흔드는 것처럼 보였다
    static readonly float[] OpenGather = { 0f, -5f, 0f, 5f, 9f };

    class Pair { public Transform Bone, Joint; public Quaternion Offset; }

    // 숨 (0 = 예전 그대로, 1 = 다 들이쉼, 최대 2). CutsceneActor.Alive(소지품 창의 내 모습)가 준다: 1이면 윗가슴이 1.5° 뒤로 펴지고 두 어깨(쇄골)가 3° 올라간다.
    // 팔 뼈는 관절 회전만 받으니 어깨가 올라간 만큼 팔이 통째로 따라 올라간다 (2026-12-06 사용자 "살짝 몸이 숨쉬는 것까지")
    public float Breath;
    const float BreathChestDeg = 1.5f, BreathShoulderDeg = 3f;
    Transform chestB, upChestB;
    readonly Transform[] shoulderB = new Transform[2];
    Quaternion chestRest, upChestRest;
    readonly Quaternion[] shoulderRest = new Quaternion[2];
    bool upperApplied; // 윗몸 뼈(가슴·윗가슴·쇄골)를 바인드에서 바꿔 둔 상태 (값이 모두 0으로 돌아오면 한 번 되돌린다)

    CharacterRig rig;
    Transform model, hips;
    Transform hipsB, spineB, neckB, headB;
    Quaternion hipsRest, spineRest, neckRest, headRest; // 모델 기준 바인드 회전
    readonly List<Pair> limbs = new List<Pair>();
    readonly List<Transform> feet = new List<Transform>();
    readonly List<Quaternion> feetRest = new List<Quaternion>();
    readonly Transform[] toeB = new Transform[2];
    readonly Quaternion[] toeRest = new Quaternion[2];
    readonly Vector3[] toeAxis = new Vector3[2];     // 발가락 굽힘 축 (뼈 기준: 바인드 때 사람의 오른쪽)
    readonly List<Transform> fingerB = new List<Transform>();
    readonly List<Quaternion> fingerBind = new List<Quaternion>();  // 손가락을 모은(T자세의 벌림을 뺀) 쉬는 회전
    readonly List<Vector3> fingerAxis = new List<Vector3>();
    readonly List<Vector3> fingerSpreadAxis = new List<Vector3>(); // 벌림 축 (뼈 기준: 손바닥 법선. 부호는 +면 엄지 쪽)
    readonly List<float> fingerDeg = new List<float>();
    readonly List<int> fingerSide = new List<int>();   // 0 왼손, 1 오른손 (CharacterRig.CurlL/CurlR)
    readonly List<int> fingerIndex = new List<int>();  // 0 엄지 ~ 4 새끼
    readonly List<int> fingerSeg = new List<int>();    // 0 뿌리 마디 ~ 2 끝 마디
    Transform[] loArm = new Transform[2], hand = new Transform[2];
    Transform[] foreJ = new Transform[2], handJ = new Transform[2];
    Vector3[] loArmPos = new Vector3[2], handPos = new Vector3[2];
    float upperLen, foreLen;

    public void Init(CharacterRig r, Transform hipsJoint, Dictionary<string, Transform> bones)
    {
        rig = r;
        model = r.Model;
        hips = hipsJoint;
        upperLen = r.UpperArmLen; foreLen = r.ForearmLen;
        foreJ[0] = r.ForeL; foreJ[1] = r.ForeR; handJ[0] = r.HandL; handJ[1] = r.HandR;
        var inv = Quaternion.Inverse(model.rotation);
        hipsB = bones["Hips"]; spineB = bones["Spine"]; neckB = bones["Neck"]; headB = bones["Head"];
        hipsRest = inv * hipsB.rotation; spineRest = inv * spineB.rotation; neckRest = inv * neckB.rotation; headRest = inv * headB.rotation;
        // 숨쉬기·비틀림 나누기에 쓰는 가슴·윗가슴·쇄골 (없는 모델이면 숨은 관절 쪽만)
        if (bones.TryGetValue("Chest", out chestB)) chestRest = chestB.localRotation;
        if (bones.TryGetValue("UpperChest", out upChestB)) upChestRest = upChestB.localRotation;
        if (bones.TryGetValue("Left_Shoulder", out shoulderB[0])) shoulderRest[0] = shoulderB[0].localRotation;
        if (bones.TryGetValue("Right_Shoulder", out shoulderB[1])) shoulderRest[1] = shoulderB[1].localRotation;
        Vector3 fwd = model.forward;
        for (int i = 0; i < 2; i++)
        {
            string p = i == 0 ? "Left_" : "Right_";
            Transform B(string n) => bones[p + n];
            var joints = i == 0 ? new[] { r.ArmL, r.ForeL, r.HandL, r.LegL, r.ShinL } : new[] { r.ArmR, r.ForeR, r.HandR, r.LegR, r.ShinR };
            // 엄지 쪽: 손가락 뿌리 줄(새끼 → 검지)
            Vector3 fingers = (B("MiddleProximal").position - B("Hand").position).normalized;
            Vector3 thumbSide = bones.ContainsKey(p + "IndexProximal") && bones.ContainsKey(p + "PinkyProximal")
                ? Vector3.ProjectOnPlane(B("IndexProximal").position - B("PinkyProximal").position, fingers).normalized : fwd;
            Add(B("UpperArm"), joints[0], B("LowerArm").position - B("UpperArm").position, fwd);
            // 아래팔은 손과 같은 엄지 쪽 기준 (CutsceneActor 손 규칙: 손 회전이 0이면 엄지가 아래팔의 +z). 앞쪽 기준이면 손목에서 90° 비틀린다 (검토 11-24)
            Add(B("LowerArm"), joints[1], B("Hand").position - B("LowerArm").position, thumbSide);
            Add(B("Hand"), joints[2], fingers, thumbSide);
            Add(B("UpperLeg"), joints[3], B("LowerLeg").position - B("UpperLeg").position, fwd);
            Add(B("LowerLeg"), joints[4], B("Foot").position - B("LowerLeg").position, fwd);
            feet.Add(B("Foot")); feetRest.Add(inv * B("Foot").rotation);
            // 발가락 (이름이 모델마다 다를 수 있다: 없으면 발가락은 굽히지 않는다)
            if (bones.TryGetValue(p + "Toes", out var toe) || bones.TryGetValue(p + "ToeBase", out toe) || bones.TryGetValue(p + "Toe", out toe))
            {
                toeB[i] = toe; toeRest[i] = toe.localRotation; toeAxis[i] = toe.InverseTransformDirection(model.right);
            }
            loArm[i] = B("LowerArm"); hand[i] = B("Hand");
            loArmPos[i] = loArm[i].localPosition; handPos[i] = hand[i].localPosition;
            // 손가락: 손바닥 쪽으로 굽는 축 (손가락 방향 × 손바닥). 손바닥 = 왼손 엄지쪽×손가락, 오른손 손가락×엄지쪽
            Vector3 palm = (i == 0 ? Vector3.Cross(thumbSide, fingers) : Vector3.Cross(fingers, thumbSide)).normalized;
            // 벌림: 손바닥 법선을 축으로 +면 엄지 쪽으로 가게 부호를 맞춘다 (손가락 끝은 축 × 손가락 방향으로 움직인다)
            float spreadSign = Vector3.Dot(Vector3.Cross(palm, fingers), thumbSide) >= 0f ? 1f : -1f;
            for (int fi = 0; fi < Fingers.Length; fi++)
            {
                string f = Fingers[fi];
                for (int k = 0; k < 3; k++)
                {
                    if (!bones.TryGetValue(p + f + Segs[k], out var fb)) continue;
                    var local = fb.localRotation;
                    // T자세 손가락은 부채처럼 벌어져 있다: 뿌리 마디를 손바닥 축으로 돌려 가운데 손가락과 나란히 모은다 (엄지는 그대로)
                    if (k == 0 && f != "Thumb" && f != "Middle" && bones.TryGetValue(p + f + Next[0], out var nb0))
                    {
                        var d0 = Vector3.ProjectOnPlane(nb0.position - fb.position, palm);
                        var q = Quaternion.FromToRotation(d0, Vector3.ProjectOnPlane(fingers, palm));
                        q = Quaternion.Slerp(Quaternion.identity, q, 0.85f);
                        local = Quaternion.Inverse(fb.parent.rotation) * q * fb.rotation;
                    }
                    // 굽힘 축: 이 마디 방향 × 손바닥 (마디마다 자기 방향 기준이라 엄지도 손바닥 쪽으로 접힌다)
                    Vector3 dir = bones.TryGetValue(p + f + Next[k], out var nb) ? (nb.position - fb.position).normalized : fingers;
                    var axisW = Vector3.Cross(dir, palm);
                    if (axisW.sqrMagnitude < 1e-6f) axisW = Vector3.Cross(fingers, palm);
                    fingerB.Add(fb); fingerBind.Add(local);
                    fingerAxis.Add(fb.InverseTransformDirection(axisW.normalized));
                    fingerSpreadAxis.Add(fb.InverseTransformDirection(palm * spreadSign));
                    fingerDeg.Add(Curl[k] * (f == "Thumb" ? 0.55f : 1f));
                    fingerSide.Add(i);
                    fingerIndex.Add(fi);
                    fingerSeg.Add(k);
                }
            }
        }
    }

    // 바인드 때 관절이 dir(뼈 방향)을 겨누고 +z가 zHint 쪽이었다면 가졌을 회전 → 뼈 바인드 회전과의 차이
    void Add(Transform bone, Transform joint, Vector3 dir, Vector3 zHint)
    {
        var down = dir.normalized;
        var z = Vector3.ProjectOnPlane(zHint, down);
        if (z.sqrMagnitude < 1e-6f) z = Vector3.ProjectOnPlane(model.forward, down);
        var frame = Quaternion.LookRotation(z.normalized, -down);
        limbs.Add(new Pair { Bone = bone, Joint = joint, Offset = Quaternion.Inverse(frame) * bone.rotation });
    }

    void LateUpdate()
    {
        if (rig == null || rig.Body == null || model == null) return;
        var M = model.rotation;
        hipsB.position = hips.position;
        hipsB.rotation = M * hipsRest;
        // 몸통 관절 회전을 척추 첫 마디에 (자식인 가슴·어깨·목은 바인드 자리대로 따라간다)
        var bodyRel = Quaternion.Inverse(M) * rig.Body.rotation;
        // 비틀림 나누기 (TwistSplit > 0): 몸통 회전에서 위 축 돌림(비틀림)만 떼어 척추 30%·가슴 30%·윗가슴 40%로 나눈다.
        // 숙임·옆기울기는 그대로 척추 첫 마디가 받는다 (어깨 자리가 크게 바뀌지 않게: 위 축 돌림은 어깨를 0.5 cm 안에서만 옮긴다)
        float split = Mathf.Clamp01(rig.TwistSplit);
        float twistDeg = 0f;
        var swing = bodyRel;
        if (split > 0f)
        {
            var axis = new Vector3(bodyRel.x, bodyRel.y, bodyRel.z);
            var proj = Vector3.Project(axis, Vector3.up);
            var twist = new Quaternion(proj.x, proj.y, proj.z, bodyRel.w);
            float n = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            if (n > 1e-5f)
            {
                twist = new Quaternion(twist.x / n, twist.y / n, twist.z / n, twist.w / n);
                twist.ToAngleAxis(out float ang, out var ax);
                if (ang > 180f) ang -= 360f;
                twistDeg = ang * Mathf.Sign(Vector3.Dot(ax, Vector3.up));
                swing = bodyRel * Quaternion.Inverse(twist);
            }
        }
        float spineFrac = Mathf.Lerp(1f, 0.3f, split), chestFrac = 0.3f * split, upFrac = 0.4f * split;
        spineB.rotation = M * swing * Quaternion.AngleAxis(twistDeg * spineFrac, Vector3.up) * spineRest;
        // 윗몸 뼈: 바인드로 되돌린 뒤 비틀림 몫 → 숨 → 쇄골 흔들림 순서로 (팔 뼈를 놓기 전에: 팔이 옮겨 간 어깨에서 시작한다)
        float br = Mathf.Clamp(Breath, 0f, 2f); // 1을 넘으면 그만큼 크게 (소지품 창 배우는 생기 배율 1.5배: CutsceneActor.IdleMotion)
        float clavL = Mathf.Clamp(rig.ClavL, -1f, 1f), clavR = Mathf.Clamp(rig.ClavR, -1f, 1f);
        bool upperNow = br > 0f || split > 0f || clavL != 0f || clavR != 0f;
        if (upperNow || upperApplied)
        {
            var upW = M * swing * Vector3.up; // 몸통이 숙고 기운 뒤의 위 축
            if (chestB != null)
            {
                chestB.localRotation = chestRest;
                if (chestFrac > 0f) chestB.rotation = Quaternion.AngleAxis(twistDeg * chestFrac, upW) * chestB.rotation;
            }
            if (upChestB != null)
            {
                upChestB.localRotation = upChestRest;
                if (upFrac > 0f) upChestB.rotation = Quaternion.AngleAxis(twistDeg * upFrac, upW) * upChestB.rotation;
                if (br > 0f) upChestB.rotation = Quaternion.AngleAxis(-BreathChestDeg * br, model.right) * upChestB.rotation;
            }
            for (int i = 0; i < 2; i++)
            {
                if (shoulderB[i] == null) continue;
                shoulderB[i].localRotation = shoulderRest[i];
                float side = i == 0 ? -1f : 1f; // 왼쪽 쇄골은 -x로 뻗는다
                float clav = i == 0 ? clavL : clavR;
                // 숨·앞으로 올 때의 들림: 앞 축 둘레로 바깥 끝을 올린다. 앞뒤 흔들림: 위 축 둘레로 바깥 끝을 앞(+)으로
                float lift = BreathShoulderDeg * br + ClavLiftDeg * Mathf.Max(0f, clav);
                if (lift != 0f) shoulderB[i].rotation = Quaternion.AngleAxis(side * lift, model.forward) * shoulderB[i].rotation;
                if (clav != 0f) shoulderB[i].rotation = Quaternion.AngleAxis(-side * ClavSwingDeg * clav, upW) * shoulderB[i].rotation;
            }
            upperApplied = upperNow;
        }
        // 목·머리: 윗몸 뼈를 다 놓은 뒤 (먼저 놓으면 부모인 윗가슴이 이번 프레임에 돈 만큼 고개가 따라 돈다)
        var hl = rig.Head.localRotation;
        neckB.rotation = M * bodyRel * Quaternion.Slerp(Quaternion.identity, hl, 0.4f) * neckRest;
        headB.rotation = M * bodyRel * hl * headRest;
        // 팔 늘이기: 관절 사이 거리대로
        for (int i = 0; i < 2; i++)
        {
            float su = foreJ[i] != null ? foreJ[i].localPosition.magnitude / Mathf.Max(1e-4f, upperLen) : 1f;
            float sf = handJ[i] != null ? handJ[i].localPosition.magnitude / Mathf.Max(1e-4f, foreLen) : 1f;
            loArm[i].localPosition = loArmPos[i] * su;
            hand[i].localPosition = handPos[i] * sf;
        }
        foreach (var l in limbs)
            if (l.Joint != null) l.Bone.rotation = l.Joint.rotation * l.Offset;
        // 발: 땅과 나란히 (사람이 보는 쪽). FootPitch가 있으면 사람의 오른쪽 축으로 기울인다 (+ 발끝 들림).
        // 골반을 돌린 몸(PelvisYaw, 12-11 전력 질주)은 모델 루트가 돌아 있다: 발은 그 돌림을 되돌려 달리는 쪽을 본다 (0이면 예전 그대로)
        var MF = rig.PelvisYaw != 0f ? Quaternion.AngleAxis(-rig.PelvisYaw, model.up) * M : M;
        var footRight = MF * Vector3.right;
        for (int i = 0; i < feet.Count; i++)
        {
            float pitch = i == 0 ? rig.FootPitchL : rig.FootPitchR;
            feet[i].rotation = pitch != 0f ? Quaternion.AngleAxis(-pitch, footRight) * MF * feetRest[i] : MF * feetRest[i];
            if (i < 2 && toeB[i] != null)
            {
                float toe = i == 0 ? rig.ToeL : rig.ToeR;
                toeB[i].localRotation = toe != 0f ? toeRest[i] * Quaternion.AngleAxis(-toe, toeAxis[i]) : toeRest[i];
            }
        }
        float style = Mathf.Clamp01(rig.FingerStyle), open = Mathf.Clamp01(rig.FingerOpen);
        for (int i = 0; i < fingerB.Count; i++)
        {
            float curl = fingerSide[i] == 0 ? rig.CurlL : rig.CurlR;
            if (style <= 0f)
            {
                fingerB[i].localRotation = fingerBind[i] * Quaternion.AngleAxis(fingerDeg[i] * curl, fingerAxis[i]);
                continue;
            }
            int fi = fingerIndex[i];
            float deg = fingerDeg[i] * curl * Mathf.Lerp(1f, StyleMul[fi], style);
            float spread = fingerSeg[i] == 0 ? StyleSpread[fi] * style * (1f - Mathf.Clamp01(curl)) : 0f;
            if (open > 0f)
            {
                // 편 손 (FingerOpen, 12-11 전력 질주): 굽힘이 작을수록(편 손일수록) 마디마다 더하는 굽힘(검지 → 새끼로 커진다)과 덜 벌림. 엄지는 손바닥 쪽으로 조금 모은다
                // 모으기·엄지는 살짝 오므린 손(굽힘 0.3까지)에도 다 들어가고 주먹에 가까워지면(0.7) 빠진다
                float w = open * (1f - Mathf.Clamp01(curl * 2f));
                float wg = open * (1f - Mathf.Clamp01((curl - 0.3f) * 2.5f));
                deg += w * OpenAdd[fi * 3 + fingerSeg[i]];
                spread = spread * (1f - open) + (fingerSeg[i] == 0 ? wg * OpenGather[fi] : 0f);
                if (fi == 0 && fingerSeg[i] == 0) spread += wg * OpenThumbIn;
            }
            fingerB[i].localRotation = fingerBind[i] * Quaternion.AngleAxis(spread, fingerSpreadAxis[i]) * Quaternion.AngleAxis(deg, fingerAxis[i]);
        }
    }
}
