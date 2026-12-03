// [2026-12-01] 최종 보스 하수인 줄 — 레이어 1: 갈색 바탕 + 아르데코 무늬 (LineRenderer 용, Texture Mode = Tile)
// [2026-12-01 수정] 가장자리 계단 무늬 → 줄 폭 전체에 걸친 아르데코 장식선 (평행선 + 마름모 + 갈매기 + 작은 마름모 점)
//  좌표: UV.x = 줄을 따라 간 거리(월드 단위), UV.y = 줄 폭 방향 0~1
//        무늬는 '줄 반폭(_HalfWidth) = 1' 인 좌표로 계산 → 가로 · 세로 같은 비율이라 마름모 · 대각선이 찌그러지지 않음
//  한 칸(_DecoPeriod 월드 단위)마다 가운데에 큰 마름모 + 안쪽 마름모 + 가로선, 양옆에 가운데를 향한 갈매기 두 겹,
//  위아래로 평행선 세 겹, 칸 경계에 작은 채운 마름모. 선은 모두 같은 굵기(_LineWidth, 반폭 기준)
//  정점 색은 투명도만 씀
//  [2026-12-02] _Dissolve (쉴드 고리가 생기고 사라질 때, 스크립트가 넣음): 경계가 뚜렷한 디졸브 + 경계 띠 청록 빛
//  [2026-12-02] _FadeStart ~ _FadeEnd (줄을 따라 간 거리, MinionRope 가 넣어 줌) 구간에서 서서히 투명해짐
Shader "EventHorizon/FBRopeBand"
{
    Properties
    {
        _BaseColor ("Base (dark muted brown)", Color) = (0.14, 0.10, 0.075, 1)
        _BaseCenter ("Base Center (a bit lighter)", Color) = (0.21, 0.155, 0.11, 1)
        [HDR] _DecoColor ("Deco Color (gold)", Color) = (1.15, 0.84, 0.4, 1)
        _HalfWidth ("Line Half Width (world units)", Float) = 0.21
        _DecoPeriod ("Deco Period (world units)", Float) = 1.4
        _LineWidth ("Deco Line Width (half width = 1)", Range(0.005, 0.2)) = 0.036
        _OuterY ("Outer Lines Y", Range(0, 1)) = 0.9
        _MidY ("Middle Lines Y", Range(0, 1)) = 0.72
        _InnerY ("Inner Lines Y", Range(0, 1)) = 0.34
        _DiamondSize ("Diamond Size", Range(0.2, 1)) = 1.0
        _DotSize ("Dot Size", Range(0, 0.4)) = 0.13
        _Grain ("Grain", Range(0, 0.3)) = 0.08
        _EdgeSoft ("Edge Softness", Range(0.001, 0.2)) = 0.04
        _Opacity ("Opacity", Range(0, 1)) = 0.7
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
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _BaseCenter, _DecoColor;
                float _HalfWidth, _DecoPeriod, _LineWidth, _OuterY, _MidY, _InnerY, _DiamondSize, _DotSize, _Grain, _EdgeSoft, _Opacity, _FadeStart, _FadeEnd, _Dissolve, _DissolveScale, _DissolveEdge;   // [2026-12-02] 디졸브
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

            float Hash (float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            // 점 p 에서 선분 a-b 까지 거리
            float Seg (float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }

            // 무늬 선까지의 거리 (반폭 = 1 좌표, 칸 가운데 x = 0)
            float Motif (float2 p)
            {
                float ax = abs(p.x), ay = abs(p.y);
                float big = _DiamondSize;
                float d = abs(ay - _OuterY);                                          // 바깥 평행선 (끊김 없음)
                d = min(d, ax > big * 1.05 ? abs(ay - _MidY) : 9.0);                  // 두 번째 평행선 (마름모 밖)
                d = min(d, ax > big * 1.75 ? abs(ay - _InnerY) : 9.0);                // 안쪽 평행선 (갈매기 밖)
                d = min(d, abs(ax + ay - big) * 0.7071);                              // 큰 마름모
                d = min(d, abs(ax + ay - big * 0.52) * 0.7071);                       // 안쪽 마름모
                d = min(d, ax < big * 0.52 ? ay : 9.0);                               // 마름모 안 가로선
                [unroll] for (int k = 0; k < 2; k++)                                  // 가운데를 향한 갈매기 두 겹
                {
                    float c = big * (1.25 + 0.3 * k);
                    d = min(d, Seg(float2(ax, ay), float2(c, 0), float2(c + _InnerY, _InnerY * 1.2)));
                }
                return d;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float u = i.uv.x;
                float v = i.uv.y;
                float hw = max(0.001, _HalfWidth);
                float per = max(0.001, _DecoPeriod) / hw;                 // 한 칸 길이 (반폭 기준)
                float2 p = float2((frac(u / max(0.001, _DecoPeriod)) - 0.5) * per, (v - 0.5) * 2.0);
                float d = abs(p.y);

                // 바탕
                half3 col = lerp(_BaseCenter.rgb, _BaseColor.rgb, saturate(d));
                float n = Hash(floor(float2(u * 40.0, v * 10.0)));
                col *= 1.0 + (n - 0.5) * 2.0 * _Grain;

                // 무늬 선
                float sd = Motif(p);
                float aa = fwidth(sd) + 1e-5;
                float lineM = 1.0 - smoothstep(_LineWidth * 0.5 - aa, _LineWidth * 0.5 + aa, sd);

                // 칸 경계의 작은 채운 마름모
                float xe = abs(p.x) - per * 0.5;
                float sdot = abs(xe) + d - _DotSize;
                float aad = fwidth(sdot) + 1e-5;
                float dotM = 1.0 - smoothstep(-aad, aad, sdot);

                float deco = max(lineM, dotM);
                col = lerp(col, _DecoColor.rgb, deco);

                float a = (1.0 - smoothstep(1.0 - _EdgeSoft, 1.0, d)) * _Opacity * i.color.a;
                a *= 1.0 - smoothstep(_FadeStart, _FadeEnd, u);   // [2026-12-02] 하수인과 겹치는 곳부터 줄 끝까지 서서히 투명
                float keep, edge;                                   // [2026-12-02] 디졸브
                Dissolve(float2(u, v * 0.5), keep, edge);
                col = lerp(col, _DissolveEdgeColor.rgb, edge);
                a = lerp(a, max(a, (1.0 - smoothstep(1.0 - _EdgeSoft, 1.0, d)) * i.color.a), edge) * keep;   // 경계 띠는 진하게
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
