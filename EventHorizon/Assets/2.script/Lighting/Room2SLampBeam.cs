using UnityEngine;

/// <summary>
/// [2026-11-29] 근경 전광판 she3 아래로 쏘는 램프 빛 + 눈에 보이는 빛줄기 (Room2S_01_Mist 의 "Lamp_she3" 오브젝트에 붙어 있음).
///
///  · 같은 오브젝트의 Light(스폿) · VolumetricAdditionalLight(공기 속 빛줄기) · SpotLightDust(빛 속 먼지)를 이 컴포넌트 한 곳에서 조절한다.
///  · 모든 날씨에 어울리게 : 맑음에서는 은은하게 보이고, 방이 어두워질수록(이슬비 · 소나기) · 안개가 짙고 바닥이 젖을수록 조금씩 더 또렷해진다.
///    (너무 번지지 않도록 증폭 폭은 작게 잡아 둠. 아래 "날씨에 따른 변화" 슬라이더로 얼마나 반응할지 정함. 0 이면 날씨와 상관없이 항상 같음)
///  · 빛의 모양(퍼짐 각도 · 거리 · 방향)은 같은 오브젝트의 Light 컴포넌트에서 바꾼다 (Spot Angle · Range · 오브젝트 회전).
///    Light 의 Intensity 와 Color 는 아래 값이 덮어쓴다. VolumetricAdditionalLight 의 Scattering/Anisotropy 도 마찬가지.
///  · Light 의 Culling Mask 는 "Room3D"(빛 속 먼지 층)만 켜 둠 → 램프가 근경 벽 · 구조물을 하얗게 비추지 않고 공기 속 빛줄기만 보이게 한다.
///    벽에도 빛을 받게 하고 싶으면 Culling Mask 에 "근경"을 추가 (이때는 아래 램프 빛 세기를 많이 낮출 것).
///  · 플레이 중에 값을 바꾸면 바로 보인다. (플레이를 끄면 바꾼 값은 사라지므로, 마음에 드는 값을 찾았으면 플레이를 끈 뒤 같은 값을 다시 넣거나
///    Copy Component → Paste Component Values 를 쓴다.)
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(32200)]
public class Room2SLampBeam : MonoBehaviour
{
    [Header("켜기 / 끄기")]
    [Tooltip("끄면 램프 빛과 빛줄기가 모두 꺼짐")]
    public bool lampOn = true;

    [Header("램프 빛 (벽 · 구조물에 닿는 빛)")]
    [Tooltip("기본 빛 세기. 거리 제곱으로 약해지는 빛이라 값이 큼. 빛줄기 진하기는 이 값 x 아래 '빛줄기 기본 진하기'에 비례 (맑음에서 은은히 보이는 값이 기본)")]
    [Range(0f, 3000f)] public float intensity = 260f;
    [Tooltip("램프 빛 전체 배율 (1 = 기본). 빛줄기까지 한꺼번에 밝게/어둡게 하려면 이 값을 움직이면 됨")]
    [Range(0f, 3f)] public float brightness = 1f;
    [Tooltip("빛 색")]
    public Color color = new Color(1f, 0.92f, 0.78f, 1f);

    [Header("보이는 빛줄기 (공기 속 빛 번짐)")]
    [Tooltip("빛줄기의 기본 진하기 (VolumetricAdditionalLight 의 Scattering). 0 이면 빛줄기가 안 보이고 벽만 비춤")]
    [Range(0f, 16f)] public float beamScatter = 8f;
    [Tooltip("빛줄기 진하기 배율 (1 = 기본). 날씨 반응 · 깜빡임에 곱해짐")]
    [Range(0f, 4f)] public float beamVisibility = 1f;
    [Tooltip("빛줄기 방향성. 0 에 가까우면 사방으로 고르게, 1 에 가까우면 빛이 나오는 쪽에서 볼 때만 환함")]
    [Range(-1f, 1f)] public float beamAnisotropy = 0.25f;

    [Header("깜빡임 (오래된 전등 느낌)")]
    [Tooltip("평소 미세하게 흔들리는 정도 (0 = 일정한 빛)")]
    [Range(0f, 1f)] public float flicker = 0.1f;
    [Tooltip("흔들리는 빠르기")]
    [Range(0.2f, 5f)] public float flickerSpeed = 1f;
    [Tooltip("가끔 훅 꺼졌다 켜지는 정도 (0 = 없음, 1 = 자주). 꺼질 때 두세 번 연달아 깜빡이기도 함")]
    [Range(0f, 1f)] public float dropout = 0.15f;

    [Header("날씨에 따른 변화 (0 = 날씨와 상관없이 항상 같음)")]
    [Tooltip("방이 어두워질수록(비 · 소나기) 램프 빛을 더 세게 하는 정도")]
    [Range(0f, 2f)] public float darkBoost = 0.2f;
    [Tooltip("안개가 짙을수록 빛줄기를 더 진하게 하는 정도")]
    [Range(0f, 2f)] public float mistBoost = 0.2f;
    [Tooltip("바닥 · 구조물이 젖을수록 빛줄기를 더 진하게 하는 정도")]
    [Range(0f, 2f)] public float wetBoost = 0.1f;

    [Header("연결 (프리팹에 이미 걸려 있음 — 비어 있으면 같은 오브젝트에서 자동으로 찾음)")]
    public Light lampLight;
    public VolumetricAdditionalLight volumetric;
    public SpotLightDust dust;

    Room2SBrightness bright;
    float nextFind;
    float dark, mist, wet;                  // 날씨 값 (부드럽게 따라감)
    float dropTimer = 8f, dropLeft, dropDepth;
    int chain;

    void OnEnable()
    {
        if (lampLight == null) lampLight = GetComponent<Light>();
        if (volumetric == null) volumetric = GetComponent<VolumetricAdditionalLight>();
        if (dust == null) dust = GetComponent<SpotLightDust>();
        dropTimer = Random.Range(3f, 12f);
        dark = mist = wet = 0f;
    }

    void LateUpdate()
    {
        if (!Application.isPlaying || lampLight == null) return;

        // 날씨 값 읽기 (Room2SWeather 가 Room2SBrightness 에 넣어 줌. 날씨가 없으면 모두 0 = 변화 없음)
        if (bright == null && Time.unscaledTime >= nextFind) { nextFind = Time.unscaledTime + 1f; bright = GetComponentInParent<Room2SBrightness>(); }
        float tDark = 0f, tMist = 0f, tWet = 0f;
        if (bright != null)
        {
            tDark = Mathf.Clamp01((1.05f - bright.weatherBrightness) / 0.43f);     // 맑음 1.05 → 0, 이슬비 0.8 → 약 0.6, 소나기 0.62 → 1
            tMist = Mathf.Clamp01((bright.weatherMist - 0.85f) / 0.65f);          // 맑음 0.85 → 0, 소나기 1.45 → 약 0.9
            tWet = Mathf.Clamp01(bright.weatherWet);
        }
        float k = 1f - Mathf.Exp(-Time.deltaTime / 0.5f);   // 번개 번쩍임 같은 짧은 변화에 램프가 출렁이지 않게 0.5초에 걸쳐 따라감
        dark += (tDark - dark) * k; mist += (tMist - mist) * k; wet += (tWet - wet) * k;

        // 깜빡임
        float f = 1f;
        if (flicker > 0.001f)
        {
            float n = Mathf.PerlinNoise(Time.time * 6f * flickerSpeed, 7.3f);
            float dip = Mathf.Clamp01((n - 0.35f) / 0.65f);
            f -= flicker * dip * dip;
        }
        if (dropout > 0.001f)
        {
            dropTimer -= Time.deltaTime;
            if (dropLeft > 0f)
            {
                dropLeft -= Time.deltaTime;
                f *= 1f - dropDepth;
                if (dropLeft <= 0f && chain > 0) { chain--; dropTimer = Random.Range(0.06f, 0.18f); }
            }
            else if (dropTimer <= 0f)
            {
                dropLeft = Random.Range(0.04f, 0.16f);
                dropDepth = Random.Range(0.55f, 0.95f);
                if (chain <= 0) chain = Random.value < 0.5f ? Random.Range(1, 3) : 0;
                dropTimer = Random.Range(0.6f, 1.4f) * Mathf.Lerp(45f, 5f, dropout);
            }
        }

        // 적용
        float on = lampOn ? 1f : 0f;
        float lampMul = on * brightness * (1f + darkBoost * dark) * f;
        bool lit = lampMul > 0.002f;
        if (lampLight.enabled != lit) lampLight.enabled = lit;
        lampLight.intensity = intensity * lampMul;
        lampLight.color = color;
        if (volumetric != null)
        {
            float beam = beamScatter * beamVisibility * on
                         * (1f + mistBoost * mist) * (1f + wetBoost * wet) * (1f + 0.5f * darkBoost * dark)
                         * Mathf.Lerp(1f, f, 0.8f);
            volumetric.Scattering = beam;
            volumetric.Anisotropy = beamAnisotropy;
        }
    }
}
