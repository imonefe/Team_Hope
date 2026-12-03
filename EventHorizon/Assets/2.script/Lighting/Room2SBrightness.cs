using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [2026-11-27] Room2S_01 맵 밝기 조절 — 방 프리팹 최상위에 붙어 있음. 아래 슬라이더만 움직이면 됨.
///
///  · 전체 밝기(Overall)  : 방 전체를 한꺼번에 어둡게 / 밝게. 환경광 · 방향광(Key Light) · 2D 타일/스프라이트 최소 밝기 ·
///                          안개 · 안개막 · 하늘 색에 곱해진다. (1 = 이 작업 전의 밝기, 작을수록 어두움)
///  · 근경 밝기(Foreground): 맨 앞 어두운 구조물(근경)만 따로 더 어둡게 / 밝게 (전체 밝기에 추가로 곱해짐)
///  · 중경 밝기(Midground) : 중경 구조물만 따로 (기본 거의 그대로)
///
/// 플레이 중에 슬라이더를 움직이면 바로 보인다. (플레이를 끄면 바꾼 값은 사라지므로, 마음에 드는 값을 찾았으면
/// 플레이를 끈 뒤 같은 값을 다시 넣거나 Copy Component → Paste Component Values 를 쓰면 된다.)
/// 빛줄기(Light Shafts)는 이 슬라이더의 영향을 받지 않는다 — 어두워진 방에서 빛줄기가 더 또렷해진다.
///
/// [2026-11-27] 날씨 연결: Room2SWeather 가 아래 "날씨 연결" 값들을 매 프레임 넣어 준다 (직접 만질 필요 없음).
///   · 방 밝기 = 위 "전체 밝기" × 날씨 밝기 (비 오는 날 어두워짐 · 번개 때 번쩍임)
///   · 젖음 : 근경 · 중경 구조물이 어두워지고 번들거림 (재질에 Smoothness 가 있을 때)
///   · 빛줄기 · 안개 진하기 · 공기 색조 · 바람 속도 배율은 Room2SAtmosphere 가 읽어 감
/// 모델 · 재질 원본 파일은 건드리지 않는다 (플레이 중 렌더러에 색 곱하기만 얹음).
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(32100)]
public class Room2SBrightness : MonoBehaviour
{
    [Header("맵 전체 밝기 (Overall)")]
    [Tooltip("방 전체 밝기 배율. 1 = 이전 밝기, 0.7 = 기본(조금 어둡게), 0.5 = 꽤 어둡게. 환경광 · 방향광 · 타일/스프라이트 최소 밝기 · 안개 · 하늘이 함께 움직임")]
    [Range(0f, 1.5f)] public float overall = 0.7f;
    [Tooltip("스파인 캐릭터(몬스터 · 보스 등)의 최소 밝기가 전체 밝기를 따라가는 정도. 0 = 캐릭터는 그대로 환하게, 1 = 배경과 똑같이 어두워짐")]
    [Range(0f, 1f)] public float characterFollow = 0.5f;

    [Header("근경 (맨 앞 구조물) — 전체 밝기에 추가로 곱해짐")]
    [Tooltip("근경 구조물 밝기 배율. 1 = 전체 밝기 그대로, 0.3 = 훨씬 어둡게(기본), 0 = 새까맣게")]
    [Range(0f, 1.5f)] public float foreground = 0.3f;
    [Tooltip("근경 그룹 오브젝트 이름 (방 프리팹 바로 아래)")]
    public string foregroundGroup = "근경";
    [Tooltip("이 이름(쉼표로 구분)의 오브젝트는 근경이어도 어둡게 하지 않음 — 전광판(she, she2, she3)")]
    public string keepBrightNames = "she,she2,she3";

    [Header("중경 — 전체 밝기에 추가로 곱해짐")]
    [Range(0f, 1.5f)] public float midground = 0.9f;
    [Tooltip("중경 그룹 오브젝트 이름 (방 프리팹 바로 아래)")]
    public string midgroundGroup = "중경";

    // [2026-12-01] 세부 밝기 — 모두 1 = 그대로. 플레이 중에는 날씨 패널(F7)의 '밝기' 탭에서도 같은 값을 조절할 수 있다
    [Header("전체 밝기가 닿는 범위")]
    [Tooltip("켜면 위 '전체 밝기' 가 하늘(원경 뒤)에도 곱해짐 (예전 방식). 끄면 하늘은 전체 밝기의 영향을 받지 않음 — 날씨에 따른 하늘 밝기 변화 · 번개는 그대로")]
    public bool affectSky = true;

    [Header("원경 (맨 뒤 구조물 실루엣)")]
    [Tooltip("원경 실루엣 밝기 배율. 원경은 원래 거의 검은색이라 눈에 띄게 밝히려면 3~8 정도가 필요함")]
    [Range(0f, 10f)] public float farground = 1f;

    [Header("빛 — 전체 밝기에 추가로 곱해짐")]
    [Tooltip("환경광(빛이 닿지 않는 곳의 바탕 밝기) 배율. 근경 · 중경 모델의 그늘진 면이 밝아지거나 어두워짐")]
    [Range(0f, 3f)] public float ambientMul = 1f;
    [Tooltip("입체감 방향광(Key Light) 세기 배율. 모델의 빛 받는 면이 밝아지거나 어두워짐")]
    [Range(0f, 3f)] public float keyMul = 1f;

    [Header("타일 · 캐릭터 — 전체 밝기에 추가로 곱해짐")]
    [Tooltip("타일 · 스프라이트가 어두운 곳에서도 유지하는 바탕 밝기 배율. 타일맵 · 소품이 전체적으로 밝아지거나 어두워짐")]
    [Range(0f, 4f)] public float spriteMinMul = 1f;
    [Tooltip("타일맵 색 밝기 (1 = 그대로, 낮출수록 타일맵만 어두워짐. 1 보다 밝게는 안 됨 — 밝히려면 위 '바탕 밝기' 를 올릴 것). 날씨가 있는 방에서만 동작")]
    [Range(0f, 1f)] public float tileColor = 1f;
    [Tooltip("스파인 캐릭터(몬스터 · 보스 등)가 유지하는 최소 밝기 배율")]
    [Range(0f, 3f)] public float characterMul = 1f;

    [Header("안개 · 공기 — 전체 밝기에 추가로 곱해짐")]
    [Tooltip("바닥 안개 밝기 배율 (진하기가 아니라 색의 밝기)")]
    [Range(0f, 3f)] public float mistBright = 1f;
    [Tooltip("대기 안개막(중경 앞뒤를 덮는 막 · 근경 안개막) 밝기 배율")]
    [Range(0f, 3f)] public float veilBright = 1f;
    [Tooltip("원경 안개막(원경 바로 앞을 덮는 그라디언트 막) 밝기 배율")]
    [Range(0f, 3f)] public float farVeilBright = 1f;
    [Tooltip("하늘 쪽 빛무리 밝기 배율")]
    [Range(0f, 3f)] public float glowBright = 1f;

    // ───────────────────────────────────────────── 날씨 연결 (Room2SWeather 가 매 프레임 넣어 줌 — 인스펙터에 안 보이고 저장도 안 됨)
    [System.NonSerialized] public float weatherBrightness = 1f;     // 방 밝기 배율
    [System.NonSerialized] public float weatherWet = 0f;            // 젖음 (0~1)
    [System.NonSerialized] public float weatherDarken = 1f;         // 흠뻑 젖었을 때 근경 · 중경 밝기 배율
    [System.NonSerialized] public float weatherGloss = 0.85f;       // 흠뻑 젖었을 때 Smoothness
    [System.NonSerialized] public float weatherShafts = 1f;         // 빛줄기 배율
    [System.NonSerialized] public float weatherPlaced = 1f;         // [2026-11-29] 배치한 조명(LightShafts 밖의 볼륨 스폿 라이트) 세기 배율
    [System.NonSerialized] public float weatherMist = 1f;           // 안개 진하기 배율
    [System.NonSerialized] public Color weatherTint = Color.white;  // 안개 · 안개막 · 하늘이 물드는 색
    [System.NonSerialized] public float weatherTintAmount = 0f;     // 위 색으로 물드는 정도
    [System.NonSerialized] public float weatherWindMul = 1f;        // 안개가 흐르는 속도 배율

    // [2026-11-27] 날씨 연결 2차 — 하늘 · 라이팅 · 빛줄기 (Room2SAtmosphere 가 읽어 감)
    [System.NonSerialized] public float weatherKey = 1f;            // 방향광(Key Light) 세기 배율
    [System.NonSerialized] public Color weatherKeyTint = Color.white; // 방향광 색에 곱해지는 색
    [System.NonSerialized] public float weatherSky = 1f;            // 하늘 밝기 배율
    [System.NonSerialized] public float weatherVeil = 1f;           // 안개막 진하기 배율
    [System.NonSerialized] public float weatherGlow = 1f;           // 하늘 빛무리 배율
    [System.NonSerialized] public float weatherHaze = 1f;           // 공기 안개(Volumetric) 밀도 배율
    // 빛줄기: Room2SWeather 가 "구름 틈새" 위치를 계산해 넣어 주면(shaftAnchorsOn) Atmosphere 가 빛줄기 라이트를 그 자리로 옮겨 쓴다
    [System.NonSerialized] public bool shaftAnchorsOn;              // true 면 빛줄기를 날씨가 통제 (false 면 예전처럼 Atmosphere 값 그대로)
    [System.NonSerialized] public int shaftCount;                   // 켜 둘 빛줄기 수
    [System.NonSerialized] public Vector3[] shaftPos = new Vector3[8]; // 빛줄기 라이트 월드 위치 (왼쪽 → 오른쪽 순)
    [System.NonSerialized] public Vector3 shaftDir = Vector3.down;  // 빛줄기가 향하는 월드 방향
    [System.NonSerialized] public float shaftWidthMul = 1f, shaftLengthMul = 1f, shaftScatterMul = 1f;
    [System.NonSerialized] public float shaftSoftness = -1f;        // 0~1, 음수면 Atmosphere 값을 씀
    [System.NonSerialized] public float shaftBrightComp = 1f;       // 빛 시작 거리에 따른 밝기 보정
    [System.NonSerialized] public Color shaftTintMul = Color.white; // 빛줄기 색에 곱해지는 색
    // [2026-11-29] 가는 빛줄기 (Room2SWeather 가 위치 · 방향 · 굵기(Spot Angle °) · 밝기 배율을 넣고, Atmosphere 가 복제해 둔 라이트에 적용)
    [System.NonSerialized] public int thinCount;                    // 켜 둘 가는 빛줄기 수 (0 = 모두 끔)
    [System.NonSerialized] public Vector3[] thinPos = new Vector3[8];
    [System.NonSerialized] public Vector3[] thinDir = new Vector3[8];
    [System.NonSerialized] public float[] thinAngle = new float[8]; // Spot Angle (°)
    [System.NonSerialized] public float[] thinPower = new float[8]; // 밝기 배율 (굵은 빛줄기 기준 1)

    // [2026-11-27] 날씨 연결 3차 — 안개 흐름 · 앞 안개 · 근경 옆 안개 · 하늘 월드 고정
    [System.NonSerialized] public float weatherMistFlow = 1f;       // 안개가 흐르는 속도 배율 (바람 세기와 무관하게 날씨 값 그대로)
    [System.NonSerialized] public float weatherFrontHeight = -1f;   // 캐릭터 앞 안개 높이 (월드 단위). 음수면 Atmosphere 값을 씀
    [System.NonSerialized] public float weatherFrontMul = 1f;       // 캐릭터 앞 안개 진하기 배율
    [System.NonSerialized] public float weatherNearMul = 1f;        // 근경 옆 안개 진하기 배율
    [System.NonSerialized] public Vector2 skyShift = Vector2.zero;  // 카메라가 움직인 만큼 하늘(구름 · 빛무리)이 반대로 밀린 정도 (화면 비율)

    // [2026-11-29] 날씨 연결 4차 — 질감 순화 (맑을 때 근경 · 중경 모델 질감이 쨍하게 다 보이는 것을 누그러뜨림)
    //   0 = 그대로, 1 = 최대. 근경 · 중경 재질의 노멀 강도 · 오클루전 · 시차 · 반짝임을 줄이고 (Room2SAtmosphere 가 근경 앞에 얇은 안개막도 깔아 줌)
    [System.NonSerialized] public float weatherSoften = 0f;

    // ───────────────────────────────────────────── 내부
    class Item
    {
        public Renderer r;
        public Color[] baseCols, colCols;
        public bool[] hasBase, hasCol, hasSmooth;
        public float[] baseSmooth;
        // [2026-11-29] 질감 순화용 원래 값 (URP Lit: 노멀 강도 · 오클루전 · 시차 · 메탈릭맵 알파 Smoothness 배율)
        public bool[] hasBump, hasOcc, hasPar, hasGlossScale;
        public float[] baseBump, baseOcc, basePar, baseGlossScale;
    }

    readonly List<Item> fg = new List<Item>(), mg = new List<Item>();
    float lastFg = -1f, lastMg = -1f, nextCollect;
    float lastWet = 0f, lastWetMul = 1f, lastGloss = 0.85f, lastSoft = 0f;
    RoomLighting rl;
    MaterialPropertyBlock mpb;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int SmoothId = Shader.PropertyToID("_Smoothness");
    static readonly int BumpId = Shader.PropertyToID("_BumpScale");               // [2026-11-29]
    static readonly int OccId = Shader.PropertyToID("_OcclusionStrength");
    static readonly int ParId = Shader.PropertyToID("_Parallax");
    static readonly int GlossScaleId = Shader.PropertyToID("_GlossMapScale");
    static readonly int SpriteMinId = Shader.PropertyToID("_EH_SpriteMinLight");
    static readonly int SpineMinId = Shader.PropertyToID("_EH_SpineMinLight");

    /// <summary>다른 연출(Room2SAtmosphere)이 읽는 전체 밝기 배율 (슬라이더 × 날씨 밝기)</summary>
    public float Overall { get { return overall * weatherBrightness; } }
    /// <summary>[2026-12-01] 하늘에 쓰는 밝기 배율 — '전체 밝기를 하늘에도 적용' 을 끄면 슬라이더는 빼고 날씨 밝기만</summary>
    public float SkyOverall { get { return (affectSky ? overall : 1f) * weatherBrightness; } }

    /// <summary>이 방의 환경광을 RoomLighting 이 매 프레임 쓰고 있는지 (아니면 환경광에 곱하지 않음)</summary>
    public bool DrivesAmbient { get { return rl != null && rl.isActiveAndEnabled; } }

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        rl = GetComponent<RoomLighting>();
        lastFg = lastMg = -1f;
        lastWet = 0f; lastWetMul = 1f; lastGloss = 0.85f; lastSoft = 0f;
        Collect();
    }

    void OnDisable()
    {
        Clear(fg); Clear(mg);
        lastFg = lastMg = -1f;
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return;
        float k = Mathf.Max(0f, Overall);
        float ka = k * Mathf.Max(0f, ambientMul);   // [2026-12-01] 환경광 세부 배율

        // 환경광: RoomLighting 이 이번 프레임에 쓴 값에 곱한다 (이 스크립트는 그보다 나중에 실행되므로 매 프레임 원본에서 다시 곱해짐)
        // RoomLighting 이 없는 방에서는 곱하지 않는다 (아무도 원래 값으로 되돌려 주지 않아 프레임마다 계속 어두워지므로)
        if (!Mathf.Approximately(ka, 1f) && rl != null && rl.isActiveAndEnabled)
        {
            RenderSettings.ambientLight = RenderSettings.ambientLight * ka;
            SphericalHarmonicsL2 sh = RenderSettings.ambientProbe;
            RenderSettings.ambientProbe = sh * ka;
        }

        // 2D 타일 · 스프라이트가 어두운 곳에서도 보장받는 최소 밝기
        if (rl != null && rl.isActiveAndEnabled)
        {
            Shader.SetGlobalFloat(SpriteMinId, rl.spriteMinBrightness * k * Mathf.Max(0f, spriteMinMul));                                   // [2026-12-01] 세부 배율
            Shader.SetGlobalFloat(SpineMinId, rl.spineMinBrightness * Mathf.Lerp(1f, k, characterFollow) * Mathf.Max(0f, characterMul));
        }

        // 근경 · 중경 구조물 색 곱하기 (값이 바뀔 때만)
        if (Time.unscaledTime >= nextCollect && (fg.Count == 0 || mg.Count == 0)) { Collect(); lastFg = lastMg = -1f; }
        float wet = Mathf.Clamp01(weatherWet);
        float wetMul = Mathf.Lerp(1f, weatherDarken, wet);
        float soft = Mathf.Clamp01(weatherSoften);   // [2026-11-29]
        if (Mathf.Abs(wet - lastWet) > 0.003f || Mathf.Abs(wetMul - lastWetMul) > 0.003f || Mathf.Abs(weatherGloss - lastGloss) > 0.003f || Mathf.Abs(soft - lastSoft) > 0.003f)
        {
            lastWet = wet; lastWetMul = wetMul; lastGloss = weatherGloss; lastSoft = soft;
            lastFg = lastMg = -1f;
        }
        if (!Mathf.Approximately(lastFg, foreground)) { Apply(fg, Mathf.Max(0f, foreground) * wetMul, wet, weatherGloss, soft); lastFg = foreground; }
        if (!Mathf.Approximately(lastMg, midground)) { Apply(mg, Mathf.Max(0f, midground) * wetMul, wet, weatherGloss, soft); lastMg = midground; }
    }

    // ───────────────────────────────────────────── 근경 · 중경 색 곱하기
    static HashSet<string> ParseNames(string csv)
    {
        var set = new HashSet<string>();
        if (string.IsNullOrWhiteSpace(csv)) return set;
        foreach (var n in csv.Split(',')) { var s = n.Trim(); if (s.Length > 0) set.Add(s); }
        return set;
    }

    void Collect()
    {
        nextCollect = Time.unscaledTime + 1f;
        CollectGroup(foregroundGroup, fg, ParseNames(keepBrightNames));
        CollectGroup(midgroundGroup, mg, null);
    }

    void CollectGroup(string group, List<Item> list, HashSet<string> keep)
    {
        list.Clear();
        if (string.IsNullOrEmpty(group)) return;
        Transform g = Room2SGroupNames.Find(transform, group);   // [2026-12-02] English group names also accepted
        if (g == null) return;
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || (keep != null && keep.Contains(r.gameObject.name))) continue;
            Material[] mats = r.sharedMaterials;
            int n = mats != null ? mats.Length : 0;
            if (n == 0) continue;
            var it = new Item { r = r, baseCols = new Color[n], colCols = new Color[n], hasBase = new bool[n], hasCol = new bool[n], hasSmooth = new bool[n], baseSmooth = new float[n],
                hasBump = new bool[n], hasOcc = new bool[n], hasPar = new bool[n], hasGlossScale = new bool[n], baseBump = new float[n], baseOcc = new float[n], basePar = new float[n], baseGlossScale = new float[n] };
            for (int i = 0; i < n; i++)
            {
                Material m = mats[i];
                if (m == null) continue;
                it.hasBase[i] = m.HasProperty(BaseColorId);
                it.hasCol[i] = m.HasProperty(ColorId);
                if (it.hasBase[i]) it.baseCols[i] = m.GetColor(BaseColorId);
                if (it.hasCol[i]) it.colCols[i] = m.GetColor(ColorId);
                it.hasSmooth[i] = m.HasProperty(SmoothId);
                if (it.hasSmooth[i]) it.baseSmooth[i] = m.GetFloat(SmoothId);
                // [2026-11-29] 질감 순화용 원래 값 (노멀맵 · 오클루전맵 · 시차맵이 실제로 켜져 있는 재질만 건드림)
                it.hasBump[i] = m.HasProperty(BumpId) && m.IsKeywordEnabled("_NORMALMAP");
                it.hasOcc[i] = m.HasProperty(OccId) && m.IsKeywordEnabled("_OCCLUSIONMAP");
                it.hasPar[i] = m.HasProperty(ParId) && m.IsKeywordEnabled("_PARALLAXMAP");
                it.hasGlossScale[i] = m.HasProperty(GlossScaleId) && m.IsKeywordEnabled("_METALLICSPECGLOSSMAP");
                if (it.hasBump[i]) it.baseBump[i] = m.GetFloat(BumpId);
                if (it.hasOcc[i]) it.baseOcc[i] = m.GetFloat(OccId);
                if (it.hasPar[i]) it.basePar[i] = m.GetFloat(ParId);
                if (it.hasGlossScale[i]) it.baseGlossScale[i] = m.GetFloat(GlossScaleId);
            }
            list.Add(it);
        }
    }

    void Apply(List<Item> list, float k, float wet, float gloss, float soft)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        // [2026-11-29] 질감 순화: 노멀 강도 · 오클루전 · 시차 · 반짝임(Smoothness)을 줄여 맑은 날 모델 질감이 쨍하게 도드라지지 않게 함 (원본 재질 파일은 그대로)
        float bumpMul = 1f - 0.65f * soft, occMul = 1f - 0.55f * soft, parMul = 1f - soft, glossMul = 1f - 0.4f * soft;
        foreach (var it in list)
        {
            if (it.r == null) continue;
            for (int i = 0; i < it.baseCols.Length; i++)
            {
                bool any = it.hasBase[i] || it.hasCol[i] || it.hasSmooth[i] || it.hasBump[i] || it.hasOcc[i] || it.hasPar[i] || it.hasGlossScale[i];
                if (!any) continue;
                it.r.GetPropertyBlock(mpb, i);
                if (it.hasBase[i]) { Color c = it.baseCols[i]; mpb.SetColor(BaseColorId, new Color(c.r * k, c.g * k, c.b * k, c.a)); }
                if (it.hasCol[i]) { Color c = it.colCols[i]; mpb.SetColor(ColorId, new Color(c.r * k, c.g * k, c.b * k, c.a)); }
                if (it.hasSmooth[i]) { float b = it.baseSmooth[i] * glossMul; mpb.SetFloat(SmoothId, Mathf.Lerp(b, Mathf.Max(b, gloss), wet)); }   // 젖으면 번들번들
                if (it.hasGlossScale[i]) { float b = it.baseGlossScale[i] * glossMul; mpb.SetFloat(GlossScaleId, Mathf.Lerp(b, Mathf.Max(b, gloss), wet)); }
                if (it.hasBump[i]) mpb.SetFloat(BumpId, it.baseBump[i] * bumpMul);
                if (it.hasOcc[i]) mpb.SetFloat(OccId, it.baseOcc[i] * occMul);
                if (it.hasPar[i]) mpb.SetFloat(ParId, it.basePar[i] * parMul);
                it.r.SetPropertyBlock(mpb, i);
            }
        }
    }

    static void Clear(List<Item> list)
    {
        foreach (var it in list)
            if (it.r != null)
                for (int i = 0; i < it.baseCols.Length; i++) it.r.SetPropertyBlock(null, i);
        list.Clear();
    }

    // [2026-12-03] F7 패널 "밝기 값 복사 (텍스트)" 로 복사한 글을 그대로 붙여넣기
    [ContextMenu("클립보드의 밝기 값 붙여넣기 (텍스트)")]
    void PasteTextFromClipboard()
    {
#if UNITY_EDITOR
        TextValuePaste.PasteFromClipboardEditor(this, "Room2SBrightness 밝기 값");
#else
        string sk; TextValuePaste.Apply(this, GUIUtility.systemCopyBuffer, out sk);
#endif
    }
}
