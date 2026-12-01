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

    public override void Interact(PlayerInteractor player)
    {
        if (room == null) return;
        if (inside) room.Leave();
        else room.Enter();
    }
}
