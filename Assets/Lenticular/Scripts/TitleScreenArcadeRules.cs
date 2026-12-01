using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Every arcade mode's rules, shown in their own pop-up (the RULES button under the MODE menu
    /// in the arcade and private lobby setup windows), large enough to read.
    /// </summary>
    public partial class TitleScreen
    {
        bool _rulesWindow;
        GUIStyle _rulesBody;
        Vector2 _rulesScroll;

        /// <summary>The bots line under the RULES button and at the end of the pop-up.</summary>
        string BotsRuleLine(bool bots, bool party) => !bots ? Loc.T("Bots off: real players only.")
            : _mpSetup == MpSetup.Private ? (party ? Loc.T("Bots fill the empty places when you start (the same bots all party).") : Loc.T("Bots fill the empty places when you start."))
            : Loc.F($"Bots fill empty places after {MultiplayerSession.BotFillSeconds} s with nobody new joining.");

        /// <summary>A mode's title, colour and rules, one point per line.</summary>
        static (string title, Color colour, string[] lines) ArcadeRules(ArcadeMode mode)
        {
            string act = KeyBindings.Hint(GameAction.Action);
            switch (mode)
            {
                case ArcadeMode.Party: return (Loc.T("PARTY NIGHT"), PartyPink, new[]
                {
                    Loc.F($"{MatchSettings.PartyRounds} rounds, each a different arcade mode picked at random, with a running scoreboard."),
                    Loc.T("Every round scores 10, 7, 5, 4, 3, 2, 1 points by placing. Players who tie each get the full points for that place (the next place is skipped)."),
                    Loc.T("In Infected, the survivors share 1st, then the zombies by their score clock (counts up while you survive, down once you are a zombie, +1 minute a catch; the first zombie starts at 3 minutes)."),
                    Loc.T("In The Minotaur, the runners place among themselves, and the Minotaur scores up to 10 for the share of runners it kept from escaping."),
                    Loc.T("Most points after the last round wins, with a podium at the end."),
                    Loc.T("Online, the next round starts by itself 10 s after everyone's done (or leave). Solo, press NEXT ROUND."),
                });
                case ArcadeMode.Infected: return (Loc.T("INFECTED"), new Color(0.6f, 1f, 0.45f), new[]
                {
                    Loc.T("Medium or Large mazes, 9 dimensions. One player starts as the zombie and runs 25% faster."),
                    Loc.T("Catch a survivor in your own dimension and they join the horde."),
                    Loc.T("Survivors must last 3:00, plus 0:30 for every infection. Shift dimensions to hide."),
                    Loc.T("Score clock: it counts up while you survive and stops when you are caught, then counts down for as long as you are a zombie; every catch adds 1:00. The first zombie starts at 3:00 and counts down from GO. Survivors share 1st, then zombies by their clocks (they can go below zero)."),
                    Loc.T("Everyone spawns somewhere random. There's no goal."),
                });
                case ArcadeMode.Collapse: return (Loc.T("COLLAPSE"), new Color(1f, 0.62f, 0.35f), new[]
                {
                    Loc.T("Race to the goal through 9 dimensions."),
                    Loc.T("Large or Huge mazes, each dimension cut into small walled areas: reaching the goal takes 4 to 8 shifts."),
                    Loc.T("From 0:15, every 15 s one dimension collapses and is gone for good. Its map flashes red first."),
                    Loc.T("Caught in a collapsing dimension, or cut off from the goal? Back to the start."),
                    Loc.T("Placings go by finish time, plus TRIPLE the usual penalty for each shift over the fewest possible (Normal 6 s, Hard 4.5 s, Expert 3 s a shift)."),
                });
                case ArcadeMode.King: return (Loc.T("KING OF THE DIMENSION"), RoyalPurple, new[]
                {
                    Loc.T("Medium or Large mazes, always 9 dimensions."),
                    Loc.T("A zone appears in one dimension for 30 s, then moves somewhere else."),
                    Loc.T("Get there fast: the first to arrive score 110 down to 101, then 60 to 51, then 35 to 26. You score once per zone."),
                    Loc.T("5 minutes. Most points wins."),
                });
                case ArcadeMode.Heist: return (Loc.T("KEY HEIST"), BrassColour, new[]
                {
                    Loc.T("There's one key. Grab it, or catch whoever holds it in their dimension to steal it."),
                    Loc.T("Whoever takes the key is safe from being caught for 5 s."),
                    Loc.T("The goal appears at 3:00. Reach it holding the key to win. Always 9 dimensions."),
                });
                case ArcadeMode.Coins: return (Loc.T("COIN RUSH"), CoinGold, new[]
                {
                    Loc.T("3 minutes, 9 dimensions. Most points wins."),
                    Loc.T("Every 15 s, 5 silver coins (5 points each) appear in each dimension."),
                    Loc.T("Every 30 s, one huge gold coin (50 points) appears."),
                    Loc.T("There are holes in the floor: a fall loses half your coins."),
                });
                case ArcadeMode.Potato: return (Loc.T("HOT POTATO"), BombRed, new[]
                {
                    Loc.T("One bomb on a 20 s fuse. Catch someone to pass it on. The carrier runs 25% faster."),
                    Loc.T("A pass resets the fuse. No passing straight back for 10 s, and one pass per 0.5 s."),
                    Loc.T("From 3:00 the fuse never resets, you can pass to anyone, and one pass per 1 s."),
                    Loc.T("The carrier sees everyone on the maps; everyone else sees only the runners in their own dimension."),
                    Loc.T("When the fuse runs out, the carrier is out. Last one standing wins. Small or Medium maps."),
                });
                case ArcadeMode.ThinIce: return (Loc.T("THIN ICE"), IceBlue, new[]
                {
                    Loc.T("An open arena. Every tile you leave drops a second later, in that dimension only."),
                    Loc.T("Stand still for 3 s and the tile under you cracks too."),
                    Loc.T("Shift dimensions to find floor. Fall and you're out."),
                    Loc.T("From 3:00 the edge melts. Last one standing wins."),
                });
                case ArcadeMode.Minotaur: return (Loc.T("THE MINOTAUR"), MinoRed, new[]
                {
                    Loc.T("One player is the Minotaur. Everyone else is a gladiator runner."),
                    Loc.T("Runners collect their own 7 threads (shown only on their own map), then hold the button at their dimension's door for 7 s to escape. Each dimension has one door and one lever, the same for everyone."),
                    Loc.T("A runner can't shift again for 7 s after shifting. Opening a door sounds a horn and shows the door on the Minotaur's map."),
                    Loc.F($"The Minotaur is faster, sees runners in its own dimension, their scent and every thread picked up, and shifts in half a second. Tap {act} to charge through a wall (it rebuilds after 20 s); hold {act} to roar and see every runner for 3 s."),
                    Loc.T("Caught runners drop half their threads and are caged in the middle: 30 s the first time, 45 s the second, 60 s after that (a countdown shows over their head)."),
                    Loc.T("Hold the button at a lever for 3 s to free whoever is next to go when you finish (two runners pulling at once free two). Anyone caged can be freed once their wait is up."),
                    Loc.T("A round lasts up to 10:00 and ends sooner once no runner is free. Escaped runners place first, then the Minotaur, then runners still free, then the caged."),
                    Loc.T("Freeing someone earns you a thread, and each rescue counts as escaping 20 s sooner when places are decided."),
                });
                case ArcadeMode.PropHunt: return (Loc.T("PROP HUNT"), PropTeal, new[]
                {
                    Loc.T("A Small maze, 9 dimensions, 4 minutes. One seeker; everyone else hides as a prop from a random skin."),
                    Loc.F($"Hiders move 25% faster and can change their disguise with {act} (3 times). Their name and runner stay hidden until they're found."),
                    Loc.T("Stay 30 s in one dimension and you start to glow, brighter and brighter over 15 s, so seekers can spot you. Shift to hide again (then no shifting for 5 s)."),
                    Loc.F($"The seeker waits 20 s, then hunts. Press {act} at a prop to guess, as often as you like: a wrong guess freezes you for 2 s."),
                    Loc.T("Found hiders become seekers, and each find adds 30 s to the clock."),
                    Loc.T("Placing: hiders never found share 1st. Then score time: a hider's counts up until they're found; the first seeker's is the time left on the match clock. Every find +30 s; every wrong guess -5 s (the first seeker's only once there's another seeker)."),
                });
                case ArcadeMode.Trails: return (Loc.T("TRAILS"), TrailNeon, new[]
                {
                    Loc.T("A Large open arena with no walls, 9 dimensions. Everyone starts on a random tile."),
                    Loc.T("You never stop running: just steer (left and right) and shift dimensions."),
                    Loc.T("Stopped against the arena edge for 2 s in all (turning doesn't reset it) costs a life."),
                    Loc.T("As you move you leave a trail behind you, in the dimension you left it in: your last 10 tiles."),
                    Loc.T("3 lives. Running into any trail (your own too) or another runner costs a life, and so does shifting onto a trail."),
                    Loc.T("Someone losing a life to your trail is a takedown: your trail grows by 5 tiles."),
                    Loc.T("After each lost life your trail is gone and you start again on a safe tile with room to move. You wait there until you steer (2 s at most)."),
                    Loc.T("No U-turns: you can't turn to face straight back into your own trail."),
                    Loc.T("From 3:00 a dimension collapses every 20 s (its map flashes red first). Caught in it: a life lost."),
                    Loc.T("Last one with lives left wins (10 minutes at most). For places, each takedown counts as lasting 20 s longer."),
                });
                default: return (Loc.Upper(Loc.T(MatchSettings.ArcadeName(mode))), Gold, new string[0]);
            }
        }

        /// <summary>The setup window's RULES button (under the MODE menu) and the bots line beside it.</summary>
        void DrawRulesButton(Rect modeHeader, Rect area)
        {
            var (_, colour, _) = ArcadeRules(_mpSettings.party ? ArcadeMode.Party : _mpSettings.arcade);
            var b = new Rect(modeHeader.x, modeHeader.yMax + 10f, modeHeader.width, 44f);
            Fill(new Rect(b.x, b.yMax - 3f, b.width, 3f), colour);
            if (PadNav.Button(b, Loc.T("RULES"), _midButton)) { _rulesWindow = true; _rulesScroll = Vector2.zero; _mpOpenDropdown = -1; }
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(area.x, b.yMax + 16f, area.width, 26f), BotsRuleLine(_mpSettings.bots, _mpSettings.party), _seedInfo);
        }

        /// <summary>The rules pop-up: the mode's rules as spaced points, big enough to read.</summary>
        void DrawRulesWindow()
        {
            if (_rulesBody == null)
            {
                _rulesBody = new GUIStyle(GUI.skin.label) { fontSize = 23, wordWrap = true, alignment = TextAnchor.UpperLeft };
                _rulesBody.padding = new RectOffset(0, 0, 0, 0);
                _rulesBody.normal.textColor = Color.white;
            }
            var (title, colour, lines) = ArcadeRules(_mpSettings.party ? ArcadeMode.Party : _mpSettings.arcade);
            var all = new string[lines.Length + 1];
            System.Array.Copy(lines, all, lines.Length);
            all[lines.Length] = BotsRuleLine(_mpSettings.bots, _mpSettings.party);

            float w = Mathf.Min(1040f, UiScale.W - 60f);
            const float bullet = 30f, gap = 18f, top = 84f, bottom = 110f;
            float textW = w - 80f - bullet - 20f;
            float contentH = 0f;
            foreach (var line in all) contentH += _rulesBody.CalcHeight(new GUIContent(line), textW) + gap;
            float h = Mathf.Min(top + contentH + bottom, UiScale.H - 60f);
            var win = MpWindow(w, h);

            _label.normal.textColor = colour;
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 36f), Loc.F($"{title}  ·  RULES"), _label);
            _label.normal.textColor = Color.white;
            Fill(new Rect(win.x + 40f, win.y + 60f, win.width - 80f, 2f), new Color(colour.r, colour.g, colour.b, 0.5f));

            var view = new Rect(win.x + 40f, win.y + top, win.width - 80f, win.height - top - bottom);
            PadScroll(ref _rulesScroll, contentH - view.height);   // (the right stick scrolls)
            _rulesScroll = GUI.BeginScrollView(view, _rulesScroll, new Rect(0f, 0f, view.width - 20f, contentH));
            float y = 0f;
            for (int i = 0; i < all.Length; i++)
            {
                bool botsLine = i == lines.Length;
                float th = _rulesBody.CalcHeight(new GUIContent(all[i]), textW);
                _rulesBody.normal.textColor = botsLine ? Grey : colour;
                TextFit.Label(new Rect(0f, y, bullet, th), "•", _rulesBody);
                _rulesBody.normal.textColor = botsLine ? Grey : Color.white;
                TextFit.Label(new Rect(bullet, y, textW, th), all[i], _rulesBody);
                y += th + gap;
            }
            GUI.EndScrollView();

            if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 82f, 220f, 56f), Loc.T("CLOSE"), _bigButton)) _rulesWindow = false;
            SwallowOutside(win);
        }
    }
}
