// EventHorizon - Boss Foreground (근경 프레임)
// 2D 근경 그림을 3D 장면에 어울리게: 밝기/채도/색감/깊이 안개/근경 흐림(밉 바이어스)/바깥쪽 어둡게
Shader "EventHorizon/BossForeground"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 0.95, 0.88, 1)
        _Brightness ("Brightness", Range(0, 2)) = 0.6
        _Saturation ("Saturation", Range(0, 1.5)) = 0.8
        _FogColor ("Depth Fog Color", Color) = (0.18, 0.15, 0.12, 1)
        _FogAmount ("Depth Fog", Range(0, 1)) = 0.1
        _Blur ("Blur (mip bias)", Range(0, 5)) = 1.2
        _EdgeDarken ("Outer Edge Darken", Range(0, 1)) = 0.35
        _EdgeSide ("Edge Side (0=Left,1=Right)", Float) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent+200" "RenderType"="Transparent" "IgnoreProjector"="True" }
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

            sampler2D _MainTex;
            fixed4 _Tint;
            float _Brightness, _Saturation, _FogAmount, _Blur, _EdgeDarken, _EdgeSide, _Alpha;
            fixed4 _FogColor;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2Dbias(_MainTex, float4(i.uv, 0, _Blur));
                float3 rgb = c.rgb * _Brightness;
                float lum = dot(rgb, float3(0.299, 0.587, 0.114));
                rgb = lerp(lum.xxx, rgb, _Saturation);
                rgb *= _Tint.rgb;
                rgb = lerp(rgb, _FogColor.rgb, _FogAmount);

                float x = _EdgeSide < 0.5 ? i.uv.x : 1.0 - i.uv.x;
                rgb *= lerp(1.0 - _EdgeDarken, 1.0, smoothstep(0.0, 0.7, x));

                return fixed4(rgb, c.a * _Alpha * _Tint.a);
            }
            ENDCG
        }
    }
    FallBack Off
}
