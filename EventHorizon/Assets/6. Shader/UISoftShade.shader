// [2026-12-03] UI 부드러운 그림자 — 그림 파일 없이 가장자리가 부드럽게 사라지는 타원 (메뉴 뒤 어둠 · 가독성용)
//  Image 에 이 재질을 넣고 Image 색(알파 포함)으로 진하기를 정함. 스프라이트 없어도 됨
//  _Inner: 가운데 진한 부분 크기 (0 = 가운데부터 바로 옅어짐, 1 = 끝까지 진함)
Shader "EventHorizon/UISoftShade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("색 (Image 색과 곱함)", Color) = (1, 1, 1, 1)
        _Inner ("가운데 진한 범위", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            fixed4 _Color;
            float _Inner;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float d = length((i.uv - 0.5) * 2.0);
                float a = 1.0 - smoothstep(_Inner, 1.0, d);
                return fixed4(i.color.rgb, i.color.a * a * a);
            }
            ENDCG
        }
    }
}
