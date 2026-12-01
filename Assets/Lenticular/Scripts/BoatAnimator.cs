using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Race Boat runner (a twin-hull powerboat).
    /// - Drift: on every turn the boat slides like a powerboat on water. The hull pivots near the
    ///   bow so the stern swings out wide (a damped spring, so it overshoots and catches), and it
    ///   banks into the turn.
    /// - Ride: the bow lifts as it pulls away and settles when it stops; it bobs gently on the water.
    /// - Wake: while moving, foam pours from the stern and spreads out behind in a V, growing and
    ///   fading where it was left.
    /// - Rooster tail: the propeller throws a plume of water up and back in an arc that falls back
    ///   to the water; on turns it sprays harder, thrown out to the outside of the turn.
    /// Works for the player, online opponents (RemoteRunner) and the Skins preview.
    /// </summary>
    public class BoatAnimator : MonoBehaviour
    {
        public Transform chassis;                 // pivots near the bow
        public Vector3 stern;                     // where the wake starts (chassis space)
        public Vector3 propeller;                 // where the rooster tail starts (chassis space)
        public Material foamMaterial, sprayMaterial;

        [Tooltip("Degrees of drift per degree-per-second of turning.")]
        public float driftPerTurnRate = 0.15f;
        public float maxDrift = 38f;

        CardinalMover _mover;
        RemoteRunner _remote;
        float _prevYaw;
        bool _hasYaw, _wasMoving;
        float _drift, _driftVel, _pitch, _pitchVel, _amp;

        // Wake: foam patches left on the water that spread outward and fade.
        const int Foams = 64;
        Transform[] _foam;
        Vector3[] _foamPos, _foamVel;
        float[] _foamAge;
        int _nextFoam;
        float _foamTimer;

        // Rooster tail: droplets thrown from the propeller that arc up and fall back.
        const int Drops = 90;
        Transform[] _drop;
        Vector3[] _dropPos, _dropVel;
        float[] _dropAge;
        int _nextDrop;
        float _dropTimer;

        MaterialPropertyBlock _block;
        static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");
        const float FoamLife = 1.9f, DropLife = 1.0f;

        /// <summary>When what it leaves in the world must go (see <see cref="LooseTrail"/>).</summary>
        readonly LooseTrail _loose = new LooseTrail();

        /// <summary>The foam and spray all gone, at once.</summary>
        void ClearLoose()
        {
            if (_foam != null) for (int i = 0; i < _foam.Length; i++) { _foamAge[i] = 99f; if (_foam[i] != null) _foam[i].gameObject.SetActive(false); }
            if (_drop != null) for (int i = 0; i < _drop.Length; i++) { _dropAge[i] = 99f; if (_drop[i] != null) _drop[i].gameObject.SetActive(false); }
        }

        void OnDisable() { ClearLoose(); _loose.Forget(); }

        void Start()
        {
            _loose.Body = chassis != null ? chassis.GetComponentInChildren<Renderer>() : null;
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            _block = new MaterialPropertyBlock();
            _foam = Pool("Wake", Foams, PrimitiveType.Cylinder, foamMaterial, out _foamAge);
            _foamPos = new Vector3[Foams]; _foamVel = new Vector3[Foams];
            _drop = Pool("Spray", Drops, PrimitiveType.Sphere, sprayMaterial, out _dropAge);
            _dropPos = new Vector3[Drops]; _dropVel = new Vector3[Drops];
        }

        Transform[] Pool(string name, int count, PrimitiveType type, Material mat, out float[] ages)
        {
            ages = new float[count];
            if (mat == null) return null;
            var pool = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                Destroy(go.GetComponent<Collider>());
                go.layer = gameObject.layer;
                go.transform.SetParent(transform, false);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                pool[i] = go.transform;
                ages[i] = 99f;
            }
            return pool;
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
            float speed = _mover != null ? _mover.moveSpeed : _remote != null ? _remote.moveSpeed : 3.2f;

            float yaw = transform.eulerAngles.y;
            float yawRate = _hasYaw ? Mathf.DeltaAngle(_prevYaw, yaw) / dt : 0f;
            _prevYaw = yaw; _hasYaw = true;
            if (preview)
            {
                // On the turntable: show off a slide every few seconds.
                float cycle = Mathf.Repeat(Time.time, 4f);
                yawRate = cycle < 0.4f ? 280f * Mathf.Sin(cycle / 0.4f * Mathf.PI) : 0f;
            }
            _amp = Mathf.MoveTowards(_amp, moving ? 1f : 0f, dt * 3f);

            // Drift and bank: a damped spring chasing the turn.
            float target = Mathf.Clamp(yawRate * driftPerTurnRate, -maxDrift, maxDrift);
            _driftVel += ((target - _drift) * 70f - _driftVel * 9f) * dt;
            _drift += _driftVel * dt;
            // Bow lift: a kick when pulling away or stopping, settling on a spring; planing trims the bow up a little.
            if (moving && !_wasMoving) _pitchVel -= 50f;
            if (!moving && _wasMoving) _pitchVel += 30f;
            _wasMoving = moving;
            _pitchVel += ((-3f * _amp - _pitch) * 90f - _pitchVel * 8f) * dt;
            _pitch += _pitchVel * dt;
            float t = Time.time;
            float bob = Mathf.Sin(t * 2.1f) * 0.012f * (1f - _amp * 0.6f) + Mathf.Sin(t * 13f) * 0.004f * _amp;
            float rock = Mathf.Sin(t * 1.6f) * 1.5f * (1f - _amp) + Mathf.Sin(t * 9f) * 0.5f * _amp;
            if (chassis != null)
            {
                chassis.localRotation = Quaternion.Euler(_pitch, _drift, -_drift * 0.35f + rock);
                var p = chassis.localPosition; p.y = bob; chassis.localPosition = p;
            }

            bool turning = Mathf.Abs(yawRate) > 60f;
            UpdateWake(dt, leave && (moving || turning), speed);
            UpdateSpray(dt, leave && (moving || turning), turning, yawRate);
        }

        void UpdateWake(float dt, bool on, float speed)
        {
            if (_foam == null) return;
            float water = transform.position.y + 0.015f;
            if (on && chassis != null)
            {
                _foamTimer -= dt;
                if (_foamTimer <= 0f)
                {
                    _foamTimer = 0.045f;
                    var right = chassis.right;
                    var back = -chassis.forward;
                    // Each hull throws a wave out to its side (the arms of the V); the propeller churns
                    // a trail of white water straight down the middle.
                    foreach (float side in new[] { -1f, 0f, 1f })
                    {
                        var at = chassis.TransformPoint(stern + new Vector3(side * 0.3f, 0f, 0f));
                        int i = _nextFoam; _nextFoam = (_nextFoam + 1) % Foams;
                        _foamAge[i] = side == 0f ? 0.25f : 0f; // (the churn starts a little bigger and fades sooner)
                        _foamPos[i] = new Vector3(at.x, water, at.z);
                        _foamVel[i] = (right * side * 0.75f + back * 0.25f) * Mathf.Max(0.6f, speed / 5f);
                        _foam[i].gameObject.SetActive(true);
                    }
                }
            }
            for (int i = 0; i < Foams; i++)
            {
                if (_foamAge[i] > FoamLife) { if (_foam[i].gameObject.activeSelf) _foam[i].gameObject.SetActive(false); continue; }
                _foamAge[i] += dt;
                float a = _foamAge[i] / FoamLife;
                _foamPos[i] += _foamVel[i] * dt;
                _foamVel[i] *= 1f - dt * 0.8f;
                _foam[i].position = _foamPos[i] + Vector3.up * (i * 0.0004f); // (a hair apart, so overlapping foam never flickers)
                // Streaks stretched along the way they're moving, so the arms of the V read as lines of foam.
                var flat = new Vector3(_foamVel[i].x, 0f, _foamVel[i].z);
                _foam[i].rotation = flat.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flat) : Quaternion.identity;
                float size = Mathf.Lerp(0.22f, 0.8f, Mathf.Sqrt(a));
                _foam[i].localScale = new Vector3(size * 0.6f, 0.004f, size * 1.6f);
                _block.SetColor(BaseColourId, new Color(0.95f, 0.98f, 1f, 0.7f * (1f - a) * (1f - a)));
                _foam[i].GetComponent<MeshRenderer>().SetPropertyBlock(_block);
            }
        }

        void UpdateSpray(float dt, bool on, bool turning, float yawRate)
        {
            if (_drop == null) return;
            float water = transform.position.y;
            if (on && chassis != null)
            {
                _dropTimer -= dt;
                while (_dropTimer <= 0f)
                {
                    _dropTimer += turning ? 0.006f : 0.009f;
                    var at = chassis.TransformPoint(propeller);
                    int i = _nextDrop; _nextDrop = (_nextDrop + 1) % Drops;
                    _dropAge[i] = 0f;
                    _dropPos[i] = at;
                    // Up and back in a tall arc; out to the side of the turn's outside when turning.
                    var back = -chassis.forward;
                    var side = chassis.right * (-Mathf.Sign(yawRate) * (turning ? 1.6f : 0f));
                    // A tall, narrow plume (a rooster tail rises much higher than it is wide).
                    _dropVel[i] = back * Random.Range(3.2f, 4.4f) + Vector3.up * Random.Range(3.4f, 4.6f) + side
                                  + chassis.right * Random.Range(-0.25f, 0.25f);
                    _drop[i].gameObject.SetActive(true);
                }
            }
            for (int i = 0; i < Drops; i++)
            {
                if (_dropAge[i] > DropLife) { if (_drop[i].gameObject.activeSelf) _drop[i].gameObject.SetActive(false); continue; }
                _dropAge[i] += dt;
                _dropVel[i] += Vector3.down * 9.8f * dt;
                _dropPos[i] += _dropVel[i] * dt;
                if (_dropPos[i].y < water) { _dropAge[i] = 99f; continue; } // back in the water
                float a = _dropAge[i] / DropLife;
                _drop[i].position = _dropPos[i];
                _drop[i].localScale = Vector3.one * Mathf.Lerp(0.14f, 0.5f, a);
                _block.SetColor(BaseColourId, new Color(0.92f, 0.97f, 1f, 0.8f * (1f - a * a)));
                _drop[i].GetComponent<MeshRenderer>().SetPropertyBlock(_block);
            }
        }
    }

    /// <summary>
    /// For a runner that leaves things lying in the world (a wake's foam, spray, tyre smoke): may it leave any now, and may
    /// what it left stay? Not while its figure is out of sight, the home screen is up, or just after it was moved somewhere
    /// else at once: what it left would hang in the air with no runner near it (the owner: a boat's wake in the middle of
    /// the maze on other skins). Frozen by a pause it would have stayed there, through a change of maze or skin.
    /// </summary>
    public sealed class LooseTrail
    {
        /// <summary>A part of the figure that shows when it does.</summary>
        public Renderer Body;
        Vector3 _at;
        bool _known;

        public void Forget() => _known = false;

        public bool MayLeave(Vector3 now, float dt)
        {
            // (The fastest runner covers under a metre in a thirtieth of a second; a slow frame, a few metres.)
            float most = dt <= 0f ? 0.05f : Mathf.Max(2.5f, 22f * Time.deltaTime);
            bool moved = _known && (now - _at).sqrMagnitude > most * most;
            _at = now; _known = true;
            if (moved || TitleScreen.IsOpen) return false;
            return Body == null || (Body.enabled && !Body.forceRenderingOff);
        }
    }
}
