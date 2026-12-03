using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// [2026-11-28] 과열 스킬 '불씨 핵': 플레이어를 천천히 따라다니는 불 구체를 소환한다.
//   구체 반경 안의 적에게 tickInterval(기본 1초)마다 아주 약한 피해 + 과열 스택을 쌓는다.
//   실제 피해는 쌓인 과열(스택당 초당 공격력 4%)이 내는 구조 — 구체 피해는 일부러 약하게 둠.
//   Skill 프리팹(Skill 컴포넌트와 같은 오브젝트)에 붙여서 사용. 보호막 · 분신 스킬과 같은 방식.
//
// 구체 겉모습 = orbPrefab (기본 1.Prefab/Effect/VFX/Skill/FX_EmberCore). 자식 이름으로 찾는 부품:
//   range  : 범위 표시 묶음. 스크립트가 크기를 반경 × 2 로 맞춤 (안의 파티클은 크기 1 = 지름 1 기준)
//   range_sphere : (range 안) 3D 구 — 지름 1, 가장자리 빛(프레넬, HDR 주황)으로 피해 범위 경계를 보여 줌 [2026-11-28]
//   field_embers : (range 안) 반경 안에서 불씨가 나타났다 사라짐. 피해가 들어갈 때 tickEmberBurst 개 더 뿌림 [2026-11-28]
//   pulse  : (range 안, 지금은 꺼 둠) 피해가 들어갈 때마다 한 번씩 퍼지는 고리 — 켜 두면 스크립트가 Emit(1)
//   그 밖의 파티클은 자유롭게 고치거나 더해도 됨
// [2026-11-28] 등장 · 사라짐 = AdditiveFlow 재질의 디졸브(_DissolveAmount) + 왜곡(_DistortStrength) 을 함께 움직임
//   (디졸브 · 왜곡 무늬 = 재질의 _DissolveTex · _DistortTex, 기본 T_FireTile_Noise = 불 그물 텍스처의 흑백판)
[RequireComponent(typeof(Skill))]
public class EmberCoreSkill : MonoBehaviour, ISkillMaxDamage
{
    [Header("구체")]
    [Tooltip("불 구체 프리팹 (FX_EmberCore)")]
    public GameObject orbPrefab;
    [Tooltip("유지 시간(초)")]
    public float duration = 8f;

    [Header("피해 · 과열")]
    [Tooltip("피해 · 과열이 들어가는 반경 (구체 중심 기준)")]
    public float radius = 2.2f;
    [Tooltip("피해 간격(초)")]
    public float tickInterval = 1f;
    [Tooltip("한 번에 주는 피해 — 공격력 20 기준 값, 실제는 × (현재 공격력 / 20)")]
    public int tickDamage = 3;
    [Tooltip("한 번에 쌓는 과열 스택")]
    public int overheatPerTick = 1;
    [Tooltip("소환하자마자 첫 피해를 줄지 (끄면 tickInterval 뒤에 첫 피해)")]
    public bool tickOnSpawn = false;

    [Header("따라오기")]
    [Tooltip("플레이어 기준 위치. X 는 바라보는 방향의 반대(등 뒤)로 자동 반전")]
    public Vector2 followOffset = new Vector2(-0.7f, 1.6f);
    [Tooltip("따라오는 반응 시간(초) — 클수록 느긋하게 따라옴")]
    public float followSmoothTime = 0.6f;
    [Tooltip("따라오는 최대 속도 (초당) — 대시하면 이 속도로 뒤쫓아 옴")]
    public float followMaxSpeed = 4f;
    [Tooltip("위아래 둥실거림 높이 / 속도")]
    public float bobHeight = 0.08f;
    public float bobSpeed = 2f;

    [Header("등장 · 사라짐 — 불 무늬 디졸브 + 왜곡 [2026-11-28]")]
    [Tooltip("등장 시간(초): 디졸브 1 → 0 (타오르며 나타남)")]
    public float appearTime = 0.5f;
    [Tooltip("사라짐 시간(초): 디졸브 0 → 1 (타서 사라짐)")]
    public float vanishTime = 0.6f;
    [Tooltip("등장 · 사라짐 중 가장 셀 때의 왜곡 세기 (재질 기본값 → 이 값)")]
    public float transitionDistort = 0.25f;
    [Tooltip("등장 시작 크기 배율 → 1")]
    public float appearScaleFrom = 0.8f;
    [Tooltip("사라질 때 끝 크기 배율 (1 보다 크면 부풀며 탐)")]
    public float vanishScaleTo = 1.15f;
    [Tooltip("[2026-11-28] 등장 · 사라짐 때 투명도도 같이 (페이드 인 · 아웃)")]
    public bool alphaFade = true;

    [Header("연출")]
    [Tooltip("범위 고리(range) 보이기")]
    public bool showRange = true;
    [Tooltip("피해가 들어갈 때 반경 안 불씨(field_embers)를 이만큼 더 뿌림 [2026-11-28]")]
    public int tickEmberBurst = 10;
    [Tooltip("피해가 들어간 적에게 작은 불씨 튀김")]
    public bool hitSparks = true;
    [ColorUsage(true, true)] public Color sparkColor = new Color(0.91f, 0.33f, 0.16f, 1f);
    [Tooltip("피해가 들어갈 때 소리 (비우면 없음)")]
    public AudioClip tickSfx;
    [Range(0f, 1f)] public float tickSfxVolume = 0.25f;
    [Tooltip("소환 소리 (비우면 없음)")]
    public AudioClip summonSfx;
    [Range(0f, 1f)] public float summonSfxVolume = 0.5f;

    [Header("디버그")]
    public bool drawDebug = true;   // Scene 뷰에 반경 표시

    /// <summary>지금 떠 있는 불씨 핵 (다시 시전하면 새로 만들지 않고 시간만 되돌림)</summary>
    static EmberCoreSkill active;

    /// <summary>설명 창 최대 피해량 = 피해 횟수 × 1회 피해 (과열 피해는 따로)</summary>
    public int MaxDamage(Stats caster)
    {
        int ticks = Mathf.Max(1, Mathf.FloorToInt(duration / Mathf.Max(0.05f, tickInterval)) + (tickOnSpawn ? 1 : 0));
        return ticks * Skill.ScaleByAtk(tickDamage, caster);
    }

    PlayerController pc;
    Stats stats;
    Transform orb, range;
    ParticleSystem pulse, fieldEmbers;
    Renderer[] fadeRenderers;           // [2026-11-28] 디졸브 · 왜곡을 줄 렌더러
    float[] baseDistort, baseBright;
    MaterialPropertyBlock mpb;
    Vector3 vel;
    float timeLeft;
    int enemyMask;

    void Awake()
    {
        var skill = GetComponent<Skill>();
        if (skill != null) skill.lifetime = 0f;   // 끝나면 직접 지움
    }

    void Start()
    {
        if (!WasLaunched()) return;               // 씬에 놓아 둔 건 발동 안 함
        pc = FindObjectOfType<PlayerController>();
        if (pc == null || orbPrefab == null) { Destroy(gameObject); return; }

        // 이미 떠 있으면 시간만 처음으로
        if (active != null && active != this && active.orb != null && active.isActiveAndEnabled)   // [2026-11-28] 꺼진(맡겨 둔) 핵은 무시
        {
            active.timeLeft = Mathf.Max(active.timeLeft, active.duration);
            SkillSfx.Play(summonSfx, summonSfxVolume, 0.05f);
            Destroy(gameObject);
            return;
        }
        active = this;

        stats = pc.GetComponent<Stats>();
        enemyMask = LayerMask.GetMask("Enemy", "BossBody");
        StartCoroutine(Run());
    }

    void OnDestroy()
    {
        if (active == this) active = null;
        if (orb != null) Destroy(orb.gameObject);
    }

    // [2026-11-28] 중간 보스 방에 들어갈 때 RoomManager 가 원래 방의 소환물(씬 루트 오브젝트)을 SetActive(false) 로 맡겨 둔다.
    //   꺼지면 코루틴이 멈춘 채 active 로 남아서, 중간 보스 방에서 다시 써도 '이미 떠 있음'으로 처리돼 안 보였음.
    //   → 꺼지는 순간 불씨 핵을 정리 (돌아왔을 때 멈춘 구체가 남아 있지도 않게)
    void OnDisable()
    {
        if (active == this) active = null;
        if (!gameObject.scene.isLoaded) return;   // 씬을 닫는 중이면 그대로 둠
        if (orb != null) Destroy(orb.gameObject);
        Destroy(gameObject);
    }

    IEnumerator Run()
    {
        // 생성 (플레이어에 붙이지 않음 — 따로 떠서 천천히 따라옴)
        Vector3 start = TargetPos(0f);
        orb = Instantiate(orbPrefab, start, orbPrefab.transform.rotation).transform;
        Vector3 baseScale = orb.localScale;
        range = orb.Find("range");
        if (range != null)
        {
            range.gameObject.SetActive(showRange);
            var p = range.Find("pulse");
            if (p != null && p.gameObject.activeSelf) pulse = p.GetComponent<ParticleSystem>();
            var f = range.Find("field_embers");   // [2026-11-28]
            if (f != null) fieldEmbers = f.GetComponent<ParticleSystem>();
        }
        CacheFade();   // [2026-11-28]
        SetFade(1f, alphaFade ? 0f : 1f);
        SkillSfx.Play(summonSfx, summonSfxVolume, 0.05f);

        timeLeft = duration;
        float tick = tickOnSpawn ? 0f : tickInterval;
        float t = 0f;

        while (timeLeft > 0f)
        {
            if (pc == null) break;
            float dt = Time.deltaTime;
            t += dt;
            timeLeft -= dt;

            // [2026-11-28] 등장: 디졸브 1 → 0 + 왜곡 세게 → 기본, 크기 appearScaleFrom → 1
            float grow = appearTime > 0f ? Mathf.Clamp01(t / appearTime) : 1f;
            if (grow < 1f || t - dt < appearTime)
            {
                float e = 1f - (1f - grow) * (1f - grow);   // 처음엔 빨리, 끝에선 천천히
                SetFade(1f - e, alphaFade ? e : 1f);   // [2026-11-28] 투명도 0 → 1
                orb.localScale = baseScale * Mathf.Lerp(appearScaleFrom, 1f, e);
            }

            Follow(t, dt);
            SyncRange();

            tick -= dt;
            if (tick <= 0f)
            {
                tick += Mathf.Max(0.05f, tickInterval);
                DoTick();
            }
            yield return null;
        }

        // [2026-11-28] 사라짐: 불씨 방출을 멈추고, 디졸브 0 → 1 + 왜곡 세게 (불 무늬를 따라 타서 사라짐)
        if (orb != null)
        {
            foreach (var ps in orb.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Vector3 s0 = orb.localScale;
            float v = 0f;
            while (v < vanishTime && orb != null)
            {
                v += Time.deltaTime;
                if (pc != null) Follow(t += Time.deltaTime, Time.deltaTime);
                float k = Mathf.Clamp01(v / Mathf.Max(0.01f, vanishTime));
                float s = k * k * (3f - 2f * k);
                SetFade(s, alphaFade ? 1f - s : 1f);   // [2026-11-28] 투명도 1 → 0
                orb.localScale = s0 * Mathf.Lerp(1f, vanishScaleTo, k);
                yield return null;
            }
        }
        Destroy(gameObject);   // OnDestroy 에서 구체도 지움
    }

    Vector3 TargetPos(float t)
    {
        int facing = (int)Mathf.Sign(pc.transform.localScale.x);
        if (facing == 0) facing = 1;
        Vector3 off = new Vector3(followOffset.x * facing, followOffset.y + Mathf.Sin(t * bobSpeed * Mathf.PI) * bobHeight, 0f);
        return pc.transform.position + off;
    }

    void Follow(float t, float dt)
    {
        if (orb == null) return;
        Vector3 target = TargetPos(t);
        target.z = orb.position.z;
        orb.position = Vector3.SmoothDamp(orb.position, target, ref vel, Mathf.Max(0.01f, followSmoothTime), followMaxSpeed, dt);
    }

    // range 묶음 크기 = 반경 × 2 (구체 크기 변화와 상관없이 실제 반경과 일치하게)
    void SyncRange()
    {
        if (range == null || !showRange) return;
        float parent = Mathf.Max(0.001f, Mathf.Abs(orb.lossyScale.x));
        float d = radius * 2f / parent;
        range.localScale = new Vector3(d, d, d);   // [2026-11-28] z 도 같게 — 범위 구(range_sphere)가 납작해지지 않게
    }

    void DoTick()
    {
        if (orb == null) return;
        Vector3 c = orb.position;
        if (drawDebug) DrawCircle(c, radius, new Color(1f, 0.5f, 0.1f), 0.3f);

        var hits = EnemiesIn(c, radius);
        if (hits.Count > 0)
        {
            if (pulse != null && showRange) pulse.Emit(1);
            if (fieldEmbers != null && showRange && tickEmberBurst > 0) fieldEmbers.Emit(tickEmberBurst);   // [2026-11-28]
            SkillSfx.Play(tickSfx, tickSfxVolume, 0.05f);
        }

        int dmg = Dmg(tickDamage);
        foreach (var h in hits)
        {
            if (h == null || h.IsDead) continue;
            int dir = c.x <= h.transform.position.x ? 1 : -1;
            var st = AugmentRuntime.StatusOf(h);
            Vector3 at = st != null ? st.Center : h.transform.position;
            // 넉백 0 — 1초마다 밀리지 않게
            CombatEvents.HitFxOverride = AttackFxTheme.Overheat; try { Hitbox.DealDirectHit(h, dmg, stats, dir, 0f, 0f, at, null, null, "EmberCore", true, false); } finally { CombatEvents.HitFxOverride = null; }   // [2026-11-28] 화면 흔들림 없음
            if (st != null && !h.IsDead && overheatPerTick > 0) st.AddOverheat(overheatPerTick);
            if (hitSparks) AugmentFx.Sparks(at, sparkColor, 5, 2.5f, 0.3f);
        }
    }

    // 실제 피해 = 공격력 비례 × 사이버웨어 스킬 피해 배율 (분신 스킬과 같은 규칙)
    int Dmg(int baseDamage)
    {
        Skill sk = GetComponent<Skill>();
        float scale = sk != null ? sk.damageScale : 1f;
        return Mathf.Max(1, Mathf.RoundToInt(Skill.ScaleByAtk(baseDamage, stats) * scale));
    }

    List<Health> EnemiesIn(Vector3 c, float r)
    {
        var result = new List<Health>();
        var seen = new HashSet<Health>();
        foreach (var col in Physics2D.OverlapCircleAll(c, r, enemyMask))
        {
            if (col == null || Hitbox.IsHitboxCollider(col)) continue;
            Health h = col.GetComponent<Health>();
            if (h == null) h = col.GetComponentInParent<Health>();
            if (h == null || h.IsDead || !h.gameObject.activeInHierarchy || !seen.Add(h)) continue;
            result.Add(h);
        }
        return result;
    }

    // [2026-11-28] 디졸브 · 왜곡을 받을 렌더러 (AdditiveFlow 처럼 _DissolveAmount 가 있는 재질만)
    void CacheFade()
    {
        mpb = new MaterialPropertyBlock();
        var list = new List<Renderer>(); var bases = new List<float>(); var bright = new List<float>();
        foreach (var r in orb.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m == null || !m.HasProperty("_DissolveAmount")) continue;
            list.Add(r);
            bases.Add(m.HasProperty("_DistortStrength") ? m.GetFloat("_DistortStrength") : 0f);
            bright.Add(m.HasProperty("_Brightness") ? m.GetFloat("_Brightness") : 1f);
        }
        fadeRenderers = list.ToArray(); baseDistort = bases.ToArray(); baseBright = bright.ToArray();
    }

    // d = 0 → 다 보임(재질 그대로), 1 → 다 타서 사라짐. 왜곡은 d 에 비례해 transitionDistort 까지
    // [2026-11-28] alpha = 투명도 (0 ~ 1). 더하기 합성 재질이라 밝기(_Brightness)를 곱해 페이드
    void SetFade(float d, float alpha = 1f)
    {
        if (fadeRenderers == null) return;
        for (int i = 0; i < fadeRenderers.Length; i++)
        {
            var r = fadeRenderers[i];
            if (r == null) continue;
            if (d <= 0.001f && alpha >= 0.999f) { r.SetPropertyBlock(null); continue; }   // 재질 값으로 되돌림
            r.GetPropertyBlock(mpb);
            mpb.SetFloat("_DissolveAmount", d);
            mpb.SetFloat("_Brightness", baseBright[i] * Mathf.Clamp01(alpha));
            mpb.SetFloat("_DistortStrength", Mathf.Lerp(baseDistort[i], transitionDistort, Mathf.Clamp01(d * 1.5f)));
            r.SetPropertyBlock(mpb);
        }
    }

    static void DrawCircle(Vector3 c, float r, Color col, float time)
    {
        const int n = 32;
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            Debug.DrawLine(c + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1)) * r, col, time);
        }
    }

    // Skill.Launch가 호출되면 Skill 안의 casterRef(시전자)가 채워진다 → 그걸로 판단 (보호막 · 분신 스킬과 같은 방식)
    bool WasLaunched()
    {
        var skill = GetComponent<Skill>();
        var f = typeof(Skill).GetField("casterRef", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return skill != null && f != null && f.GetValue(skill) as Transform != null;
    }

    void OnDrawGizmosSelected()
    {
        if (!drawDebug) return;
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.6f);
        Vector3 c = orb != null ? orb.position : transform.position + (Vector3)followOffset;
        Gizmos.DrawWireSphere(c, radius);
    }
}
