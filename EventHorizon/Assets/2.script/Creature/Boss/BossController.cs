using System.Collections;
using UnityEngine;

/// <summary>
/// 모든 보스의 공통 기반 클래스
/// 새 보스 추가 시 이 클래스를 상속받아 패턴만 구현
/// </summary>
public abstract class BossController : MonoBehaviour
{
    // ── 상태 열거형 ───────────────────────────────────────
    public enum BossState { Inactive, Cooldown, Moving, Attacking }

    [Header("[ 체력바 표시 ]")]
    [Tooltip("보스 체력바에 띄울 이름 (2026-11-18 추가). 비우면 오브젝트 이름")]
    public string displayName = "";
    /// <summary>[2026-11-18] 실제로 싸우기 시작했는지 (Activate 이후). 보스 체력바가 이때부터 보인다</summary>
    public bool HasStarted { get; private set; }
    /// <summary>[2026-11-18] 진짜로 쓰러졌는지 (부활 전 임시 사망 X)</summary>
    public bool IsDefeated { get; private set; }
    public string DisplayName => string.IsNullOrEmpty(displayName) ? name.Replace("(Clone)", "").Trim() : displayName;

    // ── 공통 인스펙터 설정 ────────────────────────────────
    [Header("[ 기본 설정 ]")]
    public float cooldownTime = 3f;
    public float moveSpeed = 4f;

    [Header("[ 페이즈 2 설정 ]")]
    public float p2CooldownTime = 1.5f;
    public float p2MoveSpeed = 6f;
    public float p2DamageMultiplier = 1.5f;

    [Header("[ 참조 ]")]
    public Animator animator;
    public SpriteRenderer spriteRenderer;
    public Transform hitboxPoint;

    [Header("[ 히트박스 프로필 ]")]
    [Tooltip("패턴별 히트박스를 자유롭게 등록. 애니메이션 이벤트에서 key로 호출")]
    public HitboxProfile[] hitboxProfiles;

    [Header("[ 사망 연출 ]")]
    [Tooltip("사망 시 생성할 이펙트 프리펩")]
    public GameObject deathEffectPrefab;
    [Tooltip("사망 시 활성화할 캔버스 (선택)")]
    public GameObject deathCanvas;
    [Tooltip("사망 연출 후 오브젝트 제거까지 대기 시간")]
    public float deathDelay = 1.5f;
    [Tooltip("[2026-12-01] 처치 순간 소리 (비우면 없음)")]
    public AudioClip deathSfx;
    [Range(0f, 1f)] public float deathSfxVolume = 0.8f;
    [Tooltip("[2026-12-01] 처치음을 이 시간(초)부터 재생 — 소리 앞의 여백을 건너뛰어 처치 순간에 바로 들리게")]
    public float deathSfxStartAt = 0.36f;

    [Header("[ 처치 집계 ]")]
    [Tooltip("죽었을 때 '보스 처치 수'에 넣을지. 중간보스는 끔 (2026-11-17 추가)")]
    public bool countAsBossKill = true;
    [Tooltip("[2026-12-02] 중간보스(countAsBossKill 꺼짐)를 쓰러뜨리면 플레이어 최대 체력의 이 비율만큼 회복 (0 = 회복 없음)")]
    [Range(0f, 1f)] public float midBossKillHeal = 1f;   // [2026-12-03] 0.3 → 1 (중간 보스 처치 시 체력 전부 회복)

    [Header("[ 재화 드랍 ]")]
    public int minCurrencyDrop = 100;
    public int maxCurrencyDrop = 130;
    // [2026-11-21 추가] 증강 파편 (증강 기획서: 스테이지 보스 6개, 중간보스 3개)
    [Tooltip("보스 처치 수에 들어가는 보스(countAsBossKill 켜짐)가 주는 증강 파편")]
    public int bossShardDrop = 6;
    [Tooltip("중간보스(countAsBossKill 꺼짐)가 주는 증강 파편")]
    public int midBossShardDrop = 3;

    // ── 공통 상태 변수 ────────────────────────────────────
    protected BossState state = BossState.Inactive;
    protected bool isPhase2 = false;

    /// <summary>이 보스가 사망 시 페이즈2로 부활하는지. false면 첫 사망이 바로 진짜 사망으로 처리됨 (보스마다 재정의)</summary>
    protected virtual bool HasPhase2 => true;

    // 실행 중인 BossLoop 코루틴 핸들 (정확한 정지용)
    Coroutine bossLoopCo;
    bool isReviving = false;  // 부활 연출 중 (이 동안 OnDie 무시)
    protected bool revived = false;
    protected bool isGrounded;
    protected int lockedDir = 1;

    // ── 컴포넌트 참조 ─────────────────────────────────────
    protected Rigidbody2D rigid;
    protected Stats stats;
    protected Health health;
    protected Transform player;

    // ── 초기화 ────────────────────────────────────────────
    protected virtual void Awake()
    {
        rigid = GetComponent<Rigidbody2D>();
        stats = GetComponent<Stats>();
        health = GetComponent<Health>();

        if (CharacterManager.Instance != null)
        {
            UpdatePlayerTarget(CharacterManager.Instance.CurrentCharacter);
            CharacterManager.Instance.OnCharacterChanged += UpdatePlayerTarget;
        }
        else
        {
            // CharacterManager 없으면 태그로 플레이어 직접 찾기
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        SetInactive();
    }

    [Header("[ 자동 활성화 ]")]
    public float activateRange = 10f; // 이 범위 안에 플레이어 들어오면 자동 활성화

    protected virtual void Update()
    {
        // 비활성 상태에서 플레이어 범위 감지 → 자동 활성화
        if (state == BossState.Inactive && player != null)
        {
            float dist = Vector2.Distance(transform.position, player.position);
            if (dist <= activateRange)
                Activate();
        }
    }

    // 퍼즈 중엔 완전 정지(이동/애니메이션) — Enemy.cs의 FixedUpdate 정지 방식과 동일
    protected virtual void FixedUpdate()
    {
        if (PauseManager.Instance != null && PauseManager.Instance.IsPaused)
        {
            // [2026-10-10 수정] 중력을 잠시 꺼서 공중에서 천천히 떨어지지 않게 (풀릴 때 원래대로)
            if (rigid != null)
            {
                if (!pauseFrozen)
                {
                    pauseFrozen = true;
                    pauseSavedVelocity = rigid.velocity;
                    pauseSavedGravity = rigid.gravityScale;
                    rigid.gravityScale = 0f;
                }
                rigid.velocity = Vector2.zero;
            }
            if (animator != null) animator.speed = 0f;
        }
        else
        {
            if (pauseFrozen && rigid != null)
            {
                pauseFrozen = false;
                rigid.gravityScale = pauseSavedGravity;
                rigid.velocity = pauseSavedVelocity;
            }
            if (animator != null) animator.speed = 1f;
        }
    }

    bool pauseFrozen = false;
    Vector2 pauseSavedVelocity;
    float pauseSavedGravity;

    // 퍼즈 중인지 — 패턴 코루틴들의 타이머가 이 값을 보고 진행을 멈춘다
    protected static bool IsWorldPaused => PauseManager.Instance != null && PauseManager.Instance.IsPaused;

    // WaitForSeconds 대체 — 퍼즈 중엔 시간이 흐르지 않는다 (실제 대기시간이 퍼즈 시간만큼 늘어남)
    protected IEnumerator PausableWait(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            if (!IsWorldPaused) t += Time.deltaTime;
            yield return null;
        }
    }

    protected virtual void OnDestroy()
    {
        if (CharacterManager.Instance != null)
            CharacterManager.Instance.OnCharacterChanged -= UpdatePlayerTarget;
    }

    void UpdatePlayerTarget(GameObject obj)
    {
        if (obj != null) player = obj.transform;
    }

    // ── 비활성 상태 ───────────────────────────────────────
    void SetInactive()
    {
        state = BossState.Inactive;
        rigid.velocity = Vector2.zero;
        OnSetInactive();
    }

    // 비활성 시 애니메이션 등 재정의 가능
    protected virtual void OnSetInactive()
    {
        if (animator == null) return;   // [2026-11-17] 스파인만 쓰는 보스(애니메이터 없음) 대비
        animator.SetBool("isIdle", true);
        animator.SetBool("isMove", false);
    }

    // ── 활성화 ────────────────────────────────────────────
    public void Activate()
    {
        // isReviving 동안은 state가 일시적으로 Inactive로 바뀌는데(부활 연출용),
        // 이때 Activate()가 다시 불리면(피격 or Update의 자동 활성화 감지) BossLoop()이 하나 더 시작되어
        // 기존 부활 코루틴이 끝나면서 시작하는 BossLoop()과 두 개가 동시에 같은 Animator를 건드리게 된다.
        // 이게 "가끔 애니메이션이 꼬인다"의 실제 원인 중 하나 — 여기서 완전히 막는다.
        if (state != BossState.Inactive || isReviving) return;
        if (IsDefeated) return;   // [2026-11-28] 각본 패배로 멈춰 선 보스가 가까이 가거나 맞아서 다시 싸우지 않게
        HasStarted = true;   // [2026-11-18] 보스 체력바 표시용
        OnActivate();
        if (bossLoopCo != null) StopCoroutine(bossLoopCo);
        bossLoopCo = StartCoroutine(BossLoop());
    }

    protected virtual void OnActivate() { }

    // ── 메인 루프 ─────────────────────────────────────────
    IEnumerator BossLoop()
    {
        while (true)
        {
            // 쿨다운 (대기)
            IsInPattern = false;   // [2026-12-01] 패턴이 밖에서 끊긴 경우 대비
            state = BossState.Cooldown;
            rigid.velocity = Vector2.zero;
            OnCooldownStart();

            float cd = isPhase2 ? p2CooldownTime : cooldownTime;
            yield return PausableWait(cd);

            // [2026-12-01] 순번 대기: 연결된 조건이 "기다려"라고 하는 동안 다음 패턴을 시작하지 않음 (최종 보스 하수인끼리 번갈아 공격)
            while (waitTurn != null && waitTurn(this)) yield return null;

            // 패턴 선택 및 실행
            int keepLast = lastPattern;   // [2026-12-01]
            int pattern = SelectPattern();
            // [2026-12-01] 쓸 수 있는 패턴만 (최종 보스 하수인). 안 되는 패턴이 나오면 직전 기록을 되돌리고 다시 고름
            for (int tries = 0; patternFilter != null && !patternFilter(pattern) && tries < 16; tries++)
            {
                lastPattern = keepLast;
                pattern = SelectPattern();
            }
            if (patternFilter != null && !patternFilter(pattern)) { lastPattern = keepLast; yield return null; continue; }
            IsInPattern = true;   // [2026-12-01]
            yield return StartCoroutine(ExecutePattern(pattern));
            IsInPattern = false;   // [2026-12-01]
        }
    }

    // 쿨다운 시작 시 (애니메이션 등)
    protected virtual void OnCooldownStart()
    {
        // 직전 패턴이 피격/타임아웃 등으로 중간에 끊겼을 경우, Animator에 소비되지 않은 트리거가
        // 남아있다가 엉뚱한 타이밍에 튀어나오는 걸 방지 — 매 쿨다운(=새 패턴 시작 전)마다 확실히 비움
        ResetAttackTriggers();
        if (animator == null) return;   // [2026-11-17] 스파인만 쓰는 보스 대비
        animator.SetBool("isIdle", true);
        animator.SetBool("isMove", false);
    }

    /// <summary> 공격/콤보용 트리거들을 전부 리셋. 보스마다 자기 트리거 이름으로 재정의 </summary>
    protected virtual void ResetAttackTriggers() { }

    // ── 하위 클래스에서 반드시 구현 ──────────────────────

    protected int lastPattern = -1; // 직전에 실행한 패턴

    /// <summary> 패턴 선택 (기본: 랜덤, 직전 패턴 반복 안 함) </summary>
    protected virtual int SelectPattern()
    {
        int count = GetPatternCount();
        if (count <= 1) return 0; // 패턴 1개면 반복 방지 불가

        int p;
        do
        {
            p = Random.Range(0, count);
        } while (p == lastPattern);

        lastPattern = p;
        return p;
    }

    /// <summary> 사용할 패턴 수 반환 </summary>
    protected abstract int GetPatternCount();

    /// <summary> 패턴 번호에 따른 실행 </summary>
    protected abstract IEnumerator ExecutePattern(int index);

    // ── 공통 유틸: 플레이어 방향으로 이동 ─────────────────
    protected IEnumerator MoveToPlayer(float stopDistance)
    {
        float spd = isPhase2 ? p2MoveSpeed : moveSpeed;

        animator.SetBool("isMove", true);
        animator.SetBool("isIdle", false);

        while (player != null)
        {
            float dist = Vector2.Distance(transform.position, player.position);
            if (dist <= stopDistance) break;

            int dir = player.position.x > transform.position.x ? 1 : -1;
            FlipTo(dir);
            rigid.velocity = new Vector2(dir * spd, rigid.velocity.y);
            yield return null;
        }

        rigid.velocity = Vector2.zero;
        animator.SetBool("isMove", false);
        animator.SetBool("isIdle", true);
    }

    // ── 히트박스 소환 (key 기반) ──────────────────────────
    protected void SpawnHitboxByKey(string key)
    {
        if (hitboxProfiles == null) return;

        HitboxProfile profile = System.Array.Find(hitboxProfiles, p => p.key == key);
        if (profile == null)
        {
            Debug.LogWarning($"[Boss] 히트박스 프로필 '{key}' 없음");
            return;
        }
        if (profile.prefab == null) return;

        Transform point = profile.point != null ? profile.point : hitboxPoint;
        if (point == null) return;

        GameObject obj = Instantiate(profile.prefab, point.position, point.rotation);
        Hitbox hb = obj.GetComponent<Hitbox>();
        if (hb != null)
        {
            hb.direction = lockedDir;

            float baseDmg = stats.Atk * profile.damageMultiplier;
            if (profile.useP2Multiplier && isPhase2)
                baseDmg *= p2DamageMultiplier;

            hb.damage = Mathf.RoundToInt(baseDmg);
            hb.attackerStats = stats;
            hb.ownerLayer = "Enemy";
        }

        // 크기 오버라이드
        if (profile.sizeOverride != Vector2.zero)
        {
            BoxCollider2D box = obj.GetComponent<BoxCollider2D>();
            if (box != null) box.size = profile.sizeOverride;
        }
    }

    // 애니메이션 이벤트에서 호출 (String 파라미터로 key 전달)
    public virtual void SpawnHitbox(string key)
    {
        SpawnHitboxByKey(key);
    }

    // ── 공통 유틸: 방향 전환 ──────────────────────────────
    // [2026-11-29] 돌기 제한 — 기본값(0 · false)이면 예전과 똑같음. 검사 중간보스가 씀
    protected float turnCooldown = 0f;   // 방향을 바꾼 뒤 이 시간(초) 동안은 다시 안 돎
    protected bool turnLocked = false;   // 켜져 있으면 돌지 않음 (패턴 중 정해진 순간에만 돌게 할 때)
    float lastTurnTime = -999f;

    protected void FlipTo(int dir) => FlipTo(dir, false);   // [2026-11-29]

    // [2026-11-29] force = true 면 위 제한을 무시하고 돎
    protected void FlipTo(int dir, bool force)
    {
        Vector3 scale = transform.localScale;
        int cur = scale.x < 0f ? -1 : 1;
        if (dir != cur && !force)
        {
            if (turnLocked) return;
            if (turnCooldown > 0f && Time.time - lastTurnTime < turnCooldown) return;
        }
        if (dir != cur) lastTurnTime = Time.time;
        scale.x = Mathf.Abs(scale.x) * dir;
        transform.localScale = scale;
        lockedDir = dir;
    }

    // ── 공통 유틸: 애니메이션 완료 감지 ───────────────────
    protected bool IsAnimFinished(string stateName)
    {
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        return info.IsName(stateName) && info.normalizedTime >= 1f;
    }

    // [2026-10-10 추가] 해당 상태가 "끝났는지" — 끝까지 재생했거나, 그 상태에 들어간 뒤 나가는 전이가 시작됐거나 이미 벗어났으면 끝.
    // 예전엔 끝까지 재생(정규화 시간 1)만 봤는데, 콤보 3타·착지·차징은 클립이 끝나기 전에 나가는 전이가 시작돼
    // 한 번도 1에 도달하지 못해서 매번 최대 대기시간(3초)을 꽉 채워 기다렸다.
    // entered: 트리거 직후 아직 상태에 들어가기 전에 "벗어남"으로 오판하지 않도록, 들어간 적이 있는지 기억하는 값.
    protected bool AnimStateDone(string stateName, ref bool entered)
    {
        AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(0);
        bool inTransition = animator.IsInTransition(0);
        bool inState = cur.IsName(stateName);
        bool goingTo = inTransition && animator.GetNextAnimatorStateInfo(0).IsName(stateName);

        if (inState || goingTo) entered = true;
        if (!entered) return false;

        if (inState && !inTransition && cur.normalizedTime >= 1f) return true; // 끝까지 재생
        if (inState && inTransition && !goingTo) return true;                  // 나가는 전이 시작
        if (!inState && !goingTo) return true;                                 // 이미 벗어남
        return false;
    }

    // 타임아웃 포함 — 애니메이션이 안 끝나도 maxWait 초 후 강제 진행
    protected IEnumerator WaitAnimFinish(string stateName, float maxWait = 3f)
    {
        float timer = 0f;
        bool entered = false;
        while (!AnimStateDone(stateName, ref entered))
        {
            if (!IsWorldPaused)
            {
                timer += Time.deltaTime;
                if (timer >= maxWait) break; // 타임아웃
            }
            yield return null;
        }
    }

    // ── 피격 ──────────────────────────────────────────────
    public virtual void OnHit(int dir)
    {
        if (isReviving) return; // 부활 연출 중엔 피격 반응/재활성화 시도 모두 무시

        if (state == BossState.Inactive)
        {
            Activate();
            return;
        }
        OnHitEffect(dir);
    }

    protected virtual void OnHitEffect(int dir)
    {
        // Attacking(콤보/차징/낙하 등) 도중에 isHit 트리거가 끼어들면, 그 공격 코루틴이
        // WaitAnimFinish 등으로 기다리던 애니메이션 상태를 Animator가 이탈해버려서
        // 코루틴의 "논리적 진행 단계"와 실제 화면의 "애니메이션 상태"가 어긋나게 된다.
        // 이게 눈에 보이는 "애니메이션 꼬임"의 가장 흔한 원인이라 — 공격 중엔 피격 연출을 생략한다
        // (데미지 자체는 Health/Stats 쪽에서 그대로 처리되므로 전투에는 영향 없음).
        if (state == BossState.Attacking) return;
        if (animator != null) animator.SetTrigger("isHit");   // [2026-11-17] 애니메이터 없음 대비
    }

    // ── 사망 / 페이즈2 부활 ───────────────────────────────
    public void OnDie()
    {
        if (isReviving) return;  // 부활 연출 중엔 사망 처리 무시

        if (HasPhase2 && !revived)
        {
            revived = true;
            isPhase2 = true;
            StartCoroutine(ReviveRoutine());
        }
        else
        {
            OnTrueDeath();
        }
    }

    protected virtual IEnumerator ReviveRoutine()
    {
        isReviving = true;
        if (bossLoopCo != null) StopCoroutine(bossLoopCo);
        state = BossState.Inactive;
        rigid.velocity = Vector2.zero;

        // 낙하기 등 패턴 중단 대비 — 물리/스프라이트 정상 복구
        rigid.simulated = true;
        if (spriteRenderer != null) spriteRenderer.enabled = true;
        animator.speed = 1f;

        animator.SetTrigger("Revive");

        // HP 전량 회복 — currentHp를 직접 대입하면 Stats.OnHpChanged가 안 불려서
        // (HP 바 UI 등 이벤트 구독자에게) 부활한 게 반영이 안 됨. Heal()을 통해서 제대로 알림.
        stats.Heal(stats.maxHp);

        yield return PausableWait(2f);

        isReviving = false;
        OnPhase2Start();
        bossLoopCo = StartCoroutine(BossLoop());
    }

    protected virtual void OnPhase2Start() { }

    /// <summary>보스가 진짜로 사망했을 때 발생 (부활 전 임시 사망 X). 보스 HP UI 등이 구독해서 정리 처리에 사용</summary>
    public event System.Action OnDied;

    /// <summary>[2026-11-28] 넣어 두면 체력이 0이 돼도 죽지 않고 이 연출을 부른다 (1S 보스: 서고의 주인이 되살아나 헤네시를 처형).
    /// CutsceneSequencer 가 보스전을 시작할 때 자기 '패배 연출'이 있으면 연결한다. 비어 있으면 원래대로 사망.</summary>
    [System.NonSerialized] public System.Action ScriptedDefeat;

    /// <summary>[2026-12-01] 최종 보스(FinalBossController)가 소환한 하수인이면 켜짐 — 죽어도 보상 · 증강 창 · 슬로우 연출 없이 사라지기만 한다</summary>
    [System.NonSerialized] public bool isSummonedMinion;

    /// <summary>[2026-12-02] 소환된 하수인이 죽을 때 사라지는 연출 (비어 있으면 원래대로 deathDelay 뒤 바로 제거). 최종 보스가 글리치로 사라지게 넣음</summary>
    [System.NonSerialized] public System.Action<BossController> minionDespawn;

    /// <summary>[2026-12-01] 비어 있지 않으면, 쿨다운이 끝난 뒤 이것이 true 를 돌려주는 동안 다음 패턴을 시작하지 않고 기다린다</summary>
    [System.NonSerialized] public System.Func<BossController, bool> waitTurn;

    /// <summary>[2026-12-01] 비어 있지 않으면 이것이 true 를 돌려주는 패턴 번호만 씀 (최종 보스 하수인: 궁수 도탄 빼기 · 검사 발도 · 검기만)</summary>
    [System.NonSerialized] public System.Func<int, bool> patternFilter;

    /// <summary>[2026-12-01] 켜져 있으면 이 보스가 쓰는 '방 왼쪽 · 오른쪽 끝'을 areaMinX ~ areaMaxX 안으로 좁힘 (중간 보스의 GetRoomBounds 가 씀)</summary>
    [System.NonSerialized] public bool hasAreaLimit;
    [System.NonSerialized] public float areaMinX, areaMaxX;

    /// <summary>[2026-12-01] 방 왼쪽 · 오른쪽 끝을 활동 범위 안으로 좁힘</summary>
    protected void ClampToArea(ref float left, ref float right)
    {
        if (!hasAreaLimit) return;
        left = Mathf.Max(left, areaMinX);
        right = Mathf.Min(right, areaMaxX);
    }

    /// <summary>[2026-12-01] 지금 패턴(접근 · 공격 포함)을 쓰는 중인지</summary>
    public bool IsInPattern { get; private set; }

    // ── [2026-12-02] 그로기 (최종 보스 성창에 맞은 하수인 등) ──
    /// <summary>[2026-12-02] 그로기 중인지 (패턴을 쓰지 않음)</summary>
    public bool IsGroggy { get; private set; }

    /// <summary>[2026-12-02] 지금 패턴을 끊고 seconds 초 동안 아무것도 하지 않음 → 끝나면 다시 패턴 순환. 다시 부르면 시간이 새로 시작</summary>
    public void Groggy(float seconds)
    {
        if (IsDefeated || isReviving || state == BossState.Inactive || seconds <= 0f) return;
        StopAllCoroutines();   // 패턴 · 패턴이 띄운 코루틴 모두 멈춤
        IsInPattern = false;
        IsGroggy = true;
        state = BossState.Attacking;   // 쉬는 동안의 기본 동작(대기 그림 · 배회)이 끼어들지 않게
        if (rigid != null) rigid.velocity = Vector2.zero;
        OnGroggyStart(seconds);
        bossLoopCo = StartCoroutine(GroggyRoutine(seconds));
    }

    IEnumerator GroggyRoutine(float seconds)
    {
        yield return PausableWait(seconds);
        IsGroggy = false;
        OnGroggyEnd();
        bossLoopCo = StartCoroutine(BossLoop());
    }

    /// <summary>[2026-12-02] 그로기 시작 — 하위에서 패턴이 남긴 것 정리 · 그로기 그림</summary>
    protected virtual void OnGroggyStart(float seconds) { }
    /// <summary>[2026-12-02] 그로기 끝</summary>
    protected virtual void OnGroggyEnd() { }

    protected virtual void OnTrueDeath()
    {
        if (isSummonedMinion) { MinionDeath(); return; }   // [2026-12-01]
        RecordMidBossDefeat();   // [2026-12-03] 최종 보스전 판정용 (중간 보스를 잡았는지)
        if (ScriptedDefeat != null) { ScriptedDefeatDeath(); return; }
        StopAllCoroutines();
        rigid.velocity = Vector2.zero;
        state = BossState.Inactive;
        IsDefeated = true;   // [2026-11-18] 보스 체력바 정리용

        // 낙하 패턴 등 스프라이트/물리를 꺼둔 상태(Pattern_Falling 등) 도중에 죽는 경우를 대비해
        // ReviveRoutine()과 동일하게 복구 — 안 그러면(HasPhase2=false인 보스는 특히) 죽었는데
        // 안 보이거나 물리가 안 움직이는 상태로 사망 연출이 진행된다.
        rigid.simulated = true;
        if (spriteRenderer != null) spriteRenderer.enabled = true;
        if (animator != null) animator.speed = 1f;   // [2026-11-17] 애니메이터 없음 대비

        OnDied?.Invoke();
        BossSfxVoice.Play(deathSfx, deathSfxVolume, deathSfxStartAt, 0f);   // [2026-12-01] 처치음

        // 보스 처치 수 집계 + 재화 드랍(일반 적보다 많이)
        // [2026-11-17] 중간보스는 보스 처치 수에 넣지 않도록 끌 수 있게 (countAsBossKill)
        if (countAsBossKill) RunManager.Instance?.RegisterBossKilled();
        else HealPlayerOnMidBossKill();   // [2026-12-02] 중간보스 처치 회복
        RunManager.Instance?.DropRandomCurrency(transform.position, minCurrencyDrop, maxCurrencyDrop);
        int shards = countAsBossKill ? bossShardDrop : midBossShardDrop;
        RunManager.Instance?.DropShards(transform.position, 1f, shards, shards);
        AugmentOfferDirector.RequestBossOffer();
        BossSlowMotion.Play(transform);   // [2026-11-22 · 11-24] 보스급 처치: 15% 속도 + 플레이어·보스 쪽 확대 → 1.2초에 걸쳐 함께 원래대로
        var bh = GetComponent<Health>();
        if (bh != null) CombatEvents.RaiseKilled(bh, transform.position);   // [2026-11-21] 증강 (처치 알림)   // [2026-11-21] 중간보스·보스 처치 → 증강 고르기 (희귀 이상)

        // 사망 이펙트
        if (deathEffectPrefab != null)
            Instantiate(deathEffectPrefab, transform.position, Quaternion.identity);

        // 사망 캔버스 활성화
        if (deathCanvas != null)
            deathCanvas.SetActive(true);

        // 딜레이 후 오브젝트 제거 (제거되면 Room이 자동으로 포탈 오픈)
        StartCoroutine(DeathRoutine());
    }

    /// <summary>[2026-12-03] 진짜 중간 보스(궁수 · 검사)가 죽으면 이번 판 기록을 남김 → 최종 보스전 하수인이 달라짐 (FinalBossController.MidBossBeaten).
    ///  소환된 하수인은 여기 오기 전에 빠짐. 기록은 새 판(RunManager.ResetRun)에 지워짐</summary>
    void RecordMidBossDefeat()
    {
        if (RunManager.Instance == null) return;
        if (this is ArcherMidBoss) RunManager.Instance.SetUpgradeLevel(BossCore.DefeatKey(BossCoreKind.Archer), 1);
        else if (this is SwordsmanMidBoss) RunManager.Instance.SetUpgradeLevel(BossCore.DefeatKey(BossCoreKind.Swordsman), 1);
    }

    // [2026-12-02] 중간보스 처치 회복 (회복 이펙트 · 소리 포함)
    void HealPlayerOnMidBossKill()
    {
        if (midBossKillHeal <= 0f || PlayerController.Instance == null) return;
        var ps = PlayerController.Instance.GetComponent<Stats>();
        if (ps == null || ps.currentHp <= 0) return;
        int amount = Mathf.Max(1, Mathf.RoundToInt(ps.maxHp * midBossKillHeal));
        ps.HealWithEffect(amount);
    }

    // [2026-11-28] 각본 패배: 보상은 똑같이 주고, 사망 이펙트 · 제거 없이 제자리에 멈춘 채 연출로 넘긴다
    void ScriptedDefeatDeath()
    {
        StopAllCoroutines();
        rigid.velocity = Vector2.zero;
        state = BossState.Inactive;
        IsDefeated = true;   // 보스 체력바 정리
        rigid.simulated = true;
        if (spriteRenderer != null) spriteRenderer.enabled = true;
        if (animator != null) animator.speed = 1f;

        OnDied?.Invoke();
        BossSfxVoice.Play(deathSfx, deathSfxVolume, deathSfxStartAt, 0f);   // [2026-12-01] 처치음 (각본 패배도 같은 소리)
        if (countAsBossKill) RunManager.Instance?.RegisterBossKilled();
        RunManager.Instance?.DropRandomCurrency(transform.position, minCurrencyDrop, maxCurrencyDrop);
        int shards = countAsBossKill ? bossShardDrop : midBossShardDrop;
        RunManager.Instance?.DropShards(transform.position, 1f, shards, shards);
        AugmentOfferDirector.RequestBossOffer();   // 이긴 보상은 처형 전에 받는다
        BossSlowMotion.Play(transform);
        var bh = GetComponent<Health>();
        if (bh != null) CombatEvents.RaiseKilled(bh, transform.position);

        var act = ScriptedDefeat;
        ScriptedDefeat = null;
        act();
    }

    // [2026-12-01] 소환된 하수인의 죽음: 보상 · 처치 수 · 증강 창 · 슬로우 없이 사망 이펙트 후 사라짐
    void MinionDeath()
    {
        StopAllCoroutines();
        rigid.velocity = Vector2.zero;
        state = BossState.Inactive;
        IsDefeated = true;
        rigid.simulated = true;
        if (spriteRenderer != null) spriteRenderer.enabled = true;
        if (animator != null) animator.speed = 1f;

        OnDied?.Invoke();
        var bh = GetComponent<Health>();
        if (bh != null) CombatEvents.RaiseKilled(bh, transform.position);   // 증강 '처치 시' 효과는 그대로

        if (deathEffectPrefab != null)
            Instantiate(deathEffectPrefab, transform.position, Quaternion.identity);
        if (minionDespawn != null) { minionDespawn(this); return; }   // [2026-12-02] 사라지는 연출이 제거까지 맡음
        StartCoroutine(DeathRoutine());
    }

    IEnumerator DeathRoutine()
    {
        yield return PausableWait(deathDelay);
        Destroy(gameObject);
    }

    // ── 착지 감지 ─────────────────────────────────────────
    protected virtual void OnCollisionEnter2D(Collision2D col)
    {
        if (((1 << col.gameObject.layer) & LayerMask.GetMask("ground", "platform")) != 0)
            isGrounded = true;
    }

    protected virtual void OnCollisionExit2D(Collision2D col)
    {
        if (((1 << col.gameObject.layer) & LayerMask.GetMask("ground", "platform")) != 0)
            isGrounded = false;
    }

    // ── 기즈모 ────────────────────────────────────────────
    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, 3f);
    }
}

/// <summary>
/// 패턴별 히트박스 설정 묶음
/// 인스펙터에서 보스마다 자유롭게 등록
/// </summary>
[System.Serializable]
public class HitboxProfile
{
    [Tooltip("애니메이션 이벤트에서 호출할 이름 (예: Combo1, Slam)")]
    public string key;

    [Tooltip("히트박스 프리펩")]
    public GameObject prefab;

    [Tooltip("소환 위치 (비우면 보스의 기본 hitboxPoint 사용)")]
    public Transform point;

    [Tooltip("데미지 배율 (1 = ATK 그대로)")]
    public float damageMultiplier = 1f;

    [Tooltip("콜라이더 크기 오버라이드 (0,0이면 프리펩 기본값)")]
    public Vector2 sizeOverride = Vector2.zero;

    [Tooltip("페이즈2 데미지 배율 적용 여부")]
    public bool useP2Multiplier = true;
}