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
    ///
    /// The web edition (2026-12-03: the owner found the Runner tab very laggy in a browser, worst fullscreen): every runner
    /// was built the moment the page opened, and all twenty were animated and rendered every frame though only a page of
    /// them shows. There, each runner is built only when its card first comes into view (<see cref="Want"/>), stands still
    /// in its pose (a still figure on a turning stand, as the owner suggested: its animation, cloth and effects stop a
    /// moment after it's built), and only the cards on screen are drawn, 30 times a second.
    /// </summary>
    public class RunnerPreviewStage : MonoBehaviour
    {
        public RenderTexture[] Textures { get; private set; }

        Camera[] _cams;
        Transform[] _turntables;
        Light[] _lights;
        bool _shown, _set;

        // The web edition: built on demand, drawn when on the page, then frozen in their pose.
        int _layer;
        Shader _lit, _watercolor, _aura;
        int[] _wantedAt, _builtAt;
        bool[] _frozen;
        float _drawClock;
        const float DrawEvery = 1f / 30f;
        const int FreezeAfterFrames = 3;   // (the figure settles into its pose first)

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
            _layer = layer; _lit = lit; _watercolor = watercolor; _aura = aura;
            _wantedAt = new int[n]; _builtAt = new int[n]; _frozen = new bool[n];
            for (int i = 0; i < n; i++) { _wantedAt[i] = -100; _builtAt[i] = -1; }
            if (!WebEdition.On) for (int i = 0; i < n; i++) BuildOne(i);
        }

        void BuildOne(int i)
        {
            var origin = new Vector3(2000f + i * 20f, -400f, 2000f);

            var table = new GameObject($"Turntable_{RunnerLibrary.Names[i]}").transform;
            table.SetParent(transform, false);
            table.position = origin;
            RunnerLibrary.Build(i, table, _layer, _lit, _watercolor, _aura);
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
            cam.cullingMask = 1 << _layer;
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
            _builtAt[i] = Time.frameCount;

            if (WebEdition.On)
            {
                // (Off until it's drawn: Update shows it while its card is on the page.)
                cam.enabled = false;
                key.enabled = false;
                table.gameObject.SetActive(false);
            }
        }

        /// <summary>The web edition: this runner's card is on the page now (built the first time, then drawn while it shows).</summary>
        public void Want(int i)
        {
            if (!WebEdition.On || _wantedAt == null || i < 0 || i >= _wantedAt.Length) return;
            if (_builtAt[i] < 0) BuildOne(i);
            _wantedAt[i] = Time.frameCount;
        }

        public void SetVisible(bool on)
        {
            if (_cams == null || (_set && on == _shown)) return;   // (asked every GUI pass: act only on a change)
            _set = true; _shown = on;
            if (WebEdition.On && on) return;   // (the web edition: Update shows the ones on the page)
            foreach (var c in _cams) if (c != null) c.enabled = on;
            // The runners and their lights go off with the cameras: nothing of them runs while nobody can see them.
            foreach (var t in _turntables) if (t != null) t.gameObject.SetActive(on);
            foreach (var l in _lights) if (l != null) l.enabled = on;
        }

        void Update()
        {
            if (WebEdition.On) { UpdateWeb(); return; }
            if (_turntables == null || _cams == null || !_cams[0].enabled) return;
            foreach (var t in _turntables) t.Rotate(0f, 40f * Time.unscaledDeltaTime, 0f);
        }

        void UpdateWeb()
        {
            if (_turntables == null || !_shown) return;
            int frame = Time.frameCount;
            float dt = Time.unscaledDeltaTime;
            _drawClock += dt;
            bool draw = _drawClock >= DrawEvery;
            if (draw) _drawClock = Mathf.Min(_drawClock - DrawEvery, DrawEvery);
            for (int i = 0; i < _turntables.Length; i++)
            {
                var t = _turntables[i];
                if (t == null) continue;
                bool onPage = frame - _wantedAt[i] <= 2;
                if (t.gameObject.activeSelf != onPage)
                {
                    t.gameObject.SetActive(onPage);
                    _lights[i].enabled = onPage;
                    if (onPage && !_frozen[i]) _builtAt[i] = frame;   // (its pose is caught a few frames after it first shows)
                }
                if (!onPage) { _cams[i].enabled = false; continue; }
                if (!_frozen[i] && frame - _builtAt[i] >= FreezeAfterFrames) Freeze(i);
                t.Rotate(0f, 40f * dt, 0f);
                _cams[i].enabled = draw;   // (drawn 30 times a second: a slow turn needs no more)
            }
        }

        /// <summary>Stop everything that moves the figure (its animation, cloth, effects): it stands still in its pose.</summary>
        void Freeze(int i)
        {
            _frozen[i] = true;
            foreach (var b in _turntables[i].GetComponentsInChildren<Behaviour>(true))
                if (b is MonoBehaviour || b is Animator) b.enabled = false;
            foreach (var p in _turntables[i].GetComponentsInChildren<ParticleSystem>(true)) p.Pause(true);
        }

        void OnDestroy()
        {
            if (Textures == null) return;
            foreach (var rt in Textures)
                if (rt != null) { rt.Release(); Destroy(rt); }
        }
    }
}
