using UnityEngine;

/// <summary>
/// [2026-12-03] 새 빌드는 저장된 설정을 비운 채로 시작한다.
///  - 빌드할 때마다 유니티가 매기는 고유 번호(Application.buildGUID)를 저장해 두고,
///    실행했을 때 저장된 번호와 다르면(= 새 빌드를 처음 실행) 저장된 값(PlayerPrefs)을 전부 지운 뒤 번호를 새로 적는다.
///  - 지워지는 것: 소리 크기 · 화면 설정 · 키 설정 · 스테이지 켜고 끈 값 등 PlayerPrefs 에 저장된 모든 값 → 전부 기본값으로 시작
///  - 같은 빌드를 다시 켤 때는 지우지 않음 (플레이어가 바꾼 설정 유지)
///  - 에디터에서는 아무것도 하지 않음 (에디터에서 바꾼 설정은 원래 빌드에 따라가지 않음 — 저장 위치가 다름)
/// 다른 스크립트가 설정을 읽기 전에 실행되도록 가장 이른 시점(SubsystemRegistration)에 돈다.
/// </summary>
public static class BuildFreshSettings
{
    const string Key = "EH_BuildGuid";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Check()
    {
        if (Application.isEditor) return;
        string id = Application.buildGUID;
        if (string.IsNullOrEmpty(id)) return;
        if (PlayerPrefs.GetString(Key, "") == id) return;
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetString(Key, id);
        PlayerPrefs.Save();
        Debug.Log("[BuildFreshSettings] 새 빌드 첫 실행 — 저장된 설정을 비우고 기본값으로 시작");
    }
}
