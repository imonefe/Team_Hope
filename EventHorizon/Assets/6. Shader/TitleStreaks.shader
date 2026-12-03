// [2026-12-03] 타이틀 배경 — 사선 빛줄기 셰이더 (시안 T4 그대로 옮김, 텍스처 없음)
//  TitleStreaksSetup 이 intro 씬 카메라 앞 큰 사각형에 붙임 (재질 4. Art/Materials/Title/M_TitleStreaks.mat)
//  카메라 화면 기준 월드 좌표로 그림 (직교 카메라: 화면 세로 = 1) → 사각형 크기 · 화면 비율과 상관없이 시안과 같은 비율
//  [04:55] 화면 UV(GetNormalizedScreenSpaceUV) 방식은 세로가 눌려 빛줄기가 세로 막대로만 나와서 교체
//  레이어: 바탕(가장자리 어둡게) → 사선 빛줄기 6겹(가운데 깊이만 선명, 앞 · 뒤는 번짐) → 흐린 빛 망울
//          → 꺾인 네온선 2줄 → 가로 빛 띠 + 흐르는 점선
//  시점: 마우스 대신 혼자 천천히 흔들림 (_Drift) — 가까운 겹일수록 크게 움직여 깊이감
//  시간: 퍼즈 시간 규칙 (_Time.y - _EHPauseOffset)
//  색: 시안(브라우저)과 같은 계산을 감마 공간에서 하고 마지막에 리니어로 바꿈 → 시안과 같은 밝기
Shader "EventHorizon/TitleStreaks"
{
    Properties
    {
        _Deep ("바탕 색", Color) = (0.086, 0.051, 0.020, 1)
        _Glow ("빛줄기 색", Color) = (0.784, 0.569, 0.247, 1)
        _Hot ("뜨거운 심 색", Color) = (1, 0.902, 0.710, 1)
        _Amount ("빛줄기 양", Range(0.4, 2)) = 1
        _Blur ("초점 번짐", Range(0, 1)) = 0.6
        _Band ("가로 빛 띠 세기", Range(0, 2)) = 1
        _BandY ("가로 빛 띠 높이 (화면 세로 1 기준, 0 = 가운데, + = 위)", Range(-0.5, 0.5)) = 0.08
        _Drift ("시점 흔들림 (깊이감)", Range(0, 1)) = 0.5
        _Speed ("속도", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Background" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Glow, _Hot;
                float _Amount, _Blur, _Band, _BandY, _Drift, _Speed;
            CBUFFER_END
            float _EHPauseOffset;   // PauseClock 전역

            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };

            V vert (A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(ws);
                // 카메라 가운데 0, 화면 세로 1 (직교 크기 = 세로 절반)
                o.p = (ws.xy - _WorldSpaceCameraPos.xy) / max(2.0 * unity_OrthoParams.y, 1e-3);
                return o;
            }

            float h1 (float n) { return frac(sin(n * 127.1 + 3.7) * 43758.5453); }
            float h2 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 rot (float2 p, float a) { float c = cos(a), s = sin(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }
            float segD (float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float h = clamp(dot(pa, ba) / max(dot(ba, ba), 1e-4), 0.0, 1.0);
                return length(pa - ba * h);
            }
            float3 toGamma (float3 c)
            {
            #if defined(UNITY_COLORSPACE_GAMMA)
                return c;
            #else
                return LinearToSRGB(c);
            #endif
            }

            float4 frag (V i) : SV_Target
            {
                float2 p = i.p;
                float aspect = unity_OrthoParams.x / max(unity_OrthoParams.y, 1e-3);
                float t = (_Time.y - _EHPauseOffset) * _Speed + 12.0;
                // 마우스 대신 혼자 떠도는 시점 (시안의 자동 흔들림과 같음)
                float2 m = float2(0.3 * sin(t * 0.37) * aspect, 0.24 * sin(t * 0.53 + 1.1));
                float par = _Drift;

                float3 deep = toGamma(_Deep.rgb), glow = toGamma(_Glow.rgb), hotC = toGamma(_Hot.rgb);

                // 바탕
                float vig = smoothstep(1.35, 0.1, length(p * float2(0.75, 1.15)));
                float3 col = deep * (0.25 + 0.8 * vig);
                float light = 0.0;
                float hot = 0.0;

                // 사선 빛줄기 — 먼 겹 → 가까운 겹, 가운데 깊이만 선명
                [unroll]
                for (int L = 0; L < 6; L++)
                {
                    float z = L / 5.0;
                    float2 q = rot(p - m * par * (0.02 + 0.14 * z), 0.92);
                    float dens = lerp(7.0, 1.8, z) * _Amount;
                    float cy = q.y * dens + L * 3.7;
                    float id = floor(cy);
                    float fy = frac(cy) - 0.5;
                    float a = h1(id + L * 17.0);
                    float b = h1(id * 1.7 + L * 5.3 + 2.0);
                    float c = h1(id * 2.3 + L * 9.1 + 4.0);
                    float on = step(0.62, a);
                    float off = (b - 0.5) * 0.5;
                    float focus = abs(z - 0.55);
                    float w = (0.015 + _Blur * focus * 0.32) * dens * 0.35;
                    float dy = (fy - off) / max(w, 1e-3);
                    float prof = exp(-dy * dy);
                    float len = lerp(0.5, 1.8, c);
                    float sp = (0.12 + 0.45 * z) * (0.6 + b);
                    float u = q.x * 0.55 - t * sp + c * 10.0;
                    float cell = frac(u / (len * 2.0));
                    float seg = smoothstep(0.0, 0.1, cell) * smoothstep(0.5, 0.3, cell);
                    float dim = lerp(0.3, 1.0, z) / (1.0 + focus * _Blur * 5.0);
                    light += on * prof * seg * dim;
                    float dc = (fy - off) / max(w * 0.22, 1e-3);
                    hot += on * seg * exp(-dc * dc) * saturate(1.0 - focus * 2.6) * 0.9;
                }

                // 흐린 빛 망울
                float2 g = (p - m * par * 0.05) * 3.2 + float2(t * 0.04, -t * 0.05);
                float2 gi = floor(g);
                float2 gf = frac(g) - 0.5;
                float2 go = float2(h2(gi + 3.1), h2(gi + 7.7)) - 0.5;
                light += step(0.78, h2(gi)) * smoothstep(0.32, 0.06, length(gf - go * 0.4)) * 0.35;

                // 꺾인 네온선 2줄
                float neon = 0.0;
                float core = 0.0;
                [unroll]
                for (int k = 0; k < 2; k++)
                {
                    float fk = k;
                    float2 o = lerp(float2(-0.62, 0.08), float2(0.58, -0.30), fk) + float2(sin(t * 0.11 + fk * 2.0), cos(t * 0.09 + fk)) * 0.03;
                    float2 a0 = o + float2(-0.55, 0.72) * 1.6;
                    float2 b0 = o;
                    float2 c0 = o + float2(0.16, -0.02);
                    float2 d0 = c0 + float2(0.62, -0.74) * 1.6;
                    float2 pp = p - m * par * 0.1;
                    float d = min(segD(pp, a0, b0), min(segD(pp, b0, c0), segD(pp, c0, d0)));
                    float fl = 0.75 + 0.25 * sin(t * 0.7 + fk * 3.0);
                    neon += (exp(-d * 70.0) * 0.8 + exp(-d * 14.0) * 0.18) * fl;
                    core += exp(-d * 420.0) * fl;
                }

                // 가로 빛 띠 + 흐르는 점선
                float by = p.y - _BandY;
                float band = exp(-by * by / 0.0012) * 0.35 + exp(-by * by / 0.012) * 0.10;
                [unroll]
                for (int j = 0; j < 3; j++)
                {
                    float fj = j;
                    float yy = (fj - 1.0) * 0.042;
                    float fq = 2.6 + fj * 2.1;
                    float x = p.x * fq - t * (0.06 + 0.05 * fj) + fj * 0.37;
                    float fr = frac(x);
                    float dash = smoothstep(0.0, 0.06, fr) * smoothstep(0.55, 0.42, fr) * step(0.35, h1(floor(x) + fj * 11.0));
                    float ly = (by - yy) / 0.007;
                    band += dash * exp(-ly * ly) * 0.9;
                }
                light += band * _Band;
                hot += band * _Band * 0.25;

                // 시안의 마우스 빛 (자동 시점 위치)
                light += exp(-length(p - m) * 6.0) * 0.12;

                col += glow * (light * 1.1 + neon) + hotC * (hot + core * 1.4);
                col = 1.0 - exp(-col * 1.3);
            #if !defined(UNITY_COLORSPACE_GAMMA)
                col = SRGBToLinear(col);
            #endif
                return float4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
