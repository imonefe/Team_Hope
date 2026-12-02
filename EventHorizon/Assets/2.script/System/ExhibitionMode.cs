using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [2026-11-09] 전시 모드 — 관람객이 만지는 PC에서 사고를 막는다. (씬에 놓을 필요 없음, 게임이 켜지면 스스로 생김)
///
/// 1) 인트로로 올 때마다 설정 초기화
///    관람객이 해상도·흔들림·표시 옵션을 바꿔도, 인트로 화면이 열릴 때 기본값으로 돌아간다.
///    [2026-12-02] 소리 크기(전체 · 배경음 · 효과음)는 초기화하지 않고 그대로 둔다.
///    (이미 기본값이면 아무것도 안 함 — 화면이 깜빡이지 않게)
///
/// 2) 종료 막기
///    - "게임 종료" 버튼을 전부 숨긴다 (인트로 메뉴, 게임 중 메뉴).
///    - Alt+F4·창 닫기 등 모든 종료 요청을 거절한다.
///    - [2026-12-02] Ctrl + Shift + Q = 제작자 키 켜기 / 끄기 (DevKeys) + 숨겨 둔 "게임 종료" 버튼 보이기 / 숨기기.
///      켜져 있는 동안은 인트로 메뉴 · 게임 중 메뉴에 종료 버튼이 보이고, 종료 요청도 허용한다. (예전: Ctrl + 0 1초 종료)
///      [2026-12-02] 게임 중 메뉴의 "스테이지 선택" 버튼도 같은 방식으로 숨김 / 보임 (DevOnlyButtonMethods)
///    - [2026-12-02] SampleScene 의 TestMaster 를 끄면(DevKeys.AdminEnabled = false) 일반 배포 상태:
///      제작자 키 · Ctrl+Shift+Q 없음, 게임 종료 버튼 보임 · 종료 허용, 스테이지 선택 숨김, 인트로 설정 초기화 안 함
///
/// 전시가 끝나면 아래 Enabled 를 false 로 바꾸면 전부 꺼진다.
/// </summary>
public class ExhibitionMode : MonoBehaviour
{
    public const bool Enabled = true;            // 전시 모드 켜기/끄기
    const string IntroSceneName = "intro";
    const float QuitButtonScanInterval = 1f;     // 나중에 생기는 메뉴의 종료 버튼도 숨기려고 주기적으로 다시 찾음

    static ExhibitionMode instance;
    /// <summary>[2026-12-01] 전시 모드가 돌고 있는지 (꺼져 있으면 제작자 키는 늘 켜짐)</summary>
    public static bool Active => instance != null;
    static bool allowQuit;
    float scanTimer;
    // [2026-12-02] 숨겨 둔 버튼 → 그 버튼의 함수 이름 (다시 보일 때 켜려고 기억)
    static readonly System.Collections.Generic.Dictionary<GameObject, string> hiddenButtons = new System.Collections.Generic.Dictionary<GameObject, string>();
    /// <summary>[2026-12-02] 게임 종료 허용 · 버튼 보임 — 관리자가 꺼져 있으면(일반 배포) 늘, 켜져 있으면 제작자 키를 켰을 때만</summary>
    static bool QuitUnlocked => !DevKeys.AdminEnabled || DevKeys.On;

    /// <summary>[2026-12-02] 함수 이름별로 버튼을 보여 줄지</summary>
    static bool ShowButton(string method)
    {
        if (method == "QuitGame") return QuitUnlocked;
        return DevKeys.On;   // 스테이지 선택 등 관리자 전용 — 관리자 켜짐 + 제작자 키 켜짐일 때만
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        allowQuit = false;
        hiddenButtons.Clear();
#if UNITY_WEBGL && !UNITY_EDITOR
        return;   // [2026-11-09] 웹 빌드에서는 끔 — 브라우저는 종료를 막을 수 없고, 해상도·전체 화면 강제 변경이 오류를 낼 수 있음
#endif
        if (!Enabled || instance != null) return;
        var go = new GameObject("[ExhibitionMode]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ExhibitionMode>();
        Application.wantsToQuit += WantsToQuit;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);   // 처음 켜진 씬
    }

    void OnDestroy()
    {
        if (instance != this) return;
        Application.wantsToQuit -= WantsToQuit;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        instance = null;
    }

    static bool WantsToQuit()
    {
        bool ok = allowQuit || QuitUnlocked;   // [2026-12-02] Ctrl+Shift+Q 로 켜 두면 종료 허용
        if (!ok) Debug.Log("[ExhibitionMode] 종료 요청을 막았습니다 (운영자: Ctrl+Shift+Q 를 누르면 메뉴에 게임 종료 버튼이 생김)");
        return ok;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // [2026-12-02] 설정 초기화는 관리자(전시)일 때만 — 일반 배포에서 플레이어 설정을 지우지 않게
        if (mode == LoadSceneMode.Single && scene.name == IntroSceneName && DevKeys.AdminEnabled) ResetSettingsIfChanged();
        RefreshQuitButtons();
    }

    // ── 1) 설정 초기화 ─────────────────────────────
    static void ResetSettingsIfChanged()
    {
        // [2026-11-11] 바꾼 조작 키도 처음 값으로
        if (!KeyBindings.IsDefault()) { KeyBindings.ResetToDefaults(); Debug.Log("[ExhibitionMode] 인트로 진입 — 조작 키를 기본값으로 되돌림"); }
        ShopWindow.ResetFirstMeetings();   // [2026-11-20] 다음 관람객은 상점 인물 첫 대면 대사부터

        Resolution native = Screen.currentResolution;
        bool screenDefault = GameSettings.Fullscreen
                          && GameSettings.ResolutionWidth == native.width
                          && GameSettings.ResolutionHeight == native.height;
        // [2026-12-02] 소리 크기(전체 · 배경음 · 효과음)는 초기화하지 않음 — 비교에서도 뺌
        bool same = Mathf.Approximately(GameSettings.ShakeScale, GameSettings.DefaultShakeScale)
                 && GameSettings.ShowWeaponInfo && GameSettings.ShowKeyHints && GameSettings.ShowDamageNumbers
#if UNITY_EDITOR
                 ;   // 에디터 게임 화면은 해상도를 못 바꾸므로 화면 값은 비교하지 않음
#else
                 && screenDefault;
#endif
        if (same) return;
        float master = GameSettings.MasterVolume, bgm = GameSettings.BgmVolume, sfx = GameSettings.SfxVolume;   // [2026-12-02] 소리 크기는 지킴
        GameSettings.ResetToDefaults();
        GameSettings.SetMasterVolume(master);
        GameSettings.SetBgmVolume(bgm);
        GameSettings.SetSfxVolume(sfx);
        Debug.Log("[ExhibitionMode] 인트로 진입 — 설정을 기본값으로 되돌림");
    }

    // ── 2) 종료 막기 ───────────────────────────────
    static readonly FieldInfo MainMenuQuitField =
        typeof(MainMenuController).GetField("quitButton", BindingFlags.NonPublic | BindingFlags.Instance);

    /// <summary>[2026-12-02] 지금 상태에 맞게 버튼(게임 종료 · 스테이지 선택)을 숨기거나 다시 보임</summary>
    static void RefreshQuitButtons()
    {
        // 숨겨 둔 것 중 이제 보여야 하는 것은 다시 켬
        var back = new System.Collections.Generic.List<GameObject>();
        foreach (var kv in hiddenButtons) if (kv.Key == null || ShowButton(kv.Value)) back.Add(kv.Key);
        foreach (var go in back) { if (go != null) go.SetActive(true); hiddenButtons.Remove(go); }

        // 인스펙터 OnClick 에 연결된 함수로 찾음 (게임 중 메뉴 등)
        foreach (var b in FindObjectsOfType<Button>(true))
        {
            if (b == null || !b.gameObject.activeSelf) continue;
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
            {
                string m = b.onClick.GetPersistentMethodName(i);
                if (System.Array.IndexOf(DevOnlyButtonMethods, m) < 0) continue;
                if (!ShowButton(m)) Hide(b.gameObject, m);
                break;
            }
        }
        // 인트로 메뉴의 종료 버튼 (코드에서 연결하는 방식이라 따로 찾음)
        if (MainMenuQuitField != null && !ShowButton("QuitGame"))
            foreach (var mm in FindObjectsOfType<MainMenuController>(true))
                if (MainMenuQuitField.GetValue(mm) is Button qb && qb != null && qb.gameObject.activeSelf)
                    Hide(qb.gameObject, "QuitGame");
    }

    static void Hide(GameObject go, string method)
    {
        go.SetActive(false);
        hiddenButtons[go] = method;
    }

    // [2026-12-02] 상태에 따라 숨기는 버튼 (인스펙터 OnClick 에 연결된 함수 이름) — 게임 종료 · 스테이지 선택
    static readonly string[] DevOnlyButtonMethods = { "QuitGame", "OpenStageSettings" };

    void Update()
    {
        // 나중에 만들어지는 메뉴(일시정지 창 등)의 종료 버튼도 상태에 맞게
        scanTimer += Time.unscaledDeltaTime;
        if (scanTimer >= QuitButtonScanInterval) { scanTimer = 0f; RefreshQuitButtons(); }

        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        // [2026-12-02] Ctrl + Shift + Q = 제작자 키 + 게임 종료 버튼 켜기 / 끄기
        if (DevKeys.AdminEnabled && ctrl && shift && Input.GetKeyDown(KeyCode.Q))   // [2026-12-02] 관리자(TestMaster)가 꺼져 있으면 반응 없음
        {
            bool on = DevKeys.Toggle();
            RefreshQuitButtons();
            ScreenNotice.Show(on ? "제작자 키 켜짐 — 메뉴에 게임 종료 · 스테이지 선택 버튼 표시 · Ctrl+1~6 · F8 · F9 · F12" : "제작자 키 꺼짐 — 게임 종료 · 스테이지 선택 버튼 숨김");
            Debug.Log("[ExhibitionMode] 제작자 키 · 종료 버튼 " + (on ? "켜짐" : "꺼짐"));
        }
    }
}
