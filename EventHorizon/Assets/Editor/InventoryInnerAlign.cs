using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [2026-12-03] 인벤토리 판 안쪽 정렬 (SampleScene / InventoryPanel) — 아이콘 · 칸 · 줄 맞춤
///  STATUS
///   - 무기 칸 높이 150 → 164: 오른쪽 능력치 1~2줄(-84 ~ -248)과 위 · 아래 끝이 같게
///   - 무기 이름 줄 -246 → -260: 능력치 3줄 위 끝과 같게
///   - 스킬 칸: 왼쪽 끝을 무기 칸 왼쪽(40)에 맞춤 (가운데 x 80 → 72, 168 → 160), 이름 줄과 안 겹치게 y -330 → -344
///   - 재화 2줄(골드 · 조각): 능력치가 7개라 비어 있던 오른쪽 아래 칸(602, -348)으로 옮김 → 능력치 2 × 4 칸이 꽉 참
///     · 같은 칸 배경(능력치 칸 그림 그대로 복사, 새 그림 없음) CurrencyCell 추가, 글자 안쪽 여백 14 도 능력치와 같게
///  KEYWORD
///   - 제목(HeadText)이 가운데에서 150 오른쪽으로 치우쳐 있던 것 → 가운데
///   - 키워드 칸 8개의 아이콘이 칸 가운데에서 12.5 왼쪽으로 치우쳐 있던 것 → 이름 · 점과 같은 가운데 줄
///  판 크기
///   - 내용이 끝난 뒤 아래가 100 넘게 비어 있어서 STATUS · KEYWORD 높이 540 → 470
///   - 묶음 전체를 화면 세로 가운데로: RouteBar 405, InventoryTab 235, StatusPanel · KeywordPanel -190 (판 사이 틈 50 그대로, 위 · 아래 여백 115)
/// 씬은 유니티가 켜진 동안 손으로 고치지 않으므로 에디터 스크립트로. 한 번 자동 실행, 다시 하려면 메뉴 EventHorizon/인벤토리 판 안쪽 정렬
/// </summary>
[InitializeOnLoad]
public static class InventoryInnerAlign
{
    const string Key = "EH_InventoryInnerAlign_v2";
    const string ScenePath = "Assets/0.Scenes/SampleScene.unity";

    static InventoryInnerAlign()
    {
        EditorApplication.delayCall += TryAuto;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryAuto; };
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (EditorPrefs.GetBool(Key, false)) return;
        // 판 위치 스크립트(InventoryModuleTighten v3)가 먼저 끝난 뒤에
        if (!EditorPrefs.GetBool("EH_InventoryModuleTighten_v3", false)) { EditorApplication.delayCall += TryAuto; return; }
        if (Apply()) EditorPrefs.SetBool(Key, true);
    }

    [MenuItem("EventHorizon/인벤토리 판 안쪽 정렬")]
    static void Menu() { Apply(); }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }

    static RectTransform R(Transform parent, string name)
    {
        var t = parent != null ? parent.Find(name) : null;
        return t as RectTransform;
    }

    static void Pos(RectTransform rt, float x, float y)
    {
        if (rt == null) return;
        Undo.RecordObject(rt, "inventory align");
        rt.anchoredPosition = new Vector2(x, y);
        EditorUtility.SetDirty(rt);
    }

    static void Size(RectTransform rt, float w, float h)
    {
        if (rt == null) return;
        Undo.RecordObject(rt, "inventory align");
        rt.sizeDelta = new Vector2(w, h);
        EditorUtility.SetDirty(rt);
    }

    static bool Apply()
    {
        if (EditorApplication.isPlaying) return false;
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
        if (!scene.IsValid()) { Debug.LogWarning("[인벤토리 정렬] SampleScene 을 못 열었음"); return false; }
        try
        {
            Transform panel = null;
            foreach (var go in scene.GetRootGameObjects()) { panel = FindDeep(go.transform, "InventoryPanel"); if (panel != null) break; }
            if (panel == null) { Debug.LogWarning("[인벤토리 정렬] InventoryPanel 없음"); return false; }

            var tab = R(panel, "InventoryTab");
            var status = R(panel, "StatusPanel");
            var keyword = R(panel, "KeywordPanel");
            var route = R(panel, "RouteBar");
            if (tab == null || status == null || keyword == null) { Debug.LogWarning("[인벤토리 정렬] 판을 못 찾음"); return false; }

            // ── STATUS ──
            Size(R(status, "WeaponFrame"), 280f, 164f);
            Pos(R(status, "NameRow"), 40f, -260f);
            Pos(R(status, "Skill_1"), 72f, -344f);
            Pos(R(status, "Skill_2"), 160f, -344f);
            Pos(R(status, "Skill_3"), 248f, -344f);

            // 재화 → 비어 있던 능력치 8번째 자리
            var stat7 = R(status, "Stat_7");
            var cIcon = R(status, "CurrencyIcon");
            var cAmt = R(status, "CurrencyAmount");
            var sIcon = R(status, "ShardIcon");
            var sAmt = R(status, "ShardAmount");
            const float cellX = 602f, cellY = -348f;
            var oldCell = status.Find("CurrencyCell");
            if (oldCell != null) Object.DestroyImmediate(oldCell.gameObject);
            if (stat7 != null && cIcon != null)
            {
                var src = stat7.GetComponent<Image>();
                var cg = new GameObject("CurrencyCell", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var crt = cg.GetComponent<RectTransform>();
                crt.SetParent(status, false);
                crt.anchorMin = crt.anchorMax = new Vector2(0f, 1f);
                crt.pivot = new Vector2(0f, 1f);
                crt.anchoredPosition = new Vector2(cellX, cellY);
                crt.sizeDelta = stat7.sizeDelta;
                var img = cg.GetComponent<Image>();
                if (src != null)
                {
                    img.sprite = src.sprite; img.type = src.type; img.color = src.color; img.material = src.material;
                    img.pixelsPerUnitMultiplier = src.pixelsPerUnitMultiplier; img.fillCenter = src.fillCenter;
                }
                img.raycastTarget = false;
                // 아이콘 · 숫자 4개보다 먼저(뒤에) 그려지게 — 넷 중 가장 앞 순서 자리에 넣음 (v1 은 골드 숫자가 칸 배경에 가려졌음)
                int first = cIcon.GetSiblingIndex();
                if (cAmt != null) first = Mathf.Min(first, cAmt.GetSiblingIndex());
                if (sIcon != null) first = Mathf.Min(first, sIcon.GetSiblingIndex());
                if (sAmt != null) first = Mathf.Min(first, sAmt.GetSiblingIndex());
                crt.SetSiblingIndex(first);
            }
            Pos(cIcon, cellX + 14f, cellY - 7f);
            Pos(cAmt, cellX + 52f, cellY - 4f);
            Pos(sIcon, cellX + 14f, cellY - 41f);
            Pos(sAmt, cellX + 52f, cellY - 38f);
            if (cAmt != null) Size(cAmt, 152f, cAmt.sizeDelta.y);
            if (sAmt != null) Size(sAmt, 152f, sAmt.sizeDelta.y);

            // ── KEYWORD ──
            var head = R(keyword, "HeadText");
            if (head != null) Pos(head, 0f, head.anchoredPosition.y);
            int icons = 0;
            for (int i = 0; i < keyword.childCount; i++)
            {
                var c = keyword.GetChild(i);
                if (!c.name.StartsWith("Keyword_")) continue;
                var ic = R(c, "Icon");
                if (ic != null) { Pos(ic, 0f, ic.anchoredPosition.y); icons++; }
            }

            // ── 판 크기 · 위치 ──
            Size(status, status.sizeDelta.x, 470f);
            Size(keyword, keyword.sizeDelta.x, 470f);
            Pos(route, route != null ? route.anchoredPosition.x : 0f, 405f);
            Pos(tab, tab.anchoredPosition.x, 235f);
            Pos(status, status.anchoredPosition.x, -190f);
            Pos(keyword, keyword.anchoredPosition.x, -190f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[인벤토리 정렬] STATUS 무기 칸 · 이름 · 스킬 · 재화 칸 맞춤, KEYWORD 제목 가운데 · 아이콘 " + icons + "개 가운데, 아래 판 높이 470, 씬 저장 됨");
            return true;
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
