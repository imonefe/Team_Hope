using UnityEngine;

// [2026-12-03 신규] 선으로 그리는 고리 충격파 (건틀릿 무기 스킬 '잔타'의 충격파)
//   기본 고리(AugmentFx.Ring)와 같은 움직임 — 작은 원에서 radius 까지 퍼지며(처음에 빠르게) 선이 가늘어짐 — 에 두 가지를 더함:
//   · HDR 색: 색 × intensity 를 재질에 넘겨 빛 번짐(블룸)이 생기게
//   · 디졸브: 흐려지며 사라지는 대신, 무늬를 따라 뚝뚝 끊기며 사라짐 (경계가 또렷함)
//   그림 = LineRenderer(원) + 재질 M_GauntletRingLine (셰이더 AdditiveFlow, 디졸브 무늬 T_RingLine_Dissolve — 선을 따라 한 바퀴 펼쳐짐)
//   이 스크립트는 원의 반지름 · 굵기와 재질의 색 · 디졸브 양만 시간에 따라 바꿈 (재질 자체는 안 건드리고 렌더러에만 값을 넘김)
[RequireComponent(typeof(LineRenderer))]
public class RingLineFx : MonoBehaviour
{
    [Tooltip("퍼지는 시간 = 수명(초)")]
    public float time = 0.3f;
    [Tooltip("선 굵기 (처음). 끝에는 widthEnd 배로 가늘어짐")]
    public float width = 0.12f;
    [Range(0f, 1f)] public float widthEnd = 0.4f;
    [Tooltip("처음 반지름 (다 퍼졌을 때를 1 로)")]
    [Range(0f, 1f)] public float startRadius = 0.15f;
    [Tooltip("색 밝기 배율 (HDR). 1 보다 크면 빛 번짐")]
    public float intensity = 2f;
    [Tooltip("[2026-12-03] 불투명도 (1 = 그대로, 0.6 = 60%). 선의 정점 알파로 넘김")]
    [Range(0f, 1f)] public float opacity = 1f;
    [Tooltip("수명의 이 비율부터 끊기며 사라지기 시작 (0~1)")]
    [Range(0f, 1f)] public float dissolveStart = 0.35f;
    [Range(8, 96)] public int points = 48;

    float radius = 1f; Color color = Color.white; float t;
    LineRenderer lr; MaterialPropertyBlock block; Vector3 center;
    static readonly int DissolveId = Shader.PropertyToID("_DissolveAmount");
    static readonly int TintId = Shader.PropertyToID("_TintColor");
    static readonly int EdgeId = Shader.PropertyToID("_EdgeColor");

    /// <summary>pos 에 반지름 radius 까지 퍼지는 고리를 하나 만듦 (time · width 가 0 이하면 프리팹 값 그대로)</summary>
    public static void Spawn(GameObject prefab, Vector3 pos, float radius, Color color, float time = 0f, float width = 0f)
    {
        if (prefab == null) return;
        RingLineFx fx = Instantiate(prefab, pos, Quaternion.identity).GetComponent<RingLineFx>();
        if (fx == null) return;
        fx.radius = radius; fx.color = color; fx.center = pos;
        if (time > 0f) fx.time = time;
        if (width > 0f) fx.width = width;
        fx.Apply();
    }

    void Awake()
    {
        lr = GetComponent<LineRenderer>();
        block = new MaterialPropertyBlock();
        center = transform.position;
        lr.useWorldSpace = true; lr.loop = true; lr.positionCount = points;
        lr.startColor = lr.endColor = new Color(1f, 1f, 1f, opacity);
        Apply();
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t >= time) { Destroy(gameObject); return; }
        Apply();
    }

    void Apply()
    {
        float k = Mathf.Clamp01(t / Mathf.Max(0.01f, time));
        float e = 1f - (1f - k) * (1f - k);                      // Ease Out (기본 고리와 같은 곡선)
        float r = Mathf.Lerp(radius * startRadius, radius, e);
        for (int i = 0; i < points; i++)
        {
            float a = i * Mathf.PI * 2f / points;
            lr.SetPosition(i, center + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
        }
        lr.widthMultiplier = width * Mathf.Lerp(1f, widthEnd, k);
        Color c = color * intensity; c.a = 1f;
        lr.GetPropertyBlock(block);
        block.SetColor(TintId, c);
        block.SetColor(EdgeId, c);
        block.SetFloat(DissolveId, Mathf.InverseLerp(dissolveStart, 1f, k));
        lr.SetPropertyBlock(block);
    }
}
