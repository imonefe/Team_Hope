// [2026-12-02 신규] 최종 보스방 어두운 필터 (곱하기)
// [2026-12-02 수정] 구역 밖을 어둡게 → 구역 '안'에서 타원 비네트: 가운데는 그대로, 가장자리로 갈수록 동그랗게 어두워짐
//  큰 사각형(Quad) 하나를 2D 카메라에서 타일맵 · 캐릭터보다 뒤(정렬 500)에 그려, 그 전에 그려진 3D 배경 · 안개를 어둡게 함
//  가운데 = 이 오브젝트 위치 + _CenterOffset, 맵 구역 = 가운데 ± _InnerSize (월드)
//  r = 구역 크기로 나눈 거리 (구역 가로 · 세로 끝 = 1, 모서리 ≈ 1.41) → 타원
//  밝기 = _CenterMul → (r 이 _Start ~ _End 로 갈수록) _EdgeMul, 곡선 _Curve
Shader "EventHorizon/RoomDarkFrame"
{
    Properties
    {
        _InnerSize ("맵 구역 반 크기 (가로, 세로 · 월드)", Vector) = (25, 7, 0, 0)
        _CenterOffset ("밝은 가운데 위치 (구역 크기 비율, 가로, 세로)", Vector) = (0, 0.15, 0, 0)
        _Start ("어두워지기 시작 (가운데 0 · 구역 끝 1)", Range(0, 1.5)) = 0.45
        _End ("가장 어두워지는 곳", Range(0.2, 2)) = 1.35
        _Curve ("어두워지는 곡선 (클수록 가장자리에 몰림)", Range(0.3, 4)) = 1.4
        _CenterMul ("가운데 밝기 (1 = 그대로)", Range(0, 1)) = 1
        _EdgeMul ("가장자리 밝기 (1 = 그대로)", Range(0, 1)) = 0.2
        _Tint ("가장자리 색 (곱함)", Color) = (1, 0.97, 0.94, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend DstColor Zero

        Pass
        {
            Name "RoomDarkFrame"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float4 _InnerSize, _CenterOffset;
                float _Start, _End, _Curve, _CenterMul, _EdgeMul;
                half4 _Tint;
            CBUFFER_END

            Varyings vert (Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float3 c = TransformObjectToWorld(float3(0, 0, 0));
                o.local = ws.xy - c.xy;
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 size = max(_InnerSize.xy, 0.01);
                float2 uv = i.local / size - _CenterOffset.xy;   // 구역 끝 = 1
                float r = length(uv);                             // 타원 거리
                float t = saturate((r - _Start) / max(_End - _Start, 1e-3));
                t = pow(smoothstep(0.0, 1.0, t), _Curve);
                half3 edge = _EdgeMul * _Tint.rgb;
                return half4(lerp(_CenterMul.xxx, edge, t), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
