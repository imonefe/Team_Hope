using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [2026-12-02] SampleScene 안에서 큰 패널 그림 inventori.png 를 쓰는 Image 를 전부 Panel_Frame_Sharp.png 로 바꾼다.
/// (inventori.png 는 웹 설정에서 절반으로 줄어 흐릿하게 나온다. 새 그림은 같은 디자인 · 같은 9분할 테두리라 배치는 그대로)
/// - 유니티가 켜질 때 SampleScene 파일에 예전 그림이 아직 남아 있으면 한 번 자동으로 실행된다. 바꾸고 저장되면 다시 실행되지 않는다.
/// - 직접 실행: 메뉴 EventHorizon ▸ 패널 그림 ▸ SampleScene 의 inventori 를 선명한 그림으로 바꾸기
/// - 프리팹(게임오버 · 교체 · 상점 · 능력치 강화 창)은 파일에서 이미 바꿔 두었다.
/// </summary>
[InitializeOnLoad]
public static class PanelSpriteSwap
{
    const string ScenePath = "Assets/0.Scenes/SampleScene.unity";
    const string OldSpritePath = "Assets/4. Art/Textures/UI/HUD/inventori.png";
    const string NewSpritePath = "Assets/4. Art/Textures/UI/HUD/Panel_Frame_Sharp.png";
    const string OldGuid = "ac566161f1a3d3549836248e606ea9c6";

    static PanelSpriteSwap()
    {
        EditorApplication.delayCall += TryAuto;
        // 플레이 중에는 건너뛰므로, 플레이를 끝내고 편집 화면으로 돌아왔을 때 한 번 더 확인한다
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryAuto;
        };
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(ScenePath)) return;
        // 씬 파일(글자 파일)에 예전 그림의 고유 번호가 남아 있을 때만 실행 — 씬을 열지 않고 확인하므로 가볍다
        if (!File.ReadAllText(ScenePath).Contains(OldGuid)) return;
        Run();
    }

    [MenuItem("EventHorizon/패널 그림/SampleScene 의 inventori 를 선명한 그림으로 바꾸기")]
    static void Run()
    {
        Sprite oldSprite = AssetDatabase.LoadAssetAtPath<Sprite>(OldSpritePath);
        Sprite newSprite = AssetDatabase.LoadAssetAtPath<Sprite>(NewSpritePath);
        if (newSprite == null) { Debug.LogWarning("[PanelSpriteSwap] 새 그림을 찾지 못함: " + NewSpritePath); return; }
        if (oldSprite == null) { Debug.LogWarning("[PanelSpriteSwap] 예전 그림을 찾지 못함: " + OldSpritePath); return; }

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        bool wasDirty = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedHere = true;
        }
        else wasDirty = scene.isDirty;

        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite != oldSprite) continue;
                image.sprite = newSprite;
                EditorUtility.SetDirty(image);
                count++;
            }
        }

        if (count > 0) EditorSceneManager.MarkSceneDirty(scene);
        if (openedHere)
        {
            if (count > 0) EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
        }
        else if (count > 0)
        {
            // 열려 있던 씬: 저장 안 된 다른 수정이 없었으면 바로 저장, 있었으면 표시만 (사용자가 직접 저장)
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            else Debug.Log("[PanelSpriteSwap] SampleScene 에 저장 안 된 수정이 있어 그림만 바꿔 두었습니다. Ctrl+S 로 저장해 주세요.");
        }

        if (count > 0) Debug.Log("[PanelSpriteSwap] 완료 — SampleScene 의 Image " + count + "개를 Panel_Frame_Sharp 로 바꿈");
    }
}
