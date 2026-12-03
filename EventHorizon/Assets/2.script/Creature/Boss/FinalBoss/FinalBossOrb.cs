using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 최종 보스 구체 — 플레이어를 천천히 따라다니고, 닿아 있는 동안 tickInterval 초마다 약한 피해.
/// 틱마다 성창 게이지가 차므로 오래 붙어 있으면 게이지가 빠르게 찬다. life 초 뒤 사라짐.
/// [2026-12-02] permanent 이면 사라지지 않음 (보스가 전투 중 한 번만 소환). 틱 피해는 고정값 (FinalBossController.orbTickDamage)
/// 피해는 넉백 · 경직이 없는 틱 피해 (FinalBossController.TickPlayer).
/// [2026-12-01] 겉모습 = 엠버코어(FX_EmberCore) 복사본을 금색 · 청록으로 바꾼 것 (FB_Orb 프리팹, 재질 M_FBOrb_*).
///   닿았다고 보는 반지름 = 범위 구 반지름(2.2). 나타남 · 사라짐은 크기로 (body 를 넣으면 투명도도 같이)
/// </summary>
public class FinalBossOrb : MonoBehaviour
{
    public SpriteRenderer body;
    [Tooltip("따라가는 최고 속도")]
    public float speed = 0.9f;   // [2026-12-01] 3 → 0.9 (0.3배)
    [Tooltip("방향을 트는 느림 (클수록 크게 돌아서 따라옴)")]
    public float turnSmooth = 0.35f;
    public float life = 9f;
    [Tooltip("[2026-12-02] 켜면 수명 없이 전투 내내 남음 (life · 사라짐 연출 무시)")]
    public bool permanent = true;
    [Tooltip("닿았다고 보는 구체 반지름 (엠버코어 범위 구 반지름과 같게)")]
    public float radius = 2.2f;   // [2026-12-01] 0.55 → 2.2
    public float tickInterval = 0.25f;
    [Tooltip("나타난 뒤 이 시간 동안은 피해 없음 (피할 틈)")]
    public float armTime = 0.6f;
    public float fadeOutTime = 0.5f;
    [Tooltip("[2026-12-01] 나타날 때 시작 크기 배율 (→ 1). 사라질 때는 1 → 0")]
    public float appearScaleFrom = 0.6f;

    FinalBossController owner;
    int tickDamage;   // [2026-12-02] 보스 공격력 배율 → 고정 피해
    float gaugeGain;
    float t, tick;
    Vector2 vel;
    Color baseColor = Color.white;
    Vector3 baseScale = Vector3.one;   // [2026-12-01]

    public void Init(FinalBossController o, int tickDmg, float gaugePerTick)   // [2026-12-02] 배율 → 고정 피해
    {
        owner = o;
        tickDamage = tickDmg;
        gaugeGain = gaugePerTick;
        if (body != null) baseColor = body.color;
        baseScale = transform.localScale;   // [2026-12-01]
        transform.localScale = baseScale * appearScaleFrom;
    }

    void Update()
    {
        if (owner == null || !owner.FightOn) { Destroy(gameObject); return; }
        float dt = FinalBossController.Dt;
        if (dt <= 0f) return;

        t += dt;
        if (!permanent && t >= life) { Destroy(gameObject); return; }   // [2026-12-02] permanent 면 사라지지 않음

        Vector2 pos = transform.position;
        Vector2 target = owner.PlayerCenter();
        Vector2 desired = (target - pos).normalized * speed;
        vel = Vector2.Lerp(vel, desired, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, turnSmooth)));
        transform.position = pos + vel * dt;

        // 나타남 · 사라짐 — [2026-12-01] 크기 (body 가 있으면 투명도도)
        float kin = Mathf.Clamp01(t / Mathf.Max(0.01f, armTime));
        float kout = permanent ? 1f : Mathf.Clamp01((life - t) / Mathf.Max(0.01f, fadeOutTime));   // [2026-12-02]
        float sc = kout < 1f ? Mathf.SmoothStep(0f, 1f, kout) : Mathf.Lerp(appearScaleFrom, 1f, Mathf.SmoothStep(0f, 1f, kin));
        transform.localScale = baseScale * sc;
        if (body != null)
        {
            float a = Mathf.Min(kin, kout);
            body.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * a);
        }

        if (t < armTime) return;
        float dist = Vector2.Distance(transform.position, target);
        if (dist <= radius + owner.playerRadius)
        {
            tick -= dt;
            if (tick <= 0f)
            {
                owner.TickPlayerFlat(tickDamage, gaugeGain);   // [2026-12-02] 고정 피해
                tick = tickInterval;
            }
        }
        else tick = 0f;   // 떨어졌다 다시 닿으면 바로 한 틱
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.7f, 0.3f, 1f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
