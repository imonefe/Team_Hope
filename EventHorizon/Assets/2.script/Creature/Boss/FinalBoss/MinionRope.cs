using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 하수인 코어 ↔ 하수인을 잇는 늘어지는 줄 (버렛 로프 — 물리 관절 없이 스크립트로 계산).
///  - 줄을 points 개의 점으로 나누고, 매 프레임 '관성 + 중력'으로 움직인 뒤 점 사이 길이를 맞춰 줄 모양을 만든다
///  - 줄 전체 길이 = 두 끝 거리 × slack (기본 1.3) → 늘 조금 남아서 처지고, 남는 부분은 바닥에 깔림
///  - 바닥(ground 레이어)에 닿은 점은 바닥 위로 올리고 마찰을 줘서 끌리듯 따라옴. 성창(HolySpear)은 바닥으로 보지 않음(통과)
///  - 퍼즈(시간 정지) 중엔 계산을 멈추고 두 끝만 붙여 둠. 끝이 한 번에 teleportReset 이상 움직이면(순간이동) 줄을 곧게 다시 폄
///  - [2026-12-02] 하수인 몸(콜라이더 범위 + fadeMargin)과 겹치는 지점부터 줄 끝까지 서서히 투명 (셰이더 _FadeStart · _FadeEnd)
/// 그림은 같은 오브젝트(또는 지정한) LineRenderer 에 점들을 넘겨 그린다. FinalBossMinionCore 가 매 프레임 Tick(시작, 끝)을 부른다.
/// </summary>
public class MinionRope : MonoBehaviour
{
    public LineRenderer line;
    [Tooltip("[2026-12-01] 같은 점으로 같이 그릴 줄들 (예: 바탕 줄 위에 겹친 사슬 줄)")]
    public LineRenderer[] extraLines;
    [Tooltip("줄을 이루는 점 개수 (많을수록 부드럽지만 무거움)")]
    [Range(4, 60)] public int points = 20;
    [Tooltip("줄 길이 = 두 끝 거리 × 이 값")]
    public float slack = 1.03f;   // [2026-12-01] 1.3 → 1.03
    [Tooltip("중력 (초당 속도 변화)")]
    public float gravity = 25f;
    [Tooltip("출렁임 유지 (1 = 계속 출렁, 작을수록 빨리 가라앉음)")]
    [Range(0.8f, 1f)] public float damping = 0.97f;
    [Tooltip("길이 맞추기 반복 횟수 (많을수록 덜 늘어남)")]
    [Range(1, 40)] public int iterations = 15;

    [Header("바닥")]
    public bool collideGround = true;
    [Tooltip("줄 두께의 절반 — 바닥에서 이만큼 띄움")]
    public float thickness = 0.05f;
    [Tooltip("바닥에 닿은 점의 미끄러짐 (0 = 그대로 미끄러짐, 1 = 딱 붙음)")]
    [Range(0f, 1f)] public float groundFriction = 0.6f;

    [Header("순간이동 대비")]
    [Tooltip("끝점이 한 프레임에 이만큼 넘게 움직이면 줄을 곧게 다시 폄")]
    public float teleportReset = 3f;

    [Header("하수인 쪽 끝 흐려짐")]   // [2026-12-02]
    [Tooltip("[2026-12-02] 하수인 몸과 겹치는 지점부터 줄 끝까지 서서히 투명하게")]
    public bool fadeIntoBody = true;
    [Tooltip("[2026-12-02] 하수인 몸 범위(콜라이더)를 이만큼 넓혀서 판정 (월드 단위, 클수록 더 일찍 흐려지기 시작)")]
    public float fadeMargin = 0.3f;

    bool hasBody;                                      // [2026-12-02]
    Bounds bodyBounds;                                 // [2026-12-02]
    float[] cum;                                       // [2026-12-02] 점마다 줄을 따라 간 거리
    MaterialPropertyBlock mpb;                         // [2026-12-02]
    static readonly int FadeStartId = Shader.PropertyToID("_FadeStart");   // [2026-12-02]
    static readonly int FadeEndId = Shader.PropertyToID("_FadeEnd");       // [2026-12-02]

    Vector2[] pos, prev;
    Vector2 lastA, lastB;
    bool ready;
    int groundMask;
    readonly RaycastHit2D[] hitBuf = new RaycastHit2D[8];

    void Awake()
    {
        if (line == null) line = GetComponent<LineRenderer>();
        groundMask = LayerMask.GetMask("ground");
    }

    void ResetRope(Vector2 a, Vector2 b)
    {
        int n = Mathf.Max(2, points);
        if (pos == null || pos.Length != n) { pos = new Vector2[n]; prev = new Vector2[n]; }
        for (int i = 0; i < n; i++)
        {
            pos[i] = Vector2.Lerp(a, b, i / (float)(n - 1));
            prev[i] = pos[i];
        }
        lastA = a; lastB = b;
        ready = true;
    }

    /// <summary>[2026-12-02] 매 프레임: 하수인 몸 범위도 같이 받아 겹치는 곳부터 줄 끝을 흐리게</summary>
    public void Tick(Vector3 a3, Vector3 b3, Bounds body)
    {
        bodyBounds = body;
        hasBody = true;
        Tick(a3, b3);
        hasBody = false;
    }

    /// <summary>매 프레임: a = 코어 쪽 끝, b = 하수인 쪽 끝</summary>
    public void Tick(Vector3 a3, Vector3 b3)
    {
        Vector2 a = a3, b = b3;
        if (!ready || pos.Length != Mathf.Max(2, points)
            || (a - lastA).magnitude > teleportReset || (b - lastB).magnitude > teleportReset)
            ResetRope(a, b);
        lastA = a; lastB = b;

        float dt = Mathf.Min(FinalBossController.Dt, 1f / 30f);
        int n = pos.Length;
        if (dt > 0f)
        {
            // 1) 관성 + 중력
            Vector2 g = Vector2.down * gravity * dt * dt;
            for (int i = 1; i < n - 1; i++)
            {
                Vector2 v = (pos[i] - prev[i]) * damping;
                prev[i] = pos[i];
                pos[i] += v + g;
            }

            // 2) 길이 맞추기 (두 끝은 고정)
            float seg = Vector2.Distance(a, b) * slack / (n - 1);
            for (int k = 0; k < iterations; k++)
            {
                pos[0] = a;
                pos[n - 1] = b;
                for (int i = 0; i < n - 1; i++)
                {
                    Vector2 d = pos[i + 1] - pos[i];
                    float len = d.magnitude;
                    if (len < 1e-5f) continue;
                    Vector2 fix = d * ((len - seg) / len) * 0.5f;
                    if (i != 0) pos[i] += fix;
                    if (i + 1 != n - 1) pos[i + 1] -= fix;
                }
                if (collideGround) CollideGround(n);
            }
        }
        pos[0] = a;
        pos[n - 1] = b;
        Draw(n);
    }

    // 바닥 아래로 들어간 점을 바닥 위로 올림 (성창 · 트리거는 무시)
    void CollideGround(int n)
    {
        for (int i = 1; i < n - 1; i++)
        {
            Vector2 p = pos[i];
            Vector2 from = new Vector2(p.x, p.y + 0.6f);
            int cnt = Physics2D.RaycastNonAlloc(from, Vector2.down, hitBuf, 0.6f + thickness, groundMask);   // [2026-12-01] 인자 순서 수정 (결과 배열이 거리보다 앞)
            float best = float.NegativeInfinity;
            for (int h = 0; h < cnt; h++)
            {
                var c = hitBuf[h].collider;
                if (c == null || c.isTrigger) continue;
                if (c.GetComponentInParent<HolySpear>() != null) continue;   // 성창은 통과
                if (hitBuf[h].point.y > best) best = hitBuf[h].point.y;
            }
            if (best == float.NegativeInfinity) continue;
            float floor = best + thickness;
            if (p.y < floor)
            {
                pos[i].y = floor;
                prev[i].x = Mathf.Lerp(prev[i].x, pos[i].x, groundFriction);   // 마찰: 옆으로 미끄러지는 속도를 줄임
                prev[i].y = floor;
            }
        }
    }

    void Draw(int n)
    {
        ComputeFade(n, out float fs, out float fe);   // [2026-12-02]
        DrawTo(line, n, fs, fe);
        if (extraLines != null)
            foreach (var l in extraLines) DrawTo(l, n, fs, fe);   // [2026-12-01] 겹친 줄도 같은 모양으로
    }

    // [2026-12-02] 흐려지기 시작 · 끝 거리 (줄을 따라 간 거리, 셰이더의 UV.x 와 같은 단위 — Texture Mode = Tile)
    void ComputeFade(int n, out float start, out float end)
    {
        start = 100000f; end = 100001f;   // 흐려짐 없음
        if (cum == null || cum.Length != n) cum = new float[n];
        cum[0] = 0f;
        for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + Vector2.Distance(pos[i - 1], pos[i]);
        if (!fadeIntoBody || !hasBody) return;

        Bounds bb = bodyBounds;
        bb.Expand(fadeMargin * 2f);
        if (!Inside(bb, pos[n - 1])) return;

        // 하수인 쪽 끝에서 거꾸로 걸으며 몸 밖으로 처음 나가는 구간을 찾음
        int k = n - 1;
        while (k > 0 && Inside(bb, pos[k - 1])) k--;
        if (k == 0) start = 0f;   // 줄 전체가 몸 안
        else
        {
            // pos[k-1] = 밖, pos[k] = 안 → 경계를 반씩 나눠 찾음
            float lo = 0f, hi = 1f;
            for (int it = 0; it < 10; it++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Inside(bb, Vector2.Lerp(pos[k - 1], pos[k], mid))) hi = mid; else lo = mid;
            }
            start = Mathf.Lerp(cum[k - 1], cum[k], hi);
        }
        end = cum[n - 1];
        if (end - start < 0.01f) start = end - 0.01f;
    }

    static bool Inside(Bounds b, Vector2 p)   // [2026-12-02] 2D 로만 판정
    {
        return p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;
    }

    void DrawTo(LineRenderer l, int n, float fadeStart, float fadeEnd)   // [2026-12-02] 흐려짐 구간 추가
    {
        if (l == null) return;
        l.useWorldSpace = true;
        if (l.positionCount != n) l.positionCount = n;
        for (int i = 0; i < n; i++) l.SetPosition(i, new Vector3(pos[i].x, pos[i].y, 0f));
        if (mpb == null) mpb = new MaterialPropertyBlock();   // [2026-12-02] 줄마다 흐려짐 구간을 셰이더에 넘김
        l.GetPropertyBlock(mpb);
        mpb.SetFloat(FadeStartId, fadeStart);
        mpb.SetFloat(FadeEndId, fadeEnd);
        l.SetPropertyBlock(mpb);
    }
}
