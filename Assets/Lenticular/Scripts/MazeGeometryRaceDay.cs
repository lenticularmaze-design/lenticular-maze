using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // Race day at the Raceway.
    //
    // Between the track and the grandstands: gravel traps behind tyre walls at the corners, a
    // pit lane down one side (a pit wall, a row of team gazebos each with a car under it and
    // tyres stacked beside, a podium before a chequered backdrop), marshal posts with their
    // flags, a tow truck, an ambulance and a fire tender standing by, advertising hoardings along
    // the stands, camera towers, great flags and two big screens.
    //
    // Behind the stands is the paddock (team transporters, hospitality marquees, food stalls,
    // trees), and round the whole venue runs a ring road where a safety car leads six racing
    // cars on a parade lap. Beyond it: car parks full of cars, a fun fair (a turning Ferris
    // wheel, a carousel, a big top, a helter-skelter), a helipad with a helicopter and the TV
    // trucks, trees, green hills and white clouds. Hot-air balloons drift overhead, a blimp
    // circles, and a little aeroplane tows a banner in the dimension's colour.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): everything fixed is sculpted and combined once
    // per maze size and shared by every dimension; whatever moves is each dimension's own.
    public static partial class MazeGeometry
    {
        /// <summary>How far out the grandstands' fronts are, the floodlight masts (on the diagonals), and the middle of the ring road beyond them.</summary>
        static float RaceInner(MazeLayout maze) => maze.HalfExtent * 1.45f + 7f;
        static float RaceMast(MazeLayout maze) => RaceInner(maze) * 1.42f + 4f;
        static float RaceRing(MazeLayout maze) => RaceMast(maze) + 7.5f;
        static Vector3 FerrisAt(MazeLayout maze) => new Vector3(-10f, 0f, RaceRing(maze) + 24f);
        static Vector3 CarouselAt(MazeLayout maze) => new Vector3(17f, 0f, RaceRing(maze) + 14f);
        const float FerrisHub = 15.5f;

        /// <summary>Race day round the circuit (shared), and everything that moves in it (this dimension's own): the parade lap, the Ferris wheel and carousel, balloons, a blimp and a banner plane.</summary>
        public static void AddRacewayOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "RaceDay";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                ShowShared(key, parent, maze, skin, layer, temp => BuildRaceDay(temp, maze, skin));
                float inner = RaceInner(maze), ring = RaceRing(maze), reach = ViewReach(maze);
                var rng = new System.Random(maze.size * 23 + 7);
                float R() => (float)rng.NextDouble();
                var paints = new[] { skin.raceBarrier, skin.raceRed, skin.raceBlue, skin.raceYellow, skin.raceTent, skin.raceOrange };

                var life = new GameObject("RaceDayLife") { layer = layer }.transform;
                life.SetParent(parent, false);
                Transform Mover(string name, Vector3 pos, Quaternion rot, float scale = 1f)
                {
                    var t = new GameObject(name) { layer = layer }.transform;
                    t.SetParent(life, false);
                    t.localPosition = pos; t.localRotation = rot; t.localScale = Vector3.one * scale;
                    return t;
                }

                // The parade lap: a safety car leading six racing cars round the ring road, nose to tail.
                for (int k = 0; k < 7; k++)
                {
                    var car = Mover(k == 0 ? "SafetyCar" : "ParadeCar", Vector3.zero, Quaternion.identity);
                    if (k == 0) SculptSafetyCar(car, skin); else SculptTrackCar(car, skin, paints[(k - 1) % paints.Length]);
                    LayerAll(car, layer);
                    var lap = car.gameObject.AddComponent<OrbitDrift>();
                    lap.centre = Vector3.up * 0.04f; lap.radius = ring + (k == 0 ? 0f : (k % 2 == 0 ? 1.1f : -1.1f));
                    lap.speed = 15f / ring;                                  // (fifteen metres a second, as a turn rate)
                    lap.phase = -(k == 0 ? 0f : 9f + (k - 1) * 5.2f) / ring;   // (the grid follows in a staggered file)
                    lap.faceTravel = true;
                }

                // The fun fair's Ferris wheel and carousel, turning.
                var wheel = Mover("FerrisWheel", FerrisAt(maze) + Vector3.up * FerrisHub, Quaternion.identity);
                SculptFerrisWheel(wheel, skin);
                LayerAll(wheel, layer);
                var turn = wheel.gameObject.AddComponent<OrbitDrift>();
                turn.centre = wheel.localPosition; turn.spinAxis = Vector3.forward; turn.spinSpeed = 7f;
                var carousel = Mover("Carousel", CarouselAt(maze), Quaternion.identity);
                SculptCarousel(carousel, skin);
                LayerAll(carousel, layer);
                var spin = carousel.gameObject.AddComponent<OrbitDrift>();
                spin.centre = carousel.localPosition; spin.spinAxis = Vector3.up; spin.spinSpeed = 32f;

                // Hot-air balloons drifting in slow circles beyond the stands.
                for (int k = 0; k < 5; k++)
                {
                    var balloon = Mover("Balloon", Vector3.zero, Quaternion.Euler(0f, R() * 360f, 0f), 0.9f + R() * 0.4f);
                    SculptBalloon(balloon, skin, paints[k % 2 == 0 ? 0 : 1 + k % 5], paints[k % 2 == 0 ? 4 : 0]);
                    LayerAll(balloon, layer);
                    var drift = balloon.gameObject.AddComponent<OrbitDrift>();
                    drift.centre = Radial((k + 0.3f + R() * 0.4f) / 5f * Mathf.PI * 2f) * Mathf.Lerp(inner + 26f, reach + 24f, R()) + Vector3.up * (22f + R() * 10f);   // (baskets 22 to 32 m up: the envelopes stay below the blimp, the blimp below the banner plane, so their ways never meet; user's rule, nothing out there passes through anything else)
                    drift.radius = 10f + R() * 14f;
                    drift.speed = (k % 2 == 0 ? 1f : -1f) * (0.9f + R() * 0.7f) / drift.radius;
                    drift.phase = R() * 6.28f; drift.bob = 2.5f; drift.bobSpeed = 0.12f + R() * 0.08f;
                    drift.keepClear = true; drift.size = 5f;   // (up over the Ferris wheel and the floodlights if it drifts that way)
                }

                // A blimp circling the venue, and a little aeroplane towing a banner the other way, higher up.
                var blimp = Mover("Blimp", Vector3.zero, Quaternion.identity);
                SculptBlimp(blimp, skin);
                LayerAll(blimp, layer);
                var cruise = blimp.gameObject.AddComponent<OrbitDrift>();
                cruise.centre = Vector3.up * 60f; cruise.radius = ring + 14f; cruise.speed = 5f / cruise.radius;
                cruise.phase = 2f; cruise.bob = 1.5f; cruise.bobSpeed = 0.1f; cruise.faceTravel = true;
                var plane = Mover("BannerPlane", Vector3.zero, Quaternion.identity);
                SculptBannerPlane(plane, skin);
                LayerAll(plane, layer);
                var fly = plane.gameObject.AddComponent<OrbitDrift>();
                fly.centre = Vector3.up * 74f; fly.radius = reach + 30f; fly.speed = -20f / fly.radius;
                fly.phase = 4f; fly.bob = 2f; fly.bobSpeed = 0.2f; fly.faceTravel = true; fly.bank = -10f;
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildRaceDay(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(2024);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, inner = RaceInner(maze), back = inner + 10.6f, sideLen = half + 5f, ring = RaceRing(maze), reach = ViewReach(maze);
            float infield = inner - half;   // (13 m round the smallest circuit, 21 m round the biggest)
            var paints = new[] { skin.raceBarrier, skin.raceRed, skin.raceBlue, skin.raceYellow, skin.raceTent, skin.raceOrange };
            var tyres = new[] { Frozen("TyreStack", r => SculptTyreStack(r, skin, skin.raceTent)), Frozen("TyreStack", r => SculptTyreStack(r, skin, skin.raceBarrier)) };
            var cars = new List<(Mesh, Material)>[paints.Length];
            for (int k = 0; k < paints.Length; k++) { var paint = paints[k]; cars[k] = Frozen("TrackCar", r => SculptTrackCar(r, skin, paint)); }

            // ---- Between the track and the stands ----
            // Gravel traps behind tyre walls off each corner of the track.
            for (int c = 0; c < 4; c++)
            {
                float sx = c < 2 ? 1f : -1f, sz = c % 2 == 0 ? 1f : -1f;
                Prop("GravelTrap", parent, PrimitiveType.Cube, new Vector3(sx * (half + 6.5f), 0.015f, sz * (half + 6.5f)), Quaternion.identity, new Vector3(9f, 0.03f, 9f), skin.raceGravel, false);
                var corner = new Vector3(sx * half, 0f, sz * half);
                for (int k = 0; k < 19; k++)
                {
                    float a = Mathf.Lerp(12f, 78f, k / 18f) * Mathf.Deg2Rad;
                    PlaceShape(tyres[k % 2], parent, corner + new Vector3(sx * Mathf.Cos(a), 0f, sz * Mathf.Sin(a)) * Mathf.Min(12.4f, infield - 2.6f), Quaternion.Euler(0f, k * 37f, 0f), Vector3.one, true);
                }
            }
            var marshal = Frozen("MarshalPost", r => SculptMarshalPost(r, skin));
            var camera = Frozen("CameraTower", r => SculptCameraTower(r, skin));
            var flag = Frozen("RaceFlag", r => SculptFlagPole(r, skin));
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward; var side = rot * Vector3.right;
                var toTrack = Quaternion.LookRotation(-outward);
                // Hoardings along the foot of the stand; a camera tower at one end of it and a great flag at the other.
                int boards = Mathf.FloorToInt(sideLen * 2f / 4.2f);
                for (int i = 0; i < boards; i++)
                    Prop("Hoarding", parent, PrimitiveType.Cube, outward * (inner - 1.1f) + side * ((i + 0.5f - boards / 2f) * 4.2f) + Vector3.up * 0.6f, rot, new Vector3(4f, 1.1f, 0.14f), paints[(i + s) % 5], false);
                PlaceShape(camera, parent, outward * (inner + 2.5f) + side * (sideLen + 2.8f), toTrack, Vector3.one, true);
                PlaceShape(flag, parent, outward * (inner + 2.5f) - side * (sideLen + 2.8f), rot, Vector3.one);

                if (s == 2)
                {
                    // The pit lane: the pit wall, then a gazebo for each team with its car under it and tyres beside.
                    float run = half * 1.4f, boxes = half + Mathf.Min(10f, infield - 5.4f), pitWall = boxes - 4.8f;
                    Prop("PitWall", parent, PrimitiveType.Cube, outward * pitWall + Vector3.up * 0.5f, rot, new Vector3(run, 1f, 0.35f), skin.raceStand, false);
                    Prop("PitWallBand", parent, PrimitiveType.Cube, outward * pitWall + Vector3.up * 1.02f, rot, new Vector3(run, 0.08f, 0.4f), skin.raceBarrier, false);
                    int teams = Mathf.Max(3, Mathf.FloorToInt(run / 5.2f));
                    for (int i = 0; i < teams; i++)
                    {
                        var at = outward * boxes + side * ((i - (teams - 1) / 2f) * 5.2f);
                        int paint = i % paints.Length;
                        PlaceShape(Frozen("PitGazebo", r => SculptGazebo(r, skin, paints[paint])), parent, at, rot, Vector3.one, true);
                        PlaceShape(cars[paint], parent, at + outward * 0.2f, toTrack, Vector3.one, true);
                        PlaceShape(tyres[i % 2], parent, at + side * 1.25f + outward * 1.3f, Quaternion.identity, Vector3.one, true);
                        PlaceShape(tyres[(i + 1) % 2], parent, at - side * 1.3f + outward * 1.2f, Quaternion.identity, Vector3.one, true);
                    }
                    PlaceShape(Frozen("Podium", r => SculptPodium(r, skin)), parent, outward * (boxes - 0.5f) - side * Mathf.Min(run / 2f + 5f, half - 0.6f), toTrack, Vector3.one, true);
                    continue;
                }
                // The other three sides: marshal posts, and an emergency vehicle standing by.
                foreach (float u in new[] { -0.5f, 0.5f })
                    PlaceShape(marshal, parent, outward * (half + 6.2f) + side * (u * half), toTrack, Vector3.one, true);
                int kind = s == 0 ? 1 : s == 1 ? 0 : 2;
                PlaceShape(Frozen("ServiceTruck", r => SculptServiceTruck(r, skin, kind)), parent, outward * (half + 10.5f) + side * (half * 0.12f), rot * Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
            }
            // Two big screens, on the diagonals between the stands.
            var screen = Frozen("Jumbotron", r => SculptJumbotron(r, skin));
            foreach (float deg in new[] { 45f, 225f })
            {
                var dir = Quaternion.Euler(0f, deg, 0f) * Vector3.forward;
                PlaceShape(screen, parent, dir * (RaceMast(maze) - 8f), Quaternion.LookRotation(-dir), Vector3.one);
            }

            // ---- The paddock, behind the stands ----
            float depth = ring - 3.8f - back;
            var tree = new[] { Frozen("RaceTree", r => SculptRaceTree(r, skin, 0)), Frozen("RaceTree", r => SculptRaceTree(r, skin, 1)) };
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward; var side = rot * Vector3.right;
                if (s == 2)
                {
                    // Team transporters, backed up to the pits' stand (side by side where there's room, else end to end).
                    bool across = depth >= 18f;
                    float pitch = across ? 4.2f : 17.5f;
                    int n = Mathf.Max(1, Mathf.FloorToInt((sideLen * 2f - 2f) / pitch));
                    for (int i = 0; i < n; i++)
                    {
                        var paint = paints[i % paints.Length];
                        PlaceShape(Frozen("Transporter", r => SculptTransporter(r, skin, paint)), parent, outward * (back + (across ? 9.5f : 2.8f)) + side * ((i - (n - 1) / 2f) * pitch),
                            across ? rot : rot * Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
                    }
                }
                else if (s == 0)
                {
                    var marquee = Frozen("Marquee", r => SculptMarquee(r, skin));
                    int n = Mathf.Max(1, Mathf.FloorToInt(sideLen * 2f / 10.5f));
                    for (int i = 0; i < n; i++)
                        PlaceShape(marquee, parent, outward * (back + 4.4f) + side * ((i - (n - 1) / 2f) * 10.5f), rot, Vector3.one, true);
                }
                else
                {
                    int n = Mathf.Max(2, Mathf.FloorToInt(sideLen * 2f / 5.5f));
                    for (int i = 0; i < n; i++)
                    {
                        var paint = paints[(i + s) % paints.Length];
                        PlaceShape(Frozen("FoodStall", r => SculptFoodStall(r, skin, paint)), parent, outward * (back + 2.6f) + side * ((i - (n - 1) / 2f) * 5.5f), rot, Vector3.one, true);
                    }
                    if (depth >= 10f)
                        for (int i = 0; i < Mathf.FloorToInt(sideLen * 2f / 9f); i++)
                            PlaceShape(tree[i % 2], parent, outward * (back + 8f) + side * ((i + 0.5f) * 9f - sideLen), Quaternion.Euler(0f, i * 70f, 0f), Vector3.one * (0.8f + (i % 3) * 0.12f));
                }
            }

            // ---- The ring road ----
            PlaceShape(Frozen("RingRoad", r => SculptRingRoad(r, skin, ring, "RingRoad" + maze.size)), parent, Vector3.zero, Quaternion.identity, Vector3.one);

            // ---- Beyond the ring road ----
            var space = new Spacing();
            // Car parks to east and west: rows of cars, most of the spaces taken.
            var parked = new List<(Mesh, Material)>[6];
            var bodywork = new[] { skin.raceRed, skin.raceBlue, skin.raceYellow, skin.raceTent, skin.racePost, skin.vampIron };   // (never the tyres' or the glass's own paint)
            for (int k = 0; k < 6; k++) { var paint = bodywork[k]; parked[k] = Frozen("ParkedCar", r => SculptParkedCar(r, skin, paint)); }
            foreach (float e in new[] { -1f, 1f })
            {
                float x0 = ring + 8f;
                Prop("CarPark", parent, PrimitiveType.Cube, new Vector3(e * (x0 + 14.5f), 0.012f, 0f), Quaternion.identity, new Vector3(31f, 0.03f, 84f), skin.raceAsphalt, false);
                ReserveBar(space, new Vector3(e * (x0 + 6f), 0f, -42f), new Vector3(e * (x0 + 6f), 0f, 42f), 7f);
                ReserveBar(space, new Vector3(e * (x0 + 22f), 0f, -42f), new Vector3(e * (x0 + 22f), 0f, 42f), 9f);
                for (int row = 0; row < 5; row++)
                for (int col = 0; col < 30; col++)
                {
                    if (col == 14 || col == 15 || R() < 0.14f) continue;                 // (an aisle up the middle, and the odd empty space)
                    var at = new Vector3(e * (x0 + 2.5f + row * 6f), 0f, (col - 14.5f) * 2.7f);
                    PlaceShape(parked[rng.Next(6)], parent, at, Quaternion.Euler(0f, (row % 2 == 0 ? 90f : -90f) + (R() - 0.5f) * 5f, 0f), Vector3.one);
                }
            }
            // The fun fair to the north: the Ferris wheel's frame, the carousel's stand, a big top, a helter-skelter, stalls.
            var ferris = FerrisAt(maze); var carousel = CarouselAt(maze);
            PlaceShape(Frozen("FerrisFrame", r => SculptFerrisFrame(r, skin)), parent, ferris, Quaternion.identity, Vector3.one, true);
            Reserve(space, ferris, 15f);
            Prop("CarouselStand", parent, PrimitiveType.Cylinder, carousel + Vector3.up * 0.12f, Quaternion.identity, new Vector3(9.6f, 0.12f, 9.6f), skin.raceStand, false);
            Reserve(space, carousel, 6f);
            var bigTop = new Vector3(36f, 0f, ring + 27f);
            PlaceShape(Frozen("BigTop", r => SculptBigTop(r, skin)), parent, bigTop, Quaternion.Euler(0f, 200f, 0f), Vector3.one, true);
            Reserve(space, bigTop, 11f);
            var helter = new Vector3(5.5f, 0f, ring + 11.5f);
            PlaceShape(Frozen("HelterSkelter", r => SculptHelter(r, skin)), parent, helter, Quaternion.identity, Vector3.one, true);
            Reserve(space, helter, 4f);
            for (int i = 0; i < 4; i++)
            {
                var paint = paints[(i * 2 + 1) % paints.Length];
                var at = new Vector3(-34f + i * 5.6f, 0f, ring + 9f);
                PlaceShape(Frozen("FoodStall", r => SculptFoodStall(r, skin, paint)), parent, at, Quaternion.Euler(0f, 180f, 0f), Vector3.one, true);
                space.Add(at, 3.2f);
            }
            // To the south: the helipad with a helicopter on it, and the TV trucks.
            var pad = new Vector3(15f, 0f, -(ring + 18f));
            Prop("Helipad", parent, PrimitiveType.Cylinder, pad + Vector3.up * 0.02f, Quaternion.identity, new Vector3(15f, 0.02f, 15f), skin.raceStand, false);
            foreach (float e in new[] { -1f, 1f }) Prop("HelipadH", parent, PrimitiveType.Cube, pad + new Vector3(e * 1.6f, 0.05f, 0f), Quaternion.identity, new Vector3(0.6f, 0.02f, 5f), skin.raceTent, false);
            Prop("HelipadH", parent, PrimitiveType.Cube, pad + Vector3.up * 0.05f, Quaternion.identity, new Vector3(3.2f, 0.02f, 0.6f), skin.raceTent, false);
            PlaceShape(Frozen("Helicopter", r => SculptHelicopter(r, skin)), parent, pad + Vector3.up * 0.05f, Quaternion.Euler(0f, 60f, 0f), Vector3.one, true);
            Reserve(space, pad, 9f);
            var tv = Frozen("TvTruck", r => SculptTvTruck(r, skin));
            for (int i = 0; i < 2; i++)
            {
                var at = new Vector3(-12f - i * 7f, 0f, -(ring + 12f + i * 1.5f));
                PlaceShape(tv, parent, at, Quaternion.Euler(0f, 80f + i * 25f, 0f), Vector3.one, true);
                space.Add(at, 4.6f);
            }
            // Trees all round, out to the hills.
            int trees = CountFor(ring + 7f, reach + 60f, 0.16f, 40, 520);
            for (int k = 0; k < trees; k++)
            {
                float s = 0.8f + R() * 0.7f;
                if (space.OnRing(rng, ring + 7f, reach + 60f, 2.4f * s, out var p, gap: 0.4f))
                    PlaceShape(tree[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.9f + R() * 0.3f), s));
            }
            // Green hills on the horizon (on a wide apron of grass, so no sky shows under them past the edge of the mown ground), and white clouds above them.
            for (int s = 0; s < 4; s++)   // (four pieces round the venue: nothing under the track itself, where the holes look down)
                Prop("Apron", parent, PrimitiveType.Cube, Quaternion.Euler(0f, s * 90f, 0f) * new Vector3(50f, -0.45f, 275f), Quaternion.Euler(0f, s * 90f, 0f), new Vector3(650f, 0.2f, 350f), skin.raceHill, false);
            for (int k = 0; k < 16; k++)
            {
                var p = Radial((k + R() * 0.6f) / 16f * Mathf.PI * 2f) * (reach + 95f + R() * 70f);
                Prop("Hill", parent, LabBall, p + Vector3.down * 4f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(110f + R() * 70f, 22f + R() * 26f, 90f + R() * 50f), skin.raceHill, false);
            }
            var clouds = new[] { Frozen("Cloud", r => SculptCloud(r, skin, 0)), Frozen("Cloud", r => SculptCloud(r, skin, 1)) };
            for (int k = 0; k < 12; k++)
            {
                var p = Radial((k + R() * 0.8f) / 12f * Mathf.PI * 2f) * (120f + R() * 150f) + Vector3.up * (70f + R() * 40f);
                PlaceShape(clouds[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (1f + R() * 1.3f));
            }
        }

        // ---------------- Cars and trucks (each with its nose toward +Z) ----------------

        /// <summary>A wheel with its axle along X, from the inside face at "inner" outward by "width" on the side its x is on.</summary>
        static void Tyre(Sculpt sk, Skin skin, Vector3 inner, float radius, float width)
        {
            var outer = inner + Vector3.right * (inner.x < 0f ? -width : width);
            sk.Cyl(skin.raceTyre, inner, outer, radius, radius, 10, 0.04f);
            sk.Cyl(skin.racePost, outer, outer + Vector3.right * (inner.x < 0f ? -0.01f : 0.01f), radius * 0.55f, radius * 0.55f, 8);
        }

        /// <summary>A racing car, three and a half metres long: a slim tub and nose in its team's paint, sidepods, silver wings front and rear, the driver's gold helmet, four fat tyres. (No part of it may be in a paint a team could have: one mesh serves every team.)</summary>
        static void SculptTrackCar(Transform root, Skin skin, Material paint)
        {
            var sk = Sculpt.Begin(root, "TrackCar");
            sk.Sweep(paint, new[] { new Vector3(0f, 0.32f, -1.5f), new Vector3(0f, 0.3f, 1.75f) }, new[] { Ke(0f, 0.28f, 0.14f, 3f), Ke(0.3f, 0.36f, 0.18f, 3f), Ke(0.6f, 0.2f, 0.13f, 3f), Ke(1f, 0.07f, 0.05f, 2.5f) },
                10, Cap.Round, Cap.Round, 0.4f, true, default, Vector3.right);
            sk.Box(skin.raceTyre, new Vector3(0f, 0.12f, 0f), new Vector3(0.85f, 0.04f, 2.9f), 0.01f);
            sk.Ball(skin.vampGilt, new Vector3(0f, 0.55f, 0.05f), new Vector3(0.25f, 0.25f, 0.28f), null, 1f, 8, 5);
            sk.Box(paint, new Vector3(0f, 0.52f, -0.75f), new Vector3(0.22f, 0.34f, 0.95f), 0.06f);
            sk.Box(skin.racePost, new Vector3(0f, 0.13f, 1.72f), new Vector3(1.5f, 0.04f, 0.34f), 0.01f);
            sk.Box(skin.racePost, new Vector3(0f, 0.84f, -1.5f), new Vector3(1.2f, 0.05f, 0.36f), 0.01f, Quaternion.Euler(-10f, 0f, 0f));
            sk.Box(skin.raceTyre, new Vector3(0f, 0.6f, -1.45f), new Vector3(0.06f, 0.46f, 0.2f), 0.01f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Ball(paint, new Vector3(e * 0.45f, 0.29f, -0.35f), new Vector3(0.38f, 0.28f, 1.3f), null, 0.6f, 8, 5);
                sk.Box(paint, new Vector3(e * 0.74f, 0.2f, 1.72f), new Vector3(0.03f, 0.2f, 0.36f), 0.008f);
                sk.Box(paint, new Vector3(e * 0.6f, 0.72f, -1.5f), new Vector3(0.03f, 0.42f, 0.42f), 0.008f);
                Tyre(sk, skin, new Vector3(e * 0.55f, 0.3f, 1.05f), 0.3f, 0.28f);
                Tyre(sk, skin, new Vector3(e * 0.52f, 0.33f, -1.05f), 0.33f, 0.34f);
            }
            sk.Finish("TrackCar", true);
        }

        /// <summary>The safety car: a silver saloon with a stripe in the dimension's colour and an amber light bar.</summary>
        static void SculptSafetyCar(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "SafetyCar");
            sk.Ball(skin.racePost, new Vector3(0f, 0.62f, 0f), new Vector3(1.8f, 0.78f, 4.4f), null, 0.45f, 10, 6);
            sk.Ball(skin.raceGlass, new Vector3(0f, 1.05f, -0.2f), new Vector3(1.55f, 0.72f, 2.3f), null, 0.55f, 10, 5);
            sk.Box(skin.raceOrange, new Vector3(0f, 1.46f, -0.2f), new Vector3(1f, 0.1f, 0.25f), 0.03f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.raceBarrier, new Vector3(e * 0.905f, 0.6f, 0f), new Vector3(0.02f, 0.16f, 3.6f), 0.005f);
                Tyre(sk, skin, new Vector3(e * 0.66f, 0.32f, 1.35f), 0.32f, 0.24f);
                Tyre(sk, skin, new Vector3(e * 0.66f, 0.32f, -1.35f), 0.32f, 0.24f);
            }
            sk.Finish("SafetyCar", true);
        }

        /// <summary>A car in the car park: a rounded body in its paint, a glass cabin, wheels.</summary>
        static void SculptParkedCar(Transform root, Skin skin, Material paint)
        {
            var sk = Sculpt.Begin(root, "ParkedCar");
            sk.Ball(paint, new Vector3(0f, 0.56f, 0f), new Vector3(1.75f, 0.72f, 4.1f), null, 0.45f, 8, 5);
            sk.Ball(skin.raceGlass, new Vector3(0f, 1f, -0.15f), new Vector3(1.5f, 0.62f, 2.1f), null, 0.5f, 8, 4);
            foreach (float z in new[] { -1.25f, 1.25f })
                sk.Cyl(skin.raceTyre, new Vector3(-0.9f, 0.3f, z), new Vector3(0.9f, 0.3f, z), 0.3f, 0.3f, 8);
            sk.Finish("ParkedCar", false);
        }

        /// <summary>A truck standing by: 0 a yellow tow truck with a crane arm, 1 a white ambulance with a red cross, 2 a red fire tender with a ladder.</summary>
        static void SculptServiceTruck(Transform root, Skin skin, int kind)
        {
            var sk = Sculpt.Begin(root, "ServiceTruck" + kind);
            Material paint = kind == 0 ? skin.raceYellow : kind == 1 ? skin.raceTent : skin.raceRed;
            sk.Box(skin.raceTyre, new Vector3(0f, 0.62f, 0f), new Vector3(2f, 0.3f, 6.2f), 0.03f);
            sk.Ball(paint, new Vector3(0f, 1.55f, 2.2f), new Vector3(2.1f, 1.8f, 1.9f), null, 0.5f, 8, 6);                                         // the cab
            sk.Box(skin.raceGlass, new Vector3(0f, 1.85f, 3.05f), new Vector3(1.8f, 0.7f, 0.2f), 0.04f, Quaternion.Euler(-12f, 0f, 0f));
            foreach (float e in new[] { -1f, 1f })
            foreach (float z in new[] { 2.1f, -1.9f })
                Tyre(sk, skin, new Vector3(e * 0.78f, 0.46f, z), 0.46f, 0.3f);
            if (kind == 0)
            {
                sk.Box(skin.raceTyre, new Vector3(0f, 0.86f, -1.2f), new Vector3(2.1f, 0.14f, 3.8f), 0.02f);                                      // the flatbed
                sk.Cyl(paint, new Vector3(0f, 0.9f, 0.6f), new Vector3(0f, 2.9f, -2.6f), 0.12f, 0.09f, 6);                                        // the crane arm, its hook
                sk.Cyl(skin.racePost, new Vector3(0f, 2.9f, -2.6f), new Vector3(0f, 1.9f, -2.6f), 0.02f, 0.02f, 4);
                sk.Box(skin.raceOrange, new Vector3(0f, 2.52f, 2.2f), new Vector3(0.9f, 0.14f, 0.26f), 0.04f);
            }
            else if (kind == 1)
            {
                sk.Box(paint, new Vector3(0f, 1.75f, -1.05f), new Vector3(2.15f, 2.1f, 4.1f), 0.08f);
                foreach (float e in new[] { -1f, 1f })
                {
                    sk.Box(skin.raceRed, new Vector3(e * 1.085f, 1.8f, -1.05f), new Vector3(0.02f, 0.9f, 0.3f), 0.004f);
                    sk.Box(skin.raceRed, new Vector3(e * 1.085f, 1.8f, -1.05f), new Vector3(0.02f, 0.3f, 0.9f), 0.004f);
                    sk.Box(skin.raceOrange, new Vector3(e * 1.085f, 1.1f, -1.05f), new Vector3(0.02f, 0.18f, 4f), 0.004f);
                }
                sk.Box(skin.raceBlue, new Vector3(0f, 2.52f, 2.2f), new Vector3(0.9f, 0.14f, 0.26f), 0.04f);
            }
            else
            {
                sk.Box(paint, new Vector3(0f, 1.5f, -1.05f), new Vector3(2.15f, 1.6f, 4.1f), 0.08f);
                sk.Box(skin.racePost, new Vector3(0f, 1.5f, -1.05f), new Vector3(2.18f, 0.5f, 3.2f), 0.02f);                                      // the lockers' shutters
                foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.racePost, new Vector3(e * 0.3f, 2.42f, 2.7f), new Vector3(e * 0.3f, 2.6f, -3.1f), 0.04f, 0.04f, 4);
                for (int k = 0; k < 9; k++) sk.Cyl(skin.racePost, new Vector3(-0.3f, 2.43f + k * 0.02f, 2.4f - k * 0.66f), new Vector3(0.3f, 2.43f + k * 0.02f, 2.4f - k * 0.66f), 0.025f, 0.025f, 4);
                sk.Box(skin.raceBlue, new Vector3(0f, 2.52f, 2.2f), new Vector3(0.9f, 0.14f, 0.26f), 0.04f);
            }
            sk.Finish("ServiceTruck", true);
        }

        /// <summary>A team transporter (its cab toward +Z): a cab in the team's paint pulling a long white trailer with the same paint in a stripe down its side.</summary>
        static void SculptTransporter(Transform root, Skin skin, Material paint)
        {
            var sk = Sculpt.Begin(root, "Transporter");
            sk.Ball(paint, new Vector3(0f, 1.9f, 6.6f), new Vector3(2.5f, 2.9f, 2.4f), null, 0.5f, 8, 6);
            sk.Box(skin.raceGlass, new Vector3(0f, 2.5f, 7.7f), new Vector3(2.2f, 0.9f, 0.2f), 0.04f, Quaternion.Euler(-8f, 0f, 0f));
            sk.Box(skin.raceRoof, new Vector3(0f, 2.45f, -1.2f), new Vector3(2.6f, 3.3f, 12.6f), 0.08f);
            sk.Box(skin.raceTyre, new Vector3(0f, 0.7f, -0.5f), new Vector3(2.2f, 0.3f, 14f), 0.03f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(paint, new Vector3(e * 1.31f, 2.1f, -1.2f), new Vector3(0.02f, 0.9f, 12.4f), 0.004f);
                foreach (float z in new[] { 6.5f, 3.6f, -5f, -6.3f })
                    Tyre(sk, skin, new Vector3(e * 0.85f, 0.5f, z), 0.5f, 0.34f);
            }
            sk.Finish("Transporter", true);
        }

        /// <summary>A TV truck: a white box truck with a dish turned to the sky on its roof.</summary>
        static void SculptTvTruck(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "TvTruck");
            sk.Ball(skin.raceBlue, new Vector3(0f, 1.5f, 3f), new Vector3(2.2f, 1.9f, 1.8f), null, 0.5f, 8, 6);
            sk.Box(skin.raceTent, new Vector3(0f, 1.95f, -0.6f), new Vector3(2.4f, 2.7f, 5.6f), 0.08f);
            foreach (float e in new[] { -1f, 1f })
            foreach (float z in new[] { 2.9f, -2.2f })
                Tyre(sk, skin, new Vector3(e * 0.85f, 0.46f, z), 0.46f, 0.32f);
            var aim = Quaternion.Euler(-35f, 40f, 0f);
            sk.Cyl(skin.racePost, new Vector3(0f, 3.3f, -1f), new Vector3(0f, 4.2f, -1f), 0.08f, 0.06f, 5);
            sk.Ball(skin.raceTent, new Vector3(0f, 4.3f, -1f) + aim * new Vector3(0f, 0.2f, 0f), new Vector3(2.4f, 0.4f, 2.4f), aim, 1f, 12, 4);
            sk.Finish("TvTruck", true);
        }

        /// <summary>A helicopter on the ground (its nose toward +Z), in the dimension's colour: a glazed nose, a tail boom and fin, two long rotor blades, skids.</summary>
        static void SculptHelicopter(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Helicopter");
            sk.Ball(skin.raceBarrier, new Vector3(0f, 1.5f, 0.2f), new Vector3(1.8f, 1.8f, 3.2f), null, 0.7f, 10, 6);
            sk.Ball(skin.raceGlass, new Vector3(0f, 1.5f, 1.25f), new Vector3(1.55f, 1.4f, 1.5f), null, 0.8f, 10, 6);
            sk.Cyl(skin.raceBarrier, new Vector3(0f, 1.75f, -1.1f), new Vector3(0f, 2.05f, -4.8f), 0.3f, 0.1f, 8);
            sk.Box(skin.raceTent, new Vector3(0f, 2.5f, -4.7f), new Vector3(0.08f, 1.2f, 0.7f), 0.02f, Quaternion.Euler(-20f, 0f, 0f));
            sk.Box(skin.raceTyre, new Vector3(0.12f, 2.1f, -4.8f), new Vector3(0.03f, 1.5f, 0.14f), 0.005f, Quaternion.Euler(30f, 0f, 0f));
            sk.Cyl(skin.racePost, new Vector3(0f, 2.3f, 0f), new Vector3(0f, 2.8f, 0f), 0.09f, 0.07f, 6);
            sk.Box(skin.raceTyre, new Vector3(0f, 2.82f, 0f), new Vector3(8f, 0.04f, 0.28f), 0.01f, Quaternion.Euler(0f, 25f, 0f));
            sk.Box(skin.raceTyre, new Vector3(0f, 2.82f, 0f), new Vector3(8f, 0.04f, 0.28f), 0.01f, Quaternion.Euler(0f, 115f, 0f));
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Cyl(skin.racePost, new Vector3(e * 0.85f, 0.1f, -1.3f), new Vector3(e * 0.85f, 0.1f, 1.6f), 0.05f, 0.05f, 5);
                foreach (float z in new[] { -0.7f, 0.9f }) sk.Cyl(skin.racePost, new Vector3(e * 0.6f, 0.8f, z), new Vector3(e * 0.85f, 0.1f, z), 0.035f, 0.035f, 4);
            }
            sk.Finish("Helicopter", true);
        }

        // ---------------- Trackside ----------------

        /// <summary>A stack of four tyres, the top two painted.</summary>
        static void SculptTyreStack(Transform root, Skin skin, Material paint)
        {
            var sk = Sculpt.Begin(root, "TyreStack");
            for (int k = 0; k < 4; k++)
                sk.Torus(k >= 2 ? paint : skin.raceTyre, new Vector3(0f, 0.14f + k * 0.27f, 0f), 0.3f, 0.14f, null, 10, 5);
            sk.Finish("TyreStack", true);
        }

        /// <summary>A team's gazebo in the pit lane: four poles under a peaked canopy in the team's paint with a silver valance.</summary>
        static void SculptGazebo(Transform root, Skin skin, Material paint)
        {
            var sk = Sculpt.Begin(root, "PitGazebo");
            foreach (float e in new[] { -1f, 1f })
            foreach (float f in new[] { -1f, 1f })
                sk.Cyl(skin.racePost, new Vector3(e * 1.7f, 0f, f * 2.1f), new Vector3(e * 1.7f, 2.5f, f * 2.1f), 0.045f, 0.045f, 5);
            sk.Sweep(paint, new[] { new Vector3(0f, 2.5f, 0f), new Vector3(0f, 3.4f, 0f) }, new[] { Ke(0f, 1.95f, 2.35f, 7f), Ke(1f, 0.12f, 0.14f, 7f) }, 8, Cap.Flat, Cap.Flat, 2f, false, default, Vector3.right);
            sk.Box(skin.racePost, new Vector3(0f, 2.42f, 0f), new Vector3(3.9f, 0.2f, 4.7f), 0.03f);
            sk.Finish("PitGazebo", true);
        }

        /// <summary>The podium (facing +Z): three steps with a gilt trophy on each, before a backdrop in the dimension's colour under a chequered band.</summary>
        static void SculptPodium(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Podium");
            var steps = new[] { (x: 0f, h: 0.9f, face: skin.vampGilt), (x: -1.25f, h: 0.6f, face: skin.racePost), (x: 1.25f, h: 0.4f, face: skin.westWood) };
            foreach (var s in steps)
            {
                sk.Box(skin.raceTent, new Vector3(s.x, s.h / 2f, 0f), new Vector3(1.22f, s.h, 1.1f), 0.02f);
                sk.Box(s.face, new Vector3(s.x, s.h / 2f, 0.56f), new Vector3(0.7f, s.h * 0.6f, 0.03f), 0.01f);
                // A trophy: a cup on a stem.
                var foot = new Vector3(s.x, s.h, 0f);
                sk.Cyl(skin.vampGilt, foot, foot + Vector3.up * 0.22f, 0.1f, 0.03f, 6);
                sk.Ball(skin.vampGilt, foot + Vector3.up * 0.42f, new Vector3(0.3f, 0.42f, 0.3f), null, 1f, 8, 5, -90f, 30f);
            }
            sk.Box(skin.raceBarrier, new Vector3(0f, 1.9f, -0.9f), new Vector3(5.4f, 3.2f, 0.12f), 0.02f);
            for (int col = 0; col < 18; col++)
            for (int row = 0; row < 2; row++)
                sk.Box((col + row) % 2 == 0 ? skin.raceTyre : skin.raceTent, new Vector3((col - 8.5f) * 0.3f, 3.05f + row * 0.3f, -0.83f), new Vector3(0.3f, 0.3f, 0.03f), 0.002f);
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.racePost, new Vector3(e * 2.8f, 0f, -0.9f), new Vector3(e * 2.8f, 3.7f, -0.9f), 0.06f, 0.06f, 5);
            sk.Finish("Podium", true);
        }

        /// <summary>A marshal's post (facing +Z): an orange booth under a white roof with an open window, yellow, green and red flags reaching out from it, an extinguisher beside it.</summary>
        static void SculptMarshalPost(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "MarshalPost");
            sk.Box(skin.raceOrange, new Vector3(0f, 1.05f, 0f), new Vector3(1.6f, 2.1f, 1.4f), 0.03f);
            sk.Box(skin.raceGlass, new Vector3(0f, 1.45f, 0.7f), new Vector3(1.1f, 0.7f, 0.05f), 0.01f);
            sk.Box(skin.raceTent, new Vector3(0f, 2.16f, 0.1f), new Vector3(2f, 0.1f, 1.9f), 0.02f);
            var flags = new[] { skin.raceYellow, skin.raceHill, skin.raceRed };
            for (int k = 0; k < 3; k++)
            {
                var foot = new Vector3((k - 1) * 0.55f, 2.2f, 0.85f);
                var tip = foot + new Vector3((k - 1) * 0.3f, 1.1f, 0.5f);
                sk.Cyl(skin.racePost, foot, tip, 0.02f, 0.02f, 4);
                sk.Box(flags[k], tip + new Vector3(0.3f, -0.22f, 0f), new Vector3(0.6f, 0.42f, 0.02f), 0.004f, Quaternion.Euler(0f, k * 12f - 10f, 0f));
            }
            sk.Cyl(skin.raceRed, new Vector3(1.05f, 0f, 0.3f), new Vector3(1.05f, 0.55f, 0.3f), 0.1f, 0.1f, 6);
            sk.Finish("MarshalPost", true);
        }

        /// <summary>A TV camera tower: a scaffold with a railed platform, the camera on its tripod under an umbrella in the dimension's colour.</summary>
        static void SculptCameraTower(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CameraTower");
            for (int c = 0; c < 4; c++)
            {
                var q = Quaternion.Euler(0f, c * 90f, 0f);
                sk.Cyl(skin.racePost, q * new Vector3(0.85f, 0f, 0.85f), q * new Vector3(0.85f, 5.4f, 0.85f), 0.04f, 0.04f, 4);
                sk.Cyl(skin.racePost, q * new Vector3(-0.85f, 0.1f, 0.85f), q * new Vector3(0.85f, 2.2f, 0.85f), 0.025f, 0.025f, 4);
                sk.Cyl(skin.racePost, q * new Vector3(0.85f, 2.2f, 0.85f), q * new Vector3(-0.85f, 4.3f, 0.85f), 0.025f, 0.025f, 4);
                sk.Cyl(skin.racePost, q * new Vector3(-0.85f, 5.4f, 0.85f), q * new Vector3(0.85f, 5.4f, 0.85f), 0.03f, 0.03f, 4);
            }
            sk.Box(skin.raceStand, new Vector3(0f, 4.4f, 0f), new Vector3(1.9f, 0.08f, 1.9f), 0.01f);
            for (int k = 0; k < 3; k++) sk.Cyl(skin.raceTyre, new Vector3(0f, 5.5f, 0.3f), new Vector3(Mathf.Cos(k * 2.1f) * 0.35f, 4.44f, 0.3f + Mathf.Sin(k * 2.1f) * 0.35f), 0.02f, 0.02f, 4);
            sk.Box(skin.raceTyre, new Vector3(0f, 5.62f, 0.4f), new Vector3(0.3f, 0.28f, 0.7f), 0.03f);
            sk.Cyl(skin.raceTyre, new Vector3(0f, 5.62f, 0.75f), new Vector3(0f, 5.6f, 1.1f), 0.1f, 0.13f, 8);
            sk.Cyl(skin.racePost, new Vector3(-0.5f, 4.44f, -0.3f), new Vector3(-0.5f, 6.9f, -0.3f), 0.02f, 0.02f, 4);
            sk.Ball(skin.raceBarrier, new Vector3(-0.5f, 6.8f, -0.3f), new Vector3(2.4f, 0.8f, 2.4f), null, 1f, 10, 4, 0f, 90f);
            sk.Finish("CameraTower", true);
        }

        /// <summary>A great flag in the dimension's colour on a ten metre pole, caught mid-ripple (flying toward +X).</summary>
        static void SculptFlagPole(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "RaceFlag");
            sk.Cyl(skin.racePost, Vector3.zero, new Vector3(0f, 10f, 0f), 0.09f, 0.06f, 6);
            sk.Ball(skin.vampGilt, new Vector3(0f, 10.1f, 0f), Vector3.one * 0.24f, null, 1f, 6, 4);
            sk.Grid(skin.raceBarrier, 10, 2, (s, t) => new Vector3(0.08f + s * 3.6f, 9.8f - t * 2.2f - s * s * 0.25f, Mathf.Sin(s * 7.5f + t * 0.8f) * 0.22f * s), false, true);
            sk.Finish("RaceFlag", false);
        }

        /// <summary>A big screen on two legs (facing +Z), showing the dimension's colour.</summary>
        static void SculptJumbotron(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Jumbotron");
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.racePost, new Vector3(e * 3.6f, 0f, -0.2f), new Vector3(e * 3.6f, 7.2f, -0.2f), 0.22f, 0.18f, 8);
            sk.Box(skin.raceTyre, new Vector3(0f, 10f, 0f), new Vector3(10.6f, 6.1f, 0.5f), 0.05f);
            sk.Box(skin.spaceScreen, new Vector3(0f, 10f, 0.26f), new Vector3(10f, 5.5f, 0.05f), 0.01f);
            sk.Box(skin.raceBarrier, new Vector3(0f, 6.6f, 0.05f), new Vector3(10.6f, 0.7f, 0.4f), 0.03f);
            sk.Finish("Jumbotron", false);
        }

        // ---------------- The paddock and the fair ----------------

        /// <summary>A hospitality marquee, eight metres by six: white walls with windows, a peaked roof, a pennant in the dimension's colour.</summary>
        static void SculptMarquee(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Marquee");
            sk.Box(skin.raceTent, new Vector3(0f, 1.25f, 0f), new Vector3(8f, 2.5f, 6f), 0.04f);
            sk.Sweep(skin.raceTent, new[] { new Vector3(0f, 2.5f, 0f), new Vector3(0f, 4.8f, 0f) }, new[] { Ke(0f, 4.3f, 3.3f, 7f), Ke(1f, 0.15f, 0.12f, 7f) }, 8, Cap.Flat, Cap.Flat, 3f, false, default, Vector3.right);
            for (int k = -1; k <= 1; k++) sk.Box(skin.raceGlass, new Vector3(k * 2.4f, 1.4f, 3.01f), new Vector3(1.5f, 1.2f, 0.04f), 0.01f);
            sk.Cyl(skin.racePost, new Vector3(0f, 4.7f, 0f), new Vector3(0f, 6f, 0f), 0.03f, 0.03f, 4);
            sk.Box(skin.raceBarrier, new Vector3(0.45f, 5.75f, 0f), new Vector3(0.9f, 0.45f, 0.02f), 0.004f);
            sk.Finish("Marquee", true);
        }

        /// <summary>A food stall (its counter toward +Z): a counter and a back wall under a striped awning in its own paint and white.</summary>
        static void SculptFoodStall(Transform root, Skin skin, Material paint)
        {
            var sk = Sculpt.Begin(root, "FoodStall");
            sk.Box(skin.raceRoof, new Vector3(0f, 0.5f, 0.8f), new Vector3(3.2f, 1f, 0.5f), 0.02f);
            sk.Box(paint, new Vector3(0f, 0.5f, 1.06f), new Vector3(3.2f, 0.6f, 0.03f), 0.01f);
            sk.Box(skin.raceRoof, new Vector3(0f, 1.3f, -0.9f), new Vector3(3.2f, 2.6f, 0.1f), 0.02f);
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.racePost, new Vector3(e * 1.55f, 0f, 1f), new Vector3(e * 1.55f, 2.2f, 1f), 0.04f, 0.04f, 4);
            var slope = Quaternion.Euler(14f, 0f, 0f);
            for (int k = 0; k < 6; k++)
                sk.Box(k % 2 == 0 ? paint : skin.raceRoof, new Vector3((k - 2.5f) * 0.58f, 2.42f, 0.1f), new Vector3(0.58f, 0.05f, 2.5f), 0.004f, slope);
            sk.Finish("FoodStall", true);
        }

        /// <summary>The ring road: a band of asphalt round the venue between two white lines and two low steel barriers.</summary>
        static void SculptRingRoad(Transform root, Skin skin, float radius, string key)
        {
            var sk = Sculpt.Begin(root, key);
            System.Func<float, float, Vector3> Band(float r0, float r1, float y0, float y1) => (s, t) =>
            {
                float a = s * Mathf.PI * 2f, r = Mathf.Lerp(r0, r1, t);
                return new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(y0, y1, t), Mathf.Sin(a) * r);
            };
            sk.Grid(skin.raceAsphalt, 96, 1, Band(radius - 3.6f, radius + 3.6f, 0.02f, 0.02f), true, true);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Grid(skin.raceLight, 96, 1, Band(radius + e * 3.2f - 0.1f, radius + e * 3.2f + 0.1f, 0.03f, 0.03f), true, true);
                sk.Grid(skin.racePost, 96, 1, Band(radius + e * 4f, radius + e * 4f, 0.25f, 0.75f), true, true);
            }
            sk.Finish("RingRoad", false);
        }

        /// <summary>The Ferris wheel's frame: two pairs of white legs up to the axle, a platform, a ticket booth.</summary>
        static void SculptFerrisFrame(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "FerrisFrame");
            foreach (float f in new[] { -1f, 1f })
            foreach (float e in new[] { -1f, 1f })
                sk.Cyl(skin.raceTent, new Vector3(e * 7.5f, 0f, f * 2.3f), new Vector3(0f, FerrisHub, f * 1.6f), 0.26f, 0.2f, 8);
            sk.Cyl(skin.racePost, new Vector3(0f, FerrisHub, -1.8f), new Vector3(0f, FerrisHub, 1.8f), 0.3f, 0.3f, 8);
            sk.Box(skin.raceStand, new Vector3(0f, 0.2f, 0f), new Vector3(17f, 0.4f, 6f), 0.05f);
            sk.Box(skin.raceRed, new Vector3(6.4f, 1.6f, -3.6f), new Vector3(2f, 2.4f, 2f), 0.04f);
            sk.Sweep(skin.raceYellow, new[] { new Vector3(6.4f, 2.8f, -3.6f), new Vector3(6.4f, 3.7f, -3.6f) }, new[] { Ke(0f, 1.4f, 1.4f, 7f), Ke(1f, 0.1f, 0.1f, 7f) }, 8, Cap.Flat, Cap.Flat, 2f, false, default, Vector3.right);
            sk.Finish("FerrisFrame", true);
        }

        /// <summary>The Ferris wheel (turning about its own Z): two white rims on spokes, a dozen gondolas between them in bright paints.</summary>
        static void SculptFerrisWheel(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "FerrisWheel");
            var flat = Quaternion.Euler(90f, 0f, 0f);
            var paints = new[] { skin.raceBarrier, skin.raceYellow, skin.raceRed, skin.raceBlue };
            const float r = 12.5f;
            foreach (float f in new[] { -1f, 1f })
            {
                sk.Torus(skin.raceTent, new Vector3(0f, 0f, f * 1f), r, 0.14f, flat, 36, 5);
                sk.Torus(skin.raceTent, new Vector3(0f, 0f, f * 1f), r * 0.55f, 0.08f, flat, 24, 4);
                for (int k = 0; k < 12; k++)
                {
                    var d = Quaternion.Euler(0f, 0f, k * 30f) * Vector3.up;
                    sk.Cyl(skin.raceTent, new Vector3(0f, 0f, f * 1f) + d * 0.5f, new Vector3(0f, 0f, f * 1f) + d * r, 0.05f, 0.05f, 4);
                }
            }
            for (int k = 0; k < 12; k++)
            {
                var d = Quaternion.Euler(0f, 0f, k * 30f + 15f) * Vector3.up;
                sk.Cyl(skin.racePost, d * r + Vector3.back * 1f, d * r + Vector3.forward * 1f, 0.05f, 0.05f, 4);
                sk.Ball(paints[k % 4], d * r, new Vector3(1.7f, 1.7f, 1.5f), null, 0.7f, 8, 5);
            }
            sk.Cyl(skin.raceBarrier, new Vector3(0f, 0f, -1.3f), new Vector3(0f, 0f, 1.3f), 0.75f, 0.75f, 10, 0.1f);
            sk.Finish("FerrisWheel", true);
        }

        /// <summary>The carousel (turning about its own Y): a red deck, a yellow drum, eight gilt poles with painted horses rising and falling on them, a canopy in the dimension's colour.</summary>
        static void SculptCarousel(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Carousel");
            var paints = new[] { skin.raceTent, skin.raceBlue, skin.raceYellow, skin.raceOrange };
            sk.Cyl(skin.raceRed, new Vector3(0f, 0.25f, 0f), new Vector3(0f, 0.5f, 0f), 4.3f, 4.3f, 18);
            sk.Cyl(skin.raceYellow, new Vector3(0f, 0.5f, 0f), new Vector3(0f, 3.7f, 0f), 0.9f, 0.9f, 10);
            sk.Sweep(skin.raceBarrier, new[] { new Vector3(0f, 3.6f, 0f), new Vector3(0f, 5.5f, 0f) }, new[] { Kr(0f, 4.7f), Kr(1f, 0.15f) }, 18, Cap.Flat, Cap.Flat, 3f, false);
            sk.Torus(skin.raceTent, new Vector3(0f, 3.6f, 0f), 4.7f, 0.18f, null, 24, 5);
            sk.Ball(skin.vampGilt, new Vector3(0f, 5.65f, 0f), Vector3.one * 0.4f, null, 1f, 6, 4);
            for (int k = 0; k < 8; k++)
            {
                var d = Radial(k * Mathf.PI / 4f); var along = Vector3.Cross(Vector3.up, d);
                var at = d * 3.3f + Vector3.up * (1.25f + (k % 2) * 0.4f);
                sk.Cyl(skin.vampGilt, d * 3.3f + Vector3.up * 0.5f, d * 3.3f + Vector3.up * 3.6f, 0.035f, 0.035f, 4);
                sk.Ball(paints[k % 4], at, new Vector3(0.36f, 0.46f, 1.05f), Quaternion.LookRotation(along), 1f, 8, 5);
                sk.Ball(paints[k % 4], at + along * 0.52f + Vector3.up * 0.36f, new Vector3(0.2f, 0.26f, 0.44f), Quaternion.LookRotation(along + Vector3.down * 0.7f), 1f, 6, 4);
            }
            sk.Finish("Carousel", true);
        }

        /// <summary>The big top: a round red tent, ten metres to its peak, with white ribs down its roof and a pennant in the dimension's colour.</summary>
        static void SculptBigTop(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "BigTop");
            sk.Sweep(skin.raceRed, new[] { Vector3.zero, new Vector3(0f, 10f, 0f) }, new[] { Kr(0f, 9f), Kr(0.3f, 9.05f), Kr(0.31f, 9.4f), Kr(0.75f, 3f), Kr(1f, 0.3f) }, 20, Cap.Flat, Cap.Flat, 1.2f, false);
            for (int k = 0; k < 10; k++)
            {
                var d = Radial(k * Mathf.PI / 5f);
                sk.Cyl(skin.raceTent, d * 9.45f + Vector3.up * 3.12f, d * 3.05f + Vector3.up * 7.55f, 0.16f, 0.12f, 4);
                sk.Cyl(skin.raceTent, d * 3.05f + Vector3.up * 7.55f, d * 0.35f + Vector3.up * 10.03f, 0.12f, 0.08f, 4);
                sk.Box(skin.raceTent, d * 9.08f + Vector3.up * 1.5f, new Vector3(0.9f, 3f, 0.06f), 0.01f, Quaternion.LookRotation(d));
            }
            sk.Box(skin.raceTyre, new Vector3(0f, 1.3f, 9.02f), new Vector3(2.2f, 2.6f, 0.2f), 0.02f);
            sk.Cyl(skin.racePost, new Vector3(0f, 10f, 0f), new Vector3(0f, 12.2f, 0f), 0.04f, 0.04f, 4);
            sk.Box(skin.raceBarrier, new Vector3(0.7f, 11.8f, 0f), new Vector3(1.4f, 0.7f, 0.02f), 0.004f);
            sk.Finish("BigTop", true);
        }

        /// <summary>A helter-skelter: a white tower tapering to a red cap, a yellow slide winding down round it.</summary>
        static void SculptHelter(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HelterSkelter");
            sk.Sweep(skin.raceTent, new[] { Vector3.zero, new Vector3(0f, 11f, 0f) }, new[] { Kr(0f, 2.3f), Kr(1f, 1.4f) }, 14, Cap.Flat, Cap.Flat, 4f, false);
            var slide = new List<Vector3>();
            for (int i = 0; i <= 44; i++)
            {
                float u = i / 44f, a = i * 0.5f;
                slide.Add(Radial(a) * (Mathf.Lerp(1.5f, 2.35f, u) + 0.4f) + Vector3.up * Mathf.Lerp(9.8f, 0.5f, u));
            }
            sk.Sweep(skin.raceYellow, slide, new[] { Ke(0f, 0.42f, 0.14f), Ke(1f, 0.5f, 0.14f) }, 6, Cap.Flat, Cap.Flat, 0.6f, true, default, Vector3.up);
            sk.Cyl(skin.raceRed, new Vector3(0f, 11f, 0f), new Vector3(0f, 13.6f, 0f), 1.75f, 0.03f, 12);
            sk.Cyl(skin.racePost, new Vector3(0f, 13.5f, 0f), new Vector3(0f, 15f, 0f), 0.03f, 0.03f, 4);
            sk.Box(skin.raceBarrier, new Vector3(0.5f, 14.7f, 0f), new Vector3(1f, 0.5f, 0.02f), 0.004f);
            sk.Finish("HelterSkelter", true);
        }

        /// <summary>A round-headed tree: a trunk under three mounds of leaves.</summary>
        static void SculptRaceTree(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "RaceTree" + variant);
            float h = 2.4f + variant * 0.8f;
            sk.Cyl(skin.fairyBark, new Vector3(0f, -0.1f, 0f), new Vector3(0.1f, h + 1f, 0f), 0.3f, 0.2f, 6);
            sk.Ball(skin.fairyHedge, new Vector3(0f, h + 2f, 0f), new Vector3(4.6f, 3.6f - variant * 0.3f, 4.4f), null, 1f, 10, 6);
            sk.Ball(skin.fairyNeedles, new Vector3(1.2f, h + 1.2f, 0.6f), new Vector3(3f, 2.4f, 3f), null, 1f, 8, 5);
            sk.Ball(skin.fairyHedge, new Vector3(-1.1f, h + 1.4f, -0.7f), new Vector3(3.2f, 2.6f, 3f), null, 1f, 8, 5);
            sk.Finish("RaceTree", false);
        }

        // ---------------- In the sky ----------------

        /// <summary>A hot-air balloon (its basket at the origin): a great teardrop in one paint with a broad band of another, a wicker basket on four ropes, the burner alight.</summary>
        static void SculptBalloon(Transform root, Skin skin, Material paint, Material band)
        {
            var sk = Sculpt.Begin(root, "HotAirBalloon");
            // (An upside-down teardrop: a cone swelling from the mouth to its widest, then a true dome over the top.)
            sk.Sweep(paint, new[] { new Vector3(0f, 2.6f, 0f), new Vector3(0f, 13.19f, 0f) }, new[]
            {
                Kr(0f, 0.7f), Kr(0.15f, 1.9f), Kr(0.3f, 3.2f), Kr(0.44f, 4.2f, band), Kr(0.557f, 4.7f), Kr(0.745f, 4.26f, paint), Kr(0.871f, 3.32f), Kr(0.949f, 2.21f), Kr(0.988f, 1.14f), Kr(1f, 0.33f),
            }, 16, Cap.Flat, Cap.Flat, 0.8f, true);
            sk.Box(skin.westWood, new Vector3(0f, 0.45f, 0f), new Vector3(1.1f, 0.9f, 1.1f), 0.06f, null, 2, 1f);
            foreach (float e in new[] { -1f, 1f })
            foreach (float f in new[] { -1f, 1f })
                sk.Cyl(skin.racePost, new Vector3(e * 0.5f, 0.9f, f * 0.5f), new Vector3(e * 0.48f, 2.65f, f * 0.48f), 0.015f, 0.015f, 4);
            sk.Cyl(skin.racePost, new Vector3(0f, 1.7f, 0f), new Vector3(0f, 1.95f, 0f), 0.14f, 0.1f, 6);
            sk.Ball(skin.hauntFlame, new Vector3(0f, 2.25f, 0f), new Vector3(0.3f, 0.7f, 0.3f), null, 1f, 6, 4);
            sk.Finish("HotAirBalloon", false);
        }

        /// <summary>A blimp (its nose toward +Z), twenty-six metres long: a white hull with a band, tail fins and gondola in the dimension's colour.</summary>
        static void SculptBlimp(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Blimp");
            sk.Sweep(skin.raceTent, new[] { new Vector3(0f, 0f, -13f), new Vector3(0f, 0f, 13f) }, new[] { Kr(0f, 0.5f), Kr(0.12f, 2.9f), Kr(0.4f, 3.9f), Kr(0.75f, 3.2f), Kr(1f, 0.45f) }, 14, Cap.Round, Cap.Round, 2f, true);
            sk.Sweep(skin.raceBarrier, new[] { new Vector3(0f, 0f, -2.1f), new Vector3(0f, 0f, 3.1f) }, new[] { Kr(0f, 4.02f), Kr(1f, 3.8f) }, 14, Cap.Flat, Cap.Flat, 3f, true);
            sk.Ball(skin.raceBarrier, new Vector3(0f, -3.9f, 1f), new Vector3(1.4f, 1.3f, 4.4f), null, 0.6f, 8, 5);
            sk.Box(skin.raceGlass, new Vector3(0f, -3.8f, 2.6f), new Vector3(1.42f, 0.5f, 1.2f), 0.05f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.raceBarrier, new Vector3(0f, e * 2.9f, -10.6f), new Vector3(0.14f, 2.8f, 3.2f), 0.04f);
                sk.Box(skin.raceBarrier, new Vector3(e * 2.9f, 0f, -10.6f), new Vector3(2.8f, 0.14f, 3.2f), 0.04f);
                sk.Cyl(skin.racePost, new Vector3(e * 1.3f, -3.7f, -1.3f), new Vector3(e * 1.3f, -3.7f, -0.3f), 0.3f, 0.3f, 8);
            }
            sk.Finish("Blimp", false);
        }

        /// <summary>A little yellow aeroplane (its nose toward +Z) towing a long banner in the dimension's colour.</summary>
        static void SculptBannerPlane(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "BannerPlane");
            sk.Sweep(skin.raceYellow, new[] { new Vector3(0f, 0f, -2.6f), new Vector3(0f, 0f, 2.6f) }, new[] { Kr(0f, 0.12f), Kr(0.3f, 0.5f), Kr(0.7f, 0.55f), Kr(1f, 0.22f) }, 8, Cap.Round, Cap.Round, 0.8f, true);
            sk.Box(skin.raceYellow, new Vector3(0f, 0.5f, 0.5f), new Vector3(8.4f, 0.1f, 1.3f), 0.04f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.raceBarrier, new Vector3(e * 3.8f, 0.51f, 0.5f), new Vector3(0.9f, 0.11f, 1.32f), 0.04f);
            sk.Box(skin.raceYellow, new Vector3(0f, 0.2f, -2.3f), new Vector3(2.8f, 0.08f, 0.8f), 0.03f);
            sk.Box(skin.raceBarrier, new Vector3(0f, 0.65f, -2.4f), new Vector3(0.08f, 1f, 0.9f), 0.03f);
            sk.Cyl(skin.raceGlass, new Vector3(0f, 0f, 2.62f), new Vector3(0f, 0f, 2.66f), 0.95f, 0.95f, 12);
            sk.Ball(skin.raceGlass, new Vector3(0f, 0.42f, 0.5f), new Vector3(0.7f, 0.5f, 1.3f), null, 1f, 8, 4);
            sk.Cyl(skin.raceTyre, new Vector3(0f, 0f, -2.6f), new Vector3(0f, -0.6f, -9f), 0.02f, 0.02f, 3);
            sk.Grid(skin.raceBarrier, 18, 2, (s, t) => new Vector3(Mathf.Sin(s * 11f) * 0.3f * s, -0.6f + (0.5f - t) * 2.6f + Mathf.Sin(s * 9f) * 0.12f, -9f - s * 14f), false, true);
            sk.Finish("BannerPlane", false);
        }

        /// <summary>A white cloud: a row of soft mounds, flat underneath.</summary>
        static void SculptCloud(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "Cloud" + variant);
            var puffs = variant == 0
                ? new[] { (0f, 0f, 0f, 16f), (9f, -0.6f, 2f, 12f), (-9f, -0.8f, -1f, 11f), (4f, 2.4f, -2f, 10f), (-16f, -1.4f, 1f, 7f) }
                : new[] { (0f, 0f, 0f, 13f), (8f, 0.6f, -1f, 15f), (17f, -1f, 1f, 9f), (-8f, -1f, 2f, 9f) };
            foreach (var (x, y, z, s) in puffs)
                sk.Ball(skin.raceTent, new Vector3(x, y + s * 0.2f, z), new Vector3(s, s * 0.55f, s * 0.8f), null, 1f, 10, 6);
            sk.Finish("Cloud", false);
        }
    }
}
