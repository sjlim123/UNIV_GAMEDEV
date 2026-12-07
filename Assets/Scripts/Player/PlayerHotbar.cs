using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 핫바: 1~8 / 마우스 휠로 칸 선택, 사용 키(기본 우클릭) 사용, 버리기 키(기본 G). 선택한 칸의 아이템은 오른손에 든다.
// 칸마다 무엇을 놓을지는 GameState.Hotbar (소지품 창에서 끌어다 놓아 바꾼다)
// 가방·방어구·외투는 우클릭하면 장비 칸에 착용한다 (장비 칸으로 가면 소지품·핫바에서 빠진다)
public class PlayerHotbar : MonoBehaviour
{
    public static PlayerHotbar Instance { get; private set; }
    public const int Slots = 8;

    public int SelectedIndex { get; private set; }
    public string SelectedId { get; private set; }

    // 무기·도구를 손에 쥘 때 꺼내는 소리 (Interact/draw_weapon, 2026-12-03. 예전에는 소리 없음)
    bool drawReady;    // 첫 프레임(씬 시작)에 든 것은 소리 없이
    float drawSoundAt = -10f;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        var s = GameManager.Instance.State;
        s.SyncHotbar();

        if (!PlayerController.Instance.InputBlocked)
        {
            bool changed = false;
            for (int i = 0; i < Slots; i++)
                if (KeyBindings.Pressed(GameAction.Slot1 + i)) SelectedIndex = i;
            if (KeyBindings.Pressed(GameAction.DropItem) && SelectedId != null) { Drop(SelectedId); changed = true; }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) SelectedIndex = (SelectedIndex + Slots - 1) % Slots;
                else if (scroll < -0.1f) SelectedIndex = (SelectedIndex + 1) % Slots;
            }
            if (KeyBindings.Pressed(GameAction.UseItem) && SelectedId != null) { UseSelected(); changed = true; }
            // 사용·장착·버리기로 소지품이 바뀌었으면 핫바를 다시 맞춘다 (장착한 가방·방어구·외투는 소지품에서 빠진다)
            if (changed) s.SyncHotbar();
        }

        SelectedIndex = Mathf.Clamp(SelectedIndex, 0, Slots - 1);
        string before = SelectedId;
        SelectedId = s.Hotbar[SelectedIndex];
        if (drawReady && SelectedId != null && SelectedId != before) DrawSound(SelectedId);
        drawReady = true;
    }

    // 무기(새총 포함)나 라이터를 손에 쥐면 짧게 꺼내는 소리. 휠로 빠르게 넘길 때 겹치지 않게 0.3초 간격
    void DrawSound(string id)
    {
        var def = ItemDatabase.Get(id);
        if (!def.IsWeapon && id != ItemDatabase.LighterId) return;
        if (Time.unscaledTime - drawSoundAt < 0.3f) return;
        var c = EffectAudio.Interact("draw_weapon");
        if (c == null) return;
        drawSoundAt = Time.unscaledTime;
        // 손이 올라와 서는 박자에 소리의 가장 큰 순간이 오게 손 쪽에서 낸다 (PlayerHands.Equip.cs. 전에는 키를 누른 프레임에 냈다)
        float pitch = Random.Range(0.95f, 1.05f);
        if (PlayerHands.Instance != null) PlayerHands.Instance.QueueDraw(id, c, 0.4f, pitch);
        else ProceduralAudio.Play2D(c, 0.4f, pitch);
    }

    // 가방·방어구·외투를 메거나 입고 벗는 소리 (Interact/equip_gear, 2026-12-03). 없으면 예전 바스락. 제작대가 완성품을 바로 장착할 때도 쓴다
    public static void GearSound(float pitch)
    {
        var c = EffectAudio.Interact("equip_gear");
        if (c != null) ProceduralAudio.Play2D(c, 0.5f, pitch);
        else ProceduralAudio.Play2D(ProceduralAudio.Rustle(), 0.5f);
    }

    void UseSelected()
    {
        var gm = GameManager.Instance;
        var def = ItemDatabase.Get(SelectedId);
        if (def.IsConsumable) gm.UseItem(def.Id, gm.State.Carried);
        else if (def.Id == "flashlight") { if (PlayerFlashlight.Instance != null) PlayerFlashlight.Instance.Toggle(); } // 우클릭으로도 켜고 끈다 (손전등 키와 같다)
        else if (def.Id == "raw_meat") gm.UI.ShowMessage("생고기는 그냥 먹을 수 없다. 방공호 화로에서 구워야 한다.", 3f);
        else if (def.Id == ItemDatabase.LighterId) gm.UI.ShowMessage($"라이터를 들고 {KeyBindings.Label(GameAction.Attack)}하면 적에게 불을 붙인다. 방공호에서는 화로에 불을 붙인다.");
        else if (def.Weapon == WeaponKind.Swing) { if (PlayerCombat.Instance != null) PlayerCombat.Instance.Smash(def); } // 방망이: 두 손으로 내리찍기 (12-03)
        else if (def.IsWeapon) gm.UI.ShowMessage($"{def.Name}{Eun(def.Name)} 공격 키({KeyBindings.Label(GameAction.Attack)})로 " + (def.Weapon == WeaponKind.Sling ? $"돌을 쏜다. 돌 1개로 {gm.State.ShotsPerStone(def)}발." : "공격한다."));
        else if (def.Slot != EquipSlot.None) Equip(def.Id); // 가방·방어구·외투는 우클릭하면 장비 칸에 착용한다
        else if (def.Id == "fuel") gm.UI.ShowMessage($"연료통은 방공호 발전기에 넣는다 ({KeyBindings.Label(GameAction.Interact)}). 트럭 재료로도 쓴다.");
        else if (def.Id == "battery") gm.UI.ShowMessage($"배터리는 손전등이 다 닳았을 때 {KeyBindings.Label(GameAction.Reload)} 키를 눌러 갈아 끼운다.");
        else gm.UI.ShowMessage($"{def.Name}: {MaterialUse(def.Id)}다.");
    }

    // 소지품에서 count개를 손에서 버린다 (한 덩어리로): 바라보는 쪽 앞·아래로 휙 던져 중력으로 떨어지고, 둥근 것은 조금 굴러간다 (창문 밖으로도 던질 수 있다).
    // 가방·방어구도 소지품에 있으면 똑같이 버린다
    public void Drop(string id, int count = 1)
    {
        var s = GameManager.Instance.State;
        count = Mathf.Min(count, s.Carried.Count(id));
        if (count <= 0 || !s.Carried.Remove(id, count)) return;
        var hands = PlayerHands.Instance;
        var cam = Camera.main != null ? Camera.main.transform : transform;
        // 든 손(오른손 손목) 조금 앞에서 놓는다. 벽에 바짝 붙어 있으면 벽 앞에서
        // 두 손으로 든 상자(엔진)는 든 그 자리(바닥 가운데)에서 놓는다 (손목 앞에서 놓으면 화면 오른쪽에서 엔진이 하나 더 튀어나왔다)
        Vector3 from = hands != null && hands.RightWrist != null ? hands.DropFrom(id, hands.RightWrist.position + cam.forward * 0.12f) : cam.position + cam.forward * 0.45f + Vector3.down * 0.2f;
        from = Unblocked(cam.position, from, cam.forward);
        var dir = (cam.forward + Vector3.down * 0.35f).normalized;
        PickupItem.Throw(id, count, from, dir * 3.2f + Vector3.down * 0.4f, GetComponent<Collider>());
        if (hands != null) hands.PlayToss();
        if (hands != null && s.Carried.Count(id) == 0) hands.HideCarried(id); // 두 손으로 든 마지막 엔진: 던진 것과 든 것이 겹쳐 둘로 보이지 않게 든 것을 감춘다 (손은 그대로 놓는 몸짓)
        ProceduralAudio.Play2D(ProceduralAudio.Rustle(), 0.4f);
    }

    // 눈에서 놓는 자리까지 벽·가구가 막으면 그 앞에서 놓는다. 플레이어 자신의 충돌체(CharacterController)는 세지 않는다:
    // 예전에는 그것에 걸려 버린 물건이 늘 눈앞 2 cm에서 생겨 첫 몇 프레임 화면을 가렸다 (엔진처럼 큰 것은 화면 가득, 2026-12-04 플레이 사진에서 찾음)
    Vector3 Unblocked(Vector3 eye, Vector3 to, Vector3 forward)
    {
        var d = to - eye;
        float len = d.magnitude;
        if (len < 1e-4f) return to;
        float best = float.MaxValue;
        var at = to;
        foreach (var h in Physics.RaycastAll(eye, d / len, len, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider == null || h.collider.transform.IsChildOf(transform) || h.distance >= best) continue;
            best = h.distance;
            at = h.point - forward * 0.06f;
        }
        return at;
    }

    // ---------- 장비 칸 (핫바 우클릭과 가방 창이 함께 쓴다) ----------

    // 소지품의 가방·방어구·외투를 장비 칸에 착용한다. 칸에 있던 것은 소지품으로 돌아온다
    public static bool Equip(string id)
    {
        var gm = GameManager.Instance;
        var def = ItemDatabase.Get(id);
        if (!gm.State.Equip(id))
        {
            // 소지품에 있는데 못 바꾸면 무게 때문이다 (작은 가방으로 바꾸거나, 칸에서 나온 장비가 소지품에 들어갈 자리가 없다)
            if (def.Slot != EquipSlot.None && gm.State.Carried.Count(id) > 0)
                gm.UI.ShowMessage(def.Slot == EquipSlot.Backpack ? "이 가방으로 바꾸면 너무 무겁다." : "바꾸면 벗은 것이 소지품에 들어가지 않는다. 너무 무겁다.");
            return false;
        }
        GearSound(Random.Range(0.98f, 1.04f));
        gm.UI.ShowMessage(def.Slot == EquipSlot.Backpack
            ? $"{UIManager.ColoredName(id)}{Eul(def.Name)} 멨다. 들 수 있는 무게 +{def.CarryBonus:0.#} kg"
            : def.Slot == EquipSlot.Coat
            ? $"{UIManager.ColoredName(id)}{Eul(def.Name)} 입었다. 한파 날 체온이 절반 속도로 준다"
            : $"{UIManager.ColoredName(id)}{Eul(def.Name)} 입었다. 최대 체력 +{def.HealthBonus}");
        return true;
    }

    // 장비 칸에서 빼서 소지품에 넣는다. 뺄 수 없으면 이유를 알린다
    public static bool Unequip(EquipSlot slot)
    {
        var gm = GameManager.Instance;
        string id = gm.State.Equipped(slot);
        if (id == null) return false;
        if (!gm.State.Unequip(slot))
        {
            gm.UI.ShowMessage(UnequipBlockReason(slot));
            return false;
        }
        GearSound(Random.Range(0.9f, 0.96f)); // 벗을 때는 조금 낮게
        gm.UI.ShowMessage($"{UIManager.ColoredName(id)}{Eul(ItemDatabase.Name(id))} 벗어 소지품에 넣었다.");
        return true;
    }

    // 장비 칸에서 뺄 수 없는 이유 (뺄 수 있으면 null)
    public static string UnequipBlockReason(EquipSlot slot)
    {
        var s = GameManager.Instance.State;
        if (s.Equipped(slot) == null) return "장착한 것이 없다.";
        if (s.CanUnequip(slot)) return null;
        return slot == EquipSlot.Backpack ? "가방을 빼면 너무 무겁다" : "벗으면 소지품이 너무 무겁다";
    }

    // 핫바 아래·가방 창에 보여 줄 짧은 사용법
    public static string ActionHint(string id)
    {
        var def = ItemDatabase.Get(id);
        // 키 이름은 지금 키 설정에서 읽는다 (기본값이면 예전 글과 같다: 공격 = 좌클릭, 사용 = 우클릭). 전에는 '좌클릭/우클릭'이 글에 박혀 있어
        // 키를 바꿔도 안내가 그대로였다 (2026-12-06 점검)
        string atk = KeyBindings.Label(GameAction.Attack), useKey = KeyBindings.Label(GameAction.UseItem);
        if (def.IsConsumable) return $"{useKey}: 사용";
        var st = GameManager.Instance != null ? GameManager.Instance.State : null;
        float dmg = def.IsWeapon && st != null ? st.WeaponDamage(def) : def.Damage; // 부착물을 더한 공격력
        if (def.Weapon == WeaponKind.Sling) return $"{atk}: 쏘기 · 공격력 {dmg:0.#} · {SlingAmmoText()}";
        if (def.Weapon == WeaponKind.Stab) return $"{atk}: 찌르기 · 공격력 {dmg:0.#}";
        if (def.Weapon == WeaponKind.Swing) return $"{atk}: 휘두르기 · {useKey}: 두 손 내리찍기 · 공격력 {dmg:0.#}";
        if (def.IsWeapon) return $"{atk}: 휘두르기 · 공격력 {dmg:0.#}";
        if (def.Id == "flashlight") return $"{KeyBindings.Label(GameAction.Flashlight)}·{useKey}: 켜기/끄기 · {KeyBindings.Label(GameAction.Reload)}: 배터리 교체";
        if (def.Id == "raw_meat") return "날로는 못 먹는다 · 방공호 화로에서 굽기";
        if (def.Slot == EquipSlot.Backpack) return $"{useKey}: 장비 칸에 메기";
        if (def.Slot == EquipSlot.Armor || def.Slot == EquipSlot.Coat) return $"{useKey}: 장비 칸에 입기";
        if (def.Id == "fuel") return "방공호 발전기 연료 · 트럭 재료";
        if (def.Id == ItemDatabase.StonePouchId) return "가지고 있으면 돌 무게 0";
        if (def.Id == ItemDatabase.LighterId) return $"{KeyBindings.Label(GameAction.Attack)}: 불붙이기 ({GameBalance.Data.burnSeconds:0}초 화상) · 화로 불";
        string use = MaterialUse(def.Id);
        return def.Id == ItemDatabase.SlingAmmoId ? "새총 총알 · " + use : use;
    }

    // 새총에 남은 발 수와 가진 돌 (예: "남은 3발 · 돌 4개")
    public static string SlingAmmoText()
    {
        var s = GameManager.Instance.State;
        return $"남은 {s.SlingShots}발 · 돌 {s.Carried.Count(ItemDatabase.SlingAmmoId)}개";
    }

    // 재료를 어디에 쓰는지 (예: "제작대·화로 재료")
    public static string MaterialUse(string id)
    {
        var uses = new List<string>();
        if (UsedIn(ItemDatabase.Recipes, id)) uses.Add("제작대");
        if (UsedIn(ItemDatabase.SmeltRecipes, id)) uses.Add("화로");
        if (ItemDatabase.TruckParts.ContainsKey(id)) uses.Add("트럭");
        return uses.Count > 0 ? string.Join("·", uses) + " 재료" : "재료";
    }

    static bool UsedIn(List<Recipe> recipes, string id)
    {
        foreach (var r in recipes)
            if (r.Ingredients.ContainsKey(id)) return true;
        return false;
    }

    // 받침이 있으면 "을", 없으면 "를"
    public static string Eul(string word) => Josa(word, "을", "를", "을(를)");

    // 받침이 있으면 "은", 없으면 "는"
    public static string Eun(string word) => Josa(word, "은", "는", "은(는)");

    static string Josa(string word, string withFinal, string without, string unknown)
    {
        if (string.IsNullOrEmpty(word)) return unknown;
        char c = word[word.Length - 1];
        if (c < 0xAC00 || c > 0xD7A3) return unknown;
        return (c - 0xAC00) % 28 != 0 ? withFinal : without;
    }
}
