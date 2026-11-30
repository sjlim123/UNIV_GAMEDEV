using UnityEngine;
using UnityEngine.SceneManagement;

// 도시 폭탄 구덩이(Crater)의 흙 둔덕 고리(Mound). 맵 생성기(KBowlMesh)가 11-29 전에 만든 메시는 삼각형이 아래를 보게 감겨 있어서
// 위에서는 그려지지 않고(뒷면이라 잘린다), 위에서 떨어진 돌·먼지·플레이어가 그대로 뚫고 지나갔다 (아래 아스팔트에 맞음).
// 내비메시는 둔덕 높이로 구워져 좀비는 보이지 않는 둔덕 위를 걸었다.
// → 씬이 열리면 아래를 보는 둔덕 메시를 뒤집은 복사본으로 바꾼다 (충돌체, 그리고 그림 — 정적 배칭으로 합쳐졌으면 따로 그린다). 생성기도 고쳤으므로 다시 만든 맵에서는 아무것도 하지 않는다
public static class CraterMound
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (scene, mode) => Fix(scene);
        Fix(SceneManager.GetActiveScene());
    }

    static void Fix(Scene scene)
    {
        if (!scene.IsValid()) return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc.name != "Mound" || mc.transform.parent == null || mc.transform.parent.name != "Crater") continue;
                var mesh = mc.sharedMesh;
                if (mesh == null || !mesh.isReadable || !FacesDown(mesh)) continue;
                var flipped = Object.Instantiate(mesh);
                flipped.name = mesh.name + "_up";
                var tris = flipped.triangles;
                for (int i = 0; i < tris.Length; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
                flipped.triangles = tris;
                mc.sharedMesh = flipped;
                var mf = mc.GetComponent<MeshFilter>();
                var mr = mc.GetComponent<MeshRenderer>();
                if (mf != null && mf.sharedMesh == mesh) mf.sharedMesh = flipped;
                else if (mr != null)
                {
                    // 정적 배칭(BatchingStatic)으로 이미 합쳐진 그림은 고칠 수 없다 → 그 그림을 끄고 뒤집은 메시로 따로 그린다
                    mr.enabled = false;
                    var view = new GameObject("MoundView");
                    view.transform.SetParent(mc.transform, false);
                    view.AddComponent<MeshFilter>().sharedMesh = flipped;
                    var vr = view.AddComponent<MeshRenderer>();
                    vr.sharedMaterials = mr.sharedMaterials;
                    vr.shadowCastingMode = mr.shadowCastingMode;
                    vr.receiveShadows = mr.receiveShadows;
                    vr.lightProbeUsage = mr.lightProbeUsage;
                }
            }
    }

    // 삼각형이 감긴 방향(앞면)이 꼭짓점 법선(위)과 반대인가
    static bool FacesDown(Mesh mesh)
    {
        var v = mesh.vertices;
        var n = mesh.normals;
        var t = mesh.triangles;
        if (n == null || n.Length != v.Length || t.Length < 3) return false;
        int down = 0, up = 0;
        for (int i = 0; i < t.Length; i += 3)
        {
            var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            if (Vector3.Dot(face, n[t[i]]) < 0f) down++; else up++;
        }
        return down > up;
    }
}
