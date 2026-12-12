using UnityEngine;

/// <summary>
/// [2026-12-09] 가짜 빛줄기 (볼류메트릭 포그 대신 쓰는 가벼운 것).
/// 스포트라이트에 붙이면, 실행할 때 그 빛 방향으로 납작한 판 한 장(셰이더 EventHorizon/LightBeamFlat)을 만들어 빛줄기처럼 보이게 한다.
/// - 조명을 그대로 따라간다: 위치 · 방향 · 퍼짐각 · 길이(Range) · 색 · 켜짐/꺼짐 · 세기가 바뀌면 빛줄기도 같이 바뀐다.
///   (2스테이지처럼 날씨가 조명을 옮기거나 끄는 방에서도 그대로 맞는다)
/// - 판은 항상 카메라를 정면으로 본다. 횡스크롤 시점에서는 원뿔 빛줄기와 같은 사다리꼴로 보인다.
/// - 판은 실행 중에만 만들어지고 저장되지 않는다 (SpotLightDust 의 먼지와 같은 방식).
/// - 진짜 안개가 켜진 곳에서는 스스로 숨는다 (전체 스위치 VolumetricFogSwitch, 2스테이지 방의 Room2SAtmosphere.volumetricFog).
/// </summary>
[DefaultExecutionOrder(1000)]   // 방 분위기 스크립트(Room2SAtmosphere 등)가 조명을 옮긴 뒤에 따라가도록
[RequireComponent(typeof(Light))]
[DisallowMultipleComponent]
public class FakeLightBeam : MonoBehaviour
{
    [Header("겉모습")]
    [Tooltip("빛줄기 재질 (셰이더 EventHorizon/LightBeamFlat). 색 · 세기는 아래 값과 조명 값으로 덮어쓴다")]
    public Material material;
    [Tooltip("빛줄기 진하기. 조명이 '기준 세기'일 때의 값")]
    [Range(0f, 1f)] public float strength = 0.17f;
    [Tooltip("기준 세기 (조명 Intensity). 조명이 이 값보다 어두워지면 빛줄기도 그만큼 옅어진다. 0 = 시작할 때의 조명 세기를 기준으로")]
    [Min(0f)] public float referenceIntensity = 0f;
    [Tooltip("빛줄기 최대 길이 (조명 Range 가 아주 길 때 자름)")]
    [Min(1f)] public float maxLength = 160f;
    [Tooltip("빛줄기 너비 배율 (1 = 조명 퍼짐각 그대로)")]
    [Range(0.2f, 3f)] public float widthScale = 1f;

    [Header("그리기")]
    [Tooltip("빛줄기를 그릴 층 이름 (3D 카메라가 그리는 층). 없으면 조명과 같은 층")]
    public string layerName = "Room3D";

    /// <summary>모든 가짜 빛줄기에 한꺼번에 곱하는 값 (전체를 옅게/진하게).</summary>
    public static float GlobalStrength = 1f;

    const string QuadName = "FakeBeam (자동 생성)";
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    static Mesh quadMesh;

    Light lightComp;
    Transform quad;
    MeshRenderer quadRenderer;
    MaterialPropertyBlock block;
    Camera cam;
    float refIntensity;
    Room2SAtmosphere atmosphere;   // 2스테이지 방이면 그 방의 분위기 (진짜 안개를 쓰는 방인지 확인용)

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        lightComp = GetComponent<Light>();
        if (refIntensity <= 0f) refIntensity = referenceIntensity > 0f ? referenceIntensity : Mathf.Max(0.0001f, lightComp.intensity);
        atmosphere = GetComponentInParent<Room2SAtmosphere>();
        EnsureQuad();
    }

    void OnDisable()
    {
        if (quad != null) quad.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (quad != null) Destroy(quad.gameObject);
    }

    void EnsureQuad()
    {
        if (quad != null || material == null) return;
        // 조명을 통째로 복제한 경우(2스테이지의 가는 빛줄기) 복제된 판이 이미 자식으로 있을 수 있다 → 새로 만들지 않고 그것을 씀
        Transform old = transform.Find(QuadName);
        GameObject go = old != null ? old.gameObject : new GameObject(QuadName);
        go.hideFlags = HideFlags.DontSave;
        int layer = LayerMask.NameToLayer(layerName);
        go.layer = layer >= 0 ? layer : gameObject.layer;
        if (old == null) go.transform.SetParent(transform, false);

        if (quadMesh == null) quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        MeshFilter mf = go.GetComponent<MeshFilter>();
        if (mf == null) mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = quadMesh;
        quadRenderer = go.GetComponent<MeshRenderer>();
        if (quadRenderer == null) quadRenderer = go.AddComponent<MeshRenderer>();
        quadRenderer.sharedMaterial = material;
        quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quadRenderer.receiveShadows = false;
        quad = go.transform;
    }

    void LateUpdate()
    {
        if (lightComp == null) return;
        if (quad == null) { EnsureQuad(); if (quad == null) return; }
        if (cam == null) cam = Camera.main;

        // 진짜 안개가 켜진 곳(전체 스위치 · 또는 이 방의 Room2SAtmosphere.volumetricFog)에서는 가짜 빛줄기를 숨김 — 둘이 겹쳐 보이지 않게
        bool realFog = VolumetricFogSwitch.RealFog || (atmosphere != null && atmosphere.volumetricFog);
        bool on = !realFog && cam != null && lightComp.enabled && lightComp.type == LightType.Spot && lightComp.intensity > 0f;
        Vector3 fwd = transform.forward, view = Vector3.forward, across = Vector3.zero;
        float flat = 0f;
        if (on)
        {
            // 화면에 비친 빛 방향 (카메라가 보는 방향 성분을 뺀 것). 빛이 카메라 쪽을 똑바로 향하면 줄기가 안 보이므로 숨김
            view = cam.transform.forward;
            across = fwd - view * Vector3.Dot(fwd, view);
            flat = across.magnitude;
            if (flat < 0.05f) on = false;
        }
        if (quad.gameObject.activeSelf != on) quad.gameObject.SetActive(on);
        if (!on) return;

        float len = Mathf.Min(lightComp.range, maxLength);
        float half = Mathf.Clamp(lightComp.spotAngle, 1f, 150f) * 0.5f * Mathf.Deg2Rad;
        float endRadius = Mathf.Min(len * Mathf.Tan(half), len * 1.5f) * widthScale;

        // 판의 위쪽(+Y)이 광원, 아래쪽이 빛줄기 끝. 판 가운데는 빛줄기 길이의 절반 지점
        quad.SetPositionAndRotation(transform.position + fwd * (len * 0.5f), Quaternion.LookRotation(view, -across / flat));
        float parentScale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        quad.localScale = new Vector3(endRadius * 2f / parentScale, len * flat / parentScale, 1f);

        if (block == null) block = new MaterialPropertyBlock();
        quadRenderer.GetPropertyBlock(block);
        block.SetColor(ColorId, lightComp.color);
        block.SetFloat(IntensityId, strength * GlobalStrength * Mathf.Clamp(lightComp.intensity / refIntensity, 0f, 1.5f));
        quadRenderer.SetPropertyBlock(block);
    }
}
