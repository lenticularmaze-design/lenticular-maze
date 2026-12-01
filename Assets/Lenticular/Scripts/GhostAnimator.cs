using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    /// <summary>
    /// Animates the clay Ghost runner like a stop-motion puppet: everything updates in steps, 12 times a second (as if
    /// each frame were posed by hand). It floats with its hem just over the ground, bobbing a little and swaying; its
    /// lower robe and the points of its mantle ripple, more the further down they are; its clay surface "boils" slightly
    /// from frame to frame. Moving, it leans in, the ripples quicken and its lower robe trails behind.
    /// The robe (with its hood and the void inside) is one mesh, a copy of the Ghost model, reshaped each step from its
    /// shape at rest. (The fog round its base is not stop-motion: see GhostFog.)
    /// Reshaping must stay cheap, or every 12th of a second one frame runs long and the maze stutters as you move: so
    /// all that can be is worked out once, for every ghost (<see cref="Rig"/>): each point's ripple angles, how far it
    /// flexes, and a few ready-made boils (the clay's noise, the costly part) to pick from, so a step is only sums.
    /// </summary>
    public class GhostAnimator : MonoBehaviour
    {
        public Transform body;
        public MeshFilter robe;
        [Tooltip("Animation steps per second (stop-motion is usually 12, 'on twos').")]
        public float fps = 12f;
        public float hoverBase = 0.035f;
        public float hoverHeight = 0.025f;
        public float hoverSpeed = 1.6f;

        const float Shoulders = 1.55f;   // (above this nothing ripples: the hood and the void stay still)
        const int BoilFrames = 8;        // (ready-made boils, picked at random each step, never one twice running)
        const MeshUpdateFlags Upload = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        /// <summary>What each point of the robe needs for every step, worked out once from its shape at rest and shared
        /// by every ghost (they all wear the same model).</summary>
        sealed class Rig
        {
            public int count;
            public double sum;           // (a check that it is the same model)
            public Vector3[] rest;
            public Vector2[] dir;        // outward, level (x, z), unit length
            public Vector2[] flex;       // x: f², y: f^1.8 (f: 0 at the shoulders, 1 at the hem)
            public Vector4[] angles;     // sin, cos of its ripple's own angle; sin, cos of its lift's
            public Vector3[][] boil;     // BoilFrames boils: how far the clay shifts here in each
        }
        static Rig s_rig;

        CardinalMover _mover;
        RemoteRunner _remote;
        Mesh _mesh;
        Rig _rig;
        Vector3[] _verts;
        int _step = int.MinValue, _lastBoil = -1;
        float _phase, _lean, _trail;

        /// <summary>Take the robe's shape at rest and pose the first frame (call after assigning the parts).</summary>
        public void Init()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>(); // an online opponent's figure
            if (robe == null || robe.sharedMesh == null) return;
            _mesh = robe.sharedMesh;
            _mesh.MarkDynamic();
            _rig = RigFor(_mesh.vertices);
            _verts = new Vector3[_rig.count];
            var b = _mesh.bounds;
            b.Expand(new Vector3(0.8f, 0.4f, 0.8f));                // (room to ripple and trail: kept, never recalculated)
            _mesh.bounds = b;
            Pose(0f);
            Shape(0);
        }

        static Rig RigFor(Vector3[] rest)
        {
            double sum = 0;
            foreach (var v in rest) sum += v.x + 2.0 * v.y + 3.0 * v.z;
            if (s_rig != null && s_rig.count == rest.Length && s_rig.sum == sum) return s_rig;

            int n = rest.Length;
            var r = new Rig { count = n, sum = sum, rest = rest, dir = new Vector2[n], flex = new Vector2[n], angles = new Vector4[n], boil = new Vector3[BoilFrames][] };
            for (int i = 0; i < n; i++)
            {
                var p = rest[i];
                float f = Mathf.Clamp01((Shoulders - p.y) / Shoulders);
                f *= Mathf.Sqrt(f);                                   // (the hem moves most)
                r.flex[i] = new Vector2(f * f, Mathf.Pow(f, 1.8f));
                float len = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                r.dir[i] = len > 1e-4f ? new Vector2(p.x / len, p.z / len) : Vector2.zero;
                float a = Mathf.Atan2(p.x, p.z);
                float wave = 5f * a - 3f * p.y, lift = 3f * a + 2f * p.y;
                r.angles[i] = new Vector4(Mathf.Sin(wave), Mathf.Cos(wave), Mathf.Sin(lift), Mathf.Cos(lift));
            }
            // The boils move each point by where it is, never by its own surface direction: points shared across a
            // crease, with a normal for each side, must move together or the clay splits there.
            for (int k = 0; k < BoilFrames; k++)
            {
                var seed = new Vector3(ClayKit.Hash01(k * 3 + 1), ClayKit.Hash01(k * 3 + 2), ClayKit.Hash01(k * 3 + 3)) * 50f;
                var boil = r.boil[k] = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var q = rest[i] * 4f + seed;
                    boil[i] = new Vector3(ClayKit.Noise3(q), ClayKit.Noise3(q + new Vector3(17.3f, 0f, 0f)), ClayKit.Noise3(q + new Vector3(0f, 23.1f, 0f))) * 0.010f;
                }
            }
            return s_rig = r;
        }

        void Update()
        {
            if (_mesh == null) return;
            int step = Mathf.FloorToInt(Time.time * fps);
            if (step == _step) return; // hold the pose until the next stop-motion frame
            float dt = _step == int.MinValue ? 0f : Mathf.Min(0.25f, (step - _step) / fps);
            _step = step;

            bool moving = (_mover != null && _mover.IsMoving) || (_remote != null && _remote.IsMoving);
            _lean = Mathf.MoveTowards(_lean, moving ? 8f : 0f, 60f * dt);
            _trail = Mathf.MoveTowards(_trail, moving ? 1f : 0f, 4f * dt);
            _phase += dt * (moving ? 6.5f : 2.4f);

            Pose(step / fps);
            Shape(step);
        }

        void Pose(float t)
        {
            body.localPosition = new Vector3(0f, hoverBase + hoverHeight * Mathf.Sin(t * hoverSpeed), 0f);
            body.localRotation = Quaternion.Euler(_lean + 1.5f * Mathf.Sin(t * 1.7f), 2.5f * Mathf.Sin(t * 0.9f), 2f * Mathf.Sin(t * 1.3f + 1f));
        }

        /// <summary>Place every point of the robe for this frame, from its shape at rest.</summary>
        void Shape(int step)
        {
            // A different boil each frame: the clay shifts a hair between hand-posed frames.
            int k = (int)(ClayKit.Hash01(step * 7 + 3) * (BoilFrames - 1));
            if (_lastBoil >= 0 && k >= _lastBoil) k++;
            _lastBoil = k;

            var rest = _rig.rest; var boil = _rig.boil[k];
            var flex = _rig.flex; var dir = _rig.dir; var angles = _rig.angles;
            // (each point's ripple is sin(its angle + phase) and its lift cos(its angle - 0.7 phase): worked out from the
            // sines and cosines of each, so no point needs a sine of its own)
            float sp = Mathf.Sin(_phase), cp = Mathf.Cos(_phase);
            float sl = Mathf.Sin(0.7f * _phase), cl = Mathf.Cos(0.7f * _phase);
            float sway = 0.03f * Mathf.Sin(_phase * 0.8f), trail = 0.22f * _trail;   // (trailing behind: it faces +Z)
            for (int i = 0, n = _rig.count; i < n; i++)
            {
                var p = rest[i]; var o = boil[i];
                float x = p.x + o.x, y = p.y + o.y, z = p.z + o.z;
                float f2 = flex[i].x;
                if (f2 > 0f)
                {
                    var a = angles[i];
                    float ripple = 0.035f * f2 * (a.x * cp + a.y * sp);
                    var d = dir[i];
                    x += d.x * ripple + sway * f2;
                    z += d.y * ripple - trail * flex[i].y;
                    y += 0.025f * f2 * (a.w * cl + a.z * sl);
                }
                _verts[i] = new Vector3(x, y, z);
            }
            _mesh.SetVertices(_verts, 0, _rig.count, Upload);
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);   // (its own copy of the model)
        }
    }
}
