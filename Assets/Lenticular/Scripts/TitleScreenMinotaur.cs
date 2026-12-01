using System;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The Minotaur's and Prop Hunt's overlays (Multiplayer Arcade): the HUD under
    /// the compass (role, threads or guesses, what the Action button does where you stand), the
    /// player list and the results. Also a shared results panel with shared places.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color MinoRed = new Color(1f, 0.45f, 0.35f), MinoGold = new Color(1f, 0.82f, 0.3f);
        static readonly Color PropTeal = new Color(0.45f, 0.95f, 0.85f);

        // ---------------- The Minotaur ----------------

        void DrawMinotaurHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            var me = s.LocalPlayer;
            int oldSize = _seedInfo.fontSize;
            bool mino = s.LocalIsMinotaur;
            float t = s.RaceTime;

            // The roar: the Minotaur is shifting into your dimension.
            if (s.RaceStarted && !mino && me != null && me.cagedAt < 0f && me.escapedAt < 0f && s.MinoShiftingTo == s.LocalPlayer.dimension && s.MinoShiftingTo >= 0)
                Banner(Loc.T("A ROAR!  THE MINOTAUR IS COMING INTO THIS DIMENSION"), new Color(0.55f + 0.3f * GameSettings.Blink(10f), 0.08f, 0.05f, 0.9f));
            else if (mino && s.MinoShiftingTo >= 0)
                Banner(Loc.F($"SHIFTING TO DIMENSION {s.MinoShiftingTo + 1}…  {Mathf.CeilToInt(MultiplayerSession.MinoShiftTime * (1f - s.MinoShiftProgress))}"), new Color(0.35f, 0.1f, 0.06f, 0.88f));
            else if (!mino && me != null && me.cagedAt < 0f && me.escapedAt < 0f && s.MinoHuntShowing)
                Banner(Loc.T("THE MINOTAUR SMELLED YOU  ·  IT CAN SEE WHERE YOU ARE"), new Color(0.55f + 0.3f * GameSettings.Blink(8f), 0.08f, 0.05f, 0.9f));
            else if (mino && s.MinoHuntShowing)
                Banner(Loc.T("HUNT ROAR  ·  EVERY RUNNER IS ON YOUR MAP"), new Color(0.35f, 0.1f, 0.06f, 0.88f));
            else if (s.RaceStarted && !s.MinoAwake)
                Banner(mino ? Loc.F($"YOU WAKE IN {Mathf.CeilToInt(s.MinoWakeIn)}  ·  LET THEM RUN") : Loc.F($"THE MINOTAUR WAKES IN {Mathf.CeilToInt(s.MinoWakeIn)}  ·  RUN!"), new Color(0f, 0f, 0f, 0.7f));

            // Three lines: who you are (or CAGED / your threads), what to do now, and the clock.
            var r = new Rect((UiScale.W - 760f) / 2f, 158f, 760f, 88f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            _seedInfo.fontSize = 22;
            string head;
            if (mino) { _seedInfo.normal.textColor = MinoRed; head = Loc.F($"YOU'RE THE MINOTAUR  ·  {s.MinoCagedCount} CAGED  ·  {s.MinoEscapedCount} ESCAPED"); }
            else if (me != null && me.cagedAt >= 0f) { _seedInfo.normal.textColor = MinoRed; head = Loc.T("CAGED"); }
            else { _seedInfo.normal.textColor = MinoGold; head = Loc.F($"THREADS  {s.MyThreads} / {MultiplayerSession.MinoThreadsToEscape}"); }
            TextFit.Label(new Rect(r.x, r.y + 4f, r.width, 30f), head, _seedInfo);
            _seedInfo.fontSize = 16;
            _seedInfo.normal.textColor = Color.white;
            string act = KeyBindings.Hint(GameAction.Action);
            string sub = mino ? (s.MinoBreakReadyIn > 0f ? Loc.F($"Charge in {Mathf.CeilToInt(s.MinoBreakReadyIn)} s") : Loc.F($"Charge: tap {act} at a wall"))
                    + "   ·   " + (s.MinoHuntReadyIn > 0f ? Loc.F($"Hunt roar in {Mathf.CeilToInt(s.MinoHuntReadyIn)} s") : Loc.F($"Hunt roar: hold {act}"))
                : me != null && me.cagedAt >= 0f ? (s.MinoCageWaitLeft(me) > 0f ? Loc.F($"You can be freed in {Mathf.CeilToInt(s.MinoCageWaitLeft(me))} s") : Loc.T("You can be freed now: a runner needs to pull a lever"))
                : (s.MyThreads >= MultiplayerSession.MinoThreadsToEscape ? Loc.F($"Find this dimension's door and hold {act} for {MultiplayerSession.MinoDoorHold:0} s")
                    : Loc.T("Your next thread is on your map"))
                    + (s.MinoShiftBlockLeft > 0f ? "   ·   " + Loc.F($"shift in {Mathf.CeilToInt(s.MinoShiftBlockLeft)} s") : "");
            string clock = Loc.F($"Ends in {Clock(s.MinoTimeLeft)}");
            FitLine(new Rect(r.x + 10f, r.y + 34f, r.width - 20f, 26f), sub, _seedInfo, 17);
            _seedInfo.normal.textColor = new Color(0.78f, 0.78f, 0.8f);
            FitLine(new Rect(r.x + 10f, r.y + 60f, r.width - 20f, 24f), clock, _seedInfo, 15);

            DrawCageTimers();
            DrawActionPrompt(s.MinoActionHint);
            // Holding the Action button at a lever or door: a bar filling under the prompt.
            float hold = s.MinoHoldProgress;
            if (hold >= 0f)
            {
                var bar = new Rect((UiScale.W - 520f) / 2f, UiScale.H * 0.62f + 50f, 520f, 18f);
                UiLook.Chip(bar, new Color(0f, 0f, 0f, 0.65f), 9f);
                if (hold > 0f) UiLook.Chip(new Rect(bar.x, bar.y, Mathf.Max(18f, bar.width * hold), bar.height), s.MinoHoldingDoor ? MinoGold : new Color(0.55f, 1f, 0.6f), 9f);
            }
            DrawArcadeFeed(r, s);
            _seedInfo.fontSize = oldSize;
            DrawOutBar(Loc.T("YOU ESCAPED THE LABYRINTH!"));
        }

        /// <summary>One line of text at up to maxSize, smaller only if it must be to fit the box's width (never wrapped).</summary>
        void FitLine(Rect r, string text, GUIStyle style, int maxSize, int minSize = 13)
        {
            int oldSize = style.fontSize;
            bool oldWrap = style.wordWrap;
            style.wordWrap = false;
            style.fontSize = maxSize;
            var content = new GUIContent(text);
            while (style.fontSize > minSize && style.CalcSize(content).x > r.width) style.fontSize--;
            TextFit.Label(r, content, style);
            style.fontSize = oldSize;
            style.wordWrap = oldWrap;
        }

        /// <summary>
        /// Over each caged runner's head, a ring that fills clockwise from the top over the 30 s
        /// wait. The whole filled part is one colour: red, turning yellow from a third full to two
        /// thirds, then green by full. Full, its middle turns the same green with an open padlock: a
        /// lever can free them now. Caged for good: a dark ring and a closed padlock.
        /// </summary>
        void DrawCageTimers()
        {
            var s = Session;
            var cam = world.universes.viewCamera;
            if (cam == null || (world.hud != null && world.hud.FullMapOpen)) return;
            const float size = 88f;
            foreach (var p in s.Players)
            {
                if (p.cagedAt < 0f || p.left) continue;
                var sp = cam.WorldToScreenPoint(s.MinoCageTagPoint(p));
                if (sp.z <= 0f) continue;
                var at = UiScale.FromScreen(sp);
                var r = new Rect(at.x - size / 2f, at.y - size, size, size);
                float fill = Mathf.Clamp01(1f - s.MinoCageWaitLeft(p) / s.MinoCageWaitOf(p));
                GUI.DrawTexture(r, CageRing(p.id, fill));
                if (fill >= 1f)
                {
                    float l = size * 0.66f; // (big enough to read at a glance)
                    GUI.DrawTexture(new Rect(r.center.x - l / 2f, r.center.y - l / 2f, l, l), Padlock(open: true));
                }
            }
        }

        // The rings (one per caged player, redrawn as they fill) and the two padlocks.
        readonly System.Collections.Generic.Dictionary<ulong, (Texture2D tex, int step)> _cageRings = new System.Collections.Generic.Dictionary<ulong, (Texture2D, int)>();
        Texture2D _lockOpen, _lockShut;
        const int RingPx = 96, RingSteps = 240; // (a new picture every 1/240th of the wait: 0.125 s)

        static readonly Color RingRed = new Color(0.95f, 0.18f, 0.12f), RingYellow = new Color(1f, 0.84f, 0.15f), RingGreen = new Color(0.28f, 0.85f, 0.32f);

        /// <summary>A caged player's ring at this fill (0..1), or -1 for caged for good.</summary>
        Texture2D CageRing(ulong id, float fill)
        {
            int step = fill < 0f ? -1 : Mathf.RoundToInt(fill * RingSteps);
            if (_cageRings.TryGetValue(id, out var have) && have.step == step && have.tex != null) return have.tex;
            var tex = have.tex;
            if (tex == null) tex = new Texture2D(RingPx, RingPx, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "CageRing" };
            float shown = step < 0 ? 0f : step / (float)RingSteps;
            bool full = step >= RingSteps;
            // Red to a third full, red to yellow by two thirds, yellow to green by full.
            Color fillCol = shown < 1f / 3f ? RingRed : shown < 2f / 3f ? Color.Lerp(RingRed, RingYellow, (shown - 1f / 3f) * 3f) : Color.Lerp(RingYellow, RingGreen, (shown - 2f / 3f) * 3f);
            var px = new Color32[RingPx * RingPx];
            float c = (RingPx - 1) / 2f, outer = RingPx / 2f - 1f, inner = outer * 0.72f;
            for (int y = 0; y < RingPx; y++)
            for (int x = 0; x < RingPx; x++)
            {
                float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy);
                Color col = Color.clear;
                if (d <= outer + 0.5f)
                {
                    // Edge softening: half a pixel either side of the ring's edges.
                    float a = Mathf.Clamp01(outer + 0.5f - d);
                    if (d >= inner - 0.5f)
                    {
                        // The ring: the angle clockwise from 12 o'clock (texture rows go upward).
                        float turn = Mathf.Repeat(Mathf.Atan2(dx, dy) / (2f * Mathf.PI), 1f);
                        Color ringCol = step < 0 ? new Color(0.35f, 0.08f, 0.06f)
                            : turn <= shown || full ? fillCol
                            : new Color(0.12f, 0.12f, 0.14f);
                        float inA = Mathf.Clamp01(d - (inner - 0.5f));
                        // Inside the inner edge, blend into the middle's colour.
                        Color mid = full ? RingGreen : new Color(0f, 0f, 0f, 0.55f);
                        col = Color.Lerp(mid, ringCol, inA);
                        col.a = (inA * 1f + (1f - inA) * mid.a) * a;
                        if (inA >= 1f) col.a = a * (turn <= shown || full || step < 0 ? 1f : 0.8f);
                    }
                    else
                    {
                        col = full ? RingGreen : new Color(0f, 0f, 0f, 0.55f); // (full: the middle matches the ring)
                        col.a *= a;
                    }
                }
                px[(RingPx - 1 - y) * RingPx + x] = col; // (row 0 of a texture is its bottom; flip so +y is up)
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            _cageRings[id] = (tex, step);
            return tex;
        }

        /// <summary>A grey padlock: open (shackle lifted and spun round, swung out to the side) or shut.</summary>
        Texture2D Padlock(bool open)
        {
            ref Texture2D t = ref open ? ref _lockOpen : ref _lockShut;
            if (t != null) return t;
            const int n = 64;
            t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = open ? "LockOpen" : "LockShut" };
            var px = new Color32[n * n];
            var grey = new Color(0.42f, 0.43f, 0.46f); // (dark enough to stand out on the green)
            var edge = new Color(0.12f, 0.12f, 0.14f);
            // Measured from the top-left, in pixels. Shut: the shackle stands over the body, both legs in.
            // Open: the shackle is lifted and spun round on its one leg left in the body, so its arch
            // and free leg swing out past the body's right side.
            const float sOut = 12f, sIn = 7.5f, legMid = (sOut + sIn) / 2f;   // the shackle's radii; a leg's centre from the arch's centre
            float bodyX0 = open ? 5f : 14f, bodyX1 = bodyX0 + 36f, bodyY0 = 30f, bodyY1 = 58f;   // the body
            float bodyMid = (bodyX0 + bodyX1) / 2f;
            float sx = open ? bodyMid + 2f * legMid : bodyMid, sy = open ? 20f : 30f;           // the arch's centre
            float legBottom = bodyY0 + 2f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                bool body = fx >= bodyX0 && fx <= bodyX1 && fy >= bodyY0 && fy <= bodyY1;
                bool bodyEdge = body && (fx < bodyX0 + 3f || fx > bodyX1 - 3f || fy < bodyY0 + 3f || fy > bodyY1 - 3f);
                // The shackle: an arch over the top, then its legs.
                float dx = fx - sx, dy = fy - sy, d = Mathf.Sqrt(dx * dx + dy * dy);
                bool arch = fy <= sy && d <= sOut && d >= sIn;
                bool leftLeg = fx >= sx - sOut && fx <= sx - sIn && fy >= sy && fy <= legBottom;               // (open: the one still in the body)
                bool rightLeg = fx >= sx + sIn && fx <= sx + sOut && fy >= sy && fy <= (open ? sy + 7f : legBottom); // (open: hanging free, outside)
                bool shackle = arch || leftLeg || rightLeg;
                // The keyhole: a dot over a short slot.
                float kx = fx - bodyMid, ky = fy - 41f;
                bool keyhole = (kx * kx + ky * ky <= 16f) || (Mathf.Abs(kx) <= 1.6f && fy >= 41f && fy <= 50f);
                Color col = Color.clear;
                if (shackle) col = grey * 0.92f;
                if (body) col = keyhole ? edge : bodyEdge ? grey * 0.8f : grey;
                if (col.a > 0f) col.a = 1f;
                px[(n - 1 - y) * n + x] = col;
            }
            t.SetPixels32(px);
            t.Apply(false);
            return t;
        }

        /// <summary>A bar under the compass (warnings and countdowns).</summary>
        void Banner(string text, Color fill)
        {
            var w = new Rect((UiScale.W - 760f) / 2f, 112f, 760f, 38f);
            Fill(w, fill);
            int old = _seedInfo.fontSize;
            _seedInfo.fontSize = 20;
            _seedInfo.normal.textColor = Color.white;
            while (_seedInfo.fontSize > 12 && _seedInfo.CalcSize(new GUIContent(text)).x > w.width - 20f) _seedInfo.fontSize--;
            TextFit.Label(w, text, _seedInfo);
            _seedInfo.fontSize = old;
        }

        /// <summary>What the Action button does where you stand, low in the middle of the screen.</summary>
        void DrawActionPrompt(string hint)
        {
            if (string.IsNullOrEmpty(hint)) return;
            var r = new Rect((UiScale.W - 700f) / 2f, UiScale.H * 0.62f, 700f, 40f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.6f));
            int old = _seedInfo.fontSize;
            _seedInfo.fontSize = 19;
            _seedInfo.normal.textColor = MinoGold;
            TextFit.Label(r, hint, _seedInfo);
            _seedInfo.fontSize = old;
        }

        void DrawMinotaurList()
        {
            var s = Session;
            DrawRoleList(Loc.T("THE MINOTAUR"), p =>
                p.left ? (Loc.T("left"), Grey) : p == s.Minotaur ? (Loc.T("MINOTAUR"), MinoRed) : p.escapedAt >= 0f ? (Loc.T("escaped"), MinoGold)
                : p.cagedAt >= 0f ? (Loc.T("caged"), MinoRed) : p.isLocal ? ($"{p.threads} / {MultiplayerSession.MinoThreadsToEscape}", MinoGold) : ("", Grey));
        }

        void DrawMinotaurResults()
        {
            var s = Session;
            var me = s.LocalPlayer;
            int escaped = s.MinoEscapedCount;
            string head = escaped == 0 ? Loc.T("THE MINOTAUR WINS!") : escaped == 1 ? Loc.T("ONE RUNNER ESCAPED!") : Loc.F($"{escaped} RUNNERS ESCAPED!");
            string mine = me == null ? "" : s.LocalIsMinotaur ? Loc.F($"You caught {s.MinoCagedCount} and let {escaped} get away.")
                : me.escapedAt >= 0f ? Loc.F($"You escaped at {Clock(me.escapedAt)}!") : me.cagedAt >= 0f ? Loc.F($"Caged, with {me.threads} of {MultiplayerSession.MinoThreadsToEscape} threads.") : Loc.F($"Still in the Labyrinth, with {me.threads} of {MultiplayerSession.MinoThreadsToEscape} threads.");
            DrawPlacedResults(head, MinoRed, mine, Loc.T("RESULT"), p =>
                p.left ? (Loc.T("left the game"), Grey) : p == s.Minotaur ? (Loc.T("the Minotaur"), MinoRed)
                : p.escapedAt >= 0f ? (p.rescues > 0 ? Loc.F($"escaped at {Clock(p.escapedAt)}  ·  freed {p.rescues} (-{p.rescues * (int)MultiplayerSession.MinoRescueCredit} s)") : Loc.F($"escaped at {Clock(p.escapedAt)}"), MinoGold)
                : ((p.cagedAt >= 0f ? Loc.T("caged") : Loc.T("still free")) + "  ·  " + Loc.F($"{p.threads} threads") + (p.rescues > 0 ? "  ·  " + Loc.F($"freed {p.rescues}") : ""), Color.white));
        }

        // ---------------- Prop Hunt ----------------

        void DrawPropHuntHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            var me = s.LocalPlayer;
            int oldSize = _seedInfo.fontSize;
            bool seeker = s.LocalIsSeeker;

            // Seekers can't see while the hiders hide.
            if (s.RaceStarted && seeker && s.PropHiding)
            {
                Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0f, 0f, 0f, 0.96f));
                _countdownStyle.fontSize = 70;
                _countdownStyle.normal.textColor = PropTeal;
                TextFit.Label(new Rect(0, UiScale.H * 0.35f, UiScale.W, 120f), Loc.T("THE HIDERS ARE HIDING"), _countdownStyle);
                _countdownStyle.fontSize = 120;
                _countdownStyle.normal.textColor = Color.white;
                TextFit.Label(new Rect(0, UiScale.H * 0.35f + 110f, UiScale.W, 160f), Mathf.CeilToInt(s.PropHideLeft).ToString(), _countdownStyle);
            }
            else if (s.RaceStarted && !seeker && s.PropHiding)
                Banner(Loc.F($"HIDE!  THE SEEKERS COME IN {Mathf.CeilToInt(s.PropHideLeft)}"), new Color(0.05f, 0.3f, 0.28f, 0.9f));
            else if (s.RaceStarted && !seeker && s.PropMyGlow > 0f)
                Banner(Loc.T("YOU'RE GLOWING!  SHIFT DIMENSIONS TO HIDE AGAIN"), new Color(0.45f + 0.25f * GameSettings.Blink(6f), 0.35f, 0.05f, 0.9f));
            else if (s.RaceStarted && !seeker && s.PropGlowIn <= 8f)
                Banner(Loc.F($"YOU'LL START TO GLOW IN {Mathf.CeilToInt(s.PropGlowIn)}  ·  SHIFT TO STAY HIDDEN"), new Color(0.3f, 0.25f, 0.06f, 0.88f));
            else if (seeker && s.PropFrozen)
                Banner(Loc.T("JUST A PROP!  FROZEN…"), new Color(0.4f, 0.12f, 0.08f, 0.9f));


            var r = new Rect((UiScale.W - 620f) / 2f, 158f, 620f, 64f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            _seedInfo.fontSize = 22;
            _seedInfo.normal.textColor = seeker ? MinoRed : PropTeal;
            TextFit.Label(new Rect(r.x, r.y + 4f, r.width, 30f), seeker
                ? (s.PropHidersLeft == 1 ? Loc.F($"SEEKER  ·  {s.PropHidersLeft} HIDER LEFT") : Loc.F($"SEEKER  ·  {s.PropHidersLeft} HIDERS LEFT"))
                : (s.PropHidersLeft == 1 ? Loc.F($"HIDING  ·  {s.PropHidersLeft} HIDER LEFT") : Loc.F($"HIDING  ·  {s.PropHidersLeft} HIDERS LEFT")), _seedInfo);
            _seedInfo.fontSize = 16;
            _seedInfo.normal.textColor = Color.white;
            string sub = seeker
                ? Loc.F($"Wrong guesses {s.PropWrongGuesses} (2 s freeze each)")
                : (s.PropShiftLockLeft > 0f ? Loc.F($"Can shift in {Mathf.CeilToInt(s.PropShiftLockLeft)} s") : Loc.T("Can shift")) + "  ·  " + (s.PropMyGlow > 0f ? Loc.T("glowing!") : Loc.F($"glow in {Mathf.CeilToInt(s.PropGlowIn)} s"));
            TextFit.Label(new Rect(r.x, r.y + 34f, r.width, 24f), Loc.F($"{sub}  ·  {Clock(s.PropTimeLeft)} left"), _seedInfo);

            // Hiders: disguise changes left, a small banner just under the panel (gone once they're used up).
            var feedFrom = r;
            if (s.RaceStarted && !seeker && s.PropRerollsLeft > 0)
            {
                string text = Loc.F($"Prop Changes Remaining: {s.PropRerollsLeft}  ({KeyBindings.Hint(GameAction.Action)})");
                var pr = new Rect((UiScale.W - 420f) / 2f, r.yMax + 6f, 420f, 30f);
                Fill(pr, new Color(0.03f, 0.22f, 0.2f, 0.82f));
                _seedInfo.normal.textColor = Color.white;
                FitLine(pr, text, _seedInfo, 17);
                feedFrom = new Rect(r.x, r.y, r.width, pr.yMax - r.y);
            }

            DrawActionPrompt(s.PropActionHint);
            DrawArcadeFeed(feedFrom, s);
            _seedInfo.fontSize = oldSize;
        }

        void DrawPropHuntList()
        {
            var s = Session;
            var me = s.LocalPlayer;
            bool seeing = me != null && !me.seeker;   // (hiders see who else is hiding; seekers only know the seekers)
            DrawRoleList(Loc.T("PROP HUNT"), p =>
                p.left ? (Loc.T("left"), Grey) : p.seeker ? (p.foundAt >= 0f ? Loc.T("found") : Loc.T("SEEKER"), MinoRed) : p.isLocal || seeing ? (Loc.T("hiding"), PropTeal) : ("?", Grey));
        }

        void DrawPropHuntResults()
        {
            var s = Session;
            var me = s.LocalPlayer;
            int left = s.PropHidersLeft;
            string head = left == 0 ? Loc.T("THE SEEKERS FOUND EVERYONE!") : left == 1 ? Loc.T("ONE HIDER WAS NEVER FOUND!") : Loc.F($"{left} HIDERS WERE NEVER FOUND!");
            string mine = me == null ? "" : !me.seeker ? Loc.T("Nobody found you!")
                : Loc.F($"Your score time: {ScoreClock(s.PropScore(me))}  ·  {PropScoreParts(s, me)}");
            DrawPlacedResults(head, PropTeal, mine, Loc.T("SCORE TIME"), p =>
                p.left ? (Loc.T("left the game"), Grey) : !p.seeker ? (Loc.T("NEVER FOUND"), PropTeal)
                : ($"{ScoreClock(s.PropScore(p))}  ·  {PropScoreParts(s, p)}", Color.white));
        }

        /// <summary>What a seeker's score time is made of: how long they hid (or the match clock), and their finds and wrong guesses.</summary>
        static string PropScoreParts(MultiplayerSession s, RacePlayer p)
        {
            string from = p.foundAt >= 0f ? Loc.F($"hid {Clock(Mathf.Max(0f, p.foundAt - MultiplayerSession.PropHideTime))}") : Loc.T("first seeker");
            string finds = p.finds > 0 ? "  ·  " + Loc.F($"{p.finds} found +{Clock(p.finds * MultiplayerSession.PropFindCredit)}") : "";
            string wrong = p.wrongCounted > 0 ? "  ·  " + Loc.F($"{p.wrongCounted} wrong −{p.wrongCounted * MultiplayerSession.PropWrongCost:0} s") : "";
            return from + finds + wrong;
        }

        // ---------------- Shared ----------------

        /// <summary>Left side: everyone with a short status each.</summary>
        void DrawRoleList(string title, Func<RacePlayer, (string text, Color colour)> status)
        {
            var s = Session;
            var list = s.Players;
            const float w = 300f, rowH = 30f;
            var box = new Rect(14f, UiScale.H * 0.42f, w, 36f + list.Count * rowH);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.55f));
            TextFit.Label(new Rect(box.x, box.y + 4f, box.width, 26f), title, _colHeader);
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                var r = new Rect(box.x + 10f, box.y + 34f + i * rowH, box.width - 20f, rowH);
                var (text, colour) = status(p);
                Dot(new Rect(r.x, r.center.y - 6f, 12f, 12f), p.left ? new Color(p.color.r, p.color.g, p.color.b, 0.35f) : p.color);
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : p.isLocal ? Gold : Color.white;
                int old = _rowLabel.fontSize;
                _rowLabel.fontSize = 15;
                float statusW = TextFit.Wide(90f, text, _rowLabel, 6f, r.width * 0.45f);   // (the status column: as wide as its words in the language in use)
                NameWithRibbon(new Rect(r.x + 20f, r.y, r.width - 20f - statusW, r.height), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleRight;
                _rowLabel.normal.textColor = colour;
                TextFit.Label(new Rect(r.xMax - statusW, r.y, statusW, r.height), text, _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                _rowLabel.fontSize = old;
                RaceVoiceIcon(box, r, p);
            }
            _rowLabel.normal.textColor = Color.white;
        }

        /// <summary>A results panel: the headline, your line, then everyone in order (tied players share a place).</summary>
        void DrawPlacedResults(string head, Color edge, string mine, string column, Func<RacePlayer, (string text, Color colour)> result)
        {
            var s = Session;
            var list = s.Standings();
            const float w = 900f, rowH = 46f;
            float h = 170f + list.Count * rowH + 110f;
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, panel.width + 6f, panel.height + 6f), new Color(edge.r, edge.g, edge.b, 0.85f));
            UiLook.Panel(panel, new Color(0.06f, 0.05f, 0.06f, 0.98f));
            TextFit.Label(new Rect(panel.x, panel.y + 18f, panel.width, 36f), head, _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(panel.x, panel.y + 56f, panel.width, 26f), s.Settings.Describe(), _seedInfo);
            var me = s.LocalPlayer;
            if (me != null)
            {
                int i = list.IndexOf(me);
                _seedInfo.normal.textColor = edge;
                TextFit.Label(new Rect(panel.x, panel.y + 84f, panel.width, 26f), i >= 0 ? Loc.F($"{mine}  ·  {Ordinal(s.PlaceAt(list, i) + 1)} of {list.Count}") : mine, _seedInfo);
            }
            float[] cx = { panel.x + 30f, panel.x + 90f, panel.x + 520f };
            float hy = panel.y + 120f;
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(cx[0], hy, 60f, 24f), "#", _colHeader);
            TextFit.Label(new Rect(cx[1], hy, 300f, 24f), Loc.T("PLAYER"), _colHeader);
            TextFit.Label(new Rect(cx[2], hy, 340f, 24f), column, _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                float ry = hy + 30f + i * rowH;
                if (p.isLocal) Fill(new Rect(panel.x + 16f, ry, panel.width - 32f, rowH - 4f), new Color(1f, 0.82f, 0.25f, 0.1f));
                int place = s.PlaceAt(list, i);
                _rowLabel.normal.textColor = place == 0 && !p.left ? Gold : Color.white;
                TextFit.Label(new Rect(cx[0], ry, 60f, rowH - 4f), p.left ? "–" : (place + 1).ToString(), _rowLabel);
                Dot(new Rect(cx[1], ry + (rowH - 4f) / 2f - 7f, 14f, 14f), p.color);
                NameWithTitle(new Rect(cx[1] + 24f, ry, 400f, rowH - 4f), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                var (text, colour) = result(p);
                _rowLabel.normal.textColor = colour;
                int old = _rowLabel.fontSize;
                while (_rowLabel.fontSize > 12 && _rowLabel.CalcSize(new GUIContent(text)).x > 350f) _rowLabel.fontSize--;
                TextFit.Label(new Rect(cx[2], ry, 350f, rowH - 4f), text, _rowLabel);
                _rowLabel.fontSize = old;
            }
            _rowLabel.normal.textColor = Color.white;
            float fy = hy + 30f + list.Count * rowH + 6f;
            _seedInfo.normal.textColor = Grey;
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 15;
            TextFit.Label(new Rect(panel.x + 20f, fy, panel.width - 40f, 24f), ArcadeResultNote(), _seedInfo);
            _seedInfo.fontSize = oldSize;
            DrawArcadeResultButtons(panel);
        }
    }
}
