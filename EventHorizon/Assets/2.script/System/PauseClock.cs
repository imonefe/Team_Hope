using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [2026-12-03] 제로포인트(퍼즈) 동안 멈추는 시계 — 배경 연출용.
///  제로포인트는 Time.timeScale 을 멈추지 않고 적 · 보스가 각자 멈추는 방식이라, 게임 시간으로 움직이던 배경(고리 · 안개 · 녹은 금 등)은 계속 흘렀음.
///  - 스크립트: Time.time / Time.deltaTime 대신 PauseClock.Time / PauseClock.Dt (퍼즈 중엔 멈춤)
///  - 셰이더: _Time.y 대신 (_Time.y - _EHPauseOffset). 전역값 _EHPauseOffset = 이 씬에서 퍼즈로 멈춘 시간 (에디터 · 퍼즈 없을 땐 0 → 예전과 같음)
///  씬에 놓을 필요 없음 (게임 시작 때 스스로 생김)
/// </summary>
[DefaultExecutionOrder(-1000)]   // 다른 스크립트보다 먼저 이번 프레임 값을 정함
public class PauseClock : MonoBehaviour
{
    static readonly int OffsetId = Shader.PropertyToID("_EHPauseOffset");
    static PauseClock instance;
    static float pausedTotal;      // Time.time 기준 멈춘 시간 (판 전체)
    static float pausedInScene;    // _Time.y(씬 시작 뒤 시간) 기준 멈춘 시간 (씬 바뀌면 0)

    public static bool Paused => PauseManager.Instance != null && PauseManager.Instance.IsPaused;
    /// <summary>퍼즈 동안 멈추는 게임 시간</summary>
    public static float Time => UnityEngine.Time.time - pausedTotal;
    /// <summary>퍼즈 중이면 0 인 deltaTime</summary>
    public static float Dt => Paused ? 0f : UnityEngine.Time.deltaTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; pausedTotal = 0f; pausedInScene = 0f; Shader.SetGlobalFloat(OffsetId, 0f); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("[PauseClock]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PauseClock>();
    }

    void OnEnable()
    {
        if (instance == null) instance = this;   // 플레이 중 다시 컴파일돼도 다시 등록
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (m != LoadSceneMode.Single) return;
        pausedInScene = 0f;
        Shader.SetGlobalFloat(OffsetId, 0f);
    }

    void Update()
    {
        if (Paused)
        {
            pausedTotal += UnityEngine.Time.deltaTime;
            pausedInScene += UnityEngine.Time.deltaTime;
        }
        Shader.SetGlobalFloat(OffsetId, pausedInScene);
    }

    void OnApplicationQuit() { Shader.SetGlobalFloat(OffsetId, 0f); }
}
