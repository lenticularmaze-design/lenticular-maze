using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Lenticular
{
    /// <summary>
    /// Visual-only universe swap, driven by the player's turn. The main camera already shows
    /// the new universe; a twin camera keeps rendering the old one into a texture, and a
    /// full-screen overlay shows that old view through lenticular strips. Whoever drives the
    /// swap calls <see cref="SetProgress"/> each frame (0 = all old, 1 = all new).
    /// </summary>
    public class LenticularTransition : MonoBehaviour
    {
        public Camera mainCamera;
        public Material shiftMaterial;
        [Min(1)] public int lensStrips = 64;
        [Range(0f, 2f)] public float sweepWidth = 0.5f;
        [Range(0f, 1f)] public float glint = 0.3f;

        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int StripesId = Shader.PropertyToID("_Stripes");
        static readonly int SweepId = Shader.PropertyToID("_Sweep");
        static readonly int DirectionId = Shader.PropertyToID("_Direction");
        static readonly int SheenId = Shader.PropertyToID("_Sheen");
        static readonly int OffsetId = Shader.PropertyToID("_Offset");

        Camera _oldViewCamera;
        RenderTexture _oldView;
        bool _oldHdr;
        Canvas _canvas;
        RawImage _overlay;
        Material _material;

        public bool Active { get; private set; }

        void Awake()
        {
            if (mainCamera == null) mainCamera = GetComponent<Camera>();

            var camGo = new GameObject("OldDimensionCamera");
            camGo.transform.SetParent(mainCamera.transform, false);
            _oldViewCamera = camGo.AddComponent<Camera>();
            _oldViewCamera.enabled = false;

            var canvasGo = new GameObject("LenticularOverlay");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 1000;
            _canvas.enabled = false;

            var imgGo = new GameObject("Strips");
            imgGo.transform.SetParent(canvasGo.transform, false);
            _overlay = imgGo.AddComponent<RawImage>();
            _overlay.raycastTarget = false;
            var rt = _overlay.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _material = new Material(shiftMaterial);
            _overlay.material = _material;
        }

        System.Collections.IEnumerator Start()
        {
            // Warm-up: run the effect invisibly for one frame (progress 1 draws nothing) so the
            // render texture, twin camera and overlay shader are ready before the first real
            // shift, instead of being created mid-turn and causing a hitch.
            int mask = mainCamera.cullingMask;
            Begin(mask, mask, 1);
            SetProgress(1f, 0f);
            yield return null;
            yield return new WaitForEndOfFrame();
            if (Active && !_realShiftStarted) End();
        }

        bool _realShiftStarted;

        /// <summary>Start a swap. direction: +1 flips starting at the left edge, -1 at the right.</summary>
        public void Begin(int oldMask, int newMask, int direction)
        {
            if (oldMask != newMask) _realShiftStarted = true;
            mainCamera.cullingMask = newMask;

            EnsureRenderTexture();
            _oldViewCamera.CopyFrom(mainCamera);
            MatchLook();
            _oldViewCamera.cullingMask = oldMask;
            _oldViewCamera.targetTexture = _oldView;
            _oldViewCamera.depth = mainCamera.depth - 1;
            _oldViewCamera.enabled = true;

            _overlay.texture = _oldView;
            _material.SetFloat(StripesId, lensStrips);
            _material.SetFloat(SweepId, sweepWidth);
            _material.SetFloat(SheenId, glint);
            _material.SetFloat(DirectionId, direction >= 0 ? 1f : -1f);
            _material.SetFloat(ProgressId, 0f);
            _material.SetFloat(OffsetId, 0f);

            Active = true;
            _canvas.enabled = true;
        }

        /// <summary>progress: 0..1 through the swap. stripOffset: how far the view has panned, in screen widths.</summary>
        public void SetProgress(float progress, float stripOffset)
        {
            if (!Active) return;
            EnsureRenderTexture();
            _oldViewCamera.fieldOfView = mainCamera.fieldOfView;
            _material.SetFloat(ProgressId, Mathf.Clamp01(progress));
            _material.SetFloat(OffsetId, stripOffset);
        }

        public void End()
        {
            Active = false;
            if (_canvas != null) _canvas.enabled = false;
            if (_oldViewCamera != null) _oldViewCamera.enabled = false;
        }

        /// <summary>Show a universe immediately, with no effect.</summary>
        public void Snap(int mask)
        {
            mainCamera.cullingMask = mask;
            End();
        }

        /// <summary>The old view must look exactly as the main camera showed it (the same glow, vignette, shadows and
        /// smoothing): Camera.CopyFrom leaves URP's own settings behind, and without them the whole picture
        /// visibly jumped the moment a shift began.</summary>
        void MatchLook()
        {
            var from = mainCamera.GetUniversalAdditionalCameraData();
            var to = _oldViewCamera.GetUniversalAdditionalCameraData();
            to.renderPostProcessing = from.renderPostProcessing;
            to.volumeLayerMask = from.volumeLayerMask;
            to.volumeTrigger = from.volumeTrigger;
            to.renderShadows = from.renderShadows;
            to.antialiasing = from.antialiasing;
            to.antialiasingQuality = from.antialiasingQuality;
            to.dithering = from.dithering;
            to.stopNaN = from.stopNaN;
            to.requiresDepthOption = from.requiresDepthOption;
            to.requiresColorOption = from.requiresColorOption;
        }

        /// <summary>URP smooths a camera drawing into a texture by that texture's own samples, not the settings'.</summary>
        static int Samples()
        {
            var urp = UniversalRenderPipeline.asset;
            return urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
        }

        void EnsureRenderTexture()
        {
            int w = Mathf.Max(1, mainCamera.pixelWidth);
            int h = Mathf.Max(1, mainCamera.pixelHeight);
            int samples = Samples();
            // (High range, like the main view: otherwise the neon clips to white before its glow is worked out.)
            bool hdr = UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.supportsHDR && mainCamera.allowHDR;
            var format = hdr ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
            if (_oldView != null && _oldView.width == w && _oldView.height == h && _oldView.antiAliasing == samples && _oldHdr == hdr) return;

            if (_oldView != null)
            {
                if (_oldViewCamera != null) _oldViewCamera.targetTexture = null;
                _oldView.Release();
                Destroy(_oldView);
            }

            _oldHdr = hdr;
            _oldView = new RenderTexture(w, h, 24, format) { name = "OldDimensionView", antiAliasing = samples };
            if (_oldViewCamera != null && Active) _oldViewCamera.targetTexture = _oldView;
            if (_overlay != null) _overlay.texture = _oldView;
        }

        void OnDestroy()
        {
            if (_oldView != null)
            {
                _oldView.Release();
                Destroy(_oldView);
            }
            if (_material != null) Destroy(_material);
        }
    }
}
