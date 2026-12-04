using System.Collections.Generic;
using UnityEngine;

// 아이템 모델을 어디에 쓰는가 (ItemVisuals.Build). Tripo 모델만 쓰는 곳에 따라 다르게 놓는다: 바닥은 품질별 판(QualityLod), 손·아이콘은 늘 가장 좋은 판(q3)
public enum ItemUse { World, Held, Icon }

// Tripo 아이템 모델 (2026-11-28, 설계: Docs/맵모델링_미리보기/21_아이템_재모델링/조사/설계_종합.md). 아이템을 하나씩 코드 모델에서 Tripo 모델로 바꾼다.
// Resources/Items/{id}.prefab이 있으면 그 자식들을 아이템 뿌리 바로 아래에 같은 이름으로 복사하고, 없으면(또는 꺼 두면) 코드 모델을 예전 그대로 만든다.
// 프리팹은 GameSceneBuilder.TripoItems.cs가 만든다 (아이템 폴더의 스테이징 프리팹 → 사진 통과 뒤 ItPublish가 Resources/Items로 낸다). 프리팹 짜임:
//   Model                 크기 k(균일)·자리 옮김, LODGroup + QualityLod, 자식 q3·q2·q1·q0 = 판 메시
//   Spout/Cap             연료통 뚜껑 (붓기에서 이름으로 감춘다, Generator.Pour.SetCapVisible)
//   LightTip · SpoutTip · LabelBand · NeckPlug · GripPoint · GripPointL   빈 표시 (아이템 좌표, m)
//   GripShapes/Cube*·Cylinder*·Sphere*·Capsule*   손가락이 감는 모양 (HandRig.ShapesOf). 손에 들 때만 복사한다
//   WorldOnly/…           손에 들 때는 복사하지 않는 부품 (라이터 옆 부싯돌 WorldOnly/Flint: 다른 폴더 item_flint_stone의 모델, 2026-11-30)
//   HeldOnly/…            손에 들 때만 쓰는 모양 (2026-12-05 사용자 "고무줄은 손에 걸친 느낌", "옷도 중력을 받아 손에 걸쳐": 늘어진 고무줄·걸친 외투, 다른 폴더 item_<id>_held의 모델).
//                         있으면 손에 든 복사본에서는 Model을 끄고(지우지 않는다: IsTripo·HeldItems.Fit이 Model을 찾는다) HeldOnly를 보인다. 바닥·아이콘에는 복사하지 않는다
//   FlameTip · LabelPlate  라이터 불꽃 자리 (PlayerHands.AddLighterFlame), 구급상자 앞면 표지판 (Overlay)
// 자식 하나 안에서만 서로 가리켜야 한다: 자식을 따로 복사하므로 LODGroup·QualityLod가 다른 자식의 렌더러를 가리키면 복사본이 프리팹 원본을 가리킨다
public static partial class ItemVisuals
{
    // 끄면 모든 아이템이 코드 모델 (전후 비교 사진). ForceCode에 넣은 아이템만 코드 모델로도 할 수 있다 (아이템별 전후 비교)
    public static bool UseTripoItems = true;
    public static readonly HashSet<string> ForceCode = new HashSet<string>();
    public const string TripoModelChild = "Model";
    const string TripoFolder = "Items/";

    // 불러온 프리팹. 없다는 결과(null)도 기억한다: 프리팹이 없는 아이템은 Resources를 한 번만 찾는다 (ZombieLooks의 방망이와 같다).
    // 플레이를 시작하면 도메인을 다시 읽어 비워진다 (ProjectSettings/EditorSettings.asset 플레이 진입 옵션 0). 편집 모드에서 프리팹을 새로 만든 뒤에는 ClearTripoCache
    static readonly Dictionary<string, GameObject> tripoPrefabs = new Dictionary<string, GameObject>();

#if UNITY_EDITOR
    // 편집기 전용: 프리팹을 Resources 대신 이 함수로 찾는다 (Resources에 내기 전 스테이징 프리팹 미리보기, GameSceneBuilder.ItShots).
    // null을 돌려주면 그 아이템은 코드 모델. 바꾸면 불러 둔 것을 비운다. 다 쓰면 null로 되돌린다
    static System.Func<string, GameObject> prefabSource;
    public static System.Func<string, GameObject> PrefabSource
    {
        get => prefabSource;
        set { prefabSource = value; tripoPrefabs.Clear(); }
    }
#endif

    public static void ClearTripoCache() => tripoPrefabs.Clear();

    // 이 아이템의 Tripo 프리팹 (꺼 두었거나 없으면 null)
    public static GameObject TripoPrefab(string id)
    {
        if (!UseTripoItems || string.IsNullOrEmpty(id) || ForceCode.Contains(id)) return null;
        if (tripoPrefabs.TryGetValue(id, out var p)) return p;
#if UNITY_EDITOR
        p = prefabSource != null ? prefabSource(id) : Resources.Load<GameObject>(TripoFolder + id);
#else
        p = Resources.Load<GameObject>(TripoFolder + id);
#endif
        tripoPrefabs[id] = p;
        return p;
    }

    // Tripo 모델을 t 아래에 놓는다. 프리팹이 없으면 아무것도 만들지 않고 false (Build가 코드 모델을 만든다)
    public static bool TripoBuild(string id, Transform t, ItemUse use)
    {
        if (t == null) return false;
        var prefab = TripoPrefab(id);
        if (prefab == null) return false;
        bool held = use == ItemUse.Held;
        // 물: 투명 껍질·안의 물·라벨은 Tripo 메시로 만들 수 없어 코드 그대로 두고 뚜껑만 Tripo (아이콘의 진한 알파도 그대로)
        if (id == "water") PetBottle(t, false);
        bool heldAlt = held && prefab.transform.Find("HeldOnly") != null;
        foreach (Transform c in prefab.transform)
        {
            if (c.name == "GripShapes" && !held) continue; // 바닥·아이콘에는 손가락 모양이 필요 없다 (돌 165개)
            if (c.name == "WorldOnly" && held) continue;
            if (c.name == "HeldOnly" && !held) continue;
            var go = Object.Instantiate(c.gameObject, t, false);
            go.name = c.name;
            if (heldAlt && c.name == TripoModelChild) go.SetActive(false); // 손에서는 HeldOnly 모양만 보인다
        }
        Overlay(id, t);
        // 손·아이콘: 늘 매우 높음 판 하나만 (경계 상자·손가락 모양·아이콘 틀이 한 메시로 잡히고, 텍스처는 밉 제한을 받지 않는 q3 원본)
        if (use != ItemUse.World) SetTier(t, 3);
        // 손에 든 것은 그림자를 드리우지 않는다. PlayerHands.Attach는 켜진 렌더러만 끄므로 꺼져 있는 판까지 여기서 끈다
        if (held)
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return true;
    }

    // t 아래 모든 품질별 판 묶음(QualityLod)을 판 q 하나로 고정한다: QualityLod를 꺼서(품질을 바꿔도 다시 고르지 않는다) 판 q만 켜고, LOD 칸 넷을 모두 판 q로.
    // QualityLod가 '낮음'에서 쓰는 짜임과 같아 전체 설정 maximumLODLevel이 1이어도(칸 0을 건너뜀) 보인다. 지우지 않으므로 같은 프레임의 경계·렌더에 바로 맞고, 편집 모드에서도 된다
    public static void SetTier(Transform t, int q)
    {
        q = Mathf.Clamp(q, 0, 3);
        foreach (var ql in t.GetComponentsInChildren<QualityLod>(true))
        {
            ql.enabled = false;
            if (ql.tiers == null || ql.tiers.Length < 4 || ql.tiers[q] == null) continue;
            for (int i = 0; i < 4; i++)
                if (ql.tiers[i] != null) ql.tiers[i].gameObject.SetActive(i == q);
            var lg = ql.GetComponent<LODGroup>();
            if (lg == null) continue;
            var lods = new LOD[4];
            for (int l = 0; l < 4; l++)
                lods[l] = new LOD(ql.heights != null && ql.heights.Length > l ? ql.heights[l] : 0.0005f * (4 - l), new Renderer[] { ql.tiers[q] });
            lg.SetLODs(lods);
        }
    }

    // 프리팹 표시(빈 물체)의 자리 (root 좌표). 없으면 fallback = 코드 모델의 그 자리
    public static Vector3 Anchor(Transform root, string name, Vector3 fallback)
    {
        if (root == null) return fallback;
        var m = root.Find(name);
        if (m == null) return fallback;
        return m.parent == root ? m.localPosition : root.InverseTransformPoint(m.position);
    }

    // 이 아이템 뿌리 아래가 Tripo 모델인가 (코드 모델에는 'Model' 자식이 없다)
    public static bool IsTripo(Transform root) => root != null && root.Find(TripoModelChild) != null;

    // 라벨 띠 둘레 칸 수 (코드 모델과 같다). GameSceneBuilder.TripoItems가 띠 반지름을 정할 때 다각형 변이 안으로 들어가는 만큼(1/cos(π/n)) 키우는 데도 쓴다
    public static int LabelSegments(string id) => id == "canned_food" ? 36 : id == "battery" ? 28 : id == "bandage" ? 40 : 32;

    // 코드로 그리는 덧붙이기: 글씨 라벨(통조림·배터리·붕대 띠)과 연료통 목의 어두운 마개.
    // 라벨은 LabelBand 표시 아래 지름 1·높이 1 원통 (표시의 크기 = (2R, 높이, 2R), 위(+y) = 띠의 축, 원점 = 띠 아래 끝의 축 위).
    // 메시·재질은 코드 모델과 다른 이름으로 따로 둔다: ProcMesh.Tube와 TexMat은 이름으로만 기억해서, 같은 이름이면 먼저 만든 쪽 반지름·감는 비율이 다른 쪽에도 쓰인다
    // (코드 모델 Models.cs의 can_label·batt_label·roll_band는 그대로). 그림 함수는 같은 것을 쓴다
    static void Overlay(string id, Transform t)
    {
        var band = t.Find("LabelBand");
        if (band != null)
        {
            Material mat = null;
            switch (id)
            {
                case "canned_food": mat = BandMat("can_label_unit", CanLabelTexture, 0.5f, 0f, 1f, 0.35f); break;
                case "battery": mat = BandMat("batt_label_unit", BatteryLabelTexture, 0.5f, 0f, 1f, 0.45f); break;
                case "bandage": mat = BandMat("roll_band_field", BandageFieldTexture, 0.5f, 0f, 1f, 0.3f); break; // 새 붕대는 국방색 띠 (2026-11-29)
            }
            if (mat != null) MeshPart(band, "Label", UnitTube(LabelSegments(id)), mat);
        }
        // 연료통: 뚜껑을 열면(감추면) 보이는 목 안쪽. 표시의 크기 = (지름, 높이, 지름)
        var plug = t.Find("NeckPlug");
        if (plug != null) MeshPart(plug, "Plug", UnitTube(20), RuntimeVisuals.Mat(new Color(0.035f, 0.03f, 0.03f), 0.2f));
        // 구급상자: 앞면 표지판 글씨 ('구급상자 / FIRST AID'). 표시의 크기 = (폭, 높이, 1), -z를 보는 사각형 (코드 모델의 medkit_plate와 같은 그림, 비율만 새 표지판에 맞춤)
        var plate = t.Find("LabelPlate");
        if (plate != null && id == "medkit") MeshPart(plate, "Plate", Quad("item_unit_quad", 1f, 1f), TexMat("medkit_plate_wide", MedkitPlateWideTexture, 0.4f, 0f, Vector2.one, Vector2.zero));
    }

    // Tripo 구급상자의 앞 표지판 그림 (MedkitPlateTexture와 같은 빨간 테·십자·글씨, 표지판 비율 약 3.7 : 1에 맞춰 넓게)
    static Texture2D MedkitPlateWideTexture()
    {
        return MakeTexture("medkit_plate_wide", 352, 96, new Color(0.97f, 0.96f, 0.92f), delegate (Bitmap b)
        {
            var red = new Color(0.75f, 0.08f, 0.08f);
            var ink = new Color(0.25f, 0.24f, 0.22f);
            b.Rect(0, 0, 352, 96, red);
            b.Rect(4, 4, 348, 92, new Color(0.97f, 0.96f, 0.92f));
            b.Rect(22, 40, 66, 56, red);
            b.Rect(36, 26, 52, 70, red);
            bool text = PrepareText("구급상자FIRSTAID ", 34, 14);
            if (text)
            {
                b.Text("구급상자", 34, 208, 56, ink, 0.5f);
                b.Text("FIRST AID", 14, 208, 24, red, 0.5f);
            }
            else b.Rect(138, 44, 278, 66, ink);
        }, false);
    }

    // Tripo 붕대(군용 압박붕대처럼 흰 붕대 가운데 국방색 띠)의 띠 글씨: 국방색 바탕에 옅은 카키 글씨 두 벌. 띠 둘레 ≈ 높이 × 4라서 512 × 128
    // (코드 모델의 빨간 띠 roll_band는 그대로)
    static Texture2D BandageFieldTexture()
    {
        return MakeTexture("roll_band_field", 512, 128, new Color(0.34f, 0.36f, 0.25f), delegate (Bitmap b)
        {
            var ink = new Color(0.84f, 0.82f, 0.7f);
            bool text = PrepareText("붕대·멸균FIELDDRESSING ", 30, 14);
            for (int half = 0; half < 2; half++)
            {
                int ox = half * 256;
                b.Rect(ox + 26, 60, ox + 54, 68, ink);
                b.Rect(ox + 36, 50, ox + 44, 78, ink);
                if (text)
                {
                    b.Text("붕대 · 멸균", 30, ox + 152, 78, ink, 0.5f);
                    b.Text("FIELD DRESSING", 14, ox + 152, 44, ink, 0.5f);
                }
                else { b.Rect(ox + 92, 70, ox + 212, 86, ink); b.Rect(ox + 104, 40, ox + 200, 48, ink); }
            }
            b.Noise(0.03f, 7);
        });
    }

    // 지름 1·높이 1(y 0~1) 원통. UV: u = 둘레 길이(0~π), v = 높이(0~1) → BandMat(…, 0.5, 0, 1, …)이면 그림 한 장이 한 바퀴
    static Mesh UnitTube(int radial) => ProcMesh.Tube("item_unit_tube_" + radial, 2, radial, 0f, 0.5f, 0.5f, 0, 1f, 0.5f, 0.5f, 0);
}
