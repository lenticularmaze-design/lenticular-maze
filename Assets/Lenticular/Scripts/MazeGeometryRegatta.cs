using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // Regatta day on the Hydro Race's lake.
    //
    // Round the course: a great inflatable start arch on its pontoons, a spectators' barge under
    // parasols, and big marks at the corners of an outer circuit where three powerboats race
    // nose to tail, spray flying. Further out yachts lie at anchor, sailing boats beat round the
    // lake under spinnakers in bright colours, a boat tows a parasail, a pod of dolphins leaps,
    // gulls wheel and a seaplane circles. There are sandy islands (palms, a beach bar, parasols),
    // rock stacks and a striped lighthouse with its keeper's cottage; and on the far shore a
    // harbour town climbs a green hill behind its quay: white houses under terracotta roofs, a
    // church with a dome in the dimension's colour, boats moored along the piers.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): everything fixed is sculpted and combined once
    // per maze size and shared by every dimension; whatever moves is each dimension's own.
    public static partial class MazeGeometry
    {
        /// <summary>The powerboats' circuit: a rounded square outside the course, a mark at each corner.</summary>
        /// <summary>The parasail boat's circle round the edge of the lake.</summary>
        static float HydroParasailCircle(MazeLayout maze) => ViewReach(maze) + 7f;
        static Vector3[] HydroCircuit(MazeLayout maze) => PathLoop.RoundedRect(maze.HalfExtent + 15f, maze.HalfExtent + 15f, 10f, 0.06f);
        /// <summary>The circles the sailing boats keep to (two boats on each, opposite each other).</summary>
        static List<float> HydroSailCircles(MazeLayout maze)
        {
            var list = new List<float>();
            // (Starting 27 m out past the maze's edge zone: clear of the racing boats swinging wide through the corners on the passing line.)
            for (float r = maze.HalfExtent * 1.45f + 28f; r <= ViewReach(maze) - 4f && list.Count < 3; r += 12f) list.Add(r);
            if (list.Count == 0) list.Add(maze.HalfExtent * 1.45f + 28f);
            return list;
        }
        /// <summary>Where the dolphins play (a patch of open water kept clear), and how wide their circle is.</summary>
        static Vector3 HydroDolphinsAt(MazeLayout maze) => new Vector3(-(maze.HalfExtent + 6.2f), 0f, maze.HalfExtent * 0.3f);   // (beside the course, inside the powerboats' circuit)
        const float HydroDolphinCircle = 4.2f;

        /// <summary>The lake and the far shore (shared), and everything that moves on it (this dimension's own).</summary>
        public static void AddHydroOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "HydroRegatta";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildRegatta(temp, maze, skin));
                float half = maze.HalfExtent, reach = ViewReach(maze);
                var rng = new System.Random(maze.size * 37 + 11);
                float R() => (float)rng.NextDouble();

                // The sun glinting on the water.
                if (cache.motes == null)
                {
                    var at = new List<Vector3>();
                    int count = CountFor(half + 2f, reach + 20f, 0.5f, 160, 1500);
                    for (int k = 0; k < count; k++)
                        at.Add(Radial(R() * Mathf.PI * 2f) * Mathf.Lerp(half + 2f, reach + 20f, Mathf.Sqrt(R())) + Vector3.up * (0.05f + R() * 0.15f));
                    cache.motes = MoteField(at, 59, 0.08f, 0.26f, 0.05f, 0.4f);
                }
                AddMotes(parent, "Glints", cache.motes, skin.hydroLamp, 0.5f, layer);

                var life = new GameObject("RegattaLife") { layer = layer }.transform;
                life.SetParent(parent, false);
                Transform Mover(string name, float scale = 1f)
                {
                    var t = new GameObject(name) { layer = layer }.transform;
                    t.SetParent(life, false);
                    t.localScale = Vector3.one * scale;
                    return t;
                }

                // Three powerboats racing round the outer circuit (RaceBoats): weaving, running side by side,
                // swapping the lead now and then; each throwing up a long, foaming wake behind it.
                var boatPaints = new[] { skin.hydroMark, skin.hydroRed, skin.raceYellow };
                var race = RaceBoats.For(HydroCircuit(maze));
                for (int k = 0; k < 3; k++)
                {
                    var boat = Mover("Powerboat");
                    SculptHydroPowerboat(boat, skin, boatPaints[k]);
                    LayerAll(boat, layer);
                    var drive = boat.gameObject.AddComponent<RaceBoatDriver>();
                    drive.race = race; drive.slot = k; drive.startU = -k * 15f;   // (nose to tail, clear of each other's spray)
                    drive.bob = 0.1f; drive.bobSpeed = 5f + k; drive.roll = 3f;
                    var wake = boat.gameObject.AddComponent<WakeTrail>();
                    wake.stern = 3.1f; wake.width = 1.1f; wake.spread = 4.5f; wake.seconds = 2.6f; wake.strength = 1f;
                }
                // Sailing boats beating round the lake, two to a circle, their spinnakers in bright colours.
                var sails = new[] { skin.hydroMark, skin.hydroRed, skin.raceYellow, skin.raceBlue, skin.raceOrange, skin.hydroMark };
                var circles = HydroSailCircles(maze);
                for (int k = 0; k < circles.Count * 2; k++)
                {
                    float r = circles[k / 2];
                    var boat = Mover("Sailboat", 0.95f + (k % 3) * 0.08f);
                    SculptHydroSailboat(boat, skin, sails[k % sails.Length]);
                    LayerAll(boat, layer);
                    var run = boat.gameObject.AddComponent<PathLoop>();
                    run.points = PathLoop.Circle(r, 0.05f, 72);
                    run.speed = (k / 2) % 2 == 0 ? 2.4f : -2.1f;
                    run.offset = (k % 2) * Mathf.PI * r + (k / 2) * 17f;
                    run.bob = 0.12f; run.bobSpeed = 1.3f; run.roll = 3f; run.heel = run.speed > 0f ? -9f : 9f;
                    // (Just cruising: a small, gentle wake.)
                    var wake = boat.gameObject.AddComponent<WakeTrail>();
                    wake.stern = 4f; wake.width = 0.8f; wake.spread = 1.3f; wake.seconds = 5f; wake.strength = 0.45f;
                }
                // A boat towing a parasail round the edge of the lake.
                {
                    var tow = Mover("ParasailBoat");
                    SculptHydroParasail(tow, skin);
                    LayerAll(tow, layer);
                    var run = tow.gameObject.AddComponent<PathLoop>();
                    run.points = PathLoop.Circle(HydroParasailCircle(maze), 0.05f, 72); run.speed = -7.5f; run.offset = 40f; run.bob = 0.08f; run.bobSpeed = 4f;
                    var wake = tow.gameObject.AddComponent<WakeTrail>();
                    wake.stern = 2.7f; wake.width = 0.8f; wake.spread = 2f; wake.seconds = 3f; wake.strength = 0.55f;
                }
                // A pod of dolphins leaping and diving in a ring.
                for (int k = 0; k < 3; k++)
                {
                    var dolphin = Mover("Dolphin", 0.9f + k * 0.1f);
                    SculptHydroDolphin(dolphin, skin);
                    LayerAll(dolphin, layer);
                    var leap = dolphin.gameObject.AddComponent<OrbitDrift>();
                    leap.centre = HydroDolphinsAt(maze) + Vector3.down * 0.55f;
                    leap.radius = HydroDolphinCircle; leap.speed = 3f / leap.radius;
                    leap.phase = k == 0 ? 0f : k == 1 ? 2.6f : 4.9f; leap.bob = 1.25f; leap.bobSpeed = 2f;   // (spread round the ring, and out of step)
                    leap.faceTravel = true; leap.pitch = true;
                }
                // Gulls wheeling; a seaplane circling high over it all.
                for (int k = 0; k < 6; k++)
                {
                    var gull = Mover("Gull", 1.5f + R() * 0.5f);
                    SculptHydroGull(gull, skin, k);
                    LayerAll(gull, layer);
                    var wheel = gull.gameObject.AddComponent<OrbitDrift>();
                    wheel.centre = Radial(R() * Mathf.PI * 2f) * Mathf.Lerp(half + 10f, reach, R()) + Vector3.up * (22f + R() * 8f);   // (above the sails and the parasail)
                    wheel.radius = 6f + R() * 9f;
                    wheel.speed = (k % 2 == 0 ? 1f : -1f) * (4.5f + R() * 2f) / wheel.radius;
                    wheel.phase = R() * 6.28f; wheel.bob = 1.2f; wheel.bobSpeed = 0.3f + R() * 0.2f;
                    wheel.faceTravel = true; wheel.bank = wheel.speed > 0f ? 16f : -16f;
                    wheel.keepClear = true; wheel.size = 1.6f;   // (over the scenery and the other gulls, never through them)
                }
                var plane = Mover("Seaplane");
                SculptHydroSeaplane(plane, skin);
                LayerAll(plane, layer);
                var fly = plane.gameObject.AddComponent<OrbitDrift>();
                fly.centre = Vector3.up * 36f; fly.radius = reach + 22f; fly.speed = 24f / fly.radius;
                fly.phase = 1f; fly.bob = 2f; fly.bobSpeed = 0.2f; fly.faceTravel = true; fly.bank = 12f;
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildRegatta(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(1971);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, near = half * 1.45f, reach = ViewReach(maze);
            var space = new Spacing();

            // Kept clear: the powerboats' circuit, the sailing boats' circles, the dolphins' patch.
            var circuit = HydroCircuit(maze);
            for (int i = 0; i < circuit.Length; i++) ReserveBar(space, circuit[i] + (circuit[i] - Vector3.zero).normalized * 2.5f, circuit[(i + 1) % circuit.Length] + (circuit[(i + 1) % circuit.Length] - Vector3.zero).normalized * 2.5f, 6.5f);   // (both racing lines, the passing line outside)
            // (Wide enough that nothing still on the water reaches into a boat's way: an island's palms, jetty and
            // beach bar stand out beyond the island itself. Nothing out there may be passed through: user's rule.)
            foreach (float r in HydroSailCircles(maze))
            {
                int n = Mathf.CeilToInt(r * Mathf.PI * 2f / 5f);
                for (int i = 0; i < n; i++) space.Add(Radial(i * Mathf.PI * 2f / n) * r, 7.5f);
            }
            // The parasail boat's circle too (the boat, its tow line and the rider coming down over the water behind it).
            {
                float r = HydroParasailCircle(maze);
                int n = Mathf.CeilToInt(r * Mathf.PI * 2f / 5f);
                for (int i = 0; i < n; i++) space.Add(Radial(i * Mathf.PI * 2f / n) * r, 7.5f);
            }
            Reserve(space, HydroDolphinsAt(maze), HydroDolphinCircle + 1.5f);

            // By the course: the start arch on one side, the spectators' barge on another, a mark at each corner of the circuit.
            PlaceShape(Frozen("HydroArch", r => SculptHydroArch(r, skin)), parent, new Vector3(0f, 0f, half + 7.5f), Quaternion.identity, Vector3.one, true);
            Reserve(space, new Vector3(0f, 0f, half + 7.5f), 8.5f);
            PlaceShape(Frozen("HydroBarge", r => SculptHydroBarge(r, skin)), parent, new Vector3(half + 8f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
            Reserve(space, new Vector3(half + 8f, 0f, 0f), 7f);
            var mark = Frozen("HydroMark", r => SculptHydroMark(r, skin));
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                var p = new Vector3(sx * (half + 9.5f), 0f, sz * (half + 9.5f));
                PlaceShape(mark, parent, p, Quaternion.identity, Vector3.one, true);
                space.Add(p, 1.6f);
            }

            // The lighthouse on its rock at the foot of the far shore, off one corner. (Out on the lake it stood
            // in the sailing boats' way: every ring of open water out there is somebody's course.)
            var lh = new Vector3(1f, 0f, -1f).normalized * (Mathf.Max(reach + 30f, 96f) - 3f);
            PlaceShape(Frozen("HydroLighthouse", r => SculptHydroLighthouse(r, skin)), parent, lh, Quaternion.LookRotation(-lh.normalized), Vector3.one, true);
            Reserve(space, lh, 9f);

            // Islands: sand, palms; the bigger ones with a beach bar and parasols.
            var islets = new[] { Frozen("HydroIslet", r => SculptHydroIslet(r, skin, 0)), Frozen("HydroIslet", r => SculptHydroIslet(r, skin, 1)) };
            int islands = CountFor(near + 12f, Mathf.Max(reach, near + 40f), 0.05f, 7);
            for (int k = 0; k < islands; k++)
            {
                int kind = k % 3 == 0 ? 1 : 0;
                float s = 0.85f + R() * 0.4f, r = (kind == 1 ? 9.5f : 6.5f) * s;
                if (!space.OnRing(rng, near + 12f, Mathf.Max(reach, near + 40f), r, out var pos, angle: (k + R() * 0.6f) / islands * Mathf.PI * 2f, gap: 1.5f, grow: 1f)) continue;
                PlaceShape(islets[kind], parent, pos, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s, true);
            }
            var rocks = Frozen("HydroRocks", r => SculptHydroRocks(r, skin));
            int stacks = CountFor(half + 10f, reach + 10f, 0.03f, 5);
            for (int k = 0; k < stacks; k++)
            {
                float s = 0.7f + R() * 0.9f;
                if (space.OnRing(rng, half + 10f, reach + 10f, 3.4f * s, out var pos, gap: 1.2f, square: half + 10f))
                    PlaceShape(rocks, parent, pos, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s);
            }
            // Yachts at anchor: motor cruisers, and sailing yachts with their sails stowed.
            var yachts = new[] { Frozen("HydroYacht", r => SculptHydroYacht(r, skin, 0)), Frozen("HydroYacht", r => SculptHydroYacht(r, skin, 1)) };
            int moored = CountFor(half + 8f, Mathf.Max(near + 20f, reach - 6f), 0.055f, 7);
            for (int k = 0; k < moored; k++)
            {
                float s = 0.85f + R() * 0.35f;
                if (space.OnRing(rng, half + 8f, Mathf.Max(near + 20f, reach - 6f), 5.6f * s, out var pos, gap: 1.5f, grow: 1f, square: half + 13f))
                    PlaceShape(yachts[k % 2], parent, pos, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s, true);
            }
            // Marker buoys bobbing on the open water, red or white.
            var buoys = new[] { Frozen("HydroBuoy", r => SculptHydroBuoy(r, skin, skin.hydroRed)), Frozen("HydroBuoy", r => SculptHydroBuoy(r, skin, skin.hydroWhite)) };
            int buoyCount = CountFor(half + 3f, reach, 0.09f, 16);
            for (int k = 0; k < buoyCount; k++)
                if (space.OnRing(rng, half + 3f, reach, 0.7f, out var pos, gap: 1f, square: half + 3f))
                    PlaceShape(buoys[k % 3 == 0 ? 1 : 0], parent, pos, Quaternion.Euler((R() - 0.5f) * 10f, R() * 360f, (R() - 0.5f) * 10f), Vector3.one);

            // The far shore: a harbour town on its hill to the south, green hills and cliffs the rest of the way round, clouds above.
            float shore = Mathf.Max(reach + 30f, 96f);
            PlaceShape(Frozen("HydroTown", r => SculptHydroTown(r, skin)), parent, new Vector3(0f, 0f, -shore), Quaternion.identity, Vector3.one, true);
            for (int k = 0; k < 14; k++)
            {
                float angle = (k + R() * 0.6f) / 14f * Mathf.PI * 2f;
                var dir = Radial(angle);
                if (dir.z < -0.72f) continue;                                           // (the town has that stretch of shore)
                var pos = dir * (shore + 22f + R() * 34f) + Vector3.down * 3f;
                Prop("Hill", parent, LabBall, pos, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(48f + R() * 32f, 15f + R() * 13f, 32f + R() * 22f), skin.hydroGrass, false);
                if (k % 2 == 0)
                    PlaceShape(rocks, parent, dir * (shore + 2f + R() * 6f), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(3f, 2.4f + R() * 1.6f, 3f));   // a cliff at the water's edge
            }
            var clouds = new[] { Frozen("Cloud", r => SculptCloud(r, skin, 0)), Frozen("Cloud", r => SculptCloud(r, skin, 1)) };
            for (int k = 0; k < 11; k++)
                PlaceShape(clouds[k % 2], parent, Radial((k + R() * 0.8f) / 11f * Mathf.PI * 2f) * (130f + R() * 140f) + Vector3.up * (75f + R() * 40f), Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (1f + R() * 1.3f));
        }

        // ---------------- Boats (each with its bow toward +Z) ----------------

        /// <summary>A boat's hull from stern to bow along Z, sitting in the water: beamy amidships, drawn to a point at the bow.</summary>
        static void HydroHull(Sculpt sk, Material mat, float length, float beam, float depth, float y = 0.25f)
        {
            sk.Sweep(mat, new[] { new Vector3(0f, y, -length / 2f), new Vector3(0f, y, length * 0.1f), new Vector3(0f, y + depth * 0.12f, length / 2f) }, new[]
            {
                Ke(0f, beam * 0.42f, depth * 0.5f, 3f), Ke(0.35f, beam * 0.5f, depth * 0.55f, 3f), Ke(0.7f, beam * 0.4f, depth * 0.5f, 2.6f), Ke(1f, 0.05f, depth * 0.3f, 2f),
            }, 10, Cap.Flat, Cap.Round, 0.8f, true, default, Vector3.right);
        }

        /// <summary>
        /// A yacht at anchor. 0: a white motor cruiser, eleven metres long, with a cabin, a
        /// flybridge, a radar arch and a stripe and ensign in the dimension's colour. 1: a sailing
        /// yacht with its mainsail rolled on the boom.
        /// </summary>
        static void SculptHydroYacht(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "HydroYacht" + variant);
            HydroHull(sk, skin.hydroHull, variant == 0 ? 11f : 9.5f, variant == 0 ? 3.3f : 2.8f, 1.4f);
            float len = variant == 0 ? 11f : 9.5f;
            foreach (float e in new[] { -1f, 1f })
                sk.Box(skin.hydroMark, new Vector3(e * (variant == 0 ? 1.56f : 1.32f), 0.5f, -0.6f), new Vector3(0.04f, 0.16f, len * 0.6f), 0.01f);
            sk.Box(skin.hydroWood, new Vector3(0f, 0.93f, -0.4f), new Vector3(variant == 0 ? 2.7f : 2.2f, 0.06f, len * 0.74f), 0.02f, null, 2, 0.5f);
            if (variant == 0)
            {
                sk.Ball(skin.hydroHull, new Vector3(0f, 1.55f, -0.3f), new Vector3(2.5f, 1.4f, 5f), null, 0.5f, 10, 6);
                sk.Box(skin.hydroGlass, new Vector3(0f, 1.62f, -0.3f), new Vector3(2.56f, 0.5f, 3.9f), 0.05f);
                sk.Box(skin.hydroHull, new Vector3(0f, 2.3f, -0.9f), new Vector3(2.2f, 0.12f, 3f), 0.04f);
                sk.Box(skin.hydroGlass, new Vector3(0f, 2.62f, 0.5f), new Vector3(1.9f, 0.5f, 0.06f), 0.02f, Quaternion.Euler(-24f, 0f, 0f));
                foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.hydroHull, new Vector3(e * 1f, 2.3f, -2.2f), new Vector3(e * 0.8f, 3.5f, -2.6f), 0.07f, 0.06f, 5);
                sk.Box(skin.hydroHull, new Vector3(0f, 3.5f, -2.6f), new Vector3(1.8f, 0.1f, 0.5f), 0.03f);
                sk.Ball(skin.hydroWhite, new Vector3(0f, 3.72f, -2.6f), new Vector3(0.5f, 0.3f, 0.5f), null, 1f, 8, 4);
                sk.Cyl(skin.hydroRope, new Vector3(0f, 0.95f, -5.2f), new Vector3(0f, 2.4f, -5.6f), 0.025f, 0.025f, 4);
                sk.Box(skin.hydroMark, new Vector3(0f, 2.1f, -5.95f), new Vector3(0.03f, 0.5f, 0.8f), 0.005f);
            }
            else
            {
                sk.Ball(skin.hydroHull, new Vector3(0f, 1.25f, 0.2f), new Vector3(1.9f, 0.9f, 3.6f), null, 0.6f, 10, 5);
                sk.Box(skin.hydroGlass, new Vector3(0f, 1.3f, 0.2f), new Vector3(1.94f, 0.26f, 2.6f), 0.04f);
                sk.Cyl(skin.hydroWhite, new Vector3(0f, 0.9f, 1f), new Vector3(0f, 12f, 0.9f), 0.08f, 0.05f, 6);
                sk.Cyl(skin.hydroWhite, new Vector3(0f, 2.1f, 0.9f), new Vector3(0f, 2f, -3.4f), 0.06f, 0.05f, 6);
                sk.Cyl(skin.hydroMark, new Vector3(0f, 2.24f, 0.7f), new Vector3(0f, 2.14f, -3.2f), 0.17f, 0.14f, 8);                      // the sail, rolled on the boom under its cover
                sk.Cyl(skin.hydroRope, new Vector3(0f, 11.9f, 0.9f), new Vector3(0f, 1f, 4.5f), 0.015f, 0.015f, 3);
                sk.Cyl(skin.hydroRope, new Vector3(0f, 11.9f, 0.9f), new Vector3(0f, 1f, -4.5f), 0.015f, 0.015f, 3);
            }
            sk.Finish("HydroYacht", true);
        }

        /// <summary>
        /// A sailing boat under way: a white hull, a tall mast, a full white mainsail and a
        /// bellying spinnaker in its own colour, foam at its stern. (Its fixed parts keep to paints
        /// no spinnaker has: one mesh serves every colour.)
        /// </summary>
        static void SculptHydroSailboat(Transform root, Skin skin, Material sail)
        {
            var sk = Sculpt.Begin(root, "HydroSailboat");
            HydroHull(sk, skin.hydroHull, 8.6f, 2.6f, 1.3f);
            sk.Box(skin.hydroWood, new Vector3(0f, 0.9f, -0.3f), new Vector3(2f, 0.06f, 6.2f), 0.02f, null, 2, 0.5f);
            sk.Ball(skin.hydroHull, new Vector3(0f, 1.15f, 0.1f), new Vector3(1.7f, 0.8f, 3f), null, 0.6f, 8, 5);
            sk.Cyl(skin.hydroRope, new Vector3(0f, 0.9f, 0.9f), new Vector3(0f, 11.5f, 0.8f), 0.08f, 0.05f, 6);
            sk.Cyl(skin.hydroRope, new Vector3(0f, 2f, 0.8f), new Vector3(0.5f, 1.9f, -3.4f), 0.06f, 0.05f, 6);
            // The mainsail: a tall triangle from mast to boom, full of wind.
            sk.Grid(skin.hydroWhite, 6, 6, (s, t) =>
            {
                float width = (1f - t) * 4.1f * s;
                return new Vector3(0.12f * width + Mathf.Sin(s * Mathf.PI) * (1f - t) * 0.55f, 2.15f + t * 9.1f, 0.75f - width);
            }, false, true);
            // The spinnaker: a great bellying sail before the mast.
            sk.Grid(sail, 8, 6, (s, t) =>
            {
                float half = Mathf.Sin(t * Mathf.PI * 0.86f + 0.2f) * 2.5f, a = (s - 0.5f) * 2f;
                return new Vector3(a * half, 2f + t * 8.6f, 1.6f + Mathf.Cos(a * 1.25f) * (1.5f + Mathf.Sin(t * Mathf.PI) * 1.6f));
            }, false, true);
            sk.Finish("HydroSailboat", true);
        }

        /// <summary>
        /// A racing powerboat, six metres long, in its own paint: a pointed hull with a white deck
        /// stripe, a windscreen, twin outboards and a rear wing; a rooster tail of spray and a
        /// spreading wake behind it. (Its fixed parts keep to paints no boat is given.)
        /// </summary>
        static void SculptHydroPowerboat(Transform root, Skin skin, Material paint)
        {
            var sk = Sculpt.Begin(root, "HydroPowerboat");
            HydroHull(sk, paint, 6.2f, 2.1f, 0.9f, 0.3f);
            sk.Box(skin.hydroWhite, new Vector3(0f, 0.74f, 0.6f), new Vector3(0.5f, 0.03f, 4.4f), 0.01f);
            sk.Ball(skin.hydroGlass, new Vector3(0f, 0.86f, -0.5f), new Vector3(1.2f, 0.6f, 1.6f), null, 0.8f, 8, 5);
            sk.Ball(skin.hydroWhite, new Vector3(0f, 1.08f, -0.9f), Vector3.one * 0.3f, null, 1f, 6, 4);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.hydroRubber, new Vector3(e * 0.4f, 0.75f, -3.1f), new Vector3(0.32f, 0.8f, 0.5f), 0.08f);
                sk.Box(skin.hydroRubber, new Vector3(e * 0.8f, 1.15f, -2.6f), new Vector3(0.04f, 0.5f, 0.5f), 0.01f);
            }
            sk.Box(skin.hydroRubber, new Vector3(0f, 1.4f, -2.6f), new Vector3(1.7f, 0.05f, 0.5f), 0.01f);
            // The rooster tail: spray thrown up behind the engines, arching over and falling.
            sk.Sweep(skin.hydroFoam, Sculpt.Curve(4, new Vector3(0f, 0.1f, -3.3f), new Vector3(0f, 1.1f, -4.3f), new Vector3(0f, 1.25f, -5.4f), new Vector3(0f, 0.1f, -6.6f)),
                new[] { Ke(0f, 0.25f, 0.1f), Ke(0.4f, 0.5f, 0.16f), Ke(0.8f, 0.34f, 0.1f), Ke(1f, 0.08f, 0.04f) }, 6, Cap.Round, Cap.Round, 0.8f, true, default, Vector3.right);
            sk.Finish("HydroPowerboat", true);
        }

        /// <summary>A speedboat towing a parasail: the white boat, the long tow line, and the canopy high behind it in the dimension's colour with a rider hanging under it.</summary>
        static void SculptHydroParasail(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroParasail");
            HydroHull(sk, skin.hydroHull, 5.4f, 2f, 0.9f, 0.3f);
            sk.Ball(skin.hydroGlass, new Vector3(0f, 0.9f, 0.2f), new Vector3(1.3f, 0.55f, 1.4f), null, 0.8f, 8, 5);
            var rider = new Vector3(0f, 12.5f, -21f);
            sk.Cyl(skin.hydroRope, new Vector3(0f, 0.8f, -2.4f), rider, 0.02f, 0.02f, 3);
            sk.Ball(skin.hydroRed, rider, new Vector3(0.4f, 0.8f, 0.4f), null, 1f, 6, 4);
            sk.Ball(skin.hydroMark, rider + new Vector3(0f, 5.2f, -1.6f), new Vector3(6.4f, 3.6f, 4.6f), Quaternion.Euler(-24f, 0f, 0f), 1f, 12, 5, 15f, 90f);
            foreach (float e in new[] { -1f, 1f })
                sk.Cyl(skin.hydroRope, rider + Vector3.up * 0.4f, rider + new Vector3(e * 2.9f, 5.3f, -1.4f), 0.012f, 0.012f, 3);
            sk.Finish("HydroParasail", true);
        }

        // ---------------- Wildlife and the seaplane (each with its nose toward +Z) ----------------

        /// <summary>
        /// A gull: a white body, long narrow wings with grey tips held in a shallow M, a yellow bill. The
        /// wings are hinged at the shoulders, and it flaps now and then between long glides (WingBeat;
        /// "seed" gives each bird its own times).
        /// </summary>
        static void SculptHydroGull(Transform root, Skin skin, int seed = 0)
        {
            var sk = Sculpt.Begin(root, "HydroGull");
            sk.Ball(skin.hydroWhite, Vector3.zero, new Vector3(0.16f, 0.15f, 0.46f), null, 1f, 6, 4);
            sk.Ball(skin.hydroWhite, new Vector3(0f, 0.03f, 0.24f), Vector3.one * 0.12f, null, 1f, 6, 4);
            sk.Cyl(skin.raceYellow, new Vector3(0f, 0.02f, 0.29f), new Vector3(0f, 0f, 0.38f), 0.02f, 0.005f, 4);
            sk.Box(skin.hydroWhite, new Vector3(0f, 0f, -0.3f), new Vector3(0.14f, 0.015f, 0.2f), 0.005f);
            sk.Finish("HydroGull", false);
            var wings = new Transform[2];
            foreach (float e in new[] { -1f, 1f })
            {
                var shoulder = new Vector3(e * 0.05f, 0f, 0.02f);
                var wing = new GameObject(e < 0f ? "WingL" : "WingR").transform;
                wing.SetParent(root, false);
                wing.localPosition = shoulder;
                var ws = Sculpt.Begin(wing, e < 0f ? "HydroGullWingL" : "HydroGullWingR");
                var inner = Quaternion.Euler(0f, 0f, e * 16f);
                ws.Box(skin.hydroWhite, inner * new Vector3(e * 0.25f, 0f, 0.02f) - shoulder, new Vector3(0.46f, 0.02f, 0.17f), 0.006f, inner);
                var wrist = inner * new Vector3(e * 0.46f, 0f, 0.02f);
                var outer = Quaternion.Euler(0f, e * 14f, e * -8f);
                ws.Box(skin.hydroRope, wrist + outer * new Vector3(e * 0.26f, 0f, -0.03f) - shoulder, new Vector3(0.52f, 0.015f, 0.12f), 0.005f, outer);
                ws.Finish(e < 0f ? "HydroGullWingL" : "HydroGullWingR", false);
                wings[e < 0f ? 0 : 1] = wing;
            }
            var beat = root.gameObject.AddComponent<WingBeat>();
            beat.left = wings[0]; beat.right = wings[1]; beat.seed = seed;
            beat.rate = 2.8f; beat.swing = 36f; beat.flapFor = new Vector2(1.2f, 3.2f); beat.soarFor = new Vector2(2.5f, 7f);
        }

        /// <summary>A dolphin, two and a half metres long, arched as it leaps: a beak, a dorsal fin, flippers and tail flukes.</summary>
        static void SculptHydroDolphin(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroDolphin");
            Material hide = skin.prisonConcrete;
            sk.Sweep(hide, Sculpt.Curve(4, new Vector3(0f, -0.22f, -1.2f), new Vector3(0f, 0.04f, -0.4f), new Vector3(0f, 0.04f, 0.4f), new Vector3(0f, -0.14f, 1.05f)),
                new[] { Kr(0f, 0.05f), Kr(0.2f, 0.16f), Kr(0.55f, 0.27f), Kr(0.85f, 0.2f), Kr(1f, 0.09f) }, 8, Cap.Round, Cap.Round, 0.2f, true);
            sk.Cyl(hide, new Vector3(0f, -0.15f, 1.05f), new Vector3(0f, -0.2f, 1.36f), 0.07f, 0.03f, 6);
            sk.Box(hide, new Vector3(0f, 0.36f, -0.05f), new Vector3(0.04f, 0.3f, 0.34f), 0.015f, Quaternion.Euler(-28f, 0f, 0f));
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Ball(hide, new Vector3(e * 0.22f, -0.28f, -1.3f), new Vector3(0.4f, 0.05f, 0.26f), Quaternion.Euler(0f, e * 26f, 0f), 1f, 6, 3);
                sk.Ball(hide, new Vector3(e * 0.3f, -0.16f, 0.45f), new Vector3(0.34f, 0.04f, 0.16f), Quaternion.Euler(0f, e * -30f, e * -24f), 1f, 6, 3);
            }
            sk.Finish("HydroDolphin", false);
        }

        /// <summary>A red seaplane: a high white wing, twin floats on struts, a spinning propeller's blur.</summary>
        static void SculptHydroSeaplane(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroSeaplane");
            sk.Sweep(skin.hydroRed, new[] { new Vector3(0f, 0f, -3.4f), new Vector3(0f, 0f, 3.2f) }, new[] { Kr(0f, 0.14f), Kr(0.35f, 0.6f), Kr(0.75f, 0.68f), Kr(1f, 0.32f) }, 8, Cap.Round, Cap.Round, 0.9f, true);
            sk.Ball(skin.hydroGlass, new Vector3(0f, 0.42f, 1.1f), new Vector3(0.95f, 0.6f, 1.5f), null, 0.8f, 8, 4);
            sk.Box(skin.hydroWhite, new Vector3(0f, 0.86f, 0.9f), new Vector3(10.4f, 0.12f, 1.6f), 0.05f);
            sk.Box(skin.hydroWhite, new Vector3(0f, 0.2f, -3.1f), new Vector3(3.4f, 0.08f, 0.9f), 0.03f);
            sk.Box(skin.hydroRed, new Vector3(0f, 0.75f, -3.2f), new Vector3(0.08f, 1.2f, 1f), 0.03f, Quaternion.Euler(-16f, 0f, 0f));
            sk.Ball(skin.hydroWhite, new Vector3(0f, 0f, 3.3f), new Vector3(0.36f, 0.36f, 0.5f), null, 1f, 6, 4);
            sk.Box(skin.hydroRubber, new Vector3(0f, 0f, 3.36f), new Vector3(0.14f, 2f, 0.04f), 0.01f, Quaternion.Euler(0f, 0f, 30f));
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Sweep(skin.hydroWhite, new[] { new Vector3(e * 1.3f, -1.45f, -2.2f), new Vector3(e * 1.3f, -1.4f, 2.6f) }, new[] { Kr(0f, 0.1f), Kr(0.3f, 0.32f), Kr(0.8f, 0.3f), Kr(1f, 0.06f) }, 6, Cap.Round, Cap.Round, 1f, true);
                foreach (float z in new[] { -0.6f, 1.2f }) sk.Cyl(skin.hydroRope, new Vector3(e * 0.5f, -0.3f, z), new Vector3(e * 1.3f, -1.2f, z), 0.04f, 0.04f, 4);
                sk.Cyl(skin.hydroRope, new Vector3(e * 0.5f, 0.1f, 0.9f), new Vector3(e * 2.6f, 0.82f, 0.9f), 0.03f, 0.03f, 4);
            }
            sk.Finish("HydroSeaplane", false);
        }

        // ---------------- Round the course ----------------

        /// <summary>The start arch: a great inflatable tube in the dimension's colour, banded white, standing on a white pontoon at each foot, a chequered banner hung under its crown.</summary>
        static void SculptHydroArch(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroArch");
            var path = Sculpt.Curve(6, new Vector3(-6.5f, 0.3f, 0f), new Vector3(-6.3f, 4.6f, 0f), new Vector3(-3.4f, 7.3f, 0f), new Vector3(3.4f, 7.3f, 0f), new Vector3(6.3f, 4.6f, 0f), new Vector3(6.5f, 0.3f, 0f));
            var keys = new List<Key>();
            for (int k = 0; k <= 10; k++) keys.Add(Kr(k / 10f, k == 0 || k == 10 ? 0.95f : 0.78f, k % 2 == 0 ? skin.hydroMark : skin.hydroWhite));
            sk.Sweep(skin.hydroMark, path, keys.ToArray(), 10, Cap.Round, Cap.Round, 0.7f, true);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Ball(skin.hydroWhite, new Vector3(e * 6.5f, 0.1f, 0f), new Vector3(3f, 0.8f, 4.4f), null, 0.6f, 10, 5);
                sk.Torus(skin.hydroFoam, new Vector3(e * 6.5f, 0.02f, 0f), 2.2f, 0.16f, null, 14, 4);
            }
            for (int col = 0; col < 16; col++)
            for (int row = 0; row < 2; row++)
                sk.Box((col + row) % 2 == 0 ? skin.hydroRubber : skin.hydroWhite, new Vector3((col - 7.5f) * 0.42f, 6f + row * 0.42f, 0f), new Vector3(0.42f, 0.42f, 0.05f), 0.003f);
            sk.Finish("HydroArch", true);
        }

        /// <summary>The spectators' barge (its long side toward +Z): a planked pontoon with a rail, rows of deck chairs under parasols in the dimension's colour and white, flags at its ends.</summary>
        static void SculptHydroBarge(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroBarge");
            sk.Box(skin.hydroWood, new Vector3(0f, 0.3f, 0f), new Vector3(12f, 0.36f, 5f), 0.04f, null, 2, 0.5f);
            foreach (float f in new[] { -1f, 1f }) sk.Ball(skin.hydroWhite, new Vector3(0f, 0.08f, f * 1.9f), new Vector3(12.4f, 0.7f, 1f), null, 0.6f, 10, 4);
            for (int k = -3; k <= 3; k++)
            {
                sk.Cyl(skin.hydroRope, new Vector3(k * 1.9f, 0.48f, -2.4f), new Vector3(k * 1.9f, 1.4f, -2.4f), 0.03f, 0.03f, 4);
                if (k % 2 != 0) continue;
                var foot = new Vector3(k * 1.9f, 0.48f, -0.3f);
                sk.Cyl(skin.hydroRope, foot, foot + Vector3.up * 2.2f, 0.03f, 0.03f, 4);
                sk.Ball(k % 4 == 0 ? skin.hydroMark : skin.hydroWhite, foot + Vector3.up * 2.15f, new Vector3(2.6f, 1f, 2.6f), null, 1f, 10, 4, 0f, 90f);
            }
            sk.Cyl(skin.hydroRope, new Vector3(-5.8f, 1.4f, -2.4f), new Vector3(5.8f, 1.4f, -2.4f), 0.025f, 0.025f, 4);
            for (int k = 0; k < 10; k++)
            foreach (float z in new[] { 0.9f, 1.9f })
                sk.Box(k % 3 == 0 ? skin.hydroRed : skin.hydroWhite, new Vector3((k - 4.5f) * 1.15f, 0.75f, z), new Vector3(0.6f, 0.5f, 0.5f), 0.08f, Quaternion.Euler(-12f, 0f, 0f));
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Cyl(skin.hydroRope, new Vector3(e * 5.8f, 0.48f, 2.3f), new Vector3(e * 5.8f, 4f, 2.3f), 0.03f, 0.03f, 4);
                sk.Box(skin.hydroMark, new Vector3(e * 5.8f + 0.5f, 3.65f, 2.3f), new Vector3(1f, 0.6f, 0.02f), 0.004f);
            }
            sk.Finish("HydroBarge", true);
        }

        /// <summary>A mark of the powerboats' circuit: a tall inflatable can in the dimension's colour with a white band, foam round its foot.</summary>
        static void SculptHydroMark(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroMark");
            sk.Sweep(skin.hydroMark, new[] { new Vector3(0f, -0.2f, 0f), new Vector3(0f, 2.6f, 0f) }, new[] { Kr(0f, 0.9f), Kr(0.5f, 0.85f, skin.hydroWhite), Kr(0.66f, 0.8f, skin.hydroMark), Kr(0.9f, 0.6f), Kr(1f, 0.2f) }, 10, Cap.Flat, Cap.Round, 0.5f, true);
            sk.Torus(skin.hydroFoam, new Vector3(0f, 0.02f, 0f), 1.15f, 0.14f, null, 12, 4);
            sk.Finish("HydroMark", true);
        }

        /// <summary>A marker buoy: a float in its paint with a little pole and pennant, foam round it.</summary>
        static void SculptHydroBuoy(Transform root, Skin skin, Material paint)
        {
            var sk = Sculpt.Begin(root, "HydroBuoy");
            sk.Ball(paint, new Vector3(0f, 0.2f, 0f), new Vector3(0.9f, 0.7f, 0.9f), null, 1f, 8, 5);
            sk.Cyl(skin.hydroRope, new Vector3(0f, 0.4f, 0f), new Vector3(0f, 1.5f, 0f), 0.03f, 0.03f, 4);
            sk.Box(paint, new Vector3(0.17f, 1.36f, 0f), new Vector3(0.32f, 0.22f, 0.02f), 0.004f);
            sk.Torus(skin.hydroFoam, new Vector3(0f, 0.02f, 0f), 0.56f, 0.08f, null, 10, 3);
            sk.Finish("HydroBuoy", false);
        }

        // ---------------- Islands and the lighthouse ----------------

        /// <summary>A palm standing at "foot": a trunk curving up and over, a crown of drooping fronds, a cluster of coconuts.</summary>
        static void HydroPalm(Sculpt sk, Skin skin, Vector3 foot, float height, float turn)
        {
            var lean = Quaternion.Euler(0f, turn, 0f);
            var top = foot + lean * new Vector3(height * 0.3f, height, 0f);
            var trunk = Sculpt.Curve(4, foot, foot + lean * new Vector3(0.02f * height, height * 0.4f, 0f), foot + lean * new Vector3(0.14f * height, height * 0.75f, 0f), top);
            sk.Sweep(skin.hydroPalm, trunk, new[] { Kr(0f, 0.26f), Kr(0.1f, 0.18f), Kr(1f, 0.11f) }, 6, Cap.Flat, Cap.Round, 0.6f, true, new Vector2(1f, 0.6f));
            for (int f = 0; f < 9; f++)
            {
                var spread = Quaternion.Euler(0f, f * 40f + turn, 0f);
                float len = 2.3f + (f % 3) * 0.3f, droop = 0.5f + (f % 2) * 0.5f;
                sk.Sweep(skin.hydroLeaf, new[] { top, top + spread * new Vector3(0f, 0.5f, len * 0.4f), top + spread * new Vector3(0f, 0.2f - droop * 0.4f, len * 0.8f), top + spread * new Vector3(0f, -0.6f - droop, len) },
                    new[] { Ke(0f, 0.1f, 0.03f), Ke(0.35f, 0.36f, 0.03f), Ke(1f, 0.04f, 0.02f) }, 4, Cap.Flat, Cap.Round, 0.7f, true, default, spread * Vector3.right);
            }
            for (int c = 0; c < 3; c++) sk.Ball(skin.hydroPalm, top + Radial(c * 2.1f + turn) * 0.2f + Vector3.down * 0.22f, Vector3.one * 0.24f, null, 1f, 5, 3);
        }

        /// <summary>
        /// An island. 0: a low mound of sand with grass on its crown, two palms and a few rocks.
        /// 1: a bigger one with four palms, a thatched beach bar, parasols over sun loungers and
        /// a rowing boat pulled up on the sand.
        /// </summary>
        static void SculptHydroIslet(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "HydroIslet" + variant);
            float r = variant == 1 ? 9f : 6f;
            sk.Ball(skin.hydroSand, new Vector3(0f, -0.35f, 0f), new Vector3(r * 2f, 2.1f, r * 1.7f), null, 1f, 16, 6, -10f, 90f);
            sk.Ball(skin.hydroGrass, new Vector3(0.4f, 0.1f, -0.3f), new Vector3(r * 1.1f, 1.4f, r * 0.9f), Quaternion.Euler(0f, 30f, 0f), 1f, 12, 5, 0f, 90f);
            int palms = variant == 1 ? 4 : 2;
            for (int p = 0; p < palms; p++)
                HydroPalm(sk, skin, Radial(p * 1.9f + 0.4f) * (r * 0.32f) + Vector3.up * 0.55f, 4.4f + p * 0.7f, p * 97f);
            for (int k = 0; k < 4; k++)
            {
                float s = 0.5f + (k % 3) * 0.35f;
                sk.Ball(skin.hydroCliff, Radial(k * 1.7f + 2.6f) * (r * 0.8f) + Vector3.up * (s * 0.1f), new Vector3(s * 1.6f, s, s * 1.2f), Quaternion.Euler(0f, k * 70f, 0f), 0.8f, 7, 4);
            }
            if (variant == 1)
            {
                // The beach bar: four posts under a thatched roof, a counter round them.
                var bar = new Vector3(-2.6f, 0.5f, 2.4f);
                foreach (float e in new[] { -1f, 1f })
                foreach (float f in new[] { -1f, 1f })
                    sk.Cyl(skin.hydroPalm, bar + new Vector3(e * 1.2f, 0f, f * 1.2f), bar + new Vector3(e * 1.2f, 2.3f, f * 1.2f), 0.07f, 0.07f, 5);
                sk.Sweep(skin.hydroSand, new[] { bar + Vector3.up * 2.2f, bar + Vector3.up * 3.6f }, new[] { Kr(0f, 2.3f), Kr(1f, 0.15f) }, 10, Cap.Flat, Cap.Flat, 2f, false);
                sk.Box(skin.hydroWood, bar + Vector3.up * 1f, new Vector3(2.9f, 0.1f, 2.9f), 0.02f, null, 2, 0.6f);
                // Parasols over pairs of loungers; the rowing boat.
                for (int k = 0; k < 3; k++)
                {
                    var foot = Radial(k * 0.75f - 1.2f) * (r * 0.55f) + Vector3.up * 0.42f;
                    sk.Cyl(skin.hydroRope, foot, foot + Vector3.up * 2.1f, 0.03f, 0.03f, 4);
                    sk.Ball(k % 2 == 0 ? skin.hydroMark : skin.hydroRed, foot + Vector3.up * 2.05f, new Vector3(2.4f, 0.9f, 2.4f), null, 1f, 10, 4, 0f, 90f);
                    foreach (float e in new[] { -1f, 1f })
                        sk.Box(skin.hydroWhite, foot + new Vector3(e * 0.6f, 0.16f, 0.2f), new Vector3(0.6f, 0.12f, 1.8f), 0.03f, Quaternion.Euler(-4f, k * 40f, 0f));
                }
                var boat = new Vector3(3.6f, 0.36f, -5.4f);
                sk.Ball(skin.hydroRed, boat, new Vector3(1.3f, 0.7f, 3.2f), Quaternion.Euler(0f, 50f, 8f), 0.7f, 8, 4, -90f, 10f);
            }
            sk.Finish("HydroIslet", true);
        }

        /// <summary>A stack of weathered rock standing out of the water, a gull's white splash on its top.</summary>
        static void SculptHydroRocks(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroRocks");
            sk.Sweep(skin.hydroCliff, new[] { new Vector3(0f, -0.5f, 0f), new Vector3(0.3f, 2.2f, 0.2f), new Vector3(0.1f, 4.6f, -0.1f) }, new[] { Ke(0f, 2.9f, 2.4f, 2.4f), Ke(0.4f, 2f, 1.7f, 2.6f), Ke(0.8f, 1.4f, 1.2f, 2.8f), Ke(1f, 0.9f, 0.8f, 3f) },
                9, Cap.Flat, Cap.Flat, 0.9f, true, new Vector2(2f, 0.3f));
            sk.Ball(skin.hydroCliff, new Vector3(2.3f, 0.3f, 0.9f), new Vector3(2.6f, 2f, 2.2f), Quaternion.Euler(0f, 40f, 0f), 0.8f, 8, 5);
            sk.Ball(skin.hydroCliff, new Vector3(-1.9f, 0.1f, -1.6f), new Vector3(2f, 1.3f, 1.7f), Quaternion.Euler(0f, 110f, 0f), 0.8f, 8, 5);
            sk.Ball(skin.hydroWhite, new Vector3(0.1f, 4.6f, -0.1f), new Vector3(1.2f, 0.12f, 1f), null, 1f, 8, 3);
            sk.Finish("HydroRocks", false);
        }

        /// <summary>
        /// The lighthouse on its rock (its door toward +Z): a tapering tower banded red and white,
        /// a railed gallery, the lantern aglow under a red dome; the keeper's white cottage beside
        /// it, and a little jetty.
        /// </summary>
        static void SculptHydroLighthouse(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroLighthouse");
            sk.Ball(skin.hydroCliff, new Vector3(0f, -0.6f, 0f), new Vector3(15f, 3.6f, 13f), null, 0.9f, 14, 6, -10f, 90f);
            for (int k = 0; k < 6; k++)
            {
                float s = 1.4f + (k % 3) * 0.7f;
                sk.Ball(skin.hydroCliff, Radial(k * 1.05f) * 6.6f + Vector3.up * (s * 0.1f), new Vector3(s * 1.6f, s, s * 1.2f), Quaternion.Euler(0f, k * 55f, 0f), 0.8f, 7, 4);
            }
            const float b = 1.1f, h = 13f;
            var bands = new List<Key>();
            for (int k = 0; k <= 5; k++) bands.Add(Kr(k / 5f, Mathf.Lerp(1.75f, 1.05f, k / 5f), k % 2 == 0 ? skin.hydroWhite : skin.hydroRed));
            sk.Sweep(skin.hydroWhite, new[] { new Vector3(0f, b, 0f), new Vector3(0f, b + h, 0f) }, bands.ToArray(), 14, Cap.Flat, Cap.Flat, 1.3f, false);
            sk.Cyl(skin.hydroRope, new Vector3(0f, b + h, 0f), new Vector3(0f, b + h + 0.2f, 0f), 1.75f, 1.75f, 14);
            sk.Torus(skin.hydroRope, new Vector3(0f, b + h + 1.1f, 0f), 1.7f, 0.04f, null, 16, 3);
            for (int k = 0; k < 8; k++) sk.Cyl(skin.hydroRope, Radial(k * Mathf.PI / 4f) * 1.7f + Vector3.up * (b + h + 0.2f), Radial(k * Mathf.PI / 4f) * 1.7f + Vector3.up * (b + h + 1.1f), 0.03f, 0.03f, 4);
            sk.Cyl(skin.hydroLamp, new Vector3(0f, b + h + 0.2f, 0f), new Vector3(0f, b + h + 1.9f, 0f), 0.95f, 0.95f, 10);
            for (int k = 0; k < 6; k++) sk.Cyl(skin.hydroRope, Radial(k * Mathf.PI / 3f) * 0.97f + Vector3.up * (b + h + 0.2f), Radial(k * Mathf.PI / 3f) * 0.97f + Vector3.up * (b + h + 1.9f), 0.04f, 0.04f, 4);
            sk.Ball(skin.hydroRed, new Vector3(0f, b + h + 1.9f, 0f), new Vector3(2.3f, 1.8f, 2.3f), null, 1f, 12, 5, 0f, 90f);
            sk.Box(skin.hydroRubber, new Vector3(0f, b + 1f, 1.72f), new Vector3(0.8f, 1.9f, 0.12f), 0.03f);
            // The keeper's cottage, and the jetty.
            sk.Box(skin.hydroWhite, new Vector3(-4.2f, b + 1.2f, 0.6f), new Vector3(3.6f, 2.4f, 3f), 0.05f);
            sk.Sweep(skin.hydroRoof, new[] { new Vector3(-4.2f, b + 2.4f, 0.6f), new Vector3(-4.2f, b + 3.7f, 0.6f) }, new[] { Ke(0f, 2.15f, 1.85f, 7f), Ke(1f, 0.5f, 0.1f, 7f) }, 8, Cap.Flat, Cap.Flat, 2f, false, default, Vector3.right);
            sk.Box(skin.hydroGlass, new Vector3(-4.2f, b + 1.3f, 2.12f), new Vector3(0.8f, 0.7f, 0.06f), 0.01f);
            sk.Box(skin.hydroWood, new Vector3(4.6f, 0.5f, 5.4f), new Vector3(1.5f, 0.14f, 7f), 0.02f, Quaternion.Euler(0f, 35f, 0f), 2, 0.5f);
            foreach (float u in new[] { -0.4f, 0f, 0.4f })
                sk.Cyl(skin.hydroWood, new Vector3(4.6f, -0.4f, 5.4f) + Quaternion.Euler(0f, 35f, 0f) * new Vector3(0.6f, 0f, u * 7f), new Vector3(4.6f, 0.7f, 5.4f) + Quaternion.Euler(0f, 35f, 0f) * new Vector3(0.6f, 0f, u * 7f), 0.1f, 0.1f, 5);
            sk.Finish("HydroLighthouse", true);
        }

        // ---------------- The far shore ----------------

        /// <summary>
        /// The harbour town (facing +Z, toward the lake): a stone quay with two wooden piers and
        /// boats moored along them; behind it white houses under terracotta roofs climbing a green
        /// hill in three terraces, cypresses between them, and at the top a church with a bell
        /// tower and a dome in the dimension's colour.
        /// </summary>
        static void SculptHydroTown(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HydroTown");
            var rng = new System.Random(88);
            float R() => (float)rng.NextDouble();
            // The hill (everything on it stands at its height there), and the quay along its foot.
            float Hill(float x, float z) => -8f + 36f * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / 7225f - (z + 44f) * (z + 44f) / 1600f));
            sk.Ball(skin.hydroGrass, new Vector3(0f, -8f, -44f), new Vector3(170f, 72f, 80f), null, 1f, 22, 9, 0f, 90f);
            sk.Box(skin.hydroCliff, new Vector3(0f, 0.6f, 0f), new Vector3(78f, 2f, 5f), 0.1f, null, 2, 0.2f);
            foreach (float e in new[] { -1f, 1f })
            {
                // A pier, its piles, and boats along it.
                sk.Box(skin.hydroWood, new Vector3(e * 16f, 1f, 12f), new Vector3(2.4f, 0.2f, 20f), 0.03f, null, 2, 0.5f);
                for (int k = 0; k < 5; k++)
                foreach (float f in new[] { -1f, 1f })
                    sk.Cyl(skin.hydroWood, new Vector3(e * 16f + f * 1.1f, -0.6f, 4f + k * 4.2f), new Vector3(e * 16f + f * 1.1f, 1.3f, 4f + k * 4.2f), 0.14f, 0.14f, 5);
                for (int k = 0; k < 4; k++)
                {
                    var at = new Vector3(e * 16f + (k % 2 == 0 ? 3.3f : -3.3f), 0.2f, 6f + k * 4.6f);
                    sk.Ball(k % 3 == 0 ? skin.hydroRed : skin.hydroHull, at, new Vector3(1.9f, 1.1f, 5.4f), null, 0.6f, 8, 4);
                    if (k % 2 == 0) sk.Cyl(skin.hydroRope, at + Vector3.up * 0.5f, at + Vector3.up * 6.5f, 0.06f, 0.04f, 4);
                }
                // Lamp posts along the quay.
                for (int k = 0; k < 4; k++)
                {
                    var foot = new Vector3(e * (6f + k * 9f), 1.6f, 1.8f);
                    sk.Cyl(skin.hydroRope, foot, foot + Vector3.up * 3.2f, 0.06f, 0.05f, 4);
                    sk.Ball(skin.hydroLamp, foot + Vector3.up * 3.3f, Vector3.one * 0.4f, null, 1f, 6, 4);
                }
            }
            // Houses on three terraces up the hill, each a white or cream box under a terracotta roof with a few dark windows.
            for (int tier = 0; tier < 3; tier++)
            {
                float z = -8.5f - tier * 7.5f;
                int count = 9 - tier * 2;
                for (int k = 0; k < count; k++)
                {
                    float x = (k - (count - 1) / 2f) * 7.6f + (R() - 0.5f) * 1.6f;
                    float w = 4.6f + R() * 2.2f, d = 4.4f + R() * 1.4f, h = 3.2f + R() * 2.6f;
                    float baseY = Hill(x, z + d / 2f);   // (its front at the slope, its back dug in)
                    var c = new Vector3(x, baseY + h / 2f - 1f, z);
                    sk.Box(k % 3 == 1 ? skin.hydroSand : skin.hydroWhite, c, new Vector3(w, h + 2f, d), 0.06f);
                    sk.Sweep(skin.hydroRoof, new[] { c + Vector3.up * (h / 2f + 1f), c + Vector3.up * (h / 2f + 2.5f) }, new[] { Ke(0f, w * 0.56f, d * 0.56f, 7f), Ke(1f, w * 0.2f, 0.1f, 7f) }, 8, Cap.Flat, Cap.Flat, 3f, false, default, Vector3.right);
                    for (int win = -1; win <= 1; win += 2)
                        sk.Box(skin.hydroGlass, c + new Vector3(win * w * 0.24f, h * 0.2f, d / 2f + 0.02f), new Vector3(0.8f, 1.1f, 0.06f), 0.01f);
                    if (k % 2 == 0)
                        sk.Sweep(skin.hydroLeaf, new[] { new Vector3(x + w * 0.72f, Hill(x + w * 0.72f, z + 1.6f) - 0.5f, z + 1.6f), new Vector3(x + w * 0.72f, Hill(x + w * 0.72f, z + 1.6f) + 5.5f + R() * 2f, z + 1.6f) }, new[] { Kr(0f, 0.5f), Kr(0.25f, 0.85f), Kr(1f, 0.08f) }, 6, Cap.Flat, Cap.Round, 2f, true);
                }
            }
            // The church at the top: nave, bell tower, and the dome.
            var church = new Vector3(4f, Hill(4f, -30f) - 0.6f, -36f);
            sk.Box(skin.hydroWhite, church + new Vector3(0f, 3f, 0f), new Vector3(8f, 6f, 12f), 0.08f);
            sk.Ball(skin.hydroMark, church + new Vector3(0f, 6f, -2f), new Vector3(7f, 6.4f, 7f), null, 1f, 14, 6, 0f, 90f);
            sk.Cyl(skin.hydroLamp, church + new Vector3(0f, 9.1f, -2f), church + new Vector3(0f, 10.2f, -2f), 0.08f, 0.08f, 4);
            sk.Box(skin.hydroWhite, church + new Vector3(-5.6f, 6.5f, 4.4f), new Vector3(3.2f, 13f, 3.2f), 0.06f);
            sk.Box(skin.hydroRubber, church + new Vector3(-5.6f, 10.6f, 6.02f), new Vector3(1.2f, 2f, 0.1f), 0.02f);
            sk.Sweep(skin.hydroRoof, new[] { church + new Vector3(-5.6f, 13f, 4.4f), church + new Vector3(-5.6f, 16f, 4.4f) }, new[] { Ke(0f, 1.9f, 1.9f, 7f), Ke(1f, 0.08f, 0.08f, 7f) }, 8, Cap.Flat, Cap.Flat, 3f, false, default, Vector3.right);
            sk.Finish("HydroTown", true);
        }
    }
}
