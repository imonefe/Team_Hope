using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-11-29 added · revised the same day] GradRoom_01 gold ring molten effect - molten gold covering the underside of the ring + sparse drips that run down and fall
/// - Reads the center and radius automatically from the ring (GoldRing) renderer size, so it follows even when the ring floats and sways (the ring object itself is not touched)
/// - [revised] The cylinder glow (halo) and auxiliary light were removed. Drips were redone as "fewer, smaller, thinner":
///     · Each drip has its own rest time (idle), and some drips grow but never fall and curl back up (retract) (dropChance)
///     · The stem is wide at the ring side and gets thinner toward the tip, so it looks continuous with the ring's molten layer
/// - The molten material reuses the existing M_MoltenGold and only overrides values (the material file is unchanged). The mesh is built at run time and drawn with Graphics.DrawMesh -> no mesh is saved in the prefab
/// - Tuning: the Settings in the Inspector, or the F9 panel during play (has "Reset to defaults" and "Copy values (JSON)" buttons like the Weather tab)
///   Copy values you like with "Copy values (JSON)" -> after stopping play, right-click the component -> "Paste JSON values from clipboard"
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class Room1SGoldRingFx : MonoBehaviour
{
    // Mesh layout (constant, because changing it changes the topology)
    const int Sides = 10;
    const int Ring1 = Sides + 1;
    const int MaxDrips = 16;
    const int StemRings = 15;
    const int BulbRings = 10;
    const int RingsPerDrip = StemRings + BulbRings;
    const int DropRings = 11;
    const int FilmSeg = 96;

    // Drip state
    const int PhIdle = -1, PhGrow = 0, PhPinch = 1, PhRebound = 2, PhRetract = 3;

    // ───────────── Target ring ─────────────
    [Header("Target ring (if left empty, found by name under the parent)")]
    public Transform ring;
    public string ringName = "GoldRing";
    [Tooltip("Turn on and enter manually only when the automatic calculation looks wrong (world coordinates)")]
    public bool useManualRing;
    public Vector3 manualCenter;
    public float manualRadius = 22f;
    [Tooltip("Half cross-section thickness relative to the ring's outer radius (0.025 = about 0.55 when the radius is 22)")]
    [Range(0.005f, 0.08f)] public float ringHalfThickRatio = 0.025f;

    [Header("Molten material (existing M_MoltenGold)")]
    public Material moltenMaterial;

    [Header("Tuning panel")]
    public KeyCode panelKey = KeyCode.F9;
    public bool panelOpen;
    public float panelScale = 1f;

    // ───────────── Tunable values (grouped into one block so "Reset to defaults" is possible) ─────────────
    [System.Serializable]
    public class Settings
    {
        [Header("② Molten look")]
        public bool moltenOn = true;
        public Color goldColor = new Color(1f, 0.72f, 0.16f);
        public Color hotColor = new Color(1f, 0.92f, 0.55f);
        public Color crustColor = new Color(0.2f, 0.07f, 0.02f);
        [Range(0f, 10f)] public float moltenGlow = 1.4f;
        [Range(0f, 1f)] public float viscosity = 0.75f;
        [Range(0f, 3f)] public float flowSpeed = 1f;
        [Range(0f, 1f)] public float bulge = 0.35f;
        [Range(0.2f, 5f)] public float patternScale = 1.5f;
        [Range(0f, 1f)] public float gloss = 0.85f;
        [Range(0f, 1f)] public float crustAmount = 0.3f;

        [Header("② Molten covering the underside of the ring")]
        public bool filmOn = true;
        [Tooltip("Degrees (°). -90 = the very bottom of the ring")]
        [Range(-180f, 0f)] public float filmArcCenter = -90f;
        [Tooltip("Degrees (°). Angle spreading left and right from the center")]
        [Range(10f, 100f)] public float filmArcHalf = 58f;
        [Tooltip("Relative to the ring's half cross-section thickness. 1 = same thickness as the ring, larger = covers more thickly")]
        [Range(0.9f, 3f)] public float filmThick = 1.12f;
        [Range(0f, 1.5f)] public float filmDroop = 0.18f;
        [Tooltip("How much the molten layer bulges slightly where a drip starts (0 = flat)")]
        [Range(0f, 2f)] public float rootSwell = 0.7f;

        [Header("② Drips - count · size")]
        [Range(1, MaxDrips)] public int dripCount = 5;
        [Tooltip("Changing this re-rolls drip positions and lengths")]
        public int dripSeed = 3;
        [Tooltip("Length in world units for a ring radius of 22. Scales automatically when the ring size differs")]
        public float minLength = 1.8f;
        public float maxLength = 4.2f;
        [Tooltip("Stem thickness (gets thinner toward the tip)")]
        [Range(0.03f, 0.6f)] public float neckRadius = 0.11f;
        [Tooltip("Size of the bulb forming at the tip of the stem")]
        [Range(0.05f, 1.2f)] public float bulbRadius = 0.22f;
        [Tooltip("Scales the stem, bulb and falling drop all together")]
        [Range(0.3f, 3f)] public float sizeMul = 1f;
        [Tooltip("Scales only the falling drop")]
        [Range(0.3f, 2.5f)] public float dropletScale = 0.8f;

        [Header("② Drips - timing (varies per drip, so it looks natural)")]
        [Tooltip("Average time (seconds) for one drip to grow and fall. Larger = slower and stickier")]
        [Range(1.5f, 30f)] public float growSeconds = 7f;
        [Tooltip("Range of rest time (seconds) before a drip starts its next stem - random within this range for each drip")]
        [Range(0f, 30f)] public float idleMin = 1.5f;
        [Range(0f, 30f)] public float idleMax = 7f;
        [Tooltip("Chance that a grown drip actually breaks off and falls. The rest only stretch halfway and then curl back up")]
        [Range(0f, 1f)] public float dropChance = 0.7f;
        [Tooltip("Time (seconds) the neck thins just before it breaks")]
        [Range(0.1f, 3f)] public float pinchSeconds = 0.7f;
        [Tooltip("Time (seconds) for a drip that does not fall to curl back up")]
        [Range(0.3f, 6f)] public float retractSeconds = 2.2f;
        [Range(2f, 60f)] public float gravity = 18f;
        [Tooltip("Height (world units, for ring radius 22) at which a falling drop disappears. Match it to the top of the altar")]
        [Range(1f, 40f)] public float fallDistance = 8f;

        public void CopyLookFrom(Settings o)
        {
            moltenOn = o.moltenOn; goldColor = o.goldColor; hotColor = o.hotColor; crustColor = o.crustColor;
            moltenGlow = o.moltenGlow; viscosity = o.viscosity; flowSpeed = o.flowSpeed; bulge = o.bulge;
            patternScale = o.patternScale; gloss = o.gloss; crustAmount = o.crustAmount;
        }

        public void CopyFilmFrom(Settings o)
        {
            filmOn = o.filmOn; filmArcCenter = o.filmArcCenter; filmArcHalf = o.filmArcHalf;
            filmThick = o.filmThick; filmDroop = o.filmDroop; rootSwell = o.rootSwell;
        }

        public void CopyDripsFrom(Settings o)
        {
            dripCount = o.dripCount; dripSeed = o.dripSeed; minLength = o.minLength; maxLength = o.maxLength;
            neckRadius = o.neckRadius; bulbRadius = o.bulbRadius; sizeMul = o.sizeMul; dropletScale = o.dropletScale;
            growSeconds = o.growSeconds; idleMin = o.idleMin; idleMax = o.idleMax; dropChance = o.dropChance;
            pinchSeconds = o.pinchSeconds; retractSeconds = o.retractSeconds; gravity = o.gravity; fallDistance = o.fallDistance;
        }
    }

    public Settings settings = new Settings();

    // ───────────── Internal ─────────────
    static readonly int IdGold = Shader.PropertyToID("_GoldColor");
    static readonly int IdHot = Shader.PropertyToID("_HotColor");
    static readonly int IdCrust = Shader.PropertyToID("_CrustColor");
    static readonly int IdGlow = Shader.PropertyToID("_Glow");
    static readonly int IdVisc = Shader.PropertyToID("_Viscosity");
    static readonly int IdSpeed = Shader.PropertyToID("_FlowSpeed");
    static readonly int IdCrustAmt = Shader.PropertyToID("_CrustAmount");
    static readonly int IdPattern = Shader.PropertyToID("_PatternScale");
    static readonly int IdBulge = Shader.PropertyToID("_Bulge");
    static readonly int IdGloss = Shader.PropertyToID("_Gloss");
    static readonly int IdSeed = Shader.PropertyToID("_Seed");

    class Drip
    {
        public float theta;             // degrees
        public float len0, lenMax, tg, t, tIdle, bulbMul;
        public bool willDrop;
        public int phase;
        public float swayPhase;
        public float len, pinch, bulbNow;
        public bool dropOn;
        public float dropX, dropY, dropV, dropFall, dropR;
    }

    readonly Drip[] drips = new Drip[MaxDrips];
    System.Random rng;
    int builtCount = -1, builtSeed = int.MinValue;

    Mesh moltenMesh;
    MaterialPropertyBlock mpbMolten;
    Vector3[] vtx, nrm;
    Vector2[] uv0, uv1;
    readonly float[] cosT = new float[Ring1];
    readonly float[] sinT = new float[Ring1];
    readonly float[] sArr = new float[RingsPerDrip];
    readonly float[] rArr = new float[RingsPerDrip];
    readonly float[] dropR = new float[DropRings];
    readonly float[] dropY = new float[DropRings];
    int filmBase, dripBase, dropBase, totalVerts;

    Renderer[] ringRenderers;
    Transform ringFound;
    float lastReal;
    bool warnedNoRing;

    Vector2 panelScroll;
    int panelTab;
    static Texture2D panelBg;
    static readonly string[] TabNames = { "Molten Shape", "Ring Cover", "Drips" };

    // ═════════════════════════ Lifetime ═════════════════════════

    void OnEnable()
    {
        for (int j = 0; j <= Sides; j++)
        {
            float a = j * (2f * Mathf.PI / Sides);
            cosT[j] = Mathf.Cos(a);
            sinT[j] = Mathf.Sin(a);
        }
        mpbMolten = new MaterialPropertyBlock();
        lastReal = Time.realtimeSinceStartup;
        builtCount = -1;
        ringRenderers = null;
        warnedNoRing = false;
    }

    void OnDisable()
    {
        if (moltenMesh == null) return;
        if (Application.isPlaying) Destroy(moltenMesh); else DestroyImmediate(moltenMesh);
        moltenMesh = null;
    }

    // [2026-11-29] "Play room directly" runs the room opened in Prefab Mode as is, so the copy in the prefab editing view (preview scene)
    //  also runs during play, drawing the molten twice and making the F9 panel touch the wrong one -> the preview-scene copy is skipped during play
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
        try { if (DevKeys.On && false /* [2026-12-03] 조절 창 단축키 제거 */) panelOpen = !panelOpen; }   // [2026-12-01] 제작자 키
        catch { /* In a project that uses only the new Input System, just give up the panel key */ }
    }

    // Read after the ring's sway (Room1SFloat, Update) is finished
    void LateUpdate()
    {
        if (SkipPreviewCopyDuringPlay()) return;
        float now = Time.realtimeSinceStartup;
        float dt = Application.isPlaying ? Mathf.Min(PauseClock.Dt, 0.1f) : Mathf.Clamp(now - lastReal, 0f, 0.05f);
        lastReal = now;
        float time = Application.isPlaying ? PauseClock.Time : now;   // [2026-12-03] 제로포인트 동안 멈춤

        Vector3 c; float R;
        if (!GetRing(out c, out R))
        {
            if (!warnedNoRing) { warnedNoRing = true; Debug.LogWarning("[Room1SGoldRingFx] Could not find the ring '" + ringName + "'. Assign it in the Ring field directly or turn on Use Manual Ring.", this); }
            return;
        }
        int layer = ring != null ? ring.gameObject.layer : (ringFound != null ? ringFound.gameObject.layer : gameObject.layer);

        if (settings.moltenOn) DrawMolten(c, R, layer, time, dt);
    }

    // ═════════════════════════ Finding the ring ═════════════════════════

    bool GetRing(out Vector3 c, out float R)
    {
        c = transform.position; R = manualRadius;
        if (useManualRing) { c = manualCenter; R = Mathf.Max(0.5f, manualRadius); return true; }

        Transform t = ring != null ? ring : ringFound;
        if (t == null)
        {
            if (warnedNoRing && (Time.frameCount % 60) != 0) return false;   // If not found, only search again once per second
            Transform root = transform.parent != null ? transform.parent : transform.root;
            ringFound = FindByName(root, ringName);
            t = ringFound;
            ringRenderers = null;
        }
        if (t == null) return false;
        if (ringRenderers == null || ringRenderers.Length == 0 || ringRenderers[0] == null)
            ringRenderers = t.GetComponentsInChildren<Renderer>(true);
        if (ringRenderers.Length == 0) return false;

        Bounds b = ringRenderers[0].bounds;
        for (int i = 1; i < ringRenderers.Length; i++) if (ringRenderers[i] != null) b.Encapsulate(ringRenderers[i].bounds);
        c = b.center;
        R = Mathf.Max(0.5f, b.extents.y);
        return true;
    }

    static Transform FindByName(Transform root, string n)
    {
        if (root == null) return null;
        if (root.name == n) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform r = FindByName(root.GetChild(i), n);
            if (r != null) return r;
        }
        return null;
    }

    // ═════════════════════════ ② Molten ═════════════════════════

    void EnsureMoltenMesh()
    {
        if (moltenMesh != null) return;

        filmBase = 0;
        dripBase = (FilmSeg + 1) * Ring1;
        dropBase = dripBase + MaxDrips * RingsPerDrip * Ring1;
        totalVerts = dropBase + MaxDrips * DropRings * Ring1;
        vtx = new Vector3[totalVerts];
        nrm = new Vector3[totalVerts];
        uv0 = new Vector2[totalVerts];
        uv1 = new Vector2[totalVerts];

        var tris = new List<int>(totalVerts * 6);
        AddTubeTris(tris, filmBase, FilmSeg + 1);
        for (int d = 0; d < MaxDrips; d++) AddTubeTris(tris, dripBase + d * RingsPerDrip * Ring1, RingsPerDrip);
        for (int d = 0; d < MaxDrips; d++) AddTubeTris(tris, dropBase + d * DropRings * Ring1, DropRings);

        moltenMesh = new Mesh { name = "GoldRing Molten (auto-generated)", hideFlags = HideFlags.HideAndDontSave };
        moltenMesh.indexFormat = totalVerts > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        moltenMesh.MarkDynamic();
        moltenMesh.vertices = vtx;
        moltenMesh.normals = nrm;
        moltenMesh.uv = uv0;
        moltenMesh.uv2 = uv1;
        moltenMesh.SetTriangles(tris, 0);
    }

    // Winding order so the outside becomes the front face (a0, a1, c0) (c0, a1, c1)
    static void AddTubeTris(List<int> tris, int baseIdx, int rings)
    {
        for (int r = 0; r < rings - 1; r++)
        {
            for (int j = 0; j < Sides; j++)
            {
                int a0 = baseIdx + r * Ring1 + j, a1 = a0 + 1, c0 = a0 + Ring1, c1 = c0 + 1;
                tris.Add(a0); tris.Add(a1); tris.Add(c0);
                tris.Add(c0); tris.Add(a1); tris.Add(c1);
            }
        }
    }

    void InitDrips(float unit)
    {
        Settings s = settings;
        int n = Mathf.Clamp(s.dripCount, 1, MaxDrips);
        rng = new System.Random(s.dripSeed * 7919 + 17);
        builtCount = s.dripCount;
        builtSeed = s.dripSeed;
        float span = s.filmArcHalf * 0.92f;
        for (int i = 0; i < MaxDrips; i++)
        {
            var d = new Drip();
            float u = (i + 0.5f) / n;
            float jitter = ((float)rng.NextDouble() - 0.5f) * (2f * span / n) * 0.9f;     // Positions are also shaken a lot within their slot
            d.theta = s.filmArcCenter + Mathf.Lerp(-span, span, u) + jitter;
            d.swayPhase = (float)rng.NextDouble() * 6.28f;
            RandomizeCycle(d, unit, true);
            drips[i] = d;
        }
    }

    // Decides the next drip's length · rest time · "whether it falls or not" (at the start each drip begins at a different stage so they do not all move at once)
    void RandomizeCycle(Drip d, float unit, bool first)
    {
        Settings s = settings;
        float rb = s.bulbRadius * s.sizeMul * unit;
        float r1 = (float)rng.NextDouble(), r2 = (float)rng.NextDouble(), r3 = (float)rng.NextDouble(), r4 = (float)rng.NextDouble(), r5 = (float)rng.NextDouble();

        d.willDrop = r5 < s.dropChance;
        d.len0 = rb * 2.4f;
        float full = Mathf.Lerp(s.minLength, s.maxLength, Mathf.Pow(r1, 1.1f)) * unit;
        // A drip that will not fall only stretches halfway and then curls back up
        d.lenMax = Mathf.Max(d.len0 + rb * 3f, d.willDrop ? full : full * Mathf.Lerp(0.4f, 0.65f, r3));
        d.bulbMul = d.willDrop ? 1f : 0.8f;
        d.tg = s.growSeconds * Mathf.Lerp(0.7f, 1.4f, r2) * (d.willDrop ? 1f : 0.75f);
        d.tIdle = Mathf.Lerp(Mathf.Min(s.idleMin, s.idleMax), Mathf.Max(s.idleMin, s.idleMax), r4);
        d.phase = PhIdle;
        d.t = 0f;
        d.len = d.len0;
        d.bulbNow = rb * 0.5f;
        d.pinch = 0f;
        if (first)
        {
            if (r3 < 0.5f) { d.phase = PhGrow; d.t = r4 * d.tg * 0.9f; }
            else d.t = r2 * d.tIdle;
        }
    }

    void StepDrip(Drip d, float dt, float unit, Vector3 anchorBottom, float time)
    {
        Settings s = settings;
        float rb = s.bulbRadius * s.sizeMul * unit;
        float u, e;
        switch (d.phase)
        {
            case PhIdle:      // Resting - hidden small inside the ring's molten layer
                d.t += dt;
                d.len = d.len0;
                d.bulbNow = rb * 0.5f;
                d.pinch = 0f;
                if (d.t >= d.tIdle) { d.phase = PhGrow; d.t = 0f; }
                break;
            case PhGrow:      // Stretches stickily (slow at first, getting heavier and faster toward the end)
                d.t += dt;
                u = Mathf.Clamp01(d.t / Mathf.Max(0.1f, d.tg));
                e = u * u * (1.5f - 0.5f * u);
                d.len = Mathf.Lerp(d.len0, d.lenMax, e);
                d.bulbNow = rb * d.bulbMul * Mathf.Lerp(0.5f, 1f, e);
                d.pinch = 0f;
                if (u >= 1f) { d.phase = d.willDrop ? PhPinch : PhRetract; d.t = 0f; }
                break;
            case PhPinch:     // The neck thins and breaks
                d.t += dt;
                u = Mathf.Clamp01(d.t / Mathf.Max(0.05f, s.pinchSeconds));
                d.len = d.lenMax + 0.1f * unit * u;
                d.bulbNow = rb;
                d.pinch = u;
                if (u >= 1f)
                {
                    d.dropOn = true;
                    d.dropX = anchorBottom.x + SwayX(d, d.len, unit, time);
                    d.dropY = anchorBottom.y - (d.len - rb);
                    d.dropV = 0.4f * unit;
                    d.dropFall = 0f;
                    d.dropR = rb * 0.9f * s.dropletScale;
                    d.phase = PhRebound; d.t = 0f; d.pinch = 0f;
                }
                break;
            case PhRebound:   // The broken stem snaps back up
                d.t += dt;
                u = Mathf.Clamp01(d.t / 0.45f);
                e = 1f - (1f - u) * (1f - u);
                d.len = Mathf.Lerp(d.lenMax + 0.1f * unit, d.len0, e);
                d.bulbNow = Mathf.Lerp(rb, rb * 0.5f, e);
                d.pinch = 0f;
                if (u >= 1f) RandomizeCycle(d, unit, false);
                break;
            default:          // PhRetract - could not fall, slowly curls back up
                d.t += dt;
                u = Mathf.Clamp01(d.t / Mathf.Max(0.2f, s.retractSeconds));
                e = u * u * (3f - 2f * u);
                d.len = Mathf.Lerp(d.lenMax, d.len0, e);
                d.bulbNow = Mathf.Lerp(rb * d.bulbMul, rb * 0.5f, e);
                d.pinch = 0f;
                if (u >= 1f) RandomizeCycle(d, unit, false);
                break;
        }

        if (d.dropOn)
        {
            d.dropV += s.gravity * unit * dt;
            float step = d.dropV * dt;
            d.dropY -= step;
            d.dropFall += step;
            if (d.dropFall >= s.fallDistance * unit) d.dropOn = false;
        }
    }

    static float SwayX(Drip d, float s, float unit, float time)
    {
        return Mathf.Sin(time * 0.7f + d.swayPhase) * 0.05f * unit * Mathf.Clamp01(s / (4f * unit));
    }

    void DrawMolten(Vector3 c, float R, int layer, float time, float dt)
    {
        if (moltenMaterial == null) return;
        Settings s = settings;
        EnsureMoltenMesh();
        float unit = R / 22f;
        if (builtCount != s.dripCount || builtSeed != s.dripSeed || drips[0] == null) InitDrips(unit);
        int count = Mathf.Clamp(s.dripCount, 1, MaxDrips);

        float half = R * ringHalfThickRatio;       // Half cross-section thickness of the ring
        float Rc = R - half;                        // Radius of the ring's center line
        Vector3 down = Vector3.down;

        // Drip anchor (just below the ring's center line)
        for (int i = 0; i < count; i++)
        {
            Drip d = drips[i];
            Vector3 anchor = RingPoint(c, Rc, d.theta) + down * (half * 0.15f);
            StepDrip(d, dt, unit, anchor, time);
        }

        BuildFilm(c, R, Rc, half, time, count);
        for (int i = 0; i < MaxDrips; i++)
        {
            if (i < count)
            {
                Drip d = drips[i];
                Vector3 anchor = RingPoint(c, Rc, d.theta) + down * (half * 0.15f);
                BuildDrip(i, d, anchor, unit, time);
                BuildDroplet(i, d, anchor, unit);
            }
            else
            {
                Vector3 p = c + new Vector3(0f, -R, 0f);
                CollapseDrip(i, p);
                CollapseDroplet(i, p);
            }
        }

        moltenMesh.vertices = vtx;
        moltenMesh.normals = nrm;
        moltenMesh.uv = uv0;
        moltenMesh.uv2 = uv1;
        moltenMesh.bounds = new Bounds(c + new Vector3(0f, -R * 0.5f, 0f), new Vector3(R * 2.6f, R * 2.6f, R * 0.8f));

        mpbMolten.SetColor(IdGold, s.goldColor);
        mpbMolten.SetColor(IdHot, s.hotColor);
        mpbMolten.SetColor(IdCrust, s.crustColor);
        mpbMolten.SetFloat(IdGlow, s.moltenGlow);
        mpbMolten.SetFloat(IdVisc, s.viscosity);
        mpbMolten.SetFloat(IdSpeed, s.flowSpeed);
        mpbMolten.SetFloat(IdCrustAmt, s.crustAmount);
        mpbMolten.SetFloat(IdPattern, s.patternScale);
        mpbMolten.SetFloat(IdBulge, s.bulge);
        mpbMolten.SetFloat(IdGloss, s.gloss);
        mpbMolten.SetFloat(IdSeed, s.dripSeed * 0.37f);
        Graphics.DrawMesh(moltenMesh, Matrix4x4.identity, moltenMaterial, layer, null, 0, mpbMolten, false, false, false);
    }

    static Vector3 RingPoint(Vector3 c, float Rc, float thetaDeg)
    {
        float a = thetaDeg * Mathf.Deg2Rad;
        return c + new Vector3(Mathf.Cos(a) * Rc, Mathf.Sin(a) * Rc, 0f);
    }

    void WriteRing(int ringBase, Vector3 center, Vector3 ax1, Vector3 ax2, float r, Vector3 tilt, float uvY, float fall)
    {
        for (int j = 0; j <= Sides; j++)
        {
            Vector3 dir = ax1 * cosT[j] + ax2 * sinT[j];
            int k = ringBase + j;
            vtx[k] = center + dir * r;
            nrm[k] = (dir + tilt).normalized;
            uv0[k].x = j / (float)Sides; uv0[k].y = uvY;
            uv1[k].x = fall; uv1[k].y = r;
        }
    }

    // ── Molten covering the underside of the ring ──
    void BuildFilm(Vector3 c, float R, float Rc, float half, float time, int count)
    {
        Settings s = settings;
        float th0 = s.filmArcCenter - s.filmArcHalf, th1 = s.filmArcCenter + s.filmArcHalf;
        float arcLen = (th1 - th0) * Mathf.Deg2Rad * Rc;
        for (int i = 0; i <= FilmSeg; i++)
        {
            float u = i / (float)FilmSeg;
            float theta = Mathf.Lerp(th0, th1, u);
            float a = theta * Mathf.Deg2Rad;

            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.38f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.38f));   // Both ends taper off long into the ring and vanish (so the ends do not look cut off)
            float n1 = Mathf.PerlinNoise(u * 6f + s.dripSeed * 3.1f, time * 0.06f);
            float rootBump = 0f;
            for (int k = 0; k < count; k++)
            {
                float dth = (theta - drips[k].theta) / 4.5f;
                float grow = Mathf.Clamp01(drips[k].len / Mathf.Max(0.01f, drips[k].lenMax));
                rootBump += Mathf.Exp(-dth * dth) * (0.25f + 0.75f * grow) * s.rootSwell;   // Under a resting drip it is almost flat, and it bulges as the drip grows
            }
            if (!s.filmOn) { e = 0f; rootBump = 0f; }

            float rf = half * (0.8f + (s.filmThick - 0.8f) * e * (0.7f + 0.3f * n1) + 0.3f * Mathf.Min(rootBump, 1.5f) * e);
            Vector3 pc = RingPoint(c, Rc, theta);
            pc += Vector3.down * (half * s.filmDroop * e * (0.5f + 0.5f * n1) + half * 0.35f * Mathf.Min(rootBump, 1.5f) * e);

            Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            WriteRing(filmBase + i * Ring1, pc, Vector3.forward, radial, rf, Vector3.zero, 60f + u * arcLen * 0.5f, 0.15f);
        }
    }

    // ── One hanging drip stem ──
    void BuildDrip(int slot, Drip d, Vector3 anchor, float unit, float time)
    {
        Settings s = settings;
        float rn = s.neckRadius * s.sizeMul * unit;
        float rb = Mathf.Max(0.001f, d.bulbNow);
        float len = Mathf.Max(0.01f, d.len);
        float rbE = Mathf.Min(rb, len * 0.5f);              // The bulb is also small when the length is short
        float c = len - rbE;                                  // Depth of the bulb sphere's center
        float stemLen = Mathf.Max(0f, c - rbE);
        float thin = Mathf.Lerp(1f, 0.6f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f * unit, 6f * unit, len)));   // Thinner the longer it is
        float flare = 1.4f * unit;                            // Length that flares wide toward the ring (feels like it continues from the ring's molten layer)
        float pinchC = c - rbE * 1.3f;                        // Position of the narrowing
        float pinchW = Mathf.Max(0.05f, rbE * 1.0f);

        for (int k = 0; k < StemRings; k++)
        {
            float uu = k / (float)(StemRings - 1);
            float st = stemLen * (1f - Mathf.Pow(1f - uu, 1.6f));    // Denser toward the tip (above the bulb)
            float r = rn * thin * (1f + 2.2f * Mathf.Exp(-st / flare));
            float pz = (st - pinchC) / pinchW;
            r *= 1f - 0.93f * d.pinch * Mathf.Exp(-pz * pz);
            sArr[k] = st; rArr[k] = r;
        }
        for (int m = 1; m <= BulbRings; m++)
        {
            float al = Mathf.PI * m / BulbRings;
            float st = c - rbE * Mathf.Cos(al);
            float rs = rbE * Mathf.Sin(al);
            float rneck = 0f;
            if (st < c)
            {
                float pz = (st - pinchC) / pinchW;
                rneck = rn * thin * (1f + 2.2f * Mathf.Exp(-st / flare)) * (1f - 0.93f * d.pinch * Mathf.Exp(-pz * pz));
            }
            sArr[StemRings + m - 1] = st;
            rArr[StemRings + m - 1] = Mathf.Max(rs, rneck);
        }
        rArr[RingsPerDrip - 1] = 0f;   // The end is closed

        Vector3 up = Vector3.up;
        for (int k = 0; k < RingsPerDrip; k++)
        {
            int k0 = Mathf.Max(0, k - 1), k1 = Mathf.Min(RingsPerDrip - 1, k + 1);
            float ds = sArr[k1] - sArr[k0];
            float drds = ds > 1e-4f ? (rArr[k1] - rArr[k0]) / ds : 0f;
            Vector3 tilt = k == RingsPerDrip - 1 ? -up * 1000f : up * drds;
            Vector3 center = anchor + Vector3.down * sArr[k] + Vector3.right * SwayX(d, sArr[k], unit, time);
            int rb0 = dripBase + (slot * RingsPerDrip + k) * Ring1;
            WriteRing(rb0, center, Vector3.right, Vector3.forward, rArr[k], tilt, sArr[k] * 0.8f + slot * 7.31f, 1f);
        }
    }

    void CollapseDrip(int slot, Vector3 p)
    {
        for (int k = 0; k < RingsPerDrip; k++)
            WriteRing(dripBase + (slot * RingsPerDrip + k) * Ring1, p, Vector3.right, Vector3.forward, 0f, Vector3.down, 0f, 1f);
    }

    // ── Falling drop (teardrop shape, pointed on top) ──
    void BuildDroplet(int slot, Drip d, Vector3 anchor, float unit)
    {
        if (!d.dropOn) { CollapseDroplet(slot, anchor); return; }

        float rb = d.dropR;
        float fallMax = Mathf.Max(0.1f, settings.fallDistance * unit);
        float k = d.dropFall / fallMax;
        rb *= 1f - 0.85f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, k));     // Shrinks and vanishes at the end
        float stretch = 1f + Mathf.Min(d.dropV / unit * 0.06f, 1.2f);                      // More elongated as it speeds up
        float tipK = 1.6f * stretch;

        for (int m = 0; m < DropRings; m++)
        {
            float al = Mathf.PI * m / (DropRings - 1);
            float ca = Mathf.Cos(al);
            dropR[m] = rb * Mathf.Sin(al);
            dropY[m] = ca > 0f ? rb * (ca + tipK * (1f - al / (Mathf.PI * 0.5f))) : rb * ca * stretch * 0.9f;
        }
        for (int m = 0; m < DropRings; m++)
        {
            Vector3 tilt;
            if (m == 0) tilt = Vector3.up * 1000f;
            else if (m == DropRings - 1) tilt = Vector3.down * 1000f;
            else
            {
                float dy = dropY[m + 1] - dropY[m - 1];
                float dr = dropR[m + 1] - dropR[m - 1];
                // Normal = (-dy, dr) -> slope with the radial component normalized to 1
                tilt = Mathf.Abs(dy) > 1e-5f ? Vector3.up * (dr / (-dy)) : Vector3.up * 1000f;
            }
            Vector3 center = new Vector3(d.dropX, d.dropY + dropY[m], anchor.z);
            WriteRing(dropBase + (slot * DropRings + m) * Ring1, center, Vector3.right, Vector3.forward, dropR[m], tilt, d.dropY * 0.8f + slot * 3.7f, 1f);
        }
    }

    void CollapseDroplet(int slot, Vector3 p)
    {
        for (int m = 0; m < DropRings; m++)
            WriteRing(dropBase + (slot * DropRings + m) * Ring1, p, Vector3.right, Vector3.forward, 0f, Vector3.down, 0f, 1f);
    }

    // ═════════════════════════ Copy · paste values · defaults ═════════════════════════

    [ContextMenu("Copy current values to clipboard (JSON)")]
    void CopyJson()
    {
        GUIUtility.systemCopyBuffer = JsonUtility.ToJson(settings, true);
        Debug.Log("[Room1SGoldRingFx] Copied the current values to the clipboard. After stopping play, right-click the component -> 'Paste JSON values from clipboard' to bring them back.");
    }

    [ContextMenu("Paste JSON values from clipboard")]
    void PasteJson()
    {
        string txt = GUIUtility.systemCopyBuffer;
        int i = txt != null ? txt.IndexOf('{') : -1;
        if (i < 0) { Debug.LogWarning("[Room1SGoldRingFx] There are no JSON values in the clipboard."); return; }
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Paste GoldRing values");
#endif
        JsonUtility.FromJsonOverwrite(txt.Substring(i), settings);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        builtCount = -1;
    }

    [ContextMenu("Reset everything to defaults")]
    void ResetAllDefaults()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "GoldRing defaults");
#endif
        settings = new Settings();
        builtCount = -1;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    void ResetTabDefaults(int tab)
    {
        var d = new Settings();
        if (tab == 0) settings.CopyLookFrom(d);
        else if (tab == 1) settings.CopyFilmFrom(d);
        else settings.CopyDripsFrom(d);
        builtCount = -1;
    }

    // ═════════════════════════ Tuning panel (F9) ═════════════════════════

    void OnGUI_Removed()   // [2026-12-03] 조절 창 제거 — 이름을 바꿔 유니티가 더는 부르지 않음
    {
        if (!Application.isPlaying || SkipPreviewCopyDuringPlay()) return;
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        if (!DevKeys.On) return;   // [2026-12-01] 제작자 키가 꺼져 있으면 패널 · 버튼 숨김

        float sc = Mathf.Clamp(panelScale * Screen.height / 1080f, 0.7f, 2.5f);
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));
        float sw = Screen.width / sc;

        const float W = 380f;
        if (!panelOpen)
        {
            if (GUI.Button(new Rect(sw - 112f, 8f, 104f, 24f), "GoldRing ▶ " + panelKey)) panelOpen = true;
            GUI.matrix = old;
            return;
        }

        // Opens below the zone scan (minimap) at the top right, with a dark background so the scene behind does not show through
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
        GUI.Box(r, "GoldRing Molten   " + panelKey + " = Close");
        GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 26f, r.width - 16f, r.height - 32f));
        panelTab = GUILayout.SelectionGrid(panelTab, TabNames, 3);
        panelScroll = GUILayout.BeginScrollView(panelScroll, GUILayout.ExpandHeight(true));
        switch (panelTab)
        {
            case 0: PanelLook(); break;
            case 1: PanelFilm(); break;
            default: PanelDrips(); break;
        }
        GUILayout.Space(6f);
        GUILayout.Label("Values are lost when play stops. Copy the ones you like with 'Copy values (JSON)' below.");
        GUILayout.EndScrollView();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Reset this tab to defaults")) ResetTabDefaults(panelTab);
        if (GUILayout.Button("Reset all to defaults")) { settings = new Settings(); builtCount = -1; }
        if (GUILayout.Button("Copy values (JSON)")) CopyJson();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        GUI.matrix = old;
    }

    void PanelLook()
    {
        Settings s = settings;
        s.moltenOn = GUILayout.Toggle(s.moltenOn, "Molten on");
        s.moltenGlow = Sl("Glow strength", s.moltenGlow, 0f, 10f);
        s.goldColor = ColSl("Molten color", s.goldColor);
        s.hotColor = ColSl("Hot color", s.hotColor);
        s.crustColor = ColSl("Crust color", s.crustColor);
        s.viscosity = Sl("Viscosity", s.viscosity, 0f, 1f);
        s.flowSpeed = Sl("Flow speed", s.flowSpeed, 0f, 3f);
        s.bulge = Sl("Surge", s.bulge, 0f, 1f);
        s.patternScale = Sl("Pattern scale", s.patternScale, 0.2f, 5f);
        s.gloss = Sl("Gloss", s.gloss, 0f, 1f);
        s.crustAmount = Sl("Crust amount", s.crustAmount, 0f, 1f);
    }

    void PanelFilm()
    {
        Settings s = settings;
        s.filmOn = GUILayout.Toggle(s.filmOn, "Cover ring underside");
        s.filmArcCenter = Sl("Cover center angle", s.filmArcCenter, -180f, 0f);
        s.filmArcHalf = Sl("Cover range (left/right °)", s.filmArcHalf, 10f, 100f);
        s.filmThick = Sl("Thickness (vs ring)", s.filmThick, 0.9f, 3f);
        s.filmDroop = Sl("Droop", s.filmDroop, 0f, 1.5f);
        s.rootSwell = Sl("Drip root bulge", s.rootSwell, 0f, 2f);
    }

    void PanelDrips()
    {
        Settings s = settings;
        GUILayout.Label("— Count · Size —");
        s.dripCount = Mathf.RoundToInt(Sl("Drip count", s.dripCount, 1f, MaxDrips));
        s.dripSeed = Mathf.RoundToInt(Sl("Layout seed (changing it changes positions · lengths)", s.dripSeed, 0f, 99f));
        s.minLength = Sl("Min length", s.minLength, 0.5f, 12f);
        s.maxLength = Sl("Max length", s.maxLength, 1f, 20f);
        s.neckRadius = Sl("Stem thickness", s.neckRadius, 0.03f, 0.6f);
        s.bulbRadius = Sl("Tip bulb size", s.bulbRadius, 0.05f, 1.2f);
        s.sizeMul = Sl("Overall size multiplier", s.sizeMul, 0.3f, 3f);
        s.dropletScale = Sl("Falling drop size", s.dropletScale, 0.3f, 2.5f);
        GUILayout.Space(4f);
        GUILayout.Label("— Timing —");
        s.growSeconds = Sl("Grow time (s)", s.growSeconds, 1.5f, 30f);
        s.idleMin = Sl("Rest time min (s)", s.idleMin, 0f, 30f);
        s.idleMax = Sl("Rest time max (s)", s.idleMax, 0f, 30f);
        s.dropChance = Sl("Chance to actually fall", s.dropChance, 0f, 1f);
        s.pinchSeconds = Sl("Just before breaking (s)", s.pinchSeconds, 0.1f, 3f);
        s.retractSeconds = Sl("Curl-back time (s)", s.retractSeconds, 0.3f, 6f);
        s.gravity = Sl("Gravity", s.gravity, 2f, 60f);
        s.fallDistance = Sl("Vanish height", s.fallDistance, 1f, 40f);
        GUILayout.Space(4f);
        if (GUILayout.Button("Re-roll drip positions · timing")) s.dripSeed = (s.dripSeed + 1) % 100;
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
