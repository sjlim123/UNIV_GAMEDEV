using UnityEngine;
using UnityEngine.UI;

// 보스 이름 카드 (2026-12-01): 보스를 처음 마주쳐 카메라가 돌아볼 때 화면 가운데 위에 큰 이름과 작은 부제를 띄운다.
// 0.25초에 걸쳐 나타나 머물다가 마지막 0.5초에 사라진다 (읽는 동안은 깜빡이지 않는다). 알림 띠(ShowMessage)와 따로 그린다
public partial class UIManager
{
    RectTransform bossCard;
    Text bossCardName, bossCardSub;
    CanvasGroup bossCardGroup;
    float bossCardTimer, bossCardLength;

    public void ShowBossCard(string name, string sub, float seconds = 2.8f)
    {
        if (bossCard == null)
        {
            if (hud == null) return;
            bossCard = NewRect("BossCard", hud.transform);
            Place(bossCard, new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(900, 120)); // 보스 머리 위 체력 이름표와 겹치지 않게 위로
            bossCardGroup = bossCard.gameObject.AddComponent<CanvasGroup>();
            bossCardGroup.blocksRaycasts = false;
            bossCardName = NewText(bossCard, "", 58, TextAnchor.MiddleCenter, Text, FontTitle);
            Place(bossCardName.rectTransform, new Vector2(0.5f, 1), Vector2.zero, new Vector2(900, 76));
            bossCardName.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.85f);
            bossCardSub = NewText(bossCard, "", 20, TextAnchor.MiddleCenter, Alert, FontSemiBold);
            Place(bossCardSub.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(900, 30));
            bossCardSub.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.85f);
        }
        bossCardName.text = name;
        bossCardSub.text = sub;
        bossCardLength = bossCardTimer = seconds;
        bossCard.SetAsLastSibling();
        bossCard.gameObject.SetActive(true);
        bossCardGroup.alpha = 0;
        // 보스 등장 음 (Interact/boss_sting, 2026-12-03). 2D, 녹음이 없으면 예전처럼 소리 없이
        var sting = EffectAudio.Interact("boss_sting");
        if (sting != null) ProceduralAudio.Play2D(sting, 0.75f);
    }

    // UIManager.Update가 부른다 (실시간: 히트스톱·연출 중에도 같은 속도)
    void UpdateBossCard()
    {
        if (bossCard == null || !bossCard.gameObject.activeSelf) return;
        bossCardTimer -= Time.unscaledDeltaTime;
        if (bossCardTimer <= 0) { bossCard.gameObject.SetActive(false); return; }
        float shown = bossCardLength - bossCardTimer;
        bossCardGroup.alpha = Mathf.Min(Mathf.Clamp01(shown / 0.25f), Mathf.Clamp01(bossCardTimer / 0.5f));
    }
}
