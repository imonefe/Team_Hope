using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 최종 보스방 황금 고리 덧씌움 배경 연출 ("일식 + 홀로그램 HUD + 천문 도형")
/// - 방의 GoldRing 렌더러 크기에서 가운데 · 반지름을 자동으로 읽음 (Room1SGoldRingFx 와 같은 방식, 고리 자체는 건드리지 않음)
/// - 고리와 같은 3D 공간 · 같은 레이어에 사각형 하나를 Graphics.DrawMesh 로 고리 바로 앞(카메라 쪽)에 그림
///   → 카메라가 움직여도 고리에 붙어 있고, 편집 화면(씬 뷰)에서도 보임. 프리팹 · 씬에 메쉬가 저장되지 않음
/// - 그림은 전부 셰이더 FBRingCrown (재질 M_FBRingCrown) — 레이어별 켜고 끄기 · 색 · 속도는 재질 창에서
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class FBRingCrown : MonoBehaviour
{
    [Header("대상 고리 (비우면 부모 아래에서 이름으로 찾음)")]
    public Transform ring;
    public string ringName = "GoldRing";
    [Tooltip("자동 계산이 이상할 때만 켜고 직접 입력 (월드 좌표)")]
    public bool useManualRing;
    public Vector3 manualCenter;
    public float manualRadius = 22f;

    [Header("그리기")]
    public Material material;
    [Tooltip("연출의 '고리 반지름 1' = 실제 고리 바깥 반지름 × 이 값 (HUD 고리를 금색 고리 어디에 겹칠지)")]
    public float radiusScale = 0.985f;
    [Tooltip("사각형 반 변 / 고리 반지름. 빛줄기가 잘리면 키움 (셰이더 _Extent 로 같이 넘어감)")]
    public float extent = 3.2f;
    [Tooltip("고리보다 카메라 쪽으로 얼마나 앞에 그릴지 (월드). 녹은 금 · 방울보다 앞에 오게")]
    public float towardCamera = 1.2f;
    [Tooltip("연출 전체 회전 (도). 빛줄기 · 초승달 방향을 돌릴 때")]
    public float rotationDeg = 0f;

    [Header("빛줄기 파티클 (자식 Crown Rays)")]
    [Tooltip("[2026-12-01] 가운데 별에서 뻗는 빛줄기 파티클. 매 프레임 고리 가운데 · 고리 크기에 맞춰 옮김 (파티클 크기 1 = 고리 반지름)")]
    public Transform rays;
    [Tooltip("[2026-12-01] 빛줄기 전체 크기 배율")]
    public float raysScale = 1f;
    [Tooltip("[2026-12-01] 연출 사각형보다 카메라 쪽으로 얼마나 더 앞에 둘지 (월드)")]
    public float raysForward = 0.1f;

    Transform ringFound;
    Renderer[] ringRenderers;
    Mesh quad;
    MaterialPropertyBlock mpb;
    bool warned;
    static readonly int ExtentId = Shader.PropertyToID("_Extent");
    static readonly int TimeId = Shader.PropertyToID("_CrownTime");   // [2026-12-01]

    void OnEnable()
    {
        mpb = new MaterialPropertyBlock();
        ringRenderers = null;
        warned = false;
        if (quad == null) quad = BuildQuad();
    }

    void OnDisable()
    {
        if (quad == null) return;
        if (Application.isPlaying) Destroy(quad); else DestroyImmediate(quad);
        quad = null;
    }

    // "방 바로 플레이" 때 프리팹 편집 화면의 복사본까지 그려지는 것 방지 (Room1SGoldRingFx 와 같은 처리)
    bool SkipPreviewCopyDuringPlay()
    {
#if UNITY_EDITOR
        return Application.isPlaying && UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene);
#else
        return false;
#endif
    }

    void LateUpdate()
    {
        if (SkipPreviewCopyDuringPlay() || material == null) return;
        if (quad == null) quad = BuildQuad();
        if (!GetRing(out Vector3 c, out float R, out int layer))
        {
            if (!warned) { warned = true; Debug.LogWarning("[FBRingCrown] 고리 '" + ringName + "' 를 못 찾았습니다. Ring 칸에 직접 넣거나 Use Manual Ring 을 켜세요.", this); }
            return;
        }

        float rr = R * radiusScale;
        Vector3 toCam = Vector3.back;
        Camera cam = Camera.main;
        if (cam != null) { Vector3 d = cam.transform.position - c; if (d.sqrMagnitude > 1e-6f) toCam = d.normalized; }
        Vector3 pos = c + toCam * towardCamera;
        float size = rr * 2f * extent;
        Matrix4x4 m = Matrix4x4.TRS(pos, Quaternion.Euler(0f, 0f, rotationDeg), new Vector3(size, size, 1f));

        // [2026-12-01] 빛줄기 파티클을 고리 가운데로 (크기 = 고리 반지름, 회전 = 연출과 같게)
        if (rays != null)
        {
            Vector3 rp = pos + toCam * raysForward;
            Quaternion rr2 = Quaternion.Euler(0f, 0f, rotationDeg);
            if ((rays.position - rp).sqrMagnitude > 1e-8f) rays.position = rp;
            if (Quaternion.Angle(rays.rotation, rr2) > 0.01f) rays.rotation = rr2;
            Vector3 ps = rays.parent != null ? rays.parent.lossyScale : Vector3.one;
            float sc = rr * raysScale;
            Vector3 ls = new Vector3(sc / Mathf.Max(1e-4f, Mathf.Abs(ps.x)), sc / Mathf.Max(1e-4f, Mathf.Abs(ps.y)), sc / Mathf.Max(1e-4f, Mathf.Abs(ps.z)));
            if ((rays.localScale - ls).sqrMagnitude > 1e-8f) rays.localScale = ls;
        }

        mpb.SetFloat(ExtentId, extent);
        // [2026-12-01] 시간을 스크립트가 넣음 (씬 뷰 · 게임 뷰가 같은 시간으로 그려지게). 플레이 중엔 게임 시간 → 일시 정지하면 연출도 멈춤
        mpb.SetFloat(TimeId, Application.isPlaying ? PauseClock.Time : (float)(Time.realtimeSinceStartupAsDouble % 3600.0));
        Graphics.DrawMesh(quad, m, material, layer, null, 0, mpb, false, false, false);
    }

    bool GetRing(out Vector3 c, out float R, out int layer)
    {
        c = transform.position; R = manualRadius; layer = gameObject.layer;
        Transform t = ring != null ? ring : ringFound;
        if (useManualRing)
        {
            c = manualCenter; R = Mathf.Max(0.5f, manualRadius);
            if (t != null) layer = t.gameObject.layer;
            return true;
        }
        if (t == null)
        {
            if (warned && (Time.frameCount % 60) != 0) return false;   // 못 찾으면 1초에 한 번만 다시 찾음
            Transform root = transform.parent != null ? transform.parent : transform.root;
            ringFound = FindByName(root, ringName);
            t = ringFound;
            ringRenderers = null;
        }
        if (t == null) return false;
        if (ringRenderers == null || ringRenderers.Length == 0 || ringRenderers[0] == null)
            ringRenderers = t.GetComponentsInChildren<Renderer>(true);
        if (ringRenderers.Length == 0) return false;

        Bounds b = ringRenderers[0].bounds;
        for (int i = 1; i < ringRenderers.Length; i++) if (ringRenderers[i] != null) b.Encapsulate(ringRenderers[i].bounds);
        c = b.center;
        R = Mathf.Max(0.5f, b.extents.y);
        layer = t.gameObject.layer;
        return true;
    }

    static Transform FindByName(Transform root, string n)
    {
        if (root == null) return null;
        if (root.name == n) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform r = FindByName(root.GetChild(i), n);
            if (r != null) return r;
        }
        return null;
    }

    static Mesh BuildQuad()
    {
        var q = new Mesh { name = "FBRingCrownQuad", hideFlags = HideFlags.HideAndDontSave };
        q.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        q.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        q.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        q.RecalculateBounds();
        return q;
    }
}
