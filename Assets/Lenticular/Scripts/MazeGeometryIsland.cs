using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // Prison Break's island.
    //
    // The cell block, its yard and its perimeter wall stand on a rock in the middle of a bay at
    // night. Outside the wall: pilasters and caged lamps along its face, a strip of bare ground,
    // then the shore's boulders and black water. A steel gate opens onto a concrete pier with
    // lamp posts, a guard booth and a prison van; the ferry is moored at its end. Two patrol
    // boats circle the island, each playing a searchlight on the water ahead of it; a helicopter
    // circles over the wall with its own light on the maze; a lighthouse on a rock offshore
    // sweeps two beams round. Marker buoys wink red. Far across the water the city glitters (a
    // skyline of lit windows, a suspension bridge strung with lights) under a cold moon. And at
    // one corner somebody has gone over the wall: a rope of knotted sheets, a raft among the rocks.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): everything fixed is sculpted and combined once
    // per maze size and shared by every dimension; whatever moves is each dimension's own. The
    // city's lights are motes (MoteField): they twinkle, and the night's haze doesn't hide them.
    public static partial class MazeGeometry
    {
        /// <summary>How far out the island's shore is (the perimeter wall is at <see cref="PerimeterRing"/>).</summary>
        static float PrisonShore(MazeLayout maze) => PerimeterRing(maze) + 9f;
        static Vector3 PrisonLighthouseAt(MazeLayout maze) => new Vector3(PrisonShore(maze) + 31f, 0f, PrisonShore(maze) * 0.3f);
        const float PrisonPier = 28f;
        /// <summary>The patrol boats' beat: round the island thirteen metres off its shore (plus "wider": the second boat's lane, so the two, going opposite ways, pass side by side and never through each other), and out round the end of the pier on the south side.</summary>
        static Vector3[] PrisonBeat(MazeLayout maze, float wider = 0f)
        {
            float shore = PrisonShore(maze), off = 13f + wider, south = PrisonPier + 10f + wider;
            var beat = PathLoop.RoundedRect(shore + off, shore + (off + south) / 2f, 15f + wider, 0.05f);
            for (int i = 0; i < beat.Length; i++) beat[i] += Vector3.back * ((south - off) / 2f);
            return beat;
        }
        const float PrisonLanternHeight = 15.4f;

        /// <summary>The island, the sea and the city across the bay (shared), and the patrol boats, the helicopter and the lighthouse's beams (this dimension's own).</summary>
        public static void AddPrisonOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "PrisonIsland";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildPrisonIsland(temp, maze, skin));
                float half = maze.HalfExtent, ring = PerimeterRing(maze), shore = PrisonShore(maze);

                // The city across the bay and its bridge: windows and street lamps, cool and warm.
                if (cache.motes == null || cache.motes2 == null) PrisonCityLights(maze, out cache.motes, out cache.motes2);
                AddMotes(parent, "CityLightsCool", cache.motes, skin.prisonLamp, 0.5f, layer);
                AddMotes(parent, "CityLightsWarm", cache.motes2, skin.hydroLamp, 0.8f, layer);
                // Waves rolling across the bay, and surf breaking on the island's shore.
                if (cache.waves == null) cache.waves = PrisonWaves(maze);
                AddWaves(parent, cache.waves, layer);

                var life = new GameObject("IslandLife") { layer = layer }.transform;
                life.SetParent(parent, false);
                Transform Mover(string name)
                {
                    var t = new GameObject(name) { layer = layer }.transform;
                    t.SetParent(life, false);
                    return t;
                }
                // (A searchlight shining from something that moves: its beam and the spot where it lands.)
                SearchlightSweep Light(Transform source, Vector3 lamp, float reach, float speed, float spotRadius)
                {
                    var root = Mover("Searchlight");
                    var beam = MovingPart(root, PrimitiveType.Cube, Vector3.zero, Vector3.one, skin.prisonBeam, layer);
                    beam.GetComponent<MeshFilter>().sharedMesh = Cone;
                    var spot = MovingPart(root, PrimitiveType.Cylinder, Vector3.zero, Vector3.one, skin.prisonBeam, layer).transform;
                    var sweep = root.gameObject.AddComponent<SearchlightSweep>();
                    sweep.beam = beam.transform; sweep.spot = spot;
                    sweep.source = source; sweep.lamp = lamp;
                    sweep.reach = reach; sweep.speed = speed; sweep.spotRadius = spotRadius;
                    return sweep;
                }

                // Two patrol boats circling the island, opposite ways, each with a light on the water off its bow.
                for (int k = 0; k < 2; k++)
                {
                    var beat = PrisonBeat(maze, k * 6f);   // (each its own lane)
                    var boat = Mover("PatrolBoat");
                    SculptJailPatrolBoat(boat, skin);
                    LayerAll(boat, layer);
                    var run = boat.gameObject.AddComponent<PathLoop>();
                    run.points = beat; run.speed = k == 0 ? 5f : -4.2f; run.offset = k * 60f;
                    run.bob = 0.1f; run.bobSpeed = 1.6f; run.roll = 2.5f;
                    // (On patrol, not racing: a small, gentle wake.)
                    var wake = boat.gameObject.AddComponent<WakeTrail>();
                    wake.stern = 4.2f; wake.width = 1f; wake.spread = 1.6f; wake.seconds = 4f; wake.strength = 0.5f;
                    if (skin.prisonBeam == null) continue;
                    var light = Light(boat, new Vector3(0f, 2.5f, 0.6f), 6f, 0.5f, 1.7f);
                    light.follow = true; light.centre = new Vector3(k == 0 ? -7f : 7f, 0f, 9f);   // (off the bow, toward the island)
                    light.phase = k * 2.3f;
                }

                // The helicopter, circling over the wall with its light on the maze.
                {
                    var heli = Mover("Helicopter");
                    SculptJailHelicopter(heli, skin);
                    var rotor = new GameObject("Rotor") { layer = layer }.transform;
                    rotor.SetParent(heli, false);
                    rotor.localPosition = new Vector3(0f, 2.95f, 0f);
                    SculptJailRotor(rotor, skin);
                    LayerAll(heli, layer);
                    var whirl = rotor.gameObject.AddComponent<OrbitDrift>();
                    whirl.centre = rotor.localPosition; whirl.spinAxis = Vector3.up; whirl.spinSpeed = 1300f;
                    var fly = heli.gameObject.AddComponent<OrbitDrift>();
                    fly.centre = Vector3.up * 21f; fly.radius = ring + 5f; fly.speed = 8f / fly.radius;
                    fly.bob = 1.5f; fly.bobSpeed = 0.25f; fly.faceTravel = true; fly.bank = 10f;
                    if (skin.prisonBeam != null)
                    {
                        var light = Light(heli, new Vector3(0f, -0.3f, 1.4f), half * 0.75f, 0.31f, 3f);
                        light.phase = 4.1f;
                    }
                }

                // The lighthouse's two beams, turning.
                if (skin.prisonBeam != null)
                {
                    var lantern = Mover("LighthouseBeams");
                    lantern.localPosition = PrisonLighthouseAt(maze) + Vector3.up * PrisonLanternHeight;
                    foreach (float e in new[] { -1f, 1f })
                    {
                        const float length = 44f;   // (it reaches the perimeter wall, not over the maze)
                        var beam = MovingPart(lantern, PrimitiveType.Cube, new Vector3(e * length, -3f, 0f), new Vector3(3.4f, length, 3.4f), skin.prisonBeam, layer);
                        beam.GetComponent<MeshFilter>().sharedMesh = Cone;
                        beam.transform.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(-e * length, 3f, 0f).normalized);
                    }
                    var turn = lantern.gameObject.AddComponent<OrbitDrift>();
                    turn.centre = lantern.localPosition; turn.spinAxis = Vector3.up; turn.spinSpeed = 16f;
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        /// <summary>
        /// The city's lights across the bay, as two fields of motes (cool white and warm): the lit
        /// windows of a skyline along the far shore to the north, the lamps along its waterfront,
        /// and a suspension bridge strung with lights running off to the east.
        /// </summary>
        static void PrisonCityLights(MazeLayout maze, out Mesh cool, out Mesh warm)
        {
            var rng = new System.Random(1934);
            float R() => (float)rng.NextDouble();
            var coolAt = new List<Vector3>(); var warmAt = new List<Vector3>();
            float far = Mathf.Max(230f, ViewReach(maze) + 150f);
            // The skyline: each tower a block of windows, some of them lit.
            for (int b = 0; b < 46; b++)
            {
                float x = -300f + b * 13f + R() * 6f, z = far + R() * 60f;
                float width = 9f + R() * 14f, height = 16f + R() * R() * 95f;
                for (float y = 5f; y < height; y += 4.2f)
                for (float u = -width / 2f; u <= width / 2f; u += 3.6f)
                    if (R() < 0.3f) (R() < 0.62f ? warmAt : coolAt).Add(new Vector3(x + u, y, z));
                if (height > 70f) coolAt.Add(new Vector3(x, height + 3f, z));          // (a beacon on the tallest)
            }
            for (float x = -310f; x <= 310f; x += 7f) warmAt.Add(new Vector3(x, 3f, far - 6f));   // the waterfront
            // The bridge: its deck, its two towers, and the great cables swooping between them.
            var landing = new Vector3(150f, 0f, far - 10f); var headland = new Vector3(far + 70f, 0f, 20f);
            float span = Vector3.Distance(landing, headland);
            for (float d = 0f; d <= span; d += 5.5f)
            {
                float t = d / span;
                var p = Vector3.Lerp(landing, headland, t);
                warmAt.Add(p + Vector3.up * 16f);
                // (Cables: down from each tower to the deck at mid span and at the ends.)
                float towerA = 0.28f, towerB = 0.72f;
                float sag = t < towerA ? t / towerA : t > towerB ? (1f - t) / (1f - towerB) : Mathf.Pow(Mathf.Abs((t - 0.5f) / (towerB - 0.5f)), 2f);
                coolAt.Add(p + Vector3.up * Mathf.Lerp(18f, 62f, sag));
            }
            foreach (float t in new[] { 0.28f, 0.72f })
                for (float y = 6f; y <= 66f; y += 5f) warmAt.Add(Vector3.Lerp(landing, headland, t) + Vector3.up * y);
            cool = MoteField(coolAt, 17, 1.2f, 2.5f, 0.01f, 0.05f);
            warm = MoteField(warmAt, 23, 1.2f, 2.7f, 0.01f, 0.05f);
        }

        static void BuildPrisonIsland(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(1962);
            float R() => (float)rng.NextDouble();
            float ring = PerimeterRing(maze), shore = PrisonShore(maze);
            const float far = 320f;

            // The sea, laid over the ground everywhere beyond the shore (mapped like the Hydro Race's lake, so its ripples drift as one sheet).
            WorldUVSlab("Sea", parent, new Vector3(0f, -0.02f, (shore + far) / 2f), new Vector3(far * 2f, 0.1f, far - shore), skin.prisonSea, 3f);
            WorldUVSlab("Sea", parent, new Vector3(0f, -0.02f, -(shore + far) / 2f), new Vector3(far * 2f, 0.1f, far - shore), skin.prisonSea, 3f);
            WorldUVSlab("Sea", parent, new Vector3((shore + far) / 2f, -0.02f, 0f), new Vector3(far - shore, 0.1f, shore * 2f), skin.prisonSea, 3f);
            WorldUVSlab("Sea", parent, new Vector3(-(shore + far) / 2f, -0.02f, 0f), new Vector3(far - shore, 0.1f, shore * 2f), skin.prisonSea, 3f);

            // The shore: boulders all along the water's edge (bigger ones at the corners), and more lying on the strip behind them.
            var crag = Frozen("JailCrag", r => SculptJailCrag(r, skin));
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward; var side = rot * Vector3.right;
                int n = Mathf.CeilToInt(shore * 2f / 2.5f);
                for (int i = 0; i <= n; i++)
                {
                    float x = Mathf.Lerp(-shore, shore, i / (float)n) + (R() - 0.5f) * 1.2f;
                    if (s == 2 && Mathf.Abs(x) < 4.5f) continue;                       // (the pier comes ashore here)
                    float size = 1.5f + R() * 2.2f;
                    Prop("ShoreRock", parent, LabBall, outward * (shore + (R() - 0.3f) * 2.4f) + side * x + Vector3.up * (size * 0.12f), Quaternion.Euler(R() * 30f, R() * 360f, R() * 30f),
                        new Vector3(size * 1.5f, size * (0.7f + R() * 0.5f), size * 1.2f), skin.prisonRock, false);
                }
                var corner = (outward + side) * shore;
                PlaceShape(crag, parent, corner, Quaternion.Euler(0f, s * 90f + R() * 60f, 0f), Vector3.one * (1f + R() * 0.5f));
                // The wall's outer face: a pilaster every eight metres, a caged lamp on every other one.
                int piers = Mathf.Max(2, Mathf.RoundToInt(ring * 2f / 8f));
                for (int i = 0; i <= piers; i++)
                {
                    var foot = outward * (ring + 0.55f) + side * Mathf.Lerp(-ring, ring, i / (float)piers);
                    Prop("Pilaster", parent, PrimitiveType.Cube, foot + Vector3.up * 2.8f, rot, new Vector3(0.9f, 6f, 0.5f), skin.prisonConcrete, false);
                    if (i % 2 == 1) Prop("WallLamp", parent, LabBallLow, foot + outward * 0.35f + Vector3.up * 4.6f, Quaternion.identity, new Vector3(0.4f, 0.3f, 0.4f), skin.prisonLamp, false);
                }
            }
            var space = new Spacing();
            ReserveBar(space, new Vector3(0f, 0f, -ring), new Vector3(0f, 0f, -shore), 4.5f);
            int strewn = CountForYard(ring + 1.5f, shore - 1.5f, 0.4f, 12, 200);
            for (int k = 0; k < strewn; k++)
            {
                float size = 0.5f + R() * 1.1f;
                if (space.InYard(rng, ring + 1.5f, shore - 1.5f, size, out var p, gap: 0.6f))
                    Prop("Rock", parent, LabBallLow, p + Vector3.up * (size * 0.15f), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(size * 1.5f, size * 0.8f, size * 1.2f), skin.prisonRock, false);
            }

            // The gate, the pier out from it, and what stands on it; the ferry at its end.
            const float pier = PrisonPier;
            PlaceShape(Frozen("JailGate", r => SculptJailGate(r, skin)), parent, new Vector3(0f, 0f, -(ring + 0.45f)), Quaternion.Euler(0f, 180f, 0f), Vector3.one, true);
            Prop("Pier", parent, PrimitiveType.Cube, new Vector3(0f, 0.3f, -(shore - 2f + pier / 2f)), Quaternion.identity, new Vector3(6f, 0.7f, pier + 4f), skin.prisonConcrete, false);
            Prop("PierEdge", parent, PrimitiveType.Cube, new Vector3(0f, 0.67f, -(shore + pier)), Quaternion.identity, new Vector3(6.2f, 0.08f, 0.5f), skin.prisonStripe, false);
            for (int k = 0; k < 6; k++)
            foreach (float e in new[] { -1f, 1f })
                Prop("Pile", parent, PrimitiveType.Cylinder, new Vector3(e * 2.7f, -0.3f, -(shore + 2f + k * 5f)), Quaternion.identity, new Vector3(0.5f, 0.9f, 0.5f), skin.prisonDark, false);
            var lamp = Frozen("JailLamp", r => SculptJailLamp(r, skin));
            for (int k = 0; k < 4; k++)
                PlaceShape(lamp, parent, new Vector3(k % 2 == 0 ? 2.7f : -2.7f, 0.65f, -(shore + 3f + k * 7f)), Quaternion.Euler(0f, k % 2 == 0 ? 180f : 0f, 0f), Vector3.one);
            PlaceShape(Frozen("JailBooth", r => SculptJailBooth(r, skin)), parent, new Vector3(-5.2f, 0f, -(ring + 4.6f)), Quaternion.identity, Vector3.one, true);
            PlaceShape(Frozen("JailVan", r => SculptJailVan(r, skin)), parent, new Vector3(0.9f, 0.65f, -(shore + 9f)), Quaternion.Euler(0f, 186f, 0f), Vector3.one, true);
            PlaceShape(Frozen("JailFerry", r => SculptJailFerry(r, skin)), parent, new Vector3(6.6f, 0f, -(shore + pier - 9f)), Quaternion.Euler(0f, 180f, 0f), Vector3.one, true);

            // The lighthouse on its rock offshore. (Its beams turn: they are each dimension's own.)
            PlaceShape(Frozen("JailLighthouse", r => SculptJailLighthouse(r, skin)), parent, PrisonLighthouseAt(maze), Quaternion.identity, Vector3.one);

            // Somebody has gone over the wall: a rope of knotted sheets down its face, and a raft waiting among the rocks.
            PlaceShape(Frozen("JailEscape", r => SculptJailEscape(r, skin, shore - ring)), parent, new Vector3(-ring * 0.55f, 0f, ring + 0.42f), Quaternion.identity, Vector3.one);

            // (Both patrol lanes: nothing out on the water stands in their way. A thing too near one is moved further out until it's clear.)
            var lanes = new[] { PrisonBeat(maze), PrisonBeat(maze, 6f) };
            Vector3 OffTheLanes(Vector3 p, float room)
            {
                for (int step = 0; step < 30; step++)
                {
                    float near = float.MaxValue;
                    foreach (var lane in lanes)
                        for (int i = 0; i < lane.Length; i++)
                        {
                            Vector3 a = lane[i], b = lane[(i + 1) % lane.Length];
                            var ab = new Vector2(b.x - a.x, b.z - a.z); var ap = new Vector2(p.x - a.x, p.z - a.z);
                            float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                            near = Mathf.Min(near, (ap - ab * t).magnitude);
                        }
                    if (near > room + 3f) break;   // (a boat is about 3 m across: half of it, and a metre and a half to spare)
                    p += new Vector3(p.x, 0f, p.z).normalized * 1.5f;
                }
                return p;
            }
            // Marker buoys out on the water, a red light on each; rocks awash further out.
            var buoy = Frozen("JailBuoy", r => SculptJailBuoy(r, skin));
            for (int k = 0; k < 10; k++)
            {
                var p = Radial((k + R() * 0.6f) / 10f * Mathf.PI * 2f) * (shore * 1.42f + 22f + R() * 26f);
                p = OffTheLanes(p, 1.2f);
                if (Mathf.Abs(p.x) < 8f && p.z < 0f) continue;
                PlaceShape(buoy, parent, p, Quaternion.Euler((R() - 0.5f) * 10f, R() * 360f, (R() - 0.5f) * 10f), Vector3.one);
            }
            for (int k = 0; k < 8; k++)
            {
                var p = Radial((k + 0.5f + R() * 0.6f) / 8f * Mathf.PI * 2f) * (shore * 1.42f + 34f + R() * 30f);
                p = OffTheLanes(p, 3f);
                if (Mathf.Abs(p.x) < 14f && p.z < 0f) continue;
                PlaceShape(crag, parent, p + Vector3.down * 0.6f, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.5f + R() * 0.6f));
            }

            // A cold moon over the bay (the Vampiric castle's moon and halo: they ignore the haze).
            var moon = new Vector3(-190f, 115f, 270f);
            Prop("Moon", parent, PrimitiveType.Sphere, moon, Quaternion.Euler(0f, 140f, 10f), Vector3.one * 44f, skin.vampMoon, false);
            Prop("MoonHalo", parent, PrimitiveType.Sphere, moon, Quaternion.identity, Vector3.one * 105f, skin.vampMoonHalo, false);
        }

        // ---------------- On the island ----------------

        /// <summary>A crag of dark rock: a leaning stack with boulders round its foot.</summary>
        static void SculptJailCrag(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailCrag");
            sk.Sweep(skin.prisonRock, new[] { new Vector3(0f, -0.6f, 0f), new Vector3(0.5f, 1.6f, 0.3f), new Vector3(0.2f, 3.6f, -0.2f) }, new[] { Ke(0f, 3.2f, 2.6f, 2.4f), Ke(0.45f, 2.1f, 1.8f, 2.6f), Ke(0.85f, 1.2f, 1f, 2.8f), Ke(1f, 0.5f, 0.45f, 3f) },
                9, Cap.Flat, Cap.Flat, 0.8f, true, new Vector2(2f, 0.3f));
            foreach (var (x, z, s) in new[] { (2.6f, 0.8f, 2f), (-2.2f, -1.5f, 1.6f), (0.6f, 2.6f, 1.3f), (-1.2f, 2.2f, 1f) })
                sk.Ball(skin.prisonRock, new Vector3(x, s * 0.2f, z), new Vector3(s * 1.5f, s, s * 1.2f), Quaternion.Euler(0f, x * 40f, 0f), 0.8f, 7, 4);
            sk.Finish("JailCrag", false);
        }

        /// <summary>The gate in the perimeter wall (its outside toward +Z): a concrete portal, two steel doors with a band in the dimension's colour, a lamp over them.</summary>
        static void SculptJailGate(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailGate");
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.prisonConcrete, new Vector3(e * 2.9f, 3.2f, 0.2f), new Vector3(1.1f, 6.8f, 1.1f), 0.05f);
            sk.Box(skin.prisonConcrete, new Vector3(0f, 6.1f, 0.2f), new Vector3(6.9f, 1.2f, 1.1f), 0.05f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.prisonSteel, new Vector3(e * 1.17f, 2.7f, 0.35f), new Vector3(2.3f, 5.4f, 0.14f), 0.03f);
                sk.Box(skin.prisonStripe, new Vector3(e * 1.17f, 2.6f, 0.44f), new Vector3(2.3f, 0.5f, 0.04f), 0.01f);
                for (int k = 0; k < 3; k++) sk.Ball(skin.prisonDark, new Vector3(e * 2.2f, 1f + k * 1.8f, 0.45f), new Vector3(0.22f, 0.4f, 0.12f), null, 1f, 6, 4);   // hinges
            }
            sk.Box(skin.prisonLamp, new Vector3(0f, 5.3f, 0.8f), new Vector3(1.6f, 0.2f, 0.3f), 0.04f);
            sk.Finish("JailGate", true);
        }

        /// <summary>A lamp post: a steel pole with an arm and a cold caged lamp.</summary>
        static void SculptJailLamp(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailLamp");
            sk.Cyl(skin.prisonSteel, Vector3.zero, new Vector3(0f, 4.6f, 0f), 0.08f, 0.06f, 6);
            sk.Cyl(skin.prisonSteel, new Vector3(0f, 4.5f, 0f), new Vector3(0f, 4.8f, 0.9f), 0.04f, 0.04f, 5);
            sk.Box(skin.prisonLamp, new Vector3(0f, 4.72f, 0.95f), new Vector3(0.34f, 0.14f, 0.5f), 0.04f);
            sk.Finish("JailLamp", false);
        }

        /// <summary>The guard booth by the gate (its window toward +Z): a little concrete hut with a lit window, a striped barrier arm across the road.</summary>
        static void SculptJailBooth(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailBooth");
            sk.Box(skin.prisonConcrete, new Vector3(0f, 1.3f, 0f), new Vector3(2.2f, 2.6f, 2.2f), 0.05f);
            sk.Box(skin.prisonSteel, new Vector3(0f, 2.7f, 0.1f), new Vector3(2.7f, 0.14f, 2.9f), 0.03f);
            sk.Box(skin.prisonLamp, new Vector3(0f, 1.7f, 1.11f), new Vector3(1.3f, 0.8f, 0.04f), 0.01f);
            sk.Box(skin.prisonLamp, new Vector3(1.11f, 1.7f, 0f), new Vector3(0.04f, 0.8f, 1.2f), 0.01f);
            sk.Cyl(skin.prisonSteel, new Vector3(1.9f, 0f, 1.4f), new Vector3(1.9f, 1.1f, 1.4f), 0.12f, 0.1f, 6);
            for (int k = 0; k < 6; k++)
                sk.Box(k % 2 == 0 ? skin.prisonStripe : skin.prisonPaint, new Vector3(2.3f + k * 0.8f, 1.05f, 1.4f), new Vector3(0.8f, 0.12f, 0.1f), 0.01f);
            sk.Finish("JailBooth", true);
        }

        /// <summary>A prison van (its cab toward +Z): a boxy body with a band in the dimension's colour, small barred windows, a light bar.</summary>
        static void SculptJailVan(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailVan");
            sk.Box(skin.prisonPaint, new Vector3(0f, 1.5f, -0.5f), new Vector3(2.2f, 2.2f, 4.4f), 0.1f);
            sk.Ball(skin.prisonPaint, new Vector3(0f, 1.2f, 2.3f), new Vector3(2.1f, 1.5f, 1.6f), null, 0.5f, 8, 5);
            sk.Box(skin.prisonGlass, new Vector3(0f, 1.6f, 2.75f), new Vector3(1.8f, 0.6f, 0.3f), 0.05f, Quaternion.Euler(-16f, 0f, 0f));
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.prisonStripe, new Vector3(e * 1.11f, 1.2f, -0.5f), new Vector3(0.02f, 0.3f, 4.3f), 0.005f);
                for (int k = 0; k < 2; k++)
                {
                    sk.Box(skin.prisonGlass, new Vector3(e * 1.11f, 2f, -1.4f + k * 1.6f), new Vector3(0.03f, 0.4f, 0.7f), 0.005f);
                    for (int b = -1; b <= 1; b++) sk.Box(skin.prisonSteel, new Vector3(e * 1.13f, 2f, -1.4f + k * 1.6f + b * 0.2f), new Vector3(0.03f, 0.44f, 0.03f), 0.003f);
                }
                foreach (float z in new[] { 1.9f, -1.7f })
                    sk.Cyl(skin.prisonDark, new Vector3(e * 0.8f, 0.42f, z), new Vector3(e * 1.1f, 0.42f, z), 0.42f, 0.42f, 10, 0.04f);
            }
            sk.Box(skin.prisonLamp, new Vector3(0f, 2.68f, 1.4f), new Vector3(1.2f, 0.12f, 0.24f), 0.04f);
            sk.Finish("JailVan", true);
        }

        /// <summary>The prison ferry (its bow toward +Z): a blunt steel hull with a band in the dimension's colour, a wheelhouse with lit windows, a funnel, rails, a ramp at the stern.</summary>
        static void SculptJailFerry(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailFerry");
            HydroHull(sk, skin.prisonDark, 17f, 5.2f, 2.2f, 0.4f);
            sk.Box(skin.prisonSteel, new Vector3(0f, 1.45f, -0.8f), new Vector3(4.6f, 0.12f, 13.6f), 0.03f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.prisonStripe, new Vector3(e * 2.56f, 0.9f, -1f), new Vector3(0.04f, 0.3f, 12f), 0.01f);
                sk.Cyl(skin.prisonSteel, new Vector3(e * 2.2f, 2.5f, -6.6f), new Vector3(e * 2.2f, 2.5f, 3.4f), 0.03f, 0.03f, 4);
                for (int k = 0; k < 6; k++) sk.Cyl(skin.prisonSteel, new Vector3(e * 2.2f, 1.5f, -6.6f + k * 2f), new Vector3(e * 2.2f, 2.5f, -6.6f + k * 2f), 0.03f, 0.03f, 4);
            }
            sk.Box(skin.prisonPaint, new Vector3(0f, 2.9f, 2.6f), new Vector3(3.6f, 2.8f, 3.4f), 0.1f);
            sk.Box(skin.prisonLamp, new Vector3(0f, 3.4f, 4.32f), new Vector3(3f, 0.7f, 0.04f), 0.01f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.prisonLamp, new Vector3(e * 1.82f, 3.4f, 2.6f), new Vector3(0.04f, 0.7f, 2.4f), 0.01f);
            sk.Box(skin.prisonSteel, new Vector3(0f, 4.4f, 2.6f), new Vector3(4f, 0.14f, 3.8f), 0.04f);
            sk.Cyl(skin.prisonDark, new Vector3(0f, 4.4f, 0.4f), new Vector3(0f, 6.6f, 0.2f), 0.55f, 0.48f, 10);
            sk.Cyl(skin.prisonStripe, new Vector3(0f, 5.9f, 0.27f), new Vector3(0f, 6.3f, 0.23f), 0.57f, 0.55f, 10);
            sk.Box(skin.prisonSteel, new Vector3(0f, 1.2f, -8.4f), new Vector3(3.4f, 0.12f, 2.6f), 0.02f, Quaternion.Euler(-14f, 0f, 0f));
            sk.Cyl(skin.prisonSteel, new Vector3(0f, 4.5f, 3.4f), new Vector3(0f, 7.4f, 3.4f), 0.04f, 0.03f, 4);
            sk.Ball(skin.vampBatEye, new Vector3(0f, 7.5f, 3.4f), Vector3.one * 0.2f, null, 1f, 6, 4);
            sk.Finish("JailFerry", true);
        }

        /// <summary>
        /// The escape: a rope of knotted bed sheets hanging down the wall's outer face (the wall is
        /// behind it, toward -Z), and "out" metres away among the rocks a raft of planks lashed to
        /// oil drums, a paddle across it.
        /// </summary>
        static void SculptJailEscape(Transform root, Skin skin, float gap)
        {
            var sk = Sculpt.Begin(root, "JailEscape");
            var rope = new List<Vector3>();
            for (int k = 0; k <= 10; k++) rope.Add(new Vector3(Mathf.Sin(k * 1.3f) * 0.12f, 5.7f - k * 0.52f, 0.12f + Mathf.Sin(k * 0.8f) * 0.05f));
            var knots = new List<Key>();
            for (int k = 0; k <= 10; k++) knots.Add(Kr(k / 10f, k % 2 == 0 ? 0.11f : 0.055f));
            sk.Sweep(skin.prisonMattress, rope, knots.ToArray(), 5, Cap.Round, Cap.Round, 0.2f, true);
            var raft = new Vector3(1.5f, 0.3f, gap + 1.4f);
            for (int k = -1; k <= 1; k += 2)
                sk.Cyl(skin.prisonStripe, raft + new Vector3(-1.1f, 0f, k * 0.6f), raft + new Vector3(1.1f, 0f, k * 0.6f), 0.3f, 0.3f, 10, 0.03f);
            for (int k = 0; k < 6; k++)
                sk.Box(skin.prisonPaint, raft + new Vector3(-0.95f + k * 0.38f, 0.34f, 0f), new Vector3(0.32f, 0.06f, 2f), 0.01f, Quaternion.Euler(0f, (k % 3 - 1) * 3f, 0f));
            sk.Cyl(skin.prisonPaint, raft + new Vector3(-0.8f, 0.42f, -0.9f), raft + new Vector3(0.9f, 0.46f, 0.8f), 0.03f, 0.03f, 4);
            sk.Box(skin.prisonPaint, raft + new Vector3(1f, 0.47f, 0.9f), new Vector3(0.24f, 0.03f, 0.4f), 0.008f, Quaternion.Euler(0f, 42f, 0f));
            sk.Finish("JailEscape", false);
        }

        // ---------------- Waves and surf ----------------

        static Material s_waveMat;

        /// <summary>
        /// The waves on the bay (see Waves.shader): swells rolling across it with the wind, each with a white cap that
        /// builds, breaks and trails away; and surf rolling in on the island from every side, in sets, breaking into
        /// white wash against the rocks of its shore. (The user asked for the island to read as an island.) One flat
        /// quad for each, which the shader moves; shared by every dimension.
        /// </summary>
        static Mesh PrisonWaves(MazeLayout maze)
        {
            var rng = new System.Random(maze.size * 53 + 9);
            float R() => (float)rng.NextDouble();
            float shore = PrisonShore(maze), reach = ViewReach(maze) + 25f;
            const float y = 0.06f;   // (just over the water: its top is at 0.03)
            var pos = new List<Vector3>(); var corner = new List<Vector2>(); var cycle = new List<Vector4>(); var shape = new List<Vector4>(); var kind = new List<Vector2>();
            var tris = new List<int>();
            void Wave(Vector3 start, Vector2 dir, float travel, float halfLen, float halfDepth, float phase, float rate, float strength, float surf)
            {
                int i = pos.Count;
                var c = new Vector4(phase, rate, travel, R());
                var s = new Vector4(dir.x, dir.y, halfLen, halfDepth);
                for (int k = 0; k < 4; k++)
                {
                    pos.Add(new Vector3(start.x, y, start.z)); cycle.Add(c); shape.Add(s); kind.Add(new Vector2(strength, surf));
                    corner.Add(new Vector2(k == 0 || k == 3 ? -1f : 1f, k < 2 ? -1f : 1f));
                }
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
            }
            float Out(Vector3 p) => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));   // (how far out from the island's square)

            // Out in the bay: swells with the wind (a little either way), never across the island.
            var wind = new Vector2(0.8f, 0.6f).normalized;
            int count = Mathf.Clamp(Mathf.RoundToInt((4f * reach * reach - 4f * (shore + 4f) * (shore + 4f)) / 38f), 150, 1600);
            for (int k = 0; k < count; k++)
            {
                for (int tries = 0; tries < 8; tries++)
                {
                    var start = new Vector3((R() * 2f - 1f) * reach, 0f, (R() * 2f - 1f) * reach);
                    float turn = (R() - 0.5f) * 50f * Mathf.Deg2Rad;
                    var dir = new Vector2(wind.x * Mathf.Cos(turn) - wind.y * Mathf.Sin(turn), wind.x * Mathf.Sin(turn) + wind.y * Mathf.Cos(turn));
                    float travel = 8f + R() * 7f, halfLen = 2.6f + R() * 3.4f;
                    var d3 = new Vector3(dir.x, 0f, dir.y); var side = new Vector3(-dir.y, 0f, dir.x) * (halfLen * 1.3f);
                    var end = start + d3 * travel;
                    float clear = shore + 3.5f;
                    if (Out(start) < clear || Out(end) < clear || Out(start + side) < clear || Out(start - side) < clear || Out(end + side) < clear || Out(end - side) < clear) continue;
                    Wave(start, dir, travel, halfLen, 0.8f + R() * 0.5f, R(), 1f / (6f + R() * 4f), 0.3f + R() * 0.7f, 0f);   // (strong ones break white; weak ones are just a swell)
                    break;
                }
            }

            // The surf: along every side of the island, rolling in from a few metres out and breaking on the rocks.
            // Each side has its sets (a run of waves coming in one after another, then a lull), so it reads as surf.
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward; var along = rot * Vector3.right;
                var inward = new Vector2(-outward.x, -outward.z);
                float setPhase = R();
                for (float x = -(shore + 2f); x <= shore + 2f; x += 3f)
                {
                    var start = outward * (shore + 6.5f + R() * 0.8f) + along * (x + (R() - 0.5f) * 0.8f);
                    // (Along the side, each a beat after the last: the set rolls in along the shore.)
                    float phase = Mathf.Repeat(setPhase + x * 0.011f + R() * 0.07f, 1f);
                    Wave(start, inward, 5.2f, 2.2f + R() * 1f, 0.9f, phase, 1f / (5.5f + R()), 0.8f, 1f);
                }
                // The corner beyond this side's end: surf coming in on the diagonal.
                var cornerDir = (outward + along).normalized;
                for (int k = -1; k <= 1; k++)
                {
                    var at = cornerDir * ((shore + 5f) * 1.41f) + Vector3.Cross(Vector3.up, cornerDir) * (k * 2.2f);
                    Wave(at, new Vector2(-cornerDir.x, -cornerDir.z), 4.4f, 1.8f, 0.6f, Mathf.Repeat(setPhase + 0.3f + k * 0.03f, 1f), 1f / (5.5f + R()), 0.85f, 1f);
                }
            }

            var mesh = new Mesh { name = "PrisonWaves", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pos); mesh.SetUVs(0, corner); mesh.SetUVs(1, cycle); mesh.SetUVs(2, shape); mesh.SetUVs(3, kind);
            mesh.SetTriangles(tris, 0, false);
            mesh.bounds = new Bounds(new Vector3(0f, y, 0f), new Vector3(reach * 2f + 30f, 2f, reach * 2f + 30f));
            return mesh;
        }

        /// <summary>Show the waves in this dimension (the same waves in every one, drawn with one material).</summary>
        static void AddWaves(Transform parent, Mesh field, int layer)
        {
            if (field == null) return;
            if (s_waveMat == null)
            {
                var shader = Shader.Find("Lenticular/Waves");
                if (shader == null) return;
                s_waveMat = new Material(shader) { name = "PrisonWaves" };
            }
            var go = new GameObject("Waves") { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = field;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = s_waveMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ---------------- On the water ----------------

        /// <summary>The lighthouse on its rock: a plain grey tower with a dark band, a railed gallery and a lantern burning cold white under a steel cap.</summary>
        static void SculptJailLighthouse(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailLighthouse");
            sk.Ball(skin.prisonRock, new Vector3(0f, -0.6f, 0f), new Vector3(11f, 3.4f, 9.6f), null, 0.9f, 12, 6, -10f, 90f);
            for (int k = 0; k < 5; k++)
            {
                float s = 1.2f + (k % 3) * 0.6f;
                sk.Ball(skin.prisonRock, Radial(k * 1.26f) * 4.8f + Vector3.up * (s * 0.1f), new Vector3(s * 1.6f, s, s * 1.2f), Quaternion.Euler(0f, k * 60f, 0f), 0.8f, 7, 4);
            }
            const float b = 1f, top = PrisonLanternHeight - 1.1f;
            sk.Sweep(skin.prisonConcrete, new[] { new Vector3(0f, b, 0f), new Vector3(0f, top, 0f) }, new[] { Kr(0f, 1.7f), Kr(0.5f, 1.4f, skin.prisonDark), Kr(0.62f, 1.33f, skin.prisonConcrete), Kr(1f, 1.1f) }, 12, Cap.Flat, Cap.Flat, 1.5f, false);
            sk.Cyl(skin.prisonSteel, new Vector3(0f, top, 0f), new Vector3(0f, top + 0.2f, 0f), 1.7f, 1.7f, 12);
            sk.Torus(skin.prisonSteel, new Vector3(0f, top + 1.1f, 0f), 1.65f, 0.035f, null, 14, 3);
            sk.Cyl(skin.prisonLamp, new Vector3(0f, top + 0.2f, 0f), new Vector3(0f, top + 1.9f, 0f), 0.9f, 0.9f, 10);
            for (int k = 0; k < 6; k++) sk.Cyl(skin.prisonSteel, Radial(k * Mathf.PI / 3f) * 0.92f + Vector3.up * (top + 0.2f), Radial(k * Mathf.PI / 3f) * 0.92f + Vector3.up * (top + 1.9f), 0.04f, 0.04f, 4);
            sk.Ball(skin.prisonSteel, new Vector3(0f, top + 1.9f, 0f), new Vector3(2.2f, 1.6f, 2.2f), null, 1f, 10, 4, 0f, 90f);
            sk.Finish("JailLighthouse", false);
        }

        /// <summary>A marker buoy: a dark float under a little lattice tower with a red light on top.</summary>
        static void SculptJailBuoy(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailBuoy");
            sk.Ball(skin.prisonDark, new Vector3(0f, 0.15f, 0f), new Vector3(1.5f, 0.8f, 1.5f), null, 1f, 8, 5);
            for (int k = 0; k < 3; k++) sk.Cyl(skin.prisonSteel, Radial(k * 2.1f) * 0.5f + Vector3.up * 0.4f, new Vector3(0f, 2.1f, 0f), 0.03f, 0.03f, 4);
            sk.Ball(skin.vampBatEye, new Vector3(0f, 2.2f, 0f), Vector3.one * 0.26f, null, 1f, 6, 4);
            sk.Finish("JailBuoy", false);
        }

        /// <summary>A patrol boat (its bow toward +Z): a dark hull with a band in the dimension's colour, a wheelhouse with lit windows, a searchlight on its roof, foam at its stern.</summary>
        static void SculptJailPatrolBoat(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailPatrolBoat");
            HydroHull(sk, skin.prisonDark, 8.4f, 2.6f, 1.2f, 0.3f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.prisonStripe, new Vector3(e * 1.25f, 0.55f, -0.6f), new Vector3(0.04f, 0.18f, 5f), 0.01f);
            sk.Box(skin.prisonSteel, new Vector3(0f, 0.92f, -0.4f), new Vector3(2.1f, 0.06f, 6.2f), 0.02f);
            sk.Box(skin.prisonPaint, new Vector3(0f, 1.6f, 0.3f), new Vector3(1.8f, 1.4f, 2.4f), 0.08f);
            sk.Box(skin.prisonLamp, new Vector3(0f, 1.8f, 1.52f), new Vector3(1.5f, 0.5f, 0.04f), 0.01f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.prisonLamp, new Vector3(e * 0.92f, 1.8f, 0.3f), new Vector3(0.04f, 0.5f, 1.7f), 0.01f);
            sk.Cyl(skin.prisonSteel, new Vector3(0f, 2.3f, 0.6f), new Vector3(0f, 2.55f, 0.6f), 0.2f, 0.24f, 8);
            sk.Cyl(skin.prisonSteel, new Vector3(0f, 2.3f, -0.4f), new Vector3(0f, 3.6f, -0.5f), 0.03f, 0.02f, 4);
            sk.Ball(skin.vampBatEye, new Vector3(0f, 3.65f, -0.5f), Vector3.one * 0.14f, null, 1f, 5, 3);
            sk.Finish("JailPatrolBoat", false);
        }

        /// <summary>The helicopter (its nose toward +Z), without its rotor: a dark body with a band in the dimension's colour, a glazed nose, a tail boom and fin, skids, a red light under its tail.</summary>
        static void SculptJailHelicopter(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailHelicopter");
            sk.Ball(skin.prisonDark, new Vector3(0f, 1.5f, 0.2f), new Vector3(1.9f, 1.9f, 3.4f), null, 0.7f, 10, 6);
            sk.Ball(skin.prisonGlass, new Vector3(0f, 1.5f, 1.35f), new Vector3(1.6f, 1.45f, 1.5f), null, 0.8f, 10, 6);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.prisonStripe, new Vector3(e * 0.94f, 1.5f, -0.2f), new Vector3(0.03f, 0.3f, 2.2f), 0.008f);
            sk.Cyl(skin.prisonDark, new Vector3(0f, 1.75f, -1.2f), new Vector3(0f, 2.05f, -5f), 0.32f, 0.1f, 8);
            sk.Box(skin.prisonStripe, new Vector3(0f, 2.55f, -4.9f), new Vector3(0.08f, 1.3f, 0.7f), 0.02f, Quaternion.Euler(-20f, 0f, 0f));
            foreach (float turn in new[] { 20f, 110f })                                                                                           // the tail rotor
                sk.Box(skin.prisonSteel, new Vector3(0.16f, 2.1f, -5f), new Vector3(0.03f, 1.4f, 0.1f), 0.008f, Quaternion.Euler(turn, 0f, 0f));
            sk.Cyl(skin.prisonSteel, new Vector3(0f, 2.4f, 0f), new Vector3(0f, 2.95f, 0f), 0.1f, 0.08f, 6);
            sk.Ball(skin.vampBatEye, new Vector3(0f, 1.6f, -4.6f), Vector3.one * 0.16f, null, 1f, 5, 3);
            sk.Ball(skin.prisonLamp, new Vector3(0f, 0.7f, 1.3f), new Vector3(0.4f, 0.3f, 0.4f), null, 1f, 6, 4);                              // the searchlight under its nose
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Cyl(skin.prisonSteel, new Vector3(e * 0.9f, 0.1f, -1.4f), new Vector3(e * 0.9f, 0.1f, 1.7f), 0.05f, 0.05f, 5);
                foreach (float z in new[] { -0.7f, 0.9f }) sk.Cyl(skin.prisonSteel, new Vector3(e * 0.6f, 0.8f, z), new Vector3(e * 0.9f, 0.1f, z), 0.035f, 0.035f, 4);
            }
            sk.Finish("JailHelicopter", false);
        }

        /// <summary>The helicopter's main rotor (turning about its own Y): a hub and four long blades.</summary>
        static void SculptJailRotor(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "JailRotor");
            sk.Cyl(skin.prisonSteel, new Vector3(0f, -0.08f, 0f), new Vector3(0f, 0.12f, 0f), 0.2f, 0.16f, 8);
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0f, k * 90f, 0f);
                sk.Box(skin.prisonDark, q * new Vector3(2.2f, 0.05f, 0f), new Vector3(4.3f, 0.04f, 0.3f), 0.01f, q);
            }
            sk.Finish("JailRotor", false);
        }
    }
}
