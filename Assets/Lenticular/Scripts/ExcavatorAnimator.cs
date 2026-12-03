using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Excavator runner.
    /// - Turning like a real excavator: the house (cab, engine and arm) swings round on its slewing
    ///   ring with the turn and the undercarriage pivots after it on its tracks (the two treads
    ///   running opposite ways), trailing a few degrees behind, then settles back into line.
    /// - Driving: the treads and road wheels run with the speed; the machine rumbles and nods as it
    ///   pulls away and stops.
    /// - The arm rides tucked up while driving and settles a little lower when parked; every few
    ///   seconds it makes a scooping dig (the stick reaches out, the bucket curls in, then it lifts).
    /// - The amber beacon on the cab roof flashes.
    /// Works for the player, online opponents (RemoteRunner) and the Skins preview.
    /// </summary>
    public class ExcavatorAnimator : MonoBehaviour
    {
        public Transform undercarriage, house, boom, stick, bucket;
        public Transform[] wheelsL, wheelsR;
        public Material topL, topR, lowL, lowR, beacon;
        public float wheelRadius = 0.075f;
        public float trackWidth = 0.66f;
        public float runLength = 0.8f;
        public float treadTiling = 10f;

        [Tooltip("Most degrees the tracks trail behind the house while it swings.")]
        public float maxLag = 8f;
        [Tooltip("Degrees per second the tracks close the last of the gap at once the swing slows.")]
        public float settleSpeed = 40f;

        CardinalMover _mover;
        RemoteRunner _remote;
        float _amp, _pitch, _pitchVel;
        bool _wasMoving, _init;
        float _trackYaw, _lastTrackYaw;
        float _treadL, _treadR, _wheelL, _wheelR;
        // Digging: progress through one scoop (0..1), and when the next one starts.
        float _dig = -1f, _nextDig;
        static readonly Color BeaconColour = new Color(1f, 0.5f, 0.05f);

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>();
            _nextDig = Time.time + Random.Range(2.5f, 5f);
        }

        void LateUpdate()
        {
            // (Never a long step: after a slow frame, such as a big maze being built, the springs below would overshoot,
            // grow without limit and leave the model with a broken rotation for good.)
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f || undercarriage == null) return;
            bool preview = _mover == null && _remote == null;
            bool moving = _mover != null ? _mover.IsMoving : _remote != null && _remote.IsMoving;
            float speed = RollingParts.Speed(_mover, _remote, 3f);   // (the real speed, momentum included)
            float rootYaw = transform.eulerAngles.y;

            // Preview: drive a little, then swing the house round and let the tracks follow.
            float previewSwing = 0f;
            if (preview)
            {
                float cycle = Mathf.Repeat(Time.time, 6f);
                moving = cycle > 0.5f && cycle < 2f;
                previewSwing = cycle < 3f ? 0f : cycle < 3.6f ? Mathf.SmoothStep(0f, 90f, (cycle - 3f) / 0.6f)
                    : cycle < 5.3f ? 90f : Mathf.SmoothStep(90f, 0f, (cycle - 5.3f) / 0.6f);
            }

            // ---- The tracks trail the house through a turn, never more than maxLag behind ----
            float houseYaw = rootYaw + previewSwing;
            if (!_init) { _trackYaw = houseYaw; _lastTrackYaw = houseYaw; _init = true; }
            float gap = Mathf.DeltaAngle(_trackYaw, houseYaw);
            if (Mathf.Abs(gap) > maxLag) _trackYaw = houseYaw - Mathf.Sign(gap) * maxLag; // dragged round just behind the cab
            // ...and settle back into line with it once the swing slows.
            _trackYaw = Mathf.MoveTowardsAngle(_trackYaw, houseYaw, settleSpeed * dt);
            float trackRate = Mathf.DeltaAngle(_lastTrackYaw, _trackYaw) / dt;
            _lastTrackYaw = _trackYaw;
            undercarriage.localRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(rootYaw, _trackYaw), 0f);
            if (house != null) house.localRotation = Quaternion.Euler(0f, previewSwing, 0f) * Quaternion.Euler(_pitch * 0.5f, 0f, 0f);

            // ---- Treads: forward speed, plus opposite directions while pivoting ----
            _amp = Mathf.MoveTowards(_amp, moving ? 1f : 0f, dt * 3.5f);
            float v = speed * _amp;
            float spin = trackRate * Mathf.Deg2Rad * trackWidth * 0.5f;
            float vl = v + spin, vr = v - spin;
            // (What's drawn never slides more than a third of a bar, or turns a road wheel more than a third of a sixth, in
            // a frame: past that the eye can't follow it and it strobes. RollingParts.)
            float bar = runLength / Mathf.Max(1f, treadTiling);
            _treadL += RollingParts.Step(vl * dt, bar); _treadR += RollingParts.Step(vr * dt, bar);
            _wheelL += RollingParts.Step(vl / wheelRadius * Mathf.Rad2Deg * dt, 60f);
            _wheelR += RollingParts.Step(vr / wheelRadius * Mathf.Rad2Deg * dt, 60f);
            float perMetre = treadTiling / runLength;
            if (topL != null) topL.SetTextureOffset("_BaseMap", new Vector2(_treadL * perMetre, 0f));
            if (topR != null) topR.SetTextureOffset("_BaseMap", new Vector2(_treadR * perMetre, 0f));
            if (lowL != null) lowL.SetTextureOffset("_BaseMap", new Vector2(-_treadL * perMetre, 0f));
            if (lowR != null) lowR.SetTextureOffset("_BaseMap", new Vector2(-_treadR * perMetre, 0f));
            if (wheelsL != null) foreach (var w in wheelsL) if (w != null) w.localRotation = Quaternion.Euler(_wheelL, 0f, 90f);
            if (wheelsR != null) foreach (var w in wheelsR) if (w != null) w.localRotation = Quaternion.Euler(_wheelR, 0f, 90f);

            // ---- A nod when pulling away or stopping ----
            if (moving && !_wasMoving) _pitchVel -= 40f;
            if (!moving && _wasMoving) _pitchVel += 32f;
            _wasMoving = moving;
            _pitchVel += (-_pitch * 150f - _pitchVel * 9f) * dt;
            _pitch += _pitchVel * dt;

            // ---- Digging now and then ----
            if (_dig < 0f && Time.time >= _nextDig) _dig = 0f;
            if (_dig >= 0f)
            {
                _dig += dt / 1.8f;
                if (_dig >= 1f) { _dig = -1f; _nextDig = Time.time + Random.Range(3.5f, 7.5f); }
            }
            Pose(_amp, Mathf.Max(0f, _dig), Time.time);

            // ---- The beacon flashes ----
            if (beacon != null)
            {
                float flash = GameSettings.ReduceFlashing ? 0.3f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 7f)), 3f); // (steady with Reduce flashing)
                beacon.SetColor("_EmissionColor", BeaconColour * (0.25f + 2.5f * flash));
            }
        }

        /// <summary>Set the arm for driving (amp 1) or parked (0), partway through a dig (0..1).</summary>
        public void Pose(float amp, float dig, float time)
        {
            if (boom == null) return;
            // Base pose, folded up tight: boom raised steeply, stick hanging almost straight down, bucket curled back under.
            float boomP = Mathf.Lerp(-44f, -52f, amp) + Mathf.Sin(time * 1.3f) * 1.5f * (1f - amp);
            float stickP = Mathf.Lerp(130f, 140f, amp);
            float bucketP = Mathf.Lerp(70f, 85f, amp);
            if (dig > 0f)
            {
                // A scoop: reach out and down (0-0.35), curl the bucket in and drag back (0.35-0.65), lift (0.65-1).
                float reach = Mathf.Sin(Mathf.Clamp01(dig / 0.35f) * Mathf.PI * 0.5f) * (1f - Mathf.Clamp01((dig - 0.35f) / 0.3f));
                float curl = Mathf.Clamp01((dig - 0.35f) / 0.3f) * (1f - Mathf.Clamp01((dig - 0.8f) / 0.2f));
                float lift = Mathf.Sin(Mathf.Clamp01((dig - 0.6f) / 0.4f) * Mathf.PI);
                boomP += reach * 12f - lift * 10f;
                stickP -= reach * 30f - curl * 6f;
                bucketP += -reach * 40f + curl * 60f;
            }
            boom.localRotation = Quaternion.Euler(boomP, 0f, 0f);
            stick.localRotation = Quaternion.Euler(stickP, 0f, 0f);
            bucket.localRotation = Quaternion.Euler(bucketP, 0f, 0f);
        }
    }
}
