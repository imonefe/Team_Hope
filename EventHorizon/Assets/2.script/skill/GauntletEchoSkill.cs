using System.Collections;
using UnityEngine;

// [2026-12-03 신규] 건틀릿 무기 스킬 '잔타' — 평타 강화
//   시전 → duration(8초) 동안, 건틀릿 평타가 적을 맞힐 때마다 echoDelay(0.12초) 뒤에 주먹 잔상이 한 번 더 때림
//   잔상 피해 = 그 평타가 실제로 넣은 피해 × echoRatio(40%). 건틀릿은 때릴수록 공격 속도가 붙으므로 빨라질수록 잔상도 같이 늘어남
//   평타를 고치지 않고, 전투 알림(CombatEvents.PlayerHit)을 듣고 있다가 평타 판정(SwingTag)이면 잔상을 예약하는 방식
//   잔상 타격은 알림을 다시 내지 않음 → 잔상이 잔상을 부르거나 증강 능력이 연쇄로 터지지 않음 (건틀릿 공격 속도 스택도 안 쌓임)
//   이펙트 = 건틀릿 1타 이펙트(FX_Strike01)를 기본 공격과 같은 색 규칙(시너지 없음 회색 · 과열 주홍 · 균열 보라)으로
//   [2026-12-03] 잔상이 때리는 순간 맞은 적에게서 고리 충격파 → 주변 적에게 평타 피해 × splashRatio(30%)
//   Skill 프리팹(Skill 컴포넌트와 같은 오브젝트)에 붙여서 사용.
[RequireComponent(typeof(Skill))]
public class GauntletEchoSkill : MonoBehaviour
{
    [Header("강화")]
    [Tooltip("지속 시간(초)")]
    public float duration = 8f;
    [Tooltip("잔상 피해 = 평타가 넣은 피해 × 이 값")]
    [Range(0f, 2f)] public float echoRatio = 0.4f;
    [Tooltip("평타가 맞은 뒤 잔상이 때리기까지(초)")]
    public float echoDelay = 0.12f;
    [Tooltip("켜면 건틀릿 평타에만 반응 (끄면 다른 무기 평타에도)")]
    public bool gauntletOnly = true;

    [Header("충격파 — 잔상이 때리는 순간 맞은 적에게서 고리 모양 충격파가 퍼져 주변 적에게 피해 [2026-12-03]")]
    public bool splash = true;
    [Tooltip("충격파 반지름 (맞은 적 중심에서)")]
    public float splashRadius = 2.5f;
    [Tooltip("주변 적이 받는 피해 = 평타가 넣은 피해 × 이 값 (맞은 적 본인은 충격파 피해를 받지 않음)")]
    [Range(0f, 2f)] public float splashRatio = 0.3f;
    [Tooltip("고리가 퍼지는 시간 · 굵기")]
    public float splashRingTime = 0.3f;
    public float splashRingWidth = 0.12f;
    [Tooltip("[2026-12-03] 고리 충격파 그림 (FX_GauntletShockRing — 또렷한 고리가 퍼졌다가 호 몇 조각으로 끊기며 사라짐). 비우면 위의 단순한 고리")]
    public GameObject shockRingPrefab;
    [Tooltip("[2026-12-03] 기본 고리를 고친 것 (FX_GauntletRingLine — HDR 밝기 + 끊기며 사라지는 디졸브). 넣으면 이걸 씀")]
    public GameObject ringLinePrefab;
    [Tooltip("[2026-12-03] 고리 그림 크기 = 충격파 반지름 × 이 값 (피해 범위는 그대로, 그림만)")]
    public float ringVisualScale = 0.7f;

    [Header("잔상 타격 이펙트 — 건틀릿 1타 이펙트 (기본 공격 색 규칙을 따름)")]
    [Tooltip("시너지 없음(회색)")]
    public GameObject echoFxNeutral;
    [Tooltip("과열(주홍) — 비우면 회색 것")]
    public GameObject echoFxOverheat;
    [Tooltip("균열(보라) — 비우면 회색 것")]
    public GameObject echoFxFracture;
    [Tooltip("이펙트 크기 (가로 · 세로 중 큰 쪽, 월드 단위)")]
    public float echoFxSize = 2.4f;
    public float echoFxLifetime = 0.6f;

    [Header("플레이어 잔상")]
    [Tooltip("잔상이 때릴 때 플레이어 자리에 남는 잔상의 수명 · 진하기")]
    public float ghostLife = 0.25f;
    [Range(0f, 1f)] public float ghostAlpha = 0.6f;
    [Tooltip("강화 중 몸에서 계속 흘러나오는 옅은 잔상 간격(초). 0 이면 없음")]
    public float trailInterval = 0.12f;
    [Range(0f, 1f)] public float trailAlpha = 0.3f;

    [Header("소리")]
    public AudioClip castSfx;
    public AudioClip echoSfx;
    // [2026-12-03] 소리 크기 (측정 음량 기준으로 맞춤 — 잔상 타격 원본이 매우 큼)
    [Range(0f, 1f)] public float castSfxVolume = 1f, echoSfxVolume = 0.45f;

    static GauntletEchoSkill current;   // 이미 켜져 있을 때 다시 쓰면 앞의 것을 끄고 새로 시작 (잔상이 두 배로 겹치지 않게)
    PlayerController pc; SpriteRenderer playerSr; float scale = 1f; bool listening;

    void Awake()
    {
        var skill = GetComponent<Skill>();
        if (skill != null) skill.lifetime = 0f;   // 끝나면 직접 지움
    }

    void Start()
    {
        var skill = GetComponent<Skill>();
        if (skill == null || !skill.Launched) return;   // 씬에 놓아 둔 건 발동 안 함
        pc = FindObjectOfType<PlayerController>();
        if (pc == null) { Destroy(gameObject); return; }
        if (current != null && current != this) Destroy(current.gameObject);
        current = this;
        scale = skill.damageScale;
        playerSr = AugmentFx.PlayerSprite(pc);
        CombatEvents.PlayerHit += OnHit; listening = true;
        SkillSfx.Play(castSfx, castSfxVolume);
        Color c = ThemeColor();
        AugmentFx.Ring(pc.transform.position + Vector3.up, c, 1.6f, 0.4f, 0.1f, 1, 1f);
        if (playerSr != null && trailInterval > 0f) AugmentFx.GhostTrail(playerSr, c, duration, trailInterval, 0.18f, trailAlpha);
        StartCoroutine(Life());
    }

    IEnumerator Life()
    {
        yield return new WaitForSeconds(duration);
        StopListening();
        yield return new WaitForSeconds(echoDelay + 0.1f);   // 마지막 평타의 잔상까지 내보내고 끝
        Destroy(gameObject);
    }

    void StopListening()
    {
        if (!listening) return;
        listening = false;
        CombatEvents.PlayerHit -= OnHit;
    }

    void OnDestroy()
    {
        StopListening();
        if (current == this) current = null;
    }

    void OnHit(CombatEvents.HitInfo info)
    {
        // 평타 판정만: 증강 능력 · 스킬 · 투사체가 낸 피해에는 반응하지 않음
        if (info.target == null || info.swing == null || info.fromAbility || info.fromSkill || info.isProjectile) return;
        if (gauntletOnly && info.swing.weapon != Weapontype.Glove) return;
        if (info.damage <= 0) return;
        StartCoroutine(Echo(info.target, info.damage, info.swing.facing));
    }

    IEnumerator Echo(Health target, int hitDamage, int facing)
    {
        yield return new WaitForSeconds(echoDelay);
        if (target == null || target.IsDead || !target.gameObject.activeInHierarchy || !target.CanBeHit()) yield break;
        Collider2D col = target.GetComponent<Collider2D>(); if (col == null) col = target.GetComponentInChildren<Collider2D>();
        Vector3 c = col != null ? col.bounds.center : target.transform.position;
        int dmg = Mathf.Max(1, Mathf.RoundToInt(hitDamage * echoRatio * scale));
        Color color = ThemeColor();

        if (playerSr != null) AugmentFx.Ghost(playerSr, color, ghostLife, ghostAlpha);   // 플레이어 자리에 주먹 지른 잔상
        SpawnFx(c, facing);
        if (echoSfx != null) SkillSfx.Play(echoSfx, echoSfxVolume, 0.05f);
        target.TakeDamage(dmg, facing >= 0 ? 1 : -1, 0f, 0f);
        if (target.IsInvulnerable) FloatingTextSpawner.SpawnText(c, "무적", Color.gray);
        else FloatingTextSpawner.SpawnDamage(c, dmg, false);
        AugmentFx.Sparks(c, color, 4, 3f, 0.25f, 4f, 0.12f);
        if (splash) Splash(target, c, hitDamage, facing, color);
    }

    // [2026-12-03] 고리 충격파: 맞은 적 중심에서 splashRadius 안의 다른 적에게 피해. 알림은 내지 않음(잔상 · 증강 연쇄 없음)
    void Splash(Health main, Vector3 c, int hitDamage, int facing, Color color)
    {
        if (ringLinePrefab != null) RingLineFx.Spawn(ringLinePrefab, c, splashRadius * ringVisualScale, color, splashRingTime, splashRingWidth);   // [2026-12-03]
        else if (shockRingPrefab != null) ShockRingFx.Spawn(shockRingPrefab, c, splashRadius, color);   // [2026-12-03]
        else AugmentFx.Ring(c, color, splashRadius, splashRingTime, splashRingWidth, 1, 1f);
        int dmg = Mathf.Max(1, Mathf.RoundToInt(hitDamage * splashRatio * scale));
        var seen = new System.Collections.Generic.HashSet<Health>();
        foreach (var col in Physics2D.OverlapCircleAll(c, splashRadius, LayerMask.GetMask("Enemy", "BossBody")))
        {
            if (col == null || Hitbox.IsHitboxCollider(col)) continue;
            Health h = col.GetComponent<Health>();
            if (h == null) h = col.GetComponentInParent<Health>();
            if (h == null || h == main || h.IsDead || !h.gameObject.activeInHierarchy || !h.CanBeHit() || !seen.Add(h)) continue;
            Vector3 p = col.bounds.center;
            h.TakeDamage(dmg, p.x >= c.x ? 1 : -1, 0f, 0f);
            if (h.IsInvulnerable) FloatingTextSpawner.SpawnText(p, "무적", Color.gray);
            else FloatingTextSpawner.SpawnDamage(p, dmg, false);
            AugmentFx.Sparks(p, color, 3, 2.5f, 0.2f, 4f, 0.1f);
        }
    }

    static Color ThemeColor()
    {
        switch (CombatEvents.AttackFx)
        {
            case AttackFxTheme.Overheat: return AugmentFx.KwColor(AugmentKeyword.Overheat);
            case AttackFxTheme.Fracture: return AugmentFx.KwColor(AugmentKeyword.Fracture);
            default: return new Color(0.82f, 0.84f, 0.9f, 1f);
        }
    }

    GameObject FxPrefab()
    {
        var theme = CombatEvents.AttackFx;
        if (theme == AttackFxTheme.Overheat && echoFxOverheat != null) return echoFxOverheat;
        if (theme == AttackFxTheme.Fracture && echoFxFracture != null) return echoFxFracture;
        return echoFxNeutral;
    }

    // 건틀릿 타격 이펙트 하나: 그림 범위를 재서 크기(echoFxSize)와 위치(적 중심)를 맞춤. 왼쪽을 보고 때렸으면 좌우 뒤집기
    void SpawnFx(Vector3 c, int facing)
    {
        GameObject prefab = FxPrefab();
        if (prefab == null) return;
        Transform fx = Instantiate(prefab, c, Quaternion.identity).transform;
        if (facing < 0) { Vector3 s = fx.localScale; s.x = -s.x; fx.localScale = s; }
        bool any = false; Bounds bb = new Bounds();
        foreach (var r in fx.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
        }
        if (any)
        {
            float size = Mathf.Max(0.01f, Mathf.Max(bb.size.x, bb.size.y));
            float k = echoFxSize / size;
            Vector3 root = fx.position;
            // 가로 · 세로만 키움 (메쉬가 루트에서 z 로 떨어져 있어 z 까지 키우면 카메라 뒤로 넘어감)
            Vector3 sc = fx.localScale; fx.localScale = new Vector3(sc.x * k, sc.y * k, sc.z);
            Vector3 center = root + (bb.center - root) * k;
            fx.position += new Vector3(c.x - center.x, c.y - center.y, 0f);
        }
        Destroy(fx.gameObject, echoFxLifetime);
    }
}
