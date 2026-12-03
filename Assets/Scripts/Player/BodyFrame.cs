using UnityEngine;

// 1인칭 몸과 카메라가 함께 쓰는 머리 계산 (12-03 '몸 하나로 합치기').
// 카메라 방향은 지금처럼 마우스로만 정하고, 카메라 자리(눈)는 몸 머리의 눈 자리에 둔다:
// 고개를 숙이면 머리는 목을 축으로 HeadPitch만큼만 숙이고(나머지는 눈을 굴리는 셈), 그만큼 눈이 아래·앞으로 움직인다 (PivotTravel).
// PivotOn을 끄면 지금까지와 똑같은 카메라 자리가 된다
public static class BodyFrame
{
    public static bool PivotOn = true;           // 끄면 고개를 숙여도 카메라 자리가 그대로 (12-03 이전과 같다)
    public static float HeadGain = 0.5f;         // 시선 각도 중 머리가 숙이는 몫
    public static float HeadDownMax = 38f;       // 머리를 숙이는 최대 각도 (도). 많이 숙일수록 목이 눈보다 뒤로 가서 가슴에 가리지 않고 발이 보인다
    public static float HeadUpMax = 15f;         // 머리를 드는 최대 각도 (도)
    // 목에서 눈까지 (몸 기준: 위, 앞). PlayerShadowBody의 eyeToNeck(0,-0.12,-0.1)을 뒤집은 것
    public static readonly Vector3 NeckToEye = new Vector3(0f, 0.12f, 0.1f);

    // 바닥을 내려다보면 엉덩이를 뒤로 빼서 가슴이 눈 밑을 가리지 않게 한다 (m, 35도부터 80도까지 서서히). 발은 그대로 디딘다
    public static float LookDownPush = 0.14f;
    public static float BackPush(float pitch) => LookDownPush * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(35f, 80f, pitch));

    // 머리가 숙이는 각도 (아래가 +)
    public static float HeadPitch(float pitch) => Mathf.Clamp(pitch * HeadGain, -HeadUpMax, HeadDownMax);

    // 고개를 숙이거나 들 때 눈이 움직이는 양 (몸 기준). 85도 아래를 보면 약 4 cm 아래, 3.5 cm 앞
    public static Vector3 PivotTravel(float pitch)
    {
        if (!PivotOn) return Vector3.zero;
        return Quaternion.Euler(HeadPitch(pitch), 0, 0) * NeckToEye - NeckToEye;
    }
}
