using System;
using System.Globalization;
using System.Reflection;
using UnityEngine;

/// <summary>
/// [2026-12-03 추가] F7 패널의 "~ 값 복사 (텍스트)" 버튼이 만든 글("이름: 값" 한 줄씩)을 컴포넌트에 다시 넣어 주는 도우미.
/// - 숫자 · 0/1(켜기/끄기) · 색 {r: , g: , b: , a: } 또는 RGBA(…) · {x: , y: } · {x: , y: , z: } · 글자를 알아서 읽는다.
/// - 모르는 이름이나 읽지 못한 줄은 건너뛰고, 몇 개를 넣었는지 돌려준다.
/// - 쓰는 곳: Room2SAtmosphere · Room2SBrightness 컴포넌트 우클릭 메뉴, F7 패널의 "붙여넣기" 버튼
/// </summary>
public static class TextValuePaste
{
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    public static int Apply(object target, string text, out string skipped)
    {
        skipped = "";
        if (target == null || string.IsNullOrEmpty(text)) return 0;
        Type t = target.GetType();
        int n = 0;
        foreach (string raw in text.Replace("\r", "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
            int c = line.IndexOf(':');
            if (c <= 0) continue;
            string key = line.Substring(0, c).Trim();
            string val = line.Substring(c + 1).Trim();
            FieldInfo f = t.GetField(key, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null || f.IsLiteral || f.IsInitOnly) { skipped += key + " "; continue; }
            object v;
            if (TryParse(f.FieldType, val, out v)) { f.SetValue(target, v); n++; }
            else skipped += key + " ";
        }
        return n;
    }

    static bool TryParse(Type ft, string s, out object v)
    {
        v = null;
        try
        {
            if (ft == typeof(float)) { v = float.Parse(s, NumberStyles.Float, IC); return true; }
            if (ft == typeof(int)) { v = (int)Math.Round(double.Parse(s, NumberStyles.Float, IC)); return true; }
            if (ft == typeof(bool))
            {
                string l = s.ToLowerInvariant();
                v = l == "1" || l == "true" || l == "on" || l == "켜기";
                return true;
            }
            if (ft == typeof(string)) { v = s.Trim('"'); return true; }
            if (ft.IsEnum)
            {
                int iv;
                if (int.TryParse(s, NumberStyles.Integer, IC, out iv)) { v = Enum.ToObject(ft, iv); return true; }
                v = Enum.Parse(ft, s, true); return true;
            }
            float[] nums = Numbers(s);
            if (ft == typeof(Color) && nums.Length >= 3) { v = new Color(nums[0], nums[1], nums[2], nums.Length >= 4 ? nums[3] : 1f); return true; }
            if (ft == typeof(Vector2) && nums.Length >= 2) { v = new Vector2(nums[0], nums[1]); return true; }
            if (ft == typeof(Vector3) && nums.Length >= 3) { v = new Vector3(nums[0], nums[1], nums[2]); return true; }
        }
        catch { }
        return false;
    }

    // "{r: 0.5, g: 0.56, b: 0.51, a: 1}" 이나 "RGBA(0.500, 0.560, 0.510, 1.000)" 에서 숫자만 순서대로 뽑는다
    static float[] Numbers(string s)
    {
        var list = new System.Collections.Generic.List<float>();
        var m = System.Text.RegularExpressions.Regex.Matches(s, @"-?\d+(\.\d+)?([eE][-+]?\d+)?");
        foreach (System.Text.RegularExpressions.Match x in m) list.Add(float.Parse(x.Value, NumberStyles.Float, IC));
        return list.ToArray();
    }

#if UNITY_EDITOR
    /// <summary>플레이를 끈 상태에서 컴포넌트에 붙여넣고 되돌리기(Ctrl+Z) · 저장 표시까지 해 준다</summary>
    public static void PasteFromClipboardEditor(UnityEngine.Object target, string what)
    {
        UnityEditor.Undo.RecordObject(target, what + " 붙여넣기");
        string skipped;
        int n = Apply(target, GUIUtility.systemCopyBuffer, out skipped);
        UnityEditor.EditorUtility.SetDirty(target);
        if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(target)) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        Debug.Log("[" + what + "] 클립보드에서 " + n + "개 값을 넣었습니다." + (skipped.Length > 0 ? " (건너뜀: " + skipped + ")" : "") + (Application.isPlaying ? "  ※ 플레이 중이라 끄면 사라집니다." : "  프리팹/씬을 저장하세요."));
    }
#endif
}
