using UnityEngine;

/// <summary>
/// [2026-11-30 추가] ShopRoom_1S 벽걸이 랜턴 연출 — ① 헤일로(후광 링) ② 체인 흔들림 ③ 랜턴 조명 밝기
/// - ① 헤일로: 랜턴 유리 몸통 위치에 "링 + 안쪽 번짐 + 중심 빛번짐"을 그린다. 링 크기 · 두께 · 안쪽/바깥 경계 부드러움 · 세기 · 색을 값으로 조절.
///   메쉬는 실행할 때 만들어 Graphics.DrawMesh 로 그림 (프리팹에 저장되는 메쉬 없음). 셰이더는 EventHorizon/LanternHalo.
/// - ② 흔들림: 벽 고정대와 "맨 위 체인 한 개"는 가만히 있고, 그 아래 체인 · 유리 몸통 · 조명 · 헤일로가 좌우로 가볍게 흔들린다.
///   체인 메쉬(Box022)는 한 덩어리라서, 메뉴 "EventHorizon/랜턴/체인 메쉬 나누기" 로 만든 두 조각(고정 / 흔들림)을 플레이 중에만 끼워 쓴다 (프리팹의 Box022 는 그대로).
///   흔들림 속도 · 세기 · 불규칙함 · 앞뒤로 살짝 도는 정도를 값으로 조절.
/// - ③ 밝기: 랜턴 점 조명(w)의 세기 · 범위를 값으로 조절 (플레이 중에만 덮어씀).
/// - [2026-12-02] ④ 방 조명: 상점 전체를 은은하게 밝히는 방향광(fillLight, Room3D 레이어만) + 방 루트 RoomLighting 환경광 덮어쓰기 (플레이 중에만).
///   새 상점 모델(LobbyFinal 의 Box013 · Cylinder076)도 Box022 와 메쉬가 같아서 같은 흔들림 메쉬(Box022_ChainFixed / ChainSwing)를 그대로 씀.
/// - 값 조절: 인스펙터의 Settings, 또는 플레이 중 F6 패널 ("기본값으로" · "값 복사(JSON)" 버튼).
///   마음에 드는 값은 "값 복사(JSON)" 으로 복사 → 플레이를 끈 뒤 컴포넌트 우클릭 → "클립보드의 JSON 값을 붙여넣기"
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class ShopLanternFx : MonoBehaviour
{
    [System.Serializable]
    public class Lantern
    {
        [KoLabel("이름", "구분용 이름 (아무 거나)")] public string label = "랜턴";
        [KoLabel("체인 · 고정대 메쉬 (Box013)", "벽 고정대(고리) + 체인이 한 덩어리로 들어 있는 메쉬 (Box013 · Box022 같은 모양). 플레이 중에만 '고정 부분'만 남긴 메쉬로 바꿔 끼움")] public MeshFilter chainMesh;
        [KoLabel("유리 몸통 (Cylinder076)", "흔들리는 부분의 중심. 헤일로가 이 위치에 생김")] public Transform glass;
        [KoLabel("랜턴 조명", "이 랜턴의 점 조명. 몸통과 같이 흔들림")] public Light lamp;
        [KoLabel("흔들림 시작 어긋남", "0~1. 두 랜턴이 똑같이 움직이지 않게 서로 다르게 줌", 0f, 1f)] public float phase;
    }

    [Header("랜턴 (비워 두면 동작 안 함)")]
    public Lantern[] lanterns;

    [Header("흔들림용 메쉬 (메뉴 '랜턴 체인 메쉬 나누기' 로 만든 파일)")]
    [Tooltip("벽 고정대 + 맨 위 체인 한 개")] public Mesh fixedMesh;
    [Tooltip("그 아래 체인 세 개 (흔들리는 쪽)")] public Mesh swingMesh;
    [Tooltip("체인이 걸리는 자리를 맨 위 체인 아래 끝에서 얼마나 내릴지 (메쉬 단위). 흔들 때 체인이 끊겨 보이면 조금씩 바꿔 봄")]
    [Range(0f, 0.2f)] public float hingeBelowTop = 0.045f;

    [Header("헤일로 재질 (M_LanternHalo)")]
    public Material haloMaterial;

    // [2026-12-02] 상점 전체를 은은하게 밝히는 방향광 (Culling Mask = Room3D). 플레이 중 '방 조명' 탭 값으로 세기 · 색 · 방향을 덮어씀
    [Header("방 전체 조명 (방향광, 비워 두면 환경광만 조절)")]
    public Light fillLight;

    [Header("조절 패널")]
    public KeyCode panelKey = KeyCode.F6;
    public bool panelOpen;
    public float panelScale = 1f;

    // ───────────── 조절 값 (한 덩어리로 묶어서 "기본값으로" 가 가능) ─────────────
    [System.Serializable]
    public class Settings
    {
        [Header("① 헤일로 (후광 링)")]
        [KoLabel("헤일로 켜기", "끄면 링 · 번짐이 모두 사라짐")] public bool haloOn = true;
        [KoLabel("링 크기 (반지름)", "링의 반지름 (월드 단위). 랜턴 몸통 높이가 약 1.4", 0.3f, 6f)] public float ringSize = 1.5f;
        [KoLabel("링 두께", "링의 띠 폭 (월드 단위)", 0.05f, 3f)] public float ringWidth = 0.5f;
        [KoLabel("바깥 경계 부드러움", "0 = 또렷한 선, 1 = 아주 부드럽게 번짐. 링 바깥쪽 가장자리", 0f, 1f)] public float softOuter = 0.75f;
        [KoLabel("안쪽 경계 부드러움", "0 = 또렷한 선, 1 = 아주 부드럽게 번짐. 링 안쪽 가장자리", 0f, 1f)] public float softInner = 0.35f;
        [KoLabel("링 세기", "링의 밝기. 너무 강하면 거부감이 드니 낮게", 0f, 2f)] public float ringIntensity = 0.12f;
        [KoLabel("안쪽 번짐 세기", "링 안쪽을 옅게 채우는 빛", 0f, 1f)] public float hazeIntensity = 0.06f;
        [KoLabel("중심 빛번짐 크기", "랜턴 바로 둘레의 부드러운 빛 크기 (월드 단위)", 0.05f, 2f)] public float coreSize = 0.35f;
        [KoLabel("중심 빛번짐 세기", "랜턴 바로 둘레의 부드러운 빛 밝기", 0f, 2f)] public float coreIntensity = 0.28f;
        [KoLabel("링 안쪽 색", "링의 안쪽 가장자리 색 (살짝 주황)")] public Color colorInner = new Color(1f, 0.72f, 0.38f);
        [KoLabel("링 바깥쪽 색", "링의 바깥쪽 가장자리 색 (살짝 연하게)")] public Color colorOuter = new Color(1f, 0.88f, 0.62f);
        [KoLabel("번짐 색", "안쪽 번짐 · 중심 빛번짐 색")] public Color colorGlow = new Color(1f, 0.85f, 0.5f);
        [KoLabel("카메라 쪽으로 당기기", "헤일로를 카메라 쪽으로 이만큼 당겨서 유리 몸통에 가려지지 않게 함 (월드 단위)", 0f, 3f)] public float camPush = 0.9f;
        [KoLabel("헤일로 높이 보정", "헤일로 중심을 위(+) 아래(-)로 옮김 (월드 단위)", -1f, 1f)] public float haloHeight = 0f;

        [Header("② 체인 흔들림")]
        [KoLabel("흔들림 켜기", "끄면 가만히 있음 (천천히 멈춤)")] public bool swayOn = true;
        [KoLabel("흔들림 속도", "1초에 몇 번 왕복하는지. 0.4 = 2.5초에 한 번", 0f, 2f)] public float swaySpeed = 0.4f;
        [KoLabel("흔들림 세기 (각도 °)", "좌우로 기우는 최대 각도. 3~4° 가 가벼운 흔들림", 0f, 15f)] public float swayStrength = 3.5f;
        [KoLabel("불규칙함", "0 = 일정하게, 1 = 속도 · 세기가 조금씩 달라짐", 0f, 1f)] public float swayIrregular = 0.35f;
        [KoLabel("앞뒤로 도는 정도", "좌우 흔들림에 섞이는 앞뒤 흔들림 비율 (0 = 순수 좌우)", 0f, 1f)] public float swayDepth = 0.25f;

        [Header("③ 방 밝기 (랜턴 조명)")]
        [KoLabel("랜턴 조명 값 덮어쓰기", "켜면 플레이 중 아래 세기 · 범위를 랜턴 조명에 적용")] public bool driveLights = true;
        [KoLabel("조명 세기", "랜턴 점 조명의 밝기", 0f, 6f)] public float lightIntensity = 2.2f;
        [KoLabel("조명 범위", "랜턴 빛이 닿는 거리 (월드 단위)", 2f, 30f)] public float lightRange = 15f;

        public void CopyHaloFrom(Settings o)
        {
            haloOn = o.haloOn; ringSize = o.ringSize; ringWidth = o.ringWidth; softOuter = o.softOuter; softInner = o.softInner;
            ringIntensity = o.ringIntensity; hazeIntensity = o.hazeIntensity; coreSize = o.coreSize; coreIntensity = o.coreIntensity;
            colorInner = o.colorInner; colorOuter = o.colorOuter; colorGlow = o.colorGlow; camPush = o.camPush; haloHeight = o.haloHeight;
        }

        public void CopySwayFrom(Settings o)
        {
            swayOn = o.swayOn; swaySpeed = o.swaySpeed; swayStrength = o.swayStrength; swayIrregular = o.swayIrregular; swayDepth = o.swayDepth;
        }

        public void CopyLightFrom(Settings o)
        {
            driveLights = o.driveLights; lightIntensity = o.lightIntensity; lightRange = o.lightRange;
        }

        // [2026-12-02] ④ 방 조명
        [Header("방 조명 (상점 전체)")]
        [KoLabel("환경광 덮어쓰기", "켜면 방 루트 RoomLighting 의 환경광을 아래 색 × 배율로 덮어씀 (플레이 중에만)")] public bool ambientOn = true;
        [KoLabel("환경광 색", "방 전체의 바탕 밝기 색 (그림자 쪽도 이만큼은 보임)")] public Color ambientColor = new Color(0.40f, 0.36f, 0.30f);
        [KoLabel("환경광 배율", "환경광 색에 곱하는 밝기. 1 = 색 그대로", 0f, 3f)] public float ambientBoost = 1.4f;
        [KoLabel("전체 조명 켜기", "상점 3D 모델 전체에 고르게 닿는 은은한 방향광 (Room3D 레이어만 비춤, 그림자 없음)")] public bool fillOn = true;
        [KoLabel("전체 조명 세기", "방향광 밝기. 은은하게는 0.3~0.8", 0f, 3f)] public float fillIntensity = 0.55f;
        [KoLabel("전체 조명 색", "따뜻한 흰색이 기본")] public Color fillColor = new Color(1f, 0.88f, 0.72f);
        [KoLabel("빛 내려오는 각도 (°)", "0 = 정면에서 수평으로, 클수록 위에서 아래로 비춤", -10f, 80f)] public float fillPitch = 30f;
        [KoLabel("빛 좌우 각도 (°)", "0 = 정면, + 는 왼쪽 위에서 오른쪽으로", -60f, 60f)] public float fillYaw = 20f;

        public void CopyRoomFrom(Settings o)
        {
            ambientOn = o.ambientOn; ambientColor = o.ambientColor; ambientBoost = o.ambientBoost;
            fillOn = o.fillOn; fillIntensity = o.fillIntensity; fillColor = o.fillColor; fillPitch = o.fillPitch; fillYaw = o.fillYaw;
        }
    }

    public Settings settings = new Settings();

    // ───────────── 내부 ─────────────
    static readonly int IdColorInner = Shader.PropertyToID("_ColorInner");
    static readonly int IdColorOuter = Shader.PropertyToID("_ColorOuter");
    static readonly int IdColorGlow = Shader.PropertyToID("_ColorGlow");
    static readonly int IdRingRadius = Shader.PropertyToID("_RingRadius");
    static readonly int IdRingWidth = Shader.PropertyToID("_RingWidth");
    static readonly int IdSoftInner = Shader.PropertyToID("_SoftInner");
    static readonly int IdSoftOuter = Shader.PropertyToID("_SoftOuter");
    static readonly int IdRingIntensity = Shader.PropertyToID("_RingIntensity");
    static readonly int IdHazeIntensity = Shader.PropertyToID("_HazeIntensity");
    static readonly int IdCoreSize = Shader.PropertyToID("_CoreSize");
    static readonly int IdCoreIntensity = Shader.PropertyToID("_CoreIntensity");
    static readonly int IdExtent = Shader.PropertyToID("_Extent");
    static readonly int IdCamPush = Shader.PropertyToID("_CamPush");

    // 플레이 중에만 만드는 흔들림 구조 (랜턴마다 하나)
    class Rt
    {
        public Transform pivot, swing;
        public Transform glassParent, lampParent;
        public int glassSibling, lampSibling;
        public Mesh origMesh;
        public float ph, amp;
    }

    Rt[] rts;
    bool built;
    Mesh quad;
    MaterialPropertyBlock mpb;

    Vector2 panelScroll;
    int panelTab;
    static Texture2D panelBg;
    static readonly string[] TabNames = { "헤일로", "흔들림", "랜턴 밝기", "방 조명" };   // [2026-12-02] 방 조명 탭 추가

    // [2026-12-02] 방 조명 (플레이 중에만)
    RoomLighting roomLight; Color roomAmbientOrig; bool roomReady;

    // ═════════════════════════ 수명 ═════════════════════════

    void OnEnable()
    {
        mpb = new MaterialPropertyBlock();
        if (Application.isPlaying) BuildSway();
    }

    void OnDisable()
    {
        RestoreSway();
        if (roomReady && roomLight != null) roomLight.ambientColor = roomAmbientOrig;   // [2026-12-02] 환경광 되돌림
        roomReady = false;
        if (quad != null)
        {
            if (Application.isPlaying) Destroy(quad); else DestroyImmediate(quad);
            quad = null;
        }
    }

    // "방 바로 플레이"는 프리팹 모드에서 연 방을 그대로 실행하므로, 프리팹 편집 화면(미리보기 씬)의 복사본도
    //  플레이 중에 같이 돌아 이중으로 그려지고 패널도 엉뚱한 쪽을 건드린다 → 플레이 중 미리보기 씬 복사본은 건너뜀
    bool SkipPreviewCopyDuringPlay()
    {
#if UNITY_EDITOR
        return Application.isPlaying && UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene);
#else
        return false;
#endif
    }

    void Update()
    {
        if (!Application.isPlaying || SkipPreviewCopyDuringPlay()) return;
        try { if (false /* [2026-12-03] 조절 창 단축키 제거 */) panelOpen = !panelOpen; }
        catch { /* 새 Input System 만 쓰는 프로젝트면 패널 키만 포기 */ }
    }

    void LateUpdate()
    {
        if (SkipPreviewCopyDuringPlay()) return;
        if (Application.isPlaying)
        {
            if (!built) BuildSway();
            StepSway(Mathf.Min(Time.deltaTime, 0.1f));
            ApplyLights();
            ApplyRoom();   // [2026-12-02]
        }
        DrawHalos();
    }

    // ═════════════════════════ ② 흔들림 ═════════════════════════

    void BuildSway()
    {
        if (built || SkipPreviewCopyDuringPlay() || lanterns == null || lanterns.Length == 0) return;
        built = true;
        rts = new Rt[lanterns.Length];
        bool meshesOk = fixedMesh != null && swingMesh != null;
        if (!meshesOk) Debug.LogWarning("[ShopLanternFx] 고정 / 흔들림 메쉬가 비어 있어 체인은 안 흔들리고 유리 몸통만 흔들립니다. 메뉴 'EventHorizon/랜턴/체인 메쉬 나누기' 를 실행하고 Fixed Mesh · Swing Mesh 칸에 넣어 주세요.", this);

        for (int i = 0; i < lanterns.Length; i++)
        {
            Lantern L = lanterns[i];
            if (L == null || L.glass == null) continue;
            var rt = new Rt();
            rts[i] = rt;

            Transform box = L.chainMesh != null ? L.chainMesh.transform : null;
            bool hasChain = meshesOk && box != null && L.chainMesh.sharedMesh != null;
            Transform parent = box != null ? box.parent : L.glass.parent;

            // 체인이 걸리는 자리(경첩) — 흔들리는 체인 조각의 위쪽 끝 바로 아래
            Vector3 hingeWorld;
            if (hasChain)
            {
                Bounds b = swingMesh.bounds;
                hingeWorld = box.TransformPoint(new Vector3(b.center.x, b.center.y, b.max.z - hingeBelowTop));
            }
            else hingeWorld = L.glass.position + Vector3.up * 1.25f;

            var pgo = new GameObject("LanternSwingPivot (" + L.label + ")");
            pgo.layer = L.glass.gameObject.layer;
            rt.pivot = pgo.transform;
            rt.pivot.SetParent(parent, false);
            rt.pivot.SetPositionAndRotation(hingeWorld, parent != null ? parent.rotation : Quaternion.identity);
            rt.pivot.localScale = Vector3.one;

            if (hasChain)
            {
                rt.origMesh = L.chainMesh.sharedMesh;
                L.chainMesh.sharedMesh = fixedMesh;

                var sgo = new GameObject("chain_swing");
                sgo.layer = box.gameObject.layer;
                Transform st = sgo.transform;
                st.SetParent(rt.pivot, false);
                st.SetPositionAndRotation(box.position, box.rotation);
                Vector3 ls = box.lossyScale, ps = rt.pivot.lossyScale;
                st.localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z);
                sgo.AddComponent<MeshFilter>().sharedMesh = swingMesh;
                var mr = sgo.AddComponent<MeshRenderer>();
                var src = box.GetComponent<MeshRenderer>();
                if (src != null)
                {
                    mr.sharedMaterials = src.sharedMaterials;
                    mr.shadowCastingMode = src.shadowCastingMode;
                    mr.receiveShadows = src.receiveShadows;
                    mr.lightProbeUsage = src.lightProbeUsage;
                    mr.reflectionProbeUsage = src.reflectionProbeUsage;
                    mr.motionVectorGenerationMode = src.motionVectorGenerationMode;
                    mr.renderingLayerMask = src.renderingLayerMask;
                    mr.allowOcclusionWhenDynamic = src.allowOcclusionWhenDynamic;
                }
                rt.swing = st;
            }

            rt.glassParent = L.glass.parent;
            rt.glassSibling = L.glass.GetSiblingIndex();
            L.glass.SetParent(rt.pivot, true);
            if (L.lamp != null)
            {
                rt.lampParent = L.lamp.transform.parent;
                rt.lampSibling = L.lamp.transform.GetSiblingIndex();
                L.lamp.transform.SetParent(rt.pivot, true);
            }
        }
    }

    void RestoreSway()
    {
        if (!built) return;
        built = false;
        if (rts == null || lanterns == null) { rts = null; return; }
        for (int i = 0; i < rts.Length && i < lanterns.Length; i++)
        {
            Rt rt = rts[i];
            Lantern L = lanterns[i];
            if (rt == null || L == null) continue;
            if (rt.pivot != null) rt.pivot.rotation = rt.pivot.parent != null ? rt.pivot.parent.rotation : Quaternion.identity;
            if (L.glass != null && rt.glassParent != null && L.glass.parent == rt.pivot)
            {
                L.glass.SetParent(rt.glassParent, true);
                L.glass.SetSiblingIndex(Mathf.Min(rt.glassSibling, rt.glassParent.childCount - 1));
            }
            if (L.lamp != null && rt.lampParent != null && L.lamp.transform.parent == rt.pivot)
            {
                L.lamp.transform.SetParent(rt.lampParent, true);
                L.lamp.transform.SetSiblingIndex(Mathf.Min(rt.lampSibling, rt.lampParent.childCount - 1));
            }
            if (L.chainMesh != null && rt.origMesh != null) L.chainMesh.sharedMesh = rt.origMesh;
            if (rt.pivot != null)
            {
                if (Application.isPlaying) Destroy(rt.pivot.gameObject); else DestroyImmediate(rt.pivot.gameObject);
            }
        }
        rts = null;
    }

    void StepSway(float dt)
    {
        if (rts == null) return;
        Settings s = settings;
        float irr = s.swayIrregular;
        for (int i = 0; i < rts.Length; i++)
        {
            Rt rt = rts[i];
            if (rt == null || rt.pivot == null) continue;
            rt.ph += dt * s.swaySpeed * 2f * Mathf.PI;
            float target = s.swayOn ? s.swayStrength : 0f;
            rt.amp = Mathf.Lerp(rt.amp, target, 1f - Mathf.Exp(-3f * dt));        // 켜고 끌 때 갑자기 멈추지 않게
            float ph = rt.ph + lanterns[i].phase * 2f * Mathf.PI;
            // 좌우 기본 흔들림 + 불규칙하게 섞이는 다른 주기 + 세기가 천천히 변함
            float side = Mathf.Sin(ph) + irr * 0.4f * Mathf.Sin(ph * 1.73f + 1.3f);
            side *= 1f + irr * 0.25f * Mathf.Sin(ph * 0.37f + 0.7f);
            float ang = rt.amp * side;
            float dep = rt.amp * s.swayDepth * Mathf.Sin(ph * 0.83f + 2f);
            Quaternion baseRot = rt.pivot.parent != null ? rt.pivot.parent.rotation : Quaternion.identity;
            rt.pivot.rotation = baseRot * Quaternion.Euler(dep, 0f, ang);
        }
    }

    // ═════════════════════════ ③ 조명 ═════════════════════════

    void ApplyLights()
    {
        if (!settings.driveLights || lanterns == null) return;
        for (int i = 0; i < lanterns.Length; i++)
        {
            Light l = lanterns[i] != null ? lanterns[i].lamp : null;
            if (l == null) continue;
            l.intensity = settings.lightIntensity;
            l.range = settings.lightRange;
        }
    }

    // [2026-12-02] ④ 방 조명 — 환경광(RoomLighting 덮어쓰기) + 방향광 하나. 방향광은 Room3D 레이어만 비추고
    //  범위 · 물체별 조명 개수 제한이 없어서 모듈(책장 · 창) 경계마다 밝기가 끊기지 않는다
    void ApplyRoom()
    {
        Settings s = settings;
        if (!roomReady)
        {
            roomReady = true;
            roomLight = GetComponentInParent<RoomLighting>();
            if (roomLight != null) roomAmbientOrig = roomLight.ambientColor;
        }
        if (roomLight != null)
        {
            if (s.ambientOn)
            {
                float b = Mathf.Max(0f, s.ambientBoost);
                roomLight.ambientColor = new Color(s.ambientColor.r * b, s.ambientColor.g * b, s.ambientColor.b * b, 1f);
            }
            else roomLight.ambientColor = roomAmbientOrig;
        }
        if (fillLight != null)
        {
            fillLight.enabled = s.fillOn;
            fillLight.intensity = s.fillIntensity;
            fillLight.color = s.fillColor;
            fillLight.transform.rotation = Quaternion.Euler(s.fillPitch, s.fillYaw, 0f);
        }
    }

    // ═════════════════════════ ① 헤일로 ═════════════════════════

    void EnsureQuad()
    {
        if (quad != null) return;
        quad = new Mesh { name = "LanternHalo Quad (자동 생성)", hideFlags = HideFlags.HideAndDontSave };
        quad.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f) };
        quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        quad.bounds = new Bounds(Vector3.zero, new Vector3(2f, 2f, 2f));
    }

    void DrawHalos()
    {
        Settings s = settings;
        if (!s.haloOn || haloMaterial == null || lanterns == null) return;
        EnsureQuad();
        if (mpb == null) mpb = new MaterialPropertyBlock();

        // 네모 반쪽 크기: 링 바깥 번짐 끝까지 + 가장자리에서 사라지는 여유
        float reach = s.ringSize + s.ringWidth * 0.5f * (1f + 2f * s.softOuter);
        float extent = Mathf.Max(reach, s.coreSize * 3.5f, s.ringSize * 1.05f) / 0.8f;

        mpb.SetColor(IdColorInner, s.colorInner);
        mpb.SetColor(IdColorOuter, s.colorOuter);
        mpb.SetColor(IdColorGlow, s.colorGlow);
        mpb.SetFloat(IdRingRadius, s.ringSize);
        mpb.SetFloat(IdRingWidth, s.ringWidth);
        mpb.SetFloat(IdSoftInner, s.softInner);
        mpb.SetFloat(IdSoftOuter, s.softOuter);
        mpb.SetFloat(IdRingIntensity, s.ringIntensity);
        mpb.SetFloat(IdHazeIntensity, s.hazeIntensity);
        mpb.SetFloat(IdCoreSize, s.coreSize);
        mpb.SetFloat(IdCoreIntensity, s.coreIntensity);
        mpb.SetFloat(IdExtent, extent);
        mpb.SetFloat(IdCamPush, s.camPush);

        for (int i = 0; i < lanterns.Length; i++)
        {
            Lantern L = lanterns[i];
            if (L == null || L.glass == null || !L.glass.gameObject.activeInHierarchy) continue;
            Vector3 c = L.glass.position + Vector3.up * s.haloHeight;
            Matrix4x4 m = Matrix4x4.TRS(c, Quaternion.identity, Vector3.one * (extent * 1.5f));   // 크기는 컬링용 (셰이더는 위치만 씀)
            Graphics.DrawMesh(quad, m, haloMaterial, L.glass.gameObject.layer, null, 0, mpb, false, false, false);
        }
    }

    // ═════════════════════════ 값 복사 · 붙여넣기 · 기본값 ═════════════════════════

    [ContextMenu("현재 값을 클립보드에 복사 (JSON)")]
    void CopyJson()
    {
        GUIUtility.systemCopyBuffer = JsonUtility.ToJson(settings, true);
        Debug.Log("[ShopLanternFx] 현재 값을 클립보드에 복사했습니다. 플레이를 끈 뒤 컴포넌트 우클릭 → '클립보드의 JSON 값을 붙여넣기' 로 되돌릴 수 있습니다.");
    }

    [ContextMenu("클립보드의 JSON 값을 붙여넣기")]
    void PasteJson()
    {
        string txt = GUIUtility.systemCopyBuffer;
        int i = txt != null ? txt.IndexOf('{') : -1;
        if (i < 0) { Debug.LogWarning("[ShopLanternFx] 클립보드에 JSON 값이 없습니다."); return; }
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "랜턴 값 붙여넣기");
#endif
        JsonUtility.FromJsonOverwrite(txt.Substring(i), settings);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("전부 기본값으로")]
    void ResetAllDefaults()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "랜턴 기본값");
#endif
        settings = new Settings();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    void ResetTabDefaults(int tab)
    {
        var d = new Settings();
        if (tab == 0) settings.CopyHaloFrom(d);
        else if (tab == 1) settings.CopySwayFrom(d);
        else if (tab == 2) settings.CopyLightFrom(d);
        else settings.CopyRoomFrom(d);   // [2026-12-02]
    }

    // ═════════════════════════ 조절 패널 (F6) ═════════════════════════

    void OnGUI_Removed()   // [2026-12-03] 조절 창 제거 — 이름을 바꿔 유니티가 더는 부르지 않음
    {
        if (!Application.isPlaying || SkipPreviewCopyDuringPlay()) return;
        if (!Application.isEditor && !Debug.isDebugBuild) return;

        float sc = Mathf.Clamp(panelScale * Screen.height / 1080f, 0.7f, 2.5f);
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));
        float sw = Screen.width / sc;

        const float W = 380f;
        if (!panelOpen)
        {
            if (GUI.Button(new Rect(8f, 8f, 104f, 24f), "랜턴 ▶ " + panelKey)) panelOpen = true;   // 왼쪽 위 (오른쪽 위는 건너뛰기 · 구역 스캔 · 다른 패널 버튼이 쓰는 자리)
            GUI.matrix = old;
            return;
        }

        // 오른쪽 위 구역 스캔(미니맵) 아래에 열고, 뒤가 비쳐 보이지 않게 배경을 진하게 깖
        const float top = 290f;
        float h = Mathf.Clamp(Screen.height / sc - top - 8f, 260f, 700f);
        Rect r = new Rect(sw - W - 8f, top, W, h);
        if (panelBg == null)
        {
            panelBg = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            panelBg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.96f));
            panelBg.Apply();
        }
        GUI.DrawTexture(r, panelBg);
        GUI.Box(r, "랜턴 · 방 조명   " + panelKey + " = 닫기");   // [2026-12-02]
        GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 26f, r.width - 16f, r.height - 32f));
        panelTab = GUILayout.SelectionGrid(panelTab, TabNames, 4);   // [2026-12-02] 탭 4개
        panelScroll = GUILayout.BeginScrollView(panelScroll, GUILayout.ExpandHeight(true));
        switch (panelTab)
        {
            case 0: PanelHalo(); break;
            case 1: PanelSway(); break;
            case 2: PanelLight(); break;
            default: PanelRoom(); break;   // [2026-12-02]
        }
        GUILayout.Space(6f);
        GUILayout.Label("값은 플레이를 끄면 사라집니다. 마음에 드는 값은 아래 '값 복사(JSON)' 으로 복사해 두세요.");
        GUILayout.EndScrollView();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("이 탭 기본값으로")) ResetTabDefaults(panelTab);
        if (GUILayout.Button("전부 기본값으로")) settings = new Settings();
        if (GUILayout.Button("값 복사(JSON)")) CopyJson();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        GUI.matrix = old;
    }

    void PanelHalo()
    {
        Settings s = settings;
        s.haloOn = GUILayout.Toggle(s.haloOn, "헤일로 켜기");
        GUILayout.Label("— 링 —");
        s.ringSize = Sl("링 크기 (반지름)", s.ringSize, 0.3f, 6f);
        s.ringWidth = Sl("링 두께", s.ringWidth, 0.05f, 3f);
        s.softOuter = Sl("바깥 경계 부드러움", s.softOuter, 0f, 1f);
        s.softInner = Sl("안쪽 경계 부드러움", s.softInner, 0f, 1f);
        s.ringIntensity = Sl("링 세기", s.ringIntensity, 0f, 2f);
        GUILayout.Space(4f);
        GUILayout.Label("— 번짐 —");
        s.hazeIntensity = Sl("안쪽 번짐 세기", s.hazeIntensity, 0f, 1f);
        s.coreSize = Sl("중심 빛번짐 크기", s.coreSize, 0.05f, 2f);
        s.coreIntensity = Sl("중심 빛번짐 세기", s.coreIntensity, 0f, 2f);
        GUILayout.Space(4f);
        GUILayout.Label("— 색 · 위치 —");
        s.colorInner = ColSl("링 안쪽 색", s.colorInner);
        s.colorOuter = ColSl("링 바깥쪽 색", s.colorOuter);
        s.colorGlow = ColSl("번짐 색", s.colorGlow);
        s.camPush = Sl("카메라 쪽으로 당기기", s.camPush, 0f, 3f);
        s.haloHeight = Sl("헤일로 높이 보정", s.haloHeight, -1f, 1f);
    }

    void PanelSway()
    {
        Settings s = settings;
        s.swayOn = GUILayout.Toggle(s.swayOn, "흔들림 켜기");
        s.swaySpeed = Sl("흔들림 속도 (초당 왕복)", s.swaySpeed, 0f, 2f);
        s.swayStrength = Sl("흔들림 세기 (각도 °)", s.swayStrength, 0f, 15f);
        s.swayIrregular = Sl("불규칙함", s.swayIrregular, 0f, 1f);
        s.swayDepth = Sl("앞뒤로 도는 정도", s.swayDepth, 0f, 1f);
        GUILayout.Space(4f);
        GUILayout.Label("맨 위 체인 한 개와 벽 고정대는 그대로, 그 아래 체인 · 유리 몸통 · 조명 · 헤일로가 같이 흔들립니다.");
    }

    void PanelLight()
    {
        Settings s = settings;
        s.driveLights = GUILayout.Toggle(s.driveLights, "랜턴 조명 값 덮어쓰기");
        s.lightIntensity = Sl("조명 세기", s.lightIntensity, 0f, 6f);
        s.lightRange = Sl("조명 범위", s.lightRange, 2f, 30f);
    }

    // [2026-12-02] ④ 방 조명 탭
    void PanelRoom()
    {
        Settings s = settings;
        GUILayout.Label("— 환경광 (방 전체 바탕 밝기) —");
        s.ambientOn = GUILayout.Toggle(s.ambientOn, "환경광 덮어쓰기");
        s.ambientColor = ColSl("환경광 색", s.ambientColor);
        s.ambientBoost = Sl("환경광 배율", s.ambientBoost, 0f, 3f);
        if (roomLight == null) GUILayout.Label("※ 방 루트에 RoomLighting 이 없어서 환경광은 적용되지 않습니다.");
        GUILayout.Space(4f);
        GUILayout.Label("— 전체 조명 (은은한 방향광, 3D 모델만) —");
        s.fillOn = GUILayout.Toggle(s.fillOn, "전체 조명 켜기");
        s.fillIntensity = Sl("전체 조명 세기", s.fillIntensity, 0f, 3f);
        s.fillColor = ColSl("전체 조명 색", s.fillColor);
        s.fillPitch = Sl("빛 내려오는 각도 (°)", s.fillPitch, -10f, 80f);
        s.fillYaw = Sl("빛 좌우 각도 (°)", s.fillYaw, -60f, 60f);
        if (fillLight == null) GUILayout.Label("※ Fill Light 칸이 비어 있어서 전체 조명은 적용되지 않습니다.");
    }

    static float Sl(string label, float v, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(170f));
        v = GUILayout.HorizontalSlider(v, min, max);
        GUILayout.Label(v.ToString("0.###"), GUILayout.Width(52f));
        GUILayout.EndHorizontal();
        return v;
    }

    static Color ColSl(string label, Color c)
    {
        GUILayout.Label(label);
        GUILayout.BeginHorizontal();
        c.r = GUILayout.HorizontalSlider(c.r, 0f, 1f);
        c.g = GUILayout.HorizontalSlider(c.g, 0f, 1f);
        c.b = GUILayout.HorizontalSlider(c.b, 0f, 1f);
        GUILayout.EndHorizontal();
        return c;
    }
}
