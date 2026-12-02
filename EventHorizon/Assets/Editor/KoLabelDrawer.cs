using UnityEditor;
using UnityEngine;

/// <summary>
/// [2026-11-27] [KoLabel("한글 이름", "설명", 최소, 최대)] 가 붙은 칸을 인스펙터에서 한글 이름 · 설명(마우스를 올리면 보임)으로 보여 준다.
/// (최소 < 최대 이면 슬라이더로(실수 · 정수 모두), 아니면 일반 입력칸으로 그림. 예: Room2SAtmosphere 의 "안개 경계 흐림 (전체)", Room2SWeather 의 날씨 값들)
/// </summary>
[CustomPropertyDrawer(typeof(KoLabelAttribute))]
public class KoLabelDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var a = (KoLabelAttribute)attribute;
        var content = new GUIContent(a.label, a.tooltip);
        if (property.propertyType == SerializedPropertyType.Float && a.max > a.min)
            EditorGUI.Slider(position, property, a.min, a.max, content);
        else if (property.propertyType == SerializedPropertyType.Integer && a.max > a.min)
            EditorGUI.IntSlider(position, property, Mathf.RoundToInt(a.min), Mathf.RoundToInt(a.max), content);
        else
            EditorGUI.PropertyField(position, property, content);
    }
}
