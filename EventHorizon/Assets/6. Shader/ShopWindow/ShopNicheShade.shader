// [2026-12-02 추가] 상점 책장 안쪽 그늘 — 아치 안쪽 책장 바로 앞에 그리는 "곱하기" 네모 (ShopWindowView 가 그림)
// 결과 = 뒤 색 × lerp(1, 그늘 색, 어둠). 어둠 = 바탕 + 위로 갈수록 + 아래쪽 + 양옆 가장자리 (부드러운 그라데이션)
// 아치 벽이 앞에 있어서 네모의 모서리는 벽에 가려지고 책장만 어두워진다. 값은 MaterialPropertyBlock 으로 덮어씀.
Shader "EventHorizon/ShopNicheShade"
{
    Properties
    {
        _ShadeColor ("그늘 색", Color) = (0.16, 0.12, 0.09, 1)
        _Strength ("전체 세기", Range(0, 1)) = 0.75
        _Base ("바탕 어둡게", Range(0, 1)) = 0.12
        _TopDark ("위쪽 어둡게", Range(0, 1.5)) = 0.85
        _TopStart ("위쪽 어둠 시작 높이", Range(0, 1)) = 0.35
        _BottomDark ("아래쪽 어둡게", Range(0, 1.5)) = 0.2
        _BottomEnd ("아래쪽 어둠 높이", Range(0, 1)) = 0.2
        _SideDark ("양옆 어둡게", Range(0, 1.5)) = 0.5
        _SideCurve ("양옆 어둠 퍼짐", Range(0.3, 6)) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _ShadeColor; half _Strength; half _Base; half _TopDark; half _TopStart;
            half _BottomDark; half _BottomEnd; half _SideDark; half _SideCurve;
        CBUFFER_END
        struct Attributes { float3 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 q : TEXCOORD0; };
        Varyings Vert(Attributes v)
        {
            Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS); o.q = v.positionOS.xy; return o;
        }
        half4 Frag(Varyings i) : SV_Target
        {
            float y = saturate(i.q.y * 0.5 + 0.5);
            float top = smoothstep(_TopStart, 1.0, y) * _TopDark;
            float bot = (1.0 - smoothstep(0.0, max(_BottomEnd, 0.001), y)) * _BottomDark;
            float side = pow(saturate(abs(i.q.x)), max(_SideCurve, 0.05)) * _SideDark;
            float d = saturate(_Base + top + bot + side) * _Strength;
            half3 col = lerp(half3(1, 1, 1), _ShadeColor.rgb, d);
            float n = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;   // 띠(밴딩) 완화
            col += n / 255.0;
            return half4(col, 1);
        }
        ENDHLSL
        Pass
        {
            Name "ShadeForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
