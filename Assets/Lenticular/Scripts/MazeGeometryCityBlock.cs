using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The city round the Construction Site.
    //
    // The site's hoarding now stands in the middle of a city block. A street runs all the way
    // round it (pavements, a dashed centre line, zebra crossings, lamp posts, traffic lights at
    // the corners, trees in planters, a bus shelter, cars parked along the kerb) and traffic
    // drives it both ways: a cement mixer with its drum turning, a dump truck, a bus, cars.
    // The site has a gate on to it, with a gateman's cabin and a barrier. Across the street are
    // rows of buildings (stone, brick and glass fronts over shop windows and awnings; water
    // tanks, aerials and hoardings on their roofs), an avenue leading away between them, and
    // three more sites: two towers going up floor by floor inside scaffolding, each under a
    // tower crane that slews slowly round with a load on its hook, and a plot where a pile
    // driver hammers beside a digger. Taller towers stand behind, and the skyline fades into the
    // haze. Gulls wheel over the roofs, an airliner crosses high up, and sparks fall from the
    // welders on the steel.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): everything fixed is sculpted and combined once
    // per maze size and shared by every dimension; whatever moves is each dimension's own.
    public static partial class MazeGeometry
    {
        // Out from the hoarding (at PerimeterRing): pavement, the street (two lanes and a parking lane), pavement, buildings.
        const float CityKerb = 3f, CityRoadEnd = 13.5f, CityFronts = 17f, CityCraneHeight = 52f;
        static float CityLane(MazeLayout maze, bool inner) => PerimeterRing(maze) + (inner ? 5.6f : 9.4f);
        /// <summary>The three other sites, each in the middle of a side of the block: the two towers going up (east and west), and the piling plot (north).</summary>
        static Vector3 CitySkeletonAt(MazeLayout maze, int which) => new Vector3((which == 0 ? 1f : -1f) * (PerimeterRing(maze) + CityFronts + 9f), 0f, 0f);
        static Vector3 CityCraneAt(MazeLayout maze, int which) => CitySkeletonAt(maze, which) + new Vector3(0f, 0f, which == 0 ? 12.5f : -12.5f);
        static Vector3 CityPilingAt(MazeLayout maze) => new Vector3(0f, 0f, PerimeterRing(maze) + CityFronts + 9f);

        /// <summary>The city block (shared), and its traffic, cranes, pile driver, gulls and airliner (this dimension's own).</summary>
        public static void AddConstructionOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "ConstructionCity";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildCityBlock(temp, maze, skin));
                float ring = PerimeterRing(maze), reach = ViewReach(maze);
                var rng = new System.Random(maze.size * 47 + 3);
                float R() => (float)rng.NextDouble();

                // Welders' sparks on the towers going up.
                if (cache.motes == null)
                {
                    var at = new List<Vector3>();
                    for (int w = 0; w < 2; w++)
                        for (int k = 0; k < 5; k++)
                        {
                            var spot = CitySkeletonAt(maze, w) + new Vector3((R() - 0.5f) * 14f, 16f + (k % 3) * 3.2f + 0.6f, (R() - 0.5f) * 10f);
                            for (int m = 0; m < 7; m++) at.Add(spot + new Vector3((R() - 0.5f) * 0.5f, -R() * 1.4f, (R() - 0.5f) * 0.5f));
                        }
                    cache.motes = MoteField(at, 79, 0.1f, 0.4f, 0.1f, 0.5f);
                }
                AddMotes(parent, "WeldingSparks", cache.motes, skin.siteLamp, 1.1f, layer);

                var life = new GameObject("CityLife") { layer = layer }.transform;
                life.SetParent(parent, false);
                Transform Mover(string name, Transform under = null, float scale = 1f)
                {
                    var t = new GameObject(name) { layer = layer }.transform;
                    t.SetParent(under != null ? under : life, false);
                    t.localScale = Vector3.one * scale;
                    return t;
                }

                // Traffic round the block: the inner lane one way, the outer lane the other.
                var lanes = new[] { PathLoop.RoundedRect(CityLane(maze, true), CityLane(maze, true), 3.4f, 0.04f), PathLoop.RoundedRect(CityLane(maze, false), CityLane(maze, false), 7f, 0.04f) };
                var paints = new[] { skin.raceRed, skin.raceBlue, skin.raceYellow, skin.raceTent, skin.racePost };
                float lap = lanes[0].Length > 0 ? CityLane(maze, true) * 8f : 100f;
                for (int k = 0; k < 8; k++)
                {
                    int lane = k % 2;
                    var vehicle = Mover(k == 0 ? "CementMixer" : k == 1 ? "DumpTruck" : k == 2 ? "Bus" : "Car");
                    if (k == 0)
                    {
                        SculptCityMixer(vehicle, skin);
                        var drum = Mover("Drum", vehicle);
                        drum.localPosition = new Vector3(0f, 2.35f, -1.3f);
                        drum.localRotation = Quaternion.Euler(13f, 0f, 0f);
                        SculptCityMixerDrum(drum, skin);
                        var churn = drum.gameObject.AddComponent<OrbitDrift>();
                        churn.centre = drum.localPosition; churn.spinAxis = Vector3.forward; churn.spinSpeed = 70f;
                    }
                    else if (k == 1) SculptCityDumpTruck(vehicle, skin);
                    else if (k == 2) SculptCityBus(vehicle, skin);
                    else SculptParkedCar(vehicle, skin, paints[k % paints.Length]);
                    LayerAll(vehicle, layer);
                    // Driven as a queue (TrafficLane): a faster car closes up behind a slower one and follows it,
                    // never through it; everyone slows for the corners. (The lane is shared by every dimension.)
                    var drive = vehicle.gameObject.AddComponent<TrafficDriver>();
                    drive.lane = TrafficLane.For(lanes[lane], lane == 1);
                    drive.slot = k / 2;
                    drive.cruise = k < 3 ? 6.5f : 8.5f + (k % 3);
                    drive.startU = k * lap / 8f + R() * 6f;
                }

                // The two tower cranes slewing slowly, loads on their hooks; the pile driver's hammer rising and falling.
                for (int w = 0; w < 2; w++)
                {
                    var top = Mover("CraneTop");
                    top.localPosition = CityCraneAt(maze, w) + Vector3.up * CityCraneHeight;
                    top.localRotation = Quaternion.Euler(0f, w == 0 ? 200f : 40f, 0f);
                    SculptCityCraneTop(top, skin);
                    LayerAll(top, layer);
                    var slew = top.gameObject.AddComponent<OrbitDrift>();
                    slew.centre = top.localPosition; slew.spinAxis = Vector3.up; slew.spinSpeed = w == 0 ? 3.2f : -2.4f;
                }
                {
                    var hammer = Mover("PileHammer");
                    SculptCityPileHammer(hammer, skin);
                    LayerAll(hammer, layer);
                    var strike = hammer.gameObject.AddComponent<OrbitDrift>();
                    strike.centre = CityPilingAt(maze) + new Vector3(-4f, 9.4f, 1.05f);   // (it comes down on the head of the pile) strike.bob = 2.6f; strike.bobSpeed = 2.4f;
                }

                // Gulls over the roofs; an airliner high above.
                for (int k = 0; k < 5; k++)
                {
                    var gull = Mover("Gull", null, 1.6f + R() * 0.5f);
                    SculptHydroGull(gull, skin, k);
                    LayerAll(gull, layer);
                    var wheel = gull.gameObject.AddComponent<OrbitDrift>();
                    wheel.centre = Radial(R() * Mathf.PI * 2f) * (ring + 10f + R() * 30f) + Vector3.up * (24f + R() * 16f);
                    wheel.radius = 7f + R() * 9f;
                    wheel.speed = (k % 2 == 0 ? 1f : -1f) * (5f + R() * 2f) / wheel.radius;
                    wheel.phase = R() * 6.28f; wheel.bob = 1.5f; wheel.bobSpeed = 0.3f + R() * 0.2f;
                    wheel.faceTravel = true; wheel.bank = wheel.speed > 0f ? 16f : -16f;
                    wheel.keepClear = true; wheel.size = 1.6f;   // (over the scenery and the other gulls, never through them)
                }
                var jet = Mover("Airliner", null, 1.6f);
                SculptCityAirliner(jet, skin);
                LayerAll(jet, layer);
                var cruise = jet.gameObject.AddComponent<OrbitDrift>();
                cruise.centre = Vector3.up * 130f; cruise.radius = reach + 150f; cruise.speed = 55f / cruise.radius;
                cruise.phase = 3f; cruise.faceTravel = true; cruise.bank = 4f;
                cruise.keepClear = true;   // (up over the tallest towers on the skyline)
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildCityBlock(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(4471);
            float R() => (float)rng.NextDouble();
            float ring = PerimeterRing(maze), reach = ViewReach(maze);
            float kerb = ring + CityKerb, roadEnd = ring + CityRoadEnd, fronts = ring + CityFronts;
            const float far = 320f;

            // ---- The ground: the street round the block, the avenue leading south, paving everywhere else ----
            void Frame(string name, float inner, float outer, float y, Material mat)
            {
                float mid = (inner + outer) / 2f, across = outer - inner;
                WorldUVSlab(name, parent, new Vector3(0f, y, mid), new Vector3(outer * 2f, 0.1f, across), mat, 3f);
                WorldUVSlab(name, parent, new Vector3(0f, y, -mid), new Vector3(outer * 2f, 0.1f, across), mat, 3f);
                WorldUVSlab(name, parent, new Vector3(mid, y, 0f), new Vector3(across, 0.1f, inner * 2f), mat, 3f);
                WorldUVSlab(name, parent, new Vector3(-mid, y, 0f), new Vector3(across, 0.1f, inner * 2f), mat, 3f);
            }
            Frame("Pavement", ring + 0.1f, kerb, 0.03f, skin.siteConcrete);
            Frame("Street", kerb, roadEnd, -0.02f, skin.raceAsphalt);
            Frame("Paving", roadEnd, far, 0.03f, skin.siteConcrete);
            WorldUVSlab("Avenue", parent, new Vector3(0f, 0.05f, -(roadEnd + far) / 2f), new Vector3(11f, 0.1f, far - roadEnd + 0.01f), skin.raceAsphalt, 3f);
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward; var side = rot * Vector3.right;
                // The centre line, dashed; a zebra crossing a third of the way along.
                float line = ring + 7.5f;
                for (float x = -line + 2f; x < line; x += 5f)
                    Prop("CentreLine", parent, PrimitiveType.Cube, outward * line + side * x + Vector3.up * 0.045f, rot, new Vector3(2.4f, 0.02f, 0.16f), skin.siteWhite, false);
                for (int z = 0; z < 8; z++)
                    Prop("Zebra", parent, PrimitiveType.Cube, outward * (kerb + 0.7f + z * 1.3f) + side * (ring * 0.45f) + Vector3.up * 0.045f, rot, new Vector3(3.4f, 0.02f, 0.6f), skin.siteWhite, false);
            }
            for (float z = roadEnd + 4f; z < far; z += 9f)
                Prop("CentreLine", parent, PrimitiveType.Cube, new Vector3(0f, 0.11f, -z), Quaternion.identity, new Vector3(0.16f, 0.02f, 3.4f), skin.siteWhite, false);

            // ---- Along the street ----
            var lamp = Frozen("CityLamp", r => SculptCityLamp(r, skin));
            var signal = Frozen("CityTrafficLight", r => SculptCityTrafficLight(r, skin));
            var tree = Frozen("RaceTree", r => SculptRaceTree(r, skin, 0));
            var bodywork = new[] { skin.raceRed, skin.raceBlue, skin.raceYellow, skin.raceTent, skin.racePost, skin.vampIron };
            var parked = new List<(Mesh, Material)>[bodywork.Length];
            for (int k = 0; k < bodywork.Length; k++) { var paint = bodywork[k]; parked[k] = Frozen("ParkedCar", r => SculptParkedCar(r, skin, paint)); }
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward; var side = rot * Vector3.right;
                float run = roadEnd;
                for (float x = -run + 7f; x < run - 4f; x += 14f)
                {
                    PlaceShape(lamp, parent, outward * (roadEnd + 0.6f) + side * x, Quaternion.LookRotation(-outward), Vector3.one);
                    var planter = outward * (roadEnd + 1.6f) + side * (x + 7f);
                    if (s == 2 && Mathf.Abs(x + 7f) < 8f) continue;                              // (the avenue's mouth)
                    Prop("Planter", parent, PrimitiveType.Cube, planter + Vector3.up * 0.3f, rot, new Vector3(1.6f, 0.6f, 1.6f), skin.siteConcrete, false);
                    PlaceShape(tree, parent, planter + Vector3.up * 0.5f, Quaternion.Euler(0f, x * 31f, 0f), Vector3.one * 0.62f);
                }
                // Cars along the kerb (not at the corners, the crossing or the avenue).
                for (float x = -run + 12f; x < run - 12f; x += 5.4f)
                {
                    if (R() < 0.3f || Mathf.Abs(x - ring * 0.45f) < 4.5f || (s == 2 && Mathf.Abs(x) < 9f)) continue;
                    PlaceShape(parked[rng.Next(bodywork.Length)], parent, outward * (ring + 12.3f) + side * x, rot * Quaternion.Euler(0f, 90f + (R() - 0.5f) * 4f, 0f), Vector3.one);
                }
                var corner = (outward + side) * (kerb - 0.9f);
                PlaceShape(signal, parent, corner, Quaternion.LookRotation(-side), Vector3.one);
            }
            PlaceShape(Frozen("CityBusStop", r => SculptCityBusStop(r, skin)), parent, new Vector3(-ring * 0.4f, 0f, roadEnd + 1.5f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, true);
            // The site's gate on to the street, in the middle of its south side.
            PlaceShape(Frozen("CityGate", r => SculptCityGate(r, skin)), parent, new Vector3(0f, 0f, -(ring + 0.1f)), Quaternion.Euler(0f, 180f, 0f), Vector3.one, true);

            // ---- Across the street: rows of buildings, the three other sites among them, a tower on each corner ----
            var facades = new[] { skin.siteFacadeA, skin.siteFacadeB, skin.siteFacadeC };
            var sizes = new[] { new Vector3(14f, 18f, 14f), new Vector3(18f, 30f, 15f), new Vector3(13f, 44f, 16f) };
            var catalogue = new List<(Mesh, Material)>[9];
            for (int k = 0; k < 9; k++)
            {
                int which = k;
                catalogue[k] = Frozen("CityTower", r => SculptCityTower(r, skin, facades[which % 3], sizes[which / 3], which, "CityTower" + which));
            }
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward; var side = rot * Vector3.right;
                var face = Quaternion.LookRotation(-outward);
                float lot = s == 2 ? 6.5f : s == 0 ? 13f : 16f;                                                    // (kept open in the middle: a site, or on the south side the avenue)
                float x = -fronts;
                int n = s * 5;
                while (x < fronts - 6f)
                {
                    int k = Hash(n++ * 7 + 3) % 9;
                    // (Nothing tall right beside the cranes.)
                    if ((s == 1 || s == 3) && Mathf.Abs(x) < 46f) k %= 3;
                    var size = sizes[k / 3];
                    float w = size.x * (0.9f + R() * 0.25f);
                    if (x < lot && x + w > -lot) { x = lot; continue; }
                    if (x + w > fronts) break;
                    PlaceShape(catalogue[k], parent, outward * (fronts + size.z / 2f) + side * (x + w / 2f), face, new Vector3(w / size.x, 0.85f + R() * 0.35f, 1f), true);
                    x += w + 1.4f;
                }
                var cornerLot = (outward + side) * (fronts + 10f);
                PlaceShape(catalogue[6 + s % 3], parent, cornerLot, Quaternion.LookRotation(-(outward + side).normalized), new Vector3(1.35f, 1.1f + (s % 2) * 0.3f, 1.2f), true);
            }
            var skeleton = Frozen("CitySkeleton", r => SculptCitySkeleton(r, skin));
            var mast = Frozen("CityCraneMast", r => SculptCityCraneMast(r, skin));
            for (int w = 0; w < 2; w++)
            {
                PlaceShape(skeleton, parent, CitySkeletonAt(maze, w), Quaternion.Euler(0f, w == 0 ? -90f : 90f, 0f), Vector3.one, true);
                PlaceShape(mast, parent, CityCraneAt(maze, w), Quaternion.identity, Vector3.one, true);
            }
            PlaceShape(Frozen("CityPiling", r => SculptCityPiling(r, skin)), parent, CityPilingAt(maze), Quaternion.identity, Vector3.one, true);

            // ---- Behind them: taller towers, then the skyline fading into the haze; clouds ----
            var space = new Spacing();
            ReserveBar(space, new Vector3(0f, 0f, -fronts), new Vector3(0f, 0f, -far), 9f);
            for (int w = 0; w < 2; w++) Reserve(space, CityCraneAt(maze, w), 34f);   // (nothing tall inside the cranes' swing)
            for (int k = 0; k < 20; k++)
            {
                int shape = 3 + Hash(k * 13 + 1) % 6;
                if (!space.OnRing(rng, fronts * 1.42f + 12f, fronts * 1.42f + 62f, 12f, out var p, angle: (k + R() * 0.7f) / 20f * Mathf.PI * 2f, gap: 2f)) continue;
                PlaceShape(catalogue[shape], parent, p, Quaternion.LookRotation(-p.normalized) * Quaternion.Euler(0f, Mathf.Round(R() * 3f) * 90f, 0f), new Vector3(1.2f + R() * 0.3f, 1.3f + R() * 1.2f, 1.2f + R() * 0.3f));
            }
            for (int k = 0; k < 40; k++)
            {
                var p = Radial((k + R() * 0.8f) / 40f * Mathf.PI * 2f) * (fronts * 1.42f + 80f + R() * 110f);
                if (Mathf.Abs(p.x) < 14f && p.z < 0f) continue;                                    // (not across the avenue)
                float h = 30f + R() * R() * 110f, w = 16f + R() * 16f;
                Prop("Skyline", parent, PrimitiveType.Cube, p + Vector3.up * (h / 2f), Quaternion.Euler(0f, R() * 90f, 0f), new Vector3(w, h, w * (0.7f + R() * 0.5f)), facades[k % 3], false);
            }
            var clouds = new[] { Frozen("Cloud", r => SculptCloud(r, skin, 0)), Frozen("Cloud", r => SculptCloud(r, skin, 1)) };
            for (int k = 0; k < 10; k++)
                PlaceShape(clouds[k % 2], parent, Radial((k + R() * 0.8f) / 10f * Mathf.PI * 2f) * (140f + R() * 140f) + Vector3.up * (120f + R() * 40f), Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (1.2f + R() * 1.4f));
        }

        // ---------------- Buildings ----------------

        /// <summary>
        /// A city building (its street front toward +Z, standing on the origin): shop windows and
        /// awnings at street level under rows of windows in its own kind of front, a parapet, and
        /// on the roof a plant room with a water tank on legs, an aerial, or a hoarding in the
        /// dimension's colour. (size: width, height, depth.)
        /// </summary>
        static void SculptCityTower(Transform root, Skin skin, Material front, Vector3 size, int style, string key)
        {
            var sk = Sculpt.Begin(root, key);
            float w = size.x, h = size.y, d = size.z;
            sk.Box(skin.siteGlass, new Vector3(0f, 1.9f, 0f), new Vector3(w - 0.3f, 3.8f, d - 0.3f), 0.04f);
            sk.Box(front, new Vector3(0f, 3.8f + (h - 3.8f) / 2f, 0f), new Vector3(w, h - 3.8f, d), 0.05f, null, 2, 0.05f);
            sk.Box(skin.siteConcrete, new Vector3(0f, 3.95f, 0f), new Vector3(w + 0.5f, 0.3f, d + 0.5f), 0.04f);
            sk.Box(skin.siteConcrete, new Vector3(0f, h + 0.3f, 0f), new Vector3(w + 0.2f, 0.6f, d + 0.2f), 0.05f);
            var awnings = new[] { skin.raceRed, skin.raceBlue, skin.raceYellow, skin.raceHill };
            int shops = Mathf.Max(2, Mathf.RoundToInt(w / 4.5f));
            for (int k = 0; k < shops; k++)
                sk.Box(awnings[(k + style) % 4], new Vector3((k + 0.5f - shops / 2f) * (w / shops), 3.3f, d / 2f + 0.6f), new Vector3(w / shops - 0.6f, 0.08f, 1.4f), 0.01f, Quaternion.Euler(16f, 0f, 0f));
            sk.Box(skin.siteSteel, new Vector3(w * 0.15f, h + 1.7f, -d * 0.1f), new Vector3(w * 0.3f, 2.2f, d * 0.3f), 0.05f);
            if (style % 3 == 0)
            {
                var tank = new Vector3(-w * 0.24f, h + 0.6f, d * 0.12f);
                foreach (float e in new[] { -1f, 1f })
                foreach (float f in new[] { -1f, 1f })
                    sk.Cyl(skin.siteSteel, tank + new Vector3(e * 0.9f, 0f, f * 0.9f), tank + new Vector3(e * 0.9f, 2f, f * 0.9f), 0.07f, 0.07f, 4);
                sk.Cyl(skin.siteWood, tank + Vector3.up * 2f, tank + Vector3.up * 4.4f, 1.35f, 1.4f, 12);
                sk.Cyl(skin.siteRust, tank + Vector3.up * 4.4f, tank + Vector3.up * 5.3f, 1.55f, 0.06f, 12);
            }
            else if (style % 3 == 1)
            {
                // A hoarding on the roof, facing the street.
                foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.siteSteel, new Vector3(e * w * 0.3f, h + 0.6f, d * 0.3f), new Vector3(e * w * 0.3f, h + 5.4f, d * 0.3f), 0.1f, 0.1f, 5);
                sk.Box(skin.siteWhite, new Vector3(0f, h + 3.9f, d * 0.3f + 0.12f), new Vector3(w * 0.78f, 3.2f, 0.12f), 0.02f);
                sk.Box(skin.siteColor, new Vector3(0f, h + 3.9f, d * 0.3f + 0.2f), new Vector3(w * 0.72f, 2.7f, 0.06f), 0.01f);
            }
            else
            {
                sk.Cyl(skin.siteSteel, new Vector3(-w * 0.2f, h + 0.6f, 0f), new Vector3(-w * 0.2f, h + 8.5f, 0f), 0.08f, 0.03f, 5);
                sk.Ball(skin.vampBatEye, new Vector3(-w * 0.2f, h + 8.6f, 0f), Vector3.one * 0.3f, null, 1f, 6, 4);
            }
            sk.Finish("CityTower", true);
        }

        /// <summary>
        /// A tower going up (its street front toward +Z): eight floors of bare slab on columns,
        /// starter bars standing out of the top, scaffolding and planks up its front, safety
        /// netting in the dimension's colour round the upper floors, a hoist up one side, and
        /// pallets and a skip waiting on the top deck.
        /// </summary>
        static void SculptCitySkeleton(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CitySkeleton");
            const float w = 18f, d = 14f, storey = 3.2f;
            const int floors = 8;
            for (int f = 0; f <= floors; f++)
            {
                if (f > 0) sk.Box(skin.siteConcrete, new Vector3(0f, f * storey, 0f), new Vector3(w, 0.3f, d), 0.03f);
                for (int cx = 0; cx < 4; cx++)
                for (int cz = 0; cz < 3; cz++)
                {
                    var foot = new Vector3(-w / 2f + 0.6f + cx * (w - 1.2f) / 3f, f * storey, -d / 2f + 0.6f + cz * (d - 1.2f) / 2f);
                    if (f < floors) sk.Box(skin.siteConcrete, foot + Vector3.up * (storey / 2f), new Vector3(0.5f, storey, 0.5f), 0.02f);
                    else
                        foreach (float e in new[] { -1f, 1f })
                            sk.Cyl(skin.siteRust, foot + new Vector3(e * 0.14f, 0.1f, e * 0.14f), foot + new Vector3(e * 0.14f, 1.5f, e * 0.14f), 0.025f, 0.025f, 3);
                }
            }
            // The scaffold up the front: standards, ledgers at every floor, braces, planks.
            float front = d / 2f + 0.9f, top = floors * storey + 1.2f;
            for (int k = 0; k <= 6; k++)
            {
                float x = -w / 2f + k * w / 6f;
                sk.Cyl(skin.sitePipe, new Vector3(x, 0f, front), new Vector3(x, top, front), 0.04f, 0.04f, 4);
                if (k < 6 && k % 2 == 0) sk.Cyl(skin.sitePipe, new Vector3(x, 0f, front), new Vector3(x + w / 6f, top * 0.5f, front), 0.03f, 0.03f, 3);
            }
            for (int f = 1; f <= floors; f++)
            {
                sk.Cyl(skin.sitePipe, new Vector3(-w / 2f, f * storey + 1f, front), new Vector3(w / 2f, f * storey + 1f, front), 0.035f, 0.035f, 4);
                if (f % 2 == 1) sk.Box(skin.siteWood, new Vector3(0f, f * storey + 0.05f, front - 0.4f), new Vector3(w, 0.06f, 0.8f), 0.01f, null, 2, 0.6f);
            }
            for (int f = 5; f < floors; f++)
            foreach (float e in new[] { -1f, 1f })
                sk.Box(skin.sitePaint, new Vector3(e * (w / 2f + 0.06f), f * storey + storey / 2f, 0f), new Vector3(0.04f, storey - 0.5f, d - 0.4f), 0.005f);
            // The hoist, and what waits on the top deck.
            sk.Box(skin.siteSteel, new Vector3(0f, top / 2f, -d / 2f - 0.7f), new Vector3(0.4f, top, 0.4f), 0.02f);
            sk.Box(skin.siteColor, new Vector3(0f, 4.4f * storey, -d / 2f - 1.5f), new Vector3(1.6f, 2.4f, 1.3f), 0.04f);
            sk.Box(skin.siteWood, new Vector3(-4f, floors * storey + 0.55f, 1f), new Vector3(1.3f, 0.8f, 1.3f), 0.02f, null, 2, 0.6f);
            sk.Box(skin.siteWood, new Vector3(-2.4f, floors * storey + 0.4f, 1.4f), new Vector3(1.3f, 0.5f, 1.3f), 0.02f, null, 2, 0.6f);
            sk.Box(skin.sitePaint, new Vector3(4.5f, floors * storey + 0.75f, -2f), new Vector3(1.9f, 1.2f, 3.4f), 0.05f);
            sk.Finish("CitySkeleton", true);
        }

        // ---------------- Plant ----------------

        /// <summary>A tower crane's mast: a lattice in the dimension's colour on a concrete footing, fifty-two metres to the slewing ring.</summary>
        static void SculptCityCraneMast(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityCraneMast");
            const float w = 0.9f, bay = 4f;
            sk.Box(skin.siteConcrete, new Vector3(0f, 0.5f, 0f), new Vector3(4.4f, 1f, 4.4f), 0.05f);
            for (int c = 0; c < 4; c++)
            {
                var q = Quaternion.Euler(0f, c * 90f, 0f);
                sk.Cyl(skin.siteColor, q * new Vector3(w, 0.9f, w), q * new Vector3(w, CityCraneHeight, w), 0.09f, 0.09f, 4);
                for (int b = 0; b < Mathf.RoundToInt(CityCraneHeight / bay); b++)
                {
                    float y0 = 1f + b * bay, y1 = Mathf.Min(CityCraneHeight, y0 + bay);
                    sk.Cyl(skin.siteColor, q * new Vector3(-w, y0, w), q * new Vector3(w, y0, w), 0.045f, 0.045f, 3);
                    sk.Cyl(skin.siteColor, q * new Vector3(b % 2 == 0 ? -w : w, y0, w), q * new Vector3(b % 2 == 0 ? w : -w, y1, w), 0.04f, 0.04f, 3);
                }
            }
            sk.Finish("CityCraneMast", true);
        }

        /// <summary>
        /// The top of a tower crane (turning about its own Y on the mast, its jib along +Z): the
        /// slewing ring, the cab, the peak, a long lattice jib with the trolley and a hook
        /// carrying a bundle of steel, and the counter-jib with its weights.
        /// </summary>
        static void SculptCityCraneTop(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityCraneTop");
            const float jib = 28f, counter = 10f;
            sk.Cyl(skin.siteSteel, Vector3.zero, new Vector3(0f, 0.5f, 0f), 1.4f, 1.4f, 12);
            sk.Box(skin.siteWhite, new Vector3(1.2f, 1.5f, 0.9f), new Vector3(1.3f, 1.6f, 1.6f), 0.06f);
            sk.Box(skin.siteGlass, new Vector3(1.2f, 1.7f, 1.72f), new Vector3(1.1f, 0.9f, 0.06f), 0.01f);
            var peak = new Vector3(0f, 7.5f, 0f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Cyl(skin.siteColor, new Vector3(e * 0.7f, 0.5f, 0.7f), peak, 0.08f, 0.06f, 4);
                sk.Cyl(skin.siteColor, new Vector3(e * 0.7f, 0.5f, -0.7f), peak, 0.08f, 0.06f, 4);
                sk.Cyl(skin.siteColor, new Vector3(e * 0.6f, 1.2f, -counter), new Vector3(e * 0.6f, 1.2f, jib), 0.08f, 0.08f, 4);
            }
            sk.Cyl(skin.siteColor, new Vector3(0f, 2.4f, 1.5f), new Vector3(0f, 2.4f, jib), 0.07f, 0.07f, 4);
            int bays = 16;
            for (int b = 0; b < bays; b++)
            {
                float z0 = 1.5f + b * (jib - 1.5f) / bays, z1 = 1.5f + (b + 1) * (jib - 1.5f) / bays;
                foreach (float e in new[] { -1f, 1f })
                    sk.Cyl(skin.siteColor, new Vector3(e * 0.6f, 1.2f, z0), new Vector3(0f, 2.4f, z1), 0.035f, 0.035f, 3);
            }
            sk.Cyl(skin.siteSteel, peak, new Vector3(0f, 2.4f, jib * 0.7f), 0.03f, 0.03f, 3);
            sk.Cyl(skin.siteSteel, peak, new Vector3(0f, 1.3f, -counter), 0.03f, 0.03f, 3);
            for (int k = 0; k < 4; k++) sk.Box(skin.siteConcrete, new Vector3(0f, 0.4f, -counter + 1f + k * 0.95f), new Vector3(2f, 1.6f, 0.8f), 0.04f);
            // The trolley, the falls, the hook block and its load.
            var trolley = new Vector3(0f, 1f, jib * 0.6f);
            sk.Box(skin.siteSteel, trolley, new Vector3(1.4f, 0.3f, 1f), 0.03f);
            sk.Cyl(skin.siteRubber, trolley, trolley + Vector3.down * 13f, 0.03f, 0.03f, 3);
            sk.Box(skin.siteColor, trolley + Vector3.down * 13.4f, new Vector3(0.5f, 0.8f, 0.4f), 0.05f);
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.siteSteel, trolley + Vector3.down * 13.8f, trolley + new Vector3(0f, -15.6f, e * 2.6f), 0.02f, 0.02f, 3);
            for (int k = 0; k < 5; k++)
                sk.Box(skin.siteRust, trolley + new Vector3((k % 3 - 1) * 0.3f, -15.8f - (k / 3) * 0.3f, 0f), new Vector3(0.26f, 0.26f, 7f), 0.02f);
            sk.Finish("CityCraneTop", true);
        }

        /// <summary>
        /// The piling plot (its street side toward -Z): a fenced square of churned dirt with a
        /// pile driver (a tracked rig under a tall leader, a pile half driven at its foot), a
        /// digger with its arm out, spoil heaps and a stack of piles. (The hammer on the leader
        /// moves: it is each dimension's own.)
        /// </summary>
        static void SculptCityPiling(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityPiling");
            sk.Box(skin.siteDirt, new Vector3(0f, 0.12f, 0f), new Vector3(24f, 0.1f, 16f), 0.02f, null, 2, 0.3f);
            for (int k = 0; k < 13; k++)
            {
                float x = -12f + k * 2f;
                sk.Cyl(skin.siteSteel, new Vector3(x, 0f, -8f), new Vector3(x, 2.1f, -8f), 0.04f, 0.04f, 4);
                if (k < 12) sk.Box(k % 2 == 0 ? skin.sitePaint : skin.siteWhite, new Vector3(x + 1f, 1.1f, -8f), new Vector3(1.96f, 1.9f, 0.04f), 0.005f);
            }
            // The rig: tracks, body, the leader with the pile under it.
            var rig = new Vector3(-4f, 0.15f, -1.6f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.siteRubber, rig + new Vector3(e * 1.3f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 4.4f), 0.25f);
            sk.Box(skin.siteColor, rig + new Vector3(0f, 1.5f, -0.4f), new Vector3(2.6f, 1.5f, 3.2f), 0.1f);
            sk.Box(skin.siteGlass, rig + new Vector3(-0.7f, 1.9f, 1.22f), new Vector3(1f, 0.8f, 0.06f), 0.01f);
            sk.Box(skin.siteSteel, rig + new Vector3(0f, 7.6f, 1.9f), new Vector3(0.5f, 15.2f, 0.5f), 0.03f);
            sk.Cyl(skin.siteSteel, rig + new Vector3(0f, 2.2f, 0f), rig + new Vector3(0f, 12f, 1.7f), 0.07f, 0.07f, 4);
            sk.Box(skin.siteConcrete, rig + new Vector3(0f, 2.6f, 2.65f), new Vector3(0.4f, 5.6f, 0.4f), 0.02f);
            // The digger.
            var dig = new Vector3(5.5f, 0.15f, 1f); var slew = Quaternion.Euler(0f, -40f, 0f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.siteRubber, dig + new Vector3(e * 1.1f, 0.35f, 0f), new Vector3(0.5f, 0.7f, 3.6f), 0.22f);
            sk.Box(skin.siteColor, dig + slew * new Vector3(0f, 1.4f, -0.4f), new Vector3(2.2f, 1.3f, 2.8f), 0.1f, slew);
            sk.Box(skin.siteGlass, dig + slew * new Vector3(-0.6f, 1.9f, 0.9f), new Vector3(0.9f, 1.1f, 0.8f), 0.05f, slew);
            var elbow = dig + slew * new Vector3(0.4f, 3.9f, 3.4f); var wrist = dig + slew * new Vector3(0.4f, 1.2f, 5.6f);
            sk.Cyl(skin.siteColor, dig + slew * new Vector3(0.4f, 1.6f, 0.9f), elbow, 0.22f, 0.18f, 6);
            sk.Cyl(skin.siteColor, elbow, wrist, 0.17f, 0.13f, 6);
            sk.Ball(skin.siteSteel, wrist + Vector3.down * 0.4f, new Vector3(1.1f, 0.9f, 1f), slew, 0.7f, 8, 4, -90f, 20f);
            // Spoil heaps, and piles stacked ready.
            foreach (var (x, z, s) in new[] { (8.6f, -4.5f, 2.6f), (-9f, 4.5f, 3.2f), (2f, 5.5f, 2f) })
                sk.Sweep(skin.siteDirt, new[] { new Vector3(x, 0.1f, z), new Vector3(x + 0.2f, s * 0.75f, z) }, new[] { Kr(0f, s), Kr(0.6f, s * 0.45f), Kr(1f, 0.1f) }, 9, Cap.Flat, Cap.Round, 1f, true);
            for (int k = 0; k < 5; k++)
                sk.Box(skin.siteConcrete, new Vector3(-9.5f + (k % 3) * 0.5f, 0.35f + (k / 3) * 0.42f, -4.5f), new Vector3(0.4f, 0.4f, 6.5f), 0.02f);
            sk.Finish("CityPiling", true);
        }

        /// <summary>The pile driver's hammer (riding up and down the leader): a heavy block in the dimension's colour with a steel cap.</summary>
        static void SculptCityPileHammer(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityPileHammer");
            sk.Box(skin.siteColor, Vector3.zero, new Vector3(0.9f, 1.8f, 0.9f), 0.06f);
            sk.Box(skin.siteSteel, new Vector3(0f, -1f, 0f), new Vector3(0.7f, 0.3f, 0.7f), 0.04f);
            sk.Finish("CityPileHammer", true);
        }

        // ---------------- Street furniture ----------------

        /// <summary>A street lamp (its arm reaching toward +Z, over the road): a tall steel column and a lamp head.</summary>
        static void SculptCityLamp(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityLamp");
            sk.Cyl(skin.siteSteel, Vector3.zero, new Vector3(0f, 7.4f, 0f), 0.11f, 0.07f, 6);
            sk.Cyl(skin.siteSteel, new Vector3(0f, 7.3f, 0f), new Vector3(0f, 7.7f, 1.7f), 0.05f, 0.04f, 5);
            sk.Box(skin.siteWhite, new Vector3(0f, 7.66f, 1.9f), new Vector3(0.4f, 0.14f, 0.8f), 0.04f);
            sk.Finish("CityLamp", false);
        }

        /// <summary>A traffic light on a pole (facing +Z): red, amber and green in a black housing.</summary>
        static void SculptCityTrafficLight(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityTrafficLight");
            sk.Cyl(skin.siteSteel, Vector3.zero, new Vector3(0f, 3.4f, 0f), 0.08f, 0.07f, 6);
            sk.Box(skin.siteRubber, new Vector3(0f, 3.9f, 0f), new Vector3(0.36f, 1.1f, 0.3f), 0.04f);
            sk.Ball(skin.vampBatEye, new Vector3(0f, 4.25f, 0.16f), Vector3.one * 0.2f, null, 1f, 6, 4);
            sk.Ball(skin.siteLamp, new Vector3(0f, 3.9f, 0.16f), Vector3.one * 0.2f, null, 1f, 6, 4);
            sk.Ball(skin.raceHill, new Vector3(0f, 3.55f, 0.16f), Vector3.one * 0.2f, null, 1f, 6, 4);
            sk.Finish("CityTrafficLight", false);
        }

        /// <summary>A bus shelter (open toward +Z): a glass back and ends under a steel roof, a bench, a sign on a pole.</summary>
        static void SculptCityBusStop(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityBusStop");
            sk.Box(skin.siteGlass, new Vector3(0f, 1.3f, -0.7f), new Vector3(4.2f, 2.2f, 0.06f), 0.01f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.siteGlass, new Vector3(e * 2.1f, 1.3f, -0.1f), new Vector3(0.06f, 2.2f, 1.2f), 0.01f);
                sk.Cyl(skin.siteSteel, new Vector3(e * 2.1f, 0f, 0.5f), new Vector3(e * 2.1f, 2.5f, 0.5f), 0.05f, 0.05f, 5);
            }
            sk.Box(skin.siteSteel, new Vector3(0f, 2.5f, -0.05f), new Vector3(4.6f, 0.1f, 1.6f), 0.03f);
            sk.Box(skin.siteWood, new Vector3(0f, 0.5f, -0.4f), new Vector3(3f, 0.08f, 0.45f), 0.02f, null, 2, 0.6f);
            sk.Cyl(skin.siteSteel, new Vector3(2.9f, 0f, 0.6f), new Vector3(2.9f, 3f, 0.6f), 0.04f, 0.04f, 5);
            sk.Box(skin.siteColor, new Vector3(2.9f, 2.7f, 0.64f), new Vector3(0.6f, 0.6f, 0.05f), 0.02f);
            sk.Finish("CityBusStop", true);
        }

        /// <summary>
        /// The site's gate (its street side toward +Z, the hoarding behind it): two steel posts, a
        /// barred sliding gate half open, the site's board over it, the gateman's cabin, a striped
        /// barrier across the entrance and a row of cones.
        /// </summary>
        static void SculptCityGate(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityGate");
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.siteSteel, new Vector3(e * 3.3f, 1.7f, 0.2f), new Vector3(0.3f, 3.4f, 0.3f), 0.03f);
            sk.Box(skin.siteRubber, new Vector3(0f, 1.3f, 0.12f), new Vector3(6.3f, 2.6f, 0.05f), 0.01f);                                        // (the way in: the dark of the site behind)
            for (int k = 0; k < 9; k++) sk.Cyl(skin.siteSteel, new Vector3(-3.1f + k * 0.42f, 0.1f, 0.3f), new Vector3(-3.1f + k * 0.42f, 2.5f, 0.3f), 0.035f, 0.035f, 4);
            foreach (float y in new[] { 0.15f, 2.5f }) sk.Cyl(skin.siteSteel, new Vector3(-3.2f, y, 0.3f), new Vector3(0.4f, y, 0.3f), 0.04f, 0.04f, 4);
            sk.Box(skin.siteWhite, new Vector3(0f, 3.9f, 0.2f), new Vector3(7.2f, 1.1f, 0.12f), 0.03f);
            sk.Box(skin.siteColor, new Vector3(0f, 3.9f, 0.28f), new Vector3(6.6f, 0.7f, 0.05f), 0.01f);
            sk.Box(skin.siteWhite, new Vector3(5.4f, 1.3f, 1.4f), new Vector3(2.2f, 2.6f, 2.2f), 0.06f);
            sk.Box(skin.siteGlass, new Vector3(4.28f, 1.6f, 1.4f), new Vector3(0.05f, 0.9f, 1.4f), 0.01f);
            sk.Box(skin.sitePaint, new Vector3(5.4f, 2.5f, 1.4f), new Vector3(2.26f, 0.25f, 2.26f), 0.02f);
            sk.Cyl(skin.siteSteel, new Vector3(3.9f, 0f, 2.8f), new Vector3(3.9f, 1.1f, 2.8f), 0.1f, 0.09f, 6);
            for (int k = 0; k < 8; k++) sk.Box(k % 2 == 0 ? skin.siteColor : skin.siteWhite, new Vector3(3.5f - k * 0.8f, 1.05f, 2.8f), new Vector3(0.8f, 0.12f, 0.1f), 0.01f);
            for (int k = 0; k < 4; k++) sk.Cyl(skin.siteColor, new Vector3(-4.6f - k * 0.9f, 0f, 2.2f), new Vector3(-4.6f - k * 0.9f, 0.7f, 2.2f), 0.2f, 0.03f, 6);
            sk.Finish("CityGate", true);
        }

        // ---------------- Traffic (each with its nose toward +Z) and the airliner ----------------

        /// <summary>A lorry's wheel with its axle along X at c.</summary>
        static void CityWheel(Sculpt sk, Skin skin, Vector3 c, float radius = 0.5f, float width = 0.34f)
        {
            sk.Cyl(skin.siteRubber, c + Vector3.left * (width / 2f), c + Vector3.right * (width / 2f), radius, radius, 10, 0.05f);
            sk.Cyl(skin.siteSteel, c + Vector3.left * (width / 2f + 0.01f), c + Vector3.right * (width / 2f + 0.01f), radius * 0.5f, radius * 0.5f, 8);
        }

        /// <summary>A lorry's cab and chassis, the cab in the dimension's colour.</summary>
        static void CityLorry(Sculpt sk, Skin skin, float length)
        {
            sk.Box(skin.siteSteel, new Vector3(0f, 0.85f, 2f - length / 2f), new Vector3(2.1f, 0.35f, length), 0.04f);
            sk.Ball(skin.siteColor, new Vector3(0f, 1.9f, 1.4f), new Vector3(2.4f, 2.2f, 2f), null, 0.5f, 8, 6);
            sk.Box(skin.siteGlass, new Vector3(0f, 2.3f, 2.28f), new Vector3(1.9f, 0.75f, 0.12f), 0.03f, Quaternion.Euler(-8f, 0f, 0f));
            foreach (float e in new[] { -1f, 1f })
            {
                CityWheel(sk, skin, new Vector3(e * 0.95f, 0.5f, 1.4f));
                CityWheel(sk, skin, new Vector3(e * 0.95f, 0.5f, 3.3f - length));
                CityWheel(sk, skin, new Vector3(e * 0.95f, 0.5f, 4.5f - length));
            }
        }

        /// <summary>A cement mixer lorry, without its drum (which turns: it is separate).</summary>
        static void SculptCityMixer(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityMixer");
            CityLorry(sk, skin, 7.6f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.siteSteel, new Vector3(e * 0.8f, 1.4f, -1.4f), new Vector3(0.12f, 0.8f, 4.6f), 0.02f);
            sk.Cyl(skin.siteSteel, new Vector3(0f, 2.9f, -4.3f), new Vector3(0f, 1.3f, -5.4f), 0.3f, 0.2f, 6);                                    // the chute
            sk.Finish("CityMixer", true);
        }

        /// <summary>The mixer's drum (turning about its own Z, which tilts up toward the back of the lorry): a white barrel with spiral blades standing out of it in the dimension's colour.</summary>
        static void SculptCityMixerDrum(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityMixerDrum");
            sk.Sweep(skin.siteWhite, new[] { new Vector3(0f, 0f, 1.9f), new Vector3(0f, 0f, -2.6f) }, new[] { Kr(0f, 0.6f), Kr(0.3f, 1.2f), Kr(0.7f, 1.15f), Kr(1f, 0.5f) }, 12, Cap.Flat, Cap.Flat, 0.6f, true);
            for (int k = 0; k < 3; k++)
            {
                var path = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                {
                    float u = i / 8f, a = k * 2.094f + u * 2.6f, r = Mathf.Lerp(0.95f, 1.22f, Mathf.Sin(u * Mathf.PI));
                    path.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Lerp(1.5f, -2.3f, u)));
                }
                sk.Sweep(skin.sitePaint, path, new[] { Kr(0f, 0.07f), Kr(1f, 0.07f) }, 4, Cap.Flat, Cap.Flat, 0.6f, true);
            }
            sk.Finish("CityMixerDrum", true);
        }

        /// <summary>A dump truck: a tipper body heaped with gravel.</summary>
        static void SculptCityDumpTruck(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityDumpTruck");
            CityLorry(sk, skin, 7.2f);
            sk.Box(skin.siteSteel, new Vector3(0f, 1.9f, -1.9f), new Vector3(2.4f, 1.5f, 4.6f), 0.06f);
            sk.Box(skin.siteSteel, new Vector3(0f, 2.9f, 0.3f), new Vector3(2.4f, 0.1f, 1.2f), 0.03f);
            sk.Ball(skin.siteGravel, new Vector3(0f, 2.6f, -1.9f), new Vector3(2.1f, 1f, 4.2f), null, 1f, 8, 4, 0f, 90f);
            sk.Finish("CityDumpTruck", true);
        }

        /// <summary>A city bus: a long white body with a band in the dimension's colour, a strip of windows, four wheels.</summary>
        static void SculptCityBus(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityBus");
            sk.Ball(skin.siteWhite, new Vector3(0f, 1.75f, 0f), new Vector3(2.5f, 2.9f, 10.4f), null, 0.4f, 10, 6);
            sk.Box(skin.siteGlass, new Vector3(0f, 2.15f, 0f), new Vector3(2.54f, 0.9f, 9.2f), 0.04f);
            sk.Box(skin.siteGlass, new Vector3(0f, 2f, 5.05f), new Vector3(2.2f, 1.2f, 0.2f), 0.04f);
            sk.Box(skin.sitePaint, new Vector3(0f, 1.15f, 0f), new Vector3(2.56f, 0.4f, 9.8f), 0.03f);
            foreach (float e in new[] { -1f, 1f })
            foreach (float z in new[] { 3.3f, -3.2f })
                CityWheel(sk, skin, new Vector3(e * 1.05f, 0.5f, z));
            sk.Finish("CityBus", true);
        }

        /// <summary>An airliner: a white fuselage, swept wings with an engine under each, a tail in the dimension's colour.</summary>
        static void SculptCityAirliner(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CityAirliner");
            sk.Sweep(skin.siteWhite, new[] { new Vector3(0f, 0f, -16f), new Vector3(0f, 0f, 16f) }, new[] { Kr(0f, 0.4f), Kr(0.2f, 1.7f), Kr(0.85f, 1.8f), Kr(1f, 0.7f) }, 10, Cap.Round, Cap.Round, 3f, true);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.siteWhite, new Vector3(e * 8f, -0.6f, -1.5f), new Vector3(15f, 0.3f, 4f), 0.1f, Quaternion.Euler(0f, e * 26f, e * 4f));
                sk.Cyl(skin.siteSteel, new Vector3(e * 5.4f, -1.6f, -0.6f), new Vector3(e * 5.4f, -1.6f, 3f), 0.75f, 0.85f, 10);
                sk.Box(skin.siteWhite, new Vector3(e * 3.2f, 0.5f, -14f), new Vector3(5.6f, 0.2f, 2.2f), 0.06f, Quaternion.Euler(0f, e * 26f, 0f));
            }
            sk.Box(skin.siteColor, new Vector3(0f, 3.2f, -14f), new Vector3(0.3f, 5.6f, 3.6f), 0.08f, Quaternion.Euler(-30f, 0f, 0f));
            sk.Finish("CityAirliner", false);
        }
    }
}
