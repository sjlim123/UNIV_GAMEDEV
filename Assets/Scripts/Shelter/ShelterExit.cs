using UnityEngine;

public class ShelterExit : Interactable
{
    public override string Prompt => ShelterInvasion.ZombiesInside ? "출입구 - 감염자를 먼저 처치해야 한다" : "출입구 - 탐험 출발 (하루)";
    // 조준 설명 줄 (Tip이 켜져 있을 때 [F] 안내 아래에 흐리게)
    public override string Info => "나갔다 돌아오기까지 하루가 지난다";

    static bool HasWeapon(GameState s)
    {
        foreach (var kv in s.Carried.Sorted())
            if (ItemDatabase.Get(kv.Key).IsWeapon) return true;
        return false;
    }

    public override void Interact(PlayerInteractor player)
    {
        // 정전 때 들어온 좀비가 살아 있으면 출발할 수 없다
        if (ShelterInvasion.BlockedByZombies()) return;
        var gm = GameManager.Instance;
        var ui = gm.UI;
        var s = gm.State;
        ui.OpenPanel("탐험 출발", c =>
        {
            ui.Line(c, $"지금은 {s.Turn}일차 / {GameState.MaxTurns}일. 나갔다 돌아오기까지 하루가 지난다.");
            ui.Line(c, $"제한시간이 지나면 붉은 밤이 와서 {GameBalance.Data.redNightInterval:0}초마다 체력이 {GameBalance.Data.redNightDamage:0}씩 준다. 시간이 갈수록 감염자들이 늘어난다.");
            ui.Line(c, $"소지 무게 {s.Carried.Weight:0.0} / {s.CarryCapacity:0.0} kg", 22, UIManager.Dim);
            if (s.Carried.Count("flashlight") == 0) ui.Line(c, "! 손전등이 없다. 바깥은 칠흑같이 어둡다.", 22, UIManager.Danger);
            if (!HasWeapon(s)) ui.Line(c, "! 무기가 없다. 맨주먹으로는 버티기 힘들다.", 22, UIManager.Danger);
            if (s.Hunger < 25 || s.Thirst < 25) ui.Line(c, "! 배고픔이나 갈증이 심하다. 먼저 먹고 마시자.", 22, UIManager.Danger);
            if (s.Health < 40) ui.Line(c, "! 체력이 낮다. 침대에서 쉬거나 치료하자.", 22, UIManager.Danger);
            if (Weather.ForDay(s.Turn + 1, s.WeatherSeed) == WeatherKind.Snow && !s.WearsCoat)
                ui.Line(c, s.Carried.Count(ItemDatabase.WinterCoatId) > 0
                    ? "! 오늘 도시는 한파다. 방한 외투를 소지품 창 외투 칸에 입지 않으면 몸이 빨리 언다." // 가지고만 있으면 효과가 없다 (2026-12-06 외투 칸)
                    : "! 오늘 도시는 한파다. 방한 외투가 없으면 몸이 빨리 언다.", 22, UIManager.Danger);
            if (s.Power <= 0) ui.Line(c, "! 전력이 없어 방폭문이 열려 있다. 돌아와도 감염자들이 계속 들어온다.", 22, UIManager.Danger);
            string pace = EnemyPace.Warning(s.Turn); // 추격 속도가 오르기 며칠 전부터 경고
            if (pace != null) ui.Line(c, pace, 22, UIManager.Danger);
            string soon = Destinations.SoonLineFor(s); // 새 목적지가 열리기 며칠 전부터 알린다
            if (soon != null) ui.Line(c, soon, 20, UIManager.Dim);
            ui.Line(c, "");
            var choices = Destinations.Choices(s);
            bool lastDay = s.Turn >= GameState.MaxTurns; // 출발하면 하루가 넘어가 100일이 끝난다 (위의 붉은 경고 줄과 같은 날)
            System.Action<Destination> depart = d =>
            {
                // 창을 띄워 둔 사이에 좀비가 들어왔을 수도 있다
                if (ShelterInvasion.BlockedByZombies())
                {
                    ui.ClosePanel();
                    return;
                }
                gm.StartExpedition(d);
            };
            if (choices.Count <= 1)
            {
                // 갈 곳이 하나뿐이어도 목적지 카드(이름·한 줄 설명·위험·얻는 것·나오는 적)를 보여 주고 두 단추를 둔다
                if (choices.Count == 1)
                {
                    var dest = choices[0];
                    var rec = s.Record(dest.Id, false);
                    bool spent = dest.Rewards != null && dest.BlurbSpent != null && rec != null && rec.clears >= dest.Rewards.Length - 1;
                    ui.Line(c, dest.Name + $"   <size=18><color=#bdb8a8>제한시간 {Destinations.TimeLimit(dest) / 60:0}분 · {(spent ? dest.BlurbSpent : dest.Blurb)}</color></size>", 22, UIManager.Accent);
                    if (!string.IsNullOrEmpty(dest.Risk)) ui.Line(c, "    " + string.Format(dest.Risk, $"{Destinations.TimeLimit(dest) / 60:0}"), 18, UIManager.Danger);
                    InfoLines(ui, c, s, dest);
                    ui.Line(c, "");
                }
                var row = ui.Row(c);
                var go = ui.RowButton(row, "출발한다", () => depart(choices.Count == 1 ? choices[0] : null), true, 200);
                if (lastDay) UIManager.DangerButton(go); // 마지막 날: 나가면 그 자리에서 100일이 끝난다 (침대 창처럼 붉은 버튼. 2026-12-06 점검)
                ui.RowButton(row, "아직 아니다", ui.ClosePanel, true, 200);
            }
            else
            {
                // 갈 곳이 여럿이면 한 줄에 하나씩: 이름 (+ 아직 안 가 본 곳 표시) + 한 줄 설명 + 출발 단추, 그 아래 위험 안내
                ui.Line(c, "어디로 갈까", 22, UIManager.Accent);
                foreach (var d in choices)
                {
                    var dest = d;
                    var rec = s.Record(dest.Id, false);
                    bool fresh = dest != Destinations.City && (rec == null || rec.visits == 0);
                    bool spent = dest.Rewards != null && dest.BlurbSpent != null && rec != null && rec.clears >= dest.Rewards.Length - 1;
                    var row = ui.Row(c);
                    ui.RowLabel(row, dest.Name + (fresh ? "  <size=16><color=#d8a523>새 목적지</color></size>" : "") + $"   <size=17><color=#bdb8a8>제한시간 {Destinations.TimeLimit(dest) / 60:0}분 · {(spent ? dest.BlurbSpent : dest.Blurb)}</color></size>");
                    var go = ui.RowButton(row, "출발한다", () => depart(dest), true, 150);
                    if (lastDay) UIManager.DangerButton(go);
                    // 위험 안내의 {0}에는 그 목적지의 제한시간(분)을 넣는다 (Destinations.TimeLimit, 이름 줄의 분과 같다)
                    if (!string.IsNullOrEmpty(dest.Risk)) ui.Line(c, "    " + string.Format(dest.Risk, $"{Destinations.TimeLimit(dest) / 60:0}"), 18, UIManager.Danger);
                    InfoLines(ui, c, s, dest);
                }
                var last = ui.Row(c, false);
                ui.RowButton(last, "아직 아니다", ui.ClosePanel, true, 200);
            }
        });
    }

    // 목적지 카드의 흐린 줄: 얻는 것, 이번 탐험 날에 나오는 적, 다음에 새로 나오는 적. 모두 표(ItemDatabase·GameBalance·Destinations)에서 계산한다
    static void InfoLines(UIManager ui, RectTransform c, GameState s, Destination d)
    {
        int day = s.Turn + 1; // 출발하면 하루가 지나 그날 도착한다
        var b = GameBalance.Data;
        if (d == Destinations.City)
        {
            // 오늘(도착하는 날) 날씨 예보와 그 날씨의 규칙
            var w = Weather.ForDay(day, s.WeatherSeed);
            ui.Line(c, $"    오늘 날씨  <color=#d8a523>{Weather.Name(w)}</color> · {Weather.Rule(w)}", 18, UIManager.Dim);
            // 도시에 무작위로 놓이는 것 중 많이 나오는 5가지
            var loot = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, int>>(ItemDatabase.LootWeights);
            loot.Sort((x, y) => y.Value.CompareTo(x.Value));
            var names = new System.Collections.Generic.List<string>();
            for (int i = 0; i < loot.Count && i < 5; i++) names.Add(ItemDatabase.Get(loot[i].Key).Name);
            string trader = b.traderChance > 0 ? " · 가끔 잡상인" : "";
            ui.Line(c, $"    얻는 것  {string.Join("·", names)} 등{trader}", 18, UIManager.Dim);

            var enemies = new System.Collections.Generic.List<string>();
            EnemyStats next = null;
            foreach (var e in new[] { b.zombie, b.dog, b.leatherZombie, b.rangedZombie, b.heavyZombie, b.raider })
            {
                if (e.fromTurn <= day) enemies.Add(e == b.raider ? e.displayName + "(가끔)" : e.displayName);
                else if (next == null || e.fromTurn < next.fromTurn) next = e;
            }
            string soon = next != null ? $"   ·   {next.fromTurn}일차부터 {next.displayName}" : "";
            ui.Line(c, $"    나오는 적  {string.Join("·", enemies)}{soon}", 18, UIManager.Dim);
        }
        // 102동 같은 곳의 보상(중계기함)은 미리 알려 주지 않는다 (사용자 11-28: 가서 열어 봐야 안다)
    }

    float noticeClock = 6.5f; // 방공호에 들어와 이만큼 지난 뒤에 처음 살핀다 (도착 안내·일지가 지나간 뒤)

    // 새 목적지가 열렸으면 한 번 알린다 (Tip 스위치를 따른다). 다른 알림이나 창이 떠 있으면 사라질 때까지 기다린다
    void Update()
    {
        noticeClock -= Time.deltaTime;
        if (noticeClock > 0) return;
        noticeClock = 1f; // 그 뒤로는 1초에 한 번만 살핀다 (방공호에서 자고 일어나 날이 바뀌었을 수 있다)
        if (!GameSettings.Tips) return;
        var gm = GameManager.Instance;
        if (gm == null || gm.State == null || gm.IsGameOver || gm.IsTransitioning || gm.UI.IsBlocking || gm.UI.IsShowingMessage) return;
        var d = Destinations.PendingNotice(gm.State);
        if (d == null) return;
        if (!string.IsNullOrEmpty(d.UnlockNotice)) gm.UI.ShowMessage(d.UnlockNotice, 6f);
        gm.State.Record(d.Id).announced = true;
        gm.SaveGame();
    }
}
