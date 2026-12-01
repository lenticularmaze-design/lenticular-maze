using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Catrina runner. Moving, she glides as if floating, an ethereal walk: no
    /// steps, a slow rise and fall, her skirt swaying and trailing a little behind, arms drifting
    /// gracefully, her long curls streaming back. Standing still, she dances folklórico: arms
    /// out to the sides as if holding up the hem of her skirt, sweeping the skirt from side to
    /// side so it flares and swirls, a light bounce of quick steps under it, head tilting, hair
    /// swinging with her. Without a player (the Skins preview) she glides in place.
    ///
    /// The skirt is cloth: below the waist it hangs in lengths (skirtRings), each following the one
    /// above a moment late. So the hem trails when she sets off, swings on when she stops, twists
    /// after her round a corner, puffs out as she drops, and stirs a little even when she's still.
    /// </summary>
    public class CatrinaAnimator : MonoBehaviour
    {
        public Transform hips, torso, head, skirt;
        public Transform[] hair;
        public Transform shoulderL, shoulderR, elbowL, elbowR;

        [Header("Skirt cloth")]
        [Tooltip("The lower lengths of the skirt, top to bottom: they hang from the waist like cloth.")]
        public Transform[] skirtRings;
        [Tooltip("How much the skirt swings and twists after her, 0-1 (0 = a stiff bell).")]
        public float skirtSwing = 1f;
        [Tooltip("From the last length's joint down to the hem, in metres.")]
        public float hemDrop = 0.35f;
        [Tooltip("The furthest the hem swings off centre, in metres, and twists, in degrees.")]
        public float hemSwingMax = 0.17f, hemTwistMax = 50f;
        [Tooltip("The most a length of the skirt tips as it swings, in degrees (more would dip the hem into the floor).")]
        public float skirtTiltMax = 2.5f;
        [Tooltip("How level the middle of the skirt hangs however her waist tips (the dance's sway, the glide's lean), 0-1. The hem itself always hangs level.")]
        public float hemLevel = 0.9f;

        Vector3[] _ringRest;
        Vector3[] _ringFlare;   // each length's widening from the pose (the dance's flare), before the cloth's own puff
        ClothLag[] _ringLag;
        TwistLag[] _ringTwist;

        [Tooltip("Metres per gliding sway; sets the rhythm for a given speed.")]
        public float strideLength = 1.6f;
        [Tooltip("Glide in place when there's no player to follow (Skins preview).")]
        public bool runWithoutPlayer = true;

        CardinalMover _mover;
        RemoteRunner _remote;
        Vector3 _hipsBase;
        float _phase, _amp;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            if (hips != null) _hipsBase = hips.localPosition;
        }

        void LateUpdate()
        {
            if (hips == null) return;
            bool running = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : runWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 4f;
            _amp = Mathf.MoveTowards(_amp, running ? 1f : 0f, Time.deltaTime * 3f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / strideLength;
            Pose(_phase, _amp, Time.time);
            SwingSkirt(Time.deltaTime, Time.time);
        }

        /// <summary>
        /// The skirt's cloth (after the pose): each length hangs from the one above. It trails and
        /// swings on with her real movement (<see cref="ClothLag"/>), twists after her turns
        /// (<see cref="TwistLag"/>), tips a little the way it swings, and the hem puffs out when
        /// she drops and draws in when she rises.
        /// </summary>
        void SwingSkirt(float dt, float time)
        {
            if (skirt == null || skirtRings == null || skirtRings.Length == 0) return;
            int n = skirtRings.Length;
            if (_ringRest == null || _ringRest.Length != n)
            {
                _ringRest = new Vector3[n];
                for (int k = 0; k < n; k++) _ringRest[k] = skirtRings[k].localPosition;
                _ringLag = new ClothLag[n];
                _ringTwist = new TwistLag[n];
            }

            float yaw = skirt.eulerAngles.y;
            // Cloth hangs level: however the waist tips, the lower lengths settle back toward upright,
            // the hem most (so the skirt bends at the waist, and its hem never dips through the floor).
            // (The dance flares the skirt wider, which would flatten that correction: allow for the stretch.)
            var upright = Quaternion.FromToRotation(Vector3.up,
                Vector3.Scale(Quaternion.Inverse(skirt.rotation) * Vector3.up, skirt.localScale).normalized);
            // In the skirt's own space: where each length would sit on a stiff skirt, and where the one above ended up.
            Vector3 stiff = Vector3.zero, hung = Vector3.zero, lagAbove = Vector3.zero;
            Quaternion above = Quaternion.identity;
            for (int k = 0; k < n; k++)
            {
                bool last = k == n - 1;
                float depth = (k + 1f) / n; // 0..1 down the skirt: lower cloth is softer and swings further
                stiff += _ringRest[k];
                float span = last ? hemDrop : Mathf.Max(0.05f, Mathf.Abs(_ringRest[k + 1].y)); // the length it carries
                // (What it carries hangs below its joint.)
                Vector3 weight = stiff + Vector3.down * (span * 0.6f);
                Vector3 lag = skirt.InverseTransformVector(
                    _ringLag[k].Step(skirt.TransformPoint(weight), Mathf.Lerp(1.9f, 1.05f, depth), 0.4f, hemSwingMax * depth, dt)) * skirtSwing;
                float twist = _ringTwist[k].Step(yaw, Mathf.Lerp(1.6f, 0.9f, depth), 0.45f, hemTwistMax * depth, dt) * skirtSwing;
                // Never quite still: a slow stir, as cloth has in any air.
                lag += new Vector3(Mathf.Sin(time * 1.1f + k * 1.3f), 0f, Mathf.Cos(time * 0.9f + k * 1.7f)) * (0.012f * depth * skirtSwing);
                float rise = Mathf.Clamp(lag.y, -0.01f, 0.04f); // (cloth gathers when she drops; it doesn't stretch when she rises)
                lag.y = rise * 0.6f;

                // It tips the way it has swung past the length above, like anything hanging.
                Vector3 extra = lag - lagAbove;
                var tip = Quaternion.RotateTowards(Quaternion.identity,
                    Quaternion.FromToRotation(Vector3.down, new Vector3(extra.x, -span * 2f, extra.z)), skirtTiltMax);
                Vector3 at = stiff + lag;
                // (The last length carries the hem: it hangs fully level and doesn't tip, so the hem stays off the floor.)
                var level = Quaternion.Slerp(Quaternion.identity, upright, (last ? 1f : depth * hemLevel) * Mathf.Clamp01(skirtSwing));
                if (last && skirtSwing > 0f) tip = Quaternion.identity;
                Quaternion turned = level * tip * Quaternion.Euler(0f, twist, 0f);

                var ring = skirtRings[k];
                var inv = Quaternion.Inverse(above);
                ring.localPosition = inv * (at - hung);
                var local = inv * turned;
                if (k > 0)
                {
                    // (The length above is flared wider, which would tip this one a little: allow for the stretch.)
                    Vector3 up = local * Vector3.up;
                    local = Quaternion.FromToRotation(up, Vector3.Scale(up, skirtRings[k - 1].localScale).normalized) * local;
                }
                ring.localRotation = local;
                if (last)
                {
                    float puff = 1f + Mathf.Clamp(rise * 1.2f, -0.03f, 0.08f) * skirtSwing + 0.012f * Mathf.Sin(time * 1.7f) * skirtSwing;
                    var flared = _ringFlare != null && _ringFlare.Length == n ? _ringFlare[k] : Vector3.one;
                    ring.localScale = new Vector3(flared.x * puff, 1f, flared.z * puff);
                    // Never through the floor: the hem's lowest edge (its lace hangs a little below the cloth) stays above the ground she stands on.
                    float low = ring.position.y - (hemDrop + 0.03f) - transform.position.y;
                    if (low < 0.004f) ring.position += Vector3.up * (0.004f - low);
                }
                hung = at; above = turned; lagAbove = lag;
            }
        }

        /// <summary>Set every joint for a point in the glide (amp 0 = dancing in place).</summary>
        public void Pose(float phase, float amp, float time)
        {
            if (hips == null) return;
            if (_hipsBase == Vector3.zero) _hipsBase = hips.localPosition;
            float dance = 1f - amp;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float beat = time * 2.6f;                 // the dance's sway
            float sw = Mathf.Sin(beat), cw = Mathf.Cos(beat);
            float steps = Mathf.Abs(Mathf.Sin(time * 5.2f)); // quick little steps under the skirt

            // The body: floating (a slow rise and fall, a little above the ground) or bouncing in the dance.
            float floatY = amp * (0.04f + 0.03f * Mathf.Sin(phase * 0.9f));
            hips.localPosition = _hipsBase + Vector3.up * (floatY - dance * 0.025f * steps);
            hips.localRotation = Quaternion.Euler(0f, s * 6f * amp + sw * 10f * dance, s * 2f * amp);
            torso.localRotation = Quaternion.Euler(3f * amp - 2f * dance, -sw * 14f * dance - s * 3f * amp, -sw * 4f * dance);

            // The skirt: swaying and trailing behind as she glides; swept from side to side and flaring in the dance.
            // The flare grows down the skirt: the waist stays fitted to her body, the hem flares in full.
            float flare = 1f + 0.08f * amp + dance * (0.22f + 0.16f * Mathf.Abs(sw));
            var full = new Vector3(flare, 1f, flare * (1f - 0.08f * dance));
            int rings = skirtRings != null ? skirtRings.Length : 0;
            if (rings == 0) skirt.localScale = full; // (a stiff skirt in one piece)
            else
            {
                skirt.localScale = Vector3.one;
                if (_ringFlare == null || _ringFlare.Length != rings) _ringFlare = new Vector3[rings];
                Vector3 above = Vector3.one;
                for (int k = 0; k < rings; k++)
                {
                    var wide = Vector3.Lerp(Vector3.one, full, (k + 1f) / rings);
                    _ringFlare[k] = new Vector3(wide.x / above.x, 1f, wide.z / above.z); // (each length's own share, on top of the one above)
                    if (skirtRings[k] != null) skirtRings[k].localScale = _ringFlare[k];
                    above = wide;
                }
            }
            skirt.localRotation = Quaternion.Euler(-5f * amp + c * 2f * amp, sw * 34f * dance + s * 5f * amp, sw * 7f * dance + s * 3f * amp);

            // Arms: drifting gracefully as she glides; in the dance, out to the sides holding up the hem,
            // sweeping up and down in turn with the skirt.
            float glideL = -s * 12f, glideR = s * 12f;
            shoulderL.localRotation = Quaternion.Euler(Mathf.Lerp(-15f, glideL - 10f, amp), 0f, Mathf.Lerp(-50f + sw * 22f, -14f, amp));
            shoulderR.localRotation = Quaternion.Euler(Mathf.Lerp(-15f, glideR - 10f, amp), 0f, Mathf.Lerp(50f + sw * 22f, 14f, amp));
            elbowL.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, -25f, amp), 0f, Mathf.Lerp(-10f, 0f, amp));
            elbowR.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, -25f, amp), 0f, Mathf.Lerp(10f, 0f, amp));

            // The head: a serene tilt as she glides; tilting and turning flirtatiously in the dance.
            head.localRotation = Quaternion.Euler(-3f * amp + 3f * dance * cw, sw * 18f * dance + Mathf.Sin(time * 0.5f) * 6f * amp, Mathf.Sin(time * 1.3f) * 10f * dance + 4f * amp);

            // The long curls stream back as she glides, swing with her in the dance (each a little behind the one above).
            if (hair != null)
                for (int k = 0; k < hair.Length; k++)
                {
                    if (hair[k] == null) continue;
                    float lag = k * 0.5f;
                    float back = amp * (6f + k * 3f) + Mathf.Sin(phase * 0.9f - lag) * 3f * amp;
                    float swing = Mathf.Sin(beat - lag) * (8f + k * 2f) * dance;
                    hair[k].localRotation = Quaternion.Euler(back + 3f, -swing * 0.4f, swing);
                }
        }
    }
}
