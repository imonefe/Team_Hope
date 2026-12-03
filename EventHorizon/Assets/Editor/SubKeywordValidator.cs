using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [2026-12-03] 서브 키워드 규칙 검사 (서브 키워드 기획서 v1.1 7장)
///  - 단독 금지: 메인 없이 서브만 / 서브 2개 이상 / 첫 칸이 서브 → 경고
///  - 분포: 서브 3종이 메인 5개 모두에 1개 이상 · 한 메인에 40% 넘게 몰리지 않음 · 메인마다 서브 3종 모두 → 어기면 경고
///  에디터가 켜질 때(스크립트 다시 읽을 때) 한 번 + 메뉴 EventHorizon/서브 키워드 검사
/// </summary>
[InitializeOnLoad]
public static class SubKeywordValidator
{
    static SubKeywordValidator() { EditorApplication.delayCall += () => Run(false); }

    [MenuItem("EventHorizon/서브 키워드 검사")]
    static void Menu() => Run(true);

    static void Run(bool verbose)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var mains = AugmentRules.Active; var subs = AugmentRules.Subs;
        var table = new int[8, 8];
        var subTotal = new int[8];
        var warn = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:ItemData"))
        {
            var d = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (d == null || d.keywords == null || d.keywords.Length == 0) continue;
            int mainCount = 0, subCount = 0; AugmentKeyword firstMain = AugmentKeyword.Overheat; AugmentKeyword sub = AugmentKeyword.Afterimage;
            foreach (var k in d.keywords)
            {
                if (AugmentRules.IsSub(k)) { subCount++; sub = k; }
                else { if (mainCount == 0) firstMain = k; mainCount++; }
            }
            if (subCount > 0 && mainCount == 0) warn.Add($"{d.itemName}: 서브만 있음 (메인 필요)");
            if (subCount > 1) warn.Add($"{d.itemName}: 서브 {subCount}개 (1개까지)");
            if (AugmentRules.IsSub(d.keywords[0])) warn.Add($"{d.itemName}: 첫 칸이 서브 (첫 칸은 메인)");
            if (subCount > 0 && mainCount > 0) { table[(int)firstMain, (int)sub]++; subTotal[(int)sub]++; }
        }
        foreach (var s in subs)
        {
            foreach (var m in mains)
            {
                int n = table[(int)m, (int)s];
                if (n == 0) warn.Add($"분포: {AugmentRules.KeywordName(s)} 이(가) {AugmentRules.KeywordName(m)} 에 하나도 없음");
                else if (subTotal[(int)s] > 0 && n > subTotal[(int)s] * 0.4f) warn.Add($"분포: {AugmentRules.KeywordName(s)} 의 {n}/{subTotal[(int)s]} 가 {AugmentRules.KeywordName(m)} 에 몰림 (40% 초과)");
            }
        }
        if (verbose || warn.Count > 0)
        {
            var sb = new StringBuilder("[서브 키워드 검사] 메인 × 서브\n");
            foreach (var s in subs)
            {
                sb.Append(AugmentRules.KeywordName(s)).Append(":");
                foreach (var m in mains) sb.Append($"  {AugmentRules.KeywordName(m)} {table[(int)m, (int)s]}");
                sb.Append($"  (합계 {subTotal[(int)s]})\n");
            }
            foreach (var w in warn) sb.Append("⚠ ").Append(w).Append('\n');
            if (warn.Count > 0) Debug.LogWarning(sb.ToString()); else Debug.Log(sb.Append("규칙 위반 없음").ToString());
        }
    }
}
