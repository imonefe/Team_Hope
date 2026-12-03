using UnityEditor;
using UnityEngine;

/// <summary>
/// [2026-12-02] 치명타 이펙트 FX_CritFlare 프리팹을 만들고 검 · 해머 · 건틀릿 히트박스의 '치명타 이펙트' 칸에 끼운다.
///  예전 치명타 이펙트(VFX_Classic_04, 외부 팩)를 자체 제작으로 바꾸는 것. 시안: 치명타이펙트_시안A_주황.gif
///  [2026-12-02 v2] 과열 증강과 헷갈려 '짧고 날카롭게 한 번' 으로 줄임 — 불씨 · 주황 심 삭제, 전부 0.35초 안에 끝
///  구성 (반복 없음 — 히트박스가 1초 뒤 지움)
///   Flash  : 노랑-흰 섬광, 0.12초
///   Star   : 주황빛 빨강 네 갈래 별, 0.35초 동안 커졌다 45% 로 줄며 45° 돎
///   Ring   : 주황 고리, 0.3초, 진하기 60%
///   Sparks : 사방으로 튀는 흰빛 불티 8개 (0.2초 안팎)
///   Cross  : 검은 안쪽 십자 (별과 45° 어긋남, 맨 위), 0.35초
/// - 유니티가 켜질 때 프리팹이 없으면 한 번 자동으로 만든다.
/// - 다시 만들기: 메뉴 EventHorizon ▸ 치명타 이펙트 다시 만들기 (프리팹을 새로 덮어씀 — 인스펙터에서 고친 값은 사라짐)
/// - 크기 조절: 프리팹 맨 위(FX_CritFlare)의 Scale 을 바꾸면 전체가 같이 커지고 작아짐
/// </summary>
[InitializeOnLoad]
public static class CritFxBuilder
{
    const string PrefabPath = "Assets/1.Prefab/Effect/VFX/FX_CritFlare.prefab";
    const string MatDir = "Assets/4. Art/Materials/VFX/Crit/";
    static readonly string[] HitboxPaths =
    {
        "Assets/1.Prefab/Hitbox/Player/Sword_hit_box.prefab",
        "Assets/1.Prefab/Hitbox/Player/Hammer_hit_box.prefab",
        "Assets/1.Prefab/Hitbox/Player/Glove_hit_box.prefab",
    };

    static readonly Color StarCol = new Color32(0xFF, 0x6A, 0x1A, 0xFF);
    static readonly Color OrangeCol = new Color32(0xFF, 0x9A, 0x2E, 0xFF);
    static readonly Color YellowCol = new Color32(0xFF, 0xD4, 0x5A, 0xFF);

    static CritFxBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) Build();
        };
    }

    [MenuItem("EventHorizon/치명타 이펙트 다시 만들기")]
    static void Build()
    {
        var mStar = Mat("M_Crit_Star_add"); var mRing = Mat("M_Crit_Ring_add"); var mGlow = Mat("M_Crit_Glow_add");
        var mSpark = Mat("M_Crit_Spark_add"); var mCross = Mat("M_Crit_Cross_alpha");
        if (mStar == null || mRing == null || mGlow == null || mSpark == null || mCross == null)
        {
            Debug.LogWarning("[CritFxBuilder] 재질을 찾지 못해 만들지 않음: " + MatDir);
            return;
        }

        var root = new GameObject("FX_CritFlare");
        try
        {
            // 섬광
            var flash = Make(root, "Flash", mGlow, 3003, 0.12f);
            Main(flash, 1.4f, new Color(1f, 0.92f, 0.7f, 1f));
            Burst(flash, 1);
            SizeCurve(flash, Key(0f, 1f), Key(1f, 0.15f));
            Fade(flash, 1f, 0f);

            // 큰 별 (45° 기울어 시작해 0.6초 동안 45° 더 돎)
            var star = Make(root, "Star", mStar, 3004, 0.35f);
            Main(star, 2.6f, StarCol);
            var sm = star.main; sm.startRotation = 45f * Mathf.Deg2Rad;
            Burst(star, 1);
            SizeCurve(star, Key(0f, 0.25f), Key(0.25f, 1f), Key(1f, 0.45f));
            Spin(star, 128f);
            Fade(star, 1f, 0f);

            // 고리
            var ring = Make(root, "Ring", mRing, 3001, 0.3f);
            Main(ring, 2.2f, new Color(1f, 0.55f, 0.15f, 1f));
            Burst(ring, 1);
            SizeCurve(ring, Key(0f, 0.15f, 0f, 3f), Key(0.6f, 0.95f, 0.4f, 0.4f), Key(1f, 1f));
            Fade(ring, 0.6f, 0f);

            // 불티: 사방으로
            var sparks = Make(root, "Sparks", mSpark, 3005, 0.28f);
            var spm = sparks.main;
            spm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.28f);
            spm.startSpeed = new ParticleSystem.MinMaxCurve(4f, 6f);
            spm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
            spm.startColor = new ParticleSystem.MinMaxGradient(YellowCol, new Color(1f, 0.95f, 0.85f, 1f));
            spm.gravityModifier = 0.3f;
            Burst(sparks, 8);
            var ssh = sparks.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Circle; ssh.radius = 0.05f;
            var srd = sparks.GetComponent<ParticleSystemRenderer>();
            srd.renderMode = ParticleSystemRenderMode.Stretch; srd.lengthScale = 2.5f; srd.velocityScale = 0.04f;
            Fade(sparks, 1f, 0f);

            // 검은 안쪽 십자 (빛 위에 그려 검게 보이도록 반투명 재질 · 맨 위)
            var cross = Make(root, "Cross", mCross, 3006, 0.35f);
            Main(cross, 1.7f, Color.black);
            var cm = cross.main; cm.startRotation = 90f * Mathf.Deg2Rad;
            Burst(cross, 1);
            SizeCurve(cross, Key(0f, 0.3f), Key(0.25f, 1f), Key(1f, 0.5f));
            Spin(cross, 128f);
            var col = cross.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.95f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            root.transform.localScale = Vector3.one * 0.8f;   // [2026-12-02] 전체 크기 80%
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }

        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        int set = 0;
        foreach (var hp in HitboxPaths)
        {
            var hb = PrefabUtility.LoadPrefabContents(hp);
            if (hb == null) { Debug.LogWarning("[CritFxBuilder] 히트박스 프리팹 없음: " + hp); continue; }
            try
            {
                bool changed = false;
                foreach (var mb in hb.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    var so = new SerializedObject(mb);
                    var prop = so.FindProperty("criticalHitEffectPrefab");
                    if (prop == null) continue;
                    prop.objectReferenceValue = fx;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                if (changed) { PrefabUtility.SaveAsPrefabAsset(hb, hp); set++; }
            }
            finally { PrefabUtility.UnloadPrefabContents(hb); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[CritFxBuilder] 치명타 이펙트 FX_CritFlare 만듦 · 히트박스 " + set + "개에 연결 (" + PrefabPath + ")");
    }

    // ───────── 도움 함수 ─────────

    static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + name + ".mat");

    static Keyframe Key(float t, float v) => new Keyframe(t, v);
    static Keyframe Key(float t, float v, float inT, float outT) => new Keyframe(t, v, inT, outT);

    static ParticleSystem Make(GameObject root, string name, Material mat, int order, float life)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = life;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 50;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortingOrder = order;
        return ps;
    }

    static void Main(ParticleSystem ps, float size, Color c)
    {
        var m = ps.main; m.startSize = size; m.startColor = c;
    }

    static void Burst(ParticleSystem ps, int count)
    {
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
    }

    static void SizeCurve(ParticleSystem ps, params Keyframe[] keys)
    {
        var s = ps.sizeOverLifetime; s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys));
    }

    static void Spin(ParticleSystem ps, float degPerSec)
    {
        var r = ps.rotationOverLifetime; r.enabled = true;
        r.z = degPerSec * Mathf.Deg2Rad;
    }

    static void Fade(ParticleSystem ps, float from, float to)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(from, 0f), new GradientAlphaKey(from, 0.35f), new GradientAlphaKey(to, 1f) });
        col.color = g;
    }
}
