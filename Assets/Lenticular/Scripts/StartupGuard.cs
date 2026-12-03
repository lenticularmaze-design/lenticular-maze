using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Watches the start-up from its own thread. If the game stops answering while the splash is up (a
    /// stalled graphics driver, for one), the player would be left looking at a picture that can't be
    /// closed, so it writes a line to startup_freeze.txt in the save folder and closes the game.
    /// Only the splash is watched: once the home screen is up, the guard is gone.
    /// </summary>
    public class StartupGuard : MonoBehaviour
    {
        /// <summary>Seconds without a frame before it's called frozen. Long, so a slow computer's honest loading never counts.</summary>
        public const int DefaultPatience = 60;
        public static int Patience = DefaultPatience; // (shorter in tests)

        /// <summary>Editor tests: how many times it has found a freeze (there it never closes anything).</summary>
        public static int Found { get; private set; }

        volatile bool _done;
        int _frames;
        string _file;

        void Awake()
        {
            _file = Path.Combine(Application.persistentDataPath, "startup_freeze.txt");
            if (!Background.Threads) { _done = true; return; }   // (in a browser there's no window to close, and no second thread)
            new Thread(Watch) { IsBackground = true, Name = "StartupGuard" }.Start();
        }

        void Update() => Interlocked.Increment(ref _frames);

        void OnDestroy() => _done = true;

        void OnApplicationQuit() => _done = true; // (closing down is allowed to take its time)

        void Watch()
        {
            int seen = -1, still = 0;
            while (!_done)
            {
                Thread.Sleep(1000); // counted in its own ticks: a computer put to sleep doesn't look frozen
                int now = Volatile.Read(ref _frames);
                if (now != seen) { seen = now; still = 0; continue; }
                if (++still < Patience || _done) continue;

                try { File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} No frame for {still} s on the splash (frame {now}): closed.\r\n"); }
                catch { /* closing matters more than the note */ }
                Found++;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                TerminateProcess(GetCurrentProcess(), 1); // a normal quit needs the frames that have stopped
#endif
                return;
            }
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process, uint exitCode);
#endif
    }
}
