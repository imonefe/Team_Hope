using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [2026-10-26 추가] 잠깐 떴다가 사라지는 안내 문구.
/// [2026-12-03] 피드백(하단 문구가 눈에 안 들어옴): 화면 왼쪽 위로 옮기고, 반투명 검정 바탕 + 왼쪽 금색 띠, 화면 밖 왼쪽에서 날아 들어옴, 게임 UI 맨 위 층
/// (예: 적이 남아 있는데 문에 F → "남아있는 적이 있다")
///
/// 사용법: 어디서든 ScreenNotice.Show("문구"); 한 줄이면 된다.
///  - 씬에 미리 배치할 필요 없음. 처음 호출될 때 화면 전체 캔버스를 스스로 만들고, 씬이 바뀌어도 유지된다.
///  - 표시 중에 다시 호출하면 문구를 바꾸고 처음부터 다시 재생한다.
///  - 글꼴은 상호작용 안내(Resources/InteractPrompt 프리팹)의 문구 글꼴을 그대로 가져다 쓴다 (없으면 TMP 기본 글꼴).
///  - 모양·시간 값은 아래 상수에서 조절.
/// </summary>
public class ScreenNotice : MonoBehaviour
{
    // ── 모양 ──────────────────────────────────────────────
    const float FontSize = 30f;
    const float MarginX = 36f;            // 화면 왼쪽에서 바탕 왼쪽 끝까지 (기준 해상도 1920×1080 픽셀)
    const float TopY = 120f;              // 화면 위에서 바탕 위쪽 끝까지
    const float PadX = 26f, PadY = 14f;   // 글자 둘레 여백
    const float AccentWidth = 5f;         // 왼쪽 금색 띠 굵기
    const int SortOrder = 1990;           // 게임 화면 UI 맨 위 (화면 전환 페이드 2000 바로 아래)
    static readonly Color TextColor = new Color(0.94f, 0.90f, 0.81f, 1f);   // 상호작용 안내와 같은 따뜻한 흰색
    static readonly Color AccentColor = new Color(0.85f, 0.68f, 0.35f, 1f); // 금색 강조
    static readonly Color BackColor = new Color(0f, 0f, 0f, 0.72f);         // 반투명 검정 바탕

    // ── 시간 ──────────────────────────────────────────────
    const float AppearTime = 0.28f;       // 화면 밖 왼쪽에서 날아 들어오는 시간
    const float HoldTime = 2.2f;          // 그대로 머무는 시간
    const float FadeTime = 0.35f;         // 왼쪽으로 빠지며 사라지는 시간

    static ScreenNotice instance;

    RectTransform group;
    CanvasGroup canvasGroup;
    TextMeshProUGUI label;
    RectTransform back, accent;
    Coroutine playing;
    float width;

    /// <summary>화면 왼쪽 위에 문구를 띄운다.</summary>
    /// <summary>[2026-12-03] 좌측 상단 안내를 모두 끔 (요청: 영복 통신 말고 다 지움). true 로 바꾸면 예전처럼 다시 뜸.
    ///  영복 통신(YoungbokChatter)은 따로 만든 창이라 영향 없음</summary>
    public static bool Enabled = false;

    public static void Show(string message)
    {
        if (!Enabled) return;   // [2026-12-03]
        if (string.IsNullOrEmpty(message)) return;
        if (instance == null) Create();
        instance.Play(message);
    }

    static void Create()
    {
        var go = new GameObject("ScreenNotice");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ScreenNotice>();

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 바탕 + 띠 + 문구를 묶는 그룹 (왼쪽 위 기준)
        var groupGo = new GameObject("Group", typeof(RectTransform), typeof(CanvasGroup));
        groupGo.transform.SetParent(go.transform, false);
        instance.group = (RectTransform)groupGo.transform;
        instance.group.anchorMin = instance.group.anchorMax = new Vector2(0f, 1f);
        instance.group.pivot = new Vector2(0f, 1f);
        instance.canvasGroup = groupGo.GetComponent<CanvasGroup>();
        instance.canvasGroup.blocksRaycasts = false;
        instance.canvasGroup.interactable = false;

        instance.back = MakeImage(groupGo.transform, "Back", BackColor);
        instance.accent = MakeImage(groupGo.transform, "Accent", AccentColor);

        var labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(groupGo.transform, false);
        var label = labelGo.AddComponent<TextMeshProUGUI>();
        var lrt = (RectTransform)labelGo.transform;
        lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0f, 1f);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableWordWrapping = false;
        label.fontSize = FontSize;
        label.color = TextColor;
        label.raycastTarget = false;
        label.characterSpacing = 2f;

        var promptTemplate = Resources.Load<InteractPrompt>("InteractPrompt");
        if (promptTemplate != null && promptTemplate.labelText != null && promptTemplate.labelText.font != null)
            label.font = promptTemplate.labelText.font;
        instance.label = label;

        groupGo.SetActive(false);
    }

    static RectTransform MakeImage(Transform parent, string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        return rt;
    }

    void Play(string message)
    {
        label.text = message;
        label.ForceMeshUpdate();
        float tw = label.preferredWidth, th = Mathf.Max(FontSize * 1.2f, label.preferredHeight);
        width = AccentWidth + PadX * 2f + tw;
        float h = th + PadY * 2f;
        group.sizeDelta = new Vector2(width, h);
        back.anchoredPosition = Vector2.zero; back.sizeDelta = new Vector2(width, h);
        accent.anchoredPosition = Vector2.zero; accent.sizeDelta = new Vector2(AccentWidth, h);
        var lrt = label.rectTransform;
        lrt.anchoredPosition = new Vector2(AccentWidth + PadX, -PadY); lrt.sizeDelta = new Vector2(tw + 4f, th);

        if (playing != null) StopCoroutine(playing);
        group.gameObject.SetActive(true);
        playing = StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        // 메뉴 등으로 시간이 멈춰도 자연스럽게 끝나도록 실제 시간 기준
        float outX = -width - 40f;   // 화면 밖 왼쪽
        float t = 0f;
        while (t < AppearTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / AppearTime);
            float e = 1f - Mathf.Pow(1f - k, 3f);   // 빠르게 들어와 부드럽게 멈춤
            canvasGroup.alpha = Mathf.Clamp01(k * 2f);
            group.anchoredPosition = new Vector2(Mathf.Lerp(outX, MarginX, e), -TopY);
            yield return null;
        }
        canvasGroup.alpha = 1f;
        group.anchoredPosition = new Vector2(MarginX, -TopY);

        t = 0f;
        while (t < HoldTime) { t += Time.unscaledDeltaTime; yield return null; }

        t = 0f;
        while (t < FadeTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / FadeTime);
            canvasGroup.alpha = 1f - k;
            group.anchoredPosition = new Vector2(Mathf.Lerp(MarginX, outX * 0.4f, k * k), -TopY);
            yield return null;
        }

        canvasGroup.alpha = 0f;
        group.gameObject.SetActive(false);
        playing = null;
    }
}
