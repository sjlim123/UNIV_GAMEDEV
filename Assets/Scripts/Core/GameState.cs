using System.Collections.Generic;
using UnityEngine;

// 씬이 바뀌어도 유지되는 한 판의 진행 상태. 저장 파일(SaveSystem)로 그대로 옮겨진다.
public class GameState
{
    public static int MaxTurns => GameBalance.Data.maxTurns;

    // 지금 며칠차인가 (화면의 'N일차'와 같은 숫자). 새 게임은 1일차에서 시작하고, 하루가 지날 때마다(탐험 출발·잠자기. 나갔다 돌아오기까지가 하루) 1씩 는다.
    // MaxTurns일차를 넘기면 끝난다 (GameManager.AdvanceTurn)
    public int Turn = 1;
    // 끝까지 넘긴 날 수 (1일차에는 0). 죽었을 때 '버틴 날'로 보여 준다
    public int DaysSurvived => Mathf.Max(0, Turn - 1);
    // 오늘을 넣어 남은 날 수 (1일차에는 MaxTurns, 마지막 날에는 1)
    public int DaysLeft => Mathf.Max(0, MaxTurns - Turn + 1);
    public float Health;
    public float Hunger;  // 0이 되면 턴마다 체력 감소
    public float Thirst;
    public float Power;   // 방공호 발전기 전력 (%)
    public float FlashlightCharge = 100f;
    // 손전등을 왼손에 꺼내 들고 있는가 (F로 꺼내고 넣는다. 씬을 옮기거나 저장해도 그대로)
    public bool FlashlightOut;
    // 탐험에 나가 있는 동안 저장되면 true (이어하기 때 탐험을 포기한 것으로 친다)
    public bool InExpedition;
    // 저장할 때 방공호 안에 살아 있던 침입 좀비 수 (이어하기 때 다시 들어온다)
    public int ShelterInvaders;

    public readonly Inventory Carried = new Inventory(); // 몸에 지닌 것
    public readonly Inventory Storage = new Inventory(); // 방공호 창고
    // 도시 트럭 정비소에 넣은 트럭 재료 (ItemDatabase.TruckParts만큼 모이면 탈출할 수 있다)
    public readonly Inventory Truck = new Inventory();

    // 장비 칸에 멘 가방·입은 방어구·입은 외투의 아이템 id (없으면 null). 장비 칸의 것은 무게에 들어가지 않는다 (소지품에 있으면 무게가 나간다)
    public string EquippedBackpack;
    public string EquippedArmor;
    public string EquippedCoat; // 방한 외투 (2026-12-06 외투 칸. 전에는 소지품에 있기만 해도 입은 것으로 쳤다)

    // 방공호에 화로를 설치했는가 (제작대에서 화로를 만들면 true)
    public bool FurnaceBuilt;
    // 처음 안내(Tutorial): 몇 번째 할 일인지, 줍기 단계에서 주운 개수, 한 번만 보여 준 힌트 비트
    public int TutorialStep, TutorialCount, HintsSeen;
    // 새총에 메겨 둔 돌로 더 쏠 수 있는 발 수 (0이면 다음에 쏠 때 돌 1개를 메긴다)
    public int SlingShots;
    public int WeatherSeed; // 날짜별 날씨를 정하는 씨앗 (새 게임마다 무작위, 옛 저장은 0)
    // 무기 부착물: 무기 종류(id)마다 칸별로 끼운 것. 같은 종류의 무기는 부착물을 함께 쓴다 (2026-11-30)
    public readonly List<WeaponMod> Mods = new List<WeaponMod>();

    public string ModOn(string weaponId, string slot)
    {
        foreach (var m in Mods) if (m.weapon == weaponId && m.slot == slot) return m.item;
        return null;
    }

    // 소지품의 부착물을 무기에 끼운다. 같은 칸에 있던 것은 소지품으로 돌아온다
    public bool AttachMod(string weaponId, string modId)
    {
        var w = ItemDatabase.Get(weaponId); var mod = ItemDatabase.Get(modId);
        if (!ItemDatabase.Fits(mod, w) || Carried.Count(modId) <= 0 || Carried.Count(weaponId) + Storage.Count(weaponId) <= 0) return false;
        Carried.Remove(modId, 1);
        string old = ModOn(weaponId, mod.ModSlot);
        Mods.RemoveAll(m => m.weapon == weaponId && m.slot == mod.ModSlot);
        Mods.Add(new WeaponMod { weapon = weaponId, slot = mod.ModSlot, item = modId });
        if (old != null) Carried.Add(old);
        return true;
    }

    // 무기에서 부착물을 빼서 소지품에 넣는다 (들 수 없으면 그대로 둔다)
    public bool DetachMod(string weaponId, string slot)
    {
        string old = ModOn(weaponId, slot);
        if (old == null || !CanCarry(old)) return false;
        Mods.RemoveAll(m => m.weapon == weaponId && m.slot == slot);
        Carried.Add(old);
        return true;
    }

    // 부착물을 더한 무기 수치
    public float WeaponDamage(ItemDef w)
    {
        float d = w.Damage;
        foreach (var slot in ItemDatabase.ModSlotsFor(w)) { var m = ModOn(w.Id, slot); if (m != null) d += ItemDatabase.Get(m).ModDamage; }
        return d;
    }
    public float WeaponDelay(ItemDef w)
    {
        float cut = 0;
        foreach (var slot in ItemDatabase.ModSlotsFor(w)) { var m = ModOn(w.Id, slot); if (m != null) cut += ItemDatabase.Get(m).ModDelayCut; }
        return w.AttackDelay * Mathf.Clamp01(1 - cut);
    }
    public int ShotsPerStone(ItemDef sling)
    {
        int n = ItemDatabase.ShotsPerStone;
        if (sling != null) foreach (var slot in ItemDatabase.ModSlotsFor(sling)) { var m = ModOn(sling.Id, slot); if (m != null) n += ItemDatabase.Get(m).ModShots; }
        return n;
    }

    // ---------- 핫바 ----------
    // 핫바 1~8번 칸에 놓은 아이템 id (비면 null). 새로 주운 아이템은 빈 칸에 저절로 들어가고,
    // 소지품 창에서 끌어다 놓아 칸을 바꾸거나 칸 밖으로 끌어 뺀다. 다 쓰거나 버려 소지품에서 없어지면 칸이 빈다
    public const int HotbarSlots = 8;
    public readonly string[] Hotbar = new string[HotbarSlots];
    // 지난번에 소지품에 있던 아이템 (핫바에서 뺀 아이템이 다시 저절로 들어가지 않게)
    readonly HashSet<string> hotbarKnown = new HashSet<string>();

    // 소지품과 핫바를 맞춘다 (매 프레임 PlayerHotbar가 부른다)
    public void SyncHotbar()
    {
        for (int i = 0; i < HotbarSlots; i++)
            if (Hotbar[i] != null && Carried.Count(Hotbar[i]) <= 0) Hotbar[i] = null;
        hotbarKnown.RemoveWhere(id => Carried.Count(id) <= 0);
        foreach (var kv in Carried.Sorted())
        {
            if (!hotbarKnown.Add(kv.Key) || HotbarIndex(kv.Key) >= 0) continue;
            int empty = System.Array.IndexOf(Hotbar, null);
            if (empty >= 0) Hotbar[empty] = kv.Key;
        }
    }

    public int HotbarIndex(string id) => id == null ? -1 : System.Array.IndexOf(Hotbar, id);

    // 핫바 slot번 칸에 id를 놓는다. 다른 칸에 있던 같은 아이템은 그 칸과 맞바꾼다 (id가 null이면 칸을 비운다)
    public void SetHotbar(int slot, string id)
    {
        if (slot < 0 || slot >= HotbarSlots) return;
        int from = HotbarIndex(id);
        if (from >= 0 && from != slot) Hotbar[from] = Hotbar[slot];
        Hotbar[slot] = id;
        if (id != null) hotbarKnown.Add(id);
    }

    // 칸끼리 맞바꾼다
    public void SwapHotbar(int a, int b)
    {
        if (a < 0 || b < 0 || a >= HotbarSlots || b >= HotbarSlots) return;
        var t = Hotbar[a];
        Hotbar[a] = Hotbar[b];
        Hotbar[b] = t;
    }

    // 가방의 무게 보너스는 가방마다 다르다 (낡은 +2 / 일반 +4 / 고급 +8)
    public float CarryCapacity => GameBalance.Data.carryCapacity + (EquippedBackpack != null ? ItemDatabase.Get(EquippedBackpack).CarryBonus : 0f);

    // 방어구를 입으면 최대 체력이 늘어난다 (가죽 +20 / 철 +40 / 합금 +60)
    public float MaxHealth => GameBalance.Data.playerMaxHealth + (EquippedArmor != null ? ItemDatabase.Get(EquippedArmor).HealthBonus : 0);

    public bool CanCarry(string id, int n = 1)
    {
        return Carried.Weight + Carried.UnitWeight(id) * n <= CarryCapacity + 0.001f;
    }

    // ---------- 장비 칸 ----------

    public string Equipped(EquipSlot slot) =>
        slot == EquipSlot.Backpack ? EquippedBackpack : slot == EquipSlot.Armor ? EquippedArmor : slot == EquipSlot.Coat ? EquippedCoat : null;

    void SetEquipped(EquipSlot slot, string id)
    {
        if (slot == EquipSlot.Backpack) EquippedBackpack = id;
        else if (slot == EquipSlot.Armor) EquippedArmor = id;
        else if (slot == EquipSlot.Coat) EquippedCoat = id;
    }

    public bool HasArmor => EquippedArmor != null;

    // 방한 외투를 입었는가 (외투 칸에 있을 때만. 체온·몸 모습·출발 경고가 함께 쓴다)
    public bool WearsCoat => EquippedCoat != null;

    // 장비를 바꾼 뒤에도 소지품을 감당할 수 있는가: 넣는 장비는 소지품에서 빠지고(무게 −), 칸에서 나오는 장비는 소지품으로 돌아온다(무게 +).
    // 가방 칸이면 들 수 있는 무게도 바뀐다. 이미 무게를 넘은 상태라도 넘친 만큼이 늘지 않으면 된다 (외투를 입어 가벼워지는 것은 언제나 된다)
    bool FitsAfter(float carriedAfter, float capacityAfter)
    {
        float over = carriedAfter - capacityAfter;
        return over <= 0.001f || over <= Carried.Weight - CarryCapacity + 0.001f;
    }

    // 소지품에 있는 장비를 장비 칸으로 옮긴다. 칸에 있던 것은 소지품으로 돌아온다.
    // 바꾼 뒤 무게를 감당할 수 있을 때만 바꾼다 (더 작은 가방으로 바꾸거나, 무거운 방어구가 소지품으로 돌아올 때)
    public bool CanEquip(string id)
    {
        var def = ItemDatabase.Get(id);
        if (def.Slot == EquipSlot.None || Carried.Count(id) == 0) return false;
        string old = Equipped(def.Slot);
        float after = Carried.Weight - Carried.UnitWeight(id) + (old != null ? Carried.UnitWeight(old) : 0f);
        float cap = def.Slot == EquipSlot.Backpack ? GameBalance.Data.carryCapacity + def.CarryBonus : CarryCapacity;
        return FitsAfter(after, cap);
    }

    // 소지품을 거치지 않고 장비 칸에 바로 넣는다 (제작대 완성품을 소지품에 넣을 자리가 없을 때). 칸에 있던 것을 돌려준다:
    // 부른 쪽이 소지품이나 창고에 넣는다 (2026-12-06)
    public string EquipDirect(string id)
    {
        var slot = ItemDatabase.Get(id).Slot;
        if (slot == EquipSlot.None) return null;
        string old = Equipped(slot);
        SetEquipped(slot, id);
        ClampHealth();
        return old;
    }

    public bool Equip(string id)
    {
        if (!CanEquip(id)) return false;
        var slot = ItemDatabase.Get(id).Slot;
        Carried.Remove(id);
        var old = Equipped(slot);
        SetEquipped(slot, id);
        if (old != null) Carried.Add(old);
        ClampHealth();
        return true;
    }

    // 장비 칸에서 빼서 소지품으로 옮긴다. 뺀 장비의 무게가 소지품에 더해지고 가방을 빼면 들 수 있는 무게도 줄어서, 그래도 감당할 수 있을 때만 뺀다
    public bool CanUnequip(EquipSlot slot)
    {
        string id = Equipped(slot);
        if (id == null) return false;
        float after = Carried.Weight + Carried.UnitWeight(id);
        float cap = slot == EquipSlot.Backpack ? GameBalance.Data.carryCapacity : CarryCapacity;
        return after <= cap + 0.001f;
    }

    public bool Unequip(EquipSlot slot)
    {
        if (!CanUnequip(slot)) return false;
        Carried.Add(Equipped(slot));
        SetEquipped(slot, null);
        ClampHealth();
        return true;
    }

    // 장비 칸에서 벗어 바로 버릴 수 있는가. 버린 장비는 소지품에 남지 않으니 장비 자신의 무게는 세지 않는다:
    // 방어구·외투는 언제나, 가방은 빼면 들 수 있는 무게가 줄어서 그래도 감당할 수 있을 때만 (2026-12-06 검토: 전에는 Unequip 검사를 그대로 써서
    // 소지품이 거의 차 있으면 버리기까지 막혔다)
    public bool CanDropEquipped(EquipSlot slot)
    {
        if (Equipped(slot) == null) return false;
        return slot != EquipSlot.Backpack || FitsAfter(Carried.Weight, GameBalance.Data.carryCapacity);
    }

    // 버리려고 벗는다: 칸에서 빼서 소지품에 잠깐 넣는다 (부른 쪽이 곧바로 PlayerHotbar.Drop으로 던진다)
    public bool UnequipForDrop(EquipSlot slot)
    {
        if (!CanDropEquipped(slot)) return false;
        Carried.Add(Equipped(slot));
        SetEquipped(slot, null);
        ClampHealth();
        return true;
    }

    // 몸에 지닌 것 전체: 소지품 + 장비 칸 셋 (탐험 일지가 나갈 때와 돌아올 때를 비교한다. 도시에서 입거나 벗어도 '쓴 것'·'챙겨 온 것'으로 세지 않게)
    public Dictionary<string, int> OnPersonSnapshot()
    {
        var d = Carried.Snapshot();
        foreach (var id in new[] { EquippedBackpack, EquippedArmor, EquippedCoat })
            if (id != null) d[id] = (d.TryGetValue(id, out var n) ? n : 0) + 1;
        return d;
    }

    // 방어구를 벗거나 바꿔 최대 체력이 줄면 체력도 그만큼 줄인다
    void ClampHealth() => Health = Mathf.Min(Health, MaxHealth);

    // ---------- 트럭 ----------

    public int TruckNeed(string id) => ItemDatabase.TruckParts.TryGetValue(id, out var n) ? Mathf.Max(0, n - Truck.Count(id)) : 0;

    public bool TruckComplete
    {
        get
        {
            foreach (var kv in ItemDatabase.TruckParts)
                if (Truck.Count(kv.Key) < kv.Value) return false;
            return true;
        }
    }

    // 소지품의 재료를 트럭에 넣는다 (필요한 만큼만). 넣은 개수를 돌려준다
    public int DeliverToTruck(string id)
    {
        int n = Mathf.Min(TruckNeed(id), Carried.Count(id));
        if (n <= 0) return 0;
        Carried.Remove(id, n);
        Truck.Add(id, n);
        return n;
    }

    public int Total(string id) => Carried.Count(id) + Storage.Count(id);

    // 창고에서 먼저 쓰고, 모자라면 소지품에서 쓴다
    public bool ConsumeFromAnywhere(string id, int n)
    {
        if (AdminMode.Items) return true; // 관리자 빌드: 제작·제련·연료에 재료가 들지 않는다 (AdminMode)
        if (Total(id) < n) return false;
        int fromStorage = System.Math.Min(n, Storage.Count(id));
        Storage.Remove(id, fromStorage);
        Carried.Remove(id, n - fromStorage);
        return true;
    }

    // ---------- 탐험 목적지 ----------

    // 목적지마다의 기록 (가 본 횟수, 보상 상자를 연 횟수, 열렸다고 알렸는지). 저장에 들어간다
    public readonly List<DestinationRecord> DestinationLog = new List<DestinationRecord>();

    // id 목적지의 기록. 없으면 새로 만들어 돌려준다 (create가 false면 null)
    public DestinationRecord Record(string id, bool create = true)
    {
        foreach (var r in DestinationLog)
            if (r.id == id) return r;
        if (!create) return null;
        var made = new DestinationRecord { id = id };
        DestinationLog.Add(made);
        return made;
    }

    public GameState() : this(true) { }

    GameState(bool startingKit)
    {
        var b = GameBalance.Data;
        if (startingKit) WeatherSeed = Random.Range(1, int.MaxValue); // 새 게임마다 날씨 순서가 다르다
        Health = b.startHealth;
        Hunger = b.startHunger;
        Thirst = b.startThirst;
        Power = b.startPower;
        if (!startingKit) return;

        Carried.Add("flashlight");
        Carried.Add("battery");
        Carried.Add("water");

        Storage.Add("water", 3);
        Storage.Add("canned_food", 3);
        Storage.Add("bandage", 2);
        Storage.Add("fuel", 1);
        Storage.Add("cloth", 2);
        Storage.Add("stick", 1);
        Storage.Add("metal", 1);
    }

    public SaveData ToSaveData()
    {
        var d = new SaveData
        {
            turn = Turn,
            health = Health,
            hunger = Hunger,
            thirst = Thirst,
            power = Power,
            flashlightCharge = FlashlightCharge,
            flashlightOut = FlashlightOut,
            inExpedition = InExpedition,
            shelterInvaders = ShelterInvaders,
            equippedBackpack = EquippedBackpack ?? "",
            equippedArmor = EquippedArmor ?? "",
            equippedCoat = EquippedCoat ?? "",
            furnaceBuilt = FurnaceBuilt,
            tutorialStep = TutorialStep,
            tutorialCount = TutorialCount,
            hintsSeen = HintsSeen,
            slingShots = SlingShots,
            weatherSeed = WeatherSeed,
            savedAt = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            gameVersion = UnityEngine.Application.version,
        };
        foreach (var kv in Carried.Sorted()) d.carried.Add(new ItemCount { id = kv.Key, count = kv.Value });
        foreach (var kv in Storage.Sorted()) d.storage.Add(new ItemCount { id = kv.Key, count = kv.Value });
        foreach (var kv in Truck.Sorted()) d.truck.Add(new ItemCount { id = kv.Key, count = kv.Value });
        foreach (var id in Hotbar) d.hotbar.Add(id ?? "");
        foreach (var m in Mods) d.mods.Add(new WeaponMod { weapon = m.weapon, slot = m.slot, item = m.item });
        foreach (var r in DestinationLog) d.destinations.Add(new DestinationRecord { id = r.id, visits = r.visits, clears = r.clears, announced = r.announced, lastBoss = r.lastBoss });
        return d;
    }

    public static GameState FromSaveData(SaveData d)
    {
        var s = new GameState(false)
        {
            Turn = d.Day,
            Health = d.health,
            Hunger = d.hunger,
            Thirst = d.thirst,
            Power = d.power,
            FlashlightCharge = d.flashlightCharge,
            FlashlightOut = d.flashlightOut,
            InExpedition = d.inExpedition,
            ShelterInvaders = d.shelterInvaders,
            FurnaceBuilt = d.furnaceBuilt,
            // 안내가 없던 옛 저장(이틀 넘게 지난 것 = 3일차 이후)은 안내를 건너뛴다
            TutorialStep = d.tutorialStep == 0 && d.Day >= 3 ? Tutorial.Steps.Length : d.tutorialStep,
            TutorialCount = d.tutorialCount,
            HintsSeen = d.hintsSeen,
            SlingShots = d.slingShots,
            WeatherSeed = d.weatherSeed,
        };
        // 이름이 바뀐 예전 아이템은 지금 아이템으로 바꾸고, 없어진 아이템은 건너뛴다
        bool legacy = d.saveFormat < 3;
        foreach (var c in d.carried) AddLoaded(s.Carried, c, legacy);
        foreach (var c in d.storage) AddLoaded(s.Storage, c, legacy);
        if (d.truck != null) foreach (var c in d.truck) AddLoaded(s.Truck, c, legacy);
        s.EquippedBackpack = ValidEquip(LoadedId(d.equippedBackpack, legacy), EquipSlot.Backpack);
        s.EquippedArmor = ValidEquip(LoadedId(d.equippedArmor, legacy), EquipSlot.Armor);
        s.EquippedCoat = ValidEquip(d.equippedCoat, EquipSlot.Coat);
        // 예전 저장(장비 칸이 없던 때): 소지품의 가방 하나를 장비 칸으로 옮긴다
        if (d.saveFormat < 2 && s.EquippedBackpack == null && s.Carried.Count("old_backpack") > 0) s.Equip("old_backpack");
        // 외투 칸이 없던 저장(5 전): 가지고 있던 방한 외투는 입은 것으로 쳤으므로 하나를 외투 칸으로 옮긴다 (입으면 가벼워지니 늘 된다)
        if (d.saveFormat < 5 && s.EquippedCoat == null && s.Carried.Count(ItemDatabase.WinterCoatId) > 0) s.Equip(ItemDatabase.WinterCoatId);
        // 핫바 칸 (예전 저장에는 없다: 소지품 순서대로 채운다)
        if (d.hotbar != null)
            for (int i = 0; i < d.hotbar.Count && i < HotbarSlots; i++)
            {
                string id = LoadedId(d.hotbar[i], legacy);
                if (!string.IsNullOrEmpty(id) && s.Carried.Count(id) > 0 && s.HotbarIndex(id) < 0) s.SetHotbar(i, id);
            }
        if (d.hotbar != null && d.hotbar.Count > 0)
            foreach (var kv in s.Carried.Sorted()) s.hotbarKnown.Add(kv.Key);
        // 탐험 목적지 기록 (예전 저장에는 없다: 아무 데도 가 보지 않은 것으로 시작한다). id가 빈 줄과 겹치는 줄은 버린다
        if (d.destinations != null)
            foreach (var r in d.destinations)
                if (r != null && !string.IsNullOrEmpty(r.id) && s.Record(r.id, false) == null)
                    s.DestinationLog.Add(new DestinationRecord { id = r.id, visits = r.visits, clears = r.clears, announced = r.announced, lastBoss = r.lastBoss });
        // 무기 부착물 (예전 저장에는 없다)
        if (d.mods != null)
            foreach (var m in d.mods)
                if (m != null && ItemDatabase.Items.ContainsKey(m.weapon ?? "") && ItemDatabase.Fits(ItemDatabase.Get(m.item), ItemDatabase.Get(m.weapon)) && s.ModOn(m.weapon, m.slot) == null)
                    s.Mods.Add(new WeaponMod { weapon = m.weapon, slot = m.slot, item = m.item });
        if (s.Carried.Count("flashlight") == 0) s.FlashlightOut = false;
        s.SyncHotbar();
        return s;
    }

    static string LoadedId(string id, bool legacy)
    {
        if (legacy && id != null && ItemDatabase.LegacyIds.TryGetValue(id, out var now)) return now;
        return id;
    }

    static void AddLoaded(Inventory inv, ItemCount c, bool legacy)
    {
        string id = LoadedId(c.id, legacy);
        if (id != null && ItemDatabase.Items.ContainsKey(id)) inv.Add(id, c.count);
    }

    static string ValidEquip(string id, EquipSlot slot)
    {
        if (string.IsNullOrEmpty(id) || !ItemDatabase.Items.TryGetValue(id, out var def) || def.Slot != slot) return null;
        return id;
    }
}

[System.Serializable]
public class ItemCount
{
    public string id;
    public int count;
}

// 탐험 목적지 한 곳의 기록 (저장 파일에 그대로 들어간다)
[System.Serializable]
public class WeaponMod
{
    public string weapon, slot, item;
}

[System.Serializable]
public class DestinationRecord
{
    public string id;
    public int visits, clears; // 가 본 횟수, 보상 상자를 연 횟수
    public bool announced;     // 열렸다는 안내를 이미 보여 줬다
    public string lastBoss;    // 지난번에 나온 보스 (ZombieKind 이름, 102동만. 같은 보스가 연달아 나오지 않게. 예전 저장에는 없다 = null)
}

[System.Serializable]
public class SaveData
{
    public int saveFormat = 5; // 2: 장비 칸·트럭 추가 / 3: 새 조합법 (아이템 이름 바뀜)·화로 설치·새총 / 4: 날짜(turn)를 1부터 센다 / 5: 외투 칸 (2026-12-06)
    public string gameVersion;
    public string savedAt;
    public int turn;
    // 며칠차인가 (1부터). saveFormat 3까지는 turn을 0부터 셌으므로 하루를 더해 읽는다
    public int Day => saveFormat < 4 ? turn + 1 : turn;
    public float health, hunger, thirst, power, flashlightCharge;
    public bool flashlightOut;
    public bool inExpedition;
    public int shelterInvaders;
    public string equippedBackpack, equippedArmor, equippedCoat;
    public bool furnaceBuilt;
    public int tutorialStep, tutorialCount, hintsSeen;
    public int slingShots;
    public List<ItemCount> truck = new List<ItemCount>();
    public List<ItemCount> carried = new List<ItemCount>();
    public List<ItemCount> storage = new List<ItemCount>();
    public List<DestinationRecord> destinations = new List<DestinationRecord>(); // 탐험 목적지 기록 (옛 저장에는 없다: 빈 목록으로 읽힌다)
    public List<WeaponMod> mods = new List<WeaponMod>(); // 무기 부착물 (2026-11-30, 옛 저장에는 없다)
    public int weatherSeed; // 날짜별 날씨 씨앗 (2026-11-30, 옛 저장에는 없다 = 0)
    public List<string> hotbar = new List<string>(); // 핫바 1~8번 칸 아이템 id ("" = 빈 칸)
}
