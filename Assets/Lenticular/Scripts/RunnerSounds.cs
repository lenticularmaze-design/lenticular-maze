using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Your runner's own sounds (the owner's design, 2026-12-02): footsteps that land when its feet do, and for the
    /// runners without feet the sound of how they move. Lives on the player's mover; follows whichever runner is shown.
    ///
    /// - Walkers (Knight, Suit, Cowboy, Vampire, Inmate, Gladiator, Footballer, the zombie): a step each time a foot
    ///   lands, read from the walk cycle (a foot lands at phase pi/2 + k pi). Each has its own kind of shoe.
    /// - The Alien shuffles lightly; the Minotaur's steps are hoof beats; the Dragon Dance has two dancers, each
    ///   with their own steps (the second a little behind, as they're animated).
    /// - The Astronaut lands both feet at once at the end of each long bound: one soft step per bound.
    /// - The Ghost breathes an ethereal sound while it moves; the Wisp sparkles; the Catrina's skirt swishes.
    /// - The Fairy's wings flutter whenever they're beating: the sound stops only once she has landed and folded them.
    /// - Tank and Excavator: tracks while moving. The boat: its motor (idling when still) and the water. The race car:
    ///   its engine (idling when still, its pitch rising with speed) and the tyres squealing as it drifts round a turn.
    /// - The Classic runner makes no sound.
    ///
    /// The sounds are made in ArcadeSfx.Runner.cs, in the background, when a runner is first shown. Their level is
    /// "Runner sounds" in Gameplay Settings (times the master volume), a little softer the further out the camera is.
    /// </summary>
    public class RunnerSounds : MonoBehaviour
    {
        MazeWorld _world;
        CardinalMover _mover;
        ThirdPersonCamera _cam;
        Transform _avatar;
        int _runner = int.MinValue;

        // What the shown runner does.
        ArcadeSfx.StepKind? _steps;
        int[] _variants;            // which versions of the step this runner uses
        float[] _streamOffset = { 0f };
        System.Func<float> _phase, _amount;
        AstronautAnimator _astronaut;
        FairyAnimator _fairy;
        RaceCarAnimator _car;
        readonly List<(ArcadeSfx.RunnerLoop loop, AudioSource src)> _loops = new List<(ArcadeSfx.RunnerLoop, AudioSource)>();
        int[] _count = new int[2];
        int _lastVariant = -1;

        readonly List<AudioSource> _stepPool = new List<AudioSource>();
        GameObject _host;

        // ---- The sounds, made once and kept ----
        static readonly Dictionary<int, float[]> s_madeSteps = new Dictionary<int, float[]>();
        static readonly Dictionary<ArcadeSfx.RunnerLoop, float[]> s_madeLoops = new Dictionary<ArcadeSfx.RunnerLoop, float[]>();
        static readonly Dictionary<int, AudioClip> s_stepClips = new Dictionary<int, AudioClip>();
        static readonly Dictionary<ArcadeSfx.RunnerLoop, AudioClip> s_loopClips = new Dictionary<ArcadeSfx.RunnerLoop, AudioClip>();
        static readonly HashSet<int> s_asked = new HashSet<int>();
        static readonly object s_lock = new object();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lock (s_lock) { s_madeSteps.Clear(); s_madeLoops.Clear(); s_asked.Clear(); }
            s_stepClips.Clear(); s_loopClips.Clear();
        }

        static int StepKey(ArcadeSfx.StepKind k, int v) => (int)k * 16 + v;

        /// <summary>Make a runner's sounds in the background (once), so they're ready by the time it moves.</summary>
        static void MakeAhead(ArcadeSfx.StepKind? steps, int[] variants, List<ArcadeSfx.RunnerLoop> loops)
        {
            var stepKeys = new List<int>();
            var loopKeys = new List<ArcadeSfx.RunnerLoop>();
            lock (s_lock)
            {
                if (steps.HasValue) foreach (int v in variants) { int key = StepKey(steps.Value, v); if (s_asked.Add(key)) stepKeys.Add(key); }
                foreach (var l in loops) if (s_asked.Add(1000 + (int)l)) loopKeys.Add(l);
            }
            if (stepKeys.Count == 0 && loopKeys.Count == 0) return;
            System.Action make = () =>
            {
                foreach (int key in stepKeys)
                {
                    var d = ArcadeSfx.RenderStep((ArcadeSfx.StepKind)(key / 16), key % 16);
                    lock (s_lock) s_madeSteps[key] = d;
                }
                foreach (var l in loopKeys)
                {
                    var d = ArcadeSfx.RenderLoop(l);
                    lock (s_lock) s_madeLoops[l] = d;
                }
            };
            if (Background.Threads) new Thread(() => make()) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "RunnerSounds" }.Start();
            else make();   // (in a browser: made now, as the runner is set up)
        }

        static AudioClip StepClip(ArcadeSfx.StepKind k, int v)
        {
            int key = StepKey(k, v);
            if (s_stepClips.TryGetValue(key, out var c) && c != null) return c;
            float[] d;
            lock (s_lock) s_madeSteps.TryGetValue(key, out d);
            if (d == null) return null;   // (still being made: this step is silent)
            c = AudioClip.Create($"Step_{k}_{v}", d.Length / ArcadeSfx.Channels, ArcadeSfx.Channels, ArcadeSfx.SampleRate, false);
            c.SetData(d, 0);
            s_stepClips[key] = c;
            return c;
        }

        static AudioClip LoopClip(ArcadeSfx.RunnerLoop l)
        {
            if (s_loopClips.TryGetValue(l, out var c) && c != null) return c;
            float[] d;
            lock (s_lock) s_madeLoops.TryGetValue(l, out d);
            if (d == null) return null;
            c = AudioClip.Create($"Loop_{l}", d.Length / ArcadeSfx.Channels, ArcadeSfx.Channels, ArcadeSfx.SampleRate, false);
            c.SetData(d, 0);
            s_loopClips[l] = c;
            return c;
        }

        // ---- Following the runner ----

        void Start()
        {
            _world = FindAnyObjectByType<MazeWorld>();
            _mover = GetComponent<CardinalMover>();
            _host = new GameObject("RunnerSounds");
            _host.transform.SetParent(transform, false);
        }

        void OnDisable() { foreach (var (_, src) in _loops) if (src != null) src.volume = 0f; }

        void Setup()
        {
            foreach (var (_, src) in _loops) if (src != null) Destroy(src);
            _loops.Clear();
            _steps = null; _phase = _amount = null; _astronaut = null; _fairy = null; _car = null;
            _streamOffset = new[] { 0f };
            _count[0] = _count[1] = int.MinValue;
            if (_avatar == null) return;

            int r = _runner;
            var loops = new List<ArcadeSfx.RunnerLoop>();
            int[] all = { 0, 1, 2, 3, 4, 5 };
            _variants = all;
            void Walker<T>(ArcadeSfx.StepKind kind, System.Func<T, float> phase, System.Func<T, float> amount) where T : Component
            {
                var a = _avatar.GetComponentInChildren<T>(true);
                if (a == null) return;
                _steps = kind;
                _phase = () => a != null ? phase(a) : 0f;
                _amount = () => a != null ? amount(a) : 0f;
            }
            if (r == RunnerLibrary.ZombieIndex) Walker<ZombieAnimator>(ArcadeSfx.StepKind.Drag, a => a.GaitPhase, a => a.GaitAmount);
            else switch (r)
            {
                case 1: Walker<KnightAnimator>(ArcadeSfx.StepKind.Boot, a => a.GaitPhase, a => a.GaitAmount); break;
                case 3: Walker<KnightAnimator>(ArcadeSfx.StepKind.Dress, a => a.GaitPhase, a => a.GaitAmount); break;
                case 6: Walker<KnightAnimator>(ArcadeSfx.StepKind.Cowboy, a => a.GaitPhase, a => a.GaitAmount); break;
                case 8: Walker<KnightAnimator>(ArcadeSfx.StepKind.Cape, a => a.GaitPhase, a => a.GaitAmount); break;   // (dress shoes and a cape)
                case 10: Walker<InmateAnimator>(ArcadeSfx.StepKind.Canvas, a => a.GaitPhase, a => a.GaitAmount); break;
                case 11: Walker<AlienAnimator>(ArcadeSfx.StepKind.Shuffle, a => a.GaitPhase, a => a.GaitAmount); break;
                case 14: Walker<GladiatorAnimator>(ArcadeSfx.StepKind.Sandal, a => a.GaitPhase, a => a.GaitAmount); break;
                case 16: Walker<FootballerAnimator>(ArcadeSfx.StepKind.Studs, a => a.GaitPhase, a => a.GaitAmount); break;
                case 17: Walker<MinotaurAnimator>(ArcadeSfx.StepKind.Hoof, a => a.GaitPhase, a => a.GaitAmount); break;
                case 18:
                    Walker<DragonDanceAnimator>(ArcadeSfx.StepKind.SoftShoe, a => a.GaitPhase, a => a.GaitAmount);
                    _streamOffset = new[] { 0f, 0.9f };   // (the second dancer is 0.9 behind in the cycle: see DragonDanceAnimator)
                    break;
                case 7:
                    _astronaut = _avatar.GetComponentInChildren<AstronautAnimator>(true);
                    if (_astronaut != null) _steps = ArcadeSfx.StepKind.Moon;
                    break;
                case 2: loops.Add(ArcadeSfx.RunnerLoop.Wisp); break;
                case 4: loops.Add(ArcadeSfx.RunnerLoop.Ghost); break;
                case 5: _fairy = _avatar.GetComponentInChildren<FairyAnimator>(true); loops.Add(ArcadeSfx.RunnerLoop.Wings); break;
                case 9:
                    _car = _avatar.GetComponentInChildren<RaceCarAnimator>(true);
                    loops.Add(ArcadeSfx.RunnerLoop.Engine); loops.Add(ArcadeSfx.RunnerLoop.Drift);
                    MakeAhead(ArcadeSfx.StepKind.GearShift, new[] { 0, 1, 2 }, new List<ArcadeSfx.RunnerLoop>());
                    break;
                case 12: loops.Add(ArcadeSfx.RunnerLoop.Tracks); break;
                case 13: loops.Add(ArcadeSfx.RunnerLoop.Boat); break;
                case 15: loops.Add(ArcadeSfx.RunnerLoop.Digger); break;
                case 19: loops.Add(ArcadeSfx.RunnerLoop.Skirt); break;
                // (0, the Classic runner: silent.)
            }
            MakeAhead(_steps, _variants, loops);
            foreach (var l in loops)
            {
                var src = _host.AddComponent<AudioSource>();
                src.playOnAwake = false; src.loop = true; src.spatialBlend = 0f; src.dopplerLevel = 0f; src.volume = 0f;
                src.priority = 64;
                _loops.Add((l, src));
            }
        }

        // ---- Every frame ----

        void Update()
        {
            if (_world == null || _mover == null || _host == null) return;
            var avatar = transform.Find("Avatar");
            if (avatar != _avatar || _world.ShownRunner != _runner)
            {
                _avatar = avatar; _runner = _world.ShownRunner;
                Setup();
            }
            if (_cam == null) _cam = FindAnyObjectByType<ThirdPersonCamera>();

            // Heard only in play: not on the home screen, the leave check or the New Maze window, nor as a Prop Hunt prop.
            bool on = !TitleScreen.Blocking && !ReplayViewer.Active && !_world.MenuOpen && !MultiplayerSession.LocalRunnerHidden
                && _mover.inputEnabled | _mover.IsMoving;
            float level = GameSettings.RunnerVolume / 100f * ZoomLevel();

            UpdateSteps(on, level);
            UpdateLoops(on, level);
        }

        /// <summary>A little softer the further out the camera is (full in first person and close in, about 60% over the whole maze).</summary>
        float ZoomLevel()
        {
            if (ThirdPersonCamera.FirstPerson || _cam == null) return 1f;
            float z = Mathf.Clamp(_cam.Zoom, 0f, 2f);
            return z <= 1f ? Mathf.Lerp(0.95f, 0.8f, z) : Mathf.Lerp(0.8f, 0.6f, z - 1f);
        }

        void UpdateSteps(bool on, float level)
        {
            if (!_steps.HasValue) return;
            if (_astronaut != null)
            {
                // One soft landing per bound: each time the hop count passes a whole number.
                int hop = Mathf.FloorToInt(_astronaut.Hops);
                if (_count[0] == int.MinValue) _count[0] = hop;
                if (hop != _count[0])
                {
                    _count[0] = hop;
                    if (on && _astronaut.GaitAmount > 0.3f) PlayStep(level, 0f, 0);
                }
                return;
            }
            if (_phase == null) return;
            float phase = _phase(), amount = _amount();
            for (int s = 0; s < _streamOffset.Length; s++)
            {
                int k = Mathf.FloorToInt((phase + _streamOffset[s] - Mathf.PI * 0.5f) / Mathf.PI);
                if (_count[s] == int.MinValue) _count[s] = k;
                if (k == _count[s]) continue;
                _count[s] = k;
                // (A foot lands each time the cycle passes pi/2 + k pi; feet alternate, so the steps sit a touch left and right.)
                if (on && amount > 0.35f) PlayStep(level * (s == 0 ? 1f : 0.85f), ((k & 1) == 0 ? -0.12f : 0.12f) + (s == 0 ? 0f : 0.2f), k & 1);
            }
        }

        void PlayStep(float level, float pan, int foot)
        {
            int v;
            do v = _variants[Random.Range(0, _variants.Length)]; while (_variants.Length > 1 && v == _lastVariant);
            // (Hooves: one foot the higher "clip" (even versions), the other the lower "clop" (odd), so they clip-clop.)
            if (_steps == ArcadeSfx.StepKind.Hoof) { v = (v & ~1) | foot; if (v >= ArcadeSfx.StepVariants) v -= 2; }
            _lastVariant = v;
            PlayShot(_steps.Value, v, level, pan);
        }

        void PlayShot(ArcadeSfx.StepKind kind, int v, float level, float pan)
        {
            if (level <= 0.001f) return;
            var clip = StepClip(kind, v);
            if (clip == null) return;
            AudioSource src = null;
            foreach (var p in _stepPool) if (p != null && !p.isPlaying) { src = p; break; }
            if (src == null)
            {
                if (_stepPool.Count >= 6) return;
                src = _host.AddComponent<AudioSource>();
                src.playOnAwake = false; src.spatialBlend = 0f; src.dopplerLevel = 0f; src.priority = 96;
                _stepPool.Add(src);
            }
            src.clip = clip;
            src.volume = level * Random.Range(0.86f, 1f);
            src.pitch = Random.Range(0.95f, 1.05f);
            src.panStereo = pan;
            src.Play();
        }

        // ---- The race car's gears (the owner's design, 2026-12-02) ----
        // Three gears over the momentum bar: 1st from a standing start (red), changing up as it turns yellow (0.95x) and
        // again as it turns green (1.3x). In each gear the revs climb with speed; a change up drops them, lifts the
        // throttle for a moment and plays the gearbox (GearShift); slowing back through a change point drops a gear
        // with a blip of revs. Stopped, it idles.
        static readonly float[] GearFrom = { 0.9f, 0.95f, 1.3f }, GearTo = { 0.95f, 1.3f, 1.6f };
        static readonly float[] RevLow = { 0.8f, 0.92f, 0.98f }, RevHigh = { 1.3f, 1.36f, 1.42f };
        int _gear;
        float _shiftDip;      // 1 just after a change up, easing to 0 (the throttle lifting)
        bool _revSnap;        // the revs move fast (a gear change) until they're there
        bool _wasDriving;

        float EnginePitch(bool moving, bool on, float level)
        {
            if (!moving) { _gear = 0; _wasDriving = false; return 0.62f; }
            float mom = _mover.ShownMomentum;
            if (!_wasDriving)
            {
                // Pulling away: straight into the gear that fits the speed (no run of changes in one frame).
                _wasDriving = true;
                _gear = 0;
                while (_gear < 2 && mom >= GearTo[_gear]) _gear++;
            }
            int gear = _gear;
            while (gear < 2 && mom >= GearTo[gear]) gear++;
            while (gear > 0 && mom < GearFrom[gear] - 0.02f) gear--;   // (a little below the change point, so it doesn't hunt)
            if (gear != _gear)
            {
                _revSnap = true;
                if (gear > _gear)
                {
                    _shiftDip = 1f;
                    if (on) PlayShot(ArcadeSfx.StepKind.GearShift, Random.Range(0, 3), level * 0.9f, 0f);
                }
                _gear = gear;
            }
            float f = Mathf.InverseLerp(GearFrom[_gear], GearTo[_gear], mom);
            return Mathf.Lerp(RevLow[_gear], RevHigh[_gear], f);
        }

        void UpdateLoops(bool on, float level)
        {
            _shiftDip = Mathf.MoveTowards(_shiftDip, 0f, Time.unscaledDeltaTime / 0.22f);
            float dt = Time.unscaledDeltaTime;
            bool moving = _mover.IsMoving;
            float speed = _mover.moveSpeed > 0f ? Mathf.Clamp(_mover.CurrentSpeed / _mover.moveSpeed, 0.5f, 1.8f) : 1f;
            foreach (var (loop, src) in _loops)
            {
                if (src == null) continue;
                float want = 0f, pitch = 1f, fade = 0.35f;
                switch (loop)
                {
                    case ArcadeSfx.RunnerLoop.Wings:
                        // While her wings beat (they stop only once she's landed); slower beats, lower whoosh.
                        want = _fairy != null ? _fairy.WingAmount : 0f;
                        pitch = _fairy != null ? Mathf.Clamp(_fairy.FlapRate / 9f, 0.4f, 1.3f) : 1f;
                        fade = 0.12f;
                        break;
                    case ArcadeSfx.RunnerLoop.Engine:
                        want = (moving ? 1f : 0.55f) * (1f - 0.55f * _shiftDip);   // (idling when still; the throttle lifts for a shift)
                        pitch = EnginePitch(moving, on, level);
                        fade = 0.25f;
                        break;
                    case ArcadeSfx.RunnerLoop.Drift:
                        want = _car != null && moving ? Mathf.Clamp01((Mathf.Abs(_car.DriftAngle) - 4f) / 16f) : 0f;
                        pitch = 0.95f + 0.1f * speed;
                        fade = 0.1f;
                        break;
                    case ArcadeSfx.RunnerLoop.Boat:
                        want = moving ? 1f : 0.4f;                  // (the motor idles when still)
                        pitch = moving ? 0.92f + 0.12f * speed : 0.7f;
                        fade = 0.4f;
                        break;
                    case ArcadeSfx.RunnerLoop.Tracks:
                    case ArcadeSfx.RunnerLoop.Digger:
                        want = moving ? 1f : 0f;
                        pitch = 0.9f + 0.12f * speed;
                        fade = 0.2f;
                        break;
                    default: // Ghost, Wisp, Skirt: while moving
                        want = moving ? 1f : 0f;
                        fade = 0.4f;
                        break;
                }
                if (!on) { want = 0f; fade = 0.12f; }
                float target = want * level;
                src.volume = Mathf.MoveTowards(src.volume, target, dt * Mathf.Max(0.05f, level) / fade);
                bool snap = loop == ArcadeSfx.RunnerLoop.Engine && _revSnap;
                src.pitch = Mathf.MoveTowards(src.pitch, pitch, dt * (snap ? 7f : 1.5f));
                if (snap && Mathf.Abs(src.pitch - pitch) < 0.01f) _revSnap = false;
                if (src.volume > 0.0005f)
                {
                    if (!src.isPlaying)
                    {
                        var clip = LoopClip(loop);
                        if (clip == null) { src.volume = 0f; continue; }
                        src.clip = clip;
                        src.timeSamples = Random.Range(0, clip.samples);   // (start anywhere in the loop)
                        src.Play();
                    }
                }
                else if (src.isPlaying && target <= 0f) src.Stop();
            }
        }
    }
}
