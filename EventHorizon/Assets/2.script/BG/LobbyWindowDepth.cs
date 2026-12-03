using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-12-03 추가] 로비(LobbyRoom) 유리창 + 창 안쪽 복도 "멀리 있어 보이게" 효과.
/// ① 유리: 1스테이지 상점(ShopWindowView)과 똑같은 유리 재질(M_ShopWindowGlass)·같은 위치 계산·같은 값으로 유리창 모듈에 유리 한 장을 그림.
///    (로비의 유리창 모듈도 상점과 같은 ShopWindow_GlassCut 재질이라 유리 면이 뚫려 있음 → 그 자리에 유리)
/// ② 깊이 안개: 모델은 그대로 두고, 창 안쪽 복도에 아주 옅은 안개 판을 앞→뒤로 여러 장 겹쳐 그림.
///    뒤에 있는 책장일수록 더 많은 판 뒤에 있으니 안개 색에 더 묻힘 = 공기 원근(멀리 있는 것처럼 흐리고 어둡게).
///    판은 매 프레임 "카메라에서 창 구멍을 통해 보이는 범위"만큼만 그려서 창 밖(바닥 · 천장 쪽)으로 새지 않음. 레이어 · 위치는 안 바꿈.
/// - 편집 화면에서도 보임. 플레이 중 F9(또는 화면 왼쪽 아래 버튼)로 조절 패널.
/// - 패널 "값 복사 (텍스트)" → 플레이 끈 뒤 컴포넌트 우클릭 "클립보드의 창 · 깊이 값 붙여넣기" 로 저장
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class LobbyWindowDepth : MonoBehaviour
{
    [Header("연결")]
    [Tooltip("유리창 모듈 이름에 들어 있는 글자 (영문 이름이면 GlassWindow 도 찾음)")] public string windowKeyword = "유리창";
    [Tooltip("비워 두면 자동으로 찾음")] public List<Transform> windowModules = new List<Transform>();
    [Tooltip("EventHorizon/ShopWindowGlass (M_ShopWindowGlass)")] public Material glassMaterial;
    [Tooltip("EventHorizon/LobbyDepthHaze (M_LobbyDepthHaze)")] public Material hazeMaterial;

    [Header("① 유리 (1스테이지 상점과 같은 값)")]
    public bool glassOn = true;
    public Color glassTint = new Color(0.55f, 0.62f, 0.68f, 1f);
    [Tooltip("[2026-12-03] 유리 전체(반사 · 그림자 · 색 모두)가 보이는 정도. 0 = 완전히 투명(유리 없는 것처럼), 1 = 원래대로")] [Range(0f, 1f)] public float glassVisibility = 0.5f;
    [Tooltip("0 = 완전히 비침, 1 = 유리 색으로 꽉 막힘 (높을수록 뿌옇게)")] [Range(0f, 1f)] public float glassOpacity = 0f;   // [2026-12-03] 더 투명하게 0
    [Range(0f, 1f)] public float glassSheen = 0f;
    [Range(0.02f, 0.5f)] public float glassSheenWidth = 0.18f;
    [Range(0f, 1.5f)] public float glassSheenAngle = 0.35f;
    [Range(0f, 1f)] public float glassReflect = 0.12f;
    // [2026-12-03] 긁힘 · 잔기스 · 노이즈 기능은 사용자 요청으로 로비 유리에서 뺌 (항상 0)
    [Range(0f, 1f)] public float glassGap = 0.77f;
    [Range(0f, 4f)] public float glassGapBlur = 1.5f;
    public Color glassGapColor = new Color(0.03f, 0.025f, 0.02f, 1f);
    // [2026-12-03] 틈새 그림자 보강 — 뒤가 어두우면 원래 틈새 그림자가 안 보여서, 유리 색 자체에도 그림자를 얹고 틀 둘레에도 그림자
    [Tooltip("틈새 그림자를 뿌연 유리 위에도 얹기 (0 = 상점과 같음)")] [Range(0f, 1f)] public float glassGapOnGlass = 1f;
    [Tooltip("유리 네 변(틀 둘레) 그림자 세기")] [Range(0f, 1f)] public float glassFrameShadow = 0.6f;
    [Tooltip("틀 둘레 그림자 폭 (월드 단위)")] [Range(0.05f, 3f)] public float glassFrameShadowWidth = 0.7f;

    [Header("② 창 안쪽 깊이 안개 (멀리 있어 보이게)")]
    public bool hazeOn = true;
    [Tooltip("안개 색 (방 안개처럼 어두운 청회색이 자연스러움)")] public Color hazeColor = new Color(0.09f, 0.095f, 0.115f, 1f);
    [Tooltip("맨 뒤에서 안개에 묻히는 정도. 0 = 없음, 1 = 안개 색으로 꽉")] [Range(0f, 1f)] public float hazeStrength = 0.6f;
    [Tooltip("1 = 고르게, 클수록 앞은 맑고 뒤에서 급하게 진해짐")] [Range(0.3f, 3f)] public float hazeCurve = 1.2f;
    [Tooltip("유리에서 이 거리 뒤부터 안개 시작 (월드 단위)")] [Range(0f, 20f)] public float hazeStart = 1.5f;
    [Tooltip("유리에서 이 거리 뒤에서 가장 진함 (안쪽 책장 맨 뒤 ≈ 25)")] [Range(2f, 60f)] public float hazeEnd = 27f;
    [Tooltip("안개 판 장수 (많을수록 부드러움)")] [Range(2, 24)] public int hazeLayers = 12;
    [Tooltip("위쪽을 더 진하게 (천장 쪽이 어둡게 묻힘)")] [Range(0f, 1f)] public float hazeTopDark = 0.3f;
    [Tooltip("판 가장자리 부드러움")] [Range(0f, 0.5f)] public float hazeEdgeSoft = 0.06f;
    [Tooltip("창 구멍보다 판을 이만큼 더 넓게 (1 = 딱 맞게)")] [Range(1f, 2f)] public float hazeMargin = 1.25f;

    [Header("조절 패널")]
    public KeyCode panelKey = KeyCode.F9;

    // 1스테이지 상점 유리창 모듈 기준 치수 (ShopWindowView 와 같음)
    const float FrontToGlass = 8.09f;
    const float OpeningW = 7.0f, OpeningH = 15.2f;

    static readonly int IdTint = Shader.PropertyToID("_Tint"), IdOpacity = Shader.PropertyToID("_Opacity"), IdSheen = Shader.PropertyToID("_Sheen"),
        IdSheenWidth = Shader.PropertyToID("_SheenWidth"), IdSheenAngle = Shader.PropertyToID("_SheenAngle"), IdEdgeDark = Shader.PropertyToID("_EdgeDark"),
        IdReflect = Shader.PropertyToID("_Reflect"), IdScratchAmount = Shader.PropertyToID("_ScratchAmount"), IdScratchStrength = Shader.PropertyToID("_ScratchStrength"),
        IdScratchSize = Shader.PropertyToID("_ScratchSize"), IdGapShadow = Shader.PropertyToID("_GapShadow"), IdGapBlur = Shader.PropertyToID("_GapBlur"),
        IdGapColor = Shader.PropertyToID("_GapColor"), IdGapOnGlass = Shader.PropertyToID("_GapOnGlass"), IdFrameShadow = Shader.PropertyToID("_FrameShadow"),
        IdFrameShadowWidth = Shader.PropertyToID("_FrameShadowWidth"), IdScratchMaxLen = Shader.PropertyToID("_ScratchMaxLen"), IdVisibility = Shader.PropertyToID("_Visibility"), IdColor = Shader.PropertyToID("_Color"), IdEdgeSoft = Shader.PropertyToID("_EdgeSoft"), IdTopDark = Shader.PropertyToID("_TopDark");

    Mesh quad;
    MaterialPropertyBlock mpbGlass;
    readonly List<MaterialPropertyBlock> mpbHaze = new List<MaterialPropertyBlock>();
    readonly List<Transform> found = new List<Transform>();
    float findTimer;
    bool panel; Rect win = new Rect(400, 20, 360, 10); Vector2 scroll;

    void Update()
    {
        if (Application.isPlaying)
        {
            try
            {
                if (false /* [2026-12-03] 조절 창 단축키 제거 */)
                {
                    var mood = GetComponent<LobbyMood>();   // [2026-12-03] 합친 패널의 "유리 · 깊이" 탭
                    if (mood != null && mood.isActiveAndEnabled) mood.TogglePanel(1); else panel = !panel;
                }
            }
            catch { }
        }
    }

    void LateUpdate() { Draw(); }

    List<Transform> Windows()
    {
        if (windowModules.Count > 0) return windowModules;
        float now = Time.realtimeSinceStartup;
        if (found.Count > 0 && now < findTimer) return found;
        findTimer = now + 1f;
        found.Clear();
        foreach (Transform c in transform)
        {
            string n = c.name;
            if ((!string.IsNullOrEmpty(windowKeyword) && n.Contains(windowKeyword)) || n.Contains("GlassWindow"))
                if (c.GetComponentInChildren<Renderer>() != null) found.Add(c);
        }
        return found;
    }

    void EnsureQuad()
    {
        if (quad != null) return;
        quad = new Mesh { name = "LobbyWindowDepth Quad (자동 생성)", hideFlags = HideFlags.HideAndDontSave };
        quad.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f) };
        quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        quad.RecalculateBounds();
    }

    // [2026-12-03 2차] 유리창 모델이 실제로 놓인 레이어에 그림 (로비 모델은 Default 레이어 → 2D 카메라(정사영)가 그림).
    //   예전엔 Room3D 에 그려서 3D 카메라에만 찍혀 로비에서는 안 보였음
    int DrawLayer()
    {
        var w = Windows();
        foreach (Transform t in w)
        {
            if (t == null) continue;
            var r = t.GetComponentInChildren<Renderer>();
            if (r != null) return r.gameObject.layer;
        }
        return gameObject.layer;
    }

    // 방(Room3D 레이어)을 그리는 원근 카메라
    Camera ViewCamera(int layer)
    {
        Camera m = Camera.main;
        if (m != null && (m.cullingMask & (1 << layer)) != 0) return m;
        foreach (Camera c in Camera.allCameras)
            if (c != null && (c.cullingMask & (1 << layer)) != 0) return c;   // [2026-12-03 2차] 정사영 카메라도 허용
        return m;
    }

    void Draw()
    {
        var wins = Windows();
        if (wins == null || wins.Count == 0) return;
        EnsureQuad();
        int layer = DrawLayer();

        if (glassOn && glassMaterial != null)
        {
            if (mpbGlass == null) mpbGlass = new MaterialPropertyBlock();
            mpbGlass.SetColor(IdTint, glassTint);
            mpbGlass.SetFloat(IdOpacity, glassOpacity);
            mpbGlass.SetFloat(IdSheen, glassSheen);
            mpbGlass.SetFloat(IdSheenWidth, glassSheenWidth);
            mpbGlass.SetFloat(IdSheenAngle, glassSheenAngle);
            mpbGlass.SetFloat(IdEdgeDark, 0f);
            mpbGlass.SetFloat(IdReflect, glassReflect);
            mpbGlass.SetFloat(IdScratchAmount, 0f);                    // [2026-12-03] 긁힘 기능 뺌
            mpbGlass.SetFloat(IdGapShadow, glassGap);
            mpbGlass.SetFloat(IdGapBlur, glassGapBlur);
            mpbGlass.SetColor(IdGapColor, glassGapColor);
            mpbGlass.SetFloat(IdGapOnGlass, glassGapOnGlass);              // [2026-12-03]
            mpbGlass.SetFloat(IdFrameShadow, glassFrameShadow);
            mpbGlass.SetFloat(IdFrameShadowWidth, glassFrameShadowWidth);
            mpbGlass.SetFloat(IdVisibility, glassVisibility);              // [2026-12-03] 더 투명하게
            foreach (Transform t in wins)
            {
                if (!Opening(t, out Vector3 c)) continue;
                Matrix4x4 m = Matrix4x4.TRS(c, Quaternion.identity, new Vector3(OpeningW * 0.5f, OpeningH * 0.5f, 1f));
                Graphics.DrawMesh(quad, m, glassMaterial, layer, null, 0, mpbGlass, false, false, false);
            }
        }

        if (hazeOn && hazeMaterial != null && hazeStrength > 0.001f)
        {
            int n = Mathf.Clamp(hazeLayers, 2, 24);
            while (mpbHaze.Count < n) mpbHaze.Add(new MaterialPropertyBlock());
            Camera cam = ViewCamera(layer);
            float z0 = Mathf.Min(hazeStart, hazeEnd - 0.5f);
            float prevT = 1f;   // 지금까지 남은 투과율
            for (int k = 1; k <= n; k++)
            {
                float u = (float)k / n;
                float cover = hazeStrength * Mathf.Pow(u, hazeCurve);   // 이 판 뒤에 있는 물체가 묻히는 총량
                float T = 1f - cover;
                float a = prevT > 1e-4f ? Mathf.Clamp01(1f - T / prevT) : 0f;
                prevT = T;
                var mpb = mpbHaze[k - 1];
                mpb.SetColor(IdColor, new Color(hazeColor.r, hazeColor.g, hazeColor.b, a));
                mpb.SetFloat(IdEdgeSoft, hazeEdgeSoft);
                mpb.SetFloat(IdTopDark, hazeTopDark);
                float d = Mathf.Lerp(z0, hazeEnd, (k - 0.5f) / n);   // 유리에서 뒤로 거리
                foreach (Transform t in wins)
                {
                    if (!Opening(t, out Vector3 c)) continue;
                    Matrix4x4 m = HazeMatrix(cam, c, c.z + d);
                    Graphics.DrawMesh(quad, m, hazeMaterial, layer, null, 0, mpb, false, false, false);
                }
            }
        }
    }

    // 유리 면 가운데 (ShopWindowView 와 같은 계산: 모듈 렌더러 범위 기준)
    static bool Opening(Transform t, out Vector3 c)
    {
        c = default;
        if (t == null || !t.gameObject.activeInHierarchy) return false;
        var r = t.GetComponentInChildren<Renderer>();
        if (r == null) return false;
        Bounds b = r.bounds;
        c = new Vector3(b.center.x, b.min.y + OpeningH * 0.5f, b.min.z + FrontToGlass);
        return true;
    }

    // 카메라에서 창 구멍 네 모서리를 지나 깊이 z 평면에 닿는 범위 → 그 크기의 판
    Matrix4x4 HazeMatrix(Camera cam, Vector3 c, float z)
    {
        float hw = OpeningW * 0.5f * hazeMargin, hh = OpeningH * 0.5f * hazeMargin;
        if (cam != null && !cam.orthographic)
        {
            Vector3 p = cam.transform.position;
            float dz = c.z - p.z;
            if (dz > 0.5f)
            {
                float k = (z - p.z) / dz;   // 1 보다 큼 (뒤로 갈수록 넓어짐)
                Vector3 center = new Vector3(p.x + (c.x - p.x) * k, p.y + (c.y - p.y) * k, z);
                return Matrix4x4.TRS(center, Quaternion.identity, new Vector3(hw * k, hh * k, 1f));
            }
        }
        float s = (cam != null && cam.orthographic) ? 1f : 1f + (z - c.z) * 0.04f;   // [2026-12-03 2차] 정사영이면 크기 그대로
        return Matrix4x4.TRS(new Vector3(c.x, c.y, z), Quaternion.identity, new Vector3(hw * s, hh * s, 1f));
    }

    // ─────────────────────────────── F9 패널
    // [2026-12-03] 같은 오브젝트에 LobbyMood 가 있으면 패널을 하나로 합침 (LobbyMood 패널의 "유리 · 깊이" 탭). F9 는 그 탭을 엶
    void OnGUI_Removed()   // [2026-12-03] 조절 창 제거 — 이름을 바꿔 유니티가 더는 부르지 않음
    {
        if (!Application.isPlaying) return;
        var mood = GetComponent<LobbyMood>();
        if (mood != null && mood.isActiveAndEnabled)
        {
            if (panel) { panel = false; mood.OpenPanel(1); }   // (키는 Update 에서 처리)
            return;
        }
        if (GUI.Button(new Rect(10, Screen.height - 34, 150, 26), panel ? "창 · 깊이 닫기 (F9)" : "창 · 깊이 (F9)")) panel = !panel;
        if (!panel) return;
        win = GUILayout.Window(GetInstanceID(), win, DrawPanel, "로비 유리창 · 안쪽 깊이 (F9)", GUILayout.Width(360));
    }

    void DrawPanel(int id)
    {
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Min(620, Screen.height - 80)));
        DrawControls();
        GUILayout.EndScrollView();
        GUI.DragWindow();
    }

    public void DrawControls()
    {
        GUILayout.Label("찾은 유리창: " + Windows().Count + "개" + (glassMaterial == null ? "  ※ 유리 재질 없음" : "") + (hazeMaterial == null ? "  ※ 안개 재질 없음" : ""));
        GUILayout.Label("── ② 안쪽 깊이 안개 (멀리 보이게) ──");
        hazeOn = GUILayout.Toggle(hazeOn, "깊이 안개 켜기");
        hazeColor = Col("안개 색", hazeColor);
        hazeStrength = Sl("멀리 묻히는 정도", hazeStrength, 0f, 1f);
        hazeCurve = Sl("앞은 맑게 (곡선)", hazeCurve, 0.3f, 3f);
        hazeStart = Sl("시작 거리 (유리 뒤)", hazeStart, 0f, 20f);
        hazeEnd = Sl("가장 진한 거리", hazeEnd, 2f, 60f);
        hazeLayers = Mathf.RoundToInt(Sl("판 장수", hazeLayers, 2f, 24f));
        hazeTopDark = Sl("위쪽 더 진하게", hazeTopDark, 0f, 1f);
        hazeEdgeSoft = Sl("가장자리 부드러움", hazeEdgeSoft, 0f, 0.5f);
        hazeMargin = Sl("판 여유 크기", hazeMargin, 1f, 2f);
        GUILayout.Label("── ① 유리 ──");
        glassOn = GUILayout.Toggle(glassOn, "유리 켜기");
        glassTint = Col("유리 색", glassTint);
        glassVisibility = Sl("유리 보이는 정도 (0 = 완전 투명)", glassVisibility, 0f, 1f);
        glassOpacity = Sl("유리 뿌연 정도", glassOpacity, 0f, 1f);
        glassSheen = Sl("반사 띠 세기", glassSheen, 0f, 1f);
        glassSheenWidth = Sl("반사 띠 굵기", glassSheenWidth, 0.02f, 0.5f);
        glassSheenAngle = Sl("반사 띠 기울기", glassSheenAngle, 0f, 1.5f);
        glassReflect = Sl("위쪽 반사 밝기", glassReflect, 0f, 1f);
        GUILayout.Label("── 틈새 그림자 ──");
        glassGap = Sl("틈새 그림자 세기 (문양틀 옆)", glassGap, 0f, 1f);
        glassGapBlur = Sl("틈새 그림자 부드러움", glassGapBlur, 0f, 4f);
        glassGapOnGlass = Sl("유리 위에도 그림자", glassGapOnGlass, 0f, 1f);
        glassFrameShadow = Sl("틀 둘레 그림자 세기", glassFrameShadow, 0f, 1f);
        glassFrameShadowWidth = Sl("틀 둘레 그림자 폭", glassFrameShadowWidth, 0.05f, 3f);
        glassGapColor = Col("그림자 색", glassGapColor);
        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("값 복사 (텍스트)")) { GUIUtility.systemCopyBuffer = ToText(); Debug.Log("[LobbyWindowDepth] 값을 복사했습니다. 플레이를 끈 뒤 컴포넌트 우클릭 → '클립보드의 창 · 깊이 값 붙여넣기' 로 저장하세요."); }
        if (GUILayout.Button("값 붙여넣기")) { string sk; int c = TextValuePaste.Apply(this, GUIUtility.systemCopyBuffer, out sk); Debug.Log("[LobbyWindowDepth] " + c + "개 붙여넣음" + (sk.Length > 0 ? " (건너뜀: " + sk + ")" : "")); }
        GUILayout.EndHorizontal();
        GUILayout.Label("플레이를 끄면 여기서 바꾼 값은 사라집니다.");
    }

    static float Sl(string label, float v, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(150));
        v = GUILayout.HorizontalSlider(v, min, max);
        GUILayout.Label(v.ToString("0.00"), GUILayout.Width(44));
        GUILayout.EndHorizontal();
        return v;
    }

    static Color Col(string label, Color c)
    {
        GUILayout.Label(label);
        c.r = Sl("   R", c.r, 0f, 1f); c.g = Sl("   G", c.g, 0f, 1f); c.b = Sl("   B", c.b, 0f, 1f);
        return c;
    }

    static string F(float v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
    static string C(Color c) { return "{r: " + F(c.r) + ", g: " + F(c.g) + ", b: " + F(c.b) + ", a: " + F(c.a) + "}"; }

    string ToText()
    {
        return "hazeOn: " + (hazeOn ? 1 : 0) + "\nhazeColor: " + C(hazeColor) + "\nhazeStrength: " + F(hazeStrength) + "\nhazeCurve: " + F(hazeCurve) +
               "\nhazeStart: " + F(hazeStart) + "\nhazeEnd: " + F(hazeEnd) + "\nhazeLayers: " + hazeLayers + "\nhazeTopDark: " + F(hazeTopDark) +
               "\nhazeEdgeSoft: " + F(hazeEdgeSoft) + "\nhazeMargin: " + F(hazeMargin) +
               "\nglassOn: " + (glassOn ? 1 : 0) + "\nglassTint: " + C(glassTint) + "\nglassOpacity: " + F(glassOpacity) + "\nglassSheen: " + F(glassSheen) +
               "\nglassSheenWidth: " + F(glassSheenWidth) + "\nglassSheenAngle: " + F(glassSheenAngle) + "\nglassReflect: " + F(glassReflect) +
               "\nglassGap: " + F(glassGap) + "\nglassGapBlur: " + F(glassGapBlur) +
               "\nglassGapOnGlass: " + F(glassGapOnGlass) + "\nglassFrameShadow: " + F(glassFrameShadow) + "\nglassFrameShadowWidth: " + F(glassFrameShadowWidth) +
               "\nglassGapColor: " + C(glassGapColor) + "\nglassVisibility: " + F(glassVisibility);
    }

    [ContextMenu("클립보드의 창 · 깊이 값 붙여넣기")]
    void PasteFromClipboard()
    {
#if UNITY_EDITOR
        TextValuePaste.PasteFromClipboardEditor(this, "LobbyWindowDepth 창 · 깊이 값");
#endif
    }
}
