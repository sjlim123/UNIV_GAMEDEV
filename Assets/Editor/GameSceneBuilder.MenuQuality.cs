using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// 메인 화면 품질 올리기 (맵 리팩토링 23라운드, 2026-12-04, 계획 Docs/메인화면_품질/계획_2026-12-04.md, 범위 "A 후 B"의 A).
// 뼈대: 단계 스위치(MenuStage), 안전한 '메인 메뉴 씬만 생성', 메뉴 전용 에셋 준비 메뉴, 함께 쓰는 도우미, 요약 줄.
// 단계별 내용은 네 파일에 있다: .MenuQualityLight(1·6단계) / .MenuQualityGround(2) / .MenuQualityStreet(3·4) / .MenuQualityTunnel(5).
// 방식: 예전 메뉴 생성 코드(BuildMenuScene·BuildMenuTunnel)는 그대로 끝까지 돈다. 그 뒤 MqApplyStages가 단계마다 예전 물체를 지우고 새 것을 놓는다.
//  - 예전 코드가 난수(seed 5)를 예전과 똑같이 다 뽑은 뒤라, 무엇을 바꿔도 차·잔해·가로등·나무의 자리가 그대로다 (따로 KBurnDraws를 맞출 일이 없다)
//  - 단계 함수가 도는 동안 전역 난수(rng)는 단계마다 정해 둔 씨앗의 새 난수로 바꿔 둔다: CsKoreaBuilding의 Pick처럼 전역 난수를 뽑는 함께 쓰는 도우미를 불러도 된다
//  - BuildMenuTunnel·Arch·터널 치수·ShelterEntrance/Drip 이름은 건드리지 않는다 (컷씬·도시 북쪽 터널·벙커가 함께 쓴다)
// MenuStage = 0이면 MqApplyStages와 MqMenuProfile은 아무것도 하지 않아 예전과 같은 씬이 나온다.
// 씬 생성은 에셋 파일을 만들지 않는다: 메뉴 전용 재질·그림·보정 파일은 준비 메뉴가 미리 만들고, 생성 때는 불러 쓰기만 한다 (없으면 예전 재질로 대신하거나 그 부분을 건너뛴다)
public static partial class GameSceneBuilder
{
    // 0 = 예전 모습 그대로, 1 = 조명·보정 + 전등갓, 2 = + 바닥, 3 = + 거리 소품(Tripo), 4 = + 건물, 5 = + 터널, 6 = + 좀비 a·b·빛줄기·낮은 안개·웅덩이 빗방울.
    // 전후 사진을 단계별로 뽑을 때 바꾼다 (스크립트를 다시 읽으면 6으로 돌아온다). N단계는 그 아래 단계를 모두 포함한다
    public static int MenuStage = 6;

    static bool kTripoMenu; // 메뉴 단계 함수가 도는 동안만 참 (kTripoCity는 쓰지 않는다: 도시 전용 패스까지 켠다)
    static bool kMenuSafe;  // '메인 메뉴 씬만 생성 (안전)'이 도는 동안만 참

    const string MqTexDir = "Assets/Generated/Menu";                          // 메뉴 전용 그림 (준비 메뉴가 만든다)
    const string MqProfilePath = SettingsDir + "/MenuQualityProfile.asset";   // 메뉴 전용 보정 파일 (준비 메뉴가 만든다. 함께 쓰는 MenuProfile.asset은 건드리지 않는다)
    const string MqOldProfilePath = SettingsDir + "/MenuProfile.asset";
    const string MqTexVersion = "menu-r5-1";                                  // 그림 코드를 고치면 올린다 (.meta의 userData와 견준다). 그림마다 따로 줄 수도 있다 (MqTex의 ver)
    const string MqGuardDir = "Library/MenuGuard";
    const int MqTriBudget = 60000;                                            // 새 메시 삼각형 한도 (Tripo 모델 제외)
    // 카메라 (Menu.cs:88-91, 바꾸지 않는다). 게임을 켜면 시야각이 55 → 70(설정 기본값)으로 바뀐다 (GameSettings.cs:392): 70으로 보고 짠다
    static readonly Vector3 MqCamPos = new Vector3(-1.3f, 1.4f, -4.9f);
    static readonly Vector3 MqCamEuler = new Vector3(2f, -5f, 0f);
    const float MqDesignFov = 70f;

    static bool MqOn(int stage) => MenuStage >= stage;

    // 단계 함수가 받는 것. 좌표: root(MenuBackdrop)·tunnel(ShelterEntrance)은 원점, street는 (0,0,6) — 거리 좌표 z = 월드 z - 6
    class MqCtx
    {
        public Transform root, street, tunnel;
        public Camera cam;
        public Light moon;
        public ReflectionProbe probe;
        public Volume volume;
        public bool profileLoaded;                 // 메뉴 전용 보정 파일을 쓰고 있다 (거짓이면 예전 MenuProfile)
        public readonly List<CharacterFigure> zombies = new List<CharacterFigure>(); // 예전 코드가 놓은 순서대로: [0] = (1.8,0,16), [1] = (-2.4,0,30)
    }

    // 함께 쓰는 방공호 1·2라운드 재질 (읽기만). 열쇠, 파일 이름, 파일이 없을 때 대신 읽는 M 열쇠 (null = 대신할 것 없음: 그 판은 만들지 않는다)
    static readonly string[] kMqMatsShared =
    {
        "sTunnel", "M_CrackedWall_ShelterTunnel", "dirty",
        "sFloor", "M_ConcreteFloor_Shelter", "wetConcrete",
        "sCeil", "M_DirtyConcrete_Shelter", "dirty",
        "sBase", "M_ConcreteWall_ShelterBase", "wall",
        "sStain", "M_ShelterStain", null,
        "sOil", "M_ShelterOil", null,
        "sStencil", "M_ShelterStencil", null,
        "pkPaint", "M_RustyMetal_ShelterPipe", "metal",
        "pkSteel", "M_RustyMetal_ShelterHanger", "metal",
        "pkConduit", "M_Steel_ShelterConduit", "tire",
        "pkValve", "M_PaintRed_ShelterValve", "paintRed",
    };

    static readonly List<string> kMqNotes = new List<string>();            // 단계 함수가 요약 줄에 붙일 말 (MqNote)
    static readonly List<Mesh> kMqMeshes = new List<Mesh>();               // MqMesh가 만든 메시 (끝에 한 번 검사한다)
    static readonly HashSet<string> kMqLoaded = new HashSet<string>();     // 이번 생성에서 파일로 불러온 열쇠 (대신 읽은 예전 재질은 들지 않는다)
    static readonly Dictionary<string, Material> kMqPrev = new Dictionary<string, Material>(); // MqMaterialsBegin 전에 M에 있던 값 (null = 없던 열쇠)

    static void MqNote(string s) { if (!string.IsNullOrEmpty(s)) kMqNotes.Add(s); }

    // ================= 생성 때 부르는 세 고리 (GameSceneBuilder.Menu.cs) =================

    // Menu.cs의 AddVolume 줄: 단계 1 이상이고 메뉴 전용 보정 파일이 있으면 그것을, 아니면 null (부르는 쪽이 예전 MakeProfile을 부른다)
    static VolumeProfile MqMenuProfile()
    {
        if (!MqOn(1)) return null;
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MqProfilePath);
        if (p == null) Debug.LogWarning("[GameSceneBuilder] MainMenu 품질: 메뉴 전용 보정 파일이 없어 예전 MenuProfile로 짓는다 (메뉴 '메인 메뉴 품질 에셋 만들기'를 먼저): " + MqProfilePath);
        return p;
    }

    // Menu.cs의 저장 줄: 안전한 메뉴에서는 메뉴 결과물(메시 묶음, 예전 보정 파일을 새로 만들었으면 그것)만 저장하고 참을 돌려준다.
    // 그 밖의 경로(게임 씬 전체 생성)는 거짓: 부르는 쪽이 예전처럼 전체 저장한다
    static bool MqSaveMenuAssets()
    {
        if (!kMenuSafe) return false;
        EditorUtility.SetDirty(meshContainer);
        AssetDatabase.SaveAssetIfDirty(meshContainer);
        // 예전 MakeProfile이 이번에 지우고 새로 만든 MenuProfile: 씬의 볼륨이 그것을 쓰고 있을 때만 본체와 효과를 모두 저장한다
        var vol = Object.FindAnyObjectByType<Volume>();
        var prof = vol != null ? vol.sharedProfile : null;
        if (prof != null && AssetDatabase.GetAssetPath(prof) == MqOldProfilePath)
        {
            EditorUtility.SetDirty(prof);
            foreach (var c in prof.components) if (c != null) EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssetIfDirty(prof);
        }
        foreach (var m in kWritten)
            if (m != null && EditorUtility.IsPersistent(m)) AssetDatabase.SaveAssetIfDirty(m);
        string file = KGuardRoot + "/" + GenDir + "/MenuMeshes.asset";
        long bytes = File.Exists(file) ? new FileInfo(file).Length : 0;
        if (bytes < 16 * 1024) Debug.LogError($"[GameSceneBuilder] MainMenu: 메시 묶음이 디스크에 저장되지 않은 것 같습니다 ({bytes}바이트)");
        return true;
    }

    // Menu.cs에서 UnbatchInteractables 바로 앞: 예전 코드가 씬을 다 지은 뒤 단계별로 바꾼다
    static void MqApplyStages(Transform root, Transform street, Camera cam, Light moon, ReflectionProbe probe)
    {
        const string tag = "[GameSceneBuilder] MainMenu 품질: ";
        kMqNotes.Clear();
        if (MenuStage <= 0)
        {
            Debug.Log(tag + "단계 0 (예전 모습 그대로)");
            return;
        }
        var c = new MqCtx { root = root, street = street, cam = cam, moon = moon, probe = probe, tunnel = root != null ? root.Find("ShelterEntrance") : null };
        c.volume = Object.FindAnyObjectByType<Volume>();
        c.profileLoaded = c.volume != null && c.volume.sharedProfile != null && AssetDatabase.GetAssetPath(c.volume.sharedProfile) == MqProfilePath;
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == "MenuZombie" && go.GetComponent<CharacterFigure>() != null) c.zombies.Add(go.GetComponent<CharacterFigure>());

        int lights0 = MqLightCount(out int shadows0), cols0 = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        var rngWas = rng;
        bool tripoWas = kTripoMenu;
        var done = new List<string>();
        string lost = "";
        try
        {
            lost = MqMaterialsBegin();
            kTripoMenu = true;
            // 배관·껍데기 도우미의 세는 값은 방공호·102동 생성과 함께 쓴다: 메시 이름이 실행마다 같게 비우고 시작한다
            kMqMeshes.Clear();
            kShellMeshes.Clear();
            kPkMeshes.Clear();
            kPkParts = kPkHangers = kPkJoints = kPkPlates = kPkClips = kPkBoxes = kPkValves = 0;
            MqRun(1, "조명·보정", done, () => MqStage1Light(c));
            MqRun(2, "바닥", done, () => MqStage2Ground(c));
            MqRun(3, "거리 소품", done, () => MqStage3Props(c));
            MqRun(4, "건물", done, () => MqStage4Buildings(c));
            MqRun(5, "터널", done, () => MqStage5Tunnel(c));
            MqRun(6, "좀비·빛줄기·안개·빗방울", done, () => MqStage6Fx(c));
        }
        finally
        {
            kTripoMenu = tripoWas;
            rng = rngWas;
            MqMaterialsEnd();
            KReleaseFonts();
        }

        // ---- 점검과 요약 ----
        int lights1 = MqLightCount(out int shadows1), cols1 = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        if (lights1 > lights0 || shadows1 > shadows0)
            Debug.LogError(tag + $"빛이 늘었다 (빛 {lights0} → {lights1}, 그림자 드리우는 빛 {shadows0} → {shadows1}). 메뉴 창이 열리면 씬을 두 번 그린다: 예전 수를 넘기지 않는다");
        if (cols1 > cols0) Debug.LogWarning(tag + $"콜라이더가 늘었다 ({cols0} → {cols1}). 메뉴에는 새 콜라이더가 필요 없다 (MqStripColliders)");
        int total = 0, fake = 0;
        var per = new List<string>();
        var fakeNames = new List<string>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Mq_", System.StringComparison.Ordinal)) continue;
            int n = MqTris(t, ref fake, fakeNames);
            total += n;
            per.Add(t.name.Substring(3) + " " + n);
        }
        if (total > MqTriBudget) Debug.LogError(tag + $"새 메시 삼각형 {total}개가 한도 {MqTriBudget}개를 넘었다 ({string.Join(", ", per)})");
        // 키트(CombineInto)가 상자 하나만 합친 메시도 여기 걸린다 (도시·컷씬과 같은 부품이다): 이름을 보고 가린다
        if (fake > 0) Debug.LogWarning(tag + $"정점이 꼭 24개인데 상자 메시가 아닌 것 {fake}개 (축에 나란하면 FixCoplanarFaces가 상자로 보고 2 mm 줄일 수 있다. 새로 짠 메시면 정점을 하나 더한다 — MqMesh·PkBuf는 스스로 더한다): " + string.Join(", ", fakeNames));
        int badMq = MqCheckMeshes(kMqMeshes), badShell = ShellCheckMeshes(out int shellTris), badPk = PkCheckMeshes(out int pkTris);
        if (badMq + badShell + badPk > 0) Debug.LogError(tag + $"넓이 없는 삼각형·길이 없는 법선 {badMq + badShell + badPk}곳 (Mq {badMq}, 껍데기 {badShell}, 배관 {badPk})");
        int dropped = 0;
        try { dropped = KDropUnusedMeshes(); } // 지운 예전 물체의 메시를 묶음에서 뺀다 (이 뒤로는 메시를 만들지 않는다)
        catch (System.Exception e) { Debug.LogWarning(tag + "쓰지 않는 메시를 빼지 못함 — " + e.Message); }
        Debug.Log(tag + $"단계 {MenuStage} | {string.Join(" · ", done)} | 새 메시 삼각형 {total}/{MqTriBudget} ({string.Join(", ", per)}; 그 가운데 껍데기 도우미 {shellTris}, 배관 도우미 {pkTris}) | 빛 {lights0} → {lights1} (그림자 {shadows0} → {shadows1}) | 콜라이더 {cols0} → {cols1}"
            + $" | 묶음에서 뺀 메시 {dropped} | 보정 파일 {(c.profileLoaded ? "메뉴 전용" : "예전 MenuProfile")}"
            + (lost.Length > 0 ? " | 없는 재질(예전 것으로 대신하거나 건너뜀): " + lost : "")
            + (kMqNotes.Count > 0 ? " | " + string.Join(" | ", kMqNotes) : ""));
    }

    // 단계 하나: 꺼져 있으면 건너뛴다. 단계마다 정해 둔 씨앗의 난수로 전역 난수를 바꿔 둔다.
    // 도중에 멈추면: '게임 씬 전체 생성'에서는 알리고 다음 단계로 간다. 안전 메뉴에서는 다시 던진다 — 2·5단계는 예전 물체를 지운 뒤에 새 것을 지어서
    // 그대로 저장하면 인도·터널이 빈 씬이 디스크에 남는다. BuildMenuOnlySafe가 씬을 버리고 메뉴 결과물을 생성 전으로 되돌린다 (난수·kTripoMenu·M은 MqApplyStages의 finally가 되돌린다)
    static void MqRun(int stage, string what, List<string> done, System.Action body)
    {
        if (!MqOn(stage)) return;
        rng = new System.Random(52300 + stage);
        try
        {
            body();
            done.Add(stage + " " + what);
        }
        catch (System.Exception e)
        {
            done.Add(stage + " " + what + " 멈춤");
            if (kMenuSafe)
            {
                Debug.LogError($"[GameSceneBuilder] MainMenu 품질: {stage}단계({what})를 만들다 멈춤 — 씬을 저장하지 않고 생성 전으로 되돌린다");
                throw;
            }
            Debug.LogError($"[GameSceneBuilder] MainMenu 품질: {stage}단계({what})를 만들다 멈춤 — 그 단계는 만든 데까지만 남는다: " + e);
        }
    }

    // ================= 함께 쓰는 도우미 =================

    // 단계가 새로 만드는 물체를 담는 묶음 "Mq_이름" (부모 기준 자리 0). 요약 줄이 이 묶음 아래의 삼각형을 센다 (Tripo 모델 제외)
    static Transform MqGroup(Transform parent, string name)
    {
        var t = parent.Find("Mq_" + name);
        return t != null ? t : Group("Mq_" + name, parent, Vector3.zero);
    }

    // under 아래(자신 제외)에서 이름이 꼭 같은 물체를 모두 찾는다
    static List<Transform> MqFindAll(Transform under, string name)
    {
        var list = new List<Transform>();
        if (under == null) return list;
        foreach (var t in under.GetComponentsInChildren<Transform>(true))
            if (t != under && t.name == name) list.Add(t);
        return list;
    }

    // under 아래에서 그 이름들의 물체를 통째로 지운다 (자식도 함께). 지운 수를 돌려준다. 빛·입자·이름이 정해진 물체(Drip 등)의 이름은 넣지 않는다
    static int MqRemove(Transform under, params string[] names)
    {
        int n = 0;
        foreach (string name in names)
            foreach (var t in MqFindAll(under, name))
            {
                if (t == null) continue; // 이미 부모와 함께 지워졌다
                Object.DestroyImmediate(t.gameObject);
                n++;
            }
        return n;
    }

    // under 아래 그 이름들의 겉모습만 뗀다 (MeshRenderer·MeshFilter를 지운다. 물체·콜라이더·빛은 남는다). 뗀 수를 돌려준다
    static int MqStripLook(Transform under, params string[] names)
    {
        int n = 0;
        foreach (string name in names)
            foreach (var t in MqFindAll(under, name))
            {
                var r = t.GetComponent<MeshRenderer>();
                var f = t.GetComponent<MeshFilter>();
                if (r != null) { Object.DestroyImmediate(r); n++; }
                if (f != null) Object.DestroyImmediate(f);
            }
        return n;
    }

    // t 아래(자신 포함)의 콜라이더를 모두 지운다 (새로 만든 물체에만 쓴다)
    static int MqStripColliders(Transform t)
    {
        int n = 0;
        foreach (var col in t.GetComponentsInChildren<Collider>(true)) { Object.DestroyImmediate(col); n++; }
        return n;
    }

    // t 아래(자신 포함)의 빛과 간판 스파크를 지운다 (상가 간판의 SignLight 등: 빛 수를 늘리지 않는다). 지운 빛의 수
    static int MqStripLights(Transform t)
    {
        int n = 0;
        foreach (var sf in t.GetComponentsInChildren<SignFlicker>(true)) Object.DestroyImmediate(sf);
        foreach (var l in t.GetComponentsInChildren<Light>(true))
        {
            Object.DestroyImmediate(l.gameObject);
            n++;
        }
        return n;
    }

    static int MqLightCount(out int shadowCasters)
    {
        shadowCasters = 0;
        var all = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var l in all) if (l.shadows != LightShadows.None) shadowCasters++;
        return all.Length;
    }

    // Tripo 모델(받침 "Tripo_…" 아래, 또는 LOD 묶음 아래)인가. stop 위로는 보지 않는다
    static bool MqIsTripo(Transform t, Transform stop)
    {
        for (var p = t; p != null && p != stop; p = p.parent)
            if (p.name.StartsWith("Tripo_", System.StringComparison.Ordinal) || p.GetComponent<LODGroup>() != null) return true;
        return false;
    }

    // t 아래 메시의 삼각형 수 (Tripo 모델 제외). 정점이 꼭 24개인데 상자(BoxMesh "box_…", 내장 Cube)가 아닌 메시는 fake에 센다
    static int MqTris(Transform t, ref int fake, List<string> fakeNames = null)
    {
        int n = 0;
        foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
        {
            var m = mf.sharedMesh;
            if (m == null || MqIsTripo(mf.transform, t)) continue;
            for (int s = 0; s < m.subMeshCount; s++) n += (int)(m.GetIndexCount(s) / 3);
            // 상자: BoxMesh "box_…", KSlabMesh "slab_…"(윗면 UV만 다른 상자), 내장 Cube. 그 밖의 24정점 메시는 FixCoplanarFaces가 상자로 잘못 볼 수 있다
            if (m.vertexCount != 24 || m.name == "Cube" || m.name.StartsWith("box_", System.StringComparison.Ordinal) || m.name.StartsWith("slab_", System.StringComparison.Ordinal)) continue;
            fake++;
            if (fakeNames != null && fakeNames.Count < 8) fakeNames.Add(mf.name + "(" + m.name + ")");
        }
        return n;
    }

    // 새 메시 하나를 이 씬의 메시 묶음(MenuMeshes.asset)에 넣는다. 정점이 꼭 24개면 쓰지 않는 정점 하나를 더한다 (FixCoplanarFaces가 24개짜리를 상자로 본다).
    // 탄젠트·경계는 여기서 계산한다. key는 묶음 안에서 겹치지 않게 (같은 key면 먼저 만든 메시를 돌려준다)
    static Mesh MqMesh(string key, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
    {
        key = "mq_" + key;
        if (meshCache != null && meshCache.TryGetValue(key, out var cached) && cached != null) return cached;
        if (v.Count == 24)
        {
            v = new List<Vector3>(v) { v[0] };
            n = new List<Vector3>(n) { n[0] };
            uv = new List<Vector2>(uv) { uv[0] };
        }
        var m = new Mesh { name = key };
        if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetTriangles(tris, 0);
        m.RecalculateTangents();
        m.RecalculateBounds();
        if (meshContainer != null) AssetDatabase.AddObjectToAsset(m, meshContainer);
        if (meshCache != null) meshCache[key] = m;
        kMqMeshes.Add(m);
        return m;
    }

    // 메시를 든 물체 하나 (콜라이더 없음, 정적 표시). 자리·방향은 부모 기준
    static GameObject MqObject(string name, Transform parent, Vector3 pos, Quaternion rot, Mesh mesh, Material mat, bool castShadows = false, bool receiveShadows = true)
    {
        var go = ShellObject(name, parent, pos, rot, mesh, mat, castShadows);
        go.GetComponent<MeshRenderer>().receiveShadows = receiveShadows;
        return go;
    }

    static int MqCheckMeshes(List<Mesh> meshes)
    {
        int bad = 0;
        foreach (var m in meshes)
        {
            if (m == null) continue;
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            for (int i = 0; i < n.Length; i++) if (n[i].sqrMagnitude < 0.5f) bad++;
            for (int i = 0; i + 2 < t.Length; i += 3)
                if (Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).sqrMagnitude < 1e-16f) bad++;
        }
        return bad;
    }

    // M에서 재질을 읽는다. 없으면 fallback 열쇠들을 차례로, 다 없으면 null (M["aptWall"]처럼 메뉴에 없을 수 있는 열쇠를 직접 읽지 않는다)
    static Material MqMat(string key, params string[] fallback)
    {
        if (M.TryGetValue(key, out var m) && m != null) return m;
        foreach (string f in fallback)
            if (f != null && M.TryGetValue(f, out m) && m != null) return m;
        return null;
    }

    // 이 열쇠가 이번 생성에서 메뉴 전용·방공호 재질 파일로 불러와졌는가 (대신 읽은 예전 재질이면 거짓)
    static bool MqHas(string key) => kMqLoaded.Contains(key);

    // 예전 코드가 지은 건물 하나 (Menu.cs:48-58의 값 그대로, 거리 좌표). group = 예전 "Building" 묶음 (자리 (0,0.15,0))
    struct MqBld
    {
        public Transform group;
        public float side, x0, z0, w, d, h; // side: 서쪽 -1 · 동쪽 +1. 길 쪽 면은 x = ±13
        public Material mat;                // 예전 덩어리의 재질 (wall·brick·cracked 가운데 하나)
    }

    // 예전 건물 14채를 지은 순서대로 (서쪽 7, 동쪽 7). 덩어리 상자 "Mass"의 자리와 크기에서 되읽는다
    static List<MqBld> MqOldBuildings(Transform street)
    {
        var list = new List<MqBld>();
        if (street == null) return list;
        for (int i = 0; i < street.childCount; i++)
        {
            var g = street.GetChild(i);
            if (g.name != "Building") continue;
            var mass = g.Find("Mass");
            var mf = mass != null ? mass.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) continue;
            var p = mass.localPosition;
            var size = mf.sharedMesh.bounds.size;
            float side = p.x < 0f ? -1f : 1f;
            float w = side < 0f ? (-13f - p.x) * 2f : (p.x - 13f) * 2f; // 길 쪽 면이 꼭 ±13이다
            var r = mass.GetComponent<MeshRenderer>();
            list.Add(new MqBld { group = g, side = side, w = w, h = p.y * 2f, d = size.z, x0 = side < 0f ? -13f - w : 13f, z0 = p.z - size.z / 2f, mat = r != null ? r.sharedMaterial : null });
        }
        return list;
    }

    // Tripo 모델을 쓸 수 있는가: 품질별 판 넷(프리팹 + 메시)과 재질 넷(M_TR_{id}_q0~3)이 모두 있어야 한다 (없는 재질을 씬 생성이 새로 만들지 않게).
    // 없는 것이 있으면 요약 줄에 적고 거짓 — 그 소품은 예전 모습 그대로 둔다
    static bool MqTripoReady(params string[] ids)
    {
        var missing = new List<string>();
        foreach (string id in ids)
        {
            if (!TripoSpecs.TryGetValue(id, out var spec)) { missing.Add(id + "(TripoSpecs)"); continue; }
            string src = spec.src ?? id;
            for (int q = 0; q < 4; q++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{TripoModelDir}/{src}/{LpTierDir[q]}/{src}_q{q}.prefab");
                var mf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) { missing.Add($"{src}_q{q}.prefab"); break; }
                if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/M_TR_{id}_q{q}.mat") != typeof(Material)) { missing.Add($"M_TR_{id}_q{q}.mat"); break; }
            }
        }
        if (missing.Count > 0) MqNote("Tripo 모델이 없어 예전 모습 그대로: " + string.Join(", ", missing));
        return missing.Count == 0;
    }

    // ---------- 재질: 생성 때는 불러 쓰기만 ----------

    static IEnumerable<string[]> MqMatTables()
    {
        yield return kMqMatsShared;
        yield return kMqMatsLight;
        yield return kMqMatsGround;
        yield return kMqMatsStreet;
        yield return kMqMatsTunnel;
    }

    // 재질 파일을 불러 M에 잠깐 넣는다 (만들거나 고치지 않는다). 없는 파일은 대신할 열쇠의 재질을 넣거나 열쇠를 뺀다. 없는 파일 이름들을 돌려준다
    static string MqMaterialsBegin()
    {
        kMqLoaded.Clear();
        kMqPrev.Clear();
        var lost = new List<string>();
        foreach (var table in MqMatTables())
            for (int i = 0; i + 2 < table.Length; i += 3)
            {
                string key = table[i], file = table[i + 1], fallback = table[i + 2];
                if (!kMqPrev.ContainsKey(key)) kMqPrev[key] = M.TryGetValue(key, out var was) ? was : null;
                var m = file != null ? AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{file}.mat") : null;
                if (m != null)
                {
                    // 불러 쓰기만 하는 생성(안전한 메뉴)에서는 URP 검증이 남긴 '저장 안 됨' 표시를 지운다 (파일은 그대로)
                    if (kKeepMaterials)
                    {
                        try { KSyncKept(m); }
                        catch (System.Exception e) { Debug.LogWarning("[GameSceneBuilder] MainMenu 품질: 재질 표시를 맞추지 못함 " + file + " — " + e.Message); }
                    }
                    M[key] = m;
                    kMqLoaded.Add(key);
                    continue;
                }
                if (file != null) lost.Add(file);
                if (fallback != null && M.TryGetValue(fallback, out var old) && old != null) M[key] = old;
                else M.Remove(key);
            }
        return string.Join(", ", lost);
    }

    // 넣었던 열쇠를 생성 전 모습으로 되돌린다 (다른 생성기가 M의 열쇠를 보고 갈라진다)
    static void MqMaterialsEnd()
    {
        foreach (var kv in kMqPrev)
        {
            if (kv.Value != null) M[kv.Key] = kv.Value;
            else M.Remove(kv.Key);
        }
        kMqPrev.Clear();
    }

    // ================= 메뉴: 메뉴 전용 에셋 만들기 (씬 생성 전에 한 번. 에셋 코드를 고친 뒤에도 다시) =================

    [MenuItem("Tools/핵폭발 생존/메인 메뉴 품질 에셋 만들기 (그림·재질·보정)")]
    public static void MqBuildAssets()
    {
        const string tag = "[GameSceneBuilder] 메인 메뉴 품질 에셋: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(tag + "플레이 중에는 하지 않는다"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(tag + "컴파일·들여오기가 끝난 뒤에 다시 실행하세요"); return; }

        int fresh = 0;
        foreach (var table in new[] { kMqMatsLight, kMqMatsGround, kMqMatsStreet, kMqMatsTunnel })
            for (int i = 0; i + 2 < table.Length; i += 3)
                if (table[i + 1] != null && AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/{table[i + 1]}.mat") == null) fresh++;
        // 새 재질 파일이 생기면 URP가 다음 틱에 프로젝트 전체를 저장한다: 메모리에서 틀어진 다른 재질이 함께 저장되지 않게 먼저 정리한다 (보스 방 준비 메뉴와 같다)
        if (fresh > 0)
        {
            var dirtyOthers = KDirtyNonMaterialAssets();
            if (dirtyOthers.Count > 0) Debug.LogWarning(tag + $"저장되지 않은 다른 에셋·설정 {dirtyOthers.Count}개가 함께 저장될 수 있다: " + string.Join(", ", dirtyOthers.GetRange(0, Mathf.Min(10, dirtyOthers.Count))));
            Debug.Log(tag + "재질 전 정리: " + KPrecleanMaterials("menu_assets"));
        }

        bool keepWas = kKeepMaterials;
        var made = new List<Material>();
        var parts = new List<string>();
        kKeepMaterials = false; // 메뉴 전용 재질에는 값을 다시 쓴다 (함께 쓰는 재질 이름으로는 아무것도 부르지 않는다)
        try
        {
            MqPrepPart(tag, "조명", parts, () => MqPrepLight(made));
            MqPrepPart(tag, "바닥", parts, () => MqPrepGround(made));
            MqPrepPart(tag, "거리", parts, () => MqPrepStreet(made));
            MqPrepPart(tag, "터널", parts, () => MqPrepTunnel(made));
            foreach (var m in made)
            {
                if (m == null) continue;
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m); // 이 파일만 저장한다 (SaveAssets는 부르지 않는다)
            }
        }
        finally
        {
            kKeepMaterials = keepWas;
            // 이 메뉴가 만든 재질을 '이번에 만든 재질' 목록에 남기지 않는다: 남으면 다음 '씬만 생성'이 그 재질을 불러 쓰기에서 빼고 다시 쓴다
            foreach (var m in made) { kCreated.Remove(m); kWritten.Remove(m); }
            KReleaseFonts();
        }
        if (fresh > 0) Debug.LogWarning(tag + $"재질 파일 {fresh}개를 새로 만들었다. URP가 다음 에디터 틱에 프로젝트 전체를 저장한다 (저장하지 않은 다른 에셋도 함께 저장된다)");
        Debug.Log(tag + $"{string.Join(" · ", parts)} | 재질 {made.Count}개 (새 파일 {fresh}개), 보정 파일 {(AssetDatabase.LoadAssetAtPath<VolumeProfile>(MqProfilePath) != null ? "있음" : "없음")}. 이어서 '메인 메뉴 씬만 생성 (안전)'");
    }

    static void MqPrepPart(string tag, string what, List<string> parts, System.Action body)
    {
        try
        {
            body();
            parts.Add(what + " 됨");
        }
        catch (System.Exception e)
        {
            parts.Add(what + " 멈춤");
            Debug.LogError(tag + what + " 에셋을 만들다 멈춤: " + e);
        }
    }

    // 그림 한 장 (Assets/Generated/Menu/{name}.png): 표시가 같고 파일이 있으면 그대로 불러 쓰고, 아니면 paint로 그려 저장한다 (방공호 ShellTex와 같은 방식, 폴더만 다르다).
    // 준비 메뉴에서만 부른다. keepSharp: 설정의 텍스처 품질(밉 건너뜀)을 타지 않는다 (작은 글자 그림만). 디테일 맵은 srgb: false
    static Texture2D MqTex(string name, int w, int h, bool normal, int maxSize, System.Func<Color32[]> paint, bool alpha = false, bool repeat = true, bool srgb = true, bool keepSharp = false, string ver = null)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Generated")) AssetDatabase.CreateFolder("Assets", "Generated");
        if (!AssetDatabase.IsValidFolder(MqTexDir)) AssetDatabase.CreateFolder("Assets/Generated", "Menu");
        string path = $"{MqTexDir}/{name}.png";
        string stamp = (ver ?? MqTexVersion) + ":" + w + "x" + h;
        var old = AssetImporter.GetAtPath(path) as TextureImporter;
        if (old != null && old.userData == stamp && File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var px = paint();
        if (px == null || px.Length != w * h)
        {
            Debug.LogWarning("[GameSceneBuilder] 메인 메뉴 품질 그림을 그리지 못함: " + name);
            return null;
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        var png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        if (KWriteIfChanged(path, png) || old == null) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        if (AssetImporter.GetAtPath(path) is TextureImporter imp)
        {
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = srgb && !normal;
            imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.alphaIsTransparency = alpha;
            imp.mipmapEnabled = true;
            imp.ignoreMipmapLimit = keepSharp;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 6;
            imp.maxTextureSize = maxSize;
            imp.mipmapLimitGroupName = maxSize > 1024 ? HighResGroup : ""; // 2048은 '매우 높음'에서만
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.userData = stamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // 메뉴 전용 보정 파일을 연다: 있으면 효과를 모두 비우고(파일의 GUID는 그대로라 씬의 연결이 살아 있다), 없으면 새로 만든다. 준비 메뉴에서만 부른다
    static VolumeProfile MqProfileBegin()
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MqProfilePath);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, MqProfilePath);
            return p;
        }
        foreach (var c in new List<VolumeComponent>(p.components))
        {
            if (c == null) continue;
            AssetDatabase.RemoveObjectFromAsset(c);
            Object.DestroyImmediate(c, true);
        }
        p.components.Clear();
        return p;
    }

    static T MqProfileAdd<T>(VolumeProfile p) where T : VolumeComponent
    {
        var c = p.Add<T>(true);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    // 본체와 효과를 모두 저장한다 (이 파일만)
    static void MqProfileEnd(VolumeProfile p)
    {
        EditorUtility.SetDirty(p);
        foreach (var c in p.components) if (c != null) EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssetIfDirty(p);
    }

    // ================= 메뉴: 메인 메뉴 씬만 생성 (안전) =================
    // 재질은 불러 쓰기만 하고(kKeepMaterials), 전체 저장(AssetDatabase.SaveAssets) 대신 메뉴 결과물만 저장하며, 생성 전·뒤에 재질의 '저장 안 됨' 표시를 정리하고,
    // 씬·메시 묶음·예전 보정 파일 말고 바뀐 파일이 있으면 알린다 (재질은 되돌린다). 도시 씬만 생성(GameSceneBuilder.CityGuard.cs)과 같은 방식이다.
    // 빌드 목록(EditorBuildSettings)·URP 설정·프리팹은 건드리지 않는다. 새 씬을 열므로 열려 있던 씬은 닫힌다

    [MenuItem("Tools/핵폭발 생존/메인 메뉴 씬만 생성 (안전)")]
    public static void BuildMenuOnlySafe()
    {
        const string abort = "[GameSceneBuilder] MainMenu 생성 중단: ";
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning(abort + "플레이 모드에서는 씬을 만들지 않습니다."); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning(abort + "스크립트 컴파일이나 에셋 들여오기가 끝난 뒤에 다시 실행하세요."); return; }
        if (PrefabStageUtility.GetCurrentPrefabStage() != null) { Debug.LogWarning(abort + "프리팹 편집 화면이 열려 있습니다. 닫은 뒤 다시 실행하세요."); return; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var open = SceneManager.GetSceneAt(i);
            if (!open.isDirty) continue;
            Debug.LogWarning(abort + $"열려 있는 씬 '{(string.IsNullOrEmpty(open.name) ? "이름 없음" : open.name)}'에 저장하지 않은 변경이 있습니다 (새 씬을 열면 말없이 사라집니다).");
            return;
        }
        // 이 메뉴는 재질 파일을 만들지 않는다: 예전 코드가 읽는 재질이 디스크에 없으면 (게임 씬 전체 생성·도시 씬만 생성이 만든다) 멈춘다
        var need = new List<string>();
        foreach (string name in new[] { "M_DirtyConcrete", "M_WetAsphalt", "M_WetConcrete", "M_Puddle", "M_RainParticle", "M_CrossPaint", "M_Bulb", "M_BlastDoorStripe", "M_Soot", "M_Scorch", "M_AshPile", "M_GoldPaint",
                     "M_StreetPaver", "M_RoadPaintWhite", "M_SteelGrey", "M_LampHead", "M_AptWall", "M_Sign_0", "M_SignLit_0", "M_SideSign_0", "M_Banner_0", "M_PH_trashbag", "M_PH_old_tyre", "M_PH_old_military_crate", "M_PH_metal_jerrycan", "M_PH_old_gas_mask" })
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/{name}.mat") != typeof(Material)) need.Add(name);
        // 한국 거리·상가 재질 (CsKoreaMaterials가 읽는 목록과 같다): 하나라도 없으면 그 함수가 재질·그림을 새로 만드는 쪽으로 빠진다
        foreach (string name in MqKoreaMaterialFiles())
            if (AssetDatabase.GetMainAssetTypeAtPath($"{MatDir}/{name}.mat") != typeof(Material)) need.Add(name);
        if (need.Count > 0)
        {
            Debug.LogWarning(abort + "함께 쓰는 재질 파일이 없습니다 (이 메뉴는 재질을 만들지 않습니다. '게임 씬 전체 생성'이나 '도시 씬만 생성'을 먼저): " + string.Join(", ", need.GetRange(0, Mathf.Min(20, need.Count))) + (need.Count > 20 ? $" 외 {need.Count - 20}개" : ""));
            return;
        }
        var zombie = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Zombie.prefab"); // 메뉴 좀비는 CharacterFigure가 실행 때 짓는다: 프리팹은 쓰이지 않는다

        var files = KCityGuardFiles(); // 모든 재질(+meta)과 밸런스 에셋(+meta)
        var dirty = KDirtyNonMaterialAssets();
        var blocking = dirty.FindAll(p => files.Contains(p));
        if (blocking.Count > 0) { Debug.LogWarning(abort + "지킴 목록의 에셋이 저장되지 않은 채입니다: " + string.Join(", ", blocking)); return; }
        if (dirty.Count > 0)
            Debug.LogWarning("[GameSceneBuilder] MainMenu: 저장되지 않은 다른 에셋·설정 " + dirty.Count + "개 (이 메뉴는 저장하지 않는다): " + string.Join(", ", dirty.GetRange(0, Mathf.Min(10, dirty.Count))));
        Debug.Log("[GameSceneBuilder] MainMenu 생성 전 정리: " + KPrecleanMaterials("menu_before"));
        KGuard guard;
        try
        {
            guard = MqGuardSnapshot(files);
            MqBackupOutputs();
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            Debug.LogError(abort + "지킬 파일의 사본을 뜨지 못했습니다. " + e.Message);
            return;
        }

        System.Exception error = null;
        // 같은 에디터 세션에서 앞서 돈 생성기가 M에 남긴 재질을 쓰지 않는다 (가로등의 steelGrey/lampHead처럼 M에 있고 없고로 모습이 갈린다)
        M.Clear();
        kKeepMaterials = true;
        kMenuSafe = true;
        kCreated.Clear();
        kWritten.Clear();
        kSignRepaired.Clear();
        kSyncedOnLoad.Clear();
        try
        {
            // '게임 씬 전체 생성'에서 메뉴를 지을 때 M에 들어 있는 것과 같게 채운다: 기본 재질 + 폐허 재질(그을음·경고 줄무늬) + 한국 거리 재질 (모두 불러 쓰기만)
            CreateMaterials();
            RuinMaterials();
            CsKoreaMaterials();
            foreach (var m in new List<Material>(M.Values))
                if (m != null) KSyncKept(m); // CsKoreaMaterials는 곧바로 불러온다: URP 검증이 바꾼 _EMISSION을 파일에 맞추고 표시를 지운다
            BuildMenuScene(zombie);
        }
        catch (System.Exception e)
        {
            error = e;
        }
        finally
        {
            kKeepMaterials = false;
            kMenuSafe = false;
            kTripoMenu = false;
            MqGuardVerify(guard, "생성 직후");
            Debug.Log("[GameSceneBuilder] MainMenu 생성 뒤 정리: " + KPrecleanMaterials("menu_after"));
            // 도시의 간판 발광 확인(KCheckSignGlow*)은 여기서 부르지 않는다: 메뉴는 M_MenuSignLit_*를 쓰고, 함께 쓰는 M_SignLit_* 파일은 이 메뉴가 바꾸지 않는다 (지킴 검사가 본다).
            // 작업 트리의 그 파일들이 꺼진 채라 부르면 실행마다 오류 세 줄이 나와 진짜 오류를 가린다
            MqScheduleRecheck(guard);
        }
        if (error != null)
        {
            Debug.LogException(error);
            // 만들다 만 씬은 버리고 메뉴 결과물을 생성 전으로 되돌린다 (빈 메시 묶음을 가리키는 씬이 남지 않게)
            try { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
            catch (System.Exception e) { Debug.LogException(e); }
            string left;
            try { left = MqRestoreOutputs(); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                left = " (메뉴 결과물을 되돌리지 못했습니다: " + e.Message + ". " + MqGuardDir + "/out 의 사본을 손으로 되돌리세요)";
            }
            Debug.LogError(abort + error.GetType().Name + ": " + error.Message + left);
            return;
        }
        if (kCreated.Count > 0)
        {
            var names = new List<string>();
            foreach (var m in kCreated) if (m != null) names.Add(m.name);
            Debug.LogError($"[GameSceneBuilder] MainMenu: 씬 생성이 재질 파일 {kCreated.Count}개를 새로 만들었습니다 (만들면 안 된다: 준비 메뉴나 다른 생성기가 만들어야 한다): " + string.Join(", ", names));
        }
        Debug.Log($"[GameSceneBuilder] MainMenu 씬만 다시 생성 완료 (품질 단계 {MenuStage}, 새로 만든 재질 {kCreated.Count}개, 값을 쓴 재질 {kWritten.Count}개, 불러올 때 _EMISSION을 파일에 맞춘 재질 {kSyncedOnLoad.Count}개)");
    }

    // CsKoreaMaterials(GameSceneBuilder.CutsceneKorea.cs:12)가 불러오는 재질 파일 이름. 그 목록이 바뀌면 여기도 맞춘다 (모자라도 생성은 된다: 지킴 검사가 새 재질을 알린다)
    static List<string> MqKoreaMaterialFiles()
    {
        var list = new List<string>
        {
            "M_StreetPaver", "M_StreetGranite", "M_StreetTactile", "M_StreetGrate", "M_StreetManhole", "M_BusStopSign", "M_RoadPaintWhite", "M_RoadPaintYellow", "M_StreetFence", "M_PolePost", "M_Cable", "M_Insulator",
            "M_SteelGrey", "M_Bark", "M_TreeGrate", "M_LampHead", "M_ShopGlass", "M_Shutter", "M_WhitePaint", "M_FrameDark", "M_AcUnit", "M_AwningRed", "M_AwningGreen", "M_TileStone",
            "M_AptWall", "M_AptBand", "M_AptRail", "M_AptGate", "M_Rebar", "M_BloodOld", "M_TunnelConcrete",
        };
        for (int i = 0; i < 3; i++) { list.Add("M_AptStripe_" + (101 + i)); list.Add("M_AptPlate_" + (101 + i)); }
        for (int i = 0; i < KShops.Length; i++) { list.Add("M_Sign_" + i); list.Add("M_SignLit_" + i); }
        for (int i = 0; i < KSideSigns.Length; i++) list.Add("M_SideSign_" + i);
        for (int i = 0; i < KBanners.Length; i++) list.Add("M_Banner_" + i);
        return list;
    }

    // ---------- 단계별 생성 (전후 사진용) ----------
    // 단계 값을 잠깐 바꿔 안전한 메뉴를 돌리고 되돌린다 (남겨 두면 뒤이은 '게임 씬 전체 생성'이 그 단계로 짓는다). 마지막 결과물은 '메인 메뉴 씬만 생성 (안전)'(= 6단계)으로 만든다

    static void MqBuildAt(int stage)
    {
        int was = MenuStage;
        try
        {
            MenuStage = stage;
            BuildMenuOnlySafe();
        }
        finally { MenuStage = was; }
    }

    [MenuItem("Tools/핵폭발 생존/메인 메뉴 단계별 생성 (안전, 사진용)/0 예전 모습 그대로")]
    static void MqBuildStage0() => MqBuildAt(0);
    [MenuItem("Tools/핵폭발 생존/메인 메뉴 단계별 생성 (안전, 사진용)/1 조명·보정·전등갓")]
    static void MqBuildStage1() => MqBuildAt(1);
    [MenuItem("Tools/핵폭발 생존/메인 메뉴 단계별 생성 (안전, 사진용)/2 + 바닥")]
    static void MqBuildStage2() => MqBuildAt(2);
    [MenuItem("Tools/핵폭발 생존/메인 메뉴 단계별 생성 (안전, 사진용)/3 + 거리 소품")]
    static void MqBuildStage3() => MqBuildAt(3);
    [MenuItem("Tools/핵폭발 생존/메인 메뉴 단계별 생성 (안전, 사진용)/4 + 건물")]
    static void MqBuildStage4() => MqBuildAt(4);
    [MenuItem("Tools/핵폭발 생존/메인 메뉴 단계별 생성 (안전, 사진용)/5 + 터널")]
    static void MqBuildStage5() => MqBuildAt(5);
    [MenuItem("Tools/핵폭발 생존/메인 메뉴 단계별 생성 (안전, 사진용)/6 + 좀비·빛줄기·안개·빗방울")]
    static void MqBuildStage6() => MqBuildAt(6);

    // ---------- 지킴 검사 (도시 것과 같은 방식, 메뉴용 목록) ----------

    // 이 생성기의 결과물 (지킴 검사 밖)
    static string[] MqOutputFiles() => new[] { SceneDir + "/MainMenu.unity", GenDir + "/MenuMeshes.asset", MqOldProfilePath };

    static bool MqOutput(string rel)
    {
        foreach (string o in MqOutputFiles()) if (rel == o || rel == o + ".meta") return true;
        return false;
    }

    // 지문만 보는 파일: 다른 씬·생성 에셋·설정 에셋(메뉴 전용 보정 파일 포함)·프리팹, 프로젝트 설정 셋, 방공호·메뉴·도시 생성 그림, 도시 그림의 .meta,
    // Tripo 모델 폴더의 .meta·프리팹 (아래 폴더까지: 단계들은 읽기만 한다. 들여오기 설정이 바뀌면 여기서 걸린다). FBX·모델 그림·Resources는 보지 않는다: git status 전후 비교가 마지막 확인이다
    static List<string> MqHashOnly()
    {
        string root = KGuardRoot;
        var list = new List<string> { "ProjectSettings/ProjectSettings.asset", "ProjectSettings/EditorBuildSettings.asset", "ProjectSettings/URPProjectSettings.asset" };
        foreach (var (dir, pattern) in new[] { (SceneDir, "*.unity"), (GenDir, "*.asset"), (SettingsDir, "*.asset"), (PrefabDir, "*.prefab"), (GrimeDir, "*.png"), (MqTexDir, "*.png"), (MqTexDir, "*.meta"), (CityGenDir, "*.meta"), (CityGenDir, "*.png") })
        {
            if (!Directory.Exists(root + "/" + dir)) continue;
            foreach (string f in Directory.GetFiles(root + "/" + dir, pattern, SearchOption.TopDirectoryOnly))
            {
                string rel = f.Replace('\\', '/').Substring(root.Length + 1);
                if (!MqOutput(rel)) list.Add(rel);
            }
        }
        if (Directory.Exists(root + "/" + TripoModelDir))
            foreach (string pattern in new[] { "*.meta", "*.prefab" })
                foreach (string f in Directory.GetFiles(root + "/" + TripoModelDir, pattern, SearchOption.AllDirectories))
                    list.Add(f.Replace('\\', '/').Substring(root.Length + 1));
        return list;
    }

    static KGuard MqGuardSnapshot(List<string> files)
    {
        string root = KGuardRoot;
        var g = new KGuard();
        foreach (string rel in files)
        {
            string src = root + "/" + rel, copy = root + "/" + MqGuardDir + "/" + rel;
            g.hash[rel] = KGuardSha1(src);
            if (!File.Exists(src)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            File.Copy(src, copy, true);
            g.copied.Add(rel);
            if (KUnsaved(rel)) g.dirtyBefore.Add(rel);
        }
        foreach (string rel in MqHashOnly())
            if (!g.hash.ContainsKey(rel)) g.hash[rel] = KGuardSha1(root + "/" + rel);
        if (g.copied.Count < 20) throw new IOException("지킬 재질 파일을 찾지 못했습니다: " + root + "/Assets");
        return g;
    }

    static bool MqGuardAllowed(string rel)
    {
        string asset = rel.EndsWith(".meta", System.StringComparison.Ordinal) ? rel.Substring(0, rel.Length - 5) : rel;
        foreach (var m in kCreated)
            if (m != null && AssetDatabase.GetAssetPath(m) == asset) return true;
        return false;
    }

    // 달라진 파일 수를 돌려준다. 사본이 있는 재질은 되돌리고(바뀐 쪽은 .changed로 남긴다), 그 밖의 파일은 알리기만 한다
    static int MqGuardVerify(KGuard g, string when)
    {
        string root = KGuardRoot, tag = "[GameSceneBuilder] MainMenu 지킴 검사(" + when + "): ";
        int diffs = 0, allowed = 0;
        var reimport = new List<string>();
        try
        {
            foreach (var kv in g.hash)
            {
                string rel = kv.Key, path = root + "/" + rel;
                if (KGuardSha1(path) == kv.Value) continue;
                if (MqGuardAllowed(rel))
                {
                    allowed++;
                    Debug.LogWarning(tag + "씬 생성이 새로 만든 재질: " + rel);
                    continue;
                }
                diffs++;
                string asset = rel.EndsWith(".meta", System.StringComparison.Ordinal) ? rel.Substring(0, rel.Length - 5) : rel;
                string hint = KCityGuardHint(g, asset);
                if (!g.copied.Contains(rel) || !asset.EndsWith(".mat", System.StringComparison.Ordinal))
                {
                    Debug.LogError(tag + "바뀌면 안 되는 파일이 바뀌었습니다 (되돌리지 않음): " + rel + hint);
                    continue;
                }
                string copy = root + "/" + MqGuardDir + "/" + rel;
                if (File.Exists(path)) File.Copy(path, copy + ".changed", true);
                File.Copy(copy, path, true);
                if (!reimport.Contains(asset)) reimport.Add(asset);
                Debug.LogError(tag + "바뀐 재질 파일을 되돌렸습니다: " + rel + " (바뀐 내용은 " + MqGuardDir + "/" + rel + ".changed" + hint + ")");
            }
            foreach (string asset in reimport) AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceUpdate);
            if (reimport.Count > 0) Debug.Log(tag + "되돌린 뒤 정리: " + KPrecleanMaterials("menu_restore"));
            var dirtied = new List<string>();
            foreach (string rel in KCityGuardFiles())
            {
                if (!g.hash.ContainsKey(rel))
                {
                    if (!File.Exists(root + "/" + rel)) continue;
                    if (MqGuardAllowed(rel)) { allowed++; continue; }
                    diffs++;
                    Debug.LogError(tag + "만들기로 하지 않은 새 파일이 생겼습니다: " + rel);
                    continue;
                }
                // 디스크는 그대로라도 메모리의 에셋이 바뀌어 있으면 다음에 누가 저장할 때 같이 저장된다 (재질은 바로 뒤 정리가 표시를 지운다. 도시 지킴 검사와 같다)
                if (!g.dirtyBefore.Contains(rel) && KUnsaved(rel)) dirtied.Add(Path.GetFileNameWithoutExtension(rel));
            }
            if (dirtied.Count > 0)
                Debug.LogWarning($"{tag}디스크 파일은 그대로지만 생성 중에 메모리에서 바뀐 에셋 {dirtied.Count}개: {string.Join(", ", dirtied.GetRange(0, Mathf.Min(20, dirtied.Count)))}");
        }
        catch (System.Exception e)
        {
            diffs++;
            Debug.LogError(tag + "검사를 끝내지 못했습니다 (" + e.Message + ")");
        }
        if (diffs > 0) Debug.LogError($"{tag}씬·메시 묶음·예전 보정 파일 말고 달라진 파일 {diffs}개 (파일 {g.hash.Count}개 확인, 새로 만든 재질 {allowed}개)");
        else Debug.Log($"{tag}파일 {g.hash.Count}개 확인, 새로 만든 재질 {allowed}개, 나머지 그대로 (이 메뉴가 바꾸는 것은 MainMenu.unity·MenuMeshes.asset, 예전 보정 파일로 지을 때의 MenuProfile.asset뿐)");
        return diffs;
    }

    // 2초 뒤 한 번 더 본다 (URP가 다음 에디터 틱에 전체 저장을 부르는 경우). delayCall은 MCP로 부른 코드에서 오지 않은 적이 있어 update에 건다
    static void MqScheduleRecheck(KGuard g)
    {
        double due = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            if (EditorApplication.timeSinceStartup < due) return;
            EditorApplication.update -= tick;
            MqGuardVerify(g, "2초 뒤");
            Debug.Log("[GameSceneBuilder] MainMenu 2초 뒤 정리: " + KPrecleanMaterials("menu_recheck"));
        };
        EditorApplication.update += tick;
    }

    static void MqBackupOutputs()
    {
        string root = KGuardRoot;
        foreach (string asset in MqOutputFiles())
            foreach (string rel in new[] { asset, asset + ".meta" })
            {
                string src = root + "/" + rel, copy = root + "/" + MqGuardDir + "/out/" + rel;
                if (File.Exists(copy)) File.Delete(copy); // 지난 실행의 사본이 남아 섞이지 않게
                if (!File.Exists(src)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(src, copy, true);
            }
    }

    // 생성이 도중에 멈춘 뒤: 사본과 달라진 메뉴 결과물을 되돌리고 다시 들여온다. 중단 줄 끝에 붙일 말을 돌려준다
    static string MqRestoreOutputs()
    {
        string root = KGuardRoot;
        var back = new List<string>();
        foreach (string asset in MqOutputFiles())
        {
            bool changed = false;
            foreach (string rel in new[] { asset, asset + ".meta" })
            {
                string path = root + "/" + rel, copy = root + "/" + MqGuardDir + "/out/" + rel;
                if (!File.Exists(copy) || KGuardSha1(path) == KGuardSha1(copy)) continue;
                File.Copy(copy, path, true);
                changed = true;
            }
            if (!changed) continue;
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceUpdate);
            back.Add(Path.GetFileName(asset));
        }
        return back.Count > 0
            ? " (만들다 만 씬은 버리고 메뉴 결과물 " + back.Count + "개를 생성 전으로 되돌렸습니다: " + string.Join(", ", back) + ")"
            : " (만들다 만 씬은 버렸습니다. 디스크의 메뉴 결과물은 그대로입니다)";
    }
}
