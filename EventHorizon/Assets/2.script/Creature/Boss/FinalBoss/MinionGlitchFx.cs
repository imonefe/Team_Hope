using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-12-02 신규] 최종 보스 하수인(홀로그램 궁수 · 검사)이 글리치로 나타나고 사라지는 연출.
/// FinalBossController 가 소환할 때 붙이고(PlayIn), 죽을 때 PlayOut 뒤에 제거한다. 원본 중간 보스 프리팹은 그대로.
///  - 대상: 홀로그램 재질(_GlitchStrength · _Opacity 가 있는 재질)을 쓰는 렌더러 (스파인 · 스프라이트)
///  - 재질 값은 건드리지 않고 MaterialPropertyBlock 으로 잠깐 덮어씀 → 끝나면 지움
///  - 나타남: 짧은 간격으로 깜빡이며(켜질 확률이 점점 올라감) 글리치 세기 · 색 번짐이 크게 → 원래 값으로, 투명도 0 → 원래
///  - 사라짐: 그 반대, 끝나면 완전히 투명 → 콜백(제거)
/// 퍼즈 중엔 멈춤 (FinalBossController.Dt)
/// </summary>
public class MinionGlitchFx : MonoBehaviour
{
    [Tooltip("나타나는 시간 (초)")] public float inTime = 0.6f;
    [Tooltip("사라지는 시간 (초)")] public float outTime = 0.55f;
    [Tooltip("가장 심할 때 글리치 세기 (_GlitchStrength.x, 원래 0.06 정도)")] public float glitchPeak = 0.7f;
    [Tooltip("가장 심할 때 색 번짐 (_FringeOffset.x, 원래 0.01 정도)")] public float fringePeak = 0.12f;
    [Tooltip("깜빡임 한 칸 길이 (초, 최소 · 최대)")] public Vector2 flickerStep = new Vector2(0.03f, 0.07f);

    static readonly int GlitchId = Shader.PropertyToID("_GlitchStrength");
    static readonly int FringeId = Shader.PropertyToID("_FringeOffset");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    readonly List<Renderer> targets = new List<Renderer>();
    MaterialPropertyBlock mpb;

    public void PlayIn()
    {
        StopAllCoroutines();
        Collect();
        Apply(0f, false);   // 첫 프레임부터 안 보이게
        StartCoroutine(Run(true, null));
    }

    public void PlayOut(Action done)
    {
        StopAllCoroutines();
        Collect();
        StartCoroutine(Run(false, done));
    }

    void Collect()
    {
        targets.Clear();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m != null && m.HasProperty(GlitchId) && m.HasProperty(OpacityId)) targets.Add(r);
        }
    }

    IEnumerator Run(bool appear, Action done)
    {
        float dur = Mathf.Max(0.05f, appear ? inTime : outTime);
        float t = 0f, step = 0f;
        bool on = true;
        while (t < dur)
        {
            float dt = FinalBossController.Dt;
            t += dt;
            step -= dt;
            float p = Mathf.Clamp01(t / dur);
            float vis = appear ? p : 1f - p;   // 1 = 완전히 보임
            if (step <= 0f)
            {
                step = UnityEngine.Random.Range(flickerStep.x, flickerStep.y);
                on = UnityEngine.Random.value < Mathf.Lerp(0.2f, 1f, vis);   // 보일수록 켜져 있는 칸이 많음
            }
            Apply(vis, on);
            yield return null;
        }
        if (appear) ClearBlocks();
        else
        {
            Apply(0f, false);
            done?.Invoke();
        }
    }

    void Apply(float vis, bool on)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        float g = 1f - vis;   // 글리치 정도
        foreach (var r in targets)
        {
            if (r == null) continue;
            var m = r.sharedMaterial;
            if (m == null) continue;
            Vector4 gs = m.GetVector(GlitchId);
            Vector4 fo = m.HasProperty(FringeId) ? m.GetVector(FringeId) : Vector4.zero;
            float op = m.GetFloat(OpacityId);
            r.GetPropertyBlock(mpb);
            mpb.SetVector(GlitchId, new Vector4(Mathf.Lerp(gs.x, glitchPeak, g), gs.y, gs.z, gs.w));
            if (m.HasProperty(FringeId)) mpb.SetVector(FringeId, new Vector4(Mathf.Lerp(fo.x, fringePeak, g), fo.y, fo.z, fo.w));
            mpb.SetFloat(OpacityId, on ? op * Mathf.Lerp(0.35f, 1f, vis) * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, vis * 4f)) : 0f);
            r.SetPropertyBlock(mpb);
        }
    }

    void ClearBlocks()
    {
        foreach (var r in targets) if (r != null) r.SetPropertyBlock(null);
    }
}
