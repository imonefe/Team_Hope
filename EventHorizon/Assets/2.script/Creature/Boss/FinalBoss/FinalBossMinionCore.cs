using UnityEngine;

/// <summary>
/// [2026-12-01 신규 · 같은 날 수정] 하수인 코어 — 최종 보스가 소환한 중간 보스가 연결된 구슬 코어.
/// - 하수인을 소환할 때마다 방 양쪽 끝 공중에 떠 있음 (천천히 위아래로 흔들림). 코어 ↔ 하수인 연결선으로 이어짐
/// - 코어 아래 작은 체력바 = 연결된 하수인의 체력 (화면 위 보스 체력바에는 하수인이 안 나옴)
/// - 그 중간 보스를 이전에 쓰러뜨렸으면(RunManager "MidBoss.&lt;종류&gt;") 부술 수 있음: hitsToBreak 대 맞으면 부서짐
///     → 연결된 하수인이 사라지고, 최종 보스의 피해 경감 쉴드가 깨지며 무력화 (FinalBossController.OnMinionCoreBroken)
///   안 쓰러뜨렸으면 떠 있기만 하고 맞지 않음 (흐리게 보임)
/// - 하수인을 직접 쓰러뜨리면 코어도 사라진다.
/// 맞는 몸체(hitBody)는 보스방 코어(BossCore)와 같은 방식: Enemy 레이어 + Stats + Health, 한 대 = 체력 1.
/// [2026-12-02] 보스 연결 모드(BindTether): 코어 없이 줄만 — 구슬 · 체력바 · 맞는 몸체를 끄고, 줄의 시작점을 최종 보스(anchor + 위치)에 붙임.
///   최종 보스는 이제 이 모드만 씀 (하수인 ↔ 보스를 밴드 · 사슬로 연결)
/// </summary>
public class FinalBossMinionCore : MonoBehaviour
{
    public BossCoreKind kind = BossCoreKind.Archer;
    [Tooltip("부서지기까지 맞아야 하는 횟수")]
    public int hitsToBreak = 6;

    [Header("연결")]
    public Health hitBody;
    public SpriteRenderer body;
    [Tooltip("코어 ↔ 하수인 연결선")]
    public LineRenderer link;
    [Tooltip("[2026-12-01] 늘어지는 줄 계산 (비우면 곧은 선) — 바탕 줄")]
    public MinionRope rope;
    [Tooltip("[2026-12-01] 사슬 줄 계산 (바탕 줄과 따로 출렁임, 길이 배율도 따로)")]
    public MinionRope chainRope;
    public GameObject breakFx;

    [Header("하수인 체력바 (코어 아래, 임시: 사각형 두 장)")]
    public SpriteRenderer hpBack;
    public SpriteRenderer hpFill;
    public float hpWidth = 1.4f;
    public float hpHeight = 0.12f;
    public Color hpColor = new Color(1f, 0.3f, 0.3f, 1f);

    [Header("떠 있기")]
    public float bobHeight = 0.25f;
    public float bobSpeed = 1.6f;

    [Header("색 (임시)")]
    public Color archerColor = new Color(0.55f, 0.5f, 1f, 1f);
    public Color swordsmanColor = new Color(1f, 0.55f, 0.25f, 1f);
    [Tooltip("[2026-12-01] 코어 ↔ 하수인 연결선 색")]
    public Color linkColor = new Color(1f, 0.8f, 0.3f, 0.9f);
    [Tooltip("부술 수 없는 코어(그 중간 보스를 아직 안 잡음)의 투명도")]
    [Range(0f, 1f)] public float lockedAlpha = 0.45f;

    FinalBossController owner;
    BossController minion;
    Stats minionStats;
    bool breakable = true;
    bool broken;
    Vector3 basePos;
    float bobPhase;

    bool tether;              // [2026-12-02] 보스 연결 모드
    Transform anchor;         // [2026-12-02]
    Vector3 anchorOffset;     // [2026-12-02]

    public BossController Minion => minion;
    public bool Breakable => breakable;

    public void Bind(FinalBossController o, BossController m, bool canBreak)
    {
        owner = o;
        minion = m;
        minionStats = m != null ? m.GetComponent<Stats>() : null;
        breakable = canBreak;
    }

    /// <summary>[2026-12-02] 보스 연결 모드: 코어 없이 줄만 (시작점 = anchor 위치 + offset)</summary>
    public void BindTether(FinalBossController o, BossController m, Transform a, Vector3 offset)
    {
        Bind(o, m, false);
        tether = true;
        anchor = a;
        anchorOffset = offset;
        if (anchor != null) transform.position = anchor.position + anchorOffset;
    }

    void Start()
    {
        if (tether)   // [2026-12-02] 구슬 · 체력바 · 맞는 몸체 끔
        {
            if (body != null) body.enabled = false;
            if (hpBack != null) hpBack.enabled = false;
            if (hpFill != null) hpFill.enabled = false;
            if (hitBody != null) hitBody.gameObject.SetActive(false);
        }

        basePos = transform.position;
        bobPhase = Random.value * 6.28f;

        if (hitBody != null)
        {
            if (breakable)
            {
                Stats s = hitBody.GetComponent<Stats>();
                if (s != null) { s.maxHp = hitsToBreak; s.currentHp = hitsToBreak; }
                hitBody.damageAbsorber = d => d > 0 ? 1 : 0;   // 피해량과 상관없이 한 대 = 1
            }
            else hitBody.gameObject.SetActive(false);   // 아직 안 잡은 중간 보스 → 부술 수 없음
        }

        Color c = kind == BossCoreKind.Archer ? archerColor : swordsmanColor;
        if (!breakable) c.a *= lockedAlpha;
        if (body != null) body.color = c;
        if (link != null)
        {
            link.useWorldSpace = true;
            link.positionCount = 2;
            link.startColor = link.endColor = linkColor;   // [2026-12-01] 금색
        }
        if (hpBack != null) hpBack.transform.localScale = new Vector3(hpWidth, hpHeight + 0.06f, 1f);
        UpdateHpBar();
    }

    void Update()
    {
        if (broken) return;
        if (minion == null || minion.IsDefeated) { Destroy(gameObject); return; }   // 하수인을 직접 잡음
        if (breakable && hitBody == null) { Break(); return; }                       // 코어가 부서짐

        if (tether)   // [2026-12-02] 줄 시작점 = 보스
        {
            if (anchor != null) transform.position = anchor.position + anchorOffset;
        }
        // 떠 있기 (퍼즈 중엔 멈춤)
        else if (FinalBossController.Dt > 0f)
        {
            bobPhase += FinalBossController.Dt * bobSpeed;
            transform.position = basePos + Vector3.up * Mathf.Sin(bobPhase) * bobHeight;
        }

        if (link != null)
        {
            Collider2D c = minion.GetComponent<Collider2D>();
            Vector3 end = c != null ? c.bounds.center : minion.transform.position;
            Bounds bodyB = c != null ? c.bounds : new Bounds(end, Vector3.zero);   // [2026-12-02] 하수인 몸 범위 → 줄 끝 흐려짐
            if (rope != null) rope.Tick(transform.position, end, bodyB);   // [2026-12-01] 늘어지는 줄 (바닥에 깔림) [2026-12-02] 몸 범위 전달
            if (chainRope != null) chainRope.Tick(transform.position, end, bodyB);   // [2026-12-01] 사슬 줄은 따로 계산 [2026-12-02] 몸 범위 전달
            else
            {
                link.SetPosition(0, transform.position);
                link.SetPosition(1, end);
            }
        }
        if (tether) return;   // [2026-12-02] 구슬 · 체력바 없음
        if (body != null)
        {
            float s = 1f + 0.08f * Mathf.Sin(Time.time * 4f);
            body.transform.localScale = new Vector3(s, s, 1f);
        }
        UpdateHpBar();
    }

    void UpdateHpBar()
    {
        if (hpFill == null) return;
        float r = minionStats != null && minionStats.maxHp > 0 ? Mathf.Clamp01((float)minionStats.currentHp / minionStats.maxHp) : 1f;
        float w = hpWidth * r;
        hpFill.transform.localPosition = new Vector3(-hpWidth * 0.5f + w * 0.5f, 0f, -0.01f);
        hpFill.transform.localScale = new Vector3(Mathf.Max(0.0001f, w), hpHeight, 1f);
        hpFill.color = hpColor;
    }

    void Break()
    {
        broken = true;
        if (breakFx != null) Instantiate(breakFx, transform.position, Quaternion.identity, transform.parent);
        if (owner != null) owner.OnMinionCoreBroken(this);
        Destroy(gameObject);
    }
}
