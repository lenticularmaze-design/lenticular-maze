using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Alien runner as a brisk fast walk (a power walk): quick, short steps on
    /// nearly straight legs, bent arms pumping fast, the hips swinging side to side and twisting
    /// with each step, and the big head bobbing a little. Standing still, he sways gently and
    /// slowly tilts his head from side to side, curious. Without a player (the Skins preview) he
    /// walks in place.
    /// </summary>
    public class AlienAnimator : MonoBehaviour
    {
        public Transform hips, torso, head;
        public Transform shoulderL, shoulderR, elbowL, elbowR;
        public Transform hipL, hipR, kneeL, kneeR;
        [Tooltip("Ankles, kept level as he walks (the sole flat to the ground, turned the way the leg faces); optional.")]
        public Transform footL, footR;
        Quaternion _footRestL, _footRestR;   // (each foot's turn, as built, against its leg's heading)
        bool _feetRest;

        [Tooltip("Metres per step: short steps, so the legs cycle fast (a fast walk).")]
        public float stepLength = 0.75f;
        [Tooltip("Walk in place when there's no player to follow (Skins preview).")]
        public bool walkWithoutPlayer = true;

        CardinalMover _mover;
        RemoteRunner _remote;
        Vector3 _hipsBase;
        float _phase, _amp;
        /// <summary>Where the walk cycle is (radians; a foot lands at pi/2 + k pi) and how much it is walking (0..1), for RunnerSounds.</summary>
        public float GaitPhase => _phase;
        public float GaitAmount => _amp;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            if (hips != null) _hipsBase = hips.localPosition;
        }

        void LateUpdate()
        {
            if (hips == null) return;
            bool walking = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : walkWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 3f;
            _amp = Mathf.MoveTowards(_amp, walking ? 1f : 0f, Time.deltaTime * 7f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / stepLength;
            Pose(_phase, _amp, Time.time);
        }

        /// <summary>Set every joint for a point in the walk (amp 0 = standing).</summary>
        public void Pose(float phase, float amp, float time)
        {
            if (hips == null) return;
            if (_hipsBase == Vector3.zero) _hipsBase = hips.localPosition;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float stand = 1f - amp;

            // Legs: quick swings with the knee only flexing a little as the leg comes through.
            hipL.localRotation = Quaternion.Euler(-s * 30f * amp, 0f, -2f);
            hipR.localRotation = Quaternion.Euler(s * 30f * amp, 0f, 2f);
            kneeL.localRotation = Quaternion.Euler(4f + Mathf.Max(0f, c) * 32f * amp, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(4f + Mathf.Max(0f, -c) * 32f * amp, 0f, 0f);

            // Arms: bent at the elbow and pumping fast, opposite the legs; hanging long at rest.
            shoulderL.localRotation = Quaternion.Euler(s * 42f * amp, 0f, -6f - 3f * stand);
            shoulderR.localRotation = Quaternion.Euler(-s * 42f * amp, 0f, 6f + 3f * stand);
            elbowL.localRotation = Quaternion.Euler(-75f * amp - 8f * stand, 0f, 0f);
            elbowR.localRotation = Quaternion.Euler(-75f * amp - 8f * stand, 0f, 0f);

            // Hips: the power-walker's swing (dropping and rolling side to side) and twist.
            float sway = Mathf.Sin(time * 1.1f) * 2f * stand;
            hips.localPosition = _hipsBase + Vector3.up * (-Mathf.Abs(s) * 0.025f * amp);
            hips.localRotation = Quaternion.Euler(0f, s * 10f * amp, c * 6f * amp + sway);
            torso.localRotation = Quaternion.Euler(7f * amp, -s * 14f * amp, -c * 4f * amp);
            // The big head bobs on each step; at rest it slowly tilts one way, then the other.
            float tilt = Mathf.Sin(time * 0.6f) * 12f * stand;
            head.localRotation = Quaternion.Euler(-5f * amp + Mathf.Abs(c) * 4f * amp, s * 6f * amp, tilt);

            // The feet stay as they were built (flat to the ground), turned only the way each leg faces. (The first pose
            // is the one he is built and bound in: it gives each foot's rest.)
            if (footL == null || footR == null) return;
            if (!_feetRest)
            {
                _footRestL = Quaternion.Inverse(Heading(kneeL)) * footL.rotation;
                _footRestR = Quaternion.Inverse(Heading(kneeR)) * footR.rotation;
                _feetRest = true;
            }
            footL.rotation = Heading(kneeL) * _footRestL;
            footR.rotation = Heading(kneeR) * _footRestR;
        }

        /// <summary>The way a leg faces, level (its forward laid flat on the ground).</summary>
        static Quaternion Heading(Transform leg)
        {
            var f = Vector3.ProjectOnPlane(leg.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.ProjectOnPlane(-leg.up, Vector3.up);
            return Quaternion.LookRotation(f.normalized, Vector3.up);
        }
    }
}
