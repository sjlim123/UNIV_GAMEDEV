using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 소지품 창 왼쪽의 캐릭터 (사용자 12-05, 배틀그라운드 소지품 화면 참고 "인벤토리에 캐릭터를 렌더링, 왼쪽으로").
// 세상 아래 먼 곳(InvStagePos)에 무대를 두고 탐험 차림 플레이어 몸(CutsceneActor variant 1 = Tripo player_survivor_02)을
// 서서 숨 쉬는 자세로 세운 뒤, 전용 카메라가 그 레이어(InvPreviewLayer)만 투명 바탕의 렌더 텍스처로 찍어 RawImage로 보여 준다.
// 무대에는 따뜻한 정면 빛·옅은 보조 빛·장미색 뒷빛을 따로 둔다 (세상 빛은 1500 m 위라 닿지 않는다). 창이 열려 있을 때만 켠다.
// 가방을 메면 등에 가방, 방한 외투를 외투 칸에 입으면 외투 무늬(PlayerCoatLook이 있으면). 그림을 끌면 돌려 볼 수 있다.
// 선 자세에 생기를 준다 (숨쉬기·몸무게 옮기기·천천히 둘러보기: CutsceneActor.Life, 12-06)
public partial class UIManager
{
    const int InvPreviewLayer = 30;                                      // 이 게임에서 쓰지 않는 레이어 (TagManager 30번 비어 있음)
    static readonly Vector3 InvStagePos = new Vector3(0f, -1500f, 0f);
    const float InvPreviewW = 290f, InvPreviewH = 534f;                  // 창 안에서의 크기 (1080p 기준)
    const float InvDefaultYaw = 16f;                                     // 처음 보이는 각도: 0이 정면 (몸이 +z를 보고 카메라가 +z에 있다), 조금 비켜 선다

    GameObject invStage;
    CutsceneActor invActor;
    Camera invCam;
    RenderTexture invRT;
    float invYaw = InvDefaultYaw;
    string invDressKey;

    // 무대를 처음 한 번 짓는다 (창을 처음 열 때)
    void EnsureInvStage()
    {
        if (invStage != null) return;
        invStage = new GameObject("InventoryStage");
        invStage.transform.SetParent(transform, false);
        invStage.transform.position = InvStagePos;

        var a = new GameObject("Actor");
        a.transform.SetParent(invStage.transform, false);
        invActor = a.AddComponent<CutsceneActor>();
        invActor.Build(null, 1);                       // 1 = 방독면 탐험 차림 (1인칭 팔·그림자 몸과 같은 모델)
        invActor.Set(CutsceneActor.Mode.Stand, 0.01f);
        invActor.Life = 1f; // 살아 있는 선 자세: 숨쉬기·몸무게 옮기기·천천히 둘러보기 (12-06, CutsceneActor.Alive)
        invActor.Tick(0.05f); // 처음 찍히는 프레임부터 선 자세 (Build는 앉은 자세로 시작한다)

        invRT = new RenderTexture(580, 1068, 24, RenderTextureFormat.ARGB32) { name = "InventoryPreview", antiAliasing = 4 };
        var cg = new GameObject("Camera");
        cg.transform.SetParent(invStage.transform, false);
        cg.transform.localPosition = new Vector3(0f, 0.98f, 3.95f);
        cg.transform.LookAt(InvStagePos + new Vector3(0f, 0.9f, 0f));
        invCam = cg.AddComponent<Camera>();
        invCam.fieldOfView = 30f;
        invCam.nearClipPlane = 0.1f;
        invCam.farClipPlane = 12f;
        invCam.clearFlags = CameraClearFlags.SolidColor;
        invCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        invCam.cullingMask = 1 << InvPreviewLayer;
        invCam.allowHDR = false;                       // HDR 중간 버퍼는 알파를 잃는다 (바탕이 투명해야 창 위에 캐릭터만 뜬다)
        invCam.allowMSAA = true;
        invCam.depth = -50;
        invCam.targetTexture = invRT;
        invCam.enabled = false;
        var data = invCam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;

        InvStageLight("Key", new Vector3(-1.3f, 2.0f, 1.8f), new Color(1f, 0.84f, 0.66f), 7f);
        InvStageLight("Fill", new Vector3(1.7f, 1.2f, 1.6f), new Color(0.7f, 0.76f, 0.86f), 1.6f);
        InvStageLight("Rim", new Vector3(0.9f, 1.9f, -1.5f), new Color(1f, 0.45f, 0.45f), 6f);

        SetLayerDeep(invStage.transform, InvPreviewLayer);
        invStage.SetActive(false);
    }

    void InvStageLight(string name, Vector3 local, Color color, float intensity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(invStage.transform, false);
        go.transform.localPosition = local;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 7f;
        l.color = color;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.ForcePixel;
    }

    static void SetLayerDeep(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayerDeep(c, layer);
        var r = t.GetComponent<Renderer>();
        if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // 창을 열 때: 무대를 켜고, 게임 카메라들이 무대 레이어를 찍지 않게 한다
    void ShowInvStage()
    {
        EnsureInvStage();
        foreach (var c in Camera.allCameras)
            if (c != invCam) c.cullingMask &= ~(1 << InvPreviewLayer);
        invStage.SetActive(true);
        invCam.enabled = true;
        invDressKey = null;
        DressInvActor(GameManager.Instance.State);
    }

    // UIManager.OnDestroy에서: 렌더 텍스처를 놓는다
    void ReleaseInvStage()
    {
        if (invRT != null) { invRT.Release(); Destroy(invRT); invRT = null; }
    }

    void HideInvStage()
    {
        if (invCam != null) invCam.enabled = false;
        if (invStage != null) invStage.SetActive(false);
    }

    // 가방·외투를 지금 차림에 맞춘다 (바뀌었을 때만)
    void DressInvActor(GameState s)
    {
        if (invActor == null || s == null) return;
        bool pack = s.EquippedBackpack != null;
        bool coat = s.WearsCoat; // 외투 칸에 입었는가 (2026-12-06 외투 칸. 전에는 소지품 개수라 2벌 이상이면 입고 벗어도 다시 입히지 않았다). 무늬는 PlayerCoatLook.Dress가 같은 값으로 정한다
        string key = pack + "|" + coat;
        if (key == invDressKey) return;
        invDressKey = key;
        invActor.SetBackpack(pack);
        // 외투 무늬: PlayerCoatLook(아이콘 세션, 12-04)이 있으면 그 규칙대로 입힌다 (없으면 그냥 둔다)
        var coatLook = Type.GetType("PlayerCoatLook");
        var dress = coatLook != null ? coatLook.GetMethod("Dress", new[] { typeof(Transform) }) : null;
        if (dress != null) dress.Invoke(null, new object[] { invActor.transform });
        SetLayerDeep(invStage.transform, InvPreviewLayer); // 새로 생긴 가방 조각도 무대 레이어로
    }

    // 창이 열려 있는 동안 매 프레임: 숨쉬기·돌리기
    void TickInvStage()
    {
        if (invActor == null || !invStage.activeSelf) return;
        invActor.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        invActor.transform.localRotation = Quaternion.Euler(0f, invYaw, 0f);
    }

    // 왼쪽 줄 위쪽의 캐릭터 그림 (RefreshInventory마다 다시 만든다. 렌더 텍스처는 그대로)
    void InvPreviewImage(RectTransform parent)
    {
        var glow = NewRect("PreviewGlow", parent).gameObject.AddComponent<Image>();
        Place(glow.rectTransform, new Vector2(0, 1), new Vector2(-30, 20), new Vector2(InvPreviewW + 60, InvPreviewH + 20));
        glow.sprite = UIStyle.Glow;
        glow.color = new Color(0.5f, 0.06f, 0.1f, 0.32f); // 캐릭터 뒤 옅은 장미색 먹
        glow.raycastTarget = false;

        var img = NewRect("Preview", parent).gameObject.AddComponent<RawImage>();
        Place(img.rectTransform, new Vector2(0, 1), new Vector2(0, -2), new Vector2(InvPreviewW, InvPreviewH));
        img.texture = invRT;
        img.raycastTarget = true;
        img.gameObject.AddComponent<InvPreviewDrag>().OnDragX = dx => invYaw -= dx * 0.45f;
        if (GameSettings.Tips)
        {
            var t = NewText(parent, "끌어서 돌려 보기", 14, TextAnchor.MiddleCenter, WithA(Dim, 0.8f));
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(0, -InvPreviewH + 22), new Vector2(InvPreviewW, 22));
        }
    }
}

// 캐릭터 그림을 좌우로 끌면 돌린다
public class InvPreviewDrag : MonoBehaviour, IDragHandler
{
    public Action<float> OnDragX;
    public void OnDrag(PointerEventData e) => OnDragX?.Invoke(e.delta.x);
}
