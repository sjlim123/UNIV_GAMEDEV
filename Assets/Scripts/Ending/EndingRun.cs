using UnityEngine;

// 엔딩 두 갈래 (2026-12-04, 사용자 "인트로처럼 코드로 먼저 만들고 다듬는다"):
// Escape = 100일 안에 트럭을 고쳐 탈출 (탈출 성공), Fail = 100일이 지나도록 탈출하지 못함 (탈출 실패)
public enum EndingKind { Escape, Fail }

// 지금 엔딩이 진행 중인가 (GameManager.BeginEnding이 켜고, 메인 메뉴가 열리면 끈다).
// 탈출 실패는 도시(City 씬)를 엔딩 무대로 다시 연다: 그때 CityDirector가 좀비·전리품·날씨·잡상인·안내를 만들지 않게 이 값을 본다
public static class EndingRun
{
    public static bool Active;
    public static EndingKind Kind;
    public static int Day;          // 엔딩을 맞은 날 (State.Turn)
    public static bool Skipped;     // 사용자가 Esc로 연출을 건너뛰었다 (트럭 타기 도중이면 도시 연출도 건너뛴다)

    public static void Clear()
    {
        Active = false;
        Skipped = false;
    }

    // 엔딩 연출 중 Esc: 건너뛰기 (일시정지 창은 열리지 않는다 — IsTransitioning 중에는 UIManager가 키를 받지 않는다)
    public static bool SkipPressed()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && kb.escapeKey.wasPressedThisFrame;
    }

    // 발밑 땅 높이 (트럭·감염자·카메라가 쓴다). 위에서 아래로 쏘아 처음 맞는 면. 못 찾으면 fallback
    public static float GroundY(Vector3 at, float fallback, float from = 2.5f, float depth = 6f)
    {
        if (Physics.Raycast(new Vector3(at.x, at.y + from, at.z), Vector3.down, out var hit, from + depth, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return fallback;
    }
}
