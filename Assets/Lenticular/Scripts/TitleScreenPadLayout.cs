using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Controls > CONTROLLER LAYOUT: the controller's fixed layout (see PadInput) as a yellow wire
    /// drawing with a label on every control, for the controller picked in the drop-down (it starts on
    /// the kind in use). The labels follow the controller map (PadMap); MAP CONTROLLER (TitleScreenPadMap.cs) changes it, on the page of the controller in use only.
    /// </summary>
    public partial class TitleScreen
    {
        bool _padLayoutWindow, _padKindList;
        PadKind _padLayoutKind;
        GUIStyle _padLabelL, _padLabelR, _padLetter, _padNote;

        static readonly string[] PadKindNames = { Loc.Mark("XBOX CONTROLLER"), Loc.Mark("PLAYSTATION CONTROLLER"), Loc.Mark("STEAM DECK") };

        public bool PadLayoutOpen => _padLayoutWindow;

        void OpenPadLayout()
        {
            _padLayoutWindow = true;
            _padKindList = false;
            _padLayoutKind = PadInput.Kind;
        }

        /// <summary>Esc / B: the open list first, then the window. True if it did something.</summary>
        bool PadLayoutBack()
        {
            if (_padMapWindow) { if (_padCapturing.HasValue) StopPadCapture(); else ClosePadMap(); return true; }   // (mapping: stop waiting, then back to the layout)
            if (_padKindList) { _padKindList = false; return true; }
            if (_padLayoutWindow) { _padLayoutWindow = false; return true; }
            return false;
        }

        Texture2D _discTex;

        /// <summary>
        /// The right-stick diagram: the stick from above with an arrow each way, each arrow ending at the
        /// dimension it shifts to (in its colour, numbered as on the map), 5 in the middle for the click.
        /// </summary>
        // The right-stick panel's heading and note, and where they go (the note fills the space under the diagram).
        static readonly string StickHeading = Loc.Mark("RIGHT STICK  ·  SHIFTING DIMENSION");
        GUIStyle _padHeading;
        string StickNote()
        {
            string lb = Loc.Upper(PadInput.Name(PadControl.LB, _padLayoutKind)), rb = Loc.Upper(PadInput.Name(PadControl.RB, _padLayoutKind));
            return Loc.T("FLICK THE RIGHT STICK FROM THE MIDDLE TOWARD A NUMBER TO SHIFT INTO THAT DIMENSION. THEY'RE LAID OUT LIKE A NUMBER PAD. CLICK THE STICK FOR 5.\n\n") +
                   Loc.F($"FEWER DIMENSIONS: EVERY NUMBER STAYS IN ITS PLACE (WITH 3, FLICK DOWN-LEFT, DOWN OR DOWN-RIGHT).  {lb} STEPS TO THE PREVIOUS ONE, {rb} TO THE NEXT.");
        }
        static Rect StickBox(Rect panel) { float side = Mathf.Min(panel.width - 60f, panel.height - 260f); return new Rect(panel.center.x - side / 2f, panel.y + 42f, side, side); }
        static Rect StickNoteRect(Rect panel) { var box = StickBox(panel); return new Rect(panel.x, box.yMax + 14f, panel.width, panel.yMax - box.yMax - 14f); }

        bool StickTextFits(Rect panel, int size)
        {
            if (_padHeading == null) _padHeading = new GUIStyle(_padNote) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontStyle = FontStyle.Bold };
            _padHeading.fontSize = size;
            if (_padHeading.CalcSize(new GUIContent(Loc.T(StickHeading))).x > panel.width) return false;
            var note = StickNoteRect(panel);
            return _padNote.CalcHeight(new GUIContent(StickNote()), note.width) <= note.height;
        }

        void DrawStickDiagram(Rect panel, int textSize)
        {
            Fill(new Rect(panel.x - 12f, panel.y + 10f, UiScale.Hair(2f), panel.height - 20f), new Color(1f, 0.82f, 0.25f, 0.35f));
            StickTextFits(panel, textSize); // (sizes the heading style)
            _padHeading.normal.textColor = Gold;
            TextFit.Label(new Rect(panel.x, panel.y, panel.width, 30f), Loc.T(StickHeading), _padHeading);
            var box = StickBox(panel);
            float side = box.width;
            float u = side / PadArt.StickW;
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(box, PadArt.StickDiagram(), ScaleMode.StretchToFill, true);

            if (_discTex == null)
            {
                const int n = 64;
                _discTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                        px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(n / 2f - 1f - d));
                    }
                _discTex.SetPixels(px);
                _discTex.Apply();
            }
            var pal = Palettes.Get(world != null ? world.PaletteIndex : 0);
            var num = new GUIStyle(_padLetter) { fontSize = Mathf.Max(12, Mathf.RoundToInt(30f * u)) };
            float r = 38f * u;
            for (int d = 1; d <= 9; d++)
            {
                // Each spot is a flick direction (or the click, in the middle): the number is the dimension the map
                // puts on it now (keypad style by default); a spot with no dimension stays empty.
                var spot = PadMap.Default(PadAction.Dimension1 + (d - 1));
                int shown = 0;
                for (int k = 0; k < 9; k++) if (PadMap.Get(_padLayoutKind, PadAction.Dimension1 + k) == spot) { shown = k + 1; break; }
                if (shown == 0) continue;
                var at = PadArt.StickBadge(d);
                var c = new Vector2(box.x + at.x * u, box.y + at.y * u);
                var disc = new Rect(c.x - r, c.y - r, 2f * r, 2f * r);
                var col = pal.colors[shown - 1];
                var old = GUI.color;
                if (d == 5) { GUI.color = new Color(0.06f, 0.06f, 0.09f, 1f); GUI.DrawTexture(new Rect(disc.x - 3f, disc.y - 3f, disc.width + 6f, disc.height + 6f), _discTex); }
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(disc.x - 2f, disc.y - 2f, disc.width + 4f, disc.height + 4f), _discTex);
                GUI.color = col;
                GUI.DrawTexture(disc, _discTex);
                GUI.color = old;
                float lum = 0.2126f * col.r + 0.7152f * col.g + 0.0722f * col.b;
                num.normal.textColor = lum > 0.55f ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
                TextFit.Label(disc, shown.ToString(), num);
            }

            TextFit.Label(StickNoteRect(panel), StickNote(), _padNote);
        }

        void DrawPadLayoutWindow()
        {
            if (_padMapWindow) { DrawPadMapWindow(); return; }   // (MAP CONTROLLER, over the layout)
            if (_padLabelL == null)
            {
                _padLabelL = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleRight, richText = true, wordWrap = false, clipping = TextClipping.Overflow };
                _padLabelL.normal.textColor = Color.white;
                _padLabelR = new GUIStyle(_padLabelL) { alignment = TextAnchor.MiddleLeft };
                _padLetter = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
                _padLetter.normal.textColor = Gold;
                _padNote = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.UpperCenter, wordWrap = true };
                _padNote.normal.textColor = new Color(0.8f, 0.8f, 0.85f);
            }

            float w = Mathf.Min(2300f, UiScale.W - 40f), h = Mathf.Min(1000f, UiScale.H - 40f);
            var win = MpWindow(w, h);
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 32f), Loc.T("CONTROLLER LAYOUT"), _label);

            // The controller drop-down.
            var header = new Rect(win.center.x - 170f, win.y + 62f, 340f, 48f);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !_padKindList;
            if (PadNav.Button(header, GUIContent.none, _dropHeader)) _padKindList = true;
            GUI.enabled = wasEnabled;
            _dropText.normal.textColor = Gold;
            TextFit.Label(new Rect(header.x + 14f, header.y, header.width - 40f, header.height), Loc.T(PadKindNames[(int)_padLayoutKind]), _dropText);
            DrawCaret(new Vector2(header.xMax - 18f, header.center.y), _padKindList);

            // Left: the drawing, fitted into the space below, and its labels. Right: the right-stick diagram.
            float stickPanelW = Mathf.Clamp(win.width * 0.27f, 380f, 600f);
            var left = new Rect(win.x + 20f, header.yMax + 16f, win.width - stickPanelW - 60f, win.height - (header.yMax + 16f - win.y) - 150f);
            // (A little margin each side, so the labels beside a wide drawing like the Steam Deck's have room.)
            var area = new Rect(left.x + left.width * 0.06f, left.y, left.width * 0.88f, left.height);
            float k = Mathf.Min(area.width / PadArt.CanvasW, area.height / PadArt.CanvasH);
            var pic = new Rect(area.center.x - PadArt.CanvasW * k / 2f, area.y, PadArt.CanvasW * k, PadArt.CanvasH * k);
            var art = PadArt.Get(_padLayoutKind);
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(pic, art.tex, ScaleMode.StretchToFill, true);
            Vector2 P(Vector2 u) => new Vector2(pic.x + u.x * k, pic.y + u.y * k);
            const int fs = 19; // (the same starting size for every controller, so they all match)
            _padLetter.fontSize = Mathf.Max(10, Mathf.RoundToInt(15f * k / 0.95f));

            // Each label beside the drawing: its box, its text and which way it's aligned.
            var stickPanel = new Rect(left.xMax + 20f, left.y, stickPanelW, left.height);
            var callouts = new System.Collections.Generic.List<(Rect r, GUIContent text, GUIStyle style)>();
            foreach (var c in art.callouts)
            {
                string name = Loc.Upper(PadInput.Name(c.control, _padLayoutKind));
                var at = P(c.label);
                // Side columns: text ends at (left) or starts from (right) the column. Top and bottom rows:
                // left of the controller's middle the text ends just past its leader, right of it it starts there.
                bool alignRight = c.side == PadArt.Side.Left || ((c.side == PadArt.Side.Top || c.side == PadArt.Side.Bottom) && c.label.x < PadArt.CanvasW / 2f);
                float edge = c.side == PadArt.Side.Top || c.side == PadArt.Side.Bottom ? (alignRight ? at.x + 8f * k : at.x - 8f * k) : at.x;
                var r = alignRight ? new Rect(left.x, at.y - 15f, edge - left.x, 30f) : new Rect(edge, at.y - 15f, left.xMax - edge, 30f);
                // (The drawing's own wording is kept in English: translated here. A custom map's comes translated.)
                callouts.Add((r, new GUIContent($"<b><color=#FFD140>{name}</color></b>   {PadMap.LayoutText(_padLayoutKind, c.control) ?? Loc.T(c.text)}"), alignRight ? _padLabelL : _padLabelR));
            }
            string padA = Loc.Upper(PadInput.Name(PadControl.A, _padLayoutKind)), padB = Loc.Upper(PadInput.Name(PadControl.B, _padLayoutKind));
            string menuNote = Loc.F($"IN MENUS: D-PAD OR LEFT STICK TO MOVE, {padA} TO SELECT, {padB} TO GO BACK, RIGHT STICK TO SCROLL.") +
                              (PadMappable ? "  " + Loc.T("MAP CONTROLLER CHANGES WHAT THE CONTROLS DO IN PLAY (MENUS STAY AS THEY ARE).") : "");
            var menuNoteRect = new Rect(win.x + 40f, win.yMax - 142f, win.width - 80f, 56f);

            // One text size for the whole page: the largest at which every label and note fits.
            int size = fs;
            bool Fits(int s)
            {
                _padLabelL.fontSize = _padLabelR.fontSize = _padNote.fontSize = s;
                foreach (var (r, text, style) in callouts) if (style.CalcSize(text).x > r.width) return false;
                if (_padNote.CalcHeight(new GUIContent(menuNote), menuNoteRect.width) > menuNoteRect.height) return false;
                return StickTextFits(stickPanel, s);
            }
            while (size > 10 && !Fits(size)) size--;
            _padLabelL.fontSize = _padLabelR.fontSize = _padNote.fontSize = size;
            foreach (var (r, text, style) in callouts) TextFit.Label(r, text, style);
            _padLetter.fontSize = Mathf.Max(9, Mathf.RoundToInt(15f * k / 0.95f * art.letterSize));
            foreach (var l in art.letters)
            {
                var at = P(l.at);
                TextFit.Label(new Rect(at.x - 15f, at.y - 15f, 30f, 30f), l.text, _padLetter);
            }

            DrawStickDiagram(stickPanel, size);

            TextFit.Label(menuNoteRect, menuNote, _padNote);

            GUI.enabled = wasEnabled && !_padKindList;
            // MAP CONTROLLER: only on the page of the controller in use (user's rule: hidden on the others).
            if (PadMappable)
            {
                if (PadNav.Button(new Rect(win.center.x - 280f, win.yMax - 82f, 260f, 56f), Loc.T("MAP CONTROLLER"), _midButton)) OpenPadMap();
                if (PadNav.Button(new Rect(win.center.x + 20f, win.yMax - 82f, 260f, 56f), Loc.T("CLOSE"), _bigButton)) _padLayoutWindow = false;
            }
            else if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 82f, 220f, 56f), Loc.T("CLOSE"), _bigButton)) _padLayoutWindow = false;
            GUI.enabled = wasEnabled;

            // The open list, over everything.
            if (_padKindList)
            {
                PadNav.BeginLayer();
                var list = new Rect(header.x, header.yMax + 4f, header.width, PadKindNames.Length * 52f + 8f);
                UiLook.Popup(list, new Color(0.06f, 0.06f, 0.09f, 0.97f));
                for (int i = 0; i < PadKindNames.Length; i++)
                {
                    var r = new Rect(list.x + 4f, list.y + 4f + i * 52f, list.width - 8f, 48f);
                    if (PadNav.Button(r, Loc.T(PadKindNames[i]), i == (int)_padLayoutKind ? _midButton : _midButton)) { _padLayoutKind = (PadKind)i; _padKindList = false; }
                }
                // A click anywhere else closes the list.
                var ev = Event.current;
                if (ev.type == EventType.MouseDown && !list.Contains(ev.mousePosition)) { _padKindList = false; ev.Use(); }
            }
            SwallowOutside(win);
        }
    }
}
