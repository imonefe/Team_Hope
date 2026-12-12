using System.Collections.Generic;   // [2026-12-09]
using UnityEngine;

/// <summary>
/// Attach to a spot light (or point light) and it automatically creates "lit dust" particles inside that light at runtime.
/// - Reads the light's angle/range so dust only appears inside the light cone.
/// - Changing the light's angle/range/on-state updates the dust too. (when the light is off, the dust disappears)
/// - The dust uses the lit-dust shader (LitDust3D), so it only sparkles where light actually hits and is invisible in shadow.
/// - The dust objects are created only while playing and are not saved. (prefab/scene files stay untouched)
/// </summary>
[RequireComponent(typeof(Light))]
[DisallowMultipleComponent]
public class SpotLightDust : MonoBehaviour
{
    [Header("Amount")]
    [Tooltip("Number of dust particles floating in one light beam at once")]
    [Min(1)] public int dustCount = 250;
    [Tooltip("Also create large, soft bokeh blobs")]
    public bool bokeh = false;
    [Tooltip("Number of bokeh blobs")]
    [Min(0)] public int bokehCount = 8;

    [Header("How far into the light beam to fill")]
    [Tooltip("Start filling dust from this distance from the light (right in front of the light is too bright, so it is left empty)")]
    [Min(0f)] public float startDistance = 3f;
    [Tooltip("Fill up to what % of the light Range")]
    [Range(0.05f, 1f)] public float lengthRatio = 0.5f;
    [Tooltip("Maximum fill length (for lights with a very large range)")]
    [Min(1f)] public float maxLength = 120f;
    [Tooltip("Fill up to what % of the beam width (below 1 leaves the edges slightly empty)")]
    [Range(0.1f, 1f)] public float widthRatio = 0.9f;

    [Header("Dust look")]
    public Vector2 dustSize = new Vector2(0.08f, 0.4f);
    public Vector2 bokehSize = new Vector2(0.7f, 2f);
    public Vector2 lifetime = new Vector2(7f, 12f);
    [Tooltip("Strength of the floating sway")]
    [Min(0f)] public float driftStrength = 0.3f;
    [Tooltip("Speed at which each dust particle slowly drifts on its own")]
    [Min(0f)] public float floatSpeed = 0.15f;
    [Tooltip("Size of the floating sway pattern (smaller = larger flow)")]
    [Min(0.01f)] public float driftFrequency = 0.15f;

    [Header("Brightness")]
    [Tooltip("When on, dust brightness is adjusted automatically to the light intensity/distance (dust looks similar even if lights differ a lot in intensity)")]
    public bool autoBrightness = true;
    [Tooltip("Brightness of dust in the middle of the beam when auto brightness is on (0~1, larger = brighter)")]
    [Range(0.1f, 0.98f)] public float targetBrightness = 0.75f;

    // [2026-12-09] 광원에서 멀어질수록 먼지를 작고 투명하게
    [Header("거리 흐림 (광원에서 멀어질수록)")]
    [Tooltip("켜면 광원에서 멀리 있는 먼지일수록 작아지고 투명해진다")]
    public bool distanceFade = true;
    [Tooltip("먼지가 차는 길이의 끝에서 크기가 몇 배인지 (1 = 그대로)")]
    [Range(0f, 1f)] public float farSize = 0.3f;
    [Tooltip("먼지가 차는 길이의 끝에서 밝기가 몇 배인지 (1 = 그대로, 0 = 안 보임)")]
    [Range(0f, 1f)] public float farAlpha = 0.1f;

    [Header("Drawing")]
    [Tooltip("Name of the layer to draw the dust on (must be a layer the 3D camera renders)")]
    public string layerName = "Room3D";
    [Tooltip("If empty, uses Resources/LitDust3D")]
    public Material dustMaterial;
    [Tooltip("If empty, uses Resources/LitDust3D_Bokeh")]
    public Material bokehMaterial;

    Light lightComp;
    ParticleSystem dustPS, bokehPS;
    float lastAngle = -1f, lastRange = -1f, lastIntensity = -1f;
    LightType lastType;
    bool lastOn;
    Vector3 lastFadePos = new Vector3(float.NaN, 0f, 0f);   // [2026-12-09]
    MaterialPropertyBlock fadeBlock;                         // [2026-12-09]

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        lightComp = GetComponent<Light>();
        if (dustMaterial == null) dustMaterial = Resources.Load<Material>("LitDust3D");
        if (bokehMaterial == null) bokehMaterial = Resources.Load<Material>("LitDust3D_Bokeh");

        if (dustPS == null) dustPS = CreateSystem("Beam Dust (auto-generated)", dustMaterial);
        if (bokeh && bokehPS == null) bokehPS = CreateSystem("Beam Bokeh (auto-generated)", bokehMaterial);
        lastAngle = -1f;    // Re-fit the shape next frame
        Sync(true);
    }

    void OnDisable()
    {
        if (dustPS != null) dustPS.gameObject.SetActive(false);
        if (bokehPS != null) bokehPS.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (dustPS != null) Destroy(dustPS.gameObject);
        if (bokehPS != null) Destroy(bokehPS.gameObject);
    }

    void LateUpdate()
    {
        if (lightComp == null) return;
        Sync(false);
    }

    // When the light state (on/off, angle, range) changes, adjust the dust to match
    void Sync(bool force)
    {
        bool on = lightComp.enabled && lightComp.intensity > 0f && lightComp.gameObject.activeInHierarchy;
        if (force || on != lastOn)
        {
            lastOn = on;
            if (dustPS != null) dustPS.gameObject.SetActive(on);
            if (bokehPS != null) bokehPS.gameObject.SetActive(on && bokeh);
        }
        if (!on) return;

        if (force || !Mathf.Approximately(lastAngle, lightComp.spotAngle) || !Mathf.Approximately(lastRange, lightComp.range) || lastType != lightComp.type)
        {
            // Shape changed -> refill the dust
            lastAngle = lightComp.spotAngle; lastRange = lightComp.range; lastType = lightComp.type;
            if (dustPS != null) Configure(dustPS, dustCount, dustSize, driftStrength, new Color(0.4f, 0.37f, 0.33f, 1f), false);
            if (bokehPS != null) Configure(bokehPS, bokehCount, bokehSize, driftStrength * 0.4f, new Color(0.5f, 0.5f, 0.5f, 1f), true);
            lastIntensity = -1f;
            lastFadePos = new Vector3(float.NaN, 0f, 0f);   // [2026-12-09] 거리 흐림 값도 다시 넣기
        }
        if (!Mathf.Approximately(lastIntensity, lightComp.intensity))
        {
            // Only the intensity changed -> just readjust brightness (dust stays as is)
            lastIntensity = lightComp.intensity;
            ApplyBrightness(dustPS);
            ApplyBrightness(bokehPS);
            lastFadePos = new Vector3(float.NaN, 0f, 0f);   // [2026-12-09] 밝기 값을 다시 넣으면 거리 흐림 값도 다시
        }
        // [2026-12-09] 광원이 움직였거나 값이 다시 필요할 때만 거리 흐림 값을 넣음
        if (transform.position != lastFadePos)
        {
            lastFadePos = transform.position;
            ApplyDistanceFade(dustPS);
            ApplyDistanceFade(bokehPS);
        }
    }

    // [2026-12-09] 광원 위치 · 먼지가 차는 길이 · 끝에서의 크기/투명도를 셰이더(LitDust3D)에 넘김
    void ApplyDistanceFade(ParticleSystem ps)
    {
        if (ps == null) return;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        if (fadeBlock == null) fadeBlock = new MaterialPropertyBlock();
        r.GetPropertyBlock(fadeBlock);
        float length = lightComp.type == LightType.Spot ? Mathf.Min(lightComp.range * lengthRatio, maxLength) : lightComp.range * lengthRatio;
        fadeBlock.SetFloat("_DistFade", distanceFade ? 1f : 0f);
        fadeBlock.SetVector("_DustOrigin", transform.position);
        fadeBlock.SetFloat("_DustLength", Mathf.Max(0.1f, length));
        fadeBlock.SetVector("_DustFar", new Vector4(farSize, farAlpha, 0f, 0f));
        r.SetPropertyBlock(fadeBlock);
    }

    ParticleSystem CreateSystem(string name, Material mat)
    {
        GameObject go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        int layer = LayerMask.NameToLayer(layerName);
        go.layer = layer >= 0 ? layer : gameObject.layer;
        go.transform.SetParent(transform, false);   // Same position/direction as the light (the cone extends along the light direction, +Z)

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;   // Dust stays inside the beam even when the light moves
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.ConeVolume;
        shape.randomDirectionAmount = 1f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.octaveCount = 2;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;

        // Fade in gradually when born and fade out gradually when dying
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 0.5f;
        // [2026-12-09] 셰이더가 먼지 한 알의 중심을 알 수 있게 Center 정보를 같이 넘김 (거리 흐림용)
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.Center,
        });
        return ps;
    }

    void Configure(ParticleSystem ps, int count, Vector2 size, float drift, Color dimColor, bool isBokeh)
    {
        bool spot = lightComp.type == LightType.Spot;
        float range = lightComp.range;
        float length = Mathf.Min(range * lengthRatio, maxLength);
        float start = Mathf.Min(startDistance, length * 0.5f);
        float half = Mathf.Clamp(lightComp.spotAngle * 0.5f * widthRatio, 1f, 85f);

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, Mathf.Max(lifetime.x, lifetime.y));
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, Mathf.Max(size.x, size.y));
        main.startColor = new ParticleSystem.MinMaxGradient(dimColor, Color.white);
        main.maxParticles = Mathf.Max(1, Mathf.CeilToInt(count * 1.3f));

        var emission = ps.emission;
        float avgLife = (lifetime.x + Mathf.Max(lifetime.x, lifetime.y)) * 0.5f;
        emission.rateOverTime = count / Mathf.Max(0.1f, avgLife);

        var shape = ps.shape;
        if (spot)
        {
            shape.shapeType = ParticleSystemShapeType.ConeVolume;
            shape.angle = half;
            shape.position = new Vector3(0f, 0f, start);
            shape.radius = Mathf.Max(0.01f, start * Mathf.Tan(half * Mathf.Deg2Rad));
            shape.length = Mathf.Max(0.1f, length - start);
            shape.rotation = Vector3.zero;
        }
        else
        {
            // Point light: fill inside a sphere around the light
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.position = Vector3.zero;
            shape.radius = Mathf.Max(0.1f, range * lengthRatio);
        }

        var noise = ps.noise;
        noise.strength = drift;
        noise.frequency = isBokeh ? driftFrequency * 0.5f : driftFrequency;
        noise.scrollSpeed = isBokeh ? 0.05f : 0.1f;

        // Each dust particle drifts slowly in its own direction (sway alone leaves them almost in place)
        float fs = isBokeh ? floatSpeed * 0.4f : floatSpeed;
        var vel = ps.velocityOverLifetime;
        vel.x = new ParticleSystem.MinMaxCurve(-fs, fs);
        vel.y = new ParticleSystem.MinMaxCurve(-fs, fs);
        vel.z = new ParticleSystem.MinMaxCurve(-fs, fs);

        ps.Play(true);
    }

    // Auto brightness: compute the amount of light reaching the middle of the beam and set the shader value so the dust reaches targetBrightness there
    void ApplyBrightness(ParticleSystem ps)
    {
        if (ps == null) return;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        if (autoBrightness)
        {
            bool spot = lightComp.type == LightType.Spot;
            float length = Mathf.Min(lightComp.range * lengthRatio, maxLength);
            float start = Mathf.Min(startDistance, length * 0.5f);
            float mid = spot ? start + (length - start) * 0.5f : Mathf.Max(0.5f, lightComp.range * lengthRatio * 0.5f);
            Color c = lightComp.color.linear * lightComp.intensity;   // URP computes in linear color
            float power = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float atMid = power / Mathf.Max(0.01f, mid * mid);          // Gets weaker in inverse proportion to the squared distance
            float gain = -Mathf.Log(1f - targetBrightness) / Mathf.Max(1e-4f, atMid);
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetFloat("_LightGain", gain);
            r.SetPropertyBlock(block);
        }
        else r.SetPropertyBlock(null);
    }
}
