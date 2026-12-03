using System.Collections.Generic;
using UnityEngine;

/// <summary>[2026-11-26] 다음 방에서 받을 보상 (문 선택에서 정함 → 방에 들어설 때 AugmentOfferDirector 가 읽음)</summary>
public enum RoomRewardKind { Augment, Stat }

public static class RoomReward
{
    /// <summary>다음에 들어갈 전투방 보상. 문 선택을 거치지 않으면(예전 노드 지도 · 튜토리얼) 사이버웨어</summary>
    public static RoomRewardKind Next = RoomRewardKind.Augment;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => Next = RoomRewardKind.Augment;

    /// <summary>읽고 나면 기본값(사이버웨어)으로 되돌림</summary>
    public static RoomRewardKind Take()
    {
        var k = Next;
        Next = RoomRewardKind.Augment;
        return k;
    }
}

/// <summary>
/// [2026-11-26] 스탯 카드 고르기 — 증강 고르기 창(AugmentOfferWindow)의 일반 카드 모드로 3장을 띄우고, 고른 카드의 스탯을 바로 적용.
/// </summary>
public static class StatCardOffer
{
    public const string Title = "스탯 카드";
    public const string Subtitle = "스탯 방 보상 · 하나를 고르세요";

    /// <summary>창을 열었으면 true (후보가 없거나 창이 없으면 false)</summary>
    public static bool Open(AugmentOfferWindow window)
    {
        var pool = StatCardPool.Load();
        if (window == null || pool == null)
        {
            if (pool == null) Debug.LogWarning("[스탯 카드] Resources/StatCardPool 이 없습니다 — 메뉴 EventHorizon/스탯 카드 기본 세트 만들기");
            return false;
        }
        var picks = pool.Pick(AugmentOfferWindow.CardCount);
        if (picks.Count == 0) return false;
        var views = new List<AugmentOfferWindow.CardView>();
        var rolls = new List<CardOption>();
        foreach (var c in picks) rolls.Add(RollOption(c, rolls));   // [2026-12-02] 카드마다 추가 옵션 1개 (매번 새로 굴림)
        for (int k = 0; k < picks.Count; k++)
        {
            var c = picks[k];
            views.Add(new AugmentOfferWindow.CardView
            {
                header = Spaced(AugmentRules.TierName(c.tier)),
                color = ShopColors.Tier(c.tier),
                icon = c.icon,
                name = c.cardName,
                body = c.BodyText(),
                option = OptionText(rolls[k]),   // [2026-12-02] 카드 맨 아래 '추가 옵션' 띠 (시안 D)
                // [2026-11-27] 아래 줄 설명(대가 표시 · '칸을 쓰지 않음') 뺌 — 스탯 줄만 남김
                footerLeft = "",
                footerRight = ""
            });
        }
        return window.OfferCustom(Title, Subtitle, views, i =>
        {
            if (i < 0 || i >= picks.Count) return;
            Apply(picks[i]);
            ApplyOption(rolls[i]);
        });
    }

    public static void Apply(StatCardData c)
    {
        if (c == null) return;
        var cm = CharacterManager.Instance;
        GameObject go = cm != null ? cm.CurrentCharacter : null;
        if (go == null && PlayerController.Instance != null) go = PlayerController.Instance.gameObject;
        var stats = go != null ? go.GetComponent<Stats>() : null;
        if (stats == null) return;
        // 최대 체력은 따로: 줄어드는 카드(대가)에서 IncreaseMaxHp(음수)를 쓰면 지금 체력까지 깎여 0 으로 살아남을 수 있음
        var m = c.modifier;
        int hpDelta = m.hp + Mathf.RoundToInt(stats.maxHp * m.hpPercent);
        m.hp = 0; m.hpPercent = 0f;
        m.Apply(stats);
        if (hpDelta > 0) stats.IncreaseMaxHp(hpDelta);
        else if (hpDelta < 0) stats.DecreaseMaxHp(-hpDelta);
        // [2026-12-03] 고른 카드 이름을 화면 왼쪽 위 안내로 띄우던 것 제거 (요청 — 카드에서 이미 봤으므로)
    }

    // ══════════════ [2026-12-02] 스탯 카드 추가 옵션 ══════════════
    // 카드를 띄울 때마다 카드마다 옵션 1개를 새로 굴림 (같은 카드가 지난번에 받은 옵션 · 같은 창의 다른 카드 옵션과 겹치지 않게)
    //  - 무기 피해 +%  (50%, 그중 절반은 지금 든 무기)
    //  - 유리한 상성으로 공격할 때 피해 +n (25%)
    //  - 불리한 상성으로 공격할 때 피해 +n (25%)
    // 수치 기준: 공격력 18 · 검 한 방 약 20 / 해머 약 42 / 건틀릿 약 11, 유리 x1.5 · 불리 x0.5. 대가 카드는 옵션 수치 x1.3

    public enum OptionKind { WeaponPercent, WinFlat, LoseFlat }

    public struct CardOption
    {
        public OptionKind kind;
        public Weapontype weapon;
        public float percent;   // 0.12 = 12%
        public int flat;
        public string Key => kind == OptionKind.WeaponPercent ? kind + "_" + weapon : kind.ToString();
    }

    static readonly Dictionary<StatCardData, string> lastOption = new Dictionary<StatCardData, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOptions() => lastOption.Clear();

    static readonly Weapontype[] Weapons = { Weapontype.Sword, Weapontype.Hammer, Weapontype.Glove };

    static CardOption RollOption(StatCardData c, List<CardOption> already)
    {
        string last = c != null && lastOption.TryGetValue(c, out var l) ? l : null;
        CardOption o = default;
        for (int tries = 0; tries < 30; tries++)
        {
            o = RollRaw(c);
            if (o.Key == last) continue;
            bool dup = false;
            foreach (var a in already) if (a.Key == o.Key) { dup = true; break; }
            if (!dup) break;
        }
        if (c != null) lastOption[c] = o.Key;
        return o;
    }

    static CardOption RollRaw(StatCardData c)
    {
        ItemTier tier = c != null ? c.tier : ItemTier.Common;
        int t = tier == ItemTier.Common ? 0 : tier == ItemTier.Rare ? 1 : 2;
        float boost = c != null && c.IsTradeoff ? 1.3f : 1f;
        var o = new CardOption();
        float r = Random.value;
        if (r < 0.5f)
        {
            o.kind = OptionKind.WeaponPercent;
            var cur = PlayerController.Instance != null && PlayerController.Instance.EquippedWeapon != null
                ? PlayerController.Instance.EquippedWeapon.weapontype : Weapontype.None;
            o.weapon = (cur != Weapontype.None && Random.value < 0.5f) ? cur : Weapons[Random.Range(0, Weapons.Length)];
            int lo = t == 0 ? 7 : t == 1 ? 10 : 14, hi = t == 0 ? 9 : t == 1 ? 13 : 18;
            o.percent = Mathf.Round(Random.Range(lo, hi + 1) * boost) / 100f;
        }
        else if (r < 0.75f)
        {
            o.kind = OptionKind.WinFlat;
            int lo = t == 0 ? 2 : t == 1 ? 3 : 4, hi = t == 0 ? 2 : t == 1 ? 3 : 5;
            o.flat = Mathf.RoundToInt(Random.Range(lo, hi + 1) * boost);
        }
        else
        {
            o.kind = OptionKind.LoseFlat;
            int lo = t == 0 ? 2 : t == 1 ? 3 : 5, hi = t == 0 ? 3 : t == 1 ? 4 : 6;
            o.flat = Mathf.RoundToInt(Random.Range(lo, hi + 1) * boost);
        }
        return o;
    }

    public static string WeaponName(Weapontype w) =>
        w == Weapontype.Sword ? "검" : w == Weapontype.Hammer ? "해머" : w == Weapontype.Glove ? "건틀릿" : "무기";

    public static string OptionText(CardOption o)
    {
        // [2026-12-02] 말투 규격: 스탯 줄과 같은 '이름 + 부호 값' 명사형, 마침표 없음. 값은 스탯 줄과 같은 초록.
        //  상성 용어는 모듈 설명과 같게 '약점 속성' / '불리 속성'
        string val = o.kind == OptionKind.WeaponPercent ? "+" + Mathf.RoundToInt(o.percent * 100f) + "%" : "+" + o.flat;
        string label = o.kind == OptionKind.WeaponPercent ? WeaponName(o.weapon) + " 공격 피해"
                     : o.kind == OptionKind.WinFlat ? "약점 속성 공격 피해" : "불리 속성 공격 피해";
        return label + " <color=" + EffectText.BuffColor + ">" + val + "</color>";
    }

    static void ApplyOption(CardOption o)
    {
        var cm = CharacterManager.Instance;
        GameObject go = cm != null ? cm.CurrentCharacter : null;
        if (go == null && PlayerController.Instance != null) go = PlayerController.Instance.gameObject;
        var stats = go != null ? go.GetComponent<Stats>() : null;
        if (stats == null) return;
        switch (o.kind)
        {
            case OptionKind.WeaponPercent:
                if (stats.weaponDamageBonus == null || stats.weaponDamageBonus.Length < 4) stats.weaponDamageBonus = new float[4];
                stats.weaponDamageBonus[(int)o.weapon] += o.percent; break;
            case OptionKind.WinFlat: stats.advantageWinFlat += o.flat; break;
            default: stats.advantageLoseFlat += o.flat; break;
        }
        Debug.Log("[스탯 카드] 옵션 적용: " + System.Text.RegularExpressions.Regex.Replace(OptionText(o), "<.*?>", ""));
    }

    static string Spaced(string s) => string.Join(" ", s.ToCharArray());
}
