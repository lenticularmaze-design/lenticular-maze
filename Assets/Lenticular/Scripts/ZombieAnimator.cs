using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the zombie (Infected). Arms held straight out in front, swaying a little. Moving,
    /// he lurches along at a fast, stiff-legged walk: legs swinging from the hip with hardly any
    /// bend at the knee, the body rocking side to side and pitched forward, the head lolling.
    /// Standing, he sways on the spot, arms still reaching.
    /// </summary>
    public class ZombieAnimator : MonoBehaviour
    {
        public Transform hips, torso, head;
        public Transform shoulderL, shoulderR, elbowL, elbowR;
        public Transform hipL, hipR, kneeL, kneeR;

        [Tooltip("Metres per stride (short, quick steps).")]
        public float strideLength = 1.1f;
        [Tooltip("Walk in place when there's no player to follow (previews).")]
        public bool walkWithoutPlayer = true;

        CardinalMover _mover;
        RemoteRunner _remote;
        Vector3 _hipsBase;
        float _phase, _amp, _seed;
        /// <summary>Where the walk cycle is (radians; a foot lands at pi/2 + k pi) and how much it is walking (0..1), for RunnerSounds.</summary>
        public float GaitPhase => _phase;
        public float GaitAmount => _amp;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            if (hips != null) _hipsBase = hips.localPosition;
            _seed = Random.value * 10f;
        }

        void LateUpdate()
        {
            if (hips == null) return;
            bool walking = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : walkWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 4f;
            _amp = Mathf.MoveTowards(_amp, walking ? 1f : 0f, Time.deltaTime * 6f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / strideLength;
            Pose(_phase, _amp, Time.time + _seed);
        }

        /// <summary>Set every joint for a point in the walk (amp 0 = standing).</summary>
        public void Pose(float phase, float amp, float time)
        {
            if (hips == null) return;
            if (_hipsBase == Vector3.zero) _hipsBase = hips.localPosition;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float stand = 1f - amp;
            float sway = Mathf.Sin(time * 1.3f);           // slow swaying, standing or walking
            float twitch = Mathf.Sin(time * 7.3f) * Mathf.Sin(time * 2.1f);

            // Legs: stiff swings from the hip, the knee barely bending; a little bow-legged.
            hipL.localRotation = Quaternion.Euler(-s * 34f * amp, 0f, -4f);
            hipR.localRotation = Quaternion.Euler(s * 34f * amp, 0f, 4f);
            kneeL.localRotation = Quaternion.Euler(6f + Mathf.Max(0f, c) * 22f * amp, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(6f + Mathf.Max(0f, -c) * 22f * amp, 0f, 0f);

            // Arms: straight out in front (shoulders raised to horizontal), wrists hanging, bobbing
            // with each step and drifting apart and together.
            float bob = s * 5f * amp;
            shoulderL.localRotation = Quaternion.Euler(-88f + bob + sway * 3f, 0f, -4f + sway * 3f);
            shoulderR.localRotation = Quaternion.Euler(-86f - bob - sway * 3f, 0f, 4f + sway * 3f);
            elbowL.localRotation = Quaternion.Euler(-6f + twitch * 3f, 0f, 0f);
            elbowR.localRotation = Quaternion.Euler(-8f - twitch * 3f, 0f, 0f);

            // Body: pitched forward, rocking side to side with each lurching step.
            float rock = s * 9f * amp + sway * 4f * stand;
            float dip = Mathf.Abs(c) * 0.05f * amp;
            hips.localPosition = _hipsBase + new Vector3(s * 0.03f * amp, -dip - 0.03f, 0f);
            hips.localRotation = Quaternion.Euler(0f, 0f, rock * 0.5f);
            torso.localRotation = Quaternion.Euler(14f + 4f * amp, s * 6f * amp, -rock);
            // Head: lolling to one side, nodding with the steps, now and then a twitch.
            head.localRotation = Quaternion.Euler(-6f + c * 6f * amp + twitch * 4f, sway * 8f, 16f + rock * 0.6f);
        }
    }
}
