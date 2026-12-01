using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The Vampiric castle's estate.
    //
    // The halls stand in a courtyard inside a proper curtain wall: buttressed stretches under
    // battlements with torches burning along the inside, a round tower with a slate spire and
    // lit windows at each corner, and a twin-towered gatehouse with its portcullis half raised,
    // banners in the dimension's colour, braziers and a drawbridge. In the yard: fountains
    // running red, gargoyles crouched on plinths with eyes aglow, clawing trees with crows and
    // lanterns, iron lamp posts, rose bushes, coffins stacked by the wall, and a black hearse
    // carriage whose two black horses graze beside it.
    //
    // Beyond the wall the flagstones give way to moor. A road runs from the gate between lamp
    // posts down to a village of steep-roofed houses with candlelit windows and a church. On the
    // far side the great keep stands on a walled terrace crowning a crag (towers, spires, a
    // hall, a gatehouse, lit windows, a rose window in the dimension's colour), joined by a level
    // bridge on pointed arches to a gate tower astride the curtain wall, with bats wheeling
    // round its spire.
    // Dark pines and dead trees stand all about, wolves howl from the rocks, eyes watch from
    // between the trunks, embers drift, and behind it all are jagged snow-capped peaks under a
    // huge bright moon (its own shader: see Moon.shader).
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): everything fixed is sculpted and combined once
    // per maze size and shared by every dimension; the horses, bats and embers are each
    // dimension's own.
    public static partial class MazeGeometry
    {
        // The gate is in the middle of the -Z wall; the village lies down the road from it. The keep stands under the moon.
        static readonly Vector3 VampMoonAt = new Vector3(160f, 120f, 300f);
        static Vector3 VampMoonDir => new Vector3(VampMoonAt.x, 0f, VampMoonAt.z).normalized;
        /// <summary>How far beyond the curtain wall the keep stands, along the line from the maze to the moon: the length of its bridge.</summary>
        const float VampKeepOut = 30f;
        /// <summary>Where that line crosses the curtain wall: the gate tower the bridge lands on.</summary>
        static Vector3 VampGateTowerAt(MazeLayout maze) => VampMoonDir * (PerimeterRing(maze) / VampMoonDir.z);
        static Vector3 VampKeepAt(MazeLayout maze) => VampGateTowerAt(maze) + VampMoonDir * VampKeepOut;
        const float VampCragHeight = 13f;
        /// <summary>Where the hearse stands in the yard, and the patch beside it where its horses graze.</summary>
        static Vector3 VampCarriageAt(MazeLayout maze) => new Vector3(10f, 0f, -(PerimeterRing(maze) - 4.6f));
        static Vector3 VampHorsesAt(MazeLayout maze) => new Vector3(16.6f, 0f, -(PerimeterRing(maze) - 4.8f));

        /// <summary>The castle's estate (shared), the hearse's horses, the bats round the keep and the drifting embers (this dimension's own).</summary>
        public static void AddVampiricOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "VampiricEstate";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildVampEstate(temp, maze, skin));
                float ring = PerimeterRing(maze), reach = ViewReach(maze);
                var rng = new System.Random(maze.size * 19 + 9);
                float R() => (float)rng.NextDouble();

                // Embers rising round the gate's braziers and the village, and a few red sparks adrift over the moor.
                if (cache.motes == null)
                {
                    var at = new List<Vector3>();
                    for (int k = 0; k < 70; k++) at.Add(new Vector3((k % 2 * 2 - 1) * 3.4f + (R() - 0.5f) * 1.6f, 1.2f + R() * 4f, -(ring + 4.5f) + (R() - 0.5f) * 1.6f));
                    for (int k = 0; k < 60; k++) at.Add(new Vector3((R() - 0.5f) * 16f, 1.5f + R() * 6f, -(ring + 20f + R() * 40f)));
                    int count = CountFor(ring + 4f, reach + 10f, 0.25f, 60, 700);
                    for (int k = 0; k < count; k++)
                        at.Add(Radial(R() * Mathf.PI * 2f) * Mathf.Lerp(ring * 1.42f + 3f, reach + 10f, Mathf.Sqrt(R())) + Vector3.up * (0.5f + R() * R() * 5f));
                    cache.motes = MoteField(at, 37, 0.05f, 0.16f, 0.4f, 1.6f);
                }
                AddMotes(parent, "Embers", cache.motes, skin.vampBatEye, 0.45f, layer);

                var life = new GameObject("EstateLife") { layer = layer }.transform;
                life.SetParent(parent, false);

                // The hearse's two black horses, loose beside it.
                var horses = new HorseGrazer[2];
                for (int k = 0; k < 2; k++)
                {
                    var horse = new GameObject("HearseHorse").transform;
                    horse.SetParent(life, false);
                    horse.localScale = Vector3.one * (0.95f + k * 0.05f);
                    var h = Creatures.BuildHorse(horse, skin.vampBat, skin.vampBatWing, layer, 0, false);
                    h.centre = VampHorsesAt(maze); h.frame = Quaternion.identity; h.half = new Vector2(2.3f, 1.2f);
                    h.walkSpeed = 0.7f;
                    h.Place(new Vector2(k == 0 ? -1.2f : 1.3f, k == 0 ? 0.4f : -0.4f), k == 0 ? 100f : 250f);
                    horses[k] = h;
                }
                foreach (var h in horses) h.herd = horses;

                // Bats wheeling round the keep's spire.
                var colony = new GameObject("KeepBats") { layer = layer }.transform;
                colony.SetParent(life, false);
                colony.localPosition = VampKeepAt(maze) + Vector3.up * (VampCragHeight + 27f);
                for (int k = 0; k < 7; k++)
                {
                    var bat = new GameObject("Bat").transform;
                    bat.SetParent(colony, false);
                    bat.localScale = Vector3.one * (0.9f + R() * 0.6f);
                    var fly = bat.gameObject.AddComponent<BatFlyer>();
                    fly.radius = 7f + R() * 9f;
                    fly.height = 2f + R() * 16f;
                    fly.speed = 0.35f + R() * 0.3f;
                    fly.phase = R() * Mathf.PI * 2f;
                    fly.direction = k % 2 == 0 ? 1f : -1f;
                    fly.beats = 2.7f + R() * 0.9f;
                    fly.swoop = 2.5f;
                    Creatures.BuildBat(bat, skin.vampBat, skin.vampBatWing, skin.vampBatEye, layer);
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildVampEstate(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(1897);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, ring = PerimeterRing(maze), reach = ViewReach(maze);
            Material flame = skin.hauntFlame;

            // ---- The curtain wall, its corner towers and the gatehouse ----
            var wall = Frozen("VampWall", r => SculptVampWall(r, skin));
            var torch = Frozen("VampTorch", r => SculptVampTorch(r, skin));
            float length = ring * 2f;
            int sections = 2 * Mathf.Max(2, Mathf.RoundToInt(length / 12f));
            float width = length / sections;
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward; var side = rot * Vector3.right;
                for (int i = 0; i < sections; i++)
                {
                    bool gate = s == 2 && (i == sections / 2 - 1 || i == sections / 2);
                    if (gate) continue;
                    float x = -length / 2f + (i + 0.5f) * width;
                    PlaceShape(wall, parent, outward * (ring + (s % 2) * 0.0015f) + side * x + Vector3.up * ((s % 2) * 0.0015f), rot, new Vector3(width / 6f, 1f, 1f), true);   // (a hair apart where two sides cross at a corner: no flicker)
                    if (i % 2 == 0) PlaceShape(torch, parent, outward * (ring - 0.62f) + side * x + Vector3.up * 3.3f, rot * Quaternion.Euler(0f, 180f, 0f), Vector3.one);
                }
            }
            var gateRot = Quaternion.Euler(0f, 180f, 0f);
            PlaceShape(Frozen("VampGatehouse", r => SculptVampGatehouse(r, skin)), parent, new Vector3(0f, 0f, -ring), gateRot, new Vector3(width / 6f, 1f, 1f), true);
            var tower = Frozen("VampTower", r => SculptVampTower(r, skin));
            for (int s = 0; s < 4; s++)
            {
                var corner = new Vector3(s < 2 ? ring : -ring, 0f, s % 2 == 0 ? ring : -ring);
                PlaceShape(tower, parent, corner, Quaternion.LookRotation(-corner.normalized), Vector3.one, true);
            }

            // ---- The yard: between the halls and the wall ----
            var yard = new Spacing();
            float inner = half + 3f, outer = ring - 2.2f;
            // (The gateway, the hearse and its horses' patch are kept clear.)
            ReserveBar(yard, new Vector3(0f, 0f, -ring), new Vector3(0f, 0f, -(half + 2f)), 2.6f);
            var carriageAt = VampCarriageAt(maze); var horsesAt = VampHorsesAt(maze);
            yard.Add(VampGateTowerAt(maze), 5f);   // (the gate tower stands astride the wall, its foot in the yard)
            ReserveBar(yard, carriageAt + Vector3.left * 3.2f, carriageAt + Vector3.right * 2.2f, 2f);
            ReserveBar(yard, horsesAt + Vector3.left * 2.6f, horsesAt + Vector3.right * 2.6f, 2.2f);
            PlaceShape(Frozen("VampCarriage", r => SculptVampCarriage(r, skin)), parent, carriageAt, Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
            Prop("HayPile", parent, LabBall, horsesAt + new Vector3(0.3f, 0.08f, 1.5f), Quaternion.identity, new Vector3(1.2f, 0.4f, 0.9f), skin.westTumble, false);
            var coffins = Frozen("VampCoffins", r => SculptVampCoffins(r, skin));
            PlaceShape(coffins, parent, new Vector3(-9.5f, 0f, -(ring - 1.5f)), Quaternion.identity, Vector3.one, true);
            yard.Add(new Vector3(-9.5f, 0f, -(ring - 2.2f)), 2.2f);
            // A fountain running red in the middle of the east and west yards.
            var fountain = Frozen("VampFountain", r => SculptVampFountain(r, skin));
            foreach (float e in new[] { -1f, 1f })
            {
                var p = new Vector3(e * (inner + outer) / 2f, 0f, 0f);
                PlaceShape(fountain, parent, p, Quaternion.identity, Vector3.one * Mathf.Min(1f, (outer - inner) / 7f), true);
                yard.Add(p, 2.8f);
            }
            var gargoyle = Frozen("VampGargoyle", r => SculptVampGargoyle(r, skin));
            int statues = CountForYard(inner, outer, 0.05f, 4);
            for (int k = 0; k < statues; k++)
                if (yard.InYard(rng, inner, outer, 0.9f, out var p, gap: 0.8f))
                    PlaceShape(gargoyle, parent, p, Quaternion.LookRotation(-new Vector3(p.x, 0f, p.z)), Vector3.one, true);
            var yardTrees = new[]
            {
                Frozen("VampTree", r => SculptBareTree(r, "VampTreeCrow", skin.vampWood, skin.vampBat, null, null, 3, 5.2f)),
                Frozen("VampTree", r => SculptBareTree(r, "VampTreeLantern", skin.vampWood, null, skin.vampIron, flame, 4, 6.2f)),
            };
            int trees = CountForYard(inner, outer, 0.05f, 4);
            for (int k = 0; k < trees; k++)
                if (yard.InYard(rng, inner + 1f, outer, 1.7f, out var p, gap: 0.6f))
                    PlaceShape(yardTrees[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.9f + R() * 0.25f));
            var lamp = Frozen("VampLamp", r => SculptVampLamp(r, skin));
            int lamps = CountForYard(inner, outer, 0.14f, 8);
            for (int k = 0; k < lamps; k++)
                if (yard.InYard(rng, inner - 1f, outer, 0.4f, out var p, gap: 2f))
                    PlaceShape(lamp, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one);
            // Rose bushes: dark tangles dotted with blood-red roses.
            int roses = CountForYard(inner, outer, 0.14f, 10);
            for (int k = 0; k < roses; k++)
            {
                float r = 0.6f + R() * 0.6f;
                if (!yard.InYard(rng, inner - 1f, outer, r, out var p, gap: 0.4f)) continue;
                Prop("RoseBush", parent, LabBall, p + Vector3.up * (r * 0.35f), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(r * 2f, r * 1.3f, r * 1.8f), skin.vampPine, false);
                int blooms = 4 + k % 3;
                for (int b = 0; b < blooms; b++)
                {
                    float a = (b / (float)blooms + R() * 0.15f) * Mathf.PI * 2f;
                    Prop("Rose", parent, LabBallLow, p + new Vector3(Mathf.Cos(a) * r * 0.6f, r * (0.7f + R() * 0.3f), Mathf.Sin(a) * r * 0.55f), Quaternion.identity, Vector3.one * 0.22f, skin.vampVelvet, false);
                }
            }

            // ---- Beyond the wall ----
            // The moor: laid over the flagstones everywhere outside the wall but the road from the gate.
            const float far = 280f, road = 2.6f;
            float edge = ring + 0.7f;
            void Moor(float x0, float x1, float z0, float z1) =>
                Prop("Moor", parent, PrimitiveType.Cube, new Vector3((x0 + x1) / 2f, -0.02f, (z0 + z1) / 2f), Quaternion.identity, new Vector3(x1 - x0, 0.1f, z1 - z0), skin.vampMoor, false);
            Moor(-far, far, edge, far);
            Moor(edge, far, -edge, edge);
            Moor(-far, -edge, -edge, edge);
            Moor(road, far, -far, -edge);
            Moor(-far, -road, -far, -edge);

            var space = new Spacing();
            ReserveBar(space, new Vector3(0f, 0f, -ring), new Vector3(0f, 0f, -(ring + 60f)), 3.4f);
            Reserve(space, new Vector3(0f, 0f, -(ring + 4.5f)), 5.5f);

            // The road to the village: lamp posts either side, a wayside cross at its start.
            var cross = Frozen("VampCross", r => SculptVampCross(r, skin));
            PlaceShape(cross, parent, new Vector3(-4.6f, 0f, -(ring + 9f)), Quaternion.Euler(0f, 20f, 3f), Vector3.one);
            for (int k = 0; k < 6; k++)
                PlaceShape(lamp, parent, new Vector3(k % 2 == 0 ? 3.5f : -3.5f, 0f, -(ring + 13f + k * 8f)), Quaternion.Euler(0f, k % 2 == 0 ? 180f : 0f, 0f), Vector3.one);
            // The village: houses facing each other across the road, the church at its end.
            var houses = new[] { Frozen("VampHouse", r => SculptVampHouse(r, skin, 0)), Frozen("VampHouse", r => SculptVampHouse(r, skin, 1)) };
            for (int k = 0; k < 10; k++)
            {
                float e = k % 2 == 0 ? -1f : 1f;
                var p = new Vector3(e * (6.6f + (k % 3) * 0.7f), 0f, -(ring + 20f + (k / 2) * 8.2f + (k % 2) * 2.5f));
                PlaceShape(houses[(k + k / 2) % 2], parent, p, Quaternion.Euler(0f, e * -90f + (R() - 0.5f) * 16f, 0f), Vector3.one * (0.9f + R() * 0.2f), true);
                Reserve(space, p, 4.6f);
            }
            var churchAt = new Vector3(0f, 0f, -(ring + 68f));
            PlaceShape(Frozen("VampChurch", r => SculptVampChurch(r, skin)), parent, churchAt, Quaternion.identity, Vector3.one, true);
            Reserve(space, churchAt + Vector3.back * 4f, 10f);

            // The keep on its crag, under the moon.
            var keepAt = VampKeepAt(maze);
            PlaceShape(Frozen("VampKeep", r => SculptVampKeep(r, skin)), parent, keepAt, Quaternion.LookRotation(-VampMoonDir), Vector3.one);
            Reserve(space, keepAt, 25f);
            ReserveBar(space, keepAt, VampGateTowerAt(maze), 4f);
            Reserve(space, VampGateTowerAt(maze), 5f);

            // Wolves howling from the rocks; standing crosses; then the forest: dark pines and dead trees, boulders between.
            var wolf = Frozen("VampWolf", r => SculptVampWolf(r, skin));
            for (int k = 0; k < 7; k++)
                if (space.OnRing(rng, ring + 6f, reach, 1.8f, out var p, angle: (k + R() * 0.7f) / 7f * Mathf.PI * 2f, gap: 1.2f, square: ring + 4f))
                    PlaceShape(wolf, parent, p, Quaternion.LookRotation(new Vector3(VampMoonAt.x - p.x, 0f, VampMoonAt.z - p.z)) * Quaternion.Euler(0f, (R() - 0.5f) * 50f, 0f), Vector3.one * (0.9f + R() * 0.3f));
            int crosses = CountFor(ring + 5f, reach, 0.025f, 4);
            for (int k = 0; k < crosses; k++)
                if (space.OnRing(rng, ring + 5f, reach, 1f, out var p, gap: 1f, square: ring + 3f))
                    PlaceShape(cross, parent, p, Quaternion.Euler((R() - 0.5f) * 10f, R() * 360f, (R() - 0.5f) * 12f), Vector3.one * (0.8f + R() * 0.5f));
            var pines = new[] { Frozen("VampPine", r => SculptVampPine(r, skin, 0)), Frozen("VampPine", r => SculptVampPine(r, skin, 1)) };
            int pineCount = CountFor(ring + 5f, reach + 26f, 0.5f, 60, 700);
            for (int k = 0; k < pineCount; k++)
            {
                float s = 0.8f + R() * 0.75f;
                if (!space.OnRing(rng, ring + 5f, reach + 26f, 2f * s, out var p, angle: (k + R() * 0.8f) / pineCount * Mathf.PI * 2f, gap: 0.3f, square: ring + 4f)) continue;
                PlaceShape(pines[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.9f + R() * 0.35f), s));
            }
            var dead = new[]
            {
                Frozen("VampTree", r => SculptBareTree(r, "VampTreeBare", skin.vampWood, null, null, null, 5, 7f)),
                Frozen("VampTree", r => SculptBareTree(r, "VampTreeCrowTall", skin.vampWood, skin.vampBat, null, null, 6, 8.5f)),
            };
            int deadCount = CountFor(ring + 5f, reach + 10f, 0.16f, 16);
            for (int k = 0; k < deadCount; k++)
                if (space.OnRing(rng, ring + 5f, reach + 10f, 2f, out var p, gap: 0.4f, square: ring + 4f))
                    PlaceShape(dead[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.85f + R() * 0.4f));
            int boulders = CountFor(ring + 4f, reach + 10f, 0.14f, 14);
            for (int k = 0; k < boulders; k++)
            {
                float s = 0.6f + R() * 1.3f;
                if (space.OnRing(rng, ring + 4f, reach + 10f, s, out var p, gap: 0.4f, square: ring + 3f))
                    Prop("Boulder", parent, LabBall, p + Vector3.up * (s * 0.2f), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s * 1.7f, s, s * 1.3f), skin.vampWall, false);
            }
            // Eyes in the dark between the trees: pairs of red points, watching the castle.
            for (int k = 0; k < 30; k++)
            {
                var p = Radial(R() * Mathf.PI * 2f) * Mathf.Lerp(ring * 1.42f + 6f, reach + 12f, R());
                if (!space.IsClear(p, 0.4f, 0.2f)) continue;
                var across = Vector3.Cross(Vector3.up, p.normalized);
                float y = 0.55f + R() * 0.3f;
                foreach (float e in new[] { -1f, 1f })
                    Prop("Eye", parent, LabBallLow, p + across * (e * 0.09f) + Vector3.up * y, Quaternion.identity, Vector3.one * 0.075f, skin.vampBatEye, false);
            }

            // ---- The horizon: foothills, jagged peaks with snow on them, and the moon ----
            for (int k = 0; k < 12; k++)
            {
                var p = Radial((k + R() * 0.7f) / 12f * Mathf.PI * 2f) * (reach + 34f + R() * 16f);
                if (!space.IsClear(p, 16f, 0f)) continue;
                Prop("Foothill", parent, LabBall, p + Vector3.down * 1f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(34f + R() * 22f, 9f + R() * 9f, 28f + R() * 18f), skin.vampMountain, false);
            }
            var peaks = new[] { Frozen("VampPeak", r => SculptVampPeak(r, skin, 0)), Frozen("VampPeak", r => SculptVampPeak(r, skin, 1)), Frozen("VampPeak", r => SculptVampPeak(r, skin, 2)) };
            for (int k = 0; k < 26; k++)
            {
                float angle = (k + R() * 0.6f) / 26f * Mathf.PI * 2f, dist = half * 1.45f + 78f + R() * 40f;
                float height = 28f + R() * 38f, radius = 16f + R() * 13f;
                PlaceShape(peaks[k % 3], parent, Radial(angle) * dist + Vector3.down * 2f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(radius * 2f, height, radius * 1.7f));
            }
            Prop("Moon", parent, PrimitiveType.Sphere, VampMoonAt, Quaternion.Euler(0f, 200f, 20f), Vector3.one * 64f, skin.vampMoon, false);
            Prop("MoonHalo", parent, PrimitiveType.Sphere, VampMoonAt, Quaternion.identity, Vector3.one * 150f, skin.vampMoonHalo, false);
        }

        // ---------------- The wall ----------------

        /// <summary>A round tower in the castle's stone standing at "foot": flared at the base, corbelled out at the top under battlements, with (roofHeight above 0) a slate spire and gilt finial.</summary>
        static void VampRoundTower(Sculpt sk, Skin skin, Vector3 foot, float r, float h, float roofHeight, int merlons)
        {
            sk.Sweep(skin.vampOuter, new[] { foot, foot + Vector3.up * h }, new[] { Kr(0f, r * 1.16f), Kr(0.07f, r), Kr(0.84f, r * 0.97f), Kr(0.88f, r * 1.15f), Kr(1f, r * 1.15f) },
                16, Cap.Flat, Cap.Flat, 2f, false, new Vector2(4f, 0.25f));
            for (int m = 0; m < merlons; m++)
            {
                var d = Radial(m * Mathf.PI * 2f / merlons);
                sk.Box(skin.vampOuter, foot + d * (r * 1.06f) + Vector3.up * (h + 0.4f), new Vector3(0.7f, 0.85f, 0.45f), 0.02f, Quaternion.LookRotation(d));
            }
            if (roofHeight <= 0f) return;
            var eave = foot + Vector3.up * (h + 0.1f); var tip = eave + Vector3.up * roofHeight;
            sk.Cyl(skin.vampIron, eave, tip, r * (merlons > 0 ? 0.92f : 1.22f), 0.04f, 14);
            sk.Cyl(skin.vampGilt, tip + Vector3.down * 0.2f, tip + Vector3.up * 0.8f, 0.045f, 0.02f, 4);
            sk.Ball(skin.vampGilt, tip + Vector3.up * 0.85f, Vector3.one * 0.22f, null, 1f, 6, 4);
        }

        /// <summary>A candlelit lancet window set in a wall facing "out".</summary>
        static void VampWindow(Sculpt sk, Skin skin, Vector3 c, Vector3 outN, float w = 0.5f, float h = 1.4f)
        {
            var q = Quaternion.LookRotation(outN);
            sk.Box(skin.hauntFlame, c, new Vector3(w, h, 0.14f), 0.02f, q);
            sk.Ball(skin.hauntFlame, c + Vector3.up * (h * 0.5f), new Vector3(w, w * 1.2f, 0.14f), q, 1f, 8, 4);   // its pointed head
        }

        /// <summary>A six metre stretch of curtain wall (along X, its outside toward +Z): weathered blocks on a plinth, a walkway overhanging under battlements, a buttress, an arrow slit.</summary>
        static void SculptVampWall(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampWall");
            const float H = 7f;
            sk.Box(skin.vampOuter, new Vector3(0f, H / 2f - 0.2f, 0f), new Vector3(6f, H, 1.2f), 0.02f, null, 2, 0.25f);
            sk.Box(skin.vampWall, new Vector3(0f, 0.35f, 0f), new Vector3(6f, 0.9f, 1.5f), 0.04f, null, 2, 0.3f);
            sk.Box(skin.vampWall, new Vector3(0f, H - 0.4f, 0f), new Vector3(6f, 0.3f, 1.55f), 0.03f);
            for (int m = 0; m < 4; m++) sk.Box(skin.vampOuter, new Vector3((m - 1.5f) * 1.5f, H + 0.25f, 0.42f), new Vector3(0.85f, 0.95f, 0.36f), 0.02f);
            sk.Box(skin.vampOuter, new Vector3(-2.55f, 2.3f, 0.9f), new Vector3(0.9f, 5.2f, 0.9f), 0.04f, Quaternion.Euler(-7f, 0f, 0f), 2, 0.25f);
            sk.Box(skin.vampWall, new Vector3(-2.55f, 5f, 0.72f), new Vector3(1.05f, 0.25f, 0.7f), 0.03f, Quaternion.Euler(-30f, 0f, 0f));
            sk.Box(skin.vampIron, new Vector3(1.1f, 3.6f, 0f), new Vector3(0.13f, 1.2f, 1.23f), 0.01f);
            sk.Finish("VampWall", true);
        }

        /// <summary>A torch in an iron bracket (reaching out along +Z from the wall it is fixed to).</summary>
        static void SculptVampTorch(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampTorch");
            sk.Cyl(skin.vampIron, Vector3.zero, new Vector3(0f, 0.12f, 0.42f), 0.03f, 0.03f, 4);
            sk.Cyl(skin.vampWood, new Vector3(0f, -0.1f, 0.42f), new Vector3(0f, 0.5f, 0.46f), 0.045f, 0.07f, 6);
            sk.Ball(skin.hauntFlame, new Vector3(0f, 0.72f, 0.47f), new Vector3(0.22f, 0.46f, 0.22f), null, 1f, 6, 4);
            sk.Finish("VampTorch", false);
        }

        /// <summary>A corner tower: twelve metres of round tower under battlements and a slate spire, candlelit windows winding up it, a pennant in the dimension's colour.</summary>
        static void SculptVampTower(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampTower");
            VampRoundTower(sk, skin, Vector3.zero, 2.7f, 12f, 6.5f, 10);
            for (int k = 0; k < 5; k++)
            {
                var d = Radial(k * 1.9f + 0.4f);
                VampWindow(sk, skin, d * 2.66f + Vector3.up * (4.2f + k * 1.5f), d);
            }
            var tip = new Vector3(0f, 19.4f, 0f);
            sk.Cyl(skin.vampIron, tip, tip + Vector3.up * 1.8f, 0.03f, 0.03f, 4);
            sk.Box(skin.vampRug, tip + new Vector3(0.85f, 1.4f, 0f), new Vector3(1.6f, 0.7f, 0.04f), 0.01f, Quaternion.Euler(0f, 0f, -6f));
            sk.Finish("VampTower", true);
        }

        /// <summary>
        /// The gatehouse (twelve metres wide along X, its outside toward +Z): two round towers with
        /// spires, the gate between them under battlements with its portcullis half raised, a lit
        /// window over the arch, long banners in the dimension's colour, a drawbridge on chains and
        /// a brazier burning either side of it.
        /// </summary>
        static void SculptVampGatehouse(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampGatehouse");
            foreach (float e in new[] { -1f, 1f })
            {
                VampRoundTower(sk, skin, new Vector3(e * 4.1f, 0f, 0f), 2.3f, 11f, 5.5f, 8);
                VampWindow(sk, skin, new Vector3(e * 4.1f, 7.6f, 2.27f), Vector3.forward);
                VampWindow(sk, skin, new Vector3(e * 4.1f, 6f, -2.27f), Vector3.back);
                sk.Box(skin.vampOuter, new Vector3(e * 1.75f, 2.6f, 0f), new Vector3(0.9f, 5.2f, 2f), 0.03f, null, 2, 0.25f);                    // the gate's piers
                sk.Cyl(skin.vampGilt, new Vector3(e * 4.1f - 0.6f, 9.3f, 2.4f), new Vector3(e * 4.1f + 0.6f, 9.3f, 2.4f), 0.035f, 0.035f, 5);     // a banner on its rod
                sk.Box(skin.vampRug, new Vector3(e * 4.1f, 6.9f, 2.42f), new Vector3(1f, 4.7f, 0.05f), 0.01f);
                sk.Cyl(skin.vampIron, new Vector3(e * 1.3f, 5.6f, 1.05f), new Vector3(e * 1.3f, 0.2f, 5.6f), 0.03f, 0.03f, 4);                    // a drawbridge chain
                // A brazier: an iron bowl on three legs, heaped with fire.
                var b = new Vector3(e * 3.4f, 0f, 4.6f);
                for (int k = 0; k < 3; k++) sk.Cyl(skin.vampIron, b + Radial(k * 2.1f) * 0.45f, b + Vector3.up * 1.05f, 0.03f, 0.03f, 4);
                sk.Ball(skin.vampIron, b + Vector3.up * 1.2f, new Vector3(0.95f, 0.5f, 0.95f), null, 1f, 10, 4, -90f, 10f);
                sk.Ball(skin.hauntFlame, b + Vector3.up * 1.45f, new Vector3(0.7f, 0.9f, 0.7f), null, 1f, 8, 5);
                sk.Cyl(skin.hauntFlame, b + Vector3.up * 1.6f, b + new Vector3(0.05f, 2.5f, 0f), 0.24f, 0.01f, 6);
            }
            sk.Box(skin.vampOuter, new Vector3(0f, 7f, 0f), new Vector3(4.4f, 3.6f, 2f), 0.03f, null, 2, 0.25f);                                  // over the arch
            sk.Box(skin.vampWall, new Vector3(0f, 8.9f, 0f), new Vector3(4.6f, 0.3f, 2.3f), 0.03f);
            for (int m = -1; m <= 1; m++) sk.Box(skin.vampOuter, new Vector3(m * 1.4f, 9.5f, 0.9f), new Vector3(0.8f, 0.9f, 0.4f), 0.02f);
            VampWindow(sk, skin, new Vector3(0f, 7.1f, 1.01f), Vector3.forward, 0.6f, 1.3f);
            // The portcullis, half raised.
            for (int k = -3; k <= 3; k++) sk.Cyl(skin.vampIron, new Vector3(k * 0.36f, 2.9f, 0.3f), new Vector3(k * 0.36f, 5.3f, 0.3f), 0.04f, 0.04f, 4);
            foreach (float y in new[] { 3.3f, 4.2f, 5f }) sk.Cyl(skin.vampIron, new Vector3(-1.25f, y, 0.3f), new Vector3(1.25f, y, 0.3f), 0.035f, 0.035f, 4);
            sk.Box(skin.vampWood, new Vector3(0f, 0.09f, 3.4f), new Vector3(2.9f, 0.16f, 4.8f), 0.02f, null, 2, 0.5f);                            // the drawbridge
            sk.Finish("VampGatehouse", true);
        }

        // ---------------- The yard ----------------

        /// <summary>A fountain running red: a round stone basin, a column, an upper bowl spilling four thin streams, a bat-winged finial.</summary>
        static void SculptVampFountain(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampFountain");
            sk.Cyl(skin.vampWall, Vector3.zero, new Vector3(0f, 0.62f, 0f), 2.3f, 2.2f, 16, 0.06f);
            sk.Ball(skin.vampVelvet, new Vector3(0f, 0.6f, 0f), new Vector3(4f, 0.12f, 4f), null, 1f, 16, 3);
            sk.Sweep(skin.vampWall, new[] { new Vector3(0f, 0.5f, 0f), new Vector3(0f, 2.9f, 0f) }, new[] { Kr(0f, 0.5f), Kr(0.15f, 0.26f), Kr(0.5f, 0.3f), Kr(0.56f, 1.1f), Kr(0.62f, 1.15f), Kr(0.66f, 0.3f), Kr(1f, 0.16f) },
                12, Cap.Flat, Cap.Flat, 0.2f, true);
            sk.Ball(skin.vampVelvet, new Vector3(0f, 2f, 0f), new Vector3(2.1f, 0.1f, 2.1f), null, 1f, 12, 3);
            for (int k = 0; k < 4; k++)
            {
                var d = Radial(k * Mathf.PI / 2f + 0.4f);
                sk.Cyl(skin.vampVelvet, d * 1.08f + Vector3.up * 1.98f, d * 1.25f + Vector3.up * 0.6f, 0.035f, 0.05f, 4);
            }
            sk.Ball(skin.vampIron, new Vector3(0f, 3.05f, 0f), new Vector3(0.3f, 0.4f, 0.3f), null, 1f, 6, 4);
            foreach (float e in new[] { -1f, 1f })
                sk.Box(skin.vampIron, new Vector3(e * 0.34f, 3.2f, 0f), new Vector3(0.6f, 0.4f, 0.03f), 0.01f, Quaternion.Euler(0f, 0f, e * 28f));
            sk.Finish("VampFountain", true);
        }

        /// <summary>A gargoyle crouched on a plinth (facing +Z): hunched back, horned head thrust forward, wings half open, a curling tail; its eyes glow.</summary>
        static void SculptVampGargoyle(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampGargoyle");
            Material stone = skin.vampWall;
            sk.Box(stone, new Vector3(0f, 0.65f, 0f), new Vector3(1.1f, 1.3f, 1.1f), 0.04f, null, 2, 0.5f);
            sk.Box(stone, new Vector3(0f, 1.36f, 0f), new Vector3(1.3f, 0.14f, 1.3f), 0.03f);
            sk.Ball(stone, new Vector3(0f, 1.78f, -0.12f), new Vector3(0.72f, 0.66f, 0.82f), null, 1f, 10, 6);                                    // haunches
            sk.Ball(stone, new Vector3(0f, 2.1f, 0.2f), new Vector3(0.58f, 0.62f, 0.56f), Quaternion.Euler(30f, 0f, 0f), 1f, 10, 6);              // chest
            sk.Ball(stone, new Vector3(0f, 2.38f, 0.5f), new Vector3(0.36f, 0.34f, 0.42f), null, 1f, 8, 5);                                       // head
            sk.Ball(stone, new Vector3(0f, 2.3f, 0.72f), new Vector3(0.2f, 0.17f, 0.26f), null, 1f, 6, 4);                                        // snout
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Ball(skin.vampBatEye, new Vector3(e * 0.09f, 2.43f, 0.67f), Vector3.one * 0.06f, null, 1f, 5, 3);
                sk.Sweep(stone, new[] { new Vector3(e * 0.12f, 2.5f, 0.42f), new Vector3(e * 0.22f, 2.72f, 0.3f), new Vector3(e * 0.2f, 2.86f, 0.1f) }, new[] { Kr(0f, 0.06f), Kr(1f, 0.012f) }, 5, Cap.Flat, Cap.Round, 0.12f, true);   // a horn
                sk.Cyl(stone, new Vector3(e * 0.2f, 2.05f, 0.4f), new Vector3(e * 0.26f, 1.45f, 0.5f), 0.09f, 0.07f, 6);                          // a foreleg
                sk.Ball(stone, new Vector3(e * 0.36f, 1.62f, -0.05f), new Vector3(0.3f, 0.5f, 0.5f), null, 1f, 8, 5);                             // a folded hind leg
                // A wing: an arm reaching up and back, the skin stretched below it.
                var wing = Quaternion.Euler(-14f, e * 32f, e * -16f);
                sk.Cyl(stone, new Vector3(e * 0.22f, 2.2f, -0.05f), new Vector3(e * 0.22f, 2.2f, -0.05f) + wing * new Vector3(e * 0.25f, 1.05f, -0.5f), 0.05f, 0.025f, 5);
                sk.Box(stone, new Vector3(e * 0.22f, 2.2f, -0.05f) + wing * new Vector3(e * 0.16f, 0.5f, -0.5f), new Vector3(0.05f, 1f, 0.8f), 0.02f, wing * Quaternion.Euler(-22f, 0f, e * -12f));
            }
            sk.Sweep(stone, new[] { new Vector3(0f, 1.6f, -0.5f), new Vector3(0.35f, 1.5f, -0.75f), new Vector3(0.62f, 1.55f, -0.45f), new Vector3(0.6f, 1.8f, -0.3f) }, new[] { Kr(0f, 0.1f), Kr(1f, 0.025f) }, 6, Cap.Flat, Cap.Round, 0.15f, true);
            sk.Finish("VampGargoyle", true);
        }

        /// <summary>An iron lamp post: a fluted post on a foot, a scroll arm, a candle lantern hanging from it.</summary>
        static void SculptVampLamp(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampLamp");
            sk.Cyl(skin.vampIron, Vector3.zero, new Vector3(0f, 0.3f, 0f), 0.24f, 0.12f, 8);
            sk.Cyl(skin.vampIron, new Vector3(0f, 0.3f, 0f), new Vector3(0f, 3.5f, 0f), 0.065f, 0.05f, 6);
            sk.Sweep(skin.vampIron, Sculpt.Curve(4, new Vector3(0f, 3.3f, 0f), new Vector3(0.1f, 3.75f, 0f), new Vector3(0.5f, 3.85f, 0f), new Vector3(0.72f, 3.6f, 0f)), new[] { Kr(0f, 0.035f), Kr(1f, 0.02f) }, 5, Cap.Flat, Cap.Round, 0.15f, true);
            sk.Cyl(skin.vampIron, new Vector3(0.72f, 3.6f, 0f), new Vector3(0.72f, 3.42f, 0f), 0.012f, 0.012f, 4);
            Lantern(sk, new Vector3(0.72f, 3.1f, 0f), 1.1f, skin.vampIron, skin.hauntFlame);
            sk.Finish("VampLamp", false);
        }

        /// <summary>A wheel standing in the Y-Z plane at c (its axle along X): a rim, a hub, eight spokes.</summary>
        static void SpokedWheel(Sculpt sk, Vector3 c, float radius, Material rim, Material hub)
        {
            sk.Torus(rim, c, radius, 0.05f, Quaternion.Euler(0f, 0f, 90f), 16, 5);
            sk.Cyl(hub, c + Vector3.left * 0.09f, c + Vector3.right * 0.09f, 0.09f, 0.09f, 6);
            for (int k = 0; k < 8; k++)
            {
                var d = Quaternion.Euler(k * 45f, 0f, 0f) * Vector3.up;
                sk.Cyl(rim, c + d * 0.07f, c + d * radius, 0.026f, 0.026f, 4);
            }
        }

        /// <summary>The hearse (its front toward +Z): a black lacquered coach with velvet-curtained windows in gilt frames, plumes at the corners of its roof, lanterns by the driver's box, its shafts resting on the ground.</summary>
        static void SculptVampCarriage(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampCarriage");
            sk.Ball(skin.vampIron, new Vector3(0f, 1.75f, -0.2f), new Vector3(1.7f, 1.7f, 2.9f), null, 0.5f, 12, 8);
            sk.Box(skin.vampIron, new Vector3(0f, 0.95f, -0.2f), new Vector3(1.5f, 0.2f, 2.9f), 0.04f);
            sk.Box(skin.vampGilt, new Vector3(0f, 2.62f, -0.2f), new Vector3(1.5f, 0.06f, 2.7f), 0.02f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Box(skin.vampGilt, new Vector3(e * 0.84f, 1.95f, -0.2f), new Vector3(0.05f, 0.86f, 1.76f), 0.01f);
                sk.Box(skin.vampVelvet, new Vector3(e * 0.855f, 1.95f, -0.2f), new Vector3(0.05f, 0.74f, 1.64f), 0.01f);
                SpokedWheel(sk, new Vector3(e * 0.95f, 0.72f, -1.05f), 0.72f, skin.vampWood, skin.vampIron);
                SpokedWheel(sk, new Vector3(e * 0.95f, 0.56f, 1.15f), 0.56f, skin.vampWood, skin.vampIron);
                sk.Cyl(skin.vampWood, new Vector3(e * 0.5f, 0.9f, 1.5f), new Vector3(e * 0.55f, 0.12f, 4.3f), 0.04f, 0.035f, 5);                  // a shaft
                Lantern(sk, new Vector3(e * 0.95f, 2.1f, 1.35f), 0.8f, skin.vampIron, skin.hauntFlame);
                foreach (float f in new[] { -1f, 1f })
                {
                    var corner = new Vector3(e * 0.68f, 2.65f, -0.2f + f * 1.25f);
                    sk.Cyl(skin.vampIron, corner, corner + Vector3.up * 0.3f, 0.02f, 0.02f, 4);
                    sk.Ball(skin.vampBatWing, corner + Vector3.up * 0.5f, new Vector3(0.24f, 0.44f, 0.24f), null, 1f, 6, 4);                      // a plume
                }
            }
            sk.Box(skin.vampIron, new Vector3(0f, 1.55f, 1.55f), new Vector3(1.4f, 0.1f, 0.6f), 0.02f);                                           // the driver's box
            sk.Box(skin.vampIron, new Vector3(0f, 1.2f, 1.75f), new Vector3(1.3f, 0.7f, 0.08f), 0.02f, Quaternion.Euler(-18f, 0f, 0f));
            sk.Cyl(skin.vampIron, new Vector3(-0.95f, 0.72f, -1.05f), new Vector3(0.95f, 0.72f, -1.05f), 0.04f, 0.04f, 5);
            sk.Cyl(skin.vampIron, new Vector3(-0.95f, 0.56f, 1.15f), new Vector3(0.95f, 0.56f, 1.15f), 0.04f, 0.04f, 5);
            sk.Finish("VampCarriage", true);
        }

        /// <summary>A coffin lying at c (its head toward its own +Z): broad at the shoulders, a gilt cross on the lid.</summary>
        static void Coffin(Sculpt sk, Skin skin, Vector3 c, Quaternion rot)
        {
            sk.Box(skin.vampWood, c, new Vector3(0.6f, 0.4f, 1.95f), 0.03f, rot, 2, 0.8f);
            sk.Box(skin.vampWood, c + rot * new Vector3(0f, 0f, 0.42f), new Vector3(0.76f, 0.38f, 0.55f), 0.05f, rot, 2, 0.8f);
            sk.Box(skin.vampGilt, c + rot * new Vector3(0f, 0.2f, 0.35f), new Vector3(0.06f, 0.03f, 0.5f), 0.005f, rot);
            sk.Box(skin.vampGilt, c + rot * new Vector3(0f, 0.2f, 0.47f), new Vector3(0.28f, 0.03f, 0.06f), 0.005f, rot);
        }

        /// <summary>Coffins by the wall (which is behind them, toward -Z): two stacked, one leaning up against it, lid toward the yard.</summary>
        static void SculptVampCoffins(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampCoffins");
            Coffin(sk, skin, new Vector3(-0.4f, 0.22f, 0.7f), Quaternion.Euler(0f, 84f, 0f));
            Coffin(sk, skin, new Vector3(-0.3f, 0.62f, 0.75f), Quaternion.Euler(0f, 96f, 0f));
            Coffin(sk, skin, new Vector3(1.5f, 0.95f, 0.45f), Quaternion.Euler(-72f, 0f, 0f));
            sk.Finish("VampCoffins", true);
        }

        // ---------------- Beyond the wall ----------------

        /// <summary>A wayside cross: weathered stone on two steps.</summary>
        static void SculptVampCross(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampCross");
            sk.Box(skin.vampWall, new Vector3(0f, 0.12f, 0f), new Vector3(1.1f, 0.24f, 1.1f), 0.03f);
            sk.Box(skin.vampWall, new Vector3(0f, 0.34f, 0f), new Vector3(0.7f, 0.2f, 0.7f), 0.03f);
            sk.Box(skin.vampWall, new Vector3(0f, 1.3f, 0f), new Vector3(0.22f, 1.8f, 0.18f), 0.03f);
            sk.Box(skin.vampWall, new Vector3(0f, 1.65f, 0f), new Vector3(0.95f, 0.22f, 0.18f), 0.03f);
            sk.Finish("VampCross", false);
        }

        /// <summary>
        /// A village house (its front toward +Z): a stone ground floor, a timbered upper floor
        /// jutting out over it, a steep slate roof and a chimney; candlelight in its windows.
        /// (Variant 1 is taller and narrower, gable to the street.)
        /// </summary>
        static void SculptVampHouse(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "VampHouse" + variant);
            float w = variant == 0 ? 5.4f : 4.2f, d = variant == 0 ? 4.4f : 5.2f, upper = variant == 0 ? 2.2f : 3.4f;
            sk.Box(skin.vampWall, new Vector3(0f, 1.2f, 0f), new Vector3(w, 2.4f, d), 0.03f, null, 2, 0.3f);
            sk.Box(skin.vampWood, new Vector3(0f, 2.4f + upper / 2f, 0.12f), new Vector3(w + 0.3f, upper, d + 0.4f), 0.03f, null, 2, 0.4f);
            float top = 2.4f + upper;
            // A steep slate roof on the jettied upper floor, its timber gables filled in: ridge along the street, or (variant 1) gable to it.
            var eaves = new Vector3(0f, top, 0.12f);
            float rise = variant == 0 ? 3f : 3.3f;
            if (variant == 0) PitchedRoof(sk, skin.vampIron, skin.vampWood, eaves, Quaternion.Euler(0f, 90f, 0f), d + 0.4f, w + 0.3f, rise, 0.35f, 0.14f, 0.4f);
            else
            {
                PitchedRoof(sk, skin.vampIron, skin.vampWood, eaves, Quaternion.identity, w + 0.3f, d + 0.4f, rise, 0.35f, 0.14f, 0.4f);
                VampWindow(sk, skin, new Vector3(0f, top + 0.9f, d / 2f + 0.34f), Vector3.forward, 0.45f, 0.6f);   // the attic's window, in the gable
            }
            sk.Box(skin.vampWall, new Vector3(w * 0.3f, top + 1.6f, -d * 0.2f), new Vector3(0.6f, 3.2f, 0.6f), 0.03f);
            sk.Box(skin.vampWood, new Vector3(-w * 0.2f, 1f, d / 2f + 0.03f), new Vector3(0.9f, 2f, 0.1f), 0.02f, null, 2, 0.9f);
            float front = d / 2f + 0.34f;
            VampWindow(sk, skin, new Vector3(w * 0.22f, 1.35f, d / 2f + 0.02f), Vector3.forward, 0.55f, 0.8f);
            VampWindow(sk, skin, new Vector3(-w * 0.24f, 2.4f + upper * 0.5f, front), Vector3.forward, 0.55f, 0.8f);
            VampWindow(sk, skin, new Vector3(w * 0.24f, 2.4f + upper * 0.5f, front), Vector3.forward, 0.55f, 0.8f);
            VampWindow(sk, skin, new Vector3(w / 2f + 0.17f, 2.4f + upper * 0.5f, 0f), Vector3.right, 0.5f, 0.75f);
            sk.Finish("VampHouse", true);
        }

        /// <summary>The village church (its door toward +Z): a stone nave under a steep roof with candlelit lancets down each side, and a tower before it with a rose window in the dimension's colour, a slate spire and a gilt cross.</summary>
        static void SculptVampChurch(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampChurch");
            sk.Box(skin.vampWall, new Vector3(0f, 3f, -6f), new Vector3(6.4f, 6f, 12f), 0.04f, null, 2, 0.3f);
            PitchedRoof(sk, skin.vampIron, skin.vampWall, new Vector3(0f, 6f, -6f), Quaternion.identity, 6.4f, 12f, 4.4f, 0.4f, 0.16f, 0.3f);
            for (int k = 0; k < 4; k++)
            foreach (float e in new[] { -1f, 1f })
                VampWindow(sk, skin, new Vector3(e * 3.21f, 3.1f, -1.8f - k * 2.8f), Vector3.right * e, 0.55f, 1.8f);
            sk.Box(skin.vampWall, new Vector3(0f, 6.5f, 1.2f), new Vector3(3.6f, 13f, 3.6f), 0.04f, null, 2, 0.3f);
            sk.Box(skin.vampWall, new Vector3(0f, 13.1f, 1.2f), new Vector3(4f, 0.4f, 4f), 0.03f);
            sk.Sweep(skin.vampIron, new[] { new Vector3(0f, 13.2f, 1.2f), new Vector3(0f, 23f, 1.2f) }, new[] { Ke(0f, 2.1f, 2.1f, 6f), Ke(1f, 0.05f, 0.05f, 6f) }, 8, Cap.Flat, Cap.Flat, 5f, false, default, Vector3.right);
            sk.Box(skin.vampGilt, new Vector3(0f, 23.7f, 1.2f), new Vector3(0.1f, 1.5f, 0.1f), 0.01f);
            sk.Box(skin.vampGilt, new Vector3(0f, 24f, 1.2f), new Vector3(0.75f, 0.1f, 0.1f), 0.01f);
            sk.Box(skin.vampWood, new Vector3(0f, 1.4f, 3.03f), new Vector3(1.5f, 2.8f, 0.12f), 0.02f, null, 2, 0.8f);
            sk.Ball(skin.spaceScreen, new Vector3(0f, 6.4f, 3f), new Vector3(1.9f, 1.9f, 0.2f), null, 1f, 12, 4);
            sk.Torus(skin.vampWall, new Vector3(0f, 6.4f, 3.04f), 0.98f, 0.1f, Quaternion.Euler(90f, 0f, 0f), 14, 4);
            foreach (var d in new[] { Vector3.forward, Vector3.right, Vector3.left })
                VampWindow(sk, skin, new Vector3(0f, 10.6f, 1.2f) + d * 1.81f, d, 0.5f, 1.3f);
            sk.Finish("VampChurch", true);
        }

        /// <summary>
        /// The great keep on its crag (its face toward +Z, where its bridge runs to the gate tower
        /// on the curtain wall, VampKeepOut away). The crag is steep rock with a battered stone
        /// terrace crowning it, battlements round its edge, and the whole castle stands on that
        /// terrace: a square great tower with a turret at each corner and a taller round tower and
        /// spire rising from its roof; a hall under a steep slate roof on one side and a drum tower
        /// on the other; a twin-turreted gatehouse before it. A level stone bridge on pointed
        /// arches joins the gatehouse to the gate tower, which stands astride the curtain wall.
        /// </summary>
        static void SculptVampKeep(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampKeep");
            const float b = VampCragHeight, L = VampKeepOut;
            Material rock = skin.vampCrag;
            var mid = new Vector3(-0.3f, 0f, 0.3f);   // the middle of the castle's footprint: the crag and the terrace are centred under it

            // The crag: a steep, uneven mass of rock flared at its foot; jagged pinnacles standing against it all round
            // (none higher than the terrace); a few fallen boulders at its foot.
            sk.Sweep(rock, new[] { mid + new Vector3(0f, -1f, 0f), mid + new Vector3(0f, b - 1.4f, 0f) }, new[]
            {
                new Key(0f, 20.5f, 15.5f, null, 0f, 0f, 2.6f), new Key(0.22f, 19f, 14.3f, null, 0.5f, -0.3f, 2.5f), new Key(0.5f, 17.8f, 13.3f, null, -0.4f, 0.3f, 2.8f),
                new Key(0.8f, 17.4f, 12.4f, null, 0.2f, 0f, 3f), new Key(1f, 16.8f, 11.8f, null, 0f, 0f, 3f),
            }, 18, Cap.Flat, Cap.Flat, 10f, false, new Vector2(10f, 0.12f), Vector3.right);
            for (int k = 0; k < 13; k++)
            {
                float a = k * 0.4833f + 0.2f, h = b * (0.5f + (k * 37 % 10) * 0.042f), w = 5.5f + (k * 29 % 7) * 0.6f;
                var foot = mid + new Vector3(Mathf.Sin(a) * 19.2f, -1f, Mathf.Cos(a) * 14.3f);
                var top = foot + new Vector3(-Mathf.Sin(a), 0f, -Mathf.Cos(a)) * (h * 0.2f) + Vector3.up * (h + 1f);
                Key Rock(float u, float r, float ox, float oz) => new Key(u, r * w, r * w * 0.82f, null, ox * w, oz * w, 2.4f);
                sk.Sweep(rock, new[] { foot, top }, new[] { Rock(0f, 0.62f, 0f, 0f), Rock(0.3f, 0.52f, 0.07f, -0.04f), Rock(0.58f, 0.4f, -0.05f, 0.06f), Rock(0.82f, 0.24f, 0.04f, -0.02f), Rock(1f, 0.05f, 0f, 0f) },
                    7, Cap.Flat, Cap.Flat, 10f, false, new Vector2(3f, 0.12f), new Vector3(Mathf.Cos(a + k), 0f, -Mathf.Sin(a + k)));
            }
            for (int k = 0; k < 6; k++)
            {
                float a = k * 1.1f + 0.5f, s = 1.6f + (k * 53 % 7) * 0.3f;
                sk.Ball(rock, mid + new Vector3(Mathf.Sin(a) * 22.6f, s * 0.24f, Mathf.Cos(a) * 17.4f), new Vector3(s * 1.5f, s, s * 1.15f), Quaternion.Euler(k * 9f, k * 71f, 0f), 0.78f, 6, 4);
            }

            // The terrace: a battered revetment in the castle's stone crowning the crag, a string course under its paving, battlements round its edge.
            const float tx = 16.2f, tz = 11.2f, tn = 3f;
            sk.Sweep(skin.vampOuter, new[] { mid + Vector3.up * (b - 3.6f), mid + Vector3.up * b }, new[] { Ke(0f, tx + 0.9f, tz + 0.9f, tn), Ke(1f, tx, tz, tn) },
                28, Cap.Flat, Cap.Flat, 10f, false, new Vector2(14f, 0.25f), Vector3.right);
            sk.Sweep(skin.vampWall, new[] { mid + Vector3.up * (b - 0.3f), mid + Vector3.up * (b + 0.1f) }, new[] { Ke(0f, tx + 0.25f, tz + 0.25f, tn), Ke(1f, tx + 0.25f, tz + 0.25f, tn) },
                28, Cap.Flat, Cap.Flat, 10f, false, new Vector2(14f, 0.25f), Vector3.right);
            Vector3 Edge(float a)   // a point on the terrace's edge (the same curve as the sweeps above)
            {
                float sx = Mathf.Sin(a), cz = Mathf.Cos(a), e = 2f / tn;
                return mid + new Vector3(Mathf.Sign(sx) * Mathf.Pow(Mathf.Abs(sx), e) * (tx - 0.15f), b, Mathf.Sign(cz) * Mathf.Pow(Mathf.Abs(cz), e) * (tz - 0.15f));
            }
            {
                // (Merlons every two metres along the edge, measured along it; none across the bridgehead.)
                const int steps = 720; float run = 0f, next = 1f; var prev = Edge(0f);
                for (int i = 1; i <= steps; i++)
                {
                    var p = Edge(i / (float)steps * Mathf.PI * 2f);
                    run += (p - prev).magnitude;
                    if (run >= next)
                    {
                        next += 2f;
                        var along = (p - prev).normalized; var outN = new Vector3(along.z, 0f, -along.x);
                        if (Vector3.Dot(outN, p - mid) < 0f) outN = -outN;
                        if (!(p.z > 8f && Mathf.Abs(p.x) < 2.6f))
                            sk.Box(skin.vampOuter, p + Vector3.up * 0.6f, new Vector3(1.1f, 1.2f, 0.5f), 0f, Quaternion.LookRotation(outN));
                    }
                    prev = p;
                }
            }

            // The great tower (ten metres square, twenty-four high), its battlements and corner turrets.
            var tower = new Vector3(0f, 0f, -1f);
            sk.Box(skin.vampOuter, tower + Vector3.up * (b + 12f), new Vector3(10f, 24f, 10f), 0.06f, null, 2, 0.2f);
            sk.Box(skin.vampWall, tower + Vector3.up * (b + 24.2f), new Vector3(10.9f, 0.7f, 10.9f), 0.05f);
            for (int side = 0; side < 4; side++)
            {
                var q = Quaternion.Euler(0f, side * 90f, 0f);
                for (int m = -1; m <= 1; m++) sk.Box(skin.vampOuter, tower + q * new Vector3(m * 2.4f, b + 25.1f, 5.2f), new Vector3(1.2f, 1.1f, 0.5f), 0.02f, q);
                var corner = q * new Vector3(5f, 0f, 5f);
                sk.Cyl(skin.vampOuter, tower + corner + Vector3.up * (b + 6f), tower + corner + Vector3.up * (b + 9f), 0.2f, 1.72f, 12);
                VampRoundTower(sk, skin, tower + corner + Vector3.up * (b + 9f), 1.5f, 19f, 5.5f, 0);
                VampWindow(sk, skin, tower + corner + Vector3.up * (b + 22f) + corner.normalized * 1.47f, corner.normalized, 0.4f, 1.1f);
            }
            // The round tower and spire rising from its roof.
            var spire = tower + new Vector3(-1.2f, b + 24f, -1f);
            VampRoundTower(sk, skin, spire, 3f, 13f, 11f, 8);
            for (int k = 0; k < 6; k++)
                VampWindow(sk, skin, spire + Radial(k * 1.05f + 0.5f) * 2.95f + Vector3.up * (k % 2 == 0 ? 5f : 9f), Radial(k * 1.05f + 0.5f));

            // The hall on its west side, under a steep slate roof (a true gable: its end wall carried up to the ridge).
            var hall = new Vector3(-9f, b, -0.5f);
            sk.Box(skin.vampOuter, hall + Vector3.up * 5f, new Vector3(8f, 10f, 8f), 0.05f, null, 2, 0.2f);
            PitchedRoof(sk, skin.vampIron, skin.vampOuter, hall + Vector3.up * 10f, Quaternion.Euler(0f, 90f, 0f), 8f, 8f, 4.8f, 0.4f, 0.18f, 0.2f);
            for (int k = 0; k < 3; k++) VampWindow(sk, skin, hall + new Vector3(-2.4f + k * 2.4f, 6f, 4.02f), Vector3.forward, 0.6f, 2.2f);
            VampWindow(sk, skin, hall + new Vector3(-4.02f, 6f, 0f), Vector3.left, 0.7f, 2.4f);
            VampWindow(sk, skin, hall + new Vector3(-4.02f, 11.6f, 0f), Vector3.left, 0.45f, 0.9f);
            sk.Box(skin.vampWall, hall + new Vector3(-2.6f, 13.2f, -2.2f), new Vector3(0.8f, 4.4f, 0.8f), 0.03f);   // its chimney

            // The drum tower on its east side, under a witch's hat of slate, joined to the great tower by a short wall.
            var drum = new Vector3(8.8f, b, -0.5f);
            VampRoundTower(sk, skin, drum, 3.2f, 15f, 7.5f, 0);
            for (int k = 0; k < 5; k++)
            {
                var d = Radial(k * 1.25f - 1.2f);
                VampWindow(sk, skin, drum + d * 3.14f + Vector3.up * (4f + k * 2.3f), d, 0.45f, 1.2f);
            }
            sk.Box(skin.vampOuter, new Vector3(6.2f, b + 4f, -0.5f), new Vector3(3f, 8f, 2.6f), 0.04f, null, 2, 0.2f);

            // The gatehouse before the great tower: the door on the castle's axis under a lit window, a round turret either side.
            sk.Box(skin.vampOuter, new Vector3(0f, b + 4f, 5.6f), new Vector3(5f, 8f, 3.2f), 0.05f, null, 2, 0.2f);
            sk.Box(skin.vampWall, new Vector3(0f, b + 8.1f, 5.6f), new Vector3(5.5f, 0.4f, 3.7f), 0.04f);
            for (int m = -1; m <= 1; m++) sk.Box(skin.vampOuter, new Vector3(m * 1.7f, b + 8.8f, 7.15f), new Vector3(0.95f, 1f, 0.45f), 0.02f);
            sk.Box(skin.vampIron, new Vector3(0f, b + 1.5f, 7.22f), new Vector3(2.2f, 3f, 0.14f), 0.02f);
            sk.Ball(skin.vampIron, new Vector3(0f, b + 3f, 7.22f), new Vector3(2.2f, 2.2f, 0.14f), null, 1f, 10, 4);   // its pointed head
            VampWindow(sk, skin, new Vector3(0f, b + 6.3f, 7.22f), Vector3.forward, 0.6f, 1.3f);
            foreach (float e in new[] { -1f, 1f })
            {
                VampRoundTower(sk, skin, new Vector3(e * 3f, b, 6.9f), 1.05f, 9.6f, 3.4f, 0);
                VampWindow(sk, skin, new Vector3(e * 3f, b + 7f, 6.9f + 1.03f), Vector3.forward, 0.3f, 0.8f);
            }

            // Rows of candlelit windows up the great tower's faces (not where the gatehouse, the hall, the drum tower or the rose window are).
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
            {
                float x = -3.6f + col * 2.4f, y = b + 5f + row * 5f;
                if ((row + col * 3) % 5 == 4) continue;                                    // (a few dark)
                if (!(Mathf.Abs(x) < 2.8f && y < b + 9.5f) && !(Mathf.Abs(x) < 2.4f && Mathf.Abs(y - (b + 17.5f)) < 3f)) VampWindow(sk, skin, tower + new Vector3(x, y, 5.03f), Vector3.forward);
                if (y > b + 15.5f || Mathf.Abs(x - 0.5f) > 3.4f) VampWindow(sk, skin, tower + new Vector3(5.03f, y, x), Vector3.right);
                VampWindow(sk, skin, tower + new Vector3(x, y, -5.03f), Vector3.back);
                if (y > b + 15.5f) VampWindow(sk, skin, tower + new Vector3(-5.03f, y, x), Vector3.left);
            }
            // The rose window, in the dimension's colour.
            var rose = tower + new Vector3(0f, b + 17.5f, 5f);
            sk.Ball(skin.spaceScreen, rose, new Vector3(3.2f, 3.2f, 0.3f), null, 1f, 16, 4);
            sk.Torus(skin.vampWall, rose + Vector3.forward * 0.08f, 1.62f, 0.15f, Quaternion.Euler(90f, 0f, 0f), 20, 5);
            for (int k = 0; k < 4; k++) sk.Box(skin.vampWall, rose + Vector3.forward * 0.1f, new Vector3(3.1f, 0.1f, 0.12f), 0.01f, Quaternion.Euler(0f, 0f, k * 45f));

            // The bridge: a level stone causeway on three pointed arches, from the terrace (before the gatehouse) to the gate tower.
            float z0 = mid.z + tz - 0.7f, z1 = L - 2.6f, deck = b;
            float zMid = (z0 + z1) / 2f, span = z1 - z0;
            sk.Box(skin.vampOuter, new Vector3(0f, deck - 0.36f, zMid), new Vector3(3.3f, 0.7f, span), 0.03f, null, 2, 0.25f);
            foreach (float e in new[] { -1f, 1f })
                sk.Box(skin.vampWall, new Vector3(e * 1.5f, deck + 0.45f, zMid), new Vector3(0.3f, 0.95f, span), 0.02f, null, 2, 0.3f);
            const int bays = 3;
            float bay = span / bays;
            for (int k = 0; k <= bays; k++)
            {
                float z = z0 + k * bay;
                // A pier under each joint (the ends are the terrace and the tower), stepped out toward its foot.
                if (k > 0 && k < bays)
                {
                    sk.Box(skin.vampOuter, new Vector3(0f, (deck - 0.7f) / 2f - 0.25f, z), new Vector3(2.9f, deck - 0.2f, 1.3f), 0.04f, null, 2, 0.25f);
                    sk.Box(skin.vampOuter, new Vector3(0f, 2.2f, z), new Vector3(3.5f, 5.4f, 1.9f), 0.05f, null, 2, 0.25f);
                    sk.Box(skin.vampWall, new Vector3(0f, 5f, z), new Vector3(3.7f, 0.35f, 2.1f), 0.04f);
                }
                // A lantern on each parapet over every pier, so the bridge shows in the dark.
                foreach (float e in new[] { -1f, 1f })
                {
                    float lz = Mathf.Clamp(z, z0 + 0.5f, z1 - 0.6f);
                    sk.Box(skin.vampWall, new Vector3(e * 1.5f, deck + 1.1f, lz), new Vector3(0.42f, 0.5f, 0.42f), 0.02f);
                    Lantern(sk, new Vector3(e * 1.5f, deck + 1.62f, lz), 1.5f, skin.vampIron, skin.hauntFlame);
                }
                if (k == bays) break;
                // The arch of this bay: a pointed rib springing from pier to pier, its crown under the deck.
                float zA = z + (k == 0 ? 0f : 0.65f), zB = z + bay - (k == bays - 1 ? 0f : 0.65f);
                float r = (zB - zA) / 2f, zc = (zA + zB) / 2f, crown = deck - 0.72f, rise = r * 1.25f;
                var path = new Vector3[9];
                for (int i = 0; i <= 8; i++)
                {
                    float c = Mathf.Cos(i / 8f * Mathf.PI);
                    path[i] = new Vector3(0f, crown - rise * Mathf.Pow(Mathf.Abs(c), 1.35f), zc - c * r);   // (pointed at its crown)
                }
                sk.Sweep(skin.vampOuter, path, new[] { Ke(0f, 1.45f, 0.36f, 8f), Ke(1f, 1.45f, 0.36f, 8f) }, 8, Cap.Flat, Cap.Flat, 10f, false, new Vector2(2f, 0.25f), Vector3.right);
                // (The spandrels: the wall filling in between the arch and the deck, above each springing.)
                foreach (float f in new[] { zA, zB })
                    sk.Box(skin.vampOuter, new Vector3(0f, crown - rise * 0.4f, f + (f == zA ? 0.25f : -0.25f)), new Vector3(2.7f, rise * 0.8f, 0.6f), 0.03f, null, 2, 0.25f);
            }

            // The gate tower astride the curtain wall, where the bridge lands: taller than the wall's own towers, its passage at the bridge's height.
            var gate = new Vector3(0f, 0f, L);
            VampRoundTower(sk, skin, gate, 3.1f, deck + 5.2f, 6.5f, 8);
            sk.Box(skin.vampIron, gate + new Vector3(0f, deck + 1.5f, -2.95f), new Vector3(2.2f, 3f, 0.4f), 0.02f);
            sk.Ball(skin.vampIron, gate + new Vector3(0f, deck + 3f, -2.95f), new Vector3(2.2f, 2.2f, 0.4f), null, 1f, 10, 4);
            for (int k = 0; k < 6; k++)
            {
                var d = Radial(k * 1.05f + 0.8f);
                if (d.z < -0.75f) continue;   // (not over the passage)
                VampWindow(sk, skin, gate + d * 3.02f + Vector3.up * (k % 2 == 0 ? deck + 2.6f : 8.6f), d, 0.45f, 1.2f);
            }
            sk.Finish("VampKeep", false);
        }

        /// <summary>A dark pine, nine metres tall: a bare lower trunk and five drooping tiers of boughs. (Variant 1 is leaner, its top bent.)</summary>
        static void SculptVampPine(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "VampPine" + variant);
            float lean = variant * 0.5f, girth = variant == 0 ? 1f : 0.8f;
            sk.Cyl(skin.vampWood, new Vector3(0f, -0.1f, 0f), new Vector3(lean * 0.2f, 3f, 0f), 0.24f, 0.16f, 6);
            for (int k = 0; k < 5; k++)
            {
                float y = 1.7f + k * 1.45f, r = (2.3f - k * 0.38f) * girth, x = lean * (y / 9f) * (y / 9f);
                sk.Cyl(skin.vampPine, new Vector3(x, y, 0f), new Vector3(x + lean * 0.12f, y + 2.3f - k * 0.1f, 0f), r, 0.03f, 8);
            }
            sk.Finish("VampPine", false);
        }

        /// <summary>A wolf sitting on a rock (facing +Z), its muzzle lifted to howl: black against the moor, eyes aglow.</summary>
        static void SculptVampWolf(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "VampWolf");
            Material fur = skin.vampBat;
            sk.Ball(skin.vampWall, new Vector3(0f, 0.3f, 0f), new Vector3(2.2f, 1.1f, 1.7f), Quaternion.Euler(0f, 20f, 0f), 1f, 12, 7);
            var body = new[] { new Vector3(0f, 1.05f, -0.32f), new Vector3(0f, 1.4f, 0f), new Vector3(0f, 1.75f, 0.2f), new Vector3(0f, 2.1f, 0.3f) };
            sk.Sweep(fur, body, new[] { Kr(0f, 0.3f), Kr(0.4f, 0.27f), Kr(0.75f, 0.2f), Kr(1f, 0.16f) }, 8, Cap.Round, Cap.Round, 0.15f, true);
            sk.Ball(fur, new Vector3(0f, 2.2f, 0.38f), new Vector3(0.3f, 0.3f, 0.34f), null, 1f, 8, 5);
            sk.Cyl(fur, new Vector3(0f, 2.24f, 0.44f), new Vector3(0f, 2.58f, 0.66f), 0.11f, 0.05f, 6);                                           // the lifted muzzle
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Cyl(fur, new Vector3(e * 0.11f, 2.28f, 0.26f), new Vector3(e * 0.15f, 2.5f, 0.14f), 0.06f, 0.01f, 4);                          // an ear
                sk.Ball(skin.vampBatEye, new Vector3(e * 0.1f, 2.32f, 0.5f), Vector3.one * 0.05f, null, 1f, 5, 3);
                sk.Cyl(fur, new Vector3(e * 0.14f, 1.7f, 0.22f), new Vector3(e * 0.15f, 0.82f, 0.36f), 0.075f, 0.06f, 6);                         // a foreleg
                sk.Ball(fur, new Vector3(e * 0.24f, 1.05f, -0.2f), new Vector3(0.28f, 0.42f, 0.52f), null, 1f, 8, 5);                             // a haunch
            }
            sk.Sweep(fur, new[] { new Vector3(0f, 0.98f, -0.5f), new Vector3(0.3f, 0.86f, -0.75f), new Vector3(0.7f, 0.86f, -0.6f) }, new[] { Kr(0f, 0.09f), Kr(0.5f, 0.12f), Kr(1f, 0.03f) }, 6, Cap.Round, Cap.Round, 0.15f, true);
            sk.Finish("VampWolf", false);
        }

        /// <summary>A mountain peak one unit tall on a base one unit across (placed huge on the horizon): jagged, with a shoulder or two and snow on its top.</summary>
        static void SculptVampPeak(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "VampPeak" + variant);
            void Crag(Vector3 foot, float w, float h, float tilt)
            {
                var top = foot + new Vector3(tilt * w, h, tilt * w * 0.5f);
                Key Rock(float u, float r, float ox, float oz) => new Key(u, r * w, r * w * 0.88f, null, ox * w, oz * w, 2.3f);
                sk.Sweep(skin.vampMountain, new[] { foot, top }, new[] { Rock(0f, 0.52f, 0f, 0f), Rock(0.34f, 0.34f, 0.05f, -0.02f), Rock(0.6f, 0.2f, -0.03f, 0.04f), Rock(0.82f, 0.09f, 0.02f, 0f), Rock(1f, 0.01f, 0f, 0f) },
                    9, Cap.Flat, Cap.Flat, 10f, false);
                // (Snow: the same slopes a hair proud of the rock, from four fifths of the way up.)
                var snowFrom = Vector3.Lerp(foot, top, 0.76f);
                sk.Sweep(skin.vampSnow, new[] { snowFrom, top + Vector3.up * (h * 0.004f) }, new[] { new Key(0f, 0.125f * w, 0.11f * w, null, 0.02f * w, 0f, 2.3f), new Key(0.3f, 0.09f * w, 0.08f * w, null, 0.02f * w, 0f, 2.3f), new Key(1f, 0.012f * w, 0.012f * w) },
                    9, Cap.Flat, Cap.Flat, 10f, false);
            }
            Crag(Vector3.zero, 1f, 1f, 0.06f - variant * 0.05f);
            Crag(new Vector3(0.3f, 0f, 0.1f * (variant - 1)), 0.62f, 0.66f + variant * 0.06f, -0.05f);
            if (variant != 1) Crag(new Vector3(-0.32f, 0f, 0.08f), 0.5f, 0.5f, 0.08f);
            sk.Finish("VampPeak", false);
        }
    }
}
