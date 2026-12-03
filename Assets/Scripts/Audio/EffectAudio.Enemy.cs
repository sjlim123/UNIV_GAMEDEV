using UnityEngine;

// 몹·전투·상호작용 녹음 (12-03, Higgsfield Seed Audio로 만든 224개): Resources/Audio/<폴더>/<이름>_<0~3>.wav 중 하나를 바로 앞 것과 다르게 고른다.
//  Enemy/    몹 목소리 — <종류>_<소리> (종류: soldier 감염된 군인, ranged 원거리, giant 거대, raider 약탈자,
//            fireboss·chiefboss·techboss 102동 보스, zombie 기본 감염자(죽음·킁킁만), dog 들개)
//  Action/   몹 행동·전투 — 발 끌기, 보스 발걸음, 내려찍기, 돌진, 낚아채기, 장비 떨어짐, 물어뜯기, 시체 타격, 처치 쿵, 물건 떨어짐 등
//  Interact/ 상호작용·플레이어·환경 — 보관함, 줍기, 장비, 손전등, 침대, 상인, 트럭, 보스 등장, 플레이어 아픔, 날씨 반복음 등
// 녹음이 없으면 null을 돌려준다 (부르는 쪽이 예전 소리로 대신한다)
public static partial class EffectAudio
{
    const string EnemyFolder = "Audio/Enemy/", ActionFolder = "Audio/Action/", InteractFolder = "Audio/Interact/";

    // 몹 종류의 목소리 이름 앞부분 (기본 감염자는 zombie: 죽음·킁킁만 따로 있고 나머지는 Audio/Zombie의 예전 녹음)
    public static string VoicePrefix(ZombieKind kind)
    {
        switch (kind)
        {
            case ZombieKind.Leather: return "soldier";
            case ZombieKind.Ranged: return "ranged";
            case ZombieKind.Heavy: return "giant";
            case ZombieKind.Raider: return "raider";
            case ZombieKind.BossFire: return "fireboss";
            case ZombieKind.BossChief: return "chiefboss";
            case ZombieKind.BossTech: return "techboss";
            default: return "zombie";
        }
    }

    // ev: groan 평소 신음, alert 발견, roar 포효(거대·보스), attack 덤빌 때, windup 휘두르기 준비, hurt 맞음, death 죽음,
    //     idle 평소 중얼거림(약탈자), suspicious 수상한 소리(약탈자), sniff 킁킁(기본 감염자)
    public static AudioClip EnemyVoice(ZombieKind kind, string ev) => Recorded(EnemyFolder, VoicePrefix(kind) + "_" + ev);

    // 들개: step 발소리, pant 헐떡임(반복), snap 이빨 딱, death 죽음, whimper 낑낑
    public static AudioClip Dog(string ev) => Recorded(EnemyFolder, "dog_" + ev);

    public static AudioClip Action(string key) => Recorded(ActionFolder, key);

    public static AudioClip Interact(string key) => Recorded(InteractFolder, key);
}
