using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// [2026-12-03 신규] 균열 키워드 스킬 '균열 사슬' — 소수 극딜기
//   시전 → 화면 안 적 중 가까운 순으로 최대 maxTargets(3)명의 위 · 아래에 보라색 균열 포탈이 열림
//   → 위 포탈에서 보라색 사슬 여러 줄이 튀어나와 적을 관통해 아래 포탈로 들어가 고정
//   → 균열 기본 검 공격 이펙트로 totalHits(30)번 벰. 총 피해 = 기본 검 공격 basicAttacksWorth(15)대 분
//      대상이 1명이면 30타 전부, 2명이면 15타씩, 3명이면 10타씩 (도중에 죽으면 남은 타수는 살아 있는 대상에게)
//   포탈 = 궁수 도탄 포탈(FX_PortalCrack) 복사 · 보라색(FX_FracturePortal) / 사슬 = 보스 사슬 재질 복사 · 보라색(FX_FractureChain)
//   Skill 프리팹(Skill 컴포넌트와 같은 오브젝트)에 붙여서 사용. 플레이어는 스킬 동안 자유롭게 움직일 수 있음.
[RequireComponent(typeof(Skill))]
public class FractureChainSkill : MonoBehaviour, ISkillMaxDamage
{
    [Header("대상")]
    [Tooltip("한 번에 묶는 적 수 (플레이어와 가까운 순)")]
    public int maxTargets = 3;
    [Tooltip("화면 가장자리에서 이만큼 안쪽에 있는 적만")]
    public float screenMargin = 0.3f;

    [Header("시간")]
    [Tooltip("포탈이 열리고 사슬이 나오기까지")]
    public float portalOpenTime = 0.35f;
    [Tooltip("사슬 한 줄이 위 포탈에서 아래 포탈까지 가는 시간")]
    public float chainShootTime = 0.12f;
    [Tooltip("사슬 줄 사이 시간 차")]
    public float chainStagger = 0.04f;
    [Tooltip("사슬이 다 꽂힌 뒤 첫 타까지")]
    public float hitsDelay = 0.15f;
    [Tooltip("타격 간격(초). 30타 × 0.05 = 1.5초")]
    public float hitInterval = 0.05f;
    [Tooltip("마지막 타 뒤 사슬 · 포탈이 사라지는 시간")]
    public float endTime = 0.35f;

    [Header("피해 — 총 피해 = 기본 검 공격 basicAttacksWorth 대 분을 totalHits 번에 나눠 줌")]
    public int totalHits = 30;
    public float basicAttacksWorth = 15f;
    [Tooltip("기본 검 공격 1대 = 공격력 × 이 값 (검 WeaponData 의 damageMultiplier 와 같게)")]
    public float swordMultiplier = 1.3f;

    [Header("포탈 — FX_FracturePortal (궁수 도탄 포탈 복사 · 보라)")]
    public GameObject portalPrefab;
    public float portalScale = 0.6f;
    [Tooltip("적 몸 위 · 아래 끝에서 포탈까지 거리")]
    public float portalGap = 1.2f;
    [Tooltip("포탈 애니메이션 배속 / 이 시점(원래 속도 기준 초)에서 열린 채 멈춤 / 전체 길이")]
    public float portalAnimSpeed = 3f;
    public float portalHoldAt = 2.4f;
    public float portalAnimLength = 3.5f;

    [Header("사슬 — FX_FractureChain (보스 사슬 재질 복사 · 보라)")]
    public GameObject chainPrefab;
    public int chainsPerTarget = 4;
    [Tooltip("사슬들이 포탈에서 좌우로 퍼지는 폭")]
    public float chainSpread = 0.9f;
    public float chainWidth = 0.2f;

    [Header("참격 — 균열 기본 검 공격 이펙트 (FX_Sword_Slash01~03_Fracture) 를 번갈아")]
    public GameObject[] slashPrefabs = new GameObject[0];
    [Tooltip("참격 그림 크기 (가로 · 세로 중 큰 쪽, 월드 단위)")]
    public float slashSize = 4.5f;   // [2026-12-03] 3 → 4.5
    [Tooltip("[2026-12-03] 켜면 초승달 바깥쪽 날(외곽선)의 한 점이 적에게 닿게 놓음. 끄면 예전처럼 그림 한가운데가 적 중심")]
    public bool slashOnOuterEdge = true;
    [Tooltip("바깥 날 중 어느 구간의 점을 적에게 맞출지 (0 = 가는 끝, 1 = 굵은 끝). 이 사이에서 무작위")]
    public Vector2 slashContactRange = new Vector2(0.35f, 0.85f);
    [Tooltip("참격 위치가 적 중심에서 흩어지는 정도")]
    public float slashJitter = 0.35f;
    public float slashLifetime = 0.7f;

    [Header("소리")]
    public AudioClip bindSfx;
    [Range(0f, 1f)] public float bindSfxVolume = 0.7f;   // [2026-12-03] 사슬 소리 크기 (0.4 → 0.7, 선명하게)
    [Tooltip("[2026-12-03] 사슬 소리를 몇 번 낼지 (최대 2번으로 제한)")]
    public int bindSfxCount = 2;
    public float bindSfxGap = 0.2f;            // 소리 사이 간격(초)
    public float bindSfxPitchJitter = 0.15f;   // 낼 때마다 음높이를 이만큼 무작위로 다르게

    // [2026-12-03] 사슬 소리: 음높이를 조금씩 바꿔 bindSfxCount 번
    IEnumerator BindSfxRoutine()
    {
        int n = Mathf.Clamp(bindSfxCount, 1, 2);
        for (int i = 0; i < n; i++)
        {
            SkillSfx.Play(bindSfx, bindSfxVolume, bindSfxPitchJitter);
            if (i < n - 1) yield return new WaitForSeconds(bindSfxGap);
        }
    }
    public AudioClip hitSfx;
    [Range(0f, 1f)] public float hitSfxVolume = 0.6f;   // [2026-12-03] 타격 소리 크기 (측정 음량 기준으로 맞춤)
    [Tooltip("타격음은 이 타수마다 한 번 (30타 전부 내면 시끄러움)")]
    public int hitSfxEvery = 3;

    public int MaxDamage(Stats caster) => PerHit(caster, 1f) * Mathf.Max(1, totalHits);

    int PerHit(Stats caster, float scale)
    {
        float atk = caster != null ? caster.Atk : Skill.WeaponRefAtk;
        return Mathf.Max(1, Mathf.RoundToInt(atk * swordMultiplier * basicAttacksWorth / Mathf.Max(1, totalHits) * scale));
    }

    class Target
    {
        public Health h; public Enemy e; public Rigidbody2D rb; public Collider2D col; public bool boss;
        public float savedGravity; public bool bound; public Vector3 holdPos;
        public float half;                                   // 몸 높이의 절반
        public GameObject top, bottom;                       // 포탈
        public readonly List<LineRenderer> chains = new List<LineRenderer>();
        public readonly List<float> grow = new List<float>();   // 사슬마다 0~1 (위 → 아래로 뻗은 정도)
        public bool Alive => h != null && !h.IsDead && h.gameObject.activeInHierarchy;
    }

    readonly List<Target> targets = new List<Target>();
    PlayerController pc; Stats stats; Camera cam; int enemyMask;
    bool closing; float fade;   // fade 0~1: 사슬 디졸브
    int slashIndex;
    MaterialPropertyBlock block;
    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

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
        stats = pc.GetComponent<Stats>();
        enemyMask = LayerMask.GetMask("Enemy", "BossBody");
        cam = PickCamera();
        StartCoroutine(Run());
    }

    Vector3 Center(Target t) => t.col != null ? t.col.bounds.center : t.h.transform.position;
    Vector3 TopPos(Target t) => Center(t) + Vector3.up * (t.half + portalGap);
    Vector3 BottomPos(Target t) => Center(t) - Vector3.up * (t.half + portalGap);

    IEnumerator Run()
    {
        // ── 대상: 화면 안 적 중 가까운 순으로 maxTargets 명 ──
        var found = OnScreenEnemies();
        Vector3 me = pc.transform.position;
        found.Sort((a, b) => (a.transform.position - me).sqrMagnitude.CompareTo((b.transform.position - me).sqrMagnitude));
        for (int i = 0; i < found.Count && targets.Count < Mathf.Max(1, maxTargets); i++)
        {
            Health h = found[i];
            var t = new Target { h = h, e = h.GetComponent<Enemy>(), rb = h.GetComponent<Rigidbody2D>(), boss = h.GetComponent<BossController>() != null };
            t.col = h.GetComponent<Collider2D>(); if (t.col == null) t.col = h.GetComponentInChildren<Collider2D>();
            t.half = t.col != null ? t.col.bounds.extents.y : 1f;
            targets.Add(t);
        }
        if (targets.Count == 0) { Destroy(gameObject); yield break; }

        // ── 포탈: 적의 위 · 아래 (위 포탈은 아래를, 아래 포탈은 위를 봄) ──
        foreach (var t in targets)
        {
            t.top = SpawnPortal(TopPos(t), -90f);
            t.bottom = SpawnPortal(BottomPos(t), 90f);
        }
        yield return new WaitForSeconds(portalOpenTime);

        // ── 사슬: 위 포탈 → 적 관통 → 아래 포탈, 고정 ──
        int n = Mathf.Max(1, chainsPerTarget);
        float shootAll = chainShootTime + chainStagger * (n - 1);
        float holdFor = shootAll + hitsDelay + hitInterval * totalHits + 0.2f;
        if (bindSfx != null) StartCoroutine(BindSfxRoutine());
        foreach (var t in targets)
        {
            if (!t.Alive) continue;
            if (!t.boss && t.e != null)   // 보스는 구속하지 않음 (사슬 · 포탈이 따라다님)
            {
                t.bound = true; t.holdPos = t.h.transform.position;
                t.e.Stun(holdFor);
                if (t.rb != null) { t.savedGravity = t.rb.gravityScale; t.rb.gravityScale = 0f; t.rb.velocity = Vector2.zero; }
            }
            for (int i = 0; i < n; i++)
            {
                LineRenderer l = null;
                if (chainPrefab != null)
                {
                    l = Instantiate(chainPrefab).GetComponent<LineRenderer>();
                    if (l != null) { l.useWorldSpace = true; l.positionCount = 2; l.widthMultiplier = chainWidth; l.enabled = false; }
                }
                t.chains.Add(l); t.grow.Add(0f);
            }
            AugmentFx.Sparks(Center(t), AugmentFx.KwColor(AugmentKeyword.Fracture), 8, 4f, 0.35f, 4f, 0.14f);
        }
        float clock = 0f;
        while (clock < shootAll)
        {
            clock += Time.deltaTime;
            foreach (var t in targets)
                for (int i = 0; i < t.grow.Count; i++)
                    t.grow[i] = Mathf.Clamp01((clock - chainStagger * i) / Mathf.Max(0.01f, chainShootTime));
            yield return null;
        }
        foreach (var t in targets) for (int i = 0; i < t.grow.Count; i++) t.grow[i] = 1f;
        yield return new WaitForSeconds(hitsDelay);

        // ── 연타: 살아 있는 대상에게 돌아가며 한 타씩 ──
        int dmg = PerHit(stats, DamageScale());
        // [2026-12-03] 대상마다 totalHits 번 — 예전엔 30타를 대상끼리 나눠 가져서 2명이면 15타씩만 베였음
        var alive = new List<Target>();
        for (int k = 0; k < totalHits; k++)
        {
            alive.Clear();
            foreach (var t in targets) if (t.Alive) alive.Add(t);
            if (alive.Count == 0) break;
            AudioClip sfx = hitSfxEvery <= 1 || k % hitSfxEvery == 0 ? hitSfx : null;
            if (sfx != null) SkillSfx.Play(sfx, hitSfxVolume, 0.05f);   // [2026-12-03] 크기 조절하려고 직접 재생
            CombatEvents.HitFxOverride = AttackFxTheme.Fracture;   // [2026-12-03] 피격 이펙트를 균열 색으로
            try {
            for (int a = 0; a < alive.Count; a++)
            {
                Target who = alive[a];
                Vector3 c = Center(who);
                // 소리 · 화면 흔들림은 한 바퀴에 한 번만 (대상 수만큼 겹치지 않게)
                Hitbox.DealDirectHit(who.h, dmg, stats, c.x >= pc.transform.position.x ? 1 : -1, 0f, 0f, c, null, null, "FractureChains", true, a == 0 && k == totalHits - 1);
                SpawnSlash(c);
            }
            } finally { CombatEvents.HitFxOverride = null; }
            yield return new WaitForSeconds(hitInterval);
        }

        // ── 끝: 사슬은 디졸브로, 포탈은 닫히는 애니메이션으로 ──
        closing = true;
        foreach (var t in targets) { Release(t); ClosePortal(t.top); ClosePortal(t.bottom); t.top = t.bottom = null; }
        float e = 0f;
        while (e < endTime) { e += Time.deltaTime; fade = Mathf.Clamp01(e / Mathf.Max(0.01f, endTime)); yield return null; }
        Destroy(gameObject);
    }

    float DamageScale()
    {
        Skill sk = GetComponent<Skill>();
        return sk != null ? sk.damageScale : 1f;
    }

    // 매 프레임: 묶인 적을 제자리에 붙잡고, 포탈 · 사슬을 적 위치에 맞춤 (보스는 움직이므로 따라감)
    void LateUpdate()
    {
        if (block == null) block = new MaterialPropertyBlock();
        foreach (var t in targets)
        {
            if (t.h == null) continue;
            if (t.bound && t.Alive && t.rb != null) { t.rb.velocity = Vector2.zero; t.rb.position = t.holdPos; }
            Vector3 top = TopPos(t), bottom = BottomPos(t);
            if (t.top != null) t.top.transform.position = top;
            if (t.bottom != null) t.bottom.transform.position = bottom;
            int n = t.chains.Count;
            for (int i = 0; i < n; i++)
            {
                LineRenderer l = t.chains[i];
                if (l == null) continue;
                float g = t.grow[i];
                l.enabled = g > 0f && t.Alive;
                if (!l.enabled) continue;
                // 위에서는 좌우로 퍼져 나오고, 아래에서는 반대쪽으로 들어가서 몸을 엇갈려 관통
                float side = n > 1 ? (i / (float)(n - 1) - 0.5f) * 2f : 0f;
                Vector3 a = top + Vector3.right * side * chainSpread * 0.5f;
                Vector3 b = bottom - Vector3.right * side * chainSpread * 0.5f;
                l.SetPosition(0, a);
                l.SetPosition(1, Vector3.Lerp(a, b, g));
                l.GetPropertyBlock(block);
                block.SetFloat(DissolveId, fade);
                l.SetPropertyBlock(block);
            }
        }
    }

    GameObject SpawnPortal(Vector3 pos, float rotZ)
    {
        if (portalPrefab == null) return null;
        GameObject g = Instantiate(portalPrefab, pos, Quaternion.Euler(0f, 0f, rotZ));
        g.transform.localScale *= portalScale;
        StartCoroutine(PortalOpenHold(g));
        return g;
    }

    // 포탈: portalAnimSpeed 배속으로 열고 portalHoldAt 에서 멈춤 → closing 이 되면 이어서 재생해 닫힘 (ArcherMidBoss 도탄 포탈과 같은 방식)
    IEnumerator PortalOpenHold(GameObject g)
    {
        Animator anim = g.GetComponent<Animator>();
        foreach (var p in g.GetComponentsInChildren<ParticleSystem>()) { var m = p.main; m.simulationSpeed = portalAnimSpeed; }
        float t = 0f;
        while (g != null && !closing)
        {
            bool hold = t >= portalHoldAt;
            if (anim != null) anim.speed = hold ? 0f : portalAnimSpeed;
            if (!hold) t += Time.deltaTime * portalAnimSpeed;
            yield return null;
        }
        if (g != null && anim != null) anim.speed = portalAnimSpeed;
    }

    void ClosePortal(GameObject g)
    {
        if (g == null) return;
        Animator anim = g.GetComponent<Animator>();
        if (anim != null) anim.speed = portalAnimSpeed;
        float rest = Mathf.Max(0.1f, portalAnimLength - portalHoldAt) / Mathf.Max(0.1f, portalAnimSpeed);
        Destroy(g, rest + 0.1f);
    }

    // 균열 기본 검 공격 이펙트 하나: 1 · 2 · 3타 그림을 번갈아, 방향은 무작위
    // [2026-12-03] 닿는 자리 = 초승달 바깥쪽 날의 한 점. 참격 메쉬는 UV 의 v = 1 이 바깥 테두리, u 가 날을 따라가는 방향이라
    //   v = 1 인 점 중 u 가 slashContactRange 안에 있는 것을 하나 골라 그 점이 적 중심에 오도록 통째로 옮김
    void SpawnSlash(Vector3 c)
    {
        if (slashPrefabs == null || slashPrefabs.Length == 0) return;
        GameObject prefab = slashPrefabs[slashIndex++ % slashPrefabs.Length];
        if (prefab == null) return;
        Transform fx = Instantiate(prefab, c, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))).transform;
        if (Random.value < 0.5f) { Vector3 s = fx.localScale; s.x = -s.x; fx.localScale = s; }
        bool any = false; Bounds bb = new Bounds();
        foreach (var r in fx.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
        }
        if (any)
        {
            float size = Mathf.Max(0.01f, Mathf.Max(bb.size.x, bb.size.y));
            float k = slashSize / size;
            // 가로 · 세로만 키움 (이 이펙트의 메쉬는 루트에서 z 로 떨어져 있어 z 까지 키우면 카메라 뒤로 넘어감)
            Vector3 sc = fx.localScale; fx.localScale = new Vector3(sc.x * k, sc.y * k, sc.z);
            Vector2 j = Random.insideUnitCircle * slashJitter;
            Vector3 contact;
            if (slashOnOuterEdge && OuterEdgePoint(fx, out contact))
                fx.position += new Vector3(c.x + j.x - contact.x, c.y + j.y - contact.y, 0f);
            else
            {
                Vector3 root = fx.position;
                Vector3 center = root + (bb.center - root) * k;
                fx.position += new Vector3(c.x + j.x - center.x, c.y + j.y - center.y, 0f);
            }
        }
        Destroy(fx.gameObject, slashLifetime);
    }

    // 메쉬마다 바깥 날의 점 목록(메쉬 좌표)을 한 번만 뽑아 둠
    static readonly Dictionary<Mesh, List<Vector3>> edgeCache = new Dictionary<Mesh, List<Vector3>>();

    bool OuterEdgePoint(Transform fx, out Vector3 world)
    {
        world = Vector3.zero;
        MeshFilter pick = null;
        foreach (var mf in fx.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            if (pick == null) pick = mf;
            if (mf.name.EndsWith("top")) { pick = mf; break; }   // 칼날 본체(…_top)
        }
        if (pick == null) return false;
        Mesh m = pick.sharedMesh;
        List<Vector3> pts;
        if (!edgeCache.TryGetValue(m, out pts))
        {
            pts = new List<Vector3>();
            if (m.isReadable)
            {
                Vector3[] v = m.vertices; Vector2[] uv = m.uv;
                float lo = Mathf.Min(slashContactRange.x, slashContactRange.y), hi = Mathf.Max(slashContactRange.x, slashContactRange.y);
                for (int i = 0; i < v.Length && i < uv.Length; i++)
                    if (uv[i].y > 0.95f && uv[i].x >= lo && uv[i].x <= hi) pts.Add(v[i]);
            }
            edgeCache[m] = pts;
        }
        if (pts.Count == 0) return false;
        world = pick.transform.TransformPoint(pts[Random.Range(0, pts.Count)]);
        return true;
    }

    void Release(Target t)
    {
        if (!t.bound) return;
        t.bound = false;
        if (t.rb != null) t.rb.gravityScale = t.savedGravity;
    }

    void OnDestroy()
    {
        foreach (var t in targets)
        {
            Release(t);
            foreach (var l in t.chains) if (l != null) Destroy(l.gameObject);
            if (t.top != null) Destroy(t.top);
            if (t.bottom != null) Destroy(t.bottom);
        }
    }

    // ── 화면 안 적 찾기 (JudgementScaleSkill 과 같은 방식) ──
    Camera PickCamera()
    {
        Camera best = null; float bestArea = 0f;
        float z = pc.transform.position.z;
        foreach (var c in Camera.allCameras)
        {
            if (c == null || !c.isActiveAndEnabled || (c.cullingMask & enemyMask) == 0) continue;
            Vector3 a = OnPlane(c, Vector2.zero, z), b = OnPlane(c, Vector2.one, z);
            float area = Mathf.Abs((b.x - a.x) * (b.y - a.y));
            if (area > bestArea) { bestArea = area; best = c; }
        }
        return best != null ? best : Camera.main;
    }

    static Vector3 OnPlane(Camera c, Vector2 vp, float z)
    {
        Ray r = c.ViewportPointToRay(new Vector3(vp.x, vp.y, 0f));
        float t = Mathf.Abs(r.direction.z) < 1e-5f ? 0f : (z - r.origin.z) / r.direction.z;
        return r.origin + r.direction * t;
    }

    List<Health> OnScreenEnemies()
    {
        var result = new List<Health>();
        if (cam == null) return result;
        float z = pc.transform.position.z;
        Vector3 a = OnPlane(cam, Vector2.zero, z), b = OnPlane(cam, Vector2.one, z);
        Vector2 min = new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y)) + Vector2.one * screenMargin;
        Vector2 max = new Vector2(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)) - Vector2.one * screenMargin;
        var seen = new HashSet<Health>();
        foreach (var col in Physics2D.OverlapAreaAll(min, max, enemyMask))
        {
            if (col == null || Hitbox.IsHitboxCollider(col)) continue;
            Health h = col.GetComponent<Health>();
            if (h == null) h = col.GetComponentInParent<Health>();
            if (h == null || h.IsDead || !h.gameObject.activeInHierarchy || !seen.Add(h)) continue;
            result.Add(h);
        }
        return result;
    }
}
