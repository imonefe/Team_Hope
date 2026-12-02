using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// [2026-12-02] 관리자 스위치 기록기.
/// SampleScene 의 TestMaster 가 켜져 있는지(오브젝트 · 컴포넌트 둘 다)를 Assets/Etc/Resources/AdminSwitch.txt 에 "1" / "0" 으로 적는다.
/// 게임은 TestMaster 가 없는 씬(인트로 등)에서 이 값을 읽어 관리자 기능을 켤지 정한다 (DevKeys.AdminEnabled).
/// 적는 때: 유니티가 켜질 때 · SampleScene 을 저장할 때 · 플레이를 누를 때 · 빌드 직전.
/// 직접 고칠 필요 없음 — TestMaster 를 켜고 끄기만 하면 된다.
/// </summary>
[InitializeOnLoad]
public class AdminSwitchBaker : IPreprocessBuildWithReport
{
    const string ScenePath = "Assets/0.Scenes/SampleScene.unity";
    const string OutPath = "Assets/Etc/Resources/AdminSwitch.txt";

    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) { Bake(); }

    static AdminSwitchBaker()
    {
        EditorApplication.delayCall += Bake;
        EditorSceneManager.sceneSaved += s => { if (s.path == ScenePath) Bake(); };
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingEditMode) Bake(); };
    }

    [MenuItem("EventHorizon/관리자 스위치 다시 기록 (TestMaster 상태)")]
    public static void Bake()
    {
        bool on = ReadTestMasterOn();
        string want = on ? "1" : "0";
        string cur = File.Exists(OutPath) ? File.ReadAllText(OutPath).Trim() : null;
        if (cur == want) return;
        File.WriteAllText(OutPath, want);
        AssetDatabase.ImportAsset(OutPath, ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[AdminSwitch] 관리자 기능 " + (on ? "켜짐" : "꺼짐") + " (SampleScene 의 TestMaster " + (on ? "켜짐" : "꺼짐") + ")");
    }

    static bool ReadTestMasterOn()
    {
        // 1) SampleScene 이 열려 있으면 실제 오브젝트로 (저장 안 한 변경도 반영)
        var scene = EditorSceneManager.GetSceneByPath(ScenePath);
        if (scene.IsValid() && scene.isLoaded)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var tm in root.GetComponentsInChildren<TestMaster>(true))
                    if (tm.enabled && tm.gameObject.activeInHierarchy) return true;
            return false;
        }

        // 2) 안 열려 있으면 씬 파일을 읽음 (컴포넌트 m_Enabled + 오브젝트 m_IsActive)
        if (!File.Exists(ScenePath)) return false;
        string guid = null;
        foreach (string g in AssetDatabase.FindAssets("TestMaster t:MonoScript"))
        {
            var ms = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(g));
            if (ms != null && ms.GetClass() == typeof(TestMaster)) { guid = g; break; }
        }
        if (guid == null) return false;
        string text = File.ReadAllText(ScenePath);
        string[] docs = Regex.Split(text, @"\n(?=--- !u!)");
        foreach (string d in docs)
        {
            if (!d.StartsWith("--- !u!114 ") || !d.Contains("guid: " + guid)) continue;
            if (!Regex.IsMatch(d, @"\n  m_Enabled: 1")) continue;
            Match go = Regex.Match(d, @"m_GameObject: \{fileID: (-?\d+)\}");
            if (!go.Success) continue;
            foreach (string g in docs)
                if (g.StartsWith("--- !u!1 &" + go.Groups[1].Value)) { if (Regex.IsMatch(g, @"\n  m_IsActive: 1")) return true; break; }
        }
        return false;
    }
}
