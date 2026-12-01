using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Carries something round a slow circle and/or turns it on the spot: the Space Station's
    /// shuttles (flying a loop, nose first), its spacewalking astronauts (drifting about a point,
    /// tumbling slowly), its great wheel (turning on its axle), and the Wild West's windmill.
    /// Cheap enough to leave running in every dimension at once.
    /// </summary>
    public class OrbitDrift : MonoBehaviour, SceneryHeights.ISleeper
    {
        /// <summary>The middle of the circle (in the parent's space).</summary>
        public Vector3 centre;
        /// <summary>The circle's radius (0: it stays at the centre) and how fast it goes round (radians a second; negative for the other way).</summary>
        public float radius, speed;
        public float phase;
        /// <summary>How far it rises and falls as it goes, and how fast.</summary>
        public float bob, bobSpeed = 0.5f;
        /// <summary>Point its nose (+Z) the way it's going, banked this many degrees.</summary>
        public bool faceTravel;
        public float bank;
        /// <summary>With faceTravel: tip its nose up and down with the rise and fall too (a dolphin leaping, then diving under).</summary>
        public bool pitch;
        /// <summary>Otherwise: turn about this axis (its own), this many degrees a second.</summary>
        public Vector3 spinAxis = Vector3.up;
        public float spinSpeed;

        /// <summary>A flier (a gull, a vulture, a plane): rises over the scenery ahead and keeps clear of the other fliers, its body this many metres round its middle (user's rule, 2026-11-26: nothing out there passes through anything else).</summary>
        public bool keepClear;
        public float size = 1f;
        FlierLift _lift;
        readonly Vector3[] _ahead = new Vector3[4];

        Quaternion _rest;
        bool _hasRest;

        bool _awoken;
        void OnEnable() => SceneryHeights.Register(this);
        void OnDisable() => SceneryHeights.Unregister(this);
        /// <summary>Its dimension has just come into sight: straight to where it should be.</summary>
        public void WakeUp() => Fly();

        void Update()
        {
            if (_awoken && SceneryHeights.Asleep(gameObject)) return;   // (out of sight; the first time through always runs, to make its dimension's map)
            _awoken = true;
            Fly();
        }

        void Fly()
        {
            float time = Time.time;
            float t = time * speed + phase;
            var pos = centre + new Vector3(Mathf.Cos(t) * radius, bob * Mathf.Sin(time * bobSpeed + phase * 3f), Mathf.Sin(t) * radius);
            var parent = transform.parent;
            if (keepClear && parent != null && radius > 0f)
            {
                if (_lift == null)
                {
                    // (At least as wide as it really is, wingtip to wingtip: measured from its model the first time.)
                    var at = transform.position;
                    foreach (var r in GetComponentsInChildren<Renderer>())
                    {
                        Vector3 lo = r.bounds.min - at, hi = r.bounds.max - at;
                        size = Mathf.Max(size, Mathf.Max(Mathf.Max(-lo.x, hi.x), Mathf.Max(-lo.z, hi.z)));
                    }
                    _lift = new FlierLift { clearance = 1.6f, climb = Mathf.Max(6f, Mathf.Abs(speed) * radius * 0.3f) };   // (a fast one climbs faster)
                }
                // (Where it will be over the next few seconds, or the next dozen metres if it's slow, so it is up in time.)
                float step = Mathf.Min(Mathf.Max(3f, Mathf.Abs(speed) * radius * 0.7f) / radius, 0.6f) * Mathf.Sign(speed);
                for (int k = 0; k < _ahead.Length; k++)
                {
                    float tk = t + step * (k + 1);
                    _ahead[k] = parent.TransformPoint(centre + new Vector3(Mathf.Cos(tk) * radius, pos.y - centre.y, Mathf.Sin(tk) * radius));
                }
                var world = parent.TransformPoint(pos);
                if (_lift.twin == 0) _lift.twin = FlierLift.Twin(3, phase + centre.y, radius, speed);
                float y = _lift.Height(transform, world, _ahead, size, world.y, Time.deltaTime);
                y = SceneryHeights.Separate(transform, new Vector3(world.x, y, world.z), size);
                pos = parent.InverseTransformPoint(new Vector3(world.x, y, world.z));
            }
            transform.localPosition = pos;
            if (!_hasRest) { _rest = transform.localRotation; _hasRest = true; }
            if (faceTravel && radius > 0f && speed != 0f)
            {
                var dir = new Vector3(-Mathf.Sin(t), 0f, Mathf.Cos(t)) * Mathf.Sign(speed);
                if (pitch) dir = dir * (Mathf.Abs(speed) * radius) + Vector3.up * (bob * bobSpeed * Mathf.Cos(time * bobSpeed + phase * 3f));
                transform.localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, bank);
            }
            else if (spinSpeed != 0f)
                transform.localRotation = _rest * Quaternion.AngleAxis(time * spinSpeed + phase * 57.3f, spinAxis);
        }
    }
}
