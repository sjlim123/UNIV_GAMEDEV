using System.Collections.Generic;
using UnityEngine;

// 방한 외투를 입으면 플레이어 몸에 외투가 보이게 한다 (2026-12-04, 사용자 "외투를 입었을 때 몸에도 보이게" — 효과와 같은 규칙. 2026-12-06부터 외투 칸에 입었을 때만, 전에는 가방에 있기만 해도).
// 팔·몸은 메시 하나·재질 하나라 상의만 따로 된 부분이 없다: 상의만 외투 무늬로 칠한 텍스처 판(Resources/Player/player_coat, PlayerCoatData)으로 재질을 바꿔 끼운다.
// HandRig(1인칭 팔)와 PlayerShadowBody(1인칭 몸)는 품질 단계가 바뀔 때만 재질을 넣으므로, 그 뒤에 도는 이 컴포넌트가 매 프레임 짝을 맞춰 두면 그대로 남는다
// (단계가 바뀌어 평상 재질이 돌아와도 같은 프레임 LateUpdate에서 다시 바꾼다). 두 스크립트는 고치지 않는다.
// ColdExposure.HasCoat는 눈 오는 날에만 있어 쓰지 않고, GameState.WearsCoat(외투 칸)를 직접 본다. 연출 배우(해치 귀환)는 Dress로 한 번 입힌다
[DefaultExecutionOrder(1000)]
public class PlayerCoatLook : MonoBehaviour
{
    public static bool? Force; // 시험·사진용: true/false로 고정, null이면 외투 칸(GameState.WearsCoat)을 본다

    static PlayerCoatLook inst;
    static PlayerCoatData data;
    static readonly Dictionary<Material, Material> toCoat = new Dictionary<Material, Material>(), toPlain = new Dictionary<Material, Material>();

    PlayerHands hands;
    readonly List<Renderer> renderers = new List<Renderer>();
    float scanAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        var go = new GameObject("PlayerCoatLook");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<PlayerCoatLook>();
    }

    static bool Load()
    {
        if (data != null) return true;
        data = Resources.Load<PlayerCoatData>("Player/player_coat");
        if (data == null) return false;
        toCoat.Clear(); toPlain.Clear();
        int n = Mathf.Min(data.plain.Length, data.coat.Length);
        for (int i = 0; i < n; i++)
        {
            if (data.plain[i] == null || data.coat[i] == null) continue;
            toCoat[data.plain[i]] = data.coat[i];
            toPlain[data.coat[i]] = data.plain[i];
        }
        return true;
    }

    // 지금 외투를 입었는가 (외투 칸에 입었을 때. 2026-12-06 외투 칸 — 전에는 가지고 있으면 입은 것으로 봤다)
    public static bool Wearing
    {
        get
        {
            if (Force.HasValue) return Force.Value;
            var gm = GameManager.Existing;
            return gm != null && gm.State != null && gm.State.WearsCoat;
        }
    }

    void LateUpdate()
    {
        if (!Load()) return;
        var h = PlayerHands.Instance;
        if (h != hands) { hands = h; renderers.Clear(); scanAt = 0f; }
        if (hands == null) return;
        if (Time.unscaledTime >= scanAt) { scanAt = Time.unscaledTime + 0.5f; Scan(hands.transform); }
        Apply(renderers, Wearing);
    }

    // 플레이어 아래 렌더러 가운데 짝이 있는 재질을 쓰는 것만 모은다 (1인칭 팔 ArmModel, 1인칭 몸 Vis_*). 든 물건 등은 짝이 없어 빠진다
    void Scan(Transform root)
    {
        renderers.Clear();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m != null && (toCoat.ContainsKey(m) || toPlain.ContainsKey(m))) renderers.Add(r);
        }
    }

    static void Apply(List<Renderer> rs, bool on)
    {
        var map = on ? toCoat : toPlain;
        for (int i = 0; i < rs.Count; i++)
        {
            var r = rs[i];
            if (r == null) continue;
            var m = r.sharedMaterial;
            if (m != null && map.TryGetValue(m, out var n)) r.sharedMaterial = n;
        }
    }

    // 연출 배우(해치 귀환 3인칭 장면): 외투를 입었으면 한 번 입힌다
    public static void Dress(Transform actor)
    {
        if (actor == null || !Load()) return;
        var list = new List<Renderer>();
        foreach (var r in actor.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m != null && (toCoat.ContainsKey(m) || toPlain.ContainsKey(m))) list.Add(r);
        }
        Apply(list, Wearing);
    }
}
