using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Inmate runner. Moving, he runs: a strong forward lean, knees driving high,
    /// bent arms pumping hard, a springy bounce with each stride. Every few seconds he throws a
    /// nervous look back over one shoulder (head and chest twist round, then snap forward again).
    /// Standing still: a heavy-shouldered tough-guy stance, breathing hard, still glancing back now
    /// and then. Without a player (the Skins preview) he runs in place.
    /// </summary>
    public class InmateAnimator : MonoBehaviour
    {
        public Transform hips, torso, head;
        public Transform shoulderL, shoulderR, elbowL, elbowR;
        public Transform hipL, hipR, kneeL, kneeR;

        [Tooltip("Metres per stride; sets how fast the legs cycle for a given running speed.")]
        public float strideLength = 1.55f;
        [Tooltip("Run in place when there's no player to follow (Skins preview).")]
        public bool runWithoutPlayer = true;
        [Tooltip("How high his hips are (local) running and standing: standing is the pose his model was made in; running, low enough for his feet to reach the ground through the stride.")]
        public float runHeight = 0.94f, standHeight = 0.94f;

        CardinalMover _mover;
        RemoteRunner _remote;
        Vector3 _hipsBase;
        float _phase, _amp;
        /// <summary>Where the walk cycle is (radians; a foot lands at pi/2 + k pi) and how much it is walking (0..1), for RunnerSounds.</summary>
        public float GaitPhase => _phase;
        public float GaitAmount => _amp;

        // Looking over the shoulder.
        float _nextLook, _lookStart, _lookHold, _lookSide;
        const float LookIn = 0.22f, LookOut = 0.25f;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            if (hips != null && _hipsBase == Vector3.zero) _hipsBase = hips.localPosition;   // (Pose may have run already: never take a posed height as the base)
            _nextLook = Time.time + Random.Range(1.5f, 4f);
        }

        void LateUpdate()
        {
            if (hips == null) return;
            bool running = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : runWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 4f;
            _amp = Mathf.MoveTowards(_amp, running ? 1f : 0f, Time.deltaTime * 6f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / strideLength;

            // Now and then: a look back over one shoulder.
            if (Time.time >= _nextLook)
            {
                _lookStart = Time.time;
                _lookHold = Random.Range(0.35f, 0.8f);
                _lookSide = Random.value < 0.5f ? -1f : 1f;
                _nextLook = Time.time + LookIn + _lookHold + LookOut + Random.Range(2.2f, 5.5f);
            }
            Pose(_phase, _amp, Time.time, LookAmount(Time.time) * _lookSide);
        }

        /// <summary>0..1: how far round he's looking (eases in quickly, holds, then snaps back).</summary>
        float LookAmount(float time)
        {
            float t = time - _lookStart;
            if (t < 0f) return 0f;
            if (t < LookIn) return Mathf.SmoothStep(0f, 1f, t / LookIn);
            t -= LookIn;
            if (t < _lookHold) return 1f;
            t -= _lookHold;
            return t < LookOut ? Mathf.SmoothStep(1f, 0f, t / LookOut) : 0f;
        }

        /// <summary>Set every joint for a point in the run (amp 0 = standing; look -1..1 = looking back left/right).</summary>
        public void Pose(float phase, float amp, float time, float look = 0f)
        {
            if (hips == null) return;
            if (_hipsBase == Vector3.zero) _hipsBase = hips.localPosition;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float stand = 1f - amp;
            float breathe = Mathf.Sin(time * 2.4f) * stand;

            // Legs: big thigh swings, the knee driving up on the forward swing and tucking on the back swing.
            hipL.localRotation = Quaternion.Euler(-s * 46f * amp - 4f * stand, 0f, -5f * stand);
            hipR.localRotation = Quaternion.Euler(s * 46f * amp - 4f * stand, 0f, 5f * stand);
            kneeL.localRotation = Quaternion.Euler(8f + Mathf.Max(0f, c) * 85f * amp + Mathf.Max(0f, -c) * 25f * amp + 8f * stand, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(8f + Mathf.Max(0f, -c) * 85f * amp + Mathf.Max(0f, c) * 25f * amp + 8f * stand, 0f, 0f);

            // Arms: bent at about 90 degrees and pumping hard opposite the legs. Standing, they hang
            // a little away from the big chest, fists loose.
            shoulderL.localRotation = Quaternion.Euler(s * 50f * amp + breathe * 2f, 0f, -10f - 8f * stand);
            shoulderR.localRotation = Quaternion.Euler(-s * 50f * amp - breathe * 2f, 0f, 10f + 8f * stand);
            elbowL.localRotation = Quaternion.Euler(-85f * amp - 18f * stand + s * 12f * amp, 0f, 0f);
            elbowR.localRotation = Quaternion.Euler(-85f * amp - 18f * stand - s * 12f * amp, 0f, 0f);

            // Body: a springy bounce (up at mid-stride), a strong forward lean, the chest twisting with the arms.
            float bounce = (Mathf.Abs(c) - 0.5f) * 0.09f * amp;
            hips.localPosition = new Vector3(_hipsBase.x, Mathf.Lerp(runHeight, standHeight, stand) + bounce, _hipsBase.z);
            float twist = s * 10f * amp;
            torso.localRotation = Quaternion.Euler(16f * amp + 3f * stand + breathe * 1.5f, twist + look * 22f, 0f);
            // The head stays level (leaning back against the body's lean) and turns to look back.
            head.localRotation = Quaternion.Euler(-12f * amp - 3f * stand, -twist * 0.7f + look * 62f, look * 6f);
        }
    }
}
