// [2026-12-03 추가] 로비 창 안쪽 "깊이 안개" 한 장 — LobbyWindowDepth 가 창 안쪽 복도에 여러 장 겹쳐 그림.
//   앞쪽 판은 옅고 뒤로 갈수록 진해져서, 뒤에 있는 책장일수록 안개 색에 더 묻힘 = 멀리 있는 것처럼 보임 (대기 원근).
//   판 가장자리는 부드럽게 사라지게 해서 판 모양이 보이지 않게 함.
Shader "EventHorizon/LobbyDepthHaze"
{
    Properties
    {
        _Color ("안개 색 (알파 = 진하기)", Color) = (0.08, 0.085, 0.1, 0.1)
        _EdgeSoft ("가장자리 부드러움", Range(0, 0.5)) = 0.08
        _TopDark ("위쪽 더 진하게", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "HazeForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _EdgeSoft; half _TopDark;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 q : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS); o.q = v.positionOS.xy; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.q * 0.5 + 0.5;
                float s = max(_EdgeSoft, 0.0001);
                float edge = smoothstep(0.0, s, uv.x) * smoothstep(0.0, s, 1.0 - uv.x) * smoothstep(0.0, s, uv.y) * smoothstep(0.0, s, 1.0 - uv.y);
                float top = 1.0 + _TopDark * smoothstep(0.3, 1.0, uv.y);
                return half4(_Color.rgb, saturate(_Color.a * top) * edge);
            }
            ENDHLSL
        }
    }
}
