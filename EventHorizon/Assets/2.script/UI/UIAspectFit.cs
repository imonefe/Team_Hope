using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [2026-12-02] 21:9 처럼 16:9 보다 넓은(또는 좁은) 화면에서 화면에 붙는 UI(Screen Space - Overlay 캔버스)를
/// 게임 화면(16:9, AspectRatioEnforcer 가 레터박스로 맞춘 영역) 안에 가둔다.
///
/// 왜: 게임 화면(카메라)은 16:9 로 가운데에 고정되는데 Overlay 캔버스는 모니터 전체 크기를 따라가서,
///     21:9 모니터에서 왼쪽 · 오른쪽에 붙은 UI 가 검은 여백 쪽으로 밀려나거나 늘어나 보였음.
///
/// 하는 일 (화면 비율이 16:9 와 다를 때만, 16:9 화면에서는 아무것도 바뀌지 않음)
///  - 모든 맨 위 Overlay 캔버스의 '바로 아래 자식'들의 기준점(anchor)을 16:9 영역 안으로 옮긴다.
///    (위치 · 크기 값과 오브젝트 구조는 그대로 — transform.Find 경로도 그대로)
///  - Scale With Screen Size 캔버스는 넓은 화면에서 높이 기준, 좁은 화면에서 너비 기준으로 맞춰 16:9 때와 같은 크기로 보이게 한다.
///  - 씬에 놓을 필요 없음 (게임이 시작되면 스스로 하나 만들어짐). 0.25초마다 새로 생긴 캔버스도 챙긴다.
/// </summary>
public class UIAspectFit : MonoBehaviour
{
    const float TargetAspect = 16f / 9f;
    static UIAspectFit inst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        var go = new GameObject("UIAspectFit");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        inst = go.AddComponent<UIAspectFit>();
    }

    struct Anchors { public Vector2 min, max; }
    readonly Dictionary<RectTransform, Anchors> original = new Dictionary<RectTransform, Anchors>();
    readonly Dictionary<CanvasScaler, float> originalMatch = new Dictionary<CanvasScaler, float>();
    int lastW, lastH;
    float scanTimer;

    void LateUpdate()
    {
        bool resized = Screen.width != lastW || Screen.height != lastH;
        scanTimer -= Time.unscaledDeltaTime;
        if (!resized && scanTimer > 0f) return;
        scanTimer = 0.25f;
        lastW = Screen.width; lastH = Screen.height;
        Apply(resized);
    }

    void Apply(bool resized)
    {
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float kx = aspect > TargetAspect + 0.01f ? TargetAspect / aspect : 1f;   // 넓은 화면: 가로를 이 비율로
        float ky = aspect < TargetAspect - 0.01f ? aspect / TargetAspect : 1f;   // 좁은 화면: 세로를 이 비율로

        if (original.Count > 400) Cleanup();

        foreach (var c in FindObjectsOfType<Canvas>(true))
        {
            if (c == null || !c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;

            var sc = c.GetComponent<CanvasScaler>();
            if (sc != null && sc.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                if (!originalMatch.ContainsKey(sc)) originalMatch[sc] = sc.matchWidthOrHeight;
                sc.matchWidthOrHeight = kx < 1f ? 1f : ky < 1f ? 0f : originalMatch[sc];
            }

            Transform t = c.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var rt = t.GetChild(i) as RectTransform;
                if (rt == null) continue;
                bool known = original.TryGetValue(rt, out Anchors a);
                if (known && !resized) continue;   // 이미 맞춘 것은 화면 크기가 바뀔 때만 다시
                if (!known) { a = new Anchors { min = rt.anchorMin, max = rt.anchorMax }; original[rt] = a; }
                rt.anchorMin = Map(a.min, kx, ky);
                rt.anchorMax = Map(a.max, kx, ky);
            }
        }
    }

    static Vector2 Map(Vector2 v, float kx, float ky) => new Vector2(0.5f + (v.x - 0.5f) * kx, 0.5f + (v.y - 0.5f) * ky);

    void Cleanup()
    {
        var dead = new List<RectTransform>();
        foreach (var k in original.Keys) if (k == null) dead.Add(k);
        foreach (var k in dead) original.Remove(k);
        var deadSc = new List<CanvasScaler>();
        foreach (var k in originalMatch.Keys) if (k == null) deadSc.Add(k);
        foreach (var k in deadSc) originalMatch.Remove(k);
    }
}
