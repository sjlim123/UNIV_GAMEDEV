using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 인트로 컷씬 거실의 천장 등갓 (2026-12-11 Tripo 웹 스튜디오 H3.5 프리뷰, 사용자 "3번으로 생성"): 1990년대 한국 아파트 거실의 크림색 리넨 원뿔대 등갓과 낡은 놋쇠 소켓.
// 그동안은 씬 빌더의 원통 갓을 실행 중에 감추고 코드 원뿔(CutsceneDirector.TempLampShade, 12-07 임시)을 붙였다.
// Blender에서 손본 판(아래로 7.7 cm 삐져나온 놋쇠 관을 잘라 막음, 이음매 붙임, 실제 크기): 아래 테두리 지름 0.42 m, 높이 0.277 m.
// 원점 = 소켓 뚜껑 윗면이고 모델은 원점에서 아래로 매달린다. 소켓 아래 끝은 원점에서 0.128 m 아래.
//  - 메뉴 하나가 품질별 판 넷(Q0~Q3)과 재질 넷(M_TR_apt_lamp_shade_01_q0..q3)을 만든다 (다른 모델의 판·재질은 건드리지 않는다). 컷씬 씬 생성 전에 한 번
//  - 놓기: CsLampShadeModel(천장 등). 컷씬 씬 생성(GameSceneBuilder.CutsceneScene.cs CsBuildApartment)이 부른다.
//    줄(Cord)을 줄여 그 끝(y -0.423)에 모델을 달고, 원통 갓(Shade)을 지우고, 전구 구(Bulb)를 소켓 바로 아래에 붙인다. 흔들림(ceilingLamp 회전)은 그대로 따라간다.
//    높이 (12-11 사용자 "둘 다 고치기"): 처음에는 줄 끝 -0.50에 달아 임시 등갓보다 7.7 cm 낮았고 충격파 장면에서 남자 머리에 쓴 모자처럼 보였다.
//    아래 테두리를 임시 등갓의 아래 테두리(-0.70)에 맞춘다: 줄 끝 = -0.70 + 0.277 = -0.423
//    모델이 없으면 아무것도 바꾸지 않는다 (그러면 실행 중 임시 등갓이 예전처럼 갈아 끼운다)
public static partial class GameSceneBuilder
{
    const string AlShadeId = "apt_lamp_shade_01";
    static readonly int[] AlTargets = { 600, 2000, 8000 }; // 낮음·중간·높음 (매우 높음 = Blender 판 53,180). 방공호 천장 전등과 같은 크기의 작은 소품
    const float AlCordEndY = -0.423f; // 줄(Cord)이 끝나는 높이 = 모델 원점 (소켓 뚜껑 윗면). 갓 아래 테두리 = -0.70 (임시 등갓과 같다)
    const float AlBulbY = -0.584f;    // 전구 구(지름 7 cm)의 가운데: 윗면이 소켓 아래 끝(-0.551)에 닿는다 (2 mm 겹쳐 틈이 안 보이게). 전구 아래 끝 -0.619, 갓 테두리 -0.70이라 갓 안에 든다

    [MenuItem("Tools/핵폭발 생존/Tripo 품질별 판·재질 만들기 (컷씬 거실 등갓)")]
    static void AlBuild()
    {
        const string tag = "[GameSceneBuilder] Tripo 컷씬 거실 등갓: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return; }
        string q3 = $"{TripoModelDir}/{AlShadeId}/{LpTierDir[3]}/{AlShadeId}_q3";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(q3 + ".fbx") == null) { Debug.LogWarning(tag + "Q3 FBX 없음"); return; }
        // 매우 높음 색 텍스처는 2048 ('매우 높음'에서만 원래 크기, 그 아래 품질은 HighRes 묶음으로 반) — 방공호 천장 전등과 같다
        var ti = AssetImporter.GetAtPath(q3 + "_diff.jpg") as TextureImporter;
        if (ti != null && (ti.maxTextureSize != 2048 || ti.mipmapLimitGroupName != HighResGroup || !ti.sRGBTexture || !ti.mipmapEnabled))
        {
            ti.maxTextureSize = 2048; ti.mipmapLimitGroupName = HighResGroup; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.alphaSource = TextureImporterAlphaSource.None;
            ti.SaveAndReimport();
        }
        // 얇은 천 갓: 이음매를 지키며 줄인 중간(2,000)은 갓이 구겨졌고 높음(8,000)도 옆면이 우그러졌다 (12-11 품질 사진, 방공호 천장 전등 11-27과 같다).
        // 새로 구운 낮음은 반듯했다 → 중간·높음도 새로 굽는다
        TtForceRebake[AlShadeId] = new[] { 1, 2 };
        Debug.Log(tag + "판 " + TtMake(AlShadeId, AlTargets));

        var lost = new List<string>();
        int fresh = 0;
        for (int q = 0; q < 4; q++)
        {
            string tex = $"{TripoModelDir}/{AlShadeId}/{LpTierDir[q]}/{AlShadeId}_q{q}_diff";
            if (AssetDatabase.GetMainAssetTypeAtPath(tex + ".png") == null && AssetDatabase.GetMainAssetTypeAtPath(tex + ".jpg") == null) lost.Add($"q{q}");
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{AlShadeId}_q{q}.mat") == null) fresh++;
        }
        if (lost.Count > 0) { Debug.LogWarning(tag + "텍스처가 없어 재질을 만들지 않았다: " + string.Join(", ", lost)); return; }
        // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장한다: 메모리에서 틀어진 다른 재질이 함께 저장되지 않게 먼저 정리한다 (터널 바닥·보스 방 메뉴와 같다)
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials("apt_lamp_shade_mats"));
        }
        bool keepWas = kKeepMaterials;
        var mats = new List<Material>();
        kKeepMaterials = false;
        try
        {
            for (int q = 0; q < 4; q++)
            {
                var m = TripoTierMat(AlShadeId, q);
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
        Debug.Log(tag + $"재질 {mats.Count}개 (새로 만든 것 {fresh}개)");
    }

    // 컷씬 거실 천장 등(CeilingLamp)에 Tripo 등갓을 단다. 모델(판 넷·재질 넷)이 있으면 원통 갓을 지우고 전구를 내린 뒤 true, 없으면 아무것도 바꾸지 않고 false.
    // 등은 충격파에 흔들리는 물체라 정적 표시를 달지 않는다. 두 번 불러도 하나만 남는다
    static bool CsLampShadeModel(Transform lamp)
    {
        if (lamp == null || !BrReady(AlShadeId)) return false;
        var old = lamp.Find("Tripo_" + AlShadeId);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var holder = new GameObject("Tripo_" + AlShadeId).transform;
        holder.SetParent(lamp, false);
        holder.localPosition = new Vector3(0f, AlCordEndY, 0f);
        holder.localRotation = Quaternion.identity;
        var go = TripoTierModel(holder, AlShadeId, AlShadeId, 0f); // 실제 크기로 손본 모델이라 배율 1
        if (go == null) { Object.DestroyImmediate(holder.gameObject); return false; }
        var shade = lamp.Find("Shade");
        if (shade != null) Object.DestroyImmediate(shade.gameObject);
        var bulb = lamp.Find("Bulb");
        if (bulb != null) bulb.localPosition = new Vector3(0f, AlBulbY, 0f);
        // 줄(기본 원통, 높이 2 × 배율 y)이 천장(0)에서 줄 끝까지만 오게: 가운데 = 줄 끝의 반, 배율 y = 줄 길이의 반
        var cord = lamp.Find("Cord");
        if (cord != null)
        {
            cord.localPosition = new Vector3(0f, AlCordEndY * 0.5f, 0f);
            var cs = cord.localScale; cord.localScale = new Vector3(cs.x, -AlCordEndY * 0.5f, cs.z);
        }
        Debug.Log($"[GameSceneBuilder] 컷씬 거실 천장 등: Tripo 등갓 {AlShadeId} (줄 끝 y {AlCordEndY}), 원통 갓 " + (shade != null ? "지움" : "없음") + ", 전구 " + (bulb != null ? "y " + AlBulbY + "로" : "없음") + ", 줄 " + (cord != null ? "0 ~ " + AlCordEndY : "없음"));
        return true;
    }
}
