using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Race Car runner. The wheels roll with the car's speed. On every turn the car
    /// drifts: the chassis pivots on its front axle so the rear swings out wide, the front wheels
    /// steer into the turn, and the car catches the slide and straightens as the turn ends. Turning,
    /// and pulling away from a standstill, the rear wheels spin up in a burnout and pour tyre smoke.
    /// Works for the player, online opponents (RemoteRunner) and the Skins preview (which shows a
    /// drift every few seconds).
    /// </summary>
    public class RaceCarAnimator : MonoBehaviour
    {
        public Transform chassis;                       // pivots on the front axle
        public Transform wheelFL, wheelFR, wheelRL, wheelRR;
        public Transform steerL, steerR;                // front wheel steering pivots
        public float frontRadius = 0.24f, rearRadius = 0.27f;
        public Vector3 rearLeftTyre, rearRightTyre;     // where smoke pours from (chassis space)
        public Material smokeMaterial;

        [Tooltip("Degrees of drift per degree-per-second of turning.")]
        public float driftPerTurnRate = 0.13f;
        public float maxDrift = 38f;

        CardinalMover _mover;
        RemoteRunner _remote;
        float _prevYaw;
        bool _hasYaw;
        float _drift, _driftVel;           // current slide angle (a damped spring, so it overshoots and catches)
        /// <summary>How far the car is sliding sideways right now, in degrees (for the tyres' squeal in RunnerSounds).</summary>
        public float DriftAngle => _drift;
        float _spinFront, _spinRear;
        float _amp, _launch;               // moving 0..1; burnout after pulling away
        bool _wasMoving;

        // Tyre smoke: a small pool of puffs that stay where they were left as the car drives on.
        const int Puffs = 22;
        Transform[] _puffs;
        Vector3[] _puffPos;
        float[] _puffAge;
        int _nextPuff;
        float _smokeTimer;
        MaterialPropertyBlock _block;
        static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");

        /// <summary>When what it leaves in the world must go (see <see cref="LooseTrail"/>).</summary>
        readonly LooseTrail _loose = new LooseTrail();

        void ClearLoose()
        {
            if (_puffs != null) for (int i = 0; i < _puffs.Length; i++) { _puffAge[i] = 99f; if (_puffs[i] != null) _puffs[i].gameObject.SetActive(false); }
        }

        void OnDisable() { ClearLoose(); _loose.Forget(); }

        void Start()
        {
            _loose.Body = chassis != null ? chassis.GetComponentInChildren<Renderer>() : null;
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            _block = new MaterialPropertyBlock();
            BuildSmoke();
        }

        void BuildSmoke()
        {
            if (smokeMaterial == null) return;
            _puffs = new Transform[Puffs];
            _puffPos = new Vector3[Puffs];
            _puffAge = new float[Puffs];
            for (int i = 0; i < Puffs; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "TyreSmoke";
                Destroy(go.GetComponent<Collider>());
                go.layer = gameObject.layer;
                go.transform.SetParent(transform, false);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = smokeMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                _puffs[i] = go.transform;
                _puffAge[i] = 99f;
            }
        }

        void LateUpdate()
        {
            // (Never a long step: after a slow frame, such as a big maze being built, the springs below would overshoot,
            // grow without limit and leave the model with a broken rotation for good.)
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            bool preview = _mover == null && _remote == null;
            bool leave = preview || _loose.MayLeave(transform.position, dt);
            if (!leave) ClearLoose();
            if (dt <= 0f) return;
            bool moving = _mover != null ? _mover.IsMoving : _remote == null || _remote.IsMoving;
            float speed = RollingParts.Speed(_mover, _remote, 3.2f);   // (the real speed, momentum included: the wheels keep up with the car)

            // How fast the car is turning (degrees per second), from its own heading.
            float yaw = transform.eulerAngles.y;
            float yawRate = 0f;
            if (_hasYaw) yawRate = Mathf.DeltaAngle(_prevYaw, yaw) / dt;
            _prevYaw = yaw; _hasYaw = true;
            if (preview)
            {
                // The preview spins slowly on its turntable: ignore that, and show off a drift every few seconds.
                float cycle = Mathf.Repeat(Time.time, 4f);
                yawRate = cycle < 0.35f ? 300f * Mathf.Sin(cycle / 0.35f * Mathf.PI) : 0f;
            }

            _amp = Mathf.MoveTowards(_amp, moving ? 1f : 0f, dt * 4f);
            if (moving && !_wasMoving) _launch = 0.55f; // pulling away: a short burnout
            _wasMoving = moving;
            _launch = Mathf.Max(0f, _launch - dt);

            // Drift: a damped spring chasing the turn, so the rear swings wide, then the car catches it.
            float target = Mathf.Clamp(yawRate * driftPerTurnRate, -maxDrift, maxDrift);
            _driftVel += ((target - _drift) * 90f - _driftVel * 11f) * dt;
            _drift += _driftVel * dt;
            if (chassis != null) chassis.localRotation = Quaternion.Euler(0f, _drift, -_drift * 0.08f);
            float steer = Mathf.Clamp(-_drift * 0.9f, -30f, 30f); // counter-steer against the slide
            if (steerL != null) steerL.localRotation = Quaternion.Euler(0f, steer, 0f);
            if (steerR != null) steerR.localRotation = Quaternion.Euler(0f, steer, 0f);

            // Wheels: roll with the speed; in a burnout the rear wheels spin far faster than the car moves.
            bool turning = Mathf.Abs(yawRate) > 60f;
            float burnout = Mathf.Max(turning ? 1f : 0f, _launch > 0f ? 1f : 0f);
            float roll = speed * _amp;
            // (Five spokes: the wheels repeat every 72 degrees, so what's drawn never turns enough a frame to strobe: RollingParts.)
            _spinFront += RollingParts.Step(roll / frontRadius * Mathf.Rad2Deg * dt, 72f);
            _spinRear += RollingParts.Step((roll + burnout * 14f) / rearRadius * Mathf.Rad2Deg * dt, 72f);
            SpinWheel(wheelFL, _spinFront);
            SpinWheel(wheelFR, _spinFront);
            SpinWheel(wheelRL, _spinRear);
            SpinWheel(wheelRR, _spinRear);

            UpdateSmoke(dt, leave && burnout > 0f);
        }

        static void SpinWheel(Transform w, float angle)
        {
            if (w != null) w.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }

        void UpdateSmoke(float dt, bool burning)
        {
            if (_puffs == null) return;
            // Pour new puffs from both rear tyres while burning rubber.
            if (burning && chassis != null)
            {
                _smokeTimer -= dt;
                if (_smokeTimer <= 0f)
                {
                    _smokeTimer = 0.05f;
                    Spawn(chassis.TransformPoint(rearLeftTyre));
                    Spawn(chassis.TransformPoint(rearRightTyre));
                }
            }
            for (int i = 0; i < Puffs; i++)
            {
                if (_puffAge[i] > 1.4f) { if (_puffs[i].gameObject.activeSelf) _puffs[i].gameObject.SetActive(false); continue; }
                _puffAge[i] += dt;
                float a = _puffAge[i] / 1.4f;
                _puffPos[i] += Vector3.up * (0.5f * dt);
                _puffs[i].position = _puffPos[i];            // stays put in the world as the car moves on
                _puffs[i].rotation = Quaternion.identity;
                _puffs[i].localScale = Vector3.one * Mathf.Lerp(0.35f, 1.7f, Mathf.Sqrt(a));
                _block.SetColor(BaseColourId, new Color(0.88f, 0.88f, 0.9f, 0.55f * (1f - a) * (1f - a)));
                _puffs[i].GetComponent<MeshRenderer>().SetPropertyBlock(_block);
            }
        }

        void Spawn(Vector3 at)
        {
            int i = _nextPuff;
            _nextPuff = (_nextPuff + 1) % Puffs;
            _puffAge[i] = 0f;
            _puffPos[i] = at + new Vector3(Random.Range(-0.1f, 0.1f), 0.1f, Random.Range(-0.1f, 0.1f));
            _puffs[i].gameObject.SetActive(true);
            _puffs[i].position = _puffPos[i];
        }
    }
}
