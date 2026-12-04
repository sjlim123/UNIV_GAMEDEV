using UnityEngine;

// 메인 메뉴 씬 전용 효과 스위치 (메인 화면 품질 작업, 2026-12-04). 씬을 만드는 코드(GameSceneBuilder.MenuQualityLight.cs)가 붙인다.
//  - 웅덩이 빗방울 무늬: PuddleFx는 날씨(Weather)가 비일 때만 _PuddleRain을 켜는데 메뉴 씬에는 Weather가 없다.
//    PuddleFx.Update가 매 프레임 0을 쓰므로, 그 뒤(LateUpdate)에 다시 1을 쓴다. PuddleFx는 고치지 않는다
//  - 전구 유리: 깜빡이는 불빛(FlickerLight)이 꺼질 때 유리의 발광도 같이 어두워진다 (재질 파일은 건드리지 않고 렌더러에만 값을 준다)
// 메뉴 씬을 떠나면 이 물체가 사라지고, PuddleFx가 다시 제 값을 쓴다
[DefaultExecutionOrder(1000)]
public class MenuSceneFx : MonoBehaviour
{
    // 웅덩이에 빗방울 무늬를 켠다
    public bool puddleRain = true;

    // 전구 불빛과 유리 (비워 두면 아무것도 하지 않는다)
    public Light bulbLight;
    public Renderer bulbGlass;
    // 불빛이 이 세기일 때 유리가 bulbEmission으로 빛난다
    public float bulbBaseIntensity = 1f;
    public Color bulbEmission = Color.black;

    static readonly int RainId = Shader.PropertyToID("_PuddleRain");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock block;

    void LateUpdate()
    {
        if (puddleRain) Shader.SetGlobalFloat(RainId, 1f);
        if (bulbLight == null || bulbGlass == null || bulbBaseIntensity <= 0f) return;
        if (block == null) block = new MaterialPropertyBlock();
        float k = bulbLight.enabled && bulbLight.gameObject.activeInHierarchy ? Mathf.Clamp(bulbLight.intensity / bulbBaseIntensity, 0f, 1.5f) : 0f;
        bulbGlass.GetPropertyBlock(block);
        block.SetColor(EmissionId, bulbEmission * k);
        bulbGlass.SetPropertyBlock(block);
    }

    void OnDisable()
    {
        if (puddleRain) Shader.SetGlobalFloat(RainId, 0f);
    }
}
