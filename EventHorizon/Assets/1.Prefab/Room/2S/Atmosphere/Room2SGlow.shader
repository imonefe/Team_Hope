// Room2S 전광판 빛번짐용 셰이더 — 가산(Additive) 빛.
// 빛을 받지 않는(Unlit) 셰이더. 값은 Room2SAtmosphere 컴포넌트(전광판 빛번짐)가 매 프레임 넣어 준다.
//
// [2026-11-29] "안쪽만" 방식 추가 — 빛이 전광판 모델 면 안쪽 테두리에서만 나고 패널 밖으로 번지지 않음.
//   · _Mode 1 : 전광판 모델 메시를 그대로 위에 덧그림(면 모양 밖에는 그릴 픽셀 자체가 없음). 테두리까지의 거리는 메시 경계 상자의 가로 · 세로 축으로 잼
//   · _Mode 0 + _Outside 0 : (메시를 못 쓸 때) 경계 상자 크기 그대로의 사각형 안쪽 테두리만 빛냄
//   · _Mode 0 + _Outside 1 : 예전 방식 — 사각형 둘레 바깥으로 번짐 (billboardGlowInsideOnly 를 끄면 이 모드)
Shader "EventHorizon/Room2S/Glow"
{
    Properties
    {
        _Color ("Color", Color) = (0.55, 0.75, 0.85, 1)
        _Intensity ("Intensity", Range(0, 4)) = 0.5
        _Rect ("Screen Rect Half Size (예전 바깥 번짐 방식에서 사각형이 차지하는 비율)", Vector) = (0.45, 0.45, 0, 0)
        _Falloff ("Falloff", Range(0.5, 8)) = 2.2
        _Inner ("Inner Strength (전광판 면 위 덧칠)", Range(0, 1)) = 0.3
        _Flicker ("Flicker", Range(0, 1)) = 0.1
        _Seed ("Seed", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        _Mode ("Shape (0 quad / 1 model mesh)", Float) = 0
        _Outside ("Spill outside (1 = old)", Float) = 0
        _RimW ("Rim Width (world)", Float) = 0.3
        _Ctr ("Mesh Bounds Center (object space)", Vector) = (0, 0, 0, 0)
        _AxU ("Panel U axis (object space one-hot)", Vector) = (1, 0, 0, 0)
        _AxV ("Panel V axis (object space one-hot)", Vector) = (0, 1, 0, 0)
        _Ext ("Half Extents u,v (object) + World Scale u,v", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Glow"
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            Offset -1, -1          // 같은 메시를 덧그릴 때 면과 깊이가 겹쳐 깜빡이지 않게 살짝 카메라 쪽으로

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float4 _Rect;
                float _Falloff;
                float _Inner;
                float _Flicker;
                float _Seed;
                float _Mode;
                float _Outside;
                float _RimW;
                float4 _Ctr;
                float4 _AxU;
                float4 _AxV;
                float4 _Ext;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posOS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.posOS = v.positionOS.xyz;
                return o;
            }

            float hash11(float x)
            {
                x = frac(x * 0.1031);
                x *= x + 33.33;
                x *= x + x;
                return frac(x);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float g;
                if (_Mode < 0.5 && _Outside > 0.5)
                {
                    // 예전 방식: 사각형 가장자리에서 가장 밝고 바깥으로 갈수록 옅어짐
                    float2 p = (i.uv - 0.5) * 2.0;                       // -1..1
                    float2 r = max(_Rect.xy, 0.01);
                    float2 q = abs(p) - r;                               // 사각형 가장자리까지의 거리 (안쪽은 음수)
                    float outside = length(max(q, 0.0)) / max(1.0 - min(r.x, r.y), 0.001);
                    g = pow(saturate(1.0 - outside), _Falloff);
                    float sd = max(q.x, q.y);
                    g *= lerp(_Inner, 1.0, smoothstep(-0.2, 0.0, sd));    // 전광판 면 안쪽은 _Inner 만큼만 (가장자리 쪽으로 갈수록 밝아짐)
                }
                else
                {
                    // 안쪽만: 면 위의 점 → 두 축(가로 · 세로) 좌표 → 가장 가까운 테두리까지의 월드 거리 → 테두리에서 가장 밝고 안쪽으로 갈수록 옅어짐
                    float2 pl;
                    if (_Mode > 0.5)
                    {
                        float3 d = i.posOS - _Ctr.xyz;
                        pl = float2(dot(d, _AxU.xyz), dot(d, _AxV.xyz));
                    }
                    else
                    {
                        pl = (i.uv - 0.5) * 2.0 * _Ext.xy;
                    }
                    float2 e = max((_Ext.xy - abs(pl)) * _Ext.zw, 0.0);  // 각 방향 테두리까지의 월드 거리 (면 안쪽은 양수)
                    float dist = min(e.x, e.y);
                    float rim = pow(saturate(1.0 - dist / max(_RimW, 0.001)), _Falloff);
                    g = lerp(_Inner, 1.0, rim);
                }
                // 흔들림: 느린 숨쉬기 + 자잘한 깜빡임
                float tt = _Time.y;
                float fl = 1.0 + _Flicker * ((hash11(floor(tt * 11.0) + _Seed) - 0.5) * 1.2 + sin(tt * 2.1 + _Seed) * 0.4);
                return half4(_Color.rgb * (g * _Intensity * fl), 1.0);
            }
            ENDHLSL
        }
    }
}
