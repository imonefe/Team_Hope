using UnityEngine;

/// <summary>날씨 종류</summary>
public enum Room2SWeatherType
{
    [InspectorName("맑음")] Clear = 0,
    [InspectorName("이슬비 (잔잔)")] Drizzle = 1,
    [InspectorName("소나기 + 강풍")] Storm = 2,
    [InspectorName("먼지 바람")] DustWind = 3,
    [InspectorName("사용자 정의")] Custom = 4,
}

/// <summary>방에 들어올 때 날씨를 정하는 방법</summary>
public enum Room2SWeatherStart
{
    [InspectorName("고정 (위 '현재 날씨')")] Fixed = 0,
    [InspectorName("가중치 랜덤 (방마다 다르게)")] RandomWeighted = 1,
}

/// <summary>
/// [2026-11-27] 날씨 하나의 세부 값 묶음. Room2SWeather 의 "날씨별 세부 값" 칸에서 날씨마다 따로 조절한다.
/// 날씨를 바꿀 때는 이 값들이 서서히 섞이면서 넘어간다. 플레이 중에 값을 움직이면 바로 보인다.
/// </summary>
[System.Serializable]
public class Room2SWeatherProfile
{
    // ───────────────────────────────────────────── 비
    [Header("비 (빗줄기)")]
    [KoLabel("비 양 (화면에 보이는 빗줄기 수)", "화면에 동시에 보이는 빗줄기 수(대략). 이슬비 ≈ 220, 소나기 ≈ 700. 0 = 비 없음", 0f, 2000f)] public float rainAmount = 0f;
    [KoLabel("비 속도", "빗방울 떨어지는 속도 (월드 단위/초). 빠를수록 빗줄기가 길고 곧게 보임", 4f, 60f)] public float rainSpeed = 16f;
    [KoLabel("빗줄기 굵기", "빗줄기 굵기 (월드 단위)", 0.004f, 0.08f)] public float rainWidth = 0.02f;
    [KoLabel("빗줄기 길이", "빗줄기 꼬리 길이 배율 (1 = 기본, 클수록 긴 줄)", 0.2f, 3f)] public float rainLength = 1f;
    [KoLabel("비 진하기", "빗줄기 진하기 (0 = 투명, 1 = 또렷)", 0f, 1f)] public float rainAlpha = 0.3f;
    [KoLabel("앞쪽 굵은 비 비율", "화면 앞쪽(캐릭터 앞)을 지나가는 굵고 흐린 빗줄기의 비율. 크면 입체감 · 박진감이 생기지만 시야를 가림", 0f, 0.6f)] public float nearRain = 0.1f;

    // ───────────────────────────────────────────── 바람
    [Header("바람")]
    [KoLabel("바람 (+ 오른쪽 / - 왼쪽)", "바람의 가로 속도 (월드 단위/초). + 는 오른쪽, - 는 왼쪽으로 불어감. 비는 이 방향으로 기울고, 먼지도 이 방향으로 흐름", -20f, 20f)] public float windX = 0f;
    [KoLabel("돌풍 세기", "돌풍 세기 (0 = 일정한 바람, 1 = 세었다 약했다 크게 흔들림)", 0f, 1f)] public float gust = 0f;
    [KoLabel("돌풍 빠르기", "돌풍이 오가는 빠르기", 0.05f, 3f)] public float gustSpeed = 0.5f;

    // ───────────────────────────────────────────── 물방울 튐
    [Header("바닥 · 발판에서 튀는 물방울")]
    [KoLabel("바닥 물방울 튐", "타일맵 윗면에 떨어진 빗방울이 튀는 양 (0 = 없음, 1 = 아주 많이)", 0f, 1f)] public float splash = 0f;
    [KoLabel("튐 크기", "튀는 물방울의 크기와 퍼지는 폭", 0.3f, 3f)] public float splashSize = 1f;
    [KoLabel("튐 높이", "튀어 오르는 높이", 0.2f, 3f)] public float splashHeight = 1f;
    // [2026-12-01] -1 = 미정 (예전 프리팹 호환 — ResolveNew 가 날씨별 기본값으로 채움)
    [KoLabel("튐 높이 들쭉날쭉", "빗방울마다 튀는 높이 · 퍼짐 · 물방울 크기가 제각각인 정도. 0 = 예전처럼 모두 비슷하게, 1 = 대부분 낮게 튀고 가끔 굵은 빗방울이 높이 튐 ('튐 높이' 는 평균 높이)", 0f, 1f)] public float splashVariety = -1f;
    [KoLabel("바닥 물결", "바닥에 번지는 물결(파문) 양", 0f, 1f)] public float ripple = 0f;
    [KoLabel("뚝뚝 떨어지는 물방울", "발판 · 천장 아랫면에서 뚝뚝 떨어지는 물방울 양", 0f, 1f)] public float drip = 0f;
    // [2026-11-29] 새 값: 아래 두 칸은 -1 = "아직 정해지지 않음" 표시 — 예전에 저장된 프리팹에는 이 칸이 없어서, 날씨 시스템이 켜질 때 날씨별 기본값으로 채움 (Room2SWeatherProfile.ResolveNew)
    [KoLabel("물보라 (물안개)", "빗방울이 바닥에 부딪혀 피어오르는 뽀얀 물보라 · 바닥에 낮게 깔리는 물안개 양 (0 = 없음, 1 = 자욱)", 0f, 1f)] public float spray = -1f;

    // ───────────────────────────────────────────── 젖음
    [Header("젖은 느낌 (모델링 · 타일)")]
    [KoLabel("젖음 정도", "젖은 정도 (0 = 마른 상태, 1 = 흠뻑). 3D 구조물(근경 · 중경)은 어두워지고 반질반질해지며, 타일맵은 푸르게 어두워지고 윗면에 물빛 반사가 생김", 0f, 1f)] public float wetness = 0f;
    [KoLabel("젖었을 때 3D 어둡기", "흠뻑 젖었을 때 3D 구조물 밝기 배율 (작을수록 더 어둡게)", 0.3f, 1f)] public float wetDarken = 0.7f;
    [KoLabel("젖었을 때 3D 번들거림", "흠뻑 젖었을 때 3D 구조물의 매끈함(Smoothness). 클수록 빛이 번들거림 (재질이 Smoothness 를 지원할 때만)", 0f, 1f)] public float wetGloss = 0.85f;
    [KoLabel("타일 젖은 색", "흠뻑 젖었을 때 타일맵에 곱해지는 색 (푸르스름하게 어둡게)")] public Color tileWetTint = new Color(0.7f, 0.76f, 0.86f, 1f);
    [KoLabel("타일 윗면 물빛 반사", "타일 윗면에 생기는 물빛 반사(하이라이트) 세기", 0f, 1f)] public float sheen = 0f;
    // [2026-12-01] '젖은 바닥 반짝임'(wetGlint) 은 없앰 — 예전 프리팹에 남아 있는 값은 무시된다. 아래 두 칸이 새로 생김 (-1 = 미정)
    [KoLabel("타일 젖은 얼룩", "비를 맞는 타일 윗면이 얼룩지며 어둡게 젖어 드는 정도. 비가 오면 점점이 젖다가 번져서 이어지고, 옆면으로 물 자국이 흘러내림. 지붕 밑은 덜 젖음. 0 = 없음", 0f, 1f)] public float tileSoak = -1f;
    [KoLabel("물웅덩이 양", "타일 윗면 군데군데 생기는 얕은 물웅덩이의 양 · 크기. 비가 오면 서서히 차오르고 그치면 천천히 마름. 0 = 없음, 1 = 많이. 기본은 이슬비에서만 켜짐 (소나기는 0)", 0f, 1f)] public float puddle = -1f;
    [KoLabel("질감 순화", "★ 근경 · 중경 3D 모델의 질감(노멀 · 오클루전 · 반짝임)이 쨍하게 도드라지는 것을 누그러뜨림. 0 = 모델 원래 질감 그대로, 1 = 최대. 맑은 날 모델링이 너무 적나라하게 보일 때 올리면 됨 (근경 안개막 · 재질 값 조절)", 0f, 1f)] public float texSoften = -1f;

    // ───────────────────────────────────────────── 공기 · 빛
    [Header("공기 · 빛 (Room2SBrightness 를 통해 방 전체에 곱해짐)")]
    [KoLabel("방 밝기", "방 전체 밝기 배율 (1 = 그대로, 0.55 = 비 오는 어두운 하늘). 환경광 · 방향광 · 안개 · 하늘이 함께 어두워짐", 0.1f, 1.3f)] public float brightness = 1f;
    [KoLabel("빛줄기 밝기 배율", "구름 틈새 빛줄기의 밝기 배율 (0 = 안 나옴 — 구름 틈도 닫힘). 맑음 = 1, 나머지 날씨 = 0 이 기본. 아래 '빛줄기' 항목들로 모양을 조절", 0f, 2f)] public float shafts = 1f;   // [2026-11-27] 설명 변경
    // [2026-11-29] 배치한 조명: 빛줄기 목록(LightShafts) 밖에 따로 놓인 볼륨 스폿 라이트도 패널에서 조절. -1 = 아직 정해지지 않음 (예전 프리팹 호환 — ResolveNew 가 날씨별 기본값으로 채움)
    [KoLabel("배치한 조명 세기", "★ 빛줄기 목록(LightShafts) 밖에 따로 배치해 둔 볼륨 스폿 라이트(예: 방 루트에 놓인 Shaft)의 세기 배율. 1 = 배치한 원래 세기, 0 = 꺼짐. 맑음 기본 0.7 (조금 약하게), 나머지 날씨 기본 0", 0f, 2f)] public float placedLights = -1f;
    [KoLabel("안개 진하기 배율", "바닥 안개 진하기 배율 (비 · 먼지 낀 날은 키우면 자욱해짐)", 0f, 3f)] public float mist = 1f;
    [KoLabel("공기 색조 (안개·하늘)", "공기 색조 — 안개 · 안개막 · 하늘이 이 색 쪽으로 물듦 (밝기는 그대로, 색만 바뀜). 비: 청회색, 먼지: 황토색")] public Color mistTint = new Color(0.7f, 0.75f, 0.8f, 1f);
    [KoLabel("공기 색조 정도", "위 색조로 물드는 정도 (0 = 원래 색 그대로)", 0f, 1f)] public float mistTintAmount = 0f;
    [KoLabel("화면 덮는 색 (A=진하기)", "화면 전체에 얇게 덮는 색 (RGB = 색, A = 진하기). 비: 푸른 회색, 먼지: 누런 빛")] public Color screenTint = new Color(0.5f, 0.6f, 0.7f, 0f);
    // [2026-11-27] 안개 세부 (흐름 속도 · 앞 안개 · 근경 옆 안개)
    [KoLabel("안개 흐르는 속도", "안개가 흘러가는 속도 배율 (1 = 기본, 0 = 멈춤). 바람 세기와 상관없이 이 값 그대로 — 소나기는 낮게", 0f, 3f)] public float mistFlow = 1f;
    [KoLabel("앞 안개 높이", "캐릭터 앞(타일맵 앞)을 지나는 안개의 높이 (월드 단위, 캐릭터 키 ≈ 2.5). 1 = 발목~무릎, 2.5 = 캐릭터 키만큼", 0.2f, 4f)] public float frontMistHeight = 1.1f;
    [KoLabel("앞 안개 진하기 배율", "캐릭터 앞(타일맵 앞)을 지나는 안개 진하기 배율", 0f, 3f)] public float frontMistMul = 1f;
    [KoLabel("근경 옆 안개 진하기 배율", "근경 모델(철골 · 파이프 · 계단) 바로 옆에 깔리는 안개 진하기 배율 (0 = 없음)", 0f, 3f)] public float nearMistMul = 1f;

    // ───────────────────────────────────────────── 번개
    [Header("번개")]
    [KoLabel("번개 횟수 (분당)", "1분에 번개가 치는 횟수 (0 = 없음)", 0f, 30f)] public float lightningPerMin = 0f;
    [KoLabel("번개 밝기", "번개 밝기 (화면이 번쩍이는 세기)", 0f, 1.5f)] public float lightningPower = 0.8f;

    // ───────────────────────────────────────────── 먼지
    [Header("먼지 입자 · 바람 줄기")]
    [KoLabel("먼지 양 (화면에 보이는 수)", "화면에 동시에 떠 있는 먼지 입자 수(대략). 0 = 없음", 0f, 1500f)] public float dustAmount = 0f;
    [KoLabel("먼지 크기", "먼지 입자 크기", 0.01f, 0.4f)] public float dustSize = 0.06f;
    [KoLabel("먼지 진하기", "먼지 입자 진하기", 0f, 1f)] public float dustAlpha = 0.5f;
    [KoLabel("먼지 색", "먼지 색")] public Color dustColor = new Color(0.85f, 0.78f, 0.62f, 1f);
    [KoLabel("먼지 소용돌이", "먼지가 소용돌이치듯 흔들리는 정도", 0f, 4f)] public float dustTurbulence = 1f;
    [KoLabel("바람 줄기 수", "화면에 동시에 보이는 바람 줄기(가늘고 빠른 가로 선) 수. 강풍 · 모래바람 느낌", 0f, 300f)] public float streak = 0f;
    [KoLabel("바람 줄기 진하기", "바람 줄기 진하기", 0f, 0.6f)] public float streakAlpha = 0.12f;

    // ───────────────────────────────────────────── [2026-11-27] 하늘 · 라이팅 (날씨마다 방의 빛이 달라지는 부분)
    [Header("하늘 · 라이팅 (Room2SAtmosphere 의 값에 곱해짐 — 1 = 그대로)")]
    [KoLabel("방향광 세기 배율", "입체감 방향광(Key Light) 세기 배율. 맑음 = 1 (해가 비치는 느낌), 흐림 = 낮게 (그림자 없이 평평하게), 폭풍 = 거의 0", 0f, 2f)] public float keyLight = 1f;
    [KoLabel("방향광 색조", "방향광 색에 곱해지는 색. 맑음: 따뜻하게, 흐림: 회청색으로 차갑게 (흰색 = 그대로)")] public Color keyTint = Color.white;
    [KoLabel("하늘 밝기 배율", "하늘 그림의 밝기 배율. 흐릴수록 낮게", 0f, 2f)] public float skyBright = 1f;
    [KoLabel("안개막 진하기 배율", "먼 배경을 덮는 안개막(회녹색 막)의 진하기 배율. 클수록 전체적으로 뿌옇고 흐려짐", 0f, 4f)] public float veilMul = 1f;
    [KoLabel("하늘 빛무리 배율", "오른쪽 위 따뜻한 빛무리(해가 있는 쪽 번짐) 배율. 흐리면 0 에 가깝게", 0f, 2f)] public float glowMul = 1f;
    [KoLabel("공기 안개 밀도 배율", "빛줄기가 비치는 공기 안개(Volumetric)의 밀도 배율. 클수록 빛줄기가 또렷하지만 화면이 뿌옇고 어두워짐", 0f, 3f)] public float hazeMul = 1f;

    // ───────────────────────────────────────────── [2026-11-27] 빛줄기 (구름 틈새에서 새어 나오는 빛 — 위의 "빛줄기 배율"이 0 이면 안 나옴)
    [Header("빛줄기 (맑음에서만 켜짐 — '공기 · 빛' 의 빛줄기 배율 = 밝기)")]
    [KoLabel("빛줄기 개수", "구름 틈새에서 새어 나오는 빛줄기 개수 (최대 5)", 0f, 5f)] public float shaftCount = 3f;
    [KoLabel("빛줄기 가운데 위치", "빛줄기들이 나오는 구름 틈의 가운데 가로 위치 (화면 기준 0 = 왼쪽 끝, 1 = 오른쪽 끝)", 0f, 1f)] public float shaftCenter = 0.52f;
    [KoLabel("빛줄기 간격", "빛줄기 사이 간격 (화면 가로 기준 비율)", 0.04f, 0.5f)] public float shaftSpacing = 0.2f;
    [KoLabel("빛줄기 기울기 (°)", "빛줄기가 기울어진 정도. 0 = 곧게 아래로, + = 왼쪽 아래로 비스듬히, - = 오른쪽 아래로", -75f, 75f)] public float shaftAngle = 38f;
    [KoLabel("빛줄기 굵기 배율", "빛줄기 굵기 배율 (퍼지는 각도). 구름 틈의 크기도 같이 맞춰짐", 0.3f, 2.5f)] public float shaftWidth = 0.5f;
    [KoLabel("빛줄기 길이 배율", "빛줄기가 뻗는 길이 배율", 0.3f, 2f)] public float shaftLength = 1f;
    [KoLabel("빛줄기 가장자리 부드러움", "빛줄기 가장자리 부드러움 (0 = 칼로 자른 듯, 1 = 아주 흐릿)", 0f, 1f)] public float shaftSoft = 0.4f;
    [KoLabel("빛줄기 또렷함", "공기 중 안개에 빛이 비치는 정도(Scattering 배율). 클수록 빛줄기가 뚜렷", 0f, 4f)] public float shaftScatter = 1f;
    [KoLabel("빛줄기 색", "빛줄기 색 (프리팹의 빛 색에 곱해짐)")] public Color shaftTint = new Color(1f, 0.97f, 0.89f, 1f);
    [KoLabel("빛줄기 흔들림", "구름이 흘러가며 틈 · 빛줄기가 천천히 좌우로 흔들리는 정도 (0 = 고정)", 0f, 1f)] public float shaftSway = 0.3f;
    [KoLabel("빛줄기 시작 거리", "빛이 구름 틈에서 얼마나 먼 곳에서 오는지 (월드 단위). 가까울수록 틈 근처가 환하고 틈이 작아지며, 멀수록 고르고 굵은 빛줄기", 40f, 200f)] public float shaftOrigin = 90f;

    // ───────────────────────────────────────────── [2026-11-29] 가는 빛줄기 (굵은 빛줄기 사이로 새어 나오는 가느다란 빛들)
    [Header("가는 빛줄기 (굵은 빛줄기 사이로 새어 나오는 가느다란 빛들 — 위의 '빛줄기 밝기' 가 0 보다 클 때만 나옴)")]
    [KoLabel("가는 빛줄기 개수", "굵은 빛줄기 사이사이로 가늘고 약하게 새어 나오는 빛줄기 개수 (최대 5, 0 = 없음). 구름에도 작은 틈이 같이 생김", 0f, 5f)] public float thinShaftCount = 0f;
    [KoLabel("가는 빛줄기 굵기", "굵은 빛줄기 대비 굵기 배율 (작을수록 더 가느다람. 약 0.3 아래로는 더 가늘어지지 않음 — Spot Angle 최소 2°)", 0.15f, 0.8f)] public float thinShaftWidth = 0.3f;
    [KoLabel("가는 빛줄기 밝기", "가는 빛줄기 밝기 (굵은 빛줄기 한가운데 밝기 대비 배율. 가늘수록 어두워지는 것은 자동으로 보정됨)", 0f, 3f)] public float thinShaftBright = 0.6f;
    [KoLabel("가는 빛줄기 퍼짐", "가는 빛줄기들이 흩어져 있는 가로 범위 (화면 가로 대비 비율, '빛줄기 가운데 위치' 를 중심으로)", 0.1f, 1f)] public float thinShaftSpread = 0.7f;
    [KoLabel("가는 빛줄기 기울기 변화", "가는 빛줄기마다 기울기를 굵은 것과 다르게 흩뜨리는 정도 (°). 0 이면 모두 나란히", 0f, 15f)] public float thinShaftTilt = 5f;

    // ───────────────────────────────────────────── [2026-11-27] 구름 (화면 위쪽)
    [Header("구름 (화면 위쪽 — 먼지 바람은 0)")]
    [KoLabel("구름 양", "구름 양 (0 = 없음, 0.3 = 조금, 1 = 하늘이 구름으로 꽉 참)", 0f, 1f)] public float cloudAmount = 0f;
    [KoLabel("구름 높이", "구름 높이 (화면 기준). 0 = 낮게 깔려 화면 중간까지 내려옴, 1 = 아주 높아서 화면 밖", 0f, 1f)] public float cloudHeight = 0.5f;
    [KoLabel("구름 두께", "구름 띠의 세로 두께 (화면 높이 기준). 클수록 아래쪽 경계가 길게 흐려지며 두꺼운 구름", 0.05f, 0.6f)] public float cloudThick = 0.28f;
    [KoLabel("구름 진하기", "구름 진하기 (0 = 투명, 1 = 또렷)", 0f, 1f)] public float cloudOpacity = 0.9f;
    [KoLabel("구름 색 (밝은 쪽)", "구름의 밝은 쪽 색. 맑음: 따뜻한 회백색, 흐림: 회색, 폭풍: 짙은 청회색")] public Color cloudColor = new Color(0.62f, 0.62f, 0.6f, 1f);
    [KoLabel("구름 그늘 밝기", "구름의 그늘진 쪽 밝기 (밝은 쪽 대비 배율). 작을수록 입체감이 강하고 어두움", 0.2f, 1f)] public float cloudShade = 0.62f;
    [KoLabel("구름 흐르는 속도", "구름이 흘러가는 속도 (+ 오른쪽 / - 왼쪽)", -0.3f, 0.3f)] public float cloudSpeed = 0.02f;
    [KoLabel("구름 덩어리 크기", "구름 무늬의 촘촘함. 작을수록 큼직한 덩어리, 클수록 잘게 갈라짐", 0.5f, 6f)] public float cloudScale = 2.2f;
    [KoLabel("구름 경계 부드러움", "구름 가장자리 부드러움 (작으면 또렷, 크면 안개처럼 번짐)", 0.05f, 0.8f)] public float cloudSoft = 0.3f;
    [KoLabel("구름 틈 크기 배율", "빛줄기가 나오는 구름 틈의 크기 배율 (1 = 빛줄기 굵기에 맞춤)", 0.3f, 3f)] public float gapWidth = 1.5f;
    [KoLabel("틈 가장자리 빛", "구름 틈 가장자리가 따뜻하게 빛나는 정도", 0f, 2f)] public float cloudRim = 0.35f;
    [KoLabel("구름 디테일", "구름 무늬의 자잘함. 0 = 매끈한 덩어리, 1 = 몽글몽글 솜뭉치처럼 잘게 갈라지고 윤곽이 또렷", 0f, 1f)] public float cloudDetail = 0.7f;   // [2026-11-27]
    [KoLabel("구름 명암 대비", "구름 안쪽의 입체감(밝은 윗면 · 어두운 아랫면) 정도. 0 = 평평, 1 = 아주 입체적", 0f, 1f)] public float cloudContrast = 0.6f;   // [2026-11-27]
    // [2026-11-30] 구름 3차 (진짜 구름처럼): 아래 6칸은 -1 = "아직 정해지지 않음" — 예전에 저장된 프리팹에는 이 칸이 없어서 ResolveNew 가 날씨별 기본값으로 채움
    [KoLabel("뭉게구름 정도", "구름 모양. 0 = 하늘에 넓게 깔린 구름(흐린 날), 1 = 바닥은 평평하고 위는 봉긋하게 솟은 뭉게구름이 띄엄띄엄 (맑은 날)", 0f, 1f)] public float cloudForm = -1f;
    [KoLabel("구름 가장자리 흩날림", "구름 가장자리가 실오라기처럼 풀려 흩날리는 정도. 0 = 매끈한 윤곽, 1 = 많이 풀림", 0f, 1f)] public float cloudWisp = -1f;
    [KoLabel("먼 구름 층", "앞 구름 뒤에 깔리는 더 작고 흐린 먼 구름의 진하기 (깊이감). 0 = 없음 (가장 가벼움)", 0f, 1f)] public float cloudFar = -1f;
    [KoLabel("구름 햇빛 테두리", "해 쪽 얇은 가장자리가 빛이 비쳐 은빛으로 빛나는 정도. 맑은 날은 크게, 흐린 날은 작게", 0f, 2f)] public float cloudSilver = -1f;
    [KoLabel("구름 햇빛 물들임", "구름의 밝은 면이 햇빛 색('빛줄기 색')으로 물드는 정도. 0 = 구름 색 그대로", 0f, 1f)] public float cloudSunTint = -1f;
    [KoLabel("구름 모양 변화 속도", "구름이 흘러가면서 모양이 피어오르듯 천천히 바뀌는 빠르기. 0 = 모양 고정 (흘러가기만 함)", 0f, 2f)] public float cloudMorph = -1f;

    // ───────────────────────────────────────────── 도구
    public void CopyFrom(Room2SWeatherProfile o) { Blend(o, o, 0f, this); }

    static float F(float a, float b, float t) { return a + (b - a) * t; }

    /// <summary>a 와 b 를 t(0~1) 만큼 섞어 dst 에 쓴다 (새 객체를 만들지 않음)</summary>
    public static void Blend(Room2SWeatherProfile a, Room2SWeatherProfile b, float t, Room2SWeatherProfile d)
    {
        d.rainAmount = F(a.rainAmount, b.rainAmount, t);
        d.rainSpeed = F(a.rainSpeed, b.rainSpeed, t);
        d.rainWidth = F(a.rainWidth, b.rainWidth, t);
        d.rainLength = F(a.rainLength, b.rainLength, t);
        d.rainAlpha = F(a.rainAlpha, b.rainAlpha, t);
        d.nearRain = F(a.nearRain, b.nearRain, t);
        d.windX = F(a.windX, b.windX, t);
        d.gust = F(a.gust, b.gust, t);
        d.gustSpeed = F(a.gustSpeed, b.gustSpeed, t);
        d.splash = F(a.splash, b.splash, t);
        d.splashSize = F(a.splashSize, b.splashSize, t);
        d.splashHeight = F(a.splashHeight, b.splashHeight, t);
        d.ripple = F(a.ripple, b.ripple, t);
        d.drip = F(a.drip, b.drip, t);
        d.wetness = F(a.wetness, b.wetness, t);
        d.wetDarken = F(a.wetDarken, b.wetDarken, t);
        d.wetGloss = F(a.wetGloss, b.wetGloss, t);
        d.tileWetTint = Color.Lerp(a.tileWetTint, b.tileWetTint, t);
        d.sheen = F(a.sheen, b.sheen, t);
        d.brightness = F(a.brightness, b.brightness, t);
        d.shafts = F(a.shafts, b.shafts, t);
        d.mist = F(a.mist, b.mist, t);
        d.mistTint = Color.Lerp(a.mistTint, b.mistTint, t);
        d.mistTintAmount = F(a.mistTintAmount, b.mistTintAmount, t);
        d.screenTint = Color.Lerp(a.screenTint, b.screenTint, t);
        d.lightningPerMin = F(a.lightningPerMin, b.lightningPerMin, t);
        d.lightningPower = F(a.lightningPower, b.lightningPower, t);
        d.dustAmount = F(a.dustAmount, b.dustAmount, t);
        d.dustSize = F(a.dustSize, b.dustSize, t);
        d.dustAlpha = F(a.dustAlpha, b.dustAlpha, t);
        d.dustColor = Color.Lerp(a.dustColor, b.dustColor, t);
        d.dustTurbulence = F(a.dustTurbulence, b.dustTurbulence, t);
        d.streak = F(a.streak, b.streak, t);
        d.streakAlpha = F(a.streakAlpha, b.streakAlpha, t);
        // [2026-11-27] 하늘 · 라이팅 / 빛줄기 / 구름
        d.keyLight = F(a.keyLight, b.keyLight, t);
        d.keyTint = Color.Lerp(a.keyTint, b.keyTint, t);
        d.skyBright = F(a.skyBright, b.skyBright, t);
        d.veilMul = F(a.veilMul, b.veilMul, t);
        d.glowMul = F(a.glowMul, b.glowMul, t);
        d.hazeMul = F(a.hazeMul, b.hazeMul, t);
        d.shaftCount = F(a.shaftCount, b.shaftCount, t);
        d.shaftCenter = F(a.shaftCenter, b.shaftCenter, t);
        d.shaftSpacing = F(a.shaftSpacing, b.shaftSpacing, t);
        d.shaftAngle = F(a.shaftAngle, b.shaftAngle, t);
        d.shaftWidth = F(a.shaftWidth, b.shaftWidth, t);
        d.shaftLength = F(a.shaftLength, b.shaftLength, t);
        d.shaftSoft = F(a.shaftSoft, b.shaftSoft, t);
        d.shaftScatter = F(a.shaftScatter, b.shaftScatter, t);
        d.shaftTint = Color.Lerp(a.shaftTint, b.shaftTint, t);
        d.shaftSway = F(a.shaftSway, b.shaftSway, t);
        d.shaftOrigin = F(a.shaftOrigin, b.shaftOrigin, t);
        d.thinShaftCount = F(a.thinShaftCount, b.thinShaftCount, t);   // [2026-11-29]
        d.thinShaftWidth = F(a.thinShaftWidth, b.thinShaftWidth, t);
        d.thinShaftBright = F(a.thinShaftBright, b.thinShaftBright, t);
        d.thinShaftSpread = F(a.thinShaftSpread, b.thinShaftSpread, t);
        d.thinShaftTilt = F(a.thinShaftTilt, b.thinShaftTilt, t);
        d.cloudAmount = F(a.cloudAmount, b.cloudAmount, t);
        d.cloudHeight = F(a.cloudHeight, b.cloudHeight, t);
        d.cloudThick = F(a.cloudThick, b.cloudThick, t);
        d.cloudOpacity = F(a.cloudOpacity, b.cloudOpacity, t);
        d.cloudColor = Color.Lerp(a.cloudColor, b.cloudColor, t);
        d.cloudShade = F(a.cloudShade, b.cloudShade, t);
        d.cloudSpeed = F(a.cloudSpeed, b.cloudSpeed, t);
        d.cloudScale = F(a.cloudScale, b.cloudScale, t);
        d.cloudSoft = F(a.cloudSoft, b.cloudSoft, t);
        d.gapWidth = F(a.gapWidth, b.gapWidth, t);
        d.cloudRim = F(a.cloudRim, b.cloudRim, t);
        // [2026-11-27] 안개 세부 · 구름 디테일
        d.mistFlow = F(a.mistFlow, b.mistFlow, t);
        d.frontMistHeight = F(a.frontMistHeight, b.frontMistHeight, t);
        d.frontMistMul = F(a.frontMistMul, b.frontMistMul, t);
        d.nearMistMul = F(a.nearMistMul, b.nearMistMul, t);
        d.cloudDetail = F(a.cloudDetail, b.cloudDetail, t);
        d.cloudContrast = F(a.cloudContrast, b.cloudContrast, t);
        d.spray = F(a.spray, b.spray, t);          // [2026-11-29]
        d.splashVariety = F(a.splashVariety, b.splashVariety, t);   // [2026-12-01]
        d.tileSoak = F(a.tileSoak, b.tileSoak, t);
        d.puddle = F(a.puddle, b.puddle, t);
        d.texSoften = F(a.texSoften, b.texSoften, t);
        d.placedLights = F(a.placedLights, b.placedLights, t);   // [2026-11-29]
        d.cloudForm = F(a.cloudForm, b.cloudForm, t);            // [2026-11-30] 구름 3차
        d.cloudWisp = F(a.cloudWisp, b.cloudWisp, t);
        d.cloudFar = F(a.cloudFar, b.cloudFar, t);
        d.cloudSilver = F(a.cloudSilver, b.cloudSilver, t);
        d.cloudSunTint = F(a.cloudSunTint, b.cloudSunTint, t);
        d.cloudMorph = F(a.cloudMorph, b.cloudMorph, t);
    }

    /// <summary>[2026-11-30] 구름 3차 값의 날씨별 기본값 (패널 '구름 기본값으로' 버튼 · ResolveNew 가 같이 씀)</summary>
    public static void CloudLookDefaults(Room2SWeatherType type, out float form, out float wisp, out float far, out float silver, out float sunTint, out float morph)
    {
        switch (type)
        {
            case Room2SWeatherType.Clear: form = 0.8f; wisp = 0.45f; far = 0.55f; silver = 0.8f; sunTint = 0.5f; morph = 0.5f; break;      // 맑음: 또렷한 뭉게구름 + 햇빛
            case Room2SWeatherType.Drizzle: form = 0.15f; wisp = 0.6f; far = 0.5f; silver = 0.2f; sunTint = 0.1f; morph = 0.4f; break;     // 이슬비: 넓게 깔린 잔잔한 구름
            case Room2SWeatherType.Storm: form = 0.3f; wisp = 0.5f; far = 0.4f; silver = 0.1f; sunTint = 0f; morph = 0.9f; break;          // 소나기: 묵직하게 꿈틀거리는 먹구름
            default: form = 0.4f; wisp = 0.5f; far = 0.5f; silver = 0.4f; sunTint = 0.2f; morph = 0.5f; break;
        }
    }

    /// <summary>[2026-11-29] 새로 생긴 칸(물보라 · 질감 순화 · [2026-12-01] 튐 높이 들쭉날쭉 · 타일 젖은 얼룩 · 물웅덩이)이 -1(미정) 이면 날씨 종류별 기본값으로 채움. 예전에 저장된 프리팹 · 씬에서도 안전하게 이어지게 함</summary>
    public void ResolveNew(Room2SWeatherType type)
    {
        // [2026-12-01] wg(젖은 바닥 반짝임) 제거, sv = 튐 높이 들쭉날쭉 · so = 타일 젖은 얼룩 · pu = 물웅덩이 양 추가
        float sp, ts, pl, sv, so, pu;
        switch (type)
        {
            case Room2SWeatherType.Clear: sp = 0f; ts = 0.8f; pl = 0.7f; sv = 0.6f; so = 0f; pu = 0f; break;      // [2026-11-29] pl = 배치한 조명 세기 (맑음: 원래보다 조금 약하게)
            case Room2SWeatherType.Drizzle: sp = 0.25f; ts = 0.35f; pl = 0f; sv = 0.6f; so = 0.6f; pu = 0.5f; break;     // [2026-12-01 2차] 물웅덩이는 이슬비에서만 (잔잔한 비라 수면 물결이 과하지 않음)
            case Room2SWeatherType.Storm: sp = 0.7f; ts = 0.15f; pl = 0f; sv = 0.8f; so = 0.85f; pu = 0f; break;      // [2026-12-01 2차] 소나기는 웅덩이 없음 (빗방울이 많아 수면 물결이 너무 어지러움)
            case Room2SWeatherType.DustWind: sp = 0f; ts = 0.5f; pl = 0f; sv = 0.6f; so = 0f; pu = 0f; break;
            default: sp = 0.2f; ts = 0.3f; pl = 0.7f; sv = 0.6f; so = 0.5f; pu = 0f; break;
        }
        if (spray < 0f) spray = sp;
        if (splashVariety < 0f) splashVariety = sv;
        if (tileSoak < 0f) tileSoak = so;
        if (puddle < 0f) puddle = pu;
        if (texSoften < 0f) texSoften = ts;
        if (placedLights < 0f) placedLights = pl;   // [2026-11-29]
        // [2026-11-30] 구름 3차
        CloudLookDefaults(type, out float cf, out float cw, out float cfa, out float cs, out float cst, out float cm);
        if (cloudForm < 0f) cloudForm = cf;
        if (cloudWisp < 0f) cloudWisp = cw;
        if (cloudFar < 0f) cloudFar = cfa;
        if (cloudSilver < 0f) cloudSilver = cs;
        if (cloudSunTint < 0f) cloudSunTint = cst;
        if (cloudMorph < 0f) cloudMorph = cm;
    }

    // ───────────────────────────────────────────── 기본 프리셋 (칸을 처음 만들 때의 값)
    public static Room2SWeatherProfile MakeClear()
    {
        return new Room2SWeatherProfile
        {
            windX = -0.6f, gust = 0.2f,
            brightness = 1.05f, shafts = 1.3f, mist = 0.85f,   // [2026-11-27] 맑음: 구름 틈새로 빛줄기가 새어 나옴 · 안개는 옅게
            keyLight = 1f, keyTint = new Color(1f, 0.95f, 0.84f, 1f), skyBright = 1f, veilMul = 0.9f, glowMul = 1.2f, hazeMul = 1f,
            cloudAmount = 0.5f, cloudHeight = 0.55f, cloudThick = 0.28f, cloudOpacity = 0.9f, cloudColor = new Color(0.92f, 0.88f, 0.78f, 1f), cloudShade = 0.72f, cloudSpeed = 0.02f, cloudRim = 0.35f,
            cloudDetail = 0.75f, cloudContrast = 0.6f, cloudSoft = 0.22f,   // [2026-11-27] 구름 디테일: 몽글몽글 · 윤곽 또렷
            mistFlow = 1f, frontMistHeight = 1f,
            thinShaftCount = 4f, thinShaftWidth = 0.3f, thinShaftBright = 0.6f, thinShaftSpread = 0.7f, thinShaftTilt = 5f,   // [2026-11-29] 맑음: 굵은 빛줄기 사이로 가는 빛줄기 4줄
        };
    }

    public static Room2SWeatherProfile MakeDrizzle()
    {
        return new Room2SWeatherProfile
        {
            rainAmount = 220f, rainSpeed = 13f, rainWidth = 0.014f, rainLength = 0.8f, rainAlpha = 0.3f, nearRain = 0.06f,
            windX = -1.2f, gust = 0.15f, gustSpeed = 0.4f,
            splash = 0.35f, splashSize = 1f, splashHeight = 0.55f, ripple = 0.5f, drip = 0.35f,
            wetness = 0.6f, wetDarken = 0.72f, wetGloss = 0.7f, tileWetTint = new Color(0.74f, 0.8f, 0.88f, 1f), sheen = 0.45f,
            brightness = 0.8f, shafts = 0f, mist = 1.15f, mistTint = new Color(0.62f, 0.72f, 0.8f, 1f), mistTintAmount = 0.4f,   // [2026-11-27] 이슬비: 전체적으로 흐리고 옅은 안개, 빛줄기 없음
            screenTint = new Color(0.45f, 0.58f, 0.7f, 0.06f),
            keyLight = 0.45f, keyTint = new Color(0.85f, 0.90f, 0.96f, 1f), skyBright = 0.8f, veilMul = 1.7f, glowMul = 0.25f, hazeMul = 1f,
            cloudAmount = 0.75f, cloudHeight = 0.45f, cloudThick = 0.3f, cloudOpacity = 0.9f, cloudColor = new Color(0.56f, 0.59f, 0.63f, 1f), cloudShade = 0.72f, cloudSpeed = 0.03f, cloudRim = 0f,
            cloudDetail = 0.6f, cloudContrast = 0.45f, cloudSoft = 0.26f,   // [2026-11-27] 이슬비: 잔잔한 층운
            mistFlow = 0.9f, frontMistHeight = 1.1f,
        };
    }

    public static Room2SWeatherProfile MakeStorm()
    {
        return new Room2SWeatherProfile
        {
            rainAmount = 700f, rainSpeed = 34f, rainWidth = 0.022f, rainLength = 1.4f, rainAlpha = 0.42f, nearRain = 0.2f,
            windX = -9f, gust = 0.6f, gustSpeed = 0.9f,
            splash = 1f, splashSize = 1.3f, splashHeight = 1f, ripple = 1f, drip = 0.7f,
            wetness = 1f, wetDarken = 0.5f, wetGloss = 0.92f, tileWetTint = new Color(0.58f, 0.64f, 0.74f, 1f), sheen = 0.9f,
            brightness = 0.62f, shafts = 0f, mist = 1.45f, mistTint = new Color(0.5f, 0.58f, 0.66f, 1f), mistTintAmount = 0.5f,   // [2026-11-27] 소나기: 이슬비보다 더 흐리고 어둡게, 빛줄기 없음
            screenTint = new Color(0.2f, 0.28f, 0.38f, 0.16f),
            keyLight = 0.15f, keyTint = new Color(0.70f, 0.78f, 0.92f, 1f), skyBright = 0.65f, veilMul = 2.4f, glowMul = 0f, hazeMul = 1f,
            cloudAmount = 0.95f, cloudHeight = 0.3f, cloudThick = 0.42f, cloudOpacity = 0.95f, cloudColor = new Color(0.27f, 0.30f, 0.37f, 1f), cloudShade = 0.55f, cloudSpeed = 0.08f, cloudScale = 1.8f, cloudRim = 0f,
            cloudDetail = 0.85f, cloudContrast = 0.8f, cloudSoft = 0.2f,   // [2026-11-27] 소나기: 묵직하고 입체적인 먹구름
            mistFlow = 0.6f, frontMistHeight = 1.2f,   // [2026-11-27] 소나기 안개 흐름 느리게 (예전엔 바람 세기에 비례해 2배 이상 빠르고 돌풍마다 튀었음)
            lightningPerMin = 7f, lightningPower = 0.8f,
            streak = 25f, streakAlpha = 0.08f,
        };
    }

    public static Room2SWeatherProfile MakeDustWind()
    {
        return new Room2SWeatherProfile
        {
            windX = -8f, gust = 0.7f, gustSpeed = 0.7f,
            brightness = 0.92f, shafts = 0f, mist = 1.5f, mistTint = new Color(0.78f, 0.66f, 0.48f, 1f), mistTintAmount = 0.45f, // [2026-11-27] 실제 화면 확인 후 색 덮임을 조금 줄임
            screenTint = new Color(0.8f, 0.62f, 0.4f, 0.10f),
            dustAmount = 650f, dustSize = 0.12f, dustAlpha = 0.55f, dustColor = new Color(0.86f, 0.76f, 0.58f, 1f), dustTurbulence = 1.4f, // [2026-11-27] 입자가 안 보여서 양 · 크기 키움
            streak = 140f, streakAlpha = 0.2f,
            cloudAmount = 0f,   // [2026-11-27] 먼지 바람: 빛줄기 · 구름 없음 (나머지는 이전 그대로)
            mistFlow = 1.5f, frontMistHeight = 1.3f,
        };
    }
}

// [2026-11-29] ───────────────────────────────────────────── 방 날씨 잠금
/// <summary>방이 쓰는 날씨를 한 가지로 잠근다 (None = 예전처럼 모든 날씨를 다 씀)</summary>
public enum Room2SWeatherLock
{
    [InspectorName("잠금 없음 (모든 날씨 · 예전 방식)")] None = 0,
    [InspectorName("맑음 전용")] Clear = 1,
    [InspectorName("이슬비 전용")] Drizzle = 2,
    [InspectorName("소나기 + 강풍 전용")] Storm = 3,
    [InspectorName("먼지 바람 전용")] DustWind = 4,
}

/// <summary>
/// [2026-11-29] 방 날씨 잠금에 따라 "어떤 항목이 필요한지" 를 정하는 표. 인스펙터(Assets/Editor/Room2SWeatherEditor.cs) 와 F7 패널(Room2SWeather)이 같이 쓴다.
///  - 조명 · 빛줄기 · 안개 · 구름 · 질감 같은 "날씨와 상관없이 그냥 조절하는 값" 은 어떤 잠금에서도 항상 남는다.
///  - 잠그면 그 날씨에 필요 없는 항목(다른 날씨의 비 · 물튐 · 젖음 · 번개 · 먼지 등)은 인스펙터 · 패널에서 사라지고, 실행 중 효과도 꺼진다.
/// </summary>
public static class Room2SWeatherLockInfo
{
    public enum Group { Always, Rain, Gust, Splash, Wet, Lightning, Dust }

    public static Room2SWeatherType TypeOf(Room2SWeatherLock lk)
    {
        switch (lk)
        {
            case Room2SWeatherLock.Clear: return Room2SWeatherType.Clear;
            case Room2SWeatherLock.Drizzle: return Room2SWeatherType.Drizzle;
            case Room2SWeatherLock.Storm: return Room2SWeatherType.Storm;
            case Room2SWeatherLock.DustWind: return Room2SWeatherType.DustWind;
            default: return Room2SWeatherType.Custom;
        }
    }

    /// <summary>이 잠금에서 이 묶음의 항목을 쓰는가</summary>
    public static bool Allows(Room2SWeatherLock lk, Group g)
    {
        if (lk == Room2SWeatherLock.None || g == Group.Always) return true;
        switch (g)
        {
            case Group.Rain: case Group.Splash: case Group.Wet:
                return lk == Room2SWeatherLock.Drizzle || lk == Room2SWeatherLock.Storm;
            case Group.Gust:
                return lk != Room2SWeatherLock.Clear;
            case Group.Lightning:
                return lk == Room2SWeatherLock.Storm || lk == Room2SWeatherLock.Drizzle;   // [2026-12-01 3차] 소나기를 안 쓰게 되어 이슬비 전용 방에서도 번개 허용 (번개 횟수 0 이면 안 침)
            case Group.Dust:
                return lk == Room2SWeatherLock.DustWind;
        }
        return true;
    }

    /// <summary>날씨 세부 값(Room2SWeatherProfile)의 칸 이름 → 어느 묶음인지</summary>
    public static Group GroupOfProfileField(string f)
    {
        switch (f)
        {
            case "rainAmount": case "rainSpeed": case "rainWidth": case "rainLength": case "rainAlpha": case "nearRain":
                return Group.Rain;
            case "gust": case "gustSpeed":
                return Group.Gust;
            case "splash": case "splashSize": case "splashHeight": case "ripple": case "drip": case "spray": case "splashVariety":
                return Group.Splash;
            case "wetness": case "wetDarken": case "wetGloss": case "tileWetTint": case "sheen": case "tileSoak": case "puddle":
                return Group.Wet;
            case "lightningPerMin": case "lightningPower":
                return Group.Lightning;
            case "dustAmount": case "dustSize": case "dustAlpha": case "dustColor": case "dustTurbulence": case "streak": case "streakAlpha":
                return Group.Dust;
            default:
                return Group.Always;   // 바람 방향(windX) · 밝기 · 빛줄기 · 안개 · 구름 · 질감 순화 등
        }
    }

    public static bool ProfileFieldVisible(Room2SWeatherLock lk, string field)
    {
        return Allows(lk, GroupOfProfileField(field));
    }

    /// <summary>방 컴포넌트(Room2SWeather)의 칸 이름이 이 잠금에서 보이는가</summary>
    public static bool ComponentFieldVisible(Room2SWeatherLock lk, string field)
    {
        if (lk == Room2SWeatherLock.None) return true;
        switch (field)
        {
            // 한 가지 날씨로 잠그면 날씨를 고르거나 바꾸는 칸은 필요 없음
            case "weather": case "startMode": case "continueFromPrevious": case "transitionTime":
            case "weightClear": case "weightDrizzle": case "weightStorm": case "weightDust":
            case "autoChange": case "autoChangeInterval":
                return false;
            // 날씨별 세부 값: 잠근 날씨 한 칸만 남김 (사용자 정의 칸은 잠그면 안 씀)
            case "clearProfile": return lk == Room2SWeatherLock.Clear;
            case "drizzleProfile": return lk == Room2SWeatherLock.Drizzle;
            case "stormProfile": return lk == Room2SWeatherLock.Storm;
            case "dustProfile": return lk == Room2SWeatherLock.DustWind;
            case "customProfile": return false;
            // 비 · 젖은 바닥에만 쓰는 값
            case "detectTiles": case "surfaceOffsetY": case "shelterRows": case "sheenHeight": case "showSurfaceGizmo": case "rippleDrop":
            case "sheenOrder": case "groundFxOrder":
            case "startAlreadyWet": case "soakDepth": case "puddleSize": case "puddleSeed":                      // [2026-12-01]
            case "footSplashEnabled": case "footSplashPower": case "footStepDistance":
                return Allows(lk, Group.Wet);
            // 소리
            case "rainLoop": return Allows(lk, Group.Rain);
            case "thunderClips": case "lightningMix": return Allows(lk, Group.Lightning);   // [2026-12-01 2차]
        }
        return true;
    }
}
