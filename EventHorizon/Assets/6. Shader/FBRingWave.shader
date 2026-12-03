// [2026-12-01 다시 만듦] 최종 보스 황금 고리 파동 — 텍스처 없이 계산으로 그리는 빛나는 원 고리 (아무리 커져도 화질이 깨지지 않음)
//  사각형 메쉬(Quad) 하나에 씌움. 사각형 크기는 FinalBossRingWave 가 매 프레임 (반지름 + 여유) × 2 로 맞춤.
//  각 픽셀에서 파동 중심까지의 월드 거리 d 와 지금 반지름 _Radius 의 차이 x = d − _Radius 로 그림:
//    심선  : |x| 가 _CoreWidth 안이면 흰-금색 (화면 1픽셀보다 가늘어지지 않게 보정)
//    번짐  : exp(−(x / _GlowWidth)²) 로 금색 빛이 양옆으로 퍼짐
//    잔광  : 고리 안쪽(x < 0)으로 _WakeWidth 만큼 옅게 끌리는 빛 (지나간 자리)
//    일렁임: 각도에 따라 밝기가 조금씩 다름 (_Shimmer), 시간에 따라 천천히 돔
//  [2026-12-01] 디졸브: 진행도가 _DissolveStart 를 넘으면 월드 공간 노이즈를 따라 고리가 조각조각 타서 끊기며 사라짐.
//               타는 경계는 _DissolveEdgeColor 로 밝게. 노이즈는 화면(월드)에 고정 → 고리가 커질수록 조각이 늘어남
//  사라짐: 디졸브 + 진행도 _FadeStart 이후 밝기도 같이 빠짐. 나타남은 _Appear(스크립트, 축소 구간에서 0→1)
//  _Radius · _Progress · _Appear 는 스크립트가 MaterialPropertyBlock 으로 넣음 (재질 창 값은 미리보기용)
//  [2026-12-01 수정]
//   · 선명해짐: 반지름이 시작 반지름 × _SharpRatio (= 바깥 흐린 고리 자리) 에 닿을 때까지는 흐리고 번진 고리,
//     거기서부터 경계가 또렷한 고리 (_StartRadius 는 스크립트가 넣음)
//   · 디졸브: 선명해진 자리부터 시작해서 최대 반지름(_MaxRadius) 쪽으로 가며 조각조각 사라짐 (진행도가 아니라 반지름 기준)
//   · 응축 별: 파동 가운데에 십자 빛 (세기 _StarAmt 는 스크립트가 넣음 — 응축 동안 점점 강해지고 방출 순간 번쩍 후 사라짐)
//  출력은 더하기 (Blend One OneMinusSrcAlpha 에 알파 0)
Shader "EventHorizon/FBRingWave"
{
    Properties
    {
        [HDR] _CoreColor ("심선 색 (HDR, 흰-금)", Color) = (4, 3.2, 1.8, 1)
        [HDR] _GlowColor ("빛 번짐 색 (HDR, 금색)", Color) = (2.2, 1.3, 0.35, 1)
        [HDR] _WakeColor ("안쪽 잔광 색 (HDR)", Color) = (0.6, 0.35, 0.08, 1)
        _CoreWidth ("심선 두께 (월드, 반폭)", Float) = 0.05
        _GlowWidth ("빛 번짐 폭 (월드)", Float) = 0.35
        _WakeWidth ("(안 씀 — 아래 시작 · 끝 값을 씀)", Float) = 1.8
        _WakeStart ("안쪽 잔광 길이 — 방출 시작 (월드)", Float) = 3
        _WakeEnd ("안쪽 잔광 길이 — 방출 끝 (월드)", Float) = 0.5
        _Shimmer ("각도별 밝기 일렁임 (0 = 고르게)", Range(0, 1)) = 0.25
        _ShimmerCount ("일렁임 마디 수 (한 바퀴)", Float) = 9
        _ShimmerSpeed ("일렁임 도는 속도", Float) = 0.4
        [Header(Dissolve)]
        _DissolveStart ("(안 씀 — 디졸브는 선명해진 자리부터 시작)", Range(0, 1)) = 0.35
        _DissolveEnd ("(안 씀 — 디졸브는 스크립트가 정함)", Range(0, 1)) = 0.85
        _NoiseScale ("조각 크기 (월드)", Float) = 1.6
        _DissolveSoft ("조각 경계 부드러움", Range(0.001, 0.3)) = 0.04
        _DissolveEdge ("타는 경계 두께", Range(0, 0.4)) = 0.12
        [HDR] _DissolveEdgeColor ("타는 경계 색 (HDR)", Color) = (5, 3.4, 1.2, 1)
        _FadeStart ("(안 씀 — 사라짐은 스크립트가 정함)", Range(0, 1)) = 0.85
        [Header(Sharpen)]
        _SharpRatio ("선명해지는 반지름 (시작 반지름의 배, 바깥 흐린 고리 = 1.75)", Float) = 1.75
        _BlurWidth ("흐릴 때 번짐 폭 (월드)", Float) = 1.2
        _FaintBright ("흐릴 때 밝기", Range(0, 1)) = 0.3
        [Header(Charge star)]
        [HDR] _StarColor ("응축 십자 빛 색 (HDR)", Color) = (6, 5, 3.4, 1)
        _StarArm ("십자 빛 팔 길이 (월드)", Float) = 7
        _StarThick ("십자 빛 두께 (월드)", Float) = 0.07
        _StarCore ("가운데 빛 덩어리 크기 (월드)", Float) = 0.6
        _StartRadius ("시작 반지름 (스크립트가 넣음)", Float) = 3
        _MaxRadius ("최대 반지름 (스크립트가 넣음)", Float) = 32
        _StarAmt ("십자 빛 세기 (스크립트가 넣음)", Float) = 0
        _Dissolve ("디졸브 정도 0~1.05 (스크립트가 넣음)", Float) = 0
        _Boost ("밝기 배율 (스크립트가 넣음, 벽에 닿으면 커짐)", Float) = 1
        _EndSharp ("끝 무렵 또렷함 0~1 (스크립트가 넣음)", Float) = 0
        _Fade ("사라짐 1→0 (스크립트가 넣음)", Float) = 1
        _Brightness ("전체 밝기", Float) = 1
        _Radius ("지금 반지름 (스크립트가 넣음)", Float) = 3
        _Progress ("진행도 0~1 (스크립트가 넣음)", Range(0, 1)) = 0.3
        _Appear ("나타남 0~1 (스크립트가 넣음)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "FBRingWave"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 offWS : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor, _GlowColor, _WakeColor;
                float _CoreWidth, _GlowWidth, _WakeWidth, _Shimmer, _ShimmerCount, _ShimmerSpeed;
                float _FadeStart, _Brightness, _Radius, _Progress, _Appear;
                float _WakeStart, _WakeEnd;   // [2026-12-01]
                float _Dissolve, _Boost, _EndSharp, _Fade;   // [2026-12-01] 스크립트가 넣음
                float _SharpRatio, _BlurWidth, _FaintBright, _StartRadius, _MaxRadius, _StarAmt, _StarArm, _StarThick, _StarCore;   // [2026-12-01]
                half4 _StarColor;
                float _DissolveStart, _DissolveEnd, _NoiseScale, _DissolveSoft, _DissolveEdge;   // [2026-12-01]
                half4 _DissolveEdgeColor;
            CBUFFER_END

            Varyings vert (Attributes i)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                o.positionCS = TransformWorldToHClip(posWS);
                o.offWS = posWS.xy - centerWS.xy;   // 파동 중심에서의 월드 거리 (사각형 크기와 무관)
                return o;
            }

            // [2026-12-01] 값 노이즈 (2옥타브) — 0~1
            float Hash21 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float VNoise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i), b = Hash21(i + float2(1, 0)), c = Hash21(i + float2(0, 1)), d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            float Fbm (float2 p) { return VNoise(p) * 0.65 + VNoise(p * 2.3 + 17.1) * 0.35; }

            half4 frag (Varyings i) : SV_Target
            {
                float d = length(i.offWS);
                float x = d - _Radius;                                  // + 바깥, − 안쪽
                float px = max(fwidth(d), 1e-5);                        // 화면 1픽셀 = 월드 몇 칸

                // [2026-12-01] 선명도: 시작 반지름 → 바깥 흐린 고리 자리(시작 × _SharpRatio)까지 0 → 1
                float sharpR = _StartRadius * _SharpRatio;
                float clarity = _Progress <= 0.0 ? 1.0 : smoothstep(_StartRadius, sharpR, _Radius);   // 응축 중(진행도 0)에는 또렷한 고리가 움츠러듦

                // 심선 (1.2픽셀보다 가늘어지지 않게) — 흐릴 때는 넓게 번진 심, 선명해지면 또렷한 선
                float cw0 = max(_CoreWidth, px * 0.6);
                float sharpCore = (1.0 - smoothstep(cw0 - px, cw0 + px, abs(x))) * saturate(_CoreWidth / cw0 + 0.35);
                float bw = max(_BlurWidth, 1e-3);
                float blurCore = exp(-(x / bw) * (x / bw));
                float core = lerp(blurCore * _FaintBright, sharpCore, clarity);

                // 빛 번짐 (가우스) — 흐릴 때는 넓고 옅게
                float gw = lerp(max(_GlowWidth, _BlurWidth * 1.6), _GlowWidth, clarity);
                gw = lerp(gw, _GlowWidth * 0.4, saturate(_EndSharp));   // [2026-12-01] 끝 무렵엔 번짐을 좁혀 경계를 또렷하게
                float g = x / max(gw, 1e-3);
                float glow = exp(-g * g) * lerp(_FaintBright, 1.0, clarity);

                // 안쪽 잔광 (고리 안쪽으로만, 고리에서 멀수록 옅게)
                float wakeW = lerp(_WakeStart, _WakeEnd, _Progress);   // [2026-12-01] 방출하며 3 → 0.5 로 짧아짐
                float wake = x < 0.0 ? exp(x / max(wakeW, 1e-3) * 2.5) * (1.0 - glow) : 0.0;

                // 각도별 일렁임
                float ang = atan2(i.offWS.y, i.offWS.x);
                float sh = 0.5 + 0.5 * sin(ang * _ShimmerCount + _Time.y * _ShimmerSpeed * 6.2832)
                         * (0.6 + 0.4 * sin(ang * (_ShimmerCount * 0.5 + 1.0) - _Time.y * _ShimmerSpeed * 4.0));
                float shimmer = lerp(1.0, 0.55 + 0.9 * sh, _Shimmer);

                // [2026-12-01] 디졸브 — 노이즈가 기준값보다 낮은 곳부터 타서 사라짐
                float n = Fbm(i.offWS / max(_NoiseScale, 0.01));
                // [2026-12-01] 반지름 기준: 선명해진 자리에서 시작 → (최대 반지름까지 거리 × _DissolveEnd) 에서 다 사라짐
                // [2026-12-01] 디졸브 정도는 스크립트가 넣음 (빠른 구간에 일부 → 느린 구간에서 끝까지)
                float th = _Dissolve;
                float keep = smoothstep(th, th + _DissolveSoft, n);
                float edge = th > 0.001 ? keep * (1.0 - smoothstep(0.0, max(_DissolveEdge, 1e-3), n - th)) : 0.0;

                // 나타남 · 사라짐
                float life = _Appear * _Fade;   // [2026-12-01] 사라짐은 스크립트가 넣음

                float ringShape = saturate(core + glow);
                half3 col = (_CoreColor.rgb * core + _GlowColor.rgb * glow) * shimmer * keep
                          + _DissolveEdgeColor.rgb * edge * ringShape
                          + _WakeColor.rgb * wake * keep;
                col *= life * _Boost;   // [2026-12-01] 벽을 지나 느려지면 밝기 배율이 커짐

                // [2026-12-01] 응축 십자 빛 (가운데 빛 덩어리 + 가로 · 세로 긴 빛 + 대각선 짧은 빛), 최소 1.5픽셀 두께
                if (_StarAmt > 0.001)
                {
                    float2 q = i.offWS;
                    float th2 = max(_StarThick, px * 1.5);
                    float arm = max(_StarArm, 0.01);
                    float rr = length(q);
                    float blob = exp(-rr * rr / (_StarCore * _StarCore)) + 0.35 * exp(-rr / (_StarCore * 2.5));
                    float crs = exp(-abs(q.y) / th2) * exp(-abs(q.x) / (arm * 0.35))
                              + exp(-abs(q.x) / th2) * exp(-abs(q.y) / (arm * 0.35));
                    float2 dq = float2(q.x + q.y, q.x - q.y) * 0.7071;
                    float diag = (exp(-abs(dq.y) / th2) * exp(-abs(dq.x) / (arm * 0.12))
                               +  exp(-abs(dq.x) / th2) * exp(-abs(dq.y) / (arm * 0.12))) * 0.45;
                    col += _StarColor.rgb * (blob + crs + diag) * _StarAmt;
                }
                return half4(col * _Brightness, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
