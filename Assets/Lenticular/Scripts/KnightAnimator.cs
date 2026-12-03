using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the jointed Knight runner. While the player walks: legs stride with bending
    /// knees, arms swing opposite the legs, the body bobs and twists. Standing still: a gentle
    /// breathing sway. Sword and shield are held forward throughout. Without a player (e.g. the
    /// Skins preview) it walks in place so you can see the motion.
    /// </summary>
    public class KnightAnimator : MonoBehaviour
    {
        public Transform hips, torso, head;
        public Transform shoulderL, shoulderR, elbowL, elbowR;
        public Transform hipL, hipR, kneeL, kneeR;
        public Transform cape;

        [Tooltip("Metres per step; sets how fast the legs cycle for a given walking speed.")]
        public float stepLength = 1.25f;
        [Tooltip("Walk in place when there's no player to follow (Skins preview).")]
        public bool walkWithoutPlayer = true;

        [Header("Arm pose (Knight: shield and sword held forward)")]
        public float restElbowL = -80f;
        public float restElbowR = -70f;
        [Tooltip("Arm swing multiplier (1 = knight's small swing).")]
        public float armSwing = 1f;
        [Tooltip("Forward lean of the torso while walking, in degrees.")]
        public float walkLean = 5f;

        [Header("Standing stance (0 = upright; the Cowboy uses a wide gunslinger's stance)")]
        [Tooltip("Degrees each leg is spread out to the side while standing.")]
        public float restLegSpread;
        [Tooltip("Knee bend while standing, in degrees (with the hips lowered to match).")]
        public float restCrouch;
        [Tooltip("Extra degrees the arms are held out from the body while standing.")]
        public float restArmSpread;
        [Tooltip("Arms raised forward while standing (hands hovering by the holster), in degrees.")]
        public float restArmForward;

        [Header("Cape")]
        [Tooltip("How far the cape lifts back at full stride, in degrees (a long cape needs less).")]
        public float capeLift = 18f;
        [Tooltip("How much the cape swings side to side with each step, in degrees.")]
        public float capeSway = 4f;

        CardinalMover _mover;
        Vector3 _hipsBase;
        float _phase;
        float _amp;
        /// <summary>Where the walk cycle is (radians; a foot lands at pi/2 + k pi) and how much it is walking (0..1), for RunnerSounds.</summary>
        public float GaitPhase => _phase;
        public float GaitAmount => _amp;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>(); // an online opponent's figure
            // (Only if nothing has posed him yet: a pose already lowered the hips for the stance, and taking that as
            // the base would lower them again, sinking a crouched stance into the ground.)
            if (hips != null && _hipsBase == Vector3.zero) _hipsBase = hips.localPosition;
        }

        RemoteRunner _remote;

        void LateUpdate()
        {
            if (hips == null) return;

            bool walking = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : walkWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 2.5f;

            // Ease in and out of the walk so starting/stopping doesn't snap.
            _amp = Mathf.MoveTowards(_amp, walking ? 1f : 0f, Time.deltaTime * 5f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / stepLength;

            Pose(_phase, _amp, Time.time);
        }

        /// <summary>Set every joint for a point in the walk cycle (amp 0 = standing).</summary>
        public void Pose(float phase, float amp, float time)
        {
            if (hips == null) return;
            if (_hipsBase == Vector3.zero) _hipsBase = hips.localPosition;

            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float breathe = Mathf.Sin(time * 1.6f) * 1.5f * (1f - amp);

            // Standing stance (fades out as the walk takes over): legs apart, knees bent, arms out.
            float stand = 1f - amp;
            float spread = restLegSpread * stand, crouch = restCrouch * stand;
            float armOut = restArmSpread * stand, armUp = restArmForward * stand;

            // Legs: thighs swing opposite each other; a knee bends while its leg swings forward.
            hipL.localRotation = Quaternion.Euler(-s * 32f * amp - crouch * 0.5f, 0f, -spread);
            hipR.localRotation = Quaternion.Euler(s * 32f * amp - crouch * 0.5f, 0f, spread);
            kneeL.localRotation = Quaternion.Euler(5f + Mathf.Max(0f, c) * 55f * amp + crouch, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(5f + Mathf.Max(0f, -c) * 55f * amp + crouch, 0f, 0f);

            // Arms swing opposite the legs (elbows bend a little more on the forward swing).
            shoulderL.localRotation = Quaternion.Euler(s * 14f * armSwing * amp + breathe - armUp, 0f, -8f - armOut);
            shoulderR.localRotation = Quaternion.Euler(-s * 16f * armSwing * amp - breathe - armUp, 0f, 8f + armOut);
            elbowL.localRotation = Quaternion.Euler(restElbowL - Mathf.Max(0f, -s) * 10f * (armSwing - 1f) * amp, 0f, 0f);
            elbowR.localRotation = Quaternion.Euler(restElbowR + s * 6f * amp - Mathf.Max(0f, s) * 10f * (armSwing - 1f) * amp, 0f, 0f);

            // Body: a bob on each step, a little twist, leaning into the walk.
            // (A wide, crouched stance lowers the hips so the boots stay on the ground.)
            float legLen = 0.86f, drop = legLen * (1f - Mathf.Cos(spread * Mathf.Deg2Rad)) + legLen * 0.5f * (1f - Mathf.Cos(crouch * Mathf.Deg2Rad));
            hips.localPosition = _hipsBase + Vector3.up * ((Mathf.Abs(c) - 1f) * 0.05f * amp - drop);
            torso.localRotation = Quaternion.Euler(walkLean * amp + breathe * 0.6f, s * 8f * amp, 0f);
            head.localRotation = Quaternion.Euler(-3f * amp, -s * 6f * amp, 0f);

            // Cape trails behind: lifts with speed, flutters with each step, sways at rest.
            if (cape != null)
                cape.localRotation = Quaternion.Euler(6f + capeLift * amp + Mathf.Abs(s) * 6f * amp + Mathf.Sin(time * 1.3f) * 1.5f, s * capeSway * 0.5f * amp, s * capeSway * amp);
        }
    }
}
