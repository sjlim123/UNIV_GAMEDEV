// 거친 결로 나타나는 글 (UI 개편 1, 2026-12-03): uGUI 글(Text)이 왼쪽부터 거친 알갱이 결로 채워지며 나타난다 (참고 영상 '해변 도시 건설 부지').
// 픽셀마다 '나타나는 문턱' = 0.62 × (글 왼쪽 끝 → 오른쪽 끝 0~1) + 0.38 × (잔 결 노이즈). _Reveal이 문턱을 넘으면 보인다 (-0.1 = 안 보임, 1.1 = 다 보임).
// 글의 가로 범위(_RevealX: 왼쪽 x, 오른쪽 x)는 화면 픽셀로 UIManager.GrainText가 넣는다. 셰이더는 화면 픽셀을 클립 좌표에서 구한다
// (캔버스 배치에서 오브젝트→월드 행렬이 캔버스 기준이라 월드 좌표를 쓰면 글 왼쪽→오른쪽이 맞지 않았다, 2026-12-03 촬영에서 확인).
// 그 밖은 UI/Default와 같다 (글꼴 텍스처의 알파 × 꼭짓점 색, 스텐실·RectMask2D 자르기)
Shader "BunkerLab/UIGrainText"
{
    Properties
    {
        [PerRendererData] _MainTex ("Font Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _GrainTex ("Grain (R)", 2D) = "gray" {}
        _GrainScale ("Grain texel size (px)", Float) = 1.8
        _Reveal ("Reveal", Float) = 1.1
        _RevealX ("Reveal X range (px)", Vector) = (0, 1, 0, 0)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float2 pixel : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _GrainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float _GrainScale;
            float _Reveal;
            float4 _RevealX;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.pixel = (OUT.vertex.xy / OUT.vertex.w * 0.5 + 0.5) * _ScreenParams.xy; // 화면 픽셀 (위아래가 뒤집혀도 가로는 같다)
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                float xn = saturate((IN.pixel.x - _RevealX.x) / max(1.0, _RevealX.y - _RevealX.x));
                float grain = tex2D(_GrainTex, IN.pixel / (_GrainScale * 128.0)).r;
                float th = 0.62 * xn + 0.38 * grain;
                color.a *= saturate((_Reveal - th) / 0.07 + 0.5);

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
