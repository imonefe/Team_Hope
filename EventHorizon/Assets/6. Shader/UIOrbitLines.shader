// [2026-12-02 추가] 인트로 배경 궤도선 (UI Image 에 쓴다. 그림 파일 없이 계산으로만 그린다)
// - 이 재질을 쓴 Image 의 정중앙이 궤도의 중심이다. 인트로에서는 Title/OrbitLines 가 로고 별 문양 위에 놓여 있어 로고를 따라다닌다.
// - _RectSize 는 그 Image 의 Width(= Height) 와 같은 값이어야 간격 · 굵기가 화면 px 단위로 맞는다.
// - 선은 반투명으로 덮고, 금색 점은 빛처럼 더해진다. 전체 진하기는 Image 의 Color 알파로도 줄일 수 있다.
// - [2026-12-02 다듬음] 선 가장자리를 화면 픽셀 크기에 맞춰 부드럽게 + 옅은 번짐, 토막 끝이 서서히 사라짐,
//   투명도를 '눈에 보이는 밝기' 기준으로 보정 (이 프로젝트는 색을 선형으로 섞어서, 보정 없이는 가장자리가 딱딱해 보인다. 어두운 배경 기준).
Shader "EventHorizon/UI/OrbitLines"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _LineColor ("선 색 (기본)", Color) = (0.73, 0.77, 0.63, 1)
        _GoldColor ("선 색 (세 줄마다 금색) · 점 색", Color) = (1, 0.86, 0.55, 1)
        _Strength ("선 진하기", Range(0, 1)) = 0.9
        _DotStrength ("금색 점 밝기", Range(0, 4)) = 2.7
        _RectSize ("Image 한 변 크기 (px, Width 와 같게)", Float) = 4400
        _Spacing ("궤도 간격 (px)", Float) = 88
        _Thickness ("선 굵기 (px)", Range(0.5, 6)) = 1.3
        _Feather ("선 가장자리 부드러움 (px)", Range(0, 4)) = 0.9
        _Soft ("선 주변 번짐 세기", Range(0, 1)) = 0.2
        _SoftWidth ("선 주변 번짐 폭 (px)", Range(1, 30)) = 6
        _EndFade ("토막 끝이 사라지는 길이 (px)", Range(0, 300)) = 90
        _FadeRadius ("멀어질수록 흐려지는 거리 (px)", Float) = 2600
        _Speed ("회전 빠르기 배율", Range(0, 5)) = 1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha      // 선 = 반투명 덮기, 점 = 더하기 (둘을 한 번에 내보내려고 미리 곱한 색을 쓴다)
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            fixed4 _Color, _LineColor, _GoldColor;
            float _Strength, _DotStrength, _RectSize, _Spacing, _Thickness, _FadeRadius, _Speed;
            float _Feather, _Soft, _SoftWidth, _EndFade;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            // 줄 번호 → 0~1 사이의 고정된 값 (줄마다 속도 · 끊김 · 점 유무를 다르게 하려고 쓴다)
            float h1 (float n) { return frac(sin(n) * 43758.5453); }

            fixed4 frag (v2f i) : SV_Target
            {
                // 중심에서 떨어진 거리(px)와 방향(각도)
                float2 d = (i.uv - 0.5) * _RectSize;
                d.y = -d.y;
                float r = length(d);
                float a = atan2(d.y, d.x);
                float t = _Time.y * _Speed;

                // 몇 번째 궤도인지, 그 궤도 선에서 얼마나 떨어졌는지
                float sp = max(_Spacing, 1.0);
                float k = floor(r / sp);
                float ringR = (k + 0.5) * sp;
                float fromLine = abs(r - ringR);
                float notCenter = step(1.0, k);                     // 가장 안쪽 한 칸은 비운다 (로고 문양 자리)

                // 줄마다 다른 속도 · 번갈아 반대 방향으로 돌고, 2~4 토막으로 끊긴다
                float dir = fmod(k, 2.0) < 0.5 ? 1.0 : -1.0;
                float rot = t * (0.05 + 0.035 * h1(k)) * dir;
                float pieces = 2.0 + floor(h1(k + 3.0) * 3.0);
                float s = frac((a + rot) / 6.2832 * pieces + h1(k));       // 토막 한 주기 안에서의 위치 0~1 (0.38 부터 선이 보인다)
                float arc = 6.2832 * max(r, 1.0) / pieces;                 // 그 주기의 실제 길이 (px)
                float e = clamp(_EndFade / arc, 0.0005, 0.25);             // 양 끝이 사라지는 구간
                float seg = smoothstep(0.38, 0.38 + e, s) * (1.0 - smoothstep(1.0 - e, 1.0, s));

                // 선 본체: 화면 1픽셀이 몇 px 인지(aa)를 재서, 화면이 축소돼도 계단이 지지 않게 가장자리를 푼다
                float aa = max(fwidth(r), 0.0001);
                float halfW = _Thickness * 0.5;
                float core = 1.0 - smoothstep(max(halfW - 0.5 * aa, 0.0), halfW + 0.5 * aa + _Feather, fromLine);
                // 선 주변의 옅은 번짐
                float halo = exp(-fromLine / max(_SoftWidth, 0.1)) * _Soft;

                float fade = 1.0 - smoothstep(200.0, max(_FadeRadius, 201.0), r);
                float lineA = saturate((core + halo) * seg * fade * notCenter * _Strength);

                // 일부 궤도 위를 도는 작은 금색 점 (밝은 심 + 넓고 옅은 빛)
                float pa = frac(t * (0.02 + 0.02 * h1(k + 9.0)) + h1(k + 4.0)) * 6.2832 - 3.1416;
                float da = abs(fmod(a - pa + 3.1416 + 12.5664, 6.2832) - 3.1416) * r;
                float dd = length(float2(da, r - ringR));
                float dotI = (exp(-dd / 3.0) + exp(-dd / 11.0) * 0.18) * step(0.55, h1(k + 7.0)) * notCenter * _DotStrength;

            #ifndef UNITY_COLORSPACE_GAMMA
                // 선형 색 공간: 위에서 구한 값은 '눈에 보이는 밝기'라서, 실제로 섞을 양으로 바꿔 준다
                lineA = pow(lineA, 2.2);
                dotI = pow(min(dotI, 4.0), 2.2);
            #endif

                fixed3 lineCol = fmod(k, 3.0) < 0.5 ? _GoldColor.rgb : _LineColor.rgb;
                float3 rgb = (lineCol * lineA + _GoldColor.rgb * dotI) * i.color.rgb * i.color.a;
                return fixed4(rgb, lineA * i.color.a);
            }
            ENDCG
        }
    }
}
