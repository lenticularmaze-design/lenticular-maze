using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lenticular
{
    /// <summary>
    /// The studio splash (Boot scene, the first scene in a build): fades in from black, loads the
    /// game behind it, stays up at least <see cref="minHold"/> seconds once fully in (longer if the
    /// game still isn't ready), then flips away to the home screen with a lenticular sweep from
    /// left to right, the same effect as a dimension shift.
    /// "Ready" means the home screen is open, its music loop has finished rendering, and frames
    /// have been smooth for a moment (no start-up hitches left to see).
    /// While it shows, the menus underneath get no mouse, keyboard or controller input.
    /// </summary>
    public class LoadingSplash : MonoBehaviour
    {
        public Texture2D splash;
        [Tooltip("Lenticular/ShiftOverlay: the dimension-shift strips.")]
        public Shader shiftShader;
        public string gameScene = "ParallelRooms";
        public float fadeIn = 1.25f;
        [Tooltip("Seconds the splash stays once fully faded in, at least.")]
        public float minHold = 5f;
        [Tooltip("Never wait longer than this (after fading in) for the game to be ready.")]
        public float maxWait = 30f;
        public float wipeTime = 1.6f;
        [Min(1)] public int lensStrips = 64;

        /// <summary>True from the first frame until the sweep has finished.</summary>
        public static bool Showing { get; private set; }

        float _alpha;          // fade-in, 0..1
        bool _wiping;
        float _progress;       // sweep, 0..1
        float _offset;         // strips scroll a little as they sweep
        RenderTexture _composite;
        Material _material;

        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int StripesId = Shader.PropertyToID("_Stripes");
        static readonly int SweepId = Shader.PropertyToID("_Sweep");
        static readonly int DirectionId = Shader.PropertyToID("_Direction");
        static readonly int SheenId = Shader.PropertyToID("_Sheen");
        static readonly int OffsetId = Shader.PropertyToID("_Offset");

        void Awake()
        {
            Showing = true;
            DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<StartupGuard>(); // closes the game if it freezes here (goes with the splash)
        }

        IEnumerator Start()
        {
            // Load the game in the background while the splash fades in; switch to it once the
            // splash is fully in (activating the scene freezes a few frames, unseen on a still image).
            var load = SceneManager.LoadSceneAsync(gameScene, LoadSceneMode.Single);
            load.allowSceneActivation = false;

            float t0 = Time.realtimeSinceStartup;
            while (_alpha < 1f)
            {
                _alpha = Mathf.Clamp01((Time.realtimeSinceStartup - t0) / Mathf.Max(0.01f, fadeIn));
                yield return null;
            }

            float heldFrom = Time.realtimeSinceStartup;
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;

            MusicDirector music = null;
            int smooth = 0;
            while (true)
            {
                float held = Time.realtimeSinceStartup - heldFrom;
                if (music == null) music = FindAnyObjectByType<MusicDirector>();
                bool musicReady = music == null || music.CurrentLoopReady;
                bool ready = TitleScreen.IsOpen && musicReady && smooth >= 20;
                if (held >= minHold && (ready || held >= maxWait)) break;
                smooth = Time.unscaledDeltaTime < 0.04f ? smooth + 1 : 0;
                yield return null;
            }

            Debug.Log($"[Lenticular] Splash held {Time.realtimeSinceStartup - heldFrom:0.0} s after fading in (game ready: {TitleScreen.IsOpen && smooth >= 20}).");

            // The sweep: the splash (letterboxed to the screen) through the lens strips, flipping
            // strip by strip from the left to show the home screen.
            BuildComposite();
            _material = new Material(shiftShader);
            _material.SetFloat(StripesId, lensStrips);
            _material.SetFloat(SweepId, 0.5f);
            _material.SetFloat(SheenId, 0.3f);
            _material.SetFloat(DirectionId, 1f);
            _wiping = true;
            float w0 = Time.realtimeSinceStartup;
            while (_progress < 1f)
            {
                float k = Mathf.Clamp01((Time.realtimeSinceStartup - w0) / Mathf.Max(0.01f, wipeTime));
                _progress = k * k * (3f - 2f * k);  // ease in and out
                _offset = -0.05f * _progress;       // the strips drift right as they turn
                yield return null;
            }

            Showing = false;
            Destroy(gameObject);
        }

        void BuildComposite()
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            _composite = new RenderTexture(w, h, 0) { name = "SplashComposite" };
            var prev = RenderTexture.active;
            RenderTexture.active = _composite;
            GL.Clear(true, true, Color.black);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, w, h, 0f);
            Graphics.DrawTexture(FitRect(w, h), splash);
            GL.PopMatrix();
            RenderTexture.active = prev;
        }

        /// <summary>The splash scaled to fit the screen, centred (black bars where the shapes differ).</summary>
        Rect FitRect(float w, float h)
        {
            if (splash == null) return new Rect(0f, 0f, w, h);
            float aspect = (float)splash.width / splash.height;
            float fw = w, fh = w / aspect;
            if (fh > h) { fh = h; fw = h * aspect; }
            return new Rect((w - fw) / 2f, (h - fh) / 2f, fw, fh);
        }

        void OnGUI()
        {
            GUI.depth = -1000; // over every menu and HUD (set every event: Unity orders scripts by it)
            var ev = Event.current;
            // Nothing underneath gets clicks or keys while the splash is up.
            if (ev.type != EventType.Repaint && ev.type != EventType.Layout) { ev.Use(); return; }
            if (ev.type != EventType.Repaint) return;

            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            var full = new Rect(0f, 0f, Screen.width, Screen.height);
            if (_wiping && _composite != null && _material != null)
            {
                _material.SetFloat(ProgressId, _progress);
                _material.SetFloat(OffsetId, _offset);
                Graphics.DrawTexture(full, _composite, _material);
            }
            else
            {
                var old = GUI.color;
                GUI.color = Color.black;
                GUI.DrawTexture(full, Texture2D.whiteTexture);
                if (splash != null)
                {
                    GUI.color = new Color(1f, 1f, 1f, _alpha);
                    GUI.DrawTexture(FitRect(Screen.width, Screen.height), splash);
                }
                GUI.color = old;
            }
            GUI.matrix = oldMatrix;
        }

        void OnDestroy()
        {
            Showing = false;
            if (_composite != null) { _composite.Release(); Destroy(_composite); }
            if (_material != null) Destroy(_material);
        }
    }
}
