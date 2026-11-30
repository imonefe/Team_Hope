// [2026-11-30] 화살비 경고 박스 전용 — SG_WarningZone(경고 박스 셰이더 그래프)과 같은 그림을 손으로 옮긴 것 + 두 가지 차이
//   ① 위쪽 WARNING 글자 띠 없음 (아래 띠 · 양옆 사선 줄무늬 · 글리치 · 깜빡임은 그대로)
//   ② [2026-12-01] 바닥에서만 빛남: 알파 × saturate(1 − (바닥에서 높이 ÷ _FadeHeight) × _TopFade) ^ _TopFadePower
//      박스 전체 높이가 아니라 바닥에서 _FadeHeight(월드 단위)까지만 보이고 그 위는 완전히 투명 (방이 높아도 같음)
//   ④ [2026-12-01] (궁수 횡 일격용) _TopBand 1 = 위 글자 띠도 그림 (원래 경고 박스처럼), _SideFade 1 = 한쪽 끝(_SideFadeDir: 1 오른쪽 · -1 왼쪽)을 투명하게
//      끝에서 _SideFadeClear 칸은 완전히 투명, 그다음 _SideFadeWidth 칸 동안 서서히 보임 — 보스가 서 있는 쪽 (스크립트가 방향을 넘김)
//   ③ [2026-12-01] 구역 경계선: 아래 띠 윗변 가로선 + 양옆 줄무늬 구역 안쪽 세로선 (_LineWidth, 0 이면 없음)
// 속성 이름은 원본 그래프와 같아서 WarningZone.cs 가 넘기는 _BoxSize · _Opacity · _GlitchStrength 를 그대로 받음
Shader "EventHorizon/WarningZoneFade"
{
    Properties
    {
        _FillColor ("채움 색", Color) = (1, 0.08, 0.05, 0.17)
        _BandColor ("띠 색", Color) = (0.55, 0.02, 0.02, 0.27)
        [HDR] _TextColor ("글자 · 줄무늬 색", Color) = (2.2, 0.35, 0.25, 0.65)
        _TextTex ("글자 그림", 2D) = "white" {}
        _StripeTex ("사선 줄무늬 그림", 2D) = "white" {}
        _GlitchTex ("글리치 노이즈", 2D) = "gray" {}
        _BoxSize ("박스 크기 (스크립트가 넘김)", Vector) = (6, 3, 0, 0)
        _BandSize ("띠 크기 (글자 한 장 가로, 띠 높이)", Vector) = (2.8, 0.35, 0, 0)
        _SideWidth ("양옆 줄무늬 폭", Float) = 0.18
        _StripeSize ("줄무늬 한 장 크기", Vector) = (0.5, 0.5, 0, 0)
        _StripeScroll ("줄무늬 흐름", Vector) = (0, 0.8, 0, 0)
        _TextScroll ("글자 흐름", Vector) = (0.35, 0, 0, 0)
        _GlitchTiling ("글리치 타일링", Vector) = (0, 2, 0, 0)
        _GlitchSpeed ("글리치 속도", Vector) = (0.25, 0, 0, 0)
        _GlitchStrength ("글리치 세기", Vector) = (0.03, 0, 0, 0)
        _Opacity ("투명도 (스크립트가 넘김)", Range(0, 1)) = 1
        _TopFade ("위로 갈수록 투명 (0 = 없음, 1 = 맨 위 완전 투명)", Range(0, 1)) = 1
        _TopFadePower ("투명해지는 곡선 (1 = 고르게, 클수록 아래만 진함)", Range(0.3, 4)) = 1.6
        _FadeHeight ("빛나는 높이 (바닥에서, 월드 단위) — 이 위는 완전히 투명", Float) = 3
        _LineWidth ("경계선 굵기 (월드 단위, 0 = 없음)", Float) = 0.04
        [ToggleUI] _TopBand ("위 글자 띠도 그림", Float) = 0
        [ToggleUI] _SideFade ("한쪽 끝 투명", Float) = 0
        _SideFadeDir ("투명한 끝 (1 = 오른쪽, -1 = 왼쪽, 스크립트가 넘김)", Float) = 1
        _SideFadeClear ("끝에서 완전히 투명한 폭 (월드 단위)", Float) = 1
        _SideFadeWidth ("그다음 서서히 보이는 폭 (월드 단위)", Float) = 3
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            // LightMode 없음(SRPDefaultUnlit) → 2D 렌더러에서도 그려짐 (AdditiveFlow 와 같은 방식)
            Name "WarningZoneFade"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TextTex);   SAMPLER(sampler_TextTex);
            TEXTURE2D(_StripeTex); SAMPLER(sampler_StripeTex);
            TEXTURE2D(_GlitchTex); SAMPLER(sampler_GlitchTex);

            CBUFFER_START(UnityPerMaterial)
                half4  _FillColor;
                half4  _BandColor;
                half4  _TextColor;
                float4 _TextTex_ST;
                float4 _StripeTex_ST;
                float4 _GlitchTex_ST;
                float4 _BoxSize;
                float4 _BandSize;
                float  _SideWidth;
                float4 _StripeSize;
                float4 _StripeScroll;
                float4 _TextScroll;
                float4 _GlitchTiling;
                float4 _GlitchSpeed;
                float4 _GlitchStrength;
                half   _Opacity;
                half   _TopFade;
                half   _TopFadePower;
                float  _FadeHeight;
                float  _LineWidth;
                half   _TopBand;
                half   _SideFade;
                float  _SideFadeDir;
                float  _SideFadeClear;
                float  _SideFadeWidth;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V2F vert (Attributes v)
            {
                V2F o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag (V2F i) : SV_Target
            {
                float2 uv = i.uv;
                float2 box = max(_BoxSize.xy, 0.001);
                float2 p = uv * box;                                   // 박스 안 위치 (월드 단위)
                float t = _Time.y;

                // 띠: 아래 띠 + (_TopBand 켜면) 위 띠
                half bot = step(p.y, _BandSize.y);
                half top = step(box.y - _BandSize.y, p.y) * step(0.5h, _TopBand);
                half band = saturate(bot + top);
                // 양옆 줄무늬 구역 (띠 구역 제외)
                half side = saturate(step(p.x, _SideWidth) + step(box.x - _SideWidth, p.x));
                half sideOnly = side * (1.0h - band);
                half region = saturate(band + sideOnly);
                half4 col = lerp(_FillColor, _BandColor, region);

                // 글리치: 노이즈 (r − 0.5) × 세기 만큼 무늬를 밀어 냄
                half g = (SAMPLE_TEXTURE2D(_GlitchTex, sampler_GlitchTex, uv * _GlitchTiling.xy + t * _GlitchSpeed.xy).r - 0.5h) * _GlitchStrength.x;

                // 아래 띠 글자 (흐름 + 글리치)
                float2 uvT = uv * (box / max(_BandSize.xy, 0.001)) + (t * _TextScroll.xy + g);
                half txt = SAMPLE_TEXTURE2D(_TextTex, sampler_TextTex, uvT).a * bot;
                // 위 띠 글자 (원래 그래프처럼 반대로 흐름)
                float2 uvT2 = (uv - float2(0, 1)) * (box / max(_BandSize.xy, 0.001)) + (-t * _TextScroll.xy + g) + float2(0, 1);
                txt += SAMPLE_TEXTURE2D(_TextTex, sampler_TextTex, uvT2).a * top;
                // 양옆 사선 줄무늬
                float2 uvS = uv * (box / max(_StripeSize.xy, 0.001)) + (t * _StripeScroll.xy + g);
                half str = SAMPLE_TEXTURE2D(_StripeTex, sampler_StripeTex, uvS).a * sideOnly;

                // [2026-12-01] 경계선: 아래 띠 윗변 · 양옆 구역 안쪽 (띠 위쪽에서만)
                float hw = _LineWidth * 0.5;
                half lineB = saturate(step(abs(p.y - _BandSize.y), hw) + step(abs(p.y - (box.y - _BandSize.y)), hw) * step(0.5h, _TopBand));
                half lineS = saturate(step(abs(p.x - _SideWidth), hw) + step(abs(p.x - (box.x - _SideWidth)), hw)) * step(_BandSize.y, p.y) * (1.0h - top);
                half edge = saturate(lineB + lineS) * step(0.0001, _LineWidth);

                col = lerp(col, _TextColor, saturate(txt + str + edge));

                half fade = pow(saturate(1.0h - (p.y / max(_FadeHeight, 0.01)) * _TopFade), max(_TopFadePower, 0.01h));   // [2026-12-01] 바닥에서 _FadeHeight 까지만
                // [2026-12-01] 한쪽 끝 투명 (보스가 서 있는 쪽)
                float distEnd = _SideFadeDir >= 0 ? (box.x - p.x) : p.x;
                half sideFade = lerp(1.0h, saturate((distEnd - _SideFadeClear) / max(_SideFadeWidth, 0.01)), step(0.5h, _SideFade));
                col.a *= _Opacity * fade * sideFade;                   // 위로 갈수록 · 끝 쪽 투명
                return col;
            }
            ENDHLSL
        }
    }
}
