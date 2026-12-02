// Room2S 바닥 안개용 셰이더 — 월드 좌표 기준으로 흘러가는 구름 무늬를 바닥에서 위로 옅어지게 그린다.
// 빛을 받지 않는(Unlit) 반투명 셰이더. 값은 Room2SAtmosphere 컴포넌트가 매 프레임 넣어 준다.
// [2026-11-27] _EdgeBlur: 안개 윗면(경계)을 구름처럼 또렷하지 않게 흐려 줌 (0 = 원래 모양, 1 = 아주 부드럽게).
// [2026-11-27 2차] _Phase / _UsePhase: 흐르는 위상을 스크립트가 쌓아서 넣음 (속도가 바뀌어도 무늬가 튀지 않음 — 예전엔 시간 × 속도라 속도가 흔들릴 때마다 무늬가 확 밀렸음)
// [2026-11-29] _Solid: 0 = 그대로, 1 = 낮은 곳도 꽉 채운 두터운 안개벽 (근경 앞 안개 겹이 씀 — 그 뒤 모델 윤곽이 안개 사이로 비치지 않게)
// [2026-11-27 2차] _Smoke: 0 = 예전 구름 무늬, 1 = 연기 같은 가늘고 길게 흐르는 올 (뭉게뭉게 덩어리 없음, 윗면 경계 없이 부드럽게 사라짐). 캐릭터 앞 · 뒤 2D 안개에 씀
Shader "EventHorizon/Room2S/Mist"
{
    Properties
    {
        _Color ("Color", Color) = (0.5, 0.56, 0.51, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1
        _FloorY ("Floor Y (world)", Float) = 0
        _Height ("Height", Float) = 3
        _Falloff ("Height Falloff", Range(0.2, 6)) = 1.3
        _Wispy ("Wispiness", Range(0, 1)) = 0.75
        _Scale ("Noise Scale", Float) = 0.35
        _Speed ("Scroll Speed", Float) = 0.35
        _Stretch ("Horizontal Stretch", Range(1, 6)) = 2.5
        _Seed ("Seed", Float) = 0
        _EdgeBlur ("Top Edge Blur", Range(0, 1)) = 0
        _EdgeSoft ("Top Edge Extra Softness", Range(0, 1)) = 0
        _Phase ("Flow Phase (script)", Float) = 0
        _UsePhase ("Use Phase (0 = 시간 × 속도 / 1 = _Phase)", Float) = 0
        _Smoke ("Smoke Look (0~1)", Range(0, 1)) = 0
        _Solid ("Solid Fill (0 = 그대로, 1 = 낮은 곳도 꽉 채운 두터운 안개벽 · 구름 구멍 메움)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Mist"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _FloorY;
                float _Height;
                float _Falloff;
                float _Wispy;
                float _Scale;
                float _Speed;
                float _Stretch;
                float _Seed;
                float _EdgeBlur;
                float _EdgeSoft;
                float _Phase;
                float _UsePhase;
                float _Smoke;
                float _Solid;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + float2(17.1, 9.7);
                    a *= 0.5;
                }
                return v;
            }

            // [2026-11-27] 연기 모양: 가로로 길게 흐르는 가는 올(능선 무늬)을 휘어진 좌표로 겹쳐 그린다. 덩어리(뭉게뭉게) · 날카로운 윤곽 없음.
            // 반환: x = 밀도 무늬(0~1), y = 올의 높이 변화(0~1, 클수록 높이 솟음)
            float2 smokeField(float3 wpos, float t)
            {
                float k = _Scale * 2.0;
                float2 sp = float2(wpos.x * 0.12, wpos.y * 1.9) * k;
                sp.x += t * 0.3 + _Seed * 13.7;
                sp.y += _Seed * 5.1;
                float2 wv = float2(fbm(sp * 0.5 + float2(1.7, t * 0.05)), fbm(sp * 0.5 + float2(9.1, 4.3 - t * 0.08)));
                float2 q = sp + (wv - 0.5) * 2.6;
                float r = fbm(q + float2(t * 0.15, 0.0));
                float ridge = 1.0 - abs(r * 2.0 - 1.0);          // r=0.5 근처가 가장 진한 능선 → 가늘고 긴 올
                ridge = ridge * ridge;
                float body = saturate((fbm(sp * 0.35 + wv * 0.9 + float2(t * 0.1, 5.5)) - 0.25) * 2.0);   // 아주 부드러운 큰 농담
                float dens = lerp(0.3, 1.0, ridge) * lerp(0.45, 1.0, body);
                return float2(dens, saturate(body * 0.6 + ridge * 0.4));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _UsePhase > 0.5 ? _Phase : _Time.y * _Speed;

                if (_Smoke > 0.001)
                {
                    float2 sf = smokeField(i.positionWS, t);
                    float dn = lerp(1.0, sf.x, _Smoke);
                    float hRaw = (i.positionWS.y - _FloorY) / max(_Height, 0.001);
                    float h = hRaw / lerp(1.0, lerp(0.5, 1.3, sf.y), _Smoke);   // 올이 진한 곳은 높이 솟고 옅은 곳은 낮게 → 윗면이 일정한 선이 되지 않음
                    float s = saturate(1.0 - h);
                    float s5 = s * s * s * (s * (s * 6.0 - 15.0) + 10.0);          // 끝이 0 으로 아주 천천히 닿는 곡선 (경계가 안 보임)
                    float vert = pow(s5, max(_Falloff * 0.5, 0.5));
                    float aS = saturate(vert * dn * _Intensity * _Color.a);
                    half3 colS = _Color.rgb * lerp(1.0, lerp(0.8, 1.15, sf.x), _Smoke);
                    return half4(colS, aS);
                }

                float2 p = float2(i.positionWS.x / _Stretch, i.positionWS.y) * _Scale;
                p.x += t + _Seed * 13.7;
                p.y += _Seed * 5.1;

                float w = fbm(p * 0.55 + float2(-t * 0.35, 3.1));
                float n = fbm(p + w * 1.6);
                float nn = saturate((n - 0.2) / 0.55);
                float cloud = lerp(1.0, nn * 1.5, _Wispy);

                // 윗면 흐림: 경계의 요철을 저주파 무늬로만 흔들고, 끝부분을 부드러운 곡선으로 풀어 구름 윤곽이 안 보이게 한다.
                // _EdgeSoft(0~1): 경계를 "아예 안 보이게" 하는 추가 흐림. 0 이면 위 동작 그대로.
                float b = saturate(_EdgeBlur);
                float sf = saturate(_EdgeSoft);
                float h = (i.positionWS.y - _FloorY) / max(_Height, 0.001);
                h += (lerp(n, w, b) - 0.5) * 0.9 * _Wispy * lerp(1.0, 0.6, b) * lerp(1.0, 0.25, sf);   // 윗면이 무늬 모양으로 울퉁불퉁한 것을 거의 없앰
                float s = saturate(1.0 - h);
                s = lerp(s, s * s * (3.0 - 2.0 * s), b);
                float pw = lerp(_Falloff, _Falloff * 0.8, b);
                float vert = pow(s, pw);
                float s5 = s * s * s * (s * (s * 6.0 - 15.0) + 10.0);                                  // 끝이 0 으로 아주 천천히 닿는 곡선
                vert = lerp(vert, pow(s5, max(pw * 0.65, 0.6)), sf);
                cloud = lerp(1.0, cloud, lerp(1.0, s, b) * lerp(1.0, 0.5, sf));   // 윗쪽으로 갈수록 뭉침 얼룩을 줄여 경계를 매끈하게

                // [2026-11-29] _Solid: 근경 앞 안개용 — 밀도가 낮은 곳(안개 윗부분)도 최대 3배까지 끌어올려 아래쪽을 꽉 채우고,
                //   구름 무늬의 구멍을 메워 그 뒤 모델의 윤곽 · 줄무늬가 안개 사이로 비치지 않게 한다. 0 이면 이전과 같음.
                vert = saturate(vert * (1.0 + _Solid * 2.0));
                cloud = lerp(cloud, 1.0, _Solid * 0.85);

                float a = saturate(vert * cloud * _Intensity * _Color.a);
                half3 col = _Color.rgb * lerp(0.75, 1.2, nn);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
