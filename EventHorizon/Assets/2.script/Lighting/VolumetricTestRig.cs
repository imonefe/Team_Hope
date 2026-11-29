using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Test-only rig for volumetric lights.
/// - Does not touch positions or light values at all. (they stay exactly as set in the prefab)
/// - Only while playing, extends the shadow distance (the background is 70~150 away from the camera) and restores the original value when turned off.
/// </summary>
public class VolumetricTestRig : MonoBehaviour
{
    [Header("Shadow distance (applied only while playing)")]
    public bool overrideShadowDistance = true;
    public float shadowDistance = 200f;

    UniversalRenderPipelineAsset urp;
    float savedShadowDistance = -1f;

    void OnEnable()
    {
        urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (Application.isPlaying && overrideShadowDistance && urp != null)
        {
            savedShadowDistance = urp.shadowDistance;
            urp.shadowDistance = shadowDistance;
        }
    }

    void OnDisable()
    {
        if (urp != null && savedShadowDistance >= 0f)
        {
            urp.shadowDistance = savedShadowDistance;
            savedShadowDistance = -1f;
        }
    }
}
