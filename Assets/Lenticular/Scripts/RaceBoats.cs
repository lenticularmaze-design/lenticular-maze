using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The Hydro Race's powerboats actually racing (user's request, 2026-11-26): round the circuit at
    /// speeds that rise and fall, each in its own rhythm, so they close up, run side by side and now and
    /// then one gets past and takes the lead; weaving across the course as they go, and moving over to
    /// give each other room when they're alongside (never through each other). Wide of the marks in
    /// the corners. Simulated once a frame and shared by every dimension's copies, so the race is the
    /// same in every dimension.
    /// </summary>
    public sealed class RaceBoats
    {
        public sealed class Boat
        {
            public float u, v, lateral, latVel;
            public float rhythm1, rhythm2, phase1, phase2, weave1, weave2, wphase1, wphase2;
            public bool placed, outside;
        }

        readonly Vector3[] _points;
        readonly float[] _at;
        readonly float _total;
        readonly List<Boat> _boats = new List<Boat>();
        int _frame = -1;

        public float cruise = 15f;
        const float SpeedSwing = 2.2f;     // how much faster or slower than the pack a boat goes at times (m/s)
        const float CornerFollow = 1.25f;  // how much further back it follows through a corner
        const float PassPush = 2.5f;         // how much faster it goes flat out on the passing line (m/s)
        const float CornerApart = 5f;    // side by side through a corner only this far apart: clear of the other's spray swinging out as it turns
        // Two lines round the course (out from the circuit's line, m): the racing line inside (wide of the marks), and the
        // passing line outside it, narrower through the corners; a little weave either way along the straights.
        const float InsideLine = 0.9f, OutsideLine = 5.3f, OutsideCorner = 5.9f, LineWeave = 0.6f;
        const float Alongside = 16f;       // nearer than this nose to tail on the other line: that line isn't clear to pull out into
        const float Touching = 11.5f, Beam = 3.4f;   // nose to the end of the spray (6.6 m astern), and side to side: closer on both and they'd touch

        float Rel(float d) => Mathf.Repeat(d + _total / 2f, _total) - _total / 2f;

        /// <summary>The sharpest the circuit turns between two distances from u.</summary>
        float BendAround(float u, float from, float to)
        {
            float bend = 0f;
            for (float look = from; look <= to; look += 5f) { Sample(u + look, out _, out _, out float here); bend = Mathf.Max(bend, here); }
            return bend;
        }

        static readonly Dictionary<string, RaceBoats> s_races = new Dictionary<string, RaceBoats>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_races.Clear();

        public static RaceBoats For(Vector3[] circuit)
        {
            float len = 0f;
            for (int i = 0; i < circuit.Length; i++) len += Vector3.Distance(circuit[i], circuit[(i + 1) % circuit.Length]);
            string key = $"{circuit.Length}:{len:0.00}";
            if (!s_races.TryGetValue(key, out var race)) s_races[key] = race = new RaceBoats(circuit);
            return race;
        }

        RaceBoats(Vector3[] circuit)
        {
            _points = circuit;
            int n = circuit.Length;
            _at = new float[n + 1];
            for (int i = 0; i < n; i++) _at[i + 1] = _at[i] + Mathf.Max(1e-4f, Vector3.Distance(circuit[i], circuit[(i + 1) % n]));
            _total = _at[n];
        }

        public Boat BoatAt(int slot, float startU)
        {
            while (_boats.Count <= slot) _boats.Add(new Boat());
            var b = _boats[slot];
            if (!b.placed)
            {
                // Each its own rhythms (from its number, so every dimension's race is the same).
                var rng = new System.Random(7177 + slot * 131);
                float R() => (float)rng.NextDouble();
                b.u = Mathf.Repeat(startU, _total); b.v = cruise;
                b.rhythm1 = 0.07f + R() * 0.05f; b.rhythm2 = 0.17f + R() * 0.08f; b.phase1 = R() * 6.28f; b.phase2 = R() * 6.28f;
                b.weave1 = 0.21f + R() * 0.1f; b.weave2 = 0.47f + R() * 0.2f; b.wphase1 = R() * 6.28f; b.wphase2 = R() * 6.28f;
                b.lateral = InsideLine;
                b.placed = true;
            }
            return b;
        }

        int Stretch(float s)
        {
            int lo = 0, hi = _at.Length - 2;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (_at[mid] <= s) lo = mid; else hi = mid - 1; }
            return lo;
        }

        /// <summary>Where the circuit is at u, which way it runs, and how sharply it turns there (degrees a metre).</summary>
        void Sample(float u, out Vector3 pos, out Vector3 dir, out float bend)
        {
            float s = Mathf.Repeat(u, _total);
            int n = _points.Length, i = Stretch(s);
            float len = _at[i + 1] - _at[i], f = Mathf.Clamp01((s - _at[i]) / len);
            Vector3 a = _points[i], b = _points[(i + 1) % n], c = _points[(i + 2) % n];
            pos = Vector3.Lerp(a, b, f);
            float turn = Mathf.Min(len, 4f);
            dir = Vector3.Slerp((b - a).normalized, (c - b).normalized, Mathf.Clamp01((f * len - (len - turn)) / turn));
            bend = Vector3.Angle(b - a, c - b) / Mathf.Max(0.5f, len);
        }

        public void Step()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            float dt = Mathf.Min(Time.deltaTime, 0.1f), t = Time.time;
            if (dt <= 0f) return;
            foreach (var b in _boats)
            {
                if (!b.placed) continue;
                // Speed: the pack's, plus each boat's own surges and fades.
                b.v = cruise + SpeedSwing * (0.65f * Mathf.Sin(t * b.rhythm1 + b.phase1) + 0.35f * Mathf.Sin(t * b.rhythm2 + b.phase2));
                // Racing as a pack: one dropped well behind the boat in front draws back up (in its slipstream), so they
                // stay close enough to fight it out instead of spreading round the lap. (The leader gets no such help.)
                {
                    float gapAhead = float.MaxValue;
                    foreach (var o in _boats) { if (o == b || !o.placed) continue; float d = Rel(o.u - b.u); if (d > 0f && d < gapAhead) gapAhead = d; }
                    if (gapAhead < float.MaxValue) b.v += Mathf.Clamp((gapAhead - 18f) * 0.12f, 0f, 2.5f);
                }
                bool corner = BendAround(b.u, -8f, 14f) > 1f, cornerSoon = BendAround(b.u, 0f, 45f) > 1f;
                bool cornerNear = BendAround(b.u, -8f, 20f) > 1f, pullOutOk = BendAround(b.u, 0f, 15f) <= 1f;
                // Who's near: the nearest ahead on its own line, and whether anyone is alongside on the other.
                Boat ahead = null; float aheadD = float.MaxValue; bool otherClear = true, insideClear = true;
                foreach (var o in _boats)
                {
                    if (o == b || !o.placed) continue;
                    float d = Rel(o.u - b.u);   // (-: behind, +: ahead)
                    if (o.outside == b.outside) { if (d > 0f && d < aheadD) { ahead = o; aheadD = d; } }
                    else if (Mathf.Abs(d) < Alongside) otherClear = false;
                    if (!o.outside && d > -Touching - 2f && d < 26f) insideClear = false;   // (alongside it, or the one it's passing still ahead)
                }
                // Pulling out to pass: closing on a slower boat ahead, a straight before it, the outside line clear.
                if (!b.outside && ahead != null && aheadD < 22f && b.v > ahead.v + 0.4f && pullOutOk && otherClear) b.outside = true;
                // Back to the inside once clear of everyone on it (and before the corner, if it can).
                else if (b.outside && insideClear && (cornerSoon || ahead == null || aheadD > 30f)) b.outside = false;
                // Out on the passing line with the one it's passing still ahead: flat out, to get by before the corner
                // (once its nose is ahead the other gives way: see the single file rule below).
                if (b.outside)
                    foreach (var o in _boats)
                    {
                        if (o == b || !o.placed || o.outside) continue;
                        float d = Rel(o.u - b.u);
                        if (d > -2f && d < 26f) { b.v += PassPush; break; }
                    }
                // Its line (a little weave along the straights; none through the corners, wide of the marks).
                float line = b.outside ? (corner ? OutsideCorner : OutsideLine) : InsideLine;
                float weave = corner ? 0f : LineWeave * (0.7f * Mathf.Sin(t * b.weave1 + b.wphase1) + 0.3f * Mathf.Sin(t * b.weave2 + b.wphase2));
                float want = line + weave;
                foreach (var o in _boats)
                {
                    if (o == b || !o.placed) continue;
                    float d = Rel(o.u - b.u);
                    if (Mathf.Abs(d) > Touching * CornerFollow) continue;
                    // (Never across the bows or into the side of one alongside: while one is in the way, it holds its line.)
                    float toward = want - b.lateral, gapNow = o.lateral - b.lateral;
                    if (Mathf.Abs(toward) > 0.3f && Mathf.Abs(gapNow) > 0.5f && Mathf.Sign(toward) == Mathf.Sign(gapNow) && Mathf.Abs(gapNow) < Mathf.Abs(toward) + Beam) want = b.lateral;   // (moving toward it, and it's in the way)
                    // (Behind one on its line, inside its spray: it drops back rather than run into it.)
                    // (Through a corner, further back: the tail of the one ahead and its own bow both stick out across the curve toward each other.)
                    if (d > 0f && d < (cornerNear ? Touching * CornerFollow : Touching) && Mathf.Abs(b.lateral - o.lateral) < Beam) b.v = Mathf.Min(b.v, o.v * 0.85f);
                }
                // Through the corners in single file: the tail of spray a boat throws up swings wide as it turns, right across
                // the outside line, so coming up to a corner the one behind drops back until they're nose to tail.
                if (cornerNear)
                    foreach (var o in _boats)
                    {
                        if (o == b || !o.placed) continue;
                        float d = Rel(o.u - b.u);
                        if (d > 0f && d < Touching + 2f && Mathf.Abs(b.lateral - o.lateral) >= Beam && Mathf.Abs(b.lateral - o.lateral) < CornerApart) b.v = Mathf.Min(b.v, o.v * 0.8f);   // (on the other line but not yet out wide enough: same line is the following rule)
                }
                // Steering across: smooth, with a top speed sideways.
                float latAccel = Mathf.Clamp((want - b.lateral) * 1.8f - b.latVel * 2.2f, -5f, 5f);
                b.latVel = Mathf.Clamp(b.latVel + latAccel * dt, -2.2f, 2.2f);
                b.lateral += b.latVel * dt;
            }
            // Who's ahead of whom before and after the move: a pass is one boat's place relative to another flipping.
            for (int i = 0; i < _boats.Count; i++)
            for (int j = i + 1; j < _boats.Count; j++)
            {
                var a = _boats[i]; var b = _boats[j];
                if (!a.placed || !b.placed) continue;
                float before = Mathf.Repeat(b.u - a.u + _total / 2f, _total) - _total / 2f;
                float after = Mathf.Repeat(b.u + b.v * dt - a.u - a.v * dt + _total / 2f, _total) - _total / 2f;
                if (Mathf.Abs(before) < 20f && Mathf.Sign(before) != Mathf.Sign(after)) Passes++;
            }
            foreach (var b in _boats) if (b.placed) b.u = Mathf.Repeat(b.u + b.v * dt, _total);
            // (For checking: how close any two hulls came: the clear water between them, nose to tail or side to side; below 0 they'd touch.)
            for (int i = 0; i < _boats.Count; i++)
            for (int j = i + 1; j < _boats.Count; j++)
            {
                var a = _boats[i]; var b = _boats[j];
                if (!a.placed || !b.placed) continue;
                float along = Mathf.Abs(Mathf.Repeat(b.u - a.u + _total / 2f, _total) - _total / 2f);
                float across = Mathf.Abs(b.lateral - a.lateral);
                Closest = Mathf.Min(Closest, Mathf.Max(along - HullLength, across - HullWidth));
            }
        }

        const float HullLength = 10f, HullWidth = 2.2f;   // (the powerboat's, nose to the end of its spray, with a little to spare)

        /// <summary>For checking: how many times one boat has got past another, and the least clear water there's been between two hulls (metres; below 0 they'd touch).</summary>
        public int Passes { get; private set; }
        public float Closest { get; private set; } = float.MaxValue;

        /// <summary>A boat's place, heading (turned into its weave) and lean (into the turn it's making).</summary>
        public void Pose(Boat b, out Vector3 position, out Quaternion rotation)
        {
            Sample(b.u, out var pos, out var dir, out _);
            var right = Vector3.Cross(Vector3.up, dir);
            position = pos + right * b.lateral;
            var heading = (dir * b.v + right * b.latVel).normalized;
            float lean = Mathf.Clamp(-b.latVel * 5f, -14f, 14f);
            rotation = Quaternion.LookRotation(heading) * Quaternion.Euler(0f, 0f, lean);
        }
    }

    /// <summary>A powerboat in a RaceBoats race: reads its place from the race each frame, bouncing over the chop.</summary>
    public class RaceBoatDriver : MonoBehaviour
    {
        public RaceBoats race;
        public int slot;
        public float startU, bob = 0.1f, bobSpeed = 5f, roll = 3f;
        RaceBoats.Boat _boat;

        void Start()
        {
            if (race != null) _boat = race.BoatAt(slot, startU);
            Update();
        }

        void Update()
        {
            if (race == null || _boat == null) return;
            race.Step();
            race.Pose(_boat, out var pos, out var rot);
            float t = Time.time;
            transform.localPosition = pos + Vector3.up * (bob * Mathf.Sin(t * bobSpeed + slot));
            transform.localRotation = rot * Quaternion.Euler(0f, 0f, roll * Mathf.Cos(t * bobSpeed * 0.7f + slot));
        }
    }
}
