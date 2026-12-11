using UnityEngine;

// 유니티는 파일 이름과 같은 클래스만 씬에 저장하므로 BossRoom.cs와 나눠 둔다
// 기계실 철문 (옥상 쪽 = 들어간다, 기계실 쪽 = 나간다)
public class BossRoomDoor : Interactable
{
    public BossRoom room;
    public bool inside; // 기계실 안쪽 문인가

    bool BossAlive => room != null && room.Boss != null && !room.Boss.IsDead;

    public override string Prompt => inside
        ? (room != null && room.Cleared ? "기계실 철문 - 나가기 · 방공호로 돌아가기" : "기계실 철문 - 옥상으로 나간다")
        : "옥탑 기계실 철문 - 들어간다";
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
        // 보스를 쓰러뜨린 뒤 안쪽 철문: 옥상으로 나갈지, 이 자리에서 곧장 방공호로 돌아갈지 고르는 창 (1.0.0, 임성진 12-11 "나가기와 방공호로 돌아가기 선택지")
        if (inside && room.Cleared && Application.isPlaying && GameManager.Instance != null) { OpenExitChoice(); return; }
        if (inside) room.Leave();
        else room.Enter();
    }

    // 창 모양은 도시 해치·대피소 골목의 돌아가기 창(CityExit.OpenReturnPanel)과 같다.
    // 나가기 = 지금처럼 옥상으로 나온다 (102동 안을 더 둘러보거나 걸어서 대피소 골목으로 간다). 방공호로 돌아가기 = 골목 표지판과 같은 귀환 (탐험 일지)
    void OpenExitChoice()
    {
        var gm = GameManager.Instance;
        var ui = gm.UI;
        ui.OpenPanel("기계실 철문", c =>
        {
            var city = CityDirector.Instance;
            float t = city != null ? city.TimeLeft : 0;
            ui.Line(c, "기계실이 조용해졌다. 옥상으로 나가거나, 여기서 바로 방공호로 돌아갈 수 있다.");
            if (city != null && city.IsRedNight) ui.Line(c, "붉은 밤이다! 체력이 계속 줄고 있다. 서둘러 돌아가자.", 22, UIManager.Danger);
            else ui.Line(c, $"붉은 밤까지 {(int)t / 60}:{(int)t % 60:00}. 돌아가면 오늘 탐험이 끝난다.", 20, UIManager.Dim);
            ui.Line(c, $"소지 무게 {gm.State.Carried.Weight:0.0} / {gm.State.CarryCapacity:0.0} kg", 20, UIManager.Dim);
            var row = ui.Row(c);
            ui.RowButton(row, "나가기", () => { ui.ClosePanel(); if (room != null) room.Leave(); }, true, 160);
            ui.RowButton(row, "방공호로 돌아가기", () => gm.ReturnToShelter(), true, 240); // 닫기는 창 머리의 닫기(ESC)
        });
    }
}
