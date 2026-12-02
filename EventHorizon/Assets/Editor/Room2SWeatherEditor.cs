#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// [2026-11-29] Room2SWeather 인스펙터 — "이 방 날씨 잠금" 을 맑음 / 이슬비 / 소나기 / 먼지바람 중 하나로 고르면,
/// 그 날씨와 관계없는 칸(다른 날씨를 고르는 칸 · 다른 날씨 세부 값 · 비 · 물튐 · 젖음 · 번개 · 먼지 등)을 인스펙터에서 숨긴다.
/// 조명 · 빛줄기 · 안개 · 구름 · 질감 같은 "날씨와 상관없이 조절하는 값" 은 그대로 남는다.
/// 잠금 없음(기본)일 때는 예전 인스펙터 그대로 보인다. 어떤 칸이 필요한지는 Room2SWeatherLockInfo(Room2SWeatherProfile.cs) 한 곳에서 정한다.
/// 숨기기만 하고 값은 지우지 않는다 — 잠금을 풀면 그대로 다시 나타남.
/// </summary>
[CustomEditor(typeof(Room2SWeather))]
public class Room2SWeatherEditor : Editor
{
    static string ProfileTitle(string name)
    {
        switch (name)
        {
            case "clearProfile": return "맑음 — 세부 값";
            case "drizzleProfile": return "이슬비 — 세부 값";
            case "stormProfile": return "소나기 + 강풍 — 세부 값";
            case "dustProfile": return "먼지 바람 — 세부 값";
            default: return "사용자 정의 — 세부 값";
        }
    }

    public override void OnInspectorGUI()
    {
        SerializedProperty lockProp = serializedObject.FindProperty("roomLock");
        Room2SWeatherLock lk = lockProp == null ? Room2SWeatherLock.None : (Room2SWeatherLock)lockProp.intValue;
        if (lk == Room2SWeatherLock.None)
        {
            base.OnInspectorGUI();   // 잠금 없음: 예전과 똑같이
            return;
        }

        serializedObject.Update();
        string typeName = ObjectNames.NicifyVariableName(lk.ToString());
        EditorGUILayout.HelpBox("이 방은 '" + typeName + "' 전용으로 잠겨 있습니다.\n그 날씨와 관계없는 항목(다른 날씨 값 · 비 · 물튐 · 젖음 · 번개 · 먼지 등)은 숨겨져 있고 효과도 꺼져 있습니다. 조명 · 빛줄기 · 안개 · 구름 값은 그대로 조절하세요. 모든 항목을 다시 보려면 맨 위 '이 방 날씨 잠금' 을 '잠금 없음' 으로 바꾸면 됩니다 (값은 지워지지 않음).", MessageType.Info);

        SerializedProperty it = serializedObject.GetIterator();
        bool enter = true;
        while (it.NextVisible(enter))
        {
            enter = false;
            string n = it.name;
            if (n == "m_Script")
            {
                using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(it, true);
                continue;
            }
            if (!Room2SWeatherLockInfo.ComponentFieldVisible(lk, n)) continue;
            if (n.EndsWith("Profile") && it.propertyType == SerializedPropertyType.Generic) { DrawProfile(it, lk); continue; }
            EditorGUILayout.PropertyField(it, true);
        }
        serializedObject.ApplyModifiedProperties();
    }

    // 날씨 세부 값: 잠근 날씨에 필요한 칸만 그림
    static void DrawProfile(SerializedProperty prop, Room2SWeatherLock lk)
    {
        EditorGUILayout.Space(4f);
        prop.isExpanded = EditorGUILayout.Foldout(prop.isExpanded, ProfileTitle(prop.name), true);
        if (!prop.isExpanded) return;
        SerializedProperty child = prop.Copy();
        SerializedProperty end = prop.GetEndProperty();
        bool enter = true;
        EditorGUI.indentLevel++;
        while (child.NextVisible(enter) && !SerializedProperty.EqualContents(child, end))
        {
            enter = false;
            if (!Room2SWeatherLockInfo.ProfileFieldVisible(lk, child.name)) continue;
            EditorGUILayout.PropertyField(child, true);
        }
        EditorGUI.indentLevel--;
    }
}
#endif
