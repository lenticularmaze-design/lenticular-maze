using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// RECENT OPPONENTS (from the Multiplayer window): the last 100 real players you've played online,
    /// newest first, by name (the Steam ID stays hidden), with the date, time and what you played. Click a name for a small
    /// window: their ACCOLADES or PERSONAL RECORDS (looked up as if their Steam ID had been searched for; BACK there returns here), or CLOSE.
    /// </summary>
    public partial class TitleScreen
    {
        bool _recentWindow;
        int _recentScroll;
        List<RecentOpponents.Entry> _recentList = new List<RecentOpponents.Entry>();
        bool _recordsFromRecent; // the records page was opened from here: its BACK comes back here

        public bool RecentOpponentsOpen => _recentWindow;

        public void OpenRecentOpponents()
        {
            _recentList = RecentOpponents.All();
            _recentPickId = 0;
            _recentScroll = 0;
            _mpWindow = false;
            _recentWindow = true;
        }

        /// <summary>Back to the Multiplayer window.</summary>
        public void CloseRecentOpponents()
        {
            _recentWindow = false;
            _mpWindow = true;
        }

        /// <summary>Open this player's personal records (as if their Steam ID had been searched for).</summary>
        public void ShowOpponentRecords(ulong steamId)
        {
            _recentWindow = false;
            OpenLeaderboards();
            OpenPersonalRecords();
            ClearRecordFilters();
            _recSearchText = ""; // (the Steam ID stays hidden: looked up directly, the title shows their name)
            _recBadId = false;
            RecordsShare.Search(steamId);
            _recordsFromRecent = true;
        }

        // ---- The player window: clicking a name asks what to look at ----

        ulong _recentPickId;              // the player whose window is open (0 = none)
        string _recentPickName = "";
        bool _accFromRecent;              // the accolades page was opened from here: its BACK comes back here

        /// <summary>The small window over the list: ACCOLADES, PERSONAL RECORDS or CLOSE for this player.</summary>
        bool RecentPickOpen => _recentWindow && _recentPickId != 0;

        void OpenRecentPick(RecentOpponents.Entry e, string shownName)
        {
            _recentPickId = e.SteamId;
            _recentPickName = shownName;
        }

        /// <summary>Esc on the recent opponents list: closes the player window first. True if it did.</summary>
        bool RecentPickBack()
        {
            if (!RecentPickOpen) return false;
            _recentPickId = 0;
            return true;
        }

        /// <summary>Open this player's accolades (looked up by Steam ID, which stays hidden: the window shows their name).</summary>
        public void ShowOpponentAccolades(ulong steamId)
        {
            _recentWindow = false;
            _recentPickId = 0;
            OpenLeaderboards();
            OpenAccolades();
            _accSearch = "";
            Accolades.Search(steamId.ToString());
            _accFromRecent = true;
        }

        /// <summary>BACK on the accolades page: to the recent opponents list if it came from there.</summary>
        bool AccoladesBackToRecent()
        {
            if (!_accFromRecent) return false;
            _accFromRecent = false;
            CloseLeaderboards();
            OpenRecentOpponents();
            return true;
        }

        void DrawRecentPick()
        {
            var win = MpWindow(560f, 330f);
            TextFit.Label(new Rect(win.x, win.y + 20f, win.width, 32f), Loc.Keep(_recentPickName), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 56f, win.width - 40f, 26f), Loc.T("What would you like to look at?"), _seedInfo);
            float bw = win.width - 120f, bx = win.x + 60f;
            ulong id = _recentPickId;
            if (!Demo.On && PadNav.Button(new Rect(bx, win.y + 96f, bw, 60f), Loc.T("ACCOLADES"), _bigButton)) { ShowOpponentAccolades(id); return; }
            if (!Demo.On && PadNav.Button(new Rect(bx, win.y + 166f, bw, 60f), Loc.T("PERSONAL RECORDS"), _bigButton)) { _recentPickId = 0; ShowOpponentRecords(id); return; }
            if (PadNav.Button(new Rect(bx, win.y + 236f, bw, 60f), Loc.T("CLOSE"), _midButton)) _recentPickId = 0;
            SwallowOutside(win);
        }

        /// <summary>BACK on the records page: to the recent opponents list if it came from there.</summary>
        bool RecordsBackToRecent()
        {
            if (!_recordsFromRecent) return false;
            _recordsFromRecent = false;
            CloseLeaderboards();
            OpenRecentOpponents();
            return true;
        }

        void DrawRecentOpponents()
        {
            // The player window over the list: the list ignores clicks under it.
            bool pick = RecentPickOpen;
            bool enabledIn = GUI.enabled;
            if (pick) GUI.enabled = false;
            DrawRecentList();
            GUI.enabled = enabledIn;
            if (pick && _recentWindow) DrawRecentPick();
        }

        void DrawRecentList()
        {
            float rowH = 34f;
            int visible = Mathf.Clamp(Mathf.FloorToInt((UiScale.H - 420f) / rowH), 6, 16);
            float w = 1100f, h = 190f + visible * rowH + 110f;
            var win = MpWindow(w, h);

            TextFit.Label(new Rect(win.x, win.y + 16f, win.width, 32f), Loc.T("RECENT OPPONENTS"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 50f, win.width - 40f, 24f),
                Loc.F($"The last {RecentOpponents.Max} players you've played online, newest first  ·  click a name to see their accolades or personal records"), _seedInfo);

            float x0 = win.x + 34f, hy = win.y + 92f;
            float[] cx = { x0, x0 + 340f, x0 + 480f, x0 + 590f };
            string[] heads = { Loc.T("PLAYER"), Loc.T("DATE"), Loc.T("TIME##of day"), Loc.T("MODE") };
            _colHeader.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < heads.Length; i++) TextFit.Label(new Rect(cx[i], hy, 200f, 24f), heads[i], _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;

            var ev = Event.current;
            var rows = _recentList;
            int maxScroll = Mathf.Max(0, rows.Count - visible);
            float ry0 = hy + 32f;
            var listRect = new Rect(win.x + 16f, ry0, win.width - 32f, visible * rowH);
            if (GUI.enabled && ev.type == EventType.ScrollWheel && listRect.Contains(ev.mousePosition))
            {
                _recentScroll += ev.delta.y > 0 ? 3 : -3;
                ev.Use();
            }
            _recentScroll = Mathf.Clamp(_recentScroll, 0, maxScroll);

            int oldSize = _rowLabel.fontSize;
            _rowLabel.fontSize = 17;
            for (int v = 0; v < visible && _recentScroll + v < rows.Count; v++)
            {
                int i = _recentScroll + v;
                var e = rows[i];
                var rr = new Rect(listRect.x, ry0 + v * rowH, listRect.width, rowH - 3f);
                Fill(rr, new Color(1f, 1f, 1f, i % 2 == 0 ? 0.035f : 0f));
                var t = e.LocalTime;

                // Their name is the link to their personal records (the Steam ID itself isn't shown).
                string shown = string.IsNullOrWhiteSpace(e.name) || e.name == "[unknown]" ? Loc.T("Unknown player") : Loc.Keep(e.name);
                var idText = new GUIContent(shown);
                var idRect = new Rect(cx[0] - 4f, rr.y, Mathf.Min(_rowLabel.CalcSize(idText).x, 320f) + 8f, rr.height);
                PadNav.Target(idRect);
                bool hover = GUI.enabled && idRect.Contains(ev.mousePosition);
                if (hover) Fill(idRect, new Color(1f, 0.82f, 0.25f, 0.18f));
                _rowLabel.normal.textColor = hover ? Color.white : Gold;
                TextFit.Label(new Rect(cx[0], rr.y, 320f, rr.height), idText, _rowLabel);
                Fill(new Rect(cx[0], rr.yMax - 6f, idRect.width - 8f, UiScale.Hair(1f)), hover ? Color.white : new Color(1f, 0.86f, 0.3f, 0.5f));
                if (hover && ev.type == EventType.MouseDown && ev.button == 0)
                {
                    ev.Use();
                    OpenRecentPick(e, shown);
                    break;
                }
                if (PadNav.Clicked(idRect)) { OpenRecentPick(e, shown); break; }

                _rowLabel.normal.textColor = new Color(0.86f, 0.86f, 0.92f);
                TextFit.Label(new Rect(cx[1], rr.y, 125f, rr.height), t == System.DateTime.MinValue ? "" : t.ToString("yyyy-MM-dd"), _rowLabel);
                TextFit.Label(new Rect(cx[2], rr.y, 95f, rr.height), t == System.DateTime.MinValue ? "" : t.ToString("HH:mm"), _rowLabel);
                TextFit.Label(new Rect(cx[3], rr.y, win.xMax - cx[3] - 24f, rr.height), RecentModeText(e.mode), _rowLabel);
            }
            _rowLabel.fontSize = oldSize;
            _rowLabel.normal.textColor = Color.white;

            _seedInfo.normal.textColor = SteamBlue;
            string note = rows.Count == 0 ? Loc.T("Nobody yet: the players from your online matches will be listed here.")
                : rows.Count > visible ? Loc.F($"Showing {_recentScroll + 1}–{Mathf.Min(rows.Count, _recentScroll + visible)} of {rows.Count}  ·  scroll for more")
                : rows.Count == 1 ? Loc.F($"{rows.Count} player") : Loc.F($"{rows.Count} players");
            float ny = rows.Count == 0 ? ry0 + 2f * rowH : listRect.yMax + 4f;
            TextFit.Label(new Rect(win.x + 20f, ny, win.width - 40f, 28f), note, _seedInfo);

            if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 80f, 220f, 60f), Loc.T("BACK"), _bigButton)) CloseRecentOpponents();
            SwallowOutside(win);
        }

        /// <summary>
        /// What was played, in the language in use. The list is a file, so it's saved in English
        /// (MultiplayerSession.NoteRecentOpponents: "Ranked race · Normal", "Private Party Night · Hot Potato",
        /// "Unranked Infected"); here that is taken apart and put together again translated. Anything
        /// that isn't one of those is shown as it was saved.
        /// </summary>
        static string RecentModeText(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return "";
            const string party = " Party Night · ", race = " race · ";
            int space = saved.IndexOf(' ');
            string kind = space > 0 ? saved.Substring(0, space) : "";
            bool priv = kind == "Private", ranked = kind == "Ranked";
            if (!priv && !ranked && kind != "Unranked") return Loc.Keep(saved);
            string rest = saved.Substring(space); // (from the space on)
            if (rest.StartsWith(party, System.StringComparison.Ordinal))
            {
                string name = Loc.T(rest.Substring(party.Length)); // (the arcade mode: MatchSettings.ArcadeName)
                return priv ? Loc.F($"Private Party Night · {name}") : ranked ? Loc.F($"Ranked Party Night · {name}") : Loc.F($"Unranked Party Night · {name}");
            }
            if (rest.StartsWith(race, System.StringComparison.Ordinal))
            {
                string name = Loc.T(rest.Substring(race.Length)); // (the mode: GameModes.Label)
                return priv ? Loc.F($"Private race · {name}") : ranked ? Loc.F($"Ranked race · {name}") : Loc.F($"Unranked race · {name}");
            }
            string arcade = Loc.T(rest.Substring(1)); // (the arcade mode: MatchSettings.ArcadeName)
            return priv ? Loc.F($"Private {arcade}") : ranked ? Loc.F($"Ranked {arcade}") : Loc.F($"Unranked {arcade}");
        }
    }
}
