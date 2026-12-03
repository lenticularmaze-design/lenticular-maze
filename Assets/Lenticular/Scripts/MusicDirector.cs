using System.Threading.Tasks;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Plays the music: the selected maze skin's own loop, on the home screen and in game.
    /// In the Skins window the previewed skin's loop plays instead.
    /// Fades: switching loops crossfades (quicker between skins in the Skins window). Pausing
    /// stops the music instantly and unpausing picks it up instantly where it left off; going
    /// Home from the pause menu fades the loop back in from silence.
    /// Each built-in loop has a calm base layer plus a "gallop" layer that fades in once the run
    /// clock starts (your first step) and out when you solve the maze, so the music quietly urges you on.
    /// The loops are composed in code (<see cref="LofiSynth"/>) in stereo, rendered on background threads
    /// as they are needed: the loop that should be playing, and in the Skins window its neighbours in the
    /// list. Only a few loops are kept in memory (see Loops Kept): the one playing and the ones most
    /// recently played; another is made again when it is next wanted, and until it is ready the loop
    /// before it plays on. Drop your own audio into Custom Loops to replace any of them.
    /// A limiter on the listener (<see cref="MixLimiter"/>) keeps the whole mix from clipping when
    /// loud sounds pile up on the music.
    /// </summary>
    [DefaultExecutionOrder(300)]
    public class MusicDirector : MonoBehaviour
    {
        public MazeWorld world;
        public TitleScreen title;

        [Range(0f, 1f)] public float volume = 0.6f;
        [Tooltip("Seconds to crossfade between the Home loop and a skin's loop.")]
        public float crossfade = 1.5f;
        [Tooltip("Seconds to crossfade when picking a different skin in the Skins window.")]
        public float skinSwitchFade = 0.5f;
        [Tooltip("Seconds for the gallop layer to fade in or out.")]
        public float gallopFade = 1.2f;

        [Tooltip("Optional loops of your own, in order: Home, None, Castle, Wisp Woods, Neon City, Haunted House, Enchanted Forest, Wild West, Space Station, Vampiric, Raceway, Prison Break, Other Worldly, Battlefield, Hydro Race, Colosseum, Construction Site, The Pitch, The Labyrinth, Great Wall, Dia De Los Muertos." +
                 "An empty slot uses the built-in loop. (Your own loops play as-is, without the gallop layer.)")]
        public AudioClip[] customLoops = new AudioClip[7];

        [Tooltip("How many skins' loops are kept in memory at once (each is about 13 MB): the one playing and the ones most recently played. Another is made again when next wanted, which takes a moment (the loop before it plays on meanwhile). 20 keeps every loop once it has been played.")]
        [Range(2, 20)] public int loopsKept = 6;

        // Home plus one loop per maze skin (same order as MazeWorld.MazeSkinNames).
        static int TrackCount => 1 + MazeWorld.MazeSkinNames.Length;

        class Track
        {
            public Task<LofiTrack> render;   // (null until its turn comes, and again once its clips are made)
            public bool started;             // its render has been started
            public bool failed;              // its render threw (it stays silent)
            public AudioSource main, gallop;
            public float level;        // 0..1 crossfade weight
            public float gallopLevel;  // 0..1
            public bool ready;
            public bool paused;        // held by the pause menu
            public float lastWanted;   // when it was last the loop to play (the loop not wanted for longest is the first to go)
        }

        Track[] _tracks;
        int _lastWanted = -1;
        int _playing = -1;             // the loop that is sounding (the wanted one once it's made; until then, the one before it)
        float _fade = 1.5f;            // length of the crossfade in progress

        void Start()
        {
            if (world == null) world = FindAnyObjectByType<MazeWorld>();
            if (title == null) title = FindAnyObjectByType<TitleScreen>();
            _tracks = new Track[TrackCount];
            for (int i = 0; i < TrackCount; i++) _tracks[i] = new Track();
            StartRenders();

            // Catch the mix if sounds pile up past full scale (see MixLimiter).
            var ears = FindAnyObjectByType<AudioListener>();
            if (ears != null && ears.GetComponent<MixLimiter>() == null) ears.gameObject.AddComponent<MixLimiter>();
        }

        /// <summary>
        /// Start rendering what's needed and not yet made, two loops at a time at most (the rest of
        /// the processor is left for the game): the loop that should be playing, and, while the
        /// Skins window is open, its neighbours in the list (likely to be tried next, so they start
        /// without a wait). (The old Home loop isn't used: home plays your skin's loop. A slot with
        /// a loop of your own needs no render.)
        /// </summary>
        void StartRenders()
        {
            if (world == null) return;
            int running = 0;
            foreach (var t in _tracks) if (t.render != null && !t.render.IsCompleted) running++;
            int wanted = Mathf.Clamp(WantedTrack(), 0, TrackCount - 1);
            if (running < 2 && Begin(wanted)) running++;
            if (Background.Threads && title != null && title.SkinsMusicIndex >= 0 && wanted >= 1 && _tracks[wanted].ready)   // (in a browser, nothing ahead of time: with one thread, making it would stop the game)
            {
                int skins = TrackCount - 1;
                if (running < 2 && Begin(1 + wanted % skins)) running++;
                if (running < 2) Begin(1 + (wanted - 2 + skins) % skins);
            }
        }

        /// <summary>Start one loop's render, if it isn't made, being made or replaced by a loop of your own.</summary>
        bool Begin(int i)
        {
            var t = _tracks[i];
            if (i < 1 || t.started || t.ready || CustomClip(i) != null) return false;
            var theme = (MusicTheme)i;
            t.started = true;
            t.lastWanted = Time.unscaledTime;
            t.render = Background.Run(() => LofiSynth.Render(theme));
            return true;
        }

        /// <summary>Let a loop go (its clips and sources): it is made again if it's wanted again.</summary>
        void Release(int i)
        {
            var t = _tracks[i];
            foreach (var s in new[] { t.main, t.gallop })
            {
                if (s == null) continue;
                s.Stop();
                var clip = s.clip;
                Destroy(s);
                if (clip != null && CustomClipIndex(clip) < 0) Destroy(clip);
            }
            _tracks[i] = new Track();
        }

        /// <summary>The loop that should be playing has finished rendering (the loading splash waits for it).</summary>
        public bool CurrentLoopReady
        {
            get
            {
                if (_tracks == null || world == null) return false;
                int i = Mathf.Clamp(WantedTrack(), 0, TrackCount - 1);
                var t = _tracks[i];
                return t.ready || t.failed || i == 0 || CustomClip(i) != null; // (nothing to wait for, or it failed)
            }
        }

        AudioClip CustomClip(int i) => customLoops != null && i < customLoops.Length ? customLoops[i] : null;

        /// <summary>
        /// Which loop should be playing: the previewed skin's in the Skins window, otherwise
        /// the selected maze skin's (on the home screen too, so the music matches your chosen look).
        /// </summary>
        int WantedTrack()
        {
            if (TitleScreen.IsOpen)
            {
                int preview = title != null ? title.SkinsMusicIndex : -1;
                if (preview >= 0) return 1 + preview;
            }
            return 1 + world.MazeSkinIndex;
        }

        bool WantGallop()
        {
            if (TitleScreen.Blocking || world == null || world.goal == null) return false;
            var goal = world.goal;
            return goal.Timing && !goal.Solved && !world.MenuOpen;
        }

        // The pause menu tells us the moment it opens or closes, so the music reacts instantly.
        void OnEnable()
        {
            TitleScreen.GamePaused += OnGamePaused;
            TitleScreen.GameResumed += OnGameResumed;
            TitleScreen.PausedToHome += OnPausedToHome;
        }

        void OnDisable()
        {
            TitleScreen.GamePaused -= OnGamePaused;
            TitleScreen.GameResumed -= OnGameResumed;
            TitleScreen.PausedToHome -= OnPausedToHome;
        }

        /// <summary>Pause: the music stops dead, holding its place.</summary>
        void OnGamePaused()
        {
            if (_tracks == null) return;
            foreach (var t in _tracks)
            {
                if (t == null || !t.ready || !t.main.isPlaying) continue;
                t.main.Pause();
                if (t.gallop != null) t.gallop.Pause();
                t.paused = true;
            }
        }

        /// <summary>Continue (or Restart level): the music picks up instantly where it stopped.</summary>
        void OnGameResumed()
        {
            if (_tracks == null) return;
            foreach (var t in _tracks)
            {
                if (t == null || !t.paused) continue;
                t.paused = false;
                t.main.UnPause();
                if (t.gallop != null) t.gallop.UnPause();
            }
        }

        /// <summary>Home from the pause menu: the game's loop stays silent and the Home loop fades in from nothing.</summary>
        void OnPausedToHome()
        {
            if (_tracks == null) return;
            foreach (var t in _tracks)
            {
                if (t == null || !t.paused) continue;
                t.paused = false;
                t.main.Stop();
                if (t.gallop != null) t.gallop.Stop();
                t.level = 0f;
                t.gallopLevel = 0f;
            }
            _fade = crossfade;
        }

        void Update()
        {
            if (_tracks == null || world == null) return;
            StartRenders();
            if (TitleScreen.Paused) return; // hold everything exactly as it was

            int wanted = Mathf.Clamp(WantedTrack(), 0, TrackCount - 1);
            if (wanted != _lastWanted)
            {
                // Skin to skin inside the Skins window is quick; to or from Home is the full crossfade.
                bool skinToSkin = _lastWanted >= 1 && wanted >= 1 && TitleScreen.IsOpen;
                _fade = skinToSkin ? skinSwitchFade : crossfade;
                _lastWanted = wanted;
            }
            bool gallop = WantGallop();
            float dt = Time.unscaledDeltaTime;

            // A finished render becomes clips here, one loop a frame at most (the wanted one first),
            // so several finishing together don't add up to a hitch.
            bool made = !_tracks[wanted].ready && TryMakeReady(wanted);
            _tracks[wanted].lastWanted = Time.unscaledTime;
            if (_tracks[wanted].ready) _playing = wanted;   // (until the wanted loop is made, the one before it plays on)

            for (int i = 0; i < TrackCount; i++)
            {
                var t = _tracks[i];
                if (!t.ready)
                {
                    if (made || !TryMakeReady(i)) continue;
                    made = true;
                }

                float target = i == _playing ? 1f : 0f;
                bool wasSilent = t.level <= 0f;
                t.level = Mathf.MoveTowards(t.level, target, dt / Mathf.Max(0.01f, _fade));
                t.gallopLevel = Mathf.MoveTowards(t.gallopLevel, gallop && i == _playing ? 1f : 0f, dt / Mathf.Max(0.01f, gallopFade));

                if (t.level > 0f && wasSilent)
                {
                    // Start both layers on the same audio tick so they stay locked together.
                    double at = AudioSettings.dspTime + 0.05;
                    t.main.PlayScheduled(at);
                    if (t.gallop != null) t.gallop.PlayScheduled(at);
                }
                else if (t.level <= 0f && t.main.isPlaying)
                {
                    t.main.Stop();
                    if (t.gallop != null) t.gallop.Stop();
                }

                // Equal-power-ish fades sound smoother than straight lines.
                float lv = Mathf.Sin(t.level * Mathf.PI * 0.5f) * volume * (GameSettings.MusicVolume / 100f);
                t.main.volume = lv;
                if (t.gallop != null) t.gallop.volume = GameSettings.DynamicMusic ? lv * Mathf.Sin(t.gallopLevel * Mathf.PI * 0.5f) : 0f;
            }

            // Keep only so many loops in memory: the one not wanted for longest goes (never one that is sounding).
            int kept = 0, oldest = -1;
            for (int i = 1; i < TrackCount; i++)
            {
                var t = _tracks[i];
                if (!t.ready || CustomClip(i) != null) continue;
                kept++;
                if (i != wanted && i != _playing && t.level <= 0f && (oldest < 0 || t.lastWanted < _tracks[oldest].lastWanted)) oldest = i;
            }
            if (kept > Mathf.Max(2, loopsKept) && oldest >= 0) Release(oldest);
        }

        /// <summary>Once a loop has finished rendering (or is a custom clip), give it audio sources.</summary>
        bool TryMakeReady(int i)
        {
            var t = _tracks[i];
            AudioClip mainClip, gallopClip = null;
            var custom = CustomClip(i);
            if (custom != null) mainClip = custom;
            else
            {
                if (t.render == null || !t.render.IsCompleted) return false;
                if (t.render.IsFaulted)
                {
                    Debug.LogWarning($"[Lenticular] Music loop {(MusicTheme)i} failed to render: {t.render.Exception?.GetBaseException().Message}");
                    t.render = null;
                    t.failed = true;
                    return false;
                }
                var r = t.render.Result;
                mainClip = MakeClip($"{r.name} (base)", r.baseStem, r.channels, r.sampleRate);
                if (r.gallopStem != null) gallopClip = MakeClip($"{r.name} (gallop)", r.gallopStem, r.channels, r.sampleRate);
                t.render = null; // the clips hold the audio now
            }

            t.main = MakeSource(mainClip);
            if (gallopClip != null) t.gallop = MakeSource(gallopClip);
            t.ready = true;
            return true;
        }

        static AudioClip MakeClip(string name, float[] data, int channels, int rate)
        {
            var clip = AudioClip.Create(name, data.Length / channels, channels, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioSource MakeSource(AudioClip clip)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.ignoreListenerPause = true;
            return src;
        }

        void OnDestroy()
        {
            if (_tracks == null) return;
            foreach (var t in _tracks)
            {
                if (t == null) continue;
                foreach (var s in new[] { t.main, t.gallop })
                    if (s != null && s.clip != null && CustomClipIndex(s.clip) < 0) Destroy(s.clip);
            }
        }

        int CustomClipIndex(AudioClip c) => customLoops == null ? -1 : System.Array.IndexOf(customLoops, c);
    }
}
