using UnityEditor;
using UnityEngine;

// 감염자 Tripo 모델 (2026-11-26, 사용자 "힉스필드에서 Tripo로 … 지금까지 만든 것을 Tripo로 다시", "5번 8번 둘 다").
// 그림 5 → zombie_common_a, 그림 8 → zombie_common_b (Assets/ThirdParty/Tripo/Enemies/, 출처는 그 폴더 SOURCE.md).
// 플레이어 모델과 같은 길: Tripo 30만 원본 + Tripo 5만 리깅(뼈 67개) → 가중치를 30만으로 옮김(PlayerModelTools, 리깅 메시가 0.98배라 맞춰 줄임)
// → 품질 4단계 LOD 프리팹(GameSceneBuilder.PmBuildFor) → Resources/Enemies/ZombieCommon/ 에 사본 (게임이 불러 쓴다: CharacterModels.Skinned.cs)
public static class ZombieTripoBuild
{
    public const string Base = "Assets/ThirdParty/Tripo/Enemies/";
    public const string OutDir = "Assets/Resources/Enemies/ZombieCommon/";
    public static readonly string[] Names = { "zombie_common_a", "zombie_common_b" };
    const float Fit = 0.98f;

    [MenuItem("Tools/핵폭발 생존/감염자 Tripo 모델: 가중치·품질 4단계·프리팹 (a·b)")]
    static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ZombieTripoBuild] 플레이 중에는 하지 않는다"); return; }
        Debug.Log("[ZombieTripoBuild] " + BuildAll());
    }

    public static string BuildAll()
    {
        var log = new System.Text.StringBuilder();
        foreach (var n in Names) log.Append(Build(n)).Append(" || ");
        return log.ToString();
    }

    // ---- 가죽 감염자 (2026-11-27): 사용자 "갑바 정도의 군복" → 감염된 군인 몸 a·b(그림 5·7) + 떨어지는 장비 4종 (GameSceneBuilder.ZombieGear.cs) ----
    public const string LeatherOutDir = "Assets/Resources/Enemies/ZombieLeather/";
    public static readonly string[] LeatherNames = { "zombie_leather_a", "zombie_leather_b" };

    [MenuItem("Tools/핵폭발 생존/가죽 감염자 Tripo 모델: 몸 a·b + 장비 맞춰 붙이기")]
    static void BuildLeatherMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ZombieTripoBuild] 플레이 중에는 하지 않는다"); return; }
        Debug.Log("[ZombieTripoBuild] " + BuildLeather());
    }

    public static string BuildLeather()
    {
        if (!AssetDatabase.IsValidFolder(LeatherOutDir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Resources/Enemies", "ZombieLeather");
        var log = new System.Text.StringBuilder();
        foreach (var n in LeatherNames)
        {
            log.Append(Build(n, LeatherOutDir)).Append(" / 장비: ");
            log.Append(GameSceneBuilder.ZgBuild(n, LeatherOutDir + n + ".prefab")).Append(" || ");
        }
        return log.ToString();
    }

    // ---- 원거리 감염자 (2026-11-27): 사용자 "2와 4"(몸 a·b), "새총 4번" → 후드 쓴 마른 감염자 + Tripo Y자 새총 틀 (GameSceneBuilder.ZombieSlingshot.cs) ----
    public const string RangedOutDir = "Assets/Resources/Enemies/ZombieRanged/";
    public static readonly string[] RangedNames = { "zombie_ranged_a", "zombie_ranged_b" };

    [MenuItem("Tools/핵폭발 생존/원거리 감염자 Tripo 모델: 몸 a·b + 새총")]
    static void BuildRangedMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ZombieTripoBuild] 플레이 중에는 하지 않는다"); return; }
        Debug.Log("[ZombieTripoBuild] " + BuildRanged());
    }

    public static string BuildRanged()
    {
        if (!AssetDatabase.IsValidFolder(RangedOutDir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Resources/Enemies", "ZombieRanged");
        var log = new System.Text.StringBuilder();
        foreach (var n in RangedNames) log.Append(Build(n, RangedOutDir)).Append(" || ");
        log.Append(BuildSlingshot());
        return log.ToString();
    }

    public static string BuildSlingshot()
    {
        SetupImport(Base + "slingshot/slingshot.fbx", false);
        return GameSceneBuilder.ZsBuild(RangedOutDir + "slingshot.prefab");
    }

    // ---- 거대 감염자 (2026-11-28): 사용자 "5678 스타일로", "10 14번 좋네요" → 공사장 작업복 변이 거인 a(그림 10)·b(그림 14 좌우 반전) ----
    public const string HeavyOutDir = "Assets/Resources/Enemies/ZombieHeavy/";
    public static readonly string[] HeavyNames = { "zombie_heavy_a", "zombie_heavy_b" };

    [MenuItem("Tools/핵폭발 생존/거대 감염자 Tripo 모델: 몸 a·b")]
    static void BuildHeavyMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ZombieTripoBuild] 플레이 중에는 하지 않는다"); return; }
        Debug.Log("[ZombieTripoBuild] " + BuildHeavy());
    }

    public static string BuildHeavy()
    {
        if (!AssetDatabase.IsValidFolder(HeavyOutDir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Resources/Enemies", "ZombieHeavy");
        var log = new System.Text.StringBuilder();
        foreach (var n in HeavyNames) log.Append(Build(n, HeavyOutDir)).Append(" || ");
        return log.ToString();
    }

    // ---- 약탈자 (2026-11-28): 사용자 "약탈자는 1번 3번으로", "방망이 3" → 가죽 조끼·반다나·고글 차림 30대 습격자 a(그림 1)·b(그림 3) + Tripo 못 박힌 야구방망이 ----
    public const string RaiderOutDir = "Assets/Resources/Enemies/Raider/";
    public static readonly string[] RaiderNames = { "raider_a", "raider_b" };

    [MenuItem("Tools/핵폭발 생존/약탈자 Tripo 모델: 몸 a·b + 못 박힌 방망이")]
    static void BuildRaiderMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ZombieTripoBuild] 플레이 중에는 하지 않는다"); return; }
        Debug.Log("[ZombieTripoBuild] " + BuildRaider());
    }

    public static string BuildRaider()
    {
        if (!AssetDatabase.IsValidFolder(RaiderOutDir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Resources/Enemies", "Raider");
        var log = new System.Text.StringBuilder();
        foreach (var n in RaiderNames) log.Append(Build(n, RaiderOutDir)).Append(" || ");
        log.Append(BuildNailBat());
        return log.ToString();
    }

    public static string BuildNailBat()
    {
        SetupImport(Base + "nailbat/nailbat.fbx", false);
        return GameSceneBuilder.ZbBuild(RaiderOutDir + "nailbat.prefab");
    }

    // ---- 102동 보스 세 명 (2026-11-28): 사용자 "102동 보스", "3개를 다 만들어서 보스 다양화", 그림 "1번 10번", 관리소장 "14번" ----
    // 피폭된 소방관(boss_fire)·아파트 관리소장(boss_chief)·옥상 통신 수리공(boss_tech). 출처·점검: SOURCE_boss_apt102.md
    public const string BossOutDir = "Assets/Resources/Enemies/Boss/";
    public static readonly string[] BossNames = { "boss_fire", "boss_chief", "boss_tech" };

    [MenuItem("Tools/핵폭발 생존/102동 보스 Tripo 모델: 소방관·관리소장·수리공")]
    static void BuildBossMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ZombieTripoBuild] 플레이 중에는 하지 않는다"); return; }
        Debug.Log("[ZombieTripoBuild] " + BuildBoss());
    }

    public static string BuildBoss()
    {
        if (!AssetDatabase.IsValidFolder(BossOutDir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Resources/Enemies", "Boss");
        var log = new System.Text.StringBuilder();
        foreach (var n in BossNames)
        {
            PlayerModelTools.WeightFix = n == "boss_fire" ? FixFireTanks : (System.Func<Vector3[], BoneWeight[], SkinnedMeshRenderer, System.Collections.Generic.List<int>, string>)null;
            try { log.Append(Build(n, BossOutDir)).Append(" || "); }
            finally { PlayerModelTools.WeightFix = null; }
        }
        return log.ToString();
    }

    // 소방관 등의 공기통: Tripo 리깅이 통 윗부분에 어깨·팔 가중치를 줘서, 팔을 뻗으면 통이 어깨 쪽으로 휘고 밸브가 뾰족하게 늘어났다 (Blender 점검).
    // → 가슴뼈 줄기보다 키의 8.5% 넘게 등 뒤, Spine~Neck(+4%) 높이, 가운데 ±16% 안의 꼭짓점은 UpperChest 0.6 + Chest 0.4로만 (8.5~10%는 원래 가중치와 섞는다)
    static string FixFireTanks(Vector3[] lv, BoneWeight[] w, SkinnedMeshRenderer smr, System.Collections.Generic.List<int> zero)
    {
        var bones = smr.bones;
        int Idx(string nm) { for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name == nm) return i; return -1; }
        int iU = Idx("UpperChest"), iC = Idx("Chest"), iS = Idx("Spine"), iN = Idx("Neck"), iH = Idx("Head"), iEL = Idx("Left_Eye"), iER = Idx("Right_Eye");
        if (iU < 0 || iC < 0 || iS < 0 || iN < 0 || iH < 0 || iEL < 0 || iER < 0) return "뼈 이름을 못 찾아 손질 안 함";
        var up = Vector3.up;
        var fwd = Vector3.ProjectOnPlane((bones[iEL].position + bones[iER].position) * 0.5f - bones[iH].position, up).normalized;
        var back = -fwd;
        float minY = float.MaxValue, maxY = float.MinValue;
        var wp = new Vector3[lv.Length];
        for (int i = 0; i < lv.Length; i++) { wp[i] = smr.transform.TransformPoint(lv[i]); minY = Mathf.Min(minY, wp[i].y); maxY = Mathf.Max(maxY, wp[i].y); }
        float H = maxY - minY;
        var chest = bones[iC].position;
        float y0 = bones[iS].position.y, y1 = bones[iN].position.y + 0.04f * H;
        var side = Vector3.Cross(up, fwd);
        int n = 0;
        for (int i = 0; i < lv.Length; i++)
        {
            var d = wp[i] - chest;
            float b = Vector3.Dot(d, back) / H;
            if (b <= 0.085f || wp[i].y <= y0 || wp[i].y >= y1 || Mathf.Abs(Vector3.Dot(d, side)) / H >= 0.16f) continue;
            float t = Mathf.Clamp01((b - 0.085f) / 0.015f);
            var acc = new System.Collections.Generic.Dictionary<int, float>();
            void A(int bi, float x) { if (x <= 0f) return; acc.TryGetValue(bi, out float o); acc[bi] = o + x; }
            var bw = w[i];
            A(bw.boneIndex0, bw.weight0 * (1 - t)); A(bw.boneIndex1, bw.weight1 * (1 - t)); A(bw.boneIndex2, bw.weight2 * (1 - t)); A(bw.boneIndex3, bw.weight3 * (1 - t));
            A(iU, 0.6f * t); A(iC, 0.4f * t);
            var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, float>>(acc);
            list.Sort((x, y) => y.Value.CompareTo(x.Value));
            float s = 0f; for (int k = 0; k < list.Count && k < 4; k++) s += list[k].Value;
            var nb = new BoneWeight();
            if (list.Count > 0) { nb.boneIndex0 = list[0].Key; nb.weight0 = list[0].Value / s; }
            if (list.Count > 1) { nb.boneIndex1 = list[1].Key; nb.weight1 = list[1].Value / s; }
            if (list.Count > 2) { nb.boneIndex2 = list[2].Key; nb.weight2 = list[2].Value / s; }
            if (list.Count > 3) { nb.boneIndex3 = list[3].Key; nb.weight3 = list[3].Value / s; }
            w[i] = nb; n++;
        }
        return $"등 공기통 꼭짓점 {n:N0}개를 가슴뼈에 붙임 (키 {H:F3})";
    }

    public static string Build(string name) => Build(name, OutDir);

    public static string Build(string name, string outDir)
    {
        string dir = Base + name + "/";
        SetupImport(dir + name + "_tex.fbx", false);
        SetupImport(dir + "_리깅5만/" + name + "_rig50k.fbx", true);
        string t = PlayerModelTools.TransferFor(name, Base, Fit);
        string q = GameSceneBuilder.PmBuildFor(name, false, Base);
        string src = dir + name + ".prefab", dst = outDir + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null) return $"{name}: 프리팹 없음 ({t} / {q})";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) != null) AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        // 게임에서는 Zombie 코드가 뼈를 돌리므로 애니메이터는 뺀다
        var pf = PrefabUtility.LoadPrefabContents(dst);
        var anim = pf.GetComponent<Animator>(); if (anim != null) Object.DestroyImmediate(anim);
        PrefabUtility.SaveAsPrefabAsset(pf, dst);
        PrefabUtility.UnloadPrefabContents(pf);
        AssetDatabase.SaveAssets();
        return $"{name}: {t} / {q} → {dst}";
    }

    // 머티리얼·애니메이션은 들여오지 않는다. 리깅 FBX는 Generic (아바타 없음: 게임 관절이 뼈를 돌린다)
    static void SetupImport(string path, bool rig)
    {
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) return;
        bool dirty = false;
        if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
        if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
        var at = rig ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        if (mi.animationType != at) { mi.animationType = at; dirty = true; }
        if (dirty) mi.SaveAndReimport();
    }
}
