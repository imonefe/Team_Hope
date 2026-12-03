using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [2026-12-02] SampleScene 에 한 번만 적용하는 수정 (씬 파일은 유니티가 켜진 동안 직접 고치지 않으므로 에디터 스크립트로)
///  1. 화면비 고정 여백(AspectRatioEnforcer.letterboxColor) 빨강 → 검정
///  2. 인벤토리 제목 글: status → STATUS, keyword → KEYWORD, inventory → MODULE
///  3. 플레이어 스킬 칸: 0번(A) 홀로 분신 · 1번(S) 검 난무 → 0번(A) 검 난무(무기 스킬) · 1번(S) 홀로 분신
///     (CharacterSkills 설계: 0번 = 무기 스킬 [A] / 1번 = 일반 스킬 [S]. 튜토리얼 안내 '무기 스킬은 A' 와도 맞춤)
///  4. [2026-12-02 밤] 모듈 교체 창 조작 안내(SwapKeyHints · ConfirmKeyHints)에 [F] 결정 칸 추가 — 실제로 F 도 결정인데 Space 만 보였음
///  5. [2026-12-02 밤] 인벤토리 KEYWORD 제목 글꼴을 STATUS 제목과 같게 (KEYWORD 만 다른 글꼴이었음)
///  7. [2026-12-03 01:20] 서브 키워드: 메인 5칸 한 줄(0.9배) + 그 아래 '서브 키워드' 글 + 서브 3칸(잔상 · 연격 · 과부하, 0.55배) 가운데 정렬 — 6번을 덮어씀
///  6. [2026-12-03] 키워드 개편: 인벤토리 키워드 판(InventoryKeywordGrid) 4×2 → 위 3칸(과열 · 균열 · 사냥) · 아래 2칸(강탈 · 정지) 가운데 정렬, 잔상 · 연격 · 과부하 칸 끔
/// - SampleScene 이 열려 있을 때 한 번 자동 실행 → 씬 저장. 다시 하려면 메뉴 EventHorizon/12-02 씬 수정 다시 적용
/// </summary>
[InitializeOnLoad]
public static class Dec02SceneFix
{
    const string Key = "EH_Dec02SceneFix_v4";   // [2026-12-02 밤] 4·5번 추가로 v2 (1~3번은 이미 됐으면 건너뜀)
    const string ScenePath = "Assets/0.Scenes/SampleScene.unity";

    static Dec02SceneFix()
    {
        EditorApplication.delayCall += TryAuto;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += TryAuto;
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorPrefs.GetBool(Key, false)) return;
        Scene s = SceneManager.GetActiveScene();
        if (!s.IsValid() || s.path != ScenePath) return;
        if (Apply(s)) EditorPrefs.SetBool(Key, true);
    }

    [MenuItem("EventHorizon/12-02 씬 수정 다시 적용")]
    static void Menu()
    {
        Scene s = SceneManager.GetActiveScene();
        if (s.path != ScenePath) { Debug.LogWarning("[Dec02SceneFix] SampleScene 을 연 뒤 다시 눌러 주세요"); return; }
        Apply(s);
    }

    static bool Apply(Scene scene)
    {
        int letter = 0, texts = 0, skills = 0, fkeys = 0, fonts = 0, grids = 0;
        TMP_Text statusTitle = null, keywordTitle = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var ar in root.GetComponentsInChildren<AspectRatioEnforcer>(true))
            {
                if (ar.letterboxColor != Color.black) { Undo.RecordObject(ar, "letterbox"); ar.letterboxColor = Color.black; EditorUtility.SetDirty(ar); letter++; }
            }
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                string v = t.text != null ? t.text.Trim() : "";
                string nv = v == "status" ? "STATUS" : v == "keyword" ? "KEYWORD" : v == "inventory" ? "MODULE" : null;
                if (nv == null) continue;
                Undo.RecordObject(t, "inventory title"); t.text = nv; EditorUtility.SetDirty(t); texts++;
            }
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                string v = t.text != null ? t.text.Trim() : "";
                if (v == "STATUS") statusTitle = t;
                else if (v == "KEYWORD") keywordTitle = t;
            }
            foreach (var r in root.GetComponentsInChildren<RectTransform>(true))
                if (r.name == "SwapKeyHints" || r.name == "ConfirmKeyHints") fkeys += AddFKey(r);
            foreach (var g in root.GetComponentsInChildren<InventoryKeywordGrid>(true)) grids += LayoutKeywordGridSub(g);   // [2026-12-03] 7번 (6번 대신)
            foreach (var cs in root.GetComponentsInChildren<CharacterSkills>(true))
            {
                if (cs.skillSlots == null || cs.skillSlots.Length < 2) continue;
                var a = cs.skillSlots[0]; var b = cs.skillSlots[1];
                if (a == null || b == null) continue;
                if (!a.name.Contains("HoloClone") || !b.name.Contains("SwordFlurry")) continue;
                Undo.RecordObject(cs, "skill swap");
                cs.skillSlots[0] = b; cs.skillSlots[1] = a;
                EditorUtility.SetDirty(cs); skills++;
            }
        }
        // 5. KEYWORD 제목 글꼴 = STATUS 제목 글꼴
        if (statusTitle != null && keywordTitle != null && keywordTitle.font != statusTitle.font)
        {
            Undo.RecordObject(keywordTitle, "keyword font");
            keywordTitle.font = statusTitle.font;
            keywordTitle.fontSharedMaterial = statusTitle.fontSharedMaterial;
            keywordTitle.fontStyle = statusTitle.fontStyle;
            keywordTitle.characterSpacing = statusTitle.characterSpacing;
            EditorUtility.SetDirty(keywordTitle); fonts++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Dec02SceneFix] 여백 검정 {letter} · 인벤토리 제목 {texts} · 스킬 칸 교체 {skills} · [F] 칸 {fkeys} · KEYWORD 글꼴 {fonts} · 키워드 판 {grids} — 씬 저장 {(saved ? "됨" : "실패")}");
        return saved;
    }

    // 4. Key_Space 칸을 복제해 바로 오른쪽에 [F] 칸을 끼우고, 뒤 칸들과 판 폭을 그만큼 밀어 줌 (이미 있으면 건너뜀)
    static int AddFKey(RectTransform panel)
    {
        if (panel.Find("Key_F") != null) return 0;
        var space = panel.Find("Key_Space") as RectTransform;
        if (space == null) return 0;
        const float keyW = 34f, gap = 6f;
        float shift = keyW + gap;
        float startX = space.anchoredPosition.x;
        foreach (RectTransform c in panel)
        {
            if (c == space || c.anchoredPosition.x <= startX) continue;
            Undo.RecordObject(c, "F key shift");
            c.anchoredPosition += new Vector2(shift, 0f);
        }
        var f = (GameObject)Object.Instantiate(space.gameObject, panel);
        Undo.RegisterCreatedObjectUndo(f, "F key");
        f.name = "Key_F";
        f.transform.SetSiblingIndex(space.GetSiblingIndex() + 1);
        var fr = (RectTransform)f.transform;
        fr.sizeDelta = new Vector2(keyW, space.sizeDelta.y);
        fr.anchoredPosition = new Vector2(startX + space.sizeDelta.x + gap, space.anchoredPosition.y);
        var txt = f.GetComponentInChildren<TMP_Text>(true);
        if (txt != null) txt.text = "F";
        Undo.RecordObject(panel, "F key panel");
        panel.sizeDelta += new Vector2(shift, 0f);
        EditorUtility.SetDirty(panel);
        return 1;
    }

    // 6. 키워드 판: 남은 키워드 5칸을 위 3 · 아래 2 로 가운데 정렬 (칸 크기 · 간격 · 위아래 높이는 지금 값 그대로)
    static int LayoutKeywordGrid(InventoryKeywordGrid g)
    {
        if (g.cells == null || g.cells.Length < 8) return 0;
        var panel = g.cells[0] != null ? g.cells[0].parent as RectTransform : null;
        if (panel == null) return 0;
        var c0 = g.cells[0]; var c1 = g.cells[1]; var c4 = g.cells[4];
        if (c0 == null || c1 == null || c4 == null) return 0;
        float w = c0.sizeDelta.x, step = c1.anchoredPosition.x - c0.anchoredPosition.x;   // 125 + 14
        float gap = step - w;
        float topY = c0.anchoredPosition.y, botY = c4.anchoredPosition.y;
        float pw = panel.rect.width > 1f ? panel.rect.width : panel.sizeDelta.x;
        float x3 = (pw - (3 * w + 2 * gap)) * 0.5f, x2 = (pw - (2 * w + gap)) * 0.5f;
        var top = new[] { AugmentKeyword.Overheat, AugmentKeyword.Fracture, AugmentKeyword.Execute };
        var bot = new[] { AugmentKeyword.Plunder, AugmentKeyword.Stasis };
        for (int i = 0; i < 3; i++) Place(g.cells[(int)top[i]], new Vector2(x3 + i * step, topY));
        for (int i = 0; i < 2; i++) Place(g.cells[(int)bot[i]], new Vector2(x2 + i * step, botY));
        for (int k = 0; k < 8; k++)
            if (g.cells[k] != null && AugmentRules.IsRetired((AugmentKeyword)k) && g.cells[k].gameObject.activeSelf)
            { Undo.RecordObject(g.cells[k].gameObject, "retire"); g.cells[k].gameObject.SetActive(false); }
        var exec = g.cells[(int)AugmentKeyword.Execute];
        if (exec != null && exec.name.Contains("처형")) { Undo.RecordObject(exec.gameObject, "rename"); exec.name = "Keyword_사냥"; }
        EditorUtility.SetDirty(g);
        return 1;
    }

    static void Place(RectTransform r, Vector2 p)
    {
        if (r == null) return;
        Undo.RecordObject(r, "keyword layout");
        r.anchoredPosition = p;
        EditorUtility.SetDirty(r);
    }

    // 7. 메인 5칸 한 줄 + 서브 3칸 작은 줄
    static int LayoutKeywordGridSub(InventoryKeywordGrid g)
    {
        if (g.cells == null || g.cells.Length < 8 || g.cells[0] == null) return 0;
        var panel = g.cells[0].parent as RectTransform;
        if (panel == null) return 0;
        float pw = panel.rect.width > 1f ? panel.rect.width : panel.sizeDelta.x;
        float w = g.cells[0].sizeDelta.x, h = g.cells[0].sizeDelta.y;   // 125 × 186 (배율 1 기준)
        const float mainScale = 0.9f, subScale = 0.55f, mainGap = 8f, subGap = 24f;
        float topY = -84f;
        var mains = new[] { AugmentKeyword.Overheat, AugmentKeyword.Fracture, AugmentKeyword.Execute, AugmentKeyword.Plunder, AugmentKeyword.Stasis };
        float mw = w * mainScale, mh = h * mainScale;
        float x0 = (pw - (5 * mw + 4 * mainGap)) * 0.5f;
        for (int i = 0; i < 5; i++) Put(g.cells[(int)mains[i]], new Vector2(x0 + i * (mw + mainGap), topY), mainScale);
        float subTop = topY - mh - 40f;
        float sw = w * subScale;
        float sx0 = (pw - (3 * sw + 2 * subGap)) * 0.5f;
        for (int i = 0; i < 3; i++) Put(g.cells[(int)AugmentRules.Subs[i]], new Vector2(sx0 + i * (sw + subGap), subTop), subScale);
        // '서브 키워드' 머리글 (메인 칸 이름 글을 복제해 작고 회색으로)
        if (panel.Find("SubHeader") == null)
        {
            var src = g.cells[0].Find("Label");
            if (src != null)
            {
                var hdr = Object.Instantiate(src.gameObject, panel);
                Undo.RegisterCreatedObjectUndo(hdr, "sub header");
                hdr.name = "SubHeader";
                var r = (RectTransform)hdr.transform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0.5f, 1f);
                r.sizeDelta = new Vector2(pw, 26f);
                r.anchoredPosition = new Vector2(pw * 0.5f, subTop + 30f);
                r.localScale = Vector3.one;
                var tx = hdr.GetComponent<TMP_Text>();
                if (tx != null)
                {
                    tx.text = "서브 키워드"; tx.alignment = TextAlignmentOptions.Center;
                    tx.fontSize = Mathf.Max(12f, tx.fontSize * 0.7f); tx.color = new Color(0.44f, 0.41f, 0.37f, 1f);
                    tx.enableAutoSizing = false;
                }
            }
        }
        var exec = g.cells[(int)AugmentKeyword.Execute];
        if (exec != null && exec.name.Contains("처형")) { Undo.RecordObject(exec.gameObject, "rename"); exec.name = "Keyword_사냥"; }
        EditorUtility.SetDirty(g);
        return 1;
    }

    static void Put(RectTransform r, Vector2 p, float s)
    {
        if (r == null) return;
        Undo.RecordObject(r, "keyword layout"); Undo.RecordObject(r.gameObject, "keyword layout");
        r.gameObject.SetActive(true);
        r.anchoredPosition = p;
        r.localScale = new Vector3(s, s, 1f);
        EditorUtility.SetDirty(r);
    }
}
