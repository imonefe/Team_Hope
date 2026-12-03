// [2026-12-01 신규] 최종 보스 고리 파동의 화면 왜곡 — 고리 둘레를 물결처럼 일그러뜨림
//  기존 화면 왜곡 시스템(ScreenDistortFeature + ScreenDistortSource)을 그대로 씀:
//   ScreenDistortFeature 가 지금 화면을 _CameraSortingLayerTexture 로 복사한 뒤 이 오브젝트를 'Universal2D' 패스로 그림
//  사각형 하나 (FinalBossRingWave 가 크기를 (반지름 + 여유) × 2 로 맞춤)
//  각 픽셀: x = 파동 중심까지 거리 − 지금 반지름
//    밀어냄 disp = _Amount × (마루 exp(−(x/w)²) − _TroughMix × 골 exp(−((x + 1.6w)/w)²))
//    → 고리 바로 위는 바깥으로 볼록, 조금 안쪽은 오목 = 물결 한 겹
//    화면은 '중심 쪽으로 disp 만큼 당긴 자리'를 읽어 옴. _Amount 가 음수면 반대로 빨려 드는 느낌
//  _Radius · _Amount 는 스크립트가 넣음
//  [2026-12-02 수정] 응축 빨려 듦(_Inflow*): 색 없이 왜곡만. 검기 왜곡처럼 결(줄무늬)이 화면을 끌고 감
//    원 중심을 향한 가는 세로 결(각도 방향으로 촘촘 · 반지름 방향으로 길쭉한 노이즈)이 바깥 둘레(_InflowOuter)에서 가운데로 흘러 들어감
//    결이 있는 자리의 화면을 가운데 쪽으로 끌어당김 (밀어냄 음수 = 바깥 화면을 읽어 옴 → 안으로 끌려온 것처럼 보임)
//    + _InflowPull 만큼 화면 전체를 가운데로 당김. 바깥 끝 · 정중앙은 부드럽게 0
Shader "EventHorizon/FBRingDistort"
{
    Properties
    {
        _Width ("물결 폭 (월드)", Float) = 1.1
        _TroughMix ("안쪽 골 세기", Range(0, 1)) = 0.5
        [HDR] _GlowColor ("마루 빛 (HDR, 0 = 없음)", Color) = (0.25, 0.18, 0.06, 1)
        _Radius ("지금 반지름 (스크립트가 넣음)", Float) = 3
        _Amount ("밀어내는 양 (월드, 스크립트가 넣음)", Float) = 0.3

        [Header(Inflow streaks while charging)]
        _StreakCount ("[2026-12-02] 결 개수 (한 바퀴, 정수)", Float) = 70
        _StreakLength ("[2026-12-02] 결 짧기 (클수록 짧은 결이 많음, 반지름 기준)", Float) = 2.2
        _StreakSharp ("[2026-12-02] 결 날카로움 (클수록 가늘고 또렷)", Range(1, 6)) = 2.5
        _InflowCenterBoost ("[2026-12-02] 가운데로 갈수록 세지는 정도", Range(0, 3)) = 1
        _InflowAmount ("응축 끌어당김 세기 (월드, 스크립트가 넣음)", Float) = 0
        _InflowPull ("가운데로 당김 (월드, 스크립트가 넣음)", Float) = 0
        _InflowOuter ("응축 바깥 반지름 (스크립트가 넣음)", Float) = 8
        _InflowPhase ("응축 흐름 위치 (스크립트가 넣음)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            // ScreenDistortFeature 가 화면 복사 직후에 그리는 패스 이름 (일반 3D 그리기에서는 빠짐)
            Name "FBRingDistort"
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 centerWS : TEXCOORD1; };

            TEXTURE2D(_CameraSortingLayerTexture); SAMPLER(sampler_CameraSortingLayerTexture);
            CBUFFER_START(UnityPerMaterial)
                float _Width, _TroughMix, _Radius, _Amount;
                half4 _GlowColor;
                float _StreakCount, _StreakLength, _StreakSharp, _InflowCenterBoost, _InflowAmount, _InflowPull, _InflowOuter, _InflowPhase;   // [2026-12-02]
            CBUFFER_END

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(i.positionOS.xyz);
                o.centerWS = TransformObjectToWorld(float3(0, 0, 0));
                o.positionCS = TransformWorldToHClip(o.posWS);
                return o;
            }

            // [2026-12-02] 값 노이즈 (x 는 period 로 이어 붙임 → 한 바퀴 돌아도 이음매 없음)
            float Hash21 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float VNoise (float2 p, float period)
            {
                float2 i = floor(p); float2 f = frac(p);
                float2 u2 = f * f * (3.0 - 2.0 * f);
                float x0 = fmod(i.x, period), x1 = fmod(i.x + 1.0, period);
                float a = Hash21(float2(x0, i.y)),       b = Hash21(float2(x1, i.y));
                float c = Hash21(float2(x0, i.y + 1.0)), d = Hash21(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, u2.x), lerp(c, d, u2.x), u2.y);
            }

            float2 ScreenUV (float3 p)
            {
                float4 c = TransformWorldToHClip(p);
                float4 s = ComputeScreenPos(c);
                return s.xy / s.w;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 off = i.posWS.xy - i.centerWS.xy;
                float d = length(off);
                float2 dir = d > 1e-4 ? off / d : float2(1, 0);
                float w = max(_Width, 1e-3);
                float x = d - _Radius;
                float crest = exp(-(x / w) * (x / w));
                float trough = exp(-((x + 1.6 * w) / w) * ((x + 1.6 * w) / w));
                float disp = _Amount * (crest - _TroughMix * trough);

                // [2026-12-02] 응축 물결 — 바깥 둘레에서 가운데로 빨려 듦
                float inflowOn = step(1e-4, abs(_InflowAmount) + abs(_InflowPull));
                float u = d / max(_InflowOuter, 1e-3);
                float env = smoothstep(1.0, 0.72, u) * smoothstep(0.0, 0.15, u) * inflowOn;
                // 결: 각도 방향으로 촘촘(가는 세로선) · 반지름 방향으로 길쭉, 흐름 위치가 커지면 안쪽으로 흘러 듦
                float n = max(1.0, floor(_StreakCount));
                float ang = (atan2(off.y, off.x) / 6.2831853 + 0.5) * n;
                float rr = u * max(_StreakLength, 0.01) + _InflowPhase;
                float sn = VNoise(float2(ang, rr), n) * 0.65 + VNoise(float2(ang * 2.0 + 17.0, rr * 1.7 + 5.0), n * 2.0) * 0.35;
                float streak = pow(saturate(sn * 1.6 - 0.45), _StreakSharp);
                float centerK = 1.0 + _InflowCenterBoost * (1.0 - saturate(u));
                disp -= env * (_InflowAmount * centerK * streak + _InflowPull * (1.0 - u));   // 음수 = 안으로 끌려옴
                if (d < 1e-3) disp = 0;

                // 이 픽셀이 읽어 올 자리 = 중심 쪽으로 disp 만큼 당긴 곳 (화면 좌표 차이만큼 옮겨 읽음)
                float3 src = float3(i.posWS.xy - dir * disp, i.posWS.z);
                float2 baseUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float2 uv = baseUV + (ScreenUV(src) - ScreenUV(i.posWS));
                half3 col = SAMPLE_TEXTURE2D(_CameraSortingLayerTexture, sampler_CameraSortingLayerTexture, saturate(uv)).rgb;
                col += _GlowColor.rgb * crest * saturate(_Amount * 2.0);   // [2026-12-02] 방출 물결(양수)에만 빛, 응축(음수) 땐 색 없음

                // 물결이 있는 곳만 덮음 (나머지는 원래 화면 그대로)
                float mask = saturate(max(crest, trough) * 3.0) * step(1e-4, abs(_Amount));
                mask = max(mask, saturate(env * 4.0));   // [2026-12-02] 응축 영역도 덮음 (색 없음: 끌어온 원래 화면만, 밀어냄 0 인 곳은 그대로)
                return half4(col, mask);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
