using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 플레이어 발소리 (실제 녹음, Resources/Audio/Footsteps/<바닥>/*.ogg). 발밑 바닥에 따라 고른다:
//  bunker   방공호·터널 콘크리트 (출발 연출 걸음도) — boots에 Kenney footstep_concrete 뒤꿈치 딱 소리를 아주 약하게(0.06) 섞어 만든 9개 (11-27 사용자: 흙소리 같다 → 군화 기준, 도각은 잔음 수준)
//  stone    도시 보도·공터·옥상·콘크리트 판 — boots를 조금 높여 단단하게 + Kenney footstep_concrete 딱 소리(고음만) + Fantozzi 돌 발소리의 아주 짧은 거친 조각을 섞은 9개 (11-28 사용자: 흙소리 같다 → S1 '단단한 보도')
//  boots    도시 아스팔트 (군화) — swuing footstep-concrete (OpenGameArt 묶음, CC-BY 3.0)
//  interior 건물 안 바닥·나무 판자 — Kenney footstep_concrete 딱 소리 뒤에 낮게 깎은 boots로 무게를 싣고 작은 콘크리트 방 울림을 더한 9개 (11-28 사용자: 너무 짧은 딸깍 → I2 '무게 + 방 울림')
//  gravel   잔해·자갈 — Ali_6868 Gravel Footsteps (CC0)
//  sand     흙·재 — Fantozzi (CC0)
//  water    웅덩이 — EminYILDIRIM Water Footsteps (CC-BY 3.0)
// 같은 소리가 연달아 나지 않게 고르고, 클립이 없으면 예전 합성 발소리로 돌아간다. 출처·라이선스는 Credits/외부_에셋_목록.json
public static class Footsteps
{
    public enum Surface { Stone, Asphalt, Interior, Gravel, Sand, Water, Bunker }

    static readonly string[] Folders = { "stone", "boots", "interior", "gravel", "sand", "water", "bunker" };
    static readonly Dictionary<Surface, AudioClip[]> clips = new Dictionary<Surface, AudioClip[]>();
    static readonly Dictionary<Surface, int> last = new Dictionary<Surface, int>();
    static readonly RaycastHit[] hits = new RaycastHit[16];

    static AudioClip[] Load(Surface s)
    {
        if (!clips.TryGetValue(s, out var arr))
        {
            arr = Resources.LoadAll<AudioClip>("Audio/Footsteps/" + Folders[(int)s]);
            clips[s] = arr;
        }
        return arr;
    }

    // 바닥에 맞는 걸음 소리 하나 (바로 앞 것과는 다르게). 클립이 없으면 합성 발소리
    public static AudioClip Clip(Surface s)
    {
        var arr = Load(s);
        if ((arr == null || arr.Length == 0) && s == Surface.Bunker) return Clip(Surface.Asphalt); // 방공호 소리가 없으면 그 바탕인 군화 소리로
        if (arr == null || arr.Length == 0) return s == Surface.Water ? ProceduralAudio.Splash() : ProceduralAudio.Footstep();
        int prev = last.TryGetValue(s, out var p) ? p : -1;
        int i = Random.Range(0, arr.Length);
        if (arr.Length > 1 && i == prev) i = (i + 1 + Random.Range(0, arr.Length - 1)) % arr.Length;
        last[s] = i;
        return arr[i];
    }

    // 발밑 바닥. 웅덩이 → 물. 탐험 씬이 아니면(방공호·터널: CityDirector가 없다) 방공호 바닥(군화). 탐험 씬(도시·102동)에서는 발밑 물체의 이름·재질로:
    // Ground(아스팔트) → 군화, Sidewalk·콘크리트 바닥 → 돌, 건물 Floor → 건물 안, 잔해·자갈 조각 → 자갈, 흙·재·모래 → 모래
    public static Surface SurfaceUnder(Vector3 pos, Transform self = null)
    {
        if (PuddleFx.Inside(pos)) return Surface.Water;
        if (CityDirector.Instance == null) return Surface.Bunker;
        int n = Physics.RaycastNonAlloc(pos + Vector3.up * 0.3f, Vector3.down, hits, 1.3f, ~0, QueryTriggerInteraction.Ignore);
        Collider ground = null;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (self != null && h.collider.transform.IsChildOf(self)) continue;
            if (h.distance < best) { best = h.distance; ground = h.collider; }
        }
        if (ground == null) return Surface.Asphalt;
        string name = ground.name;
        var r = ground.GetComponent<Renderer>();
        string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "";
        // Tripo 모델로 겉모습만 바꾼 소품은 콜라이더 물체에 렌더러가 없다 (11-24 도시 남은 소품): 이름으로 고른다
        if (r == null)
        {
            if (name == "Crate" || name == "Top" || name == "Seat" || name == "Board" || name == "BoardModel" || name == "Table" || name == "SofaCollider" || name == "WardrobeCollider") return Surface.Interior; // 102동 탁자·소파·넘어진 옷장 (11-26)
            if (name == "Barrier" || name == "FallenSlab" || name == "BrokenSlab") return Surface.Stone; // 예전 더러운 콘크리트 재질과 같게 (상자·책상·선반 판자는 예전 나무 재질과 같게). 콘크리트 판은 11-26 2차
        }
        if (name.StartsWith("Debris") || name.StartsWith("Rubble") || name == "Chunk" || name == "Slab" || name.StartsWith("Gravel") || mat.StartsWith("M_AshPile") || mat.StartsWith("M_Scorch") || mat.StartsWith("M_Soot"))
            return Surface.Gravel;
        if (name.StartsWith("Dirt") || name.StartsWith("Soil") || name.StartsWith("Sand") || name.StartsWith("Mud") || name.StartsWith("AshGround") || name.StartsWith("Mound")) // Mound: 폭탄 구덩이 흙 둔덕·해치 토루 (11-30)
            return Surface.Sand;
        if (mat.StartsWith("M_WetConcrete")) return Surface.Stone;
        if (name == "Floor" || mat.StartsWith("M_WoodPlanks")) return Surface.Interior;
        if (name == "Sidewalk" || mat.StartsWith("M_ConcreteFloor") || mat.StartsWith("M_DirtyConcrete")) return Surface.Stone;
        return Surface.Asphalt;
    }
}
