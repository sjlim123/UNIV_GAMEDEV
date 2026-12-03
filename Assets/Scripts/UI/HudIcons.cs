using System.Collections.Generic;
using UnityEngine;

// HUD 아이콘 (UI 개편 2, 2026-12-03): 그늘·반짝임·외곽선 없는 한 가지 색 실루엣 (사용자 예시: 롱 다크 소지품 화면 위쪽 아이콘).
// 전에는 입체감 있는 색 그림을 코드로 그렸는데 이모티콘 같다는 의견으로 바꿨다.
// 그림은 Resources/HudIcons/<이름>.png (256px, 흰색 + 알파, 가장자리만 살짝 거칠다). 색은 Image.color로 입힌다: 보통 Tint, 위험할 때 Alert.
// 이름: heart 체력, bottle 갈증, meat 배고픔, bolt 스테미너·전력, flashlight 손전등, battery 건전지, hourglass 남은 시간, moon 붉은 밤,
//       sun 맑음, rain 비, fog 안개, snow 눈·한파, thermo 체온, bunker 방공호(나침반 표식·방공호 시간 판)
// 원본 모양은 Docs/UI개편_미리보기/2_아이콘_2D/시안페이지/index.html 의 ICONS (결 A)
public static class HudIcons
{
    // 아이콘 기본 색: 옅은 회백색 (글자색 Pale보다 덜 누렇다)
    public static readonly Color Tint = new Color(0.86f, 0.84f, 0.80f);

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string name)
    {
        if (cache.TryGetValue(name, out var s) && s != null) return s;
        var tex = Resources.Load<Texture2D>("HudIcons/" + name);
        if (tex == null)
        {
            Debug.LogWarning("HudIcons: 그림이 없다 - " + name);
            tex = Texture2D.whiteTexture;
        }
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.name = "HudIcon_" + name;
        cache[name] = s;
        return s;
    }
}
