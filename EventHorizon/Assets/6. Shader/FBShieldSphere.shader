// [2026-12-02 신규] 최종 보스 쉴드 구체 — 3D 구체(기본 Sphere 메쉬)에 씌우는 프레넬 쉴드
//  가운데(화면을 정면으로 보는 면)는 거의 투명 → 안의 보스가 그대로 보임
//  테두리(프레넬): _RimColor 로 빛남
//  [2026-12-02 수정] 육각 무늬 → 물결 무늬: 물결 텍스처(_WaveTex, 기본 yhsnoise1 = fresnelshild 셰이더 그래프와 같은 텍스처)를
//             두 겹으로 서로 다르게 흘려 겹침 (_WaveSpeed). 테두리 쪽에서 진하고 가운데에서는 _WaveCenter 만큼만 → 보스를 가리지 않음
//  _Integrity: 쉴드 상태 (스크립트가 넣음, 1 = 온전 · 0.5 = 일부 파손) — 낮을수록 흐리고 깜빡임
//  [2026-12-02] _Fade (스크립트가 넣음, 1 = 보임 · 0 = 사라짐, 스무스 스텝을 거친 값): 생기고 사라질 때
//    투명도 × _Fade, 프레넬은 사라질수록 가장자리로 좁아짐(_FadeFresnel 배), 물결 텍스처로 부드러운 디졸브(_DissolveSoft)
//  출력: 미리 곱한 알파 (Blend One OneMinusSrcAlpha) — 빛은 더해지고 안쪽 색은 살짝만 덮음
Shader "EventHorizon/FBShieldSphere"
{
    Properties
    {
        _WaveTex ("물결 무늬 텍스처", 2D) = "black" {}
        [HDR] _RimColor ("테두리 빛 색 (HDR)", Color) = (0.25, 2.0, 1.8, 1)
        _FresnelPower ("테두리 좁기 (클수록 가장자리만)", Range(0.5, 8)) = 3
        [HDR] _WaveColor ("물결 무늬 색 (HDR)", Color) = (1.8, 1.35, 0.3, 1)
        _WaveTiling ("물결 반복 (가로, 세로) — 가로는 정수로 (이음매 없음)", Vector) = (2, 1, 0, 0)
        _WaveSpeed ("물결 흐름 (x, y) — 두 번째 겹은 반대 쪽으로 조금 느리게", Vector) = (0.18, 0.03, 0, 0)
        _WavePower ("물결 대비 (클수록 밝은 줄만 남음)", Range(0.5, 6)) = 2
        _WaveCenter ("가운데에서 무늬 세기", Range(0, 1)) = 0.1
        _InnerColor ("안쪽 색", Color) = (0.15, 0.8, 0.7, 1)
        _InnerAlpha ("안쪽 진하기 (낮을수록 보스가 잘 보임)", Range(0, 1)) = 0.05
        _PulseSpeed ("숨쉬기 속도", Float) = 1.2
        _PulseAmount ("숨쉬기 세기", Range(0, 1)) = 0.2
        _Integrity ("쉴드 상태 (스크립트가 넣음)", Range(0, 1)) = 1
        _Fade ("[2026-12-02] 보임 (스크립트가 넣음, 1 = 보임)", Range(0, 1)) = 1
        _FadeFresnel ("[2026-12-02] 사라질 때 프레넬이 좁아지는 배수", Range(1, 6)) = 2.5
        _DissolveTiling ("[2026-12-02] 디졸브 무늬 반복 (가로는 정수)", Vector) = (3, 2, 0, 0)
        _DissolveSoft ("[2026-12-02] 디졸브 경계 부드러움", Range(0.02, 0.5)) = 0.18
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Back
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "FBShieldSphere"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            TEXTURE2D(_WaveTex); SAMPLER(sampler_WaveTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _WaveTex_ST;
                half4 _RimColor, _WaveColor, _InnerColor;
                float4 _WaveTiling, _WaveSpeed;
                float _FresnelPower, _WavePower, _WaveCenter, _InnerAlpha, _PulseSpeed, _PulseAmount, _Integrity, _Fade, _FadeFresnel, _DissolveSoft;   // [2026-12-02]
                float4 _DissolveTiling;
            CBUFFER_END

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float fadeK = saturate(_Fade);   // [2026-12-02]
                float fres = pow(1.0 - saturate(abs(dot(n, v))), _FresnelPower * lerp(_FadeFresnel, 1.0, fadeK));   // [2026-12-02] 사라질수록 가장자리만

                float pulse = 1.0 + _PulseAmount * sin(_Time.y * _PulseSpeed * 6.2832);
                float flick = _Integrity < 0.999 ? 0.75 + 0.25 * step(0.5, frac(sin(floor(_Time.y * 14.0) * 91.7) * 43758.5)) : 1.0;   // 일부 파손이면 지직거림
                float k = _Integrity * flick;

                // [2026-12-02] 물결 무늬: 같은 텍스처 두 겹을 서로 다르게 흘려 겹침
                float2 uv1 = i.uv * _WaveTiling.xy + _Time.y * _WaveSpeed.xy;
                float2 uv2 = i.uv * _WaveTiling.xy * 2.0 + float2(0.31, 0.17) - _Time.y * _WaveSpeed.xy * 0.63;
                float w = SAMPLE_TEXTURE2D(_WaveTex, sampler_WaveTex, uv1).r * SAMPLE_TEXTURE2D(_WaveTex, sampler_WaveTex, uv2).r;
                w = pow(saturate(w * 2.0), _WavePower);
                float waveMask = w * lerp(_WaveCenter, 1.0, fres);

                half3 col = (_RimColor.rgb * fres + _WaveColor.rgb * waveMask) * pulse;
                half a = _InnerAlpha * (1.0 - fres * 0.5);
                col += _InnerColor.rgb * a;
                // [2026-12-02] 부드러운 디졸브 (물결 텍스처를 고정 무늬로) × 투명도
                float dn = SAMPLE_TEXTURE2D(_WaveTex, sampler_WaveTex, i.uv * _DissolveTiling.xy + float2(0.13, 0.41)).r;
                float sft = _DissolveSoft;
                float th = lerp(-sft, 1.0 + sft, 1.0 - fadeK);
                float m = smoothstep(th - sft, th + sft, dn) * fadeK;
                return half4(col * k * m, a * k * m);
            }
            ENDHLSL
        }
    }
}
