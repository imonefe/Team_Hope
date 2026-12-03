using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [2026-12-03] 아침 피드백 중 씬 · 프리팹을 고치는 2건 (한 번 자동 실행, 다시 하려면 메뉴 EventHorizon/12-03 피드백 고침 다시 적용)
///  1) intro 씬 CreditPanel(만든 사람들): 배경이 살짝 투명해 새 빛줄기 배경 · 로고 · 메뉴가 비쳐 글자와 겹침 → 완전 불투명한 어두운 색
///  2) ShopRoom_1S.prefab: 상점 NPC 3명(ShopNpc_Item · ShopNpc_Skill · ShopNpc_StatUpgrade)에 그림이 없어 임시 흰 사각형만 보임
///     (어젯밤 팀원 새 배치를 가져올 때 NPC 그림 자식이 빠짐) → ShopRoom_2S 의 같은 NPC 에서 그림 자식(NPC_○○ · shop_OBJ_○)을 복사,
///     흰 사각형(부모 SpriteRenderer)은 끔. 부모 크기는 2S 와 같게 하고, 바닥 높이(상자 아래 끝)는 지금 1S 배치 그대로 유지
/// </summary>
[InitializeOnLoad]
public static class Dec03FeedbackFix
{
    const string Key = "EH_Dec03FeedbackFix_v1";
    const string IntroPath = "Assets/0.Scenes/intro.unity";
    const string Shop1 = "Assets/1.Prefab/Room/Shop/ShopRoom_1S.prefab";
    const string Shop2 = "Assets/1.Prefab/Room/Shop/ShopRoom_2S.prefab";
    static readonly string[] Npcs = { "ShopNpc_Item", "ShopNpc_Skill", "ShopNpc_StatUpgrade" };

    static Dec03FeedbackFix()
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

    [MenuItem("EventHorizon/12-03 피드백 고침 다시 적용 (만든 사람들 배경 · 1S 상점 NPC)")]
    static void Menu() { Apply(); }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }

    static bool Apply()
    {
        if (EditorApplication.isPlaying) return false;
        string a = FixCredits();
        string b = FixShop();
        Debug.Log("[12-03 피드백] " + a + " / " + b);
        return true;
    }

    static string FixCredits()
    {
        Scene scene = SceneManager.GetSceneByPath(IntroPath);
        bool openedHere = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(IntroPath, OpenSceneMode.Additive); openedHere = true; }
        if (!scene.IsValid()) return "intro 씬을 못 열었음";
        try
        {
            Transform panel = null;
            foreach (var go in scene.GetRootGameObjects()) { panel = FindDeep(go.transform, "CreditPanel"); if (panel != null) break; }
            if (panel == null) return "CreditPanel 없음";
            var img = panel.GetComponent<Image>();
            if (img == null) return "CreditPanel 에 Image 없음";
            Undo.RecordObject(img, "credit bg");
            img.color = new Color(0.024f, 0.02f, 0.016f, 1f);
            EditorUtility.SetDirty(img);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "만든 사람들 배경 불투명";
        }
        finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
    }

    static string FixShop()
    {
        GameObject s1 = PrefabUtility.LoadPrefabContents(Shop1);
        GameObject s2 = PrefabUtility.LoadPrefabContents(Shop2);
        try
        {
            if (s1 == null || s2 == null) return "상점 프리팹을 못 열었음";
            int done = 0, skipped = 0;
            foreach (string n in Npcs)
            {
                Transform to = FindDeep(s1.transform, n), from = FindDeep(s2.transform, n);
                if (to == null || from == null) continue;
                if (to.childCount > 0) { skipped++; continue; }   // 이미 그림이 있으면 건드리지 않음

                // 부모 크기를 2S 와 같게 (자식 그림 비율이 부모 크기에 맞춰져 있음), 상자 아래 끝(바닥)은 그대로
                float bottom = to.localPosition.y - to.localScale.y * 0.5f;
                to.localScale = from.localScale;
                to.localPosition = new Vector3(to.localPosition.x, bottom + to.localScale.y * 0.5f, to.localPosition.z);

                for (int i = 0; i < from.childCount; i++)
                {
                    Transform c = from.GetChild(i);
                    GameObject copy = Object.Instantiate(c.gameObject, to, false);
                    copy.name = c.name;
                    copy.transform.localPosition = c.localPosition;
                    copy.transform.localRotation = c.localRotation;
                    copy.transform.localScale = c.localScale;
                }
                var sr = to.GetComponent<SpriteRenderer>();
                var sr2 = from.GetComponent<SpriteRenderer>();
                if (sr != null) sr.enabled = sr2 != null ? sr2.enabled : false;   // 임시 흰 사각형 끔 (2S 와 같게)
                done++;
            }
            if (done > 0) PrefabUtility.SaveAsPrefabAsset(s1, Shop1);
            return "1S 상점 NPC 그림 " + done + "명 복사" + (skipped > 0 ? " (" + skipped + "명은 이미 있음)" : "");
        }
        finally
        {
            if (s1 != null) PrefabUtility.UnloadPrefabContents(s1);
            if (s2 != null) PrefabUtility.UnloadPrefabContents(s2);
        }
    }
}
