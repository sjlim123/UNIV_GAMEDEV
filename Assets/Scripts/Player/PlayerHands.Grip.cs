using UnityEngine;

// 실제로 움켜쥐기 (2026-12-05, 사용자 "실제로 움켜쥐는 건 안 되나요? 지금은 띄워 놓고 잡는 모양새만 잡는 느낌").
//  - 손바닥 붙이기(SeatOnPalm): 전에는 물건을 손 기준 고정 자리(손잡이 반지름·바닥 가장자리 어림)에 놓아 실제 겉면이 손바닥에서 뜨거나 파고들었다.
//    이제 미리 구운 겉면 점(GripSurfaceData) 가운데 손바닥 넓이 안에 드는 점 중 손바닥에 가장 가까운 것이 손바닥 면에 닿게 물건을 손바닥 쪽으로 옮긴다 (최대 4 cm).
//  - 손가락은 같은 겉면 점에 닿을 때까지 감긴다 (HandRig.Surface, ComputeGrip).
//  - 팔 자세 두 가지 (아이콘 풍화 세션 사진: 매다는 10종이 모두 팔을 앞으로 뻗어 들어 잘린 소매 끝이 보이고 팔뚝이 물건을 가렸다):
//      HangLow — 손잡이를 쥐고 오른쪽 아래 옆에 늘어뜨려 든다. 팔꿈치는 화면 밖 아래, 물건은 손 아래로 매달려 윗부분이 보인다 (가방·연료통·바퀴)
//      Cradle  — 가슴 앞에서 손바닥을 위로 받쳐 안듯이 든다. 팔뚝은 화면 아래를 가로질러 오른쪽 아래로 빠진다 (외투·방어구·천 감개)
//    수치는 플레이 중에 바꿔 보며 맞출 수 있게 밖에 둔다 (아이템마다의 Offset·Euler는 HeldItems가 더한다)
public partial class PlayerHands
{
    // (12-05 2판, 아이콘 세션 사진 '예전 Hook과 거의 같다'): 손을 화면 오른쪽 아래 가장자리로 내리고 팔뚝은 아래에서 거의 곧게 올라와, 주먹이 손잡이를 위에서 덮어 쥐고 물건은 손 아래로 매달린다 (소매는 거의 안 보인다)
    public static Vector3 HangWrist = new Vector3(0.26f, -0.22f, 0.37f), HangGrip = new Vector3(-1f, 0f, 0.1f), HangForearm = new Vector3(-0.08f, 0.9f, 0.42f);
    public static Vector3 CradleWrist = new Vector3(0.06f, -0.24f, 0.36f), CradleFingers = new Vector3(-0.8f, 0.12f, 0.55f);

    static Quaternion CradleRot()
    {
        var z = CradleFingers.normalized;
        var x = Vector3.ProjectOnPlane(Vector3.down, z).normalized; // 오른손 손바닥(-x)이 위를 본다
        return Quaternion.LookRotation(z, Vector3.Cross(z, x));
    }

    // 시험·비교용: 끄면 예전처럼 고정 자리에 둔다
    public static bool PalmSeat = true;
    const float SeatMax = 0.04f, SeatGap = 0.002f;

    // Attach 다음, ComputeGrip 앞: 물건의 실제 겉면이 손바닥에 닿게 손바닥 쪽으로 옮긴다
    static void SeatOnPalm(HandRig rig, Transform model, HeldSpec spec, string id)
    {
        if (!PalmSeat || model == null || spec == null) return;
        if (spec.Grip == GripKind.Hook) return; // 매다는 손잡이는 주먹 안에 이미 맞춰 있다: 몸통 겉면을 손바닥에 붙이면 손잡이가 손가락에서 2~3 cm 빠졌다 (12-05 잰 값)
        var g = HandRig.SurfaceOf(id);
        if (g == null) return;
        float side = rig.Side;
        var n = new Vector3(-side, 0f, 0f);              // 손바닥이 보는 쪽 (손 좌표)
        float palm = 0.012f + rig.PalmGap;               // 손바닥 면의 자리 (n 쪽 거리)
        float best = float.MaxValue;
        var rot = model.localRotation;
        float s = model.localScale.x;
        var pos = model.localPosition;
        foreach (var p in g.Points)
        {
            var w = pos + rot * (p * s);                 // 손 좌표
            if (w.z < 0.0f || w.z > 0.095f || w.y < -0.04f || w.y > 0.035f) continue; // 손바닥 넓이 (손목에서 손가락 뿌리까지, 새끼 쪽~엄지 쪽)
            float d = Vector3.Dot(w, n) - palm;
            if (d < -0.03f) continue;                    // 손등 쪽 너머(손 반대편)에 있는 점은 셈하지 않는다
            if (d < best) best = d;
        }
        if (best == float.MaxValue) return;
        float move = Mathf.Clamp(best - SeatGap, -SeatMax, SeatMax);
        model.localPosition = pos - n * move;
    }

    // ---------- 손 자리 보정 (2026-12-10 손 뚫림 재설계) ----------
    // 아이템마다 물건이 손 안에 놓이는 자리(HeldSpec.GripShift·GripTwist)와 매단 물건의 손 경첩(HeldSpec.HangHinge)을 더한다. 손가락 감기(HandRig)와 Squeeze는 그대로.
    // 끄면(false, 메뉴 Tools/핵폭발 생존/손 자리 보정 켜기·끄기) NudgeGrip·HingeRot·Attach Hook이 모두 0.8.0 식 그대로다
    public static bool PlacementFix = true;

    // Hook(과 Power) 손잡이가 놓이는 손 좌표 자리 (Attach의 식 그대로)
    static Vector3 HookAt(HandRig rig, HeldSpec s)
    {
        float r = s.Radius * s.Scale;
        return new Vector3(-rig.Side * (0.012f + rig.PalmGap + r - 0.004f * Mathf.Clamp01(s.Squeeze)), 0, 0.07f - 0.004f * Mathf.Clamp01(s.Squeeze));
    }

    // 매단 물건: 손과 팔을 손잡이 축(손 좌표 PowerAxis) 둘레로 돌리는 경첩
    static Quaternion HingeRot(HeldSpec s) =>
        PlacementFix && s != null && s.Grip == GripKind.Hook && s.HangHinge != 0 ? Quaternion.AngleAxis(s.HangHinge, PowerAxis) : Quaternion.identity;

    // Attach 다음, SeatOnPalm 앞: 물건을 쥐는 자리 둘레로 돌리고(GripTwist) 손 좌표로 옮긴다(GripShift). SeatOnPalm이 그 뒤 손바닥 닿음을 다시 맞춘다
    static void NudgeGrip(HandRig rig, Transform model, HeldSpec s)
    {
        if (!PlacementFix || model == null || s == null || (s.GripShift == Vector3.zero && s.GripTwist == Vector3.zero)) return;
        float side = rig.Side;
        var rot = model.localRotation;
        var pos = model.localPosition;
        Vector3 pivot;
        if (s.Grip == GripKind.Power || s.Grip == GripKind.Hook)
            pivot = pos + rot * ((s.Point + s.Axis.normalized * s.Slide) * s.Scale); // 쥐는 자리 (손 좌표)
        else
            pivot = new Vector3(-side * (0.012f + rig.PalmGap), 0, 0.062f);         // 손바닥 가운데
        var shift = new Vector3(s.Grip == GripKind.Hook ? side * s.GripShift.x : 0f, s.GripShift.y, s.GripShift.z);
        var q = Quaternion.Euler(s.GripTwist.x, s.GripTwist.y * side, s.GripTwist.z * side);
        model.localRotation = q * rot;
        model.localPosition = pivot + q * (pos - pivot) + shift;
    }
}
