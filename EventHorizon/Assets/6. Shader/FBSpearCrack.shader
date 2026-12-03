// [2026-12-02 신규] 최종 보스 성창 — 스프라이트 + 피해를 입을수록 늘어나는 금
//  스프라이트는 그대로 그림 (텍스처 × 정점 색 = SpriteRenderer 색, 맞았을 때 붉게 번쩍임 포함)
//  금: 텍스처 좌표 위의 보로노이 무늬(조각 경계)를 금으로 씀
//      금 하나하나(이웃한 두 조각의 경계)에 난수를 줘서, 난수가 _Crack 보다 작은 금만 보임
//      → _Crack 이 0 → 1 로 커질수록(체력이 줄수록) 금이 하나씩 늘어나고 조금 굵어짐
//      금 가장자리는 어두운 선(_CrackDark), 가운데는 새어 나오는 빛(_CrackGlow, HDR)
//      좌표를 노이즈로 조금 흔들어(_CrackJag) 곧은 선이 아니라 들쭉날쭉한 금으로
//  금은 그림의 불투명한 부분(알파 > _AlphaCut)에서만 보임
//  _Crack 은 HolySpear 가 MaterialPropertyBlock 으로 넣음 (= 1 − 현재 체력 / 최대 체력)
//  [2026-12-02] 디졸브 (_Dissolve 0~1, 스크립트가 넣음 — 하수인에게 떨어진 성창이 사라질 때):
//      노이즈 + 위쪽부터 경계가 또렷하게 잘려 나감. 잘리는 경계선 = _DissolveColor(밝은 청록), 창 전체도 청록으로 빛남(_DissolveGlow)
//  [2026-12-02] 부서짐 (_Break 0~1, 스크립트가 넣음 — 체력 0 으로 부서질 때):
//      _BreakTex = 유리 금(T_FBSpearCrack_Mask)에서부터의 거리 (금 위 0 → 금에서 가장 먼 곳 1). _Break 가 커지며 금 선에서 바깥으로 디졸브가 퍼짐
//      _BreakRect = 이 스프라이트 UV → 거리 텍스처 UV (x 배율, x 더함, y 배율, y 더함) — 스크립트가 유리 깨짐 그림 위치로 계산해 넣음
//      거리 텍스처 밖(위 · 아래 끝)은 가장자리 값 + 벗어난 거리 → 이어서 사라짐 [2026-12-02 수정]
Shader "EventHorizon/FBSpearCrack"
{
    Properties
    {
        [PerRendererData] _MainTex ("스프라이트", 2D) = "white" {}
        _Crack ("금 정도 0~1 (스크립트가 넣음)", Range(0, 1)) = 0
        _CrackScale ("금 조각 개수 (텍스처 높이 기준)", Float) = 9
        _CrackWidth ("금 굵기 (텍스처 높이 기준)", Range(0.001, 0.03)) = 0.006
        _CrackJag ("금 들쭉날쭉함", Range(0, 0.4)) = 0.12
        _CrackDark ("금 어두운 선 색", Color) = (0.04, 0.035, 0.03, 1)
        [HDR] _CrackGlow ("금 속 빛 색 (HDR)", Color) = (0.5, 2.2, 2.0, 1)
        _GlowWidth ("빛 굵기 (금 굵기 대비)", Range(0, 1)) = 0.4
        _Aspect ("텍스처 가로 / 세로 (holy_pile 2309 / 2048)", Float) = 1.1274
        _AlphaCut ("금이 보이는 최소 알파", Range(0, 1)) = 0.5
        [Header(Dissolve)]
        _Dissolve ("디졸브 0~1 (스크립트가 넣음)", Range(0, 1)) = 0
        _DissolveScale ("디졸브 조각 크기 (텍스처 높이 기준 개수)", Float) = 7
        _DissolveTopBias ("위쪽부터 사라지는 정도", Range(0, 1)) = 0.35
        _DissolveEdge ("디졸브 경계 빛 두께", Range(0.005, 0.2)) = 0.05
        [HDR] _DissolveColor ("디졸브 빛 색 (HDR)", Color) = (0.35, 3.6, 3.1, 1)
        _DissolveGlow ("디졸브 중 창 전체 빛", Range(0, 2)) = 0.7
        [Header(Break)]
        _BreakTex ("부서짐 거리 텍스처 (스크립트가 넣음)", 2D) = "white" {}
        _BreakRect ("스프라이트 UV → 거리 텍스처 UV (스크립트가 넣음)", Vector) = (1, 0, 1, 0)
        _Break ("부서짐 0~1 (스크립트가 넣음)", Range(0, 1)) = 0
        _BreakEdge ("부서짐 경계 빛 두께", Range(0.005, 0.3)) = 0.06
        [HDR] _BreakColor ("부서짐 경계 빛 색 (HDR)", Color) = (0.6, 3.4, 3.1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "FBSpearCrack"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BreakTex); SAMPLER(sampler_BreakTex);   // [2026-12-02]
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _CrackDark, _CrackGlow;
                float _Crack, _CrackScale, _CrackWidth, _CrackJag, _GlowWidth, _Aspect, _AlphaCut;
                half4 _DissolveColor;                                                                  // [2026-12-02]
                float _Dissolve, _DissolveScale, _DissolveTopBias, _DissolveEdge, _DissolveGlow;      // [2026-12-02]
                float4 _BreakTex_ST, _BreakRect; half4 _BreakColor; float _Break, _BreakEdge;         // [2026-12-02]
            CBUFFER_END

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float2 Hash22 (float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }
            float Hash21 (float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float VNoise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }

            // 가장 가까운 조각 경계까지의 거리 + 그 경계를 이루는 두 조각 번호
            float VoronoiBorder (float2 x, out float2 idA, out float2 idB)
            {
                float2 n = floor(x), f = frac(x);
                float2 mg = 0, mr = 0;
                float md = 8.0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 r = g + Hash22(n + g) - f;
                    float d = dot(r, r);
                    if (d < md) { md = d; mr = r; mg = g; }
                }
                idA = n + mg;
                idB = idA;
                md = 8.0;
                [unroll] for (int j2 = -2; j2 <= 2; j2++)
                [unroll] for (int i2 = -2; i2 <= 2; i2++)
                {
                    float2 g = mg + float2(i2, j2);
                    float2 r = g + Hash22(n + g) - f;
                    float2 dr = r - mr;
                    if (dot(dr, dr) > 1e-5)
                    {
                        float d = dot(0.5 * (mr + r), normalize(dr));
                        if (d < md) { md = d; idB = n + g; }
                    }
                }
                return md;
            }

            // [2026-12-02] 금 그리기 (예전 frag 본문)
            half4 ApplyCrack (half4 c, float2 uv)
            {
                if (_Crack <= 0.001) return c;

                // 텍스처 좌표 → 가로세로 비율을 맞춘 금 좌표 (+ 노이즈로 흔들기)
                float2 p = float2(uv.x * _Aspect, uv.y) * _CrackScale;
                p += (float2(VNoise(p * 2.7), VNoise(p * 2.7 + 31.7)) - 0.5) * _CrackJag * 2.0;

                float2 idA, idB;
                float d = VoronoiBorder(p, idA, idB) / _CrackScale;   // 텍스처 높이 기준 거리

                // 이 금이 보이는지: 두 조각 번호로 만든 난수 (순서와 상관없이 같은 값)
                float h = Hash21(idA + idB + idA * idB * 0.013);
                float show = step(h, _Crack * 1.05);

                float w = _CrackWidth * (0.6 + 0.6 * _Crack);           // 금이 많을수록 조금 굵게
                float aa = max(fwidth(d), 1e-5);
                float crk = 1.0 - smoothstep(w - aa, w + aa, d);
                float glow = 1.0 - smoothstep(w * _GlowWidth - aa, w * _GlowWidth + aa, d);

                float inside = step(_AlphaCut, c.a);
                crk *= show * inside;
                glow *= show * inside;

                c.rgb = lerp(c.rgb, _CrackDark.rgb, crk * 0.9);
                c.rgb += _CrackGlow.rgb * glow * (0.5 + 0.5 * _Crack);
                return c;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                c = ApplyCrack(c, i.uv);

                // [2026-12-02] 디졸브: 경계가 또렷하게 잘려 나가며 청록으로 빛남
                if (_Dissolve > 0.001)
                {
                    float2 q = float2(i.uv.x * _Aspect, i.uv.y) * _DissolveScale;
                    float n = VNoise(q) * 0.6 + VNoise(q * 2.3 + 17.1) * 0.4;
                    n = lerp(n, 1.0 - i.uv.y, _DissolveTopBias);               // 위쪽이 먼저 사라짐
                    float th = lerp(-0.06, 1.06, _Dissolve);
                    float aa = max(fwidth(n), 1e-4);
                    float keep = smoothstep(th - aa, th + aa, n);             // 1픽셀 경계 = 또렷하게 잘림
                    float edge = keep * (1.0 - smoothstep(0.0, _DissolveEdge, n - th));
                    float body = saturate(_Dissolve * 5.0) * _DissolveGlow;   // 시작하자마자 창 전체가 청록으로 밝아짐
                    c.rgb += _DissolveColor.rgb * body * c.a;
                    c.rgb = lerp(c.rgb, _DissolveColor.rgb * 1.5, edge * step(0.05, c.a));
                    c.a *= keep;
                }

                // [2026-12-02] 부서짐: 금 선(거리 0)부터 바깥으로 디졸브가 퍼짐, 경계는 밝은 청록
                if (_Break > 0.001)
                {
                    float2 b = float2(i.uv.x * _BreakRect.x + _BreakRect.y, i.uv.y * _BreakRect.z + _BreakRect.w);
                    // [2026-12-02 수정] 텍스처 밖(위 · 아래 끝)은 가장자리 값에 벗어난 만큼 더함 → 끝부분도 이어서 사라짐 (예전: 1 로 고정돼 하단부가 마지막까지 남았음)
                    float2 bc = saturate(b);
                    float d = SAMPLE_TEXTURE2D(_BreakTex, sampler_BreakTex, bc).r + length(b - bc) * 2.0;
                    float th = lerp(-0.03, 1.08, _Break);
                    float aa = max(fwidth(d), 1e-4);
                    float keep = smoothstep(th - aa, th + aa, d);
                    float edge = keep * (1.0 - smoothstep(0.0, _BreakEdge, d - th));
                    c.rgb = lerp(c.rgb, _BreakColor.rgb, edge * step(0.05, c.a));
                    c.a *= keep;
                }
                return c;
            }
            ENDHLSL
        }
    }
}
