using System.Collections.Generic;
using UnityEngine;

public enum ItemCategory { Health, Food, Equipment, Material }

// 장비 칸: 가방·방어구·외투는 소지품이 아니라 이 칸에 메거나 입는다 (외투 칸은 2026-12-06 추가. 전에는 가지고 있으면 입은 것으로 쳤다)
public enum EquipSlot { None, Backpack, Armor, Coat }

// 아이템 등급: 일반 < 희귀 < 고급 < 영웅 < 전설 < 신화
public enum ItemRarity { Common, Rare, Advanced, Heroic, Legendary, Mythic }

// 무기 종류: 휘두르기(방망이) / 찌르기(단검) / 쏘기(새총, 돌을 총알로 쓴다)
public enum WeaponKind { None, Swing, Stab, Sling }

public static class ItemRarityInfo
{
    public static string Name(ItemRarity r)
    {
        switch (r)
        {
            case ItemRarity.Rare: return "희귀";
            case ItemRarity.Advanced: return "고급";
            case ItemRarity.Heroic: return "영웅";
            case ItemRarity.Legendary: return "전설";
            case ItemRarity.Mythic: return "신화";
            default: return "일반";
        }
    }

    // 일반 회색 / 희귀 파랑 / 고급 초록 / 영웅 보라 / 전설 빨강 / 신화 노랑
    public static Color Color(ItemRarity r)
    {
        switch (r)
        {
            case ItemRarity.Rare: return new Color32(0x4A, 0x8F, 0xE6, 0xFF);
            case ItemRarity.Advanced: return new Color32(0x5B, 0xBD, 0x55, 0xFF);
            case ItemRarity.Heroic: return new Color32(0xA8, 0x67, 0xE0, 0xFF);
            case ItemRarity.Legendary: return new Color32(0xE0, 0x4A, 0x42, 0xFF);
            case ItemRarity.Mythic: return new Color32(0xE8, 0xB8, 0x36, 0xFF);
            default: return new Color32(0xA3, 0xA3, 0x9C, 0xFF);
        }
    }

    public static string Hex(ItemRarity r) => "#" + ColorUtility.ToHtmlStringRGB(Color(r));

    static readonly Dictionary<ItemRarity, Texture2D> backgrounds = new Dictionary<ItemRarity, Texture2D>();

    // 칸 배경 그림 (SurvivalInventory 패키지의 Resources/SurvivalInventory/Rarity/{등급}.png)
    public static Texture2D Background(ItemRarity r)
    {
        if (!backgrounds.TryGetValue(r, out var tex) || tex == null)
        {
            tex = Resources.Load<Texture2D>("SurvivalInventory/Rarity/" + r.ToString().ToLowerInvariant());
            backgrounds[r] = tex;
        }
        return tex;
    }
}

public class ItemDef
{
    public string Id;
    public string Name;
    public ItemCategory Category;
    public ItemRarity Rarity;
    public EquipSlot Slot; // 장비 칸 (없으면 None)
    public float Weight;
    public int Heal, Hunger, Thirst; // 사용했을 때 회복량
    public string Description;
    // 2D 아이콘 그림 이름 (Assets/Resources/ItemIcons/{이름}.png). 없으면 3D 모양을 찍어 쓴다
    public string Icon;
    public float CarryBonus;  // 가방: 장비 칸에 메면 늘어나는 무게(kg)
    public int HealthBonus;   // 방어구: 장비 칸에 입으면 늘어나는 최대 체력
    public WeaponKind Weapon; // 무기: 핫바에서 고르면 좌클릭으로 공격한다
    public float Damage, AttackDelay;
    // 무기 부착물 (2026-11-30): 무기의 부착물 칸 하나에 끼운다. 끼우면 소지품에서 빠져 무기에 붙는다 (GameState.Mods)
    public string ModSlot;      // "grip" 손잡이 · "head" 머리 (근접 무기) · "band" 고무줄 · "pouch" 주머니 (새총)
    public float ModDamage;     // 공격력 +
    public float ModDelayCut;   // 공격속도: 공격 사이 시간을 이 비율만큼 줄인다 (0.1 = 10% 짧게. 화면에는 '공격속도 +10%')
    public int ModShots;        // 새총: 돌 1개로 쏘는 발 수 +
    public bool IsMod => !string.IsNullOrEmpty(ModSlot);

    public int Warmth;          // 한파 날 쓰면 오르는 체온 (핫팩)
    public bool IsConsumable => Heal != 0 || Hunger != 0 || Thirst != 0 || Warmth != 0;
    public bool IsWeapon => Weapon != WeaponKind.None;
}

public class Recipe
{
    public string ResultId;
    public int ResultCount = 1;
    public Dictionary<string, int> Ingredients;
}

public class TradeOffer
{
    public Dictionary<string, int> Give; // 플레이어가 내는 것
    public string GetId;                 // 받는 것
    public int GetCount = 1;
}

// 아이템·조합법·잡상인 거래 목록. 숫자를 바꾸면 밸런스를 조정할 수 있다.
public static class ItemDatabase
{
    public static readonly Dictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>();
    // 제작대 조합법 (제작대 창은 완성품의 쓰임새(소지품 분류)별로 묶어 보여 준다. 같은 묶음 안에서는 넣은 순서대로)
    public static readonly List<Recipe> Recipes = new List<Recipe>();
    // 화로에서 굽거나 녹여 만드는 것 (부싯돌과 라이터가 있어야 불을 붙인다)
    public static readonly List<Recipe> SmeltRecipes = new List<Recipe>();
    public static readonly List<TradeOffer> TradeOffers = new List<TradeOffer>();

    // 화로(설치): 제작대에서 만들면 아이템이 아니라 방공호에 화로가 생긴다
    public const string FurnaceId = "furnace";
    // 새총 총알: 돌 1개를 메기면 이만큼 쏠 수 있다
    public const string SlingAmmoId = "stone";
    public const int ShotsPerStone = 5;
    // 돌주머니: 가지고 있으면 돌의 무게가 0이 된다 (주머니 무게는 그대로)
    public const string StonePouchId = "stone_pouch";
    public const string WinterCoatId = "winter_coat", HotPackId = "hot_pack"; // 한파 대비 (2026-12-01, 날씨·추위 4단계)
    // 부싯돌과 라이터: 창고나 소지품에 있어야 화로에 불을 붙인다 (닳지 않는다)
    public const string LighterId = "flint_lighter";

    // 탈출용 트럭을 고치는 데 필요한 재료 (도시의 트럭 정비소에 조금씩 넣으면 저장된다)
    public static readonly Dictionary<string, int> TruckParts = new Dictionary<string, int>
    {
        { "wheel", 4 }, { "engine", 1 }, { "motor", 1 }, { "navigation", 1 }, { "fuel", 4 },
    };

    // 도시에 무작위로 놓이는 아이템과 확률 가중치.
    // 일반(회색) 필드 드랍 + 드물게 나오는 배터리. 가죽은 들개·약탈자, 고기는 들개를 잡을 때만 나온다 (적이 떨어뜨리는 것은 Zombie.LootFor · Animal.Die).
    public static readonly Dictionary<string, int> LootWeights = new Dictionary<string, int>
    {
        { "metal", 10 }, { "cloth", 12 }, { "stick", 10 }, { "rope", 7 }, { "flashlight", 2 },
        { "bandage", 6 }, { "copper_wire", 8 }, { "canned_food", 12 }, { "fuel", 6 }, { "water", 14 },
        { "rubber", 7 }, { "stone", 9 },
        { "battery", 4 },
    };

    // 예전 저장(saveFormat 2 이하)의 아이템 id → 지금 아이템 (null이면 없앤다)
    public static readonly Dictionary<string, string> LegacyIds = new Dictionary<string, string>
    {
        { "club", "baseball_bat" }, { "backpack", "old_backpack" }, { "armor", "leather_armor" },
        { "iron_plate", "iron_ingot" }, { "tire", null }, { "engine_part", null },
    };

    static ItemDatabase()
    {
        // 일반 (회색): 필드 드랍
        Add("metal", "고철", ItemCategory.Material, ItemRarity.Common, 0.3f, "녹슨 금속 조각. 화로에서 녹이면 철주괴가 된다. 손전등·나사·라이터 재료"); // 아이콘은 Tripo 모델 그림 (1.0.0: 11-02 2D 그림 대신)
        Add("cloth", "천", ItemCategory.Material, ItemRarity.Common, 0.1f, "낡은 천 조각. 가방·주머니 재료"); // 아이콘은 Tripo 모델 그림 (1.0.0: 11-02 2D 그림 대신)
        Add("stick", "막대기", ItemCategory.Material, ItemRarity.Common, 0.2f, "단단한 나무 막대. 야구 배트·새총·단검·망치 재료");
        Add("rope", "밧줄", ItemCategory.Material, ItemRarity.Common, 0.3f, "질긴 밧줄. 가방·돌주머니·새총 재료, 무기 손잡이를 감는다");
        Add("copper_wire", "구리선", ItemCategory.Material, ItemRarity.Common, 0.2f, "벗겨낸 구리선. 전기 부품 재료");
        Add("rubber", "고무", ItemCategory.Material, ItemRarity.Common, 0.2f, "타이어에서 잘라낸 고무. 새총 줄·트럭 바퀴 재료");
        Add("leather", "가죽", ItemCategory.Material, ItemRarity.Common, 0.3f, "들개 가죽. 가방·방어구 재료");
        Add("stone", "돌", ItemCategory.Material, ItemRarity.Common, 0.3f, "주먹만 한 돌. 새총 총알(1개 = 5발) · 화로 재료");
        Add("fuel", "연료통", ItemCategory.Material, ItemRarity.Common, 1.5f, "발전기에 넣으면 전력 +35%"); // 아이콘은 Tripo 모델 그림 (1.0.0: 11-02 2D 그림 대신)
        Add("flashlight", "손전등", ItemCategory.Equipment, ItemRarity.Common, 0.3f, "손전등 키로 켜고 끈다. 배터리가 다 되면 장전 키로 갈아 끼운다"); // 아이콘은 Tripo 모델 그림 (2026-12-04 아이콘 낡음 통일)
        Add("bandage", "붕대", ItemCategory.Health, ItemRarity.Common, 0.1f, "체력 +10", heal: 10); // 아이콘은 Tripo 모델 그림 (1.0.0: 11-02 2D 그림 대신)
        Add("canned_food", "통조림", ItemCategory.Food, ItemRarity.Common, 0.2f, "배고픔 +20 · 체력 +5", heal: 5, hunger: 20);
        Add("raw_meat", "생고기", ItemCategory.Food, ItemRarity.Common, 0.4f, "날로는 먹을 수 없다. 화로에서 구우면 구운 고기(배고픔 +40)");
        Add("water", "물", ItemCategory.Food, ItemRarity.Common, 0.5f, "갈증 +30", thirst: 30);

        // 희귀 (파랑)
        Add("battery", "배터리", ItemCategory.Material, ItemRarity.Rare, 0.1f, "손전등 배터리 · 전자 부품 재료"); // 아이콘은 Tripo 모델 그림 (1.0.0: 11-02 2D 그림 대신)
        AddBackpack("old_backpack", "낡은 가방", ItemRarity.Rare, 2, 0.5f);
        Add(LighterId, "부싯돌과 라이터", ItemCategory.Equipment, ItemRarity.Rare, 0.2f, "들고 치면 적이 5초 동안 불탄다. 창고·소지품에 있으면 화로에 불을 붙인다 (닳지 않음)");
        Add("iron_ingot", "철주괴", ItemCategory.Material, ItemRarity.Rare, 0.6f, "화로에서 고철을 녹여 만든 쇳덩이. 무기·방어구·전자 부품·트럭 부품 재료");
        AddWeapon("baseball_bat", "야구 배트", ItemRarity.Rare, 1.0f, WeaponKind.Swing, 12.84f, 1f, "공격력 12.8. 핫바에서 고르고 공격 키로 휘두른다");
        Add(FurnaceId, "화로", ItemCategory.Equipment, ItemRarity.Rare, 0f, "방공호 거실에 설치한다. 고철을 녹이고 고기를 굽는다");
        Add("screw", "나사", ItemCategory.Material, ItemRarity.Rare, 0.02f, "고철을 깎아 만든 나사. 무기·부품 재료");
        AddWeapon("slingshot", "새총", ItemRarity.Rare, 0.3f, WeaponKind.Sling, 15f, 1f, "공격력 15. 공격 키로 돌을 쏜다 (돌 1개 = 5발)");
        AddArmor("leather_armor", "가죽 방어구", ItemRarity.Rare, 20, 1.0f);
        Add("circuit_board", "전자기판", ItemCategory.Material, ItemRarity.Rare, 0.2f, "철주괴·구리선·배터리로 만드는 회로판. 거대 감염자도 떨어뜨린다. 반도체·모터 재료"); // 엔진 재료에서 빠짐 (2026-12-07)
        Add("cooked_meat", "구운 고기", ItemCategory.Food, ItemRarity.Rare, 0.2f, "배고픔 +40", hunger: 40);
        Add("medkit", "구급상자", ItemCategory.Health, ItemRarity.Rare, 0.1f, "체력 +20", heal: 20);
        Add(StonePouchId, "돌주머니", ItemCategory.Equipment, ItemRarity.Rare, 0.3f, "가지고 있으면 돌을 얼마든지 담고, 돌 무게가 0이 된다");

        // 고급 (초록)
        AddWeapon("spiked_bat", "나사 두른 야구 배트", ItemRarity.Advanced, 1.3f, WeaponKind.Swing, 19.26f, 1f, "공격력 19.3. 나사를 박아 넣은 야구 배트");
        AddWeapon("dagger", "단검", ItemRarity.Advanced, 0.4f, WeaponKind.Stab, 13.91f, 0.85f, "공격력 13.9 · 공격속도 0.85초 (방망이보다 빠르다)");
        AddBackpack("backpack", "일반 가방", ItemRarity.Advanced, 4, 0.8f);
        AddArmor("iron_armor", "철 방어구", ItemRarity.Advanced, 40, 2.0f);
        Add("hammer", "망치", ItemCategory.Material, ItemRarity.Advanced, 1.0f, "단단한 쇠망치. 합금 갑옷 재료");
        Add("semiconductor", "반도체", ItemCategory.Material, ItemRarity.Advanced, 0.1f, "전자기판으로 만드는 작은 칩. 네비게이션 재료");

        // 영웅 (보라)
        Add("wheel", "바퀴", ItemCategory.Material, ItemRarity.Heroic, 2.5f, "고무와 철주괴로 만드는 트럭 바퀴. 도시 트럭 정비소에 넣는다");
        Add("alloy_plate", "합금판", ItemCategory.Material, ItemRarity.Heroic, 0.8f, "단단한 합금판. 합금 갑옷·합금 방망이 재료");
        AddBackpack("large_backpack", "고급 가방", ItemRarity.Heroic, 8, 1.0f);
        AddArmor("alloy_armor", "합금 갑옷", ItemRarity.Heroic, 60, 2.5f);
        Add("motor", "모터", ItemCategory.Material, ItemRarity.Heroic, 2.0f, "트럭 시동 모터. 전자기판·구리선·나사로 만든다. 도시 트럭 정비소에 넣는다");
        AddWeapon("alloy_bat", "합금 방망이", ItemRarity.Heroic, 1.6f, WeaponKind.Swing, 21.4f, 1f, "공격력 21.4. 합금판을 덧댄 방망이");

        // 전설 (빨강)
        Add("engine", "엔진", ItemCategory.Material, ItemRarity.Legendary, 3.5f, "트럭 엔진. 철주괴·나사·구리선으로 만든다. 도시 트럭 정비소에 넣는다");

        // 신화 (노랑)
        Add("navigation", "네비게이션", ItemCategory.Material, ItemRarity.Mythic, 0.5f, "도시를 빠져나갈 길을 찾아 준다. 반도체로 만든다. 도시 트럭 정비소에 넣는다");

        // 무기 공격력은 2026-12-06 사용자 결정으로 모두 7% 올렸다 (배트 12→12.84, 나사 배트 18→19.26, 단검 13→13.91, 합금 방망이 20→21.4).
        // 새총은 맨주먹보다 5 세게 15 (2026-12-06 사용자). 단검 공격속도 0.8 → 0.85초 (2026-12-06 사용자. 잠깐 0.6초였다).
        // 게임 화면에서는 공격 사이 시간(AttackDelay, 초)을 '공격속도'라고 부른다 (2026-12-06 사용자: '공격 간격' → '공격속도')
        // 맨주먹(GameBalance.playerDamage 10)과 부착물이 더하는 공격력(+3·+5)은 그대로다

        // 무기 부착물 (2026-11-30, 임시 수치: 서동건 테스트 뒤 밸런싱 세션이 조정)
        AddMod("grip_cloth", "천 감개", ItemRarity.Rare, 0.1f, "grip", "근접 무기 손잡이에 감는 천. 공격속도 +10%", delayCut: 0.1f);
        AddMod("grip_leather", "가죽 손잡이", ItemRarity.Advanced, 0.2f, "grip", "근접 무기 손잡이에 씌우는 가죽. 공격속도 +15%", delayCut: 0.15f);
        AddMod("head_nails", "못", ItemRarity.Rare, 0.3f, "head", "근접 무기 머리에 박는 못 묶음. 공격력 +3", damage: 3); // 이름 '못 박기' → '못' (2026-12-05 사용자)
        AddMod("head_plate", "철판 덧대기", ItemRarity.Advanced, 0.5f, "head", "근접 무기 머리에 덧대는 쇠판. 공격력 +5", damage: 5);
        AddMod("band_strong", "고무줄", ItemRarity.Rare, 0.1f, "band", "새총에 거는 두 겹 고무줄. 공격력 +3", damage: 3);
        AddMod("pouch_leather", "가죽 주머니", ItemRarity.Advanced, 0.2f, "pouch", "새총 돌 주머니. 돌 1개로 2발 더 쏜다", shots: 2);

        // 한파 대비 (임시 수치: 서동건 테스트 뒤 밸런싱 세션이 조정)
        Add(WinterCoatId, "방한 외투", ItemCategory.Equipment, ItemRarity.Advanced, 1.0f, "장비 칸에 입으면 한파 날 체온이 절반 속도로 준다", slot: EquipSlot.Coat); // 외투 칸 (2026-12-06. 전에는 가지고 있기만 해도 입은 것으로 쳤다)
        Add(HotPackId, "핫팩", ItemCategory.Health, ItemRarity.Rare, 0.1f, "한파 날 바깥에서 쓰면 체온 +50").Warmth = 50;

        // 제작대 조합법 (예전 등급 순으로 적어 둔 차례. 화면에는 등급을 보여 주지 않는다)
        AddRecipe("battery", 1, ("copper_wire", 2));
        AddRecipe("old_backpack", 1, ("cloth", 5), ("rope", 2), ("leather", 2));
        AddRecipe("flashlight", 1, ("battery", 1), ("metal", 4));
        AddRecipe(LighterId, 1, ("stone", 3), ("metal", 2), ("cloth", 2));
        AddRecipe("baseball_bat", 1, ("stick", 8));
        AddRecipe(FurnaceId, 1, ("stone", 8));
        AddRecipe("screw", 5, ("metal", 2));
        AddRecipe("slingshot", 1, ("stick", 2), ("rubber", 2), ("rope", 1));
        AddRecipe("leather_armor", 1, ("leather", 15));
        AddRecipe("circuit_board", 1, ("iron_ingot", 2), ("copper_wire", 4), ("battery", 2));
        AddRecipe("medkit", 1, ("bandage", 3));
        AddRecipe(StonePouchId, 1, ("rope", 3), ("cloth", 2));

        AddRecipe("spiked_bat", 1, ("screw", 15), ("baseball_bat", 1), ("rope", 4));
        AddRecipe("dagger", 1, ("iron_ingot", 2), ("stick", 3), ("rope", 2));
        AddRecipe("backpack", 1, ("old_backpack", 1), ("cloth", 5), ("rope", 3), ("iron_ingot", 2));
        AddRecipe("iron_armor", 1, ("leather_armor", 1), ("iron_ingot", 2)); // 철주괴 5 → 2 (2026-12-07 사용자)
        AddRecipe("hammer", 1, ("iron_ingot", 5), ("stick", 5), ("rope", 3));
        AddRecipe("semiconductor", 1, ("circuit_board", 1), ("iron_ingot", 2), ("copper_wire", 8), ("battery", 2)); // 전자기판 3 → 1, 구리선 5 → 8 (2026-12-07 사용자)

        // 트럭 재료 줄이기 (2026-12-06): 바퀴 철주괴 6 → 2, 엔진 15 → 10, 네비게이션 10 → 4. 트럭에 드는 고철 281 → 정확히 200개
        // 2026-12-07 사용자: 모터 전자기판 5 → 1, 엔진은 전자기판을 빼고, 반도체는 전자기판 1개(구리선 8개), 철주괴는 고철 2개로 녹인다. 트럭에 드는 고철 200 → 94개
        // (철주괴 40개 × 고철 2 + 나사 32개 = 5개 묶음 7번 × 고철 2. 바퀴 4개 16 · 엔진 28 · 모터 16 · 네비게이션 34)
        AddRecipe("wheel", 1, ("rubber", 10), ("iron_ingot", 2));
        AddRecipe("alloy_plate", 1, ("iron_ingot", 2), ("copper_wire", 2));
        AddRecipe("large_backpack", 1, ("backpack", 1), ("iron_ingot", 10), ("rope", 10));
        AddRecipe("alloy_armor", 1, ("iron_armor", 1), ("alloy_plate", 5), ("hammer", 1));
        AddRecipe("motor", 1, ("circuit_board", 1), ("copper_wire", 10), ("screw", 8), ("iron_ingot", 4), ("battery", 3)); // 전자기판 5 → 1 (2026-12-07 사용자)
        AddRecipe("alloy_bat", 1, ("baseball_bat", 1), ("alloy_plate", 10), ("screw", 10));

        AddRecipe("grip_cloth", 1, ("cloth", 3), ("rope", 1));
        AddRecipe("grip_leather", 1, ("leather", 3), ("cloth", 1));
        AddRecipe("head_nails", 1, ("screw", 8), ("rope", 1));
        AddRecipe("head_plate", 1, ("iron_ingot", 3), ("screw", 4));
        AddRecipe("band_strong", 1, ("rubber", 4), ("rope", 1));
        AddRecipe("pouch_leather", 1, ("leather", 4), ("rope", 2));

        AddRecipe(WinterCoatId, 1, ("cloth", 6), ("leather", 3), ("rope", 2));
        AddRecipe(HotPackId, 2, ("metal", 1), ("cloth", 1));

        AddRecipe("engine", 1, ("copper_wire", 10), ("screw", 20), ("iron_ingot", 10)); // 철주괴 15 → 10 (트럭 재료 줄이기), 전자기판 1개 뺌 (2026-12-07 사용자)

        AddRecipe("navigation", 1, ("semiconductor", 3), ("copper_wire", 10), ("screw", 4), ("iron_ingot", 4), ("battery", 10)); // 철주괴 10 → 4 (트럭 재료 줄이기)

        // 화로 (부싯돌과 라이터 필요)
        AddSmelt("iron_ingot", 1, ("metal", 2)); // 고철 3 → 2 (2026-12-07 사용자)
        AddSmelt("cooked_meat", 1, ("raw_meat", 1));

        AddTrade("canned_food", 1, ("metal", 2));
        AddTrade("water", 1, ("cloth", 2));
        AddTrade("battery", 1, ("copper_wire", 1), ("stick", 1));
        AddTrade("medkit", 1, ("metal", 3));
        AddTrade("fuel", 1, ("canned_food", 2));
        AddTrade("bandage", 2, ("stick", 2));
    }

    public static ItemDef Get(string id)
    {
        if (id != null && Items.TryGetValue(id, out var def)) return def;
        return new ItemDef { Id = id, Name = id, Weight = 0, Description = "" };
    }

    public static string Name(string id) => Get(id).Name;

    static ItemDef Add(string id, string name, ItemCategory cat, ItemRarity rarity, float weight, string desc, int heal = 0, int hunger = 0, int thirst = 0, string icon = null, EquipSlot slot = EquipSlot.None)
    {
        var def = new ItemDef { Id = id, Name = name, Category = cat, Rarity = rarity, Weight = weight, Description = desc, Heal = heal, Hunger = hunger, Thirst = thirst, Icon = icon, Slot = slot };
        Items[id] = def;
        return def;
    }

    // 가방·방어구는 소지품에 있으면 weight만큼 무겁고, 장비 칸에 메거나 입으면 무게가 0이다 (장비 칸은 소지 무게에 들지 않는다).
    // 전에는 늘 0 kg이었다: 장착이 소지 무게 덕이 되게 바꿈 (2026-12-06 사용자). 가방 아이콘도 2D bag 그림 대신 각 가방의 Tripo 모델 그림 (2026-12-04 아이콘 낡음 통일)
    static void AddBackpack(string id, string name, ItemRarity rarity, float bonus, float weight) =>
        Add(id, name, ItemCategory.Equipment, rarity, weight, $"장비 칸에 메면 들 수 있는 무게 +{bonus:0.#}kg", slot: EquipSlot.Backpack).CarryBonus = bonus;

    static void AddArmor(string id, string name, ItemRarity rarity, int bonus, float weight) =>
        Add(id, name, ItemCategory.Equipment, rarity, weight, $"장비 칸에 입으면 최대 체력 +{bonus}", slot: EquipSlot.Armor).HealthBonus = bonus;

    static void AddMod(string id, string name, ItemRarity rarity, float weight, string slot, string desc, float damage = 0, float delayCut = 0, int shots = 0)
    {
        var def = Add(id, name, ItemCategory.Equipment, rarity, weight, desc);
        def.ModSlot = slot;
        def.ModDamage = damage;
        def.ModDelayCut = delayCut;
        def.ModShots = shots;
    }

    // 무기 종류마다 부착물 칸 (근접: 손잡이·머리, 새총: 고무줄·주머니)
    static readonly string[] MeleeModSlots = { "grip", "head" }, SlingModSlots = { "band", "pouch" }, NoModSlots = new string[0];
    public static string[] ModSlotsFor(ItemDef weapon) =>
        weapon == null || !weapon.IsWeapon ? NoModSlots : weapon.Weapon == WeaponKind.Sling ? SlingModSlots : MeleeModSlots;
    public static string ModSlotName(string slot) =>
        slot == "grip" ? "손잡이" : slot == "head" ? "머리" : slot == "band" ? "고무줄" : slot == "pouch" ? "주머니" : slot;
    public static bool Fits(ItemDef mod, ItemDef weapon) => mod != null && mod.IsMod && System.Array.IndexOf(ModSlotsFor(weapon), mod.ModSlot) >= 0;

    static void AddWeapon(string id, string name, ItemRarity rarity, float weight, WeaponKind kind, float damage, float delay, string desc)
    {
        var def = Add(id, name, ItemCategory.Equipment, rarity, weight, desc);
        def.Weapon = kind;
        def.Damage = damage;
        def.AttackDelay = delay;
    }

    static Recipe MakeRecipe(string result, int count, (string id, int n)[] ingredients)
    {
        var r = new Recipe { ResultId = result, ResultCount = count, Ingredients = new Dictionary<string, int>() };
        foreach (var (id, n) in ingredients) r.Ingredients[id] = n;
        return r;
    }

    static void AddRecipe(string result, int count, params (string id, int n)[] ingredients) => Recipes.Add(MakeRecipe(result, count, ingredients));

    static void AddSmelt(string result, int count, params (string id, int n)[] ingredients) => SmeltRecipes.Add(MakeRecipe(result, count, ingredients));

    static void AddTrade(string getId, int getCount, params (string id, int n)[] give)
    {
        var t = new TradeOffer { GetId = getId, GetCount = getCount, Give = new Dictionary<string, int>() };
        foreach (var (id, n) in give) t.Give[id] = n;
        TradeOffers.Add(t);
    }

    // 필드 아이템 하나를 뽑는다. 건물 밖 길바닥(outdoor) 자리에는 돌만, 건물 안에는 돌을 뺀 나머지가 나온다
    public static string RollLoot(bool outdoor)
    {
        if (outdoor) return SlingAmmoId;
        int total = 0;
        foreach (var kv in LootWeights)
            if (kv.Key != SlingAmmoId) total += kv.Value;
        int roll = Random.Range(0, total);
        foreach (var kv in LootWeights)
        {
            if (kv.Key == SlingAmmoId) continue;
            if (roll < kv.Value) return kv.Key;
            roll -= kv.Value;
        }
        return "cloth";
    }
}
