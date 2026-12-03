using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Dragon Dance runner: two dancers under a dragon costume. Running, the
    /// dancers weave from side to side one after another, so a sideways wave travels down the
    /// body from head to tail while the body ripples up and down; the head leads the weave. Standing
    /// still, the dancers bounce on their knees in turn, the head bobs up and down, tilts from side
    /// to side and turns to look about, its jaw snapping. Without a player (the Skins preview) it runs in place.
    /// </summary>
    public class DragonDanceAnimator : MonoBehaviour
    {
        public Transform head, jaw, tail;
        public Transform[] segments;
        public float[] segmentZ;
        public Transform[] dancers, hipL, hipR, kneeL, kneeR;

        [Tooltip("Metres per stride; sets how fast the legs cycle for a given running speed.")]
        public float strideLength = 1.3f;
        [Tooltip("Run in place when there's no player to follow (Skins preview).")]
        public bool runWithoutPlayer = true;

        CardinalMover _mover;
        RemoteRunner _remote;
        float _phase, _amp;
        /// <summary>Where the walk cycle is (radians; a foot lands at pi/2 + k pi) and how much it is walking (0..1), for RunnerSounds.</summary>
        public float GaitPhase => _phase;
        public float GaitAmount => _amp;
        float[] _dancerZ;
        const float HeadZ = 0.42f, HeadY = 1.3f, BodyY = 1.12f, TailZ = -0.74f; // (all of it stays within ~1.2 m of the centre, so it never reaches a wall)

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
        }

        void LateUpdate()
        {
            bool running = _mover != null ? _mover.IsMoving : _remote != null ? _remote.IsMoving : runWithoutPlayer;
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 4f;
            _amp = Mathf.MoveTowards(_amp, running ? 1f : 0f, Time.deltaTime * 4f);
            if (_amp > 0.001f) _phase += Time.deltaTime * Mathf.PI * speed / strideLength;
            Pose(_phase, _amp, Time.time);
        }

        /// <summary>Set the whole costume for a point in the run (amp 0 = standing).</summary>
        public void Pose(float phase, float amp, float time)
        {
            if (head == null || segments == null) return;
            if (_dancerZ == null && dancers != null)
            {
                _dancerZ = new float[dancers.Length];
                for (int d = 0; d < dancers.Length; d++) _dancerZ[d] = dancers[d] != null ? dancers[d].localPosition.z : 0f;
            }
            float stand = 1f - amp;
            float weave = phase * 0.42f;

            // The sideways weave (travelling from head to tail) and the up-and-down ripple.
            float X(float z) => 0.2f * amp * Mathf.Sin(weave - z * 2f) + 0.05f * stand * Mathf.Sin(time * 1.2f - z * 1.5f);
            float Y(float z) => 0.06f * amp * Mathf.Sin(phase - z * 2.6f) + 0.05f * stand * Mathf.Sin(time * 2.6f - z * 1.8f);
            float Yaw(float z) => Mathf.Atan2(X(z + 0.05f) - X(z - 0.05f), 0.1f) * Mathf.Rad2Deg;
            float Pitch(float z) => -Mathf.Atan2(Y(z + 0.05f) - Y(z - 0.05f), 0.1f) * Mathf.Rad2Deg;

            for (int k = 0; k < segments.Length; k++)
            {
                if (segments[k] == null) continue;
                float z = segmentZ != null && k < segmentZ.Length ? segmentZ[k] : -k * 0.34f;
                segments[k].localPosition = new Vector3(X(z), BodyY + Y(z), z);
                segments[k].localRotation = Quaternion.Euler(Pitch(z), Yaw(z), 0f);
            }
            if (tail != null)
            {
                tail.localPosition = new Vector3(X(TailZ), BodyY + Y(TailZ), TailZ);
                tail.localRotation = Quaternion.Euler(Pitch(TailZ) - 6f, Yaw(TailZ) * 1.4f + Mathf.Sin(time * 3f) * 10f, 0f);
            }

            // The head leads the weave; standing, it bobs, tilts and turns to look about.
            float bob = 0.1f * stand * Mathf.Sin(time * 2.6f) + 0.04f * amp * Mathf.Sin(phase * 2f);
            head.localPosition = new Vector3(X(HeadZ), HeadY + Y(HeadZ) + bob, HeadZ);
            float hYaw = Yaw(HeadZ) * 1.3f + 28f * stand * Mathf.Sin(time * 0.7f);
            float hPitch = Pitch(HeadZ) - 14f * stand * Mathf.Sin(time * 2.6f + 0.6f) + 4f * amp * Mathf.Sin(phase * 2f);
            float hRoll = 14f * stand * Mathf.Sin(time * 1.3f) - Yaw(HeadZ) * 0.4f;
            head.localRotation = Quaternion.Euler(hPitch, hYaw, hRoll);
            if (jaw != null) jaw.localRotation = Quaternion.Euler(8f + 10f * Mathf.Max(0f, Mathf.Sin(time * 3.2f)) + 6f * amp, 0f, 0f);

            // The dancers follow the weave, each a little behind the one in front.
            if (dancers == null) return;
            for (int d = 0; d < dancers.Length; d++)
            {
                if (dancers[d] == null) continue;
                float z = _dancerZ[d];
                dancers[d].localPosition = new Vector3(X(z), 0f, z);
                dancers[d].localRotation = Quaternion.Euler(0f, Yaw(z), 0f);
                float p = phase + d * 0.9f;
                float s = Mathf.Sin(p), c = Mathf.Cos(p);
                // Standing: a bounce on the knees, in turn down the line.
                float knees = stand * (16f + 14f * (0.5f + 0.5f * Mathf.Sin(time * 2.6f - d * 0.8f)));
                hipL[d].localRotation = Quaternion.Euler(-s * 38f * amp - knees * 0.6f, 0f, -4f * stand);
                hipR[d].localRotation = Quaternion.Euler(s * 38f * amp - knees * 0.6f, 0f, 4f * stand);
                kneeL[d].localRotation = Quaternion.Euler(6f + Mathf.Max(0f, c) * 74f * amp + Mathf.Max(0f, -c) * 18f * amp + knees, 0f, 0f);
                kneeR[d].localRotation = Quaternion.Euler(6f + Mathf.Max(0f, -c) * 74f * amp + Mathf.Max(0f, c) * 18f * amp + knees, 0f, 0f);
                var hips = hipL[d].parent;
                if (hips != null)
                {
                    float drop = stand * 0.012f * knees * 0.5f + amp * (0.5f - Mathf.Abs(c)) * 0.05f;
                    hips.localPosition = new Vector3(0f, 0.9f - drop * 0.3f, 0f);
                }
            }
        }
    }
}
