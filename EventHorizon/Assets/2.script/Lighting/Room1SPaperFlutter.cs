using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-11-28] Stage 1, Room 06 (bindery) - paper blown by the wind.
/// At runtime, automatically creates sheets of paper (curved grid quads) around the screen and blows them around. The paper is not saved.
/// - Amount: number of sheets floating around the screen at once (front = same plane as the character, back = background depth)
/// - Size: paper width (world units, character height ~ 2.5)
/// - Bend: how much the paper is curled / Ripple: how much the surface undulates and how fast
/// Changing this component's values during play is applied immediately. To keep values you like, right-click the component -> Copy Component,
/// then after stopping play, use Paste Component Values to save them.
/// Positions are based on the camera view, so the number of sheets on screen is the same wherever this object is.
/// </summary>
[DisallowMultipleComponent]
public class Room1SPaperFlutter : MonoBehaviour
{
    [Header("Paper material (assigned automatically - shader EventHorizon/Room1S/MoodPaper)")]
    public Material paperMaterial;
    [HideInInspector] public int presetVersion;   // Marks whether the editor tool (Room1SMoodBuilder) has applied the defaults once - hand-tuned values are not overwritten while this value matches

    [Header("Amount")]
    [Tooltip("Number of front sheets (same plane as the character) floating near the screen at once")]
    [Range(0, 60)] public int frontAmount = 4;
    [Tooltip("Number of back sheets (background depth)")]
    [Range(0, 60)] public int farAmount = 4;

    [Header("Size")]
    [Tooltip("Paper width (min, max). World units at the front (character height ~ 2.5). Random per sheet between the two values")]
    public Vector2 size = new Vector2(0.34f, 0.5f);
    [Tooltip("Height / width ratio (A4 ~ 1.41)")]
    [Range(1f, 1.8f)] public float aspect = 1.38f;
    [Tooltip("How many times larger the back sheets appear compared to the front ones")]
    [Range(0.3f, 1.5f)] public float farSizeScale = 0.8f;

    [Header("Bend / Ripple")]
    [Tooltip("How much the paper is curled (0 = flat paper)")]
    [Range(0f, 2f)] public float bend = 0.8f;
    [Tooltip("Size of the ripples on the paper surface (0 = no rippling)")]
    [Range(0f, 2f)] public float ripple = 0.9f;
    [Tooltip("Ripple speed")]
    [Range(0f, 4f)] public float rippleSpeed = 1.4f;

    [Header("Motion")]
    [Tooltip("Speed flowing to the right (min, max)")]
    public Vector2 windX = new Vector2(0.3f, 1.2f);
    [Tooltip("Vertical speed (min, max). Negative = downward")]
    public Vector2 fallY = new Vector2(-0.45f, 0.05f);
    [Tooltip("Strength of the sway in the wind")]
    [Range(0f, 3f)] public float sway = 0.9f;
    [Tooltip("Speed multiplier for the flipping spin (0 = no spin)")]
    [Range(0f, 3f)] public float tumble = 0.75f;
    [Tooltip("How long (seconds) a single sheet flies around")]
    public Vector2 life = new Vector2(9f, 14f);

    [Header("Color")]
    public Color paperColor = new Color(0.9f, 0.86f, 0.74f, 1f);
    public Color paperColor2 = new Color(0.78f, 0.74f, 0.62f, 1f);
    public Color inkColor = new Color(0.27f, 0.25f, 0.23f, 1f);
    [Tooltip("Overall brightness multiplier")]
    [Range(0.2f, 1.5f)] public float brightness = 1f;

    [Header("Drawing")]
    [Tooltip("Sorting value for front sheets (greater than the player's 4000 = passes in front of the character)")]
    public int frontSortingOrder = 4300;
    [Tooltip("Depth range of the back sheets (z relative to this object)")]
    public Vector2 farDepth = new Vector2(-5f, 45f);
    // [2026-11-28] The 3D camera has a narrow field of view and sits close to the paper (z=-10), so paper created around depth -5 was right in front of the camera and looked large and distorted
    [Tooltip("Keeps back sheets from coming closer than this to the 3D camera (the smaller the value, the closer they come and the larger they look)")]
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
        holder = new GameObject("Paper (auto-generated)").transform;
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
        float dt = Time.deltaTime;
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

    // ───────────────────────────────────────────── Finding the camera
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

    // ───────────────────────────────────────────── Mesh / material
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

    // Grid quad with width 1 and height asp (vertices are bent by the shader). Front face = -z side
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
        m.bounds = new Bounds(Vector3.zero, new Vector3(1.8f, asp + 0.8f, 1.2f));   // generous margin because the shader bends it
        m.UploadMeshData(false);
        return m;
    }

    // ───────────────────────────────────────────── Matching the count / motion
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
        var go = new GameObject(isFar ? "Far Paper" : "Paper");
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
        Initial,    // First time / when the amount is increased: anywhere on screen, as if already flying
        Anywhere,   // When a sheet's life ended: respawn anywhere on screen (keeps the number of sheets on screen constant)
        Edge        // When it left the screen: from the edge the wind comes from (left / top)
    }

    // Place one sheet of paper at the spot where it will be blown from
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
                // Convert the depth range to camera distance, then cut off the part that is too close (below minCameraDistance)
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
                // So it looks a similar size on screen regardless of depth (relative to the front screen height)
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
        float t = Time.time;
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
            // [2026-11-28] Back sheets that became too close because the camera moved or values changed are re-spawned
            if (isFar && vp.z < minCameraDistance * 0.85f) Respawn(s, true, SpawnMode.Anywhere);
            else if (s.age >= s.life) Respawn(s, isFar, SpawnMode.Anywhere);
            else if (vp.z <= 0f || vp.x > 1.2f || vp.x < -0.25f || vp.y < -0.25f || vp.y > 1.3f) Respawn(s, isFar, SpawnMode.Edge);
        }
    }
}
