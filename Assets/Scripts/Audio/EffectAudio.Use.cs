using UnityEngine;

// 아이템을 쓸 때(우클릭) 나는 소리: 쓰는 몸짓(PlayerHands.UseMove)의 박자에 맞춰 소리 조각을 하나씩 낸다.
// Resources/Audio/Use/<소리>_<0~2>.wav (Higgsfield Seed Audio로 만든 폴리 녹음)를 번갈아 쓴다. 녹음이 없으면 그 조각은 조용히 건너뛴다.
// (2026-12-04 모션 다듬기 5부터 손이 있으면 PlayerHands.Use.cs의 박자표(DrinkBeats 등)를 쓰고, 녹음의 가장 큰 순간이 그 박자에 오게 미리 낸다. 아래 At은 손 몸짓 없이 쓸 때와 예전 몸짓의 박자)
// 박자(At)는 몸짓 전체 길이에 대한 비율이다. 몸짓은 0~0.25 들어 올리고, 0.25~0.8 동안 아이템마다 다른 동작을 세 번(구급상자는 흔들기 네 번), 0.8~1 내린다.
//   물: 뚜껑 따기 → 꿀꺽 세 번 → 내리며 "하아"     통조림: 캔 따기 → 씹기 세 번     구운 고기: 가로로 들고 세 번 뜯어 먹기 (박자 MeatBiteAt, 몸짓 0~0.22 들기·0.84~1 내리기)
//   붕대: 찢기 → 감기 세 번     구급상자: 걸쇠 열기 → 안의 물건 달그락 두 번
public static partial class EffectAudio
{
    const string UseFolder = "Audio/Use/";

    public struct UseCue
    {
        public readonly float At;      // 몸짓 비율 (0~1)
        public readonly string Sound;  // Resources/Audio/Use/ 안의 이름 (_0~2 앞까지)
        public readonly float Volume;
        public UseCue(float at, string sound, float volume) { At = at; Sound = sound; Volume = volume; }
    }

    // 몸짓 비율 → 가운데 동작 구간(hold, 0~1) 안의 자리
    static float Hold(float h) => 0.25f + 0.55f * h;

    static readonly UseCue[] DrinkCues =
    {
        new UseCue(0f, "drink_cap", 0.5f),
        // 꿀꺽: 병을 뒤로 기울이는 세 번 (gulp = sin(hold·6π))의 앞쪽
        new UseCue(Hold(1f / 12), "drink_gulp", 0.6f),
        new UseCue(Hold(5f / 12), "drink_gulp", 0.6f),
        new UseCue(Hold(9f / 12), "drink_gulp", 0.6f),
        new UseCue(0.82f, "drink_breath", 0.3f),
    };
    static readonly UseCue[] CanCues =
    {
        new UseCue(0f, "can_open", 0.5f),
        // 씹기: 세 번 베어 무는 꼭대기 (|sin(hold·3π)|)
        new UseCue(Hold(1f / 6), "eat_chew", 0.55f),
        new UseCue(Hold(3f / 6), "eat_chew", 0.55f),
        new UseCue(Hold(5f / 6), "eat_chew", 0.55f),
    };
    // 먹기(Eat) 몸짓의 고기 소리 박자: 새로 생길 '먹기' 아이템의 기본 (구운 고기는 아래 MeatTearCues)
    static readonly UseCue[] MeatCues =
    {
        new UseCue(Hold(1f / 6), "meat_bite", 0.6f),
        new UseCue(Hold(3f / 6), "meat_bite", 0.55f),
        new UseCue(Hold(5f / 6), "meat_bite", 0.6f),
    };
    // 구운 고기 뜯어 먹기(UseGesture.EatMeat)의 박자 (몸짓 비율, 1.5초 몸짓에서 0.45·0.76·1.07초).
    // PlayerHands가 이 박자에 맞춰 살을 물고 잡아채며 화면을 당긴다: 고칠 때는 이 표만 고치면 손짓·화면 당김·소리가 함께 옮겨진다.
    // MeatTearCues보다 위에 둔다 (같은 파일의 정적 필드는 적힌 순서대로 채워진다)
    public static readonly float[] MeatBiteAt = { 0.3f, 0.5067f, 0.7133f };
    static readonly UseCue[] MeatTearCues =
    {
        new UseCue(MeatBiteAt[0], "meat_bite", 0.6f),
        new UseCue(MeatBiteAt[1], "meat_bite", 0.55f),
        new UseCue(MeatBiteAt[2], "meat_bite", 0.6f),
    };
    static readonly UseCue[] BandageCues =
    {
        new UseCue(0f, "bandage_tear", 0.45f),
        // 감기: 팔뚝 둘레를 도는 세 바퀴 (a = hold·6π)
        new UseCue(Hold(0.04f), "bandage_wrap", 0.35f),
        new UseCue(Hold(0.37f), "bandage_wrap", 0.35f),
        new UseCue(Hold(0.70f), "bandage_wrap", 0.4f),
    };
    static readonly UseCue[] MedkitCues =
    {
        new UseCue(0f, "medkit_open", 0.5f),
        // 흔들기 네 번 (sin(hold·8π)) 동안 안의 물건이 달그락
        new UseCue(Hold(0.02f), "medkit_rattle", 0.4f),
        new UseCue(Hold(0.5f), "medkit_rattle", 0.3f),
    };
    static readonly UseCue[] NoCues = new UseCue[0];

    // 이 아이템을 쓸 때의 소리 박자. 녹음이 하나도 없으면 빈 배열 (그때는 예전 바스락 소리를 쓴다)
    public static UseCue[] UseCues(string itemId, UseGesture gesture)
    {
        UseCue[] cues;
        switch (itemId)
        {
            case "water": cues = DrinkCues; break;
            case "canned_food": cues = CanCues; break;
            case "cooked_meat": cues = MeatTearCues; break;
            case "bandage": cues = BandageCues; break;
            case "medkit": cues = MedkitCues; break;
            default:
                // 나중에 생길 아이템: 몸짓에 맞는 소리 (먹기는 통조림처럼 씹기만)
                cues = gesture == UseGesture.Drink ? DrinkCues : gesture == UseGesture.EatMeat ? MeatTearCues : gesture == UseGesture.Eat ? MeatCues
                    : gesture == UseGesture.Bandage ? BandageCues : gesture == UseGesture.Medkit ? MedkitCues : NoCues;
                break;
        }
        return cues.Length > 0 && UseClip(cues[cues.Length - 1].Sound) != null ? cues : NoCues;
    }

    public static AudioClip UseClip(string sound) => Recorded(UseFolder, sound);

    // 몸짓 없이 썼을 때 (연출 중이거나 손이 감춰졌거나, 몸짓을 시작하기 전에 다음 사용에 밀렸을 때): 첫 소리 하나만 바로 낸다.
    // 녹음이 없는 아이템은 GameManager.UseItem이 이미 바스락 소리를 냈으니 아무것도 하지 않는다
    public static void PlayUseNow(string itemId, UseGesture gesture)
    {
        var cues = UseCues(itemId, gesture);
        if (cues.Length > 0) PlayUseCue(cues[0]);
    }

    // 박자 하나를 낸다 (같은 소리가 똑같이 들리지 않게 음높이를 조금씩 바꾼다)
    public static void PlayUseCue(UseCue cue)
    {
        var clip = UseClip(cue.Sound);
        if (clip != null) ProceduralAudio.Play2D(clip, cue.Volume, Random.Range(0.96f, 1.04f));
    }
}
