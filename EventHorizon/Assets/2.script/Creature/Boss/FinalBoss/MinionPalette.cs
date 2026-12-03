using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [2026-12-01 신규 · 같은 날 수정] 최종 보스가 소환한 하수인(궁수 · 검사)의 홀로그램 색을 바꾼다.
/// 원본 중간 보스는 홀로그램 재질(M_Hologram_*)을 쓰고 있다. 하수인은 그 홀로그램 효과를 그대로 두고 색만
/// 기본색 = 금색, 글리치(뒤 색 번짐) = 채도 낮은 밝은 청록, 투명도 60% 인 하수인용 재질(M_HologramMinion_*)로 바꿔 끼운다.
///  - 스프라이트 · 메시 렌더러: 재질이 '원래 재질'이면 '하수인용'으로 교체
///  - 스파인(SpineMaterialOverride): 바꿔 끼울 재질 목록의 대상을 하수인용으로 고친 뒤 껐다 켜서 다시 등록
/// 원본 중간 보스 프리팹은 진짜 중간 보스 방에서도 쓰므로 그대로 두고, 소환할 때 FinalBossController 가 이 컴포넌트를 붙인다.
/// 하수인이 쏘는 화살 · 검기 같은 이펙트는 따로 생기는 오브젝트라 바뀌지 않는다.
/// </summary>
public class MinionPalette : MonoBehaviour
{
    [System.Serializable]
    public struct Swap
    {
        public Material from;
        public Material to;
    }

    readonly Dictionary<Material, Material> map = new Dictionary<Material, Material>();

    public void Init(Swap[] swaps)
    {
        map.Clear();
        if (swaps != null)
            foreach (var s in swaps)
                if (s.from != null && s.to != null) map[s.from] = s.to;
        if (map.Count == 0) return;

        // 스프라이트 · 메시 렌더러
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && map.TryGetValue(mats[i], out var to)) { mats[i] = to; changed = true; }
            if (changed) r.sharedMaterials = mats;
        }

        // 스파인: SpineMaterialOverride 의 '대신 쓸 재질'을 하수인용으로 바꾸고 다시 등록
        foreach (var o in GetComponentsInChildren<SpineMaterialOverride>(true))
        {
            if (o.pairs == null) continue;
            bool changed = false;
            for (int i = 0; i < o.pairs.Length; i++)
                if (o.pairs[i].replacement != null && map.TryGetValue(o.pairs[i].replacement, out var to))
                {
                    o.pairs[i].replacement = to;
                    changed = true;
                }
            if (changed && o.enabled) { o.enabled = false; o.enabled = true; }   // OnDisable 로 예전 등록을 지우고 OnEnable 로 새로 등록
        }
    }
}
