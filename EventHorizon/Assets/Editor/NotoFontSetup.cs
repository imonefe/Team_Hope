using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// [2026-12-02] Noto Sans KR (Bold / Medium / Regular) 를 TMP 글꼴 에셋으로 만들고, 인트로 메뉴와 게임오버 화면에 입힌다.
/// - 유니티가 켜질 때 글꼴 에셋(Assets/Etc/Font/NotoSansKR-○○ SDF.asset)이 없으면 한 번 자동으로 실행된다.
/// - 다시 입히기: 메뉴 EventHorizon ▸ 글꼴 ▸ Noto Sans KR 만들고 인트로 · 게임오버에 입히기 (이미 입혀진 글자는 건너뜀)
/// - 글꼴 에셋의 줄 높이 · 기준선은 기존 KoPub 돋움과 같게 맞춘다 (Noto 원래 값은 줄 간격이 넓어 배치가 아래로 밀린다).
/// - 입힌 뒤에는 인스펙터에서 글꼴을 자유롭게 바꿔도 된다 (메뉴를 다시 누르지 않는 한 유지).
/// </summary>
[InitializeOnLoad]
public static class NotoFontSetup
{
    const string FontDir = "Assets/Etc/Font/";
    const string IntroScene = "Assets/0.Scenes/intro.unity";
    const string GameOverPrefab = "Assets/1.Prefab/UI/Canvas/GameOverCanvas.prefab";
    static readonly string[] Weights = { "Bold", "Medium", "Regular" };

    // 게임오버 화면: 어떤 글자에 어떤 굵기를 쓸지 (오브젝트 이름 기준)
    static readonly HashSet<string> GameOverBold = new HashSet<string> { "Title", "Text", "StatsLabel", "AugmentHeaderText", "SubtitleText", "RecordLabel" };
    static readonly HashSet<string> GameOverMedium = new HashSet<string> { "BossesKilledText", "AugmentCountText", "CurrencyText", "EnemiesKilledText", "StageText", "PlayTimeText" };
    static readonly HashSet<string> GameOverRegular = new HashSet<string> { "KeywordLineText", "StatsText", "Stars" };

    static string TtfPath(string weight) { return FontDir + "NotoSansKR-" + weight + ".ttf"; }
    static string AssetPath(string weight) { return FontDir + "NotoSansKR-" + weight + " SDF.asset"; }

    static NotoFontSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            bool anyMissing = false;
            foreach (string w in Weights)
            {
                if (AssetDatabase.LoadAssetAtPath<Font>(TtfPath(w)) == null) return;                     // 글꼴 파일이 아직 없으면 아무것도 하지 않음
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath(w)) == null) anyMissing = true;
            }
            if (anyMissing) Run();
        };
    }

    [MenuItem("EventHorizon/글꼴/Noto Sans KR 만들고 인트로 · 게임오버에 입히기")]
    static void Run()
    {
        var fonts = new Dictionary<string, TMP_FontAsset>();
        foreach (string w in Weights)
        {
            TMP_FontAsset fa = GetOrCreate(w);
            if (fa == null)
            {
                Debug.LogError("[NotoFontSetup] 글꼴 에셋을 만들지 못함: " + TtfPath(w) + " (파일이 있는지, 가져오기 설정의 Include Font Data 가 켜져 있는지 확인)");
                return;
            }
            fonts[w] = fa;
        }
        AssetDatabase.SaveAssets();

        int intro = ApplyIntro(fonts["Bold"]);
        int over = ApplyGameOver(fonts);
        Debug.Log("[NotoFontSetup] 완료 — 인트로 메뉴 " + intro + "개, 게임오버 " + over + "개 글자의 글꼴을 Noto Sans KR 로 바꿈");
    }

    static TMP_FontAsset GetOrCreate(string weight)
    {
        TMP_FontAsset fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath(weight));
        if (fa != null) return fa;

        Font font = AssetDatabase.LoadAssetAtPath<Font>(TtfPath(weight));
        if (font == null) return null;

        // 기존 글꼴 에셋(KoPub 돋움)과 같은 설정: 64pt · 여백 7 · SDF · 2048×2048 · 필요한 글자를 그때그때 채우는 방식
        fa = TMP_FontAsset.CreateFontAsset(font, 64, 7, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
        if (fa == null) return null;

        string assetName = "NotoSansKR-" + weight + " SDF";
        fa.name = assetName;
        AssetDatabase.CreateAsset(fa, AssetPath(weight));

        if (fa.material != null)
        {
            fa.material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
        }
        if (fa.atlasTexture != null)
        {
            fa.atlasTexture.name = assetName + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
        }

        // 줄 높이 · 기준선을 KoPub 돋움과 같은 비율로 (글자 크기 1 기준: 위 0.88, 아래 -0.24, 줄 높이 1.25)
        var so = new SerializedObject(fa);
        SerializedProperty pt = so.FindProperty("m_FaceInfo.m_PointSize");
        float size = 64f;
        if (pt != null)
        {
            float v = pt.propertyType == SerializedPropertyType.Integer ? pt.intValue : pt.floatValue;
            if (v > 0f) size = v;
        }
        SetFloat(so, "m_FaceInfo.m_AscentLine", 0.88f * size);
        SetFloat(so, "m_FaceInfo.m_DescentLine", -0.24f * size);
        SetFloat(so, "m_FaceInfo.m_LineHeight", 1.25f * size);
        SerializedProperty clear = so.FindProperty("m_ClearDynamicDataOnBuild");     // 빌드할 때 에디터에서 쌓인 글자 그림을 비움 (기존 글꼴과 같게)
        if (clear != null) clear.boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(fa);
        return fa;
    }

    static void SetFloat(SerializedObject so, string path, float value)
    {
        SerializedProperty p = so.FindProperty(path);
        if (p != null) p.floatValue = value;
    }

    // 인트로: Canvas/IntroScreen/Menu 아래 버튼들의 큰 글자(Text (TMP))만
    static int ApplyIntro(TMP_FontAsset bold)
    {
        Scene scene = SceneManager.GetSceneByPath(IntroScene);
        bool openedHere = false;
        bool wasDirty = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(IntroScene, OpenSceneMode.Additive);
            openedHere = true;
        }
        else wasDirty = scene.isDirty;

        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform menu = root.transform.Find("IntroScreen/Menu");
            if (menu == null) continue;
            foreach (Transform button in menu)
            {
                Transform label = button.Find("Text (TMP)");
                if (label == null) continue;
                TMP_Text text = label.GetComponent<TMP_Text>();
                if (text == null || text.font == bold) continue;
                text.font = bold;
                EditorUtility.SetDirty(text);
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
            else Debug.Log("[NotoFontSetup] intro 씬에 저장 안 된 수정이 있어 글꼴만 바꿔 두었습니다. Ctrl+S 로 저장해 주세요.");
        }
        return count;
    }

    static int ApplyGameOver(Dictionary<string, TMP_FontAsset> fonts)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(GameOverPrefab);
        if (root == null) { Debug.LogWarning("[NotoFontSetup] 게임오버 프리팹을 찾지 못함: " + GameOverPrefab); return 0; }

        int count = 0;
        try
        {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                TMP_FontAsset target = fonts[WeightFor(text)];
                if (text.font == target) continue;
                text.font = target;
                count++;
            }
            if (count > 0) PrefabUtility.SaveAsPrefabAsset(root, GameOverPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return count;
    }

    static string WeightFor(TMP_Text text)
    {
        string n = text.gameObject.name;
        if (GameOverBold.Contains(n)) return "Bold";
        if (GameOverMedium.Contains(n)) return "Medium";
        if (GameOverRegular.Contains(n)) return "Regular";

        // 목록에 없는 글자(나중에 추가된 것): 굵은 글꼴을 쓰던 것은 Bold, 큰 숫자 줄은 Medium, 나머지는 Regular
        string current = text.font != null ? text.font.name : "";
        if (current.Contains("HiKR") || current.Contains("Bold")) return "Bold";
        return text.fontSize >= 40f ? "Medium" : "Regular";
    }
}
