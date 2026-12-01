using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // ---------------- The Labyrinth: Crete round it, at dusk ----------------
    //
    // The labyrinth lies under King Minos's palace, and the island lies all about it. North of
    // the maze the palace of Knossos climbs in tiers: flat roofs edged with horns of consecration,
    // porticoes of downward-tapering columns in the dimension's colour, bull-leaping frescoes
    // along its walls, a great stair between two fires, stone bulls on guard. South a paved road
    // runs down to the harbour: ship sheds on the beach, a quay, a mole with a beacon fire at its
    // end and galleys moored to it; out on the wine-dark sea more galleys pass under sail (one
    // with a black sail: Theseus's), dolphins leap, gulls wheel, and the sun sets over the water
    // with a path of glitter under it. East are the sacred bulls in their paddock (one of them
    // white), a vineyard, and a peak sanctuary on a rocky hill with its altar fire and its double
    // axes; west is the town: flat-roofed houses round a square with a well. Olive groves and
    // cypresses fill the rest, fireflies drift among them, the hills roll away to mountains with
    // snow on Ida, and high overhead Daedalus and Icarus circle on their wings.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): everything fixed is sculpted and combined once
    // per maze size and shared by every dimension; the bulls, ships, dolphins, gulls and fliers
    // are each dimension's own.
    public static partial class MazeGeometry
    {
        /// <summary>The waterline: the sea is everything south of z = -LabShore.</summary>
        static float LabShore(MazeLayout maze) => PerimeterRing(maze) + 16f;
        static Vector3 LabPalaceAt(MazeLayout maze) => new Vector3(0f, 0f, PerimeterRing(maze) + 15f);
        static Vector3 LabPaddockAt(MazeLayout maze) => new Vector3(PerimeterRing(maze) + 13f, 0f, 4f);
        static readonly Vector2 LabPaddockHalf = new Vector2(8.5f, 6.5f);
        static Vector3 LabVineyardAt(MazeLayout maze) => new Vector3(PerimeterRing(maze) + 13f, 0f, -15f);
        static Vector3 LabTownAt(MazeLayout maze) => new Vector3(-(PerimeterRing(maze) + 17f), 0f, 2f);
        static Vector3 LabOrchardAt(MazeLayout maze) => new Vector3(-(PerimeterRing(maze) + 18f), 0f, PerimeterRing(maze) * 0.6f + 15f);
        static Vector3 LabHillAt(MazeLayout maze) => new Vector3(PerimeterRing(maze) + 34f, 0f, PerimeterRing(maze) + 6f);
        static Quaternion LabHillFacing(MazeLayout maze) => Quaternion.LookRotation(-LabHillAt(maze).normalized);
        const float LabHillHeight = 9f;
        static readonly Vector3 LabSunAt = new Vector3(250f, 78f, -260f);
        /// <summary>The harbour's mole: how far east of the road it stands, and how far out to sea it runs.</summary>
        const float LabMoleX = 13.4f, LabMoleOut = 25f;
        static Vector3 LabDolphinsAt(MazeLayout maze) => new Vector3(-21f, 0f, -(LabShore(maze) + 13f));

        /// <summary>The lanes the galleys sail: two loops off the harbour, one inside the other, clear of the mole.</summary>
        static Vector3[] LabSeaLane(MazeLayout maze, bool outer)
        {
            float wide = Mathf.Clamp(ViewReach(maze) * 0.7f, 40f, 75f) + (outer ? 16f : 0f), deep = outer ? 28f : 12f;
            var pts = PathLoop.RoundedRect(wide, deep, deep * 0.9f, 0f, 8);
            var centre = new Vector3(0f, 0f, -(LabShore(maze) + 62f));   // (the outer lane passes 34 m off the shore: 8 m beyond the mole's end; the lanes are 16 m apart)
            for (int i = 0; i < pts.Length; i++) pts[i] += centre;
            return pts;
        }

        /// <summary>The braziers standing on the ground (where, and how big): by the palace's stair, in the town's square, at the four roads off the terrace.</summary>
        static List<(Vector3 at, float size)> LabBraziers(MazeLayout maze)
        {
            float terrace = maze.HalfExtent + 5f;
            var palace = LabPalaceAt(maze); var town = LabTownAt(maze); var paddock = LabPaddockAt(maze);
            var list = new List<(Vector3, float)>
            {
                (palace + new Vector3(-6.5f, 0f, -16.3f), 1.2f), (palace + new Vector3(6.5f, 0f, -16.3f), 1.2f),
                (town + new Vector3(2.8f, 0f, 2.6f), 0.8f),
            };
            foreach (float e in new[] { -1f, 1f })
            {
                list.Add((new Vector3(e * 3.4f, 0f, terrace + 1.6f), 0.6f));
                list.Add((new Vector3(e * 3.4f, 0f, -(terrace + 1.6f)), 0.6f));
                list.Add((new Vector3(terrace + 1.6f, 0f, paddock.z + e * 3.4f), 0.6f));
                list.Add((new Vector3(-(terrace + 1.6f), 0f, town.z + e * 3.4f), 0.6f));
            }
            return list;
        }

        /// <summary>The two fires that burn up high: the beacon at the end of the mole, and the altar on the sanctuary hill.</summary>
        static Vector3[] LabHighFires(MazeLayout maze) => new[]
        {
            new Vector3(LabMoleX, 4.55f, -(LabShore(maze) + LabMoleOut - 1.7f)),
            LabHillAt(maze) + LabHillFacing(maze) * new Vector3(0f, LabHillHeight + 0.95f, 2.2f),
        };

        /// <summary>The island (shared), and this dimension's own bulls, ships, dolphins, gulls, fliers, fireflies and sea glitter.</summary>
        public static void AddLabyrinthOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "LabyrinthCrete";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildCrete(temp, maze, skin));
                float ring = PerimeterRing(maze), reach = ViewReach(maze), shore = LabShore(maze);
                var rng = new System.Random(maze.size * 23 + 5);
                float R() => (float)rng.NextDouble();

                // Sparks rising from every fire, and fireflies adrift over the groves.
                if (cache.motes == null)
                {
                    var at = new List<Vector3>();
                    foreach (var (fire, size) in LabBraziers(maze))
                        for (int k = 0; k < 22; k++) at.Add(fire + new Vector3((R() - 0.5f) * size, size * 1.6f + R() * 4f * size, (R() - 0.5f) * size));
                    foreach (var fire in LabHighFires(maze))
                        for (int k = 0; k < 40; k++) at.Add(fire + new Vector3((R() - 0.5f) * 1.4f, 0.5f + R() * 6f, (R() - 0.5f) * 1.4f));
                    int count = CountFor(ring, reach + 6f, 0.3f, 60, 700);
                    for (int k = 0; k < count; k++)
                    {
                        var p = Radial(R() * Mathf.PI * 2f) * Mathf.Lerp(ring, reach + 6f, Mathf.Sqrt(R()));
                        if (p.z < -(shore - 8f)) continue;   // (not over the sea)
                        at.Add(p + Vector3.up * (0.4f + R() * R() * 3.5f));
                    }
                    cache.motes = MoteField(at, 41, 0.05f, 0.15f, 0.3f, 1.4f);
                }
                AddMotes(parent, "Fireflies", cache.motes, skin.hauntFlame, 0.6f, layer);
                // The setting sun on the sea: a path of glitter toward it, and stray glints all over the water.
                if (cache.motes2 == null)
                {
                    var at = new List<Vector3>();
                    var toSun = new Vector3(LabSunAt.x, 0f, LabSunAt.z).normalized; var across = new Vector3(-toSun.z, 0f, toSun.x);
                    for (int k = 0; k < 520; k++)
                    {
                        float d = Mathf.Lerp(shore * 1.2f, 340f, R());
                        var p = toSun * d + across * ((R() - 0.5f) * 2f * (4f + d * 0.06f));
                        if (p.z < -(shore + 3f)) at.Add(p + Vector3.up * 0.04f);
                    }
                    for (int k = 0; k < 260; k++)
                        at.Add(new Vector3((R() - 0.5f) * 2f * (reach + 60f), 0.04f, -(shore + 3f + R() * R() * 170f)));
                    cache.motes2 = MoteField(at, 67, 0.12f, 0.55f, 0.02f, 0.22f);
                }
                AddMotes(parent, "SeaGlitter", cache.motes2, skin.hauntFlame, 0.75f, layer);

                var life = new GameObject("CreteLife") { layer = layer }.transform;
                life.SetParent(parent, false);
                Transform Mover(string name, float scale = 1f)
                {
                    var t = new GameObject(name) { layer = layer }.transform;
                    t.SetParent(life, false);
                    t.localScale = Vector3.one * scale;
                    return t;
                }

                // The sacred bulls in their paddock: three red, and the white bull with gilded horns.
                var herd = new HorseGrazer[4];
                for (int k = 0; k < 4; k++)
                {
                    var bull = Mover("Bull", k == 0 ? 1.08f : 0.92f + k * 0.03f);
                    var g = Creatures.BuildHorse(bull, k == 0 ? skin.hydroWhite : skin.labHide, skin.arenaDark, layer, 4, true, k == 0 ? skin.labGold : skin.labBone);
                    g.centre = LabPaddockAt(maze); g.frame = Quaternion.identity; g.half = LabPaddockHalf - new Vector2(2.9f, 2.3f);   // (clear of the walls, the trough and the hay)
                    g.Place(new Vector2((k % 2 * 2 - 1) * 3f + R(), (k / 2 * 2 - 1) * 2.2f + R()), R() * 360f);
                    herd[k] = g;
                }
                foreach (var g in herd) g.herd = herd;

                // Galleys under sail: Theseus's on the inner lane, its sail black; two of Minos's fleet on the outer, the other way round.
                var sails = new[] { skin.labDark, skin.labThread, skin.labSail };
                for (int k = 0; k < 3; k++)
                {
                    var ship = Mover("Galley", k == 0 ? 1f : 1.08f);
                    SculptLabGalley(ship, skin, sails[k], true);
                    LayerAll(ship, layer);
                    var run = ship.gameObject.AddComponent<PathLoop>();
                    run.points = LabSeaLane(maze, k > 0);
                    run.speed = k == 0 ? 3f : -2.4f; run.offset = k == 2 ? 215f : 30f + k * 25f;
                    run.bob = 0.12f; run.bobSpeed = 1.1f + k * 0.15f; run.roll = 2.5f; run.heel = run.speed > 0f ? -4f : 4f;
                    // (Under sail and oar, not racing: a gentle wake.)
                    var wake = ship.gameObject.AddComponent<WakeTrail>();
                    wake.stern = 5.2f; wake.width = 1.1f; wake.spread = 1.8f; wake.seconds = 5f; wake.strength = 0.5f;
                }
                // Dolphins leaping off the western jetty.
                for (int k = 0; k < 3; k++)
                {
                    var dolphin = Mover("Dolphin", 0.9f + k * 0.1f);
                    SculptHydroDolphin(dolphin, skin);
                    LayerAll(dolphin, layer);
                    var leap = dolphin.gameObject.AddComponent<OrbitDrift>();
                    leap.centre = LabDolphinsAt(maze) + Vector3.down * 0.55f;
                    leap.radius = 4.2f; leap.speed = 3f / leap.radius;
                    leap.phase = k == 0 ? 0f : k == 1 ? 2.6f : 4.9f; leap.bob = 1.25f; leap.bobSpeed = 2f;
                    leap.faceTravel = true; leap.pitch = true;
                }
                // Gulls wheeling over the harbour.
                for (int k = 0; k < 6; k++)
                {
                    var gull = Mover("Gull", 1.5f + R() * 0.5f);
                    SculptHydroGull(gull, skin, k);
                    LayerAll(gull, layer);
                    var wheel = gull.gameObject.AddComponent<OrbitDrift>();
                    // (Over the water only, and above the galleys' mastheads and the beacon's flame.)
                    wheel.centre = new Vector3((R() - 0.5f) * 70f, 11.5f + R() * 9f, -(shore + 12f + R() * 34f));
                    wheel.radius = 6f + R() * 7f;
                    wheel.speed = (k % 2 == 0 ? 1f : -1f) * (4.5f + R() * 2f) / wheel.radius;
                    wheel.phase = R() * 6.28f; wheel.bob = 1.2f; wheel.bobSpeed = 0.3f + R() * 0.2f;
                    wheel.faceTravel = true; wheel.bank = wheel.speed > 0f ? 16f : -16f;
                    wheel.keepClear = true; wheel.size = 1.6f;   // (over the scenery and the other gulls, never through them)
                }
                // Daedalus and Icarus circling high over the labyrinth they escaped: the father steady, the boy higher, ahead, and all over the sky.
                for (int k = 0; k < 2; k++)
                {
                    var flier = Mover(k == 0 ? "Daedalus" : "Icarus", k == 0 ? 1.8f : 1.55f);
                    var flap = SculptLabFlier(flier, skin, k == 1);
                    LayerAll(flier, layer);
                    flap.speed = k == 0 ? 2f : 2.7f; flap.phase = k * 1.7f; flap.angle = k == 0 ? 11f : 15f;
                    var fly = flier.gameObject.AddComponent<OrbitDrift>();
                    fly.centre = new Vector3(0f, k == 0 ? 30f : 39f, 0f);
                    fly.radius = ring + (k == 0 ? 6f : 13f); fly.speed = 6.5f / fly.radius;
                    fly.phase = k == 0 ? 0f : 0.3f; fly.bob = k == 0 ? 1.2f : 3.2f; fly.bobSpeed = k == 0 ? 0.4f : 0.55f;
                    fly.faceTravel = true; fly.bank = 10f;
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        /// <summary>Take a rectangle of ground (in small circles, like <see cref="Reserve"/>).</summary>
        static void ReserveBox(Spacing space, Vector3 centre, float halfX, float halfZ)
        {
            for (float x = -halfX; x <= halfX + 0.01f; x += 5f)
            for (float z = -halfZ; z <= halfZ + 0.01f; z += 5f)
                space.Add(centre + new Vector3(Mathf.Min(x, halfX), 0f, Mathf.Min(z, halfZ)), 3.6f);
        }

        static void BuildCrete(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(1700);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, terrace = half + 5f, ring = PerimeterRing(maze), reach = ViewReach(maze), shore = LabShore(maze);
            var palaceAt = LabPalaceAt(maze); var townAt = LabTownAt(maze); var paddockAt = LabPaddockAt(maze); var vineyardAt = LabVineyardAt(maze);
            var hillAt = LabHillAt(maze); var orchardAt = LabOrchardAt(maze);
            var space = new Spacing();

            // ---- The land and the sea ----
            const float far = 850f;
            WorldUVSlab("FarLand", parent, new Vector3(0f, -0.3f, 0f), new Vector3(far * 2f, 0.2f, far * 2f), skin.labHill, 36f);
            WorldUVSlab("Sea", parent, new Vector3(0f, -0.06f, -(shore + far) / 2f), new Vector3(far * 2f, 0.1f, far - shore), skin.labSea, 3f);
            WorldUVSlab("Beach", parent, new Vector3(0f, -0.04f, -(shore - 3f)), new Vector3(far * 2f, 0.1f, 8f), skin.labSand, 9f);
            Prop("Surf", parent, PrimitiveType.Cube, new Vector3(0f, -0.03f, -(shore + 1.15f)), Quaternion.identity, new Vector3(far * 2f, 0.1f, 0.5f), skin.hydroFoam, false);

            // The four paved ways off the terrace: north to the palace's stair, south to the quay, east to the paddock gate, west to the town.
            float stairFoot = palaceAt.z - 15.6f, quay = shore - 7f, gate = paddockAt.x - LabPaddockHalf.x - 0.6f, square = -(townAt.x + 5f);
            WorldUVSlab("RoadNorth", parent, new Vector3(0f, -0.03f, (terrace + stairFoot) / 2f), new Vector3(4.4f, 0.1f, stairFoot - terrace + 0.4f), skin.labFloor, 3f);
            WorldUVSlab("RoadSouth", parent, new Vector3(0f, -0.03f, -(terrace + quay) / 2f), new Vector3(4.4f, 0.1f, quay - terrace + 0.4f), skin.labFloor, 3f);
            WorldUVSlab("RoadEast", parent, new Vector3((terrace + gate) / 2f, -0.03f, paddockAt.z), new Vector3(gate - terrace + 0.4f, 0.1f, 4.4f), skin.labFloor, 3f);
            WorldUVSlab("RoadWest", parent, new Vector3(-(terrace + square) / 2f, -0.03f, townAt.z), new Vector3(square - terrace + 0.4f, 0.1f, 4.4f), skin.labFloor, 3f);
            WorldUVSlab("Quay", parent, new Vector3(0f, -0.02f, -(shore - 3.4f)), new Vector3(36f, 0.1f, 7.6f), skin.labFloor, 3f);
            WorldUVSlab("Square", parent, new Vector3(townAt.x, -0.03f, townAt.z), new Vector3(11f, 0.1f, 11f), skin.labFloor, 3f);
            ReserveBar(space, new Vector3(0f, 0f, terrace), new Vector3(0f, 0f, stairFoot), 3.2f);
            ReserveBar(space, new Vector3(0f, 0f, -terrace), new Vector3(0f, 0f, -shore), 3.2f);
            ReserveBar(space, new Vector3(terrace, 0f, paddockAt.z), new Vector3(gate, 0f, paddockAt.z), 3.2f);
            ReserveBar(space, new Vector3(-terrace, 0f, townAt.z), new Vector3(-square, 0f, townAt.z), 3.2f);

            // A brazier either side of each way where it leaves the terrace, two great ones by the palace's stair, one in the town's square.
            var brazier = Frozen("LabGreatBrazier", r => SculptLabGreatBrazier(r, skin));
            foreach (var (at, size) in LabBraziers(maze))
            {
                PlaceShape(brazier, parent, at, Quaternion.Euler(0f, at.x * 37f, 0f), Vector3.one * size, true);
                Fire(parent, at + Vector3.up * (1.42f * size), 0.8f * size, 1.9f * size, skin);
                space.Add(at, 0.9f * size);
            }
            foreach (var fire in LabHighFires(maze)) Fire(parent, fire, 1.5f, 3.2f, skin);

            // ---- North: the palace ----
            PlaceShape(Frozen("LabPalace", r => SculptLabPalace(r, skin)), parent, palaceAt, Quaternion.Euler(0f, 180f, 0f), Vector3.one, true);
            ReserveBox(space, palaceAt + new Vector3(0f, 0f, -1f), 33f, 17f);
            var statue = Frozen("LabStoneBull", r => SculptLabStoneBull(r, skin));
            foreach (float e in new[] { -1f, 1f })
                PlaceShape(statue, parent, palaceAt + new Vector3(e * 10.5f, 0f, -14.2f), Quaternion.Euler(0f, 180f + e * 14f, 0f), Vector3.one * 1.25f, true);

            // ---- South: the harbour ----
            PlaceShape(Frozen("LabHarbour", r => SculptLabHarbour(r, skin)), parent, new Vector3(0f, 0f, -shore), Quaternion.identity, Vector3.one, true);
            ReserveBox(space, new Vector3(-29.4f, 0f, -(shore - 9f)), 10f, 6f);
            var moored = Frozen("LabGalleyMoored", r => SculptLabGalley(r, skin, skin.labSail, false));
            PlaceShape(moored, parent, new Vector3(LabMoleX + 3.5f, 0f, -(shore + 9f)), Quaternion.Euler(0f, 180f, -2f), Vector3.one, true);
            PlaceShape(moored, parent, new Vector3(LabMoleX - 3.5f, 0f, -(shore + 16f)), Quaternion.Euler(0f, 0f, 2f), Vector3.one * 0.94f, true);
            var skiff = Frozen("LabSkiff", r => SculptLabSkiff(r, skin));
            for (int k = 0; k < 4; k++)
                PlaceShape(skiff, parent, new Vector3(k < 3 ? 23f + k * 5.2f : -15.6f, 0.12f, -(shore - 1.6f - (k % 2) * 1.3f)), Quaternion.Euler(0f, 160f + k * 23f, k % 2 == 0 ? 9f : -7f), Vector3.one * (0.9f + k * 0.06f), true);

            // ---- East: the bulls' paddock, the vineyard, and the sanctuary on its hill ----
            PlaceShape(Frozen("LabPaddock", r => SculptLabPaddock(r, skin)), parent, paddockAt, Quaternion.identity, Vector3.one, true);
            ReserveBox(space, paddockAt, LabPaddockHalf.x + 1.5f, LabPaddockHalf.y + 1.5f);
            PlaceShape(Frozen("LabVineyard", r => SculptLabVineyard(r, skin)), parent, vineyardAt, Quaternion.identity, Vector3.one, true);
            ReserveBox(space, vineyardAt, 9.5f, 7.5f);
            PlaceShape(Frozen("LabSanctuary", r => SculptLabSanctuary(r, skin)), parent, hillAt, LabHillFacing(maze), Vector3.one, true);
            Reserve(space, hillAt, 19f);
            ReserveBar(space, hillAt, hillAt + LabHillFacing(maze) * Vector3.forward * 22f, 3f);

            // ---- West: the town round its square, and an olive orchard north of it ----
            var houses = new[] { Frozen("LabHouse", r => SculptLabHouse(r, skin, 0)), Frozen("LabHouse", r => SculptLabHouse(r, skin, 1)), Frozen("LabHouse", r => SculptLabHouse(r, skin, 2)) };
            var plots = new (float angle, float dist, int kind)[]
            {
                (55f, 9f, 0), (122f, 9.2f, 1), (182f, 9.6f, 0), (240f, 9f, 1), (305f, 9.4f, 0),
                (82f, 16.4f, 2), (150f, 16.8f, 1), (208f, 17f, 2), (268f, 16.2f, 0), (330f, 15.6f, 1), (30f, 15.8f, 0),
            };
            foreach (var (angle, dist, kind) in plots)
            {
                var p = townAt + Radial(angle * Mathf.Deg2Rad) * dist;
                PlaceShape(houses[kind], parent, p, Quaternion.LookRotation(townAt - p) * Quaternion.Euler(0f, (R() - 0.5f) * 14f, 0f), Vector3.one * (0.92f + R() * 0.18f), true);
            }
            PlaceShape(Frozen("LabWell", r => SculptLabWell(r, skin)), parent, townAt + new Vector3(-1.6f, 0f, -1.2f), Quaternion.Euler(0f, 25f, 0f), Vector3.one, true);
            Reserve(space, townAt, 21.5f);

            var olives = new[] { Frozen("LabOlive", r => SculptLabOlive(r, skin, 0)), Frozen("LabOlive", r => SculptLabOlive(r, skin, 1)), Frozen("LabOlive", r => SculptLabOlive(r, skin, 2)) };
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
            {
                var p = orchardAt + new Vector3((col - 1.5f) * 5.6f + (R() - 0.5f) * 0.8f, 0f, (row - 1.5f) * 5.6f + (R() - 0.5f) * 0.8f);
                PlaceShape(olives[(row + col * 2) % 3], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.95f + R() * 0.3f), true);
            }
            ReserveBox(space, orchardAt, 12f, 12f);
            PlaceShape(olives[0], parent, townAt + new Vector3(2.4f, 0f, -2.8f), Quaternion.Euler(0f, 70f, 0f), Vector3.one * 1.2f, true);   // the square's old olive

            // ---- Everywhere else: fields, cypresses, olives, boulders, scrub and poppies (none on the beach or in the sea) ----
            bool Ashore(Vector3 p) => p.z > -(shore - 9.5f);
            // A patchwork of fields between the set pieces: stubble with stooks standing in it, furrowed earth, green pasture.
            // (Laid flat on the ground wherever a rectangle is clear of everything built; trees may stand in them.)
            {
                var fields = new List<(Vector3 at, float hx, float hz)>();
                int want = CountFor(ring, reach, 0.045f, 6, 30);
                for (int tries = 0; tries < want * 14 && fields.Count < want; tries++)
                {
                    var at = Radial(R() * Mathf.PI * 2f) * Mathf.Lerp(ring + 8f, reach + 4f, R());
                    float hx = 7f + R() * 7f, hz = 5f + R() * 5f;
                    if (R() < 0.5f) (hx, hz) = (hz, hx);
                    bool clear = at.z - hz > -(shore - 10f) && Mathf.Max(Mathf.Abs(at.x) - hx, Mathf.Abs(at.z) - hz) > ring + 1f;
                    for (int i = -1; i <= 1 && clear; i++)
                    for (int j = -1; j <= 1 && clear; j++)
                        clear = space.IsClear(at + new Vector3(i * hx, 0f, j * hz), 2.5f, 0f);
                    foreach (var f in fields)
                        if (Mathf.Abs(f.at.x - at.x) < f.hx + hx + 2.5f && Mathf.Abs(f.at.z - at.z) < f.hz + hz + 2.5f) clear = false;
                    if (!clear) continue;
                    int crop = fields.Count % 3;
                    fields.Add((at, hx, hz));
                    WorldUVSlab("Field", parent, new Vector3(at.x, -0.07f, at.z), new Vector3(hx * 2f, 0.1f, hz * 2f), crop == 0 ? skin.labSand : crop == 1 ? skin.labBark : skin.labOlive, crop == 0 ? 9f : crop == 1 ? 4f : 6f);
                    if (crop != 0) continue;
                    for (float x = -hx + 2f; x <= hx - 2f; x += 3.6f)
                    for (float z = -hz + 2f; z <= hz - 2f; z += 3.6f)
                    {
                        var stook = at + new Vector3(x + (R() - 0.5f), 0f, z + (R() - 0.5f));
                        Prop("Stook", parent, Cone, stook, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(0.42f, 1.1f, 0.42f), skin.labSand, false);
                        space.Add(stook, 0.6f);
                    }
                }
            }
            var cypresses = new[] { Frozen("LabCypress", r => SculptLabCypress(r, skin, 0)), Frozen("LabCypress", r => SculptLabCypress(r, skin, 1)) };
            // (Cypresses lining the ways, where they are far enough from the maze to stand tall.)
            for (float d = ring + 1f; d < shore - 10f; d += 6f)
                foreach (float e in new[] { -1f, 1f })
                {
                    var p = new Vector3(e * 4.6f, 0f, -d);
                    PlaceShape(cypresses[0], parent, p, Quaternion.Euler(0f, d * 40f, 0f), Vector3.one * 1.05f, true);
                    space.Add(p, 1.1f);
                }
            float tall = ring - 1f;
            int cypressCount = CountFor(tall, reach + 8f, 0.3f, 30, 320);
            for (int k = 0; k < cypressCount; k++)
            {
                float s = 0.8f + R() * 0.55f;
                if (!space.OnRing(rng, tall, reach + 8f, 1.1f * s, out var p, gap: 0.6f, square: tall) || !Ashore(p)) continue;
                PlaceShape(cypresses[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.9f + R() * 0.3f), s), true);
            }
            int oliveCount = CountFor(tall, reach + 8f, 0.58f, 50, 480);
            for (int k = 0; k < oliveCount; k++)
            {
                float s = 0.85f + R() * 0.5f;
                if (!space.OnRing(rng, tall, reach + 8f, 2.3f * s, out var p, gap: 0.5f, square: tall) || !Ashore(p)) continue;
                PlaceShape(olives[k % 3], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s, true);
            }
            int boulders = CountFor(terrace + 2f, reach + 8f, 0.16f, 14, 200);
            for (int k = 0; k < boulders; k++)
            {
                float s = 0.5f + R() * 1.1f;
                if (!space.OnRing(rng, terrace + 3f, reach + 8f, 0.9f * s, out var p, gap: 0.3f, square: terrace + 2f)) continue;
                Prop("Boulder", parent, LabBall, p + Vector3.up * (0.22f * s), Quaternion.Euler(R() * 30f, R() * 360f, R() * 30f), new Vector3(1.6f, 0.9f, 1.3f) * s, skin.labStone);
            }
            int scrub = CountFor(terrace + 2f, reach + 8f, 0.5f, 30, 420);
            for (int k = 0; k < scrub; k++)
            {
                float s = 0.5f + R() * 0.7f;
                if (!space.OnRing(rng, terrace + 2f, reach + 8f, 0.5f * s, out var p, gap: 0.2f, square: terrace + 1.5f) || !Ashore(p)) continue;
                Prop("Scrub", parent, LabBallLow, p + Vector3.up * (0.12f * s), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(1.1f, 0.55f, 0.9f) * s, k % 3 == 0 ? skin.labCypress : skin.labOlive, false);
            }
            // Close round the terrace, where nothing may stand tall: olive saplings, wayside shrines, runs of dry-stone wall, jars left out.
            {
                float inner = terrace + 2.5f, outer = tall - 1.5f;
                var shrine = Frozen("LabWayShrine", r => SculptLabWayShrine(r, skin));
                var wallRun = Frozen("LabWallRun", r => SculptLabWallRun(r, skin));
                int saplings = CountForYard(inner, outer, 1.1f, 12, 90);
                for (int k = 0; k < saplings; k++)
                    if (space.InYard(rng, inner, outer, 1.4f, out var p, gap: 0.6f) && Ashore(p))
                        PlaceShape(olives[k % 3], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.42f + R() * 0.12f), true);
                int runs = CountForYard(inner, outer, 0.3f, 6, 30);
                for (int k = 0; k < runs; k++)
                    if (space.InYard(rng, inner, outer, 2.6f, out var p, gap: 0.6f) && Ashore(p))
                        PlaceShape(wallRun, parent, p, Quaternion.Euler(0f, (Mathf.Abs(p.x) > Mathf.Abs(p.z) ? 0f : 90f) + (R() - 0.5f) * 24f, 0f), Vector3.one, true);
                int shrines = CountForYard(inner, outer, 0.1f, 4, 14);
                for (int k = 0; k < shrines; k++)
                    if (space.InYard(rng, inner, outer, 1.1f, out var p, gap: 1f) && Ashore(p))
                        PlaceShape(shrine, parent, p, Quaternion.LookRotation(-new Vector3(p.x, 0f, p.z)), Vector3.one, true);
            }
            // Drifts of poppies.
            int drifts = CountFor(terrace + 2f, reach, 0.16f, 14, 170);
            for (int k = 0; k < drifts; k++)
            {
                if (!space.OnRing(rng, terrace + 2f, reach, 1.3f, out var p, gap: 0.2f, square: terrace + 1.5f) || !Ashore(p)) continue;
                for (int b = 0; b < 7; b++)
                    Prop("Poppy", parent, LabBallLow, p + new Vector3((R() - 0.5f) * 2.4f, 0.14f + R() * 0.1f, (R() - 0.5f) * 2.4f), Quaternion.identity, new Vector3(0.2f, 0.09f, 0.2f), skin.labThread, false);
            }

            // ---- The horizon: rolling hills, mountains with snow on Ida behind the palace; islands out to sea; the setting sun ----
            for (int k = 0; k < 11; k++)
            {
                var p = Radial((k + R() * 0.6f) / 11f * Mathf.PI * 2f) * (reach + 34f + R() * 36f);
                if (p.z < -(shore - 34f)) continue;
                Prop("Hill", parent, PrimitiveType.Sphere, p + Vector3.down * 2f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(60f + R() * 40f, 12f + R() * 11f, 46f + R() * 30f), skin.labHill, false);
            }
            var peaks = new[] { Frozen("LabPeak", r => SculptLabPeak(r, skin, 0)), Frozen("LabPeak", r => SculptLabPeak(r, skin, 1)), Frozen("LabPeak", r => SculptLabPeak(r, skin, 2)) };
            for (int k = 0; k < 20; k++)
            {
                float angle = (k + R() * 0.6f) / 20f * Mathf.PI * 2f;
                if (Mathf.Sin(angle) < -0.3f) continue;   // (open to the sea in the south)
                float dist = reach + 62f + R() * 46f, height = 30f + R() * 34f, radius = 20f + R() * 15f;
                PlaceShape(peaks[k % 3], parent, Radial(angle) * dist + Vector3.down * 2f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(radius * 2f, height, radius * 1.7f));
            }
            PlaceShape(peaks[0], parent, new Vector3(-22f, -2f, reach + 105f), Quaternion.Euler(0f, 200f, 0f), new Vector3(120f, 84f, 86f));   // Mount Ida
            for (int k = 0; k < 5; k++)
            {
                var p = new Vector3((k - 2f) * (reach * 0.55f) + (R() - 0.5f) * 30f, -1.4f, -(shore + 118f + R() * 60f));
                Prop("Islet", parent, PrimitiveType.Sphere, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(18f + R() * 18f, 7f + R() * 6f, 12f + R() * 9f), k % 2 == 0 ? skin.labHill : skin.labStone, false);
            }
            Prop("FarIsland", parent, PrimitiveType.Sphere, new Vector3(-80f, -3f, -(shore + 240f)), Quaternion.Euler(0f, 12f, 0f), new Vector3(200f, 30f, 70f), skin.labMountain, false);
            Prop("Sun", parent, PrimitiveType.Sphere, LabSunAt, Quaternion.identity, Vector3.one * 46f, skin.labSun, false);
            Prop("SunGlow", parent, PrimitiveType.Sphere, LabSunAt, Quaternion.identity, Vector3.one * 150f, skin.labSunHalo, false);
        }

        // ---------------- Pieces the buildings share ----------------

        /// <summary>A Minoan column standing at "foot": a stone base, a shaft in the dimension's colour that widens toward the top, a black cushion capital and abacus.</summary>
        static void LabColumn(Sculpt sk, Skin skin, Vector3 foot, float height, float s = 1f)
        {
            sk.Cyl(skin.labStone, foot, foot + Vector3.up * (0.14f * s), 0.36f * s, 0.36f * s, 8);
            sk.Cyl(skin.labColor, foot + Vector3.up * (0.14f * s), foot + Vector3.up * (height - 0.42f * s), 0.2f * s, 0.29f * s, 8);
            sk.Ball(skin.arenaDark, foot + Vector3.up * (height - 0.31f * s), new Vector3(0.84f, 0.3f, 0.84f) * s, null, 1f, 8, 4);
            sk.Box(skin.arenaDark, foot + Vector3.up * (height - 0.09f * s), new Vector3(0.8f, 0.18f, 0.8f) * s, 0f);
        }

        /// <summary>Horns of consecration: a block with two horns curving up and out of it (the sacred sign of the bull), "size" metres across.</summary>
        static void LabHorns(Sculpt sk, Material mat, Vector3 c, float size, Quaternion? turn = null)
        {
            var rot = turn ?? Quaternion.identity;
            sk.Box(mat, c + Vector3.up * (0.1f * size), new Vector3(1.1f, 0.2f, 0.34f) * size, 0f, rot);
            foreach (float e in new[] { -1f, 1f })
                sk.Sweep(mat, new[] { c + rot * new Vector3(e * 0.14f, 0.14f, 0f) * size, c + rot * new Vector3(e * 0.44f, 0.38f, 0f) * size, c + rot * new Vector3(e * 0.5f, 0.98f, 0f) * size },
                    new[] { Ke(0f, 0.2f * size, 0.15f * size), Ke(0.5f, 0.15f * size, 0.13f * size), Ke(1f, 0.03f * size, 0.03f * size) }, 6, Cap.Flat, Cap.Round, 10f, true);
        }

        /// <summary>A Greek-key frieze from a to b (its middle line), h tall, on a wall facing "outN": laid in lengths, so the keys keep their shape.</summary>
        static void LabFrieze(Sculpt sk, Skin skin, Vector3 a, Vector3 b, float h, Vector3 outN)
        {
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / (h * 5f)));
            var q = Quaternion.LookRotation(outN);
            for (int i = 0; i < n; i++)
                sk.Box(skin.labMeander, Vector3.Lerp(a, b, (i + 0.5f) / n) + outN * 0.02f, new Vector3(len / n, h, 0.05f), 0f, q);
        }

        /// <summary>A window on a wall facing "outN": a frame in the dimension's colour round a dark opening (or one lit from inside).</summary>
        static void LabWindow(Sculpt sk, Skin skin, Vector3 c, Vector3 outN, bool lit, float w = 0.7f, float h = 0.9f)
        {
            var q = Quaternion.LookRotation(outN);
            sk.Box(skin.labColor, c + outN * 0.02f, new Vector3(w + 0.28f, h + 0.28f, 0.05f), 0f, q);
            sk.Box(lit ? skin.hauntFlame : skin.arenaDark, c + outN * 0.04f, new Vector3(w, h, 0.05f), 0f, q);
        }

        /// <summary>A pithos (a great storage jar) standing at "foot", s tall.</summary>
        static void LabPithos(Sculpt sk, Skin skin, Vector3 foot, float s)
        {
            sk.Ball(skin.arenaClay, foot + Vector3.up * (0.5f * s), new Vector3(0.74f, 1f, 0.74f) * s, null, 1f, 8, 5);
            sk.Cyl(skin.arenaClay, foot + Vector3.up * (0.92f * s), foot + Vector3.up * (1.04f * s), 0.2f * s, 0.27f * s, 8);
            sk.Cyl(skin.arenaDark, foot + Vector3.up * (0.6f * s), foot + Vector3.up * (0.66f * s), 0.375f * s, 0.37f * s, 8);
        }

        // ---------------- The palace ----------------

        /// <summary>
        /// The palace of Knossos (its front toward +Z; sixty metres across): a stone platform and
        /// a great stair; a long ground storey behind a portico of fourteen columns, frescoes and
        /// doorways along its wall, the great door lit from within; two wings reaching forward;
        /// a second storey with a loggia; a third with a three-part shrine before it; horns of
        /// consecration along every roof, and a great gilded pair on top.
        /// </summary>
        static void SculptLabPalace(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabPalace");
            Material plaster = skin.labWall, stone = skin.labStone, dark = skin.arenaDark, paint = skin.labColor, lit = skin.hauntFlame;
            // A storey standing on "foot" (the middle of its floor): plastered walls, a dado in the dimension's colour with a dark
            // line over it, a key frieze along the front under a stone cornice.
            void Storey(Vector3 foot, float w, float h, float d)
            {
                sk.Box(plaster, foot + Vector3.up * (h / 2f), new Vector3(w, h, d), 0f, null, 2, 1f / 3f);
                sk.Box(paint, foot + Vector3.up * 0.45f, new Vector3(w + 0.06f, 0.9f, d + 0.06f), 0f);
                sk.Box(dark, foot + Vector3.up * 0.94f, new Vector3(w + 0.08f, 0.08f, d + 0.08f), 0f);
                sk.Box(stone, foot + Vector3.up * (h + 0.12f), new Vector3(w + 0.5f, 0.28f, d + 0.5f), 0f, null, 2, 0.3f);
                LabFrieze(sk, skin, foot + new Vector3(-w / 2f, h - 0.32f, d / 2f), foot + new Vector3(w / 2f, h - 0.32f, d / 2f), 0.4f, Vector3.forward);
            }
            void HornRow(Vector3 a, Vector3 b, int n, float size)
            {
                for (int i = 0; i < n; i++) LabHorns(sk, stone, Vector3.Lerp(a, b, (i + 0.5f) / n), size);
            }
            void Door(Vector3 foot, float w, float h, bool glow)
            {
                sk.Box(paint, foot + new Vector3(0f, h / 2f + 0.1f, 0.02f), new Vector3(w + 0.5f, h + 0.2f, 0.06f), 0f);
                sk.Box(glow ? lit : dark, foot + new Vector3(0f, h / 2f, 0.05f), new Vector3(w, h, 0.06f), 0f);
            }

            // The platform and the great stair.
            const float p = 1.2f;
            sk.Box(stone, new Vector3(0f, p / 2f, -1f), new Vector3(63f, p, 26f), 0f, null, 2, 0.3f);
            for (int i = 0; i < 5; i++)
                sk.Box(stone, new Vector3(0f, (p - i * 0.24f) / 2f, 12.3f + i * 0.6f), new Vector3(9f, p - i * 0.24f, 0.62f), 0f, null, 2, 0.3f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(stone, new Vector3(e * 5f, 0.9f, 13.5f), new Vector3(1f, 1.8f, 3.2f), 0f, null, 2, 0.3f);   // the stair's cheek walls
                LabHorns(sk, stone, new Vector3(e * 5f, 1.8f, 13.5f), 0.8f, Quaternion.Euler(0f, 90f, 0f));
                for (int k = 0; k < 3; k++) LabPithos(sk, skin, new Vector3(e * (8f + k * 1.5f), p, 10.8f), 1.3f + (k % 2) * 0.2f);
            }

            // The ground storey, its portico, and what lines its wall.
            Storey(new Vector3(0f, p, -3f), 42f, 4.4f, 16f);
            for (int i = 0; i < 14; i++) LabColumn(sk, skin, new Vector3(-19.5f + i * 3f, p, 8.4f), 4f);
            sk.Box(stone, new Vector3(0f, p + 4.2f, 7f), new Vector3(41.4f, 0.42f, 4.4f), 0f, null, 2, 0.3f);
            HornRow(new Vector3(-20f, p + 4.4f, 8.8f), new Vector3(20f, p + 4.4f, 8.8f), 13, 0.85f);
            Door(new Vector3(0f, p, 5f), 2.6f, 3.3f, true);
            foreach (float e in new[] { -1f, 1f })
            {
                Door(new Vector3(e * 10.5f, p, 5f), 1.5f, 2.7f, false);
                Door(new Vector3(e * 19f, p, 5f), 1.3f, 2.6f, e > 0f);
                foreach (float x in new[] { 5.6f, 15f })
                    sk.Box(skin.labFresco, new Vector3(e * x, p + 2.3f, 5.05f), new Vector3(4.4f, 2.2f, 0.06f), 0f);
            }

            // The wings, reaching forward either side of the court, each with an upper room.
            foreach (float e in new[] { -1f, 1f })
            {
                Storey(new Vector3(e * 26f, p, 2f), 10f, 3.8f, 18f);
                Door(new Vector3(e * 26f, p, 11f), 1.6f, 2.7f, e < 0f);
                foreach (float x in new[] { -3f, 3f }) LabWindow(sk, skin, new Vector3(e * 26f + x, p + 2.2f, 11f), Vector3.forward, x * e > 0f);
                LabWindow(sk, skin, new Vector3(e * 21f, p + 2.2f, 10.1f), Vector3.left * e, e > 0f);   // (the wing's wall on the court, beyond the portico)
                HornRow(new Vector3(e * 26f - 4.4f, p + 4.06f, 10.8f), new Vector3(e * 26f + 4.4f, p + 4.06f, 10.8f), 3, 0.8f);
                Storey(new Vector3(e * 26.6f, p + 4.06f, -1.5f), 7f, 3f, 8.4f);
                LabWindow(sk, skin, new Vector3(e * 26.6f, p + 5.8f, 2.7f), Vector3.forward, true);
                LabHorns(sk, stone, new Vector3(e * 26.6f, p + 7.3f, 2.5f), 0.9f);
            }

            // The second storey: a loggia of seven columns before it, lit windows either side.
            float second = p + 4.54f;
            Storey(new Vector3(0f, second, -4.5f), 30f, 3.8f, 11f);
            for (int i = 0; i < 7; i++) LabColumn(sk, skin, new Vector3(-9f + i * 3f, second, 3.4f), 3.5f, 0.9f);
            sk.Box(stone, new Vector3(0f, second + 3.66f, 2.3f), new Vector3(20.4f, 0.36f, 3.2f), 0f, null, 2, 0.3f);
            HornRow(new Vector3(-10f, second + 3.84f, 3.6f), new Vector3(10f, second + 3.84f, 3.6f), 7, 0.75f);
            Door(new Vector3(0f, second, 1f), 1.8f, 2.8f, true);
            for (int i = 0; i < 4; i++)
            foreach (float e in new[] { -1f, 1f })
                LabWindow(sk, skin, new Vector3(e * (4f + i * 3f), second + 2.1f, 1f), Vector3.forward, (i + (e > 0f ? 1 : 0)) % 3 != 0);

            // The third storey, and the three-part shrine before it; the great gilded horns on its roof.
            float third = second + 3.94f;
            Storey(new Vector3(0f, third, -5.5f), 13f, 3.4f, 8f);
            sk.Box(plaster, new Vector3(0f, third + 2.2f, -0.7f), new Vector3(3.2f, 4.4f, 1.5f), 0f, null, 2, 1f / 3f);
            sk.Box(paint, new Vector3(0f, third + 4.3f, -0.7f), new Vector3(3.4f, 0.3f, 1.7f), 0f);
            LabColumn(sk, skin, new Vector3(0f, third, 0.3f), 4f, 0.8f);
            LabHorns(sk, stone, new Vector3(0f, third + 4.45f, -0.7f), 1.3f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(plaster, new Vector3(e * 2.9f, third + 1.6f, -0.7f), new Vector3(2.6f, 3.2f, 1.5f), 0f, null, 2, 1f / 3f);
                sk.Box(paint, new Vector3(e * 2.9f, third + 3.1f, -0.7f), new Vector3(2.8f, 0.3f, 1.7f), 0f);
                LabColumn(sk, skin, new Vector3(e * 2.9f, third, 0.3f), 2.9f, 0.7f);
                LabHorns(sk, stone, new Vector3(e * 2.9f, third + 3.25f, -0.7f), 1f);
                LabWindow(sk, skin, new Vector3(e * 5.4f, third + 1.9f, -1.5f), Vector3.forward, true);
            }
            LabHorns(sk, skin.labGold, new Vector3(0f, third + 3.68f, -5.5f), 3.4f);
            HornRow(new Vector3(-14.5f, second + 4.08f, 0.8f), new Vector3(-10.6f, second + 4.08f, 0.8f), 2, 0.75f);
            HornRow(new Vector3(10.6f, second + 4.08f, 0.8f), new Vector3(14.5f, second + 4.08f, 0.8f), 2, 0.75f);
            sk.Finish("LabPalace", true);
        }

        /// <summary>A stone bull on a plinth (facing +Z), head lowered to charge, its horns gilded: the guardians at the palace's stair.</summary>
        static void SculptLabStoneBull(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabStoneBull");
            Material stone = skin.labStone;
            sk.Box(stone, new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.9f, 3.2f), 0f, null, 2, 0.3f);
            sk.Sweep(stone, Sculpt.Curve(3, new Vector3(0f, 1.95f, -1.15f), new Vector3(0f, 2.02f, -0.3f), new Vector3(0f, 2.12f, 0.55f), new Vector3(0f, 1.92f, 1.2f), new Vector3(0f, 1.5f, 1.62f)),
                new[] { Ke(0f, 0.2f, 0.22f), Ke(0.14f, 0.4f, 0.44f), Ke(0.42f, 0.42f, 0.46f), Ke(0.64f, 0.44f, 0.54f), Ke(0.8f, 0.3f, 0.36f), Ke(0.93f, 0.2f, 0.22f), Ke(1f, 0.13f, 0.12f) },
                9, Cap.Round, Cap.Round, 0.3f, true, default, Vector3.right);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Cyl(stone, new Vector3(e * 0.26f, 1.8f, 0.62f), new Vector3(e * 0.28f, 0.9f, 0.9f), 0.17f, 0.11f, 6);
                sk.Cyl(stone, new Vector3(e * 0.26f, 1.8f, -0.9f), new Vector3(e * 0.28f, 0.9f, -1.1f), 0.19f, 0.11f, 6);
                sk.Sweep(skin.labGold, new[] { new Vector3(e * 0.14f, 1.78f, 1.36f), new Vector3(e * 0.42f, 1.86f, 1.46f), new Vector3(e * 0.5f, 2.22f, 1.74f) },
                    new[] { Kr(0f, 0.07f), Kr(0.5f, 0.055f), Kr(1f, 0.012f) }, 6, Cap.Flat, Cap.Round, 10f, true);
            }
            sk.Cyl(stone, new Vector3(0f, 2.05f, -1.2f), new Vector3(0f, 1.2f, -1.42f), 0.045f, 0.06f, 5);
            sk.Finish("LabStoneBull", true);
        }

        /// <summary>A great bronze brazier on three legs, its bowl a metre and a half up (the fire is laid on it where it stands).</summary>
        static void SculptLabGreatBrazier(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabGreatBrazier");
            for (int k = 0; k < 3; k++)
            {
                var d = Radial(k * Mathf.PI * 2f / 3f + 0.4f);
                sk.Cyl(skin.arenaBronze, d * 0.5f, d * 0.2f + Vector3.up * 1.2f, 0.05f, 0.04f, 5);
            }
            sk.Torus(skin.arenaBronze, new Vector3(0f, 0.55f, 0f), 0.34f, 0.025f, null, 10, 4);
            sk.Ball(skin.arenaBronze, new Vector3(0f, 1.3f, 0f), new Vector3(1.1f, 0.5f, 1.1f), null, 1f, 10, 5);
            sk.Cyl(skin.arenaDark, new Vector3(0f, 1.4f, 0f), new Vector3(0f, 1.47f, 0f), 0.46f, 0.42f, 10);
            sk.Finish("LabGreatBrazier", true);
        }

        // ---------------- The town ----------------

        /// <summary>
        /// A town house (its door toward +Z): flat-roofed blocks of plaster on a stone footing, a
        /// timber band and the ends of the roof beams under each parapet, small windows framed in
        /// the dimension's colour (some lit). 0: two storeys, the upper set back from a roof
        /// terrace with an awning. 1: three storeys, a tower house. 2: a long workshop with a
        /// porch on three columns, storage jars along its front and a potter's kiln beside it.
        /// </summary>
        static void SculptLabHouse(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "LabHouse" + variant);
            Material plaster = skin.labWall, timber = skin.labBark, dark = skin.arenaDark, stone = skin.labStone;
            void Block(Vector3 foot, float w, float h, float d)
            {
                sk.Box(plaster, foot + Vector3.up * (h / 2f), new Vector3(w, h, d), 0f, null, 2, 1f / 3f);
                sk.Box(stone, foot + Vector3.up * 0.2f, new Vector3(w + 0.12f, 0.4f, d + 0.12f), 0f, null, 2, 0.3f);
                sk.Box(timber, foot + Vector3.up * (h - 0.24f), new Vector3(w + 0.1f, 0.16f, d + 0.1f), 0f);
                sk.Box(plaster, foot + Vector3.up * (h + 0.13f), new Vector3(w + 0.18f, 0.3f, d + 0.18f), 0f, null, 2, 1f / 3f);
                int beams = Mathf.Max(2, Mathf.RoundToInt(w / 0.85f));
                for (int i = 0; i < beams; i++)
                    sk.Box(timber, foot + new Vector3(-w / 2f + (i + 0.5f) * w / beams, h - 0.46f, d / 2f + 0.07f), new Vector3(0.16f, 0.16f, 0.22f), 0f);
            }
            void Door(Vector3 foot)
            {
                sk.Box(timber, foot + new Vector3(0f, 1.1f, 0.02f), new Vector3(1.34f, 2.2f, 0.07f), 0f);
                sk.Box(dark, foot + new Vector3(0f, 1f, 0.05f), new Vector3(0.96f, 2f, 0.06f), 0f);
            }
            if (variant == 0)
            {
                Block(Vector3.zero, 5.6f, 3.1f, 5f);
                Block(new Vector3(-0.9f, 3.1f, -0.7f), 3.6f, 2.6f, 3.4f);
                Door(new Vector3(1.3f, 0f, 2.5f));
                LabWindow(sk, skin, new Vector3(-1.4f, 1.9f, 2.5f), Vector3.forward, false);
                LabWindow(sk, skin, new Vector3(-0.9f, 4.6f, 1f), Vector3.forward, true);
                LabWindow(sk, skin, new Vector3(2.8f, 1.9f, -0.6f), Vector3.right, true);
                LabWindow(sk, skin, new Vector3(-2.8f, 1.9f, 0.4f), Vector3.left, false);
                // The awning over the roof terrace.
                foreach (float z in new[] { 0.4f, 2.1f }) sk.Cyl(timber, new Vector3(2.4f, 3.3f, z), new Vector3(2.4f, 5.1f, z), 0.045f, 0.045f, 4);
                sk.Box(skin.labColor, new Vector3(1.65f, 5.2f, 1.25f), new Vector3(1.9f, 0.05f, 2.1f), 0f, Quaternion.Euler(0f, 0f, 8f));
                LabPithos(sk, skin, new Vector3(2.3f, 0f, 2.95f), 0.95f);
            }
            else if (variant == 1)
            {
                Block(Vector3.zero, 4.6f, 3f, 4.6f);
                Block(new Vector3(0f, 3f, 0f), 4.2f, 2.8f, 4.2f);
                Block(new Vector3(0.5f, 5.8f, -0.5f), 2.8f, 2.3f, 2.8f);
                Door(new Vector3(-0.9f, 0f, 2.3f));
                LabWindow(sk, skin, new Vector3(1.1f, 1.9f, 2.3f), Vector3.forward, true);
                foreach (float x in new[] { -1f, 1f }) LabWindow(sk, skin, new Vector3(x, 4.5f, 2.1f), Vector3.forward, x > 0f);
                LabWindow(sk, skin, new Vector3(0.5f, 7f, 0.9f), Vector3.forward, true);
                LabWindow(sk, skin, new Vector3(2.1f, 4.5f, 0f), Vector3.right, false);
                LabWindow(sk, skin, new Vector3(-2.1f, 4.5f, 0f), Vector3.left, true);
                LabHorns(sk, stone, new Vector3(0.5f, 8.38f, -0.5f), 0.7f);
            }
            else
            {
                Block(Vector3.zero, 8f, 2.9f, 4.6f);
                Door(new Vector3(0f, 0f, 2.3f));
                foreach (float x in new[] { -2.6f, 2.6f }) LabWindow(sk, skin, new Vector3(x, 1.8f, 2.3f), Vector3.forward, x > 0f);
                foreach (float x in new[] { -2.8f, 0f, 2.8f }) LabColumn(sk, skin, new Vector3(x, 0f, 3.9f), 2.55f, 0.7f);
                sk.Box(stone, new Vector3(0f, 2.66f, 3.2f), new Vector3(7.2f, 0.22f, 2.2f), 0f, null, 2, 0.3f);
                for (int k = 0; k < 4; k++) LabPithos(sk, skin, new Vector3(-3.3f + k * 0.85f, 0f, 2.85f), 0.9f + (k % 2) * 0.15f);
                // The kiln: a clay dome with a glowing mouth and a stub of chimney.
                sk.Ball(skin.arenaClay, new Vector3(5.7f, 0.7f, 0.6f), new Vector3(2.3f, 2.6f, 2.3f), null, 1f, 10, 6);
                sk.Box(skin.hauntFlame, new Vector3(5.7f, 0.5f, 1.72f), new Vector3(0.6f, 0.5f, 0.1f), 0f);
                sk.Cyl(skin.arenaClay, new Vector3(5.7f, 1.8f, 0.6f), new Vector3(5.7f, 2.5f, 0.6f), 0.3f, 0.24f, 7);
            }
            sk.Finish("LabHouse", true);
        }

        /// <summary>The town's well: a round stone kerb, two posts and a beam, a bucket on its rope.</summary>
        static void SculptLabWell(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabWell");
            sk.Cyl(skin.labStone, Vector3.zero, new Vector3(0f, 0.8f, 0f), 0.95f, 0.9f, 10);
            sk.Cyl(skin.arenaDark, new Vector3(0f, 0.78f, 0f), new Vector3(0f, 0.82f, 0f), 0.68f, 0.68f, 10);
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.labBark, new Vector3(e * 0.82f, 0f, 0f), new Vector3(e * 0.82f, 2.3f, 0f), 0.07f, 0.06f, 5);
            sk.Cyl(skin.labBark, new Vector3(-1f, 2.2f, 0f), new Vector3(1f, 2.2f, 0f), 0.07f, 0.07f, 5);
            sk.Cyl(skin.labBone, new Vector3(0.1f, 2.2f, 0f), new Vector3(0.1f, 1.2f, 0f), 0.015f, 0.015f, 3);
            sk.Cyl(skin.labBark, new Vector3(0.1f, 0.95f, 0f), new Vector3(0.1f, 1.25f, 0f), 0.14f, 0.17f, 7);
            sk.Finish("LabWell", true);
        }

        // ---------------- The paddock, the vineyard, the sanctuary ----------------

        /// <summary>The bulls' paddock (17 by 13 m, its gate in the west wall): dry-stone walls, gateposts crowned with horns, a stone trough and a heap of hay.</summary>
        static void SculptLabPaddock(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabPaddock");
            float hx = LabPaddockHalf.x, hz = LabPaddockHalf.y;
            void Wall(Vector3 a, Vector3 b)
            {
                float len = Vector3.Distance(a, b);
                sk.Box(skin.labOuter, (a + b) / 2f + Vector3.up * 0.5f, new Vector3(len + 0.5f, 1f, 0.55f), 0f, Quaternion.LookRotation(Vector3.Cross(Vector3.up, (b - a).normalized)), 2, 0.25f);
                int stones = Mathf.RoundToInt(len / 1.1f);
                for (int i = 0; i < stones; i++)
                    sk.Ball(skin.labStone, Vector3.Lerp(a, b, (i + 0.5f) / stones) + Vector3.up * 1.02f, new Vector3(0.62f, 0.3f + (i % 3) * 0.06f, 0.9f + (i % 2) * 0.16f), Quaternion.LookRotation((b - a).normalized), 0.8f, 5, 3);
            }
            Wall(new Vector3(-hx, 0f, hz), new Vector3(hx, 0f, hz));
            Wall(new Vector3(-hx, 0f, -hz), new Vector3(hx, 0f, -hz));
            Wall(new Vector3(hx, 0f, -hz), new Vector3(hx, 0f, hz));
            Wall(new Vector3(-hx, 0f, -hz), new Vector3(-hx, 0f, -1.9f));
            Wall(new Vector3(-hx, 0f, 1.9f), new Vector3(-hx, 0f, hz));
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.labStone, new Vector3(-hx, 0.9f, e * 1.9f), new Vector3(0.8f, 1.8f, 0.8f), 0f, null, 2, 0.3f);
                LabHorns(sk, skin.labStone, new Vector3(-hx, 1.8f, e * 1.9f), 0.8f, Quaternion.Euler(0f, 90f, 0f));
            }
            // (The gate: two bars between the posts, drawn half across.)
            foreach (float y in new[] { 0.55f, 1.05f }) sk.Cyl(skin.labBark, new Vector3(-hx, y, -1.6f), new Vector3(-hx + 0.3f, y, 0.9f), 0.05f, 0.05f, 5);
            // (The trough against the east wall and the hay in a corner: the bulls' ground stops short of both.)
            sk.Box(skin.labStone, new Vector3(hx - 0.9f, 0.3f, hz - 2.6f), new Vector3(0.9f, 0.6f, 2.6f), 0f, null, 2, 0.3f);
            sk.Box(skin.labSea, new Vector3(hx - 0.9f, 0.57f, hz - 2.6f), new Vector3(0.62f, 0.06f, 2.3f), 0f);
            sk.Ball(skin.labSand, new Vector3(hx - 1.3f, 0.28f, -hz + 1.3f), new Vector3(1.9f, 1f, 1.7f), null, 1f, 8, 4);
            sk.Finish("LabPaddock", true);
        }

        /// <summary>A wayside shrine (facing +Z), waist high: a stone block painted with a band in the dimension's colour, horns of consecration on it, an offering jar before it.</summary>
        static void SculptLabWayShrine(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabWayShrine");
            sk.Box(skin.labStone, new Vector3(0f, 0.15f, 0f), new Vector3(1.5f, 0.3f, 1.1f), 0f, null, 2, 0.3f);
            sk.Box(skin.labWall, new Vector3(0f, 0.7f, 0f), new Vector3(1.1f, 0.8f, 0.7f), 0f, null, 2, 1f / 3f);
            sk.Box(skin.labColor, new Vector3(0f, 0.6f, 0f), new Vector3(1.14f, 0.3f, 0.74f), 0f);
            LabHorns(sk, skin.labStone, new Vector3(0f, 1.1f, 0f), 0.85f);
            LabPithos(sk, skin, new Vector3(0.36f, 0.3f, 0.46f), 0.5f);
            sk.Finish("LabWayShrine", true);
        }

        /// <summary>A run of dry-stone wall, five metres long and knee high, a gap fallen out of one end.</summary>
        static void SculptLabWallRun(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabWallRun");
            sk.Box(skin.labOuter, new Vector3(-0.4f, 0.3f, 0f), new Vector3(4.2f, 0.6f, 0.5f), 0f, null, 2, 0.25f);
            for (int i = 0; i < 6; i++)
                sk.Ball(skin.labStone, new Vector3(-2.3f + i * 0.78f, 0.62f, 0f), new Vector3(0.8f + (i % 2) * 0.14f, 0.28f + (i % 3) * 0.05f, 0.6f), null, 0.8f, 5, 3);
            foreach (var (x, z, s) in new[] { (2.1f, 0.1f, 0.5f), (2.5f, -0.35f, 0.36f), (1.9f, 0.5f, 0.3f) })
                sk.Ball(skin.labStone, new Vector3(x, s * 0.3f, z), new Vector3(s * 1.3f, s * 0.7f, s), Quaternion.Euler(0f, x * 60f, 0f), 0.8f, 5, 3);
            sk.Finish("LabWallRun", true);
        }

        /// <summary>The vineyard (17 by 13 m): seven rows of vines on stakes, a low wall along two sides, a row of jars for the vintage.</summary>
        static void SculptLabVineyard(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabVineyard");
            for (int row = 0; row < 7; row++)
            {
                float z = (row - 3f) * 1.9f;
                for (int k = 0; k < 9; k++)
                {
                    float x = (k - 4f) * 1.9f + (row % 2) * 0.4f;
                    sk.Cyl(skin.labBark, new Vector3(x, 0f, z), new Vector3(x, 1.25f, z), 0.035f, 0.03f, 4);
                    sk.Ball(k % 4 == 3 ? skin.labOlive : skin.labCypress, new Vector3(x, 0.8f, z), new Vector3(1.5f, 0.85f + (k % 3) * 0.1f, 0.75f), null, 0.9f, 6, 4);
                }
                sk.Cyl(skin.labBark, new Vector3(-8f, 1.18f, z), new Vector3(8.2f, 1.18f, z), 0.014f, 0.014f, 3);
            }
            sk.Box(skin.labOuter, new Vector3(0f, 0.4f, 7.2f), new Vector3(18.6f, 0.8f, 0.5f), 0f, null, 2, 0.25f);
            sk.Box(skin.labOuter, new Vector3(9.3f, 0.4f, 0f), new Vector3(0.5f, 0.8f, 14.4f), 0f, null, 2, 0.25f);
            for (int k = 0; k < 5; k++) LabPithos(sk, skin, new Vector3(-8.6f, 0f, -5.2f + k * 0.95f), 0.95f + (k % 2) * 0.2f);
            sk.Finish("LabVineyard", true);
        }

        /// <summary>
        /// The peak sanctuary (its stair and its face toward +Z): a rocky hill nine metres high,
        /// steps climbing it, and on its top a three-part shrine with columns and horns, an
        /// altar (the fire is laid on it where it stands), and two great bronze double axes on
        /// poles: the labrys the labyrinth is named for.
        /// </summary>
        static void SculptLabSanctuary(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabSanctuary");
            const float h = LabHillHeight;
            sk.Sweep(skin.labHill, new[] { new Vector3(0f, -1f, 0f), new Vector3(0.8f, h * 0.5f, 0.3f), new Vector3(0f, h, 0f) },
                new[] { Ke(0f, 17f, 15.5f, 2.2f), Ke(0.35f, 13.6f, 12.4f, 2.3f), Ke(0.7f, 9.8f, 8.8f, 2.4f), Ke(1f, 6.8f, 6f, 2.6f) },
                14, Cap.Flat, Cap.Flat, 2.5f, true, new Vector2(8f, 0.15f), Vector3.right);
            for (int k = 0; k < 9; k++)
            {
                var d = Radial(k * 0.74f + 1.3f); float s = 2f + (k % 3) * 0.9f, at = 14.5f - (k % 4) * 2.2f;
                if (Mathf.Abs(d.x) < 0.3f && d.z > 0f) continue;   // (not on the stair)
                sk.Ball(skin.labStone, d * at + Vector3.up * (h * (1f - at / 16f) * 0.9f + s * 0.1f), new Vector3(s * 1.5f, s, s * 1.2f), Quaternion.Euler(k * 11f, k * 50f, 0f), 0.75f, 6, 4);
            }
            // The stair: stone steps up the face from the foot to the top.
            for (int i = 0; i < 15; i++)
                sk.Box(skin.labStone, new Vector3(0f, 0.05f + i * 0.62f, 16.3f - i * 0.7f), new Vector3(2.4f, 0.7f, 1.1f), 0f, null, 2, 0.3f);
            // The shrine: three bays, the middle one taller, a column before each, horns on each roof.
            sk.Box(skin.labStone, new Vector3(0f, h + 0.1f, -1.2f), new Vector3(9f, 0.3f, 4.2f), 0f, null, 2, 0.3f);
            for (int bay = -1; bay <= 1; bay++)
            {
                float w = bay == 0 ? 2.8f : 2.3f, tall = bay == 0 ? 3.9f : 2.9f, x = bay * 2.6f;
                sk.Box(skin.labWall, new Vector3(x, h + 0.25f + tall / 2f, -1.8f), new Vector3(w, tall, 1.8f), 0f, null, 2, 1f / 3f);
                sk.Box(skin.labColor, new Vector3(x, h + 0.25f + 0.4f, -1.8f), new Vector3(w + 0.06f, 0.8f, 1.86f), 0f);
                sk.Box(skin.labStone, new Vector3(x, h + 0.25f + tall + 0.1f, -1.8f), new Vector3(w + 0.3f, 0.22f, 2.1f), 0f, null, 2, 0.3f);
                sk.Box(skin.arenaDark, new Vector3(x, h + 0.25f + tall * 0.42f, -0.88f), new Vector3(w * 0.42f, tall * 0.66f, 0.06f), 0f);
                LabColumn(sk, skin, new Vector3(x, h + 0.25f, -0.3f), tall, 0.72f);
                LabHorns(sk, skin.labStone, new Vector3(x, h + 0.46f + tall, -1.8f), bay == 0 ? 1.2f : 0.95f);
            }
            sk.Box(skin.labStone, new Vector3(0f, h + 0.55f, 2.2f), new Vector3(1.7f, 0.8f, 1.1f), 0f, null, 2, 0.3f);   // the altar
            // The double axes.
            foreach (float e in new[] { -1f, 1f })
            {
                var foot = new Vector3(e * 4.3f, h, 1.6f);
                sk.Cyl(skin.labBark, foot, foot + Vector3.up * 5.4f, 0.08f, 0.06f, 6);
                foreach (float f in new[] { -1f, 1f })
                    sk.Grid(skin.labGold, 4, 4, (s, t) =>
                    {
                        float spread = 0.22f + s * 0.75f, bow = 0.16f * s * (1f - (2f * t - 1f) * (2f * t - 1f));
                        return foot + new Vector3(f * (0.05f + s * 0.95f + bow), 4.6f + (t - 0.5f) * 2f * spread, 0f);
                    }, false, true);
                sk.Ball(skin.labGold, foot + Vector3.up * 5.45f, Vector3.one * 0.2f, null, 1f, 6, 4);
            }
            sk.Finish("LabSanctuary", true);
        }

        // ---------------- The harbour and the ships ----------------

        /// <summary>
        /// The harbour's works (its origin on the waterline at the end of the road, the sea toward
        /// -Z): the stone mole with steps up from the quay, mooring posts along it and the beacon
        /// tower at its end (the fire is laid on it where it stands); a shorter jetty to the
        /// west; three ship sheds on the beach with slipways into the water; jars and bales on
        /// the quay.
        /// </summary>
        static void SculptLabHarbour(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabHarbour");
            Material stone = skin.labOuter;
            // The mole, and the jetty.
            sk.Box(stone, new Vector3(LabMoleX, 0.15f, (3f - LabMoleOut) / 2f), new Vector3(3.4f, 1.5f, LabMoleOut + 3f), 0f, null, 2, 0.25f);
            for (int i = 0; i < 3; i++) sk.Box(skin.labStone, new Vector3(LabMoleX, 0.15f + i * 0.15f, 4.6f - i * 0.5f), new Vector3(3f, 0.3f + i * 0.3f, 0.5f), 0f, null, 2, 0.3f);
            for (int k = 0; k < 5; k++)
                foreach (float e in new[] { -1f, 1f })
                    sk.Cyl(skin.labBark, new Vector3(LabMoleX + e * 1.45f, 0.9f, -2f - k * 4.6f), new Vector3(LabMoleX + e * 1.45f, 1.5f, -2f - k * 4.6f), 0.11f, 0.13f, 6);
            sk.Box(stone, new Vector3(-LabMoleX, 0.05f, -5f), new Vector3(2.6f, 1.3f, 14f), 0f, null, 2, 0.25f);
            // The beacon tower: a stone drum with a bronze bowl on top.
            var beacon = new Vector3(LabMoleX, 0.9f, -(LabMoleOut - 1.7f));
            sk.Sweep(skin.labStone, new[] { beacon, beacon + Vector3.up * 3f }, new[] { Kr(0f, 1.5f), Kr(0.12f, 1.3f), Kr(0.86f, 1.12f), Kr(0.9f, 1.36f), Kr(1f, 1.36f) }, 10, Cap.Flat, Cap.Flat, 10f, false, new Vector2(3f, 0.3f));
            sk.Ball(skin.arenaBronze, beacon + Vector3.up * 3.3f, new Vector3(2f, 0.8f, 2f), null, 1f, 10, 5);
            sk.Cyl(skin.arenaDark, beacon + Vector3.up * 3.52f, beacon + Vector3.up * 3.62f, 0.8f, 0.76f, 10);
            // The ship sheds on the beach, open to the sea, each with a slipway.
            for (int k = 0; k < 3; k++)
            {
                float x = -24f - k * 5.4f;
                sk.Box(skin.labWall, new Vector3(x, 1.7f, 7.6f), new Vector3(4.9f, 3.4f, 9.6f), 0f, null, 2, 1f / 3f);
                sk.Box(skin.labStone, new Vector3(x, 3.5f, 7.6f), new Vector3(5.3f, 0.26f, 10f), 0f, null, 2, 0.3f);
                sk.Box(skin.labColor, new Vector3(x, 3.02f, 2.78f), new Vector3(4.9f, 0.5f, 0.06f), 0f);
                sk.Box(skin.arenaDark, new Vector3(x, 1.35f, 2.78f), new Vector3(3.7f, 2.7f, 0.06f), 0f);
                sk.Box(skin.labBark, new Vector3(x, 0.1f, 0.2f), new Vector3(3f, 0.14f, 5.4f), 0f, Quaternion.Euler(3f, 0f, 0f), 2, 0.5f);
                if (k == 1) LabHorns(sk, skin.labStone, new Vector3(x, 3.63f, 3.2f), 0.9f);
            }
            // A galley's stern showing in the middle shed.
            sk.Sweep(skin.arenaWood, new[] { new Vector3(-29.4f, 0.9f, 4.4f), new Vector3(-29.4f, 1.3f, 2.6f), new Vector3(-29.4f, 2.5f, 1.7f) }, new[] { Ke(0f, 1.2f, 0.7f, 2.6f), Ke(0.5f, 0.7f, 0.5f), Ke(1f, 0.08f, 0.1f) }, 8, Cap.Flat, Cap.Round, 10f, true, default, Vector3.right);
            // Jars and bales on the quay.
            for (int k = 0; k < 7; k++) LabPithos(sk, skin, new Vector3(7.4f + (k % 4) * 0.9f, 0.03f, 5.6f + (k / 4) * 0.9f), 0.9f + (k % 3) * 0.14f);
            for (int k = 0; k < 5; k++)
                sk.Box(skin.labSand, new Vector3(-7f - (k % 3) * 1.15f, 0.36f + (k / 3) * 0.66f, 5.2f + (k % 2) * 0.3f), new Vector3(1f, 0.66f, 0.8f), 0.08f, Quaternion.Euler(0f, k * 13f, 0f), 1);
            sk.Finish("LabHarbour", true);
        }

        /// <summary>
        /// A Minoan galley (its prow toward +Z, fourteen metres long): a slender hull swept up
        /// to a high stern post and drawn out to a long prow, an eye painted at the bow, a mast and
        /// yard, an awning aft over the steersman, a steering oar. Under sail: a square sail in
        /// its own colour bellying before the mast, eight oars a side, foam at its stern. Moored:
        /// the sail furled on the yard, the oars shipped. (Its fixed parts keep to paints no sail
        /// is given: one mesh serves every sail.)
        /// </summary>
        static void SculptLabGalley(Transform root, Skin skin, Material sail, bool underSail)
        {
            var sk = Sculpt.Begin(root, underSail ? "LabGalley" : "LabGalleyMoored");
            Material wood = skin.arenaWood, pole = skin.labBark;
            sk.Sweep(wood, Sculpt.Curve(4, new Vector3(0f, 2.5f, -7.5f), new Vector3(0f, 0.8f, -5.6f), new Vector3(0f, 0.35f, -1.5f), new Vector3(0f, 0.4f, 3f), new Vector3(0f, 0.95f, 6.2f), new Vector3(0f, 1.85f, 8.4f)), new[]
            {
                Ke(0f, 0.07f, 0.1f), Ke(0.13f, 0.62f, 0.46f, 2.6f), Ke(0.3f, 1.2f, 0.72f, 2.8f), Ke(0.55f, 1.36f, 0.78f, 2.8f), Ke(0.76f, 1f, 0.6f, 2.6f), Ke(0.9f, 0.42f, 0.3f), Ke(1f, 0.05f, 0.07f),
            }, 10, Cap.Round, Cap.Round, 0.6f, true, new Vector2(2f, 0.2f), Vector3.right);
            sk.Box(pole, new Vector3(0f, 1.1f, -0.4f), new Vector3(2.1f, 0.08f, 9f), 0f, null, 2, 0.5f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.labGold, new Vector3(e * 1.3f, 1.02f, -0.4f), new Vector3(0.05f, 0.14f, 8.6f), 0f);                       // the gunwale's painted band
                sk.Ball(skin.hydroWhite, new Vector3(e * 0.5f, 1.02f, 5.5f), new Vector3(0.1f, 0.34f, 0.5f), null, 1f, 6, 4);        // the eye at the bow
                sk.Ball(skin.arenaDark, new Vector3(e * 0.54f, 1.02f, 5.56f), new Vector3(0.08f, 0.16f, 0.2f), null, 1f, 5, 3);
            }
            sk.Ball(skin.labGold, new Vector3(0f, 2.62f, -7.6f), Vector3.one * 0.3f, null, 1f, 6, 4);
            // The mast, its yard and its stays.
            var top = new Vector3(0f, 7.5f, 0.5f);
            sk.Cyl(pole, new Vector3(0f, 1.1f, 0.5f), top, 0.11f, 0.07f, 6);
            sk.Cyl(pole, new Vector3(-3.1f, 6.9f, 0.56f), new Vector3(3.1f, 6.9f, 0.56f), 0.06f, 0.06f, 5);
            sk.Cyl(skin.labBone, top, new Vector3(0f, 1.6f, 7.2f), 0.015f, 0.015f, 3);
            sk.Cyl(skin.labBone, top, new Vector3(0f, 2f, -6.6f), 0.015f, 0.015f, 3);
            if (underSail)
            {
                sk.Cyl(pole, new Vector3(-2.9f, 2.5f, 0.6f), new Vector3(2.9f, 2.5f, 0.6f), 0.05f, 0.05f, 5);
                sk.Grid(sail, 6, 5, (s, t) => new Vector3((s - 0.5f) * 5.8f, 6.88f - t * 4.36f, 0.62f + Mathf.Sin(s * Mathf.PI) * Mathf.Sin(t * Mathf.PI * 0.9f + 0.15f) * 0.95f), false, true);
                // The oars, swept back together, and the water they leave.
                for (int k = 0; k < 8; k++)
                    foreach (float e in new[] { -1f, 1f })
                    {
                        float z = -3.6f + k * 0.98f;
                        sk.Cyl(pole, new Vector3(e * 1.25f, 1.05f, z), new Vector3(e * 3.5f, -0.05f, z - 0.7f), 0.035f, 0.03f, 4);
                        sk.Box(pole, new Vector3(e * 3.6f, -0.02f, z - 0.74f), new Vector3(0.55f, 0.03f, 0.18f), 0f, Quaternion.Euler(0f, e * 16f, e * -25f));
                    }
                // (A curl of foam under the prow; its wake trails behind it on the water: WakeTrail.)
                sk.Sweep(skin.hydroFoam, new[] { new Vector3(0f, 0.02f, 4.4f), new Vector3(0f, 0.02f, 7.4f) }, new[] { Ke(0f, 0.9f, 0.03f), Ke(0.6f, 0.7f, 0.03f), Ke(1f, 0.1f, 0.02f) }, 12, Cap.Round, Cap.Round, 1f, true, default, Vector3.right);
            }
            else sk.Cyl(sail, new Vector3(-2.9f, 6.72f, 0.56f), new Vector3(2.9f, 6.72f, 0.56f), 0.17f, 0.17f, 6);
            // The steersman's awning aft, in the dimension's colour, and the steering oar.
            foreach (float e in new[] { -1f, 1f })
            foreach (float z in new[] { -5.2f, -3.2f })
                sk.Cyl(pole, new Vector3(e * 0.85f, 1.1f, z), new Vector3(e * 0.85f, 2.7f, z), 0.04f, 0.04f, 4);
            sk.Box(skin.labColor, new Vector3(0f, 2.74f, -4.2f), new Vector3(2f, 0.06f, 2.4f), 0f);
            sk.Cyl(pole, new Vector3(1f, 1.9f, -5.4f), new Vector3(1.35f, -0.3f, -6.9f), 0.05f, 0.05f, 5);
            sk.Box(pole, new Vector3(1.37f, -0.2f, -6.95f), new Vector3(0.06f, 0.9f, 0.4f), 0f, Quaternion.Euler(30f, 0f, 0f));
            sk.Finish("LabGalley", true);
        }

        /// <summary>A fishing skiff drawn up on the sand (its bow toward +Z): an open boat four and a half metres long, its oars laid in it.</summary>
        static void SculptLabSkiff(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "LabSkiff");
            sk.Sweep(skin.arenaWood, new[] { new Vector3(0f, 0.55f, -2.2f), new Vector3(0f, 0.3f, -0.6f), new Vector3(0f, 0.34f, 1f), new Vector3(0f, 0.7f, 2.4f) },
                new[] { Ke(0f, 0.3f, 0.2f), Ke(0.3f, 0.66f, 0.36f, 2.6f), Ke(0.65f, 0.6f, 0.34f, 2.6f), Ke(1f, 0.05f, 0.08f) }, 8, Cap.Round, Cap.Round, 0.5f, true, default, Vector3.right);
            sk.Box(skin.labBark, new Vector3(0f, 0.62f, -0.1f), new Vector3(1.05f, 0.05f, 3.1f), 0f, null, 2, 0.5f);
            foreach (float z in new[] { -0.9f, 0.5f }) sk.Box(skin.arenaWood, new Vector3(0f, 0.7f, z), new Vector3(1.2f, 0.06f, 0.26f), 0f);
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.labBark, new Vector3(e * 0.3f, 0.76f, -1.7f), new Vector3(e * 0.36f, 0.82f, 1.6f), 0.03f, 0.03f, 4);
            sk.Finish("LabSkiff", true);
        }

        // ---------------- Trees and mountains ----------------

        /// <summary>An old olive, four metres tall: a short twisted trunk dividing into limbs, each under a cloud of silvery leaves. (Three shapes.)</summary>
        static void SculptLabOlive(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "LabOlive" + variant);
            float lean = variant == 1 ? -0.5f : 0.4f;
            var fork = new Vector3(lean * 0.25f, 1.45f, -0.1f);
            sk.Sweep(skin.labBark, new[] { new Vector3(0f, -0.2f, 0f), new Vector3(lean * 0.35f, 0.7f, 0.12f), fork },
                new[] { Ke(0f, 0.44f, 0.38f, 2.4f), Ke(0.4f, 0.28f, 0.32f, 2.2f), Ke(1f, 0.25f, 0.2f) }, 7, Cap.Flat, Cap.Round, 10f, true, new Vector2(1f, 0.5f));
            var limbs = variant == 0 ? new[] { new Vector3(1.2f, 2.6f, 0.3f), new Vector3(-1.1f, 2.7f, -0.3f), new Vector3(0.1f, 3f, -1.1f) }
                : variant == 1 ? new[] { new Vector3(-1.4f, 2.5f, 0.2f), new Vector3(0.9f, 2.9f, -0.4f) }
                : new[] { new Vector3(1.3f, 2.4f, -0.5f), new Vector3(-0.9f, 2.6f, 0.7f), new Vector3(-0.5f, 3.1f, -0.9f), new Vector3(0.6f, 3.2f, 0.6f) };
            for (int k = 0; k < limbs.Length; k++)
            {
                sk.Cyl(skin.labBark, fork + Vector3.down * 0.1f, limbs[k], 0.16f, 0.07f, 5);
                sk.Ball(skin.labOlive, limbs[k] + Vector3.up * 0.25f, new Vector3(2.5f + (k % 2) * 0.5f, 1.5f, 2.3f + (k % 3) * 0.3f), Quaternion.Euler(0f, k * 70f, 0f), 1f, 7, 5);
                sk.Ball(skin.labOlive, limbs[k] + new Vector3(limbs[k].x * 0.35f, 0.75f, limbs[k].z * 0.35f), new Vector3(1.6f, 1.1f, 1.5f), null, 1f, 6, 4);
            }
            sk.Finish("LabOlive", true);
        }

        /// <summary>A cypress, nine metres tall: a dark flame of a tree on a short trunk. (Variant 1 is shorter, its tip bent.)</summary>
        static void SculptLabCypress(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "LabCypress" + variant);
            float tall = variant == 0 ? 9.2f : 7.4f;
            sk.Cyl(skin.labBark, new Vector3(0f, -0.2f, 0f), new Vector3(0f, 1f, 0f), 0.15f, 0.12f, 5);
            sk.Sweep(skin.labCypress, new[] { new Vector3(0f, 0.6f, 0f), new Vector3(0f, tall * 0.55f, 0f), new Vector3(variant * 0.35f, tall, variant * 0.1f) },
                new[] { Kr(0f, 0.3f), Kr(0.1f, 0.8f), Kr(0.4f, 0.74f), Kr(0.75f, 0.46f), Kr(1f, 0.04f) }, 7, Cap.Flat, Cap.Round, 10f, true, new Vector2(2f, 0.4f));
            sk.Finish("LabCypress", true);
        }

        /// <summary>A mountain one unit tall on a base one unit across (placed huge on the horizon): bare ridged rock, its top pale with snow in the last of the light.</summary>
        static void SculptLabPeak(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "LabPeak" + variant);
            void Crag(Vector3 foot, float w, float h, float tilt)
            {
                var top = foot + new Vector3(tilt * w, h, tilt * w * 0.5f);
                Key Rock(float u, float r, float ox, float oz) => new Key(u, r * w, r * w * 0.88f, null, ox * w, oz * w, 2.2f);
                sk.Sweep(skin.labMountain, new[] { foot, top }, new[] { Rock(0f, 0.52f, 0f, 0f), Rock(0.3f, 0.37f, 0.05f, -0.02f), Rock(0.58f, 0.23f, -0.03f, 0.04f), Rock(0.82f, 0.1f, 0.02f, 0f), Rock(1f, 0.01f, 0f, 0f) },
                    9, Cap.Flat, Cap.Flat, 10f, false);
                var snowFrom = Vector3.Lerp(foot, top, 0.78f);
                sk.Sweep(skin.labSnow, new[] { snowFrom, top + Vector3.up * (h * 0.004f) }, new[] { new Key(0f, 0.13f * w, 0.115f * w, null, 0.02f * w, 0f, 2.2f), new Key(0.3f, 0.095f * w, 0.085f * w, null, 0.02f * w, 0f, 2.2f), new Key(1f, 0.012f * w, 0.012f * w) },
                    9, Cap.Flat, Cap.Flat, 10f, false);
            }
            Crag(Vector3.zero, 1f, 1f, 0.05f - variant * 0.05f);
            Crag(new Vector3(0.32f, 0f, 0.1f * (variant - 1)), 0.66f, 0.62f + variant * 0.07f, -0.05f);
            if (variant != 1) Crag(new Vector3(-0.34f, 0f, 0.08f), 0.55f, 0.52f, 0.08f);
            sk.Finish("LabPeak", false);
        }

        // ---------------- Daedalus and Icarus ----------------

        /// <summary>
        /// A man flying on wings of feathers and wax (his head toward +Z): his arms stretched
        /// along the wings, his legs trailing, a kilt in the dimension's colour. The wings hang
        /// on two joints, which <see cref="WingFlap"/> beats. (The boy is slighter, his wings whiter.)
        /// </summary>
        static WingFlap SculptLabFlier(Transform root, Skin skin, bool boy)
        {
            var joints = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                joints[k] = new GameObject(k == 0 ? "WingL" : "WingR").transform;
                joints[k].SetParent(root, false);
                joints[k].localPosition = new Vector3(k == 0 ? -0.15f : 0.15f, 0.08f, 0.3f);
            }
            var sk = Sculpt.Begin(root, boy ? "Icarus" : "Daedalus");
            Material flesh = skin.arenaClay, feather = boy ? skin.hydroWhite : skin.labBone;
            float build = boy ? 0.88f : 1f;
            // Body: hips to shoulders, the head lifted to look ahead, the legs together behind.
            sk.Sweep(flesh, new[] { new Vector3(0f, -0.02f, -0.36f), new Vector3(0f, 0.02f, 0.02f), new Vector3(0f, 0.05f, 0.36f) }, new[] { Ke(0f, 0.15f * build, 0.1f), Ke(0.5f, 0.15f * build, 0.11f), Ke(1f, 0.19f * build, 0.12f) },
                8, Cap.Round, Cap.Round, 0.2f, true, default, Vector3.right);
            sk.Ball(flesh, new Vector3(0f, 0.14f, 0.56f), new Vector3(0.2f, 0.22f, 0.22f), null, 1f, 8, 5);
            sk.Ball(boy ? skin.labBark : skin.labStone, new Vector3(0f, 0.19f, 0.52f), new Vector3(0.22f, 0.18f, 0.22f), null, 1f, 8, 4);   // hair (the father's grey)
            sk.Ball(skin.labColor, new Vector3(0f, -0.02f, -0.4f), new Vector3(0.36f * build, 0.26f, 0.5f), null, 0.8f, 8, 5);              // the kilt
            foreach (float e in new[] { -1f, 1f })
                sk.Sweep(flesh, new[] { new Vector3(e * 0.08f, -0.03f, -0.5f), new Vector3(e * 0.09f, -0.05f, -0.98f), new Vector3(e * 0.08f, -0.02f, -1.45f) },
                    new[] { Kr(0f, 0.085f * build), Kr(0.5f, 0.06f * build), Kr(0.9f, 0.04f), Kr(1f, 0.05f) }, 6, Cap.Round, Cap.Round, 0.3f, true);
            // The wings, each on its joint: the arm along the leading edge, long feathers behind it, scalloped at the tips.
            for (int k = 0; k < 2; k++)
            {
                float e = k == 0 ? -1f : 1f;
                sk.On(joints[k]);
                sk.Cyl(flesh, new Vector3(0f, 0f, 0f), new Vector3(e * 0.72f, 0.02f, 0.06f), 0.055f * build, 0.04f, 6);
                sk.Cyl(skin.labBark, new Vector3(e * 0.1f, 0.03f, 0.1f), new Vector3(e * 2.3f, 0.14f, -0.22f), 0.03f, 0.015f, 4);
                sk.Grid(feather, 12, 3, (s, t) =>
                {
                    float chord = 0.95f * (1f - 0.6f * s * s) + (t > 0.99f ? 0.09f * Mathf.Abs(Mathf.Sin(s * Mathf.PI * 6f)) : 0f);
                    return new Vector3(e * (0.08f + s * 2.3f), 0.03f + Mathf.Sin(s * Mathf.PI) * 0.13f - t * 0.05f, 0.12f - s * 0.34f - t * chord);
                }, false, true);
            }
            sk.On(root);
            sk.Finish("Flier", false);
            var flap = root.gameObject.AddComponent<WingFlap>();
            flap.left = joints[0]; flap.right = joints[1];
            return flap;
        }
    }
}
