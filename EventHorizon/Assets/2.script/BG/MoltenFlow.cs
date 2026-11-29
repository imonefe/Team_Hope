using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [2026-11-27 added] A single molten stream - builds a thick tube-shaped mesh along a path of points.
/// - Wide and flat inside a groove (horizontal); narrow and round when climbing a wall or falling (vertical)
/// - From the last point it drops vertically to the floor height (set in the parent MoltenFlowGroup) and pools there
/// - The mesh is rebuilt every time it runs and is not saved in the prefab (zero file size)
/// Select this object in the Scene view and drag the bead handles to move the points.
/// Color and viscosity are controlled from the parent MoltenFlowGroup.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class MoltenFlow : MonoBehaviour
{
    [Tooltip("Path the molten gold follows (coordinates relative to this object). Flows from the first point to the last")]
    public List<Vector3> points = new List<Vector3>();

    [Tooltip("Whether to drop vertically from the last point to the floor height")]
    public bool fallToFloor = true;

    [Header("Thickness - flowing in a groove")]
    public float width = 0.68f;
    public float thickness = 0.42f;

    [Header("Thickness - climbing a wall or falling")]
    public float streamWidth = 0.5f;
    public float streamThickness = 0.4f;

    [Header("Details")]
    [Tooltip("How rounded the corners are where the path bends")]
    public float cornerRadius = 0.3f;
    [Tooltip("Length over which it starts thin when it first flows out")]
    public float startTaper = 0.8f;
    [Range(6, 24)] public int sides = 12;
    [Tooltip("Mesh density (smaller = denser)")]
    [Range(0.03f, 0.5f)] public float step = 0.1f;
    [Tooltip("Value that makes each stream's pattern look different")]
    public int seed;

    Mesh mesh;

    // Temporary lists used while building the mesh (reused so they are not recreated every time)
    static readonly List<Vector3> sPath = new List<Vector3>();
    static readonly List<bool> sFall = new List<bool>();
    static readonly List<Vector3> sVerts = new List<Vector3>();
    static readonly List<Vector3> sNormals = new List<Vector3>();
    static readonly List<Vector2> sUv0 = new List<Vector2>();
    static readonly List<Vector2> sUv1 = new List<Vector2>();
    static readonly List<int> sTris = new List<int>();

    void OnEnable()
    {
        Rebuild();
    }

    void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    /// <summary>Rebuilds the mesh with the parent group's values and applies the color</summary>
    public void Rebuild()
    {
        var group = GetComponentInParent<MoltenFlowGroup>();
        Build(group);
        if (group != null) group.ApplyTo(GetComponent<Renderer>(), seed);
    }

    void Build(MoltenFlowGroup g)
    {
        if (mesh == null)
        {
            mesh = new Mesh { name = "MoltenFlow (auto-generated)" };
            mesh.hideFlags = HideFlags.HideAndDontSave;
        }
        var mf = GetComponent<MeshFilter>();
        if (mf.sharedMesh != mesh) mf.sharedMesh = mesh;
        mesh.Clear();
        if (points == null || points.Count < 2) return;

        float visc = g != null ? g.viscosity : 0.75f;
        float scale = g != null ? g.widthScale : 1f;
        float wMul = scale * Mathf.Lerp(0.85f, 1.15f, visc);
        float hMul = scale * Mathf.Lerp(0.65f, 1.3f, visc);
        float neck = Mathf.Lerp(0.45f, 0.85f, visc);   // how much it thins while falling (the thicker, the less it thins)
        float fallVel = Mathf.Lerp(3.2f, 1.6f, visc);  // how much it speeds up while falling
        bool puddle = g != null && g.puddle;

        Vector3 up = transform.InverseTransformDirection(Vector3.up).normalized;

        // 1) Path following the surface (rounded at the bends)
        sPath.Clear(); sFall.Clear();
        var rounded = Fillet(points, cornerRadius);
        Resample(rounded, step, sPath);
        for (int i = 0; i < sPath.Count; i++) sFall.Add(false);

        // 2) Vertical drop from the last point to the floor
        bool reachedFloor = false;
        Vector3 floorPt = Vector3.zero;
        Vector3 last = points[points.Count - 1];
        if (fallToFloor && g != null)
        {
            Vector3 inGroup = g.transform.InverseTransformPoint(transform.TransformPoint(last));
            inGroup.y = g.floorHeight;
            floorPt = transform.InverseTransformPoint(g.transform.TransformPoint(inGroup));
            float drop = Vector3.Dot(last - floorPt, up);
            if (drop > 0.05f)
            {
                reachedFloor = true;
                float fallStep = Mathf.Max(step * 3f, 0.3f);
                int n = Mathf.Max(1, Mathf.CeilToInt(drop / fallStep));
                for (int k = 1; k <= n; k++)
                {
                    sPath.Add(Vector3.Lerp(last, floorPt, k / (float)n));
                    sFall.Add(true);
                }
            }
        }

        int count = sPath.Count;
        if (count < 2) return;

        sVerts.Clear(); sNormals.Clear(); sUv0.Clear(); sUv1.Clear(); sTris.Clear();
        int ringSize = sides + 1;

        // Total length (for handling the end part)
        float total = 0f;
        for (int i = 1; i < count; i++) total += Vector3.Distance(sPath[i], sPath[i - 1]);

        Vector3 prevSide = Vector3.zero;
        float arc = 0f, v = 0f, fallDist = 0f;
        Vector3 firstT = Vector3.forward, lastT = Vector3.forward;

        for (int i = 0; i < count; i++)
        {
            Vector3 p = sPath[i];
            Vector3 t = (sPath[Mathf.Min(i + 1, count - 1)] - sPath[Mathf.Max(i - 1, 0)]).normalized;
            if (i == 0) firstT = t;
            lastT = t;

            // Side direction: perpendicular to the flow direction and to up. When falling vertically, reuse the previous value
            Vector3 side = Vector3.Cross(t, up);
            if (side.magnitude < 0.25f) side = prevSide != Vector3.zero ? prevSide : Vector3.Cross(Vector3.forward, up).normalized;
            else side.Normalize();
            if (prevSide != Vector3.zero && Vector3.Dot(side, prevSide) < 0f) side = -side;
            prevSide = side;
            Vector3 nrm = Vector3.Cross(side, t).normalized; // up inside the groove, outward on a wall

            float ds = i > 0 ? Vector3.Distance(p, sPath[i - 1]) : 0f;
            arc += ds;
            if (sFall[i]) fallDist += ds;

            // The more vertical, the more stream-like (narrow and round)
            float f = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.9f, Mathf.Abs(Vector3.Dot(t, up))));
            float w = Mathf.Lerp(width, streamWidth, f) * wMul;
            float h = Mathf.Lerp(thickness, streamThickness, f) * hMul;

            if (fallDist > 0f)
            {
                float k = 1f - Mathf.Exp(-fallDist / 2.5f);
                w *= Mathf.Lerp(1f, neck, k);
                h *= Mathf.Lerp(1f, neck, k);
            }

            // Starts thin, as if seeping out
            float ts = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(arc / Mathf.Max(0.01f, startTaper)));
            w *= Mathf.Lerp(0.35f, 1f, ts);
            h *= Mathf.Lerp(0.15f, 1f, ts);

            // End: spreads slightly when it reaches the floor; ends thin if it does not pool
            float toEnd = total - arc;
            if (reachedFloor && puddle)
            {
                float splash = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0f, toEnd));
                w *= 1f + splash * 0.8f;
                h *= 1f + splash * 0.8f;
            }
            else
            {
                float tail = Mathf.Clamp01(toEnd / 0.4f);
                w *= Mathf.Lerp(0.2f, 1f, tail);
                h *= Mathf.Lerp(0.2f, 1f, tail);
            }

            // Flow coordinate: increases more slowly where it flows faster -> the shader pattern stretches and passes by quickly
            float vel = Mathf.Lerp(1f, fallVel, f) * (1f + Mathf.Sqrt(fallDist) * 0.15f);
            v += ds / vel;

            float hw = w * 0.5f, hh = h * 0.5f;
            for (int j = 0; j <= sides; j++)
            {
                // Start from -90 degrees so the seam (j=0) is at the bottom (the side buried in the wall/groove floor)
                float a = -Mathf.PI * 0.5f + Mathf.PI * 2f * j / sides;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                sVerts.Add(p + side * (ca * hw) + nrm * (sa * hh));
                sNormals.Add((side * (ca / Mathf.Max(hw, 1e-4f)) + nrm * (sa / Mathf.Max(hh, 1e-4f))).normalized);
                sUv0.Add(new Vector2(j / (float)sides, v));
                sUv1.Add(new Vector2(f, hh));
            }

            if (i > 0)
            {
                int b0 = (i - 1) * ringSize, b1 = i * ringSize;
                for (int j = 0; j < sides; j++)
                {
                    int a0 = b0 + j, a1 = b0 + j + 1, c0 = b1 + j, c1 = b1 + j + 1;
                    sTris.Add(a0); sTris.Add(c0); sTris.Add(a1);
                    sTris.Add(c0); sTris.Add(c1); sTris.Add(a1);
                }
            }
        }

        // Start cap
        AddCap(0, sPath[0], -firstT, 0f, true, ringSize);
        // End cap (omitted if it pools, since the puddle covers it)
        if (!(reachedFloor && puddle)) AddCap((count - 1) * ringSize, sPath[count - 1], lastT, v, false, ringSize);

        // Floor puddle
        if (reachedFloor && puddle)
        {
            float radius = g.puddleSize * Mathf.Lerp(0.8f, 1.4f, visc) * scale;
            AddPuddle(floorPt, up, prevSide, radius, v);
        }

        mesh.indexFormat = sVerts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(sVerts);
        mesh.SetNormals(sNormals);
        mesh.SetUVs(0, sUv0);
        mesh.SetUVs(1, sUv1);
        mesh.SetTriangles(sTris, 0);
        mesh.RecalculateBounds();
        var b = mesh.bounds;
        b.Expand(0.5f); // margin for how much the shader bulge enlarges it
        mesh.bounds = b;
    }

    void AddCap(int ringStart, Vector3 center, Vector3 normal, float v, bool isStart, int ringSize)
    {
        int c = sVerts.Count;
        sVerts.Add(center);
        sNormals.Add(normal);
        sUv0.Add(new Vector2(0.5f, v));
        sUv1.Add(new Vector2(0f, 0f));
        for (int j = 0; j < sides; j++)
        {
            int a = ringStart + j, b = ringStart + j + 1;
            if (isStart) { sTris.Add(c); sTris.Add(a); sTris.Add(b); }
            else { sTris.Add(c); sTris.Add(b); sTris.Add(a); }
        }
    }

    void AddPuddle(Vector3 center, Vector3 up, Vector3 axis, float radius, float vStart)
    {
        const int rings = 7, segs = 28;
        Vector3 e1 = Vector3.ProjectOnPlane(axis, up);
        if (e1.sqrMagnitude < 1e-6f) e1 = Vector3.ProjectOnPlane(Vector3.right, up);
        e1.Normalize();
        Vector3 e2 = Vector3.Cross(up, e1).normalized;
        float height = radius * 0.12f;
        float sd = seed * 1.7f;
        int start = sVerts.Count;

        for (int k = 0; k <= rings; k++)
        {
            float u = k / (float)rings;
            for (int j = 0; j <= segs; j++)
            {
                float a = Mathf.PI * 2f * j / segs;
                // Make the edge uneven
                float shape = 1f + 0.16f * Mathf.Sin(3f * a + sd) + 0.08f * Mathf.Sin(5f * a + sd * 2.3f);
                float r = radius * u * shape;
                float rr = u * u;
                float y = height * Mathf.Pow(Mathf.Max(0f, 1f - rr), 1.2f) + 0.02f;
                Vector3 dir = e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a);
                sVerts.Add(center + up * y + dir * r);
                // Normal matching the slope of the convex puddle
                float slope = height * 1.2f * Mathf.Pow(Mathf.Max(1e-4f, 1f - rr), 0.2f) * 2f * u / Mathf.Max(radius * shape, 1e-3f);
                sNormals.Add((up + dir * slope).normalized);
                sUv0.Add(new Vector2(j / (float)segs * 3f, vStart + r / 0.5f));
                sUv1.Add(new Vector2(0f, Mathf.Lerp(0.12f, 0.03f, u)));
            }
        }
        int row = segs + 1;
        for (int k = 0; k < rings; k++)
        {
            for (int j = 0; j < segs; j++)
            {
                int a = start + k * row + j, b = start + (k + 1) * row + j;
                int c = a + 1, d = b + 1;
                sTris.Add(a); sTris.Add(b); sTris.Add(c);
                sTris.Add(b); sTris.Add(d); sTris.Add(c);
            }
        }
    }

    // At each bend point, trim a little before and after and join with a curve to round it
    static List<Vector3> Fillet(List<Vector3> pts, float radius)
    {
        var o = new List<Vector3>(pts.Count * 9) { pts[0] };
        for (int i = 1; i < pts.Count - 1; i++)
        {
            Vector3 a = pts[i - 1], p = pts[i], b = pts[i + 1];
            Vector3 d1 = a - p, d2 = b - p;
            float l1 = d1.magnitude, l2 = d2.magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f) { o.Add(p); continue; }
            d1 /= l1; d2 /= l2;
            if (Vector3.Dot(d1, d2) < -0.999f || radius <= 0f) { o.Add(p); continue; }
            float r = Mathf.Min(radius, l1 * 0.45f, l2 * 0.45f);
            Vector3 s = p + d1 * r, e = p + d2 * r;
            for (int k = 0; k <= 8; k++)
            {
                float u = k / 8f;
                o.Add((1 - u) * (1 - u) * s + 2 * (1 - u) * u * p + u * u * e);
            }
        }
        o.Add(pts[pts.Count - 1]);
        return o;
    }

    // Resample at even intervals
    static void Resample(List<Vector3> poly, float step, List<Vector3> result)
    {
        result.Add(poly[0]);
        float carry = 0f;
        for (int i = 0; i < poly.Count - 1; i++)
        {
            Vector3 a = poly[i], b = poly[i + 1];
            float len = Vector3.Distance(a, b);
            if (len < 1e-6f) continue;
            float d = step - carry;
            while (d < len)
            {
                result.Add(Vector3.Lerp(a, b, d / len));
                d += step;
            }
            carry = len - (d - step);
        }
        Vector3 end = poly[poly.Count - 1];
        if (Vector3.Distance(result[result.Count - 1], end) > step * 0.25f) result.Add(end);
        else result[result.Count - 1] = end;
    }
}
