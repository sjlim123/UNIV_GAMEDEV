using System.Collections;
using UnityEngine;

// 102동 보스 방 = 옥탑 기계실 (2026-12-01, 사용자 "보스전 진입식으로 해서 다른 공간으로 이동", "옥탑 기계실", "상자를 보스 방 안으로",
// "나갈수 있도록 하되 보스전은 매번 초기화").
// 옥상 남쪽 끝의 철문을 열면 화면이 어두워졌다가 기계실 안으로, 안의 철문으로 다시 옥상으로 나온다 (같은 높이의 먼 곳에 지은 방이라 떨어짐 판정이 없다).
// 들어올 때마다 보스는 처음 자리·처음 체력으로 돌아간다 (이미 쓰러뜨렸으면 그대로). 통신 중계기함은 방 안쪽 벽에 있고, 보스가 살아 있으면 뜯을 수 없다 (LootCache.guard)
public class BossRoom : MonoBehaviour
{
    public static BossRoom Instance { get; private set; }

    public Transform outsideSpot; // 옥상 철문 앞 (나오면 여기, 철문을 등진다)
    public Transform insideSpot;  // 기계실 철문 안쪽 (들어가면 여기)
    public Transform bossSpot;    // 보스가 서는 자리 (중계기함 앞)
    public LootCache cache;

    public Zombie Boss { get; private set; }
    public bool PlayerInside { get; private set; }

    const float FadeSeconds = 0.35f;
    bool busy, warned;

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    // CityDirector가 보스를 지은 뒤 알려 준다
    public void Register(Zombie boss)
    {
        Boss = boss;
        if (cache != null) cache.guard = boss;
    }

    public bool Busy => busy;

    public void Enter() { if (!busy) StartCoroutine(Move(true)); }
    public void Leave() { if (!busy) StartCoroutine(Move(false)); }

    IEnumerator Move(bool inside)
    {
        var gm = GameManager.Instance;
        var pc = PlayerController.Instance;
        if (gm == null || pc == null) yield break;
        busy = true;
        ProceduralAudio.PlayAt(ProceduralAudio.DoorSlam(), pc.transform.position, 0.7f, 0.85f);
        yield return gm.UI.Fade(1f, FadeSeconds);

        // 보스전은 들어올 때마다 처음부터 (쓰러뜨렸으면 그대로 둔다)
        if (inside && Boss != null && !Boss.IsDead && bossSpot != null) Boss.ResetToSpot(bossSpot.position, bossSpot.rotation);
        var to = inside ? insideSpot : outsideSpot;
        if (to != null)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false; // 켜 둔 채로는 자리를 옮겨도 CharacterController가 제자리로 되돌린다
            pc.transform.SetPositionAndRotation(to.position, Quaternion.Euler(0, to.eulerAngles.y, 0));
            if (cc != null) cc.enabled = true;
        }
        PlayerInside = inside;
        yield return null; // 한 프레임 쉬어 카메라·그림자가 새 자리를 따라온 뒤에 밝힌다
        yield return gm.UI.Fade(0f, FadeSeconds);
        if (inside && Boss != null && !Boss.IsDead && !warned)
        {
            warned = true;
            gm.UI.ShowMessage("기계실 안 어둠 속에서 무언가 숨을 쉰다.", 3f);
        }
        busy = false;
    }
}
