using UnityEngine;

/// <summary>
/// [2026-12-02 추가] 전광판(she) 평면을 둘러싼 틀의 가운데에 맞춰 주는 도구 (2스테이지 상점방용).
/// - 방 안에서 이름이 screenName(기본 "she")인 렌더러를 찾고, 그 주변에서 크기가 비슷한 "틀" 렌더러를 자동으로 찾는다.
///   (틀을 잘못 고르면 인스펙터의 Frame 칸에 틀 오브젝트를 직접 끌어다 넣으면 된다)
/// - 화면 가운데를 틀 가운데로 옮기고, fitSize 를 켜면 틀 안쪽 크기(가장자리 inset 만큼 뺀 크기)에 맞춰 늘이거나 줄인다.
/// - 편집 화면에서도 바로 적용된다 (프리팹을 열면 맞춰지고, 저장하면 그대로 남는다). 컴포넌트 우클릭 → "지금 다시 맞추기".
/// - 화면 앞뒤(깊이)는 건드리지 않는다. 앞으로 조금 빼고 싶으면 depthOffset 사용 (+ 가 카메라 쪽).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class BillboardFrameFit : MonoBehaviour
{
    [Header("대상")]
    [Tooltip("맞출 전광판 화면 오브젝트 이름 (공백 · 대소문자 무시)")] public string screenName = "she";
    [Tooltip("비워 두면 자동으로 찾음. 틀을 잘못 고르면 여기에 틀 오브젝트를 직접 넣기")] public Renderer frame;
    [Tooltip("자동으로 찾은 틀 이름 (확인용)")] public string foundFrameName = "";

    [Header("맞추기")]
    [Tooltip("켜면 계속 맞춘다 (편집 화면 · 플레이 모두). 끄면 지금 위치 그대로 둔다")] public bool autoFit = true;
    [Tooltip("켜면 틀 안쪽 크기에 맞춰 화면 크기도 바꾼다")] public bool fitSize = true;
    [Tooltip("틀 가장자리 두께 비율 (틀 전체 폭 대비, 한쪽)")] [Range(0f, 0.3f)] public float insetX = 0.05f;
    [Tooltip("틀 가장자리 두께 비율 (틀 전체 높이 대비, 한쪽)")] [Range(0f, 0.3f)] public float insetY = 0.03f;
    [Tooltip("가운데에서 조금 옮기기 (월드 단위)")] public Vector2 offset = Vector2.zero;
    [Tooltip("앞뒤로 옮기기 (+ 가 카메라 쪽, 월드 단위)")] public float depthOffset = 0f;

    Renderer screen;
    float baseZ = float.NaN;

    void OnEnable() { screen = null; baseZ = float.NaN; Fit(); }
    void OnValidate() { baseZ = float.NaN; Fit(); }
    void LateUpdate() { if (autoFit) Fit(); }

    [ContextMenu("지금 다시 맞추기")]
    void FitNow() { screen = null; baseZ = float.NaN; Fit(true); }

    void Fit(bool force = false)
    {
        if (!autoFit && !force) return;
        if (screen == null) screen = FindScreen();
        if (screen == null) return;
        Renderer f = frame != null ? frame : AutoFrame(screen);
        if (f == null) return;
        foundFrameName = f.name;

        Transform st = screen.transform;
        Bounds sb = screen.bounds, fb = f.bounds;

        // 크기 맞추기: 월드 X · Y 비율을 화면의 로컬 축에 나눠 곱한다
        if (fitSize && sb.size.x > 1e-4f && sb.size.y > 1e-4f)
        {
            float wantX = fb.size.x * (1f - 2f * insetX);
            float wantY = fb.size.y * (1f - 2f * insetY);
            float rx = wantX / sb.size.x, ry = wantY / sb.size.y;
            if (Mathf.Abs(rx - 1f) > 0.002f || Mathf.Abs(ry - 1f) > 0.002f)
            {
                Vector3 s = st.localScale;
                Vector3[] ax = { st.right, st.up, st.forward };
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = ax[i];
                    float wx = Mathf.Abs(a.x), wy = Mathf.Abs(a.y), wz = Mathf.Abs(a.z);
                    if (wz >= wx && wz >= wy) continue;          // 깊이 방향 축은 그대로
                    s[i] *= (wx >= wy) ? rx : ry;
                }
                st.localScale = s;
                sb = screen.bounds;
            }
        }

        // 위치 맞추기 (가로 · 세로만, 깊이는 처음 위치 + depthOffset)
        if (float.IsNaN(baseZ)) baseZ = st.position.z;
        Vector3 d = new Vector3(fb.center.x + offset.x - sb.center.x, fb.center.y + offset.y - sb.center.y, 0f);
        Vector3 p = st.position + d;
        p.z = baseZ - depthOffset;
        if ((p - st.position).sqrMagnitude > 1e-6f) st.position = p;
    }

    Renderer FindScreen()
    {
        string want = (screenName ?? "").Replace(" ", "").ToLowerInvariant();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r.name.Replace(" ", "").ToLowerInvariant() == want) return r;
        return null;
    }

    // 화면과 가로 · 세로 크기가 비슷하고(0.8~2.5배) 가장 가까이 있는 렌더러를 틀로 본다
    Renderer AutoFrame(Renderer scr)
    {
        Bounds sb = scr.bounds;
        Renderer best = null; float bestScore = float.MaxValue;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == scr || !(r is MeshRenderer)) continue;
            string n = r.name.Replace(" ", "").ToLowerInvariant();
            if (n.StartsWith("she")) continue;
            Bounds b = r.bounds;
            float kx = b.size.x / Mathf.Max(1e-4f, sb.size.x), ky = b.size.y / Mathf.Max(1e-4f, sb.size.y);
            if (kx < 0.8f || kx > 2.5f || ky < 0.8f || ky > 2.5f) continue;
            if (Mathf.Abs(b.center.z - sb.center.z) > Mathf.Max(sb.size.x, sb.size.y)) continue;
            float dist = Vector2.Distance(b.center, sb.center);
            if (dist > Mathf.Max(b.size.x, b.size.y)) continue;
            float score = dist + (Mathf.Abs(kx - 1.1f) + Mathf.Abs(ky - 1.1f)) * Mathf.Max(sb.size.x, sb.size.y) * 0.25f;
            if (score < bestScore) { bestScore = score; best = r; }
        }
        return best;
    }
}
