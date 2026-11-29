using UnityEngine;

/// <summary>
/// [2026-11-27 added] For background props: gently bobs up and down in place. (e.g. the gold ring in GradRoom_01)
/// - Height: distance to move up/down from the start position (world units)
/// - Cycle Seconds: time (seconds) for one full up-and-down cycle. Larger = slower
/// Changing values during play is applied smoothly without popping.
/// </summary>
[DisallowMultipleComponent]
public class FloatBob : MonoBehaviour
{
    [Header("Vertical Motion")]
    [Tooltip("Distance to move up/down from the start position (world units). 0.3 means 0.3 up and 0.3 down")]
    [Min(0f)] public float height = 0.3f;

    [Tooltip("Time (seconds) for one full up-and-down cycle. Larger = slower")]
    [Min(0.1f)] public float cycleSeconds = 4f;

    [Tooltip("When on, the start timing is randomized so multiple copies do not move in sync")]
    public bool randomStart = false;

    Vector3 startLocalPos;
    float phase; // 0~1 = one full cycle

    void Awake()
    {
        startLocalPos = transform.localPosition;
    }

    void OnEnable()
    {
        phase = randomStart ? Random.value : 0f;
    }

    void OnDisable()
    {
        // Restore the original position when disabled
        transform.localPosition = startLocalPos;
    }

    void Update()
    {
        // Accumulate progress instead of time, so changing the speed during play does not make the position pop
        phase = Mathf.Repeat(phase + Time.deltaTime / cycleSeconds, 1f);
        float offset = Mathf.Sin(phase * Mathf.PI * 2f) * height;

        // Convert to parent space so it always moves along world 'up', even if the parent is rotated/scaled
        Vector3 up = transform.parent != null
            ? transform.parent.InverseTransformVector(Vector3.up)
            : Vector3.up;

        transform.localPosition = startLocalPos + up * offset;
    }
}
