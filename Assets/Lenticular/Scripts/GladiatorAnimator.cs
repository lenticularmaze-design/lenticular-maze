using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Gladiator runner. Standing, he holds the ready stance he is built in (Pose(0, 0, 0): legs a little
    /// apart and the knees soft, the shield held low at his left side by its handle, the gladius forward in his right
    /// fist), breathing. Moving, he runs leaning in: knees driving, the shield carried up a little in front of his left
    /// side, bobbing with each stride, the sword arm pumping, its blade pointing forward and up. Every few seconds he
    /// raises the sword to the crowd (his arm forward, the blade straight up) and looks up at the stands, then brings it
    /// back down. His boots' feet (FootL/FootR, ankle joints the usual rig doesn't have) stay level on the ground, so the
    /// long soles never tip through the floor, and go with the shin in the swing (see Ankle). Without a player (the Skins
    /// preview) he runs in place.
    ///
    /// The model is bound in Pose(0, 0, 0), so the standing angles below are the ones it was made in.
    /// </summary>
    public class GladiatorAnimator : MonoBehaviour
    {
        public Transform hips, torso, head;
        public Transform shoulderL, shoulderR, elbowL, elbowR;
        public Transform hipL, hipR, kneeL, kneeR;
        public Transform footL, footR;

        [Tooltip("Metres per stride; sets how fast the legs cycle for a given running speed.")]
        public float strideLength = 1.5f;
        [Tooltip("Run in place when there's no player to follow (Skins preview).")]
        public bool runWithoutPlayer = true;
        [Tooltip("The hips' height standing (the pose he is built in), and how much lower they ride running.")]
        public float standHeight = 1.00f, runDrop = 0.05f;

        CardinalMover _mover;
        RemoteRunner _remote;
        float _phase, _amp;
        /// <summary>Where the walk cycle is (radians; a foot lands at pi/2 + k pi) and how much it is walking (0..1), for RunnerSounds.</summary>
        public float GaitPhase => _phase;
        public float GaitAmount => _amp;

        // Raising the sword to the crowd.
        float _nextSalute, _saluteStart, _saluteHold;
        const float SaluteIn = 0.28f, SaluteOut = 0.3f;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            _nextSalute = Time.time + Random.Range(2f, 4.5f);
        }

        void LateUpdate()
        {
            if (hips == null) return;
            bool running = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : runWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 4f;
            _amp = Mathf.MoveTowards(_amp, running ? 1f : 0f, Time.deltaTime * 6f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / strideLength;

            if (Time.time >= _nextSalute)
            {
                _saluteStart = Time.time;
                _saluteHold = Random.Range(0.6f, 1.1f);
                _nextSalute = Time.time + SaluteIn + _saluteHold + SaluteOut + Random.Range(3.5f, 7f);
            }
            Pose(_phase, _amp, Time.time, SaluteAmount(Time.time));
        }

        /// <summary>0..1: how far the sword is raised (up quickly, held, then back down).</summary>
        float SaluteAmount(float time)
        {
            float t = time - _saluteStart;
            if (t < 0f) return 0f;
            if (t < SaluteIn) return Mathf.SmoothStep(0f, 1f, t / SaluteIn);
            t -= SaluteIn;
            if (t < _saluteHold) return 1f;
            t -= _saluteHold;
            return t < SaluteOut ? Mathf.SmoothStep(1f, 0f, t / SaluteOut) : 0f;
        }

        /// <summary>Set every joint for a point in the run (amp 0 = standing; salute 0..1 = sword raised to the crowd).</summary>
        public void Pose(float phase, float amp, float time, float salute = 0f)
        {
            if (hips == null) return;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float stand = 1f - amp;
            float breathe = Mathf.Sin(time * 2.6f) * stand;

            // Legs: a driving run; standing, legs a little apart, the knees soft (as built). (Angles + back: the hip
            // swings the leg back, the knee bends the shin back.)
            float hipLX = -2f * stand - s * 40f * amp, hipRX = -2f * stand + s * 40f * amp;
            // (SoftPos, not Max: the knee's bend changed rate in a corner twice a stride, flicking his feet and the red cloth
            // between his legs; the owner saw it as a stutter, 2026-12-02.)
            float kneeLX = 4f * stand + (8f + SoftPos(c) * 80f + SoftPos(-c) * 22f) * amp;
            float kneeRX = 4f * stand + (8f + SoftPos(-c) * 80f + SoftPos(c) * 22f) * amp;
            hipL.localRotation = Quaternion.Euler(hipLX, 0f, -3f * stand - amp);
            hipR.localRotation = Quaternion.Euler(hipRX, 0f, 3f * stand + amp);
            kneeL.localRotation = Quaternion.Euler(kneeLX, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(kneeRX, 0f, 0f);
            if (footL != null && footR != null)
            {
                footL.localRotation = Quaternion.Euler(Ankle(hipLX, kneeLX), 0f, 0f);
                footR.localRotation = Quaternion.Euler(Ankle(hipRX, kneeRX), 0f, 0f);
            }

            // Shield arm: held low at his side by the handle (as built); running, carried up a little in front of his
            // left side, bobbing with the stride.
            shoulderL.localRotation = Quaternion.Euler(Mathf.Lerp(-6f, -24f, amp) + s * 5f * amp + breathe * 1.2f,
                                                       Mathf.Lerp(-6f, 6f, amp), -10f);
            elbowL.localRotation = Quaternion.Euler(-40f + 2f * amp - s * 3f * amp, 0f, 0f);

            // Sword arm: the blade forward (as built); running, the arm pumping, the blade forward and up; raised to the
            // crowd in a salute, the arm forward and the blade straight up.
            float sh = -8f * stand + (-10f - s * 28f) * amp;
            float el = -30f * stand + (-55f - s * 8f) * amp;
            shoulderR.localRotation = Quaternion.Euler(Mathf.Lerp(sh - breathe * 1.2f, -105f, salute),
                                                       Mathf.Lerp(4f, 0f, salute), Mathf.Lerp(9f, 12f, salute));
            elbowR.localRotation = Quaternion.Euler(Mathf.Lerp(el, -12f, salute), 0f, 0f);

            // Body: a springy bounce, leaning into the run, turning a little with the stride.
            float bounce = (Mathf.Abs(c) - 0.5f) * 0.07f * amp;
            hips.localPosition = new Vector3(0f, standHeight - runDrop * amp + bounce, 0f);
            float twist = s * 7f * amp;
            float lean = 10f * amp;
            torso.localRotation = Quaternion.Euler(lean + breathe * 1.2f - 5f * salute, twist, 0f);
            // The head stays level, and looks up at the stands during the salute.
            head.localRotation = Quaternion.Euler(-lean * 0.8f - 14f * salute, -twist * 0.7f, 0f);
        }

        /// <summary>
        /// The ankle's bend (degrees, + toes down) for a leg's hip and knee bends (+ back). On the ground (the leg under
        /// him or reaching forward, the knee nearly straight) it keeps the foot as level as it was built, so the long sole
        /// never tips its toes or heel through the floor. As the leg swings back and the knee bends (the heel kicked up
        /// behind) the foot goes more and more with the shin, the heel lifting and the foot hanging toes down, spread over
        /// the stride so it never flicks (at most 10 degrees in a twentieth of a stride). Only the leg's own joint angles
        /// count: the feet used to be turned to face the way the shin pointed, laid flat, which turned round when the kick
        /// lifted the shin past level (to 97 degrees) and spun each foot half round and back twice a stride (the owner:
        /// his feet kick out; 2026-11-25).
        /// </summary>
        static float Ankle(float hip, float knee)
        {
            const float built = 2f;   // the shin's tilt back as built (Pose(0, 0, 0): hip -2, knee 4)
            float shin = hip + knee;
            float lift = Mathf.Min(0.75f, 0.45f * Smooth(0f, 40f, hip) + 0.6f * Smooth(25f, 88f, knee));
            return Mathf.Lerp(built - shin, 12f, lift);
        }

        /// <summary>Like Max(0, x), with the corner at 0 rounded off over -0.2..0.2 (so a joint driven by it never changes rate in a jerk).</summary>
        static float SoftPos(float x)
        {
            const float k = 0.2f;
            return x >= k ? x : x <= -k ? 0f : (x + k) * (x + k) / (4f * k);
        }

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
