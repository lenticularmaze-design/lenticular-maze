using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A cloth cape (the Vampire's and the Knight's; also the Suit's jacket skirt, hung from his waist, and the Fairy's
    /// skirt of leaves, shaped in Blender and cut into leaves that swing on their own: restShape, leafColumns). It's a curved sheet hung from the shoulders, flaring toward the
    /// hem, with an outside and a lining (two sub-meshes): the Vampire's wraps round his back and sides, black lined in
    /// red; the Knight's hangs down his back with a ragged hem.
    ///
    /// Two ways to move. Animated (the Vampire's): every frame the sheet bends: the top stays pinned to the shoulders
    /// while the lower cape billows back and lifts as he strides, swings with each step, and ripples in waves running
    /// down its length; with "swing" on, the hem also trails the body's real movement (see <see cref="ClothLag"/>).
    /// Simulated (the Knight's): the cape is real cloth: points joined by threads that can't stretch, pinned along the
    /// top to the shoulders, pulled down by their weight and held back by the air, kept out of the body and limbs
    /// (<see cref="colliders"/>). So it hangs down his back standing still, streams out behind as he runs, swings out
    /// round a corner, swings forward when he stops and settles; his legs push it back as they stride.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    [DefaultExecutionOrder(150)] // (after the animators have posed the body for this frame)
    public class CapeCloth : MonoBehaviour
    {
        [Header("Shape (metres, in the cape's own space; the body is in front, toward +Z)")]
        public float length = 1.42f;
        public float topHalfWidth = 0.33f, hemHalfWidth = 0.43f;
        public float topDepth = 0.2f, hemDepth = 0.3f;
        [Tooltip("How far in front of the cape's pivot the body's centre is.")]
        public float bodyCentre = 0.15f;
        [Tooltip("How far round the body the cape wraps on each side, in degrees (90 = to the sides).")]
        public float wrap = 100f;
        public int columns = 16, rows = 14;
        [Tooltip("Soft folds down the cloth: how many across it, and how deep (metres).")]
        public float folds = 7f, foldDepth = 0.012f;
        [Tooltip("Points cut into the hem (0: a straight hem), and how far up the cuts between them go (a share of the length).")]
        public int dags;
        public float dagDepth = 0.07f;
        [Tooltip("How far the top gathers in (1: not at all; a cape gathers in round the shoulders).")]
        public float gather = 0.88f;
        [Tooltip("How far the hem hangs back from its rest shape standing still (metres).")]
        public float droop = 0.02f;
        [Tooltip("How far the side edges turn out toward the hem (metres): a jacket's open fronts.")]
        public float edgeFlare;

        [Header("Motion (animated)")]
        public float billow = 0.38f;     // how far the hem streams back at full stride
        public float lift = 0.16f;       // how far the hem rises at full stride
        public float ripple = 0.045f;    // wave size running down the cloth
        public float sway = 0.07f;       // side-to-side swing with each step
        public float stepRate = 4.4f;    // steps per second while walking (matches the walk)

        [Header("Swing (the hem trailing the body's real movement: starts, stops, corners)")]
        [Tooltip("How much of that movement shows, 0-1 (0 = none: the cape only billows and ripples with the walk).")]
        public float swing;
        public float swingRate = 1.3f;     // swings per second
        public float swingDamping = 0.4f;  // lower = swings on for longer
        public float swingMax = 0.24f;     // the furthest the hem swings, in metres

        [Header("Cloth physics (in place of the animated motion)")]
        public bool simulate;
        [Tooltip("Air resistance, per second: how much the air holds the cloth back (more streams out further when running).")]
        public float drag = 1.4f;
        [Tooltip("How strongly the cloth keeps its drape over the back, per second: at the top, and at the hem (the hem moves freely).")]
        public float holdTop = 9f, holdHem = 0.35f;
        public int iterations = 5;
        [Tooltip("The furthest the hem may swing from where it hangs standing still (metres; less toward the top; 0: no limit). For stiff cloth, a jacket's skirt: it never flies up like a cape at a sharp corner.")]
        public float reach;
        [Tooltip("How far the cloth keeps off the body (metres).")]
        public float thickness = 0.02f;
        [Tooltip("Parts of the body the cloth can't pass through.")]
        public Capsule[] colliders;

        [Header("A shape given point by point (in place of the hanging ellipse)")]
        [Tooltip("Where each point rests, row by row from the top (rows + 1 rows of columns + 1 points), in the cloth's own space: a shape made in Blender (the Fairy's skirt of leaves). Set before Build().")]
        public Vector3[] restShape;
        [Tooltip("With a rest shape: the points across are leaves of this many quads each (columns + 1 = leaves × (leafColumns + 1)), not joined to one another, so each leaf swings on its own; 0: one sheet.")]
        public int leafColumns;

        /// <summary>A rounded body part between two points on two joints (the same joint twice: a ball).</summary>
        [System.Serializable]
        public struct Capsule
        {
            public Transform a, b;
            public Vector3 fromA, fromB;   // in those joints' own space
            public float radius;
            public Capsule(Transform a, Vector3 fromA, Transform b, Vector3 fromB, float radius)
            {
                this.a = a; this.b = b; this.fromA = fromA; this.fromB = fromB; this.radius = radius;
            }
        }

        ClothLag _lag;
        CardinalMover _mover;
        RemoteRunner _remote;
        Transform _body;
        Mesh _mesh;
        Vector3[] _rest, _verts;
        float[] _u, _v;
        float _amp;
        int _cols, _rows;

        // The simulation (world space): each point of one side, where it was a step ago, how freely it moves (0: pinned).
        Vector3[] _p, _prev, _drape, _pinFrom;
        float[] _free, _hold;
        int[] _ca, _cb;
        float[] _len, _stiff;
        float[] _tether;   // how far each point may be from the top of its column (the cloth's length down to it)
        bool _simStarted, _given;
        Vector3 _lastPivot;
        Vector3 _lastRoot; bool _rootSeen;   // the runner's own place last frame (the cloth is carried with it: see SimulateSteps)
        float _avgDt, _lastH;   // (the frame time smoothed; the length of the last step taken)
        Vector3[] _capA, _capB;
        float[] _capR;

        void Awake() => Build();

        /// <summary>Make the cloth sheet (two sides: outside and lining).</summary>
        public void Build()
        {
            _cols = Mathf.Max(2, columns);
            _rows = Mathf.Max(2, rows);
            int perSide = (_cols + 1) * (_rows + 1);
            bool given = restShape != null && restShape.Length == perSide;
            if (restShape != null && !given)
                Debug.LogWarning($"CapeCloth: the rest shape has {restShape.Length} points, not {perSide}; hanging the ellipse instead.");
            _rest = new Vector3[perSide * 2];
            _verts = new Vector3[perSide * 2];
            _u = new float[perSide * 2];
            _v = new float[perSide * 2];
            var uv = new Vector2[perSide * 2];
            for (int side = 0; side < 2; side++)
            for (int j = 0; j <= _rows; j++)
            for (int i = 0; i <= _cols; i++)
            {
                int k = side * perSide + j * (_cols + 1) + i;
                float u = (float)i / _cols, v = (float)j / _rows;
                _rest[k] = given ? restShape[j * (_cols + 1) + i] : RestPoint(u, v * HemLength(u));
                _u[k] = u; _v[k] = v;
                uv[k] = given && leafColumns > 0 ? new Vector2((float)(i % (leafColumns + 1)) / leafColumns, 1f - v) : new Vector2(u, 1f - v);
            }
            var outer = new int[_cols * _rows * 6];
            var inner = new int[_cols * _rows * 6];
            int t = 0;
            for (int j = 0; j < _rows; j++)
            for (int i = 0; i < _cols; i++)
            {
                if (!SameLeaf(i, i + 1)) continue;   // (between two leaves: no cloth)
                int a = j * (_cols + 1) + i, b = a + 1, c = a + _cols + 1, d = c + 1;
                // Outside faces away from the body; the lining (second copy) faces the other way.
                outer[t] = a; outer[t + 1] = b; outer[t + 2] = c;
                outer[t + 3] = b; outer[t + 4] = d; outer[t + 5] = c;
                inner[t] = perSide + a; inner[t + 1] = perSide + c; inner[t + 2] = perSide + b;
                inner[t + 3] = perSide + b; inner[t + 4] = perSide + c; inner[t + 5] = perSide + d;
                t += 6;
            }
            if (t < outer.Length) { System.Array.Resize(ref outer, t); System.Array.Resize(ref inner, t); }
            _given = given;
            // (Built again with another shape: the first sheet goes.)
            if (_mesh != null) { if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh); }
            _mesh = new Mesh { name = "CapeCloth" };
            _mesh.MarkDynamic();
            // Simulated cloth starts in its drape (the folds it hangs in standing still); animated cloth bends from its rest shape.
            if (simulate)
            {
                _drape = new Vector3[perSide];
                for (int k = 0; k < perSide; k++) _drape[k] = Drape(k);
                for (int k = 0; k < perSide; k++) { _verts[k] = _drape[k]; _verts[k + perSide] = _drape[k]; }
                BuildThreads();
            }
            else System.Array.Copy(_rest, _verts, _rest.Length);
            _mesh.vertices = _verts;
            _mesh.uv = uv;
            // Where each point hangs at rest (the Knight's watercolour paint is fixed to the cloth there, so it doesn't swim as the cape moves).
            _mesh.SetUVs(1, new System.Collections.Generic.List<Vector3>(_verts));
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(outer, 0);
            _mesh.SetTriangles(inner, 1);
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            _simStarted = false;
        }

        /// <summary>Are these two columns of points in the same leaf (always, for a sheet that isn't cut into leaves)?</summary>
        bool SameLeaf(int i0, int i1) => leafColumns <= 0 || restShape == null || i0 / (leafColumns + 1) == i1 / (leafColumns + 1);

        /// <summary>Where a point of the hanging cape rests: an ellipse round the body, widening toward the hem.</summary>
        Vector3 RestPoint(float u, float v)
        {
            float ease = Mathf.Pow(v, 0.8f);
            float rx = Mathf.Lerp(topHalfWidth, hemHalfWidth, ease);
            float rz = Mathf.Lerp(topDepth, hemDepth, ease);
            float a = (u * 2f - 1f) * wrap * Mathf.Deg2Rad; // 0 = straight down the back
            // Near the top it gathers in round the shoulders a little.
            float g = Mathf.Lerp(gather, 1f, Mathf.Clamp01(v * 4f));
            return new Vector3(Mathf.Sin(a) * rx * g, -v * length, bodyCentre - Mathf.Cos(a) * rz * g);
        }

        /// <summary>How far down the cloth runs at u across it (a share of its length): with dags, the hem is cut into points.</summary>
        float HemLength(float u)
        {
            if (dags <= 0) return 1f;
            float f = u * dags % 1f;
            float notch = 1f - Mathf.Abs(2f * f - 1f);            // 0 at each point, 1 in each cut between them
            int idx = Mathf.Min(dags - 1, (int)(u * dags));
            float jag = 0.65f + 0.35f * ((idx * 7919) % 13) / 12f; // (cuts of slightly different depths)
            return 1f - dagDepth * Mathf.Pow(notch, 1.3f) * jag;
        }

        /// <summary>Where point k hangs standing still: its rest place, in soft folds, the side edges turned out (edgeFlare),
        /// the lower cloth dropping back a touch.</summary>
        Vector3 Drape(int k)
        {
            if (_given) return _rest[k];   // (a shape given point by point already hangs as it should)
            float u = _u[k], v = _v[k];
            float a = (u * 2f - 1f) * wrap * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
            float fold = Mathf.Sin(u * Mathf.PI * folds) * foldDepth * Mathf.Clamp01(v * 3f);
            if (edgeFlare != 0f)
                fold += edgeFlare * Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 1f, Mathf.Abs(2f * u - 1f))), 1.6f) * Mathf.Pow(v, 1.1f);
            var p = _rest[k] + outward * fold;
            p.z -= v * Mathf.Sqrt(v) * droop;
            return p;
        }

        /// <summary>The threads joining the points (along, across, on the diagonal, and every second point to stiffen it a little).</summary>
        void BuildThreads()
        {
            int n = _cols + 1, perSide = n * (_rows + 1);
            var a = new System.Collections.Generic.List<int>();
            var b = new System.Collections.Generic.List<int>();
            var s = new System.Collections.Generic.List<float>();
            void Join(int i0, int j0, int i1, int j1, float stiff)
            {
                if (i1 < 0 || i1 > _cols || j1 < 0 || j1 > _rows || !SameLeaf(i0, i1)) return;
                a.Add(j0 * n + i0); b.Add(j1 * n + i1); s.Add(stiff);
            }
            for (int j = 0; j <= _rows; j++)
            for (int i = 0; i <= _cols; i++)
            {
                Join(i, j, i + 1, j, 1f);
                Join(i, j, i, j + 1, 1f);
                Join(i, j, i + 1, j + 1, 0.7f);
                Join(i + 1, j, i, j + 1, 0.7f);
                Join(i, j, i + 2, j, 0.18f);
                Join(i, j, i, j + 2, 0.18f);
            }
            _ca = a.ToArray(); _cb = b.ToArray(); _stiff = s.ToArray();
            _len = new float[_ca.Length];
            for (int c = 0; c < _ca.Length; c++) _len[c] = Vector3.Distance(_drape[_ca[c]], _drape[_cb[c]]);
            _free = new float[perSide];
            _hold = new float[perSide];
            _tether = new float[perSide];
            for (int k = 0; k < perSide; k++)
            {
                int j = k / n;
                _free[k] = j == 0 ? 0f : 1f;
                _hold[k] = Mathf.Lerp(holdTop, holdHem, Mathf.Sqrt(_v[k])) * (1f - _v[k] * 0.3f);
                _tether[k] = j == 0 ? 0f : _tether[k - n] + Vector3.Distance(_drape[k], _drape[k - n]);
            }
            _p = new Vector3[perSide];
            _prev = new Vector3[perSide];
            _pinFrom = new Vector3[n];
        }

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            var rig = GetComponentInParent<KnightAnimator>();
            _body = rig != null ? rig.transform : transform.root;
        }

        void LateUpdate()
        {
            if (_mesh == null) return;
            // Walking? (The Skins preview, with no player, walks in place like the rest of the rig.)
            bool walking = _mover != null ? _mover.IsMoving : _remote == null || _remote.IsMoving;
            _amp = Mathf.MoveTowards(_amp, walking ? 1f : 0f, Time.deltaTime * 2.2f);
            if (simulate) { Simulate(Time.deltaTime); return; }
            float time = Time.time;
            float step = Mathf.Sin(time * stepRate * Mathf.PI * 0.5f);
            int perSide = _rest.Length / 2;

            // The hem's swing: how far it's trailing where it would hang, in the cape's own space.
            Vector3 hang = Vector3.zero;
            if (swing > 0f)
            {
                var hem = transform.TransformPoint(new Vector3(0f, -length, bodyCentre - hemDepth));
                hang = transform.InverseTransformVector(_lag.Step(hem, swingRate, swingDamping, swingMax, Time.deltaTime)) * swing;
                hang.z = Mathf.Min(hang.z, 0.03f);          // (never forward, through the legs)
                hang.y = Mathf.Clamp(hang.y, -0.02f, 0.05f);
            }

            for (int k = 0; k < perSide; k++)
            {
                float u = _u[k], v = _v[k];
                float w = v * Mathf.Sqrt(v);                  // the top is pinned; the hem moves most
                float back = Mathf.Cos((u * 2f - 1f) * wrap * Mathf.Deg2Rad); // 1 at the back, less round the sides
                var p = _rest[k];

                // Streaming back and lifting with the stride (more at the back than at the sides).
                p.z -= w * (billow * _amp * (0.55f + 0.45f * back) + 0.02f);
                p.y += w * lift * _amp * (0.5f + 0.5f * back);
                // Swinging with each step, the hem lagging behind the shoulders.
                p.x += w * sway * _amp * Mathf.Sin(time * stepRate * Mathf.PI * 0.5f - v * 1.6f);
                // Ripples running down the cloth (gentle stirring when standing).
                float wave = Mathf.Sin((v * 2.2f - time * (0.6f + 1.4f * _amp)) * Mathf.PI * 2f + u * 5f);
                float fold = Mathf.Sin(u * Mathf.PI * folds) * foldDepth * Mathf.Clamp01(v * 3f); // soft vertical folds
                var outward = new Vector3(Mathf.Sin((u * 2f - 1f) * wrap * Mathf.Deg2Rad), 0f, -back);
                p += outward * (w * ripple * (0.35f + 0.65f * _amp) * wave + fold);
                p.y += w * 0.02f * _amp * step;
                p += hang * w;

                _verts[k] = p;
                _verts[k + perSide] = p; // the lining follows the outside exactly
            }
            _mesh.vertices = _verts;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        // ---------------- Cloth physics ----------------

        /// <summary>Hang every point where it drapes now (the first frame, or after the body was put somewhere else).</summary>
        void StartCloth()
        {
            var m = transform.localToWorldMatrix;
            for (int k = 0; k < _p.Length; k++) _p[k] = _prev[k] = m.MultiplyPoint3x4(_drape[k]);
            for (int i = 0; i < _pinFrom.Length; i++) _pinFrom[i] = _p[i];
            _lastPivot = transform.position;
            _simStarted = true;
            _lastH = 0f;
            _rootSeen = false;
        }

        // (HitchTest: the time all cloths' steps took this frame, and how many steps, counted only while TestTiming is on)
        internal static bool TestTiming;
        internal static double TestMs;
        internal static int TestSteps;

        void Simulate(float dt)
        {
            if (_p == null) return;
            long testStart = TestTiming ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
            SimulateSteps(dt);
            if (TestTiming) TestMs += (System.Diagnostics.Stopwatch.GetTimestamp() - testStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        void SimulateSteps(float dt)
        {
            // The first frame, or a jump (a restart, a new maze, a respawn): start again, hanging still.
            if (!_simStarted || (transform.position - _lastPivot).sqrMagnitude > 2.25f) StartCloth();
            _lastPivot = transform.position;

            // Carried with the runner (2026-12-02: the owner saw capes, jacket tails and the fairy's skirt make the view
            // stutter, worse the faster they ran). Simulated purely in the world, the cloth had to be dragged along by its
            // constraints: at 8 m/s the top moves 13 cm a frame, the free points chased it in two small steps, stretching
            // and snapping back (spikes of over 10 cm in a point's motion from one frame to the next, at a steady 60 fps), and
            // the leg colliders and the drape it's pulled toward sat where the body ends the frame, ahead of the cloth in
            // the first step. So every point moves with the runner first (its walk across the maze, not its bob or turns),
            // and the air rushing past is a force instead: drag on the runner's own speed, which is exactly what the world
            // drag did, so it streams back as before, without the lurch.
            Vector3 rootVel = Vector3.zero;
            var root = _mover != null ? _mover.transform : _remote != null ? _remote.transform : null;
            if (root != null)
            {
                Vector3 rp = root.position, move = _rootSeen ? rp - _lastRoot : Vector3.zero;
                _lastRoot = rp; _rootSeen = true;
                if (move.sqrMagnitude > 2.25f) move = Vector3.zero;   // (a jump: StartCloth deals with those)
                if (move != Vector3.zero)
                {
                    for (int k = 0; k < _p.Length; k++) { _p[k] += move; _prev[k] += move; }
                    for (int i = 0; i < _pinFrom.Length; i++) _pinFrom[i] += move;
                    if (dt > 1e-5f) rootVel = move / dt;
                }
            }
            if (dt > 1e-5f)
            {
                dt = Mathf.Min(dt, 0.05f);
                // Small steps (about 1/120 s), as many as the frame needs, counted from the frame time smoothed over the
                // last few frames: at a steady 60 Hz the count stays at two. (Counted from each frame's own time it flipped
                // between two and three on most frames, and as each step's motion is carried into the next as a
                // distance, every flip made the cloth lurch faster or slower: the owner saw the Gladiator's cloth make
                // the whole view stutter.)
                _avgDt = _avgDt > 0f ? Mathf.Lerp(_avgDt, dt, 0.1f) : dt;
                int steps = Mathf.Clamp(Mathf.CeilToInt(_avgDt / (1f / 120f) - 0.15f), 1, 6);
                if (TestTiming) TestSteps += steps;
                float h = dt / steps;
                // (the last step's motion carried on at this step's length, so a step of a different length doesn't
                // speed the cloth up or slow it down)
                float carry = _lastH > 0f ? h / _lastH : 1f;
                var m = transform.localToWorldMatrix;
                float scale = transform.lossyScale.y;
                ReadColliders();
                // With no one moving him (the Skins preview walks in place), the air blows past as if he were walking.
                Vector3 wind = root != null ? -rootVel : _body != null ? -_body.forward * (2.5f * _amp) : Vector3.zero;
                Vector3 gravity = Physics.gravity;
                float keep = Mathf.Exp(-drag * h);
                int n = _cols + 1;
                Vector3[] p = _p;
                int[] ca = _ca, cb = _cb;
                float[] free = _free, lengths = _len, stiff = _stiff, tether = _tether;
                for (int step = 1; step <= steps; step++)
                {
                    float f = (float)step / steps;
                    for (int k = 0; k < _p.Length; k++)
                    {
                        if (_free[k] == 0f)
                        {
                            // The top, pinned to the shoulders (carried smoothly from last frame's place to this one's).
                            _prev[k] = _p[k];
                            _p[k] = Vector3.Lerp(_pinFrom[k], m.MultiplyPoint3x4(_drape[k]), f);
                            continue;
                        }
                        Vector3 vel = (_p[k] - _prev[k]) * (step == 1 ? carry : 1f);
                        _prev[k] = _p[k];
                        _p[k] += vel * keep + (gravity + wind * drag) * (h * h);
                        // Keeping its drape: a pull back toward where it hangs (firm near the top, slight at the hem).
                        _p[k] += (m.MultiplyPoint3x4(_drape[k]) - _p[k]) * Mathf.Min(1f, _hold[k] * h);
                    }
                    for (int it = 0; it < iterations; it++)
                    {
                        // (Plain numbers, not Vector3 sums: these loops are the whole cost of a cape. The sums are the same.)
                        for (int c = 0; c < ca.Length; c++)
                        {
                            int a = ca[c], b = cb[c];
                            float wa = free[a], wb = free[b], sum = wa + wb;
                            if (sum == 0f) continue;
                            ref Vector3 pa = ref p[a];
                            ref Vector3 pb = ref p[b];
                            float dx = pb.x - pa.x, dy = pb.y - pa.y, dz = pb.z - pa.z;
                            float len = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
                            if (len < 1e-6f) continue;
                            float rest = lengths[c] * scale;
                            float s = stiff[c];
                            if (s < 0.5f && len < rest) s *= 0.5f;   // (the stiffening threads bend easier than they stretch: folds, not crumples)
                            float diff = (len - rest) / (len * sum) * s;
                            float ka = diff * wa, kb = diff * wb;
                            pa.x += dx * ka; pa.y += dy * ka; pa.z += dz * ka;
                            pb.x -= dx * kb; pb.y -= dy * kb; pb.z -= dz * kb;
                        }
                        // The cloth can't stretch: no point further from the top of its column than the cloth between them.
                        for (int k = n, col = 0; k < p.Length; k++)
                        {
                            ref Vector3 pk = ref p[k];
                            ref Vector3 top = ref p[col];
                            if (++col == n) col = 0;
                            float dx = pk.x - top.x, dy = pk.y - top.y, dz = pk.z - top.z;
                            float max = tether[k] * scale, d2 = dx * dx + dy * dy + dz * dz;
                            if (d2 <= max * max) continue;
                            float pull = max / (float)System.Math.Sqrt(d2);
                            pk.x = top.x + dx * pull; pk.y = top.y + dy * pull; pk.z = top.z + dz * pull;
                        }
                        if (it == iterations / 2) Collide(scale);
                    }
                    if (reach > 0f) Reach(m, scale);
                    Collide(scale);
                }
                for (int i = 0; i < n; i++) _pinFrom[i] = _p[i];
                _lastH = h;
            }
            // Into the mesh (the cape's own space; the lining follows the outside exactly).
            var toLocal = transform.worldToLocalMatrix;
            int perSide = _p.Length;
            for (int k = 0; k < perSide; k++)
            {
                var q = toLocal.MultiplyPoint3x4(_p[k]);
                _verts[k] = q;
                _verts[k + perSide] = q;
            }
            _mesh.vertices = _verts;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        /// <summary>Keep every point within reach of where it hangs (reach at the hem, less toward the top): at the limit it
        /// stops moving outward but can still slide along.</summary>
        void Reach(Matrix4x4 m, float scale)
        {
            int n = _cols + 1;
            for (int k = n; k < _p.Length; k++)
            {
                Vector3 home = m.MultiplyPoint3x4(_drape[k]);
                Vector3 d = _p[k] - home;
                float max = reach * scale * _v[k];
                float dist2 = d.sqrMagnitude;
                if (dist2 <= max * max) continue;
                Vector3 outDir = d / Mathf.Sqrt(dist2);
                Vector3 vel = _p[k] - _prev[k];
                float outward = Vector3.Dot(vel, outDir);
                _p[k] = home + outDir * max;
                _prev[k] = _p[k] - (outward > 0f ? vel - outDir * outward : vel);
            }
        }

        void ReadColliders()
        {
            int count = colliders != null ? colliders.Length : 0;
            if (_capA == null || _capA.Length != count) { _capA = new Vector3[count]; _capB = new Vector3[count]; _capR = new float[count]; }
            float scale = transform.lossyScale.y;
            for (int c = 0; c < count; c++)
            {
                var cap = colliders[c];
                if (cap.a == null) { _capR[c] = 0f; continue; }
                _capA[c] = cap.a.TransformPoint(cap.fromA);
                _capB[c] = (cap.b != null ? cap.b : cap.a).TransformPoint(cap.fromB);
                _capR[c] = cap.radius * scale;
            }
        }

        /// <summary>Push every point out of the body's parts.</summary>
        void Collide(float scale)
        {
            if (_capR == null) return;
            float gap = thickness * scale;
            Vector3[] p = _p;
            float[] free = _free;
            for (int c = 0; c < _capR.Length; c++)
            {
                float r = _capR[c];
                if (r <= 0f) continue;
                Vector3 a = _capA[c], ab = _capB[c] - a;
                float abLen2 = Mathf.Max(ab.sqrMagnitude, 1e-8f);
                float reach = r + gap;
                float abx = ab.x, aby = ab.y, abz = ab.z, per = 1f / abLen2, reach2 = reach * reach;
                for (int k = 0; k < p.Length; k++)
                {
                    if (free[k] == 0f) continue;
                    ref Vector3 pk = ref p[k];
                    // (Nearly every point is nowhere near: told with plain numbers.)
                    float t = ((pk.x - a.x) * abx + (pk.y - a.y) * aby + (pk.z - a.z) * abz) * per;
                    if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
                    float qx = a.x + abx * t, qy = a.y + aby * t, qz = a.z + abz * t;
                    float dx = pk.x - qx, dy = pk.y - qy, dz = pk.z - qz;
                    float dist2 = dx * dx + dy * dy + dz * dz;
                    if (dist2 >= reach2) continue;
                    Vector3 q = new Vector3(qx, qy, qz), d = new Vector3(dx, dy, dz);
                    float dist = Mathf.Sqrt(dist2);
                    Vector3 to = dist > 1e-6f ? q + d * (reach / dist) : q - _body.forward * reach;
                    // (a soft push: the cloth is moved aside, not thrown; and it drags a little on the body)
                    Vector3 moved = to - _p[k];
                    Vector3 slide = (_p[k] - _prev[k]) - Vector3.Project(_p[k] - _prev[k], moved);
                    _prev[k] += moved * 0.9f + slide * 0.15f;
                    _p[k] = to;
                }
            }
        }

        void OnDestroy() => ReleaseMesh();

        /// <summary>Free the sheet (it is this cloth's own).</summary>
        public void ReleaseMesh()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
