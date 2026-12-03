using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [2026-12-03] 인벤토리 MODULE 판 아래 여백 줄이기 (SampleScene / InventoryPanel)
/// [2026-12-03 v2] 스크린샷 확인 후 다시 맞춤 — 칸 이름이 아래 테두리에 붙고, 판 사이 틈에서 위 · 아래 판 테두리 끝선이 이어져 보이던 것
///  - 칸 위아래 균형: 칸 위 여백(그리드 padding top) 80 → 56, 판 높이 270 → 280 → 헤더 선~칸 / 칸 이름~아래 선 거의 같게
///  - 판 사이 틈 50 → 82: 테두리 그림의 튀어나온 끝선끼리 안 닿게
///  - 위치: RouteBar 470, InventoryTab 280 (높이 280, 위 끝 420), StatusPanel · KeywordPanel -212 (아래 끝 -482 = 처음과 거의 같음)
/// [2026-12-03 v3] 편집 화면 스크린샷 확인 — 판 사이 82 틈이 테두리 세로선에 둘러싸인 빈 줄처럼 보임 + KEYWORD 테두리만 위 선이 어긋남
///  - 판 사이 틈 82 → 50: STATUS ↔ KEYWORD 가로 틈(50)과 같게 → 모든 판 사이가 같은 간격, 교차선도 같은 모양
///  - 묶음 전체 화면 세로 가운데: RouteBar 450, InventoryTab 260 (높이 280), StatusPanel · KeywordPanel -200 (위 · 아래 여백 70)
///  - KeywordPanel/Back 앵커가 위쪽만(0,1~1,1)이라 테두리 그림이 판 높이로 안 늘어나 위 선이 STATUS 와 달랐음 → 다른 판과 같이 (0,0~1,1)
///  - 칸 위 여백(그리드 padding top)은 직접 맞춘 48 유지
///  - 모듈 칸(160) 아래 빈 곳이 90 → 30: InventoryTab 높이 330 → 270 (Content 도 270)
///  - 줄어든 만큼 아래 두 판(StatusPanel · KeywordPanel)을 올려 판 사이 간격 50 그대로
///  - 전체 묶음이 화면 세로 가운데에 오도록 진행 줄(RouteBar)까지 함께 30 내림
///    결과: RouteBar 490→460, InventoryTab 275→275(높이만 줄고 위 끝 410), Status · Keyword -210→-180
/// 씬은 유니티가 켜진 동안 손으로 고치지 않으므로 에디터 스크립트로. 한 번 자동 실행, 다시 하려면 메뉴 EventHorizon/인벤토리 모듈 판 아래 여백 줄이기
/// </summary>
[InitializeOnLoad]
public static class InventoryModuleTighten
{
    const string Key = "EH_InventoryModuleTighten_v3";
    const string ScenePath = "Assets/0.Scenes/SampleScene.unity";

    static InventoryModuleTighten()
    {
        EditorApplication.delayCall += TryAuto;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryAuto; };
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (EditorPrefs.GetBool(Key, false)) return;
        if (Apply()) EditorPrefs.SetBool(Key, true);
    }

    [MenuItem("EventHorizon/인벤토리 모듈 판 아래 여백 줄이기")]
    static void Menu() { Apply(); }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }

    static void SetY(RectTransform rt, float y)
    {
        if (rt == null) return;
        Undo.RecordObject(rt, "inventory tighten");
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        EditorUtility.SetDirty(rt);
    }

    static bool Apply()
    {
        if (EditorApplication.isPlaying) return false;
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
        if (!scene.IsValid()) { Debug.LogWarning("[인벤토리 여백] SampleScene 을 못 열었음"); return false; }
        try
        {
            Transform panel = null;
            foreach (var go in scene.GetRootGameObjects()) { panel = FindDeep(go.transform, "InventoryPanel"); if (panel != null) break; }
            if (panel == null) { Debug.LogWarning("[인벤토리 여백] InventoryPanel 없음"); return false; }

            var tab = panel.Find("InventoryTab") as RectTransform;
            var status = panel.Find("StatusPanel") as RectTransform;
            var keyword = panel.Find("KeywordPanel") as RectTransform;
            var route = panel.Find("RouteBar") as RectTransform;
            if (tab == null || status == null || keyword == null) { Debug.LogWarning("[인벤토리 여백] 판을 못 찾음"); return false; }

            Undo.RecordObject(tab, "inventory tighten");
            tab.sizeDelta = new Vector2(tab.sizeDelta.x, 280f);
            tab.anchoredPosition = new Vector2(tab.anchoredPosition.x, 260f);
            EditorUtility.SetDirty(tab);

            var content = FindDeep(tab, "Content") as RectTransform;
            if (content != null)
            {
                Undo.RecordObject(content, "inventory tighten");
                content.sizeDelta = new Vector2(content.sizeDelta.x, 280f);
                EditorUtility.SetDirty(content);
                var grid = content.GetComponent<UnityEngine.UI.GridLayoutGroup>();
                if (grid != null)
                {
                    Undo.RecordObject(grid, "inventory tighten");
                    grid.padding.top = 48;
                    EditorUtility.SetDirty(grid);
                }
            }

            SetY(status, -200f);
            SetY(keyword, -200f);
            SetY(route, 450f);

            // KEYWORD 판 테두리 그림 앵커를 다른 판과 같게 (판 높이로 늘어나게)
            var kBack = keyword.Find("Back") as RectTransform;
            if (kBack != null)
            {
                Undo.RecordObject(kBack, "inventory tighten");
                kBack.anchorMin = new Vector2(0f, 0f);
                kBack.anchorMax = new Vector2(1f, 1f);
                kBack.sizeDelta = new Vector2(142.19655f, 132.94798f);
                kBack.anchoredPosition = new Vector2(-4.046234f, -1.1560669f);
                EditorUtility.SetDirty(kBack);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[인벤토리 여백 v3] 판 사이 틈 50 통일 (RouteBar 450 · MODULE 260/280 · 아래 판 -200), KEYWORD 테두리 앵커 맞춤, 칸 위 여백 48, 씬 저장 됨");
            return true;
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
