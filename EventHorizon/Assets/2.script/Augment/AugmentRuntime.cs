using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// [2026-11-21 추가] 증강 능력을 실제로 돌리는 곳 — 키워드 8종 단계 효과 + 고유능력 59종 전부.
///   이 파일: 바탕(보유 읽기 · 피해 끼어들기 · 사건 연결 · 머리 위 표시) + 키워드 + 일반 20종
///   AugmentRuntime.Advanced.cs: 희귀 22 · 영웅 11 · 전설 6
///
/// 보유 증강은 인벤토리(Inventory.passives), 단계는 RunManager.GetAugmentLevel 에서 읽는다.
/// 전투 사건은 CombatEvents 로 듣고, 피해 계산은 CombatEvents 의 끼어들기 칸을 채운다.
/// 씬에 따로 둘 필요 없음 — 처음 필요할 때 스스로 생긴다 (이펙트 연결은 AugmentOfferDirector 칸에서 가져옴).
///
/// 연출은 기획서 '연출 기획' 부품(AugmentFx)으로만 한다. 떠오르는 글자는 피해 숫자와 회복량만.
/// 이름: 강탈 자원 = '탈취 데이터'(코드 이름 fragments), 92퍼센트의 조각 = '떠올림'(코드 이름 recall).
/// 수치는 증강 기획서 전환표·키워드 표 그대로. 기획서와 다르게 단순화한 곳은 [단순화] 로 적어 둠.
/// </summary>
public partial class AugmentRuntime : MonoBehaviour
{
    public static AugmentRuntime Instance { get; private set; }

    // ── 공용 값 (EnemyStatus 가 읽음) ──
    public static readonly Color OverheatColor = new Color(0.91f, 0.33f, 0.16f, 1f);
    /// <summary>과열 폭발 계열이 쓰는 기준 (상한 없음 · 5스택 이상)</summary>
    public const int OverheatBurst = 5;
    public static float OverheatDuration => Instance != null && Instance.Kw(AugmentKeyword.Overheat) >= AugmentRules.Stage2 ? 6f : 4f;
    public static int FractureMax => Instance != null && Instance.Kw(AugmentKeyword.Fracture) >= AugmentRules.Stage2 ? 4 : 3;
    /// <summary>[2026-11-23] 탈취 데이터 최대치 (설명 글의 %M데이터% 자리)</summary>
    public static int DataMax => SocketBase;   // [2026-12-03] 강탈 개편: 확장 소켓 기준 개수(5 · 4 · 3)로만 씀
    public const int SocketBase = 5;
    public static float FractureDuration => 6f;
    public static float PlayerAtk => Instance != null && Instance.PStats != null ? Instance.PStats.Atk : 10f;
    public static TMP_FontAsset Font => Instance != null ? Instance.font : null;
    public static Sprite KeywordIcon(AugmentKeyword k) => Instance != null && Instance.icons != null && (int)k < Instance.icons.Length ? Instance.icons[(int)k] : null;

    static Color KC(AugmentKeyword k) => AugmentFx.KwColor(k);
    static Color CPlunder => KC(AugmentKeyword.Plunder);
    static Color CCombo => KC(AugmentKeyword.Combo);
    static Color CFracture => KC(AugmentKeyword.Fracture);
    static Color CAfter => KC(AugmentKeyword.Afterimage);
    static Color CExec => KC(AugmentKeyword.Execute);
    static Color CStasis => KC(AugmentKeyword.Stasis);
    static Color COverload => KC(AugmentKeyword.Overload);
    static readonly Color HealGreen = new Color(0.45f, 1f, 0.55f, 1f);

    // ── 연결 (AugmentOfferDirector 에서) ──
    Sprite[] icons;
    TMP_FontAsset font;
    bool fxBound;

    // ── 보유 상태 ──
    readonly HashSet<string> owned = new HashSet<string>();      // 고유능력 이름
    readonly Dictionary<string, ItemData> byAbility = new Dictionary<string, ItemData>();
    readonly HashSet<ItemData> seen = new HashSet<ItemData>();
    int[] kw = new int[8];

    // ── 진행 상태 ──
    int combo; float comboTimer; int comboSinceForced;
    bool forcedCrit;
    int fragments;                         // 탈취 데이터
    // [2026-11-23] 강탈 B안 '모으고 터뜨리기': 가득 차면 방출 시작 → 방출 중에만 데이터를 씀 → 0개가 되면 다시 모으기
    bool releasing;   // [2026-12-03] 강탈 개편: '방출' = [강탈]이 PlunderReady(3)개 이상인 상태 (예전: 가득 차면 방출 → 2초마다 줄어듦)
    static readonly bool OldReleaseTrail = false;
    static readonly bool OldAfterimageSplit = false;   // [2026-12-03] 예전 잔상 5개 '잔상 연쇄' (서브 키워드가 되며 끔)   // [2026-12-03] 옛 방출 모드 연출 (등 뒤 초록 잔상) — 끔
    const int PlunderMax = 20;            // [2026-12-03] 강탈 스택 최대치
    /// <summary>[2026-12-03] [강탈]이 3개 이상 쌓여 있는 동안 회복 구(체력 구슬) 드랍 확률에 더하는 값 (0.1 = +10%p)</summary>
    public const float PlunderHealOrbBonus = 0.10f;
    public float HealOrbDropBonus => fragments >= PlunderReady ? PlunderHealOrbBonus : 0f;
    const int PlunderReady = 3;           // [2026-12-03] 이 개수 이상이면 '방출' 조건 모듈이 [강탈]을 씀
    // [2026-12-03] 강탈: 처치한 적에게서 빼앗은 능력치 (이번 판 동안 유지)
    const float StealRatio = 0.04f;
    const float StealCapAtk = 6f, StealCapDef = 4f, StealCapSpd = 0.8f;
    float stolenAtk, stolenDef, stolenSpd;
    int stealCount;   // [2026-12-03] 이번 판에 적의 능력치를 빼앗은 횟수 (머리 위 '강탈 N')
    Vector3 releaseLastPos; float releaseTrail, releaseGhost;   // [2026-11-23] 방출 중 등 뒤 잔상 · 파편
    static readonly Color PlunderIconColor = new Color(0.337f, 0.839f, 0.671f, 1f);   // 강탈 아이콘 바탕색 #56D6AB
    /// <summary>탈취 데이터 방출 중인지 (머리 위 결정이 회전하며 빛남)</summary>
    public bool IsReleasing => releasing;
    readonly List<int> fragKinds = new List<int>();   // 데이터 종류 (색 표시용)
    readonly List<float> fragTimes = new List<float>();   // [2026-11-21] 얻은 시각 — 이번 공격 중에 얻은 데이터는 이번 공격에 못 씀
    float nextAttackBonus;                 // 다음 공격 피해 추가 (시력교정 안약 · 원거리 관측 · 불명의 데이터)
    float lastDashTime = -99f;
    float pierceUntil; float pierceRatio; readonly HashSet<Health> pierced = new HashSet<Health>();
    float persuadeReady;
    int lostThisRoom;                      // 과부하 3: 이번 방에서 잃은 체력
    bool emergencyUsed;                    // 급조된 장기: 방마다 한 번
    readonly List<Vector3> pauseMarks = new List<Vector3>();   // 멈춘 칼자국
    readonly List<GameObject> pauseMarkFx = new List<GameObject>();
    int afterimagesAlive;

    PlayerController pc;
    Stats pstats;
    Health phealth;
    SpriteRenderer psprite;

    Stats PStats { get { RefreshPlayer(); return pstats; } }
    bool Paused => PauseManager.Instance != null && PauseManager.Instance.IsPaused;

    // ══════════════ 시작 ══════════════

    public static AugmentRuntime Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("AugmentRuntime");
        return go.AddComponent<AugmentRuntime>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => Ensure();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { seen.Clear(); boundInv = null; ResetRunState(); };
    }

    void OnEnable()
    {
        CombatEvents.PlayerHit += OnHit;
        CombatEvents.EnemyKilled += OnKill;
        CombatEvents.HealOrbTaken += OnHealOrbTaken;   // [2026-11-25]
        CombatEvents.DashStarted += OnDashStart;
        CombatEvents.DashEnded += OnDashEnd;
        CombatEvents.PauseStarted += OnPauseStart;
        CombatEvents.PauseEnded += OnPauseEnd;
        CombatEvents.RoomCleared += OnRoomCleared;
        CombatEvents.PlayerDamaged += OnPlayerDamaged;
        CombatEvents.SwingStarted += OnSwing;
        CombatEvents.PlayerLanded += OnLanded;
        CombatEvents.EnemyAttackStarted += OnEnemyAttack;
        EnemyStatus.OverheatChanged += OnOverheatChanged;
        RoomManager.OnRoomLoaded += OnRoomLoaded;
        CombatEvents.ModifyOutgoing = Outgoing;
        CombatEvents.ModifyIncoming = Incoming;
        CombatEvents.ModifyEnemyIncoming = EnemyIncoming;
        CombatEvents.CritBonus = CritBonus;
        CombatEvents.ConsumeForcedCrit = TakeForcedCrit;
        CombatEvents.FreeCastAvailable = FreeCastAvailable;
        CombatEvents.OnSkillCast = OnSkillCast;
        CombatEvents.DashSpeedHook = DashSpeed;
    }

    void OnDisable()
    {
        CombatEvents.PlayerHit -= OnHit;
        CombatEvents.EnemyKilled -= OnKill;
        CombatEvents.HealOrbTaken -= OnHealOrbTaken;
        CombatEvents.DashStarted -= OnDashStart;
        CombatEvents.DashEnded -= OnDashEnd;
        CombatEvents.PauseStarted -= OnPauseStart;
        CombatEvents.PauseEnded -= OnPauseEnd;
        CombatEvents.RoomCleared -= OnRoomCleared;
        CombatEvents.PlayerDamaged -= OnPlayerDamaged;
        CombatEvents.SwingStarted -= OnSwing;
        CombatEvents.PlayerLanded -= OnLanded;
        CombatEvents.EnemyAttackStarted -= OnEnemyAttack;
        EnemyStatus.OverheatChanged -= OnOverheatChanged;
        RoomManager.OnRoomLoaded -= OnRoomLoaded;
    }

    void ResetRunState()
    {
        combo = 0; comboTimer = 0; comboSinceForced = 0; forcedCrit = false; fragments = 0; fragKinds.Clear(); fragTimes.Clear(); nextAttackBonus = 0;
        releasing = false;
        stolenAtk = stolenDef = stolenSpd = 0f; stealCount = 0;   // [2026-12-03]
        pierceUntil = 0; lostThisRoom = 0; emergencyUsed = false; organRegenRunning = false; pauseMarks.Clear(); afterimagesAlive = 0;
        pc = null; psprite = null;
        ResetAdvancedState();
        ResetKeyword5State();
        DestroyHead();
    }

    // 인벤토리 · 연결 대상 찾기 (씬이 바뀌면 다시)
    Inventory boundInv;
    void Bind()
    {
        if (Inventory.Instance != null && boundInv != Inventory.Instance)
        {
            boundInv = Inventory.Instance;
            boundInv.OnInventoryChanged += Refresh;
            Refresh();
        }
        if (AugmentOfferDirector.Instance != null && AugmentOfferDirector.Instance.fxOffsets != null) AugmentFx.Offsets = AugmentOfferDirector.Instance.fxOffsets;
        if (!fxBound || icons == null || font == null)
        {
            var dir = AugmentOfferDirector.Instance;
            if (dir != null)
            {
                if (dir.window != null) icons = dir.window.keywordIcons;
                font = dir.statusFont;
                AugmentFx.ExplosionPrefab = dir.explosionFx;
                AugmentFx.SmokePrefab = dir.smokeFx;
                AugmentFx.MarkPrefab = dir.markFx;
                AugmentFx.ZonePrefab = dir.zoneFx;
                AugmentFx.ShatterPrefab = dir.shatterFx;
                AugmentFx.HealPrefab = dir.healFx;
                AugmentFx.StrikePrefab = dir.strikeFx;
                AugmentFx.SlashPrefab = dir.slashFx;
                AugmentFx.StreakPrefab = dir.streakFx;
                fxBound = true;
            }
        }
    }

    void RefreshPlayer()
    {
        var cur = PlayerController.Instance;
        if (cur != null && cur != pc)
        {
            pc = cur;
            pstats = cur.GetComponent<Stats>();
            phealth = cur.GetComponent<Health>();
            psprite = AugmentFx.PlayerSprite(cur);
            DestroyHead();
        }
    }

    Vector3 PPos => pc != null ? pc.transform.position : Vector3.zero;
    // [2026-11-21] 연출 위치 = 몸 판정(콜라이더) 기준 + 인스펙터 오프셋 (예전: 위치 + 고정 높이 → 대체로 너무 위에 떴음)
    Bounds PBody => pc != null ? AugmentFx.BodyBounds(pc) : new Bounds();
    Vector3 PCenter => PBody.center + (Vector3)AugmentFx.Offsets.playerCenter;
    Vector3 PFeet { get { var b = PBody; return new Vector3(b.center.x, b.min.y, PPos.z) + (Vector3)AugmentFx.Offsets.playerFeet; } }
    Vector3 PHead { get { var b = PBody; return new Vector3(b.center.x, b.max.y, PPos.z) + (Vector3)AugmentFx.Offsets.playerHead; } }
    static Vector3 EC(Component h) => h != null ? AugmentFx.BodyBounds(h).center + (Vector3)AugmentFx.Offsets.enemyCenter : Vector3.zero;
    static Vector3 EFeet(Component h) { if (h == null) return Vector3.zero; var b = AugmentFx.BodyBounds(h); return new Vector3(b.center.x, b.min.y, h.transform.position.z); }
    Vector3 DashFx(Vector3 pos) => pos + (PFeet - PPos) + (Vector3)AugmentFx.Offsets.dash;
    int PFacing => pc != null ? (pc.transform.localScale.x >= 0 ? 1 : -1) : 1;

    // ══════════════ 보유 증강 다시 읽기 ══════════════

    /// <summary>인벤토리가 바뀌거나 강화했을 때. 새로 얻은 증강 · 키워드 단계 변화를 연출로 알린다</summary>
    public void Refresh()
    {
        var before = (int[])kw.Clone();
        owned.Clear(); byAbility.Clear(); kw = new int[8];
        var list = Inventory.Instance != null ? Inventory.Instance.passives : null;
        var gained = new List<ItemData>();
        if (list != null)
            foreach (var d in list)
            {
                if (d == null) continue;
                if (!string.IsNullOrEmpty(d.abilityName)) { owned.Add(d.abilityName); byAbility[d.abilityName] = d; }
                if (d.keywords != null) foreach (var k in d.keywords) kw[(int)k]++;
                if (seen.Add(d)) gained.Add(d);
            }
        AugmentRules.AddSkillKeywords(kw);   // [2026-12-03] 가진 키워드 스킬도 시너지 개수에 포함
        lastSkillKwSig = AugmentRules.SkillKeywordSignature();   // [2026-12-03]

        // 키워드로 정해지는 값
        CombatEvents.PauseGaugeMultiplier = Kw(AugmentKeyword.Stasis) >= AugmentRules.Stage1 ? 1.1f : 1f;
        CombatEvents.PauseDurationBonus = Kw(AugmentKeyword.Stasis) >= AugmentRules.Stage3 ? 1f : 0f;
        CombatEvents.PauseCritBonus = Kw(AugmentKeyword.Stasis) >= AugmentRules.Stage3 ? 0.2f : 0f;
        CombatEvents.DashExtraInvuln = 0f;   // [2026-11-21] 잔상 1개 효과는 '대시하면 잔상'으로 바뀜
        CombatEvents.AttackFx = PickAttackFx(list);   // [2026-12-03] 기본 공격 이펙트 색 (과열 주홍 · 균열 보라 · 없으면 회색)
        RefreshAdvancedModifiers();
        while (fragments > FragmentMax) RemoveFragmentAt(fragments - 1);

        // 보이게 (글자 없음): 얻은 증강 = 발밑 파동 + 몸 번쩍, 키워드 3·5개 = 오른쪽 아래 아이콘 맥동 + 키워드 색 파동
        RefreshPlayer();
        foreach (var d in gained) ShowGain(d);
        for (int k = 0; k < 8; k++)
        {
            if (AugmentRules.IsSub((AugmentKeyword)k)) continue;   // [2026-12-03] 서브 키워드: 단계 달성 알림 · 파동 없음 (인벤토리 점만)
            int tb = AugmentRules.KeywordTier(before[k]), ta = AugmentRules.KeywordTier(kw[k]);
            if (ta > tb)   // [2026-11-28] 3개(1단계)도 알림 + 무엇이 열렸는지 글자로 (예전: 4·5개만, 글자 없음)
            {
                // [2026-12-03] 좌측 상단 "○○ N개 달성 — …" 글자 알림 제거 (요청). 아이콘 맥동 · 발밑 파동은 그대로
                var c = KC((AugmentKeyword)k);
                AugmentFx.HudPop(KeywordIcon((AugmentKeyword)k), c, ta - 1);
                if (pc != null) AugmentFx.Ring(PFeet, c, 3.2f, 0.6f, 0.12f, 2, 0.45f);
            }
        }
        UpdateHead();
    }

    // ── [2026-12-03] 기본 공격 이펙트 색 고르기 ──
    //  단계: 그 키워드 아이템이 없으면 0, 하나라도 있으면 최소 1 (계획: 과열 · 균열은 1개부터 1시너지). 2 · 3단계는 AugmentRules 문턱 그대로
    //  둘 다 0 = 회색 / 한쪽이 높으면 그쪽 / 같으면 마지막에 얻은 쪽 (인벤토리 passives 는 얻은 순서대로 쌓임)
    static int AttackFxTier(int count) => count <= 0 ? 0 : Mathf.Max(1, AugmentRules.KeywordTier(count));

    AttackFxTheme PickAttackFx(List<ItemData> items)
    {
        int heat = AttackFxTier(Kw(AugmentKeyword.Overheat)), frac = AttackFxTier(Kw(AugmentKeyword.Fracture));
        if (heat == 0 && frac == 0) return AttackFxTheme.Neutral;
        if (heat != frac) return heat > frac ? AttackFxTheme.Overheat : AttackFxTheme.Fracture;
        AttackFxTheme last = AttackFxTheme.Overheat;
        if (items != null)
            foreach (var d in items)
            {
                if (d == null || d.keywords == null) continue;
                foreach (var k in d.keywords)
                {
                    if (k == AugmentKeyword.Overheat) last = AttackFxTheme.Overheat;
                    else if (k == AugmentKeyword.Fracture) last = AttackFxTheme.Fracture;
                }
            }
        return last;
    }

    void ShowGain(ItemData d)
    {
        if (pc == null || d == null) return;
        Color c = d.keywords != null && d.keywords.Length > 0 ? KC(d.keywords[0]) : ShopColors.Hex(AugmentRules.AbilityHex);
        AugmentFx.Ring(PFeet, c, 2.2f, 0.5f, 0.1f, 1, 0.45f);
        AugmentFx.BodyFlash(pc, c, 0.7f, 0.35f);
        AugmentFx.Sparks(PCenter, c, 8, 3f, 0.45f, -2f, 0.14f);
    }

    public int Kw(AugmentKeyword k) => kw[(int)k];

    /// <summary>그 고유능력의 단계 (없으면 0)</summary>
    int L(string ability)
    {
        if (!owned.Contains(ability)) return 0;
        var d = byAbility[ability];
        return RunManager.Instance != null ? Mathf.Clamp(RunManager.Instance.GetAugmentLevel(d), 1, 3) : 1;
    }

    bool Has(string ability) => owned.Contains(ability);

    // [2026-11-26] 기획 B-3: 일반 등급 고유 능력은 연출을 조용하게 (AugmentFx 조용한 연출 참고)
    bool IsCommon(string ability) => owned.Contains(ability) && byAbility.TryGetValue(ability, out var d) && d != null && d.tier == ItemTier.Common;
    /// <summary>using (QuietIf("능력")) { 연출 } — 그 능력이 일반 등급이면 안의 연출이 옅고 작아지고 꾸밈은 빠짐</summary>
    AugmentFx.QuietScope QuietIf(string ability) { Proc(ability); return AugmentFx.Hush(IsCommon(ability)); }   // [2026-11-28] 연출 = 발동 → 발동 알림도

    // ───────── [2026-11-28] 모듈 발동 알림 (플레이 테스트 피드백: 얻은 것이 터지는지 모르겠다) ─────────
    //  모듈이 발동하면 헤네시 머리 위에 그 모듈 아이콘이 잠깐 떠오르고(키워드 색 빛), 발동 소리(GameSfx.moduleProc)가 난다.
    //  같은 모듈은 ProcGap 초에 한 번만 (계속 발동하는 능력이 화면을 덮지 않게). 상시 수치 능력(피해 + n% 등)은 부르지 않음.
    const float ProcGap = 2f;
    readonly Dictionary<string, float> procAt = new Dictionary<string, float>();
    void Proc(string ability)
    {
        if (string.IsNullOrEmpty(ability) || pc == null || !byAbility.TryGetValue(ability, out var d) || d == null) return;
        if (procAt.TryGetValue(ability, out var last) && Time.unscaledTime - last < ProcGap) return;
        procAt[ability] = Time.unscaledTime;
        Color c = d.keywords != null && d.keywords.Length > 0 ? KC(d.keywords[0]) : ShopColors.Hex(AugmentRules.AbilityHex);
        // [2026-11-28 수정] 머리 위 아이콘은 난잡하다는 피드백 → 끔. 발동 소리만 남김 (다시 켜려면 아래 줄 주석 해제)
        // AugmentFx.IconPop(pc.transform, PHead - pc.transform.position + Vector3.up * 0.55f, d.icon, c);
        GameSfx.ModuleProc();
    }

    static float ByLevel(int lv, float a, float b, float c) => lv >= 3 ? c : lv == 2 ? b : a;

    // ══════════════ 공용 도우미 ══════════════

    public static EnemyStatus StatusOf(Health h)
    {
        if (h == null) return null;
        var s = h.GetComponent<EnemyStatus>();
        if (s == null) s = h.gameObject.AddComponent<EnemyStatus>();
        return s;
    }

    float ExecuteThreshold => 0.30f + (Kw(AugmentKeyword.Execute) >= AugmentRules.Stage2 ? 0.05f : 0f) + ScaleThresholdBonus();

    bool IsExecuteTarget(Health h)
    {
        if (h == null || h.CompareTag("Player")) return false;
        var st = h.GetComponent<Stats>();
        if (st == null || st.maxHp <= 0) return false;
        if (st.currentHp > 0 && ForcedExecute(h)) return true;   // [2026-12-03] 심판의 천칭이 지정한 처형 대상 (체력 기준 무시)
        return st.currentHp > 0 && st.currentHp <= st.maxHp * ExecuteThreshold;
    }

    // [2026-12-03] 스킬이 체력과 상관없이 처형 대상으로 지정해 둔 적인지
    static bool ForcedExecute(Health h)
    {
        var es = h != null ? h.GetComponent<EnemyStatus>() : null;
        return es != null && es.ForcedExecute;
    }

    /// <summary>상태 띠에 처형 아이콘을 띄울지 (처형 키워드를 가졌고 처형 대상일 때)</summary>
    public bool ShowsExecuteMark(Health h) => (Kw(AugmentKeyword.Execute) > 0 || ForcedExecute(h)) && IsExecuteTarget(h);   // [2026-12-03] 스킬이 지정한 대상은 처형 키워드가 없어도 표시

    static readonly Collider2D[] buf = new Collider2D[48];
    static List<Health> EnemiesIn(Vector3 pos, float radius)
    {
        var list = new List<Health>();
        int n = Physics2D.OverlapCircleNonAlloc(pos, radius, buf, LayerMask.GetMask("Enemy", "BossBody"));
        for (int i = 0; i < n; i++)
        {
            var h = Health.Resolve(buf[i]);
            if (h != null && !h.IsDead && !h.CompareTag("Player") && !list.Contains(h)) list.Add(h);
        }
        return list;
    }

    static List<Health> EnemiesInBox(Vector3 center, Vector2 size)
    {
        var list = new List<Health>();
        int n = Physics2D.OverlapBoxNonAlloc(center, size, 0f, buf, LayerMask.GetMask("Enemy", "BossBody"));
        for (int i = 0; i < n; i++)
        {
            var h = Health.Resolve(buf[i]);
            if (h != null && !h.IsDead && !h.CompareTag("Player") && !list.Contains(h)) list.Add(h);
        }
        return list;
    }

    static Health Nearest(Vector3 pos, float radius, Health except = null)
    {
        Health best = null; float bd = radius * radius;
        foreach (var e in EnemiesIn(pos, radius))
        {
            if (e == except) continue;
            float d = (e.transform.position - pos).sqrMagnitude;
            if (d < bd) { bd = d; best = e; }
        }
        return best;
    }

    static bool IsBoss(Health h) => h != null && h.GetComponent<BossController>() != null;

    /// <summary>증강 능력의 피해 (방어·치명타·상성 규칙 그대로, 능력 연쇄는 막음)</summary>
    void AbilityHit(Health h, float atkRatio, Vector3 pos, float kbX = 2f, float kbY = 1f)
    {
        if (h == null || PStats == null || atkRatio <= 0f) return;
        int dir = pos.x <= h.transform.position.x ? 1 : -1;
        bool prev = CombatEvents.AbilityDamageInProgress;
        CombatEvents.AbilityDamageInProgress = true;
        try { Hitbox.DealDirectHit(h, Mathf.Max(1, Mathf.RoundToInt(pstats.Atk * atkRatio)), pstats, dir, kbX, kbY, h.transform.position, null, null, "Augment", true); }
        finally { CombatEvents.AbilityDamageInProgress = prev; }
    }

    static void Stagger(Health h)
    {
        var e = h != null ? h.GetComponent<Enemy>() : null;
        if (e != null) e.OnHit(0);   // [단순화] 경직 = 피격 경직 한 번 (경직 시간은 적마다 정해진 값)
    }

    void StunEnemy(Health h, float seconds, Color c)
    {
        var e = h != null ? h.GetComponent<Enemy>() : null;
        if (e == null) return;   // 보스는 기절하지 않음
        e.Stun(seconds);
        AugmentFx.StunStars(h.transform, seconds, c);
    }

    void HealPlayer(int amount, Color c)
    {
        if (pstats == null || amount <= 0) return;
        pstats.Heal(amount);
        FloatingTextSpawner.SpawnText(PHead, $"+{amount}", ShopColors.Up);   // 회복량
        AugmentFx.HealFx(pc != null ? pc.transform : null, c);
    }

    // ══════════════ 머리 위 표시 (탈취 데이터 결정 · 연격 반원 게이지 · 떠올림 조각) ══════════════

    readonly List<SpriteRenderer> crystals = new List<SpriteRenderer>();
    LineRenderer comboArc, comboArcBack, backupArc;
    readonly List<SpriteRenderer> recallShards = new List<SpriteRenderer>();
    Transform headRoot;

    void DestroyHead()
    {
        if (headRoot != null) Destroy(headRoot.gameObject);
        headRoot = null; crystals.Clear(); recallShards.Clear(); comboArc = comboArcBack = backupArc = null;
        plunderBadge = null; plunderIcon = null; plunderCount = null; plunderShown = -1;   // [2026-12-03] plunderPlaced = false;
    }

    void EnsureHead()
    {
        if (headRoot != null || pc == null) return;
        headRoot = new GameObject("AugHead").transform;
        headRoot.SetParent(pc.transform, false);
        comboArcBack = MakeArc("ComboBack", new Color(0f, 0f, 0f, 0.35f), 0.09f);
        comboArc = MakeArc("Combo", CCombo, 0.07f);
        backupArc = MakeArc("Backup", new Color(CCombo.r, CCombo.g, CCombo.b, 0.3f), 0.07f);
    }

    LineRenderer MakeArc(string n, Color c, float w)
    {
        var lr = new GameObject(n).AddComponent<LineRenderer>();
        lr.transform.SetParent(headRoot, false);
        lr.useWorldSpace = true; lr.positionCount = 0; lr.startWidth = lr.endWidth = w;
        lr.startColor = lr.endColor = c; lr.numCapVertices = 2; lr.sortingOrder = AugmentFx.SortFront + 2;
        if (AugmentFx.SpriteMat != null) lr.sharedMaterial = AugmentFx.SpriteMat;
        return lr;
    }

    void UpdateHead() { }   // 매 프레임 LateUpdate 에서 그림

    // [2026-12-03] 강탈 표시: 아이콘 + 가진 탈취 데이터 수 (EnemyStatus 의 상태 띠와 같은 크기 · 글꼴). 방출 중에는 아이콘이 맥동
    Transform plunderBadge;
    SpriteRenderer plunderIcon;
    TextMeshPro plunderCount;
    int plunderShown = -1;
    Vector3 plunderLocal; bool plunderPlaced;

    void UpdatePlunderBadge(bool show, Vector3 head)
    {
        if (!show) { if (plunderBadge != null) plunderBadge.gameObject.SetActive(false); return; }
        if (plunderBadge == null)
        {
            plunderBadge = new GameObject("PlunderBadge").transform;
            plunderBadge.SetParent(headRoot, false);
            plunderBadge.gameObject.AddComponent<KeepUprightBadge>();   // 플레이어가 좌우로 뒤집혀도 표시는 그대로
            plunderIcon = new GameObject("Icon").AddComponent<SpriteRenderer>();
            plunderIcon.transform.SetParent(plunderBadge, false);
            plunderIcon.sortingOrder = AugmentFx.SortFront + 3;
            plunderCount = new GameObject("Count").AddComponent<TextMeshPro>();
            plunderCount.transform.SetParent(plunderBadge, false);
            if (Font != null) plunderCount.font = Font;
            plunderCount.fontSize = 1.5f;
            plunderCount.alignment = TextAlignmentOptions.TopLeft;
            plunderCount.rectTransform.pivot = new Vector2(0f, 1f);
            plunderCount.rectTransform.sizeDelta = new Vector2(0.5f, 0.25f);
            plunderCount.fontStyle = FontStyles.Bold;
            plunderCount.outlineWidth = 0.3f;
            plunderCount.outlineColor = Color.black;
            plunderCount.sortingOrder = AugmentFx.SortFront + 4;
            plunderShown = -1;
        }
        plunderBadge.gameObject.SetActive(true);
        if (plunderIcon.sprite == null)
        {
            Sprite sp = KeywordIcon(AugmentKeyword.Plunder);
            if (sp != null) { plunderIcon.sprite = sp; plunderIcon.color = Color.white; }
            else { plunderIcon.sprite = AugmentFx.Diamond; plunderIcon.color = CPlunder; }
            Vector3 ext = plunderIcon.sprite.bounds.extents * 0.3f;
            plunderCount.transform.localPosition = new Vector3(ext.x * 0.8f, -ext.y * 0.55f, -0.01f);
            plunderCount.color = Color.Lerp(CPlunder, Color.white, 0.35f);
        }
        if (plunderShown != fragments) { plunderShown = fragments; plunderCount.text = fragments.ToString(); }
        float pulse = releasing ? 1f + 0.18f * Mathf.Sin(Time.unscaledTime * 9f) : 1f;
        plunderIcon.transform.localScale = Vector3.one * 0.3f * pulse;
        // [2026-12-03] 끊기듯 따라오던 것: 머리 위치(head)는 충돌체 범위에서 구해 물리 박자(초당 50번)로만 바뀌는데 그걸 그대로 월드 위치로 넣었음
        //  → 플레이어 밑(부드럽게 움직이는 transform)의 '로컬 위치'로 두고, 머리 높이 변화만 천천히 따라감
        Vector3 want = headRoot.InverseTransformPoint(head + new Vector3(0f, 0.2f, 0f));
        want.x = 0f; want.z = 0f;
        if (!plunderPlaced) { plunderLocal = want; plunderPlaced = true; }
        else plunderLocal = Vector3.Lerp(plunderLocal, want, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
        plunderBadge.localPosition = plunderLocal;
    }

    /// <summary>[2026-12-03] 92퍼센트 '떠올림' 개수를 등 뒤 흰 빛 조각으로 보여 줄지. 뜻을 알 수 없는 흰 점으로 보여서 끔 (공격력 +3% · 잔상 효과는 그대로)</summary>
    const bool ShowRecallShards = false;

    void LateUpdate()
    {
        if (pc == null) return;
        // [2026-11-28 수정] 스택이 0이면 빈 칸(어두운 결정 · 빈 반원)도 안 보이게
        bool showFrag = FragmentMax > 0 && UsesData() && fragments > 0;
        bool showCombo = (UsesCombo() || Kw(AugmentKeyword.Combo) > 0) && (combo > 0 || savedCombo > 0);   // [2026-12-03] 연격 키워드 은퇴 → 연타 수를 쓰는 모듈이 있을 때
        bool showRecall = ShowRecallShards && recall > 0;   // [2026-12-03] 떠올림 빛 조각 표시 끔 (효과는 그대로)
        if (!showFrag && !showCombo && !showRecall) { if (headRoot != null) headRoot.gameObject.SetActive(false); return; }
        EnsureHead();
        headRoot.gameObject.SetActive(true);
        Vector3 head = PHead;

        // [2026-12-03] 탈취 데이터: 머리 주위를 도는 초록 결정 → 머리 위 강탈 아이콘 + 숫자 (적 머리 위 균열 · 과열 표시와 같은 모양)
        UpdatePlunderBadge(showFrag, head);

        // 연격: 발밑 반원 게이지 (10에서 금색으로 빛남) + 스택 백업의 반투명 복사본
        Vector3 feet = PFeet;
        if (showCombo)
        {
            comboArcBack.positionCount = 0;   // [2026-11-28] 빈 반원 바탕은 안 그림
            float fill = combo / 10f;
            DrawArc(comboArc, feet, fill);
            Color cc = combo >= 10 ? Color.Lerp(CCombo, Color.white, 0.4f + 0.3f * Mathf.Sin(Time.time * 12f)) : CCombo;
            comboArc.startColor = comboArc.endColor = cc;
            comboArc.startWidth = comboArc.endWidth = combo >= 10 ? 0.05f : 0.035f;   // [2026-12-03] 서브 연출 최소화: 절반 굵기
            DrawArc(backupArc, feet, savedCombo > 0 ? savedCombo / 10f : 0f);
        }
        else { comboArc.positionCount = 0; comboArcBack.positionCount = 0; backupArc.positionCount = 0; }

        // 떠올림: 등 뒤 작은 빛 조각 (최대 6, 3개부터 빛남) [2026-12-02] 12 · 6 → 6 · 3
        while (ShowRecallShards && recallShards.Count < recall)
        {
            var r = new GameObject("Recall").AddComponent<SpriteRenderer>();
            r.transform.SetParent(headRoot, false);
            r.sprite = AugmentFx.Dot; r.sortingOrder = AugmentFx.SortFront - 5;
            if (AugmentFx.SpriteMat != null) r.sharedMaterial = AugmentFx.SpriteMat;
            recallShards.Add(r);
        }
        for (int i = 0; i < recallShards.Count; i++)
        {
            var r = recallShards[i];
            bool on = ShowRecallShards && i < recall;
            r.gameObject.SetActive(on);
            if (!on) continue;
            float ang = Mathf.Lerp(110f, 250f, recall > 1 ? i / (float)(recall - 1) : 0.5f) * Mathf.Deg2Rad;
            Vector3 back = new Vector3(-PFacing * 0.35f, 0.3f, 0.4f);
            r.transform.position = PCenter + back + new Vector3(Mathf.Cos(ang) * 0.75f * PFacing, Mathf.Sin(ang) * 0.75f, 0f) * -1f;
            bool glow = recall >= 3;
            float p = glow ? 0.8f + 0.2f * Mathf.Sin(Time.time * 4f + i) : 0.55f;
            r.color = new Color(0.85f, 0.9f, 1f, p);
            r.transform.localScale = Vector3.one * (glow ? 0.28f : 0.2f);
        }
    }

    static void DrawArc(LineRenderer lr, Vector3 center, float fill)
    {
        if (lr == null) return;
        fill = Mathf.Clamp01(fill);
        int n = Mathf.Max(0, Mathf.RoundToInt(24 * fill) + (fill > 0 ? 1 : 0));
        lr.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Lerp(Mathf.PI, 0f, n > 1 ? i / (float)(n - 1) * fill : 0f);
            lr.SetPosition(i, center + new Vector3(Mathf.Cos(a) * 0.75f, -Mathf.Sin(a) * 0.22f, -0.4f));
        }
    }

    bool UsesData() => Kw(AugmentKeyword.Plunder) > 0 || Has("404") || Has("특이점 조항") || Has("수집가의 불꽃");

    // ══════════════ 매 프레임 ══════════════

    int lastSkillKwSig;   // [2026-12-03] 스킬 칸의 키워드 구성 (바뀌면 시너지를 다시 셈)

    void Update()
    {
        Bind();
        RefreshPlayer();
        // [2026-12-03] 키워드 스킬을 얻거나 바꿨으면 키워드 개수를 다시 셈 (인벤토리 화면 · 단계 알림도 같이 갱신)
        int skillSig = AugmentRules.SkillKeywordSignature();
        if (skillSig != lastSkillKwSig)
        {
            lastSkillKwSig = skillSig;   // 먼저 적어 둠 (알림이 안 닿아도 매 프레임 되풀이하지 않게)
            if (Inventory.Instance != null) Inventory.Instance.NotifyChanged(); else Refresh();
        }
        bool paused = Paused;

        // 연격: 시간 안에 못 맞히면 끊김 (연격 3개면 절반만 잃음)
        if (combo > 0 && !paused)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f) BreakCombo();
        }
        // 연격 카운터 · 연격 5개 · 조준 고정
        float spd = 1f + (L("연격 카운터") > 0 ? combo * ByLevel(L("연격 카운터"), 0.01f, 0.015f, 0.02f) : 0f);   // [2026-12-02] 2/3/4% → 1/1.5/2% (연격 10개에 최대 +20%)
        // [2026-12-03] 연격은 서브 키워드 (2 · 4개 단계만) — 예전 5개 '공격 속도 + 25% · 상한 + 30%' 없앰
        CombatEvents.AttackSpeedMultiplier = spd;
        // [2026-11-21 수정] 조준 고정: 연격 5 · 10 에서 평타 판정 · 무기 궤적 · 투사체가 단계적으로 커짐 (눈에 보이게)
        int lvAim = L("조준 고정");
        float aim = 1f;
        if (lvAim > 0 && combo >= 10) aim += ByLevel(lvAim, 0.30f, 0.45f, 0.60f);
        else if (lvAim > 0 && combo >= 5) aim += ByLevel(lvAim, 0.15f, 0.22f, 0.30f);
        if (lvAim > 0 && aim > 1f && HuntNearby()) aim = 1f + (aim - 1f) * 1.5f;   // [2026-12-03] 메인(처형)과 묶음: 주변 6m 에 [처형 대상]이 있으면 증가량 × 1.5
        if (lvAim > 0 && aim > aimShown + 0.01f && pc != null) { Proc("조준 고정"); AugmentFx.Ring(PCenter, CCombo, 1.8f, 0.3f, 0.1f, 2); AugmentFx.BodyFlash(pc, CCombo, 0.6f, 0.25f); }
        aimShown = aim;
        CombatEvents.PlayerProjectileScale = aim;
        CombatEvents.SwingScale = 1f;   // [2026-11-21] 무기 궤적은 키우지 않음 (검 1타 · 망치 이펙트가 커지면 안 보이는 문제) → 판정만 AimScale 로
        AimScale = aim;

        // 기억 갈고리: 대시 경로의 적을 꿰뚫음 (초록 관통 섬광)
        if (Time.time < pierceUntil && pc != null)
        {
            foreach (var h in EnemiesIn(PCenter, 1.1f))
                if (pierced.Add(h))
                {
                    AbilityHit(h, pierceRatio, PPos, 1f, 0.5f); Stagger(h);
                    AugmentFx.Sparks(EC(h), CTeal, 6, 4f, 0.25f, 0f, 0.12f);
                }
        }

        // [2026-11-23] 방출 중에는 데이터가 2초마다 1개씩 저절로 줄어듦 (쓰는 증강이 없어도 방출이 끝나고 다시 모이게)
        // [2026-11-23] 방출 중 표식: 움직이는 동안 등 뒤로 강탈 색 파편이 흩날림 (원거리 관측 대시 잔상처럼 '지금 켜져 있음'을 보여 줌)
        if (OldReleaseTrail && releasing && !paused && pc != null)   // [2026-12-03] 강탈 개편: 옛 방출 모드 연출(등 뒤 초록 잔상 · 파편) 끔 — 예전 그대로 보여서 바뀐 게 안 보였음
        {
            Vector3 now = PPos;
            float moved = Time.deltaTime > 0f ? (now - releaseLastPos).magnitude / Time.deltaTime : 0f;
            releaseLastPos = now;
            releaseTrail -= Time.deltaTime;
            // [2026-11-23 수정] 원거리 관측 대시 잔상과 같은 방식: 헤네시 모습의 초록 잔상이 뒤에 남아 부서지고,
            //   등 뒤에서 강탈 아이콘 색 세모 파편이 흩날린다 (예전: 아주 작은 점이 떨어지기만 해서 거의 안 보였음)
            releaseGhost -= Time.deltaTime;
            if (moved > 1.5f && releaseGhost <= 0f && psprite != null)
            {
                releaseGhost = 0.08f;
                AugmentFx.Ghost(psprite, PlunderIconColor, 0.35f, 0.5f);
            }
            if (moved > 1.5f && releaseTrail <= 0f)
            {
                releaseTrail = 0.05f;
                int back = -PFacing;
                var b = PBody;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = new Vector3(b.center.x + back * b.extents.x * Random.Range(0.3f, 0.9f), Random.Range(b.min.y + b.size.y * 0.2f, b.max.y), PPos.z);
                    Vector2 v = new Vector2(back * Random.Range(2.5f, 5f), Random.Range(-0.4f, 1.4f));
                    Color c = Color.Lerp(PlunderIconColor, Color.white, Random.Range(0f, 0.35f));
                    AugmentFx.Shard(p, v, c, Random.Range(0.45f, 0.8f), Random.Range(0.16f, 0.3f), psprite);
                }
            }
        }

        // [2026-12-03] 강탈 개편: 방출 중 저절로 줄어드는 것 없앰 ([강탈]은 스킬 · 방출 조건 모듈이 씀)

        // 통신_도발: 방출 중이면 주변 적이 끌려옴 ([2026-11-23] 조건: 가득 → 방출 중)
        int lvTaunt = 0;   // [2026-12-03] 통신장비 YHS-927 효과가 '공격력을 빼앗을 확률 증가'로 바뀜 (StealStat) — 끌어당기기 끔
        if (lvTaunt > 0 && releasing && FragmentMax > 0 && pc != null && !paused)
        {
            float r = ByLevel(lvTaunt, 4f, 5f, 6f);
            tauntPulse -= Time.deltaTime;
            bool pulseNow = tauntPulse <= 0f;
            if (pulseNow) { tauntPulse = 0.9f; using (QuietIf("통신_도발")) AugmentFx.Ripple(PFeet, CPlunder, r, 0.9f, 0.03f, 2, 0.4f); }   // 파문: 밖으로 갈수록 옅고 굵게
            foreach (var h in EnemiesIn(PPos, r))
            {
                if (IsBoss(h)) continue;
                Vector3 to = PPos - h.transform.position;
                if (Mathf.Abs(to.x) < 0.8f) continue;
                h.transform.position += new Vector3(Mathf.Sign(to.x) * 1.2f * Time.deltaTime, 0f, 0f);
            }
        }

        UpdateAdvanced(paused);
        UpdateKeyword5(paused);   // [2026-11-25] 키워드 5개 특수 보상
    }

    float tauntPulse, aimShown = 1f;
    /// <summary>[2026-12-03] 주변 6m 에 [처형 대상]이 있는지 (집중력 증폭기)</summary>
    bool HuntNearby() { foreach (var e in EnemiesIn(PPos, 6f)) if (IsExecuteTarget(e)) return true; return false; }
    float AimScale = 1f;

    void BreakCombo()
    {
        int before = combo;
        // 스택 백업: 끊기기 직전 스택 저장
        comboTurretUsed = false;   // [2026-11-25] 조준 터렛: 연격이 끊기면 다시 소환 가능
        if (TryBackupCombo(before)) { combo = 0; comboTimer = ComboWindow; return; }
        combo = Kw(AugmentKeyword.Combo) >= AugmentRules.SubStage2 ? combo / 2 : 0;   // [2026-12-03] 서브 4개: 절반 유지
        comboTimer = ComboWindow;
    }

    float ComboWindow => (GauntletRhythm() ? 4f : 2f) + (Kw(AugmentKeyword.Combo) >= AugmentRules.SubStage1 ? 0.5f : 0f);   // [2026-12-03] 서브 2개
    int FragmentMax => PlunderMax;   // [2026-12-03] 강탈 개편 (예전: 3개 · 강탈 4개면 5개 · 보급 우선권 +1)

    void AddCombo(int n, Vector3 from)
    {
        if (n <= 0) return;
        int before = combo;
        combo = Mathf.Min(10, combo + n);
        comboTimer = ComboWindow;
        if (combo >= 10 && before < 10)
        {
            OnComboFull();
            // [2026-11-25] 조준 터렛 (전투용 고글): 연격 10 → 터렛 1개. 연격이 끊기기 전까지 한 번
            int lvT = L("조준 터렛");
            if (lvT > 0 && !comboTurretUsed)
            {
                comboTurretUsed = true; Proc("조준 터렛"); 
                SpawnTurret(ByLevel(lvT, 0.40f, 0.60f, 0.80f), CCombo);
            }
        }
    }

    bool comboTurretUsed;

    /// <summary>[2026-11-25] 증강 터렛 소환 — 터렛 스킬 프리팹을 쿨타임 · 스킬 칸과 무관하게 발동. 탄 1발 피해 = 공격력 × ratio</summary>
    void SpawnTurret(float ratio, Color c)
    {
        var dir = AugmentOfferDirector.Instance;
        if (dir == null || dir.turretSkill == null || pc == null || PStats == null) return;
        Skill s = Instantiate(dir.turretSkill);
        s.fixedDamage = Mathf.Max(1, Mathf.RoundToInt(PStats.Atk * ratio));
        s.Launch(pc.transform, PFacing);
        AugmentFx.Burst(s.transform.position, c, 0.6f);
    }

    void AddFragment(int n, Vector3 from, int kind = 0)
    {
        for (int i = 0; i < n; i++)
        {
            if (fragments >= FragmentMax) break;
            fragments++;
            fragKinds.Add(kind);
            fragTimes.Add(Time.time);
            Color c = kind == 2 ? new Color(0.3f, 0.95f, 0.95f) : kind == 3 ? new Color(1f, 0.85f, 0.4f) : CPlunder;
            if (pc != null) AugmentFx.Fly(from, pc.transform, c, 1, 0.45f, null, 0.24f);   // 처치 자리에서 헤네시에게 빨려 듦 (곡선)
        }
        SyncRelease();   // [2026-12-03] 3개 이상이 되는 순간 '방출'
    }

    /// <summary>[2026-12-03] 강탈 개편: [강탈]이 3개 이상이면 방출 상태, 아래로 내려가면 끝</summary>
    void SyncRelease()
    {
        bool now = fragments >= PlunderReady;
        if (now && !releasing) StartRelease();
        else if (!now && releasing) { releasing = false; OnReleaseEnd(); }
    }

    // [2026-12-03] 연타 수(예전 연격)를 쓰는 모듈 — 발밑 반원 게이지를 보여 줄지
    bool UsesCombo() => Has("강철 리듬") || Has("접속 단자") || Has("연격 카운터") || Has("스택 백업") || Has("히어로 착지")
                        || Has("조준 터렛") || Has("조준 고정") || Has("박자 칼날");

    /// <summary>[2026-12-03] 강탈: 처치한 적의 공격력 · 방어력 · 이동속도 중 하나를 StealRatio 만큼 빼앗아 이번 판 동안 가짐 (상한 있음, 강탈 4개면 상한 × 1.5)</summary>
    void StealStat(Health h)
    {
        if (h == null || PStats == null) return;
        var es = h.GetComponent<Stats>();
        if (es == null) return;
        float capMul = Kw(AugmentKeyword.Plunder) >= AugmentRules.Stage2 ? 1.5f : 1f;
        // 아직 상한이 남은 능력치 중에서 무작위
        var open = new List<int>(3);
        if (stolenAtk < StealCapAtk * capMul && es.Atk > 0f) open.Add(0);
        if (stolenDef < StealCapDef * capMul && es.Def > 0f) open.Add(1);
        if (stolenSpd < StealCapSpd * capMul && es.spd > 0f) open.Add(2);
        if (open.Count == 0) return;
        int pick = open[Random.Range(0, open.Count)];
        // [2026-12-03] 통신장비 YHS-927: [강탈] 3개 이상이라면 공격력을 빼앗을 확률 {50/65/80}%
        int lvTalk = L("통신_도발");
        if (lvTalk > 0 && fragments >= PlunderReady && open.Contains(0) && open.Count > 1)
        {
            pick = Random.value < ByLevel(lvTalk, 0.50f, 0.65f, 0.80f) ? 0 : open[Random.Range(1, open.Count)];
            Proc("통신_도발");
        }
        string label; float amt;
        // [2026-12-03] 데이터 주입기: [연격]이 5개 이상이라면 빼앗는 능력치 + {30/45/60}%
        int lvData = L("불명의 데이터");
        float stealMul = lvData > 0 && combo >= 5 ? 1f + ByLevel(lvData, 0.30f, 0.45f, 0.60f) : 1f;
        if (stealMul > 1f) Proc("불명의 데이터");
        if (pick == 0) { amt = Mathf.Min(es.Atk * StealRatio * stealMul, StealCapAtk * capMul - stolenAtk); stolenAtk += amt; pstats.Atk += amt; label = "공격력"; }
        else if (pick == 1) { amt = Mathf.Min(es.Def * StealRatio * stealMul, StealCapDef * capMul - stolenDef); stolenDef += amt; pstats.Def += amt; label = "방어력"; }
        else { amt = Mathf.Min(es.spd * StealRatio * stealMul, StealCapSpd * capMul - stolenSpd); stolenSpd += amt; pstats.spd += amt; label = "이동속도"; }
        // [2026-12-03] 피드백 '강탈이 바뀐 게 안 보임' → 빼앗은 능력치를 머리 위 글자로 (예: 강탈 공격력 +0.45)
        stealCount++;
        if (pc != null)
        {
            AugmentFx.BodyFlash(pc, CPlunder, 0.6f, 0.22f);
            FloatingTextSpawner.SpawnText(PHead, $"강탈 {stealCount}", CPlunder);   // [2026-12-03] 무엇을 얼마나가 아니라 '지금까지 몇 번 빼앗았는지'만 (요청)
        }
        Debug.Log($"[강탈] {label} +{amt:0.##} 빼앗음 (누적 공격력 {stolenAtk:0.##} · 방어력 {stolenDef:0.##} · 이동속도 {stolenSpd:0.##})");
    }

    /// <summary>[2026-12-03] 강탈: 스킬을 쓸 때 [강탈] 1개당 피해 + 8%, 쓴 만큼 소모 (강탈 3 · 4 · 5개면 소모 25 · 50 · 75% 덜)</summary>
    float PlunderSkillScale()
    {
        if (Kw(AugmentKeyword.Plunder) <= 0 || fragments <= 0) return 0f;
        int n = fragments;
        int kwN = Kw(AugmentKeyword.Plunder);
        float spend = kwN >= AugmentRules.Stage3 ? 0.25f : kwN >= AugmentRules.Stage2 ? 0.5f : kwN >= AugmentRules.Stage1 ? 0.75f : 1f;
        int use = Mathf.Clamp(Mathf.CeilToInt(n * spend), 1, n);
        for (int i = 0; i < use; i++) RemoveFragmentAt(fragments - 1);
        if (pc != null)
        {
            AugmentFx.Ring(PCenter, CPlunder, 1.4f + n * 0.05f, 0.35f, 0.08f, 2); AugmentFx.Sparks(PHead, CPlunder, Mathf.Min(16, 4 + n), 3f, 0.35f, 2f, 0.14f);
        }
        Debug.Log($"[강탈] 스킬 강화: 보유 {n}개 → 피해 +{n * 8}% · {use}개 소모 · 남음 {fragments}");
        return n * 0.08f;
    }

    void StartRelease()
    {
        releasing = true;
        releaseLastPos = PPos; releaseTrail = 0f;
        if (pc != null) { AugmentFx.BodyFlash(pc, CPlunder, 0.7f, 0.25f); AugmentFx.Ring(PCenter, CPlunder, 1.8f, 0.35f, 0.08f, 2); }
    }

    void CheckReleaseEnd() => SyncRelease();

    void RemoveFragmentAt(int i)
    {
        if (fragments <= 0) return;
        fragments--;
        if (i >= 0 && i < fragKinds.Count) fragKinds.RemoveAt(i);
        if (i >= 0 && i < fragTimes.Count) fragTimes.RemoveAt(i);
        SyncRelease();   // [2026-12-03]
    }

    /// <summary>이 시각 전에 얻은 데이터 수 (이번 공격 중에 얻은 건 빼고 셈)</summary>
    int FragmentsBefore(float t)
    {
        int n = 0;
        for (int i = 0; i < fragments && i < fragTimes.Count; i++) if (fragTimes[i] < t) n++;
        return n;
    }

    /// <summary>탈취 데이터 하나를 쓴다 (강탈 5개: 50% 확률로 남음). before 보다 먼저 얻은 것만. 쓴 데이터 종류를 돌려줌, 없으면 -1</summary>
    int UseFragmentKind(float before = float.MaxValue)
    {
        if (!releasing) return -1;   // [2026-11-23] B안: 가득 차서 방출 중일 때만 씀
        int idx = -1;
        for (int i = Mathf.Min(fragments, fragTimes.Count) - 1; i >= 0; i--) if (fragTimes[i] < before) { idx = i; break; }
        if (idx < 0) return -1;
        int kind = idx < fragKinds.Count ? fragKinds[idx] : 0;
        RemoveFragmentAt(idx);   // [2026-12-03] 강탈 5단계 '50% 확률로 안 잃음'은 스킬 소모 감소로 바뀜
        if (pc != null) AugmentFx.Sparks(PHead, CPlunder, 5, 2f, 0.3f, 2f, 0.12f);
        OnFragmentUsed(kind);
        CheckReleaseEnd();
        return kind;
    }

    bool UseFragment(float before = float.MaxValue) => UseFragmentKind(before) >= 0;

    /// <summary>이 맞힘을 낸 공격이 시작된 시각 (평타면 판정이 생긴 때, 아니면 0.3초 전)</summary>
    static float AttackStart(CombatEvents.HitInfo hi) => hi.swing != null ? hi.swing.startTime : Time.time - 0.3f;

    // ══════════════ 피해 계산 끼어들기 ══════════════

    int Outgoing(Health target, int dmg, bool crit)
    {
        float mult = 1f;
        var st = target.GetComponent<EnemyStatus>();
        if (st != null && st.fracture > 0)
        {
            mult += 0.05f * st.fracture;
            if (Kw(AugmentKeyword.Fracture) >= AugmentRules.Stage3 && st.IsMaxFracture) mult += 0.20f;
        }
        if (st != null && st.Absolved) mult += EnemyStatus.AbsolveDamageBonus;   // [2026-12-03] 죄 사함 받으라: 받는 피해 + 50%
        bool exec = IsExecuteTarget(target);
        if (exec)
        {
            if (Kw(AugmentKeyword.Execute) >= AugmentRules.Stage1) mult += 0.05f;
            int lv = L("처형 프로토콜");
            if (lv > 0) mult += ByLevel(lv, 0.20f, 0.30f, 0.40f);
        }
        if (!CombatEvents.AbilityDamageInProgress) StatusOf(target).lastHitWasExecute = exec;

        float hpRatio = PStats != null && pstats.maxHp > 0 ? (float)pstats.currentHp / pstats.maxHp : 1f;
        int lvFuse = L("과부하 퓨즈");
        if (lvFuse > 0 && hpRatio <= 0.5f) mult += ByLevel(lvFuse, 0.15f, 0.22f, 0.30f);
        // [2026-12-03] 과부하는 서브 키워드 — 예전 5개 '체력 25% 이하 공격력 + 25%' 없앰

        if (nextAttackBonus > 0f && !CombatEvents.AbilityDamageInProgress) { mult += nextAttackBonus; nextAttackBonus = 0f; }
        mult += AdvancedOutgoing(target, crit, exec);
        return Mathf.RoundToInt(dmg * mult);
    }

    int Incoming(int dmg)
    {
        RefreshPlayer();
        if (pstats == null) return dmg;
        float hpRatio = pstats.maxHp > 0 ? (float)pstats.currentHp / pstats.maxHp : 1f;
        if (Kw(AugmentKeyword.Overload) >= AugmentRules.SubStage1 && hpRatio <= 0.5f) dmg = Mathf.RoundToInt(dmg * 0.95f);   // [2026-12-03] 서브 2개
        return AdvancedIncoming(dmg);
    }

    float CritBonus(Health target)
    {
        float b = 0f;
        int lv = L("흐린 조준");
        if (lv > 0 && IsExecuteTarget(target)) b += ByLevel(lv, 0.10f, 0.15f, 0.20f);
        return b;
    }

    bool TakeForcedCrit()
    {
        if (!forcedCrit || CombatEvents.AbilityDamageInProgress) return false;
        forcedCrit = false;
        if (critSpark != null) { Destroy(critSpark); critSpark = null; }
        AugmentFx.Sparks(PCenter + Vector3.right * PFacing * 0.8f, CCombo, 10, 5f, 0.3f, 0f, 0.15f);   // 확정 치명타 순간 터짐
        return true;
    }

    GameObject critSpark;

    // ══════════════ 사건 ══════════════

    void OnHit(CombatEvents.HitInfo hi)
    {
        var st = StatusOf(hi.target);
        if (st == null) return;
        bool paused = Paused;

        if (!hi.fromAbility)
        {
            // 연격
            AddCombo(1 + ComboExtraOnHit(hi), hi.position);
            int lvBrain = L("예측 연산");
            if (lvBrain > 0)
            {
                comboSinceForced++;
                int need = (int)ByLevel(lvBrain, 5, 4, 3);
                if (comboSinceForced >= need && !forcedCrit)
                {
                    comboSinceForced = 0; forcedCrit = true;
                    // 무기 끝 노란 별빛 (치명타가 나갈 때까지 반짝임)
                    if (pc != null && critSpark == null)
                    {
                        using (QuietIf("예측 연산")) critSpark = AugmentFx.Orb(PCenter, CCombo, 0.22f);
                        var f = critSpark.AddComponent<FxFollow>(); f.target = pc.transform; f.offset = (PCenter - PPos) + new Vector3(0.75f * PFacing, 0f, -0.5f);
                    }
                }
            }
            if (critSpark != null) { var f = critSpark.GetComponent<FxFollow>(); if (f != null) f.offset = (PCenter - PPos) + new Vector3(0.75f * PFacing, 0f, -0.5f); }

            // 과열
            if (Kw(AugmentKeyword.Overheat) >= AugmentRules.Stage1 && Random.value < 0.10f) st.AddOverheat(1);
            int lvCoil = L("예열 코일");
            if (lvCoil > 0 && Random.value < ByLevel(lvCoil, 0.35f, 0.52f, 0.70f)) { st.AddOverheat(1); Proc("예열 코일"); }   // [2026-11-21] 25 → 35%

            // 균열
            if (Kw(AugmentKeyword.Fracture) >= AugmentRules.Stage1 && hi.isCrit) st.AddFracture(1);
            int lvProbe = L("균열 탐침");
            if (lvProbe > 0 && Time.time - st.lastProbe >= ByLevel(lvProbe, 0.5f, 0.35f, 0.25f)) { st.lastProbe = Time.time; st.AddFracture(1); Proc("균열 탐침"); }
            int lvSleep = L("잠재우기");
            if (lvSleep > 0 && ++st.hitCounter % 3 == 0)
            {
                st.AddFracture(2); Stagger(hi.target);
                using (QuietIf("잠재우기"))
                {
                    StunEnemy(hi.target, ByLevel(lvSleep, 0.4f, 0.6f, 0.8f), CFracture);
                    AugmentFx.Ring(EC(hi.target), CFracture, 1.1f, 0.3f, 0.07f);
                }
            }

            // 설득: 탈취 데이터를 실은 공격 → 크게 날리고, 날아간 적이 다른 적과 부딪치면 둘 다 피해
            int lvPersuade = L("설득");
            if (lvPersuade > 0 && Time.time >= persuadeReady && FragmentsBefore(AttackStart(hi)) > 0 && !IsBoss(hi.target) && UseFragment(AttackStart(hi)))   // 이번 공격으로 얻은 데이터는 이번 공격에 안 씀
            {
                persuadeReady = Time.time + 1f; Proc("설득");    // [2026-11-23] B안: 방출 중에만 쓰므로 2초 → 1초
                StartCoroutine(Persuade(hi.target, ByLevel(lvPersuade, 1.0f, 1.5f, 2.0f)));
            }

            // 멈춘 칼자국: 퍼즈 중 맞힌 자리 기록 (최대 6) — 그 자리에 하얀 구체가 멈춰 남음
            if (paused && L("멈춘 칼자국") > 0 && pauseMarks.Count < 6)
            {
                pauseMarks.Add(hi.position);
                using (QuietIf("멈춘 칼자국")) pauseMarkFx.Add(SheathMark(hi.position, Random.Range(-35f, 35f) + (PFacing < 0 ? 180f : 0f)));   // [2026-11-25] 공격용 참격 → 푸른 피격 참격(sword_hit 색 바꿈)이 멈춰 남음
            }

            AdvancedOnHit(hi, st, paused);
            Keyword5OnHit(hi);   // [2026-11-25] 처형 5 · 균열 5
        }
        else AdvancedOnAbilityHit(hi, st);
    }

    static readonly Color PersuadeGray = new Color(0.62f, 0.63f, 0.66f, 1f);   // [2026-11-25] 설득으로 날아가는 적의 잔상 · 파편 색

    IEnumerator Persuade(Health target, float ratio)
    {
        if (target == null) yield break;
        var rb = target.GetComponent<Rigidbody2D>();
        float dir = pc != null ? Mathf.Sign(target.transform.position.x - PPos.x) : 1f;
        // [2026-11-22] 적 AI · 피격 넉백이 속도를 덮어써 몇몇 적이 안 날아가던 문제 → 날아가는 동안 AI 정지
        var en = target.GetComponent<Enemy>();
        if (en != null) en.Fling(new Vector2(dir * 16f, 5f), 0.6f);
        else if (rb != null) rb.velocity = new Vector2(dir * 16f, 5f);
        bool quiet = IsCommon("설득");   // [2026-11-26] 조용한 연출 — 코루틴이라 yield 를 감싸지 않고 부를 때마다 감쌈
        using (AugmentFx.Hush(quiet)) AugmentFx.BodyFlash(target, CPlunder, 0.8f, 0.6f);
        float end = Time.time + 0.6f;
        // [2026-11-25] 날아가는 연출: 초록 빛줄 → 방출 상태 플레이어 연출(잔상 + 등 뒤 세모 파편)과 같은 방식, 색만 회색
        var esprite = target.GetComponentInChildren<SpriteRenderer>();
        float ghostT = 0f, shardT = 0f;
        while (Time.time < end && target != null && !target.IsDead)
        {
            ghostT -= Time.deltaTime; shardT -= Time.deltaTime;
            if (ghostT <= 0f && esprite != null) { ghostT = 0.08f; using (AugmentFx.Hush(quiet)) AugmentFx.Ghost(esprite, PersuadeGray, 0.35f, 0.5f); }
            if (shardT <= 0f)
            using (AugmentFx.Hush(quiet))
            {
                shardT = 0.05f;
                var col = target.GetComponent<Collider2D>();
                Bounds b = col != null ? col.bounds : new Bounds(EC(target), Vector3.one);
                float back = -dir;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = new Vector3(b.center.x + back * b.extents.x * Random.Range(0.3f, 0.9f), Random.Range(b.min.y + b.size.y * 0.2f, b.max.y), target.transform.position.z);
                    Vector2 v = new Vector2(back * Random.Range(2.5f, 5f), Random.Range(-0.4f, 1.4f));
                    AugmentFx.Shard(p, v, Color.Lerp(PersuadeGray, Color.white, Random.Range(0f, 0.35f)), Random.Range(0.45f, 0.8f), Random.Range(0.16f, 0.3f), esprite);
                }
            }
            foreach (var other in EnemiesIn(target.transform.position, 1.1f))
            {
                if (other == target) continue;
                AbilityHit(other, ratio, target.transform.position, 4f, 2f);
                AbilityHit(target, ratio, other.transform.position, 1f, 1f);
                using (AugmentFx.Hush(quiet)) AugmentFx.Burst((EC(target) + EC(other)) * 0.5f, CPlunder, 0.6f);
                yield break;
            }
            yield return null;
        }
    }

    void OnKill(Health h, Vector3 pos)
    {
        if (h == null || h.CompareTag("Player")) return;
        var st = h.GetComponent<EnemyStatus>();
        bool overheated = st != null && st.overheat > 0;
        bool maxHeat = st != null && st.IsHot;   // 과열 5스택 이상
        bool executed = st != null && st.lastHitWasExecute;

        // 과열 5개: 최대 스택인 적이 쓰러지면 폭발
        if (Has("붕괴 탄두") && maxHeat) Proc("붕괴 탄두");
        if ((Kw(AugmentKeyword.Overheat) >= AugmentRules.Stage3 || Has("붕괴 탄두")) && maxHeat) Explode(EFeet(h), 2f, 1.0f);   // [2026-11-21] 혈청 주입기도 이 폭발을 일으킴

        // 남은 불씨: 과열된 적 처치 → 가장 가까운 적에게 불씨가 튐 (주황 빛줄)
        int lvEmber = L("남은 불씨");
        if (lvEmber > 0 && overheated)
        {
            var best = Nearest(pos, 6f, h);
            if (best != null)
            {
                var target = best; Proc("남은 불씨"); 
                bool quiet = IsCommon("남은 불씨");
                // 불씨가 곡선으로 날아가 맞은 적에 과열
                using (AugmentFx.Hush(quiet))
                AugmentFx.Fly(EC(h), best.transform, OverheatColor, 1, 0.4f, () =>
                {
                    if (target != null && !target.IsDead) { StatusOf(target).AddOverheat((int)ByLevel(lvEmber, 2, 3, 4)); using (AugmentFx.Hush(quiet)) AugmentFx.Sparks(EC(target), OverheatColor, 8, 3f, 0.35f); }
                }, 0.24f, false);
            }
        }

        // 처형
        if (executed)
        {
            if (Kw(AugmentKeyword.Execute) >= AugmentRules.Stage3) PauseManager.Instance?.AddGauge(10f);
            int lvNext = L("다음 표적");
            if (lvNext > 0 && pstats != null)
            {
                nextAttackBonus = Mathf.Max(nextAttackBonus, ByLevel(lvNext, 0.30f, 0.45f, 0.60f));
                using (QuietIf("다음 표적")) StartCoroutine(SpeedBuff(2f, 1.2f, CExec));
                BuffIcon("다음 표적", 2f);
            }
        }

        // 탈취 데이터
        // [2026-11-21] 강탈 키워드가 있으면 처치마다 1개 (예전 20% 확률로는 거의 안 쌓였음), 기억 갈고리는 1개 더
        int got = 0;
        // [2026-11-29] 강탈 1개부터 처치마다 +1 (예전: 3개 이상부터 → 강탈 모듈 1~2개면 데이터가 안 쌓여 방출 모듈이 전혀 발동하지 않았음)
        if (Kw(AugmentKeyword.Plunder) > 0) { got++; StealStat(h); }   // [2026-12-03] 강탈 개편: 처치마다 [강탈] 1개 + 능력치 빼앗기 (단계 보너스 '1개 더'는 없앰)
        if (L("기억 갈고리") > 0) got++;
        if (got > 0) AddFragment(got, EC(h), 0);

        AdvancedOnKill(h, pos, st, overheated, maxHeat, executed);
        Keyword5OnKill(h, pos);   // [2026-11-25] 강탈 5: 처치한 적의 공격을 홀로그램으로
    }

    /// <summary>이동 속도 버프 — 그동안 헤네시 몸이 색으로 맥동</summary>
    IEnumerator SpeedBuff(float seconds, float mult, Color c)
    {
        bool quiet = AugmentFx.Quiet;   // [2026-11-26] 부른 순간의 조용한 연출 여부
        var s = pstats;
        if (s == null) yield break;
        object key = new object();
        s.AddSpeedModifier(key, mult);
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            if (pc != null) using (AugmentFx.Hush(quiet)) AugmentFx.BodyFlash(pc, c, 0.45f, 0.2f);
            yield return new WaitForSeconds(0.25f);
        }
        if (s != null) s.RemoveSpeedModifier(key);
    }

    /// <summary>과열 폭발 (반경 · 배율). 붕괴 탄두 · 수집가의 불꽃 반영</summary>
    void Explode(Vector3 pos, float radius, float ratio)
    {
        radius = ExplosionRadius(radius);
        bool serum = Has("붕괴 탄두");
        Vector3 mid = pos + Vector3.up * 0.6f;   // pos = 발밑
        AugmentFx.Burst(mid, OverheatColor, radius * 0.6f, 2f);
        if (AugmentFx.V2("FX2_Burst") == null) AugmentFx.Ring(pos + Vector3.up * 0.05f, OverheatColor, radius, 0.4f, 0.12f, 1, 0.45f);   // [v2] 터짐 프리팹에 바닥 고리가 있음
        if (serum) { AugmentFx.Ring(mid, CFracture, radius * 0.8f, 0.45f, 0.06f, 2); AugmentFx.Sparks(mid, CFracture, 10, 4f, 0.4f); }
        foreach (var e in EnemiesIn(mid, radius))
        {
            var es = StatusOf(e);
            if (Time.time < es.explodeImmuneUntil) continue;
            es.explodeImmuneUntil = Time.time + 1.5f;   // 폭발 연쇄 방지
            AbilityHit(e, ratio, pos, 4f, 2f);
            if (serum) es.SetFractureFull();
        }
        OnOverheatExplosion(pos);
    }

    void OnDashStart(Vector3 pos, float dir)
    {
        float extra = Kw(AugmentKeyword.Afterimage) >= AugmentRules.SubStage1 ? 0.5f : 0f;   // [2026-12-03] 서브 2개: 잔상 유지 + 0.5초
        int lvCloak = L("잔상 발생기");
        float ratio = lvCloak > 0 ? ByLevel(lvCloak, 0.4f, 0.6f, 0.8f) : 0.6f;
        if (lvCloak > 0) Proc("잔상 발생기");
        // [2026-11-21] 잔상 키워드가 있으면 대시 출발 자리에 기본 잔상 (1초 · 공격력 40%) — 잔상 증강이 스텔스 우의 없이도 돌아감
        //  스텔스 우의가 있으면 그 잔상이 강해짐 (1.5초 · 60~120%, 붉은색 + 나타날 때 붉은 폭발)
        // [2026-11-22] 스텔스 우의도 다른 잔상과 같은 푸른빛 (나타날 때 푸른 폭발)
        // [2026-11-22] 이번 대시에 고장난 비서 홀로그램이 같은 자리에 서면 잔상 그림은 그리지 않음 (두 그림이 겹쳐 지저분하던 문제) — 피해는 그대로
        bool drawGhost = !SecretaryWillSpawn();
        if (lvCloak > 0) using (QuietIf("잔상 발생기")) SpawnAfterimage(pos, 1.5f + extra, ratio, CAfter, true, drawGhost);
        // [2026-12-03] 잔상은 서브 키워드 — 키워드만으로 생기던 기본 잔상 없앰 (잔상은 모듈이 만듦)
        lastDashTime = Time.time;

        // 가스 분사(→ 불장판, 2026-12-03): 대시하는 자리에 작은 불꽃 폭발 (과열 색)
        if (L("가스 분사") > 0) using (QuietIf("가스 분사")) AugmentFx.Burst(DashFx(pos), OverheatColor, 0.45f, 1.4f);

        // 기억 갈고리: 데이터 하나를 써서 대시 경로를 꿰뚫음 — 청록 잔상이 빠르게 지워지며 이어붙는 대시 잔상
        int lvHook = L("기억 갈고리");
        if (lvHook > 0 && Time.time >= hookReady && UseFragment())
        {
            hookReady = Time.time + 1.5f; Proc("기억 갈고리");    // [2026-11-22] 대시마다 데이터를 써 버리지 않게 1.5초에 한 번
            pierceUntil = Time.time + 0.3f;
            pierceRatio = ByLevel(lvHook, 0.40f, 0.60f, 0.80f);   // [2026-12-02] 10/30/50% → 40/60/80% (데이터를 쓰는데 피해가 너무 작았음)
            pierced.Clear();
            using (QuietIf("기억 갈고리")) AugmentFx.GhostTrail(psprite, CTeal, 0.3f, 0.025f, 0.2f, 0.7f);
        }

        AdvancedOnDashStart(pos, dir);
        Keyword5OnDashStart(pos);   // [2026-11-25] 과열 5
    }

    static readonly Color CTeal = new Color(0.2f, 0.95f, 0.85f, 1f);
    float hookReady;   // [2026-11-22] 기억 갈고리 재사용 대기
    static readonly Color CloakRed = new Color(1f, 0.22f, 0.2f, 1f);

    void OnDashEnd(Vector3 pos)
    {
        int lvGas = L("가스 분사");
        if (lvGas > 0) using (QuietIf("가스 분사")) StartCoroutine(GasCloud(pos, ByLevel(lvGas, 2f, 3f, 4f) + (Kw(AugmentKeyword.Afterimage) >= AugmentRules.SubStage1 ? 0.5f : 0f)));   // [2026-12-03] 서브 잔상 2개: 대시가 남기는 것 유지 + 0.5초   // 연기는 yield 전에 만들어짐
        AdvancedOnDashEnd(pos);
        Keyword5OnDashEnd(pos);   // [2026-11-25] 과열 5: 대시한 길에 불길
    }

    // 가스: 어두운 붉은색, 가로로 넓게 (판정도 가로 4.2m × 세로 1.8m)
    // [2026-11-22] 더 밝고 진하게 (예전 0.42,0.05,0.04 는 어두운 배경에 묻혔음)
    static readonly Color GasColor = new Color(0.95f, 0.18f, 0.12f, 1f);
    const float GasWidth = 4.2f, GasHeight = 1.8f;

    // [2026-12-03] 가스 구름 → 불장판 (요청): 대시가 끝난 자리 바닥에 불길이 깔림. 판정(가로 4.2 × 세로 1.8) · 0.5초마다 [과열] 1개는 그대로
    //  그림 = 바닥 불길(AugmentFx.FloorGlow, 번제 불길과 같은 것) · 과열 색. 예전 가스 구름(KW2_Gas_Cloud · FxSmokePulse)은 안 씀 (파일은 그대로 둠)
    IEnumerator GasCloud(Vector3 pos, float seconds)
    {
        Vector3 at = GroundBelow(pos + (PFeet - PPos));   // [2026-12-07] 공중에서 대시가 끝나면 불장판이 떠 있던 것 → 아래 바닥 면에 붙임 (그림 · 판정 둘 다)
        AugmentFx.FloorGlow(at, GasWidth, OverheatColor, seconds);
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            foreach (var e in EnemiesInBox(at + Vector3.up * 0.6f, new Vector2(GasWidth, GasHeight))) StatusOf(e).AddOverheat(1);
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ── 잔상 (PauseAfterimage 셰이더로 헤네시 그림 복사) ──
    void SpawnAfterimage(Vector3 pos, float life, float ratio, Color? color = null, bool burst = false, bool drawGhost = true)
    {
        if (afterimagesAlive >= 6) return;
        StartCoroutine(Afterimage(pos, life, ratio * AfterimageDamageMul, true, color ?? CAfter, burst, drawGhost));
    }

    /// <summary>추진 부츠: 잔상 피해 +20% (Lv2 +30%, Lv3 +40%)</summary>
    float AfterimageDamageMul => 1f + (L("이단 분사") > 0 ? ByLevel(L("이단 분사"), 0.20f, 0.30f, 0.40f) : 0f)
                                   + (Kw(AugmentKeyword.Afterimage) >= AugmentRules.SubStage2 ? 0.20f : 0f);   // [2026-12-03] 서브 잔상 4개: 피해 + 20%

    IEnumerator Afterimage(Vector3 pos, float life, float ratio, bool canSplit, Color color, bool burst, bool drawGhost = true)
    {
        afterimagesAlive++;
        bool quiet = AugmentFx.Quiet;   // [2026-11-26] 부른 순간의 조용한 연출 여부
        var ghost = drawGhost ? AugmentFx.Ghost(psprite, color, life, 0.75f, false, psprite != null ? (Vector3?)(psprite.transform.position + (pos - PPos)) : null) : null;
        Vector3 center = pos + (PCenter - PPos);
        if (burst) AugmentFx.Burst(center, color, 0.55f, 1.2f);   // 스텔스 우의: 잔상이 나타날 때 폭발 (잔상 색 = 무채색 흰·회색, 2026-11-23)
        var hitSet = new HashSet<Health>();
        float end = Time.time + life;
        while (Time.time < end)
        {
            foreach (var e in EnemiesIn(center, 0.9f))
            {
                if (!hitSet.Add(e)) continue;
                AbilityHit(e, ratio * (Has("이단 분사") && IsExecuteTarget(e) ? 1.5f : 1f), pos, 2f, 1f);   // [2026-12-03] 추진 부츠(처형 · 잔상): [처형 대상]에게 × 1.5
                using (AugmentFx.Hush(quiet)) AugmentFx.Sparks(EC(e), color, 6, 3.5f, 0.25f, 0f, 0.13f);
                OnAfterimageHit(e, ghost != null ? ghost.transform : null);
                // 잔상 5개: 잔상이 적을 맞히면 잔상 하나 더 (동시에 최대 3)
                if (OldAfterimageSplit && canSplit && afterimagesAlive < 3)   // [2026-12-03] 서브 키워드: 예전 잔상 5개 '잔상 연쇄' 없앰
                    using (AugmentFx.Hush(quiet)) StartCoroutine(Afterimage(EFeet(e) + (PPos - PFeet) + new Vector3(Random.Range(-1f, 1f), 0f, 0f), 1.5f, ratio, false, color, burst, true));
            }
            yield return new WaitForSeconds(0.1f);
        }
        OnAfterimageEnd(center);
        afterimagesAlive--;
    }

    // ── 퍼즈 ──
    void OnPauseStart()
    {
        pauseMarks.Clear();
        foreach (var m in pauseMarkFx) if (m != null) Destroy(m);
        pauseMarkFx.Clear();
        AdvancedOnPauseStart();
        // [2026-11-25] 정리 터렛 (고장난 무동력 연산체): 제로포인트 시작 → 터렛 1개 (플레이어 탄은 제로포인트 중에도 날아감)
        int lvT = L("정리 터렛");
        if (lvT > 0) { SpawnTurret(ByLevel(lvT, 0.40f, 0.60f, 0.80f), CStasis); Proc("정리 터렛"); }
    }

    void OnPauseEnd()
    {
        Keyword5OnPauseEnd();   // [2026-11-25] 정지 5: 시간 충격파 (맨 앞 — 뒤의 처리에서 오류가 나도 빠지지 않게)
        // 멈춘 칼자국: 풀리는 순간 한꺼번에 터짐
        int lvSheath = L("멈춘 칼자국");
        if (lvSheath > 0 && pauseMarks.Count > 0)
        {
            float ratio = ByLevel(lvSheath, 0.3f, 0.45f, 0.6f);
            foreach (var p in pauseMarks)
            {
                using (QuietIf("멈춘 칼자국")) AugmentFx.Burst(p, new Color(0.45f, 0.7f, 1f), 0.5f);
                foreach (var e in EnemiesIn(p, 1.0f)) AbilityHit(e, ratio, p, 2f, 1f);
            }
            pauseMarks.Clear();
            foreach (var m in pauseMarkFx) if (m != null) Destroy(m);
            pauseMarkFx.Clear();
        }

        // 정지 3개: 화면 안 일반 적 경직 (파란 파동)
        if (Kw(AugmentKeyword.Stasis) >= AugmentRules.Stage2 && Camera.main != null)
        {
            if (pc != null) AugmentFx.Ring(PCenter, CStasis, 9f, 0.5f, 0.1f);
            foreach (var e in FindObjectsOfType<Enemy>())
            {
                Vector3 vp = Camera.main.WorldToViewportPoint(e.transform.position);
                if (vp.x >= 0 && vp.x <= 1 && vp.y >= 0 && vp.y <= 1) { e.OnHit(0); e.TintFlash(CStasis, 0.6f, 0.3f); }
            }
        }
        AdvancedOnPauseEnd();
    }

    // ── 방 ──
    void OnRoomLoaded(Room room, bool isStart)
    {
        lostThisRoom = 0;
        emergencyUsed = false;
        combo = 0;
        AdvancedOnRoomLoaded(room);
    }

    void OnRoomCleared(Room room)
    {
        RefreshPlayer();
        if (pstats == null) return;
        int heal = 0;
        int lvCan = L("비상식량");
        if (lvCan > 0)
        {
            Proc("비상식량");
            bool low = pstats.currentHp <= pstats.maxHp * 0.5f;
            heal += Mathf.RoundToInt(pstats.maxHp * (low ? ByLevel(lvCan, 0.08f, 0.11f, 0.15f) : 0.03f));   // [2026-11-25] 회복 축소 (회복 구가 계속 필요하게)
        }
        if (Kw(AugmentKeyword.Overload) >= AugmentRules.SubStage2) heal += Mathf.RoundToInt(lostThisRoom * 0.1f);   // [2026-12-03] 서브 4개
        if (heal > 0) using (AugmentFx.Hush(lvCan > 0 && IsCommon("비상식량") && Kw(AugmentKeyword.Overload) < AugmentRules.SubStage2)) HealPlayer(heal, HealGreen);
        lostThisRoom = 0;
        AdvancedOnRoomCleared(room);
    }

    void OnPlayerDamaged(int dmg)
    {
        lostThisRoom += dmg;
        RefreshPlayer();
        int lvOrgan = L("비상 이식");
        if (lvOrgan > 0 && !emergencyUsed && !organRegenRunning && pstats != null && pstats.currentHp > 0 && pstats.currentHp < pstats.maxHp * 0.3f)
        {
            emergencyUsed = true;
            StartOrganRegen(lvOrgan);
        }
        AdvancedOnPlayerDamaged(dmg);
    }

    // [2026-11-25] 급조된 장기: 체력 30% 이하일 때 회복 구를 얻었을 경우 즉시 발동 (방마다 한 번 제한과 따로, 지속 회복 중이면 겹치지 않음)
    void OnHealOrbTaken(float hpRatioBefore)
    {
        int lvOrgan = L("비상 이식");
        if (lvOrgan <= 0 || hpRatioBefore > 0.3f || organRegenRunning) return;
        if (Time.time < organOrbReady) return;   // [2026-11-26] 회복 구로 발동은 10초에 한 번 (예전엔 구마다 → 회복이 피해보다 많아짐)
        RefreshPlayer();
        if (pstats == null || pstats.currentHp <= 0) return;
        organOrbReady = Time.time + 10f;
        StartOrganRegen(lvOrgan);
    }

    bool organRegenRunning;
    float organOrbReady;
    void StartOrganRegen(int lvOrgan)
    {
        bool quiet = IsCommon("비상 이식");
        StartCoroutine(OrganRegen(ByLevel(lvOrgan, 0.01f, 0.015f, 0.02f), quiet));   // [2026-11-25] 회복 축소
        BuffIcon("비상 이식", 5f);
        using (AugmentFx.Hush(quiet))
        {
            AugmentFx.ScreenPulse(0.25f, 0.2f);
            if (pc != null) AugmentFx.Ring(PCenter, COverload, 2f, 0.4f, 0.1f, 2);
        }
    }

    IEnumerator OrganRegen(float perSecond, bool quiet = false)
    {
        organRegenRunning = true;
        yield return Regen(5f, perSecond, quiet);
        organRegenRunning = false;
    }

    IEnumerator Regen(float seconds, float perSecond, bool quiet = false)
    {
        for (int i = 0; i < Mathf.RoundToInt(seconds); i++)
        {
            yield return new WaitForSeconds(1f);
            if (pstats == null || pstats.currentHp <= 0) yield break;
            using (AugmentFx.Hush(quiet))
            {
                if (pc != null) AugmentFx.BodyFlash(pc, COverload, 0.5f, 0.3f);
                HealPlayer(Mathf.Max(1, Mathf.RoundToInt(pstats.maxHp * perSecond)), COverload);
            }
        }
    }
}
