using UnityEngine;

/// <summary>
/// [2026-12-02 신규] 최종 보스 쉴드 그림 — 프레넬 3D 구체(FBShieldSphere)를 밴드 · 사슬 고리 여러 개가 서로 다른 기울기로 감고 있음.
///  - 고리 하나 = LineRenderer 두 개 (앞쪽 반 = 보스 앞에, 뒤쪽 반 = 보스 뒤에 · 조금 어둡게). 고리 오브젝트는 프리팹 안에 있고 여기서는 점 위치만 계산
///  - 고리는 각자 기울기(tilt)로 놓인 원을 자기 축으로 천천히 돔 (spinSpeed) → 사슬 · 밴드 무늬가 흘러감
///  - group: 0 = 궁수 몫, 1 = 검사 몫. 그 하수인이 죽으면 그 몫의 고리가 사라짐 (BreakGroup) → 쉴드 일부 파손
///  - 구체 재질의 _Integrity: 온전 1, 일부 파손 brokenIntegrity (흐리고 지직거림)
/// [2026-12-02] 생기고 사라지는 연출
///  - 밴드 · 사슬 고리: 경계가 뚜렷한 디졸브로 나타나고 사라짐 (셰이더 _Dissolve, 경계 띠 청록 빛). 하수인 하나가 죽으면 그 몫만
///  - 구체: 스무스 스텝을 거친 값(_Fade)으로 투명도 · 프레넬(가장자리로 좁아짐) · 부드러운 디졸브가 함께 진행
///  - Appear() 생김 / Vanish() 사라짐(끝나면 오브젝트 꺼짐) / HideNow() 바로 숨김
/// 반지름 = 이 오브젝트의 월드 크기(x) × 0.5 (기본 Sphere 메쉬 지름 1) × 고리마다 radiusMul
/// </summary>
public class FinalBossShieldOrb : MonoBehaviour
{
    [System.Serializable]
    public class Ring
    {
        [Tooltip("원이 놓인 기울기 (도). 0,0,0 = 바닥과 나란한 원")]
        public Vector3 tilt;
        [Tooltip("자기 축으로 도는 속도 (도/초, 음수 = 반대로)")]
        public float spinSpeed = 20f;
        [Tooltip("구체 반지름 대비 크기")]
        public float radiusMul = 1.03f;
        [Tooltip("0 = 궁수 몫, 1 = 검사 몫 (그 하수인이 죽으면 사라짐)")]
        public int group;
        public LineRenderer front;
        public LineRenderer back;
        [System.NonSerialized] public float angle;
        [System.NonSerialized] public bool broken;
        [System.NonSerialized] public float dis;        // [2026-12-02] 지금 디졸브 (0 보임 ~ 1 사라짐)
        [System.NonSerialized] public float disTarget;  // [2026-12-02]
    }

    public MeshRenderer sphere;
    public Ring[] rings;
    [Tooltip("고리 한 바퀴를 나누는 점 수")]
    public int segments = 64;
    [Tooltip("뒤쪽 반 고리의 진하기 (보스 뒤라 옅게)")]
    [Range(0f, 1f)] public float backBrightness = 0.55f;
    [Tooltip("일부 파손일 때 구체 상태 값 (_Integrity)")]
    [Range(0f, 1f)] public float brokenIntegrity = 0.5f;
    [Tooltip("고리가 사라질 때 이펙트 (비워도 됨)")]
    public GameObject ringBreakFx;
    [Header("생기고 사라지는 연출")]   // [2026-12-02]
    [Tooltip("[2026-12-02] 밴드 · 사슬 디졸브 시간 (초)")]
    public float ringDissolveTime = 0.9f;
    [Tooltip("[2026-12-02] 구체가 나타나고 사라지는 시간 (초)")]
    public float sphereFadeTime = 1.1f;

    static readonly int IntegrityId = Shader.PropertyToID("_Integrity");
    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");   // [2026-12-02]
    static readonly int FadeId = Shader.PropertyToID("_Fade");           // [2026-12-02]
    MaterialPropertyBlock mpb, mpbLine;
    float sphereVis = 1f, sphereTarget = 1f;   // [2026-12-02] 구체 보임 (0~1, 스무스 스텝 전)
    bool vanishing;                            // [2026-12-02] 다 사라지면 오브젝트를 끔
    Vector3[] pts = new Vector3[0];

    void OnEnable()
    {
        if (rings == null) return;
        foreach (var r in rings)
        {
            if (r == null) continue;
            r.angle = Random.value * 360f;
            SetColor(r.front, 1f);
            SetColor(r.back, backBrightness);
        }
        UpdateRings();
    }

    void LateUpdate()
    {
        if (rings == null) return;
        float dt = FinalBossController.Dt;
        foreach (var r in rings) if (r != null) r.angle += r.spinSpeed * dt;
        // [2026-12-02] 디졸브 · 구체 투명도 진행
        bool allGone = true;
        float ds = dt / Mathf.Max(0.01f, ringDissolveTime);
        foreach (var r in rings)
        {
            if (r == null) continue;
            r.dis = Mathf.MoveTowards(r.dis, r.disTarget, ds);
            if (r.disTarget >= 1f && r.dis >= 1f) r.broken = true;
            if (!r.broken) allGone = false;
        }
        sphereVis = Mathf.MoveTowards(sphereVis, sphereTarget, dt / Mathf.Max(0.01f, sphereFadeTime));
        if (sphereVis > 0f) allGone = false;
        UpdateRings();
        if (vanishing && allGone) { vanishing = false; gameObject.SetActive(false); }
    }

    // [2026-12-02] 생김: 모든 고리가 디졸브로 나타나고 구체가 서서히 나타남
    public void Appear()
    {
        vanishing = false;
        gameObject.SetActive(true);
        if (rings != null)
            foreach (var r in rings)
            {
                if (r == null) continue;
                if (r.broken) { r.broken = false; r.dis = 1f; }
                r.disTarget = 0f;
            }
        sphereTarget = 1f;
        UpdateRings();
    }

    // [2026-12-02] 사라짐: 남은 고리가 디졸브로, 구체는 투명도 · 프레넬 · 부드러운 디졸브로 사라진 뒤 오브젝트가 꺼짐
    public void Vanish()
    {
        if (!gameObject.activeInHierarchy) { HideNow(); return; }
        if (rings != null) foreach (var r in rings) if (r != null) r.disTarget = 1f;
        sphereTarget = 0f;
        vanishing = true;
    }

    // [2026-12-02] 연출 없이 바로 숨김 (전투 시작 전 등)
    public void HideNow()
    {
        if (rings != null) foreach (var r in rings) if (r != null) { r.dis = r.disTarget = 1f; r.broken = true; }
        sphereVis = sphereTarget = 0f;
        vanishing = false;
        gameObject.SetActive(false);
    }

    void SetDissolve(LineRenderer lr, float d)
    {
        if (lr == null) return;
        if (mpbLine == null) mpbLine = new MaterialPropertyBlock();
        lr.GetPropertyBlock(mpbLine);
        mpbLine.SetFloat(DissolveId, d);
        lr.SetPropertyBlock(mpbLine);
    }

    static void SetColor(LineRenderer lr, float k)
    {
        if (lr == null) return;
        Color c = new Color(1f, 1f, 1f, k);   // 밴드 · 사슬 셰이더는 정점 색의 알파만 씀 → 뒤쪽은 옅게
        lr.startColor = lr.endColor = c;
    }

    void UpdateRings()
    {
        float baseR = Mathf.Abs(transform.lossyScale.x) * 0.5f;
        Vector3 c = transform.position;
        int n = Mathf.Max(8, segments);
        if (pts.Length != n) pts = new Vector3[n];

        foreach (var r in rings)
        {
            if (r == null) continue;
            bool show = !r.broken;
            if (r.front != null) r.front.enabled = show;
            if (r.back != null) r.back.enabled = show;
            if (!show) continue;
            SetDissolve(r.front, r.dis);   // [2026-12-02]
            SetDissolve(r.back, r.dis);

            Quaternion q = Quaternion.Euler(r.tilt) * Quaternion.AngleAxis(r.angle, Vector3.up);
            float rad = baseR * r.radiusMul;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                pts[i] = q * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad;
            }
            // 앞(z < 0, 카메라 쪽) 반 · 뒤 반으로 나눔 — 원이라 앞 · 뒤가 각각 이어진 한 덩어리
            int start = -1;
            for (int i = 0; i < n; i++)
            {
                bool f0 = pts[(i - 1 + n) % n].z < 0f, f1 = pts[i].z < 0f;
                if (f1 && !f0) { start = i; break; }
            }
            if (start < 0)   // 원이 화면과 나란함 (전부 앞 또는 전부 뒤)
            {
                bool allFront = pts[0].z < 0f;
                Fill(allFront ? r.front : r.back, c, 0, n, n, true);
                if (allFront) { if (r.back != null) r.back.positionCount = 0; }
                else if (r.front != null) r.front.positionCount = 0;
                continue;
            }
            int frontCount = 0;
            while (frontCount < n && pts[(start + frontCount) % n].z < 0f) frontCount++;
            Fill(r.front, c, start, frontCount + 1, n, false);                       // 경계 점 하나 더 → 틈 없게
            Fill(r.back, c, (start + frontCount) % n, n - frontCount + 1, n, false);
        }

        if (sphere != null)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            bool anyBroken = false;
            foreach (var r in rings) if (r != null && (r.broken || r.disTarget >= 1f)) anyBroken = true;   // [2026-12-02] 사라지는 중도 파손
            sphere.GetPropertyBlock(mpb);
            mpb.SetFloat(IntegrityId, anyBroken ? brokenIntegrity : 1f);
            mpb.SetFloat(FadeId, Mathf.SmoothStep(0f, 1f, sphereVis));   // [2026-12-02] 스무스 스텝
            sphere.SetPropertyBlock(mpb);
        }
    }

    // 원 위 점 from 부터 count 개를 이어서 LineRenderer 에 (z 는 0 으로 — 2D 화면)
    void Fill(LineRenderer lr, Vector3 c, int from, int count, int n, bool loop)
    {
        if (lr == null) return;
        lr.useWorldSpace = true;
        lr.loop = loop;
        count = Mathf.Clamp(count, 0, n + 1);
        lr.positionCount = count;
        for (int k = 0; k < count; k++)
        {
            Vector3 p = pts[(from + k) % n];
            lr.SetPosition(k, new Vector3(c.x + p.x, c.y + p.y, 0f));
        }
    }

    /// <summary>그 하수인 몫(group)의 고리가 끊어져 사라짐</summary>
    public void BreakGroup(int group)
    {
        if (rings == null) return;
        foreach (var r in rings)
        {
            if (r == null || r.group != group || r.broken || r.disTarget >= 1f) continue;
            r.disTarget = 1f;   // [2026-12-02] 바로 지우지 않고 디졸브로 사라짐 (끝나면 broken)
            if (ringBreakFx != null) Instantiate(ringBreakFx, transform.position, Quaternion.identity, transform.parent);
        }
        UpdateRings();
    }

    /// <summary>고리를 모두 되살림 (하수인을 다시 소환할 때)</summary>
    public void RestoreAll()
    {
        if (rings == null) return;
        Appear();   // [2026-12-02] 디졸브로 다시 나타남
    }
}
