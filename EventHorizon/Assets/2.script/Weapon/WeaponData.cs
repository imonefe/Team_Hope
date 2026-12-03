using UnityEngine;

/// <summary>
/// [2026-12-03] 플레이어 기본 공격 이펙트 색 — 과열 · 균열 시너지에 따라 고름.
///   Neutral = 시너지 없음(회색) / Overheat = 과열(주홍) / Fracture = 균열(보라)
///   지금 어느 색인지는 CombatEvents.AttackFx (AugmentRuntime 이 인벤토리가 바뀔 때 정함)
/// </summary>
public enum AttackFxTheme { Neutral, Overheat, Fracture }

[System.Serializable]
public class EffectPiece
{
    [Header("이펙트 프리펩 (플레이어: 시너지 없을 때 = 회색)")]
    public GameObject prefab;

    // [2026-12-03] 플레이어 기본 공격 전용 — 시너지 색 프리팹. 비워 두면 위 기본 프리펩이 나옴 (중간 보스 등은 비워 둠)
    [Header("과열 시너지일 때 (주홍) — 비우면 기본")]
    public GameObject overheatPrefab;
    [Header("균열 시너지일 때 (보라) — 비우면 기본")]
    public GameObject fracturePrefab;

    /// <summary>[2026-12-03] 지금 색에 맞는 프리팹 (그 색 칸이 비었으면 기본 프리펩)</summary>
    public GameObject PrefabFor(AttackFxTheme theme)
    {
        if (theme == AttackFxTheme.Overheat && overheatPrefab != null) return overheatPrefab;
        if (theme == AttackFxTheme.Fracture && fracturePrefab != null) return fracturePrefab;
        return prefab;
    }

    [Header("위치 오프셋 (플레이어 기준, 좌우 자동 반전)")]
    public Vector3 posOffset = Vector3.zero;

    [Header("회전 (Z축, 도 단위)")]
    public float rotationZ = 0f;

    [Header("좌우 반전 (기본으로 뒤집기)")]
    public bool flipX = false;

    // [2026-11-01 추가] 메쉬(MeshRenderer) 검흔처럼 텍스처 뒤집기로는 안 뒤집히는 이펙트용.
    // 켜면 반전할 때 이펙트 전체를 X 스케일 -1 로 거울처럼 뒤집음 (파티클은 Scaling Mode = Hierarchy 필요).
    // 끄면 기존 방식(파티클 텍스처 flip) 그대로 → 기존 이펙트에는 영향 없음.
    [Header("스케일로 반전 (메쉬 이펙트용)")]
    public bool mirrorByScale = false;

    [Header("삭제 시간 (0=자동)")]
    public float lifetime = 0f;
}

/// <summary>
/// 효과음 목록. 1개만 넣으면 그 소리가, 여러 개 넣으면 그중 하나가 랜덤으로 재생된다.
/// 후보가 2개 이상이면 방금 나온 소리는 바로 다시 나오지 않는다.
/// </summary>
[System.Serializable]
public class RandomSfx
{
    [Tooltip("재생할 소리들. 여러 개 넣으면 그중 하나가 랜덤 재생")]
    public AudioClip[] clips;

    [System.NonSerialized] int lastIndex = -1;

    /// <summary>목록 중 하나를 랜덤으로 돌려준다. 비어 있으면 null.</summary>
    public AudioClip Pick()
    {
        if (clips == null || clips.Length == 0) return null;

        int count = 0;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) count++;
        }
        if (count == 0) return null;

        // 직전 소리는 후보에서 뺀다 (후보가 2개 이상일 때만)
        bool skipLast = count >= 2 && lastIndex >= 0 && lastIndex < clips.Length && clips[lastIndex] != null;
        int pick = Random.Range(0, skipLast ? count - 1 : count);

        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null) continue;
            if (skipLast && i == lastIndex) continue;
            if (pick == 0)
            {
                lastIndex = i;
                return clips[i];
            }
            pick--;
        }
        return null;
    }
}

[System.Serializable]
public class ComboEffect
{
    [Header("효과음 (여러 개 넣으면 그중 하나가 랜덤 재생)")]
    public RandomSfx sfx = new RandomSfx();

    public AudioClip PickSfx()
    {
        return sfx != null ? sfx.Pick() : null;
    }

    [Header("이펙트 조각들 (여러 개 등록 가능)")]
    public EffectPiece[] pieces;
}

[CreateAssetMenu(fileName = "New WeaponData", menuName = "Game/WeaponData")]
public class WeaponData : ScriptableObject
{
    [Header("기본")]
    public Weapontype weapontype;
    public NowAdvantage advantage;
    public AnimatorOverrideController animatorOverride;

    [Header("스탯 보너스 (장착 시 적용)")]
    public StatModifier statBonus;

    [Header("[2026-12-03] 무기 고유 스킬 — 이 무기를 들면 스킬 0번 칸(A키)이 이 스킬로 바뀜 (비우면 A키 빈 칸)")]
    public Skill weaponSkill;

    [Header("[2026-12-03] 이 무기의 기본 공격에 맞은 적에게 나오는 피격 이펙트 (비우면 적의 기본 피격 이펙트 = 참격). 건틀릿 = 관통(FX_Hit_Pierce), 해머 = 타격(FX_Hit_Strike)")]
    public GameObject hitFxPrefab;

    [Header("전투")]
    public GameObject hitboxPrefab;
    [Range(0.1f, 5f)]
    public float damageMultiplier = 1f;
    [Tooltip("[2026-10-22] 공격 애니메이션 기본 속도 배율 (1 = 원래 속도, 1.1 = 10% 빠르게). 건틀릿 스택·공격 버프와 곱해짐")]
    [Range(0.5f, 2f)]
    public float attackSpeed = 1f;

    [Header("제로포인트 게이지")]
    public float pauseGaugePerHit = 2.5f; // 기본 2.5% (40타 = 100%) [2026-10-20 방당 약 1번 기준으로 다시 낮춤]

    [Header("[2026-11-25] 이 무기로 바꿀 때 소리")]
    public AudioClip swapSfx;
    [Range(0f, 1f)] public float swapSfxVolume = 0.35f;

    [Header("사운드 (여러 개 넣으면 그중 하나가 랜덤 재생)")]
    public RandomSfx swingSfx = new RandomSfx();
    public RandomSfx hitSfx = new RandomSfx();
    public RandomSfx criticalSfx = new RandomSfx();
    [Tooltip("[2026-11-01] 한 번에 적 2명 이상을 맞혔을 때 재생할 복수 타격음")]
    public RandomSfx multiHitSfx = new RandomSfx();
    [Tooltip("[2026-11-07] 체크하면 휘두르기 소리를 공격 시작이 아니라, 공격 애니메이션의 PlaySwingSfxEvent 이벤트 시점에 재생 (판정 타이밍에 소리 정점 맞추기용, 현재 망치만 사용)")]
    public bool swingSfxByAnimEvent = false;

    [Header("콤보별 이펙트·효과음 (1·2·3타)")]
    public ComboEffect[] comboEffects = new ComboEffect[3];

    [Header("건틀릿 전용 (공격속도 스택)")]
    [Tooltip("피격 성공 1회당 속도 증가량")]
    public float stackSpeedPerHit = 0.15f;
    [Tooltip("최대 공격 속도 배율")]
    public float maxStackSpeed = 3f;
    [Tooltip("이 시간(초) 동안 공격 안 하면 스택 초기화")]
    public float stackResetTime = 1.5f;
    [Tooltip("휘두르는 소리가 공격 속도를 얼마나 따라 빨라질지 (0 = 항상 원래 속도, 1 = 애니메이션과 똑같이)")]
    [Range(0f, 1f)] public float swingSfxSpeedFollow = 0.5f;
    [Tooltip("휘두르는 소리의 최대 배속 (너무 빨라지면 음이 앙칼지게 높아지므로 제한)")]
    public float swingSfxMaxPitch = 1.5f;

    [Header("망치 전용 (차지 강타)")]
    [Tooltip("이 시간(초) 이상 눌러야 차지가 '무장'됨. 그 전에 떼면 그냥 평타(기존 콤보)로 처리됨")]
    public float chargeTime = 0.3f;
    [Tooltip("무장된 후, 최대 위력까지 걸리는 추가 시간(초)")]
    public float maxChargeTime = 2f;
    [Tooltip("차지가 막 무장된 순간의 데미지 배율")]
    public float minChargeMultiplier = 1f;
    [Tooltip("완전히 차지했을 때(chargeTime + maxChargeTime 이상 홀드) 데미지 배율")]
    public float maxChargeMultiplier = 3f;
    [Tooltip("차지 강타 전용 히트박스. 비어있으면 기본 hitboxPrefab 사용")]
    public GameObject chargeHitboxPrefab;
    [Tooltip("차지 중 캐릭터에 붙는 이펙트 (무장되는 순간 생성, 발동/취소 시 제거)")]
    public GameObject chargeEffectPrefab;
    [Tooltip("차지가 무장되는 순간 재생할 사운드 (여러 개 넣으면 랜덤)")]
    public RandomSfx chargeSfx = new RandomSfx();
    [Tooltip("차지 강타 명중 시 넉백 (수평)")]
    public float chargeKnockbackX = 9f;
    [Tooltip("차지 강타 명중 시 넉백 (수직)")]
    public float chargeKnockbackY = 5f;

    [Header("타격 후 캔슬 (2026-10-18 추가)")]
    [Tooltip("이번 공격 동작의 타격 판정이 모두 나간 뒤 이 시간(초)이 지나면, 방향키(새로 누르거나 반대로) 또는 점프로 남은 공격 동작을 끊을 수 있다. 음수면 캔슬 없음")]
    public float hitCancelDelay = 0.08f;

    // ───────── 랜덤 사운드 고르기 (PlayerController에서 호출) ─────────

    public AudioClip PickSwing()    { return swingSfx != null ? swingSfx.Pick() : null; }
    public AudioClip PickHit()      { return hitSfx != null ? hitSfx.Pick() : null; }
    public AudioClip PickCritical() { return criticalSfx != null ? criticalSfx.Pick() : null; }
    public AudioClip PickMultiHit() { return multiHitSfx != null ? multiHitSfx.Pick() : null; }
    public AudioClip PickCharge()   { return chargeSfx != null ? chargeSfx.Pick() : null; }

    // 런타임 전용 스냅샷
    StatSnapshot appliedSnap;

    public void ApplyStats(Stats stats)
    {
        appliedSnap = statBonus.Apply(stats);
    }

    public void RemoveStats(Stats stats)
    {
        StatModifier.Remove(stats, appliedSnap);
    }
}