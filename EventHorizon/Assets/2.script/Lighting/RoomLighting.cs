using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Spine.Unity;

/// <summary>
/// When the player enters a room with this component, only the scene's "ambient light, sky and fog" are darkened. The lighting look is done separately with lights placed inside the room.
/// Attach it to the root object of the room prefab (the object that has the Room component).
///
/// What gets darkened
///  - Ambient light: to the dark color you set (base brightness of all 3D objects)
///  - Reflection light: to the intensity you set (default 0)
///  - Fog: to the dark color you set (optional: also changes the start/end distance)
///  - Sky (skybox): by the brightness multiplier you set (only a copy is changed; the original material is untouched)
///  - Default sprites (Sprite-Lit-Default): swapped to a light-receiving shader only while in this room, so they get darker too
/// What stays as is
///  - All lights (Light components): the code never changes any value such as intensity or color. They stay exactly as set in the scene/prefab
///
/// Notes
///  - Applied only while playing. (Changing scene lighting while editing would get saved into the scene file)
///  - When the player leaves the room, values gradually return to the original.
///  - For 2D sprites, only those using Sprite-Lit-Default are changed. Other shaders (toon shader, URP Lit, etc.) already receive light, so they are left alone.
/// </summary>
[DisallowMultipleComponent]
public class RoomLighting : MonoBehaviour
{
    [Header("Ambient light")]
    [Tooltip("Base brightness of all 3D objects. The closer to black, the darker the places light does not reach")]
    public Color ambientColor = new Color(0.02f, 0.025f, 0.035f, 1f);
    [Tooltip("Reflection intensity (0 = no reflection)")]
    [Range(0f, 1f)] public float reflectionIntensity = 0f;

    [Header("Fog")]
    [Tooltip("Fog color of the dark room. A very dark navy keeps more sense of space than pure black")]
    public Color fogColor = new Color(0.015f, 0.02f, 0.03f, 1f);
    [Tooltip("When on, also changes to the start/end distances below (for linear fog)")]
    public bool overrideFogDistance = false;
    [Min(0f)] public float fogStart = 30f;
    [Min(0f)] public float fogEnd = 150f;

    [Header("Sky")]
    [Tooltip("Sky (skybox) brightness multiplier. 0 = pitch dark, 1 = original brightness")]
    [Range(0f, 1f)] public float skyboxBrightness = 0.08f;

    [Header("2D sprites")]
    [Tooltip("Makes default sprites that did not receive light (Sprite-Lit-Default) receive light in this room -> they get darker and only brighten near lights in the room")]
    public bool spriteLighting = true;
    [Tooltip("Minimum brightness a sprite keeps when there is no light at all (so the shape is barely visible)")]
    [Range(0f, 1f)] public float spriteMinBrightness = 0.06f;

    [Header("Spine characters (boss, archer, etc.) - 2026-10-21")]
    [Tooltip("Minimum brightness a Spine character keeps when there is no light at all. Set higher than sprites so shape and color survive even in a dark room")]
    [Range(0f, 1f)] public float spineMinBrightness = 0.45f;
    [Tooltip("When on, ignores the light color and takes only brightness -> keeps the character's original color/saturation (when off, it also takes light color such as blue ambient light and may look desaturated)")]
    public bool spineKeepColor = true;

    [Header("Transition")]
    [Min(0f)] public float fadeInTime = 0.5f;
    [Min(0f)] public float fadeOutTime = 0.5f;

    void OnEnable() { if (Application.isPlaying) LightingDarkness.Register(this); }
    void OnDisable() { LightingDarkness.Unregister(this); }
}

/// <summary>
/// The actual processing for the RoomLightings. Remembers the original values, darkens, and restores them when the player leaves the room.
/// Even if another script (FogHpColorizer, etc.) changes the fog color, the darkness is laid on top of that changed value,
/// so it is applied last every frame (LateUpdate).
/// </summary>
public static class LightingDarkness
{
    static readonly List<RoomLighting> sources = new List<RoomLighting>();
    static GameObject driver;
    static float fade;                 // 0 = original brightness, 1 = fully dark
    static bool captured;              // Whether the original values have been remembered

    // Original values
    static AmbientMode baseAmbientMode;
    static Color baseAmbientLight, baseAmbientSky, baseAmbientEquator, baseAmbientGround;
    static float baseAmbientIntensity, baseReflection, baseFogStart, baseFogEnd;
    static Color sourceFog;            // Fog color before the darkness is laid on (follows if another script changes it)
    static Color lastAppliedFog;
    static bool hasAppliedFog;

    static float rescanTimer;

    static SphericalHarmonicsL2 baseProbe;
    static Material baseSkybox, skyboxInstance;
    static float baseSkyExposure = 1f; static Color baseSkyTint = Color.white;
    static Material litSpriteMat;
    static readonly Dictionary<Renderer, Material> swapped = new Dictionary<Renderer, Material>();
    static readonly int SpriteBlendId = Shader.PropertyToID("_EH_SpriteLightBlend");
    static readonly int SpriteMinId = Shader.PropertyToID("_EH_SpriteMinLight");
    static readonly int SpineMinId = Shader.PropertyToID("_EH_SpineMinLight");
    static readonly int SpineKeepColorId = Shader.PropertyToID("_EH_SpineKeepColor");
    static float curSpineMin = 0.45f; static bool curSpineKeepColor = true;
    static float curSky = 1f, curSpriteMin = 0.06f; static bool curSpriteLighting = true;
    // [2026-10-21 added] For Spine characters (boss, archer, etc.): swap the original material -> light-receiving material (SpineLit3D)
    static Material litSpineTemplate;
    static readonly Dictionary<Material, Material> spineLitCache = new Dictionary<Material, Material>();
    static readonly Dictionary<SkeletonRenderer, List<Material>> spineSwapped = new Dictionary<SkeletonRenderer, List<Material>>();

    // Last used settings (so they keep being used while the room is left and it gradually brightens)
    static Color curAmbient, curFog;
    static float curReflection = 0f, curFogStart, curFogEnd, lastFadeOut = 0.5f;
    static bool curOverrideFog;
    static RoomLighting curSource;
    // [2026-10-15] Whether play is ending / the game is quitting. At that point the scene lighting settings (RenderSettings) are already gone, so touching them causes errors
    static bool quitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        sources.Clear(); swapped.Clear(); skyboxInstance = null; baseSkybox = null;
        driver = null; fade = 0f; captured = false; hasAppliedFog = false; curSource = null;
        quitting = false;
        spineSwapped.Clear(); spineLitCache.Clear();
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // [2026-10-21 added] When a new scene is loaded (restart, etc.), discard the values remembered from the old scene.
    // Before, the remembered state (captured) was carried over as is, so the new scene's original sky/lighting values were not remembered again,
    // and only the old scene's sky copy was darkened, leaving the new scene bright.
    // The darkness amount (fade) is kept -> as soon as the new scene's first room remembers its original values, it darkens right away (no bright flash)
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !captured) return;
        if (skyboxInstance != null) Object.Destroy(skyboxInstance);
        skyboxInstance = null; baseSkybox = null;
        swapped.Clear();
        spineSwapped.Clear();
        captured = false; hasAppliedFog = false; curSource = null;
    }

    static void OnQuitting() { quitting = true; }

    public static void Register(RoomLighting s)
    {
        if (s == null || sources.Contains(s)) return;
        sources.Add(s);
        EnsureDriver();
    }

    public static void Unregister(RoomLighting s) { sources.Remove(s); }


    static RoomLighting Active
    {
        get
        {
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                if (sources[i] == null) { sources.RemoveAt(i); continue; }
                if (sources[i].isActiveAndEnabled) return sources[i];
            }
            return null;
        }
    }

    static void EnsureDriver()
    {
        if (driver != null) return;
        driver = new GameObject("[LightingDarkness]");
        driver.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
        Object.DontDestroyOnLoad(driver);
        driver.AddComponent<Driver>();
    }

    class Driver : MonoBehaviour
    {
        void LateUpdate() { Tick(Time.unscaledDeltaTime); }
        void OnDestroy()
        {
            if (driver == gameObject) driver = null;
            if (quitting)
            {
                // [2026-10-15] Shutting down: Unity restores the scene lighting by itself, so it is not touched.
                // Only the global sprite brightness value is restored, because it would otherwise remain in the editor after play ends.
                Shader.SetGlobalFloat(SpriteBlendId, 0f);
                captured = false; hasAppliedFog = false; fade = 0f;
                return;
            }
            RestoreAll();
        }
    }

    static void Tick(float dt)
    {
        RoomLighting s = Active;
        if (s != null)
        {
            if (!captured) Capture();
            if (s != curSource) { curSource = s; RescanLights(); }
            curAmbient = s.ambientColor; curFog = s.fogColor; curReflection = s.reflectionIntensity;
            curOverrideFog = s.overrideFogDistance; curFogStart = s.fogStart; curFogEnd = s.fogEnd;
            lastFadeOut = s.fadeOutTime;
            curSky = s.skyboxBrightness; curSpriteLighting = s.spriteLighting; curSpriteMin = s.spriteMinBrightness;
            curSpineMin = s.spineMinBrightness; curSpineKeepColor = s.spineKeepColor;
            fade = s.fadeInTime <= 0f ? 1f : Mathf.MoveTowards(fade, 1f, dt / s.fadeInTime);
        }
        else
        {
            if (!captured) return;
            curSource = null;
            fade = lastFadeOut <= 0f ? 0f : Mathf.MoveTowards(fade, 0f, dt / lastFadeOut);
            if (fade <= 0f) { RestoreAll(); return; }
        }

        // Search again occasionally so newly created lights are picked up too
        rescanTimer -= dt;
        if (rescanTimer <= 0f) RescanLights();

        Apply();
    }

    static void Capture()
    {
        baseAmbientMode = RenderSettings.ambientMode;
        baseAmbientLight = RenderSettings.ambientLight;
        baseAmbientSky = RenderSettings.ambientSkyColor;
        baseAmbientEquator = RenderSettings.ambientEquatorColor;
        baseAmbientGround = RenderSettings.ambientGroundColor;
        baseAmbientIntensity = RenderSettings.ambientIntensity;
        baseReflection = RenderSettings.reflectionIntensity;
        baseFogStart = RenderSettings.fogStartDistance;
        baseFogEnd = RenderSettings.fogEndDistance;
        sourceFog = RenderSettings.fogColor;
        hasAppliedFog = false;
        baseProbe = RenderSettings.ambientProbe;

        // Sky: leave the original material alone and change a copy
        baseSkybox = RenderSettings.skybox;
        if (baseSkybox != null)
        {
            skyboxInstance = new Material(baseSkybox) { name = baseSkybox.name + " (dark room)" };
            if (skyboxInstance.HasProperty("_Exposure")) baseSkyExposure = skyboxInstance.GetFloat("_Exposure");
            if (skyboxInstance.HasProperty("_Tint")) baseSkyTint = skyboxInstance.GetColor("_Tint");
            RenderSettings.skybox = skyboxInstance;
        }
        captured = true;
    }

    static void RescanLights()
    {
        rescanTimer = 1f;
        // Also make newly created sprites receive light (the lights themselves are not touched)
        if (curSpriteLighting) SwapSprites();
    }


    /// <summary>Temporarily swaps default sprites that do not receive light to a light-receiving sprite shader (restored when leaving the room)</summary>
    static void SwapSprites()
    {
        if (litSpriteMat == null) litSpriteMat = Resources.Load<Material>("SpriteLit3D");
        if (litSpriteMat == null) return;
        foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
        {
            if (r == null) continue;
            if (!(r is SpriteRenderer) && r.GetType().Name != "TilemapRenderer") continue;
            if (r.gameObject.layer == 5) continue;                                          // Skip the UI layer
            Material m = r.sharedMaterial;
            if (m == null || m.name != "Sprite-Lit-Default") continue;                      // Already swapped (including a temporary swap by another script) or not a target
            // Also swap again here if another script (hit flash, etc.) put the original material back
            if (!swapped.ContainsKey(r)) swapped[r] = m;
            r.sharedMaterial = litSpriteMat;
        }
        SwapSpines();
    }

    /// <summary>[2026-10-21 added] Spine (SkeletonRenderer) re-decides its materials every frame, so changing them directly gets overwritten;
    /// instead, register 'original material -> light-receiving material' through Spine's official feature (CustomMaterialOverride). Spine files and original materials stay untouched.</summary>
    static void SwapSpines()
    {
        if (litSpineTemplate == null) litSpineTemplate = Resources.Load<Material>("SpineLit3D");
        if (litSpineTemplate == null) return;
        foreach (SkeletonRenderer sr in Object.FindObjectsOfType<SkeletonRenderer>())
        {
            if (sr == null || spineSwapped.ContainsKey(sr)) continue;
            if (sr.gameObject.layer == 5 || sr.skeletonDataAsset == null || sr.skeletonDataAsset.atlasAssets == null) continue;   // Skip the UI layer
            List<Material> list = new List<Material>();
            foreach (AtlasAssetBase atlas in sr.skeletonDataAsset.atlasAssets)
            {
                if (atlas == null) continue;
                foreach (Material m in atlas.Materials)
                {
                    if (m == null || m.shader == null || m.shader.name != "Spine/Skeleton") continue;   // Default Spine shader only
                    if (!spineLitCache.TryGetValue(m, out Material lit) || lit == null)
                    {
                        lit = new Material(litSpineTemplate) { name = m.name + " (lit)" };
                        lit.mainTexture = m.mainTexture;
                        bool straight = m.HasProperty("_StraightAlphaInput") && m.GetFloat("_StraightAlphaInput") > 0.5f;
                        lit.SetFloat("_StraightAlphaInput", straight ? 1f : 0f);
                        if (straight) lit.EnableKeyword("_STRAIGHT_ALPHA_INPUT"); else lit.DisableKeyword("_STRAIGHT_ALPHA_INPUT");
                        lit.renderQueue = m.renderQueue;
                        spineLitCache[m] = lit;
                    }
                    sr.CustomMaterialOverride[m] = lit;
                    list.Add(m);
                }
            }
            spineSwapped[sr] = list;
        }
    }

    static void RestoreSprites()
    {
        foreach (var kv in swapped) if (kv.Key != null) kv.Key.sharedMaterial = kv.Value;
        swapped.Clear();
        foreach (var kv in spineSwapped)
            if (kv.Key != null)
                foreach (Material m in kv.Value) kv.Key.CustomMaterialOverride.Remove(m);
        spineSwapped.Clear();
    }

    static void Apply()
    {
        float f = Mathf.Clamp01(fade);

        // Ambient light: switch to flat color mode and use the dark color
        RenderSettings.ambientMode = AmbientMode.Flat;
        Color baseFlat = baseAmbientMode == AmbientMode.Flat ? baseAmbientLight : baseAmbientSky;
        RenderSettings.ambientLight = Color.Lerp(baseFlat * baseAmbientIntensity, curAmbient, f);
        RenderSettings.reflectionIntensity = Mathf.Lerp(baseReflection, curReflection, f);
        // URP shaders read ambient light from this value (spherical harmonics), so set it directly
        SphericalHarmonicsL2 dark = new SphericalHarmonicsL2();
        dark.AddAmbientLight(curAmbient);
        RenderSettings.ambientProbe = baseProbe * (1f - f) + dark * f;

        // Sky
        if (skyboxInstance != null)
        {
            float k = Mathf.Lerp(1f, curSky, f);
            if (skyboxInstance.HasProperty("_Exposure")) skyboxInstance.SetFloat("_Exposure", baseSkyExposure * k);
            else if (skyboxInstance.HasProperty("_Tint")) skyboxInstance.SetColor("_Tint", baseSkyTint * k);
        }

        // 2D sprites (the swapped-in shader reads these two values)
        Shader.SetGlobalFloat(SpriteBlendId, curSpriteLighting ? f : 0f);
        Shader.SetGlobalFloat(SpriteMinId, curSpriteMin);
        Shader.SetGlobalFloat(SpineMinId, curSpineMin);
        Shader.SetGlobalFloat(SpineKeepColorId, curSpineKeepColor ? 1f : 0f);

        // Fog: if another script changed it, use that value as the new baseline
        Color nowFog = RenderSettings.fogColor;
        if (!hasAppliedFog || nowFog != lastAppliedFog) sourceFog = nowFog;
        lastAppliedFog = Color.Lerp(sourceFog, curFog, f);
        RenderSettings.fogColor = lastAppliedFog;
        hasAppliedFog = true;
        if (curOverrideFog)
        {
            RenderSettings.fogStartDistance = Mathf.Lerp(baseFogStart, curFogStart, f);
            RenderSettings.fogEndDistance = Mathf.Lerp(baseFogEnd, curFogEnd, f);
        }
        else
        {
            RenderSettings.fogStartDistance = baseFogStart;
            RenderSettings.fogEndDistance = baseFogEnd;
        }
    }

    static void RestoreAll()
    {
        if (!captured) return;
        RenderSettings.ambientMode = baseAmbientMode;
        RenderSettings.ambientLight = baseAmbientLight;
        RenderSettings.ambientSkyColor = baseAmbientSky;
        RenderSettings.ambientEquatorColor = baseAmbientEquator;
        RenderSettings.ambientGroundColor = baseAmbientGround;
        RenderSettings.ambientIntensity = baseAmbientIntensity;
        RenderSettings.reflectionIntensity = baseReflection;
        RenderSettings.fogStartDistance = baseFogStart;
        RenderSettings.fogEndDistance = baseFogEnd;
        if (hasAppliedFog && RenderSettings.fogColor == lastAppliedFog) RenderSettings.fogColor = sourceFog;
        RenderSettings.ambientProbe = baseProbe;
        if (skyboxInstance != null)
        {
            if (RenderSettings.skybox == skyboxInstance) RenderSettings.skybox = baseSkybox;
            Object.Destroy(skyboxInstance);
            skyboxInstance = null;
        }
        Shader.SetGlobalFloat(SpriteBlendId, 0f);
        RestoreSprites();
        captured = false; hasAppliedFog = false; fade = 0f;
    }
}
