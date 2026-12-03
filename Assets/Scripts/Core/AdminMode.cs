using UnityEngine;

// 관리자 테스트 빌드 (2026-12-03): 스크립팅 정의 BUNKERLAB_ADMIN을 넣고 만든 빌드에서만 켜진다
// (빌드 스크립트의 BuildPlayerOptions.extraScriptingDefines = { "BUNKERLAB_ADMIN" }).
// 일반 빌드·에디터에서는 아래 #else 쪽만 컴파일되어 On과 네 묶음이 늘 false다: 게임 코드의 'if (AdminMode.X)' 갈래는 타지 않는다.
// 관리자 빌드에서는 네 묶음이 처음에 모두 켜져 있고, F1 창(AdminPanel)에서 하나씩 끄고 켠다.
//   Vitals     체력·스태미나·체온: 피해를 받아도 체력이 줄지 않고(죽지 않음), 스테미너·체온이 줄지 않는다
//   Upkeep     배고픔·갈증·전력: 하루가 지나도 줄지 않는다
//   Items      아이템·재료·내구도: 써도 줄지 않고, 제작·제련·발전기에 재료가 들지 않으며, 손전등 배터리·새총 돌이 줄지 않는다
//   Expedition 탐험 시간: 제한시간이 멈춰 붉은 밤이 오지 않는다
public static class AdminMode
{
#if BUNKERLAB_ADMIN
    public const bool On = true;
    public static bool Vitals { get; set; } = true;
    public static bool Upkeep { get; set; } = true;
    public static bool Items { get; set; } = true;
    public static bool Expedition { get; set; } = true;
    // F1 창이 열려 있다: UIManager.IsBlocking이 이것을 보고 커서를 풀고 이동·시점·공격을 막는다 (게임 창이 열렸을 때와 같다)
    public static bool PanelOpen { get; set; }

    // 관리자 빌드의 저장 폴더: <persistentDataPath>/admin (일반 빌드의 저장 슬롯과 섞이지 않게. SaveSystem.Dir)
    static string saveDir;
    public static string SaveDir
    {
        get
        {
            if (saveDir == null)
            {
                saveDir = System.IO.Path.Combine(Application.persistentDataPath, "admin");
                try { System.IO.Directory.CreateDirectory(saveDir); }
                catch (System.Exception e) { Debug.LogWarning("[AdminMode] 관리자 저장 폴더를 만들지 못했다: " + e.Message); }
            }
            return saveDir;
        }
    }
#else
    public const bool On = false;
    public static bool Vitals => false;
    public static bool Upkeep => false;
    public static bool Items => false;
    public static bool Expedition => false;
    public static bool PanelOpen => false;
#endif
}
