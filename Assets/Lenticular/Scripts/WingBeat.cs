using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A bird's wings (user's request, 2026-11-26): spells of flapping between long glides. Now and then
    /// it beats its wings for a second or few, then holds them out and soars a while; each bird keeps
    /// its own times. The wings are separate pieces hinged at the shoulder (WingL hangs out to -X,
    /// WingR to +X); this swings them up and down about the body's length.
    /// </summary>
    public class WingBeat : MonoBehaviour
    {
        public Transform left, right;
        /// <summary>Beats a second, how far the wings swing up and down (degrees), how long it flaps and how long it soars (seconds, each a range).</summary>
        public float rate = 2.6f, swing = 34f;
        public Vector2 flapFor = new Vector2(1.2f, 3f), soarFor = new Vector2(3f, 8f);
        public int seed;

        float _until, _blend, _phase;
        bool _flapping;
        System.Random _rng;

        void Start()
        {
            _rng = new System.Random(seed * 7919 + 13);
            _flapping = _rng.NextDouble() < 0.4;
            _until = Time.time + Range(_flapping ? flapFor : soarFor) * (float)_rng.NextDouble();
        }

        float Range(Vector2 r)
        {
            if (_rng == null) _rng = new System.Random(seed * 7919 + 13);   // (scripts reloaded mid-play: Start doesn't run again)
            return Mathf.Lerp(r.x, r.y, (float)_rng.NextDouble());
        }

        void Update()
        {
            if (left == null || right == null) return;
            float now = Time.time, dt = Time.deltaTime;
            if (now >= _until)
            {
                _flapping = !_flapping;
                _until = now + Range(_flapping ? flapFor : soarFor);
            }
            // Easing into and out of the beat (a few tenths of a second), and the beat itself: a stronger downstroke.
            _blend = Mathf.MoveTowards(_blend, _flapping ? 1f : 0f, dt * 3f);
            _phase += dt * rate * Mathf.PI * 2f * Mathf.Max(0.25f, _blend);
            float s = Mathf.Sin(_phase);
            float angle = swing * _blend * (s >= 0f ? s : s * 0.75f) + swing * 0.12f * _blend;
            left.localRotation = Quaternion.Euler(0f, 0f, -angle);
            right.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
