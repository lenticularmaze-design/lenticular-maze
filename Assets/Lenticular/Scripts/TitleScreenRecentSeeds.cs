using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// RECENT SEEDS (Load Seed window → RECENT SEEDS): the last 25 seeds you ran, newest first, each
    /// once: the date and time you started on it, the mode, then the seed (see <see cref="RecentSeeds"/>).
    /// Clicking a seed goes back to the Load Seed window with it filled in; BACK goes back without one.
    /// </summary>
    public partial class TitleScreen
    {
        bool _recentSeedsOpen;
        int _recentSeedsScroll;
        List<RecentSeeds.Entry> _recentSeeds = new List<RecentSeeds.Entry>();

        public bool RecentSeedsOpen => _recentSeedsOpen;

        public void OpenRecentSeeds()
        {
            _recentSeeds = RecentSeeds.All();
            _recentSeedsScroll = 0;
            _seedOpenDropdown = -1;
            _recentSeedsOpen = true;
            GUI.FocusControl(null);
        }

        /// <summary>Back to the Load Seed window (as it was).</summary>
        public void CloseRecentSeeds() => _recentSeedsOpen = false;

        /// <summary>The Load Seed window with this seed filled in (and Run As Locked if it was run with the Locked rules).</summary>
        void PickRecentSeed(RecentSeeds.Entry e)
        {
            _recentSeedsOpen = false;
            OpenSeedWindowWith(e.Code, (GameMode)e.mode);
        }

        static string SeedShown(long code) => $"{code / SeedCode.MazeNumberLimit} {code % SeedCode.MazeNumberLimit:000000}";

        void DrawRecentSeeds()
        {
            float rowH = 34f;
            int visible = Mathf.Clamp(Mathf.FloorToInt((UiScale.H - 400f) / rowH), 6, RecentSeeds.Max);
            float w = 860f, h = 150f + visible * rowH + 120f;
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0f, 0f, 0f, 0.55f));
            var win = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            UiLook.Window(win, new Color(0.06f, 0.06f, 0.09f, 0.98f));
            PadNav.BeginLayer();

            TextFit.Label(new Rect(win.x, win.y + 16f, win.width, 32f), Loc.T("RECENT SEEDS"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 50f, win.width - 40f, 24f),
                Loc.F($"The last {RecentSeeds.Max} seeds you ran, newest first  ·  click a seed to load it"), _seedInfo);

            float x0 = win.x + 40f, hy = win.y + 90f;
            float[] cx = { x0, x0 + 150f, x0 + 250f, x0 + 520f };
            string[] heads = { Loc.T("DATE"), Loc.T("TIME##of day"), Loc.T("MODE"), Loc.T("SEED") };
            _colHeader.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < heads.Length; i++) TextFit.Label(new Rect(cx[i], hy, i == 2 ? 260f : 140f, 24f), heads[i], _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;

            var ev = Event.current;
            var rows = _recentSeeds;
            int maxScroll = Mathf.Max(0, rows.Count - visible);
            float ry0 = hy + 32f;
            var listRect = new Rect(win.x + 16f, ry0, win.width - 32f, visible * rowH);
            if (GUI.enabled && ev.type == EventType.ScrollWheel && listRect.Contains(ev.mousePosition))
            {
                _recentSeedsScroll += ev.delta.y > 0 ? 3 : -3;
                ev.Use();
            }
            _recentSeedsScroll = Mathf.Clamp(_recentSeedsScroll, 0, maxScroll);

            int oldSize = _rowLabel.fontSize;
            _rowLabel.fontSize = 17;
            for (int v = 0; v < visible && _recentSeedsScroll + v < rows.Count; v++)
            {
                int i = _recentSeedsScroll + v;
                var e = rows[i];
                var rr = new Rect(listRect.x, ry0 + v * rowH, listRect.width, rowH - 3f);
                Fill(rr, new Color(1f, 1f, 1f, i % 2 == 0 ? 0.035f : 0f));
                var t = e.LocalTime;
                _rowLabel.normal.textColor = new Color(0.86f, 0.86f, 0.92f);
                TextFit.Label(new Rect(cx[0], rr.y, 140f, rr.height), t == System.DateTime.MinValue ? "" : t.ToString("yyyy-MM-dd"), _rowLabel);
                TextFit.Label(new Rect(cx[1], rr.y, 95f, rr.height), t == System.DateTime.MinValue ? "" : t.ToString("HH:mm"), _rowLabel);
                TextFit.Label(new Rect(cx[2], rr.y, 260f, rr.height), Loc.T(GameModes.Label((GameMode)e.mode)), _rowLabel);

                // The seed is the link: back to Load Seed with it filled in.
                var seedText = new GUIContent(Loc.Keep(SeedShown(e.Code)));
                var seedRect = new Rect(cx[3] - 4f, rr.y, Mathf.Min(_rowLabel.CalcSize(seedText).x, 240f) + 8f, rr.height);
                PadNav.Target(seedRect);
                bool hover = GUI.enabled && seedRect.Contains(ev.mousePosition);
                if (hover) Fill(seedRect, new Color(1f, 0.82f, 0.25f, 0.18f));
                _rowLabel.normal.textColor = hover ? Color.white : Gold;
                TextFit.Label(new Rect(cx[3], rr.y, 240f, rr.height), seedText, _rowLabel);
                Fill(new Rect(cx[3], rr.yMax - 6f, seedRect.width - 8f, UiScale.Hair(1f)), hover ? Color.white : new Color(1f, 0.86f, 0.3f, 0.5f));
                if (hover && ev.type == EventType.MouseDown && ev.button == 0) { ev.Use(); PickRecentSeed(e); break; }
                if (PadNav.Clicked(seedRect)) { PickRecentSeed(e); break; }
            }
            _rowLabel.fontSize = oldSize;
            _rowLabel.normal.textColor = Color.white;

            _seedInfo.normal.textColor = SteamBlue;
            string note = rows.Count == 0 ? Loc.T("Nothing yet: the seeds you run will be listed here.")
                : rows.Count > visible ? Loc.F($"Showing {_recentSeedsScroll + 1}–{Mathf.Min(rows.Count, _recentSeedsScroll + visible)} of {rows.Count}  ·  scroll for more")
                : rows.Count == 1 ? Loc.T("1 seed") : Loc.F($"{rows.Count} seeds");
            float ny = rows.Count == 0 ? ry0 + 2f * rowH : listRect.yMax + 4f;
            TextFit.Label(new Rect(win.x + 20f, ny, win.width - 40f, 28f), note, _seedInfo);

            if (_recentSeedsOpen && PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 80f, 220f, 60f), Loc.T("BACK"), _bigButton)) CloseRecentSeeds();
            TextFit.Label(new Rect(win.x, win.yMax - 20f, win.width, 18f), Loc.T("Esc to go back"), _body);
            if (ev.type == EventType.MouseDown && !win.Contains(ev.mousePosition)) ev.Use();
        }
    }
}
