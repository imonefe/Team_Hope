// [2026-11-26] 흐르는 불 · 에너지 이펙트용 더하기(Additive) 셰이더 (파티클 · 메쉬 겸용)
// 튜토리얼 "Eric/URP_AdditiveFlow" 재질 창 구성을 따라 만든 것.
//   메인 텍스처를 한 방향으로 계속 흘림 → 왜곡 맵으로 일렁임 → 두 번째 무늬(오버레이)를 다른 속도로 겹침
//   → 가장자리 빛(프레넬) → 디졸브(노이즈 따라 타서 사라짐, 파티클 알파로도 조절)
// 텍스처는 "흐르는 방향으로 이어지는(타일링)" 그림이어야 끊김 없이 흐른다. Wrap Mode = Repeat.
// 텍스처 밝기 = R × A 로 읽음 → 검은 바탕 흑백 그림, 흰색 + 알파 그림 둘 다 그대로 쓸 수 있다.
Shader "EventHorizon/AdditiveFlow"
{
    Properties
    {
        [Header(Main)]
        _MainTex ("메인 텍스처 (흐르는 방향으로 타일링된 그림)", 2D) = "white" {}
        [HDR] _TintColor ("색 (HDR, 1보다 밝으면 빛 번짐)", Color) = (2, 0.9, 0.3, 1)
        _MainFlow ("메인 흐름 속도 (X, Y)", Vector) = (0, 0.5, 0, 0)
        _Brightness ("밝기 배율", Float) = 1
        _MainAlpha ("메인 텍스처 알파 (투명도)", Range(0, 1)) = 1   // [2026-11-28]

        // [2026-11-28] 무늬 프레넬 — 켜면 메인 텍스처 + 오버레이 텍스처가 함께 각도(가장자리/가운데)에 따라 보였다 사라짐.
        //   아래 'Fresnel Rim'(가장자리 색을 더하는 빛) 과 따로 조절. 끄면 예전과 똑같음.
        [Header(Main Texture Fresnel)]
        [ToggleUI] _MainFresnelOn ("무늬 프레넬 켜기 (메인 + 오버레이)", Float) = 0
        [ToggleUI] _MainFresnelInvert ("반대로 (가운데에서 무늬가 보임)", Float) = 0
        _MainFresnelPower ("무늬 프레넬 두께 (클수록 가장자리에만)", Range(0.1, 10)) = 2
        _MainFresnelIntensity ("무늬 프레넬 세기", Float) = 1.5
        _MainFresnelMin ("가운데 최소 보임 (0 = 가운데 완전히 사라짐)", Range(0, 1)) = 0

        [Header(Soft Particles)]
        [Toggle(_SOFT_ON)] _SoftOn ("부드러운 파티클 (바닥 · 벽과 겹친 곳 흐림, 깊이 텍스처 필요)", Float) = 0
        _FadeDistance ("흐림 거리", Range(0.01, 3)) = 1

        [Header(UV Distortion)]
        _DistortTex ("왜곡 맵 (흑백 노이즈)", 2D) = "gray" {}
        _DistortStrength ("왜곡 세기", Range(0, 0.3)) = 0.05
        _DistortFlow ("왜곡 흐름 속도 (X, Y)", Vector) = (0.05, 0.2, 0, 0)

        [Header(Fresnel Rim)]
        [Toggle(_FRESNEL_ON)] _FresnelOn ("가장자리 빛 켜기", Float) = 0
        [ToggleUI] _FresnelInvert ("반대로 (가운데가 밝게)", Float) = 0
        [HDR] _FresnelColor ("가장자리 색", Color) = (2, 1.6, 0.2, 1)
        _FresnelIntensity ("가장자리 밝기", Float) = 2
        _FresnelPower ("가장자리 두께 (클수록 얇음)", Range(0.5, 10)) = 3
        [ToggleUI] _FresnelAsMask ("가장자리를 무늬 마스크로 (가장자리에서만 무늬 보임)", Float) = 0
        _FresnelAlpha ("가장자리 빛 알파 (투명도)", Range(0, 1)) = 1   // [2026-11-28]

        [Header(Dissolve)]
        [ToggleUI] _UseAlphaDissolve ("파티클 알파로 디졸브 (Color over Lifetime 알파 1→0 이면 타서 사라짐)", Float) = 0
        _DissolveTex ("디졸브 노이즈", 2D) = "gray" {}
        _DissolveAmount ("디졸브 양 (0 = 다 보임, 1 = 다 사라짐)", Range(0, 1)) = 0
        [HDR] _EdgeColor ("타는 경계 색", Color) = (3, 0.4, 0.05, 1)
        _EdgeWidth ("타는 경계 두께", Range(0, 0.3)) = 0.05

        [Header(Overlay)]
        [Toggle(_OVERLAY_ON)] _OverlayOn ("오버레이 켜기 (두 번째 무늬를 다른 속도로 겹침)", Float) = 1
        _OverlayTex ("오버레이 텍스처", 2D) = "black" {}
        [HDR] _OverlayColor ("오버레이 색", Color) = (1.5, 0.6, 0.15, 1)
        _OverlayAlpha ("오버레이 텍스처 알파 (투명도)", Range(0, 1)) = 1   // [2026-11-28]
        // [2026-11-28] 심부 발광: 메인 무늬의 밝은 심(밝기 > 기준값)에서만 오버레이를 더함
        [ToggleUI] _OverlayCoreMask ("심부 마스크 켜기 (메인 무늬 밝은 심에서만 오버레이)", Float) = 0
        _CoreThreshold ("심부 기준값 (높을수록 가장 밝은 심만)", Range(0, 1)) = 0.6
        _CoreSoftness ("심부 부드러움 (경계 번짐)", Range(0.001, 0.5)) = 0.15
        [ToggleUI] _OverlayUseMainUV ("오버레이를 메인 UV 에 고정 (끄면 오버레이가 자기 타일링 · 흐름으로 심 안에서 일렁임)", Float) = 0
        _OverlayFlow ("오버레이 흐름 속도 (X, Y)", Vector) = (0, 1.2, 0, 0)

        [Header(Render)]
        // [2026-11-26] Src/Dst 두 칸 → 드롭다운 하나. Additive = 밝은 불만(검정은 투명), AlphaBlend = 검정 · 어두운 색도 보임
        [Enum(Additive, 0, AlphaBlend, 1)] _BlendMode ("합성 방식", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("면 그리기 (Off = 양면)", Float) = 2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Sphere" }

        // [2026-11-26] 미리 곱한 알파(premultiplied) 합성 하나로 두 방식을 다 처리한다.
        //   결과 = 내 색 + 화면 × (1 − 내 알파)
        //   알파를 0 으로 내보내면 → 화면 + 내 색 = 더하기
        //   알파를 무늬 모양으로 내보내면 → 무늬만큼 화면을 가리고 내 색을 얹음 = 알파 블렌딩 (검정도 보임)
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull [_Cull]

        Pass
        {
            // LightMode 를 안 적음(SRPDefaultUnlit) → 3D(Forward) · 2D 렌더러 둘 다에서 그려진다
            Name "AdditiveFlow"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SOFT_ON
            #pragma shader_feature_local _FRESNEL_ON
            #pragma shader_feature_local _OVERLAY_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);    SAMPLER(sampler_MainTex);
            TEXTURE2D(_DistortTex); SAMPLER(sampler_DistortTex);
            TEXTURE2D(_DissolveTex);SAMPLER(sampler_DissolveTex);
            TEXTURE2D(_OverlayTex); SAMPLER(sampler_OverlayTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _TintColor;
                float4 _MainFlow;
                half   _Brightness;
                half   _MainFresnelOn;          // [2026-11-28]
                half   _MainAlpha;              // [2026-11-28] 텍스처별 알파
                half   _OverlayAlpha;
                half   _FresnelAlpha;
                half   _OverlayCoreMask;        // [2026-11-28] 심부 발광
                half   _CoreThreshold;
                half   _CoreSoftness;
                half   _OverlayUseMainUV;
                half   _MainFresnelInvert;
                half   _MainFresnelPower;
                half   _MainFresnelIntensity;
                half   _MainFresnelMin;
                half   _FadeDistance;
                float4 _DistortTex_ST;
                half   _DistortStrength;
                float4 _DistortFlow;
                half   _FresnelInvert;
                half4  _FresnelColor;
                half   _FresnelIntensity;
                half   _FresnelPower;
                half   _FresnelAsMask;
                half   _UseAlphaDissolve;
                float4 _DissolveTex_ST;
                half   _DissolveAmount;
                half4  _EdgeColor;
                half   _EdgeWidth;
                float4 _OverlayTex_ST;
                half4  _OverlayColor;
                float4 _OverlayFlow;
                half   _BlendMode;   // [2026-11-26] 0 = 더하기, 1 = 알파 블렌딩
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;      // 파티클 색 (수명에 따른 색 · 알파)
                float2 uv         : TEXCOORD0;
            };
            struct V2F
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
            };

            // 텍스처 밝기 = R × A (검은 바탕 흑백 그림 · 흰색+알파 그림 둘 다 맞음)
            half Lum(half4 t) { return t.r * t.a; }

            V2F vert (Attributes v)
            {
                V2F o;
                float3 posWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                o.viewDirWS  = GetWorldSpaceViewDir(posWS);
                o.screenPos  = ComputeScreenPos(o.positionCS);
                o.color      = v.color;
                o.uv         = v.uv;
                return o;
            }

            half4 frag (V2F i) : SV_Target
            {
                float t = _Time.y;

                // 1) 왜곡: 노이즈도 따로 흘려서 일렁임이 같은 자리에 고이지 않게
                float2 dUV = TRANSFORM_TEX(i.uv, _DistortTex) + frac(_DistortFlow.xy * t);
                float2 distort = (SAMPLE_TEXTURE2D(_DistortTex, sampler_DistortTex, dUV).r - 0.5) * _DistortStrength;

                // 2) 메인 무늬: 타일링 × 흐름 (frac 으로 시간이 커져도 정밀도 유지)
                float2 mUV = TRANSFORM_TEX(i.uv, _MainTex) + frac(_MainFlow.xy * t) + distort;
                half mainV = Lum(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mUV));
                half mainRaw = mainV;   // [2026-11-28] 심부 마스크용 원래 밝기 (프레넬 · 알파 적용 전)

                // [2026-11-28] 무늬 프레넬: 보는 각도에 따라 메인 · 오버레이 무늬를 가림 (켜기 = 0 이면 그대로)
                half ndvM = saturate(abs(dot(normalize(i.normalWS), normalize(i.viewDirWS))));
                half fM = pow(max(1.0h - ndvM, 1e-4h), _MainFresnelPower);
                fM = lerp(fM, 1.0h - fM, _MainFresnelInvert);
                half patFres = lerp(1.0h, saturate(_MainFresnelMin + fM * _MainFresnelIntensity), _MainFresnelOn);   // [2026-11-28] 메인 · 오버레이 공용
                mainV *= patFres;
                mainV *= _MainAlpha;   // [2026-11-28] 메인 텍스처 알파
                half3 col = mainV * _TintColor.rgb;
                half  pattern = mainV;   // 무늬 모양 (알파 블렌딩 때 가리는 정도)

                // 3) 오버레이: 다른 타일링 · 다른 속도 → 반복이 계속 어긋나 단조롭지 않음
                #if defined(_OVERLAY_ON)
                    float2 oUV = TRANSFORM_TEX(i.uv, _OverlayTex) + frac(_OverlayFlow.xy * t) + distort;
                    oUV = lerp(oUV, mUV, _OverlayUseMainUV);   // [2026-11-28] 메인과 같은 자리 · 같은 흐름
                    half ovV = Lum(SAMPLE_TEXTURE2D(_OverlayTex, sampler_OverlayTex, oUV)) * _OverlayAlpha;   // [2026-11-28] 오버레이 알파
                    // [2026-11-28] 심부 마스크: 메인 무늬가 기준값보다 밝은 심에서만 오버레이가 남음
                    half core = smoothstep(_CoreThreshold, _CoreThreshold + _CoreSoftness, mainRaw);
                    ovV *= lerp(1.0h, core, _OverlayCoreMask);
                    ovV *= patFres;   // [2026-11-28] 무늬 프레넬을 오버레이에도 같이
                    col += ovV * _OverlayColor.rgb;
                    pattern = max(pattern, ovV);
                #endif

                col *= i.color.rgb * _Brightness;

                // 4) 프레넬 (가장자리 빛)
                #if defined(_FRESNEL_ON)
                    half ndv = saturate(abs(dot(normalize(i.normalWS), normalize(i.viewDirWS))));
                    half f = pow(1.0h - ndv, _FresnelPower);
                    f = lerp(f, 1.0h - f, _FresnelInvert);
                    // 마스크 모드: 가장자리에서만 무늬 / 보통 모드: 가장자리에 빛을 더함
                    half fa = f * _FresnelIntensity * _FresnelAlpha;   // [2026-11-28] 가장자리 빛 알파 (보통 모드에서 더하는 빛만 흐려짐)
                    col = lerp(col + _FresnelColor.rgb * fa, col * f * _FresnelIntensity, _FresnelAsMask);
                    pattern = lerp(max(pattern, saturate(fa)), pattern * saturate(f * _FresnelIntensity), _FresnelAsMask); // [2026-11-26] 모양도 같이
                #endif

                // 5) 디졸브: 노이즈가 기준보다 낮은 곳부터 사라지고, 경계는 타는 색
                half amount = lerp(_DissolveAmount, 1.0h - i.color.a, _UseAlphaDissolve);
                float2 dsUV = TRANSFORM_TEX(i.uv, _DissolveTex);
                half noise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, dsUV).r;
                half cut = noise - lerp(-0.05h, 1.05h + _EdgeWidth, amount);   // 0 이면 다 보이고 1 이면 다 사라지게 범위를 넓힘
                half keep = smoothstep(0.0h, 0.02h, cut);
                half edge = (1.0h - smoothstep(0.0h, max(_EdgeWidth, 1e-3h), cut)) * step(0.001h, amount);
                col = col * keep + _EdgeColor.rgb * edge * keep * saturate(pattern * 2.0h);
                half cover = pattern * keep;   // [2026-11-26] 가리는 정도도 디졸브를 따름

                // 알파 디졸브를 안 쓸 때는 파티클 알파 = 밝기 (가리는 정도도 같이)
                half vA = lerp(i.color.a, 1.0h, _UseAlphaDissolve);
                col *= vA;
                cover *= vA;   // [2026-11-26]

                // 6) 부드러운 파티클: 뒤 물체와 가까울수록 흐림
                #if defined(_SOFT_ON)
                    float2 suv = i.screenPos.xy / i.screenPos.w;
                    float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    half soft = saturate((sceneZ - i.screenPos.w) / _FadeDistance);
                    col *= soft;
                    cover *= soft;   // [2026-11-26]
                #endif

                // [2026-11-26] 알파 = 색 밝기 → 무늬 모양으로 바꿈 (검정 색이어도 무늬만큼 화면을 가림)
                //   더하기(0): 알파 0 → 화면 + 색 / 알파 블렌딩(1): 알파 = 무늬 → 색으로 화면을 덮음
                return half4(col, saturate(cover) * _BlendMode);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
