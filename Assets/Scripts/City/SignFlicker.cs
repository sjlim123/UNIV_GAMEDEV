using UnityEngine;

// 켜진 간판의 고장 난 전기: 글자 빛이 불규칙하게 들어왔다 나가고, 꺼지는 순간 가끔 노란 스파크가 튀며 파지직 소리가 난다
// (라디오의 Spark와 같은 Vfx.Zap·EffectAudio.Zap). 도시 씬 빌더가 켜진 간판마다 붙이고 글자 면·등·스파크 자리를 넣어 준다
// extraFaces (2026-12-04, 간판 Tripo 재구성): 같은 전기로 함께 깜빡이는 다른 면들 — 입체 글자의 품질별 판, LED 줄빛, 후광·위로 비추는 빛 판.
// 빛나는 재질(_EmissionColor)은 그 값을, 파티클 가산 재질(_BaseColor)은 바탕색을 같은 비율로 줄인다. 비어 있으면 예전과 똑같다
public class SignFlicker : MonoBehaviour
{
    public Renderer face;                      // 글자 면 (emission 재질)
    public Light lamp;                         // 간판 등
    public Vector3 sparkLocal;                 // 스파크 자리 (이 물체 기준 로컬)
    public Vector3 sparkNormal = Vector3.back; // 스파크가 튀는 방향 (로컬)
    [Range(0f, 1f)] public float sparkChance = 0.35f; // 꺼질 때 스파크가 튈 확률
    public Renderer[] extraFaces;              // 함께 깜빡이는 면 (없으면 예전 그대로)

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    Material mat;
    Color baseEmission;
    Material[] extraMats;
    int[] extraProps;
    Color[] extraBase;
    float timer;
    bool on = true;

    void Start()
    {
        if (face != null)
        {
            mat = face.material; // 간판마다 따로 깜빡이게 사본을 쓴다
            baseEmission = mat.GetColor(EmissionId);
        }
        if (extraFaces != null && extraFaces.Length > 0)
        {
            extraMats = new Material[extraFaces.Length];
            extraProps = new int[extraFaces.Length];
            extraBase = new Color[extraFaces.Length];
            for (int i = 0; i < extraFaces.Length; i++)
            {
                if (extraFaces[i] == null) continue;
                var m = extraFaces[i].material;
                bool particle = m.shader != null && m.shader.name.Contains("Particles");
                int prop = !particle && m.IsKeywordEnabled("_EMISSION") && m.HasProperty(EmissionId) ? EmissionId : m.HasProperty(BaseColorId) ? BaseColorId : -1;
                extraMats[i] = m;
                extraProps[i] = prop;
                extraBase[i] = prop != -1 ? m.GetColor(prop) : Color.white;
            }
        }
        timer = Random.Range(0.3f, 3f);
    }

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        on = !on;
        if (on)
        {
            timer = Random.Range(0.35f, 2.8f);
            Set(1f);
        }
        else
        {
            timer = Random.Range(0.04f, 0.45f);
            Set(Random.value < 0.5f ? 0f : 0.12f);
            if (Random.value < sparkChance) Spark();
        }
    }

    void Set(float k)
    {
        if (mat != null) mat.SetColor(EmissionId, baseEmission * k);
        if (lamp != null) lamp.enabled = k > 0.05f;
        if (extraMats != null)
            for (int i = 0; i < extraMats.Length; i++)
            {
                if (extraMats[i] == null || extraProps[i] == -1) continue;
                var c = extraBase[i];
                extraMats[i].SetColor(extraProps[i], extraProps[i] == BaseColorId ? new Color(c.r * k, c.g * k, c.b * k, c.a) : c * k); // 가산 판은 색만 (알파까지 줄이면 k²로 너무 빨리 어두워진다)
            }
    }

    void Spark()
    {
        var pos = transform.TransformPoint(sparkLocal);
        var n = transform.TransformDirection(sparkNormal);
        Vfx.Zap(pos, n, 0.6f, 2);
        ProceduralAudio.PlayAt(EffectAudio.Zap(Random.Range(0, 3)), pos, 0.45f, Random.Range(0.9f, 1.1f), 1f, 16f, SoundCategory.Ambient);
    }

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);
        if (extraMats != null) foreach (var m in extraMats) if (m != null) Destroy(m);
    }
}
