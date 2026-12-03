using UnityEngine;

// 불꽃이나 고장 난 전등처럼 깜빡이는 조명
[RequireComponent(typeof(Light))]
public class FlickerLight : MonoBehaviour
{
    public float baseIntensity = 1f;
    public float flickerAmount = 0.3f;
    public float speed = 8f;
    public bool outages; // 가끔 완전히 꺼짐 (고장 난 전등)

    Light lightSource;
    float seed, outageTimer, nextOutage;
    float buzzCooldown; // 지직 소리 사이 최소 간격 (전등마다)

    void Awake()
    {
        lightSource = GetComponent<Light>();
        seed = Random.value * 100f;
        nextOutage = Random.Range(2f, 8f);
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(Time.time * speed, seed);
        float intensity = baseIntensity * (1 - flickerAmount + flickerAmount * 2 * n);
        if (outages)
        {
            nextOutage -= Time.deltaTime;
            if (nextOutage <= 0)
            {
                outageTimer = Random.Range(0.05f, 0.6f);
                nextOutage = Random.Range(1.5f, 9f);
                Buzz();
            }
            if (outageTimer > 0)
            {
                outageTimer -= Time.deltaTime;
                intensity *= 0.05f;
            }
        }
        lightSource.intensity = intensity;
        buzzCooldown -= Time.deltaTime;
    }

    // 고장 난 전등이 꺼질 때 형광등이 지지직거린다 (Interact/lamp_buzz, 2026-12-03). 3D, 가까이(10 m)에서만,
    // 한 전등이 5초에 한 번 넘게 울리지 않게. 녹음이 없으면 예전처럼 소리 없이
    void Buzz()
    {
        if (buzzCooldown > 0f || !lightSource.enabled || !isActiveAndEnabled) return;
        // 연기 기둥 밑 불씨(EmberLight) 같은 불빛은 전기 소리를 내지 않는다 (검토 12-03)
        if (name.Contains("Ember") || name.Contains("Fire") || name.Contains("Flame")) return;
        var pc = PlayerController.Instance;
        if (pc == null || (pc.transform.position - transform.position).sqrMagnitude > 10f * 10f) return;
        var c = EffectAudio.Interact("lamp_buzz");
        if (c == null) return;
        buzzCooldown = Random.Range(5f, 9f);
        ProceduralAudio.PlayAt(c, transform.position, 0.22f, Random.Range(0.92f, 1.08f), 1f, 10f, SoundCategory.Ambient);
    }
}
