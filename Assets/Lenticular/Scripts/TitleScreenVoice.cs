using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Voice chat on screen (see <see cref="VoiceChat"/>): the speaker icon beside each player's name
    /// (it lights up while they talk; click it to mute them), your own microphone icon, the
    /// "how should your microphone work" window shown the first time you're in a lobby, and the
    /// voice list in a race's pause menu. Beside each other player's speaker is a flag that reports
    /// them (see <see cref="PlayerReports"/>).
    /// </summary>
    public partial class TitleScreen
    {
        bool _voiceChoice; // the microphone window, opened from the lobby's MIC button

        static readonly Color VoiceTalk = new Color(0.45f, 1f, 0.55f);    // talking, and you can hear them
        static readonly Color VoiceElsewhere = new Color(0.5f, 0.62f, 0.85f); // talking where you can't hear (another dimension)
        static readonly Color VoiceIdle = new Color(0.62f, 0.62f, 0.7f);
        static readonly Color VoiceOff = new Color(0.6f, 0.36f, 0.36f);
        static readonly Color VoiceSlash = new Color(1f, 0.38f, 0.32f);

        /// <summary>The microphone window is up: the first time in a lobby (nothing chosen yet), or opened with the MIC button.</summary>
        bool VoiceChoiceShowing => MultiplayerSession.Active && Session.State == SessionState.Lobby && Session.VoiceShown
            && (_voiceChoice || VoiceChat.Mode == VoiceMode.Unset);

        /// <summary>The push-to-talk key or button, as the player would look for it.</summary>
        static string TalkKey()
        {
            if (PadInput.UsingGamepad) return PadMap.Name(PadMap.Get(PadAction.PushToTalk));
            string key = KeyBindings.KeyName(GameAction.PushToTalk);
            if (key.Length == 0) key = KeyBindings.KeyName(GameAction.PushToTalk, 1);
            return key.Length > 0 ? key : Loc.T("the push-to-talk key (unbound)");
        }

        /// <summary>Your microphone in a few words, for the MIC buttons.</summary>
        static string MicLabel()
        {
            switch (VoiceChat.Mode)
            {
                case VoiceMode.OpenMic: return VoiceChat.MicMuted ? Loc.T("MIC: MUTED") : Loc.T("MIC: OPEN");
                case VoiceMode.PushToTalk: return VoiceChat.MicMuted ? Loc.T("MIC: MUTED") : Loc.F($"MIC: HOLD {Loc.Upper(TalkKey())}");
                default: return Loc.T("MIC: OFF");
            }
        }

        /// <summary>Open mic, then push to talk, then off (the pause menu's MIC button).</summary>
        static void CycleMic()
        {
            VoiceChat.MicMuted = false;
            VoiceChat.Mode = VoiceChat.Mode == VoiceMode.OpenMic ? VoiceMode.PushToTalk
                : VoiceChat.Mode == VoiceMode.PushToTalk ? VoiceMode.Off : VoiceMode.OpenMic;
        }

        /// <summary>
        /// A player's voice icon. Other players: a speaker, lit green with sound waves while they
        /// talk and you can hear them, blue-grey while they talk somewhere you can't (another
        /// dimension), crossed out in red once muted; clicking mutes or unmutes them. You: a
        /// microphone, lit while your voice goes out; clicking switches it off and on.
        /// pad = a controller can reach it (menus); in the race HUD it's mouse only.
        /// </summary>
        void VoiceIcon(Rect r, ulong id, bool local, bool pad = false)
        {
            var s = Session;
            if (s == null || !s.VoiceShown) return;
            bool click = pad ? PadNav.Button(r, GUIContent.none, GUIStyle.none) : GUI.Button(r, GUIContent.none, GUIStyle.none);
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);

            Texture2D icon;
            Color colour;
            bool waves = false, slash = false;
            if (local)
            {
                icon = VoiceIcons.Mic;
                if (!VoiceChat.MicOn || s.VoiceQuietRace) { colour = VoiceOff; slash = true; }   // (ranked race: off until you finish)
                else colour = VoiceChat.Transmitting ? VoiceTalk : VoiceIdle;
                if (click)
                {
                    if (VoiceChat.Mode == VoiceMode.Unset || VoiceChat.Mode == VoiceMode.Off)
                    {
                        // Off so far: in the lobby, ask how it should work; mid-race, push to talk (never a surprise open mic).
                        if (s.State == SessionState.Lobby) _voiceChoice = true;
                        else { VoiceChat.Mode = VoiceMode.PushToTalk; VoiceChat.MicMuted = false; }
                    }
                    else VoiceChat.MicMuted = !VoiceChat.MicMuted;
                }
            }
            else
            {
                icon = VoiceIcons.Speaker;
                if (VoiceChat.IsMuted(id) || s.VoiceBlocked(id)) { colour = VoiceOff; slash = true; }
                else if (VoiceChat.IsTalking(id)) { waves = true; colour = VoiceChat.IsAudible(id) ? VoiceTalk : VoiceElsewhere; }
                else colour = VoiceIdle;
                if (click) VoiceChat.SetMuted(id, !VoiceChat.IsMuted(id));
            }

            if (Event.current.type != EventType.Repaint) return;
            if (hover) Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(1f, 1f, 1f, 0.12f));
            var old = GUI.color;
            GUI.color = hover ? Color.Lerp(colour, Color.white, 0.4f) : colour;
            GUI.DrawTexture(r, icon);
            if (waves)
            {
                // The waves pulse while they talk (held steady with Reduce flashing on).
                var wave = GUI.color;
                wave.a = GameSettings.ReduceFlashing ? 1f : 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 12f);
                GUI.color = wave;
                GUI.DrawTexture(r, VoiceIcons.Waves);
            }
            if (slash)
            {
                GUI.color = VoiceSlash;
                GUI.DrawTexture(r, VoiceIcons.Slash);
            }
            GUI.color = old;
        }

        /// <summary>The voice icon for a row of an in-race player list: just outside the list's box, level with the row; then the report flag.</summary>
        void RaceVoiceIcon(Rect box, Rect row, RacePlayer p)
        {
            if (p.isBot) return;
            VoiceIcon(new Rect(box.xMax + 6f, row.center.y - 12f, 24f, 24f), p.id, p.isLocal);
            if (!p.isLocal) ReportIcon(new Rect(box.xMax + 36f, row.center.y - 10f, 20f, 20f), p.id, p.name);
        }

        // ---------------- Reporting a player ----------------

        ulong _reportTarget;    // the player being reported (0 = the window is closed)
        string _reportName = "";
        bool _reportDone;       // a reason was picked: the window now says what was done

        static readonly Color ReportAmber = new Color(1f, 0.72f, 0.3f);

        /// <summary>The report window is up.</summary>
        bool ReportShowing => _reportTarget != 0;

        /// <summary>
        /// The flag beside a player's speaker: click it to report them (see <see cref="PlayerReports"/>).
        /// It stays amber for anyone you've reported since the game started.
        /// </summary>
        void ReportIcon(Rect r, ulong id, string name, bool pad = false)
        {
            var s = Session;
            if (s == null || !s.VoiceShown) return;
            bool click = pad ? PadNav.Button(r, GUIContent.none, GUIStyle.none) : GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (click) { _reportTarget = id; _reportName = name ?? ""; _reportDone = false; }
            if (Event.current.type != EventType.Repaint) return;
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
            if (hover) Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(1f, 1f, 1f, 0.12f));
            var old = GUI.color;
            GUI.color = PlayerReports.ReportedThisSession(id) || hover ? ReportAmber : new Color(VoiceIdle.r, VoiceIdle.g, VoiceIdle.b, 0.75f);
            GUI.DrawTexture(r, VoiceIcons.Flag);
            GUI.color = old;
        }

        /// <summary>
        /// Report a player: pick what happened. They're muted for you, their Steam profile opens (to
        /// block them, or report them to Steam), and a note is kept on this PC. Then it says so.
        /// </summary>
        void DrawReportWindow()
        {
            var win = MpWindow(760f, _reportDone ? 330f : 470f);
            if (_reportDone)
            {
                TextFit.Label(new Rect(win.x, win.y + 22f, win.width, 32f), Loc.T("PLAYER MUTED"), _label);
                _seedInfo.normal.textColor = Gold;
                TextFit.Label(new Rect(win.x + 30f, win.y + 62f, win.width - 60f, 26f), Loc.Keep(_reportName), _seedInfo);
                _seedInfo.normal.textColor = Grey;
                TextFit.Label(new Rect(win.x + 30f, win.y + 96f, win.width - 60f, 100f),
                    Loc.T("They're muted for you, and a note of this report is saved on this PC.\n") +
                    Loc.T("If their Steam profile didn't open, find them in Steam under\nFriends > Recent players to block them or report them to Steam."), _seedInfo);
                if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 96f, 220f, 56f), Loc.T("CLOSE"), _bigButton)) _reportTarget = 0;
                TextFit.Label(new Rect(win.x, win.yMax - 30f, win.width, 22f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to close"), _body);
                SwallowOutside(win);
                return;
            }

            TextFit.Label(new Rect(win.x, win.y + 22f, win.width, 32f), Loc.T("REPORT PLAYER"), _label);
            _seedInfo.normal.textColor = Gold;
            TextFit.Label(new Rect(win.x + 30f, win.y + 62f, win.width - 60f, 26f), Loc.Keep(_reportName), _seedInfo);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 30f, win.y + 94f, win.width - 60f, 52f),
                Loc.T("They'll be muted for you, and their Steam profile will open\nso you can block them or report them to Steam."), _seedInfo);
            TextFit.Label(new Rect(win.x, win.y + 160f, win.width, 22f), Loc.T("WHAT HAPPENED?"), _colHeader);
            float bw = (win.width - 120f - 16f) / 2f, x = win.x + 60f, y = win.y + 190f;
            var reasons = (ReportReason[])System.Enum.GetValues(typeof(ReportReason));
            for (int i = 0; i < reasons.Length; i++)
            {
                var r = new Rect(x + (i % 2) * (bw + 16f), y + (i / 2) * 72f, bw, 56f);
                if (PadNav.Button(r, Loc.T(PlayerReports.Label(reasons[i])), _midButton)) FileReport(reasons[i]);
            }
            if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 110f, 220f, 56f), Loc.T("CANCEL"), _bigButton)) _reportTarget = 0;
            TextFit.Label(new Rect(win.x, win.yMax - 30f, win.width, 22f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to cancel"), _body);
            SwallowOutside(win);
        }

        /// <summary>A reason was picked: mute them, keep the note, open their Steam profile.</summary>
        void FileReport(ReportReason reason)
        {
            var s = Session;
            PlayerReports.Add(_reportTarget, _reportName, reason, s != null ? s.ReportContext() : "");
            VoiceChat.SetMuted(_reportTarget, true);
            if (s != null) s.OpenSteamProfile(_reportTarget);
            _reportDone = true;
        }

        /// <summary>Esc in the report window: close it. True if it was open.</summary>
        bool ReportBack()
        {
            if (!ReportShowing) return false;
            _reportTarget = 0;
            return true;
        }

        /// <summary>How should your microphone work? (Asked once, the first time you're in a lobby; the lobby's MIC button reopens it.)</summary>
        void DrawVoiceChoice()
        {
            // Who hears whom, one line each (never wrapped). The window grows with the list.
            string[] rules =
            {
                Loc.T("Unranked races: everyone hears everyone, the whole time."),
                Loc.T("Ranked races: only the lobby, and players who've finished."),
                Loc.T("Infected: each side talks in every dimension; survivors also hear zombies nearby."),
                Loc.T("Hot Potato: the bomb carrier hears nobody; those still in hear each other; those out, each other."),
                Loc.T("The Minotaur: runners hear runners and the caged everywhere, and the Minotaur in their dimension."),
                Loc.T("Prop Hunt: seekers hear seekers everywhere, never props; props hear their own dimension."),
                Loc.T("King of the Dimension, Key Heist, Coin Rush: everyone hears everyone, the whole time."),
                Loc.T("Thin Ice, Trails, Collapse: those still in hear each other everywhere; those out, each other."),
            };
            var win = MpWindow(940f, 500f + rules.Length * 26f);
            TextFit.Label(new Rect(win.x, win.y + 20f, win.width, 32f), Loc.T("VOICE CHAT"), _label);
            _seedInfo.normal.textColor = Grey;
            var line = new GUIStyle(_seedInfo) { wordWrap = false, clipping = TextClipping.Clip };
            for (int i = 0; i < rules.Length; i++)
            {
                var r = new Rect(win.x + 30f, win.y + 58f + i * 26f, win.width - 60f, 26f);
                line.fontSize = _seedInfo.fontSize;
                while (line.fontSize > 12 && line.CalcSize(new GUIContent(rules[i])).x > r.width) line.fontSize--;
                TextFit.Label(r, rules[i], line);
            }
            float x = win.x + 80f, w = win.width - 160f, y = win.y + 58f + rules.Length * 26f + 22f;
            VoiceOption(ref y, x, w, VoiceMode.OpenMic, Loc.T("OPEN MIC"), Loc.T("Your microphone is on whenever you're in a lobby or a match."));
            VoiceOption(ref y, x, w, VoiceMode.PushToTalk, Loc.T("PUSH TO TALK"), Loc.F($"Others hear you only while you hold {TalkKey()}."));
            VoiceOption(ref y, x, w, VoiceMode.Off, Loc.T("OFF"), Loc.T("Nobody hears you. You still hear other players."));
            TextFit.Label(new Rect(win.x + 30f, win.yMax - 74f, win.width - 60f, 44f),
                Loc.T("Change this any time in Gameplay Settings (Audio).\nClick the speaker by a player's name to mute them."), _body);
            SwallowOutside(win);
        }

        void VoiceOption(ref float y, float x, float w, VoiceMode mode, string name, string about)
        {
            var r = new Rect(x, y, w, 60f);
            if (VoiceChat.Mode == mode) Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), Gold); // the current choice
            if (PadNav.Button(r, name, _bigButton))
            {
                VoiceChat.Mode = mode;
                VoiceChat.MicMuted = false;
                _voiceChoice = false;
            }
            TextFit.Label(new Rect(x, y + 63f, w, 24f), about, _body);
            y += 100f;
        }

        /// <summary>Esc in the microphone window: close it (never chosen: that's Off). True if it was open.</summary>
        bool VoiceChoiceBack()
        {
            if (!VoiceChoiceShowing) return false;
            if (VoiceChat.Mode == VoiceMode.Unset) VoiceChat.Mode = VoiceMode.Off;
            _voiceChoice = false;
            return true;
        }

        /// <summary>Beside a race's pause menu: every player with their voice icon (a controller can reach these), and your microphone.</summary>
        void DrawPauseVoice(Rect panel)
        {
            var s = Session;
            if (s == null || !s.VoiceShown) return;
            int humans = 0;
            foreach (var p in s.Players) if (!p.isBot) humans++;
            if (humans < 2) return;
            const float w = 380f, rowH = 42f;
            bool quiet = s.VoiceQuietRace;
            var box = new Rect(panel.xMax + 20f, panel.y, w, 62f + (quiet ? 34f : 0f) + humans * rowH + 70f);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.82f));
            TextFit.Label(new Rect(box.x, box.y + 18f, box.width, 30f), Loc.T("VOICE CHAT"), _label);
            float y = box.y + 62f;
            if (quiet)
            {
                // Ranked: nobody talks while racing.
                _seedInfo.normal.textColor = new Color(1f, 0.6f, 0.5f);
                TextFit.Label(new Rect(box.x + 16f, y - 6f, box.width - 32f, 28f), Loc.T("Ranked race: voice is off until you finish"), _seedInfo);
                y += 34f;
            }
            foreach (var p in s.Players)
            {
                if (p.isBot) continue;
                var r = new Rect(box.x + 20f, y, box.width - 40f, rowH - 4f);
                Fill(r, new Color(1f, 1f, 1f, 0.05f));
                Dot(new Rect(r.x + 10f, r.center.y - 6f, 12f, 12f), p.color);
                _rowLabel.normal.textColor = p.isLocal ? Gold : Color.white;
                TextFit.Label(new Rect(r.x + 32f, r.y, r.width - 120f, r.height), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), _rowLabel);
                if (!p.isLocal) ReportIcon(new Rect(r.xMax - 76f, r.y + 6f, 26f, 26f), p.id, p.name, pad: true);
                VoiceIcon(new Rect(r.xMax - 40f, r.y + 4f, 30f, 30f), p.id, p.isLocal, pad: true);
                y += rowH;
            }
            _rowLabel.normal.textColor = Color.white;
            if (PadNav.Button(new Rect(box.x + 20f, y + 10f, box.width - 40f, 46f), MicLabel(), _midButton)) CycleMic();
        }
    }
}
