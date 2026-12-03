using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 최종 보스 뒤 황금 고리 — 보스전이 시작되면 고리가 돌고, interval 초마다 방 전체로 퍼지는 고리 파동을 낸다.
/// 파동 하나(FinalBossRingWave)는 약한 피해지만 계속 반복되므로 쌓이면 거슬리는 수준. 영복 영역(YoungbokSafeZone) 안이면 안 맞음.
/// 보스가 무력화되면 파동은 멈추고 고리만 돈다.
/// [2026-12-01] 파동은 방의 GoldRing 이 화면에 보이는 자리 · 크기에서 시작 (GoldRing 은 뒤쪽 3D 카메라에 찍히므로
///   그 카메라의 화면 위치를 게임 화면(2D 카메라) 좌표로 옮겨서 구함). 못 찾으면 보스 + originOffset, 반지름 fallbackStartRadius.
///   [2026-12-02] 파동이 살아 있는 동안 매 프레임 이 위치를 다시 구해 파동 중심을 옮김 (FinalBossRingWave.FollowRing)
///     → 카메라가 좌우로 움직여도 중경의 고리와 어긋나지 않음 (시차 보정). 피해 판정도 같은 중심
///   [2026-12-01 수정] 움직임: shrinkTime 초 동안 shrinkScale 까지 살짝 움츠렸다가 → waveDuration 초 동안 확 방출 (둘 다 처음 빠르고 끝에서 느림, waveEase).
/// </summary>
public class GoldRingPulse : MonoBehaviour
{
    [Header("고리 회전")]
    [Tooltip("돌릴 고리 (방의 GoldRing). 비우면 돌리지 않음")]
    public Transform spinTarget;
    [Tooltip("회전 축 (월드). 방의 GoldRing 은 화면을 향한 축 = Z")]
    public Vector3 spinAxis = Vector3.forward;
    [Tooltip("초당 회전 각도 (0 = 돌지 않음)")]
    public float spinSpeed = 0f;   // [2026-12-01] 고리는 일단 움직이지 않게 8 → 0

    [Header("파동")]
    public GameObject wavePrefab;
    [Tooltip("고리가 돌기 시작한 뒤 첫 파동까지 (초)")]
    public float firstDelay = 4f;
    [Tooltip("파동 간격 (초)")]
    public float interval = 30f;
    [Tooltip("[2026-12-02] 켜면 interval 마다 스스로 파동을 쏨. 최종 보스는 끄고 보스 패턴(오라)에서 EmitNow 로 쏨")]
    public bool autoEmit = true;   // [2026-12-01] 주기 스킬 — 7 → 30초
    [Tooltip("[2026-12-01] 파동을 황금 고리 자리 · 크기에서 시작 (끄면 아래 originOffset · fallbackStartRadius)")]
    public bool startFromRing = true;
    [Tooltip("[2026-12-01] 황금 고리 (비우면 방에서 ringName 으로 찾음)")]
    public Transform ringSource;
    public string ringName = "GoldRing";
    [Tooltip("[2026-12-01] 시작 반지름 = 화면에 보이는 고리 반지름 × 이 값")]
    public float ringStartScale = 1f;
    [Tooltip("파동이 시작되는 곳 (보스 기준) — 고리를 못 찾았을 때")]
    public Vector2 originOffset = new Vector2(0f, 3f);
    [Tooltip("[2026-12-01] 고리를 못 찾았을 때 시작 반지름")]
    public float fallbackStartRadius = 1f;
    [Tooltip("[2026-12-01] 처음 살짝 움츠리는 시간 (초, 0 = 바로 퍼짐)")]
    public float shrinkTime = 3.0f;   // [2026-12-01] 응축을 길게 (영역으로 피할 시간) 2.0 → 3.0
    [Tooltip("[2026-12-01] 움츠렸을 때 반지름 = 고리 반지름 × 이 값")]
    [Range(0.3f, 1f)] public float shrinkScale = 0.8f;
    [Tooltip("[2026-12-01] 움츠린 뒤 양옆 벽을 지날 때까지 빠르게 퍼지는 시간 (초). 그 뒤는 느리게 (FB_RingWave 의 slowFactor · slowTime)")]
    public float waveDuration = 0.8f;   // [2026-12-01] 방출은 짧고 빠르게 1.1 → 0.4 → 0.8
    [Tooltip("[2026-12-01] (안 씀 — 빠른 구간 속도 변화는 FB_RingWave 의 fastEndSpeedRatio)")]
    public float waveEase = 1.8f;   // [2026-12-01] 너무 처음에만 몰리지 않게 2.6 → 1.8
    [Tooltip("[2026-12-01] 벽을 이만큼(월드) 지나간 자리에서 느려짐")]
    public float wallPassMargin = 1f;
    [Tooltip("벽을 못 찾았을 때 빠른 구간이 끝나는 반지름")]   // [2026-12-01] 툴팁 중복으로 컴파일 오류 → 정리
    public float waveMaxRadius = 32f;   // [2026-12-01] 넓힌 방 끝까지 26 → 32
    [Tooltip("맞는 띠 두께")]
    public float waveBand = 0.8f;
    [Tooltip("피해 = 보스 공격력 × 이 값")]
    public float damageMul = 0.25f;
    [Tooltip("맞았을 때 차는 성창 게이지")]
    public float gaugeGain = 12f;

    FinalBossController owner;
    bool running;
    float timer;

    public void Begin(FinalBossController o)
    {
        owner = o;
        running = true;
        timer = firstDelay;
    }

    public void Stop()
    {
        running = false;
    }

    void Update()
    {
        if (!running || owner == null) return;
        float dt = FinalBossController.Dt;
        if (spinTarget != null && dt > 0f) spinTarget.Rotate(spinAxis, spinSpeed * dt, Space.World);

        if (owner.Stunned || !autoEmit) return;   // [2026-12-02]
        timer -= dt;
        if (timer <= 0f)
        {
            timer = interval;
            Emit();
        }
    }

    /// <summary>[2026-12-02] 지금 바로 파동 하나 (보스 패턴 '오라'). 만든 파동 오브젝트 (끝나면 사라짐)</summary>
    public GameObject EmitNow() => Emit();

    GameObject Emit()   // [2026-12-02] 만든 파동을 돌려줌
    {
        if (wavePrefab == null) return null;
        Vector3 o = owner.transform.position + (Vector3)originOffset;
        float r0 = fallbackStartRadius;
        if (startFromRing && RingOnScreen(out Vector3 rc, out float rr)) { o = rc; r0 = rr * ringStartScale; }   // [2026-12-01]
        GameObject go = Instantiate(wavePrefab, o, Quaternion.identity, owner.SpawnParent);
        var w = go.GetComponent<FinalBossRingWave>();
        // [2026-12-01] 플레이어가 디딜 수 있는 바닥의 양 끝(벽 바로 안쪽, 플레이어 몸 높이)까지 거리 중 먼 쪽 + 여유
        //   = 빠른 구간이 끝나는 반지름. 고리 중심은 위쪽에 있으므로 가로 · 세로를 같이 재서 실제 거리로
        float standY = owner.FloorY + 1f;
        float dy = o.y - standY;
        float dxL = o.x - owner.SideWallX(-1, standY);
        float dxR = owner.SideWallX(+1, standY) - o.x;
        float wallR = Mathf.Sqrt(Mathf.Max(dxL * dxL, dxR * dxR) + dy * dy) + wallPassMargin;
        if (wallR <= r0 + 0.5f) wallR = waveMaxRadius;
        if (w != null) w.Launch(owner, shrinkTime, shrinkScale, waveDuration, waveEase, r0, wallR, waveBand, damageMul, gaugeGain);   // [2026-12-01]
        if (w != null && startFromRing) w.FollowRing(this);   // [2026-12-02] 화면 속 고리 위치를 계속 따라감
        owner.Track(go);
        owner.ShowNeutralZone(go);   // [2026-12-02] 응축이 시작될 때 영복이 플레이어 자리에 중화 영역 소환 (파동이 끝나면 사라짐)
        return go;
    }

    // [2026-12-01] 황금 고리가 게임 화면에 보이는 가운데 · 반지름 (게임 평면 z = 0 기준)
    public bool RingOnScreen(out Vector3 center, out float radius)   // [2026-12-02] 파동이 매 프레임 쓰도록 public
    {
        center = Vector3.zero; radius = 0f;
        Transform ring = FindRing();
        if (ring == null) return false;
        Renderer[] rs = ring.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        // [2026-12-02] 고리 모양(메시)만으로 가운데를 잼 — 붙어 있는 파티클 · 선 렌더러는 범위가 흔들려 중심이 어긋남
        bool any = false;
        Bounds b = default;
        foreach (var r in rs)
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer || r is SpriteRenderer)) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) { b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds); }

        Camera game = CameraFollow.Instance != null && CameraFollow.Instance.camera2D != null ? CameraFollow.Instance.camera2D : Camera.main;
        Camera seen = CameraFor(ring.gameObject.layer, game);
        if (game == null || seen == null) return false;

        float worldR = Mathf.Max(b.extents.x, b.extents.y);
        Vector3 c = ToGamePlane(seen, game, b.center);
        Vector3 e = ToGamePlane(seen, game, b.center + Vector3.right * worldR);
        center = new Vector3(c.x, c.y, 0f);
        radius = Vector2.Distance(c, e);
        return radius > 0.01f;
    }

    Transform FindRing()
    {
        if (ringSource != null) return ringSource;
        Transform root = owner != null && owner.SpawnParent != null ? owner.SpawnParent.root : null;
        if (root != null) ringSource = FindDeep(root, ringName);
        if (ringSource == null) { var g = GameObject.Find(ringName); if (g != null) ringSource = g.transform; }
        return ringSource;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var f = FindDeep(t.GetChild(i), name); if (f != null) return f; }
        return null;
    }

    // 고리 레이어를 찍는 카메라 (게임 2D 카메라가 아닌 것 우선)
    static Camera CameraFor(int layer, Camera game)
    {
        Camera best = null;
        foreach (var c in Camera.allCameras)
        {
            if ((c.cullingMask & (1 << layer)) == 0) continue;
            if (c != game) return c;
            best = c;
        }
        return best != null ? best : Camera.main;
    }

    static Vector3 ToGamePlane(Camera seen, Camera game, Vector3 p)
    {
        Vector3 sp = seen.WorldToScreenPoint(p);
        if (game.orthographic) { Vector3 w = game.ScreenToWorldPoint(new Vector3(sp.x, sp.y, 1f)); w.z = 0f; return w; }
        Ray ray = game.ScreenPointToRay(new Vector3(sp.x, sp.y, 0f));
        if (Mathf.Abs(ray.direction.z) < 1e-5f) return ray.origin;
        float k = -ray.origin.z / ray.direction.z;
        return ray.origin + ray.direction * k;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f);
        Gizmos.DrawWireSphere(transform.position + (Vector3)originOffset, 0.3f);
    }
}
