using UnityEngine;

/// <summary>
/// [2026-11-28] 1스테이지 분위기용 빛 연출 — 촛불 일렁임 · 맥동 · 비상등 점멸 · 고장난 형광등 · 불길 · 흔들리는 조명.
/// Light 가 붙은 오브젝트에 붙인다. 시작할 때의 빛 세기를 기준으로 곱해서 바꾸므로, 인스펙터에서 정한 세기는 그대로 기준이 된다.
/// glows 에 후광 쿼드(Room1SMoodSurface 재질)를 넣으면 빛과 같이 밝기(_Boost)가 변한다.
/// 재생 중에만 움직인다. 빛의 값을 파일에 다시 쓰지 않는다.
/// </summary>
[DisallowMultipleComponent]
public class Room1SLightFx : MonoBehaviour
{
    public enum Kind
    {
        [Tooltip("촛불: 느리고 불규칙한 일렁임")] Candle,
        [Tooltip("맥동: 천천히 밝아졌다 어두워짐")] Pulse,
        [Tooltip("비상등: 경광등처럼 둥글게 켜졌다 꺼짐")] Blink,
        [Tooltip("고장난 형광등: 깜빡이다 가끔 완전히 꺼짐")] Flicker,
        [Tooltip("불길: 빠르고 거친 흔들림")] Fire,
        [Tooltip("흔들림만: 밝기는 그대로, 각도만 흔들림")] SwingOnly
    }

    [Header("종류")]
    public Kind kind = Kind.Candle;
    [Tooltip("빠르기 배율")]
    [Min(0f)] public float speed = 1f;
    [Tooltip("변하는 폭 (0 = 변화 없음, 1 = 크게)")]
    [Range(0f, 1f)] public float amount = 0.3f;
    [Tooltip("-1 이면 위치로 자동 (같은 방의 여러 개가 같은 박자로 안 깜빡이게)")]
    public float phase = -1f;

    [Header("같이 변하는 후광")]
    [Tooltip("후광 쿼드(MeshRenderer) · 입자 렌더러. 빛 밝기에 맞춰 _Boost 값이 바뀜")]
    public Renderer[] glows;

    [Header("흔들림 (각도)")]
    [Tooltip("이 오브젝트가 Z축으로 좌우 흔들리는 각도 (천장에 매달린 조명용)")]
    public float swingDegrees = 0f;
    public float swingSpeed = 0.6f;

    Light lt;
    float baseIntensity;
    Quaternion baseRot;
    MaterialPropertyBlock mpb;
    static readonly int BoostId = Shader.PropertyToID("_Boost");

    void OnEnable()
    {
        lt = GetComponent<Light>();
        if (lt != null) baseIntensity = lt.intensity;
        baseRot = transform.localRotation;
        if (phase < 0f) phase = Mathf.Abs(transform.position.x * 0.37f + transform.position.y * 0.91f) % 50f;
        if (mpb == null) mpb = new MaterialPropertyBlock();
    }

    void OnDisable()
    {
        if (lt != null) lt.intensity = baseIntensity;
        transform.localRotation = baseRot;
        ApplyGlow(1f);
    }

    void Update()
    {
        float t = Time.time * speed;
        float v = 1f;
        switch (kind)
        {
            case Kind.Candle:
                {
                    float n = Mathf.PerlinNoise(t * 1.7f, phase) * 0.65f + Mathf.PerlinNoise(t * 5.3f, phase + 9f) * 0.35f;
                    v = 1f - amount * 0.9f + (n - 0.5f) * amount * 1.6f;
                    break;
                }
            case Kind.Pulse:
                v = 1f - amount + amount * (0.5f + 0.5f * Mathf.Sin(t * 1.6f + phase));
                break;
            case Kind.Blink:
                {
                    float s = 0.5f + 0.5f * Mathf.Sin(t * 5.2f + phase);
                    v = 1f - amount + amount * s * s * s;
                    break;
                }
            case Kind.Flicker:
                {
                    float n = Mathf.PerlinNoise(t * 7f, phase);
                    float off = Mathf.PerlinNoise(t * 0.55f, phase + 31f);
                    v = n > 0.38f ? 1f : 1f - amount;
                    if (off > 0.72f) v = 1f - amount;
                    if (off > 0.86f) v = 0.02f;
                    break;
                }
            case Kind.Fire:
                {
                    float n = Mathf.PerlinNoise(t * 3.1f, phase) * 0.5f + Mathf.PerlinNoise(t * 9.7f, phase + 4f) * 0.5f;
                    v = 1f - amount * 0.7f + (n - 0.5f) * amount * 1.8f;
                    break;
                }
        }
        v = Mathf.Max(0f, v);
        if (kind != Kind.SwingOnly)
        {
            if (lt != null) lt.intensity = baseIntensity * v;
            ApplyGlow(v);
        }
        if (swingDegrees != 0f)
            transform.localRotation = baseRot * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * swingSpeed + phase) * swingDegrees);
    }

    void ApplyGlow(float v)
    {
        if (glows == null || mpb == null) return;
        for (int i = 0; i < glows.Length; i++)
        {
            Renderer r = glows[i];
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetFloat(BoostId, v);
            r.SetPropertyBlock(mpb);
        }
    }
}
