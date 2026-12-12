# Event Horizon 프로젝트 지도

> Claude 가 파일을 매번 처음부터 뒤지지 않도록 "어디에 무엇이 있는지"를 정리한 문서. (2026-11-24 처음 작성)
> **규칙: 파일을 추가 · 삭제 · 이동 · 이름 변경하면 이 문서의 해당 줄도 같은 작업에서 고친다.** (CLAUDE.md 참고)
> 경로는 모두 `EventHorizon/Assets/` 기준.

## 1. 씬

| 씬 | 역할 |
|---|---|
| `0.Scenes/intro.unity` | 첫 화면. `MainMenuController`(새 게임 → SampleScene), `SceneBGM`(인트로 곡) |
| `0.Scenes/SampleScene.unity` | 본 게임 전부. 방 프리팹을 바꿔 끼우는 방식. `BGM` 오브젝트에 `RoomBGM` · `StageSkyboxColor` |
| `_Test/**` | 시험용 씬 · 방 · 데이터. **단, `_Test/Room/Room_BossTest.prefab` 은 실제 1스테이지 보스방** (`3. Data/MapData/1S/bosstest.asset` 이 참조). 보스 코어 2개 겉모습 = 검사 `FX_FogSphere_Left`(참격 · 주황 림) · 궁수 `FX_FogSphere_Pierce`(관통 · 청보라). ([2026-11-28] 마법사 · 타격 코어 제거) 임시 사각형 그림은 꺼 둠. 부서지면 `BossCore.visual` 꺼짐 + `breakFx`(FX_CoreBreak_*) 생성 |

## 2. 게임 진행 흐름

```
StagePlan.asset (3. Data/MapData)        순서표: 튜토리얼 → 1S(로비 · 전투 7 · 중간보스 3 · 상점 2(6번째 · 12번째) · 보스) → 2S(로비 · 전투 3 · 상점 · 보스 · 엔딩)
  └ StageFlow (StagePlan.cs)             지금 몇 번째 칸인지 (CurrentEntry.group = "1S" / "2S")
MapManager (Map/Node)                    노드 지도 열기 → 칸 고르기 → MapRoomData 에서 방 하나 뽑기 (한 번 나온 방은 그 스테이지에서 다시 안 나옴)
RoomManager (Map/Room)                   방 프리팹 생성 · 플레이어 배치 · OnRoomLoaded 알림  ← BGM · 하늘색 · 증강 감독이 이걸 들음
Room → MonsterSpawner → Enemy            방 정리 → 문(Portal) 열림 → 다음 노드
BossController.OnTrueDeath               보스 처치 → BossSlowMotion(15% + 카메라 확대) → 끝난 뒤 증강 창
```

- 노드별 방 목록(`MapRoomData`): `3. Data/MapData/1S/` (graduateMap = 1S 전투방, MidBoss_* , ShopMap, bosstest), `3. Data/MapData/2S/` (CombatMap, ShopMap_2S, BossMap, MidBoss_Ending = 방 없음 → 건너뜀)
- 상점 방 목록(ShopMap · ShopMap_2S)은 `allowRepeat` 켜짐 → 한 스테이지에 상점 칸이 둘이어도 같은 상점 방이 다시 나옴
- 스테이지 켜고 끄기: 일시정지 화면 '스테이지 설정' (`StageSettingsWindow`)

## 3. 방 프리팹 (`1.Prefab/Room/`)

| 폴더 | 내용 |
|---|---|
| `1S/GradRoom_01~07` | 1스테이지(금서고) 예전 전투방. [2026-11-28] 전투 목록(graduateMap)에서 빠짐 — 지우지 않고 둠 |
| `1S/new/1S_new_1 · 1S_new_2 · 1S_new_3` | [2026-11-28] 1스테이지 전투방 (지금 나오는 전투방은 이 3개뿐, graduateMap). 조명 묶음 `VolumetricTest` 포함 |
| `2S/Room2S_01~06`, `Room2S_Boss` | 2스테이지(폐철장) 전투방 · 보스방. `Editor/Stage2RoomBuilder` 로 만듦. Room2S_02 = 쌍둥이 웅덩이(2026-11-25 새 구조, 메뉴 "2스테이지 Room2S_02만 다시 만들기"). Room2S_04 붕괴 계단 / 05 기둥 숲 / 06 고철 산 (2026-11-25, 메뉴 "2스테이지 새 전투방 만들기 (04~06)", 상자·회복 없음, 뒤 타일맵 없음, 발판 끝 2S_tile_1/3). 맨 위 오브젝트에 2S 전용 `RoomLighting`(빛줄기 없음). [2026-12-01] 아트팀 새 타일 시트 `4. Art/Environment/Stage2/2S_TillMap.png` + 타일 24개(`2S_TillMap/`) + 팔레트 `2S_TillMap 팔레트` (방에는 아직 안 씀), 2S 타일 충돌 방식 = 칸 |
| `Lobby/LobbyRoom` | **두 스테이지가 같이 쓰는 로비** (방 이름으로 스테이지 구분 불가 → StageFlow 로 구분). 금서고식 `RoomLighting` |
| `Shop/ShopRoom_1S`, `ShopRoom_2S` | 상점 방 |
| `MidBoss/midbossRoom/01_mid_boss` | 중간 보스 공용 방 (궁수 · 검사 중 코어 종류에 맞는 보스만 남김). `mid_boss_s01 · s02` 는 입장 코어가 있는 방 ([2026-11-28] 마법사 방 s03 제거) |
| `Tutorial/TutorialRoom` | 튜토리얼 방 (다시 만드는 옛 메뉴 실행 금지 — CLAUDE.md) |
| `Test/AugmentTestRoom` | 증강 시험 방 (F8) |

## 4. 적 · 보스

| 종류 | 위치 |
|---|---|
| 1스테이지 적 | `1.Prefab/Enemy/1S/1S_Atk · Dps · Ran01 · Ran02 · Spd` |
| 2스테이지 적 | `1.Prefab/Enemy/2S/Enemy_Atk · Dps · Ranged01 · Ranged02 · Spd` (+ `bullet`, `missile` 투사체) |
| 중간 보스 | `1.Prefab/Enemy/MidBoss/MidBoss_Archer · Swordsman` (1S · 2S 공용, [2026-11-28] 마법사 제거) |
| 중간 보스 이펙트 | [2026-12-01 팀원 작업에서 가져옴] `1.Prefab/Enemy/MidBoss/FX_Archer*` · `FX_Swordsman*` · `Sword Aura` · `UI_SwordsmanChargeTint` · `archer_pattern2smoke` · `FX_MageTimeAnchor`, `1.Prefab/Effect/Enemy/FX_ArcherLineWarnZone · FX_ArcherRainWarnZone · FX_BossSnipeBlast · FX_BossSnipeMark`(미래형 스코프), 재질 `4. Art/Materials/VFX/Enemy/`, 셰이더 `6. Shader/WarningZoneFade`, 검사 그림 `4. Art/Textures/Character/Enemy/mid_knight_*` · 검흔 메쉬 `4. Art/FBX/SM_MidBossSlash* · SM_MidBossIai*` |
| 1S 보스 | `1.Prefab/Enemy/1S/Boss1_IntroCutscene` |
| 2S 보스 | `1.Prefab/Enemy/2S/2boss` |
| 생성기 | `1.Prefab/Enemy/Spawner/1s/1sSp_*`, `Spawner/2s/2sSp_*` |
| 적 히트박스 | `1.Prefab/Hitbox/1S/`, `Hitbox/2S/2S_Enemy/`, `Hitbox/2S/2S_Boss/` (모두 투명 · 판정만) |
| 플레이어 무기 히트박스 | `1.Prefab/Hitbox/Player/` |
| 적 애니메이션 | `4. Art/Character/Enemy/Animations/Enemy.controller` = **틀**. 실제 적은 각자 override 컨트롤러를 써야 함 (예: `Stage2/Atk/2S_Attack.overrideController`) — 틀에 직접 연결하면 공격 판정 이벤트가 없어 공격을 못 함 |

- 2스테이지 적 크기: 프리팹 맨 위 크기(1.32 / 1.44) + `Enemy.spawnScale = 1.2` (히트박스 · 투사체 · 이펙트 · 공격 시작 거리에 곱함)
- 직선 사격형(직선 투사체 + `aimAtPlayer` 끔, 지금은 Enemy_Ranged02): 가로 선 위에 있을 때만 쏨 (`lineAttackMargin`)
- 수치(2026-11-24 밸런스): 1S 적 공격력 −25%, 2S 적 = 같은 역할 1S × 체력 1.3 · 공격력 1.2, 보스 · 중간 보스 체력 2배 · (2026-11-25) 공격력: 중간 보스 10.8→16, 1S 보스 15→22, 2S 보스 22→28

## 5. 증강 · 아이템

- 자세한 내용은 CLAUDE.md '증강 시스템'. 코드 `2.script/Augment/`, 데이터 `3. Data/ItemData/OBJ/<증강 이름>/`
- 증강 고르기 창: `1.Prefab/UI/Canvas/상점/AugmentOfferCanvas` + `AugmentOfferWindow` (두트윈 등장 · 선택 확대), 감독 `AugmentOfferDirector`(씬의 AugmentOffer 오브젝트)
- 증강 데이터의 `effects` 칸 = 기본 스탯(`StatBoostEffect`)만 남김. 회복은 과부하 키워드 증강만. 마이너스 스탯은 `limitText`(제한 줄)에 적음
- 효과 스크립트: `2.script/Item/Effect/`

## 6. 소리 (`5. Sound/`)

- BGM 실제 사용 파일: `5. Sound/BGM/Suno/*_Loop.ogg` (원본 mp3 는 같은 폴더). 시작 2초 페이드인 · 끝 3초 페이드아웃
- 제로포인트 소리: `5. Sound/SFX/퍼즈/` (발동 Pause_Start_Slowdown · 반복 Pause_ClockLoop.ogg(7초로 잘라 이음매 없게) · 해제 Pause_End_Rewind). PauseManager(SampleScene) 칸에 연결, 볼륨도 거기서
- 버튼 클릭 소리: `5. Sound/SFX/UI/UI_Click.ogg` — `Etc/Resources/UISoundSettings` 의 네 칸 모두 (상점 키보드 조작은 ShopWindow.Update 에서)
- 공용 효과음 `Etc/Resources/GameSfx.asset` (`GameSfx.cs`): 플레이어 피격 · 몬스터 스폰 · 몬스터 파괴 · 사이버웨어 선택 · 창 열림(UI_Button.mp3). 아이템 획득 소리는 `Etc/Resources/ItemPickupEffect` 의 sfx 칸 (Item_Pickup.ogg)
- 원거리 발사 소리: `5. Sound/SFX/전투/원거리 발사/` — Shot_1S_Orb(1S_Ran01·02) · Shot_2S_Line(Enemy_Ranged02 · Skill02 터렛) · Shot_2S_Cannon(Enemy_Ranged01, 포격 1발만 자름). 적은 Enemy.shootSfx, 터렛은 Skill 소환 칸 spawnSfx
- 바닥 스냅 스킬(Skill02 터렛 등): `Skill.snapToGround` → `FindGroundSpot`이 막힌 자리(벽 속 · 바닥 위 타일)를 피해 옆으로 최대 `maxSideShift`(3)까지 빈 바닥을 찾음. 필요 공간 `groundClearance`(0.8×1.8)
- 키워드 5개 특수 보상: `AugmentRuntime.Keyword5.cs` (잔상 → PlayerController.bonusJumps/bonusDashes, 몸 커짐 → LateBody 그림만, 3타 마무리 → Keyword5OnSwing). 연출 프리팹 = `Etc/Resources/KeywordFx/KW_*` (Editor/KeywordFxBuilder.cs, 메뉴 Tools/Event Horizon/키워드 연출 프리팹 다시 만들기, 없으면 자동 생성)
- 무기 교체 소리: `5. Sound/SFX/무기 교체/` Swap_Sword · Swap_Gauntlet(절반 자름) · Swap_Hammer — 각 WeaponData 의 swapSfx 칸
- 회복 소리 `SFX/전투/Player_Heal.ogg` (Stats.healSfx, HealWithEffect 에서) · 착지 소리 `SFX/이동/Player_Land.ogg` (PlayerController.landSfx, 0.3초 이상 떠 있었을 때만) — 둘 다 SampleScene 플레이어에 연결
  - 인트로 `Suno_Intro_Loop`, 튜토리얼 `Suno_Tutorial_Loop`, 1S `Suno_Lobby/Battle/Boss/MidBoss_Loop`, 2S `Suno_2S_Lobby/Battle/Boss_Loop`
- 곡 고르기: `RoomBGM` (방 종류 + StageFlow 묶음 "2S" 이면 2S 곡). 씬이 열린 첫 방은 처음부터, 같은 곡이면 이어서 반복
- mp3 → ogg 변환 시 **앨범 표지(영상 트랙)를 반드시 빼야 함** (`-map 0:a:0 -vn`). 빼지 않으면 유니티가 무음으로 읽음
- [2026-12-01] 보스 · 중간보스 효과음: `5. Sound/SFX/보스/Pixabay/Pix_*.mp3` 16개 (픽사베이, `Editor/BossSfxDownloader` 가 에디터 시작 때 받아 옴 · 메뉴 EventHorizon ▸ 보스 효과음 내려받기). 칸 = MidBoss_Archer · MidBoss_Swordsman 인스펙터의 '소리 (2026-12-01)' 묶음(`BossSfx`: 소리 · 음량 · 시작 위치 · 최대 길이), 처치음 = BossController.deathSfx. 재생은 `BossSfxVoice` (MidBossTestBase.cs 아래쪽)
- [2026-12-01] 빗소리 반복음 `5. Sound/SFX/기계_환경/Rain_Loop.wav` (24초, 이음매 없는 루프, 직접 합성, 폭우 버전). 아직 연결 안 됨 — 쓸 때 AudioSource 의 Loop 를 켜고, 가져오기 설정은 Vorbis 압축 권장
- [2026-12-02] 소리를 키운 사본 `5. Sound/SFX/보스/Pix_RopeLeatherTension2_Loud.wav` · `Pix_SawBladeRiser_Loud.wav` · `Pix_ComputerProcessing01_Loud.wav` (원본이 너무 작아 음량 칸 최대 1로도 안 들려서 +15 · +13 · +7dB, 리미터로 피크 -1dB). 궁수 sfxDraw · sfxDrawRiser · sfxScopeLock 에 연결. Pixabay 원본은 그대로
- [2026-12-02] 카드 등장음 `5. Sound/SFX/UI/Card_Appear.ogg` — 같은 날 요청으로 연결을 뺌 (GameSfx.asset cardAppear 비움, AugmentOfferWindow 호출 줄 주석). 파일 · GameSfx.CardAppear() 는 남아 있음
- [2026-12-02] 2S 근접 적 공격 소리 `5. Sound/SFX/전투/Enemy_Spd_Swish.wav` · `Enemy_Atk_Slash.wav` · `Enemy_Impact.wav` (받은 소리의 앞 무음을 잘라 정점을 앞으로). Enemy.attackSfx 칸 — Spd: Swish / Atk: Slash + Impact / Dps: Enemy_Dps_Impact.wav (Impact 를 3반음 낮춘 것)
- [2026-12-02] 2스테이지 원거리 적 탄 · 포탄 그림 `4. Art/Textures/VFX/Projectile/bullet_2S.png` (받은 그림을 좌우 반전 — 앞이 오른쪽, 기존 bullet.png 와 같은 421×213 · 300ppu). `1.Prefab/Enemy/2S/bullet.prefab` · `missile.prefab` 에 연결. 기존 bullet.png 는 남김
- [2026-12-02] 2스테이지 문 그림 `4. Art/Textures/Object/Door/door_2S.png` (1장, 고정 그림). 2S 방 7개(Room2S_01~04·06, LobbyRoom_2S, ShopRoom_2S)의 door 인스턴스에서 그림 · 닫힘/열림 그림을 덮어쓰고 열림 애니메이션을 끔. 공용 `1.Prefab/item/EtcOBJ/door.prefab` 의 기본 그림(doorsprit.png 13장)은 그대로
- [2026-12-02] 1S 원거리 적 발사 소리 `5. Sound/SFX/전투/원거리 발사/Shot_1S_SMG.wav` (받은 SMG 소리에서 한 발 0.28초만 잘라냄, 원본 Shot_1S_SMG_원본.mp3 같은 폴더). 1S_Ran01 · Ran02 의 shootSfx. 이전 Shot_1S_Orb.ogg 는 남김
- [2026-12-02] 검사 그로기(자세 붕괴) 소리 `5. Sound/SFX/보스/Sword_Breaking.mp3` (받은 파일). MidBoss_Swordsman 의 sfxBreak
- [2026-12-02] 난무 붉은 선 소리 `5. Sound/SFX/보스/Collide_Fight.mp3` (받은 파일, 5초 중 첫 타격 0.22초만 씀). MidBoss_Swordsman 의 sfxRampageLine 칸에 연결. 아래 Rampage_Dash_Wind.wav 는 이제 안 씀(파일은 남김)
- [2026-12-01] 난무 붉은 선 바람 소리 `5. Sound/SFX/보스/Rampage_Dash_Wind.wav` (0.34초, 직접 합성). MidBoss_Swordsman 의 sfxRampageLine 칸에 연결 — 선을 하나 남길 때마다 재생
- [2026-12-01] 화살비 낙하 소리 `5. Sound/SFX/보스/Arrow_Rain_Fall.wav` (1.7초, 직접 합성). MidBoss_Archer 의 sfxRainFall 칸에 연결 — 화살이 닿기 rainSfxLead(0.6초) 전에 재생
- [2026-12-01] 보스 사망 소리 `5. Sound/SFX/보스/Boss_Death.wav` (3.6초, 직접 합성). 아직 연결 안 됨 — BossController.OnTrueDeath 에 소리 칸을 만들어야 함
- [2026-12-01] 에너지 모이는 소리 `5. Sound/SFX/스킬/Energy_Charge.wav` (3.8초 한 번 재생, 직접 합성: 2.4초 상승 + 끝 핑 + 에코 꼬리, 반음 6개 낮춘 버전). 아직 연결 안 됨

## 7. 조명 · 하늘 · 카메라

- 방 조명: `2.script/Lighting/RoomLighting` (환경광 · 하늘 밝기 · 안개 · 스프라이트를 빛 받는 재질로). 값은 방 프리팹마다 따로 들어 있음
- 스프라이트 조명 셰이더: `6. Shader/SpriteLit3D.shader` (밝기 = max(환경광 + 빛, 최소 밝기))
- 하늘: 씬 RenderSettings 의 `Etc/Ultra Skybox Fog/Materials/nomer.mat` (환경광은 단색 모드라 하늘과 무관). 2S 하늘색 = `StageSkyboxColor`
- 카메라 2대: 3D 원근 카메라(배경, ProCamera2D) + 자식 2D 직교 카메라(캐릭터 · 타일). `CameraFollow` 가 2D 카메라 크기를 맞춤
- 연기 · 안개 이펙트: `1.Prefab/Effect/VFX/FX_SoftSmoke_Test`(증강 가스 분사가 색을 입혀 씀), `FX_FogSphere_Left`(3D 구 안개 — 무늬가 왼쪽으로 흐름, 다른 오브젝트용. 셰이더 `6. Shader/FogSphere.shader`, 재질 `4. Art/Materials/VFX/Fog/M_FogSphere.mat` · 주황 겹 재질 `M_FogSphere_Orange.mat`. 자식 Quill = 참격 중간 보스 코어 스파인(ring_slash)의 깃펜(e01, 부서져도 남는 부품)을 잘라 낸 스프라이트 `4. Art/Textures/Object/MidBossCore/ring_slash_e01_quill.png`. 보스방 코어용으로 참격처럼 세 겹 쌓는 중)
- 코어 부서짐 연출 재료: `4. Art/Textures/VFX/CoreBreak/`(번쩍임 · 5×5 비트맵 글자판 · 속성별 파편판), 상징 그림 `4. Art/Textures/Object/MidBossCore/ring_*_e01_quill.png`
- 보스 처치 확대 · 슬로우: `Effect/BossSlowMotion` (그리는 순간에만 확대 → ProCamera2D 와 안 부딪힘)

## 8. 데이터 (`3. Data/`)

`ItemData`(아이템 · 증강), `MapData`(StagePlan · 노드별 방 목록), `SkillData`, `WeaponData`(Sword ×1.3 · Hammer ×2.5 · Glove ×1.1), `Physics`

## 9. 자주 헷갈린 지점

- 로비 방은 두 스테이지 공용 → 스테이지별로 다르게 할 것은 StageFlow(묶음 이름)로 판단
- 2S 방은 1S 방(GradRoom_01)을 복사해 만든 것 → 1S 전용 요소(빛줄기 · 책장 · 금서고 코어)가 섞이지 않았는지 확인
- 유니티가 열어 둔 씬 파일을 밖에서 고치면 → "저장하지 말고 다시 불러오기"
- 적 크기를 바꾸면 `spawnScale` 도 같이 (판정 · 공격 거리)
- `StatBoostEffect` 수치는 증강 강화(Lv2 ×1.5, Lv3 ×2)에 따라 함께 커짐

## 10. 스크립트 목록 (한 줄 설명)

**2.script/**
- `EffectPrewarmer` — 이펙트를 미리 한 번 만들어 첫 사용 때 끊김을 줄임 (스스로 생김)

**2.script/Augment/**
- `AugmentBuffTray` — 체력바 오른쪽 끝에 맞춰, 지금 걸려 있는 '몇 초짜리' 증강 효과를 아이템 아이콘으로 보여 준다. ([2026-11-28] 씬 오브젝트를 꺼 둠 = 안 보임)
- `AugmentFx` — 증강 연출 부품 모음 — 기획서 '연출 기획' 표의 공용 부품을 코드 한 줄로 부르게 한 곳. [2026-11-26] 조용한 연출(Hush / QuietScope): 일반 등급 고유 능력 연출을 옅고 작게, 꾸밈 부품은 건너뜀.
- `AugmentOfferDirector` — 증강을 언제 줄지 정하고 고르기 창(AugmentOfferWindow)을 연다.
- `AugmentOfferWindow` — 증강 고르기 창 — 3개 중 1개.
- `AugmentRules` — 증강 키워드 8종 (증강 기획서 '키워드 8개와 단계 능력') [2026-11-26] 단계 문턱 상수 Stage1·2·3 = 3·4·5개.
- `AugmentRuntime.Advanced` — 증강 고유능력 — 희귀 22 · 영웅 11 · 전설 6.
- `AugmentRuntime` — 증강 능력을 실제로 돌리는 곳 — 키워드 8종 단계 효과 + 고유능력 59종 전부.
- `AugmentSandbox` — 연습용 증강 칸 — 튜토리얼 증강 체험에서 얻은 증강을 본 게임으로 가져가지 않게 한다.
- `AugmentTestRoom` — 증강 시험 방 (AugmentTestRoom 프리팹 맨 위 오브젝트에 붙음).
- `CombatEvents` — 전투 알림 모음 — 증강 능력이 전투 사건을 듣고, 피해 계산에 끼어드는 곳.
- `EnemyStatus` — 적에게 붙는 증강 상태 — 과열 · 균열 스택, 처형 표시, 머리 위 상태 띠.

**2.script/BG/**
- `InfiniteBackground` — 가로: 카메라 X에 고정한 채 텍스처만 흘러 무한 스크롤 원근을 낸다(여백 없음). **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**

**2.script/Camera/**
- `AspectRatioEnforcer` — 화면 비율을 목표 비율(기본 16:9)로 고정한다.
- `CoreBreakFx` — (Effect) 보스방 코어 부서짐 연출 — 상징(깃펜)을 키우며 사라지게 · 화면 흔들림 · 끝나면 지움
- `CameraFollow` — ProCamera2D 에셋이 스스로 못 하는 부분만 보조하는 얇은 헬퍼.
- `CutsceneSequencer` — 플레이어 입력 없이 초 단위로 자동 진행되는 컷신용 시퀀서.

**2.script/Combat/**
- `Hitbox` — 근접 판정용 히트박스. 타격 방식(hitMode)에 따라 두 가지로 동작한다:
- `ProjectileBase` — 투사체 공통 베이스 클래스
- `ProjectileHoming` — 유도 미사일
- `ProjectileStraight` — 직선 투사체

**2.script/Creature/**
- `FogHpColorizer` — HP 비율 구간마다 지정한 색으로 씬 전체 Fog(RenderSettings.fogColor)를 서서히 바꾼다. **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `Health` — 맞기 · 무적 · 사망 처리 (Stats 의 체력을 깎음)
- `HealthDangerEffect` — HP가 낮아질수록 화면에 붉은 비네트 + 색 보정을 씌워 긴박한 분위기를 연출한다. **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `LightHpColorizer` — HP 비율 구간마다 지정한 색으로 이 오브젝트의 Light 색을 서서히 바꾼다.
- `SkyboxHpColorizer` — HP 비율 구간마다 지정한 색으로 스카이박스 머티리얼의 Tint Colour를 서서히 바꾼다. **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `Stats` — 체력 · 공격력 · 방어력 · 이동속도 · 치명타 · 퍼즈 시간. 피해 공식 CalculateEffectiveDamage (공격 − 방어, 최소 1)

**2.script/Creature/Boss/**
- `ArcherMidBoss` — 관통(궁수) 중간보스.
- `Boss1Controller` — 1스테이지 보스
- `BossController` — 모든 보스의 공통 기반 (처치 → 슬로우 · 증강 · 재화)
- `BossCore` — 보스방 코어 1개. 자식 HitBody(Enemy 레이어 + Stats + Health)가 실제로 맞는 몸체이고,
- `BossCoreShield` — 보스방에 1개. 방 안의 보스(BossController)를 찾아
- `MidBossController` — 중간보스 공용 컨트롤러.
- `MidBossTestBase` — 애니메이션·이펙트가 아직 없는 중간보스를 시험하기 위한 공통 부모.
- `SwordsmanMidBoss` — 참격(검사) 중간보스 — 테스트판 (애니메이션·이펙트 없음, 색 박스 + 머리 위 글자).

**2.script/Creature/Enemy/**
- `AnimEventRelay` — 자식 오브젝트 애니메이션 이벤트를 부모로 전달
- `Enemy` — 일반 적 AI — 추적 · 공격 판정(AttackRange = attackRange × spawnScale) · 히트박스/투사체 생성(애니메이션 이벤트 SpawnHitbox) · 직선 사격형 선 판정

**2.script/Effect/**
- `AutoPlayEffect` — 이펙트 프리팹에 붙이는 공용 스크립트.
- `BossSlowMotion` — 보스급(중간 보스 · 보스) 처치 연출 — 게임 속도를 15%로 떨어뜨렸다가 1.2초(실제 시간)에 걸쳐 원래대로.
- `CurrencyShardFX` — 재화 획득 연출 — "+N" 숫자 대신 노란 작은 파편이 튀어 올랐다가 바닥에 떨어져 잠깐 구르고 사라진다.
- `DeathDebris` — 적 사망 이펙트 프리팹 안에 "잔해 조각"(머리, 무기 등)으로 넣는 오브젝트에 붙이는 스크립트. **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `EffectTimeUtil` — 이펙트 오브젝트 자동 파괴 시간 계산 공용 유틸.
- `FloatingText` — 데미지 숫자 / 재화 획득 등, 월드 공간에 잠깐 떴다가 위로 떠오르며 사라지는 텍스트.
- `FloatingTextSpawner` — FloatingText를 어디서든 한 줄로 띄울 수 있게 해주는 헬퍼.
- `FxMirror` — 파티클 이펙트 좌우 반전 보조.
- `HammerChargeFX` — 망치 차지 연출 — 차지가 무장되는 순간부터 점과 선이 캐릭터를 향해 빨려 들어온다.
- `HitGlitchEffect` — 플레이어가 피격될 때마다 화면 가장자리에 붉은 글리치를 띄우는 전체 화면 효과.
- `HitGlitchScreenFeature` — 화면 글리치 효과를 "실제 게임 화면"에 입히는 렌더러 기능 (URP Renderer Feature).
- `HitGlitchSettings` — 피격 글리치 효과 설정 (프로젝트 전체 공용 1개).
- `HoloCloneFX` — (설명 없음)
- `HoloScreenSlash` — (설명 없음)
- `ItemPickupEffect` — 아이템 획득 효과. Item.Pickup() 에서 ItemPickupEffect.Spawn(위치, 아이템데이터) 한 줄로 부른다.
- `KeepUnflipped` — 부모가 좌우 반전(localScale.x < 0)돼도 이 오브젝트는 반전되지 않게 되돌린다.
- `LightShaftFX` — 빛줄기 + 먼지 연출 (기본 레이어에서 2D 카메라가 그림).
- `LowHpGlitchEffect` — 플레이어 HP 가 기준(기본 20%) 이하일 때 화면 가장자리에 채도 낮은 회붉은 노이즈 + 심한 왜곡을 씌우는 효과.
- `LowHpGlitchSettings` — 저체력 화면 효과(가장자리 회붉은 노이즈 + 심한 왜곡) 설정 (프로젝트 전체 공용 1개).
- `OrbPulse` — 원거리 적 에너지 구체(EnemyOrbProjectile)의 살아 있는 느낌.
- `PauseAfterimage` — 퍼즈(Q키) 중 주인공이 움직이면 그 자리에 "멈춘 잔상"을 남긴다.
- `PauseCameraZoom` — 퍼즈(Q키)가 발동되어 있는 동안 카메라를 넓게 잡는다 (줌 아웃). 퍼즈가 끝나면 원래 크기로 돌아온다.
- `PauseGlitchEffect` — 퍼즈(Q키)가 발동되어 있는 동안 화면을 푸르게 물들이고, 가장자리에 약한 노이즈 + 움직이는 번개를 씌우는 효과.
- `PauseGlitchSettings` — 퍼즈 발동 효과(푸른 화면 + 테두리 노이즈 + 번개) 설정 (프로젝트 전체 공용 1개).
- `PlayOnP` — (테스트) P키로 재생 **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `RandomSpawner` — (설명 없음)
- `ScreenDistortFeature` — 이펙트용 "부분 화면 왜곡" 렌더러 기능 (URP Renderer Feature). Renderer3D_LightingTest 에 등록.
- `ScreenDistortSource` — "이 오브젝트는 화면 왜곡용"이라고 표시하는 컴포넌트.
- `ScreenSlashEffect` — 화면 가르기(참격) 풀스크린 연출 컨트롤러.
- `ScreenSlashMultiLine` — 화면 가르기를 여러 줄 동시에 긋는다 (ScreenSlashEffect 옆에 붙임).
- `ShieldImpactFX` — (설명 없음)
- `ShieldPulse` — (설명 없음)
- `SpawnEffectTrigger` — 몬스터 소환 이펙트 프리팹들에 붙이는 스크립트.
- `SpineMaterialOverride` — 스파인(SkeletonAnimation/SkeletonRenderer) 머티리얼 바꿔치기.
- `SpriteAnimEffect` — 소환되면 애니메이션이 재생되고, 끝나면 정해진 시간후에 사라지는 스프라이트 이펙트용. **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `SpriteFrameSequence` — 스프라이트 여러 장을 프레임마다 정한 시간대로 한 번(또는 반복) 재생한다.
- `WarningZone` — (설명 없음)

**2.script/Item/**
- `Box` — 상자
- `BoxSpawner` — 방 정리 시 상자 생성
- `HealObject` — (설명 없음)
- `HealOrb` — [2026-11-25] 회복 구. 일반 적 처치 시 25% 확률로 떨어지고, 먹으면 최대 체력 15% 회복 (× CombatEvents.HealOrbMultiplier). 프리팹 `Etc/Resources/HealOrb.prefab` 에서 확률 · 회복량 조절. Health.Die 에서 부름
- `Item` — 바닥 아이템 (줍기 · 확보)
- `ItemData` — 아이템 · 증강 데이터 (itemName · abilityName · abilityText · keywords · effects · limitText)
- `SkillPickup` — 스킬 획득용 월드 오브젝트.
- `SpawnUtil` — 스폰 관련 공용 유틸. Box / BoxSpawner 등이 공통으로 사용.

**2.script/Item/Effect/**
- `EffectText` — 아이템 효과를 아이템 정보 팝업에 보여줄 "글자"로 바꿔주는 공용 도우미.
- `FadeEffect` — 시간이 지나면서 점차 효과가 줄어드는 효과 **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `HpInverseAtkEffect` — 잃은 체력에 비례해 공격력 증가 (세 시간의 말미)
- `HpInverseAtkRunner` — HpInverseAtkEffect 가 플레이어에 붙이는 부품.
- `HpRegenEffect` — 최대체력의 N% 이하로 떨어지면 interval 초마다 HP 회복 **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `ItemEffect` — 모든 아이템 효과의 기본 틀
- `RandomStatBoostEffect` — 후보 스탯 중 하나를 무작위로 골라, 지정한 크기만큼 영구 적용한다. **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `RepeatingStatEffect` — "일정 시간 효과 적용 후 원복, repeat면 cooldown 후 반복" 하는 스탯 이펙트 공통 베이스.
- `RestHealEffect` — 일정 시간 움직이지 않으면 주기적으로 체력 회복 (영웅의 쉼터) **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `RestHealRunner` — RestHealEffect 가 플레이어에 붙이는 부품.
- `StackEffect` — 스택 쌓일수록 강해지는 효과
- `StatBoostEffect` — 영구 스탯 변화
- `StatModifier` — 스탯 변화 구조체
- `TimedEffect` — N초 동안 스탯 변화 후 원복 **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**

**2.script/Lighting/**
- `DarknessScreenFeature` — 화면을 어둡게 하고, 빛줄기(LightBeam)가 닿는 곳만 원래 색으로 되살리는 렌더러 기능 (URP Renderer Feature).
- `DarknessSystem` — 화면 어둠(어둠 + 빛줄기) 상태를 한곳에서 관리하는 정적 클래스.
- `FakeLightBeam` — [2026-12-09] 가짜 빛줄기 (볼류메트릭 포그 대신 쓰는 가벼운 것). 스포트라이트에 붙이면 실행 중에 빛을 따라가는 납작한 판을 만든다. 셰이더 `6. Shader/LightBeamFlat`, 재질 `4. Art/Materials/VFX/Fog/M_LightBeamFlat_Strong` · `_Weak`. 2스테이지 방 · 로비 · 2스테이지 상점의 조명에 붙어 있음. 1스테이지 방(GradRoom · 1S_new_1 · 보스 · 중간 보스 방)은 같은 재질의 판(FakeBeam)이 프리팹에 직접 들어 있음
- `LightBeam3D` — 입체 원뿔 빛줄기. 3D 배경용. (2D 화면용 납작한 빛줄기는 LightBeam) **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `RoomDarkness` — 이 컴포넌트가 붙은 방에 들어가면 화면이 어두워지고, LightBeam(빛줄기)이 닿는 곳만 밝게 보인다.
- `RoomLighting` — 이 컴포넌트가 붙은 방에 들어가면 씬의 "환경광·하늘·안개"만 어둡게 만든다. 빛 연출은 방 안에 둔 빛으로 따로 한다.
- `SpotLightDust` — 스포트라이트(또는 점광원)에 붙이면, 실행할 때 그 빛 안에 "빛받는 먼지" 파티클을 자동으로 만든다.
- `StageSkyboxColor` — 2스테이지(폐철장)에서만 하늘(스카이박스) 색을 바꾼다.
- `VolumetricFogSwitch` — [2026-12-09] 진짜 공기 안개(볼류메트릭 포그) 전체 스위치. 씬에 놓지 않아도 게임이 켜지면 스스로 생김. 꺼짐(기본) = 방마다 정한 대로(지금은 모든 방 가짜 빛줄기, 2스테이지 방은 `Room2SAtmosphere.volumetricFog` 로 방마다 켤 수 있음), 켜짐 = 모든 방 진짜 안개(무거움). 제작자 키 + F11, 또는 메뉴 "EventHorizon/볼류메트릭 포그 켜기 · 끄기"(`Editor/VolumetricFogSwitchMenu`). 값은 PlayerPrefs `EH_RealVolumetricFog`

**2.script/Map/**
- `TilemapOutlineMask` — 타일 테두리 회로 빛용 "칸 지도"
- `TrapTile` — 함정 타일맵에 붙이는 스크립트

**2.script/Map/Lobby/**
- `TrainingDummy` — 로비 허수아비. 맞아도 죽지 않는 과녁 — 무기 손맛을 미리 확인하는 용도.
- `WeaponStand` — 로비 무기 진열대. 무기를 미리 들어 보고 마음에 드는 걸로 출발할 수 있게 한다.

**2.script/Map/Node/**
- `MapButton` — 마인드맵 버튼 하나
- `MapManager` — 노드 캔버스(마인드맵) 흐름 관리.
- `MapPositionMarker` — 노드 캔버스에서 "내가 지금 있는 노드" 위에 떠 있는 금색 마름모 핀.
- `MapRoomData` — 버튼 하나에 연결되는 맵 데이터
- `MapRoomInfoUI` — 노드 캔버스에서 고른 노드의 방 이름·설명을 보여 주는 글자 묶음.
- `Maptier` — 노드 등급 표시
- `StagePlan` — 튜토리얼부터 마지막 스테이지까지의 순서표 (3. Data/MapData/StagePlan.asset).

**2.script/Map/Room/**
- `EnemyCleanupTrigger` — 플레이어가 닿으면 씬의 모든 Enemy 레이어 오브젝트 삭제 **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `MidBossGate` — 일반 방에 놓이는 중간 보스 입장 코어.
- `MidBossRoomRoster` — 중간 보스 공용 방(01_mid_boss)에서, 들어온 코어 종류에 맞는 보스만 남기는 목록.
- `MonsterSpawner` — 몬스터 스포너
- `PlayerSpawner` — 방의 플레이어 시작 위치
- `Portal` — 방의 문 — 열림/닫힘 애니메이션, 들어가면 다음 노드
- `Room` — 방 한 칸 — 생성기 관리 · 방 정리 판정 · 보스방 카메라 고정
- `RoomCleanupTrigger` — 플레이어가 닿으면 미활성 스포너 제거 후 **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `RoomManager` — 방 불러오기 · 플레이어 배치 · OnRoomLoaded 알림 · 중간 보스 방 다녀오기

**2.script/Map/Tutorial/**
- `TutorialController` — 튜토리얼 방 (기획서: 한 방 · 화면 글자 · 해 봐야 다음 구간이 열림 · 건너뛰기 없음).
- `TutorialZone` — 튜토리얼용 영역 (트리거).
- `TutorialKeySign` — [2026-11-28] 튜토리얼 배경 키 표시 (구간 시작과 함께 나타나고, 지금 설정된 키를 따라감 · 누르면 번쩍).

**2.script/Player/**
- `PlayerController` — 플레이어 이동 · 대시 · 공격 · 이펙트
- `PlayerFootstepSfx` — 애니메이션 이벤트로 발소리를 재생한다. 등록한 소리 중 하나를 랜덤으로 고른다.

**2.script/Shop/**
- `AugmentUpgradeWindow` — 증강 강화 화면 — 능력치 강화(StatUpgradeWindow)를 대신한다.
- `ItemShopWindow` — 아이템 상점 화면 (ItemShopCanvas 맨 위 오브젝트에 붙음).
- `ShopNpcTrigger` — 상점 방의 NPC. 가까이 가면 머리 위에 "[F] 상점" 안내, F를 누르면 연결된 상점 화면을 연다.
- `ShopWindow` — 상점 화면 공통 (아이템 상점 · 스킬 상점 · 능력치 강화).
- `SkillShopWindow` — 스킬 상점 화면 (SkillShopCanvas 맨 위 오브젝트에 붙음).
- `StatUpgradeWindow` — 능력치 강화 화면 (StatUpgradeCanvas 맨 위 오브젝트에 붙음). **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**

**2.script/System/**
- `AudioManager` — BGM / SFX 통합 관리
- `CharacterManager` — 캐릭터 A/B 관리 · 사망 → 게임오버 (캐릭터 교체 기능은 쓰지 않을 예정)
- `CharacterSkills` — 캐릭터 한 명이 보유하는 스킬 2칸(슬롯 0/1). [2026-11-20] 3칸 → 2칸 (키 A·S)
- `DevKeys` — [2026-12-01] 제작자 키 켜기 / 끄기 스위치. 전시 모드에서 Ctrl+Shift+Q 로 바꿈 (에디터 시작값 켜짐 · 빌드 꺼짐, 전시 모드가 아니면 늘 켜짐). 새 테스트 키는 맨 앞에 `if (!DevKeys.On) return;`
- `ExhibitionMode` — 전시 모드 — 관람객이 만지는 PC에서 사고를 막는다. (씬에 놓을 필요 없음, 게임이 켜지면 스스로 생김) [2026-12-01] Ctrl+Shift+Q = 제작자 키 켜기/끄기, 운영자 종료 = 제작자 키가 켜졌을 때 Ctrl+0 1초
- `GamePause` — 창(ESC 메뉴, 인벤토리, 노드맵, 게임오버)이 게임 시간을 멈추는 것을 한곳에서 관리한다.
- `IdleResetWatcher` — 게임 중에 일정 시간(기본 3분) 동안 아무 입력이 없으면 판을 초기화하고 인트로(첫 화면)로 돌아간다.
- `KeyBindings` — 조작 키 저장소. 키를 읽는 곳은 전부 KeyBindings.Get(동작) 을 쓴다.
- `PauseManager` — 퍼즈 시스템 관리
- `PersistentSingleton` — "이미 인스턴스가 있으면 나를 파괴, 아니면 내가 유일한 인스턴스로 등록 + 씬 전환에도 유지"
- `ProximityInteractable` — "플레이어가 근처에 있을 때 F키를 누르면 상호작용" 패턴의 공용 베이스.
- `ReleaseLogSwitch` — (System) 정식 빌드에서 Debug.Log · 경고 출력을 끔 (웹 빌드 속도). 에디터 · 개발 빌드는 그대로. 씬 배치 불필요
- `RoomBGM` — 방 종류에 따라 배경음을 바꾼다 (로비 / 배틀 / 보스방).
- `RunManager` — 이번 판(런) 동안만 유지되는 데이터를 한 곳에서 관리한다.
- `SceneBGM` — 씬에 하나 배치해서 "이 씬에서 틀 BGM"을 지정하는 컴포넌트.
- `ScreenshotFreeze` — 스크린샷용 화면 정지 — 창(일시정지 캔버스) 없이 게임 시간만 멈춘다. (씬에 놓을 필요 없음, 게임이 켜지면 스스로 생김)
- `TestMaster` — 테스트 단축키 (Ctrl + 숫자) — [2026-12-01] 제작자 키가 켜졌을 때만

**2.script/UI/**
- `ImplantPanelUI` — [2026-11-26] 인벤토리 오른쪽 이식 프레임 (세로 8줄). 끌어다 놓기로 이식 · 해제, 키워드 요약 · 변화 미리 보기. 오브젝트는 Editor/ImplantPanelBuilder 가 씬에 만듦.
- `ImplantRowUI` · `ImplantDropZone` · `ImplantDrag` — [2026-11-26] 이식 줄 하나 · 인벤토리 판(해제용 놓는 곳) · 끄는 중인 아이템.
- `ButtonHighlightDeco` — 버튼이 하이라이트 상태(마우스를 올리거나 키보드로 선택)가 되면
- `ButtonTextColorSync` — 버튼 옆에 붙이면, Button 컴포넌트에 이미 설정된 ColorBlock(Normal/Highlighted/Pressed/
- `CharacterPanelUI` — 우측(캐릭터 이미지) + 중앙(스킬 3칸 / 스탯 5줄) UI. **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `CombatUIGate` — 전투 UI(배틀 캔버스 등)를 잠시 꺼야 하는 상황(인벤토리, 대화 등)이 여러 곳에서 동시에
- `CombatUIVisibility` — 인벤토리/대화 등으로 CombatUIGate가 잠기면 전투 UI(예: battle Canvas)를 끄고,
- `ControlsGuidePopup` — 프롤로그(로비 첫 대화)가 끝나면 화면 가운데에 조작법 창을 띄우고, 아무 키나 누르면 닫는다.
- `CurrencyUI` — battle Canvas 한쪽에 붙어서 현재 보유 재화를 표시하는 간단한 UI.
- `CutsceneDialogueBox` — 시간 기반 컷신(CutsceneSequencer)에서 쓰는 대사창.
- `CutsceneOverlay` — 컷신용 화면 덮개 — 위아래 검은 띠, 섬광, 암전, 대사창.
- `EnemyCountUI` — 남은 적 수 표시 **[2026-11-25 안 쓰여서 `Assets/unused/` 로 이동]**
- `GameMenuController` — ESC 게임 메뉴
- `GeeksPerkWindow` — GEEKS 2026 특전 창. 로비 프롤로그가 끝나면 무작위 사이버웨어 5개를 주고 알림 (설정 창 '이벤트' 스위치로 끔 · 한 판에 한 번). 창 프리팹 `1.Prefab/UI/Canvas/특전/Resources/GeeksPerkCanvas`
- `GameOverAugmentCell` — 게임오버 · 엔딩 화면의 '획득한 증강' 칸 하나.
- `GameOverUI` — 게임오버 화면. CharacterManager.GameOver()가 Show()를 호출해서 활성화하고, [2026-12-02] 큰 패널 그림 = `4. Art/Textures/UI/HUD/Panel_Frame_Sharp.png`(512×1024 · 9분할 140 · 웹에서도 줄어들지 않게 압축 안 함. 다른 화면이 쓰는 `inventori.png` 와 같은 디자인을 선명하게 다시 그린 것), 다시하기 버튼 그림 = `UIKeyBox.png`. 구분선 오른쪽 끝의 진행 줄(Panel/RouteBar)은 `InventoryRouteBar` 컴포넌트를 색 값만 바꿔 씀 — 진행한 방만 노란 칸(`lineDone` · `fillEdgeWhenDone` 옵션, 2026-12-02).
- `HpUI` — 플레이어 · 보스 체력 바
- `InteractPrompt` — 상호작용 안내 — 상자·NPC 등에 가까이 가면 그 오브젝트 위에 "[F] 열기" 상자를 띄운다.
- `IntroIllustrationCycler` — 인트로 화면 캐릭터 일러스트 교차.
- `IntroLayout` — 인트로 화면 배치를 한곳에서 조절한다 (화면 1920×1080 기준 px). [2026-12-02] `measureFromCenter` 를 켜면 타이틀 · 메뉴의 X 를 화면 가운데에서 잰다 (지금 인트로는 가운데 정렬, 켜져 있음).
- `Inventory` — 인벤토리 데이터. 패시브·일반 아이템을 관리한다.
- `InventoryKeywordColumn` — 인벤토리 오른쪽 위에 세로로 늘어선 키워드 아이콘 8개. 마우스를 올리면/클릭하면 그 키워드 사이버웨어만 밝게 (키워드 필터, 2026-11-26).
- `InventoryUI` — 인벤토리 창 컨트롤러.
- `ItemInfoPopup` — 아이템 정보 팝업 (공용 싱글턴).
- `ItemSlotUI` — 인벤토리 슬롯 하나. 아이콘 표시 + 클릭/호버 이벤트를 InventoryUI로 전달한다.
- `KeyLabel` — 키 글자 자동 맞춤. 키 이름을 보여 주는 글자(TMP)에 붙이고 "어느 동작인지"만 고르면,
- `KeyboardMenuNav` — 메뉴 버튼을 키보드 위/아래로 고르고 결정하는 공용 컴포넌트 (인트로 화면, ESC 일시정지 메뉴).
- `KeywordIconHover` — 키워드 아이콘 칸 — 마우스를 올리면 키워드 설명 팝업
- `LoadingScreen` — 씬을 비동기로 불러오면서 진행바를 보여주는 로딩 화면.
- `MainMenuController` — 인트로 메뉴 (새 게임 → SampleScene, 설정 열기)
- `MenuBackdrop` — 일시정지 메뉴(ESC)가 열려 있는 동안의 "배경" 처리.
- `PauseGaugeUI` — 퍼즈 게이지 UI
- `RoomMinimap` — 화면 우측 상단 미니맵 — 지금 있는 방 하나만 보여준다.
- `ScreenNotice` — 화면 하단 중앙에 잠깐 떴다가 아래로 내려가며 사라지는 안내 문구.
- `SkillBarUI` — HP 바 인근에 배치되는 스킬 3칸 UI.
- `StatusPanelUI` — 인벤토리 왼쪽 능력치 판 (시안 C4).
- `TransitionCanvas` — 방 전환 시 페이드 인/아웃 연출
- `UIButtonJuice` — 버튼(또는 아무 UI 요소)에 붙이면 마우스 오버 시 살짝 확대되고, 클릭 시 펀치 축소되는
- `UIButtonSound` — (선택) 특정 버튼만 클릭 소리 종류를 직접 고르거나, 전용 소리를 쓰거나, 소리를 끄고 싶을 때 그 버튼 오브젝트에 붙인다.
- `UIClickSound` — 모든 UI 버튼 클릭 효과음을 한 곳에서 처리하는 자동 생성 오브젝트.
- `UIEmberParticles` — 화면 밑에서 서서히 올라오는 잔불·불씨 파티클 (UI 전용). [2026-12-02] `glowFalloff`(바닥 붉은 빛이 위로 사라지는 곡선, 기본 1) 추가 — 인트로는 2.2.
- `UIFadeSlideIn` — 오브젝트가 켜질 때마다(OnEnable) 투명도 0 → 1 로 페이드인하면서 오른쪽에서 왼쪽으로 들어오는 연출.
- `UILoader` — 게임 시작 시 필요한 UI 캔버스 프리팹들을 한 번씩 생성해두는 스크립트.
- `UIPanelAnimator` — 패널이 SetActive(true)로 켜질 때마다(=OnEnable) 페이드인 + 살짝 스케일업(예: 0.9 → 1)으로
- `UIScrollingPattern` — 작은 무늬 그림 한 칸을 화면 전체에 바둑판처럼 반복하고, 천천히 흐르게 한다 (인트로 배경용). [2026-12-02] 인트로에서는 이 무늬(Pattern)를 끄고 궤도선으로 바꿈 — 셰이더 `6. Shader/UIOrbitLines.shader`, 재질 `4. Art/Materials/UI/M_IntroOrbit.mat`, 오브젝트 `IntroScreen/Title/OrbitLines`(로고 별 문양 중심). 진하기 · 간격 · 속도는 재질에서 조절.
- `UISoundSettings` — UI 버튼 클릭 효과음 설정 (프로젝트 전체 공용 1개).
- `UIUtil` — UI 공용 유틸. 여러 UI 스크립트에서 반복되는 "아이콘 스프라이트 세팅 + null이면 숨김" 패턴과
- `WeaponShowcaseUI` — 인벤토리 능력치 판의 '현재 무기' 칸 (시안 C4).
- `WeaponStripUI` — 체력 바 오른쪽 끝에 붙는 작은 무기 정보 칸 (시안 B안).
- `WeaponUI` — 무기 UI
- `YoungbokChatter` — 영복 잡담 통신창 — 화면 왼쪽 가운데에 영복 얼굴과 짧은 대사를 잠깐 띄운다 (디자인: 시안 E "정비 통신창").

**2.script/UI/Npc/**
- `DialogueBeat` — 대화 연출 한 덩어리. 이 오브젝트가 켜지는 순간(OnEnable) 아래 연출을 DOTween 시퀀스로 재생한다.
- `LobbyIntroDialogue` — 로비(영복의 은신처)에 들어오면 프롤로그 대화를 자동으로 시작한다.
- `Npc` — NPC 대화
- `SpinePortraitTint` — 대화·상점 초상 칸의 스파인 표시 부품이 원래 그림(Image)의 색을 그대로 따라가게 한다.
- `npcTrigger` — NPC 대화 시작 트리거

**2.script/UI/Settings/**
- `GameSfx` — [2026-11-25] 공용 효과음 모음 (Resources/GameSfx). 피격 · 스폰 · 파괴 · 사이버웨어 선택 · 창 열림. 같은 소리 동시 여러 번은 한 번만
- `GameSettings` — 게임 설정 값을 한곳에서 저장·불러오기·적용한다. (정적 클래스 — 씬에 놓을 필요 없음)
- `HudSettingVisibility` — 설정 창의 켬/끔에 따라 HUD 묶음을 보이거나 숨긴다.
- `KeyBindWindow` — 설정 창 안의 '조작 키' 창. (SettingsCanvas 프리팹의 KeyPanel 에 붙어 있음)
- `SettingSlider` — 설정 창의 0~100% 슬라이더 한 개.
- `SettingStepper` — 설정 창의 "◀ 값 ▶" 고르기 한 개 (해상도 고르기에 사용).
- `SettingToggle` — 설정 창의 켬/끔 스위치 한 개.
- `SettingsWindow` — 설정 창.
- `StageSettingsWindow` — 일시정지 화면 '스테이지 설정' 창.

**2.script/Weapon/**
- `Weapon` — 무기 장착 · 스탯 적용
- `WeaponData` — 무기 데이터 (배율 · 판정 · 효과음)

**2.script/skill/**
- `EmberCoreSkill` — [2026-12-01 팀원 작업에서 가져옴] 과열 스킬 '불씨 핵' — 플레이어를 따라다니는 불 구체, 반경 2.2 안 적에게 1초마다 피해 3 + 과열 1, 8초. 프리팹 `1.Prefab/Skill/Skill_EmberCore`(스킬 상점 판매), 이펙트 `1.Prefab/Effect/VFX/FX_EmberCore`, 재질 `4. Art/Materials/VFX/Skill/M_Ember*`, 셰이더 `6. Shader/AdditiveFlow`
- `EmberRimDrips` — 불씨 핵 범위 구 외곽선에서 쇳물처럼 떨어지는 불티
- `HoloCloneSkill` — (설명 없음)
- `PlayerShield` — (설명 없음)
- `ShieldSkill` — (설명 없음)
- `Skill` — 스킬 프리팹의 "두뇌" (A방식).
- `SkillFaceEnemy` — [2026-12-01] 설치형 스킬(점사형 자동 터렛)이 가장 가까운 적 쪽으로 돌아서게 함 (Skill.FaceTo)
- `SkillSfx` — 스킬 효과음 재생 도우미.
- `SwordFlurrySkill` — (설명 없음)

**Editor/**
- `VolumetricFogSwitchMenu` — [2026-12-09] 메뉴 "EventHorizon/볼류메트릭 포그 켜기 · 끄기" (VolumetricFogSwitch 전환)
- `BossCoreSetup` — 보스방 프리팹에 코어 3개(발판 위 2 · 바닥 1)와 BossCoreShield를 배치한다.
- `BossRoomExitSetup` — 보스방에 나가는 문(포탈)을 붙인다. 유니티가 켜질 때 문이 없으면 자동으로 한 번 실행.
- `DialogueBeatTestSceneBuilder` — DialogueBeat(대화 연동 연출) 테스트 씬을 자동으로 만들어 주는 에디터 도구.
- `DialoguePortraitSpineSetup` — 대화창·상점 캔버스의 캐릭터 정지 그림 칸에 스파인 대기 동작을 겹쳐 놓는다. (한 번 실행해 프리팹에 저장)
- `GeeksPerkCanvasBuilder` — (Editor) GEEKS 2026 특전 창 프리팹을 만든다. 유니티 켜질 때 한 번 자동, 메뉴 "EventHorizon/GEEKS 2026 특전 창 만들기"
- `CoreBreakFxBuilder` — 보스 코어 부서짐 연출 프리팹 2개(FX_CoreBreak_Slash/Pierce) · 재질(4. Art/Materials/VFX/CoreBreak) 생성 + 보스방 BossCore.breakFx 연결. 없으면 한 번 자동 실행
- `AdminSwitchBaker` — [2026-12-02] SampleScene 의 TestMaster 가 켜져 있는지를 `Etc/Resources/AdminSwitch.txt`("1"/"0")에 기록 (유니티 켜질 때 · 씬 저장 · 플레이 · 빌드 직전, 메뉴 "EventHorizon/관리자 스위치 다시 기록"). 게임은 DevKeys.AdminEnabled 로 읽음 — TestMaster 를 끄면 관리자 기능 전부 꺼짐
- `MissileFlameBuilder` — [2026-12-02] 2S 유도탄(missile.prefab) 꼬리에 푸른 불꽃 파티클 자식 "BlueFlame" 을 만들어 저장. 없으면 유니티 켜질 때 한 번 자동, 메뉴 "EventHorizon/유도탄 푸른 불꽃 다시 만들기"
- `Dec02SceneFix` — [2026-12-02] SampleScene 한 번 수정 (화면비 여백 검정 · 인벤토리 제목 STATUS/KEYWORD/MODULE · 스킬 칸 A=검 난무/S=홀로 분신) 후 씬 저장. 메뉴 "EventHorizon/12-02 씬 수정 다시 적용"
- `CritFxBuilder` — [2026-12-02] 치명타 이펙트 `1.Prefab/Effect/VFX/FX_CritFlare` (주황 네 갈래 별 · 불 고리 · 불티 · 불씨 · 검은 십자) 생성 + 검 · 해머 · 건틀릿 히트박스 criticalHitEffectPrefab 연결. 재료 `4. Art/Textures/VFX/Crit/T_Crit*` · `4. Art/Materials/VFX/Crit/M_Crit_*`. 없으면 한 번 자동, 메뉴 "EventHorizon/치명타 이펙트 다시 만들기". 예전 치명타 VFX_Classic_04(외부 팩)는 남아 있으나 쓰이지 않음
- `NotoFontSetup` — [2026-12-02] Noto Sans KR(Bold · Medium · Regular, `Etc/Font/NotoSansKR-*.ttf`)를 TMP 글꼴 에셋(`NotoSansKR-○○ SDF`)으로 만들고 인트로 메뉴(Bold)와 `GameOverCanvas`(제목 · 소제목 Bold / 기록 숫자 Medium / 본문 Regular)에 입힘. 글꼴 에셋이 없으면 유니티 켜질 때 한 번 자동, 메뉴 "EventHorizon/글꼴/Noto Sans KR 만들고 인트로 · 게임오버에 입히기".
- `WebGLAudioQuality` — [2026-12-02] 배경 음악(`5. Sound/BGM/Suno`)에 WebGL 전용 품질 70% 설정을 추가해 웹 빌드 크기를 줄임(기본 · PC 설정은 그대로). 웹 설정이 없는 곡이 있으면 유니티 켜질 때 자동, 메뉴 "Build/WebGL 배경 음악 품질 70% 적용 (웹 빌드만)". 참고: `Etc/Font/NotoSansKR-*.ttf` 는 필요한 글자(영문 · 기호 · 상용 한글 2,350자 + 프로젝트에 쓰인 글자)만 남긴 파일 — 원본은 `Desktop/백업/웹빌드_용량최적화_1202/글꼴_원본`.
- `PanelSpriteSwap` — [2026-12-02] SampleScene 에서 큰 패널 그림 `inventori.png` 를 쓰는 Image 를 `Panel_Frame_Sharp.png`(웹에서도 선명한 같은 디자인)로 바꿈. 씬 파일에 예전 그림이 남아 있을 때만 유니티 켜질 때 한 번 자동, 메뉴 "EventHorizon/패널 그림/SampleScene 의 inventori 를 선명한 그림으로 바꾸기". 게임오버 · 교체 · 상점 · 능력치 강화 창 프리팹은 이미 새 그림을 씀.
- `DoorStageFix` — 방마다 제각각이던 문을 스테이지에 맞게 통일한다. 유니티가 켜질 때 한 번 자동 실행.
- `EffectPreviewCapture` — (설명 없음)
- `Plan1116Setup` — 기획서 반영용 1회성 도구.
- `RemoveWeaponStands` — 로비 무기 진열대 제거 — 에디터 전용 (한 번 실행용).
- `RoomBGReplacer` — 방(Room) 프리팹 안의 "BG" 오브젝트 밑에 있는 배경 오브젝트들을
- `RoomCameraRangeEditor` — 보스방·중간보스 방의 카메라 고정 범위를 씬 뷰에서 보고 바로 고치는 도구.
- `ShopCanvasBuilder` — 상점 화면 프리팹 생성기 (에디터 전용).
- `ShopRoomBuilder` — 1스테이지(금서고) 상점 방 프리팹 생성기 (에디터 전용).
- `ShopRoomFunctionSetup` — 상점 방(ShopRoom_1S)에 상점 기능을 연결하는 에디터 도구.
- `SkillFxLibraryBuilder` — (설명 없음)
- `SlashTestSceneBuilder` — 참격 이펙트(SwordSlashFX · ScreenSlashEffect) 테스트 씬을 자동으로 만드는 에디터 도구.
- `SpineTestSceneBuilder` — (설명 없음)
- `TilemapCompositeFix` — [2026-11-25] 방 프리팹의 바닥(ground) 타일맵 충돌체에 합치기 장치(CompositeCollider2D)가 없으면 붙임 (한 번 자동 실행, 메뉴 "방 바닥 타일맵 충돌체 합치기") (에디터 전용).
- `RestorePhysics2DMatrix` — [2026-11-25] 실행 중 코드로 바뀐 2D 물리 충돌표(dropping 층)를 원래대로 되돌림 (한 번 자동 실행, 메뉴 "2D 물리 충돌표 되돌리기") (에디터 전용).
- `RemoveBoxHealObjects` — [2026-11-25] 1스테이지 방 · 로비 · 중간 보스 방에서 보상 상자 생성기(box_sponer) · 회복 오브젝트(hillobj_1) 삭제 (한 번 자동 실행, 메뉴 "방에서 보상 상자 · 회복 오브젝트 지우기") (에디터 전용).
- `Stage2RoomBuilder` — 2스테이지(금서고가 아닌 돌 갱도 · 로봇 스테이지) 방 생성기 (에디터 전용).
- `TutorialBackgroundSetup` — 튜토리얼 방에 회로 배경 판을 놓는다 (셰이더 EventHorizon/TutorialCircuitBG).
- `TutorialBackgroundVariants` — 튜토리얼 회로 배경 시안 4종 (셰이더는 같고 재질 값만 다름).
- `TutorialPropsRebuild` — 튜토리얼 방 소품·문 다시 배치 (새 타일 배치 기준).
- `TutorialRoomBuilder` — 튜토리얼 방 기초 배치.
- `TutorialKeySignBuilder` — [2026-11-28] 튜토리얼 배경 키 표시 처음 배치 (메뉴 EventHorizon/튜토리얼 키 표시 만들기 · keysign.trigger).
- `OfferKeyHintBuilder` — [2026-11-28] 모듈 고르기 창 조작 안내를 전투 화면 KeyHints 패널 모양으로 통일 (메뉴 EventHorizon/모듈 창 조작 안내 통일 · offerhint.trigger). 같은 파일에 모듈 포기 확인 창 GiveUpConfirm (메뉴 EventHorizon/모듈 포기 확인 창 만들기 · offerconfirm.trigger), 키 칸 판 만들기 MakeKeyPanel
- `SwapKeyHintBuilder` — [2026-11-28] 교체 창(인벤토리 SwapInfo · SwapConfirm) 키 안내를 같은 키 칸 판으로 (메뉴 EventHorizon/교체 창 조작 안내 통일 · swaphint.trigger, 열린 씬에서 실행)
- `TutorialStepsSetup` — 튜토리얼 구간을 7단계로 정리하는 메뉴 (막이벽·허수아비 등 방 배치는 건드리지 않음)
- `TutorialTileDataSetup` — 튜토리얼 타일맵을 "데이터 벽"(푸른색 + 데이터 비 + 격자 맥박)으로 바꾸는 메뉴
- `TutorialZoneEditor` — 튜토리얼 영역(TutorialZone)을 씬 창에서 보고 고치기
- `WeaponSwapSetup` — 무기 교체(Tab) 목록 채우기 — 에디터 전용.
- `WebGLDocsBuilder` — 웹(WebGL) 빌드를 깃허브 페이지용 docs 폴더(Team_Hope/docs)에 한 번에 만드는 메뉴.
- `WebGLTextureOptimizer` — 웹(WebGL) 빌드용 텍스처 정리 도구.

**Editor/BookshelfPlacer/**
- `JiwonBookshelfPlacer` — (설명 없음)

**Editor/EventHorizonTools/**
- `BossCutsceneSceneCreator` — 1스테이지(금서고) 보스 처치 연출(boss_disposaleffect) 확인용 씬을 자동으로 만들어주는 도구.
- `CutsceneStepDrawer` — CutsceneStep의 타입(줌/포커스/대사 등)에 따라 관련 필드만 보여주는 인스펙터 커스텀 드로어.
- `FontSwapGoshin` — BoldGFCRedSpiritSDF 글꼴을 고신고딕 Bold(GoshinGothic-Bold) 로 바꾼다. 유니티가 켜질 때 한 번 자동 실행.
- `KoreanFontAssetMaker` — Etc/Font 폴더의 한글 글꼴 파일(.otf/.ttf)로 TextMeshPro 글꼴 에셋(SDF)을 만들어 준다.
- `StaticFontToDynamic` — 한글 2,488자를 4096 글자판에 미리 구워 둔 "고정(Static)" 글꼴 에셋을 "동적(Dynamic)" 으로 바꾼다.
- `TileAtlasMaker` — 1스테이지(금서고) 타일 그림을 스프라이트 아틀라스로 묶어 "타일 사이 틈(옆 타일이 1프레임씩 비치는 선)" 을 없앤다.
- `UIGradientSpriteCreator` — 왼쪽은 투명, 오른쪽으로 갈수록 진해지는 그라데이션 이미지를 만들어 프로젝트에 저장한다.

## 안 쓰는 파일 (`Assets/unused/`, 2026-11-25)

- 씬 · 프리팹 · 데이터 · 코드 어디에서도 참조되지 않는 프리팹 79개 · 스크립트 18개를 원래 폴더 구조 그대로 옮겨 둠 (.meta 같이 이동 → 되돌려도 연결 유지)
- 목록과 원래 위치: `Assets/unused/README.txt`
- 월드 아이템 줍기 프리팹(1.Prefab/item/*.prefab)은 전부 여기로 — 사이버웨어는 데이터(3. Data/ItemData)로만 동작

## 이펙트 제작 기준서 (2026-11-26)
- `이펙트_제작_기준서.md` (이 파일과 같은 폴더) — 메시 · 셰이더 · 파티클 이펙트의 구조 · 수치 · 셰이더 계산 · 색 바꾸는 법. 새 이펙트를 만들거나 색을 바꾸기 전에 먼저 읽을 것 (스프라이트 이펙트는 범위 밖)
- `Editor/EffectStyleCapture` — 대표 이펙트 22종을 6시점씩 캡처 (메뉴 EventHorizon/이펙트 스타일 캡처, 또는 프로젝트 루트 fx_style.trigger). 결과: 바탕화면 백업/_fx_style/

> [2026-11-28] 상단 메뉴 EventHorizon/ 의 일회용 에디터 도구 36개는 프로젝트 밖 `Claude outputs/에디터도구_보관_20261128/` 로 옮김 (위 표의 *Builder · *Setup · 캡처 도구 중 해당 메뉴를 쓰던 것들). 다시 필요하면 .txt 를 떼고 Assets/Editor 로 되돌리면 된다.

## [2026-12-02] 2스테이지 배경 시스템 (F 작업본에서 가져옴)
- 2S 전투방(Room2S_01 · 02 · 03 · 04 · 06) 맨 위: Room · RoomLighting · `Room2SWeather`(2.script/Weather, 날씨 · 비 · 젖은 바닥, 프로필 Room2SWeatherProfile · 표면 Room2SWeatherSurfaces, 인스펙터 Editor/Room2SWeatherEditor) · `Room2SAtmosphere`(2.script/Lighting, 안개 · 빛줄기 · 실루엣, 칸 이름은 [KoLabel] → Editor/KoLabelDrawer)
- 배경 모델: `1.Prefab/Room/2S/model/` Background · Midground · Foreground.fbx (재질 `MT/Stage1Map/Materials`), 대기 셰이더 · 재질 `1.Prefab/Room/2S/Atmosphere/`
- 소품: Room2SCableSparks(케이블 불꽃) · Room2SLampBeam(램프 빛) · Room2SBrightness, 간판 `6. Shader/GlitchBillboard`, 불꽃 재질 `4. Art/Materials/VFX/Room2S`
- 배경 출처: 02 → Room2S_02 · 04 / 03 → Room2S_01 · 03 · 06
- 방 고르기: MapManager.PickRoomVaried — 같은 스테이지에서 배경 환경(고정 날씨)이 한 번씩은 다르게 나오게 (2S 맑음 02·04 / 이슬비 01·03·06)

- [2026-12-02] `2.script/UI/UIAspectFit.cs` — 16:9 가 아닌 화면(21:9 등)에서 Overlay 캔버스 UI 를 16:9 게임 영역 안에 가둠 (캔버스 바로 아래 자식의 기준점만 옮김, 스스로 생성)

## [2026-12-02 밤] 1스테이지 상점 새 배경 · 최종 보스 (팀원 패키지에서 가져옴)
- 상점: `1.Prefab/Room/Shop/ShopRoom_1S.prefab` 팀원 새 배치(책장 · 유리창 · 등불 · 울타리) + 내 허수아비 2세트(DummySet_Attack) 유지
  - 새 스크립트 `2.script/BG/ShopLanternFx.cs`(등불 흔들림) · `ShopWindowView.cs`(창밖 풍경), 셰이더 `6. Shader/ShopWindow/` · `6. Shader/LanternHalo/`
  - 모델 · 재질 · 텍스처: `4. Art/Model/Shop1S` · `4. Art/Materials/Environment/Shop1S` · `4. Art/Textures/Environment/Shop1S`, 등불 메쉬 `1.Prefab/Room/Shop/LanternMesh`, `1.Prefab/BG/Shop1S`
- 최종 보스: 방 `1.Prefab/Room/1S/Room_FinalBoss.prefab` (안에 `1.Prefab/Enemy/FinalBoss/FinalBoss.prefab`)
  - 맵 연결: `3. Data/MapData/1S/finalboss.asset` → StagePlan `1s_final` (기본 꺼짐 — 스테이지 구성 창에서 켜야 나옴)
  - 스크립트 `2.script/Creature/Boss/FinalBoss/` — FinalBossController(본체 · 패턴 · 하수인) · HolySpear(성창) · FinalBossRingWave · GoldRingPulse · YoungbokSafeZone · MinionRope · FinalBossMinionCore · FinalBossOrb · FinalBossShieldOrb · FinalBossMeteor · SpearGauge
  - 하수인 = 중간보스 재사용(ArcherMidBoss · SwordsmanMidBoss, 화살비 rainSafeCount · rainFullRoom 추가)
  - 셰이더 `6. Shader/FB*.shader` · `RoomDarkFrame.shader`, 분위기 `3. Data/Room1SMood/Room1S_06_Mood_FinalBoss.asset`, 그림 `4. Art/Textures/Character/FinalBoss`
  - `2.script/BG/FBRingCrown.cs`, `2.script/skill/HeatReleaseSkill.cs`

## [2026-12-03] 키워드 개편 (8 → 5)
- 쓰는 키워드: 과열 · 균열 · 사냥(enum 이름 Execute) · 강탈(Plunder) · 정지(Stasis). 잔상 · 연격 · 과부하 enum 은 남아 있지만 은퇴 — `AugmentRules.IsRetired` / `AugmentRules.Active`
- 강탈 새 방식: `AugmentRuntime.StealStat`(처치 시 능력치 빼앗기) · `PlunderSkillScale`(스킬 강화 · 소모) · `SyncRelease`(3개 이상 = 방출), 수치 상수 StealRatio · StealCap* · PlunderMax · PlunderReady
- 정지 용어 [잔향] = 예전 잔상, '연타' = 예전 연격(키워드 아님, `UsesCombo`)
- 인벤토리 키워드 판 배치: `Editor/Dec02SceneFix.cs` 6번 (LayoutKeywordGrid)

## [2026-12-03 01:40] 서브 키워드
- 메인 5(과열 · 균열 · 사냥 · 강탈 · 정지) + 서브 3(잔상 · 연격 · 과부하) — `AugmentRules.IsSub` · `Subs` · `SubStage1/2`(2 · 4개)
- 규칙 검사: `Editor/SubKeywordValidator.cs` (단독 금지 · 메인×서브 분포, 메뉴 EventHorizon/서브 키워드 검사)
- 인벤토리 판 배치: `Editor/Dec02SceneFix.cs` 7번 (LayoutKeywordGridSub)

## [2026-12-03] 게임오버 · 클리어 결과 창 전 '진행 칸 채우기' 연출 (시안 F)
- 연출: `2.script/UI/GameOverRouteIntro.cs` (새 파일) — 검게 → 판 전체 방 칸이 금색으로 채워짐 → 게임오버는 쓰러진 칸 붉게 + '여기서 멈춤' / 클리어는 끝까지 금색 → 한 줄로 접힘 + GAME OVER · ALL CLEAR → 결과 창. 아무 키 · 클릭 = 건너뛰기
- 부르는 곳: `2.script/UI/GameOverUI.cs` Open → IntroThenPanel (Show = 게임오버, ShowClear = 클리어)
- 프리팹 부품: GameOverCanvas/DimBackground/RouteIntro (Row/Cell/Fill · StopLabel · Title) — `Editor/GameOverRouteIntroSetup.cs` (새 파일)가 한 번 자동 설치, 메뉴 EventHorizon/게임오버 진행 칸 연출 다시 설치
- 연출 시안 캔버스: 게임오버 화면 추가 시안 (claude.ai 아티팩트) 'F · 진행 칸 채우기' / '게임오버 F · 멈춘 칸'

## [2026-12-03] 제로포인트 배경 정지
- `2.script/System/PauseClock.cs` (새 파일): 퍼즈 동안 멈추는 시계 — 스크립트는 PauseClock.Time/Dt, 셰이더는 _Time.y - _EHPauseOffset
- 쓰는 곳: BG/FBRingCrown · Room1SGoldRingFx · FloatBob · SlowSpin, Lighting/Room1SPaperFlutter, 셰이더 FogSphere · MoltenGold · Room1SMoodSurface

## [2026-12-03] 타이틀 화면 보스 빛 고리
- `Editor/TitleBossRingSetup.cs` (새 파일): intro 씬 TitleBossRing (Room_FinalBoss 의 GoldRing · FBRingCrown · Crown Rays 복사 + 조명 · 볼륨) 설치, 메뉴 EventHorizon/타이틀 보스 고리 다시 설치

- [2026-12-03] 타이틀 블랙홀: `6. Shader/TitleBlackHole.shader` · `Editor/TitleBlackHoleSetup.cs` (새 파일), 재질 `4. Art/Materials/Title/M_TitleBlackHole.mat`
- [2026-12-03] 타이틀 빛줄기(시안 T4): `6. Shader/TitleStreaks.shader` · `6. Shader/UISoftShade.shader` · `Editor/TitleStreaksSetup.cs` (새 파일), 재질 `4. Art/Materials/Title/M_TitleStreaks.mat` · `M_MenuShade.mat`. intro 씬 TitleStreaks 배경, Menu/MenuShade, DECO/DiamondL·R. 메뉴 EventHorizon/타이틀 빛줄기 + 메뉴 다시 설치
- [2026-12-03] `Editor/InventoryModuleTighten.cs` (새 파일): SampleScene 인벤토리 MODULE 판 높이 270 · 아래 판 · 진행 줄 위치 조정. 메뉴 EventHorizon/인벤토리 모듈 판 아래 여백 줄이기
- [2026-12-03] `Editor/InventoryInnerAlign.cs` (새 파일): SampleScene 인벤토리 STATUS · KEYWORD 판 안쪽 정렬(무기 칸 · 스킬 · 재화 칸 CurrencyCell · 키워드 아이콘) + 아래 판 높이 470. 메뉴 EventHorizon/인벤토리 판 안쪽 정렬
- [2026-12-03] 최종 보스 소리: `5. Sound/SFX/보스/FinalBoss/` (FB_AuraCharge_EnergyBeam · FB_AuraFire_Explosion/Beam/AlienWeapon.mp3). 소리 칸은 `FB_RingWave.prefab` 의 FinalBossRingWave (sfxCharge · sfxFire)
- [2026-12-03] `2.script/System/BuildFreshSettings.cs` (새 파일): 새 빌드 첫 실행 때 저장된 설정(PlayerPrefs) 비움 (빌드 고유 번호 비교)
- [2026-12-03] `2.script/System/TimeScaleGuard.cs` (새 파일): 게임 속도가 느린 채 굳으면 정상 속도로 되돌리는 안전장치 (자동 생성)
- [2026-12-03] `Editor/Dec03FeedbackFix.cs` (새 파일): intro CreditPanel 배경 불투명 · ShopRoom_1S NPC 그림을 2S 에서 복사. 메뉴 EventHorizon/12-03 피드백 고침 다시 적용
- [2026-12-03] `2.script/Effect/FxMarkMotion.cs` (새 파일): 표식 이펙트 움직임 — FxTint.cs 에서 떼어냄 (FX2_Mark.prefab 이 가리킴)
- [2026-12-03] 창 이름칸 분리 + 프로필 칸 스파인 (UI 원본 PSD 레이어에서 뽑음)
  - 새 그림 `4. Art/Textures/UI/HUD/`: `Panel_Frame_Plain.png`(이름칸 없는 판, 9분할 테두리 140) · `Panel_NameBar.png`(이름칸) · `Profile_BG.png` · `Profile_Frame.png`(프로필 칸 배경 · 테두리)
  - `Editor/PanelNameBarSetup.cs` (새 파일): 예전 판 그림(Panel_Frame_Sharp)을 쓰는 곳을 전부 새 판으로 바꾸고, 창마다 `NameBar` 오브젝트를 판 안쪽 위에 붙여 제목 글자를 그 안에 넣음. battle Canvas/Profile 은 BG(잘라내기) > SpinePortrait(대화창 헤네시 복사) > Frame. 메뉴 EventHorizon/이름칸 분리 + 프로필 스파인 다시 적용
  - 대상: SampleScene Canvers/InventoryPanel(창 7개) · GameOverCanvas · ItemSwapCanvas · ShopCanvas_Base · StatUpgradeCanvas
  - 인벤토리 쪽 제목(HeadText · status)은 이제 `<창>/Back/Art/NameBar/` 아래에 있음. Panel_Frame_Sharp.png · Profile01.png 는 남겨 둠(안 씀)
- [2026-12-03] `1.Prefab/Effect/Enemy/Cutscene_MidKnight.prefab` (새 파일): 최종 보스 처치 뒤 연출에 나오는 검사 — 중간 보스 검사 발도 그림 11장(SpriteFrameSequence). Room_FinalBoss 의 컷신 덮어쓰기가 가리킴
- [2026-12-03] 최종 보스 처치 뒤 연출: FinalBossController.HookDefeatCutscene → CutsceneSequencer.PrepareDefeatFor (방 안의 Boss2_IntroCutscene '패배 연출'을 빌려 씀)
- [2026-12-03] 체력 구슬 모양: `Etc/Resources/HealOrb.prefab` = Back · Shell(구 + `M_HealOrb_Shell`) · Star(`M_HealOrb_Star`). 재질은 `4. Art/Materials/VFX/Common/`
- [2026-12-03] 팀원 스킬 가져오기: `2.script/skill/` FractureChainSkill(균열 사슬) · JudgementScaleSkill(심판의 천칭) · GauntletEchoSkill(잔타) · RingLineFx · ShockRingFx / `1.Prefab/Skill/` Skill_FractureChains · Skill_Judgement · Skill_HeatRelease · Skill_GauntletEcho + 연속 베기 색 프리팹(_Neutral · _Fracture)
  - 무기 고유 스킬: WeaponData.weaponSkill → PlayerController.SwitchWeapon → CharacterSkills.SetWeaponSkill (0번 칸 = A키)
  - 기본 공격 색: WeaponData.PrefabFor(CombatEvents.AttackFx) — AugmentRuntime.PickAttackFx 가 정함. 프리팹 `1.Prefab/Effect/weapon/*/…_Neutral · _Fracture`, 재질 `4. Art/Materials/VFX/AttackNeutral · AttackFracture`, 애니 `4. Art/VFX/Skill/`
- [2026-12-03] 새 스킬 소리: 균열 사슬 · 심판의 천칭 · 열 방출 · 불씨 핵 · 잔타 프리팹의 소리 칸에 기존 파일 연결. 심판 찌르기만 `5. Sound/SFX/공격/근접/검/SwordStabRing_01_Loud.wav` (SwordStabRing_01 을 6.5dB 키운 복사본). 크기는 각 스킬 스크립트의 …SfxVolume 칸
- [2026-12-03] 심판의 천칭 내려베기 소리: `5. Sound/SFX/보스/FinalBoss/FB_SpearFall_Slice_Cut.ogg` (FB_SpearFall_Slice 앞 0.32초 무음 · 바람 소리를 잘라낸 복사본. 원본은 최종 보스가 그대로 씀)
- [2026-12-03] 스킬 아이콘 추가 `4. Art/Textures/UI/skill/`: SkillIcon_FractureBind(균열 결박) · SkillIcon_Execution(처형 집행) · SkillIcon_Supernova(초신성) · SkillIcon_AftershockHit(여진 타격) — 512×512 마름모, 기존 무기 스킬 아이콘과 같은 크기로 맞춤
- [2026-12-03] 처형 선고 내려베기 소리: `5. Sound/SFX/스킬/Execution_HeavySlash.wav` (Hit_Slash_Multi_01 + Hit_Hammer_Single_01 을 겹쳐 만든 합성본). 앞서 만든 FB_SpearFall_Slice_Cut.ogg 는 이제 연결된 곳 없음
- [2026-12-03] 처형 선고 사슬 소리: `5. Sound/SFX/스킬/Execution_ChainHeavy.wav` (FB_ChainDrag 를 음높이 70%로 낮추고 저음을 키워 0.8초로 자른 복사본). 균열 결박은 원본 FB_ChainDrag 그대로
- [2026-12-03] 배경 교체 (RoomExport 패키지 3개 → 로비 · 2스테이지 상점 · 최종 보스방). 패키지를 통째로 가져오지 않고 배경 부분만 골라 넣음: 방 프리팹은 타일맵(Grid) · 전투 요소는 그대로, 배경 묶음만 교체
  - 새 폴더: `BossFog/`(보스방 안개 · 앞쪽 실루엣: Scripts · Shaders · Materials · Resources), `MT/1스테이지 맵/`(2스테이지 상점 근경 · 중경 재질과 그림), `MT/제단/`(황금링), `6. Shader/Billboard` · `6. Shader/LobbyWindow`, `4. Art/Materials/Shader/Billboard` · `LobbyWindow`, `4. Art/Textures/Environment/Billboard`
  - 새 모델: `1.Prefab/Room/1S/황금링.fbx`, `1.Prefab/Room/2S/model/근경.fbx` · `중경.fbx`, `1.Prefab/Room/Shop/유리창.fbx` · `책장1.fbx` · `책장3.fbx` · `책장 사라진거.fbx`
  - 새 스크립트: `2.script/BG/` BillboardFrameFit · BillboardGlitch · LobbyWindowDepth · MoltenFlowTracer · ShopLightShaft, `2.script/Lighting/` LobbyMood · Room1SLightFx, `2.script/Weather/TextValuePaste`, `BossFog/Scripts/` BossFogController · BossForegroundPiece
  - 가져오지 않은 것: 팀원 쪽 에디터 도구(Assets/Editor, BossFog/Editor), RoomExport_Docs, _Test, unused, 타일 에셋, 배경이 아닌 스크립트 · 프리팹 전부
  - [2026-12-03] `Lobby/LobbyRoom_2S` 에도 2스테이지 상점과 같은 배경(근경 · 중경 · 빛줄기 · 날씨/안개/전광판 컴포넌트)을 넣음. 두 방은 타일맵이 같은 쌍둥이
- [2026-12-03] 망치 무기 스킬 격진: `1.Prefab/Skill/Skill_HammerQuake.prefab` + `2.script/skill/HammerQuakeSkill.cs` (Hammer.asset 의 weaponSkill). 아이콘 `4. Art/Textures/UI/skill/SkillIcon_HammerQuake.png`
- [2026-12-03] 피격 이펙트 색 규칙: `2.script/Effect/HitFxTint.cs` (Hit · sword_hit · sword_hit_Spawner 프리팹 뿌리). 색은 CombatEvents.HitFxTheme
- [2026-12-03] 진행할수록 적 강화: `StageFlow.EnemyStatMul` (StagePlan.cs) → Enemy.Awake
- [2026-12-03] `Editor/Dec03SwapHintFix.cs` — 교체 창 버튼 안내 위치 (씬 1회 수정)
- [2026-12-04] `2.script/System/PerfTuning.cs` — 빌드 성능 조절(웹: 화면 배율 0.8 · 그림자 거리 30 / PC: 프레임 상한). 방 이동 중 재입력 차단은 `MapManager.IsEntering`
