using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// [2026-12-02] 과열 스킬 '열 방출'
//   1) 흡수: 플레이어 주변 absorbRadius 안의 적에게 피해를 주며 쌓인 과열 스택을 전부 거둬들인다.
//            [2026-12-02 수정] 반경 안 적마다 그 자리에서 불꽃(absorbFlamePrefab)이 일렁이다가 플레이어에게 날아와 흡수되며 사라짐.
//            시전할 때 플레이어 주변에 나오던 고리는 없앰
//   2) 방출: absorbTime 뒤, 거둔 스택 합계로 단계를 정해 바라보는 방향으로 검기를 날린다.
//            0스택 = 아주 작은 회색 검기 / 1단계(1~4) · 2단계(5~9) · 3단계(10~) 로 갈수록 커지고
//            색이 회색 → 플레이어 검 이펙트 색(주황)으로 바뀐다.
//   Skill 프리팹(Skill 컴포넌트와 같은 오브젝트)에 붙여서 사용. 불씨 핵 · 분신 스킬과 같은 방식.
//
// 검기 겉모습 = waveFxPrefab (기본 1.Prefab/Effect/VFX/FX_HeatReleaseWave)
//   = 검사 중간보스의 'Sword Aura' 를 통째로 복사한 프리팹. 재질도 전부 복사본(4. Art/Materials/VFX/Skill/HeatRelease/)이라
//     여기서 무엇을 바꿔도 검사 검기는 그대로다.
//   복사 재질의 색 = 플레이어 검 이펙트(FX_Sword_Slash01 의 sword_trail1_top · M_TrailGlow) 색, 왜곡 = 플레이어 검 왜곡(Distort_Flame) 값.
//   단계별 회색 ↔ 원래 색 섞기는 재질을 바꾸지 않고 렌더러마다 MaterialPropertyBlock 으로 덮어씀 (재질 파일은 그대로)
//   자식 이름으로 찾는 부품:
//     wave_distort : 지나간 자리 공간 왜곡 (색 안 입힘, 검기에서 떼어 내 따라가다 사라짐)
//     embers       : 검기 꼬리 불씨 (단계 설정의 embers 로 켜고 끔)
[RequireComponent(typeof(Skill))]
public class HeatReleaseSkill : MonoBehaviour, ISkillMaxDamage
{
    [System.Serializable]
    public class Tier
    {
        [Tooltip("이름 (확인용)")]
        public string label;
        [Tooltip("이 단계가 되는 최소 과열 스택 (거둔 합계 기준)")]
        public int minStacks;
        [Tooltip("검기 크기 배율 (1 = 검사 검기와 같은 크기)")]
        public float scale = 1f;
        [Tooltip("검기 피해 판정 반경")]
        public float hitRadius = 1f;
        [Tooltip("검기 피해 — 공격력 20 기준 값, 실제는 × (현재 공격력 / 20)")]
        public int damage = 20;
        [Tooltip("색: 0 = 회색, 1 = 플레이어 검 이펙트 색")]
        [Range(0f, 1f)] public float colorAmount = 1f;
        [Tooltip("검기 꼬리 불씨(embers) 켜기")]
        public bool embers = true;
        [Tooltip("맞혔을 때 화면 흔들림")]
        public bool shake;
    }

    [Header("흡수")]
    [Tooltip("과열을 거둬들이는 반경 (플레이어 몸 가운데 기준)")]
    public float absorbRadius = 4f;
    [Tooltip("반경 안 적에게 주는 기본 피해 — 공격력 20 기준")]
    public int absorbBaseDamage = 4;
    [Tooltip("거둔 스택 1개마다 그 적에게 더하는 피해 — 공격력 20 기준")]
    public int absorbDamagePerStack = 2;
    [Tooltip("흡수 연출 시간(초). 이 시간이 지나면 검기가 나감")]
    public float absorbTime = 0.4f;
    [Tooltip("불꽃 · 피격 불꽃(Sparks) 기준 색")]
    public Color absorbColor = new Color(1f, 0.45f, 0.12f, 1f);

    [Header("흡수 불꽃 [2026-12-02]")]
    [Tooltip("적 자리에서 나와 플레이어에게 날아오는 불꽃 (FX_HeatAbsorbFlame)")]
    public GameObject absorbFlamePrefab;   // [2026-12-02]
    [Tooltip("적 자리에서 일렁이는 시간(초). 나머지 흡수 시간 동안 날아옴")]
    public float flareTime = 0.12f;   // [2026-12-02]
    [Tooltip("불꽃 크기: 스택 0일 때 ~ flameFullStacks 이상일 때")]
    public float flameScaleMin = 0.7f;   // [2026-12-02]
    public float flameScaleMax = 1.2f;   // [2026-12-02]
    public int flameFullStacks = 10;   // [2026-12-02]
    [Tooltip("날아오는 길이 옆으로 휘는 정도 (0 = 직선)")]
    public float flameCurve = 0.6f;   // [2026-12-02]
    [Tooltip("플레이어에게 닿은 뒤 작아지며 사라지는 시간(초)")]
    public float flameVanishTime = 0.1f;   // [2026-12-02]

    [Header("검기 단계 (0스택 + 3단계)")]
    [Tooltip("거둔 과열이 0일 때 — 아주 작은 회색 검기")]
    public Tier zeroStack = new Tier { label = "0스택", minStacks = 0, scale = 0.35f, hitRadius = 0.45f, damage = 8, colorAmount = 0f, embers = false, shake = false };
    [Tooltip("minStacks 오름차순. 거둔 합계가 minStacks 이상인 것 중 가장 높은 단계를 씀")]
    public Tier[] tiers =
    {
        new Tier { label = "1단계", minStacks = 1,  scale = 0.7f, hitRadius = 0.75f, damage = 15, colorAmount = 0f,   embers = false, shake = false },
        new Tier { label = "2단계", minStacks = 5,  scale = 1.0f, hitRadius = 1.0f,  damage = 25, colorAmount = 0.5f, embers = true,  shake = false },
        new Tier { label = "3단계", minStacks = 10, scale = 1.4f, hitRadius = 1.4f,  damage = 40, colorAmount = 1f,   embers = true,  shake = true  },
    };

    [Header("검기")]
    [Tooltip("검기 프리팹 (FX_HeatReleaseWave)")]
    public GameObject waveFxPrefab;
    [Tooltip("검기가 나오는 자리 = 플레이어 발밑에서 (앞쪽 x, 위 y). 앞쪽은 바라보는 방향")]
    public Vector2 spawnOffset = new Vector2(0.9f, 1.0f);
    [Tooltip("최고 속도")]
    public float speed = 16f;
    [Tooltip("날아가는 시간(초)")]
    public float life = 0.9f;
    [Tooltip("켜면 나온 뒤 잠깐 거의 멈췄다가 확 가속 (검사 검기와 같은 타이밍 방식)")]
    public bool delayedLaunch = true;
    public float holdTime = 0.15f;
    [Range(0f, 1f)] public float holdSpeedMul = 0.1f;
    public float accelTime = 0.2f;
    [Tooltip("넉백 (가로, 세로)")]
    public float knockbackX = 4f;
    public float knockbackY = 1.5f;
    [Tooltip("켜면 벽(ground 레이어)에 닿을 때 사라짐")]
    public bool stopAtWall = true;
    [Tooltip("지나간 자리 왜곡 무늬가 흐르는 속도 (날아가는 반대 방향)")]
    public float distortFlowSpeed = 0.2f;

    [Header("색")]
    [Tooltip("회색일 때 밝기 = 원래 색의 밝기(휘도) × 이 값. 회색이 너무 하얗게 번지면 낮추기")]
    public float grayBrightness = 0.25f;
    [Tooltip("맞힌 자리 불꽃 (색은 단계 색을 따라감)")]
    public bool hitSparks = true;

    [Header("소리")]
    public AudioClip absorbSfx;
    [Range(0f, 1f)] public float absorbSfxVolume = 0.5f;
    public AudioClip releaseSfx;
    [Range(0f, 1f)] public float releaseSfxVolume = 0.5f;

    [Header("디버그")]
    public bool drawDebug = true;   // Scene 뷰에 흡수 반경 · 판정 표시

    // 색을 섞을 재질 속성 이름 (복사 재질들이 쓰는 것)
    static readonly int[] ColorIds =
    {
        Shader.PropertyToID("_MainColor"), Shader.PropertyToID("_TintColor"), Shader.PropertyToID("_EdgeColor"),
        Shader.PropertyToID("_FresnelColor"), Shader.PropertyToID("_OverlayColor"),
    };
    static readonly int NoiseSpeedId = Shader.PropertyToID("_NoiseSpeed");
    static readonly int NoiseAngleId = Shader.PropertyToID("_NoiseAngle");

    PlayerController pc;
    Stats stats;
    Skill skill;
    int enemyMask, wallMask;
    GameObject carrier;                        // 날아가는 검기
    readonly List<ParticleSystem> trails = new List<ParticleSystem>();   // 떼어 낸 왜곡 꼬리
    readonly List<GameObject> flames = new List<GameObject>();   // [2026-12-02] 날아오는 흡수 불꽃

    /// <summary>설명 창 최대 피해량 = 가장 높은 단계 검기 1회 피해 (흡수 피해는 따로)</summary>
    public int MaxDamage(Stats caster)
    {
        int best = zeroStack != null ? zeroStack.damage : 0;
        if (tiers != null) foreach (var t in tiers) if (t != null) best = Mathf.Max(best, t.damage);
        return Skill.ScaleByAtk(best, caster);
    }

    void Awake()
    {
        skill = GetComponent<Skill>();
        if (skill != null) skill.lifetime = 0f;   // 끝나면 직접 지움
    }

    void Start()
    {
        if (skill == null || !skill.Launched) return;   // 씬에 놓아 둔 건 발동 안 함
        pc = FindObjectOfType<PlayerController>();
        if (pc == null || waveFxPrefab == null) { Destroy(gameObject); return; }
        stats = pc.GetComponent<Stats>();
        enemyMask = LayerMask.GetMask("Enemy", "BossBody");
        wallMask = LayerMask.GetMask("ground");
        StartCoroutine(Run());
    }

    // 방이 바뀌며 꺼지면(중간 보스 방 입장 등) 검기 · 꼬리까지 정리 — 불씨 핵과 같은 규칙
    void OnDisable()
    {
        if (!gameObject.scene.isLoaded) return;
        Cleanup();
        Destroy(gameObject);
    }

    void OnDestroy() { Cleanup(); }

    void Cleanup()
    {
        if (carrier != null) Destroy(carrier);
        foreach (var ps in trails) if (ps != null) Destroy(ps.gameObject);
        trails.Clear();
        foreach (var f in flames) if (f != null) Destroy(f);   // [2026-12-02]
        flames.Clear();   // [2026-12-02]
    }

    IEnumerator Run()
    {
        // ── 1) 흡수 ──
        Vector3 center = PlayerCenter();
        if (drawDebug) DrawCircle(center, absorbRadius, absorbColor, absorbTime + 0.2f);
        SkillSfx.Play(absorbSfx, absorbSfxVolume, 0.05f);

        int total = 0;
        foreach (var h in EnemiesIn(center, absorbRadius))
        {
            if (h == null || h.IsDead) continue;
            var st = h.GetComponent<EnemyStatus>();
            int got = st != null ? st.TakeOverheat() : 0;   // 거둬들이면서 적의 과열은 0
            total += got;

            Vector3 at = st != null ? st.Center : h.transform.position;
            int dir = center.x <= h.transform.position.x ? 1 : -1;
            int dmg = Dmg(absorbBaseDamage + absorbDamagePerStack * got);
            Hitbox.DealDirectHit(h, dmg, stats, dir, 0f, 0f, at, null, null, "HeatRelease_Absorb", true, false);
            StartCoroutine(FlyFlame(at, got));   // [2026-12-02] 적 자리에서 불꽃이 일렁이다 플레이어에게 날아옴 (예전: 작은 불티 Fly)
        }

        float w = 0f;
        while (w < absorbTime) { w += Time.deltaTime; yield return null; }
        if (pc == null) { Destroy(gameObject); yield break; }

        // ── 2) 방출 ──
        Tier tier = PickTier(total);
        int facing = pc.transform.localScale.x < 0f ? -1 : 1;   // 방출 순간 바라보는 방향
        Vector3 from = pc.transform.position + new Vector3(spawnOffset.x * facing, spawnOffset.y, 0f);
        from.z = 0f;
        Vector2 dirV = new Vector2(facing, 0f);
        float ang = facing > 0 ? 0f : 180f;
        carrier = SpawnWaveFx(from, ang, facing < 0, tier);
        SkillSfx.Play(releaseSfx, releaseSfxVolume, 0.05f);

        yield return MoveWave(dirV, tier);

        // ── 3) 정리: 검기는 바로 지우고, 왜곡 꼬리는 더 뿌리지 않고 남은 것만 사라지게 ──
        if (carrier != null) Destroy(carrier);
        float wait = 0f;
        foreach (var ps in trails)
        {
            if (ps == null) continue;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            wait = Mathf.Max(wait, ps.main.startLifetime.constantMax + 0.1f);
        }
        float t2 = 0f;
        while (t2 < wait) { t2 += Time.deltaTime; yield return null; }
        while (flames.Exists(f => f != null)) yield return null;   // [2026-12-02] 흡수 불꽃의 남은 불씨가 다 사라질 때까지
        Destroy(gameObject);   // OnDestroy 에서 꼬리도 지움
    }

    // [2026-12-02] 흡수 불꽃 하나: 적 자리에서 세로로 일렁임(flareTime) → 곡선을 그리며 플레이어 몸 가운데로 (점점 빨라짐)
    //   → 닿으면 뿌리기를 멈추고 작아지며 사라짐. 남은 불씨(월드 공간)는 자기 수명대로 흩어진 뒤 지움
    //   불꽃 = FX_HeatAbsorbFlame: 궁수 화살비 바닥 연기 재질(복사 · 불꽃색) 단일 파티클 + 트레일 선(TrailRenderer) [2026-12-02 수정]
    //   회전 각도 = 진행 방향 (연기 알은 화면을 보므로 각도와 무관, 트레일은 지나온 길을 그대로 그림)
    IEnumerator FlyFlame(Vector3 from, int stacks)
    {
        if (absorbFlamePrefab == null) yield break;
        GameObject f = Instantiate(absorbFlamePrefab, from, Quaternion.Euler(0f, 0f, 90f));   // 처음엔 세로(위로 타오름)
        flames.Add(f);
        float s = Mathf.Lerp(flameScaleMin, flameScaleMax, Mathf.Clamp01(stacks / (float)Mathf.Max(1, flameFullStacks)));
        Vector3 baseScale = absorbFlamePrefab.transform.localScale * s;
        f.transform.localScale = baseScale;
        float total = Mathf.Max(0.05f, absorbTime) + flameVanishTime;
        KeepFlameAlive(f, total + 0.05f);
        var trail = f.GetComponent<TrailRenderer>();   // [2026-12-02]
        if (trail != null) trail.Clear();   // [2026-12-02] 생성 위치로 옮기기 전 흔적이 남지 않게

        // 1) 일렁임 — 크기 · 각도를 빠르게 흔듦
        float t = 0f;
        float seed = Random.value * 10f;
        while (t < flareTime && f != null)
        {
            t += Time.deltaTime;
            float w = Mathf.Sin((t + seed) * 45f);
            f.transform.rotation = Quaternion.Euler(0f, 0f, 90f + w * 10f);
            f.transform.localScale = baseScale * (1f + 0.15f * Mathf.Sin((t + seed) * 60f));
            yield return null;
        }

        // 2) 날아옴 — 시작점 · (휘는) 조절점 · 플레이어를 잇는 곡선 위를 u² 로 (처음엔 느리게, 끝으로 갈수록 빠르게)
        float flyTime = Mathf.Max(0.05f, absorbTime - flareTime);
        float side = Random.value < 0.5f ? -1f : 1f;
        Vector3 prev = from;
        float ang = 90f;
        t = 0f;
        while (t < flyTime && f != null && pc != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / flyTime);
            float e = u * u;
            Vector3 dest = PlayerCenter();
            Vector3 d = dest - from;
            Vector3 perp = new Vector3(-d.y, d.x, 0f).normalized;
            Vector3 ctrl = (from + dest) * 0.5f + perp * side * flameCurve * d.magnitude * 0.5f + Vector3.up * 0.4f;
            Vector3 pos = (1f - e) * (1f - e) * from + 2f * (1f - e) * e * ctrl + e * e * dest;
            pos.z = from.z;
            Vector3 v = pos - prev;
            if (v.sqrMagnitude > 0.000001f)
            {
                float target = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                ang = Mathf.LerpAngle(ang, target, 1f - Mathf.Exp(-25f * Time.deltaTime));   // 머리가 진행 방향으로 빠르게 돌아감
            }
            f.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 0f, ang));
            f.transform.localScale = baseScale;
            prev = pos;
            yield return null;
        }
        if (f == null) yield break;

        // 3) 흡수 — 더 뿌리지 않고, 플레이어 자리에서 작아지며 사라짐
        float maxLife = 0f;
        foreach (var ps in f.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            if (ps.main.simulationSpace == ParticleSystemSimulationSpace.World)
                maxLife = Mathf.Max(maxLife, ps.main.startLifetime.constantMax);
        }
        if (trail != null) { trail.emitting = false; maxLife = Mathf.Max(maxLife, trail.time); }   // [2026-12-02] 선은 더 그리지 않고 남은 꼬리만 사라지게
        float v2 = 0f;
        while (v2 < flameVanishTime && f != null)
        {
            v2 += Time.deltaTime;
            if (pc != null) f.transform.position = PlayerCenter();
            float k = 1f - Mathf.Clamp01(v2 / Mathf.Max(0.01f, flameVanishTime));
            f.transform.localScale = baseScale * k;
            yield return null;
        }
        if (f == null) yield break;
        foreach (var ps in f.GetComponentsInChildren<ParticleSystem>(true))   // 따라다니던 것(로컬 공간)은 바로 지움
            if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) ps.Clear(false);
        float w2 = 0f;
        while (w2 < maxLife && f != null) { w2 += Time.deltaTime; yield return null; }   // 흩어진 불씨 · 왜곡은 수명대로
        if (f != null) Destroy(f);
    }

    // [2026-12-02] 불꽃 프리팹의 파티클이 날아오는 동안 꺼지지 않게:
    //   한 번만 터지는 메쉬 파티클(로컬 공간) = 수명을 비행 시간만큼 늘림 (색 · 크기 변화 곡선도 그 시간에 맞춰 늘어남)
    //   계속 뿌리는 것(빛 · 왜곡) = 반복 켜기
    static void KeepFlameAlive(GameObject f, float life)
    {
        var all = f.GetComponentsInChildren<ParticleSystem>(true);
        foreach (var ps in all) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        foreach (var ps in all)
        {
            var main = ps.main;
            var em = ps.emission;
            bool continuous = em.rateOverTimeMultiplier > 0f || em.rateOverDistanceMultiplier > 0f;
            if (continuous) main.loop = true;
            else if (main.simulationSpace == ParticleSystemSimulationSpace.Local) main.startLifetime = life;
        }
        foreach (var ps in all) ps.Play(false);
    }

    Tier PickTier(int stacks)
    {
        if (stacks <= 0 || tiers == null || tiers.Length == 0) return zeroStack;
        Tier pick = null;
        foreach (var t in tiers)
            if (t != null && stacks >= t.minStacks && (pick == null || t.minStacks >= pick.minStacks)) pick = t;
        return pick ?? zeroStack;
    }

    // 검기 생성: 빈 운반체(날아가는 방향) → Flip(위아래 거울 · 단계 크기) → 프리팹. 검사 SpawnWaveFx 와 같은 구조
    GameObject SpawnWaveFx(Vector3 from, float angleDeg, bool goingLeft, Tier tier)
    {
        GameObject c = new GameObject("HeatReleaseWave");
        c.transform.SetPositionAndRotation(from, Quaternion.Euler(0f, 0f, angleDeg));
        GameObject flip = new GameObject("Flip");
        flip.transform.SetParent(c.transform, false);
        float k = Mathf.Max(0.01f, tier.scale);
        flip.transform.localScale = new Vector3(k, (goingLeft ? -1f : 1f) * k, k);   // 메쉬(SM_Crescent)는 이 크기를 그대로 따름

        GameObject fx = Instantiate(waveFxPrefab, flip.transform);
        fx.transform.localPosition = Vector3.zero;
        fx.transform.localRotation = waveFxPrefab.transform.localRotation;   // 루트 자체 회전(X -90°)을 지켜야 메쉬가 화면을 봄
        fx.transform.localScale = waveFxPrefab.transform.localScale;

        ScaleParticles(fx, k);          // 파티클은 Scaling Mode = Local 이라 부모 크기를 안 따름 → 크기를 직접 곱함
        SetEmbers(fx, tier.embers);
        ApplyColor(fx, tier.colorAmount);
        AlignViewParticles(fx, angleDeg, goingLeft);
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))   // 첫 알을 바로 (한 알짜리 메쉬 파티클)
        {
            if (ps.main.maxParticles != 1 || !ps.main.playOnAwake) continue;
            if (ps.particleCount == 0) ps.Emit(1);
        }
        SetupDistortTrail(fx, c.transform, angleDeg);
        return c;
    }

    IEnumerator MoveWave(Vector2 dir, Tier tier)
    {
        var hit = new HashSet<Health>();
        int dmg = Dmg(tier.damage);
        float lum = 0.2126f * absorbColor.r + 0.7152f * absorbColor.g + 0.0722f * absorbColor.b;
        Color sparkCol = Color.Lerp(new Color(lum, lum, lum, 1f), absorbColor, tier.colorAmount);   // 불꽃은 회색이라도 보이게 밝기 그대로
        float t = 0f;
        while (carrier != null && t < life)
        {
            float dt = Time.deltaTime;
            t += dt;
            Vector3 next = carrier.transform.position + (Vector3)(dir * SpeedAt(t) * dt);
            if (stopAtWall && HitsWall(next, tier.hitRadius * 0.3f)) break;
            carrier.transform.position = next;
            if (drawDebug) DrawCircle(next, tier.hitRadius, sparkCol, 0f);

            foreach (var h in EnemiesIn(next, tier.hitRadius))
            {
                if (!hit.Add(h)) continue;   // 같은 적에게는 한 번만
                var st = h.GetComponent<EnemyStatus>();
                Vector3 at = st != null ? st.Center : h.transform.position;
                Hitbox.DealDirectHit(h, dmg, stats, dir.x < 0f ? -1 : 1, knockbackX, knockbackY, at, null, null, "HeatRelease", true, tier.shake);
                if (hitSparks) AugmentFx.Sparks(at, sparkCol, 6, 3f, 0.3f);
            }
            yield return null;
        }
    }

    // 멈췄다 가속: holdTime 동안 느리게(× holdSpeedMul) → accelTime 동안 제곱 곡선으로 speed 까지
    float SpeedAt(float t)
    {
        if (!delayedLaunch) return speed;
        float slow = speed * Mathf.Clamp01(holdSpeedMul);
        if (t < holdTime) return slow;
        float u = accelTime > 0.0001f ? Mathf.Clamp01((t - holdTime) / accelTime) : 1f;
        return Mathf.Lerp(slow, speed, u * u);
    }

    bool HitsWall(Vector3 at, float r)
    {
        foreach (var c in Physics2D.OverlapCircleAll(at, Mathf.Max(0.05f, r), wallMask))
            if (c != null && !c.isTrigger) return true;
        return false;
    }

    void ScaleParticles(GameObject fx, float k)
    {
        if (Mathf.Approximately(k, 1f)) return;
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            if (main.startSize3D)
            {
                main.startSizeXMultiplier *= k;
                main.startSizeYMultiplier *= k;
                main.startSizeZMultiplier *= k;
            }
            else main.startSizeMultiplier *= k;
        }
    }

    void SetEmbers(GameObject fx, bool on)
    {
        var e = FindChild(fx.transform, "embers");
        if (e == null) return;
        var ps = e.GetComponent<ParticleSystem>();
        if (ps == null) return;
        var em = ps.emission;
        em.enabled = on;
        if (!on) ps.Clear(false);
    }

    // 단계 색: 렌더러마다 재질 색을 읽어 회색 ↔ 원래 색을 amount 만큼 섞어 덮어씀 (재질 파일은 안 바뀜)
    void ApplyColor(GameObject fx, float amount)
    {
        foreach (var r in fx.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name.ToLower().Contains("distort")) continue;   // 왜곡은 색이 없음
            Material m = r.sharedMaterial;
            if (m == null) continue;
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            bool any = false;
            foreach (int id in ColorIds)
            {
                if (!m.HasProperty(id)) continue;
                Color c = m.GetColor(id);
                Color o = Color.Lerp(GrayOf(c), c, amount);
                o.a = c.a;
                mpb.SetColor(id, o);
                any = true;
            }
            if (any) r.SetPropertyBlock(mpb);
        }
    }

    Color GrayOf(Color c)
    {
        float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        float v = lum * grayBrightness;
        return new Color(v, v, v, c.a);
    }

    // 지나간 자리 왜곡: '월드 공간 + 거리당 뿌림' 파티클(wave_distort)을 찾아
    //   ① 무늬를 검기 각도로 돌리고 날아가는 반대 방향으로 흐르게 (이 렌더러에만)
    //   ② 검기에서 떼어 내 따라가게 → 검기가 사라져도 남은 왜곡이 자연스럽게 사라짐
    void SetupDistortTrail(GameObject fx, Transform c, float angleDeg)
    {
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
            if (ps.emission.rateOverDistanceMultiplier <= 0f) continue;
            if (!ps.name.ToLower().Contains("distort")) continue;   // 불씨(embers)는 검기에 붙어 있게
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                var mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(NoiseAngleId, angleDeg);
                mpb.SetVector(NoiseSpeedId, new Vector4(-1f, 0f, 0f, 0f) * distortFlowSpeed);
                r.SetPropertyBlock(mpb);
            }
            ps.transform.SetParent(null, true);
            trails.Add(ps);
            StartCoroutine(FollowCarrier(ps, ps.transform.position - c.position));
        }
    }

    IEnumerator FollowCarrier(ParticleSystem ps, Vector3 offset)
    {
        while (ps != null && carrier != null)
        {
            ps.transform.position = carrier.transform.position + offset;
            yield return null;
        }
    }

    // 화면을 보는(Render Alignment = View) 파티클은 부모 회전 · 거울을 무시함 → 같은 효과를 파티클 쪽에 직접 줌
    //   (검사 SwordsmanMidBoss.AlignViewParticles 와 같은 계산 — 보스 스크립트는 건드리지 않으려고 옮겨 옴)
    void AlignViewParticles(GameObject fx, float angleDeg, bool mirrored)
    {
        float roll = Mathf.DeltaAngle(0f, mirrored ? angleDeg - 180f : angleDeg);
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r == null || r.alignment != ParticleSystemRenderSpace.View) continue;
            if (r.renderMode != ParticleSystemRenderMode.Mesh && r.renderMode != ParticleSystemRenderMode.Billboard) continue;
            var main = ps.main;
            float fr = main.flipRotation;
            if (fr > 0.001f && fr < 0.999f) continue;
            float s = fr >= 0.999f ? -1f : 1f;

            if (!main.startRotation3D)
            {
                if (mirrored) { Vector3 f = r.flip; f.x = 1f - f.x; r.flip = f; }
                float d = s * roll * Mathf.Deg2Rad;
                var sr = main.startRotation;
                if (sr.mode == ParticleSystemCurveMode.Constant)
                    main.startRotation = sr.constant - d;
                else if (sr.mode == ParticleSystemCurveMode.TwoConstants)
                    main.startRotation = new ParticleSystem.MinMaxCurve(sr.constantMin - d, sr.constantMax - d);
                continue;
            }

            if (main.startRotationX.mode != ParticleSystemCurveMode.Constant ||
                main.startRotationY.mode != ParticleSystemCurveMode.Constant ||
                main.startRotationZ.mode != ParticleSystemCurveMode.Constant) continue;
            Vector3 e = new Vector3(main.startRotationX.constant, main.startRotationY.constant, main.startRotationZ.constant) * (Mathf.Rad2Deg * s);
            Quaternion q0 = Quaternion.Euler(-e);
            Quaternion q = Quaternion.Euler(0f, 0f, roll) * q0;
            Vector3 ne = q.eulerAngles;
            ne = new Vector3(-Mathf.DeltaAngle(0f, ne.x), -Mathf.DeltaAngle(0f, ne.y), -Mathf.DeltaAngle(0f, ne.z)) * (Mathf.Deg2Rad * s);
            main.startRotationX = ne.x;
            main.startRotationY = ne.y;
            main.startRotationZ = ne.z;
            if (mirrored)
            {
                Vector3 a = Quaternion.Inverse(q0) * Vector3.right;
                Vector3 f = r.flip;
                float ax = Mathf.Abs(a.x), ay = Mathf.Abs(a.y), az = Mathf.Abs(a.z);
                if (ax >= ay && ax >= az) f.x = 1f - f.x;
                else if (ay >= az) f.y = 1f - f.y;
                else f.z = 1f - f.z;
                r.flip = f;
            }
        }
    }

    // 실제 피해 = 공격력 비례 × 사이버웨어 스킬 피해 배율 (불씨 핵과 같은 규칙)
    int Dmg(int baseDamage)
    {
        float scale = skill != null ? skill.damageScale : 1f;
        return Mathf.Max(1, Mathf.RoundToInt(Skill.ScaleByAtk(baseDamage, stats) * scale));
    }

    Vector3 PlayerCenter()
    {
        var b = AugmentFx.BodyBounds(pc);
        Vector3 c = b.size.sqrMagnitude > 0.0001f ? b.center : pc.transform.position + Vector3.up;
        c.z = 0f;
        return c;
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

    static Transform FindChild(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static void DrawCircle(Vector3 c, float r, Color col, float time)
    {
        const int N = 32;
        for (int i = 0; i < N; i++)
        {
            float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
            Debug.DrawLine(c + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1)) * r, col, time);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = absorbColor;
        Gizmos.DrawWireSphere(transform.position + Vector3.up, absorbRadius);
    }
}
