// [2026-11-28] 1스테이지 06 제본실 — 날아다니는 종이 셰이더 (Room1SPaperFlutter 가 쓴다).
// 텍스처 없이 코드로 그린다: 모서리 둥근 종이 · 글줄 · 제목 막대 · 접힌 모서리(가끔) · 앞뒤 면.
// 굴곡(_Bend) = 종이가 휘어 말린 정도, 일렁임(_Ripple) = 표면이 물결치는 정도. 정점을 구부리므로 메시는 격자 판(Room1SPaperFlutter 가 만듦)이어야 한다.
// 종이 한 장마다 달라지는 값(_Seed · _Fade)은 MaterialPropertyBlock 으로 들어온다.
Shader "EventHorizon/Room1S/MoodPaper"
{
    Properties
    {
        _Color ("Paper", Color) = (0.9, 0.86, 0.74, 1)
        _Color2 ("Paper (other tone)", Color) = (0.78, 0.74, 0.62, 1)
        _Ink ("Ink", Color) = (0.27, 0.25, 0.23, 1)
        _Bend ("Bend", Range(0, 2)) = 0.7
        _Ripple ("Ripple", Range(0, 2)) = 0.8
        _FlutterTime ("Flutter Time", Float) = 0
        _Aspect ("Aspect (h/w)", Float) = 1.35
        _Seed ("Seed", Float) = 0.5
        _Fade ("Fade", Range(0, 1)) = 1
        _Boost ("Boost", Float) = 1
        [HideInInspector] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Paper"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Color2;
                half4 _Ink;
                float _Bend;
                float _Ripple;
                float _FlutterTime;
                float _Aspect;
                float _Seed;
                float _Fade;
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
                float3 normalWS : TEXCOORD1;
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

            // qo = 종이 가운데를 0 으로 한 위치(가로 폭 1 기준 단위). 반환 = 앞쪽(-z)으로 튀어나온 높이
            float BendH(float2 qo)
            {
                float seed = _Seed;
                float T = _FlutterTime;
                float a = frac(seed * 3.713) * 6.2831853;
                float2 d = float2(cos(a), sin(a));
                float2 e = float2(-d.y, d.x);
                float t1 = dot(qo, d);
                float t2 = dot(qo, e);
                float k = lerp(0.7, 1.3, frac(seed * 91.7));
                float tw = (frac(seed * 53.1) - 0.5) * 2.0;
                // 큰 휘어짐: 한 방향으로 둥글게 말리고 살짝 비틀림
                float h = _Bend * (0.7 * k * t1 * t1 + 0.45 * tw * t1 * t2 - 0.04);
                // 일렁임: 가장자리로 갈수록 크게 물결침
                float edge = 0.35 + 0.65 * saturate(length(qo) * 1.6);
                float w1 = sin(t1 * 9.0 + T * 2.1 + seed * 40.0);
                float w2 = sin(t2 * 7.5 - T * 1.6 + seed * 23.0);
                h += _Ripple * 0.05 * edge * (0.65 * w1 + 0.45 * w2);
                // 숨쉬듯 휘어진 정도가 오르내림
                h *= 1.0 + 0.2 * sin(T * 1.3 + seed * 11.0);
                return h;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 qo = (v.uv - 0.5) * float2(1.0, _Aspect);
                float h = BendH(qo);
                float e = 0.01;
                float hx = (BendH(qo + float2(e, 0.0)) - BendH(qo - float2(e, 0.0))) / (2.0 * e);
                float hy = (BendH(qo + float2(0.0, e)) - BendH(qo - float2(0.0, e))) / (2.0 * e);
                float3 pos = v.positionOS.xyz;
                pos.z -= h;
                o.positionCS = TransformObjectToHClip(pos);
                o.normalWS = TransformObjectToWorldNormal(normalize(float3(-hx, -hy, -1.0)));
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i, bool facing : SV_IsFrontFace) : SV_Target
            {
                float2 uv = i.uv;
                float seed = _Seed;

                // ── 모양: 모서리 둥근 사각형
                float2 hs = float2(0.5, _Aspect * 0.5);
                float2 p = (uv - 0.5) * float2(1.0, _Aspect);
                float rad = 0.03;
                float2 dq = abs(p) - (hs - rad);
                float sd = length(max(dq, 0.0)) + min(max(dq.x, dq.y), 0.0) - rad;   // 음수 = 안쪽
                float mask = smoothstep(0.006, -0.006, sd);
                float edge = smoothstep(0.0, 0.025, -sd);                              // 가장자리에서 0

                // ── 접힌 모서리 (일부 종이만, 오른쪽 위)
                float2 nuv = p / hs;                                                   // -1..1
                bool dog = frac(seed * 17.3) > 0.62;
                float fold = 1.57;
                float cu = nuv.x + nuv.y;
                float flap = 0.0;
                float foldLine = 0.0;
                if (dog)
                {
                    mask *= step(cu, fold);
                    float2 fl = nuv - (fold - 1.0);
                    flap = step(0.0, fl.x) * step(0.0, fl.y) * step(cu, fold) * mask;
                    foldLine = smoothstep(0.05, 0.0, abs(cu - fold)) * mask;
                }

                // ── 종이 바탕색 (장마다 두 색 사이) + 섬유 무늬
                float3 paper = lerp(_Color.rgb, _Color2.rgb, frac(seed * 13.7));
                float fiber = 0.94 + 0.06 * vnoise(uv * float2(18.0, 24.0) + seed * 50.0);
                paper *= fiber;

                // ── 글줄 (앞면)
                float lx = (uv.x - 0.13) / 0.74;
                float ly = (uv.y - 0.08) / 0.82;
                float ink = 0.0;
                if (lx > 0.0 && lx < 1.0 && ly > 0.0 && ly < 1.0)
                {
                    float rowF = (1.0 - ly) * 10.0;
                    float row = floor(rowF);
                    float fr = frac(rowF);
                    float hr = hash21(float2(row + 1.7, seed * 19.0));
                    float rowLen = lerp(0.5, 1.0, hr);
                    float gapRow = step(0.84, hash21(float2(row + 31.0, seed * 7.0)));
                    float thick = step(0.26, fr) * step(fr, 0.62);
                    float line1 = thick * step(lx, rowLen) * (1.0 - gapRow);
                    // 첫 줄 = 제목 막대
                    float title = step(row, 0.5) * step(lx, 0.3 + 0.3 * frac(seed * 5.3)) * step(0.1, fr) * step(fr, 0.8);
                    ink = saturate(line1 * 0.62 * step(0.5, row) + title * 0.82);
                }

                // ── 앞뒤 면: 뒷면은 살짝 어둡고 글줄이 비쳐 보임
                float side = facing ? 1.0 : 0.0;
                float backInk = 0.0;
                if (side < 0.5)
                {
                    float lxm = (1.0 - uv.x - 0.13) / 0.74;
                    float rowF2 = (1.0 - ly) * 10.0;
                    float row2 = floor(rowF2);
                    float fr2 = frac(rowF2);
                    float hr2 = hash21(float2(row2 + 1.7, seed * 19.0));
                    backInk = step(0.0, lxm) * step(lxm, lerp(0.5, 1.0, hr2)) * step(0.26, fr2) * step(fr2, 0.62) * step(0.0, ly) * step(ly, 1.0) * 0.14;
                    ink = backInk;
                    paper *= 0.9;
                }

                // ── 접힌 부분은 뒷면이 보이므로 조금 다른 색, 접힌 선은 어둡게
                paper = lerp(paper, paper * 0.86, flap);
                ink *= (1.0 - flap);

                // ── 빛: 고정된 가짜 빛으로 휘어진 면이 밝고 어둡게 (양면)
                float3 n = normalize(i.normalWS);
                float3 L = normalize(float3(-0.35, 0.6, -0.7));
                float dl = abs(dot(n, L));
                float lum = lerp(0.6, 1.1, dl);

                float3 col = lerp(paper, _Ink.rgb, ink);
                col *= lum;
                col *= (0.8 + 0.2 * edge);                    // 가장자리 살짝 어둡게
                col *= (1.0 - 0.28 * foldLine);
                col *= _Boost;

                half a = (half)(mask * _Fade * 0.97);
                return half4((half3)col, a);
            }
            ENDHLSL
        }
    }
}
