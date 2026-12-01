using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The Wild West beyond its canyon walls.
    //
    // Open range under a big sky: great banded mesas on the horizon, smaller buttes, hoodoos
    // and a red rock arch nearer in; saguaros, yuccas, sagebrush, prickly pears, dead mesquite,
    // boulders and bleached cattle bones between them. On one side of the maze a ranch: a corral
    // with mustangs in it, a gate with a hanging sign under a longhorn skull, a cabin with a
    // porch, a windmill pumping water into a tank and a trough, a covered wagon, barrels and hay.
    // Further out an old mine with its cart on the rails, a cowboy camp round a fire, Boot Hill,
    // and a telegraph line marching off across the desert. A herd of mustangs grazes the open
    // range on the far side, vultures wheel overhead, and tumbleweeds roll through on the wind
    // along trails that everything else keeps clear of.
    //
    // As in the Wisp Woods (MazeGeometryWilds.cs): the scenery is sculpted and combined once per
    // maze size and shared by every dimension; the animals and the windmill's fan are each
    // dimension's own.
    public static partial class MazeGeometry
    {
        // The ranch stands on the +X side of the maze, its gate toward the maze (the ranch's own +Z is toward the maze).
        static Vector3 RanchCentre(MazeLayout maze) => new Vector3(maze.HalfExtent + 26.5f, 0f, 0f);
        static readonly Quaternion RanchFace = Quaternion.LookRotation(Vector3.left);
        const float RanchRadius = 18.5f, CorralRadius = 6.2f, MillHub = 8.9f, HerdRadius = 8.5f;
        static readonly Vector3 CorralAt = new Vector3(-6f, 0f, 3f), MillAt = new Vector3(-9f, 0f, -9f);
        // The wild herd's range, on the other side.
        static Vector3 HerdCentre(MazeLayout maze) => new Vector3(-(maze.HalfExtent + 17f), 0f, 0f);

        /// <summary>
        /// The trails the rolling tumbleweeds follow: straight across the desert with the wind (along
        /// X), past the maze on one side or the other, clear of the ranch and the herd. Each is
        /// (from, to, the tumbleweed's radius).
        /// </summary>
        static List<(Vector3 from, Vector3 to, float r)> TumbleweedTracks(MazeLayout maze)
        {
            var list = new List<(Vector3, Vector3, float)>();
            float edge = maze.HalfExtent * 1.45f + 3f;
            var rng = new System.Random(maze.size * 31 + 7);
            for (int k = 0; k < 5; k++)
            {
                float r = 0.3f + (float)rng.NextDouble() * 0.2f;
                float side = k % 2 == 0 ? 1f : -1f;
                // (Each has a lane of its own: no two tumbleweeds on one side roll through each other.)
                float offset = Mathf.Max(edge + 2f, RanchRadius + 2.5f) + (k / 2) * 5f + (float)rng.NextDouble() * 3.5f;
                float span = edge + 30f, y = r * 0.9f;
                list.Add((new Vector3(-span, y, side * offset), new Vector3(span, y, side * offset), r));
            }
            return list;
        }

        /// <summary>The desert and the ranch (shared), the mustangs, the vultures and the windmill's fan (this dimension's own).</summary>
        public static void AddWesternOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "WesternDesert";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                ShowShared(key, parent, maze, skin, layer, temp => BuildWesternDesert(temp, maze, skin));
                float half = maze.HalfExtent, reach = ViewReach(maze);
                var ranch = RanchCentre(maze);
                var life = new GameObject("DesertLife") { layer = layer }.transform;
                life.SetParent(parent, false);

                // The windmill's fan, turning in the wind.
                var fan = new GameObject("WindmillFan") { layer = layer }.transform;
                fan.SetParent(life, false);
                fan.localPosition = ranch + RanchFace * (MillAt + new Vector3(0f, MillHub, 0.74f));
                fan.localRotation = RanchFace;
                SculptWindmillFan(fan, skin);
                LayerAll(fan, layer);
                var spin = fan.gameObject.AddComponent<OrbitDrift>();
                spin.centre = fan.localPosition; spin.spinAxis = Vector3.forward; spin.spinSpeed = 80f;

                // Mustangs: three in the corral, and a wild herd (with a foal) on the open range.
                Mustangs(life, 3, ranch + RanchFace * CorralAt, RanchFace, Vector2.one * 3.5f, skin, layer, 0);
                Mustangs(life, 5, HerdCentre(maze), Quaternion.identity, Vector2.one * (HerdRadius * 0.66f), skin, layer, 3);

                // Vultures wheeling high over the desert.
                var rng = new System.Random(maze.size * 17 + 5);
                float R() => (float)rng.NextDouble();
                for (int k = 0; k < 5; k++)
                {
                    var bird = new GameObject("Vulture") { layer = layer }.transform;
                    bird.SetParent(life, false);
                    bird.localScale = Vector3.one * (0.6f + R() * 0.15f);
                    SculptVulture(bird, skin, k);
                    LayerAll(bird, layer);
                    var o = bird.gameObject.AddComponent<OrbitDrift>();
                    o.centre = Radial(R() * Mathf.PI * 2f) * Mathf.Lerp(half + 10f, reach * 0.75f, R()) + Vector3.up * (15f + R() * 9f);
                    o.radius = 8f + R() * 10f;
                    o.speed = (k % 2 == 0 ? 1f : -1f) * (4f + R() * 1.6f) / o.radius;   // (metres a second, as a turn rate)
                    o.phase = R() * 6.28f; o.bob = 1.2f; o.bobSpeed = 0.2f + R() * 0.15f;
                    o.faceTravel = true; o.bank = o.speed > 0f ? 16f : -16f;
                    o.keepClear = true; o.size = 1.6f;   // (over the scenery and the other vultures, never through them)
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void LayerAll(Transform t, int layer)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = layer;
        }

        /// <summary>A band of mustangs sharing a patch of ground (a rectangle of half-sizes "half" round "centre", turned by "frame"): bays and palominos, and in a big band a foal.</summary>
        static void Mustangs(Transform parent, int count, Vector3 centre, Quaternion frame, Vector2 half, Skin skin, int layer, int seed)
        {
            var herd = new HorseGrazer[count];
            for (int k = 0; k < count; k++)
            {
                var horse = new GameObject("Mustang").transform;
                horse.SetParent(parent, false);
                bool foal = count > 3 && k == count - 1;
                horse.localScale = Vector3.one * (foal ? 0.6f : 0.9f + ((k + seed) % 3) * 0.06f);
                var h = Creatures.BuildHorse(horse, (k + seed) % 2 == 0 ? skin.westHorse : skin.westHorsePale, skin.westHorseDark, layer, 0, true);
                h.centre = centre; h.frame = frame; h.half = half;
                float a = (k + 0.3f) / count * Mathf.PI * 2f + seed;
                h.Place(new Vector2(Mathf.Cos(a) * half.x * 0.62f, Mathf.Sin(a) * half.y * 0.62f), k * 97f + seed * 40f);
                herd[k] = h;
            }
            foreach (var h in herd) h.herd = herd;
        }

        /// <summary>Take a round patch of ground (in small circles, so a big patch doesn't slow every later check).</summary>
        static void Reserve(Spacing space, Vector3 centre, float radius)
        {
            if (radius <= 5f) { space.Add(centre, radius); return; }
            for (float x = -radius; x <= radius; x += 5f)
            for (float z = -radius; z <= radius; z += 5f)
                if (x * x + z * z <= (radius + 2.5f) * (radius + 2.5f)) space.Add(centre + new Vector3(x, 0f, z), 3.6f);
        }

        static void BuildWesternDesert(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(1849);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, reach = ViewReach(maze);
            var ball = ClayKit.Ball;
            var space = new Spacing();

            // The tumbleweeds' trails, the ranch and the wild herd's range come first: everything else keeps off them.
            foreach (var (start, end, _) in TumbleweedTracks(maze))
                for (float along = start.x; along <= end.x; along += 2.2f) space.Add(new Vector3(along, 0f, start.z), 1f);
            var ranch = RanchCentre(maze);
            Reserve(space, ranch, RanchRadius);
            Reserve(space, HerdCentre(maze), HerdRadius);
            BuildRanch(parent, ranch, skin);

            // The telegraph line, marching across the desert behind the herd's range.
            {
                const float gap = 11f;
                float x = -(half + 30f), phase = 0f;
                var tracks = TumbleweedTracks(maze);
                // (Slide the whole line along to where its poles stand furthest from every tumbleweed's trail: a tumbleweed
                // up to half a metre round, a pole's foot, and room between; nothing out there passes through anything else.)
                float best = -1f;
                for (float tryPhase = 0f; tryPhase < gap; tryPhase += 0.1f)
                {
                    float least = float.MaxValue;
                    foreach (var (start, _, _) in tracks) least = Mathf.Min(least, Mathf.Abs(Mathf.Repeat(start.z - tryPhase + gap / 2f, gap) - gap / 2f));
                    if (least > best + 0.05f) { best = least; phase = tryPhase; }
                }
                var pole = Frozen("TelegraphPole", r => SculptTelegraphPole(r, skin, gap));
                var last = Frozen("TelegraphPoleEnd", r => SculptTelegraphPole(r, skin, 0f));
                int n = Mathf.FloorToInt(reach / gap);
                for (int k = -n; k <= n; k++)
                {
                    var p = new Vector3(x, 0f, k * gap + phase);
                    PlaceShape(k == n ? last : pole, parent, p, Quaternion.identity, Vector3.one);
                    space.Add(p, 0.5f);
                }
            }

            // Mesas on the horizon: great flat-topped tables of banded rock on skirts of scree. (They keep clear of each other and of the trails.)
            var mesas = new[] { Frozen("Mesa", r => SculptMesa(r, skin, 0)), Frozen("Mesa", r => SculptMesa(r, skin, 1)), Frozen("Mesa", r => SculptMesa(r, skin, 2)) };
            var giants = new Spacing();
            float big = Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(45f, 99f, reach));   // (smaller round a small maze, where the horizon is nearer)
            for (int k = 0; k < 11; k++)
            {
                int variant = k % 3;
                float s = big * (0.8f + R() * 0.7f), radius = 20f * s * (variant == 1 ? 1.5f : 1.1f);   // (out to the foot of its scree)
                for (int tries = 0; tries < 30; tries++)
                {
                    float a = (tries == 0 ? (k + R() * 0.6f) / 11f : R()) * Mathf.PI * 2f;
                    float d = Mathf.Lerp(Mathf.Max(reach * 0.86f, half * 1.45f + 30f), reach + 34f, R()) + radius * 0.4f;
                    var p = Radial(a) * d;
                    if (!giants.IsClear(p, radius, 2f) || !space.IsClear(p, radius, 1f)) continue;
                    giants.Add(p, radius);
                    Reserve(space, p, radius);
                    PlaceShape(mesas[variant], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.85f + R() * 0.5f), s));
                    break;
                }
            }

            // Nearer in: an old mine, a cowboy camp, Boot Hill; small buttes, hoodoos and a rock arch or two.
            if (space.OnRing(rng, half * 1.45f + 12f, Mathf.Max(half * 1.45f + 16f, reach - 14f), 7f, out var minePos, angle: Mathf.PI * (0.55f + R() * 0.2f), gap: 1f, square: half + 12f))
                PlaceShape(Frozen("MineAdit", r => SculptMine(r, skin)), parent, minePos, Quaternion.LookRotation(-minePos.normalized), Vector3.one, true);
            if (space.OnRing(rng, half + 9f, half * 1.45f + 22f, 4.4f, out var campPos, angle: -Mathf.PI * (0.55f + R() * 0.25f), gap: 1f, square: half + 7f))
                PlaceShape(Frozen("CowboyCamp", r => SculptCamp(r, skin)), parent, campPos, Quaternion.LookRotation(-campPos.normalized), Vector3.one, true);
            if (space.OnRing(rng, half + 9f, half * 1.45f + 24f, 4.8f, out var hillPos, angle: Mathf.PI * (1.2f + R() * 0.2f), gap: 1f, square: half + 7f))
                PlaceShape(Frozen("BootHill", r => SculptBootHill(r, skin)), parent, hillPos, Quaternion.LookRotation(-hillPos.normalized), Vector3.one, true);
            int buttes = Mathf.Clamp(Mathf.RoundToInt((reach - half * 1.45f) / 9f), 2, 7);
            for (int k = 0; k < buttes; k++)
            {
                float s = 0.3f + R() * 0.2f;
                float foot = 20f * s * (k % 3 == 1 ? 1.5f : 1.1f);   // (its scree skirt reaches as far as a mesa's does, scaled: the wide one further)
                if (!space.OnRing(rng, half * 1.45f + 16f, reach * 0.9f, foot, out var p, angle: (k + R() * 0.7f) / buttes * Mathf.PI * 2f, gap: 1f, square: half + 14f)) continue;
                PlaceShape(mesas[k % 3], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (1f + R() * 0.4f), s));
            }
            var hoodoos = new[] { Frozen("Hoodoo", r => SculptHoodoo(r, skin, 0)), Frozen("Hoodoo", r => SculptHoodoo(r, skin, 1)) };
            int spires = CountFor(half * 1.45f + 8f, reach, 0.045f, 5);
            for (int k = 0; k < spires; k++)
            {
                float s = 0.7f + R() * 0.6f;
                if (!space.OnRing(rng, half * 1.45f + 8f, reach, 3.6f * s, out var p, gap: 0.8f, square: half + 10f)) continue;
                PlaceShape(hoodoos[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s);
            }
            var arch = Frozen("DesertArch", r => SculptDesertArch(r, skin));
            for (int k = 0; k < (maze.size > 13 ? 3 : 1); k++)
            {
                if (!space.OnRing(rng, half * 1.45f + 12f, reach * 0.9f, 7f, out var p, angle: (k * 2.1f + 0.9f + R() * 0.5f), gap: 1f, square: half + 12f)) continue;
                // (Side on to the maze, so the sky shows through it.)
                PlaceShape(arch, parent, p, Quaternion.LookRotation(-p.normalized) * Quaternion.Euler(0f, (R() - 0.5f) * 40f, 0f), Vector3.one * (0.9f + R() * 0.4f));
            }

            // Cacti, pears, tumbleweeds and rocks out to the edge of the furthest zoom (more round a bigger maze).
            // (Saguaros are lower than the camera ever is, so they only keep clear of the maze's edge,
            // where the camera can sit just behind the runner.)
            int saguaros = CountFor(half + 6f, reach, 0.42f, 64);
            for (int k = 0; k < saguaros; k++)
            {
                int key = Hash(k + 9001);
                float height = 3.2f + R() * 3.5f, radius = 0.24f + R() * 0.1f, armHeight = 1.4f + R() * 1.2f;
                var dirs = new List<Vector3> { Quaternion.Euler(0f, R() * 360f, 0f) * Vector3.forward };
                dirs.Add(-dirs[0]);
                // (The arms reach out up to 3.6 × the trunk's radius.)
                if (!space.OnRing(rng, half + 6f, reach, radius * 3.8f, out var pos, gap: 0.6f, square: half + 6f)) continue;
                Saguaro(parent, pos, height, radius, key, skin, ball, dirs, armHeight, shadows: false);
            }
            // Dead mesquite, bleached by the sun.
            var mesquite = new[]
            {
                Frozen("Mesquite", r => SculptBareTree(r, "Mesquite0", skin.westWood, null, null, null, 7, 3.4f)),
                Frozen("Mesquite", r => SculptBareTree(r, "Mesquite1", skin.westWood, null, null, null, 8, 4.4f)),
            };
            int trees = CountFor(half + 7f, reach, 0.07f, 8);
            for (int k = 0; k < trees; k++)
                if (space.OnRing(rng, half + 7f, reach, 1.6f, out var p, gap: 0.5f, square: half + 7f))
                    PlaceShape(mesquite[k % 2], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.85f + R() * 0.4f));
            var yucca = Frozen("Yucca", r => SculptYucca(r, skin));
            int yuccas = CountFor(half + 3f, reach, 0.24f, 22);
            for (int k = 0; k < yuccas; k++)
            {
                float s = 0.7f + R() * 0.7f;
                if (space.OnRing(rng, half + 3f, reach, 0.8f * s, out var p, gap: 0.3f, square: half + 3f))
                    PlaceShape(yucca, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s);
            }
            int small = CountFor(half + 2.5f, reach, 0.4f, 40);
            for (int k = 0; k < small; k++)
            {
                float size = 0.3f + R() * 0.25f;
                if (!space.OnRing(rng, half + 2.5f, reach, k % 2 == 0 ? 0.6f : size, out var pos, gap: 0.4f, square: half + 2.5f)) continue;
                if (k % 2 == 0) PricklyPear(parent, pos, Hash(k + 777), skin, ball);
                else Tumbleweed(parent, pos, size, Hash(k + 555), skin);
            }
            // Sandstone boulders, alone or in twos and threes.
            int boulders = CountFor(half + 3f, reach, 0.25f, 24);
            for (int k = 0; k < boulders; k++)
            {
                float s = 0.5f + R() * 1.1f;
                int count = 1 + k % 3;
                // (The ones beside the first stand 0.9 s out and reach up to 1.2 s past that: the whole group keeps its room.)
                float room = s * (count > 1 ? 2.2f : 1.6f);
                if (!space.OnRing(rng, half + 3f, reach, room, out var pos, gap: 0.5f, square: half + 3f + room)) continue;
                for (int m = 0; m < count; m++)
                {
                    float sm = s * (m == 0 ? 1f : 0.45f + R() * 0.3f);
                    var off = m == 0 ? Vector3.zero : Quaternion.Euler(0f, R() * 360f, 0f) * Vector3.forward * (s * 0.9f);
                    Prop("Boulder", parent, ball, pos + off + Vector3.up * (sm * 0.25f), Quaternion.Euler(0f, R() * 360f, 0f),
                        new Vector3(sm * 1.6f, sm, sm * 1.3f), skin.westStone, false);
                }
            }
            // Sagebrush everywhere, and here and there the bones of a longhorn.
            var sage = Frozen("Sagebrush", r => SculptSagebrush(r, skin));
            int brush = CountFor(half + 2.5f, reach, 0.7f, 60, 900);
            for (int k = 0; k < brush; k++)
            {
                float s = 0.6f + R() * 0.8f;
                if (space.OnRing(rng, half + 2.5f, reach, 0.55f * s, out var p, gap: 0.2f))
                    PlaceShape(sage, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.8f + R() * 0.4f), s));
            }
            var bones = Frozen("CattleBones", r => SculptBones(r, skin));
            int skeletons = CountFor(half + 4f, reach, 0.03f, 4);
            for (int k = 0; k < skeletons; k++)
                if (space.OnRing(rng, half + 4f, reach, 1.3f, out var p, gap: 0.4f))
                    PlaceShape(bones, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.9f + R() * 0.3f));
        }

        /// <summary>The ranch, laid out round its centre (its own +Z toward the maze): corral, gate, cabin, windmill, tank, trough, wagon, barrels and hay.</summary>
        static void BuildRanch(Transform parent, Vector3 centre, Skin skin)
        {
            Vector3 W(float x, float z) => centre + RanchFace * new Vector3(x, 0f, z);
            Quaternion Yaw(float deg) => RanchFace * Quaternion.Euler(0f, deg, 0f);
            // (A shape that runs along its own +X, turned to run along a direction on the ground.)
            Quaternion Along(Vector3 dir) => RanchFace * Quaternion.LookRotation(dir) * Quaternion.Euler(0f, -90f, 0f);

            // The corral: a ring of post-and-rail fence, its gate standing open toward the yard.
            const int sections = 15;
            float chord = 2f * CorralRadius * Mathf.Sin(Mathf.PI / sections);
            var fence = Frozen("CorralFence", r => SculptCorralFence(r, skin, chord, false));
            var fenceEnd = Frozen("CorralFenceEnd", r => SculptCorralFence(r, skin, chord, true));
            for (int k = 1; k < sections; k++)
            {
                var s = CorralAt + Radial(k * Mathf.PI * 2f / sections) * CorralRadius;
                var e = CorralAt + Radial((k + 1) * Mathf.PI * 2f / sections) * CorralRadius;
                PlaceShape(fence, parent, centre + RanchFace * s, Along((e - s).normalized), Vector3.one, true);
            }
            PlaceShape(fenceEnd, parent, centre + RanchFace * (CorralAt + Radial(0f) * CorralRadius), Along(Radial(0.6f)), Vector3.one, true);   // the gate, swung open

            // The ranch gate, toward the maze, a run of fence either side of it.
            PlaceShape(Frozen("RanchGate", r => SculptRanchGate(r, skin)), parent, W(5f, 12.5f), RanchFace, Vector3.one, true);
            for (int k = 0; k < 2; k++)
            {
                PlaceShape(k == 1 ? fenceEnd : fence, parent, W(7.5f + k * chord, 12.5f + k * 0.006f) + Vector3.up * (k * 0.005f), Along(Vector3.right), Vector3.one, true);
                PlaceShape(k == 1 ? fenceEnd : fence, parent, W(2.5f - k * chord, 12.5f + k * 0.006f) + Vector3.up * (k * 0.005f), Along(Vector3.left), Vector3.one, true);
            }

            PlaceShape(Frozen("RanchCabin", r => SculptCabin(r, skin)), parent, W(6f, -6f), Yaw(-14f), Vector3.one, true);
            PlaceShape(Frozen("WindmillTower", r => SculptWindmillTower(r, skin)), parent, W(MillAt.x, MillAt.z), RanchFace, Vector3.one, true);
            PlaceShape(Frozen("WaterTank", r => SculptWaterTank(r, skin)), parent, W(-3.6f, -11.2f), Yaw(40f), Vector3.one, true);
            PlaceShape(Frozen("Trough", r => SculptTrough(r, skin)), parent, W(-8.2f, -5.4f), Yaw(8f), Vector3.one, true);
            PlaceShape(Frozen("CoveredWagon", r => SculptWagon(r, skin)), parent, W(11.6f, 4.2f), Yaw(205f), Vector3.one, true);
            PlaceShape(Frozen("Barrels", r => SculptBarrels(r, skin)), parent, W(10.8f, -4.4f), Yaw(30f), Vector3.one, true);
            var hay = Frozen("HayBales", r => SculptHay(r, skin));
            PlaceShape(hay, parent, W(11.6f, -10.6f), Yaw(-20f), Vector3.one, true);
            PlaceShape(hay, parent, W(1.7f, 8.4f), Yaw(70f), Vector3.one * 0.9f, true);
            // A dead tree by the cabin, a saguaro by the gate, sagebrush about the yard.
            PlaceShape(Frozen("Mesquite", r => SculptBareTree(r, "Mesquite1", skin.westWood, null, null, null, 8, 4.4f)), parent, W(0.4f, -12.2f), Yaw(50f), Vector3.one, true);
            Saguaro(parent, W(-1.4f, 14.2f), 4.6f, 0.3f, Hash(88), skin, ClayKit.Ball, new List<Vector3> { Vector3.forward, Vector3.back }, 1.9f, shadows: true);
            var sage = Frozen("Sagebrush", r => SculptSagebrush(r, skin));
            foreach (var (x, z, s) in new[] { (13.5f, 9.4f, 1f), (-13.5f, -3f, 1.2f), (2.4f, 1.6f, 0.8f), (14.5f, -1f, 0.9f), (-12f, 12.5f, 1.1f), (4.4f, -13.8f, 1f), (-14.6f, -11.5f, 1.3f) })
                PlaceShape(sage, parent, W(x, z), Yaw(x * 40f), Vector3.one * s);
        }

        // ---------------- Rock ----------------

        /// <summary>
        /// A mesa, about 22 m tall and 20 across (placed bigger for the horizon, smaller for a
        /// butte): a skirt of scree, a banded cliff with a ledge two thirds up, a flat top; a spire
        /// or two standing off it, and fallen rock at its foot.
        /// </summary>
        static void SculptMesa(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "Mesa" + variant);
            var rng = new System.Random(900 + variant * 31);
            float R() => (float)rng.NextDouble();
            const float H = 22f, W = 10f;
            float ax = variant == 1 ? 1.5f : variant == 2 ? 0.85f : 1.1f;
            Key M(float u, float rx, float rz, float n, float ox = 0f, float oz = 0f) => new Key(u, rx * W * ax, rz * W, null, ox, oz, n);
            sk.Sweep(skin.westButte, new[] { Vector3.zero, Vector3.up * H }, new[]
            {
                M(0f, 1.8f, 1.7f, 2.1f), M(0.14f, 1.36f, 1.3f, 2.2f), M(0.27f, 1.08f, 1.04f, 2.5f),            // the scree
                M(0.3f, 1f, 0.95f, 3.2f, 0.3f), M(0.58f, 0.97f, 0.91f, 3.2f, 0.5f, 0.3f),                      // the cliff
                M(0.61f, 0.88f, 0.82f, 3.2f, 0.4f, 0.4f), M(0.86f, 0.86f, 0.79f, 3.4f, 0.2f, 0.6f),            // a ledge, and the cliff above it
                M(0.89f, 0.78f, 0.7f, 3.4f, 0.2f, 0.5f), M(1f, 0.77f, 0.68f, 3.4f, 0.2f, 0.5f),                // the cap
            }, 20, Cap.Flat, Cap.Flat, 1.6f, false, new Vector2(5f, 0.11f));
            int spires = 2 + variant % 2;
            for (int k = 0; k < spires; k++)
            {
                float a = k * 2.3f + variant * 1.1f + R();
                var foot = new Vector3(Mathf.Cos(a) * W * ax * 1.03f, 0f, Mathf.Sin(a) * W * 1.01f);
                float h = H * (0.45f + R() * 0.4f), r = 1.6f + R() * 1.4f;
                sk.Sweep(skin.westButte, new[] { foot, foot + new Vector3(-foot.x * 0.04f, h, -foot.z * 0.04f) }, new[]
                {
                    Ke(0f, r * 2.3f, r * 2.1f, 2.2f), Ke(0.25f, r * 1.2f, r * 1.15f, 2.6f), Ke(0.3f, r, r * 0.95f, 3f),
                    Ke(0.8f, r * 0.82f, r * 0.8f, 3f), Ke(0.84f, r * 0.62f, r * 0.6f, 3f), Ke(1f, r * 0.55f, r * 0.5f, 3f),
                }, 10, Cap.Flat, Cap.Flat, 1.6f, false, new Vector2(2f, 0.11f));
            }
            for (int k = 0; k < 8; k++)
            {
                float a = R() * Mathf.PI * 2f, d = W * (1.72f + R() * 0.3f), s = 1.2f + R() * 2.2f;
                sk.Ball(skin.westStone, new Vector3(Mathf.Cos(a) * d * ax, s * 0.22f, Mathf.Sin(a) * d), new Vector3(s * 1.5f, s, s * 1.2f), Quaternion.Euler(0f, R() * 360f, 0f), 0.8f, 8, 5);
            }
            sk.Finish("Mesa", false);
        }

        /// <summary>A hoodoo (or, variant 1, a pair): a column of soft rock worn into waists and bulges, a slab of harder rock balanced on top.</summary>
        static void SculptHoodoo(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "Hoodoo" + variant);
            for (int k = 0; k <= variant; k++)
            {
                var foot = new Vector3(k * 2.6f, 0f, k * 0.9f);
                float h = k == 0 ? 9f : 6.2f, r = k == 0 ? 1.15f : 0.85f;
                var top = foot + new Vector3(0.3f - k * 0.5f, h, 0.2f);
                sk.Sweep(skin.westButte, new[] { foot, Vector3.Lerp(foot, top, 0.5f) + new Vector3(0.25f, 0f, -0.15f), top }, new[]
                {
                    Kr(0f, r * 1.9f), Kr(0.12f, r * 1.15f), Kr(0.28f, r * 1.3f), Kr(0.42f, r * 0.85f), Kr(0.58f, r * 1.05f), Kr(0.72f, r * 0.62f), Kr(0.86f, r * 0.8f), Kr(1f, r * 0.5f),
                }, 10, Cap.Flat, Cap.Flat, 0.5f, true, new Vector2(2f, 0.22f));
                sk.Ball(skin.westStone, top + Vector3.up * (r * 0.35f), new Vector3(r * 2.3f, r * 0.95f, r * 2f), Quaternion.Euler(4f, k * 50f, -6f), 0.75f, 10, 6);
            }
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.7f + variant, s = 0.5f + (k % 3) * 0.3f;
                sk.Ball(skin.westStone, new Vector3(Mathf.Cos(a) * 2.4f + variant * 1.3f, s * 0.2f, Mathf.Sin(a) * 2.2f), new Vector3(s * 1.5f, s, s * 1.2f), Quaternion.Euler(0f, k * 80f, 0f), 0.8f, 8, 5);
            }
            sk.Finish("Hoodoo", false);
        }

        /// <summary>A natural arch of red rock, ten metres across and seven high, broad at the feet and worn thin at the crown, rubble at each foot.</summary>
        static void SculptDesertArch(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "DesertArch");
            var path = Sculpt.Curve(5, new Vector3(-5f, -0.3f, 0f), new Vector3(-4.6f, 3.6f, 0.2f), new Vector3(-2.2f, 6.6f, 0f), new Vector3(2f, 6.9f, -0.2f), new Vector3(4.5f, 4.2f, 0f), new Vector3(5.2f, -0.3f, 0.1f));
            sk.Sweep(skin.westStone, path, new[] { Ke(0f, 2.3f, 1.9f, 2.6f), Ke(0.22f, 1.5f, 1.3f, 2.8f), Ke(0.5f, 1.05f, 1f, 2.8f), Ke(0.78f, 1.45f, 1.25f, 2.8f), Ke(1f, 2.4f, 2f, 2.6f) },
                10, Cap.Flat, Cap.Flat, 0.8f, true, new Vector2(2f, 0.14f));
            foreach (var (x, z, s) in new[] { (-6.6f, 0.8f, 2.4f), (-4f, -1.9f, 1.5f), (6.9f, -0.7f, 2.1f), (4.2f, 1.9f, 1.3f), (-7.6f, -1.2f, 1.1f) })
                sk.Ball(skin.westStone, new Vector3(x, s * 0.25f, z), new Vector3(s * 1.5f, s, s * 1.25f), Quaternion.Euler(0f, x * 31f, 0f), 0.8f, 8, 5);
            sk.Finish("DesertArch", false);
        }

        // ---------------- Plants and bones ----------------

        /// <summary>A yucca: a rosette of sword leaves, and a tall stalk of cream flowers from its heart.</summary>
        static void SculptYucca(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Yucca");
            for (int k = 0; k < 16; k++)
            {
                var dir = Quaternion.Euler(-(18f + (k % 4) * 17f), k * 137.5f, 0f) * Vector3.forward;
                float len = 0.85f - (k % 4) * 0.07f;
                sk.Ball(skin.westPad, Vector3.up * 0.16f + dir * (len * 0.5f), new Vector3(0.13f, 0.045f, len), Quaternion.LookRotation(dir), 1f, 6, 4);
            }
            sk.Cyl(skin.westPad, Vector3.up * 0.2f, new Vector3(0.06f, 2.1f, 0.03f), 0.045f, 0.025f, 5);
            for (int k = 0; k < 10; k++)
            {
                float a = k * 2.1f, r = 0.12f * (1f - k / 13f);
                sk.Ball(skin.westBone, new Vector3(0.05f + Mathf.Cos(a) * r, 1.3f + k * 0.09f, 0.03f + Mathf.Sin(a) * r), Vector3.one * 0.14f, null, 1f, 6, 4);
            }
            sk.Finish("Yucca", false);
        }

        /// <summary>Sagebrush: a low grey-green tuft, a few of the dimension's flowers on it.</summary>
        static void SculptSagebrush(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Sagebrush");
            for (int k = 0; k < 6; k++)
            {
                float a = k * 1.1f, d = k == 0 ? 0f : 0.26f, s = k == 0 ? 0.62f : 0.4f + (k % 3) * 0.07f;
                sk.Ball(skin.westPad, new Vector3(Mathf.Cos(a) * d, s * 0.36f, Mathf.Sin(a) * d), new Vector3(s, s * 0.8f, s), Quaternion.Euler(0f, k * 50f, 0f), 1f, 7, 4);
            }
            for (int k = 0; k < 3; k++)
                sk.Ball(skin.westFlower, new Vector3(Mathf.Cos(k * 2.2f) * 0.22f, 0.48f + (k % 2) * 0.06f, Mathf.Sin(k * 2.2f) * 0.22f), Vector3.one * 0.09f, null, 1f, 5, 3);
            sk.Finish("Sagebrush", false);
        }

        /// <summary>A longhorn's skull (facing its own +Z), its great horns sweeping out and up.</summary>
        static void LonghornSkull(Sculpt sk, Vector3 at, Quaternion rot, float s, Material bone, Material dark)
        {
            Vector3 P(float x, float y, float z) => at + rot * (new Vector3(x, y, z) * s);
            sk.Ball(bone, P(0f, 0f, 0f), new Vector3(0.3f, 0.26f, 0.34f) * s, rot, 0.8f, 8, 5);
            sk.Ball(bone, P(0f, -0.07f, 0.26f), new Vector3(0.19f, 0.16f, 0.36f) * s, rot * Quaternion.Euler(14f, 0f, 0f), 0.8f, 8, 5);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Ball(dark, P(e * 0.1f, 0.02f, 0.11f), new Vector3(0.09f, 0.1f, 0.07f) * s, rot, 1f, 6, 4);
                sk.Sweep(bone, new[] { P(e * 0.11f, 0.07f, -0.04f), P(e * 0.45f, 0.1f, -0.06f), P(e * 0.78f, 0.24f, 0f), P(e * 0.95f, 0.46f, 0.06f) },
                    new[] { Kr(0f, 0.055f * s), Kr(0.6f, 0.04f * s), Kr(1f, 0.008f * s) }, 6, Cap.Flat, Cap.Round, 0.12f, true);
            }
        }

        /// <summary>The bones of a longhorn, half buried: the skull, the spine, ribs standing out of the sand.</summary>
        static void SculptBones(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CattleBones");
            LonghornSkull(sk, new Vector3(0f, 0.14f, 0.9f), Quaternion.Euler(8f, 20f, 6f), 1f, skin.westBone, skin.westHorseDark);
            for (int k = 0; k < 5; k++)
                sk.Torus(skin.westBone, new Vector3(0f, -0.02f, -0.1f - k * 0.2f), 0.3f - k * 0.02f, 0.022f, Quaternion.Euler(90f + (k - 2) * 5f, 0f, 0f), 12, 4);
            sk.Cyl(skin.westBone, new Vector3(0f, 0.27f, 0.05f), new Vector3(0f, 0.22f, -1.05f), 0.035f, 0.025f, 5);
            sk.Finish("CattleBones", false);
        }

        // ---------------- The ranch ----------------

        /// <summary>A length of post-and-rail fence along +X from its post at the origin: three rough rails. (endPost: a post at the far end too.)</summary>
        static void SculptCorralFence(Transform root, Skin skin, float length, bool endPost)
        {
            var sk = Sculpt.Begin(root, endPost ? "CorralFenceEnd" : "CorralFence");
            sk.Cyl(skin.westWood, new Vector3(0f, -0.1f, 0f), new Vector3(0.03f, 1.5f, 0.02f), 0.085f, 0.07f, 6);
            if (endPost) sk.Cyl(skin.westWood, new Vector3(length, -0.1f, 0f), new Vector3(length - 0.02f, 1.46f, -0.02f), 0.085f, 0.07f, 6);
            for (int k = 0; k < 3; k++)
                sk.Box(skin.westWood, new Vector3(length / 2f, 0.42f + k * 0.42f, k % 2 == 0 ? 0.07f : -0.07f), new Vector3(length + 0.24f, 0.11f, 0.045f), 0.012f, Quaternion.Euler(0f, 0f, (k - 1) * 1.2f), 2, 0.5f);
            sk.Finish("CorralFence", false);
        }

        /// <summary>The ranch gate: two tall posts and a cross-pole, a sign hung on chains with a horseshoe brand, a longhorn skull above (on both faces).</summary>
        static void SculptRanchGate(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "RanchGate");
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Cyl(skin.westWood, new Vector3(e * 2.5f, -0.1f, 0f), new Vector3(e * 2.45f, 4.9f, 0f), 0.17f, 0.14f, 8);
                sk.Cyl(skin.westWood, new Vector3(e * 2.47f, 3.3f, 0f), new Vector3(e * 1.5f, 4.4f, 0f), 0.07f, 0.07f, 6);
                sk.Cyl(skin.westIron, new Vector3(e * 0.8f, 4.4f, 0f), new Vector3(e * 0.8f, 3.84f, 0f), 0.018f, 0.018f, 4);
            }
            sk.Cyl(skin.westWood, new Vector3(-3.1f, 4.45f, 0f), new Vector3(3.1f, 4.5f, 0f), 0.14f, 0.12f, 8);
            sk.Box(skin.westWood, new Vector3(0f, 3.5f, 0f), new Vector3(2.1f, 0.72f, 0.07f), 0.02f, Quaternion.Euler(0f, 0f, -2f), 2, 0.6f);
            foreach (float f in new[] { -1f, 1f })
            {
                sk.Torus(skin.westHorseDark, new Vector3(0f, 3.53f, f * 0.03f), 0.2f, 0.035f, Quaternion.Euler(90f, 0f, 0f), 12, 4);
                sk.Box(skin.westWood, new Vector3(0f, 3.3f, f * 0.045f), new Vector3(0.21f, 0.14f, 0.06f), 0.01f);                       // (the shoe's open end)
                LonghornSkull(sk, new Vector3(0f, 4.82f, f * 0.13f), Quaternion.Euler(60f, f > 0f ? 0f : 180f, 0f), 1.5f, skin.westBone, skin.westHorseDark);
            }
            sk.Finish("RanchGate", true);
        }

        /// <summary>The windmill's tower: four splayed timber legs, girts and iron cross-braces, a platform, the gearbox and its tail vane, the pump rod down to the well head. (The fan is separate: it turns.)</summary>
        static void SculptWindmillTower(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WindmillTower");
            const float top = 8.5f;
            for (int k = 0; k < 4; k++)
            {
                float sx = k % 2 == 0 ? -1f : 1f, sz = k < 2 ? -1f : 1f;
                sk.Cyl(skin.westWood, new Vector3(sx * 1.35f, -0.1f, sz * 1.35f), new Vector3(sx * 0.32f, top, sz * 0.32f), 0.075f, 0.06f, 6);
            }
            for (int level = 0; level < 4; level++)
            {
                float y0 = level * 2.1f + 0.25f, y1 = Mathf.Min(top, y0 + 2.1f);
                float w0 = Mathf.Lerp(1.35f, 0.32f, y0 / top), w1 = Mathf.Lerp(1.35f, 0.32f, y1 / top);
                for (int f = 0; f < 4; f++)
                {
                    var q = Quaternion.Euler(0f, f * 90f, 0f);
                    bool lean = (level + f) % 2 == 0;
                    sk.Cyl(skin.westWood, q * new Vector3(-w0, y0, w0), q * new Vector3(w0, y0, w0), 0.035f, 0.035f, 4);
                    sk.Cyl(skin.westIron, q * new Vector3(lean ? -w0 : w0, y0, w0), q * new Vector3(lean ? w1 : -w1, y1, w1), 0.018f, 0.018f, 4);
                }
            }
            sk.Box(skin.westWood, new Vector3(0f, top - 0.9f, 0f), new Vector3(1.5f, 0.07f, 1.5f), 0.01f);
            sk.Box(skin.westIron, new Vector3(0f, MillHub, 0.05f), new Vector3(0.36f, 0.42f, 1f), 0.05f);
            sk.Cyl(skin.westIron, new Vector3(0f, MillHub, 0.4f), new Vector3(0f, MillHub, 0.74f), 0.06f, 0.06f, 6);
            sk.Cyl(skin.westIron, new Vector3(0f, MillHub, -0.4f), new Vector3(0f, MillHub + 0.1f, -2.7f), 0.03f, 0.025f, 4);
            sk.Box(skin.westIron, new Vector3(0f, MillHub + 0.1f, -2.6f), new Vector3(0.03f, 1f, 1.3f), 0.01f);
            sk.Box(skin.westFlower, new Vector3(0f, MillHub + 0.1f, -2.6f), new Vector3(0.04f, 0.3f, 1.32f), 0.01f);                 // (a stripe of the dimension's colour on the vane)
            sk.Cyl(skin.westIron, new Vector3(0f, 0.3f, 0f), new Vector3(0f, top, 0f), 0.02f, 0.02f, 4);
            sk.Cyl(skin.westIron, new Vector3(0f, 0f, 0f), new Vector3(0f, 0.7f, 0f), 0.14f, 0.12f, 8);
            sk.Finish("WindmillTower", true);
        }

        /// <summary>The windmill's fan (facing +Z, turning about it): sixteen pitched sails between two rims, every fourth in the dimension's colour.</summary>
        static void SculptWindmillFan(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WindmillFan");
            sk.Cyl(skin.westIron, new Vector3(0f, 0f, -0.08f), new Vector3(0f, 0f, 0.14f), 0.16f, 0.1f, 8);
            const int sails = 16;
            for (int k = 0; k < sails; k++)
            {
                var turn = Quaternion.Euler(0f, 0f, k * 360f / sails);
                sk.Box(k % 4 == 0 ? skin.westFlower : skin.westIron, turn * new Vector3(0f, 1.15f, 0f), new Vector3(0.36f, 1.5f, 0.02f), 0.004f, turn * Quaternion.Euler(0f, 24f, 0f));
            }
            sk.Torus(skin.westIron, Vector3.zero, 1.85f, 0.022f, Quaternion.Euler(90f, 0f, 0f), 24, 4);
            sk.Torus(skin.westIron, Vector3.zero, 0.75f, 0.022f, Quaternion.Euler(90f, 0f, 0f), 16, 4);
            sk.Finish("WindmillFan", true);
        }

        /// <summary>A water tank on stilts: a staved tub bound with iron hoops under a tin cone, a spout.</summary>
        static void SculptWaterTank(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WaterTank");
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0f, k * 90f + 45f, 0f);
                sk.Cyl(skin.westWood, q * new Vector3(1.25f, -0.1f, 0f), q * new Vector3(1.05f, 2.7f, 0f), 0.09f, 0.08f, 6);
                sk.Cyl(skin.westWood, q * new Vector3(1.22f, 0.5f, 0f), Quaternion.Euler(0f, k * 90f + 135f, 0f) * new Vector3(1.08f, 2.3f, 0f), 0.04f, 0.04f, 4);
            }
            sk.Box(skin.westWood, new Vector3(0f, 2.75f, 0f), new Vector3(2.6f, 0.12f, 2.6f), 0.02f);
            sk.Cyl(skin.westWood, new Vector3(0f, 2.8f, 0f), new Vector3(0f, 4.9f, 0f), 1.35f, 1.45f, 16);
            foreach (float y in new[] { 3.1f, 3.85f, 4.6f })
                sk.Torus(skin.westIron, new Vector3(0f, y, 0f), Mathf.Lerp(1.35f, 1.45f, (y - 2.8f) / 2.1f) + 0.005f, 0.03f, null, 20, 4);
            sk.Cyl(skin.westIron, new Vector3(0f, 4.9f, 0f), new Vector3(0f, 5.75f, 0f), 1.62f, 0.06f, 16);
            sk.Cyl(skin.westIron, new Vector3(1.3f, 3f, 0f), new Vector3(2.1f, 2.5f, 0f), 0.05f, 0.05f, 5);
            sk.Finish("WaterTank", true);
        }

        /// <summary>A watering trough: a long plank box on two feet, brim full.</summary>
        static void SculptTrough(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Trough");
            sk.Box(skin.westWood, new Vector3(0f, 0.36f, 0f), new Vector3(2.6f, 0.46f, 0.72f), 0.03f, null, 2, 0.5f);
            sk.Box(skin.westIron, new Vector3(0f, 0.585f, 0f), new Vector3(2.4f, 0.03f, 0.54f), 0.004f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.westWood, new Vector3(e * 1.05f, 0.1f, 0f), new Vector3(0.14f, 0.26f, 0.84f), 0.01f);
            sk.Finish("Trough", true);
        }

        /// <summary>
        /// The ranch cabin (its front toward +Z): plank walls under a steep tin roof, a stone
        /// chimney at one end, a porch along the front with a bench and a barrel, a door, windows,
        /// and a hitching rail before it.
        /// </summary>
        static void SculptCabin(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "RanchCabin");
            sk.Box(skin.westWood, new Vector3(0f, 1.35f, 0f), new Vector3(5.2f, 2.7f, 4f), 0.03f, null, 2, 0.45f);
            // (The gables: a square beam on its edge along the ridge, its lower half inside the walls.)
            sk.Box(skin.westWood, new Vector3(0f, 2.7f, 0f), new Vector3(5.2f, 2.8f, 2.8f), 0.02f, Quaternion.Euler(45f, 0f, 0f), 2, 0.45f);
            foreach (float f in new[] { -1f, 1f })
            {
                var n = new Vector3(0f, 0.7071f, f * 0.7071f); var down = new Vector3(0f, -0.7071f, f * 0.7071f);
                sk.Box(skin.westIron, new Vector3(0f, 3.69f, f * 0.99f) + n * 0.05f + down * 0.28f, new Vector3(5.8f, 0.07f, 3.36f), 0.01f, Quaternion.Euler(f * 45f, 0f, 0f));
            }
            sk.Cyl(skin.westIron, new Vector3(-2.95f, 4.74f, 0f), new Vector3(2.95f, 4.74f, 0f), 0.07f, 0.07f, 6);
            // The chimney.
            sk.Box(skin.westStone, new Vector3(-2.95f, 2.7f, -0.6f), new Vector3(0.9f, 5.4f, 0.9f), 0.06f);
            sk.Box(skin.westStone, new Vector3(-2.95f, 5.45f, -0.6f), new Vector3(1.08f, 0.16f, 1.08f), 0.03f);
            // The porch.
            sk.Box(skin.westWood, new Vector3(0f, 0.08f, 2.85f), new Vector3(5.2f, 0.16f, 1.7f), 0.02f, null, 2, 0.45f);
            foreach (float x in new[] { -2.45f, 0.5f, 2.45f }) sk.Cyl(skin.westWood, new Vector3(x, 0.16f, 3.55f), new Vector3(x, 2.4f, 3.55f), 0.07f, 0.07f, 6);
            sk.Box(skin.westIron, new Vector3(0f, 2.62f, 2.95f), new Vector3(5.7f, 0.06f, 2.1f), 0.01f, Quaternion.Euler(14f, 0f, 0f));
            // The door and its knob; windows, each with a cross of glazing bars.
            sk.Box(skin.westHorse, new Vector3(-0.9f, 1.13f, 2.02f), new Vector3(0.95f, 1.95f, 0.08f), 0.02f);
            sk.Ball(skin.westFlowerHeart, new Vector3(-0.58f, 1.1f, 2.08f), Vector3.one * 0.08f, null, 1f, 6, 4);
            void Window(Vector3 c, Quaternion face)
            {
                sk.Box(skin.westHorseDark, c, new Vector3(0.9f, 0.8f, 0.06f), 0.01f, face);
                sk.Box(skin.westBone, c + face * new Vector3(0f, 0f, 0.02f), new Vector3(0.96f, 0.06f, 0.06f), 0.01f, face);
                sk.Box(skin.westBone, c + face * new Vector3(0f, 0f, 0.02f), new Vector3(0.06f, 0.86f, 0.06f), 0.01f, face);
                sk.Box(skin.westWood, c + face * new Vector3(0f, -0.46f, 0.05f), new Vector3(1.06f, 0.07f, 0.14f), 0.01f, face);
            }
            Window(new Vector3(1.35f, 1.5f, 2.01f), Quaternion.identity);
            Window(new Vector3(2.61f, 1.5f, -0.3f), Quaternion.Euler(0f, 90f, 0f));
            Window(new Vector3(0.6f, 1.5f, -2.01f), Quaternion.Euler(0f, 180f, 0f));
            // A bench and a barrel on the porch; the hitching rail.
            sk.Box(skin.westWood, new Vector3(1.4f, 0.6f, 2.3f), new Vector3(1.5f, 0.07f, 0.4f), 0.01f);
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.westWood, new Vector3(1.4f + e * 0.65f, 0.37f, 2.3f), new Vector3(0.07f, 0.44f, 0.36f), 0.01f);
            Barrel(sk, new Vector3(-2.1f, 0.16f, 2.6f), Quaternion.identity, skin);
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.westWood, new Vector3(e * 1.3f, -0.1f, 4.7f), new Vector3(e * 1.3f, 1.05f, 4.7f), 0.07f, 0.06f, 6);
            sk.Cyl(skin.westWood, new Vector3(-1.6f, 0.98f, 4.7f), new Vector3(1.6f, 1f, 4.7f), 0.05f, 0.05f, 6);
            sk.Finish("RanchCabin", true);
        }

        /// <summary>A barrel standing at "foot" (its own +Y up, turned by "up"): bulging staves, two iron hoops.</summary>
        static void Barrel(Sculpt sk, Vector3 foot, Quaternion up, Skin skin)
        {
            sk.Sweep(skin.westWood, new[] { foot, foot + up * Vector3.up * 0.86f }, new[] { Kr(0f, 0.27f), Kr(0.5f, 0.335f), Kr(1f, 0.27f) }, 10, Cap.Flat, Cap.Flat, 0.15f, true, new Vector2(3f, 1f));
            foreach (float u in new[] { 0.22f, 0.78f })
                sk.Torus(skin.westIron, foot + up * Vector3.up * (0.86f * u), 0.315f, 0.02f, up, 12, 4);
        }

        /// <summary>A wagon wheel standing in the X-Y plane at c: a wooden rim, a hub, eight spokes.</summary>
        static void WagonWheel(Sculpt sk, Vector3 c, float radius, Skin skin)
        {
            sk.Torus(skin.westWood, c, radius, 0.05f, Quaternion.Euler(90f, 0f, 0f), 16, 5);
            sk.Cyl(skin.westIron, c + Vector3.back * 0.09f, c + Vector3.forward * 0.09f, 0.09f, 0.09f, 6);
            for (int k = 0; k < 8; k++)
            {
                var d = Quaternion.Euler(0f, 0f, k * 45f) * Vector3.up;
                sk.Cyl(skin.westWood, c + d * 0.07f, c + d * radius, 0.028f, 0.028f, 4);
            }
        }

        /// <summary>A covered wagon (its front toward +X): a plank bed under a canvas bonnet, on four spoked wheels (the back pair bigger), a seat, a water barrel on its side, its pole on the ground.</summary>
        static void SculptWagon(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CoveredWagon");
            sk.Box(skin.westWood, new Vector3(0f, 1.14f, 0f), new Vector3(3.3f, 0.6f, 1.36f), 0.03f, null, 2, 0.5f);
            sk.Ball(skin.westBone, new Vector3(-0.1f, 1.4f, 0f), new Vector3(3.3f, 2.9f, 1.5f), null, 0.5f, 14, 7, 0f, 90f);
            foreach (float e in new[] { -1f, 1f })
            {
                WagonWheel(sk, new Vector3(1.15f, 0.55f, e * 0.84f), 0.55f, skin);
                WagonWheel(sk, new Vector3(-1.05f, 0.7f, e * 0.84f), 0.7f, skin);
            }
            sk.Cyl(skin.westIron, new Vector3(1.15f, 0.55f, -0.84f), new Vector3(1.15f, 0.55f, 0.84f), 0.04f, 0.04f, 5);
            sk.Cyl(skin.westIron, new Vector3(-1.05f, 0.7f, -0.84f), new Vector3(-1.05f, 0.7f, 0.84f), 0.04f, 0.04f, 5);
            sk.Box(skin.westWood, new Vector3(1.75f, 1.62f, 0f), new Vector3(0.42f, 0.07f, 1.3f), 0.01f);
            sk.Box(skin.westWood, new Vector3(1.85f, 1.2f, 0f), new Vector3(0.07f, 0.7f, 1.3f), 0.01f, Quaternion.Euler(0f, 0f, -14f));
            sk.Cyl(skin.westWood, new Vector3(1.6f, 0.62f, 0f), new Vector3(4.3f, 0.1f, 0.25f), 0.05f, 0.04f, 5);
            Barrel(sk, new Vector3(-0.3f, 1.1f, 0.95f), Quaternion.identity, skin);
            sk.Finish("CoveredWagon", true);
        }

        /// <summary>Two barrels standing, one on its side, and a crate.</summary>
        static void SculptBarrels(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "Barrels");
            Barrel(sk, Vector3.zero, Quaternion.identity, skin);
            Barrel(sk, new Vector3(0.72f, 0f, 0.2f), Quaternion.Euler(0f, 40f, 0f), skin);
            Barrel(sk, new Vector3(-0.2f, 0.33f, 1f), Quaternion.Euler(0f, 0f, -90f), skin);
            sk.Box(skin.westWood, new Vector3(1.5f, 0.35f, -0.5f), new Vector3(0.7f, 0.7f, 0.7f), 0.02f, Quaternion.Euler(0f, 20f, 0f), 2, 0.8f);
            sk.Finish("Barrels", true);
        }

        /// <summary>A stack of five hay bales, each bound with twine.</summary>
        static void SculptHay(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "HayBales");
            foreach (var (x, y, z, yaw) in new[] { (0f, 0.26f, 0f, 0f), (1.2f, 0.26f, 0.05f, 4f), (0.6f, 0.26f, 0.68f, -3f), (0.55f, 0.78f, 0.3f, 8f), (2f, 0.26f, 0.9f, 60f) })
            {
                var q = Quaternion.Euler(0f, yaw, 0f); var c = new Vector3(x, y, z);
                sk.Box(skin.westHorsePale, c, new Vector3(1.1f, 0.5f, 0.58f), 0.06f, q);
                foreach (float e in new[] { -1f, 1f }) sk.Box(skin.westHorse, c + q * new Vector3(e * 0.3f, 0f, 0f), new Vector3(0.03f, 0.52f, 0.6f), 0.005f, q);
            }
            sk.Finish("HayBales", true);
        }

        // ---------------- Out on the range ----------------

        /// <summary>
        /// An old mine (its mouth toward +Z): a timber-framed adit into a mound of rock, rails
        /// running out of it, an ore cart on them with gold glinting in its load, a lantern on
        /// the frame, a pick leaning by it.
        /// </summary>
        static void SculptMine(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "MineAdit");
            sk.Ball(skin.westStone, new Vector3(0f, 1f, -3.6f), new Vector3(11.5f, 7.6f, 8.4f), null, 0.8f, 14, 8, -20f, 90f);
            sk.Ball(skin.westStone, new Vector3(-4.2f, 0.5f, -1.6f), new Vector3(5.4f, 4.4f, 4.6f), Quaternion.Euler(0f, 30f, 0f), 0.8f, 10, 6, -20f, 90f);
            sk.Ball(skin.westStone, new Vector3(4.4f, 0.4f, -2f), new Vector3(4.8f, 3.6f, 4.2f), Quaternion.Euler(0f, -20f, 0f), 0.8f, 10, 6, -20f, 90f);
            // The adit: the dark of the tunnel in a frame of timbers.
            sk.Box(skin.westHorseDark, new Vector3(0f, 1.05f, 0.15f), new Vector3(2f, 2.1f, 1f), 0.02f);
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.westWood, new Vector3(e * 1.12f, -0.1f, 0.7f), new Vector3(e * 1.02f, 2.3f, 0.7f), 0.13f, 0.12f, 6);
            sk.Cyl(skin.westWood, new Vector3(-1.45f, 2.36f, 0.7f), new Vector3(1.45f, 2.4f, 0.7f), 0.14f, 0.13f, 6);
            sk.Box(skin.westWood, new Vector3(0f, 2.75f, 0.72f), new Vector3(1.5f, 0.3f, 0.05f), 0.01f, Quaternion.Euler(0f, 0f, 4f), 2, 0.6f);   // a board nailed over it (its warning long worn away)
            sk.Cyl(skin.westIron, new Vector3(1.02f, 2.1f, 0.75f), new Vector3(1.02f, 2.1f, 1.15f), 0.02f, 0.02f, 4);
            Lantern(sk, new Vector3(1.02f, 1.82f, 1.12f), 0.8f, skin.westIron, skin.westFlowerHeart);
            // The rails and their sleepers; the cart.
            foreach (float e in new[] { -1f, 1f }) sk.Box(skin.westIron, new Vector3(e * 0.38f, 0.1f, 4f), new Vector3(0.06f, 0.08f, 7.4f), 0.01f);
            for (int k = 0; k < 11; k++) sk.Box(skin.westWood, new Vector3(0f, 0.04f, 0.7f + k * 0.66f), new Vector3(1.2f, 0.08f, 0.18f), 0.01f, Quaternion.Euler(0f, (k % 3 - 1) * 3f, 0f));
            var cart = new Vector3(0f, 0f, 5.2f);
            sk.Box(skin.westIron, cart + new Vector3(0f, 0.66f, 0f), new Vector3(0.96f, 0.62f, 1.3f), 0.04f);
            foreach (float e in new[] { -1f, 1f })
            foreach (float f in new[] { -1f, 1f })
                sk.Cyl(skin.westIron, cart + new Vector3(e * 0.34f, 0.3f, f * 0.4f), cart + new Vector3(e * 0.44f, 0.3f, f * 0.4f), 0.17f, 0.17f, 8);
            for (int k = 0; k < 7; k++)
                sk.Ball(k % 3 == 1 ? skin.westFlowerHeart : skin.westStone, cart + new Vector3((k % 3 - 1) * 0.26f, 1f + (k % 2) * 0.1f, (k / 3 - 1) * 0.36f), Vector3.one * (k % 3 == 1 ? 0.2f : 0.36f), Quaternion.Euler(k * 40f, k * 70f, 0f), 0.7f, 6, 4);
            // A pick against the frame.
            sk.Cyl(skin.westWood, new Vector3(-1.5f, 0f, 1.1f), new Vector3(-1.25f, 1.1f, 0.85f), 0.03f, 0.03f, 5);
            sk.Sweep(skin.westIron, new[] { new Vector3(-1.62f, 0.98f, 0.95f), new Vector3(-1.25f, 1.12f, 0.85f), new Vector3(-0.88f, 0.98f, 0.9f) }, new[] { Kr(0f, 0.01f), Kr(0.5f, 0.04f), Kr(1f, 0.01f) }, 5, Cap.Round, Cap.Round, 0.1f, true);
            sk.Finish("MineAdit", true);
        }

        /// <summary>A cowboy camp: a canvas tent, a ring of stones round a fire with a coffee pot beside it, a log to sit on, a bedroll.</summary>
        static void SculptCamp(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "CowboyCamp");
            foreach (float f in new[] { -1f, 1f })
                sk.Box(skin.westBone, new Vector3(0f, 0.78f, f * 0.56f - 1.2f), new Vector3(2.7f, 0.04f, 1.95f), 0.01f, Quaternion.Euler(f * 54f, 0f, 0f));
            sk.Cyl(skin.westWood, new Vector3(-1.5f, 1.58f, -1.2f), new Vector3(1.5f, 1.58f, -1.2f), 0.04f, 0.04f, 5);
            foreach (float e in new[] { -1f, 1f }) sk.Cyl(skin.westWood, new Vector3(e * 1.4f, 0f, -1.2f), new Vector3(e * 1.4f, 1.6f, -1.2f), 0.04f, 0.04f, 5);
            // The fire.
            var fire = new Vector3(0.2f, 0f, 1.9f);
            for (int k = 0; k < 8; k++)
                sk.Ball(skin.westStone, fire + Radial(k * Mathf.PI / 4f) * 0.52f + Vector3.up * 0.06f, new Vector3(0.3f, 0.2f, 0.24f), Quaternion.Euler(0f, k * 45f, 0f), 0.8f, 6, 4);
            for (int k = 0; k < 3; k++)
            {
                var d = Radial(k * 2.1f + 0.4f);
                sk.Cyl(skin.westWood, fire + d * 0.4f + Vector3.up * 0.06f, fire - d * 0.1f + Vector3.up * 0.3f, 0.06f, 0.05f, 5);
                sk.Cyl(skin.westFlowerHeart, fire + d * 0.08f + Vector3.up * 0.1f, fire + d * 0.03f + Vector3.up * (0.62f + k * 0.14f), 0.13f, 0.005f, 6);   // a flame
            }
            sk.Cyl(skin.westIron, fire + new Vector3(0.8f, 0f, 0.2f), fire + new Vector3(0.8f, 0.24f, 0.2f), 0.1f, 0.07f, 8);                                // the coffee pot
            sk.Cyl(skin.westIron, fire + new Vector3(0.88f, 0.14f, 0.2f), fire + new Vector3(1f, 0.24f, 0.2f), 0.02f, 0.012f, 4);
            sk.Cyl(skin.westWood, new Vector3(-1.9f, 0.2f, 2.3f), new Vector3(-0.9f, 0.2f, 3.3f), 0.2f, 0.18f, 8);                                          // a log to sit on
            sk.Cyl(skin.westHorse, new Vector3(1.6f, 0.15f, 2.9f), new Vector3(2.3f, 0.15f, 2.6f), 0.15f, 0.15f, 8);                                        // a bedroll
            sk.Finish("CowboyCamp", true);
        }

        /// <summary>Boot Hill: a low mound with half a dozen graves on it, wooden crosses and headboards leaning this way and that, stones heaped on each; a hat left on one cross.</summary>
        static void SculptBootHill(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "BootHill");
            sk.Ball(skin.westSand, new Vector3(0f, -0.05f, 0f), new Vector3(8.6f, 1.5f, 7f), null, 1f, 16, 5, 0f, 90f);
            float Height(float x, float z) => 0.75f * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / 18.5f - z * z / 12.25f)) - 0.07f;
            var graves = new[] { (-2.3f, 0.6f), (-0.8f, 1.1f), (0.8f, 0.9f), (2.3f, 0.3f), (-1.5f, -1.2f), (0.4f, -1.4f) };
            for (int k = 0; k < graves.Length; k++)
            {
                var (x, z) = graves[k];
                var foot = new Vector3(x, Height(x, z), z);
                var lean = Quaternion.Euler((k % 3 - 1) * 6f, (k * 37) % 30 - 15f, (k % 2 * 2 - 1) * 7f);
                if (k % 3 == 2)
                    sk.Box(skin.westWood, foot + lean * new Vector3(0f, 0.36f, 0f), new Vector3(0.46f, 0.8f, 0.05f), 0.02f, lean, 2, 0.8f);          // a headboard
                else
                {
                    sk.Box(skin.westWood, foot + lean * new Vector3(0f, 0.5f, 0f), new Vector3(0.09f, 1.1f, 0.06f), 0.01f, lean, 2, 0.8f);
                    sk.Box(skin.westWood, foot + lean * new Vector3(0f, 0.74f, 0.01f), new Vector3(0.6f, 0.09f, 0.06f), 0.01f, lean, 2, 0.8f);
                }
                sk.Ball(skin.westStone, foot + new Vector3(0f, 0.02f, 0.95f), new Vector3(0.8f, 0.34f, 1.7f), null, 0.85f, 8, 4);
                if (k == 1)
                {
                    var top = foot + lean * new Vector3(0f, 1.07f, 0f);
                    sk.Ball(skin.westHorse, top, new Vector3(0.5f, 0.04f, 0.44f), lean * Quaternion.Euler(0f, 0f, 12f), 1f, 10, 3);
                    sk.Ball(skin.westHorse, top + Vector3.up * 0.07f, new Vector3(0.24f, 0.2f, 0.26f), lean * Quaternion.Euler(0f, 0f, 12f), 0.8f, 8, 5);
                }
            }
            sk.Finish("BootHill", true);
        }

        /// <summary>A telegraph pole: a cross-arm with two insulators, and (span above 0) its two wires sagging away to the next pole along +Z.</summary>
        static void SculptTelegraphPole(Transform root, Skin skin, float span)
        {
            var sk = Sculpt.Begin(root, span > 0f ? "TelegraphPole" : "TelegraphPoleEnd");
            sk.Cyl(skin.westWood, new Vector3(0f, -0.1f, 0f), new Vector3(0.05f, 6.6f, 0f), 0.12f, 0.085f, 6);
            sk.Box(skin.westWood, new Vector3(0.04f, 6.1f, 0f), new Vector3(1.5f, 0.1f, 0.1f), 0.01f);
            foreach (float e in new[] { -1f, 1f })
            {
                sk.Cyl(skin.westBone, new Vector3(0.04f + e * 0.6f, 6.15f, 0f), new Vector3(0.04f + e * 0.6f, 6.3f, 0f), 0.04f, 0.03f, 5);
                if (span <= 0f) continue;
                const int parts = 6;
                for (int k = 0; k < parts; k++)
                {
                    float t0 = k / (float)parts, t1 = (k + 1) / (float)parts;
                    sk.Cyl(skin.westHorseDark, new Vector3(0.04f + e * 0.6f, 6.27f - 2.4f * t0 * (1f - t0), t0 * span), new Vector3(0.04f + e * 0.6f, 6.27f - 2.4f * t1 * (1f - t1), t1 * span), 0.012f, 0.012f, 3);
                }
            }
            sk.Finish("TelegraphPole", false);
        }

        /// <summary>A vulture soaring (its beak toward +Z): broad wings held in a shallow V, the flight feathers spread like fingers at their tips, a fanned tail, a bald head in a pale ruff.</summary>
        static void SculptVulture(Transform root, Skin skin, int seed = 0)
        {
            var sk = Sculpt.Begin(root, "Vulture");
            Material dark = skin.westHorseDark;
            sk.Ball(dark, Vector3.zero, new Vector3(0.36f, 0.3f, 0.85f), null, 1f, 8, 5);
            sk.Ball(skin.westBone, new Vector3(0f, 0.03f, 0.36f), new Vector3(0.26f, 0.22f, 0.2f), null, 1f, 8, 4);
            sk.Ball(skin.westStone, new Vector3(0f, -0.02f, 0.52f), new Vector3(0.14f, 0.14f, 0.2f), null, 1f, 6, 4);
            sk.Cyl(skin.westBone, new Vector3(0f, -0.04f, 0.6f), new Vector3(0f, -0.1f, 0.7f), 0.03f, 0.008f, 4);
            for (int f = 0; f < 5; f++)
            {
                var q = Quaternion.Euler(0f, (f - 2) * 13f, 0f);
                sk.Box(dark, q * new Vector3(0f, 0f, -0.62f), new Vector3(0.12f, 0.02f, 0.5f), 0.008f, q);
            }
            sk.Finish("Vulture", false);
            // The wings, hinged at the shoulders: it mostly soars, with a few slow, heavy beats now and then (WingBeat).
            var wings = new Transform[2];
            foreach (float e in new[] { -1f, 1f })
            {
                var shoulder = new Vector3(e * 0.12f, 0f, 0f);
                var wing = new GameObject(e < 0f ? "WingL" : "WingR").transform;
                wing.SetParent(root, false);
                wing.localPosition = shoulder;
                var ws = Sculpt.Begin(wing, e < 0f ? "VultureWingL" : "VultureWingR");
                var inner = Quaternion.Euler(0f, 0f, e * 13f);
                ws.Box(dark, inner * new Vector3(e * 0.62f, 0f, 0f) - shoulder, new Vector3(1.1f, 0.05f, 0.58f), 0.02f, inner);
                var wrist = inner * new Vector3(e * 1.15f, 0f, 0f);
                var outer = Quaternion.Euler(0f, e * -8f, e * 22f);
                ws.Box(dark, wrist + outer * new Vector3(e * 0.5f, 0f, -0.02f) - shoulder, new Vector3(1f, 0.04f, 0.5f), 0.02f, outer);
                for (int f = 0; f < 5; f++)
                {
                    var q = outer * Quaternion.Euler(0f, e * (-34f + f * 17f), 0f);
                    ws.Box(dark, wrist + outer * new Vector3(e * 0.98f, 0f, 0f) + q * new Vector3(e * 0.26f, 0f, 0f) - shoulder, new Vector3(0.55f, 0.02f, 0.1f), 0.008f, q);
                }
                ws.Finish(e < 0f ? "VultureWingL" : "VultureWingR", false);
                wings[e < 0f ? 0 : 1] = wing;
            }
            var beat = root.gameObject.AddComponent<WingBeat>();
            beat.left = wings[0]; beat.right = wings[1]; beat.seed = seed;
            beat.rate = 1.3f; beat.swing = 26f; beat.flapFor = new Vector2(1.2f, 2.6f); beat.soarFor = new Vector2(5f, 12f);
        }
    }
}
