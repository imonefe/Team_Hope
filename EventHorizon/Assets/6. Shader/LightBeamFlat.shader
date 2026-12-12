// [2026-12-09] 납작한 가짜 빛줄기 (가벼운 버전). 볼류메트릭 포그 · LightBeam3D(원뿔) 대신 쓰는 것.
// 기본 Quad 한 장에 사다리꼴 모양 빛을 그린다. 텍스처 없음 · 잡음 계산 없음 · 한 겹만 그림.
// Quad 의 위(uv.y = 1)가 광원, 아래(uv.y = 0)가 끝. 크기는 오브젝트의 Scale (x = 끝 너비, y = 길이) 로 정한다.
Shader "EventHorizon/LightBeamFlat"
{
    Properties
    {
        [HDR] _Color ("빛 색", Color) = (1, 0.9, 0.72, 1)
        _Intensity ("세기", Range(0, 2)) = 0.3
        _TopWidth ("광원 쪽 너비 (끝 너비 대비)", Range(0, 1)) = 0.03
        _StartFade ("시작 쪽 나타남 구간", Range(0, 1)) = 0.03
        _EndFade ("끝 쪽 사라짐 구간", Range(0, 1)) = 0.45
        _Falloff ("멀어질수록 약해짐", Range(0, 1)) = 0.5
        _Streak ("결 무늬 진하기", Range(0, 1)) = 0.2
        _StreakCount ("결 무늬 개수", Range(1, 30)) = 9
        _StreakSpeed ("결 무늬 속도", Float) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Haze"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _TopWidth;
                half _StartFade;
                half _EndFade;
                half _Falloff;
                half _Streak;
                half _StreakCount;
                half _StreakSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V2F vert (Attributes v)
            {
                V2F o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag (V2F i) : SV_Target
            {
                half t = 1.0 - i.uv.y;                              // 0 = 광원, 1 = 끝
                half w = lerp(_TopWidth, 1.0, t);                   // 이 높이에서의 너비 (0~1)
                half x = abs(i.uv.x - 0.5) * 2.0 / max(w, 0.001);   // 0 = 가운데, 1 = 테두리
                half edge = saturate(1.0 - x);
                edge *= edge;                                       // 테두리 흐림

                half along = smoothstep(0.0, max(_StartFade, 0.001), t)
                           * (1.0 - smoothstep(1.0 - max(_EndFade, 0.001), 1.0, t));
                along *= lerp(1.0, 1.0 - t, _Falloff);

                // 결 무늬: 사인 한 번 (잡음 대신)
                half s = 0.5 + 0.5 * sin((i.uv.x - 0.5) / max(w, 0.001) * _StreakCount + _Time.y * _StreakSpeed);
                half streak = 1.0 - _Streak * s;

                return half4(_Color.rgb * (_Intensity * edge * along * streak), 0);
            }
            ENDHLSL
        }
    }
}
