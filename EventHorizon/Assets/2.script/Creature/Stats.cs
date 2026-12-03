using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.Serialization;

public class Stats : MonoBehaviour
{
    [Header("기본 스탯")]
    public int maxHp = 100;
    public int currentHp;

    public float Atk = 10f;  // 공격력 / 퍼즈 오브젝트 투척거리
    public float Def = 5f;   // 방어력
    public float spd = 5f;   // 이동속도

    [System.NonSerialized] public float itemSpdBonus;   // 아이템 효과로 현재 누적된 spd 증가분 합계 (StatModifier/FadeEffect가 갱신). 수동으로 spd를 바꿔도 영향받지 않음

    // 장판(기름/물 등) 등 외부 요인이 이동속도에 곱하는 배율들 — 발생원(예: 장판 인스턴스) 별로 등록/해제.
    // 여러 장판에 동시에 걸쳐 있으면 가장 강한(가장 작은) 배율이 적용된다.
    readonly Dictionary<object, float> speedModifiers = new Dictionary<object, float>();

    /// <summary>source(보통 장판 컴포넌트 자신)를 키로 이동속도 배율을 등록/갱신한다.</summary>
    public void AddSpeedModifier(object source, float multiplier)
    {
        if (source == null) return;
        speedModifiers[source] = multiplier;
    }

    /// <summary>source가 등록한 이동속도 배율을 해제한다 (장판을 벗어나거나 장판이 사라질 때).</summary>
    public void RemoveSpeedModifier(object source)
    {
        if (source == null) return;
        speedModifiers.Remove(source);
    }

    /// <summary>현재 적용 중인 모든 이동속도 배율 중 가장 강한(가장 작은) 값. 아무것도 없으면 1(정상 속도).</summary>
    public float GetSpeedMultiplier()
    {
        // [2026-11-29] 느려짐(1 미만)은 가장 센 것 하나, 빨라짐(1 초과)도 가장 센 것 하나를 곱함
        //  (예전: 가장 작은 값만 써서 1 넘는 배율 — '다음 표적' 이동속도 + 20% 등 — 이 전혀 적용되지 않았음)
        float slow = 1f, fast = 1f;
        foreach (float v in speedModifiers.Values)
        {
            if (v < slow) slow = v;
            if (v > fast) fast = v;
        }
        return slow * fast;
    }

    /// <summary>Collider2D로부터 Stats를 찾는다 — 콜라이더가 자식 오브젝트에 있는 경우까지 대비해 부모도 확인.</summary>
    public static Stats Resolve(Collider2D col)
    {
        Stats s = col.GetComponent<Stats>();
        if (s == null) s = col.GetComponentInParent<Stats>();
        return s;
    }

    [Tooltip("아이템으로 늘어난 spd 증가분(itemSpdBonus)에 실제로 얼마나 반영할지 (1 = 100% 반영, 0.5 = 절반만). 기본 spd는 항상 100% 반영됨. UI 표시와 이동속도 계산 모두 GetEffectiveSpd()를 통해 이 비율이 적용됨.")]
    [Range(0f, 1f)]
    public float itemSpeedBonusRatio = 0.5f;
    // [2026-11-16 수정] 집중력 → 퍼즈 지속시간으로 이름 변경. 숫자 그대로 초 단위 (5 = 5초). 상한은 PauseManager.maxPauseTime
    [FormerlySerializedAs("Focus")]
    public float PauseDuration = 5f;   // 퍼즈 지속시간 (초)

    [Header("치명타")]
    [Range(0f, 1f)]
    public float critChance = 0.1f;  // 치명타 확률 (0.1 = 10%)
    public float critMultiplier = 2f;    // 치명타 배율

    // [2026-11-16 추가] 아이템으로 치명타 확률이 계속 쌓여도 이 값을 넘지 않는다 (0.6 = 60%)
    [Range(0f, 1f)] public float maxCritChance = 0.6f;
    /// <summary>상한을 적용한 실제 치명타 확률. 피해 계산에서는 critChance 대신 이것을 쓴다.</summary>
    public float EffectiveCritChance => Mathf.Min(critChance, maxCritChance);

    [Header("속성 (참격 → 관통 → 타격 → 참격 순으로 앞쪽이 유리)")]
    public NowAdvantage advantage;

    // [2026-12-02] 스탯 카드 추가 옵션 (카드를 고를 때마다 누적, 판이 새로 시작되면 플레이어와 함께 초기화). 적은 모두 0
    [System.NonSerialized] public float[] weaponDamageBonus = new float[4];   // Weapontype 순서(없음 · 검 · 해머 · 건틀릿) — 그 무기로 공격할 때 피해 +%
    [System.NonSerialized] public int advantageWinFlat;    // 유리한 상성으로 공격할 때 피해 +n
    [System.NonSerialized] public int advantageLoseFlat;   // 불리한 상성으로 공격할 때 피해 +n
    [System.NonSerialized] PlayerController cardPc; [System.NonSerialized] bool cardPcChecked;

    /// <summary>지금 들고 있는 무기의 카드 옵션 피해 보너스 (플레이어가 아니면 0)</summary>
    public float CurrentWeaponDamageBonus()
    {
        if (!cardPcChecked) { cardPc = GetComponent<PlayerController>(); cardPcChecked = true; }
        if (cardPc == null || cardPc.EquippedWeapon == null || weaponDamageBonus == null) return 0f;
        int i = (int)cardPc.EquippedWeapon.weapontype;
        return i >= 0 && i < weaponDamageBonus.Length ? weaponDamageBonus[i] : 0f;
    }

    [Header("힐 이펙트 (선택 — 캐릭터를 따라다님)")]
    public GameObject healEffectPrefab;
    [Tooltip("[2026-11-25] 즉시 회복(회복 구 · 회복 오브젝트 등)할 때 소리")]
    public AudioClip healSfx;
    [Range(0f, 1f)] public float healSfxVolume = 0.6f;
    static float lastHealSfxTime = -10f;

    public event Action<int, int> OnHpChanged;

    // [2026-11-18 추가] 캐릭터가 처음 가진 능력치 — 인벤토리 능력치 판에서 '(+아이템·무기로 오른 값)' 계산용 (StatusPanelUI)
    public int BaseMaxHp { get; private set; }
    public float BaseAtk { get; private set; }
    public float BaseDef { get; private set; }
    public float BaseSpd { get; private set; }
    public float BasePauseDuration { get; private set; }
    public float BaseCritChance { get; private set; }
    public float BaseCritMultiplier { get; private set; }

    void Awake()
    {
        currentHp = maxHp;

        // [2026-11-18 추가] 처음 값 기억 (무기 장착은 PlayerController.Start 에서 하므로 무기 보너스는 '오른 값'으로 잡힘)
        BaseMaxHp = maxHp;
        BaseAtk = Atk;
        BaseDef = Def;
        BaseSpd = spd;
        BasePauseDuration = PauseDuration;
        BaseCritChance = Mathf.Min(critChance, maxCritChance);
        BaseCritMultiplier = critMultiplier;
    }

    void Start()
    {
        NotifyHp();
    }

    public void TakeDamage(int damage)
    {
        currentHp = Mathf.Max(0, currentHp - damage);
        NotifyHp();
    }

    public void Heal(int amount)
    {
        currentHp = Mathf.Min(maxHp, currentHp + amount);
        NotifyHp();
    }

    /// <summary>
    /// 회복 + 힐 이펙트 출력.
    /// 힐 오브젝트, 보조 힐 아이템 등 "즉시 먹는 회복"에만 사용.
    /// 자동 회복(HpRegen)이나 스탯 보너스에는 사용하지 말 것.
    /// </summary>
    public void HealWithEffect(int amount)
    {
        Heal(amount);
        // [2026-11-25] 회복 소리 (짧은 시간에 여러 번 회복해도 한 번만)
        if (healSfx != null && Time.unscaledTime - lastHealSfxTime > 0.3f)
        {
            lastHealSfxTime = Time.unscaledTime;
            SkillSfx.Play(healSfx, healSfxVolume);
        }

        // 힐 이펙트 (캐릭터 자식으로 붙여서 따라다니게)
        if (healEffectPrefab != null)
        {
            GameObject fx = Instantiate(healEffectPrefab, transform.position, Quaternion.identity);
            fx.transform.SetParent(transform);
        }
    }

    /// <summary>
    /// 최대 체력 증가 (currentHp 도 함께 증가)
    /// </summary>
    public void IncreaseMaxHp(int amount)
    {
        maxHp = Mathf.Max(1, maxHp + amount);
        currentHp = Mathf.Clamp(currentHp + amount, 0, maxHp);
        NotifyHp();
    }

    /// <summary>
    /// 최대 체력 감소 (currentHp 가 maxHp 초과 시 맞춤)
    /// </summary>
    public void DecreaseMaxHp(int amount)
    {
        maxHp = Mathf.Max(1, maxHp - amount);
        currentHp = Mathf.Min(currentHp, maxHp);
        NotifyHp();
    }

    void NotifyHp()
    {
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    /// <summary>
    /// 공통 피해 계산식 (기획서 기준)
    /// 유효방어 = 방어력, 기본피해 = 원본데미지 - 유효방어 (최소 1)
    /// [2026-11-16 수정] 집중력이 퍼즈 지속시간으로 바뀌면서 '공격자 집중력/100' 만큼 방어를 깎던 부분 삭제
    /// requireBothStats = true 이면 attacker/target 중 하나라도 없을 때 방어 계산을 건너뛰고 원본데미지를 그대로 반환(최소 1)
    /// requireBothStats = false(기본) 이면 없는 쪽은 0으로 취급하고 계산 진행
    /// </summary>
    public static int CalculateEffectiveDamage(float rawDamage, Stats attacker, Stats target, bool requireBothStats = false)
    {
        if (requireBothStats && (attacker == null || target == null))
            return Mathf.Max(1, Mathf.RoundToInt(rawDamage));

        float targetDef = target != null ? target.Def : 0f;
        float effectiveDef = Mathf.Max(0f, targetDef);
        return Mathf.Max(1, Mathf.RoundToInt(rawDamage - effectiveDef));
    }

    /// <summary>
    /// 실제로 이동에 반영/표시되어야 하는 spd. 기본 spd는 100% 그대로, 아이템으로 늘어난 증가분(itemSpdBonus)만 itemSpeedBonusRatio 비율로 감쇠해서 반환.
    /// 이동속도 계산과 UI 표시 모두 반드시 이 값을 써야 함 (spd 원본을 직접 쓰면 UI/실제 이동속도가 서로 달라짐).
    /// </summary>
    public float GetEffectiveSpd()
    {
        // [2026-11-29] 장비 · 스탯 카드 속도는 표기대로 100% 적용 (itemSpeedBonusRatio 는 더 이상 쓰지 않음 — 예전: 씬 값 0.3 이라 표기의 30%만 들어갔음)
        return spd * GetSpeedMultiplier();
    }

    /// <summary>
    /// [2026-11-16 수정] 속성 배율. 공격자 속성이 유리하면 1.5배, 불리하면 0.5배, 같은 속성·없음이면 1배 (기획서).
    /// 유리 순서: 참격(Slash) → 관통(Pierce) → 타격(Blunt) → 참격(Slash)
    /// </summary>
    public const float AdvantageWin = 1.5f;    // 유리
    public const float AdvantageLose = 0.5f;   // 불리

    /// <summary>[2026-12-03] 이 대상이 '약점 속성'(공격자가 유리)으로 맞을 때 받는 피해에 한 번 더 곱하는 값. 1 = 그대로.
    /// 최종 보스방의 하수인(중간 보스)이 0.9 로 받음 (FinalBossController.minionWeakDamageMul)</summary>
    [System.NonSerialized] public float advantageWinTakenMul = 1f;
    /// <summary>[2026-12-03] 이 공격자가 '유리한 속성'으로 때릴 때 주는 피해에 한 번 더 곱하는 값. 1 = 그대로(×1.5).
    /// 최종 보스방 하수인이 플레이어를 때릴 때 ×1.5 대신 ×1.25 가 되게 넣음 (FinalBossController.minionAdvantageMul)</summary>
    [System.NonSerialized] public float advantageWinDealtMul = 1f;
    /// <summary>[2026-12-03] 이 공격자가 주는 피해 전체에 곱하는 값 (속성과 무관). 1 = 그대로. 최종 보스방 하수인 0.95 (FinalBossController.minionDamageMul)</summary>
    [System.NonSerialized] public float damageDealtMul = 1f;

    public static float GetAdvantageMultiplier(NowAdvantage attackerType, NowAdvantage defenderType)
    {
        if (attackerType == NowAdvantage.None || defenderType == NowAdvantage.None || attackerType == defenderType)
            return 1f;

        bool attackerWins = (attackerType == NowAdvantage.Slash && defenderType == NowAdvantage.Pierce)
                          || (attackerType == NowAdvantage.Pierce && defenderType == NowAdvantage.Blunt)
                          || (attackerType == NowAdvantage.Blunt && defenderType == NowAdvantage.Slash);

        return attackerWins ? AdvantageWin : AdvantageLose;
    }

    // [2026-09-29 추가] Hitbox.cs(근접)와 ProjectileBase.cs(투사체)가 "상성 배율 곱해서 최종
    // 데미지 계산 + 콘솔 로그 출력"을 토씨 하나 안 틀리고 거의 그대로 중복 구현하고 있었다.
    // 두 곳 다 이 메서드 하나로 대체. logTag는 로그 앞에 붙는 "[Hitbox]"/"[Projectile]" 같은 이름표.
    public static int ApplyAdvantageMultiplierWithLog(int baseDamage, Stats attackerStats, Stats targetStats, string logTag, string targetName)
    {
        float attributeMultiplier = GetAdvantageMultiplier(
            attackerStats != null ? attackerStats.advantage : NowAdvantage.None,
            targetStats != null ? targetStats.advantage : NowAdvantage.None);
        // [2026-12-02] 스탯 카드 옵션: 무기 피해 +% → 유리 / 불리 상성 피해 +n
        float weaponBonus = attackerStats != null ? attackerStats.CurrentWeaponDamageBonus() : 0f;
        float takenMul = attributeMultiplier > 1f && targetStats != null ? targetStats.advantageWinTakenMul : 1f;   // [2026-12-03]
        if (attributeMultiplier > 1f && attackerStats != null) takenMul *= attackerStats.advantageWinDealtMul;   // [2026-12-03]
        if (attackerStats != null) takenMul *= attackerStats.damageDealtMul;   // [2026-12-03]
        int finalDamage = Mathf.RoundToInt(baseDamage * attributeMultiplier * (1f + weaponBonus) * takenMul);
        if (attackerStats != null)
        {
            if (attributeMultiplier > 1f) finalDamage += attackerStats.advantageWinFlat;
            else if (attributeMultiplier < 1f) finalDamage += attackerStats.advantageLoseFlat;
        }

#if UNITY_EDITOR   // [2026-11-10] 타격마다 남는 기록 — 빌드에서는 빼서 전투 중 끊김 방지 (에디터에서만 확인용)
        Debug.Log($"[{logTag}] {(attackerStats != null ? attackerStats.name : "Unknown")}" +
            $"({(attackerStats != null ? attackerStats.advantage : NowAdvantage.None)}) → " +
            $"{targetName}({(targetStats != null ? targetStats.advantage : NowAdvantage.None)}) | " +
            $"속성배율 x{attributeMultiplier} | 최종 데미지 {finalDamage}");
#endif

        return finalDamage;
    }
}