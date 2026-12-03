using UnityEngine;

/// <summary>[2026-11-26] 표식 v2 (2026-12-03 FxTint.cs 에서 따로 떼어냄 — 프리팹 FX2_Mark 가 이 스크립트를 가리킴): 크게 나타나 조여 들고(0.22초) 맥박 · 안쪽 별빛 회전</summary>
public class FxMarkMotion : MonoBehaviour
{
    public Transform spin;
    public float appearFrom = 1.9f, appearTime = 0.22f, pulse = 0.08f, pulseSpeed = 10f, spinSpeed = 90f;
    Vector3 s0; float t;
    void Start() { s0 = transform.localScale; }
    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / appearTime); k = 1f - (1f - k) * (1f - k) * (1f - k);
        float s = Mathf.Lerp(appearFrom, 1f, k) * (1f + pulse * Mathf.Sin(t * pulseSpeed));
        transform.localScale = s0 * s;
        if (spin != null) spin.localRotation = Quaternion.Euler(0f, 0f, t * spinSpeed);
    }
}
