using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 유성 하나 — 방 한쪽 끝에서 비스듬히 아래로 날아간다.
/// 다른 패턴과 달리 성창에 막힌다: 성창에 닿으면 성창 최대 체력의 일정 비율을 깎고 터짐.
/// [2026-12-02] 한 개 비율 = 패턴 전체 비율 ÷ 유성 수 (전부 맞으면 95%), 유성으로 깎는 합은 spearCap 까지
/// 플레이어에게 닿으면 피해 + 게이지, 바닥(ground)에 닿으면 터짐.
/// </summary>
public class FinalBossMeteor : MonoBehaviour
{
    [Tooltip("그림 (날아가는 방향으로 돌림)")]
    public Transform visual;
    public float radius = 0.45f;
    [Tooltip("이 시간이 지나면 사라짐 (방 밖으로 나간 경우)")]
    public float life = 6f;
    public GameObject explodeFx;

    FinalBossController owner;
    Vector2 vel;
    float dmgMul, gaugeGain, spearRatio;
    float spearCap = 0.95f;   // [2026-12-02]
    float t;
    bool launched;
    bool everFree;
    int groundMask;

    public void Launch(FinalBossController o, Vector2 velocity, float damageMul, float gauge, float spearDamageRatio, float spearDamageCap = 0.95f)   // [2026-12-02] cap 추가
    {
        spearCap = spearDamageCap;
        owner = o;
        vel = velocity;
        dmgMul = damageMul;
        gaugeGain = gauge;
        spearRatio = spearDamageRatio;
        launched = true;
        groundMask = LayerMask.GetMask("ground");
        if (visual != null) visual.right = vel.normalized;
    }

    void Update()
    {
        if (!launched) return;
        if (owner == null || !owner.FightOn) { Destroy(gameObject); return; }
        float dt = FinalBossController.Dt;
        if (dt <= 0f) return;

        t += dt;
        if (t >= life) { Destroy(gameObject); return; }

        Vector3 p = transform.position + (Vector3)(vel * dt);
        transform.position = p;

        // 1) 성창에 막힘
        foreach (HolySpear s in HolySpear.All)
        {
            if (s != null && s.Contains(p, radius))
            {
                s.TakeMeteorHit(spearRatio, spearCap);   // [2026-12-02]
                Explode();
                return;
            }
        }

        // 2) 플레이어
        Vector3 pc = owner.PlayerCenter();
        if (Vector2.Distance(pc, p) <= radius + owner.playerRadius)
        {
            owner.HitPlayer(dmgMul, gaugeGain, p, 4f, 3f);
            Explode();
            return;
        }

        // 3) 바닥 · 벽
        //    방 밖(벽 안)에서 생겨도 바로 터지지 않게, 한 번 빈 공간에 들어온 뒤에 닿을 때만 터짐
        Collider2D hit = Physics2D.OverlapCircle(p, radius * 0.5f, groundMask);
        bool blocked = hit != null && !hit.isTrigger && hit.GetComponentInParent<HolySpear>() == null;
        if (!blocked) everFree = true;
        else if (everFree) Explode();
    }

    void Explode()
    {
        if (explodeFx != null) Instantiate(explodeFx, transform.position, Quaternion.identity, transform.parent);
        Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.45f, 0.1f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
