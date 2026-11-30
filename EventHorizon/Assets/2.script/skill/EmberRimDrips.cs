using System.Collections.Generic;
using UnityEngine;

// [2026-11-28] 불씨 핵 범위 구 외곽선 불티 — 쇳물처럼 맺혔다가 떨어짐.
//   파티클 시스템(월드 공간, 방출 0)에 붙여 쓰고, 불티 하나하나의 위치를 이 스크립트가 직접 정한다.
//   그래서 생기는 자리는 항상 화면에 보이는 범위 구의 외곽선 위 (아래쪽 절반, maxAngleFromBottom).
//
//   Flow : 외곽선에 맺힘 → 외곽선을 따라 아래로 흐름(점점 빨라짐) → 잠깐 매달림 → 툭 떨어짐 → 바닥에서 튐
//   Drop : 외곽선에 맺힘(아주 짧게) → 바로 떨어짐 → 바닥에서 튐
//
//   외곽선 반지름 = 이 오브젝트의 월드 크기 × 0.5 × outlineScale
//   (FX_EmberCore 의 range 아래에 두면 range 크기 = 범위 지름이라 반지름 = 피해 반경과 같음)
//   색 · 크기 · 타이밍은 전부 인스펙터에서 조절. 파티클 시스템 쪽은 재질 · 렌더러(늘린 빌보드) · 정렬만 쓰임.
[RequireComponent(typeof(ParticleSystem))]
public class EmberRimDrips : MonoBehaviour
{
    public enum Mode { Flow, Drop }

    [Header("방식")]
    [Tooltip("Flow = 외곽선을 따라 흐르다 떨어짐 / Drop = 흐르지 않고 바로 떨어짐")]
    public Mode mode = Mode.Flow;

    [Header("외곽선")]
    [Tooltip("외곽선 반지름 배율 (범위 구 지름 1 기준이라 보통 1). 화면에서 살짝 안쪽 / 바깥쪽으로 맞출 때")]
    public float outlineScale = 1f;
    [Tooltip("맨 아래에서 몇 도 위까지 생길지 (90 = 구체 가운데 높이까지, 그 위로는 안 생김)")]
    [Range(0f, 90f)] public float maxAngleFromBottom = 90f;

    [Header("생성 타이밍 — 쇳물처럼 불규칙 (초)")]
    [Tooltip("다음 불티까지 간격 (최소 ~ 최대 사이 무작위)")]
    public Vector2 interval = new Vector2(0.25f, 0.7f);
    [Tooltip("한 번에 생기는 개수 (최소 ~ 최대)")]
    public Vector2Int countPerSpawn = new Vector2Int(1, 1);

    [Header("맺힘 — 생긴 자리에서 부풀며 머묾")]
    public Vector2 swellTime = new Vector2(0.15f, 0.35f);
    [Tooltip("맺히기 시작할 때 크기 (1 = 다 자란 크기)")]
    [Range(0f, 1f)] public float swellStartSize = 0.35f;

    [Header("흐름 (Flow 만) — 외곽선을 따라 아래로")]
    [Tooltip("흐르기 시작 속도 (도/초)")]
    public float flowStartSpeed = 30f;
    [Tooltip("흐르는 가속 (도/초²) — 쇳물처럼 처음엔 느리고 점점 빨라짐")]
    public float flowAcceleration = 220f;
    public float flowMaxSpeed = 200f;
    [Tooltip("맨 아래에서 이 각도(도) 안쪽에 오면 매달렸다 떨어짐 (최소 ~ 최대 무작위)")]
    public Vector2 detachAngle = new Vector2(0f, 30f);

    [Header("매달림 — 떨어지기 직전")]
    public Vector2 hangTime = new Vector2(0.06f, 0.2f);
    [Tooltip("매달리는 동안 더 커지는 정도 (0.25 = 25% 커짐)")]
    [Range(0f, 1f)] public float hangSwell = 0.25f;

    [Header("떨어짐")]
    [Tooltip("떨어지는 가속 (월드 단위/초²)")]
    public float gravity = 16f;
    [Tooltip("떨어지기 시작할 때 아래로 미는 속도")]
    public float startFallSpeed = 0.3f;
    [Tooltip("흐르던 속도를 떨어질 때 얼마나 이어 갈지 (0 = 똑바로 아래)")]
    [Range(0f, 1f)] public float keepFlowVelocity = 0.25f;
    [Tooltip("이 시간이 지나면 바닥에 안 닿아도 사라짐")]
    public float maxFallTime = 1.2f;
    [Tooltip("바닥(ground · platform 레이어)에 닿으면 사라짐")]
    public bool stopAtGround = true;
    public float groundCheckDistance = 15f;

    [Header("바닥에서 튐")]
    [Tooltip("바닥에 닿을 때 튀는 불똥 파티클 (비우면 없음)")]
    public ParticleSystem splash;
    public Vector2Int splashCount = new Vector2Int(2, 4);
    public float splashSpeed = 2.2f;

    [Header("모양 · 색")]
    [Tooltip("불티 크기 (최소 ~ 최대)")]
    public Vector2 size = new Vector2(0.06f, 0.11f);
    [Tooltip("맺힘 → 흐름 → 매달림 → 떨어짐 동안 색 (왼쪽 = 생길 때, 오른쪽 = 떨어져 사라질 때)")]
    [GradientUsage(true)] public Gradient color = DefaultColor();
    [Tooltip("떨어지다 사라질 때 투명해지는 시간 (바닥에 닿으면 바로 사라짐)")]
    public float fadeOutTime = 0.15f;

    static Gradient DefaultColor()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.18f), 0.35f),
                    new GradientColorKey(new Color(1f, 0.42f, 0.1f), 0.6f), new GradientColorKey(new Color(0.9f, 0.18f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0.6f, 1f) });
        return g;
    }

    class Drip
    {
        public int phase;          // 0 맺힘, 1 흐름, 2 매달림, 3 떨어짐
        public float t, len;       // 지금 단계 시간 / 단계 길이
        public float a, a0;        // 맨 아래에서 각도(도, + 오른쪽 · − 왼쪽), 처음 각도
        public float angVel, detachA, size, fallLen, age, groundY;
        public Vector3 pos, vel;
        public bool dead;
    }

    ParticleSystem ps;
    ParticleSystem.Particle[] buf = new ParticleSystem.Particle[64];
    readonly Dictionary<uint, Drip> drips = new Dictionary<uint, Drip>();
    readonly List<uint> remove = new List<uint>();
    readonly HashSet<uint> seen = new HashSet<uint>();
    uint nextId = 1;
    float nextSpawn;
    int groundMask;

    float Radius => Mathf.Abs(transform.lossyScale.x) * 0.5f * outlineScale;

    static Vector3 Dir(float aDeg)   // 맨 아래 기준 각도 → 외곽선 방향
    {
        float r = aDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(r), -Mathf.Cos(r), 0f);
    }

    void Awake()
    {
        ps = GetComponent<ParticleSystem>();
        groundMask = LayerMask.GetMask("ground", "platform");
    }

    void OnEnable()
    {
        nextSpawn = Random.Range(0f, Mathf.Max(0.01f, interval.y));
    }

    void OnDisable() { drips.Clear(); }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || ps == null) return;
        Vector3 c = transform.position;
        float R = Radius;

        // 생성 (사라지는 중 = 방출 멈춤이면 새로 안 만듦)
        if (ps.isEmitting)
        {
            nextSpawn -= dt;
            int guard = 0;
            while (nextSpawn <= 0f && guard++ < 8)
            {
                int n = Random.Range(countPerSpawn.x, Mathf.Max(countPerSpawn.x, countPerSpawn.y) + 1);
                for (int i = 0; i < n; i++) Spawn(c, R);
                nextSpawn += Random.Range(Mathf.Max(0.01f, interval.x), Mathf.Max(interval.x, interval.y) + 0.0001f);
            }
        }

        int count = ps.particleCount;
        if (count == 0) { drips.Clear(); return; }
        if (buf.Length < count) buf = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(count)];
        count = ps.GetParticles(buf);

        foreach (var kv in drips) kv.Value.age += dt;
        seen.Clear();
        for (int i = 0; i < count; i++)
        {
            if (!drips.TryGetValue(buf[i].randomSeed, out var d)) continue;
            seen.Add(buf[i].randomSeed);
            Step(d, c, R, dt);
            Apply(ref buf[i], d, dt);
        }
        ps.SetParticles(buf, count);

        // 끝난 것 · 파티클이 사라진 것 정리
        remove.Clear();
        foreach (var kv in drips)
            if (kv.Value.dead || (!seen.Contains(kv.Key) && kv.Value.age > 0.2f)) remove.Add(kv.Key);
        foreach (var k in remove) drips.Remove(k);
    }

    void Spawn(Vector3 c, float R)
    {
        float maxA = Mathf.Clamp(maxAngleFromBottom, 0f, 90f);
        // 외곽선 중 바닥 · 벽 타일 속이 아닌 자리만 (몇 번 다시 골라 보고 없으면 이번엔 안 만듦)
        float a = 0f; bool ok = false;
        for (int tries = 0; tries < 6 && !ok; tries++)
        {
            a = Random.Range(-maxA, maxA);
            ok = Physics2D.OverlapPoint(c + Dir(a) * R, groundMask) == null;
        }
        if (!ok) return;
        var d = new Drip
        {
            a = a,
            size = Random.Range(size.x, Mathf.Max(size.x, size.y)),
            len = Random.Range(swellTime.x, Mathf.Max(swellTime.x, swellTime.y)),
            angVel = flowStartSpeed,
            detachA = Random.Range(detachAngle.x, Mathf.Max(detachAngle.x, detachAngle.y)),
        };
        d.a0 = Mathf.Max(0.001f, Mathf.Abs(d.a));
        d.pos = c + Dir(d.a) * R;

        uint id = nextId++;
        if (nextId == 0) nextId = 1;
        var ep = new ParticleSystem.EmitParams
        {
            position = d.pos,
            velocity = Vector3.zero,
            startSize = d.size * swellStartSize,
            startLifetime = 100f,
            startColor = color.Evaluate(0f),
            randomSeed = id,
            applyShapeToPosition = false,
        };
        drips[id] = d;
        ps.Emit(ep, 1);
    }

    void Step(Drip d, Vector3 c, float R, float dt)
    {
        d.t += dt;
        switch (d.phase)
        {
            case 0:   // 맺힘: 외곽선 위에 붙어서 부풂
                d.pos = c + Dir(d.a) * R;
                d.vel = Vector3.zero;
                if (d.t >= d.len)
                {
                    if (mode == Mode.Flow && Mathf.Abs(d.a) > d.detachA) Next(d, 1, 0f);
                    else Next(d, 2, Random.Range(hangTime.x, Mathf.Max(hangTime.x, hangTime.y)));
                }
                break;

            case 1:   // 흐름: 외곽선을 따라 맨 아래 쪽으로 (점점 빨라짐)
            {
                d.angVel = Mathf.Min(d.angVel + flowAcceleration * dt, flowMaxSpeed);
                float sign = Mathf.Sign(d.a);
                float mag = Mathf.Abs(d.a) - d.angVel * dt;
                bool done = mag <= d.detachA;
                d.a = sign * Mathf.Max(mag, d.detachA);
                d.pos = c + Dir(d.a) * R;
                if (Physics2D.OverlapPoint(d.pos, groundMask) != null) { Splash(d.pos); d.dead = true; break; }   // 흐르다 바닥 속으로 들어가면 거기서 튐
                // 외곽선 접선 방향 속도 (늘린 빌보드 모양 + 떨어질 때 이어 감)
                float r = d.a * Mathf.Deg2Rad;
                float daRad = -sign * d.angVel * Mathf.Deg2Rad;
                d.vel = new Vector3(Mathf.Cos(r), Mathf.Sin(r), 0f) * (R * daRad);
                if (done) Next(d, 2, Random.Range(hangTime.x, Mathf.Max(hangTime.x, hangTime.y)));
                break;
            }

            case 2:   // 매달림: 외곽선에 붙은 채 조금 더 부풂
                d.pos = c + Dir(d.a) * R;
                if (d.t >= d.len) StartFall(d);
                break;

            case 3:   // 떨어짐
                d.vel.y -= gravity * dt;
                d.pos += d.vel * dt;
                if (stopAtGround && d.pos.y <= d.groundY)
                {
                    d.pos.y = d.groundY;
                    Splash(d.pos);
                    d.dead = true;
                }
                else if (d.t >= d.fallLen) d.dead = true;
                break;
        }
    }

    void Next(Drip d, int phase, float len)
    {
        d.phase = phase; d.t = 0f; d.len = len;
        if (phase == 2 && len <= 0f) StartFall(d);
    }

    void StartFall(Drip d)
    {
        Vector3 v = d.vel * keepFlowVelocity;
        v.y -= startFallSpeed;
        d.vel = v;
        d.phase = 3; d.t = 0f;
        d.groundY = float.NegativeInfinity;
        float fall = maxFallTime;
        if (stopAtGround)
        {
            var hit = Physics2D.Raycast(d.pos, Vector2.down, groundCheckDistance, groundMask);
            if (hit.collider != null)
            {
                d.groundY = hit.point.y;
                // 바닥까지 걸리는 시간 (색 진행용)
                float h = Mathf.Max(0f, d.pos.y - d.groundY), v0 = -v.y;
                float tg = (-v0 + Mathf.Sqrt(v0 * v0 + 2f * gravity * h)) / Mathf.Max(0.01f, gravity);
                fall = Mathf.Min(fall, tg + 0.02f);
            }
        }
        d.fallLen = Mathf.Max(0.05f, fall);
    }

    void Splash(Vector3 at)
    {
        if (splash == null) return;
        int n = Random.Range(splashCount.x, Mathf.Max(splashCount.x, splashCount.y) + 1);
        for (int i = 0; i < n; i++)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = at + Vector3.up * 0.02f,
                velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.45f, 1f), 0f) * splashSpeed,
                applyShapeToPosition = false,
            };
            splash.Emit(ep, 1);
        }
    }

    void Apply(ref ParticleSystem.Particle p, Drip d, float dt)
    {
        float k = d.len > 0f ? Mathf.Clamp01(d.t / d.len) : 1f;
        float s, u;
        switch (d.phase)
        {
            case 0: s = Mathf.Lerp(swellStartSize, 1f, 1f - (1f - k) * (1f - k)); u = 0.2f * k; break;
            case 1: s = 1f; u = 0.2f + 0.25f * (1f - Mathf.Clamp01(Mathf.Abs(d.a) / d.a0)); break;
            case 2: s = 1f + hangSwell * k; u = 0.45f + 0.1f * k; break;
            default:
                s = 1f + hangSwell;
                u = 0.55f + 0.45f * Mathf.Clamp01(d.t / d.fallLen);
                break;
        }
        Color col = color.Evaluate(u);
        if (d.phase == 3 && fadeOutTime > 0f)
            col.a *= Mathf.Clamp01((d.fallLen - d.t) / fadeOutTime + (d.groundY > float.NegativeInfinity ? 1f : 0f));
        p.startColor = col;
        p.startSize = d.size * s;
        p.velocity = d.vel;
        p.position = d.pos - d.vel * dt;   // 파티클 시스템이 이번 프레임 속도만큼 더 움직이므로 미리 빼 둠
        p.remainingLifetime = d.dead ? 0f : 100f;
        p.startLifetime = 100f;
    }
}
