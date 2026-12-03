using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Sound effects for the arcade modes, synthesised in code like the music (no audio files): the
    /// Minotaur's roar, snort and wall smash, stone grinding as a wall grows back, lever clank, cage
    /// clang, the exit door, a thread chime, and Prop Hunt's creak, shimmer and guess sounds.
    /// The sounds themselves are made in ArcadeSfx.Synth.cs, on a background thread as the game
    /// starts, so the first time one plays there is nothing to wait for. A sound can play flat
    /// (heard the same anywhere) or at a point in the maze (louder close up, gone by about 25 m).
    /// The master volume and mute apply (through the listener).
    /// </summary>
    public static partial class ArcadeSfx
    {
        static readonly Dictionary<Sound, AudioClip> s_clips = new Dictionary<Sound, AudioClip>();
        static readonly List<AudioSource> s_pool = new List<AudioSource>();
        static GameObject s_host;

        // The sounds as made by the background thread, waiting to be put into clips (by the main thread, when first played).
        static readonly object s_lock = new object();
        static float[][] s_made = new float[System.Enum.GetValues(typeof(Sound)).Length][];
        static int s_run;   // (goes up each time the game starts, so a thread left over from the last run in the Editor drops its work)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_clips.Clear(); s_pool.Clear(); s_host = null;
            lock (s_lock) { s_run++; s_made = new float[s_made.Length][]; }
        }

        /// <summary>Make every sound ahead of time, quietly in the background.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void MakeAhead()
        {
            if (!Background.Threads) return;   // (in a browser: each sound is made the first time it plays, see Clip)
            int run;
            lock (s_lock) run = s_run;
            var thread = new Thread(() =>
            {
                for (int i = 0; i < s_made.Length; i++)
                {
                    lock (s_lock) if (run != s_run) return; else if (s_made[i] != null) continue;
                    var d = Render((Sound)i);
                    lock (s_lock) if (run == s_run && s_made[i] == null) s_made[i] = d;
                }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "ArcadeSfx" };
            thread.Start();
        }

        /// <summary>Play a sound flat (the same wherever you are).</summary>
        public static void Play(Sound s, float volume = 1f, float pitch = 1f) => PlayAt(s, null, volume, pitch);

        /// <summary>Play a sound at a point in the maze (or flat when <paramref name="at"/> is null).</summary>
        public static void PlayAt(Sound s, Vector3? at, float volume = 1f, float pitch = 1f)
        {
            var clip = Clip(s);
            if (clip == null) return;
            var src = FreeSource();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume);
            src.pitch = pitch;
            if (at.HasValue)
            {
                src.transform.position = at.Value;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 3f;
                src.maxDistance = 25f;
            }
            else src.spatialBlend = 0f;
            src.Play();
        }

        static AudioSource FreeSource()
        {
            if (s_host == null)
            {
                s_host = new GameObject("ArcadeSfx");
                Object.DontDestroyOnLoad(s_host);
                s_pool.Clear();
            }
            foreach (var p in s_pool) if (p != null && !p.isPlaying) return p;
            var go = new GameObject("Sfx");
            go.transform.SetParent(s_host.transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.dopplerLevel = 0f;
            s_pool.Add(src);
            return src;
        }

        static AudioClip Clip(Sound s)
        {
            if (s_clips.TryGetValue(s, out var c) && c != null) return c;
            float[] d;
            lock (s_lock) d = s_made[(int)s];
            if (d == null) d = Render(s);   // (asked for before the background thread got to it: make it now)
            c = AudioClip.Create("Sfx_" + s, d.Length / Channels, Channels, SampleRate, false);
            c.SetData(d, 0);
            s_clips[s] = c;
            return c;
        }
    }
}
