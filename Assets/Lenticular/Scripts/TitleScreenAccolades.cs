using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The Accolades window (Leaderboards → ACCOLADES): a player's earned titles shown as military
    /// style ribbons, three to a row, top to bottom and left to right in the order they were earned.
    /// Yours by default; the box at the top left looks up another player by Steam ID. Clicking a
    /// ribbon opens a small pop-up with the day it was earned and what earned it.
    /// (The ribbons are plain placeholders for now: their designs come next.)
    /// </summary>
    public partial class TitleScreen
    {
        string _accSearch = "";
        bool _accFocus;
        Vector2 _accScroll;
        int _accPopup = -1;   // the ribbon whose pop-up is open (-1 none)
        const string AccSearchField = "AccoladeSearchField";

        public void OpenAccolades()
        {
            _openDropdown = -1;
            _lbPage = LbPage.Accolades;
            _accPopup = -1;
            _accScroll = Vector2.zero;
            _accFocus = false;
            _accFromRecent = false;
            Accolades.ShowMine();
        }

        void AccoladesBack()
        {
            if (_accPopup >= 0) _accPopup = -1;
            else if (!AccoladesBackToRecent()) _lbPage = LbPage.Choose;   // (opened from recent opponents: back there)
        }

        void SearchAccolades()
        {
            if (_accSearch.Trim().Length == 0) return;
            _accPopup = -1;
            _accScroll = Vector2.zero;
            Accolades.Search(_accSearch);
        }

        void DrawAccolades()
        {
            float h = Mathf.Min(UiScale.H - 60f, 880f);
            var win = MpWindow(1120f, h);
            bool popup = _accPopup >= 0 && _accPopup < Accolades.Shown.Count;
            if (popup) GUI.enabled = false;

            // Top left: look up a player by Steam ID.
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(win.x + 24f, win.y + 14f, 300f, 20f), Loc.T("STEAM ID"), _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;
            var field = new Rect(win.x + 24f, win.y + 36f, 300f, 46f);
            int oldField = _seedField.fontSize;
            _seedField.fontSize = 20;
            // (Digits only: a Steam ID is a 17-digit number.)
            string typed = OnScreenKeyboard.TextBox(field, _accSearch, 20, _seedField, AccSearchField, Loc.T("STEAM ID"), numeric: true);
            _seedField.fontSize = oldField;
            var digits = new System.Text.StringBuilder();
            foreach (char ch in typed) if (char.IsDigit(ch)) digits.Append(ch);
            _accSearch = digits.ToString();
            if (_accFocus && Event.current.type == EventType.Repaint) { GUI.FocusControl(AccSearchField); _accFocus = false; }
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && _accSearch.Length > 0 && !Accolades.Busy;
            if (PadNav.Button(new Rect(field.xMax + 10f, field.y, 120f, field.height), Loc.T("SEARCH"), _midButton)) SearchAccolades();
            GUI.enabled = wasEnabled;
            if (!Accolades.ShowingMine && PadNav.Button(new Rect(field.xMax + 140f, field.y, 120f, field.height), Loc.T("MINE"), _midButton))
            {
                _accScroll = Vector2.zero;
                Accolades.ShowMine();
            }

            // The heading: whose ribbons (large, centred), then how many.
            int oldLabel = _label.fontSize;
            _label.fontSize = 40;
            TextFit.Label(new Rect(win.x + 20f, win.y + 92f, win.width - 40f, 52f), Loc.Keep(Accolades.ShownName), _label); // (a player's name)
            _label.fontSize = oldLabel;
            _seedInfo.normal.textColor = Gold;
            int count = Accolades.Shown.Count;
            string sub = (Accolades.ShowingMine ? Loc.T("YOUR ACCOLADES") : Loc.T("ACCOLADES"))
                + (Accolades.Busy ? "" : "   ·   " + (count == 1 ? Loc.F($"{count} ribbon") : Loc.F($"{count} ribbons")));
            TextFit.Label(new Rect(win.x + 20f, win.y + 146f, win.width - 40f, 24f), sub, _seedInfo);
            if (Accolades.Note.Length > 0)
            {
                _seedInfo.normal.textColor = Accolades.Busy ? SteamBlue : Grey;
                TextFit.Label(new Rect(win.x + 20f, win.y + 172f, win.width - 40f, 24f), Accolades.Note, _seedInfo);
            }

            // The ribbons: three to a row, with room between the rows (scrolling when there are many).
            const int cols = 3;
            const float ribbonH = 64f, labelH = 26f, rowGap = 34f, colGap = 36f;
            var view = new Rect(win.x + 30f, win.y + 204f, win.width - 60f, win.height - 204f - 96f);
            float cellW = (view.width - 20f - (cols - 1) * colGap) / cols;
            int rows = (Accolades.Shown.Count + cols - 1) / cols;
            float rowH = ribbonH + labelH + rowGap;
            var content = new Rect(0f, 0f, view.width - 20f, Mathf.Max(view.height, rows * rowH));
            // The controller's highlight and A press, recorded outside the scroll view (Unity places
            // points inside one wrongly when the interface is scaled): each ribbon's showing part.
            int padPicked = -1;
            for (int i = 0; i < Accolades.Shown.Count; i++)
            {
                var cell = new Rect(view.x + (i % cols) * (cellW + colGap) - _accScroll.x, view.y + (i / cols) * rowH + 8f - _accScroll.y, cellW, ribbonH + labelH);
                var shown = Rect.MinMaxRect(cell.x, Mathf.Max(cell.y, view.y), cell.xMax, Mathf.Min(cell.yMax, view.yMax));
                if (shown.height < cell.height * 0.5f) continue;
                if (PadNav.Clicked(shown)) padPicked = i;
            }
            if (padPicked >= 0) _accPopup = padPicked;
            _accScroll = GUI.BeginScrollView(view, _accScroll, content, false, false);
            var ev = Event.current;
            for (int i = 0; i < Accolades.Shown.Count; i++)
            {
                var a = Accolades.Shown[i];
                float x = (i % cols) * (cellW + colGap), y = (i / cols) * rowH + 8f;
                float rw = ribbonH * RibbonArt.W / RibbonArt.H;
                var ribbon = new Rect(x + (cellW - rw) * 0.5f, y, rw, ribbonH);
                bool hover = GUI.enabled && new Rect(x, y, cellW, ribbonH + labelH).Contains(ev.mousePosition);
                if (hover) Fill(new Rect(x, y - 6f, cellW, ribbonH + labelH + 10f), new Color(1f, 1f, 1f, 0.06f));
                DrawRibbon(ribbon, a.id, a.day);
                _rowLabel.alignment = TextAnchor.MiddleCenter;
                int oldSize = _rowLabel.fontSize;
                _rowLabel.fontSize = 16;
                PlayerTitles.Draw(new Rect(x, y + ribbonH + 4f, cellW, labelH), a.id, _rowLabel);
                _rowLabel.fontSize = oldSize;
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                if (hover && ev.type == EventType.MouseDown && ev.button == 0) { _accPopup = i; ev.Use(); }
            }
            GUI.EndScrollView();

            if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 82f, 220f, 56f), Loc.T("BACK"), _bigButton) && !AccoladesBackToRecent()) _lbPage = LbPage.Choose;
            TextFit.Label(new Rect(win.x, win.yMax - 26f, win.width, 20f), Loc.T("Click a ribbon for details  ·  Esc to go back"), _body);
            GUI.enabled = true;
            if (popup) DrawAccoladePopup(Accolades.Shown[_accPopup]);
            SwallowOutside(win);
        }

        /// <summary>The small pop-up for one ribbon: the title, when it was earned, and what earned it.</summary>
        void DrawAccoladePopup(Accolades.Entry a)
        {
            PlayerTitles.TryGet(a.id, out var t);
            var win = MpWindow(600f, 400f);
            const float ph = 96f;
            DrawRibbon(new Rect(win.center.x - ph * RibbonArt.W / RibbonArt.H * 0.5f, win.y + 26f, ph * RibbonArt.W / RibbonArt.H, ph), a.id, a.day);
            int old = _label.fontSize;
            _label.fontSize = 26;
            PlayerTitles.Draw(new Rect(win.x, win.y + 134f, win.width, 40f), a.id, _label);
            _label.fontSize = old;
            _seedInfo.normal.textColor = Gold;
            TextFit.Label(new Rect(win.x + 20f, win.y + 180f, win.width - 40f, 26f), a.id == PlayerTitles.CreatorId ? Loc.T("Lenticular's Creator")
                : a.day < 0 ? Loc.T("Earned an unknown day") : Loc.F($"Earned {Accolades.DateOf(a.day)}"), _seedInfo);
            var how = new GUIStyle(_body) { fontSize = 17, wordWrap = true };
            how.normal.textColor = Color.white;
            // (A listed title's description is English data, translated here; a monthly placing's is made already translated.)
            TextFit.Label(new Rect(win.x + 40f, win.y + 212f, win.width - 80f, 70f), t.tier > 0 ? t.how : Loc.T(t.how ?? ""), how);
            if (PadNav.Button(new Rect(win.center.x - 100f, win.yMax - 78f, 200f, 54f), Loc.T("CLOSE"), _bigButton)) _accPopup = -1;
            SwallowOutside(win);
        }

        /// <summary>A title's ribbon (see <see cref="RibbonArt"/>), with a thin dark mount behind it.</summary>
        void DrawRibbon(Rect r, string id, int day)
        {
            Fill(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(0.02f, 0.02f, 0.03f, 1f));
            RibbonArt.Draw(r, id, day);
        }

        /// <summary>The leaderboards chooser's icon for Accolades: a little ribbon with a medal hanging from it.</summary>
        void DrawRibbonIcon(Rect r)
        {
            DrawRibbon(new Rect(r.x + 6f, r.y + 6f, r.width - 12f, r.height * 0.32f), "grandchampion", -1);
            if (_dot == null) _dot = MakeDot(64);
            var old = GUI.color;
            GUI.color = PodiumGold;
            GUI.DrawTexture(new Rect(r.center.x - 15f, r.y + r.height * 0.48f, 30f, 30f), _dot);
            GUI.color = old;
            Fill(new Rect(r.center.x - 2f, r.y + r.height * 0.38f, 4f, r.height * 0.12f), PodiumGold);
        }
    }
}
