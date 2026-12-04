using System.Collections.Generic;
using UnityEngine;

// 트럭 옆면에 덧댄 녹슨 철판 8장을 차체 곡면에 맞춰 휜 판으로 바꾼다 (2026-12-04, 사용자 "트럭 녹슨 철판들 트럭과 자연스럽게 붙도록 다듬을수 있을까요?
// 지금은 너무 장난감처럼 딱딱하게 트럭 옆에 뜬 느낌이에요").
// 예전 판은 2 cm 두께의 평평한 상자라 둥근 차체 옆에 떠 보였다. 새 판은 Blender에서 몸통에 한 점씩 투영해 만든 3 mm 철판이다:
// 가장자리는 차체 쪽으로 눌러 붙이고, 모서리는 비스듬히 잘리고 변은 조금씩 들쭉날쭉하며, 둘레를 따라 리벳이 7 cm 간격으로 박혀 있다
// (Resources/Ending/pickup_truck_01_plates, 트럭 로컬 좌표 그대로. 작업 파일 J:\UNIV_GAMEDEV\_ending\blender\truck_plates_v2.blend).
// 도시 트럭 몸통은 세부 묘사 품질에 따라 네 판(q0~q3, QualityLod) 중 하나가 가까이에서 보이고 판마다 옆면 모양이 조금 다르다
// (중간 판 q1은 펜더·짐칸 앞이 4~5 cm 안쪽). 그래서 철판도 판마다 따로 맞춘 네 벌을 붙이고 (이름 끝 "_q0"·"_q1"·"_q2", 끝이 없으면 q3·엔딩 몸통용)
// 지금 품질의 판(= 가까이 보이는 LOD0 판)에 맞는 한 벌만 켠다 (TruckPlateTiers). 엔딩은 q3에서 고친 엔딩 몸통을 쓰므로 q3 벌로 고정한다 (EndingTruck).
// 예전 상자 판(이름 "Plate", 처음에는 꺼짐)과 그 리벳의 그림만 끄고 새 판을 그 자식으로 달아, 켜고 끄기(TruckSite.Refresh)와
// 엔딩에서 문과 함께 움직이기(EndingTruck.Prepare)는 예전 그대로 따른다. 재질은 예전 판의 녹슨 쇠를 어둡게 한 복사본.
public static class TruckPlates
{
    const string PrefabPath = "Ending/pickup_truck_01_plates";

    public static void Apply(Transform truck)
    {
        if (truck == null || truck.GetComponent<TruckPlateTiers>() != null) return;
        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null) return;
        var olds = new List<Transform>();
        foreach (Transform c in truck)
            if (c.name == "Plate") olds.Add(c);
        if (olds.Count == 0) return;

        var inst = Object.Instantiate(prefab, truck, false);
        var tiers = truck.gameObject.AddComponent<TruckPlateTiers>();
        // 판 이름(".001" 같은 꼬리는 뗀다)에서 품질 판 번호와 철판 이름을 읽는다
        var groups = new Dictionary<string, List<KeyValuePair<int, MeshRenderer>>>();
        foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.name;
            int dot = n.IndexOf('.');
            if (dot > 0) n = n.Substring(0, dot);
            int tier = 3;
            if (n.EndsWith("_q0")) tier = 0; else if (n.EndsWith("_q1")) tier = 1; else if (n.EndsWith("_q2")) tier = 2;
            string key = tier < 3 ? n.Substring(0, n.Length - 3) : n;
            List<KeyValuePair<int, MeshRenderer>> list;
            if (!groups.TryGetValue(key, out list)) groups[key] = list = new List<KeyValuePair<int, MeshRenderer>>();
            list.Add(new KeyValuePair<int, MeshRenderer>(tier, r));
        }

        int fitted = 0;
        Material plateMat = null; // 예전 판 재질을 어둡게 한 복사본 (밝은 녹 판이 어두운 차체 위에서 스티커처럼 떠 보이지 않게)
        foreach (var g in groups)
        {
            // 가장 가까운 예전 판에 붙인다 (q3 벌의 판 가운데와 25 cm 안)
            MeshRenderer refR = null;
            foreach (var kv in g.Value) if (kv.Key == 3 || refR == null) refR = kv.Value;
            var lc = truck.InverseTransformPoint(refR.bounds.center);
            Transform best = null;
            float bestD = 0.25f;
            foreach (var o in olds)
            {
                float d = (o.localPosition - lc).magnitude;
                if (d < bestD) { bestD = d; best = o; }
            }
            if (best == null) continue;
            var oldR = best.GetComponent<MeshRenderer>();
            if (oldR != null && oldR.sharedMaterial != null && plateMat == null) plateMat = Darkened(oldR.sharedMaterial);
            if (oldR != null) oldR.enabled = false;
            foreach (Transform k in best)
            {
                var kr = k.GetComponent<Renderer>();
                if (kr != null) kr.enabled = false;
            }
            foreach (var kv in g.Value)
            {
                var r = kv.Value;
                if (plateMat != null) r.sharedMaterial = plateMat;
                r.transform.SetParent(best, true);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                tiers.Add(kv.Key, r);
            }
            olds.Remove(best);
            fitted++;
        }
        Object.Destroy(inst);
        tiers.Show(true);
        if (fitted < 8) Debug.LogWarning("[TruckPlates] 맞춘 철판 " + fitted + "장 (8장이어야 함)");
    }

    // 녹슨 쇠 재질을 때 묻은 갈색으로 어둡게 (원본 재질 에셋은 건드리지 않는다)
    static Material Darkened(Material src)
    {
        var m = new Material(src) { name = src.name + "_TruckPlate" };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(0.42f, 0.34f, 0.28f, 1f));
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.18f));
        return m;
    }
}

// 품질 판에 맞는 철판 한 벌만 켠다. 설정에서 세부 묘사 품질을 바꾸면 다음 프레임에 따라 바꾼다.
// Forced >= 0이면 그 벌로 고정 (엔딩: 3)
public class TruckPlateTiers : MonoBehaviour
{
    readonly List<MeshRenderer>[] sets = { new List<MeshRenderer>(), new List<MeshRenderer>(), new List<MeshRenderer>(), new List<MeshRenderer>() };
    public int Forced = -1;
    int shown = -1;

    public void Add(int tier, MeshRenderer r) { sets[Mathf.Clamp(tier, 0, 3)].Add(r); }

    int Want()
    {
        int t = Forced >= 0 ? Forced : Mathf.Clamp(GameSettings.DetailQ, 0, 3);
        // 그 판의 철판이 없으면 가까운 위 판으로
        for (int k = t; k < 4; k++) if (sets[k].Count > 0) return k;
        for (int k = t; k >= 0; k--) if (sets[k].Count > 0) return k;
        return 3;
    }

    public void Show(bool force)
    {
        int want = Want();
        if (!force && want == shown) return;
        shown = want;
        for (int k = 0; k < 4; k++)
            foreach (var r in sets[k]) if (r != null) r.enabled = k == want;
    }

    void LateUpdate() { Show(false); }
}
