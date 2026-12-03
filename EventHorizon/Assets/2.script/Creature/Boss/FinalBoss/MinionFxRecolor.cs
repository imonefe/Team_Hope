using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [2026-12-01 신규] 최종 보스 하수인(궁수 · 검사)의 스킬 색을 '금색 메인 + 채도 낮은 청록 서브'로 바꾼다.
///
/// 원본 중간 보스는 진짜 중간 보스 방에서도 쓰므로 파일은 건드리지 않고, 소환할 때(FinalBossController.SpawnMinion) 실행 중에만 바꾼다.
///  1) 하수인 스크립트(BossController 계열)의 필드를 훑어서
///     - 이펙트 프리팹(GameObject · 컴포넌트) → 숨겨 둔 '색 바꾼 복사본(템플릿)'으로 바꿔 끼움 (이후 Instantiate 하면 바뀐 색으로 나옴)
///     - 재질 → 색 바꾼 복사 재질로, 색(Color) · 그레이디언트 값 → 바꾼 색으로
///     - [Serializable] 묶음 · 배열 · 리스트 안쪽까지 (예: 패턴 목록 안의 이펙트 프리팹)
///  2) 템플릿 안에서는 재질 색 속성 전부, 파티클 색(시작 · 수명 · 속도 · 꼬리), 스프라이트 · 선 · 꼬리 렌더러 색, 2D 라이트 색, 붙은 스크립트의 색 값을 바꿈
/// 색 규칙: 한 묶음(이펙트 하나 또는 스크립트 하나)에서 가장 많이 쓰인 색 계열 → 금색, 나머지 색 계열 → 청록. 밝기(HDR 세기) · 투명도 · 흰색 · 회색은 그대로
/// [2026-12-02] 투톤 보장: 나머지 색 계열 비중이 minSubShare 보다 적으면(한 가지 색 계열 이펙트) 밝기로 나눔 → 밝기 중간값 이상 = 금색, 아래 = 청록
/// 바꿀 수 없는 것: 텍스처 그림 자체의 색, 코드에 숫자로 직접 적힌 색
/// 템플릿은 방 아래 꺼 둔 오브젝트(MinionFxTemplates)에 모아 두고 두 하수인 · 다시 소환할 때 함께 씀 (방이 사라지면 같이 사라짐)
/// </summary>
public class MinionFxRecolor
{
    public float goldHue = 0.115f, goldMaxSat = 0.82f;
    public float tealHue = 0.475f, tealMaxSat = 0.85f;   // [2026-12-02] 0.4 → 0.85 (또렷한 청록)
    [Tooltip("주 색상에서 이만큼(색상환 0~1) 안이면 금색, 밖이면 청록")]
    public float mainHueRange = 0.12f;
    public bool recolorWarnings = true;   // [2026-12-02] false 면 경고 박스 프리팹 · 이름에 warn 이 든 값은 그대로
    [Tooltip("[2026-12-02] 주 색상 밖 색의 비중이 이보다 적으면 색 계열 대신 밝기로 금색 · 청록을 나눔")]
    public float minSubShare = 0.2f;
    [Tooltip("[2026-12-02] HDR 세기 조정 (유니티 Intensity 단위, −1 = 절반). 1 을 넘는 HDR 색만 바뀜 (흰색 · 회색 HDR 포함)")]
    public float hdrIntensityShift = 0f;

    readonly Transform holder;
    readonly Dictionary<GameObject, GameObject> templates = new Dictionary<GameObject, GameObject>();
    readonly Dictionary<Material, Material> mats = new Dictionary<Material, Material>();
    readonly HashSet<Material> runtimeDone = new HashSet<Material>();
    readonly List<Material> created = new List<Material>();
    float mainHue = -1f;
    bool splitByBright;     // [2026-12-02] true = 밝기로 나눔
    float brightSplit;      // [2026-12-02] 이 밝기 이상 = 금색
    List<Color> sampling;   // null 이 아니면 '색 모으기' 단계 (바꾸지 않고 모으기만)

    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public MinionFxRecolor(Transform parent)
    {
        var h = new GameObject("MinionFxTemplates");
        h.SetActive(false);   // 꺼 둔 부모 아래 → 템플릿은 실행되지 않음. Instantiate 하면 켜진 채로 복사됨
        if (parent != null) h.transform.SetParent(parent, false);
        holder = h.transform;
    }

    /// <summary>하수인 하나에 적용 (소환 직후, 패턴을 쓰기 전에)</summary>
    public void Apply(BossController boss)
    {
        if (boss == null) return;
        foreach (var mb in boss.GetComponents<MonoBehaviour>())
        {
            if (!(mb is BossController)) continue;
            WithMainHue(() => Walk(mb, 0), () => Walk(mb, 0));
        }
    }

    public void Dispose()
    {
        foreach (var m in created) if (m != null) UnityEngine.Object.Destroy(m);
        created.Clear();
        if (holder != null) UnityEngine.Object.Destroy(holder.gameObject);
    }

    // 먼저 색을 모아 주 색상을 정한 뒤 실제로 바꿈
    void WithMainHue(Action collect, Action apply)
    {
        float keepHue = mainHue;
        bool keepSplit = splitByBright;   // [2026-12-02]
        float keepBright = brightSplit;   // [2026-12-02]
        var keepSampling = sampling;
        sampling = new List<Color>();
        collect();
        mainHue = MainHue(sampling);
        DecideSplit(sampling);            // [2026-12-02] 색 계열로 나눌지 밝기로 나눌지
        sampling = null;
        apply();
        mainHue = keepHue;
        splitByBright = keepSplit;
        brightSplit = keepBright;
        sampling = keepSampling;
    }

    float MainHue(List<Color> cols)
    {
        float x = 0f, y = 0f;
        foreach (var c in cols)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.2f || v <= 0.02f) continue;
            float w = s * Mathf.Min(v, 4f) * Mathf.Max(c.a, 0.1f);
            x += Mathf.Cos(h * Mathf.PI * 2f) * w;
            y += Mathf.Sin(h * Mathf.PI * 2f) * w;
        }
        if (x * x + y * y < 1e-6f) return -1f;
        float a = Mathf.Atan2(y, x) / (Mathf.PI * 2f);
        return a < 0f ? a + 1f : a;
    }

    // [2026-12-02] 주 색상 밖 색의 비중이 적으면 밝기로 나눔 (밝기 = HSV 의 V, HDR 세기 포함 · 색 하나당 같은 무게의 중간값)
    void DecideSplit(List<Color> cols)
    {
        float wMain = 0f, wSub = 0f;
        var vs = new List<float>();
        foreach (var c in cols)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.08f || v <= 0f) continue;   // Map 에서 그대로 두는 색은 빼고
            if (mainHue < 0f || HueDist(h, mainHue) <= mainHueRange) wMain += 1f; else wSub += 1f;
            vs.Add(v);
        }
        splitByBright = vs.Count > 1 && wSub < (wMain + wSub) * minSubShare;
        if (!splitByBright) return;
        vs.Sort();
        brightSplit = vs[vs.Count / 2];   // 중간값 (같은 값이 많으면 그 값까지 금색)
        if (brightSplit <= vs[0]) splitByBright = false;   // 밝기가 다 같으면 나눌 수 없음 → 원래 규칙
    }

    static float HueDist(float a, float b) { float d = Mathf.Abs(a - b) % 1f; return Mathf.Min(d, 1f - d); }

    Color Map(Color c)
    {
        if (sampling != null) { sampling.Add(c); return c; }
        Color.RGBToHSV(c, out float h, out float s, out float v);
        if (s < 0.08f || v <= 0f) return Dim(c);   // 흰색 · 회색 · 검은색은 색 그대로 ([2026-12-02] HDR 세기만 조정)
        bool main = splitByBright ? v >= brightSplit                            // [2026-12-02] 한 가지 색 계열 → 밝은 쪽 금색 · 어두운 쪽 청록
                                  : (mainHue < 0f || HueDist(h, mainHue) <= mainHueRange);
        Color o = Color.HSVToRGB(main ? goldHue : tealHue, Mathf.Min(s, main ? goldMaxSat : tealMaxSat), v, true);
        o.a = c.a;
        return Dim(o);   // [2026-12-02]
    }

    // [2026-12-02] HDR 색(가장 큰 값 > 1)만 세기를 2^hdrIntensityShift 배로 (유니티 색 창의 Intensity 를 그만큼 내린 것과 같음)
    Color Dim(Color c)
    {
        if (hdrIntensityShift == 0f || Mathf.Max(c.r, Mathf.Max(c.g, c.b)) <= 1f) return c;
        float k = Mathf.Pow(2f, hdrIntensityShift);
        return new Color(c.r * k, c.g * k, c.b * k, c.a);
    }

    Gradient MapGradient(Gradient g)
    {
        if (g == null) return null;
        var keys = g.colorKeys;
        for (int i = 0; i < keys.Length; i++) keys[i].color = Map(keys[i].color);
        if (sampling != null) return g;
        var ng = new Gradient { mode = g.mode };
        ng.SetKeys(keys, g.alphaKeys);
        return ng;
    }

    ParticleSystem.MinMaxGradient MapMM(ParticleSystem.MinMaxGradient g)
    {
        switch (g.mode)
        {
            case ParticleSystemGradientMode.Color: return new ParticleSystem.MinMaxGradient(Map(g.color));
            case ParticleSystemGradientMode.TwoColors: return new ParticleSystem.MinMaxGradient(Map(g.colorMin), Map(g.colorMax));
            case ParticleSystemGradientMode.Gradient: return new ParticleSystem.MinMaxGradient(MapGradient(g.gradient));
            case ParticleSystemGradientMode.TwoGradients: return new ParticleSystem.MinMaxGradient(MapGradient(g.gradientMin), MapGradient(g.gradientMax));
            case ParticleSystemGradientMode.RandomColor:
                var r = new ParticleSystem.MinMaxGradient(MapGradient(g.gradient)); r.mode = ParticleSystemGradientMode.RandomColor; return r;
        }
        return g;
    }

    // ───────── 재질 ─────────
    void RecolorMaterial(Material m)
    {
        Shader sh = m.shader;
        if (sh == null) return;
        int n = sh.GetPropertyCount();
        for (int i = 0; i < n; i++)
        {
            if (sh.GetPropertyType(i) != ShaderPropertyType.Color) continue;
            string name = sh.GetPropertyName(i);
            if (m.HasProperty(name)) m.SetColor(name, Map(m.GetColor(name)));
        }
    }

    Material MatFor(Material m)
    {
        if (m == null) return null;
        if (sampling != null) { RecolorMaterial(m); return m; }   // 색 모으기만
        if (mats.TryGetValue(m, out var r)) return r;
        if (m.GetInstanceID() < 0)   // 실행 중에 만든 재질 → 그 자리에서 바꿈 (한 번만)
        {
            if (runtimeDone.Add(m)) RecolorMaterial(m);
            return m;
        }
        r = new Material(m) { name = m.name + " (하수인)" };
        RecolorMaterial(r);
        mats[m] = r;
        mats[r] = r;
        created.Add(r);
        return r;
    }

    // ───────── 프리팹 → 색 바꾼 템플릿 ─────────
    GameObject TemplateFor(GameObject prefab)
    {
        if (prefab == null || prefab.scene.IsValid()) return null;   // 씬 물체(자기 자식 등)는 그대로
        if (templates.TryGetValue(prefab, out var t)) return t;
        if (!recolorWarnings && prefab.GetComponentInChildren<WarningZone>(true) != null) { templates[prefab] = null; return null; }
        var inst = UnityEngine.Object.Instantiate(prefab, holder);
        inst.name = prefab.name;
        templates[prefab] = inst;   // 먼저 등록 (서로 가리키는 프리팹 대비)
        templates[inst] = inst;
        WithMainHue(() => RecolorObject(inst), () => RecolorObject(inst));
        return inst;
    }

    void RecolorObject(GameObject root)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < ms.Length; i++)
            {
                var nm = MatFor(ms[i]);
                if (nm != ms[i]) { ms[i] = nm; changed = true; }
            }
            if (changed) r.sharedMaterials = ms;

            if (r is SpriteRenderer sr) sr.color = Map(sr.color);
            else if (r is LineRenderer lr) { var g = MapGradient(lr.colorGradient); if (sampling == null) lr.colorGradient = g; }
            else if (r is TrailRenderer tr) { var g = MapGradient(tr.colorGradient); if (sampling == null) tr.colorGradient = g; }
        }
        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main; var sc = MapMM(main.startColor); if (sampling == null) main.startColor = sc;
            var col = ps.colorOverLifetime; if (col.enabled) { var c = MapMM(col.color); if (sampling == null) col.color = c; }
            var cbs = ps.colorBySpeed; if (cbs.enabled) { var c = MapMM(cbs.color); if (sampling == null) cbs.color = c; }
            var tr = ps.trails;
            if (tr.enabled)
            {
                var a = MapMM(tr.colorOverLifetime); var b = MapMM(tr.colorOverTrail);
                if (sampling == null) { tr.colorOverLifetime = a; tr.colorOverTrail = b; }
            }
        }
        foreach (var comp in root.GetComponentsInChildren<Component>(true))
        {
            if (comp == null) continue;
            if (comp.GetType().Name == "Light2D")   // URP 2D 라이트 (이름으로 찾아서 어셈블리 참조 없이)
            {
                var prop = comp.GetType().GetProperty("color");
                if (prop != null && prop.CanWrite && prop.PropertyType == typeof(Color))
                {
                    var c = Map((Color)prop.GetValue(comp));
                    if (sampling == null) prop.SetValue(comp, c);
                }
            }
            if (comp is MonoBehaviour mb) Walk(mb, 0);
        }
    }

    // ───────── 스크립트 필드 훑기 ─────────
    void Walk(object obj, int depth)
    {
        if (obj == null) return;
        for (Type tt = obj.GetType(); tt != null && tt != typeof(MonoBehaviour) && tt != typeof(Behaviour) && tt != typeof(Component)
             && tt != typeof(UnityEngine.Object) && tt != typeof(object) && tt != typeof(ValueType); tt = tt.BaseType)
        {
            foreach (var f in tt.GetFields(Flags))
            {
                if (f.IsInitOnly || f.IsLiteral) continue;
                if (!recolorWarnings && f.Name.IndexOf("warn", StringComparison.OrdinalIgnoreCase) >= 0) continue;   // [2026-12-02] 경고(warn) 값은 원래 색
                if (!Interesting(f.FieldType, depth)) continue;
                object v;
                try { v = f.GetValue(obj); } catch { continue; }
                object nv = Process(v, f.FieldType, depth);
                if (sampling != null) continue;
                if (!ReferenceEquals(v, nv) || f.FieldType.IsValueType)
                {
                    try { f.SetValue(obj, nv); } catch { }
                }
            }
        }
    }

    static bool IsUserSerializable(Type t)
    {
        if (t.IsPrimitive || t.IsEnum || t == typeof(string)) return false;
        if (typeof(UnityEngine.Object).IsAssignableFrom(t) || typeof(Delegate).IsAssignableFrom(t)) return false;
        string ns = t.Namespace ?? "";
        if (ns.StartsWith("UnityEngine") || ns.StartsWith("System") || ns.StartsWith("Spine")) return false;
        return t.IsDefined(typeof(SerializableAttribute), false);
    }

    bool Interesting(Type t, int depth)
    {
        if (depth > 4) return false;
        if (t == typeof(Color) || t == typeof(Gradient)) return true;
        if (typeof(GameObject).IsAssignableFrom(t) || typeof(Material).IsAssignableFrom(t) || typeof(Component).IsAssignableFrom(t)) return true;
        if (t.IsArray) return t.GetArrayRank() == 1 && Interesting(t.GetElementType(), depth + 1);
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) return Interesting(t.GetGenericArguments()[0], depth + 1);
        return depth < 3 && IsUserSerializable(t);
    }

    object Process(object v, Type t, int depth)
    {
        if (v == null) return null;
        if (v is Color c) return Map(c);
        if (v is Gradient g) return MapGradient(g);
        if (v is Material m) return MatFor(m);
        if (v is GameObject go)
        {
            if (sampling != null) return v;
            if (go == null) return v;   // 지워진 오브젝트
            return TemplateFor(go) ?? go;
        }
        if (v is Component comp)
        {
            if (sampling != null || comp == null || comp.gameObject.scene.IsValid()) return v;
            var tg = TemplateFor(comp.gameObject);
            if (tg == null) return v;
            var c2 = tg.GetComponent(comp.GetType());
            return c2 != null ? c2 : v;
        }
        if (v is Array arr)
        {
            var et = t.GetElementType() ?? typeof(object);
            for (int i = 0; i < arr.Length; i++)
            {
                object e = arr.GetValue(i);
                object ne = Process(e, et, depth + 1);
                if (sampling == null && (!ReferenceEquals(e, ne) || et.IsValueType)) arr.SetValue(ne, i);
            }
            return arr;
        }
        if (v is IList list && t.IsGenericType)
        {
            var et = t.GetGenericArguments()[0];
            for (int i = 0; i < list.Count; i++)
            {
                object e = list[i];
                object ne = Process(e, et, depth + 1);
                if (sampling == null && (!ReferenceEquals(e, ne) || et.IsValueType)) list[i] = ne;
            }
            return list;
        }
        if (IsUserSerializable(v.GetType()))
        {
            Walk(v, depth + 1);   // 구조체는 상자에 담긴 복사본을 고친 뒤 돌려줌 → 호출한 쪽이 다시 넣음
            return v;
        }
        return v;
    }
}
