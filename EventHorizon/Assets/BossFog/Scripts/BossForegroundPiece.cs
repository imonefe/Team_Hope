using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EventHorizon.FX
{
    /// <summary>
    /// 근경 그림 한 장 (프리팹 안에 실제로 배치되는 오브젝트).
    /// - 씬 뷰에서 마우스로 옮기기/키우기 가능. 세로 크기(Scale Y)만 바꾸면 가로는 그림 비율대로 자동.
    /// - 인스펙터/F7 패널 값이 에디터와 플레이 화면에 바로 반영됨.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("EventHorizon/FX/Boss Foreground Piece")]
    public class BossForegroundPiece : MonoBehaviour
    {
        public enum Side { Left, Right }

        [Serializable]
        public class Look
        {
            [Range(0f, 2f)] public float brightness = 0.62f;
            [Range(0f, 1.5f)] public float saturation = 0.75f;
            public Color tint = new Color(1f, 0.93f, 0.82f, 1f);
            public Color fogColor = new Color(0.36f, 0.29f, 0.2f, 1f);
            [Range(0f, 1f)] public float fogAmount = 0.18f;
            [Tooltip("근경 흐림 (카메라 가까이 있는 느낌)")]
            [Range(0f, 5f)] public float blur = 0.6f;
            [Tooltip("화면 바깥쪽으로 어둡게")]
            [Range(0f, 1f)] public float edgeDarken = 0.4f;
            [Range(0f, 1f)] public float alpha = 1f;
        }

        [Serializable]
        public class State
        {
            public string name;
            public bool active;
            public Vector3 localPosition, localScale;
            public Look look;
            public bool fitToScreenOnPlay;
            public float fitDistance, fitHeight, fitOffsetX, fitOffsetY;
        }

        public Side side = Side.Left;
        public Texture2D texture;
        [Tooltip("세로 크기만 바꾸면 가로는 그림 비율대로 맞춤")]
        public bool keepAspect = true;

        [Header("어울림")]
        public Look look = new Look();

        [Header("화면 가장자리 자동 맞춤 (플레이 시작 시 1회)")]
        public bool fitToScreenOnPlay = false;
        [Tooltip("카메라에서 근경까지 거리 (월드)")]
        public float fitDistance = 20f;
        [Tooltip("화면 높이 대비 크기")]
        public float fitHeight = 1.05f;
        [Tooltip("좌우 위치 (화면 폭 비율, 바깥쪽이 +)")]
        public float fitOffsetX = 0.02f;
        [Tooltip("위아래 위치 (화면 높이 비율)")]
        public float fitOffsetY = -0.02f;

        [Header("그리는 순서")]
        [Tooltip("켜면 캐릭터·이펙트보다 항상 앞에 그림. 끄면 아래 Sorting 값 사용")]
        public bool drawOnTop = false;
        public string sortingLayerName = "Default";
        [Tooltip("타일맵(1000)보다 작으면 타일맵 뒤에 그려짐")]
        public int sortingOrder = 999;

        public static readonly List<BossForegroundPiece> Active = new List<BossForegroundPiece>();

        MeshRenderer mr;
        MaterialPropertyBlock mpb;

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            mr = GetComponent<MeshRenderer>();
            var mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh == null) mf.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Apply();
        }

        void OnDisable() => Active.Remove(this);

        void Start()
        {
            if (Application.isPlaying && fitToScreenOnPlay)
            {
                var cam = Camera.main;
                if (cam != null) { FitToCamera(cam); fitToScreenOnPlay = false; }
            }
        }

        void LateUpdate() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            if (mr == null) mr = GetComponent<MeshRenderer>();
            if (mr == null) return;

            if (keepAspect && texture != null && texture.height > 0)
            {
                var s = transform.localScale;
                float want = Mathf.Abs(s.y) * texture.width / (float)texture.height * (s.x < 0 ? -1f : 1f);
                if (!Mathf.Approximately(s.x, want)) transform.localScale = new Vector3(want, s.y, 1f);
            }

            if (drawOnTop)
            {
                var all = SortingLayer.layers;
                mr.sortingLayerID = all.Length > 0 ? all[all.Length - 1].id : 0;
                mr.sortingOrder = 32000;
            }
            else
            {
                mr.sortingLayerID = SortingLayer.NameToID(sortingLayerName);
                mr.sortingOrder = sortingOrder;
            }

            if (mpb == null) mpb = new MaterialPropertyBlock();
            var l = look ?? (look = new Look());
            mpb.Clear();
            if (texture != null) mpb.SetTexture("_MainTex", texture);
            mpb.SetColor("_Tint", l.tint);
            mpb.SetFloat("_Brightness", l.brightness);
            mpb.SetFloat("_Saturation", l.saturation);
            mpb.SetColor("_FogColor", l.fogColor);
            mpb.SetFloat("_FogAmount", l.fogAmount);
            mpb.SetFloat("_Blur", l.blur);
            mpb.SetFloat("_EdgeDarken", l.edgeDarken);
            mpb.SetFloat("_EdgeSide", side == Side.Left ? 0f : 1f);
            mpb.SetFloat("_Alpha", l.alpha);
            mr.SetPropertyBlock(mpb);
        }

        /// <summary>카메라 화면의 왼쪽/오른쪽 가장자리에 맞춰 놓기</summary>
        public void FitToCamera(Camera cam)
        {
            if (cam == null || texture == null) return;
            var ct = cam.transform;
            float d = Mathf.Max(cam.nearClipPlane + 0.05f, fitDistance);
            float viewH = cam.orthographic ? cam.orthographicSize * 2f : 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float viewW = viewH * cam.aspect;
            Vector3 c = ct.position + ct.forward * d;

            float h = viewH * fitHeight;
            float w = h * texture.width / (float)texture.height;
            float x = side == Side.Left
                ? c.x - viewW * 0.5f + w * 0.5f - fitOffsetX * viewW
                : c.x + viewW * 0.5f - w * 0.5f + fitOffsetX * viewW;
            float y = c.y - viewH * 0.5f + fitOffsetY * viewH + h * 0.5f;

            transform.position = new Vector3(x, y, c.z);
            var ps = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(w / Mathf.Max(0.0001f, ps.x), h / Mathf.Max(0.0001f, ps.y), 1f);
            Apply();
        }

        public State GetState() => new State
        {
            name = name, active = gameObject.activeSelf,
            localPosition = transform.localPosition, localScale = transform.localScale,
            look = JsonUtility.FromJson<Look>(JsonUtility.ToJson(look ?? new Look())),
            fitToScreenOnPlay = fitToScreenOnPlay, fitDistance = fitDistance, fitHeight = fitHeight,
            fitOffsetX = fitOffsetX, fitOffsetY = fitOffsetY,
        };

        public void SetState(State s)
        {
            if (s == null) return;
            gameObject.SetActive(s.active);
            transform.localPosition = s.localPosition;
            transform.localScale = s.localScale;
            if (s.look != null) look = JsonUtility.FromJson<Look>(JsonUtility.ToJson(s.look));
            fitToScreenOnPlay = s.fitToScreenOnPlay; fitDistance = s.fitDistance; fitHeight = s.fitHeight;
            fitOffsetX = s.fitOffsetX; fitOffsetY = s.fitOffsetY;
            Apply();
        }
    }
}
