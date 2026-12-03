using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [2026-12-03] 창 이름칸 분리 + 전투 화면 프로필 칸 스파인.
///
/// 예전 창 그림(Panel_Frame_Sharp)은 이름칸이 판에 붙어 있어, 창마다 이름칸 높이가 달라지고(9분할 배율 때문) 제목 글자와 맞지 않았다.
/// UI 원본 PSD 에서 레이어를 따로 뽑은 그림으로 바꾼다.
///   - Panel_Frame_Plain : 이름칸 없는 판 (9분할 테두리 140 — 예전 그림과 같은 자리)
///   - Panel_NameBar     : 이름칸 (위는 투명, 아래로 갈수록 밝음. 원본 레이어 불투명도 18% 는 Image 색의 투명도로 줌)
///   - Profile_BG / Profile_Frame : 프로필 칸 배경(마름모) · 테두리
///
/// 하는 일
///   1) 예전 창 그림을 쓰는 Image 를 전부 이름칸 없는 판으로 바꿈 (SampleScene 인벤토리 + 프리팹 4개)
///   2) 창마다 'NameBar' 오브젝트를 판 안쪽 위 가장자리에 붙임. 높이는 그 창의 제목 글자에 맞춤
///   3) 제목 글자: 이름칸 안 세로 가운데, 줄바꿈 없음, 길면 넘치지 않고 작아짐
///   4) battle Canvas/Profile: 배경(마름모로 잘라내기) > 헤네시 스파인(대화창 것 복사) > 테두리
///
/// 유니티가 켜질 때 한 번 자동 실행. 다시 적용: 메뉴 EventHorizon ▸ 이름칸 분리 + 프로필 스파인 다시 적용
/// 값(이름칸 높이 · 스파인 크기와 위치)은 적용된 뒤 인스펙터에서 바로 고쳐도 된다. 다시 적용하면 아래 값으로 되돌아간다.
/// </summary>
[InitializeOnLoad]
public static class PanelNameBarSetup
{
    const string Key = "EH_PanelNameBar_v1";

    const string Hud = "Assets/4. Art/Textures/UI/HUD/";
    const string OldFramePath = Hud + "Panel_Frame_Sharp.png";
    const string FramePath = Hud + "Panel_Frame_Plain.png";
    const string BarPath = Hud + "Panel_NameBar.png";
    const string ProfileBgPath = Hud + "Profile_BG.png";
    const string ProfileFramePath = Hud + "Profile_Frame.png";

    const string ScenePath = "Assets/0.Scenes/SampleScene.unity";
    const string GameOverPath = "Assets/1.Prefab/UI/Canvas/GameOverCanvas.prefab";
    const string ItemSwapPath = "Assets/1.Prefab/UI/Canvas/교체/Resources/ItemSwapCanvas.prefab";
    const string ShopPath = "Assets/1.Prefab/UI/Canvas/상점/ShopCanvas_Base.prefab";
    const string StatUpPath = "Assets/1.Prefab/UI/Canvas/상점/StatUpgradeCanvas.prefab";
    const string DialoguePath = "Assets/1.Prefab/UI/Canvas/대화/대화창_기본.prefab";

    // 판 그림(Panel_Frame_Plain 1611×1932)에서 잰 값 — 그림 가장자리에서 테두리 선 안쪽까지 (그림 픽셀)
    const float InsetLeft = 132f, InsetRight = 119f, InsetTop = 116f;
    // 이름칸 원본 레이어 불투명도 (46/255)
    const float BarAlpha = 46f / 255f;

    // 이름칸 높이 (화면 단위, 1920×1080 기준)
    const float BarInventory = 40f;   // STATUS · KEYWORD · MODULE (제목 24)
    const float BarSwap = 36f;        // 교체 안내 4개 (제목 18~20)
    const float BarGameOver = 106f;   // 게임오버 (제목 60) — 구분선까지

    // 프로필 칸 스파인 (프로필 칸 230 기준. 칸 크기가 다르면 비율로 따라감)
    const float SpineScale = 0.134f;
    static readonly Vector2 SpinePos = new Vector2(3f, -586f);

    static Sprite oldFrame, frame, bar, profileBg, profileFrame;
    static readonly List<string> report = new List<string>();

    static PanelNameBarSetup()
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

    [MenuItem("EventHorizon/이름칸 분리 + 프로필 스파인 다시 적용")]
    static void Menu() { Apply(); }

    static bool Apply()
    {
        if (EditorApplication.isPlaying) return false;
        oldFrame = AssetDatabase.LoadAssetAtPath<Sprite>(OldFramePath);
        frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        bar = AssetDatabase.LoadAssetAtPath<Sprite>(BarPath);
        profileBg = AssetDatabase.LoadAssetAtPath<Sprite>(ProfileBgPath);
        profileFrame = AssetDatabase.LoadAssetAtPath<Sprite>(ProfileFramePath);
        if (frame == null || bar == null || profileBg == null || profileFrame == null)
        {
            Debug.LogWarning("[이름칸] 새 그림 4장을 아직 못 찾음 (가져오기가 끝난 뒤 다시 실행됨): " + Hud);
            return false;
        }
        report.Clear();

        bool ok = true;
        ok &= DoPrefab(GameOverPath, DoGameOver);
        ok &= DoPrefab(ItemSwapPath, root => DoLayoutWindow(root, "Panel/Window", "Title", true));
        ok &= DoPrefab(ShopPath, root => DoLayoutWindow(root, "Window", "HeaderRow", false));
        ok &= DoPrefab(StatUpPath, root => DoLayoutWindow(root, "Window", "HeaderRow", false));
        ok &= DoScene();

        Debug.Log("[이름칸] " + (ok ? "적용 끝" : "일부만 적용됨 (위 경고 확인)") + " — " + string.Join(" / ", report));
        return ok;
    }

    // ───────────────────────── 공통 ─────────────────────────

    static int SwapFrames(Transform root)
    {
        int n = 0;
        foreach (var img in root.GetComponentsInChildren<Image>(true))
        {
            if (oldFrame == null || img.sprite != oldFrame) continue;
            img.sprite = frame;
            EditorUtility.SetDirty(img);
            n++;
        }
        return n;
    }

    /// <summary>판 그림(Image)의 자식으로 이름칸을 만들거나 찾아서, 판 안쪽 위 가장자리에 붙인다.</summary>
    static RectTransform EnsureBar(Image frameImage, float height, bool ignoreLayout)
    {
        var frameRt = frameImage.rectTransform;
        var rt = frameRt.Find("NameBar") as RectTransform;
        if (rt == null)
        {
            var go = new GameObject("NameBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = frameRt.gameObject.layer;
            rt = (RectTransform)go.transform;
            rt.SetParent(frameRt, false);
        }
        rt.SetAsFirstSibling();   // 판 바로 위, 다른 내용보다 뒤

        // 9분할 테두리는 '그림 픽셀 ÷ (그림 단위 배율 × Image 배율)' 만큼의 화면 단위로 그려진다
        Sprite s = frameImage.sprite != null ? frameImage.sprite : frame;
        float mul = Mathf.Max(0.01f, (s.pixelsPerUnit / 100f) * frameImage.pixelsPerUnitMultiplier);
        float left = InsetLeft / mul, right = InsetRight / mul, top = InsetTop / mul;

        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, -top - height);
        rt.offsetMax = new Vector2(-right, -top);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;

        var img = rt.GetComponent<Image>();
        img.sprite = bar;
        img.type = Image.Type.Simple;
        img.preserveAspect = false;
        img.color = new Color(1f, 1f, 1f, BarAlpha);
        img.raycastTarget = false;

        if (ignoreLayout)
        {
            var le = rt.GetComponent<LayoutElement>();
            if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }
        EditorUtility.SetDirty(rt.gameObject);
        return rt;
    }

    /// <summary>제목 글자가 칸을 넘치지 않게: 줄바꿈 없음 · 세로 가운데 · 길면 작아짐 (지금 크기가 최대)</summary>
    static void FitTitle(TMP_Text t)
    {
        if (t == null) return;
        float size = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.verticalAlignment = VerticalAlignmentOptions.Middle;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = Mathf.Max(10f, Mathf.Round(size * 0.55f));
        t.fontSize = size;
        EditorUtility.SetDirty(t);
    }

    /// <summary>제목을 이름칸 안으로 옮기고 칸에 꽉 채운다 (좌우 여백만 남김). 가로 정렬은 원래대로.</summary>
    static void PutTitleInBar(TMP_Text t, RectTransform barRt, float padLeft, float padRight)
    {
        if (t == null || barRt == null) return;
        var rt = t.rectTransform;
        if (rt.parent != barRt) rt.SetParent(barRt, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padLeft, 0f);
        rt.offsetMax = new Vector2(-padRight, 0f);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        t.margin = Vector4.zero;
        FitTitle(t);
        EditorUtility.SetDirty(rt);
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }

    static bool DoPrefab(string path, System.Func<GameObject, bool> work)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[이름칸] 프리팹 없음: " + path); return false; }
        var root = PrefabUtility.LoadPrefabContents(path);
        bool ok = false;
        try
        {
            ok = work(root);
            if (ok) PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return ok;
    }

    // ───────────────────────── 프리팹 ─────────────────────────

    // 게임오버: Panel 이 판. 제목(GAME OVER)을 이름칸 안으로. 왼쪽 정렬 유지, 아래 기록 줄(x 166)과 글자 시작 줄을 맞춤
    static bool DoGameOver(GameObject root)
    {
        var panel = root.transform.Find("DimBackground/Panel");
        var img = panel != null ? panel.GetComponent<Image>() : null;
        if (img == null) { Debug.LogWarning("[이름칸] 게임오버: DimBackground/Panel 을 못 찾음"); return false; }
        SwapFrames(root.transform);
        var barRt = EnsureBar(img, BarGameOver, false);
        var title = panel.Find("Title") ?? barRt.Find("Title");
        if (title != null) PutTitleInBar(title.GetComponent<TMP_Text>(), barRt, 34f, 34f);
        report.Add("게임오버 " + (title != null ? "제목 포함" : "제목 못 찾음"));
        return true;
    }

    // 상점 · 모듈 강화 · 모듈 가득 참 교체 창: Window 가 판이고 안쪽이 자동 배치(세로 줄 세우기)라 제목 줄은 그대로 두고,
    // 이름칸을 그 뒤에 깐다. 높이 = 판 안쪽 위 ~ 제목 줄 아래 (centerOnHeader: 제목 줄 아래 간격의 절반까지 / 아니면 다음 줄(머리줄 선)까지)
    static bool DoLayoutWindow(GameObject root, string windowPath, string headerName, bool centerOnHeader)
    {
        var window = root.transform.Find(windowPath);
        var img = window != null ? window.GetComponent<Image>() : null;
        var vlg = window != null ? window.GetComponent<VerticalLayoutGroup>() : null;
        if (img == null || vlg == null) { Debug.LogWarning("[이름칸] " + root.name + ": " + windowPath + " (판 · 세로 줄 세우기)를 못 찾음"); return false; }
        SwapFrames(root.transform);

        var header = window.Find(headerName);
        var le = header != null ? header.GetComponent<LayoutElement>() : null;
        float headerH = le != null && le.preferredHeight > 0f ? le.preferredHeight : 62f;
        Sprite s = img.sprite != null ? img.sprite : frame;
        float mul = Mathf.Max(0.01f, (s.pixelsPerUnit / 100f) * img.pixelsPerUnitMultiplier);
        float top = InsetTop / mul;
        float bottom = vlg.padding.top + headerH + (centerOnHeader ? vlg.spacing * 0.5f : vlg.spacing);
        float height = Mathf.Max(20f, bottom - top);
        EnsureBar(img, height, true);

        // 제목 글자: 자리는 자동 배치 그대로, 넘치지 않게만
        TMP_Text title = header != null ? header.GetComponent<TMP_Text>() : null;
        if (title == null && header != null) { var tt = header.Find("Title"); if (tt != null) title = tt.GetComponent<TMP_Text>(); }
        if (title != null)
        {
            var keepV = title.verticalAlignment;
            FitTitle(title);
            if (!centerOnHeader) title.verticalAlignment = keepV;   // 머리줄(제목 + 재화)은 줄 세우기가 가운데를 맞추므로 원래 값 유지
        }
        report.Add(root.name + " 이름칸 " + height.ToString("0.#"));
        return true;
    }

    // ───────────────────────── SampleScene ─────────────────────────

    static bool DoScene()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false, wasDirty = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedHere = true;
        }
        else wasDirty = scene.isDirty;

        bool ok = true;
        Transform canvers = null;
        foreach (var go in scene.GetRootGameObjects())
        {
            if (go.name == "Canvers") canvers = go.transform;
            SwapFrames(go.transform);
        }
        if (canvers == null) { Debug.LogWarning("[이름칸] SampleScene 에서 Canvers 를 못 찾음"); ok = false; }
        else
        {
            var inv = canvers.Find("InventoryPanel");
            if (inv == null) { Debug.LogWarning("[이름칸] InventoryPanel 을 못 찾음"); ok = false; }
            else
            {
                int n = 0;
                n += ScenePanel(inv, "InventoryTab", "HeadText", BarInventory);
                n += ScenePanel(inv, "StatusPanel", "status", BarInventory);
                n += ScenePanel(inv, "KeywordPanel", "HeadText", BarInventory);
                n += ScenePanel(inv, "SwapInfo/NewPanel", "HeadText", BarSwap);
                n += ScenePanel(inv, "SwapInfo/OutPanel", "HeadText", BarSwap);
                n += ScenePanel(inv, "SwapConfirm/OldCard", "HeadText", BarSwap);
                n += ScenePanel(inv, "SwapConfirm/NewCard", "HeadText", BarSwap);
                report.Add("인벤토리 창 " + n + "/7");
                if (n < 7) ok = false;
            }
            ok &= DoProfile(canvers);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (openedHere)
        {
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
        }
        else if (!wasDirty) EditorSceneManager.SaveScene(scene);
        else Debug.Log("[이름칸] SampleScene 에 저장 안 된 수정이 있어 바꿔만 두었습니다. Ctrl+S 로 저장해 주세요.");
        return ok;
    }

    // 인벤토리 쪽 창: 판 그림은 <창>/Back/Art, 제목은 <창>/<titleName>
    static int ScenePanel(Transform inv, string panelPath, string titleName, float height)
    {
        var panel = inv.Find(panelPath);
        var art = panel != null ? panel.Find("Back/Art") : null;
        var img = art != null ? art.GetComponent<Image>() : null;
        if (img == null) { Debug.LogWarning("[이름칸] " + panelPath + "/Back/Art 를 못 찾음"); return 0; }
        var barRt = EnsureBar(img, height, false);
        var title = panel.Find(titleName) ?? barRt.Find(titleName);
        if (title == null) { Debug.LogWarning("[이름칸] " + panelPath + " 제목(" + titleName + ")을 못 찾음"); return 0; }
        PutTitleInBar(title.GetComponent<TMP_Text>(), barRt, 12f, 12f);
        return 1;
    }

    // 전투 화면 프로필 칸: 원래 그림(Profile01 — 테두리 · 배경 · 얼굴이 한 장)은 꺼 두고, 배경 > 스파인 > 테두리로 쌓는다
    static bool DoProfile(Transform canvers)
    {
        var profile = canvers.Find("battle Canvas/Profile") as RectTransform;
        if (profile == null) { Debug.LogWarning("[이름칸] battle Canvas/Profile 을 못 찾음"); return false; }
        float k = profile.rect.width / 468f;   // 원본 그림 468 픽셀 = 칸 너비

        var rootImg = profile.GetComponent<Image>();
        if (rootImg != null) { rootImg.enabled = false; EditorUtility.SetDirty(rootImg); }

        // 배경 (마름모) — 이 모양대로 안쪽 스파인을 잘라낸다
        var bg = Child(profile, "BG");
        bg.SetSiblingIndex(0);
        Center(bg, new Vector2(458f * k, 459f * k), new Vector2(0f, -0.5f * k));
        var bgImg = bg.GetComponent<Image>();
        bgImg.sprite = profileBg; bgImg.color = Color.white; bgImg.raycastTarget = false; bgImg.type = Image.Type.Simple;
        var mask = bg.GetComponent<Mask>();
        if (mask == null) mask = bg.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        // 스파인 — 대화창의 헤네시 초상(SpinePortrait)을 그대로 복사해 쓴다
        var spine = bg.Find("SpinePortrait") as RectTransform;
        bool spineOk = true;
        if (spine == null)
        {
            var dlg = AssetDatabase.LoadAssetAtPath<GameObject>(DialoguePath);
            var src = dlg != null ? FindDeep(dlg.transform, "SpinePortrait") : null;
            if (src == null) { Debug.LogWarning("[이름칸] 대화창 프리팹에서 SpinePortrait 를 못 찾아 프로필 스파인은 건너뜀"); spineOk = false; }
            else
            {
                var clone = Object.Instantiate(src.gameObject, bg);
                clone.name = "SpinePortrait";
                clone.layer = profile.gameObject.layer;
                // 대화창용 색 따라가기 부품은 여기서는 필요 없음 (원래 그림이 없음)
                foreach (var c in clone.GetComponents<MonoBehaviour>())
                    if (c != null && c.GetType().Name == "SpinePortraitTint") Object.DestroyImmediate(c);
                spine = (RectTransform)clone.transform;
            }
        }
        if (spine != null)
        {
            float r = profile.rect.width / 230f;
            spine.anchorMin = spine.anchorMax = spine.pivot = new Vector2(0.5f, 0.5f);
            spine.sizeDelta = new Vector2(10f, 10f);
            spine.anchoredPosition = SpinePos * r;
            spine.localScale = new Vector3(-SpineScale * r, SpineScale * r, 1f);   // 대화창처럼 좌우를 뒤집어 예전 프로필 그림과 같은 방향
            spine.localRotation = Quaternion.identity;
            var g = spine.GetComponent<Graphic>();
            if (g != null) { g.color = Color.white; g.raycastTarget = false; }
            EditorUtility.SetDirty(spine.gameObject);
        }

        // 테두리 — 맨 위, 잘라내기 밖
        var fr = Child(profile, "Frame");
        fr.SetAsLastSibling();
        Center(fr, new Vector2(464f * k, 466f * k), Vector2.zero);
        var frImg = fr.GetComponent<Image>();
        frImg.sprite = profileFrame; frImg.color = Color.white; frImg.raycastTarget = false; frImg.type = Image.Type.Simple;

        EditorUtility.SetDirty(profile.gameObject);
        report.Add("프로필 칸 " + (spineOk ? "스파인 포함" : "스파인 없음"));
        return spineOk;
    }

    static RectTransform Child(RectTransform parent, string name)
    {
        var rt = parent.Find(name) as RectTransform;
        if (rt != null) return rt;
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Center(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }
}
