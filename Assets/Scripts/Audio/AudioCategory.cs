using System.Collections.Generic;
using UnityEngine;

// 소리 종류 (설정 → 소리에서 종류마다 음량을 따로 정한다. 전체 음량은 AudioListener가 한꺼번에 줄인다)
public enum SoundCategory { Effects, Ambient, Enemy, UI }

// 계속 켜 두는 AudioSource(바람·웅웅거림·좀비 목소리 등)에 붙인다:
// 코드가 정한 음량 × 종류 음량으로 매 프레임 맞춘다. 코드가 음량을 바꾸면 그 값을 새 기준으로 삼는다.
// (한 번 울리고 사라지는 소리는 ProceduralAudio.PlayAt이 만들 때 종류 음량을 곱한다)
// 한 오브젝트에 AudioSource가 여럿이면 소리마다 하나씩 붙는다
public class AudioCategory : MonoBehaviour
{
    public SoundCategory category;

    AudioSource source;
    float baseVolume, applied = -1f;

    // src에 종류를 붙인다 (이미 붙어 있으면 종류만 바꾼다). 같은 오브젝트에 소리가 여럿이면 각각 따로 붙는다
    public static AudioSource Tag(AudioSource src, SoundCategory category)
    {
        if (src == null) return null;
        foreach (var c in src.GetComponents<AudioCategory>())
            if (c.source == src)
            {
                c.category = category;
                return src;
            }
        var tag = src.gameObject.AddComponent<AudioCategory>();
        if (tag == null) return src;
        tag.source = src;
        tag.category = category;
        return src;
    }

    static readonly List<AudioCategory> found = new List<AudioCategory>();

    // 코드가 정한 원래 음량 (종류 음량을 곱하기 전). 소리 크기를 읽어 조금씩 바꾸는 코드는 source.volume 대신 이것을 읽는다:
    // source.volume에는 이미 종류 음량이 곱해져 있어서, 그것을 읽어 더하거나 곱해 다시 쓰면 LateUpdate가 그 값을 새 기준으로 삼아
    // 종류 음량이 매 프레임 겹쳐 곱해진다 (2026-12-06 점검: 효과음·환경음을 90%만 해도 도입 컷씬의 심장 소리·바람이 거의 들리지 않았다).
    // 이번 프레임에 코드가 새 값을 이미 썼으면 그 값을, 종류가 붙지 않은 소리면 source.volume을 그대로 돌려준다
    public static float BaseVolume(AudioSource src)
    {
        if (src == null) return 0f;
        src.GetComponents(found);
        foreach (var c in found)
            if (c.source == src)
                return c.applied >= 0 && Mathf.Approximately(src.volume, c.applied) ? c.baseVolume : src.volume;
        return src.volume;
    }

    public static bool IsTagged(AudioSource src)
    {
        foreach (var c in src.GetComponents<AudioCategory>())
            if (c.source == src) return true;
        return false;
    }

    // 다른 스크립트의 Start가 원래 음량을 읽은 뒤(첫 LateUpdate)부터 맞춘다
    void LateUpdate()
    {
        if (source == null) return;
        if (applied < 0 || !Mathf.Approximately(source.volume, applied)) baseVolume = source.volume;
        float v = baseVolume * GameSettings.CategoryVolume(category);
        if (!Mathf.Approximately(source.volume, v)) source.volume = v;
        applied = source.volume;
    }
}
