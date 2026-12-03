using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// [2026-12-03 신규] 처형 키워드 스킬 '심판의 천칭'
//   시전 → 플레이어 뒤에 전방을 가리키는 거대한 손. 손가락이 까딱 → 화면 안 적들의 머리 위에 천칭이 생겨 한쪽 접시에 적이 걸림
//   bindDelay(1초) 뒤: 검지가 위로 → 적을 구속하고 공중으로 띄움 (보스는 구속 · 띄우기 없음)
//   그 뒤 firstHitDelay(2초): 검지가 아래로 까딱 → 천칭이 적 쪽으로 기울고, 양쪽 아래에서 창 두 자루가 X 자로 찌름 = 1번째 피해
//        (이때 체력과 상관없이 '처형 대상'으로 지정)
//   그 뒤 secondHitDelay(0.4초): 창이 내려벰 = 2번째 피해
//        일반 적: 체력이 executeHpRatio(50%) 이하면 처형 / 보스: '죄 사함 받으라'(받는 피해 + 50%, absolveDuration 8초) 부여
//   플레이어는 스킬 동안 자유롭게 움직일 수 있음. Skill 프리팹(Skill 컴포넌트와 같은 오브젝트)에 붙여서 사용.
//   [2026-12-03] 손 순서: 디졸브로 등장(1번 그림) → 2번 그림 + 천칭 등장 · 사슬 감기 → 4번 그림 + 위로 기울임(띄우기) → 3번 그림(무게 재기) → 디졸브로 퇴장
//   [2026-12-03] 천칭 = judgement(기둥 + 가로대) · judgementgit(접시) · 사슬(M_Judge_Chain, 최종 보스 사슬 복사본) / 창 대신 검(judgementsword)
//   [2026-12-03] 손 = index1~4 그림(검지가 정면 → 아래로 접히는 4단계)을 갈아 끼움 + 은하수 머티리얼(M_JudgeHand_Galaxy). 천칭 · 창은 아직 임시 도형 — 프리팹 FX_JudgeHand · FX_JudgeScale · FX_JudgeSpear 의 스프라이트만 바꾸면 됨. 움직임은 이 스크립트가 줌.
[RequireComponent(typeof(Skill))]
public class JudgementScaleSkill : MonoBehaviour, ISkillMaxDamage
{
    [Header("타이밍 (초)")]
    [Tooltip("시전 후 적을 구속하고 띄우기까지")]
    public float bindDelay = 1f;
    [Tooltip("구속 후 1번째 피해(창 X 자 찌르기)까지")]
    public float firstHitDelay = 2f;
    [Tooltip("1번째 피해 후 2번째 피해(내려베기)까지")]
    public float secondHitDelay = 0.8f;   // [2026-12-03] 0.4 → 0.8
    [Tooltip("2번째 피해 후 정리까지")]
    public float endTime = 0.6f;
    [Tooltip("시전 후 천칭이 나타나기까지 (손가락 까딱)")]
    public float scaleAppearDelay = 0.45f;
    [Tooltip("[2026-12-03] 손이 디졸브로 나타나고 사라지는 데 걸리는 시간")]
    public float handDissolveTime = 0.35f;
    [Tooltip("1번째 피해보다 이만큼 먼저 검지가 내려가고 천칭이 기욺")]
    public float weighLead = 0.7f;
    [Tooltip("[2026-12-03] 천칭이 기우는 데 걸리는 시간 (처음엔 빠르고 끝에서 느려짐)")]
    public float weighTime = 0.5f;
    [Tooltip("1번째 피해보다 이만큼 먼저 창이 나타나 찌르기 시작")]
    public float spearLead = 0.15f;

    [Header("피해 — 공격력 20 기준 값, 실제는 × (현재 공격력 / 20)")]
    public int firstDamage = 40;
    public int secondDamage = 60;

    [Header("처형")]
    [Tooltip("2번째 피해 뒤 일반 적의 체력이 이 비율 이하면 처형")]
    [Range(0f, 1f)] public float executeHpRatio = 0.5f;
    [Tooltip("1번째 피해가 붙이는 '처형 대상' 지정이 유지되는 시간 (0 = 죽을 때까지)")]
    public float executeMarkDuration = 8f;
    [Tooltip("보스에게 붙는 '죄 사함 받으라'(받는 피해 + 50%) 유지 시간")]
    public float absolveDuration = 8f;

    [Header("띄우기")]
    public float liftHeight = 1.6f;
    public float liftTime = 0.35f;
    [Tooltip("천칭이 기우는 각도 (적이 걸린 쪽이 내려감)")]
    public float tiltAngle = 14f;
    public float screenMargin = 0.3f;

    [Header("그림 프리팹 (비우면 그 부분 생략)")]
    public GameObject handPrefab;      // 자식 SpriteRenderer 하나. 오른쪽을 가리키는 그림
    [Tooltip("[2026-12-03] 손 그림 여러 장. 0 = 검지가 정면을 가리킴 … 마지막 = 검지가 가장 아래로 내려감")]
    public Sprite[] handFrames;
    [Tooltip("[2026-12-03] 적을 띄우는 동안 손 전체가 위로 들리는 각도")]
    public float handLiftTilt = 12f;
    public Vector2 handOffset = new Vector2(-3.4f, 2.4f);   // 플레이어 기준 (x = 바라보는 방향의 반대쪽이 음수)
    public GameObject scalePrefab;     // [2026-12-03] 자식: Beam(> Art · EndL · EndR) · PanL · PanR · ChainL · ChainR · ChainWrap. 루트 = 가로대 가운데(허브)
    public float scaleHeadGap = 1.7f;  // 적 머리 위로 가로대까지 (= 적을 묶은 사슬 길이)
    [Tooltip("[2026-12-03] 깃털 접시(가로대의 짧은 쪽)를 매단 사슬 길이")]
    public float panChainLength = 0.9f;
    [Header("사슬 물리 — 버렛 로프 (최종 보스 하수인 줄 MinionRope 와 같은 방식)")]
    [Tooltip("[2026-12-03] 사슬 한 줄의 점 개수 (많을수록 부드럽지만 무거움)")]
    [Range(4, 40)] public int chainPoints = 14;
    [Tooltip("[2026-12-03] 적을 묶은 사슬 길이 = 두 끝 거리 × 이 값 (1 보다 크면 늘어져 처짐)")]
    public float chainSlack = 1.04f;
    [Tooltip("[2026-12-03] 중력 (초당 속도 변화)")]
    public float chainGravity = 25f;
    [Tooltip("[2026-12-03] 출렁임 유지 (1 = 계속 출렁, 작을수록 빨리 가라앉음)")]
    [Range(0.8f, 1f)] public float chainDamping = 0.97f;
    [Tooltip("[2026-12-03] 길이 맞추기 반복 횟수 (많을수록 덜 늘어남)")]
    [Range(1, 40)] public int chainIterations = 15;
    [Tooltip("[2026-12-03] 사슬이 내려와 접시가 걸리는 데 걸리는 시간")]
    public float chainDropTime = 0.3f;
    [Tooltip("[2026-12-03] 적 몸을 감는 사슬: 감는 횟수 / 점 개수")]
    public float wrapTurns = 2f;
    public int wrapPoints = 40;   // [2026-12-03] 지금은 안 씀 (평평한 지그재그라 꺾이는 점만 씀)
    [Tooltip("[2026-12-03] 몸을 감는 사슬 크기 (예전 나선 크기 기준 배율)")]
    public float wrapSize = 0.6f;
    public GameObject spearPrefab;     // [2026-12-03] 지금은 검(judgementsword). 루트 기준 오른쪽이 칼끝
    public float spearReach = 4.5f;    // 창이 날아오는 거리
    public float spearSlashDrop = 1.3f;   // [2026-12-03] 지금은 안 씀 (내려베기가 폼멜을 축으로 도는 방식으로 바뀜)
    [Tooltip("[2026-12-03] 찌른 뒤 검 루트(칼끝 0.3 뒤)가 적 중심을 지나 들어가는 거리. 1.1 = 칼끝이 중심에서 1.4 (예전 0.7 의 2배)")]
    public float spearPierce = 1.1f;
    [Tooltip("[2026-12-03] 검 프리팹 루트 기준 칼끝 · 폼멜 위치 (루트의 X 축 = 칼끝 방향). 빌더가 그림 크기로 맞춤")]
    public float swordTipX = 0.3f;
    public float swordPommelX = -3.66f;
    [Tooltip("[2026-12-03] 내려벨 때 폼멜을 축으로 도는 각도")]
    public float slashSweep = 210f;   // [2026-12-03] 그림 기준: 칼끝이 위에서 반대쪽 아래까지 크게 돎
    [Tooltip("[2026-12-03] 도는 축의 위치: 0 = 폼멜, 1 = 칼끝. 0.14 = 손잡이 가운데(폼멜과 가드 사이)")]
    [Range(0f, 1f)] public float slashPivot = 0.14f;
    [Tooltip("[2026-12-03] 2타 직전 검을 휘두르는 데 걸리는 시간")]
    public float slashSwingTime = 0.2f;
    [Tooltip("[2026-12-03] 켜면 두 검을 바깥쪽으로 휘두름 (왼쪽 검 = 반시계, 오른쪽 검 = 시계 — 칼끝이 위를 지나 바깥으로). 끄면 예전처럼 안쪽 · 아래로")]
    public bool swingOutward = false;   // [2026-12-03] 기본 = 안쪽(적이 가운데): 왼쪽 검 시계 · 오른쪽 검 반시계

    [Header("핏빛 불 무늬 — FX_JudgeBlood 의 구체 재질(M_JudgeBlood_Core) [2026-12-03]")]
    [Tooltip("사슬 · 참격에 겹쳐 그릴 재질 (손 · 천칭 · 검 그림에는 같은 모양의 스프라이트용 M_Judge_EmberFlow 가 프리팹에 겹쳐 있음)")]
    public Material bloodFlowMat;
    public bool bloodFlowOnChains = true;
    public bool bloodFlowOnSlash = true;
    [Tooltip("사슬 위 무늬가 흐르는 속도 (사슬을 따라 X, 폭 방향 Y)")]
    public Vector2 chainFlow = new Vector2(0.6f, 0.05f);

    [Header("1타 찌르기 참격 — 검사 중간 보스 발도의 일직선 참격(FX_SwordsmanLineSlashEmber)을 붉게 바꾼 복사본 [2026-12-03]")]
    [Tooltip("검이 찌르는 순간, 찌르는 방향을 따라 적을 관통하는 일직선 참격 (비우면 없음)")]
    public GameObject thrustFxPrefab;
    public float thrustFxLength = 4.9f;   // [2026-12-03] 0.7배
    public float thrustFxThickness = 0.35f;
    public float thrustFxLife = 1.2f;

    [Header("1타 십자빛 — 두 검이 교차하는 점(적 중심)에서 깜빡이는 붉은 십자 (FX_JudgeCrossFlash) [2026-12-03]")]
    [Tooltip("1타 피해가 들어가는 순간 교차점에 생기는 십자빛 (비우면 없음)")]
    public GameObject crossFlashPrefab;
    [Tooltip("크기 배율")]
    public float crossFlashSize = 1f;
    [Tooltip("깜빡이는 시간(초). 지나면 새 빛은 멈추고 남은 빛이 사라진 뒤 지워짐")]
    public float crossFlashTime = 0.45f;
    [Tooltip("십자 회전(도). 0 = 바로 선 십자(+), 45 = 검이 교차하는 모양(X)")]
    public float crossFlashRotation = 0f;

    [Header("검 궤적 호 — 칼끝이 지나간 길 전체를 그리는 띠 [2026-12-03]")]
    [Tooltip("켜면 2타 때 칼끝이 지나간 길(slashSweep 전체)을 따라 초승달 모양 띠를 그림. 재질 = bloodFlowMat")]
    public bool swingArc = false;   // [2026-12-03] 끔 — 아래 '2타 궤적 참격'이 대신함
    [Tooltip("띠의 가장 굵은 곳(칼끝이 멈추는 쪽) 굵기")]
    public float swingArcWidth = 1.1f;
    [Tooltip("띠가 그려지는 반지름 = 축 ~ 칼끝 × 이 값 (1 = 칼끝, 띠의 가운데 선 기준)")]
    public float swingArcRadius = 0.88f;
    [Range(8, 80)] public int swingArcPoints = 48;

    [Header("참격 — 플레이어 검 참격 FX_Sword_Slash01 을 천칭 색으로 바꾼 복사본 [2026-12-03]")]
    [Tooltip("내려벨 때 폼멜을 중심으로 칼끝이 지나간 자리에 남는 참격 (비우면 없음)")]
    public GameObject slashFxPrefab;
    [Tooltip("참격 크기 = 호의 반지름(축 ~ 칼끝) × 이 값 (그림 전체의 가로 · 세로 중 큰 쪽 기준). 반원 호면 2")]
    public float slashFxSize = 2f;   // [2026-12-03] 반지름의 2배 = 반원 호의 지름
    [Tooltip("참격 그림의 중심을 축에서 부채꼴 가운데 방향으로 얼마나 (반지름 비율). 반원 호면 0.5")]
    public float slashFxReach = 0.5f;
    [Tooltip("[2026-12-03] 참격 자리를 통째로 옮김 (월드 단위, y 음수 = 아래로). 두 참격에 똑같이 적용")]
    public Vector2 slashFxOffset = Vector2.zero;
    [Tooltip("참격 회전 보정(도). 휘두르는 방향과 어긋나 보이면 90 단위로 돌려 맞춤")]
    public float slashFxRotation = 0f;
    [Tooltip("오른쪽 아래에서 온 검(반대 방향으로 휘두름)의 참격을 좌우로 뒤집기")]
    public bool slashFxMirrorB = true;   // [2026-12-03] 지금은 안 씀 — 반시계로 휘두르는 쪽 검의 참격이 자동으로 거울 모양이 됨
    [Tooltip("[2026-12-03] 참격을 위아래로 뒤집기")]
    public bool slashFxFlipY = true;
    [Tooltip("[2026-12-03] 두 참격의 자리를 서로 바꾸기 (왼쪽 검의 참격이 오른쪽 자리에, 오른쪽 검의 참격이 왼쪽 자리에)")]
    public bool slashFxSwapSides = true;
    public float slashFxLifetime = 0.8f;

    [Header("2타 궤적 참격 — 궤적 메쉬(judge_swing.fbx) + 검 1타 회색(Neutral) 재질 복사본 = FX_JudgeSwingSlash [2026-12-03]")]
    [Tooltip("휘두를 때 손잡이 축에 놓이는 궤적 참격 (비우면 없음). 메쉬 = 축이 원점 · 반지름 1 · 0도에서 시계 방향 210도")]
    public GameObject swingFxPrefab;
    [Tooltip("크기 = 축 ~ 칼끝 × 이 값 (1 = 참격 바깥 테두리가 칼끝이 지나간 길과 겹침)")]
    public float swingFxScale = 1f;
    [Tooltip("회전 보정(도). 궤적이 검보다 앞서거나 뒤처져 보이면 조절 (두 검에 거울 대칭으로 적용)")]
    public float swingFxRotation = 0f;
    [Tooltip("켜면 굵은 쪽이 휘두르기 시작하는 쪽으로 감 (기본 = 굵은 쪽이 칼끝이 멈추는 쪽)")]
    public bool swingFxThickAtStart = false;
    public float swingFxLifetime = 0.8f;
    [ColorUsage(true, true)] public Color fxColor = new Color(1.6f, 0.35f, 0.45f, 1f);

    [Header("효과음 (선택)")]
    public AudioClip bindSfx, firstHitSfx, secondHitSfx, executeSfx;
    [Range(0f, 1f)] public float bindSfxVolume = 0.7f;   // [2026-12-03] 사슬 소리 크기 (0.4 → 0.7, 선명하게)
    [Tooltip("[2026-12-03] 사슬 소리를 몇 번 낼지 (최대 2번으로 제한)")]
    public int bindSfxCount = 2;
    public float bindSfxGap = 0.2f;            // 소리 사이 간격(초)
    public float bindSfxPitchJitter = 0.06f;   // 낼 때마다 음높이를 이만큼 무작위로 다르게 (0.15 → 0.06)
    public float bindSfxPitch = 0.75f;         // [2026-12-03] 기준 음높이 (1 = 원래. 높게 들려서 낮춤)

    // [2026-12-03] 사슬 소리: 음높이를 조금씩 바꿔 bindSfxCount 번
    IEnumerator BindSfxRoutine()
    {
        int n = Mathf.Clamp(bindSfxCount, 1, 2);
        for (int i = 0; i < n; i++)
        {
            SkillSfx.PlayPitched(bindSfx, bindSfxVolume, bindSfxPitch, bindSfxPitchJitter);
            if (i < n - 1) yield return new WaitForSeconds(bindSfxGap);
        }
    }
    // [2026-12-03] 타격 소리 크기 (측정 음량 기준으로 맞춤)
    [Range(0f, 1f)] public float firstHitSfxVolume = 0.8f, secondHitSfxVolume = 0.8f, executeSfxVolume = 0.85f;

    public int MaxDamage(Stats caster) => Skill.ScaleByAtk(firstDamage, caster) + Skill.ScaleByAtk(secondDamage, caster);

    class Target
    {
        public Health h; public Enemy e; public Rigidbody2D rb; public Collider2D col; public bool boss;
        public float savedGravity; public bool bound;
        public Vector3 basePos; public float lift, weigh;   // lift 0~1 (띄움), weigh 0~1 (기욺)
        public int side = 1;                                 // [2026-12-03] 적이 묶이는 쪽 = 가로대의 긴 쪽(오른쪽, +1). 깃털 접시는 짧은 쪽(왼쪽)
        public Transform scale, beam, panL, panR, endL, endR;
        public LineRenderer chainL, chainR, wrap; public float chainW, wrapW;   // [2026-12-03] 사슬
        public float chainGrow, wrapGrow;                                        // 0~1: 사슬이 내려온 정도 / 몸을 감은 정도
        public Renderer[] rends, rendsSword;
        public VerletRope ropeMine = new VerletRope(), ropeOther = new VerletRope();   // [2026-12-03] 적 쪽 사슬 / 깃털 접시 사슬                             // [2026-12-03] 디졸브 대상 / 출렁임 위상
        public Transform spearA, spearB;
        public LineRenderer arcA, arcB;   // [2026-12-03] 검 궤적 호
        public bool Alive => h != null && !h.IsDead && h.gameObject.activeInHierarchy;
    }

    readonly List<Target> targets = new List<Target>();
    PlayerController pc; Stats stats; Camera cam; int enemyMask;
    Transform hand; SpriteRenderer handSr; SpriteRenderer[] handSrs;   // [2026-12-03] handSrs = 손 그림 + 그 위 Ember(불 무늬) 겹
    int handFrame; float handTilt;
    MaterialPropertyBlock handBlock;   // [2026-12-03] 손 디졸브 값 전달용
    const float DissolveShown = -0.3f, DissolveGone = 1.05f;
    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    static readonly int DissolveAmountId = Shader.PropertyToID("_DissolveAmount");   // [2026-12-03] AdditiveFlow 디졸브 (0 = 다 보임, 1 = 다 사라짐)
    static readonly int MainFlowId = Shader.PropertyToID("_MainFlow");
    MaterialPropertyBlock fadeBlock;   // [2026-12-03] 천칭 · 사슬 · 검 디졸브 값 전달용
   // [2026-12-03] 지금 손 그림 번호 / 손 전체 기울기(도)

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

    int Dmg(int baseDamage)
    {
        Skill sk = GetComponent<Skill>();
        float scale = sk != null ? sk.damageScale : 1f;
        return Mathf.Max(1, Mathf.RoundToInt(Skill.ScaleByAtk(baseDamage, stats) * scale));
    }

    IEnumerator Run()
    {
        int facing = pc.transform.lossyScale.x < 0f ? -1 : 1;
        Vector3 origin = pc.transform.position;

        // ── 손: 플레이어 뒤, 전방을 가리킴 ──
        if (handPrefab != null)
        {
            hand = Instantiate(handPrefab, origin + new Vector3(handOffset.x * facing, handOffset.y, 0f), Quaternion.identity).transform;
            if (facing < 0) { var s = hand.localScale; s.x = -s.x; hand.localScale = s; }
            handSr = hand.GetComponentInChildren<SpriteRenderer>();
            handSrs = hand.GetComponentsInChildren<SpriteRenderer>(true);
            SetHandFrame(2);                    // [2026-12-03] index3(검지를 비스듬히 내림)으로 시작
            SetHandDissolve(DissolveGone);
            StartCoroutine(HandDissolve(DissolveGone, DissolveShown));   // [2026-12-03] 디졸브로 등장
        }
        yield return new WaitForSeconds(scaleAppearDelay);
        SetHandFrame(3);                        // [2026-12-03] index4(검지가 아래) → 천칭 표식 등장

        // ── 천칭: 화면 안 적들의 머리 위 ──
        foreach (var h in OnScreenEnemies())
        {
            var t = new Target { h = h, e = h.GetComponent<Enemy>(), rb = h.GetComponent<Rigidbody2D>(), boss = h.GetComponent<BossController>() != null };
            t.col = h.GetComponent<Collider2D>(); if (t.col == null) t.col = h.GetComponentInChildren<Collider2D>();
            t.side = 1;   // [2026-12-03] 적은 늘 긴 쪽
            t.basePos = h.transform.position;
            if (scalePrefab != null)
            {
                t.scale = Instantiate(scalePrefab).transform;
                t.beam = t.scale.Find("Beam");
                // [2026-12-03] 접시는 루트 바로 아래(스크립트가 월드 위치를 줌), 가로대 양 끝은 Beam 아래 EndL · EndR
                t.panL = t.scale.Find("PanL"); t.panR = t.scale.Find("PanR");
                if (t.beam != null) { t.endL = t.beam.Find("EndL"); t.endR = t.beam.Find("EndR"); }
                t.chainL = Line(t.scale, "ChainL"); t.chainR = Line(t.scale, "ChainR"); t.wrap = Line(t.scale, "ChainWrap");
                if (bloodFlowOnChains) { AddBloodFlow(t.chainL, true); AddBloodFlow(t.chainR, true); AddBloodFlow(t.wrap, true); }   // [2026-12-03]
                if (t.chainL != null) t.chainW = t.chainL.widthMultiplier;
                if (t.wrap != null) { t.wrapW = t.wrap.widthMultiplier; t.wrap.positionCount = 0; }
                PlaceScale(t);
                t.rends = t.scale.GetComponentsInChildren<Renderer>(true);
                SetFade(t.rends, 1f);   // [2026-12-03] 디졸브로 등장 (아래 Animate)
            }
            targets.Add(t);
        }
        // [2026-12-03] 사슬이 내려와 접시가 걸리고, 띄우기 전까지 적의 몸을 감음
        float untilBind = Mathf.Max(0f, bindDelay - scaleAppearDelay);
        float drop = Mathf.Min(chainDropTime, untilBind);
        yield return Animate(drop, u => { foreach (var t in targets) { t.chainGrow = Ease(u); SetFade(t.rends, 1f - u); } });
        foreach (var t in targets) SetFade(t.rends, 0f);
        foreach (var t in targets) t.wrapGrow = 1f;   // [2026-12-03] 휘감는 동작 없이 사슬이 걸리자마자 바로 감김
        yield return new WaitForSeconds(Mathf.Max(0f, untilBind - drop));
        foreach (var t in targets) { t.chainGrow = 1f; t.wrapGrow = 1f; }

        // ── 구속 + 띄우기: 4번 그림 + 손을 위로 조금 기울임 → 천칭이 적을 끌고 올라감 ──
        SetHandFrame(0);                        // [2026-12-03] index1(검지가 정면) → 천칭을 위로 들어올림
        StartCoroutine(TiltTo(handLiftTilt, liftTime));
        if (bindSfx != null) StartCoroutine(BindSfxRoutine());
        float holdFor = firstHitDelay + secondHitDelay + 0.15f;
        foreach (var t in targets)
        {
            if (!t.Alive) continue;
            t.basePos = t.h.transform.position;
            if (t.boss || t.e == null) continue;   // 보스는 구속 · 띄우기 없음 (천칭만 따라다님)
            t.bound = true;
            t.e.Stun(holdFor);
            if (t.rb != null) { t.savedGravity = t.rb.gravityScale; t.rb.gravityScale = 0f; t.rb.velocity = Vector2.zero; }
        }
        yield return Animate(liftTime, u => { foreach (var t in targets) t.lift = Ease(u); });

        yield return new WaitForSeconds(Mathf.Max(0f, firstHitDelay - liftTime - weighLead));

        // ── 무게 재기: 검지가 아래로 → 적 쪽 접시가 내려감 ──
        SetHandFrame(2);                        // [2026-12-03] index3(다시 비스듬히 내림) → 천칭이 기울어짐
        StartCoroutine(TiltTo(0f, 0.14f));
        // [2026-12-03] 처음엔 빠르게 기울고 끝에서 천천히 멈춤 (Ease Out). 사슬은 물리로 따라 출렁임
        yield return Animate(weighTime, u => { foreach (var t in targets) t.weigh = EaseOut(u); });
        StartCoroutine(HandDissolve(DissolveShown, DissolveGone));   // [2026-12-03] 무게를 재고 나면 손은 디졸브로 퇴장
        StopDrips(hand);                                              // [2026-12-03] 핏방울도 그만 떨어짐
        yield return new WaitForSeconds(Mathf.Max(0f, weighLead - weighTime - spearLead));

        // ── 창 두 자루가 양쪽 아래에서 X 자로 ──
        foreach (var t in targets)
        {
            if (!t.Alive || spearPrefab == null) continue;
            t.spearA = Instantiate(spearPrefab).transform;
            t.spearB = Instantiate(spearPrefab).transform;
        }
        yield return Animate(spearLead, u => { foreach (var t in targets) PlaceSpears(t, u, 0f); });

        // 1번째 피해 + 처형 대상 지정 (체력 기준 무시)
        bool first = true;
        foreach (var t in targets)
        {
            if (!t.Alive) continue;
            Vector3 c = Center(t);
            if (Hitbox.DealDirectHit(t.h, Dmg(firstDamage), stats, c.x >= pc.transform.position.x ? 1 : -1, 0f, 0f, c, null, null, "Judgement", true))
            {
                if (first) SkillSfx.Play(firstHitSfx, firstHitSfxVolume);   // [2026-12-03] 크기 조절하려고 직접 재생
                first = false;
            }
            if (!t.Alive) continue;
            var st = AugmentRuntime.StatusOf(t.h);
            if (st != null)
            {
                st.forcedExecuteUntil = executeMarkDuration > 0f ? Time.time + executeMarkDuration : float.MaxValue;
                st.RefreshBadge();
            }
            AugmentFx.Sparks(c, fxColor, 8, 4f, 0.35f, 4f, 0.14f);
            SpawnThrust(c, 45f); SpawnThrust(c, 135f);   // [2026-12-03] 두 검이 찌르는 방향대로 일직선 참격
            SpawnCrossFlash(c);                          // [2026-12-03] 교차점에 붉은 십자빛 점멸
        }

        // 내려베기 (2번째 피해 직전 0.12초 동안 창이 아래로 훑음)
        float sweep = Mathf.Min(slashSwingTime, secondHitDelay);
        yield return new WaitForSeconds(secondHitDelay - sweep);
        foreach (var t in targets)   // [2026-12-03] 휘두르기 시작할 때 참격을 남김
        {
            if (!t.Alive || t.spearA == null || t.spearB == null) continue;
            Vector3 cc = Center(t);
            float sA = SignA, sB = -SignA;
            Vector3 spotA = SlashSpot(cc, 45f, sA), spotB = SlashSpot(cc, 135f, sB);
            spotA += (Vector3)slashFxOffset; spotB += (Vector3)slashFxOffset;   // [2026-12-03]
            // 참격 그림은 원래 시계 방향 궤적 → 반시계로 휘두르는 검의 참격만 거울처럼 뒤집음
            SpawnSlash(cc, 45f, sA, sA > 0f, slashFxSwapSides ? spotB : spotA);
            SpawnSlash(cc, 135f, sB, sB > 0f, slashFxSwapSides ? spotA : spotB);
            SpawnSwing(cc, 45f, sA); SpawnSwing(cc, 135f, sB);   // [2026-12-03] 궤적 참격
            // (참격 그림: 원래 시계 방향 호 · 굵은 쪽이 시작점 → slashFxFlipY 로 굵은 쪽을 칼끝이 멈추는 쪽으로)
        }
        yield return Animate(sweep, u => { foreach (var t in targets) PlaceSpears(t, 1f, u); });

        // 2번째 피해 → 일반 적: 체력 50% 이하면 처형 / 보스: 죄 사함 받으라
        first = true;
        bool executedAny = false;
        foreach (var t in targets)
        {
            if (!t.Alive) continue;
            Vector3 c = Center(t);
            if (Hitbox.DealDirectHit(t.h, Dmg(secondDamage), stats, c.x >= pc.transform.position.x ? 1 : -1, 0f, 0f, c, null, null, "JudgementFinal", true))
            {
                if (first) SkillSfx.Play(secondHitSfx, secondHitSfxVolume);   // [2026-12-03]
                first = false;
            }
            if (!t.Alive) continue;
            var st = AugmentRuntime.StatusOf(t.h);
            if (t.boss)
            {
                if (st != null) { st.absolvedUntil = Time.time + absolveDuration; st.RefreshBadge(); }
                AugmentFx.Ring(c, fxColor, 2.2f, 0.5f, 0.1f, 2, 1f);
            }
            else
            {
                var hs = t.h.GetComponent<Stats>();
                if (hs != null && hs.maxHp > 0 && hs.currentHp <= hs.maxHp * executeHpRatio)
                {
                    if (st != null) st.lastHitWasExecute = true;   // 처형으로 죽은 것으로 침 (처형 계열 증강이 발동)
                    var sr = AugmentFx.PlayerSprite(t.h);
                    if (sr != null) AugmentFx.Ghost(sr, fxColor, 0.5f, 0.9f);
                    Release(t);
                    t.h.TakeDamage(hs.currentHp + 1, facing, 0f, 0f);
                    executedAny = true;
                }
            }
        }
        foreach (var t in targets)   // [2026-12-03] 궤적 호는 타서 사라짐
        {
            if (t.arcA != null) StartCoroutine(FadeArc(t.arcA));
            if (t.arcB != null) StartCoroutine(FadeArc(t.arcB));
        }
        if (executedAny) SkillSfx.Play(executeSfx, executeSfxVolume);

        // ── 정리 ──
        foreach (var t in targets) Release(t);
        foreach (var t in targets) { StopDrips(t.spearA); StopDrips(t.spearB); }   // [2026-12-03] 검의 핏방울 그만
        // [2026-12-03] 천칭 · 사슬 · 검 모두 디졸브로 사라짐
        foreach (var t in targets)
        {
            if (t.spearA != null) t.rendsSword = Join(t.spearA.GetComponentsInChildren<Renderer>(true), t.spearB != null ? t.spearB.GetComponentsInChildren<Renderer>(true) : null);
        }
        yield return Animate(Mathf.Max(0.05f, endTime), u =>
        {
            foreach (var t in targets) { SetFade(t.rends, u); SetFade(t.rendsSword, u); }
        });
        Destroy(gameObject);
    }

    // 구속된 적을 그 자리(띄운 높이)에 붙들고, 천칭이 따라다니게
    void LateUpdate()
    {
        foreach (var t in targets)
        {
            // [2026-12-03] 적이 죽으면 천칭은 그 자리에 남아 마지막에 디졸브로 사라짐 (몸을 감던 사슬만 치움)
            if (!t.Alive) { if (t.wrap != null) t.wrap.positionCount = 0; continue; }
            if (t.bound)
            {
                float drop = Arm(t) * Mathf.Sin(tiltAngle * Mathf.Deg2Rad) * t.weigh;
                Vector3 p = t.basePos + Vector3.up * (liftHeight * t.lift - drop);
                if (t.rb != null) { t.rb.velocity = Vector2.zero; t.rb.position = p; }
                t.h.transform.position = p;
            }
            PlaceScale(t);
        }
    }

    // [2026-12-03] 천칭 배치: 루트 = 가로대 가운데(허브). 가로대의 긴 쪽 끝이 적 머리 위에 오도록 놓음
    //   긴 쪽: 사슬이 내려와 적을 묶음(접시 없음) / 짧은 쪽: 깃털이 놓인 접시가 사슬에 매달림
    //   [2026-12-03] 기둥(Post)은 그대로, 바퀴 + 저울대(Beam)만 허브를 축으로 기욺. 사슬 두 줄은 버렛 로프로 계산
    void PlaceScale(Target t)
    {
        if (t.scale == null) return;
        Bounds b = t.col != null ? t.col.bounds : new Bounds(t.h.transform.position + Vector3.up, new Vector3(1f, 2f, 0f));
        float arm = Arm(t);
        float drop = arm * Mathf.Sin(tiltAngle * Mathf.Deg2Rad) * t.weigh;
        // 적 쪽 끝이 내려간 만큼은 구속된 적이 같이 내려가므로 가로대 높이는 그대로
        t.scale.position = new Vector3(b.center.x - t.side * arm, b.max.y + scaleHeadGap + (t.bound ? drop : 0f), t.h.transform.position.z);
        if (t.beam != null) t.beam.localRotation = Quaternion.Euler(0f, 0f, -t.side * tiltAngle * t.weigh);

        Transform endMine = t.side > 0 ? t.endR : t.endL, endOther = t.side > 0 ? t.endL : t.endR;
        Transform panOther = t.side > 0 ? t.panL : t.panR;
        LineRenderer chainMine = t.side > 0 ? t.chainR : t.chainL, chainOther = t.side > 0 ? t.chainL : t.chainR;
        if (endMine == null || endOther == null) return;
        Vector3 eMine = endMine.position, eOther = endOther.position;

        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);   // 시간 정지 중(0)엔 계산을 멈추고 두 끝만 붙여 둠

        // 적 쪽 사슬: 가로대 끝 ↔ 적 머리, 두 끝 고정 (줄 길이 = 거리 × chainSlack)
        Vector3 head = new Vector3(b.center.x, b.max.y - 0.1f, eMine.z);
        Vector2 tip = Vector3.Lerp(eMine, head, t.chainGrow);
        t.ropeMine.Step(eMine, tip, Vector2.Distance(eMine, tip) * chainSlack, dt, this);
        t.ropeMine.Draw(chainMine, eMine.z);

        // 깃털 접시 사슬: 짧은 쪽 끝에만 고정, 아래 끝은 접시가 매달린 채 자유롭게 흔들림
        t.ropeOther.Step(eOther, null, Mathf.Max(0.02f, panChainLength * t.chainGrow), dt, this);
        t.ropeOther.Draw(chainOther, eOther.z);
        if (panOther != null)
        {
            Vector2 endP = t.ropeOther.End;
            panOther.position = new Vector3(endP.x, endP.y, eOther.z);
            panOther.rotation = Quaternion.identity;   // 접시는 늘 똑바로
            panOther.gameObject.SetActive(t.chainGrow > 0.02f);
        }

        // [2026-12-03] 몸을 감는 사슬: 원형(나선) 대신 그림 그대로 평평하게 — 몸 앞을 좌우로 오가는 지그재그 (wrapTurns 번 감음)
        //   크기 = 예전 나선의 폭 · 높이 × wrapSize, 가운데는 그대로
        if (t.wrap != null)
        {
            if (t.wrapGrow <= 0f) { t.wrap.positionCount = 0; return; }
            int seg = Mathf.Max(1, Mathf.RoundToInt(wrapTurns * 2f));
            float rx = (b.extents.x + 0.12f) * wrapSize;
            float top0 = b.max.y - 0.1f, bottom0 = b.center.y - b.extents.y * 0.35f;
            float midY = (top0 + bottom0) * 0.5f, halfH = (top0 - bottom0) * 0.5f * wrapSize;
            t.wrap.positionCount = seg + 1;
            for (int i = 0; i <= seg; i++)
            {
                float x = b.center.x + (i % 2 == 0 ? -rx : rx);
                float y = midY + halfH - 2f * halfH * i / seg;
                t.wrap.SetPosition(i, new Vector3(x, y, eMine.z));
            }
        }
    }

    // [2026-12-03] 버렛 로프 — 최종 보스 하수인 줄(MinionRope)과 같은 계산 (물리 관절 없이 스크립트로)
    //   줄을 점 여러 개로 나누고, 매 프레임 ① 관성 + 중력으로 점을 움직인 뒤 ② 점 사이 길이를 정해진 값으로 여러 번 맞춤
    //   pinB 가 있으면 두 끝 고정(적 쪽 사슬), 없으면 한쪽만 고정되고 다른 끝은 매달려 흔들림(깃털 접시 사슬)
    public class VerletRope
    {
        Vector2[] pos, prev;
        Vector2 lastA;
        public Vector2 End => pos != null ? pos[pos.Length - 1] : Vector2.zero;

        void Reset(Vector2 a, Vector2 b, int n)
        {
            pos = new Vector2[n]; prev = new Vector2[n];
            for (int i = 0; i < n; i++) { pos[i] = Vector2.Lerp(a, b, i / (float)(n - 1)); prev[i] = pos[i]; }
            lastA = a;
        }

        public void Step(Vector2 a, Vector2? pinB, float length, float dt, JudgementScaleSkill s)
        {
            int n = Mathf.Max(2, s.chainPoints);
            Vector2 guessB = pinB ?? a + Vector2.down * length;
            if (pos == null || pos.Length != n || (a - lastA).magnitude > 3f) Reset(a, guessB, n);   // 처음 · 순간이동이면 곧게 다시 폄
            lastA = a;
            if (dt > 0f)
            {
                // ① 관성 + 중력 (고정된 끝은 빼고)
                Vector2 g = Vector2.down * s.chainGravity * dt * dt;
                int last = pinB.HasValue ? n - 1 : n;
                for (int i = 1; i < last; i++)
                {
                    Vector2 v = (pos[i] - prev[i]) * s.chainDamping;
                    prev[i] = pos[i];
                    pos[i] += v + g;
                }
                // ② 길이 맞추기
                float seg = length / (n - 1);
                for (int k = 0; k < s.chainIterations; k++)
                {
                    pos[0] = a;
                    if (pinB.HasValue) pos[n - 1] = pinB.Value;
                    for (int i = 0; i < n - 1; i++)
                    {
                        Vector2 d = pos[i + 1] - pos[i];
                        float len = d.magnitude;
                        if (len < 1e-5f) continue;
                        Vector2 fix = d * ((len - seg) / len);
                        bool fixedA = i == 0, fixedB = pinB.HasValue && i + 1 == n - 1;
                        if (fixedA && fixedB) continue;
                        if (fixedA) pos[i + 1] -= fix;
                        else if (fixedB) pos[i] += fix;
                        else { pos[i] += fix * 0.5f; pos[i + 1] -= fix * 0.5f; }
                    }
                }
            }
            pos[0] = a;
            if (pinB.HasValue) pos[n - 1] = pinB.Value;
        }

        public void Draw(LineRenderer l, float z)
        {
            if (l == null || pos == null) return;
            if (l.positionCount != pos.Length) l.positionCount = pos.Length;
            for (int i = 0; i < pos.Length; i++) l.SetPosition(i, new Vector3(pos[i].x, pos[i].y, z));
        }
    }

    // [2026-12-03] 디졸브 (0 = 다 보임, 1 = 다 사라짐): 스프라이트는 SG_SpriteDissolve 의 _Dissolve(-0.3 ~ 1.05), 사슬은 FBRopeChain 의 _Dissolve(0 ~ 1)
    void SetFade(Renderer[] rends, float k)
    {
        if (rends == null) return;
        if (fadeBlock == null) fadeBlock = new MaterialPropertyBlock();
        foreach (var r in rends)
        {
            if (r == null) continue;
            r.GetPropertyBlock(fadeBlock);
            fadeBlock.SetFloat(DissolveId, r is LineRenderer ? Mathf.Clamp01(k) : Mathf.Lerp(DissolveShown, DissolveGone, k));
            fadeBlock.SetFloat(DissolveAmountId, Mathf.Clamp01(k));   // [2026-12-03] 겹친 핏빛 무늬(AdditiveFlow)의 디졸브
            r.SetPropertyBlock(fadeBlock);
        }
    }

    // [2026-12-03] 렌더러에 핏빛 무늬 재질을 하나 더 얹음 (재질 칸이 메쉬보다 많으면 마지막 메쉬를 그 재질로 한 번 더 그림)
    void AddBloodFlow(Renderer r, bool alongLine)
    {
        if (r == null || bloodFlowMat == null) return;
        var mats = r.sharedMaterials;
        foreach (var m in mats) if (m == bloodFlowMat) return;
        var list = new List<Material>(mats) { bloodFlowMat };
        r.sharedMaterials = list.ToArray();
        if (alongLine)   // 사슬: 무늬가 줄을 따라 흐르게
        {
            if (fadeBlock == null) fadeBlock = new MaterialPropertyBlock();
            r.GetPropertyBlock(fadeBlock);
            fadeBlock.SetVector(MainFlowId, new Vector4(chainFlow.x, chainFlow.y, 0f, 0f));
            r.SetPropertyBlock(fadeBlock);
        }
    }

    IEnumerator FadeSlashBlood(Renderer[] rs, float life)
    {
        var mpb = new MaterialPropertyBlock();
        yield return Animate(Mathf.Max(0.05f, life * 0.95f), u =>
        {
            float d = Mathf.Clamp01((u - 0.35f) / 0.65f);   // 처음 35% 는 그대로, 그 뒤 타서 사라짐
            foreach (var r in rs)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(DissolveAmountId, d);
                r.SetPropertyBlock(mpb);
            }
        });
    }

    // [2026-12-03] 1타 일직선 참격: 선 가운데 = 적 중심, z 회전 = 찌르는 각도, 크기 x = 길이 · y = 굵기 (검사 중간 보스 SpawnLineSlash 와 같은 방식)
    // [2026-12-03] 1타: 두 검의 교차점(적 중심)에 깜빡이는 십자빛. 프리팹이 스스로 깜빡이고(짧은 빛을 연달아 냄), 여기선 놓고 · 멈추고 · 지움
    void SpawnCrossFlash(Vector3 c)
    {
        if (crossFlashPrefab == null) return;
        Transform fx = Instantiate(crossFlashPrefab, c, Quaternion.Euler(0f, 0f, crossFlashRotation)).transform;
        fx.localScale *= crossFlashSize;
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())   // 빌보드 입자는 트랜스폼 회전을 안 따르므로 시작 회전으로
        { var main = ps.main; main.startRotation = -crossFlashRotation * Mathf.Deg2Rad; }
        StartCoroutine(StopCrossFlash(fx.gameObject));
    }

    IEnumerator StopCrossFlash(GameObject fx)
    {
        yield return new WaitForSeconds(crossFlashTime);
        if (fx == null) yield break;
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(fx, 0.5f);
    }

    void SpawnThrust(Vector3 c, float angle)
    {
        if (thrustFxPrefab == null) return;
        GameObject g = Instantiate(thrustFxPrefab, new Vector3(c.x, c.y, 0f), Quaternion.Euler(0f, 0f, angle));
        g.transform.localScale = new Vector3(Mathf.Max(0.01f, thrustFxLength), Mathf.Max(0.01f, thrustFxThickness), 1f);
        var mpb = new MaterialPropertyBlock();
        foreach (var r in g.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (r.gameObject.name != "distort") continue;   // 왜곡 무늬도 선 각도로
            r.GetPropertyBlock(mpb);
            mpb.SetFloat("_NoiseAngle", angle);
            r.SetPropertyBlock(mpb);
        }
        Destroy(g, Mathf.Max(0.1f, thrustFxLife));
    }

    // [2026-12-03] 핏방울(프리팹의 Drips 파티클) 그만 내보냄 — 이미 떨어지는 방울은 끝까지 떨어짐
    static void StopDrips(Transform root)
    {
        if (root == null) return;
        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            if (ps.name == "Drips") ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    // [2026-12-03] 검 궤적 호: 축을 중심으로 칼끝이 지나간 각도만큼 점을 찍은 띠(LineRenderer).
    //   굵기 곡선이 시작 0 → 끝 1 이라 초승달 모양(시작은 가늘고 칼끝이 멈춘 쪽이 굵음). 참격 그림과 달리 휘두른 각도 전체를 정확히 덮음
    LineRenderer MakeArc()
    {
        var g = new GameObject("JudgeSwingArc");
        var l = g.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.sharedMaterial = bloodFlowMat;
        l.textureMode = LineTextureMode.Stretch;
        l.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.55f, 0.55f), new Keyframe(0.92f, 1f), new Keyframe(1f, 0.75f));
        l.widthMultiplier = swingArcWidth;
        l.numCornerVertices = 2;
        l.sortingLayerName = "근경2D"; l.sortingOrder = 49;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false;
        l.positionCount = 0;
        return l;
    }

    void DrawArc(LineRenderer l, Vector3 c, float angle, float sweepSign, float s)
    {
        if (l == null) return;
        Vector3 dir = Dir(angle);
        Vector3 pivot = c + dir * spearPierce + dir * PivotX;
        float r = SwingRadius * swingArcRadius;
        int n = Mathf.Max(2, Mathf.CeilToInt(swingArcPoints * Mathf.Clamp01(s)));
        l.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float a = angle + sweepSign * slashSweep * s * i / (n - 1);
            l.SetPosition(i, pivot + Dir(a) * r);
        }
    }

    IEnumerator FadeArc(LineRenderer l)
    {
        var mpb = new MaterialPropertyBlock();
        float w = l.widthMultiplier;
        yield return Animate(Mathf.Max(0.05f, Mathf.Min(slashFxLifetime, endTime * 0.95f)), u =>
        {
            if (l == null) return;
            l.GetPropertyBlock(mpb);
            mpb.SetFloat(DissolveAmountId, Mathf.Clamp01((u - 0.25f) / 0.75f));
            l.SetPropertyBlock(mpb);
            l.widthMultiplier = w * (1f - 0.35f * u);
        });
        if (l != null) Destroy(l.gameObject);
    }

    static Renderer[] Join(Renderer[] a, Renderer[] b)
    {
        if (b == null) return a;
        var list = new List<Renderer>(a); list.AddRange(b); return list.ToArray();
    }

    // 적이 걸린 쪽 가로대 길이 (그림의 좌우 길이가 달라 끝점에서 읽음)
    float Arm(Target t)
    {
        Transform end = t.side > 0 ? t.endR : t.endL;
        return end != null ? Mathf.Abs(end.localPosition.x) : 1.1f;
    }

    static LineRenderer Line(Transform root, string name)
    {
        Transform c = root.Find(name);
        return c != null ? c.GetComponent<LineRenderer>() : null;
    }

    // thrust 0~1: 양쪽 아래에서 날아와 교차 / slash 0~1: 아래로 내려벰
    void PlaceSpears(Target t, float thrust, float slash)
    {
        if (t.spearA == null || t.spearB == null || !t.Alive) return;
        Vector3 c = Center(t);
        float e = Ease(thrust), s = EaseOut(slash);   // [2026-12-03] 내려베기는 처음에 빠르게
        PlaceSpear(t.spearA, c, 45f, SignA, e, s);      // 왼쪽 검: 시계(−1) — 칼끝이 오른쪽 위 → 아래 → 왼쪽
        PlaceSpear(t.spearB, c, 135f, -SignA, e, s);    // 오른쪽 검: 반시계(+1) — 거울 대칭
        if (swingArc && s > 0f && bloodFlowMat != null)   // [2026-12-03] 칼끝을 따라 궤적 호가 자라남
        {
            if (t.arcA == null) { t.arcA = MakeArc(); t.arcB = MakeArc(); }
            DrawArc(t.arcA, c, 45f, SignA, s);
            DrawArc(t.arcB, c, 135f, -SignA, s);
        }
    }

    // [2026-12-03] 찌르기: 칼끝 방향으로 날아와 spearPierce 만큼 박힘
    //   내려베기: 박힌 자리의 폼멜(검 손잡이 끝)을 축으로 slashSweep 도 만큼 돌아 칼끝이 아래로 내려감
    void PlaceSpear(Transform sp, Vector3 c, float angle, float sweepSign, float e, float s)
    {
        Vector3 dir = Dir(angle);
        if (s <= 0f)
        {
            sp.position = c + dir * Mathf.Lerp(-spearReach, spearPierce, e);
            sp.rotation = Quaternion.Euler(0f, 0f, angle);
            return;
        }
        // [2026-12-03] 축 = 박힌 순간의 손잡이 가운데(PivotX) — 그 점은 그대로 두고 검만 돎
        Vector3 pivot = c + dir * spearPierce + dir * PivotX;
        float a = angle + sweepSign * slashSweep * s;
        sp.position = pivot - Dir(a) * PivotX;
        sp.rotation = Quaternion.Euler(0f, 0f, a);
    }

    // [2026-12-03] 왼쪽 검이 도는 방향 (+1 = 반시계, −1 = 시계). 오른쪽 검은 늘 반대
    float SignA => swingOutward ? 1f : -1f;

    // [2026-12-03] 검 루트 기준 축의 위치 / 축에서 칼끝까지 (= 칼끝이 그리는 원의 반지름)
    float PivotX => Mathf.Lerp(swordPommelX, swordTipX, slashPivot);
    float SwingRadius => swordTipX - PivotX;

    static Vector3 Dir(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0f);

    // [2026-12-03] 참격: 폼멜을 중심으로 칼끝이 지나가는 부채꼴 자리에 놓음.
    //   그림 크기를 모르는 이펙트라, 만든 직후 메쉬 범위를 재서 크기(검 길이 × slashFxSize)와 위치(부채꼴 가운데)를 맞춤
    // [2026-12-03] 참격이 놓일 자리: 폼멜에서 휘두르는 부채꼴 가운데 방향으로 검 길이 × slashFxReach
    Vector3 SlashSpot(Vector3 c, float angle, float sweepSign)
    {
        // [2026-12-03] 축에서 부채꼴 가운데 방향으로 반지름 × slashFxReach (반원 호의 범위 중심 = 0.5)
        Vector3 dir = Dir(angle);
        Vector3 pivot = c + dir * spearPierce + dir * PivotX;
        float mid = angle + sweepSign * slashSweep * 0.5f;
        return pivot + Dir(mid) * SwingRadius * slashFxReach;
    }

    // [2026-12-03] 궤적 참격: 메쉬가 '축이 원점 · 반지름 1 · 0도에서 시계 방향으로 210도'라서
    //   손잡이 축에 놓고, 시작 각도만큼 돌리고, 반지름만큼 키우면 끝. 반시계로 휘두르는 검은 좌우로 뒤집음
    void SpawnSwing(Vector3 c, float angle, float sweepSign)
    {
        if (swingFxPrefab == null) return;
        Vector3 dir = Dir(angle);
        Vector3 pivot = c + dir * spearPierce + dir * PivotX;
        float start = angle, sign = sweepSign;
        if (swingFxThickAtStart) { start = angle + sweepSign * slashSweep; sign = -sweepSign; }
        float rz = sign < 0f ? start + swingFxRotation : start - 180f - swingFxRotation;
        Transform sw = Instantiate(swingFxPrefab, pivot, Quaternion.Euler(0f, 0f, rz)).transform;
        float rad = SwingRadius * swingFxScale;
        Vector3 b = sw.localScale;   // z 는 그대로 (메쉬가 z 로 떨어져 있어 키우면 카메라 뒤로 넘어감)
        sw.localScale = new Vector3(b.x * rad * (sign < 0f ? 1f : -1f), b.y * rad, b.z);
        Destroy(sw.gameObject, swingFxLifetime);
    }

    void SpawnSlash(Vector3 c, float angle, float sweepSign, bool mirror, Vector3 want)
    {
        if (slashFxPrefab == null) return;
        Vector3 dir = Dir(angle);
        Vector3 pommel = c + dir * spearPierce + dir * PivotX;      // [2026-12-03] 축(손잡이 가운데)
        float len = SwingRadius;                                    // [2026-12-03] 축 ~ 칼끝 = 호의 반지름
        float mid = angle + sweepSign * slashSweep * 0.5f;          // 휘두르는 부채꼴의 가운데 방향
        // [2026-12-03] 뒤집을 때: 예전엔 '부채꼴 방향으로 돌린 뒤 좌우 뒤집기'라 결과가 위아래만 뒤집힌 같은 방향이 됐음
        //   → 반대쪽 검의 참격을 세로축 기준으로 거울처럼 뒤집은 모양이 되도록 각도를 (mid − 180 − 보정)으로
        float rotZ = mirror ? mid - 180f - slashFxRotation : mid + slashFxRotation;
        Transform fx = Instantiate(slashFxPrefab, pommel, Quaternion.Euler(0f, 0f, rotZ)).transform;
        if (mirror) { Vector3 ls = fx.localScale; ls.x = -ls.x; fx.localScale = ls; }
        if (slashFxFlipY) { Vector3 ls = fx.localScale; ls.y = -ls.y; fx.localScale = ls; }   // [2026-12-03] 위아래 뒤집기

        bool any = false; Bounds bb = new Bounds();
        foreach (var r in fx.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
        }
        if (any)
        {
            float size = Mathf.Max(0.01f, Mathf.Max(bb.size.x, bb.size.y));
            float k = len * slashFxSize / size;
            Vector3 root = fx.position;
            // [2026-12-03] 가로 · 세로만 키움. 이 이펙트의 메쉬는 루트에서 z 로 멀리(−17.5) 떨어져 있어서
            //   z 까지 같이 키우면 메쉬가 카메라 쪽으로 밀려 카메라 뒤로 넘어가 안 보이게 됨 (크기 1.2 에서 그랬음)
            Vector3 sc = fx.localScale; fx.localScale = new Vector3(sc.x * k, sc.y * k, sc.z);
            Vector3 center = root + (bb.center - root) * k;          // 크기를 바꾼 뒤의 범위 중심
            fx.position += new Vector3(want.x - center.x, want.y - center.y, 0f);
        }
        // [2026-12-03] 참격 칼날(…top) 위에 핏빛 무늬를 겹치고, 수명 동안 디졸브로 타서 사라지게
        if (bloodFlowOnSlash && bloodFlowMat != null)
        {
            var list = new List<Renderer>();
            foreach (var r in fx.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.ToLower().Contains("top")) { AddBloodFlow(r, false); list.Add(r); }
            if (list.Count > 0) StartCoroutine(FadeSlashBlood(list.ToArray(), slashFxLifetime));
        }
        Destroy(fx.gameObject, slashFxLifetime);
    }

    Vector3 Center(Target t) => t.col != null ? t.col.bounds.center : t.h.transform.position;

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
            if (t.h != null) Release(t);
            if (t.scale != null) Destroy(t.scale.gameObject);
            if (t.spearA != null) Destroy(t.spearA.gameObject);
            if (t.spearB != null) Destroy(t.spearB.gameObject);
            if (t.arcA != null) Destroy(t.arcA.gameObject);
            if (t.arcB != null) Destroy(t.arcB.gameObject);
        }
        if (hand != null) Destroy(hand.gameObject);
    }

    // ── 작은 움직임 도우미 ──
    // [2026-12-03] 손 그림 갈아 끼우기 · 손 기울이기
    void SetHandFrame(int i)
    {
        if (handFrames == null || handFrames.Length == 0) return;
        handFrame = Mathf.Clamp(i, 0, handFrames.Length - 1);
        if (handSrs == null || handFrames[handFrame] == null) return;
        foreach (var r in handSrs) if (r != null) r.sprite = handFrames[handFrame];   // [2026-12-03] 겹친 불 무늬도 같은 손 모양으로
    }

    // [2026-12-03] 손 디졸브: 머티리얼(SG_MaskedGalaxy)의 _Dissolve 를 이 손에만 넣음 (-0.3 = 다 보임, 1.05 = 다 사라짐)
    void SetHandDissolve(float v)
    {
        if (handSrs == null) return;
        if (handBlock == null) handBlock = new MaterialPropertyBlock();
        foreach (var r in handSrs)   // [2026-12-03] 손 그림 + 불 무늬 겹 모두
        {
            if (r == null) continue;
            r.GetPropertyBlock(handBlock);
            handBlock.SetFloat(DissolveId, v);
            r.SetPropertyBlock(handBlock);
        }
    }

    IEnumerator HandDissolve(float from, float to)
    {
        yield return Animate(handDissolveTime, u => SetHandDissolve(Mathf.Lerp(from, to, u)));
        SetHandDissolve(to);
    }

    IEnumerator TiltTo(float angle, float time)
    {
        float from = handTilt;
        yield return Animate(time, u => { handTilt = Mathf.Lerp(from, angle, EaseOut(u)); ApplyTilt(); });   // [2026-12-03] Ease Out
    }

    void ApplyTilt()
    {
        if (hand != null) hand.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sign(hand.localScale.x) * handTilt);
    }

    // [2026-12-03] 처음엔 빠르고 끝에서 느려짐 (3제곱 Ease Out)
    static float EaseOut(float u) { u = Mathf.Clamp01(u); float r = 1f - u; return 1f - r * r * r; }

    static float Ease(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

    IEnumerator Animate(float time, System.Action<float> step)
    {
        if (time <= 0f) { step(1f); yield break; }
        float t = 0f;
        while (t < time) { t += Time.deltaTime; step(Mathf.Clamp01(t / time)); yield return null; }
    }

    IEnumerator Pop(Transform tr, float time)
    {
        Vector3 full = tr.localScale;
        yield return Animate(time, u => { if (tr != null) tr.localScale = full * Mathf.LerpUnclamped(0f, 1f, 1f + 0.25f * Mathf.Sin(u * Mathf.PI) - (1f - u)); });
        if (tr != null) tr.localScale = full;
    }

    // ── 화면 안 적 찾기 (HoloCloneSkill 과 같은 방식: 적을 그리는 카메라 중 화면이 가장 넓은 것) ──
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
