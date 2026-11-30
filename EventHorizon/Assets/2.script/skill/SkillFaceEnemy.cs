using UnityEngine;

// [2026-12-01] 설치형 스킬(점사형 자동 터렛)이 가장 가까운 적 쪽을 바라보게 한다.
//   적이 터렛 뒤로 넘어가면 돌아서고, 다음 총알부터 그쪽으로 나간다 (Skill.FaceTo).
//   Skill 컴포넌트와 같은 오브젝트에 붙여서 사용. 씬에 놓아 둔(시전되지 않은) 스킬은 움직이지 않음.
[RequireComponent(typeof(Skill))]
public class SkillFaceEnemy : MonoBehaviour
{
    [Tooltip("적을 찾는 가로 거리 (터렛 기준 양옆)")]
    public float rangeX = 12f;
    [Tooltip("적을 찾는 세로 거리 (위아래)")]
    public float rangeY = 4f;
    [Tooltip("적이 터렛 위치에서 이만큼 넘어가야 돎 (바로 위에 있을 때 좌우로 떨리지 않게)")]
    public float deadZone = 0.3f;
    [Tooltip("적을 다시 찾는 간격(초)")]
    public float interval = 0.1f;

    Skill skill;
    float nextCheck;
    int enemyMask;

    void Awake()
    {
        skill = GetComponent<Skill>();
        enemyMask = LayerMask.GetMask("Enemy", "BossBody");
    }

    void Update()
    {
        if (skill == null || !skill.Launched) return;
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + Mathf.Max(0.02f, interval);

        Vector2 c = transform.position;
        float bestDist = float.MaxValue, bestX = 0f;
        bool found = false;
        foreach (var col in Physics2D.OverlapBoxAll(c, new Vector2(rangeX * 2f, rangeY * 2f), 0f, enemyMask))
        {
            if (col == null || Hitbox.IsHitboxCollider(col)) continue;
            Health h = col.GetComponentInParent<Health>();
            if (h == null || h.IsDead || !h.gameObject.activeInHierarchy) continue;
            Vector2 p = col.bounds.center;
            float d = (p - c).sqrMagnitude;
            if (d < bestDist) { bestDist = d; bestX = p.x; found = true; }
        }
        if (!found) return;

        float dx = bestX - c.x;
        if (Mathf.Abs(dx) < deadZone) return;
        skill.FaceTo(dx > 0f ? 1 : -1);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.5f);
        Gizmos.DrawWireCube(transform.position, new Vector3(rangeX * 2f, rangeY * 2f, 0f));
    }
}
