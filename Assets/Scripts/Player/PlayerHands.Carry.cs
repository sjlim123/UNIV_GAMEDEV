using System.Collections.Generic;
using UnityEngine;

// 두 손으로 상자 들듯 들기 (2026-12-04 사용자: "엔진은 양손으로 들게 해줄수있나요? … 부피가 큰 물체라는것을 감안하면 한손은 이상하고 양손으로 박스 들듯이").
// HeldSpec.TwoHand 물건(지금은 엔진만): 오른손바닥은 물건의 화면 오른쪽 옆면, 왼손바닥은 왼쪽 옆면을 누르고, 손가락은 앞(조금 아래)으로, 엄지는 위로.
// 물건은 예전처럼 오른손목의 자식이라 오른팔 완충·걸음 흔들림·바꿔 들기·벽 당김·밀치기·버리기를 그대로 탄다.
// 왼손은 매 프레임 물건 위 한 점에 붙는다 (두 손 내리찍기 SmashLeft와 같은 길): 두 손이 벌어지지 않는다.
// 손전등을 꺼내 든 채면 모델은 감추고(두 손이 바쁘다) 불빛은 물건 앞 윗모서리 조금 앞에서 앞을 비춘다
// (든 물건은 그림자가 없어 뒤(가슴)에서 비추면 앞면이 하얗게 날아간다). 켜기·끄기·배터리·저장 상태는 그대로다.
// 바꿔 드는 동안(왼손이 오른손과 함께 내려갔다 올라오는 동안)도 불빛 자리는 여기서 맡는다: 손전등을 든 왼손을 내리면 불빛이 바닥으로 꺾였다.
// PlayerHands.cs의 고리: UpdateSwap 첫 줄(boxWant), PoseRight(CarryBase와 달리기 두 줄), ApplyMove 찌르기(두 손 밀치기), PoseLeft(CarryLeft와 PocketLight 한 줄)
public partial class PlayerHands
{
    // ---------- 바꿔 들 때 한 번 읽는 수치 (화면 좌표 m·도). 플레이 중에 바꿨으면 CarryRebuild() ----------
    // 두 손바닥이 닿는 곳의 가운데. 높이 -0.15: 두 손과 엔진이 화면 아래 단축칸 위로 보인다 (-0.22는 손이 단축칸 뒤에 가려졌다, 12-04 플레이 사진)
    public static Vector3 CarryGrip = new Vector3(0f, -0.15f, 0.445f);
    public static float CarryFingerPitch = 10f;   // 손가락이 앞에서 아래로 숙는 각도 (클수록 손목이 꺾인다)
    public static float CarryPalmZ = 0.062f;      // 손목에서 손바닥 닿는 곳까지 (Attach 손바닥과 같다)
    public static float CarryHeight = 0.77f, CarryBack = 0.22f; // 표·표시가 없을 때: 옆면 높이 비율(바닥 0~위 1), 가운데에서 내 쪽으로(반 깊이 비율)
    // ---------- 매 프레임 읽는 수치 ----------
    public static float CarryPump = 0.25f;        // 달리기 팔 젓기: 든 물건 몫(0.45)에 이만큼 더 곱한다
    public static float CarryRunTilt = 6f;        // 달릴 때 앞으로 숙이는 각도 (보통 든 물건 16)
    public static Vector3 CarryShove = new Vector3(0f, 0.03f, 0.12f), CarryShoveTurn = new Vector3(-10f, 0f, 0f); // 공격 키: 두 손으로 밀치기
    // 내려다볼 때: 상자를 눈을 축으로 조금 덜 숙이고 앞으로 민다 (안 그러면 45도부터 상자 아래 모서리가 보이는 몸 속으로 들어간다).
    // 많이 들면 바닥 물건을 볼 때 상자가 십자선을 가리고 그림자 몸의 팔이 올라간다 (12-03에 고친 것) — 그래서 조금만.
    // 9도·앞으로 0: 손목이 8 cm 안에서 움직여 그림자 몸이 몸짓으로 보지 않는다 (10도 + 3 cm는 9.2 cm라 빨리 내려다보면 그림자 팔이 1초쯤 들렸다)
    public static float CarryLookLift = 9f, CarryLookFrom = 40f, CarryLookTo = 75f, CarryLookPush = 0f;
    // 벽이 가까우면 손에 든 물건보다 더 당긴다 (상자가 깊어 그대로면 앞면이 벽 속으로 10 cm 들어갔다)
    public static Vector3 CarryWallPull = new Vector3(0f, -0.05f, -0.14f);
    public static float CarryLampPitch = 4f, CarryLampGap = 0.1f; // 불빛: 아래로 숙인 각도, 앞 벽에서 띄우는 거리
    // 손가락 [벌림, 뿌리, 가운데, 끝] 엄지~새끼 (왼손은 ApplyFinger의 -Side로 저절로 거울).
    // 엄지는 조금 젖힌 채 시작한다: 옆에서 쥐기(Edge)처럼 5·15·15로 시작하면 왼엄지 끝이 처음부터 붉은 커버 속(약 2 cm)이라 Wrap이 그대로 얼려 둔다 (HandRig.WrapFinger)
    static readonly float[] CarryStart = { 8, -10, 0, 0, 5, 0, 0, 0, 0, 0, 0, 0, -4, 0, 0, 0, -9, 0, 0, 0 };
    static readonly float[] CarryMax = { 8, 60, 70, 60, 5, 45, 55, 40, 0, 45, 55, 40, -4, 45, 55, 40, -9, 45, 55, 40 };

    string boxWant;                 // 오른손이 들러 가는 것 (UpdateSwap 첫 줄)
    GameObject boxTried, boxFor;    // 두 손 자리를 셈해 본 모델 / 셈해 맞춘 모델
    bool boxWas;                    // 지난 프레임 왼손이 물건에 붙어 있었다
    float boxDip;                   // 왼손을 화면 아래로 내린 정도 (두 손 물건을 들러 갈 때·내려놓은 뒤)
    float boxGlue = 1f;             // 왼손이 물건에 붙는 정도 (붙기 시작하면 0에서 0.12초에 걸쳐 1로, 그동안은 팔 완충이 이어 준다)
    float boxDown;                  // 내려다본 정도 (0~1, CarryBase)
    Vector3 boxWristR, boxPalmL, boxLampItem, boxBottomItem;
    Quaternion boxHandR = Quaternion.identity, boxRotL = Quaternion.identity; // boxRotL: 아이템 좌표에서 본 왼손 방향
    readonly float[] boxGripL = new float[HandRig.PoseLength], boxTmp = new float[HandRig.PoseLength];
    Transform boxLamp;              // 불빛을 다는 자리 (handsRoot 자식)
    bool boxLampOn;                 // 지금 불빛을 이쪽이 맡고 있다
    Vector3 boxLampHoldPos;         // 바꿔 드는 동안 불빛을 두는 자리: 마지막으로 든 상자 앞 (내려놓을 때) / 넘겨받을 때의 불빛 자리 (들러 갈 때)
    Quaternion boxLampHoldRot = Quaternion.identity;
    List<Renderer> boxHidden;       // 버리며 감춘 렌더러 (다시 들면 켠다)

    bool Carrying => heldSpec != null && heldSpec.TwoHand && heldModel != null && heldModel.activeSelf && boxFor == heldModel;
    public bool CarryingTwoHand => Carrying;
    bool CarryLampOwned => boxLampOn;
    public void CarryRebuild() => boxTried = null; // 수치를 바꾼 뒤: 다음 프레임에 다시 놓는다

    static Vector3 PalmAt(HandRig rig) => new Vector3(-rig.Side * (0.012f + rig.PalmGap), 0f, CarryPalmZ); // 손 좌표의 손바닥 닿는 곳 (Attach 손바닥과 같은 식)

    // PoseRight (BasePose·Offset 다음, 손가락 섞기 앞): 두 손 물건이면 오른손 기준 자세를 상자 오른쪽 옆면을 누르는 자세로
    void CarryBase(ref Vector3 wrist, ref Quaternion rot, ref Quaternion bend)
    {
        boxDown = 0f;
        if (heldSpec == null || !heldSpec.TwoHand || heldModel == null) return;
        if (boxHidden != null && boxWant == heldId && GameManager.Instance != null && GameManager.Instance.State.Carried.Count(heldId) > 0) ShowCarried(); // 버린 뒤 같은 것을 곧바로 다시 주워 들었다 (단축칸이 아직 안 바뀐 프레임에는 켜지 않는다)
        if (boxTried != heldModel)
        {
            if (!heldModel.activeInHierarchy) return; // 손이 감춰진 동안(잠·연출)은 메시를 읽지 못한다: 다시 보일 때 셈한다
            boxTried = heldModel;
            SetupCarry(heldModel.transform);
        }
        if (boxFor != heldModel) return; // 셈하지 못했다 (메시가 없다): 예전 한 손바닥 그대로
        wrist = boxWristR + heldSpec.Offset;
        rot = Quaternion.Euler(heldSpec.Euler) * boxHandR;
        bend = Quaternion.identity; // 팔뚝은 PlaceArm이 어깨 쪽으로 돌린다
        boxDown = pc != null ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CarryLookFrom, CarryLookTo, pc.Pitch)) : 0f;
        if (boxDown > 0f)
        {
            var q = Quaternion.Euler(-CarryLookLift * boxDown, 0f, 0f);
            wrist = q * wrist + new Vector3(0f, 0f, CarryLookPush * boxDown);
            rot = q * rot;
        }
        // 벽: 상자가 깊어 손에 든 물건보다 더 당긴다. 왼쪽 앞 대각선(문틀·모서리)이 가까워도 당긴다 (PoseRight의 벽 줄은 오른쪽만 본다)
        float wr = Ease(wallR), wm = Ease(Mathf.Max(wallR, wallL));
        wrist += CarryWallPull * wm + WallPull * (wm - wr);
        rot = Quaternion.Euler(WallTilt * (wm - wr), 0f, 0f) * rot;
    }

    // 바꿔 들고 처음 놓을 때 한 번: 물건을 오른손목 아래 다시 놓고(Attach를 덮어쓴다) 두 손가락을 옆면에 감는다
    void SetupCarry(Transform model)
    {
        var spec = heldSpec;
        var box = ItemBox(model);
        if (box.size.sqrMagnitude < 1e-6f) return;
        bool tripo = ItemVisuals.IsTripo(model); // 표의 손바닥 자리·상자는 Tripo 모델에서 잰 것
        float s = spec.CarryScale > 0f ? spec.CarryScale : spec.Scale;
        var rc = Quaternion.Euler(spec.CarryEuler);
        var inv = Quaternion.Inverse(rc);
        Vector3 side = inv * Vector3.right, up = inv * Vector3.up, fwd = inv * Vector3.forward; // 화면 오른쪽·위·앞을 아이템 좌표로
        var pr = tripo ? ItemVisuals.Anchor(model, "CarryPalmR", spec.CarryPalmR) : Vector3.zero;
        var pl = tripo ? ItemVisuals.Anchor(model, "CarryPalmL", spec.CarryPalmL) : Vector3.zero;
        if (pr == Vector3.zero) pr = AutoPalm(box, side, up, fwd);
        if (pl == Vector3.zero) pl = AutoPalm(box, -side, up, fwd);
        var hand = Quaternion.Euler(CarryFingerPitch, 0f, 0f); // 두 손 같은 방향 (왼손은 거울 손이라 손바닥 +x가 물건 쪽)
        var origin = CarryGrip - rc * ((pr + pl) * (0.5f * s)); // 아이템 뿌리 (화면): 두 손바닥 가운데가 CarryGrip
        boxHandR = hand;
        boxWristR = origin + rc * (pr * s) - hand * PalmAt(right);
        var toHand = Quaternion.Inverse(hand);
        model.localScale = Vector3.one * s;
        model.localRotation = toHand * rc;
        model.localPosition = toHand * (origin - boxWristR);
        boxPalmL = pl;
        boxRotL = inv * hand;
        boxBottomItem = box.center - up * Support(box, up); // 버릴 때 나오는 자리: 화면 아래쪽 면(바닥) 가운데 (주운 물건의 뿌리도 바닥이다)
        boxHidden = null;
        boxLampItem = box.center + up * (Support(box, up) + 0.01f / s) + fwd * (Support(box, fwd) + 0.02f / s); // 앞 윗모서리 1 cm 위·2 cm 앞
        // 손가락: 편 손에서 옆면에 닿을 때까지 (모델이 오른손목 자식이라 상대 자리는 이미 맞다)
        var shapes = CarryShapes(model, tripo ? spec.CarryBoxes : null, box, pr, pl, side);
        System.Array.Copy(CarryStart, gripPose, HandRig.PoseLength);
        right.Wrap(gripPose, CarryMax, shapes, 0b11111, 44, spec.Squeeze); // 쥠 세기 (2026-12-05 사용자 "더 움켜쥐게")
        // 왼손은 붙을 자리에 잠깐 놓고 감는다 (같은 프레임 PoseLeft가 다시 놓는다)
        var handL = Quaternion.Inverse(handsRoot.rotation) * model.rotation * boxRotL;
        var palmL = handsRoot.InverseTransformPoint(model.TransformPoint(pl));
        left.Place(palmL - handL * PalmAt(left), handL, Quaternion.identity);
        System.Array.Copy(CarryStart, boxGripL, HandRig.PoseLength);
        left.Wrap(boxGripL, CarryMax, shapes, 0b11111, 44, spec.Squeeze);
        // 방망이를 휘두르다 바꿔 들었으면 남은 키 몸짓이 상자를 손목 둘레로 돌리지 않게 끝낸다 (맞는 판정은 PlayerCombat이 따로 한다)
        if (melee != null) { ClearMelee(); moveT = 1f; }
        boxFor = model.gameObject;
    }

    static Vector3 AutoPalm(Bounds b, Vector3 side, Vector3 up, Vector3 fwd) =>
        b.center + side * Support(b, side) + up * ((CarryHeight * 2f - 1f) * Support(b, up)) - fwd * (CarryBack * Support(b, fwd));

    // 아이템 뿌리 좌표의 경계 상자 (손목에 붙은 뒤에도 맞다: LocalBounds는 월드 경계라 원점에 있을 때만 맞다). 켜진 메시만 (Tripo는 q3, SetTier가 나머지를 끈다)
    static Bounds ItemBox(Transform root)
    {
        var b = new Bounds();
        bool first = true;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = mf.sharedMesh;
            var r = mf.GetComponent<Renderer>();
            if (mesh == null || r == null || !r.enabled) continue;
            var mb = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                var p = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    // 손가락이 닿는 모양 (아이템 좌표 상자). 표가 없으면 경계 상자를 두 손바닥 면까지 줄인 것 하나
    static List<HandRig.Shape> CarryShapes(Transform model, Bounds[] boxes, Bounds box, Vector3 pr, Vector3 pl, Vector3 side)
    {
        var list = new List<HandRig.Shape>();
        if (boxes != null && boxes.Length > 0)
        {
            foreach (var b in boxes) list.Add(new HandRig.Shape { T = model, Kind = 0, Center = b.center, Extents = b.extents });
            return list;
        }
        var c = box.center; var e = box.extents;
        int ax = Mathf.Abs(side.x) > 0.5f ? 0 : Mathf.Abs(side.y) > 0.5f ? 1 : 2;
        float hi = Vector3.Dot(pr, side), lo = Vector3.Dot(pl, side);
        c[ax] = Mathf.Sign(side[ax]) * (hi + lo) * 0.5f;
        e[ax] = Mathf.Abs(hi - lo) * 0.5f;
        list.Add(new HandRig.Shape { T = model, Kind = 0, Center = c, Extents = e });
        return list;
    }

    // PoseLeft (손전등 꺼내기·넣기 다음). true = 왼팔을 여기서 다 놓았다 (PoseLeft는 끝난다)
    bool CarryLeft(float dt, ref float swap)
    {
        // 막 바꿔 쥔 물건이 아직 화면 아래(lower 0.9 넘게)면 붙이지 않는다: 휠로 지나치며 한두 프레임 쥐었다 놓는 엔진에 왼손이 끌려 내려가지 않게
        bool glue = Carrying && (boxWas || lower < 0.9f);
        if (!glue)
        {
            if (boxWas) { boxWas = false; boxDip = 1f; }               // 물건과 함께 화면 아래로 내려가 놓았다: 손전등·빈손이 아래에서 올라온다
            else if (Carrying || (boxWant != null && boxWant != heldId && HeldItems.Get(boxWant).TwoHand))
            {
                // 두 손 물건을 들러 가는 중: 오른손이 반쯤 내려간 뒤에, 0.1초에 걸쳐 함께 내려간다 (휠로 지나치기만 하면 조금만)
                float want = Mathf.InverseLerp(0.5f, 1f, lower);
                if (want > boxDip) boxDip = Mathf.MoveTowards(boxDip, want, dt / 0.1f);
            }
            else boxDip = Mathf.MoveTowards(boxDip, 0f, dt / 0.26f);   // 올라오는 빠르기는 손전등 꺼내기와 같다
            if (boxDip > 0f) swap = Mathf.Max(swap, Ease(boxDip));     // 손전등 자세·빈손(PoseLeftEmpty) 모두 swap으로 내린다
            CarryLampFollow(null, dt);
            return false;
        }
        if (!boxWas) boxGlue = 0f; // 붙기 시작할 때는 늘 팔 완충으로 이어 붙인다 (화면 아래에서 올라오는 중이거나, 연출 손 고정이 풀린 뒤)
        boxWas = true;
        boxDip = 0f;
        boxGlue = Mathf.MoveTowards(boxGlue, 1f, dt / 0.12f);
        var m = heldModel.transform;
        if (leftModel != null && leftModel.activeSelf) leftModel.SetActive(false); // 손전등은 감춘다 (꺼내기 줄이 켰어도 같은 프레임에 다시 끈다)
        CarryLampFollow(m, dt);
        if (!left.Elbow.gameObject.activeSelf) { left.Elbow.gameObject.SetActive(true); springL.Valid = false; } // 그림자 몸이 따라오게 (ArmPose)
        var hand = Quaternion.Inverse(handsRoot.rotation) * m.rotation * boxRotL;
        var wrist = handsRoot.InverseTransformPoint(m.TransformPoint(boxPalmL)) - hand * PalmAt(left);
        var forearm = hand;
        var bend = Quaternion.identity;
        ApplyLeftLock(ref wrist, ref forearm, ref bend);           // 연출로 붙인 왼손이 이긴다
        PlaceArm(left, ref springL, wrist, forearm, bend, dt, Mathf.Max(boxGlue, lockWeightL)); // 붙은 뒤에는 완충 없이 (물건이 이미 오른팔 완충을 탔다). 손은 그대로, 팔뚝만 어깨 쪽으로
        // 손가락: 오른손과 같은 곡선·같은 빠르기로 오므린다 (오른손은 PoseRight 끝에서 28/s로 따라간다)
        HandRig.Blend(HandRig.Open, boxGripL, Ease(grab), boxTmp);
        if (move == Move.Toss && moveT < 1f) HandRig.Blend(boxTmp, HandRig.Open, Mathf.Clamp01((moveT - 0.2f) * 3f), boxTmp); // 버리기: 오른손과 같은 곡선
        if (lockWeightL > 0 && lockFingersL != null) HandRig.Blend(boxTmp, lockFingersL, lockWeightL, boxTmp);
        float k = 1 - Mathf.Exp(-dt * 28);
        for (int i = 0; i < HandRig.PoseLength; i++) leftFingers[i] = Mathf.Lerp(leftFingers[i], boxTmp[i], k);
        left.Apply(leftFingers);
        return true;
    }

    // 불빛: 든 동안은 물건 앞 윗모서리 조금 앞에서 화면 앞으로 (물건은 모두 불빛 뒤라 날아가지 않는다).
    // 벽 앞에서는 상자가 아래로 내려가도 불빛은 손전등(WallPullLight)처럼 뒤로만 물린다 (상자를 따라 내려가면 벽 앞에서 불빛이 화면 밖을 비췄다).
    // 바꿔 드는 동안은 내려가는 상자·손전등을 따라가지 않고 한 자리에 두었다가, 왼손이 반쯤 올라온 뒤 손전등 끝으로 옮겨 가 꼭 맞춘 다음 놓는다 (불빛이 바닥으로 꺾이거나 놓는 순간 튀지 않게)
    void CarryLampFollow(Transform m, float dt)
    {
        if (flashlight == null || flashlight.spot == null || spotTip == null) return; // 편집기 미리보기에는 불빛이 없다
        // 다 끝났거나, 방망이 두 손 내리찍기·쓰는 몸짓으로 손전등을 주머니에 꽂는 중이면 놓는다 (바로 뒤 PocketLight가 손전등 끝·가슴으로 옮긴다)
        if (m == null && (boxDip <= 0f || (leftHolds && Mathf.Max(SmashDip(), UseDip()) > 0.7f))) { boxLampOn = false; return; }
        if (boxLamp == null) { boxLamp = new GameObject("CarryLamp").transform; boxLamp.SetParent(handsRoot, false); }
        if (!boxLampOn)
        {
            // 지금 불빛이 있는 자리에서 넘겨받는다 (손전등 끝이든 가슴이든)
            boxLampOn = true;
            var cur = flashlight.spot.transform;
            boxLamp.localPosition = boxLampHoldPos = handsRoot.InverseTransformPoint(cur.position);
            boxLamp.localRotation = boxLampHoldRot = Quaternion.Inverse(handsRoot.rotation) * cur.rotation;
        }
        if (m != null)
        {
            var onBox = handsRoot.InverseTransformPoint(m.TransformPoint(boxLampItem));
            var wristR = handsRoot.InverseTransformPoint(right.Wrist.position);
            float wm = Ease(Mathf.Max(wallR, wallL)); // CarryBase와 PoseRight의 벽 줄을 합친 양: 그 당김·숙임만 되돌린다 (밀치기·달리기·완충은 그대로 따라간다)
            var pos = wristR - (CarryWallPull + WallPull) * wm + Quaternion.Euler(-WallTilt * wm, 0f, 0f) * (onBox - wristR);
            float limit = WallFar - WallSpan * Mathf.Max(wallR, wallL) - CarryLampGap; // 앞 벽까지 어림 (WallAmount = (0.8 - 거리) / 0.35)
            float pull = Mathf.Max(0f, pos.z - limit);
            pos.z -= pull;
            pos.y += pull * 0.3f; // 조금만 올린다: 상자는 벽 앞에서 아래로 내려가 원뿔(반각 30도) 밖에 있다 (1.5배였을 때는 바짝 붙으면 불빛이 문틀 위로 빠졌다)
            var rot = Quaternion.Euler(CarryLampPitch, 0f, 0f);
            float l = Ease(lower); // 바꿔 드는 동안은 마지막으로 든 자리(들러 갈 때는 넘겨받은 자리)에 둔다
            if (l <= 0.001f) { boxLampHoldPos = pos; boxLampHoldRot = rot; }
            else { pos = Vector3.Lerp(pos, boxLampHoldPos, l); rot = Quaternion.Slerp(rot, boxLampHoldRot, l); }
            float k = 1f - Mathf.Exp(-dt * 25f);
            boxLamp.localPosition = Vector3.Lerp(boxLamp.localPosition, pos, k);
            boxLamp.localRotation = Quaternion.Slerp(boxLamp.localRotation, rot, k);
        }
        else
        {
            var tipPos = handsRoot.InverseTransformPoint(spotTip.position);
            var tipRot = Quaternion.Inverse(handsRoot.rotation) * spotTip.rotation;
            float w = Ease(Mathf.InverseLerp(0.4f, 1f, 1f - boxDip)); // 왼손이 반쯤 올라온 뒤부터, 끝에서 기울기 0: boxDip 0에서 손전등 끝과 꼭 같다
            boxLamp.localPosition = Vector3.Lerp(boxLampHoldPos, tipPos, w);
            boxLamp.localRotation = Quaternion.Slerp(boxLampHoldRot, tipRot, w);
        }
        var t = flashlight.spot.transform;
        if (t.parent == boxLamp) return;
        t.SetParent(boxLamp, false);
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
    }

    // 버릴 때 나오는 자리 (PlayerHotbar.Drop): 두 손으로 든 그 물건이면 든 자리의 바닥 가운데 (주운 물건의 뿌리도 바닥), 아니면 fallback
    public Vector3 DropFrom(string id, Vector3 fallback) => Carrying && id == heldId ? heldModel.transform.TransformPoint(boxBottomItem) : fallback;

    // 두 손으로 든 마지막 하나를 버렸다: 손에 남은 모습만 감춘다 (물체는 그대로라 두 손은 함께 놓는 몸짓을 하고 내려간다)
    public void HideCarried(string id)
    {
        if (!Carrying || id != heldId) return;
        boxHidden = new List<Renderer>();
        foreach (var r in heldModel.GetComponentsInChildren<Renderer>())
            if (r.enabled) { r.enabled = false; boxHidden.Add(r); }
    }

    void ShowCarried()
    {
        foreach (var r in boxHidden) if (r != null) r.enabled = true;
        boxHidden = null;
    }
}
