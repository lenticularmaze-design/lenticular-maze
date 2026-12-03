using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Minotaur runner. Moving, he charges like a bull: leaning far forward with his
    /// head down and horns out front, heavy pounding strides, the free arm pumping and the labrys
    /// held up ready, his tail streaming behind. Standing still he looms, breathing heavily; every
    /// few seconds he snorts (a toss of the head, ears flicking), and now and then he paws the
    /// ground with a hoof like a bull about to charge. Without a player (the Skins preview) he runs in place.
    /// </summary>
    public class MinotaurAnimator : MonoBehaviour
    {
        public Transform hips, torso, head, tail, earL, earR;
        public Transform shoulderL, shoulderR, elbowL, elbowR;
        public Transform hipL, hipR, kneeL, kneeR;

        [Tooltip("Metres per stride; sets how fast the legs cycle for a given running speed.")]
        public float strideLength = 1.7f;
        [Tooltip("Run in place when there's no player to follow (Skins preview).")]
        public bool runWithoutPlayer = true;
        [Tooltip("How high his hips ride at a run (before the bounce), and standing: so his hooves meet the ground.")]
        public float runHeight = 0.95f, standHeight = 0.979f;

        CardinalMover _mover;
        RemoteRunner _remote;
        Vector3 _hipsBase;
        float _phase, _amp;
        /// <summary>Where the walk cycle is (radians; a foot lands at pi/2 + k pi) and how much it is walking (0..1), for RunnerSounds.</summary>
        public float GaitPhase => _phase;
        public float GaitAmount => _amp;

        // Snorting and pawing the ground (standing only).
        float _nextSnort, _snortStart = -10f, _nextPaw, _pawStart = -10f;
        // Charging a wall (The Minotaur arcade mode): the wind-up, then the blitz through it.
        float _chargeStart = -10f, _chargeEnd = -10f;
        const float BlitzTime = 0.55f;

        /// <summary>
        /// Wind up to charge through a wall (seconds until he goes): he paws the ground hard, drops
        /// his head with the horns out front, rocks back on his heels trembling with effort, then
        /// lunges forward low and fast for the blitz.
        /// </summary>
        public void Charge(float windup)
        {
            float now = Time.time;
            _chargeStart = now;
            _chargeEnd = now + Mathf.Max(0.2f, windup);
            _pawStart = now - PawTime * 0.15f;
            _snortStart = _chargeEnd - SnortTime * 0.6f;
        }
        const float SnortTime = 0.7f, PawTime = 1.6f;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            if (hips != null && _hipsBase == Vector3.zero) _hipsBase = hips.localPosition;
            _nextSnort = Time.time + Random.Range(1.5f, 3f);
            _nextPaw = Time.time + Random.Range(3f, 6f);
        }

        void LateUpdate()
        {
            if (hips == null) return;
            bool running = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : runWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 4f;
            _amp = Mathf.MoveTowards(_amp, running ? 1f : 0f, Time.deltaTime * 6f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / strideLength;

            float now = Time.time;
            if (now >= _nextSnort)
            {
                if (_amp < 0.3f) _snortStart = now;
                _nextSnort = now + Random.Range(2.5f, 5f);
            }
            if (now >= _nextPaw)
            {
                if (_amp < 0.05f && now - _snortStart > SnortTime) _pawStart = now;
                _nextPaw = now + Random.Range(5f, 9f);
            }
            Pose(_phase, _amp, now);
            ChargePose(now);
        }

        /// <summary>On top of the normal pose while charging: the wind-up lean and tremble, then the low lunge.</summary>
        void ChargePose(float now)
        {
            if (now >= _chargeEnd + BlitzTime || now < _chargeStart) return;
            if (now < _chargeEnd)
            {
                // Rocking back, head dropping lower and lower, the whole body shaking with effort.
                float k = Mathf.Clamp01((now - _chargeStart) / (_chargeEnd - _chargeStart));
                float shake = Mathf.Sin(now * 70f) * 0.02f * k;
                hips.localPosition += new Vector3(shake, -0.1f * k, -0.18f * k);
                torso.localRotation = Quaternion.Euler(30f * k, 0f, Mathf.Sin(now * 55f) * 3f * k) * torso.localRotation;
                head.localRotation = Quaternion.Euler(28f * k, 0f, 0f) * head.localRotation;
                // (Pawing all the way through the wind-up.)
                if (now - _pawStart > PawTime * 0.85f) _pawStart = now - PawTime * 0.15f;
            }
            else
            {
                // The blitz: thrown forward, low, horns first.
                float u = (now - _chargeEnd) / BlitzTime, lunge = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                hips.localPosition += new Vector3(0f, -0.08f * lunge, 0.25f * lunge);
                torso.localRotation = Quaternion.Euler(38f * lunge, 0f, 0f) * torso.localRotation;
                head.localRotation = Quaternion.Euler(22f * lunge, 0f, 0f) * head.localRotation;
            }
        }

        /// <summary>Set every joint for a point in the run (amp 0 = standing).</summary>
        public void Pose(float phase, float amp, float time)
        {
            if (hips == null) return;
            if (_hipsBase == Vector3.zero) _hipsBase = hips.localPosition;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float stand = 1f - amp;
            float breathe = Mathf.Sin(time * 2.1f) * stand;

            // A snort: the head jerks up and back, then settles (0..1..0 over SnortTime).
            float st = (time - _snortStart) / SnortTime;
            float snort = st >= 0f && st < 1f ? Mathf.Sin(st * Mathf.PI) * (1f - st * 0.4f) : 0f;
            snort *= stand;
            // Pawing: the right hoof scrapes back along the ground three times.
            float pt = (time - _pawStart) / PawTime;
            float paw = pt >= 0f && pt < 1f ? Mathf.Sin(pt * Mathf.PI) : 0f;
            float scrape = paw * Mathf.Sin(pt * Mathf.PI * 6f);
            paw *= stand;
            scrape *= stand;

            // Legs: big pounding strides; standing, planted wide and braced. The right leg paws.
            hipL.localRotation = Quaternion.Euler(-s * 46f * amp - 8f * stand, 0f, -7f * stand);
            hipR.localRotation = Quaternion.Euler(s * 46f * amp + 6f * stand - 22f * paw + scrape * 18f, 0f, 7f * stand);
            kneeL.localRotation = Quaternion.Euler(10f + Mathf.Max(0f, c) * 86f * amp + Mathf.Max(0f, -c) * 22f * amp + 14f * stand, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(10f + Mathf.Max(0f, -c) * 86f * amp + Mathf.Max(0f, c) * 22f * amp + 12f * stand + 40f * paw, 0f, 0f);

            // Left arm: pumping with the run; standing, hanging heavy, fist clenched forward.
            shoulderL.localRotation = Quaternion.Euler(s * 50f * amp - 8f * stand + breathe * 2f, 0f, -10f - 6f * stand);
            elbowL.localRotation = Quaternion.Euler(-70f * amp - s * 12f * amp - 30f * stand, 0f, 0f);
            // Right arm: the labrys held up and ready (forearm forward so the axe stands up), rocking with the stride.
            shoulderR.localRotation = Quaternion.Euler(-s * 16f * amp + 8f * stand - breathe * 2f, 0f, 24f + 4f * stand);
            elbowR.localRotation = Quaternion.Euler(-88f - s * 6f * amp, 0f, 0f);

            // Body: a heavy bounce, a deep forward lean into the charge; standing, slightly hunched and breathing hard.
            float bounce = (Mathf.Abs(c) - 0.5f) * 0.1f * amp;
            hips.localPosition = new Vector3(_hipsBase.x, Mathf.Lerp(runHeight, standHeight, stand) + bounce - 0.03f * paw, _hipsBase.z);
            float twist = s * 7f * amp;
            torso.localRotation = Quaternion.Euler(24f * amp + 8f * stand + breathe * 2.5f - 4f * snort, twist, 0f);
            // Head down, horns out front, while charging; a toss of the head when he snorts.
            head.localRotation = Quaternion.Euler(16f * amp + 4f * stand - 24f * snort, -twist * 0.6f + Mathf.Sin(time * 0.7f) * 8f * stand, snort * 6f);
            float flick = snort * 30f + Mathf.Sin(time * 9f) * 4f * amp;
            if (earL != null) earL.localRotation = Quaternion.Euler(0f, 0f, flick);
            if (earR != null) earR.localRotation = Quaternion.Euler(0f, 0f, -flick);
            // The tail: streaming out behind at a run, swishing lazily when standing.
            // (Negative: the tail hangs down and back, and lifts out behind him; a positive turn sent it forward through his body.)
            if (tail != null) tail.localRotation = Quaternion.Euler(-(150f - 55f * amp + Mathf.Sin(phase * 2f) * 6f * amp), Mathf.Sin(time * 1.6f) * 22f * stand + s * 10f * amp, 0f);
        }
    }
}
