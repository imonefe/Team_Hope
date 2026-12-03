using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [2026-12-03] 타이틀(intro 씬)을 시안 T4 로 — 사선 빛줄기 배경 + 한/영 메뉴 + 마름모 선택 표시 + 메뉴 뒤 어둠
///  1) 배경: 셰이더 EventHorizon/TitleStreaks 재질(M_TitleStreaks)을 카메라 앞 큰 사각형 TitleStreaks 에 붙임
///  2) 메뉴 글자: 한글 위(크게) · 영어 아래(작게, 원래 꺼져 있던 Sub 를 켬)
///     START → 시작하기/START, SETTINGS → 설정/SETTINGS, CREDIT → 만든 사람들/CREDITS, Quit → 종료/QUIT GAME
///  3) 선택 표시(DECO): 막대 그림은 끄고(지우지 않음) 양옆 금색 마름모 DiamondL/R (흰 사각형 45도, 새 그림 없음)
///     가운데 정렬 메뉴라 글자 왼쪽 밀림 · 옆으로 펴지는 등장은 끄고 서서히 나타나게만
///  4) 메뉴 뒤 어둠: Menu 맨 뒤에 MenuShade (셰이더 EventHorizon/UISoftShade, 가장자리 부드러운 타원)
/// 씬은 유니티가 켜진 동안 손으로 고치지 않으므로 에디터 스크립트로. 한 번 자동 실행, 다시 하려면 메뉴 EventHorizon/타이틀 빛줄기 + 메뉴 다시 설치
/// </summary>
[InitializeOnLoad]
public static class TitleStreaksSetup
{
    const string Key = "EH_TitleStreaks_v1";
    const string ScenePath = "Assets/0.Scenes/intro.unity";
    const string MatDir = "Assets/4. Art/Materials/Title";
    const string BgMatPath = MatDir + "/M_TitleStreaks.mat";
    const string ShadeMatPath = MatDir + "/M_MenuShade.mat";
    const string BgName = "TitleStreaks";

    static readonly Color Gold = new Color(0.890f, 0.761f, 0.494f, 1f);      // #E3C27E
    static readonly Color SubGrey = new Color(0.549f, 0.510f, 0.451f, 1f);   // #8C8273

    static readonly Dictionary<string, string[]> Labels = new Dictionary<string, string[]>
    {
        { "START", new[] { "시작하기", "START" } },
        { "SETTINGS", new[] { "설정", "SETTINGS" } },
        { "CREDIT", new[] { "만든 사람들", "CREDITS" } },
        { "Quit", new[] { "종료", "QUIT GAME" } },
    };

    static TitleStreaksSetup()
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

    [MenuItem("EventHorizon/타이틀 빛줄기 + 메뉴 다시 설치")]
    static void Menu() { Apply(); }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }

    static Material MakeMat(string path, Shader sh)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        if (!AssetDatabase.IsValidFolder(MatDir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/4. Art/Materials")) AssetDatabase.CreateFolder("Assets/4. Art", "Materials");
            AssetDatabase.CreateFolder("Assets/4. Art/Materials", "Title");
        }
        m = new Material(sh);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static bool Apply()
    {
        if (EditorApplication.isPlaying) return false;
        Shader bgSh = Shader.Find("EventHorizon/TitleStreaks");
        Shader shadeSh = Shader.Find("EventHorizon/UISoftShade");
        if (bgSh == null || shadeSh == null) { Debug.LogWarning("[타이틀 빛줄기] 셰이더를 아직 못 찾음 (가져오기 중이면 메뉴로 다시)"); return false; }
        Material bgMat = MakeMat(BgMatPath, bgSh);
        Material shadeMat = MakeMat(ShadeMatPath, shadeSh);
        AssetDatabase.SaveAssets();

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
        if (!scene.IsValid()) { Debug.LogWarning("[타이틀 빛줄기] intro 씬을 못 열었음"); return false; }
        try
        {
            // ── 1) 배경 사각형 ──
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == BgName) Object.DestroyImmediate(go);
            Camera cam = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                cam = go.GetComponentInChildren<Camera>(true);
                if (cam != null) break;
            }
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = BgName;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            SceneManager.MoveGameObjectToScene(q, scene);
            Vector3 camPos = cam != null ? cam.transform.position : new Vector3(0f, 0f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            q.transform.SetPositionAndRotation(camPos + camRot * Vector3.forward * 50f, camRot);
            q.transform.localScale = new Vector3(400f, 400f, 1f);   // 화면 좌표로 그리므로 크게 덮기만 하면 됨
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = bgMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            q.transform.SetAsFirstSibling();

            // ── 2~4) 메뉴 ──
            Transform menu = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                var c = go.GetComponent<Canvas>();
                if (c == null) continue;
                menu = FindDeep(go.transform, "Menu");
                if (menu != null) break;
            }
            string menuReport = "Menu 못 찾음";
            if (menu != null) menuReport = SetupMenu(menu as RectTransform, shadeMat);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[타이틀 빛줄기] intro 씬에 설치 — 배경 " + BgMatPath + ", " + menuReport + ", 씬 저장 됨");
            return true;
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }

    static string SetupMenu(RectTransform menu, Material shadeMat)
    {
        int labels = 0;
        RectTransform startBtn = null;
        ButtonHighlightDeco anyDeco = null;

        foreach (var kv in Labels)
        {
            Transform b = menu.Find(kv.Key);
            if (b == null) continue;
            if (kv.Key == "START") startBtn = b as RectTransform;

            Transform tt = b.Find("Text (TMP)");
            var main = tt != null ? tt.GetComponent<TextMeshProUGUI>() : null;
            if (main != null)
            {
                main.text = kv.Value[0];
                main.fontSize = 36f;
                main.alignment = TextAlignmentOptions.Center;
                var mrt = main.rectTransform;
                mrt.anchoredPosition = new Vector2(0f, 12f);
                EditorUtility.SetDirty(main);

                Transform st = tt.Find("Sub");
                var sub = st != null ? st.GetComponent<TextMeshProUGUI>() : null;
                if (sub != null)
                {
                    st.gameObject.SetActive(true);
                    sub.text = kv.Value[1];
                    sub.fontSize = 15f;
                    sub.characterSpacing = 30f;
                    sub.alignment = TextAlignmentOptions.Center;
                    sub.color = SubGrey;
                    sub.raycastTarget = false;
                    var srt = sub.rectTransform;
                    srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
                    srt.pivot = new Vector2(0.5f, 0.5f);
                    srt.sizeDelta = new Vector2(420f, 30f);
                    srt.anchoredPosition = new Vector2(0f, -34f);
                    EditorUtility.SetDirty(sub);
                    EditorUtility.SetDirty(st.gameObject);
                }
                labels++;
            }

            var hd = b.GetComponent<ButtonHighlightDeco>();
            if (hd != null)
            {
                hd.textOffset = Vector2.zero;
                hd.startScale = Vector2.one;
                hd.startOffset = Vector2.zero;
                anyDeco = hd;
                EditorUtility.SetDirty(hd);
            }
        }

        // 선택 표시: 막대 그림 끄고 양옆 마름모
        string decoReport = "DECO 없음";
        RectTransform deco = anyDeco != null ? anyDeco.deco : (menu.Find("DECO") as RectTransform);
        if (deco != null)
        {
            var own = deco.GetComponent<Image>();
            if (own != null) { own.enabled = false; EditorUtility.SetDirty(own); }
            for (int i = 0; i < deco.childCount; i++)
            {
                var c = deco.GetChild(i);
                if (c.name == "DiamondL" || c.name == "DiamondR") continue;
                if (c.gameObject.activeSelf) { c.gameObject.SetActive(false); EditorUtility.SetDirty(c.gameObject); }
            }
            for (int s = 0; s < 2; s++)
            {
                string n = s == 0 ? "DiamondL" : "DiamondR";
                Transform old = deco.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var g = new GameObject(n, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rt = g.GetComponent<RectTransform>();
                rt.SetParent(deco, false);
                rt.sizeDelta = new Vector2(14f, 14f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var img = g.GetComponent<Image>();
                img.color = Gold;
                img.raycastTarget = false;
                // 시작 버튼 한글 줄 높이 양옆 (DECO 는 실행 중 선택된 버튼 높이로 세로만 따라감)
                if (startBtn != null)
                {
                    Vector2 local = startBtn.rect.center + new Vector2(s == 0 ? -170f : 170f, 12f);
                    rt.position = startBtn.TransformPoint(local);
                }
            }
            decoReport = "마름모 설치";
        }

        // 메뉴 뒤 어둠
        Transform oldShade = menu.Find("MenuShade");
        if (oldShade != null) Object.DestroyImmediate(oldShade.gameObject);
        var sg = new GameObject("MenuShade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var srt2 = sg.GetComponent<RectTransform>();
        srt2.SetParent(menu, false);
        srt2.anchorMin = srt2.anchorMax = new Vector2(0.5f, 0.5f);
        srt2.pivot = new Vector2(0.5f, 0.5f);
        srt2.anchoredPosition = Vector2.zero;
        srt2.sizeDelta = new Vector2(820f, 560f);
        srt2.SetAsFirstSibling();
        var simg = sg.GetComponent<Image>();
        simg.material = shadeMat;
        simg.color = new Color(0.024f, 0.016f, 0.008f, 0.88f);
        simg.raycastTarget = false;

        return "메뉴 글자 " + labels + "개 · " + decoReport + " · 메뉴 뒤 어둠";
    }
}
