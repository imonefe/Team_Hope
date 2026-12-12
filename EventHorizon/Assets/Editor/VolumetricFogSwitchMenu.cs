using UnityEditor;
using UnityEngine;

/// <summary>
/// [2026-12-09] 메뉴 "EventHorizon/볼류메트릭 포그 켜기 · 끄기" — 진짜 공기 안개 전체 스위치(VolumetricFogSwitch)를 뒤집는다.
/// 플레이 중이면 바로 바뀌고, 플레이 중이 아니면 값만 저장해 두었다가 다음 플레이부터 적용된다. 켜져 있으면 메뉴에 체크 표시.
/// </summary>
public static class VolumetricFogSwitchMenu
{
    const string MenuPath = "EventHorizon/볼류메트릭 포그 켜기 · 끄기";
    const string PrefKey = "EH_RealVolumetricFog";

    static bool Current => Application.isPlaying ? VolumetricFogSwitch.RealFog : PlayerPrefs.GetInt(PrefKey, 0) == 1;

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        bool next = !Current;
        if (Application.isPlaying) VolumetricFogSwitch.Set(next);
        else
        {
            PlayerPrefs.SetInt(PrefKey, next ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log("[안개] 볼류메트릭 포그(진짜 안개) 전체 스위치: " + (next ? "켜짐" : "꺼짐") + " — 다음 플레이부터 적용");
        }
    }

    [MenuItem(MenuPath, true)]
    static bool Validate()
    {
        Menu.SetChecked(MenuPath, Current);
        return true;
    }
}
