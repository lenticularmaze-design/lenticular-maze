using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The Space Station beyond its deck.
    //
    // The deck is the heart of a working station. Four truss arms reach out from its sides, just
    // below deck level, each carrying habitat modules with lit windows, pairs of solar wings,
    // fuel tanks and fans of white radiators, to a node at its tip: on one a great habitat wheel
    // turns, on another a dish listens to the sky with a shuttle docked beside it, a freighter
    // loaded with containers is docked to the third, and a reactor glows at the end of the
    // fourth. Asteroids hang in the space between the arms (the big ones slowly tumbling),
    // satellites turn, shuttles fly loops round the whole station above and below it, and
    // astronauts drift on spacewalks by the nodes. Out in the dark: a ringed planet and a moon
    // or two more. The deck itself has marker lights round its edge and cargo waiting on it.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): everything fixed is sculpted and combined once
    // per maze size and shared by every dimension; whatever moves is each dimension's own.
    public static partial class MazeGeometry
    {
        // The arms run along +X, +Z, -X and -Z from the deck's edge; their trusses lie just below the deck.
        const float ArmY = -1.6f;
        static Vector3 ArmDir(int k) => Radial(k * Mathf.PI / 2f);
        static float ArmStart(MazeLayout maze) => maze.HalfExtent + 8f;
        static float ArmEnd(MazeLayout maze, int k) => ViewReach(maze) - (k == 0 ? 24f : 8f);   // (the wheel's arm is short: the wheel stands off its end)
        /// <summary>How many things an arm carries along its length (one every 11 m from 9 m out, the last well short of the node at its tip).</summary>
        static int ArmSlots(MazeLayout maze, int k) => Mathf.Max(0, Mathf.FloorToInt((ArmEnd(maze, k) - ArmStart(maze) - 18f) / 11f) + 1);
        /// <summary>What an arm carries in a slot: 0 a habitat module, 1 solar wings, 2 tanks and radiators.</summary>
        static int ArmSlotKind(int k, int j) => (j + k) % 3;

        static void ReserveBar(Spacing space, Vector3 a, Vector3 b, float r)
        {
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / r));
            for (int i = 0; i <= n; i++) space.Add(Vector3.Lerp(a, b, i / (float)n), r);
        }

        /// <summary>The ground plan of the station's arms and what they carry (so nothing drifting in space is put through them).</summary>
        static void ReserveArms(Spacing space, MazeLayout maze)
        {
            float d0 = ArmStart(maze);
            for (int k = 0; k < 4; k++)
            {
                var dir = ArmDir(k); var across = Vector3.Cross(Vector3.up, dir);
                float end = ArmEnd(maze, k);
                ReserveBar(space, dir * d0, dir * (end + (k == 2 ? 25f : 12f)), 3f);
                for (int j = 0; j < ArmSlots(maze, k); j++)
                {
                    var p = dir * (d0 + 9f + j * 11f);
                    float reach = ArmSlotKind(k, j) == 1 ? 17f : 9f;
                    ReserveBar(space, p - across * reach, p + across * reach, 3.4f);
                }
                if (k == 0) ReserveBar(space, dir * (end + 9f) - across * 12.5f, dir * (end + 9f) + across * 12.5f, 3.2f);   // the wheel
                else if (k == 1) Reserve(space, dir * end, 9f);                                                              // the dish, and the shuttle docked beside it
                else if (k == 2) ReserveBar(space, dir * (end + 6f), dir * (end + 24f), 4.4f);                               // the freighter
                else Reserve(space, dir * (end + 7f), 8.5f);                                                                 // the reactor
            }
        }

        /// <summary>
        /// Where the tumbling asteroids (the first six) and the satellites (the last three) hang:
        /// the same in every dimension, clear of the arms and of each other. (A spot is null when
        /// there was no room for it.)
        /// </summary>
        static List<Vector3?> SpaceDrifters(MazeLayout maze, out Spacing space)
        {
            space = new Spacing();
            ReserveArms(space, maze);
            float half = maze.HalfExtent, reach = ViewReach(maze);
            var rng = new System.Random(maze.size * 7 + 61);
            var list = new List<Vector3?>();
            for (int k = 0; k < 9; k++)
            {
                bool rock = k < 6;
                float y = rock ? -2.5f - (k % 3) * 1.2f : 1f + (k - 6) * 0.7f;
                bool found = space.OnRing(rng, half * 1.45f + 10f, reach - 6f, rock ? DrifterRock(k) * 1.4f + 0.4f : 4.6f, out var p,
                    angle: (45f + k * (rock ? 60f : 120f) + (rock ? 0f : 30f)) * Mathf.Deg2Rad, y: y, gap: 1f, square: half + 12f);
                list.Add(found ? p : (Vector3?)null);
            }
            return list;
        }

        /// <summary>How big tumbling asteroid k is (its scale: about its radius in metres).</summary>
        static float DrifterRock(int k) => 1.3f + (k % 3) * 0.55f;

        /// <summary>The station's arms and the rocks and worlds round it (shared); its wheel, shuttles, spacewalkers, tumbling rocks, satellites and drifting dust (this dimension's own).</summary>
        public static void AddSpaceOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "SpaceStationYard";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildSpaceYard(temp, maze, skin));
                float half = maze.HalfExtent, reach = ViewReach(maze);
                var rng = new System.Random(maze.size * 29 + 3);
                float R() => (float)rng.NextDouble();

                // Dust and ice glinting in the dimension's colour, drifting slowly.
                if (cache.motes == null)
                {
                    var at = new List<Vector3>();
                    int count = CountFor(half + 9f, reach + 10f, 0.5f, 150, 1800);
                    for (int k = 0; k < count; k++)
                        at.Add(Radial(R() * Mathf.PI * 2f) * Mathf.Lerp(half + 9f, reach + 10f, Mathf.Sqrt(R())) + Vector3.up * Mathf.Lerp(-18f, 14f, R()));
                    cache.motes = MoteField(at, 67, 0.05f, 0.17f, 0.3f, 1.2f);
                }
                AddMotes(parent, "SpaceDust", cache.motes, skin.spaceStrip, 0.35f, layer);

                var life = new GameObject("StationTraffic") { layer = layer }.transform;
                life.SetParent(parent, false);
                Transform Mover(string name, Vector3 pos, Quaternion rot, float scale = 1f)
                {
                    var t = new GameObject(name) { layer = layer }.transform;
                    t.SetParent(life, false);
                    t.localPosition = pos; t.localRotation = rot; t.localScale = Vector3.one * scale;
                    return t;
                }

                // The habitat wheel, turning on its axle off the end of the first arm.
                {
                    var at = ArmDir(0) * (ArmEnd(maze, 0) + 9f) + Vector3.up * ArmY;
                    var wheel = Mover("HabWheel", at, Quaternion.LookRotation(ArmDir(0)));
                    SculptHabWheel(wheel, skin);
                    LayerAll(wheel, layer);
                    var turn = wheel.gameObject.AddComponent<OrbitDrift>();
                    turn.centre = at; turn.spinAxis = Vector3.forward; turn.spinSpeed = 7f;
                }

                // Two shuttles fly loops round the whole station, one above it and one below, opposite ways.
                float loopA = Mathf.Max(half * 1.45f + 10f, reach - 28f), loopB = loopA - 6f >= half * 1.45f + 8f ? loopA - 6f : loopA + 4f;
                for (int k = 0; k < 2; k++)
                {
                    var shuttle = Mover("Shuttle", Vector3.zero, Quaternion.identity);
                    SculptShuttle(shuttle, skin);
                    LayerAll(shuttle, layer);
                    var fly = shuttle.gameObject.AddComponent<OrbitDrift>();
                    fly.centre = Vector3.up * (k == 0 ? 9.6f : -12f);
                    fly.radius = k == 0 ? loopA : loopB;
                    fly.speed = (k == 0 ? 1f : -1f) * 9f / fly.radius;   // (nine metres a second, as a turn rate)
                    fly.phase = k * 2.4f + R();
                    fly.bob = 1.2f; fly.bobSpeed = 0.3f;
                    fly.faceTravel = true; fly.bank = k == 0 ? 14f : -14f;
                }

                // An astronaut on a spacewalk beside the node at the tip of each arm, turning slowly as they drift.
                for (int k = 0; k < 4; k++)
                {
                    var dir = ArmDir(k); var across = Vector3.Cross(Vector3.up, dir);
                    var at = dir * (ArmEnd(maze, k) - 3.4f) + across * (k % 2 == 0 ? 4.6f : -4.6f) + Vector3.up * (ArmY + 4.2f);   // (far enough off the truss and the node that they never touch as they turn)
                    var walker = Mover("Astronaut", at, Quaternion.Euler(R() * 50f - 25f, R() * 360f, R() * 50f - 25f));
                    Creatures.BuildAstronaut(walker, skin.spaceSuit, skin.spaceVisor, skin.spaceArmor, skin.spaceStrip, layer);
                    var drift = walker.gameObject.AddComponent<OrbitDrift>();
                    drift.centre = at; drift.radius = 0.9f; drift.speed = (k % 2 == 0 ? 0.1f : -0.1f);
                    drift.phase = k * 1.3f; drift.bob = 0.5f; drift.bobSpeed = 0.3f;
                    drift.spinAxis = new Vector3(0.3f, 1f, 0.2f).normalized; drift.spinSpeed = 8f + k * 3f;
                }

                // The big asteroids tumble; the satellites turn.
                var spots = SpaceDrifters(maze, out _);
                for (int k = 0; k < spots.Count; k++)
                {
                    if (!spots[k].HasValue) continue;
                    bool rock = k < 6;
                    var thing = Mover(rock ? "Asteroid" : "Satellite", spots[k].Value,
                        rock ? Quaternion.Euler(R() * 360f, R() * 360f, R() * 360f) : Quaternion.Euler(12f, R() * 360f, 8f), rock ? DrifterRock(k) : 1f);
                    if (rock) SculptAsteroid(thing, skin, k % 3); else SculptSatellite(thing, skin);
                    LayerAll(thing, layer);
                    var turn = thing.gameObject.AddComponent<OrbitDrift>();
                    turn.centre = spots[k].Value; turn.bob = rock ? 0.4f : 0.25f; turn.bobSpeed = 0.2f + k * 0.02f; turn.phase = k * 0.9f;
                    turn.spinAxis = rock ? new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized : Vector3.up;
                    turn.spinSpeed = rock ? 5f + R() * 8f : 5f;
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildSpaceYard(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(42);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, reach = ViewReach(maze), d0 = ArmStart(maze);

            // The arms.
            const float piece = 5.5f;
            var truss = Frozen("StationTruss", r => SculptTruss(r, skin, piece));
            var node = Frozen("StationNode", r => SculptNode(r, skin));
            var carried = new[] { Frozen("HabModule", r => SculptHabModule(r, skin)), Frozen("SolarWings", r => SculptSolarWings(r, skin)), Frozen("StationUtility", r => SculptUtility(r, skin)) };
            var shuttle = Frozen("Shuttle", r => SculptShuttle(r, skin));
            for (int k = 0; k < 4; k++)
            {
                var dir = ArmDir(k); var across = Vector3.Cross(Vector3.up, dir);
                var face = Quaternion.LookRotation(dir);
                float end = ArmEnd(maze, k);
                var low = Vector3.up * ArmY;
                // (A bracket under the deck's edge, then the truss in equal pieces to the node.)
                Prop("ArmRoot", parent, PrimitiveType.Cube, dir * (d0 + 0.4f) + Vector3.up * -1.15f, face, new Vector3(2.8f, 2f, 1.4f), skin.spaceArmor, false);
                int pieces = Mathf.Max(1, Mathf.RoundToInt((end - d0) / piece));
                float each = (end - d0) / pieces;
                for (int i = 0; i < pieces; i++)
                    PlaceShape(truss, parent, dir * (d0 + i * each) + low, face, new Vector3(1f, 1f, each / piece));
                for (int j = 0; j < ArmSlots(maze, k); j++)
                    PlaceShape(carried[ArmSlotKind(k, j)], parent, dir * (d0 + 9f + j * 11f) + low, face * Quaternion.Euler(0f, j % 2 == 0 ? 0f : 180f, 0f), Vector3.one);
                PlaceShape(node, parent, dir * end + low, face, Vector3.one);
                switch (k)
                {
                    case 0: PlaceShape(Frozen("WheelMount", r => SculptWheelMount(r, skin)), parent, dir * end + low, face, Vector3.one); break;
                    case 1:
                        PlaceShape(Frozen("BigDish", r => SculptBigDish(r, skin)), parent, dir * end + low, face, Vector3.one);
                        // (A shuttle docked to the node's side port, nose in.)
                        PlaceShape(shuttle, parent, dir * end + low + across * 5.7f, Quaternion.LookRotation(-across), Vector3.one);
                        break;
                    case 2: PlaceShape(Frozen("Freighter", r => SculptFreighter(r, skin)), parent, dir * end + low, face, Vector3.one); break;
                    default: PlaceShape(Frozen("Reactor", r => SculptReactor(r, skin)), parent, dir * end + low, face, Vector3.one); break;
                }
            }

            // On the deck: marker lights along its edge, and cargo waiting (all low: the camera can stand out here).
            float edge = half + 7.4f;
            int lamps = Mathf.Max(2, Mathf.RoundToInt(edge * 2f / 6f));
            for (int s = 0; s < 4; s++)
            {
                var dir = ArmDir(s); var across = Vector3.Cross(Vector3.up, dir);
                for (int i = 0; i < lamps; i++)
                {
                    var p = dir * edge + across * Mathf.Lerp(-edge, edge, (i + 0.5f) / lamps);
                    Prop("DeckLampPost", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.2f, Quaternion.identity, new Vector3(0.16f, 0.25f, 0.16f), skin.spaceTrim, false);
                    Prop("DeckLamp", parent, LabBallLow, p + Vector3.up * 0.5f, Quaternion.identity, Vector3.one * 0.24f, skin.spaceStrip, false);
                }
            }
            var yard = new Spacing();
            var paints = new[] { skin.spaceArmor, skin.spaceHazard, skin.spaceWall, skin.spaceArmor };
            int stacks = Mathf.Clamp(maze.size / 2, 4, 14);
            for (int k = 0; k < stacks; k++)
            {
                if (!yard.InYard(rng, half + 2.4f, half + 6.8f, 1.5f, out var p, gap: 1.5f)) continue;
                var turn = Quaternion.Euler(0f, R() * 90f, 0f);
                int crates = 2 + k % 3;
                for (int m = 0; m < crates; m++)
                {
                    float s = 0.7f + R() * 0.35f;
                    var off = m == 0 ? Vector3.zero : turn * new Vector3((m % 2 * 2 - 1) * 0.95f, 0f, (m / 2) * 0.9f - 0.3f);
                    Prop("Crate", parent, PrimitiveType.Cube, p + off + Vector3.up * (s * 0.5f - 0.04f), turn * Quaternion.Euler(0f, R() * 20f, 0f), new Vector3(s, s, s * (1f + R() * 0.4f)), paints[(k + m) % paints.Length], false);
                }
                Prop("Canister", parent, PrimitiveType.Cylinder, p + turn * new Vector3(-0.2f, 0.4f, -1f), Quaternion.identity, new Vector3(0.5f, 0.42f, 0.5f), skin.spacePipe, false);
            }

            // Asteroids in the space between the arms (the big tumbling ones and the satellites have their places already).
            SpaceDrifters(maze, out var space);
            var rocks = new[] { Frozen("Asteroid", r => SculptAsteroid(r, skin, 0)), Frozen("Asteroid", r => SculptAsteroid(r, skin, 1)), Frozen("Asteroid", r => SculptAsteroid(r, skin, 2)) };
            int count = CountFor(half + 12f, reach + 6f, 0.13f, 30, 340);
            for (int k = 0; k < count; k++)
            {
                float s = 0.4f + R() * R() * 1.9f;
                if (!space.OnRing(rng, half + 12f, reach + 6f, s * 1.35f, out var p, y: Mathf.Lerp(-7f + s * 1.3f, 5f - s * 1.3f, R()), gap: 0.6f, square: half + 11f)) continue;
                PlaceShape(rocks[k % 3], parent, p, Quaternion.Euler(R() * 360f, R() * 360f, R() * 360f), Vector3.one * s);
            }

            // Far off: a ringed planet, and two more moons.
            PlaceShape(Frozen("RingedPlanet", r => SculptRingedPlanet(r, skin)), parent, new Vector3(310f, 110f, -300f), Quaternion.Euler(24f, 0f, 18f), Vector3.one * 46f);
            Prop("Moon", parent, PrimitiveType.Sphere, new Vector3(-90f, -40f, 430f), Quaternion.Euler(0f, 40f, 0f), Vector3.one * 34f, skin.spaceRock, false);
            Prop("Moon", parent, PrimitiveType.Sphere, new Vector3(-380f, 150f, -160f), Quaternion.identity, Vector3.one * 16f, skin.spaceTrim, false);
        }

        // ---------------- The station's pieces (each with +Z along its arm, outward) ----------------

        /// <summary>A length of truss: four longerons, a frame, a diagonal across each face, a cable run along the top and a marker light.</summary>
        static void SculptTruss(Transform root, Skin skin, float length)
        {
            var sk = Sculpt.Begin(root, "StationTruss");
            var corners = new[] { new Vector2(-0.8f, -0.8f), new Vector2(0.8f, -0.8f), new Vector2(0.8f, 0.8f), new Vector2(-0.8f, 0.8f) };
            for (int c = 0; c < 4; c++)
            {
                var a = corners[c]; var b = corners[(c + 1) % 4];
                sk.Cyl(skin.spacePipe, new Vector3(a.x, a.y, 0f), new Vector3(a.x, a.y, length), 0.07f, 0.07f, 5);
                sk.Cyl(skin.spacePipe, new Vector3(a.x, a.y, 0f), new Vector3(b.x, b.y, 0f), 0.05f, 0.05f, 4);
                sk.Cyl(skin.spaceTrim, new Vector3(a.x, a.y, 0f), new Vector3(b.x, b.y, length), 0.04f, 0.04f, 4);
            }
            sk.Cyl(skin.spaceTrim, new Vector3(0.3f, 0.86f, 0f), new Vector3(0.3f, 0.86f, length), 0.09f, 0.09f, 5);
            sk.Box(skin.spaceStrip, new Vector3(-0.3f, 0.86f, length * 0.5f), new Vector3(0.14f, 0.07f, 0.7f), 0.01f);
            sk.Finish("StationTruss", false);
        }

        /// <summary>The node at an arm's tip: an armoured sphere girdled with light, a docking port on each side, on top and outward.</summary>
        static void SculptNode(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "StationNode");
            sk.Ball(skin.spaceArmor, Vector3.zero, Vector3.one * 3.4f, null, 1f, 16, 10);
            sk.Torus(skin.spaceStrip, Vector3.zero, 1.72f, 0.07f, null, 20, 4);
            foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.forward })
            {
                sk.Cyl(skin.spaceTrim, d * 1.5f, d * 2.2f, 0.8f, 0.8f, 10);
                sk.Torus(skin.spaceHazard, d * 2.2f, 0.8f, 0.08f, Quaternion.FromToRotation(Vector3.up, d), 12, 4);
            }
            sk.Finish("StationNode", false);
        }

        /// <summary>A habitat module lying across the truss in a saddle: a long drum of lit windows with domed ends, rings of light, a docking port at each end and an aerial.</summary>
        static void SculptHabModule(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HabModule");
            const float r = 2.3f, cy = 0.8f + 0.4f + r;
            sk.Cyl(skin.spaceModule, new Vector3(-6.5f, cy, 0f), new Vector3(6.5f, cy, 0f), r, r, 20);
            var ring = Quaternion.Euler(0f, 0f, 90f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Ball(skin.spaceWall, new Vector3(e * 6.5f, cy, 0f), new Vector3(2.6f, r * 2f, r * 2f), null, 1f, 12, 8);
                sk.Torus(skin.spaceStrip, new Vector3(e * 4.4f, cy, 0f), r + 0.05f, 0.09f, ring, 20, 4);
                sk.Cyl(skin.spaceTrim, new Vector3(e * 7.6f, cy, 0f), new Vector3(e * 8.3f, cy, 0f), 0.75f, 0.75f, 10);
                sk.Torus(skin.spaceHazard, new Vector3(e * 8.3f, cy, 0f), 0.75f, 0.09f, ring, 12, 4);
            }
            sk.Cyl(skin.spaceArmor, new Vector3(-1.3f, cy, 0f), new Vector3(1.3f, cy, 0f), r + 0.12f, r + 0.12f, 20);
            sk.Box(skin.spaceTrim, new Vector3(0f, 1.05f, 0f), new Vector3(2.2f, 0.7f, 2.4f), 0.05f);
            sk.Cyl(skin.spacePipe, new Vector3(2.6f, cy + r, 0.4f), new Vector3(2.6f, cy + r + 1.7f, 0.4f), 0.03f, 0.02f, 4);
            sk.Ball(skin.spaceStrip, new Vector3(2.6f, cy + r + 1.75f, 0.4f), Vector3.one * 0.16f, null, 1f, 6, 4);
            sk.Finish("HabModule", false);
        }

        /// <summary>A pair of solar wings on a mast across the truss: four long blue panels, tilted to the sun.</summary>
        static void SculptSolarWings(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "SolarWings");
            sk.Cyl(skin.spaceTrim, new Vector3(0f, 0.8f, 0f), new Vector3(0f, 1.7f, 0f), 0.55f, 0.45f, 10);
            sk.Cyl(skin.spacePipe, new Vector3(-16f, 1.5f, 0f), new Vector3(16f, 1.5f, 0f), 0.12f, 0.12f, 6);
            var tilt = Quaternion.Euler(24f, 0f, 0f);
            foreach (float e in new[] { -1f, 1f })
            foreach (float f in new[] { -1f, 1f })
            {
                var c = new Vector3(e * 9.4f, 1.5f, 0f) + tilt * new Vector3(0f, 0f, f * 1.3f);
                sk.Box(skin.spaceSolar, c, new Vector3(12.6f, 0.06f, 2.3f), 0.01f, tilt, 2, 0.079f);
                sk.Box(skin.spacePipe, c + tilt * new Vector3(e * 6.35f, 0f, 0f), new Vector3(0.1f, 0.1f, 2.3f), 0.01f, tilt);
            }
            sk.Finish("SolarWings", false);
        }

        /// <summary>Tanks and radiators: two banded fuel spheres on one side of the truss, a fan of three white radiator panels on the other, a small dish on top.</summary>
        static void SculptUtility(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "StationUtility");
            foreach (float x in new[] { -2.6f, -5.4f })
            {
                sk.Ball(skin.spaceArmor, new Vector3(x, 0.4f, 0f), Vector3.one * 2.7f, null, 1f, 14, 9);
                sk.Torus(skin.spaceHazard, new Vector3(x, 0.4f, 0f), 1.36f, 0.07f, null, 16, 4);
            }
            sk.Cyl(skin.spacePipe, new Vector3(-6.6f, 0.4f, 0f), new Vector3(-0.8f, 0.4f, 0f), 0.16f, 0.16f, 6);
            sk.Cyl(skin.spacePipe, new Vector3(-4f, 1.6f, 0.5f), new Vector3(-0.3f, 0.9f, 0.5f), 0.07f, 0.07f, 5);
            sk.Cyl(skin.spacePipe, new Vector3(0.8f, 0.3f, 0f), new Vector3(7.2f, 0.3f, 0f), 0.1f, 0.1f, 6);
            for (int k = -1; k <= 1; k++)
            {
                var q = Quaternion.Euler(k * 50f, 0f, 0f);
                sk.Box(skin.spaceSuit, new Vector3(4.2f, 0.3f, 0f) + q * new Vector3(0f, 1.15f, 0f), new Vector3(5.6f, 2.1f, 0.05f), 0.01f, q);
            }
            sk.Cyl(skin.spaceTrim, new Vector3(0f, 0.8f, 0f), new Vector3(0f, 2.2f, 0f), 0.09f, 0.07f, 5);
            var aim = Quaternion.Euler(-40f, 30f, 0f);
            var pivot = new Vector3(0f, 2.3f, 0f);
            sk.Ball(skin.spaceSuit, pivot + aim * new Vector3(0f, 0.12f, 0f), new Vector3(2f, 0.36f, 2f), aim, 1f, 14, 5);
            sk.Cyl(skin.spacePipe, pivot, pivot + aim * new Vector3(0f, 0.95f, 0f), 0.025f, 0.02f, 4);
            sk.Ball(skin.spaceStrip, pivot + aim * new Vector3(0f, 1f, 0f), Vector3.one * 0.14f, null, 1f, 6, 4);
            sk.Finish("StationUtility", false);
        }

        /// <summary>The great dish on its node: a mast, a gimbal, a white dish turned to the sky, its feed (a point of light) on three struts.</summary>
        static void SculptBigDish(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "BigDish");
            sk.Cyl(skin.spaceTrim, new Vector3(0f, 2.2f, 0f), new Vector3(0f, 4.2f, 0f), 0.3f, 0.22f, 8);
            var aim = Quaternion.Euler(-38f, 25f, 0f);
            var pivot = new Vector3(0f, 4.3f, 0f);
            sk.Ball(skin.spaceArmor, pivot, Vector3.one * 0.9f, null, 1f, 8, 6);
            sk.Ball(skin.spaceSuit, pivot + aim * new Vector3(0f, 0.75f, 0f), new Vector3(8.4f, 1.3f, 8.4f), aim, 1f, 20, 6);
            for (int k = 0; k < 3; k++)
                sk.Cyl(skin.spacePipe, pivot + aim * (Quaternion.Euler(0f, k * 120f, 0f) * new Vector3(3.6f, 1f, 0f)), pivot + aim * new Vector3(0f, 3.6f, 0f), 0.04f, 0.04f, 4);
            sk.Ball(skin.spaceStrip, pivot + aim * new Vector3(0f, 3.65f, 0f), Vector3.one * 0.34f, null, 1f, 8, 5);
            sk.Finish("BigDish", false);
        }

        /// <summary>The wheel's axle, out from its node to the hub.</summary>
        static void SculptWheelMount(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WheelMount");
            sk.Cyl(skin.spaceTrim, new Vector3(0f, 0f, 2.2f), new Vector3(0f, 0f, 7.5f), 0.55f, 0.5f, 10);
            sk.Torus(skin.spaceHazard, new Vector3(0f, 0f, 7.2f), 0.6f, 0.1f, Quaternion.Euler(90f, 0f, 0f), 12, 4);
            sk.Finish("WheelMount", false);
        }

        /// <summary>
        /// The habitat wheel (turning about its own Z): a great ring of lit windows edged with
        /// light and banded with armour, six spokes with lit lift shafts, a hub.
        /// </summary>
        static void SculptHabWheel(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HabWheel");
            var flat = Quaternion.Euler(90f, 0f, 0f);
            sk.Torus(skin.spaceModule, Vector3.zero, 10f, 1.5f, flat, 40, 10);
            foreach (float f in new[] { -1f, 1f }) sk.Torus(skin.spaceStrip, new Vector3(0f, 0f, f * 1.5f), 10f, 0.09f, flat, 40, 4);
            sk.Torus(skin.spaceArmor, Vector3.zero, 11.5f, 0.22f, flat, 40, 5);
            sk.Cyl(skin.spaceArmor, new Vector3(0f, 0f, -1.6f), new Vector3(0f, 0f, 1.6f), 1.8f, 1.8f, 16, 0.2f);
            sk.Torus(skin.spaceStrip, new Vector3(0f, 0f, 1.62f), 1.2f, 0.08f, flat, 16, 4);
            for (int k = 0; k < 6; k++)
            {
                var spin = Quaternion.Euler(0f, 0f, k * 60f);
                var d = spin * Vector3.up;
                sk.Cyl(skin.spaceWall, d * 1.7f, d * 8.6f, 0.5f, 0.5f, 8);
                foreach (float f in new[] { -1f, 1f })
                    sk.Box(skin.spaceWindow, d * 5.2f + Vector3.forward * (f * 0.47f), new Vector3(0.3f, 2.4f, 0.1f), 0.02f, spin);
            }
            sk.Finish("HabWheel", false);
        }

        /// <summary>
        /// A shuttle (its nose toward +Z), six metres long: a white lifting body with dark cockpit
        /// glass, swept wings and a tail fin, a stripe of light down each side, two engines aglow.
        /// </summary>
        static void SculptShuttle(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Shuttle");
            sk.Sweep(skin.spaceSuit, new[] { new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, 0.4f), new Vector3(0f, -0.08f, 3.3f) }, new[]
            {
                Ke(0f, 0.8f, 0.72f, 3f), Ke(0.2f, 0.95f, 0.85f, 3f), Ke(0.62f, 0.9f, 0.8f, 2.8f), Ke(0.85f, 0.6f, 0.5f, 2.4f), Ke(1f, 0.16f, 0.14f, 2f),
            }, 12, Cap.Flat, Cap.Round, 0.4f, true, default, Vector3.right);
            sk.Ball(skin.spaceTrim, new Vector3(0f, 0.42f, 1.75f), new Vector3(1.05f, 0.5f, 1.5f), Quaternion.Euler(12f, 0f, 0f), 0.8f, 10, 5);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.spaceArmor, new Vector3(e * 1.7f, -0.25f, -1.3f), new Vector3(2.2f, 0.1f, 2.6f), 0.03f, Quaternion.Euler(0f, e * 24f, e * -4f));
                sk.Box(skin.spaceStrip, new Vector3(e * 0.93f, 0.05f, 0f), new Vector3(0.04f, 0.12f, 3.6f), 0.01f);
                sk.Cyl(skin.spaceTrim, new Vector3(e * 0.42f, 0f, -3.5f), new Vector3(e * 0.42f, 0f, -2.9f), 0.4f, 0.32f, 10);
                sk.Ball(skin.spaceStrip, new Vector3(e * 0.42f, 0f, -3.5f), new Vector3(0.62f, 0.62f, 0.2f), null, 1f, 8, 4);
            }
            sk.Box(skin.spaceArmor, new Vector3(0f, 1f, -2.3f), new Vector3(0.1f, 1.3f, 1.4f), 0.03f, Quaternion.Euler(-24f, 0f, 0f));
            sk.Finish("Shuttle", false);
        }

        /// <summary>A freighter docked nose-in to its node (its length away along +Z): a bridge with a lit band of windows, a spine carrying two rows of containers, an engine block with three glowing nozzles.</summary>
        static void SculptFreighter(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Freighter");
            sk.Sweep(skin.spaceWall, new[] { new Vector3(0f, 0f, 2.3f), new Vector3(0f, 0f, 4f), new Vector3(0f, 0f, 7f) }, new[] { Ke(0f, 0.8f, 0.8f), Ke(0.3f, 1.7f, 1.5f, 3f), Ke(1f, 1.9f, 1.6f, 3f) },
                12, Cap.Flat, Cap.Flat, 0.5f, true, default, Vector3.right);
            sk.Box(skin.spaceWindow, new Vector3(0f, 1.42f, 5.4f), new Vector3(2.4f, 0.36f, 1.5f), 0.05f);
            sk.Box(skin.spaceTrim, new Vector3(0f, 0f, 13.6f), new Vector3(1f, 1f, 13.4f), 0.05f);
            var paints = new[] { skin.spaceHazard, skin.spaceArmor, skin.spaceWall, skin.spaceArmor, skin.spaceSuit, skin.spaceHazard };
            for (int k = 0; k < 4; k++)
            foreach (float e in new[] { -1f, 1f })
                sk.Box(paints[(k * 2 + (e > 0f ? 1 : 0)) % paints.Length], new Vector3(e * 1.75f, 0f, 8.7f + k * 3.1f), new Vector3(2.4f, 2.4f, 2.8f), 0.08f);
            sk.Box(skin.spaceArmor, new Vector3(0f, 0f, 21.5f), new Vector3(4.4f, 3f, 2.6f), 0.15f);
            foreach (float x in new[] { -1.4f, 0f, 1.4f })
            {
                sk.Cyl(skin.spaceTrim, new Vector3(x, 0f, 22.7f), new Vector3(x, 0f, 23.7f), 0.45f, 0.7f, 10);
                sk.Ball(skin.spaceStrip, new Vector3(x, 0f, 23.66f), new Vector3(1.15f, 1.15f, 0.3f), null, 1f, 8, 4);
            }
            sk.Finish("Freighter", false);
        }

        /// <summary>The reactor off its node: a glowing core in a cage of armoured rings, four white radiator fins with lit edges standing out from it.</summary>
        static void SculptReactor(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Reactor");
            sk.Cyl(skin.spaceTrim, new Vector3(0f, 0f, 2.2f), new Vector3(0f, 0f, 3.4f), 0.7f, 1.2f, 10);
            sk.Cyl(skin.spaceScreen, new Vector3(0f, 0f, 3.4f), new Vector3(0f, 0f, 10.4f), 1.25f, 1.25f, 14);
            for (int k = 0; k < 5; k++) sk.Torus(skin.spaceArmor, new Vector3(0f, 0f, 3.6f + k * 1.65f), 1.9f, 0.2f, Quaternion.Euler(90f, 0f, 0f), 18, 5);
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0f, 0f, k * 90f + 45f);
                sk.Cyl(skin.spaceArmor, q * new Vector3(1.9f, 0f, 3.4f), q * new Vector3(1.9f, 0f, 10.4f), 0.14f, 0.14f, 5);
                sk.Box(skin.spaceSuit, q * new Vector3(4.9f, 0f, 6.9f), new Vector3(5.6f, 0.07f, 5.4f), 0.01f, q);
                sk.Box(skin.spaceStrip, q * new Vector3(7.75f, 0f, 6.9f), new Vector3(0.1f, 0.1f, 5.4f), 0.01f, q);
            }
            sk.Ball(skin.spaceArmor, new Vector3(0f, 0f, 10.6f), new Vector3(3.2f, 3.2f, 2.2f), null, 1f, 12, 8);
            sk.Finish("Reactor", false);
        }

        // ---------------- Adrift ----------------

        /// <summary>An asteroid, a couple of metres across: a lumpy rock, knobbed all over.</summary>
        static void SculptAsteroid(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "Asteroid" + variant);
            var rng = new System.Random(600 + variant * 23);
            float R() => (float)rng.NextDouble();
            sk.Ball(skin.spaceRock, Vector3.zero, new Vector3(2f, 1.6f + variant * 0.15f, 1.75f), Quaternion.Euler(R() * 360f, R() * 360f, 0f), 0.85f, 12, 8);
            for (int k = 0; k < 6; k++)
            {
                var d = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized;
                float s = 0.7f + R() * 0.7f;
                sk.Ball(skin.spaceRock, d * (0.55f + R() * 0.25f), new Vector3(s, s * (0.7f + R() * 0.3f), s * (0.8f + R() * 0.3f)), Quaternion.Euler(R() * 360f, R() * 360f, 0f), 0.85f, 9, 6);
            }
            sk.Finish("Asteroid", false);
        }

        /// <summary>A satellite: a body wrapped in gold foil between two solar panels, a dish, a whip aerial with a light at its tip.</summary>
        static void SculptSatellite(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Satellite");
            sk.Box(skin.spaceVisor, Vector3.zero, new Vector3(1.1f, 1.1f, 1.6f), 0.06f);
            sk.Cyl(skin.spacePipe, new Vector3(-2.3f, 0f, 0f), new Vector3(2.3f, 0f, 0f), 0.04f, 0.04f, 5);
            foreach (float e in new[] { -1f, 1f })
                sk.Box(skin.spaceSolar, new Vector3(e * 2.5f, 0f, 0f), new Vector3(3.2f, 0.04f, 1.25f), 0.01f, Quaternion.Euler(20f, 0f, 0f), 2, 0.3f);
            sk.Cyl(skin.spaceTrim, new Vector3(0f, 0f, 0.8f), new Vector3(0f, 0f, 1.2f), 0.07f, 0.07f, 5);
            sk.Ball(skin.spaceSuit, new Vector3(0f, 0f, 1.3f), new Vector3(1.3f, 1.3f, 0.3f), null, 1f, 12, 4);
            sk.Cyl(skin.spacePipe, new Vector3(0.3f, 0.55f, -0.4f), new Vector3(0.5f, 1.7f, -0.6f), 0.015f, 0.01f, 4);
            sk.Ball(skin.spaceStrip, new Vector3(0.5f, 1.72f, -0.6f), Vector3.one * 0.12f, null, 1f, 6, 4);
            sk.Finish("Satellite", false);
        }

        /// <summary>A ringed planet (one unit in radius, placed far off and huge): a mottled world inside two flat rings, one bright and one dusky.</summary>
        static void SculptRingedPlanet(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "RingedPlanet");
            sk.Ball(skin.spaceRock, Vector3.zero, Vector3.one * 2f, null, 1f, 28, 18);
            System.Func<float, float, Vector3> Ring(float inner, float outer) => (s, t) =>
            {
                float a = s * Mathf.PI * 2f, r = Mathf.Lerp(inner, outer, t);
                return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            };
            sk.Grid(skin.spaceSuit, 56, 2, Ring(1.35f, 1.75f), true, true);
            sk.Grid(skin.spaceRock, 56, 2, Ring(1.82f, 2.15f), true, true);
            sk.Finish("RingedPlanet", false);
        }
    }
}
