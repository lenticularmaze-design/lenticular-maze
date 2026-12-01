using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// One lane of traffic round a closed road (the Construction Site's block), driven as a queue
    /// (user's rule, 2026-11-26: vehicles never drive through each other). Each vehicle has its own
    /// cruising speed; it eases off for the corners and as it closes on the vehicle ahead, keeps a
    /// safe gap, and if that one is slower it settles in behind it rather than passing through it.
    /// The lane is simulated once a frame and shared by every dimension's copy of its vehicles (they
    /// read their places from it), so the traffic is the same in every dimension.
    /// </summary>
    public sealed class TrafficLane
    {
        public sealed class Car
        {
            public float u;        // metres travelled along the lane (its middle), in its direction of travel
            public float v;        // speed now (m/s)
            public float cruise;   // the speed it likes (m/s)
            public float length;   // nose to tail (m)
            public bool placed;
        }

        public readonly Vector3[] points;
        public readonly bool reverse;            // travels the path backwards (the other way round)
        public readonly float[] at;
        public readonly float total;
        readonly List<Car> _cars = new List<Car>();
        readonly float[] _slowAt;                // the speed limit at each stretch (slower through the corners)
        int _frame = -1;

        const float MinGap = 2.2f;       // bumper to bumper when queued (m)
        const float Headway = 1.1f;      // seconds of road it keeps ahead of it at speed
        const float Accel = 2.6f, Brake = 7f;

        static readonly Dictionary<string, TrafficLane> s_lanes = new Dictionary<string, TrafficLane>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_lanes.Clear();

        /// <summary>The lane along this path (shared: the same path and direction gives the same lane, and its traffic).</summary>
        public static TrafficLane For(Vector3[] path, bool reverse)
        {
            float len = 0f;
            for (int i = 0; i < path.Length; i++) len += Vector3.Distance(path[i], path[(i + 1) % path.Length]);
            string key = $"{path.Length}:{len:0.00}:{path[0].x:0.00},{path[0].z:0.00}:{reverse}";
            if (!s_lanes.TryGetValue(key, out var lane)) s_lanes[key] = lane = new TrafficLane(path, reverse);
            return lane;
        }

        TrafficLane(Vector3[] path, bool reverse)
        {
            points = path;
            this.reverse = reverse;
            int n = path.Length;
            at = new float[n + 1];
            for (int i = 0; i < n; i++) at[i + 1] = at[i] + Mathf.Max(1e-4f, Vector3.Distance(path[i], path[(i + 1) % n]));
            total = at[n];
            // Corners: how sharply the road turns at each point, and so how slow to take it (looking a little ahead).
            _slowAt = new float[n];
            for (int i = 0; i < n; i++)
            {
                var a = path[(i + n - 1) % n]; var b = path[i]; var c = path[(i + 1) % n];
                float bend = Vector3.Angle(b - a, c - b) / Mathf.Max(0.5f, Vector3.Distance(a, b) + Vector3.Distance(b, c)) * 2f;   // degrees a metre
                _slowAt[i] = Mathf.Lerp(12f, 4.5f, Mathf.InverseLerp(2f, 16f, bend));
            }
        }

        /// <summary>A vehicle's place in the lane (made the first time it's asked for).</summary>
        public Car CarAt(int slot, float startU, float cruise, float length)
        {
            while (_cars.Count <= slot) _cars.Add(new Car());
            var car = _cars[slot];
            if (!car.placed) { car.u = Mathf.Repeat(startU, total); car.v = cruise * 0.6f; car.cruise = cruise; car.length = length; car.placed = true; }
            return car;
        }

        /// <summary>The road's speed limit at a place (slower round the corners).</summary>
        float LimitAt(float u)
        {
            // (Looking 6 m ahead too, so it slows before the corner, not in it.)
            float l = float.MaxValue;
            for (float ahead = 0f; ahead <= 6f; ahead += 3f)
            {
                float s = PathPos(u + ahead);
                int i = Stretch(s);
                l = Mathf.Min(l, Mathf.Min(_slowAt[i], _slowAt[(i + 1) % _slowAt.Length]));
            }
            return l;
        }

        float PathPos(float u) => reverse ? Mathf.Repeat(total - u, total) : Mathf.Repeat(u, total);

        int Stretch(float s)
        {
            int lo = 0, hi = at.Length - 2;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (at[mid] <= s) lo = mid; else hi = mid - 1; }
            return lo;
        }

        /// <summary>Move everyone on, once a frame (whichever dimension's vehicle asks first).</summary>
        public void Step()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            int count = 0;
            foreach (var c in _cars) if (c.placed) count++;
            if (count == 0 || dt <= 0f) return;
            // Each car looks at the one ahead of it (the nearest further along), as things stand now, then all move.
            var next = new float[_cars.Count];
            for (int k = 0; k < _cars.Count; k++)
            {
                var me = _cars[k];
                if (!me.placed) continue;
                float gap = float.MaxValue, leadV = me.cruise;
                foreach (var other in _cars)
                {
                    if (other == me || !other.placed) continue;
                    float d = Mathf.Repeat(other.u - me.u, total);
                    float g = d - (me.length + other.length) / 2f;
                    if (d > 0f && g < gap) { gap = g; leadV = other.v; }
                }
                // The speed it can safely go: its own, the road's, and what leaves room to stop behind the one ahead.
                float want = Mathf.Min(me.cruise, LimitAt(me.u));
                if (gap < float.MaxValue)
                {
                    float room = Mathf.Max(0f, gap - MinGap);
                    float safe = Mathf.Min(room / Headway, Mathf.Sqrt(2f * Brake * room) + Mathf.Min(leadV, room));
                    want = Mathf.Min(want, Mathf.Max(safe, 0f));
                }
                float v = want > me.v ? Mathf.Min(want, me.v + Accel * dt) : Mathf.Max(want, me.v - Brake * dt);
                // (Never closer than the queueing gap, whatever happened: it stops short.)
                if (gap < float.MaxValue) v = Mathf.Min(v, Mathf.Max(0f, gap - MinGap * 0.6f) / dt);
                next[k] = v;
            }
            for (int k = 0; k < _cars.Count; k++)
            {
                var me = _cars[k];
                if (!me.placed) continue;
                me.v = next[k];
                me.u = Mathf.Repeat(me.u + me.v * dt, total);
            }
        }

        /// <summary>A point on the road, "u" metres along it (in the lane's direction of travel).</summary>
        Vector3 PointAt(float u)
        {
            float s = PathPos(u);
            int i = Stretch(s);
            float f = Mathf.Clamp01((s - at[i]) / (at[i + 1] - at[i]));
            return Vector3.Lerp(points[i], points[(i + 1) % points.Length], f);
        }

        /// <summary>
        /// Where a car's middle is and which way it faces. Like a real one, its front and back wheels both run on the
        /// road and it points from the back ones to the front ones, so round a corner its body stays on the road (a long
        /// lorry no longer swings its tail out across the corner; user's rule: nothing out there passes through anything else).
        /// </summary>
        public void Pose(Car car, out Vector3 position, out Vector3 facing)
        {
            float axle = Mathf.Max(0.8f, car.length * 0.3f);   // (half the wheelbase)
            Vector3 front = PointAt(car.u + axle), back = PointAt(car.u - axle), onRoad = PointAt(car.u);
            facing = front - back;
            // (Halfway between the line through its wheels and the road itself: its ends and its middle stray least.)
            var mid = (front + back) / 2f;
            position = mid + (onRoad - mid) * 0.5f;
        }
    }

    /// <summary>A vehicle driving in a TrafficLane: it reads its place from the lane each frame.</summary>
    public class TrafficDriver : MonoBehaviour
    {
        public TrafficLane lane;
        public int slot;
        public float startU, cruise = 8f;
        TrafficLane.Car _car;
        float _middle;   // (how far ahead of its origin its body's middle is, along its own +Z, in the parent's metres)

        void Start()
        {
            // Its length nose to tail and where its middle is, from its own shape (it faces +Z), in its own space.
            float lo = float.MaxValue, hi = float.MinValue;
            var toMe = transform.worldToLocalMatrix;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                var b = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : r.localBounds;
                var m = toMe * r.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    float z = m.MultiplyPoint3x4(corner).z;
                    lo = Mathf.Min(lo, z); hi = Mathf.Max(hi, z);
                }
            }
            float scale = transform.localScale.z;
            float length = lo < hi ? Mathf.Max(3f, (hi - lo) * scale) : 4.5f;
            _middle = lo < hi ? (hi + lo) / 2f * scale : 0f;
            if (lane != null) _car = lane.CarAt(slot, startU, cruise, length);
            Update();
        }

        void Update()
        {
            if (lane == null || _car == null) return;
            lane.Step();
            lane.Pose(_car, out var pos, out var dir);
            if (dir.sqrMagnitude > 1e-6f) transform.localRotation = Quaternion.LookRotation(dir);
            transform.localPosition = pos - dir.normalized * _middle;   // (its body's middle on the place the lane gives it)
        }
    }
}
