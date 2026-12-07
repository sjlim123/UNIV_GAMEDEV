using System.Collections;
using UnityEngine;

// 제작대: F로 제작 창을 연다 (화면은 UIManager.Workbench.cs). 조합 규칙은 여기에 모아 둔다 (화로도 함께 쓴다).
// 무언가 만들면 상 위의 망치가 약 2.5초 동안 땅땅 두드리다 마지막에 쾅 내려찍히며 먼지가 난다
public class Workbench : Interactable
{
    public static Workbench Instance { get; private set; }

    public override string Prompt => "제작대 - 조합하기";
    // 조준 설명 줄 (Tip이 켜져 있을 때 [F] 안내 아래에 흐리게)
    public override string Info => "재료로 도구·무기·가방·트럭 부품을 만든다";

    public override void Interact(PlayerInteractor player)
    {
        PlayOpenSound(transform.position);
        GameManager.Instance.UI.OpenWorkbench(transform);
    }

    // 제작대·화로 창을 열 때 공구가 달그락거리는 소리 (Interact/workbench_open, 2026-12-03. 예전에는 소리 없음). 화로도 쓴다
    public static void PlayOpenSound(Vector3 at)
    {
        var c = EffectAudio.Interact("workbench_open");
        if (c != null) ProceduralAudio.PlayAt(c, at, 0.5f, Random.Range(0.95f, 1.05f), 1f, 12f);
    }

    Transform hammer, hammerHead; // 망치: 손잡이·머리를 쥐는 쪽 끝의 축에 묶은 것
    Vector3 hammerAxis;           // 이 축으로 양의 각도만큼 돌리면 머리가 들린다
    bool hammering;

    void Awake()
    {
        Instance = this;
        BuildHammerPivot();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 벽에 붙은 공구판(Pegboard)을 바라봐도 안내와 윤곽선이 나오게 충돌체를 하나 더 둔다 (씬을 다시 만들지 않아도 되게 실행 중에 붙인다)
    void Start()
    {
        AddClutter();
        var board = transform.Find("Pegboard");
        if (board == null || GetComponents<BoxCollider>().Length > 1) return;
        var c = gameObject.AddComponent<BoxCollider>();
        c.center = board.localPosition;
        c.size = board.localScale + new Vector3(0, 0, 0.06f);
    }

    // 상판 위 잡동사니: 흩어진 너트·나사·쇳가루와 기름 걸레. 깨끗한 강철판이 너무 말끔해 보인다는 피드백에 따라 때 묻은 느낌을 더한다
    // (씬을 다시 만들지 않아도 되게 실행 중에 붙인다). 상판 윗면은 y=0.94
    void AddClutter()
    {
        if (transform.Find("Clutter") != null) return;
        var c = new GameObject("Clutter").transform;
        c.SetParent(transform, false);
        const float top = 0.94f;
        var steel = new Color(0.58f, 0.58f, 0.6f);
        var rust = new Color(0.4f, 0.21f, 0.1f);
        // 너트 (납작한 원기둥 + 구멍처럼 보이는 어두운 원판)
        var nuts = new[] { new Vector3(0.32f, 0, 0.16f), new Vector3(0.46f, 0, -0.26f), new Vector3(-0.15f, 0, -0.3f) };
        for (int i = 0; i < nuts.Length; i++)
        {
            var p = nuts[i] + Vector3.up * (top + 0.004f);
            RuntimeVisuals.Part(PrimitiveType.Cylinder, c, p, new Vector3(0.024f, 0.004f, 0.024f), i == 2 ? rust : steel, 0.55f, new Vector3(0, i * 40f, 0), i == 2 ? 0.1f : 0.6f);
            RuntimeVisuals.Part(PrimitiveType.Cylinder, c, p + Vector3.up * 0.0041f, new Vector3(0.011f, 0.0005f, 0.011f), new Color(0.12f, 0.12f, 0.12f), 0.3f);
        }
        // 나사 둘 (몸통 + 머리)
        foreach (var s in new[] { new Vector3(0.12f, 0, 0.24f), new Vector3(0.55f, 0, 0.1f) })
        {
            float yaw = s.x * 300f;
            var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            RuntimeVisuals.Part(PrimitiveType.Cylinder, c, s + Vector3.up * (top + 0.004f), new Vector3(0.008f, 0.025f, 0.008f), steel, 0.6f, new Vector3(90, yaw, 0), 0.6f);
            RuntimeVisuals.Part(PrimitiveType.Cylinder, c, s + Vector3.up * (top + 0.006f) - dir * 0.025f, new Vector3(0.016f, 0.003f, 0.016f), steel, 0.6f, new Vector3(90, yaw, 0), 0.6f);
        }
        // 쇳가루·쇳조각 (바이스 앞)
        var rnd = new System.Random(7);
        for (int i = 0; i < 14; i++)
        {
            var p = new Vector3(0.62f + (float)rnd.NextDouble() * 0.3f, top + 0.0015f, -0.12f + (float)rnd.NextDouble() * 0.24f);
            RuntimeVisuals.Part(PrimitiveType.Cube, c, p, new Vector3(0.012f + (float)rnd.NextDouble() * 0.02f, 0.002f, 0.003f), i % 3 == 0 ? rust : steel, 0.5f, new Vector3(0, (float)rnd.NextDouble() * 180f, 0), 0.5f);
        }
        // 기름 걸레 (두 겹으로 구겨 놓은 천)
        RuntimeVisuals.Part(PrimitiveType.Cube, c, new Vector3(-0.08f, top + 0.012f, 0.24f), new Vector3(0.26f, 0.024f, 0.17f), new Color(0.3f, 0.27f, 0.22f), 0.08f, new Vector3(0, -14f, 0));
        RuntimeVisuals.Part(PrimitiveType.Cube, c, new Vector3(-0.03f, top + 0.03f, 0.22f), new Vector3(0.14f, 0.016f, 0.1f), new Color(0.25f, 0.22f, 0.18f), 0.08f, new Vector3(0, 28f, 0));
    }

    // 망치 손잡이·머리를 손잡이의 쥐는 쪽 끝을 축으로 묶어, 들어 올렸다 내려찍을 수 있게 한다
    void BuildHammerPivot()
    {
        var handle = transform.Find("HammerHandle");
        hammerHead = transform.Find("HammerHead");
        if (handle == null || hammerHead == null) return;
        // 손잡이는 로컬 Y가 길이 방향인 원기둥 (길이 = scale.y × 2). 머리 반대쪽 끝이 쥐는 쪽
        var along = handle.up;
        if (Vector3.Dot(hammerHead.position - handle.position, along) < 0) along = -along;
        var grip = handle.position - along * handle.lossyScale.y;
        hammer = new GameObject("Hammer").transform;
        hammer.SetParent(transform, false);
        hammer.position = grip;
        hammer.rotation = Quaternion.identity;
        handle.SetParent(hammer, true);
        hammerHead.SetParent(hammer, true);
        hammerAxis = Vector3.Cross(along, Vector3.up).normalized;
    }

    Vector3 HitPoint => hammerHead != null ? hammerHead.position + Vector3.up * 0.02f : transform.TransformPoint(new Vector3(0, 0.94f, 0));

    // 제작 연출 (약 2.5초): 망치로 네 번 가볍게 두드리고 더 높이 들어 한 번 세게 내려찍는다. 두드릴 때마다 땅 소리와 불꽃, 마지막엔 먼지까지.
    // (전에는 한 번 내려찍고 0.45초에 끝나 너무 짧다는 피드백, 11-27) 이미 두드리는 중이면(연달아 만들 때) 처음부터 다시 센다
    const int LightStrikes = 4;
    const float LightRaise = 0.26f, LightDrop = 0.09f, LightBounce = 0.1f, HeavyRaise = 0.42f, HeavyDrop = 0.1f, HeavyBounce = 0.2f;
    public const float CraftSeconds = LightStrikes * (LightRaise + LightDrop + LightBounce) + HeavyRaise + HeavyDrop + HeavyBounce; // ≈ 2.5초
    int strikesLeft;

    public void PlayCraftFx()
    {
        strikesLeft = LightStrikes + 1;
        if (hammering) return;
        if (hammer == null) { StartCoroutine(StrikesWithoutHammer()); return; }
        StartCoroutine(HammerRoutine());
    }

    IEnumerator HammerRoutine()
    {
        hammering = true;
        while (strikesLeft > 0)
        {
            bool heavy = strikesLeft == 1;
            float lift = heavy ? 62f : 30f, raise = heavy ? HeavyRaise : LightRaise, drop = heavy ? HeavyDrop : LightDrop, bounce = heavy ? HeavyBounce : LightBounce;
            for (float t = 0; t < raise; t += Time.deltaTime)
            {
                float k = t / raise;
                Swing(lift * (1 - (1 - k) * (1 - k)));
                yield return null;
            }
            for (float t = 0; t < drop; t += Time.deltaTime)
            {
                float k = t / drop;
                Swing(lift * (1 - k * k));
                yield return null;
            }
            Swing(0);
            Hit(heavy);
            strikesLeft--;
            // 맞고 살짝 튄다
            for (float t = 0; t < bounce; t += Time.deltaTime)
            {
                Swing((heavy ? 5f : 3f) * Mathf.Sin(t / bounce * Mathf.PI));
                yield return null;
            }
            Swing(0);
        }
        hammering = false;
    }

    // 망치 모델이 없을 때: 같은 박자로 소리와 효과만
    IEnumerator StrikesWithoutHammer()
    {
        hammering = true;
        while (strikesLeft > 0)
        {
            bool heavy = strikesLeft == 1;
            yield return new WaitForSeconds(heavy ? HeavyRaise + HeavyDrop : LightRaise + LightDrop);
            Hit(heavy);
            strikesLeft--;
            yield return new WaitForSeconds(heavy ? HeavyBounce : LightBounce);
        }
        hammering = false;
    }

    void Swing(float angle) => hammer.rotation = Quaternion.AngleAxis(angle, hammerAxis);

    void Hit(bool heavy)
    {
        var p = HitPoint;
        if (heavy) Vfx.BenchHit(p);
        else
        {
            Vfx.SparkBurst(p + Vector3.up * 0.02f, Vector3.up, 4, 1f, 2.4f, 0.9f, 0.7f);
            Vfx.Flash(p + Vector3.up * 0.03f, 0.12f, 0.06f, new Color(1f, 0.8f, 0.5f));
        }
        ProceduralAudio.PlayAt(EffectAudio.HammerHit(), p, heavy ? 0.9f : 0.6f, Random.Range(heavy ? 0.9f : 1f, heavy ? 1f : 1.12f), 1f, 25f);
        if (PlayerController.Instance != null) PlayerController.Instance.Shake(heavy ? 0.25f : 0.08f);
    }

    // 전력이 없으면 작업등과 공구를 쓸 수 없다
    public static bool IsPowered(GameState s) => s.Power > 0;

    // 재료는 창고와 소지품을 합쳐서 센다
    public static bool HasIngredients(GameState s, Recipe recipe)
    {
        if (AdminMode.Items) return true; // 관리자 빌드: 재료가 없어도 만든다 (AdminMode)
        foreach (var kv in recipe.Ingredients)
            if (s.Total(kv.Key) < kv.Value) return false;
        return true;
    }

    // 화로(설치)는 아이템이 아니라 방공호에 하나만 놓는다
    public static bool IsInstall(Recipe recipe) => recipe.ResultId == ItemDatabase.FurnaceId;

    public static bool AlreadyInstalled(GameState s, Recipe recipe) => IsInstall(recipe) && s.FurnaceBuilt;

    public static bool CanCraft(GameState s, Recipe recipe) => IsPowered(s) && HasIngredients(s, recipe) && !AlreadyInstalled(s, recipe);

    // 재료를 쓰고 난 뒤 완성품을 몸에 지닐 수 있는지 미리 본다 (Craft와 같은 규칙: 재료는 창고에서 먼저 쓴다)
    public static bool ResultFitsInHand(GameState s, Recipe recipe)
    {
        return CarriedAfterIngredients(s, recipe) + s.Carried.UnitWeight(recipe.ResultId) * recipe.ResultCount <= s.CarryCapacity + 0.001f;
    }

    // 재료를 쓰고 난 뒤의 소지 무게 (재료는 창고에서 먼저 쓰므로 소지품에서 빠지는 만큼만 뺀다)
    public static float CarriedAfterIngredients(GameState s, Recipe recipe)
    {
        float weight = s.Carried.Weight;
        foreach (var kv in recipe.Ingredients)
        {
            int fromCarried = Mathf.Clamp(kv.Value - s.Storage.Count(kv.Key), 0, s.Carried.Count(kv.Key));
            weight -= s.Carried.UnitWeight(kv.Key) * fromCarried;
        }
        return weight;
    }

    // 다른 조합법의 재료인가 (낡은 가방 → 일반 가방처럼 다음 단계 장비의 재료. 입고 있으면 재료로 세지 않는다)
    public static bool IsIngredientOfAny(string id)
    {
        foreach (var r in ItemDatabase.Recipes)
            if (r.Ingredients.ContainsKey(id)) return true;
        return false;
    }

    // 바로 장착할 때 제작대 안내 줄 아래에 붙이는 말: 바꿔 벗을 장비가 어디로 가는지, 재료로 쓰려면 벗어야 한다는 것 (없으면 null. 2026-12-06 사용자 "안내만 더하기")
    public static string AutoEquipNote(GameState s, Recipe recipe)
    {
        var def = ItemDatabase.Get(recipe.ResultId);
        var parts = new System.Collections.Generic.List<string>();
        string old = s.Equipped(def.Slot);
        if (old != null)
        {
            // 만든 뒤의 소지 무게와 한도로 본다 (가방이면 새 가방의 한도)
            float cap = def.Slot == EquipSlot.Backpack ? GameBalance.Data.carryCapacity + def.CarryBonus : s.CarryCapacity;
            bool fits = CarriedAfterIngredients(s, recipe) + s.Carried.UnitWeight(old) <= cap + 0.001f;
            parts.Add($"{(def.Slot == EquipSlot.Backpack ? "멘" : "입은")} {ItemDatabase.Name(old)}{PlayerHotbar.Eun(ItemDatabase.Name(old))} {(fits ? "소지품으로" : "창고로")}");
        }
        if (IsIngredientOfAny(recipe.ResultId)) parts.Add("다음 장비 재료로 쓰려면 벗어야 한다");
        return parts.Count > 0 ? string.Join("   ·   ", parts) : null;
    }

    // 무거워서 소지품에 넣을 수 없는 장비 완성품을 바로 장착하는가: 그 장비 칸이 비었거나, 칸의 것보다 좋을 때
    // (가방은 들 수 있는 무게, 방어구는 최대 체력이 더 크면. 외투는 한 가지라 칸이 빌 때만. 2026-12-06 사용자 "꽉 찼을 때 만든 가방도 바로 장착되게")
    public static bool WouldAutoEquip(GameState s, string id)
    {
        var def = ItemDatabase.Get(id);
        if (def.Slot == EquipSlot.None) return false;
        string old = s.Equipped(def.Slot);
        if (old == null) return true;
        var o = ItemDatabase.Get(old);
        return def.Slot == EquipSlot.Backpack ? def.CarryBonus > o.CarryBonus
            : def.Slot == EquipSlot.Armor ? def.HealthBonus > o.HealthBonus
            : false;
    }

    public enum ResultPlace { Hand, Equipped, Storage }

    // 제작대 완성품을 둔다: 들 수 있으면 소지품, 무거우면 장비는 바로 장착(WouldAutoEquip), 그 밖에는 창고.
    // 바꿔 장착하면 벗은 옛 장비(oldId)는 소지품에 들어가면 소지품, 아니면 창고(oldToStorage)에 넣는다
    public static ResultPlace StoreOrEquipResult(GameState s, Recipe recipe, out string oldId, out bool oldToStorage)
    {
        oldId = null;
        oldToStorage = false;
        string id = recipe.ResultId;
        if (s.CanCarry(id, recipe.ResultCount)) { s.Carried.Add(id, recipe.ResultCount); return ResultPlace.Hand; }
        if (!WouldAutoEquip(s, id)) { s.Storage.Add(id, recipe.ResultCount); return ResultPlace.Storage; }
        oldId = s.EquipDirect(id); // 장비 칸의 것은 무게가 없다: 소지품은 그대로이고, 가방이면 들 수 있는 무게가 는다
        if (oldId != null)
        {
            oldToStorage = !s.CanCarry(oldId);
            (oldToStorage ? s.Storage : s.Carried).Add(oldId);
        }
        if (recipe.ResultCount > 1) StoreResult(s, new Recipe { ResultId = id, ResultCount = recipe.ResultCount - 1, Ingredients = recipe.Ingredients }); // (장비는 하나씩 만들지만) 나머지는 전처럼
        return ResultPlace.Equipped;
    }

    // 완성품을 들 수 있으면 소지품에, 무거우면(또는 toStorage면) 창고에 넣는다. 소지품에 넣었으면 true
    public static bool StoreResult(GameState s, Recipe recipe, bool toStorage = false)
    {
        bool toHand = !toStorage && s.CanCarry(recipe.ResultId, recipe.ResultCount);
        (toHand ? s.Carried : s.Storage).Add(recipe.ResultId, recipe.ResultCount);
        return toHand;
    }

    // 재료를 쓰고, 완성품은 들 수 있으면 소지품에, 무거우면 창고에 넣는다. soundAt: 제작대가 없을 때 소리를 낼 자리 (없으면 2D 소리)
    public static bool Craft(Recipe recipe, Vector3? soundAt = null)
    {
        var gm = GameManager.Instance;
        var s = gm.State;
        if (!CanCraft(s, recipe)) return false;
        // 재료는 창고에서 먼저, 모자라면 소지품에서 쓴다 (GameState.ConsumeFromAnywhere). 어디서 몇 개 썼는지 세어 알린다
        int fromStorage = 0, fromCarried = 0;
        foreach (var kv in recipe.Ingredients)
        {
            int st = Mathf.Min(kv.Value, s.Storage.Count(kv.Key));
            fromStorage += st;
            fromCarried += kv.Value - st;
        }
        foreach (var kv in recipe.Ingredients) s.ConsumeFromAnywhere(kv.Key, kv.Value);
        string used = fromStorage > 0 && fromCarried > 0 ? $"재료: 창고 {fromStorage}개 + 소지품 {fromCarried}개" : fromStorage > 0 ? $"재료: 창고에서 {fromStorage}개" : $"재료: 소지품에서 {fromCarried}개";
        if (IsInstall(recipe))
        {
            s.FurnaceBuilt = true;
            gm.UI.ShowMessage($"{UIManager.ColoredName(recipe.ResultId)}{PlayerHotbar.Eul(ItemDatabase.Name(recipe.ResultId))} 거실 벽 앞에 설치했다. 부싯돌과 라이터가 있으면 불을 붙일 수 있다.", 4f);
            PlayHammer(soundAt);
            // 망치질 뒤에 화로가 쿵 내려앉는다 (화로는 0.5초 뒤에 나타나 떨어지므로, 마지막 내려찍기에 맞춰 그만큼 기다렸다 시작한다)
            if (Furnace.Instance != null)
            {
                if (Instance != null) Instance.StartCoroutine(InstallFurnaceAfter(CraftSeconds - 0.5f));
                else
                {
                    Furnace.Instance.RefreshBuilt();
                    Furnace.Instance.PlayInstall();
                }
            }
            return true;
        }
        var place = StoreOrEquipResult(s, recipe, out string oldId, out bool oldToStorage);
        string where = place == ResultPlace.Hand ? "" : place == ResultPlace.Storage ? " (무거워서 창고에 넣었다)" : EquippedNote(recipe.ResultId, oldId, oldToStorage);
        gm.UI.ShowMessage($"{UIManager.ColoredName(recipe.ResultId)} x{recipe.ResultCount} 제작 완료" + where + "  <size=18><color=#a8a294>" + used + "</color></size>", place == ResultPlace.Equipped ? 4f : 3f);
        PlayHammer(soundAt);
        if (place == ResultPlace.Equipped)
        {
            // 망치질이 끝날 때 장착 소리 (손으로 장착할 때와 같은 소리. 제작대가 없으면 바로)
            if (Instance != null) Instance.StartCoroutine(GearSoundAfter(CraftSeconds));
            else PlayerHotbar.GearSound(Random.Range(0.98f, 1.04f));
        }
        return true;
    }

    // 바로 장착했을 때 알림 뒤에 붙이는 말 (예: " — 무거워서 바로 멨다. 낡은 가방은 소지품에 넣었다")
    static IEnumerator GearSoundAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        PlayerHotbar.GearSound(Random.Range(0.98f, 1.04f));
    }

    static string EquippedNote(string id, string oldId, bool oldToStorage)
    {
        var def = ItemDatabase.Get(id);
        string verb = def.Slot == EquipSlot.Backpack ? "멨다" : "입었다";
        // 손으로 장착할 때(PlayerHotbar.Equip)처럼 효과를 함께 알린다
        string effect = def.Slot == EquipSlot.Backpack ? $"들 수 있는 무게 +{def.CarryBonus:0.#} kg"
            : def.Slot == EquipSlot.Armor ? $"최대 체력 +{def.HealthBonus}"
            : "한파 날 체온이 절반 속도로 준다";
        string note = $" — 무거워서 바로 {verb} ({effect})";
        if (oldId != null) note += $". {UIManager.ColoredName(oldId)}{PlayerHotbar.Eun(ItemDatabase.Name(oldId))} {(oldToStorage ? "창고에" : "소지품에")} 넣었다";
        return note;
    }

    static IEnumerator InstallFurnaceAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (Furnace.Instance == null) yield break;
        Furnace.Instance.RefreshBuilt();
        Furnace.Instance.PlayInstall();
    }

    // 제작대가 씬에 있으면 망치질 연출, 없으면 소리만
    static void PlayHammer(Vector3? at)
    {
        if (Instance != null) Instance.PlayCraftFx();
        else if (at.HasValue) ProceduralAudio.PlayAt(EffectAudio.HammerHit(), at.Value, 0.8f);
        else ProceduralAudio.Play2D(EffectAudio.HammerHit(), 0.8f);
    }
}
