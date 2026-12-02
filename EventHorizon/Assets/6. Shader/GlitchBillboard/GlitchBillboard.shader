// 전광판 (경고 화면 / 지직이는 글리치 화면) [2026-11-27 추가]
// - 경고 화면: 위아래 노란·검정 줄무늬가 한쪽으로 계속 흐르고, 가운데 WARNING 글자가 둥실 떠 있고, 그 위로 글리치가 지직인다
// - 글리치만: 화면 전체가 가로줄 노이즈로 지직인다 (경고 화면 끄기)
// 화면 방향은 GlitchBillboardSetup 도구가 메쉬를 보고 자동으로 맞춘다 (UV가 돌아가 있어도 글자가 똑바로 보이게).
// 글리치는 초당 몇 번만 바뀌게 해서(지직임 속도) 너무 자글자글하지 않게 했다.
Shader "EventHorizon/GlitchBillboard"
{
    Properties
    {
        [ToggleUI] _WarningOn ("경고 화면 (끄면 글리치만)", Float) = 1
        _BgColor ("바탕 색", Color) = (0.02, 0.02, 0.02, 1)
        _Brightness ("전체 밝기 (1 이상이면 블룸)", Range(0, 5)) = 1.3

        [Header(Stripes)]
        _StripeColorA ("줄 색 1 (노랑)", Color) = (1, 0.78, 0, 1)
        _StripeColorB ("줄 색 2 (검정)", Color) = (0.02, 0.02, 0.02, 1)
        [Enum(Right,0,Left,1)] _StripeDir ("줄 이동 방향 (Right 오른쪽 / Left 왼쪽)", Float) = 0
        _StripeSpeed ("줄 이동 속도", Range(0, 5)) = 0.6
        [ToggleUI] _StripeOpposite ("아래 줄은 반대 방향으로", Float) = 0
        _StripeSize ("줄 간격", Range(0.03, 0.8)) = 0.22
        _StripeBalance ("노랑 비율", Range(0.1, 0.9)) = 0.6
        _StripeSlant ("줄 기울기 (음수 = 오른쪽 위로, 양수 = 오른쪽 아래로)", Range(-2, 2)) = -1
        _BandHeight ("줄 띠 높이", Range(0, 0.45)) = 0.15

        [Header(WARNING Text)]
        [NoScaleOffset] _TextTex ("글자 (거리장 텍스처)", 2D) = "black" {}
        _TextColor ("글자 색", Color) = (1, 0.8, 0.05, 1)
        _TextSize ("글자 크기 (화면 너비 대비)", Range(0.1, 1)) = 0.62
        _TextFloat ("둥실거림 크기", Range(0, 0.1)) = 0.02
        _TextFloatSpeed ("둥실거림 속도", Range(0, 5)) = 1.2
        _TextGlow ("글자 번짐", Range(0, 1)) = 0.35

        [Header(Glitch)]
        _GlitchColorA ("글리치 밝은 색", Color) = (1, 1, 1, 1)
        _GlitchColorB ("글리치 어두운 색", Color) = (0, 0, 0, 1)
        _GlitchIntensity ("글리치 세기", Range(0, 1)) = 0.5
        _GlitchFrequency ("크게 지직이는 빈도", Range(0, 1)) = 0.35
        _GlitchRate ("지직임 속도 (초당 바뀌는 횟수)", Range(1, 30)) = 8
        _GlitchLines ("글리치 줄 개수 (적을수록 굵게)", Range(20, 400)) = 150
        _Sparkle ("반짝이 점", Range(0, 1)) = 0.5

        [Header(Screen)]
        _Scanline ("주사선 진하기", Range(0, 1)) = 0.25
        _ScanlineCount ("주사선 개수", Range(20, 600)) = 140

        // 도구가 자동으로 채움: UV → 화면 좌표 (xyz = 계수, ScreenMapX.w = 가로/세로 비율)
        [HideInInspector] _ScreenMapX ("화면 X", Vector) = (1, 0, 0, 1)
        [HideInInspector] _ScreenMapY ("화면 Y", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _WarningOn;
            half4 _BgColor;
            half _Brightness;
            half4 _StripeColorA;
            half4 _StripeColorB;
            half _StripeDir;
            half _StripeSpeed;
            half _StripeOpposite;
            half _StripeSize;
            half _StripeBalance;
            half _StripeSlant;
            half _BandHeight;
            float4 _TextTex_TexelSize;
            half4 _TextColor;
            half _TextSize;
            half _TextFloat;
            half _TextFloatSpeed;
            half _TextGlow;
            half4 _GlitchColorA;
            half4 _GlitchColorB;
            half _GlitchIntensity;
            half _GlitchFrequency;
            half _GlitchRate;
            half _GlitchLines;
            half _Sparkle;
            half _Scanline;
            half _ScanlineCount;
            float4 _ScreenMapX;
            float4 _ScreenMapY;
        CBUFFER_END

        TEXTURE2D(_TextTex);
        SAMPLER(sampler_TextTex);

        struct Attributes
        {
            float3 positionOS : POSITION;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float fogFactor : TEXCOORD1;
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

        // 가로줄 글리치 무늬 (0 = 어두운 색, 1 = 밝은 색)
        //  큰 얼룩 위에 줄마다 밝기가 다른 가로줄 + 블록 + 가끔 굵은 띠 + 가는 격자 + 물결 + 반짝이 점
        float GlitchField(float2 s, float A, float t)
        {
            float rate = _GlitchRate;
            float rows = _GlitchLines;
            float tq = floor(t * rate);

            float patch = Fbm(float2(s.x * A * 1.2 + t * 0.02, s.y * 4.0 + floor(t * rate * 0.2) * 0.21));
            patch = 0.15 + 0.85 * smoothstep(0.25, 0.85, patch);

            // 줄마다 바뀌는 타이밍을 다르게 해서 화면 전체가 한꺼번에 깜빡이지 않게
            float r = floor(s.y * rows);
            float tr = floor(t * rate + Hash12(float2(r, 11.0)) * 9.0);
            float hr = Hash12(float2(r, tr * 0.61 + 1.0));
            float nb = floor(2.0 + Hash12(float2(r, 7.0)) * 12.0);
            float off = Hash12(float2(r, 9.0)) * 3.0;
            float bx = floor(s.x * nb + off);
            float bv = Hash12(float2(bx + r * 17.0, tr + 31.0));
            float rn = Noise2(float2(s.x * A * 2.5 + Hash12(float2(r, 4.0)) * 50.0, r * 0.37));
            float v = pow(hr * 0.45 + bv * 0.3 + rn * 0.25, 2.6);
            float g = patch * (0.02 + 1.15 * v);

            // 가끔 굵고 밝은 띠
            float rb = floor(s.y * rows * 0.25);
            float trb = floor(t * rate * 0.5 + Hash12(float2(rb, 5.0)) * 7.0);
            float band = step(Hash12(float2(rb, trb + 2.0)), 0.12);
            g += band * 0.18 * (0.5 + 0.5 * Hash12(float2(floor(s.x * nb * 0.5 + off), rb + trb))) * patch;
            g += 0.025;

            // 가는 격자 (멀리서 보면 자글거리지 않게 흐려짐)
            float gyv = s.y * rows * 0.5;
            float gxv = s.x * A * rows * 0.25;
            float gridFade = saturate(1.0 - max(fwidth(gyv), fwidth(gxv)) * 4.0);
            float grid = max(step(frac(gxv), 0.06), step(frac(gyv), 0.12));
            g *= 1.0 - 0.18 * grid * gridFade;

            // 소용돌이 물결
            float cn = Fbm(float2(s.x * A * 2.2 + t * 0.05, s.y * 2.2 + 3.0));
            float contour = smoothstep(0.42, 0.5, abs(frac(cn * 16.0 + t * 0.3) - 0.5));
            g += 0.07 * contour * smoothstep(0.4, 0.7, Noise2(float2(s.x * A * 1.5 + 5.0, s.y * 2.0 + t * 0.1)));

            // 반짝이 점
            float G = rows * 1.2;
            float2 q = float2(s.x * A, s.y) * G;
            float2 cell = floor(q);
            float h = Hash12(cell + float2(tq * 1.7, tq * 0.3));
            float dotv = step(h, 0.04 * _Sparkle) * smoothstep(0.32, 0.1, length(frac(q) - 0.5));
            g = max(g, dotv * (0.6 + 0.4 * Hash12(cell)));

            return saturate(g);
        }

        // 무늬 값(눈으로 보는 밝기)을 리니어 색 공간 값으로 — 미리보기와 같은 어둡기로 보이게
        float ToLinear(float v)
        {
        #if defined(UNITY_COLORSPACE_GAMMA)
            return v;
        #else
            return pow(max(v, 0.0), 2.2);
        #endif
        }

        Varyings Vert(Attributes v)
        {
            Varyings o;
            VertexPositionInputs vp = GetVertexPositionInputs(v.positionOS);
            o.positionCS = vp.positionCS;
            o.uv = v.uv;
            o.fogFactor = ComputeFogFactor(vp.positionCS.z);
            return o;
        }

        half4 Frag(Varyings i) : SV_Target
        {
            float t = fmod(_Time.y, 1000.0);
            float3 uv1 = float3(i.uv, 1.0);
            float2 s = float2(dot(uv1, _ScreenMapX.xyz), dot(uv1, _ScreenMapY.xyz)); // 0~1 화면 좌표 (왼쪽 아래 = 0)
            float A = max(_ScreenMapX.w, 0.01);                                     // 가로/세로 비율
            float rate = _GlitchRate;
            float tq = floor(t * rate);

            // 크게 지직이는 순간 (빈도만큼 가끔)
            float tb = floor(t * rate * 0.3);
            float burst = step(Hash12(float2(tb, 7.7)), _GlitchFrequency);

            float3 col;
            if (_WarningOn > 0.5)
            {
                float amt = _GlitchIntensity * lerp(0.12, 1.0, burst);
                float X = s.x * A;
                float Y = s.y;

                // 줄 단위로 가로로 밀리는 찢김
                float rd = floor(Y * 14.0 + Hash12(float2(tq, 3.3)) * 3.0);
                float act = step(Hash12(float2(rd + 3.0, tq)), saturate(amt * 0.9));
                float Xd = X + (Hash12(float2(rd, tq + 1.0)) - 0.5) * 0.25 * amt * act;

                col = _BgColor.rgb;

                // 위아래 노란·검정 줄무늬 (한쪽으로 계속 흐름)
                float inBand = saturate(step(Y, _BandHeight) + step(1.0 - _BandHeight, Y));
                float dir = _StripeDir > 0.5 ? -1.0 : 1.0;
                float dirSign = (Y < 0.5 && _StripeOpposite > 0.5) ? -dir : dir;
                float pr = (Xd + Y * _StripeSlant) / max(_StripeSize, 0.001) - t * _StripeSpeed * dirSign;
                float fw = max(fwidth(pr), 1e-4);
                float ph = frac(pr);
                float stripe = smoothstep(_StripeBalance + fw, _StripeBalance - fw, ph) * smoothstep(0.0, fw, ph);
                float3 sc = lerp(_StripeColorB.rgb, _StripeColorA.rgb, stripe);
                float edge = min(abs(Y - _BandHeight), abs(Y - (1.0 - _BandHeight)));
                sc = lerp(sc, _StripeColorB.rgb, step(edge, 0.012));
                col = lerp(col, sc, inBand);

                // WARNING 글자 (둥실둥실)
                float texAspect = _TextTex_TexelSize.z / max(_TextTex_TexelSize.w, 1.0);
                float tw = _TextSize * A;
                float th = tw / max(texAspect, 0.01);
                float cy = 0.5 + sin(t * _TextFloatSpeed) * _TextFloat;
                float2 tuv = float2((Xd - 0.5 * A) / tw + 0.5, (Y - cy) / th + 0.5);
                float inside = step(0.0, tuv.x) * step(tuv.x, 1.0) * step(0.0, tuv.y) * step(tuv.y, 1.0);
                float d = SAMPLE_TEXTURE2D(_TextTex, sampler_TextTex, saturate(tuv)).r * inside;
                float aa = max(fwidth(d), 1e-4) * 0.75;
                float ta = smoothstep(0.5 - aa, 0.5 + aa, d);
                float glow = smoothstep(0.25, 0.5, d) * _TextGlow;
                float flick = 1.0 - burst * 0.5 * step(0.5, Hash12(float2(tq, 9.1)));
                col = lerp(col, _TextColor.rgb, ta * flick) + _TextColor.rgb * glow * 0.5 * flick * (1.0 - ta);

                // 글리치 덮개: 가로줄 노이즈가 띠 단위로 지나감
                float g = GlitchField(s, A, t);
                float rm = floor(Y * 40.0 + Hash12(float2(tq, 5.5)) * 5.0);
                float m2 = step(Hash12(float2(rm, tq + 2.0)), saturate(amt * 0.8));
                float3 over = lerp(_GlitchColorB.rgb, _GlitchColorA.rgb, ToLinear(g));
                float k = saturate(m2 * (0.35 + 0.65 * g) * amt * 1.4 + g * 0.12 * _GlitchIntensity);
                col = lerp(col, over, k);
            }
            else
            {
                // 화면 전체가 글리치
                float amt = _GlitchIntensity * lerp(0.3, 1.0, burst);
                float rd = floor(s.y * 14.0 + Hash12(float2(tq, 3.3)) * 3.0);
                float act = step(Hash12(float2(rd + 3.0, tq)), saturate(amt * 0.7));
                float2 ss = s;
                ss.x += (Hash12(float2(rd, tq + 1.0)) - 0.5) * 0.3 * amt * act;
                float g = GlitchField(ss, A, t);
                g = saturate(g * lerp(0.6, 1.6, _GlitchIntensity) + burst * 0.08 * act);
                col = lerp(_GlitchColorB.rgb, _GlitchColorA.rgb, ToLinear(g));
            }

            // 주사선 (전광판 느낌, 멀리서는 흐려짐)
            float sv = s.y * _ScanlineCount;
            float scanFade = saturate(1.0 - fwidth(sv) * 1.5);
            float sl = 0.5 + 0.5 * sin(sv * 6.2831853);
            col *= 1.0 - _Scanline * 0.5 * (1.0 - sl) * scanFade;

            col *= _Brightness;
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
            Name "BillboardForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            ENDHLSL
        }

        // 2D 렌더러 카메라에서도 보이도록 같은 내용을 한 번 더
        Pass
        {
            Name "Billboard2D"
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
