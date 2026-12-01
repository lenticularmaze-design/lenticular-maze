using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    public static partial class MazeGeometry
    {
        /// <summary>
        /// Keeps the things scattered round a maze (trees, wrecks, yachts, towers...) from being placed
        /// inside one another. Each thing is a circle on the ground; a new one tries spots until it
        /// finds one clear of everything placed so far, or gives up (one fewer thing, never an overlap).
        /// Uses the caller's random numbers, so a scene is the same every time it's built.
        /// </summary>
        sealed class Spacing
        {
            // Taken spots, filed in a grid of 4 m squares so a check only looks at its neighbours
            // (hundreds of things round a huge maze would otherwise each be checked against all the rest).
            const float Cell = 4f;
            readonly Dictionary<long, List<(Vector2 p, float r)>> _grid = new Dictionary<long, List<(Vector2, float)>>();
            float _maxRadius;

            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

            /// <summary>Mark a spot as taken (something placed without <see cref="OnRing"/>).</summary>
            public void Add(Vector3 pos, float radius)
            {
                var p = new Vector2(pos.x, pos.z);
                long k = Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));
                if (!_grid.TryGetValue(k, out var list)) _grid[k] = list = new List<(Vector2, float)>();
                list.Add((p, radius));
                _maxRadius = Mathf.Max(_maxRadius, radius);
            }

            public bool IsClear(Vector3 pos, float radius, float gap)
            {
                var p = new Vector2(pos.x, pos.z);
                float reach = radius + gap + _maxRadius;
                int x0 = Mathf.FloorToInt((p.x - reach) / Cell), x1 = Mathf.FloorToInt((p.x + reach) / Cell);
                int z0 = Mathf.FloorToInt((p.y - reach) / Cell), z1 = Mathf.FloorToInt((p.y + reach) / Cell);
                for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!_grid.TryGetValue(Key(x, z), out var list)) continue;
                    foreach (var (q, r) in list)
                        if ((p - q).sqrMagnitude < (r + radius + gap) * (r + radius + gap)) return false;
                }
                return true;
            }

            /// <summary>
            /// Find a clear spot between minDist and maxDist from the centre and take it. The first try
            /// uses angle (when given, in radians); later tries pick any angle, and the band widens by
            /// "grow" per try. False when there's no room: skip the thing.
            /// </summary>
            public bool OnRing(System.Random rng, float minDist, float maxDist, float radius, out Vector3 pos,
                float? angle = null, float y = 0f, float gap = 0.5f, float grow = 0.5f, int tries = 40, float square = 0f)
            {
                for (int i = 0; i < tries; i++)
                {
                    float a = i == 0 && angle.HasValue ? angle.Value : (float)rng.NextDouble() * Mathf.PI * 2f;
                    float d = Mathf.Lerp(minDist, maxDist + i * grow, (float)rng.NextDouble());
                    pos = new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d);
                    // (square: also keep this far from the maze's square outline, so nothing tall stands off a corner.)
                    if (Mathf.Abs(pos.x) < square && Mathf.Abs(pos.z) < square) continue;
                    if (!IsClear(pos, radius, gap)) continue;
                    Add(pos, radius);
                    return true;
                }
                pos = default;
                return false;
            }

            /// <summary>
            /// Find a clear spot in a square yard round the maze: inside the square of half-size
            /// "outer", outside the square of half-size "inner" (the maze and a margin), and take it.
            /// </summary>
            public bool InYard(System.Random rng, float inner, float outer, float radius, out Vector3 pos, float y = 0f, float gap = 0.5f, int tries = 40)
            {
                for (int i = 0; i < tries; i++)
                {
                    float x = Mathf.Lerp(-outer, outer, (float)rng.NextDouble()), z = Mathf.Lerp(-outer, outer, (float)rng.NextDouble());
                    if (Mathf.Abs(x) < inner + radius && Mathf.Abs(z) < inner + radius) continue;
                    if (Mathf.Abs(x) > outer - radius || Mathf.Abs(z) > outer - radius) continue;
                    pos = new Vector3(x, y, z);
                    if (!IsClear(pos, radius, gap)) continue;
                    Add(pos, radius);
                    return true;
                }
                pos = default;
                return false;
            }
        }

        /// <summary>
        /// How far from the centre the furthest zoom (the whole-maze view) can see. Scenery reaches
        /// out this far, so the screen's edges are never bare (the view sees more round a bigger maze).
        /// </summary>
        static float ViewReach(MazeLayout maze) => maze.HalfExtent * 2.2f + 30f;

        /// <summary>
        /// How far out the home screen's camera sees the ground (it circles high over the maze: about 7.5 times the maze's
        /// half-width on a 16:9 screen, 8 on the biggest mazes). Past the play view (ViewReach) the outskirts carry on out
        /// to here, sparser, so the home screen never shows the world running out (the user's rule, 2026-11-27).
        /// </summary>
        static float HomeReach(MazeLayout maze) => maze.HalfExtent * 8.3f + 20f;

        /// <summary>
        /// How many things fill a ring between two distances at a density (things per 100 m²), at
        /// least min. Bigger mazes have bigger outskirts, so they get more things, not sparser ones.
        /// </summary>
        static int CountFor(float minDist, float maxDist, float per100, int min, int max = 500)
        {
            float area = Mathf.PI * (maxDist * maxDist - minDist * minDist);
            return Mathf.Clamp(Mathf.RoundToInt(area / 100f * per100), min, max);
        }

        /// <summary>The same for a square yard (between two squares of half-sizes inner and outer).</summary>
        static int CountForYard(float inner, float outer, float per100, int min, int max = 300)
        {
            float area = 4f * (outer * outer - inner * inner);
            return Mathf.Clamp(Mathf.RoundToInt(area / 100f * per100), min, max);
        }
    }
}
