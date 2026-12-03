using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Astronaut runner with a slow-motion moon bounce. He moves exactly as fast as
    /// every other runner (the mover sets the speed); the bounce is only how he looks: each hop
    /// carries him a long way (hopLength), so the hops come slowly, with a long, floaty time in
    /// the air and a short crouch on each landing. Legs swap front and back each hop (a lope),
    /// arms drift out for balance. Standing, he sways gently in the low gravity.
    /// </summary>
    public class AstronautAnimator : MonoBehaviour
    {
        public Transform rig, hips, torso, head;
        public Transform shoulderL, shoulderR, elbowL, elbowR, hipL, hipR, kneeL, kneeR;

        [Tooltip("Metres covered by one hop. Longer = slower, floatier hops at the same running speed.")]
        public float hopLength = 4.5f;   // at the usual 5 m/s: one hop every 0.9 s
        [Tooltip("Peak height of a hop, in metres.")]
        public float hopHeight = 0.6f;
        [Tooltip("Hop in place when there's no player to follow (Skins preview).")]
        public bool hopWithoutPlayer = true;

        CardinalMover _mover;
        RemoteRunner _remote;
        float _hop;   // hops so far (fraction = where in the current hop)
        float _amp;   // 0 standing .. 1 bounding along
        /// <summary>Hops so far (a whole number each time he lands) and how much he is bounding (0..1), for RunnerSounds.</summary>
        public float Hops => _hop;
        public float GaitAmount => _amp;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>(); // an online opponent's figure
        }

        void LateUpdate()
        {
            bool moving = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : hopWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 3.2f;
            _amp = Mathf.MoveTowards(_amp, moving ? 1f : 0f, Time.deltaTime * 2.5f);
            // Keep bounding until the current hop lands, so stopping never freezes him mid-air.
            if (_amp > 0.001f || Mathf.Repeat(_hop, 1f) > 0.02f) _hop += Time.deltaTime * speed / hopLength;
            Pose(_hop, _amp, Time.time);
        }

        /// <summary>Set every joint for a point in the hop cycle (amp 0 = standing).</summary>
        public void Pose(float hop, float amp, float time)
        {
            if (rig == null) return;
            float f = Mathf.Repeat(hop, 1f);
            bool leftLeads = Mathf.FloorToInt(hop) % 2 == 0; // legs swap each hop
            const float ground = 0.16f;                       // share of each hop spent on the ground

            // Height: a quick crouch-and-push on the ground, then a long, smooth arc through the air.
            float air = f < ground ? 0f : Mathf.Sin((f - ground) / (1f - ground) * Mathf.PI);
            float crouch = f < ground ? Mathf.Sin(f / ground * Mathf.PI) : 0f;
            float sway = Mathf.Sin(time * 1.1f) * (1f - amp);
            rig.localPosition = new Vector3(0f, (air * hopHeight - crouch * 0.08f) * amp + Mathf.Abs(sway) * 0.015f, 0f);

            // Legs: spread front and back in the air (one leading), together and bent on landing.
            float stride = air * 28f * amp;
            float lead = leftLeads ? 1f : -1f;
            hipL.localRotation = Quaternion.Euler(-lead * stride - crouch * 22f * amp, 0f, -3f);
            hipR.localRotation = Quaternion.Euler(lead * stride - crouch * 22f * amp, 0f, 3f);
            kneeL.localRotation = Quaternion.Euler(8f + crouch * 40f * amp + (leftLeads ? 0f : air * 30f * amp), 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(8f + crouch * 40f * amp + (leftLeads ? air * 30f * amp : 0f), 0f, 0f);

            // Arms drift out and swing gently opposite the legs, as if steadying himself.
            float armOut = 14f + 16f * air * amp;
            shoulderL.localRotation = Quaternion.Euler(lead * stride * 0.6f + sway * 3f, 0f, -armOut);
            shoulderR.localRotation = Quaternion.Euler(-lead * stride * 0.6f - sway * 3f, 0f, armOut);
            elbowL.localRotation = Quaternion.Euler(-25f - 10f * air * amp, 0f, 0f);
            elbowR.localRotation = Quaternion.Euler(-25f - 10f * air * amp, 0f, 0f);

            // Body leans into the bound; the helmet looks a touch ahead.
            torso.localRotation = Quaternion.Euler(10f * amp + crouch * 6f * amp + sway * 1.5f, 0f, sway * 1.2f);
            head.localRotation = Quaternion.Euler(-6f * amp, 0f, 0f);
        }
    }
}
