using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A hidden frame recorder for finding hitches in a release build (2026-11-25: the owner saw the whole view stutter as
    /// the new Alien ran on the Other Worldly map, which the editor never showed). It does nothing unless the game is
    /// started with -hitchtest. Then, once the title screen is up, it closes it and runs by itself (holding forward,
    /// turning when stopped) as several runners on several maps (see the runs below),
    /// recording every frame: its length (by the wall clock), the CPU's and GPU's times (FrameTimingManager, when the build
    /// has frame timing stats) and garbage collections. Every long frame and each run's summary go to the player log and
    /// to hitchtest.txt beside it; then it quits.
    ///
    /// Nothing is saved: the map is shown without being chosen, the runner worn without being chosen, and the goal can't
    /// be entered (so no run is ever finished or recorded).
    ///
    /// (2026-11-25, again: the owner saw the whole view stutter running straight as the new Gladiator on the Colosseum.
    /// The runs now cover the Gladiator on the Colosseum, the Alien and the knight there, the Gladiator on the Other
    /// Worldly map and the player's own; each logs the camera's jumps (its distance from the runner changing by over half
    /// a metre in a frame) and the cloths' own time and step count each frame.)
    ///
    /// (What it found that time: the build's frames were even, a steady 60 fps. The stutter was the camera: after a shift
    /// partway through a step, its wall check caught the wall the runner was walking through and pulled the camera down to
    /// them for a tenth of a second; see ThirdPersonCamera.FollowPosition. A jumping camera doesn't show in frame times.)
    ///
    /// (2026-11-26: the new Footballer added before anyone saw a hitch: her on The Pitch, the Gladiator there, and her on
    /// the Colosseum.)
    ///
    /// (2026-12-02: the owner saw a stutter on nearly every runner's own map that grew worse the faster they ran, which
    /// the editor never showed: there the runner moves perfectly evenly at every speed. Now it runs at speed instead:
    /// every runner on its own map at each zoom, put at the start of long straight corridors so the momentum climbs to
    /// the top, and every frame's time step is compared with when frames reached the screen (a time step that doesn't
    /// match the screen's moves the picture unevenly, by speed x the error) and with the refresh; dropped frames, the
    /// CPU's and GPU's times and GCs as before. Each run's summary says which it is. The older runs: -hitchold as well.)
    /// </summary>
    public class HitchTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-hitchtest") < 0) return;
            var go = new GameObject("Hitch Test");
            DontDestroyOnLoad(go);
            go.AddComponent<HitchTest>();
        }

        readonly System.Text.StringBuilder _log = new System.Text.StringBuilder();
        string _path;

        void Out(string s)
        {
            Debug.Log("[HitchTest] " + s);
            _log.AppendLine(s);
            try { System.IO.File.WriteAllText(_path, _log.ToString()); } catch (System.Exception) { }
        }

        IEnumerator Start()
        {
            _path = System.IO.Path.Combine(Application.persistentDataPath, "hitchtest.txt");
            MazeWorld w = null;
            float until = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < until && (w == null || LoadingSplash.Showing || !TitleScreen.IsOpen))
            {
                if (w == null) w = FindAnyObjectByType<MazeWorld>();
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);
            if (w == null) { Out("no maze world"); Application.Quit(); yield break; }
            var title = FindAnyObjectByType<TitleScreen>();
            if (title != null && TitleScreen.IsOpen) title.CloseForTest();
            yield return new WaitForSeconds(1f);

            Out("screen " + Screen.width + "x" + Screen.height + " " + Screen.fullScreenMode + " at " + Screen.currentResolution.refreshRateRatio.value.ToString("0.#") + " Hz"
                + " | vSync " + QualitySettings.vSyncCount + ", target fps " + Application.targetFrameRate
                + " | settings: scale " + GameSettings.RenderScale + "%, MSAA level " + GameSettings.AntiAliasing + ", shadows level " + GameSettings.Shadows
                + " | " + SystemInfo.graphicsDeviceType + ", " + SystemInfo.graphicsDeviceName + " | frame timing stats " + FrameTimingManager.IsFeatureEnabled()
                + " | tutorial " + Tutorial.Active + ", maze " + w.CurrentSeedCode + ", own map " + w.MazeSkinIndex + ", own runner " + w.RunnerIndex);

            var mover = w.mover;
            int own = w.MazeSkinIndex;
            // (the Gladiator on his Colosseum, the Alien and the knight there, the Gladiator on the Other Worldly map, and
            // the Alien on the Other Worldly map and the player's own; the Footballer on The Pitch, the Gladiator there,
            // and her on the Colosseum)
            // (2026-11-29: the Ghost on the Haunted House at the mid zoom, shifting too, and the Vampire on the Vampiric castle:
            // hidden dimensions' bats and ghosts were all flying, 11 ms a frame. Every run is at the mid zoom and shifts.)
            // The speed sweep (2026-12-02): every runner on its own map, at the mid, close and whole-maze zooms.
            for (int runner = 1; runner < RunnerLibrary.Names.Length; runner++)
            {
                w.ShowMazeSkinForTest(runner);
                w.SetRunnerOverride(runner);
                var blockedS = mover.cellBlocked;
                var endS = w.goal.endCell;
                mover.cellBlocked = c => c == endS || (blockedS != null && blockedS(c));
                foreach (int zoom in new[] { 1, 0, 2 })
                {
                    var viewS = FindAnyObjectByType<ThirdPersonCamera>();
                    if (viewS != null) viewS.SetZoomForTest(zoom);
                    yield return new WaitForSeconds(1.2f);
                    yield return RecordFast(w, runner, zoom, 6f);
                }
                mover.cellBlocked = blockedS;
            }
            var runs = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-hitchold") >= 0
                ? new[] { (4, 4, 30f), (8, 8, 25f), (14, 14, 25f), (14, 11, 20f), (14, 1, 20f), (11, 14, 20f), (11, 11, 15f), (own, 14, 20f), (14, 14, 20f),
                          (16, 16, 25f), (16, 14, 15f), (14, 16, 15f) }
                : new (int, int, float)[0];   // (the older runs: only with -hitchold as well)
            foreach (var (skin, runner, secs) in runs)
            {
                w.ShowMazeSkinForTest(skin);
                w.SetRunnerOverride(runner);
                // (the goal can't be entered: no run is ever finished or recorded)
                var blocked = mover.cellBlocked;
                var end = w.goal.endCell;
                mover.cellBlocked = c => c == end || (blocked != null && blocked(c));
                var view = FindAnyObjectByType<ThirdPersonCamera>();
                if (view != null) view.SetZoomForTest(1);
                yield return new WaitForSeconds(3f);
                yield return Record(w, skin, runner, secs);
                mover.cellBlocked = blocked;
            }
            CardinalMover.TestHeldKeys = null;
            w.ShowMazeSkinForTest(own);
            w.SetRunnerOverride(-1);
            Out("done");
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        /// <summary>
        /// Run fast for <paramref name="secs"/>: the runner is put at the start of the maze's long straight corridors in
        /// turn (its momentum kept, so it keeps building) and holds forward. Every frame: the wall-clock interval, the
        /// game's time step, the interval between presents (FrameTimingManager, when the build has frame timing stats),
        /// the CPU's and GPU's times, the runner's speed and GCs.
        /// </summary>
        IEnumerator RecordFast(MazeWorld w, int runner, int zoom, float secs)
        {
            var mover = w.mover;
            var maze = w.universes.CurrentUniverse.maze;
            var corridors = new List<(int len, Vector2Int c, Cardinal d)>();
            for (int y = 0; y < maze.size; y++)
            for (int x = 0; x < maze.size; x++)
            for (int di = 0; di < 4; di++)
            {
                var d = (Cardinal)di; var c = new Vector2Int(x, y); int run = 0;
                while (maze.InBounds(c) && !maze.HasWall(c, d) && maze.InBounds(c + d.Step())) { run++; c += d.Step(); }
                if (run >= 4) corridors.Add((run, new Vector2Int(x, y), d));
            }
            corridors.Sort((a, b) => b.len.CompareTo(a.len));
            if (corridors.Count == 0) { Out("runner " + runner + " zoom " + zoom + ": no straight corridors"); yield break; }
            double refresh = Screen.currentResolution.refreshRateRatio.value;
            float frameMs = refresh > 1 ? (float)(1000.0 / refresh) : 16.667f;
            var wall = new List<float>(); var stepErr = new List<float>(); var presErr = new List<float>();
            var gpu = new List<float>(); var main = new List<float>(); var mom = new List<float>();
            var ft = new FrameTiming[2];
            int dropped = 0, gc0 = System.GC.CollectionCount(0), ci = 0;
            ulong lastPresent = 0;
            double t0 = Time.realtimeSinceStartupAsDouble, last = t0;
            var lines = new System.Text.StringBuilder();
            while (Time.realtimeSinceStartupAsDouble - t0 < secs)
            {
                if (!mover.IsMoving)
                {
                    var (len, c, d) = corridors[ci++ % Mathf.Min(corridors.Count, 8)];
                    mover.ResetTo(c, d);
                }
                CardinalMover.TestHeldKeys = new[] { true, false, false, false };
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                double now = Time.realtimeSinceStartupAsDouble;
                float ms = (float)((now - last) * 1000.0), step = Time.unscaledDeltaTime * 1000f;
                last = now;
                if (!mover.IsMoving) continue;
                wall.Add(ms);
                stepErr.Add(Mathf.Abs(step - frameMs));
                mom.Add(mover.ShownMomentum);
                if (ms > frameMs * 1.5f)
                {
                    dropped++;
                    if (dropped <= 6) lines.AppendLine("  " + (now - t0).ToString("0.00") + "s a " + ms.ToString("0.0") + " ms frame (step " + step.ToString("0.0") + ")");
                }
                if (FrameTimingManager.GetLatestTimings(1, ft) > 0)
                {
                    if (ft[0].gpuFrameTime > 0) gpu.Add((float)ft[0].gpuFrameTime);
                    if (ft[0].cpuMainThreadFrameTime > 0) main.Add((float)ft[0].cpuMainThreadFrameTime);
                    ulong p = ft[0].cpuTimePresentCalled;
                    if (p > 0 && lastPresent > 0 && p > lastPresent)
                    {
                        float presentMs = (float)((p - lastPresent) * 1000.0 / FrameTimingManager.GetCpuTimerFrequency());
                        presErr.Add(Mathf.Abs(step - presentMs));
                    }
                    if (p > 0) lastPresent = p;
                }
            }
            CardinalMover.TestHeldKeys = new bool[4];
            string Stat(List<float> v)
            {
                if (v.Count == 0) return "none";
                v.Sort();
                return "median " + v[v.Count / 2].ToString("0.00") + ", p95 " + v[(int)(v.Count * 0.95f)].ToString("0.00") + ", max " + v[v.Count - 1].ToString("0.00");
            }
            float avgMom = 0f; foreach (var m in mom) avgMom += m; avgMom /= Mathf.Max(1, mom.Count);
            // The judder a moving runner shows: its speed times how far the time step strays from the screen's frame.
            stepErr.Sort();
            float p95Err = stepErr.Count > 0 ? stepErr[(int)(stepErr.Count * 0.95f)] : 0f;
            float speed = mover.moveSpeed * avgMom;
            Out("runner " + runner + " zoom " + zoom + ": " + wall.Count + " moving frames at momentum " + avgMom.ToString("0.00") + " (" + speed.ToString("0.0") + " m/s) | frame " + Stat(wall)
                + " ms | dropped (over 1.5 frames) " + dropped + " | time step off the " + frameMs.ToString("0.00") + " ms frame by " + Stat(stepErr) + " ms (judder about " + (speed * p95Err).ToString("0.0") + " mm at p95)"
                + " | time step vs present interval off by " + Stat(presErr) + " ms | GPU " + Stat(gpu) + " | CPU main " + Stat(main) + " | GCs " + (System.GC.CollectionCount(0) - gc0));
            if (lines.Length > 0) Out(lines.ToString().TrimEnd());
        }

        IEnumerator Record(MazeWorld w, int skin, int runner, float secs)
        {
            var mover = w.mover;
            var rng = new System.Random(skin * 100 + runner);
            var held = new[] { true, false, false, false };
            var turnR = new[] { true, true, false, false };
            var turnB = new[] { true, false, true, false };
            var turnL = new[] { true, false, false, true };
            var frames = new List<float>();
            var gpu = new List<float>();
            var main = new List<float>();
            var ft = new FrameTiming[3];
            var lines = new System.Text.StringBuilder();
            int gc0 = System.GC.CollectionCount(0), gcPrev = gc0, moving = 0, over20 = 0, over33 = 0, over50 = 0;
            double t0 = Time.realtimeSinceStartupAsDouble, last = t0;
            float stopped = 0f;
            // The camera: how far it is from the runner (it only changes when its wall check pulls it in: a jump of the
            // whole view); the cloth: its steps' time each frame.
            var cam = FindAnyObjectByType<ThirdPersonCamera>();
            float camDist = -1f; int camJumps = 0;
            var cloth = new List<float>(); int clothSteps = 0, clothFrames = 0, stepChanges = 0, lastSteps = -1;
            CapeCloth.TestTiming = true;
            double nextShift = t0 + 2.5;
            while (Time.realtimeSinceStartupAsDouble - t0 < secs)
            {
                if (Time.realtimeSinceStartupAsDouble > nextShift) { nextShift += 2.5; mover.ShiftTo((w.universes.Current + 1) % w.universes.ActiveCount); }
                bool[] keys = held;
                if (!mover.IsMoving)
                {
                    stopped += Time.unscaledDeltaTime;
                    if (stopped > 0.2f) { int k = rng.Next(3); keys = k == 0 ? turnR : k == 1 ? turnB : turnL; stopped = 0f; }
                }
                else stopped = 0f;
                CardinalMover.TestHeldKeys = keys;
                FrameTimingManager.CaptureFrameTimings();
                CapeCloth.TestMs = 0.0; CapeCloth.TestSteps = 0;
                yield return null;
                if (CapeCloth.TestSteps > 0)
                {
                    cloth.Add((float)CapeCloth.TestMs); clothSteps += CapeCloth.TestSteps; clothFrames++;
                    if (lastSteps >= 0 && CapeCloth.TestSteps != lastSteps) stepChanges++;
                    lastSteps = CapeCloth.TestSteps;
                }
                if (cam != null && cam.target != null)
                {
                    float dist = Vector3.Distance(cam.transform.position, cam.target.position);
                    if (camDist >= 0f && Mathf.Abs(dist - camDist) > 0.5f)
                    {
                        camJumps++;
                        if (camJumps <= 8) lines.AppendLine("  " + (Time.realtimeSinceStartupAsDouble - t0).ToString("0.00") + "s camera distance " + camDist.ToString("0.0") + " -> " + dist.ToString("0.0") + " m");
                    }
                    camDist = dist;
                }
                double now = Time.realtimeSinceStartupAsDouble;
                float ms = (float)((now - last) * 1000.0);
                last = now;
                frames.Add(ms);
                if (mover.IsMoving) moving++;
                int got = (int)FrameTimingManager.GetLatestTimings(3, ft);
                if (got > 0)
                {
                    if (ft[0].gpuFrameTime > 0) gpu.Add((float)ft[0].gpuFrameTime);
                    if (ft[0].cpuMainThreadFrameTime > 0) main.Add((float)ft[0].cpuMainThreadFrameTime);
                }
                int gc = System.GC.CollectionCount(0);
                if (ms > 20f)
                {
                    over20++; if (ms > 33f) over33++; if (ms > 50f) over50++;
                    var l = new System.Text.StringBuilder("  " + (now - t0).ToString("0.00") + "s " + ms.ToString("0.0") + " ms");
                    if (gc != gcPrev) l.Append(" GC");
                    l.Append(" | moving " + mover.IsMoving + ", dim " + w.universes.Current + " | last frames' timings (newest first):");
                    for (int i = 0; i < got; i++)
                        l.Append(" [cpu " + ft[i].cpuFrameTime.ToString("0.0") + " main " + ft[i].cpuMainThreadFrameTime.ToString("0.0") + " render " + ft[i].cpuRenderThreadFrameTime.ToString("0.0")
                                 + " wait " + ft[i].cpuMainThreadPresentWaitTime.ToString("0.0") + " gpu " + ft[i].gpuFrameTime.ToString("0.0") + "]");
                    lines.AppendLine(l.ToString());
                }
                gcPrev = gc;
            }
            CardinalMover.TestHeldKeys = new bool[4];
            string Stat(List<float> v)
            {
                if (v.Count == 0) return "none";
                v.Sort();
                return "median " + v[v.Count / 2].ToString("0.0") + ", p95 " + v[(int)(v.Count * 0.95f)].ToString("0.0") + ", p99 " + v[(int)(v.Count * 0.99f)].ToString("0.0") + ", max " + v[v.Count - 1].ToString("0.0");
            }
            CapeCloth.TestTiming = false;
            string clothLine = clothFrames > 0 ? " | cloth " + Stat(cloth) + " ms, " + (clothSteps / (float)clothFrames).ToString("0.00") + " steps a frame, the count changing on " + stepChanges + " frames" : " | no cloth";
            Out("map " + skin + ", runner " + runner + ": " + frames.Count + " frames (" + moving + " moving) | frame " + Stat(frames) + " ms | over 20 ms " + over20 + ", over 33 " + over33 + ", over 50 " + over50
                + " | GPU " + Stat(gpu) + " | CPU main " + Stat(main) + " | GCs " + (System.GC.CollectionCount(0) - gc0)
                + " | camera jumps " + camJumps + clothLine);
            if (lines.Length > 0) Out(lines.ToString().TrimEnd());
        }
    }
}
