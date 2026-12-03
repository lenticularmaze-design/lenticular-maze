using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Tank runner.
    /// - Treads and road wheels roll with its speed. Turning, it pivots like a real tank: the two
    ///   treads run in opposite directions, so it spins on the spot.
    /// - The hull squats back as it pulls away and nods forward as it stops (a damped spring), and
    ///   rocks a little as it pivots.
    /// - The turret is stabilised: as the hull swings round, the turret lags behind and then catches
    ///   up. Every few seconds the main gun sweeps out to one side, holds, and swings back.
    /// Works for the player, online opponents (RemoteRunner) and the Skins preview. The tank is
    /// small enough that the gun, at any angle, never reaches a wall.
    /// </summary>
    public class TankAnimator : MonoBehaviour
    {
        public Transform hull, turret, gun;
        public Transform[] wheelsL, wheelsR;
        public Material topL, topR, lowL, lowR;  // each track's top run and ground run
        public float wheelRadius = 0.09f;
        public float trackWidth = 0.72f;       // distance between the treads' centres
        public float runLength = 0.88f;        // length of the straight runs
        public float treadTiling = 11f;        // tread links along a run

        [Tooltip("Degrees per second the turret can traverse (it lags the hull through turns).")]
        public float traverseSpeed = 110f;

        CardinalMover _mover;
        RemoteRunner _remote;
        float _prevYaw, _amp;
        bool _hasYaw, _wasMoving;
        float _treadL, _treadR, _wheelL, _wheelR;
        float _pitch, _pitchVel, _roll, _rollVel;
        float _turretWorldYaw;                 // the turret's heading in the world
        bool _turretInit;

        // Gun sweep: offset from straight ahead, eased toward a target that changes now and then.
        float _sweep, _sweepTarget, _nextSweep, _sweepHoldUntil;
        bool _sweepOut;

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            _nextSweep = Time.time + Random.Range(2f, 4.5f);
        }

        void LateUpdate()
        {
            // (Never a long step: after a slow frame, such as a big maze being built, the springs below would overshoot,
            // grow without limit and leave the model with a broken rotation for good.)
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f) return;
            bool preview = _mover == null && _remote == null;
            bool moving = _mover != null ? _mover.IsMoving : _remote != null && _remote.IsMoving;
            float speed = RollingParts.Speed(_mover, _remote, 3f);   // (the real speed, momentum included)

            // How fast the hull is turning, from its heading (degrees per second; + = clockwise from above).
            float yaw = transform.eulerAngles.y;
            float yawRate = _hasYaw ? Mathf.DeltaAngle(_prevYaw, yaw) / dt : 0f;
            _prevYaw = yaw; _hasYaw = true;
            if (preview)
            {
                // On the turntable: show a short drive, then a pivot, now and then.
                float cycle = Mathf.Repeat(Time.time, 5f);
                moving = cycle > 1f && cycle < 2.6f;
                yawRate = cycle > 3.2f && cycle < 3.8f ? 250f : 0f;
            }

            _amp = Mathf.MoveTowards(_amp, moving ? 1f : 0f, dt * 3.5f);
            float v = speed * _amp;
            float spin = yawRate * Mathf.Deg2Rad * trackWidth * 0.5f; // each tread's speed from the pivot
            float vl = v + spin, vr = v - spin;

            // Treads: the links slide round; road wheels roll.
            // (What's drawn never slides more than a third of a bar, or turns a road wheel more than a third of a sixth, in
            // a frame: past that the eye can't follow it and it strobes. RollingParts.)
            float bar = runLength / Mathf.Max(1f, treadTiling);
            _treadL += RollingParts.Step(vl * dt, bar); _treadR += RollingParts.Step(vr * dt, bar);
            _wheelL += RollingParts.Step(vl / wheelRadius * Mathf.Rad2Deg * dt, 60f);
            _wheelR += RollingParts.Step(vr / wheelRadius * Mathf.Rad2Deg * dt, 60f);
            // Relative to the hull, the top run carries forward and the ground run back, as the track loops round.
            float perMetre = treadTiling / runLength;
            if (topL != null) topL.SetTextureOffset("_BaseMap", new Vector2(_treadL * perMetre, 0f));
            if (topR != null) topR.SetTextureOffset("_BaseMap", new Vector2(_treadR * perMetre, 0f));
            if (lowL != null) lowL.SetTextureOffset("_BaseMap", new Vector2(-_treadL * perMetre, 0f));
            if (lowR != null) lowR.SetTextureOffset("_BaseMap", new Vector2(-_treadR * perMetre, 0f));
            if (wheelsL != null) foreach (var w in wheelsL) if (w != null) w.localRotation = Quaternion.Euler(_wheelL, 0f, 90f);
            if (wheelsR != null) foreach (var w in wheelsR) if (w != null) w.localRotation = Quaternion.Euler(_wheelR, 0f, 90f);

            // Hull: a kick when pulling away or stopping, then a damped spring settles it; a lean in pivots.
            if (moving && !_wasMoving) _pitchVel -= 55f;   // squat back
            if (!moving && _wasMoving) _pitchVel += 45f;   // nod forward
            _wasMoving = moving;
            _pitchVel += (-_pitch * 160f - _pitchVel * 9f) * dt;
            _pitch += _pitchVel * dt;
            float rollTarget = Mathf.Clamp(yawRate * 0.012f, -3f, 3f);
            _rollVel += ((rollTarget - _roll) * 120f - _rollVel * 10f) * dt;
            _roll += _rollVel * dt;
            float rumble = Mathf.Sin(Time.time * 37f) * 0.25f * _amp;
            if (hull != null) hull.localRotation = Quaternion.Euler(_pitch + rumble, 0f, -_roll);

            // Gun sweep: every few seconds swing out to one side, hold, then come back to the front.
            if (Time.time >= _nextSweep && !_sweepOut)
            {
                _sweepOut = true;
                _sweepTarget = (Random.value < 0.5f ? -1f : 1f) * Random.Range(45f, 100f);
                _sweepHoldUntil = -1f;
            }
            if (_sweepOut && Mathf.Abs(_sweep - _sweepTarget) < 0.5f)
            {
                if (_sweepHoldUntil < 0f) _sweepHoldUntil = Time.time + Random.Range(0.6f, 1.4f);
                else if (Time.time >= _sweepHoldUntil)
                {
                    _sweepOut = false;
                    _sweepTarget = 0f;
                    _nextSweep = Time.time + Random.Range(3f, 7f);
                }
            }
            _sweep = Mathf.MoveTowards(_sweep, _sweepTarget, 55f * dt);

            // Turret: stabilised in the world, traversing toward the hull's heading plus the sweep.
            if (turret != null && turret.parent != null)
            {
                float hullYaw = turret.parent.eulerAngles.y;
                if (!_turretInit || preview) { _turretWorldYaw = hullYaw + _sweep; _turretInit = true; }
                else _turretWorldYaw = Mathf.MoveTowardsAngle(_turretWorldYaw, hullYaw + _sweep, traverseSpeed * dt);
                turret.localRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(hullYaw, _turretWorldYaw), 0f);
            }
            // The gun lifts a touch while sweeping, as if searching.
            if (gun != null) gun.localRotation = Quaternion.Euler(-Mathf.Abs(_sweep) * 0.06f - 1f, 0f, 0f);
        }
    }
}
