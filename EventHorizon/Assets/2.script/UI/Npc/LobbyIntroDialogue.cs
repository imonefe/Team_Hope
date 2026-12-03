using System.Collections;
using UnityEngine;

/// <summary>
/// [2026-10-18 추가] 로비(영복의 은신처)에 들어오면 프롤로그 대화를 자동으로 시작한다.
///
/// - 런을 시작할 때마다 로비 방이 새로 만들어지므로, 런마다 한 번씩 재생된다.
/// - 플레이어가 생길 때까지 기다렸다가(최대 waitPlayerTimeout초) startDelay 뒤에 대화를 연다.
/// - 대사 내용은 npc(koke Canvas의 NPC)의 대사 세트 중 conditionKey 가 introKey 인 것.
/// - 조작 잠금·전투 UI 숨김·해제는 NPC 대화가 원래 하던 대로 처리한다.
/// [2026-11-20] 로비 말고 다른 방에도 쓴다 (상점 방 첫 만남 컷신).
///   onceKey 를 넣으면 한 판에 한 번만 (RunManager 기록 "Story.키"), showControlsGuide 로 끝난 뒤 조작법 창 여부.
/// </summary>
public class LobbyIntroDialogue : MonoBehaviour
{
    [Tooltip("대화를 띄울 NPC (로비의 koke Canvas)")]
    public NPC npc;
    [Tooltip("자동으로 재생할 대사 세트 이름 (NPC 대사 세트의 Condition Key)")]
    public string introKey = "intro";
    [Tooltip("플레이어가 나타난 뒤 대화를 열기까지 기다리는 시간(초) — 화면 전환이 끝날 여유")]
    public float startDelay = 0.8f;
    [Tooltip("플레이어가 이 시간 안에 나타나지 않으면 대화를 건너뜀(초)")]
    public float waitPlayerTimeout = 5f;
    [Tooltip("[2026-11-20] 넣으면 한 판에 한 번만 재생 (같은 키끼리 공유). 비우면 방이 만들어질 때마다")]
    public string onceKey = "";
    [Tooltip("[2026-11-20] 대화가 끝나면 화면 가운데 조작법 창을 띄움 (로비 프롤로그용)")]
    public bool showControlsGuide = true;
    [Tooltip("[2026-11-28] 2스테이지(StagePlan 그룹 2S)에서 이 방에 들어오면 introKey 대신 이 대사 세트를 재생 (조작법 창·특전 창은 띄우지 않음). 비우면 스테이지 상관없이 introKey")]
    public string stage2IntroKey = "";
    [Tooltip("[2026-11-28] 대화가 끝나면 게임 클리어 화면을 띄움 (2S 상점 = 데모 엔딩용)")]
    public bool gameClearAfter = false;
    [Tooltip("[2026-11-29] 엔딩 전 화면 흔들림 세기 · 어두워지는 시간(초)")]
    public float endingShake = 0.35f;
    public float endingFadeTime = 1.6f;

    static bool InStage2 => StageFlow.Active && StageFlow.CurrentEntry != null && StageFlow.CurrentEntry.group == "2S";

    string OnceRecord => "Story." + onceKey;

    /// <summary>[2026-12-02] 로비에 들어와 메인 스토리 대화가 열리기 전까지 true — 그동안 영복 통신(잡담)이 뜨지 않게 (YoungbokChatter 가 봄)</summary>
    public static bool WaitingStory { get; private set; }
    void OnDisable() { WaitingStory = false; }

    IEnumerator Start()
    {
        if (npc == null) yield break;
        if (!string.IsNullOrEmpty(onceKey) && RunManager.Instance != null && RunManager.Instance.GetUpgradeLevel(OnceRecord) > 0) yield break;
        WaitingStory = true;   // [2026-12-02] 스토리 대화가 열릴 때까지 영복 통신 막음

        float t = 0f;
        while (PlayerController.Instance == null && t < waitPlayerTimeout)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        PlayerController player = PlayerController.Instance;
        if (player == null) { WaitingStory = false; yield break; }
        while (TransitionCanvas.GlitchBusy) yield return null;   // [2026-11-21] 노이즈·블러 전환이 끝난 뒤 대화
        while (StageWakeUp.Playing) yield return null;           // [2026-11-29] 보스에게 쓰러진 뒤 깨어나는 연출이 끝난 뒤

        for (float w = 0f; w < startDelay; w += Time.unscaledDeltaTime) yield return null;

        // 다른 대화가 이미 열려 있으면 끝날 때까지 기다림
        while (NPC.AnyTalking) yield return null;

        bool stage2 = InStage2 && !string.IsNullOrEmpty(stage2IntroKey);
        npc.SetCondition(stage2 ? stage2IntroKey : introKey, player);
        if (!string.IsNullOrEmpty(onceKey) && RunManager.Instance != null) RunManager.Instance.SetUpgradeLevel(OnceRecord, 1);
        for (float w = 0f; !NPC.AnyTalking && w < 1f; w += Time.unscaledDeltaTime) yield return null;   // [2026-12-02] 대화창이 실제로 열린 뒤 통신 막기를 풂
        WaitingStory = false;
        bool guide = showControlsGuide && !stage2;
        if (!guide && !gameClearAfter) yield break;

        // [2026-11-11] 프롤로그가 끝나면 화면 가운데 조작법 창 (ControlsGuidePopup)
        // 대화가 실제로 열릴 때까지 최대 1초 기다린 뒤, 끝날 때까지 기다린다
        for (float w = 0f; !NPC.AnyTalking && w < 1f; w += Time.unscaledDeltaTime) yield return null;
        while (NPC.AnyTalking) yield return null;
        yield return null;   // 대화를 끝낸 키 입력이 지나가도록 한 프레임 쉼
        if (gameClearAfter)   // [2026-11-28] 2S 상점 데모 엔딩: 대화가 끝나면 바로 클리어 화면
        {
            // [2026-11-29] 마지막 대사 뒤: 화면 흔들림 + 어둡게 → 엔딩 창 (엔딩 창이 화면 덮개보다 위라 검은 화면 위에 뜸)
            if (PlayerController.Instance != null) PlayerController.Instance.LockControl(this);
            CameraFollow.Shake(endingShake, endingFadeTime + 0.3f);
            CutsceneOverlay.Get().Fade(Color.black, 1f, endingFadeTime);
            for (float w = 0f; w < endingFadeTime + 0.4f; w += Time.unscaledDeltaTime) yield return null;
            var map = FindObjectOfType<MapManager>();
            if (map != null) map.GameClear();
            yield break;
        }
        yield return GeeksPerkWindow.GrantAndShow();   // [2026-11-25] GEEKS 2026 특전 (설정에서 끄면 건너뜀 · 한 판에 한 번) → 닫히면 조작법 창
        yield return null;
        ControlsGuidePopup.ShowNow();
    }
}
