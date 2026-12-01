using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The Enchanted Forest beyond its hedges.
    //
    // A storybook wood: the firs of the maze carry on outside, among great old oaks (each with a
    // little door between its roots, lit windows up the trunk and lanterns in its boughs) and
    // slim pale birches; toadstool cottages with round glowing windows and crooked chimneys;
    // giant spotted toadstools, clumps of tall flowers, flowering shrubs, a wishing well whose
    // water glows; stepping stones leading from the maze to the glades, a fairy lantern beside
    // them every few paces. Deer graze in the glades inside rings of toadstools, and in one a
    // unicorn; fireflies everywhere.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): the scenery is sculpted and combined once per
    // maze size and shared by every dimension; the animals are each dimension's own.
    public static partial class MazeGeometry
    {
        /// <summary>The storybook wood (shared), its deer, unicorn and fireflies (this dimension's own).</summary>
        public static void AddEnchantedOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "EnchantedWood";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var glades = WoodsGlades(maze);
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildEnchantedWood(temp, maze, skin, glades));
                float half = maze.HalfExtent, reach = ViewReach(maze);

                if (cache.motes == null)
                {
                    var rng = new System.Random(733);
                    float R() => (float)rng.NextDouble();
                    var at = new List<Vector3>();
                    int count = CountFor(half + 2f, reach, 0.8f, 200, 2400);
                    for (int k = 0; k < count; k++)
                    {
                        float a = R() * Mathf.PI * 2f, dist = Mathf.Lerp(half + 2f, reach, Mathf.Sqrt(R()));
                        at.Add(Radial(a) * dist + Vector3.up * (0.4f + R() * R() * 5.5f));
                    }
                    // (Thick in the glades.)
                    foreach (var (centre, radius) in glades)
                        for (int k = 0; k < 26; k++)
                            at.Add(centre + Radial(R() * Mathf.PI * 2f) * (radius * Mathf.Sqrt(R())) + Vector3.up * (0.3f + R() * 2.6f));
                    cache.motes = MoteField(at, 53, 0.06f, 0.22f, 0.5f, 2.1f);
                }
                AddMotes(parent, "Fireflies", cache.motes, skin.fairyFirefly, 1.3f, layer);

                // A stag and a doe to each glade; in one of them (a far one, when there is one), the unicorn.
                var herds = new GameObject("ForestDeer") { layer = layer }.transform;
                herds.SetParent(parent, false);
                int unicornGlade = glades.Count > 4 ? 4 : 0;
                for (int g = 0; g < glades.Count; g++)
                {
                    var (centre, radius) = glades[g];
                    bool unicorn = g == unicornGlade;
                    var herd = new HorseGrazer[unicorn ? 1 : 2];
                    for (int k = 0; k < herd.Length; k++)
                    {
                        var animal = new GameObject(unicorn ? "Unicorn" : k == 0 ? "Stag" : "Doe").transform;
                        animal.SetParent(herds, false);
                        animal.localScale = Vector3.one * (unicorn ? 0.95f : k == 0 ? 0.8f : 0.68f);
                        var h = unicorn ? Creatures.BuildHorse(animal, skin.fairyUnicorn, skin.fairyPetal, layer, 3, false)
                                        : Creatures.BuildHorse(animal, skin.fairyDeer, skin.fairyDeerDark, layer, k == 0 ? 1 : 2, false);
                        h.centre = centre; h.frame = Quaternion.identity; h.round = true; h.half = Vector2.one * (radius - 2.9f);   // (inside the flowers round the edge)
                        h.walkSpeed = 0.8f;
                        h.Place(new Vector2((k * 2 - 1) * radius * 0.3f, ((g + k) % 2 * 2 - 1) * radius * 0.26f), g * 70f + k * 150f);
                        herd[k] = h;
                    }
                    foreach (var h in herd) h.herd = herd;
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildEnchantedWood(Transform parent, MazeLayout maze, Skin skin, List<(Vector3 centre, float radius)> glades)
        {
            var rng = new System.Random(4111);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, reach = ViewReach(maze);
            var space = new Spacing();
            foreach (var (centre, radius) in glades) space.Add(centre, radius);   // (the glades stay clear)

            var oaks = new[] { Frozen("FairyOak", r => SculptGreatOak(r, skin, 0)), Frozen("FairyOak", r => SculptGreatOak(r, skin, 1)) };
            var birches = new[] { Frozen("Birch", r => SculptBirch(r, skin, 0)), Frozen("Birch", r => SculptBirch(r, skin, 1)) };
            var toadstools = Frozen("FairyToadstools", r => SculptFairyToadstools(r, skin));
            var cottage = Frozen("MushroomCottage", r => SculptMushroomCottage(r, skin));
            var flowers = new[] { Frozen("Flowers", r => SculptFlowers(r, skin, 0)), Frozen("Flowers", r => SculptFlowers(r, skin, 1)) };
            var well = Frozen("WishingWell", r => SculptWishingWell(r, skin));
            var lantern = Frozen("FairyLantern", r => SculptFairyLantern(r, skin));

            // Stepping stones from the hedge to each glade near the maze, a fairy lantern beside them every few paces.
            for (int g = 0; g < Mathf.Min(4, glades.Count); g++)
            {
                var (centre, radius) = glades[g];
                var dir = centre.normalized;
                float d0 = half / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z)) + 1.2f, d1 = centre.magnitude - radius + 0.6f;
                var across = Vector3.Cross(Vector3.up, dir);
                int stones = Mathf.Max(2, Mathf.RoundToInt((d1 - d0) / 1.25f));
                for (int i = 0; i <= stones; i++)
                {
                    var at = dir * Mathf.Lerp(d0, d1, i / (float)stones) + across * (Mathf.Sin(i * 0.9f + g) * 0.45f);
                    Prop("SteppingStone", parent, LabBallLow, at + Vector3.up * 0.02f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(0.75f + R() * 0.3f, 0.14f, 0.6f + R() * 0.25f), skin.fairyStem, false);
                    space.Add(at, 0.9f);
                    if (i % 4 == 2)
                    {
                        var beside = at + across * (i % 8 == 2 ? 1.25f : -1.25f);
                        PlaceShape(lantern, parent, beside, Quaternion.LookRotation(at - beside), Vector3.one * (0.9f + R() * 0.2f));
                        space.Add(beside, 0.5f);
                    }
                }
            }

            // Each glade: a ring of toadstools round it, flowers inside the ring.
            foreach (var (centre, radius) in glades)
            {
                int ring = 8 + rng.Next(3);
                float turn = R() * Mathf.PI * 2f;
                for (int m = 0; m < ring; m++)
                    PlaceShape(toadstools, parent, centre + Radial(turn + (m + R() * 0.4f) / ring * Mathf.PI * 2f) * (radius - 0.4f + R() * 0.5f), Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.3f + R() * 0.3f));
                for (int m = 0; m < 6; m++)
                    PlaceShape(flowers[m % 2], parent, centre + Radial((m + R() * 0.6f) / 6f * Mathf.PI * 2f) * (radius - 1.15f + R() * 0.25f),   // (round the edge, just inside the toadstools: the deer graze the middle)
                         Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.7f + R() * 0.5f));
            }

            // Toadstool cottages, their doors toward the maze; and a wishing well.
            int cottages = Mathf.Clamp(3 + maze.size / 7, 3, 7);
            for (int k = 0; k < cottages; k++)
            {
                if (!space.OnRing(rng, half * 1.45f + 9f, Mathf.Min(reach - 6f, half * 1.45f + 34f), 3.6f, out var p, angle: (k + 0.3f + R() * 0.4f) / cottages * Mathf.PI * 2f, gap: 1f, square: half + 9f)) continue;
                var face = Quaternion.LookRotation(-p.normalized) * Quaternion.Euler(0f, (R() - 0.5f) * 50f, 0f);
                float s = 0.85f + R() * 0.3f;
                PlaceShape(cottage, parent, p, face, Vector3.one * s, true);
                PlaceShape(flowers[k % 2], parent, p + face * new Vector3(2.4f * s, 0f, 2.3f * s), face, Vector3.one);
                PlaceShape(flowers[(k + 1) % 2], parent, p + face * new Vector3(-2.3f * s, 0f, 2.5f * s), face, Vector3.one * 0.8f);
            }
            for (int k = 0; k < (maze.size > 13 ? 2 : 1); k++)
                if (space.OnRing(rng, half + 8f, half * 1.45f + 22f, 1.8f, out var p, gap: 1.2f, square: half + 7f))
                    PlaceShape(well, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one, true);

            // The great oaks, well spaced; then the firs of the maze, carrying on outside; then birches between.
            // (All far enough out that the camera, which can sit just outside a corner of the maze, is never inside one.)
            int oakCount = CountFor(half * 1.45f + 9f, reach, 0.05f, 6);
            for (int k = 0; k < oakCount; k++)
            {
                if (!space.OnRing(rng, half * 1.45f + 9f, reach, 3.4f, out var p, angle: (k + R() * 0.8f) / oakCount * Mathf.PI * 2f, gap: 0.8f, square: half + 11f)) continue;
                float s = 0.9f + R() * 0.45f;
                PlaceShape(oaks[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.92f + R() * 0.2f), s));
            }
            int firs = CountFor(half * 1.45f + 6f, reach, 0.8f, 48);
            for (int k = 0; k < firs; k++)
            {
                float height = Mathf.Lerp(10f, 17f, R()), radius = Mathf.Lerp(2.2f, 3.2f, R());
                if (!space.OnRing(rng, half * 1.45f + 6f, reach, radius * 0.8f, out var basePos, angle: (k + R() * 0.8f) / firs * Mathf.PI * 2f, gap: 0.2f, square: half + 8f)) continue;
                Fir(parent, basePos, height, radius, Hash(k + 501), skin, 1.2f, shadows: false);
            }
            int birchCount = CountFor(half * 1.45f + 6f, reach, 0.2f, 14);
            for (int k = 0; k < birchCount; k++)
            {
                if (!space.OnRing(rng, half * 1.45f + 6f, reach, 1.1f, out var p, gap: 0.3f, square: half + 8f)) continue;
                float s = 0.85f + R() * 0.4f;
                PlaceShape(birches[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.9f + R() * 0.3f), s));
            }

            // The forest floor, right up to the hedge: toadstools (small near the maze, giants further out), flowers, flowering shrubs.
            int clumps = CountFor(half + 2.5f, reach, 0.3f, 30);
            for (int k = 0; k < clumps; k++)
            {
                if (!space.OnRing(rng, half + 2.5f, reach, 1f, out var p, gap: 0.3f)) continue;
                float far = Mathf.InverseLerp(half * 1.45f + 4f, half * 1.45f + 14f, p.magnitude);
                PlaceShape(toadstools, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * Mathf.Lerp(0.3f + R() * 0.3f, 0.5f + R() * R() * 1.1f, far));
            }
            int flowerCount = CountFor(half + 2f, reach, 0.5f, 54);
            for (int k = 0; k < flowerCount; k++)
                if (space.OnRing(rng, half + 2f, reach, 0.6f, out var p, gap: 0.2f))
                    PlaceShape(flowers[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.6f + R() * 0.7f));
            int shrubs = CountFor(half + 2f, reach, 0.2f, 22);
            for (int k = 0; k < shrubs; k++)
            {
                float r = 0.5f + R() * 0.7f;
                if (!space.OnRing(rng, half + 2f, reach, r, out var p, gap: 0.3f)) continue;
                Prop("Shrub", parent, LabBall, p + Vector3.up * (r * 0.3f), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(r * 2f, r * 1.2f, r * 1.8f), skin.fairyHedge, shadows: false);
                int blooms = 2 + k % 3;
                for (int b = 0; b < blooms; b++)
                {
                    float a = (b / (float)blooms + R() * 0.2f) * Mathf.PI * 2f;
                    Prop("ShrubBloom", parent, LabBallLow, p + new Vector3(Mathf.Cos(a) * r * 0.55f, r * 0.75f, Mathf.Sin(a) * r * 0.5f), Quaternion.identity, Vector3.one * 0.18f, skin.fairyPetal, shadows: false);
                }
            }
        }

        /// <summary>
        /// A great old oak: a massive trunk on spreading roots under a wide round crown; a little
        /// door between the roots with a step and a glowing knob, lit windows up the trunk, shelf
        /// toadstools winding round it, and lanterns hanging in its boughs.
        /// </summary>
        static void SculptGreatOak(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "FairyOak" + variant);
            var rng = new System.Random(310 + variant * 41);
            float R() => (float)rng.NextDouble();
            Material bark = skin.fairyBark, glow = skin.fairyFirefly;
            float height = 8f + variant * 1.6f;
            var trunk = Sculpt.Curve(4, Vector3.zero, new Vector3(0.15f, height * 0.33f, 0.1f), new Vector3(-0.2f, height * 0.66f, -0.1f), new Vector3(0.1f, height, 0f));
            sk.Sweep(bark, trunk, new[] { Kr(0f, 1.75f), Kr(0.07f, 1.2f), Kr(0.35f, 0.95f), Kr(0.8f, 0.78f), Kr(1f, 0.6f) }, 12, Cap.Flat, Cap.Round, 0.55f, true, new Vector2(3f, 0.25f));
            for (int k = 0; k < 5; k++)
            {
                var dir = Radial((k + 0.5f + R() * 0.3f) / 5f * Mathf.PI * 2f);   // (none straight in front: the door is there)
                sk.Sweep(bark, new[] { dir * 1f + Vector3.up * 0.75f, dir * 2f + Vector3.up * 0.2f, dir * (2.9f + R() * 0.6f) + Vector3.down * 0.06f },
                    new[] { Kr(0f, 0.42f), Kr(0.5f, 0.25f), Kr(1f, 0.06f) }, 6, Cap.Flat, Cap.Round, 0.3f, true, new Vector2(1f, 0.3f));
            }
            // The door (facing +Z), its step and knob; two lit windows above it.
            sk.Box(skin.fairyCap, new Vector3(0f, 0.6f, 1.33f), new Vector3(0.56f, 0.95f, 0.14f), 0.05f);
            sk.Cyl(skin.fairyCap, new Vector3(0f, 1.07f, 1.26f), new Vector3(0f, 1.07f, 1.4f), 0.28f, 0.28f, 12);
            sk.Ball(skin.fairyCentre, new Vector3(0.17f, 0.6f, 1.42f), Vector3.one * 0.09f, null, 1f, 6, 4);
            sk.Ball(skin.fairyStem, new Vector3(0f, 0.04f, 1.75f), new Vector3(0.9f, 0.16f, 0.6f), null, 1f, 8, 4);
            foreach (var (x, y) in new[] { (-0.42f, 2.5f), (0.36f, 3.7f) })
            {
                sk.Ball(glow, new Vector3(x, y, 0.93f), new Vector3(0.36f, 0.44f, 0.2f), null, 1f, 8, 5);
                sk.Torus(skin.fairyStem, new Vector3(x, y, 0.98f), 0.2f, 0.04f, Quaternion.Euler(90f, 0f, 0f), 12, 4, -1f, 1.2f);
            }
            // Shelf toadstools winding up the trunk.
            for (int k = 0; k < 5; k++)
            {
                float a = 2.2f + k * 1.15f, y = 1.4f + k * 0.75f;
                var at = Radial(a) * 0.98f + Vector3.up * y;
                sk.Ball(skin.fairyCap, at, new Vector3(0.62f, 0.2f, 0.5f), Quaternion.LookRotation(Radial(a)), 1f, 8, 4, 0f, 90f);
            }
            // Boughs, each under a mound of leaves, a lantern or two hanging from it; then the crown.
            int boughs = 4;
            for (int k = 0; k < boughs; k++)
            {
                var dir = Radial((k + R() * 0.6f) / boughs * Mathf.PI * 2f);
                var from = trunk[Mathf.Clamp(Mathf.RoundToInt((0.6f + 0.1f * k) * (trunk.Length - 1)), 0, trunk.Length - 1)];
                float len = 3.4f + R() * 1.4f;
                var mid = from + dir * (len * 0.55f) + Vector3.up * (0.5f + R() * 0.5f);
                var end = from + dir * len + Vector3.up * (1.6f + R() * 1f);
                sk.Sweep(bark, new[] { from, mid, end }, new[] { Kr(0f, 0.42f), Kr(1f, 0.14f) }, 7, Cap.Flat, Cap.Round, 0.4f, true, new Vector2(1f, 0.3f));
                float c = 4.6f + R() * 1.4f;
                sk.Ball(k % 2 == 0 ? skin.fairyHedge : skin.fairyNeedlesDark, end + Vector3.up * 0.7f, new Vector3(c, c * 0.7f, c), Quaternion.Euler(0f, R() * 360f, 0f), 1f, 10, 7);
                for (int m = 0; m < 2; m++)
                {
                    var hang = Vector3.Lerp(mid, end, 0.3f + 0.5f * m) + new Vector3((R() - 0.5f) * 0.8f, -0.15f, (R() - 0.5f) * 0.8f);
                    float drop = 0.8f + R() * 1.2f;
                    sk.Cyl(bark, hang, hang + Vector3.down * drop, 0.014f, 0.01f, 4);
                    sk.Ball(glow, hang + Vector3.down * (drop + 0.1f), new Vector3(0.22f, 0.28f, 0.22f), null, 1f, 6, 4);
                }
            }
            var top = trunk[trunk.Length - 1];
            for (int k = 0; k < 4; k++)
            {
                float c = 5f + R() * 1.6f;
                sk.Ball(k % 2 == 0 ? skin.fairyNeedlesDark : skin.fairyHedge, top + new Vector3((R() - 0.5f) * 3.4f, 0.6f + R() * 1.4f, (R() - 0.5f) * 3.4f), new Vector3(c, c * 0.68f, c), Quaternion.Euler(0f, R() * 360f, 0f), 1f, 10, 7);
            }
            sk.Finish("FairyOak", false);
        }

        /// <summary>A birch: a slim, pale trunk that sways a little as it climbs, a few fine boughs and an airy crown of small leaf mounds.</summary>
        static void SculptBirch(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "Birch" + variant);
            var rng = new System.Random(77 + variant * 19);
            float R() => (float)rng.NextDouble();
            float height = 8f + variant * 1.4f;
            var trunk = Sculpt.Curve(6, Vector3.zero, new Vector3(0.22f, height * 0.35f, 0.1f), new Vector3(-0.18f, height * 0.7f, -0.1f), new Vector3(0.12f, height, 0.05f));
            Vector3 On(float u) => trunk[Mathf.Clamp(Mathf.RoundToInt(u * (trunk.Length - 1)), 0, trunk.Length - 1)];
            float Thick(float u) => u < 0.08f ? Mathf.Lerp(0.3f, 0.2f, u / 0.08f) : u < 0.6f ? Mathf.Lerp(0.2f, 0.13f, (u - 0.08f) / 0.52f) : Mathf.Lerp(0.13f, 0.05f, (u - 0.6f) / 0.4f);
            sk.Sweep(skin.fairyStem, trunk, new[] { Kr(0f, 0.3f), Kr(0.08f, 0.2f), Kr(0.6f, 0.13f), Kr(1f, 0.05f) }, 8, Cap.Flat, Cap.Round, 0.5f, true, new Vector2(1f, 0.4f));
            // The dark marks of a birch's bark, round the trunk here and there.
            for (int k = 0; k < 7; k++)
            {
                float u = 0.05f + k * 0.075f + R() * 0.03f;
                sk.Torus(skin.fairyBark, On(u), Thick(u) * 0.93f, 0.03f + R() * 0.02f, Quaternion.Euler((R() - 0.5f) * 16f, R() * 360f, (R() - 0.5f) * 16f), 10, 4);
            }
            // Fine boughs reaching up and out, a soft mound of leaves on each, and more at the top: an airy crown.
            for (int k = 0; k < 9; k++)
            {
                var dir = Radial(k * 2.4f + R() * 0.5f);
                float u = 0.42f + 0.06f * k;
                var from = On(u);
                float len = 1.5f + R() * 1.3f;
                var end = from + dir * len + Vector3.up * (0.8f + R() * 0.8f);
                sk.Sweep(skin.fairyStem, new[] { from, from + dir * (len * 0.5f) + Vector3.up * 0.2f, end }, new[] { Kr(0f, Thick(u) * 0.45f), Kr(1f, 0.025f) }, 5, Cap.Flat, Cap.Round, 0.4f, true);
                float c = 2.2f + R() * 1.1f;
                sk.Ball(k % 3 == 0 ? skin.fairyNeedlesDark : k % 3 == 1 ? skin.fairyHedge : skin.fairyNeedles, end + Vector3.up * 0.15f, new Vector3(c, c * 0.78f, c * 0.92f), Quaternion.Euler(0f, R() * 360f, 0f), 1f, 10, 6);
            }
            sk.Ball(skin.fairyNeedles, trunk[trunk.Length - 1] + Vector3.up * 0.4f, new Vector3(2.6f, 2.2f, 2.6f), null, 1f, 10, 6);
            sk.Finish("Birch", false);
        }

        /// <summary>Three spotted toadstools together (the tall one two metres and more): fat pale stems with a frill, domed caps in the dimension's colour dotted white.</summary>
        static void SculptFairyToadstools(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "FairyToadstools");
            var spots = new[] { (x: 0f, z: 0f, h: 2.1f, cap: 1.15f), (x: 1.15f, z: 0.4f, h: 1.25f, cap: 0.72f), (x: -0.7f, z: 0.8f, h: 0.7f, cap: 0.46f) };
            int n = 0;
            foreach (var s in spots)
            {
                var foot = new Vector3(s.x, 0f, s.z);
                var top = foot + new Vector3(0.14f * (n - 1), s.h, 0.09f * n);
                sk.Sweep(skin.fairyStem, new[] { foot, (foot + top) / 2f + new Vector3(0.06f, 0f, -0.05f), top }, new[] { Kr(0f, s.cap * 0.34f), Kr(0.25f, s.cap * 0.24f), Kr(1f, s.cap * 0.2f) },
                    7, Cap.Flat, Cap.Flat, 0.55f, true, new Vector2(1f, 0.5f));
                sk.Torus(skin.fairySpot, Vector3.Lerp(foot, top, 0.72f), s.cap * 0.26f, s.cap * 0.07f, null, 8, 3);                                      // the frill
                sk.Ball(skin.fairyCap, top - Vector3.up * 0.02f, new Vector3(s.cap * 2f, s.cap * 1.25f, s.cap * 2f), null, 1f, 12, 5, -4f, 90f);     // the cap
                sk.Ball(skin.fairySpot, top - Vector3.up * 0.03f, new Vector3(s.cap * 1.92f, s.cap * 0.3f, s.cap * 1.92f), null, 1f, 12, 2, -90f, 0f); // its underside
                for (int k = 0; k < 6; k++)
                {
                    float a = (k + 0.3f * n) / 6f * Mathf.PI * 2f, up = k % 2 == 0 ? 0.3f : 0.47f;
                    float ring = s.cap * Mathf.Sqrt(Mathf.Max(0f, 1f - (up / 0.625f) * (up / 0.625f))) * 0.97f;
                    sk.Ball(skin.fairySpot, top + new Vector3(Mathf.Cos(a) * ring, s.cap * up - 0.02f, Mathf.Sin(a) * ring), new Vector3(0.28f, 0.12f, 0.28f) * s.cap, null, 1f, 5, 3);
                }
                sk.Ball(skin.fairySpot, top + Vector3.up * (s.cap * 0.6f), new Vector3(0.3f, 0.1f, 0.3f) * s.cap, null, 1f, 5, 3);
                n++;
            }
            sk.Finish("FairyToadstools", false);
        }

        /// <summary>
        /// A toadstool cottage: a fat stem for its walls under a great spotted cap; a round-topped
        /// door with a step and a lamp beside it, round windows aglow with flowers beneath them, and
        /// a crooked chimney through the cap.
        /// </summary>
        static void SculptMushroomCottage(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "MushroomCottage");
            sk.Sweep(skin.fairyStem, new[] { Vector3.zero, new Vector3(0f, 1.6f, 0f), new Vector3(0f, 3.1f, 0f) }, new[] { Kr(0f, 1.8f), Kr(0.25f, 1.95f), Kr(0.7f, 1.6f), Kr(1f, 1.4f) },
                14, Cap.Flat, Cap.Flat, 0.4f, true, new Vector2(3f, 0.3f));
            var top = new Vector3(0f, 3.05f, 0f);
            sk.Ball(skin.fairyCap, top, new Vector3(6.6f, 3.9f, 6.6f), null, 1f, 18, 7, -6f, 90f);
            sk.Ball(skin.fairySpot, top - Vector3.up * 0.03f, new Vector3(6.4f, 0.9f, 6.4f), null, 1f, 18, 3, -90f, 0f);
            for (int k = 0; k < 11; k++)
            {
                float a = k * 2.4f, up = 0.25f + (k % 3) * 0.18f;                 // (0.25 to 0.61 of the cap's height)
                float ring = 3.3f * Mathf.Sqrt(Mathf.Max(0f, 1f - (up * 3.9f / 1.95f) * (up * 3.9f / 1.95f) * 0.25f)) * 0.98f;
                sk.Ball(skin.fairySpot, top + new Vector3(Mathf.Cos(a) * ring * (1f - up * 0.55f), 3.9f * 0.5f * up * 1.9f, Mathf.Sin(a) * ring * (1f - up * 0.55f)), new Vector3(0.7f, 0.3f, 0.7f) * (0.7f + (k % 4) * 0.12f), null, 1f, 7, 4);
            }
            // The door, facing +Z.
            sk.Box(skin.fairyBark, new Vector3(0f, 0.95f, 1.9f), new Vector3(0.95f, 1.75f, 0.16f), 0.07f);
            sk.Cyl(skin.fairyBark, new Vector3(0f, 1.82f, 1.82f), new Vector3(0f, 1.82f, 1.98f), 0.475f, 0.475f, 14);
            sk.Ball(skin.fairyCentre, new Vector3(0.3f, 0.98f, 2.01f), Vector3.one * 0.11f, null, 1f, 6, 4);
            sk.Ball(skin.fairySpot, new Vector3(0f, 0.05f, 2.35f), new Vector3(1.5f, 0.2f, 0.9f), null, 1f, 10, 4);
            sk.Cyl(skin.fairyBark, new Vector3(-0.85f, 2.2f, 1.8f), new Vector3(-0.85f, 2.2f, 2.15f), 0.03f, 0.03f, 4);
            sk.Ball(skin.fairyFirefly, new Vector3(-0.85f, 1.98f, 2.13f), new Vector3(0.22f, 0.3f, 0.22f), null, 1f, 6, 4);
            foreach (float s in new[] { -1f, 1f })
            {
                var turn = Quaternion.Euler(0f, s * 42f, 0f);
                var at = turn * new Vector3(0f, 1.75f, 1.72f);
                sk.Ball(skin.fairyFirefly, at, new Vector3(0.68f, 0.68f, 0.24f), turn, 1f, 10, 5);
                sk.Torus(skin.fairyBark, at + turn * new Vector3(0f, 0f, 0.07f), 0.36f, 0.06f, turn * Quaternion.Euler(90f, 0f, 0f), 14, 4);
                sk.Box(skin.fairyBark, at + turn * new Vector3(0f, -0.48f, 0.12f), new Vector3(0.8f, 0.14f, 0.24f), 0.03f, turn);                       // a window box
                for (int k = 0; k < 3; k++)
                    sk.Ball(skin.fairyPetal, at + turn * new Vector3((k - 1) * 0.26f, -0.3f, 0.16f), Vector3.one * 0.2f, null, 1f, 6, 4);
            }
            var flue = new[] { new Vector3(1.5f, 3.9f, -0.7f), new Vector3(1.68f, 5f, -0.72f), new Vector3(1.52f, 5.8f, -0.78f) };
            sk.Sweep(skin.fairyStem, flue, new[] { Kr(0f, 0.32f), Kr(1f, 0.25f) }, 8, Cap.Flat, Cap.Flat, 0.3f, true);
            sk.Torus(skin.fairyBark, flue[2], 0.27f, 0.07f, null, 10, 4);
            sk.Finish("MushroomCottage", true);
        }

        /// <summary>A clump of five tall flowers in the dimension's colour, with leaves at the foot: daisies (kind 0) or bells (kind 1).</summary>
        static void SculptFlowers(Transform root, Skin skin, int kind)
        {
            var sk = Sculpt.Begin(root, "FairyFlowers" + kind);
            var rng = new System.Random(190 + kind * 7);
            float R() => (float)rng.NextDouble();
            for (int f = 0; f < 5; f++)
            {
                var foot = Radial(f * 1.3f + R()) * (0.12f + R() * 0.42f);
                float h = 0.55f + R() * 0.6f;
                var head = foot + new Vector3((R() - 0.5f) * 0.25f, h, (R() - 0.5f) * 0.25f);
                sk.Sweep(skin.fairyLeaf, new[] { foot, (foot + head) / 2f + new Vector3(0.04f, 0f, 0.03f), head }, new[] { Kr(0f, 0.035f), Kr(1f, 0.022f) }, 3, Cap.Flat, Cap.Flat, 0.7f, true);
                for (int l = 0; l < 2; l++)
                {
                    var out2 = Radial(f * 1.3f + l * 2.6f + 0.8f);
                    sk.Ball(skin.fairyLeaf, foot + out2 * 0.17f + Vector3.up * 0.12f, new Vector3(0.14f, 0.05f, 0.4f), Quaternion.LookRotation(out2 + Vector3.up * 0.5f), 1f, 5, 3);
                }
                if (kind == 0)
                {
                    var tilt = Quaternion.Euler((R() - 0.5f) * 40f - 20f, R() * 360f, 0f);
                    for (int p = 0; p < 6; p++)
                    {
                        var spoke = tilt * Quaternion.Euler(0f, p * 60f, 0f);
                        sk.Ball(skin.fairyPetal, head + spoke * new Vector3(0f, 0f, 0.15f), new Vector3(0.115f, 0.035f, 0.24f), spoke, 1f, 5, 3);
                    }
                    sk.Ball(skin.fairyCentre, head + tilt * Vector3.up * 0.02f, new Vector3(0.14f, 0.08f, 0.14f), tilt, 1f, 5, 3);
                }
                else
                {
                    sk.Ball(skin.fairyPetal, head + Vector3.up * 0.1f, new Vector3(0.24f, 0.32f, 0.24f), null, 1f, 7, 4);
                    sk.Ball(skin.fairyCentre, head + Vector3.up * 0.25f, Vector3.one * 0.09f, null, 1f, 5, 3);
                }
            }
            sk.Finish("FairyFlowers", false);
        }

        /// <summary>A wishing well: a ring of stone, glowing water in it, two posts under a little toadstool roof, a bucket on its rope.</summary>
        static void SculptWishingWell(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WishingWell");
            for (int k = 0; k < 3; k++) sk.Torus(skin.fairyStem, new Vector3(0f, 0.18f + k * 0.3f, 0f), 1f, 0.2f, null, 16, 6);
            sk.Ball(skin.fairyFirefly, new Vector3(0f, 0.6f, 0f), new Vector3(1.75f, 0.12f, 1.75f), null, 1f, 14, 3);
            foreach (float s in new[] { -1f, 1f })
                sk.Cyl(skin.fairyBark, new Vector3(s * 1.05f, 0.7f, 0f), new Vector3(s * 1.05f, 2.6f, 0f), 0.09f, 0.08f, 6);
            sk.Cyl(skin.fairyBark, new Vector3(-1.2f, 2.15f, 0f), new Vector3(1.2f, 2.15f, 0f), 0.06f, 0.06f, 6);
            sk.Ball(skin.fairyCap, new Vector3(0f, 2.55f, 0f), new Vector3(3f, 1.5f, 2.2f), null, 1f, 14, 5, -4f, 90f);
            sk.Ball(skin.fairySpot, new Vector3(0f, 2.53f, 0f), new Vector3(2.9f, 0.3f, 2.1f), null, 1f, 14, 3, -90f, 0f);
            sk.Cyl(skin.fairyBark, new Vector3(0.25f, 2.15f, 0f), new Vector3(0.25f, 1.55f, 0f), 0.014f, 0.014f, 4);
            sk.Cyl(skin.fairyBark, new Vector3(0.25f, 1.25f, 0f), new Vector3(0.25f, 1.55f, 0f), 0.15f, 0.19f, 8);
            sk.Finish("WishingWell", true);
        }

        /// <summary>A fairy lantern: a wooden crook that curls over at the top, a glowing bud hanging from it under a petal cap.</summary>
        static void SculptFairyLantern(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "FairyLantern");
            var crook = Sculpt.Curve(5, Vector3.zero, new Vector3(-0.08f, 1.1f, 0f), new Vector3(0.04f, 2.05f, 0f), new Vector3(0.36f, 2.5f, 0f), new Vector3(0.72f, 2.3f, 0f), new Vector3(0.7f, 2.08f, 0f));
            sk.Sweep(skin.fairyBark, crook, new[] { Kr(0f, 0.11f), Kr(0.5f, 0.075f), Kr(1f, 0.035f) }, 7, Cap.Flat, Cap.Round, 0.3f, true);
            sk.Cyl(skin.fairyBark, new Vector3(0.7f, 2.1f, 0f), new Vector3(0.7f, 1.9f, 0f), 0.018f, 0.018f, 4);
            sk.Ball(skin.fairyPetal, new Vector3(0.7f, 1.84f, 0f), new Vector3(0.5f, 0.3f, 0.5f), null, 1f, 10, 4, 0f, 90f);
            sk.Ball(skin.fairyFirefly, new Vector3(0.7f, 1.68f, 0f), new Vector3(0.34f, 0.46f, 0.34f), null, 1f, 8, 5);
            // (A leaf or two curling off the crook.)
            sk.Ball(skin.fairyLeaf, new Vector3(-0.14f, 1.35f, 0f), new Vector3(0.3f, 0.07f, 0.16f), Quaternion.Euler(0f, 0f, 35f), 1f, 6, 4);
            sk.Ball(skin.fairyLeaf, new Vector3(0.16f, 1.75f, 0.03f), new Vector3(0.28f, 0.07f, 0.15f), Quaternion.Euler(0f, 20f, -40f), 1f, 6, 4);
            sk.Finish("FairyLantern", false);
        }
    }
}
