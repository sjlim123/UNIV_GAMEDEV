using System;
using UnityEngine;

// 적 한 종류의 수치 (기획 밸런스 표: 피 / 기본 데미지 / 기본 속도 / 기본 딜레이)
[Serializable]
public class EnemyStats
{
    public string displayName;
    public float health;
    public float damage;
    [Tooltip("기획 속도 단위. 실제 m/s = 속도 × speedUnit")]
    public float speed;
    [Tooltip("공격속도: 한 번 공격한 뒤 다음 공격까지(초)")]
    public float attackDelay;
    [Tooltip("이 턴부터 등장")]
    public int fromTurn;

    public EnemyStats(string name, float health, float damage, float speed, float attackDelay, int fromTurn)
    {
        displayName = name;
        this.health = health;
        this.damage = damage;
        this.speed = speed;
        this.attackDelay = attackDelay;
        this.fromTurn = fromTurn;
    }
}

// 밸런스 수치 모음. Assets/Resources/GameBalance.asset 을 선택하면 인스펙터에서 바로 고칠 수 있다.
// 게임은 에셋에 저장된 값을 쓴다. 아래 기본값만 바꾸면 이미 에셋을 불러온 에디터(와 거기서 만든 빌드)는 예전 값을 그대로 쓰니,
// 수치를 바꾸거나 항목을 새로 넣을 때는 에셋에도 같은 값을 적는다 (인스펙터에서 저장하거나 EditorUtility.SetDirty + AssetDatabase.SaveAssetIfDirty).
// 코드와 인스펙터의 '턴'은 게임 화면에서 '일'로 보인다: 1턴 = 하루, 턴 N = 'N일차', maxTurns = '100일'. 새 게임은 1(1일차)에서 시작한다.
[CreateAssetMenu(menuName = "벙커랩/밸런스 설정", fileName = "GameBalance")]
public class GameBalance : ScriptableObject
{
    [Header("턴 (게임 화면에는 '일'로 보인다: 1턴 = 하루)")]
    public int maxTurns = 100;
    public float hungerPerTurn = 4.5f;
    public float thirstPerTurn = 6f;
    public float powerPerTurn = 4.5f;
    [Tooltip("배고픔이나 갈증이 0일 때 턴마다 잃는 체력")]
    public float starveDamagePerTurn = 8f;
    [Tooltip("배고픔이나 갈증이 0이면 starveInterval초마다 이만큼 체력을 잃는다")]
    public float starveDamage = 5f;
    public float starveInterval = 3f;
    public float restHeal = 30f;

    [Header("시작 상태")]
    public float startHealth = 100f;
    public float startHunger = 90f;
    public float startThirst = 90f;
    public float startPower = 60f;

    [Header("속도 단위")]
    [Tooltip("기획 속도 1 = 몇 m/s 인지. 0.4면 플레이어 속도 8 = 걷기 3.2m/s")]
    public float speedUnit = 0.4f;

    [Header("플레이어 (피 100 / 데미지 10 / 속도 8 / 딜레이 1)")]
    [Tooltip("방어구를 입으면 방어구마다 더 늘어난다 (ItemDatabase의 HealthBonus)")]
    public float playerMaxHealth = 100f;
    [Tooltip("맨주먹. 무기의 공격력·공격속도는 ItemDatabase에서 정한다")]
    public float playerDamage = 10f;
    public float playerSpeed = 8f;
    public float playerAttackDelay = 1f;
    [Tooltip("달리기 = 걷기 × 이 배율")]
    public float runMultiplier = 1.8f;
    [Tooltip("앉아 걷기 = 걷기 × 이 배율")]
    public float crouchMultiplier = 0.5f;

    [Header("스태미나")]
    public float staminaMax = 100f;
    [Tooltip("달리는 동안 초당 소모량")]
    public float staminaRunCostPerSecond = 10f;
    [Tooltip("Shift를 누르지 않을 때 staminaRegenInterval초마다 채워지는 양")]
    [UnityEngine.Serialization.FormerlySerializedAs("staminaRegenPerHalfSecond")]
    public float staminaRegenAmount = 5f;
    public float staminaRegenInterval = 0.3f;
    [Tooltip("다 쓴 뒤 이만큼 차야 다시 달릴 수 있다")]
    public float staminaMinToRun = 15f;
    [Tooltip("소지 무게가 들 수 있는 무게의 이 비율 이상이면 스태미나를 더 쓴다 (0.9 = 90%)")]
    [Range(0, 1)] public float heavyLoadRatio = 0.9f;
    [Tooltip("짐이 무거울 때 달리기·점프 스태미나 소모 배율")]
    public float heavyStaminaMultiplier = 1.6f;

    [Header("점프 (테스트하며 조정)")]
    [Tooltip("점프 높이(m). 짐이 무거우면 75%만 뛴다")]
    public float jumpHeight = 0.9f;
    [Tooltip("점프 한 번에 드는 스태미나")]
    public float jumpStaminaCost = 4f;

    [Header("화상 (라이터로 때리면)")]
    [Tooltip("불이 붙어 있는 시간(초)")]
    public float burnSeconds = 5f;
    [Tooltip("타는 동안 입히는 피해의 합")]
    public float burnDamage = 10f;

    [Header("적이 맞았을 때 (플레이어가 때리면)")]
    [Tooltip("맞은 적이 그 자리에 굳는 시간(초): 움직임·공격 준비·공격 간격이 모두 멈춘다")]
    public float enemyHitStun = 0.15f;
    [Tooltip("굳었다 풀린 뒤 잠깐 느려지는 정도 (1 = 그대로, 0.85 = 15% 느리게)")]
    [Range(0.3f, 1f)] public float enemyHitSlow = 0.85f;
    [Tooltip("느려지는 시간(초). 맞고 멈칫한 뒤 다시 움직일 때부터 센다")]
    public float enemyHitSlowSeconds = 0.5f;

    [Header("짐")]
    [Tooltip("가방 없이 들 수 있는 무게. 가방을 메면 가방마다 더 늘어난다 (ItemDatabase의 CarryBonus)")]
    public float carryCapacity = 5f;
    [Tooltip("소지 무게가 들 수 있는 무게의 이 비율부터 걸음이 느려지기 시작한다 (0.8 = 80%)")]
    [Range(0, 1)] public float slowLoadRatio = 0.8f;
    [Tooltip("짐이 가득 찼을 때(100%) 이동 속도 배율. slowLoadRatio부터 100%까지 서서히 이 값으로 줄어든다 (0.6 = 40% 느리게)")]
    [Range(0.1f, 1f)] public float fullLoadSpeedMultiplier = 0.6f;
    [Tooltip("배터리 1개로 손전등을 켤 수 있는 시간(초)")]
    public float flashlightSecondsPerBattery = 300f;
    public float fuelPower = 35f;

    [Header("도시 탐험")]
    [Tooltip("이 시간(초)이 지나면 붉은 밤이 된다")]
    public float expeditionSeconds = 300f;
    [Tooltip("102동 탐험 제한시간(초). 보스가 있는 곳이라 도시보다 길다 (사용자 11-28 '10분')")]
    [Min(1f)] public float apt102ExpeditionSeconds = 600f;
    [Tooltip("붉은 밤: redNightInterval초마다 체력이 이만큼 준다")]
    public float redNightDamage = 3f;
    public float redNightInterval = 3f;
    [Tooltip("아이템 자리마다 아이템이 놓일 확률 (0.45 = 45%)")]
    [Range(0, 1)] public float itemSpawnChance = 0.45f;
    [Tooltip("모든 아이템 자리의 놓일 확률에 곱하는 배율 (1 = 그대로, 1.03 = 3% 더 자주). 자리마다 따로 정한 확률(102동의 0.7·0.8 등)에도 곱한다. 꼭 나오는 자리는 그대로")]
    [Min(0f)] public float itemDropMultiplier = 1.03f; // 2026-12-06 사용자: 전체 아이템 드롭률 3% 상향 (트럭 레시피를 줄이기 전에 먼저 시험)
    public int startZombies = 3;
    public int maxZombies = 10;
    public int dogCount = 2;
    [Tooltip("탐험 초반/막바지의 좀비 추가 간격(초)")]
    public float zombieSpawnIntervalStart = 50f;
    public float zombieSpawnIntervalEnd = 20f;
    [Tooltip("플레이어와 이 거리 안에서는 좀비가 생기지 않는다")]
    public float safeRadius = 30f;
    [Tooltip("탐험마다 잡상인이 나타날 확률 (0.1 = 10번에 한 번)")]
    [Range(0, 1)] public float traderChance = 0.2f;
    [Tooltip("탐험마다 약탈자가 나타날 확률")]
    [Range(0, 1)] public float raiderChance = 0.3f;

    [Header("날씨 (도시만, 탐험마다 하나. 2026-11-30 임시 수치, 12-01 코드에서 옮김)")]
    [Tooltip("한파가 섞이기 시작하는 날 (사용자 11-30)")]
    public int snowFromDay = 35;
    [Tooltip("한파 시작 전: 맑음·안개 확률. 나머지는 비 (둘의 합이 1을 넘으면 비가 나오지 않는다)")]
    [Range(0, 1)] public float weatherClearChance = 0.4f;
    [Range(0, 1)] public float weatherFogChance = 0.3f;
    [Tooltip("한파 시작 뒤: 맑음·안개·비 확률. 나머지는 한파 (0.3·0.22·0.2이면 28%). 셋의 합이 1을 넘으면 한파가 나오지 않는다")]
    [Range(0, 1)] public float lateClearChance = 0.3f;
    [Range(0, 1)] public float lateFogChance = 0.22f;
    [Range(0, 1)] public float lateRainChance = 0.2f;
    [Tooltip("비 오는 날 감염자가 소리를 듣는 거리 배율 (빗소리에 발소리가 묻힌다)")]
    [Range(0.1f, 1f)] public float rainHearingMultiplier = 0.7f;
    [Tooltip("안개 낀 날 감염자 시야 배율 (0.73이면 11 m → 약 8 m)")]
    [Range(0.1f, 1f)] public float fogSightMultiplier = 0.73f;

    [Header("한파 날 체온 (탐험마다 100에서 시작. 2026-11-30 임시 수치, 12-01 코드에서 옮김)")]
    [Tooltip("지붕 없는 바깥에서 초마다 줄어드는 체온 (0.6이면 100 → 0까지 약 2분 47초)")]
    public float coldDrainPerSecond = 0.6f;
    [Tooltip("건물 안에서 초마다 오르는 체온")]
    public float coldRecoverPerSecond = 2f;
    [Tooltip("체온이 0이면 coldFreezeInterval초마다 체력이 이만큼 준다")]
    public float coldFreezeDamage = 3f;
    [Min(0.1f)] public float coldFreezeInterval = 3f;
    [Tooltip("방한 외투를 입으면(외투 칸) 체온이 주는 속도에 곱하는 배율 (0.5 = 절반). 바꾸면 ItemDatabase의 방한 외투 설명('절반 속도')도 고친다")]
    [Range(0, 1)] public float coatColdDrainMultiplier = 0.5f;

    [Header("적 (피 / 데미지 / 속도 / 딜레이 / 등장 턴)")]
    // 체력 2026-12-06 사용자: 감염자 100→120, 원거리 150→90, 거대 300→230, 약탈자 100→80 (에셋에도 같은 값)
    // 감염자(일반)는 기본 종류다: fromTurn을 다른 감염자 종류의 fromTurn 중 가장 작은 값보다 늦게 두면, 나올 종류가 없는 날에는
    // 그래도 일반 감염자가 나온다 (CityDirector.PickKind). 들개·약탈자는 fromTurn 전에는 나오지 않는다 (2026-12-06 점검)
    public EnemyStats zombie = new EnemyStats("감염자", 120, 12, 8, 1.6f, 1);
    public EnemyStats leatherZombie = new EnemyStats("가죽 감염자", 200, 20, 10, 1.6f, 5);
    public EnemyStats rangedZombie = new EnemyStats("원거리 감염자", 90, 10, 8, 3f, 8);
    public EnemyStats heavyZombie = new EnemyStats("거대 감염자", 230, 30, 8, 3f, 15);
    public EnemyStats dog = new EnemyStats("들개", 80, 8, 13, 2f, 1);
    public EnemyStats raider = new EnemyStats("약탈자", 80, 15, 10, 1f, 3);
    // 102동 보스 (2026-11-28): 옥탑 기계실에서 통신 중계기함을 지키는 하나. 임시 수치
    // 2026-12-01 보스전 시험 뒤 (사용자 "피해도 낮추기"): 체력 900/1100/800 → 550/650/500 (합금 방망이 25~33번), 피해 30/40/28 → 22/28/20 (4~5번 맞아야 쓰러진다)
    // 2026-12-01부터 보스 셋의 값도 GameBalance.asset에 저장돼 있다 (값 그대로). 바꿀 때는 인스펙터에서 고쳐 저장하고, 아래 기본값도 같은 값으로 맞춘다 (기본값만 고치면 반영되지 않는다)
    // 보스 셋의 fromTurn(67)은 쓰지 않는다: 보스는 102동이 열리는 날(Destinations.UnlockTurn)부터 나온다. 날짜를 바꾸려면 그쪽을 고친다 (2026-12-06 점검)
    public EnemyStats bossFire = new EnemyStats("불탄 소방관", 550, 22, 9, 2.6f, 67);
    public EnemyStats bossChief = new EnemyStats("관리소장", 650, 28, 7, 3f, 67);
    // 12-03 (사용자 "수리공 손보기"): 70일째 배율로 재니 수리공만 회복 없이 못 버텼다 (끌어당겨 연달아 맞음, 145~358). 피해 20 → 15
    public EnemyStats bossTech = new EnemyStats("통신 수리공", 500, 15, 10, 2.2f, 67);
    [Tooltip("좀비가 배회할 때 속도(m/s)")]
    public float zombieWanderSpeed = 0.7f;
    public float zombieSightRange = 11f;
    [Tooltip("플레이어 소음 1당 들리는 거리")]
    public float zombieHearingRange = 8f;
    [Tooltip("손전등을 켜면 좀비 시야가 이 배율만큼 늘어난다")]
    public float flashlightVisibility = 1.5f;
    [Tooltip("원거리 좀비 투사체 사거리(m)")]
    public float rangedAttackRange = 12f;

    [Header("추격 속도 성장 (EnemyPace: 턴이 지날수록 원래 속도에 가까워진다)")]
    [Tooltip("이 턴이 될 때마다 추격 속도가 한 단계 오른다. 마지막 턴부터는 원래 속도(위 EnemyStats.speed)")]
    public int[] paceStageTurns = { 12, 22, 37, 52, 67, 77, 85 };
    [Tooltip("첫 단계 전까지의 추격 속도 배율. 작은 놈일수록 덜 느리고 큰 놈일수록 훨씬 둔하다 (들개 > 약탈자 > 감염자 > 원거리 > 가죽 > 거대)")]
    [Range(0.05f, 1f)] public float paceStartDog = 0.5f;
    [Range(0.05f, 1f)] public float paceStartRaider = 0.42f;
    [Range(0.05f, 1f)] public float paceStartZombie = 0.36f;
    [Range(0.05f, 1f)] public float paceStartRanged = 0.34f;
    [Range(0.05f, 1f)] public float paceStartLeather = 0.28f;
    [Range(0.05f, 1f)] public float paceStartHeavy = 0.2f;
    [Tooltip("공격력도 추격 속도와 같은 날에 한 단계씩 오른다. 이 값은 마지막 단계부터의 공격력 배율이다 (1.3 = 1.3배, 1이면 오르지 않는다). "
        + "첫 단계 전에는 1배이고 단계마다 고르게 오른다. 탐험 안에서 시간이 갈수록 붙는 배율(감염자 최대 1.3배 · 들개 1.2배)과 곱해진다")]
    [Range(1f, 3f)] public float paceDamageMax = 1.3f;
    [Tooltip("속도가 오르기 몇 턴 전부터 방공호(출입구·침대·돌아왔을 때)에서 경고하는가")]
    public int paceWarnTurns = 2;

    [Header("방공호 정전 (전력 0%)")]
    [Tooltip("정전 중 출입구로 좀비가 들어오는 간격(초)")]
    public float outageZombieInterval = 20f;

    // m/s로 바꾼 값
    public float WalkSpeed => playerSpeed * speedUnit;
    public float RunSpeed => WalkSpeed * runMultiplier;
    public float CrouchSpeed => WalkSpeed * crouchMultiplier;
    public float ToMetersPerSecond(float designSpeed) => designSpeed * speedUnit;

#if UNITY_EDITOR
    // 날씨 확률은 차례로 더해 고르므로(Weather.Pick) 합이 1을 넘으면 뒤쪽 날씨가 말없이 사라진다. 값을 고치지 않고 경고만 한다
    void OnValidate()
    {
        if (weatherClearChance + weatherFogChance > 1.0001f)
            Debug.LogWarning("[GameBalance] 한파 전 맑음 + 안개 확률이 1을 넘는다: 비가 나오지 않는다", this);
        if (lateClearChance + lateFogChance + lateRainChance > 1.0001f)
            Debug.LogWarning("[GameBalance] 한파 뒤 맑음 + 안개 + 비 확률이 1을 넘는다: 한파가 나오지 않는다", this);
    }
#endif

    static GameBalance current;

    public static GameBalance Data
    {
        get
        {
            if (current == null)
            {
                current = Resources.Load<GameBalance>("GameBalance");
                if (current == null) current = CreateInstance<GameBalance>();
            }
            return current;
        }
    }
}
