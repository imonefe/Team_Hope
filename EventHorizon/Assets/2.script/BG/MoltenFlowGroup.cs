using UnityEngine;

/// <summary>
/// [2026-11-27 added] Molten stream group controller - adjusts every molten stream (MoltenFlow) under this object at once.
/// Changing viscosity, color, glow, flow speed and floor height here is reflected immediately in the editor too.
/// - Viscosity: higher = thicker streams, slower flow, longer and smoother patterns, and less thinning as they fall
/// - Colors are overridden per renderer without touching the material, so other users of the same material are unaffected
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class MoltenFlowGroup : MonoBehaviour
{
    [Range(0f, 1f)] public float viscosity = 0.75f;

    public Color goldColor = new Color(1f, 0.58f, 0.12f);
    public Color hotColor = new Color(1f, 0.9f, 0.5f);
    public Color crustColor = new Color(0.2f, 0.07f, 0.02f);
    [Range(0f, 10f)] public float glow = 2.5f;
    [Range(0f, 1f)] public float crustAmount = 0.3f;

    [Range(0f, 3f)] public float flowSpeed = 1f;
    [Range(0f, 1f)] public float bulge = 0.35f;
    [Range(0.2f, 5f)] public float patternScale = 1.5f;
    [Range(0f, 1f)] public float gloss = 0.85f;

    [Range(0.3f, 2.5f)] public float widthScale = 1f;

    public float floorHeight = -10f; // Y relative to this object
    public bool puddle = true;
    [Range(0.2f, 5f)] public float puddleSize = 1.2f;

    static readonly int IdGold = Shader.PropertyToID("_GoldColor");
    static readonly int IdHot = Shader.PropertyToID("_HotColor");
    static readonly int IdCrust = Shader.PropertyToID("_CrustColor");
    static readonly int IdGlow = Shader.PropertyToID("_Glow");
    static readonly int IdVisc = Shader.PropertyToID("_Viscosity");
    static readonly int IdSpeed = Shader.PropertyToID("_FlowSpeed");
    static readonly int IdCrustAmount = Shader.PropertyToID("_CrustAmount");
    static readonly int IdPattern = Shader.PropertyToID("_PatternScale");
    static readonly int IdBulge = Shader.PropertyToID("_Bulge");
    static readonly int IdGloss = Shader.PropertyToID("_Gloss");
    static readonly int IdSeed = Shader.PropertyToID("_Seed");

    MaterialPropertyBlock mpb;
    bool dirty;

    void OnValidate()
    {
        dirty = true;
#if UNITY_EDITOR
        // Rebuild right away when a value changes in the inspector (building a mesh directly inside OnValidate logs a warning, so it is deferred by one beat)
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && dirty) Refresh(); };
#endif
    }

    void Update()
    {
        if (dirty) Refresh();
    }

    /// <summary>Rebuilds the streams below with the current values. Call this if you change values from a script.</summary>
    public void Refresh()
    {
        dirty = false;
        var flows = GetComponentsInChildren<MoltenFlow>(true);
        for (int i = 0; i < flows.Length; i++) flows[i].Rebuild();
    }

    /// <summary>Applies color/viscosity values to one stream's renderer (overrides without touching the material)</summary>
    public void ApplyTo(Renderer r, int seed)
    {
        if (r == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        r.GetPropertyBlock(mpb);
        mpb.SetColor(IdGold, goldColor);
        mpb.SetColor(IdHot, hotColor);
        mpb.SetColor(IdCrust, crustColor);
        mpb.SetFloat(IdGlow, glow);
        mpb.SetFloat(IdVisc, viscosity);
        mpb.SetFloat(IdSpeed, flowSpeed);
        mpb.SetFloat(IdCrustAmount, crustAmount);
        mpb.SetFloat(IdPattern, patternScale);
        mpb.SetFloat(IdBulge, bulge);
        mpb.SetFloat(IdGloss, gloss);
        mpb.SetFloat(IdSeed, seed * 7.31f);
        r.SetPropertyBlock(mpb);
    }

    void OnDrawGizmosSelected()
    {
        // Draw the floor height as a flat quad for each stream
        var flows = GetComponentsInChildren<MoltenFlow>();
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        foreach (var f in flows)
        {
            if (f.points == null || f.points.Count == 0) continue;
            Vector3 end = transform.InverseTransformPoint(f.transform.TransformPoint(f.points[f.points.Count - 1]));
            end.y = floorHeight;
            Gizmos.matrix = transform.localToWorldMatrix;
            float s = Mathf.Max(0.5f, puddleSize) * 2f;
            Gizmos.DrawWireCube(end, new Vector3(s, 0f, s));
        }
        Gizmos.matrix = Matrix4x4.identity;
    }
}
