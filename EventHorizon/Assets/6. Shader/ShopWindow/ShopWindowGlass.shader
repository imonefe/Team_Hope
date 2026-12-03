// [2026-12-02 추가] 상점 유리창 유리 — 원래 유리 면을 잘라낸 자리에 그리는 반투명 유리 한 장 (ShopWindowView 가 그림)
// [2026-12-02 5차] 얼룩(노이즈) 제거 → 실제 유리처럼: 옅은 색 + 위가 살짝 밝은 반사 + 부드러운 반사 띠 + 가는 긁힘(기스)
//   + 철제 문양틀과 유리 사이 틈새 그림자: 유리창 FBX 의 AO 텍스처(유리 면 부분)를 그대로 읽어, 문양틀 바로 옆을 부드럽게 어둡게 함.
//   (사각형 좌표 → 모듈 로컬 x · 높이 → AO 텍스처 UV 로 바꿈. 값은 FBX 에서 잰 것: UV = 0.029423 × 위치 + (0.249638, 0.543074))
//   미리 곱한 알파(Blend One OneMinusSrcAlpha)로 "뒤를 어둡게 + 유리 색 더하기"를 한 번에 함.
Shader "EventHorizon/ShopWindowGlass"
{
    Properties
    {
        _Tint ("유리 색", Color) = (0.55, 0.62, 0.68, 1)
        _Opacity ("유리 투명도", Range(0, 1)) = 0.08
        _Reflect ("위쪽 반사 밝기", Range(0, 1)) = 0.12
        _Sheen ("반사 띠 세기", Range(0, 1)) = 0.12
        _SheenWidth ("반사 띠 굵기", Range(0.02, 0.5)) = 0.18
        _SheenAngle ("반사 띠 기울기", Range(0, 1.5)) = 0.35
        _EdgeDark ("가장자리 어둡게", Range(0, 1)) = 0
        _ScratchAmount ("긁힘 양", Range(0, 1)) = 0.35
        _ScratchStrength ("긁힘 밝기", Range(0, 1)) = 0.3
        _ScratchSize ("긁힘 길이 (월드)", Range(0.1, 3)) = 0.7
        _GapShadow ("틈새 그림자 세기", Range(0, 1)) = 0.75
        _GapBlur ("틈새 그림자 부드러움", Range(0, 4)) = 1.5
        _GapColor ("틈새 그림자 색", Color) = (0.03, 0.025, 0.02, 1)
        _OcclusionTex ("유리창 AO 텍스처 (ShopWindow_AO)", 2D) = "white" {}
        // [2026-12-03 추가] 로비용 (기본 0 = 1스테이지 상점은 예전과 똑같음)
        _GapOnGlass ("틈새 그림자를 유리 색에도", Range(0, 1)) = 0
        _FrameShadow ("가장자리(틀 둘레) 그림자", Range(0, 1)) = 0
        _FrameShadowWidth ("가장자리 그림자 폭 (월드)", Range(0.05, 3)) = 0.6
        _ScratchMaxLen ("긁힘 최대 길이 (월드, 0 = 제한 없음)", Range(0, 3)) = 0
        _Visibility ("유리 보이는 정도 (0 = 완전 투명)", Range(0, 1)) = 1   // [2026-12-03] 기본 1 = 상점 그대로
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_OcclusionTex); SAMPLER(sampler_OcclusionTex);
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint; half _Opacity; half _Reflect; half _Sheen; half _SheenWidth; half _SheenAngle; half _EdgeDark;
            half _ScratchAmount; half _ScratchStrength; half _ScratchSize; half _GapShadow; half _GapBlur; half4 _GapColor;
            float4 _OcclusionTex_ST;
            half _GapOnGlass; half _FrameShadow; half _FrameShadowWidth; half _ScratchMaxLen; half _Visibility;   // [2026-12-03]
        CBUFFER_END
        struct Attributes { float3 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 q : TEXCOORD0; };
        Varyings Vert(Attributes v)
        {
            Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS); o.q = v.positionOS.xy; return o;
        }
        float2 Hash2(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453); }
        float Hash1(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 15731.743); }
        // 칸마다 확률적으로 가는 선분 하나 → 주변 3×3 칸까지 보고 가장 가까운 긁힘의 밝기
        float Scratches(float2 p)
        {
            float cell = max(_ScratchSize, 0.05);
            float2 g = floor(p / cell);
            float best = 0;
            [unroll] for (int y = -1; y <= 1; y++)
            [unroll] for (int x = -1; x <= 1; x++)
            {
                float2 c = g + float2(x, y);
                if (Hash1(c) > _ScratchAmount) continue;
                float2 r = Hash2(c);
                float ang = r.x * 6.2831853;
                float2 dir = float2(cos(ang), sin(ang));
                float2 mid = (c + 0.5 + (Hash2(c + 7.1) - 0.5) * 0.8) * cell;
                float len = cell * (0.35 + r.y * 0.9);
                if (_ScratchMaxLen > 0.001 && len * 2.0 > _ScratchMaxLen) continue;   // [2026-12-03] 긴(큰) 긁힘은 빼기
                float2 d = p - mid;
                float t = clamp(dot(d, dir), -len, len);
                float dist = length(d - dir * t);
                float w = cell * 0.012 * (0.6 + r.y);
                float fade = 1.0 - abs(t) / len;                  // 긁힘 끝으로 갈수록 가늘고 옅게
                best = max(best, (1.0 - smoothstep(0.0, w, dist)) * (0.35 + 0.65 * fade) * (0.5 + 0.5 * Hash1(c + 3.3)));
            }
            return best;
        }
        half4 Frag(Varyings i) : SV_Target
        {
            float2 uv = i.q * 0.5 + 0.5;
            // 모듈 로컬 좌표 (가로: 가운데 기준, 세로: 모듈 바닥 기준) — ShopWindowView 의 네모 크기(반폭 3.5, 높이 15.2)와 맞춤
            float2 pos = float2(-5.0 + i.q.x * 3.5, uv.y * 15.2);
            float2 aoUV = pos * 0.029423 + float2(0.249638, 0.543074);
            half ao = SAMPLE_TEXTURE2D_BIAS(_OcclusionTex, sampler_OcclusionTex, aoUV, _GapBlur).r;
            half gap = saturate((1.0 - ao) * _GapShadow);
            // [2026-12-03] 틀 둘레 그림자: 유리 네 변에서 안쪽으로 폭만큼 부드럽게 어둡게
            float edgeDist = min((1.0 - abs(i.q.x)) * 3.5, (1.0 - abs(i.q.y)) * 7.6);
            gap = saturate(1.0 - (1.0 - gap) * (1.0 - _FrameShadow * (1.0 - smoothstep(0.0, max(_FrameShadowWidth, 0.01), edgeDist))));

            float k = uv.x + uv.y * _SheenAngle;
            float wd = max(_SheenWidth, 0.005);
            float sh = (1.0 - smoothstep(0.0, wd, abs(k - 0.42))) + 0.5 * (1.0 - smoothstep(0.0, wd * 0.45, abs(k - 0.7)));
            float refl = _Reflect * smoothstep(0.2, 1.0, uv.y);                       // 위쪽이 살짝 밝게 비침
            float scr = Scratches(pos) * _ScratchStrength;
            float edge = pow(saturate(abs(i.q.x)), 5.0) * _EdgeDark;

            half3 glassCol = _Tint.rgb * (1.0 - edge) + (sh * _Sheen + refl) * half3(1, 0.98, 0.95) + scr;
            glassCol = lerp(glassCol, _GapColor.rgb, gap * _GapOnGlass);   // [2026-12-03] 뿌연 유리 위에도 그림자가 보이게
            half glassA = saturate(_Opacity + sh * _Sheen * 0.5 + refl * 0.5 + scr * 0.8 + edge * 0.5);
            // 미리 곱한 알파: 뒤를 (1-a)만큼 남기고, 그 위에 틈새 그림자 → 유리 색 순서로 얹음
            half aTot = 1.0 - (1.0 - glassA) * (1.0 - gap);
            half3 colPremul = glassCol * glassA + _GapColor.rgb * gap * (1.0 - glassA);
            return half4(colPremul, aTot) * _Visibility;   // [2026-12-03] 미리 곱한 알파라 통째로 곱하면 그만큼 투명해짐
        }
        ENDHLSL
        Pass
        {
            Name "GlassForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
