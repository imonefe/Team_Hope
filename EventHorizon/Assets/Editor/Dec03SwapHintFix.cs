using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [2026-12-03] 모듈 교체 창(인벤토리가 꽉 찼을 때) 아래쪽 버튼 안내 위치 내리기 — 에디터 전용, 한 번 자동 실행.
///
/// 왜: 버튼 안내(SwapKeyHints)의 윗변이 '버릴 모듈' 판(OutPanel) 아랫변과 3픽셀밖에 안 떨어져 있어
///     판 테두리 그림과 겹쳐 보였음.
/// 하는 일: SampleScene 의 InventoryPanel/SwapInfo/SwapKeyHints (와 꺼져 있는 예전 KeyHint)를 아래로 46 내림 (y -326 → -372).
///          이미 내려가 있으면 건드리지 않음. 씬 파일을 직접 고치지 않고 유니티가 저장하게 함.
/// 다시 하려면: 메뉴 EventHorizon ▸ 교체 창 버튼 안내 위치 다시 적용
/// </summary>
[InitializeOnLoad]
public static class Dec03SwapHintFix
{
    const string Key = "EH_Dec03SwapHintFix_v1";
    const string ScenePath = "Assets/0.Scenes/SampleScene.unity";
    const float TargetY = -372f;

    static Dec03SwapHintFix()
    {
        EditorApplication.delayCall += TryAuto;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += TryAuto;
        EditorApplication.playModeStateChanged += st => { if (st == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryAuto; };
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorPrefs.GetBool(Key, false)) return;
        Scene s = SceneManager.GetActiveScene();
        if (!s.IsValid() || s.path != ScenePath) return;
        if (Apply(s)) EditorPrefs.SetBool(Key, true);
    }

    [MenuItem("EventHorizon/교체 창 버튼 안내 위치 다시 적용")]
    static void Menu()
    {
        Scene s = SceneManager.GetActiveScene();
        if (s.path != ScenePath) { Debug.LogWarning("[교체 창 안내] SampleScene 을 연 뒤 다시 눌러 주세요"); return; }
        Apply(s);
    }

    static bool Apply(Scene scene)
    {
        int moved = 0; bool found = false;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var r in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (r.name != "SwapKeyHints" && r.name != "KeyHint") continue;
                if (r.parent == null || r.parent.name != "SwapInfo") continue;
                found = true;
                if (r.anchoredPosition.y <= TargetY + 0.5f) continue;   // 이미 내려가 있음
                Undo.RecordObject(r, "swap hint down");
                r.anchoredPosition = new Vector2(r.anchoredPosition.x, TargetY);
                EditorUtility.SetDirty(r);
                moved++;
            }
        }
        if (!found) { Debug.LogWarning("[교체 창 안내] SwapInfo/SwapKeyHints 를 찾지 못했습니다"); return false; }
        if (moved > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        Debug.Log("[교체 창 안내] 버튼 안내 " + moved + "개를 y " + TargetY + " 로 내림" + (moved == 0 ? " (이미 적용됨)" : " · 씬 저장"));
        return true;
    }
}
