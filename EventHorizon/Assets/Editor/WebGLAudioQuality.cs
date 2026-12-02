using UnityEditor;
using UnityEngine;

/// <summary>
/// [2026-12-02] 웹(WebGL) 빌드에서만 배경 음악 품질을 낮춰 빌드 파일 크기를 줄인다. (깃허브는 100MB 넘는 파일을 받지 않음)
/// - 대상: Assets/5. Sound/BGM/Suno 아래 음악(게임이 실제로 쓰는 9곡) 중 기본 품질이 70% 보다 높은 것 (효과음은 이미 70%)
/// - 하는 일: 그 음악의 가져오기 설정에 'WebGL 전용 설정'을 추가하고 품질만 70% 로 한다. 기본 · PC 설정은 건드리지 않는다.
/// - 유니티가 켜질 때, 아직 WebGL 전용 설정이 없는 음악이 있으면 자동으로 한 번 적용한다.
/// - 어떤 곡을 다른 품질로 하고 싶으면: 그 곡의 인스펙터 ▸ WebGL 탭에서 직접 값을 바꾸면 된다 (이미 WebGL 설정이 있는 곡은 이 스크립트가 건드리지 않음).
/// - 되돌리기: 그 곡의 인스펙터 ▸ WebGL 탭 ▸ Quality 를 100 으로. (탭의 Override 를 끄면 다음에 유니티가 켜질 때 다시 70% 로 설정된다)
/// </summary>
[InitializeOnLoad]
public static class WebGLAudioQuality
{
    const string BgmFolder = "Assets/5. Sound/BGM/Suno";   // 게임이 실제로 쓰는 배경 음악 폴더
    const float WebQuality = 0.7f;

    static WebGLAudioQuality()
    {
        EditorApplication.delayCall += TryAuto;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryAuto;
        };
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Apply(false);
    }

    [MenuItem("Build/WebGL 배경 음악 품질 70% 적용 (웹 빌드만)")]
    static void Menu() { Apply(true); }

    static void Apply(bool always)
    {
        if (!AssetDatabase.IsValidFolder(BgmFolder)) return;

        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { BgmFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) continue;
            if (importer.ContainsSampleSettingsOverride("WebGL")) continue;      // 이미 웹 전용 설정이 있으면 그대로 둔다

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.quality <= WebQuality) continue;                         // 이미 충분히 낮으면 건너뜀
            settings.quality = WebQuality;
            importer.SetOverrideSampleSettings("WebGL", settings);
            importer.SaveAndReimport();
            changed++;
        }

        if (changed > 0) Debug.Log("[WebGLAudioQuality] 배경 음악 " + changed + "곡에 웹(WebGL) 전용 품질 70% 설정을 추가함 (기본 · PC 설정은 그대로)");
        else if (always) Debug.Log("[WebGLAudioQuality] 바꿀 곡 없음 — 모든 배경 음악에 이미 웹 전용 설정이 있거나 품질이 70% 이하");
    }
}
