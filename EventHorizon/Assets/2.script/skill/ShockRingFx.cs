using UnityEngine;

// [2026-12-03 신규] 고리 충격파 이펙트 (건틀릿 무기 스킬 '잔타'의 충격파)
//   얇고 또렷한 고리가 순식간에 퍼진 뒤(expandTime), 그 자리에서 몇 조각의 호로 끊기며 타서 사라짐(디졸브)
//   그림 = 사각 판(Quad) 한 장 + 재질 M_GauntletShockRing (셰이더 AdditiveFlow: 고리 그림 T_ShockRing + 디졸브 무늬 T_ShockRing_Dissolve)
//   디졸브 무늬가 '각도'에 따라 밝기가 달라서, 디졸브 양이 올라가면 고리가 호 몇 조각으로 끊어지며 사라짐
//   이 스크립트는 크기(퍼짐)와 재질의 디졸브 양 · 색만 시간에 따라 바꿈 (재질 자체는 안 건드리고 렌더러에만 값을 넘김)
public class ShockRingFx : MonoBehaviour
{
    [Tooltip("고리가 다 퍼지는 데 걸리는 시간(초) — 처음에 빠르고 끝에 느리게")]
    public float expandTime = 0.12f;
    [Tooltip("전체 수명(초)")]
    public float life = 0.8f;
    [Tooltip("수명의 이 비율부터 끊기며 사라지기 시작 (0~1)")]
    [Range(0f, 1f)] public float dissolveStart = 0.2f;
    [Tooltip("처음 크기 (다 퍼졌을 때를 1 로)")]
    [Range(0f, 1f)] public float startScale = 0.15f;
    [Tooltip("다 퍼진 뒤 수명 끝까지 조금 더 커지는 정도 (1 = 그대로)")]
    public float drift = 1.06f;
    [Tooltip("색 밝기 배율 (1 보다 크면 빛 번짐)")]
    public float intensity = 2.5f;
    [Tooltip("색을 흰색 쪽으로 섞는 정도 (0 = 넘겨받은 색 그대로, 1 = 흰색)")]
    [Range(0f, 1f)] public float whiten = 0.55f;
    [Tooltip("고리 그림에서 고리 선이 판 크기의 몇 배 지름인지 (T_ShockRing = 0.88)")]
    public float ringInTexture = 0.88f;
    [Tooltip("[2026-12-03] 고리 전체 크기 배율 (판을 통째로 줄이므로 선 굵기도 같이 줄어듦). 피해 범위와는 상관없이 그림만")]
    public float sizeScale = 1f;
    public string sortingLayerName = "근경2D";
    public int sortingOrder = 49;

    float radius = 1f; Color color = Color.white; float t;
    Renderer rend; MaterialPropertyBlock block;
    static readonly int DissolveId = Shader.PropertyToID("_DissolveAmount");
    static readonly int TintId = Shader.PropertyToID("_TintColor");

    /// <summary>pos 에 반지름 radius 짜리 고리 충격파를 하나 만듦</summary>
    public static void Spawn(GameObject prefab, Vector3 pos, float radius, Color color)
    {
        if (prefab == null) return;
        ShockRingFx fx = Instantiate(prefab, pos, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))).GetComponent<ShockRingFx>();
        if (fx == null) return;
        fx.radius = radius; fx.color = color;
        fx.Apply();
    }

    void Awake()
    {
        rend = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        if (rend != null) { rend.sortingLayerName = sortingLayerName; rend.sortingOrder = sortingOrder; }
        Apply();
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t >= life) { Destroy(gameObject); return; }
        Apply();
    }

    void Apply()
    {
        float u = Mathf.Clamp01(t / Mathf.Max(0.01f, life));
        float e = Mathf.Clamp01(t / Mathf.Max(0.01f, expandTime));
        e = 1f - (1f - e) * (1f - e) * (1f - e);                       // Ease Out: 순식간에 퍼지고 끝에서 멈칫
        float grow = Mathf.Lerp(startScale, 1f, e) * Mathf.Lerp(1f, drift, u);
        float size = radius * 2f * grow * sizeScale / Mathf.Max(0.01f, ringInTexture);
        transform.localScale = new Vector3(size, size, 1f);
        if (rend == null) return;
        float d = Mathf.InverseLerp(dissolveStart, 1f, u);
        Color c = Color.Lerp(color, Color.white, whiten) * intensity; c.a = 1f;
        rend.GetPropertyBlock(block);
        block.SetFloat(DissolveId, d);
        block.SetColor(TintId, c);
        rend.SetPropertyBlock(block);
    }
}
