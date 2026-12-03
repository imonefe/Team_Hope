using UnityEngine;

/// <summary>
/// [2026-12-03 추가] 2스테이지 상점(ShopRoom_2S) 전광판 she 에 이미지(EVENT HORIZON 로고)를 띄우고 글리치 · 노이즈를 줌.
/// - [2026-12-03 수정] she 렌더러에 재질(M_BillboardGlitch)을 직접 씌우고, 이 스크립트가 값(이미지 · 비율 · 글리치)을 매 프레임 넣어 줌.
///   (예전: she 앞에 사각형을 따로 그렸는데 안 보였음) she 의 UV 를 그대로 쓰므로, 화면이 돌아가 있거나 뒤집혀 있으면 패널의 "UV 회전 · 뒤집기"로 맞춤.
///   이미지는 원본 비율(1024×1536)을 지켜서 she 화면 비율 안에 넣음.
/// - 이미지는 화면 비율에 맞춰 넣음 (전체 보이기 / 꽉 채우기 / 늘이기) + 확대 · 위치 조절. 이미지 밖은 바탕색(검정).
/// - 글리치는 불규칙한 간격으로 "툭" 하고 잠깐 일어남 (간격 · 길이 · 세기 조절). 평소에도 아주 약한 글리치를 섞을 수 있음.
/// - 플레이 중 F10(또는 화면 왼쪽 위 "전광판 ▶ F10" 버튼)으로 조절 패널. "값 복사 (텍스트)" → 플레이 끈 뒤 컴포넌트 우클릭 "클립보드의 전광판 값 붙여넣기"
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class BillboardGlitch : MonoBehaviour
{
    public enum FitMode { 전체보이기, 꽉채우기, 늘이기 }

    [Header("연결")]
    [Tooltip("전광판 화면 오브젝트 이름 (공백 · 대소문자 무시)")] public string screenName = "she";
    [Tooltip("비워 두면 이름으로 자동으로 찾음")] public Renderer screen;
    [Tooltip("화면에 띄울 이미지")] public Texture2D image;
    [Tooltip("EventHorizon/BillboardGlitch (M_BillboardGlitch)")] public Material material;

    [Header("화면 · 이미지")]
    public bool screenOn = true;
    [HideInInspector] public bool hideOriginal = false;   // [2026-12-03] 재질을 직접 씌우는 방식이라 안 씀
    public FitMode fit = FitMode.전체보이기;
    [Tooltip("이미지 확대 (1 = 맞춘 크기)")] [Range(0.3f, 3f)] public float zoom = 1f;
    [Tooltip("이미지 위치 옮기기 (화면 비율, -0.5~0.5)")] public Vector2 offset = Vector2.zero;
    public Color tint = Color.white;
    [Range(0f, 4f)] public float brightness = 1.2f;
    [Tooltip("이미지 바깥 바탕색")] public Color backgroundColor = Color.black;
    // [2026-12-03] she 의 UV 맞추기
    [Tooltip("플레이 중 she 재질이 이 재질이 아니면 바꿔 끼움 (프리팹에 이미 씌워져 있으면 아무 일 안 함)")] public bool autoAssignMaterial = true;
    [Tooltip("이미지 회전 (0 · 90 · 180 · 270도 = 0 · 1 · 2 · 3)")] [Range(0, 3)] public int uvRotate = 0;
    public bool flipX = false;
    public bool flipY = false;
    [Tooltip("she UV 중 화면 부분의 최소 (보통 0, 0)")] public Vector2 uvMin = Vector2.zero;
    [Tooltip("she UV 중 화면 부분의 최대 (보통 1, 1)")] public Vector2 uvMax = Vector2.one;
    [Tooltip("화면 비율(가로 ÷ 세로)을 직접 지정. 0 = she 크기에서 자동 계산")] [Range(0f, 4f)] public float screenAspectOverride = 0f;
    [Tooltip("자동 계산된 화면 비율 (확인용)")] public float measuredAspect = 1f;
    [Tooltip("안개를 받는 정도 (0 = 안개 무시, 또렷하게)")] [Range(0f, 1f)] public float fogAmount = 0.6f;

    [Header("노이즈")]
    [Range(0f, 1f)] public float noiseAmount = 0.12f;
    [Tooltip("노이즈 알갱이 개수 (가로). 클수록 잘게")] [Range(20f, 600f)] public float noiseSize = 220f;
    [Range(0f, 60f)] public float noiseSpeed = 24f;
    [Range(0f, 1f)] public float scanlineAmount = 0.25f;
    [Range(20f, 800f)] public float scanlineCount = 260f;
    [Range(-5f, 5f)] public float scanlineSpeed = 0.4f;
    [Tooltip("위아래로 흐르는 밝은 띠")] [Range(0f, 1f)] public float rollBarAmount = 0.12f;
    [Range(-2f, 2f)] public float rollBarSpeed = 0.15f;
    [Range(0f, 1f)] public float flicker = 0.06f;
    [Range(0f, 1f)] public float vignette = 0.35f;

    [Header("글리치")]
    public bool glitchOn = true;
    [Tooltip("평소에도 깔리는 약한 글리치")] [Range(0f, 0.5f)] public float baseGlitch = 0.03f;
    [Tooltip("글리치가 터질 때 세기")] [Range(0f, 1f)] public float burstStrength = 0.8f;
    [Tooltip("글리치 사이 간격 (초, 최소)")] [Range(0.1f, 20f)] public float intervalMin = 1.5f;
    [Tooltip("글리치 사이 간격 (초, 최대)")] [Range(0.1f, 30f)] public float intervalMax = 5f;
    [Tooltip("한 번 터질 때 길이 (초, 최소)")] [Range(0.02f, 2f)] public float burstMin = 0.08f;
    [Tooltip("한 번 터질 때 길이 (초, 최대)")] [Range(0.02f, 3f)] public float burstMax = 0.35f;
    [Tooltip("글리치 모양이 바뀌는 횟수 (1초에)")] [Range(1f, 60f)] public float glitchJitter = 20f;
    [Tooltip("가로 띠가 옆으로 밀리는 크기")] [Range(0f, 0.5f)] public float shiftAmount = 0.08f;
    [Range(2f, 60f)] public float bandCount = 18f;
    [Range(0f, 0.05f)] public float rgbSplit = 0.012f;
    [Tooltip("평소 RGB 분리 (아주 약하게)")] [Range(0f, 0.02f)] public float baseRgbSplit = 0.002f;
    [Range(0f, 1f)] public float blockAmount = 0.35f;
    [Range(4f, 80f)] public float blockSize = 22f;
    [Tooltip("글리치 때 일부 띠 색 반전")] [Range(0f, 1f)] public float invertChance = 0.15f;

    [Header("조절 패널")]
    public KeyCode panelKey = KeyCode.F10;

    static readonly int IdUVRect = Shader.PropertyToID("_UVRect"), IdUVRot = Shader.PropertyToID("_UVRot"), IdUVFlip = Shader.PropertyToID("_UVFlip");
    static readonly int IdMainTex = Shader.PropertyToID("_MainTex"), IdTint = Shader.PropertyToID("_Tint"), IdBrightness = Shader.PropertyToID("_Brightness"),
        IdBg = Shader.PropertyToID("_BgColor"), IdFit = Shader.PropertyToID("_Fit"), IdOffset = Shader.PropertyToID("_Offset"),
        IdNoise = Shader.PropertyToID("_NoiseAmount"), IdNoiseSize = Shader.PropertyToID("_NoiseSize"), IdNoiseSpeed = Shader.PropertyToID("_NoiseSpeed"),
        IdScan = Shader.PropertyToID("_ScanAmount"), IdScanCount = Shader.PropertyToID("_ScanCount"), IdScanSpeed = Shader.PropertyToID("_ScanSpeed"),
        IdBar = Shader.PropertyToID("_BarAmount"), IdBarSpeed = Shader.PropertyToID("_BarSpeed"), IdFlicker = Shader.PropertyToID("_Flicker"), IdVignette = Shader.PropertyToID("_Vignette"),
        IdGlitch = Shader.PropertyToID("_Glitch"), IdSeed = Shader.PropertyToID("_GlitchSeed"), IdShift = Shader.PropertyToID("_ShiftAmount"), IdBands = Shader.PropertyToID("_BandCount"),
        IdRgb = Shader.PropertyToID("_RgbSplit"), IdBaseRgb = Shader.PropertyToID("_BaseRgbSplit"), IdBlock = Shader.PropertyToID("_BlockAmount"), IdBlockSize = Shader.PropertyToID("_BlockSize"),
        IdInvert = Shader.PropertyToID("_InvertChance"), IdFog = Shader.PropertyToID("_FogAmount");

    MaterialPropertyBlock mpb;
    float nextBurst = -1f, burstEnd = -1f, seedTimer, seed;
    bool hidden;
    bool panel; Rect win = new Rect(20, 70, 380, 10); Vector2 scroll;

    float Now => Application.isPlaying ? Time.time : Time.realtimeSinceStartup;

    void OnDisable()
    {
        ShowOriginal();
        if (screen != null) screen.SetPropertyBlock(null);   // [2026-12-03] 값 블록 지움
        if (swapped && screen != null && origMat != null) screen.sharedMaterial = origMat;
        swapped = false;
    }
    Material origMat; bool swapped;

    void Update()
    {
        if (!Application.isPlaying) return;
        try { if (false /* [2026-12-03] 조절 창 단축키 제거 */) panel = !panel; } catch { }
    }

    void LateUpdate()
    {
        if (screen == null) screen = FindScreen();
        if (screen == null) return;

        // [2026-12-03] 재질을 she 에 직접 씌우는 방식. 플레이 중 다른 재질이면 바꿔 끼움 (편집 중에는 프리팹에 저장되지 않게 안 바꿈)
        if (Application.isPlaying && autoAssignMaterial && material != null && screen.sharedMaterial != material && !swapped)
        { origMat = screen.sharedMaterial; screen.sharedMaterial = material; swapped = true; }
        if (screen.sharedMaterial == null || screen.sharedMaterial.shader == null || screen.sharedMaterial.shader.name != "EventHorizon/BillboardGlitch") return;
        if (screen.enabled != screenOn) screen.enabled = screenOn;
        if (!screenOn) return;
        float aspect = screenAspectOverride > 0.01f ? screenAspectOverride : MeasureAspect();
        measuredAspect = aspect;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        screen.GetPropertyBlock(mpb);

        // 글리치 타이밍
        float now = Now, g = 0f;
        if (glitchOn)
        {
            if (nextBurst < 0f || now > nextBurst + 60f) nextBurst = now + Random.Range(intervalMin, Mathf.Max(intervalMin, intervalMax));
            if (now >= nextBurst)
            {
                burstEnd = now + Random.Range(burstMin, Mathf.Max(burstMin, burstMax));
                nextBurst = burstEnd + Random.Range(intervalMin, Mathf.Max(intervalMin, intervalMax));
            }
            g = baseGlitch;
            if (now < burstEnd) g = Mathf.Max(g, burstStrength * Random.Range(0.6f, 1f));
            if (now >= seedTimer) { seed = Random.Range(0f, 1000f); seedTimer = now + 1f / Mathf.Max(1f, glitchJitter); }
        }

        // 이미지 맞추기
        Vector2 fitScale = Vector2.one;
        float imgAspect = image != null && image.height > 0 ? (float)image.width / image.height : 1f;
        if (fit == FitMode.전체보이기)
            fitScale = aspect > imgAspect ? new Vector2(aspect / imgAspect, 1f) : new Vector2(1f, imgAspect / aspect);
        else if (fit == FitMode.꽉채우기)
            fitScale = aspect > imgAspect ? new Vector2(1f, imgAspect / aspect) : new Vector2(aspect / imgAspect, 1f);
        fitScale /= Mathf.Max(0.01f, zoom);

        if (image != null) mpb.SetTexture(IdMainTex, image);
        mpb.SetColor(IdTint, tint);
        mpb.SetFloat(IdBrightness, brightness);
        mpb.SetColor(IdBg, backgroundColor);
        mpb.SetVector(IdFit, new Vector4(fitScale.x, fitScale.y, aspect, 0f));
        mpb.SetVector(IdOffset, new Vector4(offset.x, offset.y, 0f, 0f));
        mpb.SetFloat(IdNoise, noiseAmount);
        mpb.SetFloat(IdNoiseSize, noiseSize);
        mpb.SetFloat(IdNoiseSpeed, noiseSpeed);
        mpb.SetFloat(IdScan, scanlineAmount);
        mpb.SetFloat(IdScanCount, scanlineCount);
        mpb.SetFloat(IdScanSpeed, scanlineSpeed);
        mpb.SetFloat(IdBar, rollBarAmount);
        mpb.SetFloat(IdBarSpeed, rollBarSpeed);
        mpb.SetFloat(IdFlicker, flicker);
        mpb.SetFloat(IdVignette, vignette);
        mpb.SetFloat(IdGlitch, g);
        mpb.SetFloat(IdSeed, seed);
        mpb.SetFloat(IdShift, shiftAmount);
        mpb.SetFloat(IdBands, bandCount);
        mpb.SetFloat(IdRgb, rgbSplit);
        mpb.SetFloat(IdBaseRgb, baseRgbSplit);
        mpb.SetFloat(IdBlock, blockAmount);
        mpb.SetFloat(IdBlockSize, blockSize);
        mpb.SetFloat(IdInvert, invertChance);
        mpb.SetFloat(IdFog, fogAmount);

        mpb.SetVector(IdUVRect, new Vector4(uvMin.x, uvMin.y, uvMax.x, uvMax.y));
        mpb.SetFloat(IdUVRot, uvRotate);
        mpb.SetVector(IdUVFlip, new Vector4(flipX ? 1f : 0f, flipY ? 1f : 0f, 0f, 0f));
        screen.SetPropertyBlock(mpb);
    }

    void ShowOriginal()
    {
        if (hidden && screen != null) screen.enabled = true;
        hidden = false;
    }

    Renderer FindScreen()
    {
        string want = (screenName ?? "").Replace(" ", "").ToLowerInvariant();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r.name.Replace(" ", "").ToLowerInvariant() == want) return r;
        return null;
    }

    // she 메쉬 크기 상자에서 가장 얇은 축 = 앞뒤, 나머지 두 축 중 위쪽에 가까운 것 = 세로 → 화면 가로 ÷ 세로
    float MeasureAspect()
    {
        Transform t = screen.transform;
        Bounds lb;
        var mf = screen.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) lb = mf.sharedMesh.bounds; else lb = screen.localBounds;
        Vector3[] w = { t.TransformVector(new Vector3(lb.size.x, 0, 0)), t.TransformVector(new Vector3(0, lb.size.y, 0)), t.TransformVector(new Vector3(0, 0, lb.size.z)) };
        int thin = 0;
        for (int k = 1; k < 3; k++) if (w[k].sqrMagnitude < w[thin].sqrMagnitude) thin = k;
        int a = (thin + 1) % 3, b = (thin + 2) % 3;
        bool aIsV = Mathf.Abs(w[a].normalized.y) >= Mathf.Abs(w[b].normalized.y);
        Vector3 v = aIsV ? w[a] : w[b], h = aIsV ? w[b] : w[a];
        if (v.sqrMagnitude < 1e-8f) return 1f;
        return h.magnitude / v.magnitude;
    }

    // ─────────────────────────────── F10 패널
    void OnGUI_Removed()   // [2026-12-03] 조절 창 제거 — 이름을 바꿔 유니티가 더는 부르지 않음
    {
        if (!Application.isPlaying) return;
        if (GUI.Button(new Rect(8, 64, 130, 24), panel ? "전광판 닫기 (F10)" : "전광판 ▶ F10")) panel = !panel;
        if (!panel) return;
        win = GUILayout.Window(GetInstanceID(), win, Draw, "전광판 she — 이미지 · 글리치 (F10)", GUILayout.Width(380));
    }

    void Draw(int id)
    {
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Min(640, Screen.height - 100)));
        GUILayout.Label("화면: " + (screen != null ? screen.name : "못 찾음") + (image == null ? "  ※ 이미지 없음" : "") + (material == null ? "  ※ 재질 없음" : ""));
        GUILayout.Label("── 화면 · 이미지 ──");
        screenOn = GUILayout.Toggle(screenOn, "이미지 화면 켜기");
        GUILayout.BeginHorizontal();
        if (GUILayout.Toggle(fit == FitMode.전체보이기, "전체 보이기")) fit = FitMode.전체보이기;
        if (GUILayout.Toggle(fit == FitMode.꽉채우기, "꽉 채우기")) fit = FitMode.꽉채우기;
        if (GUILayout.Toggle(fit == FitMode.늘이기, "늘이기")) fit = FitMode.늘이기;
        GUILayout.EndHorizontal();
        zoom = Sl("이미지 크기 (확대)", zoom, 0.3f, 3f);
        if (GUILayout.Button("네모 화면에 딱 맞추기 (크기 1 · 위치 가운데 · 전체 보이기)")) { zoom = 1f; offset = Vector2.zero; fit = FitMode.전체보이기; }   // [2026-12-03]
        offset.x = Sl("이미지 가로 위치", offset.x, -0.5f, 0.5f);
        offset.y = Sl("이미지 세로 위치", offset.y, -0.5f, 0.5f);
        brightness = Sl("밝기", brightness, 0f, 4f);
        tint = Col("색 보정", tint);
        fogAmount = Sl("안개 받음", fogAmount, 0f, 1f);
        GUILayout.Label("── she 화면 맞추기 (이미지가 돌아가 / 뒤집혀 보이면) ──");
        GUILayout.BeginHorizontal();
        GUILayout.Label("회전", GUILayout.Width(40));
        uvRotate = GUILayout.Toolbar(uvRotate, new[] { "0°", "90°", "180°", "270°" });
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        flipX = GUILayout.Toggle(flipX, "좌우 뒤집기");
        flipY = GUILayout.Toggle(flipY, "위아래 뒤집기");
        GUILayout.EndHorizontal();
        uvMin.x = Sl("UV 범위 왼쪽", uvMin.x, -0.5f, 1f);
        uvMax.x = Sl("UV 범위 오른쪽", uvMax.x, 0f, 1.5f);
        uvMin.y = Sl("UV 범위 아래", uvMin.y, -0.5f, 1f);
        uvMax.y = Sl("UV 범위 위", uvMax.y, 0f, 1.5f);
        screenAspectOverride = Sl("화면 비율 직접 (0=자동)", screenAspectOverride, 0f, 4f);
        GUILayout.Label("   자동 계산 화면 비율: " + measuredAspect.ToString("0.000") + "  (이미지 " + (image != null ? ((float)image.width / image.height).ToString("0.000") : "-") + ")");
        GUILayout.Label("── 노이즈 ──");
        noiseAmount = Sl("노이즈 세기", noiseAmount, 0f, 1f);
        noiseSize = Sl("노이즈 알갱이 수", noiseSize, 20f, 600f);
        noiseSpeed = Sl("노이즈 속도", noiseSpeed, 0f, 60f);
        scanlineAmount = Sl("주사선 세기", scanlineAmount, 0f, 1f);
        scanlineCount = Sl("주사선 개수", scanlineCount, 20f, 800f);
        scanlineSpeed = Sl("주사선 흐름", scanlineSpeed, -5f, 5f);
        rollBarAmount = Sl("흐르는 띠 세기", rollBarAmount, 0f, 1f);
        rollBarSpeed = Sl("흐르는 띠 속도", rollBarSpeed, -2f, 2f);
        flicker = Sl("깜빡임", flicker, 0f, 1f);
        vignette = Sl("가장자리 어둡게", vignette, 0f, 1f);
        GUILayout.Label("── 글리치 ──");
        glitchOn = GUILayout.Toggle(glitchOn, "글리치 켜기");
        if (GUILayout.Button("지금 글리치 한 번")) { burstEnd = Now + Mathf.Max(burstMin, burstMax); }
        baseGlitch = Sl("평소 약한 글리치", baseGlitch, 0f, 0.5f);
        burstStrength = Sl("터질 때 세기", burstStrength, 0f, 1f);
        intervalMin = Sl("간격 최소 (초)", intervalMin, 0.1f, 20f);
        intervalMax = Sl("간격 최대 (초)", intervalMax, 0.1f, 30f);
        burstMin = Sl("길이 최소 (초)", burstMin, 0.02f, 2f);
        burstMax = Sl("길이 최대 (초)", burstMax, 0.02f, 3f);
        glitchJitter = Sl("모양 바뀌는 횟수", glitchJitter, 1f, 60f);
        shiftAmount = Sl("띠 밀림 크기", shiftAmount, 0f, 0.5f);
        bandCount = Sl("띠 개수", bandCount, 2f, 60f);
        rgbSplit = Sl("RGB 분리", rgbSplit, 0f, 0.05f);
        baseRgbSplit = Sl("평소 RGB 분리", baseRgbSplit, 0f, 0.02f);
        blockAmount = Sl("블록 깨짐", blockAmount, 0f, 1f);
        blockSize = Sl("블록 크기", blockSize, 4f, 80f);
        invertChance = Sl("색 반전", invertChance, 0f, 1f);
        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("값 복사 (텍스트)")) { GUIUtility.systemCopyBuffer = ToText(); Debug.Log("[BillboardGlitch] 전광판 값을 복사했습니다. 플레이를 끈 뒤 컴포넌트 우클릭 → '클립보드의 전광판 값 붙여넣기' 로 저장하세요."); }
        if (GUILayout.Button("값 붙여넣기")) { string sk; int c = TextValuePaste.Apply(this, GUIUtility.systemCopyBuffer, out sk); Debug.Log("[BillboardGlitch] " + c + "개 붙여넣음" + (sk.Length > 0 ? " (건너뜀: " + sk + ")" : "")); }
        GUILayout.EndHorizontal();
        GUILayout.Label("플레이를 끄면 여기서 바꾼 값은 사라집니다.");
        GUILayout.EndScrollView();
        GUI.DragWindow();
    }

    static float Sl(string label, float v, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(150));
        v = GUILayout.HorizontalSlider(v, min, max);
        GUILayout.Label(v.ToString(max <= 0.05f ? "0.000" : "0.00"), GUILayout.Width(48));
        GUILayout.EndHorizontal();
        return v;
    }

    static Color Col(string label, Color c)
    {
        GUILayout.Label(label);
        c.r = Sl("   R", c.r, 0f, 1f); c.g = Sl("   G", c.g, 0f, 1f); c.b = Sl("   B", c.b, 0f, 1f);
        return c;
    }

    static string F(float v) { return v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture); }
    static string C(Color c) { return "{r: " + F(c.r) + ", g: " + F(c.g) + ", b: " + F(c.b) + ", a: " + F(c.a) + "}"; }
    static string V(Vector2 v) { return "{x: " + F(v.x) + ", y: " + F(v.y) + "}"; }

    string ToText()
    {
        return "screenOn: " + (screenOn ? 1 : 0) + "\nhideOriginal: " + (hideOriginal ? 1 : 0) + "\nfit: " + (int)fit + "\nzoom: " + F(zoom) + "\noffset: " + V(offset) +
               "\ntint: " + C(tint) + "\nbrightness: " + F(brightness) + "\nbackgroundColor: " + C(backgroundColor) + "\nuvRotate: " + uvRotate + "\nflipX: " + (flipX ? 1 : 0) + "\nflipY: " + (flipY ? 1 : 0) + "\nuvMin: " + V(uvMin) + "\nuvMax: " + V(uvMax) + "\nscreenAspectOverride: " + F(screenAspectOverride) + "\nfogAmount: " + F(fogAmount) +
               "\nnoiseAmount: " + F(noiseAmount) + "\nnoiseSize: " + F(noiseSize) + "\nnoiseSpeed: " + F(noiseSpeed) +
               "\nscanlineAmount: " + F(scanlineAmount) + "\nscanlineCount: " + F(scanlineCount) + "\nscanlineSpeed: " + F(scanlineSpeed) +
               "\nrollBarAmount: " + F(rollBarAmount) + "\nrollBarSpeed: " + F(rollBarSpeed) + "\nflicker: " + F(flicker) + "\nvignette: " + F(vignette) +
               "\nglitchOn: " + (glitchOn ? 1 : 0) + "\nbaseGlitch: " + F(baseGlitch) + "\nburstStrength: " + F(burstStrength) +
               "\nintervalMin: " + F(intervalMin) + "\nintervalMax: " + F(intervalMax) + "\nburstMin: " + F(burstMin) + "\nburstMax: " + F(burstMax) +
               "\nglitchJitter: " + F(glitchJitter) + "\nshiftAmount: " + F(shiftAmount) + "\nbandCount: " + F(bandCount) + "\nrgbSplit: " + F(rgbSplit) +
               "\nbaseRgbSplit: " + F(baseRgbSplit) + "\nblockAmount: " + F(blockAmount) + "\nblockSize: " + F(blockSize) + "\ninvertChance: " + F(invertChance);
    }

    [ContextMenu("클립보드의 전광판 값 붙여넣기")]
    void PasteFromClipboard()
    {
#if UNITY_EDITOR
        TextValuePaste.PasteFromClipboardEditor(this, "BillboardGlitch 전광판 값");
#endif
    }
}
