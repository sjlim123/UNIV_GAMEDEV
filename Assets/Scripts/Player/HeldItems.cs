using System.Collections.Generic;
using UnityEngine;

// 손에 드는 모양 (아이템마다 다르다)
public enum GripKind
{
    Power, // 손잡이를 주먹으로 감아쥔다 (방망이·병·통조림·배터리·손전등)
    Palm,  // 손바닥을 위로 펴고 올려 든다 (천·판·부품·큰 물건)
    Hook,  // 손잡이를 쥐고 물건을 아래로 매단다 (가방 손잡이·연료통·바퀴·방어구 어깨끈)
    Edge,  // 납작한 것을 옆에서 쥔다: 긴 옆면을 손바닥에 대고 엄지는 윗면에 얹으며, 손가락은 옆면을 감싸 밑을 건다 (철주괴·천·판)
}

// 팔을 드는 자세 (화면 속 손 위치와 방향)
public enum HoldPose
{
    Ready,      // 빈손: 힘을 빼고 오른쪽 아래에
    Upright,    // 손잡이를 세워 끝을 어깨 쪽으로 살짝 젖혀 든다 (방망이·망치·새총)
    Hold,       // 똑바로 세워 든다 (병·통조림·라이터)
    Forward,    // 손잡이를 앞으로 겨눠 든다 (단검 날·손전등 빛이 앞)
    Palm,       // 손바닥을 위로 펴 내민다
    Hook,       // 가로로 누운 손잡이를 쥐고 앞으로 내민다 (물건은 주먹 아래로 매달린다)
    Knife,      // 단검: 주먹으로 쥔 손잡이가 위·앞으로 서고 칼날이 그 위로 뻗는다 (손등이 보인다. 자세 수치는 PlayerHands.Knife*)
    Side,       // 옆에서 쥐기: 손바닥이 화면 가운데 쪽을 보고 엄지가 위, 손가락은 앞·아래로 (납작한 것의 옆면을 쥔다. 자세 수치는 PlayerHands.Side*)
    HangLow,    // 손잡이를 쥐고 오른쪽 아래 옆에 늘어뜨려 든다: 팔꿈치는 화면 밖 아래, 물건은 손 아래로 매달려 윗부분이 보인다 (가방·연료통·바퀴. 자세 수치는 PlayerHands.Hang*)
    Cradle,     // 가슴 앞에서 손바닥을 위로 받쳐 안듯이 든다: 팔뚝은 화면 아래를 가로질러 오른쪽 아래로 (외투·방어구·천 감개. 자세 수치는 PlayerHands.Cradle*)
    Club,       // 곤봉처럼: 짧은 뼈 자루를 주먹에 감아쥐고 살(끝)이 위·조금 앞·바깥으로 (닭다리). 손바닥이 나를 보게 들어 손가락이 뼈 앞을 감싼다 (자세 수치는 PlayerHands.Club*)
}

// 쓰는(우클릭) 몸짓. EatMeat: 구운 고기를 가로로 들고 세 번 뜯어 먹는다 (박자마다 화면이 오른쪽에서 왼쪽으로 홱 당겨진다, PlayerHands.UseMove)
public enum UseGesture { Generic, Drink, Eat, Bandage, Medkit, EatMeat }

// 아이템 하나를 손에 드는 법. 좌표는 모두 ItemVisuals가 만든 아이템 좌표 (손에 들 때 Scale을 곱한다)
public class HeldSpec
{
    public GripKind Grip = GripKind.Palm;
    public HoldPose Pose = HoldPose.Palm;
    // Power·Hook: 쥐는 손잡이 가운데와 그 축 (축의 + 쪽이 엄지 쪽으로 간다), 손잡이 반지름
    // Palm: Point를 비우면(AutoPoint) 아이템 바닥의 가까운 가장자리를 손바닥에 올리고 엄지로 위를 누른다 (아이템은 손가락 너머로 뻗는다).
    //       Axis = 손바닥에서 멀어지는 쪽(아이템 위)
    public Vector3 Point, Axis = Vector3.up;
    // 둘째 방향: 손가락 쪽(손 +z)으로 가는 아이템 방향. Hook은 아이템 위쪽 (손가락 반대쪽으로 매달린다)
    public Vector3 Second = Vector3.forward;
    public float Radius = 0.02f;
    public float Scale = 1f;
    public bool AutoPoint;
    // 아이템마다 자세를 조금 더 옮기고 돌린다 (화면 좌표, m·도)
    public Vector3 Offset, Euler;
    public UseGesture Use = UseGesture.Generic;
    // Power·Hook: 쥐는 자리를 손잡이 축(Axis)을 따라 옮긴다 (아이템 좌표 m, + = 엄지 쪽). Tripo 표시(GripPoint)에서 잰 자리에도 그대로 더한다 (HeldItems.Fit은 복사만 한다)
    public float Slide;
    // 엄지 시작 자세 [벌림, 뿌리, 가운데, 끝] (null이면 쥐는 모양의 기본). 펴진 엄지 끝이 먼저 물건에 닿으면 감지 못하고 곧게 서므로, 그런 물건은 굽힌 채 시작해 손잡이 위로 감게 한다
    public float[] ThumbStart;
    // 손에 들 때 감출 부품 (부싯돌과 라이터의 부싯돌 등). ItemVisuals가 만든 순서
    public int[] Hide;
    // 두 손으로 상자 들듯 든다 (부피가 큰 것: 엔진, 2026-12-04 사용자 "양손으로 박스 들듯이"). PlayerHands.Carry.cs가 쓴다.
    // Grip·Pose·Scale은 손바닥(Palm) 그대로 둔다: 두 손 자리를 셈하지 못하면(메시를 못 읽으면) 예전 한 손바닥에 예전 크기로 든다
    public bool TwoHand;
    // 쥠 세기 0~2 (2026-12-05 사용자 "더 움켜쥐게 해주세요"): 0 = 겉면에 닿으면 멈춤(예전), 1 = 손가락이 겉면에 약 0.45×굵기 더 깊이 닿아 조이고 끝 마디를 12°·14° 더 굽힘, 손잡이는 손바닥 쪽으로 4 mm,
    // 2 = 굽힘만 두 배(24°·28°). 굽힌 마디가 겉면 안쪽으로 굵기의 80%보다 깊이 들어가면 거기서 멈춘다 (HandRig.Wrap·DeepIn, PlayerHands.Attach)
    public float Squeeze;
    public float CarryScale;        // 두 손으로 들 때 크기 (0이면 Scale)
    public Vector3 CarryEuler;      // 화면에서 본 물건 돌림 (도). 0 = 아이템 +z가 앞(화면 안쪽), +y가 위. 화면 ±x를 보는 두 옆면에 손바닥이 닿는다
    public Vector3 CarryPalmR, CarryPalmL; // 손바닥이 닿는 겉면 자리 (Tripo 모델 아이템 좌표 m). 0이면 경계 상자 옆면에서 저절로 (코드 모델은 늘). 프리팹 표시 CarryPalmR·CarryPalmL이 있으면 그것
    public Bounds[] CarryBoxes;     // 손가락이 닿는 상자들 (Tripo 모델 아이템 좌표). null이면 경계 상자를 두 손바닥 면까지 줄인 것 하나
    // 손 자리 보정 (2026-12-10 손 뚫림 재설계, PlayerHands.PlacementFix·NudgeGrip·HingeRot). 모두 0이면 0.8.0과 같다. 값은 편집기 탐색 도구(Assets/Editor/HeldPlacementSearch.cs)가 정한다
    public Vector3 GripShift;       // 손 좌표 m: y + 엄지 쪽, z + 손가락 쪽, x는 Hook만 (손등 쪽 +, Side를 곱함. Power·Palm·Edge는 SeatOnPalm이 다시 앉혀 x를 무시)
    public Vector3 GripTwist;       // 도: 쥐는 자리를 중심으로 돌린다 (왼손이면 y·z를 Side로 뒤집는다)
    public float HangHinge;         // 도: Hook 쥐기 전용. 손과 팔을 손잡이 축(손 좌표 PowerAxis) 둘레로 돌린다 (물건은 화면 아래로 똑바로 매달린 채)

    public HeldSpec Clone() => (HeldSpec)MemberwiseClone();
}

public static class HeldItems
{
    static readonly Dictionary<string, HeldSpec> specs = new Dictionary<string, HeldSpec>();

    static HeldSpec Power(HoldPose pose, Vector3 point, Vector3 axis, Vector3 second, float radius, float scale = 1f) =>
        new HeldSpec { Grip = GripKind.Power, Pose = pose, Point = point, Axis = axis, Second = second, Radius = radius, Scale = scale };

    static HeldSpec Palm(float scale, Vector3? up = null, Vector3? forward = null) =>
        new HeldSpec { Grip = GripKind.Palm, Pose = HoldPose.Palm, AutoPoint = true, Axis = up ?? Vector3.up, Second = forward ?? Vector3.forward, Scale = scale };

    // 두 손으로 상자 들듯 (PlayerHands.Carry.cs). scale: 두 손으로 들 때 크기, oneHand: 셈하지 못했을 때 한 손바닥 크기. palmR·palmL: 아이템 좌표 손바닥 자리 (0이면 경계 상자 옆면)
    static HeldSpec TwoHands(float scale, float oneHand, Vector3 palmR, Vector3 palmL)
    {
        var s = Palm(oneHand);
        s.TwoHand = true;
        s.CarryScale = scale;
        s.CarryPalmR = palmR;
        s.CarryPalmL = palmL;
        return s;
    }

    // 납작한 것: 바닥의 내 쪽 모서리를 손가락 위에 올리고 엄지로 감싼다 (자리·기울기·손가락 자세는 PlayerHands.Edge*)
    static HeldSpec Edge(float scale) =>
        new HeldSpec { Grip = GripKind.Edge, Pose = HoldPose.Side, AutoPoint = true, Axis = Vector3.up, Second = Vector3.forward, Scale = scale };

    static HeldSpec Hook(Vector3 point, Vector3 axis, Vector3 up, float radius, float scale = 1f) =>
        new HeldSpec { Grip = GripKind.Hook, Pose = HoldPose.Hook, Point = point, Axis = axis, Second = up, Radius = radius, Scale = scale };

    // 닭다리(고기): 곤봉처럼 뼈 자루를 주먹에 감아쥐고 살이 위로 (HoldPose.Club). 자루 자리·축은 ItemVisuals.Meat.cs(코드 모델)와 프리팹 GripPoint(Tripo)가 정한다.
    // Slide: 쥐는 자리를 관절 혹 쪽으로 1.2 cm 내려 뼈가 통째로 주먹 안에 들고(혹은 새끼손가락 아래 끝에 걸린다) 살은 엄지·검지 바로 위에서 시작한다.
    // ThumbStart: 펴진 엄지는 끝이 먼저 살에 닿아 살 옆으로 곧게 섰다 (꼬집어 든 것처럼 보였다). 굽힌 채 시작하면 뼈 위로 감긴다
    static HeldSpec Drumstick()
    {
        var s = Power(HoldPose.Club, ItemVisuals.MeatGripPoint, ItemVisuals.MeatAxis, ItemVisuals.MeatUp, 0.0125f, 0.85f);
        s.Slide = -0.012f;
        s.ThumbStart = new float[] { 30, 20, 20, 10 };
        return s;
    }

    static HeldItems()
    {
        var bat = Power(HoldPose.Upright, new Vector3(0, 0.034f, -0.24f), Vector3.forward, Vector3.up, 0.019f, 0.9f);
        specs["baseball_bat"] = bat;
        specs["spiked_bat"] = Power(HoldPose.Upright, bat.Point, bat.Axis, bat.Second, bat.Radius, bat.Scale);
        specs["alloy_bat"] = Power(HoldPose.Upright, bat.Point, bat.Axis, bat.Second, bat.Radius, bat.Scale);
        // 망치: 자루 아래쪽을 쥐고 때리는 면(-x)이 앞으로
        specs["hammer"] = Power(HoldPose.Upright, new Vector3(0, 0.025f, -0.09f), Vector3.forward, Vector3.left, 0.0175f);
        specs["hammer"].GripShift = new Vector3(0f, 0.0075f, 0f); specs["hammer"].GripTwist = new Vector3(6f, 8f, 3.5f); // 손 자리 보정 (12-11 탐색, 14_뚫림재설계/search_rigid-b.md)
        // 단검: 손잡이를 쥐고 날을 앞으로 겨눈다 (날 끝이 엄지 쪽, 칼날이 위아래)
        specs["dagger"] = Power(HoldPose.Knife, new Vector3(0, 0.02f, -0.005f), Vector3.forward, Vector3.right, 0.016f);
        // 새총: 손잡이를 쥐고 갈래를 세운다. 가죽 주머니(+z)는 내 쪽으로
        specs["slingshot"] = Power(HoldPose.Upright, new Vector3(0, 0.06f, 0), Vector3.up, Vector3.back, 0.015f);
        specs["stick"] = Power(HoldPose.Upright, new Vector3(0.02f, 0.025f, 0), Vector3.right, Vector3.up, 0.025f);
        specs["stick"].GripTwist = new Vector3(4f, -4f, -0.5f); // 손 자리 보정 (12-11 탐색, search_rigid-b.md)

        // 마시고 먹는 것: 몸통을 감아쥔다
        specs["water"] = Power(HoldPose.Hold, new Vector3(0, 0.13f, 0), Vector3.up, Vector3.forward, 0.045f, 0.78f);
        specs["water"].Use = UseGesture.Drink;
        specs["water"].GripShift = new Vector3(0f, 0.004f, 0f); specs["water"].GripTwist = new Vector3(6f, 2.5f, 4f); // 손 자리 보정 (12-11 탐색, search_rigid-b.md)
        specs["canned_food"] = Power(HoldPose.Hold, new Vector3(0, 0.06f, 0), Vector3.up, Vector3.forward, 0.0465f);
        specs["canned_food"].Use = UseGesture.Eat;
        // 고기(닭다리): 뼈 자루를 손잡이처럼 감아쥐고 살이 엄지 쪽(위)으로 (Drumstick). 구운 고기는 가로로 들고 뜯어 먹는다. 생고기는 같은 쥐기에 먹는 몸짓이 없다 (화로에서 구워야 한다)
        specs["raw_meat"] = Drumstick();
        specs["cooked_meat"] = Drumstick();
        specs["cooked_meat"].Use = UseGesture.EatMeat;
        specs["bandage"] = Power(HoldPose.Hold, new Vector3(0, 0.03f, 0), Vector3.up, Vector3.forward, 0.05f, 0.75f);
        specs["bandage"].Use = UseGesture.Bandage;
        specs["medkit"] = Palm(0.6f);
        specs["medkit"].Use = UseGesture.Medkit;

        // 작은 것: 주먹에 감아쥔다
        specs["battery"] = Power(HoldPose.Hold, new Vector3(0, 0.025f, 0), Vector3.right, Vector3.up, 0.025f, 0.5f);
        // 부싯돌과 라이터: 라이터 몸통을 쥐고 뚜껑이 위로 (부싯돌은 감춘다). 넓은 면이 손바닥에 닿는다
        specs[ItemDatabase.LighterId] = Power(HoldPose.Hold, new Vector3(0, 0.045f, 0), Vector3.up, Vector3.right, 0.0125f);
        specs[ItemDatabase.LighterId].Hide = new[] { 3 };
        // 돌주머니: 묶은 목을 쥐고 자루가 아래로
        specs[ItemDatabase.StonePouchId] = Power(HoldPose.Hold, new Vector3(0, 0.175f, 0), Vector3.up, Vector3.forward, 0.045f, 0.85f);

        // 손바닥에 올려 드는 것
        specs["screw"] = Palm(1f);
        specs["semiconductor"] = Palm(0.6f);
        specs["circuit_board"] = Edge(0.8f);
        specs["stone"] = Palm(0.8f);
        specs["rope"] = Palm(0.75f);
        specs["copper_wire"] = Palm(0.8f);
        specs["rubber"] = Edge(0.8f);
        specs["leather"] = Edge(0.7f);
        specs["cloth"] = Edge(0.6f);
        specs["metal"] = Palm(0.7f);
        specs["iron_ingot"] = Edge(0.8f);
        specs["alloy_plate"] = Edge(0.6f);
        specs["motor"] = Palm(0.5f);
        // 회색 상자에서 바꾼 Tripo 모델 (2026-12-05 사용자: "가죽 주머니·핫팩은 손에 잡아 들고 공중에 띄우지 말고",
        // "고무줄은 손에 걸친 느낌", "천 감개도 구멍에 (엄지 제외) 감싸 들듯이". 설계 _session_drafts/icon-weathering/new8/held_design/final_plan.md)
        // 가죽 주머니·핫팩: 옆으로 쥐기 (엄지는 윗면, 네 손가락은 2 cm 옆면을 감아 밑을 건다). 손가락 모양은 프리팹 GripShapes 상자 (경계 상자에 닿으면 떠 보였다)
        specs["pouch_leather"] = Edge(1f); specs["pouch_leather"].Second = Vector3.left;   // 손바닥이 +X 면, 9 cm 변이 손바닥을 따라
        specs["hot_pack"] = Edge(1f); specs["hot_pack"].Second = Vector3.right;            // 10 cm 변이 손바닥을 따라
        // 천 감개: 고리 벽 윗부분을 주먹으로 쥐어 네 손가락이 구멍을 지나고 엄지는 바깥을 감는다 (바퀴처럼 매단다). 자리·축은 프리팹 GripPoint (구멍을 넓힌 모델, 안지름 약 7.5 cm)
        specs["grip_cloth"] = Hook(new Vector3(0, 0.018f, 0.054f), Vector3.right, Vector3.forward, 0.016f, 1f);
        // 고무줄: 양 끝 매듭 다리를 함께 주먹에 쥐고 고리가 아래로 늘어진다 (손에서는 HeldOnly/Loop 모양). 자리는 프리팹 GripPoint (다리 가운데)
        specs["band_strong"] = Power(HoldPose.Hold, Vector3.zero, Vector3.up, Vector3.forward, 0.016f, 0.7f);
        // 방한 외투: 반 접혀 손에 걸쳐 양쪽이 아래로 늘어진다 (손에서는 HeldOnly/Draped, 2026-12-05 사용자 "옷도 중력을 받아 손에 걸쳐"). 접힌 자리를 주먹으로 쥔다 (자리는 프리팹 GripPoint)
        specs[ItemDatabase.WinterCoatId] = Hook(Vector3.zero, Vector3.right, Vector3.up, 0.03f, 0.7f);
        // 외투·천 감개도 늘어뜨려 든다 (외투: 사용자 "옷 가까이 들고 있어도" — 몸 옆 가까이, 크기 0.7 → 0.55로 화면을 덜 가림. 천 감개: 주먹에 고리가 매달림)
        specs[ItemDatabase.WinterCoatId].Pose = HoldPose.HangLow; specs[ItemDatabase.WinterCoatId].Scale = 0.55f;
        specs[ItemDatabase.WinterCoatId].Offset = new Vector3(0.02f, 0.12f, 0.04f); specs[ItemDatabase.WinterCoatId].Euler = new Vector3(0f, -35f, 0f); // 접힌 자리(GripPoint)를 쥐고, 손 돌림으로 몸통이 팔뚝 옆에 (아래 가방과 같은 까닭)
        specs["grip_cloth"].Pose = HoldPose.HangLow; specs["grip_cloth"].Offset = new Vector3(0f, 0.07f, 0.02f);
        // 엔진: 두 손으로 상자 들듯 (2026-12-04 사용자 "엔진은 … 부피가 큰 물체라는것을 감안하면 한손은 이상하고 양손으로 박스 들듯이").
        // 0.85 = 약 29 × 31 × 23 cm (예전 한 손바닥 0.42는 14 cm: 두 손 자리를 셈하지 못하면 그대로).
        // 손바닥 자리는 q3 메시에서 잰 겉면: 오른쪽(+X 호스·타이밍 커버) x 0.155, 왼쪽(-X 풀리 위 맨 블록) x -0.125, 높이 y 0.285 (풀리는 y 0.043~0.203이라 손가락 끝보다 아래).
        // 앞뒤 z -0.09: 옆면의 내 쪽(뒤쪽 모서리 가까이)을 잡아 손이 엔진 앞면에 가려지지 않고 보인다 (12-04 사용자가 사진에서 고른 ⑤, 전에는 가운데 -0.03)
        specs["engine"] = TwoHands(0.85f, 0.42f, new Vector3(0.155f, 0.285f, -0.09f), new Vector3(-0.125f, 0.285f, -0.09f));
        specs["engine"].CarryBoxes = new[]
        {
            new Bounds(new Vector3(0.015f, 0.165f, 0f), new Vector3(0.28f, 0.33f, 0.268f)),         // 몸통 (x -0.125 ~ 0.155: 두 손바닥 면까지)
            new Bounds(new Vector3(0.003f, 0.35f, 0.0045f), new Vector3(0.24f, 0.04f, 0.169f)),     // 붉은 헤드 커버 (엄지가 그 어깨에 걸린다)
            new Bounds(new Vector3(-0.1475f, 0.123f, 0.0055f), new Vector3(0.045f, 0.16f, 0.163f)), // 풀리 (x -0.17 ~ -0.125, 원판을 상자로)
        };
        specs[ItemDatabase.FurnaceId] = Palm(0.42f);
        // 네비게이션: 화면(-z)이 나를 보게 손바닥에 세워 든다
        specs["navigation"] = Palm(0.8f, Vector3.back, Vector3.up);
        specs["navigation"].Euler = new Vector3(-50, 0, 0);

        // 매달아 드는 것
        // 가방: 위쪽 손잡이 고리 (앞주머니가 나를 보게)
        specs["old_backpack"] = Hook(new Vector3(0, 0.445f, -0.01f) * 0.9f, Vector3.left, Vector3.up, 0.007f, 0.72f);
        specs["backpack"] = Hook(new Vector3(0, 0.445f, -0.01f), Vector3.left, Vector3.up, 0.007f, 0.7f);
        specs["large_backpack"] = Hook(new Vector3(0, 0.445f, -0.01f) * 1.15f, Vector3.left, Vector3.up, 0.007f, 0.66f);
        // 방어구: 오른쪽 어깨끈 (조끼가 10° 뒤로 기대 있다)
        var strap = new Vector3(0.11f, 0.4385f, 0.0747f);
        var strapAxis = new Vector3(0, -0.174f, 0.985f);
        specs["leather_armor"] = Hook(strap, strapAxis, Vector3.up, 0.025f, 0.72f);
        specs["iron_armor"] = Hook(strap, strapAxis, Vector3.up, 0.025f, 0.72f);
        specs["alloy_armor"] = Hook(strap, strapAxis, Vector3.up, 0.025f, 0.72f);
        specs["fuel"] = Hook(new Vector3(0, 0.49f, -0.02f), Vector3.forward, Vector3.up, 0.01f, 0.7f);
        // 매다는 것은 '오른쪽 아래 옆에 늘어뜨려 들기'(HangLow, 2026-12-05 사용자 "아래로 집는 오른손 모션을 아이템에 맞게"): 팔을 앞으로 뻗던 Hook 대신 팔꿈치가 화면 아래로 빠지고 물건 윗부분이 보인다.
        // 방어구 3종은 사용자 "방어구는 이전으로" → 예전 Hook 그대로.
        // 맞춘 것 (HangLow 2판 위, 편집 모드 손·가까이 사진, 12-05): 손 자리 Offset으로 물건 몸통이 화면에 1/2~2/3 보이게 올리고, 손을 화면 세로축으로 -35도 돌려
        // 물건 몸통이 팔뚝 왼쪽으로 나와 가리지 않게. 쥐는 자리는 프리팹 GripPoint(가방 위 손잡이 끈·연료통 손잡이, 메시 맨 위와 1 cm 안으로 맞음) 그대로 — Slide 0
        // (사용자 "가방이면 위 가방끈을 실제로 움켜잡게": 전에는 Slide로 쥐는 자리를 끈 밖으로 5~9 cm 옮겼었다). 손가락이 끈을 감는 모양은 실제 겉면 감기가 정한다
        foreach (var hang in new[] { "fuel", "old_backpack", "backpack", "large_backpack" }) { specs[hang].Pose = HoldPose.HangLow; specs[hang].Offset = new Vector3(0.02f, 0.10f, 0.04f); specs[hang].Euler = new Vector3(0f, -35f, 0f); }
        specs["fuel"].Offset = new Vector3(0.02f, 0.08f, 0.04f);
        // 바퀴: 위쪽 타이어를 손가락으로 걸어 든다
        // 바퀴: 엔진처럼 두 손으로 든다 (2026-12-05 사용자 "타이어를 엔진처럼 두손으로 들게"). 휠(림)이 나를 보게 세우고 두 손바닥이 타이어 양옆 접지면을 누른다.
        // 맞춘 것: 손 자리 = 경계 상자 옆면 (CarryPalmR·L 0 = 저절로), 크기 0.75 (0.6은 작아 손이 떠 보였고 0.85는 화면을 더 가림), 돌림 없음 (90도면 접지면만 보여 바퀴로 안 읽힘).
        // 손에 든 판이 엔진과 같은 두 손 길(PlayerHands.Carry.cs)을 타므로 벽 앞 물러남·바꿔 들기·버리기도 엔진과 같다. 두 손 자리를 셈하지 못하면 한 손바닥 0.42
        specs["wheel"] = TwoHands(0.75f, 0.42f, Vector3.zero, Vector3.zero);

        // 손전등 (오른손으로 들 때): 몸통을 쥐고 빛이 앞으로
        specs["flashlight"] = Power(HoldPose.Forward, new Vector3(0, 0.028f, -0.03f), Vector3.forward, Vector3.up, 0.02f);

        // 쥠 세기 (2026-12-05 사용자 "더 움켜쥐게 해주세요", "연료통처럼 손에 뚫리지 않도록 모두 검수"): 아이템마다 0·0.5·1·2로 손을 들려
        // 1인칭 손 메시가 물건 겉면 안에 들어간 점을 세어(편집 모드 검사, _session_drafts/icon-weathering/new8/pose_audit/tool/pierce.cs.txt) 뚫림이 늘지 않는 가장 센 값으로.
        // 단단한 물건은 쥠을 올리면 손가락 끝이 파고들어 0 (엔진 쪽 손가락 굵기 판정이 장갑 메시보다 가늘어서 — 모델링 세션에 넘김). 가방·연료통은 2 (늘지 않음, 남은 뚫림은 소매 끝)
        foreach (var sq in new[] { "backpack", "bandage", "baseball_bat", "circuit_board", "dagger", "engine", "fuel", "grip_leather", "head_nails", "head_plate", "large_backpack", "metal", "navigation", "old_backpack", "pouch_leather", "wheel" }) Get(sq).Squeeze = 2f; // Get: 행이 없는 아이템(가죽 손잡이·못·철판)은 기본 손바닥 행을 만든다
        foreach (var sq in new[] { "leather" }) Get(sq).Squeeze = 0.5f;
        // 나머지는 0 (기본값). 왼손 손전등도 0
    }

    // 왼손 손전등: 손등이 위로 오게 위에서 감아쥔다. 렌즈(+z)가 새끼손가락 쪽으로 나오도록 손잡이 축을 뒤집고, 버튼(+y)은 손가락 쪽
    public static readonly HeldSpec LeftFlashlight = Power(HoldPose.Forward, new Vector3(0, 0.028f, -0.01f), Vector3.back, Vector3.up, 0.02f);

    public static HeldSpec Get(string id)
    {
        if (id != null && specs.TryGetValue(id, out var s)) return s;
        // 모르는 아이템은 손바닥에 올린다
        var spec = Palm(0.7f);
        if (id != null) specs[id] = spec;
        return spec;
    }

    // 손에 든 모델(ItemVisuals.Build를 마친 것)에 맞춘 쥐는 법. 코드 모델이면 spec 그대로 (표의 수치를 쓴다).
    // Tripo 모델이면 복사본: 프리팹의 marker 빈 물체(GripPoint, 왼손 손전등은 GripPointL)가 있으면 그 자리 = Point, 앞(+z) = Axis, 위(+y) = Second,
    // 크기 x = Radius (만드는 곳: GameSceneBuilder.TripoItems.cs, 새 메시의 단면에서 잰다). 축의 방향(+/−)은 표를 따른다: 표시를 거꾸로 세워도 물건이 뒤집히지 않게.
    // Hide는 비운다: 자식 순서로 감추는데 Tripo 모델은 자식 순서가 다르다. 공용 표(LeftFlashlight 등)는 고치지 않는다
    public static HeldSpec Fit(HeldSpec spec, Transform model, string marker = "GripPoint")
    {
        if (spec == null || model == null || !ItemVisuals.IsTripo(model)) return spec;
        var s = spec.Clone();
        s.Hide = null;
        var g = model.Find(marker);
        if (g == null) return s;
        var rot = Quaternion.Inverse(model.rotation) * g.rotation;
        s.Point = g.parent == model ? g.localPosition : model.InverseTransformPoint(g.position);
        s.Axis = rot * Vector3.forward;
        s.Second = rot * Vector3.up;
        if (Vector3.Dot(s.Axis, spec.Axis) < 0) s.Axis = -s.Axis;
        if (Vector3.Dot(s.Second, spec.Second) < 0) s.Second = -s.Second;
        float ms = Mathf.Max(1e-6f, Mathf.Abs(model.lossyScale.x));
        s.Radius = Mathf.Abs(g.lossyScale.x) / ms;
        return s;
    }
}
