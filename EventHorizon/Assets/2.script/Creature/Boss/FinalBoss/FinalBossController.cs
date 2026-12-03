using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 최종 보스 (1페이즈) — 방 중앙 하단에 고정된 채 패턴만 쓴다.
///
/// [2026-12-02 패턴 개편] 게이지 · 유성 · 코어 삭제
/// 따로 도는 것 (보스가 무력화되면 멈춤)
///  - 황금 고리 회전 (GoldRingPulse — [2026-12-02] 파동은 스스로 쏘지 않고 보스 패턴 1 에서)
///  - 성창: spearInterval(20초)마다 플레이어 x 위치에 경고 → 내리꽂음. 벽으로 남아 길을 막음(기동 억제).
///      하수인 위에 떨어지면 큰 피해 + 하수인 그로기, 성창은 부서짐 (HolySpear)
///  - [2026-12-02] 중간 보스 소환 (SummonLoop): 전투 시작에 궁수 · 검사 소환 → 둘 다 죽으면 쉴드 파괴 + 무력화
///      → 무력화가 끝나고 summonCooldown(25초) 뒤 다시 소환. 하수인 ↔ 보스를 밴드 · 사슬로 연결 (코어 없음)
/// 보스 패턴 (BossController 의 패턴 루프) — [2026-12-02] 2개
///  - 0 구체: 플레이어를 따라다니는 구체 소환 (닿으면 틱 피해만). 전투 중 한 번, 계속 남음
///  - 1 오라: 고리 파동 (ring.interval 30초 간격). 응축이 시작될 때 영복이 플레이어 자리 바닥에 세이프티존 → 그 안이면 안 맞음
/// [2026-12-02] 전투 시작: 쉴드 없이 낮게 있다가 → 먼저 보호막 + 하수인 소환 → 그 뒤에 다른 패턴 (첫 오라는 소환 후 ring.firstDelay 초)
/// [2026-12-02] 높이: 쉴드가 있으면 hoverHeight(6) 만큼 떠 있고, 없으면 lowHoverHeight(0 = 플레이어와 비슷한 높이)로 내려옴 (부드럽게)
/// [2026-12-02] 오라 규칙: 오라 시작 auraQuietBefore(1.5초) 전부터 파동이 사라지고 auraQuietAfter(1.5초) 뒤까지 다른 패턴 없음
///   (성창 · 구체 · 하수인 소환 · 하수인 패턴 전부). 끝나는 데 걸리는 시간까지 계산해서 창에 걸치면 시작하지 않고 기다림.
///   오라도 다른 패턴이 끝나고 3초가 지나야 시작 (그동안 다른 패턴은 막혀 있으므로 곧 시작됨)
/// 쉴드 그림: 사슬 · 밴드로 감긴 프레넬 구체 (FinalBossShieldOrb). 하수인이 죽으면 그 몫의 사슬 · 밴드가 사라짐
///
/// 쉴드: 하수인이 둘 다 살아 있으면 받는 피해 shieldReduction(80%) 경감 → 하나가 죽으면 shieldReductionDamaged(40%)
///       → 둘 다 죽으면 쉴드 파괴 + 무력화(stunDuration). 다음 소환 때 다시 80%
/// 그림 · 이펙트는 모두 임시 (4. Art/Textures/Character/FinalBoss 의 단색 원 · 사각). 나중에 프리팹 안 그림만 바꿔 끼우면 됨
/// </summary>
public class FinalBossController : BossController
{
    // ───────────────────────── 공용 (다른 최종 보스 부품이 씀) ─────────────────────────
    /// <summary>퍼즈(시간 정지) 중이면 true — 최종 보스 부품들은 이때 모두 멈춘다</summary>
    public static bool WorldPaused => PauseManager.Instance != null && PauseManager.Instance.IsPaused;
    /// <summary>퍼즈 중이면 0 인 deltaTime</summary>
    public static float Dt => WorldPaused ? 0f : Time.deltaTime;

    [Header("[ 최종 보스 · 쉴드 ]")]
    [Tooltip("쉴드가 있을 때 받는 피해를 이만큼 줄임 (0.8 = 80% 경감)")]
    [Range(0f, 1f)] public float shieldReduction = 0.8f;
    [Tooltip("쉴드 모양 (임시: 반투명 원). 쉴드가 깨지면 꺼짐")]
    public GameObject shieldVisual;
    [Tooltip("쉴드가 깨질 때 생기는 이펙트 (비워도 됨)")]
    public GameObject shieldBreakFx;
    [Tooltip("코어를 부숴 쉴드가 깨졌을 때 무력화 시간 (초)")]
    public float stunDuration = 2.2f;   // [2026-12-03] 6 → 4.2 → 2.2 (그로기 2초 더 짧게)
    [Tooltip("[2026-12-02] 하수인 하나가 죽어 쉴드가 일부 깨졌을 때 받는 피해 경감 (0.4 = 40%)")]
    [Range(0f, 1f)] public float shieldReductionDamaged = 0.4f;
    [Tooltip("([2026-12-02] 안 씀 — 쉴드는 다음 하수인 소환 때 다시 생김)")]
    public bool shieldReturnsAfterStun = true;
    public Color stunTint = new Color(0.55f, 0.55f, 0.7f, 1f);

    [Header("[ 공간 ] (보스 위치 = 방 중앙 하단 기준)")]
    [Tooltip("보스 위치에서 방 왼쪽 · 오른쪽 끝까지 거리")]
    public float arenaHalfWidth = 24.3f;   // [2026-12-01] 방을 가로로 넓혀서(안쪽 49칸) 11.5 → 24.3
    [Tooltip("바닥에서 천장까지 높이")]
    public float arenaHeight = 10f;   // [2026-12-01] 방 높이는 그대로라 10 유지
    [Tooltip("시작할 때 보스를 아래 바닥(ground 레이어)에 붙임")]
    public bool snapToGround = true;
    [Tooltip("[2026-12-02] 바닥에서 이만큼 위로 떠 있음 (보스 키 ≈ 6). 바닥 판정(floorY)은 그대로 바닥")]
    public float hoverHeight = 6f;   // [2026-12-02]
    [Tooltip("[2026-12-02] 쉴드가 없을 때 바닥에서 높이 (0 = 바닥에 섬, 플레이어와 비슷한 높이)")]
    public float lowHoverHeight = 0f;
    [Tooltip("[2026-12-02] 오르내리는 데 걸리는 시간 (초, 대략)")]
    public float hoverMoveTime = 0.8f;
    [Tooltip("플레이어 몸 반지름 (구체 · 유성 · 고리가 닿았는지 볼 때)")]
    public float playerRadius = 0.45f;
    [Tooltip("방에 들어와 전투가 시작된 뒤 고리 · 유성이 움직이기 시작하기까지 (초)")]
    public float introDelay = 2f;

    [Header("[ 성창 게이지 ]")]
    public SpearGauge gauge;
    [Tooltip("하수인(중간 보스) 공격에 맞을 때 차는 양")]
    public float gaugePerMinionHit = 6f;

    [Header("[ 성창 ]")]
    public GameObject spearPrefab;
    [Tooltip("성창이 꽂히기 전 경고 ([2026-12-02] FX_ArcherRainWarnZone = 궁수 화살비 경고 박스)")]
    public GameObject spearWarningPrefab;
    public float spearWarnTime = 1f;
    public float spearWarnWidth = 3f;   // [2026-12-02] 1.6 → 3 (창 너비)
    [Tooltip("[2026-12-02] 경고 박스가 창이 떨어지기 시작한 뒤 더 남는 시간 (꽂힐 때까지)")]
    public float spearWarnHoldAfter = 0.25f;
    [Tooltip("[2026-12-02] 성창 주기 (초) — 보스 패턴과 상관없이 이 간격마다 플레이어 자리에 (무력화 중엔 시간이 안 흐름)")]
    public float spearInterval = 20f;
    [Tooltip("[2026-12-02] 예고 동안 경고 박스가 플레이어 x 를 따라가는 빠르기 (클수록 바짝)")]
    public float spearTrackSharpness = 6f;
    [Tooltip("[2026-12-02] 예고 마지막 이 시간(초)은 따라가지 않고 멈춤 (피할 틈) — 성창은 멈춘 자리에")]
    public float spearWarnLock = 0.3f;
    [Tooltip("[2026-12-02] 방에 꽂혀 있을 수 있는 성창 수. 넘으면 가장 오래된 것부터 부서짐")]
    public int spearMaxAlive = 2;

    [Header("[ 패턴 0: 구체 ]")]
    public GameObject orbPrefab;
    [Tooltip("동시에 있을 수 있는 구체 수")]
    public int orbCount = 1;   // [2026-12-01] 2 → 1
    [Tooltip("구체를 부르기 전 준비 시간 (초)")]
    public float orbCastTime = 0.8f;
    [Tooltip("구체가 생기는 곳 (보스 기준)")]
    public Vector2 orbSpawnOffset = new Vector2(0f, 4f);
    [Tooltip("틱 피해 = 보스 공격력 × 이 값 ([2026-12-02] 안 씀 — orbTickDamage 로 바뀜)")]
    public float orbDamageMul = 0.1f;
    [Tooltip("[2026-12-02] 구체 틱 피해 (고정값)")]
    public int orbTickDamage = 1;
    [Tooltip("틱 한 번에 차는 게이지")]
    public float orbGaugePerTick = 4f;

    [Header("[ 패턴 1: 중간 보스 소환 ]")]
    public GameObject archerPrefab;
    public GameObject swordsmanPrefab;
    [Tooltip("useThirds 를 끄면 쓰는 값: 하수인이 나타나는 거리 (보스 기준 왼쪽 = 궁수, 오른쪽 = 검사)")]
    public float summonOffsetX = 10f;   // [2026-12-01] 7 → 10
    [Tooltip("[2026-12-01] 켜면 방 가로를 3등분: 궁수는 왼쪽 1/3 가운데, 검사는 오른쪽 1/3 가운데에 나타나고, 자기 쪽 끝에서 2/3 지점까지만 움직임")]
    public bool useThirds = true;
    [Tooltip("[2026-12-01] 활동 범위를 벽에서 이만큼 안쪽으로")]
    public float areaWallMargin = 0.6f;
    [Tooltip("[2026-12-01] 하수인 스킬 색을 금색 메인 + 청록 서브로 바꿈 (MinionFxRecolor — 실행 중 복사본, 원본 파일은 그대로)")]
    public bool recolorMinionFx = true;
    [Tooltip("[2026-12-01] 경고 박스(WarningZone 프리팹)도 금색 · 청록으로 바꿀지")]
    public bool recolorMinionWarnings = false;   // [2026-12-02] true → false (경고는 원래 붉은색)
    [Tooltip("[2026-12-02] 하수인 스킬 HDR 세기 조정 (유니티 Intensity 단위, −1 = 절반 밝기). 1 을 넘는 HDR 색만 바뀜")]
    public float minionFxIntensity = -1f;   // [2026-12-02]
    [Tooltip("[2026-12-02] 궁수 하수인이 종공격(화살비)을 쓸지. 색은 다른 하수인 스킬처럼 금색 · 청록 (경고 박스는 recolorMinionWarnings 를 따름)")]
    public bool archerUseRain = true;   // [2026-12-02]
    [Tooltip("[2026-12-02] 화살비 안전 구간 수 — 방을 이 수만큼 나눠 칸마다 하나 (범위는 방 전체)")]
    public int archerRainSafeZones = 3;   // [2026-12-02]
    [Tooltip("[2026-12-02] 하수인이 글리치로 나타나는 시간 (초)")]
    public float minionGlitchInTime = 0.6f;
    [Tooltip("[2026-12-02] 하수인이 죽을 때 글리치로 사라지는 시간 (초)")]
    public float minionGlitchOutTime = 0.55f;
    MinionFxRecolor fxRecolor;
    [Tooltip("[2026-12-01] 하수인 공유 순번: 한 하수인의 패턴이 끝난 뒤 다음 하수인 패턴까지 쉬는 시간 (두 하수인이 함께 씀)")]
    public float minionSharedCooldown = 1.5f;   // [2026-12-03] 3 → 1.5 (하수인 공격 사이 텀 줄임)
    [Tooltip("[2026-12-01] 하수인이 '화면 안'으로 치는 여유 — 화면 가장자리에서 이만큼 안쪽까지만 보이는 것으로 봄 (화면 가장자리로 나올 때도 이만큼 안쪽에 나옴)")]
    public float minionScreenMargin = 1.2f;
    [Tooltip("[2026-12-01] 하수인이 화면 가장자리로 나올 때 생기는 이펙트 (비워도 됨)")]
    public GameObject minionAppearFx;
    [Tooltip("[2026-12-01] 궁수 하수인이 쓰지 않는 패턴 번호 (ArcherMidBoss: 0 스코프 · 1 횡/종 일격 · 2 도탄 · 3 밀쳐내기). 종공격(화살비)은 따로 꺼짐")]
    public int[] archerBannedPatterns = { 2 };
    [Tooltip("[2026-12-01] 검사 하수인이 쓰는 패턴 번호 (SwordsmanMidBoss: 0 발도 · 1 검기 · 2 패리 · 3 난무)")]
    public int[] swordsmanAllowedPatterns = { 0, 1 };
    [Tooltip("하수인 체력 배율 (원래 중간 보스 체력 × 이 값)")]
    public float minionHpScale = 0.3333f;   // [2026-12-02] 0.5 → 0.3333 (1/3 줄임)
    public enum MidBossCheck { Auto, ForceBeaten, ForceUnbeaten }
    [Tooltip("[2026-12-03] 앞에서 중간 보스를 잡았는지 판정. Auto = 이번 판 기록대로 (궁수 · 검사 따로). 시험할 때만 강제")]
    public MidBossCheck midBossCheck = MidBossCheck.Auto;
    [Tooltip("[2026-12-03] 중간 보스를 잡고 왔을 때 하수인 체력 배율 (minionHpScale 에 곱함, 0.8 = −20%). 패턴은 위 제한 그대로")]
    public float minionHpBeatenMul = 0.8f;
    [Tooltip("[2026-12-03] 중간 보스를 안 잡고 왔을 때 하수인 체력 배율 (1.1 = +10%). 패턴 제한 없이 전부 씀 (궁수 도탄 · 화살비, 검사 패리 · 난무)")]
    public float minionHpUnbeatenMul = 1.1f;
    [Tooltip("소환 준비 시간 (초)")]
    public float summonCastTime = 1.2f;
    [Tooltip("[2026-12-02] 하수인이 모두 죽어 쉴드가 깨지고, 무력화가 끝난 뒤 다시 소환하기까지 (초)")]
    public float summonCooldown = 6f;   // [2026-12-03] 25 → 6 (보호막이 깨진 뒤 내려와 있는 시간을 줄임)
    [Tooltip("소환할 수 있을 때 소환을 고를 확률")]
    [Range(0f, 1f)] public float summonChance = 0.6f;
    [Tooltip("[2026-12-01] 하수인 홀로그램 색: 원래 홀로그램 재질(from) → 하수인용(to, 기본색 금색 · 글리치 청록 · 투명도 60%). 비우면 원래 색")]
    public MinionPalette.Swap[] minionMaterialSwaps;
    [Tooltip("이전에 쓰러뜨린 중간 보스의 코어 (FB_MinionCore)")]
    public GameObject minionCorePrefab;
    [Tooltip("코어가 드러나는 위치 (보스 기준 x 거리, 바닥에서 높이). coreAtWalls 가 켜져 있고 벽을 찾으면 x 는 벽 기준")]
    public float coreOffsetX = 16f;   // [2026-12-01] 방을 넓혀서 10.2 → 16
    public float coreHeight = 4.5f;   // [2026-12-01] 바닥 근처 1.6 → 공중 4.5 (양 끝에 떠 있게)
    [Tooltip("[2026-12-01] 켜면 코어를 방 양쪽 벽에서 coreWallMargin 만큼 안쪽에 둠 (방 크기가 바뀌어도 늘 양 끝)")]
    public bool coreAtWalls = true;
    public float coreWallMargin = 1.2f;
    [Tooltip("시험용: 켜면 중간 보스를 안 잡았어도 코어를 부술 수 있음 ([2026-12-02] 코어 삭제로 안 씀)")]
    public bool debugAlwaysExposeCores = false;
    [Tooltip("[2026-12-02] 하수인 ↔ 보스 밴드 · 사슬이 보스에 붙는 자리 (보스 기준)")]
    public Vector2 tetherAnchorOffset = new Vector2(0f, 2.5f);
    [Tooltip("보스 ↔ 하수인 연결선 (궁수 · 검사)")]
    public LineRenderer tetherArcher;
    public LineRenderer tetherSwordsman;

    [Header("[ 유성 ]")]
    public GameObject meteorPrefab;
    [Tooltip("유성 예고 표시 (한쪽 끝에서 에너지가 모이는 모양)")]
    public GameObject meteorChargePrefab;
    [Tooltip("전투 시작 뒤 첫 유성우까지 (초)")]
    public float meteorFirstDelay = 40f;
    [Tooltip("유성우 사이 간격 (초, 예고 시간 포함)")]
    public float meteorInterval = 60f;
    [Tooltip("유성우 몇 초 전부터 예고할지")]
    public float meteorWarnLead = 30f;
    public int meteorCount = 14;
    [Tooltip("유성우가 쏟아지는 시간 (초)")]
    public float meteorDuration = 4f;
    public float meteorSpeed = 16f;
    [Tooltip("수평에서 아래로 기울어진 각도")]
    public float meteorAngle = 12f;   // [2026-12-01] 넓힌 방 끝까지 닿게 25 → 12
    public float meteorDamageMul = 0.8f;
    public float meteorGaugeGain = 15f;
    [Tooltip("[2026-12-02] 유성 한 패턴(meteorCount 개)이 전부 성창에 맞았을 때 깎는 성창 최대 체력 비율 (유성 하나 = 이 값 ÷ meteorCount, 유성만으로는 이 비율까지만)")]
    [Range(0f, 1f)] public float meteorSpearDamageRatio = 0.95f;   // [2026-12-02] 0.9(하나당) → 0.95(패턴 전체)

    [Header("[ 소리 ] [2026-12-03]")]
    [Tooltip("하수인(중간 보스)이 움직일 때 가끔 나는 사슬 끌리는 소리")]
    public BossSfx sfxChain = new BossSfx();
    [Tooltip("하수인 하나가 죽어 그 몫의 사슬 · 밴드가 끊어질 때 소리")]
    public BossSfx sfxChainBreak = new BossSfx();
    [Tooltip("성창 경고 표시가 뜨는 순간 소리")]
    public BossSfx sfxSpearWarn = new BossSfx();
    [Tooltip("하수인이 둘 다 죽어 보호막이 완전히 깨지는 순간 소리")]
    public BossSfx sfxShieldBreak = new BossSfx();
    [Tooltip("보호막이 생기는 순간 소리 (전투 시작 · 하수인 다시 소환할 때)")]
    public BossSfx sfxShieldUp = new BossSfx();
    [Tooltip("사슬 소리 사이 간격 (초, 최소 ~ 최대 중 무작위)")]
    public Vector2 chainSfxInterval = new Vector2(6f, 12f);
    [Tooltip("하수인이 이 속도(초당 거리)보다 빨리 움직일 때만 사슬 소리")]
    public float chainMoveSpeed = 1.5f;
    Vector3 chainLastArcher, chainLastSwordsman;
    float chainNextAt;

    [Header("[ 고리 ]")]
    public GoldRingPulse ring;
    [Tooltip("[2026-12-02] 오라 시작 전 이 시간(초) 동안 다른 패턴 없음")]
    public float auraQuietBefore = 1.5f;   // [2026-12-02] 3 → 1.5
    [Tooltip("[2026-12-02] 오라 파동이 사라진 뒤 이 시간(초) 동안 다른 패턴 없음")]
    public float auraQuietAfter = 1.5f;    // [2026-12-02] 3 → 1.5
    [Tooltip("[2026-12-02] 하수인 패턴 하나가 끝나는 데 걸린다고 보는 시간(초). 오라 조용한 시간에 걸치지 않게 이만큼 미리 멈춤")]
    public float minionPatternReserve = 3f;
    [Tooltip("[2026-12-02] 다른 패턴이 끝나지 않아 오라가 이 시간(초)만큼 늦어지면 기다리지 않고 오라를 씀 (멈춤 방지)")]
    public float auraForceLate = 6f;

    // ───────────────────────── 상태 ─────────────────────────
    bool shieldUp = true;
    float shieldNow;                  // [2026-12-02] 지금 피해 경감률
    YoungbokSafeZone neutralZone;     // [2026-12-02]
    float nextSpearAt;                // [2026-12-02] (안 씀)
    float auraNextAt;                 // [2026-12-02] 다음 오라(고리 파동)를 쓸 수 있는 전투 시간
    FinalBossShieldOrb shieldOrb;     // [2026-12-02] 쉴드 그림 (사슬 · 밴드로 감긴 구체)
    float stunTimer;
    bool fightOn;
    float floorY;
    float summonReadyAt;
    bool orbSummoned;   // [2026-12-02] 구체는 전투 중 한 번만 소환
    float fightTime;
    float otherBusyUntil = -999f;     // [2026-12-02] 성창 · 구체 · 소환이 끝나는 전투 시간 (오라 조용한 시간 계산)
    float minionBusyAt = -999f;       // [2026-12-02] 하수인이 마지막으로 패턴 중이던 전투 시간
    float auraQuietUntil = -999f;     // [2026-12-02] 오라가 끝난 뒤 조용한 시간이 끝나는 전투 시간
    bool auraLive;                    // [2026-12-02] 오라 파동이 살아 있음
    bool initialSummonDone;           // [2026-12-02] 첫 보호막 + 소환이 끝남 (그 전엔 다른 패턴 없음)
    float curHover, hoverVel;         // [2026-12-02] 지금 떠 있는 높이
    GameObject auraWave;              // [2026-12-02]
    int spearQueue;
    bool ownHit;   // 이 보스가 직접 넣는 피해 중 (PlayerDamaged 알림에서 하수인 피해와 구분)
    Color bodyBaseColor = Color.white;

    BossController archerMinion, swordsmanMinion;
    readonly List<GameObject> spawned = new List<GameObject>();

    public bool Stunned => stunTimer > 0f;
    public bool ShieldUp => shieldUp;
    public bool FightOn => fightOn;
    public float FloorY => floorY;
    public Transform PlayerTransform => player;
    public int Atk => stats != null ? Mathf.Max(1, Mathf.RoundToInt(stats.Atk)) : 10;
    /// <summary>오브젝트를 만들 부모 (방). 방이 사라질 때 같이 사라지게</summary>
    public Transform SpawnParent => transform.parent;

    // ───────────────────────── 초기화 ─────────────────────────
    protected override void Awake()
    {
        base.Awake();
        if (snapToGround)
        {
            RaycastHit2D h = Physics2D.Raycast((Vector2)transform.position + Vector2.up * 1.5f, Vector2.down, 20f, LayerMask.GetMask("ground"));
            if (h.collider != null) transform.position = new Vector3(transform.position.x, h.point.y, transform.position.z);
        }
        floorY = transform.position.y;
        curHover = lowHoverHeight;   // [2026-12-02] 처음엔 쉴드가 없으니 낮게 (쉴드가 생기면 Update 가 hoverHeight 까지 올림)
        transform.position += Vector3.up * curHover;
        if (spriteRenderer != null) bodyBaseColor = spriteRenderer.color;

        // 쉴드: 있는 동안 받는 피해 80% 경감 (최소 1)
        if (health != null)   // [2026-12-02] 경감률은 지금 쉴드 상태(80% · 40% · 없음)
            health.damageAbsorber = AbsorbDamage;   // [2026-12-03] 람다 → 메서드 (기믹 안내 포함, 경감 계산은 같음)
        shieldNow = shieldReduction;   // [2026-12-02]
        neutralZone = GetComponentInChildren<YoungbokSafeZone>(true);   // [2026-12-02] 영복 중화 영역 (보스 자식)
        if (shieldVisual != null) shieldOrb = shieldVisual.GetComponent<FinalBossShieldOrb>();   // [2026-12-02]
        if (neutralZone != null) neutralZone.Hide();
        SetShield(false, true);   // [2026-12-02] 전투 전엔 쉴드 없음 (첫 소환 때 생김)

        if (gauge != null) gauge.gameObject.SetActive(false);
        SetTether(tetherArcher, false);
        SetTether(tetherSwordsman, false);
    }

    // [2026-12-03] 바닥 높이 다시 찾기 — 처음(Awake)에는 방 타일 충돌체가 아직 준비되지 않았거나 보스 밑에 발판이 있어 바닥을 높게 잡는 경우가 있었음
    //  → 그로기(낮게 내려옴) 때도 바닥에서 떠 있어 점프해야 맞음. 전투 시작 때 '플레이어가 서 있는 바닥'을 기준으로 다시 잡는다
    void ResolveFloor()
    {
        int mask = LayerMask.GetMask("ground");
        float playerGround = float.NaN;
        var pcc = PlayerController.Instance;
        if (pcc != null)
        {
            foreach (var h in Physics2D.RaycastAll((Vector2)pcc.transform.position + Vector2.up * 0.5f, Vector2.down, 12f, mask))
            {
                if (h.collider.isTrigger || h.collider.GetComponentInParent<HolySpear>() != null) continue;
                playerGround = h.point.y; break;
            }
        }
        float best = float.NaN;
        Vector2 from = new Vector2(transform.position.x, transform.position.y + 1.5f);
        foreach (var h in Physics2D.RaycastAll(from, Vector2.down, 40f, mask))
        {
            if (h.collider.isTrigger || h.collider.GetComponentInParent<HolySpear>() != null) continue;
            if (float.IsNaN(playerGround)) { best = h.point.y; break; }                       // 플레이어 바닥을 모르면 예전처럼 첫 바닥
            if (float.IsNaN(best) || Mathf.Abs(h.point.y - playerGround) < Mathf.Abs(best - playerGround)) best = h.point.y;   // 플레이어 바닥과 가장 가까운 면
        }
        if (!float.IsNaN(playerGround) && (float.IsNaN(best) || Mathf.Abs(best - playerGround) > 1f)) best = playerGround;   // 보스 밑 바닥이 플레이어 바닥과 다르면 플레이어 바닥
        if (float.IsNaN(best)) return;
        if (Mathf.Abs(best - floorY) > 0.05f) Debug.Log("[최종 보스] 바닥 높이 다시 잡음: " + floorY.ToString("0.00") + " → " + best.ToString("0.00"));
        floorY = best;
    }

    protected override void OnActivate()
    {
        ResolveFloor();   // [2026-12-03]
        HookDefeatCutscene();   // [2026-12-03] 처치 뒤 연출 (예전 1스테이지 보스방 패배 연출)
        fightOn = true;
        fightTime = 0f;
        summonReadyAt = 6f;   // 시작하자마자 소환하지 않게
        orbSummoned = false;   // [2026-12-02]
        otherBusyUntil = minionBusyAt = auraQuietUntil = -999f;   // [2026-12-02]
        auraLive = false; auraWave = null;
        initialSummonDone = false;   // [2026-12-02]

        // [2026-12-02] 게이지 삭제 — 성창은 패턴 순환(패턴 2)으로
        if (gauge != null) gauge.gameObject.SetActive(false);
        nextSpearAt = 0f;
        auraNextAt = float.MaxValue;   // [2026-12-02] 첫 오라는 첫 소환이 끝난 뒤에 정함
        if (ring != null) ring.autoEmit = false;                            // [2026-12-02] 파동은 보스 패턴으로만
        SetShield(false, true);   // [2026-12-02] 쉴드는 첫 소환 때 생김
        StartCoroutine(StartSideLoops());
    }

    IEnumerator StartSideLoops()
    {
        yield return PausableWait(introDelay);
        if (ring != null) ring.Begin(this);
        // [2026-12-02] 성창 게이지 루프 · 유성 삭제 → 성창은 spearInterval 주기
        StartCoroutine(SpearTimerLoop());
        StartCoroutine(SummonLoop());   // [2026-12-02] 중간 보스 소환은 패턴이 아니라 쉴드 주기로
    }

    // [2026-12-03] 제로포인트 동안 Spine 애니메이션 멈춤 (중간 보스 MidBossController 와 같은 처리 — 원래 재생 속도로 되돌림)
    Spine.Unity.SkeletonAnimation spineAnim;
    float spineBaseTimeScale = 1f;
    bool spinePausedByUs;
    // [2026-12-03] 하수인이 움직이는 동안 가끔 사슬 끌리는 소리 (간격 무작위, 높이 살짝 무작위)
    void UpdateChainSfx(float dt)
    {
        if (dt <= 0f || sfxChain == null || sfxChain.clip == null) return;
        bool moved = MinionMoved(archerMinion, ref chainLastArcher, dt);
        moved |= MinionMoved(swordsmanMinion, ref chainLastSwordsman, dt);
        if (!moved || fightTime < chainNextAt) return;
        chainNextAt = fightTime + Random.Range(chainSfxInterval.x, Mathf.Max(chainSfxInterval.x, chainSfxInterval.y));
        float pit = (sfxChain.pitch > 0.01f ? sfxChain.pitch : 1f) * Random.Range(0.92f, 1.08f);
        BossSfxVoice.Play(sfxChain.clip, sfxChain.volume, sfxChain.startAt, sfxChain.maxTime, 0f, pit);
    }

    bool MinionMoved(BossController m, ref Vector3 last, float dt)
    {
        if (!MinionAlive(m)) return false;
        Vector3 p = m.transform.position;
        float d = (p - last).magnitude;
        last = p;
        return d < 3f && d / dt > chainMoveSpeed;   // 한 프레임에 3 넘게 뛴 것(소환 · 순간이동)은 뺌
    }

    void UpdateSpinePause()
    {
        if (spineAnim == null) spineAnim = GetComponentInChildren<Spine.Unity.SkeletonAnimation>(true);
        if (spineAnim == null) return;
        if (WorldPaused)
        {
            if (!spinePausedByUs) { spineBaseTimeScale = spineAnim.timeScale; spinePausedByUs = true; }
            spineAnim.timeScale = 0f;
        }
        else if (spinePausedByUs)
        {
            spineAnim.timeScale = spineBaseTimeScale;
            spinePausedByUs = false;
        }
    }

    protected override void Update()
    {
        base.Update();
        UpdateSpinePause();   // [2026-12-03]
        if (!fightOn) return;

        float dt = Dt;
        UpdateHover(dt);   // [2026-12-02]
        fightTime += dt;
        UpdateChainSfx(dt);   // [2026-12-03]

        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            if (spriteRenderer != null) spriteRenderer.color = Color.Lerp(bodyBaseColor, stunTint, 0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
            if (stunTimer <= 0f)
            {
                stunTimer = 0f;
                if (spriteRenderer != null) spriteRenderer.color = bodyBaseColor;
                // [2026-12-02] 쉴드는 무력화가 끝나도 다시 생기지 않음 → 다음 하수인 소환 때
            }
        }

        UpdateMinionTurn();   // [2026-12-01] 하수인 공유 순번

        // [2026-12-02] 오라 조용한 시간 기록
        foreach (var m in Minions()) if (m.IsInPattern) { minionBusyAt = fightTime; break; }
        if (auraLive && auraWave == null) { auraLive = false; auraQuietUntil = fightTime + auraQuietAfter; }

        // [2026-12-01] 보스 ↔ 하수인 선은 안 씀 (하수인은 코어 ↔ 하수인 선으로 이어짐)
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        CombatEvents.PlayerDamaged -= OnPlayerDamaged;
        if (gauge != null && gauge.transform.parent != transform) Destroy(gauge.gameObject);
        if (fxRecolor != null) { fxRecolor.Dispose(); fxRecolor = null; }   // [2026-12-01]
    }

    // ───────────────────────── 패턴 루프 ─────────────────────────
    protected override int GetPatternCount() => 2;   // [2026-12-02] 0 구체 · 1 소환 (성창은 따로 20초 주기)

    // [2026-12-02] 처음엔 구체 → 그 뒤엔 소환할 수 있을 때 소환, 아니면 쉼
    // [2026-12-02] 보스 패턴 2개: 구체가 없으면 구체 → 오라 간격이 됐으면 오라 → 아니면 쉼(구체 패턴 = 잠깐 대기)
    protected override int SelectPattern()
    {
        // [2026-12-02 고침] 오라를 먼저 봄. 예전엔 구체가 먼저라서, 구체가 오라 조용한 시간에 막히면
        //   오라도 못 나오고 → 조용한 시간이 끝나지 않아 → 모든 패턴이 멈췄음
        int p;
        if (AuraReady()) p = 1;
        else p = 0;   // 0 = 구체 (아직 없으면 소환, 조용한 시간이면 잠깐 대기)
        lastPattern = p;
        return p;
    }

    protected override IEnumerator ExecutePattern(int index)
    {
        while (Stunned) yield return null;   // 무력화 중엔 다음 패턴을 시작하지 않음
        state = BossState.Attacking;
        if (index == 1) yield return Pattern_Aura();   // [2026-12-02] 1 = 오라 (소환은 SummonLoop)
        else yield return Pattern_Orbs();
    }

    // ── 패턴 1: 오라 (고리 파동) ── [2026-12-02] 파동이 끝날 때까지 다른 패턴을 쓰지 않음
    IEnumerator Pattern_Aura()
    {
        if (ring == null || fightTime < auraNextAt) { yield return PausableWait(1f); yield break; }
        auraNextAt = fightTime + ring.interval;
        GameObject w = ring.EmitNow();
        auraWave = w; auraLive = true;   // [2026-12-02] 사라지면 Update 가 '뒤 조용한 시간'을 시작
        float guard = 0f;
        while (w != null && guard < 20f) { guard += Dt; yield return null; }
    }

    // ── 중간 보스 소환 ── [2026-12-02] 전투 시작에 소환 → 둘 다 죽고(쉴드 파괴 · 무력화) 무력화가 끝난 뒤 summonCooldown 초 → 다시 소환
    IEnumerator SummonLoop()
    {
        if (archerPrefab == null && swordsmanPrefab == null) { FinishInitialSummon(); yield break; }   // [2026-12-02]
        while (fightOn)
        {
            while (fightOn && initialSummonDone && AuraQuiet(summonCastTime + 0.6f)) yield return null;   // [2026-12-02] 오라 앞뒤엔 소환 안 함 (첫 소환은 바로)
            otherBusyUntil = Mathf.Max(otherBusyUntil, fightTime + summonCastTime + 0.6f);
            yield return Pattern_Summon();
            if (!initialSummonDone) FinishInitialSummon();   // [2026-12-02]
            while (fightOn && (MinionAlive(archerMinion) || MinionAlive(swordsmanMinion))) yield return null;
            while (fightOn && Stunned) yield return null;
            yield return FightWait(summonCooldown);
        }
    }

    // ── 성창 ── [2026-12-02] 보스 패턴과 상관없이 spearInterval 초마다 (무력화 중엔 시간이 안 흐름)
    IEnumerator SpearTimerLoop()
    {
        while (fightOn)
        {
            yield return FightWait(spearInterval);
            float need = spearWarnTime + spearWarnHoldAfter + 0.6f;   // [2026-12-02] 예고 ~ 꽂힘까지
            while (fightOn && AuraQuiet(need)) yield return null;      // [2026-12-02] 오라 앞뒤엔 쏘지 않고 기다림
            if (fightOn && player != null && spearPrefab != null)
            {
                otherBusyUntil = Mathf.Max(otherBusyUntil, fightTime + need);
                yield return CastSpear();
            }
        }
    }

    // ── 패턴 0: 구체 ──
    IEnumerator Pattern_Orbs()
    {
        if (orbPrefab == null) yield break;
        if (orbSummoned) { yield return PausableWait(1f); yield break; }   // [2026-12-02] 처음 한 번 이후로는 만들지 않음
        if (AuraQuiet(orbCastTime + 0.3f)) { yield return PausableWait(0.5f); yield break; }   // [2026-12-02] 오라 앞뒤엔 소환 안 함
        otherBusyUntil = Mathf.Max(otherBusyUntil, fightTime + orbCastTime + 0.3f);
        int alive = 0;
        foreach (var g in spawned) if (g != null && g.GetComponent<FinalBossOrb>() != null) alive++;
        int toSpawn = orbCount - alive;
        if (toSpawn <= 0) { yield return PausableWait(1f); yield break; }

        yield return CastFlash(orbCastTime);
        for (int i = 0; i < toSpawn; i++)
        {
            Vector3 pos = transform.position + (Vector3)orbSpawnOffset + new Vector3((i - (toSpawn - 1) * 0.5f) * 1.8f, 0f, 0f);
            GameObject go = Instantiate(orbPrefab, pos, Quaternion.identity, SpawnParent);
            var orb = go.GetComponent<FinalBossOrb>();
            if (orb != null) orb.Init(this, orbTickDamage, 0f);   // [2026-12-02] 고정 틱 피해만 (게이지 삭제)
            Track(go);
        }
        orbSummoned = true;   // [2026-12-02]
    }

    // ── 패턴 1: 중간 보스 소환 ──
    IEnumerator Pattern_Summon()
    {
        yield return CastFlash(summonCastTime);
        // [2026-12-02] 새 하수인 → 쉴드 다시 80%, 사슬 · 밴드 모두 복구
        SetShield(true);   // [2026-12-02] 쉴드 그림이 디졸브로 나타남 (고리 모두 복구 포함)
        if (sfxShieldUp != null && sfxShieldUp.clip != null) BossSfxVoice.Play(sfxShieldUp.clip, sfxShieldUp.volume, sfxShieldUp.startAt, sfxShieldUp.maxTime, 0f, sfxShieldUp.pitch > 0.01f ? sfxShieldUp.pitch : 1f);   // [2026-12-03] 보호막 생성음
        shieldNow = shieldReduction;
        if (archerPrefab != null)
            archerMinion = SpawnMinion(archerPrefab, -1, BossCoreKind.Archer);
        if (swordsmanPrefab != null)
            swordsmanMinion = SpawnMinion(swordsmanPrefab, +1, BossCoreKind.Swordsman);
        shieldHitCount = 0;
        Tip("summon", TipSummonA, new[] { TipSummonA, TipSummonB });   // [2026-12-03] 영복 기믹 안내
        // [2026-12-03] 검사가 먼저 공격: 첫 차례를 검사로 정하고, 남아 있던 공유 대기를 지우고, 오라는 그 뒤로 미룸
        if (swordsmanMinion != null) { minionTurn = swordsmanMinion; minionNextTurnAt = fightTime; }
        if (initialSummonDone && ring != null && auraNextAt < fightTime + auraHoldAfterSummon) auraNextAt = fightTime + auraHoldAfterSummon;
        yield return PausableWait(0.5f);
    }

    BossController SpawnMinion(GameObject prefab, int side, BossCoreKind kind)
    {
        float x = transform.position.x + side * summonOffsetX;
        float aMin = 0f, aMax = 0f;
        if (useThirds)   // [2026-12-01] 방 가로 3등분
        {
            float yy = floorY + 1.5f;
            float L = SideWallX(-1, yy), R = SideWallX(+1, yy), W = R - L;
            if (side < 0) { x = L + W / 6f; aMin = L + areaWallMargin; aMax = L + W * 2f / 3f; }
            else { x = R - W / 6f; aMin = R - W * 2f / 3f; aMax = R - areaWallMargin; }
        }
        Vector3 pos = new Vector3(x, GroundY(x) + 0.2f, 0f);
        GameObject go = Instantiate(prefab, pos, Quaternion.identity, SpawnParent);
        BossController bc = go.GetComponent<BossController>();
        if (bc == null) { Destroy(go); return null; }

        bc.isSummonedMinion = true;   // 죽어도 보상 · 증강 창 · 슬로우 없음 (BossController)
        bc.minionDespawn = MinionGlitchOut;   // [2026-12-02] 죽으면 글리치로 사라짐
        if (recolorMinionFx)   // [2026-12-01] 스킬 색: 금색 메인 + 청록 서브
        {
            if (fxRecolor == null) fxRecolor = new MinionFxRecolor(SpawnParent);
            fxRecolor.recolorWarnings = recolorMinionWarnings;
            fxRecolor.hdrIntensityShift = minionFxIntensity;   // [2026-12-02]
            fxRecolor.Apply(bc);
        }
        bc.waitTurn = MinionWaitTurn;   // [2026-12-01] 두 하수인 중 무작위로 하나씩, 공유 대기 시간
        bool beaten = MidBossBeaten(kind);   // [2026-12-03] 잡고 왔으면 지금 패턴 · 체력 −20%, 안 잡았으면 패턴 전부 · 체력 +10%
        // [2026-12-01] 쓸 패턴 제한 · 활동 범위
        if (kind == BossCoreKind.Archer)
        {
            int[] banned = beaten ? archerBannedPatterns : null;   // [2026-12-03] 안 잡음 → 막힌 패턴 없음
            bc.patternFilter = p => banned == null || System.Array.IndexOf(banned, p) < 0;
            if (bc is ArcherMidBoss am)
            {
                am.noRain = beaten && !archerUseRain;   // [2026-12-02] 종공격(화살비) 다시 씀 · [2026-12-03] 안 잡음 → 늘 씀
                am.rainSafeCount = Mathf.Max(1, archerRainSafeZones);   // [2026-12-02] 맵이 넓어 안전 구간 여러 개
                am.rainFullRoom = true;   // [2026-12-02] 화살비 범위 = 방 전체 (궁수 활동 범위로 좁히지 않음)
                am.lineFromLeft = side < 0;   // [2026-12-02] 왼쪽 하수인이면 횡 일격을 왼쪽 끝 → 오른쪽
            }
        }
        else
        {
            int[] allowed = beaten ? swordsmanAllowedPatterns : null;   // [2026-12-03] 안 잡음 → 발도 · 검기 · 패리 · 난무 전부
            float born = fightTime;   // [2026-12-03] 나온 직후엔 발도(0) · 검기(1)로만 시작
            bc.patternFilter = p =>
            {
                if (fightTime - born < swordsmanFirstAttackWindow && p != 0 && p != 1) return false;
                return allowed == null || allowed.Length == 0 || System.Array.IndexOf(allowed, p) >= 0;
            };
            bc.cooldownTime = Mathf.Min(bc.cooldownTime, Mathf.Max(0.2f, swordsmanMinionCooldown));   // [2026-12-03]
        }
        if (useThirds)
        {
            bc.hasAreaLimit = true;
            bc.areaMinX = aMin;
            bc.areaMaxX = aMax;
            go.AddComponent<MinionArea>();   // 그래도 범위를 넘으면 위치를 안으로 붙잡음
        }
        if (minionMaterialSwaps != null && minionMaterialSwaps.Length > 0)
            go.AddComponent<MinionPalette>().Init(minionMaterialSwaps);   // [2026-12-01] 하수인 홀로그램 색 (원본 프리팹은 그대로)
        var gfx = go.AddComponent<MinionGlitchFx>();   // [2026-12-02] 나타날 때 글리치 (원본 중간 보스 프리팹은 그대로)
        gfx.inTime = minionGlitchInTime; gfx.outTime = minionGlitchOutTime;
        gfx.PlayIn();
        Stats s = go.GetComponent<Stats>();
        if (s != null)
        {
            s.maxHp = Mathf.Max(1, Mathf.RoundToInt(s.maxHp * minionHpScale * (beaten ? minionHpBeatenMul : minionHpUnbeatenMul)));   // [2026-12-03]
            s.currentHp = s.maxHp;
            s.advantageWinTakenMul = minionWeakDamageMul;   // [2026-12-03] 약점 속성으로 맞을 때 받는 피해 −10%
            s.advantageWinDealtMul = Mathf.Clamp(minionAdvantageMul, 1f, Stats.AdvantageWin) / Stats.AdvantageWin;   // [2026-12-03] 하수인이 유리한 속성으로 때릴 때 ×1.5 → ×1.25
            s.damageDealtMul = Mathf.Max(0f, minionDamageMul);   // [2026-12-03] 하수인이 주는 피해 전체 −5%
            if (!minionCanCrit) s.critChance = 0f;   // [2026-12-03] 하수인 치명타 없음 — 발도 마지막 타가 상성 ×1.5 · 치명타 ×2 로 48 (체력 100 의 절반)까지 튀었음
        }
        if (bc is SwordsmanMidBoss sm0) sm0.iaiFinalDamage = Mathf.Min(sm0.iaiFinalDamage, swordsmanIaiFinalDamage);   // [2026-12-03] 발도 마지막 타 1.6 → 1.3
        if (bc is SwordsmanMidBoss sm) sm.ShortenWindup(swordsmanWindupScale);   // [2026-12-03] 최종 보스방에서는 검사 선딜레이 짧게
        bc.Activate();

        // [2026-12-02] 코어 삭제 — 같은 프리팹(FB_MinionCore)을 '보스 연결 모드'로: 구슬 없이 밴드 · 사슬만, 시작점 = 보스
        if (minionCorePrefab != null)
        {
            Vector3 a = transform.position + (Vector3)tetherAnchorOffset;
            GameObject link = Instantiate(minionCorePrefab, a, Quaternion.identity, SpawnParent);
            var mc = link.GetComponent<FinalBossMinionCore>();
            if (mc != null) { mc.kind = kind; mc.BindTether(this, bc, transform, (Vector3)tetherAnchorOffset); }
            Track(link);
        }
        bc.OnDied += () => OnMinionDied(bc);   // [2026-12-02] 하수인이 죽으면 쉴드가 깨짐
        return bc;
    }

    /// <summary>[2026-12-03] 이번 판에 이 종류의 중간 보스를 잡았는지 (BossController.RecordMidBossDefeat 가 남긴 기록)</summary>
    bool MidBossBeaten(BossCoreKind kind)
    {
        if (midBossCheck == MidBossCheck.ForceBeaten) return true;
        if (midBossCheck == MidBossCheck.ForceUnbeaten) return false;
        bool b = RunManager.Instance != null && RunManager.Instance.GetUpgradeLevel(BossCore.DefeatKey(kind)) > 0;
        Debug.Log($"[최종 보스] {kind} 중간 보스 {(b ? "잡고 옴 → 지금 패턴 · 체력 −20%" : "안 잡음 → 패턴 전부 · 체력 +10%")}");
        return b;
    }

    // [2026-12-02] 하수인 사망 → 글리치로 사라진 뒤 제거
    void MinionGlitchOut(BossController b)
    {
        if (b == null) return;
        var fx = b.GetComponent<MinionGlitchFx>();
        if (fx == null) { Destroy(b.gameObject, 0.1f); return; }
        GameObject g = b.gameObject;
        fx.PlayOut(() => { if (g != null) Destroy(g); });
    }

    int AliveMinionCount()
    {
        int n = 0;
        if (MinionAlive(archerMinion)) n++;
        if (MinionAlive(swordsmanMinion)) n++;
        if (n == 0 && (archerMinion != null || swordsmanMinion != null))
        {
            // 둘 다 사라진 직후 → 다음 소환까지 대기 시간 시작
            archerMinion = null; swordsmanMinion = null;
            summonReadyAt = fightTime + summonCooldown;
        }
        return n;
    }

    static bool MinionAlive(BossController b) => b != null && !b.IsDefeated;

    // [2026-12-01] 하수인 순번: 나 말고 다른 하수인이 패턴(접근 · 공격)을 쓰는 중이면 true
    bool OtherMinionBusy(BossController self)
    {
        foreach (var m in Minions())
            if (m != self && m.IsInPattern) return true;
        return false;
    }

    // [2026-12-01] 하수인 공유 순번 — 두 하수인 중 무작위로 뽑힌 쪽만 패턴을 쓰고, 패턴이 끝나면 공유 대기 시간(minionSharedCooldown)
    BossController minionTurn;        // 이번 차례로 뽑힌 하수인
    float minionNextTurnAt;           // 공유 대기 시간이 끝나는 전투 시간
    bool minionWasBusy;

    // true = 기다려 (BossController.waitTurn)
    // [2026-12-01] 화면 규칙: 하수인은 플레이어 화면에 보일 때만 패턴을 씀.
    //   뽑힌 하수인이 화면 밖이면 → 화면이 자기 활동 범위(2/3)에 걸쳐 있으면 화면 가장자리로 나와서 씀,
    //   걸쳐 있지 않으면(갈 수 없는 곳) → 화면에 나올 수 있는 다른 하수인이 대신 씀. 둘 다 안 되면 기다림
    bool MinionWaitTurn(BossController self)
    {
        if (AuraQuiet(minionPatternReserve)) return true;   // [2026-12-02] 오라 앞뒤 조용한 시간엔 하수인도 쉼
        if (OtherMinionBusy(self)) return true;
        if (fightTime < minionNextTurnAt) return true;
        if (!MinionAlive(minionTurn) || minionTurn.IsGroggy || !CanShowOnScreen(minionTurn)) minionTurn = PickMinionTurn();   // [2026-12-02] 그로기면 다른 하수인
        if (minionTurn == null || minionTurn != self) return true;
        if (!OnScreen(self) && !BringToScreenEdge(self)) { minionTurn = null; return true; }
        return false;
    }

    // 무작위로 하나 뽑고, 그 하수인이 화면에 나올 수 없으면 나올 수 있는 다른 하수인
    BossController PickMinionTurn()
    {
        var alive = new List<BossController>(Minions());
        alive.RemoveAll(m => m.IsGroggy);   // [2026-12-02]
        if (alive.Count == 0) return null;
        BossController pick = alive[Random.Range(0, alive.Count)];
        if (CanShowOnScreen(pick)) return pick;
        foreach (var m in alive) if (m != pick && CanShowOnScreen(m)) return m;
        return null;
    }

    // 화면(2D 카메라)의 왼쪽 · 오른쪽 끝 x (여유만큼 안쪽)
    bool ScreenRange(out float left, out float right)
    {
        Camera cam = CameraFollow.Instance != null && CameraFollow.Instance.camera2D != null ? CameraFollow.Instance.camera2D : Camera.main;
        left = right = 0f;
        if (cam == null || !cam.orthographic) return false;
        float half = cam.orthographicSize * cam.aspect;
        float cx = cam.transform.position.x;
        left = cx - half + minionScreenMargin;
        right = cx + half - minionScreenMargin;
        return right > left;
    }

    static float MinionX(BossController m)
    {
        Collider2D c = m.GetComponent<Collider2D>();
        return c != null ? c.bounds.center.x : m.transform.position.x;
    }

    bool OnScreen(BossController m)
    {
        if (!ScreenRange(out float l, out float r)) return true;   // 카메라를 못 찾으면 막지 않음
        float x = MinionX(m);
        return x >= l && x <= r;
    }

    // 화면 안이거나, 화면 중 자기 활동 범위와 겹치는 곳이 있어 가장자리로 나올 수 있는지
    bool CanShowOnScreen(BossController m)
    {
        if (!MinionAlive(m)) return false;
        if (OnScreen(m)) return true;
        if (!ScreenRange(out float l, out float r)) return true;
        float aMin = m.hasAreaLimit ? m.areaMinX : float.NegativeInfinity;
        float aMax = m.hasAreaLimit ? m.areaMaxX : float.PositiveInfinity;
        return Mathf.Max(l, aMin) <= Mathf.Min(r, aMax);
    }

    // 화면 밖의 하수인을 자기 쪽 화면 가장자리(활동 범위 안)로 옮김. 옮길 수 없으면 false
    bool BringToScreenEdge(BossController m)
    {
        if (!ScreenRange(out float l, out float r)) return true;
        float aMin = m.hasAreaLimit ? m.areaMinX : float.NegativeInfinity;
        float aMax = m.hasAreaLimit ? m.areaMaxX : float.PositiveInfinity;
        float lo = Mathf.Max(l, aMin), hi = Mathf.Min(r, aMax);
        if (lo > hi) return false;
        float mx = MinionX(m);
        float target = Mathf.Clamp(mx < (l + r) * 0.5f ? l : r, lo, hi);
        Vector3 p = m.transform.position;
        p.x += target - mx;
        m.transform.position = p;
        Rigidbody2D rb = m.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.position = new Vector2(p.x, p.y); rb.velocity = Vector2.zero; }
        if (minionAppearFx != null)
        {
            var fx = Instantiate(minionAppearFx, new Vector3(target, p.y + 1f, 0f), Quaternion.identity, SpawnParent);
            Track(fx);
        }
        return true;
    }

    // 하수인 패턴이 끝나는 순간을 보고 공유 대기 시간을 시작 (Update 에서)
    void UpdateMinionTurn()
    {
        bool busy = false;
        foreach (var m in Minions()) if (m.IsInPattern) { busy = true; break; }
        if (busy && !minionWasBusy) minionTurn = null;   // 뽑힌 하수인이 시작함 → 다음 차례는 새로 뽑음
        if (!busy && minionWasBusy) minionNextTurnAt = fightTime + minionSharedCooldown;
        minionWasBusy = busy;
    }

    /// <summary>살아 있는 하수인들 (성창이 피해를 줄 때 씀)</summary>
    public IEnumerable<BossController> Minions()
    {
        if (MinionAlive(archerMinion)) yield return archerMinion;
        if (MinionAlive(swordsmanMinion)) yield return swordsmanMinion;
    }

    /// <summary>[2026-12-02] 하수인이 죽음 → 하나 남으면 쉴드 일부 파손(40% 경감), 둘 다 죽으면 쉴드 파괴 + 무력화</summary>
    void OnMinionDied(BossController who)
    {
        if (!fightOn) return;
        int alive = 0;
        foreach (var m in Minions()) if (m != who) alive++;
        if (alive > 0)
        {
            if (shieldOrb != null) shieldOrb.BreakGroup(who == archerMinion ? 0 : 1);   // [2026-12-02] 그 하수인 몫의 사슬 · 밴드가 끊어짐
            if (sfxChainBreak != null && sfxChainBreak.clip != null) BossSfxVoice.Play(sfxChainBreak.clip, sfxChainBreak.volume, sfxChainBreak.startAt, sfxChainBreak.maxTime, 0f, sfxChainBreak.pitch > 0.01f ? sfxChainBreak.pitch : 1f);   // [2026-12-03]
            if (shieldUp && shieldNow > shieldReductionDamaged)
            {
                shieldNow = shieldReductionDamaged;
                if (shieldBreakFx != null) Instantiate(shieldBreakFx, transform.position + Vector3.up * 3f, Quaternion.identity, SpawnParent);
                SetShieldLook(0.5f);
            }
            Tip("onedown", TipOneDown, new[] { TipOneDown });   // [2026-12-03]
        }
        else BreakShield();
    }

    /// <summary>하수인 코어가 부서짐 → 그 하수인 사라짐 + 쉴드 깨짐 + 무력화 ([2026-12-02] 코어 삭제로 안 씀)</summary>
    public void OnMinionCoreBroken(FinalBossMinionCore core)
    {
        if (core != null && MinionAlive(core.Minion))
        {
            Health h = core.Minion.GetComponent<Health>();
            if (h != null) h.ForceDie();
        }
        BreakShield();
    }

    void BreakShield()
    {
        if (shieldUp && sfxShieldBreak != null && sfxShieldBreak.clip != null) BossSfxVoice.Play(sfxShieldBreak.clip, sfxShieldBreak.volume, sfxShieldBreak.startAt, sfxShieldBreak.maxTime, 0f, sfxShieldBreak.pitch > 0.01f ? sfxShieldBreak.pitch : 1f);   // [2026-12-03] 보호막 파괴음
        if (shieldUp && shieldBreakFx != null)
            Instantiate(shieldBreakFx, transform.position + Vector3.up * 3f, Quaternion.identity, SpawnParent);
        if (shieldUp) Tip("shieldbreak", TipShieldBreak, new[] { TipShieldBreak }, true);   // [2026-12-03] 매번 알림
        SetShield(false);
        stunTimer = Mathf.Max(stunTimer, stunDuration);
    }

    // [2026-12-02] instant = 연출 없이 바로 (전투 전). 아니면 쉴드 그림이 디졸브로 생기고 사라짐 (FinalBossShieldOrb)
    void SetShield(bool on, bool instant = false)
    {
        shieldUp = on;
        if (!on) shieldNow = 0f;   // [2026-12-02]
        if (shieldOrb != null)
        {
            if (on) shieldOrb.Appear();
            else if (instant) shieldOrb.HideNow();
            else shieldOrb.Vanish();
        }
        else if (shieldVisual != null) shieldVisual.SetActive(on);
        if (on) SetShieldLook(1f);   // [2026-12-02]
    }

    // [2026-12-02] 쉴드 그림 진하기 (일부 파손 = 0.5)
    readonly Dictionary<SpriteRenderer, float> shieldBaseAlpha = new Dictionary<SpriteRenderer, float>();
    void SetShieldLook(float k)
    {
        if (shieldVisual == null) return;
        foreach (var sr in shieldVisual.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!shieldBaseAlpha.TryGetValue(sr, out float a0)) { a0 = sr.color.a; shieldBaseAlpha[sr] = a0; }
            Color c = sr.color; c.a = a0 * k; sr.color = c;
        }
    }

    /// <summary>[2026-12-02] 고리 파동 응축이 시작될 때 — 영복이 지금 플레이어 자리에 중화 영역 소환, 파동이 사라지면 거둠</summary>
    public void ShowNeutralZone(GameObject wave)
    {
        if (neutralZone == null || player == null) return;
        if (neutralZone.transform.parent != SpawnParent) neutralZone.transform.SetParent(SpawnParent, true);   // 보스가 뒤집혀도 따라 움직이지 않게
        float px = PlayerCenter().x;
        neutralZone.ShowAt(new Vector3(px, GroundY(px), 0f));   // [2026-12-02] 바닥에 서는 박스
        StartCoroutine(HideNeutralZoneAfter(wave));
        Tip("aura", TipAuraA, new[] { TipAuraA, TipAuraB }, true);   // [2026-12-03] 매번 알림, 대사만 무작위
    }

    IEnumerator HideNeutralZoneAfter(GameObject wave)
    {
        float guard = 0f;
        while (wave != null && guard < 20f) { guard += Time.deltaTime; yield return null; }
        if (neutralZone != null) neutralZone.Hide();
    }

    // ───────────────────────── [2026-12-03] 영복 기믹 안내 통신 ─────────────────────────
    [Header("[ 영복 기믹 안내 ]")]
    [Tooltip("보스전 기믹을 영복 통신으로 알려 줌")]
    public bool gimmickTips = true;
    [Tooltip("같은 상황이 두 번째부터 다시 말할 확률 (처음은 반드시 말함)")]
    [Range(0f, 1f)] public float tipRepeatChance = 0.5f;
    [Tooltip("안내와 안내 사이 최소 간격(초)")]
    public float tipMinGap = 5f;
    [Tooltip("보호막이 온전한 보스를 이만큼 때리면 '하수인부터' 안내")]
    public int tipShieldHits = 5;

    const string TipSummonA = "저 사슬 보여? 저 둘이 주인의 보호막을 붙들고 있어. 둘부터 끊어!";
    const string TipSummonB = "또 불러냈어. 같은 순서야, 사슬부터 끊어.";
    const string TipShieldHit = "지금 주인 때려 봤자 간지럽지도 않아. 사슬 달린 놈부터!";
    const string TipOneDown = "하나 끊었다! 보호막이 얇아졌어. 나머지 하나!";
    const string TipShieldBreak = "보호막 깨졌다! 주인이 내려왔어, 지금 다 쏟아부어!";
    const string TipAuraA = "큰 거 온다! 발밑에 안전지대 깔았어. 거기서 한 발짝도 나오지 마!";
    const string TipAuraB = "또 온다, 초록 구역 안으로!";
    const string TipAuraHit = "구역 안에 있으라니까! 내가 괜히 깔아 준 줄 알아?";
    const string TipAuraSafe = "봤지? 내 솜씨야. 끝났으니까 다시 나가!";
    const string TipSpearWarn = "머리 위! 바닥에 표시 뜨면 바로 비켜!";
    const string TipSpearWall = "창이 길을 막네. …잠깐, 저거 하수인 머리 위로 떨어뜨리면 어떻게 되지?";
    const string TipSpearMinion = "명중! 정신 못차리는 것 좀 봐! 속이 다 시원하네!";

    readonly HashSet<string> tipSeen = new HashSet<string>();
    float tipLastAt = -99f;
    int shieldHitCount;

    // 처음 = first 를 반드시. 두 번째부터 = tipRepeatChance 확률로 pool 중 무작위 (always 면 매번)
    void Tip(string key, string first, string[] pool, bool always = false)
    {
        if (!gimmickTips || !fightOn) return;
        bool isFirst = !tipSeen.Contains(key);
        if (!isFirst)
        {
            if (pool == null || pool.Length == 0) return;
            if (!always && (Time.unscaledTime - tipLastAt < tipMinGap || Random.value > tipRepeatChance)) return;
        }
        string line = isFirst ? first : pool[Random.Range(0, pool.Length)];
        if (YoungbokChatter.BossTip(line)) { tipSeen.Add(key); tipLastAt = Time.unscaledTime; }
    }

    public void TipAuraJudged(bool safe)
    {
        if (safe) Tip("aurasafe", TipAuraSafe, new[] { TipAuraSafe });
        else Tip("aurahit", TipAuraHit, new[] { TipAuraHit });
    }
    public void TipSpearLanded(bool hitMinion)
    {
        if (hitMinion) Tip("spearminion", TipSpearMinion, new[] { TipSpearMinion });
        else if (MinionAlive(archerMinion) || MinionAlive(swordsmanMinion)) Tip("spearwall", TipSpearWall, new[] { TipSpearWall });
    }

    // 쉴드가 받는 피해를 줄임 + 온전한 보호막을 계속 때리면 안내
    int AbsorbDamage(int d)
    {
        if (!(shieldUp && d > 0 && shieldNow > 0f)) return d;
        if (shieldNow >= shieldReduction - 0.001f && ++shieldHitCount >= Mathf.Max(1, tipShieldHits))
        {
            shieldHitCount = 0;
            Tip("shieldhit", TipShieldHit, new[] { TipShieldHit });
        }
        return Mathf.Max(1, Mathf.RoundToInt(d * (1f - shieldNow)));
    }

    // 패턴 준비 동작 (임시: 몸이 밝게 깜빡임)
    IEnumerator CastFlash(float time)
    {
        float t = 0f;
        while (t < time)
        {
            t += Dt;
            if (spriteRenderer != null && !Stunned)
                spriteRenderer.color = Color.Lerp(bodyBaseColor, Color.white * 1.5f, 0.5f + 0.5f * Mathf.Sin(t * 20f));
            yield return null;
        }
        if (spriteRenderer != null && !Stunned) spriteRenderer.color = bodyBaseColor;
    }

    // ───────────────────────── 성창 ─────────────────────────
    void QueueSpear()
    {
        spearQueue++;
        if (gauge != null) { gauge.Flash(); gauge.ResetValue(); }
    }

    IEnumerator SpearLoop()
    {
        while (true)
        {
            if (spearQueue > 0 && !Stunned && player != null && spearPrefab != null)
            {
                spearQueue--;
                yield return CastSpear();
            }
            yield return null;
        }
    }

    IEnumerator CastSpear()
    {
        float minX = transform.position.x - arenaHalfWidth + 0.5f, maxX = transform.position.x + arenaHalfWidth - 0.5f;
        float x = Mathf.Clamp(PlayerCenter().x, minX, maxX);
        float gy = GroundY(x);
        Tip("spearwarn", TipSpearWarn, new[] { TipSpearWarn });   // [2026-12-03]
        if (sfxSpearWarn != null && sfxSpearWarn.clip != null) BossSfxVoice.Play(sfxSpearWarn.clip, sfxSpearWarn.volume, sfxSpearWarn.startAt, sfxSpearWarn.maxTime, 0f, sfxSpearWarn.pitch > 0.01f ? sfxSpearWarn.pitch : 1f);   // [2026-12-03] 경고음
        WarningZone wz = null;
        if (spearWarningPrefab != null)
        {
            wz = WarningZone.Spawn(spearWarningPrefab, new Vector3(x, gy + arenaHeight * 0.5f, 0f), new Vector2(spearWarnWidth, arenaHeight), spearWarnTime + spearWarnHoldAfter);   // [2026-12-02] 꽂힐 때까지
            if (wz != null) { wz.transform.SetParent(SpawnParent, true); Track(wz.gameObject); }
        }
        // [2026-12-02] 예고: 경고 박스가 플레이어 x 를 따라감 → 마지막 spearWarnLock 초는 멈춤
        float wt = 0f;
        while (wt < spearWarnTime)
        {
            float dt = Dt;
            wt += dt;
            if (wt < spearWarnTime - spearWarnLock && player != null && dt > 0f)
            {
                float want = Mathf.Clamp(PlayerCenter().x, minX, maxX);
                x = Mathf.Lerp(x, want, 1f - Mathf.Exp(-spearTrackSharpness * dt));
                if (wz != null) wz.transform.position = new Vector3(x, GroundY(x) + arenaHeight * 0.5f, wz.transform.position.z);
            }
            yield return null;
        }
        gy = GroundY(x);

        // [2026-12-02] 꽂힌 성창이 너무 많으면 가장 오래된 것부터 부숨 (방이 막히지 않게)
        var standing = new List<HolySpear>();
        foreach (var s0 in HolySpear.All) if (s0 != null && s0.Landed) standing.Add(s0);
        for (int i = 0; i <= standing.Count - Mathf.Max(1, spearMaxAlive); i++) standing[i].Break();
        GameObject go = Instantiate(spearPrefab, new Vector3(x, gy, 0f), Quaternion.identity, SpawnParent);
        var sp = go.GetComponent<HolySpear>();
        if (sp != null) sp.Begin(this);
        Track(go);
    }

    // ───────────────────────── 유성 ─────────────────────────
    IEnumerator MeteorLoop()
    {
        if (meteorPrefab == null) yield break;
        yield return FightWait(Mathf.Max(0f, meteorFirstDelay - meteorWarnLead));
        while (true)
        {
            int side = Random.value < 0.5f ? -1 : 1;

            // 예고: 그쪽 끝 위에서 에너지가 점점 모임 (끝 5초는 빠르게 깜빡임)
            GameObject marker = null;
            Vector3 mpos = new Vector3(transform.position.x + side * (arenaHalfWidth - 1f), floorY + arenaHeight * 0.75f, 0f);
            if (meteorChargePrefab != null) { marker = Instantiate(meteorChargePrefab, mpos, Quaternion.identity, SpawnParent); Track(marker); }
            SpriteRenderer msr = marker != null ? marker.GetComponentInChildren<SpriteRenderer>() : null;
            Color mcol = msr != null ? msr.color : Color.white;

            float w = 0f;
            while (w < meteorWarnLead)
            {
                if (!Stunned) w += Dt;
                if (marker != null)
                {
                    float k = Mathf.Clamp01(w / Mathf.Max(0.01f, meteorWarnLead));
                    marker.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 3f, k);
                    if (msr != null)
                    {
                        float left = meteorWarnLead - w;
                        float blink = left < 5f ? 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(6f, 30f, 1f - left / 5f)) : 1f;
                        msr.color = new Color(mcol.r, mcol.g, mcol.b, mcol.a * Mathf.Lerp(0.3f, 1f, k) * blink);
                    }
                }
                yield return null;
            }
            if (marker != null) Destroy(marker);

            yield return MeteorShower(side);
            yield return FightWait(Mathf.Max(0f, meteorInterval - meteorWarnLead));
        }
    }

    IEnumerator MeteorShower(int side)
    {
        float gap = meteorCount > 0 ? meteorDuration / meteorCount : 0.2f;
        Vector2 dir = new Vector2(-side, -Mathf.Tan(meteorAngle * Mathf.Deg2Rad)).normalized;
        for (int i = 0; i < meteorCount; i++)
        {
            float x = transform.position.x + side * (arenaHalfWidth + 1.5f);
            float y = floorY + Random.Range(arenaHeight * 0.45f, arenaHeight + 1.5f);
            GameObject go = Instantiate(meteorPrefab, new Vector3(x, y, 0f), Quaternion.identity, SpawnParent);
            var m = go.GetComponent<FinalBossMeteor>();
            if (m != null) m.Launch(this, dir * meteorSpeed, meteorDamageMul, meteorGaugeGain, meteorSpearDamageRatio / Mathf.Max(1, meteorCount), meteorSpearDamageRatio);   // [2026-12-02] 하나당 = 전체 ÷ 개수
            Track(go);
            yield return PausableWait(gap);
        }
    }

    // [2026-12-02] 첫 보호막 + 소환이 끝남 → 다른 패턴을 풀고 첫 오라 시각을 정함
    void FinishInitialSummon()
    {
        initialSummonDone = true;
        auraNextAt = fightTime + Mathf.Max(ring != null ? ring.firstDelay : 4f, auraHoldAfterSummon);   // [2026-12-03] 첫 오라는 하수인 첫 공격 뒤
    }

    // [2026-12-02] 쉴드가 있으면 hoverHeight, 없으면 lowHoverHeight 로 부드럽게 오르내림 (바닥 floorY 기준)
    void UpdateHover(float dt)
    {
        if (dt <= 0f) return;
        float target = shieldUp ? hoverHeight : lowHoverHeight;
        curHover = Mathf.SmoothDamp(curHover, target, ref hoverVel, Mathf.Max(0.05f, hoverMoveTime * 0.5f), Mathf.Infinity, dt);
        Vector3 p = transform.position;
        p.y = floorY + curHover;
        transform.position = p;
    }

    // [2026-12-02 고침] 오라를 지금 쓸 수 있는지: 오라 시각이 됐고, 다른 패턴이 끝난 지 auraQuietBefore 초가 지남
    //   혹시 다른 패턴이 끝나지 않아도 오라 시각보다 auraForceLate 초 늦어지면 그냥 씀 (전체가 멈추는 일 방지)
    bool AuraReady()
    {
        if (ring == null || fightTime < auraNextAt) return false;
        if (fightTime - Mathf.Max(otherBusyUntil, minionBusyAt) >= auraQuietBefore) return true;
        return fightTime >= auraNextAt + auraForceLate;
    }

    // [2026-12-02] 오라 규칙: 지금부터 need 초 걸리는 패턴을 시작하면 오라 앞뒤 조용한 시간에 걸치는지
    //   오라 파동 중 · 오라 뒤 auraQuietAfter 초 안 · 끝나는 시점이 '다음 오라 − auraQuietBefore' 를 넘으면 true (= 시작하지 말 것)
    //   다음 오라 시각이 지나도 오라가 아직 안 나왔으면(무력화 등) 계속 true → 오라가 먼저 나옴
    public bool AuraQuiet(float need)
    {
        if (!initialSummonDone) return true;   // [2026-12-02] 첫 보호막 + 소환 전엔 다른 패턴 없음
        if (ring == null) return false;
        if (auraLive || fightTime < auraQuietUntil) return true;
        return fightTime + Mathf.Max(0f, need) > auraNextAt - auraQuietBefore;
    }

    // 무력화 · 퍼즈 동안은 흐르지 않는 대기
    IEnumerator FightWait(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            if (!Stunned) t += Dt;
            yield return null;
        }
    }

    // ───────────────────────── 플레이어 피해 · 게이지 ─────────────────────────
    public Vector3 PlayerCenter()
    {
        if (player == null) return transform.position;
        Collider2D c = player.GetComponent<Collider2D>();
        return c != null ? c.bounds.center : player.position;
    }

    /// <summary>보스 패턴 한 방 (넉백 있음). 실제로 맞았으면 게이지를 채우고 true</summary>
    public bool HitPlayer(float damageMul, float gaugeGain, Vector3 from, float knockX = 3f, float knockY = 2f)
    {
        if (player == null || !fightOn) return false;
        Health h = player.GetComponent<Health>();
        if (h == null || !h.CanBeHit()) return false;
        int dmg = Mathf.Max(1, Mathf.RoundToInt(Atk * damageMul));
        int dir = player.position.x >= from.x ? 1 : -1;
        ownHit = true;
        try { h.TakeDamage(dmg, dir, knockX, knockY); }
        finally { ownHit = false; }
        AddGauge(gaugeGain);
        return true;
    }

    /// <summary>틱 피해 (넉백 · 경직 없음 — 구체처럼 붙어 있는 동안 계속 들어가는 피해)</summary>
    public bool TickPlayer(float damageMul, float gaugeGain)
    {
        if (player == null || !fightOn) return false;
        Health h = player.GetComponent<Health>();
        if (h == null || !h.CanBeHit(true)) return false;
        h.TakeDotDamage(Mathf.Max(1, Mathf.RoundToInt(Atk * damageMul)));
        AddGauge(gaugeGain);
        return true;
    }

    /// <summary>[2026-12-02] 고정 틱 피해 (구체용) — 넉백 · 경직 없음, 게이지 채움</summary>
    public bool TickPlayerFlat(int dmg, float gaugeGain)
    {
        if (player == null || !fightOn) return false;
        Health h = player.GetComponent<Health>();
        if (h == null || !h.CanBeHit(true)) return false;
        h.TakeDotDamage(Mathf.Max(1, dmg));
        AddGauge(gaugeGain);
        return true;
    }

    void OnPlayerDamaged(int dmg)
    {
        // 하수인(중간 보스) 공격에 맞았을 때도 게이지가 참. 이 보스가 직접 넣은 피해는 HitPlayer 에서 이미 채움
        if (ownHit || dmg <= 0 || !fightOn) return;
        if (MinionAlive(archerMinion) || MinionAlive(swordsmanMinion)) AddGauge(gaugePerMinionHit);
    }

    public void AddGauge(float v)
    {
        // [2026-12-02] 게이지 삭제 — 아무것도 안 함
    }

    // ───────────────────────── 도움 ─────────────────────────
    /// <summary>x 위치의 바닥 높이 (성창은 무시)</summary>
    public float GroundY(float x)
    {
        // 천장 안에서 쏘면 천장을 바닥으로 잡으므로, 보스 바닥보다 조금 위에서 아래로 쏜다
        Vector2 from = new Vector2(x, floorY + 2f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(from, Vector2.down, 8f, LayerMask.GetMask("ground"));
        foreach (var h in hits)
        {
            if (h.collider.isTrigger) continue;
            if (h.collider.GetComponentInParent<HolySpear>() != null) continue;
            if (h.point.y >= from.y - 0.001f) continue;   // 시작점이 벽 안인 경우
            return h.point.y;
        }
        return floorY;
    }

    // [2026-12-01] 보스 위치에서 옆으로 쏴서 찾은 방 벽의 x (못 찾으면 coreOffsetX 자리)
    public float SideWallX(int side, float y)   // [2026-12-01] 고리 파동(GoldRingPulse)이 벽까지 거리를 재려고 public 으로
    {
        Vector2 from = new Vector2(transform.position.x, y);
        RaycastHit2D[] hits = Physics2D.RaycastAll(from, Vector2.right * side, arenaHalfWidth + 15f, LayerMask.GetMask("ground"));
        foreach (var h in hits)
        {
            if (h.collider.isTrigger) continue;
            if (h.collider.GetComponentInParent<HolySpear>() != null) continue;   // 성창은 벽이 아님
            return h.point.x;
        }
        return transform.position.x + side * (coreOffsetX + coreWallMargin);
    }

    public void Track(GameObject go)
    {
        spawned.RemoveAll(g => g == null);
        if (go != null) spawned.Add(go);
    }

    void SetTether(LineRenderer lr, bool on)
    {
        if (lr != null) lr.enabled = on;
    }

    void UpdateTether(LineRenderer lr, BossController minion)
    {
        if (lr == null) return;
        bool on = MinionAlive(minion);
        lr.enabled = on;
        if (!on) return;
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, transform.position + Vector3.up * 3f);
        Collider2D c = minion.GetComponent<Collider2D>();
        lr.SetPosition(1, c != null ? c.bounds.center : minion.transform.position);
    }

    // ───────────────────────── 사망 ─────────────────────────
    protected override bool HasPhase2 => false;   // 1페이즈만

    protected override void OnTrueDeath()
    {
        fightOn = false;
        CombatEvents.PlayerDamaged -= OnPlayerDamaged;
        if (ring != null) ring.Stop();

        // 하수인 · 구체 · 유성 · 성창 · 코어 · 경고 모두 정리 (성창이 막아 둔 길도 열림)
        if (archerMinion != null) Destroy(archerMinion.gameObject);
        if (swordsmanMinion != null) Destroy(swordsmanMinion.gameObject);
        foreach (var g in spawned) if (g != null) Destroy(g);
        spawned.Clear();
        foreach (var s in new List<HolySpear>(HolySpear.All)) if (s != null) Destroy(s.gameObject);

        if (gauge != null) gauge.gameObject.SetActive(false);
        if (neutralZone != null) neutralZone.Hide();   // [2026-12-02]
        SetTether(tetherArcher, false);
        SetTether(tetherSwordsman, false);
        SetShield(false);
        stunTimer = 0f;
        if (spriteRenderer != null) spriteRenderer.color = bodyBaseColor;

        if (ScriptedDefeat == null) StartStoryBridge();   // [2026-12-03] 방에 패배 연출 컷신이 없을 때만 (예비: 대사 → 암전 → 다음 스테이지)
        base.OnTrueDeath();   // 패배 연출이 연결돼 있으면 죽지 않고 제자리에 멈춘 뒤 그 연출로 넘어감 (BossController.ScriptedDefeatDeath)
    }

    // [2026-12-03] 최종 보스 처치 → 다음 스테이지로 넘어가는 연출 (예전 1스테이지 보스방 컷신이 하던 '암전 → 다음 방 → 깨어남'을 이어 줌)
    //  새 최종 보스방에는 그 컷신이 꺼져 있어, 처치해도 암전 · 깨어남 없이 포탈만 열렸음.
    //  보스 · 방이 지워져도 이어지도록 화면 덮개(CutsceneOverlay — 씬에 계속 남음)에서 돌린다. 다음 칸이 없으면(스테이지 구성 끝) 아무것도 안 함
    [Header("[ 처치 뒤 다음 스테이지 연출 ] [2026-12-03]")]
    [Tooltip("켜면 처치 뒤 화면이 어두워지고 다음 스테이지에서 깨어나는 연출로 넘어감")]
    public bool storyBridgeOnDeath = true;
    [Tooltip("처치 뒤 어두워지기 시작할 때까지 (초, 실제 시간) — 보상 창이 뜨면 그 창이 닫힌 뒤부터 셈")]
    public float storyBridgeDelay = 2.0f;
    [Tooltip("어두워지는 시간 (초)")]
    public float storyBridgeFade = 1.4f;
    // [2026-12-03] 예전 1스테이지 보스방 컷신의 처치 뒤 대사를 그대로 가져옴 (방 안에 꺼져 있는 예전 컷신의 엔딩 대화창을 빌려 씀)
    [Tooltip("어두워지기 전에 차례로 띄울 대화 세트 이름 (엔딩 대화창의 Condition Key). 비우면 대사 없이 바로 어두워짐")]
    public string[] storyBridgeTalkKeys = { "win1a", "win1b", "win2" };
    [Tooltip("화면이 어두워진 뒤 검은 화면 위에 띄울 대화 세트 이름 (비우면 없음)")]
    public string storyBridgeBlackTalkKey = "end4";

    [Header("[ 하수인 밸런스 ] [2026-12-03]")]
    [Tooltip("하수인(중간 보스)이 약점 속성으로 맞을 때 받는 피해 배율 (0.9 = −10%. 유리 상성 ×1.5 에 한 번 더 곱함 → ×1.35)")]
    public float minionWeakDamageMul = 0.9f;
    [Tooltip("검사 하수인의 공격 전 준비 시간 배율 (0.65 = 35% 짧게). 1 = 중간 보스 때와 같음")]
    public float swordsmanWindupScale = 0.65f;
    [Tooltip("끄면 하수인(검사 · 궁수)의 공격에 치명타(2배)가 안 뜸. 중간 보스방의 진짜 중간 보스는 그대로")]
    public bool minionCanCrit = false;
    [Tooltip("하수인이 유리한 속성으로 플레이어를 때릴 때의 배율 (기본 규칙은 1.5). 1.25 = 덜 아프게")]
    public float minionAdvantageMul = 1.25f;
    [Tooltip("하수인(검사 · 궁수)이 주는 피해 전체 배율 (0.85 = −15%). 피해가 정수라 −5% 로는 값이 안 바뀌어서 모든 공격이 1 이상 줄어드는 값으로 잡음")]
    public float minionDamageMul = 0.85f;
    [Tooltip("검사 하수인의 발도 마지막 타 배율 (중간 보스 때는 1.6)")]
    public float swordsmanIaiFinalDamage = 1.3f;
    // [2026-12-03] 검사 하수인이 나온 뒤 5초 안에 첫 공격이 나오게 (예전: 첫 소환 직후 오라가 먼저 나와 약 13초)
    [Tooltip("검사 하수인의 공격 사이 쉬는 시간 (초). 중간 보스 때 값(3)보다 짧게 — 등장 뒤 이 시간이 지나면 첫 공격 자세")]
    public float swordsmanMinionCooldown = 1.5f;   // [2026-12-03] 2 → 1.5 (공유 대기와 같게)
    [Tooltip("하수인을 소환한 뒤 이 시간(초) 안에는 오라가 나오지 않음 (하수인이 먼저 한 번 공격). 첫 오라도 여기에 맞춰 늦어짐")]
    public float auraHoldAfterSummon = 8f;
    [Tooltip("검사 하수인이 나온 뒤 이 시간(초) 동안은 첫 패턴을 발도 · 검기로만 고름 (패리 · 난무 차징으로 시작하지 않게)")]
    public float swordsmanFirstAttackWindow = 5f;

    [Tooltip("켜면 방 안의 예전 보스 컷신(Boss2_IntroCutscene)의 '패배 연출' 26단계를 그대로 재생: 보스가 흩어졌다 되살아나고 검사가 헤네시를 벰 → 다음 스테이지. 끄면 대사만 띄우는 예비 방식")]
    public bool storyCutsceneOnDeath = true;

    // [2026-12-03] 전투 시작 때 방 안의 예전 컷신을 '패배 연출 전용'으로 켜서 연결한다. 다음 칸이 없으면(스테이지 구성 끝) 연결하지 않음 → 평소처럼 사망
    void HookDefeatCutscene()
    {
        if (!storyBridgeOnDeath || !storyCutsceneOnDeath || ScriptedDefeat != null) return;
        var map = MapManager.Instance;
        if (map == null || !map.PlanActive || StageFlow.CurrentIsLast) return;
        var room = transform.root;
        var seq = room != null ? room.GetComponentInChildren<CutsceneSequencer>(true) : null;
        if (seq == null || !seq.PrepareDefeatFor(this)) return;
        ScriptedDefeat = seq.PlayDefeat;
        Debug.Log("[최종 보스] 처치 뒤 연출 연결: " + seq.name + " (패배 연출 " + seq.defeatSteps.Count + "단계)");
    }

    void StartStoryBridge()
    {
        if (!storyBridgeOnDeath) return;
        var map = MapManager.Instance;
        if (map == null || !map.PlanActive || StageFlow.CurrentIsLast) return;
        Font f1 = null, f2 = null;
        var room = transform.root;
        var seq = room != null ? room.GetComponentInChildren<CutsceneSequencer>(true) : null;   // 꺼져 있는 예전 컷신에서 글꼴만 빌림
        if (seq != null) { f1 = seq.dialogueFont; f2 = seq.dialogueSpeakerFont; }
        // [2026-12-03] 예전 컷신 안의 엔딩 대화창을 빌림. 컷신이 꺼져 있으면 대화창도 못 켜지므로 컷신 밖(같은 방 안)으로 옮겨 둔다 — 방이 지워질 때 같이 지워짐
        NPC npc = seq != null ? seq.GetComponentInChildren<NPC>(true) : null;
        if (npc != null && !seq.gameObject.activeInHierarchy && seq.transform.parent != null)
        {
            Transform top = npc.transform;
            while (top.parent != null && top.parent != seq.transform) top = top.parent;
            top.SetParent(seq.transform.parent, false);
            if (top != npc.transform && !top.gameObject.activeSelf) top.gameObject.SetActive(true);
        }
        var ov = CutsceneOverlay.Get();
        ov.StartCoroutine(StoryBridge(ov, storyBridgeDelay, storyBridgeFade, f1, f2, StageFlow.Current, npc, storyBridgeTalkKeys, storyBridgeBlackTalkKey));
    }

    // 엔딩 대화창의 대화 세트 하나를 열고 끝날 때까지 기다림 (세트가 없으면 그냥 지나감)
    static IEnumerator StoryTalk(NPC npc, string key)
    {
        if (npc == null || string.IsNullOrEmpty(key)) yield break;
        npc.SetCondition(key, PlayerController.Instance);
        yield return null;
        while (npc != null && npc.IsTalking) yield return null;
    }

    static IEnumerator StoryBridge(CutsceneOverlay ov, float delay, float fade, Font f1, Font f2, int stageIndex, NPC npc, string[] talkKeys, string blackTalkKey)
    {
        yield return null;
        // 보스 처치 슬로모션 · 보상 창이 끝난 뒤부터
        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime) yield return null;
        while (BossSlowMotion.IsPlaying || AugmentOfferDirector.IsBusy || GamePause.IsPaused) yield return null;
        for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;
        while (AugmentOfferDirector.IsBusy || GamePause.IsPaused) yield return null;

        var map = MapManager.Instance;
        if (map == null || !map.PlanActive) yield break;
        if (StageFlow.Current != stageIndex) yield break;   // 그 사이 포탈 등으로 이미 다음 칸으로 넘어갔으면 아무것도 안 함 (칸을 두 번 넘기지 않게)
        var pc = PlayerController.Instance;
        if (pc != null) pc.LockControl(ov);
        if (talkKeys != null)
            foreach (var key in talkKeys) yield return StoryTalk(npc, key);   // 처치 뒤 대사 (흩어짐 → 되살아남 → 삭제)
        ov.Fade(Color.black, 1f, fade);
        for (float t = 0f; t < fade + 0.3f; t += Time.unscaledDeltaTime) yield return null;
        yield return StoryTalk(npc, blackTalkKey);                            // 검은 화면 위 독백
        if (pc != null) pc.ResumeControl(ov);   // 이 방의 플레이어 잠금은 풀고 넘어감 (다음 방 플레이어는 깨어남 연출이 잠금)
        if (StageFlow.Current != stageIndex) { ov.Fade(Color.black, 0f, 0.5f); yield break; }
        map.GoNext();
        StageWakeUp.Play("영복", new string[0], f1, f2);
    }

    protected override void OnDrawGizmosSelected()
    {
        Vector3 p = transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(p + Vector3.up * arenaHeight * 0.5f, new Vector3(arenaHalfWidth * 2f, arenaHeight, 0f));
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(p + new Vector3(-summonOffsetX, 0.5f), 0.5f);
        Gizmos.DrawWireSphere(p + new Vector3(summonOffsetX, 0.5f), 0.5f);
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(p + new Vector3(-coreOffsetX, coreHeight), 0.6f);
        Gizmos.DrawWireSphere(p + new Vector3(coreOffsetX, coreHeight), 0.6f);
    }
}
