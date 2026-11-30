using UnityEngine;

// 쓰러진 몸이 바닥에 닿은 자리의 먼지 (BodyImpact가 부른다): 몸 아래에서 바닥을 따라 낮게 밀려 나가는 먼지 고리와, 천천히 떠오르는 옅은 먼지.
// 바닥 재질로 색을 고른다 (콘크리트 회색, 벽돌 붉은 가루, 흙, 모래, 나무 톱밥, 녹). 천·풀은 먼지가 거의 없다. 웅덩이는 PuddleFx가 맡는다
public static partial class Vfx
{
    // point: 몸이 닿은 바닥, normal: 바닥 면, radius: 몸 크기 (사람 몸통 0.45, 들개 0.3), strength: 떨어진 세기 0~1
    public static void BodyDust(Vfx.ImpactKind ground, Vector3 point, Vector3 normal, float radius, float strength)
    {
        if (ground == ImpactKind.Water || ground == ImpactKind.Flesh || ground == ImpactKind.Glass) return;
        Init();
        var n = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
        float s = Mathf.Clamp01(strength);
        Color tint = ground == ImpactKind.Brick ? BrickDust : ground == ImpactKind.Dirt ? EarthDust : ground == ImpactKind.Wood ? SawDust
            : ground == ImpactKind.Metal ? RustDust : ground == ImpactKind.Soft ? SandDust : ConcreteDust;
        float amount = ground == ImpactKind.Soft ? 0.35f : ground == ImpactKind.Metal || ground == ImpactKind.Wood ? 0.6f : 1f;
        // 바닥 위 두 방향 (몸 아래에서 사방으로 밀려 나간다)
        var a = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
        var b = Vector3.Cross(n, a);
        var p = point + n * 0.04f;

        int ring = Count(16 * amount * (0.5f + s));
        for (int i = 0; i < ring; i++)
        {
            float ang = Random.value * Mathf.PI * 2f;
            var dir = a * Mathf.Cos(ang) + b * Mathf.Sin(ang);
            Puff(p + dir * Random.Range(0.05f, radius * 0.7f), dir * Random.Range(0.6f, 1.8f) * (0.5f + s) + n * Random.Range(0.02f, 0.18f),
                Random.Range(0.9f, 1.8f), Random.Range(0.12f, 0.26f) * (0.8f + 0.4f * s), tint * ImpactDustDim, Random.Range(0.4f, 0.62f));
        }
        int rise = Count(6 * amount * (0.5f + s));
        for (int i = 0; i < rise; i++)
        {
            var off = (a * Random.Range(-1f, 1f) + b * Random.Range(-1f, 1f)) * radius * 0.5f;
            Puff(p + off, n * Random.Range(0.12f, 0.4f) * (0.5f + s) + Random.insideUnitSphere * 0.08f,
                Random.Range(1.6f, 2.8f), Random.Range(0.22f, 0.4f), tint * ImpactDustDim, Random.Range(0.2f, 0.34f));
        }
        // 흙·콘크리트·벽돌은 작은 알갱이가 몇 개 튄다
        if (ground == ImpactKind.Dirt || ground == ImpactKind.Concrete || ground == ImpactKind.Brick)
        {
            int grit = Count(8 * s);
            for (int i = 0; i < grit; i++)
            {
                float ang = Random.value * Mathf.PI * 2f;
                var dir = a * Mathf.Cos(ang) + b * Mathf.Sin(ang);
                Chip(p + dir * Random.Range(0.05f, radius * 0.5f), dir * Random.Range(0.5f, 1.6f) + n * Random.Range(0.6f, 1.6f), Random.Range(0.006f, 0.014f));
            }
        }
    }

    // 쓰러진 몸이 웅덩이에 떨어진 자리 (BodyImpact가 PuddleFx.Step 다음에 부른다): 발 한 번 디딘 것보다 훨씬 크게 —
    // 몸 둘레에서 물방울이 바깥·위로 왕관처럼 튀고, 몸 둘레 몇 곳에서 작은 첨벙, 낮은 물보라 안개 (11-29: 예전에는 발걸음보다 작은 물방울뿐이라 안 보였다)
    public static void BodySplash(Vector3 point, float radius, float strength)
    {
        Init();
        float s = Mathf.Clamp01(strength);
        var light = LightAt(point);
        for (int i = 0; i < 4; i++)
        {
            float ang = (i + Random.value * 0.6f) * Mathf.PI * 0.5f;
            var at = point + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radius * Random.Range(0.4f, 0.8f);
            if (PuddleFx.Inside(at)) Splash(at, 0.6f + 0.4f * s); // 작은 웅덩이 가장자리면 마른 바닥 쪽은 건너뛴다
        }
        int n = Count(28 * (0.5f + s));
        for (int i = 0; i < n; i++)
        {
            float ang = Random.value * Mathf.PI * 2f;
            var outward = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            var from = point + outward * radius * Random.Range(0.5f, 0.9f) + Vector3.up * 0.02f;
            if (!PuddleFx.Inside(from)) continue;
            var tint = Color.Lerp(new Color(0.5f, 0.56f, 0.62f), new Color(0.7f, 0.74f, 0.8f), Random.value);
            var c = Color.Lerp(tint, tint * light, 0.5f);
            c.a = Random.Range(0.65f, 0.9f);
            var p = new ParticleSystem.EmitParams
            {
                position = from,
                velocity = (outward * Random.Range(0.6f, 1.2f) + Vector3.up * Random.Range(0.9f, 1.7f)).normalized * Random.Range(1.8f, 3.4f) * (0.7f + 0.3f * s),
                startLifetime = Random.Range(0.45f, 0.8f),
                startSize = Random.Range(0.025f, 0.06f),
                startColor = c
            };
            drops.Emit(p, 1);
        }
        for (int i = 0; i < 4; i++)
        {
            float ang = Random.value * Mathf.PI * 2f;
            var outward = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Puff(point + outward * radius * 0.5f + Vector3.up * 0.08f, outward * Random.Range(0.4f, 0.9f) + Vector3.up * Random.Range(0.2f, 0.5f), Random.Range(0.6f, 1f),
                Random.Range(0.35f, 0.55f), new Color(0.6f, 0.64f, 0.7f), 0.3f);
        }
    }
}
