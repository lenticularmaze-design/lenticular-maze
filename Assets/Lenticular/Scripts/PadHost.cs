using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>
    /// Runs the controller side every frame (see <see cref="PadInput"/> and <see cref="PadNav"/>):
    /// notices whether a controller or the keyboard / mouse was used last (prompts and the cursor
    /// follow), drives the menus, holds the full map open while LT is held, and draws the menu
    /// highlight, the map tile a right-stick flick is heading for, and the hold-to-restart bar.
    /// </summary>
    public class PadHost : MonoBehaviour
    {
        static PadHost _instance;
        static MazeWorld s_world;

        public static MazeWorld World => s_world != null ? s_world : (s_world = FindFirstObjectByType<MazeWorld>());

        const float RepeatDelay = 0.4f, RepeatEvery = 0.12f;
        Vector2 _navDir;
        float _navNext;
        float _scrollNext;
        bool _ltOpenedMap, _ltWas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateAtStartup()
        {
            if (_instance != null) return;
            var go = new GameObject("Controller");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<PadHost>();
        }

        void Update()
        {
            PadInput.Refresh();
            NoticeDevice();
            if (LoadingSplash.Showing) return; // (the studio splash is up: no menu input yet)

            // Menus: driven by the controller when one is up (anything clickable in a menu or window).
            int top = PadNav.TopLayer;
            var w = World;
            bool results = MultiplayerSession.InMatch && MultiplayerSession.Instance.State == SessionState.Results;
            bool menus = TitleScreen.Blocking || (w != null && w.MenuOpen) || results || top > 0;
            PadInput.NavActive = top >= 0 && menus;
            if (PadInput.NavActive) DriveMenus();
            else { _navDir = Vector2.zero; PointerMode = false; }

            PeekMap();
        }

        /// <summary>The last device used decides the prompts; a controller also hides the mouse pointer.</summary>
        void NoticeDevice()
        {
            var pad = PadInput.Pad;
            if (pad != null && PadUsed(pad))
            {
                if (!PadInput.UsingGamepad) PadInput.UsingGamepad = true;
                PadInput.Kind = KindOf(pad);
            }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            // (A pointer moved by the left stick isn't the mouse being used.)
            bool warped = Time.frameCount - s_warpFrame <= 2;
            if (PadInput.UsingGamepad && ((kb != null && kb.anyKey.wasPressedThisFrame) ||
                (mouse != null && ((!warped && mouse.delta.ReadValue().sqrMagnitude > 9f) || mouse.leftButton.wasPressedThisFrame))))
            {
                PadInput.UsingGamepad = false;
                PointerMode = false;
            }
        }

        static bool PadUsed(Gamepad pad)
        {
            foreach (var c in pad.allControls)
                if (c is UnityEngine.InputSystem.Controls.ButtonControl b && !c.synthetic && b.isPressed) return true;
            return pad.leftStick.ReadValue().sqrMagnitude > 0.25f || pad.rightStick.ReadValue().sqrMagnitude > 0.25f;
        }

        static PadKind KindOf(Gamepad pad)
        {
            if (SteamService.OnSteamDeck) return PadKind.SteamDeck;
            if (pad is UnityEngine.InputSystem.DualShock.DualShockGamepad) return PadKind.PlayStation;
            return PadKind.Xbox;
        }

        // ---------------- The left stick as a mouse pointer (home screen menus) ----------------

        /// <summary>The left stick is driving the mouse pointer (any menu reached from the home screen; the D-pad hands control back to the highlight).</summary>
        public static bool PointerMode { get; private set; }

        /// <summary>Hand the highlight back from the stick pointer (the game moved it, e.g. backing out to a button).</summary>
        internal static void EndPointer() => PointerMode = false;
        static bool s_pointerOverControl;
        static int s_warpFrame = -10;
        Vector2 _ptr, _ptrVel;
        const float PointerDead = 0.15f, PointerSlow = 110f, PointerFast = 1700f; // pixels a second at 1080p

        /// <summary>
        /// User's rule: on the home screen and every menu reached from it, the left stick moves the
        /// pointer: slow and smooth just off centre, fast at full tilt. Whatever control is under it is
        /// highlighted, and A clicks it.
        /// </summary>
        void DrivePointer(Vector2 stick)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            float mag = Mathf.Min(1f, stick.magnitude);
            if (mag < PointerDead) { _ptrVel = Vector2.zero; if (PointerMode) HoverUnderPointer(); return; }
            if (!PointerMode) { _ptr = mouse.position.ReadValue(); PointerMode = true; }
            float t = Mathf.InverseLerp(PointerDead, 1f, mag);
            float speed = Mathf.Lerp(PointerSlow, PointerFast, t * t) * Screen.height / 1080f;
            var want = stick / Mathf.Max(0.0001f, stick.magnitude) * speed;
            _ptrVel = Vector2.Lerp(_ptrVel, want, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f));   // (eases in and out)
            // (Aim assist: on a button at a crawl, the pointer is sticky: a third of the speed, so a slow push doesn't drift off it.)
            _ptr += _ptrVel * Time.unscaledDeltaTime * (mag < AssistCrawl && s_pointerOverControl ? AssistSticky : 1f);
            AssistPointer(stick, mag);
            _ptr.x = Mathf.Clamp(_ptr.x, 0f, Screen.width - 1f);
            _ptr.y = Mathf.Clamp(_ptr.y, 0f, Screen.height - 1f);
            mouse.WarpCursorPosition(_ptr);
            UnityEngine.InputSystem.LowLevel.InputState.Change(mouse.position, _ptr);
            s_warpFrame = Time.frameCount;
            HoverUnderPointer();
        }

        void HoverUnderPointer() => s_pointerOverControl = PadNav.FocusAt(new Vector2(_ptr.x, Screen.height - _ptr.y));

        /// <summary>The stick barely pushed (a crawl): below this, the pointer is helped onto a nearby button.</summary>
        const float AssistCrawl = 0.3f;
        /// <summary>How near a button's edge (pixels at 1080p) the help reaches, and how fast it pulls (pixels a second).</summary>
        const float AssistReach = 70f, AssistPull = 260f, AssistInset = 6f;
        /// <summary>The pointer's speed over a button at a crawl (sticky, so it doesn't creep straight off).</summary>
        const float AssistSticky = 0.35f;

        /// <summary>
        /// Aim assist (user's request, 2026-11-20): creeping the pointer along with the stick barely
        /// pushed near a button, it's drawn onto the button (just inside its nearest edge), unless the stick
        /// points away from it. At normal speed nothing changes, and once it's on a button it's left alone.
        /// </summary>
        void AssistPointer(Vector2 stick, float mag)
        {
            if (mag >= AssistCrawl) return;
            float scale = Screen.height / 1080f;
            var gui = new Vector2(_ptr.x, Screen.height - _ptr.y);   // (the menus' screen rects run y down)
            if (!PadNav.NearestControl(gui, AssistReach * scale, out var r, out bool inside) || inside) return;
            // The nearest point just inside the button.
            float inset = Mathf.Min(AssistInset * scale, r.width / 2f, r.height / 2f);
            var target = new Vector2(Mathf.Clamp(gui.x, r.xMin + inset, r.xMax - inset), Mathf.Clamp(gui.y, r.yMin + inset, r.yMax - inset));
            var to = target - gui;
            var stickGui = new Vector2(stick.x, -stick.y);
            if (Vector2.Dot(stickGui.normalized, to.normalized) < -0.2f) return;   // (heading away from it on purpose)
            var step = Vector2.MoveTowards(gui, target, AssistPull * scale * Time.unscaledDeltaTime) - gui;
            _ptr += new Vector2(step.x, -step.y);
        }

        void DriveMenus()
        {
            PadNav.KeepFocus();
            var s = PadInput.NavStick;
            // Home screen menus: the stick moves the pointer (the on-screen keyboard keeps it for its keys).
            if (TitleScreen.IsOpen && !OnScreenKeyboard.IsOpen) { DrivePointer(s); s = Vector2.zero; }
            else PointerMode = false;
            if (PadInput.DUp || PadInput.DDown || PadInput.DLeft || PadInput.DRight) PointerMode = false;
            // D-pad or left stick: move, repeating while held.
            Vector2 dir = Vector2.zero;
            if (PadInput.DUp || s.y > 0.6f) dir = Vector2.down;          // (screen y runs down)
            else if (PadInput.DDown || s.y < -0.6f) dir = Vector2.up;
            else if (PadInput.DLeft || s.x < -0.6f) dir = Vector2.left;
            else if (PadInput.DRight || s.x > 0.6f) dir = Vector2.right;
            if (dir == Vector2.zero) _navDir = Vector2.zero;
            else if (dir != _navDir) { _navDir = dir; _navNext = Time.unscaledTime + RepeatDelay; PadNav.Move(dir); }
            else if (Time.unscaledTime >= _navNext) { _navNext = Time.unscaledTime + RepeatEvery; PadNav.Move(dir); }

            if (PadInput.APressed && (!PointerMode || s_pointerOverControl)) PadNav.Click();   // (pointing at nothing: nothing)

            // Right stick: scroll lists, faster the further it's pushed.
            float sy = PadInput.ScrollStick.y;
            if (Mathf.Abs(sy) > 0.4f && Time.unscaledTime >= _scrollNext)
            {
                _scrollNext = Time.unscaledTime + 0.1f;
                PadNav.Scroll(-sy * 3f);
            }
        }

        /// <summary>LT held: the full map stays open until it's let go.</summary>
        void PeekMap()
        {
            var w = World;
            var hud = w != null ? w.hud : null;
            bool lt = PadInput.PeekHeld && !PadInput.NavActive && !TitleScreen.Blocking;
            if (hud != null && lt && !_ltWas && !hud.FullMapOpen && Tutorial.MapKeyAllowed)
            {
                hud.ToggleFullMap();
                _ltOpenedMap = hud.FullMapOpen;
            }
            if (!lt && _ltWas && _ltOpenedMap)
            {
                if (hud != null && hud.FullMapOpen) hud.ToggleFullMap();
                _ltOpenedMap = false;
            }
            _ltWas = lt;
        }

        void OnGUI()
        {
            GUI.depth = -150; // over the menus and the HUD (set every event: Unity orders by it during Layout)
            if (Event.current.type != EventType.Repaint) return;
            if (!PadInput.UsingGamepad)
            {
                // Keyboard: only the Daily maze's hold-to-restart bar.
                if (MazeGoal.KeyRestartHold > 0.05f && !TitleScreen.Blocking) { UiScale.Begin(); RestartBar(MazeGoal.KeyRestartHold); }
                return;
            }

            // The menu highlight (screen pixels).
            if (PadInput.NavActive && PadNav.HasFocus && (!PointerMode || s_pointerOverControl))
            {
                GUI.matrix = Matrix4x4.identity;
                var r = PadNav.FocusScreenRect;
                float t = Mathf.Max(2f, 3f * UiScale.Factor), pad = 3f * UiScale.Factor;
                r = new Rect(r.x - pad, r.y - pad, r.width + 2f * pad, r.height + 2f * pad);
                var gold = new Color(1f, 0.82f, 0.25f, 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f));
                UiLook.FocusRing(r, t, gold);
                return;
            }

            UiScale.Begin();
            var w = World;
            var hud = w != null ? w.hud : null;
            if (TitleScreen.Blocking || hud == null || hud.FullMapShowing) return;

            // The map tile a right-stick flick is heading for.
            int n = w.universes != null ? w.universes.ActiveCount : 0;
            int pv = PadInput.PreviewDimension(n);
            if (pv >= 0)
            {
                var r = hud.MapRect(pv);
                if (r.width > 0f) Edge(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), 3f, new Color(1f, 0.82f, 0.25f, 0.9f));
            }

            // Hold View to restart: a bar fills along the bottom.
            float hold = PadInput.RestartHold;
            bool daily = w.goal != null && w.goal.HoldRestartsDaily;
            if (hold > 0.05f && (daily || !(w.ChallengeRules || MultiplayerSession.InMatch || Tutorial.Active))) RestartBar(hold);
            else if (MazeGoal.KeyRestartHold > 0.05f) RestartBar(MazeGoal.KeyRestartHold);
        }

        /// <summary>Hold to restart: a bar fills along the bottom.</summary>
        static void RestartBar(float hold)
        {
            var bar = new Rect(UiScale.W * 0.5f - 160f, UiScale.H - 128f, 320f, 52f);
            UiLook.Panel(bar, new Color(0f, 0f, 0f, 0.6f));
            UiLook.Chip(new Rect(bar.x + 10f, bar.yMax - 14f, (bar.width - 20f) * hold, 6f), new Color(1f, 0.82f, 0.25f), 3f);
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 18, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            TextFit.Label(new Rect(bar.x, bar.y + 3f, bar.width, 34f), Loc.T("Restarting…"), st);
        }

        static void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Edge(Rect r, float t, Color c)
        {
            Box(new Rect(r.x, r.y, r.width, t), c);
            Box(new Rect(r.x, r.yMax - t, r.width, t), c);
            Box(new Rect(r.x, r.y + t, t, r.height - 2f * t), c);
            Box(new Rect(r.xMax - t, r.y + t, t, r.height - 2f * t), c);
        }
    }
}
