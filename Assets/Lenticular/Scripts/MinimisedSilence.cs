using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// No sound while the game is minimised (or its window hidden): music, effects and voices all go quiet,
    /// and come back as they were when the window does. A game that is merely behind another window, or on
    /// a second screen, keeps its sound. The game itself keeps running (a match goes on).
    /// </summary>
    public class MinimisedSilence : MonoBehaviour
    {
        /// <summary>The window is minimised or hidden right now.</summary>
        public static bool Hidden { get; private set; }

        /// <summary>Tests: stands in for the window (null = ask Windows).</summary>
        public static bool? TestHidden;

        static MinimisedSilence _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; Hidden = false; TestHidden = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateAtStartup()
        {
            if (_instance != null) return;
            var go = new GameObject("Minimised Silence");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MinimisedSilence>();
        }

        void Update()
        {
            bool hidden = TestHidden ?? WindowHidden();
            if (hidden == Hidden) return;
            Hidden = hidden;
            GameSettings.ApplyAudio();
        }

        void OnDestroy() => Hidden = false;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        IntPtr _window;

        bool WindowHidden()
        {
            if (Application.isFocused) { if (_window == IntPtr.Zero) _window = OwnWindow(); return false; }
            if (_window == IntPtr.Zero || !IsWindow(_window)) _window = OwnWindow();
            return _window != IntPtr.Zero && (IsIconic(_window) || !IsWindowVisible(_window));
        }

        /// <summary>The game's own window: the Unity window that belongs to this process.</summary>
        static IntPtr OwnWindow()
        {
            uint own = GetCurrentProcessId();
            IntPtr w = IntPtr.Zero;
            while ((w = FindWindowExW(IntPtr.Zero, w, "UnityWndClass", null)) != IntPtr.Zero)
            {
                GetWindowThreadProcessId(w, out uint process);
                if (process == own) return w;
            }
            return IntPtr.Zero;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string windowClass, string title);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
#else
        static bool WindowHidden() => false;
#endif
    }
}
