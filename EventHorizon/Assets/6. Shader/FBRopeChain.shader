// [2026-12-01] 최종 보스 하수인 줄 — 레이어 2: 빛나는 사슬 (LineRenderer 용, Texture Mode = Tile)
//  UV.x = 줄을 따라 간 거리(월드 단위), UV.y = 줄 폭 방향 0~1
//  사슬 = _MainTex(T_FB_ChainLink: 흰색 · 투명 배경, 고리 2개가 가로로 이어지는 타일)의 알파 × HDR 금색 → 블룸으로 빛남
//  _TileLength = 텍스처 한 장이 차지하는 줄 길이 (텍스처 비율 4:1 이라 줄 폭 × 4 이면 고리가 찌그러지지 않음)
//  빛 번짐: 줄 가운데를 중심으로 옅게 퍼지는 빛 (사슬이 없는 곳에 더해짐)
//  흐르는 빛: _FlowPeriod 마다 밝은 띠가 코어 → 하수인 방향(UV.x 가 커지는 쪽)으로 흐름
//  [2026-12-02] _Dissolve (쉴드 고리가 생기고 사라질 때, 스크립트가 넣음): 경계가 뚜렷한 디졸브 + 경계 띠 청록 빛 (사슬 · 빛 번짐 위에만)
//  [2026-12-02] _FadeStart ~ _FadeEnd (줄을 따라 간 거리, MinionRope 가 넣어 줌) 구간에서 서서히 투명해짐
//  출력은 미리 곱한 알파 (Blend One OneMinusSrcAlpha) — 사슬은 덮고, 빛 번짐은 더해짐
Shader "EventHorizon/FBRopeChain"
{
    Properties
    {
        _MainTex ("Chain (white, alpha)", 2D) = "white" {}
        [HDR] _ChainColor ("Chain Color", Color) = (2.6, 1.9, 0.75, 1)
        _TileLength ("Tile Length (world units per texture)", Float) = 1.12
        _ChainScaleV ("Chain Height In Line", Range(0.2, 1.5)) = 1
        [HDR] _GlowColor ("Glow Color", Color) = (0.5, 0.33, 0.1, 1)
        _GlowWidth ("Glow Width", Range(0.05, 1)) = 0.3
        [HDR] _FlowColor ("Flow Color", Color) = (2.2, 2.0, 1.3, 1)
        _FlowPeriod ("Flow Period (world units)", Float) = 3
        _FlowSpeed ("Flow Speed (periods per sec)", Float) = 0.6
        _FlowWidth ("Flow Width", Range(0.01, 0.5)) = 0.15
        _Opacity ("Opacity", Range(0, 1)) = 1
        _FadeStart ("Fade Start (distance along line, set by script)", Float) = 100000   // [2026-12-02]
        _FadeEnd ("Fade End (distance along line, set by script)", Float) = 100001       // [2026-12-02]
        _Dissolve ("[2026-12-02] Dissolve (set by script, 0 = shown, 1 = gone)", Range(0, 1)) = 0
        _DissolveScale ("[2026-12-02] Dissolve Noise Scale (per world unit)", Float) = 1.6
        _DissolveEdge ("[2026-12-02] Dissolve Edge Width", Range(0.005, 0.3)) = 0.07
        [HDR] _DissolveEdgeColor ("[2026-12-02] Dissolve Edge Color (teal HDR)", Color) = (0.35, 3.6, 3.1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _ChainColor, _GlowColor, _FlowColor;
                float _TileLength, _ChainScaleV, _GlowWidth, _FlowPeriod, _FlowSpeed, _FlowWidth, _Opacity, _FadeStart, _FadeEnd, _Dissolve, _DissolveScale, _DissolveEdge;   // [2026-12-02] 디졸브
                half4 _DissolveEdgeColor;   // [2026-12-02] 끝 흐려짐
            CBUFFER_END

            // [2026-12-02] 디졸브용 값 노이즈 (두 겹)
            float DHash (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float DNoise1 (float2 p)
            {
                float2 i = floor(p); float2 f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(DHash(i), DHash(i + float2(1, 0)), f.x), lerp(DHash(i + float2(0, 1)), DHash(i + float2(1, 1)), f.x), f.y);
            }
            float DNoise (float2 p) { return DNoise1(p) * 0.65 + DNoise1(p * 2.3 + 7.1) * 0.35; }

            // [2026-12-02] 경계가 뚜렷한 디졸브: keep = 남는 부분(0~1), edge = 사라지는 경계 띠(0~1)
            void Dissolve (float2 uvW, out float keep, out float edge)
            {
                float dn = DNoise(uvW * _DissolveScale);
                float th = _Dissolve * (1.0 + 2.0 * _DissolveEdge) - _DissolveEdge;   // 0 = 다 보임, 1 = 다 사라짐
                float aa = fwidth(dn) + 1e-4;
                keep = smoothstep(th - aa, th + aa, dn);
                edge = keep * (1.0 - smoothstep(th + _DissolveEdge - aa, th + _DissolveEdge + aa, dn)) * step(1e-4, _Dissolve);
            }

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float u = i.uv.x;
                float v = i.uv.y;

                // 사슬
                float2 cuv = float2(u / max(0.001, _TileLength), (v - 0.5) / max(0.01, _ChainScaleV) + 0.5);
                float inside = step(0.0, cuv.y) * step(cuv.y, 1.0);
                float ta = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, cuv).a * inside;

                // 흐르는 빛 (0.5 에서 가장 밝은 띠)
                float f = frac(u / max(0.001, _FlowPeriod) - _Time.y * _FlowSpeed);
                float flow = saturate(1.0 - abs(f - 0.5) / max(0.001, _FlowWidth));
                flow *= flow;

                // 빛 번짐
                float d = abs(v - 0.5) * 2.0;
                float glow = exp(-(d * d) / max(0.0001, _GlowWidth * _GlowWidth)) * (1.0 + flow);

                float k = _Opacity * i.color.a * (1.0 - smoothstep(_FadeStart, _FadeEnd, u));   // [2026-12-02] 하수인과 겹치는 곳부터 줄 끝까지 서서히 투명
                float a = ta * k;
                half3 chain = _ChainColor.rgb + _FlowColor.rgb * flow;
                half3 rgb = chain * a + _GlowColor.rgb * glow * k * (1.0 - ta);
                float keep, edge;                                   // [2026-12-02] 디졸브
                Dissolve(float2(u, v * 0.5), keep, edge);
                rgb = rgb * keep + _DissolveEdgeColor.rgb * edge * k * saturate(ta + glow * 0.6);   // 경계 띠는 더해지는 빛
                a *= keep;
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
