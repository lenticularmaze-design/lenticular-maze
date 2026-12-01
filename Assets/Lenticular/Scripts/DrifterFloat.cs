using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A drifter: one of the glowing, jellyfish-like creatures that float over the wilds of the
    /// Other Worldly skin (built by <see cref="Creatures.BuildDrifter"/>). It wanders a wide,
    /// uneven loop on the air, swimming as a jellyfish does: its bell squeezes and it rises a
    /// little, then it opens and sinks; its tentacles trail behind, streaming in on each stroke
    /// and spreading as it coasts, swaying all the while.
    /// </summary>
    public class DrifterFloat : MonoBehaviour, SceneryHeights.ISleeper
    {
        public Transform bell;
        /// <summary>Each tentacle's two joints, one after the other (root, then tip).</summary>
        public Transform[] tentacles;
        public float radius = 40f, height = 8f, speed = 0.03f, phase, direction = 1f, beat = 1.5f;
        readonly FlierLift _lift = new FlierLift();
        readonly Vector3[] _ahead = new Vector3[5];

        Renderer _shown;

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
            float t = time * speed * direction + phase;
            // A wide loop whose radius breathes, so the path never quite repeats.
            float r = radius * (1f + 0.16f * Mathf.Sin(t * 2.3f + phase));
            float stroke = Mathf.Sin(time * beat + phase * 5f);                 // +1 squeezed, -1 open
            float rise = Mathf.Sin(time * beat + phase * 5f - 0.9f) * 0.28f;    // it rises just after each squeeze
            var pos = new Vector3(Mathf.Cos(t) * r, height + 1.8f * Mathf.Sin(t * 3.1f + phase * 2f) + rise, Mathf.Sin(t) * r);
            float t2 = t + 0.02f * direction;
            // Up over anything standing in its way ahead (a tree, a spire), and clear of the other fliers (user's rule:
            // nothing out there passes through anything else). Its body hangs down below its middle, hence the clearance.
            var parent = transform.parent;
            if (parent != null)
            {
                float size = Mathf.Abs(transform.lossyScale.x);
                for (int k = 0; k < _ahead.Length; k++)
                {
                    float tk = t + speed * direction * 0.8f * (k + 1);
                    float rk = radius * (1f + 0.16f * Mathf.Sin(tk * 2.3f + phase));
                    _ahead[k] = parent.TransformPoint(new Vector3(Mathf.Cos(tk) * rk, pos.y, Mathf.Sin(tk) * rk));
                }
                _lift.clearance = 2.5f * size;   // (its tentacles trail 1.5 below its middle, and sway)
                var world = parent.TransformPoint(pos);
                if (_lift.twin == 0) _lift.twin = FlierLift.Twin(2, phase, radius, height);
                float y = _lift.Height(transform, world, _ahead, 1.5f * size, world.y, Time.deltaTime);
                y = SceneryHeights.Separate(transform, new Vector3(world.x, y, world.z), 1.1f * size);
                pos = parent.InverseTransformPoint(new Vector3(world.x, y, world.z));
            }
            var ahead = new Vector3(Mathf.Cos(t2) * r, pos.y, Mathf.Sin(t2) * r);
            transform.localPosition = pos;
            var dir = ahead - pos;
            if (dir.sqrMagnitude > 1e-7f)
                transform.localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(10f + stroke * 4f, 0f, Mathf.Sin(time * 0.4f + phase) * 7f); // (tipped a little the way it's going)

            // (Only the ones on screen are posed: every dimension's are alive at once.)
            if (_shown == null) _shown = GetComponentInChildren<Renderer>();
            if (_shown != null && !_shown.isVisible) return;

            if (bell != null) bell.localScale = new Vector3(1f - 0.13f * stroke, 1f + 0.16f * stroke, 1f - 0.13f * stroke);
            if (tentacles == null) return;
            int count = tentacles.Length / 2;
            for (int i = 0; i < count; i++)
            {
                var root = tentacles[i * 2]; var tip = tentacles[i * 2 + 1];
                if (root == null || tip == null) continue;
                float a = i / (float)count * Mathf.PI * 2f;
                // Away from the middle is "out": the tentacles spread as the bell opens and stream in as it squeezes.
                var outAxis = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                float spread = 14f - stroke * 13f + Mathf.Sin(time * 1.1f + i * 1.7f + phase) * 6f;
                float trail = 16f + Mathf.Sin(time * beat - 0.7f + i * 0.6f) * 5f;      // all of them trail back a little as it moves
                root.localRotation = Quaternion.AngleAxis(-spread, outAxis) * Quaternion.Euler(trail, 0f, 0f);
                float late = Mathf.Sin(time * beat + phase * 5f - 1.1f);
                tip.localRotation = Quaternion.AngleAxis(-(6f - late * 16f) + Mathf.Sin(time * 1.7f + i * 2.3f) * 7f, outAxis) * Quaternion.Euler(trail * 0.7f, 0f, 0f);
            }
        }
    }
}
