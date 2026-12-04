using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 방공호 문 둘레의 코드 부품 (맵 리팩토링 3라운드, 2026-12-04). 문짝 넷은 Tripo 모델(GameSceneBuilder.TripoShelterDoors.cs)이고,
// 여기서는 그 둘레에 코드로 남는 것의 겉모습만 다시 짓는다:
//  (a) 출입구 붉은 핸드휠 (b) 출입구 문틀·볼트·경첩 (c) 방폭문 문틀 (d) 발전기실 미닫이 문의 레일·행거·롤러·바닥 안내 턱·멈춤쇠·손잡이 (e) 수납장 경첩
// 원칙: 콜라이더·NavMeshObstacle·트리거·빛을 더하거나 고치지 않는다. 난수를 쓰지 않는다. 함께 쓰는 재질·도우미(Doors.cs의 HandWheel·BulkheadDoor)는 고치지 않는다
// (도시 해치는 예전 그대로 지어진다: 여기서는 방공호에서 그 도우미가 만든 물체의 겉모습만 바꾼다).
// 스크립트가 읽는 이름·부모·자리(Wheel, SteelDoor, Leaf, DoorL·DoorR, GenDoor, BlastDoor …)는 그대로 두고, 예전 부품은 렌더러·메시 필터만 뗀다 (물체는 남는다).
// 새 재질 파일은 없다: 2라운드의 방공호 전용 재질(pkSteel·pkConduit·pkValve)을 쓰고, 방폭문 빗금은 예전처럼 M_BlastDoorStripe·M_Tire를 읽기만 한다.
// 메시는 PkBuf.ToMesh가 ShelterMeshes.asset에 넣는다 (정점이 꼭 24개인 메시는 만들지 않는다). 좌표는 모두 그 물체의 부모 기준(로컬) m.
// Tripo 쪽과 나눈 규칙: 문짝(Leaf·SteelDoor)의 자식은 Tripo 쪽(TsDoor)이 뗀다. 여기서 문짝 자식 가운데 떼는 것은
//   ① 발전기실 문짝의 Handle·HandlePost·Hanger·Roller (TsDoor가 남기는 이름 그대로) ② 아직 겉모습이 남은 공 모양 Rivet (모델이 없을 때만 남는다)
//   ③ 모델 받침(Tripo_…)이 있는데도 남은 예전 문짝 겉모습 (보통은 없다: 안전망) 뿐이다.
// 자리 계산·여유 거리의 근거는 작업 노트 doors.md
public static partial class GameSceneBuilder
{
    // false면 문 둘레 부품을 예전 모습 그대로 둔다 (전후 사진의 '전'. 스크립트를 다시 읽으면 true)
    public static bool ShelterDoorHardware = true;

    // 핸드휠 살의 처음 각도 (12시 = 0, 보는 사람 기준 시계 방향 +). 살 넷은 여기서 90°씩.
    // 출발 연출은 ±42°를 잡고 −100°씩 세 번 돌린다: 10°면 다시 잡을 때마다 손과 가장 가까운 살 사이가 32° (0°면 22°, 예전 45°면 3°)
    const float ShdWheelSpokeDeg = 10f;
    const int ShdBlastPostSegs = 4, ShdBlastHeadSegs = 3; // 복도 쪽 방폭문 틀을 나누는 토막 수 (윤곽선은 토막 가운데에서 부풀므로 길쭉한 한 덩어리면 끝이 가늘어진다)

    static int kShdObjects, kShdTris, kShdStripped;

    // 재질 열쇠마다 통 하나. 좌표는 부모 기준: 물체는 부모 아래 자리·회전 0으로 놓인다 (움직이는 문짝·바퀴 아래에도 그대로 쓴다)
    class ShdAsm
    {
        readonly List<string> keys = new List<string>();
        readonly List<PkBuf> bufs = new List<PkBuf>();

        public PkBuf Of(string matKey)
        {
            int i = keys.IndexOf(matKey);
            if (i >= 0) return bufs[i];
            keys.Add(matKey); bufs.Add(new PkBuf());
            return bufs[bufs.Count - 1];
        }

        // 재질이 하나면 이름 그대로, 여럿이면 이름_열쇠
        public List<GameObject> Build(string name, Transform parent, bool isStatic)
        {
            var made = new List<GameObject>();
            int used = 0;
            foreach (var b in bufs) if (b.t.Count > 0) used++;
            for (int i = 0; i < keys.Count; i++)
            {
                if (bufs[i].t.Count == 0) continue;
                string tag = keys[i].StartsWith("pk") ? keys[i].Substring(2) : keys[i];
                string objName = used > 1 ? name + "_" + tag : name;
                var mesh = bufs[i].ToMesh("sd_" + name + "_" + tag + "_" + parent.name + "_" + kShdObjects, Vector3.zero);
                var go = new GameObject(objName);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = PkMat(keys[i]);
                r.shadowCastingMode = ShadowCastingMode.On;
                GameObjectUtility.SetStaticEditorFlags(go, isStatic ? StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic : 0);
                made.Add(go);
                kShdObjects++;
                kShdTris += bufs[i].Triangles;
            }
            return made;
        }
    }

    // BuildShelterSceneCore가 문짝 모델(TsShelterDoors)과 설비 패스(ShelterFixturePass: 여기서 쓰는 재질을 만든다) 뒤, 길 찾기 지도를 굽기 전에 한 번 부른다.
    // TsShelterDoors는 이 패스보다 먼저 불러야 한다 (뒤에 부르면 여기서 문짝 아래에 단 부품 가운데 Hanger·Handle이 아닌 것이 떼인다)
    static void ShelterDoorHardwarePass(Transform root)
    {
        const string tag = "[GameSceneBuilder] Shelter 문 둘레: ";
        if (!kTripoShelter || root == null) return;
        if (!ShelterDoorHardware) { Debug.Log(tag + "꺼짐 (ShelterDoorHardware = false, 예전 모습 그대로)"); return; }
        // 같은 씬에 두 번 짓지 않는다 (겹친 메시·두 겹 윤곽선이 된다)
        int models = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Tripo_shelter_") && t.name.EndsWith("_door_01")) models++;
            foreach (var mine in ShdBuiltNames)
                if (t.name.StartsWith(mine)) { Debug.LogWarning(tag + "이미 지어져 있다 (" + t.name + ") — 다시 짓지 않는다"); return; }
        }
        try { ShdBuildAll(root, tag, models); }
        catch (System.Exception e) { Debug.LogError(tag + "도중에 멈춤 (지은 데까지만 남는다) — " + e); }
    }

    // 이 패스가 만드는 물체 이름의 앞머리 (문짝의 Hanger·Handle은 예전 부품과 이름이 같아 넣지 않는다)
    static readonly string[] ShdBuiltNames = { "WheelMesh", "ExitFrame", "FrameCorr", "FrameTunnel", "DoorRail", "RailStandoff", "DoorGuide", "DoorStop", "HingeBarrel", "LeafRivets" };

    static void ShdBuildAll(Transform root, string tag, int models)
    {
        kShdObjects = kShdTris = kShdStripped = 0;
        int first = kPkMeshes.Count; // 설비 패스가 만든 메시 뒤에 이어 쌓는다 (검사는 여기서 만든 것만)
        var log = new List<string>();
        var exit = root.Find("Exit");
        var exitDoor = root.GetComponentInChildren<ShelterExit>(true);
        if (exit != null)
        {
            if (BsStage(tag, "출입구 핸드휠", () => ShdExitWheel(exit))) log.Add("핸드휠");
            if (BsStage(tag, "출입구 문틀·경첩", () => ShdExitFrame(exit))) log.Add("출입구 문틀");
        }
        else Debug.LogWarning(tag + "Exit 묶음을 찾지 못함 — 출입구는 예전 모습 그대로");
        if (exitDoor != null) BsStage(tag, "출입구 문짝 남은 겉모습", () => ShdLeafLeftovers(exitDoor.transform, "Tripo_shelter_bulkhead_door_01"));

        var blast = root.GetComponentInChildren<BlastDoor>(true);
        if (blast != null)
        {
            if (BsStage(tag, "방폭문 문틀", () => ShdBlastFrame(blast.transform))) log.Add("방폭문 문틀");
            if (blast.leaf != null) BsStage(tag, "방폭문 문짝 남은 겉모습", () => ShdLeafLeftovers(blast.leaf, "Tripo_shelter_blast_door_01"));
        }
        else Debug.LogWarning(tag + "BlastDoor를 찾지 못함 — 방폭문은 예전 모습 그대로");

        var slide = root.GetComponentInChildren<SlidingDoor>(true);
        if (slide != null && slide.leaf != null)
        {
            BsStage(tag, "미닫이 문짝 남은 겉모습", () => ShdLeafLeftovers(slide.leaf, "Tripo_shelter_sliding_door_01", "Handle", "HandlePost", "Hanger", "Roller"));
            if (BsStage(tag, "미닫이 레일·행거·손잡이", () => ShdSlidingHardware(slide))) log.Add("미닫이 레일");
        }
        else Debug.LogWarning(tag + "SlidingDoor를 찾지 못함 — 미닫이 문은 예전 모습 그대로");

        var store = root.GetComponentInChildren<StorageBox>(true);
        if (store != null)
        {
            if (BsStage(tag, "수납장 경첩", () => ShdStorageHinges(store))) log.Add("수납장 경첩");
        }
        else Debug.LogWarning(tag + "StorageBox를 찾지 못함 — 수납장은 예전 모습 그대로");

        // 여기서 만든 메시만 검사한다 (설비 패스의 검사는 이미 끝났다)
        int bad = 0;
        for (int i = first; i < kPkMeshes.Count; i++)
        {
            var m = kPkMeshes[i];
            if (m == null) continue;
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            if (v.Length == 24) bad++;
            for (int k = 0; k < n.Length; k++) if (n[k].sqrMagnitude < 0.5f) bad++;
            for (int k = 0; k + 2 < t.Length; k += 3)
                if (Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]).sqrMagnitude < 1e-16f) bad++;
        }
        Debug.Log(tag + (log.Count > 0 ? string.Join(", ", log) : "지은 것 없음") + (models > 0 ? $" — 문짝 Tripo 모델 {models}개" : " — 문짝 Tripo 모델 없음 (예전 문짝)") + $" · 새 물체 {kShdObjects}개 · 메시 {kPkMeshes.Count - first}개 · 삼각형 {kShdTris}, 겉모습 뗀 예전 부품 {kShdStripped}개, 메시 문제 {bad}"
            + (M.ContainsKey("pkSteel") ? "" : " (방공호 전용 배관 재질이 없어 예전 재질로 대신함)"));
    }

    // ---------- 도우미 ----------

    // parent의 직계 자식 가운데 이름이 names에 있는 것의 겉모습을 뗀다 (물체는 남는다)
    static int ShdStrip(Transform parent, params string[] names)
    {
        int n = 0;
        if (parent == null) return 0;
        foreach (Transform c in parent)
            if (System.Array.IndexOf(names, c.name) >= 0 && PkStripLook(c)) n++;
        kShdStripped += n;
        return n;
    }

    // 문짝에 모델 받침이 있는데 예전 겉모습(문짝 상자와 꾸밈 자식)이 남아 있으면 뗀다. 보통은 Tripo 쪽이 이미 뗐다 (할 일 없음).
    // 모델이 없으면 아무것도 떼지 않는다 (예전 모습이 그 문의 겉모습이다). skip 이름은 건드리지 않는다 (이 패스가 따로 다룬다)
    static void ShdLeafLeftovers(Transform leaf, string holderName, params string[] skip)
    {
        if (leaf == null) return;
        if (leaf.Find(holderName) == null)
        {
            if (leaf.GetComponentInChildren<MeshRenderer>(true) == null)
                Debug.LogWarning("[GameSceneBuilder] Shelter 문 둘레: " + leaf.name + "에 모델도 예전 겉모습도 없다 (보이지 않는 문짝)");
            return;
        }
        int n = 0;
        foreach (var t in leaf.GetComponentsInChildren<Transform>(true))
        {
            bool mine = false;
            for (var p = t; p != null && p != leaf; p = p.parent)
                if (p.name.StartsWith("Tripo_") || System.Array.IndexOf(skip, p.name) >= 0) { mine = true; break; }
            if (!mine && PkStripLook(t)) n++;
        }
        kShdStripped += n;
        if (n > 0) Debug.Log($"[GameSceneBuilder] Shelter 문 둘레: {holderName} 아래에 남아 있던 예전 문짝 겉모습 {n}개를 뗐다");
    }

    // 네모 단면 (u0..u1, w0..w1), 반시계. corners 비트의 모서리는 c만큼 깎는다: 1 = (u0,w0), 2 = (u1,w0), 4 = (u1,w1), 8 = (u0,w1)
    static Vector2[] ShdRect(float u0, float u1, float w0, float w1, float c = 0f, int corners = 0)
    {
        var p = new List<Vector2>();
        if ((corners & 1) != 0) { p.Add(new Vector2(u0, w0 + c)); p.Add(new Vector2(u0 + c, w0)); } else p.Add(new Vector2(u0, w0));
        if ((corners & 2) != 0) { p.Add(new Vector2(u1 - c, w0)); p.Add(new Vector2(u1, w0 + c)); } else p.Add(new Vector2(u1, w0));
        if ((corners & 4) != 0) { p.Add(new Vector2(u1, w1 - c)); p.Add(new Vector2(u1 - c, w1)); } else p.Add(new Vector2(u1, w1));
        if ((corners & 8) != 0) { p.Add(new Vector2(u0 + c, w1)); p.Add(new Vector2(u0, w1 - c)); } else p.Add(new Vector2(u0, w1));
        return p.ToArray();
    }

    // 볼록 단면을 a에서 e까지 곧게 뽑은 기둥. 단면 점 (p.x, p.y) = a + u·p.x + w·p.y. hide(변의 두 끝)가 참인 변의 면은 만들지 않는다
    static void ShdPrism(PkBuf b, Vector3 a, Vector3 e, Vector3 u, Vector3 w, Vector2[] prof, System.Func<Vector2, Vector2, bool> hide = null, bool capA = true, bool capE = true)
    {
        var axis = e - a;
        float len = axis.magnitude;
        if (len < 1e-4f) return;
        var dir = axis / len;
        var cen = Vector2.zero;
        foreach (var p in prof) cen += p;
        cen /= prof.Length;
        System.Func<Vector2, float, Vector3> at = (p, s) => a + u * p.x + w * p.y + dir * s;
        float run = 0f;
        for (int i = 0; i < prof.Length; i++)
        {
            Vector2 p0 = prof[i], p1 = prof[(i + 1) % prof.Length];
            float edge = (p1 - p0).magnitude;
            if (edge > 1e-5f && !(hide != null && hide(p0, p1)))
            {
                var d = (p1 - p0) / edge;
                var nn = new Vector2(d.y, -d.x);
                if (Vector2.Dot(nn, (p0 + p1) * 0.5f - cen) < 0f) nn = -nn; // 가운데에서 멀어지는 쪽이 바깥
                BsPoly(b, new[] { at(p0, 0f), at(p1, 0f), at(p1, len), at(p0, len) },
                    new[] { new Vector2(run, 0f) / PkTile, new Vector2(run + edge, 0f) / PkTile, new Vector2(run + edge, len) / PkTile, new Vector2(run, len) / PkTile },
                    u * nn.x + w * nn.y);
            }
            run += edge;
        }
        for (int k = 0; k < 2; k++)
        {
            if (k == 0 ? !capA : !capE) continue;
            var pts = new Vector3[prof.Length];
            var uvs = new Vector2[prof.Length];
            for (int i = 0; i < prof.Length; i++) { pts[i] = at(prof[i], k == 0 ? 0f : len); uvs[i] = prof[i] / PkTile; }
            BsPoly(b, pts, uvs, k == 0 ? -dir : dir);
        }
    }

    static System.Func<Vector2, Vector2, bool> ShdOnU(float v) => (p, q) => Mathf.Abs(p.x - v) < 1e-5f && Mathf.Abs(q.x - v) < 1e-5f;
    static System.Func<Vector2, Vector2, bool> ShdOnW(float v) => (p, q) => Mathf.Abs(p.y - v) < 1e-5f && Mathf.Abs(q.y - v) < 1e-5f;

    // 볼록 다각형을 반평면 a·x + b·y ≥ c로 자른다
    static List<Vector2> ShdClip(List<Vector2> p, float a, float b, float c)
    {
        var res = new List<Vector2>();
        for (int i = 0; i < p.Count; i++)
        {
            Vector2 s = p[i], e = p[(i + 1) % p.Count];
            float fs = a * s.x + b * s.y - c, fe = a * e.x + b * e.y - c;
            if (fs >= 0f) res.Add(s);
            if ((fs > 0f && fe < 0f) || (fs < 0f && fe > 0f)) res.Add(s + (e - s) * (fs / (fs - fe)));
        }
        return res;
    }

    // 빗금 칠 한 면: 펼친 좌표 (s, y)의 네모 [s0,s1] × [y0,y1]를 45° 띠(세로 폭 pitch)로 나눠 노랑·검정 통에 넣는다.
    // o = (s0, y = 0)의 자리, sDir = s가 느는 방향, 위 = +Y. lean(+1·−1) = 띠가 기우는 쪽. 면을 이어 붙일 때 s를 이어 가면 모서리에서 띠가 이어진다
    static void ShdHazard(PkBuf yel, PkBuf blk, Vector3 o, Vector3 sDir, Vector3 nrm, float s0, float s1, float y0, float y1, float pitch, float lean)
    {
        float lo = Mathf.Min(y0 - lean * s0, y0 - lean * s1), hi = Mathf.Max(y1 - lean * s0, y1 - lean * s1);
        for (int k = Mathf.FloorToInt(lo / pitch); k * pitch < hi; k++)
        {
            var poly = new List<Vector2> { new Vector2(s0, y0), new Vector2(s1, y0), new Vector2(s1, y1), new Vector2(s0, y1) };
            poly = ShdClip(poly, -lean, 1f, k * pitch);
            poly = ShdClip(poly, lean, -1f, -(k + 1) * pitch);
            if (poly.Count < 3) continue;
            var pts = new Vector3[poly.Count];
            var uvs = new Vector2[poly.Count];
            for (int i = 0; i < poly.Count; i++) { pts[i] = o + sDir * (poly[i].x - s0) + Vector3.up * poly[i].y; uvs[i] = poly[i] / PkTile; }
            BsPoly(((k % 2) + 2) % 2 == 0 ? yel : blk, pts, uvs, nrm);
        }
    }

    // ---------- (a) 출입구 핸드휠 ----------
    // Wheel 물체(Exit의 직계 자식, 로컬 (0, 1.15, −0.1), 회전 0)는 그대로 두고 그 아래 예전 원통 23개의 겉모습만 떼고 메시 둘을 단다.
    // 바퀴 로컬: 고리는 x-y 평면(z 0), 큰 반지름 0.2 · 굵기 반지름 0.017 (연출의 손이 잡는 값 그대로). −Z = 사람 쪽, +Z = 문짝 쪽.
    // 문짝 모델(q2 판을 잰 값): 가운데 돋움은 바퀴 축에서 4 cm 아래·1.3 cm 옆으로 비켜 있고 축에서 10.3 cm까지 뻗는다 (앞면 바퀴 로컬 z +0.022).
    // 그 둘레의 판 면은 z +0.035..+0.048 → 고리 뒷면 +0.017, 살 뒷면 +0.011과 겹치지 않는다. 바퀴 자리는 스크립트 약속이라 옮기지 않고,
    // 모델이 있을 때만 허브 뒤에 붉은 받침 통(반지름 10.8 cm, z +0.006..+0.050: 판 속까지)을 달아 비켜 난 돋움을 가린다 (바퀴와 함께 돈다. 손 잡는 반지름보다 9 cm 안쪽)
    static void ShdExitWheel(Transform exit)
    {
        var wheel = exit.Find("Wheel");
        if (wheel == null) throw new System.Exception("Exit/Wheel이 없다");
        var asm = new ShdAsm();
        PkBuf red = asm.Of("pkValve"), steel = asm.Of("pkSteel");
        var toMe = Vector3.back;
        PkTorus(red, Vector3.zero, Vector3.forward, 0.2f, 0.017f, 40, 12);
        // 살 넷: 허브(사람 쪽으로 1.6 cm 나온 자리)에서 고리 속까지. 손이 잡는 자리(±42°)를 비켜 간다
        for (int k = 0; k < 4; k++)
        {
            float a = (ShdWheelSpokeDeg + 90f * k) * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            PkTube(red, new[] { dir * 0.03f + toMe * 0.016f, dir * 0.196f }, 0.011f, 10);
        }
        var door = exit.GetComponentInChildren<ShelterExit>(true);
        if (door != null && door.transform.Find("Tripo_shelter_bulkhead_door_01") != null)
            PkLathe(red, new Vector3(0f, 0f, 0.05f), toMe, new[] { new Vector2(0.108f, 0f), new Vector2(0.108f, 0.04f), new Vector2(0.104f, 0.044f), new Vector2(0.024f, 0.044f) }, 24);
        // 허브: 받침 테(반지름 5.2 cm) + 몸통
        PkLathe(red, new Vector3(0f, 0f, 0.006f), toMe, new[]
        {
            new Vector2(0.024f, 0f), new Vector2(0.052f, 0f), new Vector2(0.052f, 0.009f), new Vector2(0.049f, 0.012f),
            new Vector2(0.038f, 0.012f), new Vector2(0.034f, 0.032f), new Vector2(0f, 0.032f),
        }, 16);
        // 축(문짝 속 10 cm까지), 와셔, 육각 너트, 축 끝
        PkLathe(steel, new Vector3(0f, 0f, 0.1f), toMe, new[] { new Vector2(0f, 0f), new Vector2(0.024f, 0f), new Vector2(0.024f, 0.095f) }, 16);
        PkLathe(steel, new Vector3(0f, 0f, -0.026f), toMe, new[] { new Vector2(0.027f, 0f), new Vector2(0.027f, 0.004f), new Vector2(0f, 0.004f) }, 16);
        PkBolt(steel, new Vector3(0f, 0f, -0.03f), toMe, 0.021f, 0.012f);
        PkLathe(steel, new Vector3(0f, 0f, -0.042f), toMe, new[] { new Vector2(0.009f, 0f), new Vector2(0.009f, 0.006f), new Vector2(0.007f, 0.008f), new Vector2(0f, 0.008f) }, 10);
        asm.Build("WheelMesh", wheel, false);
        ShdStrip(wheel, "Rim", "Spoke", "Hub", "HubNut", "Axle");
    }

    // ---------- (b) 출입구 문틀·볼트·경첩 ----------
    // Exit 로컬 (앞 = −Z = 복도 쪽). 문짝 x ±0.6 · y 0..2.2 · 모델 상자 z −0.10..+0.06. 경첩 피벗(연출)은 (−0.6, z 0).
    // 틀: 기둥 x ±0.61..0.75 · y 0..2.37, 윗보 y 2.23..2.37, 깊이 z −0.11..+0.07 (예전 상자 FrameL·R·T와 같은 바깥 치수). 앞 모서리는 1.2 cm 깎는다.
    // z −0.02 뒤로는 안쪽 면을 x ±0.67로 6 cm 물렸다 (문받이 턱): 문짝이 96° 열릴 때 경첩 쪽 뒤 모서리가 x −0.66까지 돈다 (예전에는 기둥을 5 cm 파고들었다)
    static void ShdExitFrame(Transform exit)
    {
        const float xi = 0.61f, xo = 0.75f, xr = 0.67f, zf = -0.11f, zs = -0.02f, zb = 0.07f, top = 2.37f, head = 2.23f, c = 0.012f;
        var asm = new ShdAsm();
        PkBuf steel = asm.Of("pkSteel"), dark = asm.Of("pkConduit");
        Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        // 경첩 높이·깊이: 문짝 모델이 있으면 모델의 경첩 띠(q2 판을 잰 값: y 0.33..0.45 · 1.04..1.16 · 1.76..1.88, 앞면 z −0.074..−0.075, x −0.59부터)에 맞춘다.
        // 통 뒷면 z −0.077이 띠 앞면 바로 앞. 모델이 없으면 예전 블록 자리 그대로 (문짝 상자 앞면보다 6 mm 앞)
        var exitDoor = exit.GetComponentInChildren<ShelterExit>(true);
        bool model = exitDoor != null && exitDoor.transform.Find("Tripo_shelter_bulkhead_door_01") != null;
        var hingeY = model ? new[] { 0.39f, 1.1f, 1.82f } : new[] { 0.308f, 1.1f, 1.892f };
        float hz = model ? -0.101f : -0.13f, armZ = model ? -0.115f : -0.13f;
        foreach (int s in new[] { -1, 1 })
        {
            float a = Mathf.Min(s * xi, s * xo), b = Mathf.Max(s * xi, s * xo), ra = Mathf.Min(s * xr, s * xo), rb = Mathf.Max(s * xr, s * xo);
            // 앞 막대 (앞 두 모서리를 깎는다. 바닥 면은 만들지 않는다), 뒤 막대 (앞 막대에 닿는 면은 만들지 않는다)
            ShdPrism(steel, Vector3.zero, Y * top, X, Z, ShdRect(a, b, zf, zs, c, 1 | 2), null, false, true);
            ShdPrism(steel, Vector3.zero, Y * top, X, Z, ShdRect(ra, rb, zs, zb), ShdOnW(zs), false, true);
            // 기둥 앞면 볼트 (경첩 자리는 비운다)
            for (int i = 0; i <= 10; i++)
            {
                float y = 0.17f + i * 0.2f;
                bool hinge = false;
                if (s < 0) foreach (float hy in hingeY) if (Mathf.Abs(y - hy) < 0.12f) hinge = true;
                if (!hinge) PkBolt(dark, new Vector3(s * 0.68f, y, zf), -Z, 0.015f, 0.01f);
            }
            PkBolt(dark, new Vector3(s * 0.68f, 2.3f, zf), -Z, 0.015f, 0.01f);
        }
        // 윗보: 앞 막대(앞 위·아래 모서리를 깎는다) + 뒤 막대
        ShdPrism(steel, X * -xi, X * xi, Z, Y, ShdRect(zf, zs, head, top, c, 1 | 8));
        ShdPrism(steel, X * -xr, X * xr, Z, Y, ShdRect(zs, zb, head, top), ShdOnU(zs));
        for (int i = 0; i < 6; i++) PkBolt(dark, new Vector3(-0.5f + i * 0.2f, 2.3f, zf), -Z, 0.015f, 0.01f);
        // 경첩 셋: 기둥 앞면의 받침판 + 팔 + 세로 통(문짝 가장자리 x −0.6 바로 앞) + 핀 머리
        foreach (float hy in hingeY)
        {
            PkBox(steel, new Vector3(-0.685f, hy, -0.1175f), Quaternion.identity, new Vector3(0.11f, 0.17f, 0.015f));
            PkBox(steel, new Vector3(-0.6375f, hy, armZ), Quaternion.identity, new Vector3(0.045f, 0.12f, 0.022f));
            PkLathe(steel, new Vector3(-0.612f, hy - 0.09f, hz), Y, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.024f, 0f), new Vector2(0.024f, 0.057f), new Vector2(0.021f, 0.059f), new Vector2(0.021f, 0.061f), new Vector2(0.024f, 0.063f),
                new Vector2(0.024f, 0.117f), new Vector2(0.021f, 0.119f), new Vector2(0.021f, 0.121f), new Vector2(0.024f, 0.123f), new Vector2(0.024f, 0.18f), new Vector2(0f, 0.18f),
            }, 14);
            foreach (int e in new[] { -1, 1 })
                PkLathe(dark, new Vector3(-0.612f, hy + e * 0.09f, hz), Y * e, new[] { new Vector2(0.02f, 0f), new Vector2(0.028f, 0f), new Vector2(0.028f, 0.01f), new Vector2(0.022f, 0.014f), new Vector2(0f, 0.014f) }, 14);
            foreach (int bx in new[] { -1, 1 })
                foreach (int by in new[] { -1, 1 })
                    PkBolt(dark, new Vector3(-0.7f + bx * 0.025f, hy + by * 0.062f, -0.125f), -Z, 0.009f, 0.006f);
        }
        asm.Build("ExitFrame", exit, true);
        ShdStrip(exit, "FrameL", "FrameR", "FrameT", "HingeBlock", "HingePin", "HingeCap", "RimBolt");
    }

    // ---------- (c) 방폭문 문틀 ----------
    // BlastDoor 로컬 (−Z = 복도 쪽, +Z = 옛 통로 쪽, 문짝은 +X로 밀린다). 예전 치수 그대로: 기둥 |x| 0.80..0.96 · y 0..2.20, 윗보 |x| ≤ 0.96 · y 2.20..2.36,
    // 벽 면(|z| 0.15)에서 7 cm 나온 몸(|z| ≤ 0.22) + 윗보 볼트 머리 8 mm (|z| ≤ 0.228). 문짝과 그 부조는 |z| < 0.15 안이라 닿지 않는다.
    // 김(y 2.2 · z ±0.13)·틈새 불꽃(x ±0.83 · z ±0.17)·부스러기(y 2.25)가 나오는 자리는 예전과 같은 물체 안팎이다.
    // 기둥은 노랑·검정 빗금 칠(예전처럼 M_BlastDoorStripe·M_Tire), 윗보는 녹슨 강철. 모두 BlastDoor 아래라 조준 윤곽선이 예전처럼 붙는다
    static void ShdBlastFrame(Transform frame)
    {
        const float xi = 0.8f, xo = 0.96f, d = 0.07f, c = 0.015f, postTop = 2.2f, headTop = 2.36f, pitch = 0.22f;
        foreach (int fs in new[] { -1, 1 })
        {
            string side = fs < 0 ? "Corr" : "Tunnel";
            int postSegs = fs < 0 ? ShdBlastPostSegs : 1, headSegs = fs < 0 ? ShdBlastHeadSegs : 1;
            foreach (int sx in new[] { -1, 1 })
            {
                // 단면 (x, 벽 면에서 나온 거리): 안쪽 면 → 깎은 모서리 → 앞면 → 깎은 모서리 → 바깥 면. 벽에 닿는 뒷면·바닥·윗면은 만들지 않는다
                var prof = new[]
                {
                    new Vector2(sx * xi, 0f), new Vector2(sx * xi, d - c), new Vector2(sx * (xi + c), d),
                    new Vector2(sx * (xo - c), d), new Vector2(sx * xo, d - c), new Vector2(sx * xo, 0f),
                };
                var cen = new Vector2(sx * (xi + xo) * 0.5f, d * 0.5f);
                for (int seg = 0; seg < postSegs; seg++)
                {
                    float y0 = postTop * seg / postSegs, y1 = postTop * (seg + 1) / postSegs;
                    var asm = new ShdAsm();
                    PkBuf yel = asm.Of("blastStripe"), blk = asm.Of("tire");
                    float run = 0f;
                    for (int i = 0; i + 1 < prof.Length; i++)
                    {
                        Vector2 p0 = prof[i], p1 = prof[i + 1];
                        float edge = (p1 - p0).magnitude;
                        var e2 = (p1 - p0) / edge;
                        var n2 = new Vector2(e2.y, -e2.x);
                        if (Vector2.Dot(n2, (p0 + p1) * 0.5f - cen) < 0f) n2 = -n2;
                        ShdHazard(yel, blk, new Vector3(p0.x, 0f, fs * (0.15f + p0.y)), new Vector3(e2.x, 0f, fs * e2.y), new Vector3(n2.x, 0f, fs * n2.y),
                            run, run + edge, y0, y1, pitch, sx * fs);
                        run += edge;
                    }
                    asm.Build($"Frame{side}Post{(sx < 0 ? "A" : "B")}{seg}", frame, true);
                }
            }
            // 윗보: 앞 위·아래 모서리를 깎은 강철 보 + 육각 볼트 여덟. 토막의 바깥 끝만 막는다
            for (int seg = 0; seg < headSegs; seg++)
            {
                float x0 = -xo + 2f * xo * seg / headSegs, x1 = -xo + 2f * xo * (seg + 1) / headSegs;
                var asm = new ShdAsm();
                var steel = asm.Of("pkSteel");
                ShdPrism(steel, new Vector3(x0, 0f, fs * 0.15f), new Vector3(x1, 0f, fs * 0.15f), Vector3.forward * fs, Vector3.up,
                    ShdRect(0f, d, postTop, headTop, c, 2 | 4), ShdOnU(0f), seg == 0, seg == headSegs - 1);
                for (int i = 0; i < 8; i++)
                {
                    float bx = -0.84f + i * 0.24f;
                    if (bx >= x0 && bx < x1) PkBolt(steel, new Vector3(bx, (postTop + headTop) * 0.5f, fs * (0.15f + d)), Vector3.forward * fs, 0.014f, 0.008f);
                }
                asm.Build($"Frame{side}Head{seg}", frame, true);
            }
        }
        ShdStrip(frame, "FrameStripe", "Lintel");
    }

    // ---------- (d) 발전기실 미닫이 문: 레일·받침·행거·롤러·바닥 안내 턱·멈춤쇠·손잡이 ----------
    // GenDoor 로컬 (+X = 북, −X = 열리는 쪽, −Z = 발전기실 쪽. 벽 면 z −0.15, 문틀 테 앞면 −0.174). 문짝: 가운데 z −0.224 · y 1.17, 1.54 × 2.30, 모델 상자 두께 ±0.045.
    // 예전 레일은 문짝 위의 10 cm 상자였고 롤러는 그 앞면 옆에 떠 있었다. 이제는 세운 납작 레일(두께 12 mm · 높이 6 cm, 문짝 가운데 면 위)에
    // 홈 파인 롤러가 올라타고, 문짝 앞면에 볼트로 문 띠쇠(행거)가 레일 앞을 지나 롤러 축을 잡는다. 레일은 벽에서 받침 넷(예전 자리)으로 띄운다
    static void ShdSlidingHardware(SlidingDoor door)
    {
        Transform frame = door.transform, leaf = door.leaf;
        const float lw = 1.54f, lh = 2.3f, box = 0.045f, wallZ = -0.15f;
        float zc = leaf.localPosition.z, yc = leaf.localPosition.y, slide = door.slideDistance;
        float top = yc + lh * 0.5f;                                   // 문짝 윗면 2.32
        float railBot = top + 0.035f, railTop = railBot + 0.06f, railMid = (railBot + railTop) * 0.5f; // 2.355..2.415
        float x0 = -slide - lw * 0.5f - 0.1f, x1 = lw * 0.5f + 0.1f;  // −2.42..0.87 (남쪽 끝은 벽 속 7 cm)
        bool model = leaf.Find("Tripo_shelter_sliding_door_01") != null;
        float face = model ? box : 0.03f;                             // 문짝 가운데 면에서 발전기실 쪽 겉면까지 (모델 상자 앞면 / 예전 강판 면)
        Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        // 레일 + 닫힘 쪽 끝 멈춤 턱 (닫힌 롤러 끝 x 0.615에서 3 cm)
        var rail = new ShdAsm();
        var rs = rail.Of("pkSteel");
        PkBox(rs, new Vector3((x0 + x1) * 0.5f, railMid, zc), Quaternion.identity, new Vector3(x1 - x0, railTop - railBot, 0.012f));
        PkBox(rs, new Vector3(lw * 0.5f - 0.115f, railTop + 0.015f, zc), Quaternion.identity, new Vector3(0.02f, 0.03f, 0.024f));
        rail.Build("DoorRail", frame, true);
        // 받침 넷: 벽 속 1 cm에서 레일 뒷면까지의 둥근 띄움쇠 + 벽 쪽 테 + 레일 앞면의 볼트 머리 (롤러 밑 2.409보다 낮다)
        float railLen = lw + slide + 0.2f;
        for (int i = 0; i < 4; i++)
        {
            float x = -slide * 0.5f - railLen * 0.5f + 0.15f + i * (railLen - 0.3f) / 3f;
            var st = new ShdAsm();
            var sb = st.Of("pkConduit");
            float reach = (wallZ + 0.01f) - (zc + 0.006f);
            PkLathe(sb, new Vector3(x, railMid, wallZ + 0.01f), -Z, new[]
            {
                new Vector2(0.034f, 0.01f), new Vector2(0.034f, 0.015f), new Vector2(0.031f, 0.017f), new Vector2(0.016f, 0.017f), new Vector2(0.016f, reach),
            }, 16);
            PkBolt(sb, new Vector3(x, railMid, zc - 0.006f), -Z, 0.013f, 0.008f);
            st.Build("RailStandoff", frame, true);
        }
        // 바닥 안내 턱 (벽 쪽): 모델 상자의 벽 쪽 면(zc + 0.045)에서 1 mm 띄운다. 위 앞 모서리를 깎는다
        var guide = new ShdAsm();
        ShdPrism(guide.Of("pkConduit"), new Vector3(x0 + 0.05f, 0f, 0f), new Vector3(x1 - 0.05f, 0f, 0f), Z, Y,
            ShdRect(zc + box + 0.001f, wallZ - 0.007f, 0f, 0.03f, 0.006f, 8), ShdOnW(0f));
        guide.Build("DoorGuide", frame, true);
        // 멈춤쇠 (남쪽 벽 x −2.35): 받침판 + 둥근 완충쇠. 앞 끝 x −2.332 (열린 문짝 끝 −2.32에서 1.2 cm)
        var stop = new ShdAsm();
        var sp = stop.Of("pkConduit");
        float wallX = -slide - lw * 0.5f - 0.03f, stopY = 1.1f;
        PkBox(sp, new Vector3(wallX - 0.001f, stopY, zc), Quaternion.identity, new Vector3(0.018f, 0.22f, 0.14f));
        PkLathe(sp, new Vector3(wallX + 0.008f, stopY, zc), X, new[] { new Vector2(0.032f, 0f), new Vector2(0.032f, 0.006f), new Vector2(0.028f, 0.01f), new Vector2(0f, 0.01f) }, 14);
        foreach (int by in new[] { -1, 1 })
            foreach (int bz in new[] { -1, 1 })
                PkBolt(sp, new Vector3(wallX + 0.008f, stopY + by * 0.085f, zc + bz * 0.05f), X, 0.009f, 0.005f);
        stop.Build("DoorStop", frame, true);

        // --- 문짝과 함께 움직이는 것 (문짝 로컬: 가운데 원점, −Z = 발전기실 쪽). 예전 손잡이·받침·걸이·롤러의 겉모습은 뗀다 (벽 쪽 손잡이는 문틀을 파고들었다) ---
        var oldLook = new List<Transform>();
        foreach (Transform ch in leaf)
            if (ch.name == "Handle" || ch.name == "HandlePost" || ch.name == "Hanger" || ch.name == "Roller") oldLook.Add(ch);
        float zf = -(face + 0.004f);                       // 띠쇠 앞면
        float sink = model ? -0.01f : -0.02f;              // 띠쇠 뒷면: 문짝 속 (모델의 발전기실 쪽 면은 z −0.019..−0.028로 들어가 있다: q2 판을 잰 값)
        float axleY = railTop - yc + 0.039f;               // 롤러 축 높이: 홈 바닥(반지름 3.9 cm)이 레일 윗면에 얹힌다
        foreach (float hx in new[] { -lw * 0.5f + 0.2f, lw * 0.5f - 0.2f })
        {
            var h = new ShdAsm();
            var hb = h.Of("pkSteel");
            // 띠쇠 아랫부분 (문짝 면에 붙는다. 뒤는 문짝 속: 모델 면이 상자 앞면보다 들어가 있어도 뜨지 않는다) + 볼트 둘
            PkBox(hb, new Vector3(hx, lh * 0.5f - 0.11f, (zf + sink) * 0.5f), Quaternion.identity, new Vector3(0.05f, 0.22f, sink - zf));
            foreach (float boltY in new[] { lh * 0.5f - 0.17f, lh * 0.5f - 0.06f }) PkBolt(hb, new Vector3(hx, boltY, zf), -Z, 0.011f, 0.007f);
            // 문짝 위로 올라가는 얇은 띠쇠 (두께 8 mm, 끝은 깎는다)
            ShdPrism(hb, new Vector3(0f, 0f, zf), new Vector3(0f, 0f, zf + 0.008f), X, Y, new[]
            {
                new Vector2(hx - 0.025f, lh * 0.5f), new Vector2(hx + 0.025f, lh * 0.5f), new Vector2(hx + 0.025f, axleY + 0.016f),
                new Vector2(hx + 0.012f, axleY + 0.034f), new Vector2(hx - 0.012f, axleY + 0.034f), new Vector2(hx - 0.025f, axleY + 0.016f),
            }, ShdOnW(lh * 0.5f));
            // 홈 파인 롤러 (레일 두께 12 mm가 14 mm 홈에 들어간다), 축, 띄움 통, 앞 너트
            PkLathe(hb, new Vector3(hx, axleY, -0.015f), Z, new[]
            {
                new Vector2(0.01f, 0f), new Vector2(0.045f, 0f), new Vector2(0.045f, 0.006f), new Vector2(0.039f, 0.008f),
                new Vector2(0.039f, 0.022f), new Vector2(0.045f, 0.024f), new Vector2(0.045f, 0.03f), new Vector2(0.01f, 0.03f),
            }, 20);
            PkTube(hb, new[] { new Vector3(hx, axleY, zf + 0.004f), new Vector3(hx, axleY, 0.021f) }, 0.01f, 10, false, true);
            PkLathe(hb, new Vector3(hx, axleY, zf + 0.008f), Z, new[] { new Vector2(0.014f, 0f), new Vector2(0.014f, -0.015f - (zf + 0.008f)) }, 10);
            PkBolt(hb, new Vector3(hx, axleY, zf), -Z, 0.015f, 0.009f);
            h.Build("Hanger", leaf, false); // 이름 Hanger·Handle: Tripo 쪽(TsDoor)이 남기는 이름이라 부르는 차례가 바뀌어도 지워지지 않는다
        }
        // 당김 손잡이 (발전기실 쪽, 예전 자리 x +0.61 · y −0.21..+0.11): 굽은 둥근 막대 한 줄 + 밑동 둘 (밑동은 문짝 속 2 cm에서 나온다)
        var pull = new ShdAsm();
        var pb = pull.Of("pkConduit");
        float hxp = lw * 0.5f - 0.16f, zin = model ? -0.01f : -(face - 0.02f), zout = -(face + 0.04f); // 밑동은 문짝 속에서 나온다 (모델·예전 문짝 모두 z −0.01)
        PkTube(pb, PkPath(new[] { new Vector3(hxp, -0.19f, zin), new Vector3(hxp, -0.19f, zout), new Vector3(hxp, 0.09f, zout), new Vector3(hxp, 0.09f, zin) }, 0.022f), 0.012f, 10);
        foreach (float baseY in new[] { -0.19f, 0.09f })
            PkLathe(pb, new Vector3(hxp, baseY, zin), -Z, new[] { new Vector2(0.022f, 0f), new Vector2(0.022f, face + zin + 0.006f), new Vector2(0.018f, face + zin + 0.01f), new Vector2(0.012f, face + zin + 0.01f) }, 12); // 밑동 끝은 상자 앞면에서 1 cm
        pull.Build("Handle", leaf, false);

        foreach (var o in oldLook) if (PkStripLook(o)) kShdStripped++;
        ShdRivets(leaf, "LeafRivets");
        ShdStrip(frame, "Rail", "RailMount", "Guide", "Stop");
    }

    // 문짝에 아직 겉모습이 남은 공 모양 리벳(Rivet)을 낮은 둥근 머리 메시 하나로 바꾼다 (자리·크기는 예전 공에서 읽는다).
    // 문짝이 Tripo 모델이면 리벳은 이미 떼어져 있어 아무 일도 하지 않는다
    static void ShdRivets(Transform leaf, string name)
    {
        var old = new List<Transform>();
        foreach (Transform c in leaf)
            if (c.name == "Rivet" && c.GetComponent<MeshRenderer>() != null) old.Add(c);
        if (old.Count == 0) return;
        var asm = new ShdAsm();
        var b = asm.Of("pkConduit");
        foreach (var r in old)
        {
            Vector3 p = r.localPosition, s = r.localScale;
            var dir = p.z < 0f ? Vector3.back : Vector3.forward;
            float rad = s.x * 0.5f, h = s.z;
            PkLathe(b, p - dir * (s.z * 0.5f), dir, new[] { new Vector2(rad, 0f), new Vector2(rad * 0.85f, h * 0.6f), new Vector2(0f, h) }, 6, true);
        }
        asm.Build(name, leaf, false);
        foreach (var r in old) if (PkStripLook(r)) kShdStripped++;
    }

    // ---------- (e) 수납장 경첩 ----------
    // 경첩 축(DoorL·DoorR) 로컬: 축이 y, 통은 예전 원통 자리(y −0.74 · 0 · +0.74, 반지름 1.6 cm · 길이 10 cm)에 마디 셋 + 핀 머리. 축과 함께 돈다.
    // 문짝에 남은 공 모양 리벳도 둥근 머리 메시로 바꾼다 (모델이면 없다)
    static void ShdStorageHinges(StorageBox store)
    {
        foreach (var hinge in new[] { store.doorL, store.doorR })
        {
            if (hinge == null) continue;
            var leaf = hinge.Find("Leaf");
            if (leaf != null) ShdLeafLeftovers(leaf, "Tripo_shelter_locker_door_01");
            var old = new List<Transform>();
            foreach (Transform c in hinge) if (c.name == "Hinge") old.Add(c);
            foreach (var o in old)
            {
                float y = o.localPosition.y;
                var asm = new ShdAsm();
                var b = asm.Of("pkConduit");
                PkLathe(b, new Vector3(0f, y - 0.05f, 0f), Vector3.up, new[]
                {
                    new Vector2(0f, 0f), new Vector2(0.016f, 0f), new Vector2(0.016f, 0.03f), new Vector2(0.0135f, 0.032f), new Vector2(0.0135f, 0.034f), new Vector2(0.016f, 0.036f),
                    new Vector2(0.016f, 0.064f), new Vector2(0.0135f, 0.066f), new Vector2(0.0135f, 0.068f), new Vector2(0.016f, 0.07f), new Vector2(0.016f, 0.1f), new Vector2(0f, 0.1f),
                }, 10);
                foreach (int e in new[] { -1, 1 })
                    PkLathe(b, new Vector3(0f, y + e * 0.05f, 0f), Vector3.up * e, new[] { new Vector2(0.009f, 0f), new Vector2(0.009f, 0.004f), new Vector2(0.005f, 0.006f), new Vector2(0f, 0.006f) }, 10);
                asm.Build("HingeBarrel", hinge, false);
                if (PkStripLook(o)) kShdStripped++;
            }
            if (leaf != null) ShdRivets(leaf, "LeafRivets");
        }
    }
}
