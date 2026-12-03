using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-11-28] 1스테이지 06 제본실 — 바람에 날리는 종이.
/// 실행할 때 종이(굴곡 있는 격자 판)를 화면 주변에 자동으로 만들어 날린다. 종이는 저장되지 않는다.
/// - 양: 화면 주변에 동시에 떠 있는 종이 수 (앞쪽 = 캐릭터와 같은 면, 뒤쪽 = 배경 깊이)
/// - 크기: 종이 가로 길이 (월드 단위, 캐릭터 키 ≈ 2.5)
/// - 굴곡(bend): 종이가 휘어 말린 정도 / 일렁임(ripple): 표면이 물결치는 정도 · 빠르기
/// 재생 중에 이 컴포넌트의 값을 바꾸면 바로 반영된다. 마음에 드는 값은 컴포넌트 우클릭 → Copy Component 로 복사해 두었다가,
/// 재생을 멈춘 뒤 Paste Component Values 로 붙이면 저장된다.
/// 위치는 카메라 화면을 기준으로 잡으므로, 어디에 있든 화면 안의 종이 수는 같다.
/// </summary>
[DisallowMultipleComponent]
public class Room1SPaperFlutter : MonoBehaviour
{
    [Header("종이 재질 (자동으로 들어감 — 셰이더 EventHorizon/Room1S/MoodPaper)")]
    public Material paperMaterial;
    [HideInInspector] public int presetVersion;   // 에디터 도구(Room1SMoodBuilder)가 기본값을 한 번만 넣었는지 표시 — 직접 고친 값은 이 값이 같으면 덮어쓰지 않음

    [Header("양")]
    [Tooltip("앞쪽(캐릭터와 같은 면) 종이 수. 화면 근처에 동시에 떠 있는 수")]
    [Range(0, 60)] public int frontAmount = 4;
    [Tooltip("뒤쪽(배경 깊이) 종이 수")]
    [Range(0, 60)] public int farAmount = 4;

    [Header("크기")]
    [Tooltip("종이 가로 길이 (최소, 최대). 앞쪽 기준 월드 단위 (캐릭터 키 ≈ 2.5). 두 값 사이에서 장마다 무작위")]
    public Vector2 size = new Vector2(0.34f, 0.5f);
    [Tooltip("세로 / 가로 비율 (A4 ≈ 1.41)")]
    [Range(1f, 1.8f)] public float aspect = 1.38f;
    [Tooltip("뒤쪽 종이는 앞쪽의 몇 배 크기로 보일지")]
    [Range(0.3f, 1.5f)] public float farSizeScale = 0.8f;

    [Header("굴곡 · 일렁임")]
    [Tooltip("종이가 휘어 말린 정도 (0 = 판판한 종이)")]
    [Range(0f, 2f)] public float bend = 0.8f;
    [Tooltip("종이 표면이 물결치며 일렁이는 크기 (0 = 안 일렁임)")]
    [Range(0f, 2f)] public float ripple = 0.9f;
    [Tooltip("일렁이는 빠르기")]
    [Range(0f, 4f)] public float rippleSpeed = 1.4f;

    [Header("움직임")]
    [Tooltip("오른쪽으로 흐르는 속도 (최소, 최대)")]
    public Vector2 windX = new Vector2(0.3f, 1.2f);
    [Tooltip("위아래 속도 (최소, 최대). 음수 = 아래로")]
    public Vector2 fallY = new Vector2(-0.45f, 0.05f);
    [Tooltip("바람에 흔들리는 세기")]
    [Range(0f, 3f)] public float sway = 0.9f;
    [Tooltip("뒤집히며 도는 빠르기 배율 (0 = 안 돎)")]
    [Range(0f, 3f)] public float tumble = 0.75f;
    [Tooltip("한 장이 날아다니는 시간 (초)")]
    public Vector2 life = new Vector2(9f, 14f);

    [Header("색")]
    public Color paperColor = new Color(0.9f, 0.86f, 0.74f, 1f);
    public Color paperColor2 = new Color(0.78f, 0.74f, 0.62f, 1f);
    public Color inkColor = new Color(0.27f, 0.25f, 0.23f, 1f);
    [Tooltip("전체 밝기 배율")]
    [Range(0.2f, 1.5f)] public float brightness = 1f;

    [Header("그리기")]
    [Tooltip("앞쪽 종이 정렬 값 (플레이어 4000 보다 크면 캐릭터 앞을 지나감)")]
    public int frontSortingOrder = 4300;
    [Tooltip("뒤쪽 종이의 깊이 범위 (이 오브젝트 기준 z)")]
    public Vector2 farDepth = new Vector2(-5f, 45f);
    // [2026-11-28] 3D 카메라는 시야각이 좁고 종이 가까이(z=-10)에 있어서, 깊이 -5 쪽에 생긴 종이는 카메라 코앞이라 크고 일그러져 보였음
    [Tooltip("뒤쪽 종이가 3D 카메라에서 이보다 가까이 오지 않게 함 (값이 작을수록 가까이 와서 크게 보임)")]
    [Min(0f)] public float minCameraDistance = 26f;

    class Sheet
    {
        public Transform tr;
        public MeshRenderer mr;
        public MaterialPropertyBlock mpb;
        public Vector3 vel, spin, euler;
        public float seed, age, life, k, noiseA, noiseB;
    }

    static readonly int SeedId = Shader.PropertyToID("_Seed");
    static readonly int FadeId = Shader.PropertyToID("_Fade");

    readonly List<Sheet> front = new List<Sheet>();
    readonly List<Sheet> far = new List<Sheet>();
    Transform holder;
    Mesh mesh;
    float meshAspect = -1f;
    Material matFront, matFar;
    Camera cam2D, cam3D;
    readonly Camera[] camBuf = new Camera[16];
    float camTimer;
    float flutterT;
    int layerDefault, layerRoom3D;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        layerDefault = 0;
        layerRoom3D = LayerMask.NameToLayer("Room3D");
        if (layerRoom3D < 0) layerRoom3D = 0;
        holder = new GameObject("종이 (자동 생성)").transform;
        holder.gameObject.hideFlags = HideFlags.DontSave;
        holder.SetParent(transform, false);
        camTimer = 0f;
    }

    void OnDisable()
    {
        Cleanup();
    }

    void OnDestroy()
    {
        Cleanup();
    }

    void Cleanup()
    {
        front.Clear();
        far.Clear();
        if (holder != null) Destroy(holder.gameObject);
        holder = null;
        if (mesh != null) Destroy(mesh);
        if (matFront != null) Destroy(matFront);
        if (matFar != null) Destroy(matFar);
        mesh = null; matFront = null; matFar = null; meshAspect = -1f;
    }

    void Update()
    {
        if (!Application.isPlaying || holder == null || paperMaterial == null) return;
        float dt = PauseClock.Dt;   // [2026-12-03] 제로포인트 동안 멈춤
        if (dt <= 0f) return;

        camTimer -= dt;
        if (camTimer <= 0f || cam2D == null || cam3D == null) { FindCameras(); camTimer = 1f; }

        EnsureAssets();
        flutterT += dt * rippleSpeed;
        ApplyMaterial(matFront, 8f);
        ApplyMaterial(matFar, 4f);

        Adjust(front, frontAmount, false);
        Adjust(far, farAmount, true);
        Step(front, false, dt);
        Step(far, true, dt);
    }

    // ───────────────────────────────────────────── 카메라 찾기
    void FindCameras()
    {
        int n = Camera.GetAllCameras(camBuf);
        Camera main = Camera.main;
        Camera best2D = null, best3D = null;
        int maskRoom3D = 1 << layerRoom3D;
        for (int i = 0; i < n; i++)
        {
            Camera c = camBuf[i];
            if (c == null || !c.enabled || c.targetTexture != null) continue;
            if (c.orthographic)
            {
                if ((c.cullingMask & 1) == 0) continue;
                if (best2D == null || (main != null && c.transform.IsChildOf(main.transform))) best2D = c;
            }
            else
            {
                if ((c.cullingMask & maskRoom3D) == 0) continue;
                if (best3D == null || c == main) best3D = c;
            }
        }
        cam2D = best2D;
        cam3D = best3D;
    }

    // ───────────────────────────────────────────── 메시 · 재질
    void EnsureAssets()
    {
        if (mesh == null || !Mathf.Approximately(meshAspect, aspect))
        {
            if (mesh != null) Destroy(mesh);
            mesh = BuildMesh(aspect);
            meshAspect = aspect;
            for (int i = 0; i < front.Count; i++) front[i].tr.GetComponent<MeshFilter>().sharedMesh = mesh;
            for (int i = 0; i < far.Count; i++) far[i].tr.GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        if (matFront == null) { matFront = new Material(paperMaterial); matFront.name = "Paper(front)"; matFront.renderQueue = 3000; }
        if (matFar == null) { matFar = new Material(paperMaterial); matFar.name = "Paper(far)"; matFar.renderQueue = 3000; }
    }

    void ApplyMaterial(Material m, float ztest)
    {
        if (m == null) return;
        m.SetColor("_Color", paperColor);
        m.SetColor("_Color2", paperColor2);
        m.SetColor("_Ink", inkColor);
        m.SetFloat("_Bend", bend);
        m.SetFloat("_Ripple", ripple);
        m.SetFloat("_FlutterTime", flutterT);
        m.SetFloat("_Aspect", aspect);
        m.SetFloat("_Boost", brightness);
        m.SetFloat("_ZTest", ztest);
    }

    // 가로 1, 세로 asp 인 격자 판 (정점은 셰이더가 구부림). 앞면 = -z 쪽
    static Mesh BuildMesh(float asp)
    {
        const int cx = 9, cy = 12;
        var verts = new Vector3[(cx + 1) * (cy + 1)];
        var uvs = new Vector2[verts.Length];
        var tris = new int[cx * cy * 6];
        for (int j = 0; j <= cy; j++)
            for (int i = 0; i <= cx; i++)
            {
                int id = j * (cx + 1) + i;
                float u = (float)i / cx, v = (float)j / cy;
                verts[id] = new Vector3(u - 0.5f, (v - 0.5f) * asp, 0f);
                uvs[id] = new Vector2(u, v);
            }
        int t = 0;
        for (int j = 0; j < cy; j++)
            for (int i = 0; i < cx; i++)
            {
                int v0 = j * (cx + 1) + i, v1 = v0 + 1, v2 = v0 + cx + 1, v3 = v2 + 1;
                tris[t++] = v0; tris[t++] = v2; tris[t++] = v1;
                tris[t++] = v2; tris[t++] = v3; tris[t++] = v1;
            }
        var m = new Mesh { name = "PaperGrid" };
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.bounds = new Bounds(Vector3.zero, new Vector3(1.8f, asp + 0.8f, 1.2f));   // 셰이더가 구부리므로 여유 있게
        m.UploadMeshData(false);
        return m;
    }

    // ───────────────────────────────────────────── 장 수 맞추기 · 움직임
    void Adjust(List<Sheet> list, int target, bool isFar)
    {
        Camera cam = isFar ? cam3D : cam2D;
        if (cam == null) return;
        while (list.Count < target) list.Add(NewSheet(isFar));
        while (list.Count > target)
        {
            Sheet s = list[list.Count - 1];
            if (s.tr != null) Destroy(s.tr.gameObject);
            list.RemoveAt(list.Count - 1);
        }
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].tr == null) { list[i] = NewSheet(isFar); }
        }
    }

    Sheet NewSheet(bool isFar)
    {
        var go = new GameObject(isFar ? "먼 종이" : "종이");
        go.hideFlags = HideFlags.DontSave;
        go.layer = isFar ? layerRoom3D : layerDefault;
        go.transform.SetParent(holder, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = isFar ? matFar : matFront;
        mr.sortingOrder = isFar ? 0 : frontSortingOrder;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        var s = new Sheet { tr = go.transform, mr = mr, mpb = new MaterialPropertyBlock() };
        Respawn(s, isFar, SpawnMode.Initial);
        return s;
    }

    enum SpawnMode
    {
        Initial,    // 처음 / 양을 늘렸을 때: 화면 어디든, 이미 날던 중인 것처럼
        Anywhere,   // 수명이 다해 사라졌을 때: 화면 어디든 새로 (화면 속 종이 수가 일정하게 유지됨)
        Edge        // 화면 밖으로 나갔을 때: 바람이 불어오는 쪽(왼쪽 · 위쪽) 가장자리에서
    }

    // 종이 한 장을 새로 날릴 자리에 놓는다
    void Respawn(Sheet s, bool isFar, SpawnMode mode)
    {
        Camera cam = isFar ? cam3D : cam2D;
        float vx, vy;
        if (mode != SpawnMode.Edge) { vx = Random.Range(-0.03f, 1.03f); vy = Random.Range(-0.03f, 1.03f); }
        else if (Random.value < 0.6f) { vx = Random.Range(-0.14f, -0.03f); vy = Random.Range(0.0f, 1.1f); }
        else { vx = Random.Range(-0.1f, 1.0f); vy = Random.Range(1.03f, 1.16f); }

        float baseW = Random.Range(size.x, Mathf.Max(size.x, size.y));
        float k = 1f;
        Vector3 pos;
        if (cam != null)
        {
            Transform ct = cam.transform;
            float fz = Mathf.Abs(ct.forward.z) < 0.05f ? 1f : ct.forward.z;
            float d;
            if (isFar)
            {
                // 깊이 범위를 카메라 거리로 바꾼 뒤, 너무 가까운 쪽(minCameraDistance 미만)은 잘라냄
                float zA = transform.position.z + farDepth.x;
                float zB = transform.position.z + Mathf.Max(farDepth.x, farDepth.y);
                float dA = Mathf.Max(minCameraDistance, (zA - ct.position.z) / fz);
                float dB = Mathf.Max(dA + 1f, (zB - ct.position.z) / fz);
                d = Mathf.Max(0.5f, Random.Range(dA, dB));
            }
            else d = Mathf.Max(0.5f, (transform.position.z - ct.position.z) / fz);
            pos = cam.ViewportToWorldPoint(new Vector3(vx, vy, d));
            if (isFar && cam2D != null && cam3D != null)
            {
                // 깊이에 상관없이 화면에서 비슷한 크기로 보이도록 (앞쪽 기준 화면 높이 대비)
                float h3 = 2f * d * Mathf.Tan(cam3D.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float h2 = 2f * Mathf.Max(0.1f, cam2D.orthographicSize);
                k = h3 / h2;
            }
        }
        else pos = transform.position + new Vector3((vx - 0.5f) * 30f, (vy - 0.5f) * 17f, 0f);

        float w = baseW * (isFar ? farSizeScale : 1f) * k;
        s.k = k;
        s.tr.position = pos;
        s.tr.localScale = Vector3.one * w;
        s.seed = Random.value;
        s.life = Random.Range(life.x, Mathf.Max(life.x, life.y));
        s.age = mode == SpawnMode.Initial ? Random.Range(0f, s.life * 0.7f) : 0f;
        s.vel = new Vector3(Random.Range(windX.x, windX.y), Random.Range(fallY.x, fallY.y), 0f);
        s.spin = new Vector3(Random.Range(-125f, 125f), Random.Range(-150f, 150f), Random.Range(-70f, 70f));
        s.euler = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f);
        s.noiseA = Random.value * 100f; s.noiseB = Random.value * 100f;
        s.tr.rotation = Quaternion.Euler(s.euler);
        s.mpb.SetFloat(SeedId, s.seed);
        s.mpb.SetFloat(FadeId, 0f);
        s.mr.SetPropertyBlock(s.mpb);
    }

    void Step(List<Sheet> list, bool isFar, float dt)
    {
        Camera cam = isFar ? cam3D : cam2D;
        if (cam == null) return;
        float t = PauseClock.Time;
        for (int i = 0; i < list.Count; i++)
        {
            Sheet s = list[i];
            if (s.tr == null) continue;
            s.age += dt;
            Vector3 w = new Vector3(Mathf.PerlinNoise(s.noiseA, t * 0.22f) - 0.5f, Mathf.PerlinNoise(s.noiseB, t * 0.27f) - 0.5f, 0f) * (2f * sway);
            s.tr.position += (s.vel + w) * (dt * s.k);
            s.euler += s.spin * (dt * tumble);
            s.tr.rotation = Quaternion.Euler(s.euler);

            float fadeIn = Mathf.Clamp01(s.age / (s.life * 0.08f));
            float fadeOut = Mathf.Clamp01((s.life - s.age) / (s.life * 0.12f));
            s.mpb.SetFloat(SeedId, s.seed);
            s.mpb.SetFloat(FadeId, Mathf.Min(fadeIn, fadeOut));
            s.mr.SetPropertyBlock(s.mpb);

            Vector3 vp = cam.WorldToViewportPoint(s.tr.position);
            // [2026-11-28] 카메라가 움직이거나 값이 바뀌어 너무 가까워진 뒤쪽 종이는 새로 날림
            if (isFar && vp.z < minCameraDistance * 0.85f) Respawn(s, true, SpawnMode.Anywhere);
            else if (s.age >= s.life) Respawn(s, isFar, SpawnMode.Anywhere);
            else if (vp.z <= 0f || vp.x > 1.2f || vp.x < -0.25f || vp.y < -0.25f || vp.y > 1.3f) Respawn(s, isFar, SpawnMode.Edge);
        }
    }
}
