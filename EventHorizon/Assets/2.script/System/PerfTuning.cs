using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// [2026-12-04] 빌드 성능 조절 — 씬에 놓을 필요 없음 (게임이 시작되면 스스로 한 번 실행).
///
/// 에디터에서는 아무것도 하지 않는다 (실행 중에 렌더 설정 에셋을 바꾸면 에디터에서는 파일에 저장돼 버리기 때문).
///
/// 웹 빌드(WebGL)에서만:
///  - 게임 화면을 80% 크기로 그린 뒤 늘려서 보여 줌 (그릴 점이 36% 줄어듦. 화면에 붙는 UI 는 원래 크기 그대로라 글자는 안 흐려짐)
///  - 그림자를 그리는 거리 상한 30
/// PC 빌드: 값은 그대로 두고, 프레임 상한만 모니터 주사율에 맞춤 (쓸데없이 수백 프레임을 그리며 열을 내지 않게)
///
/// 값은 아래 상수에서 조절. 웹 화면이 흐려 보이면 WebRenderScale 을 0.9 나 1 로 올린다.
/// </summary>
public static class PerfTuning
{
    const float WebRenderScale = 0.8f;
    const float WebShadowDistance = 30f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
#if !UNITY_EDITOR
        var urp = (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
        if (Application.platform == RuntimePlatform.WebGLPlayer)
        {
            if (urp != null)
            {
                urp.renderScale = WebRenderScale;
                urp.shadowDistance = Mathf.Min(urp.shadowDistance, WebShadowDistance);
            }
            Debug.Log("[성능] 웹 빌드 설정 적용: 화면 배율 " + WebRenderScale + " · 그림자 거리 " + (urp != null ? urp.shadowDistance : 0f));
        }
        else
        {
            // 수직 동기화가 꺼져 있을 때만 상한을 둠 (켜져 있으면 유니티가 주사율에 맞춤)
            if (QualitySettings.vSyncCount == 0)
            {
                int hz = Screen.currentResolution.refreshRate;
                Application.targetFrameRate = hz >= 30 ? hz : 60;
            }
        }
#endif
    }
}
