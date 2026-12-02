using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// [2026-11-27] 방 안의 타일맵(Tilemap)에서 "위가 비어 있는 타일 = 윗면", "아래가 비어 있는 타일 = 아랫면"을 찾아 목록으로 만든다.
/// Room2SWeather 가 빗방울 튐 · 물결 · 뚝뚝 떨어지는 물방울 · 젖은 윗면 반사를 어디에 그릴지 정할 때 쓴다.
/// 타일맵 안의 타일은 바꾸지 않는다 (읽기만 함).
/// </summary>
public static class Room2SWeatherSurfaces
{
    /// <summary>한 칸(타일 1개)짜리 면. x,y = 월드 좌표(윗면이면 타일 윗변, 아랫면이면 타일 아랫변의 가운데), w = 칸 너비,
    /// drop = 아랫면에서 아래 타일/바닥까지 비어 있는 거리, expo = 하늘에 열린 정도(1 = 완전히 열림, 위에 지붕이 있으면 작아짐)</summary>
    /// <summary>[2026-11-29] runMin / runMax = 이 윗면이 속한 "같은 높이로 이어진 윗면 덩어리"의 왼쪽 · 오른쪽 끝 x (윗면에만 채움 — 물결이 발판 끝에 삐져나오지 않게 하는 데 씀)</summary>
    public struct Seg { public float x, y, w, drop, expo, runMin, runMax; }

    /// <summary>[2026-12-01] 물웅덩이 하나. x0 ~ x1 = 가로 범위(가득 찼을 때), y = 놓인 윗면 높이, rank = 0~1 (작을수록 먼저 생기는 웅덩이), seed = 모양 난수</summary>
    public struct Puddle { public float x0, x1, y, rank, seed; }

    public class Result
    {
        public readonly List<Seg> tops = new List<Seg>();
        public readonly List<Seg> unders = new List<Seg>();
        /// <summary>[2026-12-01] 발판 · 바닥 덩어리의 끝(옆이 비어 있는 모서리). x,y = 모서리 위치, w = 방향(-1 왼쪽 끝 / +1 오른쪽 끝), drop = 아래 타일까지 떨어지는 거리 — 낙수용</summary>
        public readonly List<Seg> edges = new List<Seg>();
        /// <summary>[2026-12-01] 물웅덩이 자리 (BuildPuddles 가 채움)</summary>
        public readonly List<Puddle> puddles = new List<Puddle>();
        public float cellW = 1f, cellH = 1f, z;
        public int tileCount;
    }

    static long Key(int ix, int iy) { return (ix + 100000L) * 400009L + (iy + 100000L); }

    static int CompareX(Seg a, Seg b) { return a.x.CompareTo(b.x); }

    /// <summary>room 아래의 모든 타일맵을 훑어 윗면 · 아랫면 칸을 찾는다. shelterRows = 윗면 위로 몇 칸까지 지붕을 검사할지</summary>
    public static Result Scan(Transform room, int shelterRows)
    {
        var res = new Result();
        if (room == null) return res;
        Tilemap[] maps = room.GetComponentsInChildren<Tilemap>(false);
        if (maps == null || maps.Length == 0) return res;

        float cw = 1f, ch = 1f, ox = 0f, oy = 0f;
        bool init = false;
        var occ = new HashSet<long>();
        var cells = new List<Vector2Int>();

        foreach (Tilemap tm in maps)
        {
            if (tm == null) continue;
            TilemapRenderer tr = tm.GetComponent<TilemapRenderer>();
            if (tr != null && !tr.enabled) continue;
            if (!init)
            {
                Vector3 a = tm.GetCellCenterWorld(new Vector3Int(0, 0, 0));
                Vector3 bx = tm.GetCellCenterWorld(new Vector3Int(1, 0, 0));
                Vector3 by = tm.GetCellCenterWorld(new Vector3Int(0, 1, 0));
                cw = Mathf.Max(0.01f, Mathf.Abs(bx.x - a.x));
                ch = Mathf.Max(0.01f, Mathf.Abs(by.y - a.y));
                ox = a.x; oy = a.y; res.z = a.z;
                init = true;
            }
            BoundsInt b = tm.cellBounds;
            for (int y = b.yMin; y < b.yMax; y++)
            {
                for (int x = b.xMin; x < b.xMax; x++)
                {
                    Vector3Int p = new Vector3Int(x, y, 0);
                    if (!tm.HasTile(p)) continue;
                    Vector3 c = tm.GetCellCenterWorld(p);
                    int ix = Mathf.RoundToInt((c.x - ox) / cw);
                    int iy = Mathf.RoundToInt((c.y - oy) / ch);
                    if (occ.Add(Key(ix, iy))) cells.Add(new Vector2Int(ix, iy));
                }
            }
        }

        res.cellW = cw; res.cellH = ch; res.tileCount = cells.Count;
        int rows = Mathf.Max(1, shelterRows);
        foreach (Vector2Int c in cells)
        {
            float cx = ox + c.x * cw, cy = oy + c.y * ch;
            if (!occ.Contains(Key(c.x, c.y + 1)))
            {
                float expo = 1f;
                for (int k = 2; k <= rows + 1; k++)
                    if (occ.Contains(Key(c.x, c.y + k))) { expo = 0.3f; break; }
                res.tops.Add(new Seg { x = cx, y = cy + ch * 0.5f, w = cw, drop = 0f, expo = expo });
            }
            if (!occ.Contains(Key(c.x, c.y - 1)))
            {
                int k = 2;
                for (; k <= 8; k++)
                    if (occ.Contains(Key(c.x, c.y - k))) break;
                res.unders.Add(new Seg { x = cx, y = cy - ch * 0.5f, w = cw, drop = (k - 1) * ch, expo = 1f });
            }
        }
        res.tops.Sort(CompareX);
        res.unders.Sort(CompareX);
        // [2026-11-29] 이어진 윗면 덩어리의 양 끝을 칸마다 적어 둔다
        foreach (List<int> run in BuildRuns(res.tops))
        {
            Seg a = res.tops[run[0]], b = res.tops[run[run.Count - 1]];
            float xs = a.x - a.w * 0.5f, xe = b.x + b.w * 0.5f;
            for (int k = 0; k < run.Count; k++)
            {
                Seg sg = res.tops[run[k]];
                sg.runMin = xs; sg.runMax = xe;
                res.tops[run[k]] = sg;
            }
            // [2026-12-01] 덩어리 양 끝 모서리 (낙수가 흘러내리는 자리)
            if (run.Count >= 2)
            {
                AddEdge(res, occ, a, -1, xs, ox, oy, cw, ch);
                AddEdge(res, occ, b, 1, xe, ox, oy, cw, ch);
            }
        }
        res.edges.Sort(CompareX);
        return res;
    }

    // [2026-12-01] 윗면 덩어리의 끝 칸(end) 바깥쪽이 비어 있으면 모서리로 등록하고, 그 아래로 타일이 나올 때까지의 거리를 잰다
    static void AddEdge(Result res, HashSet<long> occ, Seg end, int dir, float edgeX, float ox, float oy, float cw, float ch)
    {
        int ix = Mathf.RoundToInt((end.x - ox) / cw) + dir;
        int iy = Mathf.RoundToInt((end.y - ch * 0.5f - oy) / ch);
        if (occ.Contains(Key(ix, iy)) || occ.Contains(Key(ix, iy + 1))) return;   // 옆이 벽이면 흘러내릴 곳이 없음
        int k = 1;
        for (; k <= 14; k++)
            if (occ.Contains(Key(ix, iy - k))) break;
        res.edges.Add(new Seg { x = edgeX, y = end.y, w = dir, drop = k * ch, expo = end.expo });
    }

    // ───────────────────────────────────────────── [2026-12-01] 물웅덩이
    /// <summary>웅덩이가 얼마나 찼는지 (0 = 없음, 1 = 가득). level = 방 전체 웅덩이 수위(0~1), rank = 웅덩이마다의 순서.
    /// 수위가 낮으면 rank 가 작은 웅덩이 몇 개만 생기고, 높아질수록 더 많이 · 더 크게 찬다. (셰이더 Mode 7 과 같은 식)</summary>
    public static float PuddleFill(float level, float rank)
    {
        return Mathf.Clamp01((level * 1.3f - rank * 0.85f) / 0.45f);
    }

    /// <summary>월드 좌표 (x, y = 윗면 높이) 가 물이 찬 웅덩이 안이면 그 웅덩이가 찬 정도(0~1), 아니면 0</summary>
    public static float PuddleAt(Result res, float x, float y, float level)
    {
        if (res == null || level <= 0.001f) return 0f;
        List<Puddle> ps = res.puddles;
        for (int i = 0; i < ps.Count; i++)
        {
            Puddle p = ps[i];
            if (x < p.x0 || x > p.x1 || Mathf.Abs(y - p.y) > 0.3f) continue;
            float f = PuddleFill(level, p.rank);
            if (f <= 0.05f) continue;
            float half = (p.x1 - p.x0) * 0.5f * Mathf.Lerp(0.3f, 1f, f) * 0.92f;
            if (Mathf.Abs(x - (p.x0 + p.x1) * 0.5f) <= half) return f;
        }
        return 0f;
    }

    /// <summary>윗면 덩어리마다 웅덩이 자리를 뽑아 res.puddles 에 채운다. 같은 seed 면 항상 같은 자리.
    /// 발판 끝 칸과 지붕 밑(expo 가 낮은 칸)은 피하고, 3칸보다 짧은 발판에는 만들지 않는다.</summary>
    public static void BuildPuddles(Result res, int seed, float sizeMul)
    {
        if (res == null) return;
        res.puddles.Clear();
        if (res.tops.Count == 0) return;
        float sm = Mathf.Clamp(sizeMul, 0.3f, 3f);
        foreach (List<int> run in BuildRuns(res.tops))
        {
            int m = run.Count;
            if (m < 3) continue;
            Seg first = res.tops[run[0]];
            float w0 = Mathf.Max(0.01f, first.w);
            float xs = first.x - first.w * 0.5f;
            var rng = new System.Random(seed * 7919 + Mathf.RoundToInt(xs * 10f) * 31 + Mathf.RoundToInt(first.y * 10f) * 131);
            int i = 1 + rng.Next(0, 3);                                   // 발판 끝 칸은 비움
            while (i < m - 1)
            {
                int len = Mathf.Max(1, Mathf.RoundToInt((1 + rng.Next(0, 4)) * sm));   // 웅덩이 길이 (칸)
                int end = Mathf.Min(i + len, m - 1);
                bool open = true;
                for (int k = i; k < end; k++)
                    if (res.tops[run[k]].expo < 0.99f) { open = false; break; }
                float inA = (float)rng.NextDouble(), inB = (float)rng.NextDouble();
                float rank = (float)rng.NextDouble(), shape = (float)rng.NextDouble();
                if (open)
                {
                    float a = xs + i * w0 + inA * 0.35f * w0;
                    float b = xs + end * w0 - inB * 0.35f * w0;
                    if (b - a >= 0.6f * w0)
                        res.puddles.Add(new Puddle { x0 = a, x1 = b, y = first.y, rank = rank, seed = shape });
                }
                i = end + 1 + rng.Next(0, 5);                             // 다음 웅덩이까지 빈 칸
            }
        }
    }

    /// <summary>웅덩이마다 납작한 사각형 하나 (모양 · 반사 · 잔물결은 셰이더 Mode 7 이 그림).
    /// 정점 색: R = 모양 난수, G = rank, A = 1.  drop = 윗면에서 아래로 내리는 거리 (물결 내림과 같은 값)</summary>
    public static Mesh BuildPuddleMesh(List<Puddle> ps, float z, float offsetY, float drop)
    {
        if (ps == null || ps.Count == 0) return null;
        var verts = new List<Vector3>();
        var cols = new List<Color32>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i < ps.Count; i++)
        {
            Puddle p = ps[i];
            float hh = Mathf.Clamp((p.x1 - p.x0) * 0.05f, 0.05f, 0.11f);          // 옆에서 본 윗면이라 아주 납작함
            float yc = p.y + offsetY - Mathf.Max(drop, hh + 0.01f);
            var c = new Color32((byte)Mathf.RoundToInt(p.seed * 255f), (byte)Mathf.RoundToInt(p.rank * 255f), 255, 255);
            int b = verts.Count;
            verts.Add(new Vector3(p.x0, yc - hh, z)); uvs.Add(new Vector2(0f, 0f)); cols.Add(c);
            verts.Add(new Vector3(p.x1, yc - hh, z)); uvs.Add(new Vector2(1f, 0f)); cols.Add(c);
            verts.Add(new Vector3(p.x0, yc + hh, z)); uvs.Add(new Vector2(0f, 1f)); cols.Add(c);
            verts.Add(new Vector3(p.x1, yc + hh, z)); uvs.Add(new Vector2(1f, 1f)); cols.Add(c);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b + 2); tris.Add(b + 3); tris.Add(b + 1);
        }
        var mesh = new Mesh { name = "Room2S_Puddles", hideFlags = HideFlags.DontSave };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>[2026-12-01] 젖은 얼룩용 띠: 이어진 윗면 덩어리마다 윗변에서 depth 만큼 아래로 내려오는 띠.
    /// 얼룩 모양 · 흘러내린 자국 · 점점 젖어 드는 것은 셰이더 Mode 6 이 그림.
    /// 정점 알파 = 비를 맞는 정도(지붕 밑은 낮음) × 덩어리 끝에서 옅어짐, UV.y = 0 띠 아래 끝 → 1 윗변</summary>
    public static Mesh BuildSoakMesh(List<Seg> tops, float z, float offsetY, float depth)
    {
        if (tops.Count == 0) return null;
        const int S = 4;
        const int R = 3;
        var verts = new List<Vector3>();
        var cols = new List<Color32>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        foreach (List<int> run in BuildRuns(tops))
        {
            int m = run.Count;
            Seg first = tops[run[0]], last = tops[run[m - 1]];
            float w0 = Mathf.Max(0.01f, first.w);
            float xs = first.x - first.w * 0.5f, xe = last.x + last.w * 0.5f;
            float yt = first.y + offsetY;
            float fadeLen = Mathf.Min(0.5f * w0, (xe - xs) * 0.5f);

            var es = new float[m];
            for (int k = 0; k < m; k++)
            {
                float sum = 0f, wsum = 0f;
                for (int d = -R; d <= R; d++)
                {
                    int j = Mathf.Clamp(k + d, 0, m - 1);
                    float wt = R + 1 - Mathf.Abs(d);
                    sum += tops[run[j]].expo * wt; wsum += wt;
                }
                es[k] = sum / wsum;
            }

            int nc = m * S + 1;
            int baseIdx = verts.Count;
            for (int c = 0; c < nc; c++)
            {
                float t = c / (float)S;
                float x = xs + t * w0;
                float u = t - 0.5f;
                int k0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, m - 1);
                int k1 = Mathf.Clamp(k0 + 1, 0, m - 1);
                float ex = Mathf.Lerp(es[k0], es[k1], Mathf.Clamp01(u - k0));
                float dEnd = Mathf.Min(x - xs, xe - x);
                float endF = fadeLen > 0.001f ? Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, dEnd / fadeLen)) : 1f;
                var col = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.RoundToInt(255f * ex * endF), 0, 255));
                verts.Add(new Vector3(x, yt - depth, z)); uvs.Add(new Vector2(0.5f, 0f)); cols.Add(col);
                verts.Add(new Vector3(x, yt, z));         uvs.Add(new Vector2(0.5f, 1f)); cols.Add(col);
            }
            for (int c = 0; c < nc - 1; c++)
            {
                int v00 = baseIdx + c * 2, v10 = baseIdx + (c + 1) * 2;
                tris.Add(v00); tris.Add(v00 + 1); tris.Add(v10);
                tris.Add(v10); tris.Add(v00 + 1); tris.Add(v10 + 1);
            }
        }
        if (verts.Count == 0) return null;
        var mesh = new Mesh { name = "Room2S_Soak", hideFlags = HideFlags.DontSave };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>[2026-11-29] x 로 정렬된 윗면 목록에서 "같은 높이이고 서로 붙어 있는" 칸들을 한 덩어리(run)로 묶어 인덱스 목록으로 돌려준다</summary>
    public static List<List<int>> BuildRuns(List<Seg> list)
    {
        var byY = new Dictionary<int, List<int>>();
        for (int i = 0; i < list.Count; i++)
        {
            int key = Mathf.RoundToInt(list[i].y * 20f);
            List<int> l;
            if (!byY.TryGetValue(key, out l)) { l = new List<int>(); byY[key] = l; }
            l.Add(i);   // list 가 x 로 정렬돼 있으므로 각 높이별로도 x 순서가 유지됨
        }
        var runs = new List<List<int>>();
        foreach (KeyValuePair<int, List<int>> kv in byY)
        {
            List<int> idx = kv.Value, cur = null;
            for (int k = 0; k < idx.Count; k++)
            {
                Seg sg = list[idx[k]];
                if (cur != null)
                {
                    Seg pv = list[cur[cur.Count - 1]];
                    if (sg.x - pv.x > pv.w * 1.02f + 0.001f) cur = null;   // 사이가 비면 다른 덩어리
                }
                if (cur == null) { cur = new List<int>(); runs.Add(cur); }
                cur.Add(idx[k]);
            }
        }
        return runs;
    }

    /// <summary>x 로 정렬된 목록에서 xMin ~ xMax 사이의 구간 [lo, hi) 를 찾는다</summary>
    public static void Range(List<Seg> list, float xMin, float xMax, out int lo, out int hi)
    {
        int a = 0, b = list.Count;
        while (a < b)
        {
            int m = (a + b) >> 1;
            if (list[m].x < xMin) a = m + 1; else b = m;
        }
        lo = a;
        a = lo; b = list.Count;
        while (a < b)
        {
            int m = (a + b) >> 1;
            if (list[m].x <= xMax) a = m + 1; else b = m;
        }
        hi = a;
    }

    static float Patch(float x) { return 0.45f + 0.55f * Mathf.PerlinNoise(x * 0.45f + 11.3f, 3.7f); }

    /// <summary>[2026-11-29 개편] 이어진 윗면 덩어리(run)마다 얇은 "물빛 띠" 하나를 만든다.
    ///  · 칸 하나를 가로로 4등분해 알파를 부드럽게 바꿈 (칸 단위로 네모나게 끊기지 않음)
    ///  · 발판 · 바닥의 양 끝에서는 알파가 서서히 0 이 되고 띠 두께도 같이 얇아짐 (끝이 렌즈 모양으로 사라짐)
    ///  · 지붕이 있어 반사가 약한 칸(expo)과 열린 칸의 경계도 이웃 칸과 섞어 부드럽게 이음
    ///  가로로는 얼룩져서 젖은 자리가 군데군데 더 반짝임. 좌표는 월드 좌표 그대로이므로 이 메시를 그리는 오브젝트는 월드 원점에 놓아야 한다.</summary>
    public static Mesh BuildSheenMesh(List<Seg> tops, float z, float offsetY, float height, float lift)
    {
        if (tops.Count == 0) return null;
        const int S = 4;          // 한 칸을 가로로 나누는 수
        const int R = 3;          // 노출도를 이웃과 섞는 범위 (칸)
        var verts = new List<Vector3>();
        var cols = new List<Color32>();
        var tris = new List<int>();

        foreach (List<int> run in BuildRuns(tops))
        {
            int m = run.Count;
            Seg first = tops[run[0]], last = tops[run[m - 1]];
            float w0 = Mathf.Max(0.01f, first.w);
            float xs = first.x - first.w * 0.5f, xe = last.x + last.w * 0.5f;
            float yt = first.y + offsetY;
            float fadeLen = Mathf.Min(1.8f * w0, (xe - xs) * 0.5f);       // 끝에서 사라지는 길이 (월드 단위)

            var es = new float[m];                                          // 이웃과 섞은 노출도
            for (int k = 0; k < m; k++)
            {
                float sum = 0f, wsum = 0f;
                for (int d = -R; d <= R; d++)
                {
                    int j = Mathf.Clamp(k + d, 0, m - 1);
                    float wt = R + 1 - Mathf.Abs(d);
                    sum += tops[run[j]].expo * wt; wsum += wt;
                }
                es[k] = sum / wsum;
            }

            int nc = m * S + 1;
            int baseIdx = verts.Count;
            for (int c = 0; c < nc; c++)
            {
                float t = c / (float)S;                                     // 칸 단위 위치 (0 ~ m)
                float x = xs + t * w0;
                float u = t - 0.5f;
                int k0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, m - 1);
                int k1 = Mathf.Clamp(k0 + 1, 0, m - 1);
                float ex = Mathf.Lerp(es[k0], es[k1], Mathf.Clamp01(u - k0));
                float dEnd = Mathf.Min(x - xs, xe - x);
                float endF = fadeLen > 0.001f ? Mathf.SmoothStep(0f, 1f, dEnd / fadeLen) : 1f;
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * Patch(x) * ex * endF), 0, 255);
                float hh = height * Mathf.Lerp(0.35f, 1f, endF);            // 끝으로 갈수록 띠가 얇아짐
                verts.Add(new Vector3(x, yt - hh, z));          cols.Add(new Color32(255, 255, 255, 0));
                verts.Add(new Vector3(x, yt - hh * 0.1f, z));   cols.Add(new Color32(255, 255, 255, a));
                verts.Add(new Vector3(x, yt + lift, z));        cols.Add(new Color32(255, 255, 255, 0));
            }
            for (int c = 0; c < nc - 1; c++)
            {
                int v00 = baseIdx + c * 3, v10 = baseIdx + (c + 1) * 3;
                tris.Add(v00); tris.Add(v00 + 1); tris.Add(v10);
                tris.Add(v10); tris.Add(v00 + 1); tris.Add(v10 + 1);
                tris.Add(v00 + 1); tris.Add(v00 + 2); tris.Add(v10 + 1);
                tris.Add(v10 + 1); tris.Add(v00 + 2); tris.Add(v10 + 2);
            }
        }
        if (verts.Count == 0) return null;
        var uvs = new Vector2[verts.Count];
        for (int i = 0; i < uvs.Length; i++) uvs[i] = new Vector2(0.5f, 0.5f);
        var mesh = new Mesh { name = "Room2S_Sheen", hideFlags = HideFlags.DontSave };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        mesh.uv = uvs;
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
