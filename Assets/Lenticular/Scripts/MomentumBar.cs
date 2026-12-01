using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// SPEEDRUN PROTOTYPE (see Speedrun.cs): the momentum ring, in every solo run. A small gauge just
    /// under your runner (bottom centre in first person), where your eyes already are:
    /// - a 270° ring that fills with your speed, its colour running red (slow, a standing start) →
    ///   yellow (normal walking speed, the white tick) → green (fast); dark-backed so it reads over
    ///   anything, and glowing when you're quick;
    /// - perfect-timing BOOSTS above top speed as bright pips around the outside;
    /// - your speed in the middle;
    /// - the timing of your last turn or shift popping up to its right, bold and outlined
    ///   ("PERFECT" / "SHIFT · BOOST +0.3", "EARLY" / "TURN · KEPT 45%").
    /// Drawn as geometry with UI/Default (always in builds). Solo only for now (online and the arcade
    /// come later). (Always on: training's old SPEED METER toggle is gone.)
    /// </summary>
    public class MomentumBar : MonoBehaviour
    {
        // Sizes in UI units (1440 tall).
        const float Radius = 40f, Thick = 9f, Feather = 1.6f;
        const float StartDeg = 225f, SweepDeg = 270f;   // from bottom-left, clockwise round the top to bottom-right
        const float BelowRunner = 1.15f;                // metres "down the screen" from the runner's feet
        const float TimingSeconds = 1.25f;

        static MomentumBar s_instance;
        MazeWorld _world;
        float _shown = Speedrun.BaseSpeed;               // the speed the ring shows (eased)
        float _replayWas;                                // (a replay: the run time last drawn)
        Material _mat;
        GUIStyle _big, _small, _num;
        float _pk; // pixels per UI unit this frame

        public static void Ensure(MazeWorld world)
        {
            if (s_instance != null) { s_instance._world = world; return; }
            var go = new GameObject("Momentum ring (prototype)");
            s_instance = go.AddComponent<MomentumBar>();
            s_instance._world = world;
        }

        void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
            if (_mat != null) Destroy(_mat);
        }

        /// <summary>Red (slow) → yellow (normal, 1.0×) → green (fast).</summary>
        public static Color SpeedColor(float speed)
        {
            var red = new Color(1f, 0.22f, 0.18f);
            var yellow = new Color(1f, 0.84f, 0.15f);
            var green = new Color(0.25f, 1f, 0.4f);
            return speed < 1f
                ? Color.Lerp(red, yellow, Mathf.InverseLerp(Speedrun.BaseSpeed, 1f, speed))
                : Color.Lerp(yellow, green, Mathf.InverseLerp(1f, Speedrun.MaxSpeed, speed));
        }

        // The ring's scale: a standing start (0.9×) a sliver in, top speed (1.6×) full.
        static float FillAt(float speed) => Mathf.Clamp01(Mathf.InverseLerp(Speedrun.BaseSpeed - 0.1f, Speedrun.MaxSpeed, speed));
        static float SpeedAt(float fill) => Mathf.Lerp(Speedrun.BaseSpeed - 0.1f, Speedrun.MaxSpeed, fill);

        void OnGUI()
        {
            if (_world == null || _world.mover == null || _world.goal == null) return;
            // A replay (ReplayViewer): the ring follows the watched runner and shows the run's own momentum
            // and timings, on the run's clock (so slow motion slows the pop-ups too, and scrubbing shows each moment).
            var viewer = ReplayViewer.Instance;
            bool replay = viewer != null && viewer.Replay != null && viewer.Figure != null;
            if (replay) { if (TitleScreen.IsOpen || MazeHud.HiddenForCapture || viewer.Confirming) return; }
            else
            {
                if (!Speedrun.Momentum || TitleScreen.IsOpen || MazeHud.HiddenForCapture || _world.goal.Solved) return;
                if (MultiplayerSession.LocalOutOfPlay || ReplayViewer.Active) return; // (finished, out or watching in a match: gone, like your runner)
            }
            UiScale.Begin();
            InitStyles();
            var anchor = replay ? viewer.Figure : _world.mover.transform;

            // Where: under the runner on screen (scaling with the camera's zoom), or bottom centre in first person.
            Vector2 c;
            var cam = _world.universes.viewCamera != null ? _world.universes.viewCamera : Camera.main;
            if (ThirdPersonCamera.FirstPerson || cam == null) c = new Vector2(UiScale.W / 2f, UiScale.H - 170f);
            else
            {
                var down = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
                if (down.sqrMagnitude < 0.0001f) down = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                var sp = cam.WorldToScreenPoint(anchor.position - down.normalized * BelowRunner);
                if (sp.z <= 0f) return;
                float k = UiScale.H / Screen.height;
                // (In a replay, kept above the viewer's panel.)
                float bottom = replay ? UiScale.H - ReplayViewer.PanelHeight - 70f : UiScale.H - 90f;
                c = new Vector2(Mathf.Clamp(sp.x * k, 120f, UiScale.W - 420f), Mathf.Clamp((Screen.height - sp.y) * k, 220f, bottom));
            }

            bool moving;
            float target, boost;
            Speedrun.Timing lt;
            float age;
            if (replay)
            {
                float rt = viewer.RunTime;
                // (Each turn or shift's pop-up and speed change show at its press: the moment it was timed.)
                moving = viewer.Replay.MovingAt(rt);
                viewer.Replay.ShownMomentumAt(rt, out float rs, out float rb);
                target = moving ? rs : Speedrun.BaseSpeed;
                boost = moving ? rb : 0f;
                // Eased on the run's clock; a jump (scrub, rewind) shows that moment's speed at once.
                float drt = Mathf.Abs(rt - _replayWas);
                _shown = drt > 0.3f ? target : Mathf.MoveTowards(_shown, target, drt * 4f);
                _replayWas = rt;
                lt = default;
                age = 99f;
                if (viewer.Replay.LastTimingAt(rt, out var m))
                {
                    lt = new Speedrun.Timing { what = m.what, offset = m.offset, keep = m.keep, boost = m.boost, early = m.early };
                    age = rt - m.at;
                }
            }
            else
            {
                moving = _world.mover.IsMoving || _world.mover.Holding;   // (at a wall in the late window it still holds its speed)
                target = moving ? _world.mover.ShownMomentum : Speedrun.BaseSpeed;   // (smooth momentum: rising through each step)
                _shown = Mathf.MoveTowards(_shown, target, Time.unscaledDeltaTime * 4f);
                boost = moving ? Speedrun.Boost : 0f;
                lt = Speedrun.LastTiming;
                age = Time.unscaledTime - lt.at;
            }
            float a = moving ? 1f : 0.55f; // (standing still: faded)
            float fill = FillAt(Mathf.Min(_shown, Speedrun.MaxSpeed));
            var now = SpeedColor(Mathf.Min(_shown, Speedrun.MaxSpeed));

            if (Event.current.type == EventType.Repaint && BeginGL())
            {
                // Glow when quick (and brighter with a boost), a dark backing, the track, then the fill.
                float quick = Mathf.InverseLerp(1.2f, Speedrun.MaxSpeed, _shown);
                float glow = Mathf.Max(quick * 0.35f, boost > 0f ? 0.45f + 0.15f * Mathf.Sin(Time.unscaledTime * 10f) : 0f) * a;
                if (glow > 0.01f) Arc(c, Radius, Thick + 14f, 0f, 1f, WithA(now, glow * 0.45f), WithA(now, glow * 0.45f), 9f, true);
                Arc(c, Radius, Thick + 5f, 0f, 1f, new Color(0f, 0f, 0f, 0.6f * a), new Color(0f, 0f, 0f, 0.6f * a), Feather + 1.5f, true);
                Arc(c, Radius, Thick, 0f, 1f, new Color(0.16f, 0.16f, 0.2f, 0.9f * a), new Color(0.16f, 0.16f, 0.2f, 0.9f * a), Feather, true);
                if (fill > 0.001f) Arc(c, Radius, Thick, 0f, fill, Color.white, Color.white, Feather, false, a); // (vertex colours: the speed gradient)
                // The normal-speed tick (1.0×).
                float tick = FillAt(1f);
                Tick(c, Radius, Thick + 7f, tick, new Color(1f, 1f, 1f, 0.85f * a));
                // BOOST pips round the outside: one per stacked perfect.
                if (boost > 0f)
                {
                    int max = Mathf.RoundToInt(Speedrun.BoostCap / Speedrun.PerfectBonus), pips = Mathf.RoundToInt(boost / Speedrun.PerfectBonus);
                    float slot = 1f / max, gap = 0.18f * slot;
                    var pip = new Color(0.45f, 1f, 0.95f); // (cyan-mint: stands apart from the green fill)
                    for (int i = 0; i < pips; i++)
                    {
                        Arc(c, Radius + Thick / 2f + 9f, 10f, i * slot + gap / 2f, (i + 1) * slot - gap / 2f, new Color(0f, 0f, 0f, 0.7f), new Color(0f, 0f, 0f, 0.7f), 2f, true);
                        Arc(c, Radius + Thick / 2f + 9f, 6f, i * slot + gap / 2f, (i + 1) * slot - gap / 2f, pip, pip, 1.2f, true);
                    }
                }
                GL.PopMatrix();
            }

            // The speed in the middle.
            Outlined(new Rect(c.x - 40f, c.y - 16f, 80f, 32f), $"{_shown:0.0}", _num, WithA(Color.Lerp(now, Color.white, 0.25f), a), 1.5f, a);

            // The last turn or shift's timing, popping up to the right of the ring.
            if (lt.what != null && age >= 0f && age < TimingSeconds)
            {
                float fade = Mathf.Clamp01((TimingSeconds - age) / 0.3f);
                float pop = age < 0.14f ? Mathf.Lerp(1.45f, 1f, age / 0.14f) : 1f;      // pops in big, settles
                float slide = Mathf.Lerp(-14f, 0f, Mathf.Clamp01(age / 0.12f));
                bool perfect = lt.keep >= 0.999f;
                string head = perfect ? Loc.T("PERFECT") : lt.early ? Loc.T("EARLY") : Loc.T("LATE");
                string what = Loc.T(lt.what); // (TURN, U-TURN or SHIFT: kept in English by the momentum rules)
                string sub = lt.boost > 0f ? Loc.F($"{what}  ·  BOOST +{lt.boost:0.0}×") : perfect ? $"{what}  ·  +{Speedrun.PerfectBonus:0.0}×" : Loc.F($"{what}  ·  KEPT {Mathf.RoundToInt(lt.keep * 100f)}%");
                var col = lt.boost > 0f ? new Color(0.55f, 1f, 0.65f) : perfect ? new Color(1f, 0.86f, 0.25f) : SpeedColor(Mathf.Lerp(Speedrun.BaseSpeed, 1f, lt.keep));
                float x = c.x + Radius + Thick + 18f + slide;
                var headRect = new Rect(x, c.y - 30f, 360f, 36f);
                var old = GUI.matrix;
                GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), new Vector2(x, c.y - 12f));
                Outlined(headRect, head, _big, WithA(col, fade), 2.2f, fade);
                GUI.matrix = old;
                Outlined(new Rect(x + 2f, c.y + 6f, 360f, 26f), sub, _small, WithA(Color.Lerp(col, Color.white, 0.35f), fade), 1.6f, fade);
            }
        }

        void InitStyles()
        {
            if (_big != null) return;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            _num = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            UiLook.Face(_big); UiLook.Face(_small); UiLook.Face(_num); // (drawn with GUI.Label directly: the real bold font)
        }

        /// <summary>Text with a dark outline, so it reads over any floor or moving object.</summary>
        static void Outlined(Rect r, string text, GUIStyle s, Color c, float w, float alpha)
        {
            var keep = s.normal.textColor;
            s.normal.textColor = new Color(0f, 0f, 0f, 0.85f * alpha);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f;
                GUI.Label(new Rect(r.x + Mathf.Cos(ang) * w, r.y + Mathf.Sin(ang) * w, r.width, r.height), text, s);
            }
            s.normal.textColor = c;
            GUI.Label(r, text, s);
            s.normal.textColor = keep;
        }

        static Color WithA(Color c, float a) { c.a = a; return c; }

        // ---------------- The ring (GL geometry, in UI units) ----------------

        bool BeginGL()
        {
            if (_mat == null)
            {
                var sh = Shader.Find("UI/Default");
                if (sh == null) return false;
                _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            _mat.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f); // (pixels, y down, like the GUI)
            GL.MultMatrix(GUI.matrix);                              // (then UI units, like everything else here)
            return true;
        }

        static Vector2 At(Vector2 c, float r, float t)
        {
            float deg = StartDeg - t * SweepDeg; // clockwise on screen (y is down)
            float rad = deg * Mathf.Deg2Rad;
            return new Vector2(c.x + Mathf.Cos(rad) * r, c.y - Mathf.Sin(rad) * r);
        }

        /// <summary>
        /// A soft-edged arc from t0 to t1 (0..1 of the sweep). With <paramref name="plain"/> it's one
        /// colour (from → to); otherwise each point takes the speed colour of where it sits on the scale.
        /// </summary>
        static void Arc(Vector2 c, float r, float thick, float t0, float t1, Color from, Color to, float feather, bool plain, float alpha = 1f)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt((t1 - t0) * 72f));
            float ri = r - thick / 2f, ro = r + thick / 2f;
            GL.Begin(GL.QUADS);
            for (int i = 0; i < steps; i++)
            {
                float a0 = Mathf.Lerp(t0, t1, i / (float)steps), a1 = Mathf.Lerp(t0, t1, (i + 1) / (float)steps);
                Color c0 = plain ? Color.Lerp(from, to, i / (float)steps) : WithA(SpeedColor(SpeedAt(a0)), alpha);
                Color c1 = plain ? Color.Lerp(from, to, (i + 1) / (float)steps) : WithA(SpeedColor(SpeedAt(a1)), alpha);
                // Solid band.
                Quad(At(c, ri, a0), At(c, ro, a0), At(c, ro, a1), At(c, ri, a1), c0, c0, c1, c1);
                // Soft edges (fading out) inside and outside.
                Quad(At(c, ro, a0), At(c, ro + feather, a0), At(c, ro + feather, a1), At(c, ro, a1), c0, WithA(c0, 0f), WithA(c1, 0f), c1);
                Quad(At(c, ri - feather, a0), At(c, ri, a0), At(c, ri, a1), At(c, ri - feather, a1), WithA(c0, 0f), c0, c1, WithA(c1, 0f));
            }
            GL.End();
        }

        static void Tick(Vector2 c, float r, float len, float t, Color col)
        {
            var dir = (At(c, r + 1f, t) - At(c, r, t)).normalized;
            var side = new Vector2(-dir.y, dir.x) * 1.4f;
            var p0 = At(c, r - len / 2f, t); var p1 = At(c, r + len / 2f, t);
            GL.Begin(GL.QUADS);
            Quad(p0 - side, p1 - side, p1 + side, p0 + side, col, col, col, col);
            GL.End();
        }

        static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            GL.Color(ca); GL.Vertex3(a.x, a.y, 0f);
            GL.Color(cb); GL.Vertex3(b.x, b.y, 0f);
            GL.Color(cc); GL.Vertex3(c.x, c.y, 0f);
            GL.Color(cd); GL.Vertex3(d.x, d.y, 0f);
        }
    }
}
