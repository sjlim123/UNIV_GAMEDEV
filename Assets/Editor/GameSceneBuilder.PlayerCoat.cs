using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 방한 외투 판 (2026-12-04, 사용자 "외투를 입었을 때 몸에도 보이게", "옷은 살짝 국방색 섞어" → 국방색 35%).
// 원본: player_survivor_02/_외투/src/ 의 외투 무늬 텍스처 두 장 (Blender에서 칠함: 상의만 뼈 가중치로 골라 녹올리브+국방색 35%, 6 cm 누빔 줄,
//   갈색 가죽 소맷부리·팔꿈치 뒤·어깨 덧댐, 엉덩이 아래 22 cm 밑단. 도구 Docs/맵모델링_미리보기/23_아이콘_풍화_통일/방한외투_몸/paint_coat.py)
//   - player_survivor_02_tex_coat.jpg   (30만 UV, 4096) → 몸 q3, 1인칭 팔 hi
//   - player_survivor_02_rig50k_coat.jpg (리깅 5만 UV, 4096) → 몸 q2·q1·q0
//   - *_coat_fp.jpg 두 장: 같은 판에서 팔 부분만 30% 밝게 → 1인칭 팔 hi·lo (12-04 저녁 사용자 승인: 어둡고 따뜻한 조명에서도 1인칭에서 외투가 보이게.
//     가죽 소맷부리도 이때 소매 끝 0~3.5 cm로 내림 — "네, 내려 주세요")
// 만드는 것 (원래 판은 건드리지 않는다: 평상복 PmBuild·PaBuild의 파일 이름과 겹치지 않게 _외투 폴더에 _coat 이름으로):
//   - 몸 q0~q3 텍스처: 평상복과 같은 마스크 칠하기(PmDarkenUnderMask)와 크기·가져오기 설정(PmSaveTex와 같다)
//   - 1인칭 팔 hi·lo 아틀라스: PaBuild와 같은 자르기·묶기(PaCut·PaPack, 같은 입력이라 섬 배치가 같다)로 외투 원본을 굽는다. 노멀 맵은 평상 판을 그대로
//   - 재질: 평상 재질을 복사하고 바탕 텍스처만 바꾼다
//   - Resources/Player/player_coat.asset (PlayerCoatData): 평상 재질 → 외투 재질 짝 6개 (팔 hi·lo, 몸 q0~q3). PlayerCoatLook이 쓴다
public static partial class GameSceneBuilder
{
    const string PcDir = PmDir + "_외투";
    const string PcOut = "Assets/Resources/Player/player_coat.asset";

    [MenuItem("Tools/핵폭발 생존/플레이어 모델: 방한 외투 판 만들기")]
    static void PcBuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[GameSceneBuilder] 플레이 중에는 하지 않는다"); return; }
        Debug.Log("[GameSceneBuilder] 방한 외투 판: " + PcBuild());
    }

    public static string PcBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "플레이 중에는 하지 않는다";
        string hiSrcPath = PcDir + "/src/player_survivor_02_tex_coat.jpg", loSrcPath = PcDir + "/src/player_survivor_02_rig50k_coat.jpg";
        string hiFpPath = PcDir + "/src/player_survivor_02_tex_coat_fp.jpg", loFpPath = PcDir + "/src/player_survivor_02_rig50k_coat_fp.jpg";
        if (!File.Exists(hiSrcPath) || !File.Exists(loSrcPath) || !File.Exists(hiFpPath) || !File.Exists(loFpPath)) return "외투 원본 텍스처 없음: " + PcDir + "/src";
        var rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PmRig);
        var q3Mesh = AssetDatabase.LoadAssetAtPath<Mesh>(PmDir + "player_survivor_02_q3_skinned.asset");
        var armsData = AssetDatabase.LoadAssetAtPath<PlayerArmsData>(PaOut);
        if (rigAsset == null || q3Mesh == null || armsData == null) return "리깅 FBX·30만 스킨 메시·1인칭 팔 자료 중 없는 것이 있다";
        var log = new List<string>();
        var plain = new List<Material>(); var coat = new List<Material>();

        // ---- 몸 q0~q3 ----
        var rigSmr = rigAsset.GetComponentInChildren<SkinnedMeshRenderer>();
        var up = rigSmr.transform.rotation;
        var srcHi = PmLoadTex(hiSrcPath); var srcLo = PmLoadTex(loSrcPath);
        int nHi = PmDarkenUnderMask(srcHi, q3Mesh, up), nLo = PmDarkenUnderMask(srcLo, rigSmr.sharedMesh, up);
        log.Add($"마스크 아래 칠함 {nHi}·{nLo}화소");
        for (int q = 0; q < 4; q++)
        {
            var orig = AssetDatabase.LoadAssetAtPath<Material>($"{PmDir}{LpTierDir[q]}/M_player_survivor_02_q{q}.mat");
            if (orig == null) { log.Add($"q{q} 평상 재질 없음"); continue; }
            var tex = PcSaveTex(q == 3 ? srcHi : srcLo, $"{PcDir}/player_survivor_02_q{q}_coat_diff.png", PmTexSize[q], q == 3);
            plain.Add(orig); coat.Add(PcMat(orig, tex, $"{PcDir}/M_player_survivor_02_q{q}_coat.mat"));
        }
        Object.DestroyImmediate(srcHi); Object.DestroyImmediate(srcLo);

        // ---- 1인칭 팔 hi·lo (PaBuild와 같은 자르기·묶기) ----
        var inst = Object.Instantiate(rigAsset);
        try
        {
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = smr.bones; var names = new string[bones.Length];
            for (int i = 0; i < bones.Length; i++) names[i] = bones[i].name;
            System.Func<string, Vector3> B = n => { int i = System.Array.IndexOf(names, n); return i >= 0 ? bones[i].position : Vector3.zero; };
            var sides = new PaSide[2];
            var scratch = ScriptableObject.CreateInstance<PlayerArmsData>();
            for (int s = 0; s < 2; s++)
            {
                var sd = new PaSide { Side = s == 0 ? -1f : 1f, P = s == 0 ? "Left_" : "Right_" };
                sd.Hand = B(sd.P + "Hand");
                var F = (B(sd.P + "MiddleProximal") - sd.Hand).normalized;
                var T = Vector3.ProjectOnPlane(B(sd.P + "IndexProximal") - B(sd.P + "PinkyProximal"), F).normalized;
                sd.R = Quaternion.Inverse(Quaternion.LookRotation(F, T));
                sd.S = PaMcp / Vector3.Dot(B(sd.P + "MiddleProximal") - sd.Hand, F);
                for (int f = 0; f < 5; f++)
                {
                    string fn = sd.P + PaFingers[f];
                    sd.J[f * 4 + 0] = sd.ToWrist(B(fn + "Proximal"));
                    sd.J[f * 4 + 1] = sd.ToWrist(B(fn + "Intermediate"));
                    sd.J[f * 4 + 2] = sd.ToWrist(B(fn + "Distal"));
                    sd.J[f * 4 + 3] = sd.ToWrist(B(fn + "DistalEnd"));
                }
                var arm = s == 0 ? scratch.left : scratch.right; // PaBuild와 같은 순서로 채운다 (PaCut이 읽을 수 있다)
                for (int f = 0; f < 5; f++)
                {
                    arm.rootPos[f] = sd.J[f * 4];
                    for (int k2 = 0; k2 < 3; k2++) arm.lengths[f * 3 + k2] = (sd.J[f * 4 + k2 + 1] - sd.J[f * 4 + k2]).magnitude;
                    arm.rootRest[f] = f == 0 ? PaFrame(HandRigThumbDir(sd.Side), HandRigThumbFlex(sd.Side), sd.Side) : Quaternion.identity;
                }
                sides[s] = sd;
            }
            var hiSrc = PmLoadTex(hiFpPath); var loSrc = PmLoadTex(loFpPath); // 1인칭 팔은 밝게 한 판에서
            for (int tier = 0; tier < 2; tier++)
            {
                var src = tier == 0 ? q3Mesh : smr.sharedMesh;
                string tname = tier == 0 ? "hi" : "lo";
                var meshToWorld = PaMeshToWorld(src, bones, names);
                var cut = new Mesh[2]; var uvLists = new List<Vector2>[2];
                for (int s = 0; s < 2; s++) cut[s] = PaCut(src, meshToWorld, names, sides[s], s == 0 ? scratch.left : scratch.right, out uvLists[s]);
                int atlas = tier == 0 ? 2048 : 1024;
                var srcTex = tier == 0 ? hiSrc : loSrc;
                var packed = PaPack(cut, uvLists, srcTex.width, srcTex.height, atlas, out float k);
                var baked = PaBake(srcTex, packed, atlas, false, k);
                var tex = PaSaveTex(baked, $"{PcDir}/player_fp_arms_{tname}_coat_diff.png", atlas, false, tier == 0);
                var orig = tier == 0 ? armsData.hiMat : armsData.loMat;
                plain.Add(orig); coat.Add(PcMat(orig, tex, $"{PcDir}/M_player_fp_arms_{tname}_coat.mat"));
                for (int s = 0; s < 2; s++) Object.DestroyImmediate(cut[s]);
                log.Add($"팔 {tname} 아틀라스 {atlas} (×{k:0.00})");
            }
            Object.DestroyImmediate(hiSrc); Object.DestroyImmediate(loSrc); Object.DestroyImmediate(scratch);
        }
        finally { Object.DestroyImmediate(inst); }

        // ---- 짝 목록 ----
        var data = AssetDatabase.LoadAssetAtPath<PlayerCoatData>(PcOut);
        if (data == null) { data = ScriptableObject.CreateInstance<PlayerCoatData>(); AssetDatabase.CreateAsset(data, PcOut); }
        data.plain = plain.ToArray(); data.coat = coat.ToArray();
        EditorUtility.SetDirty(data); AssetDatabase.SaveAssetIfDirty(data);
        log.Add($"짝 {plain.Count}개 → {PcOut}");
        return string.Join(" / ", log);
    }

    // PmSaveTex와 같은 크기·설정으로, 다른 이름에 저장 (q3는 HighRes 묶음)
    static Texture2D PcSaveTex(Texture2D src, string path, int size, bool highRes)
    {
        int mip = Mathf.Max(0, Mathf.RoundToInt(Mathf.Log(src.width / (float)size, 2f)));
        int mw = Mathf.Max(1, src.width >> mip), mh = Mathf.Max(1, src.height >> mip);
        var t = new Texture2D(mw, mh, TextureFormat.RGBA32, false); t.SetPixels32(src.GetPixels32(mip)); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        ti.maxTextureSize = size; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.textureCompression = TextureImporterCompression.Compressed;
        ti.alphaSource = TextureImporterAlphaSource.None; ti.mipmapLimitGroupName = highRes ? HighResGroup : "";
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // 평상 재질을 그대로 복사하고 바탕 텍스처만 외투 판으로 (셰이더·색·노멀·키워드 그대로)
    static Material PcMat(Material orig, Texture2D tex, string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(orig); AssetDatabase.CreateAsset(m, path); }
        else { m.shader = orig.shader; m.CopyPropertiesFromMaterial(orig); m.shaderKeywords = orig.shaderKeywords; }
        m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex);
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
        return m;
    }
}
