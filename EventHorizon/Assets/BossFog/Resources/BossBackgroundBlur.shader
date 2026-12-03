// EventHorizon - Boss Background Blur
// 카메라 Opaque Texture를 흐려서 이 쿼드보다 '뒤'에 있는 불투명 오브젝트만 흐리게 보이게 합니다.
// 쿼드보다 앞(황금링, 기둥, 캐릭터)은 깊이 테스트로 가려져 그대로 선명합니다. 밝기/색은 바꾸지 않습니다.
Shader "EventHorizon/BossBackgroundBlur"
{
    Properties
    {
        _Radius ("Blur Radius (texel)", Range(0, 12)) = 3
        _Strength ("Strength", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent-400" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _CameraOpaqueTexture;
            float4 _CameraOpaqueTexture_TexelSize;
            float _Radius;
            float _Strength;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float4 scr : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.scr = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.scr.xy / i.scr.w;
                float2 texel = _CameraOpaqueTexture_TexelSize.xy * _Radius;

                // 골든 앵글 원판 샘플링 (24탭)
                float3 acc = tex2D(_CameraOpaqueTexture, uv).rgb;
                float wsum = 1.0;
                const float GA = 2.39996323;
                for (int k = 1; k <= 24; k++)
                {
                    float r = sqrt(k / 24.0);
                    float a = k * GA;
                    float2 o = float2(cos(a), sin(a)) * r * texel;
                    float w = 1.0 - r * 0.5;
                    acc += tex2D(_CameraOpaqueTexture, uv + o).rgb * w;
                    wsum += w;
                }
                return fixed4(acc / wsum, _Strength);
            }
            ENDCG
        }
    }
    FallBack Off
}
