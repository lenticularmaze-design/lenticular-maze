using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Live turntable previews of every runner look, for the Skins window. Each runner stands on
    /// its own little stage far below the world with a camera rendering it into a texture.
    /// The cameras only run while the Runner tab is showing.
    ///
    /// (2026-12-02: hidden, the runners themselves are switched off too. Only the cameras used to stop: all twenty runners
    /// kept walking below the world for the rest of the session once the Skins page had been opened, their capes, jackets
    /// and skirts simulating, the race car's smoke and twenty lights with them: about 5 ms a frame in the owner's build, up
    /// to 20, enough to miss frames at 60 Hz. The owner saw the whole maze jerk while running straight, with the runners
    /// they had just picked there.)
    /// </summary>
    public class RunnerPreviewStage : MonoBehaviour
    {
        public RenderTexture[] Textures { get; private set; }

        Camera[] _cams;
        Transform[] _turntables;
        Light[] _lights;
        bool _shown, _set;

        public static RunnerPreviewStage Create(int layer, Shader lit, Shader watercolor, Shader aura)
        {
            var go = new GameObject("RunnerPreviewStage");
            var stage = go.AddComponent<RunnerPreviewStage>();
            stage.Build(layer, lit, watercolor, aura);
            stage.SetVisible(false);
            return stage;
        }

        void Build(int layer, Shader lit, Shader watercolor, Shader aura)
        {
            int n = RunnerLibrary.Names.Length;
            Textures = new RenderTexture[n];
            _cams = new Camera[n];
            _turntables = new Transform[n];
            _lights = new Light[n];

            for (int i = 0; i < n; i++)
            {
                var origin = new Vector3(2000f + i * 20f, -400f, 2000f);

                var table = new GameObject($"Turntable_{RunnerLibrary.Names[i]}").transform;
                table.SetParent(transform, false);
                table.position = origin;
                RunnerLibrary.Build(i, table, layer, lit, watercolor, aura);
                _turntables[i] = table;

                // Each preview has its own key light, so it reads well whatever the scene's
                // lighting is (e.g. the Neon City night).
                var keyGo = new GameObject($"PreviewLight_{i}");
                keyGo.transform.SetParent(transform, false);
                keyGo.transform.position = origin + new Vector3(1.6f, 2.6f, 3.2f);
                var key = keyGo.AddComponent<Light>();
                key.type = LightType.Point;
                key.intensity = 3f;
                key.range = 8f;
                key.color = new Color(1f, 0.96f, 0.9f);
                key.shadows = LightShadows.None;
                _lights[i] = key;

                Textures[i] = new RenderTexture(256, 256, 24) { name = $"RunnerPreview_{i}" };
                var camGo = new GameObject($"PreviewCam_{i}");
                camGo.transform.SetParent(transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.targetTexture = Textures[i];
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.12f, 0.16f);
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 20f;
                // The dainty Fairy (about a metre tall, hovering) is framed closer than the full-size runners.
                bool small = RunnerLibrary.Names[i] == "Fairy";
                bool low = RunnerLibrary.Names[i] == "Tank" || RunnerLibrary.Names[i] == "Race Boat" || RunnerLibrary.Names[i] == "Excavator"; // (small and low: framed close, from a little above)
                cam.transform.position = origin + (small ? new Vector3(0f, 1.05f, 3.3f) : low ? new Vector3(0f, 1.4f, 3.4f) : new Vector3(0f, 1.6f, 6.2f));
                cam.transform.LookAt(origin + (small ? new Vector3(0f, 0.72f, 0f) : low ? new Vector3(0f, 0.3f, 0f) : new Vector3(0f, 1.05f, 0f)));
                if (small || low) keyGo.transform.position = origin + new Vector3(1.0f, 1.8f, 2.0f);
                _cams[i] = cam;
            }
        }

        public void SetVisible(bool on)
        {
            if (_cams == null || (_set && on == _shown)) return;   // (asked every GUI pass: act only on a change)
            _set = true; _shown = on;
            foreach (var c in _cams) if (c != null) c.enabled = on;
            // The runners and their lights go off with the cameras: nothing of them runs while nobody can see them.
            foreach (var t in _turntables) if (t != null) t.gameObject.SetActive(on);
            foreach (var l in _lights) if (l != null) l.enabled = on;
        }

        void Update()
        {
            if (_turntables == null || _cams == null || !_cams[0].enabled) return;
            foreach (var t in _turntables) t.Rotate(0f, 40f * Time.unscaledDeltaTime, 0f);
        }

        void OnDestroy()
        {
            if (Textures == null) return;
            foreach (var rt in Textures)
                if (rt != null) { rt.Release(); Destroy(rt); }
        }
    }
}
