// 쇳물 (녹은 금) — 걸쭉하게 흐르는 액체 줄기용 [2026-11-27 추가]
// MoltenFlow 스크립트가 만든 관(튜브) 메쉬에 쓴다.
//  - uv.x  : 관 둘레 (0~1)
//  - uv.y  : 흐름 방향 거리 (흐르는 속도가 이미 반영된 값 → 떨어지는 곳은 무늬가 길게 늘어나고 빨리 흐름)
//  - uv2.x : 세로로 떨어지는 정도 (0 = 홈 안을 흐름, 1 = 수직으로 떨어짐)
//  - uv2.y : 그 자리 관 두께(반지름) — 울컥임 크기를 두께에 맞추는 데 씀
// 색·농도 같은 값은 보통 MoltenFlowGroup(쇳물 묶음)이 렌더러마다 덮어쓴다. 머티리얼 값은 기본값.
Shader "EventHorizon/MoltenGold"
{
    Properties
    {
        _GoldColor ("쇳물 색", Color) = (1, 0.58, 0.12, 1)
        _HotColor ("가장 뜨거운 부분 색", Color) = (1, 0.9, 0.5, 1)
        _CrustColor ("식어서 굳은 껍질 색", Color) = (0.2, 0.07, 0.02, 1)
        _Glow ("빛 세기 (1 이상이면 블룸으로 번짐)", Range(0, 10)) = 1.4
        _Viscosity ("농도 (0 = 묽게, 1 = 아주 걸쭉하게)", Range(0, 1)) = 0.75
        _FlowSpeed ("흐름 속도", Range(0, 3)) = 1
        _CrustAmount ("굳은 껍질 양 (0 = 없음)", Range(0, 1)) = 0.3
        _PatternScale ("무늬 크기 (클수록 잘게)", Range(0.2, 5)) = 1.5
        _Bulge ("울컥임 (두께가 출렁이는 정도)", Range(0, 1)) = 0.35
        _Gloss ("광택", Range(0, 1)) = 0.85
        _Seed ("무늬 시작값", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        float _EHPauseOffset;   // [2026-12-03] 전역 (PauseClock): 제로포인트로 멈춘 시간
        CBUFFER_START(UnityPerMaterial)
            half4 _GoldColor;
            half4 _HotColor;
            half4 _CrustColor;
            half _Glow;
            half _Viscosity;
            half _FlowSpeed;
            half _CrustAmount;
            half _PatternScale;
            half _Bulge;
            half _Gloss;
            float _Seed;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float2 uv2 : TEXCOORD1;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            float2 uv2 : TEXCOORD3;
            float fogFactor : TEXCOORD4;
        };

        float Hash12(float2 p)
        {
            float3 p3 = frac(float3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return frac((p3.x + p3.y) * p3.z);
        }

        float Noise2(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = Hash12(i);
            float b = Hash12(i + float2(1, 0));
            float c = Hash12(i + float2(0, 1));
            float d = Hash12(i + float2(1, 1));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float Fbm(float2 p)
        {
            float s = 0.0;
            float a = 0.5;
            [unroll] for (int k = 0; k < 4; k++)
            {
                s += a * Noise2(p);
                p = p * 2.03 + 17.13;
                a *= 0.5;
            }
            return s / 0.9375;
        }

        // 걸쭉할수록 느리게 흐른다
        float FlowTime()
        {
            return (_Time.y - _EHPauseOffset) * _FlowSpeed * lerp(1.5, 0.25, _Viscosity);
        }

        Varyings Vert(Attributes v)
        {
            Varyings o;
            float t = FlowTime();

            // 울컥임: 굵은 덩어리가 흐름을 따라 내려가며 줄기를 부풀렸다 줄였다 한다
            float freq = lerp(1.4, 0.55, _Viscosity);
            float g1 = Noise2(float2((v.uv.y - t) * freq, _Seed * 3.7));
            float g2 = Noise2(float2((v.uv.y - t) * freq * 2.7, _Seed * 1.9 + 5.0));
            float bump = (g1 * 0.7 + g2 * 0.3) - 0.45;
            float amp = _Bulge * lerp(0.7, 1.3, _Viscosity) * v.uv2.y * 1.6;
            float3 pos = v.positionOS + v.normalOS * (bump * amp);

            VertexPositionInputs vp = GetVertexPositionInputs(pos);
            o.positionCS = vp.positionCS;
            o.positionWS = vp.positionWS;
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.uv = v.uv;
            o.uv2 = v.uv2;
            o.fogFactor = ComputeFogFactor(vp.positionCS.z);
            return o;
        }

        half4 Frag(Varyings i) : SV_Target
        {
            float t = FlowTime();
            float fall = i.uv2.x;

            // 걸쭉할수록 무늬가 흐름 방향으로 길고 매끈하게 늘어난다
            float stretch = lerp(1.0, 0.45, _Viscosity);
            float2 p = float2(i.uv.x * 2.2, (i.uv.y - t) * stretch) * _PatternScale + _Seed * 13.1;
            float warp = Fbm(p * 0.6 + 3.1);
            float n = Fbm(p + float2(warp * 1.3, warp * 0.7));
            float heat = smoothstep(0.3, 0.8, n);

            // 굳은 껍질: 큰 얼룩이 표면에 떠서 같이 흘러감 (떨어지는 줄기에선 덜 생김)
            float c = Fbm(p * 0.45 + 11.7);
            float crustTh = lerp(0.8, 0.35, _CrustAmount);
            float crust = smoothstep(crustTh, crustTh + 0.08, c) * (1.0 - fall * 0.75) * saturate(_CrustAmount * 5.0);

            float3 N = normalize(i.normalWS);
            float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
            float ndv = saturate(dot(N, V));
            float fres = pow(1.0 - ndv, 3.0);

            Light L = GetMainLight();
            float3 H = normalize(L.direction + V);
            float spec = pow(saturate(dot(N, H)), lerp(24.0, 280.0, _Gloss)) * _Gloss * 2.0;
            float ndl = saturate(dot(N, L.direction));
            half3 ambient = SampleSH(N);

            half3 molten = lerp(_GoldColor.rgb, _HotColor.rgb, heat * heat);
            molten *= lerp(0.6, 1.1, n) * _Glow;       // 덜 뜨거운 곳은 조금 더 진하게
            molten *= lerp(1.0, 0.6, fres);            // 가장자리는 조금 덜 뜨겁게
            molten += _GoldColor.rgb * fres * 0.5;     // 금속 테두리 반사
            half3 crustCol = _CrustColor.rgb * (ambient + L.color * ndl * 0.8 + 0.15);

            half3 col = lerp(molten, crustCol, crust);
            col += spec * L.color * lerp(_HotColor.rgb, half3(1, 1, 1), 0.4) * (1.0 - crust * 0.6);
            col = MixFog(col, i.fogFactor);
            return half4(col, 1);
        }

        half4 FragDepth(Varyings i) : SV_Target
        {
            return i.positionCS.z;
        }
        ENDHLSL

        Pass
        {
            Name "MoltenForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            ENDHLSL
        }

        // 2D 렌더러 카메라에서도 보이도록 같은 내용을 한 번 더
        Pass
        {
            Name "Molten2D"
            Tags { "LightMode" = "Universal2D" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            ENDHLSL
        }
    }
}
