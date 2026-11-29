// [2026-11-28] Particle shader for Stage 1 mood (Room1S Mood) - Unlit (does not receive light) and uses the vertex color as is.
// The shape is drawn by this shader, not by code (no texture). Materials are created by the editor tool (Room1SMoodBuilder).
//  _Mode 0 = soft dot (dust · spores)
//  _Mode 1 = ember (bright center + glow)
//  _Mode 2 = water drop (vertically long capsule - use with Stretched Billboard)
//  _Mode 3 = ripple ring (flat ripple)
//  _Mode 4 = paper scrap (rounded-corner rectangle + fold mark)
//  _Mode 5 = ash · debris (lumpy chunk)
//  _Mode 6 = flame (bright yellow at the bottom -> reddish orange at the top)
//  _Mode 7 = bubble (rim + highlight)
//  _Mode 8 = smoke (large, faint mass)
//  _Mode 9 = rune shard (diamond outline)
Shader "EventHorizon/Room1S/MoodParticle"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        _Mode ("Shape", Float) = 0
        _Power ("Edge Power", Range(0.3, 8)) = 2
        _Squash ("Ring Squash (y)", Range(1, 8)) = 3
        _Boost ("Boost", Float) = 1
        [HideInInspector] _SrcBlend ("Src", Float) = 5
        [HideInInspector] _DstBlend ("Dst", Float) = 10
        [HideInInspector] _ZTest ("ZTest", Float) = 4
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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Mode;
                float _Power;
                float _Squash;
                float _Boost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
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

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 p = uv - 0.5;
                float a = 1.0;
                float3 tintMul = float3(1, 1, 1);
                int m = (int)(_Mode + 0.5);

                if (m == 0)
                {
                    a = pow(saturate(1.0 - length(p) * 2.0), _Power);
                }
                else if (m == 1)
                {
                    float r = length(p) * 2.0;
                    a = saturate(pow(saturate(1.0 - r), _Power) + smoothstep(0.32, 0.0, r));
                    tintMul = lerp(float3(1, 1, 1), float3(1.6, 1.5, 1.3), smoothstep(0.4, 0.0, r));
                }
                else if (m == 2)
                {
                    float2 q = p * 2.0;
                    float d = length(float2(q.x, max(abs(q.y) - 0.35, 0.0)));
                    a = pow(saturate(1.0 - d), _Power);
                }
                else if (m == 3)
                {
                    p.y *= _Squash;
                    float r = length(p) * 2.0;
                    float ring = saturate(1.0 - abs(r - 0.7) * 3.4);
                    a = pow(ring, _Power);
                }
                else if (m == 4)
                {
                    float2 q = abs(p) * 2.0;
                    float edge = smoothstep(1.0, 0.86, max(q.x, q.y));
                    float lines = 0.86 + 0.14 * sin(uv.y * 46.0);
                    float crease = 1.0 - 0.22 * smoothstep(0.05, 0.0, abs(uv.x - uv.y * 0.6 - 0.15));
                    float shade = 0.78 + 0.28 * uv.x;
                    a = edge;
                    tintMul = float3(1, 1, 1) * lines * crease * shade;
                }
                else if (m == 5)
                {
                    float2 q = p * float2(1.0, 1.35);
                    float blob = 1.0 - length(q) * 2.2 + (vnoise(uv * 6.0 + 3.7) - 0.5) * 0.9;
                    a = smoothstep(0.08, 0.38, blob);
                    tintMul = float3(1, 1, 1) * (0.7 + 0.5 * vnoise(uv * 9.0));
                }
                else if (m == 6)
                {
                    float x = p.x * 2.0;
                    float y = uv.y;
                    float w = pow(saturate(1.0 - y), 0.75) * 0.85 + 0.04;
                    a = saturate(1.0 - abs(x) / max(w, 0.02));
                    a = pow(a, 1.4) * smoothstep(0.0, 0.12, y);
                    tintMul = lerp(float3(1.5, 1.35, 0.8), float3(1.3, 0.35, 0.06), saturate(y * 1.25));
                }
                else if (m == 7)
                {
                    float r = length(p) * 2.0;
                    float ring = smoothstep(0.14, 0.0, abs(r - 0.85));
                    float hi = smoothstep(0.26, 0.0, length(p - float2(-0.17, 0.17))) * 0.85;
                    a = saturate(ring * 0.75 + hi + saturate(1.0 - r) * 0.07);
                }
                else if (m == 8)
                {
                    float d = saturate(1.0 - length(p) * 2.0);
                    float n = 0.55 + 0.45 * vnoise(uv * 4.0 + 1.3);
                    a = pow(d, _Power) * n;
                }
                else
                {
                    float2 q = abs(p) * 2.0;
                    float d = q.x + q.y;
                    float outline = smoothstep(0.09, 0.0, abs(d - 0.8));
                    float crs = smoothstep(0.05, 0.0, min(q.x, q.y)) * smoothstep(0.9, 0.5, d);
                    float dotc = smoothstep(0.16, 0.0, length(p) * 2.0);
                    a = saturate(outline + crs * 0.7 + dotc);
                }

                half4 c = i.color * _Color;
                c.rgb *= (half3)tintMul * (half)_Boost;
                c.a *= (half)a;
                return c;
            }
            ENDHLSL
        }
    }
}
