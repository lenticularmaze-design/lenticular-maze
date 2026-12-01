using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>
    /// The look of the menus, windows and HUD boxes, kept in one place: a friendlier typeface, rounded
    /// panels in deep indigo (not flat black), buttons with some depth that light up in the colour of
    /// the dimension on show, and a row of small pills in the dimensions' colours along the top of
    /// the big panels (the current dimension's one lit).
    ///
    /// How it reaches every menu without rebuilding them:
    ///  - <see cref="UiScale.Begin"/> (first thing in every OnGUI) calls <see cref="Use"/>: the game's
    ///    own GUISkin replaces Unity's, so every style made from GUI.skin.label / button / textField
    ///    picks up the typeface and text colours.
    ///  - The skin's button and text-box backgrounds are invisible stand-ins ("markers"). Every button
    ///    goes through PadNav.Button and every text box through OnScreenKeyboard.TextBox; both call
    ///    <see cref="Back"/> first, which sees which marker the style carries and paints the control
    ///    itself (so it can glow, pulse and follow the dimension's colour). A style is given another
    ///    kind with <see cref="Hero"/>, <see cref="Selected"/>, <see cref="Field"/>, <see cref="FieldOpen"/>.
    ///  - <see cref="Panel"/>, <see cref="Window"/> and <see cref="Popup"/> are the backings.
    ///
    /// Rounded corners are GUI.DrawTexture's own (Unity's rounded-rect GUI shader, which is in every
    /// build with the other GUI shaders), so they stay sharp at any interface scale.
    /// </summary>
    public static class UiLook
    {
        public static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        static readonly Color Ink = new Color(0.115f, 0.095f, 0.22f);     // panels: deep indigo
        static readonly Color TextWarm = new Color(0.97f, 0.95f, 0.9f);
        static readonly Color HeroText = new Color(0.16f, 0.09f, 0.02f);

        // The game's own typeface: Nunito (SIL Open Font Licence 1.1; the licence ships beside the
        // files in Resources/Fonts and is shown in Credits). Were the files ever missing: the first
        // of OsFonts the computer has, else Unity's own.
        const string FontPath = "Fonts/Nunito-Regular", BoldPath = "Fonts/Nunito-Bold";
        static readonly string[] OsFonts = { "Trebuchet MS", "Segoe UI", "Verdana" };

        enum Kind { None, Button, Down, Field, FieldOpen, Hero, Selected }

        static GUISkin s_skin;
        static Texture2D s_mButton, s_mDown, s_mField, s_mFieldOpen, s_mHero, s_mSelected;
        static Texture2D s_shade, s_bodyButton, s_bodyHover, s_bodyDown, s_bodyHero, s_bodyHeroHover, s_vignette;
        static readonly List<Object> s_made = new List<Object>();

        static MazeWorld s_world;
        static float s_nextLook;
        static Color s_accent = Gold;
        static int s_accentFrame = -1;

        // (Play mode can start without reloading scripts: the skin and its textures are made afresh.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var o in s_made)
                if (o != null) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
            s_made.Clear();
            s_skin = null; s_world = null; s_nextLook = 0f; s_accent = Gold; s_accentFrame = -1;
            s_regular = null; s_bold = null; s_regularNames = null; s_boldNames = null; s_scriptFonts = null; s_scriptSet = false;
            TestPointer = null; TestHeld = false;
        }

        /// <summary>
        /// Test hook: treat this point (interface units) as the mouse, pressed or not, to look at the
        /// hover and pressed looks without moving the real mouse. Null in normal play.
        /// </summary>
        public static Vector2? TestPointer;
        public static bool TestHeld;

        // ---------------- The skin ----------------

        /// <summary>Called by UiScale.Begin, inside OnGUI: the game's skin is the current one from here on.</summary>
        internal static void Use()
        {
            if (s_skin == null) Build();
            GUI.skin = s_skin;
        }

        static void Build()
        {
            s_mButton = Marker("UiButton"); s_mDown = Marker("UiButtonDown"); s_mField = Marker("UiField");
            s_mFieldOpen = Marker("UiFieldOpen"); s_mHero = Marker("UiHero"); s_mSelected = Marker("UiSelected");
            s_shade = Ramp(Color.white, new Color(0.56f, 0.56f, 0.6f), 0f);
            s_bodyButton = Ramp(new Color(0.29f, 0.26f, 0.54f), new Color(0.19f, 0.17f, 0.38f), 0.10f);
            s_bodyHover = Ramp(new Color(0.40f, 0.36f, 0.72f), new Color(0.27f, 0.24f, 0.52f), 0.14f);
            s_bodyDown = Ramp(new Color(0.13f, 0.11f, 0.27f), new Color(0.18f, 0.16f, 0.35f), 0f);
            s_bodyHero = Ramp(new Color(1f, 0.86f, 0.36f), new Color(0.97f, 0.6f, 0.14f), 0.25f);
            s_bodyHeroHover = Ramp(new Color(1f, 0.93f, 0.55f), new Color(1f, 0.69f, 0.2f), 0.3f);
            s_vignette = Vignette();

            s_skin = Object.Instantiate(GUI.skin); // (Unity's own: each OnGUI starts with it)
            s_skin.name = "LenticularSkin";
            s_made.Add(s_skin);
            _ = Loc.Current; // (the language in use: its letters may need the computer's fonts)
            var font = LoadFont();
            if (font != null) s_skin.font = font;

            var b = s_skin.button;
            Mark(b, s_mButton);
            b.active.background = b.onActive.background = s_mDown;
            b.border = new RectOffset(0, 0, 0, 0);
            b.normal.textColor = b.onNormal.textColor = b.focused.textColor = TextWarm;
            b.hover.textColor = b.onHover.textColor = b.active.textColor = b.onActive.textColor = Color.white;

            var f = s_skin.textField;
            Mark(f, s_mField);
            f.border = new RectOffset(0, 0, 0, 0);
            f.normal.textColor = TextWarm;
            f.hover.textColor = f.focused.textColor = Color.white;
            s_skin.settings.cursorColor = Color.white;
            s_skin.settings.selectionColor = new Color(0.45f, 0.4f, 0.95f, 0.65f);

            // Scroll bars: a slim rounded thumb on a faint track, no arrow buttons.
            var track = Pill(new Color(1f, 1f, 1f, 0.07f));
            var thumb = Pill(new Color(0.62f, 0.56f, 1f, 0.8f));
            var thumbLit = Pill(new Color(0.78f, 0.74f, 1f, 0.95f));
            foreach (var bar in new[] { s_skin.verticalScrollbar, s_skin.horizontalScrollbar })
            {
                Mark(bar, track);
                bar.border = new RectOffset(7, 7, 7, 7);
            }
            foreach (var th in new[] { s_skin.verticalScrollbarThumb, s_skin.horizontalScrollbarThumb })
            {
                Mark(th, thumb);
                th.hover.background = th.active.background = thumbLit;
                th.border = new RectOffset(7, 7, 7, 7);
            }
            foreach (var arrow in new[] { s_skin.verticalScrollbarUpButton, s_skin.verticalScrollbarDownButton, s_skin.horizontalScrollbarLeftButton, s_skin.horizontalScrollbarRightButton })
            {
                Mark(arrow, null);
                arrow.fixedWidth = arrow.fixedHeight = 0f;
            }
        }

        // (Kept for as long as the scripts stay loaded, never destroyed: Unity holds on to an operating
        // system font it has handed out, and warns about a dangling reference if it goes.)
        static Font s_osFont;

        static Font s_regular, s_bold;

        /// <summary>
        /// Bold text in the game's typeface uses its real bold font. (Unity doesn't find a bundled
        /// family's bold file by itself: asked for bold, it thickens the regular letters.) A style
        /// that asks for bold is switched over, once, the first time it's used: every label
        /// (TextFit.Label), button (PadNav.Button) and text box (OnScreenKeyboard.TextBox) passes
        /// through here; a script that draws with GUI.Label directly calls it on its styles.
        /// </summary>
        public static void Face(GUIStyle style)
        {
            if ((object)s_bold == null || style == null) return;
            var asked = style.fontStyle;
            if (asked != FontStyle.Bold && asked != FontStyle.BoldAndItalic) return;
            var font = style.font;
            if ((object)font != null && !ReferenceEquals(font, s_regular) && !ReferenceEquals(font, s_bold)) return; // (another typeface: left alone)
            style.font = s_bold;
            style.fontStyle = asked == FontStyle.Bold ? FontStyle.Normal : FontStyle.Italic;
        }

        // The typeface's own family names (as imported), and the computer's fonts added after them
        // for the language in use.
        static string[] s_regularNames, s_boldNames, s_scriptFonts;
        static bool s_scriptSet;

        /// <summary>
        /// The language in use is written in letters the game's typeface doesn't have (Chinese,
        /// Japanese, Korean): these fonts of the computer's, best first, supply them. Latin letters
        /// and digits stay in the game's typeface. Null: no extra fonts (Unity's usual fallbacks).
        /// </summary>
        public static void UseScript(string[] osFonts)
        {
            s_scriptFonts = osFonts;
            s_scriptSet = false;
            ApplyScript();
        }

        static void ApplyScript()
        {
            if (s_scriptSet || (object)s_regular == null) return;
            s_scriptSet = true;
            if (s_regularNames == null)
            {
                // (Only the first name is the typeface's own: in the Editor the font keeps the names a
                // language added in an earlier Play session.)
                s_regularNames = OwnName(s_regular);
                s_boldNames = (object)s_bold != null ? OwnName(s_bold) : new string[0];
            }
            string[] extra = Installed(s_scriptFonts);
            s_regular.fontNames = Joined(s_regularNames, extra, null);
            if ((object)s_bold != null) s_bold.fontNames = Joined(s_boldNames, extra, " Bold");
        }

        static string[] OwnName(Font font)
        {
            var names = font.fontNames;
            return names != null && names.Length > 0 ? new[] { names[0] } : new string[0];
        }

        // The ones of these fonts this computer has (none: the list as given, for Unity to try).
        static string[] Installed(string[] wanted)
        {
            if (wanted == null) return new string[0];
            try
            {
                var have = new HashSet<string>(Font.GetOSInstalledFontNames(), System.StringComparer.OrdinalIgnoreCase);
                var found = new List<string>();
                foreach (var name in wanted) if (have.Contains(name)) found.Add(name);
                if (found.Count > 0) return found.ToArray();
            }
            catch (System.Exception) { /* (no font list on this system) */ }
            return wanted;
        }

        static string[] Joined(string[] own, string[] extra, string boldSuffix)
        {
            var all = new List<string>(own);
            // (The bold of each font first, where the computer has one, then the font itself.)
            foreach (var name in extra)
            {
                if (boldSuffix != null) all.Add(name + boldSuffix);
                all.Add(name);
            }
            return all.ToArray();
        }

        static Font LoadFont()
        {
            s_regular = Resources.Load<Font>(FontPath);
            s_bold = s_regular != null ? Resources.Load<Font>(BoldPath) : null;
            s_regularNames = null; s_scriptSet = false;
            ApplyScript();
            if (s_regular != null) return s_regular;
            if (s_osFont != null) return s_osFont;
            try
            {
                var have = new HashSet<string>(Font.GetOSInstalledFontNames());
                foreach (var name in OsFonts)
                {
                    if (!have.Contains(name)) continue;
                    var font = Font.CreateDynamicFontFromOSFont(name, 18);
                    if (font == null) continue;
                    s_osFont = font;
                    return font;
                }
            }
            catch (System.Exception) { /* (no font list on this system: Unity's own typeface) */ }
            return null;
        }

        static void Mark(GUIStyle style, Texture2D tex)
        {
            foreach (var st in new[] { style.normal, style.hover, style.active, style.focused, style.onNormal, style.onHover, style.onActive, style.onFocused })
            {
                st.background = tex;
#if UNITY_EDITOR
                st.scaledBackgrounds = new Texture2D[0]; // (Unity's high-DPI versions of the old backgrounds: an Editor-only property, not in player builds)
#endif
            }
        }

        /// <summary>This button style is the page's main action: gold, with dark text.</summary>
        public static GUIStyle Hero(GUIStyle style)
        {
            Mark(style, s_mHero);
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = HeroText;
            return style;
        }

        /// <summary>This button style is the chosen one of a set: a gold edge.</summary>
        public static GUIStyle Selected(GUIStyle style) { Mark(style, s_mSelected); return style; }

        /// <summary>This style is a box that holds a choice or typed text: set in, darker than the panel.</summary>
        public static GUIStyle Field(GUIStyle style) { Mark(style, s_mField); return style; }

        /// <summary>A choice box whose list is open (or that is waiting for a key): edged in the dimension's colour.</summary>
        public static GUIStyle FieldOpen(GUIStyle style) { Mark(style, s_mFieldOpen); return style; }

        static Kind KindOf(GUIStyle style)
        {
            var bg = style.normal.background;
            if ((object)bg == null) return Kind.None;
            if (ReferenceEquals(bg, s_mButton)) return Kind.Button;
            if (ReferenceEquals(bg, s_mField)) return Kind.Field;
            if (ReferenceEquals(bg, s_mHero)) return Kind.Hero;
            if (ReferenceEquals(bg, s_mSelected)) return Kind.Selected;
            if (ReferenceEquals(bg, s_mFieldOpen)) return Kind.FieldOpen;
            if (ReferenceEquals(bg, s_mDown)) return Kind.Down;
            return Kind.None;
        }

        // ---------------- Controls ----------------

        /// <summary>
        /// Paint a button's or text box's backing, before the control itself draws its text. Does
        /// nothing for a style that isn't one of the skin's (GUIStyle.none, a label used as a button).
        /// </summary>
        public static void Back(Rect r, GUIStyle style, bool focused = false)
        {
            Face(style); // (bold text: the real bold font)
            var ev = Event.current;
            if (ev == null || ev.type != EventType.Repaint || style == null || s_skin == null) return;
            var kind = KindOf(style);
            if (kind == Kind.None) return;

            bool on = GUI.enabled;
            // (With a controller the highlight is PadHost's gold ring, not wherever the mouse was left.)
            bool test = TestPointer.HasValue;
            bool hover = on && (test || !PadInput.UsingGamepad) && r.Contains(test ? TestPointer.Value : ev.mousePosition);
            bool held = hover && (test ? TestHeld : Mouse.current != null && Mouse.current.leftButton.isPressed);
            float a = on ? 1f : 0.45f;
            float h = Mathf.Min(r.width, r.height);

            if (kind == Kind.Field || kind == Kind.FieldOpen)
            {
                float fr = Mathf.Min(9f, h * 0.3f);
                bool lit = kind == Kind.FieldOpen || focused;
                Round(r, new Color(0.035f, 0.03f, 0.09f, (lit ? 0.92f : 0.8f) * a), fr);
                if (hover && !lit) Round(r, new Color(1f, 1f, 1f, 0.05f), fr);
                Ring(r, lit ? A(Accent, 0.95f) : hover ? A(Accent, 0.7f) : new Color(1f, 1f, 1f, 0.17f * a), UiScale.Hair(lit ? 2f : 1.5f), fr);
                return;
            }

            float rad = Mathf.Min(12f, h * 0.3f);
            bool down = held || kind == Kind.Down;
            bool hero = kind == Kind.Hero;
            if (!down) Round(new Rect(r.x + 1f, r.y + 3f, r.width - 2f, r.height), new Color(0f, 0f, 0f, 0.3f * a), rad); // a soft shadow under it
            var body = down ? (hero ? s_bodyHero : s_bodyDown) : hero ? (hover ? s_bodyHeroHover : s_bodyHero) : hover ? s_bodyHover : s_bodyButton;
            Tex(r, body, new Color(1f, 1f, 1f, a), rad);
            if (kind == Kind.Selected) Round(r, A(Gold, 0.12f * a), rad);
            Color edge = kind == Kind.Selected ? A(Gold, 0.95f * a)
                : hero ? new Color(1f, 0.98f, 0.85f, 0.6f * a)
                : hover || kind == Kind.Down ? A(Accent, 0.95f)
                : new Color(1f, 1f, 1f, 0.14f * a);
            Ring(r, edge, UiScale.Hair(kind == Kind.Selected ? 2f : 1.5f), rad);
            if (hover && !held)
            {
                // A halo that breathes while the mouse is on it.
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
                Ring(Grow(r, 3f), A(hero ? Gold : Accent, 0.2f + 0.22f * pulse), 2.5f, rad + 3f);
            }
        }

        /// <summary>The controller's highlight around a control (screen pixels; the GUI matrix is identity).</summary>
        public static void FocusRing(Rect screen, float thickness, Color c) =>
            Ring(screen, c, thickness, Mathf.Min(14f * UiScale.Factor, Mathf.Min(screen.width, screen.height) * 0.32f));

        // ---------------- Backings ----------------

        /// <summary>
        /// A panel behind a group of controls or a HUD readout: rounded, indigo, lighter at the top.
        /// <paramref name="c"/> is the flat colour it replaces: its alpha is kept, and a tint (the
        /// arcade modes' panels) shows through.
        /// </summary>
        public static void Panel(Rect r, Color c)
        {
            if (!Painting) return;
            float rad = Radius(r);
            // Indigo is lighter than the black it replaces, so: a little more solid, and the see-through
            // ones (HUD readouts over the bright maze) darker, to keep their text as easy to read.
            float a = 1f - (1f - c.a) * 0.8f;
            var ink = InkFor(c) * Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(0.55f, 0.85f, c.a));
            Tex(r, s_shade, A(ink, a), rad);
            Ring(r, new Color(1f, 1f, 1f, 0.11f * Mathf.Clamp01(c.a * 1.3f)), UiScale.Hair(1.5f), rad);
            if (c.a >= 0.65f) Pills(r);
        }

        /// <summary>A card you pick from a set (Appearance page): a dark face in a frame, gold when it's the chosen one.</summary>
        public static void Tile(Rect r, Color c, bool selected)
        {
            if (!Painting) return;
            float rad = Radius(r);
            Round(Grow(r, 3f), selected ? Gold : new Color(1f, 1f, 1f, 0.22f), rad + 3f);
            Tex(r, s_shade, A(InkFor(c) * 0.8f, 1f), rad);
        }

        /// <summary>A window over the page: a panel with a gold edge and a shadow.</summary>
        public static void Window(Rect r, Color c)
        {
            if (!Painting) return;
            float rad = Radius(r);
            Round(new Rect(r.x - 10f, r.y - 2f, r.width + 20f, r.height + 20f), new Color(0f, 0f, 0f, 0.16f), rad + 10f);
            Round(new Rect(r.x - 4f, r.y + 2f, r.width + 8f, r.height + 8f), new Color(0f, 0f, 0f, 0.22f), rad + 4f);
            Tex(r, s_shade, A(InkFor(c), c.a), rad);
            Ring(Grow(r, 2f), A(Gold, 0.85f), UiScale.Hair(2f), rad + 2f);
            Pills(r);
        }

        /// <summary>A card on a page (the Challenges page's): a panel with a faint gold edge.</summary>
        public static void Card(Rect r, Color c)
        {
            if (!Painting) return;
            float rad = Radius(r);
            Tex(r, s_shade, A(InkFor(c), c.a), rad);
            Ring(Grow(r, 1f), A(Gold, 0.5f), UiScale.Hair(1.5f), rad + 1f);
        }

        /// <summary>An open drop-down list.</summary>
        public static void Popup(Rect r, Color c)
        {
            if (!Painting) return;
            const float rad = 9f;
            Round(new Rect(r.x - 3f, r.y + 2f, r.width + 6f, r.height + 6f), new Color(0f, 0f, 0f, 0.3f), rad + 3f);
            Round(r, A(InkFor(c) * 0.8f, c.a), rad);
            Ring(Grow(r, 1.5f), A(Gold, 0.85f), UiScale.Hair(1.5f), rad + 1.5f);
        }

        /// <summary>A highlighted row in a list (under the mouse, or the chosen one).</summary>
        public static void Row(Rect r, Color c)
        {
            if (!Painting) return;
            Round(new Rect(r.x + 3f, r.y + 1f, r.width - 6f, r.height - 2f), c, Mathf.Min(7f, r.height * 0.3f));
        }

        /// <summary>A filled rounded shape in any colour (bars, chips, tags).</summary>
        public static void Chip(Rect r, Color c, float radius)
        {
            if (!Painting) return;
            Round(r, c, Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f));
        }

        /// <summary>A rounded outline in any colour.</summary>
        public static void Outline(Rect r, Color c, float width, float radius)
        {
            if (!Painting) return;
            Ring(r, c, UiScale.Hair(width), radius);
        }

        /// <summary>The dimming behind a whole page: darker at the screen's edges, so the maze still shows in the middle.</summary>
        public static void Backdrop(float alpha)
        {
            if (!Painting) return;
            var old = GUI.color;
            GUI.color = new Color(0.03f, 0.02f, 0.07f, Mathf.Clamp01(alpha * 1.18f)) * new Color(1f, 1f, 1f, old.a);
            GUI.DrawTexture(new Rect(0f, 0f, UiScale.W, UiScale.H), s_vignette, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        // ---------------- The dimension on show ----------------

        static MazeWorld World
        {
            get
            {
                if (s_world == null && Time.unscaledTime >= s_nextLook)
                {
                    s_nextLook = Time.unscaledTime + 1f;
                    s_world = Object.FindAnyObjectByType<MazeWorld>();
                }
                return s_world;
            }
        }

        /// <summary>The current dimension's colour, bright enough to read on a dark panel (it glides when the dimension changes).</summary>
        public static Color Accent
        {
            get
            {
                if (s_accentFrame == Time.frameCount) return s_accent;
                s_accentFrame = Time.frameCount;
                var target = Gold;
                var w = World;
                if (w != null && w.universes != null && w.universes.universes.Length > 0) target = Lively(w.universes.CurrentUniverse.color);
                s_accent = Color.Lerp(s_accent, target, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
                s_accent.a = 1f;
                return s_accent;
            }
        }

        static Color Lively(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Min(s, 0.78f), Mathf.Max(v, 0.92f));
        }

        // A row of small pills in the dimensions' colours along the top of a big panel; the current
        // dimension's is lit, so it hops along as the dimension changes.
        static void Pills(Rect r)
        {
            if (r.width < 420f || r.height < 200f) return;
            var w = World;
            if (w == null || w.universes == null) return;
            var u = w.universes.universes;
            int n = Mathf.Min(w.universes.ActiveCount, u.Length);
            if (n < 2) return;
            int cur = w.universes.Current;
            const float pw = 18f, gap = 5f, ph = 4f;
            float x = r.center.x - (n * pw + (n - 1) * gap) / 2f, y = r.y + 6f;
            for (int i = 0; i < n; i++)
            {
                var c = Lively(u[i].color);
                var p = new Rect(x + i * (pw + gap), y, pw, ph);
                if (i == cur)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                    Round(Grow(p, 3f), A(c, 0.22f + 0.14f * pulse), 5f);
                    Round(Grow(p, 1f), c, 3f);
                }
                else Round(p, A(c, 0.5f), 2f);
            }
        }

        // ---------------- Drawing ----------------

        static bool Painting => Event.current != null && Event.current.type == EventType.Repaint && s_skin != null;

        static float Radius(Rect r) => Mathf.Clamp(Mathf.Min(r.width, r.height) * 0.22f, 4f, 20f);

        static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + 2f * by, r.height + 2f * by);

        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // The panel's ink for the flat colour it replaces: plain black / near-black becomes indigo; a
        // tinted one (the arcade modes' results panels) keeps its hue, lifted so it isn't just black.
        static Color InkFor(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            if (max - min < 0.015f || max <= 0f) return Ink;
            var lifted = c * (0.2f / max);
            return Color.Lerp(Ink, lifted, 0.55f);
        }

        static void Round(Rect r, Color c, float radius) => Tex(r, Texture2D.whiteTexture, c, radius);

        static void Tex(Rect r, Texture tex, Color c, float radius)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true, 0f, c * GUI.color, 0f, Mathf.Max(0.01f, radius));
        }

        static void Ring(Rect r, Color c, float width, float radius)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c * GUI.color, width, Mathf.Max(0.01f, radius));
        }

        // ---------------- Textures (made once) ----------------

        static Texture2D Make(int w, int h, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = name };
            s_made.Add(tex);
            return tex;
        }

        static Texture2D Marker(string name)
        {
            var tex = Make(1, 1, name);
            tex.SetPixel(0, 0, Color.clear);
            tex.Apply();
            return tex;
        }

        /// <summary>Top colour to bottom colour, with a light sheen across the top edge.</summary>
        static Texture2D Ramp(Color top, Color bottom, float sheen)
        {
            const int h = 48;
            var tex = Make(2, h, "UiRamp");
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f);                                  // 0 at the bottom, 1 at the top
                var c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, t));
                c = Color.Lerp(c, Color.white, sheen * Mathf.InverseLerp(0.8f, 1f, t));
                c.a = 1f;
                tex.SetPixel(0, y, c);
                tex.SetPixel(1, y, c);
            }
            tex.Apply();
            return tex;
        }

        /// <summary>A filled circle (stretched by a style's border into a pill).</summary>
        static Texture2D Pill(Color c)
        {
            const int n = 16;
            var tex = Make(n, n, "UiPill");
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                tex.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(n * 0.5f - 1f - d + 0.5f)));
            }
            tex.Apply();
            return tex;
        }

        static Texture2D Vignette()
        {
            const int n = 64;
            var tex = Make(n, n, "UiVignette");
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                float d = p.magnitude / 1.41421f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0.15f, 1f, d))));
            }
            tex.Apply();
            return tex;
        }
    }
}
