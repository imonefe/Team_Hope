using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [2026-10-27 추가] 영복 잡담 통신창 — 화면 왼쪽 가운데에 영복 얼굴과 짧은 대사를 잠깐 띄운다 (디자인: 시안 E "정비 통신창").
///
/// ■ 씬에 따로 놓을 필요 없음
///   게임이 시작되면 스스로 하나 만들어지고(씬이 바뀌어도 유지), Etc/Resources/YoungbokChatter 프리팹에서
///   영복 일러스트(portrait)만 가져온다. UI(테두리·주사선·글자)는 전부 코드로 만든다.
///
/// ■ 언제 말하나 (대사는 아래 "대사 목록"에서 고친다)
///   - 무기를 망치/건틀릿/검으로 바꿔 들 때마다 (우선 대사)
///   - 첫 전투 방, 퍼즈 게이지가 처음 가득 찼을 때, 상자를 처음 열었을 때 (한 판에 한 번)
///   - 남은 적 3/2/1 (방마다, 다른 대사를 덮어씀), 체력 30% 아래 (방마다), 방 정리 후 문 열림 (방마다)
///   - 노드 지도를 처음 열었을 때, 보스방 들어가기 직전
///   - 레전더리 상자가 생겼을 때 (매번), 상자 열 때 5%, 치명타 5%, 피해를 입었을 때 2%
///
/// ■ 다른 스크립트에서 부르는 곳
///   Box.cs(상자 열기·레전더리 등장), Hitbox.cs(플레이어 치명타), Room.cs(방 정리) — 각각 한 줄씩.
///   나머지(무기 교체·남은 적·체력·게이지·노드 지도·방 입장)는 여기서 직접 살핀다.
///
/// ■ 규칙
///   - 한 번에 하나만. 일반 대사는 앞 대사가 사라진 뒤 minGap(8초)이 지나야 나온다 (안 되면 그냥 건너뜀).
///   - 우선 대사(무기 교체, 남은 적, 레전더리 상자, 보스방 앞)는 떠 있는 대사를 바로 덮어쓴다.
///   - 대화·컷신 중, ESC 메뉴 등으로 시간이 멈춘 동안에는 나오지 않는다 (노드 지도 안내만 예외).
/// </summary>
public class YoungbokChatter : MonoBehaviour
{
    [Header("영복 일러스트 (Etc/Resources/YoungbokChatter 프리팹에서 지정)")]
    public Sprite portrait;

    // ── 대사 목록 ─────────── [2026-10-31] 말투 손봄 · [2026-11-02] 일부 교체 (\n = 줄바꿈)
    const string LineHammer = "망치는 한 방이야. {0} 꾹 눌러 힘을 모으고... 바닥째 날려 버려!";
    const string LineGauntlet = "멈추면 지는 거야. 주먹을 휘두를수록 손이 빨라지거든!";   // [2026-11-25] 대사 기획서
    const string LineSword = "세 번째 합이 장난 아닐 거야! 무조건 크리티컬이거든!";   // [2026-11-25] 대사 기획서
    const string LineFirstBattle = "맞기 직전에 대시! 타이밍만 맞으면 다 피해.";
    const string LineGaugeFull = "게이지 꽉 찼다! {0} 누르면 세상이 멈춰. 그동안은 너만의 시간이야.";
    const string LineFirstBox = "그거 내가 몰래 넣어 둔 거야. 아끼지 말고 막 써.";
    const string LineLeft3 = "셋 남았어. 슬슬 정리하자.";
    const string LineLeft2 = "둘! 거의 다 왔어.";
    const string LineLeft1 = "마지막 하나. 깔끔하게 끝내.";
    const string LineLowHp = "너 지금 나사 다 빠지게 생겼어! 적 잡고 초록 구부터 주워.";   // [2026-11-25] 회복 오브젝트 삭제 → 회복 구
    static readonly string[] LinesRoomClear = { "문 열렸다. 숨 좀 돌려.", "문 열렸어! 다음으로 가자!" };   // [2026-11-02] 둘 중 무작위
    const string LineMap = "길은 네가 골라. 어느 길이든 끝엔 주인이 기다려.";
    const string LineBossRoom = "여기서부턴 주인의 서가야. …꼭 돌아와, 헤네시.";
    static readonly string[] LinesLegendary = { "저 빛 봤어? 이번 건 진짜다!", "이건... 전설급인데? 내가 넣어 둔 것 중에 이런 게 있었어?" };
    static readonly string[] LinesBox = { "그거 고르느라 사흘 밤 새웠다고.", "꽝이어도 괜찮아. 다음엔 더 좋은 게 나올 거야.", "포장이 엉망이긴 해도, 내용물은 내가 정성껏 담았지!" };
    static readonly string[] LinesCrit = { "방금 거 제대로 꽂혔다!", "약점 정확히 찔렀어. 소름 돋네.", "우왁! 방금 그 한 방, 여기까지 흔들었어!" };
    const string LineFirstItem = "모듈은 [{0}] 누르면 인벤토리에서 확인할 수 있어.";   // [2026-11-25] 대사 기획서   // [2026-11-09] {0} = 인벤토리 키
    static readonly string[] LinesHurt = { "야! 거기 어제 내가 고친 데라고!", "여기서 부품 구하기가 얼마나 어려운지 알아!?", "살살 맞아! 또 내가 고쳐야 되잖아!!" };   // [2026-11-25] 대사 기획서

    // ── 확률·시간 ───────────────────────────────────────────
    const float BoxChance = 0.05f, CritChance = 0.10f, HurtChance = 0.10f;   // [2026-10-28] 치명타·피격 10%로 상향
    const float LowHpRatio = 0.3f;
    const float MinGap = 8f;                 // 일반 대사 사이 최소 간격(초, 실제 시간)
    const float PollInterval = 0.25f;        // 남은 적·체력 등을 살피는 간격

    // ── 모양 (디자인 기준 해상도 1280×720) ─────────────────
    static readonly Color Gold = new Color(0.851f, 0.682f, 0.353f, 1f);           // #D9AE5A
    static readonly Color Ground = new Color(22f / 255f, 20f / 255f, 18f / 255f, 0.94f);
    static readonly Color PortraitBg = new Color(43f / 255f, 38f / 255f, 32f / 255f, 1f);
    static readonly Color TextColor = new Color(0.937f, 0.902f, 0.812f, 1f);      // #EFE6CF
    const float BoxW = 428f, BoxH = 122f, LeftX = 40f;
    const float FaceSize = 82f;
    const float BodySize = 16f, HeaderSize = 11f;
    const float OffsetY = 200f;              // [2026-10-28] 화면 가운데보다 200 위에 표시
    const float UiScale = 0.8f;              // [2026-10-27] 시안보다 20% 작게 (통신창 전체를 같은 비율로 축소)

    static YoungbokChatter instance;

    // UI
    RectTransform root;
    CanvasGroup group;
    TextMeshProUGUI header, body;
    RectTransform headerRt, bodyRt, barsRt, columnRt;
    Image portraitImg;

    // 상태
    Coroutine playing;
    bool showing;
    bool showingAllowedOverMap;
    float lastEndTime = -999f;

    // [2026-11-18 추가] 튜토리얼 안내 모드 — 사라지지 않고 계속 떠 있는 안내 대사 (TutorialController 가 부름)
    const string DefaultHeader = "통신 · 영복";
    static readonly Color FaceColor = new Color(1f, 1f, 1f, 0.92f);
    static readonly Color SilhouetteColor = new Color(0.06f, 0.06f, 0.07f, 0.95f);   // 정체를 숨긴 검은 얼굴
    bool guideMode;
    string guideLine;
    bool guideTop;                          // 안내 창을 화면 가운데 위에 둘지 (튜토리얼)
    const float GuideTopMargin = 28f;       // 화면 위쪽 끝에서 띄우는 거리 (1280×720 기준)

    // [2026-11-18 추가] 안내 모드 모양: 더 넓고 긴 푸른 창 (평소 잡담은 금색 그대로)
    const float GuideBoxW = 760f, GuideBoxH = 132f;
    static readonly Color GuideBlue = new Color(0.43f, 0.66f, 0.86f, 1f);          // 테두리·이름·신호 막대
    static readonly Color GuideGround = new Color(0.035f, 0.06f, 0.095f, 0.94f);   // 안쪽 판
    static readonly Color GuidePortraitBg = new Color(0.07f, 0.11f, 0.17f, 1f);
    static readonly Color GuideText = new Color(0.87f, 0.93f, 0.99f, 1f);
    Image frameImg, innerImg, scanImg, faceFrameImg, facePanelImg;
    readonly List<Image> barImgs = new List<Image>();
    RectTransform faceFrameRt;
    readonly HashSet<string> onceRun = new HashSet<string>();
    readonly HashSet<string> onceRoom = new HashSet<string>();

    Room currentRoom;
    bool inBossRoom;   // [2026-12-03] 보스가 있는 방(최종 보스 · 중간 보스)에서는 잡담 통신을 띄우지 않음
    bool CheckBossRoom() => currentRoom != null && (currentRoom.isBossRoom || currentRoom.GetComponentInChildren<BossController>() != null);
    int lastEnemyCount;
    bool sawEnemiesInRoom;
    int lastHp = -1;
    bool wasMapOpen;
    PlayerController hookedPlayer;
    float pollTimer;

    // ════════════════ 만들기 ════════════════

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => Ensure();

    static YoungbokChatter Ensure()
    {
        if (instance != null) return instance;
        var template = Resources.Load<YoungbokChatter>("YoungbokChatter");
        instance = template != null ? Instantiate(template) : new GameObject().AddComponent<YoungbokChatter>();
        instance.name = "YoungbokChatter";
        DontDestroyOnLoad(instance.gameObject);
        instance.BuildUI();
        return instance;
    }

    void OnEnable()
    {
        RoomManager.OnRoomLoaded += HandleRoomLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDisable()
    {
        RoomManager.OnRoomLoaded -= HandleRoomLoaded;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (hookedPlayer != null) hookedPlayer.OnWeaponChanged -= HandleWeaponChanged;
    }

    // 새 판(씬 다시 불러오기) → "한 판에 한 번" 기록 초기화
    void HandleSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        onceRun.Clear();
        onceRoom.Clear();
        currentRoom = null;
        lastHp = -1;
        lastEnemyCount = 0;
        sawEnemiesInRoom = false;
        EndGuide();
        HideNow();
        storyQueue.Clear();   // [2026-11-20] 새 판 — 남은 스토리 통신은 버림
    }

    // ════════════════ [2026-11-20 추가] 스토리 통신 ════════════════
    // 대본의 "(통신)" 대사·중간보스 한마디를 띄운다. 여러 줄이면 한 줄씩 차례로 (앞 줄이 사라진 뒤 다음 줄).
    // 대화·컷신·메뉴·튜토리얼 안내로 막혀 있으면 풀릴 때까지 기다리고 (최대 15초), 그래도 막히면 그 줄은 건너뛴다.
    // 스토리 줄이 떠 있는 동안에는 잡담(무기 교체·남은 적 등)이 덮어쓰지 않는다.

    /// <summary>영복 통신으로 여러 줄을 차례로 띄운다</summary>
    public static void Comm(params string[] lines) => Ensure().Enqueue(null, lines, false);

    /// <summary>한 판에 한 번만 (key 로 구분, 새 판이 시작되면 다시 나옴)</summary>
    public static void CommOnce(string key, params string[] lines)
    {
        var c = Ensure();
        if (string.IsNullOrEmpty(key) || c.onceRun.Add("story." + key)) c.Enqueue(null, lines, false);
    }

    /// <summary>영복이 아닌 인물의 한마디 (머리글 = speaker, 얼굴은 검은 실루엣)</summary>
    public static void Announce(string speaker, string line) => Ensure().Enqueue(speaker, new[] { line }, true);

    struct StoryLine { public string speaker, line; public bool silhouette; }
    readonly Queue<StoryLine> storyQueue = new Queue<StoryLine>();
    Coroutine storyRunner;
    bool storyShowing;
    const float StoryWaitMax = 15f;

    void Enqueue(string speaker, string[] lines, bool silhouette)
    {
        if (lines == null) return;
        foreach (string l in lines)
            if (!string.IsNullOrEmpty(l)) storyQueue.Enqueue(new StoryLine { speaker = speaker, line = l, silhouette = silhouette });
        if (storyRunner == null && storyQueue.Count > 0) storyRunner = StartCoroutine(StoryRun());
    }

    IEnumerator StoryRun()
    {
        while (storyQueue.Count > 0)
        {
            StoryLine s = storyQueue.Dequeue();
            float waited = 0f;
            while ((guideMode || IsBlocked(false)) && waited < StoryWaitMax) { waited += Time.unscaledDeltaTime; yield return null; }
            if (guideMode || IsBlocked(false)) continue;

            if (header != null) header.text = string.IsNullOrEmpty(s.speaker) ? DefaultHeader : s.speaker;
            if (portraitImg != null) portraitImg.color = s.silhouette ? SilhouetteColor : FaceColor;
            storyShowing = false;
            bool ok = Say(s.line, true);
            storyShowing = ok;
            while (ok && showing) yield return null;
            storyShowing = false;
            if (!guideMode)
            {
                if (header != null) header.text = DefaultHeader;
                if (portraitImg != null) portraitImg.color = FaceColor;
            }
            yield return new WaitForSecondsRealtime(0.15f);
        }
        storyRunner = null;
    }

    // ════════════════ [2026-11-18 추가] 튜토리얼 안내 ════════════════

    /// <summary>안내 대사를 띄우고 HideGuide 전까지 계속 둔다. speaker = 머리글 이름 ("???"), hideFace = 얼굴을 검은 실루엣으로</summary>
    public static void ShowGuide(string speaker, string line, bool hideFace = true, bool topCenter = false) => Ensure().StartGuide(speaker, line, hideFace, topCenter);

    /// <summary>안내 모드를 끝내고 창을 내린다 (머리글·얼굴 원래대로)</summary>
    public static void HideGuide()
    {
        if (instance != null) instance.EndGuide();
    }

    void StartGuide(string speaker, string line, bool hideFace, bool topCenter)
    {
        if (root == null) return;
        bool changed = !guideMode || line != guideLine || topCenter != guideTop;
        guideMode = true;
        guideTop = topCenter;
        SetAnchor(topCenter);
        guideLine = line;
        ApplySkin(true);
        if (header != null) header.text = speaker;   // [2026-11-18] 안내에서는 '통신' 없이 이름만
        if (portraitImg != null) portraitImg.color = hideFace ? SilhouetteColor : FaceColor;
        SetText(line);
        if (changed && !IsBlocked(false))
        {
            if (playing != null) StopCoroutine(playing);
            playing = StartCoroutine(GuideIn());
        }
    }

    void EndGuide()
    {
        if (!guideMode) return;
        guideMode = false;
        guideLine = null;
        if (header != null) header.text = DefaultHeader;
        if (portraitImg != null) portraitImg.color = FaceColor;
        guideTop = false;
        SetAnchor(false);
        ApplySkin(false);
        HideNow();
    }

    // 창 모양 바꾸기: guide = 넓고 긴 푸른 창, 아니면 원래 금색 창
    void ApplySkin(bool guide)
    {
        if (root == null) return;
        float w = guide ? GuideBoxW : BoxW, h = guide ? GuideBoxH : BoxH;
        Color line = guide ? GuideBlue : Gold;
        root.sizeDelta = new Vector2(w, h);
        if (frameImg != null) frameImg.color = line;
        if (innerImg != null) innerImg.color = guide ? GuideGround : Ground;
        if (scanImg != null) scanImg.color = new Color(line.r, line.g, line.b, 0.06f);
        if (faceFrameImg != null) faceFrameImg.color = line;
        if (facePanelImg != null) facePanelImg.color = guide ? GuidePortraitBg : PortraitBg;
        for (int i = 0; i < barImgs.Count; i++)
            barImgs[i].color = i == 3 ? new Color(line.r, line.g, line.b, 0.35f) : line;
        if (header != null) header.color = line;
        if (body != null) body.color = guide ? GuideText : TextColor;

        // 칸 배치 (얼굴은 왼쪽 끝, 글자 칸은 남은 폭)
        float innerW = w - 2f;
        if (faceFrameRt != null) faceFrameRt.anchoredPosition = new Vector2(-innerW / 2f + 12f + FaceSize / 2f, -2f);
        float colX = 12f + FaceSize + 12f;
        if (columnRt != null) columnRt.sizeDelta = new Vector2(innerW - colX - 16f, columnRt.sizeDelta.y);
    }

    // 창 기준점: 평소 = 화면 왼쪽 가운데, 안내(가운데 위) = 화면 위쪽 가운데
    void SetAnchor(bool top)
    {
        if (root == null) return;
        root.anchorMin = root.anchorMax = top ? new Vector2(0.5f, 1f) : new Vector2(0f, 0.5f);
        root.pivot = top ? new Vector2(0.5f, 1f) : new Vector2(0f, 0.5f);
        root.anchoredPosition = GuideRest();
    }

    Vector2 GuideRest() => guideTop ? new Vector2(0f, -GuideTopMargin) : new Vector2(LeftX, OffsetY);

    // 왼쪽에서 살짝 밀려 들어온 뒤 그대로 머묾
    IEnumerator GuideIn()
    {
        showing = true;
        root.gameObject.SetActive(true);
        float t = 0f;
        while (t < 0.22f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.22f);
            float e = 1f - (1f - k) * (1f - k);
            group.alpha = e;
            // 가운데 위면 위에서 살짝 내려오고, 아니면 왼쪽에서 밀려 들어옴
            root.anchoredPosition = GuideRest() + (guideTop ? new Vector2(0f, 24f * (1f - e)) : new Vector2(-30f * (1f - e), 0f));
            yield return null;
        }
        group.alpha = 1f;
        root.anchoredPosition = GuideRest();
        playing = null;
    }

    // ════════════════ 다른 스크립트가 부르는 곳 ════════════════

    /// <summary>상자를 열었을 때 (Box.cs). 처음 한 번은 확정, 이후 5%.</summary>
    public static void OnBoxOpened()
    {
        var c = Ensure();
        if (!c.onceRun.Contains("box"))
        {
            if (c.Say(LineFirstBox, false)) c.onceRun.Add("box");
        }
        else if (Random.value < BoxChance) c.Say(Pick(LinesBox), false);
    }

    /// <summary>[2026-11-09] 아이템을 주웠을 때 (Item.cs). 한 판에 한 번, 인벤토리 키 안내. 지금 못 띄우면(퍼즈·대화 중 등) 풀릴 때까지 기다렸다가 띄움.</summary>
    public static void OnItemPicked()
    {
        var c = Ensure();
        if (!c.onceRun.Add("item")) return;
        string key = KeyBindings.KeyName(KeyAction.Inventory);   // [2026-11-11] 설정의 키 이름
        c.StartCoroutine(c.SayWhenFree(string.Format(LineFirstItem, key), 30f));
    }

    IEnumerator SayWhenFree(string line, float maxWait)
    {
        for (float t = 0f; t < maxWait; t += Time.unscaledDeltaTime)
        {
            if (Say(line, true)) yield break;
            yield return null;
        }
    }

    /// <summary>레전더리 상자가 나타났을 때 (Box.cs). 매번, 떠 있는 대사를 덮어씀.</summary>
    public static void OnLegendaryBoxAppeared() => Ensure().Say(Pick(LinesLegendary), true);

    /// <summary>플레이어 공격이 치명타로 들어갔을 때 (Hitbox.cs). 5%.</summary>
    public static void OnPlayerCrit()
    {
        if (Random.value < CritChance) Ensure().Say(Pick(LinesCrit), false);
    }

    /// <summary>방 정리로 문이 열렸을 때 (Room.cs). 적이 있었던 방에서만.</summary>
    public static void OnRoomCleared(Room room)
    {
        var c = Ensure();
        if (room != c.currentRoom || !c.sawEnemiesInRoom) return;
        if (c.onceRoom.Add("clear")) c.Say(Pick(LinesRoomClear), false);
    }

    // ════════════════ 직접 살피는 것들 ════════════════

    void HandleRoomLoaded(Room room, bool isFirstRoom)
    {
        currentRoom = room;
        onceRoom.Clear();
        lastEnemyCount = 0;
        sawEnemiesInRoom = false;
        HideNow();

        inBossRoom = CheckBossRoom();   // [2026-12-03]
        if (room == null) return;
        if (inBossRoom) return;   // [2026-12-03] 보스방에서는 영복 통신 없음 (보스방 입장 대사 포함)
        if (room.GetComponentInChildren<MonsterSpawner>() != null && !onceRun.Contains("firstbattle"))
            StartCoroutine(SayLater(1.2f, LineFirstBattle, false, "firstbattle"));
    }

    IEnumerator SayLater(float delay, string line, bool priority, string onceKey)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (onceKey == "firstbattle" && onceRun.Contains(onceKey)) yield break;
        if (Say(line, priority) && onceKey == "firstbattle") onceRun.Add(onceKey);
    }

    // [2026-10-27 변경] 무기를 바꿔 들 때마다 안내 (한 판에 한 번 → 매번). 떠 있는 대사를 덮어쓰는 우선 대사
    void HandleWeaponChanged(Weapontype w)
    {
        string line = w == Weapontype.Hammer ? string.Format(LineHammer, KeyBindings.KeyName(KeyAction.Attack))   // [2026-11-11] 설정의 키 이름
                    : w == Weapontype.Glove ? LineGauntlet
                    : w == Weapontype.Sword ? LineSword : null;
        if (line != null && Random.value < WeaponLineChance) Say(line, true);   // [2026-11-25] 바꿀 때마다가 아니라 30% 확률
    }

    /// <summary>[2026-11-25] 무기를 바꿀 때 무기 대사가 나올 확률 (대사 기획서: 30%)</summary>
    const float WeaponLineChance = 0.3f;

    void Update()
    {
        // 무기 교체 이벤트 연결 (플레이어는 씬이 다시 열릴 때마다 새로 생긴다)
        var pc = PlayerController.Instance;
        if (pc != hookedPlayer)
        {
            if (hookedPlayer != null) hookedPlayer.OnWeaponChanged -= HandleWeaponChanged;
            hookedPlayer = pc;
            if (hookedPlayer != null) hookedPlayer.OnWeaponChanged += HandleWeaponChanged;
            lastHp = -1;
        }

        // 떠 있는 동안 막히면(대화·컷신 시작, 메뉴) 바로 내린다
        // [2026-11-18] 튜토리얼 안내는 잠깐 숨겼다가, 풀리면 다시 띄운다
        if (guideMode)
        {
            // [2026-11-25] GuideOverPause 가 켜져 있으면 인벤토리 등으로 시간이 멈춰도 튜토리얼 안내는 보임
            bool blocked = GuideOverPause && Time.timeScale == 0f ? IsBlockedIgnoringPause() : IsBlocked(false);
            if (blocked && playing == null && group.alpha > 0f) group.alpha = 0f;
            else if (!blocked && playing == null && (!showing || group.alpha <= 0f)) playing = StartCoroutine(GuideIn());
        }
        else if (showing && IsBlocked(showingAllowedOverMap)) HideNow();

        pollTimer -= Time.unscaledDeltaTime;
        if (pollTimer > 0f) return;
        pollTimer = PollInterval;

        PollMap();
        inBossRoom = CheckBossRoom();   // [2026-12-03] 보스가 나중에 생기는 방도 잡음
        if (inBossRoom && showing && !guideMode && !storyShowing && Time.unscaledTime > bossTipUntil) HideNow();   // 떠 있던 잡담은 내림
        if (pc == null) return;
        PollEnemies();
        PollHp(pc);
        PollGauge();
    }

    void PollMap()
    {
        bool open = MapManager.Instance != null && MapManager.Instance.IsMapOpen;
        if (open && !wasMapOpen && !onceRun.Contains("map"))
        {
            // [2026-11-01] 노드 캔버스가 열려 있는 동안에는 잡담창을 띄우지 않음 (지도 안내 대사도 끔)
            // if (Say(LineMap, false, allowOverMap: true)) onceRun.Add("map");
        }
        wasMapOpen = open;
    }

    void PollEnemies()
    {
        if (currentRoom == null) return;
        int count = 0;
        foreach (var e in FindObjectsOfType<Enemy>())
            if (e != null && e.gameObject.activeInHierarchy) count++;
        foreach (var b in FindObjectsOfType<BossController>())
            if (b != null && b.gameObject.activeInHierarchy) count++;

        if (count > 0) sawEnemiesInRoom = true;

        // 아직 나올 적이 남아 있으면(밟지 않은 스포너 등) "N 남았다"고 하지 않는다
        if (count < lastEnemyCount && count >= 1 && count <= 3 && !currentRoom.HasPendingSpawns())
        {
            string key = "left" + count;
            if (onceRoom.Add(key))
                Say(count == 3 ? LineLeft3 : count == 2 ? LineLeft2 : LineLeft1, true);
        }
        lastEnemyCount = count;
    }

    void PollHp(PlayerController pc)
    {
        Stats st = pc.GetComponent<Stats>();
        if (st == null || st.maxHp <= 0) return;
        int hp = st.currentHp;

        if (lastHp >= 0 && hp < lastHp && hp > 0)
        {
            if ((float)hp / st.maxHp < LowHpRatio && onceRoom.Add("lowhp"))
                Say(LineLowHp, false);
            else if (Random.value < HurtChance)
                Say(Pick(LinesHurt), false);
        }
        lastHp = hp;
    }

    void PollGauge()
    {
        if (onceRun.Contains("gauge") || PauseManager.Instance == null) return;
        if (PauseManager.Instance.GaugeValue >= 100f && Say(string.Format(LineGaugeFull, KeyBindings.KeyName(KeyAction.Pause)), false))
            onceRun.Add("gauge");
    }

    // ════════════════ 말하기 ════════════════

    /// <summary>[2026-11-25] 켜 두면 시간이 멈춘 동안(인벤토리 등)에도 튜토리얼 안내가 보임 — 튜토리얼 인벤토리 안 설명용</summary>
    public static bool GuideOverPause;

    static bool IsBlockedIgnoringPause()
    {
        if (CutsceneSequencer.IsAnyPlaying) return true;
        if (LobbyIntroDialogue.WaitingStory) return true;   // [2026-12-02] 로비 메인 스토리 대화가 열리기 전
        if (NPC.AnyTalking) return true;
        if (ControlsGuidePopup.IsShowing) return true;
        if (GamePause.Has(GamePause.Menu) || GamePause.Has(GamePause.GameOver)) return true;   // ESC 메뉴 · 게임오버는 여전히 가림
        return MapManager.Instance != null && MapManager.Instance.IsMapOpen;
    }

    static bool IsBlocked(bool allowOverMap)
    {
        if (CutsceneSequencer.IsAnyPlaying) return true;
        if (LobbyIntroDialogue.WaitingStory) return true;   // [2026-12-02] 로비 메인 스토리 대화가 열리기 전
        if (NPC.AnyTalking) return true;
        if (ControlsGuidePopup.IsShowing) return true;   // [2026-11-11] 조작법 창이 떠 있는 동안은 말하지 않음
        bool mapOpen = MapManager.Instance != null && MapManager.Instance.IsMapOpen;
        if (mapOpen) return !allowOverMap;
        if (Time.timeScale == 0f) return true;   // ESC 메뉴·인벤토리·게임오버 등
        return false;
    }

    // ════════════════ [2026-12-03 추가] 보스전 기믹 안내 ════════════════
    // 보스방에서는 잡담 · 스토리 통신이 꺼져 있으므로, 기믹 안내만 이 통로로 띄운다 (떠 있던 줄은 덮어씀)
    float bossTipUntil = -1f;

    /// <summary>보스전 기믹 안내 한 줄. 실제로 띄웠으면 true (대화 · 컷신 · 메뉴 중이면 false)</summary>
    public static bool BossTip(string line)
    {
        var c = Ensure();
        if (c == null || string.IsNullOrEmpty(line) || c.root == null || c.guideMode) return false;
        if (IsBlocked(false)) return false;
        if (c.header != null) c.header.text = DefaultHeader;
        if (c.portraitImg != null) c.portraitImg.color = FaceColor;
        c.SetText(line);
        c.showingAllowedOverMap = false;
        if (c.playing != null) c.StopCoroutine(c.playing);
        c.playing = c.StartCoroutine(c.Run(line.Length));
        c.bossTipUntil = Time.unscaledTime + 7f;
        return true;
    }

    /// <summary>대사를 띄운다. 실제로 띄웠으면 true.</summary>
    bool Say(string line, bool priority, bool allowOverMap = false)
    {
        if (string.IsNullOrEmpty(line) || root == null) return false;
        if (guideMode) return false;
        if (inBossRoom) return false;   // [2026-12-03] 보스방에서는 잡담 통신 없음
        if (storyShowing) return false;   // [2026-11-20] 스토리 통신이 떠 있는 동안은 잡담이 덮어쓰지 않음   // [2026-11-18] 튜토리얼 안내가 떠 있는 동안은 잡담 안 함
        if (IsBlocked(allowOverMap)) return false;
        if (!priority && (showing || Time.unscaledTime - lastEndTime < MinGap)) return false;

        SetText(line);
        showingAllowedOverMap = allowOverMap;
        if (playing != null) StopCoroutine(playing);
        playing = StartCoroutine(Run(line.Length));
        return true;
    }

    IEnumerator Run(int chars)
    {
        showing = true;
        root.gameObject.SetActive(true);
        float hold = Mathf.Clamp(2.4f + chars * 0.07f, 3f, 6f);

        // 왼쪽에서 살짝 밀려 들어옴
        float t = 0f;
        while (t < 0.22f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.22f);
            float e = 1f - (1f - k) * (1f - k);
            group.alpha = e;
            root.anchoredPosition = new Vector2(LeftX - 30f * (1f - e), OffsetY);
            yield return null;
        }
        group.alpha = 1f;
        root.anchoredPosition = new Vector2(LeftX, OffsetY);

        t = 0f;
        while (t < hold) { t += Time.unscaledDeltaTime; yield return null; }

        t = 0f;
        while (t < 0.3f)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = 1f - Mathf.Clamp01(t / 0.3f);
            yield return null;
        }
        HideNow();
    }

    void HideNow()
    {
        if (playing != null) { StopCoroutine(playing); playing = null; }
        if (showing) lastEndTime = Time.unscaledTime;
        showing = false;
        if (group != null) group.alpha = 0f;
        if (root != null) root.gameObject.SetActive(false);
    }

    static string Pick(string[] lines) => lines[Random.Range(0, lines.Length)];

    // ════════════════ UI 만들기 (시안 E) ════════════════

    void BuildUI()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;   // 노드 지도(100) 위, ESC 메뉴(500)·화면 전환(2000) 아래
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        Sprite cut = MakeCutCornerSprite();

        // 바깥 금색 테두리 (모서리 두 곳이 잘린 판)
        root = NewRect("Box", transform);
        root.anchorMin = root.anchorMax = new Vector2(0f, 0.5f);
        root.pivot = new Vector2(0f, 0.5f);
        root.sizeDelta = new Vector2(BoxW, BoxH);
        root.anchoredPosition = new Vector2(LeftX, OffsetY);
        root.localScale = Vector3.one * UiScale;   // 왼쪽 가운데 기준으로 줄어듦
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        var frame = root.gameObject.AddComponent<Image>();
        frame.sprite = cut; frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = 0.5f;
        frame.color = Gold; frame.raycastTarget = false;
        frameImg = frame;

        // 안쪽 어두운 판 + 주사선
        var inner = NewRect("Inner", root);
        Stretch(inner, 1f);
        var innerImg = inner.gameObject.AddComponent<Image>();
        innerImg.sprite = cut; innerImg.type = Image.Type.Sliced; innerImg.pixelsPerUnitMultiplier = 0.5f;
        innerImg.color = Ground; innerImg.raycastTarget = false;
        this.innerImg = innerImg;
        inner.gameObject.AddComponent<Mask>().showMaskGraphic = true;

        var scan = NewRect("Scan", inner);
        Stretch(scan, 0f);
        var scanImg = scan.gameObject.AddComponent<Image>();
        scanImg.sprite = MakeScanSprite(); scanImg.type = Image.Type.Tiled;
        scanImg.color = new Color(Gold.r, Gold.g, Gold.b, 0.06f); scanImg.raycastTarget = false;
        this.scanImg = scanImg;

        // 얼굴 칸 (금색 1px 테두리 + 가운데 맞춘 일러스트)
        const float innerW = BoxW - 2f;
        var faceFrame = NewRect("Face", inner);
        faceFrame.sizeDelta = new Vector2(FaceSize, FaceSize);
        faceFrame.anchoredPosition = new Vector2(-innerW / 2f + 12f + FaceSize / 2f, -2f);
        var ff = faceFrame.gameObject.AddComponent<Image>();
        ff.color = Gold; ff.raycastTarget = false;
        faceFrameImg = ff; faceFrameRt = faceFrame;

        var faceMask = NewRect("Mask", faceFrame);
        Stretch(faceMask, 1f);
        var fm = faceMask.gameObject.AddComponent<Image>();
        fm.color = PortraitBg; fm.raycastTarget = false;
        facePanelImg = fm;
        faceMask.gameObject.AddComponent<RectMask2D>();

        var pic = NewRect("Portrait", faceMask);
        portraitImg = pic.gameObject.AddComponent<Image>();
        portraitImg.raycastTarget = false;
        portraitImg.color = new Color(1f, 1f, 1f, 0.92f);
        if (portrait != null)
        {
            portraitImg.sprite = portrait;
            // 시안 E와 같은 자리: 원본 일러스트에서 얼굴 중심(가로 45%, 위에서 27.6%)이 칸 가운데에 오고,
            // 얼굴 영역 높이(원본의 33.8%)가 118px 이 되도록 키운다
            float aspect = portrait.rect.width / portrait.rect.height;
            float h = 118f / 0.3382f;
            float w = h * aspect;
            pic.sizeDelta = new Vector2(w, h);
            pic.anchoredPosition = new Vector2((0.5f - 0.4515f) * w, -(0.5f - 0.2757f) * h);
        }
        else portraitImg.enabled = false;

        // 오른쪽 글자 칸
        const float colX = 12f + FaceSize + 12f;
        const float colW = innerW - colX - 16f;
        columnRt = NewRect("Column", inner);
        columnRt.anchorMin = columnRt.anchorMax = new Vector2(0f, 0.5f);
        columnRt.pivot = new Vector2(0f, 0.5f);
        columnRt.sizeDelta = new Vector2(colW, 80f);
        columnRt.anchoredPosition = new Vector2(colX, -2f);

        TMP_FontAsset font = null;
        var prompt = Resources.Load<InteractPrompt>("InteractPrompt");
        if (prompt != null && prompt.labelText != null) font = prompt.labelText.font;

        header = NewText("Header", columnRt, font, HeaderSize, Gold, DefaultHeader);
        header.characterSpacing = 6f;
        headerRt = header.rectTransform;
        headerRt.anchorMin = headerRt.anchorMax = new Vector2(0f, 1f);
        headerRt.pivot = new Vector2(0f, 1f);

        // 신호 막대 4개
        barsRt = NewRect("Bars", columnRt);
        barsRt.anchorMin = barsRt.anchorMax = new Vector2(0f, 1f);
        barsRt.pivot = new Vector2(0f, 1f);
        barsRt.sizeDelta = new Vector2(14f, 10f);
        float[] hs = { 3f, 5f, 8f, 10f };
        for (int i = 0; i < 4; i++)
        {
            var b = NewRect("Bar" + i, barsRt);
            b.anchorMin = b.anchorMax = new Vector2(0f, 0f);
            b.pivot = new Vector2(0f, 0f);
            b.sizeDelta = new Vector2(2f, hs[i]);
            b.anchoredPosition = new Vector2(i * 4f, 0f);
            var bi = b.gameObject.AddComponent<Image>();
            bi.color = i == 3 ? new Color(Gold.r, Gold.g, Gold.b, 0.35f) : Gold;
            bi.raycastTarget = false;
            barImgs.Add(bi);
        }

        body = NewText("Body", columnRt, font, BodySize, TextColor, "");
        body.enableWordWrapping = true;
        body.lineSpacing = 4f;
        bodyRt = body.rectTransform;
        bodyRt.anchorMin = bodyRt.anchorMax = new Vector2(0f, 1f);
        bodyRt.pivot = new Vector2(0f, 1f);
        bodyRt.sizeDelta = new Vector2(colW, 60f);

        group.alpha = 0f;
        root.gameObject.SetActive(false);
    }

    // 머리글 + 본문 묶음이 글자 칸 가운데(세로)에 오도록 배치
    void SetText(string line)
    {
        float colW = columnRt.sizeDelta.x;
        header.ForceMeshUpdate();
        float headerW = header.preferredWidth;
        float headerH = Mathf.Max(header.preferredHeight, 12f);

        body.text = line;
        Vector2 pref = body.GetPreferredValues(line, colW, 0f);
        float bodyH = pref.y;

        const float gap = 6f;
        float total = headerH + gap + bodyH;
        columnRt.sizeDelta = new Vector2(colW, total);

        headerRt.sizeDelta = new Vector2(headerW + 2f, headerH);
        headerRt.anchoredPosition = Vector2.zero;
        barsRt.anchoredPosition = new Vector2(headerW + 10f, -(headerH - 10f) / 2f);
        bodyRt.sizeDelta = new Vector2(colW, bodyH);
        bodyRt.anchoredPosition = new Vector2(0f, -(headerH + gap));
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.layer = 5; // UI
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color, string text)
    {
        var rt = NewRect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.color = color;
        t.text = text;
        t.enableWordWrapping = false;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.raycastTarget = false;
        return t;
    }

    // 왼쪽 위·오른쪽 아래 모서리가 비스듬히 잘린 판 (9분할, 모서리 7px → 표시 14px)
    static Sprite MakeCutCornerSprite()
    {
        const int N = 32, C = 7;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                // 왼쪽 위 (x 작고 y 큼) / 오른쪽 아래 (x 크고 y 작음)
                float dTL = (fx + (N - fy)) - C;          // 0 이하면 잘림
                float dBR = ((N - fx) + fy) - C;
                float a = Mathf.Clamp01(Mathf.Min(dTL, dBR) / 1.414f + 0.5f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px); tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(9, 9, 9, 9));
        s.hideFlags = HideFlags.DontSave;
        return s;
    }

    // 4px 간격 가로줄 (위아래로 반복)
    static Sprite MakeScanSprite()
    {
        var tex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
        tex.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0) });
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, 1, 4), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.hideFlags = HideFlags.DontSave;
        return s;
    }
}
