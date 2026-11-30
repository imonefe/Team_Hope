using System.Collections;
using UnityEngine;

/// <summary>
/// [2026-11-29] 보스에게 쓰러진 뒤 다음 스테이지 로비에서 '깨어나는' 연출 (튜토리얼 시작과 비슷하게).
///  - 검은 화면 그대로 다음 방으로 넘어온 뒤, 검은 화면 위에 영복의 통신 첫 줄
///  - 눈을 깜빡이듯 화면이 두 번 열렸다 닫혔다 하다가 완전히 밝아짐
///  - 남은 줄을 보여 준 뒤 조작을 돌려줌. 끝날 때까지 로비 대화(LobbyIntroDialogue)는 기다린다 (Playing)
/// 대사 · 이름은 보스 컷신(CutsceneSequencer)의 '깨어남 연출' 칸에서 고친다.
/// 방이 바뀌어도 이어지도록 화면 덮개(CutsceneOverlay — 씬에 하나 계속 남음)에서 돌린다.
/// </summary>
public static class StageWakeUp
{
    // [2026-11-30] 연출 도중 씬이 다시 불리면(다시하기 · 새 게임 · 방치 초기화) 연출을 돌리던 화면 덮개가 지워져
    //  끝 줄(playing = false)에 닿지 못하고 '재생 중'으로 영구히 남았다 → 그 뒤 판의 모든 방 자동 대화(로비 · 상점 첫 만남 · 2S 엔딩)가
    //  끝없이 기다리기만 해서 대사가 안 뜸 (빌드 전용 — 에디터는 플레이마다 값이 초기화돼 안 보였음).
    //  → 연출을 돌리는 덮개가 사라졌으면 재생 중이 아닌 것으로 본다
    static bool playing;
    static CutsceneOverlay runner;
    public static bool Playing => playing && runner != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { playing = false; runner = null; }

    public static void Play(string speaker, string[] lines, Font font, Font speakerFont)
    {
        var ov = CutsceneOverlay.Get();
        runner = ov;
        playing = true;
        ov.StartCoroutine(Run(ov, speaker, lines, font, speakerFont));
    }

    static IEnumerator Run(CutsceneOverlay ov, string speaker, string[] lines, Font font, Font speakerFont)
    {
        ov.Fade(Color.black, 1f, 0.01f);   // 검은 화면 유지

        // 새 방의 플레이어가 생길 때까지
        for (float t = 0f; PlayerController.Instance == null && t < 5f; t += Time.unscaledDeltaTime) yield return null;
        var pc = PlayerController.Instance;
        if (pc != null) pc.LockControl(ov);
        // [2026-11-29] 쓰러졌다가 다시 조립된 것이므로 체력을 가득 채워서 시작 (예전: 보스전 끝 체력 그대로 2스테이지 시작)
        var st = pc != null ? pc.GetComponent<Stats>() : null;
        if (st != null) st.Heal(st.maxHp);
        CombatUIGate.Block();
        while (TransitionCanvas.GlitchBusy) yield return null;
        yield return Wait(0.8f);

        bool hasLines = lines != null && lines.Length > 0;
        var box = ov.GetDialogueBox(font, speakerFont);
        box.Hide();   // 패배 연출의 마지막 대사가 남아 있지 않게
        if (!hasLines) box = null;

        // 1) 검은 화면 위 첫 줄
        if (box != null) { box.Show(speaker, lines[0]); yield return Line(lines[0]); }

        // 2) 눈 깜빡이며 열림
        yield return FadeTo(ov, 0.55f, 0.5f);
        yield return FadeTo(ov, 0.9f, 0.25f);
        yield return Wait(0.2f);
        yield return FadeTo(ov, 0.3f, 0.6f);
        yield return FadeTo(ov, 0.7f, 0.2f);
        ov.Letterbox(false, 0.11f, 1.0f);   // 패배 연출의 위아래 띠도 같이 걷음
        yield return FadeTo(ov, 0f, 1.0f);

        // 3) 남은 줄
        if (box != null)
            for (int i = 1; i < lines.Length; i++) { box.Show(speaker, lines[i]); yield return Line(lines[i]); }
        if (box != null) box.Hide();
        yield return Wait(0.3f);

        CombatUIGate.Unblock();
        if (pc != null) pc.ResumeControl(ov);
        playing = false;
    }

    // 한 줄 보여 주는 시간: 글이 길수록 길게 (튜토리얼 안내와 같은 기준) · 다 읽었으면 상호작용 키(F)로 넘김
    static IEnumerator Line(string s)
    {
        float wait = Mathf.Max(2f, 1.5f + (s != null ? s.Length : 0) * 0.08f);
        for (float t = 0f; t < wait; t += GamePause.IsPaused ? 0f : Time.unscaledDeltaTime)
        {
            if (t > 0.4f && !GamePause.IsPaused && KeyBindings.Down(KeyAction.Interact)) break;
            yield return null;
        }
    }

    static IEnumerator FadeTo(CutsceneOverlay ov, float a, float d)
    {
        ov.Fade(Color.black, a, d);
        yield return Wait(d);
    }

    static IEnumerator Wait(float s)
    {
        for (float t = 0f; t < s; t += GamePause.IsPaused ? 0f : Time.unscaledDeltaTime) yield return null;
    }
}
