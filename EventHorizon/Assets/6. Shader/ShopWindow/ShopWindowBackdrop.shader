// [2026-12-02 추가] 상점 창밖 배경막 — 유리창 뒤 맨 끝에 그리는 큰 네모 (ShopWindowView 가 그림)
// 1스테이지(금서고) 분위기: 어두운 위쪽 → 따뜻한 아래쪽 그라데이션 + 빛 번짐 + 위에서 비스듬히 내려오는 옅은 빛줄기 (천천히 일렁임). 안개 받음.
Shader "EventHorizon/ShopWindowBackdrop"
{
    Properties
    {
        _TopColor ("위 색", Color) = (0.05, 0.06, 0.08, 1)
        _BottomColor ("아래 색", Color) = (0.17, 0.12, 0.09, 1)
        _GlowColor ("빛 색", Color) = (1, 0.76, 0.48, 1)
        _GlowPos ("빛 번짐 위치 (0~1)", Vector) = (0.5, 0.62, 0, 0)
        _GlowSize ("빛 번짐 크기", Range(0.05, 1)) = 0.3
        _GlowStrength ("빛 번짐 세기", Range(0, 3)) = 0.7
        _ShaftStrength ("빛줄기 세기", Range(0, 2)) = 0.3
        _ShaftCount ("빛줄기 개수", Range(1, 12)) = 5
        _ShaftTilt ("빛줄기 기울기", Range(-1, 1)) = 0.18
        _Brightness ("밝기", Range(0, 3)) = 1
        _FogAmount ("안개 받는 정도", Range(0, 1)) = 0   // [2026-12-02 3차] 배경막은 색을 그대로 보이게 기본 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _TopColor; half4 _BottomColor; half4 _GlowColor; float4 _GlowPos; half _GlowSize; half _GlowStrength;
            half _ShaftStrength; half _ShaftCount; half _ShaftTilt; half _Brightness; half _FogAmount;
        CBUFFER_END
        struct Attributes { float3 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
        Varyings Vert(Attributes v)
        {
            Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS); o.uv = v.positionOS.xy * 0.5 + 0.5;
            o.fog = ComputeFogFactor(o.positionCS.z); return o;
        }
        half4 Frag(Varyings i) : SV_Target
        {
            float2 uv = i.uv;
            half3 col = lerp(_BottomColor.rgb, _TopColor.rgb, smoothstep(0.0, 1.0, uv.y));
            float2 d = (uv - _GlowPos.xy) * float2(1.4, 1.0);
            float g = exp(-dot(d, d) / max(_GlowSize * _GlowSize, 0.0005));
            col += _GlowColor.rgb * g * _GlowStrength;
            float x = uv.x + (1.0 - uv.y) * _ShaftTilt;
            float s = sin(x * _ShaftCount * 6.2831853 + _Time.y * 0.15) * 0.5 + 0.5;
            s = pow(s, 6.0) * (0.75 + 0.25 * sin(x * 3.1 + _Time.y * 0.07));
            col += _GlowColor.rgb * s * _ShaftStrength * smoothstep(0.05, 0.95, uv.y) * 0.5;
            col *= _Brightness;
            float n = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
            col += n / 255.0;
            col = lerp(col, MixFog(col, i.fog), _FogAmount);   // [2026-12-02 3차]
            return half4(max(col, 0), 1);
        }
        ENDHLSL
        Pass
        {
            Name "BackdropForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            ENDHLSL
        }
    }
}
