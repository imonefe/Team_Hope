using System.Collections;
using UnityEngine;

public class Room : MonoBehaviour
{
    [SerializeField] private Portal portal;
    [SerializeField] private BoxSpawner[] boxSpawners;
    [SerializeField] private MonsterSpawner[] spawners;

    [Header("몬스터 감지")]
    public LayerMask monsterLayer;
    public Vector2 checkSize = new Vector2(50, 50);

    [Header("보스 방 카메라 (선택)")]
    [Tooltip("체크하면 이 방에 들어왔을 때 카메라가 플레이어를 따라가지 않고 방 전체를 잡아준다. " +
             "보스를 잡아 포탈이 열리면(OpenPortal) 자동으로 원래 플레이어 추적으로 돌아온다.")]
    public bool isBossRoom = false;
    [Tooltip("카메라에 담을 방의 가로×세로 크기(월드 단위). 방 전체가 화면 안에 들어오도록 넉넉하게 설정 — 에디터에서 눈으로 보며 조절 필요")]
    public Vector2 roomCameraSize = new Vector2(24f, 14f);
    [Tooltip("카메라가 바라볼 중심점(비워두면 이 Room 오브젝트 자신의 위치를 중심으로 사용)")]
    public Transform roomCameraCenter;
    [Tooltip("[2026-12-01] 0 보다 크고 화면 가로보다 넓으면: 화면은 roomCameraSize 그대로, 카메라가 이 가로 폭(roomCameraCenter 기준) 안에서 플레이어를 따라 좌우로 움직인다 (가로로 긴 보스방). 0 = 기존처럼 고정")]
    public float cameraFollowWidth = 0f;
    [Tooltip("[2026-11-01] 보스방에 들어왔을 때 플레이어가 바라볼 대상. 비우면 이 방의 보스 → 이 방 컷신의 스파인 보스 순서로 자동으로 찾는다")]
    public Transform bossLookTarget;

    [Header("[2026-11-11] 포탈 미리 열기")]
    [Tooltip("체크하면 보스방이 아닌 방은 들어오자마자 포탈이 열려 있어서 적을 다 잡지 않아도 다음 방으로 갈 수 있다. " +
             "상자 생성·클리어 대사는 지금처럼 적을 다 잡았을 때 나온다.")]
    public bool openPortalOnEnter = true;

    bool portalOpened = false;
    bool cleanupMode = false; // CleanupTrigger 발동 후 몬스터만 감지

    public Vector3 GetSpawnPosition()
    {
        PlayerSpawner ps = GetComponentInChildren<PlayerSpawner>();
        return ps != null ? ps.GetSpawnPosition() : transform.position;
    }

    void Start()
    {
        if (spawners == null || spawners.Length == 0)
            spawners = GetComponentsInChildren<MonsterSpawner>();

        if (portal != null) portal.SetActive(false);
        // [2026-11-11] 보스방이 아니면 포탈을 바로 연다 (적 처치는 선택)
        if (openPortalOnEnter && !isBossRoom && portal != null) portal.SetActive(true);
        foreach (var bs in boxSpawners)
            if (bs != null) bs.SetActive(false);

        HoldBossCamera();
        if (isBossRoom) StartCoroutine(FaceBossOnEnter());   // [2026-11-01] 보스방 진입 시 플레이어가 보스를 바라봄

        InvokeRepeating(nameof(CheckClear), 0.5f, 0.2f);
        started = true;
    }

    // [2026-11-19 추가] 중간 보스 방에 다녀오는 동안 이 방은 꺼져 있다가 다시 켜진다.
    // 꺼질 때 반복 확인(CheckClear)이 멈췄다면 다시 켜질 때 이어서 돌린다 (돌고 있으면 그대로 둠)
    bool started;
    void OnEnable()
    {
        if (started && !portalOpened && !IsInvoking(nameof(CheckClear)))
            InvokeRepeating(nameof(CheckClear), 0.5f, 0.2f);
    }

    /// <summary>
    /// 보스방이면 카메라가 방 전체를 잡게 한다.
    /// [2026-10-15] Start()에 있던 코드를 함수로 뺌 — 보스 컷씬이 카메라 고정을 잠시 풀었다가 끝나면 다시 걸 때 호출.
    /// </summary>
    public void HoldBossCamera()
    {
        if (portalOpened) return;
        if (isBossRoom && CameraFollow.Instance != null)
        {
            Vector3 center = roomCameraCenter != null ? roomCameraCenter.position : transform.position;
            CameraFollow.Instance.HoldRoom(center, roomCameraSize, cameraFollowWidth);   // [2026-12-01] 가로로 긴 방은 따라가기
        }
    }

    // [2026-11-01] 플레이어가 방 시작 위치로 옮겨지는 시점과 어긋나지 않게 처음 몇 프레임 동안 계속 맞춘다
    IEnumerator FaceBossOnEnter()
    {
        for (int i = 0; i < 3; i++)
        {
            FacePlayerToBoss();
            yield return null;
        }
    }

    void FacePlayerToBoss()
    {
        PlayerController pc = PlayerController.Instance;
        Transform boss = FindBossLookTarget();
        if (pc == null || boss == null) return;
        float dx = boss.position.x - pc.transform.position.x;
        if (Mathf.Abs(dx) < 0.01f) return;
        // PlayerController.Flip 과 같은 방식 (오른쪽 = 1, 왼쪽 = -1)
        pc.transform.localScale = dx > 0 ? Vector3.one : new Vector3(-1, 1, 1);
    }

    Transform FindBossLookTarget()
    {
        if (bossLookTarget != null) return bossLookTarget;
        BossController boss = GetComponentInChildren<BossController>(true);
        if (boss != null) return boss.transform;
        CutsceneSequencer cs = GetComponentInChildren<CutsceneSequencer>(true);
        if (cs != null)
            foreach (var step in cs.steps)
                if (step.type == CutsceneStepType.SpineAnimation && step.spineTarget != null)
                    return step.spineTarget.transform;
        return null;
    }

    void CheckClear()
    {
        if (portalOpened) return;

        // [2026-11-19] 방이 꺼져 있는 동안(중간 보스 방에 가 있음)은 판정하지 않는다.
        // 꺼진 방의 살아 있는 적은 찾기에 안 잡혀서 "전멸"로 잘못 보고 문·보상 상자를 먼저 열 수 있었음
        if (!isActiveAndEnabled) return;

        // [2026-10-15] 컷신이 재생되는 동안에는 클리어 판정을 미룬다 (몬스터 없는 보스방에서 포탈이 바로 열리던 문제)
        if (CutsceneSequencer.IsAnyPlaying) return;

        // CleanupTrigger 발동 후 → 몬스터만 감지
        if (cleanupMode)
        {
            if (!HasAliveMonster())
                OpenPortal();
            return;
        }

        // 스포너 없는 방 → 즉시 오픈
        // [2026-11-18] 단, 방 안에 살아 있는 보스가 있으면 쓰러질 때까지 기다림 (컷신 뒤 보스전)
        if (spawners == null || spawners.Length == 0)
        {
            if (!HasAliveBoss()) OpenPortal();
            return;
        }

        // 아직 스폰 안 된 스포너 있으면 대기
        foreach (var s in spawners)
            if (s != null && !s.hasSpawned) return;

        // 전부 스폰됨 → 몬스터 전멸 확인
        if (!HasAliveMonster())
            OpenPortal();
    }

    bool HasAliveBoss()
    {
        foreach (var b in FindObjectsOfType<BossController>())
            if (b != null && b.gameObject.activeInHierarchy && !b.IsDefeated)
                return true;
        return false;
    }

    bool HasAliveMonster()
    {
        // 잡몹(Enemy 컴포넌트) 감지
        foreach (var e in FindObjectsOfType<Enemy>())
            if (e != null && e.gameObject.activeInHierarchy)
                return true;

        // 보스(BossController 컴포넌트) 감지 — 레이어 무관
        foreach (var b in FindObjectsOfType<BossController>())
            if (b != null && b.gameObject.activeInHierarchy)
                return true;

        return false;
    }

    public void OpenPortal()
    {
        portalOpened = true;
        CancelInvoke(nameof(CheckClear));
        if (portal != null && !portal.IsOpen) portal.SetActive(true);   // [2026-11-11] 이미 열려 있으면 다시 열지 않음
        // [2026-11-19] 중간 보스 방(원래 방에서 잠깐 들어온 방)에서는 문이 없고 RoomManager 가 복귀시키므로
        //  "문 열렸다" 대사와 카메라 풀기를 하지 않는다 (카메라는 복귀할 때 RoomManager 가 푼다)
        bool inSubRoom = RoomManager.Instance != null && RoomManager.Instance.InSubRoom;
        if (!inSubRoom) CombatEvents.RaiseRoomCleared(this);   // [2026-11-21] 증강 (방 정리)
        if (!inSubRoom) YoungbokChatter.OnRoomCleared(this);   // [2026-10-27] 영복 "문 열렸다" (상자보다 먼저 — 레전더리 안내가 덮어쓸 수 있게)
        foreach (var bs in boxSpawners)
            if (bs != null) bs.SetActive(true);

        if (isBossRoom && !inSubRoom && CameraFollow.Instance != null)
            CameraFollow.Instance.ReleaseRoom();

        // [2026-11-21] 켜 둔 마지막 스테이지에서 적이 모두 없어지면 게임 클리어
        if (MapManager.Instance != null) MapManager.Instance.NotifyRoomCleared(this);
    }

    /// <summary>
    /// [2026-11-19 추가] 이 방의 포탈을 아예 쓰지 않게 한다 (중간 보스 방 — 포탈로 나가 버리면 맡겨 둔 원래 방이 사라지므로,
    /// 돌아가기는 RoomManager 가 보스 처치 n초 뒤에 직접 한다)
    /// </summary>
    public void DisablePortal()
    {
        if (portal != null) portal.gameObject.SetActive(false);
        portal = null;
    }

    /// <summary>[2026-10-27 추가] 아직 몬스터를 내보내지 않은 스포너가 남아 있는지 (영복 "N 남았다" 판단용)</summary>
    public bool HasPendingSpawns()
    {
        if (spawners == null) return false;
        foreach (var s in spawners)
            if (s != null && !s.hasSpawned) return true;
        return false;
    }

    // CleanupTrigger 에서 호출 — 미활성 스포너 제거
    public void RemoveUntriggeredSpawners()
    {
        if (spawners == null) return;

        // [2026-10-10 수정] 트리거는 밟았지만 스폰 이펙트가 끝나지 않아 아직 생성 전인 스포너도 "발동됨"으로 남긴다.
        // (예전엔 그런 스포너를 지워서 몬스터가 나오기 전에 포탈이 열렸음)
        // 제외된(아직 안 밟은) 스포너는 이후 밟아도 스폰하지 않게 막는다 (포탈이 열린 뒤 되돌아가면 새로 나오던 문제)
        foreach (var s in spawners)
            if (s != null && !s.hasSpawned && !s.IsTriggered) s.DisableSpawning();

        spawners = System.Array.FindAll(spawners,
            s => s != null && (s.hasSpawned || s.IsTriggered));

        bool pendingSpawn = System.Array.Exists(spawners, s => !s.hasSpawned);
        if (pendingSpawn) return; // 생성이 끝나면 CheckClear가 전멸 여부를 보고 포탈을 연다

        if (spawners.Length == 0 || !HasAliveMonster())
            OpenPortal();
    }

    public void ActivateCleanupMode()
    {
        cleanupMode = true;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(transform.position, checkSize);

        // 보스방 카메라가 실제로 잡을 범위를 씬 뷰에서 미리 확인할 수 있도록 표시
        // (Play 모드에 안 들어가도 roomCameraCenter/roomCameraSize 값을 눈으로 보며 조절 가능)
        if (isBossRoom)
        {
            Vector3 camCenter = roomCameraCenter != null ? roomCameraCenter.position : transform.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(camCenter, new Vector3(roomCameraSize.x, roomCameraSize.y, 0f));

            // [2026-11-19] 실제 게임 화면 범위 (CameraFollow.HoldRoom 이 화면 비율 16:9 에 맞춰 넓힘) — 초록
            float aspect = 16f / 9f;
            Vector2 screen = new Vector2(Mathf.Max(roomCameraSize.x, roomCameraSize.y * aspect), Mathf.Max(roomCameraSize.y, roomCameraSize.x / aspect));
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(camCenter, new Vector3(screen.x, screen.y, 0f));
            Gizmos.color = Color.cyan;

            // 카메라 중심점도 작은 십자로 표시
            float crossSize = 0.5f;
            Gizmos.DrawLine(camCenter + Vector3.left * crossSize, camCenter + Vector3.right * crossSize);
            Gizmos.DrawLine(camCenter + Vector3.up * crossSize, camCenter + Vector3.down * crossSize);
        }
    }
}