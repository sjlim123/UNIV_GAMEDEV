// 붓으로 써지는 글 (시작 화면 'Bunker Lab', UI 세션 2026-12-04). RawImage에 시간 지도 그림을 붙여 쓴다.
// 그림(BunkerLab_WriteOn.png, 선형·밉맵 없음): R·G = 붓이 그 픽셀에 닿는 시각 0~1 (상위·하위 바이트),
// B = 글자 덮임을 넓게 흐린 것(장미색 번짐), A = 글자 덮임. 그림은 Docs/UI개편_미리보기/8_시작_필기/_도구/make_writeon.py로 만든다.
// _Progress(0 → 1.02)가 시각을 지난 픽셀만 보인다. 막 지나간 자리는 젖은 듯 살짝 밝고, 뒤에서 장미색 먹이 늦게 번진다(_Bleed 0~1).
// 그 밖은 UI/Default와 같다 (꼭짓점 색의 알파, 스텐실·RectMask2D 자르기)
Shader "BunkerLab/UIWriteOn"
{
    Properties
    {
        [PerRendererData] _MainTex ("Time map", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Ink ("Ink", Color) = (0.86, 0.84, 0.80, 1)
        _Rose ("Rose bleed", Color) = (0.55, 0.10, 0.14, 1)
        _Progress ("Progress", Float) = 1.02
        _Soft ("Edge softness", Float) = 0.012
        _Bleed ("Bleed", Float) = 1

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _Ink;
            fixed4 _Rose;
            float4 _ClipRect;
            float _Progress;
            float _Soft;
            float _Bleed;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float4 s = tex2D(_MainTex, IN.texcoord);
                // 16비트 시각 (상위 바이트 + 하위 바이트). 이웃끼리 섞여도 오차는 상위 한 칸(1/256) 안
                float t = (s.r * 65280.0 + s.g * 255.0) / 65535.0;
                float d = _Progress - t;

                float ia = smoothstep(0.0, _Soft, d) * s.a;               // 붓이 지나간 글자
                float wet = smoothstep(0.0, 0.06, d);                     // 막 지나간 자리는 아직 젖어 밝다
                float3 ink = _Ink.rgb + (1.0 - wet) * 0.12;
                float ba = saturate(smoothstep(0.0, 0.3, d) * s.b * 1.6) * 0.5 * _Bleed; // 늦게 번지는 장미색 먹

                float a = ia + ba * (1.0 - ia);
                float3 c = (ink * ia + _Rose.rgb * ba * (1.0 - ia)) / max(a, 1e-4);
                half4 color = half4(c * IN.color.rgb, a * IN.color.a);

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
