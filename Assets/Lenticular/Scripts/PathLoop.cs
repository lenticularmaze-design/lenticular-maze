using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Carries something round a closed path at a steady speed, nose first: the Hydro Race's
    /// powerboats round their marks, the prison's patrol boats round the island, the
    /// Battlefield's convoy, the traffic round the Construction Site's block. It turns smoothly
    /// through each corner, and can rise and fall and roll a little as it goes (a boat on the
    /// swell). Cheap enough to leave running in every dimension at once.
    /// </summary>
    public class PathLoop : MonoBehaviour
    {
        /// <summary>The path (in the parent's space); the last point joins the first.</summary>
        public Vector3[] points;
        /// <summary>Metres a second (negative: the other way round), and how far along it starts.</summary>
        public float speed = 5f, offset;
        /// <summary>How far it rises and falls, how fast, and how many degrees it rolls with that.</summary>
        public float bob, bobSpeed = 1f, roll;
        /// <summary>A steady lean to one side, in degrees (a boat heeling under sail).</summary>
        public float heel;

        float[] _at;
        float _total;
        int _i;

        void Prepare()
        {
            int n = points.Length;
            _at = new float[n + 1];
            for (int i = 0; i < n; i++) _at[i + 1] = _at[i] + Mathf.Max(1e-4f, Vector3.Distance(points[i], points[(i + 1) % n]));
            _total = _at[n];
            _i = 0;
        }

        void Update()
        {
            if (points == null || points.Length < 2) return;
            if (_at == null || _at.Length != points.Length + 1) Prepare();
            int n = points.Length;
            float time = Time.time;
            float s = Mathf.Repeat(time * speed + offset, _total);
            // (It was on stretch _i a frame ago: step from there rather than search the whole path.)
            for (int guard = 0; guard < n && (s < _at[_i] || s >= _at[_i + 1]); guard++) _i = (_i + (s < _at[_i] ? n - 1 : 1)) % n;
            float f = Mathf.Clamp01((s - _at[_i]) / (_at[_i + 1] - _at[_i]));
            Vector3 a = points[_i], b = points[(_i + 1) % n], c = points[(_i + 2) % n];
            // Its heading swings from this stretch's to the next one's over the last few metres of it, so it holds its
            // line down a straight and never snaps round a corner.
            float length = _at[_i + 1] - _at[_i], turn = Mathf.Min(length, 4f);
            var dir = Vector3.Slerp((b - a).normalized, (c - b).normalized, Mathf.Clamp01((f * length - (length - turn)) / turn));
            if (speed < 0f) dir = -dir;
            float swell = Mathf.Sin(time * bobSpeed + offset);
            transform.localPosition = Vector3.Lerp(a, b, f) + Vector3.up * (bob * swell);
            if (dir.sqrMagnitude > 1e-6f) transform.localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, heel + roll * Mathf.Cos(time * bobSpeed * 0.7f + offset));
        }

        /// <summary>A rectangle with rounded corners, as a path (anticlockwise seen from above).</summary>
        public static Vector3[] RoundedRect(float halfX, float halfZ, float corner, float y, int perCorner = 6)
        {
            corner = Mathf.Min(corner, Mathf.Min(halfX, halfZ));
            var list = new System.Collections.Generic.List<Vector3>();
            for (int q = 0; q < 4; q++)
            {
                float sx = q == 0 || q == 3 ? 1f : -1f, sz = q < 2 ? 1f : -1f;
                var centre = new Vector3(sx * (halfX - corner), y, sz * (halfZ - corner));
                for (int k = 0; k <= perCorner; k++)
                {
                    float ang = (q * 90f + k * 90f / perCorner) * Mathf.Deg2Rad;
                    list.Add(centre + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * corner);
                }
            }
            return list.ToArray();
        }

        /// <summary>A circle, as a path (anticlockwise seen from above).</summary>
        public static Vector3[] Circle(float radius, float y, int n = 48)
        {
            var pts = new Vector3[n];
            for (int k = 0; k < n; k++) pts[k] = new Vector3(Mathf.Cos(k * Mathf.PI * 2f / n) * radius, y, Mathf.Sin(k * Mathf.PI * 2f / n) * radius);
            return pts;
        }
    }
}
