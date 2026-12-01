using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The Battlefield's front line.
    //
    // Round the maze the mud is fought over: zigzag lines of sandbag parapet behind barbed wire,
    // concrete pillboxes, shell craters, burnt-out tanks (some still burning under columns of
    // smoke), rifles stuck in the ground with helmets on them. A rutted supply road rings it all,
    // and a convoy grinds round it: two tanks and three canvas-topped lorries. Behind the road
    // are a command post (tents, a radio mast, a jeep, the flag in the dimension's colour), a
    // field hospital under red crosses, a battery of field guns in sandbag emplacements, quad
    // anti-aircraft guns, the ruins of a farm and a church tower, a fighter down in a field.
    // Barrage balloons ride on their cables, three fighters circle in formation, embers rise from
    // the fires and the guns flash through the haze all round the horizon.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): everything fixed is sculpted and combined once
    // per maze size and shared by every dimension; whatever moves is each dimension's own.
    public static partial class MazeGeometry
    {
        /// <summary>The supply road: a ring round the battlefield (its middle this far from the centre).</summary>
        static float FrontRoad(MazeLayout maze) => maze.HalfExtent * 1.45f + 13f;

        /// <summary>
        /// Where the set pieces stand (the same in every dimension), found on clear ground: 0 the
        /// command post, 1 the field hospital, 2 the gun battery, 3-5 the barrage balloons' winches,
        /// 6-9 the tanks still burning. (A place is null when there was no room for it.)
        /// </summary>
        static List<Vector3?> FrontPlan(MazeLayout maze, out Spacing space)
        {
            var taken = new Spacing();
            float half = maze.HalfExtent, road = FrontRoad(maze), reach = ViewReach(maze);
            int n = Mathf.CeilToInt(road * Mathf.PI * 2f / 5f);
            for (int i = 0; i < n; i++) taken.Add(Radial(i * Mathf.PI * 2f / n) * road, 3.8f);
            var rng = new System.Random(maze.size * 41 + 19);
            var list = new List<Vector3?>();
            void Find(float nearest, float furthest, float radius, float angle, float square)
            {
                bool found = taken.OnRing(rng, nearest, furthest, radius, out var p, angle: angle, gap: 1f, square: square);
                list.Add(found ? p : (Vector3?)null);
            }
            float back = Mathf.Max(road + 13f, reach - 12f);
            Find(road + 12f, back, 8.5f, 0.2f, 0f);
            Find(road + 11f, back, 7.5f, Mathf.PI + 0.3f, 0f);
            Find(road + 13f, back, 9.5f, Mathf.PI * 0.5f + 0.2f, 0f);
            for (int k = 0; k < 3; k++) Find(road + 7f, back, 3f, k * 2.1f + 1.2f, 0f);
            for (int k = 0; k < 4; k++) Find(half + 7f, reach - 6f, 4.4f, k * 1.57f + 0.9f, half + 8f);
            space = taken;
            return list;
        }

        /// <summary>The front line (shared), and its convoy, aircraft, balloons, embers and gun flashes (this dimension's own).</summary>
        public static void AddBattleOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "BattleFrontLine";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildFrontLine(temp, maze, skin));
                float half = maze.HalfExtent, road = FrontRoad(maze), reach = ViewReach(maze);
                var plan = FrontPlan(maze, out _);
                var rng = new System.Random(maze.size * 43 + 5);
                float R() => (float)rng.NextDouble();

                // Embers rising from the burning tanks; and the guns' flashes: the battery's own, and others all round the horizon.
                if (cache.motes == null || cache.motes2 == null)
                {
                    var embers = new List<Vector3>(); var flashes = new List<Vector3>();
                    for (int k = 6; k < plan.Count; k++)
                        if (plan[k].HasValue)
                            for (int m = 0; m < 26; m++) embers.Add(plan[k].Value + new Vector3((R() - 0.5f) * 2.6f, 1.2f + R() * 6f, (R() - 0.5f) * 2.6f));
                    if (plan[2].HasValue)
                    {
                        var outward = plan[2].Value.normalized; var across = Vector3.Cross(Vector3.up, outward);
                        for (int g = -1; g <= 1; g++) flashes.Add(plan[2].Value + across * (g * 5.5f) + outward * 4.6f + Vector3.up * 2.6f);
                    }
                    for (int k = 0; k < 46; k++)
                        flashes.Add(Radial(R() * Mathf.PI * 2f) * (reach + 10f + R() * 60f) + Vector3.up * (1.5f + R() * R() * 14f));
                    cache.motes = MoteField(embers, 71, 0.07f, 0.2f, 0.4f, 1.5f);
                    cache.motes2 = MoteField(flashes, 73, 1.6f, 5f, 0.02f, 0.3f);
                }
                // The smoke: from the burning tanks, the smouldering craters and the horizon (made as the front line was built).
                if (cache.smoke == null && s_frontSmoke.Count > 0) cache.smoke = SmokeField(s_frontSmoke, maze.size * 47 + 3);
                AddSmoke(parent, cache.smoke, layer);
                AddMotes(parent, "Embers", cache.motes, skin.battleFlash, 0.9f, layer);
                AddMotes(parent, "GunFlashes", cache.motes2, skin.battleFlash, 0.5f, layer);

                var life = new GameObject("FrontLineLife") { layer = layer }.transform;
                life.SetParent(parent, false);
                Transform Mover(string name, float scale = 1f)
                {
                    var t = new GameObject(name) { layer = layer }.transform;
                    t.SetParent(life, false);
                    t.localScale = Vector3.one * scale;
                    return t;
                }

                // The convoy on the supply road: a tank, three lorries, a tank.
                var ring = PathLoop.Circle(road, 0.04f, 72);
                for (int k = 0; k < 5; k++)
                {
                    bool tank = k == 0 || k == 4;
                    var vehicle = Mover(tank ? "Tank" : "Lorry");
                    if (tank) SculptWarTank(vehicle, skin); else SculptWarTruck(vehicle, skin);
                    LayerAll(vehicle, layer);
                    var run = vehicle.gameObject.AddComponent<PathLoop>();
                    run.points = ring; run.speed = 4.2f; run.offset = -k * 9.5f;
                    run.bob = 0.03f; run.bobSpeed = 6f + k; run.roll = 1.2f;
                }
                // Three fighters circling in formation.
                for (int k = 0; k < 3; k++)
                {
                    var plane = Mover("Fighter");
                    SculptWarPlane(plane, skin);
                    LayerAll(plane, layer);
                    var fly = plane.gameObject.AddComponent<OrbitDrift>();
                    fly.centre = Vector3.up * (34f - (k == 0 ? 0f : 1.5f));   // (above the barrage balloons, never through them)
                    fly.radius = road + 18f + (k == 0 ? 0f : k == 1 ? -5f : 5f);
                    fly.speed = 24f / (road + 18f);
                    fly.phase = k == 0 ? 0f : -8f / fly.radius;
                    fly.bob = 1.5f; fly.bobSpeed = 0.2f; fly.faceTravel = true; fly.bank = 18f;
                }
                // Barrage balloons riding on their cables.
                for (int k = 3; k < 6; k++)
                {
                    if (!plan[k].HasValue) continue;
                    var balloon = Mover("BarrageBalloon", 0.9f + (k % 2) * 0.2f);
                    balloon.localRotation = Quaternion.Euler(0f, 35f + k * 20f, 0f);
                    SculptWarBalloon(balloon, skin);
                    LayerAll(balloon, layer);
                    var ride = balloon.gameObject.AddComponent<OrbitDrift>();
                    ride.centre = plan[k].Value + Vector3.up * WarBalloonHeight;
                    // (Held on its cable: it doesn't wander, so the cable always meets it; it only turns slowly into the wind, about the cable.)
                    ride.radius = 0f; ride.phase = k; ride.spinAxis = Vector3.up; ride.spinSpeed = k % 2 == 0 ? 2.5f : -2f;
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        const float WarBalloonHeight = 22f;

        static void BuildFrontLine(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(1944);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, near = half * 1.45f, road = FrontRoad(maze), reach = ViewReach(maze);
            var plan = FrontPlan(maze, out var space);

            // The supply road.
            PlaceShape(Frozen("WarRoad", r => SculptWarRoad(r, skin, road, "WarRoad" + maze.size)), parent, Vector3.zero, Quaternion.identity, Vector3.one);

            // The set pieces.
            var crates = Frozen("WarCrates", r => SculptWarCrates(r, skin));
            if (plan[0].HasValue)
            {
                var at = plan[0].Value; var face = Quaternion.LookRotation(-at.normalized);
                PlaceShape(Frozen("WarCommandPost", r => SculptWarCommandPost(r, skin)), parent, at, face, Vector3.one, true);
            }
            if (plan[1].HasValue)
            {
                var at = plan[1].Value; var face = Quaternion.LookRotation(-at.normalized);
                PlaceShape(Frozen("WarHospital", r => SculptWarHospital(r, skin)), parent, at, face, Vector3.one, true);
            }
            if (plan[2].HasValue)
            {
                // The battery: three field guns in a line, each behind its horseshoe of sandbags, firing out over the lines.
                var at = plan[2].Value; var aim = Quaternion.LookRotation(at.normalized); var across = aim * Vector3.right;
                var gun = Frozen("WarFieldGun", r => SculptWarFieldGun(r, skin));
                for (int g = -1; g <= 1; g++)
                {
                    PlaceShape(gun, parent, at + across * (g * 5.5f), aim * Quaternion.Euler(0f, g * 6f, 0f), Vector3.one, true);
                    PlaceShape(crates, parent, at + across * (g * 5.5f + 1.9f) - aim * Vector3.forward * 3.2f, aim * Quaternion.Euler(0f, 40f + g * 70f, 0f), Vector3.one * 0.8f, true);
                }
            }
            var winch = Frozen("WarWinch", r => SculptWarWinch(r, skin));
            for (int k = 3; k < 6; k++)
                if (plan[k].HasValue) PlaceShape(winch, parent, plan[k].Value, Quaternion.Euler(0f, k * 70f, 0f), Vector3.one, true);
            var wreck = Frozen("WarTankWreck", r => SculptWarTankWreck(r, skin, false));
            var burning = Frozen("WarTankBurning", r => SculptWarTankWreck(r, skin, true));
            s_frontSmoke.Clear();
            for (int k = 6; k < plan.Count; k++)
            {
                if (!plan[k].HasValue) continue;
                var turn = Quaternion.Euler(0f, k * 83f, 0f);
                PlaceShape(burning, parent, plan[k].Value, turn, Vector3.one, true);
                // Fire like the Colosseum's braziers (the flame shader sways and flickers each tongue): a big
                // blaze out of the open hatch with tongues beside it, and a smaller one on the engine deck.
                Vector3 At(Vector3 local) => plan[k].Value + turn * local;
                var hatch = At(WarWreckSeat + new Vector3(0f, 0.45f, 0f));
                Fire(parent, hatch, 1.15f, 2.6f, skin);
                Fire(parent, hatch + turn * new Vector3(0.35f, -0.05f, 0.25f), 0.65f, 1.7f, skin);
                Fire(parent, hatch + turn * new Vector3(-0.3f, -0.05f, -0.3f), 0.6f, 1.5f, skin);
                var engine = At(new Vector3(-0.9f, 1.3f, -2.4f));
                Fire(parent, engine, 0.75f, 1.5f, skin);
                Fire(parent, engine + turn * new Vector3(0.3f, 0f, 0.2f), 0.4f, 1f, skin);
                // Black smoke pouring up from the blaze.
                s_frontSmoke.Add(new SmokeColumn { foot = hatch + Vector3.up * 0.9f, height = 24f, size = 1.6f, lean = 8f, wobble = 0.7f, puffs = 46, life = 13f, pale = 0f, thick = 1f });
            }

            // Lines of sandbag parapet zigzagging round the maze, barbed wire strung out before each.
            var parapet = Frozen("WarParapet", r => SculptWarParapet(r, skin));
            var wire = Frozen("WarWire", r => SculptWarWire(r, skin));
            int lines = Mathf.Clamp(maze.size / 2, 4, 10);
            for (int k = 0; k < lines; k++)
            {
                float a = (k + R() * 0.5f) / lines * Mathf.PI * 2f;
                float d = Mathf.Lerp(half * 1.42f + 3f, road - 6f, R());
                var tangent = Vector3.Cross(Vector3.up, Radial(a));
                var at = Radial(a) * d - tangent * 7.5f;
                for (int seg = 0; seg < 5; seg++)
                {
                    var dir = Quaternion.Euler(0f, seg % 2 == 0 ? 24f : -24f, 0f) * tangent;
                    var mid = at + dir * 1.5f;
                    if (space.IsClear(mid, 1.7f, 0.2f))
                    {
                        space.Add(mid, 1.7f);
                        PlaceShape(parapet, parent, mid, Quaternion.LookRotation(Radial(a)) * Quaternion.Euler(0f, seg % 2 == 0 ? 24f : -24f, 0f), Vector3.one, true);
                        var before = mid + Radial(a) * 3.2f;
                        if (space.IsClear(before, 1.4f, 0.1f)) { space.Add(before, 1.4f); PlaceShape(wire, parent, before, Quaternion.LookRotation(Radial(a)), Vector3.one); }
                    }
                    at += dir * 3f;
                }
            }
            // Pillboxes; burnt-out tanks; a fighter down; the ruins of a farm and a church tower.
            var bunker = Frozen("WarBunker", r => SculptWarBunker(r, skin));
            int bunkers = Mathf.Clamp(maze.size / 4, 2, 6);
            for (int k = 0; k < bunkers; k++)
                if (space.OnRing(rng, half * 1.45f + 4f, reach - 8f, 4f, out var p, angle: (k + 0.4f + R() * 0.4f) / bunkers * Mathf.PI * 2f, gap: 1f, square: half + 9f))
                    PlaceShape(bunker, parent, p, Quaternion.LookRotation(p.normalized) * Quaternion.Euler(0f, (R() - 0.5f) * 50f, 0f), Vector3.one, true);
            int wrecks = CountFor(half + 6f, reach, 0.04f, 7);
            for (int k = 0; k < wrecks; k++)
                if (space.OnRing(rng, half + 6f, reach, 4.2f, out var p, gap: 1f, grow: 1f, square: half + 8f))
                    PlaceShape(wreck, parent, p, Quaternion.Euler((R() - 0.5f) * 10f, R() * 360f, (R() - 0.5f) * 12f), Vector3.one, true);
            if (space.OnRing(rng, road + 8f, reach, 6f, out var crash, angle: 4.2f, gap: 1f))
                PlaceShape(Frozen("WarPlaneWreck", r => SculptWarPlaneWreck(r, skin)), parent, crash, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one, true);
            var ruin = Frozen("WarRuin", r => SculptWarRuin(r, skin));
            for (int k = 0; k < (maze.size > 13 ? 3 : 2); k++)
                if (space.OnRing(rng, road + 8f, reach + 4f, 6.5f, out var p, angle: k * 2.2f + 2.9f, gap: 1f))
                    PlaceShape(ruin, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.9f + R() * 0.25f), true);
            if (space.OnRing(rng, road + 10f, reach + 4f, 6f, out var church, angle: 5.4f, gap: 1f))
                PlaceShape(Frozen("WarChurchRuin", r => SculptWarChurchRuin(r, skin)), parent, church, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one, true);
            var aaGun = Frozen("WarAAGun", r => SculptWarAAGun(r, skin));
            for (int k = 0; k < 3; k++)
                if (space.OnRing(rng, road + 6f, reach, 3.4f, out var p, angle: k * 2.1f + 0.4f, gap: 1f))
                    PlaceShape(aaGun, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one, true);

            // Burnt, stripped trees; rifles stuck in the ground with helmets on them; crates and drums; shell craters everywhere.
            var trees = new[]
            {
                Frozen("WarTree", r => SculptBareTree(r, "WarTree0", skin.battleBark, null, null, null, 9, 4.2f)),
                Frozen("WarTree", r => SculptBareTree(r, "WarTree1", skin.battleBark, null, null, null, 10, 6f)),
            };
            int treeCount = CountFor(near + 5f, reach + 6f, 0.1f, 12);
            for (int k = 0; k < treeCount; k++)
                if (space.OnRing(rng, near + 5f, reach + 6f, 1.6f, out var p, gap: 0.5f))
                    PlaceShape(trees[k % 2], parent, p, Quaternion.Euler((R() - 0.5f) * 14f, R() * 360f, (R() - 0.5f) * 14f), Vector3.one * (0.8f + R() * 0.5f));
            var grave = Frozen("WarGrave", r => SculptWarGrave(r, skin));
            int graves = CountFor(half + 4f, reach, 0.05f, 6);
            for (int k = 0; k < graves; k++)
                if (space.OnRing(rng, half + 4f, reach, 0.9f, out var p, gap: 0.6f, square: half + 4f))
                    PlaceShape(grave, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one);
            int dumps = CountFor(half + 4f, reach, 0.05f, 6);
            for (int k = 0; k < dumps; k++)
                if (space.OnRing(rng, half + 4f, reach, 1.6f, out var p, gap: 0.6f, square: half + 4f))
                    PlaceShape(crates, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one, true);
            int craters = CountFor(half + 2f, reach, 0.26f, 28);
            for (int k = 0; k < craters; k++)
            {
                float r = 1f + R() * 2f;
                if (!space.OnRing(rng, half + 2f, reach, r * 1.15f, out var pos, y: -0.04f, gap: 0.3f, square: half + 1.5f + r)) continue;
                Prop("Crater", parent, PrimitiveType.Cylinder, pos, Quaternion.identity, new Vector3(r * 2f, 0.02f, r * 2f), skin.battleWreck, false);
                Prop("CraterRim", parent, Torus, pos, Quaternion.identity, new Vector3(r, 3f, r), skin.battleMud, false);
                // About one in three still smoulders: thin grey wisps curling up out of it.
                if (k % 3 == 0)
                    // (Its foot high enough that the first puffs clear the crater floor.)
                    s_frontSmoke.Add(new SmokeColumn { foot = pos + Vector3.up * (0.45f + r * 0.1f), height = 5f + r * 1.5f, size = 0.5f + r * 0.2f, lean = 1.8f, wobble = 0.35f, puffs = 12, life = 7f, pale = 0.25f, thick = 0.9f });
            }
            // Great columns of smoke rising in the distance, all round the horizon.
            for (int k = 0; k < 6; k++)
            {
                var foot = Radial((k + R() * 0.7f) / 6f * Mathf.PI * 2f) * (reach + 12f + R() * 30f);
                float s = 0.9f + R() * 0.5f;
                s_frontSmoke.Add(new SmokeColumn { foot = foot + Vector3.up * 1f, height = 34f * s, size = 3.6f * s, lean = 12f * s, wobble = 1.5f, puffs = 22, life = 18f, pale = 0.1f, thick = 1f });
            }
            // Low hills on the horizon.
            for (int k = 0; k < 14; k++)
            {
                float angle = (k + R() * 0.6f) / 14f * Mathf.PI * 2f, dist = half * 1.45f + 70f + R() * 40f;
                Prop("Hill", parent, LabBall, Radial(angle) * dist + Vector3.down * 2f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(40f + R() * 30f, 12f + R() * 10f, 30f + R() * 20f), skin.battleGrounds, false);
            }
        }

        // ---------------- Vehicles and aircraft (each with its nose toward +Z) ----------------

        /// <summary>A tank's hull, tracks and road wheels, in "paint".</summary>
        static void WarTankHull(Sculpt sk, Skin skin, Material paint)
        {
            sk.Box(paint, new Vector3(0f, 1.05f, -0.1f), new Vector3(2.5f, 0.9f, 5.6f), 0.12f);
            sk.Box(paint, new Vector3(0f, 1.2f, 2.5f), new Vector3(2.5f, 0.5f, 1.2f), 0.1f, Quaternion.Euler(28f, 0f, 0f));
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.battleRubber, new Vector3(e * 1.5f, 0.55f, 0f), new Vector3(0.6f, 1f, 6.3f), 0.3f);
                for (int k = 0; k < 5; k++)
                    sk.Cyl(skin.battleSteel, new Vector3(e * 1.72f, 0.5f, -2.3f + k * 1.15f), new Vector3(e * 1.84f, 0.5f, -2.3f + k * 1.15f), 0.36f, 0.3f, 8);
                sk.Box(paint, new Vector3(e * 1.5f, 1.12f, 0f), new Vector3(0.74f, 0.08f, 6f), 0.02f);                                          // the mudguard
            }
        }

        /// <summary>A tank on the move: olive drab, a band of the dimension's colour round its turret, its gun level, an aerial whipping behind.</summary>
        static void SculptWarTank(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarTank");
            WarTankHull(sk, skin, skin.battleOlive);
            sk.Ball(skin.battleOlive, new Vector3(0f, 1.95f, -0.2f), new Vector3(2.2f, 0.95f, 2.7f), null, 0.6f, 10, 6);
            sk.Cyl(skin.battlePaint, new Vector3(0f, 1.7f, -0.2f), new Vector3(0f, 1.86f, -0.2f), 1.13f, 1.13f, 12);
            sk.Cyl(skin.battleSteel, new Vector3(0f, 1.98f, 0.9f), new Vector3(0f, 2.02f, 4.5f), 0.11f, 0.09f, 8);
            sk.Cyl(skin.battleSteel, new Vector3(0f, 2.02f, 4.3f), new Vector3(0f, 2.02f, 4.7f), 0.15f, 0.15f, 8);
            sk.Cyl(skin.battleOlive, new Vector3(0.4f, 2.3f, -0.6f), new Vector3(0.4f, 2.6f, -0.6f), 0.36f, 0.32f, 8);
            sk.Cyl(skin.battleSteel, new Vector3(-0.7f, 2.3f, -1.1f), new Vector3(-0.8f, 4.4f, -1.5f), 0.015f, 0.01f, 3);
            sk.Finish("WarTank", true);
        }

        /// <summary>A knocked-out tank: burnt black, its turret thrown askew and its gun drooping, a track shed. (Burning: fire glows from its open hatch.)</summary>
        static void SculptWarTankWreck(Transform root, Skin skin, bool burning)
        {
            var sk = Sculpt.Begin(root, burning ? "WarTankBurning" : "WarTankWreck");
            WarTankHull(sk, skin, skin.battleWreck);
            var askew = Quaternion.Euler(-6f, 38f, 9f);
            var seat = WarWreckSeat;
            sk.Ball(skin.battleWreck, seat, new Vector3(2.2f, 0.95f, 2.7f), askew, 0.6f, 10, 6);
            sk.Cyl(skin.battleWreck, seat + askew * new Vector3(0f, 0f, 1f), seat + askew * new Vector3(0f, -0.9f, 4.2f), 0.11f, 0.09f, 8);
            sk.Box(skin.battleRubber, new Vector3(2.6f, 0.08f, -1.6f), new Vector3(0.6f, 0.12f, 3.4f), 0.04f, Quaternion.Euler(0f, 24f, 0f));  // the shed track
            // Burning: the glowing embers inside the open hatch and in the engine deck (the flames themselves
            // are drawn by the flame shader, placed with the wreck; see BuildFrontLine).
            if (burning)
            {
                sk.Ball(skin.battleFlash, seat + Vector3.up * 0.35f, new Vector3(0.7f, 0.4f, 0.7f), null, 1f, 8, 5);
                sk.Ball(skin.battleFlash, new Vector3(-0.9f, 1.25f, -2.4f), new Vector3(0.6f, 0.25f, 0.6f), null, 1f, 8, 5);
            }
            sk.Finish("WarTankWreck", true);
        }

        /// <summary>A wheel with its axle along X at c (a lorry's or a gun's): a fat black tyre on a steel hub.</summary>
        static void WarWheel(Sculpt sk, Skin skin, Vector3 c, float radius, float width)
        {
            sk.Cyl(skin.battleRubber, c + Vector3.left * (width / 2f), c + Vector3.right * (width / 2f), radius, radius, 10, 0.05f);
            sk.Cyl(skin.battleSteel, c + Vector3.left * (width / 2f + 0.01f), c + Vector3.right * (width / 2f + 0.01f), radius * 0.5f, radius * 0.5f, 8);
        }

        /// <summary>An army lorry: an olive cab and bonnet, a canvas tilt over the load bed, six wheels.</summary>
        static void SculptWarTruck(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarTruck");
            sk.Box(skin.battleSteel, new Vector3(0f, 0.85f, -0.3f), new Vector3(2f, 0.3f, 6.4f), 0.04f);
            sk.Box(skin.battleOlive, new Vector3(0f, 1.75f, 1.6f), new Vector3(2.2f, 1.5f, 1.5f), 0.1f);
            sk.Box(skin.battleOlive, new Vector3(0f, 1.4f, 2.8f), new Vector3(1.6f, 0.8f, 1.2f), 0.12f);
            sk.Box(skin.battleWater, new Vector3(0f, 2.05f, 2.36f), new Vector3(1.9f, 0.6f, 0.04f), 0.01f);
            sk.Box(skin.battleOlive, new Vector3(0f, 1.25f, -1.6f), new Vector3(2.3f, 0.5f, 3.8f), 0.04f);
            sk.Ball(skin.battleCanvas, new Vector3(0f, 1.5f, -1.6f), new Vector3(2.3f, 2.7f, 3.9f), null, 0.5f, 10, 6, 0f, 90f);
            foreach (float e in new[] { -1f, 1f })
            foreach (float z in new[] { 2.5f, -1.1f, -2.4f })
                WarWheel(sk, skin, new Vector3(e * 0.95f, 0.5f, z), 0.5f, 0.34f);
            sk.Finish("WarTruck", true);
        }

        /// <summary>A fighter in flight: an olive fuselage with a dark canopy, low wings with a rise to them carrying roundels in the dimension's colour, a spinner and propeller.</summary>
        static void SculptWarPlane(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarPlane");
            WarPlaneBody(sk, skin, skin.battleOlive, Vector3.zero, Quaternion.identity, true, true);
            sk.Finish("WarPlane", false);
        }

        /// <summary>A fighter's fuselage, wings (one or both), tail and propeller, at a place and attitude.</summary>
        static void WarPlaneBody(Sculpt sk, Skin skin, Material paint, Vector3 at, Quaternion att, bool bothWings, bool prop)
        {
            Vector3 P(float x, float y, float z) => at + att * new Vector3(x, y, z);
            sk.Sweep(paint, new[] { P(0f, 0f, -3.6f), P(0f, 0f, 3.2f) }, new[] { Kr(0f, 0.1f), Kr(0.3f, 0.5f), Kr(0.72f, 0.62f), Kr(1f, 0.42f) }, 8, Cap.Round, Cap.Flat, 0.9f, true);
            sk.Ball(skin.battleWater, P(0f, 0.5f, 0.3f), new Vector3(0.62f, 0.5f, 1.5f), att, 0.8f, 8, 4);
            foreach (float e in new[] { -1f, 1f })
            {
                if (e > 0f && !bothWings) continue;
                var wing = att * Quaternion.Euler(0f, 0f, e * 6f);
                sk.Box(paint, P(0f, -0.25f, 0.7f) + wing * new Vector3(e * 2.4f, 0f, 0f), new Vector3(4.6f, 0.12f, 1.7f), 0.05f, wing);
                sk.Cyl(skin.battlePaint, P(0f, -0.25f, 0.7f) + wing * new Vector3(e * 3.1f, 0.062f, 0f), P(0f, -0.25f, 0.7f) + wing * new Vector3(e * 3.1f, 0.07f, 0f), 0.5f, 0.5f, 10);
            }
            sk.Box(paint, P(0f, 0.1f, -3.3f), new Vector3(3f, 0.08f, 0.9f), 0.03f, att);
            sk.Box(paint, P(0f, 0.75f, -3.4f), new Vector3(0.08f, 1.2f, 0.9f), 0.03f, att * Quaternion.Euler(-16f, 0f, 0f));
            sk.Ball(skin.battleSteel, P(0f, 0f, 3.3f), new Vector3(0.5f, 0.5f, 0.6f), att, 1f, 6, 4);
            if (prop) for (int k = 0; k < 3; k++) sk.Box(skin.battleRubber, P(0f, 0f, 3.4f), new Vector3(0.14f, 2.4f, 0.04f), 0.01f, att * Quaternion.Euler(0f, 0f, k * 60f));
        }

        /// <summary>A fighter down in a field: nose buried, tail in the air, one wing torn off and lying beside it.</summary>
        static void SculptWarPlaneWreck(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarPlaneWreck");
            WarPlaneBody(sk, skin, skin.battleWreck, new Vector3(0f, 1.5f, 0f), Quaternion.Euler(34f, 0f, 12f), false, false);
            sk.Box(skin.battleWreck, new Vector3(3.6f, 0.14f, -1.6f), new Vector3(4.6f, 0.12f, 1.7f), 0.05f, Quaternion.Euler(4f, 40f, -3f));
            sk.Cyl(skin.battlePaint, new Vector3(4.3f, 0.2f, -2.1f), new Vector3(4.3f, 0.215f, -2.1f), 0.5f, 0.5f, 10);
            sk.Ball(skin.battleMud, new Vector3(0f, 0.1f, 2.6f), new Vector3(3.4f, 0.9f, 3f), null, 1f, 10, 4, 0f, 90f);
            sk.Finish("WarPlaneWreck", true);
        }

        /// <summary>A barrage balloon (its nose toward +Z): a fat silver-grey bag with three stubby fins, its rigging gathered to the cable below.</summary>
        static void SculptWarBalloon(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarBalloon");
            sk.Sweep(skin.battleCanvas, new[] { new Vector3(0f, 0f, -4.6f), new Vector3(0f, 0f, 4.4f) }, new[] { Kr(0f, 0.5f), Kr(0.25f, 2f), Kr(0.6f, 2.4f), Kr(0.88f, 1.6f), Kr(1f, 0.4f) }, 12, Cap.Round, Cap.Round, 0.9f, true);
            for (int k = 0; k < 3; k++)
            {
                var q = Quaternion.Euler(0f, 0f, k * 120f + 180f);
                sk.Ball(skin.battleCanvas, q * new Vector3(0f, 1.7f, -3.6f), new Vector3(0.9f, 2.2f, 2.6f), q, 0.8f, 8, 5);
            }
            foreach (float z in new[] { -2f, 0f, 2f })
            foreach (float e in new[] { -1f, 1f })
                sk.Cyl(skin.battleSteel, new Vector3(e * 1.3f, -1.7f, z), new Vector3(0f, -4.5f, 0f), 0.02f, 0.02f, 3);
            sk.Finish("WarBalloon", false);
        }

        // ---------------- The camps and the guns ----------------

        /// <summary>A ridge tent standing at "c" along its own Z: canvas walls and roof, its end flaps tied back.</summary>
        static void WarTent(Sculpt sk, Skin skin, Vector3 c, Quaternion rot, float width, float length, Material cross = null)
        {
            float wall = 1.3f, side = width / 1.4142f;
            sk.Box(skin.battleCanvas, c + Vector3.up * (wall / 2f), new Vector3(width, wall, length), 0.03f, rot);
            // The roof: two slopes at 45° meeting at the ridge, the ends closed (a wedge, never a block on its edge:
            // that showed its lower half past the walls as a diamond).
            sk.Gable(skin.battleCanvas, c + Vector3.up * (wall - 0.02f), width + 0.16f, width / 2f + 0.08f, length + 0.3f, rot);
            // The doorway at each end: a tall dark opening running up into the gable, the flaps tied back.
            foreach (float f in new[] { -1f, 1f })
                sk.Gable(skin.battleRubber, c + rot * new Vector3(0f, 0f, f * (length / 2f + 0.08f)), width * 0.34f, Mathf.Min(2.1f, wall + width * 0.26f), 0.2f, rot);
            if (cross == null) return;
            foreach (float e in new[] { -1f, 1f })
            {
                var slope = rot * Quaternion.Euler(0f, 0f, e * -45f);
                var on = c + Vector3.up * wall + slope * new Vector3(0f, side / 2f + 0.055f, 0f);
                sk.Box(cross, on, new Vector3(side * 0.62f, 0.03f, side * 0.2f), 0.004f, slope);
                sk.Box(cross, on, new Vector3(side * 0.2f, 0.03f, side * 0.62f), 0.004f, slope);
            }
        }

        /// <summary>
        /// The command post (facing +Z, toward the front): two tents, a table of maps under an
        /// awning, a radio mast with a red light at its head, a jeep, crates and drums, a sandbag
        /// wall before it, and the flag in the dimension's colour.
        /// </summary>
        static void SculptWarCommandPost(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarCommandPost");
            WarTent(sk, skin, new Vector3(-3.6f, 0f, -2.4f), Quaternion.Euler(0f, 18f, 0f), 3.4f, 5f);
            WarTent(sk, skin, new Vector3(2.2f, 0f, -4f), Quaternion.Euler(0f, -70f, 0f), 3f, 4.4f);
            // The map table under its awning.
            sk.Box(skin.battleWood, new Vector3(0.4f, 0.8f, 1.2f), new Vector3(2f, 0.08f, 1.2f), 0.02f, null, 2, 0.6f);
            foreach (float e in new[] { -1f, 1f })
            foreach (float f in new[] { -1f, 1f })
            {
                sk.Cyl(skin.battleWood, new Vector3(0.4f + e * 0.9f, 0f, 1.2f + f * 0.5f), new Vector3(0.4f + e * 0.9f, 0.8f, 1.2f + f * 0.5f), 0.04f, 0.04f, 4);
                sk.Cyl(skin.battleWood, new Vector3(0.4f + e * 1.6f, 0f, 1.2f + f * 1.2f), new Vector3(0.4f + e * 1.6f, 2.3f, 1.2f + f * 1.2f), 0.04f, 0.04f, 4);
            }
            sk.Box(skin.battleCanvas, new Vector3(0.4f, 2.34f, 1.2f), new Vector3(3.5f, 0.05f, 2.7f), 0.01f, Quaternion.Euler(0f, 0f, 4f));
            sk.Box(skin.battlePaint, new Vector3(0.3f, 0.85f, 1.2f), new Vector3(1.1f, 0.01f, 0.8f), 0.002f);
            // The radio mast and its stays.
            var mast = new Vector3(5.2f, 0f, 1f);
            sk.Cyl(skin.battleSteel, mast, mast + Vector3.up * 12f, 0.07f, 0.03f, 5);
            for (int k = 0; k < 3; k++) sk.Cyl(skin.battleSteel, mast + Vector3.up * 9f, mast + Radial(k * 2.1f + 0.3f) * 3.4f, 0.012f, 0.012f, 3);
            sk.Ball(skin.vampBatEye, mast + Vector3.up * 12.1f, Vector3.one * 0.22f, null, 1f, 6, 4);
            // The flag.
            sk.Cyl(skin.battleWood, new Vector3(-0.8f, 0f, 3.6f), new Vector3(-0.8f, 6f, 3.6f), 0.05f, 0.04f, 5);
            sk.Grid(skin.battleFlag, 6, 2, (s, t) => new Vector3(-0.75f + s * 2.2f, 5.9f - t * 1.3f - s * s * 0.15f, 3.6f + Mathf.Sin(s * 6f) * 0.14f * s), false, true);
            // The jeep.
            var jeep = new Vector3(-5.6f, 0f, 3f);
            sk.Box(skin.battleOlive, jeep + new Vector3(0f, 0.85f, 0f), new Vector3(1.6f, 0.6f, 3.3f), 0.08f, Quaternion.Euler(0f, 30f, 0f));
            sk.Box(skin.battleWater, jeep + Quaternion.Euler(0f, 30f, 0f) * new Vector3(0f, 1.45f, 0.5f), new Vector3(1.5f, 0.6f, 0.04f), 0.01f, Quaternion.Euler(-12f, 30f, 0f));
            foreach (float e in new[] { -1f, 1f })
            foreach (float z in new[] { -1.1f, 1.1f })
                sk.Ball(skin.battleRubber, jeep + Quaternion.Euler(0f, 30f, 0f) * new Vector3(e * 0.8f, 0.38f, z), new Vector3(0.3f, 0.76f, 0.76f), Quaternion.Euler(0f, 30f, 0f), 0.7f, 8, 5);
            // A sandbag wall before it all.
            for (int row = 0; row < 3; row++)
            for (int k = 0; k < 9 - row; k++)
                sk.Ball(skin.battleSandbag, new Vector3((k - (8 - row) / 2f) * 0.74f, 0.16f + row * 0.28f, 5.6f), new Vector3(0.78f, 0.32f, 0.5f), null, 0.7f, 6, 4);
            sk.Finish("WarCommandPost", true);
        }

        /// <summary>The field hospital (facing +Z): a long ward tent with a red cross on each slope of its roof, a smaller one beside it, stretchers laid out, an ambulance.</summary>
        static void SculptWarHospital(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarHospital");
            WarTent(sk, skin, new Vector3(-1.5f, 0f, -1.5f), Quaternion.Euler(0f, 90f, 0f), 4.2f, 9f, skin.raceRed);
            WarTent(sk, skin, new Vector3(5.4f, 0f, 0.2f), Quaternion.Euler(0f, 10f, 0f), 3f, 3.6f, skin.raceRed);
            for (int k = 0; k < 3; k++)
            {
                var c = new Vector3(-4f + k * 1.5f, 0.25f, 3f);
                sk.Box(skin.battleCanvas, c, new Vector3(0.7f, 0.06f, 2f), 0.01f);
                foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.battleWood, c + new Vector3(e * 0.37f, 0f, -1.2f), c + new Vector3(e * 0.37f, 0f, 1.2f), 0.025f, 0.025f, 4);
                if (k != 1) sk.Ball(skin.battleSandbag, c + Vector3.up * 0.14f, new Vector3(0.5f, 0.26f, 1.6f), null, 0.8f, 6, 4);
            }
            // The ambulance: a lorry with a boxed body and red crosses.
            var amb = new Vector3(-0.6f, 0f, 6.4f); var turn = Quaternion.Euler(0f, -75f, 0f);
            sk.Box(skin.battleOlive, amb + Vector3.up * 1.6f + turn * new Vector3(0f, 0f, -0.9f), new Vector3(2.1f, 2f, 3.4f), 0.1f, turn);
            sk.Box(skin.battleOlive, amb + Vector3.up * 1.3f + turn * new Vector3(0f, 0f, 1.6f), new Vector3(1.9f, 1.4f, 1.5f), 0.1f, turn);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.raceTent, amb + Vector3.up * 1.8f + turn * new Vector3(e * 1.06f, 0f, -0.9f), new Vector3(0.02f, 1.1f, 1.1f), 0.005f, turn);
                sk.Box(skin.raceRed, amb + Vector3.up * 1.8f + turn * new Vector3(e * 1.075f, 0f, -0.9f), new Vector3(0.02f, 0.8f, 0.24f), 0.004f, turn);
                sk.Box(skin.raceRed, amb + Vector3.up * 1.8f + turn * new Vector3(e * 1.075f, 0f, -0.9f), new Vector3(0.02f, 0.24f, 0.8f), 0.004f, turn);
                foreach (float z in new[] { 1.6f, -1.5f })
                    sk.Ball(skin.battleRubber, amb + turn * new Vector3(e * 0.95f, 0.45f, z), new Vector3(0.32f, 0.9f, 0.9f), turn, 0.7f, 8, 5);
            }
            sk.Finish("WarHospital", true);
        }

        /// <summary>A field gun (aimed toward +Z) in its emplacement: a long barrel raised over an armoured shield, spoked wheels, split trails dug in behind, a horseshoe of sandbags round it.</summary>
        static void SculptWarFieldGun(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarFieldGun");
            foreach (float e in new[] { -1f, 1f })
            {
                SpokedWheel(sk, new Vector3(e * 0.95f, 0.65f, 0f), 0.65f, skin.battleWood, skin.battleSteel);
                sk.Cyl(skin.battleOlive, new Vector3(e * 0.3f, 0.7f, -0.2f), new Vector3(e * 1.1f, 0.1f, -3.2f), 0.07f, 0.06f, 5);
            }
            sk.Cyl(skin.battleSteel, new Vector3(-0.95f, 0.65f, 0f), new Vector3(0.95f, 0.65f, 0f), 0.06f, 0.06f, 5);
            sk.Box(skin.battleOlive, new Vector3(0f, 1.25f, 0.3f), new Vector3(1.9f, 1.3f, 0.06f), 0.02f, Quaternion.Euler(-12f, 0f, 0f));
            var breech = new Vector3(0f, 1.2f, -0.5f); var muzzle = new Vector3(0f, 2.5f, 4.6f);
            sk.Cyl(skin.battleOlive, breech, Vector3.Lerp(breech, muzzle, 0.3f), 0.2f, 0.16f, 8);
            sk.Cyl(skin.battleSteel, Vector3.Lerp(breech, muzzle, 0.28f), muzzle, 0.1f, 0.08f, 8);
            sk.Cyl(skin.battleSteel, Vector3.Lerp(breech, muzzle, 0.94f), muzzle, 0.13f, 0.13f, 8);
            // The horseshoe of sandbags, open to the rear.
            for (int row = 0; row < 3; row++)
            for (int k = 0; k < 11; k++)
            {
                float a = Mathf.Lerp(-30f, 210f, (k + row * 0.5f) / 11f) * Mathf.Deg2Rad;
                sk.Ball(skin.battleSandbag, new Vector3(Mathf.Cos(a) * 2.9f, 0.16f + row * 0.28f, 0.4f + Mathf.Sin(a) * 2.9f), new Vector3(0.78f, 0.32f, 0.5f), Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f), 0.7f, 6, 4);
            }
            sk.Finish("WarFieldGun", true);
        }

        /// <summary>A quad anti-aircraft gun on a turntable in a ring of sandbags, its four barrels raised to the sky.</summary>
        static void SculptWarAAGun(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarAAGun");
            sk.Cyl(skin.battleSteel, Vector3.zero, new Vector3(0f, 0.3f, 0f), 1.3f, 1.2f, 12);
            sk.Box(skin.battleOlive, new Vector3(0f, 0.9f, -0.2f), new Vector3(1.1f, 1.1f, 1.4f), 0.08f);
            var up = Quaternion.Euler(-58f, 0f, 0f);
            foreach (float e in new[] { -1f, 1f })
            foreach (float f in new[] { -1f, 1f })
            {
                var breech = new Vector3(e * 0.42f, 1.3f + f * 0.16f, 0f);
                sk.Cyl(skin.battleSteel, breech, breech + up * new Vector3(0f, 0f, 3f), 0.05f, 0.035f, 5);
            }
            sk.Box(skin.battleOlive, new Vector3(0f, 1.3f, 0.2f), new Vector3(1.6f, 0.9f, 0.05f), 0.02f, Quaternion.Euler(-30f, 0f, 0f));
            for (int row = 0; row < 2; row++)
            for (int k = 0; k < 12; k++)
            {
                float a = (k + row * 0.5f) / 12f * Mathf.PI * 2f;
                sk.Ball(skin.battleSandbag, new Vector3(Mathf.Cos(a) * 2.5f, 0.16f + row * 0.28f, Mathf.Sin(a) * 2.5f), new Vector3(0.78f, 0.32f, 0.5f), Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f), 0.7f, 6, 4);
            }
            sk.Finish("WarAAGun", true);
        }

        /// <summary>A barrage balloon's winch lorry, and the cable running up from it to the balloon.</summary>
        static void SculptWarWinch(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarWinch");
            sk.Box(skin.battleOlive, new Vector3(0f, 1.1f, 0f), new Vector3(2.1f, 0.5f, 4.4f), 0.06f);
            sk.Box(skin.battleOlive, new Vector3(0f, 1.9f, 1.5f), new Vector3(2.1f, 1.2f, 1.3f), 0.1f);
            sk.Cyl(skin.battleSteel, new Vector3(-0.7f, 1.7f, -0.8f), new Vector3(0.7f, 1.7f, -0.8f), 0.5f, 0.5f, 10);
            foreach (float e in new[] { -1f, 1f })
            foreach (float z in new[] { 1.5f, -1.4f })
                WarWheel(sk, skin, new Vector3(e * 0.95f, 0.5f, z), 0.5f, 0.34f);
            sk.Cyl(skin.battleSteel, new Vector3(0f, 2.1f, -0.8f), new Vector3(0f, WarBalloonHeight - 4.2f, 0f), 0.025f, 0.02f, 4);
            sk.Finish("WarWinch", true);
        }

        // ---------------- The lines ----------------

        /// <summary>Three metres of sandbag parapet (along X, its front toward +Z): four courses of bags laid like brickwork, a firing step of duckboards behind, a helmet or a tin on top.</summary>
        static void SculptWarParapet(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarParapet");
            for (int row = 0; row < 4; row++)
            for (int k = 0; k < 5; k++)
            {
                float x = (k - 2f) * 0.72f + (row % 2) * 0.36f;
                if (x > 1.7f) continue;
                sk.Ball(skin.battleSandbag, new Vector3(x, 0.16f + row * 0.27f, (row % 2) * 0.04f), new Vector3(0.76f, 0.32f, 0.52f), Quaternion.Euler(0f, (k * 7 + row * 5) % 9 - 4f, 0f), 0.7f, 6, 4);
            }
            sk.Box(skin.battleWood, new Vector3(0f, 0.1f, -0.75f), new Vector3(3f, 0.08f, 0.7f), 0.01f, null, 2, 0.7f);
            sk.Ball(skin.battleOlive, new Vector3(0.7f, 1.2f, 0f), new Vector3(0.34f, 0.24f, 0.36f), Quaternion.Euler(8f, 0f, 14f), 1f, 6, 4, 0f, 90f);
            sk.Finish("WarParapet", true);
        }

        /// <summary>A stretch of barbed wire entanglement (along X): crossed pickets with three coils strung between them.</summary>
        static void SculptWarWire(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarWire");
            foreach (float x in new[] { -1.4f, 0f, 1.4f })
            foreach (float e in new[] { -1f, 1f })
                sk.Cyl(skin.battleWood, new Vector3(x - e * 0.3f, 0f, e * 0.25f), new Vector3(x + e * 0.3f, 1.1f, -e * 0.25f), 0.03f, 0.03f, 4);
            for (int coil = 0; coil < 9; coil++)
                sk.Torus(skin.battleWire, new Vector3(-1.4f + coil * 0.35f, 0.5f, 0f), 0.42f, 0.012f, Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(0f, coil * 20f, 12f), 10, 3);
            sk.Finish("WarWire", false);
        }

        /// <summary>A pillbox (its slit toward +Z): a low dome of concrete with a dark firing slit, a steel door behind, sandbags heaped on its roof.</summary>
        static void SculptWarBunker(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarBunker");
            sk.Ball(skin.battleConcrete, new Vector3(0f, -0.2f, 0f), new Vector3(6.4f, 5.2f, 5.6f), null, 0.75f, 12, 6, 0f, 90f);
            sk.Box(skin.battleRubber, new Vector3(0f, 1.25f, 2.5f), new Vector3(2.6f, 0.36f, 0.6f), 0.03f);
            sk.Box(skin.battleConcrete, new Vector3(0f, 1.52f, 2.75f), new Vector3(3.2f, 0.2f, 0.5f), 0.04f);
            sk.Box(skin.battleSteel, new Vector3(0f, 0.9f, -2.7f), new Vector3(0.9f, 1.7f, 0.3f), 0.03f);
            for (int k = 0; k < 7; k++)
                sk.Ball(skin.battleSandbag, new Vector3((k - 3f) * 0.6f, 2.45f - Mathf.Abs(k - 3f) * 0.12f, 0.6f - (k % 2) * 0.5f), new Vector3(0.78f, 0.32f, 0.5f), Quaternion.Euler(0f, k * 23f, 0f), 0.7f, 6, 4);
            sk.Finish("WarBunker", true);
        }

        /// <summary>A soldier's grave: a low mound, his rifle driven into it muzzle down, his helmet on the butt.</summary>
        static void SculptWarGrave(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarGrave");
            sk.Ball(skin.battleSandbag, new Vector3(0f, 0f, 0.7f), new Vector3(0.9f, 0.4f, 1.9f), null, 1f, 8, 4, 0f, 90f);
            sk.Cyl(skin.battleWood, new Vector3(0f, 0f, 0f), new Vector3(0.04f, 1.15f, -0.03f), 0.035f, 0.05f, 5);
            sk.Cyl(skin.battleSteel, new Vector3(0f, 0.1f, 0f), new Vector3(0.02f, 0.6f, -0.015f), 0.022f, 0.022f, 4);
            sk.Ball(skin.battleOlive, new Vector3(0.04f, 1.14f, -0.03f), new Vector3(0.36f, 0.26f, 0.38f), Quaternion.Euler(10f, 0f, 16f), 1f, 6, 4, -10f, 90f);
            sk.Finish("WarGrave", false);
        }

        /// <summary>A supply dump: ammunition crates stacked two deep, oil drums, a jerrycan.</summary>
        static void SculptWarCrates(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarCrates");
            foreach (var (x, y, z, turn) in new[] { (0f, 0.25f, 0f, 0f), (0.95f, 0.25f, 0.1f, 8f), (0.45f, 0.75f, 0.05f, -6f), (-0.2f, 0.25f, 0.9f, 80f) })
                sk.Box(skin.battleCrate, new Vector3(x, y, z), new Vector3(0.9f, 0.5f, 0.6f), 0.02f, Quaternion.Euler(0f, turn, 0f), 2, 0.9f);
            foreach (var (x, z) in new[] { (-1.1f, -0.1f), (-1.3f, 0.6f) })
            {
                sk.Cyl(skin.battleDrum, new Vector3(x, 0f, z), new Vector3(x, 0.9f, z), 0.3f, 0.3f, 10, 0.03f);
                sk.Torus(skin.battleSteel, new Vector3(x, 0.45f, z), 0.305f, 0.015f, null, 10, 3);
            }
            sk.Box(skin.battleOlive, new Vector3(1.2f, 0.24f, 0.9f), new Vector3(0.18f, 0.48f, 0.36f), 0.04f);
            sk.Finish("WarCrates", true);
        }

        // ---------------- Smoke ----------------

        /// <summary>Where the burning wreck's turret sits (its open hatch is above it).</summary>
        static readonly Vector3 WarWreckSeat = new Vector3(0.25f, 1.9f, -0.3f);

        /// <summary>
        /// A column of billowing smoke: its foot, how tall it climbs, a puff's size at the foot, how far
        /// its top leans downwind and how much it wobbles, how many puffs are on their way up at once,
        /// how long each takes to climb (seconds), how pale it starts (0 black .. 1 grey) and how thick.
        /// </summary>
        struct SmokeColumn
        {
            public Vector3 foot;
            public float height, size, lean, wobble, life, pale, thick;
            public int puffs;
        }

        static readonly List<SmokeColumn> s_frontSmoke = new List<SmokeColumn>();   // (filled as the front line is built)
        static Material s_smokeMat;

        /// <summary>The smoke's mesh: a square for every puff, for the smoke shader to send up its column (see Smoke.shader).</summary>
        static Mesh SmokeField(List<SmokeColumn> columns, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var pos = new List<Vector3>(); var corner = new List<Vector2>(); var puff = new List<Vector4>(); var look = new List<Vector4>(); var thick = new List<Vector2>();
            var tris = new List<int>();
            var bounds = new Bounds(columns.Count > 0 ? columns[0].foot : Vector3.zero, Vector3.zero);
            foreach (var c in columns)
            {
                float rate = 1f / Mathf.Max(1f, c.life);
                for (int p = 0; p < c.puffs; p++)
                {
                    // Evenly spaced up the column (a little jitter), so it never thins out.
                    var a = new Vector4((p + R() * 0.6f) / c.puffs, rate * (0.9f + R() * 0.2f), c.height, c.size * (0.8f + R() * 0.4f));
                    var b = new Vector4(c.lean, c.wobble, c.pale, R());
                    int i = pos.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        pos.Add(c.foot); puff.Add(a); look.Add(b); thick.Add(new Vector2(c.thick, 0f));
                        corner.Add(new Vector2(k == 0 || k == 3 ? -1f : 1f, k < 2 ? -1f : 1f));
                    }
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
                }
                bounds.Encapsulate(c.foot);
                bounds.Encapsulate(c.foot + Vector3.up * c.height);
                bounds.Encapsulate(c.foot + new Vector3(c.lean, c.height, c.lean));
                bounds.Encapsulate(c.foot + new Vector3(-c.lean, 0f, -c.lean));
            }
            var mesh = new Mesh { name = "Smoke", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pos); mesh.SetUVs(0, corner); mesh.SetUVs(1, puff); mesh.SetUVs(2, look); mesh.SetUVs(3, thick);
            mesh.SetTriangles(tris, 0, false);
            bounds.Expand(12f);   // (the puffs swell and wobble beyond the columns)
            mesh.bounds = bounds;
            return mesh;
        }

        /// <summary>Show the smoke in this dimension (the same billows in every one, drawn with one material).</summary>
        static void AddSmoke(Transform parent, Mesh field, int layer)
        {
            if (field == null) return;
            if (s_smokeMat == null)
            {
                var shader = Shader.Find("Lenticular/Smoke");
                if (shader == null) return;
                s_smokeMat = new Material(shader) { name = "Smoke" };
                var wind = Quaternion.Euler(0f, 40f, 0f) * Vector3.forward;   // (the way the old columns leaned)
                s_smokeMat.SetVector("_Wind", new Vector4(wind.x, 0f, wind.z, 0f));
            }
            var go = new GameObject("Smoke") { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = field;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = s_smokeMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>The supply road: a band of churned mud round the battlefield, a rut worn down each side.</summary>
        static void SculptWarRoad(Transform root, Skin skin, float radius, string key)
        {
            var sk = Sculpt.Begin(root, key);
            System.Func<float, float, Vector3> Band(float r0, float r1, float y) => (s, t) =>
            {
                float a = s * Mathf.PI * 2f, r = Mathf.Lerp(r0, r1, t);
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            };
            sk.Grid(skin.battleMud, 96, 1, Band(radius - 3f, radius + 3f, 0.015f), true, true);
            foreach (float e in new[] { -1f, 1f })
                sk.Grid(skin.battleWreck, 96, 1, Band(radius + e * 1.3f - 0.2f, radius + e * 1.3f + 0.2f, 0.025f), true, true);
            sk.Finish("WarRoad", false);
        }

        // ---------------- Ruins ----------------

        /// <summary>The ruins of a farmhouse: jagged brick walls round a floor of rubble, a doorway still standing, the chimney, charred beams fallen across it.</summary>
        static void SculptWarRuin(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarRuin");
            var heights = new[] { 3.4f, 2.2f, 1.1f, 2.8f, 0.7f, 1.8f, 3.1f, 1.4f };
            for (int k = 0; k < 8; k++)
            {
                // (The back wall and the two side walls, in stretches broken off at different heights.)
                Vector3 c; Quaternion q = Quaternion.identity;
                if (k < 4) c = new Vector3(-3.3f + k * 2.2f, 0f, -3f);
                else { c = new Vector3(k % 2 == 0 ? -4.4f : 4.4f, 0f, -1.9f + ((k - 4) / 2) * 2.2f); q = Quaternion.Euler(0f, 90f, 0f); }
                sk.Box(skin.battleBrick, c + Vector3.up * (heights[k] / 2f), new Vector3(2.2f, heights[k], 0.4f), 0.04f, q, 2, 0.4f);
            }
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.battleBrick, new Vector3(1.6f + e * 0.75f, 1.2f, 2.4f), new Vector3(0.5f, 2.4f, 0.4f), 0.04f, null, 2, 0.4f);
            sk.Box(skin.battleBrick, new Vector3(1.6f, 2.55f, 2.4f), new Vector3(2.2f, 0.4f, 0.42f), 0.04f, null, 2, 0.4f);
            sk.Box(skin.battleBrick, new Vector3(-3.6f, 2.6f, -2.5f), new Vector3(1f, 5.2f, 1f), 0.05f, null, 2, 0.4f);
            for (int k = 0; k < 9; k++)
            {
                float s = 0.4f + (k % 4) * 0.22f;
                sk.Ball(skin.battleBrick, new Vector3(Mathf.Sin(k * 2.3f) * 3.2f, s * 0.2f, Mathf.Cos(k * 1.7f) * 2.2f), new Vector3(s * 1.5f, s, s * 1.2f), Quaternion.Euler(0f, k * 50f, 0f), 0.75f, 6, 4);
            }
            sk.Box(skin.battleBark, new Vector3(-0.6f, 1f, -0.6f), new Vector3(0.24f, 0.24f, 5.4f), 0.02f, Quaternion.Euler(-22f, 30f, 0f));
            sk.Box(skin.battleBark, new Vector3(1.4f, 0.6f, -1.2f), new Vector3(0.24f, 0.24f, 4.2f), 0.02f, Quaternion.Euler(-12f, -50f, 0f));
            sk.Finish("WarRuin", true);
        }

        /// <summary>What is left of a church: the tower to twelve metres, its top shot away, dark windows in its faces, a length of nave wall and a heap of rubble.</summary>
        static void SculptWarChurchRuin(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WarChurchRuin");
            sk.Box(skin.battleConcrete, new Vector3(0f, 4.5f, 0f), new Vector3(4.4f, 9f, 4.4f), 0.06f, null, 2, 0.3f);
            var tops = new[] { 3.6f, 1.2f, 2.6f, 0.4f };
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0f, k * 90f, 0f);
                sk.Box(skin.battleConcrete, q * new Vector3(1.55f, 9f + tops[k] / 2f, 1.55f), new Vector3(1.3f, tops[k], 1.3f), 0.05f, q, 2, 0.3f);
                sk.Box(skin.battleRubber, q * new Vector3(0f, 6.2f, 2.21f), new Vector3(0.9f, 2f, 0.06f), 0.02f, q);
                sk.Ball(skin.battleRubber, q * new Vector3(0f, 7.2f, 2.21f), new Vector3(0.9f, 1f, 0.06f), q, 1f, 8, 4);
            }
            sk.Box(skin.battleConcrete, new Vector3(0f, 1.8f, -6f), new Vector3(0.6f, 3.6f, 7.6f), 0.05f, null, 2, 0.3f);
            sk.Box(skin.battleConcrete, new Vector3(-4.6f, 1.1f, -5f), new Vector3(0.6f, 2.2f, 5f), 0.05f, null, 2, 0.3f);
            for (int k = 0; k < 10; k++)
            {
                float s = 0.5f + (k % 4) * 0.28f;
                sk.Ball(skin.battleConcrete, new Vector3(-2.4f + Mathf.Sin(k * 2.1f) * 2.6f, s * 0.2f, -3.6f + Mathf.Cos(k * 1.3f) * 2.8f), new Vector3(s * 1.5f, s, s * 1.2f), Quaternion.Euler(0f, k * 47f, 0f), 0.75f, 6, 4);
            }
            sk.Finish("WarChurchRuin", true);
        }
    }
}
