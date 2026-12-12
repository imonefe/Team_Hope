// EventHorizon - Boss Fog
// 라이트 영향을 받지 않는 Unlit 투명 안개. 기존 라이팅/포스트 효과를 건드리지 않습니다.
// [2026-12-09] 가볍게: 잡음 단수 5 → 3, 일렁임(워프)은 5단 잡음 2번 대신 잡음 1단 2번. 픽셀당 잡음 계산 20번 → 8번.
Shader "EventHorizon/BossFog"
{
    Properties
    {
        _Color ("Fog Color", Color) = (1, 0.86, 0.6, 1)
        _DeepColor ("Deep Color", Color) = (0.45, 0.38, 0.28, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.35
        _NoiseScale ("Noise Scale", Float) = 3
        _Contrast ("Contrast", Range(0.2, 4)) = 1.5
        _Flow ("Flow (xy A, zw B)", Vector) = (0.02, 0.006, -0.014, 0.003)
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.5)) = 0.3
        _BottomDensity ("Bottom Density", Range(-1, 1)) = 0.35
        _CenterBoost ("Center Boost", Range(0, 2)) = 0.5
        _CenterUV ("Center UV", Vector) = (0.5, 0.55, 0, 0)
        _CenterRadius ("Center Radius", Range(0.05, 1)) = 0.45
        _Aspect ("Aspect", Float) = 1
        _Seed ("Seed", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _DeepColor;
            float _Intensity;
            float _NoiseScale;
            float _Contrast;
            float4 _Flow;
            float _EdgeSoftness;
            float _BottomDensity;
            float _CenterBoost;
            float4 _CenterUV;
            float _CenterRadius;
            float _Aspect;
            float _Seed;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash (float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise (float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = hash(i);
                float b = hash(i + float2(1, 0));
                float c = hash(i + float2(0, 1));
                float d = hash(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm (float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 3; k++)   // [2026-12-09] 5 → 3
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + float2(17.1, 9.2);
                    a *= 0.5;
                }
                return v * 1.107;             // [2026-12-09] 단수를 줄여도 전체 밝기는 같게 (0.96875 / 0.875)
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;

                float2 p = float2(uv.x * _Aspect, uv.y) * _NoiseScale + _Seed;
                // 살짝 일렁이는 도메인 워프
                // [2026-12-09] 5단 잡음 2번 → 잡음 1단 2번 (흔들리는 폭은 비슷하게 0.6배)
                float2 warp = (float2(vnoise(p * 0.5 + t * 0.03), vnoise(p * 0.5 + 3.7 - t * 0.02)) - 0.5) * 0.6;

                float n1 = fbm(p + warp * 0.8 + _Flow.xy * t * _NoiseScale);
                float n2 = fbm(p * 1.7 + float2(5.2, 1.3) + _Flow.zw * t * _NoiseScale);
                float n = saturate(n1 * 0.6 + n2 * 0.4);
                n = pow(saturate(n * 1.25), _Contrast);

                // 가장자리 부드럽게 사라짐 (사각형 티 안 나게)
                float2 e = min(uv, 1.0 - uv);
                float edge = smoothstep(0.0, _EdgeSoftness, e.x) * smoothstep(0.0, _EdgeSoftness, e.y);

                // 아래쪽에 더 짙게 깔림
                float vertical = saturate(1.0 + _BottomDensity * (1.0 - 2.0 * uv.y));

                // 중앙(보스) 쪽을 살짝 더 진하게
                float r = length(uv - _CenterUV.xy);
                float center = 1.0 + _CenterBoost * (1.0 - smoothstep(0.0, _CenterRadius, r));

                float dens = n * edge * vertical * center * _Intensity;
                fixed3 col = lerp(_DeepColor.rgb, _Color.rgb, saturate(n * 1.2));
                return fixed4(col, saturate(dens * _Color.a));
            }
            ENDCG
        }
    }
    FallBack Off
}
