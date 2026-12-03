using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 황금 고리 파동 하나 — 보스 뒤 황금 고리 자리에서 빛나는 원이 커지며 방 전체로 퍼지고 사라진다.
/// 원이 플레이어를 지나갈 때 한 번만 판정: 영복 영역 안이면 영역이 반짝이고 피해 없음, 밖이면 약한 피해 + 게이지.
/// 대시 무적 중이면 그대로 지나감.
/// [2026-12-01 다시 만듦]
///  - 그림: 자식 Ring(사각형 메쉬) + 셰이더 FBRingWave(텍스처 없이 계산으로 그림 → 커져도 화질 그대로), 재질 M_FBRingWave
///  - [2026-12-01 수정] 움직임 두 단계 (둘 다 처음엔 빠르고 끝에서 느려짐 = 감속)
///      ① 움츠림: shrinkTime 초 동안 시작 반지름 → 시작 × shrinkScale 로 살짝 줄어듦 (힘을 모으는 느낌, 이때 나타남)
///      ② 방출: expandTime 초 동안 줄어든 반지름 → 최대 반지름으로 확 퍼짐 (1 − (1 − 비율)^ease)
///    셰이더 진행도(_Progress) = 방출 시간 비율 → 디졸브 · 사라짐이 방출 후반에 진행
///  [2026-12-01 수정] 방출 두 구간: ⓐ 빠름 — expandTime 초 동안 양옆 벽(+여유)까지 (속도가 처음 → 끝 fastEndSpeedRatio 배로 조금 줄어듦)
///                                  ⓑ 느림 — 벽을 지난 순간 속도를 slowFactor(10%)로 줄여 slowTime 초 동안 더 퍼짐
///    ⓑ 에서는 번짐이 좁아져 경계가 또렷하고 밝기가 endBoost 배, 디졸브가 끝까지 진행되며 마지막 endFade 비율 동안 사라짐
///  - 판정: 이번 프레임에 고리가 쓸고 지나간 구간(이전 반지름 ~ 지금 반지름)에 플레이어가 있으면 맞음 (빨라져도 건너뛰지 않음)
///  - ringRenderer 가 비어 있으면 LineRenderer 원으로 그림 (예비)
///  [2026-12-01 추가] 응축 · 방출 연출
///  - Gather (파티클): 움츠리는 동안 고리 바깥 둘레에서 금빛 입자가 생겨 가운데로 빨려 들어감
///  - Distort (화면 왜곡, 셰이더 FBRingDistort + ScreenDistortSource): 움츠리는 동안 안쪽으로 빨려 들고,
///    방출 순간 고리를 따라 물결이 크게 일며 퍼지다 점점 약해짐
///  [2026-12-02 수정] 응축하는 동안 같은 왜곡 사각형에 '빨려 듦'을 더함 (색 없이 왜곡만, 검기 왜곡처럼):
///    원 중심을 향한 가는 세로 결이 바깥(시작 반지름 × inflowRadiusMul)에서 가운데로 점점 빨라지며 흘러 들어가며 화면을 끌어당김
///    → 방출 순간 끊기고 기존 방출 물결로 넘어감
/// </summary>
public class FinalBossRingWave : MonoBehaviour
{
    [Header("그림")]
    [Tooltip("[2026-12-01] 사각형 메쉬 렌더러 (자식 Ring, 재질 M_FBRingWave)")]
    public Renderer ringRenderer;
    [Tooltip("[2026-12-01] 고리 바깥쪽 여유 (월드). 빛 번짐이 잘리지 않게 사각형을 반지름보다 이만큼 크게")]
    public float ringOuterMargin = 2f;
    [Tooltip("[2026-12-01] 방출 진행도가 이 값을 넘으면 더 이상 맞지 않음 (디졸브로 거의 사라진 고리에 맞는 일 방지)")]
    [Range(0f, 1f)] public float hitUntilProgress = 0.8f;
    [Tooltip("[2026-12-01] 고리가 플레이어에 닿은 뒤 이 시간(초) 동안은 계속 맞을 수 있음. 대시 무적(약 0.4초)보다 길게 두면 대시로는 못 피하고 영복 영역으로 피해야 함")]
    public float hitWindow = 0.6f;

    [Header("방출 속도 · 끝 모습")]
    [Tooltip("[2026-12-01] 빠른 구간 끝 속도 / 처음 속도 (1 = 일정)")]
    [Range(0.1f, 1f)] public float fastEndSpeedRatio = 0.6f;
    [Tooltip("[2026-12-01] 벽을 지난 뒤 속도 = 그때 속도 × 이 값 (0.1 = 90% 줄임)")]
    [Range(0.01f, 1f)] public float slowFactor = 0.1f;
    [Tooltip("[2026-12-01] 느린 구간 시간 (초)")]
    public float slowTime = 1.2f;
    [Tooltip("[2026-12-01] 선명해지는 반지름 = 시작 반지름 × 이 값 (재질의 '선명해지는 반지름'과 같게)")]
    public float sharpRatio = 1.75f;
    [Tooltip("[2026-12-01] 빠른 구간 동안 디졸브가 진행되는 정도 (0~1, 나머지는 느린 구간에서)")]
    [Range(0f, 1f)] public float dissolveMid = 0.4f;
    [Tooltip("[2026-12-01] 벽을 지난 뒤 밝기 배율")]
    public float endBoost = 2.2f;
    [Tooltip("[2026-12-01] 느린 구간의 마지막 이 비율 동안 사라짐")]
    [Range(0.05f, 1f)] public float endFade = 0.3f;

    [Header("응축 십자 빛 (셰이더 FBRingWave)")]
    [Tooltip("[2026-12-01] 응축이 끝날 때 십자 빛 세기")]
    public float starCharge = 1.2f;
    [Tooltip("[2026-12-01] 방출 순간 번쩍이는 세기")]
    public float starFlash = 2.5f;
    [Tooltip("[2026-12-01] 방출 뒤 십자 빛이 사라지는 데 걸리는 진행도 (0~1)")]
    public float starFadeProgress = 0.3f;
    [Tooltip("[2026-12-01] 십자 빛이 잘리지 않게 그림 사각형을 최소 이 반 크기(월드)로")]
    public float starReach = 9f;

    [Header("화면 왜곡 (자식 Distort)")]
    [Tooltip("[2026-12-01] 왜곡 사각형 (재질 M_FBRingDistort, ScreenDistortSource 붙음). 비우면 왜곡 없음")]
    public Renderer distortRenderer;
    [Tooltip("[2026-12-01] 왜곡 사각형을 반지름보다 이만큼 크게 (월드). 물결이 잘리면 키움")]
    public float distortMargin = 4f;
    [Tooltip("[2026-12-01] 움츠리는 동안 안쪽으로 빨려 드는 세기 (월드)")]
    public float chargePull = 0.25f;
    [Tooltip("[2026-12-01] 방출 순간 물결 세기 (월드)")]
    public float releaseStrength = 0.9f;
    [Tooltip("[2026-12-01] 물결이 약해지는 빠르기 (클수록 빨리 잦아듦)")]
    public float releaseFade = 1.6f;

    [Header("응축 때 빨려 듦 (같은 Distort 사각형, 색 없이 왜곡만)")]   // [2026-12-02]
    [Tooltip("[2026-12-02] 결이 화면을 끌어당기는 세기 (월드). 0 = 끔. 결 개수 · 길이 · 날카로움은 재질 M_FBRingDistort")]
    public float inflowStrength = 0.45f;   // [2026-12-02] 0.22 → 0.45 (결 방식)
    [Tooltip("[2026-12-02] 화면 전체를 가운데로 당기는 양 (월드, 응축 끝에 최대)")]
    public float inflowPull = 0.35f;
    [Tooltip("[2026-12-02] 물결이 시작되는 바깥 반지름 = 시작 반지름 × 이 값 (응축 입자와 같게 1.7)")]
    public float inflowRadiusMul = 1.7f;
    [Tooltip("[2026-12-02] 처음 빨려 드는 빠르기 (결 흐름, 클수록 빠름)")]
    public float inflowSpeed = 0.6f;   // [2026-12-02] 0.8 → 0.6
    [Tooltip("[2026-12-02] 응축 끝에서 빠르기 배수 (점점 빨라짐)")]
    public float inflowSpeedEnd = 3f;

    [Header("응축 입자 (자식 Gather)")]
    [Tooltip("[2026-12-01] 움츠리는 동안 가운데로 빨려 드는 입자. 비우면 없음")]
    public ParticleSystem gatherParticles;
    [Tooltip("[2026-12-01] 입자가 생기는 둘레 = 시작 반지름 × 이 값")]
    public float gatherRadiusMul = 1.7f;
    [Tooltip("[2026-12-01] 입자가 도착하는 곳 = 시작 반지름 × 이 값 (0 = 정중앙)")]
    public float gatherEndRadiusMul = 0f;   // [2026-12-02] 0.15 → 0 (원 중심으로 모임)
    [Tooltip("[2026-12-01] 초당 입자 수")]
    public float gatherRate = 140f;

    [Header("소리 [2026-12-03]")]
    [Tooltip("응축 소리 — 소리의 가장 센 순간(hitAt)이 방출 순간에 오도록 맞춰 틂 (응축 시간보다 앞부분이 짧으면 그만큼 늦게 시작)")]
    public BossSfx sfxCharge = new BossSfx();
    [Tooltip("방출 순간에 겹쳐 트는 소리들 (오라 발사). 칸마다 음량 · 시작 위치를 따로")]
    public BossSfx[] sfxFire = new BossSfx[0];
    AudioSource chargeVoice;
    bool fireSfxPlayed;

    [Header("예비 선 방식 (ringRenderer 가 비었을 때)")]
    public LineRenderer line;
    [Tooltip("원을 이루는 점 개수")]
    public int segments = 96;
    public Color color = new Color(1f, 0.8f, 0.3f, 0.9f);
    [Tooltip("진행도 이 비율부터 흐려짐 (선 방식)")]
    [Range(0f, 1f)] public float fadeStart = 0.7f;

    FinalBossController owner;
    float shrinkTime, shrinkScale, expandTime, ease, r0, maxR, band, dmgMul, gaugeGain;   // [2026-12-01]
    float t, r, prevR;
    bool judged;
    bool launched;
    MaterialPropertyBlock mpb;
    static readonly int RadiusId = Shader.PropertyToID("_Radius");
    static readonly int ProgressId = Shader.PropertyToID("_Progress");
    static readonly int AppearId = Shader.PropertyToID("_Appear");   // [2026-12-01]
    static readonly int AmountId = Shader.PropertyToID("_Amount");   // [2026-12-01]
    static readonly int StartRadiusId = Shader.PropertyToID("_StartRadius");   // [2026-12-01]
    static readonly int MaxRadiusId = Shader.PropertyToID("_MaxRadius");       // [2026-12-01]
    static readonly int StarAmtId = Shader.PropertyToID("_StarAmt");           // [2026-12-01]
    float passT = -1f;
    float rWall, v0, kDecel, vSlow;   // [2026-12-01] 방출 두 구간 계산값
    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    static readonly int BoostId = Shader.PropertyToID("_Boost");
    static readonly int EndSharpId = Shader.PropertyToID("_EndSharp");
    static readonly int FadeId = Shader.PropertyToID("_Fade");                                                          // [2026-12-01] 고리가 플레이어에 닿은 시각
    MaterialPropertyBlock mpbDistort;                                 // [2026-12-01]
    GoldRingPulse follow;                                             // [2026-12-02] 화면 속 고리를 따라갈 때
    [Tooltip("[2026-12-02] 켜면 파동 중심이 매 프레임 배경 고리가 화면에 보이는 자리로 옮겨짐 (카메라가 움직여도 고리와 안 어긋남)")]
    public bool followRing = true;
    static readonly int InflowAmtId = Shader.PropertyToID("_InflowAmount");     // [2026-12-02]
    static readonly int InflowPullId = Shader.PropertyToID("_InflowPull");      // [2026-12-02]
    static readonly int InflowOuterId = Shader.PropertyToID("_InflowOuter");    // [2026-12-02]
    static readonly int InflowPhaseId = Shader.PropertyToID("_InflowPhase");    // [2026-12-02]

    /// <param name="shrinkSec">[2026-12-01] 처음 움츠리는 시간 (초, 0 = 바로 방출)</param>
    /// <param name="shrinkTo">움츠렸을 때 반지름 = 시작 × 이 값</param>
    /// <param name="expandSec">방출: 움츠린 반지름 → 최대 반지름까지 걸리는 시간 (초)</param>
    /// <param name="easePower">1 = 일정한 속도, 클수록 처음에 더 빠르고 끝에서 더 느림</param>
    /// <param name="startRadius">처음 반지름 (황금 고리 크기)</param>
    public void Launch(FinalBossController o, float shrinkSec, float shrinkTo, float expandSec, float easePower,
                       float startRadius, float maxRadius, float bandWidth, float damageMul, float gauge)
    {
        owner = o;
        shrinkTime = Mathf.Max(0f, shrinkSec);
        shrinkScale = Mathf.Clamp(shrinkTo, 0.05f, 1f);
        expandTime = Mathf.Max(0.05f, expandSec);
        ease = Mathf.Max(0.1f, easePower);
        r0 = Mathf.Max(0f, startRadius);
        // [2026-12-01] maxRadius = 양옆 벽을 지나는 반지름 (GoldRingPulse 가 잼). 빠른 구간 → 느린 구간 계산
        rWall = Mathf.Max(r0 * shrinkScale + 0.5f, maxRadius);
        kDecel = 1f - Mathf.Clamp(fastEndSpeedRatio, 0.1f, 1f);
        float dist = rWall - r0 * shrinkScale;
        v0 = dist / (expandTime * (1f - kDecel * 0.5f));
        vSlow = slowFactor * v0 * (1f - kDecel);
        maxR = rWall + vSlow * Mathf.Max(0f, slowTime);
        band = bandWidth;
        dmgMul = damageMul;
        gaugeGain = gauge;
        t = 0f;
        r = prevR = r0;
        launched = true;
        StartGather();   // [2026-12-01]
        // [2026-12-03] 소리: 응축음은 방출 순간에 타격 지점이 오게, 응축이 없으면 바로 발사음
        if (shrinkTime > 0.02f) chargeVoice = BossSfxVoice.PlayAt(sfxCharge, shrinkTime);
        else PlayFireSfx();
        if (ringRenderer != null)
        {
            mpb = new MaterialPropertyBlock();
            if (line != null) line.enabled = false;
        }
        else
        {
            if (line == null) line = GetComponent<LineRenderer>();
            if (line != null)
            {
                line.useWorldSpace = false;
                line.loop = true;
                line.positionCount = segments;
            }
        }
        Draw();
    }

    // [2026-12-02] 시차 보정: 배경 고리(중경, 원근 카메라)가 게임 화면에 보이는 자리로 파동 중심을 옮김
    public void FollowRing(GoldRingPulse p) { follow = p; SnapToRing(); }

    void SnapToRing()
    {
        if (!followRing || follow == null) return;
        if (follow.RingOnScreen(out Vector3 c, out float _)) transform.position = new Vector3(c.x, c.y, transform.position.z);
    }

    bool Shrinking => t < shrinkTime;                                                    // [2026-12-01]
    float Total => expandTime + Mathf.Max(0f, slowTime);                                  // [2026-12-01] 방출 전체 (빠름 + 느림)
    float Progress => Mathf.Clamp01((t - shrinkTime) / Total);                           // 방출 진행도 (전체 기준)
    float SlowP => slowTime > 0f ? Mathf.Clamp01((t - shrinkTime - expandTime) / slowTime) : 1f;   // 느린 구간 진행도
    float Appear => shrinkTime > 0f ? Mathf.Clamp01(t / (shrinkTime * 0.6f)) : 1f;       // 움츠리는 동안 나타남
    static float EaseOut(float x, float p) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), p);  // 처음 빠르고 끝에서 느림

    float RadiusAt()
    {
        float rs = r0 * shrinkScale;
        if (Shrinking) return Mathf.Lerp(r0, rs, EaseOut(t / shrinkTime, 2.5f));
        float tau = t - shrinkTime;
        if (tau < expandTime) return rs + v0 * (tau - kDecel * tau * tau / (2f * expandTime));   // 빠름 (속도가 조금씩 줄어듦)
        return rWall + vSlow * Mathf.Min(tau - expandTime, Mathf.Max(0f, slowTime));             // 벽 지나서: 속도 10%
    }

    void Update()
    {
        if (!launched) return;
        if (owner == null) { Destroy(gameObject); return; }
        float dt = FinalBossController.Dt;
        if (dt <= 0f) return;

        bool wasShrinking = Shrinking;   // [2026-12-02]
        t += dt;
        if (wasShrinking && !Shrinking && gatherParticles != null)   // [2026-12-02] 방출 순간 혹시 남은 응축 입자는 모두 지움
            gatherParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (wasShrinking && !Shrinking) PlayFireSfx();   // [2026-12-03] 방출 순간 발사음
        SnapToRing();   // [2026-12-02] 판정 · 그림 전에 중심부터 맞춤
        prevR = r;
        r = RadiusAt();   // [2026-12-01] 움츠림 → 방출
        Draw();

        if (!judged && !Shrinking)
        {
            Vector3 pc = owner.PlayerCenter();
            float d = Vector2.Distance(pc, transform.position);
            float reach = band * 0.5f + owner.playerRadius;
            // [2026-12-01] 고리가 이번 프레임에 플레이어를 쓸고 지나갔으면 그 시각을 기억 (방출이 아주 빨라도 건너뛰지 않음)
            if (passT < 0f && Progress <= hitUntilProgress && d <= r + reach && d >= Mathf.Min(prevR, r) - reach) passT = t;
            // [2026-12-01] 닿은 뒤 hitWindow 초 동안 계속 확인: 대시 무적이 그보다 먼저 끝나면 맞음, 영복 영역에 들어가 있으면 안전
            if (passT >= 0f)
            {
                if (t - passT > hitWindow) judged = true;
                else if (YoungbokSafeZone.Covers(pc)) { judged = true; YoungbokSafeZone.FlashActive(); owner.TipAuraJudged(true); }   // [2026-12-03] 영복 기믹 안내
                else if (owner.HitPlayer(dmgMul, gaugeGain, transform.position, 2.5f, 2f)) { judged = true; owner.TipAuraJudged(false); }
            }
        }

        if (t >= shrinkTime + Total && (passT < 0f || judged)) Destroy(gameObject);
        else if (t >= shrinkTime + Total + hitWindow) Destroy(gameObject);   // [2026-12-01] 판정 창이 끝날 때까지는 남겨 둠
    }

    // [2026-12-03] 오라 발사음 (겹쳐 틂, 한 번만)
    void PlayFireSfx()
    {
        if (fireSfxPlayed) return;
        fireSfxPlayed = true;
        if (sfxFire == null) return;
        foreach (var f in sfxFire)
            if (f != null && f.clip != null) BossSfxVoice.Play(f.clip, f.volume, f.startAt, f.maxTime, 0f, f.pitch > 0.01f ? f.pitch : 1f);
    }

    // [2026-12-03] 방출 전에 파동이 사라지면(보스 처치 등) 응축음을 끊음
    void OnDestroy()
    {
        if (!fireSfxPlayed && chargeVoice != null) BossSfxVoice.Stop(chargeVoice, 0.1f);
    }

    // [2026-12-01] 응축 입자: 바깥 둘레(반지름 × gatherRadiusMul)에서 생겨 수명 동안 가운데 근처까지 오도록 속도를 맞춤
    void StartGather()
    {
        if (gatherParticles == null) return;
        if (shrinkTime <= 0.02f) { gatherParticles.gameObject.SetActive(false); return; }
        float rStart = r0 * gatherRadiusMul;
        float rEnd = r0 * gatherEndRadiusMul;
        float life = Mathf.Clamp(shrinkTime * 0.75f, 0.15f, 0.7f);
        var main = gatherParticles.main;
        main.duration = Mathf.Max(0.05f, shrinkTime - life - 0.08f);   // [2026-12-02] 마지막 입자도 방출 0.08초 전에 도착해 사라지게 (예전엔 방출 뒤까지 남았음)
        main.startLifetime = life;
        main.startSpeed = -(rStart - rEnd) / life;                     // 음수 = 가운데로
        var shape = gatherParticles.shape;
        shape.radius = rStart;
        var em = gatherParticles.emission;
        em.rateOverTime = gatherRate;
        gatherParticles.Play(true);
    }

    // [2026-12-01] 응축 십자 빛 세기: 응축 동안 점점 강해짐(끝으로 갈수록 가파르게) → 방출 순간 번쩍 → 빠르게 사라짐
    float StarAmount()
    {
        if (Shrinking)
        {
            float k = t / Mathf.Max(1e-4f, shrinkTime);
            return starCharge * k * k * (0.92f + 0.08f * Mathf.Sin(t * 9f));
        }
        float p = Progress / Mathf.Max(0.01f, starFadeProgress);
        if (p >= 1f) return 0f;
        return Mathf.Lerp(starFlash, 0f, Mathf.Sqrt(p));
    }

    // [2026-12-01] 화면 왜곡: 움츠리는 동안 점점 세게 빨려 듦(음수) → 방출 순간 크게 물결(양수) → 퍼지며 약해짐
    void DrawDistort()
    {
        if (distortRenderer == null) return;
        float amt;
        if (Shrinking) amt = -chargePull * Mathf.SmoothStep(0f, 1f, t / Mathf.Max(1e-4f, shrinkTime));
        else
        {
            float k = Progress;
            float pop = Mathf.Clamp01(k / 0.04f);                       // 방출 순간 빠르게 차오름
            amt = releaseStrength * pop * Mathf.Pow(1f - k, releaseFade);
        }
        // [2026-12-02] 응축 빨려 듦: 들어오며 세지고(앞 25%), 위상은 처음 inflowSpeed → 끝 × inflowSpeedEnd 로 빨라짐
        float inAmt = 0f, inPull = 0f, inPhase = 0f;
        float inOuter = r0 * inflowRadiusMul;
        if (Shrinking && shrinkTime > 0.02f)
        {
            float k = Mathf.Clamp01(t / shrinkTime);
            float fadeIn = Mathf.SmoothStep(0f, 1f, k / 0.25f);
            inAmt = inflowStrength * fadeIn * Mathf.Lerp(0.7f, 1.3f, k);
            inPull = inflowPull * Mathf.SmoothStep(0f, 1f, k);
            float acc = Mathf.Max(0f, inflowSpeedEnd - 1f);
            inPhase = inflowSpeed * (t + acc * t * t / (2f * shrinkTime));   // 속도 = inflowSpeed × (1 + acc × k)
        }
        float size = (Mathf.Max(r, inAmt != 0f || inPull != 0f ? inOuter : 0f) + distortMargin) * 2f;   // [2026-12-02] 응축 영역까지 덮게
        Transform tr = distortRenderer.transform;
        Vector3 ps = tr.parent != null ? tr.parent.lossyScale : Vector3.one;
        tr.localScale = new Vector3(size / Mathf.Max(1e-4f, Mathf.Abs(ps.x)), size / Mathf.Max(1e-4f, Mathf.Abs(ps.y)), 1f);
        if (mpbDistort == null) mpbDistort = new MaterialPropertyBlock();
        distortRenderer.GetPropertyBlock(mpbDistort);
        mpbDistort.SetFloat(RadiusId, r);
        mpbDistort.SetFloat(AmountId, amt);
        mpbDistort.SetFloat(InflowAmtId, inAmt);     // [2026-12-02]
        mpbDistort.SetFloat(InflowPullId, inPull);
        mpbDistort.SetFloat(InflowOuterId, inOuter);
        mpbDistort.SetFloat(InflowPhaseId, inPhase);
        distortRenderer.SetPropertyBlock(mpbDistort);
    }

    void Draw()
    {
        DrawDistort();   // [2026-12-01]
        if (ringRenderer != null)
        {
            float star = StarAmount();                                                            // [2026-12-01]
            float size = Mathf.Max(r + ringOuterMargin, star > 0.001f ? starReach : 0f) * 2f;   // 십자 빛이 잘리지 않게
            Transform tr = ringRenderer.transform;
            Vector3 ps = tr.parent != null ? tr.parent.lossyScale : Vector3.one;
            tr.localScale = new Vector3(size / Mathf.Max(1e-4f, Mathf.Abs(ps.x)), size / Mathf.Max(1e-4f, Mathf.Abs(ps.y)), 1f);
            if (mpb == null) mpb = new MaterialPropertyBlock();
            ringRenderer.GetPropertyBlock(mpb);
            mpb.SetFloat(RadiusId, r);
            mpb.SetFloat(ProgressId, Progress);
            mpb.SetFloat(AppearId, Appear);   // [2026-12-01]
            mpb.SetFloat(StartRadiusId, r0);   // [2026-12-01] 선명해지는 자리 계산용
            mpb.SetFloat(MaxRadiusId, maxR);
            mpb.SetFloat(StarAmtId, star);
            // [2026-12-01] 디졸브 · 밝기 · 또렷함 · 사라짐
            float dis, boost, sharp, fade;
            if (Shrinking) { dis = 0f; boost = 1f; sharp = 0f; fade = 1f; }
            else if (t - shrinkTime < expandTime)
            {
                float nearWall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rWall * 0.85f, rWall, r));
                dis = dissolveMid * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r0 * sharpRatio, rWall, r));
                boost = Mathf.Lerp(1f, endBoost, nearWall); sharp = nearWall; fade = 1f;
            }
            else
            {
                float sp = SlowP;
                dis = Mathf.Lerp(dissolveMid, 1.05f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, sp)));
                boost = endBoost; sharp = 1f;
                fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - endFade, 1f, sp));
            }
            mpb.SetFloat(DissolveId, dis);
            mpb.SetFloat(BoostId, boost);
            mpb.SetFloat(EndSharpId, sharp);
            mpb.SetFloat(FadeId, fade);
            ringRenderer.SetPropertyBlock(mpb);
            return;
        }

        if (line == null) return;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
        }
        float k = Progress;
        float alpha = (k < fadeStart ? 1f : Mathf.InverseLerp(1f, fadeStart, k)) * Appear;
        Color c = new Color(color.r, color.g, color.b, color.a * alpha);
        line.startColor = c;
        line.endColor = c;
    }
}
