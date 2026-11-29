// "Make it look 2D" shader for 3D props only (URP, for Unity 2022.3 or later / Unity 6)
// For foreground/midground/background 3D props placed behind 2D characters and tiles in a side-scrolling game
//
// Elements that create the 2D feel
//  1) 2-tone cel lighting + shadow color tint (darkens to a palette-matched color, not black)
//  2) Light Flatten : reduces shading change on curved surfaces so it looks flat like a "painted lump"
//  3) Edge Wobble   : makes the shading boundary waver slightly as if hand-drawn
//  4) Ink outline   : world thickness + minimum pixel thickness (gets thin with distance like line art)
//  5) Depth Tint    : atmospheric perspective that melts into the background color with distance (to separate near/mid/far)
//  6) Paint Overlay : screen-fixed brush stroke / paper texture overlay (optional)
Shader "Custom/jiwon_ToonProp"
{
    Properties
    {
        [Header(Base)]
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff (0 = off)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Header(Toon Lighting)]
        _ShadeColor ("Shade Color", Color) = (0.55, 0.47, 0.58, 1)
        _ShadeThreshold ("Shade Threshold", Range(0, 1)) = 0.4
        _ShadeSoftness ("Shade Softness", Range(0.001, 0.5)) = 0.03
        _AmbientInfluence ("Ambient Influence", Range(0, 1)) = 0.2
        _Saturation ("Saturation", Range(0, 2)) = 1.0

        [Header(2D Look)]
        _LightFlatten ("Light Flatten", Range(0, 1)) = 0.5
        _WobbleStrength ("Edge Wobble Strength", Range(0, 0.3)) = 0.06
        _WobbleScale ("Edge Wobble Scale", Range(0.1, 20)) = 2
        [NoScaleOffset] _PaintTex ("Paint Overlay (screen space)", 2D) = "white" {}
        _PaintScale ("Paint Overlay Scale", Range(0.1, 10)) = 1.5
        _PaintStrength ("Paint Overlay Strength", Range(0, 1)) = 0

        [Header(Depth Tint)]
        _DepthTintColor ("Depth Tint Color", Color) = (0.45, 0.40, 0.50, 1)
        _DepthTintStart ("Tint Start Distance", Float) = 10
        _DepthTintEnd ("Tint End Distance", Float) = 60
        _DepthTintStrength ("Tint Strength", Range(0, 1)) = 0

        [Header(Rim Light)]
        [HDR] _RimColor ("Rim Color (black = off)", Color) = (0, 0, 0, 1)
        _RimAmount ("Rim Amount", Range(0, 1)) = 0.7
        _RimSoftness ("Rim Softness", Range(0.001, 0.5)) = 0.05

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.08, 0.05, 0.04, 1)
        _OutlineWidth ("Outline Width (world units)", Range(0, 0.2)) = 0.02
        _OutlineMinPixels ("Outline Min Pixels", Range(0, 6)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        // Declarations shared by all passes (a single CBUFFER for SRP Batcher compatibility)
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_PaintTex);
        SAMPLER(sampler_PaintTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _Cutoff;
            half4  _ShadeColor;
            half   _ShadeThreshold;
            half   _ShadeSoftness;
            half   _AmbientInfluence;
            half   _Saturation;
            half   _LightFlatten;
            half   _WobbleStrength;
            float  _WobbleScale;
            float  _PaintScale;
            half   _PaintStrength;
            half4  _DepthTintColor;
            float  _DepthTintStart;
            float  _DepthTintEnd;
            half   _DepthTintStrength;
            half4  _RimColor;
            half   _RimAmount;
            half   _RimSoftness;
            half4  _OutlineColor;
            float  _OutlineWidth;
            half   _OutlineMinPixels;
        CBUFFER_END

        // Simple hash / value noise (used for boundary wobble without textures)
        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float ValueNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            float a = Hash21(i);
            float b = Hash21(i + float2(1, 0));
            float c = Hash21(i + float2(0, 1));
            float d = Hash21(i + float2(1, 1));
            float2 u = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
        }

        // Atmospheric perspective that blends into the background color by camera distance (view depth)
        float3 ApplyDepthTint(float3 color, float viewDepth)
        {
            float range = max(_DepthTintEnd - _DepthTintStart, 1e-4);
            float t = saturate((viewDepth - _DepthTintStart) / range) * _DepthTintStrength;
            return lerp(color, _DepthTintColor.rgb, t);
        }
        ENDHLSL

        // ------------------------------------------------------------
        // 1) Main toon lighting pass
        // ------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
                half   fogFactor   : TEXCOORD4;
            };

            // Cut bright/dark based on half Lambert and shake the boundary with wobble
            float ToonStep(float NdotL, float wobble)
            {
                float h = NdotL * 0.5 + 0.5 + wobble;
                return smoothstep(_ShadeThreshold - _ShadeSoftness,
                                  _ShadeThreshold + _ShadeSoftness, h);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = vp.positionCS;
                OUT.positionWS = vp.positionWS;
                OUT.normalWS = vn.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.shadowCoord = GetShadowCoord(vp);
                OUT.fogFactor = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                clip(tex.a - _Cutoff);

                // Saturation control
                float3 albedo = tex.rgb;
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                albedo = lerp(lum.xxx, albedo, _Saturation);

                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float3 Nraw = normalize(IN.normalWS);
                Nraw *= IS_FRONT_VFACE(facing, 1.0, -1.0);

                // Light Flatten: pull the normal toward the camera to reduce shading on curved surfaces
                float3 N = normalize(lerp(Nraw, V, _LightFlatten));

                // Shading boundary wobble (based on world coordinates, so the boundary does not shake when the camera moves)
                float wobNoise = ValueNoise(IN.positionWS.xy * _WobbleScale + IN.positionWS.z * 0.37);
                float wobble = (wobNoise * 2.0 - 1.0) * _WobbleStrength;

                // Shadow coordinates (cascades must be computed per pixel for accurate boundaries)
                float4 shadowCoord = IN.shadowCoord;
                #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                #endif

                // Main light
                Light mainLight = GetMainLight(shadowCoord);
                float band = ToonStep(dot(N, mainLight.direction), wobble);
                float shadowStep = smoothstep(0.5 - _ShadeSoftness + wobble,
                                              0.5 + _ShadeSoftness + wobble,
                                              mainLight.shadowAttenuation);
                float lit = band * shadowStep;

                float3 tone = lerp(_ShadeColor.rgb, float3(1, 1, 1), lit);
                float3 color = albedo * tone * mainLight.color * mainLight.distanceAttenuation;

                // Ambient light (prevents it from getting too dark)
                color += albedo * SampleSH(N) * _AmbientInfluence;

                // Additional lights (point/spot)
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint i = 0u; i < lightCount; ++i)
                    {
                        Light l = GetAdditionalLight(i, IN.positionWS);
                        float b = ToonStep(dot(N, l.direction), wobble);
                        color += albedo * l.color * l.distanceAttenuation * l.shadowAttenuation * b;
                    }
                #endif

                // Rim light (silhouette-based, so uses the normal before Flatten, only on the lit side)
                float rimDot = 1.0 - saturate(dot(Nraw, V));
                float rim = smoothstep(_RimAmount - _RimSoftness, _RimAmount + _RimSoftness, rimDot) * lit;
                color += rim * _RimColor.rgb;

                // Screen-fixed brush stroke / paper texture overlay
                float2 suv = IN.positionCS.xy / _ScreenParams.xy;
                suv.x *= _ScreenParams.x / _ScreenParams.y;
                float3 paint = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, suv * _PaintScale).rgb;
                color *= lerp(float3(1, 1, 1), paint, _PaintStrength);

                // Distance-based color blend -> fog
                float viewDepth = abs(TransformWorldToView(IN.positionWS).z);
                color = ApplyDepthTint(color, viewDepth);
                color = MixFog(color, IN.fogFactor);

                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------
        // 2) Outline pass (inverted mesh method)
        //    - Thickness = world units (gets thinner with perspective) + guaranteed minimum pixel thickness
        //    - Hard-edge (angular low-poly) meshes may have the line break at corners
        // ------------------------------------------------------------
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float  viewDepth  : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
            };

            Varyings OutlineVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;

                // If all thicknesses are 0, send it off screen so nothing is drawn
                if (_OutlineWidth < 0.0001 && _OutlineMinPixels < 0.01)
                {
                    OUT.positionCS = float4(2, 2, 2, 1);
                    return OUT;
                }

                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);

                // Expand in the normal direction in world units
                float4 posCS0 = TransformWorldToHClip(positionWS);
                float4 posCS = TransformWorldToHClip(positionWS + normalWS * _OutlineWidth);

                // If the pixels actually pushed out on screen are fewer than the minimum, push out the missing amount more
                float2 dirCS = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
                dirCS = dirCS / max(length(dirCS), 1e-4);
                float2 movedPx = (posCS.xy / posCS.w - posCS0.xy / posCS0.w) * _ScreenParams.xy * 0.5;
                float extraPx = max(_OutlineMinPixels - length(movedPx), 0.0);
                posCS.xy += dirCS * (extraPx * 2.0 / _ScreenParams.xy) * posCS.w;

                OUT.positionCS = posCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.viewDepth = abs(TransformWorldToView(positionWS).z);
                OUT.fogFactor = ComputeFogFactor(posCS.z);
                return OUT;
            }

            half4 OutlineFrag(Varyings IN) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                clip(a - _Cutoff);

                // Apply the same Depth Tint so lines of far props melt into the background color
                float3 color = ApplyDepthTint(_OutlineColor.rgb, IN.viewDepth);
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------
        // 3) Shadow caster (alpha clip supported)
        // ------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            // [2026-10-10] LerpWhiteTo, used by Shadows.hlsl, is defined in the file below, so include it first (without it, a compile error occurs)
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);

                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                OUT.positionCS = positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                clip(a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------
        // 4) Depth pass (for camera depth texture / depth pre-pass)
        // ------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                clip(a - _Cutoff);
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }
}
