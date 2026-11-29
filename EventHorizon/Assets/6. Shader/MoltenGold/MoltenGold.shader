// Molten gold - for thick, flowing liquid streams [2026-11-27 added]
// Used on the tube mesh that the MoltenFlow script builds.
//  - uv.x  : around the tube (0~1)
//  - uv.y  : distance along the flow direction (flow speed is already baked in -> where it falls, the pattern stretches long and flows fast)
//  - uv2.x : how vertically it falls (0 = flowing in the groove, 1 = falling straight down)
//  - uv2.y : tube thickness (radius) at that spot - used to match the surge size to the thickness
// Values such as color and viscosity are usually overridden per renderer by MoltenFlowGroup (molten bundle). Material values are defaults.
Shader "EventHorizon/MoltenGold"
{
    Properties
    {
        _GoldColor ("Molten color", Color) = (1, 0.58, 0.12, 1)
        _HotColor ("Hottest part color", Color) = (1, 0.9, 0.5, 1)
        _CrustColor ("Cooled crust color", Color) = (0.2, 0.07, 0.02, 1)
        _Glow ("Glow strength (above 1 it blooms)", Range(0, 10)) = 2.5
        _Viscosity ("Viscosity (0 = thin, 1 = very thick)", Range(0, 1)) = 0.75
        _FlowSpeed ("Flow speed", Range(0, 3)) = 1
        _CrustAmount ("Crust amount (0 = none)", Range(0, 1)) = 0.3
        _PatternScale ("Pattern scale (larger = finer)", Range(0.2, 5)) = 1.5
        _Bulge ("Surge (how much the thickness undulates)", Range(0, 1)) = 0.35
        _Gloss ("Gloss", Range(0, 1)) = 0.85
        _Seed ("Pattern seed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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

        // The thicker it is, the slower it flows
        float FlowTime()
        {
            return _Time.y * _FlowSpeed * lerp(1.5, 0.25, _Viscosity);
        }

        Varyings Vert(Attributes v)
        {
            Varyings o;
            float t = FlowTime();

            // Surge: thick lumps travel down along the flow, swelling and shrinking the stream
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

            // The thicker it is, the longer and smoother the pattern stretches along the flow direction
            float stretch = lerp(1.0, 0.45, _Viscosity);
            float2 p = float2(i.uv.x * 2.2, (i.uv.y - t) * stretch) * _PatternScale + _Seed * 13.1;
            float warp = Fbm(p * 0.6 + 3.1);
            float n = Fbm(p + float2(warp * 1.3, warp * 0.7));
            float heat = smoothstep(0.3, 0.8, n);

            // Crust: large blotches float on the surface and flow along (fewer on falling streams)
            float c = Fbm(p * 0.45 + 11.7);
            float crustTh = lerp(1.02, 0.42, _CrustAmount);
            float crust = smoothstep(crustTh, crustTh + 0.1, c) * (1.0 - fall * 0.75);

            float3 N = normalize(i.normalWS);
            float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
            float ndv = saturate(dot(N, V));
            float fres = pow(1.0 - ndv, 3.0);

            Light L = GetMainLight();
            float3 H = normalize(L.direction + V);
            float spec = pow(saturate(dot(N, H)), lerp(24.0, 280.0, _Gloss)) * _Gloss * 2.0;
            float ndl = saturate(dot(N, L.direction));
            half3 ambient = SampleSH(N);

            half3 molten = lerp(_GoldColor.rgb, _HotColor.rgb, heat * heat) * _Glow;
            molten *= lerp(1.0, 0.6, fres);            // Slightly less hot at the edges
            molten += _GoldColor.rgb * fres * 0.5;     // Metallic rim reflection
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

        // Same content once more so it is also visible from the 2D Renderer camera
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
