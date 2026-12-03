using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-11-19 신규] 참격(검사) 중간보스 — 테스트판 (애니메이션·이펙트 없음, 색 박스 + 머리 위 글자).
///
/// 패턴 1 발도술: 자세 → 발도 3번을 나눠서 하나씩. 매번 그 순간 플레이어 위치에 선이 나타나고(경고) 그 선을 벤다. 마지막은 강한 참격.
/// 패턴 2 검기:   플레이어를 바라보고, 그 순간 플레이어 위치로 직선 검기 (추격 없음).
/// 패턴 3 패리:   패리 자세 동안 맞으면 피해 0 → 플레이어를 지나는 선을 짧게 경고 → 화면 가르기 (닿으면 큰 피해).
/// 패턴 4 난무:   차징(무방비). 그동안 일정 피해를 넣으면 자세 붕괴 → 취약(받는 피해 증가).
///                실패하면 방을 날뛰며 참격선 8개를 경고로 배치 → 8줄이 동시에 화면을 가르며 타격 (ScreenSlashMultiLine).
/// 화면 가르기는 검사 처형 컷신과 같은 ScreenSlashEffect. 실제 판정은 같은 각도의 선.
/// </summary>
public class SwordsmanMidBoss : MidBossTestBase
{
    [Header("[ 패턴 1 — 발도술 (3번 나눠서 순서대로) ]")]
    public float iaiStanceTime = 0.6f;
    [Tooltip("발도 횟수 (마지막이 강한 발도)")]
    public int iaiDraws = 3;
    [Tooltip("발도마다: 플레이어 위치에 선이 나타나고 베기까지 (경고 시간)")]
    public float iaiDrawWarn = 0.45f;
    [Tooltip("마지막 강한 발도의 경고 시간")]
    public float iaiFinalWarn = 0.6f;
    [Tooltip("발도 사이 간격")]
    public float iaiDrawGap = 0.15f;
    public float iaiLineLength = 14f;
    public float iaiLineThickness = 1f;
    public float iaiFinalThickness = 1.5f;
    public float iaiDamage = 0.8f;
    public float iaiFinalDamage = 1.6f;

    [Header("[ 패턴 1 — 발도술 모션 (2026-11-26) ]")]
    [Tooltip("발도술 모션 그림 (순서대로). 비우면 예전처럼 박스만")]
    public Sprite[] iaiFrames;                                      // [2026-11-26]
    [Tooltip("그림마다 보여 주는 시간(초). 모자라면 마지막 값을 씀")]
    public float[] iaiFrameTimes;                                   // [2026-11-26]
    [Tooltip("(2026-11-27부터 안 씀 — iaiWarnLead 로 바뀜) 예전: 이 번호 그림에서 경고선을 그음")]
    public int[] iaiWarnFrames = { 1, 5, 9 };                       // [2026-11-26]
    [Tooltip("[2026-11-27] 베기(피해)보다 이만큼(초) 먼저 그 순간 플레이어 위치에 경고선을 그음")]
    public float iaiWarnLead = 0.5f;                                // [2026-11-27]
    [Tooltip("이 번호 그림에서 벰 (0부터). 마지막이 강한 발도")]
    public int[] iaiHitFrames = { 4, 8, 16 };                       // [2026-11-26]
    [Tooltip("베는 그림이 끝나고 이만큼(초) 뒤에 플레이어 쪽으로 돌아봄. 휘두르는 동안에는 플레이어가 움직여도 방향을 안 바꿈")]
    public float iaiTurnDelay = 0.2f;                               // [2026-11-27]

    [Header("[ 패턴 1 — 발도 검 궤적 이펙트 (2026-11-26) ]")]
    [Tooltip("베기마다 검 궤적에 나오는 이펙트 (주인공 검 참격 FX_Sword_Slash 재활용). iaiHitFrames 와 같은 순서. 오프셋 x 음수 = 보스 앞쪽")]
    public EffectPiece[] iaiSlashFx;                                // [2026-11-26]
    [Tooltip("이펙트 크기 배율 (주인공 크기 = 1). 위치 오프셋에도 같이 곱함")]
    public float iaiSlashFxScale = 0.8f;                            // [2026-11-26]
    [Tooltip("이펙트 기준점 높이 (보스 발밑에서 위로, 칸)")]
    public float iaiSlashFxHeight = 0.5f;                           // [2026-11-26]
    [Tooltip("이펙트 '_base' 조각에 끼울 보스 전용 재질 (베기 순서대로). 비우면 주인공 재질 그대로")]
    public Material[] iaiSlashBaseMats;                             // [2026-11-27]
    [Tooltip("이펙트 '_top' 조각에 끼울 보스 전용 재질 (베기 순서대로). 비우면 주인공 재질 그대로")]
    public Material[] iaiSlashTopMats;                              // [2026-11-27]
    [Tooltip("이펙트 애니메이션을 보스 색 버전으로 바꿔 끼움 (베기 순서대로). 애니메이션이 _tint 색을 매 프레임 덮어쓰므로 재질만으로는 색이 안 바뀜")]
    public RuntimeAnimatorController[] iaiSlashControllers;         // [2026-11-27]
    [Tooltip("발도 베기마다 쓸 검흔 메쉬 (SM_MidBossIai01~03, 베기 순서대로). 원점 = 그 베기 프레임 그림의 기준점(발밑). 비우면 예전처럼 주인공 궤적 모양")]
    public Mesh[] iaiSlashMeshes;                                   // [2026-11-27]

    [Header("[ 패턴 2 — 검기 ]")]
    public float waveWindup = 0.4f;
    public float waveSpeed = 13f;
    public Vector2 waveSize = new Vector2(0.6f, 2.4f);
    public float waveHitRadius = 0.9f;
    public float waveLife = 3f;
    public float waveDamage = 1f;
    [Tooltip("검기가 나오는 자리 = 보스 발밑에서 (앞쪽 x, 위 y) 유닛. 앞쪽은 보스가 보는 방향. 기본 = 가슴 높이 조금 앞")]
    public Vector2 waveSpawnOffset = new Vector2(1f, 1.3f);
    [Tooltip("[2026-12-02] 검기가 겨누는 곳 = 플레이어 가운데보다 이만큼 위 (낮게 바닥으로 꺼지지 않게)")]
    public float waveAimRaise = 0.7f;
    [Tooltip("[2026-12-02] 켜면 휘두르는 그림이 모두 끝난 뒤 검기 발사 (끄면 예전처럼 발사 그림에서)")]
    public bool waveFireAfterAnim = true;        // [2026-11-30]
    [Tooltip("검기를 날릴 때 반대편(뒤)으로 퍼지는 연기 (FX_SwordsmanWaveSmoke = 대시 이펙트에서 메쉬를 뺀 것). 비우면 안 띄움")]
    public GameObject waveSmokeFx;                                  // [2026-11-30]
    [Tooltip("연기 자리 = 보스 발밑에서 (앞쪽 x, 위 y)")]
    public Vector2 waveSmokeOffset = new Vector2(0f, 0.1f);        // [2026-11-30]
    [Tooltip("연기 크기 배율")]
    public float waveSmokeScale = 1f;                               // [2026-11-30]
    [Tooltip("켜면 검기가 나온 뒤 잠깐 거의 멈춰 있다가 확 가속해 날아감 (참고 영상 타이밍). 끄면 처음부터 waveSpeed")]
    public bool waveDelayedLaunch = true;                           // [2026-11-30]
    [Tooltip("나온 뒤 거의 멈춰 있는 시간(초)")]
    public float waveHoldTime = 0.35f;                              // [2026-11-30]
    [Tooltip("멈춰 있는 동안 속도 = waveSpeed × 이 값 (0 = 완전히 멈춤)")]
    [Range(0f, 1f)] public float waveHoldSpeedMul = 0.1f;           // [2026-11-30]
    [Tooltip("느린 속도에서 waveSpeed 까지 가속하는 시간(초). 처음엔 천천히, 끝으로 갈수록 급하게")]
    public float waveAccelTime = 0.25f;                             // [2026-11-30]
    [Tooltip("날아가는 검기 모양으로 쓸 프리팹 (예: 소드 아우라). 비우면 예전처럼 하늘색 박스")]
    public GameObject waveFxPrefab;                                 // [2026-11-27]
    [Tooltip("프리팹 크기 배율")]
    public float waveFxScale = 1f;                                  // [2026-11-27]
    [Tooltip("프리팹 기본 회전 보정 (도). 프리팹이 오른쪽(+X)을 보고 만들어졌으면 0, 왼쪽이면 180, 위쪽이면 -90")]
    public float waveFxRotation = 0f;                               // [2026-11-27]
    [Tooltip("왼쪽으로 날아갈 때 위아래가 뒤집혀 보이지 않게 거울 처리")]
    public bool waveFxFlipWhenLeft = true;                          // [2026-11-27]
    [Tooltip("날아가는 경로 기준 위치 보정 (x = 날아가는 쪽, y = 위)")]
    public Vector2 waveFxOffset = Vector2.zero;                     // [2026-11-27]
    [Tooltip("파티클 한 알짜리(최대 1개) 시스템이 첫 알을 늦게 뿌리면(뿌림 양 1/초 → 1초 뒤) 나오자마자 바로 뿌림")]
    public bool waveFxEmitFirstNow = true;                          // [2026-11-27]
    [Tooltip("검기가 지나간 자리의 공간 왜곡(프리팹 안 wave_distort) 무늬가 흐르는 속도. 날아가는 반대 방향으로 흐름")]
    public float waveDistortSpeed = 0.2f;                           // [2026-11-27]
    [Tooltip("켜면 검기가 벽 · 바닥에 닿을 때 사라짐. 끄면(기본) 벽 · 바닥 · 플레이어를 모두 뚫고 Wave Life 동안 날아감")]
    public bool waveStopAtWall = false;                             // [2026-11-27]

    [Header("[ 패턴 2 — 검기 모션 (2026-11-26) ]")]
    [Tooltip("검기 동안 박스 대신 보일 그림 (자식 Motion)")]
    public SpriteRenderer motion;                                   // [2026-11-26]
    [Tooltip("검기 모션 그림 (순서대로). 비우면 예전처럼 박스만")]
    public Sprite[] waveFrames;                                     // [2026-11-26]
    [Tooltip("이 번호 그림이 나오는 순간 검기가 나감 (0부터). 그 앞 그림들은 waveWindup 동안 나눠 보여 줌")]
    public int waveReleaseFrame = 4;                                // [2026-11-26]
    [Tooltip("검기가 나간 뒤 그림 한 장 시간(초)")]
    public float waveAfterFrameTime = 0.13f;                        // [2026-11-26]

    [Header("[ 대기 모션 (2026-11-27) ]")]
    [Tooltip("패턴을 쓰지 않는 동안(대기 · 활성 전) 박스 대신 보일 그림 (자식 Motion). 비우면 예전처럼 박스")]
    public Sprite[] idleFrames;                                     // [2026-11-27]
    [Tooltip("보여 줄 순서 (idleFrames 번호, 0부터). 끝까지 가면 처음부터 반복. 기본 1-2-3-2-1. 비우면 0,1,2… 차례로")]
    public int[] idleOrder = { 0, 1, 2, 1, 0 };                     // [2026-11-27]
    [Tooltip("대기 그림 한 장 시간(초)")]
    public float idleFrameTime = 0.4f;                              // [2026-11-27]

    [Header("[ 패턴 3 — 패리 ]")]
    public float parryTime = 1.6f;
    [Tooltip("[2026-12-02] 패리 자세 그림이 다 나온 뒤 패리 판정이 켜지기까지 텀 (초). 그림이 나오는 동안은 패리하지 않고 맞음")]
    public float parryArmDelay = 0.15f;
    [Tooltip("[2026-12-02] 패리 판정이 켜져 있는 시간 (초). 자세 그림 시간 + 텀 뒤부터 이만큼")]
    public float parryWindow = 1.0f;
    [Tooltip("반격 선 경고 시간 — 이 안에 선 밖으로 피해야 함")]
    public float counterWarnTime = 0.5f;
    public float counterThickness = 1.6f;
    public float counterDamage = 2.2f;

    [Header("[ 방향 전환 (2026-11-29) ]")]
    [Tooltip("플레이어 쪽으로 한 번 돌고 나면 이 시간(초) 동안은 다시 돌지 않음")]
    public float turnCooldownTime = 0.8f;                           // [2026-11-29]
    [Tooltip("발도 패턴에서 방향을 바꿀 수 있는 그림 번호 (0부터, 그 그림이 시작될 때). 기본 1 · 6 = 1→2 · 6→7 그림으로 넘어갈 때만. 이때는 위 텀과 상관없이 돎")]
    public int[] iaiTurnFrames = { 1, 6 };                          // [2026-11-29]

    [Header("[ 패턴 3 — 패리 모션 (2026-11-29) ]")]
    [Tooltip("패리 자세 그림 (mid_knight_parry, 순서대로). 끝나면 패리 시간이 끝날 때까지 마지막 그림 유지. 비우면 예전처럼 박스")]
    public Sprite[] parryFrames;                                    // [2026-11-29]
    [Tooltip("패리 그림마다 시간(초). 모자라면 마지막 값. 기본 = 받은 GIF 타이밍 (0.05 · 0.3 · 0.3 · 0.3)")]
    public float[] parryFrameTimes = { 0.05f, 0.3f, 0.3f, 0.3f };   // [2026-11-29]
    [Tooltip("켜면 패리 그림을 좌우로 뒤집어 보여 줌 (그로기 · 차징 그림과 같은 쪽을 보게)")]
    public bool parryFlip = true;                                   // [2026-11-29]
    [Tooltip("패리에 맞아 반격할 때 보일 그림 (mid_knight_slash 3번째 그림). 비우면 패리 마지막 그림 그대로")]
    public Sprite counterSprite;                                    // [2026-11-29]
    [Tooltip("반격 그림 원본이 오른쪽으로 베는 그림이면 켜 둠 — 플레이어 쪽으로 베게 자동으로 좌우를 맞춤")]
    public bool counterSourceFacesRight = true;                     // [2026-11-29]

    [Header("[ 패턴 4 — 난무 ]")]
    public float rampageChargeTime = 3f;
    [Tooltip("차징 중 이 비율(최대 체력 기준) 이상 깎으면 자세 붕괴")]
    [Range(0f, 1f)] public float rampageBreakRatio = 0.12f;
    public float vulnerableTime = 3.5f;
    [Tooltip("취약 상태에서 받는 피해 배율")]
    public float vulnerableDamageMul = 1.5f;

    [Header("[ 패턴 4 — 난무 파훼 그로기 모션 (2026-11-28) ]")]
    [Tooltip("차징을 끊어 자세 붕괴(취약)됐을 때 보일 그림 (mid_knight_hit). 비우면 예전처럼 회색 박스")]
    public Sprite[] groggyFrames;                                   // [2026-11-28]

    [Header("[ 소리 (2026-12-01) ]")]
    [Tooltip("발도 베기 (베는 순간마다)")]
    public BossSfx sfxIai = new BossSfx();
    [Tooltip("일직선 참격 이펙트가 나올 때")]
    public BossSfx sfxLineSlash = new BossSfx();
    [Tooltip("검기 발사")]
    public BossSfx sfxWave = new BossSfx();
    [Tooltip("난무 차징 시작")]
    public BossSfx sfxCharge = new BossSfx();
    [Tooltip("난무 파훼 (자세 붕괴)")]
    public BossSfx sfxBreak = new BossSfx();
    [Tooltip("패리 자세")]
    public BossSfx sfxParry = new BossSfx();
    [Tooltip("반격")]
    public BossSfx sfxCounter = new BossSfx();
    [Tooltip("난무 — 붉은 선을 하나 남길 때마다 (지나가는 바람 소리)")]
    public BossSfx sfxRampageLine = new BossSfx();
    [Tooltip("[2026-12-02] 발도 마지막 타 — 칼 소리 (비우면 발도 베기 소리를 그대로 씀)")]
    public BossSfx sfxIaiFinal = new BossSfx();
    [Tooltip("[2026-12-02] 발도 마지막 타 — 위 소리에 겹치는 묵직한 소리")]
    public BossSfx sfxIaiFinalBoom = new BossSfx();
    [Tooltip("[2026-12-02] 발도 — 매 타 베기 소리에 겹치는 칼 뽑는 소리")]
    public BossSfx sfxIaiUnsheath = new BossSfx();
    [Tooltip("[2026-12-02] 발도 1 · 2타 소리 높이 배율 (1 = 원래, 1.15 = 조금 높고 가볍게, 0.9 = 조금 낮게). 3타는 원래 높이")]
    [Range(0.5f, 2f)] public float iaiPitch12 = 1.15f;

    [Tooltip("그로기 그림마다 시간(초) — 처음 한 번 차례로 보여 줄 때. 모자라면 마지막 값")]
    public float[] groggyFrameTimes = { 0.08f, 0.1f, 0.12f, 0.2f }; // [2026-11-28]
    [Tooltip("끝까지 보여 준 뒤 이 번호(0부터)부터 끝까지 반복 — 기본 3 = 4번째 · 5번째 그림(무릎 꿇고 숨 고르기)을 번갈아. -1 이면 마지막 그림 유지")]
    public int groggyLoopFrom = 3;                                  // [2026-11-28]
    [Tooltip("반복 구간 그림 한 장 시간(초)")]
    public float groggyLoopFrameTime = 0.4f;                        // [2026-11-28]
    [Tooltip("켜면 그로기 그림을 좌우로 뒤집어 보여 줌 (대기 그림과 반대쪽을 보고 있으면 켜기)")]
    public bool groggyFlip = false;                                 // [2026-11-28]
    public int rampageLines = 8;
    [Tooltip("순간이동 사이 간격 (초). [2026-11-27] 0.15 → 0.075 (절반, 속도감)")]
    public float rampageHopTime = 0.075f;                           // [2026-11-27]
    [Tooltip("마지막 선을 배치한 뒤 동시 타격까지")]
    public float rampageWarnTime = 1f;
    public float rampageThickness = 1.2f;
    [Tooltip("일제 참격 피해 판정 굵기 (보이는 경고 빛 선과 따로). [2026-11-27] 1.2 → 0.8")]
    public float rampageHitThickness = 0.8f;                        // [2026-11-27]
    public float rampageDamage = 2f;

    [Header("[ 패턴 4 — 난무 모션 (2026-11-27) ]")]
    [Tooltip("차징(대기) 모션 그림 (순서대로). 끝나면 마지막 그림 유지. 비우면 박스만")]
    public Sprite[] rampageChargeFrames;                            // [2026-11-27]
    [Tooltip("차징 그림마다 시간(초). 모자라면 마지막 값")]
    public float[] rampageChargeTimes;                              // [2026-11-27]
    [Tooltip("[2026-11-27] 켜면 차징 그림을 좌우로 뒤집어 보여 줌. 차징 원본은 다른 그림(대기 등)과 반대쪽을 보고 그려져 있어서, 대기 때 바라보던 방향 그대로 차징하게 맞춤")]
    public bool rampageChargeFlip = true;                           // [2026-11-27]
    [Tooltip("날뛰며 순간이동할 때 보이는 베기 자세 그림들 (기준점 = 칼날 중심)")]
    public Sprite[] rampageSlashPoses;                              // [2026-11-27]
    [Tooltip("각 베기 자세 그림의 칼날 각도(도, 그림 그대로일 때). 참격선 각도에 가장 가까운 그림을 고름")]
    public float[] rampageSlashAngles;                              // [2026-11-27]
    [Tooltip("베기 자세마다 맞춘 검흔 메쉬 (rampageSlashPoses 와 같은 순서, 원점 = 자세 그림 기준점). 참격 이펙트의 base · edge · top 메쉬를 이걸로 바꿔 끼움")]
    public Mesh[] rampageSlashMeshes;                               // [2026-11-27]
    [Tooltip("베기 자세 그림이 화면에 남아 있는 시간 (초). 순간이동 간격보다 길면 보스가 떠난 자리에 잔상으로 남아 여러 자세가 동시에 보임. 예전 순간이동 간격(0.15)과 같게 둠")]
    public float rampagePoseLinger = 0.15f;                         // [2026-11-27]
    [Tooltip("순간이동을 다 마치고 사라져 있다가 다시 나타나기까지 (초). 이 동안은 안 보이고 맞지도 않음")]
    public float rampageReappearDelay = 0.8f;                       // [2026-11-27]
    [Tooltip("일제 참격(화면 가르기 · 피해) 뒤 보스가 바닥에 나타나기까지 (초)")]
    public float rampageAppearAfterSlash = 0.3f;                    // [2026-11-27]

    [Header("[ 패턴 4 — 난무 순간이동 선 (2026-11-27, 주인공 분신 스킬 HoloCloneSkill 의 선과 같은 방식) ]")]
    [Tooltip("순간이동한 자리끼리 잇는 선의 재질. 비우면 선 안 그림")]
    public Material rampageLineMaterial;                            // [2026-11-27]
    public float rampageLineWidth = 0.08f;                          // [2026-11-27]
    [ColorUsage(true, true)] public Color rampageLineColor = new Color(5.5f, 0.25f, 0.2f, 1f);   // [2026-11-27] 빨강 (HDR)
    [Tooltip("선이 남아 있다가 사라지는 시간 (초)")]
    public float rampageLineLifetime = 0.6f;                        // [2026-11-27]
    public string rampageLineSortingLayer = "근경2D";              // [2026-11-27]
    public int rampageLineSortingOrder = 50;                        // [2026-11-27]
    [Header("[ 패턴 4 — 난무 경고 빛 선 (2026-11-27) ]")]
    [Tooltip("켜면 난무 · 발도 참격선 경고를 경고 박스 대신 가로로 늘인 붉은 빛 선으로 보여 줌")]
    public bool rampageWarnAsLight = true;                          // [2026-11-27]
    [Tooltip("빛 선 굵기 = 경고 박스 굵기(Rampage Thickness) × 이 값")]
    public float rampageWarnLightWidthRatio = 1f / 3f;              // [2026-11-27]
    [Tooltip("빛 선 재질 (가로로 늘인 빛 텍스처 · 붉은 HDR 색은 재질의 Tint Color 에서). 비우면 Rampage Line Material 사용")]
    public Material rampageWarnLightMaterial;                       // [2026-11-27]
    [Tooltip("텍스처에 퍼지는 빛까지 들어 있어서, 실제 그리는 띠 굵기 = 빛 선 굵기 × 이 값 (밝은 선 부분은 빛 선 굵기 정도)")]
    public float rampageWarnLightTexScale = 2.2f;                   // [2026-11-27]
    [Tooltip("빛 선 정점 색 (재질 색에 곱해짐, 0~1)")]
    public Color rampageWarnLightColor = Color.white;              // [2026-11-27]
    [Tooltip("빛 선이 켜지는 데 걸리는 시간 (초) — 가운데에서 양옆으로 쭉 늘어남")]
    public float rampageWarnLightGrowTime = 0.08f;                  // [2026-11-27]

    [Header("[ 색 ]")]
    public Color warnColor = new Color(1f, 0.85f, 0.3f, 1f);

    [Header("[ 일직선 참격 이펙트 (2026-11-29) ]")]
    [Tooltip("발도 · 난무 · 패리 반격의 피해 순간에 선을 따라 띄울 참격 이펙트 (FX_SwordsmanLineSlash). 비우면 예전 박스 칼선")]
    public GameObject lineSlashFx;                                  // [2026-11-29]
    [Tooltip("참격 굵기 배율 — 예전 칼선 굵기 × 이 값")]
    public float lineSlashWidthMul = 1f;                            // [2026-11-29]
    [Tooltip("참격 길이 배율 — 판정 선 길이 × 이 값")]
    public float lineSlashLengthMul = 1f;                           // [2026-11-29]
    [Tooltip("참격 이펙트가 남아 있다 지워지는 시간(초)")]
    public float lineSlashLife = 1.5f;                              // [2026-11-29]

    [Header("[ 검날 십자 빛 — 패리 · 난무 차징 (2026-11-29) ]")]
    [Tooltip("검날에 띄울 십자 빛 (FX_SwordsmanBladeFlare). 비우면 안 띄움")]
    public GameObject bladeFlareFx;                                 // [2026-11-29]
    [Tooltip("십자 빛 크기 배율")]
    public float bladeFlareScale = 1f;                              // [2026-11-29]
    [Tooltip("나타날 때 잠깐 커지는 정도 (1 = 안 커짐)")]
    public float bladeFlarePop = 1.35f;                             // [2026-11-29]
    [Tooltip("패리: 이 그림 번호(0부터)가 되면 빛이 나옴 — 칼을 살짝 뽑아 날이 드러나는 그림")]
    public int parryFlareFrame = 2;                                 // [2026-11-29]
    [Tooltip("패리 그림마다 빛 자리 (원본 그림 그대로 볼 때, 그림 기준점에서 유닛). 반전은 알아서 맞춤")]
    public Vector2[] parryFlarePoints;                              // [2026-11-29]
    [Tooltip("패리 빛이 떠 있는 시간(초)")]
    public float parryFlareLife = 0.6f;                             // [2026-11-29]
    [Tooltip("끄면 난무 차징 때 검날 십자 빛을 안 띄움 (패리 빛은 그대로)")]
    public bool chargeFlareOn = false;                              // [2026-11-29] 잠시 꺼 둠
    [Tooltip("켜면 차징 빛이 흐르지 않고 코등이(chargeGuardPoints)에 붙어 있음. 끄면 코등이 → 검집 입구로 흐름")]
    public bool chargeFlareAtGuard = true;                          // [2026-11-30]
    [Tooltip("켜면 차징 십자 빛이 줄어들지 않음: 0 에서 원래 크기로 커진 뒤(튀어 커졌다 줄기 없음) 차징이 끝날 때까지 그 크기 유지")]
    public bool chargeFlareHold = true;                             // [2026-11-30]
    [Tooltip("난무 차징 때만 쓸 십자 빛 (FX_SwordsmanBladeFlareCharge, 선이 긴 붉은 빛). 비우면 bladeFlareFx")]
    public GameObject chargeFlareFx;                                // [2026-11-29]
    [Tooltip("난무 차징: 이 그림 번호(0부터)가 시작될 때 코등이에서 빛이 출발")]
    public int chargeFlareFromFrame = 3;                            // [2026-11-29]
    [Tooltip("난무 차징: 이 그림 번호(0부터)가 시작될 때 검집 입구에 도착")]
    public int chargeFlareToFrame = 8;                              // [2026-11-29]
    [Tooltip("차징 그림마다 코등이 자리 (원본 그림 기준점에서 유닛)")]
    public Vector2[] chargeGuardPoints;                             // [2026-11-29]
    [Tooltip("차징 그림마다 검집 입구 자리 (원본 그림 기준점에서 유닛)")]
    public Vector2[] chargeMouthPoints;                             // [2026-11-29]
    [Tooltip("도착한 뒤 줄어들며 사라지는 시간(초)")]
    public float chargeFlareFadeTime = 0.3f;                        // [2026-11-29]

    [Header("[ 난무 차징 화면 붉어짐 (2026-11-30) ]")]
    [Tooltip("화면 전체를 덮는 색 캔버스 (UI_SwordsmanChargeTint, 안에 Image 하나). 비우면 화면 안 붉어짐")]
    public GameObject chargeTintPrefab;                             // [2026-11-30]
    [Tooltip("덮는 색 (알파는 아래 최대 알파가 정함)")]
    public Color chargeTintColor = new Color(1f, 0f, 0f, 1f);      // [2026-11-30]
    [Tooltip("처음 나타날 때 알파 (0.04 = 4%). 차징 십자 빛이 나타날 때(chargeFlareFromFrame 그림 시작) 이 값으로 시작")]
    [Range(0f, 1f)] public float chargeTintStartAlpha = 0.04f;     // [2026-11-30]
    [Tooltip("절정 알파 (0.12 = 12%). 검을 뽑는 차징 그림의 마지막 그림이 시작될 때 도달 → 차징이 끝날 때까지 유지, 이동하기 시작하면 빠짐. 화면 가운데는 투명하고 가장자리만 붉음(UI_SwordsmanChargeTint 의 비네트 그림)")]
    [Range(0f, 1f)] public float chargeTintMaxAlpha = 0.12f;       // [2026-11-30] 0.3 → 0.12
    [Tooltip("이동하기 시작할 때 · 파훼될 때 · 패턴이 중간에 끊길 때 이 시간(초) 동안 빠짐")]
    public float chargeTintFadeOut = 0.3f;                          // [2026-11-30]
    [Tooltip("난무 피해가 들어가는 순간 번쩍일 때 알파")]
    [Range(0f, 1f)] public float chargeTintFlashAlpha = 0.35f;     // [2026-11-30]
    [Tooltip("번쩍인 뒤 사라지는 시간(초)")]
    public float chargeTintFlashTime = 0.4f;                        // [2026-11-30]

    [Header("[ 경고 박스 (2026-11-29) ]")]
    [Tooltip("켜면 검사의 모든 경고(발도 · 난무 · 패리 반격)를 붉은 박스로 그림. 끄면 예전 경고(빛 선 · 경고 박스)")]
    public bool warnAsRedBox = true;                                // [2026-11-29]
    [Tooltip("붉은 박스 재질 (M_SwordsmanWarnBox, AdditiveFlow 알파 블렌딩)")]
    public Material warnBoxMaterial;                                // [2026-11-29]
    [Tooltip("박스 색 — HDR 인텐시티 2(= ×4), 알파 = 투명도(0.4 = 40%)")]
    [ColorUsage(true, true)] public Color warnBoxColor = new Color(4f, 0.32f, 0.2f, 0.4f);   // [2026-11-29]
    [Tooltip("박스 굵기 = 예전 경고선 굵기 × 이 값 (0.5 = 절반)")]
    public float warnBoxWidthRatio = 0.5f;                          // [2026-11-29]
    [Tooltip("[2026-11-29] 경고선 그림(T_SwordsmanWarnRay)은 심이 높이의 1/4 이라, 선 판 굵기를 이만큼 키워 보이는 심 굵기를 위 값에 맞춤")]
    public float warnRayQuadScale = 4f;                             // [2026-11-29]
    [Tooltip("[2026-11-29] 경고선 보이는 길이 배율 (판정 길이는 그대로, 그림만 늘림)")]
    public float warnLineLengthMul = 2f;                            // [2026-11-29]
    public Color parryColor = new Color(0.35f, 0.6f, 1f, 1f);
    public Color chargeColor = new Color(1f, 0.3f, 0.25f, 1f);
    public Color vulnerableColor = new Color(0.45f, 0.45f, 0.45f, 1f);
    public Color slashColor = new Color(1f, 1f, 1f, 0.95f);

    const int P_IAI = 0, P_WAVE = 1, P_PARRY = 2, P_RAMPAGE = 3;

    bool parrying, parried;

    protected override int GetPatternCount() => 4;

    protected override IEnumerator ExecutePattern(int index)
    {
        if (player == null) yield break;
        state = BossState.Attacking;
        rigid.velocity = new Vector2(0f, rigid.velocity.y);
        idleShowing = false;   // [2026-11-27] 대기 그림을 내리고 패턴이 그림/박스를 정함 (패리처럼 박스 색으로 보여 주는 패턴 그대로)
        ShowMotion(false);     // [2026-11-27]
        switch (index)
        {
            case P_IAI: yield return IaiPattern(); break;
            case P_WAVE: yield return WavePattern(); break;
            case P_PARRY: yield return ParryPattern(); break;
            default: yield return RampagePattern(); break;
        }
        ShowMotion(false);   // [2026-11-26]
        ResetBody();
        SetLabel("");
        UpdateIdleMotion(true);   // [2026-11-27] 패턴이 끝난 그 프레임에 바로 대기 그림으로 (박스가 한 프레임 비치지 않게)
    }

    // ───────────────────────── 대기 모션 (2026-11-27) ─────────────────────────
    // 패턴을 쓰지 않는 동안 idleOrder 순서(기본 1-2-3-2-1)로 그림을 idleFrameTime 마다 넘기며 반복. 퍼즈 중엔 멈춤
    float idleClock;
    bool idleShowing;

    protected override void Update()
    {
        turnCooldown = turnCooldownTime;   // [2026-11-29] 방향 전환 텀 (BossController.FlipTo 가 지킴)
        base.Update();
        UpdateIdleMotion(false);   // [2026-11-27]
    }

    void UpdateIdleMotion(bool ignoreState)
    {
        bool can = motion != null && idleFrames != null && idleFrames.Length > 0 && !IsDefeated && !rampageHidden
                   && (ignoreState || state != BossState.Attacking);
        if (!can) { idleShowing = false; return; }   // 패턴 중에는 패턴이 그림을 맡음
        if (!idleShowing) { idleShowing = true; idleClock = 0f; }
        if (!motion.enabled) ShowMotion(true);
        if (!ignoreState && !IsWorldPaused) idleClock += Time.deltaTime;
        bool useOrder = idleOrder != null && idleOrder.Length > 0;
        int n = useOrder ? idleOrder.Length : idleFrames.Length;
        int step = Mathf.FloorToInt(idleClock / Mathf.Max(0.01f, idleFrameTime)) % n;
        int f = useOrder ? idleOrder[step] : step;
        motion.sprite = idleFrames[Mathf.Clamp(f, 0, idleFrames.Length - 1)];
    }

    // ───────────────────────── 패턴 1 — 발도술 ─────────────────────────
    // 자세 → 발도를 3번 나눠서 하나씩: 매번 그 순간 플레이어 위치에 선이 나타나고(경고) 그 선을 벤다. 마지막은 강한 참격 (굵고 세게)
    IEnumerator IaiPattern()
    {
        // [2026-11-26] 그림이 연결돼 있으면 모션 타이밍대로
        if (motion != null && iaiFrames != null && iaiFrames.Length > 0 && iaiHitFrames != null && iaiHitFrames.Length > 0)
        {
            yield return IaiAnimated();
            yield break;
        }

        FacePlayer();
        SetLabel("발도술 자세", warnColor);
        yield return PausableWait(iaiStanceTime);

        int n = Mathf.Max(1, iaiDraws);
        for (int i = 0; i < n; i++)
        {
            bool final = i == n - 1;
            FacePlayer();
            Vector3 p = PlayerCenter();                                  // 지금 플레이어 위치
            float ang = Random.Range(-75f, 75f);
            float thick = final ? iaiFinalThickness : iaiLineThickness;
            float warn = final ? iaiFinalWarn : iaiDrawWarn;
            SetLabel(final ? "발도 — 강하게" : $"발도 {i + 1}/{n}", warnColor);
            if (UseRedBox()) WarnRedBox(p, iaiLineLength, ang, warn, OldWarnWidth(thick, UseWarnLight()));   // [2026-11-29] 붉은 박스
            else if (UseWarnLight()) RampageWarnLight(p, iaiLineLength, ang, warn, thick);   // [2026-11-27] 경고 박스 대신 붉은 빛 선
            else WarnBox(p, new Vector2(iaiLineLength, thick), ang, warn);
            yield return PausableWait(warn);

            SetLabel(final ? "발도!" : $"발도 {i + 1}/{n}", Color.white);
            PlayIaiSfx(final);   // [2026-12-02] 마지막 타는 더 세게
            if (!SpawnLineSlash(p, iaiLineLength, thick * 0.4f, ang))   // [2026-11-29] 일직선 참격 이펙트
                Shape(shapePrefab, p, new Vector2(iaiLineLength, thick * 0.4f), ang, slashColor, 4120, 0.1f, 0.2f);
            if (PlayerOnLine(p, ang, thick)) Hit(final ? iaiFinalDamage : iaiDamage, 0, final ? 7f : 4f, final ? 4f : 2f, PlayerCenter(), "Swordsman_Iai");
            if (!final) yield return PausableWait(iaiDrawGap);
        }
        yield return PausableWait(0.5f);
    }

    // [2026-11-26] 발도술 — 그림 모션판. 경고 프레임에서 플레이어 위치에 선, 베기 프레임에서 그 선을 벰
    IEnumerator IaiAnimated()
    {
        turnLocked = true;   // [2026-11-29] 발도 중엔 iaiTurnFrames 그림이 시작될 때만 돎
        SetLabel("발도술 자세", warnColor);
        ShowMotion(true);

        int n = iaiHitFrames.Length;
        int draw = 0;
        bool warned = false;
        float turnLeft = 0f;   // [2026-11-27] 0보다 크면 이 시간 뒤 플레이어 쪽으로 돎
        Vector3 p = Vector3.zero;
        float ang = 0f;
        for (int f = 0; f < iaiFrames.Length; f++)
        {
            if (f > 0 && iaiTurnFrames != null && System.Array.IndexOf(iaiTurnFrames, f) >= 0) FacePlayerForce();   // [2026-11-29] 1→2 · 6→7 그림 넘어갈 때만
            motion.sprite = iaiFrames[f];

            if (draw < n)
            {
                bool final = draw == n - 1;
                float thick = final ? iaiFinalThickness : iaiLineThickness;
                int hitF = iaiHitFrames[draw];

                // [2026-11-27] 경고: 베기(피해) iaiWarnLead 초 전에 그 순간 플레이어 위치로 (예전엔 iaiWarnFrames 그림에서)
                if (!warned)
                {
                    float remain = IaiTimeBetween(f, hitF);
                    if (remain <= iaiWarnLead)
                    {
                        IaiWarnNow(draw, n, remain, ref p, ref ang);
                        warned = true;
                    }
                }

                // 베기
                if (f == hitF)
                {
                    SetLabel(final ? "발도!" : $"발도 {draw + 1}/{n}", Color.white);
                    PlayIaiSfx(final);   // [2026-12-02] 마지막 타는 더 세게
                    if (!SpawnLineSlash(p, iaiLineLength, thick * 0.4f, ang))   // [2026-11-29] 일직선 참격 이펙트
                        Shape(shapePrefab, p, new Vector2(iaiLineLength, thick * 0.4f), ang, slashColor, 4120, 0.1f, 0.2f);
                    if (PlayerOnLine(p, ang, thick)) Hit(final ? iaiFinalDamage : iaiDamage, 0, final ? 7f : 4f, final ? 4f : 2f, PlayerCenter(), "Swordsman_Iai");
                    if (iaiSlashMeshes != null && draw < iaiSlashMeshes.Length && iaiSlashMeshes[draw] != null)   // [2026-11-27]
                    {
                        // [2026-11-27] 그림 기준점(Motion 위치)에 검흔 메쉬를 1:1 로. 그림이 화면에서 거울이면 검흔도 거울
                        bool mirrored = motion.flipX ^ (transform.localScale.x < 0f);   // [2026-11-27]
                        SpawnRampageSlashFx(draw, iaiSlashMeshes[draw], motion.transform.position, mirrored);   // [2026-11-27]
                    }
                    else SpawnIaiSlashFx(draw);   // [2026-11-26] 검 궤적 이펙트 (경고선이 아니라 보스 몸 앞)
                    draw++;
                    warned = false;
                    turnLeft = IaiFrameTime(f) + Mathf.Max(0f, iaiTurnDelay);   // [2026-11-27] 이 그림이 끝나고 잠깐 뒤 돌아봄
                }
            }

            // [2026-11-27] 그림 하나 보여 주는 동안 기다림 (돌아보기 예약 시간도 같이 셈, 시간 정지 중엔 멈춤)
            float ft = IaiFrameTime(f), el = 0f;
            while (el < ft)
            {
                if (!IsWorldPaused)
                {
                    el += Time.deltaTime;
                    // [2026-11-27] 그림 중간이라도 베기까지 iaiWarnLead 초 남으면 그때 경고
                    if (draw < n && !warned)
                    {
                        float remain = Mathf.Max(0f, ft - el) + IaiTimeBetween(f + 1, iaiHitFrames[draw]);
                        if (remain <= iaiWarnLead)
                        {
                            IaiWarnNow(draw, n, remain, ref p, ref ang);
                            warned = true;
                        }
                    }
                    if (turnLeft > 0f)
                    {
                        turnLeft -= Time.deltaTime;
                        if (turnLeft <= 0f) FacePlayer();
                    }
                }
                yield return null;
            }
        }
        turnLocked = false;   // [2026-11-29]
        ShowMotion(false);
    }

    // [2026-11-29] 돌기 제한(텀 · 잠금)을 무시하고 플레이어 쪽으로
    void FacePlayerForce()
    {
        if (player == null) return;
        FlipTo(player.position.x >= transform.position.x ? 1 : -1, true);
    }

    // [2026-11-26] 발도 검 궤적 이펙트 — 주인공 PlayerController.SpawnEffectPiece 와 같은 방식
    //   주인공 검 이펙트는 "왼쪽을 볼 때" 기준으로 만들어져 있음 → 보스가 오른쪽을 보면 거울 반전
    //   [2026-11-27] 난무에서도 씀: faceRight 를 주면 그 방향으로, keepRotation 이 false 면 회전 없이 좌우 반전만
    void SpawnIaiSlashFx(int draw, bool? faceRight = null, bool keepRotation = true)
    {
        if (iaiSlashFx == null || draw < 0 || draw >= iaiSlashFx.Length) return;
        EffectPiece piece = iaiSlashFx[draw];
        if (piece == null || piece.prefab == null) return;

        float s = iaiSlashFxScale;
        bool facingRight = faceRight ?? transform.localScale.x >= 0f;   // [2026-11-27]
        float front = facingRight ? -1f : 1f;                        // 오프셋 x 음수 = 앞쪽
        Vector3 origin = transform.position + Vector3.up * iaiSlashFxHeight;
        Vector3 pos = origin + new Vector3(piece.posOffset.x * front * s, piece.posOffset.y * s, piece.posOffset.z);

        GameObject anchor = new GameObject("IaiSlashFx");
        anchor.transform.position = pos;
        // [2026-11-27] z 는 키우지 않음: 이펙트 조각이 z -8 쯤에 있어서 같이 키우면 2D 카메라(z -10) 뒤로 넘어가 안 보임
        anchor.transform.localScale = new Vector3(s, s, 1f);
        GameObject fx = Instantiate(piece.prefab, anchor.transform);
        fx.transform.localPosition = Vector3.zero;
        fx.transform.localRotation = keepRotation ? Quaternion.Euler(0f, 0f, piece.rotationZ) : Quaternion.identity;   // [2026-11-27]

        // [2026-11-27] 보스 색 애니메이션으로 교체 (원본 애니메이션이 _tint 를 주황으로 덮어씀)
        if (iaiSlashControllers != null && draw < iaiSlashControllers.Length && iaiSlashControllers[draw] != null)
        {
            Animator an = fx.GetComponentInChildren<Animator>(true);
            if (an != null) an.runtimeAnimatorController = iaiSlashControllers[draw];
        }

        // [2026-11-27] 보스 색: '_base' · '_top' 조각만 보스 전용 재질로 바꿔 끼움 (주인공 이펙트 원본은 그대로)
        foreach (var r in fx.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.gameObject.name;
            if (n.EndsWith("_base")) SwapMat(r, iaiSlashBaseMats, draw);
            else if (n.EndsWith("_top")) SwapMat(r, iaiSlashTopMats, draw);
        }

        if (facingRight ^ piece.flipX)
        {
            // 앵커를 X -1 로 뒤집어 메쉬 궤적을 거울처럼. 파티클은 음수 스케일을 못 다루므로 다시 뒤집고 방향 값만 반전
            anchor.transform.localScale = new Vector3(-s, s, 1f);   // [2026-11-27] z 는 1 (위와 같은 이유)
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                Vector3 ls = ps.transform.localScale;
                ps.transform.localScale = new Vector3(-ls.x, ls.y, ls.z);
                var vel = ps.velocityOverLifetime;
                if (vel.enabled) { vel.xMultiplier *= -1f; vel.orbitalYMultiplier *= -1f; vel.orbitalZMultiplier *= -1f; vel.orbitalOffsetXMultiplier *= -1f; }
                var force = ps.forceOverLifetime;
                if (force.enabled) force.xMultiplier *= -1f;
                var rol = ps.rotationOverLifetime;
                if (rol.enabled) rol.zMultiplier *= -1f;
                var rbs = ps.rotationBySpeed;
                if (rbs.enabled) rbs.zMultiplier *= -1f;
                var psr = ps.GetComponent<ParticleSystemRenderer>();
                if (psr != null) psr.flip = new Vector3(1f - psr.flip.x, psr.flip.y, psr.flip.z);
            }
        }
        Destroy(anchor, piece.lifetime > 0f ? piece.lifetime : 1.2f);
    }

    // [2026-11-27] 목록의 i 번째 재질로 바꿈 (없으면 그대로)
    static void SwapMat(Renderer r, Material[] mats, int i)
    {
        if (mats == null || i < 0 || i >= mats.Length || mats[i] == null) return;
        r.sharedMaterial = mats[i];
    }

    // [2026-11-27] 난무로 공중에 있는 동안 중력 끄기 (원래 값 기억했다가 되돌림)
    float savedGravity = -1f;
    void SetFloating(bool on)
    {
        if (rigid == null) return;
        if (on && savedGravity < 0f)
        {
            savedGravity = rigid.gravityScale;
            rigid.gravityScale = 0f;
            rigid.velocity = Vector2.zero;
        }
        else if (!on && savedGravity >= 0f)
        {
            rigid.gravityScale = savedGravity;
            savedGravity = -1f;
        }
    }

    // [2026-11-26] 그림 한 장 시간 (모자라면 마지막 값, 없으면 0.1초)
    // [2026-11-27] 발도 경고를 지금 긋기 (그 순간 플레이어 위치 · 무작위 각도, remain 초 동안)
    void IaiWarnNow(int draw, int n, float remain, ref Vector3 p, ref float ang)
    {
        bool final = draw == n - 1;
        float thick = final ? iaiFinalThickness : iaiLineThickness;
        if (draw == 0) FacePlayer();   // [2026-11-27] 첫 베기 전만. 그 뒤는 휘두른 다음 iaiTurnDelay 뒤에 돎
        p = PlayerCenter();
        ang = Random.Range(-75f, 75f);
        SetLabel(final ? "발도 — 강하게" : $"발도 {draw + 1}/{n}", warnColor);
        if (remain > 0f)
        {
            if (UseRedBox()) WarnRedBox(p, iaiLineLength, ang, remain, OldWarnWidth(thick, UseWarnLight()));   // [2026-11-29] 붉은 박스
            else if (UseWarnLight()) RampageWarnLight(p, iaiLineLength, ang, remain, thick);   // [2026-11-27] 경고 박스 대신 붉은 빛 선
            else WarnBox(p, new Vector2(iaiLineLength, thick), ang, remain);
        }
    }

    float IaiFrameTime(int f)
    {
        if (iaiFrameTimes == null || iaiFrameTimes.Length == 0) return 0.1f;
        return Mathf.Max(0f, iaiFrameTimes[Mathf.Min(f, iaiFrameTimes.Length - 1)]);
    }

    // [2026-11-26] from 그림이 시작해서 to 그림이 시작할 때까지 시간
    float IaiTimeBetween(int from, int to)
    {
        float t = 0f;
        for (int i = from; i < to; i++) t += IaiFrameTime(i);
        return t;
    }

    /// <summary>[2026-12-03] 공격 전 준비 시간(선딜레이)을 k 배로 줄임 — 최종 보스방 하수인용 (원본 프리팹은 그대로).
    /// 발도: 자세 시간 + 마지막 베기 전까지의 '멈춰 있는 그림'(0.3초 이상)만 줄임. 빠른 동작 그림 · 베는 그림 · 끝 자세는 그대로.
    /// 검기: 준비 시간. 경고선이 뜨는 시점(베기 iaiWarnLead 초 전)은 그대로라 피할 시간은 같음</summary>
    public void ShortenWindup(float k)
    {
        k = Mathf.Clamp(k, 0.2f, 1f);
        if (k >= 0.999f) return;
        iaiStanceTime *= k;
        waveWindup *= k;
        if (iaiFrameTimes == null || iaiHitFrames == null || iaiHitFrames.Length == 0) return;
        iaiFrameTimes = (float[])iaiFrameTimes.Clone();
        int lastHit = 0;
        foreach (int h in iaiHitFrames) lastHit = Mathf.Max(lastHit, h);
        for (int i = 0; i < lastHit && i < iaiFrameTimes.Length; i++)
        {
            if (System.Array.IndexOf(iaiHitFrames, i) >= 0) continue;
            if (iaiFrameTimes[i] >= 0.3f) iaiFrameTimes[i] *= k;
        }
    }

    // ───────────────────────── 패턴 2 — 검기 ─────────────────────────
    IEnumerator WavePattern()
    {
        FacePlayer();
        SetLabel("검기", warnColor);
        PlaySfxAt(sfxWave, waveWindup);   // [2026-12-01] 휘두르는 소리의 타격 지점이 발사 그림에 오게 (준비 동작부터 깔림)

        // [2026-11-26] 모션: 발사 전 그림들을 준비 시간 동안 나눠 보여 줌 (그림이 없으면 예전처럼 기다리기만)
        bool anim = motion != null && waveFrames != null && waveFrames.Length > 0;
        int release = anim ? Mathf.Clamp(waveReleaseFrame, 0, waveFrames.Length - 1) : 0;
        if (anim)
        {
            ShowMotion(true);
            for (int i = 0; i < release; i++)
            {
                motion.sprite = waveFrames[i];
                yield return PausableWait(waveWindup / release);
            }
            if (release == 0) yield return PausableWait(waveWindup);
            motion.sprite = waveFrames[release];   // 이 그림이 나오는 순간 검기 발사
            if (waveFireAfterAnim)   // [2026-12-02] 휘두르는 그림을 끝까지 보여 준 뒤 발사
            {
                for (int i = release + 1; i < waveFrames.Length; i++)
                {
                    yield return PausableWait(waveAfterFrameTime);
                    motion.sprite = waveFrames[i];
                }
                yield return PausableWait(waveAfterFrameTime);
            }
        }
        else yield return PausableWait(waveWindup);

        Vector3 from = transform.position + new Vector3(waveSpawnOffset.x * lockedDir, waveSpawnOffset.y, 0f);   // [2026-11-30] 가슴 높이 조금 앞에 고정 (예전: 콜라이더 가운데 + 앞 0.8)
        Vector2 dir = (Vector2)(PlayerCenter() + Vector3.up * waveAimRaise - from);   // 지금 플레이어 위치로 (이후 추격 없음) · [2026-12-02] 조금 위를 겨눔
        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        GameObject wave = waveFxPrefab != null
            ? SpawnWaveFx(from, ang, dir.x < 0f)   // [2026-11-27] 소드 아우라 등 프리팹
            : Shape(shapePrefab, from, waveSize, ang, new Color(0.75f, 0.95f, 1f, 0.95f), 4110, -1f, 0f);
        SpawnWaveSmoke(dir.x < 0f);   // [2026-11-30] 검기 반대편으로 연기
        SetLabel("");
        StartCoroutine(MoveWavePierce(wave, dir, waveSpeed, waveLife, waveHitRadius, waveDamage, "Swordsman_Wave"));   // [2026-11-27] 플레이어를 맞혀도 계속 날아감

        if (anim && waveFireAfterAnim) { yield return PausableWait(0.25f); ShowMotion(false); }   // [2026-12-02] 그림은 이미 다 나옴
        else if (anim)   // [2026-11-26] 발사 뒤 그림들
        {
            yield return PausableWait(waveAfterFrameTime);
            for (int i = release + 1; i < waveFrames.Length; i++)
            {
                motion.sprite = waveFrames[i];
                yield return PausableWait(waveAfterFrameTime);
            }
            ShowMotion(false);
        }
        else yield return PausableWait(0.4f);
    }

    // [2026-11-27] 검기 프리팹: 빈 운반체(날아가는 방향으로 회전)에 프리팹을 자식으로 붙임 → 회전 보정 · 크기 · 좌우 거울을 따로 줄 수 있음
    GameObject SpawnWaveFx(Vector3 from, float angleDeg, bool goingLeft)
    {
        GameObject carrier = new GameObject("SwordWave");
        carrier.transform.SetPositionAndRotation(new Vector3(from.x, from.y, 0f), Quaternion.Euler(0f, 0f, angleDeg));
        // [2026-11-27] 거울은 운반체 기준 '화면 위아래'로 하도록 중간 단계에서 (프리팹 루트는 X 로 -90° 눕혀져 있어 루트에서 뒤집으면 앞뒤(깊이)가 뒤집힘)
        GameObject flip = new GameObject("Flip");
        flip.transform.SetParent(carrier.transform, false);
        flip.transform.localPosition = new Vector3(waveFxOffset.x, (goingLeft && waveFxFlipWhenLeft ? -1f : 1f) * waveFxOffset.y, 0f);
        flip.transform.localScale = new Vector3(1f, goingLeft && waveFxFlipWhenLeft ? -1f : 1f, 1f);   // 180° 가까이 돌면 위아래가 뒤집히므로 되돌림
        GameObject fx = Instantiate(waveFxPrefab, flip.transform);
        fx.transform.localPosition = Vector3.zero;
        // [2026-11-27] 프리팹 루트 자체 회전(소드 아우라 = X -90°)을 지켜야 자식 SM_Crescent 등이 화면을 봄 (예전엔 덮어써서 옆으로 누움)
        fx.transform.localRotation = Quaternion.Euler(0f, 0f, waveFxRotation) * waveFxPrefab.transform.localRotation;
        fx.transform.localScale = waveFxPrefab.transform.localScale * waveFxScale;
        AlignViewParticles(fx, angleDeg, goingLeft && waveFxFlipWhenLeft);   // [2026-11-27] 화면을 보는 파티클(bloodplane · blood_sphere · 루트 빌보드)도 같이 돌리고 뒤집기
        if (waveFxEmitFirstNow)   // [2026-11-27]
        {
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.main.maxParticles != 1 || !ps.main.playOnAwake) continue;
                if (ps.particleCount == 0) ps.Emit(1);
            }
        }
        SetupWaveDistortTrail(fx, carrier.transform, angleDeg);   // [2026-11-27]
        live.Add(carrier);   // MoveProjectile 이 끝나면 지움 · 보스가 죽어도 정리
        return carrier;
    }

    // [2026-11-27] 검기 전용 이동: 기본 MoveProjectile 과 같지만 플레이어 · 벽 · 바닥을 뚫고 수명(waveLife) 끝까지 날아감 (waveStopAtWall 켜면 벽에서 멈춤)
    //   피해는 한 번만 (같은 검기에 여러 번 맞지 않게). 기본 함수는 다른 보스도 쓰므로 그대로 둠
    IEnumerator MoveWavePierce(GameObject g, Vector2 dir, float speed, float life, float hitRadius, float mul, string tag)
    {
        if (g == null) yield break;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        float t = 0f;
        bool hitDone = false;
        while (g != null && t < life)
        {
            if (!IsWorldPaused)
            {
                float dt = Time.deltaTime;
                t += dt;
                Vector3 next = g.transform.position + (Vector3)(dir * WaveSpeedAt(t, speed) * dt);   // [2026-11-30] 멈췄다 가속
                if (waveStopAtWall && WaveHitsWall(next, hitRadius * 0.5f)) break;   // [2026-11-27] 기본은 벽 · 바닥도 뚫고 수명 끝까지 날아감
                g.transform.position = next;
                g.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                if (!hitDone && PlayerInCircle(next, hitRadius))
                {
                    Hit(mul, dir.x < 0f ? -1 : 1, 5f, 2f, next, tag);
                    hitDone = true;   // 맞혀도 계속 날아감
                }
            }
            yield return null;
        }
        if (g != null) { live.Remove(g); Destroy(g); }
    }

    // [2026-11-30] 검기 반대편 연기: 오른쪽으로 쏘면 그대로(연기가 왼쪽), 왼쪽이면 Y 180° (대시 왼쪽 이펙트와 같은 방식)
    void SpawnWaveSmoke(bool goingLeft)
    {
        if (waveSmokeFx == null) return;
        Vector3 p = transform.position + new Vector3(waveSmokeOffset.x * lockedDir, waveSmokeOffset.y, 0f);
        GameObject g = Instantiate(waveSmokeFx, p, goingLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
        g.transform.localScale = waveSmokeFx.transform.localScale * waveSmokeScale;
    }

    // [2026-11-30] 검기 속도: waveHoldTime 동안 느리게(× waveHoldSpeedMul) → waveAccelTime 동안 가속(제곱 곡선) → top
    float WaveSpeedAt(float t, float top)
    {
        if (!waveDelayedLaunch) return top;
        float slow = top * Mathf.Clamp01(waveHoldSpeedMul);
        if (t < waveHoldTime) return slow;
        float u = waveAccelTime > 0.0001f ? Mathf.Clamp01((t - waveHoldTime) / waveAccelTime) : 1f;
        return Mathf.Lerp(slow, top, u * u);
    }

    // [2026-11-27] 검기 벽 판정: wallMask 에 플레이어 쪽 레이어가 섞여 있거나 플레이어에 벽 레이어 콜라이더가 붙어 있으면
    //   검기가 플레이어 몸에 닿는 순간 '벽'으로 보고 사라졌음 → 플레이어(와 그 자식) 콜라이더와 트리거는 빼고 판정
    static readonly Collider2D[] wallHits = new Collider2D[8];
    bool WaveHitsWall(Vector3 at, float r)
    {
        int n = Physics2D.OverlapCircleNonAlloc(at, r, wallHits, wallMask);
        for (int i = 0; i < n; i++)
        {
            Collider2D c = wallHits[i];
            if (c == null || c.isTrigger) continue;
            if (player != null && (c.transform == player || c.transform.IsChildOf(player))) continue;
            if (c.attachedRigidbody != null && player != null && c.attachedRigidbody.transform == player) continue;
            return true;
        }
        return false;
    }

    // [2026-11-27] 검기 지나간 자리 공간 왜곡: 프리팹 안에서 '월드 공간 + 거리당 뿌림' 파티클(wave_distort)을 찾아
    //   ① 왜곡 무늬를 날아가는 반대 방향으로 흐르게 (_NoiseSpeed, 이 파티클에만)
    //   ② 검기 본체에서 떼어 내 따라가게 함 → 검기가 벽 · 플레이어에 닿아 지워져도 남은 왜곡이 자연스럽게 사라짐
    static readonly int NoiseSpeedId = Shader.PropertyToID("_NoiseSpeed");
    static readonly int NoiseAngleId = Shader.PropertyToID("_NoiseAngle");   // [2026-11-27] SG_ScreenDistort 노이즈 무늬 회전(도)
    void SetupWaveDistortTrail(GameObject fx, Transform carrier, float angleDeg)
    {
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
            if (ps.emission.rateOverDistanceMultiplier <= 0f) continue;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                var mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                // [2026-11-27] 노이즈 무늬(타일링)를 검기 각도만큼 돌림 → 돌린 좌표에서 X = 날아가는 방향이므로 흐름은 (-1, 0)
                mpb.SetFloat(NoiseAngleId, angleDeg);
                mpb.SetVector(NoiseSpeedId, new Vector4(-1f, 0f, 0f, 0f) * waveDistortSpeed);   // [2026-11-27]
                r.SetPropertyBlock(mpb);
            }
            Vector3 offset = ps.transform.position - carrier.position;
            ps.transform.SetParent(null, true);
            live.Add(ps.gameObject);
            StartCoroutine(FollowThenFade(ps, carrier, offset));
        }
    }

    IEnumerator FollowThenFade(ParticleSystem ps, Transform carrier, Vector3 offset)
    {
        while (ps != null && carrier != null)
        {
            ps.transform.position = carrier.position + offset;
            yield return null;
        }
        if (ps == null) yield break;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // 더 뿌리지 않고 남은 알만 사라지게
        yield return PausableWait(ps.main.startLifetime.constantMax + 0.1f);
        if (ps != null) { live.Remove(ps.gameObject); Destroy(ps.gameObject); }
    }

    // [2026-11-27] 화면을 보는(Render Alignment = View) 메쉬 파티클은 부모 회전 · 거울을 무시함
    //   → 검기가 왼쪽으로 날 때 SM_Crescent 는 뒤집히는데 bloodplane 은 그대로라 투명해지는 끝자락이 반대쪽에 옴
    //   그래서 같은 효과를 파티클 쪽에 직접 줌:
    //   오른쪽: 날아가는 각도만큼 굴림 / 왼쪽(거울): (각도 R(θ) × 위아래 거울) = (좌우 거울 후 θ-180° 굴림)
    //   좌우 거울 = 렌더러 Flip X 를 뒤집음 (1 ↔ 0).
    //   [2026-11-27] 빌보드 파티클(소드 아우라 루트)과 3D 회전 파티클(blood_sphere)도 같이 맞춤 → 무늬(타일링) 각도가 검기를 따라감
    //     3D 회전: 지금 회전 위에 '화면 기준 굴림'을 얹은 회전을 다시 X·Y·Z 값으로 풀어서 넣음
    //     거울: 메쉬 안에서 '화면 X'에 해당하는 축을 찾아 그 축의 Flip 을 뒤집음
    //     Flip Rotation(일부만 반대로 도는 설정)이 0 · 1 이 아니면 맞출 수 없어 건너뜀
    void AlignViewParticles(GameObject fx, float angleDeg, bool mirrored)
    {
        float roll = Mathf.DeltaAngle(0f, mirrored ? angleDeg - 180f : angleDeg);
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r == null || r.alignment != ParticleSystemRenderSpace.View) continue;
            if (r.renderMode != ParticleSystemRenderMode.Mesh && r.renderMode != ParticleSystemRenderMode.Billboard) continue;   // [2026-11-27] 빌보드도
            var main = ps.main;
            float fr = main.flipRotation;   // [2026-11-27]
            if (fr > 0.001f && fr < 0.999f) continue;
            float s = fr >= 0.999f ? -1f : 1f;   // 전부 반대로 도는 설정이면 넣는 값도 부호를 바꿔야 같은 방향이 됨

            if (!main.startRotation3D)
            {
                if (mirrored) { Vector3 f = r.flip; f.x = 1f - f.x; r.flip = f; }
                // 파티클 회전은 양수가 시계 방향 → 반시계로 θ 만큼 돌리려면 빼 줌
                float d = s * roll * Mathf.Deg2Rad;   // [2026-11-27]
                var sr = main.startRotation;
                if (sr.mode == ParticleSystemCurveMode.Constant)
                    main.startRotation = sr.constant - d;
                else if (sr.mode == ParticleSystemCurveMode.TwoConstants)
                    main.startRotation = new ParticleSystem.MinMaxCurve(sr.constantMin - d, sr.constantMax - d);
                continue;
            }

            // [2026-11-27] 3D 회전 (상수일 때만)
            if (main.startRotationX.mode != ParticleSystemCurveMode.Constant ||
                main.startRotationY.mode != ParticleSystemCurveMode.Constant ||
                main.startRotationZ.mode != ParticleSystemCurveMode.Constant) continue;
            Vector3 e = new Vector3(main.startRotationX.constant, main.startRotationY.constant, main.startRotationZ.constant) * (Mathf.Rad2Deg * s);
            Quaternion q0 = Quaternion.Euler(-e);                          // 파티클 회전 값 → 실제 보이는 회전 (2D 와 같이 부호 반대)
            Quaternion q = Quaternion.Euler(0f, 0f, roll) * q0;            // 화면 기준으로 θ 굴림
            Vector3 ne = q.eulerAngles;
            ne = new Vector3(-Mathf.DeltaAngle(0f, ne.x), -Mathf.DeltaAngle(0f, ne.y), -Mathf.DeltaAngle(0f, ne.z)) * (Mathf.Deg2Rad * s);
            main.startRotationX = ne.x;
            main.startRotationY = ne.y;
            main.startRotationZ = ne.z;
            if (mirrored)
            {
                Vector3 a = Quaternion.Inverse(q0) * Vector3.right;   // 화면 X 가 메쉬 안에서 어느 축인지
                Vector3 f = r.flip;
                float ax = Mathf.Abs(a.x), ay = Mathf.Abs(a.y), az = Mathf.Abs(a.z);
                if (ax >= ay && ax >= az) f.x = 1f - f.x;
                else if (ay >= az) f.y = 1f - f.y;
                else f.z = 1f - f.z;
                r.flip = f;
            }
        }
    }

    // [2026-11-26] 모션 그림 켜기 ↔ 박스 켜기
    void ShowMotion(bool on)
    {
        if (motion == null) return;
        CaptureMotionBase();   // [2026-11-27]
        motion.enabled = on;
        if (body != null) body.enabled = !on;
        if (!on) ResetMotionPose();   // [2026-11-27] 난무에서 옮기고 기울인 것 되돌림
    }

    // [2026-11-27] Motion 의 원래 위치 · 반전 (난무 베기 자세가 바꾸므로 기억해 둠)
    bool motionBaseCaptured;
    Vector3 motionBasePos;
    bool motionBaseFlip;
    void CaptureMotionBase()
    {
        if (motionBaseCaptured || motion == null) return;
        motionBasePos = motion.transform.localPosition;
        motionBaseFlip = motion.flipX;
        motionBaseCaptured = true;
    }
    void ResetMotionPose()
    {
        if (motion == null || !motionBaseCaptured) return;
        motion.transform.localPosition = motionBasePos;
        motion.transform.localRotation = Quaternion.identity;
        motion.flipX = motionBaseFlip;
    }

    // [2026-11-27] 난무 순간이동 때: 6장 × (그대로 / 좌우반전) 중 칼날 각도가 참격선(angleDeg)에 가장 가까운 그림을 고르고,
    //   칼날 중심(그림 기준점)을 선 위의 점 p 에 맞춘다. 그림은 기울이지 않음 (2026-11-27 수정)
    //   [2026-11-27] 고른 그림 번호를 돌려주고, 화면에 거울(좌우 반전)로 보이는지 mirrored 로 알려 줌 (못 고르면 -1)
    int ShowSlashPose(Vector3 p, float angleDeg, out bool mirrored)
    {
        mirrored = false;
        if (motion == null) return -1;
        if (rampageSlashPoses == null || rampageSlashPoses.Length == 0) { ShowMotion(false); return -1; }   // 자세 그림이 없으면 박스로
        ShowMotion(true);
        float rootSign = transform.localScale.x < 0f ? -1f : 1f;
        bool rootMirror = rootSign < 0f;
        int best = 0; bool bestFlip = motionBaseFlip; float bestD = 999f;
        for (int i = 0; i < rampageSlashPoses.Length; i++)
        {
            if (rampageSlashPoses[i] == null) continue;
            float native = (rampageSlashAngles != null && i < rampageSlashAngles.Length) ? rampageSlashAngles[i] : 0f;
            for (int k = 0; k < 2; k++)
            {
                bool flip = k == 1;
                float shown = (flip ^ rootMirror) ? -native : native;   // 거울이 되면 각도가 뒤집힘
                float d = Mathf.Repeat(angleDeg - shown + 90f, 180f) - 90f;   // 선은 방향이 없으니 180° 주기
                if (Mathf.Abs(d) < Mathf.Abs(bestD)) { bestD = d; best = i; bestFlip = flip; }
            }
        }
        motion.sprite = rampageSlashPoses[best];
        motion.flipX = bestFlip;
        motion.transform.position = new Vector3(p.x, p.y, motion.transform.position.z);
        motion.transform.localRotation = Quaternion.identity;   // [2026-11-27] 각도는 틀지 않음
        mirrored = bestFlip ^ rootMirror;
        return best;
    }

    // [2026-11-27] 난무 검흔: 보스 색 참격 이펙트를 띄우고 base · edge · top 메쉬를 그 자세용 검흔 메쉬로 바꿔 끼움.
    //   메쉬 원점 = 자세 그림 기준점(칼날 중심) → 같은 점 p 에 1:1 크기로 놓으면 그림 속 검과 겹침. 그림이 거울이면 같이 거울.
    //   [2026-11-27] 발도 검흔(SM_MidBossIai)도 이 함수를 씀 (원점 = 발도 그림 기준점)
    void SpawnRampageSlashFx(int fxIdx, Mesh mesh, Vector3 p, bool mirrored)
    {
        if (iaiSlashFx == null || fxIdx < 0 || fxIdx >= iaiSlashFx.Length) return;
        EffectPiece piece = iaiSlashFx[fxIdx];
        if (piece == null || piece.prefab == null || mesh == null) return;

        GameObject anchor = new GameObject("RampageSlashFx");
        anchor.transform.position = new Vector3(p.x, p.y, 0f);
        float bodyScale = Mathf.Abs(transform.localScale.x);   // [2026-12-01] 보스 크기를 바꿔도 검흔이 그림 속 칼과 겹치게
        anchor.transform.localScale = new Vector3(mirrored ? -bodyScale : bodyScale, bodyScale, 1f);
        GameObject fx = Instantiate(piece.prefab, anchor.transform);
        fx.transform.localPosition = Vector3.zero;
        fx.transform.localRotation = Quaternion.identity;
        ApplyBossSlashLook(fx, fxIdx);

        float rootScale = Mathf.Abs(fx.transform.localScale.x) > 1e-4f ? Mathf.Abs(fx.transform.localScale.x) : 1f;
        foreach (MeshFilter mf in fx.GetComponentsInChildren<MeshFilter>(true))
        {
            string n = mf.gameObject.name;
            if (n.EndsWith("_base") || n.EndsWith("_edge") || n.EndsWith("_top"))
            {
                mf.sharedMesh = mesh;
                Transform t = mf.transform;
                t.localPosition = new Vector3(0f, 0f, t.localPosition.z);   // 깊이(z)는 원래대로 (카메라 앞 · 조각끼리 앞뒤 순서)
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one / rootScale;                       // 메쉬 1칸 = 월드 1칸
            }
            else if (n.EndsWith("_glow")) mf.gameObject.SetActive(false);   // 주인공 궤적 모양 전용
        }
        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            ps.gameObject.SetActive(false);                                   // 빛 파티클 · 일그러짐도 주인공 궤적 자리에 맞춰져 있음
        Destroy(anchor, piece.lifetime > 0f ? piece.lifetime : 1.2f);
    }

    // [2026-11-27] 난무 마지막 텀: 그림 · 글자를 끄고 판정(콜라이더)도 끔. false 면 끈 것만 되돌림
    readonly List<Renderer> rampageHiddenRenderers = new List<Renderer>();
    readonly List<Collider2D> rampageHiddenColliders = new List<Collider2D>();
    bool rampageHidden;
    void SetRampageHidden(bool hide)
    {
        if (hide == rampageHidden) return;
        rampageHidden = hide;
        if (hide)
        {
            rampageHiddenRenderers.Clear(); rampageHiddenColliders.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.enabled && r != motion) { r.enabled = false; rampageHiddenRenderers.Add(r); }   // Motion 은 ShowMotion 이 맡음
            foreach (var c in GetComponentsInChildren<Collider2D>())
                if (c.enabled) { c.enabled = false; rampageHiddenColliders.Add(c); }
        }
        else
        {
            foreach (var r in rampageHiddenRenderers) if (r != null) r.enabled = true;
            foreach (var c in rampageHiddenColliders) if (c != null) c.enabled = true;
            rampageHiddenRenderers.Clear(); rampageHiddenColliders.Clear();
        }
    }

    // [2026-11-27] 난무: 지금 보이는 베기 자세 그림을 그 자리에 복사해 두고 time 초 뒤 지움 (보스는 이미 다음 자리로 감)
    //   그림 · 반전 · 재질(홀로그램 글리치) · 정렬 순서를 그대로 복사 → 여러 자세가 동시에 보임
    void LeavePoseAfterimage(float time)
    {
        if (time <= 0f || motion == null || !motion.enabled || motion.sprite == null) return;
        GameObject g = new GameObject("RampagePoseAfterimage");
        g.transform.SetPositionAndRotation(motion.transform.position, motion.transform.rotation);
        g.transform.localScale = motion.transform.lossyScale;   // 루트 좌우 반전(음수 X)까지 그대로
        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = motion.sprite;
        sr.flipX = motion.flipX;
        sr.flipY = motion.flipY;
        sr.color = motion.color;
        sr.sharedMaterial = motion.sharedMaterial;
        sr.sortingLayerID = motion.sortingLayerID;
        sr.sortingOrder = motion.sortingOrder;
        var mpb = new MaterialPropertyBlock();
        motion.GetPropertyBlock(mpb);
        sr.SetPropertyBlock(mpb);
        live.Add(g);                       // 보스가 죽으면 같이 정리
        StartCoroutine(RemoveAfter(g, time));
    }

    IEnumerator RemoveAfter(GameObject g, float time)
    {
        yield return PausableWait(time);   // 시간 정지 중엔 같이 멈춤
        if (g != null) { live.Remove(g); Destroy(g); }
    }

    // [2026-11-27] 난무 경고 빛 선: 참격선 위에 붉은 빛을 가로로 늘인 선. 가운데에서 양옆으로 빠르게 늘어난 뒤
    //   살짝 깜빡이며 유지, 끝나기 직전 밝게 번쩍하고 사라짐 (경고 박스와 같은 시간 동안)
    void RampageWarnLight(Vector3 center, float length, float angleDeg, float duration) { RampageWarnLight(center, length, angleDeg, duration, rampageThickness); }   // [2026-11-27]

    // [2026-11-29] 일직선 참격 이펙트: 선 가운데에 놓고 z 회전 = 선 각도, 크기 x = 길이 · y = 굵기. 왜곡 무늬도 선 각도로
    // [2026-12-02] 발도 베는 소리 — 마지막 타는 전용 소리(없으면 기존 소리) + 묵직한 소리를 겹침
    void PlayIaiSfx(bool final)
    {
        if (!final)   // [2026-12-02] 1 · 2타는 높이를 iaiPitch12 배로
        {
            PlaySfxPitch(sfxIaiUnsheath, iaiPitch12);
            PlaySfxPitch(sfxIai, iaiPitch12);
            return;
        }
        PlaySfx(sfxIaiUnsheath);   // [2026-12-02] 매 타 칼 뽑는 소리를 겹침
        PlaySfx(sfxIaiFinal != null && sfxIaiFinal.clip != null ? sfxIaiFinal : sfxIai);
        PlaySfx(sfxIaiFinalBoom);
    }
    float lineSlashSfxAt = -1f;   // [2026-12-02] 참격 소리를 마지막으로 튼 시각
    bool SpawnLineSlash(Vector3 center, float length, float thickness, float angleDeg)
    {
        // [2026-12-02] 난무는 8줄이 같은 순간에 베어서 같은 소리가 8번 겹쳤음 → 같은 순간에는 한 번만
        if (Time.unscaledTime - lineSlashSfxAt > 0.05f) { PlaySfx(sfxLineSlash); lineSlashSfxAt = Time.unscaledTime; }
        if (lineSlashFx == null) return false;
        center.z = 0f;
        GameObject g = Instantiate(lineSlashFx, center, Quaternion.Euler(0f, 0f, angleDeg));
        g.transform.localScale = new Vector3(Mathf.Max(0.01f, length * lineSlashLengthMul), Mathf.Max(0.01f, thickness * lineSlashWidthMul), 1f);
        var mpb = new MaterialPropertyBlock();
        foreach (var r in g.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (r.gameObject.name != "distort") continue;
            r.GetPropertyBlock(mpb);
            mpb.SetFloat("_NoiseAngle", angleDeg);
            r.SetPropertyBlock(mpb);
        }
        Destroy(g, Mathf.Max(0.1f, lineSlashLife));
        return true;
    }

    // [2026-11-29] 붉은 경고선 — 아처 스코프 십자선 같은 바늘 모양 선 하나(T_SwordsmanWarnRay), 경고 시간 동안 그대로 있다가 사라짐
    bool UseRedBox() { return warnAsRedBox && warnBoxMaterial != null; }

    // [2026-11-29] 예전에 화면에 보이던 경고선 굵기 (빛 선이면 빛 선 굵기, 아니면 경고 박스 굵기)
    float OldWarnWidth(float baseThickness, bool usedLight)
    {
        if (!usedLight) return baseThickness;
        return baseThickness * rampageWarnLightWidthRatio * (rampageWarnLightMaterial != null ? rampageWarnLightTexScale : 1f);
    }

    void WarnRedBox(Vector3 center, float length, float angleDeg, float duration, float oldWidth)
    {
        center.z = 0f;
        var go = new GameObject("Swordsman_WarnBox");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.sharedMaterial = warnBoxMaterial;
        lr.textureMode = LineTextureMode.Stretch;
        lr.numCapVertices = 0;
        lr.alignment = LineAlignment.View;
        lr.sortingLayerName = rampageLineSortingLayer;
        lr.sortingOrder = rampageLineSortingOrder;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        Vector3 dir = new Vector3(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad), 0f);
        length *= Mathf.Max(0.01f, warnLineLengthMul);   // [2026-11-29] 보이는 길이만 늘림
        lr.SetPosition(0, center - dir * length * 0.5f);
        lr.SetPosition(1, center + dir * length * 0.5f);
        lr.widthMultiplier = Mathf.Max(0.01f, oldWidth * warnBoxWidthRatio * Mathf.Max(0.01f, warnRayQuadScale));   // [2026-11-29] 십자선 같은 선 그림
        // 색: HDR 은 재질 색(_TintColor)으로, 투명도는 정점 알파로
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_TintColor", new Color(warnBoxColor.r, warnBoxColor.g, warnBoxColor.b, 1f));
        lr.SetPropertyBlock(mpb);
        lr.startColor = lr.endColor = new Color(1f, 1f, 1f, Mathf.Clamp01(warnBoxColor.a));
        live.Add(go);
        StartCoroutine(WarnRedBoxRoutine(go, Mathf.Max(0.05f, duration)));
    }

    IEnumerator WarnRedBoxRoutine(GameObject go, float duration)
    {
        yield return PausableWait(duration);
        if (go != null) { live.Remove(go); Destroy(go); }
    }

    bool UseWarnLight() { return rampageWarnAsLight && (rampageWarnLightMaterial != null || rampageLineMaterial != null); }   // [2026-11-27] 난무 · 발도 공용

    // [2026-11-27] 굵기 지정판 (발도에서도 씀): 보이는 빛 선 굵기 = baseThickness × rampageWarnLightWidthRatio
    void RampageWarnLight(Vector3 center, float length, float angleDeg, float duration, float baseThickness)
    {
        center.z = 0f;
        var go = new GameObject("Rampage_WarnLight");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        bool tex = rampageWarnLightMaterial != null;
        lr.sharedMaterial = tex ? rampageWarnLightMaterial : rampageLineMaterial;
        lr.textureMode = LineTextureMode.Stretch;   // 빛 텍스처를 선 길이에 맞춰 한 장 늘임
        lr.numCapVertices = tex ? 0 : 4;
        lr.alignment = LineAlignment.View;
        lr.sortingLayerName = rampageLineSortingLayer;
        lr.sortingOrder = rampageLineSortingOrder;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        live.Add(go);
        StartCoroutine(RampageWarnLightRoutine(lr, center, length, angleDeg, Mathf.Max(0.05f, duration), baseThickness));
    }

    IEnumerator RampageWarnLightRoutine(LineRenderer lr, Vector3 c, float length, float angleDeg, float duration, float baseThickness)
    {
        Vector3 dir = new Vector3(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad), 0f);
        float w = baseThickness * rampageWarnLightWidthRatio * (rampageWarnLightMaterial != null ? rampageWarnLightTexScale : 1f);
        float t = 0f;
        while (lr != null && t < duration)
        {
            float grow = Mathf.Clamp01(t / Mathf.Max(0.01f, rampageWarnLightGrowTime));
            float half = length * 0.5f * (1f - (1f - grow) * (1f - grow));   // 빠르게 늘어나다 천천히 멈춤
            lr.SetPosition(0, c - dir * half);
            lr.SetPosition(1, c + dir * half);
            float left = duration - t;
            float flash = left < 0.12f ? Mathf.Lerp(1.8f, 1f, left / 0.12f) : 1f;          // 베기 직전 번쩍
            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 30f);                                  // 살짝 일렁임
            Color col = rampageWarnLightColor * Mathf.Min(1f, pulse * flash);   // 정점 색은 1 을 못 넘음 → 번쩍임은 굵기로
            col.a = rampageWarnLightColor.a;
            lr.startColor = lr.endColor = col;
            lr.widthMultiplier = w * (left < 0.12f ? flash : 1f) * Mathf.Lerp(0.3f, 1f, grow);
            if (!IsWorldPaused) t += Time.deltaTime;
            yield return null;
        }
        if (lr != null) { live.Remove(lr.gameObject); Destroy(lr.gameObject); }
    }

    // [2026-11-27] 난무 순간이동 선 — 주인공 HoloCloneSkill.DrawLine 과 같은 방식 (선 하나, 흐려지며 가늘어짐)
    void DrawRampageLine(Vector3 a, Vector3 b)
    {
        if (rampageLineMaterial == null) return;
        a.z = 0f; b.z = 0f;
        var go = new GameObject("Rampage_Line");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, a); lr.SetPosition(1, b);
        lr.sharedMaterial = rampageLineMaterial;
        lr.widthMultiplier = rampageLineWidth;
        lr.numCapVertices = 2;
        lr.startColor = lr.endColor = rampageLineColor;
        lr.sortingLayerName = rampageLineSortingLayer;
        lr.sortingOrder = rampageLineSortingOrder;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        live.Add(go);
        StartCoroutine(FadeRampageLine(lr));
    }

    IEnumerator FadeRampageLine(LineRenderer lr)
    {
        float t = 0f;
        float life = Mathf.Max(0.01f, rampageLineLifetime);
        while (t < life && lr != null)
        {
            float k = 1f - t / life;
            Color c = rampageLineColor; c.a *= k;
            lr.startColor = lr.endColor = c;
            lr.widthMultiplier = rampageLineWidth * Mathf.Lerp(0.3f, 1f, k);
            if (!IsWorldPaused) t += Time.deltaTime;
            yield return null;
        }
        if (lr != null) { live.Remove(lr.gameObject); Destroy(lr.gameObject); }
    }

    // [2026-11-27] 보스 색 (애니메이션 · 재질) — 발도 · 난무 공용
    void ApplyBossSlashLook(GameObject fx, int idx)
    {
        if (iaiSlashControllers != null && idx < iaiSlashControllers.Length && iaiSlashControllers[idx] != null)
        {
            Animator an = fx.GetComponentInChildren<Animator>(true);
            if (an != null) an.runtimeAnimatorController = iaiSlashControllers[idx];
        }
        foreach (var r in fx.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.gameObject.name;
            if (n.EndsWith("_base")) SwapMat(r, iaiSlashBaseMats, idx);
            else if (n.EndsWith("_top")) SwapMat(r, iaiSlashTopMats, idx);
        }
    }

    // [2026-11-27] 프레임 시간 표에서 i 번째 (모자라면 마지막 값, 없으면 0.1초)
    // [2026-11-29] 패리 그림: 차례로 한 번 → 패리 시간이 남으면 마지막 그림 유지. 막는 순간(parried) 끝내고 마지막 그림으로 반격
    // [2026-12-02] 프레임 시간 합 (자세 그림이 다 나오는 데 걸리는 시간)
    static float TotalTime(float[] times, int frames)
    {
        float s = 0f;
        for (int i = 0; i < frames; i++) s += FrameTimeOf(times, i);
        return s;
    }

    IEnumerator ParryMotionWait(float duration, float armAt = 0f)
    {
        int n = parryFrames.Length, f = 0;
        float t = 0f, nextAt = FrameTimeOf(parryFrameTimes, 0);
        float flareT = -1f;   // [2026-11-29] 십자 빛이 뜬 뒤 지난 시간 (-1 = 아직 안 뜸)
        while (t < duration && !parried)
        {
            if (!IsWorldPaused) t += Time.deltaTime;
            if (!parrying && t >= armAt) parrying = true;   // [2026-12-02] 자세가 다 잡힌 뒤부터 패리
            while (f < n - 1 && t >= nextAt)
            {
                f++; nextAt += FrameTimeOf(parryFrameTimes, f);
                if (motion != null && parryFrames[f] != null) motion.sprite = parryFrames[f];
            }
            // [2026-11-29] 칼을 살짝 뽑는 그림에서 드러난 날 위에 십자 빛
            if (flareT < 0f && f >= parryFlareFrame && SpawnBladeFlare()) flareT = 0f;
            if (flareT >= 0f && bladeFlare != null)
            {
                if (!IsWorldPaused) flareT += Time.deltaTime;
                if (flareT >= parryFlareLife) KillBladeFlare();
                else PlaceBladeFlare(MotionPoint(PointOf(parryFlarePoints, f)), FlareEnvelope(flareT, parryFlareLife));
            }
            yield return null;
        }
        KillBladeFlare();   // [2026-11-29]
        if (parried && motion != null && parryFrames[n - 1] != null) motion.sprite = parryFrames[n - 1];
    }

    // [2026-11-28] 그로기 그림: 처음에 차례로 한 번 → groggyLoopFrom 부터 끝까지 반복 (또는 마지막 그림 유지)
    IEnumerator GroggyMotion(float duration)
    {
        int n = groggyFrames.Length, f = 0;
        float t = 0f, nextAt = FrameTimeOf(groggyFrameTimes, 0);
        bool looping = false;
        while (t < duration)
        {
            if (!IsWorldPaused) t += Time.deltaTime;
            while (t >= nextAt)
            {
                if (!looping && f < n - 1) { f++; nextAt += FrameTimeOf(groggyFrameTimes, f); }
                else
                {
                    int from = groggyLoopFrom;
                    if (from < 0 || from >= n - 1) { nextAt = float.MaxValue; break; }   // 마지막 그림 유지
                    looping = true;
                    f = f + 1 >= n ? from : f + 1;
                    nextAt += Mathf.Max(0.02f, groggyLoopFrameTime);
                }
                if (motion != null && groggyFrames[f] != null) motion.sprite = groggyFrames[f];
            }
            yield return null;
        }
    }

    static float FrameTimeOf(float[] times, int i)
    {
        if (times == null || times.Length == 0) return 0.1f;
        return Mathf.Max(0f, times[Mathf.Min(i, times.Length - 1)]);
    }

    // ── [2026-11-30] 난무 차징 화면 붉어짐 ──
    GameObject chargeTintGo;                 // 띄운 덮개 캔버스
    UnityEngine.UI.Image chargeTintImg;      // 그 안의 색 이미지
    Coroutine chargeTintFadeCo;

    void SetChargeTint(float a)
    {
        if (chargeTintPrefab == null) return;
        if (chargeTintGo == null)
        {
            chargeTintGo = Instantiate(chargeTintPrefab);
            chargeTintImg = chargeTintGo.GetComponentInChildren<UnityEngine.UI.Image>(true);
        }
        if (chargeTintFadeCo != null) { StopCoroutine(chargeTintFadeCo); chargeTintFadeCo = null; }
        if (chargeTintImg != null) { Color c = chargeTintColor; c.a = Mathf.Clamp01(a); chargeTintImg.color = c; }
    }

    // [2026-11-30] 차징 십자 빛이 나타날 때(from 그림 시작) 시작 알파 → 검을 뽑는 마지막 차징 그림 시작에 절정 → 그 뒤 유지
    //              (차징이 끝나 이동하기 시작하면 빠짐, 피해 순간 FlashChargeTint 로 따로 번쩍이고 사라짐)
    void UpdateChargeTint(float t)
    {
        float t0 = FrameStartOf(rampageChargeTimes, chargeFlareFromFrame);
        int last = (rampageChargeFrames != null && rampageChargeFrames.Length > 0) ? rampageChargeFrames.Length - 1 : chargeFlareToFrame;
        float tPeak = Mathf.Max(t0 + 0.05f, FrameStartOf(rampageChargeTimes, last));
        if (t < t0) return;                                       // 빛이 나오기 전엔 아무것도 안 띄움
        float k = Mathf.Clamp01((t - t0) / (tPeak - t0));
        SetChargeTint(Mathf.Lerp(chargeTintStartAlpha, chargeTintMaxAlpha, k));
    }

    // [2026-11-30] 피해 순간: 번쩍 → chargeTintFlashTime 동안 사라짐
    void FlashChargeTint()
    {
        if (chargeTintPrefab == null) return;
        SetChargeTint(chargeTintFlashAlpha);
        if (isActiveAndEnabled) chargeTintFadeCo = StartCoroutine(ChargeTintFadeOut(chargeTintFlashTime));
        else EndChargeTint(true);
    }

    void EndChargeTint(bool instant)
    {
        if (chargeTintGo == null) return;
        if (instant || !isActiveAndEnabled || chargeTintImg == null)
        {
            if (chargeTintFadeCo != null) { StopCoroutine(chargeTintFadeCo); chargeTintFadeCo = null; }
            Destroy(chargeTintGo); chargeTintGo = null; chargeTintImg = null;
            return;
        }
        if (chargeTintFadeCo == null) chargeTintFadeCo = StartCoroutine(ChargeTintFadeOut(chargeTintFadeOut));
    }

    IEnumerator ChargeTintFadeOut(float duration)   // [2026-11-30] 빠지는 시간을 받게
    {
        float a0 = chargeTintImg != null ? chargeTintImg.color.a : 0f;
        float d = Mathf.Max(0.01f, duration), k = 0f;
        while (k < d && chargeTintImg != null)
        {
            k += Time.deltaTime;
            Color c = chargeTintImg.color; c.a = a0 * (1f - Mathf.Clamp01(k / d)); chargeTintImg.color = c;
            yield return null;
        }
        if (chargeTintGo != null) Destroy(chargeTintGo);
        chargeTintGo = null; chargeTintImg = null; chargeTintFadeCo = null;
    }

    // 방이 잠시 꺼지거나 보스가 사라지면 덮개를 바로 지움
    void OnDisable() { chargeTintFadeCo = null; EndChargeTint(true); KillBladeFlare(); }   // [2026-11-30]
    protected override void OnDestroy() { EndChargeTint(true); base.OnDestroy(); }        // [2026-11-30]

    // ── [2026-11-29] 검날 십자 빛 ──
    GameObject bladeFlare;   // 지금 떠 있는 십자 빛 (한 번에 하나)
    bool chargeFlareDone;    // 난무 차징 빛이 한 번 지나갔는지

    // 그림 i 번째가 시작되는 시각 (FrameTimeOf 를 앞에서부터 더함)
    static float FrameStartOf(float[] times, int i)
    {
        float s = 0f;
        for (int k = 0; k < i; k++) s += FrameTimeOf(times, k);
        return s;
    }

    // 칸마다 적어 둔 점 (모자라면 마지막 값, 없으면 0)
    static Vector2 PointOf(Vector2[] pts, int i)
    {
        if (pts == null || pts.Length == 0) return Vector2.zero;
        return pts[Mathf.Clamp(i, 0, pts.Length - 1)];
    }

    // 원본 그림 기준 좌표 → 월드 위치 (Motion 그림이 좌우 반전이면 x 를 뒤집음. 보스 몸 반전은 Transform 이 알아서)
    Vector3 MotionPoint(Vector2 p)
    {
        if (motion == null) return transform.position;
        if (motion.flipX) p.x = -p.x;
        Vector3 w = motion.transform.TransformPoint(new Vector3(p.x, p.y, 0f));
        w.z = motion.transform.position.z;
        return w;
    }

    bool SpawnBladeFlare() => SpawnBladeFlare(bladeFlareFx);   // [2026-11-29]
    bool SpawnBladeFlare(GameObject fx)                          // [2026-11-29] 어떤 빛을 띄울지 고를 수 있게
    {
        KillBladeFlare();
        if (fx == null || motion == null) return false;
        bladeFlare = Instantiate(fx, motion.transform.position, Quaternion.identity);
        bladeFlare.transform.localScale = Vector3.zero;
        Destroy(bladeFlare, 8f);   // 혹시 안 지워져도 남지 않게
        return true;
    }

    void PlaceBladeFlare(Vector3 pos, float k)
    {
        if (bladeFlare == null) return;
        bladeFlare.transform.position = pos;
        bladeFlare.transform.localScale = Vector3.one * Mathf.Max(0f, bladeFlareScale * k);
    }

    void KillBladeFlare()
    {
        if (bladeFlare != null) Destroy(bladeFlare);
        bladeFlare = null;
    }

    // 크기 곡선: 0.06초 만에 pop 배로 커졌다가 0.15초에 1, 끝나기 0.2초 전부터 0으로 줄어듦
    float FlareEnvelope(float t, float life)
    {
        float k;
        if (t < 0.06f) k = Mathf.Lerp(0f, bladeFlarePop, t / 0.06f);
        else if (t < 0.15f) k = Mathf.Lerp(bladeFlarePop, 1f, (t - 0.06f) / 0.09f);
        else k = 1f;
        float fadeIn = Mathf.Min(0.2f, life * 0.4f);
        if (t > life - fadeIn) k *= Mathf.Clamp01((life - t) / Mathf.Max(0.01f, fadeIn));
        return k;
    }

    // 난무 차징: from 그림이 시작될 때 코등이에서 출발 → to 그림이 시작될 때 검집 입구 도착 → fade 동안 줄어들며 사라짐
    void UpdateChargeFlare(float t, int cf)
    {
        GameObject fx = chargeFlareFx != null ? chargeFlareFx : bladeFlareFx;   // [2026-11-29] 차징 전용 빛
        if (!chargeFlareOn || chargeFlareDone || fx == null ||   // [2026-11-29] 꺼져 있으면 안 띄움
            chargeGuardPoints == null || chargeGuardPoints.Length == 0) return;
        float t0 = FrameStartOf(rampageChargeTimes, chargeFlareFromFrame);
        float t1 = Mathf.Max(t0 + 0.05f, FrameStartOf(rampageChargeTimes, chargeFlareToFrame));
        if (t < t0) return;
        float fade = Mathf.Max(0.01f, chargeFlareFadeTime);
        if (!chargeFlareHold && t >= t1 + fade) { KillBladeFlare(); chargeFlareDone = true; return; }   // [2026-11-30] 유지면 차징 끝까지 둠
        if (bladeFlare == null && !SpawnBladeFlare(fx)) { chargeFlareDone = true; return; }   // [2026-11-29]
        float p = chargeFlareAtGuard ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - t0) / (t1 - t0)));   // [2026-11-30] 코등이 고정이면 0
        Vector3 pos = Vector3.Lerp(MotionPoint(PointOf(chargeGuardPoints, cf)), MotionPoint(PointOf(chargeMouthPoints, cf)), p);
        float a = t - t0, k;
        if (chargeFlareHold) k = Mathf.Clamp01(a / 0.06f);   // [2026-11-30] 커지기만 하고 줄어들지 않음
        else if (a < 0.06f) k = Mathf.Lerp(0f, bladeFlarePop, a / 0.06f);
        else if (a < 0.15f) k = Mathf.Lerp(bladeFlarePop, 1f, (a - 0.06f) / 0.09f);
        else k = 1f;
        if (!chargeFlareHold && t > t1) k *= 1f - (t - t1) / fade;
        PlaceBladeFlare(pos, k);
    }

    // [2026-11-26] 패턴이 중간에 끊겨도 모션이 남지 않게
    protected override void OnCooldownStart()
    {
        turnLocked = false;   // [2026-11-29] 발도가 중간에 끊겨도 잠금이 남지 않게
        StopSfx(parryVoice); StopSfx(chargeVoice); parryVoice = null; chargeVoice = null;   // [2026-12-01] 늦춰 튼 소리가 패턴이 끝난 뒤에 나오지 않게
        KillBladeFlare();   // [2026-11-29] 패턴이 끊겨도 십자 빛이 남지 않게
        EndChargeTint(false);   // [2026-11-30] 붉은 화면도 남지 않게
        SetRampageHidden(false);   // [2026-11-27]
        SetFloating(false);   // [2026-11-27]
        ShowMotion(false);
        base.OnCooldownStart();
    }

    // ───────────────────────── 패턴 3 — 패리 ─────────────────────────
    AudioSource parryVoice, chargeVoice;   // [2026-12-01] 늦춰 튼 소리 (패턴이 끊기면 취소)
    IEnumerator ParryPattern()
    {
        FacePlayer();
        SetLabel("패리", parryColor);
        parryVoice = PlaySfxAt(sfxParry, FrameStartOf(parryFrameTimes, parryFlareFrame));   // [2026-12-01] 칼날이 드러나는 그림에 맞춤
        SetBodyColor(parryColor);
        System.Func<bool> prev = health.invulnerable;
        parrying = false; parried = false;   // [2026-12-02] 자세 그림이 다 나오고 parryArmDelay 뒤에 켜짐 (ParryMotionWait / 아래)
        health.invulnerable = () => parrying || (prev != null && prev());

        bool parryAnim = motion != null && parryFrames != null && parryFrames.Length > 0 && parryFrames[0] != null;   // [2026-11-29]
        if (parryAnim)
        {
            ShowMotion(true);   // [2026-11-29] 패리 자세 그림 (mid_knight_parry)
            motion.sprite = parryFrames[0];
            motion.flipX = parryFlip ? !motionBaseFlip : motionBaseFlip;
            float armAt = TotalTime(parryFrameTimes, parryFrames.Length) + parryArmDelay;
            yield return ParryMotionWait(armAt + parryWindow, armAt);
        }
        else
        {
            yield return PausableWait(parryArmDelay);
            parrying = true;
            yield return WaitOrUntil(parryWindow, () => parried);
        }

        parrying = false;
        health.invulnerable = prev;
        if (!parried) { SetLabel(""); yield return PausableWait(0.3f); yield break; }

        // 반격: 보스 → 플레이어 방향의 선을 짧게 경고한 뒤 화면 가르기
        SetLabel("반격!", Color.white);
        PlaySfxAt(sfxCounter, counterWarnTime);   // [2026-12-01] 금속 타격음이 실제로 베는 순간에 오게
        FacePlayer();   // [2026-11-29] 방향 전환 텀 안이면 그대로
        Vector3 c = BodyCenter();
        Vector2 d = (Vector2)(PlayerCenter() - c);
        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        if (UseRedBox()) WarnRedBox(c, 80f, ang, counterWarnTime, OldWarnWidth(counterThickness, false));   // [2026-11-29] 붉은 박스
        else WarnBox(c, new Vector2(80f, counterThickness), ang, counterWarnTime);
        yield return PausableWait(counterWarnTime);   // 경고 동안은 패리 마지막 그림 그대로

        if (motion != null && counterSprite != null)
        {
            // [2026-11-29] 피해가 들어가는 순간 반격 그림 (mid_knight_slash 3번째)으로 — 경고선 방향으로 베게 좌우를 맞춤
            ShowMotion(true);
            motion.sprite = counterSprite;
            bool wantRight = d.x >= 0f;
            bool srcRight = counterSourceFacesRight;
            motion.flipX = (wantRight != srcRight) ^ (transform.localScale.x < 0f);
        }
        PlayScreenSlash(c, ang);
        if (!SpawnLineSlash(c, 80f, counterThickness * 0.35f, ang))   // [2026-11-29] 일직선 참격 이펙트
            Shape(shapePrefab, c, new Vector2(80f, counterThickness * 0.35f), ang, slashColor, 4120, 0.15f, 0.3f);
        if (PlayerOnLine(c, ang, counterThickness)) Hit(counterDamage, 0, 8f, 4f, PlayerCenter(), "Swordsman_Counter");
        yield return PausableWait(0.6f);
    }

    // 패리 중에 맞으면 반격 (피해는 invulnerable 로 0)
    public override void OnHit(int dir)
    {
        if (parrying) parried = true;
        base.OnHit(dir);
    }

    // ───────────────────────── 패턴 4 — 난무 ─────────────────────────
    IEnumerator RampagePattern()
    {
        FacePlayer();
        SetLabel("난무 차징 — 끊어라!", chargeColor);
        chargeVoice = PlaySfxAt(sfxCharge, FrameStartOf(rampageChargeTimes, chargeFlareFromFrame));   // [2026-12-01] 칼을 뽑기 시작하는 그림에 맞춤
        SetBodyColor(chargeColor);
        // [2026-11-27] 차징 모션
        bool chargeAnim = motion != null && rampageChargeFrames != null && rampageChargeFrames.Length > 0;
        int cf = 0;
        float nextAt = 0f;
        if (chargeAnim)
        {
            ShowMotion(true);
            motion.sprite = rampageChargeFrames[0];
            if (rampageChargeFlip) motion.flipX = !motionBaseFlip;   // [2026-11-27] 대기 때 바라보던 방향 그대로
            nextAt = FrameTimeOf(rampageChargeTimes, 0);
        }
        int hpStart = stats.currentHp;
        int need = Mathf.Max(1, Mathf.RoundToInt(stats.maxHp * rampageBreakRatio));
        bool broken = false;
        chargeFlareDone = false;   // [2026-11-29]
        float t = 0f;
        while (t < rampageChargeTime)
        {
            if (!IsWorldPaused) t += Time.deltaTime;
            while (chargeAnim && cf < rampageChargeFrames.Length - 1 && t >= nextAt)   // [2026-11-27] 시간 따라 다음 그림
            {
                cf++;
                motion.sprite = rampageChargeFrames[cf];
                nextAt += FrameTimeOf(rampageChargeTimes, cf);
            }
            if (chargeAnim) UpdateChargeFlare(t, cf);   // [2026-11-29] 검을 뽑으며 날을 타고 흐르는 빛
            UpdateChargeTint(t);   // [2026-11-30] 십자 빛과 같은 때에 화면이 붉어졌다 빠짐
            int dealt = hpStart - stats.currentHp;
            if (dealt >= need) { broken = true; break; }
            if (label != null) label.text = $"난무 차징 — 끊어라! {Mathf.Min(dealt, need)}/{need}";
            yield return null;
        }
        KillBladeFlare();   // [2026-11-29] 파훼되거나 차징이 끝나면 빛 지움

        if (broken)
        {
            EndChargeTint(false);   // [2026-11-30] 파훼되면 붉은 화면은 천천히 빠짐
            // 자세 붕괴 → 취약 (받는 피해 증가)
            SetLabel("자세 붕괴 — 취약", Color.white);
            StopSfx(chargeVoice, 0.05f); chargeVoice = null;   // 뽑는 소리가 깨지는 소리와 겹치지 않게
            PlaySfx(sfxBreak);   // [2026-12-01]
            SetBodyColor(vulnerableColor);
            bool groggyAnim = motion != null && groggyFrames != null && groggyFrames.Length > 0 && groggyFrames[0] != null;   // [2026-11-28]
            if (groggyAnim)
            {
                ShowMotion(true);   // [2026-11-28] 그로기 그림 (mid_knight_hit)
                motion.sprite = groggyFrames[0];
                motion.flipX = groggyFlip ? !motionBaseFlip : motionBaseFlip;
            }
            else ShowMotion(false);   // [2026-11-27] 그림이 없으면 회색 박스로
            System.Func<int, int> prev = health.damageAbsorber;
            health.damageAbsorber = dmg => Mathf.RoundToInt((prev != null ? prev(dmg) : dmg) * vulnerableDamageMul);
            if (groggyAnim) yield return GroggyMotion(vulnerableTime);   // [2026-11-28]
            else yield return PausableWait(vulnerableTime);
            health.damageAbsorber = prev;
            yield break;
        }

        // 실패 → 방을 날뛰며 참격선 8개 배치 (경고) → 동시 타격
        EndChargeTint(false);   // [2026-11-30] 검을 늘어뜨린 데까지만 붉고, 날뛰며 이동하기 시작하면 chargeTintFadeOut 동안 원래 화면으로
        SetLabel("난무", chargeColor);
        GetRoomBounds(out float left, out float right, out float floor, out float ceil);
        Vector3 roomC = new Vector3((left + right) * 0.5f, (floor + ceil) * 0.5f, 0f);
        float diag = Vector2.Distance(new Vector2(left, floor), new Vector2(right, ceil)) + 4f;
        var pts = new List<Vector3>(); var angs = new List<float>();
        float warnTotal = rampageLines * rampageHopTime + Mathf.Max(0f, rampageReappearDelay) + rampageWarnTime;   // [2026-11-27] 다시 나타나는 텀까지 경고에 포함
        SetFloating(true);   // [2026-11-27] 공중에 있는 동안 중력 끔
        Vector3 linePrev = transform.position + Vector3.up * 1.5f;   // [2026-11-27] 선 시작 = 출발할 때 몸 중심
        for (int i = 0; i < rampageLines; i++)
        {
            Vector3 p = new Vector3(Random.Range(left + 1.5f, right - 1.5f), Random.Range(floor + 1f, Mathf.Max(floor + 1.5f, ceil - 2f)), 0f);
            float a = Random.Range(-80f, 80f);
            pts.Add(p); angs.Add(a);
            if (i > 0) LeavePoseAfterimage(rampagePoseLinger - rampageHopTime);   // [2026-11-27] 앞 자세 그림은 원래 시간만큼 남김
            yield return Blink(p - Vector3.up * 1.5f, 0f);    // 그 자리로 튀어 감 (몸 중심이 선 위)
            DrawRampageLine(linePrev, p);   // [2026-11-27] 앞 자리 → 이번 자리 빨간 선
            linePrev = p;                   // [2026-11-27]
            int pose = ShowSlashPose(p, a, out bool poseMirrored);   // [2026-11-27] 참격선 각도에 맞는 베기 자세
            // [2026-11-27] 그 자세용 검흔 메쉬가 있으면 거기에 참격 이펙트를 입힘
            if (iaiSlashFx != null && iaiSlashFx.Length > 0 && pose >= 0 && rampageSlashMeshes != null && pose < rampageSlashMeshes.Length && rampageSlashMeshes[pose] != null)
            {
                SpawnRampageSlashFx(i % iaiSlashFx.Length, rampageSlashMeshes[pose], p, poseMirrored);
            }
            // 메쉬가 없으면 예전처럼 주인공 궤적 그대로 (각도는 그대로, 바라보는 쪽으로만 좌우 반전)
            else if (iaiSlashFx != null && iaiSlashFx.Length > 0)
            {
                bool lookRight = transform.localScale.x >= 0f;
                if (motion != null && motion.enabled)
                    lookRight = motion.flipX ^ (transform.localScale.x < 0f);   // 그림 원본은 왼쪽을 봄 → 거울이 되면 오른쪽
                SpawnIaiSlashFx(i % iaiSlashFx.Length, lookRight, false);
            }
            Shape(shapePrefab, p, new Vector2(2.2f, 0.15f), a, slashColor, 4120, 0.05f, 0.1f);   // 지나가며 긋는 짧은 칼선
            PlaySfx(sfxRampageLine);   // [2026-12-01] 붉은 선을 남기며 지나가는 바람 소리
            if (UseRedBox())   // [2026-11-29] 붉은 박스
                WarnRedBox(p, diag, a, warnTotal - i * rampageHopTime, OldWarnWidth(rampageThickness, UseWarnLight()));
            else if (UseWarnLight())   // [2026-11-27] 경고 박스 대신 붉은 빛 선
                RampageWarnLight(p, diag, a, warnTotal - i * rampageHopTime);
            else
                WarnBox(p, new Vector2(diag, rampageThickness), a, warnTotal - i * rampageHopTime);
            yield return PausableWait(rampageHopTime);
        }
        LeavePoseAfterimage(rampagePoseLinger - rampageHopTime);   // [2026-11-27]
        // [2026-11-27] 순서 변경: 사라진 채로 일제 참격(화면 가르기 + 피해)을 먼저 하고, 그 뒤에 바닥 위에 바로 나타남
        float footOffset = FootOffset();                       // 숨기기 전에 발밑 높이 계산 (콜라이더를 끄면 크기를 못 읽음)
        Vector3 landAt = GroundPointAt(roomC.x, floor, ceil, footOffset);   // [2026-11-27] 내려앉을 x 의 실제 바닥 위 (위에서 떨어지지 않게)
        ShowMotion(false);
        SetRampageHidden(true);
        if (body != null) body.enabled = false;
        SetLabel("", Color.white);
        yield return PausableWait(Mathf.Max(0f, rampageReappearDelay) + rampageWarnTime);   // 경고 빛 선이 다 켜진 채로 기다림

        PlayScreenSlashMulti(pts, angs);                  // 8줄이 동시에 화면을 가름
        FlashChargeTint();   // [2026-11-30] 피해 순간 붉은 화면이 번쩍이고 사라짐
        bool hit = false;
        for (int i = 0; i < pts.Count; i++)
        {
            if (!SpawnLineSlash(pts[i], diag, rampageThickness * 0.35f, angs[i]))   // [2026-11-29] 일직선 참격 이펙트
                Shape(shapePrefab, pts[i], new Vector2(diag, rampageThickness * 0.35f), angs[i], slashColor, 4120, 0.15f, 0.3f);
            if (!hit && PlayerOnLine(pts[i], angs[i], rampageHitThickness)) hit = Hit(rampageDamage, 0, 8f, 4f, PlayerCenter(), "Swordsman_Rampage");
        }
        yield return PausableWait(rampageAppearAfterSlash);   // [2026-11-27] 베고 난 뒤 잠깐 있다가 등장

        // [2026-11-27] 바닥에 바로 나타남 (중력을 켜기 전에 바닥 위 자리로 옮기고 속도 0)
        yield return Blink(landAt, 0f);
        SetRampageHidden(false);
        rigid.velocity = Vector2.zero;
        SetFloating(false);  // [2026-11-27] 바닥으로 돌아오면 중력 되돌림
        DrawRampageLine(linePrev, landAt + Vector3.up * 1.5f);   // [2026-11-27] 마지막 자리 → 나타난 자리
        FacePlayer();
        if (chargeAnim)   // [2026-11-27] 선 자세로 등장
        {
            ResetMotionPose();
            ShowMotion(true);
            motion.sprite = rampageChargeFrames[0];
            if (rampageChargeFlip) motion.flipX = !motionBaseFlip;   // [2026-11-27] 차징 그림이라 같이 뒤집음
        }
        yield return PausableWait(0.5f);
    }

    // [2026-11-27] 루트(발 기준점)에서 몸 콜라이더 바닥까지의 높이. 콜라이더가 없으면 0
    float FootOffset()
    {
        Collider2D best = null;
        foreach (var c in GetComponents<Collider2D>())
            if (c.enabled && !c.isTrigger) { best = c; break; }
        if (best == null) return 0f;
        return transform.position.y - best.bounds.min.y;
    }

    // [2026-11-27] x 위치에서 아래로 바닥을 찾아, 몸 바닥이 바닥 위에 딱 닿는 루트 위치를 돌려 줌
    Vector3 GroundPointAt(float x, float floorY, float ceilY, float footOffset)
    {
        float startY = Mathf.Min(ceilY - 0.2f, floorY + 6f);
        RaycastHit2D h = Physics2D.Raycast(new Vector2(x, startY), Vector2.down, 60f, wallMask);
        float gy = h.collider != null ? h.point.y : floorY;
        return new Vector3(x, gy + footOffset + 0.02f, 0f);
    }

    // [2026-12-02] 그로기 (최종 보스 성창): 패턴이 남긴 것 정리 + 난무 파훼 때와 같은 그로기 그림
    protected override void OnGroggyStart(float seconds)
    {
        turnLocked = false;
        KillBladeFlare();
        EndChargeTint(false);
        SetRampageHidden(false);
        SetFloating(false);
        CleanupLive();
        SetLabel("그로기", Color.white);
        if (motion != null && groggyFrames != null && groggyFrames.Length > 0 && groggyFrames[0] != null)
        {
            ShowMotion(true);
            motion.sprite = groggyFrames[0];
            motion.flipX = groggyFlip ? !motionBaseFlip : motionBaseFlip;
            StartCoroutine(GroggyMotion(seconds));
        }
        else { ShowMotion(false); SetBodyColor(vulnerableColor); }
    }

    protected override void OnGroggyEnd()   // [2026-12-02]
    {
        ShowMotion(false);
        ResetBody();
        SetLabel("");
    }

    protected override void OnTrueDeath()
    {
        ShowMotion(false);   // [2026-11-26]
        SetRampageHidden(false);   // [2026-11-27]
        SetFloating(false);  // [2026-11-27]
        parrying = false;
        base.OnTrueDeath();
        // [2026-12-01] 처치 그림 = 난무 파훼 때와 같은 그로기 포즈 (사라질 때까지 재생). base 가 코루틴을 모두 멈춘 뒤에 시작
        if (motion != null && groggyFrames != null && groggyFrames.Length > 0 && groggyFrames[0] != null)
        {
            ShowMotion(true);
            motion.sprite = groggyFrames[0];
            motion.flipX = groggyFlip ? !motionBaseFlip : motionBaseFlip;
            StartCoroutine(GroggyMotion(float.MaxValue));
        }
    }
}
