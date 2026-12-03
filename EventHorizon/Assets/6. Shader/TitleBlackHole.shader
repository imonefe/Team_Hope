// [2026-12-03] 타이틀 배경 블랙홀 — 텍스처 없이 계산 (TitleBlackHoleSetup 이 타이틀 고리 뒤 사각형에 붙임)
//  좌표 p : 사각형 가운데 0, 단위 = 월드 (사각형 크기 _Size 와 같게)
//  레이어 (아래 → 위)
//   ① 옅은 별
//   ② 휘어 보이는 뒤쪽 원반 (중력 렌즈 — 구멍 위 · 아래로 감싸는 빛 띠)
//   ③ 사건의 지평선 (검은 원, 알파로 뒤를 덮음)
//   ④ 광자 고리 (구멍 가장자리 가는 빛)
//   ⑤ 앞쪽 강착 원반 (기울어진 납작한 띠, 왼쪽이 더 밝음 = 다가오는 쪽, 흐르는 결)
//  출력: 색은 더하기, 알파는 검은 원만 (Blend One OneMinusSrcAlpha)
Shader "EventHorizon/TitleBlackHole"
{
    Properties
    {
        _Size ("사각형 가로 · 세로 (월드, 스크립트와 같게)", Vector) = (20, 11, 0, 0)
        _Horizon ("사건의 지평선 반지름", Float) = 1.9
        _DiskIn ("원반 안쪽 반지름", Float) = 2.3
        _DiskOut ("원반 바깥 반지름", Float) = 7.5
        _Tilt ("원반 기울기 (작을수록 납작)", Range(0.05, 1)) = 0.16
        [HDR] _DiskColor ("원반 색 (HDR)", Color) = (2.2, 1.45, 0.65, 1)
        [HDR] _HotColor ("원반 안쪽 뜨거운 색 (HDR)", Color) = (3.2, 2.9, 2.4, 1)
        [HDR] _RingColor ("광자 고리 색 (HDR)", Color) = (2.6, 2.3, 1.9, 1)
        _LensBright ("휘어진 뒤쪽 원반 밝기", Range(0, 2)) = 0.8
        _Doppler ("좌우 밝기 차이", Range(0, 1)) = 0.55
        _FlowSpeed ("원반 흐름 속도", Float) = 0.6
        _StarBright ("별 밝기 (0 = 끔)", Range(0, 1)) = 0.35
        _Brightness ("전체 밝기", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Size;
                float _Horizon, _DiskIn, _DiskOut, _Tilt;
                float4 _DiskColor, _HotColor, _RingColor;
                float _LensBright, _Doppler, _FlowSpeed, _StarBright, _Brightness;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };

            V vert (A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.p = (i.uv - 0.5) * _Size.xy;
                return o;
            }

            float hash (float2 q) { return frac(sin(dot(q, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise (float2 q)
            {
                float2 i = floor(q), f = frac(q);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            // 원반 무늬: 반지름 r, 각도 a 에서의 밝기 (안쪽일수록 빠르게 돎)
            float diskPattern (float r, float a, float t)
            {
                float spin = t * _FlowSpeed * 3.0 / max(r, 0.5);
                float2 q = float2(a * 3.0 + spin, r * 2.2);
                float n = vnoise(q * float2(2.0, 3.0)) * 0.6 + vnoise(q * float2(5.0, 9.0)) * 0.4;
                float streak = 0.55 + 0.45 * sin(r * 9.0 - spin * 2.0 + n * 3.0);
                return saturate(n * 0.7 + streak * 0.5);
            }

            float4 frag (V i) : SV_Target
            {
                float2 p = i.p;
                float t = _Time.y;
                float d = length(p);
                float3 col = 0;

                // ① 별
                float2 sc = floor(p * 9.0);
                float st = hash(sc);
                float2 sf = frac(p * 9.0) - 0.5;
                col += step(0.985, st) * smoothstep(0.12, 0.0, length(sf)) * _StarBright * (0.6 + 0.4 * sin(t * 2.0 + st * 40.0));

                // ② 휘어진 뒤쪽 원반 — 구멍을 위아래로 감싸는 띠 (반지름 _Horizon*1.15 ~ *1.9)
                float lr = d / _Horizon;
                float ang = atan2(p.y, p.x);
                float lensBand = smoothstep(1.08, 1.2, lr) * (1.0 - smoothstep(1.55, 2.1, lr));
                float topBias = 0.55 + 0.45 * saturate(p.y / max(d, 1e-3) * 1.2 + 0.4);
                float lensPat = diskPattern(lr * 2.5, ang, t);
                float dop = 1.0 + _Doppler * (-p.x / max(d, 1e-3));
                col += _DiskColor.rgb * lensBand * topBias * lensPat * _LensBright * dop;

                // ③ 사건의 지평선 (검은 원)
                float hole = 1.0 - smoothstep(_Horizon * 0.97, _Horizon * 1.01, d);

                // ④ 광자 고리
                float ring = exp(-pow((d - _Horizon * 1.04) / (_Horizon * 0.025), 2.0));
                col = col * (1.0 - hole) + _RingColor.rgb * ring;

                // ⑤ 앞쪽 강착 원반 — 기울어진 띠. 아래 절반(앞쪽)은 구멍 위에도 그림, 위 절반은 구멍 밖에서만
                float2 dp = float2(p.x, p.y / _Tilt);
                float r = length(dp);
                float da = atan2(dp.y, dp.x);
                float inDisk = smoothstep(_DiskIn, _DiskIn * 1.08, r) * (1.0 - smoothstep(_DiskOut * 0.7, _DiskOut, r));
                float front = p.y < 0 ? 1.0 : (1.0 - hole);
                float heat = saturate(1.0 - (r - _DiskIn) / (_DiskOut - _DiskIn));
                float pat = diskPattern(r, da, t);
                float dopD = 1.0 + _Doppler * (-p.x / max(r, 1e-3));
                float3 dcol = lerp(_DiskColor.rgb, _HotColor.rgb, heat * heat) * (0.35 + 0.65 * pat) * heat * dopD;
                col += dcol * inDisk * front;

                float a = hole * (p.y < 0 ? (1.0 - inDisk * 0.85) : 1.0);
                return float4(col * _Brightness, saturate(a));
            }
            ENDHLSL
        }
    }
}
