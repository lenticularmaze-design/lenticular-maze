using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Solo arcade (the home screen's MODE menu): any arcade mode played offline, the lobby always
    /// filled with bots (7 of them, as a full matchmaking lobby). No Steam lobby and no network: the
    /// round runs exactly as an online one would on this computer, and PLAY AGAIN (or NEXT ROUND /
    /// NEW PARTY in Party Night) rolls the next round with the same bots. Like private lobbies,
    /// nothing counts toward titles, ratings or records.
    /// </summary>
    public partial class MultiplayerSession
    {
        /// <summary>Bots in a solo arcade round: a full lobby of 8.</summary>
        public const int SoloBots = MatchSettings.MatchmakingPlayers - 1;

        /// <summary>A solo arcade round (offline, with bots) is being played.</summary>
        public bool Solo { get; private set; }

        // Pausing (solo only: nobody else is waiting): the match clock leaves out time spent paused.
        double _soloPausedFor;
        float _soloPausedAt = -1f;

        /// <summary>Solo arcade is paused (the pause menu is up): the clock, bots and your runner stand still.</summary>
        public bool SoloPaused => _soloPausedAt >= 0f;

        double SoloPausedTotal => _soloPausedFor + (_soloPausedAt >= 0f ? Time.realtimeSinceStartup - _soloPausedAt : 0f);

        /// <summary>The pause menu opened or closed in a solo arcade game.</summary>
        public void SetSoloPaused(bool on)
        {
            if (on && Solo && _soloPausedAt < 0f) _soloPausedAt = Time.realtimeSinceStartup;
            else if (!on && _soloPausedAt >= 0f)
            {
                _soloPausedFor += Time.realtimeSinceStartup - _soloPausedAt;
                _soloPausedAt = -1f;
            }
        }

        // The solo clock: server time when the round was set up, counted on from there in real time.
        double _soloClockBase;
        float _soloClockReal;

        void ResetSoloPause()
        {
            _soloPausedFor = 0; _soloPausedAt = -1f;
            _soloClockBase = ServerNow();
            _soloClockReal = Time.realtimeSinceStartup;
        }

        ArcadeMode _soloMode;
        List<BotRacer.Spec> _soloBots;
        int _soloRound;
        System.Random _soloRng;

        /// <summary>Start a solo arcade game of this mode (Party Night: a whole party).</summary>
        public void StartSolo(ArcadeMode mode)
        {
            LeaveQuietly();
            _soloMode = mode;
            _soloRound = 0;
            _soloRng = new System.Random(System.Environment.TickCount);
            // Bots around your own pace (your Normal rating), with names that aren't yours.
            float pace = BotRacer.LobbyPace(RankedRating.Rating(MazeDifficulty.Normal), GameMode.Normal);
            _soloBots = BotRacer.Make(SoloBots, pace, _soloRng, new[] { PlayerName(LocalId) });
            _partyLocal.Clear();
            _partyScoredRound = _partyNotedRound = -1;
            Solo = true;
            SoloNextRound();
        }

        /// <summary>The next solo round: a fresh map for the mode (Party Night: the party's next mode).</summary>
        void SoloNextRound()
        {
            ClearRace();
            MatchSettings s;
            if (_soloMode == ArcadeMode.Party)
            {
                var mode = NextPartyMode(_soloRng, out _);
                s = MatchSettings.ArcadePool(mode, _soloRng, SoloBots + 1, true);
                s.party = true;
            }
            else s = MatchSettings.ArcadePool(_soloMode, _soloRng, SoloBots + 1, true);
            Settings = s;
            IsPrivate = true; // (nothing counts, as in a private lobby)
            _soloRound++;
            ResetSoloPause(); // (each round's clock starts clean)
            BeginRace(_soloRound, s.NewSeedCode(), ServerNow() + RaceLeadInSeconds, new[] { LocalId }, LocalId, _soloBots);
        }
    }
}
