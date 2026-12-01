using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Bots for unranked matchmaking: stand-ins that fill empty places when nobody new has joined
    /// for a while. Every bot is labelled with the BOT title.
    ///
    /// Fair, never perfect: a bot doesn't solve the maze, it plays a race at a believable human
    /// pace. The host picks each bot's pace (how many times slower than a perfect run it aims to
    /// be: never under 1.35x), spread around the lobby's skill so one is quicker, one slower. From
    /// the maze and the bot's own seed, a whole race is planned before GO: the route, plus wrong
    /// turns into side passages and back, the odd wrong shift, and pauses at junctions and before
    /// shifts, until it lands near that pace. It walks at the runners' normal speed and obeys the
    /// same walls, holes, key and goal.
    ///
    /// Every computer plans the same race from the same seed, so bots cost no network traffic,
    /// always agree between players, and can't be tampered with mid-race.
    /// </summary>
    public static class BotRacer
    {
        /// <summary>One bot as the host made it (sent to everyone in lobby data).</summary>
        public struct Spec
        {
            public string name;
            public int runner;
            public float pace;
            public int seed;
        }

        public const float MinPace = 1.35f;

        // ---------------- Making bots ----------------

        /// <summary>
        /// The pace for a lobby: how many times a perfect run's time its players typically take, from
        /// their average rating (Silver III, 1000, is about 2.9x; better players are quicker).
        /// </summary>
        public static float LobbyPace(float averageRating, GameMode mode)
        {
            float pace = Mathf.Clamp(2.9f - (averageRating - RankedRating.Start) / 650f, 1.5f, 4.2f);
            if (GameModes.HasHardcoreRules(mode)) pace *= 1.15f; // outline-only maps slow everyone down
            return pace;
        }

        /// <summary>Make <paramref name="count"/> bots around a lobby pace, with different names.</summary>
        public static List<Spec> Make(int count, float lobbyPace, System.Random rng, ICollection<string> takenNames)
        {
            var list = new List<Spec>();
            var used = new HashSet<string>(takenNames ?? new string[0]);
            for (int i = 0; i < count; i++)
            {
                // Spread from 0.8x to 1.25x the lobby's pace (a little jitter), so the bots aren't a pack.
                float spread = count == 1 ? (float)rng.NextDouble() : (i + (float)rng.NextDouble() * 0.6f - 0.3f) / (count - 1);
                float pace = Mathf.Max(MinPace, lobbyPace * Mathf.Lerp(0.8f, 1.25f, Mathf.Clamp01(spread)));
                string name;
                int guard = 0;
                do name = Gamertag(rng); while ((used.Contains(name) || !ContentFilter.IsClean(name)) && ++guard < 50);
                used.Add(name);
                list.Add(new Spec { name = name, runner = rng.Next(Demo.RunnerCount), pace = pace, seed = rng.Next(1, int.MaxValue) });
            }
            return list;
        }

        public static string Encode(List<Spec> bots)
        {
            var parts = new List<string>();
            foreach (var b in bots)
                parts.Add($"{b.name}|{b.runner}|{b.pace.ToString("R", CultureInfo.InvariantCulture)}|{b.seed}");
            return string.Join(";", parts);
        }

        public static List<Spec> Decode(string data)
        {
            var list = new List<Spec>();
            if (string.IsNullOrEmpty(data)) return list;
            foreach (var part in data.Split(';'))
            {
                var f = part.Split('|');
                if (f.Length != 4) continue;
                if (!int.TryParse(f[1], out int runner) || !int.TryParse(f[3], out int seed)
                    || !float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float pace)) continue;
                // A modified host could send any name: anything that fails the filter shows as "Bot N" on every client.
                string name = f[0].Length > 0 && f[0].Length <= 24 && ContentFilter.IsClean(f[0]) ? f[0] : "Bot " + (list.Count + 1);
                list.Add(new Spec { name = name, runner = Mathf.Clamp(runner, 0, RunnerLibrary.Names.Length - 1), pace = Mathf.Max(MinPace, pace), seed = seed });
            }
            return list;
        }

        // ---------------- Gamertags ----------------

        static readonly string[] Adjectives =
        {
            "Silent", "Crimson", "Lazy", "Swift", "Frosty", "Lucky", "Rusty", "Cosmic", "Sneaky", "Mellow", "Salty", "Fuzzy",
            "Golden", "Wild", "Quiet", "Turbo", "Neon", "Sleepy", "Grumpy", "Brave", "Shady", "Zesty", "Hollow", "Stormy",
            "Velvet", "Electric", "Feral", "Tiny", "Mighty", "Lunar", "Pixel", "Atomic", "Toasty", "Wobbly", "Dusty", "Ghostly",
        };
        static readonly string[] Nouns =
        {
            "Otter", "Fox", "Panda", "Falcon", "Mango", "Pickle", "Badger", "Wizard", "Raven", "Noodle", "Comet", "Walrus",
            "Taco", "Lynx", "Moose", "Gecko", "Viking", "Pretzel", "Nomad", "Phoenix", "Waffle", "Kraken", "Yeti", "Goblin",
            "Llama", "Hornet", "Ninja", "Penguin", "Cactus", "Bandit", "Biscuit", "Pilot", "Ranger", "Turnip", "Squid", "Tortoise",
            "Drifter", "Muffin", "Owl", "Wolf", "Sprocket", "Beetle", "Pancake", "Marmot", "Jackal", "Dingo", "Toad", "Meteor",
        };
        static readonly string[] FirstNames =
        {
            "jake", "mira", "tyler", "sam", "nico", "ava", "leo", "zoe", "max", "ella", "finn", "ruby", "omar", "kai", "lena",
            "dex", "ivy", "theo", "noah", "jess", "milo", "rosa", "eli", "tess", "luca", "nina", "owen", "cara", "rhys", "yuki",
        };
        static readonly string[] Words =
        {
            "maze", "lens", "drift", "glitch", "echo", "orbit", "prism", "shift", "byte", "void", "zen", "flux", "nova", "blip",
        };

        /// <summary>A believable random gamertag, e.g. "SilentOtter42", "quiet_mango", "mira.drift", "xXKrakenXx".</summary>
        public static string Gamertag(System.Random rng)
        {
            string A() => Adjectives[rng.Next(Adjectives.Length)];
            string N() => Nouns[rng.Next(Nouns.Length)];
            string F() => FirstNames[rng.Next(FirstNames.Length)];
            string W() => Words[rng.Next(Words.Length)];
            string Num() => rng.Next(4) switch { 0 => rng.Next(1, 10).ToString(), 1 => rng.Next(10, 100).ToString(), 2 => rng.Next(1990, 2012).ToString(), _ => rng.Next(100, 1000).ToString() };
            switch (rng.Next(10))
            {
                case 0: return A() + N();
                case 1: return A() + N() + Num();
                case 2: return (A() + "_" + N()).ToLowerInvariant();
                case 3: return F() + "_" + Num();
                case 4: return F() + "." + W();
                case 5: return "xX" + N() + "Xx";
                case 6: return "TheReal" + N();
                case 7: { string w = W(); return N() + char.ToUpperInvariant(w[0]) + w.Substring(1) + (rng.Next(2) == 0 ? Num() : ""); }
                case 8: return (A() + N()).ToLowerInvariant() + rng.Next(1, 100);
                default: { string f = F(); return char.ToUpperInvariant(f[0]) + f.Substring(1) + N(); }
            }
        }

        // ---------------- The race plan ----------------

        /// <summary>One stretch of a bot's race: walking from a to b (or waiting, when a == b).</summary>
        internal struct Leg
        {
            public float t0, t1;
            public Vector2Int a, b;
            public int dim;
            public Cardinal facing;
            public bool pause; // a hesitation that can be stretched to hit the pace
        }

        /// <summary>A bot's whole race, planned before GO.</summary>
        public class Plan
        {
            readonly List<Leg> _legs = new List<Leg>();
            int _cursor;
            public float FinishTime { get; private set; }
            public int Shifts { get; private set; }
            /// <summary>The perfect run's time on this maze (no mistakes, no pauses), for testing.</summary>
            public float PerfectTime { get; private set; }

            internal Plan(List<Leg> legs, float finish, int shifts, float perfect)
            {
                _legs = legs;
                FinishTime = finish;
                Shifts = shifts;
                PerfectTime = perfect;
            }

            /// <summary>Where the bot is at race time t: position, facing, dimension, walking or not.</summary>
            public void Sample(float t, MazeLayout maze, out Vector3 position, out Vector2Int cell, out Cardinal facing, out int dim, out bool moving)
            {
                if (_legs.Count == 0) { position = Vector3.zero; cell = default; facing = Cardinal.North; dim = 0; moving = false; return; }
                if (_cursor >= _legs.Count || _legs[_cursor].t0 > t) _cursor = 0;
                while (_cursor < _legs.Count - 1 && _legs[_cursor].t1 <= t) _cursor++;
                var leg = _legs[_cursor];
                float k = leg.t1 > leg.t0 ? Mathf.Clamp01((t - leg.t0) / (leg.t1 - leg.t0)) : 1f;
                position = Vector3.Lerp(maze.CellCenter(leg.a), maze.CellCenter(leg.b), k);
                cell = k < 0.5f ? leg.a : leg.b;
                facing = leg.facing;
                dim = leg.dim;
                moving = leg.a != leg.b && t < leg.t1;
            }
        }

        /// <summary>
        /// Plan a bot's race through this maze. stepTime = seconds to walk one cell; shiftPenalty =
        /// the score's penalty per extra shift (the route weighs shifts by it, like a sensible player).
        /// </summary>
        public static Plan Build(MazeLayout[] layouts, Vector2Int start, Cardinal startFacing, Vector2Int end,
            bool locked, Vector2Int key, float stepTime, float shiftPenalty, float pace, int seed, bool momentum = false)
        {
            pace = Mathf.Max(MinPace, pace);
            var route = BestRoute(layouts, start, end, locked, key, Mathf.Max(0.5f, shiftPenalty / Mathf.Max(0.05f, stepTime)));
            if (route == null || route.Count == 0) return new Plan(new List<Leg>(), float.MaxValue, 0, 0f);
            int perfectSteps = 0;
            for (int i = 1; i < route.Count; i++) if (route[i].c != route[i - 1].c) perfectSteps++;
            float perfect = momentum ? PerfectWithMomentum(route, stepTime) : perfectSteps * stepTime;
            float target = pace * perfect;

            // Plan with more and more mistakes until the race is slow enough (never quicker than the pace allows).
            List<Leg> legs = null;
            int shifts = 0;
            float total = 0f;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                var rng = new System.Random(seed + attempt * 7919);
                float sloppiness = (pace - 1f) * (1f + attempt * 0.5f);
                legs = Walk(layouts, route, startFacing, end, locked, key, stepTime, sloppiness, rng, out shifts, momentum);
                total = Duration(legs);
                if (total >= target * 0.92f) break;
            }

            // Stretch the hesitations a little to land on the pace (each at most 1.25x: bots never stand
            // about; the mistakes above make up the rest of a slow bot's time).
            float slack = target - total, pauses = 0f;
            foreach (var l in legs) if (l.pause) pauses += l.t1 - l.t0;
            if (slack > 0f && pauses > 0f)
            {
                float scale = Mathf.Min(1.25f, 1f + slack / pauses);
                for (int i = 0; i < legs.Count; i++)
                {
                    var l = legs[i];
                    if (l.pause) { l.t1 = l.t0 + (l.t1 - l.t0) * scale; legs[i] = l; }
                }
            }

            // Lay the legs end to end.
            float t = 0f;
            for (int i = 0; i < legs.Count; i++)
            {
                var l = legs[i];
                float d = l.t1 - l.t0;
                l.t0 = t; l.t1 = t + d; t += d;
                legs[i] = l;
            }
            return new Plan(legs, t, shifts, perfect);
        }

        /// <summary>The route walked without a stop at momentum speeds (turns keeping three quarters): the bots' "perfect" for their pace.</summary>
        static float PerfectWithMomentum(List<(int u, Vector2Int c)> route, float stepTime)
        {
            float total = 0f, mult = Speedrun.BaseSpeed;
            Vector2Int? lastDir = null;
            bool first = true;
            for (int i = 1; i < route.Count; i++)
            {
                var d = route[i].c - route[i - 1].c;
                if (d == Vector2Int.zero) continue; // (a shift)
                if (first) mult = Speedrun.BaseSpeed;
                else if (d != lastDir) mult = Speedrun.BaseSpeed + (mult - Speedrun.BaseSpeed) * 0.75f;
                else mult = Mathf.Min(Speedrun.MaxSpeed, mult + Speedrun.StepGain);
                first = false;
                lastDir = d;
                total += stepTime / mult;
            }
            return total;
        }

        static float Duration(List<Leg> legs)
        {
            float d = 0f;
            foreach (var l in legs) d += l.t1 - l.t0;
            return d;
        }

        /// <summary>Act out the route with a human's mistakes and hesitations (durations only; laid out later).</summary>
        static List<Leg> Walk(MazeLayout[] layouts, List<(int u, Vector2Int c)> route, Cardinal facing, Vector2Int end,
            bool locked, Vector2Int key, float stepTime, float sloppiness, System.Random rng, out int shifts, bool momentum = false)
        {
            var legs = new List<Leg>();
            int count = layouts.Length;
            int dim = route[0].u;
            var cur = route[0].c;
            int shiftCount = 0;
            Cardinal? cameFrom = null;
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            void Add(Vector2Int a, Vector2Int b, float dur, bool pause) =>
                legs.Add(new Leg { t0 = 0f, t1 = dur, a = a, b = b, dim = dim, facing = facing, pause = pause });
            // Momentum (like a player): chained straight steps speed up, a turn keeps some of it, a pause starts it over.
            float mult = Speedrun.BaseSpeed;
            bool chained = false;
            void Wait(float dur) { if (dur > 0.01f) { Add(cur, cur, dur, true); chained = false; } }
            void Step(Cardinal d)
            {
                if (momentum)
                {
                    if (!chained) mult = Speedrun.BaseSpeed;
                    else if (d != facing) mult = Speedrun.BaseSpeed + (mult - Speedrun.BaseSpeed) * R(0.4f, 1f);
                    else mult = Mathf.Min(Speedrun.MaxSpeed, mult + Speedrun.StepGain);
                    chained = true;
                }
                facing = d;
                var n = cur + d.Step();
                Add(cur, n, momentum ? stepTime / mult : stepTime, false);
                cur = n;
                cameFrom = Opposite(d);
            }
            void Shift(int to)
            {
                dim = to;
                shiftCount++;
                Add(cur, cur, 0.05f, false); // the flip (walking carries on in the game; this is the moment it lands)
            }
            // Side passages a wandering player could take from here (never the goal or the key: those would end or change the race).
            List<Cardinal> Exits(Vector2Int c, Cardinal? except1, Cardinal? except2)
            {
                var list = new List<Cardinal>();
                for (int k = 0; k < 4; k++)
                {
                    var d = (Cardinal)k;
                    if (d == except1 || d == except2 || !layouts[dim].CanMove(c, d)) continue;
                    var n = c + d.Step();
                    if (!layouts[dim].IsActive(n) || layouts[dim].IsHole(n) || n == end || (locked && n == key)) continue;
                    list.Add(d);
                }
                return list;
            }

            // How error-prone this bot is (sloppiness 0.35 is a strong player, 3+ a struggling one).
            // A slower player is slow because they go wrong (down side passages, the wrong dimension), not
            // because they stand about: mistakes grow with sloppiness, hesitations barely do.
            float wrongTurn = Mathf.Clamp(0.12f + sloppiness * 0.11f, 0.12f, 0.75f);
            float wrongShift = count >= 3 ? Mathf.Clamp(0.06f + sloppiness * 0.06f, 0.06f, 0.45f) : 0f;
            int maxDepth = Mathf.Clamp(2 + Mathf.RoundToInt(sloppiness * 1.6f), 2, 14);
            float hesitate = Mathf.Min(0.9f, 0.5f + sloppiness * 0.15f);

            Wait(R(0.3f, 0.9f) * hesitate); // getting their bearings at GO

            for (int i = 1; i < route.Count; i++)
            {
                var (u, c) = route[i];
                if (u != dim)
                {
                    // A shift: a moment's thought, sometimes a wrong dimension first.
                    Wait(R(0.15f, 0.6f) * hesitate);
                    if (rng.NextDouble() < wrongShift)
                    {
                        var options = new List<int>();
                        for (int v = 0; v < count; v++) if (v != dim && v != u && !layouts[v].IsHole(cur)) options.Add(v);
                        if (options.Count > 0)
                        {
                            Shift(options[rng.Next(options.Count)]);
                            Wait(R(0.35f, 1.1f) * hesitate); // "no, not this one"
                        }
                    }
                    Shift(u);
                    cameFrom = null; // a new maze: every way out is new
                    continue;
                }

                var dir = DirTo(cur, c);
                // At a junction, sometimes the wrong way: down a side passage, then back.
                var side = Exits(cur, dir, cameFrom);
                if (side.Count > 0 && rng.NextDouble() < wrongTurn)
                {
                    Wait(R(0.1f, 0.5f) * hesitate);
                    var path = new List<Cardinal>();
                    var d = side[rng.Next(side.Count)];
                    int depth = rng.Next(1, maxDepth + 1);
                    for (int k = 0; k < depth; k++)
                    {
                        Step(d);
                        path.Add(d);
                        var onward = Exits(cur, cameFrom, null);
                        if (onward.Count == 0) break; // a dead end
                        d = onward[rng.Next(onward.Count)];
                    }
                    Wait(R(0.25f, 0.9f) * hesitate); // realising it's wrong
                    for (int k = path.Count - 1; k >= 0; k--) Step(Opposite(path[k]));
                }
                else if (side.Count > 0) Wait(R(0.05f, 0.3f) * hesitate); // choosing at a junction

                Step(dir);
                if (rng.NextDouble() < Mathf.Min(0.03f, 0.015f + sloppiness * 0.005f)) Wait(R(0.9f, 1.8f)); // a look at the map (now and then)
            }
            shifts = shiftCount;
            return legs;
        }

        static Cardinal Opposite(Cardinal d) => (Cardinal)(((int)d + 2) % 4);

        static Cardinal DirTo(Vector2Int a, Vector2Int b)
        {
            var d = b - a;
            return d.y > 0 ? Cardinal.North : d.y < 0 ? Cardinal.South : d.x > 0 ? Cardinal.East : Cardinal.West;
        }

        /// <summary>
        /// The quickest route as a sensible player would see it: each step costs 1, each shift
        /// shiftCost steps. Locked: the goal is shut until the key is picked up. States are
        /// (dimension, cell) pairs from the start in dimension 1 to the goal.
        /// </summary>
        static List<(int u, Vector2Int c)> BestRoute(MazeLayout[] layouts, Vector2Int start, Vector2Int end, bool locked, Vector2Int key, float shiftCost)
        {
            int size = layouts[0].size, cells = size * size, count = layouts.Length, layer = count * cells;
            int phases = locked ? 2 : 1;
            var dist = new float[phases * layer];
            var prev = new int[phases * layer];
            for (int i = 0; i < dist.Length; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            var heap = new List<(float d, int id)>();
            void Push(float d, int id)
            {
                heap.Add((d, id));
                int i = heap.Count - 1;
                while (i > 0) { int p = (i - 1) / 2; if (heap[p].d <= heap[i].d) break; (heap[p], heap[i]) = (heap[i], heap[p]); i = p; }
            }
            (float d, int id) Pop()
            {
                var top = heap[0];
                heap[0] = heap[heap.Count - 1];
                heap.RemoveAt(heap.Count - 1);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < heap.Count && heap[l].d < heap[m].d) m = l;
                    if (r < heap.Count && heap[r].d < heap[m].d) m = r;
                    if (m == i) break;
                    (heap[m], heap[i]) = (heap[i], heap[m]);
                    i = m;
                }
                return top;
            }
            int Id(int phase, int u, Vector2Int c) => phase * layer + u * cells + c.y * size + c.x;

            int s0 = Id(locked && start == key ? 1 : 0, 0, start);
            dist[s0] = 0f;
            Push(0f, s0);
            int goal = -1;
            while (heap.Count > 0)
            {
                var (d, id) = Pop();
                if (d > dist[id]) continue;
                int phase = id / layer, rest = id % layer, u = rest / cells, ci = rest % cells;
                var c = new Vector2Int(ci % size, ci / size);
                if (c == end && (!locked || phase == 1)) { goal = id; break; }
                void Relax(int v, Vector2Int n, float cost)
                {
                    if (layouts[v].IsHole(n)) return;
                    if (locked && phase == 0 && n == end) return; // the goal is still sealed
                    int p = locked && phase == 0 && n == key ? 1 : phase;
                    int nid = Id(p, v, n);
                    if (d + cost >= dist[nid]) return;
                    dist[nid] = d + cost;
                    prev[nid] = id;
                    Push(d + cost, nid);
                }
                for (int k = 0; k < 4; k++)
                {
                    var dir = (Cardinal)k;
                    var n = c + dir.Step();
                    if (layouts[u].CanMove(c, dir) && layouts[u].IsActive(n)) Relax(u, n, 1f);
                }
                for (int v = 0; v < count; v++) if (v != u) Relax(v, c, shiftCost);
            }
            if (goal < 0) return null;
            var route = new List<(int u, Vector2Int c)>();
            for (int s = goal; s != -1; s = prev[s])
            {
                int rest = s % layer;
                route.Add((rest / cells, new Vector2Int(rest % cells % size, rest % cells / size)));
            }
            route.Reverse();
            return route;
        }
    }
}
