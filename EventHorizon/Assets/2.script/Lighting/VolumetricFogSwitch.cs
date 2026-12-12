using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [2026-12-09] 볼류메트릭 포그(진짜 공기 안개) 전체 스위치 — 씬에 놓을 필요 없음 (게임이 켜지면 스스로 생김).
///
///  - 꺼짐 (기본): 방마다 정해 둔 대로. 지금은 모든 방이 가짜 빛줄기 (2스테이지 방도 Room2SAtmosphere.volumetricFog 가 전부 꺼져 있음 — 방마다 켜면 그 방만 진짜 안개)
///  - 켜짐: 모든 방에서 진짜 안개를 쓰고 가짜 빛줄기를 숨긴다 (무거움 — 좋은 PC 용 · 비교용)
///
///  - 바꾸는 법: 제작자 키가 켜져 있을 때 F11, 또는 에디터 메뉴 "EventHorizon/볼류메트릭 포그 켜기 · 끄기", 또는 코드에서 VolumetricFogSwitch.Set(true/false)
///  - 고른 값은 이 PC 에 저장된다 (다음 실행에도 유지)
///
/// 켜짐일 때 하는 일 (1초마다 새로 들어온 방을 살핌)
///  1) 우선순위가 가장 높은 전역 볼륨을 하나 만들어 'Volumetric Fog > Enabled' 만 켠다 (밀도 · 거리 같은 값은 방 프로필 것을 그대로 씀)
///  2) 꺼 둔 방 안개 볼륨(VolumetricTest 의 Volume)을 다시 켠다
///  3) 가짜 빛줄기(셰이더 EventHorizon/LightBeamFlat 을 쓰는 판)를 숨긴다
/// 꺼짐으로 돌아가면 위 셋을 전부 되돌린다.
/// </summary>
public class VolumetricFogSwitch : MonoBehaviour
{
    const KeyCode ToggleKey = KeyCode.F11;   // [2026-12-09] F10 → F11 (1스테이지 전광판 BillboardGlitch 패널 키 F10 과 겹쳐서)
    const string PrefKey = "EH_RealVolumetricFog";
    const string FakeBeamShader = "EventHorizon/LightBeamFlat";
    const float ScanInterval = 1f;

    /// <summary>true = 모든 방에서 진짜 안개</summary>
    public static bool RealFog { get; private set; }

    static VolumetricFogSwitch instance;

    GameObject overrideGo;
    VolumeProfile overrideProfile;
    readonly List<Volume> reEnabled = new List<Volume>();
    readonly List<Renderer> hidden = new List<Renderer>();
    float nextScan, noticeUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; RealFog = PlayerPrefs.GetInt(PrefKey, 0) == 1; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("[VolumetricFogSwitch]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<VolumetricFogSwitch>();
    }

    /// <summary>진짜 안개 켜기(true) / 끄기(false). 값은 이 PC 에 저장된다.</summary>
    public static void Set(bool realFog)
    {
        RealFog = realFog;
        PlayerPrefs.SetInt(PrefKey, realFog ? 1 : 0);
        PlayerPrefs.Save();
        if (instance != null) instance.Changed();
        Debug.Log("[안개] 볼류메트릭 포그(진짜 안개) 전체 스위치: " + (realFog ? "켜짐 — 모든 방 진짜 안개" : "꺼짐 — 방 설정대로"));
    }

    public static void Toggle() { Set(!RealFog); }

    void Changed()
    {
        noticeUntil = Time.unscaledTime + 2.5f;
        if (RealFog) { nextScan = 0f; ApplyReal(); }
        else Revert();
    }

    void Update()
    {
        if (Input.GetKeyDown(ToggleKey) && DevKeys.On) Toggle();
        if (RealFog && Time.unscaledTime >= nextScan) ApplyReal();
    }

    void ApplyReal()
    {
        nextScan = Time.unscaledTime + ScanInterval;

        // 1) 'Enabled' 만 켜는 전역 볼륨
        if (overrideGo == null)
        {
            overrideGo = new GameObject("[진짜 안개 켜기 볼륨 - 자동 생성]");
            overrideGo.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(overrideGo);
            var v = overrideGo.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 1000f;
            overrideProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            overrideProfile.hideFlags = HideFlags.DontSave;
            var fog = overrideProfile.Add<VolumetricFogVolumeComponent>(false);
            fog.enabled.Override(true);
            fog.enableAdditionalLightsContribution.Override(true);
            v.sharedProfile = overrideProfile;
        }
        if (!overrideGo.activeSelf) overrideGo.SetActive(true);

        // 2) 꺼 둔 방 안개 볼륨 다시 켜기
        foreach (var v in FindObjectsOfType<Volume>(true))
        {
            if (v == null || v.enabled || v.sharedProfile == null) continue;
            if (!v.sharedProfile.Has<VolumetricFogVolumeComponent>()) continue;
            v.enabled = true;
            reEnabled.Add(v);
        }

        // 3) 가짜 빛줄기 숨기기
        foreach (var r in FindObjectsOfType<MeshRenderer>())
        {
            if (r == null || !r.enabled) continue;
            Material m = r.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name != FakeBeamShader) continue;
            r.enabled = false;
            hidden.Add(r);
        }
    }

    void Revert()
    {
        if (overrideGo != null) overrideGo.SetActive(false);
        foreach (var v in reEnabled) if (v != null) v.enabled = false;
        reEnabled.Clear();
        foreach (var r in hidden) if (r != null) r.enabled = true;
        hidden.Clear();
    }

    void OnDestroy()
    {
        if (overrideGo != null) Destroy(overrideGo);
        if (overrideProfile != null) Destroy(overrideProfile);
    }

    // 바꾼 직후 잠깐 화면 왼쪽 위에 지금 상태를 보여 줌
    void OnGUI()
    {
        if (Time.unscaledTime > noticeUntil) return;
        GUI.Label(new Rect(16f, 16f, 700f, 30f), RealFog ? "볼류메트릭 포그: 켜짐 (모든 방 진짜 안개)" : "볼류메트릭 포그: 꺼짐 (방 설정대로)");
    }
}
