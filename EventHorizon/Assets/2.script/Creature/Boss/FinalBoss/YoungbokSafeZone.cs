using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 영복의 안전 영역 — 안에 있으면 황금 고리 파동 피해를 받지 않는다.
/// [2026-12-02 수정] 중화 영역: 평소에는 숨어 있고, 고리 파동이 응축을 시작할 때 영복이 그 순간 플레이어가 있던 자리에 소환한다
///   (FinalBossController.ShowNeutralZone → ShowAt). 소환된 자리에 고정, 파동이 지나가면 사라짐(Hide).
///   alwaysOn 을 켜면 예전처럼 놓인 자리에 늘 떠 있음.
/// 임시 그림: 반투명 원 (지름 1 스프라이트를 radius × 2 로 키움). 나타날 때 커지고, 고리를 막아 줄 때 반짝임.
/// [2026-12-02] zonePrefab(FX_FBSafeZone = 궁수 화살비 경고 박스 복사본, SAFETY ZONE 글자 · 청록 + 노랑)이 있으면
///   원 대신 바닥에 서 있는 박스: 가로 radius × 2, 세로 zoneHeight, 아래 끝 = 바닥. 판정도 그 박스 (바닥 ~ zoneHeight)
/// </summary>
[ExecuteAlways]
public class YoungbokSafeZone : MonoBehaviour
{
    public static YoungbokSafeZone Active;

    public float radius = 2.4f;
    public SpriteRenderer visual;
    public Color baseColor = new Color(0.4f, 1f, 0.75f, 0.18f);
    public Color flashColor = new Color(0.7f, 1f, 0.9f, 0.55f);
    [Tooltip("[2026-12-02] 켜면 늘 떠 있음 (예전 방식). 끄면 소환될 때만 (중화 영역)")]
    public bool alwaysOn = false;
    [Tooltip("[2026-12-02] 나타나는 · 사라지는 시간 (초)")]
    public float popTime = 0.25f;
    [Tooltip("[2026-12-02] 바닥 박스 그림 (FX_FBSafeZone). 비우면 예전 원")]
    public GameObject zonePrefab;
    [Tooltip("[2026-12-02] 바닥 박스 높이 (이 높이 안이면 안전)")]
    public float zoneHeight = 3f;
    WarningZone zoneBox;   // [2026-12-02]

    float flash;
    bool shown;     // [2026-12-02] 소환되어 있는지
    float show01;   // [2026-12-02] 나타남 정도 0~1 (그림 크기 · 투명도)

    void OnEnable() { Active = this; }
    void OnDisable() { if (Active == this) Active = null; }

    bool On => alwaysOn || shown;   // [2026-12-02]

    /// <summary>이 점이 영복 영역 안인지 ([2026-12-02] 소환되어 있을 때만)</summary>
    public static bool Covers(Vector3 p)
    {
        if (Active == null || !Active.isActiveAndEnabled || !Active.On) return false;
        if (Active.zonePrefab != null)   // [2026-12-02] 바닥 박스: 위치 = 바닥 가운데
        {
            Vector3 c = Active.transform.position;
            return Mathf.Abs(p.x - c.x) <= Active.radius && p.y >= c.y - 0.5f && p.y <= c.y + Active.zoneHeight;
        }
        Vector2 d = p - Active.transform.position;
        return d.sqrMagnitude <= Active.radius * Active.radius;
    }

    public static void FlashActive()
    {
        if (Active != null) Active.flash = 1f;
    }

    /// <summary>[2026-12-02] 영복이 이 자리에 중화 영역을 소환 (자리 고정). 바닥 박스면 worldPos = 바닥 위 점</summary>
    public void ShowAt(Vector3 worldPos)
    {
        transform.position = new Vector3(worldPos.x, worldPos.y, transform.position.z);
        shown = true;
        flash = 1f;
        if (zonePrefab != null && Application.isPlaying)
        {
            if (zoneBox != null) Destroy(zoneBox.gameObject);
            Vector3 c = new Vector3(worldPos.x, worldPos.y + zoneHeight * 0.5f, 0f);
            zoneBox = WarningZone.Spawn(zonePrefab, c, new Vector2(radius * 2f, zoneHeight), 0f);   // 0 = Hide() 까지 계속
            if (zoneBox != null) zoneBox.transform.SetParent(transform.parent, true);
        }
    }

    /// <summary>[2026-12-02] 중화 영역을 거둠</summary>
    public void Hide()
    {
        shown = false;
        if (zoneBox != null) { zoneBox.Hide(); zoneBox = null; }
    }

    void Update()
    {
        if (visual == null) return;
        if (zonePrefab != null) { visual.enabled = !Application.isPlaying; return; }   // [2026-12-02] 바닥 박스를 쓰면 원은 편집 중에만
        // [2026-12-02] 나타남 · 사라짐 (편집 중에는 늘 보이게)
        float target = (On || !Application.isPlaying) ? 1f : 0f;
        float step = Application.isPlaying ? Time.deltaTime / Mathf.Max(0.01f, popTime) : 1f;
        show01 = Mathf.MoveTowards(show01, target, step);
        visual.enabled = show01 > 0.001f;
        float pop = 1f - (1f - show01) * (1f - show01);
        visual.transform.localScale = Vector3.one * radius * 2f * pop;
        flash = Mathf.Max(0f, flash - Time.deltaTime * 2f);
        Color c = Color.Lerp(baseColor, flashColor, flash);
        c.a *= show01;
        visual.color = c;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 1f, 0.75f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
