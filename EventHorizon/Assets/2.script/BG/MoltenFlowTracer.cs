using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-12-03 추가] 쇳물이 실제 메쉬 표면을 따라 중력으로 흐르는 길을 계산한다.
/// - 위에서 떨어짐 → 표면에 닿음 → 비탈은 아래로, 평평한 곳은 흘러온 방향(관성)으로 조금씩 구불구불
/// - 볼록한 모서리에서는 아래 벽을 감싸고 타고 내려가고, 아래가 파여 있으면 공중으로 떨어짐
/// - 벽을 타고 내려가다 아래 턱에 닿으면 벽 반대쪽으로 퍼져 나감
/// - 사방이 막힌 틈으로 빠지면 거기서 끝 (안 보이는 곳)
/// 메쉬 데이터를 직접 읽으므로 에디터에서 계산해서 MoltenFlow 에 저장해 두고 쓴다.
/// </summary>
public class MoltenFlowTracer
{
    public struct Settings
    {
        public float step;        // 한 걸음 길이
        public float maxLength;   // 최대 길이
        public float wiggle;      // 평평한 곳에서 구불거리는 정도
        public float floorY;      // 바닥 높이 (월드)
        public int seed;
    }

    readonly List<Vector3> v0 = new List<Vector3>();
    readonly List<Vector3> e1 = new List<Vector3>();
    readonly List<Vector3> e2 = new List<Vector3>();
    readonly List<Vector3> ng = new List<Vector3>();

    static readonly Vector3 Down = Vector3.down;

    public int TriangleCount => v0.Count;

    public MoltenFlowTracer(IEnumerable<MeshFilter> filters)
    {
        foreach (var mf in filters)
        {
            if (mf == null || mf.sharedMesh == null) continue;
            var mesh = mf.sharedMesh;
            var verts = mesh.vertices;
            var tris = mesh.triangles;
            var m = mf.transform.localToWorldMatrix;
            var w = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) w[i] = m.MultiplyPoint3x4(verts[i]);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 a = w[tris[i]], b = w[tris[i + 1]], c = w[tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) continue;
                v0.Add(a); e1.Add(b - a); e2.Add(c - a); ng.Add(n.normalized);
            }
        }
    }

    /// <summary>가장 가까운 면. 노멀은 광선이 들어오는 쪽을 향하게 돌려서 준다 (양면)</summary>
    public bool Raycast(Vector3 o, Vector3 d, float maxDist, out Vector3 hitPos, out Vector3 hitN, out float hitT)
    {
        hitPos = Vector3.zero; hitN = Vector3.up; hitT = float.MaxValue;
        int best = -1;
        for (int i = 0; i < v0.Count; i++)
        {
            Vector3 p = Vector3.Cross(d, e2[i]);
            float det = Vector3.Dot(e1[i], p);
            if (det > -1e-9f && det < 1e-9f) continue;
            float inv = 1f / det;
            Vector3 t0 = o - v0[i];
            float u = Vector3.Dot(t0, p) * inv;
            if (u < -1e-6f || u > 1f + 1e-6f) continue;
            Vector3 q = Vector3.Cross(t0, e1[i]);
            float v = Vector3.Dot(d, q) * inv;
            if (v < -1e-6f || u + v > 1f + 1e-6f) continue;
            float t = Vector3.Dot(e2[i], q) * inv;
            if (t <= 1e-5f || t > maxDist || t >= hitT) continue;
            hitT = t; best = i;
        }
        if (best < 0) return false;
        hitPos = o + d * hitT;
        hitN = ng[best];
        if (Vector3.Dot(hitN, d) > 0f) hitN = -hitN;
        return true;
    }

    static Vector3 Horiz(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.zero;
    }

    bool Enclosed(Vector3 p)
    {
        int c = 0;
        if (Raycast(p, Vector3.right, 3f, out _, out _, out _)) c++;
        if (Raycast(p, Vector3.left, 3f, out _, out _, out _)) c++;
        if (Raycast(p, Vector3.forward, 3f, out _, out _, out _)) c++;
        if (Raycast(p, Vector3.back, 3f, out _, out _, out _)) c++;
        return c >= 4;
    }

    /// <summary>
    /// start 에서 떨어뜨려 흐르는 길을 계산. 점은 월드 좌표, 노멀이 (0,0,0) 이면 공중 낙하 구간.
    /// 반환값: true = 마지막 점에서 바닥까지 공중으로 떨어짐 (MoltenFlow.fallToFloor 로 이어 붙이면 됨)
    /// </summary>
    public bool Trace(Vector3 start, Vector3 dirH, Settings s, List<Vector3> pts, List<Vector3> nrm)
    {
        var rng = new System.Random(s.seed);
        float Gauss()
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }

        pts.Clear(); nrm.Clear();
        pts.Add(start); nrm.Add(Vector3.zero);
        Vector3 pos = start, n = Vector3.up;
        bool falling = true;
        float length = 0f, step = Mathf.Max(0.05f, s.step);
        dirH = Horiz(dirH);
        if (dirH == Vector3.zero) dirH = Vector3.back;

        for (int it = 0; it < 6000; it++)
        {
            if (length > s.maxLength || pos.y <= s.floorY + 0.01f) return false;

            if (falling)
            {
                if (pts.Count > 2 && Enclosed(pos + Down * 0.6f)) return false; // 틈으로 빠짐
                if (!Raycast(pos, Down, pos.y - s.floorY, out Vector3 hp, out Vector3 hn, out float dist))
                    return true; // 바닥까지 그대로 떨어짐
                length += dist;
                if (hn.y < 0.3f)
                {
                    // 벽 옆면을 스침 → 조금 밖으로 밀고 계속 낙하
                    pos = hp + hn * 0.05f + Down * 0.01f;
                    pts.Add(pos); nrm.Add(Vector3.zero);
                    continue;
                }
                pos = hp; n = hn; falling = false;
                pts.Add(pos); nrm.Add(n);
                continue;
            }

            // 흐를 방향: 비탈이면 아래쪽, 평평하면 흘러온 방향 + 구불구불
            Vector3 g = Down - n * Vector3.Dot(Down, n);
            Vector3 d;
            if (g.magnitude > 0.3f && n.y < 0.95f)
            {
                d = g.normalized;
                Vector3 hd = Horiz(d);
                if (hd != Vector3.zero && n.y > 0.2f) { dirH = Horiz(hd * 0.5f + dirH * 0.5f); if (dirH == Vector3.zero) dirH = hd; }
            }
            else
            {
                float ang = Gauss() * s.wiggle * step;
                dirH = Quaternion.AngleAxis(ang * Mathf.Rad2Deg, Vector3.up) * dirH;
                d = dirH - n * Vector3.Dot(dirH, n);
                if (d.sqrMagnitude < 1e-8f) d = Vector3.ProjectOnPlane(Vector3.forward, n);
                d.Normalize();
            }

            // 앞이 막혔나 (오목한 모서리)
            if (Raycast(pos + n * 0.05f, d, step, out Vector3 ap, out Vector3 an, out float ad))
            {
                if (an.y > 0.3f && Vector3.Dot(an, n) < 0.95f)
                {
                    // 위를 향한 새 면으로 갈아탐 (벽을 타고 내려오다 턱에 닿음 등)
                    pos = ap; n = an; pts.Add(pos); nrm.Add(n); length += ad;
                    continue;
                }
                if (an.y <= 0.3f && n.y > 0.3f)
                {
                    // 평평한 데서 벽에 막힘 → 벽을 따라 미끄러짐
                    Vector3 slide = Horiz(dirH - an * Vector3.Dot(dirH, an));
                    if (slide == Vector3.zero) slide = Horiz(Vector3.Cross(an, Vector3.up));
                    dirH = slide;
                    length += step * 0.5f;
                    continue;
                }
            }

            Vector3 next = pos + d * step;

            // 같은 면(또는 완만하게 이어지는 면) 위에 다시 붙이기
            if (Raycast(next + n * 0.3f, -n, 0.6f, out Vector3 sp, out Vector3 sn, out _) && Vector3.Dot(sn, n) > 0.5f && sn.y > -0.3f)
            {
                pos = sp; n = sn; pts.Add(pos); nrm.Add(n); length += step;
                continue;
            }

            // 볼록한 모서리: 아래 벽을 감싸고 내려가기
            Vector3 qp = next - n * 0.25f;
            if (Raycast(qp + d * 0.6f, -d, 1.2f, out Vector3 wp, out Vector3 wn, out _) && wn.y > -0.3f && Vector3.Dot(wn, d) > 0.4f)
            {
                pts.Add(next); nrm.Add(n);
                pos = wp; n = wn; pts.Add(pos); nrm.Add(n); length += step;
                if (n.y < 0.3f)
                {
                    Vector3 hn2 = Horiz(n);
                    if (hn2 != Vector3.zero) dirH = hn2; // 벽 아래 턱에 닿으면 벽 반대쪽으로 퍼짐
                }
                continue;
            }

            // 떨어짐
            pos = next + d * 0.05f;
            if (n.y < 0.3f)
            {
                Vector3 hn3 = Horiz(n);
                pos += hn3 * 0.12f;
            }
            pts.Add(pos); nrm.Add(Vector3.zero);
            falling = true;
        }
        return false;
    }
}
