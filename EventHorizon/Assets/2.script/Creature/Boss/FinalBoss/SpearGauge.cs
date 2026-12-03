using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 성창 게이지 — 최종 보스전 동안 플레이어 머리 위에 떠 있는 막대.
/// 보스 패턴에 맞을 때마다 FinalBossController 가 Add() 로 채우고, 다 차면 OnFull → 보스가 성창을 내리꽂는다.
/// 임시 그림: 뒷판(back) + 채움(fill) 사각형 두 장. 채움은 왼쪽부터 늘어남.
/// </summary>
public class SpearGauge : MonoBehaviour
{
    public float max = 100f;
    [Tooltip("지금 값 (보기용)")]
    public float value;

    [Header("그림 (임시: 1×1 사각형 스프라이트)")]
    public SpriteRenderer back;
    public SpriteRenderer fill;
    public float width = 1.6f;
    public float backHeight = 0.2f;
    public float fillHeight = 0.12f;
    public Color fillColor = new Color(1f, 0.85f, 0.35f, 1f);
    public Color fullColor = new Color(1f, 1f, 1f, 1f);

    [Header("위치")]
    [Tooltip("플레이어 몸 위쪽 끝에서 얼마나 위에 띄울지")]
    public float heightAboveHead = 0.5f;
    [Tooltip("따라가는 부드러움 (작을수록 바로 붙음)")]
    public float followSmooth = 0.05f;

    /// <summary>다 찼을 때 (FinalBossController 가 연결)</summary>
    public System.Action OnFull;

    Transform target;
    Collider2D targetCol;
    float flash;
    Vector3 vel;

    public float Ratio => max > 0f ? Mathf.Clamp01(value / max) : 0f;

    public void Bind(Transform t)
    {
        if (t == target) return;
        target = t;
        targetCol = t != null ? t.GetComponent<Collider2D>() : null;
        if (t != null) transform.position = TargetPoint();
    }

    public void Add(float v)
    {
        if (value >= max) return;
        value = Mathf.Min(max, value + v);
        if (value >= max) OnFull?.Invoke();
    }

    public void ResetValue() { value = 0f; }

    public void Flash() { flash = 1f; }

    Vector3 TargetPoint()
    {
        if (target == null) return transform.position;
        float top = targetCol != null ? targetCol.bounds.max.y : target.position.y + 1f;
        return new Vector3(target.position.x, top + heightAboveHead, transform.position.z);
    }

    void LateUpdate()
    {
        if (target != null)
            transform.position = followSmooth > 0f
                ? Vector3.SmoothDamp(transform.position, TargetPoint(), ref vel, followSmooth)
                : TargetPoint();

        if (back != null)
        {
            back.transform.localPosition = Vector3.zero;
            back.transform.localScale = new Vector3(width, backHeight, 1f);
        }
        if (fill != null)
        {
            float w = width * Ratio;
            fill.transform.localPosition = new Vector3(-width * 0.5f + w * 0.5f, 0f, -0.01f);
            fill.transform.localScale = new Vector3(Mathf.Max(0.0001f, w), fillHeight, 1f);
            flash = Mathf.Max(0f, flash - Time.deltaTime * 2.5f);
            fill.color = Color.Lerp(fillColor, fullColor, flash);
        }
    }
}
