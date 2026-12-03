// [2026-12-01 신규] 최종 보스방 황금 고리 가운데 별에서 뻗는 빛줄기 파티클용 — 텍스처 × 파티클 색 × HDR 색, 더하기
//  텍스처 T_FB_CrownRay: 흰색, 알파 = 밝기 (왼쪽 절반은 비어 있어서 파티클 가운데에서 줄기가 시작됨)
//  파티클 색의 알파 = 나타남 · 사라짐 (Color over Lifetime)
//  [2026-12-01] 끝으로 갈수록 넓어지는 모양: 시작(별 쪽) 두께 = _StartWidth, 끝 = 1 (파티클 두께 전체)
//               텍스처 세로 좌표를 시작 쪽에서는 좁게 눌러 읽음 → 텍스처 하나로 쐐기 모양
//               (파티클이 나오면서 두께 자체가 커지는 건 Size over Lifetime 의 Y 곡선)
Shader "EventHorizon/FBCrownRay"
{
    Properties
    {
        _MainTex ("빛줄기 텍스처", 2D) = "white" {}
        [HDR] _TintColor ("빛줄기 색 (HDR)", Color) = (2.6, 2.0, 1.15, 1)
        _Brightness ("밝기", Float) = 1
        _StartWidth ("별 쪽 두께 (끝 두께 = 1)", Range(0.02, 1)) = 0.12
        _SpreadCurve ("넓어지는 곡선 (1 = 곧게, 작을수록 빨리 넓어짐)", Range(0.2, 3)) = 0.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        Blend One One

        Pass
        {
            Name "FBCrownRay"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _TintColor;
                float _Brightness, _StartWidth, _SpreadCurve;
            CBUFFER_END

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                o.color = i.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float s = saturate((i.uv.x - 0.5) * 2.0);                              // 별 0 → 끝 1
                float wm = lerp(_StartWidth, 1.0, pow(s, _SpreadCurve));               // 이 자리의 두께
                float2 uv = float2(i.uv.x, 0.5 + (i.uv.y - 0.5) / wm);
                half inside = step(abs(uv.y - 0.5), 0.5);
                half4 t = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, saturate(uv), ddx(i.uv), ddy(i.uv)) * inside;
                half k = t.a * i.color.a * _Brightness;
                return half4(_TintColor.rgb * i.color.rgb * k, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
