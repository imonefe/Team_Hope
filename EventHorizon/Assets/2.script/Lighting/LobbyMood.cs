using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;              // [2026-12-03] 화면 밝기(노출)용 Volume
using UnityEngine.Rendering.Universal;

/// <summary>
/// [2026-12-03 추가] 로비(LobbyRoom) 라이팅 분위기 — "등불 켜진 밤의 실내 서재" ([2026-12-03] 실외 달빛 느낌 → 실내로 변경).
/// 1스테이지 상점과 같은 모델을 쓰므로, 상점(따뜻한 호박색 · 랜턴 중심)과 반대로
/// 공기는 어둡고 차가운 청회색, 빛은 랜턴 · 위쪽 등이 만드는 따뜻한 웅덩이로만 (상점은 방 전체가 따뜻하게 밝음).
/// - 방 안의 RoomLighting · 달빛(방향광) · 큰 볼륨 빛줄기(스폿) · 랜턴 점광원 · 2D 빛줄기(LightShaftFX)를 한곳에서 조절
/// - 편집 화면에서도 바로 적용 (인스펙터 값 = 결과). 플레이 중 F8 로 조절 패널 열기 / 닫기
/// - 패널의 "값 복사 (텍스트)" → 플레이 끈 뒤 컴포넌트 우클릭 "클립보드의 로비 조명 값 붙여넣기" 로 저장
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class LobbyMood : MonoBehaviour
{
    [Header("연결 (비어 있으면 이름으로 자동 연결)")]
    public RoomLighting roomLighting;
    [Tooltip("위에서 은은하게 채우는 방향광 (기본: VolSpot_B)")] public Light moonLight;
    [Tooltip("위쪽 등에서 떨어지는 볼륨 스폿 (기본: VolSpot_A)")] public Light beamLight;
    [Tooltip("랜턴 점광원들 (기본: 이름이 'w (1)' 인 점광원)")] public List<Light> lanternLights = new List<Light>();
    [Tooltip("2D 빛줄기 (LightShaftFX)")] public LightShaftFX shaftFx;
    [Tooltip("[2026-12-03] 창 안쪽 복도를 비추는 점광원들 (이름이 '안쪽 복도 조명' 으로 시작)")] public List<Light> innerLights = new List<Light>();
    public bool applyInEditor = true;

    // [2026-12-03] 전체 밝기 — 환경광 · 모든 조명 세기를 한 번에 올리고 내림 (1 = 아래 값 그대로)
    [Header("전체 밝기 (한 번에 조절)")]
    [Tooltip("환경광 · 채움빛 · 등 빛 · 랜턴 · 안쪽 조명 세기에 모두 곱함")] [Range(0f, 3f)] public float masterBrightness = 1f;
    // [2026-12-03 2차] 조명과 상관없이 화면 자체를 밝게 / 어둡게 (후처리 노출). 로비 방이 있을 때만 적용, 방을 나가면 사라짐
    [Tooltip("켜면 아래 '화면 밝기'가 화면 전체(모델 · 배경 · 캐릭터)에 적용됨")] public bool exposureOn = true;
    [Tooltip("화면 밝기 (노출, EV). 0 = 그대로, + 밝게, - 어둡게. 0.5 ≈ 1.4배")] [Range(-2f, 3f)] public float screenExposure = 0.4f;
    [Tooltip("화면 대비. 0 = 그대로, - 로 하면 어두운 곳이 덜 뭉개짐")] [Range(-50f, 50f)] public float screenContrast = 0f;

    // [2026-12-03] 그림자 (입체감) — 랜턴 · 안쪽 조명 · 채움빛이 모델에 그림자를 드리움
    [Header("그림자 (입체감)")]
    public bool shadowsOn = true;
    [Tooltip("켜면 부드러운 그림자, 끄면 딱딱한 그림자")] public bool softShadows = true;
    [Tooltip("그림자 진하기. 0 = 없음, 1 = 완전히 검게")] [Range(0f, 1f)] public float shadowStrength = 0.85f;
    [Tooltip("랜턴 그림자")] public bool lanternShadows = true;
    [Tooltip("안쪽 복도 조명 그림자")] public bool innerShadows = true;
    [Tooltip("위쪽 채움빛(방향광) 그림자")] public bool moonShadows = true;

    [Header("방 전체")]
    public Color ambientColor = new Color(0.21f, 0.22f, 0.26f, 1f);   // [2026-12-03] 조금 더 밝게 (0.16 · 0.17 · 0.21 → )
    public Color fogColor = new Color(0.07f, 0.075f, 0.09f, 1f);
    [Range(0f, 1f)] public float skyboxBrightness = 0.15f;
    [Range(0f, 1f)] public float spriteMinBrightness = 0.22f;   // [2026-12-03] 0.18 →
    [Range(0f, 1f)] public float spineMinBrightness = 0.55f;

    [Header("위쪽 채움빛 (방향광 — 실내 반사광처럼 아주 약하게)")]
    public bool moonOn = true;
    public Color moonColor = new Color(0.55f, 0.6f, 0.72f, 1f);
    [Range(0f, 3f)] public float moonIntensity = 0.5f;   // [2026-12-03] 0.35 →
    [Range(0f, 90f)] public float moonPitch = 75f;
    [Range(-180f, 180f)] public float moonYaw = 0f;

    [Header("위쪽 등 빛 (볼륨 스폿)")]
    public bool beamOn = true;
    public Color beamColor = new Color(1f, 0.88f, 0.7f, 1f);
    [Range(0f, 3000f)] public float beamIntensity = 450f;

    [Header("2D 빛줄기 · 먼지")]
    public Color shaftColor = new Color(0.9f, 0.85f, 0.75f, 1f);
    [Range(0f, 3f)] public float shaftIntensity = 0.12f;
    public Color shaftDustColor = new Color(1f, 0.92f, 0.8f, 0.4f);

    [Header("랜턴 (실내 주 조명)")]
    public bool lanternOn = true;
    public Color lanternColor = new Color(1f, 0.68f, 0.36f, 1f);
    [Range(0f, 5f)] public float lanternIntensity = 3.2f;   // [2026-12-03] 2.6 →
    [Range(1f, 30f)] public float lanternRange = 15f;   // [2026-12-03] 13 →

    [Header("창 안쪽 복도 (안쪽이 보이도록)")]
    public bool innerOn = true;
    public Color innerColor = new Color(1f, 0.82f, 0.6f, 1f);
    [Range(0f, 10f)] public float innerIntensity = 3f;
    [Range(1f, 40f)] public float innerRange = 18f;

    bool panel; Rect win = new Rect(20, 44, 380, 10); Vector2 scroll;
    int tab;   // [2026-12-03] 0 = 조명, 1 = 유리 · 깊이 (LobbyWindowDepth)
    public void OpenPanel(int t) { panel = true; tab = t; }
    public void TogglePanel(int t) { if (panel && tab == t) panel = false; else { panel = true; tab = t; } }

    void OnEnable() { AutoLink(); Apply(); }
    void OnDisable() { KillVolume(); }   // [2026-12-03 2차]

    // ─────────────────────────────── [2026-12-03 2차] 화면 밝기 (후처리 노출) — 숨긴 전역 Volume 하나를 만들어 씀 (저장 안 됨)
    GameObject volGo; Volume vol; VolumeProfile volProfile; ColorAdjustments volColor;

    void ApplyExposure()
    {
        if (!exposureOn) { KillVolume(); return; }
        if (vol == null)
        {
            volGo = new GameObject("LobbyMood 화면 밝기 (자동 생성)") { hideFlags = HideFlags.HideAndDontSave };
            volGo.layer = 0;                                    // 카메라 Volume Mask = Default
            vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 100f;                                // 방 Volume(우선순위 10)보다 위 — 노출 · 대비만 덮어씀
            volProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            volProfile.hideFlags = HideFlags.HideAndDontSave;
            volColor = volProfile.Add<ColorAdjustments>(false);
            vol.sharedProfile = volProfile;
        }
        volColor.active = true;
        volColor.postExposure.overrideState = true;
        volColor.postExposure.value = screenExposure;
        volColor.contrast.overrideState = Mathf.Abs(screenContrast) > 0.01f;
        volColor.contrast.value = screenContrast;
    }

    void KillVolume()
    {
        if (volGo != null) { if (Application.isPlaying) Destroy(volGo); else DestroyImmediate(volGo); }
        if (volProfile != null) { if (Application.isPlaying) Destroy(volProfile); else DestroyImmediate(volProfile); }
        volGo = null; vol = null; volProfile = null; volColor = null;
    }
    void OnValidate() { if (applyInEditor || Application.isPlaying) { AutoLink(); Apply(); } }   // (화면 밝기 Volume 은 Update 에서 만듦 — OnValidate 안에서는 오브젝트를 만들지 않음)
    void Update()
    {
        if (Application.isPlaying) { try { if (false /* [2026-12-03] 조절 창 단축키 제거 */) TogglePanel(0); } catch { } }
        if (Application.isPlaying || applyInEditor) Apply();
    }
    // [2026-12-03] 다른 스크립트가 같은 프레임에 조명을 바꿔도 마지막에 패널 값이 이기도록 LateUpdate 에서 한 번 더 적용
    float relinkTimer;
    void LateUpdate()
    {
        if (!(Application.isPlaying || applyInEditor)) return;
        if (Time.realtimeSinceStartup > relinkTimer && NeedRelink()) { relinkTimer = Time.realtimeSinceStartup + 1f; AutoLink(); }
        Apply();
        ApplyExposure();   // [2026-12-03 2차]
    }

    bool NeedRelink()
    {
        if (roomLighting == null || moonLight == null || beamLight == null) return true;
        if (lanternLights.Count == 0) return true;
        foreach (var l in lanternLights) if (l == null) return true;
        return false;
    }

    // [2026-12-03] 그림자 켜기 / 끄기 · 진하기
    void SetShadow(Light l, bool want)
    {
        LightShadows s = (shadowsOn && want) ? (softShadows ? LightShadows.Soft : LightShadows.Hard) : LightShadows.None;
        if (l.shadows != s) l.shadows = s;
        l.shadowStrength = shadowStrength;
    }

    void AutoLink()
    {
        lanternLights.RemoveAll(x => x == null); innerLights.RemoveAll(x => x == null);   // [2026-12-03] 끊긴 연결 정리
        if (roomLighting == null) roomLighting = GetComponentInChildren<RoomLighting>(true);
        if (shaftFx == null) shaftFx = GetComponentInChildren<LightShaftFX>(true);
        if (moonLight == null || beamLight == null || lanternLights.Count == 0)
        {
            foreach (var l in GetComponentsInChildren<Light>(true))
            {
                if (moonLight == null && l.type == LightType.Directional) moonLight = l;
                else if (beamLight == null && l.type == LightType.Spot && l.name.StartsWith("VolSpot")) beamLight = l;
                else if (l.type == LightType.Point && l.name.StartsWith("안쪽 복도 조명")) { if (!innerLights.Contains(l)) innerLights.Add(l); }
                else if (l.type == LightType.Point && l.name.StartsWith("w") && !lanternLights.Contains(l)) lanternLights.Add(l);
            }
        }
    }

    void Apply()
    {
        if (roomLighting != null)
        {
            Color amb = ambientColor * masterBrightness; amb.a = 1f;   // [2026-12-03] 전체 밝기
            roomLighting.ambientColor = amb;
            roomLighting.fogColor = fogColor;
            roomLighting.skyboxBrightness = skyboxBrightness;
            roomLighting.spriteMinBrightness = spriteMinBrightness;
            roomLighting.spineMinBrightness = spineMinBrightness;
        }
        if (moonLight != null)
        {
            moonLight.enabled = moonOn;
            moonLight.color = moonColor;
            moonLight.intensity = moonIntensity * masterBrightness;
            moonLight.transform.rotation = Quaternion.Euler(moonPitch, moonYaw, 0f);
            SetShadow(moonLight, moonShadows);   // [2026-12-03]
        }
        if (beamLight != null)
        {
            beamLight.enabled = beamOn;
            beamLight.color = beamColor;
            beamLight.intensity = beamIntensity * masterBrightness;
        }
        if (shaftFx != null)
        {
            shaftFx.color = shaftColor;
            shaftFx.intensity = shaftIntensity;
            shaftFx.dustColor = shaftDustColor;
        }
        foreach (var l in lanternLights)
        {
            if (l == null) continue;
            l.enabled = lanternOn;
            l.color = lanternColor;
            l.intensity = lanternIntensity * masterBrightness;
            l.range = lanternRange;
            SetShadow(l, lanternShadows);   // [2026-12-03]
        }
        foreach (var l in innerLights)
        {
            if (l == null) continue;
            l.enabled = innerOn;
            l.color = innerColor;
            l.intensity = innerIntensity * masterBrightness;
            l.range = innerRange;
            SetShadow(l, innerShadows);   // [2026-12-03]
        }
    }

    // ─────────────────────────────── F8 패널
    void OnGUI_Removed()   // [2026-12-03] 조절 창 제거 — 이름을 바꿔 유니티가 더는 부르지 않음
    {
        if (!Application.isPlaying) return;
        // [2026-12-03] 화면 왼쪽 위에 여는 버튼 (키가 안 먹어도 클릭으로 열 수 있게). 조명 · 유리 패널을 하나로 합침
        GUI.depth = -100;
        if (GUI.Button(new Rect(8, 8, 170, 28), panel ? "로비 설정 닫기 (F8)" : "로비 조명 · 유리 ▶ F8")) panel = !panel;
        if (!panel) return;
        win = GUILayout.Window(GetInstanceID(), win, Draw, "로비 설정 (F8 조명 / F9 유리)", GUILayout.Width(380));
    }

    void Draw(int id)
    {
        var depth = GetComponent<LobbyWindowDepth>();
        if (depth != null) tab = GUILayout.Toolbar(tab, new[] { "조명 · 밝기", "유리 · 깊이" });
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Min(620, Screen.height - 90)));
        if (tab == 1 && depth != null) { depth.DrawControls(); GUILayout.EndScrollView(); GUI.DragWindow(); return; }
        // [2026-12-03] 연결 상태 (0개면 그 항목은 조절해도 안 바뀜)
        GUILayout.Label("연결: 방 조명 " + (roomLighting != null ? "O" : "X") + " · 채움빛 " + (moonLight != null ? "O" : "X") + " · 등 빛 " + (beamLight != null ? "O" : "X") +
                        " · 랜턴 " + lanternLights.Count + " · 안쪽 " + innerLights.Count);
        if (GUILayout.Button("다시 연결")) { roomLighting = null; moonLight = null; beamLight = null; shaftFx = null; lanternLights.Clear(); innerLights.Clear(); AutoLink(); }
        GUILayout.Label("── 화면 밝기 (가장 확실하게 바뀜) ──");
        exposureOn = GUILayout.Toggle(exposureOn, "화면 밝기 켜기");
        screenExposure = Sl("화면 밝기 (노출)", screenExposure, -2f, 3f);
        screenContrast = Sl("화면 대비", screenContrast, -50f, 50f);
        GUILayout.Label("── 그림자 (입체감) ──");
        shadowsOn = GUILayout.Toggle(shadowsOn, "그림자 켜기");
        softShadows = GUILayout.Toggle(softShadows, "부드러운 그림자");
        shadowStrength = Sl("그림자 진하기", shadowStrength, 0f, 1f);
        GUILayout.BeginHorizontal();
        lanternShadows = GUILayout.Toggle(lanternShadows, "랜턴");
        innerShadows = GUILayout.Toggle(innerShadows, "안쪽 조명");
        moonShadows = GUILayout.Toggle(moonShadows, "채움빛");
        GUILayout.EndHorizontal();
        GUILayout.Label("   (채움빛 각도를 낮추면 그림자가 옆으로 길게 생김)");
        GUILayout.Label("── 조명 전체 세기 ──");
        masterBrightness = Sl("조명 전체 세기 (배율)", masterBrightness, 0f, 3f);
        if (lanternLights.Count > 0 && lanternLights[0] != null) GUILayout.Label("   지금 랜턴 실제 세기: " + lanternLights[0].intensity.ToString("0.00") + (lanternLights[0].isActiveAndEnabled ? "" : " (꺼짐)"));
        GUILayout.Label("── 방 전체 ──");
        ambientColor = Col("환경광", ambientColor);
        fogColor = Col("안개 색", fogColor);
        skyboxBrightness = Sl("하늘 밝기", skyboxBrightness, 0f, 1f);
        spriteMinBrightness = Sl("스프라이트 최소 밝기", spriteMinBrightness, 0f, 1f);
        spineMinBrightness = Sl("캐릭터(스파인) 최소 밝기", spineMinBrightness, 0f, 1f);
        GUILayout.Label("── 위쪽 채움빛 (방향광) ──");
        moonOn = GUILayout.Toggle(moonOn, "채움빛 켜기");
        moonColor = Col("채움빛 색", moonColor);
        moonIntensity = Sl("채움빛 세기", moonIntensity, 0f, 3f);
        moonPitch = Sl("채움빛 높이 각도", moonPitch, 0f, 90f);
        moonYaw = Sl("채움빛 좌우 각도", moonYaw, -180f, 180f);
        GUILayout.Label("── 위쪽 등 빛 (볼륨 스폿) ──");
        beamOn = GUILayout.Toggle(beamOn, "등 빛 켜기");
        beamColor = Col("등 빛 색", beamColor);
        beamIntensity = Sl("등 빛 세기", beamIntensity, 0f, 3000f);
        GUILayout.Label("── 2D 빛줄기 · 먼지 ──");
        shaftColor = Col("2D 빛줄기 색", shaftColor);
        shaftIntensity = Sl("2D 빛줄기 세기", shaftIntensity, 0f, 3f);
        shaftDustColor = Col("먼지 색", shaftDustColor);
        GUILayout.Label("── 랜턴 ──");
        lanternOn = GUILayout.Toggle(lanternOn, "랜턴 불 켜기");
        lanternColor = Col("랜턴 색", lanternColor);
        lanternIntensity = Sl("랜턴 세기", lanternIntensity, 0f, 5f);
        lanternRange = Sl("랜턴 범위", lanternRange, 1f, 30f);
        GUILayout.Label("── 창 안쪽 복도 ──");
        innerOn = GUILayout.Toggle(innerOn, "안쪽 조명 켜기");
        innerColor = Col("안쪽 조명 색", innerColor);
        innerIntensity = Sl("안쪽 조명 세기", innerIntensity, 0f, 10f);
        innerRange = Sl("안쪽 조명 범위", innerRange, 1f, 40f);
        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("값 복사 (텍스트)")) { GUIUtility.systemCopyBuffer = ToText(); Debug.Log("[LobbyMood] 로비 조명 값을 복사했습니다. 플레이를 끈 뒤 컴포넌트 우클릭 → '클립보드의 로비 조명 값 붙여넣기' 로 저장하세요."); }
        if (GUILayout.Button("값 붙여넣기")) { string sk; int n = TextValuePaste.Apply(this, GUIUtility.systemCopyBuffer, out sk); Debug.Log("[LobbyMood] " + n + "개 붙여넣음" + (sk.Length > 0 ? " (건너뜀: " + sk + ")" : "")); }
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
        GUILayout.Label(v.ToString(max > 100f ? "0" : "0.00"), GUILayout.Width(44));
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
        return "shadowsOn: " + (shadowsOn ? 1 : 0) + "\nsoftShadows: " + (softShadows ? 1 : 0) + "\nshadowStrength: " + F(shadowStrength) +
               "\nlanternShadows: " + (lanternShadows ? 1 : 0) + "\ninnerShadows: " + (innerShadows ? 1 : 0) + "\nmoonShadows: " + (moonShadows ? 1 : 0) +
               "\nexposureOn: " + (exposureOn ? 1 : 0) + "\nscreenExposure: " + F(screenExposure) + "\nscreenContrast: " + F(screenContrast) +
               "\nmasterBrightness: " + F(masterBrightness) + "\nambientColor: " + C(ambientColor) + "\nfogColor: " + C(fogColor) + "\nskyboxBrightness: " + F(skyboxBrightness) +
               "\nspriteMinBrightness: " + F(spriteMinBrightness) + "\nspineMinBrightness: " + F(spineMinBrightness) +
               "\nmoonOn: " + (moonOn ? 1 : 0) + "\nmoonColor: " + C(moonColor) + "\nmoonIntensity: " + F(moonIntensity) +
               "\nmoonPitch: " + F(moonPitch) + "\nmoonYaw: " + F(moonYaw) +
               "\nbeamOn: " + (beamOn ? 1 : 0) + "\nbeamColor: " + C(beamColor) + "\nbeamIntensity: " + F(beamIntensity) +
               "\nshaftColor: " + C(shaftColor) + "\nshaftIntensity: " + F(shaftIntensity) + "\nshaftDustColor: " + C(shaftDustColor) +
               "\nlanternOn: " + (lanternOn ? 1 : 0) + "\nlanternColor: " + C(lanternColor) +
               "\nlanternIntensity: " + F(lanternIntensity) + "\nlanternRange: " + F(lanternRange) +
               "\ninnerOn: " + (innerOn ? 1 : 0) + "\ninnerColor: " + C(innerColor) + "\ninnerIntensity: " + F(innerIntensity) + "\ninnerRange: " + F(innerRange);
    }

    [ContextMenu("클립보드의 로비 조명 값 붙여넣기")]
    void PasteFromClipboard()
    {
#if UNITY_EDITOR
        TextValuePaste.PasteFromClipboardEditor(this, "LobbyMood 로비 조명 값");
#endif
        Apply();
    }
}
