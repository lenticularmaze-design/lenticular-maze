using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Momentum online (races and the Multiplayer Arcade). Runners no longer all walk at one speed, so
    /// everyone needs to know where each runner really is in their step, not just the cell they're
    /// walking to (a runner's cell changes the moment a step starts). Each position message carries
    /// whether they're mid-step, how far through it, and how fast they're going; the host's bots work it
    /// out from their own steps.
    ///
    /// From that:
    /// - <see cref="LastCentreOf"/>: the last tile centre a runner reached. Trails lays its trail by it,
    ///   so the runner who got through a tile's centre first owns that tile, and whoever reaches the
    ///   centre after them crashes into them.
    /// - <see cref="BodyCellOf"/>: the tile a runner's body is on (the one they're leaving until they
    ///   cross its edge halfway). Thin Ice drops tiles by it: you have to be fully off a tile when it goes.
    /// - Arcade bots build momentum too (<see cref="BotStepSeconds"/>), without perfect boosts.
    /// - In the arcade, getting caught (infected, handed the bomb, robbed of the key, caged) loses your
    ///   momentum (<see cref="MomentumResetsUpdate"/>).
    /// </summary>
    public partial class MultiplayerSession
    {
        float CellSizeNow
        {
            get
            {
                var m = _world != null ? _world.universes.universes[0].maze : null;
                return m != null ? m.cellSize : 3f;
            }
        }

        /// <summary>
        /// How far through their step under way a runner is (0 at the tile they left, 1 at the centre of
        /// <see cref="RacePlayer.cell"/>), and whether they're mid-step at all (if not: 1).
        /// </summary>
        internal float StepProgressOf(RacePlayer p, out bool moving)
        {
            if (p.isLocal && _world != null)
            {
                moving = _world.mover.IsMoving;
                return _world.mover.StepProgress;
            }
            if (p.isBot && p.stepEnd > p.stepStart) // a bot this computer runs: its own step
            {
                float now = Time.time;
                moving = now < p.stepEnd;
                return moving ? Mathf.Clamp01((now - p.stepStart) / (p.stepEnd - p.stepStart)) : 1f;
            }
            // Someone else's runner: as of their last message, carried on at their speed since.
            moving = p.netMoving;
            if (!moving) return 1f;
            float t = p.netProgress + (Time.unscaledTime - p.lastHeard) * p.netSpeed / CellSizeNow;
            if (t >= 1f) { moving = false; return 1f; }
            return Mathf.Max(0f, t);
        }

        /// <summary>The tile a runner's step under way started from (their cell when standing).</summary>
        internal Vector2Int FromCellOf(RacePlayer p)
        {
            if (p.isLocal && _world != null) return _world.mover.FromCell;
            StepProgressOf(p, out bool moving);
            return moving ? p.cell - p.facing.Step() : p.cell;
        }

        /// <summary>The last tile centre a runner reached: they're standing on it, or walking out of it.</summary>
        internal Vector2Int LastCentreOf(RacePlayer p) => FromCellOf(p);

        /// <summary>The tile a runner's body is on: the one they're leaving until they're halfway (its edge), then the next.</summary>
        internal Vector2Int BodyCellOf(RacePlayer p)
        {
            if (p.isLocal && _world != null) return _world.mover.BodyCell;
            float t = StepProgressOf(p, out bool moving);
            return moving && t < 0.5f ? p.cell - p.facing.Step() : p.cell;
        }

        /// <summary>Where a runner is, in the maze's world space (on the line between the tile they left and the one ahead).</summary>
        internal Vector3 WorldPositionOf(RacePlayer p, MazeLayout maze)
        {
            float t = StepProgressOf(p, out bool moving);
            return moving ? Vector3.Lerp(maze.CellCenter(p.cell - p.facing.Step()), maze.CellCenter(p.cell), t) : maze.CellCenter(p.cell);
        }

        /// <summary>A runner's walking speed (metres a second) for their figure here.</summary>
        internal float FigureSpeedOf(RacePlayer p)
        {
            if (p.isBot && p.stepEnd > p.stepStart) return SpeedOf(p) * (p.botMult + PaceBonusOf(p));
            return Mathf.Max(p.netSpeed, SpeedOf(p));
        }

        // ---------------- Bots ----------------

        /// <summary>
        /// A bot's step starts (on the computer running the bots): momentum like a player's. Straight steps
        /// chained without a stop speed it up to the top, a turn keeps some of it (now and then all of it,
        /// like a well-timed one), a stop starts it over. No perfect boosts. Call before turning the bot to
        /// <paramref name="dir"/>. Returns how long the step takes.
        /// </summary>
        float BotStepSeconds(RacePlayer p, Cardinal dir, float now, MazeLayout maze)
        {
            bool chained = p.stepEnd > 0f && now - p.stepEnd < 0.1f;
            bool turn = dir != p.facing;
            float m = p.botMult;
            if (!chained) m = Speedrun.BaseSpeed;
            else if (turn)
            {
                if (_infRng.NextDouble() < 0.25) m = Mathf.Min(Speedrun.MaxSpeed, m + Speedrun.PerfectBonus);
                else m = Speedrun.BaseSpeed + (m - Speedrun.BaseSpeed) * (0.35f + 0.6f * (float)_infRng.NextDouble());
            }
            else m = Mathf.Min(Speedrun.MaxSpeed, m + Speedrun.StepGain);
            if (!Speedrun.Momentum) m = 1f;
            p.botMult = m;
            float seconds = maze.cellSize / Mathf.Max(0.1f, SpeedOf(p) * (m + PaceBonusOf(p)));
            p.stepStart = now;
            p.stepEnd = now + seconds;
            return seconds;
        }

        // ---------------- Getting caught loses your momentum (arcade) ----------------

        bool _momWasInfected, _momWasBomb, _momWasKey, _momWasCaged;

        /// <summary>
        /// Each frame of an arcade round: if you were just caught (infected, handed the bomb, robbed of
        /// the key, caged by the Minotaur), your momentum goes back to a standing start.
        /// </summary>
        void MomentumResetsUpdate()
        {
            var me = LocalPlayer;
            if (me == null || _world == null || !Settings.IsArcade)
            {
                _momWasInfected = _momWasBomb = _momWasKey = _momWasCaged = false;
                return;
            }
            bool infected = Settings.IsInfected && me.infected;
            bool bomb = Settings.IsPotato && _bombHolder == me.id;
            bool key = Settings.IsHeist && _keyHolder == me.id;
            bool caged = Settings.IsMinotaur && me.cagedAt >= 0f;
            bool caught = (infected && !_momWasInfected) || (bomb && !_momWasBomb) || (!key && _momWasKey) || (caged && !_momWasCaged);
            _momWasInfected = infected; _momWasBomb = bomb; _momWasKey = key; _momWasCaged = caged;
            if (caught && Speedrun.Momentum) _world.mover.LoseMomentum();
        }
    }
}
