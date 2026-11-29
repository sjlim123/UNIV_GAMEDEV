using System.Collections.Generic;
using UnityEngine;

// 일반 좀비(감염자)의 새 몸: 하나로 이어진 피부 메시(뼈 53개, 거리별 LOD 3단계)를 얹고,
// 게임 관절(Body·Head·Jaw·팔·다리)은 감염자 전용 자리에 보이지 않게 둔다. 좀비 코드·래그돌은 지금처럼 관절을 움직이고,
// SkinnedZombieDriver가 매 프레임 그 움직임을 척추·목·쇄골·손가락 뼈에 나눠 준다.
// 모델: ModelWork/Enemies/zombie_common (AI 원본을 잘라 다듬은 것, export/manifest.json). 파일이 없으면 예전처럼 관(ProcMesh)으로 짓는다.
public static partial class CharacterModels
{
    // ---- Tripo 감염자 (2026-11-26, 사용자 "힉스필드에서 Tripo로", "5번 8번 둘 다 — 시각적 다양성") ----
    // 사실적으로 썩은 감염자 두 가지 (a 단정한 머리·가슴 피, b 헝클어진 머리·피 묻은 입). 뼈 67개(Tripo 사람형 리깅), 품질 4단계 LOD.
    // 플레이어 모델 몸(CharacterModels.Player.cs)과 같은 규칙: 게임 관절은 쉬는 회전 = 팔다리가 -y로 곧게, 모델 뼈 자리에 세우고
    // SkinnedPlayerDriver가 매 프레임 관절 → 뼈로 옮긴다. 키는 눈 높이로 맞춘다. 이 모델에는 아래턱 뼈가 없어 Jaw 관절은 움직여도 보이지 않는다.
    // 모델: Resources/Enemies/ZombieCommon/zombie_common_a·b.prefab (편집기 '감염자 Tripo 모델: 가중치·품질 4단계·프리팹'). 없으면 아래 예전 피부 메시
    public static bool UseTripoZombie = true;
    const float ZombieEyeH = 1.62f;
    static readonly string[] TripoZombieRes = { "zombie_common_a", "zombie_common_b" };
    static readonly GameObject[] tripoZombiePrefab = new GameObject[2];
    static bool tripoZombieLoaded;

    static bool TripoCommonZombie(Builder b, int variant)
    {
        if (!UseTripoZombie) return false;
        if (!tripoZombieLoaded)
        {
            tripoZombieLoaded = true;
            for (int i = 0; i < 2; i++) tripoZombiePrefab[i] = Resources.Load<GameObject>(SkinnedDir + TripoZombieRes[i]);
        }
        int k = Mathf.Abs(variant) % 2;
        var prefab = tripoZombiePrefab[k] != null ? tripoZombiePrefab[k] : tripoZombiePrefab[1 - k];
        return prefab != null && TripoSkinnedBody(b, prefab, 0.7f) != null;
    }

    // ---- 가죽 감염자 = 감염된 군인 (2026-11-27, 사용자 "갑바 정도의 군복", 그림 5·7 두 가지) ----
    // 장비 6개(방탄조끼·전투모·어깨 보호대 둘·무릎 보호대 둘)는 프리팹에서 뼈 아래에 붙어 있다 (편집기 '가죽 감염자 Tripo 모델: 몸 a·b + 장비 맞춰 붙이기').
    // 이름(ChestArmor·HelmetArmor·ShoulderArmor·KneeArmor)으로 찾아 갑옷 조각 목록에 넣으면 Zombie.LoseArmor가 맞을 때마다 하나씩 떨어뜨린다
    public static bool UseTripoLeather = true;
    static readonly string[] TripoLeatherRes = { "Enemies/ZombieLeather/zombie_leather_a", "Enemies/ZombieLeather/zombie_leather_b" };
    static readonly GameObject[] tripoLeatherPrefab = new GameObject[2];
    static bool tripoLeatherLoaded;
    static readonly HashSet<string> ArmorNames = new HashSet<string> { "ChestArmor", "HelmetArmor", "ShoulderArmor", "KneeArmor" };

    static bool TripoLeatherZombie(Builder b)
    {
        if (!UseTripoLeather) return false;
        if (!tripoLeatherLoaded)
        {
            tripoLeatherLoaded = true;
            for (int i = 0; i < 2; i++) tripoLeatherPrefab[i] = Resources.Load<GameObject>(TripoLeatherRes[i]);
        }
        int k = Random.Range(0, 2);
        var prefab = tripoLeatherPrefab[k] != null ? tripoLeatherPrefab[k] : tripoLeatherPrefab[1 - k];
        if (prefab == null) return false;
        var skin = TripoSkinnedBody(b, prefab, 0.7f);
        if (skin == null) return false;
        foreach (var t in skin.GetComponentsInChildren<Transform>(true))
            if (ArmorNames.Contains(t.name)) b.Rig.Armor.Add(t);
        return true;
    }

    // ---- 원거리 감염자 (2026-11-27, 사용자 "2와 4", "새총 4번") ----
    // 겨자색 후드를 쓴 마른 감염자 두 가지. 새총(Tripo Y자 틀 + 코드 고무줄)은 ZombieLooks가 왼 주먹(rig.GripL)에 꽂는다
    public static bool UseTripoRanged = true;
    static readonly string[] TripoRangedRes = { "Enemies/ZombieRanged/zombie_ranged_a", "Enemies/ZombieRanged/zombie_ranged_b" };
    static readonly GameObject[] tripoRangedPrefab = new GameObject[2];
    static bool tripoRangedLoaded;

    static bool TripoRangedZombie(Builder b)
    {
        if (!UseTripoRanged) return false;
        if (!tripoRangedLoaded)
        {
            tripoRangedLoaded = true;
            for (int i = 0; i < 2; i++) tripoRangedPrefab[i] = Resources.Load<GameObject>(TripoRangedRes[i]);
        }
        int k = Random.Range(0, 2);
        var prefab = tripoRangedPrefab[k] != null ? tripoRangedPrefab[k] : tripoRangedPrefab[1 - k];
        if (prefab == null || TripoSkinnedBody(b, prefab, 0.7f) == null) return false;
        b.Rig.CurlL = 1.35f; // 새총 손잡이를 꽉 쥔다 (1 = 느슨한 주먹)
        return true;
    }

    // ---- 거대 감염자 (2026-11-28, 사용자 "5678 스타일로", "10 14번 좋네요") ----
    // 공사장 작업복(주황 안전 조끼·공구 벨트·안전화)을 입은 변이 거인 두 가지. 오른팔이 굵고 긴 붉은 변이 팔(뼈 돌기·발톱).
    // 키는 다른 감염자처럼 눈 높이로 맞추고, Zombie가 몸 전체를 1.35배로 키운다
    public static bool UseTripoHeavy = true;
    static readonly string[] TripoHeavyRes = { "Enemies/ZombieHeavy/zombie_heavy_a", "Enemies/ZombieHeavy/zombie_heavy_b" };
    static readonly GameObject[] tripoHeavyPrefab = new GameObject[2];
    static bool tripoHeavyLoaded;

    static bool TripoHeavyZombie(Builder b)
    {
        if (!UseTripoHeavy) return false;
        if (!tripoHeavyLoaded)
        {
            tripoHeavyLoaded = true;
            for (int i = 0; i < 2; i++) tripoHeavyPrefab[i] = Resources.Load<GameObject>(TripoHeavyRes[i]);
        }
        int k = Random.Range(0, 2);
        var prefab = tripoHeavyPrefab[k] != null ? tripoHeavyPrefab[k] : tripoHeavyPrefab[1 - k];
        return prefab != null && TripoSkinnedBody(b, prefab, 0.9f) != null; // 내려치려고 쥔 큰 주먹
    }

    // ---- 102동 보스 (2026-11-28, 사용자 "102동 보스", 세 명 모두, 그림 1·14·10) ----
    // 피폭된 소방관(방화복·헬멧·등 공기통)·아파트 관리소장(작업복·패딩 조끼·열쇠 꾸러미)·옥상 통신 수리공(주황 작업복·안전벨트·몸에 감긴 케이블).
    // 키는 다른 감염자처럼 눈 높이로 맞추고, Zombie가 몸 전체를 1.42배로 키운다. 소방관 등 공기통은 빌드가 가슴뼈에만 붙였다 (ZombieTripoBuild.FixFireTanks)
    public static bool UseTripoBoss = true;
    static readonly string[] TripoBossRes = { "Enemies/Boss/boss_fire", "Enemies/Boss/boss_chief", "Enemies/Boss/boss_tech" };
    static readonly GameObject[] tripoBossPrefab = new GameObject[3];
    static bool tripoBossLoaded;

    static bool TripoBoss(Builder b, int variant)
    {
        if (!UseTripoBoss) return false;
        if (!tripoBossLoaded)
        {
            tripoBossLoaded = true;
            for (int i = 0; i < 3; i++) tripoBossPrefab[i] = Resources.Load<GameObject>(TripoBossRes[i]);
        }
        var prefab = tripoBossPrefab[Mathf.Clamp(variant, 0, 2)];
        return prefab != null && TripoSkinnedBody(b, prefab, 0.9f) != null; // 내려치려고 쥔 큰 주먹
    }

    // ---- 약탈자 (2026-11-28, 사용자 "약탈자는 1번 3번으로") ----
    // 감염되지 않은 30대 습격자 두 가지 (가죽 조끼·붉은 반다나·이마 위 고글·팔 붕대·무릎 보호대). 오른 주먹(rig.GripR)에 Tripo 못 박힌 방망이 (ZombieLooks.BuildBat)
    public static bool UseTripoRaider = true;
    static readonly string[] TripoRaiderRes = { "Enemies/Raider/raider_a", "Enemies/Raider/raider_b" };
    static readonly GameObject[] tripoRaiderPrefab = new GameObject[2];
    static bool tripoRaiderLoaded;

    static bool TripoRaider(Builder b)
    {
        if (!UseTripoRaider) return false;
        if (!tripoRaiderLoaded)
        {
            tripoRaiderLoaded = true;
            for (int i = 0; i < 2; i++) tripoRaiderPrefab[i] = Resources.Load<GameObject>(TripoRaiderRes[i]);
        }
        int k = Random.Range(0, 2);
        var prefab = tripoRaiderPrefab[k] != null ? tripoRaiderPrefab[k] : tripoRaiderPrefab[1 - k];
        if (prefab == null || TripoSkinnedBody(b, prefab, 0.5f) == null) return false;
        b.Rig.CurlR = 1.35f; // 방망이 손잡이를 꽉 쥔다
        return true;
    }

    // ---- 들개 (2026-11-28, 사용자 "네 2 8로 작업하시고 유일 동물이다보니 리깅에 매우 체계적으로") ----
    // 마른 들개 a(그림 2)·감염된 개 b(그림 8). Tripo 'Other' 자동 리깅(뼈 37개, 이름이 제멋대로) → DogRigMap이 생김새로 뼈를 찾고,
    // 게임 관절(Body·Neck·Head·Jaw·Leg 4·Knee 4·Tail)을 그 뼈 자리에 세운 뒤 SkinnedDogDriver가 매 프레임 관절 → 뼈로 옮긴다.
    // 크기: 뒷다리 꼭대기(엉덩이 관절) 높이를 예전 개와 같게 (래그돌 콜라이더 크기가 예전 몸 기준). 턱뼈가 없어 입은 으르렁 벌린 채로 고정
    public static bool UseTripoDog = true;
    const float DogHipH = 0.57f;
    static readonly string[] TripoDogRes = { "Enemies/Dog/dog_a", "Enemies/Dog/dog_b" };
    static readonly GameObject[] tripoDogPrefab = new GameObject[2];
    static bool tripoDogLoaded;

    static bool TripoDog(Builder b)
    {
        if (!UseTripoDog) return false;
        if (!tripoDogLoaded)
        {
            tripoDogLoaded = true;
            for (int i = 0; i < 2; i++) tripoDogPrefab[i] = Resources.Load<GameObject>(TripoDogRes[i]);
        }
        int k = Random.Range(0, 2);
        var prefab = tripoDogPrefab[k] != null ? tripoDogPrefab[k] : tripoDogPrefab[1 - k];
        if (prefab == null) return false;
        var rig = b.Rig;
        var skin = Object.Instantiate(prefab, rig.Model, false);
        skin.name = "Skin";
        skin.transform.localPosition = Vector3.zero; skin.transform.localRotation = Quaternion.identity; skin.transform.localScale = Vector3.one;
        var anim = skin.GetComponent<Animator>(); if (anim != null) Object.Destroy(anim);
        var smr = skin.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null || smr.bones == null || smr.bones.Length == 0) { Object.Destroy(skin); return false; }
        var map = DogRigMap.Find(smr.bones, rig.Model.up);
        if (map.Error != null) { Debug.LogWarning("[들개] Tripo 뼈 찾기 실패: " + map.Error); Object.Destroy(skin); return false; }
        foreach (var r in skin.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        // 머리가 모델 앞(+z)을 보게 돌리고, 엉덩이 관절 높이를 맞춘다
        var fwdLocal = rig.Model.InverseTransformDirection(map.Fwd); fwdLocal.y = 0;
        skin.transform.localRotation = Quaternion.FromToRotation(fwdLocal.normalized, Vector3.forward);
        Vector3 P(Transform t) => rig.Model.InverseTransformPoint(t.position);
        float ground = Mathf.Min(P(map.Chains[0][map.Chains[0].Count - 1]).y, P(map.Chains[2][map.Chains[2].Count - 1]).y);
        float hip = (P(map.Pivot[2]).y + P(map.Pivot[3]).y) * 0.5f - ground;
        float s = DogHipH / Mathf.Max(0.05f, hip);
        skin.transform.localScale = Vector3.one * s;
        // 발바닥을 땅에
        ground = float.MaxValue;
        for (int i = 0; i < 4; i++) ground = Mathf.Min(ground, P(map.Chains[i][map.Chains[i].Count - 1]).y);
        skin.transform.localPosition = new Vector3(0, -ground + 0.02f, 0);

        // 게임 관절: 쉬는 회전은 예전 개와 같다 (Animal이 같은 각도로 돌린다)
        var bodyPos = Vector3.zero; for (int i = 0; i < 4; i++) bodyPos += P(map.Pivot[i]); bodyPos /= 4f;
        rig.Body = b.Joint("Body", rig.Model, bodyPos);
        rig.Neck = b.Joint("Neck", rig.Body, P(map.Neck) - bodyPos);
        rig.Head = b.Joint("Head", rig.Neck, P(map.Head) - P(map.Neck));
        rig.Jaw = b.Joint("Jaw", rig.Head, Vector3.zero, new Vector3(10, 0, 0)); // 턱뼈가 없어 아무것도 움직이지 않는다
        rig.Legs = new Transform[4]; rig.Knees = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            rig.Legs[i] = b.Joint("Leg" + i, rig.Model, P(map.Pivot[i]));
            rig.Knees[i] = b.Joint("Knee" + i, rig.Legs[i], P(map.Knee[i]) - P(map.Pivot[i]));
        }
        if (map.TailDrive != null) rig.Tail = b.Joint("Tail", rig.Model, P(map.TailDrive), new Vector3(-118, 0, 0));
        // 빛나는 노란 눈 (예전 개와 같은 색): 빌드가 텍스처의 노란 눈 칠에 맞춰 머리뼈 아래에 둔 Eye_0·Eye_1 (DogTripoBuild.MarkEyes) 위에 얇은 눈알
        var eyeMat = ProcTex.Glow(Hex("C9A642"), new Color(1.5f, 1.1f, 0.25f));
        foreach (var t in skin.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Eye_")) b.Part(t, Ell("dogeyeTripo", 1f, 1f, 1f), eyeMat, Vector3.zero, null, null, false);
        skin.AddComponent<SkinnedDogDriver>().Init(rig.Model, map, rig);
        return true;
    }

    // Tripo 스킨 몸 하나를 얹고 게임 관절을 세운다. 실패하면 null
    static GameObject TripoSkinnedBody(Builder b, GameObject prefab, float curl)
    {
        var rig = b.Rig;
        var skin = Object.Instantiate(prefab, rig.Model, false);
        skin.name = "Skin";
        skin.transform.localPosition = Vector3.zero; skin.transform.localRotation = Quaternion.identity; skin.transform.localScale = Vector3.one;
        var anim = skin.GetComponent<Animator>(); if (anim != null) Object.Destroy(anim);
        var bones = new Dictionary<string, Transform>();
        foreach (var t in skin.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
        string[] need = { "Hips", "Spine", "Neck", "Head", "Left_Eye", "Right_Eye", "Left_UpperArm", "Left_LowerArm", "Left_Hand", "Right_UpperArm", "Right_LowerArm", "Right_Hand",
            "Left_UpperLeg", "Left_LowerLeg", "Left_Foot", "Right_UpperLeg", "Right_LowerLeg", "Right_Foot", "Left_MiddleProximal", "Right_MiddleProximal" };
        foreach (var n in need)
            if (!bones.ContainsKey(n)) { Object.Destroy(skin); return null; }
        foreach (var r in skin.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        // 키: 눈 높이를 맞춘다 (Tripo 모델은 키 약 1 단위로 나온다)
        Vector3 P(string n) => rig.Model.InverseTransformPoint(bones[n].position);
        float eye = (P("Left_Eye").y + P("Right_Eye").y) * 0.5f;
        skin.transform.localScale = Vector3.one * (ZombieEyeH / Mathf.Max(0.1f, eye));

        // 관절: 쉬는 회전 = 팔다리가 아래(-y)로 곧게. 자식 관절은 부모 바로 아래 뼈 길이만큼 (SkinnedPlayer와 같다)
        float upper = (P("Left_LowerArm") - P("Left_UpperArm")).magnitude, fore = (P("Left_Hand") - P("Left_LowerArm")).magnitude;
        float thigh = (P("Left_LowerLeg") - P("Left_UpperLeg")).magnitude, shin = (P("Left_Foot") - P("Left_LowerLeg")).magnitude;
        var hips = b.Joint("Hips", rig.Model, P("Hips"));
        rig.Body = b.Joint("Body", rig.Model, P("Spine"));
        rig.Head = b.Joint("Head", rig.Body, P("Head") - P("Spine"));
        rig.Jaw = b.Joint("Jaw", rig.Head, Vector3.zero);
        foreach (var s in new[] { "L", "R" })
        {
            string pre = s == "L" ? "Left_" : "Right_";
            // 팔 길이는 쪽마다 잰다 (거대 감염자의 변이 오른팔은 왼팔보다 길다)
            float up = (P(pre + "LowerArm") - P(pre + "UpperArm")).magnitude, fr = (P(pre + "Hand") - P(pre + "LowerArm")).magnitude;
            var arm = b.Joint("Arm" + s, rig.Body, P(pre + "UpperArm") - P("Spine"));
            var fo = b.Joint("Fore" + s, arm, new Vector3(0, -up, 0));
            var hand = b.Joint("Hand" + s, fo, new Vector3(0, -fr, 0));
            var leg = b.Joint("Leg" + s, rig.Model, P(pre + "UpperLeg"));
            var sh = b.Joint("Shin" + s, leg, new Vector3(0, -thigh, 0));
            if (s == "L") { rig.ArmL = arm; rig.ForeL = fo; rig.HandL = hand; rig.LegL = leg; rig.ShinL = sh; }
            else { rig.ArmR = arm; rig.ForeR = fo; rig.HandR = hand; rig.LegR = leg; rig.ShinR = sh; }
        }
        rig.ThighLen = thigh; rig.ShinLen = shin; rig.UpperArmLen = upper; rig.ForearmLen = fore;
        rig.BodyY = P("Spine").y;
        rig.Shoulder = P("Right_UpperArm") - P("Spine");
        rig.AnkleH = P("Left_Foot").y;
        rig.CurlL = rig.CurlR = curl; // 할퀴려는 갈고리 손 (1 = 느슨한 주먹)
        // 주먹 구멍 가운데 (새총 손잡이가 지나는 곳): 손목→가운뎃손가락 뿌리 길이 d의 0.85배 아래, 손바닥 쪽(+x, 손가락이 굽는 쪽)으로 0.25d.
        // 쥔 손 뼈 자리를 플레이 중에 재어 정한 비율 (원거리 감염자 a·b, CurlL 1.35)
        float d = (P("Left_MiddleProximal") - P("Left_Hand")).magnitude;
        rig.GripL = new Vector3(0.25f * d, -(fore + 0.85f * d), 0f);
        rig.GripReach = upper + fore + 0.85f * d;
        // 오른 주먹 가운데: 왼손과 거울 (손바닥 쪽이 -x)
        float dR = (P("Right_MiddleProximal") - P("Right_Hand")).magnitude;
        float foreR = (P("Right_Hand") - P("Right_LowerArm")).magnitude;
        rig.GripR = new Vector3(-0.25f * dR, -(foreR + 0.85f * dR), 0f);
        skin.AddComponent<SkinnedPlayerDriver>().Init(rig, hips, bones);
        return skin;
    }

    public static bool UseSkinnedCommonZombie = true;
    const string SkinnedDir = "Enemies/ZombieCommon/";
    static GameObject skinnedPrefab;
    static Material skinnedBody, skinnedEye;
    static bool skinnedLoaded;

    static bool SkinnedCommonZombie(Builder b)
    {
        if (!UseSkinnedCommonZombie) return false;
        if (!skinnedLoaded)
        {
            skinnedLoaded = true;
            skinnedPrefab = Resources.Load<GameObject>(SkinnedDir + "zombie_common");
            skinnedBody = Resources.Load<Material>(SkinnedDir + "M_ZombieCommon_Body");
            skinnedEye = Resources.Load<Material>(SkinnedDir + "M_ZombieCommon_Eye");
            if (skinnedEye != null) skinnedEye.EnableKeyword("_EMISSION"); // 빌드·다시 들여오기에서 꺼지는 일이 있다
        }
        if (skinnedPrefab == null || skinnedBody == null) return false;

        var rig = b.Rig;
        var skin = Object.Instantiate(skinnedPrefab, rig.Model, false);
        skin.name = "Skin";
        var anim = skin.GetComponent<Animator>();
        if (anim != null) Object.Destroy(anim);

        var bones = new Dictionary<string, Transform>();
        foreach (var t in skin.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
        var mats2 = new[] { skinnedBody, skinnedEye != null ? skinnedEye : skinnedBody };
        foreach (var r in skin.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            r.sharedMaterials = r.sharedMesh != null && r.sharedMesh.subMeshCount > 1 ? mats2 : new[] { skinnedBody };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        // 관절은 뼈의 쉬는 자리에 (Model 기준). 손·발 끝까지 맞으므로 래그돌 캡슐·공격 판정이 새 몸과 맞는다
        Vector3 P(string n) => rig.Model.InverseTransformPoint(bones[n].position);
        var hips = b.Joint("Hips", rig.Model, P("Hips"));
        rig.Body = b.Joint("Body", rig.Model, P("Spine"));
        rig.Head = b.Joint("Head", rig.Body, P("Head") - P("Spine"));
        rig.Jaw = b.Joint("Jaw", rig.Head, P("Jaw") - P("Head"));
        foreach (var s in new[] { "L", "R" })
        {
            var arm = b.Joint("Arm" + s, rig.Body, P("Arm" + s) - P("Spine"));
            var fore = b.Joint("Fore" + s, arm, P("Fore" + s) - P("Arm" + s));
            var hand = b.Joint("Hand" + s, fore, P("Hand" + s) - P("Fore" + s));
            var leg = b.Joint("Leg" + s, rig.Model, P("Leg" + s));
            var shin = b.Joint("Shin" + s, leg, P("Shin" + s) - P("Leg" + s));
            if (s == "L") { rig.ArmL = arm; rig.ForeL = fore; rig.HandL = hand; rig.LegL = leg; rig.ShinL = shin; }
            else { rig.ArmR = arm; rig.ForeR = fore; rig.HandR = hand; rig.LegR = leg; rig.ShinR = shin; }
        }
        skin.AddComponent<SkinnedZombieDriver>().Init(rig, hips, bones);
        return true;
    }
}
