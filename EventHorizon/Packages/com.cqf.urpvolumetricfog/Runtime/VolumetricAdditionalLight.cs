using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// This is a component that can be added to additional lights to set the parameters that will
/// affect how this light is considered for the volumetric fog effect.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Light), typeof(UniversalAdditionalLightData))]
public sealed class VolumetricAdditionalLight : MonoBehaviour
{
	#region Private Attributes

	[Tooltip("Higher positive values will make the fog affected by this light to appear brighter when directly looking to it, while lower negative values will make the fog to appear brighter when looking away from it. The closer the value is closer to 1 or -1, the less the brightness will spread. Most times, positive values higher than 0 and lower than 1 should be used.")]
	[Range(-1.0f, 1.0f)]
	[SerializeField] private float anisotropy = 0.25f;
	[Tooltip("Higher values will make fog affected by this light to appear brighter.")]
	[Range(0.0f, 16.0f)]
	[SerializeField] private float scattering = 1.0f;
	// [2026-11-29] 최대값을 1 → 64 로 늘림. 반지름은 "월드 거리(미터)" 단위라서 1 이면 빛 시작점 바로 앞 1칸만 막아 줌 -> 멀리 놓인 스포트라이트의 시작점이
	//   화면 위쪽에 걸릴 때 밝은 덩어리가 프레임마다 깜빡이는 걸 못 막았음. 값을 크게 주면 빛 시작점에서 그 거리까지 안개 빛을 서서히 줄여 깜빡임이 사라짐.
	[Tooltip("Sets a falloff radius (in world units) for this light. A higher value reduces noise towards the origin of the light. [2026-11-29] range widened to 64: far-away spot lights whose origin shows at the screen edge need a larger value (about 10~30) to stop the bright origin blob from flickering.")]
	[Range(0.0f, 64.0f)]
	[SerializeField] private float radius = 0.2f;

	#endregion

	#region Properties

	public float Anisotropy
	{
		get { return anisotropy; }
		set { anisotropy = Mathf.Clamp(value, -1.0f, 1.0f); }
	}

	public float Scattering
	{
		get { return scattering; }
		set { scattering = Mathf.Clamp(value, 0.0f, 16.0f); }
	}

	public float Radius
	{
		get { return radius; }
		set { radius = Mathf.Clamp(value, 0.0f, 64.0f); }   // [2026-11-29] 상한 1 → 64
	}

	#endregion
}