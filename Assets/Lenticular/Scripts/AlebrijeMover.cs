using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// An alebrije roaming the land of the dead (Día de los Muertos skin; built by
    /// <see cref="Creatures.BuildAlebrije"/>). On the ground it lopes in a wide, wandering loop
    /// round the graveyard at a real gallop: hind legs drive, forelegs reach, knees fold as each
    /// leg comes forward, the spine arches and stretches with every stride, the head stays level
    /// and looks about, the tail streams and waves behind and the ears bounce (the rabbit bounds
    /// along in hops instead). In the air it soars in a wide loop on slow, deep wingbeats, the
    /// hand of each wing folding on the way up, the body rising with each downstroke, legs tucked,
    /// tail trailing, banking into the turn.
    /// </summary>
    public class AlebrijeMover : MonoBehaviour, SceneryHeights.ISleeper
    {
        public Transform body, spineF, spineR, neck, head, earL, earR;
        public Transform wingL, wingR, tipL, tipR;
        public Transform[] tail, hips, knees;   // legs: front left, front right, hind left, hind right
        public bool flying, hops;
        [Tooltip("How big it is (the scale on this object; the joints under it are life-size).")]
        public float size = 1f;
        [Tooltip("Metres covered in one stride (sets how fast the legs go for its speed).")]
        public float stride = 3f;
        [Tooltip("How far each joint of the tail lifts, in degrees (a dog's curls up over its back).")]
        public float tailLift = 14f;
        public float radius = 30f, height = 10f, speed = 0.1f, phase, direction = 1f;

        Vector3 _bodyBase;
        bool _ready;
        float _gait;

        // Nothing out there passes through anything else (user's rule, 2026-11-26). In the air it rises over the
        // towers and keeps clear of the other fliers (as the bats do); on the ground it runs a line round its loop
        // that weaves in and out round whatever stands in the way (planned once, from the scenery's heights).
        readonly FlierLift _lift = new FlierLift();
        readonly Vector3[] _aheadAir = new Vector3[5];
        float[] _weave;            // (on the ground: metres in or out from its loop, all the way round)
        float _reach = -1f;        // (how far its body reaches from its middle, in metres)
        float _tall = 2f;         // (how high its back, head or ears stand off the ground)
        const int WeaveSteps = 360;
        /// <summary>How far in or out of its loop a runner may weave (its neighbours' loops are further than twice this away).</summary>
        public float weaveRoom = 5f;
        /// <summary>... and how much further it may go inward and outward (the innermost and outermost runners have no neighbour on one side).</summary>
        public float weaveIn, weaveOut;

        float LoopRadius(float t) => flying ? radius * (1f + 0.12f * Mathf.Sin(t * 2.7f + phase)) : radius + Weave(t);

        float Weave(float t)
        {
            if (_weave == null) return 0f;
            float f = Mathf.Repeat(t / (Mathf.PI * 2f), 1f) * WeaveSteps;
            int i = Mathf.FloorToInt(f) % WeaveSteps;
            return Mathf.Lerp(_weave[i], _weave[(i + 1) % WeaveSteps], f - Mathf.Floor(f));
        }

        void Measure()
        {
            _reach = 1f;
            var at = transform.position;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                Vector3 lo = r.bounds.min - at, hi = r.bounds.max - at;
                _reach = Mathf.Max(_reach, Mathf.Max(Mathf.Max(-lo.x, hi.x), Mathf.Max(-lo.z, hi.z)));
                _tall = Mathf.Max(_tall, hi.y);
            }
        }

        /// <summary>
        /// Is there room for its whole body at this place on its loop (angle a, radius r)? It lies along the loop, so the
        /// strip it covers is checked, a metre at a time from tail to nose: at each, nothing standing there, or only
        /// something it fits under (the arch of a bridge). (Touches no Unity objects: the planning runs on a worker thread.)
        /// </summary>
        bool ClearAt(SceneryHeights map, Matrix4x4 parent, float a, float r, float ground, float spare) => Room(map, parent, a, r, ground, spare) > 0f;

        /// <summary>How much room it has there (metres: the least, along its body, of how far below the ground or above its head the nearest thing is). Negative: it would touch.</summary>
        float Room(SceneryHeights map, Matrix4x4 parent, float a, float r, float ground, float spare)
        {
            var along = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            var centre = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            float room = float.MaxValue;
            for (float s = -_reach; s <= _reach + 0.01f; s += 1f)
            {
                var q = parent.MultiplyPoint3x4(centre + along * s);
                float here = Mathf.Max(ground - map.TopNearNow(q, 1.1f + spare), map.ClearUnderNow(q, 1.1f + spare) - (ground + _tall + 0.4f));
                room = Mathf.Min(room, here);
            }
            return room;
        }

        System.Threading.Tasks.Task<float[]> _planning;

        /// <summary>
        /// Plan its line round the loop: at each step, the nearest offset where its whole body has room (or, where nowhere
        /// quite has, the most room). Started once its dimension's map is ready, and worked out on a worker thread (a few
        /// hundredths of a second for each runner, and every dimension has three).
        /// </summary>
        void PlanWeave()
        {
            if (_planning != null)
            {
                if (!_planning.IsCompleted && !SceneryHeights.Shown(transform)) return;   // (on show: it waits for its line now)
                _planning.Wait();
                if (_planning.IsFaulted) Debug.LogException(_planning.Exception);
                _weave = _planning.IsFaulted ? new float[WeaveSteps] : _planning.Result;
                _planning = null;
                return;
            }
            var parentT = transform.parent;
            var map = parentT != null ? SceneryHeights.For(transform) : null;
            if (map == null) { _weave = new float[WeaveSteps]; return; }
            if (!map.Ready) return;   // (its map is still being made: it plans its line a moment later)
            var parent = parentT.localToWorldMatrix;
            float ground = parentT.position.y + 0.15f;   // (anything taller than a carpet of petals is in its way: a paw doesn't go through a skull)
            float baseRadius = radius, inward = weaveRoom + weaveIn, outward = weaveRoom + weaveOut;
            System.Func<float[]> work = () =>
            {
                var raw = new float[WeaveSteps];
                for (int i = 0; i < WeaveSteps; i++)
                {
                    float a = i / (float)WeaveSteps * Mathf.PI * 2f;
                    float best = 0f, most = float.MinValue;
                    for (int k = 0; k <= 80; k++)
                    {
                        float d = (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2) * 0.25f;   // 0, -0.25, +0.25, -0.5 ... (the nearest first)
                        if (d < -inward || d > outward) continue;
                        float room = Room(map, parent, a, baseRadius + d, ground, 0.6f);
                        if (room > 0f) { best = d; break; }
                        if (room > most) { most = room; best = d; }   // (nowhere quite clear: where there's most room)
                    }
                    raw[i] = best;
                }
                // (Smoothed, so it swings round things rather than jumping, but never back into what it stepped round.)
                var weave = new float[WeaveSteps];
                for (int i = 0; i < WeaveSteps; i++)
                {
                    float sum = 0f, weight = 0f;
                    for (int j = -8; j <= 8; j++) { float w = 9 - Mathf.Abs(j); sum += raw[(i + j + WeaveSteps) % WeaveSteps] * w; weight += w; }
                    weave[i] = sum / weight;
                }
                for (int i = 0; i < WeaveSteps; i++)
                {
                    float a = i / (float)WeaveSteps * Mathf.PI * 2f;
                    if (!ClearAt(map, parent, a, baseRadius + weave[i], ground, 0.6f)) weave[i] = raw[i];
                }
                return weave;
            };
            // (On show: planned now, as the maze loads, so it never runs through anything even for a moment. Out of sight: in the background.)
            if (SceneryHeights.Shown(transform)) _weave = work();
            else _planning = System.Threading.Tasks.Task.Run(work);
        }

        bool _awoken;
        void OnEnable() => SceneryHeights.Register(this);
        void OnDisable() => SceneryHeights.Unregister(this);
        /// <summary>Its dimension has just come into sight: straight to where it should be.</summary>
        public void WakeUp() { if (flying) Roam(); }

        void Update()
        {
            // (Out of sight, one in the air sleeps; a runner keeps its stride. The first time through always runs.)
            if (flying && _awoken && SceneryHeights.Asleep(gameObject)) return;
            _awoken = true;
            Roam();
        }

        void Roam()
        {
            if (body == null) return;
            if (!_ready) { _bodyBase = body.localPosition; _ready = true; }
            if (_reach < 0f) Measure();
            if (!flying && _weave == null) PlanWeave();
            float time = Time.time;
            float t = time * speed * direction + phase;
            // A wandering loop: the radius breathes in the air; on the ground it weaves round what's in its way.
            float r = LoopRadius(t);
            float y = flying ? height + 1.5f * Mathf.Sin(t * 3.3f) : 0f;
            var pos = new Vector3(Mathf.Cos(t) * r, y, Mathf.Sin(t) * r);
            float t2 = t + 0.03f * direction;
            float r2 = LoopRadius(t2);
            var ahead = new Vector3(Mathf.Cos(t2) * r2, y, Mathf.Sin(t2) * r2);
            var parent = transform.parent;
            if (flying && parent != null)
            {
                // Up over the towers ahead, and clear of the other fliers.
                for (int k = 0; k < _aheadAir.Length; k++)
                {
                    float tk = t + speed * direction * 0.8f * (k + 1);
                    float rk = LoopRadius(tk);
                    _aheadAir[k] = parent.TransformPoint(new Vector3(Mathf.Cos(tk) * rk, y, Mathf.Sin(tk) * rk));
                }
                _lift.clearance = 1.2f;
                if (_lift.twin == 0) _lift.twin = FlierLift.Twin(4, phase, radius, height);
                var world = parent.TransformPoint(pos);
                float wy = _lift.Height(transform, world, _aheadAir, _reach, world.y, Time.deltaTime);
                wy = SceneryHeights.Separate(transform, new Vector3(world.x, wy, world.z), _reach);
                pos = parent.InverseTransformPoint(new Vector3(world.x, wy, world.z));
                ahead.y = pos.y;
            }
            transform.localPosition = pos;
            var dir = ahead - pos;
            float look = Mathf.Sin(time * 0.6f + phase) * 14f; // the head turning to look about

            if (flying)
            {
                float beat = time * 3f + phase * 3f; // about one slow wingbeat every two seconds
                float s = Mathf.Sin(beat), c = Mathf.Cos(beat);
                if (dir.sqrMagnitude > 1e-6f)
                    transform.localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, -22f * direction + s * 3f);
                float up = s * 34f + 8f;                       // the arm: up (+) and down
                float fold = Mathf.Max(0f, c) * 32f - s * 8f;  // the hand: folds as the arm rises, flat on the way down
                if (wingL != null) wingL.localRotation = Quaternion.Euler(0f, 0f, -up);
                if (wingR != null) wingR.localRotation = Quaternion.Euler(0f, 0f, up);
                if (tipL != null) tipL.localRotation = Quaternion.Euler(0f, 0f, fold);
                if (tipR != null) tipR.localRotation = Quaternion.Euler(0f, 0f, -fold);
                // Each downstroke lifts the body; the spine ripples gently.
                body.localPosition = _bodyBase + Vector3.up * (-Mathf.Sin(beat + 0.7f) * 0.14f); // (in the figure's own units: its root carries its size)
                body.localRotation = Quaternion.Euler(-c * 4f, 0f, 0f);
                if (spineF != null) spineF.localRotation = Quaternion.Euler(-c * 3f, 0f, 0f);
                if (spineR != null) spineR.localRotation = Quaternion.Euler(c * 4f, 0f, 0f);
                // Legs tucked: forelegs folded up under the chest, hind legs trailing; they paddle a little with the beat.
                for (int l = 0; l < 4; l++)
                {
                    bool front = l < 2;
                    float paddle = Mathf.Sin(beat + l * 1.3f) * 6f;
                    if (hips != null && hips[l] != null) hips[l].localRotation = Quaternion.Euler((front ? -52f : 48f) + paddle, 0f, 0f);
                    if (knees != null && knees[l] != null) knees[l].localRotation = Quaternion.Euler(front ? 98f : -32f, 0f, 0f);
                }
                if (tail != null)
                    for (int k = 0; k < tail.Length; k++)
                        if (tail[k] != null) tail[k].localRotation = Quaternion.Euler(tailLift * 0.35f - 6f + Mathf.Sin(beat - 0.6f * k) * 9f, Mathf.Sin(time * 1.1f - 0.5f * k + phase) * 10f, 0f);
                if (neck != null) neck.localRotation = Quaternion.Euler(10f + c * 3f, look * 0.5f, 0f);
                if (head != null) head.localRotation = Quaternion.Euler(4f - c * 2f, look, 0f);
                float flutter = Mathf.Sin(time * 9f + phase) * 5f;
                if (earL != null) earL.localRotation = Quaternion.Euler(-28f + flutter, 0f, 0f); // (laid back in the wind)
                if (earR != null) earR.localRotation = Quaternion.Euler(-28f - flutter, 0f, 0f);
                return;
            }

            if (dir.sqrMagnitude > 1e-6f) transform.localRotation = Quaternion.LookRotation(dir);

            // Ground speed in metres per second sets the pace of the legs.
            float metres = Mathf.Abs(speed) * radius;
            _gait += Time.deltaTime * Mathf.PI * 2f * metres / Mathf.Max(0.5f, stride);
            float g = _gait + phase * 3f;
            float reach = hops ? 46f : 38f;
            float foreAt = g + Mathf.PI * 0.85f;
            for (int l = 0; l < 4; l++)
            {
                bool front = l < 2;
                // A gallop: the hind pair lands, then the fore pair, left and right a beat apart (a rabbit's pairs land together).
                float p = (front ? foreAt : g) + (hops || l % 2 == 0 ? 0f : 0.5f);
                float swing = Mathf.Sin(p) * (front ? reach * 0.9f : reach);   // back (+) and forward (-)
                float folding = Mathf.Max(0f, -Mathf.Cos(p));                 // the leg is coming forward: it folds
                if (hips != null && hips[l] != null) hips[l].localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (knees != null && knees[l] != null)
                    knees[l].localRotation = Quaternion.Euler(front ? 8f + folding * 62f : -8f - folding * (hops ? 70f : 48f), 0f, 0f);
            }
            // The spine: the rump tucks under as the hind legs reach forward, the chest lifts as the forelegs do.
            float rump = Mathf.Sin(g) * (hops ? 13f : 9f), chest = Mathf.Sin(foreAt) * 7f;
            if (spineR != null) spineR.localRotation = Quaternion.Euler(rump, 0f, 0f);
            if (spineF != null) spineF.localRotation = Quaternion.Euler(chest, 0f, 0f);
            // The body rises through each stride (a rabbit leaves the ground) and rocks.
            float air = hops ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(g + 0.5f)), 0.8f) * 0.34f : (0.5f + 0.5f * Mathf.Sin(g + 2f)) * 0.09f;
            body.localPosition = _bodyBase + Vector3.up * air;
            body.localRotation = Quaternion.Euler(-Mathf.Sin(g + 0.9f) * (hops ? 9f : 5f), 0f, 0f);
            // The head stays level (the neck takes up the chest's rocking) and looks about.
            if (neck != null) neck.localRotation = Quaternion.Euler(-chest * 0.8f - 5f + Mathf.Sin(g + 1.5f) * 4f, look * 0.5f, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(-chest * 0.2f + 6f, look, 0f);
            // The tail streams behind, a wave running down it with each stride.
            if (tail != null)
                for (int k = 0; k < tail.Length; k++)
                    if (tail[k] != null) tail[k].localRotation = Quaternion.Euler(tailLift * 0.8f + Mathf.Sin(g - 0.7f * k + 1f) * 11f, Mathf.Sin(time * 1.3f - 0.5f * k + phase) * 12f, 0f);
            // Ears bounce with the stride (a rabbit's long ones lie back and flop).
            float bounce = Mathf.Sin(g * 2f + 1f) * (hops ? 14f : 8f);
            float laid = hops ? 30f : 4f;
            if (earL != null) earL.localRotation = Quaternion.Euler(-laid - bounce, 0f, 0f);
            if (earR != null) earR.localRotation = Quaternion.Euler(-laid - bounce * 0.8f, 0f, 0f);
        }
    }
}
