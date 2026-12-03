// [2026-12-01 신규] 최종 보스방 황금 고리 덧씌움 배경 연출 — "일식 + 홀로그램 HUD + 천문 도형" (텍스처 없이 전부 계산)
//  FBRingCrown.cs 가 황금 고리 바로 앞에 사각형 하나를 그림. 사각형 한 변 = 고리 반지름 × 2 × _Extent
//  셰이더 안 좌표 p : 고리 반지름 = 1 (가운데 0, 고리 위 = 1)
//  레이어 (아래 → 위)
//   ① 가운데 어두운 원 (일식) — 알파로 뒤를 어둡게 덮음
//   ② 코로나 — 각도 방향 노이즈로 고리 바깥에 가시처럼 뻗는 빛 + 가는 결, 천천히 이글거림
//   ③ 바깥 옅은 원 — 뿌연 고리 하나
//   ④ 빛줄기 — [2026-12-01 다시] 가운데 별에서 뻗어 나가는 부드러운 빛살 _RayCount 개 (최대 12), 바깥으로 갈수록 넓어지며 흐려짐
//   ⑤ HUD 고리 (홀로그램) — 반지름별 띠 5개가 각자 다른 속도 · 방향으로 돎 + 깜빡임
//   ⑥ 천문 도형 — 십자선, 실선 · 점선 원, 축 위 점, 가운데 별 광채, 아래쪽 초승달 테두리
//  출력: 색은 더하기, 알파는 어두운 원만 (Blend One OneMinusSrcAlpha → 결과 = 색 + 뒤 × (1 − 알파))
//  각 레이어 밝기 0 = 끔
Shader "EventHorizon/FBRingCrown"
{
    Properties
    {
        _Extent ("사각형 반 변 / 고리 반지름 (스크립트와 같게)", Float) = 3.2
        _Brightness ("전체 밝기", Float) = 1
        _TimeScale ("전체 움직임 속도", Float) = 1
        _CrownTime ("시간 (스크립트가 넣음)", Float) = 0

        [Header(Eclipse disc)]
        _DiscAlpha ("가운데 어두운 원 진하기 (0 = 끔)", Range(0, 1)) = 0.85
        _DiscRadius ("어두운 원 반지름", Range(0.5, 1.2)) = 0.94
        _DiscSoft ("어두운 원 가장자리 부드러움", Range(0.001, 0.2)) = 0.04

        [Header(Corona)]
        [HDR] _CoronaColor ("코로나 색 (HDR)", Color) = (2.6, 1.7, 0.55, 1)
        _CoronaBright ("코로나 밝기 (0 = 끔)", Float) = 1.4
        _CoronaStart ("코로나 시작 반지름", Float) = 1.0
        _CoronaLen ("가시 최대 길이", Float) = 0.32
        _CoronaSpiky ("가시 날카로움 (클수록 듬성듬성 길게)", Range(1, 6)) = 2.6
        _CoronaFreq ("가시 촘촘함", Float) = 9
        _CoronaFiber ("가는 결 세기", Range(0, 1)) = 0.8
        _CoronaSpeed ("이글거림 속도", Float) = 0.04

        [Header(Halo ring)]
        [HDR] _HaloColor ("바깥 옅은 원 색 (HDR)", Color) = (0.32, 0.21, 0.07, 1)
        _HaloRadius ("바깥 옅은 원 반지름", Float) = 1.75
        _HaloWidth ("바깥 옅은 원 폭", Float) = 0.07

        [Header(Light rays)]
        [HDR] _RayColor ("빛줄기 색 (HDR)", Color) = (2.4, 1.9, 1.1, 1)
        _RayCount ("빛줄기 개수 (0~12)", Range(0, 12)) = 8
        _RayLength ("빛줄기 길이 (고리 반지름 배, 가운데부터)", Float) = 2.4
        _RayWidth ("빛줄기 퍼짐 (바깥으로 갈수록 넓어지는 정도)", Float) = 0.035
        _RaySeed ("빛줄기 배치 씨앗 (바꾸면 각도가 바뀜)", Float) = 3
        _RayFlicker ("빛줄기 숨쉬기 (천천히 밝아졌다 어두워짐, 0 = 일정)", Range(0, 1)) = 0.3
        _RayDrift ("빛줄기 천천히 도는 속도 (도/초)", Float) = 0.4

        [Header(HUD hologram ring)]
        [HDR] _HudColor ("HUD 색 (HDR, 청록 홀로그램)", Color) = (1.4, 3.4, 3.2, 1)
        [HDR] _HudAccent ("HUD 굵은 블록 색 (HDR)", Color) = (3.0, 2.8, 2.0, 1)
        _HudBright ("HUD 밝기 (0 = 끔)", Float) = 1
        _HudSpeed ("HUD 회전 속도 배율", Float) = 1
        _HudFlicker ("홀로그램 밝기 출렁임 (0 = 일정)", Range(0, 1)) = 0
        _HudScan ("홀로그램 가로줄 세기", Range(0, 1)) = 0.15

        [Header(Astronomical)]
        [HDR] _AstroColor ("천문 도형 색 (HDR)", Color) = (1.3, 1.2, 1.0, 1)
        _AstroBright ("천문 도형 밝기 (0 = 끔)", Float) = 1
        [HDR] _StarColor ("가운데 별 색 (HDR)", Color) = (4, 3.6, 3, 1)
        _StarSize ("가운데 별 크기", Float) = 1
        [HDR] _CrescentColor ("초승달 테두리 색 (HDR)", Color) = (2.4, 1.8, 1.0, 1)
        _CrescentBright ("초승달 밝기 (0 = 끔)", Float) = 1
        _CrescentFlow ("초승달 연기 흐르는 속도", Float) = 0.12
        _CrescentWarp ("초승달 연기 일렁임 세기", Range(0, 3)) = 1.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "FBRingCrown"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float _Extent, _Brightness, _TimeScale, _CrownTime;
                float _DiscAlpha, _DiscRadius, _DiscSoft;
                half4 _CoronaColor; float _CoronaBright, _CoronaStart, _CoronaLen, _CoronaSpiky, _CoronaFreq, _CoronaFiber, _CoronaSpeed;
                half4 _HaloColor; float _HaloRadius, _HaloWidth;
                half4 _RayColor; float _RayCount, _RayLength, _RayWidth, _RaySeed, _RayFlicker, _RayDrift;
                half4 _HudColor, _HudAccent; float _HudBright, _HudSpeed, _HudFlicker, _HudScan;
                half4 _AstroColor; float _AstroBright; half4 _StarColor; float _StarSize; half4 _CrescentColor; float _CrescentBright, _CrescentFlow, _CrescentWarp;
            CBUFFER_END

            #define TAU 6.2831853

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            // ── 도우미 ──
            float Hash11 (float n) { return frac(sin(n * 127.1 + 311.7) * 43758.5453); }
            float Hash21 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float VNoise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }
            // [2026-12-01] 초승달 표면용 — 격자 무늬가 안 보이는 해시 + 5겹 노이즈 (겹마다 비틀어 줌)
            float Hash12 (float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
            float QNoise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);   // 5차 보간 (모서리 자국 없음)
                return lerp(lerp(Hash12(i), Hash12(i + float2(1, 0)), u.x), lerp(Hash12(i + float2(0, 1)), Hash12(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm5 (float2 p)
            {
                const float2x2 R = float2x2(0.8, -0.6, 0.6, 0.8);
                float v = 0, a = 0.5;
                [unroll] for (int o = 0; o < 5; o++) { v += a * QNoise(p); p = mul(R, p) * 2.03 + 11.7; a *= 0.5; }
                return v / 0.96875;
            }

            // 반지름 rr 의 가는 원 (AA, 픽셀보다 가늘어지면 밝기로 보정)
            float Circle (float r, float rr, float w, float px)
            {
                float ww = max(w, px * 0.6);
                return (1.0 - smoothstep(ww - px, ww + px, abs(r - rr))) * saturate(w / ww + 0.3);
            }
            // 직선 (거리 d) — 같은 방식
            float LineD (float d, float w, float px)
            {
                float ww = max(w, px * 0.6);
                return (1.0 - smoothstep(ww - px, ww + px, abs(d))) * saturate(w / ww + 0.3);
            }
            // 원을 n 칸으로 나눈 조각: a01 = 각도 0~1, rot = 회전(칸 단위), th = 켜질 확률 기준, gap = 칸 양끝 비움, pxA = 한 픽셀(각도 0~1 단위)
            float Seg (float a01, float n, float rot, float th, float gap, float seed, float pxA)
            {
                float x = a01 * n + rot;
                float id = floor(x); id = id - n * floor(id / n);   // 한 바퀴 돌아도 같은 칸 = 같은 값
                float f = frac(x);
                float pc = pxA * n;                                  // 한 픽셀 (칸 단위)
                float on = step(th, Hash11(id + seed * 17.0));
                float e = smoothstep(gap - pc, gap + pc, f) * (1.0 - smoothstep(1.0 - gap - pc, 1.0 - gap + pc, f));
                return on * e;
            }
            // 반지름 띠 [r0, r1] 마스크
            float Band (float r, float r0, float r1, float px)
            {
                return smoothstep(r0 - px, r0 + px, r) * (1.0 - smoothstep(r1 - px, r1 + px, r));
            }

            half4 frag (Varyings i) : SV_Target
            {
                // [2026-12-01] 셰이더 내장 시간(_Time) 대신 스크립트가 넣는 시간을 씀 — 플레이 중 씬 뷰는 프레임마다 다른 시계(에디터 시간 / 게임 시간)로 그려져서
                //              빛줄기 · HUD 가 두 상태를 오가며 깜빡였음. 이제 모든 화면이 같은 시간으로 그려짐
                float t = _CrownTime * _TimeScale;
                float2 p = (i.uv - 0.5) * 2.0 * _Extent;   // 고리 반지름 = 1
                float r = length(p);
                float px = max(fwidth(r), 1e-5);             // 한 픽셀 (고리 반지름 단위)
                float2 dir = r > 1e-5 ? p / r : float2(1, 0);
                float a01 = atan2(p.y, p.x) / TAU + 0.5;     // 0~1
                float pxA = px / max(r, 1e-3) / TAU;          // 한 픽셀 (각도 0~1 단위) — fwidth(각도)는 이음매에서 튀어서 직접 계산

                half3 col = 0;

                // ① 가운데 어두운 원
                float disc = _DiscAlpha * (1.0 - smoothstep(_DiscRadius - _DiscSoft, _DiscRadius, r));

                // ② 코로나 — 원 둘레 좌표(dir × 촘촘함)로 노이즈를 읽어 이음매 없음
                if (_CoronaBright > 0.0)
                {
                    float2 q = dir * _CoronaFreq;
                    float n1 = VNoise(q + float2(t * _CoronaSpeed, -t * _CoronaSpeed * 0.7));
                    float n2 = VNoise(q * 2.7 + float2(-t * _CoronaSpeed * 1.6, 3.1));
                    float n3 = VNoise(q * 6.3 + 7.7 + t * _CoronaSpeed * 2.0);
                    float spike = pow(saturate(n1 * 0.55 + n2 * 0.3 + n3 * 0.15), _CoronaSpiky) * 2.2;
                    float len = 0.03 + _CoronaLen * spike;                       // 이 각도의 가시 길이
                    float x = r - _CoronaStart;
                    float body = x > 0.0 ? exp(-x / max(len, 1e-3) * 2.2) * (0.6 + 0.4 * exp(-x * 30.0)) : exp(x * 40.0);   // 바깥으로 길게(고리 바로 옆은 더 밝게), 안쪽으로 짧게
                    // [2026-12-01] 가는 결이 화면 픽셀보다 촘촘해지면 반짝반짝 깜빡여 보임(앨리어싱) → 픽셀 크기에 따라 촘촘한 결을 빼 줌, 결은 시간에 따라 움직이지 않음
                    float cpp1 = TAU * 220.0 * pxA, cpp2 = TAU * 520.0 * pxA;          // 한 픽셀에 들어가는 결 개수
                    float k1 = 1.0 - smoothstep(0.2, 0.6, cpp1), k2 = 1.0 - smoothstep(0.2, 0.6, cpp2);
                    float fib = lerp(0.5, VNoise(dir * 220.0), k1) * 0.6 + lerp(0.5, VNoise(dir * 520.0), k2) * 0.4;
                    float fiber = lerp(1.0, 0.15 + 1.6 * pow(fib, 1.6), _CoronaFiber);   // 가는 결 (머리카락 같은 빛살)
                    col += _CoronaColor.rgb * body * fiber * _CoronaBright;
                }

                // ③ 바깥 옅은 원
                {
                    float g = (r - _HaloRadius) / max(_HaloWidth, 1e-3);
                    col += _HaloColor.rgb * (exp(-g * g) + 0.25 * exp(-g * g * 0.08));
                }

                // ④ 빛줄기 — [2026-12-01 다시 만듦] 가운데 별에서 시작해 바깥으로 뻗는 부드러운 빛살
                //   예전 것은 테두리가 딱 떨어지는 가는 선이라 화면 픽셀과 맞물려 지지직거렸음
                //   → 단면을 가우스(가운데 밝고 양옆으로 부드럽게)로만 그리고, 폭은 언제나 2픽셀 이상 → 계단 · 지지직 없음
                //   각도는 고르게 나눈 뒤 조금씩 흩뜨림, 바깥으로 갈수록 넓어지고 흐려짐
                int rayN = (int)_RayCount;
                [unroll] for (int k = 0; k < 12; k++)
                {
                    float use = k < rayN ? 1.0 : 0.0;
                    float s = _RaySeed * 13.1 + k * 7.31;
                    float dirSign = Hash11(s + 6.6) < 0.5 ? -1.0 : 1.0;
                    float th = (k + (Hash11(s) - 0.5) * 0.7) / max((float)rayN, 1.0) * TAU + _RaySeed
                             + t * _RayDrift * 0.01745 * dirSign;                              // 아주 천천히 돎
                    float2 d = float2(cos(th), sin(th));
                    float along = dot(p, d);                                                    // 가운데에서 이 줄기 방향으로 간 거리
                    float perp = dot(p, float2(-d.y, d.x));                                     // 줄기에서 옆으로 벗어난 거리
                    float L = _RayLength * (0.55 + 0.45 * Hash11(s + 2.9));
                    float w = _RayWidth * (0.6 + 0.8 * Hash11(s + 4.1)) * (0.08 + along);      // 바깥으로 갈수록 넓어짐
                    w = max(w, px * 2.0);                                                       // 최소 2픽셀 → 지지직 없음
                    float shape = exp(-(perp * perp) / (w * w));
                    float alongM = smoothstep(0.0, 0.06, along)                                 // 별 바로 앞에서 시작
                                 * (1.0 - smoothstep(L * 0.25, L, along))                       // 끝으로 갈수록 흐려짐
                                 * (0.35 + 0.65 * exp(-along / max(L * 0.35, 1e-3)));          // 가운데 쪽이 더 밝음
                    float fl = lerp(1.0, 0.6 + 0.4 * (0.5 + 0.5 * sin(t * (0.35 + 0.35 * Hash11(s + 5.3)) + s)), _RayFlicker);   // 천천히 숨쉬기
                    col += _RayColor.rgb * shape * alongM * fl * use;
                }

                // ⑤ HUD 고리 — 띠마다 회전 (칸 단위 회전 = 시간 × 속도)
                if (_HudBright > 0.0)
                {
                    float sp = t * _HudSpeed;
                    float hud = 0, acc = 0;
                    // 바깥 얇은 선 (몇 군데 끊김)
                    hud += Circle(r, 1.035, 0.007, px) * Seg(a01, 7, sp * 0.15, 0.15, 0.04, 1, pxA);
                    // 작은 네모 표식 (바깥, 드문드문)
                    acc += Band(r, 1.05, 1.068, px) * Seg(a01, 48, -sp * 0.6, 0.78, 0.3, 2, pxA);
                    // 눈금 (촘촘한 짧은 선, 구간별로 비어 있음)
                    hud += Band(r, 0.962, 0.995, px) * Seg(a01, 240, sp * 2.0, 0.0, 0.32, 3, pxA) * Seg(a01, 9, sp * 0.08, 0.2, 0.02, 4, pxA) * 0.8;
                    // 굵은 블록 호 (반대 방향)
                    acc += Band(r, 0.915, 0.952, px) * Seg(a01, 14, -sp * 0.22, 0.45, 0.06, 5, pxA);
                    // 안쪽 얇은 호
                    hud += Circle(r, 0.91, 0.003, px) * Seg(a01, 5, sp * 0.1, 0.3, 0.05, 6, pxA);
                    // 아주 바깥 점선
                    hud += Circle(r, 1.09, 0.0025, px) * Seg(a01, 160, -sp * 0.5, 0.0, 0.45, 7, pxA) * 0.6;

                    // [2026-12-01] 빠른 깜빡임 · 순간 번쩍임 제거 → 천천히 출렁임만, 가로줄도 천천히
                    float flick = lerp(1.0, 0.8 + 0.2 * sin(t * 1.3) * sin(t * 0.7 + 1.0), _HudFlicker);
                    float scan = lerp(1.0, 0.75 + 0.25 * sin(p.y * 160.0 + t * 1.5), _HudScan);
                    col += (_HudColor.rgb * hud + _HudAccent.rgb * acc) * flick * scan * _HudBright;
                }

                // ⑥ 천문 도형 (어두운 원 안쪽)
                if (_AstroBright > 0.0)
                {
                    float inside = 1.0 - smoothstep(1.05, 1.12, r);
                    float astro = 0;
                    astro += (LineD(p.x, 0.0018, px) + LineD(p.y, 0.0018, px)) * inside * 0.7;   // 십자선
                    astro += Circle(r, 0.42, 0.002, px);                                         // 실선 원
                    astro += Circle(r, 0.64, 0.0018, px) * Seg(a01, 140, 0, 0.0, 0.42, 8, pxA) * 0.8;   // 점선 원
                    astro += Circle(r, 0.21, 0.0015, px) * Seg(a01, 90, 0, 0.0, 0.4, 9, pxA) * 0.5;
                    // 축 위 점
                    float dots = 0;
                    float2 ap = abs(p);
                    float dr[4] = { 0.21, 0.42, 0.64, 1.0 };
                    [unroll] for (int j = 0; j < 4; j++)
                    {
                        float rs = 0.012 + px;
                        dots += 1.0 - smoothstep(rs - px, rs + px, length(float2(ap.x - dr[j], ap.y)));
                        dots += 1.0 - smoothstep(rs - px, rs + px, length(float2(ap.x, ap.y - dr[j])));
                    }
                    astro += dots * 1.6;
                    col += _AstroColor.rgb * astro * _AstroBright;

                    // 가운데 별 광채: 빛 덩어리 + 가로 · 세로 긴 빛 + 대각선 짧은 빛, 천천히 반짝
                    float ss = max(_StarSize, 0.01);
                    float tw = 0.85 + 0.15 * sin(t * 2.3) * sin(t * 1.1 + 2.0);
                    float core = exp(-r * r / (0.0016 * ss * ss)) * 1.5 + exp(-r / (0.05 * ss)) * 0.5;
                    float crs = exp(-abs(p.y) / (0.004 * ss)) * exp(-abs(p.x) / (0.16 * ss))
                                + exp(-abs(p.x) / (0.004 * ss)) * exp(-abs(p.y) / (0.16 * ss));
                    float2 q = float2(p.x + p.y, p.x - p.y) * 0.7071;
                    float diag = (exp(-abs(q.y) / (0.003 * ss)) * exp(-abs(q.x) / (0.07 * ss))
                               +  exp(-abs(q.x) / (0.003 * ss)) * exp(-abs(q.y) / (0.07 * ss))) * 0.5;
                    col += _StarColor.rgb * (core + crs + diag) * tw * _AstroBright;
                }

                // 초승달 테두리 — [2026-12-01 다시] 아래쪽만: 또렷한 바깥 선 + 안쪽으로 번지는 빛 + 고운 표면 결
                if (_CrescentBright > 0.0)
                {
                    float lower = saturate(-p.y / max(r, 1e-3));                         // 아래쪽일수록 1
                    float w = lerp(0.008, 0.09, lower * lower);                           // 아래로 갈수록 두꺼운 초승달
                    float x = 0.9 - r;                                                    // 테 안쪽으로 들어간 거리
                    float edge = Circle(r, 0.9, 0.0025, px) * lower;                      // 바깥 선 (픽셀 단위로 또렷하게)
                    float fill = x > 0.0 ? exp(-x / w) : 0.0;                             // 안쪽으로 번짐
                    // [2026-12-01] 연기처럼 움직이는 표면: 노이즈 좌표를 다른 노이즈로 비틀고(도메인 워핑), 시간에 따라 테를 따라 흘려보냄
                    float tex = 0.0;
                    if (fill * lower > 0.002)   // 초승달 안에서만 계산 (무거운 계산 아끼기)
                    {
                        float ft = t * _CrescentFlow;
                        float ca = cos(ft * 0.6), sa = sin(ft * 0.6);
                        float2 pr = float2(ca * p.x - sa * p.y, sa * p.x + ca * p.y);       // 가운데를 축으로 천천히 돌림 = 테를 따라 흐름 (모양이 늘어나지 않음)
                        float2 q = pr * 3.0;
                        float2 warp = float2(Fbm5(q + float2(ft, -ft * 0.6)), Fbm5(q + float2(5.2 - ft * 0.7, 1.3 + ft * 0.4)));   // 비트는 양도 시간에 따라 변함
                        float2 sp = pr * 9.0 + (warp - 0.5) * 2.0 * _CrescentWarp + float2(0, ft * 1.5);
                        float surf = Fbm5(sp);
                        float crater = smoothstep(0.55, 0.75, Fbm5(pr * 4.0 + 5.3 + (warp - 0.5) * _CrescentWarp * 0.8));
                        tex = (0.45 + 0.9 * surf * surf * 1.4) * (1.0 - 0.35 * crater);
                    }
                    col += _CrescentColor.rgb * (edge * 1.6 + fill * tex * lower * lower) * _CrescentBright;
                }

                return half4(col * _Brightness, disc);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
