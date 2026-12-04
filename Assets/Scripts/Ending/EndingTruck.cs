using System.Collections.Generic;
using UnityEngine;

// 탈출 엔딩의 트럭 (2026-12-04). 도시 트럭 정비소의 고친 트럭(TruckSite)을 그대로 쓰되, 겉모습만 엔딩용 모델로 바꾼다:
// 같은 Tripo 트럭(q3)을 Blender에서 고친 판 — 보닛을 닫고, 양쪽 문을 떼어 따로 여닫게 했다 (Resources/Ending/pickup_truck_01_ending).
// 문은 앞쪽 가장자리(경첩)를 축으로 바깥으로 열린다. 운전석은 왼쪽(트럭 로컬 -x, 한국 차).
// 달릴 때: 바퀴가 구르고 앞바퀴가 꺾이며, 엔진 소리(발전기 웅웅거림을 낮춰 쓴 것)가 속도에 맞춰 오르내리고, 배기구에서 연기가 나고, 미등이 켜진다.
// 받침목은 감추고 연료통 깔판은 마당에 남긴다. 콜라이더는 끈다 (연출: 땅 높이를 잴 때 자기 몸에 맞지 않게)
public class EndingTruck : MonoBehaviour
{
    public static EndingTruck Instance { get; private set; }

    const string ModelPath = "Ending/pickup_truck_01_ending";
    // 운전석 안과 바퀴 (2026-12-04 2차, 사용자 "트럭 외부·내부 모델링이 필요, 모션과 모델링이 맞지 않는다"):
    // Blender에서 만든 계기판·계기 셋·운전대·열쇠·긴 의자·페달·기어·문 안쪽 판(팔걸이·당김 손잡이·창 손잡이)과 고무 타이어·강철 휠.
    // 프리팹의 좌표 = 트럭 로컬 (운전석 -x 기준). 운전석이 +x면 좌우를 뒤집는다
    const string PartsPath = "Ending/pickup_truck_01_ending_parts";
    // Blender에서 만든 자리 (트럭 로컬, 운전석 -x 기준: x는 Side를 곱해 쓴다)
    static readonly Vector3 PartWheelCenter = new Vector3(0.42f, 1.63f, 0.48f);
    static readonly Vector3 PartWheelAxis = new Vector3(0f, 0.783f, -0.622f); // 운전대 판이 운전자 쪽을 보는 방향
    const float PartWheelRadius = 0.19f;
    static readonly Vector3 PartKeyHead = new Vector3(0.22f, 1.38f, 0.79f);
    static readonly Vector3 PartPull = new Vector3(0.68f, 1.43f, 0.62f);      // 운전석 문 안쪽 당김 손잡이 (닫힌 문)
    static readonly Vector3 PartSeatEye = new Vector3(0.42f, 1.97f, 0.12f);   // 방석 윗면 1.28 + 앉은 눈 높이
    const float WheelRadius = 0.42f;

    public Transform DoorPivot { get; private set; }      // 운전석 문 경첩
    public Transform PassengerPivot { get; private set; } // 조수석 문 경첩
    public float Side { get; private set; } = -1f;        // 운전석 쪽 (트럭 로컬 x의 부호)
    public Bounds DoorClosed { get; private set; }        // 닫힌 운전석 문 (트럭 로컬)
    public Bounds BodyLocal { get; private set; }         // 몸통 (트럭 로컬)
    public Vector3 HandleLocal { get; private set; }      // 바깥 손잡이 (트럭 로컬)
    public Vector3 GripInPivot { get; private set; }      // 문 안쪽 손잡이 (경첩 로컬: 문과 함께 돈다)
    public Vector3 SeatEyeLocal { get; private set; }     // 운전석에 앉은 눈 (트럭 로컬)
    public Vector3 IgnitionLocal { get; private set; }    // 열쇠 (트럭 로컬)
    public Vector3 WheelCenterLocal { get; private set; } // 운전대 가운데 (트럭 로컬)
    public bool HasModel { get; private set; }
    public bool HasInterior { get; private set; }
    public Vector3 WheelAxisLocal => PartWheelAxis;   // 운전대 축 (트럭 로컬, 운전자 쪽)
    public float SteeringRadius => PartWheelRadius;
    Transform steeringT, keyT;
    Quaternion steeringRest, keyRest; // 트럭 기준 처음 회전
    Material gaugeMat;
    float wheelTurn;
    public float Speed { get; private set; }

    float doorAngle, passengerAngle, rearZ = -3f;
    Transform driverDoorT, passengerDoorT;
    readonly List<Transform> wheels = new List<Transform>();
    readonly List<Quaternion> wheelRest = new List<Quaternion>();
    readonly List<bool> wheelFront = new List<bool>();
    float wheelSpin, steer;
    AudioSource engine;
    float engineLevel, engineTarget, throttle, smokeTimer, master = 1f;
    Light tailLight, beamL, beamR;
    readonly List<Renderer> tailLamps = new List<Renderer>();
    Material tailMat;
    float brake;
    Vector3 exhaustLocal;

    // 운전석 문 각도 (도): 0 = 닫힘, + = 바깥으로 열림
    public float DoorAngle
    {
        get => doorAngle;
        set
        {
            doorAngle = value;
            if (DoorPivot != null) DoorPivot.localRotation = Quaternion.Euler(0, Side < 0 ? value : -value, 0);
        }
    }

    // 트럭(TruckSite) 하나를 엔딩 트럭으로 바꾼다. 이미 바꿨으면 그것을 돌려준다. 엔딩 모델이 없으면 null (예전 모습 그대로)
    public static EndingTruck Prepare(TruckSite site)
    {
        if (site == null) return null;
        var et = site.GetComponent<EndingTruck>();
        if (et != null) return et;
        et = site.gameObject.AddComponent<EndingTruck>();
        et.Build(site);
        Instance = et;
        return et;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Build(TruckSite site)
    {
        var root = transform;
        site.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var n in GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true)) n.enabled = false;

        // 받침목은 감춘다 (바퀴가 땅에 닿아 있다). 연료통 깔판은 마당에 남는다
        foreach (Transform c in root)
        {
            if (c.name == "Crib") c.gameObject.SetActive(false);
        }
        var pallet = root.Find("Pallet");
        if (pallet != null) pallet.SetParent(root.parent, true);

        // 바퀴: 수리 부품 '바퀴' (다 고쳤으니 모두 켜져 있다)
        foreach (var part in site.parts)
        {
            if (part == null || part.id != "wheel" || part.pieces == null) continue;
            foreach (var w in part.pieces)
            {
                if (w == null) continue;
                w.SetActive(true);
                wheels.Add(w.transform);
                wheelRest.Add(w.transform.localRotation);
                wheelFront.Add(w.transform.localPosition.z > 0);
            }
        }

        // 몸통 겉모습: Tripo 트럭 LOD 묶음 대신 엔딩 모델 (같은 자리·크기: 판 하나처럼 LOD 묶음 아래에 놓는다)
        var holder = root.Find("Tripo_pickup_truck_01");
        Transform model = null;
        if (holder != null)
            foreach (var lg in holder.GetComponentsInChildren<LODGroup>(true)) { model = lg.transform; break; }
        var prefab = Resources.Load<GameObject>(ModelPath);
        Material paint = null;
        if (model != null)
        {
            // 가장 좋은 판의 재질 (q3이 꺼져 있어도 찾는다)
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.sharedMaterial == null) continue;
                if (paint == null || r.sharedMaterial.name.Contains("_q3")) paint = r.sharedMaterial;
            }
        }
        if (prefab != null && model != null)
        {
            var q = model.GetComponent<QualityLod>(); if (q != null) Destroy(q);
            var lod = model.GetComponent<LODGroup>(); if (lod != null) lod.enabled = false;
            foreach (Transform c in model) c.gameObject.SetActive(false);
            var inst = Instantiate(prefab, model, false);
            inst.name = "EndingModel";
            inst.SetActive(true);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (paint != null)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = paint;
                    r.sharedMaterials = mats;
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            var bodyT = Find(inst.transform, "Body");
            BodyLocal = LocalBounds(bodyT, Vector3.zero);
            if (BodyLocal.size.sqrMagnitude < 0.01f) BodyLocal = new Bounds(new Vector3(0, 1.3f, -0.1f), new Vector3(2.0f, 2.1f, 6.0f));
            rearZ = RearZ(bodyT, BodyLocal.min.y + BodyLocal.size.y * 0.3f, BodyLocal.min.z);
            var doorN = Find(inst.transform, "Door_NegY");
            var doorP = Find(inst.transform, "Door_PosY");
            var bn = LocalBounds(doorN, Vector3.zero);
            var bp = LocalBounds(doorP, Vector3.zero);
            // 운전석 = 트럭 로컬 -x 쪽 문
            Transform driver = bn.center.x < bp.center.x ? doorN : doorP, passenger = driver == doorN ? doorP : doorN;
            var bd = driver == doorN ? bn : bp;
            var bpass = driver == doorN ? bp : bn;
            DoorClosed = bd;
            Side = Mathf.Sign(bd.center.x);
            if (Side == 0) Side = -1;
            driverDoorT = driver; passengerDoorT = passenger;
            DoorPivot = MakePivot("DriverDoorPivot", driver, bd, Side);
            PassengerPivot = MakePivot("PassengerDoorPivot", passenger, bpass, -Side);
            HasModel = driver != null && passenger != null;
            // 덧댄 철판은 엔딩 몸통(q3에서 고친 것)에 맞춘 벌로 고정한다 (TruckPlates)
            var plateTiers = site.GetComponent<TruckPlateTiers>();
            if (plateTiers != null) { plateTiers.Forced = 3; plateTiers.Show(true); }
            // 문 위의 덧댄 철판(다 고치면 보이는 것)은 문과 함께 움직인다
            foreach (var go in site.whenComplete)
            {
                if (go == null || go.GetComponent<Light>() != null || go.name.StartsWith("Headlight")) continue;
                var lp = root.InverseTransformPoint(go.transform.position);
                var grown = bd; grown.Expand(new Vector3(0.3f, 0.1f, 0.05f));
                if (grown.Contains(lp) && driver != null) go.transform.SetParent(driver, true);
                var grownP = bpass; grownP.Expand(new Vector3(0.3f, 0.1f, 0.05f));
                if (grownP.Contains(lp) && passenger != null) go.transform.SetParent(passenger, true);
            }
        }
        else
        {
            Debug.LogWarning("[EndingTruck] 엔딩 트럭 모델(Resources/" + ModelPath + ") 또는 Tripo 트럭이 없어 예전 모습으로 연출합니다.");
            BodyLocal = new Bounds(new Vector3(0, 1.3f, -0.1f), new Vector3(2.0f, 2.1f, 6.0f));
            DoorClosed = new Bounds(new Vector3(-0.95f, 1.05f, 0.23f), new Vector3(0.1f, 1.1f, 1.34f));
            Side = -1;
        }

        // 사람 기준 자리: 손잡이·안쪽 손잡이·운전석 눈·열쇠·운전대 (문과 몸통 크기에서 잰다)
        var d = DoorClosed;
        float outerX = Side < 0 ? d.min.x : d.max.x;
        HandleLocal = new Vector3(outerX + Side * 0.025f, d.min.y + d.size.y * 0.78f, d.min.z + d.size.z * 0.19f);
        // 안에서 문을 당겨 닫을 때 잡는 곳: 문 안쪽 손잡이 자리 (윗턱에서 12 cm 아래, 경첩에서 30 cm). 앉은 채 몸을 내밀면 손이 닿는다
        var grip = new Vector3(outerX - Side * 0.09f, d.max.y - 0.12f, d.max.z - 0.30f);
        GripInPivot = DoorPivot != null ? DoorPivot.InverseTransformPoint(root.TransformPoint(grip)) : grip;
        SeatEyeLocal = new Vector3(Side * 0.44f, d.max.y + 0.58f, d.center.z - 0.12f);
        WheelCenterLocal = new Vector3(Side * 0.44f, d.max.y + 0.22f, d.max.z - 0.28f);
        IgnitionLocal = new Vector3(Side * 0.16f, d.max.y + 0.12f, d.max.z - 0.22f);
        BuildParts();
        if (HasInterior)
        {
            // 만든 운전석 안의 실제 자리로 (손이 허공을 잡지 않게)
            WheelCenterLocal = Flip(PartWheelCenter);
            IgnitionLocal = Flip(PartKeyHead);
            SeatEyeLocal = Flip(PartSeatEye);
            if (DoorPivot != null) GripInPivot = DoorPivot.InverseTransformPoint(root.TransformPoint(Flip(PartPull)));
        }

        // 미등: 짐칸 뒤 양쪽 모서리의 붉은 등 (Tripo 그림에는 등이 칠해져 있을 뿐이라 빛나는 판을 붙인다)
        var b = BodyLocal;
        tailMat = MakeGlow(new Color(1f, 0.08f, 0.04f));
        foreach (var sx in new[] { -1f, 1f })
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(lamp.GetComponent<Collider>());
            lamp.name = "EndingTailLamp";
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(b.center.x + sx * (b.extents.x - 0.07f), b.min.y + b.size.y * 0.405f, rearZ + 0.01f);
            lamp.transform.localScale = new Vector3(0.09f, 0.15f, 0.025f);
            var r = lamp.GetComponent<Renderer>();
            r.sharedMaterial = tailMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tailLamps.Add(r);
        }
        tailLight = new GameObject("EndingTailLight").AddComponent<Light>();
        tailLight.transform.SetParent(root, false);
        tailLight.transform.localPosition = new Vector3(b.center.x, b.min.y + b.size.y * 0.4f, rearZ - 0.35f);
        tailLight.type = LightType.Point;
        tailLight.color = new Color(1f, 0.1f, 0.05f);
        tailLight.range = 7f;
        tailLight.intensity = 0f;
        tailLight.shadows = LightShadows.None;

        // 전조등: 다 고치면 켜지는 가운데 빛 하나를 양쪽 둘로 (멀리까지, 길을 쓸고 간다)
        Light center = null;
        foreach (var l in GetComponentsInChildren<Light>(true)) if (l.type == LightType.Spot && l.name == "HeadlightBeam") center = l;
        if (center != null)
        {
            center.gameObject.SetActive(true);
            center.intensity = 0f;
            foreach (var sx in new[] { -1f, 1f })
            {
                var lg = Instantiate(center.gameObject, root).GetComponent<Light>();
                lg.name = "EndingBeam";
                lg.transform.localPosition = center.transform.localPosition + new Vector3(sx * 0.62f, 0, 0);
                lg.transform.localRotation = Quaternion.Euler(6f, sx * 3f, 0);
                lg.range = 38f;
                lg.spotAngle = 58f;
                lg.innerSpotAngle = 22f;
                lg.intensity = 0f;
                lg.shadows = sx < 0 ? LightShadows.Soft : LightShadows.None;
                if (sx < 0) beamL = lg; else beamR = lg;
            }
        }
        foreach (var go in site.whenComplete) if (go != null && go.name == "HeadlightOn") go.SetActive(true);

        // 배기구: 코드 트럭의 Exhaust 자리 (Tripo 짐칸이 더 길면 그 끝으로)
        var ex = root.Find("Exhaust");
        exhaustLocal = ex != null ? ex.localPosition : new Vector3(0.6f, 0.5f, -2.55f);
        exhaustLocal.z = Mathf.Min(exhaustLocal.z, b.min.z + 0.15f);

        // 엔진 소리: 발전기 웅웅거림(World/gen_rumble_loop)을 낮게 깔아 낡은 디젤 공회전처럼. 없으면 합성 우르릉
        engine = gameObject.AddComponent<AudioSource>(); // 종류 음량은 Update에서 직접 곱한다 (끝날 때 줄임과 겹치지 않게)
        engine.clip = EffectAudio.World("gen_rumble_loop") ?? ProceduralAudio.Rumble();
        engine.loop = true;
        engine.spatialBlend = 1f;
        engine.rolloffMode = AudioRolloffMode.Linear;
        engine.minDistance = 4f;
        engine.maxDistance = 130f;
        engine.dopplerLevel = 0f;
        engine.volume = 0f;
        engine.playOnAwake = false;
    }

    Vector3 Flip(Vector3 v) => new Vector3(Side * v.x, v.y, v.z); // 운전석 쪽으로 (Blender는 운전석 -x 기준, x 값은 그 크기)

    // 운전석 안·바퀴 부품을 붙인다 (없으면 예전처럼)
    void BuildParts()
    {
        var prefab = Resources.Load<GameObject>(PartsPath);
        if (prefab == null) { Debug.LogWarning("[EndingTruck] 운전석 안 부품(Resources/" + PartsPath + ")이 없습니다."); return; }
        var parts = Instantiate(prefab, transform, false);
        parts.name = "EndingParts";
        if (Side > 0) parts.transform.localScale = new Vector3(-1f, 1f, 1f); // 운전석이 +x 쪽이면 좌우를 뒤집는다
        foreach (var r in parts.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) ms[i] = PartMat(ms[i] != null ? ms[i].name : "");
            r.sharedMaterials = ms;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        // 바퀴: 코드 원통(타이어·휠·허브) 대신 고무 타이어·강철 휠. 바퀴 묶음 아래에 두어 함께 구르고 꺾인다 (바깥쪽이 차 밖을 보게)
        var proto = Find(parts.transform, "TruckWheel");
        if (proto != null)
        {
            var rel = Quaternion.Inverse(parts.transform.rotation) * proto.rotation;
            var scl = proto.lossyScale; scl = new Vector3(Mathf.Abs(scl.x), Mathf.Abs(scl.y), Mathf.Abs(scl.z));
            var ps = parts.transform.lossyScale; scl = new Vector3(scl.x / Mathf.Abs(ps.x), scl.y / Mathf.Abs(ps.y), scl.z / Mathf.Abs(ps.z));
            foreach (var w in wheels)
            {
                if (w == null) continue;
                foreach (var r in w.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                var cw = Instantiate(proto.gameObject, w, false);
                cw.name = "EndingWheel";
                cw.transform.localPosition = Vector3.zero;
                cw.transform.localRotation = (w.localPosition.x < 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity) * rel;
                cw.transform.localScale = scl;
            }
            Destroy(proto.gameObject);
        }
        foreach (var n in new[] { "MarkX", "MarkY", "MarkZ" }) { var m = Find(parts.transform, n); if (m != null) Destroy(m.gameObject); }
        // 문 안쪽 판은 문과 함께 돈다
        var inD = Find(parts.transform, "DoorInnerDriver");
        var inP = Find(parts.transform, "DoorInnerPassenger");
        if (inD != null && driverDoorT != null) inD.SetParent(driverDoorT, true);
        if (inP != null && passengerDoorT != null) inP.SetParent(passengerDoorT, true);
        steeringT = Find(parts.transform, "SteeringWheel");
        keyT = Find(parts.transform, "Key");
        if (steeringT != null) steeringRest = Quaternion.Inverse(transform.rotation) * steeringT.rotation;
        if (keyT != null) keyRest = Quaternion.Inverse(transform.rotation) * keyT.rotation;
        var g = Find(parts.transform, "GaugeFaces");
        if (g != null)
        {
            var gr = g.GetComponent<Renderer>();
            gaugeMat = MakeGlow(new Color(1f, 0.86f, 0.62f));
            gaugeMat.SetColor("_BaseColor", new Color(0.32f, 0.3f, 0.26f));
            if (gr != null) gr.sharedMaterial = gaugeMat;
        }
        HasInterior = steeringT != null;
        Debug.Log($"[EndingTruck] 운전석 안 부품 붙임 (운전석 쪽 {(Side < 0 ? "-x" : "+x")}, 운전대 {steeringT != null}, 열쇠 {keyT != null}, 바퀴 {wheels.Count})");
    }

    static readonly Dictionary<string, Material> partMats = new Dictionary<string, Material>();
    static Material PartMat(string name)
    {
        string k = name.Replace(" (Instance)", "");
        int cut = k.IndexOf('.'); if (cut > 0) k = k.Substring(0, cut);
        if (partMats.TryGetValue(k, out var m) && m != null) return m;
        if (k.EndsWith("Dash")) m = RuntimeVisuals.Mat(new Color(0.12f, 0.15f, 0.19f), 0.35f, 0.35f);       // 차체 색 칠한 쇠 계기판
        else if (k.EndsWith("Vinyl")) m = RuntimeVisuals.Mat(new Color(0.19f, 0.11f, 0.07f), 0.45f);         // 낡은 갈색 비닐 의자·문 판
        else if (k.EndsWith("Rubber")) m = RuntimeVisuals.Mat(new Color(0.035f, 0.035f, 0.035f), 0.18f);     // 고무 (타이어·매트·페달)
        else if (k.EndsWith("Chrome")) m = RuntimeVisuals.Mat(new Color(0.62f, 0.62f, 0.64f), 0.78f, 0.9f);   // 크롬 (테두리·손잡이·볼트)
        else if (k.EndsWith("Bakelite")) m = RuntimeVisuals.Mat(new Color(0.04f, 0.035f, 0.03f), 0.62f);      // 검은 운전대·손잡이
        else if (k.EndsWith("Needle")) m = RuntimeVisuals.Mat(new Color(0.75f, 0.14f, 0.09f), 0.4f);
        else if (k.EndsWith("Fabric")) m = RuntimeVisuals.Mat(new Color(0.2f, 0.18f, 0.16f), 0.1f);
        else if (k.EndsWith("RimPaint")) m = RuntimeVisuals.Mat(new Color(0.36f, 0.34f, 0.3f), 0.35f, 0.45f); // 회색 칠 강철 휠
        else if (k.EndsWith("Gauge")) m = RuntimeVisuals.Mat(new Color(0.75f, 0.7f, 0.58f), 0.3f);
        else m = RuntimeVisuals.Mat(new Color(0.12f, 0.12f, 0.12f), 0.3f);
        partMats[k] = m;
        return m;
    }

    // 열쇠를 돌린다 (도, 운전자가 볼 때 시계 방향 +)
    public void TurnKey(float deg)
    {
        if (keyT == null) return;
        var axis = transform.forward;
        keyT.rotation = Quaternion.AngleAxis(deg, axis) * transform.rotation * keyRest;
    }

    // 계기판 불빛 (0 꺼짐 ~ 1 켜짐)
    public void SetDash(float k)
    {
        if (gaugeMat != null) gaugeMat.SetColor("_BaseColor", Color.Lerp(new Color(0.32f, 0.3f, 0.26f), new Color(1f, 0.86f, 0.62f) * 1.6f, Mathf.Clamp01(k)));
    }

    // 운전대를 돌린다 (도, 운전자가 볼 때 시계 방향 +)
    void SteerWheel(float deg)
    {
        if (steeringT == null) return;
        var axis = transform.TransformDirection(PartWheelAxis);
        steeringT.rotation = Quaternion.AngleAxis(-deg, axis) * transform.rotation * steeringRest;
    }

    static Transform Find(Transform t, string name)
    {
        foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
        return null;
    }

    // 메시 꼭짓점을 트럭 로컬로 옮겨 잰 상자 (오른쪽으로 돈 트럭에서도 정확하다)
    Bounds LocalBounds(Transform t, Vector3 fallback)
    {
        if (t == null) return new Bounds(fallback, Vector3.zero);
        var mf = t.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return new Bounds(transform.InverseTransformPoint(t.position), Vector3.zero);
        var vs = mf.sharedMesh.vertices;
        var b = new Bounds(transform.InverseTransformPoint(t.TransformPoint(vs[0])), Vector3.zero);
        for (int i = 1; i < vs.Length; i++) b.Encapsulate(transform.InverseTransformPoint(t.TransformPoint(vs[i])));
        return b;
    }

    // 범퍼보다 위(minY 위)의 몸통에서 가장 뒤 (미등을 붙일 짐칸 뒷면)
    float RearZ(Transform t, float minY, float fallback)
    {
        if (t == null) return fallback;
        var mf = t.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return fallback;
        float z = float.MaxValue;
        foreach (var v in mf.sharedMesh.vertices)
        {
            var p = transform.InverseTransformPoint(t.TransformPoint(v));
            if (p.y > minY && p.z < z) z = p.z;
        }
        return z < float.MaxValue ? z : fallback;
    }

    // 문 앞쪽 가장자리(바깥 면) 세로선을 경첩으로: 피벗을 트럭 바로 아래에 두고 문을 그 아래로 옮긴다
    Transform MakePivot(string name, Transform door, Bounds b, float side)
    {
        if (door == null) return null;
        var p = new GameObject(name).transform;
        p.SetParent(transform, false);
        p.localPosition = new Vector3(side < 0 ? b.min.x + 0.03f : b.max.x - 0.03f, b.center.y, b.max.z - 0.03f);
        p.localRotation = Quaternion.identity;
        door.SetParent(p, true);
        return p;
    }

    static Material MakeGlow(Color c)
    {
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        Material m;
        if (sh != null)
        {
            m = new Material(sh) { name = "EndingGlow" };
            m.SetColor("_BaseColor", c * 0.15f);
        }
        else m = RuntimeVisuals.Mat(c * 0.15f, 0.5f);
        return m;
    }

    public void SetPassengerDoor(float angle)
    {
        passengerAngle = angle;
        if (PassengerPivot != null) PassengerPivot.localRotation = Quaternion.Euler(0, Side < 0 ? -angle : angle, 0);
    }

    // 시동: 크랭크·털털거림·으르렁 (Interact/truck_start, 4초) 뒤에 공회전이 이어진다
    public void StartEngine()
    {
        var c = EffectAudio.Interact("truck_start");
        if (c != null)
        {
            var src = ProceduralAudio.PlayAt(c, transform.position + transform.forward * 1.8f + Vector3.up, 0.95f, 1f, 0.6f, 60f);
            if (src != null) src.transform.SetParent(transform, true);
        }
        engineTarget = 0f;
        Invoke(nameof(BeginIdle), c != null ? 2.4f : 0.2f);
    }

    void BeginIdle()
    {
        if (engine == null) return;
        engineTarget = 1f;
        if (!engine.isPlaying) engine.Play();
    }

    // 전조등·미등 (0 꺼짐 ~ 1 켜짐)
    public void Lights(float k)
    {
        if (beamL != null) beamL.intensity = 16f * k;
        if (beamR != null) beamR.intensity = 13f * k;
        if (tailLight != null) tailLight.intensity = (0.9f + 2.2f * brake) * k;
        if (tailMat != null) tailMat.SetColor("_BaseColor", new Color(1f, 0.08f, 0.04f) * Mathf.Lerp(0.15f, 2.6f + 3f * brake, k));
    }

    float lightsOn;
    public void SetLights(float k) { lightsOn = k; Lights(k); }

    // 연출이 매 프레임 부른다: 속도(m/s)·앞바퀴 각도(도)·제동 (미등이 밝아진다)·가속 정도
    public void Drive(float dt, float speed, float steerDeg, bool braking, float throttleNow)
    {
        Speed = speed;
        steer = Mathf.MoveTowards(steer, steerDeg, dt * 90f);
        brake = Mathf.MoveTowards(brake, braking ? 1f : 0f, dt * 6f);
        throttle = Mathf.MoveTowards(throttle, throttleNow, dt * 2.5f);
        wheelSpin += speed / WheelRadius * Mathf.Rad2Deg * dt;
        for (int i = 0; i < wheels.Count; i++)
        {
            if (wheels[i] == null) continue;
            var turn = wheelFront[i] ? Quaternion.Euler(0, steer, 0) : Quaternion.identity;
            wheels[i].localRotation = turn * Quaternion.Euler(wheelSpin, 0, 0) * wheelRest[i];
        }
        Lights(lightsOn);
        wheelTurn = Mathf.Lerp(wheelTurn, steer * 9f, 1f - Mathf.Exp(-dt * 6f)); // 운전대는 앞바퀴의 약 9배
        SteerWheel(wheelTurn);
        // 배기 연기: 서 있을 때는 드문드문, 밟을 때 짙게
        smokeTimer -= dt;
        if (engine != null && engine.isPlaying && smokeTimer <= 0f)
        {
            smokeTimer = Mathf.Lerp(0.22f, 0.07f, throttle);
            var p = transform.TransformPoint(exhaustLocal);
            var vel = -transform.forward * (0.6f + throttle * 0.8f) + Vector3.up * 0.25f + Random.insideUnitSphere * 0.15f;
            Vfx.Smoke(p, vel, Random.Range(1.4f, 2.4f), Random.Range(0.25f, 0.45f) * (1f + throttle), Mathf.Lerp(0.18f, 0.38f, throttle), 0.35f);
        }
    }

    void Update()
    {
        if (engine == null) return;
        engineLevel = Mathf.MoveTowards(engineLevel, engineTarget, Time.deltaTime * 1.5f);
        engine.volume = engineLevel * (0.55f + 0.35f * throttle) * master * GameSettings.CategoryVolume(SoundCategory.Effects);
        engine.pitch = 0.62f + Mathf.Min(Speed, 14f) * 0.034f + throttle * 0.12f;
    }

    // 엔진·불빛을 서서히 끈다 (끝 화면으로 넘어갈 때)
    public float Master => master;
    public void SetMaster(float v) => master = Mathf.Clamp01(v);
}
