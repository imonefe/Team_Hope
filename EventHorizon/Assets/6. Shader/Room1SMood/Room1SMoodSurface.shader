// [2026-11-28] 1스테이지 분위기(Room1S Mood)용 면(쿼드) 셰이더 — 안개띠 · 물 · 빛 번짐 · 빛줄기 · 룬 원. 빛을 받지 않음(Unlit).
// 월드 좌표로 무늬를 그리므로 쿼드를 옮기거나 늘려도 무늬 크기가 일정하다. 재질은 에디터 도구(Room1SMoodBuilder)가 만든다.
//  _Mode 0 = 안개띠 (위·아래가 흐려지는 흘러가는 안개)
//  _Mode 1 = 물 본체 (2D 카메라, 타일 뒤) — 수면 파도 + 깊이 색 + 일렁이는 빛무늬 + 수면 거품
//  _Mode 2 = 물 앞면 (플레이어 앞) — 물에 잠긴 느낌의 옅은 색 + 수면선
//  _Mode 3 = 빛 번짐 (둥근 후광 — 촛불 · 비상등)
//  _Mode 4 = 빛줄기 (위가 밝고 아래로 번지는 기둥)
//  _Mode 5 = 룬 원 (회전하는 고리와 눈금)
//  _Params  x 흐르는 속도 / y 무늬 크기 / z 부드러움(거듭제곱) / w 세기(빛무늬 · 눈금 등)
//  _Params2 x 수면 높이(월드 y) / y 파도 높이 / z 깊이 범위(이 깊이에서 깊은 색) / w 보조값
Shader "EventHorizon/Room1S/MoodSurface"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        [HDR] _Color2 ("Color 2 (deep / edge)", Color) = (0, 0, 0, 1)
        _Mode ("Mode", Float) = 0
        _Params ("speed, scale, softness, strength", Vector) = (0.1, 0.08, 1, 1)
        _Params2 ("surfaceY, waveAmp, depthScale, extra", Vector) = (0, 0.15, 3, 1)
        _Boost ("Boost", Float) = 1
        [HideInInspector] _SrcBlend ("Src", Float) = 5
        [HideInInspector] _DstBlend ("Dst", Float) = 10
        [HideInInspector] _ZTest ("ZTest", Float) = 8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Mood"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _EHPauseOffset;   // [2026-12-03] 전역 (PauseClock): 제로포인트로 멈춘 시간
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Color2;
                float _Mode;
                float4 _Params;
                float4 _Params2;
                float _Boost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y - _EHPauseOffset;   // [2026-12-03] 제로포인트 동안 멈춤
                float2 uv = i.uv;
                float3 wp = i.positionWS;
                int m = (int)(_Mode + 0.5);
                float3 rgb = _Color.rgb;
                float a = 0.0;

                if (m == 0)
                {
                    // 안개띠
                    float2 q = wp.xy * _Params.y;
                    float n1 = fbm(q + float2(t * _Params.x, 0.0));
                    float n2 = fbm(q * 0.6 + float2(-t * _Params.x * 0.7, t * 0.01) + 5.3);
                    float d = saturate((n1 * 0.62 + n2 * 0.62 - 0.36) * 2.3);
                    float vy = pow(saturate(sin(saturate(uv.y) * 3.14159)), _Params.z);
                    float vx = smoothstep(0.0, 0.06, uv.x) * smoothstep(1.0, 0.94, uv.x);
                    a = d * vy * vx * _Color.a;
                    rgb = lerp(_Color.rgb, _Color2.rgb, saturate(n2 * 1.2));
                }
                else if (m == 1 || m == 2)
                {
                    // 물
                    float w = sin(wp.x * 0.9 + t * 1.3) * 0.5 + sin(wp.x * 1.7 - t * 1.9) * 0.3 + sin(wp.x * 0.35 + t * 0.6) * 0.2;
                    float surf = _Params2.x + w * _Params2.y;
                    float d = surf - wp.y;
                    float inside = smoothstep(0.0, 0.05, d);
                    float depth01 = saturate(d / max(_Params2.z, 0.01));
                    float foam = smoothstep(0.22, 0.0, d) * smoothstep(-0.05, 0.02, d);
                    if (m == 1)
                    {
                        float c1 = sin(wp.x * 1.3 + sin(wp.y * 0.9 + t * 0.8) * 2.0 + t * 0.7);
                        float c2 = sin(wp.y * 1.1 + sin(wp.x * 0.7 - t * 0.6) * 2.0 - t * 0.5);
                        float caus = pow(saturate(c1 * c2), 3.0) * (1.0 - depth01 * 0.6);
                        rgb = lerp(_Color.rgb, _Color2.rgb, depth01);
                        rgb += _Color.rgb * (caus * _Params.w + foam * 0.9);
                        a = lerp(_Color.a, _Color2.a, depth01) * inside + foam * 0.35;
                    }
                    else
                    {
                        float shim = 0.85 + 0.15 * sin(wp.x * 2.2 + wp.y * 1.7 + t * 1.1);
                        rgb = lerp(_Color.rgb, _Color2.rgb, depth01);
                        a = _Color.a * (0.7 + 0.3 * depth01) * shim * inside;
                        float surfLine = smoothstep(0.12, 0.0, abs(d)) * _Params.w;
                        rgb += float3(0.6, 0.8, 0.9) * surfLine;
                        a += surfLine * 0.45;
                    }
                }
                else if (m == 3)
                {
                    float r = length(uv - 0.5) * 2.0;
                    a = pow(saturate(1.0 - r), _Params.z) * _Color.a;
                }
                else if (m == 4)
                {
                    float y = saturate(uv.y);
                    float halfW = lerp(_Params.y, 1.0, 1.0 - y);
                    float ax = saturate(1.0 - abs(uv.x - 0.5) * 2.0 / max(halfW, 0.01));
                    ax = pow(ax, 1.6);
                    float fade = pow(y, _Params.z);
                    float s = 0.65 + 0.35 * vnoise(float2(uv.x * 14.0 + t * _Params.x, uv.y * 3.0 - t * 0.1));
                    a = ax * fade * s * _Color.a;
                }
                else
                {
                    float2 p = (uv - 0.5) * 2.0;
                    float ang = atan2(p.y, p.x) + t * _Params.x;
                    float r = length(p);
                    float ring1 = smoothstep(0.045, 0.0, abs(r - 0.92));
                    float ring2 = smoothstep(0.03, 0.0, abs(r - 0.72));
                    float tick = step(0.55, frac(ang * 16.0 / 6.28318)) * smoothstep(0.06, 0.0, abs(r - 0.82)) * _Params.w;
                    float tri = smoothstep(0.03, 0.0, abs(r * cos(fmod(ang * 3.0 / 2.0 + 6.28318, 2.0944) - 1.0472) - 0.45)) * smoothstep(0.7, 0.5, r);
                    float glow = pow(saturate(1.0 - r), 3.0) * 0.35;
                    a = saturate(ring1 + ring2 * 0.8 + tick + tri * 0.8 + glow) * _Color.a;
                }

                half4 c = half4((half3)rgb, (half)saturate(a));
                c.rgb *= (half)_Boost;
                if (m == 3 || m == 4 || m == 5) c.a = saturate(c.a * (half)_Boost);
                return c;
            }
            ENDHLSL
        }
    }
}
