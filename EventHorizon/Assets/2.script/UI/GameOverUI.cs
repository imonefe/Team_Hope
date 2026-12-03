using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 게임오버 화면. CharacterManager.GameOver()가 Show()를 호출해서 활성화하고,
/// 이번 런의 통계(플레이타임/처치한 적·보스/해결한 스테이지/최종 스텟/보유 재화)를 채워 보여준다.
/// "다시하기" 버튼은 이 스크립트가 알아서 RunManager.RestartRun()에 연결한다.
///
/// [2026-11-23] 화면 개편 — 화면의 90% 이상을 쓰는 큰 판 (1800×1000)
///  - 위: 제목(GAME OVER / Thank you for playing.) + 한 줄 요약
///  - 왼쪽: 기록 6칸 (작은 이름 위, 큰 값 아래) + 최종 능력치 (두 줄씩)
///  - 오른쪽: 이번 판에 얻은 증강 아이콘 (등급 색 테두리 · 강화 별, 개수에 맞춰 칸 크기 자동) + 키워드 개수
///    아이콘에 마우스를 올리면 증강 정보 팝업
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public static GameOverUI Instance;

    [Header("텍스트 필드 (비워두면 그 항목은 표시 안 함)")]
    public TMP_Text playTimeText;
    public TMP_Text enemiesKilledText;
    public TMP_Text bossesKilledText;
    public TMP_Text stageText;
    public TMP_Text statsText;
    public TMP_Text currencyText;

    [Header("제목 (2026-11-21) — 게임 클리어 때 바뀜")]
    public TMP_Text titleText;
    [Tooltip("켜 둔 마지막 스테이지를 끝냈을 때 제목")]
    public string clearTitle = "ALL CLEAR";   // [2026-12-03] "Thank you for playing." 삭제 (요청) → 진행 칸 연출 제목과 같게. 비우면 클리어 때 제목 줄을 숨김
    [Tooltip("[2026-12-03] 클리어 때 제목 색 (금색)")]
    public Color clearTitleColor = new Color32(0xE3, 0xC2, 0x7E, 0xFF);
    string gameOverTitle;
    Color gameOverTitleColor = Color.white;

    [Header("결과 창 전 연출 (2026-12-03 · 진행 칸 채우기)")]
    [Tooltip("DimBackground/RouteIntro. 비우면 자식에서 찾음. 없거나 스테이지 순서가 없으면 연출 없이 바로 결과 창")]
    public GameOverRouteIntro routeIntro;
    [Tooltip("연출 뒤 결과 창이 나타나는 시간 (실제 시간 초)")]
    public float panelIn = 0.45f;
    bool introRunning;

    [Header("버튼")]
    public Button retryButton;

    [Header("개편 (2026-11-23)")]
    [Tooltip("제목 아래 한 줄 요약")]
    public TMP_Text subtitleText;
    [Tooltip("기록 6번째 칸 — 획득한 증강 수")]
    public TMP_Text augmentCountText;
    [Tooltip("'획득한 증강' 제목 줄")]
    public TMP_Text augmentHeaderText;
    [Tooltip("키워드 개수 줄 (과열 3 · 강탈 2 …)")]
    public TMP_Text keywordLineText;
    [Tooltip("증강 아이콘이 놓이는 곳 (GridLayoutGroup)")]
    public RectTransform augmentGrid;
    [Tooltip("칸 견본 (꺼 둠). 자식 Icon(Image) · Stars(TMP). 자기 Image 는 등급 색 테두리")]
    public GameObject augmentCellTemplate;
    [Tooltip("칸 크기 최대 · 최소 (증강이 많으면 작아짐)")]
    public float cellMax = 112f, cellMin = 56f;
    [Tooltip("증강이 하나도 없을 때 그리드 자리에 띄울 글")]
    public string noAugmentText = "얻은 모듈이 없다.";

    public static readonly Color[] TierColors =
    {
        new Color32(0xB8, 0xBC, 0xC6, 0xFF), new Color32(0x5A, 0xA9, 0xFF, 0xFF),
        new Color32(0xB0, 0x7C, 0xFF, 0xFF), new Color32(0xFF, 0xB5, 0x47, 0xFF),
    };
    const string Muted = "9A9288";
    readonly List<GameObject> cells = new List<GameObject>();

    static string Cell(string label, string value) => $"<size=46%><color=#{Muted}>{label}</color></size>\n{value}";

    void Awake()
    {
        Instance = this;
        if (titleText != null) { gameOverTitle = titleText.text; gameOverTitleColor = titleText.color; }   // [2026-11-21] 원래 제목 (GAME OVER) 기억 · [2026-12-03] 색도
        gameObject.SetActive(false);

        if (retryButton != null)
            retryButton.onClick.AddListener(OnRetryClicked);

        // 버튼 호버/클릭 연출 + 게임오버 화면 등장 애니메이션
        UIButtonJuice.Attach(retryButton);
        if (GetComponent<UIPanelAnimator>() == null)
            gameObject.AddComponent<UIPanelAnimator>();

        // [2026-12-02] 키보드 조작 — 인트로 · 일시정지 메뉴와 같은 공용 컴포넌트 (↑/↓ 고르기, 엔터 · 스페이스 · F 결정)
        KeyboardMenuNav.Attach(gameObject, () => transform, () => false, () => retryButton != null ? retryButton.gameObject : null);
    }

    [Tooltip("[2026-12-02] 창이 뜬 뒤 '다시하기'를 키보드 선택 상태로 만들기까지 (실제 시간 초) — 죽는 순간 누르던 키에 바로 눌리지 않게")]
    public float keyboardSelectDelay = 0.6f;

    System.Collections.IEnumerator SelectRetryLater()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        yield return new WaitForSecondsRealtime(keyboardSelectDelay);
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null && retryButton != null && retryButton.isActiveAndEnabled && es.currentSelectedGameObject == null)
            es.SetSelectedGameObject(retryButton.gameObject);
    }

    /// <summary>게임오버 시 CharacterManager.GameOver()에서 호출. finalStats는 마지막으로 죽은 캐릭터의 Stats.</summary>
    public void Show(Stats finalStats) => Open(finalStats, false);

    /// <summary>[2026-12-03] 게임오버 · 클리어 공용: 결과 창 채우기 → (진행 칸 연출 →) 결과 창</summary>
    void Open(Stats finalStats, bool clear)
    {
        if (introRunning) return;
        if (titleText != null && gameOverTitle != null) { titleText.text = gameOverTitle; titleText.color = gameOverTitleColor; titleText.gameObject.SetActive(true); }   // [2026-11-21] · [2026-12-03] 클리어 때 바꾼 제목 되돌림
        gameObject.SetActive(true);
        GamePause.Push(GamePause.GameOver);
        FillTexts(finalStats);
        if (clear) ApplyClearTexts();

        // [2026-12-03] 결과 창 전 '진행 칸 채우기' 연출
        if (routeIntro == null) routeIntro = GetComponentInChildren<GameOverRouteIntro>(true);
        if (routeIntro != null && GameOverRouteIntro.CanPlay) StartCoroutine(IntroThenPanel(clear));
        else StartCoroutine(SelectRetryLater());   // [2026-12-02] 키보드로 바로 다시하기
    }

    System.Collections.IEnumerator IntroThenPanel(bool clear)
    {
        introRunning = true;
        Transform dimT = transform.Find("DimBackground");
        Image dim = dimT != null ? dimT.GetComponent<Image>() : null;
        float dimAlpha = dim != null ? dim.color.a : 0.92f;
        Transform panelT = dimT != null ? dimT.Find("Panel") : null;
        CanvasGroup panel = null;
        if (panelT != null) { panel = panelT.GetComponent<CanvasGroup>(); if (panel == null) panel = panelT.gameObject.AddComponent<CanvasGroup>(); }
        if (panel != null) { panel.alpha = 0f; panel.interactable = false; panel.blocksRaycasts = false; }

        yield return routeIntro.Play(clear, dim);

        for (float t = 0f; t < panelIn; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / panelIn);
            if (panel != null) panel.alpha = k;
            if (dim != null) { var c = dim.color; c.a = Mathf.Lerp(1f, dimAlpha, k); dim.color = c; }
            yield return null;
        }
        if (panel != null) { panel.alpha = 1f; panel.interactable = true; panel.blocksRaycasts = true; }
        if (dim != null) { var c = dim.color; c.a = dimAlpha; dim.color = c; }
        introRunning = false;
        StartCoroutine(SelectRetryLater());
    }

    void FillTexts(Stats finalStats)
    {
        float playTime = RunManager.Instance != null ? RunManager.Instance.GetPlayTime() : 0f;
        int enemies = RunManager.Instance != null ? RunManager.Instance.EnemiesKilled : 0;
        int bosses = RunManager.Instance != null ? RunManager.Instance.BossesKilled : 0;
        int stage = MapManager.Instance != null ? MapManager.Instance.CurrentStageIndex + 1 : 1;
        int currency = RunManager.Instance != null ? RunManager.Instance.Amount : 0;

        // [2026-11-23] 칸 모양: 작은 회색 이름 위 · 큰 값 아래
        if (playTimeText != null) playTimeText.text = Cell("플레이 타임", RunManager.FormatTime(playTime));
        if (enemiesKilledText != null) enemiesKilledText.text = Cell("처치한 적", enemies.ToString());
        if (bossesKilledText != null) bossesKilledText.text = Cell("처치한 보스", bosses.ToString());
        if (stageText != null) stageText.text = Cell("해결한 스테이지", stage.ToString());
        if (currencyText != null) currencyText.text = Cell("보유 재화", currency.ToString());
        if (subtitleText != null) subtitleText.text = $"{stage}번째 스테이지에서 멈췄다   <color=#{Muted}>·   {RunManager.FormatTime(playTime)}</color>";

        if (statsText != null)
        {
            // 두 칸씩 한 줄 (<pos> 로 오른쪽 칸 시작 위치를 맞춤)
            statsText.text = finalStats != null
                ? $"<color=#{Muted}>공격력</color>  {finalStats.Atk:0}<pos=50%><color=#{Muted}>방어력</color>  {finalStats.Def:0}\n" +
                  $"<color=#{Muted}>이동속도</color>  {finalStats.spd:0.0}<pos=50%><color=#{Muted}>제로포인트</color>  {finalStats.PauseDuration:0.#}초\n" +
                  $"<color=#{Muted}>치명타 확률</color>  {finalStats.EffectiveCritChance * 100f:0}%<pos=50%><color=#{Muted}>치명타 배율</color>  ×{finalStats.critMultiplier:0.#}"
                : "능력치 정보 없음";
        }

        FillAugments();
    }

    /// <summary>[2026-11-23] 이번 판에 얻은 증강 아이콘을 나열 (개수에 맞춰 칸 크기를 줄여 한 화면에 다 보이게)</summary>
    void FillAugments()
    {
        var owned = new List<ItemData>();
        if (Inventory.Instance != null)
            foreach (var d in Inventory.Instance.passives) if (d != null) owned.Add(d);

        if (augmentCountText != null) augmentCountText.text = Cell("얻은 모듈", owned.Count.ToString());
        if (augmentHeaderText != null) augmentHeaderText.text = owned.Count > 0 ? $"얻은 모듈   <color=#{Muted}>{owned.Count}개</color>" : $"얻은 모듈   <color=#{Muted}>{noAugmentText}</color>";

        if (keywordLineText != null)
        {
            int[] n = AugmentRules.CountKeywords(owned);
            var parts = new List<string>();
            for (int k = 0; k < n.Length; k++)
                if (n[k] > 0) parts.Add($"<color=#{AugmentRules.KeywordHex((AugmentKeyword)k)}>{AugmentRules.KeywordName((AugmentKeyword)k)} {n[k]}</color>");
            keywordLineText.text = string.Join("<color=#555049>   ·   </color>", parts);
            keywordLineText.gameObject.SetActive(parts.Count > 0);
        }

        foreach (var c in cells) if (c != null) Destroy(c);
        cells.Clear();
        if (augmentGrid == null || augmentCellTemplate == null) return;
        augmentCellTemplate.SetActive(false);

        // 칸 크기: 큰 것부터 줄여 가며 다 들어가는 크기를 고름
        var grid = augmentGrid.GetComponent<GridLayoutGroup>();
        float w = augmentGrid.rect.width, h = augmentGrid.rect.height;
        float sp = grid != null ? grid.spacing.x : 14f;
        float size = cellMax;
        for (; size > cellMin; size -= 4f)
        {
            int cols = Mathf.Max(1, Mathf.FloorToInt((w + sp) / (size + sp)));
            int rows = Mathf.CeilToInt(owned.Count / (float)cols);
            if (rows * (size + sp) - sp <= h) break;
        }
        if (grid != null) grid.cellSize = new Vector2(size, size);

        foreach (var d in owned)
        {
            var go = Instantiate(augmentCellTemplate, augmentGrid);
            go.SetActive(true);
            int tier = Mathf.Clamp((int)d.tier, 0, TierColors.Length - 1);
            var frame = go.GetComponent<Image>();
            if (frame != null) frame.color = TierColors[tier];
            var icon = go.transform.Find("Icon")?.GetComponent<Image>();
            if (icon != null) { icon.sprite = d.icon; icon.enabled = d.icon != null; icon.raycastTarget = false; }
            var stars = go.transform.Find("Stars")?.GetComponent<TMP_Text>();
            int lv = RunManager.Instance != null ? Mathf.Max(1, RunManager.Instance.GetAugmentLevel(d)) : 1;
            if (stars != null) { stars.text = AugmentRules.Stars(lv); stars.raycastTarget = false; stars.fontSize = Mathf.Max(11f, size * 0.15f); }
            var cell = go.GetComponent<GameOverAugmentCell>();
            if (cell == null) cell = go.AddComponent<GameOverAugmentCell>();
            cell.item = d;
            cells.Add(go);
        }
    }

    /// <summary>[2026-11-21] 게임 클리어 — 같은 화면을 'Thank you for playing.' 제목으로 띄운다 (MapManager.GameClear)</summary>
    public void ShowClear(Stats finalStats) => Open(finalStats, true);

    void ApplyClearTexts()
    {
        if (titleText != null) { titleText.text = clearTitle; titleText.color = clearTitleColor; titleText.gameObject.SetActive(!string.IsNullOrEmpty(clearTitle)); }   // [2026-12-03] 비면 숨김 · 금색
        if (subtitleText != null)
        {
            float playTime = RunManager.Instance != null ? RunManager.Instance.GetPlayTime() : 0f;
            subtitleText.text = $"모든 스테이지를 해결했다   <color=#{Muted}>·   {RunManager.FormatTime(playTime)}</color>";
        }
    }

    void OnRetryClicked()
    {
        // [2026-11-01] 판 초기화 후 인트로 씬으로 돌아간다 (예전: 게임 씬을 바로 다시 불러옴)
        StageFlow.SkipTutorialOnce = true;   // [2026-11-28] 다시하기 = 튜토리얼 건너뛰고 로비부터
        RunManager.ReturnToIntro();
    }
}
