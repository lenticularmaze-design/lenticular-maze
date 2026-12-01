using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Controller navigation for every menu, without rebuilding them: each clickable control
    /// records where it was drawn (<see cref="Button"/> wraps GUI.Button; hand-made click areas call
    /// <see cref="Target"/>). The D-pad / left stick move a gold highlight to the nearest control in
    /// that direction, A clicks it and the right stick scrolls, by handing the control a real
    /// mouse-down / mouse-up (or scroll) at its centre, so it reacts exactly as to the mouse.
    ///
    /// Windows and drop-down lists call <see cref="BeginLayer"/>: only the top layer's controls can
    /// be reached (the ones in front). A script whose OnGUI draws controls runs it through
    /// <see cref="Run"/>, which also delivers the clicks.
    /// </summary>
    public static class PadNav
    {
        struct Spot { public Rect screen; public int layer; public MonoBehaviour owner; public bool button; }

        static readonly List<Spot> s_spots = new List<Spot>(); // this frame's (being drawn) or last frame's
        static int s_spotFrame = -1;
        static MonoBehaviour s_owner;
        static int s_layer;

        struct Fake { public MonoBehaviour owner; public Event ev; public int frame; }
        static readonly Queue<Fake> s_fakes = new Queue<Fake>();

        static bool s_hasFocus;
        static Rect s_focus;
        static int s_focusLayer = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_spots.Clear(); s_spotFrame = -1; s_owner = null; s_layer = 0; s_fakes.Clear(); s_hasFocus = false; s_focusLayer = -1;
        }

        // ---------------- Drawing side ----------------

        /// <summary>Run a script's GUI (call from its OnGUI): records its controls and delivers controller clicks to it.</summary>
        public static void Run(MonoBehaviour owner, Action draw)
        {
            var real = Event.current;
            Event fake = null;
            // A queued click goes in place of this script's layout pass (the menus don't use GUILayout).
            while (s_fakes.Count > 0 && Time.frameCount - s_fakes.Peek().frame > 4) s_fakes.Dequeue(); // (stale: its window closed)
            if (real != null && real.type == EventType.Layout && s_fakes.Count > 0 && s_fakes.Peek().owner == owner)
                fake = s_fakes.Dequeue().ev;
            if (fake != null) Event.current = AtGuiPoint(fake);
            var prevOwner = s_owner; int prevLayer = s_layer;
            s_owner = owner; s_layer = 0;
            try { draw(); }
            finally
            {
                s_owner = prevOwner; s_layer = prevLayer;
                if (fake != null) { s_injecting = null; Event.current = real; }
            }
        }

        // The fake event being delivered, and where (in GUI units) it should read: set as soon as the
        // script applies the interface scaling (UiScale.Begin), since Unity re-maps a mouse event's
        // position whenever the GUI matrix changes (in the Editor's Game view that includes the view's
        // own offset and scale).
        static Event s_injecting;
        static Vector2 s_injectAt;

        static Event AtGuiPoint(Event fake)
        {
            s_injecting = fake;
            s_injectAt = fake.mousePosition / Mathf.Max(0.01f, UiScale.Factor);
            return fake;
        }

        /// <summary>Called by UiScale.Begin: put the fake event where it belongs, now that the scaling is set.</summary>
        internal static void AfterMatrix()
        {
            if (s_injecting != null && Event.current == s_injecting) s_injecting.mousePosition = s_injectAt;
        }

        /// <summary>A window or drop-down list starts here: controls drawn after it are in front.</summary>
        public static void BeginLayer() => s_layer++;

        /// <summary>Controls drawn until <see cref="PopFront"/> are in front of everything (a menu drawn before what it covers).</summary>
        public static int PushFront() { int was = s_layer; s_layer = 1000; return was; }
        public static void PopFront(int was) => s_layer = was;

        /// <summary>A clickable area (hand-made controls; GUI.Button through <see cref="Button"/> records itself).</summary>
        public static void Target(Rect r) => Record(r, false);

        static void Record(Rect r, bool button)
        {
            var ev = Event.current;
            if (ev == null || ev.type != EventType.Repaint || !GUI.enabled || s_owner == null) return;
            if (s_spotFrame != Time.frameCount) { s_spots.Clear(); s_spotFrame = Time.frameCount; }
            var vis = VisibleRect();
            if (vis.HasValue && !vis.Value.Overlaps(r)) return; // scrolled out of view
            s_spots.Add(new Spot { screen = ToScreen(r), layer = s_layer, owner = s_owner, button = button });
        }

        // Both corners to screen pixels. (GUIUtility.GUIToScreenRect moves only the top-left corner and
        // keeps the size in GUI units, so with the interface scaled the highlight came out the wrong size.)
        // Inside a clip or scroll view, Unity also scales the offset within it but not the clip's own
        // position, so with the interface scaled everything in a scroll list came out shifted.
        static Rect ToScreen(Rect r)
        {
            Vector2 a = GUIUtility.GUIToScreenPoint(r.min), b = GUIUtility.GUIToScreenPoint(r.max);
            var clip = ClipOrigin();
            if (clip.HasValue)
            {
                var fix = clip.Value * (GUI.matrix.m00 - 1f);
                a += fix; b += fix;
            }
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static Func<Rect> s_topmost;
        static bool s_topmostTried;

        /// <summary>Where the current clip starts (GUI units), or null outside any clip.</summary>
        static Vector2? ClipOrigin()
        {
            if (!s_topmostTried)
            {
                s_topmostTried = true;
                var t = typeof(GUIUtility).Assembly.GetType("UnityEngine.GUIClip");
                var p = t?.GetProperty("topmostRect", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (p != null) s_topmost = (Func<Rect>)Delegate.CreateDelegate(typeof(Func<Rect>), p.GetGetMethod(true));
            }
            try
            {
                if (s_topmost == null) return null;
                var top = s_topmost();
                return top.x < -5000f ? (Vector2?)null : top.position; // (no clip: Unity's huge stand-in rect)
            }
            catch { return null; }
        }

        /// <summary>
        /// A hand-made click area the controller can press (A), like a button: true once when it's
        /// pressed. Use this instead of <see cref="Target"/> for areas inside a clip or scroll view,
        /// where a stand-in mouse click can't be placed reliably. The mouse is still the caller's to handle.
        /// </summary>
        public static bool Clicked(Rect r) => Pressed(r);

        // (UiLook.Back paints the button itself: the skin's own button backgrounds are invisible.)
        // (TextFit.Shrink: text that wouldn't fit the button is drawn smaller, never cut off.)
        public static bool Button(Rect r, string text) => Button(r, text, GUI.skin.button);
        public static bool Button(Rect r, string text, GUIStyle style)
        {
            UiLook.Back(r, style);
            int keep = TextFit.Shrink(r, ref text, style);
            bool hit = GUI.Button(r, text, style) | Pressed(r);
            TextFit.Restore(style, keep);
            return hit;
        }
        public static bool Button(Rect r, GUIContent content) => Button(r, content, GUI.skin.button);
        public static bool Button(Rect r, GUIContent content, GUIStyle style)
        {
            UiLook.Back(r, style);
            int keep = TextFit.Shrink(r, ref content, style);
            bool hit = GUI.Button(r, content, style) | Pressed(r);
            TextFit.Restore(style, keep);
            return hit;
        }
        public static bool Button(Rect r, Texture image, GUIStyle style) { UiLook.Back(r, style); return GUI.Button(r, image, style) | Pressed(r); }

        // A button the controller pressed (A on the highlighted one): it reports a click once, in its
        // script's next layout pass, as if it had been clicked.
        static bool s_buttonPress;
        static Vector2 s_buttonAt;
        static MonoBehaviour s_buttonOwner;
        static int s_buttonFrame;

        static bool Pressed(Rect r)
        {
            Record(r, true);
            var ev = Event.current;
            if (!s_buttonPress || ev == null || ev.type != EventType.Layout || s_owner != s_buttonOwner || !GUI.enabled) return false;
            if (Time.frameCount - s_buttonFrame > 4) { s_buttonPress = false; return false; }
            if ((ToScreen(r).center - s_buttonAt).sqrMagnitude > 9f) return false;
            s_buttonPress = false;
            return true;
        }

        static Func<Rect> s_visible;
        static bool s_visibleTried;

        /// <summary>The part of the current GUI area that can be seen (inside scroll views), if Unity tells us.</summary>
        static Rect? VisibleRect()
        {
            if (!s_visibleTried)
            {
                s_visibleTried = true;
                var t = typeof(GUIUtility).Assembly.GetType("UnityEngine.GUIClip");
                var p = t?.GetProperty("visibleRect", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (p != null) s_visible = (Func<Rect>)Delegate.CreateDelegate(typeof(Func<Rect>), p.GetGetMethod(true));
            }
            try { return s_visible?.Invoke(); } catch { return null; }
        }

        // ---------------- Controller side (PadHost calls these) ----------------

        /// <summary>The controls of the frame just drawn (call before this frame's GUI).</summary>
        static bool HaveSpots => s_spotFrame >= Time.frameCount - 1 && s_spots.Count > 0;

        internal static int TopLayer
        {
            get
            {
                if (!HaveSpots) return -1;
                int top = -1;
                foreach (var s in s_spots) top = Mathf.Max(top, s.layer);
                return top;
            }
        }

        internal static bool HasFocus => s_hasFocus;
        internal static Rect FocusScreenRect => s_focus;

        /// <summary>Keep the highlight on a control of the top layer (the same one, else the nearest).</summary>
        internal static void KeepFocus()
        {
            int top = TopLayer;
            if (top < 0) { s_hasFocus = false; return; }
            int same = -1;
            if (s_hasFocus && top == s_focusLayer)
                for (int i = 0; i < s_spots.Count; i++)
                    if (s_spots[i].layer == top && (s_spots[i].screen.center - s_focus.center).sqrMagnitude < 9f) { same = i; break; }
            if (same >= 0) { s_focus = s_spots[same].screen; return; }
            // A new layer, or the control went: the nearest (to where the highlight was, else the screen's middle).
            var from = s_hasFocus ? s_focus.center : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < s_spots.Count; i++)
            {
                if (s_spots[i].layer != top) continue;
                float d = (s_spots[i].screen.center - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            s_hasFocus = best >= 0;
            if (s_hasFocus) { s_focus = s_spots[best].screen; s_focusLayer = top; }
        }

        /// <summary>Highlight the front-most control under this screen point (y down), if any (the left stick's pointer). True if there was one.</summary>
        internal static bool FocusAt(Vector2 p)
        {
            if (!HaveSpots) return false;
            int top = TopLayer, best = -1;
            float bestArea = float.MaxValue;
            for (int i = 0; i < s_spots.Count; i++)
            {
                var s = s_spots[i];
                if (s.layer != top || !s.screen.Contains(p)) continue;
                float area = s.screen.width * s.screen.height;   // (the smallest, if they nest)
                if (area < bestArea) { bestArea = area; best = i; }
            }
            if (best < 0) return false;
            s_focus = s_spots[best].screen; s_hasFocus = true; s_focusLayer = top;
            return true;
        }

        /// <summary>
        /// The control (top layer) nearest a point (GUI screen pixels, y down) within <paramref name="reach"/>
        /// pixels of its edge: false if none. <paramref name="inside"/>: the point is on it already.
        /// </summary>
        internal static bool NearestControl(Vector2 p, float reach, out Rect rect, out bool inside)
        {
            rect = default; inside = false;
            if (!HaveSpots) return false;
            int top = TopLayer;
            float best = float.MaxValue;
            for (int i = 0; i < s_spots.Count; i++)
            {
                var s = s_spots[i];
                if (s.layer != top) continue;
                var r = s.screen;
                float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax), dy = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > reach || d > best) continue;
                if (d == best && r.width * r.height >= rect.width * rect.height) continue; // (nested: the smaller)
                best = d; rect = r; inside = d <= 0f;
            }
            return best < float.MaxValue;
        }

        /// <summary>
        /// Aim the highlight at this screen rect: the next time it settles (a menu opening), it lands on
        /// the control nearest to it. (Backing out of a window to the button that opened it.)
        /// </summary>
        public static void FocusNear(Rect screen) { s_focus = screen; s_hasFocus = true; s_focusLayer = -1; PadHost.EndPointer(); }

        /// <summary>Move the highlight to the nearest control that way (screen directions: y down).</summary>
        internal static void Move(Vector2 dir)
        {
            KeepFocus();
            if (!s_hasFocus) return;
            int top = TopLayer;
            var c = s_focus.center;
            int best = -1; float bestScore = float.MaxValue;
            bool bestInLine = false;
            for (int i = 0; i < s_spots.Count; i++)
            {
                var s = s_spots[i];
                if (s.layer != top) continue;
                var v = s.screen.center - c;
                float along = Vector2.Dot(v, dir);
                if (along <= 2f) continue;
                // How far off to the side: nothing when the two overlap across the way you're going
                // (a box under a button counts as straight below it, even off centre).
                float across = dir.x != 0f
                    ? Mathf.Max(0f, Mathf.Max(s.screen.yMin - s_focus.yMax, s_focus.yMin - s.screen.yMax))
                    : Mathf.Max(0f, Mathf.Max(s.screen.xMin - s_focus.xMax, s_focus.xMin - s.screen.xMax));
                // Ties (several straight ahead, e.g. a row under one wide button) go to the one most in line.
                float score = along + across * 2.2f + Mathf.Abs(v.x * dir.y - v.y * dir.x) * 0.01f;
                // Anything straight ahead (overlapping across the way you're going) beats anything off to
                // the side: left / right stays in its row while the row has more in it, so a wide button
                // in a row of its own (the home page's RESUME) is only ever reached by up / down.
                bool inLine = across <= 0f;
                if (!inLine && dir.x != 0f) continue;   // (left / right never leaves the row: at its end, nothing happens)
                if (inLine && !bestInLine) { bestInLine = true; bestScore = score; best = i; }
                else if (inLine == bestInLine && score < bestScore) { bestScore = score; best = i; }
            }
            if (best >= 0) s_focus = s_spots[best].screen;
        }

        /// <summary>Click the highlighted control (a mouse-down, then a mouse-up next frame).</summary>
        internal static void Click()
        {
            KeepFocus();
            if (!s_hasFocus) return;
            var owner = OwnerOfFocus();
            if (owner == null) return;
            var at = s_focus.center;
            if (FocusIsButton())
            {
                s_buttonPress = true; s_buttonAt = at; s_buttonOwner = owner; s_buttonFrame = Time.frameCount;
                return;
            }
            s_fakes.Enqueue(new Fake { owner = owner, frame = Time.frameCount, ev = new Event { type = EventType.MouseDown, mousePosition = at, button = 0, clickCount = 1 } });
            s_fakes.Enqueue(new Fake { owner = owner, frame = Time.frameCount, ev = new Event { type = EventType.MouseUp, mousePosition = at, button = 0, clickCount = 1 } });
        }

        /// <summary>Scroll whatever is under the highlight (lists, scroll views).</summary>
        internal static void Scroll(float lines)
        {
            KeepFocus();
            if (!s_hasFocus) return;
            var owner = OwnerOfFocus();
            if (owner == null) return;
            s_fakes.Enqueue(new Fake { owner = owner, frame = Time.frameCount, ev = new Event { type = EventType.ScrollWheel, mousePosition = s_focus.center, delta = new Vector2(0f, lines) } });
        }

        static bool FocusIsButton()
        {
            foreach (var s in s_spots)
                if ((s.screen.center - s_focus.center).sqrMagnitude < 9f) return s.button;
            return false;
        }

        static MonoBehaviour OwnerOfFocus()
        {
            foreach (var s in s_spots)
                if ((s.screen.center - s_focus.center).sqrMagnitude < 9f) return s.owner;
            return null;
        }
    }
}
