using System;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The Skins window (Maze / Runner / Palette / Titles tabs). Every maze skin and runner in the game is
    /// on it (they all come with the game). Maze and Runner are laid out as
    /// big cards four to a row, one row at a time, with a scroller (scroll wheel or arrows
    /// move a whole row). Palette keeps its small striped tiles; the Standard tile has RESET (back
    /// to the built-in colours) and CUSTOM, which opens a window to pick each dimension's colour
    /// with a colour wheel and a brightness slider.
    /// Also holds the card-row scroller.
    /// </summary>
    public partial class TitleScreen
    {
        // ---------------- Card rows ----------------

        const int CardsPerRow = 4;
        const float CardW = 230f, CardGap = 22f, ScrollBarW = 34f;
        static float CardRowWidth => CardsPerRow * CardW + (CardsPerRow - 1) * CardGap;

        /// <summary>Which row a card list is showing (eased, so rows slide).</summary>
        class RowScroll
        {
            public int row;
            public float eased;
            public void Jump(int r, int rows) => row = Mathf.Clamp(r, 0, Mathf.Max(0, rows - 1));
        }

        /// <summary>
        /// Draw <paramref name="count"/> cards four to a row in <paramref name="view"/> (one row
        /// visible), with a scroller on the right when there's more than one row. The scroll wheel
        /// over <paramref name="wheelArea"/>, the arrows or a click on the track move one row.
        /// </summary>
        void DrawCardRows(Rect view, Rect wheelArea, int count, float cardH, RowScroll st, Action<int, Rect> drawCard, bool interactive = true)
        {
            int rows = Mathf.Max(1, (count + CardsPerRow - 1) / CardsPerRow);
            st.Jump(st.row, rows);
            float rowStep = cardH + 40f;
            var ev = Event.current;

            if (interactive && ev.type == EventType.ScrollWheel && wheelArea.Contains(ev.mousePosition))
            {
                st.Jump(st.row + (ev.delta.y > 0f ? 1 : -1), rows);
                ev.Use();
            }
            if (ev.type == EventType.Repaint)
                st.eased = Mathf.MoveTowards(st.eased, st.row, Time.unscaledDeltaTime * 6f * Mathf.Max(1f, Mathf.Abs(st.row - st.eased)));

            // The controller's highlight and A press, recorded outside the clip (Unity places points
            // inside a clip wrongly when the interface is scaled): each card's showing part.
            var padPicked = -1;
            for (int i = 0; i < count && interactive; i++)
            {
                int row = i / CardsPerRow, col = i % CardsPerRow;
                var outer = new Rect(view.x + 6f + col * (CardW + CardGap), view.y + 6f + (row - st.eased) * rowStep, CardW, cardH);
                var shown = Rect.MinMaxRect(outer.x, Mathf.Max(outer.y, view.y), outer.xMax, Mathf.Min(outer.yMax, view.yMax));
                if (shown.height < cardH * 0.5f) continue; // (mostly scrolled out of view)
                if (PadNav.Clicked(shown)) padPicked = i;
            }

            GUI.BeginClip(view);
            for (int i = 0; i < count; i++)
            {
                int row = i / CardsPerRow, col = i % CardsPerRow;
                var card = new Rect(6f + col * (CardW + CardGap), 6f + (row - st.eased) * rowStep, CardW, cardH);
                if (card.yMax < 0f || card.y > view.height) continue;
                s_padPickCard = i == padPicked;
                drawCard(i, card);
                s_padPickCard = false;
            }
            GUI.EndClip();

            if (rows <= 1) return;
            var bar = new Rect(view.xMax + 14f, view.y, ScrollBarW, view.height);
            GUI.enabled = interactive && st.row > 0;
            if (PadNav.Button(new Rect(bar.x, bar.y, ScrollBarW, ScrollBarW), "▲", _scrollArrow)) st.Jump(st.row - 1, rows);
            GUI.enabled = interactive && st.row < rows - 1;
            if (PadNav.Button(new Rect(bar.x, bar.yMax - ScrollBarW, ScrollBarW, ScrollBarW), "▼", _scrollArrow)) st.Jump(st.row + 1, rows);
            GUI.enabled = interactive;

            var track = new Rect(bar.x, bar.y + ScrollBarW + 6f, ScrollBarW, bar.height - 2f * (ScrollBarW + 6f));
            UiLook.Chip(track, new Color(1f, 1f, 1f, 0.08f), 8f);
            float thumbH = track.height / rows;
            UiLook.Chip(new Rect(track.x + 4f, track.y + st.eased * thumbH + 2f, track.width - 8f, thumbH - 4f), new Color(1f, 0.82f, 0.25f, 0.85f), 6f);
            if (interactive && ev.type == EventType.MouseDown && ev.button == 0 && track.Contains(ev.mousePosition))
            {
                st.Jump(Mathf.FloorToInt((ev.mousePosition.y - track.y) / thumbH), rows);
                ev.Use();
            }
            TextFit.Label(new Rect(bar.x - 20f, bar.yMax + 4f, ScrollBarW + 40f, 22f), $"{st.row + 1} / {rows}", _cardSmall);
        }

        /// <summary>A card's frame: gold when selected, a faint outline otherwise, on a dark face.</summary>
        void CardFrame(Rect card, bool selected)
        {
            UiLook.Tile(card, new Color(0.06f, 0.06f, 0.09f, 0.98f), selected);
        }

        /// <summary>A card's name on one line (long names shrink to fit), gold when selected. (The name as shown: already translated.)</summary>
        void CardName(Rect r, string name, bool selected)
        {
            _packName.normal.textColor = selected ? Gold : Color.white;
            var content = new GUIContent(Loc.Upper(name));
            _packName.fontSize = 21;
            while (_packName.fontSize > 12 && _packName.CalcSize(content).x > r.width - 12f) _packName.fontSize--;
            TextFit.Label(r, content, _packName);
        }

        /// <summary>Was the card clicked (left button, not on one of its buttons)?</summary>
        static bool s_padPickCard; // the card being drawn was pressed with the controller (see DrawCardRows)

        static bool CardClicked(Rect card)
        {
            if (s_padPickCard) { s_padPickCard = false; return true; }
            var ev = Event.current;
            if (ev.type != EventType.MouseDown || ev.button != 0 || !card.Contains(ev.mousePosition)) return false;
            ev.Use();
            return true;
        }

        GUIStyle _packName, _cardSmall, _scrollArrow, _cardButton;

        void InitCardStyles()
        {
            if (_packName != null) return;
            _packName = new GUIStyle(_label) { fontSize = 21 };
            _cardSmall = new GUIStyle(_body) { fontSize = 15 };
            _cardSmall.normal.textColor = new Color(0.82f, 0.82f, 0.88f);
            _scrollArrow = new GUIStyle(_midButton) { fontSize = 18, padding = new RectOffset(0, 0, 0, 0) };
            _cardButton = new GUIStyle(_midButton) { fontSize = 14, padding = new RectOffset(2, 2, 0, 0) };
        }

        // ---------------- Skins window ----------------

        enum SkinTab { Maze, Runner, Palette, Titles }
        SkinTab _skinTab = SkinTab.Maze;
        readonly RowScroll[] _skinRows = { new RowScroll(), new RowScroll(), new RowScroll(), new RowScroll() };

        /// <summary>
        /// While the Skins window is open: the skin whose music should preview (the chosen
        /// maze skin on every tab: music belongs to the mazes, never the runners). -1 elsewhere.
        /// </summary>
        public int SkinsMusicIndex => IsOpen && _page == Page.Skins ? world.MazeSkinIndex : -1;
        Texture2D[] _mazePreviews;
        RunnerPreviewStage _runnerStage;

        const float SkinCardH = 274f;

        void SetSkinTab(SkinTab tab)
        {
            if (tab == _skinTab) return;
            _skinTab = tab;
            ShowChosenRow(tab);
        }

        /// <summary>Scroll a tab straight to the row holding its current choice.</summary>
        void ShowChosenRow(SkinTab tab)
        {
            if (tab == SkinTab.Titles) { ResetTitlesTab(); return; }
            int chosen = tab == SkinTab.Maze ? world.MazeSkinIndex
                : tab == SkinTab.Runner ? world.RunnerIndex
                : world.PaletteIndex;
            chosen = Mathf.Max(0, chosen);
            var st = _skinRows[(int)tab];
            st.row = chosen / CardsPerRow;
            st.eased = st.row;
        }

        /// <summary>Opening the Skins window: every tab starts on the row with its current choice.</summary>
        void ShowChosenRows()
        {
            ShowChosenRow(SkinTab.Maze);
            ShowChosenRow(SkinTab.Runner);
            ShowChosenRow(SkinTab.Palette);
            ShowChosenRow(SkinTab.Titles);
        }

        void DrawSkins(float top)
        {
            InitCardStyles();
            EnsureMazePreviews();
            if (_runnerStage == null)
                _runnerStage = RunnerPreviewStage.Create(world.mover.gameObject.layer, world.litShader, world.watercolorShader, world.auraShader);
            _runnerStage.SetVisible(_skinTab == SkinTab.Runner);

            float panelW = Mathf.Min(CardRowWidth + 60f + ScrollBarW + 20f, UiScale.W - 40f);
            const float panelH = 520f;
            var panel = new Rect((UiScale.W - panelW) / 2f, Mathf.Min(top, UiScale.H - panelH - 16f), panelW, panelH);
            UiLook.Panel(panel, new Color(0f, 0f, 0f, 0.8f));

            // While the Customize window is open, everything behind it is inactive.
            bool modal = _paletteWindow || _allTitlesWindow;
            if (modal) GUI.enabled = false;

            TextFit.Label(new Rect(panel.x, panel.y + 12f, panel.width, 32f), Loc.T("APPEARANCE"), _label);
            var tabs = Demo.On || WebEdition.On ? new[] { SkinTab.Maze, SkinTab.Runner, SkinTab.Palette } : new[] { SkinTab.Maze, SkinTab.Runner, SkinTab.Palette, SkinTab.Titles }; // (titles: the full game's)
            var tabNames = new[] { Loc.T("MAZE"), Loc.T("RUNNER"), Loc.T("PALETTE"), Loc.T("TITLES") };
            float tw = 180f, tx0 = panel.center.x - (tabs.Length * tw + (tabs.Length - 1) * 10f) / 2f;
            for (int i = 0; i < tabs.Length; i++)
                if (PadNav.Button(new Rect(tx0 + i * (tw + 10f), panel.y + 50f, tw, 40f), tabNames[i], tabs[i] == _skinTab ? _selected : _button))
                    SetSkinTab(tabs[i]);

            var view = new Rect(panel.x + 30f, panel.y + 104f, CardRowWidth + 12f, SkinCardH + 12f);
            var st = _skinRows[(int)_skinTab];
            switch (_skinTab)
            {
                case SkinTab.Maze:
                {
                    DrawCardRows(view, panel, MazeWorld.MazeSkinNames.Length, SkinCardH, st, (i, card) =>
                    {
                        bool chosen = i == world.MazeSkinIndex;
                        CardFrame(card, chosen);
                        var pic = new Rect(card.x + 12f, card.y + 12f, card.width - 24f, card.width - 24f);
                        if (i < _mazePreviews.Length && _mazePreviews[i] == null) _mazePreviews[i] = SkinPreviews.Make(i, Palettes.Get(world.PaletteIndex));   // (the web edition: painted when first shown)
                        if (i < _mazePreviews.Length) GUI.DrawTexture(pic, _mazePreviews[i], ScaleMode.ScaleAndCrop);
                        CardName(new Rect(card.x, pic.yMax + 12f, card.width, 30f), Loc.T(MazeWorld.MazeSkinNames[i]), chosen);
                        if (!Demo.HasSkin(i)) { DrawLockedCard(card); if (!modal && CardClicked(card)) Demo.OpenStore(); }
                        else if (!modal && CardClicked(card)) world.SetMazeSkin(i);
                    }, !modal);
                    break;
                }
                case SkinTab.Runner:
                {
                    DrawCardRows(view, panel, RunnerLibrary.Names.Length, SkinCardH, st, (i, card) =>
                    {
                        bool chosen = i == world.RunnerIndex;
                        CardFrame(card, chosen);
                        var pic = new Rect(card.x + 12f, card.y + 12f, card.width - 24f, card.width - 24f);
                        _runnerStage.Want(i);   // (the web edition builds and draws only the runners on the page)
                        if (i < _runnerStage.Textures.Length && _runnerStage.Textures[i] != null) GUI.DrawTexture(pic, _runnerStage.Textures[i], ScaleMode.ScaleAndCrop);
                        CardName(new Rect(card.x, pic.yMax + 12f, card.width, 30f), Loc.T(RunnerLibrary.Names[i]), chosen);
                        if (!Demo.HasRunner(i)) { DrawLockedCard(card); if (!modal && CardClicked(card)) Demo.OpenStore(); }
                        else if (!modal && CardClicked(card)) world.SetRunner(i);
                    }, !modal);
                    break;
                }
                case SkinTab.Palette:
                    DrawPaletteTab(new Rect(panel.x + 24f, panel.y + 110f, panel.width - 48f, 320f));
                    break;
                default:
                    DrawTitlesTab(panel);
                    break;
            }

            if (PadNav.Button(new Rect(panel.center.x - 110f, panel.yMax - 74f, 220f, 54f), Loc.T("BACK"), _bigButton)) { _titleListOpen = false; ShowTitle(); }
            // The open title list goes on top of everything (the BACK button included).
            if (_skinTab == SkinTab.Titles) DrawTitleList();
            GUI.enabled = true;

            if (_paletteWindow) DrawPaletteWindow();
            if (_allTitlesWindow) DrawAllTitlesWindow();
        }

        /// <summary>
        /// Palette tab: small striped tiles, four to a row, name underneath. The Standard tile also
        /// has RESET (back to its built-in colours) and CUSTOM (pick your own) under its name.
        /// </summary>
        void DrawPaletteTab(Rect area)
        {
            var all = Palettes.All;
            const int perRow = 4;
            const float tile = 150f, gapX = 28f, gapY = 44f;
            float x0 = area.center.x - (perRow * tile + (perRow - 1) * gapX) / 2f;
            for (int i = 0; i < all.Length; i++)
            {
                int row = i / perRow, col = i % perRow;
                var r = new Rect(x0 + col * (tile + gapX), area.y + row * (tile + gapY), tile, tile * 0.62f);
                var pal = all[i];
                if (Tile(r, Loc.T(pal.name), i == world.PaletteIndex, () => DrawPalettePreview(r, pal)))
                    world.SetPalette(i);
                if (pal == Palettes.Standard)
                {
                    // (Half the tile each in English; wider, out under the next tile, if the words are longer in the language in use.)
                    string reset = Loc.T("RESET"), custom = Loc.T("CUSTOM");
                    float bw = TextFit.Wide((tile - 6f) / 2f, new[] { reset, custom }, _cardButton, 10f, tile + gapX * 0.5f - 3f), by = r.yMax + 36f;
                    if (PadNav.Button(new Rect(r.x, by, bw, 30f), reset, _cardButton)) ResetStandardPalette();
                    if (PadNav.Button(new Rect(r.x + bw + 6f, by, bw, 30f), custom, _cardButton)) OpenPaletteWindow();
                }
            }
        }

        /// <summary>A clickable tile: preview, gold outline when selected, name underneath (shrunk to fit; the name as shown, already translated).</summary>
        bool Tile(Rect r, string name, bool selected, Action drawPreview)
        {
            if (selected) UiLook.Chip(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10), new Color(1f, 0.82f, 0.25f), 8f);
            else UiLook.Chip(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(1f, 1f, 1f, 0.25f), 4f);
            drawPreview();
            var labelStyle = selected ? _tileNameSelected : _tileName;
            int oldSize = labelStyle.fontSize;
            var content = new GUIContent(name);
            while (labelStyle.fontSize > 9 && labelStyle.CalcSize(content).x > r.width + 18) labelStyle.fontSize--;
            TextFit.Label(new Rect(r.x - 10, r.yMax + 6, r.width + 20, 26), content, labelStyle);
            labelStyle.fontSize = oldSize;
            return PadNav.Button(new Rect(r.x, r.y, r.width, r.height + 32), GUIContent.none, GUIStyle.none);
        }

        // ---------------- Titles tab ----------------

        /// <summary>Most titles the open list shows at once (more scroll, <see cref="TitleScrollStep"/> at a time).</summary>
        static int TitleListRows = 10;
        const int TitleScrollStep = 5;

        bool _titleListOpen;
        int _titleScroll;              // first title shown in the open list
        string _titlePick = "";        // the title picked in the list (shown in the preview; SET wears it)
        string _titleMsg = "";         // "Title set" / "Title cleared", shown briefly under the preview
        bool _titleMsgSet;
        float _titleMsgAt = -10f;
        Rect _titleHeader;
        GUIStyle _previewName, _previewTitle, _titleHow, _titleMsgStyle;

        /// <summary>Opening the tab: the list closed, your worn title picked.</summary>
        void ResetTitlesTab()
        {
            _titleListOpen = false;
            _allTitlesWindow = false;
            _titlePick = PlayerTitles.CurrentId;
            _titleMsgAt = -10f;
        }

        /// <summary>The titles you can wear, in list order.</summary>
        static System.Collections.Generic.List<string> WearableTitles()
        {
            var ids = new System.Collections.Generic.List<string>();
            // Monthly placing titles first (newest first): one for each month you placed in.
            foreach (var id in ChallengeProgress.RankTitles)
                if (PlayerTitles.IsUnlocked(id)) ids.Add(id);
            foreach (var t in PlayerTitles.All)
                if (PlayerTitles.IsUnlocked(t.id)) ids.Add(t.id);
            return ids;
        }

        // The open list's layout: rows on the left, the scroller on the right when there are more titles than rows.
        Rect TitleListRect(int count)
        {
            int rows = Mathf.Min(count, TitleListRows);
            float w = _titleHeader.width + (count > TitleListRows ? ScrollBarW + 6f : 0f);
            return new Rect(_titleHeader.x, _titleHeader.yMax + 4f, w, rows * DropRow + 8f);
        }
        Rect TitleRowRect(Rect list, int k) => new Rect(list.x + 4f, list.y + 4f + k * DropRow, _titleHeader.width - 8f, DropRow - 2f);
        Rect TitleBarRect(Rect list) => new Rect(list.xMax - ScrollBarW - 4f, list.y + 4f, ScrollBarW, list.height - 8f);

        void ScrollTitles(int by, int count) => _titleScroll = Mathf.Clamp(_titleScroll + by, 0, Mathf.Max(0, count - TitleListRows));

        /// <summary>
        /// Clicks and the scroll wheel for the title list, handled before anything else on the page
        /// so an open list takes them first. While it's open, any click closes it unless it's on the
        /// scroller: on a title it picks that title first.
        /// </summary>
        void TitleListInput(System.Collections.Generic.List<string> ids)
        {
            var ev = Event.current;
            if (!GUI.enabled) return;
            int count = ids.Count;
            var list = TitleListRect(count);
            if (_titleListOpen && ev.type == EventType.ScrollWheel && list.Contains(ev.mousePosition))
            {
                ScrollTitles(ev.delta.y > 0f ? TitleScrollStep : -TitleScrollStep, count);
                ev.Use();
                return;
            }
            if (ev.type != EventType.MouseDown || ev.button != 0) return;
            var m = ev.mousePosition;
            if (!_titleListOpen)
            {
                if (!_titleHeader.Contains(m)) return;
                _titleListOpen = true;
                // Open with the picked title in view.
                int at = Mathf.Max(0, ids.IndexOf(_titlePick));
                _titleScroll = 0;
                while (at >= _titleScroll + TitleListRows) ScrollTitles(TitleScrollStep, count);
                ev.Use();
                return;
            }
            if (count > TitleListRows)
            {
                var bar = TitleBarRect(list);
                if (bar.Contains(m))
                {
                    if (m.y < bar.y + ScrollBarW) ScrollTitles(-TitleScrollStep, count);
                    else if (m.y > bar.yMax - ScrollBarW) ScrollTitles(TitleScrollStep, count);
                    else ScrollTitles(m.y < bar.center.y ? -TitleScrollStep : TitleScrollStep, count);  // a click on the track: a step toward it
                    ev.Use();
                    return;
                }
            }
            int rows = Mathf.Min(count, TitleListRows);
            for (int k = 0; k < rows; k++)
                if (TitleRowRect(list, k).Contains(m)) { _titlePick = ids[_titleScroll + k]; break; }
            _titleListOpen = false;
            ev.Use();
        }

        /// <summary>The open title list, drawn last so it sits over everything (BACK included).</summary>
        void DrawTitleList()
        {
            if (!_titleListOpen) return;
            var ids = WearableTitles();
            int count = ids.Count, rows = Mathf.Min(count, TitleListRows);
            ScrollTitles(0, count);
            var list = TitleListRect(count);
            PadNav.BeginLayer(); // (an open list: a controller picks from it)
            UiLook.Popup(list, new Color(0.06f, 0.06f, 0.09f, 0.97f));
            var mouse = Event.current.mousePosition;
            string worn = PlayerTitles.CurrentId;
            for (int k = 0; k < rows; k++)
            {
                string id = ids[_titleScroll + k];
                var r = TitleRowRect(list, k);
                PadNav.Target(r);
                if (r.Contains(mouse)) UiLook.Row(r, new Color(1f, 1f, 1f, 0.14f));
                else if (id == _titlePick) UiLook.Row(r, new Color(1f, 0.82f, 0.25f, 0.12f));
                var text = new Rect(r.x + 12f, r.y, r.width - 20f, r.height);
                _dropText.alignment = TextAnchor.MiddleLeft;
                PlayerTitles.Draw(text, id, _dropText);   // each title in its own colour
                if (id == worn)
                {
                    _dropText.normal.textColor = Grey;
                    _dropText.alignment = TextAnchor.MiddleRight;
                    int size = _dropText.fontSize;
                    _dropText.fontSize = 13;
                    TextFit.Label(new Rect(r.x, r.y, r.width - 10f, r.height), Loc.T("WEARING"), _dropText);
                    _dropText.fontSize = size;
                    _dropText.alignment = TextAnchor.MiddleLeft;
                }
            }
            if (count <= TitleListRows) return;

            // The scroller: arrows at each end, a track, and a thumb for the part showing.
            var bar = TitleBarRect(list);
            bool canUp = _titleScroll > 0, canDown = _titleScroll < count - TitleListRows;
            GUI.enabled = canUp;
            PadNav.Button(new Rect(bar.x, bar.y, ScrollBarW, ScrollBarW), "▲", _scrollArrow);
            GUI.enabled = canDown;
            PadNav.Button(new Rect(bar.x, bar.yMax - ScrollBarW, ScrollBarW, ScrollBarW), "▼", _scrollArrow);
            GUI.enabled = true;
            var track = new Rect(bar.x, bar.y + ScrollBarW + 4f, ScrollBarW, bar.height - 2f * (ScrollBarW + 4f));
            UiLook.Chip(track, new Color(1f, 1f, 1f, 0.08f), 8f);
            float thumbH = track.height * TitleListRows / count;
            float thumbY = track.y + (track.height - thumbH) * _titleScroll / Mathf.Max(1, count - TitleListRows);
            UiLook.Chip(new Rect(track.x + 4f, thumbY + 2f, track.width - 8f, thumbH - 4f), new Color(1f, 0.82f, 0.25f, 0.85f), 6f);
        }

        /// <summary>
        /// Titles: a TITLE drop-down on the left with SET and CLEAR under it; on the right, your
        /// gamertag with the picked title above it, as other players see it on your name tag in a
        /// race, and a brief note when a title is set or cleared.
        /// </summary>
        void DrawTitlesTab(Rect panel)
        {
            if (_previewName == null)
            {
                _previewName = new GUIStyle(_colHeader) { fontSize = 40, clipping = TextClipping.Overflow, alignment = TextAnchor.MiddleCenter };
                _previewTitle = new GUIStyle(_previewName) { fontSize = 28 };
                _titleHow = new GUIStyle(_cardSmall) { wordWrap = true, alignment = TextAnchor.UpperLeft };
                _titleMsgStyle = new GUIStyle(_cardSmall) { fontSize = 20 };
            }

            var ids = WearableTitles();
            if (_titlePick != "" && !ids.Contains(_titlePick)) _titlePick = "";
            float lx = panel.x + 60f;
            _titleHeader = new Rect(lx, panel.y + 200f, 300f, 48f);
            PadNav.Target(_titleHeader);
            TitleListInput(ids);

            // Above it: every title, what earns it and how far along you are.
            if (PadNav.Button(new Rect(lx, panel.y + 112f, 300f, 44f), Loc.T("ALL TITLES"), _midButton))
            {
                _titleListOpen = false;
                _allTitlesWindow = true;
                _allTitlesScroll = 0;
            }

            // Left: the drop-down, SET and CLEAR, and how the picked title is earned.
            TextFit.Label(new Rect(_titleHeader.x - 6f, _titleHeader.y - 30f, _titleHeader.width + 12f, 26f), Loc.T("TITLE"), _label);
            var header = new DropMenu { headerText = _titlePick == "" ? Loc.T("Select a title") : Loc.Keep(PlayerTitles.Text(_titlePick)) };
            DrawDropHeader(_titleHeader, header, open: _titleListOpen);

            float bw = (_titleHeader.width - 10f) / 2f, by = _titleHeader.yMax + 14f;
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && _titlePick != "";
            if (PadNav.Button(new Rect(lx, by, bw, 46f), Loc.T("SET"), _midButton))
            {
                PlayerTitles.Wear(_titlePick);
                _titleMsg = Loc.F($"Title set: {PlayerTitles.Text(_titlePick)}");
                _titleMsgSet = true;
                _titleMsgAt = Time.unscaledTime;
            }
            GUI.enabled = wasEnabled;
            if (PadNav.Button(new Rect(lx + bw + 10f, by, bw, 46f), Loc.T("CLEAR"), _midButton))
            {
                PlayerTitles.Wear("");
                _titlePick = "";
                _titleMsg = Loc.T("Title cleared");
                _titleMsgSet = false;
                _titleMsgAt = Time.unscaledTime;
            }
            if (PlayerTitles.TryGet(_titlePick, out var picked))
            {
                // (As tall as its text: the longest ways to earn a title take three lines.)
                var how = new GUIContent(Loc.T(picked.how));
                float howH = Mathf.Max(44f, TextFit.Ready(_titleHow).CalcHeight(how, 300f) + 6f);
                TextFit.Label(new Rect(lx, by + 60f, 300f, howH), how, _titleHow);
                // Founder: when you became one (from Steam's confirmation of your Founder item).
                string note = picked.id == PlayerTitles.FounderId ? PlayerTitles.FounderNote : picked.id == PlayerTitles.CreatorId ? Loc.T("One of one") : "";
                if (note.Length > 0 && picked.id == PlayerTitles.CreatorId)
                {
                    var oldC = _titleHow.normal.textColor;
                    _titleHow.normal.textColor = Gold;
                    TextFit.Label(new Rect(lx, by + 60f + howH, 300f, 30f), note, _titleHow);
                    _titleHow.normal.textColor = oldC;
                }
                else if (picked.id == PlayerTitles.FounderId && PlayerTitles.FounderNote.Length > 0)
                {
                    var old = _titleHow.normal.textColor;
                    _titleHow.normal.textColor = Gold;
                    TextFit.Label(new Rect(lx, by + 60f + howH, 300f, 30f), PlayerTitles.FounderNote, _titleHow);
                    _titleHow.normal.textColor = old;
                }
            }

            // Right: how others see you.
            var box = new Rect(panel.x + 420f, panel.y + 120f, panel.xMax - 60f - (panel.x + 420f), 280f);
            UiLook.Chip(new Rect(box.x - 2f, box.y - 2f, box.width + 4f, box.height + 4f), new Color(1f, 1f, 1f, 0.22f), 14f);
            UiLook.Chip(box, new Color(0.08f, 0.1f, 0.14f, 0.98f), 12f);
            TextFit.Label(new Rect(box.x, box.y + 12f, box.width, 24f), Loc.T("HOW OTHER PLAYERS SEE YOU"), _cardSmall);

            string tag = string.IsNullOrEmpty(SteamService.PlayerName) ? Loc.T("Player") : Loc.Keep(SteamService.PlayerName);
            var nameRect = new Rect(box.x, box.center.y - 14f, box.width, 50f);
            Shadowed(nameRect, tag, _previewName, MultiplayerSession.PlayerColors[1]);
            if (_titlePick != "")
            {
                var tr = new Rect(box.x, nameRect.y - 38f, box.width, 36f);
                _previewTitle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                TextFit.Label(new Rect(tr.x + 2f, tr.y + 2f, tr.width, tr.height), Loc.Keep(PlayerTitles.Text(_titlePick)), _previewTitle);
                PlayerTitles.Draw(tr, _titlePick, _previewTitle);
            }
            else
            {
                _cardSmall.normal.textColor = Grey;
                TextFit.Label(new Rect(box.x, nameRect.y - 34f, box.width, 30f), Loc.T("(no title)"), _cardSmall);
                _cardSmall.normal.textColor = new Color(0.82f, 0.82f, 0.88f);
            }

            // The note under the name: shown for 2 s, then fading out over half a second.
            float age = Time.unscaledTime - _titleMsgAt;
            if (age < 2.5f)
            {
                float a = Mathf.Clamp01((2.5f - age) / 0.5f);
                var c = _titleMsgSet ? new Color(0.45f, 1f, 0.55f) : new Color(0.85f, 0.85f, 0.9f);
                c.a = a;
                _titleMsgStyle.normal.textColor = c;
                TextFit.Label(new Rect(box.x, nameRect.yMax + 18f, box.width, 30f), _titleMsg, _titleMsgStyle);
            }
        }

        // ---------------- All Titles window ----------------

        bool _allTitlesWindow;
        int _allTitlesScroll;
        GUIStyle _atName, _atDesc, _atStatus;

        /// <summary>Every title a player can earn, in list order (BOT and exclusive titles like Founder are left out).</summary>
        static System.Collections.Generic.List<PlayerTitles.Title> EarnableTitles()
        {
            var list = new System.Collections.Generic.List<PlayerTitles.Title>();
            foreach (var t in PlayerTitles.All) if (!t.reserved && !t.exclusive) list.Add(t);
            return list;
        }

        /// <summary>
        /// All Titles: one full-width row per title, the title itself on the left (in its colour and
        /// effect), what earns it in the middle, and on the right your count toward it for titles
        /// that are counted ("12 / 25"), or EARNED. Secret titles show as "???" until discovered.
        /// Scrolls with the wheel when the rows don't all fit.
        /// </summary>
        void DrawAllTitlesWindow()
        {
            if (_atName == null)
            {
                _atName = new GUIStyle(_colHeader) { fontSize = 22, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
                _atDesc = new GUIStyle(_cardSmall) { fontSize = 16, alignment = TextAnchor.MiddleLeft, wordWrap = true };
                _atStatus = new GUIStyle(_cardSmall) { fontSize = 18, alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
            }
            var titles = EarnableTitles();
            const float rowH = 50f, rowGap = 6f;
            int visible = Mathf.Clamp(Mathf.FloorToInt((UiScale.H - 320f) / (rowH + rowGap)), 4, titles.Count);
            float w = Mathf.Min(1180f, UiScale.W - 40f);
            var win = MpWindow(w, 210f + visible * (rowH + rowGap));

            int earned = 0;
            foreach (var t in titles) if (PlayerTitles.Earned(t.id)) earned++;
            TextFit.Label(new Rect(win.x, win.y + 16f, win.width, 34f), Loc.T("ALL TITLES"), _label);
            _cardSmall.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x, win.y + 52f, win.width, 24f),
                Loc.F($"Earned {earned} of {titles.Count}  ·  earn a title to wear it  ·  secret titles appear once you discover them"), _cardSmall);
            _cardSmall.normal.textColor = new Color(0.82f, 0.82f, 0.88f);

            var area = new Rect(win.x + 30f, win.y + 90f, win.width - 60f, visible * (rowH + rowGap));
            int maxScroll = Mathf.Max(0, titles.Count - visible);
            var ev = Event.current;
            if (ev.type == EventType.ScrollWheel && area.Contains(ev.mousePosition))
            {
                _allTitlesScroll = Mathf.Clamp(_allTitlesScroll + (ev.delta.y > 0f ? 1 : -1), 0, maxScroll);
                ev.Use();
            }
            PadRowScroll(ref _allTitlesScroll, maxScroll);   // (controller: D-pad a row at a time, right stick faster)
            _allTitlesScroll = Mathf.Clamp(_allTitlesScroll, 0, maxScroll);

            for (int k = 0; k < visible && _allTitlesScroll + k < titles.Count; k++)
            {
                var t = titles[_allTitlesScroll + k];
                var row = new Rect(area.x, area.y + k * (rowH + rowGap), area.width, rowH);
                bool done = PlayerTitles.Earned(t.id), known = PlayerTitles.IsRevealed(t.id);
                Fill(row, done ? new Color(1f, 0.82f, 0.25f, 0.13f) : new Color(1f, 1f, 1f, 0.05f));
                Fill(new Rect(row.x, row.y, 5f, row.height), done ? Gold : new Color(1f, 1f, 1f, 0.15f));

                var nameRect = new Rect(row.x + 22f, row.y, 230f, row.height);
                var descRect = new Rect(row.x + 270f, row.y, row.width - 270f - 190f, row.height);
                var statusRect = new Rect(row.xMax - 180f, row.y, 160f, row.height);
                if (known)
                {
                    PlayerTitles.Draw(nameRect, t.id, _atName);
                    _atDesc.normal.textColor = done ? Color.white : new Color(0.8f, 0.8f, 0.86f);
                    TextFit.Label(descRect, Loc.T(t.how), _atDesc);
                    if (t.counter)
                    {
                        int have = Mathf.Min(PlayerTitles.Progress(t.id), t.goal);
                        _atStatus.normal.textColor = done ? new Color(0.45f, 1f, 0.55f) : Color.white;
                        TextFit.Label(statusRect, $"{have} / {t.goal}", _atStatus);
                    }
                    else if (done)
                    {
                        _atStatus.normal.textColor = new Color(0.45f, 1f, 0.55f);
                        TextFit.Label(statusRect, Loc.T("EARNED"), _atStatus);
                    }
                    else if (PlayerTitles.BestTimeNote(t.id) is string best && best.Length > 0)
                    {
                        // Timed titles: your best so far.
                        _atStatus.normal.textColor = Color.white;
                        TextFit.Label(statusRect, best, _atStatus);
                    }
                }
                else
                {
                    _atName.normal.textColor = Grey;
                    TextFit.Label(nameRect, "???", _atName);
                    _atDesc.normal.textColor = Grey;
                    TextFit.Label(descRect, Loc.T("Secret title: keep playing to discover how to earn it"), _atDesc);
                }
            }

            // A thin scroll bar when there's more than fits.
            if (maxScroll > 0)
            {
                var track = new Rect(win.xMax - 22f, area.y, 8f, area.height);
                UiLook.Chip(track, new Color(1f, 1f, 1f, 0.08f), 8f);
                float thumbH = track.height * visible / titles.Count;
                UiLook.Chip(new Rect(track.x, track.y + (track.height - thumbH) * _allTitlesScroll / maxScroll, track.width, thumbH), new Color(1f, 0.82f, 0.25f, 0.85f), 6f);
            }

            if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 78f, 220f, 58f), Loc.T("CLOSE"), _bigButton)) _allTitlesWindow = false;
            SwallowOutside(win);
        }

        float _rowScrollNext;
        int _rowScrollDir;

        /// <summary>
        /// A list that scrolls a whole row at a time (All Titles) on a controller: D-pad up / down
        /// move one row, repeating while held; the right stick scrolls, faster the further it's
        /// pushed. (Its rows aren't buttons, so the highlight can't walk down them.)
        /// </summary>
        void PadRowScroll(ref int scroll, int max)
        {
            if (Event.current.type != EventType.Repaint || max <= 0) return;   // (once a frame)
            float stick = PadInput.ScrollStick.y;
            int dir = PadInput.DDown || stick < -0.35f ? 1 : PadInput.DUp || stick > 0.35f ? -1 : 0;
            if (dir == 0) { _rowScrollDir = 0; return; }
            float now = Time.unscaledTime;
            bool dpad = PadInput.DDown || PadInput.DUp;
            float every = dpad ? 0.09f : Mathf.Lerp(0.22f, 0.04f, Mathf.InverseLerp(0.35f, 1f, Mathf.Abs(stick)));
            if (dir != _rowScrollDir) { _rowScrollDir = dir; _rowScrollNext = now + (dpad ? 0.35f : every); }   // (moves at once, then repeats)
            else if (now < _rowScrollNext) return;
            else _rowScrollNext = now + every;
            scroll = Mathf.Clamp(scroll + dir, 0, max);
        }

        /// <summary>Text with a soft dark shadow (like the name tags over runners).</summary>
        static void Shadowed(Rect r, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            TextFit.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            style.normal.textColor = color;
            TextFit.Label(r, text, style);
        }

        // ---------------- Standard palette: Reset and Custom ----------------

        bool _paletteWindow;
        Color[] _editColors;            // the colours being edited (applied on Accept)
        int _editIndex;                 // which colour the wheel and slider are changing
        float _editH, _editS, _editV;   // that colour as hue / saturation / brightness
        bool _wheelDrag, _barDrag;
        Texture2D _wheelTex, _brightTex;

        void ResetStandardPalette()
        {
            Palettes.ResetStandard();
            _paletteStamp++;
            world.SetPalette(0);
            _skinRows[(int)SkinTab.Palette].row = 0; // (slides back to the Standard card)
        }

        void OpenPaletteWindow()
        {
            _editColors = (Color[])Palettes.Standard.colors.Clone();
            SelectEditColour(0);
            _paletteWindow = true;
        }

        void SelectEditColour(int i)
        {
            _editIndex = i;
            Color.RGBToHSV(_editColors[i], out _editH, out _editS, out _editV);
            _wheelDrag = _barDrag = false;
            UpdateBrightnessTexture();
        }

        /// <summary>ACCEPT: use the edited colours for the Standard palette (and switch to it).</summary>
        void AcceptPalette()
        {
            Palettes.SetStandard(_editColors);
            _paletteStamp++;
            world.SetPalette(0);
            _paletteWindow = false;
            _skinRows[(int)SkinTab.Palette].row = 0; // (slides back to the Standard card)
        }

        /// <summary>REJECT (or Esc): close without changing anything.</summary>
        void RejectPalette() => _paletteWindow = false;

        void DrawPaletteWindow()
        {
            EnsureColourTextures();
            var win = MpWindow(980f, 640f);
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 34f), Loc.T("CUSTOMIZE  ·  STANDARD PALETTE"), _label);
            TextFit.Label(new Rect(win.x, win.y + 52f, win.width, 22f),
                Loc.T("Click a colour bar, then pick its colour on the wheel and its brightness on the slider."), _cardSmall);

            // Left: every dimension's colour, as a list with its colour bar.
            var names = Palettes.NamesFor(_editColors);
            float lx = win.x + 40f, ly = win.y + 92f, rowH = 50f;
            for (int i = 0; i < _editColors.Length; i++)
            {
                var row = new Rect(lx, ly + i * rowH, 430f, rowH - 8f);
                bool sel = i == _editIndex;
                TextFit.Label(new Rect(row.x, row.y, 34f, row.height), (i + 1).ToString(), _label);
                _cardSmall.alignment = TextAnchor.MiddleLeft;
                TextFit.Label(new Rect(row.x + 40f, row.y, 140f, row.height), Palettes.Shown(names[i]), _cardSmall);
                _cardSmall.alignment = TextAnchor.MiddleCenter;
                var swatch = new Rect(row.x + 186f, row.y + 3f, 240f, row.height - 6f);
                Fill(new Rect(swatch.x - 3f, swatch.y - 3f, swatch.width + 6f, swatch.height + 6f), sel ? Gold : new Color(1f, 1f, 1f, 0.25f));
                Fill(swatch, _editColors[i]);
                if (PadNav.Button(swatch, GUIContent.none, GUIStyle.none)) SelectEditColour(i);
            }

            // Right: the colour wheel (hue around, saturation outwards) at the chosen brightness.
            const float wheelSize = 300f;
            var wheel = new Rect(win.x + 560f, win.y + 96f, wheelSize, wheelSize);
            var old = GUI.color;
            GUI.color = new Color(Mathf.Max(0.12f, _editV), Mathf.Max(0.12f, _editV), Mathf.Max(0.12f, _editV), 1f);
            GUI.DrawTexture(wheel, _wheelTex);
            GUI.color = old;
            // Marker for the current hue / saturation.
            float ang = _editH * Mathf.PI * 2f, rad = _editS * wheelSize * 0.5f;
            var mp = new Vector2(wheel.center.x + Mathf.Cos(ang) * rad, wheel.center.y - Mathf.Sin(ang) * rad);
            Fill(new Rect(mp.x - 8f, mp.y - 8f, 16f, 16f), Color.black);
            Fill(new Rect(mp.x - 6f, mp.y - 6f, 12f, 12f), Color.white);
            Fill(new Rect(mp.x - 4f, mp.y - 4f, 8f, 8f), _editColors[_editIndex]);

            // Brightness slider: dark to full colour.
            var bar = new Rect(wheel.x, wheel.yMax + 30f, wheelSize, 28f);
            TextFit.Label(new Rect(bar.x, bar.y - 24f, bar.width, 20f), Loc.T("BRIGHTNESS"), _cardSmall);
            Fill(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), new Color(1f, 1f, 1f, 0.3f));
            GUI.DrawTexture(bar, _brightTex);
            float kx = bar.x + _editV * bar.width;
            Fill(new Rect(kx - 4f, bar.y - 6f, 8f, bar.height + 12f), Color.white);
            Fill(new Rect(kx - 2f, bar.y - 4f, 4f, bar.height + 8f), Color.black);

            // Before / after.
            var cmp = new Rect(wheel.x, bar.yMax + 22f, wheelSize, 30f);
            Fill(new Rect(cmp.x, cmp.y, cmp.width / 2f, cmp.height), Palettes.Standard.colors[_editIndex]);
            Fill(new Rect(cmp.center.x, cmp.y, cmp.width / 2f, cmp.height), _editColors[_editIndex]);
            TextFit.Label(new Rect(cmp.x, cmp.yMax + 2f, cmp.width / 2f, 20f), Loc.T("Before"), _cardSmall);
            TextFit.Label(new Rect(cmp.center.x, cmp.yMax + 2f, cmp.width / 2f, 20f), Loc.T("Now"), _cardSmall);

            HandleColourInput(wheel, bar);

            // COLOUR-BLIND SAFE loads the colour-blind set (still to be accepted), left of ACCEPT and REJECT.
            float bw = 200f, cw = 300f, gap = 20f, by = win.yMax - 82f;
            float bx = win.center.x - (cw + 2f * bw + 2f * gap) / 2f;
            if (PadNav.Button(new Rect(bx, by, cw, 60f), Loc.T("COLOUR-BLIND SAFE"), _midButton))
            {
                _editColors = (Color[])Palettes.ColourBlindColors.Clone();
                SelectEditColour(_editIndex);
            }
            if (PadNav.Button(new Rect(bx + cw + gap, by, bw, 60f), Loc.T("ACCEPT"), _bigButton)) AcceptPalette();
            if (PadNav.Button(new Rect(bx + cw + bw + 2f * gap, by, bw, 60f), Loc.T("REJECT"), _bigButton)) RejectPalette();
            SwallowOutside(win);
        }

        /// <summary>Click or drag on the wheel to set hue and saturation, on the bar to set brightness.</summary>
        void HandleColourInput(Rect wheel, Rect bar)
        {
            var ev = Event.current;
            Vector2 m = ev.mousePosition;
            if (ev.type == EventType.MouseDown && ev.button == 0)
            {
                if (Vector2.Distance(m, wheel.center) <= wheel.width * 0.5f + 4f) _wheelDrag = true;
                else if (new Rect(bar.x - 6f, bar.y - 8f, bar.width + 12f, bar.height + 16f).Contains(m)) _barDrag = true;
                else return;
                ev.Use();
            }
            else if (ev.type == EventType.MouseUp && (_wheelDrag || _barDrag))
            {
                _wheelDrag = _barDrag = false;
                ev.Use();
                return;
            }
            else if (ev.type != EventType.MouseDrag || !(_wheelDrag || _barDrag)) return;
            else ev.Use();

            if (_wheelDrag)
            {
                var d = new Vector2(m.x - wheel.center.x, -(m.y - wheel.center.y));
                _editH = Mathf.Repeat(Mathf.Atan2(d.y, d.x) / (Mathf.PI * 2f), 1f);
                _editS = Mathf.Clamp01(d.magnitude / (wheel.width * 0.5f));
                // Picking a colour on the wheel of a near-black colour would show nothing: lift it.
                if (_editV < 0.15f) _editV = 0.85f;
            }
            if (_barDrag) _editV = Mathf.Clamp01((m.x - bar.x) / bar.width);
            _editColors[_editIndex] = Color.HSVToRGB(_editH, _editS, _editV);
            UpdateBrightnessTexture();
        }

        void EnsureColourTextures()
        {
            if (_wheelTex == null)
            {
                const int size = 256;
                _wheelTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ColourWheel", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[size * size];
                float c = (size - 1) / 2f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy) / c;
                    var col = Color.HSVToRGB(Mathf.Repeat(Mathf.Atan2(dy, dx) / (Mathf.PI * 2f), 1f), Mathf.Clamp01(r), 1f);
                    col.a = Mathf.Clamp01((1f - r) * c); // smooth edge
                    px[y * size + x] = col;
                }
                _wheelTex.SetPixels(px);
                _wheelTex.Apply();
            }
            if (_brightTex == null)
            {
                _brightTex = new Texture2D(128, 1, TextureFormat.RGBA32, false) { name = "Brightness", wrapMode = TextureWrapMode.Clamp };
                UpdateBrightnessTexture();
            }
        }

        void UpdateBrightnessTexture()
        {
            if (_brightTex == null) return;
            var px = new Color[_brightTex.width];
            for (int i = 0; i < px.Length; i++) px[i] = Color.HSVToRGB(_editH, _editS, i / (px.Length - 1f));
            _brightTex.SetPixels(px);
            _brightTex.Apply();
        }
    }
}
