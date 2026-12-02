using UnityEngine;

/// <summary>
/// [2026-12-02] 관리자 스위치: SampleScene 의 TestMaster 를 끄면(오브젝트 또는 컴포넌트) 아래 제작자 키 · Ctrl+Shift+Q 가 전부 꺼지고,
///   메뉴는 일반 배포 상태(게임 종료 보임 · 스테이지 선택 숨김)가 된다. → AdminEnabled
/// [2026-12-01] 제작자 키(테스트 키) 켜기 / 끄기.
///
/// - 전시 모드(ExhibitionMode)에서는 Ctrl + Shift + Q 를 누를 때마다 켜고 끈다 (화면에 안내 문구).
///   시작값: 에디터 = 켜짐(테스트 편하게), 빌드 = 꺼짐(관람객이 눌러도 아무 일 없게).
/// - 전시 모드가 꺼져 있으면(전시 종료 후 · 웹 빌드) 늘 켜짐 — 예전처럼 동작.
/// - 제작자 키: Ctrl+1~6 (TestMaster) · F8 모듈 시험 방 · F12 스크린샷 멈춤 · F9 금고리 조절 패널. [2026-12-02] 켜져 있으면 메뉴에 게임 종료 버튼도 보임 (ExhibitionMode)
///   새 제작자 키를 만들면 처리 맨 앞에 if (!DevKeys.On) return; 을 넣을 것.
/// </summary>
public static class DevKeys
{
    static bool toggled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { toggled = Application.isEditor; baked = -1; }

    /// <summary>제작자 키를 받아도 되는지 — [2026-12-02] 관리자(TestMaster)가 꺼져 있으면 늘 false</summary>
    public static bool On => AdminEnabled && (!ExhibitionMode.Active || toggled);

    /// <summary>[2026-12-02] 관리자 기능 전체 스위치 = SampleScene 의 TestMaster 가 켜져 있는지.
    /// 게임 씬에서는 TestMaster 를 직접 보고, 그 전(인트로 등)에는 에디터가 적어 둔 Resources/AdminSwitch 값을 씀.</summary>
    public static bool AdminEnabled
    {
        get
        {
            if (TestMaster.Live != null) return TestMaster.Live.isActiveAndEnabled;
            if (baked < 0)
            {
                var ta = Resources.Load<TextAsset>("AdminSwitch");
                baked = ta != null && ta.text.Trim() == "1" ? 1 : 0;   // 파일이 없으면 꺼짐 (안전하게)
            }
            return baked == 1;
        }
    }
    static int baked = -1;

    /// <summary>Ctrl + Shift + Q — 켜기 / 끄기를 뒤집고 지금 상태를 돌려줌</summary>
    public static bool Toggle()
    {
        toggled = !toggled;
        return toggled;
    }
}
