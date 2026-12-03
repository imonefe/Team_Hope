using UnityEngine;

/// <summary>
/// [2026-12-03] 게임 속도 안전장치 — '갑자기 슬로모션이 걸린 채 굳는' 일을 막는다.
///  게임 속도(Time.timeScale)가 0 보다 크고 1 보다 작은 상태가 실제 시간으로 LimitSeconds(3초) 넘게 이어지는데
///  그 이유가 될 연출(컷신 · 보스 처치 슬로모션)이 돌고 있지 않으면 → 정상 속도(1)로 되돌리고 콘솔에 한 줄 남긴다.
///  - 창(ESC 메뉴 · 인벤토리 등)으로 멈춘 것(속도 0)은 건드리지 않음
///  - 정상 연출은 모두 3초보다 짧음: 참격 잠깐 멈춤 · 처형 연출(0.08초) · 보스 처치 슬로모션(1.2초)
/// 씬에 놓을 필요 없음 — 게임이 시작되면 스스로 하나 만들어짐.
/// </summary>
public class TimeScaleGuard : MonoBehaviour
{
    const float LimitSeconds = 3f;
    float slowFor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("[TimeScaleGuard]");
        DontDestroyOnLoad(go);
        go.AddComponent<TimeScaleGuard>();
    }

    void Update()
    {
        float ts = Time.timeScale;
        bool slow = ts > 0f && ts < 0.98f;
        bool allowed = GamePause.IsPaused || BossSlowMotion.IsPlaying || CutsceneSequencer.IsAnyPlaying;
        if (!slow || allowed) { slowFor = 0f; return; }
        slowFor += Time.unscaledDeltaTime;
        if (slowFor < LimitSeconds) return;
        slowFor = 0f;
        Debug.LogWarning("[TimeScaleGuard] 게임 속도가 " + ts.ToString("0.00") + " 인 채로 " + LimitSeconds + "초 넘게 이어져 정상 속도로 되돌림");
        Time.timeScale = 1f;
        Time.fixedDeltaTime = GamePause.DefaultFixedDeltaTime;
    }
}
