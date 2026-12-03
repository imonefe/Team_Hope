using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 성창 — 성창 게이지가 다 차면 플레이어 x 위치에 위에서 내리꽂힌다.
///  1) 떨어짐 (fallTime) → 2) 꽂히는 순간 주변의 플레이어 · 하수인(중간 보스)에게 피해
///  3) 그 뒤로 벽처럼 남아 이동을 막음 (wall: ground 레이어 콜라이더)
///  [2026-12-02] 하수인 위에 떨어지면: 큰 피해(최대 체력 × minionDamageHpRatio 이상) + 하수인 그로기(minionGroggyTime) + 성창은 벽으로 남지 않고
///               꽂힌 뒤 dissolveDelay 초 → dissolveTime 초 동안 디졸브(경계가 또렷하게 · 밝은 청록)로 사라지며 청록 입자(dissolveSparks)가 흩날림
///  4) 체력이 있어 공격으로 부술 수 있음 (hitBody: Enemy 레이어 + Stats + Health, 보스 코어와 같은 방식)
///  [2026-12-02] 벽으로 꽂혀 있는 동안 창 가로 폭만큼에서 청록 빛 입자(floatMotes)가 천천히 떠오름 — 부서지면 멈추고 남은 입자만 사라짐
///  5) 유성에 맞으면 체력을 잃음 — [2026-12-02] 유성 한 패턴(전부)이 다 맞으면 최대 체력의 95% (유성만으로는 안 부서짐)
///  [2026-12-02] 체력이 줄수록 금이 감 (재질 M_FBSpearCrack 의 _Crack = 1 − 현재 체력 / 최대 체력)
///  [2026-12-02 수정] 금 대신 포탈 유리 깨짐(ShatterCrack 금 선 + ShatterShards 유리 조각 왜곡)이 체력 단계(3단계)마다 더 퍼짐.
///                    예전 금(_Crack)은 useOldCrack 을 켜야 나옴
/// 같은 자리에 새 성창이 꽂히면 예전 것은 부서진다. 루트 위치 = 꽂힌 바닥, 그림 · 콜라이더는 위로 height 만큼.
/// [2026-12-02] 떨어질 때 세로 레이저(fallBeamFx, 기둥 뒤)가 굵어졌다 가늘어지며 사라짐, 꽂히면 화면 흔들림 + 바닥 연기(landSmokeFx)
/// [2026-12-02] 그림은 holy_pile 텍스처: 비율을 지켜 높이 visualHeight, 아래 visualSink 만큼 바닥 밑으로 묻힘 (그리는 순서 990 = 타일맵 1000 뒤)
/// </summary>
public class HolySpear : MonoBehaviour
{
    /// <summary>방 안의 성창 목록 (유성이 막히는지 볼 때 씀)</summary>
    public static readonly List<HolySpear> All = new List<HolySpear>();

    [Header("연결")]
    [Tooltip("그림 ([2026-12-02] holy_pile 스프라이트)")]
    public Transform visual;
    public SpriteRenderer body;
    [Tooltip("이동을 막는 벽 (ground 레이어, 꽂힌 뒤 켜짐)")]
    public BoxCollider2D wall;
    [Tooltip("맞는 몸체 (Enemy 레이어 + Stats + Health). 부서지면 사라짐")]
    public Health hitBody;
    public GameObject impactFx;
    public GameObject breakFx;
    [Tooltip("[2026-12-03] 성창이 부서질 때 소리")]
    public BossSfx sfxBreak = new BossSfx();
    [Tooltip("[2026-12-03] 성창이 땅(또는 하수인)에 꽂히는 순간 소리")]
    public BossSfx sfxImpact = new BossSfx();
    [Tooltip("[2026-12-03] 성창이 떨어지는 동안 소리들 (겹쳐 틂). 떨어지는 시간이 짧아(fallTime) 앞 무음은 시작 위치로 건너뜀")]
    public BossSfx[] sfxFall = new BossSfx[0];
    static void PlaySpearSfx(BossSfx f) { if (f != null && f.clip != null) BossSfxVoice.Play(f.clip, f.volume, f.startAt, f.maxTime, 0f, f.pitch > 0.01f ? f.pitch : 1f); }

    [Header("크기")]
    [Tooltip("막는 벽 · 맞는 몸체 높이 (바닥 위)")]
    public float height = 10.3f;   // [2026-12-02] 7 → 10.3 (보이는 창에 맞춤)
    [Tooltip("막는 벽 · 맞는 몸체 너비")]
    public float width = 3f;     // [2026-12-02] 0.7 → 3
    [Tooltip("[2026-12-02] 그림 전체 높이 (월드). 너비는 텍스처 비율대로")]
    public float visualHeight = 13.7f;
    [Tooltip("[2026-12-02] 그림 아래 끝이 바닥 밑으로 묻히는 길이 (타일맵 뒤로 숨음)")]
    public float visualSink = 3.4f;   // [2026-12-02] 2.7 → 3.4 (조금 더 낮게)

    [Header("떨어질 때 세로 레이저")]   // [2026-12-02]
    [Tooltip("[2026-12-02] FX_FBSpearBeam (궁수 화살비 레이저 복사본, 기둥 뒤에 그림). 비우면 없음")]
    public GameObject fallBeamFx;
    [Tooltip("[2026-12-02] 레이저 세로 길이 (바닥에서 위로)")]
    public float beamLength = 18f;
    [Tooltip("[2026-12-02] 처음 굵기 → 가장 굵을 때 (월드)")]
    public float beamWidthStart = 0.35f;
    public float beamWidthPeak = 3.4f;
    [Tooltip("[2026-12-02] 굵어지는 시간 · 그 뒤 가늘어지며 사라지는 시간 (초)")]
    public float beamGrowTime = 0.35f;
    public float beamVanishTime = 0.2f;

    [Header("꽂힐 때")]   // [2026-12-02]
    [Tooltip("[2026-12-02] 바닥 연기 FX_FBSpearSmoke (궁수 화살비 연기 복사본). 비우면 없음")]
    public GameObject landSmokeFx;
    public Vector2 landSmokeOffset = Vector2.zero;
    public float landSmokeLife = 3f;
    [Tooltip("[2026-12-02] 화면 흔들림 세기 · 시간")]
    public float landShake = 0.45f;
    public float landShakeTime = 0.3f;

    [Header("떨어짐")]
    [Tooltip("꽂힐 자리보다 얼마나 위에서 떨어지기 시작하는지")]
    public float fallHeight = 14f;
    public float fallTime = 0.22f;

    [Header("꽂힐 때 피해")]
    [Tooltip("성창 중심에서 이 가로 거리 안이면 맞음")]
    public float impactHalfWidth = 1.6f;   // [2026-12-02] 1 → 1.6 (넓어진 창 폭)
    [Tooltip("플레이어 피해 = 보스 공격력 × 이 값")]
    public float damageMul = 1f;
    [Tooltip("하수인(중간 보스) 피해 = 보스 공격력 × 이 값")]
    public float minionDamageMul = 3f;
    [Tooltip("[2026-12-02] 하수인 피해 최소값 = 하수인 최대 체력 × 이 값 (큰 피해). 보스 공격력 × minionDamageMul 과 큰 쪽")]
    [Range(0f, 1f)] public float minionDamageHpRatio = 0.3f;
    [Tooltip("[2026-12-02] 하수인 위에 떨어지면 하수인 그로기 시간 (초). 성창은 그 자리에서 부서짐")]
    public float minionGroggyTime = 3f;

    [Header("하수인에게 떨어졌을 때 사라짐 (디졸브)")]   // [2026-12-02]
    [Tooltip("[2026-12-02] 꽂힌 채 있다가 디졸브가 시작되기까지 (초)")]
    public float dissolveDelay = 0.15f;
    [Tooltip("[2026-12-02] 디졸브로 사라지는 시간 (초)")]
    public float dissolveTime = 1f;
    [Tooltip("[2026-12-02] 흩날리는 입자 (자식 DissolveSparks). 디졸브가 시작되면 성창에서 떼어 냄")]
    public ParticleSystem dissolveSparks;
    public Color sparkColor = new Color(0.55f, 1f, 0.95f, 1f);
    [Tooltip("[2026-12-02] 디졸브 동안 뿌리는 입자 수")]
    public int sparkCount = 150;
    public Vector2 sparkSize = new Vector2(0.06f, 0.2f);
    public Vector2 sparkLife = new Vector2(0.6f, 1.3f);
    [Tooltip("[2026-12-02] 입자가 위로 떠오르는 속도")]
    public float sparkRise = 1.6f;

    [Header("꽂혀 있는 동안 떠오르는 빛 입자")]   // [2026-12-02]
    [Tooltip("[2026-12-02] 자식 FloatMotes (청록 입자, 위로 천천히 떠오름). 꽂히면 켜지고 부서지면 멈춤. 양 · 속도 · 크기는 파티클에서 조절")]
    public ParticleSystem floatMotes;
    [Tooltip("[2026-12-02] 입자가 나오는 가로 폭 = 창 너비(width) × 이 값. 세로는 바닥 위로 보이는 창 높이")]
    public float motesWidthScale = 0.9f;

    [Header("유리 깨짐 (포탈 금 · 유리 조각 왜곡) [2026-12-02]")]
    [Tooltip("[2026-12-02] 자식 ShatterCrack — 빛나는 금 선 (포탈 crack 복사, 재질 M_FBSpearShatter_Crack)")]
    public SpriteRenderer shatterCrack;   // [2026-12-02]
    [Tooltip("[2026-12-02] 자식 ShatterShards — 금을 경계로 유리 조각마다 화면을 밀어내는 왜곡 (포탈 shards 복사, 재질 M_FBSpearShatter_Shard)")]
    public SpriteRenderer shatterShards;   // [2026-12-02]
    [Tooltip("[2026-12-02] 단계가 되는 체력 비율 (현재 / 최대). 이 값 이하가 되면 그 단계. 순서대로 1 · 2 · 3단계")]
    public float[] shatterHpSteps = { 0.75f, 0.5f, 0.25f };   // [2026-12-02]
    [Tooltip("[2026-12-02] 단계별 금이 퍼진 정도 (_CrackReveal, 0 = 없음 · 1 = 끝까지)")]
    public float[] shatterReveal = { 0.35f, 0.65f, 0.95f };   // [2026-12-02]
    [Tooltip("[2026-12-02] 단계별 유리 조각이 밀리는 세기 (_ShardStrength)")]
    public float[] shatterStrength = { 0.4f, 0.7f, 1f };   // [2026-12-02]
    [Tooltip("[2026-12-02] 다음 단계로 퍼지는 데 걸리는 시간 (초)")]
    public float shatterGrowTime = 0.2f;   // [2026-12-02]
    [Tooltip("[2026-12-02] 단계가 오를 때 한 번 번쩍이는 글리치 세기 (_GlitchStrength)")]
    public float shatterGlitch = 0.1f;   // [2026-12-02]
    [Tooltip("[2026-12-02] 유리 깨짐 크기 = 창 가로 폭(width) × 이 값, 바닥 위로 보이는 창 높이 × 이 값")]
    public Vector2 shatterSize = new Vector2(1.4f, 1f);   // [2026-12-02] 세로 0.9 → 1.0 (바닥까지 덮음)
    [Tooltip("[2026-12-02] 켜면 예전 금(FBSpearCrack 의 _Crack)도 같이 나옴")]
    public bool useOldCrack = false;   // [2026-12-02]

    [Header("부서짐 (금에서 퍼지는 디졸브 + 빛 알갱이) [2026-12-02]")]
    [Tooltip("[2026-12-02] 금에서부터의 거리 텍스처 (T_FBSpearBreak). 비우면 예전처럼 바로 사라짐")]
    public Texture2D breakDistTex;   // [2026-12-02]
    [Tooltip("[2026-12-02] 디졸브가 창 전체에 퍼지는 시간 (초)")]
    public float breakTime = 0.9f;   // [2026-12-02]
    [Tooltip("[2026-12-02] 금에서 가장 먼 곳까지 거리 (유닛, 텍스처를 만들 때 구한 값) — 빛 알갱이가 디졸브 경계를 따라 나오게 쓰임")]
    public float breakMaxDist = 1.04f;   // [2026-12-02]
    [Tooltip("[2026-12-02] 빛 알갱이가 나오는 금 위의 점들 (유리 깨짐 그림 UV, 아래 0 → 위 1). 텍스처를 만들 때 같이 구움")]
    public Vector2[] breakPoints;   // [2026-12-02]
    [Tooltip("[2026-12-02] 부서지는 동안 흩날리는 빛 알갱이 수 (DissolveSparks 로 뿌림)")]
    public int breakSparkCount = 220;   // [2026-12-02]
    [Tooltip("[2026-12-02] 빛 알갱이 색")]
    public Color breakSparkColor = new Color(0.75f, 1f, 0.95f, 1f);   // [2026-12-02]
    [Tooltip("[2026-12-02] 빛 알갱이가 흩어지는 빠르기")]
    public float breakSparkSpeed = 1.4f;   // [2026-12-02]

    [Header("체력")]
    public int maxHp = 120;
    public Color hurtColor = new Color(1f, 0.5f, 0.5f, 1f);

    FinalBossController owner;
    Stats hpStats;
    bool landed, broken;
    float groundY;
    float hurtFlash;
    Color baseColor = Color.white;
    float meteorAcc;      // [2026-12-02] 유성으로 깎을 양 누적 (소수)
    int meteorDone;       // [2026-12-02] 실제로 깎은 양
    MaterialPropertyBlock crackMpb;   // [2026-12-02]
    float lastCrack = -1f;            // [2026-12-02]
    static readonly int CrackId = Shader.PropertyToID("_Crack");   // [2026-12-02]
    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");   // [2026-12-02]
    static readonly int CrackRevealId = Shader.PropertyToID("_CrackReveal");   // [2026-12-02] 포탈 유리 깨짐
    static readonly int ShardStrengthId = Shader.PropertyToID("_ShardStrength");   // [2026-12-02]
    static readonly int GlitchId = Shader.PropertyToID("_GlitchStrength");   // [2026-12-02]
    static readonly int BreakId = Shader.PropertyToID("_Break");   // [2026-12-02] 부서짐 디졸브
    static readonly int BreakTexId = Shader.PropertyToID("_BreakTex");   // [2026-12-02]
    static readonly int BreakRectId = Shader.PropertyToID("_BreakRect");   // [2026-12-02]
    static readonly int CrackIntensityId = Shader.PropertyToID("_CrackIntensity");   // [2026-12-02]
    int shatterStage;          // [2026-12-02] 지금 단계 (0 = 아직 안 깨짐)
    float shatterFrom, shatterTo, shatterT = 1f;   // [2026-12-02] 퍼지는 중인 _CrackReveal (시작 · 목표 · 진행 0~1)
    float shardFrom, shardTo;  // [2026-12-02] 퍼지는 중인 _ShardStrength
    float glitchLeft;          // [2026-12-02] 남은 글리치 번쩍임
    MaterialPropertyBlock shatterMpb;   // [2026-12-02]

    public bool Landed => landed && !broken;

    void Awake()
    {
        if (wall != null) wall.enabled = false;
        if (hitBody != null)
        {
            hpStats = hitBody.GetComponent<Stats>();
            hitBody.gameObject.SetActive(false);
        }
        if (body != null) baseColor = body.color;
        SetShatterActive(false);   // [2026-12-02] 처음엔 안 깨짐
        Layout();
    }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // 그림 · 콜라이더를 바닥 기준 위로 세움
    void Layout()
    {
        if (visual != null)
        {
            Sprite spr = body != null ? body.sprite : null;
            if (spr != null && spr.bounds.size.y > 0.001f)
            {
                // [2026-12-02] 텍스처 비율 그대로 visualHeight 높이, 아래 visualSink 만큼 바닥 밑
                float s = visualHeight / spr.bounds.size.y;
                visual.localScale = new Vector3(s, s, 1f);
                visual.localPosition = new Vector3(-spr.bounds.center.x * s, visualHeight * 0.5f - visualSink - spr.bounds.center.y * s, 0f);
            }
            else
            {
                visual.localPosition = new Vector3(0f, height * 0.5f, 0f);
                visual.localScale = new Vector3(width, height, 1f);
            }
        }
        if (wall != null)
        {
            wall.offset = new Vector2(0f, height * 0.5f);
            wall.size = new Vector2(width, height);
        }
        if (floatMotes != null)   // [2026-12-02] 입자 나오는 상자 = 창 가로 폭 × 바닥 위 창 높이
        {
            bool hasSpr = body != null && body.sprite != null;
            float visH = hasSpr ? Mathf.Max(0.5f, visualHeight - visualSink) : height;
            floatMotes.transform.localPosition = Vector3.zero;
            var sh = floatMotes.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.position = new Vector3(0f, visH * 0.5f, 0f);
            sh.scale = new Vector3(Mathf.Max(0.1f, width * motesWidthScale), visH, 0.01f);
        }
        // [2026-12-02] 유리 깨짐 두 그림을 바닥 위로 보이는 창 몸통에 맞춤 (그림 원래 크기와 상관없이)
        {
            bool hasSpr = body != null && body.sprite != null;
            float visH = hasSpr ? Mathf.Max(0.5f, visualHeight - visualSink) : height;
            FitShatter(shatterCrack, visH);
            FitShatter(shatterShards, visH);
        }
        if (hitBody != null)
        {
            hitBody.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            var bc = hitBody.GetComponent<BoxCollider2D>();
            if (bc != null) bc.size = new Vector2(width + 0.3f, height);
        }
    }

    public void Begin(FinalBossController o)
    {
        owner = o;
        groundY = transform.position.y;
        StartCoroutine(Fall());
    }

    IEnumerator Fall()
    {
        if (sfxFall != null) foreach (var f in sfxFall) PlaySpearSfx(f);   // [2026-12-03] 떨어지는 소리
        Vector3 end = transform.position;
        Vector3 start = end + Vector3.up * fallHeight;
        transform.position = start;
        if (fallBeamFx != null) StartCoroutine(FallBeam(end));   // [2026-12-02] 떨어지는 줄에 세로 레이저
        float t = 0f;
        while (t < fallTime)
        {
            t += FinalBossController.Dt;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, fallTime));
            transform.position = Vector3.Lerp(start, end, k * k);   // 점점 빨라지게
            yield return null;
        }
        transform.position = end;
        Land();
    }

    // [2026-12-02] 세로 레이저: 굵기 beamWidthStart → beamWidthPeak (beamGrowTime) → 0 (beamVanishTime) 후 사라짐
    //   궁수 화살비와 같은 방식: Z -90° 로 돌려 세움, 크기 X = 길이 · Y = 굵기
    IEnumerator FallBeam(Vector3 ground)
    {
        Vector3 c = new Vector3(ground.x, ground.y + beamLength * 0.5f, 0f);
        GameObject g = Instantiate(fallBeamFx, c, Quaternion.Euler(0f, 0f, -90f), transform.parent);
        float total = Mathf.Max(0.01f, beamGrowTime) + Mathf.Max(0.01f, beamVanishTime);
        Destroy(g, total + 1.5f);   // 창이 먼저 사라져도 남지 않게
        float t = 0f;
        while (t < total && g != null)
        {
            t += FinalBossController.Dt;
            float w;
            if (t < beamGrowTime)
            {
                float k = Mathf.Clamp01(t / Mathf.Max(0.01f, beamGrowTime));
                w = Mathf.Lerp(beamWidthStart, beamWidthPeak, 1f - (1f - k) * (1f - k));   // 빠르게 넓어졌다 천천히
            }
            else
            {
                float k = Mathf.Clamp01((t - beamGrowTime) / Mathf.Max(0.01f, beamVanishTime));
                w = Mathf.Lerp(beamWidthPeak, 0f, k * k);   // 천천히 → 빠르게 가늘어짐
            }
            g.transform.localScale = new Vector3(beamLength, Mathf.Max(0.001f, w), 1f);
            yield return null;
        }
        if (g != null) Destroy(g);
    }

    void Land()
    {
        float x = transform.position.x;
        CameraFollow.Shake(landShake, landShakeTime);   // [2026-12-02] 꽂힐 때 화면 흔들림
        if (landSmokeFx != null)   // [2026-12-02] 바닥 연기
        {
            GameObject sm = Instantiate(landSmokeFx, new Vector3(x + landSmokeOffset.x, groundY + landSmokeOffset.y, 0f), landSmokeFx.transform.rotation, transform.parent);
            Destroy(sm, Mathf.Max(0.1f, landSmokeLife));
        }

        // 같은 자리의 예전 성창은 부서짐
        foreach (var other in new List<HolySpear>(All))
            if (other != this && other.Landed && Mathf.Abs(other.transform.position.x - x) < width)
                other.Break();

        if (owner != null)
        {
            // 플레이어
            Vector3 pc = owner.PlayerCenter();
            if (Mathf.Abs(pc.x - x) <= impactHalfWidth && pc.y <= groundY + height + 0.5f)
                owner.HitPlayer(damageMul, 0f, transform.position, 6f, 4f);

            // 하수인 (중간 보스) — [2026-12-02] 맞으면 큰 피해 + 그로기, 성창은 부서짐
            bool hitMinion = false;
            foreach (BossController m in new List<BossController>(owner.Minions()))
            {
                if (m == null) continue;
                Collider2D mc = m.GetComponent<Collider2D>();
                Vector3 mp = mc != null ? mc.bounds.center : m.transform.position;
                float half = impactHalfWidth + (mc != null ? mc.bounds.extents.x : 0.5f);
                if (Mathf.Abs(mp.x - x) > half) continue;
                Health h = m.GetComponent<Health>();
                Stats ms = m.GetComponent<Stats>();
                int dmg = Mathf.Max(1, Mathf.RoundToInt(owner.Atk * minionDamageMul));
                if (ms != null) dmg = Mathf.Max(dmg, Mathf.RoundToInt(ms.maxHp * minionDamageHpRatio));   // [2026-12-02] 큰 피해
                if (h != null && h.CanBeHit())
                    h.TakeDamage(dmg, mp.x >= x ? 1 : -1, 4f, 3f);
                hitMinion = true;
                if (!m.IsDefeated) m.Groggy(minionGroggyTime);   // [2026-12-02] 그로기
            }
            if (hitMinion)   // [2026-12-02] 하수인에게 떨어진 성창은 벽으로 남지 않고 디졸브로 사라짐
            {
                if (impactFx != null) Instantiate(impactFx, transform.position, Quaternion.identity, transform.parent);
                PlaySpearSfx(sfxImpact); PlaySpearSfx(sfxBreak);   // [2026-12-03] 하수인 위에 떨어짐 = 꽂히면서 바로 부서짐
                landed = true;
                broken = true;   // 벽 · 맞는 몸체를 켜지 않고, 다른 성창 · 공격과 상관없게
                StartCoroutine(DissolveAway());
                if (owner != null) owner.TipSpearLanded(true);   // [2026-12-03] 영복 기믹 안내
                return;
            }
        }

        landed = true;
        if (hitBody != null)
        {
            hitBody.gameObject.SetActive(true);
            if (hpStats != null) { hpStats.maxHp = maxHp; hpStats.currentHp = maxHp; }
        }
        if (wall != null) wall.enabled = true;
        if (floatMotes != null) floatMotes.Play();   // [2026-12-02] 꽂혀 있는 동안 빛 입자 떠오름
        PushPlayerOut();
        if (owner != null) owner.TipSpearLanded(false);   // [2026-12-03] 영복 기믹 안내
        if (impactFx != null) Instantiate(impactFx, transform.position, Quaternion.identity, transform.parent);
        PlaySpearSfx(sfxImpact);   // [2026-12-03]
    }

    // 꽂힌 벽 안에 플레이어가 끼어 있으면 가까운 옆으로 빼냄
    void PushPlayerOut()
    {
        if (owner == null || owner.PlayerTransform == null || wall == null) return;
        Transform p = owner.PlayerTransform;
        Collider2D pc = p.GetComponent<Collider2D>();
        if (pc == null || !pc.bounds.Intersects(wall.bounds)) return;
        float x = transform.position.x;
        float side = pc.bounds.center.x >= x ? 1f : -1f;
        float shift = (x + side * (width * 0.5f + pc.bounds.extents.x + 0.05f)) - pc.bounds.center.x;
        Vector3 np = p.position + new Vector3(shift, 0f, 0f);
        p.position = np;
        Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
        if (rb != null) rb.position = np;
    }

    void Update()
    {
        if (!landed || broken) return;
        if (hitBody == null) { Break(); return; }   // 공격으로 체력 0 → Health 가 몸체를 지움

        if (body != null)
        {
            hurtFlash = Mathf.Max(0f, hurtFlash - Time.deltaTime * 4f);
            body.color = Color.Lerp(baseColor, hurtColor, hurtFlash);
            if (useOldCrack) UpdateCrack();   // [2026-12-02] 예전 금은 켰을 때만
        }
        UpdateShatter();   // [2026-12-02] 포탈 유리 깨짐 3단계
    }

    // [2026-12-02] 그림(r)을 창 몸통 크기(가로 width × shatterSize.x, 세로 visH × shatterSize.y)에 맞추고 가운데에 둠
    void FitShatter(SpriteRenderer r, float visH)
    {
        if (r == null || r.sprite == null) return;
        Vector2 size = r.sprite.bounds.size;
        if (size.x < 0.001f || size.y < 0.001f) return;
        Vector2 want = new Vector2(width * shatterSize.x, visH * shatterSize.y);
        r.transform.localPosition = new Vector3(-r.sprite.bounds.center.x * want.x / size.x, visH * 0.5f - r.sprite.bounds.center.y * want.y / size.y, 0f);
        r.transform.localRotation = Quaternion.identity;
        r.transform.localScale = new Vector3(want.x / size.x, want.y / size.y, 1f);
    }

    void SetShatterActive(bool on)
    {
        if (shatterCrack != null) shatterCrack.gameObject.SetActive(on);
        if (shatterShards != null) shatterShards.gameObject.SetActive(on);   // 꺼져 있으면 화면 복사(왜곡 비용)도 없음
    }

    // [2026-12-02] 체력 비율로 단계를 정해, 단계가 오르면 금 · 유리 밀림을 shatterGrowTime 동안 다음 값으로 키움 + 글리치 한 번
    void UpdateShatter()
    {
        if (shatterCrack == null && shatterShards == null) return;
        if (hpStats == null || hpStats.maxHp <= 0 || shatterHpSteps == null) return;
        float ratio = (float)hpStats.currentHp / hpStats.maxHp;
        int stage = 0;
        for (int i = 0; i < shatterHpSteps.Length; i++) if (ratio <= shatterHpSteps[i]) stage = i + 1;
        if (stage > shatterStage)
        {
            if (shatterStage == 0) SetShatterActive(true);
            shatterFrom = CurReveal(); shardFrom = CurShard();
            shatterStage = stage;
            shatterTo = Pick(shatterReveal, stage, 1f);
            shardTo = Pick(shatterStrength, stage, 1f);
            shatterT = 0f;
            glitchLeft = 1f;
        }
        if (shatterStage == 0) return;

        float dt = FinalBossController.Dt;
        if (shatterT < 1f) shatterT = Mathf.Min(1f, shatterT + dt / Mathf.Max(0.01f, shatterGrowTime));
        glitchLeft = Mathf.Max(0f, glitchLeft - dt / 0.25f);

        if (shatterMpb == null) shatterMpb = new MaterialPropertyBlock();
        float reveal = CurReveal(), shard = CurShard(), glitch = shatterGlitch * glitchLeft;
        if (shatterCrack != null)
        {
            shatterCrack.GetPropertyBlock(shatterMpb);
            shatterMpb.SetFloat(CrackRevealId, reveal);
            shatterMpb.SetFloat(GlitchId, glitch);
            shatterCrack.SetPropertyBlock(shatterMpb);
        }
        if (shatterShards != null)
        {
            shatterShards.GetPropertyBlock(shatterMpb);
            shatterMpb.SetFloat(CrackRevealId, reveal);
            shatterMpb.SetFloat(ShardStrengthId, shard);
            shatterMpb.SetFloat(GlitchId, glitch);
            shatterShards.SetPropertyBlock(shatterMpb);
        }
    }

    float Ease => 1f - (1f - shatterT) * (1f - shatterT);   // [2026-12-02] 처음엔 빨리, 끝에선 천천히
    float CurReveal() => shatterStage == 0 ? 0f : Mathf.Lerp(shatterFrom, shatterTo, Ease);
    float CurShard() => shatterStage == 0 ? 0f : Mathf.Lerp(shardFrom, shardTo, Ease);
    static float Pick(float[] a, int stage, float fallback) => a != null && a.Length >= stage && stage > 0 ? a[stage - 1] : fallback;

    // [2026-12-02] 금 정도 = 1 − 현재 체력 / 최대 체력 (공격 · 유성 모두) → 셰이더 _Crack
    void UpdateCrack()
    {
        if (hpStats == null || hpStats.maxHp <= 0) return;
        float k = Mathf.Clamp01(1f - (float)hpStats.currentHp / hpStats.maxHp);
        if (Mathf.Abs(k - lastCrack) < 0.001f) return;
        lastCrack = k;
        if (crackMpb == null) crackMpb = new MaterialPropertyBlock();
        body.GetPropertyBlock(crackMpb);
        crackMpb.SetFloat(CrackId, k);
        body.SetPropertyBlock(crackMpb);
    }

    // [2026-12-02] 꽂힌 채 잠깐 → 디졸브 (경계 또렷 · 밝은 청록) + 청록 입자 흩날림 → 삭제
    IEnumerator DissolveAway()
    {
        float w = 0f;
        while (w < dissolveDelay) { w += FinalBossController.Dt; yield return null; }

        ParticleSystem ps = dissolveSparks;
        if (ps != null)
        {
            ps.transform.SetParent(transform.parent, true);   // 창이 사라져도 입자는 끝까지
            if (!ps.isPlaying) ps.Play();
        }
        float x = transform.position.x;
        float top = groundY + visualHeight - visualSink;   // 바닥 위로 보이는 창 끝
        float h = Mathf.Max(0.5f, top - groundY);
        float halfW = width * 0.45f;
        if (crackMpb == null) crackMpb = new MaterialPropertyBlock();

        float t = 0f, emitAcc = 0f;
        float total = Mathf.Max(0.05f, dissolveTime);
        while (t < total)
        {
            float dt = FinalBossController.Dt;
            t += dt;
            float k = Mathf.Clamp01(t / total);
            if (body != null)
            {
                body.GetPropertyBlock(crackMpb);
                crackMpb.SetFloat(DissolveId, k);
                body.SetPropertyBlock(crackMpb);
            }
            // 입자: 사라지는 경계(위에서 아래로 내려옴) 근처에서
            if (ps != null && dt > 0f)
            {
                emitAcc += sparkCount * dt / total;
                int n = Mathf.FloorToInt(emitAcc);
                emitAcc -= n;
                float frontY = top - k * h;
                for (int i = 0; i < n; i++)
                {
                    var ep = new ParticleSystem.EmitParams();
                    ep.position = new Vector3(x + Random.Range(-halfW, halfW), Mathf.Clamp(frontY + Random.Range(-1.2f, 1.2f), groundY, top), 0f);
                    ep.velocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 1.2f) * sparkRise, 0f);
                    ep.startColor = sparkColor;
                    ep.startSize = Random.Range(sparkSize.x, sparkSize.y);
                    ep.startLifetime = Random.Range(sparkLife.x, sparkLife.y);
                    ep.applyShapeToPosition = false;
                    ps.Emit(ep, 1);
                }
            }
            yield return null;
        }
        if (ps != null)
        {
            var main = ps.main;
            main.loop = false;
            Destroy(ps.gameObject, sparkLife.y + 0.5f);
        }
        Destroy(gameObject);
    }

    /// <summary>유성에 맞음 — 최대 체력 × ratio 만큼 깎음. [2026-12-02] 유성으로 깎은 합은 최대 체력 × cap 을 넘지 않음 (소수는 쌓아 두고 정수로 깎음)</summary>
    public void TakeMeteorHit(float ratio, float cap = 0.95f)
    {
        if (!Landed || hpStats == null) return;
        hurtFlash = 1f;
        meteorAcc = Mathf.Min(maxHp * Mathf.Clamp01(cap), meteorAcc + maxHp * Mathf.Max(0f, ratio));
        int dmg = Mathf.FloorToInt(meteorAcc + 0.001f) - meteorDone;
        if (dmg <= 0) return;
        meteorDone += dmg;
        hpStats.TakeDamage(dmg);
        if (hpStats.currentHp <= 0) Break();
    }

    /// <summary>점(반지름 r)이 꽂힌 성창에 닿는지</summary>
    public bool Contains(Vector3 p, float r)
    {
        if (!Landed || wall == null) return false;
        Bounds b = wall.bounds;
        b.Expand(new Vector3(r * 2f, r * 2f, 0f));
        p.z = b.center.z;
        return b.Contains(p);
    }

    public void Break()
    {
        if (broken) return;
        broken = true;
        StopMotes();   // [2026-12-02]
        if (sfxBreak != null && sfxBreak.clip != null) BossSfxVoice.Play(sfxBreak.clip, sfxBreak.volume, sfxBreak.startAt, sfxBreak.maxTime, 0f, sfxBreak.pitch > 0.01f ? sfxBreak.pitch : 1f);   // [2026-12-03]
        if (breakFx != null) Instantiate(breakFx, transform.position + Vector3.up * height * 0.5f, Quaternion.identity, transform.parent);
        // [2026-12-02] 바로 지우지 않고 금에서 디졸브 → 다 사라지면 지움. 벽 · 맞는 몸체는 지금 바로 꺼서 길을 엶
        if (wall != null) wall.enabled = false;
        if (hitBody != null) hitBody.gameObject.SetActive(false);
        if (body == null || breakDistTex == null || !gameObject.activeInHierarchy) { Destroy(gameObject); return; }
        StartCoroutine(BreakAway());
    }

    // [2026-12-02] 부서짐: 금 선에서부터 디졸브가 퍼지며 사라짐 (셰이더 _Break) + 디졸브 경계를 따라 빛 알갱이 흩날림
    IEnumerator BreakAway()
    {
        if (crackMpb == null) crackMpb = new MaterialPropertyBlock();
        if (shatterMpb == null) shatterMpb = new MaterialPropertyBlock();
        body.color = baseColor;   // 맞았을 때 붉은 기 없앰
        body.GetPropertyBlock(crackMpb);
        crackMpb.SetTexture(BreakTexId, breakDistTex);
        crackMpb.SetVector(BreakRectId, BreakRect());
        crackMpb.SetFloat(BreakId, 0f);
        body.SetPropertyBlock(crackMpb);

        // 금 그림이 아직 덜 퍼졌으면(다른 성창에 밀려 부서진 경우 등) 켜서 다 보여 줌
        if (shatterStage == 0) SetShatterActive(true);
        float reveal0 = CurReveal(), shard0 = CurShard();

        ParticleSystem ps = dissolveSparks;
        if (ps != null)
        {
            ps.transform.SetParent(transform.parent, true);   // 창이 사라져도 입자는 끝까지
            if (!ps.isPlaying) ps.Play();
        }
        float emitAcc = 0f, t = 0f, total = Mathf.Max(0.05f, breakTime);
        while (t < total)
        {
            float dt = FinalBossController.Dt;
            t += dt;
            float k = Mathf.Clamp01(t / total);

            body.GetPropertyBlock(crackMpb);
            crackMpb.SetFloat(BreakId, k);
            body.SetPropertyBlock(crackMpb);

            // 금 선 · 유리 밀림: 처음 0.1초 안에 끝까지 퍼졌다가 디졸브와 함께 옅어짐
            float rv = Mathf.Lerp(reveal0, 1f, Mathf.Clamp01(t / 0.1f));
            if (shatterCrack != null)
            {
                shatterCrack.GetPropertyBlock(shatterMpb);
                shatterMpb.SetFloat(CrackRevealId, rv);
                shatterMpb.SetFloat(CrackIntensityId, Mathf.Clamp01(1f - k * 1.4f));
                shatterMpb.SetFloat(GlitchId, 0f);
                shatterCrack.SetPropertyBlock(shatterMpb);
            }
            if (shatterShards != null)
            {
                shatterShards.GetPropertyBlock(shatterMpb);
                shatterMpb.SetFloat(CrackRevealId, rv);
                shatterMpb.SetFloat(ShardStrengthId, Mathf.Max(shard0, 0.6f) * (1f - k));
                shatterMpb.SetFloat(GlitchId, 0f);
                shatterShards.SetPropertyBlock(shatterMpb);
            }

            // 빛 알갱이: 금 위의 점에서 지금 디졸브 경계까지 떨어진 곳에서 나와 흩날림
            if (ps != null && dt > 0f && breakPoints != null && breakPoints.Length > 0)
            {
                emitAcc += breakSparkCount * dt / total;
                int n = Mathf.FloorToInt(emitAcc);
                emitAcc -= n;
                float front = k * breakMaxDist;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = ShatterLocalToWorld(breakPoints[Random.Range(0, breakPoints.Length)]);
                    Vector2 dir = Random.insideUnitCircle.normalized;
                    p += (Vector3)(dir * front * Random.Range(0.6f, 1f));
                    p.x = Mathf.Clamp(p.x, transform.position.x - width * 0.5f, transform.position.x + width * 0.5f);
                    var ep = new ParticleSystem.EmitParams();
                    ep.position = p;
                    ep.velocity = new Vector3(dir.x, dir.y * 0.5f + 0.6f, 0f) * breakSparkSpeed * Random.Range(0.5f, 1.2f);
                    ep.startColor = breakSparkColor;
                    ep.startSize = Random.Range(sparkSize.x, sparkSize.y) * 0.8f;
                    ep.startLifetime = Random.Range(sparkLife.x, sparkLife.y);
                    ep.applyShapeToPosition = false;
                    ps.Emit(ep, 1);
                }
            }
            yield return null;
        }
        if (ps != null)
        {
            var main = ps.main;
            main.loop = false;
            Destroy(ps.gameObject, sparkLife.y + 0.5f);
        }
        Destroy(gameObject);
    }

    // [2026-12-02] 창 스프라이트 UV → 유리 깨짐 그림(=거리 텍스처) UV 로 바꾸는 값 (x 배율, x 더함, y 배율, y 더함)
    Vector4 BreakRect()
    {
        if (body == null || body.sprite == null || shatterCrack == null || shatterCrack.sprite == null) return new Vector4(1f, 0f, 1f, 0f);
        Bounds vb = body.sprite.bounds, rb = shatterCrack.sprite.bounds;
        Vector3 vp = body.transform.localPosition, vs = body.transform.localScale;
        Vector3 rp = shatterCrack.transform.localPosition, rs = shatterCrack.transform.localScale;
        float rw = rb.size.x * rs.x, rh = rb.size.y * rs.y;
        float ax = vb.size.x * vs.x / rw, ay = vb.size.y * vs.y / rh;
        float bx = (vp.x + vb.min.x * vs.x - rp.x - rb.min.x * rs.x) / rw;
        float by = (vp.y + vb.min.y * vs.y - rp.y - rb.min.y * rs.y) / rh;
        return new Vector4(ax, bx, ay, by);
    }

    // [2026-12-02] 유리 깨짐 그림 UV(아래 0 → 위 1) → 월드 위치
    Vector3 ShatterLocalToWorld(Vector2 uv)
    {
        if (shatterCrack == null || shatterCrack.sprite == null) return transform.position;
        Bounds rb = shatterCrack.sprite.bounds;
        Vector3 local = new Vector3(rb.min.x + uv.x * rb.size.x, rb.min.y + uv.y * rb.size.y, 0f);
        return shatterCrack.transform.TransformPoint(local);
    }

    // [2026-12-02] 떠오르는 입자: 새로 나오는 것만 멈추고, 이미 나온 입자는 창이 사라져도 끝까지 떠올랐다 사라짐
    void StopMotes()
    {
        if (floatMotes == null) return;
        floatMotes.transform.SetParent(transform.parent, true);
        floatMotes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(floatMotes.gameObject, floatMotes.main.startLifetime.constantMax + 0.5f);
        floatMotes = null;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.95f, 0.5f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * height * 0.5f, new Vector3(width, height, 0f));
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.position + Vector3.up * height * 0.5f, new Vector3(impactHalfWidth * 2f, height, 0f));
    }
}
