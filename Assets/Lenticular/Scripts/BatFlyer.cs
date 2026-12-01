using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A bat flitting high over the castle (Vampiric skin; built by <see cref="Creatures.BuildBat"/>).
    /// It flies a wide, wobbling loop, never quite steady: it jinks from side to side, dips and
    /// climbs, and every so often swoops low and back up, nose down into the dive. Its wings beat
    /// like a bat's: a full, flat downstroke, then the wrist folds so the hand trails on the way
    /// up; the body rises and falls with each beat. Now and then it holds its wings out and glides
    /// a moment. Its head turns into the bend and its ears twitch.
    /// </summary>
    public class BatFlyer : MonoBehaviour, SceneryHeights.ISleeper
    {
        public Transform body, head, earL, earR;
        public Transform wingL, wingR, tipL, tipR;
        public float radius = 15f, height = 12f, speed = 0.3f, phase, direction = 1f;
        [Tooltip("Wingbeats a second.")]
        public float beats = 3.1f;
        [Tooltip("How far a swoop drops, in metres.")]
        public float swoop = 4f;

        Vector3 PathAt(float time)
        {
            float t = time * speed * direction + phase;
            // A wobbly loop: the radius breathes and jinks; the height dips, flutters and now and then swoops.
            float r = radius * (1f + 0.15f * Mathf.Sin(t * 2.3f) + 0.035f * Mathf.Sin(time * 1.9f + phase * 3f));
            float dive = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(time * 0.21f + phase * 2f)), 8f);
            float y = height + 1.2f * Mathf.Sin(t * 3.1f) + 0.3f * Mathf.Sin(time * 2.7f + phase) - dive * swoop;
            return new Vector3(Mathf.Cos(t) * r, y, Mathf.Sin(t) * r);
        }

        readonly FlierLift _lift = new FlierLift { clearance = 0.8f };
        readonly Vector3[] _ahead = new Vector3[5];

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
            var pos = PathAt(time);
            var dir = PathAt(time + 0.06f) - pos;
            // Up over anything standing in its way ahead (a tree, a tower), and clear of the other fliers (user's rule:
            // nothing out there passes through anything else).
            var parent = transform.parent;
            if (parent != null)
            {
                for (int k = 0; k < _ahead.Length; k++) _ahead[k] = parent.TransformPoint(PathAt(time + 0.25f * (k + 1)));
                float size = Mathf.Abs(transform.lossyScale.x);
                var world = parent.TransformPoint(pos);
                if (_lift.twin == 0) _lift.twin = FlierLift.Twin(1, phase, radius, height);
                float y = _lift.Height(transform, world, _ahead, 0.9f * size, world.y, Time.deltaTime);
                y = SceneryHeights.Separate(transform, new Vector3(world.x, y, world.z), 0.8f * size);
                pos = parent.InverseTransformPoint(new Vector3(world.x, y, world.z));
            }
            transform.localPosition = pos;
            if (dir.sqrMagnitude > 1e-8f)
            {
                // Banking into the turn, rocking as it jinks; its nose follows the dive and the climb.
                float bank = -24f * direction + 9f * Mathf.Sin(time * 3.3f + phase * 4f);
                transform.localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, bank);
            }

            // The wingbeat (held out flat for a moment now and then: a glide).
            float glide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Sin(time * 0.43f + phase * 7f) - 0.86f) * 9f));
            float amp = Mathf.Lerp(1f, 0.1f, glide);
            float beat = time * beats * Mathf.PI * 2f + phase * 5f;
            float s = Mathf.Sin(beat), c = Mathf.Cos(beat);
            float up = (s * 44f + 6f) * amp + 8f * glide;           // the arm: up (+) and down
            float fold = (Mathf.Max(0f, c) * 58f - s * 9f) * amp;   // the hand: folds down while the arm rises, flat on the way down
            if (wingL != null) wingL.localRotation = Quaternion.Euler(0f, 0f, -up);
            if (wingR != null) wingR.localRotation = Quaternion.Euler(0f, 0f, up);
            if (tipL != null) tipL.localRotation = Quaternion.Euler(0f, 0f, fold);
            if (tipR != null) tipR.localRotation = Quaternion.Euler(0f, 0f, -fold);

            if (body != null)
            {
                // Each downstroke lifts the body; it sinks as the wings come up.
                body.localPosition = Vector3.up * (-Mathf.Sin(beat + 0.7f) * 0.035f * amp);
                body.localRotation = Quaternion.Euler(-c * 5f * amp, 0f, 0f);
            }
            if (head != null) head.localRotation = Quaternion.Euler(c * 4f * amp + 6f, -direction * 14f + Mathf.Sin(time * 1.3f + phase) * 12f, 0f);
            float twitch = Mathf.Max(0f, Mathf.Sin(time * 5.7f + phase * 9f) - 0.6f) * 40f;
            if (earL != null) earL.localRotation = Quaternion.Euler(0f, 0f, twitch);
            if (earR != null) earR.localRotation = Quaternion.Euler(0f, 0f, -twitch * 0.6f);
        }
    }
}
