using UnityEngine;

namespace Lenticular
{
    /// <summary>The four compass directions. North is +Z, East is +X.</summary>
    public enum Cardinal
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3,
    }

    public static class CardinalUtil
    {
        /// <summary>One-cell step on the maze grid (x = east, y = north).</summary>
        public static Vector2Int Step(this Cardinal d) => d switch
        {
            Cardinal.North => new Vector2Int(0, 1),
            Cardinal.East => new Vector2Int(1, 0),
            Cardinal.South => new Vector2Int(0, -1),
            _ => new Vector2Int(-1, 0),
        };

        /// <summary>World yaw in degrees when facing this direction.</summary>
        public static float Yaw(this Cardinal d) => (int)d * 90f;

        public static string Letter(this Cardinal d) => d.ToString().Substring(0, 1);
    }
}
