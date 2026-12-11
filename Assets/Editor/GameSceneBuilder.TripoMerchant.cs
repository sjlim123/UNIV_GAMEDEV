using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 도시의 잡상인 NPC를 Tripo 모델로 (2026-12-11, 임성진 "잡상인 모델링까지만 트리포로 바로 적용합시다").
// 모델: Assets/ThirdParty/Tripo/Models/npc_merchant_01 (만든 방법: SOURCE.md). Blender에서 손본 판: 키 1.78 m(모자 꼭대기), 원점 = 두 발 사이 바닥, 앞 = +Z, 뼈 없는 정적 메시.
// 잡상인 몸은 씬이 아니라 실행 중에 짓는다 (CharacterFigure → CharacterModels.Build). 그래서 품질별 판 묶음(LODGroup + QualityLod)을
// Resources 프리팹(Assets/Resources/NPC/npc_merchant_01.prefab)으로 저장하고, 실행 중 CharacterModels.TripoMerchant가 Resources.Load로 얹는다 (빌드에 들어간다).
//  - 메뉴 하나가 품질별 판 넷(Q0~Q3)·재질 넷(M_TR_npc_merchant_01_q0..q3)·Resources 프리팹을 만든다 (다른 모델의 판·재질은 건드리지 않는다). 씬 생성은 필요 없다
//  - 프리팹이 없으면 실행 중 예전 코드 잡상인(CharacterModels.Merchant)이 그대로 나온다
public static partial class GameSceneBuilder
{
    const string NmId = "npc_merchant_01";
    // 낮음·중간·높음 (매우 높음 = Blender 판 59,180). 12-11 품질 사진(Docs/맵모델링_미리보기/27_잡상인/품질단계): 낮음을 이음매 지키기로 줄이면(3,558)
    // 모자가 뾰족해지고 코트·다리가 큰 삼각형으로 깨졌다 → 낮음만 4,000으로 새로 굽는다 (조각 477, 256 텍스처). 중간·높음은 원본 UV 그대로 반듯했다
    static readonly int[] NmTargets = { 4000, 8000, 20000 };
    static readonly int[] NmRebake = { 0 };
    const string NmPrefabDir = "Assets/Resources/NPC";

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질·프리팹 만들기 (도시 잡상인)")]
    static void NmBuild() => Debug.Log("[GameSceneBuilder] Tripo 잡상인: " + NmBuildCore());

    static string NmBuildCore()
    {
        const string tag = "[GameSceneBuilder] Tripo 잡상인: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return "playing"; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return "busy"; }
        string q3 = $"{TripoModelDir}/{NmId}/{LpTierDir[3]}/{NmId}_q3";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(q3 + ".fbx") == null) { Debug.LogWarning(tag + "Q3 FBX 없음"); return "no fbx"; }
        // 매우 높음 색 텍스처는 2048 ('매우 높음'에서만 원래 크기, 그 아래 품질은 HighRes 묶음으로 반) — 컷씬 소품과 같다
        var ti = AssetImporter.GetAtPath(q3 + "_diff.jpg") as TextureImporter;
        if (ti != null && (ti.maxTextureSize != 2048 || ti.mipmapLimitGroupName != HighResGroup || !ti.sRGBTexture || !ti.mipmapEnabled))
        {
            ti.maxTextureSize = 2048; ti.mipmapLimitGroupName = HighResGroup; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.alphaSource = TextureImporterAlphaSource.None;
            ti.SaveAndReimport();
        }
        TtForceRebake[NmId] = NmRebake;
        string made = TtMake(NmId, NmTargets);
        Debug.Log(tag + "판 " + made);

        var lost = new List<string>();
        int fresh = 0;
        for (int q = 0; q < 4; q++)
        {
            string tex = $"{TripoModelDir}/{NmId}/{LpTierDir[q]}/{NmId}_q{q}_diff";
            if (AssetDatabase.GetMainAssetTypeAtPath(tex + ".png") == null && AssetDatabase.GetMainAssetTypeAtPath(tex + ".jpg") == null) lost.Add($"q{q}");
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{NmId}_q{q}.mat") == null) fresh++;
        }
        if (lost.Count > 0) { Debug.LogWarning(tag + "텍스처가 없어 재질을 만들지 않았다: " + string.Join(", ", lost)); return made + " / 텍스처 없음 " + string.Join(",", lost); }
        // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장한다: 메모리에서 틀어진 다른 재질이 함께 저장되지 않게 먼저 정리한다 (등갓·컷씬 소품과 같다)
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials(NmId + "_mats"));
        }
        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false;
        try
        {
            for (int q = 0; q < 4; q++)
            {
                var m = TripoTierMat(NmId, q);
                EditorUtility.SetDirty(m);
                mats.Add(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
        }
        finally
        {
            kKeepMaterials = keepWas;
            foreach (var m in mats) { kCreated.Remove(m); kWritten.Remove(m); }
        }

        // Resources 프리팹: 뿌리(원점 = 두 발 사이 바닥) 아래 품질별 판 LOD 묶음 'Model' (LODGroup + QualityLod). 움직이는 몸이라 정적 표시는 달지 않는다
        if (!AssetDatabase.IsValidFolder(NmPrefabDir)) AssetDatabase.CreateFolder("Assets/Resources", "NPC");
        var root = new GameObject(NmId);
        string result;
        try
        {
            var model = TripoTierModel(root.transform, NmId, NmId, 0f);
            if (model == null) return made + " / 품질별 판 없음 (프리팹 안 만듦)";
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            PrefabUtility.SaveAsPrefabAsset(root, $"{NmPrefabDir}/{NmId}.prefab");
            result = made + $" / 재질 {mats.Count} (새 {fresh}) / 프리팹 {NmPrefabDir}/{NmId}.prefab";
        }
        finally { Object.DestroyImmediate(root); }
        return result;
    }
}
