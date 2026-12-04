using System.Collections.Generic;
using UnityEngine;

// 꺼내기·넣기와 손가락 (2026-12-04 모션 다듬기 3단계. 사용자: "모든 모델링 모션이 부자연스럽기 때문에 다듬어야 합니다. 특히 플레이어 팔 동작",
// "모션과 소리 싱크를 중요히 작업해야 합니다").
// 전에는 무엇을 들든 손이 같은 직선으로 20 cm 내려갔다 올라왔고(방망이는 내려간 순간에도 윗부분이 화면에 남아 그 자리에서 바뀌었다),
// 손가락 다섯이 한꺼번에 오므려졌고, 꺼내는 소리와 손전등 딸깍은 키를 누른 프레임에 났다 (손이 아직 화면 밖일 때).
// 여기서 다루는 것:
//  - 바꿔 드는 길(SwapStyle): 쥐는 자세마다 다르다. 긴 것(방망이)은 옆으로 눕혀 내렸다가 세우며 올리고, 작은 것은 주머니 쪽에서, 매단 것(가방·연료통)은 느리게 올라와 흔들린다.
//    내릴 때는 손목이 먼저 꺾이고 점점 빨리 떨어진다. 올릴 때는 빨리 올라와 부드럽게 서고, 돌림은 늦게 따라와 조금 지나쳤다 돌아온다.
//    두 손으로 드는 것(엔진, PlayerHands.Carry.cs)은 예전 길 그대로다 (왼손이 그 길에 맞춰져 있다).
//  - 손가락(GrabPose): 새끼부터 검지, 마지막에 엄지 순으로, 뿌리 마디가 먼저 감긴다. 물건을 들고 올라올 때는 이미 반쯤 쥔 손으로 올라온다 (편 손바닥에 물건이 떠 있지 않게).
//  - 꺼내는 소리(QueueDraw): 녹음에서 가장 큰 순간(PeakOf)이 손이 올라와 서는 박자(DrawBeat)에 오게 낸다. 올리는 시간이 아이템마다 달라도 소리가 따라간다.
//  - 손전등 딸깍(LeftClick): 손이 올라온 뒤 엄지가 버튼을 누르고, 다 눌린 순간에 소리가 가장 크고 불이 바뀐다 (PlayerFlashlight가 박자를 센다).
public partial class PlayerHands
{
    // 시험·비교용: 끄면 예전 길·예전 손가락·예전 소리 박자 (전후 장면을 같은 판에서 찍는다)
    public static bool EquipSolve = true;

    struct SwapStyle
    {
        public float Down, Up;   // 내리는·올리는 시간 (초)
        public Vector3 Pos, Rot; // 다 내렸을 때: 손목 이동 (화면 m), 손 돌림 (도)
        public float Arc;        // 가는 길이 바깥으로 휘는 정도 (m)
        public float Over;       // 올라와서 지나쳤다 돌아오는 몫 (Rot의 비율)
        public float Swing;      // 매달린 물건이 올라온 뒤 흔들리는 각 (도)
    }

    static readonly SwapStyle SwapOld = new SwapStyle { Down = 0.14f, Up = 0.24f };
    static readonly SwapStyle SwapEmpty = new SwapStyle { Down = 0.12f, Up = 0.20f, Pos = new Vector3(0.04f, -0.20f, -0.09f), Rot = new Vector3(30f, 0f, -18f), Arc = 0.02f, Over = 0.06f };
    static readonly SwapStyle SwapSmall = new SwapStyle { Down = 0.13f, Up = 0.22f, Pos = new Vector3(0f, -0.22f, -0.12f), Rot = new Vector3(38f, 0f, -22f), Arc = 0.03f, Over = 0.07f };
    // 긴 것: 끝이 오른쪽 아래로 눕는다 (세운 채 내리면 윗부분이 화면에 남는다)
    static readonly SwapStyle SwapLong = new SwapStyle { Down = 0.15f, Up = 0.26f, Pos = new Vector3(0.08f, -0.30f, -0.10f), Rot = new Vector3(20f, 0f, -100f), Arc = 0.03f, Over = 0.07f };
    static readonly SwapStyle SwapKnife = new SwapStyle { Down = 0.13f, Up = 0.22f, Pos = new Vector3(0.03f, -0.22f, -0.12f), Rot = new Vector3(60f, 0f, -40f), Arc = 0.025f, Over = 0.10f };
    static readonly SwapStyle SwapHang = new SwapStyle { Down = 0.18f, Up = 0.32f, Pos = new Vector3(0.02f, -0.27f, -0.05f), Rot = new Vector3(14f, 0f, 0f), Arc = 0.01f, Swing = 9f };

    bool swapOut;    // 지금 내리는 중인가 (올리는 중이면 false)
    float swapAge;   // 올리기 시작한 뒤 흐른 시간 (초)
    float swapDir;   // 쓰는 곡선: 1 = 내리는 곡선, 0 = 올리는 곡선. 도중에 방향이 뒤집혀도 0.08초에 걸쳐 넘어가 손이 튀지 않는다
    float swapDepth; // 올리기 시작할 때 손이 내려가 있던 정도 (살짝 내렸다 올리면 매단 물건이 조금만 흔들린다)
    float swapHold;  // 다 내린 뒤 머문 시간
    const float SwapDwell = 0.05f; // 다 내린 뒤 이만큼 머물고 바꾼다: 완충을 거친 손이 실제로 바닥에 닿은 뒤에 물건이 바뀐다

    static SwapStyle StyleOf(HeldSpec s)
    {
        if (!EquipSolve) return SwapOld;
        if (s == null) return SwapEmpty;
        if (s.TwoHand) return SwapOld;
        switch (s.Pose)
        {
            case HoldPose.Upright: return SwapLong;
            case HoldPose.Knife: return SwapKnife;
            case HoldPose.Hook: return SwapHang;
            case HoldPose.HangLow: return SwapHang; // 늘어뜨려 든 것도 올라온 뒤 흔들린다
            default: return SwapSmall;
        }
    }

    bool TwoHandHeld => heldSpec != null && heldSpec.TwoHand; // 두 손으로 드는 물건 (PlayerHands.Carry.cs): 예전 바꿔 들기·밀치기·버리기를 쓴다
    bool OldSwap => !EquipSolve || TwoHandHeld;

    // UpdateSwap이 부른다: 내리는·올리는 시간. 부르는 김에 지금 어느 쪽인지 적어 둔다
    float SwapDown(float dt)
    {
        swapOut = true;
        swapDir = Mathf.MoveTowards(swapDir, 1f, dt / 0.08f);
        if (lower < 1f) swapHold = 0f;
        return StyleOf(heldSpec).Down;
    }

    float SwapUp(float dt)
    {
        if (swapOut) { swapOut = false; swapAge = 0f; swapDepth = lower; }
        swapAge += dt;
        swapHold = 0f;
        swapDir = Mathf.MoveTowards(swapDir, 0f, dt / 0.08f);
        return StyleOf(heldSpec).Up;
    }

    // UpdateSwap: 다 내렸다(lower 1). 이제 물건을 바꿔도 되는가 (예전 길은 곧바로)
    bool SwapSettled(float dt)
    {
        if (OldSwap) return true;
        swapHold += dt;
        return swapHold >= SwapDwell;
    }

    float GrabSeconds => EquipSolve ? 0.34f : 0.3f;

    // PoseRight: 예전 길의 몫 (새 길이면 0: SwapPose가 맡는다)
    float SwapLegacy() => OldSwap ? Ease(lower) : 0f;

    // PoseRight (달리기 줄 다음, 벽 줄 앞): 바꿔 드는 길을 손목 자리·손 방향에 얹는다
    void SwapPose(ref Vector3 wrist, ref Quaternion rot)
    {
        if (OldSwap) return;
        var st = StyleOf(heldSpec);
        bool swinging = st.Swing > 0f && !swapOut && swapAge < 3f;
        if (lower <= 0f && !swinging) return;
        // 내리는 곡선: 점점 빨리 떨어지고 손목이 먼저 꺾인다
        float lpDown = lower * lower, lrDown = Ease(Mathf.Clamp01(lower * 1.35f));
        // 올리는 곡선: 빨리 올라와 부드럽게 서고, 돌림은 늦게 따라와 조금 지나쳤다 돌아온다
        float lpUp = lower * lower * lower, lrUp = Mathf.Pow(Mathf.Clamp01((lower - 0.08f) / 0.92f), 1.5f);
        float over = Mathf.Sin(Mathf.PI * Mathf.Clamp01(1f - lower / 0.3f));
        lrUp -= st.Over * over * over;
        // 두 곡선은 lower 0과 1에서만 같다: 도중에 뒤집히면 swapDir가 0.08초에 걸쳐 넘어간다
        float lp = Mathf.Lerp(lpUp, lpDown, swapDir), lr = Mathf.Lerp(lrUp, lrDown, swapDir);
        wrist += st.Pos * lp + new Vector3(Mathf.Sin(Mathf.PI * lp) * st.Arc, 0f, 0f);
        var e = st.Rot * lr;
        if (swinging)
        {
            // 매단 물건: 올라오는 동안 흔들리기 시작해 1초 남짓 잦아든다 (1.7 Hz)
            float a = st.Swing * swapDepth * Mathf.Exp(-2.6f * swapAge);
            e.z += a * Mathf.Sin(2f * Mathf.PI * 1.7f * swapAge);
            e.x += 0.45f * a * Mathf.Sin(2f * Mathf.PI * 1.7f * swapAge - 1.1f) * Mathf.Clamp01(swapAge / 0.15f);
        }
        rot = Quaternion.Euler(e) * rot;
    }

    // PoseRight: 쥐는 손가락. grab 0 -> 1 (GrabSeconds)에 걸쳐 새끼·약지·중지·검지·엄지 순으로, 마디는 뿌리부터
    void GrabPose(float[] into)
    {
        if (OldSwap)
        {
            HandRig.Blend(HandRig.Open, gripPose, Ease(grab), into);
            return;
        }
        float start = heldSpec != null ? 0.5f : 0f; // 물건을 들었으면 반쯤 쥔 채 올라온다
        for (int f = 0; f < 5; f++)
        {
            float delay = f == 0 ? 0.28f : (4 - f) * 0.07f;
            for (int j = 0; j < 4; j++)
            {
                int i = f * 4 + j;
                float u = Mathf.Clamp01((grab - delay - Mathf.Max(0, j - 1) * 0.05f) / 0.5f);
                into[i] = Mathf.LerpUnclamped(HandRig.Open[i], gripPose[i], start + (1f - start) * Ease(u));
            }
        }
        // 휘두르는 동안은 손잡이를 조금 더 꽉 쥔다
        if (heldSpec != null && heldSpec.Grip == GripKind.Power && meleeEnv > 0f)
            for (int f = 1; f < 5; f++)
            {
                into[f * 4 + 1] += 3f * meleeEnv;
                into[f * 4 + 2] += 3f * meleeEnv;
            }
    }

    // ---------- 꺼내는 소리 ----------

    const float DrawBeat = 0.55f; // 올리는 시간의 이만큼 지난 때(손이 거의 다 올라와 서는 때)에 소리가 가장 크게
    AudioClip drawClip;
    float drawVolume, drawPitch;
    string drawFor;

    // PlayerHotbar가 부른다: id를 꺼내는 소리를 손이 올라오는 박자에 맞춰 낸다. 손이 감춰졌으면 바로 낸다
    public void QueueDraw(string id, AudioClip clip, float volume, float pitch)
    {
        if (clip == null) return;
        if (!EquipSolve || handsAway || handsRoot == null)
        {
            ProceduralAudio.Play2D(clip, volume, pitch);
            return;
        }
        drawClip = clip;
        drawVolume = volume;
        drawPitch = pitch;
        drawFor = id;
    }

    // UpdateSwap 첫 줄: 소리의 가장 큰 순간까지 남은 시간이 손이 올라와 설 때까지 남은 시간과 같아지면 낸다
    void SwapSound(string want)
    {
        if (drawClip == null) return;
        float remain;
        if (want != drawFor) remain = 0f; // 연출·쓰기 몸짓이 다른 것을 들게 했다: 미루지 않는다
        else if (want != heldId) remain = (1f - lower) * StyleOf(heldSpec).Down + (OldSwap ? 0f : Mathf.Max(0f, SwapDwell - swapHold)) + StyleOf(HeldItems.Get(want)).Up * DrawBeat;
        else remain = Mathf.Max(0f, lower - (1f - DrawBeat)) * StyleOf(heldSpec).Up;
        float lead = PeakOf(drawClip, 0.2f) / Mathf.Max(0.5f, drawPitch);
        if (remain > lead) return;
        // 가장 큰 순간이 바꿔 드는 시간보다 늦게 오는 녹음(앞이 조용한 것)은 모자라는 만큼 앞의 조용한 부분을 건너뛰어 낸다
        var src = ProceduralAudio.PlayAt(drawClip, Vector3.zero, drawVolume, drawPitch, 0f);
        float skip = want == drawFor ? Mathf.Min((lead - remain) * drawPitch, OnsetOf(drawClip)) : 0f;
        if (src != null && skip > 0.005f) src.time = Mathf.Min(skip, drawClip.length - 0.01f);
        drawClip = null;
    }

    // 녹음에서 가장 큰 순간 (시작부터 초, 0.01초 창의 에너지가 가장 큰 곳). 읽지 못하면 fallback
    static readonly Dictionary<AudioClip, float> peaks = new Dictionary<AudioClip, float>();
    static readonly Dictionary<AudioClip, float> onsets = new Dictionary<AudioClip, float>();

    // 녹음에서 소리가 들리기 시작하는 때 (가장 큰 창 에너지의 2%를 처음 넘는 창의 시작, 초). 그 앞은 건너뛰어도 들리는 부분이 잘리지 않는다
    static float OnsetOf(AudioClip clip)
    {
        PeakOf(clip);
        return clip != null && onsets.TryGetValue(clip, out float o) ? o : 0f;
    }

    public static float PeakOf(AudioClip clip, float fallback = 0f)
    {
        if (clip == null) return fallback;
        if (peaks.TryGetValue(clip, out float p)) return p;
        p = fallback;
        float onset = 0f;
        try
        {
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int n = clip.samples, ch = Mathf.Max(1, clip.channels);
            var data = new float[n * ch];
            if (n > 0 && clip.loadState == AudioDataLoadState.Loaded && clip.GetData(data, 0))
            {
                int win = Mathf.Max(1, clip.frequency / 100);
                float best = -1f;
                for (int s = 0; s + win <= n; s += win)
                {
                    float e = 0f;
                    for (int k = s * ch, end = (s + win) * ch; k < end; k++) e += data[k] * data[k];
                    if (e > best) { best = e; p = (s + win * 0.5f) / clip.frequency; }
                }
                for (int s = 0; s + win <= n; s += win)
                {
                    float e = 0f;
                    for (int k = s * ch, end = (s + win) * ch; k < end; k++) e += data[k] * data[k];
                    if (e > best * 0.02f) { onset = (float)s / clip.frequency; break; }
                }
            }
        }
        catch (System.Exception) { p = fallback; onset = 0f; }
        peaks[clip] = p;
        onsets[clip] = onset;
        return p;
    }

    // ---------- 왼손: 손전등 ----------

    float thumbAt = -10f;               // 엄지 누르기를 시작한 때
    int thumbClick = -1;                // 엄지를 누른 딸깍 번호 (같은 딸깍에 두 번 누르지 않게)
    readonly float[] leftPrev = new float[HandRig.PoseLength];

    // PlayerFlashlight가 묻는다: 딸깍 박자를 손 동작에 맞출 수 있는가 (손이 보이지 않으면 예전처럼 바로)
    public bool TimesLightClick => EquipSolve && !handsAway && handsRoot != null && handsRoot.gameObject.activeInHierarchy;

    // PoseLeft (꺼내기·넣기 다음): 꺼낸 손이 올라오면 딸깍을 시작하게 하고, 불이 바뀌기 ThumbLead 초 전에 엄지를 누르기 시작한다
    const float LightAt = 0.4f, LeftUp = 0.26f; // 꺼낸 손이 이만큼 남았을 때(다 올라오기 0.1초 전) 불이 켜진다 / 왼손이 올라오는 시간 (PoseLeft)

    // 왼손을 내리는 시간: 빈손이 손전등을 가지러 갈 때는 빨리 (넣을 것이 없다), 손전등을 넣을 때는 예전대로
    float LeftDown(bool drawing) => EquipSolve && drawing && !leftHolds ? 0.10f : 0.16f;

    void LeftClick(float dt, bool hasLight)
    {
        if (flashlight == null || !EquipSolve) return;
        if (flashlight.DrawWaiting)
        {
            // 손이 LightAt만큼 올라왔을 때 불이 켜지게, 딸깍에 걸리는 시간(DrawLead)만큼 앞서 시작한다 (빈손을 내리는 동안에 시작할 수도 있다)
            float remain = hasLight != leftHolds ? (1f - leftSwap) * LeftDown(true) + (1f - LightAt) * LeftUp : Mathf.Max(0f, leftSwap - LightAt) * LeftUp;
            if (remain <= flashlight.DrawLead) flashlight.HandReady();
        }
        float f = flashlight.FlipIn;
        if (f >= 0f && f <= PlayerFlashlight.ThumbLead + dt * 0.5f && flashlight.ClickId != thumbClick)
        {
            clickT = 0f;
            thumbAt = Time.time;
            thumbClick = flashlight.ClickId;
        }
    }

    // 불이 바뀐 것을 보고 엄지를 누르던 예전 길: 이미 박자에 맞춰 누르고 있으면 다시 누르지 않는다
    bool ThumbFree => Time.time - thumbAt > 0.3f;

    // 꺼내거나 넣는 왼손의 길 (swap 0 = 다 올라옴, 1 = 화면 아래): 바깥으로 휘어 주머니 쪽을 지나고 손목이 말렸다 풀린다
    void LeftSwap(float swap, ref Vector3 wrist, ref Quaternion forearm)
    {
        float arc = EquipSolve ? Mathf.Sin(Mathf.PI * swap) : 0f;
        wrist += new Vector3(-0.03f, -0.22f, -0.08f) * swap + new Vector3(-0.035f, 0f, -0.02f) * arc;
        forearm = Quaternion.Euler(40f * swap + 8f * arc, 0, -10f * swap + 18f * arc) * forearm;
    }

    // 왼손 손가락: 이번 프레임 목표(leftFingers)를 지난 프레임 자세(leftPrev)에서 따라간다 (오른손과 같은 빠르기. 전에는 곧바로 썼다)
    void LeftFingersKeep() => System.Array.Copy(leftFingers, leftPrev, HandRig.PoseLength);

    void LeftFingersApply(float dt)
    {
        if (EquipSolve && dt <= ArmSnapDt)
        {
            float k = 1 - Mathf.Exp(-dt * 28);
            for (int i = 0; i < HandRig.PoseLength; i++)
            {
                if (clickT < 1f && (i == 2 || i == 3)) continue; // 엄지 딸깍은 완충 없이: 다 눌린 순간이 소리·불과 같은 프레임이게
                leftFingers[i] = Mathf.Lerp(leftPrev[i], leftFingers[i], k);
            }
        }
        left.Apply(leftFingers);
    }
}
