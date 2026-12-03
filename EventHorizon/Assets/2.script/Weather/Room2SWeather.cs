using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

/// <summary>
/// [2026-11-27] 2스테이지(야외 폐허 실험실) 날씨 시스템 — 방 프리팹 최상위(Room 컴포넌트가 있는 오브젝트)에 붙인다.
///
///  날씨 4종 : 맑음 / 이슬비(잔잔) / 소나기 + 강풍 / 먼지 바람.  (+ 사용자 정의 1칸)
///  플레이 중에 맨 위 "현재 날씨"를 바꾸면 서서히 전환된다. 화면 왼쪽 위 패널(F7)에서도 같은 일을 하고, 슬라이더로 세부 조정도 된다. [2026-11-29 패널 키 F8 → F7]
///
///  하는 일
///   · 비 : 먼 비 / 가까운 비 / 아주 가까운 굵은 비 3겹 + 바람에 따라 기울어짐 + 돌풍
///   · 바닥 · 발판에 떨어진 빗방울이 튀는 물방울 + 번지는 물결 + 발판 아랫면에서 뚝뚝 떨어지는 물방울
///     (타일맵에서 윗면 · 아랫면을 자동으로 찾음 — 타일은 건드리지 않음)
///   · 젖은 느낌 : 타일맵이 푸르게 어두워지고 윗면에 물빛 반사 / 3D 구조물(근경 · 중경)은 어두워지고 번들거림
///   · [2026-12-01] 비를 맞는 타일 윗면이 점점이 젖어 들고(젖은 얼룩), 군데군데 얕은 물웅덩이가 차오름. 웅덩이 위 빗방울은 더 큰 물결을 만듦.
///     캐릭터가 젖은 바닥 · 웅덩이를 걷거나 착지하면 발에서 물이 튀고 물결이 생김 ('캐릭터 발 물튐' 칸에서 켜기/끄기 · 세기 조절)
///   · 공기 : 방 전체 밝기 · 빛줄기 · 안개 진하기 · 안개/하늘 색조 · 화면 색 덮기 · 번개(번쩍임) — Room2SBrightness / Room2SAtmosphere 와 연결
///   · 먼지 입자 · 바람 줄기 : 바람 방향으로 흐르는 먼지 알갱이와 가는 가로 줄
///
///  모두 "플레이 중에만" 만들어지고 저장되지 않는다. 방을 나가면 모두 정리된다. 원본 모델 · 재질 · 타일 파일은 건드리지 않는다.
///  비 · 먼지는 2D 카메라(Camera_2D)에 그려진다 (타일맵과 같은 Sorting Order 규칙 — 아래 'Sorting Order' 칸).
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(31900)]
public class Room2SWeather : MonoBehaviour
{
    /// <summary>지금 켜져 있는 방의 날씨 (다른 스크립트에서 Room2SWeather.Current.SplashAt(...) 처럼 쓸 수 있음). 없으면 null</summary>
    public static Room2SWeather Current { get; private set; }

    static Room2SWeatherType s_last;
    static bool s_has;
    static Mesh s_quad;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Current = null; s_has = false; s_quad = null; }

    // ═══════════════════════════════════════════════════════════════ 날씨 선택
    // [2026-11-29] 이 방 날씨 잠금: 한 가지 날씨만 쓰는 방(맑음 맵 · 이슬비 맵 · 소나기 맵 등)은 여기서 잠근다. 잠그면 그 날씨에 필요 없는 항목이 인스펙터 · F7 패널에서 사라지고 효과도 꺼진다.
    [Header("★ 이 방 날씨 잠금 — 한 가지 날씨만 쓰는 방이면 고르세요 (조명 · 빛줄기 · 안개 · 구름은 그대로 남고, 다른 날씨 항목만 사라짐)")]
    [KoLabel("이 방 날씨 잠금", "잠금 없음 = 예전처럼 모든 날씨 사용. 맑음/이슬비/소나기 전용으로 잠그면 그 날씨와 관계없는 항목(다른 날씨 값 · 비 · 번개 · 먼지 등)이 인스펙터와 패널에서 사라지고 그 효과도 꺼진다. 조명 · 빛줄기 · 안개 · 구름 같은 값은 그대로 남는다")] public Room2SWeatherLock roomLock = Room2SWeatherLock.None;

    [Header("★ 현재 날씨 — 플레이 중에 바꾸면 서서히 전환됨 (화면 왼쪽 위 패널 · F7 로도 바꿀 수 있음)")]   // [2026-11-29] F8 → F7
    [KoLabel("현재 날씨", "지금 이 방의 날씨. 플레이 중에 바꾸면 '전환 시간'에 걸쳐 서서히 바뀐다")] public Room2SWeatherType weather = Room2SWeatherType.Drizzle;
    [KoLabel("방에 들어올 때 날씨 정하기", "방에 들어올 때 날씨를 정하는 방법. 고정 = 위 '현재 날씨' 그대로, 가중치 랜덤 = 아래 가중치로 방마다 다르게")] public Room2SWeatherStart startMode = Room2SWeatherStart.Fixed;
    [KoLabel("이전 방 날씨 이어받기", "켜면 바로 앞 방의 날씨를 이어받아 시작 (방을 옮겨도 날씨가 끊기지 않음). 켜져 있으면 '시작 방식'보다 우선")] public bool continueFromPrevious = false;
    [KoLabel("전환 시간 (초)", "날씨가 바뀔 때 서서히 섞이는 시간 (초). 0 = 즉시", 0f, 20f)] public float transitionTime = 4f;

    [Header("랜덤 · 자동 변화")]
    [KoLabel("가중치: 맑음", "'가중치 랜덤' 에서 맑음이 뽑힐 비중", 0f, 5f)] public float weightClear = 1f;
    [KoLabel("가중치: 이슬비", "이슬비가 뽑힐 비중", 0f, 5f)] public float weightDrizzle = 2f;
    [KoLabel("가중치: 소나기+강풍", "소나기 + 강풍이 뽑힐 비중", 0f, 5f)] public float weightStorm = 1f;
    [KoLabel("가중치: 먼지 바람", "먼지 바람이 뽑힐 비중", 0f, 5f)] public float weightDust = 1f;
    [KoLabel("방 안에서 자동 변화", "켜면 방 안에서도 날씨가 몇십 초마다 저절로 바뀜 (위 가중치로 뽑음)")] public bool autoChange = false;
    [KoLabel("자동 변화 간격 (초, 최소/최대)", "자동으로 바뀌는 간격 (초) — 최소 / 최대")] public Vector2 autoChangeInterval = new Vector2(45f, 90f);

    // ═══════════════════════════════════════════════════════════════ 날씨별 세부 값
    [Header("날씨별 세부 값 — 칸을 펼쳐서 조절 (플레이 중 바로 반영) ▼ 맑음")]
    public Room2SWeatherProfile clearProfile = Room2SWeatherProfile.MakeClear();
    [Header("▼ 이슬비 — 세부 값")]
    public Room2SWeatherProfile drizzleProfile = Room2SWeatherProfile.MakeDrizzle();
    [Header("▼ 소나기 + 강풍 — 세부 값")]
    public Room2SWeatherProfile stormProfile = Room2SWeatherProfile.MakeStorm();
    [Header("▼ 먼지 바람 — 세부 값")]
    public Room2SWeatherProfile dustProfile = Room2SWeatherProfile.MakeDustWind();
    [Header("▼ 사용자 정의 — 세부 값")]
    public Room2SWeatherProfile customProfile = Room2SWeatherProfile.MakeDrizzle();

    // ═══════════════════════════════════════════════════════════════ 표시 · 성능
    [Header("표시 · 성능")]
    [KoLabel("입자 켜기", "끄면 비 · 먼지 · 물방울 입자가 모두 사라짐 (젖은 색 · 밝기 · 안개 변화는 그대로)")] public bool particlesEnabled = true;
    [KoLabel("입자 양 배율", "입자 양 배율 (성능용). 1 = 설정 그대로, 0.5 = 절반", 0.1f, 2f)] public float quality = 1f;
    [KoLabel("먼 비·먼지 Sorting Order", "멀리 있는 비 · 먼지의 Sorting Order. 타일맵(trap 1002 / Platform 1003 / Grund 1004) 뒤에 두려면 1001 정도 (안개 뒤쪽 1000 바로 위)")] public int backOrder = 1001;
    [KoLabel("젖은 윗면 반사 Sorting Order", "젖은 윗면 반사의 Sorting Order (타일맵 바로 위)")] public int sheenOrder = 1005;
    [KoLabel("물방울·물결 Sorting Order", "튀는 물방울 · 물결 · 뚝뚝 떨어지는 물방울의 Sorting Order (젖은 윗면 반사 위, 문 2000 · 캐릭터 4000 아래)")] public int groundFxOrder = 1006;
    [KoLabel("앞쪽 비·먼지 Sorting Order", "앞쪽 비 · 먼지의 Sorting Order. 캐릭터(4000)와 앞쪽 안개(4500)보다 커야 앞을 지나감")] public int frontOrder = 4600;
    [KoLabel("화면 색 덮개 Sorting Order", "화면 색 덮기 · 번개 · 어두워짐 막의 Sorting Order (맨 위)")] public int tintOrder = 4700;

    [Header("타일맵 인식 (튀는 물방울 · 젖은 반사가 놓일 자리)")]
    [KoLabel("타일맵 윗면 인식", "끄면 타일맵을 읽지 않음 → 튀는 물방울 · 물결 · 뚝뚝 · 젖은 윗면 반사가 사라짐")] public bool detectTiles = true;
    [KoLabel("윗면 높이 보정", "타일 윗면 높이 보정 (월드 단위). 물방울이 타일 윗면보다 떠 보이면 음수로, 파묻혀 보이면 양수로", -1f, 1f)] public float surfaceOffsetY = 0f;
    [KoLabel("지붕 검사 칸 수", "윗면 위로 이 칸 수 안에 다른 타일(지붕)이 있으면 비가 덜 튐", 1f, 30f)] public int shelterRows = 12;
    [KoLabel("윗면 반사 띠 두께", "젖은 윗면 반사 띠의 두께 (월드 단위)", 0.03f, 0.6f)] public float sheenHeight = 0.2f;
    [KoLabel("인식된 윗면 선 표시", "켜면 Scene 뷰(와 Game 뷰의 Gizmos)에 인식된 윗면(초록) · 아랫면(파랑) 선을 그림. 위치가 어긋났는지 확인용")] public bool showSurfaceGizmo = false;
    [KoLabel("물결 내림", "빗방울이 타일 윗면에 닿아 생기는 물결(파문)을 아래로 내리는 정도 (월드 단위). 물결이 타일 위에 떠 보이면 키우고, 파묻혀 보이면 줄임. 튀는 물방울은 그대로", 0f, 0.5f)] public float rippleDrop = 0.14f;   // [2026-11-27] 새로 추가

    // [2026-12-01] 젖는 바닥 · 물웅덩이 (양은 날씨별 세부 값의 '타일 젖은 얼룩' · '물웅덩이 양')
    [Header("젖는 바닥 · 물웅덩이 (양은 아래 날씨별 세부 값의 '타일 젖은 얼룩' · '물웅덩이 양')")]
    [KoLabel("들어올 때 이미 젖어 있기", "켜면 방에 들어왔을 때 바닥이 이미 젖어 있고 웅덩이도 차 있음 (비가 계속 오던 방). 끄면 마른 바닥에서 시작해 비를 맞으며 서서히 젖어 들고 웅덩이가 차오름")] public bool startAlreadyWet = true;
    [KoLabel("젖은 얼룩 깊이", "타일 윗변에서 아래로 젖은 얼룩 · 물 자국이 내려오는 깊이 (월드 단위). 얇은 발판 아래로 얼룩이 삐져나와 보이면 줄이세요", 0.1f, 1.5f)] public float soakDepth = 0.55f;
    [KoLabel("웅덩이 크기 배율", "물웅덩이 하나하나의 가로 크기 배율", 0.4f, 2.5f)] public float puddleSize = 1f;
    [KoLabel("웅덩이 배치 번호", "숫자를 바꾸면 웅덩이 자리가 다시 뽑힘 (같은 숫자 = 항상 같은 자리). 마음에 드는 배치가 나올 때까지 바꿔 보세요", 0f, 99f)] public int puddleSeed = 7;

    [Header("캐릭터 발 물튐 (젖은 바닥 · 웅덩이를 걷거나 착지할 때)")]
    [KoLabel("발 물튐 켜기", "켜면 캐릭터가 젖은 바닥을 걷거나 착지할 때 발 위치에서 물이 튀고 물결이 생김. 웅덩이 안에서는 더 크게 튐")] public bool footSplashEnabled = true;
    [KoLabel("발 물튐 세기", "발에서 튀는 물 · 물결의 세기 (0 = 없음, 1 = 기본, 3 = 아주 크게)", 0f, 3f)] public float footSplashPower = 1f;
    [KoLabel("걸음 간격", "이 거리(월드 단위)를 걸을 때마다 한 번 튐. 작을수록 자주", 0.4f, 2.5f)] public float footStepDistance = 1.1f;

    [Header("구름 · 날씨 라이팅 (2스테이지 3D 배경이 있는 방 — Room2S_01 등)")]
    [KoLabel("구름 켜기", "끄면 화면 위쪽 구름이 사라짐 (날씨별 구름 양 · 높이는 패널 '구름' 탭 / 아래 날씨별 세부 값)")] public bool cloudsEnabled = true;
    [KoLabel("구름 거리", "구름이 놓이는 3D 카메라로부터의 거리. 중경(약 130~160)보다 멀고 원경 안개막(195)보다는 가깝게. 이보다 가까운 3D 구조물은 구름 앞에 남음", 100f, 194f)] public float cloudDepth = 175f;
    [KoLabel("날씨가 빛줄기 · 라이팅 바꾸기", "켜면 날씨에 따라 빛줄기(맑음에서만) · 방향광 · 하늘 · 안개막이 바뀜. 끄면 예전처럼 Room2SAtmosphere 값 그대로 (빛줄기가 항상 켜짐)")] public bool lightingByWeather = true;
    [KoLabel("구름 · 빛줄기 월드 고정", "1 = 구름 · 구름 틈 · 빛줄기 · 하늘 빛무리가 월드에 고정되어, 캐릭터(카메라)가 움직여도 따라오지 않고 먼 하늘처럼 아주 조금만 밀려남. 0 = 예전처럼 화면에 붙어 캐릭터를 따라다님", 0f, 1f)] public float cloudWorldLock = 1f;   // [2026-11-27] 새로 추가

    // [2026-12-01 2차] 번개 종류
    [Header("번개 (횟수 · 밝기는 날씨별 세부 값의 '번개')")]
    [KoLabel("번개 종류 섞기", "켜면 번개가 칠 때마다 4가지 중 하나가 나옴: 갈래 번개(빠르게 세 번 번쩍) / 구름 속 번개(멀리서 은은하게 길게 밝아짐) / 연속 번개(여러 번 잇달아 깜빡이다 마지막에 크게) / 가까운 낙뢰(아주 밝은 한 방 + 긴 잔광). 끄면 예전처럼 갈래 번개만")] public bool lightningMix = true;

    [Header("소리 (선택 — 비워 두면 소리 없음)")]
    [KoLabel("비 소리", "비 소리 (반복 재생). 비 양에 따라 볼륨이 커짐")] public AudioClip rainLoop;
    [KoLabel("바람 소리", "바람 소리 (반복 재생). 바람 세기 · 먼지 양에 따라 볼륨이 커짐")] public AudioClip windLoop;
    [Tooltip("천둥 소리 (여러 개 넣으면 무작위). 번개 후 0.4~2.6초 뒤에 재생")]
    public AudioClip[] thunderClips;
    [KoLabel("소리 크기", "", 0f, 1f)] public float volume = 0.8f;
    [KoLabel("오디오 믹서 그룹", "소리를 내보낼 오디오 믹서 그룹 (비워 두면 기본)")] public AudioMixerGroup mixerGroup;

    [Header("디버그 패널 — QA 빌드 전에는 끄기")]
    [KoLabel("디버그 패널 열고 시작", "켜면 플레이 시작 때 화면 왼쪽 위에 날씨 조절 패널이 열림 (Unity 에디터와 개발 빌드에서만 보임). 끄면 닫힌 채로 시작하고 아래 키로 열 수 있음")] public bool showPanel = true;
    // [2026-11-29] F8 은 증강 시험 방 키(AugmentOfferDirector)와 겹쳐서 F7 로 바꿈. 칸 이름을 새로 지어서, 예전 프리팹에 저장돼 있던 F8 값이 아니라 이 기본값이 쓰임
    [KoLabel("패널 열기/닫기 키", "패널 열기 / 닫기 키 (기본 F7). 다른 기능 키와 겹치면 여기서 바꾸세요")] public KeyCode panelToggleKey = KeyCode.F7;
    [KoLabel("패널 크기 배율", "패널 크기 배율", 0.6f, 2f)] public float panelScale = 1f;

    [Header("자동 연결")]
    [KoLabel("입자 셰이더", "날씨 입자 셰이더 (Atmosphere 폴더의 Room2SWeatherParticle). 비어 있으면 이름으로 자동으로 찾음")] public Shader particleShader;
    [KoLabel("구름 셰이더", "구름 셰이더 (Atmosphere 폴더의 Room2SWeatherCloud). 비어 있으면 이름으로 자동으로 찾음 (빌드에서는 여기에 넣어 둬야 함 — 설치 메뉴가 자동으로 넣어 줌)")] public Shader cloudShader;   // [2026-11-27] 새로 추가

    // ═══════════════════════════════════════════════════════════════ 내부
    class Fx
    {
        public GameObject go; public ParticleSystem ps; public ParticleSystemRenderer pr; public Material mat; public float acc, acc2;   // acc2 = 보조 누적값 (물보라 중 바닥 물안개)
    }

    class OverlayQuad
    {
        public GameObject go; public MeshRenderer mr; public Material mat;
    }

    const float DropG = 16f;                       // 튀는 물방울 · 뚝뚝 떨어지는 물방울의 중력 (월드 단위/초²)
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int ModeId = Shader.PropertyToID("_Mode");
    static readonly int PowerId = Shader.PropertyToID("_Power");
    static readonly int SquashId = Shader.PropertyToID("_Squash");
    static readonly int SrcId = Shader.PropertyToID("_SrcBlend");
    static readonly int DstId = Shader.PropertyToID("_DstBlend");
    static readonly int FlipId = Shader.PropertyToID("_Flip");           // [2026-11-29] 물줄기 머리/꼬리 방향
    static readonly int WetId = Shader.PropertyToID("_Wet");             // [2026-12-01] 젖은 얼룩의 젖음 / 웅덩이의 하늘 반사 밝기
    static readonly int FillId = Shader.PropertyToID("_Fill");           // [2026-12-01] 웅덩이 수위
    const float RainFlip = 0f;                                             // 빗줄기 머리가 위쪽으로 보이면 1 로 (Stretch 빌보드 UV 방향 확인용)
    // [2026-11-27] 구름 셰이더 속성
    static readonly int cColorLit = Shader.PropertyToID("_ColorLit");
    static readonly int cColorShade = Shader.PropertyToID("_ColorShade");
    static readonly int cRimColor = Shader.PropertyToID("_RimColor");
    static readonly int cAmount = Shader.PropertyToID("_Amount");
    static readonly int cBandY = Shader.PropertyToID("_BandY");
    static readonly int cThick = Shader.PropertyToID("_Thick");
    static readonly int cOpacity = Shader.PropertyToID("_Opacity");
    static readonly int cScale = Shader.PropertyToID("_Scale");
    static readonly int cSpeed = Shader.PropertyToID("_Speed");
    static readonly int cSoft = Shader.PropertyToID("_Soft");
    static readonly int cAspect = Shader.PropertyToID("_Aspect");
    static readonly int cUVScale = Shader.PropertyToID("_UVScale");
    static readonly int cGapsA = Shader.PropertyToID("_GapsA");
    static readonly int cGapsB = Shader.PropertyToID("_GapsB");
    static readonly int cGapY = Shader.PropertyToID("_GapY");
    static readonly int cGapR = Shader.PropertyToID("_GapR");
    static readonly int cGapRY = Shader.PropertyToID("_GapRY");
    static readonly int cGapDir = Shader.PropertyToID("_GapDir");
    static readonly int cGapOpen = Shader.PropertyToID("_GapOpen");
    static readonly int cGapScaleA = Shader.PropertyToID("_GapScaleA");   // [2026-11-29] 가는 빛줄기용 작은 틈 (틈마다 크기 배율)
    static readonly int cGapScaleB = Shader.PropertyToID("_GapScaleB");
    static readonly int cRim = Shader.PropertyToID("_Rim");
    static readonly int cScroll = Shader.PropertyToID("_Scroll");       // [2026-11-27] 월드 고정용 화면 밀림
    static readonly int cDetail = Shader.PropertyToID("_Detail");
    static readonly int cContrast = Shader.PropertyToID("_Contrast");
    // [2026-11-30] 구름 3차 (모양 · 가장자리 · 먼 층 · 햇빛)
    static readonly int cForm = Shader.PropertyToID("_Form");
    static readonly int cWisp = Shader.PropertyToID("_Wisp");
    static readonly int cFar = Shader.PropertyToID("_Far");
    static readonly int cSilver = Shader.PropertyToID("_Silver");
    static readonly int cSunTint = Shader.PropertyToID("_SunTint");
    static readonly int cMorph = Shader.PropertyToID("_Morph");
    static readonly int cLightDir = Shader.PropertyToID("_LightDir");
    static readonly int cSunColor = Shader.PropertyToID("_SunColor");

    readonly Room2SWeatherProfile shown = new Room2SWeatherProfile();      // 지금 화면에 쓰는 (섞는 중인) 값
    readonly Room2SWeatherProfile blendFrom = new Room2SWeatherProfile();  // 전환 시작 때의 값
    Room2SWeatherType appliedType;
    float blendT = 1f;
    float autoTimer;
    float windNow;
    float windRain;    // [2026-11-29] 빗줄기 기울기용 바람 (돌풍을 약하게 · 느리게 반영)

    GameObject root;
    readonly List<Fx> allFx = new List<Fx>();
    Fx rainBack, rainMain, rainNear, splash, ripple, drip, dustBack, dustFront, streak, spray;   // [2026-11-29] spray = 물보라 · 물안개 ([2026-12-01] glint = 젖은 바닥 반짝임 제거)
    OverlayQuad tintQuad, darkQuad;
    GameObject sheenGo; MeshFilter sheenMf; MeshRenderer sheenMr; Material sheenMat; Mesh sheenMesh;
    // [2026-12-01] 젖은 얼룩 · 물웅덩이 (윗면 반사 띠와 같은 방식의 월드 좌표 메시)
    MeshFilter soakMf; MeshRenderer soakMr; Material soakMat; Mesh soakMesh;
    MeshFilter puddleMf; MeshRenderer puddleMr; Material puddleMat; Mesh puddleMesh;
    float wetNow, puddleNow;                                            // 지금 바닥이 젖은 정도 · 웅덩이 수위 (비를 맞으며 서서히 오르고, 그치면 천천히 내려감)
    float builtSoakDepth, builtPuddleSize, builtRippleDrop; int builtPuddleSeed;
    float curtainPhase;                                                 // 비 장막(짙고 옅은 비의 띠)이 바람 따라 흘러가는 위치
    // [2026-12-01] 캐릭터 발 물튐
    PlayerController footOwner; Collider2D footCol;
    bool footHas, footWasGround; Vector2 footPrev; float footTravel, footAir, footFall, footLastTime;

    Camera cam2D; float nextCamFind; float viewZ;
    Camera cam3D; float nextCam3DFind;                                  // [2026-11-27] 구름 · 빛줄기용 3D 카메라
    Room2SAtmosphere atmo;                                              // [2026-11-27] 빛줄기 라이트 정보
    GameObject cloudGo; MeshRenderer cloudMr; Material cloudMat;        // [2026-11-27] 구름 막
    bool cloudWarned;
    Room2SBrightness bright; bool addedBright;
    bool needDarkFallback;

    Room2SWeatherSurfaces.Result surf;
    bool surfDirty = true;
    Vector3 scanPos;
    float builtOffset, builtSheenH;
    readonly List<Tilemap> tmList = new List<Tilemap>();
    readonly List<Color> tmBase = new List<Color>();
    Color lastMul = Color.white;

    float flash, flashT0 = -999f, flashAmp, nextFlash = -1f, thunderAt = -1f;
    // [2026-12-01 2차] 번개 종류: 0 갈래 / 1 구름 속 / 2 연속 / 3 가까운 낙뢰
    int flashKind; float flashSeed; int flashCount;
    readonly float[] flashAt = new float[8];
    readonly float[] flashPow = new float[8];

    AudioSource srcRain, srcWind, srcThunder;

    bool panelOpen; bool inputBroken; Vector2 panelScroll;
    float lastRainLen = -1f, lastTurb = -1f;

    /// <summary>지금 화면에 쓰이고 있는 (섞는 중인) 날씨 값 — 읽기 전용으로 쓸 것</summary>
    public Room2SWeatherProfile Shown { get { return shown; } }
    /// <summary>비가 눈에 띄게 내리는 중인지 (게임 로직에서 참고용)</summary>
    public bool IsRaining { get { return shown.rainAmount > 40f; } }
    /// <summary>[2026-12-01] 지금 바닥이 젖은 정도 (0 마름 ~ 1 흠뻑)</summary>
    public float WetNow { get { return wetNow; } }
    /// <summary>[2026-12-01] 지금 웅덩이 수위 (0 없음 ~ 1 가득)</summary>
    public float PuddleNow { get { return puddleNow; } }
    /// <summary>지금 바람의 가로 속도 (돌풍 반영, + 는 오른쪽)</summary>
    public float WindNow { get { return windNow; } }

    // ───────────────────────────────────────────── 생명주기
#if UNITY_EDITOR
    void Reset()
    {
        particleShader = Shader.Find("EventHorizon/Room2S/WeatherParticle");
    }
#endif

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        Current = this;
        EnsureBrightness();
        atmo = GetComponent<Room2SAtmosphere>();   // [2026-11-27] 빛줄기 정보를 읽기 위해
        needDarkFallback = GetComponent<RoomLighting>() == null && GetComponent<Room2SAtmosphere>() == null;

        Room2SWeatherType t = weather;
        if (roomLock != Room2SWeatherLock.None) t = Room2SWeatherLockInfo.TypeOf(roomLock);   // [2026-11-29] 잠근 방은 잠근 날씨로만 시작 (이전 방 날씨 · 랜덤 · 자동 변화 무시)
        else if (continueFromPrevious && s_has) t = s_last;
        else if (startMode == Room2SWeatherStart.RandomWeighted) t = PickWeighted(false, weather);
        weather = t;
        appliedType = t;
        // [2026-11-29] 새로 생긴 칸(물보라 · 젖은 바닥 반짝임 · 질감 순화 · 배치한 조명 세기)이 비어 있으면(-1) 날씨별 기본값으로 채움 — 예전 프리팹에 저장된 값은 건드리지 않음
        clearProfile.ResolveNew(Room2SWeatherType.Clear);
        drizzleProfile.ResolveNew(Room2SWeatherType.Drizzle);
        stormProfile.ResolveNew(Room2SWeatherType.Storm);
        dustProfile.ResolveNew(Room2SWeatherType.DustWind);
        customProfile.ResolveNew(Room2SWeatherType.Custom);
        shown.CopyFrom(ProfileOf(t));
        ApplyLockMask(shown);   // [2026-11-29]
        blendFrom.CopyFrom(shown);
        blendT = 1f;
        // [2026-12-01] 바닥 젖음 · 웅덩이 수위의 시작 값
        wetNow = startAlreadyWet ? WetTarget() : 0f;
        puddleNow = startAlreadyWet ? PuddleTarget() : 0f;
        footHas = false; footOwner = null; footCol = null; footLastTime = -999f;
        s_last = t; s_has = true;
        autoTimer = Random.Range(Mathf.Min(autoChangeInterval.x, autoChangeInterval.y), Mathf.Max(autoChangeInterval.x, autoChangeInterval.y));
        flash = 0f; flashT0 = -999f; nextFlash = -1f; thunderAt = -1f;
        panelOpen = showPanel;
        lastRainLen = lastTurb = -1f;
        lastMul = Color.white;

        BuildAll();
        surfDirty = true;
    }

    void OnDisable()
    {
        if (Current == this) Current = null;
        DestroyAll();
        RestoreTilemaps();
        ResetBus();
        if (addedBright && bright != null) Destroy(bright);
        bright = null; addedBright = false;
    }

    // 밝기 컴포넌트: 프리팹에 있으면 그것을 쓰고, 없으면 "아무것도 바꾸지 않는" 값으로 임시 추가 (날씨의 밝기 · 젖음 전달용)
    void EnsureBrightness()
    {
        bright = GetComponent<Room2SBrightness>();
        addedBright = false;
        if (bright == null)
        {
            bright = gameObject.AddComponent<Room2SBrightness>();
            bright.overall = 1f; bright.foreground = 1f; bright.midground = 1f;
            addedBright = true;
        }
    }

    void Update()
    {
        if (!Application.isPlaying || inputBroken) return;
        try { if (false /* [2026-12-03] 조절 창 단축키 제거 */) panelOpen = !panelOpen; }   // [2026-11-29] panelKey → panelToggleKey
        catch { inputBroken = true; }   // 새 Input System 만 쓰는 프로젝트면 패널 키만 포기
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        StepState(dt);
        UpdateLightning();
        ApplyBus();
        FindCamera();
        FindCamera3D();       // [2026-11-27]
        UpdateClouds();       // [2026-11-27] 구름 + 빛줄기 위치 (3D 카메라만 있으면 동작)
        UpdateSurfaces();
        ApplyTiles();
        if (cam2D == null) return;
        SyncFx();
        UpdateOverlay();
        if (particlesEnabled && Time.timeScale > 0f)
        {
            EmitAll(dt);
            UpdateFoot(dt);   // [2026-12-01] 캐릭터 발 물튐
        }
        UpdateAudio();
    }

    // ───────────────────────────────────────────── 날씨 상태
    Room2SWeatherProfile ProfileOf(Room2SWeatherType t)
    {
        switch (t)
        {
            case Room2SWeatherType.Clear: return clearProfile;
            case Room2SWeatherType.Drizzle: return drizzleProfile;
            case Room2SWeatherType.Storm: return stormProfile;
            case Room2SWeatherType.DustWind: return dustProfile;
            default: return customProfile;
        }
    }

    /// <summary>날씨를 바꾼다 (instant = true 면 전환 없이 즉시)</summary>
    public void SetWeather(Room2SWeatherType t, bool instant = false)
    {
        if (roomLock != Room2SWeatherLock.None) t = Room2SWeatherLockInfo.TypeOf(roomLock);   // [2026-11-29] 잠근 방은 다른 날씨로 안 바뀜
        weather = t;
        if (t == appliedType && blendT >= 1f) return;
        blendFrom.CopyFrom(shown);
        appliedType = t;
        blendT = (instant || transitionTime <= 0.01f) ? 1f : 0f;
        s_last = t; s_has = true;
    }

    Room2SWeatherType PickWeighted(bool useExclude, Room2SWeatherType exclude)
    {
        float w0 = weightClear, w1 = weightDrizzle, w2 = weightStorm, w3 = weightDust;
        if (useExclude)
        {
            if (exclude == Room2SWeatherType.Clear) w0 = 0f;
            else if (exclude == Room2SWeatherType.Drizzle) w1 = 0f;
            else if (exclude == Room2SWeatherType.Storm) w2 = 0f;
            else if (exclude == Room2SWeatherType.DustWind) w3 = 0f;
        }
        float sum = w0 + w1 + w2 + w3;
        if (sum <= 0.0001f) return weather;
        float r = Random.value * sum;
        if (r < w0) return Room2SWeatherType.Clear;
        r -= w0;
        if (r < w1) return Room2SWeatherType.Drizzle;
        r -= w1;
        if (r < w2) return Room2SWeatherType.Storm;
        return Room2SWeatherType.DustWind;
    }

    // [2026-11-29] 잠근 방: 잠근 날씨에 필요 없는 묶음(비 · 물튐 · 젖음 · 번개 · 먼지 · 돌풍)을 "지금 보이는 값(shown)" 에서 0 으로 만든다 → 프로필에 옛 값이 남아 있어도 효과가 안 나옴 (프리팹 값은 안 바뀜)
    void ApplyLockMask(Room2SWeatherProfile p)
    {
        Room2SWeatherLock lk = roomLock;
        if (lk == Room2SWeatherLock.None || p == null) return;
        if (!Room2SWeatherLockInfo.Allows(lk, Room2SWeatherLockInfo.Group.Rain)) { p.rainAmount = 0f; p.nearRain = 0f; }
        if (!Room2SWeatherLockInfo.Allows(lk, Room2SWeatherLockInfo.Group.Gust)) { p.gust = 0f; }
        if (!Room2SWeatherLockInfo.Allows(lk, Room2SWeatherLockInfo.Group.Splash)) { p.splash = 0f; p.ripple = 0f; p.drip = 0f; p.spray = 0f; }
        if (!Room2SWeatherLockInfo.Allows(lk, Room2SWeatherLockInfo.Group.Wet)) { p.wetness = 0f; p.sheen = 0f; p.tileSoak = 0f; p.puddle = 0f; }   // [2026-12-01] wetGlint 제거, 젖은 얼룩 · 웅덩이 추가
        if (!Room2SWeatherLockInfo.Allows(lk, Room2SWeatherLockInfo.Group.Lightning)) { p.lightningPerMin = 0f; }
        if (!Room2SWeatherLockInfo.Allows(lk, Room2SWeatherLockInfo.Group.Dust)) { p.dustAmount = 0f; p.streak = 0f; }
    }

    void StepState(float dt)
    {
        if (roomLock != Room2SWeatherLock.None)
        {
            Room2SWeatherType lt = Room2SWeatherLockInfo.TypeOf(roomLock);   // [2026-11-29]
            if (weather != lt) weather = lt;
            autoChange = false;
        }
        if (weather != appliedType) SetWeather(weather);
        Room2SWeatherProfile target = ProfileOf(appliedType);
        if (blendT < 1f)
        {
            blendT = transitionTime <= 0.01f ? 1f : Mathf.Min(1f, blendT + dt / transitionTime);
            float s = blendT * blendT * (3f - 2f * blendT);
            Room2SWeatherProfile.Blend(blendFrom, target, s, shown);
        }
        else
        {
            shown.CopyFrom(target);
        }
        ApplyLockMask(shown);   // [2026-11-29]

        if (autoChange)
        {
            autoTimer -= dt;
            if (autoTimer <= 0f)
            {
                autoTimer = Random.Range(Mathf.Min(autoChangeInterval.x, autoChangeInterval.y), Mathf.Max(autoChangeInterval.x, autoChangeInterval.y));
                SetWeather(PickWeighted(true, appliedType));
            }
        }

        // 돌풍: 바람이 일정하지 않고 세었다 약했다 한다
        float n = Mathf.PerlinNoise(Time.time * shown.gustSpeed, 7.3f);
        windNow = shown.windX * (1f - 0.5f * shown.gust + shown.gust * n);
        // [2026-11-29] 빗줄기는 태어날 때의 바람 속도로 날아가므로, 돌풍이 클수록 화면 위아래의 빗줄기 기울기가 제각각이 되어 비 전체가 물결치듯 휘어 보였음
        //   → 빗줄기 기울기에는 돌풍을 약하게(±몇 도) 느리게만 반영해 비가 한 방향으로 곧게 내리게 한다. (먼지 · 물방울 · 소리는 예전 windNow 그대로)
        float nr = Mathf.PerlinNoise(Time.time * shown.gustSpeed * 0.35f, 19.7f);
        windRain = shown.windX * (1f + 0.6f * shown.gust * (nr - 0.5f));
        StepWet(dt);   // [2026-12-01]
    }

    // ───────────────────────────────────────────── [2026-12-01] 바닥이 젖어 드는 정도 · 웅덩이 수위
    float WetTarget() { return Mathf.Clamp01(shown.wetness); }
    float PuddleTarget() { return Mathf.Clamp01(shown.puddle) * Mathf.Clamp01(shown.wetness * 2f); }

    /// <summary>바닥은 비 양에 비례한 빠르기로 젖어 들고(소나기 ≈ 12초, 이슬비 ≈ 30초), 마를 때는 훨씬 천천히 마른다.
    /// 웅덩이는 바닥이 어느 정도 젖은 뒤부터 차오르고 더 천천히 마른다.</summary>
    void StepWet(float dt)
    {
        float rain = Mathf.Clamp01(shown.rainAmount / 700f);
        float up = Mathf.Lerp(0.02f, 0.085f, rain);
        float wt = WetTarget();
        wetNow = Mathf.MoveTowards(wetNow, wt, (wt > wetNow ? up : 0.012f) * dt);
        float pt = PuddleTarget();
        float pUp = up * 0.6f * Mathf.Clamp01(wetNow * 2f - 0.4f);
        puddleNow = Mathf.MoveTowards(puddleNow, pt, (pt > puddleNow ? pUp : 0.006f) * dt);
    }

    /// <summary>젖음 · 웅덩이를 기다리지 않고 지금 날씨 값으로 바로 맞춘다 (패널 버튼 · 연출용)</summary>
    public void SnapWet()
    {
        wetNow = WetTarget();
        puddleNow = PuddleTarget();
    }

    // ───────────────────────────────────────────── 번개
    /// <summary>번개를 한 번 친다 (패널의 버튼이 이걸 부름)</summary>
    public void TriggerLightning() { TriggerLightning(-1); }

    /// <summary>[2026-12-01 2차] 종류를 골라 번개를 친다. kind: 0 갈래 / 1 구름 속 / 2 연속 / 3 가까운 낙뢰, -1 = 무작위</summary>
    public void TriggerLightning(int kind)
    {
        if (!Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Lightning)) return;   // [2026-11-29] 번개를 안 쓰는 잠금 방에서는 번개 없음
        StartFlash(kind, shown.lightningPower > 0.05f ? shown.lightningPower : 0.8f);
    }

    /// <summary>[2026-12-01 2차] 번개 한 번 시작. 종류에 따라 번쩍이는 모양과 천둥이 따라오는 시간이 다르다
    ///  0 갈래 번개   : 빠르게 세 번 번쩍 (예전 번개)
    ///  1 구름 속 번개 : 멀리 구름 안에서 은은하게 밝아져 떨리다가 천천히 사라짐 — 약하고 길다, 천둥은 한참 뒤
    ///  2 연속 번개   : 4~7번 잇달아 깜빡이다 마지막에 가장 크게
    ///  3 가까운 낙뢰  : 짧은 예고 뒤 아주 밝은 한 방 + 긴 잔광, 천둥이 바로 따라옴</summary>
    void StartFlash(int kind, float amp)
    {
        if (kind < 0 || kind > 3)
        {
            if (!lightningMix) kind = 0;
            else
            {
                float r = Random.value;
                kind = r < 0.35f ? 0 : (r < 0.65f ? 1 : (r < 0.87f ? 2 : 3));
            }
        }
        flashKind = kind;
        flashT0 = Time.time;
        flashAmp = amp;
        flashSeed = Random.value;
        if (kind == 2)
        {
            flashCount = Random.Range(4, 8);
            float at = 0f;
            for (int i = 0; i < flashCount; i++)
            {
                flashAt[i] = at;
                flashPow[i] = i == flashCount - 1 ? 1f : Random.Range(0.3f, 0.75f);
                at += Random.Range(0.07f, 0.2f);
            }
        }
        float delay = kind == 1 ? Random.Range(1.8f, 4f) : (kind == 3 ? Random.Range(0.15f, 0.5f) : Random.Range(0.4f, 2.6f));
        thunderAt = Time.time + delay;
    }

    /// <summary>[2026-12-01 2차] 번개가 시작된 뒤 t 초일 때의 번쩍임 세기 (종류별 모양)</summary>
    float FlashEnvelope(float t)
    {
        if (t < 0f || t > 2.4f) return 0f;
        switch (flashKind)
        {
            case 1:
            {
                float rise = Mathf.SmoothStep(0f, 1f, t / 0.18f);
                float fall = Mathf.Exp(-Mathf.Max(0f, t - 0.18f) * 2.6f);
                float tremble = 0.7f + 0.3f * Mathf.PerlinNoise(t * 17f, flashSeed * 50f);
                return 0.5f * rise * fall * tremble;
            }
            case 2:
            {
                float f = 0f;
                for (int i = 0; i < flashCount; i++) f = Mathf.Max(f, Pulse(t, flashAt[i], flashPow[i]));
                return f;
            }
            case 3:
            {
                float pre = Pulse(t, 0f, 0.45f);
                if (t < 0.09f) return pre;
                float main = 1.35f * Mathf.Exp(-(t - 0.09f) * 9f);
                float glow = 0.42f * Mathf.Exp(-(t - 0.09f) * 2.2f);
                return Mathf.Max(pre, Mathf.Max(main, glow));
            }
            default:
                if (t > 1.4f) return 0f;
                return Mathf.Max(Pulse(t, 0f, 1f), Mathf.Max(Pulse(t, 0.13f, 0.6f), Pulse(t, 0.34f, 0.85f)));
        }
    }

    static float Pulse(float t, float t0, float amp)
    {
        return t < t0 ? 0f : amp * Mathf.Exp(-(t - t0) * 11f);
    }

    void UpdateLightning()
    {
        float perMin = shown.lightningPerMin;
        if (perMin > 0.01f)
        {
            float mean = 60f / perMin;
            if (nextFlash < 0f) nextFlash = Time.time + Mathf.Max(1.5f, -Mathf.Log(1f - Random.value * 0.98f) * mean);
            if (Time.time >= nextFlash)
            {
                StartFlash(-1, shown.lightningPower);   // [2026-12-01 2차] 종류를 섞어서
                nextFlash = Time.time + Mathf.Max(1.5f, -Mathf.Log(1f - Random.value * 0.98f) * mean);
            }
        }
        else
        {
            nextFlash = -1f;
        }

        flash = FlashEnvelope(Time.time - flashT0) * flashAmp;   // [2026-12-01 2차] 종류별 번쩍임 모양

        if (thunderAt > 0f && Time.time >= thunderAt)
        {
            thunderAt = -1f;
            if (thunderClips != null && thunderClips.Length > 0 && root != null)
            {
                AudioClip clip = thunderClips[Random.Range(0, thunderClips.Length)];
                if (clip != null)
                {
                    if (srcThunder == null) srcThunder = MakeSource("천둥", null, false);
                    srcThunder.PlayOneShot(clip, volume);
                }
            }
        }
    }

    // ───────────────────────────────────────────── 밝기 · 안개 · 빛줄기로 전달 (Room2SBrightness 가 "날씨 버스" 역할)
    void ApplyBus()
    {
        if (bright == null) return;
        bright.weatherBrightness = Mathf.Max(0.05f, shown.brightness) * (1f + flash * 2.2f);
        bright.weatherWet = wetNow;   // [2026-12-01] 3D 구조물도 타일과 같이 서서히 젖음 (예전: shown.wetness)
        bright.weatherDarken = shown.wetDarken;
        bright.weatherGloss = shown.wetGloss;
        bright.weatherShafts = lightingByWeather ? shown.shafts : 1f;   // [2026-11-27] 끄면 예전처럼 항상 켜짐
        bright.weatherPlaced = lightingByWeather ? Mathf.Max(0f, shown.placedLights) : 1f;   // [2026-11-29] 배치한 조명 세기 (LightShafts 밖의 볼륨 스폿 라이트)
        bright.weatherMist = shown.mist;
        bright.weatherTint = shown.mistTint;
        bright.weatherTintAmount = shown.mistTintAmount;
        bright.weatherWindMul = 1f + Mathf.Abs(windNow) * 0.12f;   // (예전 값 — 안개는 이제 아래 weatherMistFlow 를 씀)
        // [2026-11-27] 안개 흐름은 바람(돌풍) 세기와 분리: 날씨 값 그대로 쓴다 (예전엔 돌풍마다 안개 속도가 흔들려 무늬가 튀었음)
        bright.weatherMistFlow = Mathf.Max(0f, shown.mistFlow);
        bright.weatherFrontHeight = shown.frontMistHeight;
        bright.weatherFrontMul = shown.frontMistMul;
        bright.weatherNearMul = shown.nearMistMul;
        // [2026-11-27] 하늘 · 라이팅 (방향광 · 하늘 · 안개막 · 빛무리 · 공기 안개). 빛줄기 위치는 UpdateClouds 가 넣음
        bool lw = lightingByWeather;
        bright.weatherKey = lw ? shown.keyLight : 1f;
        bright.weatherKeyTint = lw ? shown.keyTint : Color.white;
        bright.weatherSky = lw ? shown.skyBright : 1f;
        bright.weatherVeil = lw ? shown.veilMul : 1f;
        bright.weatherGlow = lw ? shown.glowMul : 1f;
        bright.weatherHaze = lw ? shown.hazeMul : 1f;
        bright.weatherSoften = Mathf.Clamp01(shown.texSoften);   // [2026-11-29] 질감 순화 (맑을 때 모델링 질감이 쨍하게 보이는 것을 누그러뜨림)
    }

    void ResetBus()
    {
        if (bright == null) return;
        bright.weatherBrightness = 1f;
        bright.weatherWet = 0f;
        bright.weatherDarken = 1f;
        bright.weatherGloss = 0.85f;
        bright.weatherShafts = 1f;
        bright.weatherPlaced = 1f;   // [2026-11-29]
        bright.weatherMist = 1f;
        bright.weatherTintAmount = 0f;
        bright.weatherWindMul = 1f;
        bright.weatherMistFlow = 1f; bright.weatherFrontHeight = -1f; bright.weatherFrontMul = 1f; bright.weatherNearMul = 1f; bright.skyShift = Vector2.zero;
        // [2026-11-27] 라이팅 · 빛줄기 원래대로
        bright.weatherKey = 1f; bright.weatherKeyTint = Color.white; bright.weatherSky = 1f; bright.weatherVeil = 1f; bright.weatherGlow = 1f; bright.weatherHaze = 1f;
        bright.weatherSoften = 0f;   // [2026-11-29]
        bright.thinCount = 0;   // [2026-11-29] 가는 빛줄기 끔
        bright.shaftAnchorsOn = false; bright.shaftCount = 0; bright.shaftWidthMul = 1f; bright.shaftLengthMul = 1f; bright.shaftScatterMul = 1f;
        bright.shaftSoftness = -1f; bright.shaftBrightComp = 1f; bright.shaftTintMul = Color.white;
    }

    // ───────────────────────────────────────────── 카메라
    void FindCamera()
    {
        if (cam2D != null && cam2D.isActiveAndEnabled) return;
        if (Time.unscaledTime < nextCamFind) return;
        nextCamFind = Time.unscaledTime + 0.5f;
        cam2D = null;
        foreach (Camera c in Camera.allCameras)
        {
            if (c == null || c.cameraType != CameraType.Game || !c.orthographic) continue;
            if ((c.cullingMask & 1) == 0) continue;
            if (cam2D == null || c.depth > cam2D.depth) cam2D = c;
        }
        if (cam2D != null) viewZ = cam2D.transform.position.z + cam2D.transform.forward.z * 5f;
    }

    // [2026-11-27] 3D 카메라 (근경 레이어를 그리는 원근 카메라) — 구름 막과 빛줄기 위치 계산에 씀
    void FindCamera3D()
    {
        if (cam3D != null && cam3D.isActiveAndEnabled) return;
        if (Time.unscaledTime < nextCam3DFind) return;
        nextCam3DFind = Time.unscaledTime + 0.5f;
        cam3D = null;
        int l3 = LayerMask.NameToLayer("근경");
        if (l3 < 0) return;
        foreach (Camera c in Camera.allCameras)
        {
            if (c == null || c.cameraType != CameraType.Game || c.orthographic) continue;
            if ((c.cullingMask & (1 << l3)) == 0) continue;
            if (cam3D == null || c.depth > cam3D.depth) cam3D = c;
        }
    }

    // ───────────────────────────────────────────── [2026-11-27] 구름 + 구름 틈새 빛줄기
    readonly float[] gapX = new float[8];
    readonly float[] gapScale = new float[8];      // [2026-11-29] 틈마다 크기 배율 (굵은 빛줄기 틈 = 1, 가는 빛줄기 틈 = 작게)
    static float Hash01(float x) { return Mathf.Repeat(Mathf.Sin(x * 127.1f + 311.7f) * 43758.5453f, 1f); }   // [2026-11-29] 번호마다 고정된 0~1 난수
    Vector3 skyAnchor; bool skyAnchorInit; float skyAnchorUntil;     // [2026-11-27] 월드 고정의 기준 카메라 위치

    void BuildClouds()
    {
        skyAnchorInit = false; skyAnchorUntil = Time.unscaledTime + 0.8f;
        if (cloudShader == null) cloudShader = Shader.Find("EventHorizon/Room2S/WeatherCloud");
        if (cloudShader == null)
        {
            if (!cloudWarned) { cloudWarned = true; Debug.LogWarning("[Room2SWeather] 'EventHorizon/Room2S/WeatherCloud' 셰이더를 찾지 못했습니다. Room2SWeatherCloud.shader 가 프로젝트에 있는지, 이 컴포넌트의 '구름 셰이더' 칸이 비었는지 확인하세요. (구름 없이 동작합니다)"); }
            return;
        }
        int l3d = LayerMask.NameToLayer("Room3D");
        if (l3d < 0) l3d = LayerMask.NameToLayer("중경");
        if (l3d < 0) l3d = 0;
        cloudGo = new GameObject("구름");
        cloudGo.layer = l3d;
        cloudGo.hideFlags = HideFlags.DontSave;
        cloudGo.transform.SetParent(root.transform, false);
        cloudGo.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
        cloudMr = cloudGo.AddComponent<MeshRenderer>();
        cloudMat = new Material(cloudShader) { name = "Weather_Cloud", hideFlags = HideFlags.DontSave };
        cloudMr.sharedMaterial = cloudMat;
        cloudMr.shadowCastingMode = ShadowCastingMode.Off;
        cloudMr.receiveShadows = false;
        cloudMr.lightProbeUsage = LightProbeUsage.Off;
        cloudMr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        cloudMr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        cloudMr.enabled = false;
    }

    static Color Dim(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1f); }

    /// <summary>화면 위쪽 구름 띠를 갱신하고, 빛줄기를 구름 틈 자리로 옮기도록 Room2SBrightness(날씨 버스)에 위치를 넣는다</summary>
    void UpdateClouds()
    {
        Room2SWeatherProfile p = shown;
        bool haveCam = cam3D != null && cam3D.isActiveAndEnabled;
        float amount = Mathf.Clamp01(p.cloudAmount);
        bool cloudOn = cloudsEnabled && haveCam && cloudMr != null && amount * p.cloudOpacity > 0.01f;
        if (cloudMr != null && cloudMr.enabled != cloudOn) cloudMr.enabled = cloudOn;

        bool anchors = lightingByWeather && haveCam && atmo != null && atmo.ShaftCapacity > 0 && bright != null;
        if (!anchors)
        {
            if (bright != null) { bright.shaftAnchorsOn = false; bright.thinCount = 0; }
            if (!cloudOn) return;
        }
        if (!haveCam) { if (bright != null) bright.skyShift = Vector2.zero; return; }

        Transform ct = cam3D.transform;
        float tanHalf = Mathf.Tan(cam3D.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float depthS = anchors ? atmo.ShaftPlaneDepth(cam3D) : Mathf.Clamp(cloudDepth, 20f, 400f);   // 구름 · 빛줄기 · 하늘이 "같은 거리"에 있다고 보고 시차를 계산

        // [2026-11-27] 월드 고정: 방에 들어온 직후(0.8초)의 카메라 위치를 기준으로, 카메라가 움직인 만큼 구름 · 틈 · 빛줄기 · 빛무리를 반대쪽으로 민다.
        //   (먼 하늘처럼 캐릭터가 한 화면 걸어가도 조금만 밀림 → 캐릭터를 따라다니지 않음)
        if (!skyAnchorInit || Time.unscaledTime < skyAnchorUntil) { skyAnchor = ct.position; skyAnchorInit = true; }
        Vector2 shift = Vector2.zero;
        float lockK = Mathf.Clamp01(cloudWorldLock);
        if (lockK > 0.001f)
        {
            Vector3 off = ct.position - skyAnchor;
            float hhP = Mathf.Max(1f, depthS * tanHalf), hwP = hhP * cam3D.aspect;
            shift.x = Mathf.Clamp(Vector3.Dot(off, ct.right) / (2f * hwP) * lockK, -0.9f, 0.9f);
            shift.y = Mathf.Clamp(Vector3.Dot(off, ct.up) / (2f * hhP) * lockK, -0.9f, 0.9f);
        }
        if (bright != null) bright.skyShift = shift;

        // 구름 띠 · 틈 자리 (모두 "월드에 고정된" 화면 기준 0~1 — 화면에 보이는 위치는 여기서 shift 만큼 뺀 곳)
        float bandY = Mathf.Lerp(0.42f, 1.02f, Mathf.Clamp01(p.cloudHeight));
        float thick = Mathf.Max(0.05f, p.cloudThick);
        float gapY = Mathf.Clamp(bandY + thick * 0.45f, 0.5f, 0.96f);
        int cap = atmo != null ? atmo.ShaftCapacity : 0;
        int n = Mathf.Clamp(Mathf.RoundToInt(p.shaftCount), 0, Mathf.Min(8, cap));
        for (int i = 0; i < 8; i++)
            gapX[i] = i < n ? p.shaftCenter + (i - (n - 1) * 0.5f) * p.shaftSpacing + p.shaftSway * 0.04f * Mathf.Sin(Time.time * 0.13f + i * 1.9f) : -9f;

        // [2026-11-29] 가는 빛줄기: 굵은 빛줄기 틈 다음 칸(최대 8칸 중 남는 칸)에 작은 틈을 만든다. 위치 · 굵기 · 밝기 · 기울기는 번호마다 고정된 난수로 흩뜨림
        for (int i = 0; i < 8; i++) gapScale[i] = 1f;
        int tn = 0;
        if (anchors) tn = Mathf.Clamp(Mathf.RoundToInt(p.thinShaftCount), 0, Mathf.Min(atmo.ThinShaftCapacity, bright.thinPos.Length, 8 - n));
        float thinSpread = Mathf.Clamp(p.thinShaftSpread, 0.1f, 1f);
        for (int j = 0; j < tn; j++)
        {
            float u = tn > 1 ? (j + 0.5f) / tn - 0.5f : 0f;
            float x = p.shaftCenter + u * thinSpread + (Hash01(j * 3.7f + 0.3f) - 0.5f) * thinSpread / tn * 0.7f
                    + p.shaftSway * 0.05f * Mathf.Sin(Time.time * 0.11f + j * 2.3f + 1f);
            for (int i = 0; i < n; i++)                                   // 굵은 빛줄기와 겹치면 옆으로 비킴
                if (Mathf.Abs(x - gapX[i]) < 0.045f) x += (x >= gapX[i] ? 1f : -1f) * 0.06f;
            gapX[n + j] = x;
            gapScale[n + j] = Mathf.Clamp(p.thinShaftWidth * (0.75f + 0.5f * Hash01(j * 5.1f + 1.7f)), 0.05f, 1f);
        }

        float gapR = 0.1f, gapRY = 0.15f, gapDirX = 0.6f, gapDirY = 0.8f;
        if (anchors)
        {
            // 빛줄기 라이트를 "틈에서 빛 시작 거리만큼 위쪽(빛 방향 반대)" 에 놓아, 빛줄기가 틈을 정확히 지나가게 한다 (구름 틈 = 빛줄기 굵기)
            float ang = p.shaftAngle * Mathf.Deg2Rad;
            Vector3 dir = ct.TransformDirection(new Vector3(-Mathf.Sin(ang), -Mathf.Cos(ang), 0f));
            float origin = Mathf.Max(10f, p.shaftOrigin);
            bright.shaftAnchorsOn = true;
            bright.shaftCount = n;
            bright.shaftDir = dir;
            for (int i = 0; i < n && i < bright.shaftPos.Length; i++)
                bright.shaftPos[i] = cam3D.ViewportToWorldPoint(new Vector3(gapX[i] - shift.x, gapY - shift.y, depthS)) - dir * origin;   // 월드 고정: 카메라가 움직인 만큼 화면 위치를 반대로 옮김
            // [2026-11-29] 가는 빛줄기 라이트 (Room2SAtmosphere 가 복제해 둔 라이트에 적용)
            bright.thinCount = tn;
            float baseAng = atmo.ShaftBaseAngle * atmo.shaftWidth * p.shaftWidth;
            for (int j = 0; j < tn; j++)
            {
                float angJ = (p.shaftAngle + (Hash01(j * 2.9f + 4.1f) - 0.5f) * 2f * p.thinShaftTilt) * Mathf.Deg2Rad;
                Vector3 dirJ = ct.TransformDirection(new Vector3(-Mathf.Sin(angJ), -Mathf.Cos(angJ), 0f));
                bright.thinDir[j] = dirJ;
                bright.thinPos[j] = cam3D.ViewportToWorldPoint(new Vector3(gapX[n + j] - shift.x, gapY - shift.y, depthS)) - dirJ * origin;
                bright.thinAngle[j] = Mathf.Clamp(baseAng * gapScale[n + j], 1f, 150f);
                // 가는 빛줄기는 빛이 통과하는 길이(굵기)에 비례해 어두워지므로 굵기 배율의 역수로 보정 → '가는 빛줄기 밝기' = 굵은 빛줄기 한가운데 밝기 대비 비율처럼 동작
                //   (URP 스폿 각도 감쇠 보정은 Room2SAtmosphere.ApplyThinShafts 에서)
                float widthComp = 1f / Mathf.Clamp(gapScale[n + j], 0.15f, 1f);
                bright.thinPower[j] = Mathf.Max(0f, p.thinShaftBright) * widthComp * (0.65f + 0.7f * Hash01(j * 4.3f + 2.2f)) * (0.85f + 0.15f * Mathf.Sin(Time.time * 0.45f + j * 2.1f));
            }
            bright.shaftWidthMul = p.shaftWidth;
            bright.shaftLengthMul = p.shaftLength;
            bright.shaftScatterMul = p.shaftScatter;
            bright.shaftSoftness = p.shaftSoft;
            bright.shaftTintMul = p.shaftTint;
            float comp = (origin + 45f) / 120f;
            bright.shaftBrightComp = comp * comp;      // 빛이 가까이서 오면 어둡게, 멀리서 오면 밝게 보정 (화면 가운데 밝기를 비슷하게)

            float aEff = Mathf.Clamp(atmo.ShaftBaseAngle * atmo.shaftWidth * p.shaftWidth, 1f, 150f);
            float beamW = 2f * origin * Mathf.Tan(aEff * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.3f, Mathf.Cos(ang));
            float hhS = depthS * tanHalf;
            gapR = Mathf.Clamp(0.5f * beamW / (2f * hhS) * 1.1f * p.gapWidth, 0.02f, 0.6f);
            gapRY = Mathf.Max(gapR * 1.5f, thick * 0.5f);
            gapDirX = Mathf.Sin(ang); gapDirY = Mathf.Cos(ang);    // 화면에서 빛이 오는 쪽(= 빛 진행 방향의 반대, 위 · 오른쪽)
        }

        if (!cloudOn || cloudGo == null || cloudMat == null) return;
        float depthC = Mathf.Clamp(cloudDepth, 20f, 400f);
        float hh = depthC * tanHalf, hw = hh * cam3D.aspect;
        cloudGo.transform.SetPositionAndRotation(ct.position + ct.forward * depthC, ct.rotation);
        cloudGo.transform.localScale = new Vector3(hw * 2.04f, hh * 2.04f, 1f);

        float k = bright != null ? bright.Overall : 1f;     // 방 밝기 · 번개 번쩍임을 따라감
        Material m = cloudMat;
        Color lit = p.cloudColor;
        m.SetColor(cColorLit, Dim(lit, k));
        m.SetColor(cColorShade, Dim(new Color(lit.r * 0.95f, lit.g * 0.98f, lit.b * 1.05f, 1f), k * Mathf.Clamp(p.cloudShade, 0.1f, 1f)));
        m.SetColor(cRimColor, Dim(Color.Lerp(p.shaftTint, new Color(1f, 0.8f, 0.5f, 1f), 0.5f), k));
        m.SetFloat(cAmount, amount);
        m.SetFloat(cBandY, bandY);
        m.SetFloat(cThick, thick);
        m.SetFloat(cOpacity, Mathf.Clamp01(p.cloudOpacity));
        m.SetFloat(cScale, p.cloudScale);
        m.SetFloat(cSpeed, p.cloudSpeed);
        m.SetFloat(cSoft, p.cloudSoft);
        m.SetFloat(cAspect, cam3D.aspect);
        m.SetFloat(cUVScale, 1.02f);
        m.SetVector(cGapsA, new Vector4(gapX[0], gapX[1], gapX[2], gapX[3]));
        m.SetVector(cGapsB, new Vector4(gapX[4], gapX[5], gapX[6], gapX[7]));
        m.SetVector(cGapScaleA, new Vector4(gapScale[0], gapScale[1], gapScale[2], gapScale[3]));   // [2026-11-29]
        m.SetVector(cGapScaleB, new Vector4(gapScale[4], gapScale[5], gapScale[6], gapScale[7]));
        m.SetFloat(cGapY, gapY);
        m.SetFloat(cGapR, gapR);
        m.SetFloat(cGapRY, gapRY);
        m.SetVector(cGapDir, new Vector4(gapDirX, gapDirY, 0f, 0f));
        m.SetFloat(cGapOpen, anchors ? Mathf.Clamp01(p.shafts) : 0f);
        m.SetFloat(cRim, p.cloudRim);
        m.SetVector(cScroll, new Vector4(shift.x, shift.y, 0f, 0f));   // [2026-11-27] 월드 고정
        m.SetFloat(cDetail, Mathf.Clamp01(p.cloudDetail));
        m.SetFloat(cContrast, Mathf.Clamp01(p.cloudContrast));
        // [2026-11-30] 구름 3차: 모양 · 가장자리 · 먼 층 · 햇빛. 해 방향은 빛줄기 기울기와 같게 맞춰 구름 명암과 빛줄기가 어긋나지 않게 함
        float sunAng = p.shaftAngle * Mathf.Deg2Rad;
        m.SetVector(cLightDir, new Vector4(Mathf.Sin(sunAng), Mathf.Cos(sunAng), 0f, 0f));
        m.SetColor(cSunColor, p.shaftTint);
        m.SetFloat(cForm, Mathf.Clamp01(p.cloudForm));
        m.SetFloat(cWisp, Mathf.Clamp01(p.cloudWisp));
        m.SetFloat(cFar, Mathf.Clamp01(p.cloudFar));
        m.SetFloat(cSilver, Mathf.Clamp(p.cloudSilver, 0f, 2f));
        m.SetFloat(cSunTint, Mathf.Clamp01(p.cloudSunTint));
        m.SetFloat(cMorph, Mathf.Clamp(p.cloudMorph, 0f, 2f));
    }

    // ───────────────────────────────────────────── 만들기 / 없애기
    static Mesh QuadMesh()
    {
        if (s_quad != null) return s_quad;
        s_quad = new Mesh { name = "Room2S_WeatherQuad", hideFlags = HideFlags.HideAndDontSave };
        s_quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        s_quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        s_quad.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
        s_quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        s_quad.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.1f));
        return s_quad;
    }

    Material NewMat(string n, float mode, float power, bool additive)
    {
        Material m = new Material(particleShader);
        m.name = n;
        m.hideFlags = HideFlags.DontSave;
        m.SetFloat(ModeId, mode);
        m.SetFloat(PowerId, power);
        m.SetFloat(SquashId, 3.2f);
        m.SetFloat(SrcId, (float)BlendMode.SrcAlpha);
        m.SetFloat(DstId, additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetColor(ColorId, Color.white);
        return m;
    }

    static void SetFade(ParticleSystem ps, float fadeIn, float fadeOutStart)
    {
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    static void SetGravity(ParticleSystem ps, float g)
    {
        ParticleSystem.ForceOverLifetimeModule f = ps.forceOverLifetime;
        f.enabled = true;
        f.space = ParticleSystemSimulationSpace.World;
        f.x = 0f;
        f.y = -g;
        f.z = 0f;
    }

    /// <summary>[2026-11-29] 입자가 살아 있는 동안 크기가 from → to 배로 커지게 (물보라 · 물안개)</summary>
    static void SetGrow(ParticleSystem ps, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, to)));
    }

    Fx MakeFx(string name, int order, int maxParticles, Material mat, ParticleSystemRenderMode mode)
    {
        GameObject go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(root.transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = maxParticles;
        main.startLifetime = 1f;
        main.startSpeed = 0f;
        main.startSize = 0.05f;
        main.startColor = Color.white;
        main.gravityModifier = 0f;
        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = false;
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.enabled = false;
        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.renderMode = mode;
        pr.sortingLayerName = "Default";
        pr.sortingOrder = order;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.lightProbeUsage = LightProbeUsage.Off;
        pr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        pr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        pr.maxParticleSize = 1f;
        if (mode == ParticleSystemRenderMode.Stretch)
        {
            pr.lengthScale = 1f;
            pr.velocityScale = 0.03f;
            pr.cameraVelocityScale = 0f;
        }
        ps.Play();
        Fx fx = new Fx { go = go, ps = ps, pr = pr, mat = mat };
        allFx.Add(fx);
        return fx;
    }

    OverlayQuad MakeQuad(string name, int order)
    {
        GameObject go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Material m = NewMat(name, 2f, 1f, false);
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        mr.sortingLayerName = "Default";
        mr.sortingOrder = order;
        mr.enabled = false;
        return new OverlayQuad { go = go, mr = mr, mat = m };
    }

    void BuildAll()
    {
        DestroyAll();
        if (particleShader == null) particleShader = Shader.Find("EventHorizon/Room2S/WeatherParticle");
        if (particleShader == null)
        {
            Debug.LogWarning("[Room2SWeather] 'EventHorizon/Room2S/WeatherParticle' 셰이더를 찾지 못했습니다. Room2SWeatherParticle.shader 가 프로젝트에 있는지, 이 컴포넌트의 'Particle Shader' 칸이 비었는지 확인하세요.");
            return;
        }

        root = new GameObject("[날씨 - 자동 생성, 저장 안 됨]");
        root.hideFlags = HideFlags.DontSave;
        root.transform.SetParent(transform, false);

        ParticleSystemRenderMode stretch = ParticleSystemRenderMode.Stretch;
        ParticleSystemRenderMode board = ParticleSystemRenderMode.Billboard;

        // [2026-11-29] 빗줄기: 부드러운 점이 아니라 "머리는 굵고 꼬리는 가늘게 사라지는 물줄기" 모양 (셰이더 Mode 3) — 먼 비는 가늘고 또렷, 아주 가까운 비는 초점이 나간 듯 굵고 흐리게
        rainBack = MakeFx("비_먼곳", backOrder, 5000, NewMat("Rain_Back", 3f, 1.5f, false), stretch);
        rainMain = MakeFx("비_앞", frontOrder, 6000, NewMat("Rain_Main", 3f, 1.2f, false), stretch);
        rainNear = MakeFx("비_아주가까운", frontOrder + 1, 1500, NewMat("Rain_Near", 3f, 0.6f, false), stretch);
        rainBack.mat.SetFloat(FlipId, RainFlip); rainMain.mat.SetFloat(FlipId, RainFlip); rainNear.mat.SetFloat(FlipId, RainFlip);
        SetFade(rainBack.ps, 0.1f, 0.9f);
        SetFade(rainMain.ps, 0.1f, 0.9f);
        SetFade(rainNear.ps, 0.1f, 0.9f);

        // [2026-11-29] 튀는 물방울: 점이 아니라 움직이는 방향으로 짧게 늘어난 물줄기 (튀어 오를 때 · 떨어질 때 모양이 실제 물방울처럼 길쭉해짐)
        // [2026-11-29 2차] 실제 화면에서 뾰족한 흰 조각처럼 보여서, 물줄기 모양 대신 작고 둥근 물방울(부드러운 점)이 움직이는 방향으로 살짝만 늘어나는 모양으로 바꿈
        splash = MakeFx("튀는물방울", groundFxOrder, 3000, NewMat("Splash", 0f, 1.15f, false), stretch);
        splash.pr.velocityScale = 0.03f;
        splash.pr.lengthScale = 1.15f;
        SetGravity(splash.ps, DropG);
        SetFade(splash.ps, 0.05f, 0.5f);

        // [2026-11-29] 물보라 · 물안개: 빗방울이 바닥에 부딪혀 피어오르는 뽀얀 물보라 + 바닥에 낮게 깔리는 물안개 (부드러운 점이 커지면서 사라짐)
        spray = MakeFx("물보라", groundFxOrder, 700, NewMat("Spray", 0f, 1.3f, false), board);
        SetFade(spray.ps, 0.22f, 0.45f);
        SetGrow(spray.ps, 0.55f, 1.6f);

        // [2026-12-01] '젖은 바닥 반짝임' 입자는 없앰

        // [2026-11-29] 물결: 고리가 퍼지는 모양 · 사라지는 것을 셰이더가 입자 나이로 직접 그림 (크기 변화 · 색 페이드 곡선 없음).
        //   셰이더가 나이(AgePercent)와 입자별 난수(StableRandomX)를 읽도록 Custom Vertex Streams 를 지정
        ripple = MakeFx("물결", groundFxOrder, 1200, NewMat("Ripple", 1f, 1.4f, false), board);
        ripple.mat.SetFloat(SquashId, 4.5f);
        ripple.pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX
        });

        drip = MakeFx("뚝뚝", groundFxOrder, 800, NewMat("Drip", 3f, 1.0f, false), stretch);
        drip.mat.SetFloat(FlipId, RainFlip);
        SetGravity(drip.ps, DropG);
        SetFade(drip.ps, 0.03f, 0.85f);

        dustBack = MakeFx("먼지_먼곳", backOrder, 2500, NewMat("Dust_Back", 0f, 1.8f, false), board);
        dustFront = MakeFx("먼지_앞", frontOrder - 1, 3000, NewMat("Dust_Front", 0f, 1.8f, false), board);
        SetupDust(dustBack.ps);
        SetupDust(dustFront.ps);

        streak = MakeFx("바람줄기", frontOrder - 2, 1200, NewMat("Streak", 0f, 1.0f, false), stretch);
        streak.pr.velocityScale = 0.05f;
        SetFade(streak.ps, 0.2f, 0.7f);

        tintQuad = MakeQuad("화면색덮기", tintOrder);
        darkQuad = MakeQuad("어두워짐막", tintOrder - 1);

        sheenGo = new GameObject("젖은윗면반사");
        sheenGo.hideFlags = HideFlags.DontSave;
        sheenGo.transform.SetParent(root.transform, false);
        sheenGo.transform.position = Vector3.zero;       // 메시 좌표가 월드 좌표이므로 월드 원점에 둔다
        sheenGo.transform.rotation = Quaternion.identity;
        sheenGo.transform.localScale = Vector3.one;
        sheenMf = sheenGo.AddComponent<MeshFilter>();
        sheenMr = sheenGo.AddComponent<MeshRenderer>();
        sheenMat = NewMat("Sheen", 2f, 1f, true);   // [2026-12-01] 일렁임 · 반짝임(Mode 4) 없이 예전의 잔잔한 물빛 띠(Mode 2)로 되돌림
        sheenMat.renderQueue = 3002;                 // 같은 Sorting Order 안에서: 젖은 얼룩(3000) → 웅덩이(3001) → 윗면 반사(3002) 순서로 그려지게
        sheenMr.sharedMaterial = sheenMat;
        sheenMr.shadowCastingMode = ShadowCastingMode.Off;
        sheenMr.receiveShadows = false;
        sheenMr.lightProbeUsage = LightProbeUsage.Off;
        sheenMr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        sheenMr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        sheenMr.sortingLayerName = "Default";
        sheenMr.sortingOrder = sheenOrder;
        sheenMr.enabled = false;

        // [2026-12-01] 젖은 얼룩 (Mode 6) · 물웅덩이 (Mode 7)
        soakMr = MakeSurfaceMesh("젖은얼룩", 6f, 3000, out soakMf, out soakMat);
        puddleMr = MakeSurfaceMesh("물웅덩이", 7f, 3001, out puddleMf, out puddleMat);

        BuildClouds();   // [2026-11-27]
        BuildAudio();
    }

    /// <summary>[2026-12-01] 타일 윗면에 붙는 월드 좌표 메시용 오브젝트 (젖은 얼룩 · 물웅덩이). 메시는 RebuildSheen 이 넣어 줌</summary>
    MeshRenderer MakeSurfaceMesh(string name, float mode, int queue, out MeshFilter mf, out Material mat)
    {
        GameObject go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(root.transform, false);
        go.transform.position = Vector3.zero;       // 메시 좌표가 월드 좌표이므로 월드 원점에 둔다
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mat = NewMat(name, mode, 1f, false);
        mat.renderQueue = queue;
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        mr.sortingLayerName = "Default";
        mr.sortingOrder = sheenOrder;
        mr.enabled = false;
        return mr;
    }

    static void SetupDust(ParticleSystem ps)
    {
        SetFade(ps, 0.2f, 0.7f);
        ParticleSystem.NoiseModule nz = ps.noise;
        nz.enabled = true;
        nz.strength = 0.5f;
        nz.frequency = 0.35f;
        nz.scrollSpeed = 0.4f;
        nz.damping = true;
        nz.octaveCount = 1;
        nz.quality = ParticleSystemNoiseQuality.Low;
    }

    void DestroyAll()
    {
        foreach (Fx f in allFx) if (f.mat != null) Destroy(f.mat);
        allFx.Clear();
        rainBack = rainMain = rainNear = splash = ripple = drip = dustBack = dustFront = streak = spray = null;
        if (tintQuad != null && tintQuad.mat != null) Destroy(tintQuad.mat);
        if (darkQuad != null && darkQuad.mat != null) Destroy(darkQuad.mat);
        tintQuad = darkQuad = null;
        if (sheenMat != null) Destroy(sheenMat);
        if (sheenMesh != null) Destroy(sheenMesh);
        sheenMat = null; sheenMesh = null; sheenMf = null; sheenMr = null; sheenGo = null;
        // [2026-12-01] 젖은 얼룩 · 물웅덩이
        if (soakMat != null) Destroy(soakMat);
        if (soakMesh != null) Destroy(soakMesh);
        soakMat = null; soakMesh = null; soakMf = null; soakMr = null;
        if (puddleMat != null) Destroy(puddleMat);
        if (puddleMesh != null) Destroy(puddleMesh);
        puddleMat = null; puddleMesh = null; puddleMf = null; puddleMr = null;
        if (cloudMat != null) Destroy(cloudMat);    // [2026-11-27]
        cloudMat = null; cloudMr = null; cloudGo = null;
        srcRain = srcWind = srcThunder = null;
        if (root != null) Destroy(root);
        root = null;
    }

    // ───────────────────────────────────────────── 소리
    AudioSource MakeSource(string n, AudioClip clip, bool loop)
    {
        GameObject go = new GameObject("소리_" + n);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(root.transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.outputAudioMixerGroup = mixerGroup;
        if (loop && clip != null) s.Play();
        return s;
    }

    void BuildAudio()
    {
        if (rainLoop != null) srcRain = MakeSource("비", rainLoop, true);
        if (windLoop != null) srcWind = MakeSource("바람", windLoop, true);
    }

    void UpdateAudio()
    {
        if (srcRain != null) srcRain.volume = Mathf.Clamp01(shown.rainAmount / 500f) * volume;
        if (srcWind != null) srcWind.volume = Mathf.Clamp01(Mathf.Abs(windNow) * 0.07f + shown.dustAmount / 1500f) * volume;
    }

    // ───────────────────────────────────────────── 타일맵 (윗면 인식 · 젖은 색)
    void UpdateSurfaces()
    {
        if (root == null) return;
        if (!detectTiles)
        {
            if (surf != null)
            {
                surf = null;
                if (sheenMf != null) sheenMf.sharedMesh = null;
                if (soakMf != null) soakMf.sharedMesh = null;       // [2026-12-01]
                if (puddleMf != null) puddleMf.sharedMesh = null;
            }
            return;
        }
        if (surf == null) surfDirty = true;
        if ((transform.position - scanPos).sqrMagnitude > 0.0001f) surfDirty = true;
        if (surfDirty) RescanTiles();
        else if (!Mathf.Approximately(builtOffset, surfaceOffsetY) || !Mathf.Approximately(builtSheenH, sheenHeight)
                 || !Mathf.Approximately(builtSoakDepth, soakDepth) || !Mathf.Approximately(builtPuddleSize, puddleSize)
                 || !Mathf.Approximately(builtRippleDrop, rippleDrop) || builtPuddleSeed != puddleSeed) RebuildSheen();   // [2026-12-01] 젖은 얼룩 · 웅덩이 값이 바뀌어도 다시 만듦
    }

    void RescanTiles()
    {
        surfDirty = false;
        scanPos = transform.position;
        surf = Room2SWeatherSurfaces.Scan(transform, shelterRows);
        RestoreTilemaps();
        foreach (Tilemap tm in GetComponentsInChildren<Tilemap>(true))
        {
            if (tm == null) continue;
            tmList.Add(tm);
            tmBase.Add(tm.color);
        }
        lastMul = Color.white;
        RebuildSheen();
    }

    void RebuildSheen()
    {
        builtOffset = surfaceOffsetY;
        builtSheenH = sheenHeight;
        if (sheenMesh != null) { Destroy(sheenMesh); sheenMesh = null; }
        if (sheenMf == null) return;
        if (surf != null && surf.tops.Count > 0)
            sheenMesh = Room2SWeatherSurfaces.BuildSheenMesh(surf.tops, surf.z, surfaceOffsetY, sheenHeight, 0.04f);
        sheenMf.sharedMesh = sheenMesh;

        // [2026-12-01] 젖은 얼룩 띠 · 물웅덩이도 같은 윗면 목록으로 다시 만든다
        builtSoakDepth = soakDepth; builtPuddleSize = puddleSize; builtRippleDrop = rippleDrop; builtPuddleSeed = puddleSeed;
        if (soakMesh != null) { Destroy(soakMesh); soakMesh = null; }
        if (puddleMesh != null) { Destroy(puddleMesh); puddleMesh = null; }
        if (surf != null && surf.tops.Count > 0)
        {
            soakMesh = Room2SWeatherSurfaces.BuildSoakMesh(surf.tops, surf.z, surfaceOffsetY, Mathf.Max(0.05f, soakDepth));
            Room2SWeatherSurfaces.BuildPuddles(surf, puddleSeed, puddleSize);
            puddleMesh = Room2SWeatherSurfaces.BuildPuddleMesh(surf.puddles, surf.z, surfaceOffsetY, rippleDrop);
        }
        if (soakMf != null) soakMf.sharedMesh = soakMesh;
        if (puddleMf != null) puddleMf.sharedMesh = puddleMesh;
    }

    void RestoreTilemaps()
    {
        for (int i = 0; i < tmList.Count; i++)
            if (tmList[i] != null) tmList[i].color = tmBase[i];
        tmList.Clear();
        tmBase.Clear();
    }

    void ApplyTiles()
    {
        float wet = Mathf.Clamp01(wetNow);   // [2026-12-01] 날씨 값 그대로가 아니라, 비를 맞으며 서서히 오른 젖음 (예전: shown.wetness)
        Color mul = Color.Lerp(Color.white, shown.tileWetTint, wet);
        if (bright != null)
        {
            float tk = Mathf.Clamp01(bright.tileColor);   // [2026-12-01] 밝기 패널의 '타일맵 색 밝기'
            mul = new Color(mul.r * tk, mul.g * tk, mul.b * tk, 1f);
        }
        float diff = Mathf.Abs(mul.r - lastMul.r) + Mathf.Abs(mul.g - lastMul.g) + Mathf.Abs(mul.b - lastMul.b);
        if (diff > 0.004f)
        {
            lastMul = mul;
            for (int i = 0; i < tmList.Count; i++)
            {
                Tilemap tm = tmList[i];
                if (tm == null) continue;
                Color b = tmBase[i];
                tm.color = new Color(b.r * mul.r, b.g * mul.g, b.b * mul.b, b.a);
            }
        }

        if (sheenMr != null)
        {
            float k = shown.sheen * Mathf.SmoothStep(0f, 1f, wet) * (1f + flash * 1.5f);
            bool on = sheenMesh != null && k > 0.004f;
            if (sheenMr.enabled != on) sheenMr.enabled = on;
            if (on)
            {
                sheenMr.sortingOrder = sheenOrder;
                sheenMat.SetColor(ColorId, new Color(0.72f, 0.86f, 1f, Mathf.Clamp01(k * 0.6f)));
            }
        }

        // [2026-12-01] 젖은 얼룩: 비를 맞는 윗면이 점점이 젖다가 번져 이어짐 (셰이더가 wet 값으로 얼룩을 키움)
        if (soakMr != null)
        {
            float sk = Mathf.Clamp01(shown.tileSoak);
            bool on = soakMesh != null && sk * wet > 0.004f;
            if (soakMr.enabled != on) soakMr.enabled = on;
            if (on)
            {
                soakMr.sortingOrder = sheenOrder;
                Color tw = shown.tileWetTint;
                soakMat.SetColor(ColorId, new Color(tw.r * 0.10f, tw.g * 0.12f, tw.b * 0.16f, sk * 0.62f));   // 젖은 돌 · 금속처럼 푸르스름하게 어두워짐
                soakMat.SetFloat(WetId, wet);
            }
        }

        // [2026-12-01] 물웅덩이: 수위에 따라 가운데부터 차오름. 하늘빛 반사는 방 밝기를 따르고 번개가 치면 번쩍임
        if (puddleMr != null)
        {
            bool on = puddleMesh != null && puddleNow > 0.004f;
            if (puddleMr.enabled != on) puddleMr.enabled = on;
            if (on)
            {
                puddleMr.sortingOrder = sheenOrder;
                Color mt = shown.mistTint;
                puddleMat.SetColor(ColorId, new Color(0.05f + mt.r * 0.08f, 0.07f + mt.g * 0.09f, 0.10f + mt.b * 0.10f, 0.66f));
                puddleMat.SetFloat(WetId, Mathf.Clamp(shown.brightness * 0.95f + flash * 1.6f, 0f, 2f));
                puddleMat.SetFloat(FillId, Mathf.Clamp01(puddleNow));
            }
        }
    }

    // ───────────────────────────────────────────── 화면 덮개 (색 · 번개 · 어두워짐)
    static void PlaceQuad(OverlayQuad q, Vector3 pos, Quaternion rot, float hw, float hh, Color c)
    {
        bool on = c.a > 0.003f;
        if (q.mr.enabled != on) q.mr.enabled = on;
        if (!on) return;
        q.go.transform.SetPositionAndRotation(pos, rot);
        q.go.transform.localScale = new Vector3(hw * 2.2f, hh * 2.2f, 1f);
        q.mat.SetColor(ColorId, c);
    }

    void UpdateOverlay()
    {
        if (tintQuad == null || darkQuad == null) return;
        Transform ct = cam2D.transform;
        float hh = cam2D.orthographicSize, hw = hh * cam2D.aspect;
        Vector3 pos = ct.position + ct.forward * 5f;
        Color t = shown.screenTint;
        float fl = Mathf.Clamp01(flash);
        Color c = new Color(Mathf.Lerp(t.r, 0.9f, fl), Mathf.Lerp(t.g, 0.95f, fl), Mathf.Lerp(t.b, 1f, fl), Mathf.Lerp(t.a, 0.45f, fl));
        tintQuad.mr.sortingOrder = tintOrder;
        darkQuad.mr.sortingOrder = tintOrder - 1;
        PlaceQuad(tintQuad, pos, ct.rotation, hw, hh, c);

        // 이 방에 환경광을 어둡게 하는 장치(RoomLighting / Room2SAtmosphere)가 없으면, 밝기 변화를 검은 막으로 대신 표현
        float dark = needDarkFallback ? Mathf.Clamp01(1f - shown.brightness) * 0.6f * (1f - fl) : 0f;
        PlaceQuad(darkQuad, pos, ct.rotation, hw, hh, new Color(0f, 0f, 0.02f, dark));
    }

    // ───────────────────────────────────────────── 입자 설정 동기화 (슬라이더 값이 바뀌면 바로 반영)
    void SyncFx()
    {
        if (rainMain == null) return;
        rainBack.pr.sortingOrder = backOrder;
        rainMain.pr.sortingOrder = frontOrder;
        rainNear.pr.sortingOrder = frontOrder + 1;
        splash.pr.sortingOrder = groundFxOrder;
        ripple.pr.sortingOrder = groundFxOrder;
        drip.pr.sortingOrder = groundFxOrder;
        dustBack.pr.sortingOrder = backOrder;
        dustFront.pr.sortingOrder = frontOrder - 1;
        streak.pr.sortingOrder = frontOrder - 2;
        if (spray != null) spray.pr.sortingOrder = groundFxOrder;

        // [2026-11-29] 번개가 칠 때 비 · 물방울이 번쩍이는 빛을 받아 하얗게 밝아짐 (알파 배율은 합이 1 을 넘지 않게 제한)
        float fl = Mathf.Clamp01(flash);
        float aMul = Mathf.Max(1f, Mathf.Min(1f + fl * 1.3f, 0.95f / Mathf.Max(0.05f, shown.rainAlpha)));
        Color rainCol = new Color(1f, 1f, 1f, 1f);
        Color flashCol = new Color(1f, 1f, 1f, aMul);
        rainBack.mat.SetColor(ColorId, flashCol);
        rainMain.mat.SetColor(ColorId, flashCol);
        rainNear.mat.SetColor(ColorId, flashCol);
        splash.mat.SetColor(ColorId, rainCol);

        float rl = shown.rainLength;
        if (!Mathf.Approximately(rl, lastRainLen))
        {
            lastRainLen = rl;
            rainBack.pr.velocityScale = 0.024f * rl;
            rainMain.pr.velocityScale = 0.03f * rl;
            rainNear.pr.velocityScale = 0.04f * rl;
        }
        float tb = shown.dustTurbulence;
        if (!Mathf.Approximately(tb, lastTurb))
        {
            lastTurb = tb;
            ParticleSystem.NoiseModule n1 = dustBack.ps.noise;
            n1.strength = tb * 0.5f;
            ParticleSystem.NoiseModule n2 = dustFront.ps.noise;
            n2.strength = tb * 0.5f;
        }
    }

    // ───────────────────────────────────────────── 입자 내보내기
    /// <summary>화면 전체를 고르게 덮도록 시작 위치 상자를 구한다 (바람 · 낙하로 이동하는 거리만큼 위 · 바람 쪽으로 넓힘)</summary>
    static void SpawnBox(Rect v, float vx, float vy, float life, out Rect box, out float areaRatio)
    {
        float dx = vx * life, dy = vy * life;
        float xMin = v.xMin - 1f - Mathf.Max(0f, dx);
        float xMax = v.xMax + 1f - Mathf.Min(0f, dx);
        float yMin = v.yMin - 0.5f - Mathf.Max(0f, dy);
        float yMax = v.yMax + 0.5f - Mathf.Min(0f, dy);
        box = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        areaRatio = (box.width * box.height) / Mathf.Max(0.01f, v.width * v.height);
    }

    /// <summary>화면에 평균 nOnScreen 개가 떠 있도록 입자를 내보낸다 (비 · 먼지 · 바람 줄기 공통)</summary>
    void EmitField(Fx fx, float nOnScreen, float life, float vx, float vy, float sizeMin, float sizeMax, float alpha, Color tint, float dt, Rect view, float speedJitter, float alphaLo = 0.55f, float curtain = 0f)
    {
        // [2026-12-01] curtain > 0 이면 "비 장막": 가로 위치에 따라 비가 짙어졌다 옅어지는 띠가 바람 따라 흘러감 (돌풍이 부는 소나기)
        if (fx == null || nOnScreen < 0.5f || alpha < 0.002f || life < 0.05f) return;
        Rect box;
        float ratio;
        SpawnBox(view, vx, vy, life, out box, out ratio);
        fx.acc += nOnScreen / life * ratio * quality * dt;
        int n = (int)fx.acc;
        if (n <= 0) return;
        fx.acc -= n;
        if (n > 500) n = 500;
        for (int i = 0; i < n; i++)
        {
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            float px = Random.Range(box.xMin, box.xMax);
            float aK = 1f;
            if (curtain > 0.001f) aK = Mathf.Lerp(1f, 0.4f + 1.15f * Mathf.PerlinNoise(px * 0.07f - curtainPhase, 4.2f), curtain);
            ep.position = new Vector3(px, Random.Range(box.yMin, box.yMax), viewZ);
            float j = 1f + Random.Range(-speedJitter, speedJitter);
            ep.velocity = new Vector3(vx * j, vy * j, 0f);
            ep.startLifetime = life * Random.Range(0.85f, 1.15f);
            ep.startSize = Random.Range(sizeMin, sizeMax);
            ep.startColor = new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(tint.r) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(tint.g) * 255f),
                                        (byte)Mathf.RoundToInt(Mathf.Clamp01(tint.b) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha * aK * Random.Range(alphaLo, 1f)) * 255f));
            fx.ps.Emit(ep, 1);
        }
    }

    void EmitAll(float dt)
    {
        if (rainMain == null) return;
        Vector3 cp = cam2D.transform.position;
        float hh = cam2D.orthographicSize, hw = hh * cam2D.aspect;
        Rect view = new Rect(cp.x - hw, cp.y - hh, hw * 2f, hh * 2f);
        viewZ = cp.z + cam2D.transform.forward.z * 5f;

        Room2SWeatherProfile p = shown;

        // ── 비: 먼 비 / 앞 비 / 아주 가까운 굵은 비
        if (p.rainAmount > 0.5f && p.rainAlpha > 0.002f)
        {
            float speed = Mathf.Max(4f, p.rainSpeed);
            float life = Mathf.Clamp(0.8f * view.height / speed, 0.15f, 2.5f);
            float near = Mathf.Clamp(p.nearRain, 0f, 0.6f);
            float n = p.rainAmount;
            Color rc = Color.Lerp(new Color(0.8f, 0.88f, 1f), p.mistTint, 0.25f);
            // [2026-11-29] 실제 비처럼: 먼 비는 어둡고 가늘고 옅게(공기에 묻힘), 앞 비는 밝고 또렷, 아주 가까운 비는 굵고 흐리게 (초점 밖).
            //   빗줄기마다 속도 · 진하기 편차를 크게 줘서 한 줄 한 줄 제각각으로 보이게 함
            Color rcBack = Color.Lerp(rc, p.mistTint, 0.35f) * 0.82f; rcBack.a = 1f;
            Color rcNear = Color.Lerp(rc, Color.white, 0.35f);
            // [2026-12-01] 비 장막: 돌풍이 셀수록 비가 고르게 내리지 않고 짙은 띠 · 옅은 띠가 바람 방향으로 흘러감
            float curtain = Mathf.Clamp01(p.gust * 0.9f);
            curtainPhase += dt * (windRain * 0.035f - 0.02f);
            EmitField(rainBack, n * (1f - near) * 0.4f, life / 0.8f, windRain * 0.8f, -speed * 0.8f, p.rainWidth * 0.5f, p.rainWidth * 0.85f, p.rainAlpha * 0.55f, rcBack, dt, view, 0.18f, 0.3f, curtain);
            EmitField(rainMain, n * (1f - near) * 0.6f, life, windRain, -speed, p.rainWidth * 0.75f, p.rainWidth * 1.4f, p.rainAlpha * 1.1f, rc, dt, view, 0.16f, 0.3f, curtain * 0.8f);
            EmitField(rainNear, n * near * 0.35f, life * 0.8f, windRain * 1.2f, -speed * 1.25f, p.rainWidth * 2.5f, p.rainWidth * 4.5f, p.rainAlpha * 0.5f, rcNear, dt, view, 0.14f, 0.35f);
        }

        // ── 바닥 · 발판에서 튀는 물방울 · 물결 · 뚝뚝
        EmitGround(dt, view, p);

        // ── 먼지
        if (p.dustAmount > 0.5f && p.dustAlpha > 0.002f)
        {
            float ds = p.dustSize;
            EmitField(dustBack, p.dustAmount * 0.4f, 5f, windNow * 0.55f, 0.12f, ds * 0.35f, ds * 0.9f, p.dustAlpha * 0.5f, p.dustColor, dt, view, 0.25f);
            EmitField(dustFront, p.dustAmount * 0.6f, 5f, windNow * 0.9f, 0.1f, ds * 0.5f, ds * 1.5f, p.dustAlpha, p.dustColor, dt, view, 0.25f);
        }

        // ── 바람 줄기 (가는 가로 줄)
        float aw = Mathf.Abs(windNow);
        if (p.streak > 0.5f && p.streakAlpha > 0.002f && aw > 0.3f)
        {
            float sp = 12f + aw * 1.6f;
            float dir = windNow >= 0f ? 1f : -1f;
            float life = Mathf.Clamp(0.9f * view.width / sp, 0.3f, 2f);
            Color sc = Color.Lerp(Color.Lerp(new Color(0.8f, 0.88f, 1f), p.mistTint, 0.3f), p.dustColor, Mathf.Clamp01(p.dustAmount / 60f));
            EmitField(streak, p.streak * Mathf.Clamp01(aw / 2f), life, dir * sp, 0f, 0.012f, 0.022f, p.streakAlpha, sc, dt, view, 0.2f);
        }
    }

    bool PickSeg(List<Room2SWeatherSurfaces.Seg> list, int lo, int hi, Rect view, bool useExpo, out Room2SWeatherSurfaces.Seg s)
    {
        s = new Room2SWeatherSurfaces.Seg();
        if (hi <= lo) return false;
        for (int t = 0; t < 3; t++)
        {
            Room2SWeatherSurfaces.Seg c = list[Random.Range(lo, hi)];
            float y = c.y + surfaceOffsetY;
            if (y < view.yMin - 0.5f || y > view.yMax + 0.5f) continue;
            if (useExpo && Random.value > c.expo) continue;
            s = c;
            return true;
        }
        return false;
    }

    void EmitGround(float dt, Rect view, Room2SWeatherProfile p)
    {
        if (surf == null || splash == null) return;
        float rainOn = Mathf.Clamp01(p.rainAmount / 120f);

        if (rainOn > 0.01f && surf.tops.Count > 0 && (p.splash > 0.003f || p.ripple > 0.003f))
        {
            int lo, hi;
            Room2SWeatherSurfaces.Range(surf.tops, view.xMin - 1f, view.xMax + 1f, out lo, out hi);
            if (hi > lo)
            {
                float visW = (hi - lo) * surf.cellW;
                // 화면 속 윗면에 초당 떨어지는 빗방울 수(대략) = 화면 속 빗줄기 수 × 낙하 속도 × (윗면 폭 / 화면 폭) / 화면 높이
                float landings = p.rainAmount * Mathf.Max(4f, p.rainSpeed) * (visW / view.width) / view.height;
                Room2SWeatherSurfaces.Seg s;

                splash.acc += landings * 0.1f * p.splash * quality * dt;
                int n = (int)splash.acc;
                // [2026-11-29] 물방울이 튀는 자리에는 같은 자리에 물결도 함께 생긴다 (빗방울이 닿은 곳에서 튐 + 파문이 같이 일어남)
                float linkRipple = 0.6f * Mathf.Clamp01(p.ripple * 1.3f);
                if (n > 0)
                {
                    splash.acc -= n;
                    if (n > 60) n = 60;
                    for (int i = 0; i < n; i++)
                        if (PickSeg(surf.tops, lo, hi, view, true, out s))
                        {
                            float px = s.x + Random.Range(-0.5f, 0.5f) * s.w;
                            // [2026-12-01] 웅덩이에 떨어진 빗방울은 수면에서 튀고 물결이 반드시 생김. 튐 높이 · 퍼짐은 빗방울마다 제각각 (splashVariety)
                            float water = Room2SWeatherSurfaces.PuddleAt(surf, px, s.y, puddleNow);
                            EmitSplash(px, s.y + surfaceOffsetY - (water > 0f ? rippleDrop * 0.6f : 0f), Random.Range(2, 5), p.splashSize, p.splashHeight, windNow, p.splashVariety, water);
                            if (water > 0f || Random.value < linkRipple) EmitRipple(px, s.y + surfaceOffsetY, p.splashSize, 1f, s.runMin, s.runMax, water);
                        }
                }

                ripple.acc += landings * 0.07f * p.ripple * quality * dt;   // [2026-11-29] 0.12 → 0.07 (튐과 함께 생기는 물결이 따로 더해짐)
                n = (int)ripple.acc;
                if (n > 0)
                {
                    ripple.acc -= n;
                    if (n > 40) n = 40;
                    for (int i = 0; i < n; i++)
                        if (PickSeg(surf.tops, lo, hi, view, true, out s))
                        {
                            // [2026-12-01] 그냥 젖은 바닥(얇은 물막)의 물결은 절반쯤만, 작고 옅게 — 또렷한 물결은 웅덩이 위에서
                            float rx = s.x + Random.Range(-0.5f, 0.5f) * s.w;
                            float water = Room2SWeatherSurfaces.PuddleAt(surf, rx, s.y, puddleNow);
                            if (water <= 0f && Random.value > 0.55f) continue;
                            EmitRipple(rx, s.y + surfaceOffsetY, p.splashSize, 1f, s.runMin, s.runMax, water);
                        }
                }

                // [2026-12-01] 웅덩이 수면에는 빗방울 물결이 계속 겹쳐서 번짐 (웅덩이를 골라 그 안에만 만듦)
                if (puddleNow > 0.02f && surf.puddles.Count > 0 && p.ripple > 0.003f)
                {
                    ripple.acc2 += p.ripple * rainOn * (2.5f + surf.puddles.Count * 0.3f) * quality * dt;   // [2026-12-01 2차] 물결이 너무 많아 줄임 (4 + 0.5n → 2.5 + 0.3n)
                    n = (int)ripple.acc2;
                    if (n > 0)
                    {
                        ripple.acc2 -= n;
                        if (n > 16) n = 16;
                        for (int i = 0; i < n; i++)
                        {
                            Room2SWeatherSurfaces.Puddle pd = surf.puddles[Random.Range(0, surf.puddles.Count)];
                            float py = pd.y + surfaceOffsetY;
                            if (pd.x1 < view.xMin || pd.x0 > view.xMax || py < view.yMin - 0.5f || py > view.yMax + 0.5f) continue;
                            float rx = Random.Range(pd.x0, pd.x1);
                            float water = Room2SWeatherSurfaces.PuddleAt(surf, rx, pd.y, puddleNow);
                            if (water <= 0f) continue;
                            EmitRipple(rx, py, p.splashSize, 1f, pd.x0 - 0.1f, pd.x1 + 0.1f, water);
                        }
                    }
                }

                // [2026-11-29] 물보라: 빗방울이 부딪히는 자리에서 뽀얗게 피어올라 커지며 사라짐 + 바닥에 낮게 깔리는 물안개 (소나기일수록 자욱)
                if (spray != null && p.spray > 0.003f)
                {
                    spray.acc += landings * 0.08f * p.spray * quality * dt;
                    n = (int)spray.acc;
                    if (n > 0)
                    {
                        spray.acc -= n;
                        if (n > 30) n = 30;
                        for (int i = 0; i < n; i++)
                            if (PickSeg(surf.tops, lo, hi, view, true, out s))
                                EmitSpray(s.x + Random.Range(-0.5f, 0.5f) * s.w, s.y + surfaceOffsetY, p.splashSize, false);
                    }
                    spray.acc2 += p.spray * 6f * (visW / view.width) * quality * dt;
                    n = (int)spray.acc2;
                    if (n > 0)
                    {
                        spray.acc2 -= n;
                        if (n > 6) n = 6;
                        for (int i = 0; i < n; i++)
                            if (PickSeg(surf.tops, lo, hi, view, false, out s))
                                EmitSpray(s.x + Random.Range(-0.5f, 0.5f) * s.w, s.y + surfaceOffsetY, p.splashSize, true);
                    }
                }
            }
        }

        // [2026-12-01] '젖은 바닥 반짝임' 점은 없앰

        // 발판 · 천장 아랫면에서 뚝뚝 떨어지는 물방울 (비가 그친 뒤에도 젖어 있으면 한동안 계속)
        float dripOn = Mathf.Max(rainOn, Mathf.Clamp01(p.wetness) * 0.5f);
        if (dripOn > 0.01f && p.drip > 0.003f && surf.unders.Count > 0)
        {
            int lo, hi;
            Room2SWeatherSurfaces.Range(surf.unders, view.xMin - 1f, view.xMax + 1f, out lo, out hi);
            if (hi > lo)
            {
                drip.acc += p.drip * 16f * dripOn * quality * dt;
                int n = (int)drip.acc;
                if (n > 0)
                {
                    drip.acc -= n;
                    if (n > 20) n = 20;
                    for (int i = 0; i < n; i++)
                    {
                        Room2SWeatherSurfaces.Seg s;
                        if (!PickSeg(surf.unders, lo, hi, view, false, out s)) continue;
                        float fall = Mathf.Clamp(s.drop, 0.4f, 6f);
                        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
                        ep.position = new Vector3(s.x + Random.Range(-0.4f, 0.4f) * s.w, s.y + surfaceOffsetY - 0.03f, viewZ);
                        ep.velocity = new Vector3(windNow * 0.03f, 0f, 0f);
                        ep.startLifetime = Mathf.Sqrt(2f * fall / DropG);
                        ep.startSize = Random.Range(0.05f, 0.08f);   // [2026-11-29] 물줄기 모양(Stretch)이라 점일 때보다 조금 굵게
                        ep.startColor = new Color32(205, 228, 255, (byte)Random.Range(150, 215));
                        drip.ps.Emit(ep, 1);
                    }
                }
            }
        }

        // [2026-12-01] 낙수: 흠뻑 젖은 발판 · 바닥의 끝 모서리에서 빗물이 줄줄 흘러내림 (모서리 아래 타일까지의 거리만큼 떨어짐)
        if (rainOn > 0.05f && wetNow > 0.4f && p.drip > 0.003f && surf.edges.Count > 0 && drip != null)
        {
            int elo, ehi;
            Room2SWeatherSurfaces.Range(surf.edges, view.xMin - 1f, view.xMax + 1f, out elo, out ehi);
            if (ehi > elo)
            {
                drip.acc2 += (ehi - elo) * 5f * p.drip * rainOn * wetNow * quality * dt;
                int en = (int)drip.acc2;
                if (en > 0)
                {
                    drip.acc2 -= en;
                    if (en > 24) en = 24;
                    for (int i = 0; i < en; i++)
                    {
                        Room2SWeatherSurfaces.Seg e = surf.edges[Random.Range(elo, ehi)];
                        float ey = e.y + surfaceOffsetY;
                        if (ey < view.yMin - 0.5f || ey > view.yMax + 0.5f) continue;
                        float fall = Mathf.Clamp(e.drop, 0.5f, 9f);
                        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
                        ep.position = new Vector3(e.x + e.w * Random.Range(0f, 0.06f), ey - Random.Range(0.02f, 0.12f), viewZ);
                        ep.velocity = new Vector3(e.w * Random.Range(0.05f, 0.45f) + windNow * 0.03f, -Random.Range(0.1f, 0.9f), 0f);
                        ep.startLifetime = Mathf.Sqrt(2f * fall / DropG);
                        ep.startSize = Random.Range(0.045f, 0.085f);
                        ep.startColor = new Color32(205, 228, 255, (byte)Random.Range(140, 215));
                        drip.ps.Emit(ep, 1);
                    }
                }
            }
        }
    }

    /// <summary>빗방울(또는 발) 하나가 만드는 튀는 물방울들.
    /// [2026-12-01] variety(0~1) = 들쭉날쭉: 0 이면 예전처럼 모두 비슷하게, 클수록 "대부분 낮게 튀고 가끔 굵은 빗방울이 높이" 튀며
    /// 물방울마다 높이 · 옆으로 퍼지는 폭 · 크기가 제각각. water(0~1) = 웅덩이 안이면 가운데에서 한 방울이 곧게 솟는다.</summary>
    void EmitSplash(float x, float y, int drops, float size, float height, float wind, float variety = 0f, float water = 0f)
    {
        float v = Mathf.Clamp01(variety);
        // 이 빗방울의 세기: 평균은 1 근처이지만 대부분 그보다 약하고 가끔 훨씬 셈
        float u = Random.value;
        float big = Random.value < 0.08f ? Random.Range(0.6f, 1.3f) : 0f;
        float e = Mathf.Lerp(1f, 0.35f + 1.9f * u * u * u + big, v);
        int count = Mathf.Clamp(Mathf.RoundToInt(drops * Mathf.Lerp(1f, Mathf.Clamp(0.5f + e * 0.75f, 0.5f, 2.2f), v)), 1, 18);
        for (int d = 0; d < count; d++)
        {
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            ep.position = new Vector3(x + Random.Range(-0.03f, 0.03f) * size, y + 0.02f, viewZ);
            float k = Mathf.Lerp(1f, Random.Range(0.35f, 1.3f), v);                     // 물방울마다 제각각
            float vy = Random.Range(1.8f, 3.6f) * height * e * k;
            float side = Random.Range(-1f, 1f) * 1.8f * size * Mathf.Lerp(1f, Random.Range(0.45f, 1.6f), v);
            // 높이 솟는 방울은 곧게, 낮은 방울은 옆으로 퍼짐 (왕관 모양)
            side *= Mathf.Lerp(1f, Mathf.Clamp(1.4f - k * 0.6f, 0.5f, 1.3f), v);
            ep.velocity = new Vector3(side + wind * 0.12f, vy, 0f);
            ep.startLifetime = Mathf.Max(0.12f, 2f * vy / DropG);
            ep.startSize = Random.Range(0.028f, 0.055f) * size * Mathf.Lerp(1f, Random.Range(0.6f, 1.5f), v);    // [2026-11-29 2차] 작은 물방울 (둥근 점 + 살짝 늘어남)
            ep.startColor = new Color32(214, 230, 250, (byte)Random.Range(120, 205));
            splash.ps.Emit(ep, 1);
        }
        // 웅덩이에 떨어지면 가운데에서 물기둥 끝이 끊어져 한 방울이 곧게 솟음
        if (water > 0.3f && Random.value < 0.5f)
        {
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            ep.position = new Vector3(x, y + 0.02f, viewZ);
            float vy = Random.Range(2.6f, 4.2f) * height * Mathf.Max(0.7f, e);
            ep.velocity = new Vector3(wind * 0.05f, vy, 0f);
            ep.startLifetime = Mathf.Max(0.12f, 2f * vy / DropG);
            ep.startSize = Random.Range(0.04f, 0.062f) * size;
            ep.startColor = new Color32(222, 236, 252, (byte)Random.Range(150, 215));
            splash.ps.Emit(ep, 1);
        }
    }

    /// <summary>[2026-11-29] 물보라 한 점. mist = true 면 바닥에 낮게 깔려 천천히 퍼지는 물안개, 아니면 빗방울이 부딪힌 자리에서 뽀얗게 피어오르는 물보라</summary>
    void EmitSpray(float x, float y, float size, bool mist)
    {
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        if (mist)
        {
            ep.position = new Vector3(x, y + Random.Range(0.05f, 0.35f), viewZ);
            ep.velocity = new Vector3(windNow * 0.1f + Random.Range(-0.1f, 0.1f), Random.Range(0.02f, 0.14f), 0f);
            ep.startLifetime = Random.Range(1.6f, 2.8f);
            ep.startSize = Random.Range(0.55f, 1.1f) * size;
            ep.startColor = new Color32(206, 222, 238, (byte)Random.Range(10, 26));
        }
        else
        {
            ep.position = new Vector3(x, y + 0.03f, viewZ);
            ep.velocity = new Vector3(windNow * 0.1f + Random.Range(-0.35f, 0.35f), Random.Range(0.25f, 0.7f), 0f);
            ep.startLifetime = Random.Range(0.55f, 1.2f);
            ep.startSize = Random.Range(0.22f, 0.5f) * size;
            ep.startColor = new Color32(226, 238, 252, (byte)Random.Range(18, 46));
        }
        spray.ps.Emit(ep, 1);
    }

    /// <summary>물결 하나. runMin / runMax = 이 윗면이 속한 발판(바닥) 덩어리의 양 끝 x (0, 0 이면 제한 없음 — 끝에 가까우면 크기를 줄여 삐져나오지 않게 함)
    /// [2026-12-01] water(0~1) = 웅덩이 안인 정도: 그냥 젖은 바닥(얇은 물막)에서는 작고 옅고 짧게, 웅덩이에서는 크고 또렷하고 오래 번짐</summary>
    void EmitRipple(float x, float y, float size, float power, float runMin = 0f, float runMax = 0f, float water = 0f)
    {
        // [2026-11-29] 대부분 작은 파문, 가끔 굵은 빗방울이 만드는 큰 파문. 입자 크기 = 고리가 끝까지 퍼졌을 때의 지름 (셰이더가 시간에 따라 퍼뜨림)
        float diam = Random.Range(0.30f, 0.60f) * size * power;
        if (Random.value < 0.15f) diam *= Random.Range(1.4f, 1.9f);
        diam *= Mathf.Lerp(0.7f, 1.35f, water);
        if (runMax > runMin + 0.01f)
        {
            float half = Mathf.Min(x - runMin, runMax - x) + 0.08f;   // 발판 끝까지의 거리 (조금은 삐져나와도 됨)
            diam = Mathf.Min(diam, half * 2.08f);
            if (diam < 0.16f) return;                                   // 끝에 너무 가까우면 만들지 않음
        }
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        ep.position = new Vector3(x, y + 0.01f - rippleDrop, viewZ);   // [2026-11-27] 물결을 타일 윗면 안쪽으로 조금 내림
        ep.velocity = Vector3.zero;
        ep.startLifetime = Random.Range(0.75f, 1.2f) * Mathf.Lerp(0.85f, 1.15f, Mathf.Clamp01(diam)) * Mathf.Lerp(0.8f, 1.25f, water);   // [2026-11-29] 고리가 여러 겹 퍼지므로 조금 길게
        ep.startSize = diam;
        ep.startColor = new Color32(214, 232, 255, (byte)Mathf.RoundToInt(Random.Range(130f, 210f) * Mathf.Lerp(0.5f, 1f, water)));
        ripple.ps.Emit(ep, 1);
    }

    /// <summary>[다른 스크립트용] 월드 좌표 pos 에 물이 튀게 한다. 예: 캐릭터가 착지 · 발걸음을 뗄 때
    /// Room2SWeather.Current?.SplashAt(발 위치, 1f);  power 는 세기(0.5 = 살짝, 2 = 크게)
    /// [2026-12-01] 웅덩이 안이면 더 크게 튀고 물결이 또렷함. 캐릭터 발 물튐은 이 스크립트가 직접 하므로('캐릭터 발 물튐' 칸) 따로 부를 필요 없음</summary>
    public void SplashAt(Vector2 pos, float power = 1f)
    {
        if (root == null || splash == null || ripple == null) return;
        if (cam2D != null) viewZ = cam2D.transform.position.z + cam2D.transform.forward.z * 5f;
        float pw = Mathf.Clamp(power, 0.2f, 4f);
        float water = Room2SWeatherSurfaces.PuddleAt(surf, pos.x, pos.y - surfaceOffsetY, puddleNow);
        float boost = 1f + water * 0.5f;
        EmitSplash(pos.x, pos.y, Mathf.Clamp(Mathf.RoundToInt(4f * pw * boost), 2, 14), Mathf.Max(0.6f, shown.splashSize) * Mathf.Sqrt(pw), Mathf.Max(0.6f, shown.splashHeight) * Mathf.Sqrt(pw), windNow, 0.7f, water);
        EmitRipple(pos.x, pos.y, Mathf.Max(0.8f, shown.splashSize) * 1.4f, pw, 0f, 0f, Mathf.Max(water, 0.5f));
    }

    // ───────────────────────────────────────────── [2026-12-01] 캐릭터 발 물튐
    /// <summary>발 위치(월드) 바로 아래에 타일 윗면이 있으면 그 윗면 높이를 돌려준다 (없으면 false = 공중)</summary>
    bool GroundAt(Vector2 foot, float tol, out Room2SWeatherSurfaces.Seg ground)
    {
        ground = new Room2SWeatherSurfaces.Seg();
        if (surf == null || surf.tops.Count == 0) return false;
        int lo, hi;
        Room2SWeatherSurfaces.Range(surf.tops, foot.x - surf.cellW, foot.x + surf.cellW, out lo, out hi);
        for (int i = lo; i < hi; i++)
        {
            Room2SWeatherSurfaces.Seg s = surf.tops[i];
            if (Mathf.Abs(foot.x - s.x) > s.w * 0.5f + 0.05f) continue;
            if (Mathf.Abs(foot.y - (s.y + surfaceOffsetY)) > tol) continue;
            ground = s;
            return true;
        }
        return false;
    }

    /// <summary>플레이어(PlayerController.Instance)의 발 = 몸 콜라이더 아랫변 가운데. 걸은 거리가 '걸음 간격'을 넘을 때마다, 그리고 착지할 때 물을 튀긴다.
    /// 땅에 닿았는지는 날씨가 이미 알고 있는 타일 윗면 목록으로 판단한다 (플레이어 스크립트는 건드리지 않음).</summary>
    void UpdateFoot(float dt)
    {
        if (!footSplashEnabled || footSplashPower <= 0.01f || surf == null || splash == null || ripple == null) { footHas = false; return; }
        PlayerController pc = PlayerController.Instance;
        if (pc == null || !pc.isActiveAndEnabled) { footHas = false; return; }
        if (footOwner != pc || footCol == null) { footOwner = pc; footCol = pc.GetComponent<Collider2D>(); footHas = false; }
        Vector2 foot;
        if (footCol != null) { Bounds b = footCol.bounds; foot = new Vector2(b.center.x, b.min.y); }
        else foot = pc.transform.position;

        if (!footHas)
        {
            footHas = true; footPrev = foot; footTravel = 0f; footAir = 0f; footFall = 0f;
            Room2SWeatherSurfaces.Seg g0;
            footWasGround = GroundAt(foot, 0.3f, out g0);
            return;
        }
        Vector2 d = foot - footPrev;
        footPrev = foot;
        if (d.sqrMagnitude > 25f) { footTravel = 0f; footAir = 0f; return; }   // 순간 이동(방 이동 · 리스폰)은 걸음으로 치지 않음

        Room2SWeatherSurfaces.Seg g;
        bool grounded = GroundAt(foot, 0.3f, out g);
        float wetK = Mathf.Max(wetNow, Mathf.Clamp01(shown.rainAmount / 120f) * 0.5f);   // 바닥이 젖어 있어야 튐
        if (grounded && wetK > 0.05f)
        {
            float gy = g.y + surfaceOffsetY;
            if (!footWasGround && footAir > 0.12f)
            {
                // 착지: 떨어진 속도가 클수록 크게
                float pw = Mathf.Clamp(0.9f + Mathf.Abs(footFall) * 0.07f, 0.9f, 2.4f);
                FootSplash(new Vector2(foot.x, gy), g, pw * wetK, 0f);
                footTravel = 0f;
            }
            else
            {
                footTravel += Mathf.Abs(d.x);
                if (footTravel >= Mathf.Max(0.2f, footStepDistance) && Time.time - footLastTime > 0.09f)
                {
                    footTravel = 0f;
                    FootSplash(new Vector2(foot.x, gy), g, 0.6f * wetK, d.x / Mathf.Max(dt, 0.0001f));
                }
            }
        }
        if (grounded) footAir = 0f;
        else { footAir += dt; footFall = d.y / Mathf.Max(dt, 0.0001f); }
        footWasGround = grounded;
    }

    /// <summary>발 한 번의 물튐 + 물결. vx = 발이 움직이던 가로 속도 (물이 가던 방향으로 조금 쏠림)</summary>
    void FootSplash(Vector2 pos, Room2SWeatherSurfaces.Seg g, float basePower, float vx)
    {
        float water = Room2SWeatherSurfaces.PuddleAt(surf, pos.x, g.y, puddleNow);
        float pw = basePower * footSplashPower * (1f + water * 0.9f);
        if (pw < 0.05f) return;
        footLastTime = Time.time;
        if (cam2D != null) viewZ = cam2D.transform.position.z + cam2D.transform.forward.z * 5f;
        float root2 = Mathf.Sqrt(Mathf.Min(pw, 4f));
        int drops = Mathf.Clamp(Mathf.RoundToInt(3f * pw + water * 3f), 1, 14);
        float size = Mathf.Max(0.6f, shown.splashSize) * root2 * 0.9f;
        float height = Mathf.Max(0.5f, shown.splashHeight) * root2 * (0.5f + 0.4f * water);
        float y = pos.y - (water > 0f ? rippleDrop * 0.6f : 0f);
        EmitSplash(pos.x, y, drops, size, height, windNow + Mathf.Clamp(vx, -12f, 12f) * 1.2f, 0.8f, water);
        // 그냥 젖은 바닥에서는 옅은 물결, 웅덩이에서는 크고 또렷한 물결 (큰 착지 · 웅덩이는 한 겹 더)
        EmitRipple(pos.x, pos.y, Mathf.Max(0.8f, shown.splashSize) * 1.3f, Mathf.Min(pw, 2.5f), g.runMin, g.runMax, Mathf.Max(water, 0.25f));
        if (water > 0.3f || pw > 1.4f)
            EmitRipple(pos.x + Random.Range(-0.15f, 0.15f), pos.y, Mathf.Max(0.8f, shown.splashSize) * 1.8f, Mathf.Min(pw, 2.5f), g.runMin, g.runMax, Mathf.Max(water, 0.25f));
        if (spray != null && (water > 0.3f || pw > 1.2f)) EmitSpray(pos.x, pos.y, Mathf.Max(0.8f, shown.splashSize), false);
    }

    // ───────────────────────────────────────────── 편집 보조
    [ContextMenu("현재 날씨의 세부 값을 클립보드에 복사 (JSON)")]
    void CopyProfileToClipboard()
    {
        GUIUtility.systemCopyBuffer = JsonUtility.ToJson(ProfileOf(weather), true);
        Debug.Log("[Room2SWeather] '" + weather + "' 세부 값을 클립보드에 복사했습니다. 플레이를 끈 뒤 컴포넌트 우클릭 → '클립보드의 JSON 값을 현재 날씨 세부 값 칸에 붙여넣기' 로 되돌릴 수 있습니다.");
    }

    [ContextMenu("클립보드의 JSON 값을 '현재 날씨' 세부 값 칸에 붙여넣기")]
    void PasteProfileFromClipboard()
    {
        JsonUtility.FromJsonOverwrite(GUIUtility.systemCopyBuffer, ProfileOf(weather));
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("[Room2SWeather] 클립보드의 값을 '" + weather + "' 세부 값 칸에 붙여넣었습니다.");
    }

    void ResetCurrentToPreset()
    {
        Room2SWeatherProfile p = ProfileOf(appliedType);
        switch (appliedType)
        {
            case Room2SWeatherType.Clear: p.CopyFrom(Room2SWeatherProfile.MakeClear()); break;
            case Room2SWeatherType.Storm: p.CopyFrom(Room2SWeatherProfile.MakeStorm()); break;
            case Room2SWeatherType.DustWind: p.CopyFrom(Room2SWeatherProfile.MakeDustWind()); break;
            default: p.CopyFrom(Room2SWeatherProfile.MakeDrizzle()); break;
        }
        p.ResolveNew(appliedType);   // [2026-11-29]
    }

    void OnDrawGizmos()
    {
        if (!showSurfaceGizmo || !Application.isPlaying || surf == null) return;
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 1f);
        int cnt = 0;
        foreach (Room2SWeatherSurfaces.Seg s in surf.tops)
        {
            float y = s.y + surfaceOffsetY;
            Gizmos.DrawLine(new Vector3(s.x - s.w * 0.5f, y, surf.z), new Vector3(s.x + s.w * 0.5f, y, surf.z));
            if (++cnt > 6000) break;
        }
        Gizmos.color = new Color(0.3f, 0.6f, 1f, 1f);
        cnt = 0;
        foreach (Room2SWeatherSurfaces.Seg s in surf.unders)
        {
            float y = s.y + surfaceOffsetY;
            Gizmos.DrawLine(new Vector3(s.x - s.w * 0.5f, y, surf.z), new Vector3(s.x + s.w * 0.5f, y, surf.z));
            if (++cnt > 6000) break;
        }
    }

    // ───────────────────────────────────────────── 디버그 패널 (IMGUI)
    // [2026-11-27] 탭 7개로 재구성: 지금 날씨의 모든 세부 값(비 · 바람 · 젖음 · 라이팅 · 빛줄기 · 구름 · 먼지 · 번개)을 플레이 중에 조절
    static readonly string[] TypeNames = { "맑음", "이슬비", "소나기", "먼지바람", "사용자" };
    static readonly string[] TabNames = { "공통", "비·바람", "물·젖음", "빛·공기", "빛줄기", "구름", "먼지·번개", "전광판·질감", "안개", "밝기" };   // [2026-11-29] 8번째 탭(전광판·질감) · 9번째 탭(안개) 추가
    int panelTab;

    float Sl(string label, float v, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(132f));
        v = GUILayout.HorizontalSlider(v, min, max);
        GUILayout.Label(v.ToString("0.##"), GUILayout.Width(46f));
        GUILayout.EndHorizontal();
        return v;
    }

    /// <summary>색 한 줄 (R · G · B 슬라이더 + 미리보기)</summary>
    Color Cl(string label, Color c)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(100f));
        c.r = GUILayout.HorizontalSlider(c.r, 0f, 1f, GUILayout.Width(52f));
        c.g = GUILayout.HorizontalSlider(c.g, 0f, 1f, GUILayout.Width(52f));
        c.b = GUILayout.HorizontalSlider(c.b, 0f, 1f, GUILayout.Width(52f));
        Color old = GUI.color;
        GUI.color = new Color(c.r, c.g, c.b, 1f);
        GUILayout.Label("■■", GUILayout.Width(26f));
        GUI.color = old;
        GUILayout.EndHorizontal();
        return c;
    }

    void PanelCommon(Room2SWeatherProfile p)
    {
        quality = Sl("입자 양 배율", quality, 0.1f, 2f);
        if (Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Wet)) rippleDrop = Sl("물결 내림", rippleDrop, 0f, 0.5f);   // [2026-11-29] 잠근 방: 젖은 바닥을 안 쓰면 숨김
        cloudDepth = Sl("구름 거리", cloudDepth, 100f, 194f);
        cloudWorldLock = Sl("구름·빛 월드 고정", cloudWorldLock, 0f, 1f);
        if (roomLock != Room2SWeatherLock.None && !TabVisible(1))
        {
            // [2026-11-29] 비 탭이 없는 잠금(맑음 · 먼지바람)은 바람 값을 여기서 조절
            p.windX = Sl("바람(+오른쪽)", p.windX, -20f, 20f);
            if (Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Gust))
            {
                p.gust = Sl("돌풍 세기", p.gust, 0f, 1f);
                p.gustSpeed = Sl("돌풍 빠르기", p.gustSpeed, 0.05f, 3f);
            }
        }
        GUILayout.BeginHorizontal();
        particlesEnabled = GUILayout.Toggle(particlesEnabled, "입자");
        if (roomLock == Room2SWeatherLock.None) autoChange = GUILayout.Toggle(autoChange, "자동 변화");   // [2026-11-29] 잠근 방은 날씨가 안 바뀜
        if (Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Wet)) showSurfaceGizmo = GUILayout.Toggle(showSurfaceGizmo, "윗면 선");
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        cloudsEnabled = GUILayout.Toggle(cloudsEnabled, "구름");
        lightingByWeather = GUILayout.Toggle(lightingByWeather, "날씨 라이팅 · 빛줄기");
        GUILayout.EndHorizontal();
        GUILayout.Label("값은 지금 날씨 칸에만 적용됩니다. 플레이를 끄면 사라지니 마음에 드는 값은 '값 복사(JSON)' 로 저장하세요.");
    }

    void PanelRain(Room2SWeatherProfile p)
    {
        p.rainAmount = Sl("비 양", p.rainAmount, 0f, 2000f);
        p.rainSpeed = Sl("비 속도", p.rainSpeed, 4f, 60f);
        p.rainWidth = Sl("빗줄기 굵기", p.rainWidth, 0.004f, 0.08f);
        p.rainLength = Sl("빗줄기 길이", p.rainLength, 0.2f, 3f);
        p.rainAlpha = Sl("비 진하기", p.rainAlpha, 0f, 1f);
        p.nearRain = Sl("앞쪽 굵은 비", p.nearRain, 0f, 0.6f);
        p.windX = Sl("바람(+오른쪽)", p.windX, -20f, 20f);
        if (Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Gust))   // [2026-11-29]
        {
            p.gust = Sl("돌풍 세기", p.gust, 0f, 1f);
            p.gustSpeed = Sl("돌풍 빠르기", p.gustSpeed, 0.05f, 3f);
        }
    }

    void PanelWet(Room2SWeatherProfile p)
    {
        p.splash = Sl("물방울 튐", p.splash, 0f, 1f);
        p.splashSize = Sl("튐 크기", p.splashSize, 0.3f, 3f);
        p.splashHeight = Sl("튐 높이", p.splashHeight, 0.2f, 3f);
        p.splashVariety = Sl("튐 높이 들쭉날쭉", p.splashVariety, 0f, 1f);   // [2026-12-01]
        p.ripple = Sl("물결", p.ripple, 0f, 1f);
        p.drip = Sl("뚝뚝", p.drip, 0f, 1f);
        p.spray = Sl("물보라·물안개", p.spray, 0f, 1f);              // [2026-11-29]
        p.wetness = Sl("젖음", p.wetness, 0f, 1f);
        p.wetDarken = Sl("젖은 3D 어둡기", p.wetDarken, 0.3f, 1f);
        p.wetGloss = Sl("젖은 3D 번들거림", p.wetGloss, 0f, 1f);
        p.tileWetTint = Cl("타일 젖은 색", p.tileWetTint);
        p.sheen = Sl("윗면 반사", p.sheen, 0f, 1f);
        // [2026-12-01] '젖은 바닥 반짝임' 제거. 아래는 새 항목
        p.tileSoak = Sl("타일 젖은 얼룩", p.tileSoak, 0f, 1f);
        p.puddle = Sl("물웅덩이 양", p.puddle, 0f, 1f);
        GUILayout.Label("── 젖는 바닥 · 웅덩이 (이 방 공통) ──  지금 젖음 " + wetNow.ToString("0.00") + " / 웅덩이 수위 " + puddleNow.ToString("0.00"));
        soakDepth = Sl("젖은 얼룩 깊이", soakDepth, 0.1f, 1.5f);
        puddleSize = Sl("웅덩이 크기", puddleSize, 0.4f, 2.5f);
        puddleSeed = Mathf.RoundToInt(Sl("웅덩이 배치 번호", puddleSeed, 0f, 99f));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("젖음·웅덩이 바로 맞추기")) SnapWet();
        if (GUILayout.Button("마른 바닥에서 다시")) { wetNow = 0f; puddleNow = 0f; }
        GUILayout.EndHorizontal();
        GUILayout.Label("── 캐릭터 발 물튐 (이 방 공통) ──");
        footSplashEnabled = GUILayout.Toggle(footSplashEnabled, "발 물튐 켜기");
        footSplashPower = Sl("발 물튐 세기", footSplashPower, 0f, 3f);
        footStepDistance = Sl("걸음 간격", footStepDistance, 0.4f, 2.5f);
        GUILayout.Label("'이 방 공통' 값은 플레이를 끄면 사라집니다. 마음에 드는 값은 프리팹의 Room2S Weather 에 같은 숫자로 적어 주세요.");
    }

    // [2026-11-29] 전광판 빛번짐 · 질감 순화 탭 — 전광판 값(Room2SAtmosphere)은 날씨와 상관없이 모든 날씨 공통, 질감 순화는 지금 날씨 칸의 값
    void PanelBoard(Room2SWeatherProfile p)
    {
        GUILayout.Label("── 질감 순화 (지금 날씨 칸) ──");
        p.texSoften = Sl("질감 순화", p.texSoften, 0f, 1f);
        if (atmo == null) { GUILayout.Label("이 방에 Room2SAtmosphere 가 없어 아래 값은 쓸 수 없습니다."); return; }
        atmo.nearVeilEnabled = GUILayout.Toggle(atmo.nearVeilEnabled, "근경 안개막 켜기 (질감 순화가 이 막을 깔아 줌)");
        atmo.nearVeilMax = Sl("안개막 최대 진하기", atmo.nearVeilMax, 0f, 0.6f);
        GUILayout.Label("── 근경 앞 안개 (모든 날씨 공통) ──");
        atmo.nearFrontMistWeight = Sl("근경 앞 안개 진하기", atmo.nearFrontMistWeight, 0f, 2f);
        atmo.nearFrontSolid = Sl("근경 앞 안개 꽉 채움", atmo.nearFrontSolid, 0f, 1f);   // [2026-11-29]
        atmo.nearFrontHeightMul = Sl("근경 앞 안개 높이", atmo.nearFrontHeightMul, 0.2f, 1.5f);
        GUILayout.Label("── 전광판 빛번짐 (모든 날씨 공통) ──");
        GUILayout.BeginHorizontal();
        atmo.billboardGlowEnabled = GUILayout.Toggle(atmo.billboardGlowEnabled, "켜기");
        atmo.billboardGlowInsideOnly = GUILayout.Toggle(atmo.billboardGlowInsideOnly, "패널 안쪽만 (밖으로 안 번짐)");
        GUILayout.EndHorizontal();
        atmo.billboardGlowColor = Cl("빛 색", atmo.billboardGlowColor);
        atmo.billboardGlowIntensity = Sl("밝기", atmo.billboardGlowIntensity, 0f, 4f);
        atmo.billboardGlowRimWidth = Sl("안쪽 폭", atmo.billboardGlowRimWidth, 0.02f, 1f);
        atmo.billboardGlowFalloff = Sl("가장자리 선명도", atmo.billboardGlowFalloff, 0.5f, 8f);
        atmo.billboardGlowInner = Sl("면 위 덧칠", atmo.billboardGlowInner, 0f, 1f);
        atmo.billboardFlicker = Sl("깜빡임", atmo.billboardFlicker, 0f, 1f);
        if (!atmo.billboardGlowInsideOnly) atmo.billboardGlowSize = Sl("퍼지는 범위(바깥)", atmo.billboardGlowSize, 1.1f, 5f);
        if (GUILayout.Button("전광판 · 근경 안개 값 복사 (텍스트)"))
        {
            GUIUtility.systemCopyBuffer =
                "billboardGlowEnabled: " + (atmo.billboardGlowEnabled ? 1 : 0) + "\n" +
                "billboardGlowInsideOnly: " + (atmo.billboardGlowInsideOnly ? 1 : 0) + "\n" +
                "billboardGlowColor: " + atmo.billboardGlowColor + "\n" +
                "billboardGlowIntensity: " + atmo.billboardGlowIntensity.ToString("0.###") + "\n" +
                "billboardGlowRimWidth: " + atmo.billboardGlowRimWidth.ToString("0.###") + "\n" +
                "billboardGlowFalloff: " + atmo.billboardGlowFalloff.ToString("0.###") + "\n" +
                "billboardGlowInner: " + atmo.billboardGlowInner.ToString("0.###") + "\n" +
                "billboardFlicker: " + atmo.billboardFlicker.ToString("0.###") + "\n" +
                "billboardGlowSize: " + atmo.billboardGlowSize.ToString("0.###") + "\n" +
                "nearVeilMax: " + atmo.nearVeilMax.ToString("0.###") + "\n" +
                "nearFrontMistWeight: " + atmo.nearFrontMistWeight.ToString("0.###") + "\n" +
                "nearFrontSolid: " + atmo.nearFrontSolid.ToString("0.###") + "\n" +
                "nearFrontHeightMul: " + atmo.nearFrontHeightMul.ToString("0.###");
            Debug.Log("[Room2SWeather] 전광판 · 근경 안개 값을 클립보드에 복사했습니다 (Room2SAtmosphere 컴포넌트에 같은 값을 넣으면 됩니다).");
        }
        if (GUILayout.Button("전광판 · 근경 안개 값 붙여넣기 (텍스트)"))   // [2026-12-03] 복사한 글을 그대로 다시 넣기 (플레이 중 바로 적용)
        {
            string sk; int n = TextValuePaste.Apply(atmo, GUIUtility.systemCopyBuffer, out sk);
            Debug.Log("[Room2SWeather] 전광판 · 근경 안개 값 " + n + "개를 붙여넣었습니다." + (sk.Length > 0 ? " (건너뜀: " + sk + ")" : "") + " 플레이를 끄면 사라지니, 끈 뒤 컴포넌트 우클릭 → '클립보드의 … 붙여넣기 (텍스트)' 로 저장하세요.");
        }
        GUILayout.Label("전광판 · 근경 안개 값은 날씨와 무관한 공통 값이고, 플레이를 끄면 사라집니다. 마음에 드는 값은 위 버튼으로 복사해 두세요.");
        showDepthDebug = GUILayout.Toggle(showDepthDebug, "안개 거리 진단 보기 (모델 · 안개 겹이 카메라에서 얼마나 떨어졌는지)");   // [2026-11-29] 안개 문제 찾을 때 쓰는 확인용
        if (showDepthDebug) GUILayout.Label(atmo.DebugDepthInfo);
    }
    bool showDepthDebug;

    // [2026-11-29] 안개 탭 — Room2SAtmosphere 의 안개 값(높이 · 겹 수 · 진하기 · 경계 흐림 · 무늬 등)을 플레이 중에 바로 조절.
    //   이 값은 이 방의 "기본 안개"이고 모든 날씨에 공통. 날씨 칸의 '바닥 안개 진하기 · 앞 안개 · 근경 옆 안개 · 안개 흐르는 속도'(빛·공기 탭)는 여기 값에 곱해짐.
    float fogFloorBase = float.NaN;     // 바닥 높이 슬라이더의 기준 (처음 열 때의 값 ± 8)
    static string Fv(float v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
    static string Fc(Color c) { return "{r: " + Fv(c.r) + ", g: " + Fv(c.g) + ", b: " + Fv(c.b) + ", a: " + Fv(c.a) + "}"; }

    // [2026-12-01] 밝기 탭 — Room2SBrightness 의 값을 플레이 중에 조절. 전체 → 배경 모델 → 빛 → 타일·캐릭터 → 안개 순서.
    //   날씨와 상관없는 이 방 공통 값이고, 하늘(원경 뒤)은 '전체 밝기를 하늘에도 적용' 을 끄면 영향받지 않는다
    void PanelBright()
    {
        if (bright == null) { GUILayout.Label("밝기 컴포넌트를 찾지 못했습니다."); return; }
        GUILayout.Label("── 전체 ──");
        bright.overall = Sl("전체 밝기", bright.overall, 0f, 1.5f);
        bright.affectSky = GUILayout.Toggle(bright.affectSky, "전체 밝기를 하늘(원경 뒤)에도 적용");
        GUILayout.Label("── 배경 모델 ──");
        bright.foreground = Sl("근경", bright.foreground, 0f, 1.5f);
        bright.midground = Sl("중경", bright.midground, 0f, 1.5f);
        bright.farground = Sl("원경 실루엣", bright.farground, 0f, 10f);
        GUILayout.Label("── 빛 ──");
        bright.ambientMul = Sl("환경광 (그늘)", bright.ambientMul, 0f, 3f);
        bright.keyMul = Sl("방향광 (빛 받는 면)", bright.keyMul, 0f, 3f);
        GUILayout.Label("── 타일 · 캐릭터 ──");
        bright.spriteMinMul = Sl("타일·소품 바탕 밝기", bright.spriteMinMul, 0f, 4f);
        bright.tileColor = Sl("타일맵 색 밝기", bright.tileColor, 0f, 1f);
        bright.characterMul = Sl("캐릭터 최소 밝기", bright.characterMul, 0f, 3f);
        bright.characterFollow = Sl("캐릭터가 전체 따라감", bright.characterFollow, 0f, 1f);
        GUILayout.Label("── 안개 · 공기 ──");
        bright.mistBright = Sl("바닥 안개", bright.mistBright, 0f, 3f);
        bright.veilBright = Sl("대기 안개막", bright.veilBright, 0f, 3f);
        bright.farVeilBright = Sl("원경 안개막", bright.farVeilBright, 0f, 3f);
        bright.glowBright = Sl("빛무리", bright.glowBright, 0f, 3f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("세부 값 모두 1로"))
        {
            bright.farground = bright.ambientMul = bright.keyMul = bright.spriteMinMul = bright.tileColor = bright.characterMul = 1f;
            bright.mistBright = bright.veilBright = bright.farVeilBright = bright.glowBright = 1f;
        }
        if (GUILayout.Button("밝기 값 복사 (텍스트)"))
        {
            GUIUtility.systemCopyBuffer =
                "overall: " + Fv(bright.overall) + "\naffectSky: " + (bright.affectSky ? "1" : "0") +
                "\nforeground: " + Fv(bright.foreground) + "\nmidground: " + Fv(bright.midground) + "\nfarground: " + Fv(bright.farground) +
                "\nambientMul: " + Fv(bright.ambientMul) + "\nkeyMul: " + Fv(bright.keyMul) +
                "\nspriteMinMul: " + Fv(bright.spriteMinMul) + "\ntileColor: " + Fv(bright.tileColor) +
                "\ncharacterMul: " + Fv(bright.characterMul) + "\ncharacterFollow: " + Fv(bright.characterFollow) +
                "\nmistBright: " + Fv(bright.mistBright) + "\nveilBright: " + Fv(bright.veilBright) +
                "\nfarVeilBright: " + Fv(bright.farVeilBright) + "\nglowBright: " + Fv(bright.glowBright);
            Debug.Log("[Room2SWeather] 밝기 값을 클립보드에 복사했습니다 (Room2S Brightness 컴포넌트에 같은 값을 넣으면 됩니다).");
        }
        if (GUILayout.Button("밝기 값 붙여넣기"))   // [2026-12-03] 복사한 글을 그대로 다시 넣기 (플레이 중 바로 적용)
        {
            string sk; int n = TextValuePaste.Apply(bright, GUIUtility.systemCopyBuffer, out sk);
            Debug.Log("[Room2SWeather] 밝기 값 " + n + "개를 붙여넣었습니다." + (sk.Length > 0 ? " (건너뜀: " + sk + ")" : "") + " 플레이를 끄면 사라지니, 끈 뒤 컴포넌트 우클릭 → '클립보드의 … 붙여넣기 (텍스트)' 로 저장하세요.");
        }
        GUILayout.EndHorizontal();
        GUILayout.Label(addedBright
            ? "이 방 프리팹에는 Room2S Brightness 컴포넌트가 없어 임시 값으로 조절 중입니다 (플레이를 끄면 사라짐)."
            : "플레이를 끄면 여기서 바꾼 값은 사라집니다. 마음에 드는 값은 프리팹의 Room2S Brightness 컴포넌트에 같은 숫자로 적어 주세요.");
    }

    void PanelFog()
    {
        if (atmo == null) { GUILayout.Label("이 방에 Room2SAtmosphere 가 없어 안개 값을 조절할 수 없습니다."); return; }
        if (float.IsNaN(fogFloorBase)) fogFloorBase = atmo.mistFloorY;

        GUILayout.Label("── 바닥 안개 전체 (모든 안개 겹에 같이 적용) ──");
        atmo.mistEnabled = GUILayout.Toggle(atmo.mistEnabled, "안개 켜기");
        atmo.mistIntensity = Sl("진하기", atmo.mistIntensity, 0f, 3f);
        atmo.mistColor = Cl("안개 색", atmo.mistColor);
        atmo.mistHeight = Sl("안개 높이", atmo.mistHeight, 0.3f, 12f);
        atmo.mistFloorY = Sl("바닥 높이(월드 y)", atmo.mistFloorY, fogFloorBase - 8f, fogFloorBase + 8f);
        atmo.mistFalloff = Sl("위로 옅어지는 정도", atmo.mistFalloff, 0.3f, 4f);
        atmo.mistEdgeSoftAll = Sl("층 경계 흐림", atmo.mistEdgeSoftAll, 0f, 1f);
        atmo.mistWispiness = Sl("구름 같은 정도", atmo.mistWispiness, 0f, 1f);
        atmo.mistScale = Sl("무늬 크기(클수록 잘게)", atmo.mistScale, 0.1f, 3f);
        atmo.mistSpeed = Sl("흐르는 속도", atmo.mistSpeed, -1f, 1.5f);

        GUILayout.Label("── 안개 겹 (카메라 가까운 것부터) ──");
        atmo.mistFrontOfPlayer = Sl("캐릭터 앞 진하기", atmo.mistFrontOfPlayer, 0f, 2f);
        atmo.frontFogHeight = Sl("캐릭터 앞 높이", atmo.frontFogHeight, 0f, 6f);
        atmo.mistBehindPlayer = Sl("타일맵 뒤 진하기", atmo.mistBehindPlayer, 0f, 2f);
        atmo.midLayers = Mathf.RoundToInt(Sl("사이 겹 수", atmo.midLayers, 0f, 6f));
        atmo.midWeight = Sl("사이 겹 진하기", atmo.midWeight, 0f, 2f);
        atmo.nearMistEnabled = GUILayout.Toggle(atmo.nearMistEnabled, "근경 옆 · 앞 안개 켜기");
        atmo.nearMistWeight = Sl("근경 옆 진하기", atmo.nearMistWeight, 0f, 2f);
        atmo.nearFrontMistWeight = Sl("근경 앞 진하기", atmo.nearFrontMistWeight, 0f, 2f);
        atmo.nearFrontSolid = Sl("근경 앞 꽉 채움", atmo.nearFrontSolid, 0f, 1f);
        atmo.nearFrontHeightMul = Sl("근경 앞 높이 배율", atmo.nearFrontHeightMul, 0.2f, 1.5f);
        atmo.mistBackLayers = Mathf.RoundToInt(Sl("먼 안개 겹 수", atmo.mistBackLayers, 0f, 5f));
        atmo.mistBackWeight = Sl("먼 안개 진하기", atmo.mistBackWeight, 0f, 2f);
        atmo.mistBackHeight = Sl("먼 안개 높이 배율", atmo.mistBackHeight, 0.1f, 3f);

        GUILayout.Label("── 높이 올라갔을 때 (안개 바다) ──");
        atmo.mistHighHeight = Sl("올라갔을 때 두께", atmo.mistHighHeight, 1f, 6f);
        atmo.mistHighWeight = Sl("올라갔을 때 진하기", atmo.mistHighWeight, 1f, 4f);

        GUILayout.Label("── 공기 · 하늘 안개막 ──");
        atmo.hazeDensity = Sl("공기 안개 밀도", atmo.hazeDensity, 0f, 1f);
        atmo.veilEnabled = GUILayout.Toggle(atmo.veilEnabled, "대기 안개막 켜기");
        atmo.veilAmount = Sl("대기 안개막 진하기", atmo.veilAmount, 0f, 1f);
        atmo.veilBottomBias = Sl("아래쪽 더 진하게", atmo.veilBottomBias, 0f, 1f);
        atmo.farVeilEnabled = GUILayout.Toggle(atmo.farVeilEnabled, "원경 안개막 켜기");
        atmo.farVeilAmount = Sl("원경 안개막 진하기", atmo.farVeilAmount, 0f, 1f);
        atmo.nearVeilEnabled = GUILayout.Toggle(atmo.nearVeilEnabled, "근경 안개막 켜기 (근경 바로 앞 화면 크기 막 — 모델이 막을 지나는 곳에 경계선이 생길 수 있음)");   // [2026-12-03]
        atmo.nearVeilMax = Sl("근경 안개막 최대 진하기", atmo.nearVeilMax, 0f, 0.6f);   // [2026-12-03]

        if (GUILayout.Button("안개 값 복사 (텍스트)"))
        {
            GUIUtility.systemCopyBuffer =
                "mistEnabled: " + (atmo.mistEnabled ? 1 : 0) + "\n" +
                "mistIntensity: " + Fv(atmo.mistIntensity) + "\n" +
                "mistColor: " + Fc(atmo.mistColor) + "\n" +
                "mistFloorY: " + Fv(atmo.mistFloorY) + "\n" +
                "mistHeight: " + Fv(atmo.mistHeight) + "\n" +
                "mistFalloff: " + Fv(atmo.mistFalloff) + "\n" +
                "mistEdgeSoftAll: " + Fv(atmo.mistEdgeSoftAll) + "\n" +
                "mistWispiness: " + Fv(atmo.mistWispiness) + "\n" +
                "mistScale: " + Fv(atmo.mistScale) + "\n" +
                "mistSpeed: " + Fv(atmo.mistSpeed) + "\n" +
                "mistFrontOfPlayer: " + Fv(atmo.mistFrontOfPlayer) + "\n" +
                "frontFogHeight: " + Fv(atmo.frontFogHeight) + "\n" +
                "mistBehindPlayer: " + Fv(atmo.mistBehindPlayer) + "\n" +
                "midLayers: " + atmo.midLayers + "\n" +
                "midWeight: " + Fv(atmo.midWeight) + "\n" +
                "nearMistEnabled: " + (atmo.nearMistEnabled ? 1 : 0) + "\n" +
                "nearMistWeight: " + Fv(atmo.nearMistWeight) + "\n" +
                "nearFrontMistWeight: " + Fv(atmo.nearFrontMistWeight) + "\n" +
                "nearFrontSolid: " + Fv(atmo.nearFrontSolid) + "\n" +
                "nearFrontHeightMul: " + Fv(atmo.nearFrontHeightMul) + "\n" +
                "mistBackLayers: " + atmo.mistBackLayers + "\n" +
                "mistBackWeight: " + Fv(atmo.mistBackWeight) + "\n" +
                "mistBackHeight: " + Fv(atmo.mistBackHeight) + "\n" +
                "mistHighHeight: " + Fv(atmo.mistHighHeight) + "\n" +
                "mistHighWeight: " + Fv(atmo.mistHighWeight) + "\n" +
                "hazeDensity: " + Fv(atmo.hazeDensity) + "\n" +
                "veilEnabled: " + (atmo.veilEnabled ? 1 : 0) + "\n" +
                "veilAmount: " + Fv(atmo.veilAmount) + "\n" +
                "veilBottomBias: " + Fv(atmo.veilBottomBias) + "\n" +
                "farVeilEnabled: " + (atmo.farVeilEnabled ? 1 : 0) + "\n" +
                "farVeilAmount: " + Fv(atmo.farVeilAmount) + "\n" +
                "nearVeilEnabled: " + (atmo.nearVeilEnabled ? 1 : 0) + "\n" +   // [2026-12-03]
                "nearVeilMax: " + Fv(atmo.nearVeilMax);
            Debug.Log("[Room2SWeather] 안개 값을 클립보드에 복사했습니다 (Room2SAtmosphere 컴포넌트에 같은 값을 넣으면 됩니다).");
        }
        if (GUILayout.Button("안개 값 붙여넣기 (텍스트)"))   // [2026-12-03] 복사한 글을 그대로 다시 넣기 (플레이 중 바로 적용)
        {
            string sk; int n = TextValuePaste.Apply(atmo, GUIUtility.systemCopyBuffer, out sk);
            Debug.Log("[Room2SWeather] 안개 값 " + n + "개를 붙여넣었습니다." + (sk.Length > 0 ? " (건너뜀: " + sk + ")" : "") + " 플레이를 끄면 사라지니, 끈 뒤 컴포넌트 우클릭 → '클립보드의 … 붙여넣기 (텍스트)' 로 저장하세요.");
        }
        GUILayout.Label("안개 값은 이 방의 기본 안개이고 모든 날씨에 공통입니다. 날씨별 배율은 '빛·공기' 탭의 '바닥 안개 진하기' 등에서 따로 조절하고, 플레이를 끄면 값이 사라지니 마음에 드는 값은 위 버튼으로 복사해 두세요.");
    }

    void PanelLight(Room2SWeatherProfile p)
    {
        p.brightness = Sl("방 밝기", p.brightness, 0.1f, 1.3f);
        p.keyLight = Sl("방향광 세기", p.keyLight, 0f, 2f);
        p.keyTint = Cl("방향광 색조", p.keyTint);
        p.skyBright = Sl("하늘 밝기", p.skyBright, 0f, 2f);
        p.veilMul = Sl("안개막 진하기", p.veilMul, 0f, 4f);
        p.glowMul = Sl("하늘 빛무리", p.glowMul, 0f, 2f);
        p.hazeMul = Sl("공기 안개 밀도", p.hazeMul, 0f, 3f);
        p.mist = Sl("바닥 안개 진하기", p.mist, 0f, 3f);
        p.mistFlow = Sl("안개 흐르는 속도", p.mistFlow, 0f, 3f);          // [2026-11-27]
        p.frontMistHeight = Sl("앞 안개 높이", p.frontMistHeight, 0.2f, 4f);
        p.frontMistMul = Sl("앞 안개 진하기", p.frontMistMul, 0f, 3f);
        p.nearMistMul = Sl("근경 옆 안개", p.nearMistMul, 0f, 3f);
        p.mistTint = Cl("공기 색조", p.mistTint);
        p.mistTintAmount = Sl("공기 색조 정도", p.mistTintAmount, 0f, 1f);
        Color st = Cl("화면 덮는 색", p.screenTint);
        p.screenTint = new Color(st.r, st.g, st.b, p.screenTint.a);
        p.screenTint.a = Sl("화면 덮는 진하기", p.screenTint.a, 0f, 0.6f);
    }

    void PanelShaft(Room2SWeatherProfile p)
    {
        // [2026-11-29] 배치한 조명: LightShafts 밖에 따로 놓인 볼륨 스폿 라이트 (예전엔 패널로 못 건드려서 혼자 세게 켜져 있었음)
        GUILayout.Label("── 배치한 조명 (LightShafts 밖 스폿 라이트) ──");
        p.placedLights = Sl("배치한 조명 세기", p.placedLights, 0f, 2f);
        int pc = atmo != null ? atmo.PlacedCount : 0;
        GUILayout.Label(pc > 0 ? (pc + "개 조절 중: " + atmo.PlacedNames) : "이 방에는 LightShafts 밖에 따로 놓인 볼륨 스폿 라이트가 없습니다. (있으면 여기서 같이 조절됨)");
        if (!lightingByWeather) GUILayout.Label("※ '날씨가 빛줄기 · 라이팅 바꾸기' 가 꺼져 있어 이 값은 적용되지 않습니다.");
        GUILayout.Label("── 구름 틈 빛줄기 ──");
        p.shafts = Sl("빛줄기 밝기", p.shafts, 0f, 2f);
        p.shaftCount = Mathf.Round(Sl("빛줄기 개수", p.shaftCount, 0f, 5f));
        p.shaftCenter = Sl("가운데 위치", p.shaftCenter, 0f, 1f);
        p.shaftSpacing = Sl("간격", p.shaftSpacing, 0.04f, 0.5f);
        p.shaftAngle = Sl("기울기(°)", p.shaftAngle, -75f, 75f);
        p.shaftWidth = Sl("굵기", p.shaftWidth, 0.3f, 2.5f);
        p.shaftLength = Sl("길이", p.shaftLength, 0.3f, 2f);
        p.shaftSoft = Sl("가장자리 부드러움", p.shaftSoft, 0f, 1f);
        p.shaftScatter = Sl("또렷함(산란)", p.shaftScatter, 0f, 4f);
        p.shaftOrigin = Sl("시작 거리", p.shaftOrigin, 40f, 200f);
        p.shaftSway = Sl("흔들림", p.shaftSway, 0f, 1f);
        p.shaftTint = Cl("빛줄기 색", p.shaftTint);
        // [2026-11-29] 가는 빛줄기 (굵은 빛줄기 사이사이로 새어 나오는 얇은 빛)
        GUILayout.Label("── 가는 빛줄기 ──");
        p.thinShaftCount = Mathf.Round(Sl("가는 빛줄기 개수", p.thinShaftCount, 0f, 5f));
        p.thinShaftWidth = Sl("가는 빛줄기 굵기", p.thinShaftWidth, 0.15f, 0.8f);
        p.thinShaftBright = Sl("가는 빛줄기 밝기", p.thinShaftBright, 0f, 3f);
        p.thinShaftSpread = Sl("가는 빛줄기 퍼짐", p.thinShaftSpread, 0.1f, 1f);
        p.thinShaftTilt = Sl("기울기 변화(°)", p.thinShaftTilt, 0f, 15f);
        GUILayout.Label("빛줄기는 '빛줄기 밝기' 가 0 보다 클 때만 나옵니다. (구름 틈은 구름 탭의 '틈 크기' · '틈 가장자리 빛')");
    }

    void PanelCloud(Room2SWeatherProfile p)
    {
        // [2026-11-30] 구름 3차: 묶음별로 나누고 모양 · 빛 · 움직임 항목을 추가
        GUILayout.Label("── 양 · 위치 ──");
        p.cloudAmount = Sl("구름 양", p.cloudAmount, 0f, 1f);
        p.cloudHeight = Sl("구름 높이", p.cloudHeight, 0f, 1f);
        p.cloudThick = Sl("구름 두께", p.cloudThick, 0.05f, 0.6f);
        p.cloudOpacity = Sl("구름 진하기", p.cloudOpacity, 0f, 1f);
        GUILayout.Label("── 모양 ──");
        p.cloudForm = Sl("뭉게구름 정도", p.cloudForm, 0f, 1f);            // 0 깔린 구름 ~ 1 뭉게구름
        p.cloudScale = Sl("덩어리 크기(작을수록 큼)", p.cloudScale, 0.5f, 6f);
        p.cloudDetail = Sl("디테일(몽글몽글)", p.cloudDetail, 0f, 1f);     // [2026-11-27]
        p.cloudSoft = Sl("경계 부드러움", p.cloudSoft, 0.05f, 0.8f);
        p.cloudWisp = Sl("가장자리 흩날림", p.cloudWisp, 0f, 1f);
        p.cloudFar = Sl("먼 구름 층", p.cloudFar, 0f, 1f);
        GUILayout.Label("── 색 · 빛 (해 방향 = 빛줄기 탭 '기울기') ──");
        p.cloudColor = Cl("구름 색", p.cloudColor);
        p.cloudShade = Sl("그늘 밝기", p.cloudShade, 0.2f, 1f);
        p.cloudContrast = Sl("명암 대비", p.cloudContrast, 0f, 1f);
        p.cloudSilver = Sl("햇빛 테두리", p.cloudSilver, 0f, 2f);
        p.cloudSunTint = Sl("햇빛 물들임", p.cloudSunTint, 0f, 1f);
        GUILayout.Label("── 움직임 ──");
        p.cloudSpeed = Sl("흐르는 속도", p.cloudSpeed, -0.3f, 0.3f);
        p.cloudMorph = Sl("모양 변화 속도", p.cloudMorph, 0f, 2f);
        GUILayout.Label("── 구름 틈 (빛줄기 자리) ──");
        p.gapWidth = Sl("틈 크기", p.gapWidth, 0.3f, 3f);
        p.cloudRim = Sl("틈 가장자리 빛", p.cloudRim, 0f, 2f);
        if (GUILayout.Button("새 구름 항목만 이 날씨 기본값으로 (모양 · 흩날림 · 먼 층 · 햇빛 · 변화 속도)"))
            Room2SWeatherProfile.CloudLookDefaults(appliedType, out p.cloudForm, out p.cloudWisp, out p.cloudFar, out p.cloudSilver, out p.cloudSunTint, out p.cloudMorph);
    }

    void PanelDust(Room2SWeatherProfile p)
    {
        // [2026-11-29] 잠근 방: 번개는 소나기 방에서만, 먼지 · 바람 줄기는 먼지바람 방에서만 보임
        if (Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Lightning))
        {
            p.lightningPerMin = Sl("번개 / 분", p.lightningPerMin, 0f, 30f);
            p.lightningPower = Sl("번개 밝기", p.lightningPower, 0f, 1.5f);
            // [2026-12-01 2차] 번개 종류
            lightningMix = GUILayout.Toggle(lightningMix, "번개 종류 섞기 (끄면 갈래 번개만)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("갈래")) TriggerLightning(0);
            if (GUILayout.Button("구름 속")) TriggerLightning(1);
            if (GUILayout.Button("연속")) TriggerLightning(2);
            if (GUILayout.Button("낙뢰")) TriggerLightning(3);
            GUILayout.EndHorizontal();
        }
        if (Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Dust))
        {
            p.dustAmount = Sl("먼지 양", p.dustAmount, 0f, 1500f);
            p.dustSize = Sl("먼지 크기", p.dustSize, 0.01f, 0.4f);
            p.dustAlpha = Sl("먼지 진하기", p.dustAlpha, 0f, 1f);
            p.dustColor = Cl("먼지 색", p.dustColor);
            p.dustTurbulence = Sl("먼지 소용돌이", p.dustTurbulence, 0f, 4f);
            p.streak = Sl("바람 줄기 수", p.streak, 0f, 300f);
            p.streakAlpha = Sl("바람 줄기 진하기", p.streakAlpha, 0f, 0.6f);
        }
    }

    // [2026-11-29] 잠근 방에서 보이는 탭 (0 공통 · 1 비·바람 · 2 물·젖음 · 3 빛·공기 · 4 빛줄기 · 5 구름 · 6 먼지·번개 · 7 전광판·질감 · 8 안개)
    bool TabVisible(int tab)
    {
        if (roomLock == Room2SWeatherLock.None) return true;
        switch (tab)
        {
            case 1: return Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Rain);
            case 2: return Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Splash) || Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Wet);
            case 6: return Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Lightning) || Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Dust);
        }
        return true;
    }

    readonly List<int> visTabIds = new List<int>();
    readonly List<string> visTabNames = new List<string>();

    void OnGUI_Removed()   // [2026-12-03] 조절 창 제거 — 이름을 바꿔 유니티가 더는 부르지 않음
    {
        if (!Application.isPlaying || root == null) return;
        if (!Application.isEditor && !Debug.isDebugBuild) return;

        float sc = Mathf.Clamp(panelScale * Screen.height / 1080f, 0.7f, 2.5f);
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));

        if (!panelOpen)
        {
            if (showPanel && GUI.Button(new Rect(8f, 8f, 92f, 24f), "날씨 ▶ " + panelToggleKey)) panelOpen = true;   // [2026-11-29]
            GUI.matrix = old;
            return;
        }

        float h = Mathf.Min(Screen.height / sc - 16f, 760f);
        Rect r = new Rect(8f, 8f, 440f, h);   // [2026-11-29] 탭이 9개가 되어 392 → 440 으로 넓힘
        GUI.Box(r, "날씨 (" + TypeNames[(int)appliedType] + ")   " + panelToggleKey + " = 닫기");   // [2026-11-29]
        GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 26f, r.width - 16f, r.height - 32f));

        if (roomLock == Room2SWeatherLock.None)
        {
            GUILayout.BeginHorizontal();
            for (int i = 0; i < TypeNames.Length; i++)
            {
                Room2SWeatherType t = (Room2SWeatherType)i;
                if (GUILayout.Toggle(appliedType == t, TypeNames[i], "Button") && appliedType != t) SetWeather(t);
            }
            GUILayout.EndHorizontal();
            transitionTime = Sl("전환 시간(초)", transitionTime, 0f, 20f);
        }
        else
        {
            GUILayout.Label("이 방은 '" + TypeNames[(int)appliedType] + "' 전용(잠금) — 다른 날씨 항목은 숨겨져 있습니다.");   // [2026-11-29]
        }
        // [2026-11-29] 보이는 탭만 모아서 그림 (잠근 방은 그 날씨에 필요 없는 탭이 빠짐)
        visTabIds.Clear(); visTabNames.Clear();
        for (int i = 0; i < TabNames.Length; i++) if (TabVisible(i)) { visTabIds.Add(i); visTabNames.Add(TabNames[i]); }
        int vi = visTabIds.IndexOf(panelTab);
        if (vi < 0) vi = 0;
        vi = GUILayout.SelectionGrid(vi, visTabNames.ToArray(), 5);   // [2026-11-29] 한 줄에 5개 (4 → 5)
        panelTab = visTabIds[vi];

        panelScroll = GUILayout.BeginScrollView(panelScroll, GUILayout.ExpandHeight(true));
        Room2SWeatherProfile p = ProfileOf(appliedType);
        switch (panelTab)
        {
            case 0: PanelCommon(p); break;
            case 1: PanelRain(p); break;
            case 2: PanelWet(p); break;
            case 3: PanelLight(p); break;
            case 4: PanelShaft(p); break;
            case 5: PanelCloud(p); break;
            case 6: PanelDust(p); break;
            case 7: PanelBoard(p); break;    // [2026-11-29]
            case 8: PanelFog(); break;       // [2026-11-29] 안개 탭
            default: PanelBright(); break;   // [2026-12-01] 밝기 탭
        }
        GUILayout.EndScrollView();

        GUILayout.BeginHorizontal();
        if (Room2SWeatherLockInfo.Allows(roomLock, Room2SWeatherLockInfo.Group.Lightning) && GUILayout.Button("번개 한 번")) TriggerLightning();   // [2026-11-29]
        if (GUILayout.Button("기본값으로")) ResetCurrentToPreset();
        if (GUILayout.Button("값 복사(JSON)"))
        {
            GUIUtility.systemCopyBuffer = JsonUtility.ToJson(p, true);
            Debug.Log("[Room2SWeather] 현재 날씨 값 JSON 을 클립보드에 복사했습니다.");
        }
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
        GUI.matrix = old;
    }
}
