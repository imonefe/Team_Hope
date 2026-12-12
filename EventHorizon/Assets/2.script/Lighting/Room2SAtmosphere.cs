using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


/// <summary>
/// [2026-11-26] Room2S_01 분위기 연출 한 곳에서 조절하기 (방 프리팹 최상위에 붙어 있음).
/// [2026-11-29] 옵션 정리 — 안 쓰는 기술 옵션은 고정값으로 돌리고, 안개는 "안개 높이" 하나로 모든 겹을 맞추도록 바꿈.
///
///  1. 안개       — 바닥에 깔리는 흐르는 안개. 위 "안개 — 전체" 값(진하기 · 색 · 높이 · 옅어지는 정도 · 층 경계 흐림 · 무늬)이 모든 겹에 같이 적용됨
///  2. 안개 겹     — 거리별 안개: 타일맵 뒤(캐릭터 뒤) · 타일맵~근경 사이(여러 장) · 근경 옆 · 먼 배경 · 캐릭터 앞.
///                  모든 겹의 윗면은 "안개 높이" 를 원근에 맞춰 정렬해서, 바닥에서는 하나의 띠로 보이고 높이 올라가면 안개 바다처럼 이어짐
///  3. 대기 안개막 · 빛무리 / 원경 안개막 — 먼 배경 색감 (하늘 쪽, 값은 그대로)
///  4. 빛줄기 · 공기 안개 · 원경 실루엣 · 하늘 · 방향광 · 전광판 빛번짐
///  (맵 전체 밝기는 같은 방 프리팹의 Room2SBrightness — 이 스크립트의 안개 · 하늘 · 방향광도 그 값을 따라감)
///  [2026-11-27] 날씨(Room2SWeather)가 켜져 있으면 안개 진하기 · 흐르는 속도 · 빛줄기 밝기 · 색조도 날씨에 따라 변함
///
/// 모두 "플레이 중"에 적용된다. 플레이 중에 아래 값을 바꾸면 바로 보인다. (플레이를 끄면 바꾼 값은 사라지므로,
/// 마음에 드는 값을 찾았으면 플레이를 끈 뒤 같은 값을 다시 넣거나 Copy Component → Paste Component Values 를 쓰면 된다.)
/// 방 프리팹 안의 빛 · 안개 볼륨 원본 값은 건드리지 않는다. (플레이 중 복사본만 바꿈)
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(32000)]
public class Room2SAtmosphere : MonoBehaviour
{
    // ═══════════════════════════════════════════════════════════════ 1. 안개 — 전체
    [Header("1. 안개 — 전체 (모든 안개 겹에 같이 적용)")]
    [KoLabel("안개 켜기", "끄면 바닥 안개가 전부 사라짐")]
    public bool mistEnabled = true;
    [KoLabel("진하기", "안개 전체 진하기. 0 = 없음, 1 = 기본, 2 이상 = 아주 자욱", 0f, 3f)]
    public float mistIntensity = 1.15f;
    [KoLabel("색", "안개 색 (회색빛 도는 연한 녹회색)")]
    public Color mistColor = new Color(0.50f, 0.56f, 0.51f, 1f);
    [KoLabel("바닥 높이 (월드 y)", "안개가 가장 진한 바닥의 월드 높이. 이 높이 아래가 가장 진하고 위로 갈수록 옅어짐. Scene 에서 방을 선택하면 하늘색 선으로 표시됨")]
    public float mistFloorY = 31.96f;
    [KoLabel("안개 높이", "★ 바닥에서 안개 윗면까지의 높이(월드 단위). 모든 안개 겹(타일맵 뒤 · 사이 · 근경 옆 · 먼 배경)의 윗면이 이 값 하나에 맞춰 정렬됨. 클수록 키 높은 안개. Scene 에서 방을 선택하면 연한 하늘색 선으로 표시됨")]
    public float mistHeight = 3.0f;
    [KoLabel("위로 옅어지는 정도", "작으면 위까지 진하게, 크면 바닥에만 낮게 깔림", 0.3f, 4f)]
    public float mistFalloff = 1.8f;
    [KoLabel("층 경계 흐림 (전체)", "★ 모든 안개 겹의 윗면 경계선(구름 같은 윗가장자리)을 한꺼번에 흐리게. 0 = 겹마다 따로 정한 기본 흐림, 1 = 경계가 보이지 않게 아주 부드럽게. 1에 가까울수록 경계가 사라지지만 안개가 위쪽보다 아래쪽에 더 모여 보임", 0f, 1f)]
    public float mistEdgeSoftAll = 1f;
    [KoLabel("구름 같은 정도", "0 = 균일한 막, 1 = 구름처럼 뭉치고 갈라짐", 0f, 1f)]
    public float mistWispiness = 0.9f;
    [KoLabel("무늬 크기", "뭉게뭉게 무늬 크기 (클수록 잘고, 작을수록 큰 덩어리)")]
    public float mistScale = 0.5f;
    [KoLabel("흐르는 속도", "안개가 흘러가는 속도 (음수면 반대 방향)")]
    public float mistSpeed = 0.35f;

    // ═══════════════════════════════════════════════════════════════ 2. 안개 겹
    [Header("2. 안개 겹 — 거리별 진하기 (카메라에서 가까운 것부터: 캐릭터 앞 → 타일맵 뒤 → 사이 → 근경 옆 → 먼 배경)")]
    [KoLabel("캐릭터 앞 안개 진하기", "캐릭터(타일맵) 앞을 지나는 낮은 안개 배율 (0 = 없음). 크면 캐릭터 발이 안개에 잠김", 0f, 2f)]
    public float mistFrontOfPlayer = 0.35f;
    [KoLabel("캐릭터 앞 안개 높이", "캐릭터 앞 안개의 높이 (월드 단위, 캐릭터 키 ≈ 2.5). 1 = 발목~무릎. 날씨 패널(빛·공기 탭)의 '앞 안개 높이'가 이 값을 덮어씀. 0 이하면 '안개 높이'의 0.6배", 0f, 6f)]
    public float frontFogHeight = 1.1f;
    [KoLabel("타일맵 뒤 안개 진하기", "타일맵 바로 뒤 · 캐릭터 뒤를 지나는 안개 배율 (0 = 없음)", 0f, 2f)]
    public float mistBehindPlayer = 1f;
    [KoLabel("사이 안개 겹 수 (타일맵~근경)", "★ 타일맵과 근경 사이 빈 공간에 깔리는 안개 겹 수. 많을수록 근경 · 타일맵 쪽이 안개에 이어져 보임 (카메라가 높을 때 안개 윗선 사이가 비어 보이는 것을 메움). 0 = 없음", 0f, 6f)]
    public int midLayers = 3;
    [KoLabel("사이 안개 진하기 (겹 하나당)", "사이 안개 한 겹의 진하기 배율. 겹 수를 늘렸을 때 너무 자욱하면 줄이기", 0f, 2f)]
    public float midWeight = 0.4f;
    [KoLabel("근경 옆 안개 켜기", "근경 모델(철골 · 파이프 · 계단) 바로 옆 거리에 깔리는 안개. 끄면 사라짐")]
    public bool nearMistEnabled = true;
    [KoLabel("근경 옆 안개 진하기", "근경 옆 안개 한 겹의 진하기 배율", 0f, 2f)]
    public float nearMistWeight = 0.7f;
    [KoLabel("근경 앞 안개 진하기", "★ [2026-11-29] 근경 모델들보다 카메라 쪽(맨 앞)에 한 겹 더 깔리는 낮은 안개 배율. 근경 · 타일맵 바닥 쪽 구조물이 안개 속에서 덜 비쳐 보이게 가려 줌. 0 = 없음", 0f, 2f)]
    public float nearFrontMistWeight = 1.1f;      // [2026-11-29] 0.55 → 1.1 (아래 '꽉 채움' 과 함께 근경 바닥 쪽 모델이 안개 사이로 비치지 않게 — 실제 화면에서 윤곽 단차가 거의 안 보이는 값으로 맞춤)
    [KoLabel("근경 앞 안개 꽉 채움", "★ [2026-11-29] 근경 앞 안개를 '낮은 곳까지 빈틈없이 꽉 찬 두터운 안개벽'으로 만드는 정도. 0 = 다른 안개처럼 구름 무늬 구멍이 뚫림, 1 = 구멍 없이 바닥부터 윗부분 가까이까지 꽉 참. 크면 근경 바닥 쪽 모델의 윤곽 · 줄무늬가 안 비침", 0f, 1f)]
    public float nearFrontSolid = 0.9f;
    [KoLabel("근경 앞 안개 높이 배율", "근경 앞 안개의 윗면 높이 = '안개 높이' × 이 값. 작을수록 바닥에만 낮게 깔림", 0.2f, 1.5f)]
    public float nearFrontHeightMul = 0.8f;
    [KoLabel("먼 안개 겹 수", "배경 뒤쪽(중경 · 원경) 안개 겹 수. 많을수록 깊이감이 생김", 0f, 5f)]
    public int mistBackLayers = 3;
    [KoLabel("먼 안개 진하기", "먼 안개 한 겹의 진하기 배율", 0f, 2f)]
    public float mistBackWeight = 0.55f;
    [KoLabel("먼 안개 높이 배율", "먼 안개 겹의 두께 배율 (바닥에 서 있을 때 기준). 1 = '안개 높이' 그대로, 작을수록 먼 안개가 낮게 깔림", 0.1f, 3f)]
    public float mistBackHeight = 1f;

    [Header("   높이 올라갔을 때 (높은 발판에 올라가면 아래에 깔린 안개 바다가 내려다보임)")]
    [KoLabel("올라갔을 때 안개 두께 배율", "카메라가 바닥 기준보다 높이 올라갔을 때 안개 바다의 두께 배율. 클수록 높은 발판에서 내려다본 안개가 자욱하게 차오름. 바닥에 서 있을 때는 영향 없음", 1f, 6f)]
    public float mistHighHeight = 2.6f;
    [KoLabel("올라갔을 때 안개 진하기 배율", "카메라가 높이 올라갔을 때 안개 바다의 진하기 배율. 바닥에 서 있을 때는 영향 없음", 1f, 4f)]
    public float mistHighWeight = 2.0f;

    [Header("   2D 안개 그리는 순서 (Default 레이어 Sorting Order — 타일맵은 Grund 1004 / Platform 1003 / trap 1002, 문 2000, 캐릭터 4000)")]
    [KoLabel("타일맵 뒤 안개 순서", "캐릭터 뒤 2D 안개의 Sorting Order. 타일맵 뒤로 보내려면 1002보다 작게(기본 1000), 타일맵 위로 올리려면 1005~1999 사이 또는 3000")]
    public int mistBehindOrder = 1000;
    [KoLabel("캐릭터 앞 안개 순서", "캐릭터 앞을 지나는 안개의 Sorting Order. 캐릭터(4000)보다 커야 캐릭터를 덮음")]
    public int mistFrontOrder = 4500;

    [Header("   근경 안개막 (맑을 때 모델 질감 순화) — 날씨 패널 '전광판·질감' 탭의 '질감 순화' 값과 곱해짐")]
    [KoLabel("근경 안개막 켜기", "근경 모델 바로 앞에 화면 크기의 아주 옅은 안개막을 깔아 모델 질감이 쨍하게 도드라지는 것을 줄임 (2D 캐릭터 · 타일맵은 영향 없음). 날씨의 '질감 순화' 값이 0 이면 아무 일도 안 함")]
    public bool nearVeilEnabled = true;
    [KoLabel("근경 안개막 최대 진하기", "날씨 '질감 순화' 가 1 일 때의 막 진하기 (0~1). 너무 크면 근경이 뿌옇게 떠 보임", 0f, 0.6f)]
    public float nearVeilMax = 0.22f;

    // ═══════════════════════════════════════════════════════════════ 고정값 (예전엔 인스펙터에 있던 기술 옵션 — 쓰던 값으로 고정)
    const float mistStretch = 1f;                       // 안개 무늬 가로 늘임
    const float mistSmoke = 0.9f;                       // 캐릭터 앞 · 뒤 2D 안개를 연기 올 모양으로 그리는 정도
    const float mistBackNear = 70f, mistBackFar = 260f; // 먼 안개 겹이 놓이는 카메라 거리 (가까운 쪽 / 먼 쪽)
    const float mistRefCamHeight = 1.02f;               // 바닥에 서 있을 때 카메라가 바닥보다 높은 정도 (정렬 기준)
    const float mistHighRamp = 5f;                      // 이만큼 올라가면 "올라갔을 때" 배율이 100%
    const string nearGroupName = "근경";                // 근경 모델 그룹 이름
    const float nearMistFallbackDepth = 100f;           // 근경 그룹을 못 찾았을 때 쓰는 거리
    const float nearMistDepthOffset = 0f, nearMistSpread = 20f;
    const int nearMistLayers = 2;
    const float midFirstMul = 1.3f;                     // 사이 안개 첫 겹 = 타일맵 평면 거리의 이 배
    const float thickMul = 1.6f;                        // 사이 · 근경 옆 안개 두께 = 안개 높이 × 원근 배율 × 이 값 (윗면에서 아래로 부드럽게 가득 차는 두께)

    // ═══════════════════════════════════════════════════════════════ 1-b. 대기 안개막 · 빛무리 (먼 배경 색감 — 값은 그대로)
    [Header("3-a. 대기 안개막 · 빛무리 (Haze Veil & Glow) — 먼 배경 전체를 옅은 회녹색으로 덮고 한쪽에 따뜻한 빛번짐")]
    [Tooltip("끄면 안개막과 빛무리가 사라짐")]
    public bool veilEnabled = true;
    [Tooltip("회녹색 막 색")]
    public Color veilColor = new Color(0.32f, 0.36f, 0.31f, 1f);
    [Tooltip("막 진하기. 0 = 없음. 클수록 먼 구조물이 뿌옇게 회녹색으로 묻힘")]
    [Range(0f, 1f)] public float veilAmount = 0.15f;
    [Tooltip("아래쪽을 더 진하게 하는 정도 (0 = 균일)")]
    [Range(0f, 1f)] public float veilBottomBias = 0.4f;
    [Tooltip("빛무리 색 (레퍼런스: 오른쪽 위의 따뜻한 베이지)")]
    public Color glowColor = new Color(0.78f, 0.74f, 0.62f, 1f);
    [Tooltip("빛무리 밝기. 0 = 없음")]
    [Range(0f, 3f)] public float glowIntensity = 0.22f;
    [Tooltip("빛무리 중심 위치 (화면 기준 0~1, (1,1) = 오른쪽 위)")]
    public Vector2 glowCenter = new Vector2(0.84f, 0.58f);
    [Tooltip("빛무리 크기 (화면 기준 가로 / 세로)")]
    public Vector2 glowSize = new Vector2(0.85f, 0.75f);
    [Tooltip("막 · 빛무리에 구름 같은 얼룩을 넣는 정도")]
    [Range(0f, 1f)] public float veilCloudiness = 0.5f;
    const float veilDepth = 112f;                       // 안개막이 놓이는 카메라 거리 (근경은 막 앞에 있어 검게 유지, 중경 · 하늘은 막으로 덮임)
    const float veilCloudScale = 2.5f, veilCloudSpeed = 0.015f, glowFalloff = 1.4f;

    // ═══════════════════════════════════════════════════════════════ 1-c. 원경 안개막 (하늘 그라디언트 — 값은 그대로)
    [Header("3-b. 원경 안개막 (Far Veil) — 컨셉아트 하늘처럼 위는 어둡고 아래는 밝은 그라디언트로 먼 배경을 덮음")]
    [Tooltip("끄면 원경 안개막이 사라지고 원경 실루엣은 다시 안개막과 상관없이 검게 보임")]
    public bool farVeilEnabled = true;
    [Tooltip("막 진하기. 1 = 뒤의 원경이 완전히 가려짐, 0.85 = 실루엣만 겨우 보임, 0 = 막 없음")]
    [Range(0f, 1f)] public float farVeilAmount = 0.88f;
    [Tooltip("그라디언트 맨 위 색 (컨셉아트: 거의 검은 차콜)")]
    public Color farVeilTop = new Color(0.07f, 0.075f, 0.07f, 1f);
    [Tooltip("그라디언트 중간 색 (컨셉아트: 어두운 회녹색)")]
    public Color farVeilMid = new Color(0.20f, 0.22f, 0.20f, 1f);
    [Tooltip("그라디언트 맨 아래 색 (컨셉아트: 안개와 이어지는 밝은 회녹색)")]
    public Color farVeilBottom = new Color(0.33f, 0.35f, 0.31f, 1f);
    [Tooltip("중간 색이 놓이는 높이 (0 = 맨 위, 1 = 맨 아래)")]
    [Range(0.05f, 0.95f)] public float farVeilMidPos = 0.5f;
    [Tooltip("막에 구름 같은 얼룩을 넣는 정도 (0 = 깨끗한 그라디언트)")]
    [Range(0f, 1f)] public float farVeilCloudiness = 0.15f;
    const float farVeilDepth = 195f;                    // 원경 안개막이 놓이는 카메라 거리 (중경보다 멀고 원경보다 가까움)

    // ═══════════════════════════════════════════════════════════════ 4-a. 빛줄기
    [Header("4-a. 빛줄기 (Light Shafts) — LightShafts 묶음의 스포트라이트들")]
    [Tooltip("끄면 빛줄기가 모두 꺼짐")]
    public bool shaftsEnabled = true;
    [Tooltip("빛줄기 밝기 배율 (1 = 프리팹에 둔 값)")]
    [Range(0f, 4f)] public float shaftIntensity = 1.25f;
    [Tooltip("빛줄기 길이 배율 (빛의 Range). 클수록 멀리까지 뻗음")]
    [Range(0.1f, 3f)] public float shaftLength = 1f;
    [Tooltip("빛줄기 굵기 배율 (빛의 Spot Angle)")]
    [Range(0.3f, 2.5f)] public float shaftWidth = 1f;
    [Tooltip("가장자리 부드러움. 0 = 칼로 자른 듯 선명, 1 = 아주 흐릿")]
    [Range(0f, 1f)] public float shaftSoftness = 0.4f;
    [Tooltip("빛줄기 전체를 옆으로 옮김 (월드 단위, 양수 = 오른쪽). 방향은 그대로, 빛줄기가 화면에 걸리는 위치만 바뀜")]
    public float shaftShiftX = -14f;
    [Tooltip("빛줄기 색 (프리팹에 둔 색에 곱함). 흰색 = 그대로")]
    public Color shaftTint = new Color(1f, 0.97f, 0.89f, 1f);
    const float shaftTilt = 0f, shaftShiftY = 0f, shaftSpread = 1.1f, shaftScattering = 1f, shaftAnisotropy = 0.25f;   // 빛줄기 방향 · 간격 · 공기 반응
    const bool shaftShadows = true, shaftForceShadows = false, shaftDust = true;                                      // 그림자 · 먼지

    [Header("   공기 안개 (Volumetric Fog) — 빛줄기가 보이는 바탕")]
    [Tooltip("공기 안개 밀도. 클수록 빛줄기가 진하지만 화면이 뿌옇고 어두워짐")]
    [Range(0f, 1f)] public float hazeDensity = 0.25f;
    // [2026-12-09] 진짜 공기 안개(볼류메트릭 포그)는 무거워서 기본으로 끔. 빛줄기는 조명에 붙은 FakeLightBeam(납작한 가짜 빛줄기)이 대신 그린다
    [Tooltip("켜면 이 방은 진짜 공기 안개(볼류메트릭 포그)를 쓴다 — 무거움. 꺼 두면 조명의 FakeLightBeam 이 빛줄기를 대신 그림 (전체 스위치 VolumetricFogSwitch 가 켜져 있으면 이 값과 상관없이 진짜 안개)")]
    public bool volumetricFog = false;
    const bool controlVolume = true, hazeMainLight = false;
    const float hazeDistance = 260f, hazeAttenuation = 400f, hazeBaseHeight = 0f, hazeMaxHeight = 200f;
    const int hazeSteps = 96, hazeBlur = 2;

    // ═══════════════════════════════════════════════════════════════ 4-b. 원경 실루엣
    [Header("4-b. 원경 실루엣 (Far Silhouette)")]
    [Tooltip("끄면 원래 재질 그대로")]
    public bool silhouetteEnabled = true;
    [Tooltip("실루엣 색 (거의 검정). 이 색 그대로 보임 — 빛을 받지 않음")]
    public Color silhouetteColor = new Color(0.012f, 0.016f, 0.016f, 1f);
    [HideInInspector] public string farGroupName = "원경";                                   // 원경 그룹 이름 (재질 없는 모델을 자동으로 실루엣으로)
    [HideInInspector] public List<Renderer> silhouetteRenderers = new List<Renderer>();      // 무조건 실루엣으로 둘 모델 (Room2SLookSetup 이 채움)
    const bool silhouetteCastShadow = false, autoFindFarRenderers = true;

    // ═══════════════════════════════════════════════════════════════ 4-c. 하늘
    [Header("4-c. 하늘 (Sky) — 이 방에서만 StageSkyboxColor 값을 덮어씀")]
    [Tooltip("끄면 2스테이지 기본 하늘 색 그대로")]
    public bool skyEnabled = true;
    [Tooltip("하늘 전체 색조 (하늘 그림에 곱해짐 — 가장 크게 보이는 색)")]
    public Color skyTint = new Color(0.27f, 0.26f, 0.22f, 0.5f);
    [Tooltip("아래쪽 안개 색")]
    public Color skyFogColor = new Color(0.36f, 0.36f, 0.32f, 0.5f);
    [Tooltip("위쪽 안개 색")]
    public Color skyTopFogColor = new Color(0.30f, 0.29f, 0.25f, 0.5f);
    [Tooltip("태양 쪽 번짐 색 (오른쪽 따뜻한 베이지)")]
    public Color skyMieTint = new Color(0.62f, 0.56f, 0.42f, 0.5f);
    [Tooltip("하늘 밝기 배율")]
    [Range(0f, 3f)] public float skyExposure = 1.4f;

    // ═══════════════════════════════════════════════════════════════ 4-d. 입체감 조명
    [Header("4-d. 입체감 조명 (Key Light) — 오른쪽 위에서 오는 방향광. 중경 · 근경 모델링의 면과 굴곡이 살아남")]
    [Tooltip("끄면 방향광이 없어짐 (환경광만 남아 평평해 보임)")]
    public bool keyLightEnabled = true;
    [Tooltip("방향광 색")]
    public Color keyColor = new Color(1f, 0.90f, 0.72f, 1f);
    [Tooltip("방향광 세기. 크면 빛 받는 면은 밝아지고 어두운 면과 대비가 커짐. 2D 타일 · 캐릭터도 이 빛을 조금 받아 밝아지므로, 너무 밝으면 Room Lighting 의 Ambient Color 를 같이 낮추면 균형이 맞음")]
    [Range(0f, 3f)] public float keyIntensity = 1.2f;
    [Tooltip("빛이 향하는 방향 (회전값 X · Y · Z). 기본값은 오른쪽 위 앞쪽에서 왼쪽 아래 안쪽으로 비춤. Y 가 -90 에 가까울수록 옆에서, 0 에 가까울수록 정면에서 비춤 (정면이면 평평해짐)")]
    public Vector3 keyEuler = new Vector3(28f, -68f, 0f);
    [Tooltip("그림자까지 그림 (더 입체적이지만 무거움)")]
    public bool keyShadows = false;

    // ═══════════════════════════════════════════════════════════════ 4-e. 전광판 빛번짐
    [Header("4-e. 전광판 빛번짐 (Billboard Glow) — 근경 전광판 둘레로 은은하게 퍼지는 빛")]
    [Tooltip("끄면 빛번짐이 사라짐")]
    public bool billboardGlowEnabled = true;
    [Tooltip("빛이 나는 전광판 오브젝트 이름 (쉼표로 구분). 방 프리팹 아래에서 이 이름의 모델을 찾음")]
    public string billboardNames = "she,she2,she3";
    [Tooltip("빛 색")]
    public Color billboardGlowColor = new Color(0.55f, 0.75f, 0.85f, 1f);
    [Tooltip("빛 밝기. 0 = 없음. 은은하게 하려면 0.3~0.8")]
    [Range(0f, 4f)] public float billboardGlowIntensity = 0.4f;
    [Tooltip("빛이 퍼지는 범위 (전광판 크기의 몇 배까지). 클수록 넓게 번짐")]
    [Range(1.1f, 5f)] public float billboardGlowSize = 1.9f;
    [Tooltip("바깥으로 갈수록 옅어지는 정도. 작으면 넓고 흐릿하게, 크면 전광판 가까이에만")]
    [Range(0.5f, 8f)] public float billboardGlowFalloff = 2.2f;
    [Tooltip("전광판 면 위에 덧칠하는 정도 (0 = 면 위는 그대로, 1 = 가장자리와 같은 밝기)")]
    [Range(0f, 1f)] public float billboardGlowInner = 0.3f;
    [Tooltip("지직거리는 깜빡임 (0 = 일정)")]
    [Range(0f, 1f)] public float billboardFlicker = 0.12f;
    [Tooltip("★ [2026-11-29] 켜면 빛이 전광판 모델 면 '안쪽'(테두리 안)에서만 나고 패널 밖으로 번지지 않음. 끄면 예전처럼 둘레 바깥으로 번짐 (이때는 위 '퍼지는 범위'가 쓰임)")]
    public bool billboardGlowInsideOnly = true;
    [Tooltip("테두리에서 안쪽으로 빛이 차오르는 폭 (전광판 짧은 변 절반 대비 비율). 클수록 안쪽 깊이까지 빛남 — '안쪽만' 일 때 쓰임")]
    [Range(0.02f, 1f)] public float billboardGlowRimWidth = 0.3f;
    // ═══════════════════════════════════════════════════════════════ 연결 (건드리지 않아도 됨)
    [Header("연결 — 건드리지 않아도 됨 (비어 있으면 해당 연출이 꺼짐)")]
    [Tooltip("안개 셰이더 재질 (Atmosphere 폴더의 Room2S_Mist)")]
    public Material mistMaterial;
    [Tooltip("안개막 셰이더 재질 (Atmosphere 폴더의 Room2S_Haze)")]
    public Material veilMaterial;
    [Tooltip("실루엣 재질 (Atmosphere 폴더의 Room2S_Silhouette — 빛을 받지 않는 Unlit)")]
    public Material silhouetteMaterial;
    [Tooltip("빛번짐 셰이더 재질 (Atmosphere 폴더의 Room2S_Glow). 비워 두면 에디터에서는 자동으로 찾음")]
    public Material glowMaterial;
    [Tooltip("빛줄기 스포트라이트들이 들어 있는 부모 오브젝트 (LightShafts). 이 안의 모든 Light 를 조절함")]
    public Transform shaftsRoot;
    [Tooltip("씬에 안개 볼륨이 없으면 자동으로 임시 볼륨을 만들므로 비워 둬도 됨")]
    public Volume volume;


    // ═══════════════════════════════════════════════════════════════ 내부
    class GlowHalo
    {
        public Renderer target; public GameObject go; public Transform t; public MeshRenderer mr; public Material mat; public float seed;
        public Mesh mesh;    // [2026-11-29] 전광판 모델 메시 (MeshRenderer 일 때) — '안쪽만' 모드는 이 메시 면 위에 그대로 덧그려서 패널 밖으로 새지 않음
    }

    class MistLayer
    {
        public GameObject go; public Transform t; public MeshRenderer mr; public Material mat;
        public bool is3D; public float depth; public float weight; public float seed; public float speedMul;
        public float phase;     // [2026-11-27] 흐르는 위상 (속도를 매 프레임 더해 쌓음 — 속도가 바뀌어도 무늬가 튀지 않음)
        public int nearIdx;     // 사이 · 근경 옆 안개의 몇 번째 겹인지
        public int kind;        // [2026-11-29] 겹 종류 (KBack / KMid / KNear / KBehind2D / KFront2D)
    }
    const int KBack = 0, KMid = 1, KNear = 2, KBehind2D = 3, KFront2D = 4, KNearFront = 5;   // [2026-11-29]

    class ShaftState
    {
        public Light light; public VolumetricAdditionalLight vol; public SpotLightDust dust;
        public float intensity, range, angle, scattering; public Color color; public LightShadows shadows; public Quaternion localRot; public Vector3 localPos;
    }

    readonly List<MistLayer> layers = new List<MistLayer>();
    readonly List<ShaftState> shafts = new List<ShaftState>();
    readonly List<Renderer> sil = new List<Renderer>();
    GameObject mistRoot;
    GameObject keyGo; Light keyLight;
    GameObject fogGo; Volume fogOwn; VolumeProfile fogProfile; float nextVolumeFind;
    Camera cam3D, cam2D;
    int builtBack = -1; bool builtBehind, builtFront, builtMist, builtVeil, builtFar, builtGlow;
    int builtMid = -1;                                   // [2026-11-29] 타일맵~근경 사이 안개 겹 수 (0 = 없음)
    int builtNear = -1;                                  // [2026-11-27] 근경 옆 안개 겹 수 (0 = 없음)
    bool builtNearFront, builtNearVeil;                  // [2026-11-29] 근경 앞 안개 겹 · 근경 안개막
    float nearDepth = -1f, nearDepthNext;                // 근경 모델들의 카메라로부터의 거리 (한가운데 값)
    float nearMinD = -1f, nearMaxD = -1f;                // [2026-11-29] 근경 모델들의 가장 가까운 / 가장 먼 거리 (튀는 값 제외한 10% / 90% 지점)
    GameObject nvGo; MeshRenderer nvMr; Material nvMat;  // [2026-11-29] 근경 안개막 (맑을 때 질감 순화)
    readonly List<Renderer> nearRenderers = new List<Renderer>();
    readonly List<GlowHalo> halos = new List<GlowHalo>();
    readonly List<Renderer> billboards = new List<Renderer>();
    Material glowFallback;
    int glowLayer;                                       // [2026-11-29] 전광판 메시를 덧그릴 레이어 (3D 카메라가 보는 레이어)
    Room2SBrightness bright;
    GameObject veilGo; MeshRenderer veilMr; Material veilMat, veilFallback;
    GameObject farGo; MeshRenderer farMr; Material farMat;
    Material silRuntime;     // 원경 실루엣용 복사본 (원본 재질 파일은 건드리지 않음)
    MaterialPropertyBlock mpb;
    static Mesh quadMesh;

    // 하늘 원래 값
    StageSkyboxColor skyCtl; bool skyCaptured;
    bool oChangeTint, oChangeFog, oChangeTopFog, oChangeMie;
    Color oTint, oFog, oTopFog, oMie; float oExposure;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    static readonly int FloorYId = Shader.PropertyToID("_FloorY");
    static readonly int HeightId = Shader.PropertyToID("_Height");
    static readonly int FalloffId = Shader.PropertyToID("_Falloff");
    static readonly int WispyId = Shader.PropertyToID("_Wispy");
    static readonly int ScaleId = Shader.PropertyToID("_Scale");
    static readonly int SpeedId = Shader.PropertyToID("_Speed");
    static readonly int StretchId = Shader.PropertyToID("_Stretch");
    static readonly int SeedId = Shader.PropertyToID("_Seed");
    static readonly int ZTestId = Shader.PropertyToID("_ZTest");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int VeilColorId = Shader.PropertyToID("_VeilColor");
    static readonly int VeilAlphaId = Shader.PropertyToID("_VeilAlpha");
    static readonly int VeilBottomId = Shader.PropertyToID("_VeilBottom");
    static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
    static readonly int GlowCenterId = Shader.PropertyToID("_GlowCenter");
    static readonly int GlowSizeId = Shader.PropertyToID("_GlowSize");
    static readonly int GlowFalloffId = Shader.PropertyToID("_GlowFalloff");
    static readonly int CloudId = Shader.PropertyToID("_Cloud");
    static readonly int CloudScaleId = Shader.PropertyToID("_CloudScale");
    static readonly int CloudSpeedId = Shader.PropertyToID("_CloudSpeed");
    static readonly int AspectId = Shader.PropertyToID("_Aspect");
    static readonly int GradMixId = Shader.PropertyToID("_GradMix");
    static readonly int TopColorId = Shader.PropertyToID("_TopColor");
    static readonly int MidColorId = Shader.PropertyToID("_MidColor");
    static readonly int MidPosId = Shader.PropertyToID("_MidPos");
    static readonly int EdgeBlurId = Shader.PropertyToID("_EdgeBlur");
    static readonly int EdgeSoftId = Shader.PropertyToID("_EdgeSoft");
    static readonly int RectId = Shader.PropertyToID("_Rect");
    static readonly int InnerId = Shader.PropertyToID("_Inner");
    static readonly int FlickerId = Shader.PropertyToID("_Flicker");
    static readonly int PhaseId = Shader.PropertyToID("_Phase");         // [2026-11-27]
    static readonly int UsePhaseId = Shader.PropertyToID("_UsePhase");
    static readonly int SmokeId = Shader.PropertyToID("_Smoke");
    static readonly int SolidId = Shader.PropertyToID("_Solid");     // [2026-11-29]
    static readonly int ScrollId = Shader.PropertyToID("_Scroll");

    /// <summary>맵 전체 밝기 배율 (Room2SBrightness). 없으면 1</summary>
    float K { get { return bright != null ? bright.Overall : 1f; } }
    // [2026-12-01] 세부 밝기 배율 (Room2SBrightness — 없으면 모두 1)
    float KSky { get { return bright != null ? bright.SkyOverall : 1f; } }                          // 하늘: '전체 밝기를 하늘에도 적용' 을 끄면 전체 밝기 슬라이더가 빠짐
    float BKey { get { return bright != null ? Mathf.Max(0f, bright.keyMul) : 1f; } }               // 방향광
    float BMist { get { return bright != null ? Mathf.Max(0f, bright.mistBright) : 1f; } }          // 바닥 안개
    float BVeil { get { return bright != null ? Mathf.Max(0f, bright.veilBright) : 1f; } }          // 대기 안개막 · 근경 안개막
    float BFarVeil { get { return bright != null ? Mathf.Max(0f, bright.farVeilBright) : 1f; } }    // 원경 안개막
    float BGlow { get { return bright != null ? Mathf.Max(0f, bright.glowBright) : 1f; } }          // 빛무리
    float BFar { get { return bright != null ? Mathf.Max(0f, bright.farground) : 1f; } }            // 원경 실루엣
    static Color Dim(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, c.a); }

    // [2026-11-27] 날씨 연결 (Room2SWeather 가 Room2SBrightness 에 넣은 값을 읽음. 날씨가 없으면 모두 "변화 없음")
    float WS { get { return bright != null ? bright.weatherShafts : 1f; } }      // 빛줄기 배율
    float WM { get { return bright != null ? bright.weatherMist : 1f; } }        // 안개 진하기 배율
    float WW { get { return bright != null ? bright.weatherMistFlow : 1f; } }    // 안개 흐르는 속도 배율 ([2026-11-27] 바람 세기 대신 날씨의 '안개 흐르는 속도' 값 그대로)
    float WFH { get { return bright != null ? bright.weatherFrontHeight : -1f; } }  // 앞 안개 높이 (월드 단위, 음수 = 이 컴포넌트 값)
    float WFM { get { return bright != null ? bright.weatherFrontMul : 1f; } }      // 앞 안개 진하기 배율
    float WNM { get { return bright != null ? bright.weatherNearMul : 1f; } }       // 근경 옆 안개 진하기 배율
    // [2026-11-27] 날씨 연결 2차: 방향광 · 하늘 · 안개막 · 빛무리 · 공기 안개 배율
    float WK { get { return bright != null ? bright.weatherKey : 1f; } }
    Color WKT { get { return bright != null ? bright.weatherKeyTint : Color.white; } }
    float WSky { get { return bright != null ? bright.weatherSky : 1f; } }
    float WV { get { return bright != null ? bright.weatherVeil : 1f; } }
    float WG { get { return bright != null ? bright.weatherGlow : 1f; } }
    float WH { get { return bright != null ? bright.weatherHaze : 1f; } }
    float WSoft { get { return bright != null ? Mathf.Clamp01(bright.weatherSoften) : 0f; } }   // [2026-11-29] 질감 순화 (0~1)

    // [2026-11-27] 날씨(Room2SWeather)가 구름 틈새 위치를 계산할 때 쓰는 빛줄기 정보
    /// <summary>빛줄기 라이트 개수</summary>
    public int ShaftCapacity { get { return shafts.Count; } }
    // [2026-11-29] 가는 빛줄기: 첫 번째 빛줄기 라이트를 "실행 중에만" 복제해 둔다 (프리팹 · 씬 파일은 그대로). 위치 · 굵기 · 밝기는 날씨(Room2SWeather)가 Room2SBrightness 로 넣어 줌
    const int ThinShaftMax = 5;
    const bool thinShaftShadows = false;      // 가는 빛줄기는 그림자 없이 (라이트마다 그림자를 그리면 비싸고, 가늘어서 티가 거의 안 남)
    const string ThinName = "빛줄기_가는것_";
    readonly List<ShaftState> thin = new List<ShaftState>();
    // [2026-11-29] 배치한 조명: 빛줄기 목록(LightShafts) 밖에 따로 놓인 볼륨 스폿 라이트 (예: 방 루트에 중복으로 놓인 Shaft). 그동안은 날씨 패널로 조절이 안 되어 늘 원래 세기로 켜져 있었음
    class PlacedState { public Light light; public SpotLightDust dust; public float intensity; public bool lightOn, dustOn; }
    readonly List<PlacedState> placed = new List<PlacedState>();
    bool placedTouched;
    string placedNames = "";
    /// <summary>LightShafts 밖에 배치된 볼륨 스폿 라이트 개수 (날씨 패널의 '배치한 조명 세기' 가 이 라이트들을 조절). 가로등(Room2SLampBeam) · 가는 빛줄기 복제본은 제외</summary>
    public int PlacedCount { get { return placed.Count; } }
    /// <summary>위 라이트들의 이름 (패널 표시용)</summary>
    public string PlacedNames { get { return placedNames; } }
    /// <summary>가는 빛줄기 라이트 개수 (복제해 둔 수. 빛줄기 라이트가 없는 방은 0)</summary>
    public int ThinShaftCapacity { get { return thin.Count; } }
    /// <summary>빛줄기 라이트들이 원래 놓여 있던 카메라 앞 거리 (구름 틈 · 빛줄기를 같은 깊이에 놓기 위함). 없으면 130</summary>
    public float ShaftPlaneDepth(Camera cam)
    {
        if (cam == null || shaftsRoot == null || shafts.Count == 0) return 130f;
        float sum = 0f; int n = 0;
        foreach (var s in shafts)
        {
            if (s.light == null) continue;
            Vector3 w = shaftsRoot.TransformPoint(s.localPos);
            sum += Vector3.Dot(w - cam.transform.position, cam.transform.forward); n++;
        }
        return n > 0 ? Mathf.Max(20f, sum / n) : 130f;
    }
    /// <summary>빛줄기 라이트들의 원래 Spot Angle 평균 (구름 틈 크기를 빛줄기 굵기에 맞추는 데 씀)</summary>
    public float ShaftBaseAngle
    {
        get
        {
            float sum = 0f; int n = 0;
            foreach (var s in shafts) { if (s.light == null) continue; sum += s.angle; n++; }
            return n > 0 ? sum / n : 12f;
        }
    }
    static float Lum(Color c) { return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; }
    /// <summary>날씨 색조: 밝기는 그대로 두고 색만 날씨 색(비: 청회색, 먼지: 황토) 쪽으로 옮김</summary>
    Color WT(Color c)
    {
        if (bright == null || bright.weatherTintAmount <= 0.001f) return c;
        Color t = bright.weatherTint;
        float m = Lum(c) / Mathf.Max(0.02f, Lum(t));
        return Color.Lerp(c, new Color(t.r * m, t.g * m, t.b * m, c.a), Mathf.Clamp01(bright.weatherTintAmount));
    }

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        EnsureBrightness();
        CaptureShafts();
        CapturePlaced();       // [2026-11-29] LightShafts 밖에 놓인 라이트 (가는 빛줄기 복제 전에 모아 둠)
        BuildThinShafts();     // [2026-11-29]
        CollectSilhouette();
        CollectBillboards();
        CollectNear();
        CaptureSky();
        BuildMist();
    }

    // 밝기 슬라이더 컴포넌트: 프리팹에 붙어 있으면 그것을 쓰고, 없으면 기본값으로 임시 추가 (플레이 중에만)
    void EnsureBrightness()
    {
        bright = GetComponent<Room2SBrightness>();
        if (bright == null && Application.isPlaying) bright = gameObject.AddComponent<Room2SBrightness>();
    }

    void OnDestroy()
    {
        if (silRuntime != null) { Destroy(silRuntime); silRuntime = null; }
    }

    void OnDisable()
    {
        DestroyThinShafts();   // [2026-11-29]
        RestorePlaced();       // [2026-11-29] 배치한 조명 원래 세기 · 켜짐 상태로 되돌림
        DestroyMist();
        DestroyKey();
        DestroyFogVolume();
        RestoreSky();
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return;
        MaintainMist();
        UpdateMist();
        UpdateGlow();
        ApplyShafts();
        ApplyThinShafts();     // [2026-11-29]
        ApplyPlaced();         // [2026-11-29]
        ApplyVolume();
        ApplySilhouette();
        ApplySky();
        ApplyKey();
    }

    // ───────────────────────────────────────────── 1. 바닥 안개
    static Mesh Quad()
    {
        if (quadMesh != null) return quadMesh;
        quadMesh = new Mesh { name = "Room2S_MistQuad", hideFlags = HideFlags.HideAndDontSave };
        quadMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quadMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quadMesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.1f));
        return quadMesh;
    }

    Material VeilSource()
    {
        if (veilMaterial != null) return veilMaterial;
#if UNITY_EDITOR
        if (veilFallback == null)
        {
            var sh = Shader.Find("EventHorizon/Room2S/Haze");
            if (sh != null) veilFallback = new Material(sh) { name = "Room2S_Haze(임시)", hideFlags = HideFlags.DontSave };
        }
        return veilFallback;
#else
        return null;
#endif
    }

    void MaintainMist()
    {
        bool behind = mistBehindPlayer > 0.001f, front = mistFrontOfPlayer > 0.001f;
        bool wantMist = mistEnabled && mistMaterial != null;
        bool wantVeil = veilEnabled && VeilSource() != null;
        bool wantFar = farVeilEnabled && VeilSource() != null;
        int wantMid = wantMist ? Mathf.Clamp(midLayers, 0, 6) : 0;                              // [2026-11-29] 사이 안개
        bool wantGlow = billboardGlowEnabled && billboards.Count > 0 && GlowSource() != null;
        if (!wantMist && !wantVeil && !wantFar && !wantGlow && !(nearVeilEnabled && VeilSource() != null)) { if (mistRoot != null) DestroyMist(); return; }
        int wantNear = (wantMist && nearMistEnabled) ? Mathf.Clamp(nearMistLayers, 1, 3) : 0;   // [2026-11-27] 근경 옆 안개
        bool wantNF = wantMist && nearMistEnabled && nearFrontMistWeight > 0.001f;               // [2026-11-29] 근경 앞 안개
        bool wantNV = nearVeilEnabled && VeilSource() != null;                                   // [2026-11-29] 근경 안개막
        if (mistRoot == null || builtMist != wantMist || builtVeil != wantVeil || builtFar != wantFar || builtMid != wantMid || builtGlow != wantGlow
            || builtNearFront != wantNF || builtNearVeil != wantNV
            || (wantMist && (builtBack != mistBackLayers || builtBehind != behind || builtFront != front || builtNear != wantNear))) BuildMist();
    }

    // [2026-11-27] 근경 모델 모으기 · 카메라로부터의 거리 재기 (근경 옆 안개를 근경과 같은 거리에 놓기 위함)
    void CollectNear()
    {
        nearRenderers.Clear();
        nearDepth = -1f;
        if (string.IsNullOrWhiteSpace(nearGroupName)) return;
        string want = nearGroupName.Trim();
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t == null || t == transform || (t.name != want && t.name != Room2SGroupNames.Alt(want))) continue;   // [2026-12-02] English group names (Foreground) also accepted
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) if (r != null) nearRenderers.Add(r);
            break;
        }
    }

    readonly List<float> nearTmp = new List<float>();
    bool nearLogged;

    // [2026-11-29] 안개 겹 · 근경 · 중경의 카메라 거리 확인용 문자열 (날씨 패널 '전광판·질감' 탭 맨 아래에 표시 — 안개 겹이 모델 앞뒤 어디에 놓였는지 볼 때 씀)
    float midMinD = -1f, midMaxD = -1f, midDebugNext;
    public string DebugDepthInfo
    {
        get
        {
            if (cam3D != null && Time.unscaledTime >= midDebugNext)
            {
                midDebugNext = Time.unscaledTime + 1.5f;
                midMinD = midMaxD = -1f;
                Transform g = Room2SGroupNames.Find(transform, "중경");   // [2026-12-02] also finds "Midground"
                if (g != null)
                    foreach (var r in g.GetComponentsInChildren<Renderer>(false))
                    {
                        if (r == null || !r.enabled) continue;
                        float d = Vector3.Dot(r.bounds.center - cam3D.transform.position, cam3D.transform.forward);
                        if (d < 10f || d > 400f) continue;
                        if (midMinD < 0f || d < midMinD) midMinD = d;
                        if (d > midMaxD) midMaxD = d;
                    }
            }
            var sb = new System.Text.StringBuilder();
            sb.Append("근경 거리 ").Append(nearMinD.ToString("F0")).Append(" ~ ").Append(nearMaxD.ToString("F0")).Append(" (한가운데 ").Append(nearDepth.ToString("F0")).Append(")  중경 ").Append(midMinD.ToString("F0")).Append(" ~ ").Append(midMaxD.ToString("F0")).Append("\n안개 겹 실제 거리:");
            foreach (var l in layers) if (l.is3D) sb.Append(' ').Append(l.kind == KMid ? "M" : (l.kind == KNear ? "N" : (l.kind == KNearFront ? "NF" : "B"))).Append(l.depth.ToString("F0"));
            if (cam3D != null)
            {
                sb.Append("\n전광판(화면 가로 0=왼쪽 1=오른쪽 / 세로 0=아래 1=위):");
                foreach (var br in billboards)
                {
                    if (br == null) continue;
                    Vector3 vp = cam3D.WorldToViewportPoint(br.bounds.center);
                    sb.Append("\n  ").Append(br.name).Append("  x ").Append(vp.x.ToString("F2")).Append("  y ").Append(vp.y.ToString("F2")).Append("  거리 ").Append(vp.z.ToString("F0")).Append(br.enabled ? "" : "  (꺼짐)");
                }
            }
            if (Time.unscaledTime >= probeNext) { probeNext = Time.unscaledTime + 1.5f; RefreshProbe(); }
            sb.Append(probeText);
            return sb.ToString();
        }
    }

    // [2026-11-29] 확인용: 화면 몇 곳의 점 위에 겹쳐 보이는 3D 모델(카메라 거리 가까운 순)을 적어 줌 — 안개 사이로 비쳐 보이는 모델이 몇 번째 거리 · 어떤 이름인지 찾을 때 씀
    string probeText = "";
    float probeNext;
    void RefreshProbe()
    {
        if (cam3D == null) return;
        Vector2[] pts = { new Vector2(0.378f, 0.283f), new Vector2(0.392f, 0.487f), new Vector2(0.62f, 0.40f) };
        string[] labels = { "A 바닥쪽 네모", "B 기둥 중간", "C 열린 안개" };
        var sb = new System.Text.StringBuilder();
        var rs = GetComponentsInChildren<Renderer>(false);
        Transform ct = cam3D.transform;
        for (int p = 0; p < pts.Length; p++)
        {
            var hits = new List<KeyValuePair<float, string>>();
            foreach (var r in rs)
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
                if ((cam3D.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                if (mistRoot != null && r.transform.IsChildOf(mistRoot.transform)) continue;
                Bounds b = r.bounds;
                float depth = Vector3.Dot(b.center - ct.position, ct.forward);
                if (depth < 5f) continue;
                Vector2 mn = new Vector2(9f, 9f), mx = new Vector2(-9f, -9f);
                bool ok = true;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 v = cam3D.WorldToViewportPoint(c);
                    if (v.z <= 0.1f) { ok = false; break; }
                    mn = Vector2.Min(mn, v); mx = Vector2.Max(mx, v);
                }
                if (!ok || pts[p].x < mn.x || pts[p].x > mx.x || pts[p].y < mn.y || pts[p].y > mx.y) continue;
                hits.Add(new KeyValuePair<float, string>(depth, r.name + "[" + (r.transform.parent != null ? r.transform.parent.name : "") + "] " + b.size.x.ToString("F0") + "x" + b.size.y.ToString("F0")));
            }
            hits.Sort((a, b2) => a.Key.CompareTo(b2.Key));
            sb.Append('\n').Append(labels[p]).Append(':');
            for (int i = 0; i < hits.Count && i < 6; i++) sb.Append("\n  ").Append(hits[i].Key.ToString("F0")).Append("  ").Append(hits[i].Value);
        }
        probeText = sb.ToString();
    }
    float ComputeNearDepth()
    {
        if (cam3D == null) return nearDepth > 0f ? nearDepth : nearMistFallbackDepth;
        Transform ct = cam3D.transform;
        nearMinD = nearMaxD = -1f;
        nearTmp.Clear();
        foreach (var r in nearRenderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            float d = Vector3.Dot(r.bounds.center - ct.position, ct.forward);
            if (d > 10f && d < 400f) nearTmp.Add(d);
        }
        if (nearTmp.Count == 0) return nearMistFallbackDepth;
        nearTmp.Sort();
        float med = nearTmp[nearTmp.Count / 2];     // 한가운데 값 (몇 개의 튀는 모델에 휘둘리지 않음)
        nearMinD = nearTmp[Mathf.Clamp(Mathf.FloorToInt(nearTmp.Count * 0.1f), 0, nearTmp.Count - 1)];    // [2026-11-29] 가장 가까운 쪽 (아래 10% 지점)
        nearMaxD = nearTmp[Mathf.Clamp(Mathf.FloorToInt(nearTmp.Count * 0.9f), 0, nearTmp.Count - 1)];    // 가장 먼 쪽 (위 10% 지점)
        if (!nearLogged)
        {
            nearLogged = true;
            Debug.Log("[Room2SAtmosphere] 근경 옆 안개: '" + nearGroupName + "' 모델 " + nearTmp.Count + "개, 카메라 거리 " + nearTmp[0].ToString("F0") + " ~ " + nearTmp[nearTmp.Count - 1].ToString("F0") + " (안개는 " + med.ToString("F0") + " 부근)");
        }
        return med;
    }

    void BuildMist()
    {
        DestroyMist();
        bool wantMist = mistEnabled && mistMaterial != null;
        Material veilSrc = veilEnabled ? VeilSource() : null;
        Material farSrc = farVeilEnabled ? VeilSource() : null;
        Material glowSrc = (billboardGlowEnabled && billboards.Count > 0) ? GlowSource() : null;
        Material nvSrc = nearVeilEnabled ? VeilSource() : null;     // [2026-11-29]
        if (!Application.isPlaying || (!wantMist && veilSrc == null && farSrc == null && glowSrc == null && nvSrc == null)) return;

        mistRoot = new GameObject("[바닥 안개 - 자동 생성, 저장 안 됨]");
        mistRoot.hideFlags = HideFlags.DontSave;
        mistRoot.transform.SetParent(transform, false);

        int l3d = LayerMask.NameToLayer("Room3D");
        if (l3d < 0) l3d = LayerMask.NameToLayer("중경");
        if (l3d < 0) l3d = 0;
        glowLayer = l3d;

        builtMist = wantMist;
        builtVeil = veilSrc != null;
        builtFar = farSrc != null;
        builtMid = wantMist ? Mathf.Clamp(midLayers, 0, 6) : 0;                                // [2026-11-29]
        builtNear = (wantMist && nearMistEnabled) ? Mathf.Clamp(nearMistLayers, 1, 3) : 0;   // [2026-11-27]
        builtGlow = glowSrc != null;
        builtNearVeil = nvSrc != null;                                                           // [2026-11-29]
        builtNearFront = wantMist && nearMistEnabled && nearFrontMistWeight > 0.001f;
        if (nvSrc != null)
        {
            nvGo = new GameObject("Haze_NearVeil");
            nvGo.layer = l3d;
            nvGo.hideFlags = HideFlags.DontSave;
            nvGo.transform.SetParent(mistRoot.transform, false);
            nvGo.AddComponent<MeshFilter>().sharedMesh = Quad();
            nvMr = nvGo.AddComponent<MeshRenderer>();
            nvMat = new Material(nvSrc) { name = "Haze_NearVeil", hideFlags = HideFlags.DontSave };
            nvMr.sharedMaterial = nvMat;
            nvMr.shadowCastingMode = ShadowCastingMode.Off;
            nvMr.receiveShadows = false;
            nvMr.lightProbeUsage = LightProbeUsage.Off;
            nvMr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            nvMr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }
        if (farSrc != null)
        {
            farGo = new GameObject("Haze_FarVeil");
            farGo.layer = l3d;
            farGo.hideFlags = HideFlags.DontSave;
            farGo.transform.SetParent(mistRoot.transform, false);
            farGo.AddComponent<MeshFilter>().sharedMesh = Quad();
            farMr = farGo.AddComponent<MeshRenderer>();
            farMat = new Material(farSrc) { name = "Haze_FarVeil", hideFlags = HideFlags.DontSave };
            farMr.sharedMaterial = farMat;
            farMr.shadowCastingMode = ShadowCastingMode.Off;
            farMr.receiveShadows = false;
            farMr.lightProbeUsage = LightProbeUsage.Off;
            farMr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            farMr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }
        if (veilSrc != null)
        {
            veilGo = new GameObject("Haze_Veil");
            veilGo.layer = l3d;
            veilGo.hideFlags = HideFlags.DontSave;
            veilGo.transform.SetParent(mistRoot.transform, false);
            veilGo.AddComponent<MeshFilter>().sharedMesh = Quad();
            veilMr = veilGo.AddComponent<MeshRenderer>();
            veilMat = new Material(veilSrc) { name = "Haze_Veil", hideFlags = HideFlags.DontSave };
            veilMr.sharedMaterial = veilMat;
            veilMr.shadowCastingMode = ShadowCastingMode.Off;
            veilMr.receiveShadows = false;
            veilMr.lightProbeUsage = LightProbeUsage.Off;
            veilMr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            veilMr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        if (glowSrc != null)
        {
            int si = 0;
            foreach (var r in billboards)
            {
                if (r == null) continue;
                var go = new GameObject("Glow_" + r.gameObject.name);
                go.layer = l3d;
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(mistRoot.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = Quad();
                var mr = go.AddComponent<MeshRenderer>();
                var mat = new Material(glowSrc) { name = go.name, hideFlags = HideFlags.DontSave };
                mat.SetFloat(ZTestId, (float)CompareFunction.LessEqual);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                Mesh tm = null;                                                           // [2026-11-29] 전광판 메시 (일반 MeshRenderer 일 때만)
                var tmf = r.GetComponent<MeshFilter>();
                if (r is MeshRenderer && tmf != null) tm = tmf.sharedMesh;
                halos.Add(new GlowHalo { target = r, go = go, t = go.transform, mr = mr, mat = mat, seed = (++si) * 3.7f, mesh = tm });
            }
        }

        if (!wantMist) return;
        for (int j = 0; j < builtMid; j++)                                       // [2026-11-29] 타일맵 ~ 근경 사이 (거리는 UpdateMist 가 맞춤)
            AddLayer(KMid, nearMistFallbackDepth, l3d, 0, 20 + j, 0.9f - 0.04f * j, j);
        for (int j = 0; j < builtNear; j++)                                      // [2026-11-27] 근경 옆 (거리는 UpdateMist 가 근경 모델 위치로 맞춤)
            AddLayer(KNear, nearMistFallbackDepth, l3d, 0, 8 + j, 0.85f + 0.1f * j, j);
        if (builtNearFront) AddLayer(KNearFront, nearMistFallbackDepth, l3d, 0, 30, 0.8f, 0);   // [2026-11-29] 근경 모델들보다 카메라 쪽 맨 앞 (거리는 UpdateMist 가 맞춤)
        for (int i = 0; i < mistBackLayers; i++)
        {
            float k = mistBackLayers == 1 ? 0.5f : i / (float)(mistBackLayers - 1);
            AddLayer(KBack, Mathf.Lerp(mistBackNear, mistBackFar, k), l3d, 0, i + 1, 1f + 0.18f * i, 0);
        }
        builtBehind = mistBehindPlayer > 0.001f;
        builtFront = mistFrontOfPlayer > 0.001f;
        if (builtBehind) AddLayer(KBehind2D, 0f, 0, mistBehindOrder, 11, 1f, 0);   // 기본 1000 = 타일맵(1002~1004) 뒤. 값은 UpdateMist 에서 매 프레임 반영
        if (builtFront) AddLayer(KFront2D, 0f, 0, mistFrontOrder, 12, 0.8f, 0);    // 플레이어 앞
        builtBack = mistBackLayers;
    }

    void AddLayer(int kind, float depth, int layer, int order, int seed, float speedMul, int idx)
    {
        bool is3D = kind <= KNear || kind == KNearFront;
        var go = new GameObject(is3D ? (kind == KMid ? "Mid_" : (kind == KNear ? "Near_" : (kind == KNearFront ? "NearFront_" : "Back_"))) + depth.ToString("F0") : (kind == KBehind2D ? "Front2D_behindPlayer" : "Front2D_inFront"));
        go.layer = layer;
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(mistRoot.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = Quad();
        var mr = go.AddComponent<MeshRenderer>();
        var mat = new Material(mistMaterial) { name = go.name, hideFlags = HideFlags.DontSave };
        mat.SetFloat(ZTestId, is3D ? (float)CompareFunction.LessEqual : (float)CompareFunction.Always);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        mr.sortingLayerName = "Default";
        mr.sortingOrder = order;
        float weight = kind == KMid ? midWeight : (kind == KNear ? nearMistWeight : (kind == KNearFront ? nearFrontMistWeight : (kind == KBack ? mistBackWeight : (kind == KBehind2D ? mistBehindPlayer : mistFrontOfPlayer))));
        layers.Add(new MistLayer { go = go, t = go.transform, mr = mr, mat = mat, is3D = is3D, depth = depth, weight = weight, seed = seed * 1.7f, speedMul = speedMul, kind = kind, nearIdx = idx });
    }

    void DestroyMist()
    {
        foreach (var l in layers) if (l.mat != null) Destroy(l.mat);
        layers.Clear();
        if (veilMat != null) Destroy(veilMat);
        veilMat = null; veilMr = null; veilGo = null;
        if (farMat != null) Destroy(farMat);
        farMat = null; farMr = null; farGo = null;
        if (nvMat != null) Destroy(nvMat);                  // [2026-11-29]
        nvMat = null; nvMr = null; nvGo = null;
        foreach (var h in halos) if (h.mat != null) Destroy(h.mat);
        halos.Clear();
        if (mistRoot != null) Destroy(mistRoot);
        mistRoot = null;
        builtBack = -1; builtMist = builtVeil = builtFar = builtGlow = false; builtNear = -1; builtMid = -1; builtNearFront = builtNearVeil = false;
    }

    void FindCameras()
    {
        cam3D = null; cam2D = null;
        int l3 = LayerMask.NameToLayer("근경");
        foreach (var c in Camera.allCameras)
        {
            if (c == null || c.cameraType != CameraType.Game) continue;
            if (c.orthographic)
            {
                if ((c.cullingMask & 1) != 0 && (cam2D == null || c.depth > cam2D.depth)) cam2D = c;
            }
            else if (l3 >= 0 && (c.cullingMask & (1 << l3)) != 0)
            {
                if (cam3D == null || c.depth > cam3D.depth) cam3D = c;
            }
        }
    }

    void UpdateVeil()
    {
        if (veilGo == null || veilMat == null || veilMr == null) return;
        if (cam3D == null) { veilMr.enabled = false; return; }
        veilMr.enabled = true;
        Transform ct = cam3D.transform;
        float hh = veilDepth * Mathf.Tan(cam3D.fieldOfView * 0.5f * Mathf.Deg2Rad), hw = hh * cam3D.aspect;
        veilGo.transform.SetPositionAndRotation(ct.position + ct.forward * veilDepth, ct.rotation);
        veilGo.transform.localScale = new Vector3(hw * 2.04f, hh * 2.04f, 1f);
        Material m = veilMat;
        float k = K;
        m.SetColor(VeilColorId, Dim(WT(veilColor), k * BVeil));   // [2026-12-01] 세부 밝기
        m.SetFloat(VeilAlphaId, Mathf.Clamp01(veilAmount * WV));   // [2026-11-27] 날씨 안개막 진하기 배율
        m.SetFloat(VeilBottomId, veilBottomBias);
        m.SetColor(GlowColorId, Dim(glowColor, k * BGlow));       // [2026-12-01] 세부 밝기
        m.SetFloat(GlowIntensityId, glowIntensity * WG);           // [2026-11-27] 날씨 빛무리 배율
        m.SetVector(GlowCenterId, new Vector4(glowCenter.x, glowCenter.y, 0f, 0f));
        m.SetVector(GlowSizeId, new Vector4(glowSize.x, glowSize.y, 0f, 0f));
        m.SetFloat(GlowFalloffId, glowFalloff);
        m.SetFloat(CloudId, veilCloudiness);
        m.SetFloat(CloudScaleId, veilCloudScale);
        m.SetFloat(CloudSpeedId, veilCloudSpeed);
        m.SetFloat(AspectId, cam3D.aspect);
        // [2026-11-27] 월드 고정: 빛무리 · 얼룩 무늬가 카메라를 따라다니지 않게 (Room2SWeather 가 계산한 밀림 값)
        Vector2 ss = bright != null ? bright.skyShift : Vector2.zero;
        m.SetVector(ScrollId, new Vector4(ss.x, ss.y, 0f, 0f));
    }

    // [2026-11-29] 근경 안개막 — 맑을 때 근경 모델 질감이 너무 쨍하게 보이는 것을 줄이는 아주 옅은 안개막.
    //   가장 가까운 근경 모델 바로 앞(카메라 쪽)에 화면 크기 막을 깔아 근경 · 중경 · 원경 3D 전체의 대비를 살짝 누그러뜨림 (2D 타일맵 · 캐릭터는 영향 없음).
    //   진하기 = 근경 안개막 최대 진하기 × 날씨 '질감 순화' 값
    void UpdateNearVeil()
    {
        if (nvGo == null || nvMat == null || nvMr == null) return;
        float a = Mathf.Clamp01(nearVeilMax * WSoft);
        if (cam3D == null || a <= 0.001f) { nvMr.enabled = false; return; }
        nvMr.enabled = true;
        Transform ct = cam3D.transform;
        float baseNear = nearDepth > 0f ? nearDepth : nearMistFallbackDepth;
        float d = Mathf.Clamp((nearMinD > 0f ? nearMinD : baseNear - 8f) - 6f, 20f, veilDepth - 4f);
        float hh = d * Mathf.Tan(cam3D.fieldOfView * 0.5f * Mathf.Deg2Rad), hw = hh * cam3D.aspect;
        nvGo.transform.SetPositionAndRotation(ct.position + ct.forward * d, ct.rotation);
        nvGo.transform.localScale = new Vector3(hw * 2.04f, hh * 2.04f, 1f);
        Material m = nvMat;
        m.SetColor(VeilColorId, Dim(WT(veilColor), K * BVeil));   // [2026-12-01] 세부 밝기
        m.SetFloat(VeilAlphaId, a);
        m.SetFloat(VeilBottomId, 0.5f);                 // 아래쪽(바닥 가까이)이 조금 더 뿌옇게
        m.SetFloat(GradMixId, 0f);
        m.SetFloat(GlowIntensityId, 0f);
        m.SetFloat(CloudId, 0.35f);
        m.SetFloat(CloudScaleId, veilCloudScale);
        m.SetFloat(CloudSpeedId, veilCloudSpeed);
        m.SetFloat(AspectId, cam3D.aspect);
        Vector2 ss = bright != null ? bright.skyShift : Vector2.zero;
        m.SetVector(ScrollId, new Vector4(ss.x, ss.y, 0f, 0f));
    }

    void UpdateFarVeil()
    {
        if (farGo == null || farMat == null || farMr == null) return;
        if (cam3D == null) { farMr.enabled = false; return; }
        farMr.enabled = true;
        Transform ct = cam3D.transform;
        float hh = farVeilDepth * Mathf.Tan(cam3D.fieldOfView * 0.5f * Mathf.Deg2Rad), hw = hh * cam3D.aspect;
        farGo.transform.SetPositionAndRotation(ct.position + ct.forward * farVeilDepth, ct.rotation);
        farGo.transform.localScale = new Vector3(hw * 2.04f, hh * 2.04f, 1f);
        Material m = farMat;
        m.SetFloat(GradMixId, 1f);
        float k = K * BFarVeil;   // [2026-12-01] 세부 밝기 (원경 안개막)
        m.SetColor(VeilColorId, Dim(WT(farVeilBottom), k));
        m.SetColor(TopColorId, Dim(WT(farVeilTop), k));
        m.SetColor(MidColorId, Dim(WT(farVeilMid), k));
        m.SetFloat(MidPosId, farVeilMidPos);
        m.SetFloat(VeilAlphaId, farVeilAmount);
        m.SetFloat(VeilBottomId, 0f);
        m.SetFloat(GlowIntensityId, 0f);          // 빛무리는 가까운 막에서만
        m.SetFloat(CloudId, farVeilCloudiness);
        m.SetFloat(CloudScaleId, veilCloudScale);
        m.SetFloat(CloudSpeedId, veilCloudSpeed);
        m.SetFloat(AspectId, cam3D.aspect);
    }

    void UpdateMist()
    {
        if (mistRoot == null) return;
        if (cam3D == null || cam2D == null || !cam3D.isActiveAndEnabled || !cam2D.isActiveAndEnabled) FindCameras();
        UpdateFarVeil();
        UpdateVeil();
        // [2026-11-29] 근경 거리는 1초마다 다시 잼 — 근경 안개막 · 근경 앞 안개가 같은 값을 쓰므로 안개막보다 먼저 갱신
        if (cam3D != null && Time.unscaledTime >= nearDepthNext) { nearDepthNext = Time.unscaledTime + 1f; nearDepth = ComputeNearDepth(); }
        UpdateNearVeil();
        if (layers.Count == 0 || cam2D == null) return;

        // [2026-11-27] 근경 모델 거리는 1초마다 다시 잼 (위에서 이미 갱신함 — [2026-11-29] 근경 안개막 때문에 위로 옮김)
        float dt = Time.deltaTime;

        // [2026-11-29] 안개 높이 하나로 모든 겹의 윗면을 맞춘다
        float fogH = Mathf.Max(0.1f, mistHeight);
        float soft = Mathf.Clamp01(mistEdgeSoftAll);
        float baseNear = nearDepth > 0f ? nearDepth : nearMistFallbackDepth;                                              // 근경 모델들의 거리
        float planeD = cam3D != null ? cam2D.orthographicSize / Mathf.Max(0.01f, Mathf.Tan(cam3D.fieldOfView * 0.5f * Mathf.Deg2Rad)) : 30f;   // 2D 화면(타일맵 · 캐릭터)과 같은 크기로 보이는 3D 거리
        float midFirst = Mathf.Max(20f, planeD * midFirstMul);                                                            // 사이 안개: 타일맵 바로 뒤쪽 첫 겹
        float midLast = Mathf.Max(midFirst + 4f, baseNear - nearMistSpread * 0.5f - 6f);                                  // 사이 안개: 근경 옆 안개 바로 앞쪽 마지막 겹

        foreach (var l in layers)
        {
            if (l.mr == null) continue;
            if (l.is3D && cam3D == null) { l.mr.enabled = false; continue; }
            l.mr.enabled = true;

            bool mid = l.kind == KMid;
            bool near = l.kind == KNear;
            bool nf = l.kind == KNearFront;      // [2026-11-29] 근경 앞 안개
            bool isFront = l.kind == KFront2D;
            float scale = mistScale, speed = mistSpeed * l.speedMul * WW, height = fogH, floorY = mistFloorY;
            float weight, blur;
            switch (l.kind)
            {
                case KMid: weight = midWeight * WNM; blur = 0.8f; break;
                case KNear: weight = nearMistWeight * WNM; blur = 0.8f; break;
                case KNearFront: weight = nearFrontMistWeight * WNM; blur = 0.85f; break;
                case KBack: weight = mistBackWeight; blur = 0f; break;
                case KFront2D: weight = mistFrontOfPlayer * WFM; blur = 0.9f; break;
                default: weight = mistBehindPlayer; blur = 0f; break;
            }
            if (!l.is3D) l.mr.sortingOrder = isFront ? mistFrontOrder : mistBehindOrder;
            if (near)
            {
                // 근경 모델들과 같은 거리에 놓는다 (겹이 여러 개면 그 앞뒤로 nearMistSpread 간격)
                float span = Mathf.Max(0, builtNear - 1) * nearMistSpread;
                l.depth = Mathf.Clamp(baseNear + nearMistDepthOffset - span * 0.5f + l.nearIdx * nearMistSpread, 15f, 400f);
            }
            else if (nf)
            {
                // [2026-11-29] 근경 모델들보다 카메라 쪽 맨 앞: 가장 가까운 근경(10% 지점)보다 4 앞, 사이 안개 마지막 겹보다는 뒤
                float frontD = (nearMinD > 0f ? nearMinD : baseNear - 8f) - 4f;
                l.depth = Mathf.Clamp(frontD, midLast + 1f, Mathf.Max(midLast + 1.5f, baseNear - 1f));
            }
            else if (mid)
            {
                // [2026-11-29] 타일맵 뒤 ~ 근경 앞 사이에 고르게 나눠 놓는다
                float tt = builtMid <= 1 ? 0.5f : l.nearIdx / (float)(builtMid - 1);
                l.depth = Mathf.Clamp(Mathf.Lerp(midFirst, midLast, tt), 15f, 400f);
            }

            if (l.is3D)
            {
                Transform ct = cam3D.transform;
                float hh = l.depth * Mathf.Tan(cam3D.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float hw = hh * cam3D.aspect;
                float r = hh / Mathf.Max(0.01f, cam2D.orthographicSize);          // 이 거리의 3D 화면이 2D 화면보다 몇 배 큰지
                l.t.SetPositionAndRotation(ct.position + ct.forward * l.depth, ct.rotation);
                l.t.localScale = new Vector3(hw * 2.8f, hh * 2.8f, 1f);
                // 카메라가 바닥 기준 높이보다 올라간 정도 (0~1): 높이 올라갈수록 안개 바다를 두껍고 진하게 (바닥에서는 배율 1 = 원래 모양)
                float up = Mathf.Max(0f, cam2D.transform.position.y - mistFloorY - mistRefCamHeight);
                float hi = Mathf.Clamp01(up / Mathf.Max(0.01f, mistHighRamp));
                hi = hi * hi * (3f - 2f * hi);
                if (mid || near || nf)
                {
                    // [2026-11-29] 사이 · 근경 옆 안개: 윗면 = "안개 높이"를 이 거리에 맞춰 정렬한 월드 높이 (바닥에 서 있으면 2D 안개 윗선과 같은 화면 높이).
                    // 월드에 고정되어 카메라가 올라가면 원근 시차로 아래로 내려다보이고, 높이 올라가면 아래쪽으로만 두껍고 진해짐
                    float refY = mistFloorY + mistRefCamHeight;
                    float fogHx = nf ? fogH * nearFrontHeightMul : fogH;      // [2026-11-29] 근경 앞 안개는 조금 낮게
                    float topY = refY + (mistFloorY + fogHx - refY) * r;
                    float thick = fogHx * r * thickMul * Mathf.Lerp(1f, mistHighHeight, hi);
                    height = thick; floorY = topY - thick;
                    weight *= Mathf.Lerp(1f, mistHighWeight, hi);
                    scale /= r; speed *= r;
                }
                else
                {
                    // 이 거리의 안개 바닥을 "바닥에 서 있는 기준 카메라 높이"에서 2D 바닥선과 같은 화면 높이에 오도록 맞춘 뒤 월드에 고정한다.
                    // → 바닥에 서 있으면 2D 안개와 같은 모습이고, 카메라가 올라가도 안개 바닥은 따라오지 않아
                    //   (멀수록 천천히 내려가는 원근 시차로) 높은 발판에서는 아래에 깔린 안개 바다가 내려다보인다.
                    float refY = mistFloorY + mistRefCamHeight;
                    floorY = refY + (ct.position.y - cam2D.transform.position.y) + (mistFloorY - refY) * r;
                    weight *= Mathf.Lerp(1f, mistHighWeight, hi);
                    height *= r * mistBackHeight * Mathf.Lerp(1f, mistHighHeight, hi); scale /= r; speed *= r;
                }
            }
            else
            {
                Transform ct = cam2D.transform;
                float hh = cam2D.orthographicSize, hw = hh * cam2D.aspect;
                l.t.SetPositionAndRotation(ct.position + ct.forward * 5f, ct.rotation);
                l.t.localScale = new Vector3(hw * 2.8f, hh * 2.8f, 1f);
                if (isFront)
                {
                    // [2026-11-27] 캐릭터 앞 안개 높이: 날씨 패널 값(월드 단위) > 이 컴포넌트의 Front Fog Height > 안개 높이의 0.6배
                    float fh = WFH >= 0f ? WFH : frontFogHeight;
                    height = fh > 0.001f ? fh : height * 0.6f;
                }
            }

            Material m = l.mat;
            m.SetColor(ColorId, Dim(WT(mistColor), K * BMist));   // [2026-12-01] 세부 밝기
            m.SetFloat(IntensityId, mistIntensity * weight * WM);
            m.SetFloat(FloorYId, floorY);
            m.SetFloat(HeightId, height);
            m.SetFloat(FalloffId, mistFalloff);
            m.SetFloat(WispyId, mistWispiness);
            m.SetFloat(ScaleId, scale);
            m.SetFloat(SpeedId, speed);
            l.phase += speed * dt;                       // [2026-11-27] 속도를 시간으로 쌓은 위상 — 속도가 흔들려도 무늬가 튀지 않음
            m.SetFloat(PhaseId, l.phase);
            m.SetFloat(UsePhaseId, 1f);
            m.SetFloat(SmokeId, l.is3D ? 0f : mistSmoke);   // 캐릭터 앞 · 뒤 2D 안개만 연기 모양
            m.SetFloat(SolidId, nf ? Mathf.Clamp01(nearFrontSolid) : 0f);   // [2026-11-29] 근경 앞 안개만 '꽉 채움'
            m.SetFloat(StretchId, mistStretch);
            m.SetFloat(SeedId, l.seed);
            m.SetFloat(EdgeBlurId, Mathf.Max(blur, soft));   // 전체 흐림 슬라이더는 각 안개의 기본 흐림 값보다 크면 그 값을 씀
            m.SetFloat(EdgeSoftId, soft);
        }
    }

    // ───────────────────────────────────────────── 6. 전광판 빛번짐
    void CollectBillboards()
    {
        billboards.Clear();
        if (string.IsNullOrWhiteSpace(billboardNames)) return;
        var names = new HashSet<string>();
        foreach (var n in billboardNames.Split(',')) { var t = n.Trim(); if (t.Length > 0) names.Add(t); }
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r != null && names.Contains(r.gameObject.name) && !billboards.Contains(r)) billboards.Add(r);
    }

    Material GlowSource()
    {
        if (glowMaterial != null) return glowMaterial;
#if UNITY_EDITOR
        if (glowFallback == null)
        {
            var sh = Shader.Find("EventHorizon/Room2S/Glow");
            if (sh != null) glowFallback = new Material(sh) { name = "Room2S_Glow(임시)", hideFlags = HideFlags.DontSave };
        }
        return glowFallback;
#else
        return null;
#endif
    }

    static readonly int ModeId = Shader.PropertyToID("_Mode");          // [2026-11-29] 전광판 빛번짐 셰이더 (안쪽만)
    static readonly int OutsideId = Shader.PropertyToID("_Outside");
    static readonly int RimWId = Shader.PropertyToID("_RimW");
    static readonly int CtrId = Shader.PropertyToID("_Ctr");
    static readonly int AxUId = Shader.PropertyToID("_AxU");
    static readonly int AxVId = Shader.PropertyToID("_AxV");
    static readonly int ExtId = Shader.PropertyToID("_Ext");

    void UpdateGlow()
    {
        if (halos.Count == 0) return;
        bool inside = billboardGlowInsideOnly;
        foreach (var h in halos)
        {
            if (h.go == null || h.mr == null) continue;
            if (h.target == null || cam3D == null || !h.target.enabled || !h.target.gameObject.activeInHierarchy) { h.mr.enabled = false; continue; }
            Material m = h.mat;
            m.SetColor(ColorId, billboardGlowColor);
            m.SetFloat(IntensityId, billboardGlowIntensity);
            m.SetFloat(FalloffId, billboardGlowFalloff);
            m.SetFloat(InnerId, billboardGlowInner);
            m.SetFloat(FlickerId, billboardFlicker);
            m.SetFloat(SeedId, h.seed);
            m.SetFloat(OutsideId, inside ? 0f : 1f);

            if (inside && h.mesh != null)
            {
                // [2026-11-29] 안쪽만 (정식 방식): 전광판 모델 메시 그대로 위에 덧그림 → 패널 모양 밖으로는 한 픽셀도 나가지 않음.
                //   테두리 거리는 메시 경계 상자의 가장 얇은 축(두께)을 뺀 나머지 두 축으로 잼
                h.mr.enabled = false;
                Transform tt = h.target.transform;
                Vector3 ls = tt.lossyScale;
                Bounds mb = h.mesh.bounds;
                Vector3 ex = mb.extents;
                Vector3 exW = new Vector3(ex.x * Mathf.Abs(ls.x), ex.y * Mathf.Abs(ls.y), ex.z * Mathf.Abs(ls.z));
                int dAx = (exW.x <= exW.y && exW.x <= exW.z) ? 0 : (exW.y <= exW.z ? 1 : 2);
                int uAx = dAx == 0 ? 1 : 0, vAx = dAx == 2 ? 1 : 2;
                Vector4 axU = Vector4.zero, axV = Vector4.zero; axU[uAx] = 1f; axV[vAx] = 1f;
                float eu = ex[uAx], ev = ex[vAx], su = Mathf.Abs(ls[uAx]), sv = Mathf.Abs(ls[vAx]);
                m.SetFloat(ModeId, 1f);
                m.SetVector(CtrId, new Vector4(mb.center.x, mb.center.y, mb.center.z, 0f));
                m.SetVector(AxUId, axU);
                m.SetVector(AxVId, axV);
                m.SetVector(ExtId, new Vector4(eu, ev, su, sv));
                m.SetFloat(RimWId, Mathf.Max(0.01f, billboardGlowRimWidth * Mathf.Min(eu * su, ev * sv)));
                Matrix4x4 mtx = tt.localToWorldMatrix;
                for (int sub = 0; sub < h.mesh.subMeshCount; sub++)
                    Graphics.DrawMesh(h.mesh, mtx, m, glowLayer, cam3D, sub, null, false, false, false);
                continue;
            }

            h.mr.enabled = true;
            Transform ct = cam3D.transform;
            Bounds b = h.target.bounds;
            float w = Mathf.Max(0.5f, b.size.x), hgt = Mathf.Max(0.5f, b.size.y);
            // 전광판 면 앞에서 카메라 쪽으로 살짝 당겨 놓는다 (뒤의 구조물에 가려지지 않게)
            h.t.SetPositionAndRotation(b.center - ct.forward * 0.4f, ct.rotation);
            m.SetFloat(ModeId, 0f);
            if (inside)
            {
                // 메시를 못 쓰는 전광판(스킨 메시 등): 경계 상자 크기 그대로의 사각형 안쪽 테두리만 빛냄 (크기를 부풀리지 않음)
                h.t.localScale = new Vector3(w, hgt, 1f);
                m.SetVector(RectId, new Vector4(1f, 1f, 0f, 0f));
                m.SetVector(ExtId, new Vector4(1f, 1f, w * 0.5f, hgt * 0.5f));
                m.SetFloat(RimWId, Mathf.Max(0.01f, billboardGlowRimWidth * Mathf.Min(w, hgt) * 0.5f));
            }
            else
            {
                h.t.localScale = new Vector3(w * billboardGlowSize, hgt * billboardGlowSize, 1f);
                m.SetVector(RectId, new Vector4(1f / billboardGlowSize, 1f / billboardGlowSize, 0f, 0f));
            }
        }
    }

    // ───────────────────────────────────────────── 2. 빛줄기
    void CaptureShafts()
    {
        shafts.Clear();
        if (shaftsRoot == null) return;
        foreach (var l in shaftsRoot.GetComponentsInChildren<Light>(true))
        {
            if (l.gameObject.name.StartsWith(ThinName)) continue;   // [2026-11-29] 복제해 둔 가는 빛줄기는 굵은 빛줄기 목록에서 제외
            var s = new ShaftState
            {
                light = l, vol = l.GetComponent<VolumetricAdditionalLight>(), dust = l.GetComponent<SpotLightDust>(),
                intensity = l.intensity, range = l.range, angle = l.spotAngle, color = l.color, shadows = l.shadows, localRot = l.transform.localRotation, localPos = l.transform.localPosition
            };
            s.scattering = s.vol != null ? s.vol.Scattering : 1f;
            shafts.Add(s);
        }
        shafts.Sort((a, b) => a.localPos.x.CompareTo(b.localPos.x));   // [2026-11-27] 왼쪽 → 오른쪽 순서 (날씨가 구름 틈에 차례로 배치)
    }

    void ApplyShafts()
    {
        float cx = 0f;
        if (shafts.Count > 0) { foreach (var q in shafts) cx += q.localPos.x; cx /= shafts.Count; }
        // [2026-11-27] 날씨가 빛줄기를 통제하는 중이면(구름 틈새 방식) 라이트를 틈 위치로 옮겨 쓴다. 맑음이 아니면 밝기 0 → 라이트를 꺼 둠
        bool anchored = bright != null && bright.shaftAnchorsOn;
        for (int si = 0; si < shafts.Count; si++)
        {
            var s = shafts[si];
            if (s.light == null) continue;
            if (anchored)
            {
                float k = s.intensity * shaftIntensity * WS * bright.shaftBrightComp;
                k *= 0.8f + 0.4f * Mathf.Repeat(si * 0.618f + 0.35f, 1f);   // [2026-12-01] 빛줄기마다 밝기가 조금씩 다르게 (모두 똑같으면 인공적으로 보임)
                bool on = shaftsEnabled && si < bright.shaftCount && si < bright.shaftPos.Length && k > 0.5f;
                if (s.light.enabled != on) s.light.enabled = on;
                if (s.dust != null && s.dust.enabled != (on && shaftDust)) s.dust.enabled = on && shaftDust;
                if (!on) continue;
                Vector3 dir = bright.shaftDir.sqrMagnitude > 0.0001f ? bright.shaftDir.normalized : Vector3.down;
                s.light.transform.SetPositionAndRotation(bright.shaftPos[si], Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.98f ? Vector3.forward : Vector3.up));
                s.light.intensity = k;
                s.light.range = s.range * shaftLength * bright.shaftLengthMul;
                float aw = Mathf.Clamp(s.angle * shaftWidth * bright.shaftWidthMul, 1f, 150f);
                s.light.spotAngle = aw;
                float soft = bright.shaftSoftness >= 0f ? bright.shaftSoftness : shaftSoftness;
                s.light.innerSpotAngle = Mathf.Clamp(aw * (1f - soft), 1f, aw);
                s.light.color = s.color * shaftTint * bright.shaftTintMul;
                s.light.shadows = !shaftShadows ? LightShadows.None : (shaftForceShadows ? LightShadows.Soft : s.shadows);
                if (s.vol != null) { s.vol.Scattering = s.scattering * shaftScattering * bright.shaftScatterMul; s.vol.Anisotropy = shaftAnisotropy; }
                continue;
            }
            Vector3 p = s.localPos;
            p.x = cx + (p.x - cx) * shaftSpread + shaftShiftX;
            p.y += shaftShiftY;
            s.light.transform.localPosition = p;
            s.light.enabled = shaftsEnabled && WS > 0.004f;   // [2026-11-27] 날씨가 빛줄기를 0 으로 만들면 라이트를 꺼 둠
            s.light.intensity = s.intensity * shaftIntensity * WS;
            s.light.range = s.range * shaftLength;
            float a = Mathf.Clamp(s.angle * shaftWidth, 1f, 150f);
            s.light.spotAngle = a;
            s.light.innerSpotAngle = Mathf.Clamp(a * (1f - shaftSoftness), 1f, a);
            s.light.color = s.color * shaftTint;
            s.light.shadows = !shaftShadows ? LightShadows.None : (shaftForceShadows ? LightShadows.Soft : s.shadows);
            s.light.transform.localRotation = Quaternion.AngleAxis(shaftTilt, Vector3.forward) * s.localRot;
            if (s.vol != null) { s.vol.Scattering = s.scattering * shaftScattering; s.vol.Anisotropy = shaftAnisotropy; }
            if (s.dust != null && s.dust.enabled != shaftDust) s.dust.enabled = shaftDust;
        }
    }

    // [2026-11-29] ───────────────────────────────────────────── 2-c. 배치한 조명 (LightShafts 밖의 볼륨 스폿 라이트)
    // 날씨(Room2SWeather)의 '배치한 조명 세기'(bright.weatherPlaced) 를 곱해 줌. 플레이 중에만 동작하고 프리팹 · 씬 파일의 값은 바꾸지 않음
    void CapturePlaced()
    {
        placed.Clear(); placedTouched = false;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (var l in GetComponentsInChildren<Light>(true))
        {
            if (l == null || l.type != LightType.Spot) continue;
            if (l.GetComponent<VolumetricAdditionalLight>() == null) continue;                        // 볼륨 안개에 빛줄기로 보이는 라이트만
            if (shaftsRoot != null && l.transform.IsChildOf(shaftsRoot)) continue;                     // LightShafts 안은 위 '빛줄기' 가 이미 조절
            if (l.gameObject.name.StartsWith(ThinName)) continue;                                      // 가는 빛줄기 복제본
            if (l.GetComponent<Room2SLampBeam>() != null) continue;                                    // 가로등 불빛은 날씨와 상관없이 그대로
            SpotLightDust dust = l.GetComponent<SpotLightDust>();
            placed.Add(new PlacedState { light = l, dust = dust, intensity = l.intensity, lightOn = l.enabled, dustOn = dust != null && dust.enabled });
            if (placed.Count <= 6) { if (sb.Length > 0) sb.Append(", "); sb.Append(l.gameObject.name); }
        }
        if (placed.Count > 6) sb.Append(" 외 ").Append(placed.Count - 6).Append("개");
        placedNames = sb.ToString();
    }

    void ApplyPlaced()
    {
        if (placed.Count == 0) return;
        float m = bright != null ? bright.weatherPlaced : 1f;
        if (!placedTouched && Mathf.Abs(m - 1f) < 0.001f) return;   // 날씨가 건드리기 전(배율 1)에는 손대지 않음
        placedTouched = true;
        bool show = m > 0.004f;                                       // 0 에 가까우면 라이트를 꺼 둠 (날씨가 빛줄기를 끌 때와 같은 방식)
        for (int i = 0; i < placed.Count; i++)
        {
            PlacedState s = placed[i];
            if (s.light == null) continue;
            bool on = show && s.lightOn;
            if (s.light.enabled != on) s.light.enabled = on;
            if (s.dust != null) { bool d = on && s.dustOn; if (s.dust.enabled != d) s.dust.enabled = d; }
            if (on) s.light.intensity = s.intensity * m;
        }
    }

    void RestorePlaced()
    {
        foreach (var s in placed)
        {
            if (s == null || s.light == null) continue;
            s.light.intensity = s.intensity;
            s.light.enabled = s.lightOn;
            if (s.dust != null) s.dust.enabled = s.dustOn;
        }
        placed.Clear(); placedTouched = false; placedNames = "";
    }

    // [2026-11-29] ───────────────────────────────────────────── 2-b. 가는 빛줄기
    void BuildThinShafts()
    {
        DestroyThinShafts();
        if (shaftsRoot == null || shafts.Count == 0 || shafts[0].light == null) return;
        ShaftState src = shafts[0];
        for (int i = 0; i < ThinShaftMax; i++)
        {
            GameObject go = Instantiate(src.light.gameObject, shaftsRoot, false);
            go.name = ThinName + i;
            go.hideFlags = HideFlags.DontSave;
            go.SetActive(true);
            Light l = go.GetComponent<Light>();
            if (l == null) { Destroy(go); continue; }
            SpotLightDust dust = go.GetComponent<SpotLightDust>();
            if (dust != null) dust.enabled = false;
            l.enabled = false;
            if (!thinShaftShadows) l.shadows = LightShadows.None;
            thin.Add(new ShaftState
            {
                light = l, vol = go.GetComponent<VolumetricAdditionalLight>(), dust = dust,
                intensity = src.intensity, range = src.range, angle = src.angle, scattering = src.scattering, color = src.color,
                shadows = l.shadows, localRot = l.transform.localRotation, localPos = l.transform.localPosition
            });
        }
    }

    void DestroyThinShafts()
    {
        foreach (var t in thin) if (t != null && t.light != null) Destroy(t.light.gameObject);
        thin.Clear();
    }

    // URP 는 스폿 라이트의 바깥각 ~ 안쪽각 사이를 cos 차이(최소 0.001 로 늘려서)로 감쇠시킨다. 그래서 퍼짐각이 약 5° 보다 좁으면 한가운데조차 밝기가 1 보다 작아진다
    // (예: 2.9° → 약 0.1배). 좁은 빛줄기가 안 보이던 이유 — 이 값의 역수로 밝기를 보정한다. (URP 14 InitializeLightConstants 와 같은 식)
    static float SpotCenterAtten(float outerDeg, float innerDeg)
    {
        float co = Mathf.Cos(outerDeg * 0.5f * Mathf.Deg2Rad), ci = Mathf.Cos(innerDeg * 0.5f * Mathf.Deg2Rad);
        float range = Mathf.Max(0.001f, ci - co);
        float a = Mathf.Clamp01((1f - co) / range);
        return a * a;
    }

    void ApplyThinShafts()
    {
        if (thin.Count == 0) return;
        bool anchored = bright != null && bright.shaftAnchorsOn;
        for (int i = 0; i < thin.Count; i++)
        {
            ShaftState s = thin[i];
            if (s.light == null) continue;
            bool have = anchored && i < bright.thinCount && i < bright.thinPos.Length;
            float aw = 0f, inner = 0f, k = 0f;
            if (have)
            {
                aw = Mathf.Clamp(bright.thinAngle[i], 2f, 150f);                 // 2° 아래는 보정이 너무 커져서 2° 까지만
                float soft = Mathf.Max(0.5f, bright.shaftSoftness >= 0f ? bright.shaftSoftness : shaftSoftness);   // 가는 빛줄기는 가장자리를 더 부드럽게
                inner = Mathf.Clamp(aw * (1f - soft), 1f, aw);
                float spotComp = 1f / Mathf.Max(0.025f, SpotCenterAtten(aw, inner));   // 좁은 각도에서 URP 가 깎는 밝기 보정 (상한 40배)
                k = s.intensity * shaftIntensity * WS * bright.shaftBrightComp * bright.thinPower[i] * spotComp;
            }
            bool on = shaftsEnabled && have && k > 0.5f;
            if (s.light.enabled != on) s.light.enabled = on;
            if (!on) continue;
            Vector3 dir = bright.thinDir[i].sqrMagnitude > 0.0001f ? bright.thinDir[i].normalized : Vector3.down;
            s.light.transform.SetPositionAndRotation(bright.thinPos[i], Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.98f ? Vector3.forward : Vector3.up));
            s.light.intensity = k;
            s.light.range = s.range * shaftLength * bright.shaftLengthMul;
            s.light.spotAngle = aw;
            s.light.innerSpotAngle = inner;
            s.light.color = s.color * shaftTint * bright.shaftTintMul;
            if (s.vol != null) { s.vol.Scattering = s.scattering * shaftScattering * bright.shaftScatterMul; s.vol.Anisotropy = shaftAnisotropy; }
        }
    }

    // 공기 안개 볼륨: 씬에 이미 있으면 그걸 쓰고(플레이 중 복사본만 바꿈), 없으면 이 방이 켜져 있는 동안만 임시로 만든다.
    // (빛줄기는 이 안개가 켜져 있어야만 보인다. 안개 볼륨의 'Enabled' · 'Additional Lights' 가 꺼져 있으면 빛줄기가 안 보임)
    Volume FindOrCreateFogVolume()
    {
        foreach (var v in FindObjectsOfType<Volume>())
        {
            if (v == null || v == fogOwn) continue;
            if (v.sharedProfile != null && v.sharedProfile.Has<VolumetricFogVolumeComponent>()) return v;
        }
        if (fogOwn != null) return fogOwn;
        fogGo = new GameObject("[공기 안개 볼륨 - 자동 생성, 저장 안 됨]");
        fogGo.hideFlags = HideFlags.DontSave;
        fogGo.transform.SetParent(transform, false);
        fogOwn = fogGo.AddComponent<Volume>();
        fogOwn.isGlobal = true;
        fogOwn.priority = 50f;
        fogOwn.weight = 1f;
        fogProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        fogProfile.hideFlags = HideFlags.DontSave;
        fogProfile.Add<VolumetricFogVolumeComponent>(true);
        fogOwn.sharedProfile = fogProfile;
        return fogOwn;
    }

    void DestroyFogVolume()
    {
        if (fogGo != null) Destroy(fogGo);
        if (fogProfile != null) Destroy(fogProfile);
        if (volume == fogOwn) volume = null;
        fogGo = null; fogProfile = null; fogOwn = null;
    }

    void ApplyVolume()
    {
        // [2026-12-09] 진짜 안개는 이 방의 volumetricFog 가 켜져 있거나 전체 스위치(VolumetricFogSwitch)가 켜져 있을 때만. 아니면 볼륨을 만들지 않음
        if (!volumetricFog && !VolumetricFogSwitch.RealFog) { if (fogOwn != null) DestroyFogVolume(); return; }
        if (volume == null)
        {
            if (Time.unscaledTime < nextVolumeFind) return;
            nextVolumeFind = Time.unscaledTime + 1f;
            volume = FindOrCreateFogVolume();
            if (volume == null) return;
        }
        VolumeProfile prof = volume.profile;   // 플레이 중 복사본 (원본 프로필 파일은 안 바뀜)
        if (prof == null) return;
        if (!prof.TryGet(out VolumetricFogVolumeComponent vf)) vf = prof.Add<VolumetricFogVolumeComponent>(true);
        vf.enabled.Override(true);
        vf.enableAdditionalLightsContribution.Override(true);   // 빛줄기(스포트라이트)가 안개에 비치게
        vf.enableMainLightContribution.Override(hazeMainLight);
        vf.density.Override(Mathf.Clamp01(hazeDensity * WH));   // [2026-11-27] 날씨 배율
        vf.distance.Override(hazeDistance);
        vf.attenuationDistance.Override(hazeAttenuation);
        vf.baseHeight.Override(hazeBaseHeight);
        vf.maximumHeight.Override(Mathf.Max(hazeMaxHeight, hazeBaseHeight + 1f));
        vf.maxSteps.Override(hazeSteps);
        vf.blurIterations.Override(hazeBlur);
    }

    // ───────────────────────────────────────────── 3. 원경 실루엣
    void CollectSilhouette()
    {
        sil.Clear();
        // 실루엣용 복사본 (렌더 큐만 바꾸므로 원본 재질 파일은 그대로 둠)
        if (silRuntime != null) Destroy(silRuntime);
        silRuntime = silhouetteMaterial != null ? new Material(silhouetteMaterial) { name = silhouetteMaterial.name + "(런타임)", hideFlags = HideFlags.DontSave } : null;
        foreach (var r in silhouetteRenderers) if (r != null && !sil.Contains(r)) sil.Add(r);
        Transform far = Room2SGroupNames.Find(transform, farGroupName);   // [2026-12-02] also finds "Background"
        if (far == null) return;
        foreach (var r in far.GetComponentsInChildren<Renderer>(true))
            if (r != null && !sil.Contains(r) && IsMaterialless(r)) sil.Add(r);
    }

    static bool IsMaterialless(Renderer r)
    {
        Material[] mats = r.sharedMaterials;
        if (mats == null || mats.Length == 0) return true;
        foreach (var m in mats)
        {
            if (m == null || m.shader == null) return true;
            string n = m.name;
            if (n == "Lit" || n == "Default-Material" || n == "No Name" || n.StartsWith("lambert") || m.shader.name.StartsWith("Hidden/InternalError")) return true;
        }
        return false;
    }

    void ApplySilhouette()
    {
        if (!silhouetteEnabled || silhouetteMaterial == null) return;
        if (silRuntime == null) silRuntime = new Material(silhouetteMaterial) { name = silhouetteMaterial.name + "(런타임)", hideFlags = HideFlags.DontSave };
        // 원경 안개막이 켜져 있으면 실루엣을 불투명(2450)으로 먼저 그려 막이 위에 덮이게(= 실루엣이 흐려짐),
        // 꺼져 있으면 막(2990)보다 나중(3000)에 그려 검게 유지
        int q = (farVeilEnabled && farVeilAmount > 0.001f) ? 2450 : 3000;
        if (silRuntime.renderQueue != q) silRuntime.renderQueue = q;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        foreach (var r in sil)
        {
            if (r == null) continue;
            if (r.sharedMaterial != silRuntime)
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = silRuntime;
                r.sharedMaterials = arr;
            }
            r.GetPropertyBlock(mpb);
            Color silCol = Dim(silhouetteColor, BFar);   // [2026-12-01] 원경 밝기 배율
            mpb.SetColor(BaseColorId, silCol);
            mpb.SetColor(ColorId, silCol);
            r.SetPropertyBlock(mpb);
            r.shadowCastingMode = silhouetteCastShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    // ───────────────────────────────────────────── 4. 하늘
    void CaptureSky()
    {
        skyCtl = FindObjectOfType<StageSkyboxColor>();
        if (skyCtl == null) return;
        oChangeTint = skyCtl.changeTint; oChangeFog = skyCtl.changeFog; oChangeTopFog = skyCtl.changeTopFog; oChangeMie = skyCtl.changeMie;
        oTint = skyCtl.tint; oFog = skyCtl.fogColor; oTopFog = skyCtl.topFogColor; oMie = skyCtl.mieTint; oExposure = skyCtl.exposureScale;
        skyCaptured = true;
    }

    void ApplySky()
    {
        if (skyCtl == null) { if (skyEnabled) CaptureSky(); if (skyCtl == null) return; }
        if (!skyEnabled) { RestoreSky(); return; }
        skyCtl.changeTint = skyCtl.changeFog = skyCtl.changeTopFog = skyCtl.changeMie = true;
        skyCtl.tint = WT(skyTint); skyCtl.fogColor = WT(skyFogColor); skyCtl.topFogColor = WT(skyTopFogColor); skyCtl.mieTint = WT(skyMieTint);
        skyCtl.exposureScale = skyExposure * KSky * WSky;   // [2026-12-01] K → KSky (하늘은 전체 밝기에서 뺄 수 있음)   // [2026-11-27] 날씨 하늘 밝기 배율
    }

    void RestoreSky()
    {
        if (!skyCaptured || skyCtl == null) return;
        skyCtl.changeTint = oChangeTint; skyCtl.changeFog = oChangeFog; skyCtl.changeTopFog = oChangeTopFog; skyCtl.changeMie = oChangeMie;
        skyCtl.tint = oTint; skyCtl.fogColor = oFog; skyCtl.topFogColor = oTopFog; skyCtl.mieTint = oMie; skyCtl.exposureScale = oExposure;
    }

    // ───────────────────────────────────────────── 5. 입체감 조명
    void BuildKey()
    {
        DestroyKey();
        if (!Application.isPlaying) return;
        keyGo = new GameObject("[입체감 방향광 - 자동 생성, 저장 안 됨]");
        keyGo.hideFlags = HideFlags.DontSave;
        keyGo.transform.SetParent(transform, false);
        keyLight = keyGo.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.shadowStrength = 0.85f;
    }

    void DestroyKey()
    {
        if (keyGo != null) Destroy(keyGo);
        keyGo = null; keyLight = null;
    }

    void ApplyKey()
    {
        if (!keyLightEnabled) { if (keyGo != null) keyGo.SetActive(false); return; }
        if (keyLight == null) BuildKey();
        if (keyLight == null) return;
        if (!keyGo.activeSelf) keyGo.SetActive(true);
        keyLight.color = keyColor * WKT;                 // [2026-11-27] 날씨 방향광 색조
        keyLight.intensity = keyIntensity * K * BKey * WK;   // [2026-12-01] 세부 밝기      // [2026-11-27] 날씨 방향광 세기 배율
        keyLight.shadows = keyShadows ? LightShadows.Soft : LightShadows.None;
        keyLight.transform.rotation = Quaternion.Euler(keyEuler);
    }

    // [2026-12-03] F7 패널 "안개 값 복사 (텍스트)" · "전광판 · 근경 안개 값 복사" 로 복사한 글을 그대로 붙여넣기
    [ContextMenu("클립보드의 안개 값 붙여넣기 (텍스트)")]
    void PasteTextFromClipboard()
    {
#if UNITY_EDITOR
        TextValuePaste.PasteFromClipboardEditor(this, "Room2SAtmosphere 안개 값");
#else
        string sk; TextValuePaste.Apply(this, GUIUtility.systemCopyBuffer, out sk);
#endif
    }

    // ───────────────────────────────────────────── 편집 보조
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.95f);
        Gizmos.DrawLine(new Vector3(-120f, mistFloorY, 0f), new Vector3(120f, mistFloorY, 0f));
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.35f);
        Gizmos.DrawLine(new Vector3(-120f, mistFloorY + Mathf.Max(0.1f, mistHeight), 0f), new Vector3(120f, mistFloorY + Mathf.Max(0.1f, mistHeight), 0f));
    }
}

/// <summary>인스펙터에서 변수 이름 대신 한글 이름과 설명을 보여 주는 표시용 속성 (Assets/Editor/KoLabelDrawer.cs 가 그림)</summary>
// [2026-12-02] Model group names: Korean (근경/중경/원경) or English (Foreground/Midground/Background) both work
public static class Room2SGroupNames
{
    public static string Alt(string n)
    {
        switch (n == null ? "" : n.Trim())
        {
            case "근경": return "Foreground"; case "중경": return "Midground"; case "원경": return "Background";
            case "Foreground": return "근경"; case "Midground": return "중경"; case "Background": return "원경";
        }
        return null;
    }
    public static Transform Find(Transform root, string n)
    {
        if (root == null || string.IsNullOrEmpty(n)) return null;
        Transform t = root.Find(n);
        if (t == null) { string a = Alt(n); if (a != null) t = root.Find(a); }
        return t;
    }
}

public class KoLabelAttribute : PropertyAttribute
{
    public readonly string label, tooltip;
    public readonly float min, max;
    public KoLabelAttribute(string label, string tooltip = "", float min = 0f, float max = 0f)
    {
        this.label = label; this.tooltip = tooltip; this.min = min; this.max = max;
    }
}
