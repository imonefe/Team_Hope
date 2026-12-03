using UnityEngine;

/// <summary>
/// [2026-12-02 추가] ShopRoom_1S 창 · 책장 연출 — ① 책장 안쪽 그늘 ② 유리창 ③ 창밖 1스테이지 배경 ④ 창밖 종이 · 먼지
/// - ① 책장 안쪽 그늘: 책장 모듈(아치 안쪽 책장) 앞에 "곱하기" 네모를 한 장씩 그려, 위(아치 안쪽 깊은 곳) · 양옆 · 아래로 갈수록
///   자연스럽게 어두워지게 한다. 아치 벽이 앞에 있어서 네모의 모서리는 벽에 가려지고 책장 부분만 어두워짐.
/// - ② 유리창: 유리창 모듈의 유리 면은 재질(ShopWindow_GlassCut)에서 잘라내 뚫어 두고, 그 자리에 반투명 유리 한 장을 그림
///   (색 · 투명도 · 반사 띠 · 가장자리 어둡게). 철제 문양틀은 그대로 앞에 남음.
/// - ③ 창밖 배경: 1스테이지(금서고) 방에서 가져온 먼 책장 · 먼지 안개 · 빛을 유리창 뒤 깊은 곳에 두고, 맨 뒤에 그라데이션 배경막
///   (빛 번짐 · 빛줄기)을 그림. 상점 모듈이 앞을 막고 있어서 유리창으로만 보임.
/// - ④ 종이 · 먼지: 1스테이지 06 방의 날리는 종이(Room1SPaperFlutter, 뒤쪽 3D 만) · 뽀얀 먼지(파티클)를 창밖 깊이에 띄움.
/// - [2026-12-02 3차] ⑤ 처마 그림자: 처마(나무 띠)가 튀어나온 바로 아래 벽에 위로 갈수록 진해지는 곱하기 띠를 층마다 한 장씩 그림.
///   창밖 배경을 1스테이지 GradRoom_06 처럼(어두운 회갈색 + 먼 돌다리 · 난간 + 반짝이는 먼지) 바꿈.
/// - 위치는 모듈의 렌더러 경계 상자에서 계산 → 모듈을 옮겨도 그늘 · 유리가 따라감.
/// - 값 조절: 인스펙터의 Settings, 또는 플레이 중 F5 패널 (왼쪽 위 "창 · 책장 ▶ F5" 버튼).
///   마음에 드는 값은 "값 복사(JSON)" → 플레이를 끈 뒤 컴포넌트 우클릭 → "클립보드의 JSON 값을 붙여넣기"
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class ShopWindowView : MonoBehaviour
{
    [Header("모듈 (비워 두면 그 연출은 안 그림)")]
    [Tooltip("아치 안쪽에 책장이 있는 모듈 (책장1 · 책장2 · 책장3)")] public Transform[] shelfModules;
    [Tooltip("유리창 모듈")] public Transform[] windowModules;
    // [2026-12-02 6차] 모듈을 새 모델로 바꿔 끼우면 위 목록에서 빠져 그늘이 안 생기던 문제 → 방 루트의 자식 중 이름으로 자동으로 찾음
    [Tooltip("켜면 방 루트 바로 아래 자식 중 이름에 아래 글자가 들어간 것을 자동으로 모듈로 씀 (위 목록은 무시). 모델을 바꿔 끼워도 그늘 · 유리 · 처마 그림자가 따라감")]
    public bool autoFindModules = true;
    [Tooltip("책장 모듈 이름에 들어가는 글자")] public string shelfKeyword = "책장";
    [Tooltip("유리창 모듈 이름에 들어가는 글자")] public string windowKeyword = "유리창";

    [Header("재질")]
    public Material shadeMaterial;      // EventHorizon/ShopNicheShade
    public Material glassMaterial;      // EventHorizon/ShopWindowGlass
    public Material backdropMaterial;   // EventHorizon/ShopWindowBackdrop

    [Header("창밖 (1스테이지 배경)")]
    [Tooltip("창밖 책장 · 안개 · 먼지 · 종이를 묶은 오브젝트. 플레이 중 '창밖 위치 옮기기' 값만큼 움직임")] public Transform outside;
    public Room1SPaperFlutter paper;
    public ParticleSystem dust;
    [Tooltip("[2026-12-02 3차] 반짝이는 금빛 먼지 (먼지 탭 값이 같이 적용됨)")] public ParticleSystem dust2;
    public Light outsideLight;

    [Header("조절 패널")]
    public KeyCode panelKey = KeyCode.F5;
    public bool panelOpen;
    public float panelScale = 1f;

    [System.Serializable]
    public class Settings
    {
        [Header("① 책장 안쪽 그늘")]
        [KoLabel("그늘 켜기", "끄면 책장이 원래 밝기로 보임")] public bool shadeOn = true;
        [KoLabel("전체 세기", "그늘 전체 진하기. 0 = 없음, 1 = 그늘 색까지 어두워짐", 0f, 1f)] public float shadeStrength = 0.75f;
        [KoLabel("그늘 색", "어두워질 때 섞이는 색 (살짝 따뜻한 어두운 갈색이 기본)")] public Color shadeColor = new Color(0.16f, 0.12f, 0.09f);
        [KoLabel("바탕 어둡게", "책장 전체에 고르게 깔리는 어둠", 0f, 1f)] public float shadeBase = 0.12f;
        [KoLabel("위쪽 어둡게", "아치 안쪽 위로 갈수록 어두워지는 정도", 0f, 1.5f)] public float shadeTop = 0.85f;
        [KoLabel("위쪽 어둠 시작 높이", "0 = 맨 아래부터, 1 = 맨 위에서만. 이 높이부터 위로 점점 어두워짐", 0f, 1f)] public float shadeTopStart = 0.35f;
        [KoLabel("아래쪽 어둡게", "바닥 쪽이 어두워지는 정도", 0f, 1.5f)] public float shadeBottom = 0.2f;
        [KoLabel("아래쪽 어둠 높이", "바닥에서 이 비율까지 어두움이 남음", 0f, 1f)] public float shadeBottomEnd = 0.2f;
        [KoLabel("양옆 어둡게", "좌우 가장자리(기둥 쪽)가 어두워지는 정도", 0f, 1.5f)] public float shadeSide = 0.5f;
        [KoLabel("양옆 어둠 퍼짐", "작을수록 가운데까지 넓게, 클수록 가장자리에만", 0.3f, 6f)] public float shadeSideCurve = 2.2f;
        [KoLabel("그늘 깊이 보정", "그늘 판을 앞(-) 뒤(+)로 옮김. 책이 그늘 앞으로 튀어나와 보이면 - 쪽으로", -1f, 1f)] public float shadeDepth = 0f;

        // [2026-12-02 3차] ⑤ 처마 그림자 — 처마 바로 아래 벽
        [Header("⑤ 처마 그림자")]
        [KoLabel("처마 그림자 켜기", "처마(튀어나온 나무 띠) 바로 아래 벽에 은은한 그림자")] public bool eaveOn = true;
        [KoLabel("그림자 세기", "0 = 없음, 1 = 그림자 색까지 어두워짐", 0f, 1f)] public float eaveStrength = 0.6f;
        [KoLabel("그림자 길이", "처마 아래로 그림자가 내려오는 길이 (월드 단위)", 0.3f, 8f)] public float eaveLength = 3f;
        [KoLabel("그림자 퍼짐", "0 = 길이 전체에 걸쳐 천천히 옅어짐, 클수록 처마 바로 밑에만 진하게", 0f, 0.95f)] public float eaveFade = 0.25f;
        [KoLabel("그림자 색", "")] public Color eaveColor = new Color(0.12f, 0.09f, 0.07f);

        [Header("② 유리창")]
        [KoLabel("유리 켜기", "끄면 유리 없이 뻥 뚫린 창")] public bool glassOn = true;
        [KoLabel("유리 색", "유리에 비치는 색")] public Color glassTint = new Color(0.55f, 0.62f, 0.68f);
        [KoLabel("유리 투명도", "0 = 완전 투명, 1 = 유리 색으로 꽉 막힘", 0f, 1f)] public float glassOpacity = 0.08f;   // [2026-12-02 5차]
        [KoLabel("반사 띠 세기", "비스듬한 반사 줄의 밝기", 0f, 1f)] public float glassSheen = 0.12f;   // [2026-12-02 5차]
        [KoLabel("반사 띠 굵기", "반사 줄 폭", 0.02f, 0.5f)] public float glassSheenWidth = 0.18f;   // [2026-12-02 5차]
        [KoLabel("반사 띠 기울기", "0 = 세로 줄, 클수록 비스듬", 0f, 1.5f)] public float glassSheenAngle = 0.35f;
        [KoLabel("가장자리 어둡게", "유리 테두리 쪽 어두운 정도", 0f, 1f)] public float glassEdge = 0f;   // [2026-12-02 5차] 틈새 그림자로 대신해서 0
        // [2026-12-02 5차] 실제 유리처럼 — 얼룩 대신 긁힘 · 위쪽 반사, 문양틀 틈새 그림자
        [KoLabel("위쪽 반사 밝기", "유리 위쪽이 하늘을 비춘 것처럼 살짝 밝아지는 정도", 0f, 1f)] public float glassReflect = 0.12f;
        [KoLabel("긁힘 양", "가는 긁힘(기스)이 생기는 비율", 0f, 1f)] public float glassScratch = 0.35f;
        [KoLabel("긁힘 밝기", "", 0f, 1f)] public float glassScratchStrength = 0.3f;
        [KoLabel("긁힘 길이", "긁힘 한 줄의 대략 길이 (월드 단위)", 0.1f, 3f)] public float glassScratchSize = 0.7f;
        [KoLabel("틈새 그림자 세기", "철제 문양틀과 유리 사이(틀 바로 옆) 그림자. 유리창 AO 텍스처를 그대로 씀", 0f, 1f)] public float glassGap = 0.75f;
        [KoLabel("틈새 그림자 부드러움", "클수록 그림자가 넓고 부드럽게 퍼짐", 0f, 4f)] public float glassGapBlur = 1.5f;
        [KoLabel("틈새 그림자 색", "")] public Color glassGapColor = new Color(0.03f, 0.025f, 0.02f);

        [Header("③ 창밖 배경")]
        [KoLabel("배경막 켜기", "맨 뒤 그라데이션 배경막")] public bool backOn = true;
        [KoLabel("배경막 위 색", "위쪽 색 (어두운 천장 쪽)")] public Color backTop = new Color(0.07f, 0.09f, 0.14f);   // [2026-12-02 4차] GradRoom_06 환경광(푸른 어둠)
        [KoLabel("배경막 아래 색", "아래쪽 색")] public Color backBottom = new Color(0.11f, 0.11f, 0.1f);   // [2026-12-02 4차] GradRoom_06 안개 색 쪽
        [KoLabel("빛 번짐 색", "배경 속 빛 번짐 · 빛줄기 색")] public Color backGlow = new Color(1f, 0.9f, 0.72f);   // [2026-12-02 4차] GradRoom_06 빛줄기(VolSpot_A) 색
        [KoLabel("빛 번짐 가로 위치", "0 = 왼쪽, 1 = 오른쪽", 0f, 1f)] public float glowX = 0.5f;
        [KoLabel("빛 번짐 높이", "0 = 아래, 1 = 위", 0f, 1f)] public float glowY = 0.62f;
        [KoLabel("빛 번짐 크기", "번짐 반지름 (배경막 비율)", 0.05f, 1f)] public float glowSize = 0.45f;   // [2026-12-02 3차]
        [KoLabel("빛 번짐 세기", "", 0f, 3f)] public float glowStrength = 0.3f;   // [2026-12-02 4차]
        [KoLabel("빛줄기 세기", "위에서 비스듬히 내려오는 옅은 빛줄기", 0f, 2f)] public float shaftStrength = 0.45f;   // [2026-12-02 4차] GradRoom_06 빛줄기처럼
        [KoLabel("빛줄기 개수", "", 1f, 12f)] public float shaftCount = 5f;
        [KoLabel("빛줄기 기울기", "", -1f, 1f)] public float shaftTilt = 0.18f;
        [KoLabel("배경막 밝기", "배경막 전체 밝기 배율", 0f, 3f)] public float backBrightness = 1f;
        [KoLabel("배경막 거리 (z)", "배경막이 놓이는 깊이 (월드 z)", 50f, 200f)] public float backZ = 110f;
        [KoLabel("창밖 위치 옮기기", "창밖 책장 · 안개 · 먼지 · 종이 묶음을 이만큼 옮김 (플레이 중에만)")] public Vector3 outsideOffset = Vector3.zero;
        [KoLabel("창밖 빛 켜기", "창밖 책장을 비추는 점 조명")] public bool outLightOn = true;
        [KoLabel("창밖 빛 세기", "", 0f, 80f)] public float outLightIntensity = 15f;
        [KoLabel("창밖 빛 범위", "", 5f, 100f)] public float outLightRange = 40f;
        [KoLabel("창밖 빛 색", "")] public Color outLightColor = new Color(1f, 0.82f, 0.62f);
        [KoLabel("안개 색 덮어쓰기", "켜면 방 RoomLighting 의 안개 색을 바꿈 (멀리 있는 창밖이 주로 바뀜, 1스테이지처럼 어두운 안개)")] public bool fogOn = true;   // [2026-12-02 3차] GradRoom_06 안개 색으로 (먼 다리가 어둡게 묻힘)
        [KoLabel("안개 색", "")] public Color fogColor = new Color(0.0925f, 0.0925f, 0.085f);   // [2026-12-02 3차] GradRoom_06 의 RoomLighting 안개 색
        // [2026-12-02 4차] 안개 얕게 — 안개가 시작 · 끝나는 거리를 뒤로 밀어 먼 창밖만 옅게 묻히게
        [KoLabel("안개 거리 덮어쓰기", "켜면 아래 시작 · 끝 거리로 안개를 씀 (카메라에서 거리). 시작을 멀리 할수록 안개가 얕아짐")] public bool fogDistOn = true;
        [KoLabel("안개 시작 거리", "이 거리까지는 안개 없음 (상점 모듈은 약 63~80)", 0f, 300f)] public float fogStart = 85f;
        [KoLabel("안개 끝 거리", "이 거리에서 안개 색으로 완전히 덮임", 10f, 600f)] public float fogEnd = 280f;

        [Header("④ 종이 · 먼지")]
        [KoLabel("종이 켜기", "")] public bool paperOn = true;
        [KoLabel("종이 양", "화면 전체 깊이에 뿌리는 종이 수 (창으로 보이는 건 그중 일부)", 0f, 60f)] public float paperAmount = 30f;
        [KoLabel("종이 크기 배율", "", 0.3f, 3f)] public float paperSize = 2f;
        [KoLabel("바람 배율", "옆으로 날리는 속도", 0f, 3f)] public float paperWind = 1f;
        [KoLabel("떨어짐 배율", "아래로 떨어지는 속도", 0f, 3f)] public float paperFall = 1f;
        [KoLabel("종이 밝기", "", 0.2f, 1.5f)] public float paperBrightness = 0.85f;
        [KoLabel("먼지 켜기", "")] public bool dustOn = true;
        [KoLabel("먼지 양 배율", "", 0f, 4f)] public float dustAmount = 1f;
        [KoLabel("먼지 크기 배율", "", 0.2f, 4f)] public float dustSize = 1.8f;
        [KoLabel("먼지 진하기 배율", "", 0f, 3f)] public float dustAlpha = 1f;

        public void CopyShade(Settings o)
        {
            shadeOn = o.shadeOn; shadeStrength = o.shadeStrength; shadeColor = o.shadeColor; shadeBase = o.shadeBase; shadeTop = o.shadeTop;
            shadeTopStart = o.shadeTopStart; shadeBottom = o.shadeBottom; shadeBottomEnd = o.shadeBottomEnd; shadeSide = o.shadeSide;
            shadeSideCurve = o.shadeSideCurve; shadeDepth = o.shadeDepth;
            eaveOn = o.eaveOn; eaveStrength = o.eaveStrength; eaveLength = o.eaveLength; eaveFade = o.eaveFade; eaveColor = o.eaveColor;   // [2026-12-02 3차]
        }
        public void CopyGlass(Settings o)
        {
            glassOn = o.glassOn; glassTint = o.glassTint; glassOpacity = o.glassOpacity; glassSheen = o.glassSheen;
            glassSheenWidth = o.glassSheenWidth; glassSheenAngle = o.glassSheenAngle; glassEdge = o.glassEdge;
            glassReflect = o.glassReflect; glassScratch = o.glassScratch; glassScratchStrength = o.glassScratchStrength; glassScratchSize = o.glassScratchSize;   // [2026-12-02 5차]
            glassGap = o.glassGap; glassGapBlur = o.glassGapBlur; glassGapColor = o.glassGapColor;
        }
        public void CopyBack(Settings o)
        {
            backOn = o.backOn; backTop = o.backTop; backBottom = o.backBottom; backGlow = o.backGlow; glowX = o.glowX; glowY = o.glowY;
            glowSize = o.glowSize; glowStrength = o.glowStrength; shaftStrength = o.shaftStrength; shaftCount = o.shaftCount; shaftTilt = o.shaftTilt;
            backBrightness = o.backBrightness; backZ = o.backZ; outsideOffset = o.outsideOffset; outLightOn = o.outLightOn;
            outLightIntensity = o.outLightIntensity; outLightRange = o.outLightRange; outLightColor = o.outLightColor; fogOn = o.fogOn; fogColor = o.fogColor; fogDistOn = o.fogDistOn; fogStart = o.fogStart; fogEnd = o.fogEnd;   // [2026-12-02 4차]
        }
        public void CopyFx(Settings o)
        {
            paperOn = o.paperOn; paperAmount = o.paperAmount; paperSize = o.paperSize; paperWind = o.paperWind; paperFall = o.paperFall;
            paperBrightness = o.paperBrightness; dustOn = o.dustOn; dustAmount = o.dustAmount; dustSize = o.dustSize; dustAlpha = o.dustAlpha;
        }
    }

    public Settings settings = new Settings();

    // 모듈 모양 (모듈 로컬 · 원본 FBX 기준, 렌더러 경계 상자의 앞면/바닥에서 잰 값)
    //   경계 상자 앞면(z 최소) = 처마 끝, 책장 앞면은 거기서 7.33 뒤, 유리 면은 8.16 뒤. 아치 안쪽 폭 약 7, 높이 약 15
    const float FrontToShelf = 7.39f;   // 책(3.61~) 바로 앞, 책장 틀(3.39) 바로 뒤
    const float FrontToGlass = 8.09f;   // 원래 유리 면(8.16) 바로 앞, 철제 문양틀(7.94) 뒤
    const float OpeningW = 7.0f, OpeningH = 15.2f;
    const float FrontToWall = 3.94f;    // [2026-12-02 3차] 아치 벽 앞면 (처마 끝에서 3.94 뒤)
    const float EaveStart = 15.77f;     // [2026-12-02 3차] 처마가 벽에서 시작하는 높이 (모듈 바닥에서)

    // [2026-12-02 3차] 같은 높이(층)의 모듈 경계 상자를 하나로 합침
    static void AddTier(System.Collections.Generic.Dictionary<int, Bounds> tiers, Transform[] mods)
    {
        if (mods == null) return;
        foreach (Transform t in mods)
        {
            if (!ModuleBounds(t, out Bounds b)) continue;
            int key = Mathf.RoundToInt(b.min.y);
            if (tiers.TryGetValue(key, out Bounds acc)) { acc.Encapsulate(b); tiers[key] = acc; }
            else tiers[key] = b;
        }
    }

    static readonly int IdShadeColor = Shader.PropertyToID("_ShadeColor");
    static readonly int IdStrength = Shader.PropertyToID("_Strength");
    static readonly int IdBase = Shader.PropertyToID("_Base");
    static readonly int IdTopDark = Shader.PropertyToID("_TopDark");
    static readonly int IdTopStart = Shader.PropertyToID("_TopStart");
    static readonly int IdBottomDark = Shader.PropertyToID("_BottomDark");
    static readonly int IdBottomEnd = Shader.PropertyToID("_BottomEnd");
    static readonly int IdSideDark = Shader.PropertyToID("_SideDark");
    static readonly int IdSideCurve = Shader.PropertyToID("_SideCurve");
    static readonly int IdTint = Shader.PropertyToID("_Tint");
    static readonly int IdOpacity = Shader.PropertyToID("_Opacity");
    static readonly int IdSheen = Shader.PropertyToID("_Sheen");
    static readonly int IdSheenWidth = Shader.PropertyToID("_SheenWidth");
    static readonly int IdSheenAngle = Shader.PropertyToID("_SheenAngle");
    static readonly int IdEdgeDark = Shader.PropertyToID("_EdgeDark");
    static readonly int IdReflect = Shader.PropertyToID("_Reflect");             // [2026-12-02 5차]
    static readonly int IdScratchAmount = Shader.PropertyToID("_ScratchAmount");
    static readonly int IdScratchStrength = Shader.PropertyToID("_ScratchStrength");
    static readonly int IdScratchSize = Shader.PropertyToID("_ScratchSize");
    static readonly int IdGapShadow = Shader.PropertyToID("_GapShadow");
    static readonly int IdGapBlur = Shader.PropertyToID("_GapBlur");
    static readonly int IdGapColor = Shader.PropertyToID("_GapColor");
    static readonly int IdTopColor = Shader.PropertyToID("_TopColor");
    static readonly int IdBottomColor = Shader.PropertyToID("_BottomColor");
    static readonly int IdGlowColor = Shader.PropertyToID("_GlowColor");
    static readonly int IdGlowPos = Shader.PropertyToID("_GlowPos");
    static readonly int IdGlowSize = Shader.PropertyToID("_GlowSize");
    static readonly int IdGlowStrength = Shader.PropertyToID("_GlowStrength");
    static readonly int IdShaftStrength = Shader.PropertyToID("_ShaftStrength");
    static readonly int IdShaftCount = Shader.PropertyToID("_ShaftCount");
    static readonly int IdShaftTilt = Shader.PropertyToID("_ShaftTilt");
    static readonly int IdBrightness = Shader.PropertyToID("_Brightness");

    Mesh quad;
    MaterialPropertyBlock mpbShade, mpbGlass, mpbBack, mpbEave;   // [2026-12-02 3차] mpbEave

    // 플레이 중 원래 값 (배율 계산 · 되돌리기용)
    bool rtReady;
    Vector3 outsideOrig;
    Vector2 paperSizeOrig, paperWindOrig, paperFallOrig;
    DustOrig dustO, dust2O;   // [2026-12-02 3차] 먼지 2종
    struct DustOrig { public bool ok; public float rate, size; public ParticleSystem.MinMaxGradient grad; }
    RoomLighting roomLight; Color fogOrig; bool fogDistOrig; float fogStartOrig, fogEndOrig;   // [2026-12-02 4차] 안개 거리

    Vector2 panelScroll;
    int panelTab;
    static Texture2D panelBg;
    static readonly string[] TabNames = { "그늘", "유리창", "창밖 배경", "종이 · 먼지" };   // [2026-12-02 3차] 책장 그늘 + 처마 그림자

    // ═════════════════════════ 수명 ═════════════════════════

    void OnDisable()
    {
        RestoreRuntime();
        if (quad != null)
        {
            if (Application.isPlaying) Destroy(quad); else DestroyImmediate(quad);
            quad = null;
        }
    }

    bool SkipPreviewCopyDuringPlay()
    {
#if UNITY_EDITOR
        return Application.isPlaying && UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene);
#else
        return false;
#endif
    }

    void Update()
    {
        if (!Application.isPlaying || SkipPreviewCopyDuringPlay()) return;
        try { if (false /* [2026-12-03] 조절 창 단축키 제거 */) panelOpen = !panelOpen; }
        catch { /* 새 Input System 만 쓰는 프로젝트면 패널 키만 포기 */ }
    }

    void LateUpdate()
    {
        if (SkipPreviewCopyDuringPlay()) return;
        if (Application.isPlaying) ApplyRuntime();
        Draw();
    }

    int DrawLayer()
    {
        int l = LayerMask.NameToLayer("Room3D");
        return l >= 0 ? l : gameObject.layer;
    }

    void EnsureQuad()
    {
        if (quad != null) return;
        quad = new Mesh { name = "ShopWindowView Quad (자동 생성)", hideFlags = HideFlags.HideAndDontSave };
        quad.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f) };
        quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        quad.RecalculateBounds();
    }

    static bool ModuleBounds(Transform t, out Bounds b)
    {
        b = default;
        if (t == null || !t.gameObject.activeInHierarchy) return false;
        var r = t.GetComponentInChildren<Renderer>();
        if (r == null) return false;
        b = r.bounds;
        return true;
    }

    // [2026-12-02 6차] 모듈 자동 찾기 (1초마다, 또는 자식 수가 바뀌면 다시 찾음)
    Transform[] autoShelf, autoWindow;
    float autoTimer; int autoChildCount = -1;
    readonly System.Collections.Generic.List<Transform> tmpShelf = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Transform> tmpWindow = new System.Collections.Generic.List<Transform>();

    void RefreshModules()
    {
        Transform root = transform.parent != null ? transform.parent : transform;
        float now = Time.realtimeSinceStartup;
        if (autoShelf != null && root.childCount == autoChildCount && now < autoTimer) return;
        autoTimer = now + 1f; autoChildCount = root.childCount;
        tmpShelf.Clear(); tmpWindow.Clear();
        for (int i = 0; i < root.childCount; i++)
        {
            Transform c = root.GetChild(i);
            string n = c.name;
            if ((!string.IsNullOrEmpty(windowKeyword) && n.Contains(windowKeyword)) || n.Contains("GlassWindow")) { if (c.GetComponentInChildren<Renderer>() != null) tmpWindow.Add(c); }   // [2026-12-02] English module names also found ([2026-12-03] 주석이 코드를 덮어 컴파일 오류 → 주석을 줄 끝으로)
            else if ((!string.IsNullOrEmpty(shelfKeyword) && n.Contains(shelfKeyword)) || n.Contains("Bookshelf")) { if (c.GetComponentInChildren<Renderer>() != null) tmpShelf.Add(c); }   // [2026-12-02] English module names also found
        }
        autoShelf = tmpShelf.ToArray(); autoWindow = tmpWindow.ToArray();
    }

    Transform[] Shelves() { if (!autoFindModules) return shelfModules; RefreshModules(); return autoShelf; }
    Transform[] Windows() { if (!autoFindModules) return windowModules; RefreshModules(); return autoWindow; }

    // ═════════════════════════ 그리기 (편집 중 · 플레이 중 모두) ═════════════════════════

    void Draw()
    {
        Settings s = settings;
        Transform[] shelfModules = Shelves();     // [2026-12-02 6차] 자동 찾기 결과 (끄면 인스펙터 목록)
        Transform[] windowModules = Windows();
        EnsureQuad();
        int layer = DrawLayer();

        // ① 책장 안쪽 그늘 (곱하기)
        if (s.shadeOn && shadeMaterial != null && shelfModules != null)
        {
            if (mpbShade == null) mpbShade = new MaterialPropertyBlock();
            mpbShade.SetColor(IdShadeColor, s.shadeColor);
            mpbShade.SetFloat(IdStrength, s.shadeStrength);
            mpbShade.SetFloat(IdBase, s.shadeBase);
            mpbShade.SetFloat(IdTopDark, s.shadeTop);
            mpbShade.SetFloat(IdTopStart, s.shadeTopStart);
            mpbShade.SetFloat(IdBottomDark, s.shadeBottom);
            mpbShade.SetFloat(IdBottomEnd, s.shadeBottomEnd);
            mpbShade.SetFloat(IdSideDark, s.shadeSide);
            mpbShade.SetFloat(IdSideCurve, s.shadeSideCurve);
            foreach (Transform t in shelfModules)
            {
                if (!ModuleBounds(t, out Bounds b)) continue;
                Vector3 c = new Vector3(b.center.x, b.min.y + OpeningH * 0.5f, b.min.z + FrontToShelf + s.shadeDepth);
                Matrix4x4 m = Matrix4x4.TRS(c, Quaternion.identity, new Vector3(OpeningW * 0.5f, OpeningH * 0.5f, 1f));
                Graphics.DrawMesh(quad, m, shadeMaterial, layer, null, 0, mpbShade, false, false, false);
            }
        }

        // [2026-12-02 3차] ⑤ 처마 그림자 — 층(모듈 바닥 높이)마다 모듈들의 가로 범위 전체에 한 장. 처마가 벽에서 시작하는 높이(바닥 +15.77)에서 아래로
        if (s.eaveOn && shadeMaterial != null)
        {
            if (mpbEave == null) mpbEave = new MaterialPropertyBlock();
            mpbEave.SetColor(IdShadeColor, s.eaveColor);
            mpbEave.SetFloat(IdStrength, s.eaveStrength);
            mpbEave.SetFloat(IdBase, 0f);
            mpbEave.SetFloat(IdTopDark, 1f);
            mpbEave.SetFloat(IdTopStart, s.eaveFade);
            mpbEave.SetFloat(IdBottomDark, 0f);
            mpbEave.SetFloat(IdBottomEnd, 0.001f);
            mpbEave.SetFloat(IdSideDark, 0f);
            mpbEave.SetFloat(IdSideCurve, 1f);
            var tiers = new System.Collections.Generic.Dictionary<int, Bounds>();
            AddTier(tiers, shelfModules); AddTier(tiers, windowModules);
            foreach (var kv in tiers)
            {
                Bounds b = kv.Value;   // x = 층 전체 가로 범위, min.y = 모듈 바닥, min.z = 처마 끝
                float top = b.min.y + EaveStart;
                float len = Mathf.Max(0.1f, s.eaveLength);
                Vector3 c = new Vector3(b.center.x, top - len * 0.5f, b.min.z + FrontToWall - 0.03f);
                Matrix4x4 m = Matrix4x4.TRS(c, Quaternion.identity, new Vector3(b.extents.x, len * 0.5f, 1f));
                Graphics.DrawMesh(quad, m, shadeMaterial, layer, null, 0, mpbEave, false, false, false);
            }
        }

        // ② 유리 (반투명)
        if (s.glassOn && glassMaterial != null && windowModules != null)
        {
            if (mpbGlass == null) mpbGlass = new MaterialPropertyBlock();
            mpbGlass.SetColor(IdTint, s.glassTint);
            mpbGlass.SetFloat(IdOpacity, s.glassOpacity);
            mpbGlass.SetFloat(IdSheen, s.glassSheen);
            mpbGlass.SetFloat(IdSheenWidth, s.glassSheenWidth);
            mpbGlass.SetFloat(IdSheenAngle, s.glassSheenAngle);
            mpbGlass.SetFloat(IdEdgeDark, s.glassEdge);
            mpbGlass.SetFloat(IdReflect, s.glassReflect);                     // [2026-12-02 5차]
            mpbGlass.SetFloat(IdScratchAmount, s.glassScratch);
            mpbGlass.SetFloat(IdScratchStrength, s.glassScratchStrength);
            mpbGlass.SetFloat(IdScratchSize, s.glassScratchSize);
            mpbGlass.SetFloat(IdGapShadow, s.glassGap);
            mpbGlass.SetFloat(IdGapBlur, s.glassGapBlur);
            mpbGlass.SetColor(IdGapColor, s.glassGapColor);
            foreach (Transform t in windowModules)
            {
                if (!ModuleBounds(t, out Bounds b)) continue;
                Vector3 c = new Vector3(b.center.x, b.min.y + OpeningH * 0.5f, b.min.z + FrontToGlass);
                Matrix4x4 m = Matrix4x4.TRS(c, Quaternion.identity, new Vector3(OpeningW * 0.5f, OpeningH * 0.5f, 1f));
                Graphics.DrawMesh(quad, m, glassMaterial, layer, null, 0, mpbGlass, false, false, false);
            }
        }

        // ③ 맨 뒤 배경막 (유리창들 가운데 뒤쪽)
        if (s.backOn && backdropMaterial != null)
        {
            if (mpbBack == null) mpbBack = new MaterialPropertyBlock();
            mpbBack.SetColor(IdTopColor, s.backTop);
            mpbBack.SetColor(IdBottomColor, s.backBottom);
            mpbBack.SetColor(IdGlowColor, s.backGlow);
            mpbBack.SetVector(IdGlowPos, new Vector4(s.glowX, s.glowY, 0f, 0f));
            mpbBack.SetFloat(IdGlowSize, s.glowSize);
            mpbBack.SetFloat(IdGlowStrength, s.glowStrength);
            mpbBack.SetFloat(IdShaftStrength, s.shaftStrength);
            mpbBack.SetFloat(IdShaftCount, s.shaftCount);
            mpbBack.SetFloat(IdShaftTilt, s.shaftTilt);
            mpbBack.SetFloat(IdBrightness, s.backBrightness);
            Vector3 c = new Vector3(21f, 8f, s.backZ);
            int n = 0; float sx = 0f, sy = 0f;
            if (windowModules != null)
                foreach (Transform t in windowModules)
                    if (ModuleBounds(t, out Bounds b)) { sx += b.center.x; sy += b.center.y; n++; }
            if (n > 0) { c.x = sx / n; c.y = sy / n; }
            // 깊이가 멀수록 창으로 보이는 범위가 넓어지므로 크기를 깊이에 비례해서 키움
            float half = Mathf.Max(60f, s.backZ * 0.9f);
            Matrix4x4 m = Matrix4x4.TRS(c, Quaternion.identity, new Vector3(half * 1.4f, half, 1f));
            Graphics.DrawMesh(quad, m, backdropMaterial, layer, null, 0, mpbBack, false, false, false);
        }
    }

    // ═════════════════════════ 플레이 중에만: 종이 · 먼지 · 창밖 빛 · 위치 · 안개 ═════════════════════════

    void ApplyRuntime()
    {
        Settings s = settings;
        if (!rtReady)
        {
            rtReady = true;
            if (outside != null) outsideOrig = outside.localPosition;
            if (paper != null) { paperSizeOrig = paper.size; paperWindOrig = paper.windX; paperFallOrig = paper.fallY; }
            dustO = CaptureDust(dust); dust2O = CaptureDust(dust2);   // [2026-12-02 3차]
            roomLight = GetComponentInParent<RoomLighting>();
            if (roomLight != null) { fogOrig = roomLight.fogColor; fogDistOrig = roomLight.overrideFogDistance; fogStartOrig = roomLight.fogStart; fogEndOrig = roomLight.fogEnd; }   // [2026-12-02 4차]
        }

        if (outside != null) outside.localPosition = outsideOrig + s.outsideOffset;

        if (paper != null)
        {
            paper.enabled = s.paperOn;
            paper.frontAmount = 0;                                  // 앞쪽(2D) 종이는 안 씀 — 창 뒤로만
            paper.farAmount = Mathf.RoundToInt(s.paperAmount);
            paper.size = paperSizeOrig * s.paperSize;
            paper.windX = paperWindOrig * s.paperWind;
            paper.fallY = paperFallOrig * s.paperFall;
            paper.brightness = s.paperBrightness;
        }

        ApplyDust(dust, dustO); ApplyDust(dust2, dust2O);   // [2026-12-02 3차]

        if (outsideLight != null)
        {
            outsideLight.enabled = s.outLightOn;
            outsideLight.intensity = s.outLightIntensity;
            outsideLight.range = s.outLightRange;
            outsideLight.color = s.outLightColor;
        }

        if (roomLight != null)
        {
            roomLight.fogColor = s.fogOn ? s.fogColor : fogOrig;
            // [2026-12-02 4차] 안개 거리 (얕게)
            roomLight.overrideFogDistance = s.fogDistOn || fogDistOrig;
            roomLight.fogStart = s.fogDistOn ? s.fogStart : fogStartOrig;
            roomLight.fogEnd = s.fogDistOn ? Mathf.Max(s.fogEnd, s.fogStart + 1f) : fogEndOrig;
        }
    }

    // [2026-12-02 3차] 먼지 파티클 원래 값 기억 · 배율 적용 (먼지 2종 공통)
    static DustOrig CaptureDust(ParticleSystem ps)
    {
        var o = new DustOrig();
        if (ps == null) return o;
        var main = ps.main; var em = ps.emission;
        o.ok = true; o.rate = em.rateOverTimeMultiplier; o.size = main.startSizeMultiplier; o.grad = main.startColor;
        return o;
    }

    void ApplyDust(ParticleSystem ps, DustOrig o)
    {
        if (ps == null || !o.ok) return;
        Settings s = settings;
        var em = ps.emission; var main = ps.main;
        em.enabled = s.dustOn;
        em.rateOverTimeMultiplier = o.rate * s.dustAmount;
        main.startSizeMultiplier = o.size * s.dustSize;
        // 진하기: 처음 색(단색 / 두 색 사이 무작위)의 알파에 배율을 곱함
        if (o.grad.mode == ParticleSystemGradientMode.Color)
            main.startColor = MulAlpha(o.grad.color, s.dustAlpha);
        else if (o.grad.mode == ParticleSystemGradientMode.TwoColors)
            main.startColor = new ParticleSystem.MinMaxGradient(MulAlpha(o.grad.colorMin, s.dustAlpha), MulAlpha(o.grad.colorMax, s.dustAlpha));
        if (s.dustOn && !ps.isPlaying) ps.Play();
    }

    static Color MulAlpha(Color c, float k) { c.a = Mathf.Clamp01(c.a * k); return c; }

    void RestoreRuntime()
    {
        if (!rtReady) return;
        rtReady = false;
        if (outside != null) outside.localPosition = outsideOrig;
        if (roomLight != null) { roomLight.fogColor = fogOrig; roomLight.overrideFogDistance = fogDistOrig; roomLight.fogStart = fogStartOrig; roomLight.fogEnd = fogEndOrig; }   // [2026-12-02 4차]
    }

    // ═════════════════════════ 값 복사 · 붙여넣기 · 기본값 ═════════════════════════

    [ContextMenu("현재 값을 클립보드에 복사 (JSON)")]
    void CopyJson()
    {
        GUIUtility.systemCopyBuffer = JsonUtility.ToJson(settings, true);
        Debug.Log("[ShopWindowView] 현재 값을 클립보드에 복사했습니다. 플레이를 끈 뒤 컴포넌트 우클릭 → '클립보드의 JSON 값을 붙여넣기' 로 되돌릴 수 있습니다.");
    }

    [ContextMenu("클립보드의 JSON 값을 붙여넣기")]
    void PasteJson()
    {
        string txt = GUIUtility.systemCopyBuffer;
        int i = txt != null ? txt.IndexOf('{') : -1;
        if (i < 0) { Debug.LogWarning("[ShopWindowView] 클립보드에 JSON 값이 없습니다."); return; }
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "창 · 책장 값 붙여넣기");
#endif
        JsonUtility.FromJsonOverwrite(txt.Substring(i), settings);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("전부 기본값으로")]
    void ResetAllDefaults()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "창 · 책장 기본값");
#endif
        settings = new Settings();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    void ResetTabDefaults(int tab)
    {
        var d = new Settings();
        if (tab == 0) settings.CopyShade(d);
        else if (tab == 1) settings.CopyGlass(d);
        else if (tab == 2) settings.CopyBack(d);
        else settings.CopyFx(d);
    }

    // ═════════════════════════ 조절 패널 (F5) ═════════════════════════

    void OnGUI_Removed()   // [2026-12-03] 조절 창 제거 — 이름을 바꿔 유니티가 더는 부르지 않음
    {
        if (!Application.isPlaying || SkipPreviewCopyDuringPlay()) return;
        if (!Application.isEditor && !Debug.isDebugBuild) return;

        float sc = Mathf.Clamp(panelScale * Screen.height / 1080f, 0.7f, 2.5f);
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));

        const float W = 380f;
        if (!panelOpen)
        {
            if (GUI.Button(new Rect(8f, 36f, 120f, 24f), "창 · 책장 ▶ " + panelKey)) panelOpen = true;   // 랜턴 버튼(8, 8) 바로 아래
            GUI.matrix = old;
            return;
        }

        const float top = 64f;
        float h = Mathf.Clamp(Screen.height / sc - top - 8f, 260f, 720f);
        Rect r = new Rect(8f, top, W, h);
        if (panelBg == null)
        {
            panelBg = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            panelBg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.96f));
            panelBg.Apply();
        }
        GUI.DrawTexture(r, panelBg);
        GUI.Box(r, "창 · 책장   " + panelKey + " = 닫기");
        GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 26f, r.width - 16f, r.height - 32f));
        panelTab = GUILayout.SelectionGrid(panelTab, TabNames, 4);
        panelScroll = GUILayout.BeginScrollView(panelScroll, GUILayout.ExpandHeight(true));
        switch (panelTab)
        {
            case 0: PanelShade(); break;
            case 1: PanelGlass(); break;
            case 2: PanelBack(); break;
            default: PanelFx(); break;
        }
        GUILayout.Space(6f);
        GUILayout.Label("값은 플레이를 끄면 사라집니다. 마음에 드는 값은 아래 '값 복사(JSON)' 으로 복사해 두세요.");
        GUILayout.EndScrollView();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("이 탭 기본값으로")) ResetTabDefaults(panelTab);
        if (GUILayout.Button("전부 기본값으로")) settings = new Settings();
        if (GUILayout.Button("값 복사(JSON)")) CopyJson();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        GUI.matrix = old;
    }

    void PanelShade()
    {
        Settings s = settings;
        GUILayout.Label("— 처마 그림자 (나무 띠 바로 아래 벽) —");   // [2026-12-02 3차]
        s.eaveOn = GUILayout.Toggle(s.eaveOn, "처마 그림자 켜기");
        s.eaveStrength = Sl("그림자 세기", s.eaveStrength, 0f, 1f);
        s.eaveLength = Sl("그림자 길이", s.eaveLength, 0.3f, 8f);
        s.eaveFade = Sl("그림자 퍼짐", s.eaveFade, 0f, 0.95f);
        s.eaveColor = ColSl("그림자 색", s.eaveColor);
        GUILayout.Space(6f);
        GUILayout.Label("— 책장 안쪽 그늘 —");
        s.shadeOn = GUILayout.Toggle(s.shadeOn, "책장 안쪽 그늘 켜기");
        s.shadeStrength = Sl("전체 세기", s.shadeStrength, 0f, 1f);
        s.shadeColor = ColSl("그늘 색", s.shadeColor);
        s.shadeBase = Sl("바탕 어둡게", s.shadeBase, 0f, 1f);
        GUILayout.Label("— 그라데이션 —");
        s.shadeTop = Sl("위쪽 어둡게", s.shadeTop, 0f, 1.5f);
        s.shadeTopStart = Sl("위쪽 어둠 시작 높이", s.shadeTopStart, 0f, 1f);
        s.shadeBottom = Sl("아래쪽 어둡게", s.shadeBottom, 0f, 1.5f);
        s.shadeBottomEnd = Sl("아래쪽 어둠 높이", s.shadeBottomEnd, 0f, 1f);
        s.shadeSide = Sl("양옆 어둡게", s.shadeSide, 0f, 1.5f);
        s.shadeSideCurve = Sl("양옆 어둠 퍼짐", s.shadeSideCurve, 0.3f, 6f);
        s.shadeDepth = Sl("그늘 깊이 보정", s.shadeDepth, -1f, 1f);
    }

    void PanelGlass()
    {
        Settings s = settings;
        s.glassOn = GUILayout.Toggle(s.glassOn, "유리 켜기");
        s.glassTint = ColSl("유리 색", s.glassTint);
        s.glassOpacity = Sl("유리 투명도", s.glassOpacity, 0f, 1f);
        s.glassSheen = Sl("반사 띠 세기", s.glassSheen, 0f, 1f);
        s.glassSheenWidth = Sl("반사 띠 굵기", s.glassSheenWidth, 0.02f, 0.5f);
        s.glassSheenAngle = Sl("반사 띠 기울기", s.glassSheenAngle, 0f, 1.5f);
        s.glassEdge = Sl("가장자리 어둡게", s.glassEdge, 0f, 1f);
        s.glassReflect = Sl("위쪽 반사 밝기", s.glassReflect, 0f, 1f);   // [2026-12-02 5차]
        GUILayout.Label("— 긁힘 (기스) —");
        s.glassScratch = Sl("긁힘 양", s.glassScratch, 0f, 1f);
        s.glassScratchStrength = Sl("긁힘 밝기", s.glassScratchStrength, 0f, 1f);
        s.glassScratchSize = Sl("긁힘 길이", s.glassScratchSize, 0.1f, 3f);
        GUILayout.Label("— 문양틀 틈새 그림자 —");
        s.glassGap = Sl("틈새 그림자 세기", s.glassGap, 0f, 1f);
        s.glassGapBlur = Sl("틈새 그림자 부드러움", s.glassGapBlur, 0f, 4f);
        s.glassGapColor = ColSl("틈새 그림자 색", s.glassGapColor);
    }

    void PanelBack()
    {
        Settings s = settings;
        s.backOn = GUILayout.Toggle(s.backOn, "배경막 켜기");
        s.backTop = ColSl("배경막 위 색", s.backTop);
        s.backBottom = ColSl("배경막 아래 색", s.backBottom);
        s.backGlow = ColSl("빛 번짐 · 빛줄기 색", s.backGlow);
        s.glowX = Sl("빛 번짐 가로 위치", s.glowX, 0f, 1f);
        s.glowY = Sl("빛 번짐 높이", s.glowY, 0f, 1f);
        s.glowSize = Sl("빛 번짐 크기", s.glowSize, 0.05f, 1f);
        s.glowStrength = Sl("빛 번짐 세기", s.glowStrength, 0f, 3f);
        s.shaftStrength = Sl("빛줄기 세기", s.shaftStrength, 0f, 2f);
        s.shaftCount = Sl("빛줄기 개수", s.shaftCount, 1f, 12f);
        s.shaftTilt = Sl("빛줄기 기울기", s.shaftTilt, -1f, 1f);
        s.backBrightness = Sl("배경막 밝기", s.backBrightness, 0f, 3f);
        s.backZ = Sl("배경막 거리 (z)", s.backZ, 50f, 200f);
        GUILayout.Label("— 창밖 책장 · 안개 묶음 —");
        s.outsideOffset.x = Sl("좌우로 옮기기", s.outsideOffset.x, -20f, 20f);
        s.outsideOffset.y = Sl("위아래로 옮기기", s.outsideOffset.y, -20f, 20f);
        s.outsideOffset.z = Sl("앞뒤로 옮기기", s.outsideOffset.z, -10f, 40f);
        s.outLightOn = GUILayout.Toggle(s.outLightOn, "창밖 빛 켜기");
        s.outLightIntensity = Sl("창밖 빛 세기", s.outLightIntensity, 0f, 80f);
        s.outLightRange = Sl("창밖 빛 범위", s.outLightRange, 5f, 100f);
        s.outLightColor = ColSl("창밖 빛 색", s.outLightColor);
        s.fogOn = GUILayout.Toggle(s.fogOn, "안개 색 덮어쓰기 (멀리 있는 창밖이 주로 바뀜)");
        s.fogColor = ColSl("안개 색", s.fogColor);
        s.fogDistOn = GUILayout.Toggle(s.fogDistOn, "안개 거리 덮어쓰기 (얕게)");   // [2026-12-02 4차]
        s.fogStart = Sl("안개 시작 거리", s.fogStart, 0f, 300f);
        s.fogEnd = Sl("안개 끝 거리", s.fogEnd, 10f, 600f);
    }

    void PanelFx()
    {
        Settings s = settings;
        s.paperOn = GUILayout.Toggle(s.paperOn, "날리는 종이 켜기");
        s.paperAmount = Sl("종이 양", s.paperAmount, 0f, 60f);
        s.paperSize = Sl("종이 크기 배율", s.paperSize, 0.3f, 3f);
        s.paperWind = Sl("바람 배율", s.paperWind, 0f, 3f);
        s.paperFall = Sl("떨어짐 배율", s.paperFall, 0f, 3f);
        s.paperBrightness = Sl("종이 밝기", s.paperBrightness, 0.2f, 1.5f);
        GUILayout.Space(4f);
        s.dustOn = GUILayout.Toggle(s.dustOn, "뽀얀 먼지 켜기");
        s.dustAmount = Sl("먼지 양 배율", s.dustAmount, 0f, 4f);
        s.dustSize = Sl("먼지 크기 배율", s.dustSize, 0.2f, 4f);
        s.dustAlpha = Sl("먼지 진하기 배율", s.dustAlpha, 0f, 3f);
        GUILayout.Label("종이 · 먼지는 창 뒤 깊은 곳에 떠 있어서 유리창으로만 보입니다.");
    }

    static float Sl(string label, float v, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(170f));
        v = GUILayout.HorizontalSlider(v, min, max);
        GUILayout.Label(v.ToString("0.###"), GUILayout.Width(52f));
        GUILayout.EndHorizontal();
        return v;
    }

    static Color ColSl(string label, Color c)
    {
        GUILayout.Label(label);
        GUILayout.BeginHorizontal();
        c.r = GUILayout.HorizontalSlider(c.r, 0f, 1f);
        c.g = GUILayout.HorizontalSlider(c.g, 0f, 1f);
        c.b = GUILayout.HorizontalSlider(c.b, 0f, 1f);
        GUILayout.EndHorizontal();
        return c;
    }
}
