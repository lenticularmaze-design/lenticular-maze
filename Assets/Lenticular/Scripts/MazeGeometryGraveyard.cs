using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The Haunted House's graveyard.
    //
    // Family plots laid out in rows behind iron railings, each with its gate (two stone pillars
    // under an iron arch, a lantern on each) and some with a pillared crypt at the back; bare,
    // clawing trees with crows in them and a lantern hung from a bough; gravel paths winding out
    // from the house between crooked lamp posts, jack-o'-lanterns grinning in the dark, and stray
    // leaning stones between it all. Ghosts drift among the graves, bats wheel overhead, and will-o'-the-wisps hang low
    // over the mounds: all in a pale shade of the dimension's colour.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): the scenery is sculpted and combined once per
    // maze size and shared by every dimension; ghosts and bats are each dimension's own.
    public static partial class MazeGeometry
    {
        static Vector3 Radial(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));

        /// <summary>The graveyard beyond the house (shared), its ghosts, bats and wisps (this dimension's own).</summary>
        public static void AddHauntedOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "HauntedGraveyard";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildHauntedGraveyard(temp, maze, skin), FootprintKey(maze));   // (rebuilt for a new outline: the porches follow it)
                AddPorchLights(parent, maze, skin, layer);
                float half = maze.HalfExtent, reach = ViewReach(maze);
                var rng = new System.Random(6661);
                float R() => (float)rng.NextDouble();

                // Will-o'-the-wisps: low over the graves, a few higher among the boughs.
                if (cache.motes == null)
                {
                    var at = new List<Vector3>();
                    int count = CountFor(half + 2f, reach, 0.55f, 160, 1800);
                    for (int k = 0; k < count; k++)
                    {
                        float a = R() * Mathf.PI * 2f, dist = Mathf.Lerp(half + 2f, reach, Mathf.Sqrt(R()));
                        at.Add(Radial(a) * dist + Vector3.up * (0.3f + R() * R() * 4.5f));
                    }
                    cache.motes = MoteField(at, 37, 0.07f, 0.3f, 0.35f, 1.7f);
                }
                AddMotes(parent, "GraveWisps", cache.motes, skin.hauntGhost, 1.1f, layer);

                // Ghosts: each on its own wide round of the graveyard, at head height or a little above.
                var ghosts = new GameObject("Ghosts") { layer = layer }.transform;
                ghosts.SetParent(parent, false);
                int ghostCount = Mathf.Clamp(5 + maze.size / 5, 6, 10);
                float inner = (half * 1.45f + 9f) / 0.84f;   // (their rounds swell and shrink by a sixth: never in over where the camera can sit)
                for (int k = 0; k < ghostCount; k++)
                {
                    var ghost = new GameObject("Ghost").transform;
                    ghost.SetParent(ghosts, false);
                    ghost.localScale = Vector3.one * (1.15f + R() * 0.55f);
                    var drift = Creatures.BuildGhost(ghost, skin.hauntGhost, skin.hauntGlass, layer);
                    drift.radius = Mathf.Lerp(inner, Mathf.Max(inner + 6f, reach * 0.8f), (k + R()) / ghostCount);
                    drift.height = 3.1f + R() * 2.3f;   // (they dip nearly two metres as they wander: never into the ground)
                    drift.speed = (1.1f + R() * 1.1f) / drift.radius;    // a slow walking pace, whatever the round's size
                    drift.phase = R() * Mathf.PI * 2f;
                    drift.direction = k % 2 == 0 ? 1f : -1f;
                    drift.beat = 0.9f + R() * 0.5f;
                }

                // Bats over the graves.
                var bats = new GameObject("GraveBats") { layer = layer }.transform;
                bats.SetParent(parent, false);
                for (int k = 0; k < 5; k++)
                {
                    var bat = new GameObject("Bat").transform;
                    bat.SetParent(bats, false);
                    bat.localScale = Vector3.one * (0.9f + R() * 0.5f);
                    var fly = bat.gameObject.AddComponent<BatFlyer>();
                    fly.radius = half * (1.5f + R() * 0.7f) + 10f;
                    fly.height = 10f + R() * 6f;
                    fly.speed = 0.2f + R() * 0.18f;
                    fly.phase = R() * Mathf.PI * 2f;
                    fly.direction = k % 2 == 0 ? 1f : -1f;
                    fly.beats = 2.7f + R() * 0.9f;
                    Creatures.BuildBat(bat, skin.hauntBark, skin.hauntIron, skin.hauntFlame, layer);
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildHauntedGraveyard(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(1031);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, reach = ViewReach(maze);
            var space = new Spacing();

            var trees = new[]
            {
                Frozen("GraveTree", r => SculptBareTree(r, "GraveTree0", skin.hauntBark, skin.hauntIron, skin.hauntIron, skin.hauntFlame, 0, 7.5f)),
                Frozen("GraveTree", r => SculptBareTree(r, "GraveTree1", skin.hauntBark, skin.hauntIron, skin.hauntIron, skin.hauntFlame, 1, 9f)),
                Frozen("GraveTree", r => SculptBareTree(r, "GraveTree2", skin.hauntBark, skin.hauntIron, null, null, 2, 6.5f)),
            };
            var graves = new[] { Frozen("Grave", r => SculptGrave(r, skin, 0)), Frozen("Grave", r => SculptGrave(r, skin, 1)), Frozen("Grave", r => SculptGrave(r, skin, 2)), Frozen("Grave", r => SculptGrave(r, skin, 3)) };
            var crypt = Frozen("Crypt", r => SculptCrypt(r, skin));
            var railing = Frozen("Railing", r => SculptRailing(r, skin));
            var gate = Frozen("GraveGate", r => SculptGraveGate(r, skin));
            var pumpkins = Frozen("Pumpkins", r => SculptPumpkins(r, skin));
            var lamp = Frozen("GraveLamp", r => SculptGraveLamp(r, skin));

            // Railings between two points, in pieces of about four metres.
            void Rail(Vector3 a, Vector3 b)
            {
                float len = Vector3.Distance(a, b);
                if (len < 1.2f) return;
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 4f));
                var turn = Quaternion.LookRotation(Vector3.Cross((b - a).normalized, Vector3.up));   // (the railing runs along its own X)
                for (int i = 0; i < n; i++)
                    PlaceShape(railing, parent, Vector3.Lerp(a, b, (i + 0.5f) / n), turn, new Vector3(len / n / 4f, 1f, 1f));
            }

            // A porch on each side of the house (see HauntedPorch), and a gravel path from each porch's step
            // winding out to the far edge, a lamp post every few paces on one side or the other.
            var pathRng = new System.Random(1033);   // (its own draw, so the near graveyard stays exactly as it was)
            foreach (var (at, dir, perp) in PorchSpots(maze))
            {
                HauntedPorch(parent, at, dir, perp, skin);
                space.Add(at + dir * 1.3f, 2.4f);              // (the porch and the step)
                space.Add(at + dir * (PorchFront + 1f), 1.6f);
                float wallAt = Vector3.Dot(at, dir), off = Vector3.Dot(at, perp), start = wallAt + PorchFront - 0.3f;   // (off: how far along the wall the porch is)
                float wobble = (R() - 0.5f) * 2f, phase = R() * 6f;
                // Straight out from the porch for a few paces, then wandering gently.
                Vector3 PathAt(float d) => dir * d + perp * (off + Mathf.Sin(d * 0.07f + phase) * 4f * wobble * Mathf.Clamp01((d - start - 4f) / 10f));
                var prev = PathAt(start);
                int steps = Mathf.CeilToInt((reach - start) / 3.2f);
                for (int i = 0; i < steps; i++)
                {
                    var next = PathAt(start + (i + 1) * 3.2f);
                    var mid = (prev + next) / 2f;
                    var along = (next - prev).normalized;
                    Prop("Path", parent, PrimitiveType.Cube, mid + Vector3.up * 0.012f, Quaternion.LookRotation(along), new Vector3(2f + R() * 0.3f, 0.03f, Vector3.Distance(prev, next) + 0.6f), skin.hauntStone, false);
                    space.Add(mid, 1.7f);
                    if (i % 3 == 1)
                    {
                        var beside = mid + Vector3.Cross(Vector3.up, along) * ((i / 3) % 2 == 0 ? 1.8f : -1.8f);
                        PlaceShape(lamp, parent, beside, Quaternion.Euler((R() - 0.5f) * 8f, R() * 360f, (R() - 0.5f) * 8f), Vector3.one * (0.9f + R() * 0.25f));
                        space.Add(beside, 0.5f);
                    }
                    prev = next;
                }
                // ...and on out to where the home screen's camera stops seeing the ground (the user: "the paths dont go
                // far enough out to be seen all the way to the edge on the main screen"), in longer pieces, fewer lamps.
                const float farStep = 4.8f;
                int farSteps = Mathf.CeilToInt((HomeReach(maze) + 10f - start - steps * 3.2f) / farStep);
                for (int i = 0; i < farSteps; i++)
                {
                    var next = PathAt(start + steps * 3.2f + (i + 1) * farStep);
                    var mid = (prev + next) / 2f;
                    var along = (next - prev).normalized;
                    Prop("Path", parent, PrimitiveType.Cube, mid + Vector3.up * 0.012f, Quaternion.LookRotation(along), new Vector3(2f + (float)pathRng.NextDouble() * 0.3f, 0.03f, Vector3.Distance(prev, next) + 0.6f), skin.hauntStone, false);
                    space.Add(mid, 2.4f);
                    if (i % 4 == 1)
                    {
                        var beside = mid + Vector3.Cross(Vector3.up, along) * ((i / 4) % 2 == 0 ? 1.8f : -1.8f);
                        PlaceShape(lamp, parent, beside, Quaternion.Euler(0f, (float)pathRng.NextDouble() * 360f, 0f), Vector3.one * (0.9f + (float)pathRng.NextDouble() * 0.25f));
                        space.Add(beside, 0.5f);
                    }
                    prev = next;
                }
            }

            // Family plots: rows of graves facing the house, railed in, a gate at the front; every third has a crypt at the back.
            const float colStep = 2.1f, rowStep = 3.1f;
            int plots = CountFor(half + 10f, reach, 0.055f, 6, 60);
            for (int k = 0; k < plots; k++)
            {
                int cols = 3 + rng.Next(3), rows = 2 + rng.Next(2);
                bool withCrypt = k % 3 == 0;
                float w = cols * colStep + 1.4f, d = rows * rowStep + 1.2f + (withCrypt ? 6f : 0f);
                float radius = 0.5f * Mathf.Sqrt(w * w + d * d) + 0.6f;
                if (!space.OnRing(rng, half + 9f + radius, reach - radius * 0.5f, radius, out var c, angle: (k + R() * 0.7f) / plots * Mathf.PI * 2f, gap: 1.2f, square: half + 5f + radius)) continue;
                var face = Quaternion.LookRotation(-c.normalized) * Quaternion.Euler(0f, (R() - 0.5f) * 36f, 0f);   // +Z looks to the house
                Vector3 At(float x, float z) => c + face * new Vector3(x, 0f, z);
                float front = d / 2f, back = -d / 2f, gravesBack = front - 1.2f - rows * rowStep;
                for (int row = 0; row < rows; row++)
                for (int col = 0; col < cols; col++)
                {
                    if (R() < 0.1f) continue;   // (a gap in the row now and then)
                    var at = At((col - (cols - 1) / 2f) * colStep, front - 1.5f - (row + 0.5f) * rowStep);
                    var lean = Quaternion.Euler((R() - 0.5f) * 9f, (R() - 0.5f) * 14f, (R() - 0.5f) * 11f);
                    PlaceShape(graves[rng.Next(graves.Length)], parent, at, face * lean, Vector3.one * (0.85f + R() * 0.35f));
                }
                if (withCrypt) PlaceShape(crypt, parent, At(0f, gravesBack - 3.1f), face, Vector3.one * (0.9f + R() * 0.2f), true);
                // The railings: both sides and the back, and the front either side of the gate.
                Rail(At(-w / 2f, back), At(-w / 2f, front)); Rail(At(w / 2f, front), At(w / 2f, back)); Rail(At(w / 2f, back), At(-w / 2f, back));
                Rail(At(-w / 2f, front), At(-1.9f, front)); Rail(At(1.9f, front), At(w / 2f, front));
                PlaceShape(gate, parent, At(0f, front), face, Vector3.one);
                // A pumpkin or two by the gate.
                if (k % 2 == 0) PlaceShape(pumpkins, parent, At(2.9f + R(), front + 1.1f), face * Quaternion.Euler(0f, (R() - 0.5f) * 60f, 0f), Vector3.one * (0.9f + R() * 0.4f));
            }

            // The trees: bigger and more gnarled the further from the house.
            int count = CountFor(half + 6f, reach, 0.17f, 12);
            for (int k = 0; k < count; k++)
            {
                if (!space.OnRing(rng, half + 6f, reach, 2f, out var p, angle: (k + R() * 0.7f) / count * Mathf.PI * 2f, gap: 0.6f, square: half + 8f)) continue;
                float far = Mathf.InverseLerp(half + 6f, reach, new Vector2(p.x, p.z).magnitude);
                float s = Mathf.Lerp(0.8f, 1.1f, R()) * Mathf.Lerp(1f, 1.55f, far);
                PlaceShape(trees[k % 3], parent, p + Vector3.down * 0.1f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.9f + R() * 0.25f), s));
            }

            // Lamp posts, pumpkins and stray stones between the plots, right up to the house.
            int lamps = CountFor(half + 3.5f, reach, 0.04f, 6);
            for (int k = 0; k < lamps; k++)
                if (space.OnRing(rng, half + 3.5f, reach, 0.6f, out var p, gap: 2f, square: half + 3.5f))
                    PlaceShape(lamp, parent, p, Quaternion.Euler((R() - 0.5f) * 8f, R() * 360f, (R() - 0.5f) * 8f), Vector3.one * (0.9f + R() * 0.25f));
            int patches = CountFor(half + 2.5f, reach, 0.1f, 12);
            for (int k = 0; k < patches; k++)
                if (space.OnRing(rng, half + 2.5f, reach, 1f, out var p, gap: 0.5f, square: half + 2.5f))
                    PlaceShape(pumpkins, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.7f + R() * 0.7f));
            int strays = CountFor(half + 3.5f, reach, 0.45f, 36);
            for (int k = 0; k < strays; k++)
                if (space.OnRing(rng, half + 3.5f, reach, 0.9f, out var p, gap: 0.5f, square: half + 3.5f))
                    PlaceShape(graves[rng.Next(graves.Length)], parent, p, Quaternion.LookRotation(-p.normalized) * Quaternion.Euler((R() - 0.5f) * 16f, (R() - 0.5f) * 70f, (R() - 0.5f) * 20f),
                        Vector3.one * (0.8f + R() * 0.45f));
        }

        /// <summary>
        /// A bare tree (the graveyard's, and the desert's dead mesquite): a trunk that twists up from
        /// spreading roots, and crooked boughs that reach out and claw back up, each forking into
        /// twigs. With a bird's paint it has a crow on one bough; with a lantern's, a lantern hangs
        /// from another.
        /// </summary>
        static void SculptBareTree(Transform root, string key, Material bark, Material bird, Material iron, Material flame, int variant, float height)
        {
            var sk = Sculpt.Begin(root, key);
            var rng = new System.Random(4400 + variant * 53);
            float R() => (float)rng.NextDouble();
            var lean = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * (height * 0.24f);
            var trunk = Sculpt.Curve(4, Vector3.zero, new Vector3(0.25f, height * 0.3f, -0.2f) + lean * 0.2f, new Vector3(-0.3f, height * 0.6f, 0.2f) + lean * 0.6f, new Vector3(0f, height * 0.86f, 0f) + lean);
            float girth = height * 0.052f;
            sk.Sweep(bark, trunk, new[] { Kr(0f, girth * 2.1f), Kr(0.07f, girth * 1.3f), Kr(0.3f, girth), Kr(0.7f, girth * 0.7f), Kr(1f, girth * 0.28f) }, 8, Cap.Flat, Cap.Round, 0.5f, true, new Vector2(2f, 0.3f));
            for (int k = 0; k < 4; k++)
            {
                var dir = Radial((k + R() * 0.5f) / 4f * Mathf.PI * 2f);
                sk.Sweep(bark, new[] { dir * girth * 0.8f + Vector3.up * 0.5f, dir * girth * 2.7f + Vector3.up * 0.13f, dir * girth * 4.3f + Vector3.down * 0.05f },
                    new[] { Kr(0f, girth * 0.62f), Kr(0.5f, girth * 0.36f), Kr(1f, 0.04f) }, 5, Cap.Flat, Cap.Round, 0.3f, true, new Vector2(1f, 0.3f));
            }
            int boughs = 4 + variant % 2;
            for (int k = 0; k < boughs; k++)
            {
                var dir = Radial((k + R() * 0.6f) / boughs * Mathf.PI * 2f);
                var from = trunk[Mathf.Clamp(Mathf.RoundToInt((0.42f + 0.12f * k) * (trunk.Length - 1)), 0, trunk.Length - 1)];
                float len = height * (0.3f + R() * 0.15f);
                var mid = from + dir * (len * 0.55f) + Vector3.up * (len * 0.16f);
                var end = from + dir * (len * 0.98f) + Vector3.up * (len * (0.5f + R() * 0.3f));
                var tip = end + (dir * -0.18f + Vector3.up * 0.34f) * len * 0.55f;                     // (it claws back in at the tip)
                var bough = Sculpt.Curve(3, from, mid, end, tip);
                sk.Sweep(bark, bough, new[] { Kr(0f, girth * 0.5f), Kr(0.6f, girth * 0.26f), Kr(1f, 0.03f) }, 5, Cap.Flat, Cap.Round, 0.4f, true, new Vector2(1f, 0.3f));
                for (int m = 0; m < 2; m++)
                {
                    var side = Quaternion.AngleAxis(m == 0 ? 58f : -62f, Vector3.up) * dir;
                    var t0 = Vector3.Lerp(mid, end, 0.45f + 0.4f * m);
                    sk.Sweep(bark, new[] { t0, t0 + side * (len * 0.3f) + Vector3.up * (len * 0.12f), t0 + side * (len * 0.4f) + Vector3.up * (len * 0.36f) },
                        new[] { Kr(0f, girth * 0.2f), Kr(1f, 0.02f) }, 4, Cap.Flat, Cap.Round, 0.3f, true, new Vector2(1f, 0.3f));
                }
                if (bird != null && k == 1)
                {
                    // A crow on the bough: hunched body, head, a beak, a tail.
                    var perch = Vector3.Lerp(mid, end, 0.55f) + Vector3.up * (girth * 0.3f + 0.16f);
                    var turn = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up));
                    sk.Ball(bird, perch, new Vector3(0.24f, 0.26f, 0.44f), turn * Quaternion.Euler(-28f, 0f, 0f), 1f, 8, 5);
                    sk.Ball(bird, perch + turn * new Vector3(0f, 0.17f, 0.17f), Vector3.one * 0.17f, null, 1f, 7, 5);
                    sk.Cyl(bird, perch + turn * new Vector3(0f, 0.16f, 0.24f), perch + turn * new Vector3(0f, 0.12f, 0.36f), 0.035f, 0.006f, 5);
                    sk.Box(bird, perch + turn * new Vector3(0f, -0.08f, -0.27f), new Vector3(0.11f, 0.03f, 0.24f), 0.01f, turn * Quaternion.Euler(24f, 0f, 0f));
                }
                if (flame != null && k == 2)
                {
                    // A lantern on a chain from the bough.
                    var hook = Vector3.Lerp(from, mid, 0.8f);
                    float drop = len * 0.3f + 0.5f;
                    sk.Cyl(iron, hook, hook + Vector3.down * drop, 0.016f, 0.016f, 4);
                    Lantern(sk, hook + Vector3.down * (drop + 0.2f), 1f, iron, flame);
                }
            }
            sk.Finish(key, false);
        }

        /// <summary>A lantern: a glowing flame in an iron cage (a cap, a base, four bars), centred on its flame.</summary>
        static void Lantern(Sculpt sk, Vector3 c, float s, Material iron, Material flame)
        {
            sk.Ball(flame, c, new Vector3(0.2f, 0.3f, 0.2f) * s, null, 1f, 8, 5);
            sk.Cyl(iron, c + Vector3.up * 0.17f * s, c + Vector3.up * 0.3f * s, 0.17f * s, 0.03f * s, 6);
            sk.Cyl(iron, c + Vector3.down * 0.2f * s, c + Vector3.down * 0.16f * s, 0.14f * s, 0.14f * s, 6);
            for (int k = 0; k < 4; k++)
            {
                var o = Radial(k * Mathf.PI / 2f + Mathf.PI / 4f) * 0.125f * s;
                sk.Cyl(iron, c + o + Vector3.down * 0.17f * s, c + o + Vector3.up * 0.18f * s, 0.012f * s, 0.012f * s, 4);
            }
        }

        /// <summary>A grave: its stone (round-topped, a cross on steps, a pointed gothic slab, or an obelisk) and the mound before it.</summary>
        static void SculptGrave(Transform root, Skin skin, int kind)
        {
            var sk = Sculpt.Begin(root, "Grave" + kind);
            var stone = skin.hauntStone;
            switch (kind)
            {
                case 0:
                    sk.Box(stone, new Vector3(0f, 0.08f, 0f), new Vector3(1.05f, 0.16f, 0.42f), 0.02f);
                    sk.Box(stone, new Vector3(0f, 0.62f, 0f), new Vector3(0.82f, 0.95f, 0.2f), 0.02f);
                    sk.Cyl(stone, new Vector3(0f, 1.09f, -0.1f), new Vector3(0f, 1.09f, 0.1f), 0.41f, 0.41f, 14);
                    break;
                case 1:
                    sk.Box(stone, new Vector3(0f, 0.14f, 0f), new Vector3(0.9f, 0.28f, 0.66f), 0.02f);
                    sk.Box(stone, new Vector3(0f, 0.38f, 0f), new Vector3(0.6f, 0.2f, 0.44f), 0.02f);
                    sk.Box(stone, new Vector3(0f, 1.28f, 0f), new Vector3(0.22f, 1.6f, 0.17f), 0.02f);
                    sk.Box(stone, new Vector3(0f, 1.62f, 0f), new Vector3(0.84f, 0.21f, 0.17f), 0.02f);
                    // A candle left on the step.
                    sk.Cyl(skin.hauntWax, new Vector3(0.3f, 0.28f, 0.24f), new Vector3(0.3f, 0.47f, 0.24f), 0.045f, 0.04f, 6);
                    sk.Ball(skin.hauntFlame, new Vector3(0.3f, 0.54f, 0.24f), new Vector3(0.07f, 0.13f, 0.07f), null, 1f, 6, 4);
                    break;
                case 2:
                    sk.Box(stone, new Vector3(0f, 0.08f, 0f), new Vector3(1.2f, 0.16f, 0.44f), 0.02f);
                    sk.Box(stone, new Vector3(0f, 0.55f, 0f), new Vector3(0.98f, 0.8f, 0.22f), 0.02f);
                    sk.Box(stone, new Vector3(0f, 0.95f, 0f), new Vector3(0.69f, 0.69f, 0.22f), 0.02f, Quaternion.Euler(0f, 0f, 45f));   // the point
                    break;
                default:
                    sk.Box(stone, new Vector3(0f, 0.16f, 0f), new Vector3(0.78f, 0.32f, 0.78f), 0.02f);
                    sk.Cyl(stone, new Vector3(0f, 0.32f, 0f), new Vector3(0f, 2.3f, 0f), 0.3f, 0.19f, 4);
                    sk.Cyl(stone, new Vector3(0f, 2.3f, 0f), new Vector3(0f, 2.62f, 0f), 0.19f, 0.01f, 4);
                    break;
            }
            sk.Ball(skin.hauntMud, new Vector3(0f, 0.02f, 1.3f), new Vector3(1f, 0.4f, 2.05f), null, 1f, 10, 5, 0f, 90f);
            sk.Finish("Grave", false);
        }

        /// <summary>A crypt: steps, a stone chamber, four columns across the front under a pitched roof, an iron door with a lit grille over it, urns either side.</summary>
        static void SculptCrypt(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Crypt");
            var stone = skin.hauntStone;
            sk.Box(stone, new Vector3(0f, 0.12f, 0f), new Vector3(4.7f, 0.24f, 5.7f), 0.03f);
            sk.Box(stone, new Vector3(0f, 0.34f, 0f), new Vector3(4.2f, 0.2f, 5.2f), 0.03f);
            sk.Box(stone, new Vector3(0f, 1.9f, -0.35f), new Vector3(3.4f, 2.9f, 3.9f), 0.04f);
            foreach (float x in new[] { -1.5f, -0.75f, 0.75f, 1.5f })
            {
                sk.Cyl(stone, new Vector3(x, 0.44f, 2.05f), new Vector3(x, 3.3f, 2.05f), 0.18f, 0.15f, 10);
                sk.Box(stone, new Vector3(x, 3.36f, 2.05f), new Vector3(0.46f, 0.13f, 0.46f), 0.02f);
            }
            sk.Box(stone, new Vector3(0f, 3.53f, 0.1f), new Vector3(3.9f, 0.22f, 5.2f), 0.03f);
            foreach (float s in new[] { -1f, 1f })
                sk.Box(stone, new Vector3(s * 0.94f, 4.08f, 0.1f), new Vector3(2.12f, 0.2f, 5.3f), 0.02f, Quaternion.Euler(0f, 0f, -s * 28f));
            sk.Box(stone, new Vector3(0f, 3.95f, 2.6f), new Vector3(2.5f, 0.62f, 0.12f), 0.02f);                    // the gable's face
            sk.Box(stone, new Vector3(0f, 5f, 2.6f), new Vector3(0.14f, 0.8f, 0.14f), 0.02f);
            sk.Box(stone, new Vector3(0f, 5.12f, 2.6f), new Vector3(0.5f, 0.14f, 0.14f), 0.02f);
            sk.Box(skin.hauntIron, new Vector3(0f, 1.46f, 1.62f), new Vector3(1.1f, 2.05f, 0.08f), 0.02f);
            sk.Box(skin.hauntFlame, new Vector3(0f, 2.74f, 1.62f), new Vector3(0.9f, 0.26f, 0.06f), 0.01f);          // a light burning inside
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Cyl(stone, new Vector3(s * 1.95f, 0.44f, 2.45f), new Vector3(s * 1.95f, 0.62f, 2.45f), 0.13f, 0.09f, 8);
                sk.Ball(stone, new Vector3(s * 1.95f, 0.86f, 2.45f), new Vector3(0.46f, 0.52f, 0.46f), null, 1f, 10, 6);
            }
            sk.Finish("Crypt", true);
        }

        /// <summary>Four metres of iron railing along X: two rails, spear-tipped bars, a post with a ball at one end.</summary>
        static void SculptRailing(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Railing");
            var iron = skin.hauntIron;
            sk.Box(iron, new Vector3(0f, 0.32f, 0f), new Vector3(4f, 0.06f, 0.05f), 0f);
            sk.Box(iron, new Vector3(0f, 1.12f, 0f), new Vector3(4f, 0.06f, 0.05f), 0f);
            for (int i = 0; i < 8; i++)
            {
                float x = -1.75f + i * 0.5f;
                sk.Cyl(iron, new Vector3(x, 0.04f, 0f), new Vector3(x, 1.36f, 0f), 0.024f, 0.024f, 4);
                sk.Cyl(iron, new Vector3(x, 1.36f, 0f), new Vector3(x, 1.6f, 0f), 0.05f, 0.004f, 4);
            }
            sk.Cyl(iron, new Vector3(-2f, 0f, 0f), new Vector3(-2f, 1.66f, 0f), 0.06f, 0.06f, 6);
            sk.Ball(iron, new Vector3(-2f, 1.74f, 0f), Vector3.one * 0.17f, null, 1f, 6, 4);
            sk.Finish("Railing", false);
        }

        /// <summary>A plot's gate: two stone pillars with a lantern on each, an iron arch between them with a finial.</summary>
        static void SculptGraveGate(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "GraveGate");
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Box(skin.hauntStone, new Vector3(s * 1.6f, 1.2f, 0f), new Vector3(0.6f, 2.4f, 0.6f), 0.03f);
                sk.Box(skin.hauntStone, new Vector3(s * 1.6f, 2.48f, 0f), new Vector3(0.78f, 0.16f, 0.78f), 0.02f);
                Lantern(sk, new Vector3(s * 1.6f, 2.8f, 0f), 1.15f, skin.hauntIron, skin.hauntFlame);
            }
            var arch = Sculpt.Curve(5, new Vector3(-1.5f, 2.6f, 0f), new Vector3(-0.95f, 3.5f, 0f), new Vector3(0.95f, 3.5f, 0f), new Vector3(1.5f, 2.6f, 0f));
            sk.Sweep(skin.hauntIron, arch, new[] { Kr(0f, 0.05f), Kr(1f, 0.05f) }, 5, Cap.Flat, Cap.Flat, 0.3f, true);
            sk.Cyl(skin.hauntIron, new Vector3(0f, 3.62f, 0f), new Vector3(0f, 4.05f, 0f), 0.06f, 0.005f, 5);
            sk.Finish("GraveGate", false);
        }

        /// <summary>Three pumpkins: two carved into jack-o'-lanterns, lit from inside, and a little one.</summary>
        static void SculptPumpkins(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Pumpkins");
            var spots = new[] { (x: 0f, z: 0f, r: 0.5f, yaw: 8f, face: true), (x: 0.85f, z: 0.2f, r: 0.36f, yaw: -32f, face: true), (x: -0.6f, z: 0.5f, r: 0.25f, yaw: 60f, face: false) };
            foreach (var s in spots)
            {
                var c = new Vector3(s.x, s.r * 0.8f, s.z);
                var turn = Quaternion.Euler(0f, s.yaw, 0f);
                sk.Ball(skin.hauntPumpkin, c, new Vector3(s.r * 2.1f, s.r * 1.62f, s.r * 2.1f), turn, 1f, 12, 7);
                sk.Cyl(skin.hauntBark, c + Vector3.up * s.r * 0.76f, c + turn * new Vector3(s.r * 0.12f, s.r * 1.08f, 0f), s.r * 0.11f, s.r * 0.07f, 5);
                if (!s.face) continue;
                foreach (float e in new[] { -1f, 1f })
                    sk.Ball(skin.hauntFlame, c + turn * new Vector3(e * s.r * 0.36f, s.r * 0.22f, s.r * 0.93f), new Vector3(s.r * 0.3f, s.r * 0.3f, s.r * 0.16f), turn * Quaternion.Euler(0f, 0f, 45f), 2.4f, 6, 4);
                sk.Ball(skin.hauntFlame, c + turn * new Vector3(0f, -s.r * 0.2f, s.r * 0.98f), new Vector3(s.r * 0.84f, s.r * 0.24f, s.r * 0.16f), turn, 1.6f, 8, 4);
            }
            sk.Finish("Pumpkins", false);
        }

        /// <summary>A crooked iron lamp post with a lantern hung from its hook.</summary>
        static void SculptGraveLamp(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "GraveLamp");
            var post = Sculpt.Curve(4, Vector3.zero, new Vector3(0.07f, 1.4f, 0f), new Vector3(-0.06f, 2.7f, 0f), new Vector3(0.14f, 3.2f, 0f), new Vector3(0.48f, 3.12f, 0f));
            sk.Sweep(skin.hauntIron, post, new[] { Kr(0f, 0.085f), Kr(0.1f, 0.055f), Kr(1f, 0.035f) }, 6, Cap.Flat, Cap.Round, 0.3f, true);
            sk.Cyl(skin.hauntIron, new Vector3(0f, 0f, 0f), new Vector3(0f, 0.14f, 0f), 0.2f, 0.11f, 8);
            sk.Cyl(skin.hauntIron, new Vector3(0.48f, 3.12f, 0f), new Vector3(0.48f, 2.9f, 0f), 0.014f, 0.014f, 4);
            Lantern(sk, new Vector3(0.48f, 2.6f, 0f), 1.2f, skin.hauntIron, skin.hauntFlame);
            sk.Finish("GraveLamp", false);
        }
    }
}
