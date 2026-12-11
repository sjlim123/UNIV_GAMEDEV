using UnityEngine;

// 도시 잡상인 NPC를 Tripo 모델로 (2026-12-11, 임성진 "잡상인 모델링까지만 트리포로 바로 적용합시다").
// 모델: Resources/NPC/npc_merchant_01.prefab (편집기 'Tripo 품질별 판·재질·프리팹 만들기 (도시 잡상인)', GameSceneBuilder.TripoMerchant.cs).
// 뼈 없는 정적 메시라 몸 전체를 몸통 관절(Body, 두 발 사이 바닥) 아래에 얹는다: CharacterFigure가 숨쉬듯 아주 조금 흔든다.
// 좌표는 Blender 점검에서 잰 값 (Docs/맵모델링_미리보기/27_잡상인/블렌더_점검/00_점검표.png): 키 1.78 m, 앞 = +Z, 원점 = 두 발 사이 바닥.
// 등불은 캐릭터 왼쪽(-X) 배낭 아래에 매달려 있다 (예전 코드 잡상인은 오른쪽). 유리가 불투명한 메시라 빛나는 유리 껍질을 살짝 크게 덮어 켠 등불로 보이게 하고,
// 불빛(CharacterFigure가 rig.Lantern에 단다)은 유리 바깥쪽에 둔다. 프리팹이 없으면 false → 예전 코드 잡상인(Merchant)
public static partial class CharacterModels
{
    public static bool UseTripoMerchant = true;
    const string TripoMerchantRes = "NPC/npc_merchant_01";
    static GameObject tripoMerchantPrefab;
    static bool tripoMerchantLoaded;

    static readonly Vector3 MerchantHead = new Vector3(0f, 1.58f, 0.04f);              // 머리 가운데 (Trader가 혼잣말 소리를 내는 곳)
    static readonly Vector3 MerchantLanternGlass = new Vector3(-0.333f, 0.888f, -0.188f); // 등불 유리 가운데 (Q3 메시에서 잼: 유리 y 0.85~0.93, 반지름 4~4.5 cm)
    static readonly Vector3 MerchantLanternLight = new Vector3(-0.40f, 0.89f, -0.16f);    // 불빛: 유리 바깥쪽 (몸·배낭에 갇히지 않게)

    static bool TripoMerchant(Builder b)
    {
        if (!UseTripoMerchant) return false;
        if (!tripoMerchantLoaded)
        {
            tripoMerchantLoaded = true;
            tripoMerchantPrefab = Resources.Load<GameObject>(TripoMerchantRes);
        }
        if (tripoMerchantPrefab == null) return false;
        var rig = b.Rig;
        rig.Body = b.Joint("Body", rig.Model, Vector3.zero); // 두 발 사이 바닥: 흔들려도 발이 미끄러지지 않는다
        var inst = Object.Instantiate(tripoMerchantPrefab, rig.Body, false);
        inst.name = "Tripo_npc_merchant_01";
        inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
        rig.Head = b.Joint("Head", rig.Body, MerchantHead);
        rig.BodyY = 0f;

        // 등불: 불빛 자리 관절 + 유리 위에 빛나는 껍질 (예전 코드 등불 유리와 같은 색)
        var lantern = b.Joint("Lantern", rig.Body, MerchantLanternLight);
        b.Part(lantern, Ell("merchantLanternGlowTripo", MerchantGlowR.x, MerchantGlowR.y, MerchantGlowR.z), ProcTex.Glow(Hex("ffcf7a"), new Color(2.4f, 1.5f, 0.6f)),
            MerchantLanternGlass - MerchantLanternLight, null, null, false);
        rig.Lantern = lantern;
        return true;
    }

    static readonly Vector3 MerchantGlowR = new Vector3(0.047f, 0.042f, 0.047f); // 빛나는 유리 껍질 반지름 (유리보다 조금 크게)
}
