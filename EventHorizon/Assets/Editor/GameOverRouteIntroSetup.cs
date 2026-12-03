using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [2026-12-03] GameOverCanvas 프리팹에 '진행 칸 채우기' 연출 부품을 한 번 설치 (유니티가 켜진 동안 프리팹 파일을 손으로 고치지 않으려고 에디터 스크립트로)
///  DimBackground/RouteIntro (CanvasGroup · GameOverRouteIntro)
///    ├ Row (가로 줄 · 칸 사이 10) └ Cell (견본, 꺼 둠 · 64×22 테두리) └ Fill (안쪽)
///    ├ StopLabel ("여기서 멈춤", 기록 머리글과 같은 글꼴)
///    └ Title (GAME OVER / ALL CLEAR, 결과 창 제목과 같은 글꼴)
/// - 유니티가 열리면 한 번 자동 실행. 다시 하려면 메뉴 EventHorizon/게임오버 진행 칸 연출 다시 설치 (있던 RouteIntro 는 지우고 새로 만듦)
/// </summary>
[InitializeOnLoad]
public static class GameOverRouteIntroSetup
{
    const string Key = "EH_GameOverRouteIntro_v1";
    const string PrefabPath = "Assets/1.Prefab/UI/Canvas/GameOverCanvas.prefab";

    static GameOverRouteIntroSetup()
    {
        EditorApplication.delayCall += TryAuto;
        // [2026-12-03] 플레이 중에 컴파일되면 건너뛰므로, 플레이를 끝내고 편집 모드로 돌아올 때 다시 시도
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryAuto; };
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (EditorPrefs.GetBool(Key, false)) return;
        if (Apply()) EditorPrefs.SetBool(Key, true);
    }

    [MenuItem("EventHorizon/게임오버 진행 칸 연출 다시 설치")]
    static void Menu() { Apply(); }

    static RectTransform Make(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;   // UI
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Center(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static bool Apply()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null) { Debug.LogWarning("[게임오버 진행 칸] 프리팹을 못 찾음: " + PrefabPath); return false; }
        try
        {
            Transform dim = root.transform.Find("DimBackground");
            if (dim == null) { Debug.LogWarning("[게임오버 진행 칸] DimBackground 없음"); return false; }
            TMP_Text panelTitle = dim.Find("Panel/Title")?.GetComponent<TMP_Text>();
            TMP_Text recordLabel = dim.Find("Panel/RecordLabel")?.GetComponent<TMP_Text>();

            Transform old = dim.Find("RouteIntro");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // 판 (화면 전체)
            RectTransform intro = Make("RouteIntro", dim);
            intro.anchorMin = Vector2.zero; intro.anchorMax = Vector2.one;
            intro.offsetMin = intro.offsetMax = Vector2.zero;
            intro.SetAsLastSibling();
            var cg = intro.gameObject.AddComponent<CanvasGroup>();
            cg.interactable = false; cg.blocksRaycasts = false;
            var comp = intro.gameObject.AddComponent<GameOverRouteIntro>();

            // 칸 줄
            RectTransform row = Make("Row", intro);
            Center(row, new Vector2(0f, 40f), new Vector2(1000f, 22f));
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10f; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var fit = row.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            row.gameObject.AddComponent<CanvasGroup>();

            // 칸 견본
            RectTransform cell = Make("Cell", row);
            cell.sizeDelta = new Vector2(64f, 22f);
            var edge = cell.gameObject.AddComponent<Image>();
            edge.color = new Color32(0x8E, 0x87, 0x80, 0xFF); edge.raycastTarget = false;
            var le = cell.gameObject.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = 64f; le.minHeight = le.preferredHeight = 22f;
            RectTransform fill = Make("Fill", cell);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(2f, 2f); fill.offsetMax = new Vector2(-2f, -2f);
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = new Color32(0x07, 0x06, 0x05, 0xFF); fillImg.raycastTarget = false;
            cell.gameObject.SetActive(false);

            // 여기서 멈춤
            RectTransform label = Make("StopLabel", intro);
            Center(label, new Vector2(0f, -8f), new Vector2(320f, 40f));
            var lt = label.gameObject.AddComponent<TextMeshProUGUI>();
            if (recordLabel != null) lt.font = recordLabel.font;
            lt.text = "여기서 멈춤"; lt.fontSize = 24f; lt.alignment = TextAlignmentOptions.Center;
            lt.enableWordWrapping = false; lt.raycastTarget = false;
            lt.color = new Color32(0xD9, 0x60, 0x4C, 0xFF);

            // 큰 제목
            RectTransform tr = Make("Title", intro);
            Center(tr, new Vector2(0f, 170f), new Vector2(1700f, 180f));
            var tt = tr.gameObject.AddComponent<TextMeshProUGUI>();
            if (panelTitle != null) tt.font = panelTitle.font;
            tt.text = "GAME OVER"; tt.fontSize = 140f; tt.characterSpacing = 20f;
            tt.alignment = TextAlignmentOptions.Center; tt.enableWordWrapping = false; tt.raycastTarget = false;
            tt.color = new Color32(0xF1, 0xEB, 0xE0, 0xFF);

            comp.row = row; comp.cellTemplate = cell; comp.stopLabel = lt; comp.title = tt;

            var ui = root.GetComponent<GameOverUI>();
            if (ui != null) ui.routeIntro = comp;

            intro.gameObject.SetActive(false);   // 연출 때만 켜짐
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[게임오버 진행 칸] GameOverCanvas 프리팹에 RouteIntro 설치 — 프리팹 저장 됨");
            return true;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
