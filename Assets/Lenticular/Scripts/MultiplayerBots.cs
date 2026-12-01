using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Bots in unranked matchmaking (see <see cref="BotRacer"/>):
    /// - Each player chooses Bots Yes / No when searching. Bots fill a lobby only if everyone in it
    ///   said Yes (they're never in ranked or private lobbies).
    /// - Once 60 seconds pass with nobody new joining, the race starts and bots take every empty place.
    ///   A real player who joins before then resets the wait and always gets a place first.
    /// - Bots wear the BOT title everywhere their name shows.
    /// - Results: your time counts as usual (Personal Records); bots change no rating or podium.
    /// - Once every real player is done, the bots still out finish at the times they were going to
    ///   (their races are planned in advance), so nobody waits on them.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const int BotFillSeconds = 60;
        const string BotsKey = "bots";          // lobby: this race's bots (BotRacer.Encode), "" for none
        const string WantBotsKey = "wantBots";  // member: "1" = happy for bots to fill
        const string TitleKey = "title";        // member: the title they wear
        const ulong BotIdBase = 1;              // bots' ids are 1, 2, 3... (never a Steam ID)

        /// <summary>You asked for bots when you searched (unranked matchmaking only).</summary>
        bool _wantBots;

        /// <summary>This lobby fills with bots: unranked matchmaking and everyone in it said Yes.</summary>
        public bool BotsWillFill { get; private set; }

        /// <summary>Bots in the current race.</summary>
        public int BotCount
        {
            get { int n = 0; foreach (var p in Players) if (p.isBot) n++; return n; }
        }

        /// <summary>Add this race's bots (after the maze is built) and plan each one's race.</summary>
        void AddBots(List<BotRacer.Spec> bots)
        {
            if (bots == null) return;
            for (int i = 0; i < bots.Count; i++)
            {
                var b = bots[i];
                Players.Add(new RacePlayer
                {
                    id = BotIdBase + (ulong)i,
                    name = b.name,
                    color = PlayerColors[Players.Count % PlayerColors.Length],
                    isBot = true,
                    hasState = true,
                    runner = b.runner,
                    ownRunner = b.runner,
                    botPace = b.pace,
                    title = PlayerTitles.BotId,
                    rating = RankedRating.Start,
                    // (Arcade bots aren't planned: the host runs them live. See MultiplayerInfected.)
                    botPlan = Settings.IsArcade ? null : PlanBot(b),
                });
            }
        }

        BotRacer.Plan PlanBot(BotRacer.Spec b)
        {
            var u = _world.universes;
            int count = Mathf.Max(1, u.ActiveCount);
            var layouts = new MazeLayout[count];
            for (int i = 0; i < count; i++) layouts[i] = u.universes[i].maze;
            var g = _world.goal;
            float stepTime = layouts[0].cellSize / Mathf.Max(0.1f, _world.mover.moveSpeed);
            return BotRacer.Build(layouts, g.startCell, g.startFacing, g.endCell, g.locked, g.keyCell,
                stepTime, ShiftPenaltyNow, b.pace, b.seed, momentum: Speedrun.Momentum); // (momentum: their steps speed up like yours)
        }

        /// <summary>Each frame of a race after GO: bots finish when their planned race ends.</summary>
        void BotsUpdate()
        {
            if (!_started) return;
            float t = RaceTime, deadline = FinishDeadline;
            bool humansDone = true;
            foreach (var p in Players)
            {
                if (p.isBot) continue;
                if (p.isLocal ? !_localFinished : !p.finished && !p.left && !p.dnf) { humansDone = false; break; }
            }
            foreach (var p in Players)
            {
                if (!p.isBot || p.finished || p.dnf || p.botPlan == null) continue;
                float finish = p.botPlan.FinishTime;
                if (t < finish && !humansDone) continue;
                if (finish == float.MaxValue || (deadline >= 0f && finish > deadline))
                {
                    p.dnf = true;
                    p.dnfReason = DnfTime;
                    continue;
                }
                p.finished = true;
                p.time = finish;
                p.shifts = p.botPlan.Shifts;
                p.extraShifts = ExtraShifts(p.shifts);
                p.score = Score(p.time, p.extraShifts);
                p.verified = true;
            }
        }

        /// <summary>A bot's figure follows its planned race exactly (smoothly, cell to cell).</summary>
        void UpdateBotGhost(RacePlayer p, MazeLayout maze, RemoteRunner remote)
        {
            p.botPlan.Sample(RaceTime, maze, out var pos, out var cell, out var facing, out int dim, out bool moving);
            p.cell = cell;
            p.facing = facing;
            p.dimension = dim;
            p.lastHeard = Time.unscaledTime;
            var rot = Quaternion.Euler(0f, facing.Yaw(), 0f);
            if (!p.ghost.gameObject.activeSelf) p.ghost.SetPositionAndRotation(pos, rot);
            else
            {
                p.ghost.position = pos;
                p.ghost.rotation = Quaternion.RotateTowards(p.ghost.rotation, rot, 540f * Time.deltaTime);
            }
            remote.IsMoving = moving && _started;
        }
    }
}
