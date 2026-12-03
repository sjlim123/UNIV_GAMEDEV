using UnityEngine;

// 유니티는 파일 이름과 같은 클래스만 씬에 저장하므로 BossRoom.cs와 나눠 둔다
// 기계실 철문 (옥상 쪽 = 들어간다, 기계실 쪽 = 나간다)
public class BossRoomDoor : Interactable
{
    public BossRoom room;
    public bool inside; // 기계실 안쪽 문인가

    bool BossAlive => room != null && room.Boss != null && !room.Boss.IsDead;

    public override string Prompt => inside ? "기계실 철문 - 옥상으로 나간다" : "옥탑 기계실 철문 - 들어간다";
    public override bool CanInteract => room != null && !room.Busy;
    public override string Info => inside
        ? (BossAlive ? "나갔다 다시 들어오면 놈도 처음부터다" : null)
        : (BossAlive ? "안에서 묵직한 숨소리가 난다 · 통신 중계기함은 이 안에 있다" : "통신 중계기함은 이 안에 있다");

    float breathTimer = 3f;

    // 안내 글대로 '안에서 묵직한 숨소리': 보스가 살아 있고 플레이어가 옥상 쪽 철문 가까이(7 m) 있으면
    // 몇 초마다 그 보스의 낮은 신음이 문 너머에서 작고 먹먹하게 새어 나온다 (2026-12-03)
    void Update()
    {
        if (inside || !BossAlive || room.PlayerInside) return;
        var pc = PlayerController.Instance;
        if (pc == null || (pc.transform.position - transform.position).sqrMagnitude > 7f * 7f) return;
        breathTimer -= Time.deltaTime;
        if (breathTimer > 0f) return;
        breathTimer = Random.Range(5f, 9f);
        var c = EffectAudio.EnemyVoice(room.Boss.Kind, "groan");
        if (c == null) c = ProceduralAudio.ZombieGroan();
        if (c != null) ProceduralAudio.PlayAt3D(c, transform.position, 0.22f, Random.Range(0.75f, 0.85f), 14f);
    }

    public override void Interact(PlayerInteractor player)
    {
        if (room == null) return;
        if (inside) room.Leave();
        else room.Enter();
    }
}
