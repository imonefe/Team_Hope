// Room2S 대기 안개막 + 빛무리 셰이더 — 카메라 앞에 놓인 화면 크기의 막.
//  · 가까운 막(기본 깊이 112): 뒤쪽 배경 전체를 옅은 회녹색으로 덮고 지정한 위치(기본: 오른쪽 위)에 따뜻한 빛무리를 더함
//  · 먼 막(원경 안개막, 기본 깊이 195): 위=어둡고 아래=밝은 그라디언트(컨셉아트 하늘)로 진하게 덮어, 그 뒤의 하늘·원경 모델이 실루엣만 겨우 보이게 함
// 가까운 구조물은 막 앞에 있어서 영향받지 않는다. 빛을 받지 않는(Unlit) 셰이더. 값은 Room2SAtmosphere 컴포넌트가 매 프레임 넣어 준다.
Shader "EventHorizon/Room2S/Haze"
{
    Properties
    {
        _VeilColor ("Veil Color (그라디언트 쓸 때는 맨 아래 색)", Color) = (0.32, 0.36, 0.31, 1)
        _VeilAlpha ("Veil Amount", Range(0, 1)) = 0.16
        _VeilBottom ("Veil Bottom Bias", Range(0, 1)) = 0.4
        _GradMix ("Gradient Mix (0 = 한 가지 색, 1 = 위·중간·아래 그라디언트)", Range(0, 1)) = 0
        _TopColor ("Gradient Top Color", Color) = (0.11, 0.115, 0.105, 1)
        _MidColor ("Gradient Mid Color", Color) = (0.30, 0.33, 0.30, 1)
        _MidPos ("Gradient Mid Position (0 = 맨 위, 1 = 맨 아래)", Range(0.05, 0.95)) = 0.45
        _GlowColor ("Glow Color", Color) = (0.78, 0.72, 0.55, 1)
        _GlowIntensity ("Glow Intensity", Range(0, 3)) = 0.3
        _GlowCenter ("Glow Center (screen 0-1)", Vector) = (0.84, 0.58, 0, 0)
        _GlowSize ("Glow Size (screen 0-1)", Vector) = (0.85, 0.75, 0, 0)
        _GlowFalloff ("Glow Falloff", Range(0.2, 4)) = 1.4
        _Cloud ("Cloudiness", Range(0, 1)) = 0.5
        _CloudScale ("Cloud Scale", Float) = 2.5
        _CloudSpeed ("Cloud Speed", Float) = 0.015
        _Aspect ("Aspect", Float) = 1.78
        _Scroll ("World Lock Scroll (viewport, 2026-11-27)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        // 불투명 구조물(원경 실루엣 포함) 다음, 일반 반투명보다 먼저 그린다. 깊이 검사는 그대로라 막보다 가까운 구조물은 막 앞에 남음
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Haze"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _VeilColor;
                float _VeilAlpha;
                float _VeilBottom;
                float _GradMix;
                half4 _TopColor;
                half4 _MidColor;
                float _MidPos;
                half4 _GlowColor;
                float _GlowIntensity;
                float4 _GlowCenter;
                float4 _GlowSize;
                float _GlowFalloff;
                float _Cloud;
                float _CloudScale;
                float _CloudSpeed;
                float _Aspect;
                float4 _Scroll;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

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
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + float2(17.1, 9.7);
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 uvw = uv + _Scroll.xy;      // [2026-11-27] 월드 고정: 빛무리 · 얼룩 무늬가 카메라를 따라다니지 않고 카메라가 움직인 만큼 반대로 밀림 (막 색 · 위아래 진하기는 화면 기준 그대로)
                float t = _Time.y * _CloudSpeed;
                float2 q = float2(uvw.x * _Aspect * 0.6, uvw.y) * _CloudScale;
                float w = fbm(q * 0.7 + float2(t, 4.3));
                float n = fbm(q + w * 1.6 + float2(t * 0.6, 0.0));
                float cloud = lerp(1.0, saturate((n - 0.12) / 0.62) * 1.5, _Cloud);

                // 막 색: 한 가지 색, 또는 위(어두움) → 중간 → 아래(밝음) 그라디언트
                float gt = saturate(1.0 - uv.y);                       // 0 = 맨 위, 1 = 맨 아래
                float mp = max(_MidPos, 0.001);
                half3 gradTop = lerp(_TopColor.rgb, _MidColor.rgb, smoothstep(0.0, mp, gt));
                half3 gradBot = lerp(_MidColor.rgb, _VeilColor.rgb, smoothstep(mp, 1.0, gt));
                half3 grad = gt < mp ? gradTop : gradBot;
                half3 veilRGB = lerp(_VeilColor.rgb, grad, _GradMix);

                // 막 진하기 (아래쪽이 조금 더 진함)
                float veilA = _VeilAlpha * lerp(1.0, 1.0 - uv.y, _VeilBottom * 1.2) * lerp(1.0, cloud, 0.6);
                veilA = saturate(veilA);

                // 따뜻한 빛무리
                float2 d = (uvw - _GlowCenter.xy) / max(_GlowSize.xy, 0.001);
                float g = pow(saturate(1.0 - length(d)), _GlowFalloff);
                half3 glow = _GlowColor.rgb * (_GlowIntensity * g * cloud);

                return half4(veilRGB * veilA + glow, veilA);
            }
            ENDHLSL
        }
    }
}
