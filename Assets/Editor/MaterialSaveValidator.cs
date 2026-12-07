using UnityEditor;
using UnityEngine;

// 재질을 저장하기 직전에 URP 재질 검증을 한 번 돌려, 파일이 늘 '검증된 값'으로 저장되게 한다 (2026-12-06 재질 변형 수정, A안).
//
// 왜: 에디터는 재질을 디스크에서 불러온 뒤 처음 그릴 때(씬 뷰·게임 뷰·플레이), 인스펙터에 띄울 때, 셰이더를 지정할 때
// URP ShaderGUI.ValidateMaterial을 돌려 키워드·블렌드·_Color 등을 다시 계산한다. 파일 값이 그 계산과 다르면 그때마다 메모리 사본이
// 바뀌어 '저장 안 됨'이 되고, 에디터를 닫거나 SaveAssets·빌드를 할 때 그 사본이 파일로 써졌다 (간판 발광이 꺼진 원인).
// 저장되는 재질을 미리 검증해 두면, 그 뒤 어떤 경로로 검증이 돌아도 바뀔 값이 없어 '저장 안 됨'이 생기지 않는다.
//
// 발광: _EMISSION이 켜져 있는데 전역 조명 표시(globalIlluminationFlags)가 None·EmissiveIsBlack이면 검증이 키워드를 끈다.
// 저장하는 사람이 켜 둔 발광을 지키도록 그때는 RealtimeEmissive로 바꾼 뒤 검증한다 (실시간 GI·라이트맵을 쓰지 않아 화면은 같다).
public class MaterialSaveValidator : AssetModificationProcessor
{
    static string[] OnWillSaveAssets(string[] paths)
    {
        foreach (var path in paths)
        {
            if (!path.StartsWith("Assets/", System.StringComparison.Ordinal) || !path.EndsWith(".mat", System.StringComparison.OrdinalIgnoreCase)) continue;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null || m.shader == null) continue;
            var so = new SerializedObject(m); // 키워드는 직렬화 값으로 본다 (막 불러온 재질은 IsKeywordEnabled가 어긋날 때가 있다)
            bool emissionOn = false;
            var kw = so.FindProperty("m_ValidKeywords");
            for (int i = 0; kw != null && i < kw.arraySize; i++)
                if (kw.GetArrayElementAtIndex(i).stringValue == "_EMISSION") { emissionOn = true; break; }
            if (emissionOn && m.HasProperty("_EmissionColor") && ((int)m.globalIlluminationFlags & (int)MaterialGlobalIlluminationFlags.AnyEmissive) == 0)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                Debug.Log("[MaterialSaveValidator] " + m.name + ": _EMISSION을 지키려고 전역 조명 표시를 RealtimeEmissive로 바꿔 저장합니다");
            }
            m.shader = m.shader; // 같은 셰이더를 다시 지정하면 Unity가 그 셰이더의 ShaderGUI.ValidateMaterial을 부른다
        }
        return paths;
    }
}
