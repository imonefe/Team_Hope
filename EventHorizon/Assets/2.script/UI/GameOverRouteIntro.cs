using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [2026-12-03] 게임오버 · 클리어 결과 창이 뜨기 전 '진행 칸 채우기' 연출 (시안 F).
///  화면이 검게 → 이번 판의 방 칸이 왼쪽부터 금색으로 채워짐
///   - 게임오버: 쓰러진 칸이 붉게 깜빡이며 멈춤 + 아래 "여기서 멈춤", 남은 칸은 빈 칸
///   - 클리어: 마지막 칸까지 금색 + 마지막 칸 번쩍
///  → 칸 줄이 한 줄로 접히고 위에 큰 제목 (GAME OVER / ALL CLEAR) → 사라지면 결과 창 (GameOverUI 가 띄움)
///  부품(칸 줄 Row · 칸 견본 Cell(자식 Fill) · StopLabel · Title)은 GameOverCanvas 프리팹 안 (DimBackground/RouteIntro).
///  칸 견본을 판 길이만큼 복사하는 것만 코드에서 한다 (InventoryRouteBar 와 같은 방식).
///  모든 시간은 실제 시간(일시정지 중에도 흐름). 아무 키 · 클릭이면 바로 끝냄
/// </summary>
public class GameOverRouteIntro : MonoBehaviour
{
    [Header("부품 (프리팹)")]
    public RectTransform row;
    [Tooltip("칸 견본 (꺼 둠). 자기 Image = 테두리, 자식 Fill(Image) = 안쪽")]
    public RectTransform cellTemplate;
    public TMP_Text stopLabel;
    public TMP_Text title;

    [Header("색")]
    public Color edgeColor = new Color32(0x8E, 0x87, 0x80, 0xFF);
    public Color edgeTodo = new Color32(0x4A, 0x45, 0x3F, 0xFF);
    public Color emptyFill = new Color32(0x07, 0x06, 0x05, 0xFF);
    public Color doneColor = new Color32(0xE3, 0xC2, 0x7E, 0xFF);   // 결과 창 진행 줄 · 문 카드와 같은 금색
    public Color flashColor = new Color32(0xFF, 0xF6, 0xE2, 0xFF);
    public Color stopColor = new Color32(0xD9, 0x60, 0x4C, 0xFF);
    public Color stopDark = new Color32(0x5A, 0x1E, 0x16, 0xFF);
    public Color overTitleColor = new Color32(0xF1, 0xEB, 0xE0, 0xFF);

    [Header("글")]
    public string overTitle = "GAME OVER";
    public string clearTitle = "ALL CLEAR";
    public string stopText = "여기서 멈춤";
    [Tooltip("[2026-12-03] 쓰러진 칸 아래 글을 띄울지 (요청으로 끔 — 칸이 붉게 깜빡이는 것만)")]
    public bool showStopLabel = false;

    [Header("시간 (실제 시간 초)")]
    public float dimTime = 0.8f;
    public float rowIn = 0.3f;
    [Tooltip("칸 하나가 채워지는 간격 (칸이 많으면 전체가 fillMax 를 넘지 않게 줄어듦)")]
    public float fillStep = 0.14f;
    public float fillMax = 1.8f;
    public float stopBlink = 0.7f;
    public float stopHold = 0.4f;
    public float collapseTime = 0.45f;
    public float titleIn = 0.55f;
    public float titleHold = 0.9f;
    public float outTime = 0.4f;
    [Tooltip("이 시간이 지나야 키 · 클릭으로 건너뛸 수 있음 (죽는 순간 누르던 키로 바로 넘어가지 않게)")]
    public float skipAfter = 0.4f;

    readonly List<Image> edges = new List<Image>();
    readonly List<Image> fills = new List<Image>();
    CanvasGroup group;
    bool skip;

    /// <summary>스테이지 순서가 있어 연출을 할 수 있는지</summary>
    public static bool CanPlay => StageFlow.Active && StageFlow.Run.Count > 0;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (cellTemplate != null) cellTemplate.gameObject.SetActive(false);
        // (꺼진 채로 프리팹에 있다가 Play 에서 켜질 때 처음 불림 — 여기서 끄지 않음)
    }

    static void SetA(Graphic g, float a) { if (g == null) return; var c = g.color; c.a = a; g.color = c; }

    // 실제 시간으로 기다리기 (건너뛰면 바로 끝)
    IEnumerator Wait(float t)
    {
        for (float w = 0f; w < t && !skip; w += Time.unscaledDeltaTime) yield return null;
    }

    /// <summary>연출 재생. dim = 결과 창 뒤 검은 판 (알파를 0 → 1 로)</summary>
    public IEnumerator Play(bool clear, Image dim)
    {
        skip = false;
        gameObject.SetActive(true);
        if (group != null) group.alpha = 1f;
        float started = Time.unscaledTime;
        StartCoroutine(WatchSkip(started));

        // 칸 만들기
        foreach (var e in edges) if (e != null) Destroy(e.gameObject);
        edges.Clear(); fills.Clear();
        var run = StageFlow.Run;
        int cur = StageFlow.Current;
        int stopAt = -1;   // 쓰러진 칸 (edges 안 번호)
        var doneFlags = new List<bool>();
        for (int i = 0; i < run.Count; i++)
        {
            var en = run[i];
            if (en == null || !en.IsNode) continue;
            var c = Instantiate(cellTemplate, row);
            c.gameObject.SetActive(true);
            c.name = "Cell_" + (en.label ?? en.id);
            var edge = c.GetComponent<Image>();
            var fill = c.Find("Fill")?.GetComponent<Image>();
            bool done = clear || i < cur;
            if (!clear && i == cur) stopAt = edges.Count;
            if (edge != null) edge.color = (done || (!clear && i == cur)) ? edgeColor : edgeTodo;
            if (fill != null) fill.color = emptyFill;
            edges.Add(edge); fills.Add(fill); doneFlags.Add(done);
        }
        row.localScale = Vector3.one;
        var rowGroup = row.GetComponent<CanvasGroup>();
        if (rowGroup != null) rowGroup.alpha = 0f;
        if (stopLabel != null) { stopLabel.text = stopText; stopLabel.color = stopColor; stopLabel.alpha = 0f; stopLabel.gameObject.SetActive(showStopLabel); }   // [2026-12-03] 끔
        if (title != null) { title.text = clear ? clearTitle : overTitle; title.color = clear ? doneColor : overTitleColor; title.alpha = 0f; }

        // 1. 검게
        for (float t = 0f; t < dimTime && !skip; t += Time.unscaledDeltaTime) { SetA(dim, Mathf.Lerp(0f, 1f, Mathf.SmoothStep(0f, 1f, t / dimTime))); yield return null; }
        SetA(dim, 1f);

        // 2. 칸 줄 나타남
        for (float t = 0f; t < rowIn && !skip; t += Time.unscaledDeltaTime) { if (rowGroup != null) rowGroup.alpha = t / rowIn; yield return null; }
        if (rowGroup != null) rowGroup.alpha = 1f;
        Canvas.ForceUpdateCanvases();

        // 3. 지나온 칸 채우기 (번쩍 → 금색)
        int doneCount = 0; foreach (var d in doneFlags) if (d) doneCount++;
        float step = doneCount > 0 ? Mathf.Min(fillStep, fillMax / doneCount) : fillStep;
        for (int k = 0; k < fills.Count; k++)
        {
            if (!doneFlags[k]) continue;
            if (fills[k] != null) fills[k].color = flashColor;
            yield return Wait(step * 0.4f);
            if (fills[k] != null) fills[k].color = doneColor;
            yield return Wait(step * 0.6f);
        }

        // 4. 끝 칸
        if (!clear && stopAt >= 0 && fills[stopAt] != null)
        {
            var f = fills[stopAt];
            var stopRt = edges[stopAt] != null ? edges[stopAt].rectTransform : null;
            if (stopLabel != null && stopRt != null)
            {
                // 글을 쓰러진 칸 바로 아래 가운데로
                Vector3 p = stopLabel.rectTransform.position;
                stopLabel.rectTransform.position = new Vector3(stopRt.position.x, p.y, p.z);
            }
            for (float t = 0f; t < stopBlink && !skip; t += Time.unscaledDeltaTime)
            {
                f.color = Mathf.Repeat(t, stopBlink / 3f) < stopBlink / 6f ? stopColor : stopDark;
                if (stopLabel != null) stopLabel.alpha = Mathf.Clamp01(t / (stopBlink * 0.6f));
                yield return null;
            }
            f.color = stopColor;
            if (stopLabel != null) stopLabel.alpha = 1f;
        }
        else if (clear && fills.Count > 0)
        {
            var last = fills[fills.Count - 1];
            var lrt = last != null ? last.rectTransform.parent as RectTransform : null;
            for (float t = 0f; t < 0.35f && !skip; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Sin(t / 0.35f * Mathf.PI);
                if (last != null) last.color = Color.Lerp(doneColor, flashColor, k);
                if (lrt != null) lrt.localScale = Vector3.one * (1f + 0.35f * k);
                yield return null;
            }
            if (last != null) last.color = doneColor;
            if (lrt != null) lrt.localScale = Vector3.one;
        }
        yield return Wait(stopHold);

        // 5. 한 줄로 접힘 + 제목
        for (float t = 0f; t < collapseTime && !skip; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / collapseTime);
            row.localScale = new Vector3(Mathf.Lerp(1f, 1.08f, k), Mathf.Lerp(1f, 0.12f, k), 1f);
            if (stopLabel != null) stopLabel.alpha = 1f - k;
            yield return null;
        }
        row.localScale = new Vector3(1.08f, 0.12f, 1f);
        if (stopLabel != null) stopLabel.alpha = 0f;
        if (title != null)
        {
            Vector2 basePos = title.rectTransform.anchoredPosition;
            for (float t = 0f; t < titleIn && !skip; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / titleIn);
                title.alpha = k;
                title.rectTransform.anchoredPosition = basePos + new Vector2(0f, -30f * (1f - k));
                yield return null;
            }
            title.alpha = 1f;
            title.rectTransform.anchoredPosition = basePos;
        }
        yield return Wait(titleHold);

        // 6. 사라짐 (결과 창은 GameOverUI 가 이어서 띄움)
        if (!skip)
            for (float t = 0f; t < outTime; t += Time.unscaledDeltaTime) { if (group != null) group.alpha = 1f - t / outTime; yield return null; }
        Hide();
    }

    IEnumerator WatchSkip(float started)
    {
        while (gameObject.activeInHierarchy && !skip)
        {
            if (Time.unscaledTime - started >= skipAfter && (Input.anyKeyDown || Input.GetMouseButtonDown(0))) skip = true;
            yield return null;
        }
    }

    public void Hide()
    {
        foreach (var e in edges) if (e != null) Destroy(e.gameObject);
        edges.Clear(); fills.Clear();
        if (row != null) row.localScale = Vector3.one;
        gameObject.SetActive(false);
    }
}
