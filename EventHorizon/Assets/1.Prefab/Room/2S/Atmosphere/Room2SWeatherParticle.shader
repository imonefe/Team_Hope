// Room2S 날씨(비 · 물방울 · 물결 · 먼지 · 화면 틴트/번개)용 가벼운 셰이더 — 빛을 받지 않고(Unlit) 파티클/메시의 정점 색을 그대로 씀.
// 값은 Room2SWeather 가 매 프레임 넣어 준다. (재질은 코드가 자동으로 만듦 — 직접 만들 필요 없음)
//  _Mode 0 = 부드러운 점 (먼지 · 안개 알갱이 · 물보라: 늘어난 점)
//  _Mode 1 = 납작한 물결 고리 (바닥에 떨어진 빗방울이 만드는 파문)
//            [2026-11-29] 시간(나이)에 따라 퍼져 나가는 가는 고리 3겹 + 닿는 순간의 작은 반짝임. 파티클 Custom Vertex Streams 의
//            Age Percent(TEXCOORD0.z) · Stable Random X(TEXCOORD0.w) 를 읽음 — 입자 크기 = 고리가 끝까지 퍼졌을 때의 지름
//  _Mode 2 = 꽉 찬 면 (화면 틴트 · 번개 · 젖은 타일 하이라이트 — 정점 색 알파로 그라데이션)
//  _Mode 3 = [2026-11-29] 빗줄기 · 튀는 물방울 · 뚝뚝: 한쪽이 가늘어지는 물줄기 (머리는 굵고 또렷, 꼬리는 가늘게 사라짐 + 가운데 밝은 심).
//            Stretch 빌보드의 UV(가로 = 폭, 세로 = 길이)를 씀. _Flip 1 이면 머리/꼬리 방향이 반대. _Power 가 클수록 가늘고 또렷
//  _Mode 4 = [2026-11-29] 젖은 타일 윗면 반사 띠 (Mode 2 + 일렁임 · 반짝임). 메시 좌표 = 월드 좌표를 읽어 월드에 붙은 일렁임. _Glint 0 이면 Mode 2 와 같음
//  _Mode 5 = [2026-11-29] 젖은 바닥의 작은 반짝임 점 (가로로 납작한 점 + 가로 번쩍임선) — [2026-12-01] 지금은 안 씀 (젖은 바닥 반짝임 옵션 제거)
//  _Mode 6 = [2026-12-01] 타일 젖은 얼룩 (메시 좌표 = 월드 좌표). _Wet(0~1) 이 오르면 점점이 젖다가 번져서 이어지고, 옆면으로 물 자국이 흘러내림.
//            정점 알파 = 비를 맞는 정도, UV.y = 0 띠 아래 끝 → 1 윗변, _Color = 젖은 색(A = 진하기)
//  _Mode 7 = [2026-12-01] 얕은 물웅덩이 (메시 좌표 = 월드 좌표). 가장자리가 울퉁불퉁한 납작한 물막 + 먼 쪽 수면선 반사 + 잔물결.
//            정점 색 R = 모양 난수, G = 웅덩이 순서(rank). _Fill(0~1) = 방 전체 수위, _Wet = 하늘 반사 밝기, _Color = 물 색(A = 진하기)
Shader "EventHorizon/Room2S/WeatherParticle"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Mode ("Shape (0 dot / 1 ring / 2 flat / 3 rain streak / 4 shimmer flat / 5 glint / 6 soak / 7 puddle)", Float) = 0
        _Power ("Edge Power", Range(0.3, 8)) = 2
        _Squash ("Ring/Glint Squash (y)", Range(1, 8)) = 3
        _Flip ("Streak Flip (1 = head/tail reversed)", Float) = 0
        _Glint ("Shimmer Amount (Mode 4)", Range(0, 1)) = 0
        _Wet ("Wet level (Mode 6) / Sky reflection (Mode 7)", Range(0, 2)) = 0
        _Fill ("Puddle level (Mode 7)", Range(0, 1)) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 5
        [HideInInspector] _DstBlend ("Dst", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Weather"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Mode;
                float _Power;
                float _Squash;
                float _Flip;
                float _Glint;
                float _Wet;
                float _Fill;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;      // [2026-11-29] xy = uv, z = 입자 나이(0~1), w = 입자별 고정 난수 (물결 모드만 씀. 다른 모드는 xy 만)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 posOS : TEXCOORD1;   // [2026-11-29] 젖은 윗면 반사 띠(메시 좌표 = 월드 좌표)의 일렁임용
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                o.posOS = v.positionOS.xyz;
                return o;
            }

            // [2026-11-29] 가는 고리 하나: 가운데 r0, 폭 w 의 부드러운 고리 (가우시안)
            float ringAt(float r, float r0, float w)
            {
                float d = (r - r0) / max(w, 0.001);
                return exp(-d * d);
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

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv.xy - 0.5;
                float a = 1.0;
                half3 tintAdd = half3(0, 0, 0);
                float shade = 1.0;                  // [2026-12-01] 물결(Mode 1): 1 = 밝은 마루, 0 = 어두운 골
                half3 outRgb = half3(0, 0, 0);      // [2026-12-01] Mode 6 · 7 은 색을 직접 계산
                if (_Mode < 0.5)
                {
                    float d = saturate(1.0 - length(p) * 2.0);
                    a = pow(d, _Power);
                }
                else if (_Mode < 1.5)
                {
                    // [2026-11-29] 실제 빗방울 파문처럼: 닿은 자리에서 가는 고리가 바깥으로 퍼지고(처음엔 빠르고 점점 느리게),
                    //   안쪽으로 약해지는 뒤따르는 고리가 이어지며, 퍼질수록 흐려진다. 위에서 본 바닥을 옆에서 본 모양이라 납작한 타원.
                    // [2026-12-01] 더 물처럼: 밝은 마루 바로 안쪽에 어두운 골이 짝을 이룸(빛이 꺾여 보이는 느낌), 고리 수(2겹/3겹) · 폭 · 퍼지는 빠르기가
                    //   물결마다 제각각, 고리가 군데군데 옅어짐
                    float age = saturate(i.uv.z);
                    float rnd = frac(i.uv.w * 13.37 + 0.21);                       // 입자별 0~1 (고리 폭 · 일그러짐 · 세기 변화)
                    float rnd2 = frac(i.uv.w * 47.13 + 0.63);                      // 입자별 0~1 (고리 수 · 빠르기)
                    float2 q = p * 2.0;                                              // -1 ~ 1
                    float up = q.y;                                                  // 위쪽(먼 쪽) 호 구분용 (납작하게 만들기 전 값)
                    q.y *= _Squash;
                    float ang = atan2(q.y, q.x);
                    float r = length(q);
                    r *= 1.0 + 0.045 * sin(ang * 3.0 + rnd * 6.2831) + 0.025 * sin(ang * 5.0 + rnd * 17.0);   // 완벽한 원이 아니게 살짝 일그러뜨림

                    float e = 1.0 - pow(1.0 - age, lerp(2.0, 2.8, rnd2));           // 퍼지는 거리 (빠르게 시작해서 느려짐)
                    float w = lerp(0.034, 0.080, e) * lerp(0.8, 1.3, rnd);          // 고리 폭: 퍼질수록 조금 넓고 흐려짐
                    float r1 = lerp(0.05, 0.96, e);
                    float e2 = 1.0 - pow(1.0 - saturate(age * 1.22 - 0.10), 2.3);
                    float e3 = 1.0 - pow(1.0 - saturate(age * 1.45 - 0.22), 2.3);
                    float r2 = lerp(0.03, lerp(0.62, 0.76, rnd2), e2);
                    float r3 = lerp(0.02, 0.44, e3);
                    float a2 = 0.55 * smoothstep(0.06, 0.22, age);
                    float a3 = 0.32 * smoothstep(0.14, 0.34, age) * step(0.35, rnd2);   // 세 번째 고리는 있을 때도 없을 때도

                    float crest = ringAt(r, r1, w) + ringAt(r, r2, w * 0.9) * a2 + ringAt(r, r3, w * 0.8) * a3;
                    float trough = ringAt(r, r1 - w * 1.7, w * 1.15) + ringAt(r, r2 - w * 1.5, w) * a2 + ringAt(r, r3 - w * 1.3, w * 0.9) * a3;

                    float fade = pow(1.0 - age, 1.5) * smoothstep(0.0, 0.05, age);   // 닿자마자 빠르게 나타나고 서서히 사라짐
                    // 닿는 순간의 작은 반짝임(물방울이 부딪히는 점)
                    float core = exp(-(r * r) / 0.0121) * (1.0 - smoothstep(0.0, 0.16, age)) * 1.1;
                    // 가까운 쪽(아래) 호가 조금 더 또렷하고 먼 쪽(위) 호는 옅음
                    float nearK = lerp(1.0, 0.62, saturate(up * 1.6 + 0.2));
                    float arc = 0.80 + 0.20 * sin(ang * 2.0 + rnd2 * 40.0);
                    float varyAmp = lerp(0.75, 1.0, rnd);
                    float aC = saturate((crest * fade * nearK * arc + core) * varyAmp);
                    aC = pow(aC, 1.0 / max(_Power, 0.3) + 0.2);                        // _Power 가 클수록 고리가 또렷
                    float aT = saturate(trough * fade * arc * varyAmp * 0.5) * smoothstep(0.02, 0.10, r) * (1.0 - aC);
                    a = saturate(aC + aT);
                    shade = aC / max(aC + aT, 0.0001);                                // 1 = 밝은 마루, 0 = 어두운 골
                    tintAdd = half3(0.10, 0.10, 0.10) * (half)core;                    // 반짝임은 조금 더 하얗게
                }
                else if (_Mode < 2.5)
                {
                    a = 1.0;   // 꽉 찬 면 (정점 색 알파가 그대로 그라데이션)
                }
                else if (_Mode < 3.5)
                {
                    // [2026-11-29] 물줄기: 꼬리(v=0)는 가늘고 옅게 사라지고, 머리(v=1)는 굵고 또렷하며 끝이 둥글다. 가운데에 밝은 심.
                    float x = abs(p.x) * 2.0;                                          // 0 중심 → 1 가장자리
                    float v = _Flip > 0.5 ? 1.0 - i.uv.y : i.uv.y;                      // 0 꼬리 → 1 머리
                    float wTail = lerp(0.20, 1.0, smoothstep(0.0, 0.8, v));
                    float head = saturate((v - 0.84) / 0.16);
                    float wid = wTail * sqrt(max(1.0 - head * head, 0.0));
                    float core = saturate(1.0 - x / max(wid, 0.05));
                    float prof = pow(core, max(_Power, 0.3));
                    float lenFade = smoothstep(0.0, 0.5, v);
                    a = prof * lenFade;
                    tintAdd = half3(0.10, 0.10, 0.10) * (half)(pow(core, 3.0) * lenFade);   // 가운데 심은 조금 더 하얗게
                }
                else if (_Mode < 4.5)
                {
                    // [2026-11-29] 젖은 윗면 반사 띠: 정점 색(알파 그라데이션) × 월드에 붙은 느린 일렁임 + 가끔 번뜩이는 작은 반짝임
                    float t = _Time.y;
                    float s1 = vnoise(float2(i.posOS.x * 1.3 - t * 0.35, i.posOS.y * 6.0 + t * 0.2));
                    float s2 = vnoise(float2(i.posOS.x * 4.1 + t * 0.9, i.posOS.y * 9.0 - t * 0.5));
                    float sh = lerp(0.55, 1.0, s1);
                    float sp = smoothstep(0.70, 0.95, s2 * 0.55 + s1 * 0.55);
                    a = lerp(1.0, sh + sp * 1.7, _Glint);
                }
                else if (_Mode < 5.5)
                {
                    // [2026-11-29] 반짝임 점: 가로로 납작한 점 + 가로 번쩍임선
                    float2 q = float2(p.x * 2.0, p.y * 2.0 * _Squash);
                    float d = saturate(1.0 - length(q));
                    float fl = exp(-abs(p.y) * 46.0) * saturate(1.0 - abs(p.x) * 2.0);
                    a = saturate(pow(d, max(_Power, 0.3)) + fl * 0.8);
                }
                else if (_Mode < 6.5)
                {
                    // [2026-12-01] 타일 젖은 얼룩: 무늬 문턱값이 젖음(_Wet)에 따라 내려가서, 처음엔 점점이 젖고 → 얼룩이 커져 이어지고 → 전체가 젖음.
                    //   윗변이 먼저 젖고, 자리마다 물이 흘러내린 깊이(reach)가 달라 옆면에 물 자국이 생김
                    float2 wp = i.posOS.xy;
                    float dn = 1.0 - i.uv.y;                                          // 0 윗변 → 1 띠 아래 끝
                    float n = vnoise(wp * float2(1.7, 2.6)) * 0.62 + vnoise(wp * float2(6.3, 8.1) + 17.0) * 0.38;
                    float th = 1.02 - _Wet * 1.2;
                    float spot = smoothstep(th, th + 0.22, n + (1.0 - dn) * 0.18);
                    float reach = lerp(0.30, 1.0, vnoise(float2(wp.x * 4.6, 3.1))) * lerp(0.55, 1.0, saturate(_Wet));
                    float soakDown = 1.0 - smoothstep(reach * 0.3, reach, dn);
                    a = spot * soakDown * i.color.a * _Color.a * smoothstep(0.0, 0.08, _Wet);
                    outRgb = _Color.rgb;
                }
                else
                {
                    // [2026-12-01] 얕은 물웅덩이: 옆에서 본 윗면 위의 납작한 물막. 수위(_Fill)가 오르면 가운데부터 넓어지며 차오름
                    float2 wp = i.posOS.xy;
                    float seed = i.color.r;
                    float t = _Time.y;
                    float fill = saturate((_Fill * 1.3 - i.color.g * 0.85) / 0.45);     // Room2SWeatherSurfaces.PuddleFill 과 같은 식
                    float2 q = i.uv.xy * 2.0 - 1.0;                                      // -1 ~ 1
                    float rx = min(abs(q.x) / lerp(0.3, 1.0, fill), 1.0);
                    float lens = sqrt(saturate(1.0 - pow(rx, 5.0)));                     // 가운데는 고르게 두껍고 양 끝에서 둥글게 얇아지는 모양
                    float side = step(0.0, q.y) * 4.0;                                   // 위 · 아래 가장자리가 서로 다르게 울퉁불퉁
                    float edge = lens * (0.70 + 0.30 * vnoise(float2(wp.x * 2.7 + seed * 53.0, seed * 9.0 + side)));
                    float mask = (1.0 - smoothstep(edge - 0.32, edge, abs(q.y))) * step(0.001, edge);
                    float sh = vnoise(float2(wp.x * 2.2 - t * 0.22, t * 0.3 + seed * 9.0));
                    float wave = 0.5 + 0.5 * sin(wp.x * 13.0 + t * 2.4 + sh * 6.0);       // 수면선 위를 지나가는 잔물결
                    float upK = saturate(q.y / max(edge, 0.05) * 0.5 + 0.5);              // 0 가까운 쪽(아래) → 1 먼 쪽(위)
                    float refl = smoothstep(0.25, 1.0, upK) * lerp(0.6, 1.0, sh);         // 먼 쪽일수록 하늘이 비침
                    float u1 = (q.y - edge * 0.72) / 0.16;
                    float rim = exp(-u1 * u1) * lerp(0.45, 1.0, wave);                    // 먼 쪽 가장자리의 밝은 수면선
                    float u2 = (q.y + edge * 0.8) / 0.2;
                    float nearDark = exp(-u2 * u2);                                       // 가까운 쪽 가장자리는 살짝 어둡게 (물 두께)
                    half3 sky = half3(0.56, 0.66, 0.78) * (half)_Wet;
                    outRgb = _Color.rgb * (half)(1.0 - nearDark * 0.35) + sky * (half)(refl * 0.22 + rim * 0.42);
                    a = saturate(mask * smoothstep(0.0, 0.3, fill) * _Color.a * (0.78 + refl * 0.14 + rim * 0.3));
                }
                half4 c = i.color * _Color;
                c.rgb += tintAdd;
                c.a *= (half)a;
                if (_Mode > 0.5 && _Mode < 1.5) c.rgb = lerp(half3(0.05, 0.07, 0.10), c.rgb, (half)shade);   // [2026-12-01] 물결의 어두운 골
                if (_Mode > 5.5) c = half4(outRgb, (half)a);                                                // [2026-12-01] 젖은 얼룩 · 웅덩이
                return c;
            }
            ENDHLSL
        }
    }
}
