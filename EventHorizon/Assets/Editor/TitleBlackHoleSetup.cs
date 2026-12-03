using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [2026-12-03] 타이틀(intro 씬) 배경에 블랙홀 설치 — 셰이더 EventHorizon/TitleBlackHole (텍스처 없음)
///  - 재질 4. Art/Materials/Title/M_TitleBlackHole.mat 이 없으면 만듦 (색 · 크기 · 속도는 재질 창에서)
///  - intro 씬에 TitleBlackHole 사각형을 보스 고리(TitleBossRing) 뒤에 둠: 가운데 (0, 1.3), 카메라에서 더 먼 z = 6
///  - 한 번 자동 실행, 다시 하려면 메뉴 EventHorizon/타이틀 블랙홀 다시 설치 (있던 사각형은 지우고 새로, 재질은 그대로)
/// </summary>
[InitializeOnLoad]
public static class TitleBlackHoleSetup
{
    const string Key = "EH_TitleBlackHole_v1";
    const string ScenePath = "Assets/0.Scenes/intro.unity";
    const string MatDir = "Assets/4. Art/Materials/Title";
    const string MatPath = MatDir + "/M_TitleBlackHole.mat";
    const string ObjName = "TitleBlackHole";
    static readonly Vector3 Center = new Vector3(0f, 1.3f, 6f);
    static readonly Vector2 Size = new Vector2(22f, 14f);

    static TitleBlackHoleSetup()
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

    [MenuItem("EventHorizon/타이틀 블랙홀 다시 설치")]
    static void Menu() { Apply(); }

    static bool Apply()
    {
        if (EditorApplication.isPlaying) return false;
        Shader sh = Shader.Find("EventHorizon/TitleBlackHole");
        if (sh == null) { Debug.LogWarning("[타이틀 블랙홀] 셰이더를 아직 못 찾음 (가져오기 중이면 메뉴로 다시)"); return false; }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder(MatDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/4. Art/Materials")) AssetDatabase.CreateFolder("Assets/4. Art", "Materials");
                AssetDatabase.CreateFolder("Assets/4. Art/Materials", "Title");
            }
            mat = new Material(sh);
            mat.SetVector("_Size", new Vector4(Size.x, Size.y, 0f, 0f));
            AssetDatabase.CreateAsset(mat, MatPath);
            AssetDatabase.SaveAssets();
        }

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
        if (!scene.IsValid()) { Debug.LogWarning("[타이틀 블랙홀] intro 씬을 못 열었음"); return false; }
        try
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == ObjName) Object.DestroyImmediate(go);

            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = ObjName;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            SceneManager.MoveGameObjectToScene(q, scene);
            q.transform.position = Center;
            q.transform.localScale = new Vector3(Size.x, Size.y, 1f);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            q.transform.SetAsFirstSibling();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[타이틀 블랙홀] intro 씬에 설치 — 재질 " + MatPath + ", 씬 저장 됨");
            return true;
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
