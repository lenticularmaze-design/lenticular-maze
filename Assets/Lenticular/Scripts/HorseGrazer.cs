using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A horse in its paddock (Castle skin), or a spirit deer in its glade (Wisp Woods); built by
    /// <see cref="Creatures.BuildHorse"/>. It lives inside a rectangle of ground and fills its day:
    /// it grazes (one foreleg forward, neck curved down, cropping at the grass and working along
    /// it), lifts its head to look about with its ears pricked, then ambles to another patch at an
    /// easy four-beat walk (each hoof lifted and set down in turn, the head nodding with the
    /// stride) and grazes again. Its tail swishes and its ears flick the whole time. It keeps
    /// clear of the others in its herd, and never leaves its ground.
    /// </summary>
    public class HorseGrazer : MonoBehaviour
    {
        public Transform body, chest, neck, neckMid, head, earL, earR;
        /// <summary>Legs: front left, front right, hind left, hind right.</summary>
        public Transform[] tail, hips, knees;

        /// <summary>Its ground: a rectangle (half-sizes along x and z) round "centre", turned by "frame", in its parent's space.</summary>
        public Vector3 centre;
        public Quaternion frame = Quaternion.identity;
        public Vector2 half = new Vector2(4f, 3f);
        /// <summary>Round ground instead: a circle of radius half.x round "centre" (a glade).</summary>
        public bool round;
        /// <summary>The others sharing this ground (it keeps out of their way).</summary>
        public HorseGrazer[] herd;
        public float walkSpeed = 0.95f;
        /// <summary>Metres covered in one full turn of the legs, for a horse of size 1 (matched to the swing of the legs, so the hooves don't slide).</summary>
        public float stride = 1.2f;
        /// <summary>How far the neck, the middle of the neck and the head turn down to graze (degrees): a horse's long neck curves right over; a bull's short one just drops.</summary>
        public float grazeNeck = 78f, grazeMid = 46f, grazeHead = -88f;

        enum Doing { Grazing, Walking, Looking }
        Doing _doing = Doing.Grazing;
        Vector2 _at, _target;
        float _yaw, _until, _walk, _graze = 1f, _look, _cycle, _own;
        Vector3 _bodyRest;
        bool _hasRest, _spaced;
        Renderer _shown;

        /// <summary>
        /// How far its body reaches from its middle, for one of size 1 (metres): nose (grazing, or swinging as it
        /// turns) and rump. Nothing out there may pass through anything else (user's rule, 2026-11-26): it keeps all of
        /// that inside its ground (callers leave about a metre at the fence already), and keeps out of the others' reach.
        /// </summary>
        public float reach = 1.75f;
        float Reach => reach * Mathf.Max(0.01f, transform.localScale.x);
        Vector2 Inner { get { float m = Mathf.Max(0f, Reach - 1f); return new Vector2(Mathf.Max(0.3f, half.x - m), Mathf.Max(0.3f, half.y - m)); } }
        Vector2 Keep(Vector2 p) { var i = Inner; return round ? Vector2.ClampMagnitude(p, i.x) : new Vector2(Mathf.Clamp(p.x, -i.x, i.x), Mathf.Clamp(p.y, -i.y, i.y)); }

        /// <summary>The nearest of the others to p (by how far inside each other's reach they'd be): its room to spare (negative: they'd touch).</summary>
        float Room(Vector2 p, bool alsoTheirTargets, out HorseGrazer nearest)
        {
            nearest = null; float room = float.MaxValue;
            if (herd == null) return room;
            foreach (var o in herd)
            {
                if (o == null || o == this) continue;
                float need = Reach + o.Reach;
                float r = (o._at - p).magnitude - need;
                if (alsoTheirTargets) r = Mathf.Min(r, (o._target - p).magnitude - need);
                if (r < room) { room = r; nearest = o; }
            }
            return room;
        }

        /// <summary>Put it somewhere on its ground (x, z from the centre), facing a way (degrees), to begin with.</summary>
        public void Place(Vector2 at, float yaw)
        {
            _at = _target = Keep(at);
            _yaw = yaw;
            _own = Random.value * 50f;
            // (Each starts somewhere different in its day.)
            float r = Random.value;
            _doing = r < 0.7f ? Doing.Grazing : Doing.Looking;
            _graze = _doing == Doing.Grazing ? 1f : 0f;
            _look = _doing == Doing.Looking ? 1f : 0f;
            _until = Time.time + Random.Range(1.5f, 9f);
            Settle();
        }

        void Settle()
        {
            transform.localPosition = centre + frame * new Vector3(_at.x, 0f, _at.y);
            transform.localRotation = frame * Quaternion.Euler(0f, _yaw, 0f);
        }

        void Update()
        {
            if (body == null) return;
            float dt = Time.deltaTime, now = Time.time;
            float size = Mathf.Max(0.01f, transform.localScale.x);
            // (Starting too close to another: it moves off first thing.)
            if (!_spaced) { _spaced = true; if (Room(_at, false, out _) < 0f) { PickTarget(); _doing = Doing.Walking; _until = now + 16f; } }

            if (_doing == Doing.Walking)
            {
                var to = _target - _at;
                float dist = to.magnitude;
                if (dist < 0.25f || now > _until) { _doing = Random.value < 0.8f ? Doing.Grazing : Doing.Looking; _until = now + (_doing == Doing.Grazing ? Random.Range(6f, 14f) : Random.Range(2.5f, 5f)); }
                else
                {
                    // Turn toward where it's going (it walks round in an arc; facing well away, it turns on the spot first).
                    float err = Mathf.DeltaAngle(_yaw, Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg);
                    _yaw += Mathf.Clamp(err, -80f * dt, 80f * dt);
                    float go = _graze < 0.3f ? Mathf.Clamp(1.2f - Mathf.Abs(err) / 65f, 0.18f, 1f) : 0f;   // (head up before it sets off)
                    _walk = Mathf.MoveTowards(_walk, go, dt * 1.8f);
                }
            }
            else if (now > _until)
            {
                float r = Random.value;
                if (_doing == Doing.Grazing && r < 0.25f) { _doing = Doing.Looking; _until = now + Random.Range(2.5f, 5f); }
                else if (_doing == Doing.Looking && r < 0.4f) { _doing = Doing.Grazing; _until = now + Random.Range(6f, 14f); }
                else { PickTarget(); _doing = Doing.Walking; _until = now + 16f; }
            }
            if (_doing != Doing.Walking) _walk = Mathf.MoveTowards(_walk, 0f, dt * 1.8f);
            // (Standing still before the head goes down.)
            _graze = Mathf.MoveTowards(_graze, _doing == Doing.Grazing && _walk < 0.08f ? 1f : 0f, dt / (_doing == Doing.Grazing ? 1.5f : 0.9f));
            _look = Mathf.MoveTowards(_look, _doing == Doing.Looking ? 1f : 0f, dt / 0.8f);

            if (_walk > 0.001f)
            {
                float step = walkSpeed * size * _walk * dt;
                float a = _yaw * Mathf.Deg2Rad;
                var next = Keep(_at + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * step);
                // (Into another's reach: it stops short and looks about, then goes somewhere else. Moving apart is always fine.)
                float roomNow = Room(_at, false, out _), roomNext = Room(next, false, out _);
                if (roomNext < 0.4f && roomNext < roomNow)   // (a hand's breadth to spare, never nose to flank)
                {
                    _walk = 0f;
                    if (_doing == Doing.Walking) { _doing = Doing.Looking; _until = now + Random.Range(1.5f, 3.5f); }
                }
                else
                {
                    _cycle += (next - _at).magnitude / (stride * size);
                    _at = next;
                    Settle();
                }
            }

            // (Only the ones on screen are posed: every dimension's herd is alive at once.)
            if (_shown == null) _shown = GetComponentInChildren<Renderer>();
            if (_shown == null || _shown.isVisible) Pose(_cycle, _walk, _graze, _look, now + _own);
        }

        /// <summary>
        /// Somewhere else on its ground: a few metres off, with room for its whole body clear of the rest of the herd
        /// (where they are and where they're going), by a way that doesn't pass through any of them. None: it stays put.
        /// </summary>
        void PickTarget()
        {
            var best = _at;
            var inner = Inner;
            for (int tries = 0; tries < 24; tries++)
            {
                var p = round ? Random.insideUnitCircle * inner.x : new Vector2(Random.Range(-inner.x, inner.x), Random.Range(-inner.y, inner.y));
                if ((p - _at).magnitude < 1.4f) continue;
                if (Room(p, true, out _) < 0.6f) continue;
                bool blocked = false;
                if (herd != null)
                    foreach (var o in herd)
                    {
                        if (o == null || o == this) continue;
                        // (The nearest its way passes to the other.)
                        var seg = p - _at; float t = Mathf.Clamp01(Vector2.Dot(o._at - _at, seg) / Mathf.Max(1e-4f, seg.sqrMagnitude));
                        float closest = (_at + seg * t - o._at).magnitude;
                        if (closest < Reach + o.Reach + 0.2f && closest < (_at - o._at).magnitude - 0.05f) { blocked = true; break; }   // (a way that only ever moves apart is fine)
                    }
                if (blocked) continue;
                best = p; break;
            }
            _target = best;
        }

        /// <summary>
        /// Put the joints in place. cycle = where the legs are in their turn (whole numbers = one
        /// full turn); walk, graze, look = 0..1 how much it is doing each; t = a clock for the idle motion.
        /// </summary>
        public void Pose(float cycle, float walk, float graze, float look, float t)
        {
            if (body == null) return;
            if (!_hasRest) { _bodyRest = body.localPosition; _hasRest = true; }
            float g = graze * graze * (3f - 2f * graze);
            float k = look * look * (3f - 2f * look);
            float turn = cycle * Mathf.PI * 2f;

            // The walk, four beats: left hind, left fore, right hind, right fore. Each hoof is planted for most of the
            // turn, sliding back under the body; then it lifts (the knee folding) and swings forward. Grazing, one
            // foreleg stands forward and the other back.
            for (int l = 0; l < 4; l++)
            {
                if (hips == null || l >= hips.Length || hips[l] == null) continue;
                bool front = l < 2;
                float side = l % 2 == 0 ? -1f : 1f;
                float ph = Mathf.Repeat(cycle + (side < 0f ? 0f : 0.5f) + (front ? 0.25f : 0f), 1f);
                float reach, lift;
                if (ph < 0.62f) { reach = Mathf.Lerp(1f, -1f, ph / 0.62f); lift = 0f; }
                else { float u = (ph - 0.62f) / 0.38f; reach = Mathf.Lerp(-1f, 1f, u * u * (3f - 2f * u)); lift = Mathf.Sin(u * Mathf.PI); }
                float stance = front ? (side < 0f ? -13f : 11f) * g : 0f;
                hips[l].localRotation = Quaternion.Euler(-(reach * 22f + lift * 6f) * walk + stance, 0f, 0f);
                if (knees != null && l < knees.Length && knees[l] != null)
                    knees[l].localRotation = Quaternion.Euler(lift * (front ? 50f : -36f) * walk, 0f, 0f);
            }

            // The body rolls a little over the planted hooves, and dips at the shoulder to graze.
            float roll = Mathf.Sin(turn) * 1.6f * walk;
            body.localPosition = _bodyRest + Vector3.up * (-Mathf.Cos(turn * 2f) * 0.012f * walk - 0.022f * g + Mathf.Sin(t * 1.4f) * 0.003f);
            body.localRotation = Quaternion.Euler(3f * g + Mathf.Sin(turn * 2f + 0.5f) * 0.8f * walk, Mathf.Sin(turn) * 1.5f * walk, roll);
            if (chest != null) chest.localRotation = Quaternion.Euler(0f, -Mathf.Sin(turn) * 2f * walk, -roll * 0.5f);

            // The neck: carried easy; nodding with the stride; curved right down to graze, the head cropping and working
            // across the grass; high, turning to look about, when something catches its eye.
            float nod = Mathf.Sin(turn * 2f + 1f) * 4f * walk;
            float crop = (Mathf.Sin(t * 5.5f) * 2f + Mathf.Sin(t * 1.3f) * 2.5f) * g;
            float sweep = Mathf.Sin(t * 0.45f) * 15f * g;
            float watch = (Mathf.Sin(t * 0.5f) * 28f + Mathf.Sin(t * 0.21f + 2f) * 16f) * k;
            if (neck != null) neck.localRotation = Quaternion.Euler(Mathf.Lerp(13f - 17f * k, grazeNeck, g) + nod + crop * 0.4f, sweep * 0.5f + watch * 0.35f, 0f);
            if (neckMid != null) neckMid.localRotation = Quaternion.Euler(Mathf.Lerp(5f - 6f * k, grazeMid, g) + nod * 0.5f, sweep * 0.5f + watch * 0.3f, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(Mathf.Lerp(-6f + 5f * k, grazeHead, g) - nod * 0.8f + crop, watch * 0.4f, 0f);

            // Ears: pricked forward when looking, flicking now and then; the tail hangs and swishes at the flies.
            float flickL = Mathf.Max(0f, Mathf.Sin(t * 1.3f) - 0.86f) * 7f, flickR = Mathf.Max(0f, Mathf.Sin(t * 1.1f + 2f) - 0.86f) * 7f;
            if (earL != null) earL.localRotation = Quaternion.Euler(14f * k - 12f * g, 0f, 12f + flickL * Mathf.Sin(t * 28f) * 20f);
            if (earR != null) earR.localRotation = Quaternion.Euler(14f * k - 12f * g, 0f, -12f + flickR * Mathf.Sin(t * 28f) * 20f);
            if (tail != null && tail.Length > 1 && tail[0] != null && tail[1] != null)
            {
                float swish = Mathf.Sin(t * 3.3f) * 24f * Mathf.Clamp01(Mathf.Sin(t * 0.37f) * 2.5f - 0.8f) + Mathf.Sin(turn) * 5f * walk;
                tail[0].localRotation = Quaternion.Euler(6f + 5f * walk, swish * 0.5f, swish * 0.5f);
                tail[1].localRotation = Quaternion.Euler(-4f, Mathf.Sin(t * 3.3f - 0.9f) * 10f, swish * 0.8f);
            }
        }
    }
}
