using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A panda strolling round the lawn by the palace (Great Wall skin; built by
    /// <see cref="Creatures.BuildPanda"/>): an unhurried loop round the terrace with rounded
    /// corners, in a bear's rolling amble: one paw at a time, each lifted and bent as it comes
    /// forward, the hips and shoulders swaying against each other, the head carried low and
    /// swinging with the steps. Every so often it slows, rocks back onto its haunches and sits:
    /// looks about, flicks an ear, lifts both paws to its mouth for a nibble; then it heaves
    /// itself up and ambles on.
    /// </summary>
    public class PandaWalker : MonoBehaviour
    {
        public Transform body, spineF, neck, head, earL, earR, tail;
        /// <summary>Front left, front right, hind left, hind right.</summary>
        public Transform[] hips, knees;
        public float halfSize = 20f, speed = 0.5f, offset, direction = 1f;
        /// <summary>The height of the ground it walks on, and its origin's height over it (set so its paws are on the grass).</summary>
        public float ground;
        /// <summary>How far it travels in one full turn of its legs (metres, for a panda of size 1): matched to the swing of the legs, so the paws don't slide.</summary>
        public float stride = 0.64f;

        float _dist, _stopUntil, _nextStop, _walk = 1f, _sit, _cycle;
        Vector3 _bodyRest;
        bool _hasRest;

        void Start()
        {
            _dist = offset * Perimeter;
            _cycle = offset * 3.7f;
            _nextStop = Time.time + Random.Range(6f, 14f);
        }

        float Perimeter => halfSize * 8f;

        /// <summary>A point on a square loop of half-size halfSize, the corners rounded off.</summary>
        Vector3 PointAt(float d)
        {
            float side = halfSize * 2f;
            d = Mathf.Repeat(d, Perimeter);
            int edge = (int)(d / side);
            float u = d - edge * side - halfSize;
            // Edges: south (east-going), east (north-going), north (west-going), west (south-going).
            Vector3 p = edge == 0 ? new Vector3(u, 0f, -halfSize) : edge == 1 ? new Vector3(halfSize, 0f, u) : edge == 2 ? new Vector3(-u, 0f, halfSize) : new Vector3(-halfSize, 0f, -u);
            // Round the corners: pull points near a corner in toward a circle.
            float r = 2.5f;
            float cx = Mathf.Clamp(p.x, -halfSize + r, halfSize - r), cz = Mathf.Clamp(p.z, -halfSize + r, halfSize - r);
            var c = new Vector3(cx, 0f, cz);
            var off = p - c;
            if (off.magnitude > r) p = c + off.normalized * r;
            return p;
        }

        void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            if (now >= _nextStop)
            {
                _stopUntil = now + Random.Range(7f, 12f);
                _nextStop = _stopUntil + Random.Range(10f, 20f);
            }
            bool stopped = now < _stopUntil;
            // Slow to a halt, then sit; get up, then walk on.
            _walk = Mathf.MoveTowards(_walk, stopped || _sit > 0.05f ? 0f : 1f, dt * 1.6f);
            _sit = Mathf.MoveTowards(_sit, stopped && _walk < 0.05f ? 1f : 0f, dt / 1.2f);

            float size = Mathf.Max(0.01f, transform.localScale.x);
            _dist += speed * _walk * direction * dt;
            _cycle += speed * _walk * dt / (stride * size);

            var p = PointAt(_dist) + Vector3.up * ground;
            var ahead = PointAt(_dist + 0.4f * direction) + Vector3.up * ground;
            transform.localPosition = p;
            var dir = ahead - p;
            if (dir.sqrMagnitude > 1e-5f) transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(dir), dt * 6f);

            // Sitting, it has a nibble now and then: both paws up to the mouth.
            float t = now + offset * 31f;
            float nibble = Mathf.Clamp01(Mathf.Sin(t * 0.55f) * 3f - 1.1f);
            Pose(_cycle, _walk, _sit, nibble, t);
        }

        /// <summary>
        /// Put the joints in place. cycle = where the legs are in their turn (whole numbers = one
        /// full turn); walk = 0..1 how much it's walking; sit = 0..1 sat back on its haunches;
        /// nibble = 0..1 both paws up at the mouth (when sitting); t = a clock for the idle motion.
        /// </summary>
        public void Pose(float cycle, float walk, float sit, float nibble, float t)
        {
            if (body == null) return;
            if (!_hasRest) { _bodyRest = body.localPosition; _hasRest = true; }
            float s = sit * sit * (3f - 2f * sit);
            float turn = cycle * Mathf.PI * 2f;
            nibble *= s;

            // The amble: hind left, front left, hind right, front right. Each paw is planted for about two thirds of the turn,
            // sliding back under the body, then lifts (the knee bending) and swings forward.
            for (int l = 0; l < 4; l++)
            {
                if (hips == null || l >= hips.Length || hips[l] == null) continue;
                bool front = l < 2;
                float side = l % 2 == 0 ? -1f : 1f;
                float ph = Mathf.Repeat(cycle + (side < 0f ? 0f : 0.5f) + (front ? 0.25f : 0f), 1f);
                float reach, lift;
                if (ph < 0.64f) { reach = Mathf.Lerp(1f, -1f, ph / 0.64f); lift = 0f; }
                else { float u = (ph - 0.64f) / 0.36f; reach = Mathf.Lerp(-1f, 1f, u * u * (3f - 2f * u)); lift = Mathf.Sin(u * Mathf.PI); }
                var hipWalk = Quaternion.Euler(-(reach * 27f + lift * 9f) * walk, 0f, 0f);
                var kneeWalk = Quaternion.Euler(lift * 36f * walk, 0f, 0f);

                Quaternion hipSit, kneeSit;
                if (front)
                {
                    // Arms: resting on the belly, or up at the mouth for a nibble (a little chewing motion in them).
                    float chew = Mathf.Sin(t * 8f + side) * 3f * nibble;
                    hipSit = Quaternion.Slerp(Quaternion.Euler(31f, 0f, -side * 6f), Quaternion.Euler(-64f + chew, 0f, -side * 15f), nibble);
                    kneeSit = Quaternion.Slerp(Quaternion.Euler(-40f, 0f, 0f), Quaternion.Euler(-22f, 0f, 0f), nibble);
                }
                else
                {
                    // Hind legs: stuck out in front, a little apart, soles showing.
                    hipSit = Quaternion.Euler(-14f, 0f, side * 20f);
                    kneeSit = Quaternion.identity;
                }
                hips[l].localRotation = Quaternion.Slerp(hipWalk, hipSit, s);
                if (knees != null && l < knees.Length && knees[l] != null) knees[l].localRotation = Quaternion.Slerp(kneeWalk, kneeSit, s);
            }

            // The body: rolling from side to side over the planted paws, bobbing twice a turn; sat, rocked back on the rump, breathing.
            float roll = Mathf.Sin(turn) * 3.2f * walk, yaw = Mathf.Sin(turn + 0.8f) * 3f * walk;
            float bob = -Mathf.Cos(turn * 2f) * 0.012f * walk;
            float breath = Mathf.Sin(t * 1.6f);
            var standPos = _bodyRest + Vector3.up * bob;
            var sitPos = new Vector3(0f, 0.397f + breath * 0.004f, _bodyRest.z + 0.1f);   // (its rump on the ground, as low as its paws when it stands)
            body.localPosition = Vector3.Lerp(standPos, sitPos, s);
            body.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, yaw, roll), Quaternion.Euler(-54f + breath * 0.8f, 0f, 0f), s);

            // Looking about (slowly, when stopped or sat); the head swings with the steps when walking.
            float still = 1f - walk;
            float look = (Mathf.Sin(t * 0.6f) * 30f + Mathf.Sin(t * 0.23f + 1.3f) * 16f) * still * (1f - 0.8f * nibble);
            float swing = Mathf.Sin(turn - 0.5f) * 7f * walk;
            float nod = Mathf.Sin(turn * 2f + 0.6f) * 2.5f * walk;
            if (spineF != null)
                spineF.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, -yaw * 1.6f, -roll * 0.6f), Quaternion.Euler(20f, look * 0.15f, 0f), s);
            if (neck != null)
                neck.localRotation = Quaternion.Slerp(Quaternion.Euler(11f + nod, swing * 0.5f + look * 0.35f, 0f), Quaternion.Euler(26f, look * 0.4f, 0f), s);
            if (head != null)
            {
                float chewNod = Mathf.Sin(t * 8f) * 2.5f * nibble;
                var walking = Quaternion.Euler(5f + nod, swing + look * 0.5f, -roll * 0.5f);
                var sitting = Quaternion.Euler(14f + 8f * nibble + chewNod, look * 0.55f, Mathf.Sin(t * 0.37f) * 6f * (1f - nibble));
                head.localRotation = Quaternion.Slerp(walking, sitting, s);
            }

            // An ear flicks now and then; the tail gives the odd wag.
            float flickL = Mathf.Max(0f, Mathf.Sin(t * 1.3f) - 0.9f) * 10f, flickR = Mathf.Max(0f, Mathf.Sin(t * 1.1f + 2f) - 0.9f) * 10f;
            if (earL != null) earL.localRotation = Quaternion.Euler(0f, 0f, flickL * Mathf.Sin(t * 30f) * 22f);
            if (earR != null) earR.localRotation = Quaternion.Euler(0f, 0f, flickR * Mathf.Sin(t * 30f) * 22f);
            if (tail != null) tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 3.1f) * 12f * Mathf.Clamp01(Mathf.Sin(t * 0.4f) * 2f), 0f);
        }
    }
}
