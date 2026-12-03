using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// [2026-12-03 신규] 피격 이펙트 색 입히기
//   피격 이펙트 프리팹에 붙이면, 만들어지는 순간의 공격 색(CombatEvents.HitFxTheme)을 읽어 이펙트 전체를 그 색으로 바꿈
//     시너지 없음 = 회색(neutralColor) / 과열 = 주홍 / 균열 = 보라.  과열 · 균열 스킬로 때리면 시너지와 상관없이 그 스킬 색
//   바꾸는 방법: 원래 색의 '밝기'(가장 큰 채널 값)는 그대로 두고 '색상'만 바꿈 — HDR 밝기 · 투명도 · 사라지는 타이밍은 원본 그대로
//     · 재질: 색 속성을 그 렌더러에만 넘김(MaterialPropertyBlock) — 재질 파일은 안 건드림. 애니메이션이 색을 움직여도 매 프레임 다시 맞춤
//     · 파티클: 시작색 · 수명에 따른 색   · 스프라이트: 색
//   [2026-12-03] 스프라이트의 재질 색도 바꿈 (sword_hit 의 '9-Sliced' 는 애니메이션이 재질 _tint 를 움직이는 스프라이트 — 처음에 빠뜨려서 색이 안 바뀌던 원인)
//   왜곡(Distort) 재질은 색이 아니라 굴절 세기라서 건드리지 않음
//   relaySpawner: 이 프리팹이 RandomSpawner 로 진짜 이펙트를 한 박자 뒤에 만드는 '스포너'일 때 연결 — 맞은 순간의 색을 기억해 뒀다가 만들어지는 이펙트에 넘겨 줌
public class HitFxTint : MonoBehaviour
{
    [Tooltip("스포너 프리팹일 때만: 같은 오브젝트의 RandomSpawner. 맞은 순간의 색을 여기서 만드는 이펙트에 넘겨 줌")]
    public RandomSpawner relaySpawner;
    [Tooltip("시너지가 없을 때의 색 (회색)")]
    public Color neutralColor = new Color(0.82f, 0.84f, 0.9f, 1f);
    [Tooltip("재질 색의 밝기 배율 (1 = 원본 밝기 그대로). HDR 인텐시티로 치면 -1 = 0.5, -1.5 = 0.354, -2 = 0.25")]
    public float intensity = 1f;
    public bool tintMaterials = true;
    public bool tintParticles = true;
    public bool tintSprites = true;

    static bool hasInherited; static AttackFxTheme inherited;   // 스포너가 넘겨 주는 색

    struct Slot { public Renderer r; public int id; public Vector4 baseValue; public Vector4 echo; public bool set; }
    readonly List<Slot> slots = new List<Slot>();
    MaterialPropertyBlock block;
    AttackFxTheme theme;
    Vector3 ratioLinear, ratioGamma;

    void Awake()
    {
        theme = hasInherited ? inherited : CombatEvents.HitFxTheme;
        if (relaySpawner != null) { relaySpawner.playOnStart = false; return; }   // 스포너는 색만 기억 (Start 에서 넘김)
        Color c = ThemeColor(theme);
        ratioLinear = Normalize(c.linear);
        ratioGamma = Normalize(c);
        block = new MaterialPropertyBlock();
        if (tintParticles) TintParticles();
        if (tintSprites) foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true)) sr.color = Recolor(sr.color, ratioGamma);
        if (tintMaterials) { Collect(); Apply(); }
    }

    void Start()
    {
        if (relaySpawner == null) return;
        hasInherited = true; inherited = theme;
        try { relaySpawner.Play(); }           // 첫 이펙트가 이 안에서 바로 만들어짐 → 그 이펙트의 HitFxTint 가 위 색을 읽음
        finally { hasInherited = false; }
    }

    void LateUpdate()
    {
        if (slots.Count > 0) Apply();
    }

    Color ThemeColor(AttackFxTheme t)
    {
        if (t == AttackFxTheme.Overheat) return AugmentFx.KwColor(AugmentKeyword.Overheat);
        if (t == AttackFxTheme.Fracture) return AugmentFx.KwColor(AugmentKeyword.Fracture);
        return neutralColor;
    }

    static Vector3 Normalize(Color c)
    {
        float mx = Mathf.Max(0.0001f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
        return new Vector3(c.r / mx, c.g / mx, c.b / mx);
    }

    // 밝기(가장 큰 채널)는 그대로, 색상만 ratio 로
    Color Recolor(Color src, Vector3 ratio)
    {
        float i = Mathf.Max(src.r, Mathf.Max(src.g, src.b));   // [2026-12-03] 밝기 배율(intensity)은 재질 색에만 — 입자 색에도 곱하면 두 번 어두워짐
        return new Color(ratio.x * i, ratio.y * i, ratio.z * i, src.a);
    }

    static bool IsDistort(Material m) => m == null || m.shader == null || m.shader.name.IndexOf("distort", System.StringComparison.OrdinalIgnoreCase) >= 0 || m.name.IndexOf("distort", System.StringComparison.OrdinalIgnoreCase) >= 0;

    // ── 재질 ──
    void Collect()
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var seen = new HashSet<int>();
            foreach (var m in r.sharedMaterials)
            {
                if (IsDistort(m)) continue;
                Shader sh = m.shader;
                int n = sh.GetPropertyCount();
                for (int k = 0; k < n; k++)
                {
                    var type = sh.GetPropertyType(k);
                    string name = sh.GetPropertyName(k);
                    bool isColor = type == ShaderPropertyType.Color;
                    // 셰이더 그래프에서 색을 Vector 로 만든 경우(_tint 등)도 이름으로 잡음
                    bool isColorVector = type == ShaderPropertyType.Vector && name.IndexOf("tint", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isColor && !isColorVector) continue;
                    if (name == "_RendererColor" || name == "_Flip") continue;   // [2026-12-03] 스프라이트가 스스로 쓰는 값 — 건드리지 않음
                    int id = sh.GetPropertyNameId(k);
                    if (!seen.Add(id)) continue;
                    Vector4 v;
                    if (isColor)
                    {
                        Color col = m.GetColor(id);
                        bool hdr = (sh.GetPropertyFlags(k) & ShaderPropertyFlags.HDR) != 0;
                        if (!hdr) col = col.linear;   // 셰이더가 실제로 받는 값으로
                        v = new Vector4(col.r, col.g, col.b, col.a);
                    }
                    else v = m.GetVector(id);
                    slots.Add(new Slot { r = r, id = id, baseValue = v });
                }
            }
        }
    }

    void Apply()
    {
        for (int k = 0; k < slots.Count; k++)
        {
            Slot s = slots[k];
            if (s.r == null) continue;
            s.r.GetPropertyBlock(block);
            Vector4 src = s.baseValue;
            if (block.HasProperty(s.id))
            {
                Vector4 cur = block.GetVector(s.id);
                if (s.set && (cur - s.echo).sqrMagnitude < 1e-10f) continue;   // 내가 넣은 값 그대로 = 다시 할 필요 없음
                src = cur;                                                      // 애니메이션이 새 값을 넣음 → 그 밝기로 다시 맞춤
            }
            float i = Mathf.Max(src.x, Mathf.Max(src.y, src.z)) * intensity;
            block.SetVector(s.id, new Vector4(ratioLinear.x * i, ratioLinear.y * i, ratioLinear.z * i, src.w));
            s.r.SetPropertyBlock(block);
            s.r.GetPropertyBlock(block);
            s.echo = block.GetVector(s.id); s.set = true;
            slots[k] = s;
        }
    }

    // ── 파티클 ──
    void TintParticles()
    {
        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr != null && IsDistort(pr.sharedMaterial)) continue;
            var main = ps.main;
            main.startColor = Re(main.startColor);
            var col = ps.colorOverLifetime;
            if (col.enabled) col.color = Re(col.color);
        }
    }

    ParticleSystem.MinMaxGradient Re(ParticleSystem.MinMaxGradient g)
    {
        switch (g.mode)
        {
            case ParticleSystemGradientMode.Color: return new ParticleSystem.MinMaxGradient(Recolor(g.color, ratioGamma));
            case ParticleSystemGradientMode.TwoColors: return new ParticleSystem.MinMaxGradient(Recolor(g.colorMin, ratioGamma), Recolor(g.colorMax, ratioGamma));
            case ParticleSystemGradientMode.Gradient: return new ParticleSystem.MinMaxGradient(Re(g.gradient));
            case ParticleSystemGradientMode.TwoGradients: return new ParticleSystem.MinMaxGradient(Re(g.gradientMin), Re(g.gradientMax));
            default:
                var r = new ParticleSystem.MinMaxGradient(Re(g.gradient));
                r.mode = g.mode;
                return r;
        }
    }

    Gradient Re(Gradient src)
    {
        if (src == null) return src;
        var keys = src.colorKeys;
        for (int k = 0; k < keys.Length; k++) keys[k].color = Recolor(keys[k].color, ratioGamma);
        var g = new Gradient { mode = src.mode };
        g.SetKeys(keys, src.alphaKeys);
        return g;
    }
}
