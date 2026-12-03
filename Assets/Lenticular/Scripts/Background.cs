using System;
using System.Threading.Tasks;

namespace Lenticular
{
    /// <summary>
    /// Work done off the main thread: music, sound and scenery made ahead of time. A browser gives the game only one
    /// thread (WebGL), so there the work is done at once, where it's asked for; everywhere else it's on its own thread
    /// as before.
    /// </summary>
    public static class Background
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        public const bool Threads = false;
#else
        public const bool Threads = true;
#endif

        public static Task Run(Action work)
        {
            if (Threads) return Task.Run(work);
            work();
            return Task.CompletedTask;
        }

        public static Task<T> Run<T>(Func<T> work) => Threads ? Task.Run(work) : Task.FromResult(work());

        /// <summary>A loop over 0..count-1, its steps spread over the cores (one after another without threads).</summary>
        public static void For(int count, Action<int> body)
        {
            if (Threads) { Parallel.For(0, count, body); return; }
            for (int i = 0; i < count; i++) body(i);
        }
    }
}
