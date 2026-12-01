#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>
    /// Typing without a keyboard (user's rules). Every text box is drawn with <see cref="TextBox"/>:
    /// - With a controller the box can be highlighted like a button; A opens an on-screen keyboard.
    /// - With a mouse a single click types in the box as before; a double click opens the on-screen
    ///   keyboard (for accessibility).
    /// The keyboard: the D-pad / left stick move over the keys and A presses the highlighted one;
    /// X is backspace, Y is space and B closes it, keeping what's typed (PlayStation: Cross,
    /// Square, Triangle, Circle; Steam Deck: A, X, Y, B). Four versions, chosen by what's in use:
    /// Xbox, PlayStation and Steam Deck (each showing its own button symbols beside the keys they
    /// work), and a mouse version with no button symbols. On a Steam Deck, or in Steam's Big
    /// Picture mode, Steam's own on-screen keyboard is used instead (the standard there, with the
    /// same buttons); ours takes over if Steam's can't open.
    /// </summary>
    public class OnScreenKeyboard : MonoBehaviour
    {
        public enum Kind { Xbox, PlayStation, SteamDeck, Mouse }
        enum Btn { A, B, X, Y }

        static OnScreenKeyboard s_host;

        // What's being typed.
        static string s_field = "", s_text = "", s_title = "";
        static int s_max = 32, s_version, s_seenFrame;
        static bool s_open, s_numeric, s_shift, s_steamOpen, s_masked;
        const char MaskChar = '•';

        /// <summary>Is the on-screen keyboard (ours or Steam's) open?</summary>
        public static bool IsOpen => s_open;

        static int s_closedFrame = -10;
        static bool s_latchB;

        /// <summary>The keyboard is up, or was just closed (the key or button that closed it mustn't also act on the menu under it).</summary>
        public static bool JustClosed => s_open || Time.frameCount - s_closedFrame <= 2;

        /// <summary>Controller B: blocked from the menus while the keyboard is up, and after B closed it until B is let go.</summary>
        public static bool BlocksB(bool bHeld)
        {
            if (!bHeld) s_latchB = false;
            return s_open || s_latchB;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_open = s_steamOpen = s_shift = false; s_field = s_text = ""; s_version = 0; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateAtStartup()
        {
            if (s_host != null) return;
            var go = new GameObject("OnScreenKeyboard");
            DontDestroyOnLoad(go);
            s_host = go.AddComponent<OnScreenKeyboard>();
        }

        // ---------------- The text boxes ----------------

        // Per text box: the keyboard version its text last went out at (so the box's own tidying of
        // what's typed, e.g. upper case for a lobby code, comes back into the keyboard).
        static string s_lastField;
        static int s_lastVersion = -1;

        /// <summary>
        /// A text box (in place of GUI.SetNextControlName + GUI.TextField): typed in as usual, and the
        /// way into the on-screen keyboard (controller A, or a mouse double click).
        /// </summary>
        /// <param name="id">The box's control name (unique).</param>
        /// <param name="title">What's being typed, shown over the keyboard ("STEAM NAME").</param>
        /// <param name="numeric">Digits only: the keyboard shows a number pad.</param>
        public static string TextBox(Rect r, string value, int max, GUIStyle style, string id, string title, bool numeric = false, bool masked = false)
        {
            var ev = Event.current;
            bool doubleClick = ev.type == EventType.MouseDown && ev.button == 0 && ev.clickCount >= 2 && r.Contains(ev.mousePosition) && GUI.enabled;
            bool mine = s_open && s_field == id;
            if (mine)
            {
                s_seenFrame = Time.frameCount;
                // The box's own version of the text wins unless the keyboard has typed since.
                if (s_lastField == id && s_lastVersion == s_version) s_text = value ?? "";
                else value = s_text;
                s_lastField = id; s_lastVersion = s_version;
            }
            UiLook.Back(r, style, focused: GUI.GetNameOfFocusedControl() == id); // (the box itself: see UiLook)
            GUI.SetNextControlName(id);
            // (masked: streamer mode, for lobby codes: dots instead of the letters)
            string typed = masked ? GUI.PasswordField(r, value ?? "", MaskChar, max, style) : GUI.TextField(r, value ?? "", max, style);
            if (mine) typed = value;   // (the keyboard is typing in it)
            if (!s_open && GUI.enabled && (PadNav.Clicked(r) || doubleClick))
                Open(id, typed, max, title, numeric, masked);
            return typed;
        }

        /// <summary>Open the keyboard on a box.</summary>
        public static void Open(string id, string text, int max, string title, bool numeric, bool masked = false)
        {
            s_field = id; s_text = text ?? ""; s_max = Mathf.Max(1, max); s_title = title ?? ""; s_numeric = numeric; s_masked = masked;
            s_open = true; s_shift = false; s_version++; s_seenFrame = Time.frameCount;
            s_lastField = null;
            GUIUtility.keyboardControl = 0;   // (keys typed now go to the keyboard, not the box under it)
            if (PadInput.UsingGamepad && TrySteamKeyboard()) s_steamOpen = true;
        }

        public static void Close()
        {
            if (s_open) { s_closedFrame = Time.frameCount; s_latchB = true; }
            s_open = s_steamOpen = false;
            s_lastField = null;
        }

        static void Type(string s)
        {
            foreach (char c0 in s)
            {
                char c = c0;
                if (s_numeric && !char.IsDigit(c)) continue;
                if (s_text.Length >= s_max) break;
                s_text += c;
            }
            s_version++;
        }

        static void Backspace()
        {
            if (s_text.Length > 0) s_text = s_text.Substring(0, s_text.Length - 1);
            s_version++;
        }

        // ---------------- Steam's keyboard (Steam Deck, Big Picture) ----------------

#if !DISABLESTEAMWORKS
        static Callback<GamepadTextInputDismissed_t> s_onDismissed;
#endif

        static bool TrySteamKeyboard()
        {
#if !DISABLESTEAMWORKS
            try
            {
                if (!SteamService.Ready) return false;
                if (!SteamService.OnSteamDeck && !SteamUtils.IsSteamInBigPictureMode()) return false;
                if (s_onDismissed == null) s_onDismissed = Callback<GamepadTextInputDismissed_t>.Create(OnSteamDismissed);
                return SteamUtils.ShowGamepadTextInput(
                    s_masked ? EGamepadTextInputMode.k_EGamepadTextInputModePassword : EGamepadTextInputMode.k_EGamepadTextInputModeNormal,   // (streamer mode: Steam's keyboard hides it too)
                    EGamepadTextInputLineMode.k_EGamepadTextInputLineModeSingleLine, s_title, (uint)s_max, s_text);
            }
            catch { return false; }
#else
            return false;
#endif
        }

#if !DISABLESTEAMWORKS
        static void OnSteamDismissed(GamepadTextInputDismissed_t e)
        {
            if (!s_steamOpen) return;
            if (e.m_bSubmitted && SteamUtils.GetEnteredGamepadTextInput(out string got, (uint)(s_max * 4 + 1)))
            {
                s_text = "";
                Type(got ?? "");
            }
            Close();
        }
#endif

        // ---------------- Our keyboard ----------------

        /// <summary>Which version shows: the controller in use, or the mouse version.</summary>
        public static Kind Current => !PadInput.UsingGamepad ? Kind.Mouse
            : PadInput.Kind == PadKind.PlayStation ? Kind.PlayStation
            : PadInput.Kind == PadKind.SteamDeck ? Kind.SteamDeck : Kind.Xbox;

        static readonly string[] Letters = { "1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm-_." };
        static readonly string[] Digits = { "789", "456", "123" };

        void Update()
        {
            if (!s_open || s_steamOpen) return;
            // The box it types in has gone (its window closed): close too.
            if (Time.frameCount - s_seenFrame > 5) { Close(); return; }
            if (!PadInput.UsingGamepad && PadInput.Pad == null) return;
            if (PadInput.XPressed) Backspace();
            if (PadInput.YPressed && !s_numeric) Type(" ");
            if (PadInput.BPressed) Close();
        }

        GUIStyle _key, _keyOn, _keyText, _title, _textStyle, _legend, _glyphLetter;
        static Texture2D s_disc, s_ring, s_cross, s_square, s_triangle;

        void OnGUI()
        {
            GUI.depth = -140; // in front of every menu (the controller highlight, at -150, goes over it)
            PadNav.Run(this, DrawKeyboard);
        }

        void DrawKeyboard()
        {
            if (!s_open || s_steamOpen) return;
            UiScale.Begin();
            InitStyles();
            var ev = Event.current;
            var kind = Current;

            // Keys typed on a real keyboard go into it too.
            if (ev.type == EventType.KeyDown)
            {
                if (ev.keyCode == KeyCode.Backspace) { Backspace(); ev.Use(); }
                else if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter || ev.keyCode == KeyCode.Escape) { Close(); ev.Use(); return; }
                else if (ev.character != '\0' && !char.IsControl(ev.character)) { Type(ev.character.ToString()); ev.Use(); }
            }

            int layer = PadNav.PushFront();   // (only the keys can be reached while it's up)
            float kw = s_numeric ? 150f : 92f, kh = 70f, gap = 10f;
            int cols = s_numeric ? 3 : 10, rows = s_numeric ? 4 : 5;
            float gridW = cols * kw + (cols - 1) * gap;
            float w = Mathf.Max(gridW + 80f, s_numeric ? 640f : 0f), h = 150f + rows * (kh + gap) + 70f;
            var panel = new Rect((UiScale.W - w) / 2f, UiScale.H - h - 30f, w, h);

            // Everything behind is dimmed and can't be clicked.
            Fill(new Rect(0f, 0f, UiScale.W, UiScale.H), new Color(0f, 0f, 0f, 0.45f));
            UiLook.Window(panel, new Color(0.06f, 0.06f, 0.09f, 0.98f));

            TextFit.Label(new Rect(panel.x, panel.y + 10f, panel.width, 30f), s_title, _title);
            var box = new Rect(panel.x + 40f, panel.y + 46f, panel.width - 80f, 56f);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.6f));
            bool caret = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
            TextFit.Label(new Rect(box.x + 16f, box.y, box.width - 32f, box.height), Loc.Keep((s_masked ? new string(MaskChar, s_text.Length) : s_text) + (caret ? "|" : " ")), _textStyle);

            float x0 = panel.center.x - gridW / 2f, y0 = panel.y + 118f;
            Rect Cell(int col, int row, int span = 1) => new Rect(x0 + col * (kw + gap), y0 + row * (kh + gap), span * kw + (span - 1) * gap, kh);

            if (s_numeric)
            {
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                        if (Key(Cell(c, r), Digits[r][c].ToString())) Type(Digits[r][c].ToString());
                if (ActionKey(Cell(0, 3), Loc.T("BACK##the backspace key"), Btn.X, kind)) Backspace();
                if (Key(Cell(1, 3), "0")) Type("0");
                if (ActionKey(Cell(2, 3), Loc.T("DONE"), Btn.B, kind)) { Close(); }
            }
            else
            {
                for (int r = 0; r < Letters.Length; r++)
                    for (int c = 0; c < Letters[r].Length; c++)
                    {
                        string ch = Letters[r][c].ToString();
                        if (s_shift) ch = ch.ToUpperInvariant();
                        if (Key(Cell(c, r), ch)) { Type(ch); }
                    }
                if (Key(Cell(0, 4, 2), Loc.T("SHIFT##the keyboard Shift key"), s_shift)) s_shift = !s_shift;
                if (ActionKey(Cell(2, 4, 3), Loc.T("SPACE"), Btn.Y, kind)) Type(" ");
                if (ActionKey(Cell(5, 4, 3), Loc.T("BACKSPACE"), Btn.X, kind)) Backspace();
                if (ActionKey(Cell(8, 4, 2), Loc.T("DONE"), Btn.B, kind)) Close();
            }

            // What the buttons do, in this controller's symbols.
            var legend = new Rect(panel.x, panel.yMax - 52f, panel.width, 36f);
            if (kind == Kind.Mouse)
                TextFit.Label(legend, Loc.T("Click the keys, or type on your keyboard.  Enter or Esc closes it."), _legend);
            else
            {
                var items = s_numeric
                    ? new[] { (Btn.A, Loc.T("Select")), (Btn.X, Loc.T("Backspace")), (Btn.B, Loc.T("Close")) }
                    : new[] { (Btn.A, Loc.T("Select")), (Btn.X, Loc.T("Backspace")), (Btn.Y, Loc.T("Space")), (Btn.B, Loc.T("Close")) };
                float itemW = 190f, lx = panel.center.x - items.Length * itemW / 2f;
                foreach (var (b, what) in items)
                {
                    Glyph(new Rect(lx, legend.y + 2f, 32f, 32f), b, kind);
                    _legend.alignment = TextAnchor.MiddleLeft;
                    TextFit.Label(new Rect(lx + 40f, legend.y, itemW - 44f, 36f), what, _legend);
                    _legend.alignment = TextAnchor.MiddleCenter;
                    lx += itemW;
                }
            }
            PadNav.PopFront(layer);

            // Clicks anywhere else don't reach the menus behind.
            if ((ev.type == EventType.MouseDown || ev.type == EventType.MouseUp || ev.type == EventType.ScrollWheel)) ev.Use();
        }

        bool Key(Rect r, string label, bool on = false) => PadNav.Button(r, label, on ? _keyOn : _key);

        /// <summary>A key with its controller button's symbol in the corner (none for the mouse version).</summary>
        bool ActionKey(Rect r, string label, Btn b, Kind kind)
        {
            bool hit = PadNav.Button(r, kind == Kind.Mouse ? label : "", _key);
            if (Event.current.type == EventType.Repaint && kind != Kind.Mouse)
            {
                float g = 34f;
                var lr = new Rect(r.x + 8f, r.y, r.width - g - 20f, r.height);
                GUI.Label(lr, label, _keyText);   // (plain text: drawn with the key's own style it got a second button behind it)
                Glyph(new Rect(r.xMax - g - 10f, r.center.y - g / 2f, g, g), b, kind);
            }
            return hit;
        }

        // ---------------- Button symbols ----------------

        void Glyph(Rect r, Btn b, Kind kind)
        {
            if (Event.current.type != EventType.Repaint) return;
            EnsureGlyphTextures();
            var old = GUI.color;
            switch (kind)
            {
                case Kind.Xbox:
                {
                    // Xbox: a coloured disc with a dark letter (A green, B red, X blue, Y yellow).
                    Color c = b == Btn.A ? new Color(0.36f, 0.75f, 0.2f) : b == Btn.B ? new Color(0.88f, 0.2f, 0.18f) : b == Btn.X ? new Color(0.15f, 0.45f, 0.95f) : new Color(0.98f, 0.78f, 0.1f);
                    GUI.color = c; GUI.DrawTexture(r, s_disc);
                    GUI.color = old;
                    _glyphLetter.normal.textColor = b == Btn.Y ? new Color(0.15f, 0.12f, 0.05f) : Color.white;
                    TextFit.Label(r, b.ToString(), _glyphLetter);
                    break;
                }
                case Kind.SteamDeck:
                {
                    // Steam Deck: dark grey buttons with light letters.
                    GUI.color = new Color(0.2f, 0.21f, 0.24f); GUI.DrawTexture(r, s_disc);
                    GUI.color = new Color(0.55f, 0.57f, 0.62f); GUI.DrawTexture(r, s_ring);
                    GUI.color = old;
                    _glyphLetter.normal.textColor = new Color(0.92f, 0.93f, 0.96f);
                    TextFit.Label(r, b.ToString(), _glyphLetter);
                    break;
                }
                case Kind.PlayStation:
                {
                    // PlayStation: a dark button with its shape (Cross, Circle, Square, Triangle).
                    GUI.color = new Color(0.12f, 0.12f, 0.14f); GUI.DrawTexture(r, s_disc);
                    var inner = new Rect(r.x + r.width * 0.18f, r.y + r.height * 0.18f, r.width * 0.64f, r.height * 0.64f);
                    if (b == Btn.A) { GUI.color = new Color(0.45f, 0.62f, 1f); GUI.DrawTexture(inner, s_cross); }
                    else if (b == Btn.B) { GUI.color = new Color(1f, 0.38f, 0.4f); GUI.DrawTexture(inner, s_ring); }
                    else if (b == Btn.X) { GUI.color = new Color(0.95f, 0.5f, 0.85f); GUI.DrawTexture(inner, s_square); }
                    else { GUI.color = new Color(0.3f, 0.85f, 0.65f); GUI.DrawTexture(inner, s_triangle); }
                    GUI.color = old;
                    break;
                }
            }
        }

        static void EnsureGlyphTextures()
        {
            if (s_disc != null) return;
            s_disc = Shape((u, v) => 0.95f - Mathf.Sqrt(u * u + v * v));
            s_ring = Shape((u, v) => 0.13f - Mathf.Abs(Mathf.Sqrt(u * u + v * v) - 0.78f));
            s_square = Shape((u, v) => 0.13f - Mathf.Abs(Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) - 0.72f));
            s_cross = Shape((u, v) => Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) > 0.85f ? -1f : 0.15f - Mathf.Min(Mathf.Abs(u - v), Mathf.Abs(u + v)) * 0.7071f);
            var a = new Vector2(0f, 0.82f); var bb = new Vector2(-0.85f, -0.62f); var c = new Vector2(0.85f, -0.62f);
            s_triangle = Shape((u, v) =>
            {
                var p = new Vector2(u, v);
                float d = Mathf.Min(SegDist(p, a, bb), Mathf.Min(SegDist(p, bb, c), SegDist(p, c, a)));
                return 0.13f - d;
            });
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>A soft-edged white shape: f(u, v) &gt; 0 inside (u, v from -1 to 1).</summary>
        static Texture2D Shape(Func<float, float, float> f)
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(f(u, v) * n * 0.5f));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // ---------------- Look ----------------

        void InitStyles()
        {
            if (_key != null) return;
            _key = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
            _key.normal.textColor = Color.white;
            _keyOn = new GUIStyle(_key);
            _keyOn.normal.textColor = new Color(1f, 0.82f, 0.25f);
            _keyText = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            _keyText.normal.textColor = Color.white;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _title.normal.textColor = new Color(1f, 0.82f, 0.25f);
            _textStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            _textStyle.normal.textColor = Color.white;
            _legend = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            _legend.normal.textColor = new Color(0.82f, 0.82f, 0.88f);
            _glyphLetter = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            UiLook.Face(_keyText); UiLook.Face(_glyphLetter); // (drawn with GUI.Label directly: the real bold font)
        }

        static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
