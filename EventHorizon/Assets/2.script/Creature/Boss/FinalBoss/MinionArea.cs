using UnityEngine;

/// <summary>
/// [2026-12-01 신규] 최종 보스가 소환한 하수인을 활동 범위(BossController.areaMinX ~ areaMaxX) 안에 붙잡아 둔다.
/// 중간 보스의 패턴은 방 끝을 GetRoomBounds 로 찾는데, 그 값은 이미 범위 안으로 좁혀진다 (BossController.ClampToArea).
/// 이 컴포넌트는 그래도 밀려나거나 순간이동으로 넘어간 경우를 위한 안전장치 — 매 프레임 마지막에 x 만 범위 안으로 되돌린다.
/// FinalBossController 가 소환할 때 붙인다 (원본 중간 보스 프리팹은 그대로).
/// </summary>
[DefaultExecutionOrder(200)]
public class MinionArea : MonoBehaviour
{
    BossController boss;
    Rigidbody2D rb;

    void Awake()
    {
        boss = GetComponent<BossController>();
        rb = GetComponent<Rigidbody2D>();
    }

    void FixedUpdate() => Keep();
    void LateUpdate() => Keep();

    void Keep()
    {
        if (boss == null || !boss.hasAreaLimit) return;
        Vector3 p = transform.position;
        float x = Mathf.Clamp(p.x, boss.areaMinX, boss.areaMaxX);
        if (Mathf.Approximately(x, p.x)) return;
        p.x = x;
        transform.position = p;
        if (rb != null)
        {
            rb.position = new Vector2(x, rb.position.y);
            if (rb.bodyType == RigidbodyType2D.Dynamic) rb.velocity = new Vector2(0f, rb.velocity.y);
        }
    }
}
