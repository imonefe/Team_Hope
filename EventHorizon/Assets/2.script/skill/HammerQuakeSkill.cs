using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// [2026-12-03 신규 · 같은 날 수정] 망치 무기 스킬 '격진' — 내려찍어 반구 충격파
//   모션 = 전용 클립 hammer_skill (그림 hammerskill_sprite 7장: 준비 → 들기 → 휘두름 → 꽂음 → 다시 들기 → 젖힘 → 내려찍음)
//   [2026-12-03 수정] 원기둥(예전 1타)은 없앰. 첫 번째 꽂기는 모션 · 트레일만 있고 피해 없음.
//     두 번째로 내려찍는 순간(secondImpactTime) 거대한 반구(Dome)가 퍼졌다가 타서 사라짐 + 반구 안 적에게 공격력 × damageRatio(1.5 = 150%) 피해
//   그림 = 프리팹 자식 Dome(처음엔 꺼져 있음): 반구 메쉬(SM_HammerDome, 반지름 1) + 재질 M_HammerDome_Core(불씨 핵 구체 재질 복사, 회색)
//     크기 · 디졸브 · 밝기는 이 스크립트가 트랜스폼과 MaterialPropertyBlock 으로만 넘김 (재질 파일은 안 바뀜)
//   휘두르는 구간(들기 → 꽂음, 다시 들기 → 내려찍음)에는 망치 머리 자리에 회색 트레일(자식 HammerTrail)
//     그림이 낱장이라 망치 머리를 따라갈 뼈가 없음 → 장면별 망치 머리 위치(swing1Path · swing2Path, 플레이어 기준)를 부드러운 곡선으로 이어 그 위를 움직임
//   색 = 기본 공격 색 규칙: 시너지 없음 = 회색 / 과열 = 주홍 / 균열 = 보라 (재질 밝기는 유지하고 색상만)
//   위치 = 망치 머리가 바닥에 닿는 자리(swing2Path 마지막 점의 x) + 바닥(snapToGround). Skill 프리팹(Skill 컴포넌트와 같은 오브젝트)에 붙여서 사용.
[RequireComponent(typeof(Skill))]
public class HammerQuakeSkill : MonoBehaviour, ISkillMaxDamage
{
    [Header("그림 (프리팹 자식, 처음엔 꺼 둠)")]
    public Transform dome;

    [Header("반구 충격파 — 두 번째로 내려찍을 때")]
    [Tooltip("[2026-12-03] 클립 시작부터 두 번째로 내려찍기까지(초)")]
    public float secondImpactTime = 0.92f;
    [Tooltip("반구 반지름 (피해 범위)")]
    public float domeRadius = 6f;
    [Tooltip("반구가 퍼지는 시간(초)")]
    public float domeGrowTime = 0.22f;
    [Tooltip("다 퍼진 뒤 타서 사라지는 시간(초)")]
    public float domeFadeTime = 0.45f;
    [Tooltip("퍼지기 시작할 때 크기 (반지름의 몇 배)")]
    [Range(0f, 1f)] public float domeStartScale = 0.15f;
    [Tooltip("퍼지는 순간 밝기 배율 (다 퍼지면 1)")]
    public float domeFlash = 2.2f;
    [Tooltip("[2026-12-03] 피해 = 플레이어 공격력 × 이 값 (1.5 = 공격력의 150%)")]
    public float damageRatio = 1.5f;
    public float secondKnockbackX = 9f, secondKnockbackY = 7f;
    public float secondShake = 0.55f, secondShakeTime = 0.35f;

    [Header("캐릭터 모션 — 클립을 플레이어 Animator 위에 덮어서 한 번 재생")]
    public AnimationClip slamClip;
    [Tooltip("클립 시작부터 망치가 처음 바닥에 닿기까지(초)")]
    public float impactTime = 0.3f;

    [Header("망치 머리 트레일 [2026-12-03] — 위치는 플레이어 기준(그림이 보는 방향 그대로, 좌우 반전은 자동)")]
    public TrailRenderer trail;
    [Tooltip("첫 번째 휘두름이 시작되는 시간(초, 클립 시작부터). 끝 = impactTime")]
    public float swing1Start = 0.1f;
    [Tooltip("첫 번째 휘두름 동안 망치 머리가 지나는 점들 (들어 올린 자리 → … → 바닥)")]
    public Vector2[] swing1Path = { new Vector2(-0.73f, 0.98f), new Vector2(-1.28f, -0.02f), new Vector2(-0.37f, -0.89f) };   // [2026-12-03] 그림 크기를 줄인 데 맞춤
    [Tooltip("두 번째 휘두름이 시작되는 시간(초). 끝 = secondImpactTime")]
    public float swing2Start = 0.7f;
    [Tooltip("두 번째 휘두름의 점들. 마지막 점의 x 가 반구 중심")]
    public Vector2[] swing2Path = { new Vector2(-0.94f, -0.06f), new Vector2(-0.6f, -0.12f), new Vector2(-0.3f, -0.89f) };
    [Tooltip("2타 뒤 조작이 풀리기까지(초)")]
    public float endDelay = 0.3f;

    [Header("소리")]
    [Tooltip("첫 번째로 꽂을 때 (피해 없음, 소리만)")]
    public AudioClip firstSfx;
    public AudioClip secondSfx;
    public AudioClip hitSfx;

    static readonly int TintId = Shader.PropertyToID("_TintColor");
    static readonly int FresnelId = Shader.PropertyToID("_FresnelColor");
    static readonly int OverlayId = Shader.PropertyToID("_OverlayColor");
    static readonly int EdgeId = Shader.PropertyToID("_EdgeColor");
    static readonly int DissolveId = Shader.PropertyToID("_DissolveAmount");
    static readonly int BrightId = Shader.PropertyToID("_Brightness");

    PlayerController pc; Stats stats; Skill skill; Rigidbody2D rb;
    int enemyMask; bool locked;
    Renderer domeR; MaterialPropertyBlock mpb;
    PlayableGraph animGraph; AnimationPlayableOutput animOut; AnimationClipPlayable animPlay;

    /// <summary>설명 창 최대 피해량 = 공격력 × damageRatio</summary>
    public int MaxDamage(Stats caster) => caster != null ? Mathf.Max(1, Mathf.RoundToInt(caster.Atk * damageRatio)) : 0;

    void Awake()
    {
        skill = GetComponent<Skill>();
        if (skill != null) skill.lifetime = 0f;   // 끝나면 직접 지움
        if (dome != null) { domeR = dome.GetComponent<Renderer>(); dome.gameObject.SetActive(false); }
    }

    void Start()
    {
        if (skill == null || !skill.Launched) return;   // 씬에 놓아 둔 건 발동 안 함
        pc = FindObjectOfType<PlayerController>();
        if (pc == null) { Destroy(gameObject); return; }
        stats = pc.GetComponent<Stats>();
        rb = pc.GetComponent<Rigidbody2D>();
        enemyMask = LayerMask.GetMask("Enemy", "BossBody");
        ApplyTheme(domeR);
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        pc.LockControl(this); locked = true;
        if (rb != null) rb.velocity = new Vector2(0f, rb.velocity.y);

        // ── 첫 번째 꽂기: 모션 · 트레일 · 소리만 (피해 없음) ──
        PlayClip(slamClip);
        ApplyTrailTheme();
        yield return Wait(swing1Start);
        StartCoroutine(Swing(swing1Path, impactTime - swing1Start));
        yield return Wait(impactTime - swing1Start);
        SkillSfx.Play(firstSfx);

        // ── 두 번째 내려찍기 → 반구 ──
        yield return Wait(Mathf.Max(0f, swing2Start - impactTime));
        StartCoroutine(Swing(swing2Path, secondImpactTime - swing2Start));
        yield return Wait(Mathf.Max(0f, secondImpactTime - Mathf.Max(swing2Start, impactTime)));
        // 중심 = 망치 머리가 닿은 자리 (바닥 높이는 Skill 이 맞춰 둔 그대로)
        if (swing2Path != null && swing2Path.Length > 0)
            transform.position = new Vector3(HeadWorld(swing2Path[swing2Path.Length - 1]).x, transform.position.y, transform.position.z);
        Vector3 ground = transform.position;
        SkillSfx.Play(secondSfx);
        CameraFollow.Shake(secondShake, secondShakeTime);
        AugmentFx.Sparks(ground, ThemeColor(), 18, 9f, 0.5f, 9f, 0.16f);
        AugmentFx.Ring(ground, ThemeColor(), domeRadius, domeGrowTime + 0.1f, 0.14f, 1, 0.22f);   // 바닥에 깔리는 납작한 고리
        Coroutine domeRun = StartCoroutine(DomeBurst());
        HitDome(ground, secondKnockbackX, secondKnockbackY);

        yield return Wait(endDelay);
        Finish();
        yield return domeRun;
        yield return Wait(0.05f);
        Destroy(gameObject);
    }

    static IEnumerator Wait(float sec)
    {
        float t = 0f;
        while (t < sec) { t += Time.deltaTime; yield return null; }
    }

    // ── 망치 머리 트레일 [2026-12-03] ──
    Vector3 HeadWorld(Vector2 local)
    {
        Vector3 w = pc.transform.TransformPoint(new Vector3(local.x, local.y, 0f));   // 플레이어가 뒤집히면 같이 뒤집힘
        w.z = pc.transform.position.z;
        return w;
    }

    // 점들을 부드럽게 잇는 곡선 (Catmull-Rom) 위의 한 점. k = 0 ~ 1
    static Vector2 PathPoint(Vector2[] p, float k)
    {
        if (p.Length == 1) return p[0];
        float f = Mathf.Clamp01(k) * (p.Length - 1);
        int i = Mathf.Min(Mathf.FloorToInt(f), p.Length - 2);
        float u = f - i;
        Vector2 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, p.Length - 1)];
        return 0.5f * ((2f * p1) + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u);
    }

    // 휘두르는 동안 트레일을 망치 머리 길 위로 움직임 (갈수록 빨라짐). 끝나면 새로 그리기만 멈추고 남은 꼬리는 저절로 사라짐
    IEnumerator Swing(Vector2[] path, float dur)
    {
        if (trail == null || path == null || path.Length == 0 || pc == null) yield break;
        dur = Mathf.Max(0.02f, dur);
        trail.emitting = false;
        trail.transform.position = HeadWorld(path[0]);
        trail.Clear();
        trail.emitting = true;
        float t = 0f;
        while (t < dur && pc != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            trail.transform.position = HeadWorld(PathPoint(path, k * k));
            yield return null;
        }
        trail.emitting = false;
    }

    // 트레일 색: 시너지 없음이면 프리팹의 회색 그대로, 과열 · 균열이면 그 색 (투명도 흐름은 그대로)
    void ApplyTrailTheme()
    {
        if (trail == null || CombatEvents.AttackFx == AttackFxTheme.Neutral) return;
        Color c = ThemeColor();
        Gradient g = trail.colorGradient;
        var ck = g.colorKeys;
        for (int i = 0; i < ck.Length; i++)
        {
            float v = Mathf.Max(ck[i].color.r, Mathf.Max(ck[i].color.g, ck[i].color.b));
            ck[i].color = new Color(c.r * v, c.g * v, c.b * v, 1f);
        }
        g.SetKeys(ck, g.alphaKeys);
        trail.colorGradient = g;
    }

    // 반구: 작게 시작해 확 퍼짐(밝게 번쩍) → 다 퍼진 뒤 디졸브로 타서 사라짐
    IEnumerator DomeBurst()
    {
        if (dome == null) yield break;
        dome.gameObject.SetActive(true);
        SetFloat(domeR, DissolveId, 0f);
        float t = 0f, dur = Mathf.Max(0.01f, domeGrowTime);
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
            dome.localScale = Vector3.one * (domeRadius * Mathf.Lerp(domeStartScale, 1f, k));
            SetFloat(domeR, BrightId, Mathf.Lerp(domeFlash, 1f, k));
            yield return null;
        }
        dome.localScale = Vector3.one * domeRadius;
        t = 0f; dur = Mathf.Max(0.01f, domeFadeTime);
        while (t < dur)
        {
            t += Time.deltaTime;
            SetFloat(domeR, DissolveId, Mathf.Clamp01(t / dur));
            yield return null;
        }
        dome.gameObject.SetActive(false);
    }

    // ── 피해 ──
    void HitDome(Vector3 ground, float kx, float ky)
    {
        // 반구 = 원 범위 중 바닥 위쪽 (바닥보다 1칸 넘게 아래 있는 적은 제외)
        Deal(Physics2D.OverlapCircleAll(ground, domeRadius, enemyMask), kx, ky, ground.x, "HammerQuake_Dome", ground.y - 1f);
    }

    void Deal(Collider2D[] cols, float kx, float ky, float originX, string tag, float minY)
    {
        float scale = skill != null ? skill.damageScale : 1f;
        float atk = stats != null ? stats.Atk : Skill.WeaponRefAtk;
        int dmg = Mathf.Max(1, Mathf.RoundToInt(atk * damageRatio * scale));   // [2026-12-03] 공격력의 150%
        var seen = new HashSet<Health>();
        bool first = true;
        foreach (var col in cols)
        {
            if (col == null || Hitbox.IsHitboxCollider(col)) continue;
            Health h = col.GetComponent<Health>();
            if (h == null) h = col.GetComponentInParent<Health>();
            if (h == null || h.IsDead || !h.gameObject.activeInHierarchy || !seen.Add(h)) continue;
            if (col.bounds.center.y < minY) continue;
            int dir = col.bounds.center.x >= originX ? 1 : -1;   // 중심에서 바깥으로 밀어냄
            if (Hitbox.DealDirectHit(h, dmg, stats, dir, kx, ky, col.bounds.center, first ? hitSfx : null, null, tag, true))
                first = false;
        }
    }

    // ── 색 ──
    static Color ThemeColor()
    {
        switch (CombatEvents.AttackFx)
        {
            case AttackFxTheme.Overheat: return AugmentFx.KwColor(AugmentKeyword.Overheat);
            case AttackFxTheme.Fracture: return AugmentFx.KwColor(AugmentKeyword.Fracture);
            default: return new Color(0.82f, 0.84f, 0.9f, 1f);
        }
    }

    // 시너지 없음이면 재질 색(회색) 그대로. 과열 · 균열이면 재질의 HDR 밝기는 두고 색상만 그 색으로
    void ApplyTheme(Renderer r)
    {
        if (r == null || CombatEvents.AttackFx == AttackFxTheme.Neutral) return;
        Material m = r.sharedMaterial;
        if (m == null) return;
        Color kw = ThemeColor();
        float kmax = Mathf.Max(0.01f, Mathf.Max(kw.r, Mathf.Max(kw.g, kw.b)));
        if (mpb == null) mpb = new MaterialPropertyBlock();
        r.GetPropertyBlock(mpb);
        foreach (int id in new[] { TintId, FresnelId, OverlayId, EdgeId })
        {
            if (!m.HasProperty(id)) continue;
            Color c = m.GetColor(id);
            float inten = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            mpb.SetColor(id, new Color(kw.r / kmax * inten, kw.g / kmax * inten, kw.b / kmax * inten, c.a));
        }
        r.SetPropertyBlock(mpb);
    }

    void SetFloat(Renderer r, int id, float v)
    {
        if (r == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        r.GetPropertyBlock(mpb);
        mpb.SetFloat(id, v);
        r.SetPropertyBlock(mpb);
    }

    // ── 모션 (검 난무와 같은 방식: 컨트롤러는 안 건드리고 위에 덮어 재생) ──
    void PlayClip(AnimationClip clip)
    {
        if (clip == null || pc == null) return;
        var an = pc.GetComponentInChildren<Animator>();
        if (an == null) return;
        if (!animGraph.IsValid())
        {
            animGraph = PlayableGraph.Create("HammerQuakeSkillAnim");
            animGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            animOut = AnimationPlayableOutput.Create(animGraph, "SkillAnim", an);
        }
        if (animPlay.IsValid()) animPlay.Destroy();
        animPlay = AnimationClipPlayable.Create(animGraph, clip);
        animOut.SetSourcePlayable(animPlay);
        animGraph.Play();
    }

    void Finish()
    {
        if (animGraph.IsValid()) animGraph.Destroy();   // 걷어내면 원래 Animator 컨트롤러로 복귀
        if (pc != null && locked) { pc.ResumeControl(this); locked = false; }
    }

    // 방 이동 · 사망 등으로 도중에 꺼지거나 지워져도 조작 잠금 · 모션이 남지 않게
    void OnDisable()
    {
        if (!gameObject.scene.isLoaded) return;
        Finish();
        Destroy(gameObject);
    }

    void OnDestroy() { Finish(); }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.8f, 0.85f, 0.9f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, domeRadius);
    }
}
