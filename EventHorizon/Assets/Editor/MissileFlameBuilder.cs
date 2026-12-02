using UnityEditor;
using UnityEngine;

/// <summary>
/// [2026-12-02] 2스테이지 유도탄(missile.prefab) 꼬리에 푸른 불꽃 파티클(자식 "BlueFlame")을 만들어 프리팹에 저장한다.
/// - 유니티가 켜질 때 프리팹에 BlueFlame 이 없으면 한 번 자동으로 만든다.
/// - 다시 만들기: 메뉴 EventHorizon ▸ 유도탄 푸른 불꽃 다시 만들기 (기존 BlueFlame 을 지우고 새로 만듦)
/// - 만든 뒤에는 프리팹의 BlueFlame 파티클을 인스펙터에서 직접 고쳐도 된다 (다시 만들기를 누르지 않는 한 유지).
/// </summary>
[InitializeOnLoad]
public static class MissileFlameBuilder
{
    const string PrefabPath = "Assets/1.Prefab/Enemy/2S/missile.prefab";
    const string MaterialPath = "Assets/4. Art/Materials/VFX/AugmentV2/M2_dot_add.mat";
    const string ChildName = "BlueFlame";

    static MissileFlameBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (p != null && p.transform.Find(ChildName) == null) Build(false);
        };
    }

    [MenuItem("EventHorizon/유도탄 푸른 불꽃 다시 만들기")]
    static void Rebuild() { Build(true); }

    static void Build(bool replace)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null) { Debug.LogWarning("[MissileFlameBuilder] 유도탄 프리팹을 찾지 못함: " + PrefabPath); return; }
        try
        {
            Transform old = root.transform.Find(ChildName);
            if (old != null)
            {
                if (!replace) return;
                Object.DestroyImmediate(old.gameObject);
            }

            // 꼬리 위치 = 탄 그림의 뒤쪽 끝 (그림은 앞이 오른쪽)
            float tailX = -0.65f;
            var sr = root.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null) tailX = sr.sprite.bounds.min.x + 0.05f;

            var go = new GameObject(ChildName);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(tailX, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.85f, 1f, 1f), new Color(0.2f, 0.5f, 1f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;   // 날아간 길에 꼬리가 남게
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 200;

            var em = ps.emission;
            em.rateOverTime = 70f;
            em.rateOverDistance = 20f;   // 빨리 날수록 촘촘하게

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 12f;
            sh.radius = 0.06f;
            sh.rotation = new Vector3(0f, -90f, 0f);   // 원뿔(기본 +z 방향)을 뒤쪽(-x)으로

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.85f, 0.95f, 1f), 0f), new GradientColorKey(new Color(0.25f, 0.55f, 1f), 0.35f), new GradientColorKey(new Color(0.05f, 0.2f, 0.9f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (sr != null) { pr.sortingLayerID = sr.sortingLayerID; pr.sortingOrder = sr.sortingOrder - 1; }   // 탄 바로 뒤
            else pr.sortingOrder = 4004;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[MissileFlameBuilder] 유도탄에 푸른 불꽃을 만들었습니다 (" + PrefabPath + ")");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
