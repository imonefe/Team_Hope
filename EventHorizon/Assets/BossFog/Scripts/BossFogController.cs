using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EventHorizon.FX
{
    /// <summary>
    /// 보스방 안개 + 기둥 연기 + 그림자 정리.
    /// - 안개/연기는 Unlit 투명 쿼드로, 라이트/포스트프로세싱/기존 머티리얼을 변경하지 않습니다.
    /// - 쿼드는 저장되지 않는 임시 오브젝트(DontSave)라 프리팹 구조를 오염시키지 않습니다.
    /// - 그림자 정리 대상은 이름으로 매번 자동으로 찾기 때문에 프리팹을 다시 저장해도 풀리지 않습니다.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("EventHorizon/FX/Boss Fog Controller")]
    public class BossFogController : MonoBehaviour
    {
        public enum Preset { Subtle, Grand, Dense, Smoke, LowSmoke }
        public enum Placement { BehindTargets, InFrontOfTargets }

        [Serializable]
        public class SmokeSettings
        {
            public bool enabled = true;
            [Tooltip("이 이름의 오브젝트 앞에 연기를 깔아요 (같은 루트 아래에서 찾음)")]
            public string[] targetNames = { "Cylinder083 (1)", "Cylinder084 (1)" };
            public Vector2 sizeMultiplier = new Vector2(1.5f, 1.0f);
            public Vector3 offset = Vector3.zero;
            [Tooltip("기둥 가장 앞면에서 카메라 쪽으로 얼마나 띄울지")]
            public float frontDistance = 1.5f;
            public float layerSpacing = 0.4f;
            [Range(1, 3)] public int layerCount = 2;
            public Color color = new Color(0.9f, 0.78f, 0.62f, 1f);
            public Color deepColor = new Color(0.34f, 0.28f, 0.22f, 1f);
            [Range(0f, 1.5f)] public float intensity = 0.3f;
            [Range(0.2f, 12f)] public float noiseScale = 4f;
            [Range(0.2f, 4f)] public float contrast = 1.8f;
            [Tooltip("y가 음수면 위로 피어오름")]
            public Vector2 flowSpeed = new Vector2(0.006f, -0.03f);
            [Range(0.01f, 0.5f)] public float edgeSoftness = 0.4f;
            [Range(-1f, 1f)] public float bottomDensity = 0.15f;
            [Range(0f, 1f)] public float layerFalloff = 0.7f;
        }

        [Serializable]
        public class BlurSettings
        {
            [Tooltip("황금링 뒤 원경을 흐리게 (URP 피사계 심도, 밝기/색은 그대로)")]
            public bool enabled = true;
            [Tooltip("이 월드 Z보다 뒤부터 흐려지기 시작 (황금링 Z≈40, 기둥 Z≈45)")]
            public float startZ = 50f;
            [Tooltip("이 월드 Z부터 최대로 흐림 (책장·배경벽 Z≈60~90)")]
            public float fullZ = 72f;
            [Tooltip("흐림 세기")]
            [Range(0.5f, 1.5f)] public float strength = 1.0f;
            public bool highQuality = true;
            [Tooltip("다른 볼륨보다 우선할 순위")]
            public float priority = 50f;
        }

        [Serializable]
        public class BgBlurSettings
        {
            [Tooltip("이 Z보다 뒤에 있는 책장·돌다리·벽만 흐리게 (황금링 Z≈40, 기둥 Z≈45)")]
            public bool enabled = true;
            [Tooltip("흐림 판 위치 (월드 Z). 이보다 뒤에 있는 불투명 오브젝트가 흐려짐")]
            public float planeZ = 57f;
            [Tooltip("흐림 반경")]
            [Range(0f, 12f)] public float radius = 3f;
            [Tooltip("흐림 섞는 정도 (1 = 완전히 흐린 화면)")]
            [Range(0f, 1f)] public float strength = 1f;
        }

        [Serializable]
        public class ForegroundSettings
        {
            [Tooltip("화면 좌우 근경 그림 (Resources/BossFG_Left, BossFG_Right)")]
            public bool enabled = true;
            public bool showLeft = true, showRight = true;
            [Tooltip("카메라에서 근경까지 거리 (월드). 작을수록 카메라 가까이")]
            public float distance = 12f;
            [Tooltip("화면 높이 대비 크기")]
            [Range(0.3f, 2.5f)] public float heightScale = 1.05f;
            [Tooltip("위아래 위치 (화면 높이 비율, +면 위로)")]
            [Range(-1f, 1f)] public float offsetY = -0.02f;
            [Tooltip("왼쪽 그림 좌우 위치 (화면 폭 비율, -면 화면 밖으로)")]
            [Range(-0.5f, 0.5f)] public float leftOffsetX = -0.02f;
            [Tooltip("오른쪽 그림 좌우 위치 (화면 폭 비율, +면 화면 밖으로)")]
            [Range(-0.5f, 0.5f)] public float rightOffsetX = 0.02f;
            [Tooltip("카메라가 움직일 때 근경이 반대로 살짝 밀리는 정도 (입체감)")]
            [Range(0f, 0.5f)] public float parallax = 0.08f;
            [Tooltip("시차로 밀리는 최대 거리 (화면 폭 비율)")]
            [Range(0f, 0.3f)] public float parallaxLimit = 0.06f;
            [Range(0f, 2f)] public float brightness = 0.6f;
            [Range(0f, 1.5f)] public float saturation = 0.8f;
            public Color tint = new Color(1f, 0.95f, 0.88f, 1f);
            public Color fogColor = new Color(0.18f, 0.15f, 0.12f, 1f);
            [Range(0f, 1f)] public float fogAmount = 0.1f;
            [Tooltip("근경 흐림 (카메라 가까이 있는 느낌)")]
            [Range(0f, 5f)] public float blur = 1.2f;
            [Range(0f, 1f)] public float edgeDarken = 0.35f;
            [Range(0f, 1f)] public float alpha = 1f;
        }

        [Serializable]
        public class Snapshot
        {
            public bool fogEnabled, lowBand;
            public float bandCenterY, bandHeight;
            public int layerCount;
            public Color fogColor, deepColor;
            public float intensity, noiseScale, contrast, edgeSoftness, bottomDensity, centerBoost, layerFalloff, depthBehind;
            public Vector2 flowSpeed, sizeMultiplier;
            public SmokeSettings smoke;
            public BlurSettings blur;
            public BgBlurSettings bgBlur;
            public ForegroundSettings foreground;
        }

        const string LayerPrefix = "__BossFog_Layer_";

        [Header("안개 켜기")]
        public bool fogEnabled = true;

        [Header("안개 위치 기준 (이 오브젝트들 뒤에 깔림)")]
        public List<Transform> fogTargets = new List<Transform>();
        [Tooltip("fogTargets가 비어 있으면 같은 루트 아래에서 이 이름으로 자동으로 찾습니다.")]
        public string[] autoFindNames = { "Cylinder084 (1)", "Cylinder083 (1)" };

        [Header("낮게 깔리는 띠 (켜면 높이를 월드 Y로 직접 지정)")]
        [Tooltip("켜면 안개를 바닥 근처 낮은 띠로 깔아요")]
        public bool lowBand = true;
        [Tooltip("띠 중심 높이 (월드 Y). 바닥이 대략 -6")]
        public float bandCenterY = -8f;
        [Tooltip("띠 두께 (월드)")]
        public float bandHeight = 18f;
        [HideInInspector] public int lookVersion = 0;

        [Header("배치")]
        public bool autoFit = true;
        public Vector2 sizeMultiplier = new Vector2(1.6f, 1.5f);
        public Vector2 manualSize = new Vector2(30f, 18f);
        public Vector3 positionOffset = Vector3.zero;
        public Placement placement = Placement.BehindTargets;
        [Tooltip("대상의 가장 뒤쪽(Z)에서 얼마나 더 뒤에 둘지. 배경보다 앞이어야 보입니다.")]
        public float depthBehind = 0.5f;
        public float frontDistance = 1f;
        public float layerSpacing = 0.3f;

        [Header("정렬 (2D Sorting)")]
        public bool matchTargetSorting = true;
        public int sortingOrderOffset = -1;
        public string sortingLayerName = "Default";
        public int sortingOrder = 0;

        [Header("안개 모양")]
        [Range(1, 3)] public int layerCount = 2;
        public Color fogColor = new Color(1f, 0.86f, 0.6f, 1f);
        public Color deepColor = new Color(0.45f, 0.38f, 0.28f, 1f);
        [Range(0f, 1.5f)] public float intensity = 0.35f;
        [Range(0.2f, 12f)] public float noiseScale = 3f;
        [Range(0.2f, 4f)] public float contrast = 1.5f;
        public Vector2 flowSpeed = new Vector2(0.02f, 0.006f);
        [Range(0.01f, 0.5f)] public float edgeSoftness = 0.3f;
        [Range(-1f, 1f)] public float bottomDensity = 0.35f;
        [Range(0f, 2f)] public float centerBoost = 0.5f;
        public Vector2 centerUV = new Vector2(0.5f, 0.55f);
        [Range(0.05f, 1f)] public float centerRadius = 0.45f;
        [Range(0f, 1f)] public float layerFalloff = 0.6f;

        [Header("기둥 연기")]
        public SmokeSettings smoke = new SmokeSettings();

        [Header("근경 좌우 그림")]
        public ForegroundSettings foreground = new ForegroundSettings();

        [Header("원경 흐림 (책장·돌다리)")]
        public BgBlurSettings bgBlur = new BgBlurSettings();
        [Tooltip("(구버전) 카메라 후처리 피사계 심도 방식. 보통 꺼 두세요.")]
        public BlurSettings blur = new BlurSettings();

        [Header("재질 (BossFog 셰이더)")]
        public Material fogMaterial;

        [Header("그림자 드리우기 끄기")]
        public List<Transform> noShadowTargets = new List<Transform>();
        public string[] shadowAutoFindNames = { "Cylinder084 (1)", "Cylinder083 (1)" };
        [Tooltip("항상 추가로 그림자를 끌 오브젝트 이름 (황금링)")]
        public string[] extraNoShadowNames = { "GoldRing" };
        [Tooltip("켜져 있으면 켜질 때마다(에디터/플레이) 그림자 정리를 자동 적용")]
        public bool removeShadows = true;

        [Header("그림자 받기 끄기 (이 오브젝트 위에 그림자가 안 생김)")]
        public List<Transform> noReceiveTargets = new List<Transform>();
        public string[] noReceiveNames = { "Cylinder084 (1)", "Cylinder083 (1)" };

        readonly List<MeshRenderer> layers = new List<MeshRenderer>();
        readonly List<Transform> smokeTargets = new List<Transform>();
        readonly List<List<MeshRenderer>> smokeLayers = new List<List<MeshRenderer>>();
        MaterialPropertyBlock mpb;
        Material runtimeMat;
        bool dirty = true;

        GameObject blurGO;
        Volume blurVolume;
        VolumeProfile blurProfile;
        DepthOfField dof;
        public float LastCameraZ { get; private set; } = float.NaN;

        MeshRenderer bgBlurQuad;
        Material bgBlurMat;
        Camera bgBlurCam;
        UniversalAdditionalCameraData bgBlurCamData;
        CameraOverrideOption bgBlurCamOrig;
        bool bgBlurCamChanged;

        MeshRenderer fgLeft, fgRight;
        Material fgMat;
        Texture2D fgTexL, fgTexR;
        Vector3 fgRefCam;
        bool fgHasRef;

        public static readonly List<BossFogController> Active = new List<BossFogController>();
        /// <summary>플레이 중 켜질 때 (에디터 저장 도우미가 시작 값을 기억하는 용도)</summary>
        public static event Action<BossFogController> PlayEnabled;
        public IReadOnlyList<Transform> SmokeTargets => smokeTargets;

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            if (Application.isPlaying) PlayEnabled?.Invoke(this);
            if (lookVersion < 2)
            {
                // [2026-12-03] 뒤 안개를 낮게 깔린 연기 느낌 + 낮은 채도/밝기로 1회 전환
                ApplyPreset(Preset.LowSmoke);
                lookVersion = 2;
#if UNITY_EDITOR
                if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(this);
#endif
            }
            ResolveTargets();
            Rebuild();
            if (removeShadows) ApplyShadowSettings(false);
        }

        void OnDisable()
        {
            Active.Remove(this);
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            ClearLayers();
            ClearBlur();
            ClearBgBlur();
            ClearForeground();
        }

        void OnDestroy()
        {
            ClearLayers();
            ClearBlur();
            ClearBgBlur();
            ClearForeground();
            if (runtimeMat != null) SafeDestroy(runtimeMat);
        }

        void OnValidate()
        {
            dirty = true;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
        }

        public void MarkDirty() => dirty = true;

        /// <summary>
        /// 프리팹을 코드로 불러오는 임시 장면(LoadPrefabContents)에서는 아무것도 만들지 않음.
        /// (만들면 '루트 오브젝트가 여러 개'라며 유니티가 프리팹 열기/저장을 거부함)
        /// </summary>
        bool CanBuild()
        {
            if (!gameObject.scene.IsValid()) return false;
#if UNITY_EDITOR
            if (!Application.isPlaying
                && UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene)
                && UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) == null)
                return false;
#endif
            return true;
        }

        void LateUpdate()
        {
            if (!CanBuild()) { ClearLayers(); ClearBgBlur(); ClearBlur(); return; }
            if (dirty || NeedsRebuild()) Rebuild();
            else UpdateAll();
            UpdateBlur();
            UpdateBgBlur();
            // 근경은 이제 프리팹 안의 실제 오브젝트(BossForegroundPiece)로 그림. 예전 카메라 고정 방식은 정리만.
            ClearForeground();
        }

        // ---------------- 근경 좌우 그림 ----------------

        void UpdateForeground()
        {
            var f = foreground;
            if (f == null || !f.enabled) { ClearForeground(); return; }
            var cam = FindGameCamera();
            if (cam == null) return;

            if (fgMat == null)
            {
                var sh = Shader.Find("EventHorizon/BossForeground");
                if (sh == null) return;
                fgMat = new Material(sh) { hideFlags = HideFlags.DontSave };
                fgTexL = Resources.Load<Texture2D>("BossFG_Left");
                fgTexR = Resources.Load<Texture2D>("BossFG_Right");
                if (fgTexL != null) fgTexL.wrapMode = TextureWrapMode.Clamp;
                if (fgTexR != null) fgTexR.wrapMode = TextureWrapMode.Clamp;
            }
            if (fgLeft == null && fgTexL != null) fgLeft = CreateForegroundQuad("ForegroundLeft");
            if (fgRight == null && fgTexR != null) fgRight = CreateForegroundQuad("ForegroundRight");

            var ct = cam.transform;
            float d = Mathf.Max(cam.nearClipPlane + 0.05f, f.distance);
            float viewH = cam.orthographic ? cam.orthographicSize * 2f : 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float viewW = viewH * cam.aspect;
            Vector3 center = ct.position + ct.forward * d;

            // 시차: 카메라가 움직인 만큼 반대로 살짝 밀림 (최대치 제한)
            if (!fgHasRef || (ct.position - fgRefCam).sqrMagnitude > 1e6f) { fgRefCam = ct.position; fgHasRef = true; }
            Vector2 delta = (Vector2)(ct.position - fgRefCam) * -f.parallax;
            float lim = f.parallaxLimit * viewW;
            delta.x = Mathf.Clamp(delta.x, -lim, lim);
            delta.y = Mathf.Clamp(delta.y, -lim * 0.5f, lim * 0.5f);

            float qh = viewH * f.heightScale;
            float bottomY = center.y - viewH * 0.5f + f.offsetY * viewH;

            PlaceFg(fgLeft, fgTexL, f.showLeft, 0f, qh, center, viewW, bottomY, delta, true);
            PlaceFg(fgRight, fgTexR, f.showRight, 1f, qh, center, viewW, bottomY, delta, false);
        }

        MeshRenderer CreateForegroundQuad(string name)
        {
            var mr = CreateLayer(fgMat, LayerPrefix + name);
            var all = SortingLayer.layers;
            mr.sortingLayerID = all.Length > 0 ? all[all.Length - 1].id : 0;
            mr.sortingOrder = 32000;
            return mr;
        }

        void PlaceFg(MeshRenderer mr, Texture2D tex, bool show, float side, float qh, Vector3 center, float viewW, float bottomY, Vector2 delta, bool left)
        {
            if (mr == null || tex == null) return;
            mr.gameObject.SetActive(show);
            if (!show) return;
            var f = foreground;
            float qw = qh * tex.width / (float)tex.height;
            float x = left
                ? center.x - viewW * 0.5f + qw * 0.5f + f.leftOffsetX * viewW
                : center.x + viewW * 0.5f - qw * 0.5f + f.rightOffsetX * viewW;
            var t = mr.transform;
            t.SetPositionAndRotation(new Vector3(x + delta.x, bottomY + qh * 0.5f + delta.y, center.z), Quaternion.identity);
            t.localScale = new Vector3(qw, qh, 1f);

            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetTexture("_MainTex", tex);
            mpb.SetColor("_Tint", f.tint);
            mpb.SetFloat("_Brightness", f.brightness);
            mpb.SetFloat("_Saturation", f.saturation);
            mpb.SetColor("_FogColor", f.fogColor);
            mpb.SetFloat("_FogAmount", f.fogAmount);
            mpb.SetFloat("_Blur", f.blur);
            mpb.SetFloat("_EdgeDarken", f.edgeDarken);
            mpb.SetFloat("_EdgeSide", side);
            mpb.SetFloat("_Alpha", f.alpha);
            mr.SetPropertyBlock(mpb);
        }

        void ClearForeground()
        {
            if (fgLeft != null) SafeDestroy(fgLeft.gameObject);
            if (fgRight != null) SafeDestroy(fgRight.gameObject);
            if (fgMat != null) SafeDestroy(fgMat);
            fgLeft = fgRight = null; fgMat = null; fgHasRef = false;
        }

        // ---------------- 원경 흐림 (책장·돌다리) ----------------

        static Camera FindGameCamera()
        {
            var cam = Camera.main;
            if (cam != null) return cam;
            foreach (var c in Camera.allCameras) if (c.cameraType == CameraType.Game) return c;
            return null;
        }

        void UpdateBgBlur()
        {
            if (bgBlur == null || !bgBlur.enabled) { ClearBgBlur(); return; }
            var cam = FindGameCamera();
            if (cam == null) return;

            if (cam != bgBlurCam) { RestoreCamera(); bgBlurCam = cam; }
            if (!bgBlurCamChanged && cam.TryGetComponent(out bgBlurCamData))
            {
                // 흐림용 화면 복사본(Opaque Texture)만 이 카메라에서 켬. 화면 자체는 안 바뀜. 끄면 원래대로 복구.
                bgBlurCamOrig = bgBlurCamData.requiresColorOption;
                bgBlurCamData.requiresColorOption = CameraOverrideOption.On;
                bgBlurCamChanged = true;
            }

            if (bgBlurQuad == null)
            {
                var sh = Shader.Find("EventHorizon/BossBackgroundBlur");
                if (sh == null) return;
                bgBlurMat = new Material(sh) { hideFlags = HideFlags.DontSave };
                bgBlurQuad = CreateLayer(bgBlurMat, LayerPrefix + "BackgroundBlur");
                var layersAll = SortingLayer.layers;
                bgBlurQuad.sortingLayerID = layersAll.Length > 0 ? layersAll[0].id : 0;
                bgBlurQuad.sortingOrder = -32000;
            }
            bgBlurMat.SetFloat("_Radius", bgBlur.radius);
            bgBlurMat.SetFloat("_Strength", bgBlur.strength);

            var ct = cam.transform;
            LastCameraZ = ct.position.z;
            float fz = Mathf.Abs(ct.forward.z) < 0.01f ? 0.01f : ct.forward.z;
            float d = (bgBlur.planeZ - ct.position.z) / fz;
            if (d <= cam.nearClipPlane || d >= cam.farClipPlane) { bgBlurQuad.gameObject.SetActive(false); return; }
            bgBlurQuad.gameObject.SetActive(true);
            float h = cam.orthographic ? cam.orthographicSize * 2f : 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float w = h * cam.aspect;
            var t = bgBlurQuad.transform;
            t.SetPositionAndRotation(ct.position + ct.forward * d, Quaternion.identity);
            t.localScale = new Vector3(w * 1.3f, h * 1.3f, 1f);
        }

        void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (bgBlurQuad == null) return;
            // 게임 카메라에서만 보이게 (씬 뷰 등은 복사본이 없어서 숨김)
            bgBlurQuad.enabled = cam == bgBlurCam;
        }

        void RestoreCamera()
        {
            if (bgBlurCamChanged && bgBlurCamData != null) bgBlurCamData.requiresColorOption = bgBlurCamOrig;
            bgBlurCamChanged = false;
            bgBlurCamData = null;
            bgBlurCam = null;
        }

        void ClearBgBlur()
        {
            RestoreCamera();
            if (bgBlurQuad != null) SafeDestroy(bgBlurQuad.gameObject);
            if (bgBlurMat != null) SafeDestroy(bgBlurMat);
            bgBlurQuad = null; bgBlurMat = null;
        }

        // ---------------- 원경 흐림 ----------------

        void UpdateBlur()
        {
            if (blur == null || !blur.enabled) { ClearBlur(); return; }
            if (blurGO == null)
            {
                blurGO = new GameObject("__BossFog_BackgroundBlur");
                blurGO.hideFlags = HideFlags.DontSave | HideFlags.NotEditable | HideFlags.HideInHierarchy;
                if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(blurGO, gameObject.scene);
                blurVolume = blurGO.AddComponent<Volume>();
                blurVolume.isGlobal = true;
                blurProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                blurProfile.hideFlags = HideFlags.DontSave;
                dof = blurProfile.Add<DepthOfField>(true);
                blurVolume.sharedProfile = blurProfile;
            }
            blurVolume.priority = blur.priority;

            var cam = Camera.main;
            float camZ = cam != null ? cam.transform.position.z : -40f;
            LastCameraZ = camZ;
            float start = Mathf.Max(0f, blur.startZ - camZ);
            float end = Mathf.Max(start + 0.1f, blur.fullZ - camZ);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(start);
            dof.gaussianEnd.Override(end);
            dof.gaussianMaxRadius.Override(Mathf.Clamp(blur.strength, 0.5f, 1.5f));
            dof.highQualitySampling.Override(blur.highQuality);
        }

        void ClearBlur()
        {
            if (blurGO != null) SafeDestroy(blurGO);
            if (blurProfile != null) SafeDestroy(blurProfile);
            blurGO = null; blurVolume = null; blurProfile = null; dof = null;
        }

        bool NeedsRebuild()
        {
            int mainWanted = fogEnabled ? layerCount : 0;
            if (layers.Count != mainWanted || layers.Exists(l => l == null)) return true;
            int smokeWanted = (smoke != null && smoke.enabled) ? smokeTargets.Count : 0;
            if (smokeLayers.Count != smokeWanted) return true;
            foreach (var g in smokeLayers)
                if (g.Count != smoke.layerCount || g.Exists(l => l == null)) return true;
            return false;
        }

        // ---------------- 대상 찾기 ----------------

        public void ResolveTargets()
        {
            if (!HasAny(fogTargets)) AddByNames(autoFindNames, fogTargets);
            if (!HasAny(noShadowTargets)) AddByNames(shadowAutoFindNames, noShadowTargets);
            AddByNames(extraNoShadowNames, noShadowTargets);
            AddByNames(noReceiveNames, noReceiveTargets);
            smokeTargets.Clear();
            if (smoke != null) AddByNames(smoke.targetNames, smokeTargets);
        }

        static bool HasAny(List<Transform> list)
        {
            if (list == null) return false;
            foreach (var t in list) if (t != null) return true;
            return false;
        }

        void AddByNames(string[] names, List<Transform> into)
        {
            if (names == null || names.Length == 0 || into == null) return;
            into.RemoveAll(t => t == null);
            var all = transform.root.GetComponentsInChildren<Transform>(true);
            foreach (var n in names)
            {
                if (string.IsNullOrEmpty(n)) continue;
                foreach (var t in all)
                    if (t.name == n && !into.Contains(t)) { into.Add(t); break; }
            }
        }

        // ---------------- 레이어 생성 ----------------

        public void Rebuild()
        {
            ClearLayers();
            dirty = false;
            if (!CanBuild()) return;
            var mat = GetMaterial();
            if (mat == null) return;

            if (fogEnabled)
                for (int i = 0; i < layerCount; i++) layers.Add(CreateLayer(mat, LayerPrefix + i));

            if (smoke != null && smoke.enabled)
                for (int s = 0; s < smokeTargets.Count; s++)
                {
                    var g = new List<MeshRenderer>();
                    for (int i = 0; i < smoke.layerCount; i++) g.Add(CreateLayer(mat, LayerPrefix + "Smoke_" + s + "_" + i));
                    smokeLayers.Add(g);
                }

            UpdateAll();
        }

        MeshRenderer CreateLayer(Material mat, string name)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable | HideFlags.HideInHierarchy;
            go.layer = gameObject.layer;
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.allowOcclusionWhenDynamic = false;
            return mr;
        }

        void ClearLayers()
        {
            foreach (var l in layers) if (l != null) SafeDestroy(l.gameObject);
            layers.Clear();
            foreach (var g in smokeLayers)
                foreach (var l in g) if (l != null) SafeDestroy(l.gameObject);
            smokeLayers.Clear();
        }

        Material GetMaterial()
        {
            if (fogMaterial != null) return fogMaterial;
            if (runtimeMat == null)
            {
                var sh = Shader.Find("EventHorizon/BossFog");
                if (sh == null) return null;
                runtimeMat = new Material(sh) { hideFlags = HideFlags.DontSave };
            }
            return runtimeMat;
        }

        // ---------------- 위치/값 갱신 ----------------

        static bool TryGetBounds(IEnumerable<Transform> targets, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            if (targets == null) return false;
            foreach (var t in targets)
            {
                if (t == null) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r.name.StartsWith(LayerPrefix)) continue;
                    if (!has) { bounds = r.bounds; has = true; }
                    else bounds.Encapsulate(r.bounds);
                }
            }
            return has;
        }

        public bool TryGetTargetBounds(out Bounds bounds) => TryGetBounds(fogTargets, out bounds);

        void ResolveSorting(IEnumerable<Transform> targets, bool match, int offset, out int layerId, out int order)
        {
            layerId = SortingLayer.NameToID(sortingLayerName);
            order = sortingOrder;
            if (!match || targets == null) return;
            bool found = false;
            foreach (var t in targets)
            {
                if (t == null) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    if (!found) { layerId = r.sortingLayerID; order = r.sortingOrder; found = true; }
                    else if (r.sortingLayerID == layerId && r.sortingOrder < order) order = r.sortingOrder;
                }
            }
            if (found) order += offset;
        }

        void UpdateAll()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            UpdateMain();
            UpdateSmoke();
        }

        void UpdateMain()
        {
            if (layers.Count == 0) return;
            bool has = TryGetTargetBounds(out var b);
            bool front = placement == Placement.InFrontOfTargets;
            Vector3 center = has ? b.center : transform.position;
            if (has) center.z = front ? b.min.z : b.max.z;
            Vector2 size = (autoFit && has) ? new Vector2(b.size.x * sizeMultiplier.x, b.size.y * sizeMultiplier.y) : manualSize;
            if (lowBand) { center.y = bandCenterY; size.y = bandHeight; }
            size = new Vector2(Mathf.Max(0.01f, size.x), Mathf.Max(0.01f, size.y));
            center += positionOffset;
            ResolveSorting(fogTargets, matchTargetSorting, sortingOrderOffset, out int layerId, out int baseOrder);

            for (int i = 0; i < layers.Count; i++)
            {
                var mr = layers[i];
                if (mr == null) { dirty = true; return; }
                float z = front ? (-frontDistance + i * layerSpacing) : (depthBehind + i * layerSpacing);
                Place(mr, center + new Vector3(0, 0, z), size * (1f + i * 0.15f), layerId, baseOrder - i);
                float sp = 1f + i * 0.5f;
                SetProps(mr, fogColor, deepColor, intensity * Mathf.Pow(layerFalloff, i), noiseScale * (1f - i * 0.2f), contrast,
                    new Vector4(flowSpeed.x * sp, flowSpeed.y * sp, -flowSpeed.x * 0.7f * sp, flowSpeed.y * 0.5f * sp),
                    edgeSoftness, bottomDensity, centerBoost, centerUV, centerRadius, size, i * 17.31f);
            }
        }

        void UpdateSmoke()
        {
            if (smoke == null) return;
            for (int s = 0; s < smokeLayers.Count && s < smokeTargets.Count; s++)
            {
                var t = smokeTargets[s];
                if (!TryGetBounds(new[] { t }, out var b)) continue;
                var g = smokeLayers[s];
                Vector2 size = new Vector2(Mathf.Max(0.01f, b.size.x * smoke.sizeMultiplier.x), Mathf.Max(0.01f, b.size.y * smoke.sizeMultiplier.y));
                Vector3 center = b.center; center.z = b.min.z;
                center += smoke.offset;
                ResolveSorting(new[] { t }, true, 1, out int layerId, out int baseOrder);

                for (int i = 0; i < g.Count; i++)
                {
                    var mr = g[i];
                    if (mr == null) { dirty = true; return; }
                    // 0번이 카메라에 가장 가까움, 뒤로 갈수록 기둥 쪽
                    Place(mr, center + new Vector3(0, 0, -smoke.frontDistance + i * smoke.layerSpacing), size * (1f + i * 0.1f), layerId, baseOrder + (g.Count - i));
                    float sp = 1f + i * 0.4f;
                    SetProps(mr, smoke.color, smoke.deepColor, smoke.intensity * Mathf.Pow(smoke.layerFalloff, i), smoke.noiseScale * (1f - i * 0.15f), smoke.contrast,
                        new Vector4(smoke.flowSpeed.x * sp, smoke.flowSpeed.y * sp, -smoke.flowSpeed.x * 0.6f * sp, smoke.flowSpeed.y * 0.7f * sp),
                        smoke.edgeSoftness, smoke.bottomDensity, 0f, new Vector2(0.5f, 0.5f), 0.5f, size, 31.7f + s * 13.1f + i * 7.3f);
                }
            }
        }

        static void Place(MeshRenderer mr, Vector3 pos, Vector2 size, int layerId, int order)
        {
            var tr = mr.transform;
            tr.SetPositionAndRotation(pos, Quaternion.identity);
            tr.localScale = new Vector3(size.x, size.y, 1f);
            mr.sortingLayerID = layerId;
            mr.sortingOrder = order;
        }

        void SetProps(MeshRenderer mr, Color col, Color deep, float inten, float scale, float con, Vector4 flow,
                      float edge, float bottom, float cBoost, Vector2 cUV, float cRadius, Vector2 size, float seed)
        {
            mpb.Clear();
            mpb.SetColor("_Color", col);
            mpb.SetColor("_DeepColor", deep);
            mpb.SetFloat("_Intensity", inten);
            mpb.SetFloat("_NoiseScale", scale);
            mpb.SetFloat("_Contrast", con);
            mpb.SetVector("_Flow", flow);
            mpb.SetFloat("_EdgeSoftness", edge);
            mpb.SetFloat("_BottomDensity", bottom);
            mpb.SetFloat("_CenterBoost", cBoost);
            mpb.SetVector("_CenterUV", new Vector4(cUV.x, cUV.y, 0, 0));
            mpb.SetFloat("_CenterRadius", cRadius);
            mpb.SetFloat("_Aspect", size.x / size.y);
            mpb.SetFloat("_Seed", seed);
            mr.SetPropertyBlock(mpb);
        }

        // ---------------- 그림자 ----------------

        public List<UnityEngine.Object> CollectShadowObjects()
        {
            var list = new List<UnityEngine.Object>();
            foreach (var group in new[] { noShadowTargets, noReceiveTargets })
            {
                if (group == null) continue;
                foreach (var t in group)
                {
                    if (t == null) continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) if (!list.Contains(r)) list.Add(r);
                    foreach (var bh in t.GetComponentsInChildren<Behaviour>(true))
                        if (bh != null && bh.GetType().Name == "ShadowCaster2D" && !list.Contains(bh)) list.Add(bh);
                }
            }
            return list;
        }

        /// <summary>restore=false: 그림자 정리 / restore=true: 원래대로. 라이트 자체는 건드리지 않습니다.</summary>
        public void ApplyShadowSettings(bool restore)
        {
            if (noShadowTargets != null)
                foreach (var t in noShadowTargets)
                {
                    if (t == null) continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                        r.shadowCastingMode = restore ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    foreach (var bh in t.GetComponentsInChildren<Behaviour>(true))
                        if (bh != null && bh.GetType().Name == "ShadowCaster2D") bh.enabled = restore;
                }
            if (noReceiveTargets != null)
                foreach (var t in noReceiveTargets)
                {
                    if (t == null) continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.receiveShadows = restore;
                }
        }

        // ---------------- 프리셋 / 스냅샷 ----------------

        public void ApplyPreset(Preset p)
        {
            switch (p)
            {
                case Preset.Subtle:
                    layerCount = 2; intensity = 0.25f; contrast = 1.8f; noiseScale = 3f;
                    bottomDensity = 0.3f; centerBoost = 0.3f; edgeSoftness = 0.35f; layerFalloff = 0.6f;
                    flowSpeed = new Vector2(0.015f, 0.004f);
                    break;
                case Preset.Grand:
                    layerCount = 3; intensity = 0.32f; contrast = 1.4f; noiseScale = 2.5f;
                    bottomDensity = 0.45f; centerBoost = 0.7f; edgeSoftness = 0.3f; layerFalloff = 0.65f;
                    flowSpeed = new Vector2(0.02f, 0.006f);
                    break;
                case Preset.Dense:
                    layerCount = 3; intensity = 0.65f; contrast = 1.1f; noiseScale = 2.2f;
                    bottomDensity = 0.55f; centerBoost = 0.5f; edgeSoftness = 0.25f; layerFalloff = 0.75f;
                    flowSpeed = new Vector2(0.025f, 0.008f);
                    break;
                case Preset.LowSmoke:
                    lowBand = true; bandCenterY = -8f; bandHeight = 18f;
                    layerCount = 2; intensity = 0.22f; contrast = 2.0f; noiseScale = 4f;
                    bottomDensity = 0.5f; centerBoost = 0.2f; edgeSoftness = 0.35f; layerFalloff = 0.7f;
                    flowSpeed = new Vector2(0.012f, -0.01f);
                    fogColor = new Color(0.62f, 0.57f, 0.5f, 1f);
                    deepColor = new Color(0.25f, 0.23f, 0.21f, 1f);
                    break;
                case Preset.Smoke:
                    if (smoke == null) smoke = new SmokeSettings();
                    smoke.enabled = true; smoke.layerCount = 2; smoke.intensity = 0.3f; smoke.contrast = 1.8f;
                    smoke.noiseScale = 4f; smoke.bottomDensity = 0.15f; smoke.edgeSoftness = 0.4f; smoke.layerFalloff = 0.7f;
                    smoke.flowSpeed = new Vector2(0.006f, -0.03f);
                    break;
            }
            dirty = true;
        }

        public Snapshot TakeSnapshot()
        {
            return new Snapshot
            {
                fogEnabled = fogEnabled, lowBand = lowBand, bandCenterY = bandCenterY, bandHeight = bandHeight, layerCount = layerCount, fogColor = fogColor, deepColor = deepColor,
                intensity = intensity, noiseScale = noiseScale, contrast = contrast, edgeSoftness = edgeSoftness,
                bottomDensity = bottomDensity, centerBoost = centerBoost, layerFalloff = layerFalloff, depthBehind = depthBehind,
                flowSpeed = flowSpeed, sizeMultiplier = sizeMultiplier,
                smoke = JsonUtility.FromJson<SmokeSettings>(JsonUtility.ToJson(smoke ?? new SmokeSettings())),
                blur = JsonUtility.FromJson<BlurSettings>(JsonUtility.ToJson(blur ?? new BlurSettings())),
                bgBlur = JsonUtility.FromJson<BgBlurSettings>(JsonUtility.ToJson(bgBlur ?? new BgBlurSettings())),
                foreground = JsonUtility.FromJson<ForegroundSettings>(JsonUtility.ToJson(foreground ?? new ForegroundSettings())),
            };
        }

        public void ApplySnapshot(Snapshot s)
        {
            if (s == null) return;
            fogEnabled = s.fogEnabled; lowBand = s.lowBand; bandCenterY = s.bandCenterY; bandHeight = s.bandHeight; layerCount = Mathf.Clamp(s.layerCount, 1, 3); fogColor = s.fogColor; deepColor = s.deepColor;
            intensity = s.intensity; noiseScale = s.noiseScale; contrast = s.contrast; edgeSoftness = s.edgeSoftness;
            bottomDensity = s.bottomDensity; centerBoost = s.centerBoost; layerFalloff = s.layerFalloff; depthBehind = s.depthBehind;
            flowSpeed = s.flowSpeed; sizeMultiplier = s.sizeMultiplier;
            if (s.smoke != null) smoke = JsonUtility.FromJson<SmokeSettings>(JsonUtility.ToJson(s.smoke));
            if (s.blur != null) blur = JsonUtility.FromJson<BlurSettings>(JsonUtility.ToJson(s.blur));
            if (s.bgBlur != null) bgBlur = JsonUtility.FromJson<BgBlurSettings>(JsonUtility.ToJson(s.bgBlur));
            if (s.foreground != null) foreground = JsonUtility.FromJson<ForegroundSettings>(JsonUtility.ToJson(s.foreground));
            ResolveTargets();
            dirty = true;
        }

        static void SafeDestroy(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
