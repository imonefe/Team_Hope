// [2026-11-27] Room2S 날씨용 구름 셰이더 — 3D 카메라 앞에 놓인 화면 크기의 막에 화면 위쪽 구름 띠를 그린다.
//  · 구름 양(_Amount) / 높이(_BandY: 구름 띠 아래 가장자리의 화면 높이) / 두께(_Thick) / 진하기(_Opacity) / 덩어리 크기(_Scale) / 흐르는 속도(_Speed)
//  · 구름 틈(_GapsA/_GapsB): 빛줄기가 새어 나오는 자리에 구멍을 뚫고, 구멍 가장자리를 따뜻하게 빛나게 한다(_RimColor)
//  · [2026-11-27 2차] 디테일(_Detail) / 명암(_Contrast) / 월드 고정(_Scroll)
//  · [2026-11-30 3차] 진짜 구름처럼 보이도록 다시 만듦
//      - 모양(_Form): 0 = 하늘에 깔린 구름(층운), 1 = 바닥은 평평하고 위는 봉긋한 뭉게구름
//      - 솜뭉치 2겹(큰 덩어리 + 작은 돌기), 가장자리를 잔 무늬로 깎아 실오라기처럼 흩날림(_Wisp)
//      - 빛: 해 방향(_LightDir)으로 밀도를 2번 더 재서 구름이 구름을 가리는 그늘을 계산, 해 쪽 얇은 가장자리는 은빛 테두리(_Silver), 밝은 면은 햇빛 색(_SunColor · _SunTint)
//      - 깊이감: 뒤에 더 작고 흐린 먼 구름 층 한 겹(_Far)
//      - 움직임: 흘러가면서 모양이 천천히 피어오르며 변함(_Morph)
// 빛을 받지 않는(Unlit) 셰이더. 3D 구조물 뒤에 가려지도록 ZTest LEqual, 안개막(Haze)보다 나중에 그려 구름이 안개막에 묻히지 않게 한다.
// 값은 Room2SWeather 가 매 프레임 넣어 준다.
Shader "EventHorizon/Room2S/WeatherCloud"
{
    Properties
    {
        _ColorLit ("Cloud Lit Color", Color) = (0.7, 0.7, 0.68, 1)
        _ColorShade ("Cloud Shade Color", Color) = (0.4, 0.4, 0.4, 1)
        _RimColor ("Gap Rim Color", Color) = (1, 0.85, 0.6, 1)
        _SunColor ("Sun Color (햇빛 색)", Color) = (1, 0.95, 0.85, 1)
        _Amount ("Cloud Amount", Range(0, 1)) = 0.5
        _BandY ("Band Bottom (viewport y)", Range(0, 1.2)) = 0.75
        _Thick ("Band Thickness (viewport)", Range(0.02, 1)) = 0.28
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _Scale ("Cloud Scale", Float) = 2.2
        _Speed ("Cloud Speed", Float) = 0.02
        _Soft ("Edge Softness", Range(0.02, 1)) = 0.3
        _Detail ("Detail (0 매끈 ~ 1 몽글몽글)", Range(0, 1)) = 0.7
        _Contrast ("Light/Shade Contrast", Range(0, 1)) = 0.6
        _Form ("Form (0 깔린 구름 ~ 1 뭉게구름)", Range(0, 1)) = 0.5
        _Wisp ("Wispy Edge (가장자리 흩날림)", Range(0, 1)) = 0.5
        _Far ("Far Layer (먼 구름 층)", Range(0, 1)) = 0.5
        _Silver ("Silver Lining (햇빛 테두리)", Range(0, 2)) = 0.5
        _SunTint ("Sun Tint (햇빛 물들임)", Range(0, 1)) = 0.3
        _Morph ("Morph Speed (모양 변화 속도)", Range(0, 2)) = 0.5
        _LightDir ("Light Dir (해가 있는 쪽 = 위·오른쪽 단위벡터)", Vector) = (0.6, 0.8, 0, 0)
        _Aspect ("Aspect", Float) = 1.78
        _UVScale ("Quad UV Scale (화면 대비 막 크기)", Float) = 1.02
        _Scroll ("World Lock Scroll (viewport)", Vector) = (0, 0, 0, 0)
        _GapsA ("Gap X 0-3 (viewport)", Vector) = (-9, -9, -9, -9)
        _GapsB ("Gap X 4-7 (viewport)", Vector) = (-9, -9, -9, -9)
        _GapScaleA ("Gap Size Scale 0-3 (1 = 굵은 빛줄기 틈, 작을수록 가는 빛줄기 틈)", Vector) = (1, 1, 1, 1)
        _GapScaleB ("Gap Size Scale 4-7", Vector) = (1, 1, 1, 1)
        _GapY ("Gap Center Y (viewport)", Float) = 0.9
        _GapR ("Gap Radius (viewport 높이 단위)", Float) = 0.1
        _GapRY ("Gap Length Radius (빛줄기 방향 반지름, viewport 높이 단위)", Float) = 0.15
        _GapDir ("Gap Axis (빛이 오는 방향 = 위·오른쪽 단위벡터)", Vector) = (0.6, 0.8, 0, 0)
        _GapOpen ("Gap Open (0~1)", Range(0, 1)) = 1
        _Rim ("Gap Rim Amount", Range(0, 2)) = 0.8
    }
    SubShader
    {
        // 안개막(Transparent-10 = 2990)보다 나중에 그린다. 깊이 검사는 그대로라 막보다 가까운 구조물은 구름 앞에 남음
        Tags { "RenderType"="Transparent" "Queue"="Transparent-9" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Cloud"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorLit;
                half4 _ColorShade;
                half4 _RimColor;
                half4 _SunColor;
                float _Amount;
                float _BandY;
                float _Thick;
                float _Opacity;
                float _Scale;
                float _Speed;
                float _Soft;
                float _Detail;
                float _Contrast;
                float _Form;
                float _Wisp;
                float _Far;
                float _Silver;
                float _SunTint;
                float _Morph;
                float4 _LightDir;
                float _Aspect;
                float _UVScale;
                float4 _Scroll;
                float4 _GapsA;
                float4 _GapsB;
                float4 _GapScaleA;
                float4 _GapScaleB;
                float _GapY;
                float _GapR;
                float _GapRY;
                float4 _GapDir;
                float _GapOpen;
                float _Rim;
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

            // 3옥타브 (큰 흐름 · 가벼운 계산용)
            float fbm3(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 3; k++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + float2(17.1, 9.7);
                    a *= 0.5;
                }
                return v / 0.875;
            }

            // 5옥타브, gain 이 클수록 잔 무늬가 많이 남음 (디테일)
            float fbm5(float2 p, float gain)
            {
                float v = 0.0;
                float a = 1.0;
                float s = 0.0;
                for (int k = 0; k < 5; k++)
                {
                    v += a * vnoise(p);
                    s += a;
                    p = p * 2.03 + float2(17.1, 9.7);
                    a *= gain;
                }
                return v / s;
            }

            // 셀(점) 무늬: 가까운 점까지의 거리 — 몽글몽글한 솜뭉치 모양을 만든다
            float worley(float2 p)
            {
                float2 ip = floor(p);
                float2 fp = frac(p);
                float d = 8.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2((float)x, (float)y);
                        float2 o = float2(hash21(ip + g), hash21(ip + g + float2(17.3, 5.1)));
                        float2 r = g + o - fp;
                        d = min(d, dot(r, r));
                    }
                }
                return sqrt(d);
            }

            float puffOf(float2 p)
            {
                float w = saturate((1.0 - worley(p)) * 1.25);
                return w * w * (3.0 - 2.0 * w);
            }

            // [2026-11-30] 구름 무늬 (정밀): 매끈한 흐름(fbm) + 큰 솜뭉치 + 작은 돌기. mo = 모양 변화용 밀림(겹마다 다른 방향으로 밀려 피어오르듯 변함)
            float shapeHi(float2 p, float2 mo, float gain)
            {
                float f = fbm5(p + mo * 0.35, gain);
                float big = puffOf(p * 1.7 + float2(3.3, 1.1) - mo * 0.5);
                float bump = puffOf(p * 3.9 + float2(7.7, 2.9) + mo * 0.9);
                float puff = big * 0.74 + bump * 0.26 * (0.4 + 0.6 * big);     // 작은 돌기는 큰 덩어리 위에만 얹힘 (콜리플라워 모양)
                return lerp(f, f * 0.6 + puff * 0.6, _Detail);
            }

            // 구름 무늬 (가벼움): 그늘 계산용. 큰 모양만 같으면 되므로 잔 무늬는 뺌
            float shapeLo(float2 p, float2 mo)
            {
                float f = fbm3(p + mo * 0.35);
                float big = puffOf(p * 1.7 + float2(3.3, 1.1) - mo * 0.5);
                return lerp(f, f * 0.6 + big * 0.56, _Detail);
            }

            // 무늬 값 n · 띠 안 높이 m(0 아래 ~ 1 위) · 가로 좌표 → 밀도 (0 보다 크면 구름)
            //  깔린 구름: 위로 갈수록 두껍고 아래 가장자리가 들쭉날쭉
            //  뭉게구름 : 가로로 덩어리가 띄엄띄엄 있고(cov), 덩어리마다 바닥(m=0)에서 위로 봉긋하게 솟음
            float densityOf(float n, float m, float px)
            {
                float amt = saturate(_Amount);
                float dC = n * 0.9 + m * 0.45 - lerp(0.98, 0.36, amt);
                float cov = fbm3(float2(px * 0.42 + 5.2, 1.7));
                float c0 = lerp(0.8, 0.2, amt);
                float hx = smoothstep(c0 - 0.15, c0 + 0.15, cov);
                float dU = (hx * (0.22 + 1.15 * n) - m - 0.03) * 0.9;
                return lerp(dC, dU, _Form);
            }

            float2 toNoise(float2 vw)
            {
                return float2(vw.x * _Aspect * 0.62, vw.y * 1.5) * _Scale;
            }

            // 구름 틈 하나의 "열린 정도" (중심 1 → 가장자리 0).
            // 빛줄기가 지나가는 방향(_GapDir = 빛이 오는 위·오른쪽)으로 길쭉한 타원 — 빛이 구름 층을 뚫고 오는 통로처럼 보이게, 빛이 오는 쪽으로 더 길게 뻗는다
            float gapHole(float gx, float gs, float2 vp)
            {
                float2 d = float2((vp.x - gx) * _Aspect, vp.y - _GapY);
                float2 u = _GapDir.xy;
                float2 v = float2(-u.y, u.x);
                float du = dot(d, u);
                float dv = dot(d, v) / max(_GapR * gs, 0.004);                    // [2026-11-29] gs = 틈 크기 배율 (가는 빛줄기용 작은 틈)
                float ry = _GapRY * (0.35 + 0.65 * gs);
                float ru = du > 0.0 ? ry * 2.2 : ry * 0.6;
                du = du / max(ru, 0.001);
                return saturate(1.0 - length(float2(dv, du)));
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 막의 uv → 화면(뷰포트) 좌표 (막이 화면보다 조금 크므로 보정) → 월드 고정 좌표 (카메라가 움직인 만큼 구름은 반대로 밀림)
                float2 vp = (i.uv - 0.5) * _UVScale + 0.5;
                float2 vw = vp + _Scroll.xy;
                float thick = max(_Thick, 0.02);
                if (vw.y < _BandY - 0.12 || _Amount < 0.01 || _Opacity < 0.01) return half4(0, 0, 0, 0);

                float t = _Time.y * _Speed;
                float tm = _Time.y * _Morph * 0.03;
                float2 mo = float2(tm, tm * 0.6);
                float2 q = toNoise(vw);
                float soft = max(_Soft, 0.03);
                float2 L = normalize(_LightDir.xy + float2(0.0, 0.0001));

                // 큰 흐름: 저주파 노이즈로 좌표를 휘게 한다. 세로 휘어짐은 작게 줄여서 구름 덩어리가 대각선으로 쓸려 보이지 않게 함
                float2 wv = float2(fbm3(q * 0.3 + float2(t * 0.6, 3.1 + tm)), fbm3(q * 0.3 + float2(8.7 - tm, 1.9 - t * 0.4)));
                float2 wd = (wv - 0.5) * lerp(0.8, 1.6, _Detail);
                wd.y *= 0.4;
                float2 drift = wd + float2(t, 0.0);
                float2 p = q + drift;
                float gain = lerp(0.45, 0.62, _Detail);

                // ── 앞 구름 층
                float m = saturate((vw.y - _BandY) / thick);
                float n = shapeHi(p, mo, gain);
                float dens = densityOf(n, m, p.x);

                // 가장자리 흩날림: 얇은 곳만 잔 무늬로 깎아 실오라기처럼
                float edge = 1.0 - saturate(dens / (soft * 2.5));
                float wn = fbm3(p * 4.3 + (wv - 0.5) * 3.0 + float2(tm * 6.0, -tm * 4.0));
                dens -= _Wisp * 0.34 * wn * edge * step(0.0, dens + soft);

                float a = smoothstep(0.0, soft, dens);
                a *= smoothstep(0.0, 0.08, _Amount);
                // 아래 가장자리: 깔린 구름은 서서히 사라지고, 뭉게구름은 바닥이 평평하게 끊김 (무늬로 조금 들쭉날쭉)
                float baseY = _BandY + (n - 0.55) * 0.12 * thick;
                a *= smoothstep(baseY - lerp(0.045, 0.012, _Form), baseY + thick * lerp(0.3, 0.07, _Form), vw.y);

                // 빛: 해 쪽으로 두 걸음 더 간 자리의 밀도 = 해를 가리는 구름의 양 → 많이 가릴수록 그늘
                float stepK = clamp(2.2 / max(_Scale, 0.2), 0.5, 2.0);
                float2 off1 = float2(L.x / max(_Aspect, 0.1), L.y) * (0.028 * stepK);
                float2 off2 = float2(L.x / max(_Aspect, 0.1), L.y) * (0.075 * stepK);
                float2 p1 = toNoise(vw + off1) + drift;
                float2 p2 = toNoise(vw + off2) + drift;
                float m1 = saturate((vw.y + off1.y - _BandY) / thick);
                float m2 = saturate((vw.y + off2.y - _BandY) / thick);
                float d1 = saturate(densityOf(shapeLo(p1, mo), m1, p1.x) * 2.2);
                float d2 = saturate(densityOf(shapeLo(p2, mo), m2, p2.x) * 2.2);
                float occ = d1 * 0.6 + d2 * 0.4;
                float lit = exp(-occ * (1.2 + 3.6 * _Contrast));
                lit *= lerp(lerp(1.0, 0.7, _Contrast), 1.0, smoothstep(0.0, 0.55, m));      // 구름 바닥(아랫면)은 어둡게
                half3 sunCol = _ColorLit.rgb * lerp(half3(1, 1, 1), _SunColor.rgb * 1.12, _SunTint);
                half3 col = lerp(_ColorShade.rgb, sunCol, saturate(lit));
                float core = saturate(dens * 1.6);
                col *= lerp(1.0, 0.8, core * _Contrast * (1.0 - lit));                     // 두껍고 그늘진 구름 속은 조금 더 어둡게

                // 해 쪽 얇은 가장자리: 빛이 비쳐 은빛으로 빛남
                float thin = (1.0 - smoothstep(0.0, soft * 2.5, dens)) * a;
                col += lerp(_ColorLit.rgb, _SunColor.rgb, 0.5) * (thin * (1.0 - occ) * _Silver * 0.7);

                // ── 먼 구름 층 (더 작고 흐리고 납작하게 — 공기에 묻힌 느낌)
                float aF = 0.0;
                half3 colF = half3(0, 0, 0);
                if (_Far > 0.01)
                {
                    float2 driftF = wd * 0.5 + float2(t * 0.45 + 31.7, 12.3);
                    float2 qF = toNoise(vw) * 1.9;
                    float2 pF = qF + driftF;
                    float thickF = thick * 0.75;
                    float bandF = _BandY - 0.05;
                    float mF = saturate((vw.y - bandF) / thickF);
                    float nF = fbm5(pF + mo * 0.3, 0.5);
                    float dF = densityOf(nF, mF, pF.x) - 0.03;
                    aF = smoothstep(0.0, soft * 1.7, dF) * smoothstep(0.0, 0.08, _Amount);
                    aF *= smoothstep(bandF - 0.03, bandF + thickF * lerp(0.3, 0.1, _Form), vw.y);
                    float2 pF1 = toNoise(vw + off2) * 1.9 + driftF;
                    float nF1 = fbm3(pF1 + mo * 0.3);
                    float litF = saturate(0.62 - (nF1 - nF) * (2.0 + 4.0 * _Contrast));
                    colF = lerp(_ColorShade.rgb, sunCol, litF);
                    colF = lerp(colF, lerp(_ColorShade.rgb, _ColorLit.rgb, 0.7), 0.4);     // 멀수록 명암이 옅어짐
                    aF *= _Far * 0.8;
                }

                // 구름 틈 (빛줄기가 새어 나오는 자리)
                float hole = 0.0;
                hole = max(hole, gapHole(_GapsA.x, _GapScaleA.x, vw));
                hole = max(hole, gapHole(_GapsA.y, _GapScaleA.y, vw));
                hole = max(hole, gapHole(_GapsA.z, _GapScaleA.z, vw));
                hole = max(hole, gapHole(_GapsA.w, _GapScaleA.w, vw));
                hole = max(hole, gapHole(_GapsB.x, _GapScaleB.x, vw));
                hole = max(hole, gapHole(_GapsB.y, _GapScaleB.y, vw));
                hole = max(hole, gapHole(_GapsB.z, _GapScaleB.z, vw));
                hole = max(hole, gapHole(_GapsB.w, _GapScaleB.w, vw));
                // [2026-12-01] 틈이 오려 낸 타원처럼 보이지 않게: 구름 무늬(n)로 가장자리를 들쭉날쭉하게 하고, 넓게 서서히 얇아지게 하며,
                //   한가운데에도 구름이 조금 남게 함 (구멍이 아니라 "구름이 얇아진 자리"로 보임)
                float holeEdge = smoothstep(0.0, 0.2, hole);                 // 틈 바깥쪽은 반드시 0 으로 부드럽게 이어짐
                hole = saturate(hole * 1.15 + (n - 0.5) * 0.7) * holeEdge;
                hole = hole * hole * (3.0 - 2.0 * hole);
                hole *= 0.82 * _GapOpen;
                a *= (1.0 - hole);
                aF *= (1.0 - hole);

                // 틈 가장자리의 따뜻한 빛 테두리
                float rim = hole * (1.0 - hole) * 4.0 * (0.35 + n);   // 노이즈로 들쭉날쭉하게 (고른 고리처럼 보이지 않게)
                col += _RimColor.rgb * (rim * _Rim);

                // 앞 층을 먼 층 위에 겹침 (미리 곱한 알파)
                a *= _Opacity;
                aF *= _Opacity;
                half3 outCol = col * a + colF * aF * (1.0 - a);
                float outA = a + aF * (1.0 - a);
                return half4(outCol, outA);
            }
            ENDHLSL
        }
    }
}
