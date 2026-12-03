using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Footballer and her ball. Running, she dribbles: an athlete's run (a slight lean,
    /// arms swinging), and every other stride the right boot nudges the ball on ahead, so it rolls
    /// out in front, slows, and is met again. Standing still, she freestyles: the ball is flicked up
    /// and kept in the air with a loop of touches (instep, instep, knee, knee, a run of headers...),
    /// each leg rising to meet it, arms out for balance and her eyes on the ball. Without a player
    /// (the Skins preview) she just freestyles. (Her ponytail swings on its own joints: SwayJoints.)
    ///
    /// The model is bound in <see cref="Bind"/>: standing relaxed, legs apart, arms hanging a little
    /// out from her sides.
    /// </summary>
    public class FootballerAnimator : MonoBehaviour
    {
        public Transform hips, torso, head;
        public Transform shoulderL, shoulderR, elbowL, elbowR;
        public Transform hipL, hipR, kneeL, kneeR, footL, footR;
        public Transform ball;

        [Tooltip("Metres per stride; sets how fast the legs cycle for a given running speed.")]
        public float strideLength = 1.5f;
        [Tooltip("Dribble in place when there's no player to follow (otherwise: freestyle).")]
        public bool runWithoutPlayer = false;

        public const float BallRadius = 0.11f;
        // Her boot's sole in its foot joint's own space: under the heel and under the toe (the studs' tips).
        static readonly Vector3 Heel = new Vector3(0f, -0.083f, -0.05f), Toe = new Vector3(0f, -0.083f, 0.16f);

        CardinalMover _mover;
        RemoteRunner _remote;
        Vector3 _hipsBase;
        float _phase, _amp = 1f, _freestyleT;
        /// <summary>Where the walk cycle is (radians; a foot lands at pi/2 + k pi) and how much it is walking (0..1), for RunnerSounds.</summary>
        public float GaitPhase => _phase;
        public float GaitAmount => _amp;
        Quaternion _spin = Quaternion.identity;

        // ---- Freestyle: the loop of touches ----
        enum Touch { RightFoot, LeftFoot, RightKnee, LeftKnee, Head }

        static readonly Touch[] Routine =
        {
            Touch.RightFoot, Touch.LeftFoot, Touch.RightFoot, Touch.LeftFoot, Touch.RightKnee, Touch.LeftKnee,
            Touch.RightFoot, Touch.Head, Touch.Head, Touch.Head, Touch.RightFoot, Touch.LeftFoot, Touch.RightKnee, Touch.RightFoot,
        };

        /// <summary>Where the ball's centre is at a touch (relative to the runner).</summary>
        static Vector3 TouchPoint(Touch t) => t switch
        {
            Touch.RightFoot => new Vector3(0.11f, 0.30f, 0.30f),
            Touch.LeftFoot => new Vector3(-0.11f, 0.30f, 0.30f),
            Touch.RightKnee => new Vector3(0.11f, 1.05f, 0.29f),   // on top of the raised thigh
            Touch.LeftKnee => new Vector3(-0.11f, 1.05f, 0.29f),
            _ => new Vector3(0f, 1.86f, 0.07f),                   // (just over her forehead)
        };

        /// <summary>How long the ball takes to reach this touch, and how high it rises on the way.</summary>
        static (float time, float lift) Flight(Touch from, Touch to)
        {
            if (to == Touch.Head && from == Touch.Head) return (0.6f, 0.55f);
            if (to == Touch.Head || from == Touch.Head) return (0.62f, 0.4f);
            return (0.44f, 0.38f);
        }

        // The flick that starts it: from the ball resting at his feet up to the first touch.
        static readonly Vector3 Rest = new Vector3(0.07f, BallRadius, 0.36f);
        const float FlickTime = 0.4f;

        static float s_routineLength = -1f;
        static float RoutineLength
        {
            get
            {
                if (s_routineLength > 0f) return s_routineLength;
                float sum = 0f;
                for (int i = 0; i < Routine.Length; i++) sum += Flight(Routine[i], Routine[(i + 1) % Routine.Length]).time;
                return s_routineLength = sum;
            }
        }

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            if (hips != null) _hipsBase = hips.localPosition;
            bool moving = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : runWithoutPlayer;
            _amp = moving ? 1f : 0f;
        }

        void LateUpdate()
        {
            if (hips == null) return;
            bool running = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : runWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 4f;
            _amp = Mathf.MoveTowards(_amp, running ? 1f : 0f, Time.deltaTime * 5f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / strideLength;
            // The freestyle clock starts again each time he comes to a stop.
            if (_amp > 0.5f) _freestyleT = 0f;
            else _freestyleT += Time.deltaTime;

            // The ball spins as it rolls (forward, at the running speed) or in the air (a steady backspin).
            float spinRate = _amp * speed / BallRadius * Mathf.Rad2Deg + (1f - _amp) * 300f;
            _spin = Quaternion.AngleAxis(spinRate * Time.deltaTime, Vector3.right) * _spin;
            Apply(_phase, _amp, Time.time, _freestyleT);
        }

        /// <summary>The pose the model is made in and bound in (RunnerLibrary.BuildFootballer): standing relaxed, legs
        /// apart (4.5 degrees each side), knees soft, arms hanging a little out from her sides, elbows soft, soles flat.</summary>
        public void Bind()
        {
            hipL.localRotation = Quaternion.Euler(-1f, 0f, -4.5f);
            hipR.localRotation = Quaternion.Euler(-1f, 0f, 4.5f);
            kneeL.localRotation = Quaternion.Euler(3f, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(3f, 0f, 0f);
            footL.localRotation = Quaternion.Euler(-2f, 0f, 4.5f);
            footR.localRotation = Quaternion.Euler(-2f, 0f, -4.5f);
            shoulderL.localRotation = Quaternion.Euler(-2f, 0f, -9f);
            shoulderR.localRotation = Quaternion.Euler(-2f, 0f, 9f);
            elbowL.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            elbowR.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            hips.localRotation = torso.localRotation = head.localRotation = Quaternion.identity;
        }

        /// <summary>Set every joint and the ball for a moment (amp 1 = running and dribbling, 0 = freestyling).</summary>
        public void Apply(float phase, float amp, float time, float freestyleT)
        {
            if (hips == null) return;
            if (_hipsBase == Vector3.zero) _hipsBase = hips.localPosition;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float still = 1f - amp;

            // ---- The run (the base pose; freestyle touches are added on top below) ----
            hipL.localRotation = Quaternion.Euler(-s * 40f * amp, 0f, -4.5f * still);
            hipR.localRotation = Quaternion.Euler(s * 40f * amp, 0f, 4.5f * still);
            kneeL.localRotation = Quaternion.Euler(6f + Mathf.Max(0f, c) * 70f * amp + Mathf.Max(0f, -c) * 20f * amp + 12f * still, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(6f + Mathf.Max(0f, -c) * 70f * amp + Mathf.Max(0f, c) * 20f * amp + 12f * still, 0f, 0f);
            // (standing, the ankles take back the knees' bend, so her soles lie flat, legs apart)
            footL.localRotation = Quaternion.Euler(-10f * Mathf.Max(0f, s) * amp - 18f * still, 0f, 4.5f * still);
            footR.localRotation = Quaternion.Euler(-10f * Mathf.Max(0f, -s) * amp - 18f * still, 0f, -4.5f * still);
            // Arms: swinging opposite the legs; standing, held out a little for balance.
            shoulderL.localRotation = Quaternion.Euler(s * 38f * amp, 0f, -6f - 24f * still);
            shoulderR.localRotation = Quaternion.Euler(-s * 38f * amp, 0f, 6f + 24f * still);
            elbowL.localRotation = Quaternion.Euler(-70f * amp - 30f * still + s * 10f * amp, 0f, 0f);
            elbowR.localRotation = Quaternion.Euler(-70f * amp - 30f * still - s * 10f * amp, 0f, 0f);
            float bounce = (Mathf.Abs(c) - 0.5f) * 0.07f * amp;
            float twist = s * 8f * amp;
            float lean = 10f * amp;
            float headPitch = -8f * amp;

            // ---- The ball while dribbling: nudged on by the right boot every other stride ----
            // A touch happens when the right leg is at the front of its swing (s = -1).
            float u = Mathf.Repeat((phase - 1.5f * Mathf.PI) / (2f * Mathf.PI), 1f);    // 0 at the touch, round to the next
            float roll = Mathf.Sin(u * Mathf.PI);
            var dribble = new Vector3(0.07f, BallRadius + 0.04f * Mathf.Max(0f, Mathf.Sin(u / 0.25f * Mathf.PI)) * (u < 0.25f ? 1f : 0f), 0.36f + 0.95f * roll * roll);
            // The touch itself: the right foot reaches a little further and flicks.
            float nudge = Mathf.Exp(-(Mathf.Min(u, 1f - u) * Mathf.Min(u, 1f - u)) / 0.004f) * amp;
            footR.localRotation *= Quaternion.Euler(-14f * nudge, 0f, 0f);

            // ---- Freestyle ----
            var juggle = Rest;
            if (still > 0.001f)
            {
                var pose = new FreestylePose();
                juggle = FreestyleBall(freestyleT, ref pose);
                float w = still;
                hipR.localRotation = Quaternion.Euler(-pose.rightHip * w, 0f, 3f * w) * Quaternion.Slerp(Quaternion.identity, hipR.localRotation, amp);
                hipL.localRotation = Quaternion.Euler(-pose.leftHip * w, 0f, -3f * w) * Quaternion.Slerp(Quaternion.identity, hipL.localRotation, amp);
                kneeR.localRotation = Quaternion.Euler(pose.rightKnee * w, 0f, 0f) * kneeR.localRotation;
                kneeL.localRotation = Quaternion.Euler(pose.leftKnee * w, 0f, 0f) * kneeL.localRotation;
                footR.localRotation = Quaternion.Euler(pose.rightAnkle * w, 0f, 0f) * footR.localRotation;
                footL.localRotation = Quaternion.Euler(pose.leftAnkle * w, 0f, 0f) * footL.localRotation;
                lean += pose.lean * w;
                bounce -= pose.crouch * w;
                // Eyes on the ball (and a nod into a header).
                var headWorld = new Vector3(0f, 1.59f, 0.08f); // (her eyes)
                var toBall = juggle - headWorld;
                float look = -Mathf.Atan2(toBall.y, Mathf.Max(0.12f, toBall.z)) * Mathf.Rad2Deg;
                headPitch = Mathf.Lerp(headPitch, Mathf.Clamp(look, -55f, 50f) + pose.nod, w);
            }

            hips.localPosition = _hipsBase + Vector3.up * (bounce - 0.03f * still);
            torso.localRotation = Quaternion.Euler(lean + 2f * still, twist, 0f);
            head.localRotation = Quaternion.Euler(headPitch - lean * 0.6f, -twist * 0.7f, 0f);

            // Freestyling: keep the standing foot on the ground (the hips drop or rise by however far the lowest
            // point of either sole, heel or toe, is off it).
            if (still > 0.001f && footL != null && footR != null)
            {
                float lowest = Mathf.Min(Mathf.Min(SoleY(footL, Heel), SoleY(footL, Toe)), Mathf.Min(SoleY(footR, Heel), SoleY(footR, Toe)));
                hips.localPosition -= Vector3.up * (lowest * still);
            }

            if (ball != null)
            {
                ball.localPosition = Vector3.Lerp(juggle, dribble, amp);
                ball.localRotation = _spin;
            }
        }

        float SoleY(Transform foot, Vector3 point) => transform.InverseTransformPoint(foot.TransformPoint(point)).y;

        /// <summary>How much each joint is bent toward the current touch (degrees), and the body's lean and crouch.</summary>
        struct FreestylePose
        {
            public float rightHip, rightKnee, rightAnkle, leftHip, leftKnee, leftAnkle, lean, crouch, nod;
        }

        /// <summary>
        /// The ball's position at time t into the freestyle, and the pose for it: each touch's limb
        /// rises to meet the ball just before it arrives and drops back after.
        /// </summary>
        static Vector3 FreestyleBall(float t, ref FreestylePose pose)
        {
            Touch prev, next;
            float t0, t1;
            Vector3 a, b;
            float lift;
            if (t < FlickTime)
            {
                // The flick: a little dig of the right boot and the ball pops up to the first touch.
                prev = Touch.RightFoot; next = Routine[0];
                t0 = 0f; t1 = FlickTime;
                a = Rest; b = TouchPoint(next); lift = 0.25f;
            }
            else
            {
                float lt = Mathf.Repeat(t - FlickTime, RoutineLength);
                int i = 0;
                float start = 0f;
                while (true)
                {
                    float dur = Flight(Routine[i], Routine[(i + 1) % Routine.Length]).time;
                    if (lt < start + dur || i == Routine.Length - 1) { t0 = start; t1 = start + dur; break; }
                    start += dur;
                    i++;
                }
                prev = Routine[i];
                next = Routine[(i + 1) % Routine.Length];
                a = TouchPoint(prev); b = TouchPoint(next);
                lift = Flight(prev, next).lift;
                t = lt;
            }
            float tau = Mathf.Clamp01((t - t0) / (t1 - t0));
            var p = Vector3.Lerp(a, b, tau);
            float apex = Mathf.Max(a.y, b.y) + lift;
            p.y += 4f * tau * (1f - tau) * (apex - (a.y + b.y) / 2f);

            // Limbs: the one that just touched drops away; the next rises to meet the ball.
            AddTouchPose(prev, Bell(t - t0), ref pose);
            AddTouchPose(next, Bell(t - t1), ref pose);
            return p;
        }

        static float Bell(float dt) => Mathf.Exp(-dt * dt / 0.018f);

        static void AddTouchPose(Touch touch, float w, ref FreestylePose pose)
        {
            switch (touch)
            {
                case Touch.RightFoot: pose.rightHip += 36f * w; pose.rightKnee += 48f * w; pose.rightAnkle += -18f * w; pose.lean -= 4f * w; break;
                case Touch.LeftFoot: pose.leftHip += 36f * w; pose.leftKnee += 48f * w; pose.leftAnkle += -18f * w; pose.lean -= 4f * w; break;
                case Touch.RightKnee: pose.rightHip += 88f * w; pose.rightKnee += 92f * w; pose.rightAnkle += 20f * w; pose.lean -= 6f * w; break;
                case Touch.LeftKnee: pose.leftHip += 88f * w; pose.leftKnee += 92f * w; pose.leftAnkle += 20f * w; pose.lean -= 6f * w; break;
                default: pose.nod += 18f * w; pose.crouch += 0.05f * w; pose.rightKnee += 14f * w; pose.leftKnee += 14f * w;
                         pose.rightAnkle -= 14f * w; pose.leftAnkle -= 14f * w; pose.lean -= 8f * w; break;   // (soles kept flat)
            }
        }
    }
}
