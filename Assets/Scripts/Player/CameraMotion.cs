using System.Collections;
using UnityEngine;

// 카메라 무빙 (2026-12-01, 멘토링 4회차 '카메라 무빙 추가'): PlayerController가 Update에서 정한 카메라 위에 LateUpdate로 덧입힌다.
// - 타격감: 히트스톱(아주 잠깐 멈칫), 처치 때 시야 펀치(잠깐 조였다 풀림), 휘두를 때 살짝 기울기
// - 피격: 맞은 쪽에서 밀려나는 방향으로 고개가 튄다 (UIManager.LastHitFrom)
// - 연출: 보스 등장·붉은 밤 시작 때 카메라가 대상을 잠깐 바라본다. 그동안 조작을 막고 피해를 받지 않는다 (사용자: 연출 때문에 죽으면 안 된다)
public class CameraMotion : MonoBehaviour
{
    static CameraMotion instance;
    Camera cam;

    float kickPitch, kickYaw, kickRoll, fovPunch;
    float kickInPitch, kickInYaw, kickInRoll; // 맞은 충격 (모션 다듬기 6: 고개는 이것을 0.04초쯤에 걸쳐 따라간다. 전에는 한 프레임에 꺾였다)

    // 연출 중이거나 연출이 끝난 직후의 짧은 유예 동안은 피해를 받지 않는다 (GameManager.Damage가 본다)
    static float guardUntil;
    public static bool Guarded => Time.time < guardUntil;
    public static bool Playing => instance != null && instance.cine != null;

    Coroutine cine;
    float cineWeight;
    Vector3 cineTarget;
    float cineFov;

    static CameraMotion Get()
    {
        if (instance != null) return instance;
        var pc = PlayerController.Instance;
        if (pc == null || pc.cameraRoot == null) return null;
        instance = pc.cameraRoot.GetComponent<CameraMotion>() ?? pc.cameraRoot.gameObject.AddComponent<CameraMotion>();
        return instance;
    }

    void Awake() { instance = this; cam = GetComponent<Camera>(); }
    void OnDestroy() { if (instance == this) instance = null; if (cine != null) Release(); }

    // ---------- 타격감 ----------

    // 아주 잠깐 시간을 거의 멈춘다 (실시간 기준). 일시정지 등으로 시간이 이미 바뀌어 있으면 하지 않는다
    public static void HitStop(float seconds)
    {
        var m = Get();
        if (m == null || Time.timeScale != 1f || Playing) return;
        m.StartCoroutine(m.HitStopRoutine(seconds));
    }

    IEnumerator HitStopRoutine(float seconds)
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(seconds);
        if (Time.timeScale == 0.05f) Time.timeScale = 1f;
    }

    // 시야를 잠깐 조였다(음수) 풀어 준다 (도)
    public static void FovPunch(float degrees) { var m = Get(); if (m != null) m.fovPunch = Mathf.Abs(degrees) > Mathf.Abs(m.fovPunch) ? degrees : m.fovPunch; }

    // 휘두르는 쪽으로 살짝 기운다 (도)
    public static void Roll(float degrees) { var m = Get(); if (m != null) m.kickRoll += degrees; }

    // ---------- 피격 ----------

    // 맞은 곳에서 밀려나는 쪽으로 고개가 튄다 (GameManager.Damage가 UIManager.LastHitFrom으로 부른다)
    public static void HitFrom(Vector3 source, float strength = 1f)
    {
        var m = Get();
        if (m == null) return;
        var local = m.transform.InverseTransformPoint(source);
        float side = Mathf.Clamp(local.x / Mathf.Max(0.5f, new Vector2(local.x, local.z).magnitude), -1f, 1f);
        if (PlayerController.BodySolve)
        {
            // 충격은 그대로 넣고 고개는 그것을 짧게 따라간다: 따라가는 동안 충격도 줄어들어 꼭대기가 충격의 0.58배이므로, 꼭대기가 예전과 같게 1.7배로 넣는다
            m.kickInPitch -= 3.5f * 1.7f * strength;
            m.kickInYaw -= side * 5f * 1.7f * strength;
            m.kickInRoll += side * 4f * 1.7f * strength;
            return;
        }
        m.kickPitch -= 3.5f * strength;              // 고개가 뒤로 젖혀진다
        m.kickYaw -= side * 5f * strength;           // 맞은 쪽의 반대로 돈다
        m.kickRoll += side * 4f * strength;
    }

    // ---------- 연출 ----------

    // target을 바라보는 짧은 연출. 그동안 조작을 막고 피해를 받지 않으며, 끝나고 0.6초 더 지켜 준다
    public static void Cinematic(Vector3 target, float seconds, float fovZoom)
    {
        var m = Get();
        if (m == null || m.cine != null) return;
        m.cine = m.StartCoroutine(m.CinematicRoutine(target, seconds, fovZoom));
    }

    // 하늘을 올려다보는 연출 (붉은 밤 시작)
    public static void LookUp(float seconds)
    {
        var m = Get();
        if (m == null) return;
        var t = m.transform;
        var flat = t.forward; flat.y = 0;
        if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
        Cinematic(t.position + flat.normalized * 6f + Vector3.up * 14f, seconds, 6f);
    }

    bool heldBusy;

    IEnumerator CinematicRoutine(Vector3 target, float seconds, float fovZoom)
    {
        var pc = PlayerController.Instance;
        heldBusy = pc != null && !pc.ScriptBusy;
        if (heldBusy) pc.ScriptBusy = true;
        cineTarget = target;
        float t = 0;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            guardUntil = Time.time + 0.6f;
            float u = t / seconds;
            // 0.3까지 돌아보고, 0.75까지 머물고, 끝까지 돌아온다
            cineWeight = u < 0.3f ? Mathf.SmoothStep(0, 1, u / 0.3f) : u < 0.75f ? 1f : Mathf.SmoothStep(1, 0, (u - 0.75f) / 0.25f);
            cineFov = -fovZoom * cineWeight;
            yield return null;
        }
        cineWeight = 0; cineFov = 0;
        Release();
        cine = null;
    }

    void Release()
    {
        var pc = PlayerController.Instance;
        if (heldBusy && pc != null) pc.ScriptBusy = false;
        heldBusy = false;
        guardUntil = Time.time + 0.6f;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        float k = 1f - Mathf.Exp(-11f * dt);
        kickPitch = Mathf.Lerp(kickPitch, 0, k);
        kickYaw = Mathf.Lerp(kickYaw, 0, k);
        kickRoll = Mathf.Lerp(kickRoll, 0, k);
        // 맞은 충격: 고개가 0.04초쯤에 걸쳐 따라가고(빠른 시작, 끊김 없음) 충격은 예전 빠르기로 사라진다.
        // 프레임이 길어도(30 fps 아래) 한 프레임에 꺾이지 않게 1/240초 조각으로 나눠 셈한다
        if (Mathf.Abs(kickInPitch) + Mathf.Abs(kickInYaw) + Mathf.Abs(kickInRoll) > 1e-3f)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(dt * 240f), 1, 60);
            float h = dt / n, kh = 1f - Mathf.Exp(-11f * h), fh = 1f - Mathf.Exp(-55f * h);
            for (int s = 0; s < n; s++)
            {
                kickPitch += (kickInPitch - kickPitch) * fh; kickYaw += (kickInYaw - kickYaw) * fh; kickRoll += (kickInRoll - kickRoll) * fh;
                kickInPitch = Mathf.Lerp(kickInPitch, 0, kh); kickInYaw = Mathf.Lerp(kickInYaw, 0, kh); kickInRoll = Mathf.Lerp(kickInRoll, 0, kh);
            }
        }
        fovPunch = Mathf.Lerp(fovPunch, 0, 1f - Mathf.Exp(-7f * dt));

        transform.localRotation *= Quaternion.Euler(kickPitch, kickYaw, kickRoll);
        if (cineWeight > 0)
        {
            var look = Quaternion.LookRotation(cineTarget - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, cineWeight);
        }
        float add = fovPunch + cineFov;
        if (cam != null && Mathf.Abs(add) > 0.01f) cam.fieldOfView += add; // PlayerController가 매 프레임 FOV를 다시 정하므로 쌓이지 않는다
    }
}
