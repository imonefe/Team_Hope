// [2026-12-03 추가] 2스테이지 상점(ShopRoom_2S) 전광판 she 화면 — 이미지 + 글리치 · 노이즈 (BillboardGlitch 스크립트가 she 앞에 한 장 그림)
//  - 이미지: 화면 비율에 맞춰 넣기(_Fit · _Offset 은 스크립트가 계산), 이미지 밖은 바탕색
//  - 노이즈: 지글거리는 화면 알갱이, 주사선(가로 줄) + 흐르는 밝은 띠, 깜빡임
//  - 글리치: 가로 띠가 옆으로 밀림, RGB 색 분리, 블록 깨짐, 색 반전 번쩍임 (세기 · 시드는 스크립트가 순간마다 넣어 줌)
//  - 자체 발광 (조명 영향 없음), 가장자리 어둡게(비네트), 안개는 _FogAmount 만큼
Shader "EventHorizon/BillboardGlitch"
{
    Properties
    {
        _MainTex ("화면 이미지", 2D) = "black" {}
        _Tint ("색 보정", Color) = (1, 1, 1, 1)
        _Brightness ("밝기", Range(0, 4)) = 1.2
        _BgColor ("이미지 바깥 바탕색", Color) = (0, 0, 0, 1)
        _Fit ("맞춤 배율 (스크립트)", Vector) = (1, 1, 0, 0)
        _Offset ("이미지 위치 (스크립트)", Vector) = (0, 0, 0, 0)

        _NoiseAmount ("화면 노이즈 세기", Range(0, 1)) = 0.12
        _NoiseSize ("노이즈 알갱이 수 (가로)", Range(20, 600)) = 220
        _NoiseSpeed ("노이즈 바뀌는 속도", Range(0, 60)) = 24
        _ScanAmount ("주사선 세기", Range(0, 1)) = 0.25
        _ScanCount ("주사선 개수", Range(20, 800)) = 260
        _ScanSpeed ("주사선 흐름 속도", Range(-5, 5)) = 0.4
        _BarAmount ("흐르는 밝은 띠 세기", Range(0, 1)) = 0.12
        _BarSpeed ("밝은 띠 속도", Range(-2, 2)) = 0.15
        _Flicker ("깜빡임", Range(0, 1)) = 0.06
        _Vignette ("가장자리 어둡게", Range(0, 1)) = 0.35

        _Glitch ("글리치 세기 (스크립트)", Range(0, 1)) = 0
        _GlitchSeed ("글리치 시드 (스크립트)", Float) = 0
        _ShiftAmount ("띠 밀림 크기", Range(0, 0.5)) = 0.08
        _BandCount ("띠 개수", Range(2, 60)) = 18
        _RgbSplit ("RGB 분리", Range(0, 0.05)) = 0.012
        _BlockAmount ("블록 깨짐", Range(0, 1)) = 0.35
        _BlockSize ("블록 크기", Range(4, 80)) = 22
        _InvertChance ("색 반전 번쩍임", Range(0, 1)) = 0.15
        _BaseRgbSplit ("평소 RGB 분리", Range(0, 0.02)) = 0.002

        _FogAmount ("안개 받음", Range(0, 1)) = 1
        // [2026-12-03] she 모델에 재질로 직접 씌울 때: 모델 UV 중 화면 부분 범위 · 회전 · 뒤집기 (스크립트가 넣어 줌)
        _UVRect ("화면 UV 범위 (최소 xy, 최대 zw)", Vector) = (0, 0, 1, 1)
        _UVRot ("UV 회전 (0~3 = 0 · 90 · 180 · 270도)", Float) = 0
        _UVFlip ("UV 뒤집기 (x, y)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "BillboardGlitch"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _Tint; half _Brightness; half4 _BgColor; float4 _Fit; float4 _Offset;
                half _NoiseAmount; float _NoiseSize; float _NoiseSpeed; half _ScanAmount; float _ScanCount; float _ScanSpeed;
                half _BarAmount; float _BarSpeed; half _Flicker; half _Vignette;
                half _Glitch; float _GlitchSeed; half _ShiftAmount; float _BandCount; half _RgbSplit; half _BlockAmount; float _BlockSize;
                half _InvertChance; half _BaseRgbSplit; half _FogAmount;
                float4 _UVRect; float _UVRot; float4 _UVFlip;   // [2026-12-03]
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                // [2026-12-03] 모델 UV 를 씀 (전에는 사각형 위치를 썼음 → she 에 직접 씌우면 어긋났음)
                float2 uv = (v.uv - _UVRect.xy) / max(_UVRect.zw - _UVRect.xy, 1e-4);
                int r = (int)round(_UVRot) & 3;
                if (r == 1) uv = float2(uv.y, 1.0 - uv.x);
                else if (r == 2) uv = 1.0 - uv;
                else if (r == 3) uv = float2(1.0 - uv.y, uv.x);
                if (_UVFlip.x > 0.5) uv.x = 1.0 - uv.x;
                if (_UVFlip.y > 0.5) uv.y = 1.0 - uv.y;
                o.uv = uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float H1(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float H11(float x) { return frac(sin(x * 91.345) * 47453.5453); }

            half3 SampleImg(float2 suv)
            {
                float2 iuv = (suv - 0.5) * _Fit.xy + 0.5 - _Offset.xy;
                float inside = step(0.0, iuv.x) * step(iuv.x, 1.0) * step(0.0, iuv.y) * step(iuv.y, 1.0);
                half3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(iuv)).rgb;
                return lerp(_BgColor.rgb, c, inside);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float g = saturate(_Glitch);

                // ① 글리치: 가로 띠 밀림 (띠마다 다른 양, 일부 띠만)
                float band = floor(uv.y * _BandCount);
                float bh = H1(float2(band, _GlitchSeed));
                float shift = (bh - 0.5) * 2.0 * _ShiftAmount * step(1.0 - g * 0.8, H1(float2(band * 1.7, _GlitchSeed + 3.1)));
                uv.x += shift * g;

                // ② 블록 깨짐: 몇몇 블록이 다른 자리 화면을 보여 줌
                float2 blk = floor(uv * float2(_BlockSize, _BlockSize * 0.6));
                float bk = H1(blk + _GlitchSeed * 1.37);
                if (bk < _BlockAmount * g * 0.5)
                    uv += (float2(H1(blk + 5.3), H1(blk + 9.1)) - 0.5) * 0.15;

                // ③ RGB 분리
                float split = _BaseRgbSplit + _RgbSplit * g;
                half3 col;
                col.r = SampleImg(uv + float2(split, 0)).r;
                col.g = SampleImg(uv).g;
                col.b = SampleImg(uv - float2(split, 0)).b;

                // ④ 색 반전 번쩍임 (글리치 순간 일부 띠)
                float inv = step(1.0 - _InvertChance * g, H1(float2(band * 3.3, _GlitchSeed + 7.7)));
                col = lerp(col, 1.0 - col, inv * 0.85);

                col *= _Tint.rgb * _Brightness;

                // ⑤ 노이즈 알갱이 (항상 조금 + 글리치 때 더)
                float aspect = max(_Fit.z, 0.01);
                float2 ng = floor(i.uv * float2(_NoiseSize, _NoiseSize / aspect));
                float n = H1(ng + floor(t * _NoiseSpeed) * 13.1);
                col += (n - 0.5) * (_NoiseAmount + g * 0.35);

                // ⑥ 주사선 + 흐르는 밝은 띠
                float scan = sin((i.uv.y + t * _ScanSpeed * 0.05) * _ScanCount * 3.14159);
                col *= 1.0 - _ScanAmount * (0.5 - 0.5 * scan);
                float bar = frac(i.uv.y - t * _BarSpeed);
                col += smoothstep(0.0, 0.08, bar) * (1.0 - smoothstep(0.08, 0.2, bar)) * _BarAmount;

                // ⑦ 깜빡임 · 비네트
                float fl = 1.0 - _Flicker * H11(floor(t * 18.0));
                col *= fl;
                float2 vq = i.uv * 2.0 - 1.0;
                col *= 1.0 - _Vignette * saturate(dot(vq * vq, float2(0.5, 0.5)) * 1.2);

                col = max(col, 0);
                col = lerp(col, MixFog(col, i.fog), _FogAmount);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
