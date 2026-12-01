namespace Lenticular
{
    /// <summary>
    /// A maze's seed as one 10-digit number that carries every setting needed to rebuild it:
    ///   digit 1  size        1 Small, 2 Medium, 3 Large, 4 Huge
    ///   digit 2  difficulty  1 Easy, 2 Normal, 3 Hard, 4 Expert, 5 Master
    ///   digit 3  dimensions  2-9
    ///   digit 4  shape       1 Square, 2 Circle, 3 Diamond, 4 Cross, 5 Ring, 6 Heart, 7 Hourglass, 8 Lens, 9 Triangle (full)
    ///   last 6   the maze's own number (1-999999)
    /// e.g. 2365123456 = Medium, Hard, 6 dimensions, Ring, maze 123456.
    /// The play mode is not part of it: any seed can be played in any mode.
    /// </summary>
    public static class SeedCode
    {
        /// <summary>Maze numbers run from 1 to 999999 (the code's last six digits).</summary>
        public const int MazeNumberLimit = 1000000;

        static readonly MazeSizeOption[] Sizes = { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };

        // ---- One digit per setting (the code's first four digits) ----

        public static char SizeDigit(MazeSizeOption s) => (char)('0' + System.Array.IndexOf(Sizes, s) + 1);
        public static char DifficultyDigit(MazeDifficulty d) => (char)('0' + (int)d + 1);
        public static char DimensionsDigit(int dims) => (char)('0' + dims);
        public static char ShapeDigit(MazeShape s) => (char)('0' + (int)s + 1);

        public static bool SizeFromDigit(char c, out MazeSizeOption s)
        {
            int d = c - '0';
            s = d >= 1 && d <= Sizes.Length ? Sizes[d - 1] : MazeSizeOption.Medium;
            return d >= 1 && d <= Sizes.Length;
        }

        public static bool DifficultyFromDigit(char c, out MazeDifficulty diff)
        {
            int d = c - '0';
            bool ok = d >= 1 && d <= System.Enum.GetValues(typeof(MazeDifficulty)).Length;
            diff = ok ? (MazeDifficulty)(d - 1) : MazeDifficulty.Normal;
            return ok;
        }

        public static bool DimensionsFromDigit(char c, int maxDimensions, out int dims)
        {
            dims = c - '0';
            return dims >= MazeWorld.MinDimensions && dims <= maxDimensions;
        }

        public static bool ShapeFromDigit(char c, out MazeShape shape)
        {
            int d = c - '0';
            bool ok = d >= 1 && d <= System.Enum.GetValues(typeof(MazeShape)).Length;
            shape = ok ? (MazeShape)(d - 1) : MazeShape.Square;
            return ok;
        }

        /// <summary>A fresh random maze number.</summary>
        public static int NewMazeNumber() => UnityEngine.Random.Range(1, MazeNumberLimit);

        public static long Encode(MazeSizeOption size, MazeDifficulty difficulty, int dimensions, MazeShape shape, int mazeNumber)
        {
            int sizeDigit = System.Array.IndexOf(Sizes, size) + 1;
            int settings = ((sizeDigit * 10 + ((int)difficulty + 1)) * 10 + dimensions) * 10 + ((int)shape + 1);
            return (long)settings * MazeNumberLimit + mazeNumber;
        }

        /// <summary>Read a code back into its settings; false if it isn't a valid code.</summary>
        public static bool TryDecode(long code, out MazeSizeOption size, out MazeDifficulty difficulty,
            out int dimensions, out MazeShape shape, out int mazeNumber)
        {
            size = MazeSizeOption.Medium; difficulty = MazeDifficulty.Normal; dimensions = 4; shape = MazeShape.Square; mazeNumber = 0;
            if (code <= 0) return false;
            mazeNumber = (int)(code % MazeNumberLimit);
            long settings = code / MazeNumberLimit;
            int shapeDigit = (int)(settings % 10), dims = (int)(settings / 10 % 10),
                diffDigit = (int)(settings / 100 % 10), sizeDigit = (int)(settings / 1000);
            if (sizeDigit < 1 || sizeDigit > Sizes.Length) return false;
            if (diffDigit < 1 || diffDigit > System.Enum.GetValues(typeof(MazeDifficulty)).Length) return false;
            if (dims < MazeWorld.MinDimensions || dims > MazeWorld.MaxDimensions) return false;
            if (shapeDigit < 1 || shapeDigit > System.Enum.GetValues(typeof(MazeShape)).Length) return false;
            if (mazeNumber < 1) return false;
            size = Sizes[sizeDigit - 1];
            difficulty = (MazeDifficulty)(diffDigit - 1);
            dimensions = dims;
            shape = (MazeShape)(shapeDigit - 1);
            return true;
        }

        /// <summary>Parse typed text (digits; spaces or dashes allowed) into a code.</summary>
        public static bool TryParse(string text, out long code)
        {
            code = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var digits = new System.Text.StringBuilder();
            foreach (char ch in text)
            {
                if (char.IsDigit(ch)) digits.Append(ch);
                else if (ch != ' ' && ch != '-') return false;
            }
            return digits.Length > 0 && digits.Length <= 12 && long.TryParse(digits.ToString(), out code)
                   && TryDecode(code, out _, out _, out _, out _, out _);
        }
    }
}
