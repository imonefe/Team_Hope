using UnityEngine;

/// <summary>
/// [2026-11-27 added] For background props: keeps spinning slowly in place. (e.g. the gold ring in GradRoom_01)
/// - Seconds Per Turn: time (seconds) for one full 360-degree turn. Larger = slower
/// - Axis: which axis to spin around. Default is world up (Y) = spins like a top
/// Can be attached together with FloatBob without interfering.
/// </summary>
[DisallowMultipleComponent]
public class SlowSpin : MonoBehaviour
{
    public enum SpinAxis
    {
        WorldUp,  // Rotate around world up (Y), like a spinning top
        LocalX,   // Around the object's own X axis
        LocalY,   // Around the object's own Y axis
        LocalZ,   // Around the object's own Z axis (may roll like a wheel)
    }

    [Header("Rotation")]
    [Tooltip("Time (seconds) for one full 360-degree turn. Larger = slower")]
    [Min(0.1f)] public float secondsPerTurn = 20f;

    [Tooltip("Which axis to spin around. If it looks wrong, try Local X/Y/Z")]
    public SpinAxis axis = SpinAxis.WorldUp;

    [Tooltip("When on, rotates in the opposite direction")]
    public bool reverse = false;

    void Update()
    {
        float angle = 360f / secondsPerTurn * PauseClock.Dt;   // [2026-12-03] 제로포인트 동안 멈춤
        if (reverse) angle = -angle;

        switch (axis)
        {
            case SpinAxis.WorldUp: transform.Rotate(Vector3.up, angle, Space.World); break;
            case SpinAxis.LocalX:  transform.Rotate(Vector3.right, angle, Space.Self); break;
            case SpinAxis.LocalY:  transform.Rotate(Vector3.up, angle, Space.Self); break;
            case SpinAxis.LocalZ:  transform.Rotate(Vector3.forward, angle, Space.Self); break;
        }
    }
}
