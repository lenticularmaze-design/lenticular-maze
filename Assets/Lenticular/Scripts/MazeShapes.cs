using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>Maze outlines. Square is the normal full grid; the others cut the grid to a shape.</summary>
    /// <remarks>
    /// Only ever add to the end: seed codes store the shape as one digit (1 Square ... 9 Triangle),
    /// so the order is fixed and there's room for no more. Daily and monthly challenges and the
    /// Shapeshifter / Geometer titles use only the first six (<see cref="MazeShapes.Original"/>).
    /// </remarks>
    public enum MazeShape { Square, Circle, Diamond, Cross, Ring, Heart, Hourglass, Lens, Triangle }

    /// <summary>
    /// Builds the cell mask for a shaped maze: which cells of the size x size grid are inside the
    /// outline. The grid, walls and movement stay exactly the same (square cells, four directions);
    /// cells outside the outline are simply left out and walled off.
    /// </summary>
    public static class MazeShapes
    {
        /// <summary>
        /// The six shapes the game launched with. Daily and monthly challenges roll from these (so
        /// adding shapes never changed a challenge maze already set), and Shapeshifter and Geometer
        /// ask for these six.
        /// </summary>
        public static readonly MazeShape[] Original =
            { MazeShape.Square, MazeShape.Circle, MazeShape.Diamond, MazeShape.Cross, MazeShape.Ring, MazeShape.Heart };

        // The shape names as ToString() gives them, so they reach the translation table (they're
        // drawn with Loc.T(shape.ToString())).
        internal static readonly string[] ShapeNamesForTable =
        {
            Loc.Mark("Square"), Loc.Mark("Circle"), Loc.Mark("Diamond"), Loc.Mark("Cross"), Loc.Mark("Ring"),
            Loc.Mark("Heart"), Loc.Mark("Hourglass"), Loc.Mark("Lens"), Loc.Mark("Triangle"),
        };

        // The Lens: where two circles overlap, a wide almond pointed at east and west and about
        // 0.7 of the grid tall each way (centres at ±LensC, radius LensR reaching the side edges).
        const float LensC = 0.364f, LensR = 1.064f;

        /// <summary>Cells inside the outline (null for Square = every cell). Always one connected piece.</summary>
        public static bool[] Mask(MazeShape shape, int n)
        {
            if (shape == MazeShape.Square) return null;
            var mask = new bool[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // Cell centre in -1..1 across the grid (v up = north).
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                mask[y * n + x] = shape switch
                {
                    MazeShape.Circle => r <= 1.02f,
                    MazeShape.Diamond => Mathf.Abs(u) + Mathf.Abs(v) <= 1.05f,
                    MazeShape.Cross => Mathf.Abs(u) <= 0.36f || Mathf.Abs(v) <= 0.36f,
                    MazeShape.Ring => r <= 1.02f && r >= 0.4f,
                    MazeShape.Heart => InHeart(u * 1.2f, v * 1.15f + 0.12f),
                    // Two triangles meeting at a narrow waist (every route squeezes through the middle).
                    MazeShape.Hourglass => Mathf.Abs(u) <= Mathf.Abs(v) + 0.25f,
                    MazeShape.Lens => u * u + (v - LensC) * (v - LensC) <= LensR * LensR * 1.03f
                                   && u * u + (v + LensC) * (v + LensC) <= LensR * LensR * 1.03f,
                    // Point up, flat along the bottom.
                    MazeShape.Triangle => Mathf.Abs(u) <= (1f - v) * 0.52f + 0.02f,
                    _ => true,
                };
            }
            KeepLargestPiece(mask, n);
            return mask;
        }

        // The classic heart curve: (x² + y² - 1)³ - x² y³ <= 0 (lobes up, point down).
        static bool InHeart(float x, float y)
        {
            float a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y <= 0f;
        }

        /// <summary>Drop any cells not joined to the biggest connected piece, so every cell is reachable.</summary>
        static void KeepLargestPiece(bool[] mask, int n)
        {
            var piece = new int[n * n];
            int pieces = 0, bestPiece = 0, bestSize = 0;
            var queue = new Queue<int>();
            for (int i = 0; i < mask.Length; i++)
            {
                if (!mask[i] || piece[i] != 0) continue;
                pieces++;
                int count = 0;
                piece[i] = pieces;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue();
                    count++;
                    int cx = c % n, cy = c / n;
                    void Visit(int x, int y)
                    {
                        if (x < 0 || y < 0 || x >= n || y >= n) return;
                        int j = y * n + x;
                        if (!mask[j] || piece[j] != 0) return;
                        piece[j] = pieces;
                        queue.Enqueue(j);
                    }
                    Visit(cx + 1, cy); Visit(cx - 1, cy); Visit(cx, cy + 1); Visit(cx, cy - 1);
                }
                if (count > bestSize) { bestSize = count; bestPiece = pieces; }
            }
            for (int i = 0; i < mask.Length; i++) mask[i] = mask[i] && piece[i] == bestPiece;
        }
    }
}
