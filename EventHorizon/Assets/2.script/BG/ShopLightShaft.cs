using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-11-30 추가 2] 같은 F5 패널에 "방 밝기" · "책" 탭을 더함 (ShopRoom_1S 전용 조절을 한 패널에 모음)
/// - 방 밝기: ① 방 환경광(방 루트의 RoomLighting 값을 플레이 중에 덮어씀) ② 바닥 보조 조명(플레이 중에만 만드는 점 조명 2개 — 울타리 · 사다리 · 책장 아래쪽을 밝힘)
///            ③ 어두운 물체 밝기(이름에 '울타리' · '사다리' 가 들어간 물체의 바탕색을 이 방에서만 배율로 밝힘. 원본 재질은 안 바뀜)
/// - 책: 책 전용 셰이더(EventHorizon/BookStylized)를 쓰는 재질 Book_Shop · BookPile_Shop 의 값 (표지 밝기 · 색 진하기 · 책 사이 경계 · 권마다 차이 · 자체 밝기 …)
/// </summary>
/// <summary>
/// [2026-11-30 추가] 위에서 아래로 은은하게 내려오는 "빛줄기" — 가로로 긴 1자(一) 모양의 얇은 빛 막.
/// ShopRoom_1S 의 책장과 기둥 사이 빈틈(책장 앞면 z≈13.7 · 기둥 뒷면 z≈12.6 사이)에 놓아 둔다. 기둥이 앞을 가려서, 기둥 양옆으로 빛이 새어 내려오는 모양이 된다.
/// - 이 오브젝트의 위치 = 빛이 들어오는 "위쪽 기준점". 각 빛줄기는 거기서 가로로 '자리 X' 만큼 옮긴 곳을 위쪽 가운데로 삼아
///   아래로 세로 길이만큼, 좌우로 가로 길이의 절반씩 퍼진다. (위치(Position)를 옮기면 전부 같이 옮겨지고, 회전(Y)을 돌리면 막의 방향이 바뀐다. 기본은 카메라(−z)를 정면으로 봄)
/// - 빛줄기 자리는 여러 개(기본 2개: 기둥 1 · 기둥 2 뒤)를 둘 수 있고, 모양 · 빛 값은 전부 공유한다.
/// - 한 장이 아니라 여러 겹(기본 2겹)을 앞뒤로 살짝 띄워 그려서, 카메라가 움직일 때 깊이감이 생긴다 (세기는 겹 수와 상관없이 같은 합).
/// - 기둥 · 책장 같은 단단한 물체는 깊이 판정으로 빛 막을 가린다 (기둥 뒤에 있으면 기둥에 가려짐).
/// - 메쉬는 실행할 때 만들어 Graphics.DrawMesh 로 그림 (프리팹에 저장되는 메쉬 없음). 셰이더는 EventHorizon/LightShaft.
/// - 값 조절: 인스펙터의 Settings, 또는 플레이 중 F5 패널 (왼쪽 위 "빛줄기 ▶" 버튼으로도 열림. "기본값으로" · "값 복사(JSON)" 버튼).
///   마음에 드는 값은 "값 복사(JSON)" 으로 복사 → 플레이를 끈 뒤 컴포넌트 우클릭 → "클립보드의 JSON 값을 붙여넣기"
/// - 씬 화면에서 이 오브젝트를 고르면 빛 막의 범위가 노란 선으로 보인다.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class ShopLightShaft : MonoBehaviour
{
    [Header("재질 (M_LightShaft)")]
    public Material material;

    // [2026-11-30] 책 전용 셰이더 재질 (F5 패널 '책' 탭이 이 재질의 값을 바꿈)
    [Header("책 재질 (Book_Shop · BookPile_Shop)")]
    public Material bookMaterial;
    public Material bookPileMaterial;

    // [2026-11-30] '어두운 물체 밝기' 를 적용할 물체 — 이름(부모 이름 포함)에 이 글자가 들어 있으면 대상
    [Header("밝게 할 어두운 물체 (이름에 이 글자가 들어간 것)")]
    public string[] brightenNames = { "울타리", "사다리" };

    [Header("조절 패널")]
    public KeyCode panelKey = KeyCode.F5;
    public bool panelOpen;
    public float panelScale = 1f;

    // ───────────── 조절 값 (한 덩어리로 묶어서 "기본값으로" 가 가능) ─────────────
    [System.Serializable]
    public class Place
    {
        [KoLabel("이름", "구분용 이름 (아무 거나)")] public string label = "빛줄기";
        [KoLabel("켜기", "끄면 이 자리의 빛줄기만 사라짐")] public bool on = true;
        [KoLabel("가로 자리 (X)", "오브젝트 위치에서 좌(−)우(+)로 얼마나 떨어진 곳을 빛줄기의 가운데로 할지 (월드 단위)", -60f, 60f)] public float x = 0f;
        [KoLabel("가로 길이 배율", "아래 '가로 길이'에 곱함. 1 = 같은 길이", 0.1f, 5f)] public float widthScale = 1f;

        public Place Copy() { return (Place)MemberwiseClone(); }
    }

    // 기본 자리: 기둥 1 (월드 x≈10.0) · 기둥 2 (x≈33.4) 뒤. 오브젝트 기본 위치가 x = 22 일 때의 상대값
    public static Place[] DefaultPlaces()
    {
        return new[]
        {
            new Place { label = "기둥 1 뒤 (x≈10)", x = -11.98f },
            new Place { label = "기둥 2 뒤 (x≈33.4)", x = 11.42f },
        };
    }

    [System.Serializable]
    public class Settings
    {
        [Header("① 모양 · 위치")]
        [KoLabel("빛줄기 켜기", "끄면 빛줄기가 전부 사라짐")] public bool on = true;
        [KoLabel("가로 길이", "빛 막 하나의 좌우 길이 (월드 단위). 자리마다 '배율'을 곱함. 기둥(폭 약 2.7)보다 넓어야 양옆으로 빛이 보임", 0.5f, 120f)] public float width = 12f;
        [KoLabel("세로 길이", "위(오브젝트 위치)에서 아래로 내려오는 길이 (월드 단위)", 1f, 40f)] public float height = 17f;
        [KoLabel("위치 보정 X (좌우)", "오브젝트 위치에 더해서 좌(−)우(+)로 옮김. 플레이 중에 바로 옮겨 볼 때 편함", -40f, 40f)] public float offsetX = 0f;
        [KoLabel("위치 보정 Y (위아래)", "위(+) 아래(−)로 옮김", -20f, 20f)] public float offsetY = 0f;
        [KoLabel("위치 보정 Z (앞뒤)", "카메라 쪽(−) 안쪽(+)으로 옮김. 기둥 뒷면 z≈12.6, 책장 앞면 z≈13.7 사이면 기둥 뒤 · 책장 앞", -10f, 10f)] public float offsetZ = 0f;
        [KoLabel("기울기 (°)", "0 = 똑바로 아래로. +면 아래쪽이 오른쪽으로, −면 왼쪽으로 비스듬히", -45f, 45f)] public float slant = 0f;
        [KoLabel("겹 수", "앞뒤로 겹쳐 그리는 빛 막의 수. 많을수록 부드럽고 깊이감이 생김 (세기의 합은 같음)", 1, 6)] public int layers = 2;
        [KoLabel("겹 사이 두께", "맨 앞 겹과 맨 뒤 겹의 앞뒤 간격 (월드 단위). 기둥 뒷면~책장 앞면 사이(약 1.1) 안에 두는 게 좋음", 0f, 3f)] public float thickness = 0.5f;
        [Tooltip("빛줄기 자리 (여러 개). 자리마다 켜기 · 가로 자리 · 길이 배율. 늘리려면 Size 를 키우거나 + 로 추가")] public Place[] places = DefaultPlaces();

        [Header("② 빛")]
        [KoLabel("세기", "빛이 닿은 곳이 원래보다 얼마나 밝아지는지 (겹 수와 상관없이 합). 0.9 = 약 90% 더 밝게. 뒤의 책장 색에 비례해 밝히는 방식이라 책 디테일은 그대로 남음 [2026-11-30]", 0f, 3f)] public float intensity = 0.9f;   // [2026-11-30] 더하기 → 곱해서 밝히기로 바꾸며 0.035 → 0.9
        [KoLabel("빛 색", "살짝 따뜻한 흰색이 기본")] public Color color = new Color(1f, 0.88f, 0.62f);
        [KoLabel("좌우 끝 부드러움", "0 = 또렷한 끝, 1 = 가운데서부터 부드럽게 사라짐", 0f, 1f)] public float sideSoft = 0.5f;
        [KoLabel("위쪽 시작 부드러움", "위쪽에서 빛이 서서히 켜지는 길이 (전체 세로 길이 대비)", 0f, 1f)] public float topFade = 0.12f;
        [KoLabel("아래쪽 사라짐 길이", "맨 아래에서 빛이 사라지는 길이 (전체 세로 길이 대비). 크면 바닥 쪽이 더 흐려짐", 0f, 1f)] public float bottomFade = 0.15f;   // [2026-11-30] 0.3 → 0.15 (바닥 쪽까지 빛이 내려오게)
        [KoLabel("아래로 갈수록 어두워짐", "0 = 위아래 같은 밝기, 1 = 아래로 갈수록 확 어두워짐", 0f, 1f)] public float dim = 0.2f;   // [2026-11-30] 0.4 → 0.2 (아래로 덜 어두워지게)

        [Header("③ 일렁임")]
        [KoLabel("일렁임 세기", "빛이 살짝 일렁이며 아래로 흐르는 정도. 0 = 가만히 일정", 0f, 1f)] public float shimStrength = 0.25f;
        [KoLabel("일렁임 속도", "1초에 몇 번 일렁이는지. 0.15 = 약 7초에 한 번", 0f, 1.5f)] public float shimSpeed = 0.15f;
        [KoLabel("일렁임 무늬 폭", "가로로 밝고 어두운 무늬가 반복되는 폭 (월드 단위)", 1f, 40f)] public float shimSize = 9f;

        public void CopyShapeFrom(Settings o)
        {
            on = o.on; width = o.width; height = o.height; offsetX = o.offsetX; offsetY = o.offsetY; offsetZ = o.offsetZ;
            slant = o.slant; layers = o.layers; thickness = o.thickness;
            places = new Place[o.places.Length];
            for (int i = 0; i < places.Length; i++) places[i] = o.places[i].Copy();
        }

        public void CopyLightFrom(Settings o)
        {
            intensity = o.intensity; color = o.color; sideSoft = o.sideSoft; topFade = o.topFade; bottomFade = o.bottomFade; dim = o.dim;
            shimStrength = o.shimStrength; shimSpeed = o.shimSpeed; shimSize = o.shimSize;
        }

        // [2026-11-30] ───────────── 방 밝기
        [Header("④ 방 밝기 (플레이 중에만 적용)")]
        [KoLabel("환경광 덮어쓰기", "켜면 방 루트 RoomLighting 의 환경광을 아래 색 × 배율로 덮어씀 (플레이 중에만)")] public bool ambientOn = true;
        [KoLabel("환경광 색", "방 전체의 바탕 밝기 색. 따뜻한 색이 기본")] public Color ambientColor = new Color(0.40f, 0.36f, 0.30f);
        [KoLabel("환경광 배율", "환경광 색에 곱하는 밝기. 1 = 색 그대로", 0f, 3f)] public float ambientBoost = 1.25f;
        [KoLabel("바닥 보조 조명 켜기", "바닥 앞쪽에 놓는 은은한 점 조명 2개. 울타리 · 사다리 · 책장 아래쪽을 밝힘 (책은 이 빛을 받지 않음)")] public bool fillOn = true;
        [KoLabel("보조 조명 세기", "점 조명 밝기. 물체에서 멀리 떨어져 있어서 큰 값이 필요함", 0f, 120f)] public float fillIntensity = 40f;
        [KoLabel("보조 조명 범위", "빛이 닿는 거리 (월드 단위)", 5f, 80f)] public float fillRange = 45f;
        [KoLabel("보조 조명 색", "따뜻한 흰색이 기본")] public Color fillColor = new Color(1f, 0.86f, 0.66f);
        [KoLabel("보조 조명 좌우 간격", "두 조명이 가운데(이 오브젝트 위치)에서 좌우로 떨어진 거리", 0f, 30f)] public float fillSpread = 11.5f;
        [KoLabel("보조 조명 높이 (아래로)", "이 오브젝트 위치에서 아래로 내린 거리. 클수록 바닥에 가까움", 0f, 25f)] public float fillDown = 13.5f;
        [KoLabel("보조 조명 앞으로", "이 오브젝트 위치에서 카메라 쪽으로 당긴 거리. 클수록 고르게 퍼지고 약해짐", 0f, 40f)] public float fillFront = 16f;
        [KoLabel("어두운 물체 밝기 배율", "울타리 · 사다리처럼 원래 색이 어두운 물체의 바탕색에 곱하는 값. 1 = 그대로", 1f, 8f)] public float propBright = 2f;

        // [2026-11-30] ───────────── 책
        [Header("⑤ 책 (Book_Shop · BookPile_Shop 재질 값)")]
        [KoLabel("표지 밝기", "책 표지 색의 밝기", 0f, 1.5f)] public float bookCover = 0.2f;   // [2026-11-30] 0.45 → 0.2 (색이 너무 세서 톤 다운)
        [KoLabel("표지 색 진하기", "0 = 회색, 1 = 원래 색, 2 = 아주 진하게", 0f, 2f)] public float bookSaturation = 0.55f;   // [2026-11-30] 1.2 → 0.55
        [KoLabel("책 사이 경계", "책과 책 사이 선의 밝기. 1 보다 작으면 어두운 틈, 크면 밝은 테두리", 0f, 2f)] public float bookEdge = 0.45f;
        [KoLabel("권마다 밝기 차이", "0 = 모두 같은 밝기, 1 = 권마다 많이 다름", 0f, 1f)] public float bookVariation = 0.4f;   // [2026-11-30] 0.6 → 0.4
        [KoLabel("종이 부분 밝기", "책배(종이) 부분의 밝기", 0f, 2f)] public float bookPaper = 1f;
        [KoLabel("자체 밝기", "조명이 약해도 책 색이 보이게 더하는 바탕 밝기", 0f, 1f)] public float bookSelf = 0.03f;   // [2026-11-30] 0.12 → 0.03
        [KoLabel("틈 그늘", "책 틈 · 안쪽이 어두워지는 정도", 0f, 1f)] public float bookAO = 0.4f;
        [KoLabel("전체 색조", "책 전체에 곱하는 색 (흰색 = 그대로)")] public Color bookTint = new Color(0.86f, 0.86f, 0.9f);   // [2026-11-30] 흰색 → 살짝 차가운 회색 (따뜻한 환경광 때문에 전부 주황으로 쏠리는 것을 눌러 줌)

        public void CopyRoomFrom(Settings o)
        {
            ambientOn = o.ambientOn; ambientColor = o.ambientColor; ambientBoost = o.ambientBoost;
            fillOn = o.fillOn; fillIntensity = o.fillIntensity; fillRange = o.fillRange; fillColor = o.fillColor;
            fillSpread = o.fillSpread; fillDown = o.fillDown; fillFront = o.fillFront; propBright = o.propBright;
        }

        public void CopyBookFrom(Settings o)
        {
            bookCover = o.bookCover; bookSaturation = o.bookSaturation; bookEdge = o.bookEdge; bookVariation = o.bookVariation;
            bookPaper = o.bookPaper; bookSelf = o.bookSelf; bookAO = o.bookAO; bookTint = o.bookTint;
        }
    }

    public Settings settings = new Settings();

    // ───────────── 내부 ─────────────
    static readonly int IdColor = Shader.PropertyToID("_Color");
    static readonly int IdIntensity = Shader.PropertyToID("_Intensity");
    static readonly int IdSideSoft = Shader.PropertyToID("_SideSoft");
    static readonly int IdTopFade = Shader.PropertyToID("_TopFade");
    static readonly int IdBottomFade = Shader.PropertyToID("_BottomFade");
    static readonly int IdDim = Shader.PropertyToID("_Dim");
    static readonly int IdShimStrength = Shader.PropertyToID("_ShimStrength");
    static readonly int IdShimSpeed = Shader.PropertyToID("_ShimSpeed");
    static readonly int IdShimSize = Shader.PropertyToID("_ShimSize");
    static readonly int IdPhase = Shader.PropertyToID("_Phase");

    Mesh quad;
    MaterialPropertyBlock mpb;
    int drawLayer = -1;

    Vector2 panelScroll;
    int panelTab;
    static Texture2D panelBg;
    static readonly string[] TabNames = { "모양 · 위치", "빛 · 일렁임", "방 밝기", "책" };   // [2026-11-30] 방 밝기 · 책 탭 추가

    // [2026-11-30] 방 밝기 · 책
    static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int IdBookCover = Shader.PropertyToID("_CoverBright");
    static readonly int IdBookSat = Shader.PropertyToID("_Saturation");
    static readonly int IdBookEdge = Shader.PropertyToID("_EdgeTone");
    static readonly int IdBookVar = Shader.PropertyToID("_Variation");
    static readonly int IdBookPaper = Shader.PropertyToID("_PaperBright");
    static readonly int IdBookSelf = Shader.PropertyToID("_SelfLight");
    static readonly int IdBookAO = Shader.PropertyToID("_AOStrength");
    static readonly int IdBookTint = Shader.PropertyToID("_Tint");
    RoomLighting roomLight; Color roomAmbientOrig; bool roomBuilt;
    Light[] fills;
    readonly List<Renderer> props = new List<Renderer>();
    MaterialPropertyBlock propMpb;
    float propApplied = -1f;

    // ═════════════════════════ 수명 ═════════════════════════

    void OnEnable()
    {
        mpb = new MaterialPropertyBlock();
        drawLayer = LayerMask.NameToLayer("Room3D");   // 3D 배경 카메라가 그리는 층 (없으면 이 오브젝트의 층)
        if (drawLayer < 0) drawLayer = gameObject.layer;
    }

    void OnDisable()
    {
        if (quad != null)
        {
            if (Application.isPlaying) Destroy(quad); else DestroyImmediate(quad);
            quad = null;
        }
        TearDownRoom();   // [2026-11-30]
    }

    // ═════════════════════════ [2026-11-30] 방 밝기 · 책 ═════════════════════════

    bool NameMatches(Transform t, Transform stopAt)
    {
        if (brightenNames == null) return false;
        for (Transform p = t; p != null && p != stopAt; p = p.parent)
        {
            string n = p.name;
            for (int i = 0; i < brightenNames.Length; i++)
                if (!string.IsNullOrEmpty(brightenNames[i]) && n.Contains(brightenNames[i])) return true;
        }
        return false;
    }

    // 플레이 중 한 번: 방 루트의 RoomLighting · 밝게 할 물체 · 보조 조명 2개를 준비
    void BuildRoom()
    {
        if (roomBuilt) return;
        roomBuilt = true;
        roomLight = GetComponentInParent<RoomLighting>();
        if (roomLight != null) roomAmbientOrig = roomLight.ambientColor;
        Transform root = roomLight != null ? roomLight.transform : transform.root;

        props.Clear();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            if (r is MeshRenderer && NameMatches(r.transform, root)) props.Add(r);
        propApplied = -1f;

        // 보조 조명: 플레이 중에만 만들고 저장하지 않음 (방을 나가면 같이 사라짐). 그림자 없음
        fills = new Light[2];
        for (int i = 0; i < fills.Length; i++)
        {
            GameObject go = new GameObject("바닥 보조 조명 " + (i + 1) + " (자동 생성, 저장 안 됨)");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.enabled = false;
            fills[i] = l;
        }
    }

    void TearDownRoom()
    {
        if (!roomBuilt) return;
        roomBuilt = false;
        if (roomLight != null) roomLight.ambientColor = roomAmbientOrig;
        roomLight = null;
        if (fills != null)
        {
            for (int i = 0; i < fills.Length; i++)
                if (fills[i] != null) { if (Application.isPlaying) Destroy(fills[i].gameObject); else DestroyImmediate(fills[i].gameObject); }
            fills = null;
        }
        for (int i = 0; i < props.Count; i++) if (props[i] != null) props[i].SetPropertyBlock(null);
        props.Clear();
        propApplied = -1f;
    }

    void ApplyRoom()
    {
        Settings s = settings;
        BuildRoom();

        // ① 환경광
        if (roomLight != null)
        {
            if (s.ambientOn)
            {
                float b = Mathf.Max(0f, s.ambientBoost);
                roomLight.ambientColor = new Color(s.ambientColor.r * b, s.ambientColor.g * b, s.ambientColor.b * b, 1f);
            }
            else roomLight.ambientColor = roomAmbientOrig;
        }

        // ② 바닥 보조 조명 (이 오브젝트 위치 기준: 아래로 · 카메라 쪽으로 · 좌우로)
        if (fills != null)
        {
            bool on = s.fillOn && s.fillIntensity > 0.001f;
            for (int i = 0; i < fills.Length; i++)
            {
                Light l = fills[i];
                if (l == null) continue;
                if (l.enabled != on) l.enabled = on;
                if (!on) continue;
                float side = i == 0 ? -1f : 1f;
                l.transform.position = transform.position + transform.right * (side * s.fillSpread) - transform.up * s.fillDown - transform.forward * s.fillFront;
                l.intensity = s.fillIntensity;
                l.range = Mathf.Max(1f, s.fillRange);
                l.color = s.fillColor;
            }
        }

        // ③ 어두운 물체 밝기 (원본 재질은 그대로 두고 이 방의 물체에만 바탕색 배율을 줌)
        if (!Mathf.Approximately(propApplied, s.propBright))
        {
            propApplied = s.propBright;
            if (propMpb == null) propMpb = new MaterialPropertyBlock();
            float k = Mathf.Max(0f, s.propBright);
            for (int i = 0; i < props.Count; i++)
            {
                Renderer r = props[i];
                if (r == null) continue;
                if (Mathf.Approximately(k, 1f)) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(propMpb);
                propMpb.SetColor(IdBaseColor, new Color(k, k, k, 1f));
                r.SetPropertyBlock(propMpb);
            }
        }
    }

    static void SetF(Material m, int id, float v) { if (m.HasProperty(id) && !Mathf.Approximately(m.GetFloat(id), v)) m.SetFloat(id, v); }

    void ApplyBookMaterial(Material m)
    {
        if (m == null) return;
        Settings s = settings;
        SetF(m, IdBookCover, s.bookCover);
        SetF(m, IdBookSat, s.bookSaturation);
        SetF(m, IdBookEdge, s.bookEdge);
        SetF(m, IdBookVar, s.bookVariation);
        SetF(m, IdBookPaper, s.bookPaper);
        SetF(m, IdBookSelf, s.bookSelf);
        SetF(m, IdBookAO, s.bookAO);
        if (m.HasProperty(IdBookTint) && m.GetColor(IdBookTint) != s.bookTint) m.SetColor(IdBookTint, s.bookTint);
    }

    // 책 재질 값은 이 컴포넌트의 Settings 가 기준 (편집 중에도 맞춰 줌)
    void ApplyBooks()
    {
        ApplyBookMaterial(bookMaterial);
        ApplyBookMaterial(bookPileMaterial);
    }

    // "방 바로 플레이"는 프리팹 모드에서 연 방을 그대로 실행하므로, 프리팹 편집 화면(미리보기 씬)의 복사본도
    //  플레이 중에 같이 돌아 이중으로 그려지고 패널도 엉뚱한 쪽을 건드린다 → 플레이 중 미리보기 씬 복사본은 건너뜀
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
        // 플레이 중에는 여기서 그리고, 편집 중(플레이 아님)에는 씬 화면이 다시 그려질 때마다 불리는 OnDrawGizmos 에서 그림 (이중 그리기 방지)
        if (!Application.isPlaying || SkipPreviewCopyDuringPlay()) return;
        DrawShafts();
        ApplyRoom();    // [2026-11-30] 방 밝기 (환경광 · 바닥 보조 조명 · 어두운 물체 밝기)
        ApplyBooks();   // [2026-11-30] 책 재질 값
    }

    // ═════════════════════════ 그리기 ═════════════════════════

    void EnsureQuad()
    {
        if (quad != null) return;
        quad = new Mesh { name = "LightShaft Quad (자동 생성)", hideFlags = HideFlags.HideAndDontSave };
        quad.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f) };
        quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        quad.bounds = new Bounds(Vector3.zero, new Vector3(2f, 2f, 0.2f));
    }

    // 빛 막의 위쪽 가운데 (오브젝트 위치 + 위치 보정)
    Vector3 TopPoint()
    {
        Settings s = settings;
        return transform.position + new Vector3(s.offsetX, s.offsetY, s.offsetZ);
    }

    void DrawShafts()
    {
        Settings s = settings;
        if (!s.on || material == null) return;
        EnsureQuad();
        if (mpb == null) mpb = new MaterialPropertyBlock();
        if (drawLayer < 0) drawLayer = gameObject.layer;

        int n = Mathf.Clamp(s.layers, 1, 6);
        float hh = Mathf.Max(0.01f, s.height * 0.5f);
        float tan = Mathf.Tan(Mathf.Clamp(s.slant, -80f, 80f) * Mathf.Deg2Rad);
        Vector3 right = transform.right, up = transform.up, fwd = transform.forward;
        Vector3 top = TopPoint();

        Place[] pl = s.places != null && s.places.Length > 0 ? s.places : new[] { new Place() };
        mpb.SetColor(IdColor, s.color);
        mpb.SetFloat(IdIntensity, s.intensity / n);   // 겹이 늘어도 합은 같게
        mpb.SetFloat(IdSideSoft, s.sideSoft);
        mpb.SetFloat(IdTopFade, s.topFade);
        mpb.SetFloat(IdBottomFade, s.bottomFade);
        mpb.SetFloat(IdDim, s.dim);
        mpb.SetFloat(IdShimStrength, s.shimStrength);
        mpb.SetFloat(IdShimSpeed, s.shimSpeed);
        mpb.SetFloat(IdShimSize, s.shimSize);

        for (int pi = 0; pi < pl.Length; pi++)
        {
            Place p = pl[pi];
            if (p == null || !p.on) continue;
            float hw = Mathf.Max(0.01f, s.width * Mathf.Max(0.01f, p.widthScale) * 0.5f);
            Vector3 ptop = top + right * p.x;
            for (int i = 0; i < n; i++)
            {
                float z = n == 1 ? 0f : (i / (float)(n - 1) - 0.5f) * s.thickness;
                // 위쪽 가운데가 ptop 에 오고, 기울기만큼 아래쪽이 옆으로 밀린 평행사변형
                Vector3 center = ptop - up * hh + right * (tan * hh) + fwd * z;
                var m = new Matrix4x4();
                m.SetColumn(0, right * hw);
                m.SetColumn(1, up * hh - right * (tan * hh));
                m.SetColumn(2, fwd);
                m.SetColumn(3, new Vector4(center.x, center.y, center.z, 1f));
                mpb.SetFloat(IdPhase, i * 1.9f + pi * 3.1f);   // 겹 · 자리마다 일렁임이 어긋나게
                Graphics.DrawMesh(quad, m, material, drawLayer, null, 0, mpb, false, false, false);
            }
        }
    }

    // 편집 중(플레이 아님)에도 씬 화면에서 빛줄기가 보이게 — 씬 화면이 다시 그려질 때마다 호출됨
    void OnDrawGizmos()
    {
        if (Application.isPlaying) return;
        DrawShafts();
        ApplyBooks();   // [2026-11-30] 편집 중에도 책 재질이 Settings 값을 따라가게
    }

    // 이 오브젝트를 고르면 빛 막의 범위를 노란 선으로 보여 줌
    void OnDrawGizmosSelected()
    {
        Settings s = settings;
        int n = Mathf.Clamp(s.layers, 1, 6);
        float h = s.height;
        float tan = Mathf.Tan(Mathf.Clamp(s.slant, -80f, 80f) * Mathf.Deg2Rad);
        Vector3 right = transform.right, up = transform.up, fwd = transform.forward;
        Vector3 top = TopPoint();
        Place[] pl = s.places != null && s.places.Length > 0 ? s.places : new[] { new Place() };
        Gizmos.color = new Color(1f, 0.9f, 0.3f, 0.9f);
        for (int pi = 0; pi < pl.Length; pi++)
        {
            Place p = pl[pi];
            if (p == null || !p.on) continue;
            float hw = s.width * Mathf.Max(0.01f, p.widthScale) * 0.5f;
            Vector3 ptop = top + right * p.x;
            for (int i = 0; i < n; i++)
            {
                float z = n == 1 ? 0f : (i / (float)(n - 1) - 0.5f) * s.thickness;
                Vector3 tl = ptop - right * hw + fwd * z;
                Vector3 tr = ptop + right * hw + fwd * z;
                Vector3 bl = tl - up * h + right * (tan * h);
                Vector3 br = tr - up * h + right * (tan * h);
                Gizmos.DrawLine(tl, tr); Gizmos.DrawLine(tr, br); Gizmos.DrawLine(br, bl); Gizmos.DrawLine(bl, tl);
            }
            Gizmos.DrawSphere(ptop, 0.15f);   // 빛이 들어오는 위쪽 가운데
        }
    }

    // ═════════════════════════ 값 복사 · 붙여넣기 · 기본값 ═════════════════════════

    [ContextMenu("현재 값을 클립보드에 복사 (JSON)")]
    void CopyJson()
    {
        GUIUtility.systemCopyBuffer = JsonUtility.ToJson(settings, true);
        Debug.Log("[ShopLightShaft] 현재 값을 클립보드에 복사했습니다. 플레이를 끈 뒤 컴포넌트 우클릭 → '클립보드의 JSON 값을 붙여넣기' 로 되돌릴 수 있습니다.");
    }

    [ContextMenu("클립보드의 JSON 값을 붙여넣기")]
    void PasteJson()
    {
        string txt = GUIUtility.systemCopyBuffer;
        int i = txt != null ? txt.IndexOf('{') : -1;
        if (i < 0) { Debug.LogWarning("[ShopLightShaft] 클립보드에 JSON 값이 없습니다."); return; }
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "빛줄기 값 붙여넣기");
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
        UnityEditor.Undo.RecordObject(this, "빛줄기 기본값");
#endif
        settings = new Settings();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    void ResetTabDefaults(int tab)
    {
        var d = new Settings();
        if (tab == 0) settings.CopyShapeFrom(d);
        else if (tab == 1) settings.CopyLightFrom(d);
        else if (tab == 2) settings.CopyRoomFrom(d);   // [2026-11-30]
        else settings.CopyBookFrom(d);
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
            // 왼쪽 위 (랜턴 버튼 바로 아래). 오른쪽 위는 건너뛰기 · 구역 스캔 · 다른 패널 버튼이 쓰는 자리
            if (GUI.Button(new Rect(8f, 36f, 104f, 24f), "빛줄기 ▶ " + panelKey)) panelOpen = true;
            GUI.matrix = old;
            return;
        }

        // 왼쪽 위에 열고, 뒤가 비쳐 보이지 않게 배경을 진하게 깖
        const float top = 64f;
        float h = Mathf.Clamp(Screen.height / sc - top - 8f, 260f, 620f);
        Rect r = new Rect(8f, top, W, h);
        if (panelBg == null)
        {
            panelBg = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            panelBg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.96f));
            panelBg.Apply();
        }
        GUI.DrawTexture(r, panelBg);
        GUI.Box(r, "빛줄기   " + panelKey + " = 닫기");
        GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 26f, r.width - 16f, r.height - 32f));
        panelTab = GUILayout.SelectionGrid(panelTab, TabNames, 2);
        panelScroll = GUILayout.BeginScrollView(panelScroll, GUILayout.ExpandHeight(true));
        // [2026-11-30] 방 밝기 · 책 탭 추가
        if (panelTab == 0) PanelShape();
        else if (panelTab == 1) PanelLight();
        else if (panelTab == 2) PanelRoom();
        else PanelBook();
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

    void PanelShape()
    {
        Settings s = settings;
        s.on = GUILayout.Toggle(s.on, "빛줄기 켜기");
        GUILayout.Label("— 크기 —");
        s.width = Sl("가로 길이", s.width, 0.5f, 120f);
        s.height = Sl("세로 길이", s.height, 1f, 40f);
        GUILayout.Space(4f);
        GUILayout.Label("— 위치 (현재 오브젝트 위치에 더함) —");
        s.offsetX = Sl("좌(−) 우(+)", s.offsetX, -40f, 40f);
        s.offsetY = Sl("아래(−) 위(+)", s.offsetY, -20f, 20f);
        s.offsetZ = Sl("카메라쪽(−) 안쪽(+)", s.offsetZ, -10f, 10f);
        GUILayout.Space(4f);
        GUILayout.Label("— 모양 —");
        s.slant = Sl("기울기 (°)", s.slant, -45f, 45f);
        s.layers = Mathf.RoundToInt(Sl("겹 수", s.layers, 1f, 6f));
        s.thickness = Sl("겹 사이 두께", s.thickness, 0f, 3f);
        GUILayout.Space(4f);
        GUILayout.Label("— 빛줄기 자리 —");
        if (s.places != null)
        {
            for (int i = 0; i < s.places.Length; i++)
            {
                Place p = s.places[i];
                if (p == null) continue;
                p.on = GUILayout.Toggle(p.on, (i + 1) + ". " + p.label);
                p.x = Sl("   가로 자리 (X)", p.x, -60f, 60f);
                p.widthScale = Sl("   가로 길이 배율", p.widthScale, 0.1f, 5f);
            }
        }
        GUILayout.Space(4f);
        GUILayout.Label("위치는 위쪽 가운데 기준입니다. 기둥 뒷면(z≈12.6)과 책장 앞면(z≈13.7) 사이면 기둥 뒤 · 책장 앞에 놓입니다. 자리를 더 늘리려면 인스펙터의 '빛줄기 자리'에서 추가하세요.");
    }

    void PanelLight()
    {
        Settings s = settings;
        s.intensity = Sl("세기", s.intensity, 0f, 3f);   // [2026-11-30] 범위 0~0.4 → 0~3
        s.color = ColSl("빛 색", s.color);
        GUILayout.Space(4f);
        GUILayout.Label("— 경계 · 흐름 —");
        s.sideSoft = Sl("좌우 끝 부드러움", s.sideSoft, 0f, 1f);
        s.topFade = Sl("위쪽 시작 부드러움", s.topFade, 0f, 1f);
        s.bottomFade = Sl("아래쪽 사라짐 길이", s.bottomFade, 0f, 1f);
        s.dim = Sl("아래로 갈수록 어두워짐", s.dim, 0f, 1f);
        GUILayout.Space(4f);
        GUILayout.Label("— 일렁임 —");
        s.shimStrength = Sl("일렁임 세기", s.shimStrength, 0f, 1f);
        s.shimSpeed = Sl("일렁임 속도", s.shimSpeed, 0f, 1.5f);
        s.shimSize = Sl("일렁임 무늬 폭", s.shimSize, 1f, 40f);
    }

    // [2026-11-30]
    void PanelRoom()
    {
        Settings s = settings;
        GUILayout.Label("— 방 전체 (환경광) —");
        s.ambientOn = GUILayout.Toggle(s.ambientOn, "환경광 덮어쓰기");
        s.ambientColor = ColSl("환경광 색", s.ambientColor);
        s.ambientBoost = Sl("환경광 배율", s.ambientBoost, 0f, 3f);
        if (roomLight == null) GUILayout.Label("※ 방 루트에 RoomLighting 이 없어서 환경광은 적용되지 않습니다.");
        GUILayout.Space(4f);
        GUILayout.Label("— 바닥 보조 조명 (울타리 · 사다리 · 책장 아래쪽) —");
        s.fillOn = GUILayout.Toggle(s.fillOn, "바닥 보조 조명 켜기");
        s.fillIntensity = Sl("세기", s.fillIntensity, 0f, 120f);
        s.fillRange = Sl("범위", s.fillRange, 5f, 80f);
        s.fillColor = ColSl("색", s.fillColor);
        s.fillSpread = Sl("좌우 간격", s.fillSpread, 0f, 30f);
        s.fillDown = Sl("높이 (클수록 바닥 쪽)", s.fillDown, 0f, 25f);
        s.fillFront = Sl("카메라 쪽으로", s.fillFront, 0f, 40f);
        GUILayout.Space(4f);
        GUILayout.Label("— 어두운 물체 (" + props.Count + "개: 울타리 · 사다리) —");
        s.propBright = Sl("밝기 배율", s.propBright, 1f, 8f);
        GUILayout.Space(4f);
        GUILayout.Label("책은 보조 조명 · 랜턴 빛을 받지 않습니다. 책 밝기는 '책' 탭에서 조절하세요.");
    }

    void PanelBook()
    {
        Settings s = settings;
        s.bookCover = Sl("표지 밝기", s.bookCover, 0f, 1.5f);
        s.bookSaturation = Sl("표지 색 진하기", s.bookSaturation, 0f, 2f);
        s.bookEdge = Sl("책 사이 경계 (<1 어둡게)", s.bookEdge, 0f, 2f);
        s.bookVariation = Sl("권마다 밝기 차이", s.bookVariation, 0f, 1f);
        s.bookPaper = Sl("종이 부분 밝기", s.bookPaper, 0f, 2f);
        s.bookSelf = Sl("자체 밝기", s.bookSelf, 0f, 1f);
        s.bookAO = Sl("틈 그늘", s.bookAO, 0f, 1f);
        s.bookTint = ColSl("전체 색조", s.bookTint);
        if (bookMaterial == null && bookPileMaterial == null) GUILayout.Label("※ 책 재질(Book_Shop · BookPile_Shop)이 연결되어 있지 않습니다.");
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
