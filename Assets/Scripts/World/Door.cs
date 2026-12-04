using System.Collections.Generic;
using UnityEngine;

// 경첩 문. 이 오브젝트가 경첩 위치이고, 자식에 문짝이 있다. 닫힌 문은 좀비 길을 막는다.
// 열고 닫을 때 문틀 위에서 문 종류(나무·철·황금)에 맞는 부스러기가 떨어진다 (Vfx.DoorDebris)
public class Door : Interactable
{
    public static readonly List<Door> All = new List<Door>();

    public float openAngle = 100f;
    // 여닫는 데 걸리는 느낌 (SmoothDamp 시간, 2026-12-03 사용자 "너무 휙휙 빠르다" → 천천히 가속했다가 멈춘다. 약 1.2초)
    public float smoothTime = 0.38f;
    const float BurstSmoothTime = 0.1f; // 감염자가 부수고 들어올 때만 확 열린다
    float angVel, burstUntil;

    Quaternion closedRotation;
    float angle, targetAngle;
    bool closing; // 닫는 중: 문짝이 문틀에 닿을 때 쿵 소리를 한 번 낸다
    Transform leaf;
    Vfx.DoorKind kind = Vfx.DoorKind.Wood;
    float leafWidth = 1.3f, leafHeight = 2.25f;

    public bool IsOpen => Mathf.Abs(targetAngle) > 1f;
    public Vfx.DoorKind Kind => kind; // 나무·철·황금 (감염자가 두드리고 부수는 소리를 고를 때)
    // 문짝 가운데 (경첩이 아니라): 감염자가 문 앞에 붙었는지 볼 때 쓴다
    public Vector3 LeafCenter => transform.TransformPoint(new Vector3(leafWidth * 0.5f, 1f, 0));
    // 닫힌 문의 앞쪽 방향 (문틀 기준, OpenAwayFrom과 같은 축)
    public Vector3 Normal => transform.parent != null ? transform.parent.forward : Vector3.forward;

    public override string Prompt => IsOpen ? "문 닫기" : "문 열기";
    // 조준 설명 줄 (Tip이 켜져 있을 때 [F] 안내 아래에 흐리게)
    public override string Info => "닫으면 감염자의 길을 막는다 · 여닫으면 소리가 난다";

    void Awake()
    {
        closedRotation = transform.localRotation;
        leaf = transform.Find("Leaf");
        if (leaf != null)
        {
            leafWidth = leaf.localPosition.x * 2f;
            leafHeight = leaf.localPosition.y * 2f;
            var r = leaf.GetComponent<Renderer>();
            string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "";
            kind = mat.Contains("Gold") ? Vfx.DoorKind.Gold : mat.Contains("Wood") ? Vfx.DoorKind.Wood : Vfx.DoorKind.Steel;
            AddHinges();
        }
    }

    // 경첩 셋 (2026-12-03 점검: 문짝이 아무것도 없는 모서리를 축으로 돌았다). 축의 둥근 마디는 문과 함께 돌고(둥글어서 그대로 보인다),
    // 문짝 쪽 판은 문짝 양면에, 문틀 쪽 판은 문틀(부모)에 붙여 돌지 않게 한다. 씬은 그대로 두고 실행할 때 붙인다
    void AddHinges()
    {
        var mf = leaf.GetComponent<MeshFilter>();
        float t = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size.z : 0.06f;
        var metal = RuntimeVisuals.Mat(kind == Vfx.DoorKind.Gold ? new Color(0.42f, 0.33f, 0.12f) : new Color(0.13f, 0.12f, 0.11f), 0.45f, 0.7f);
        float[] heights = { 0.12f, 0.5f, 0.88f };
        foreach (float k in heights)
        {
            float y = leafHeight * k;
            HingePart(PrimitiveType.Cylinder, transform, new Vector3(0f, y, 0f), new Vector3(0.034f, 0.065f, 0.034f), metal);   // 마디 (높이 13 cm)
            foreach (float side in new[] { 1f, -1f })
            {
                HingePart(PrimitiveType.Cube, transform, new Vector3(0.065f, y, side * (t * 0.5f + 0.003f)), new Vector3(0.11f, 0.09f, 0.005f), metal); // 문짝 판
                var frame = HingePart(PrimitiveType.Cube, transform, new Vector3(-0.045f, y, side * (t * 0.5f + 0.003f)), new Vector3(0.07f, 0.09f, 0.005f), metal);
                if (transform.parent != null) frame.SetParent(transform.parent, true); // 문틀 판은 돌지 않는다
            }
        }
    }

    static Transform HingePart(PrimitiveType type, Transform parent, Vector3 local, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = "Hinge";
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    // 문틀 위 모서리에서 부스러기가 떨어진다
    void Debris(float strength)
    {
        var a = transform.TransformPoint(new Vector3(0, leafHeight, 0));
        var b = transform.TransformPoint(new Vector3(leafWidth, leafHeight, 0));
        Vfx.DoorDebris(kind, a, b, transform.forward, strength);
    }
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public override void Interact(PlayerInteractor player)
    {
        closing = IsOpen;
        if (IsOpen) targetAngle = 0;
        else OpenAwayFrom(player.transform.position);
        // 열 때는 삐걱, 닫을 때는 작은 삐걱 뒤에 문틀에 닿는 쿵 (Update)
        ProceduralAudio.PlayAt(ProceduralAudio.Creak(), transform.position, closing ? 0.4f : 0.6f, Random.Range(0.85f, 1.15f));
        PlayerController.Instance.MakeNoise(0.6f);
        Debris(1f);
    }

    // 문짝은 +X 방향으로 뻗어 있다. 상대가 있는 쪽의 반대로 연다
    public void OpenAwayFrom(Vector3 position)
    {
        float side = Vector3.Dot(position - transform.position, transform.parent != null ? transform.parent.forward : Vector3.forward);
        targetAngle = side > 0 ? openAngle : -openAngle;
    }

    // 좀비가 문을 부수고 들어올 때
    public void ForceOpen(Vector3 from)
    {
        OpenAwayFrom(from);
        closing = false;
        burstUntil = Time.time + 0.6f; // 예전에는 speed를 8로 바꾼 채 두어, 한 번 부서진 문은 그 뒤로 늘 빨리 여닫혔다
        // 나무 문은 쪼개지며 벌컥 열리는 녹음 (Action/door_break, 12-03). 철문이거나 녹음이 없으면 예전 문 쾅 소리
        var burst = kind == Vfx.DoorKind.Wood ? EffectAudio.Action("door_break") : null;
        if (burst != null) ProceduralAudio.PlayAt(burst, LeafCenter, 1f, Random.Range(0.94f, 1.04f));
        else ProceduralAudio.PlayAt(ProceduralAudio.DoorSlam(), transform.position, 1f, 0.8f);
        Debris(2.2f);
    }

    void Update()
    {
        angle = Mathf.SmoothDamp(angle, targetAngle, ref angVel, Time.time < burstUntil ? BurstSmoothTime : smoothTime);
        transform.localRotation = closedRotation * Quaternion.Euler(0, angle, 0);
        if (closing && Mathf.Abs(angle) < 2f)
        {
            closing = false;
            ProceduralAudio.PlayAt(ProceduralAudio.DoorSlam(), transform.position, 0.45f, Random.Range(1.05f, 1.2f));
        }
    }
}
