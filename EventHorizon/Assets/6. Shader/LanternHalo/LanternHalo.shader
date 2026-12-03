// 랜턴 헤일로(후광 링) — 카메라를 향해 서 있는 네모 한 장에 "링 + 안쪽 번짐 + 중심 빛번짐"을 그린다 [2026-11-30 추가]
// ShopLanternFx 스크립트가 메쉬를 만들어 그리고, 값은 MaterialPropertyBlock 으로 덮어쓴다 (재질 파일은 바뀌지 않음).
// 더하기(Additive) 방식이라 어두운 배경 위에 빛만 얹는다.
//  - 길이 값은 전부 "월드 단위" (_Extent = 네모의 반쪽 크기)
//  - 링 : 반지름 _RingRadius, 두께 _RingWidth. 안쪽 / 바깥 경계의 부드러움을 따로 정함 (0 = 또렷, 1 = 아주 부드럽게)
//         부드러움을 바꿔도 링의 밝기는 그대로 (가장 밝은 곳 기준으로 맞춤)
//  - 안쪽 번짐 : 링 안쪽을 채우는 아주 옅은 빛 (_HazeIntensity)
//  - 중심 빛번짐 : 랜턴 바로 둘레의 부드러운 빛 (_CoreSize, _CoreIntensity)
Shader "EventHorizon/LanternHalo"
{
    Properties
    {
        _ColorInner ("링 안쪽 색", Color) = (1, 0.72, 0.38, 1)
        _ColorOuter ("링 바깥쪽 색", Color) = (1, 0.88, 0.62, 1)
        _ColorGlow ("번짐 색", Color) = (1, 0.85, 0.5, 1)
        _RingRadius ("링 반지름", Float) = 1.5
        _RingWidth ("링 두께", Float) = 0.5
        _SoftInner ("안쪽 경계 부드러움", Range(0, 1)) = 0.35
        _SoftOuter ("바깥 경계 부드러움", Range(0, 1)) = 0.75
        _RingIntensity ("링 세기", Range(0, 3)) = 0.12
        _HazeIntensity ("안쪽 번짐 세기", Range(0, 3)) = 0.06
        _CoreSize ("중심 빛번짐 크기", Float) = 0.35
        _CoreIntensity ("중심 빛번짐 세기", Range(0, 3)) = 0.28
        _Extent ("네모 반쪽 크기 (스크립트가 정함)", Float) = 2
        _CamPush ("카메라 쪽으로 당기는 거리", Float) = 0.9
        _Fade ("전체 투명도 배율", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ColorInner;
            half4 _ColorOuter;
            half4 _ColorGlow;
            float _RingRadius;
            float _RingWidth;
            half _SoftInner;
            half _SoftOuter;
            half _RingIntensity;
            half _HazeIntensity;
            float _CoreSize;
            half _CoreIntensity;
            float _Extent;
            float _CamPush;
            half _Fade;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;   // 가로 · 세로 -1 ~ 1 의 네모
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 q : TEXCOORD0;           // -1 ~ 1
        };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            // 물체의 위치만 쓰고, 방향은 지금 그리는 카메라 기준으로 세움 (어느 카메라든 정면으로 보임)
            float3 center = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float3 camRight = UNITY_MATRIX_V[0].xyz;
            float3 camUp = UNITY_MATRIX_V[1].xyz;
            float3 camBack = UNITY_MATRIX_V[2].xyz;   // 카메라 뒤쪽 = 장면에서 카메라 쪽
            float3 posWS = center + (camRight * v.positionOS.x + camUp * v.positionOS.y) * _Extent + camBack * _CamPush;
            o.positionCS = TransformWorldToHClip(posWS);
            o.q = v.positionOS.xy;
            return o;
        }

        half4 Frag(Varyings i) : SV_Target
        {
            float r = length(i.q) * _Extent;

            // ── 링 ──
            float h = max(_RingWidth * 0.5, 0.002);
            float sIn = max(_SoftInner * 2.0, 0.03) * h;
            float sOut = max(_SoftOuter * 2.0, 0.03) * h;
            float R = _RingRadius;
            float ring = smoothstep(R - h - sIn, R - h + sIn, r) * (1.0 - smoothstep(R + h - sOut, R + h + sOut, r));
            // 가장 밝은 곳(r = R)이 1 이 되도록 맞춤 — 부드러움을 바꿔도 밝기가 변하지 않게
            float peak = smoothstep(R - h - sIn, R - h + sIn, R) * (1.0 - smoothstep(R + h - sOut, R + h + sOut, R));
            ring /= max(peak, 0.05);
            float t = saturate((r - (R - h)) / (2.0 * h));
            half3 ringCol = lerp(_ColorInner.rgb, _ColorOuter.rgb, t);

            // ── 안쪽 번짐 (링 안쪽을 옅게 채움) ──
            float hz = r / max(R * 0.85, 0.01);
            float haze = exp(-hz * hz);

            // ── 중심 빛번짐 ──
            float c1 = r / max(_CoreSize, 0.01);
            float c2 = c1 / 3.0;
            float core = 0.7 * exp(-c1 * c1) + 0.3 * exp(-c2 * c2);

            half3 col = ringCol * (ring * _RingIntensity) + _ColorGlow.rgb * (haze * _HazeIntensity + core * _CoreIntensity);

            // 네모 가장자리가 보이지 않게 끝에서 부드럽게 사라짐
            float edge = 1.0 - smoothstep(0.82, 1.0, length(i.q));
            col *= edge * _Fade;

            // 넓고 옅은 그라데이션에서 생기는 띠(밴딩) 완화용 아주 약한 노이즈
            float n = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
            float lum = max(col.r, max(col.g, col.b));
            col += (n / 255.0) * step(0.0005, lum);
            return half4(max(col, 0), 1);
        }
        ENDHLSL

        Pass
        {
            Name "HaloForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        // 2D 렌더러 카메라에서도 보이도록 같은 내용을 한 번 더
        Pass
        {
            Name "Halo2D"
            Tags { "LightMode" = "Universal2D" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
