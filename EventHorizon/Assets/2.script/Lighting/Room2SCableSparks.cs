using UnityEngine;

/// <summary>
/// [2026-11-29] 끊어진 전선 끝에서 튀는 스파크 (Room2S_01_Mist 의 "전선 스파크" 오브젝트에 붙어 있음).
///
///  · "스파크 양" 슬라이더 하나로 전체를 조절 (0 = 꺼짐, 1 = 기본, 3 = 아주 많이). 터지는 횟수 · 한 번에 튀는 개수가 함께 변함.
///  · 전선 끝마다 놓인 "자리(Spots)" 에서 터진다. 자리를 늘리려면 자식 오브젝트(Spark_…)를 복제해서 전선 끝으로 옮기고, Spots 목록에 넣으면 된다.
///    각 자리의 Weight 로 그 자리만 더 자주/덜 튀게 할 수 있음 (0 = 그 자리는 끔).
///  · 한 번 터질 때 불똥이 원뿔 모양으로 튀어 중력으로 떨어지고, 주변을 짧게 번쩍 비춘다. 가끔 두세 번 연달아 튄다.
///  · 비가 와서 젖을수록 합선처럼 더 자주 튄다 (아래 "날씨" 슬라이더, 0 이면 날씨와 상관없음).
///  · 플레이 중에 값을 바꾸면 바로 보인다. (플레이를 끄면 바꾼 값은 사라지므로, 마음에 드는 값은 플레이를 끈 뒤 다시 넣거나 Copy Component → Paste Component Values.)
/// 불똥 모양(색 변화 · 중력 · 늘어남)은 각 자리의 Particle System 에서 바꾼다.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(32200)]
public class Room2SCableSparks : MonoBehaviour
{
    [System.Serializable]
    public class Spot
    {
        [Tooltip("스파크가 튀는 자리 (전선 끝에 놓인 빈 오브젝트. 아래에 Particle System 과 번쩍임 Light 가 있어야 함). 이 오브젝트의 파란 화살표(Z) 방향이 불똥이 튀는 중심 방향")]
        public Transform at;
        [Tooltip("이 자리만의 배율 (0 = 이 자리는 끔)")]
        [Range(0f, 2f)] public float weight = 1f;

        [System.NonSerialized] public ParticleSystem ps;
        [System.NonSerialized] public Light flash;
        [System.NonSerialized] public float timer, flashLevel;
        [System.NonSerialized] public int chainCount;
    }

    [Header("스파크 양")]
    [Tooltip("스파크 전체 양. 0 = 꺼짐, 1 = 기본, 3 = 아주 많이 (터지는 횟수 · 한 번에 튀는 개수가 함께 변함)")]
    [Range(0f, 3f)] public float amount = 1f;

    [Header("터지는 모양")]
    [Tooltip("다음 번 터질 때까지의 간격(초) — 최소 ~ 최대 사이에서 무작위. 양이 많을수록 더 짧아짐")]
    public Vector2 gap = new Vector2(1.5f, 5f);
    [Tooltip("연달아 두세 번 튀는 확률 (합선 느낌)")]
    [Range(0f, 1f)] public float chain = 0.45f;
    [Tooltip("한 번에 튀는 불똥 개수 (최소 ~ 최대)")]
    public Vector2Int sparksPerBurst = new Vector2Int(6, 18);
    [Tooltip("불똥이 튀는 원뿔 각도(°) — 클수록 사방으로 퍼짐")]
    [Range(5f, 120f)] public float spread = 60f;
    [Tooltip("불똥 속도 배율")]
    [Range(0.2f, 3f)] public float sparkSpeed = 1f;
    [Tooltip("불똥 크기 배율")]
    [Range(0.2f, 3f)] public float sparkSize = 1f;
    [Tooltip("불똥이 떠 있는 시간(초) — 최소 ~ 최대")]
    public Vector2 lifetime = new Vector2(0.35f, 0.85f);

    [Header("번쩍임 (터질 때 주변을 비추는 빛)")]
    [Tooltip("번쩍임 세기 (0 = 번쩍임 없음)")]
    [Range(0f, 3f)] public float flashIntensity = 1f;
    public Color flashColor = new Color(1f, 0.72f, 0.40f, 1f);

    [Header("날씨")]
    [Tooltip("바닥 · 구조물이 젖을수록 더 자주 튀는 정도 (0 = 날씨와 상관없음)")]
    [Range(0f, 2f)] public float wetBoost = 0.8f;

    [Header("스파크 자리")]
    public Spot[] spots;

    Room2SBrightness bright;
    float nextFind;
    const float FlashBase = 30f;   // 번쩍임 Light 의 기본 세기 (거리 제곱으로 약해지므로 큼)

    void OnEnable()
    {
        if (spots == null) return;
        foreach (var s in spots)
        {
            if (s == null || s.at == null) continue;
            s.ps = s.at.GetComponentInChildren<ParticleSystem>(true);
            s.flash = s.at.GetComponentInChildren<Light>(true);
            if (s.ps != null) s.ps.Play();
            if (s.flash != null) { s.flash.intensity = 0f; s.flash.enabled = false; }
            s.timer = Random.Range(0.2f, Mathf.Max(0.3f, gap.y));   // 자리마다 시작 시각이 달라 동시에 터지지 않음
            s.flashLevel = 0f; s.chainCount = 0;
        }
    }

    void Update()
    {
        if (!Application.isPlaying || spots == null) return;
        if (bright == null && Time.unscaledTime >= nextFind) { nextFind = Time.unscaledTime + 1f; bright = GetComponentInParent<Room2SBrightness>(); }
        float wet = bright != null ? Mathf.Clamp01(bright.weatherWet) : 0f;
        float dt = Time.deltaTime;

        foreach (var s in spots)
        {
            if (s == null || s.at == null || s.ps == null) continue;
            float rate = amount * s.weight * (1f + wetBoost * wet);
            if (rate > 0.01f)
            {
                s.timer -= dt;
                if (s.timer <= 0f) Burst(s, rate);
            }
            // 번쩍임: 터질 때 확 켜졌다 빠르게 꺼짐
            if (s.flash != null)
            {
                s.flashLevel = Mathf.MoveTowards(s.flashLevel, 0f, dt * 9f);
                bool on = s.flashLevel > 0.01f && flashIntensity > 0.001f;
                if (s.flash.enabled != on) s.flash.enabled = on;
                if (on)
                {
                    s.flash.color = flashColor;
                    s.flash.intensity = FlashBase * flashIntensity * s.flashLevel * Random.Range(0.6f, 1f);
                }
            }
        }
    }

    void Burst(Spot s, float rate)
    {
        int lo = Mathf.Max(1, sparksPerBurst.x), hi = Mathf.Max(lo, sparksPerBurst.y);
        int count = Mathf.Max(1, Mathf.RoundToInt(Random.Range(lo, hi + 1) * Mathf.Lerp(0.5f, 1.5f, Mathf.Clamp01(amount / 3f))));

        Vector3 axis = s.at.forward;
        Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 v = Vector3.Cross(axis, u);
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.Deg2Rad * spread * Mathf.Sqrt(Random.value);
            float th = Random.value * Mathf.PI * 2f;
            Vector3 dir = axis * Mathf.Cos(a) + (u * Mathf.Cos(th) + v * Mathf.Sin(th)) * Mathf.Sin(a);
            dir.z *= 0.35f;   // 옆에서 보는 화면이라 카메라 쪽(Z)으로는 덜 튀게
            float speed = Mathf.Lerp(2f, 11f, Mathf.Pow(Random.value, 1.6f)) * sparkSpeed;
            ep.position = s.at.position + Random.insideUnitSphere * 0.05f;
            ep.velocity = dir.normalized * speed;
            ep.startLifetime = Random.Range(lifetime.x, Mathf.Max(lifetime.x, lifetime.y));
            ep.startSize = Random.Range(0.10f, 0.22f) * sparkSize;
            ep.startColor = new Color(1f, 1f, 1f, Random.Range(0.7f, 1f));
            s.ps.Emit(ep, 1);
        }
        s.flashLevel = 1f;

        // 다음 터짐: 가끔 연달아(합선), 아니면 무작위 간격 (양이 많을수록 짧게)
        if (Random.value < chain && s.chainCount < 3) { s.chainCount++; s.timer = Random.Range(0.05f, 0.14f); }
        else { s.chainCount = 0; s.timer = Random.Range(gap.x, Mathf.Max(gap.x, gap.y)) / rate; }
    }
}
