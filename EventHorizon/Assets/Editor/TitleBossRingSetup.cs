using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// [2026-12-03] 타이틀(intro 씬) 로고 뒤에 최종 보스방의 동그란 빛 고리를 그대로 가져와 설치 (할로우 나이트풍 가운데 타이틀)
///  - Room_FinalBoss 프리팹에서 GoldRing(금색 고리) · GoldRing Crown(FBRingCrown 일식 · 코로나 · HUD 고리) · Crown Rays(빛줄기)를 복사
///  - intro 씬에 TitleBossRing 으로 놓고, 로고 뒤 위치 · 크기로 줄임 (원래 고리 반지름 → ringRadius)
///  - 조명: 고리 앞에 따뜻한 점광원 2개 (intro 씬엔 조명이 없어서 금속 고리가 검게 보임)
///  - 블룸: 최종 보스방 분위기 볼륨(이름에 Mood) 프로필을 그대로 쓰는 전역 볼륨 + 카메라 후처리 켬 (UI 는 영향 없음 — 화면 덮개 캔버스)
///  - 원래 있던 Title/OrbitLines(궤도선 그림)는 끔 (지우지 않음)
/// 씬 파일은 유니티가 켜진 동안 손으로 고치지 않으므로 에디터 스크립트로. 한 번 자동 실행, 다시 하려면 메뉴 EventHorizon/타이틀 보스 고리 다시 설치
/// </summary>
[InitializeOnLoad]
public static class TitleBossRingSetup
{
    const string Key = "EH_TitleBossRing_v1";
    const string ScenePath = "Assets/0.Scenes/intro.unity";
    const string RoomPath = "Assets/1.Prefab/Room/1S/Room_FinalBoss.prefab";
    const string RootName = "TitleBossRing";
    // 로고 가운데 높이 (카메라 직교 크기 5 기준 월드 단위) · 고리 반지름
    static readonly Vector3 Center = new Vector3(0f, 1.3f, 0f);
    const float RingRadius = 3.1f;

    static TitleBossRingSetup()
    {
        EditorApplication.delayCall += TryAuto;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryAuto; };
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (EditorPrefs.GetBool(Key, false)) return;
        if (Apply()) EditorPrefs.SetBool(Key, true);
    }

    [MenuItem("EventHorizon/타이틀 보스 고리 다시 설치")]
    static void Menu() { Apply(); }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }

    static bool RingBounds(Transform ring, out Vector3 c, out float R)
    {
        c = ring.position; R = 0f;
        var rs = ring.GetComponentsInChildren<Renderer>(true);
        bool has = false; Bounds b = default;
        foreach (var r in rs)
        {
            if (r is ParticleSystemRenderer) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        if (!has) return false;
        c = b.center; R = Mathf.Max(b.extents.x, b.extents.y);
        return R > 0.01f;
    }

    static bool Apply()
    {
        if (EditorApplication.isPlaying) return false;
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
        if (!scene.IsValid()) { Debug.LogWarning("[타이틀 보스 고리] intro 씬을 못 열었음"); return false; }

        GameObject room = PrefabUtility.LoadPrefabContents(RoomPath);
        if (room == null) { Debug.LogWarning("[타이틀 보스 고리] Room_FinalBoss 프리팹 없음"); return false; }
        try
        {
            Transform ring = FindDeep(room.transform, "GoldRing");
            Transform crown = FindDeep(room.transform, "GoldRing Crown");
            Transform rays = FindDeep(room.transform, "Crown Rays");
            if (ring == null || !RingBounds(ring, out Vector3 c, out float R))
            { Debug.LogWarning("[타이틀 보스 고리] Room_FinalBoss 에서 GoldRing 을 못 찾음"); return false; }

            // 예전 설치 지우고 새로
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == RootName) Object.DestroyImmediate(go);

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Center;

            GameObject Copy(Transform src)
            {
                if (src == null) return null;
                GameObject g = Object.Instantiate(src.gameObject);
                g.name = src.name;
                SceneManager.MoveGameObjectToScene(g, scene);
                g.transform.SetPositionAndRotation(Center + (src.position - c), src.rotation);
                g.transform.localScale = src.lossyScale;
                g.transform.SetParent(root.transform, true);
                g.SetActive(true);
                return g;
            }

            GameObject ringCopy = Copy(ring);
            bool crownInsideRing = crown != null && crown.IsChildOf(ring);
            bool raysInsideCrown = crown != null && rays != null && rays.IsChildOf(crown);
            bool raysInsideRing = rays != null && rays.IsChildOf(ring);
            GameObject crownCopy = crownInsideRing ? FindDeep(ringCopy.transform, "GoldRing Crown")?.gameObject : Copy(crown);
            GameObject raysCopy = (raysInsideCrown || raysInsideRing) ? null : Copy(rays);
            var crownComp = crownCopy != null ? crownCopy.GetComponent<FBRingCrown>() : null;
            if (crownComp != null)
            {
                crownComp.ring = ringCopy.transform;
                crownComp.useManualRing = false;
                if (raysCopy != null) crownComp.rays = raysCopy.transform;
                else if (raysInsideCrown) crownComp.rays = FindDeep(crownCopy.transform, "Crown Rays");
                else if (raysInsideRing) crownComp.rays = FindDeep(ringCopy.transform, "Crown Rays");
            }

            // 원래 고리 반지름 R → RingRadius
            root.transform.localScale = Vector3.one * (RingRadius / R);

            // 조명 (따뜻한 점광원 2개, 고리 앞)
            for (int i = 0; i < 2; i++)
            {
                var lg = new GameObject(i == 0 ? "RingLight_Left" : "RingLight_Right");
                SceneManager.MoveGameObjectToScene(lg, scene);
                lg.transform.SetParent(root.transform, false);
                lg.transform.position = Center + new Vector3(i == 0 ? -RingRadius * 0.8f : RingRadius * 0.8f, RingRadius * 0.5f, -RingRadius * 1.2f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.86f, 0.62f);
                l.intensity = 3f;
                l.range = RingRadius * 4f;
            }

            // 블룸 — 최종 보스방 분위기 볼륨 프로필 그대로
            Volume roomVol = null;
            foreach (var v in room.GetComponentsInChildren<Volume>(true))
                if (v.sharedProfile != null && (roomVol == null || v.name.Contains("Mood"))) roomVol = v;
            if (roomVol != null)
            {
                var vg = new GameObject("RingMoodVolume");
                SceneManager.MoveGameObjectToScene(vg, scene);
                vg.transform.SetParent(root.transform, false);
                var vol = vg.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 1f;
                vol.sharedProfile = roomVol.sharedProfile;
            }
            foreach (var go in scene.GetRootGameObjects())
                foreach (var cam in go.GetComponentsInChildren<Camera>(true))
                {
                    var data = cam.GetUniversalAdditionalCameraData();
                    if (data != null) { data.renderPostProcessing = true; EditorUtility.SetDirty(data); }
                }

            // 원래 궤도선 그림은 끔 (지우지 않음)
            foreach (var go in scene.GetRootGameObjects())
            {
                var orbit = FindDeep(go.transform, "OrbitLines");
                if (orbit != null) { orbit.gameObject.SetActive(false); EditorUtility.SetDirty(orbit.gameObject); }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[타이틀 보스 고리] intro 씬에 설치 — 원래 반지름 {R:F1} → {RingRadius}, 볼륨 {(roomVol != null ? roomVol.name : "없음")}, 씬 저장 됨");
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(room);
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
