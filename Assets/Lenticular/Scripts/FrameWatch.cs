using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>
    /// A frame recorder for catching a hitch in real play (2026-12-02: the owner saw the whole maze jerk now and then while
    /// running straight with certain runners, the runner steady on screen, worse the faster; the editor and the automatic
    /// HitchTest never showed it). F10 starts it (a small red dot in the top-left corner while it runs) and F10 again stops
    /// it and writes framewatch.txt beside the save files. It does nothing until F10 is pressed, and it saves nothing else.
    ///
    /// Every frame: the wall-clock interval, the game's time step, the CPU's and GPU's times and when the frame was
    /// presented (FrameTimingManager: only in a build with frame timing stats), garbage collections, the cloth's own cost,
    /// how far the runner moved against how far it should have at its speed, and how far the camera moved. A jerk is
    /// either a long frame (time missing) or a jump in the runner's place (a skip): the file lists every frame that's
    /// either, with the frames around it.
    /// </summary>
    public class FrameWatch : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("Frame Watch");
            DontDestroyOnLoad(go);
            go.AddComponent<FrameWatch>();
        }

        struct Frame
        {
            public double at;           // wall clock
            public float wall, step;    // ms: the interval, the game's time step
            public float cpu, main, gpu, present;   // ms (FrameTiming; present: since the last present)
            public float cloth;         // ms
            public float ran, expected; // m: the runner's move, and its speed x the step
            public float cam;           // m: the camera's move
            public float momentum;
            public bool moving, turning, gc;
            public int runner, zoom;
        }

        bool _on, _f10Was;
        readonly List<Frame> _frames = new List<Frame>();
        double _last;
        ulong _lastPresent;
        int _gc;
        Vector3 _lastRunner, _lastCam;
        MazeWorld _world;
        ThirdPersonCamera _cam;
        readonly FrameTiming[] _ft = new FrameTiming[1];
        Texture2D _dot;

        void Update()
        {
            var kb = Keyboard.current;
            bool f10 = kb != null && kb.f10Key.isPressed, pressed = f10 && !_f10Was;   // (held-state edge, like KeyBindings)
            _f10Was = f10;
            if (pressed)
            {
                if (_on) Stop(); else Begin();
            }
            if (!_on) return;
            if (_frames.Count > 60 * 60 * 5) { Stop(); return; }   // (five minutes at most)
            Record();
        }

        void Begin()
        {
            _on = true;
            _frames.Clear();
            _last = Time.realtimeSinceStartupAsDouble;
            _lastPresent = 0;
            _gc = System.GC.CollectionCount(0);
            _world = FindAnyObjectByType<MazeWorld>();
            _cam = FindAnyObjectByType<ThirdPersonCamera>();
            if (_world != null) _lastRunner = _world.mover.transform.position;
            if (_cam != null) _lastCam = _cam.transform.position;
            CapeCloth.TestTiming = true;
            CapeCloth.TestMs = 0;
        }

        void Record()
        {
            // (Runs in Update, so this reads last frame's finished place and costs: each record is the frame just shown.)
            double now = Time.realtimeSinceStartupAsDouble;
            var f = new Frame { at = now, wall = (float)((now - _last) * 1000.0), step = Time.unscaledDeltaTime * 1000f };
            _last = now;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _ft) > 0)
            {
                f.cpu = (float)_ft[0].cpuFrameTime; f.main = (float)_ft[0].cpuMainThreadFrameTime; f.gpu = (float)_ft[0].gpuFrameTime;
                ulong p = _ft[0].cpuTimePresentCalled;
                if (p > 0 && _lastPresent > 0 && p > _lastPresent) f.present = (float)((p - _lastPresent) * 1000.0 / FrameTimingManager.GetCpuTimerFrequency());
                if (p > 0) _lastPresent = p;
            }
            f.cloth = (float)CapeCloth.TestMs; CapeCloth.TestMs = 0;
            int gc = System.GC.CollectionCount(0);
            f.gc = gc != _gc; _gc = gc;
            if (_world == null) _world = FindAnyObjectByType<MazeWorld>();
            if (_cam == null) _cam = FindAnyObjectByType<ThirdPersonCamera>();
            if (_world != null)
            {
                var m = _world.mover;
                var pos = m.transform.position;
                f.ran = (pos - _lastRunner).magnitude;
                f.expected = m.CurrentSpeed * Time.deltaTime;
                f.moving = m.IsMoving; f.turning = m.IsTurning;
                f.momentum = m.ShownMomentum;
                f.runner = _world.ShownRunner;
                _lastRunner = pos;
            }
            if (_cam != null)
            {
                f.cam = (_cam.transform.position - _lastCam).magnitude;
                f.zoom = _cam.ZoomLevel;
                _lastCam = _cam.transform.position;
            }
            _frames.Add(f);
        }

        void Stop()
        {
            _on = false;
            CapeCloth.TestTiming = false;
            try { Write(); } catch (System.Exception e) { Debug.LogWarning("[FrameWatch] " + e.Message); }
        }

        void Write()
        {
            var sb = new System.Text.StringBuilder();
            double refresh = Screen.currentResolution.refreshRateRatio.value;
            float frameMs = refresh > 1 ? (float)(1000.0 / refresh) : 16.667f;
            sb.AppendLine("frame watch: " + _frames.Count + " frames | screen " + Screen.width + "x" + Screen.height + " " + Screen.fullScreenMode + " at " + refresh.ToString("0.##") + " Hz, vSync "
                + QualitySettings.vSyncCount + ", target fps " + Application.targetFrameRate + " | " + SystemInfo.graphicsDeviceName + " | frame timing stats " + FrameTimingManager.IsFeatureEnabled()
                + " | MSAA level " + GameSettings.AntiAliasing + ", shadows level " + GameSettings.Shadows + ", scale " + GameSettings.RenderScale + "%");
            // The notable frames: long (time missing), or the runner skipping (moved well off what its speed says, running straight).
            var notable = new SortedSet<int>();
            int longF = 0, skips = 0, gcs = 0;
            for (int i = 1; i < _frames.Count; i++)
            {
                var f = _frames[i];
                bool isLong = f.wall > frameMs * 1.4f || Mathf.Abs(f.step - frameMs) > 2f;
                bool skip = f.moving && !f.turning && f.expected > 0.01f && (f.ran > f.expected * 1.35f || f.ran < f.expected * 0.65f);
                if (isLong) longF++;
                if (skip) skips++;
                if (f.gc) gcs++;
                if (isLong || skip || f.gc) for (int k = System.Math.Max(1, i - 2); k <= System.Math.Min(_frames.Count - 1, i + 2); k++) notable.Add(k);
            }
            sb.AppendLine("long frames " + longF + ", runner skips " + skips + ", GCs " + gcs + " (frame time " + frameMs.ToString("0.00") + " ms)");
            sb.AppendLine("frame\tt(s)\twall\tstep\tpresent\tcpu\tmain\tgpu\tcloth\tran(mm)\texpect(mm)\tcam(mm)\tmom\trunner\tzoom\tflags");
            int prev = -10;
            foreach (int i in notable)
            {
                if (i != prev + 1) sb.AppendLine("...");
                prev = i;
                var f = _frames[i];
                string flags = (f.gc ? "GC " : "") + (f.turning ? "turning " : "") + (f.moving ? "" : "still ")
                    + (f.wall > frameMs * 1.4f ? "LONG " : "") + (f.moving && !f.turning && f.expected > 0.01f && (f.ran > f.expected * 1.35f || f.ran < f.expected * 0.65f) ? "SKIP" : "");
                sb.AppendLine(i + "\t" + (f.at - _frames[0].at).ToString("0.000") + "\t" + f.wall.ToString("0.0") + "\t" + f.step.ToString("0.0") + "\t" + f.present.ToString("0.0") + "\t" + f.cpu.ToString("0.0")
                    + "\t" + f.main.ToString("0.0") + "\t" + f.gpu.ToString("0.0") + "\t" + f.cloth.ToString("0.00") + "\t" + (f.ran * 1000).ToString("0") + "\t" + (f.expected * 1000).ToString("0")
                    + "\t" + (f.cam * 1000).ToString("0") + "\t" + f.momentum.ToString("0.00") + "\t" + f.runner + "\t" + f.zoom + "\t" + flags);
            }
            var path = System.IO.Path.Combine(Application.persistentDataPath, "framewatch.txt");
            System.IO.File.WriteAllText(path, sb.ToString());
            Debug.Log("[FrameWatch] wrote " + path);
        }

        void OnGUI()
        {
            if (!_on || Event.current.type != EventType.Repaint) return;
            if (_dot == null) { _dot = new Texture2D(1, 1); _dot.SetPixel(0, 0, new Color(1f, 0.15f, 0.12f)); _dot.Apply(); }
            GUI.depth = -200;
            GUI.DrawTexture(new Rect(6, 6, 10, 10), _dot);
        }
    }
}
