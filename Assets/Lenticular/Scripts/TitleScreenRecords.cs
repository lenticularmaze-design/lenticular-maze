using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Personal Records (opened from the Leaderboards window): your fastest verified runs, saved on
    /// this PC in the signed, encrypted RecordBook. Five filters across the top (the settings a seed
    /// is made of, plus the mode) all start at "Select one" = any. With no filters the list is every
    /// record, fastest first, so the top row is your overall fastest run. Each row starts with the
    /// time and ends with the seed.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly string AnyOption = Loc.Mark("Select one"); // (English here; translated where a filter menu is made)

        // Filters: -1 = any.
        int _recSize = -1, _recDifficulty = -1, _recDims = -1, _recShape = -1, _recMode = -1;
        int _recOpenDropdown = -1;
        int _recScroll;
        List<RecordBook.Entry> _recAll = new List<RecordBook.Entry>();

        static readonly MazeSizeOption[] RecSizes = { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };

        // Looking someone up by Steam ID (their records, as they shared them on Steam).
        string _recSearchText = "";
        const string RecSearchField = "RecordsSearchField";
        float _recCopiedTime = -10f; // (your ID was just copied: says so for a moment)
        GUIStyle _recIdButton;

        public void OpenPersonalRecords()
        {
            _lbPage = LbPage.Records;
            _recOpenDropdown = -1;
            _recScroll = 0;
            _recAll = RecordBook.All();
            RecordsShare.ClearViewing();
            _ownRuns.Clear(); _watchNote = "";
        }

        /// <summary>Look up the Steam ID typed in the box.</summary>
        public void SubmitRecordSearch()
        {
            string text = _recSearchText.Trim();
            if (text.Length == 0) return;
            GUI.FocusControl(null);
            _recScroll = 0;
            _recOpenDropdown = -1;
            if (!RecordsShare.TryParseId(text, out ulong id)) { RecordsShare.ClearViewing(); _recBadId = true; return; }
            _recBadId = false;
            RecordsShare.Search(id);
        }
        bool _recBadId;

        /// <summary>Back to your own records.</summary>
        public void ShowMyRecords()
        {
            RecordsShare.ClearViewing();
            _recBadId = false;
            _recScroll = 0;
            _recAll = RecordBook.All();
        }

        /// <summary>The records in the list: the player you looked up, or yours.</summary>
        List<RecordBook.Entry> RecordSource => RecordsShare.Viewing != null ? RecordsShare.Viewing.entries
            : RecordsShare.Busy || RecordsShare.Error.Length > 0 || _recBadId ? new List<RecordBook.Entry>() : _recAll;

        /// <summary>Clear every filter (back to all records).</summary>
        public void ClearRecordFilters()
        {
            _recSize = _recDifficulty = _recDims = _recShape = _recMode = -1;
            _recScroll = 0;
        }

        /// <summary>Records matching the current filters, fastest first.</summary>
        public List<RecordBook.Entry> FilteredRecords()
        {
            var list = new List<RecordBook.Entry>();
            foreach (var e in RecordSource)
            {
                if (!SeedCode.TryDecode(e.seed, out var size, out var diff, out int dims, out var shape, out _)) continue;
                if (_recSize >= 0 && size != RecSizes[_recSize]) continue;
                if (_recDifficulty >= 0 && (int)diff != _recDifficulty) continue;
                if (_recDims >= 0 && dims != _recDims) continue;
                if (_recShape >= 0 && (int)shape != _recShape) continue;
                if (_recMode >= 0 && e.mode != _recMode) continue;
                list.Add(e);
            }
            // A looked-up player's records that failed their check go to the bottom (never the gold "best" row).
            var viewing = RecordsShare.Viewing;
            if (viewing != null)
            {
                var ok = list.FindAll(e => RecordVerify.Of(viewing, e).check != RecordCheck.Failed);
                ok.AddRange(list.FindAll(e => RecordVerify.Of(viewing, e).check == RecordCheck.Failed));
                return ok;
            }
            return list; // (RecordBook.All is already fastest first)
        }

        /// <summary>A drop-down whose first option is "Select one" (any); value -1 means any. The title and names come in already translated.</summary>
        DropMenu FilterMenu(string title, string[] names, int[] values, int current, Action<int> set)
        {
            var options = new string[names.Length + 1];
            options[0] = Loc.T(AnyOption);
            names.CopyTo(options, 1);
            int sel = current < 0 ? 0 : Array.IndexOf(values, current) + 1;
            return new DropMenu
            {
                title = title, headerText = sel <= 0 ? Loc.T(AnyOption) : names[sel - 1], options = options, selected = Mathf.Max(0, sel),
                select = k => { set(k == 0 ? -1 : values[k - 1]); _recScroll = 0; },
            };
        }

        DropMenu[] RecordFilterMenus()
        {
            var sizeNames = new string[RecSizes.Length];
            var sizeValues = new int[RecSizes.Length];
            for (int i = 0; i < RecSizes.Length; i++) { sizeNames[i] = Loc.T(RecSizes[i].ToString()); sizeValues[i] = i; }

            var diffs = (MazeDifficulty[])Enum.GetValues(typeof(MazeDifficulty));
            var diffNames = new string[diffs.Length];
            var diffValues = new int[diffs.Length];
            for (int i = 0; i < diffs.Length; i++) { diffNames[i] = Loc.T(diffs[i].ToString()); diffValues[i] = (int)diffs[i]; }

            int n = MazeWorld.MaxDimensions - MazeWorld.MinDimensions + 1;
            var dimNames = new string[n];
            var dimValues = new int[n];
            for (int i = 0; i < n; i++) { dimValues[i] = MazeWorld.MinDimensions + i; dimNames[i] = dimValues[i].ToString(); }

            var shapes = (MazeShape[])Enum.GetValues(typeof(MazeShape));
            var shapeNames = new string[shapes.Length];
            var shapeValues = new int[shapes.Length];
            for (int i = 0; i < shapes.Length; i++) { shapeNames[i] = Loc.T(shapes[i].ToString()); shapeValues[i] = (int)shapes[i]; }

            var modes = RecordBook.KeptModes; // (records are Normal and Locked runs only)
            var modeNames = new string[modes.Length];
            var modeValues = new int[modes.Length];
            for (int i = 0; i < modes.Length; i++) { modeNames[i] = Loc.T(GameModes.Label(modes[i])); modeValues[i] = (int)modes[i]; }

            return new[]
            {
                FilterMenu(Loc.T("MAZE SIZE"), sizeNames, sizeValues, _recSize, v => _recSize = v),
                FilterMenu(Loc.T("DIFFICULTY"), diffNames, diffValues, _recDifficulty, v => _recDifficulty = v),
                FilterMenu(Loc.T("DIMENSIONS"), dimNames, dimValues, _recDims, v => _recDims = v),
                FilterMenu(Loc.T("SHAPE"), shapeNames, shapeValues, _recShape, v => _recShape = v),
                FilterMenu(Loc.T("MODE"), modeNames, modeValues, _recMode, v => _recMode = v),
            };
        }

        static string RecordClock(float t) => TimeFormat.Thousandths(t);

        void DrawPersonalRecords()
        {
            float rowH = 32f;
            int visible = Mathf.Clamp(Mathf.FloorToInt((UiScale.H - 470f) / rowH), 6, 18);
            const float SearchRow = 76f; // (the Steam ID search under the title)
            // The Mode column is as wide as the longest mode's name in the language in use (195 in English);
            // the columns after it, and the window, move out by the difference.
            float modeW = 195f;
            int modeNameSize = _rowLabel.fontSize;
            _rowLabel.fontSize = 17;
            foreach (var m in GameModes.MenuOrder)
                modeW = TextFit.Wide(modeW, Loc.T(GameModes.Label(m)), _rowLabel, 12f, 195f + Mathf.Max(0f, UiScale.W - 40f - 1240f));
            _rowLabel.fontSize = modeNameSize;
            float modeExtra = modeW - 195f;
            float w = 1240f + modeExtra, h = 250f + SearchRow + visible * rowH + 120f;
            var win = MpWindow(w, h);
            var viewing = RecordsShare.Viewing;

            TextFit.Label(new Rect(win.x, win.y + 16f, win.width, 32f),
                viewing != null ? Loc.F($"RECORDS: {Loc.Upper(viewing.name)}") : Loc.T("PERSONAL RECORDS"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 50f, win.width - 40f, 24f),
                viewing != null ? Loc.F($"{viewing.name}'s fastest Normal and Locked runs, shared on Steam {viewing.sharedOn}  ·  click a seed to load it")
                : Loc.T("Your fastest verified Normal and Locked runs  ·  click a seed to load it"), _seedInfo);

            // Look a player up by Steam ID: the box, SEARCH, back to MY RECORDS, and your own ID to give out.
            var ev = Event.current;
            float sy = win.y + 88f;
            var field = new Rect(win.x + 30f, sy, 430f, 54f);
            bool enterInBox = ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)
                && GUI.GetNameOfFocusedControl() == RecSearchField;
            _recSearchText = OnScreenKeyboard.TextBox(field, _recSearchText, 80, _seedField, RecSearchField, Loc.T("STEAM ID"));
            if (_recSearchText.Length == 0 && GUI.GetNameOfFocusedControl() != RecSearchField)
            {
                _seedInfo.normal.textColor = new Color(1f, 1f, 1f, 0.35f);
                TextFit.Label(field, Loc.T("Steam ID or friend code"), _seedInfo);
            }
            if (enterInBox && _recSearchText.Trim().Length > 0) { ev.Use(); SubmitRecordSearch(); }
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && _recSearchText.Trim().Length > 0 && !RecordsShare.Busy;
            if (PadNav.Button(new Rect(field.xMax + 12f, sy - 3f, 170f, 60f), Loc.T("SEARCH"), _midButton)) SubmitRecordSearch();
            GUI.enabled = wasEnabled && (viewing != null || RecordsShare.Busy || RecordsShare.Error.Length > 0 || _recBadId);
            if (PadNav.Button(new Rect(field.xMax + 194f, sy - 3f, 210f, 60f), Loc.T("MY RECORDS"), _midButton)) ShowMyRecords();
            GUI.enabled = wasEnabled;
            string myId = RecordsShare.MyId;
            float idx = field.xMax + 420f, idw = win.xMax - 30f - idx;
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(idx, sy - 6f, idw, 24f), Loc.T("YOUR STEAM ID"), _seedInfo);
            if (myId.Length > 0)
            {
                bool copied = Time.unscaledTime - _recCopiedTime < 1.5f;
                if (PadNav.Button(new Rect(idx, sy + 20f, idw, 38f), copied ? Loc.T("COPIED!") : Loc.F($"{myId}  ·  COPY"), _recIdButton ?? (_recIdButton = new GUIStyle(_midButton) { fontSize = 16 })))
                {
                    GUIUtility.systemCopyBuffer = myId;
                    _recCopiedTime = Time.unscaledTime;
                }
            }
            else
            {
                _seedInfo.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
                TextFit.Label(new Rect(idx, sy + 20f, idw, 38f), Loc.T("Steam isn't running"), _seedInfo);
            }

            // The five filters in one row.
            var menus = RecordFilterMenus();
            float gap = 12f, mx = win.x + 30f, mw = (win.width - 60f - gap * (menus.Length - 1)) / menus.Length;
            var headers = new Rect[menus.Length];
            for (int i = 0; i < menus.Length; i++) headers[i] = new Rect(mx + i * (mw + gap), win.y + 112f + SearchRow, mw, 48f);
            // Clicks go to the menus first, so an open list takes the click before the rows under it.
            if (GUI.enabled && ev.type == EventType.MouseDown && ev.button == 0 && DropdownClick(ev.mousePosition, menus, headers, ref _recOpenDropdown)) ev.Use();
            for (int i = 0; i < menus.Length; i++)
                TextFit.Label(new Rect(headers[i].x - 6f, headers[i].y - 30f, headers[i].width + 12f, 26f), menus[i].title, _label);

            // Columns: the row starts with the time and ends with the seed.
            float x0 = win.x + 34f, hy = win.y + 184f + SearchRow;
            // (First, a narrow column: ▶ to watch the run, or whether it checked out.)
            float[] cx = { x0 + 48f, x0 + 190f, x0 + 305f, x0 + 430f, x0 + 510f, x0 + 615f, x0 + 820f + modeExtra, x0 + 905f + modeExtra, x0 + 1020f + modeExtra };
            string[] heads = { Loc.T("SCORE"), Loc.T("SIZE"), Loc.T("DIFFICULTY"), Loc.T("DIMS"), Loc.T("SHAPE"), Loc.T("MODE"), Loc.T("SHIFTS"), Loc.T("DATE"), Loc.T("SEED") };
            string hoverWhy = "";
            bool hoverUnverified = false; // (the hint under the pointer is about a run that didn't check out)
            _colHeader.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < heads.Length; i++) TextFit.Label(new Rect(cx[i], hy, 160f, 24f), heads[i], _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;

            var rows = FilteredRecords();
            int maxScroll = Mathf.Max(0, rows.Count - visible);
            float ry0 = hy + 30f;
            var listRect = new Rect(win.x + 16f, ry0, win.width - 32f, visible * rowH);
            if (GUI.enabled && _recOpenDropdown < 0 && ev.type == EventType.ScrollWheel && listRect.Contains(ev.mousePosition))
            {
                _recScroll += ev.delta.y > 0 ? 3 : -3;
                ev.Use();
            }
            _recScroll = Mathf.Clamp(_recScroll, 0, maxScroll);

            int oldSize = _rowLabel.fontSize;
            _rowLabel.fontSize = 17;
            for (int v = 0; v < visible && _recScroll + v < rows.Count; v++)
            {
                int i = _recScroll + v;
                var e = rows[i];
                var rr = new Rect(listRect.x, ry0 + v * rowH, listRect.width, rowH - 3f);
                Fill(rr, i == 0 ? new Color(1f, 0.82f, 0.25f, 0.16f) : new Color(1f, 1f, 1f, i % 2 == 0 ? 0.035f : 0f));
                SeedCode.TryDecode(e.seed, out var size, out var diff, out int dims, out var shape, out _);
                _rowLabel.normal.textColor = i == 0 ? PodiumGold : Color.white;
                TextFit.Label(new Rect(cx[0], rr.y, 140f, rr.height), RecordClock(e.ShownScore), _rowLabel); // (the time plus the solo penalty for extra shifts)
                _rowLabel.normal.textColor = new Color(0.86f, 0.86f, 0.92f);
                TextFit.Label(new Rect(cx[1], rr.y, 115f, rr.height), Loc.T(size.ToString()), _rowLabel);
                TextFit.Label(new Rect(cx[2], rr.y, 125f, rr.height), Loc.T(diff.ToString()), _rowLabel);
                TextFit.Label(new Rect(cx[3], rr.y, 85f, rr.height), dims.ToString(), _rowLabel);
                TextFit.Label(new Rect(cx[4], rr.y, 105f, rr.height), Loc.T(shape.ToString()), _rowLabel);
                TextFit.Label(new Rect(cx[5], rr.y, modeW, rr.height), Loc.T(GameModes.Label((GameMode)e.mode)), _rowLabel);
                TextFit.Label(new Rect(cx[6], rr.y, 85f, rr.height), e.shifts.ToString(), _rowLabel);
                TextFit.Label(new Rect(cx[7], rr.y, 115f, rr.height), e.date ?? "", _rowLabel);
                bool noHint = hoverWhy.Length == 0;
                DrawRunCell(new Rect(x0 - 6f, rr.y, 44f, rr.height), e, viewing, ev, ref hoverWhy);
                // (Whether this row's hint is the "Unverified" one, from the record itself: the hint's words are translated.)
                if (noHint && hoverWhy.Length > 0) hoverUnverified = viewing != null && RecordVerify.Of(viewing, e).check == RecordCheck.Failed;
                // The seed is a link: click it to open Load Seed with it filled in.
                var seedText = new GUIContent(e.seed.ToString());
                var seedRect = new Rect(cx[8] - 4f, rr.y, _rowLabel.CalcSize(seedText).x + 8f, rr.height);
                if (_recOpenDropdown < 0) PadNav.Target(seedRect);
                bool hover = GUI.enabled && _recOpenDropdown < 0 && seedRect.Contains(ev.mousePosition);
                if (hover) Fill(seedRect, new Color(1f, 0.82f, 0.25f, 0.18f));
                _rowLabel.normal.textColor = hover ? Color.white : Gold;
                TextFit.Label(new Rect(cx[8], rr.y, 150f, rr.height), seedText, _rowLabel);
                Fill(new Rect(cx[8], rr.yMax - 6f, seedRect.width - 8f, UiScale.Hair(1f)), hover ? Color.white : new Color(1f, 0.86f, 0.3f, 0.5f));
                if (hover && ev.type == EventType.MouseDown && ev.button == 0)
                {
                    ev.Use();
                    OpenSeedWindowWith(e.seed, (GameMode)e.mode);
                }
            }
            _rowLabel.fontSize = oldSize;
            _rowLabel.normal.textColor = Color.white;

            // Count / empty / scroll position.
            _seedInfo.normal.textColor = SteamBlue;
            if (RecordsShare.Busy || RecordsShare.Error.Length > 0 || _recBadId) _seedInfo.normal.textColor = RecordsShare.Busy ? SteamBlue : new Color(1f, 0.55f, 0.45f);
            // (RecordsShare's messages, the hover hint and the watch note come already translated.)
            string note = RecordsShare.Busy ? Loc.T("Looking up their records on Steam…")
                : _recBadId ? Loc.T("That isn't a Steam ID: paste the 17-digit Steam ID (or a profile link), or type a friend code.")
                : RecordsShare.Error.Length > 0 ? RecordsShare.Error
                : viewing == null && _recAll.Count == 0 ? Loc.T("No records yet: solve a maze and your time is saved here.")
                : rows.Count == 0 ? Loc.T("No records match these filters.")
                : rows.Count > visible ? Loc.F($"Showing {_recScroll + 1}–{Mathf.Min(rows.Count, _recScroll + visible)} of {rows.Count} records  ·  scroll for more")
                : rows.Count == 1 ? Loc.F($"{rows.Count} record") : Loc.F($"{rows.Count} records");
            if (viewing == null && !RecordsShare.Busy && RecordsShare.Error.Length == 0 && !_recBadId && RecordsShare.MyStatus.Length > 0 && _recAll.Count > 0)
                note += "  ·  " + RecordsShare.MyStatus; // (whether yours are shared on Steam yet)
            if (hoverWhy.Length > 0) { note = hoverWhy; _seedInfo.normal.textColor = hoverUnverified ? new Color(1f, 0.6f, 0.45f) : SteamBlue; }
            if (_watchNote.Length > 0 && hoverWhy.Length == 0) { note = _watchNote; _seedInfo.normal.textColor = new Color(1f, 0.6f, 0.45f); }
            float ny = rows.Count == 0 ? ry0 + 2f * rowH : listRect.yMax + 4f;
            TextFit.Label(new Rect(win.x + 20f, ny, win.width - 40f, 28f), note, _seedInfo);

            // Buttons: clear the filters, back.
            float bw = 240f, by = win.yMax - 80f;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 60f), Loc.T("CLEAR FILTERS"), _midButton)) ClearRecordFilters();
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 60f), Loc.T("BACK"), _bigButton)) { _recOpenDropdown = -1; if (!RecordsBackToRecent()) _lbPage = LbPage.Choose; }

            // Headers, then the open list last, so it sits on top of the rows.
            for (int i = 0; i < menus.Length; i++) DrawDropHeader(headers[i], menus[i], open: _recOpenDropdown == i);
            if (_recOpenDropdown >= 0 && _recOpenDropdown < menus.Length) DrawDropList(headers[_recOpenDropdown], menus[_recOpenDropdown]);
            SwallowOutside(win);
        }
    }
}
