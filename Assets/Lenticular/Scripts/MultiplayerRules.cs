using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Rules that stop online races dragging on:
    /// - Finish window: once someone finishes, the race ends at 3x their time or 5 minutes of race
    ///   time, whichever is longer. Anyone still out then gets a DNF. (It ends sooner if everyone is
    ///   done: finished, forfeited, out of shifts, AFK or disconnected.)
    /// - AFK: 30 s without moving, turning or shifting brings up a warning; at 45 s you're out (DNF).
    ///   Sitting in the pause menu counts as idle.
    /// - Forfeit: once half the players have finished, a FORFEIT button appears beside the map
    ///   (with a confirm window).
    /// - Shift limit: 50 shifts (100 on Master), then you're out (DNF). A warning shows under the
    ///   compass for the last 10.
    /// - Disconnects: a player we haven't heard from for 15 s is marked disconnected, and counts as
    ///   last in ranked (no protection: it would be an easy way to dodge a loss). If it's you who
    ///   loses Steam for 15 s, you're out. A last-place result is saved at GO, so closing or
    ///   crashing the game mid-race still costs the rating the next time it starts.
    /// A DNF counts as last place in ranked races.
    /// Shift limits are doubled in Hardcore modes. None of these rules apply in private lobbies:
    /// there the host can start a 60 s finish timer from the pause menu instead.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float FinishWindowFactor = 3f, FinishWindowMinimum = 300f;
        public const float AfkWarnAfter = 30f, AfkOutAfter = 45f;
        public const float DisconnectAfter = 15f;
        public const int ShiftWarnLeft = 10;

        /// <summary>The most shifts allowed in an online race before a forced DNF (doubled in Hardcore modes).</summary>
        public static int ShiftLimitFor(MazeDifficulty d, GameMode mode) =>
            (d == MazeDifficulty.Master ? 100 : 50) * (GameModes.HasHardcoreRules(mode) ? 2 : 1);
        public int ShiftLimit => ShiftLimitFor(Settings.difficulty, Settings.Mode);

        /// <summary>The anti-drag rules apply to matchmaking races only; private lobbies have none (the host can start a finish timer instead).</summary>
        public bool RulesOn => !IsPrivate && !Settings.IsArcade; // (arcade modes have none: hiding still isn't AFK)

        // ---- Private lobbies: the host's finish timer ----
        public const float HostTimerSeconds = 60f;
        const string EndKey = "endAt"; // lobby data: "<round>:<server time the race ends>"

        /// <summary>The private lobby's host can start a 60 s finish timer (from the pause menu) while a race is on.</summary>
        public bool CanStartFinishTimer => IsPrivate && IsHost && !Settings.IsArcade && State == SessionState.Racing && _started && HostEndAt() < 0;

        /// <summary>Host: everyone has 60 seconds left to finish.</summary>
        public void StartFinishTimer()
        {
            if (!CanStartFinishTimer) return;
            SetData(EndKey, _round + ":" + (ServerNowPrecise() + HostTimerSeconds).ToString("R", System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>Server time the host's timer ends this race, or -1 if it hasn't been started.</summary>
        double HostEndAt()
        {
            string v = Data(EndKey);
            int colon = v.IndexOf(':');
            if (colon <= 0 || v.Substring(0, colon) != _round.ToString()) return -1; // none, or from an earlier race
            return double.TryParse(v.Substring(colon + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : -1;
        }

        // DNF reasons (shown on the race list and the results). They go to the other players as they are
        // (English, as member data) and are translated where they're drawn, with Loc.T(reason).
        public static readonly string DnfForfeit = Loc.Mark("forfeited"), DnfAfk = Loc.Mark("AFK"), DnfTime = Loc.Mark("out of time"), DnfShifts = Loc.Mark("shift limit"), DnfDisconnected = Loc.Mark("disconnected");

        const string DnfKey = "dnf"; // member data: why you didn't finish

        float _idleSince;
        int _idleShifts;

        /// <summary>Seconds since GO (0 before).</summary>
        public float RaceTime => _started ? (float)(ServerNowPrecise() - _raceStartAt) : 0f;

        /// <summary>The race time everyone must finish by (once the first player has finished), or -1.</summary>
        public float FinishDeadline
        {
            get
            {
                if (!RulesOn)
                {
                    double end = HostEndAt();
                    return end < 0 ? -1f : (float)(end - _raceStartAt);
                }
                float first = float.MaxValue;
                foreach (var p in Players) if (p.finished && p.time > 0f) first = Mathf.Min(first, p.time);
                return first == float.MaxValue ? -1f : Mathf.Max(FinishWindowFactor * first, FinishWindowMinimum);
            }
        }

        /// <summary>Seconds left in the finish window (-1 when there's none yet).</summary>
        public float FinishTimeLeft { get { float d = FinishDeadline; return d < 0f ? -1f : Mathf.Max(0f, d - RaceTime); } }

        /// <summary>Still racing yourself (after GO, not finished or out).</summary>
        public bool LocalRacing => State == SessionState.Racing && _started && !_localFinished;

        /// <summary>Seconds you've been idle (no move, turn or shift).</summary>
        public float IdleFor => LocalRacing && RulesOn ? Time.unscaledTime - _idleSince : 0f;

        /// <summary>Shifts you have left before the shift limit puts you out (no limit in private lobbies).</summary>
        public int ShiftsLeft => !RulesOn ? int.MaxValue : _world != null && _world.goal != null ? ShiftLimit - _world.goal.Shifts : ShiftLimit;

        /// <summary>The forfeit button shows once at least half the players have finished.</summary>
        public bool CanForfeit
        {
            get
            {
                if (!RulesOn || !LocalRacing || Players.Count < 2) return false;
                int finished = 0;
                foreach (var p in Players) if (p.finished) finished++;
                return finished * 2 >= Players.Count;
            }
        }

        /// <summary>Give up this race: DNF (last place in ranked), then spectate the rest.</summary>
        public void Forfeit()
        {
            if (LocalRacing) LocalDnf(DnfForfeit);
        }

        /// <summary>Called every frame of a race, after GO.</summary>
        void RulesUpdate()
        {
            float now = Time.unscaledTime;

            // ---- Your connection ----
            // Lost your connection to Steam for 15 s: you're the one who disconnected (last place),
            // not everyone else.
            var self = Players.Find(p => p.isLocal);
            if (RulesOn && self != null && !self.disconnected && !_rankApplied)
            {
                if (SteamOnline()) _offlineSince = -1f;
                else if (_offlineSince < 0f) _offlineSince = now;
                else if (now - _offlineSince > DisconnectAfter)
                {
                    self.disconnected = true;
                    if (LocalRacing) LocalDnf(DnfDisconnected);
                }
            }

            // ---- You ----
            if (LocalRacing)
            {
                // Idle: anything you do resets it; the pause menu doesn't.
                var mover = _world.mover;
                int shifts = _world.goal.Shifts;
                bool acting = !TitleScreen.Blocking && (mover.IsMoving || mover.IsTurning || shifts != _idleShifts);
                if (acting) _idleSince = now;
                _idleShifts = shifts;

                if (RulesOn && now - _idleSince >= AfkOutAfter) LocalDnf(DnfAfk);
                else if (RulesOn && shifts >= ShiftLimit) LocalDnf(DnfShifts);
                else
                {
                    float deadline = FinishDeadline;
                    if (deadline >= 0f && RaceTime >= deadline) LocalDnf(DnfTime);
                }
            }

            // ---- Everyone else ----
            float raceTime = RaceTime, deadlineAll = FinishDeadline;
            foreach (var p in Players)
            {
                if (p.isLocal || p.isTest || p.finished || p.dnf || p.left) continue;
                // Not heard from for a while (crashed, lost connection): disconnected.
                if (RulesOn && !p.isBot && now - p.lastHeard > DisconnectAfter)
                {
                    p.left = true;
                    p.disconnected = true;
                    continue;
                }
                // Past the finish window (with a moment's grace for their own DNF to arrive).
                if (deadlineAll >= 0f && raceTime >= deadlineAll + 3f)
                {
                    p.dnf = true;
                    p.dnfReason = DnfTime;
                }
            }
        }

        /// <summary>Start the clocks the rules use (at GO).</summary>
        void RulesStart()
        {
            float now = Time.unscaledTime;
            _idleSince = now;
            _idleShifts = _world.goal.Shifts;
            foreach (var p in Players) p.lastHeard = now;
            _offlineSince = -1f;
            SavePendingLoss();
        }

        float _offlineSince = -1f;

        /// <summary>You're out of this race (forfeit, AFK, shift limit or time): tell everyone, then spectate.</summary>
        void LocalDnf(string reason)
        {
            if (_localFinished) return;
            _localFinished = true; // (done racing; not finished)
            var me = Players.Find(p => p.isLocal);
            if (me != null)
            {
                me.dnf = true;
                me.dnfReason = reason;
            }
            SetMember(DnfKey, reason);
            SetMember(FinishedKey, "2"); // 2 = did not finish
            _world.SetControls(false);
            CycleSpectate(1);
        }

        /// <summary>What to show for a player who didn't finish ("forfeited", "disconnected"...): in English, translated where it's drawn (Loc.T).</summary>
        public static string OutReason(RacePlayer p) =>
            p.disconnected ? Loc.Mark("disconnected") : p.dnf ? (string.IsNullOrEmpty(p.dnfReason) ? Loc.Mark("DNF") : p.dnfReason) : p.left ? Loc.Mark("left") : Loc.Mark("racing");
    }
}
