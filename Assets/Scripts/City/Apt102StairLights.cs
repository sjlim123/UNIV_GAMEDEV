using UnityEngine;
using UnityEngine.SceneManagement;

// 102동 계단실 비상등 (1.0.0, 임성진 12-11 "각 층을 올라갈때 너무 어둡다").
// 계단 어귀의 초록 등(빛 1.2·3m)과 달빛만으로는 계단 디딤판·층계참·문이 손전등 없이는 거의 보이지 않았다.
// 층계참 천장 밑마다 힘없는 누런 비상등을 하나씩, 계단 일곱 개의 가운데 위에 더 약한 등을 하나씩,
// 계단실을 잇는 방(4층 402·403호, 6층 큰 방)에도 하나씩 둔다. 층계참 등 몇 개는 전압이 흔들리듯 가끔 어두워진다 (공포 분위기).
// 씬을 다시 짓지 않게 플레이 중 씬이 열릴 때 코드로 단다. 그림자는 끈다 (등 20개, Forward+라 개수 제한 없음).
// 자리는 GameSceneBuilder.AptTower의 탑 로컬 좌표 (AptY(n) = 2.8n, 계단실 A x -8.25..-4.75, B x 4.75..8.25)
// 재어 본 화면 가운데 평균 밝기 (0~255, 밝기 설정 1.0): 계단 손전등 끔 50~53 → 72~78, 켬 77~81 → 95~101. Docs/점검/0.9.1_고침
public class Apt102StairLights : MonoBehaviour
{
    const string SceneName = "Apt102";
    static readonly Color Warm = new Color(1f, 0.78f, 0.5f);
    const float LandingIntensity = 1.8f, LandingRange = 7f; // 층계참 등 (바닥 위 2.2m, 천장은 2.6m)
    const float FlightIntensity = 1f, FlightRange = 4.5f;   // 계단 가운데 위 등 (디딤판 위 1.9m)
    const float RoomIntensity = 1f, RoomRange = 6f;         // 계단실을 잇는 방의 등
    const float LampHeight = 2.2f;

    // 층계참 바닥 자리
    static readonly Vector3[] Landings =
    {
        new Vector3(6.5f, 2.8f, -3.7f),   // 2층 계단실 B 남 (B1 어귀)
        new Vector3(6.5f, 5.6f, 3.7f),    // 3층 B 북 (B1 끝 → B2)
        new Vector3(6.5f, 8.4f, -3.7f),   // 4층 B 남 (B2 끝, 무너진 통로)
        new Vector3(-6.5f, 8.4f, -3.7f),  // 4층 A 남 (A3 어귀)
        new Vector3(-6.5f, 11.2f, 3.7f),  // 5층 A 북 (A3 끝 → A4)
        new Vector3(-6.5f, 14.0f, -3.7f), // 6층 A 남 (A4 끝)
        new Vector3(6.5f, 14.0f, -3.7f),  // 6층 B 남 (B5 어귀)
        new Vector3(6.5f, 16.8f, 3.7f),   // 7층 B 북 (B5 끝 → B6)
        new Vector3(6.5f, 19.6f, -3.7f),  // 8층 B 남 (B6 끝 → B7)
    };
    static readonly bool[] Flickers = { false, true, false, false, true, false, false, true, false };
    // 계단 일곱 (통로 가운데 x, 시작 층). 등은 계단 가운데(z 0) 디딤판(시작 층 + 1.4) 위 1.9m
    static readonly Vector2[] Flights =
    {
        new Vector2(7.4f, 1), new Vector2(5.6f, 2), new Vector2(-5.6f, 3), new Vector2(-7.4f, 4),
        new Vector2(7.4f, 5), new Vector2(5.6f, 6), new Vector2(7.4f, 7),
    };
    // 계단실을 잇는 방의 바닥 자리
    static readonly Vector3[] Rooms =
    {
        new Vector3(-2.3f, 8.4f, 0f), new Vector3(2.3f, 8.4f, 0f),   // 4층 402·403호 (B → A로 건너가는 길)
        new Vector3(-2.3f, 14.0f, 0f), new Vector3(2.3f, 14.0f, 0f), // 6층 큰 방 (A → B로 건너가는 길)
    };

    Light[] landing;
    float[] dipUntil, nextDip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        var s = SceneManager.GetActiveScene();
        if (s.name == SceneName) OnLoaded(s, LoadSceneMode.Single);
    }

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName || FindAnyObjectByType<Apt102StairLights>() != null) return;
        var go = new GameObject("Apt102StairLights");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<Apt102StairLights>();
    }

    void Start()
    {
        // 탑 그룹 (Geometry/Tower). 못 찾으면 탑이 원점에 있다고 본다 (Apt102 생성기는 탑을 원점·방향 0으로 짓는다)
        var tower = GameObject.Find("Tower");
        var t = tower != null ? tower.transform : null;

        landing = new Light[Landings.Length];
        dipUntil = new float[Landings.Length];
        nextDip = new float[Landings.Length];
        for (int i = 0; i < Landings.Length; i++)
        {
            landing[i] = Add("StairEmergencyLight", t, Landings[i] + Vector3.up * LampHeight, LandingIntensity, LandingRange);
            nextDip[i] = Time.time + Random.Range(2f, 8f);
        }
        foreach (var f in Flights)
            Add("FlightLight", t, new Vector3(f.x, 2.8f * f.y + 1.4f + 1.9f, 0f), FlightIntensity, FlightRange);
        foreach (var r in Rooms)
            Add("RoomEmergencyLight", t, r + Vector3.up * LampHeight, RoomIntensity, RoomRange);
    }

    Light Add(string name, Transform tower, Vector3 local, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = tower != null ? tower.TransformPoint(local) : local;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = Warm;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    // 깜빡이는 층계참 등: 몇 초마다 잠깐(0.1~0.35초) 흐려졌다 돌아온다. 평소에도 아주 조금 떤다
    void Update()
    {
        if (landing == null) return;
        float now = Time.time;
        for (int i = 0; i < landing.Length; i++)
        {
            if (!Flickers[i] || landing[i] == null) continue;
            if (now >= nextDip[i])
            {
                dipUntil[i] = now + Random.Range(0.1f, 0.35f);
                nextDip[i] = now + Random.Range(3f, 9f);
            }
            float k = now < dipUntil[i] ? Random.Range(0.15f, 0.45f) : 0.92f + 0.08f * Mathf.PerlinNoise(now * 3f, i * 7.1f);
            landing[i].intensity = LandingIntensity * k;
        }
    }
}
