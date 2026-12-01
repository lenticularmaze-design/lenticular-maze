using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    /// <summary>
    /// Builds a universe's maze geometry at runtime: floor and walls, plus (in castle style)
    /// battlements, round towers, banners and painted grounds. Walls keep their colliders (the
    /// camera uses them); decoration has none.
    /// </summary>
    public static partial class MazeGeometry
    {
        /// <summary>Materials for one universe.</summary>
        [System.Serializable]
        public class Skin
        {
            public Material wall, floor, plainGrounds;                    // plain style
            public Material castleStone, castleTower, castleFloor;        // castle style
            public Material castleGrounds, banner1, banner2;
            // Castle countryside (watercolour, washed from the palette): villages, stables, fields, roads
            public Material castleThatch, castlePlaster, castleTimber, castleRoad, castleWheat, castleCrop, castleSoil, castleLeaf, castleHorse, castleHorseGrey, castleHorseDark;   // (the horses: a bay coat, a grey coat, and mane, tail and hooves)
            // The castle gates: the guards' gilded armour, cloth and plume, the door's oak and iron, its stone arch, the halberds' steel
            public Material castleGold, castleGoldDark, castleGuardCloth, castleGuardPlume, castleIron, castleSteel, castleDoor, castleGateStone;
            public Material pit;                                          // Master holes
            // Neon City (night cyberpunk downtown)
            public Material neonFacade, neonStreet, neonCurb, neonGrounds;
            public Material neonTube, neonSign, neonWindow, neonShutter, neonTower, neonBeacon, neonLine;
            // Haunted House (claymation)
            public Material hauntWall, hauntFloor, hauntPost, hauntFrame, hauntCanvas, hauntIron, hauntWax, hauntFlame;
            public Material hauntWeb, hauntMud, hauntBark, hauntStone;
            public Material hauntGhost, hauntPumpkin;                          // the graveyard's ghosts and wisps (the dimension's colour), and its pumpkins
            public Material hauntSiding, hauntGlass, hauntShutter;            // the house's outside walls
            // Wisp Woods (misty night forest)
            public Material woodsHedge, woodsFloor, woodsGrounds, woodsBark, woodsCanopy, woodsStem, woodsVine;
            public Material woodsGlow, woodsMote;
            // Enchanted Forest (evergreens, flowers and mushrooms at golden dusk)
            public Material fairyHedge, fairyFloor, fairyGrounds, fairyBark, fairyNeedles, fairyNeedlesDark;
            public Material fairyPetal, fairyCap, fairySpot, fairyStem, fairyCentre, fairyLeaf, fairyFirefly;
            public Material fairyDeer, fairyDeerDark, fairyUnicorn;            // the deer in the glades, and the unicorn
            // Wild West (desert canyon: cacti, tumbleweeds, buttes)
            public Material westRock, westSand, westGrounds, westButte, westCactus, westPad, westFlower, westFlowerHeart, westTumble, westStone;
            public Material westWood, westHorse, westHorsePale, westHorseDark, westBone, westIron; // the ranch: timber, mustangs, bone and canvas, ironwork
            // Space Station (an advanced station's interior, out in space)
            public Material spaceWall, spaceFloor, spaceDeck, spaceStrip, spaceTrim, spaceScreen, spacePipe, spaceStars, spacePlanet, spaceSolar, spaceModule;
            public Material spaceArmor, spaceHazard, spaceWindow;                              // the station's outside walls
            public Material spaceSuit, spaceVisor, spaceRock;                  // spacewalkers, and the asteroids
            // Vampiric (a Transylvanian castle's interior)
            // Raceway (a racetrack: catch fences over low safety barriers, grandstands outside)
            public Material raceBarrier, raceFence, raceAsphalt, raceGrass, raceKerb, racePost, raceStand, raceCrowd, raceRoof, raceLight;
            public Material vampWall, vampFloor, vampGrounds, vampRug, vampWood, vampVelvet, vampIron, vampGilt, vampCanvas, vampWax, vampMoon, vampMountain, vampCrag, vampBat, vampBatWing, vampBatEye;
            public Material vampOuter, prisonOuter;                                         // the castle's and cell block's outside walls
            public Material vampMoonHalo, vampMoor, vampPine, vampSnow;                     // the castle's estate: the moon's halo, the moor, pines, snow on the peaks
            public Material raceRed, raceBlue, raceYellow, raceOrange, raceTyre, raceGlass, raceHill, raceTent, raceGravel;   // race day round the circuit
            // Prison Break (a cell block at night: cinder-block walls, steel-plate floor, barred cell doors)
            public Material prisonBars, prisonStripe;                                       // in the dimension's colour
            public Material prisonWall, prisonPaint, prisonFloor, prisonSteel, prisonMattress, prisonDark, prisonLamp;
            public Material prisonConcrete, prisonYard, prisonWire, prisonBeam, prisonGlass;
            public Material prisonSea, prisonRock;                                          // the island: the night sea round it, its rock
            // Other Worldly (an alien planet: violet rock, glowing vegetation in the dimension's colour)
            public Material alienRock, alienPlant, alienGlow, alienCrystal;                  // tinted by the dimension's colour
            public Material alienSoil, alienGrounds, alienStalk, alienSpire, alienPlanet, alienRing, alienMoon;
            // Battlefield (a muddy tank battlefield: makeshift barriers, razor wire, wrecks)
            public Material battleFlag, battlePaint;                                          // in the dimension's colour
            public Material battleMud, battleGrounds, battleSandbag, battleConcrete, battleSheet, battleWood, battleSteel, battleWire;
            public Material battleWater, battleRubber, battleDrum, battleCrate, battleWreck, battleSmoke, battleBark;
            public Material battleOlive, battleCanvas, battleBrick, battleFlash;            // the front line: olive drab, canvas, the ruins' brick, the guns' flash
            // Hydro Race (a powerboat race course on open water)
            public Material hydroMark;                                                         // in the dimension's colour
            public Material hydroWater, hydroWhite, hydroRope, hydroWood, hydroRubber, hydroSand, hydroGrass;
            public Material hydroPalm, hydroLeaf, hydroHull, hydroGlass, hydroRed, hydroLamp, hydroFoam;
            public Material hydroRoof, hydroCliff;                                          // the far shore: the harbour town's roofs, the cliffs
            // Colosseum (a Roman amphitheatre: the maze on the arena sand, cheering crowds all round)
            public Material arenaBanner, arenaPaint;                                           // in the dimension's colour
            public Material arenaWall, arenaSand, arenaMarble, arenaSeat, arenaStone, arenaBronze, arenaIron;
            public Material arenaWood, arenaClay, arenaFire, arenaFireCore, arenaDark, arenaCanvas, arenaCrowd;
            // Construction Site (barriers, hoarding, cones and caution tape on a dusty building site)
            public Material ddColor, ddPapel, ddGlow;                                          // Día de los Muertos, in the dimension's colour
            public Material ddWall, ddEarth, ddStone, ddPetals, ddMarigold, ddClay, ddWax, ddIron, ddWood, ddBone, ddPhoto, ddBread, ddLeaf;
            public Material ddSpiritGround, ddBridge, ddAlebrije, ddAlebrije2, ddAlebrije3, ddCloth, ddDark, ddFlame, ddSparks;
            public Material[] ddTowers;
            public Material gwColor, gwDoor, gwLantern, gwFlag;                                // Great Wall, in the dimension's colour
            public Material gwFloor, gwMarble, gwRoof, gwBeam, gwBrick, gwStone, gwGold, gwDark, gwWood, gwLattice, gwScroll, gwPorcelain, gwBronze;
            public Material gwGrass, gwPine, gwLeaf, gwBamboo, gwBambooLeaf, gwBark, gwBlossom, gwRock, gwPandaWhite, gwPandaBlack, gwPaper;
            public Material labColor, labMeander;                                              // The Labyrinth, in the dimension's colour
            public Material labWall, labFloor, labOuter, labGround, labDark, labStone, labFresco, labBone, labOlive, labBark, labCypress, labSea, labMountain, labThread, labGold;
            public Material labIron, labSteel, labLeather;   // (the Minotaur's war axe on the walls: dark iron, bright steel edges, a leather grip)
            public Material labSand, labHill, labSail, labHide, labSun, labSunHalo, labSnow;         // ...and the country round the palace (MazeGeometryKnossos.cs)
            public Material pitchColor, pitchLed;                                              // in the dimension's colour (cel-shaded)
            public Material pitchGrass, pitchLine, pitchNet, pitchGoalNet, pitchCord, pitchPost, pitchBoard, pitchSeat, pitchConcrete;
            public Material pitchSteel, pitchRoof, pitchGlass, pitchLight, pitchScreen, pitchCrowd, pitchBall, pitchDark;
            public Material pitchBallBlack, pitchBallSeam;   // (the balls are the Footballer's: pitchBall is their white)
            public Material pitchPlaza, pitchSkinTone, pitchBark, pitchLeaf;
            public Material siteColor, sitePaint, siteTape;                                    // in the dimension's colour
            public Material siteDirt, siteGravel, siteConcrete, siteFence, siteSteel, siteRust, siteWood;
            public Material siteWhite, siteRubber, siteSign, siteLamp, sitePipe, siteGlass;
            public Material siteFacadeA, siteFacadeB, siteFacadeC;                          // the city round the site: building fronts
        }

        /// <summary>Makes one floor, wall or pier piece (a plain box, or a clay slab).</summary>
        public delegate void PieceMaker(string name, Transform parent, Vector3 position, Vector3 size, Material mat, bool castShadows);

        // Meshes built for the clay pieces, freed when the maze is rebuilt.
        static readonly List<Mesh> s_meshes = new List<Mesh>();

        /// <summary>Free the generated clay meshes (call before rebuilding every dimension).</summary>
        public static void ReleaseGeneratedMeshes()
        {
            foreach (var m in s_meshes)
                if (m != null) Object.Destroy(m);
            s_meshes.Clear();
            // (The Colosseum's stands and crowd are kept: they only change with the maze's size. See AddArena.)
        }

        public static void BuildPlain(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.wall, skin.floor, wallHeight, wallThickness, skin.pit);

            // Grounds outside the maze, in a colour that contrasts with the walls.
            if (skin.plainGrounds != null)
            {
                Decor("Grounds", parent, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.plainGrounds);
                FarGround(parent, maze, skin.plainGrounds);
            }
        }

        static Vector3 GroundsSize(MazeLayout maze)
        {
            float s = Mathf.Max(240f, maze.size * maze.cellSize * 5f);
            return new Vector3(s, 0.2f, s);
        }

        /// <summary>
        /// The ground carried on, under the grounds, far past them: the home screen's camera circles high over the maze and
        /// on a big one sees the ground out to about 8 times the maze's half-width (12.6 times on a 32:9 screen), where the
        /// grounds have ended. So no empty backdrop ever shows past the edge of the world (the user's rule, 2026-11-27).
        /// Just under the grounds, so it only shows past their edge; out there the fog has it. (tile: world-mapped, metres a
        /// repeat, as the grounds are; 0 for a plain one.)
        /// </summary>
        static void FarGround(Transform parent, MazeLayout maze, Material mat, float tile = 0f)
        {
            if (mat == null) return;
            float s = (maze.HalfExtent * 14f + 60f) * 2f;
            var pos = new Vector3(0f, -0.2f, 0f); var size = new Vector3(s, 0.2f, s);   // (its top 5 cm under the grounds')
            if (tile > 0f) WorldUVSlab("FarGrounds", parent, pos, size, mat, tile);
            else Decor("FarGrounds", parent, pos, size, mat);
        }

        public static void BuildCastle(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.castleStone, skin.castleFloor, wallHeight, wallThickness, skin.pit);

            var decor = new GameObject("CastleDecor").transform;
            decor.SetParent(parent, false);
            float h = wallHeight;
            float t = wallThickness;

            // Grounds: a wide painted field just below the castle floor, out to the horizon.
            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.castleGrounds);
            FarGround(decor, maze, skin.castleGrounds);

            // Battlements along the top of every wall, and banners on some walls.
            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                float length = maze.cellSize + t;
                for (int k = -1; k <= 1; k++)
                {
                    var along = (alongX ? Vector3.right : Vector3.forward) * (k * length / 3f);
                    var size = alongX ? new Vector3(0.55f, 0.5f, t + 0.06f) : new Vector3(t + 0.06f, 0.5f, 0.55f);
                    Decor("Merlon", decor, center + along + Vector3.up * (h + 0.25f - h / 2f), size, skin.castleStone);
                }

                if (index % 5 == 2)
                {
                    var normal = alongX ? Vector3.forward : Vector3.right;
                    if (index % 2 == 0) normal = -normal;
                    var size = alongX ? new Vector3(0.7f, 1.3f, 0.05f) : new Vector3(0.05f, 1.3f, 0.7f);
                    var pos = center + normal * (t / 2f + 0.035f) + Vector3.up * (1.95f - h / 2f);
                    Decor("Banner", decor, pos, size, (index / 5) % 2 == 0 ? skin.banner1 : skin.banner2);
                }
                index++;
            }

            // Round towers wherever three or more walls meet, and at the four corners.
            int n = maze.size;
            float c = maze.cellSize;
            const float towerHeight = 4.2f;
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                int degree = 0;
                if (vx > 0 && HEdge(maze, vx - 1, vy)) degree++;
                if (vx < n && HEdge(maze, vx, vy)) degree++;
                if (vy > 0 && VEdge(maze, vx, vy - 1)) degree++;
                if (vy < n && VEdge(maze, vx, vy)) degree++;
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2; // (a shaped maze may not reach the corner)
                if (degree < 3 && !corner) continue;

                var basePos = new Vector3(vx * c - maze.HalfExtent, 0f, vy * c - maze.HalfExtent);
                var tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tower.name = $"Tower_{vx}_{vy}";
                tower.transform.SetParent(decor, false);
                tower.transform.localPosition = basePos + Vector3.up * (towerHeight / 2f);
                tower.transform.localScale = new Vector3(1.0f, towerHeight / 2f, 1.0f);
                RemoveCollider(tower);
                tower.GetComponent<MeshRenderer>().sharedMaterial = skin.castleTower;

                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI * 2f / 6f;
                    var offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.42f;
                    Decor("TowerMerlon", decor, basePos + offset + Vector3.up * (towerHeight + 0.17f),
                        new Vector3(0.24f, 0.34f, 0.24f), skin.castleTower, yaw: -a * Mathf.Rad2Deg);
                }
            }
        }

        /// <summary>
        /// Neon City: the maze as a night-time downtown street. Walls are dark building facades
        /// with a neon tube along the top (in the universe's palette colour), and each side gets a
        /// lit shop window, a shutter, a glowing blade sign over the street, or small lit windows.
        /// Sidewalk curbs line the building bases, the floor is wet-look asphalt, and outside the maze
        /// a city grid of blocks and streets spreads out, low-rise near it and towers further away.
        /// </summary>
        public static void BuildNeon(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness,
            MaterialPropertyBlock towerBlock = null)
        {
            BuildWalls(parent, maze, skin.neonFacade, skin.neonStreet, wallHeight, wallThickness, skin.pit);

            var decor = new GameObject("CityDecor").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.neonGrounds);
            FarGround(decor, maze, skin.neonGrounds);
            BuildCentreLines(decor, maze, skin.neonLine);

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                Vector3 Size(float along, float up, float across) => alongX ? new Vector3(along, up, across) : new Vector3(across, up, along);
                Vector3 At(float side, float off, float height) => center + normal * (side * off) + Vector3.up * (height - h / 2f);

                for (int side = -1; side <= 1; side += 2)
                {
                    // Neon tube along the top of the facade, and a curb at its base.
                    Decor("Neon", decor, At(side, t / 2f + 0.045f, h - 0.14f), Size(c * 0.9f, 0.07f, 0.07f), skin.neonTube);
                    Decor("Curb", decor, At(side, t / 2f + 0.2f, 0.04f), Size(c - 0.8f, 0.08f, 0.4f), skin.neonCurb);

                    // One storefront feature per facade, picked by a stable hash.
                    switch (Hash(index * 2 + (side > 0 ? 1 : 0)) % 4)
                    {
                        case 0: // lit shop window
                            Decor("ShopWindow", decor, At(side, t / 2f + 0.025f, 1.25f), Size(c * 0.62f, 1.5f, 0.03f), skin.neonWindow);
                            break;
                        case 1: // closed shutter
                            Decor("Shutter", decor, At(side, t / 2f + 0.025f, 1.05f), Size(c * 0.7f, 1.9f, 0.03f), skin.neonShutter);
                            break;
                        case 2: // glowing blade sign hanging out over the street
                            Decor("BladeSign", decor, At(side, t / 2f + 0.33f, h - 0.85f), Size(0.06f, 1.1f, 0.55f), skin.neonSign);
                            break;
                        default: // two small lit windows
                            Decor("Window", decor, At(side, t / 2f + 0.025f, 2.0f) + (alongX ? Vector3.right : Vector3.forward) * (c * 0.22f), Size(0.5f, 0.6f, 0.03f), skin.neonWindow);
                            Decor("Window", decor, At(side, t / 2f + 0.025f, 2.0f) - (alongX ? Vector3.right : Vector3.forward) * (c * 0.22f), Size(0.5f, 0.6f, 0.03f), skin.neonWindow);
                            break;
                    }
                }
                index++;
            }

            BuildSkyline(decor, maze, skin, towerBlock);
        }

        /// <summary>
        /// Dashed yellow centre lines down the middle of every street: from each floor cell's centre
        /// toward every open side. A hole has no paint, so the line visibly breaks at its edge (Master
        /// holes are hard to see on the dark asphalt otherwise). Dash and gap are each a quarter cell,
        /// with a gap at every cell centre, so the rhythm stays even through junctions.
        /// All the dashes are one mesh, painted just above the floor.
        /// </summary>
        static void BuildCentreLines(Transform parent, MazeLayout maze, Material paint)
        {
            if (paint == null) return;
            float c = maze.cellSize;
            const float width = 0.14f, lift = 0.012f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var dirs = new[] { (Cardinal.North, Vector3.forward), (Cardinal.East, Vector3.right), (Cardinal.South, Vector3.back), (Cardinal.West, Vector3.left) };

            for (int y = 0; y < maze.size; y++)
            for (int x = 0; x < maze.size; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!maze.IsActive(cell) || maze.IsHole(cell)) continue;
                var centre = maze.CellCenter(cell) + Vector3.up * lift;
                foreach (var (dir, along) in dirs)
                {
                    if (maze.HasWall(cell, dir)) continue;
                    var across = new Vector3(along.z, 0f, -along.x) * (width / 2f);
                    var a = centre + along * (c * 0.125f);
                    var b = centre + along * (c * 0.375f);
                    int i = verts.Count;
                    verts.Add(a - across); verts.Add(a + across); verts.Add(b + across); verts.Add(b - across);
                    // Wound to face up whichever way the dash runs.
                    var n = Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]);
                    if (n.y > 0f) { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
                    else { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2); }
                }
            }
            if (verts.Count == 0) return;

            var mesh = new Mesh { name = "CentreLines" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            var normals = new Vector3[verts.Count];
            for (int k = 0; k < normals.Length; k++) normals[k] = Vector3.up;
            mesh.normals = normals;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            s_meshes.Add(mesh);

            var go = new GameObject("CentreLines");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------- Haunted House (claymation) ----------------

        /// <summary>
        /// Haunted House: the maze as the rooms of an old house, sculpted in clay like a stop-motion
        /// set. Walls are lumpy, slightly crooked clay slabs with wood wainscoting and striped
        /// wallpaper (in the dimension's palette colour); the floor is clay floorboards; newel posts
        /// with ball finials stand at the corners. Walls carry crooked portraits with button eyes,
        /// candle sconces and cobwebs. Outside: a muddy graveyard with curly dead trees and tombstones.
        /// </summary>
        public static void BuildHaunted(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.hauntWall, skin.hauntFloor, wallHeight, wallThickness, skin.pit, ClayPieces(skin), ClayFloorTile);

            var decor = new GameObject("HauntDecor").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            var ball = ClayKit.Ball;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.hauntMud);
            FarGround(decor, maze, skin.hauntMud);

            // Ball finials on top of the newel posts (posts are 0.25 m taller than the walls).
            int n = maze.size;
            float half = maze.HalfExtent;
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
                if (IsPier(maze, vx, vy))
                    Prop("Finial", decor, ball, new Vector3(vx * c - half, h + 0.25f + 0.1f, vy * c - half), Quaternion.identity, Vector3.one * 0.3f, skin.hauntPost);

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                var baseRot = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 977);
                    var outN = normal * side;
                    var foot = center + outN * (t / 2f) + Vector3.down * (h / 2f); // wall face, at floor level
                    // A face looking out of the house (off the maze, or into a shape's cut-out) is the
                    // outside of the house: weathered Victorian siding instead of wallpaper.
                    var beyond = maze.WorldToMap(foot + outN * (c * 0.5f));
                    var beyondCell = new Vector2Int(Mathf.FloorToInt(beyond.x), Mathf.FloorToInt(beyond.y));
                    if (!maze.InBounds(beyondCell) || !maze.IsActive(beyondCell))
                    {
                        HauntExterior(decor, maze, center, foot, outN, along, alongX, key, skin, c, h, t, ball);
                        continue;
                    }
                    switch (key % 7)
                    {
                        case 0:
                        case 1: Portrait(decor, foot, outN, along, baseRot, key, skin); break;
                        case 2: Sconce(decor, foot, outN, along, baseRot, key, skin, ball); break;
                        case 3: Cobweb(decor, foot, outN, along, key, skin, c, h, t); break;
                        default: break; // plain wallpaper
                    }
                }
                index++;
            }

            // (The graveyard round the house is in MazeGeometryGraveyard.cs: shared by every dimension, with its ghosts.)
        }

        /// <summary>
        /// The outside of the house on one stretch of outer wall: a run of weathered, peeling
        /// clapboard siding (covering the wallpaper) over a stone foundation, under a dark cornice on
        /// little brackets. Most stretches have a tall, narrow Victorian window with a peaked hood and
        /// a sill: some glow with flickering candlelight, some are dark, some are boarded up; its
        /// shutters hang crooked, one sometimes dangling by a hinge. Dead vines creep up the boards.
        /// </summary>
        static void HauntExterior(Transform parent, MazeLayout maze, Vector3 center, Vector3 foot, Vector3 outN, Vector3 along, bool alongX,
            int key, Skin skin, float c, float h, float t, Mesh ball)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var baseRot = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

            // The stretch runs between two grid corners; where a newel post stands, stop short of it.
            float half = maze.HalfExtent;
            int vA, vB, fixedV;
            if (alongX) { vA = Mathf.RoundToInt((center.x - c / 2f + half) / c); vB = vA + 1; fixedV = Mathf.RoundToInt((center.z + half) / c); }
            else { vA = Mathf.RoundToInt((center.z - c / 2f + half) / c); vB = vA + 1; fixedV = Mathf.RoundToInt((center.x + half) / c); }
            bool pierA = alongX ? IsPier(maze, vA, fixedV) : IsPier(maze, fixedV, vA);
            bool pierB = alongX ? IsPier(maze, vB, fixedV) : IsPier(maze, fixedV, vB);
            float post = (t + 0.14f) / 2f;                 // half a newel post's width
            float startA = -c / 2f + (pierA ? post : 0f);
            float endB = c / 2f - (pierB ? post : 0f);
            float len = endB - startA;
            var mid = foot + along * ((startA + endB) / 2f);

            // Siding: clay boards standing a little off the (slightly leaning) wall, over a stone foundation.
            const float plinth = 0.42f;
            var sidingSize = Long(len, h - plinth + 0.04f, 0.07f);
            var sidingPos = mid + outN * 0.1f + Vector3.up * (plinth + (h - plinth) / 2f - 0.02f);
            var sidingStyle = new ClayKit.BoxStyle { round = 0.02f, wobble = 0.012f, freq = 1.1f, spacing = 0.5f, uvTile = new Vector2(1.6f, 1.6f), topV = -1f };
            var sidingMesh = ClayKit.Box(sidingSize, sidingPos, sidingStyle);
            s_meshes.Add(sidingMesh);
            Prop("Siding", parent, sidingMesh, sidingPos, Quaternion.identity, Vector3.one, skin.hauntSiding);
            var stoneSize = Long(len, plinth, 0.16f);
            var stonePos = mid + outN * 0.09f + Vector3.up * (plinth / 2f - 0.02f);
            var stoneMesh = ClayKit.Box(stoneSize, stonePos, new ClayKit.BoxStyle { round = 0.04f, wobble = 0.025f, freq = 2f, spacing = 0.3f, uvTile = new Vector2(0.8f, 0.8f), topV = -1f });
            s_meshes.Add(stoneMesh);
            Prop("Foundation", parent, stoneMesh, stonePos, Quaternion.identity, Vector3.one, skin.hauntStone);

            // Cornice along the top, on little scrolled brackets.
            Prop("Cornice", parent, PrimitiveType.Cube, mid + outN * 0.16f + Vector3.up * (h - 0.06f), Quaternion.identity, Long(len, 0.16f, 0.24f), skin.hauntShutter);
            Prop("CorniceTrim", parent, PrimitiveType.Cube, mid + outN * 0.2f + Vector3.up * (h - 0.17f), Quaternion.identity, Long(len, 0.05f, 0.1f), skin.hauntShutter);
            int brackets = Mathf.Max(2, Mathf.RoundToInt(len / 0.7f));
            for (int k = 0; k < brackets; k++)
            {
                var bp = mid + along * ((k + 0.5f) / brackets * len - len / 2f) + outN * 0.2f + Vector3.up * (h - 0.3f);
                Prop("Bracket", parent, PrimitiveType.Cube, bp, Quaternion.identity, Long(0.06f, 0.2f, 0.12f), skin.hauntShutter);
                Prop("BracketScroll", parent, ball, bp + Vector3.down * 0.1f + outN * 0.02f, Quaternion.identity, Vector3.one * 0.07f, skin.hauntShutter);
            }

            // (Where a porch stands, the front door is on this stretch: bare siding behind it, no vines or cobwebs through the porch.)
            bool porch = IsPorchStretch(maze, foot, outN);
            int kind = porch ? 5 : key % 6;   // 0-3 a window, 4 a boarded-up window, 5 bare siding
            float shift = ((key / 6) % 3 - 1) * 0.25f * Mathf.Clamp01((len - 1.6f) / 1f);
            var w = mid + along * shift + outN * 0.14f;   // the window's face, on the siding
            if (kind <= 4)
            {
                const float ww = 0.62f, wh = 1.3f, wy = 1.55f;
                bool lit = kind == 0 || kind == 2 && (key / 36) % 2 == 0; // some windows glow with candlelight
                // Recess and glass, then the frame and a cross of glazing bars.
                Prop("WindowGlass", parent, PrimitiveType.Cube, w + outN * 0.005f + Vector3.up * wy, Quaternion.identity, Long(ww, wh, 0.02f), lit && kind != 4 ? skin.hauntFlame : skin.hauntGlass, false);
                foreach (float s in new[] { -1f, 1f })
                    Prop("WindowJamb", parent, PrimitiveType.Cube, w + along * (s * (ww / 2f + 0.05f)) + outN * 0.03f + Vector3.up * wy, Quaternion.identity, Long(0.1f, wh + 0.1f, 0.08f), skin.hauntShutter);
                Prop("WindowBar", parent, PrimitiveType.Cube, w + outN * 0.025f + Vector3.up * wy, Quaternion.identity, Long(0.04f, wh, 0.04f), skin.hauntShutter);
                Prop("WindowBar", parent, PrimitiveType.Cube, w + outN * 0.025f + Vector3.up * (wy + 0.1f), Quaternion.identity, Long(ww, 0.04f, 0.04f), skin.hauntShutter);
                Prop("WindowSill", parent, PrimitiveType.Cube, w + outN * 0.06f + Vector3.up * (wy - wh / 2f - 0.05f), Quaternion.identity, Long(ww + 0.3f, 0.06f, 0.16f), skin.hauntShutter);
                // A peaked hood over the window (two boards meeting at a point).
                foreach (float s in new[] { -1f, 1f })
                {
                    // Each board rises from its outer end to the peak over the middle.
                    const float pitch = 28f * Mathf.Deg2Rad;
                    var d = along * (-s * Mathf.Cos(pitch)) + Vector3.up * Mathf.Sin(pitch);
                    var hoodRot = Quaternion.LookRotation(outN, Vector3.Cross(outN, d));
                    Prop("WindowHood", parent, PrimitiveType.Cube, w + along * (s * 0.2f) + outN * 0.05f + Vector3.up * (wy + wh / 2f + 0.2f), hoodRot,
                        new Vector3(0.5f, 0.07f, 0.12f), skin.hauntShutter);
                }
                // Shutters: louvred boards either side, hanging crooked; now and then one dangles by a hinge.
                foreach (float s in new[] { -1f, 1f })
                {
                    int sk = key / 216 + (s > 0 ? 7 : 0);
                    bool dangling = sk % 5 == 0;
                    float tilt = dangling ? 32f : ((sk % 7) - 3) * 1.6f;
                    var sp = w + along * (s * (ww / 2f + 0.3f)) + outN * 0.02f + Vector3.up * (wy - (dangling ? 0.22f : 0f));
                    var sr = Quaternion.AngleAxis(tilt * s, outN) * baseRot;
                    Prop("Shutter", parent, PrimitiveType.Cube, sp, sr, new Vector3(0.36f, wh, 0.04f), skin.hauntShutter);
                    for (int l = 0; l < 5; l++)
                        Prop("ShutterSlat", parent, PrimitiveType.Cube, sp + outN * 0.025f + sr * new Vector3(0f, (l - 2f) * 0.22f, 0f), sr,
                            new Vector3(0.3f, 0.03f, 0.02f), skin.hauntBark, false);
                }
                if (kind == 4) // boarded up: planks nailed across at angles
                    for (int b = 0; b < 3; b++)
                    {
                        float a = (b - 1) * 18f + ((key / 216) % 3 - 1) * 6f;
                        var pr = Quaternion.AngleAxis(a, outN) * baseRot;
                        Prop("Board", parent, PrimitiveType.Cube, w + outN * (0.06f + b * 0.012f) + Vector3.up * (wy + (b - 1) * 0.4f), pr,
                            new Vector3(ww + 0.35f, 0.13f, 0.03f), skin.hauntBark);
                    }
            }

            // Dead vines creeping up the boards, curling flat against the wall.
            if (porch) return;
            if ((key / 36) % 3 != 1)
            {
                var vp = mid + along * ((((key / 1296) % 2 == 0) ? -1f : 1f) * (len / 2f - 0.35f)) + outN * 0.15f;
                Limb(parent, vp, Vector3.up, 0.42f, 0.03f, 6, 9f, outN * (((key / 7) % 2 == 0) ? 1f : -1f), new System.Random(key), 1, skin.hauntBark, ball);
            }
            if (key % 11 == 3) Cobweb(parent, foot + outN * 0.13f, outN, along, key, skin, c, h, t);
        }

        /// <summary>True when a wall face looks out of the maze (off its edge, or into a shape's cut-out).</summary>
        static bool FacesOutside(MazeLayout maze, Vector3 foot, Vector3 outN, float c)
        {
            var beyond = maze.WorldToMap(foot + outN * (c * 0.5f));
            var cell = new Vector2Int(Mathf.FloorToInt(beyond.x), Mathf.FloorToInt(beyond.y));
            return !maze.InBounds(cell) || !maze.IsActive(cell);
        }

        /// <summary>How many walls meet at a grid vertex.</summary>
        static int JoinDegree(MazeLayout m, int vx, int vy)
        {
            int n = m.size, d = 0;
            if (vx > 0 && HEdge(m, vx - 1, vy)) d++;
            if (vx < n && HEdge(m, vx, vy)) d++;
            if (vy > 0 && VEdge(m, vx, vy - 1)) d++;
            if (vy < n && VEdge(m, vx, vy)) d++;
            return d;
        }

        /// <summary>A column stands here (Vampiric and Prison Break): where three or more walls meet, and at the maze's outer corners.</summary>
        static bool HasColumn(MazeLayout m, int vx, int vy)
        {
            int n = m.size, degree = JoinDegree(m, vx, vy);
            bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2;
            return degree >= 3 || corner;
        }

        /// <summary>
        /// Where a facing laid over an outer wall face (standing <paramref name="depth"/> off it) should start
        /// and end, along the wall from its centre: short of a column (<paramref name="column"/> = its half
        /// width); at a corner turning out, short of the other wall's facing; at a corner turning in,
        /// carried round over the wall's end so no bare wall shows.
        /// </summary>
        static (float start, float end) FacingSpan(MazeLayout maze, Vector3 center, Vector3 outN, bool alongX, float c, float t, float depth, float column)
        {
            float half = maze.HalfExtent;
            int n = maze.size;
            int vA, fixedV;
            if (alongX) { vA = Mathf.RoundToInt((center.x - c / 2f + half) / c); fixedV = Mathf.RoundToInt((center.z + half) / c); }
            else { vA = Mathf.RoundToInt((center.z - c / 2f + half) / c); fixedV = Mathf.RoundToInt((center.x + half) / c); }
            float outSign = alongX ? Mathf.Sign(outN.z) : Mathf.Sign(outN.x);

            float End(int v)
            {
                int vx = alongX ? v : fixedV, vy = alongX ? fixedV : v;
                if (HasColumn(maze, vx, vy)) return -column;
                // The perpendicular walls at this corner: toward the outside, and toward the inside.
                bool plus = alongX ? (vy < n && VEdge(maze, vx, vy)) : (vx < n && HEdge(maze, vx, vy));
                bool minus = alongX ? (vy > 0 && VEdge(maze, vx, vy - 1)) : (vx > 0 && HEdge(maze, vx - 1, vy));
                bool outward = outSign > 0 ? plus : minus, inward = outSign > 0 ? minus : plus;
                // Where two facings meet, the east-west one fills the corner square and the north-south
                // one stops against it, so they never share a surface (no flicker).
                if (outward) return alongX ? -t / 2f : -(t / 2f + depth);   // the other wall stands in front of this face
                if (inward) return alongX ? t / 2f + depth : t / 2f;        // wrap round the wall's end
                return 0f;                                                  // the wall carries straight on
            }
            return (-c / 2f - End(vA), c / 2f + End(vA + 1));
        }

        /// <summary>Metres per texture repeat on the clay floors (must match the "Floor" uvTile in the piece makers).</summary>
        static readonly Vector2 ClayFloorTile = new Vector2(2f, 2f);

        /// <summary>Floor, wall and pier pieces as clay slabs (holes' pits stay plain boxes).</summary>
        static PieceMaker ClayPieces(Skin skin)
        {
            return (name, parent, pos, size, mat, shadows) =>
            {
                if (name.StartsWith("Pit")) { Box(name, parent, pos, size, mat, shadows); return; }

                var style = new ClayKit.BoxStyle
                {
                    round = 0.05f, wobble = 0.022f, freq = 0.8f, spacing = 0.6f,
                    uvTile = new Vector2(1.5f, 3f), topV = 0.985f, // wall tops show the crown moulding colour
                };
                var meshSize = size;
                var meshPos = pos;
                if (name.StartsWith("Pier"))
                {
                    // Newel posts: thicker and taller than the walls, in dark wood.
                    meshSize = new Vector3(size.x + 0.14f, size.y + 0.25f, size.z + 0.14f);
                    meshPos.y += 0.125f;
                    mat = skin.hauntPost;
                    style.uvTile = new Vector2(0.6f, 1.6f);
                    style.topV = -1f;
                    style.round = 0.06f;
                    style.wobble = 0.018f;
                }
                else if (name.StartsWith("Floor"))
                {
                    style.round = 0.03f;
                    style.wobble = 0.006f;
                    style.uvTile = new Vector2(2f, 2f);
                    style.topV = -1f;
                    style.spacing = 0.75f;
                }
                else
                {
                    // Wall runs lean a little, like an old crooked house.
                    bool alongX = size.x > size.z;
                    // (In five steps, so the shape cache can reuse them.)
                    float lean = Mathf.Round((ClayKit.Hash01(Mathf.RoundToInt(pos.x * 7f) * 131 + Mathf.RoundToInt(pos.z * 7f)) - 0.5f) * 0.1f / 0.025f) * 0.025f;
                    style.lean = alongX ? new Vector3(0f, 0f, lean) : new Vector3(lean, 0f, 0f);
                }
                ClayPiece(name, parent, meshPos, meshSize, style, mat, shadows); // (colliders: see RecordWallBoxes)
            };
        }

        /// <summary>A crooked portrait in a gilt frame.</summary>
        static void Portrait(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, Quaternion baseRot, int key, Skin skin)
        {
            float roll = ((key / 7) % 19 - 9) * 1.1f;
            var rot = Quaternion.AngleAxis(roll, outN) * baseRot;
            var pos = foot + outN * 0.055f + Vector3.up * 1.85f + along * (((key / 133) % 3 - 1) * 0.35f);
            Prop("Frame", parent, PrimitiveType.Cube, pos, rot, new Vector3(0.8f, 1.0f, 0.07f), skin.hauntFrame);
            // Canvas thinner and standing 1 cm proud of the frame, so no faces share a plane (no flicker).
            Prop("Portrait", parent, PrimitiveType.Cube, pos + outN * 0.02f, rot, new Vector3(0.62f, 0.82f, 0.05f), skin.hauntCanvas);
        }

        /// <summary>An iron wall sconce holding a lit candle.</summary>
        static void Sconce(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, Quaternion baseRot, int key, Skin skin, Mesh ball)
        {
            var b = foot + Vector3.up * 1.55f + along * (((key / 7) % 3 - 1) * 0.6f);
            Prop("SconcePlate", parent, PrimitiveType.Cube, b + outN * 0.045f, baseRot, new Vector3(0.12f, 0.22f, 0.05f), skin.hauntIron);
            Prop("SconceArm", parent, PrimitiveType.Cube, b + outN * 0.17f, baseRot, new Vector3(0.05f, 0.05f, 0.22f), skin.hauntIron);
            var cup = b + outN * 0.3f;
            Prop("Dish", parent, PrimitiveType.Cylinder, cup + Vector3.up * 0.03f, Quaternion.identity, new Vector3(0.16f, 0.012f, 0.16f), skin.hauntIron);
            Prop("Candle", parent, PrimitiveType.Cylinder, cup + Vector3.up * 0.152f, Quaternion.identity, new Vector3(0.075f, 0.11f, 0.075f), skin.hauntWax);
            Prop("Drip", parent, ball, cup + new Vector3(0.03f, 0.22f, 0f), Quaternion.identity, new Vector3(0.035f, 0.07f, 0.035f), skin.hauntWax);
            Prop("Flame", parent, ball, cup + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0.04f, 0.08f, 0.04f), skin.hauntFlame, shadows: false);
        }

        /// <summary>A cobweb in the top corner of the wall, at one end.</summary>
        static void Cobweb(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin, float c, float h, float t)
        {
            var end = along * ((key / 7) % 2 == 0 ? 1f : -1f);
            var pos = foot + Vector3.up * (h - 0.52f) + end * (c / 2f - (t + 0.14f) / 2f - 0.5f) + outN * 0.07f;
            var rot = Quaternion.LookRotation(-outN, Vector3.up);
            // The web's anchor corner is at the texture's top-left (the quad's local -X side): turn it toward the end.
            float flip = Vector3.Dot(rot * Vector3.right, end) > 0f ? -1f : 1f;
            Prop("Cobweb", parent, PrimitiveType.Quad, pos, rot, new Vector3(flip, 1f, 1f), skin.hauntWeb, shadows: false);
        }

        /// <summary>A tree limb made of segments that curl more and more toward the tip (into a hook).</summary>
        static void Limb(Transform parent, Vector3 p, Vector3 dir, float len, float radius, int segs, float curl, Vector3 axis,
            System.Random rng, int depth, Material bark, Mesh ball)
        {
            for (int i = 0; i < segs; i++)
            {
                var q = p + dir * len;
                Prop("Limb", parent, PrimitiveType.Cylinder, (p + q) / 2f, Quaternion.FromToRotation(Vector3.up, dir),
                    new Vector3(radius * 2f, len / 2f, radius * 2f), bark);
                Prop("Knot", parent, ball, q, Quaternion.identity, Vector3.one * (radius * 2.1f), bark);

                if (depth == 0 && i >= 2 && i < segs - 1)
                {
                    int branches = rng.NextDouble() < 0.5 ? 1 : 2;
                    for (int b = 0; b < branches; b++)
                    {
                        var side = Quaternion.AngleAxis((float)rng.NextDouble() * 360f, Vector3.up) * Vector3.right;
                        var bdir = Vector3.Slerp(dir, side, 0.55f + 0.2f * (float)rng.NextDouble()).normalized;
                        var baxis = Vector3.Cross(bdir, Vector3.up).normalized * (rng.NextDouble() < 0.5 ? 1f : -1f);
                        Limb(parent, q, bdir, len * 0.7f, radius * 0.6f, 5, 22f + 14f * (float)rng.NextDouble(), baxis, rng, 1, bark, ball);
                    }
                }

                dir = (Quaternion.AngleAxis(curl * (1f + i * 0.5f), axis) * dir).normalized;
                radius *= depth == 0 ? 0.84f : 0.78f;
                len *= 0.92f;
                p = q;
            }
        }

        // ---------------- Wisp Woods (misty night forest) ----------------

        /// <summary>
        /// Wisp Woods: the maze as a misty forest at night, from the will-o'-the-wisp tales. Walls
        /// are thick, bushy hedges; gnarled trees rise where hedges meet; the floor is moss and soil.
        /// Glowing mushrooms, hanging glow-vines and floating motes light the paths in the
        /// dimension's palette colour, pulsing in time with the Wisp runner. Outside, a dark forest.
        /// </summary>
        public static void BuildWoods(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.woodsHedge, skin.woodsFloor, wallHeight, wallThickness, skin.pit, HedgePieces(), ClayFloorTile);

            var decor = new GameObject("WoodsDecor").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            var ball = ClayKit.Ball;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.woodsGrounds);
            FarGround(decor, maze, skin.woodsGrounds);

            // Gnarled trees where three or more hedges meet, and at the four corners.
            int n = maze.size;
            float half = maze.HalfExtent;
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                int degree = 0;
                if (vx > 0 && HEdge(maze, vx - 1, vy)) degree++;
                if (vx < n && HEdge(maze, vx, vy)) degree++;
                if (vy > 0 && VEdge(maze, vx, vy - 1)) degree++;
                if (vy < n && VEdge(maze, vx, vy)) degree++;
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2; // (a shaped maze may not reach the corner)
                if (degree < 3 && !corner) continue;
                int key = Hash(vx * 977 + vy * 131 + 7);
                var basePos = new Vector3(vx * c - half, 0f, vy * c - half);
                float trunkH = h + 1.0f + (key % 100) / 100f * 1.2f;
                Prop("Trunk", decor, PrimitiveType.Cylinder, basePos + Vector3.up * (trunkH / 2f), Quaternion.Euler(0f, key % 360, (key % 7) - 3f),
                    new Vector3(0.42f, trunkH / 2f, 0.42f), skin.woodsBark);
                // A small canopy: kept tight so it never hides the paths from above.
                for (int k = 0; k < 2; k++)
                {
                    var off = new Vector3(((key >> (k * 3)) % 5 - 2) * 0.12f, k * 0.35f, ((key >> (k * 3 + 1)) % 5 - 2) * 0.12f);
                    Prop("Canopy", decor, ball, basePos + Vector3.up * (trunkH + 0.2f) + off, Quaternion.Euler(0f, key % 90, 0f),
                        Vector3.one * (1.0f - k * 0.25f), skin.woodsCanopy);
                }
            }

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 4243);
                    var outN = normal * side;
                    var foot = center + outN * (t / 2f) + Vector3.down * (h / 2f); // hedge face, at floor level
                    switch (key % 6)
                    {
                        case 0:
                        case 1: Mushrooms(decor, foot, outN, along, key, skin, ball); break;
                        case 2: GlowVines(decor, foot, outN, along, key, skin, ball, h); break;
                        case 3: Motes(decor, foot + outN * 0.5f, along, key, skin, ball, 3); break;
                        default: break;
                    }
                }
                index++;
            }

            // (The wood beyond the maze is added separately: see AddWoodsOutskirts.)
        }

        /// <summary>Hedges: thick, bushy clay-like slabs (big lumps). The collider stays the plain wall box.</summary>
        static PieceMaker HedgePieces()
        {
            return (name, parent, pos, size, mat, shadows) =>
            {
                if (name.StartsWith("Pit")) { Box(name, parent, pos, size, mat, shadows); return; }

                var style = new ClayKit.BoxStyle
                {
                    round = 0.15f, wobble = 0.35f, freq = 1.8f, spacing = 0.5f,
                    uvTile = new Vector2(3f, 3f), topV = -1f, // leaves about hand-sized

                };
                var meshSize = size;
                var meshPos = pos;
                if (name.StartsWith("Floor"))
                {
                    style.round = 0.03f;
                    style.wobble = 0.01f;
                    style.uvTile = new Vector2(2f, 2f);
                    style.spacing = 0.75f;
                }
                else
                {
                    // Hedges are fuller than the wall boxes: thicker, and a little taller.
                    bool pier = name.StartsWith("Pier");
                    bool alongX = size.x > size.z;
                    meshSize.x += pier || !alongX ? 0.2f : 0f;
                    meshSize.z += pier || alongX ? 0.2f : 0f;
                    meshSize.y += 0.15f;
                    meshPos.y += 0.075f;
                }
                ClayPiece(name, parent, meshPos, meshSize, style, mat, shadows); // (colliders: see RecordWallBoxes)
            };
        }

        static float Rand01(int key, int salt) => ClayKit.Hash01(key * 31 + salt);

        /// <summary>A cluster of glowing mushrooms at the foot of a hedge.</summary>
        static void Mushrooms(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin, Mesh ball)
        {
            int count = 2 + key % 3;
            float centre = (Rand01(key, 1) - 0.5f) * 1.2f;
            for (int m = 0; m < count; m++)
            {
                float a = centre + (Rand01(key, 10 + m) - 0.5f) * 0.7f;
                float off = 0.3f + Rand01(key, 20 + m) * 0.25f;
                float stem = 0.12f + Rand01(key, 30 + m) * 0.22f;
                float capR = 0.07f + Rand01(key, 40 + m) * 0.1f;
                var b = foot + along * a + outN * off;
                Prop("MushroomStem", parent, PrimitiveType.Cylinder, b + Vector3.up * (stem / 2f), Quaternion.identity,
                    new Vector3(capR * 0.55f, stem / 2f, capR * 0.55f), skin.woodsStem);
                Prop("MushroomCap", parent, ball, b + Vector3.up * stem, Quaternion.identity,
                    new Vector3(capR * 2f, capR * 0.9f, capR * 2f), skin.woodsGlow, shadows: false);
            }
        }

        /// <summary>Vines hanging from the top of a hedge, each ending in a glowing bulb.</summary>
        static void GlowVines(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin, Mesh ball, float h)
        {
            int count = 3 + key % 3;
            for (int m = 0; m < count; m++)
            {
                float a = (Rand01(key, 50 + m) - 0.5f) * 2f;
                float len = 0.5f + Rand01(key, 60 + m) * 1.1f;
                var top = foot + along * a + outN * 0.24f + Vector3.up * (h + 0.1f);
                Prop("Vine", parent, PrimitiveType.Cube, top + Vector3.down * (len / 2f), Quaternion.Euler(0f, 0f, (Rand01(key, 70 + m) - 0.5f) * 8f),
                    new Vector3(0.035f, len, 0.035f), skin.woodsVine);
                Prop("VineBulb", parent, ball, top + Vector3.down * len, Quaternion.identity, Vector3.one * 0.08f, skin.woodsGlow, shadows: false);
            }
        }

        /// <summary>Little glowing motes hanging in the air (will-o'-the-wisp sparks).</summary>
        static void Motes(Transform parent, Vector3 near, Vector3 along, int key, Skin skin, Mesh ball, int count)
        {
            for (int m = 0; m < count; m++)
            {
                var pos = near + along * ((Rand01(key, 80 + m) - 0.5f) * 2f) + Vector3.up * (1.0f + Rand01(key, 90 + m) * 1.8f);
                Prop("Mote", parent, ball, pos, Quaternion.identity, Vector3.one * (0.05f + Rand01(key, 100 + m) * 0.05f), skin.woodsMote, shadows: false);
            }
        }

        // ---------------- Enchanted Forest (evergreens, flowers, mushrooms) ----------------

        /// <summary>
        /// Enchanted Forest: the maze as a fairy-tale wood at golden dusk. Walls are dense evergreen
        /// hedges; tall fir trees (stacked needle tiers) stand where hedges meet; the floor is soft
        /// moss. Along the hedges grow clusters of flowers and spotted toadstools in the dimension's
        /// colour, and fireflies drift in the air. Outside, a deep forest of tall firs.
        /// </summary>
        public static void BuildEnchanted(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            // (The hedges stop short of the firs that stand at their junctions, so no hedge cuts into a tree.)
            BuildWalls(parent, maze, skin.fairyHedge, skin.fairyFloor, wallHeight, wallThickness, skin.pit, HedgePieces(), ClayFloorTile,
                (vx, vy) => StandsAtJunction(maze, vx, vy) ? JunctionFirRadius(vx, vy) + 0.22f : 0f);

            var decor = new GameObject("EnchantedDecor").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            var ball = ClayKit.Ball;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.fairyGrounds);
            FarGround(decor, maze, skin.fairyGrounds);

            // Fir trees where three or more hedges meet, and at the corners. Kept slim so they
            // never hide the paths from the camera.
            int n = maze.size;
            float half = maze.HalfExtent;
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                int degree = 0;
                if (vx > 0 && HEdge(maze, vx - 1, vy)) degree++;
                if (vx < n && HEdge(maze, vx, vy)) degree++;
                if (vy > 0 && VEdge(maze, vx, vy - 1)) degree++;
                if (vy < n && VEdge(maze, vx, vy)) degree++;
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2;
                if (degree < 3 && !corner) continue;
                int key = Hash(vx * 613 + vy * 389 + 11);
                var basePos = new Vector3(vx * c - half, 0f, vy * c - half);
                float height = h + 1.6f + (key % 100) / 100f * 1.1f;
                // (Its branches come right down to the ground: it fills the gap left for it in the hedges.)
                Fir(decor, basePos, height, JunctionFirRadius(vx, vy), key, skin, 0.3f, shadows: true, tiers: 8);
            }

            // Along each hedge face: flowers, toadstools and fireflies, in the dimension's colour.
            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 7919);
                    var outN = normal * side;
                    var foot = center + outN * (t / 2f) + Vector3.down * (h / 2f);
                    switch (key % 7)
                    {
                        case 0:
                        case 1:
                        case 2: Flowers(decor, foot, outN, along, key, skin, ball); break;
                        case 3:
                        case 4: Toadstools(decor, foot, outN, along, key, skin, ball); break;
                        case 5: Fireflies(decor, foot + outN * 0.6f, along, key, skin, ball, 3); break;
                        default: break;
                    }
                }
                index++;
            }

            // (The storybook wood outside is shared by every dimension: AddEnchantedOutskirts, MazeGeometryFairyWood.cs.)
        }

        /// <summary>How wide the fir at a hedge junction is at its foot (the hedges stop that far short of it, and a little more).</summary>
        static float JunctionFirRadius(int vx, int vy) => 0.52f + (Hash(vx * 613 + vy * 389 + 11) % 37) / 37f * 0.1f;

        /// <summary>A fir: a trunk with tiers of needles, widest at the bottom, narrowing to a point.</summary>
        static void Fir(Transform parent, Vector3 basePos, float height, float radius, int key, Skin skin, float firstTier, bool shadows, int tiers = 5)
        {
            Prop("FirTrunk", parent, PrimitiveType.Cylinder, basePos + Vector3.up * (height * 0.3f), Quaternion.identity,
                new Vector3(radius * 0.22f, height * 0.3f, radius * 0.22f), skin.fairyBark, shadows);
            // Five tiers, each a broad, squat cone overlapping the one below (a storybook fir).
            float span = height - firstTier;
            for (int k = 0; k < tiers; k++)
            {
                float f = k / (float)tiers;
                float bottom = firstTier + span * f * 0.8f;
                float tierH = span * (k == tiers - 1 ? 0.34f : 0.26f) * (tiers > 5 ? 6.25f / tiers : 1f);
                // (A fir with branches to the ground keeps its width lower down: fuller in the bottom half.)
                float r = radius * Mathf.Lerp(1f, 0.3f, tiers > 5 ? Mathf.Pow(f, 1.7f) : f);
                Prop("FirTier", parent, Cone, basePos + Vector3.up * bottom, Quaternion.Euler(0f, (key + k * 47) % 360, 0f),
                    new Vector3(r, tierH, r), k % 2 == 0 ? skin.fairyNeedles : skin.fairyNeedlesDark, shadows);
            }
        }

        /// <summary>A little cluster of five-petalled flowers on green stems at the foot of a hedge.</summary>
        static void Flowers(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin, Mesh ball)
        {
            int count = 3 + key % 3;
            float centre = (Rand01(key, 1) - 0.5f) * 1.4f;
            for (int m = 0; m < count; m++)
            {
                float a = centre + (Rand01(key, 10 + m) - 0.5f) * 0.9f;
                float off = 0.18f + Rand01(key, 20 + m) * 0.3f;
                float stem = 0.16f + Rand01(key, 30 + m) * 0.26f;
                float size = 1.15f + Rand01(key, 40 + m) * 0.6f;
                var b = foot + along * a + outN * off;
                Prop("FlowerStem", parent, PrimitiveType.Cylinder, b + Vector3.up * (stem / 2f), Quaternion.identity,
                    new Vector3(0.02f, stem / 2f, 0.02f), skin.fairyLeaf);
                var head = b + Vector3.up * stem;
                float spin = Rand01(key, 50 + m) * 72f;
                for (int p = 0; p < 5; p++)
                {
                    var dir = Quaternion.Euler(0f, spin + p * 72f, 0f) * Vector3.forward;
                    Prop("Petal", parent, ball, head + dir * 0.045f * size, Quaternion.LookRotation(dir) * Quaternion.Euler(-12f, 0f, 0f),
                        new Vector3(0.05f, 0.018f, 0.075f) * size, skin.fairyPetal, shadows: false);
                }
                Prop("FlowerHeart", parent, ball, head + Vector3.up * 0.008f, Quaternion.identity, new Vector3(0.035f, 0.025f, 0.035f) * size, skin.fairyCentre, shadows: false);
                if (m % 2 == 0) // a leaf on the stem
                    Prop("Leaf", parent, ball, b + Vector3.up * (stem * 0.4f) + along * 0.03f, Quaternion.Euler(0f, Rand01(key, 60 + m) * 360f, 35f),
                        new Vector3(0.07f, 0.012f, 0.03f), skin.fairyLeaf, shadows: false);
            }
        }

        /// <summary>Spotted toadstools: cream stems, round caps in the dimension's colour with white spots.</summary>
        static void Toadstools(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin, Mesh ball)
        {
            int count = 1 + key % 3;
            float centre = (Rand01(key, 2) - 0.5f) * 1.2f;
            for (int m = 0; m < count; m++)
            {
                float a = centre + (Rand01(key, 110 + m) - 0.5f) * 0.6f;
                float off = 0.28f + Rand01(key, 120 + m) * 0.2f;
                float stem = 0.14f + Rand01(key, 130 + m) * 0.2f;
                float capR = 0.1f + Rand01(key, 140 + m) * 0.09f;
                var b = foot + along * a + outN * off;
                Prop("ToadstoolStem", parent, PrimitiveType.Cylinder, b + Vector3.up * (stem / 2f), Quaternion.identity,
                    new Vector3(capR * 0.6f, stem / 2f, capR * 0.6f), skin.fairyStem);
                var cap = b + Vector3.up * stem;
                Prop("ToadstoolCap", parent, ball, cap, Quaternion.identity, new Vector3(capR * 2f, capR * 1.15f, capR * 2f), skin.fairyCap);
                // White spots on the top of the cap.
                for (int s = 0; s < 4; s++)
                {
                    float ang = (s * 90f + Rand01(key, 150 + m * 4 + s) * 50f) * Mathf.Deg2Rad;
                    float rr = s == 0 ? 0f : capR * 0.62f;
                    var p = cap + new Vector3(Mathf.Cos(ang) * rr, capR * (s == 0 ? 0.56f : 0.42f), Mathf.Sin(ang) * rr);
                    Prop("Spot", parent, ball, p, Quaternion.identity, Vector3.one * capR * 0.32f, skin.fairySpot, shadows: false);
                }
            }
        }

        /// <summary>A few fireflies hanging in the air near a hedge.</summary>
        static void Fireflies(Transform parent, Vector3 near, Vector3 along, int key, Skin skin, Mesh ball, int count)
        {
            for (int m = 0; m < count; m++)
            {
                var pos = near + along * ((Rand01(key, 180 + m) - 0.5f) * 2f) + Vector3.up * (0.6f + Rand01(key, 190 + m) * 1.9f);
                Prop("Firefly", parent, ball, pos, Quaternion.identity, Vector3.one * (0.06f + Rand01(key, 200 + m) * 0.04f), skin.fairyFirefly, shadows: false);
            }
        }

        // ---------------- Wild West (desert canyon) ----------------

        /// <summary>
        /// Wild West: the maze as a sandstone canyon in the desert. Walls are banded red-rock;
        /// the floor is sand. Tall saguaros stand where walls meet, their crowns and arm tips in
        /// bloom; barrel cacti, prickly pears and young saguaros crowd the foot of the walls, with
        /// tumbleweeds caught against the rock. Every cactus flower takes the dimension's colour.
        /// Outside: open desert dotted with saguaros, and flat-topped buttes on the horizon.
        /// (Rolling tumbleweeds are added separately: see <see cref="AddRollingTumbleweeds"/>.)
        /// </summary>
        public static void BuildWestern(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            // (The rock walls stop short of the saguaros that stand at their junctions, so no rock cuts into a cactus.)
            BuildWalls(parent, maze, skin.westRock, skin.westSand, wallHeight, wallThickness, skin.pit, RockPieces(), ClayFloorTile,
                (vx, vy) => StandsAtJunction(maze, vx, vy) ? JunctionSaguaroRadius + 0.14f : 0f);

            var decor = new GameObject("WesternDecor").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            var ball = ClayKit.Ball;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.westGrounds);
            FarGround(decor, maze, skin.westGrounds);

            // Saguaros where three or more walls meet, and at the corners; arms reach out over the walls.
            int n = maze.size;
            float half = maze.HalfExtent;
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                bool w = vx > 0 && HEdge(maze, vx - 1, vy), e = vx < n && HEdge(maze, vx, vy);
                bool s = vy > 0 && VEdge(maze, vx, vy - 1), nn = vy < n && VEdge(maze, vx, vy);
                int degree = (w ? 1 : 0) + (e ? 1 : 0) + (s ? 1 : 0) + (nn ? 1 : 0);
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2;
                if (degree < 3 && !corner) continue;
                int key = Hash(vx * 733 + vy * 271 + 17);
                // Arms point along walls, so they hang over rock rather than the paths.
                var dirs = new List<Vector3>();
                if (w) dirs.Add(Vector3.left);
                if (e) dirs.Add(Vector3.right);
                if (s) dirs.Add(Vector3.back);
                if (nn) dirs.Add(Vector3.forward);
                // (Tall enough that its arms leave the trunk above the rock and bend up clear of it.)
                float height = h + 1.5f + (key % 100) / 100f * 1.0f;
                Saguaro(decor, new Vector3(vx * c - half, 0f, vy * c - half), height, JunctionSaguaroRadius, key, skin, ball, dirs, h + 0.45f, shadows: true);
            }

            // Along each wall face: plenty of cacti (barrel, prickly pear, young saguaro), tumbleweeds and rocks.
            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 6007);
                    var outN = normal * side;
                    var foot = center + outN * (t / 2f) + Vector3.down * (h / 2f);
                    switch (key % 9)
                    {
                        case 0:
                        case 1: BarrelCacti(decor, foot, outN, along, key, skin, ball); break;
                        case 2:
                        case 3: PricklyPear(decor, foot + outN * 0.3f + along * ((Rand01(key, 3) - 0.5f) * 1.4f), key, skin, ball); break;
                        case 4:
                            Saguaro(decor, foot + outN * 0.32f + along * ((Rand01(key, 4) - 0.5f) * 1.4f), 1.1f + Rand01(key, 5) * 0.8f, 0.13f,
                                key, skin, ball, null, 0f, shadows: true);
                            break;
                        case 5: Tumbleweed(decor, foot + outN * 0.36f + along * ((Rand01(key, 6) - 0.5f) * 1.6f), 0.28f + Rand01(key, 7) * 0.12f, key, skin); break;
                        case 6: Rocks(decor, foot, outN, along, key, skin, ball); break;
                        case 7: BarrelCacti(decor, foot, outN, along, key, skin, ball); break;
                        default: break;
                    }
                }
                index++;
            }

            // (The open desert and the ranch outside are shared by every dimension: AddWesternOutskirts, MazeGeometryDesert.cs.)
        }

        /// <summary>Canyon walls: banded sandstone slabs, a little rough. The collider stays the plain wall box.</summary>
        static PieceMaker RockPieces()
        {
            return (name, parent, pos, size, mat, shadows) =>
            {
                if (name.StartsWith("Pit")) { Box(name, parent, pos, size, mat, shadows); return; }
                var style = new ClayKit.BoxStyle
                {
                    round = 0.08f, wobble = 0.13f, freq = 1.3f, spacing = 0.5f,
                    uvTile = new Vector2(3f, 3f), topV = -1f,
                };
                if (name.StartsWith("Floor"))
                {
                    style.round = 0.03f;
                    style.wobble = 0.015f;
                    style.uvTile = new Vector2(2f, 2f);
                    style.spacing = 0.75f;
                }
                ClayPiece(name, parent, pos, size, style, mat, shadows); // (colliders: see RecordWallBoxes)
            };
        }

        /// <summary>
        /// A saguaro: a ribbed column with a rounded top; arms (along the given directions) bend up
        /// like elbows from <paramref name="armHeight"/>. Its crown and arm tips are in bloom.
        /// </summary>
        const float JunctionSaguaroRadius = 0.34f;   // the saguaros at wall junctions (the walls stop this far short of them, and a little more)

        static void Saguaro(Transform parent, Vector3 basePos, float height, float radius, int key, Skin skin, Mesh ball,
            List<Vector3> armDirs, float armHeight, bool shadows)
        {
            float d = radius * 2f;
            // (Its rounded foot is sunk in the sand: it stands in the open now, not inside a wall.)
            const float sunk = 0.45f;
            Prop("Saguaro", parent, PrimitiveType.Capsule, basePos + Vector3.up * ((height - sunk) / 2f), Quaternion.Euler(0f, key % 360, 0f),
                new Vector3(d, (height + sunk) / 2f, d), skin.westCactus, shadows);
            Blossoms(parent, basePos + Vector3.up * (height - radius * 0.15f), radius, 3 + key % 3, key, skin, ball);

            if (armDirs == null || armDirs.Count == 0) return;
            int arms = Mathf.Min(armDirs.Count, 1 + key % 2);
            for (int a = 0; a < arms; a++)
            {
                var dir = armDirs[(key / 7 + a) % armDirs.Count];
                float y = armHeight + a * 0.35f;
                float reach = radius * 2.6f + Rand01(key, 20 + a) * radius;
                float rise = Mathf.Min(height - y - 0.1f, 0.7f + Rand01(key, 30 + a) * 0.6f);
                float ad = d * 0.72f;
                // Out from the trunk, then up.
                Prop("SaguaroArm", parent, PrimitiveType.Capsule, basePos + Vector3.up * y + dir * (reach / 2f), Quaternion.FromToRotation(Vector3.up, dir),
                    new Vector3(ad, reach / 2f + ad * 0.25f, ad), skin.westCactus, shadows);
                var elbow = basePos + Vector3.up * y + dir * reach;
                Prop("SaguaroArm", parent, PrimitiveType.Capsule, elbow + Vector3.up * (rise / 2f), Quaternion.identity,
                    new Vector3(ad, rise / 2f + ad * 0.3f, ad), skin.westCactus, shadows);
                Blossoms(parent, elbow + Vector3.up * (rise + ad * 0.35f), ad * 0.5f, 2 + (key >> a) % 2, key + a * 13, skin, ball);
            }
        }

        /// <summary>A ring of cactus flowers (petals in the dimension's colour, a gold heart) round a crown.</summary>
        static void Blossoms(Transform parent, Vector3 top, float radius, int count, int key, Skin skin, Mesh ball)
        {
            for (int f = 0; f < count; f++)
            {
                float a = (f / (float)count + Rand01(key, 200 + f) * 0.2f) * Mathf.PI * 2f;
                float r = count == 1 ? 0f : radius * 0.7f;
                var p = top + new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r);
                float size = 0.08f + Rand01(key, 210 + f) * 0.05f;
                // An open cup of petals (one squashed bloom) with a gold heart.
                Prop("CactusFlower", parent, ball, p + Vector3.up * size * 0.2f, Quaternion.Euler(0f, f * 41f, 0f),
                    new Vector3(size * 1.6f, size * 0.55f, size * 1.6f), skin.westFlower, false);
                Prop("CactusFlowerHeart", parent, ball, p + Vector3.up * size * 0.42f, Quaternion.identity, Vector3.one * size * 0.5f, skin.westFlowerHeart, false);
            }
        }

        /// <summary>Squat, ribbed barrel cacti at the foot of a wall, each crowned with flowers.</summary>
        static void BarrelCacti(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin, Mesh ball)
        {
            int count = 1 + key % 3;
            float centre = (Rand01(key, 1) - 0.5f) * 1.3f;
            for (int m = 0; m < count; m++)
            {
                float r = 0.16f + Rand01(key, 40 + m) * 0.12f;
                var b = foot + along * (centre + (Rand01(key, 10 + m) - 0.5f) * 0.8f) + outN * (r + 0.08f + Rand01(key, 20 + m) * 0.15f);
                float tall = r * (1.6f + Rand01(key, 50 + m) * 0.8f);
                Prop("BarrelCactus", parent, PrimitiveType.Capsule, b + Vector3.up * (tall / 2f), Quaternion.Euler(0f, Rand01(key, 60 + m) * 360f, 0f),
                    new Vector3(r * 2f, tall / 2f, r * 2f), skin.westCactus);
                Blossoms(parent, b + Vector3.up * (tall - r * 0.1f), r * 0.75f, 3 + m % 3, key + m * 7, skin, ball);
            }
        }

        /// <summary>A prickly pear: flat oval pads growing out of each other, flowers on the pad rims.</summary>
        static void PricklyPear(Transform parent, Vector3 basePos, int key, Skin skin, Mesh ball)
        {
            float yaw = Rand01(key, 70) * 360f;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            // (offset from the base, tilt) for each pad: one at the bottom, two or three on top of it.
            int pads = 3 + key % 3;
            for (int p = 0; p < pads; p++)
            {
                float side = p == 0 ? 0f : (p % 2 == 1 ? -1f : 1f) * (0.12f + 0.06f * (p / 2));
                float y = p == 0 ? 0.24f : 0.52f + 0.18f * ((p - 1) / 2);
                float tilt = p == 0 ? 0f : side * -110f;
                var pos = basePos + rot * new Vector3(side, y, (p % 2) * 0.03f);
                var padRot = rot * Quaternion.Euler(0f, (p * 37) % 40 - 20f, tilt);
                float sz = p == 0 ? 1.15f : 0.85f + Rand01(key, 80 + p) * 0.25f;
                Prop("PricklyPearPad", parent, ball, pos, padRot, new Vector3(0.36f, 0.46f, 0.08f) * sz, skin.westPad);
                if (p > 0 && Rand01(key, 90 + p) < 0.75f)
                    Blossoms(parent, pos + padRot * new Vector3(0f, 0.22f * sz, 0f), 0.03f, 1 + p % 2, key + p * 11, skin, ball);
            }
        }

        /// <summary>A tumbleweed: a tangle of dry twigs (two nested see-through shells).</summary>
        static void Tumbleweed(Transform parent, Vector3 foot, float radius, int key, Skin skin)
        {
            var rot = Quaternion.Euler(Rand01(key, 1) * 360f, Rand01(key, 2) * 360f, Rand01(key, 3) * 360f);
            var centre = foot + Vector3.up * (radius * 0.9f);
            Prop("Tumbleweed", parent, ClayKit.Ball, centre, rot, Vector3.one * radius * 2f, skin.westTumble, false);
            Prop("Tumbleweed", parent, ClayKit.Ball, centre, rot * Quaternion.Euler(70f, 40f, 0f), Vector3.one * radius * 1.4f, skin.westTumble, false);
        }

        /// <summary>A couple of sandstone rocks by a wall.</summary>
        static void Rocks(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin, Mesh ball)
        {
            int count = 1 + key % 3;
            for (int m = 0; m < count; m++)
            {
                float s = 0.18f + Rand01(key, 120 + m) * 0.25f;
                var b = foot + along * ((Rand01(key, 130 + m) - 0.5f) * 1.6f) + outN * (s * 0.6f + 0.05f);
                Prop("Rock", parent, ball, b + Vector3.up * (s * 0.3f), Quaternion.Euler(0f, Rand01(key, 140 + m) * 360f, 0f),
                    new Vector3(s * 1.6f, s, s * 1.3f), skin.westStone);
            }
        }

        /// <summary>
        /// A few tumbleweeds that roll across the open desert outside the maze, blown by the wind
        /// (not part of the static maze, so they can move).
        /// </summary>
        public static void AddRollingTumbleweeds(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            var holder = new GameObject("RollingTumbleweeds").transform;
            holder.SetParent(parent, false);
            var rng = new System.Random(maze.size * 31 + 11);
            var tracks = TumbleweedTracks(maze);   // (trails the desert's scenery keeps clear of)
            for (int k = 0; k < tracks.Count; k++)
            {
                float r = tracks[k].r;
                var go = new GameObject("RollingTumbleweed");
                go.transform.SetParent(holder, false);
                go.layer = layer;
                // (Built with its centre on the object's origin, so it spins about its own middle.)
                Tumbleweed(go.transform, Vector3.down * (r * 0.9f), r, k * 97 + 3, skin);
                foreach (Transform child in go.transform) child.gameObject.layer = layer;
                var roll = go.AddComponent<TumbleweedRoller>();
                roll.radius = r;
                // Each rolls along a straight trail across the desert with the wind, on one side of the maze.
                roll.from = tracks[k].from;
                roll.to = tracks[k].to;
                roll.speed = 2.2f + (float)rng.NextDouble() * 1.8f;
                roll.progress = (float)rng.NextDouble();
            }
        }

        // ---------------- Raceway ----------------

        /// <summary>
        /// Raceway: the maze as a racetrack. Every wall is a low safety barrier in the dimension's
        /// colour (with a white band along the top) under a tall chain-link catch fence on steel
        /// posts with a top rail; red-and-white kerbs run along the foot of the barriers; the floor
        /// is asphalt. Outside: grass, grandstands packed with fans under roofs, and floodlight
        /// towers. The wall pieces themselves are only colliders; everything seen is batched decor.
        /// </summary>
        public static void BuildRaceway(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.raceBarrier, skin.raceAsphalt, wallHeight, wallThickness, skin.pit, ColliderPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("Raceway").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize, barrierH = 0.9f;
            int n = maze.size;
            float half = maze.HalfExtent;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.raceGrass);
            FarGround(decor, maze, skin.raceGrass);

            // Steel posts at every wall corner, junction and end.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                if (!IsPier(maze, vx, vy)) continue;
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                // (A touch taller than the barriers, so their tops never share a surface.)
                Prop("BarrierPost", decor, PrimitiveType.Cube, p + Vector3.up * (barrierH / 2f + 0.01f), Quaternion.identity, new Vector3(t + 0.08f, barrierH + 0.02f, t + 0.08f), skin.raceBarrier);
                Prop("FencePost", decor, PrimitiveType.Cylinder, p + Vector3.up * (h / 2f + 0.15f), Quaternion.identity, new Vector3(0.09f, h / 2f + 0.15f, 0.09f), skin.racePost);
            }

            // Each wall: barrier (two faces' worth thick), fence panel and top rail; kerbs on both sides.
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var foot = center + Vector3.down * (h / 2f);
                Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                Prop("Barrier", decor, PrimitiveType.Cube, foot + Vector3.up * (barrierH / 2f), Quaternion.identity, Long(c, barrierH, t + 0.06f), skin.raceBarrier);
                Prop("BarrierBand", decor, PrimitiveType.Cube, foot + Vector3.up * (barrierH - 0.06f), Quaternion.identity, Long(c, 0.1f, t + 0.075f), skin.raceLight, false);
                // (Textured pieces are turned, not stretched, on north-south walls, so the mesh and stripes run the right way.)
                var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
                Prop("Fence", decor, PrimitiveType.Cube, foot + Vector3.up * ((barrierH + h + 0.3f) / 2f), turn, new Vector3(c, h + 0.3f - barrierH, 0.02f), skin.raceFence, false);
                Prop("FenceRail", decor, PrimitiveType.Cylinder, foot + Vector3.up * (h + 0.3f), Quaternion.AngleAxis(90f, alongX ? Vector3.forward : Vector3.right),
                    new Vector3(0.05f, c / 2f, 0.05f), skin.racePost, false);
                var normal = alongX ? Vector3.forward : Vector3.right;
                // Kerbs from walls that meet at a corner or junction overlap there: the north-south ones
                // sit a few millimetres higher, so one is always cleanly on top (no flicker).
                float kerbY = alongX ? 0.015f : 0.022f;
                for (int side = -1; side <= 1; side += 2)
                    Prop("Kerb", decor, PrimitiveType.Cube, foot + normal * (side * (t / 2f + 0.03f + 0.2f)) + Vector3.up * kerbY, turn,
                        new Vector3(c - t, 0.03f, 0.4f), skin.raceKerb, false);
            }

            BuildGrandstands(decor, maze, skin);
        }

        const int RaceTiers = 9;
        const float RaceTierDepth = 1.1f, RaceTierRise = 0.75f;

        /// <summary>
        /// Grandstands on all four sides (concrete tiers under a roof) and floodlight towers at the
        /// corners. The fans standing on the tiers are added beside the batch (they cheer and jump):
        /// see AddRaceCrowd.
        /// </summary>
        static void BuildGrandstands(Transform parent, MazeLayout maze, Skin skin)
        {
            float half = maze.HalfExtent, inner = half * 1.45f + 7f;
            const int tiers = RaceTiers;
            const float tierDepth = RaceTierDepth, tierRise = RaceTierRise;
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward;
                float length = half * 2f + 10f;
                for (int k = 0; k < tiers; k++)
                {
                    // Each tier: a concrete step (the fans stand on it).
                    var pos = outward * (inner + k * tierDepth + tierDepth / 2f) + Vector3.up * (k * tierRise + tierRise / 2f + 0.3f);
                    Prop("StandTier", parent, PrimitiveType.Cube, pos, rot, new Vector3(length, tierRise, tierDepth), skin.raceStand, false);
                }
                // A back wall and a roof sloping over the top tiers, on columns.
                float backDist = inner + tiers * tierDepth + 0.3f, topY = tiers * tierRise + 0.3f;
                Prop("StandBack", parent, PrimitiveType.Cube, outward * backDist + Vector3.up * (topY / 2f + 1.5f), rot, new Vector3(length, topY + 3f, 0.4f), skin.raceStand, false);
                Prop("StandRoof", parent, PrimitiveType.Cube, outward * (backDist - tiers * tierDepth * 0.45f) + Vector3.up * (topY + 3.6f), rot * Quaternion.Euler(-8f, 0f, 0f),
                    new Vector3(length + 1f, 0.25f, tiers * tierDepth * 1.0f), skin.raceRoof, false);
                for (int col = -2; col <= 2; col++)
                    Prop("RoofColumn", parent, PrimitiveType.Cylinder, outward * (backDist - 0.3f) + rot * Vector3.right * (col * length / 4.5f) + Vector3.up * ((topY + 3.5f) / 2f),
                        Quaternion.identity, new Vector3(0.35f, (topY + 3.5f) / 2f, 0.35f), skin.racePost, false);
            }
            // Floodlight towers at the four corners.
            for (int s = 0; s < 4; s++)
            {
                var dir = Quaternion.Euler(0f, 45f + s * 90f, 0f) * Vector3.forward;
                var basePos = dir * (inner * 1.42f + 4f);
                Prop("FloodMast", parent, PrimitiveType.Cylinder, basePos + Vector3.up * 11f, Quaternion.identity, new Vector3(0.5f, 11f, 0.5f), skin.racePost, false);
                Prop("FloodLights", parent, PrimitiveType.Cube, basePos + Vector3.up * 22.5f, Quaternion.LookRotation(-dir) * Quaternion.Euler(20f, 0f, 0f),
                    new Vector3(4f, 2.2f, 0.4f), skin.raceLight, false);
            }
        }

        /// <summary>Wall pieces that are only colliders (the walls are drawn as decoration); floors are real.</summary>
        static PieceMaker ColliderPieces()
        {
            var flat = PanelPieces();
            return (name, parent, pos, size, mat, shadows) =>
            {
                if (name.StartsWith("Floor") || name.StartsWith("Pit")) { flat(name, parent, pos, size, mat, shadows); return; }
                // Walls and piers: nothing to draw here (the colliders are kept separately, see RecordWallBoxes).
            };
        }

        // ---------------- Vampiric (a Transylvanian castle) ----------------

        /// <summary>
        /// Vampiric: the maze as the halls of a Transylvanian castle at night. Dark stone walls
        /// over carved wood wainscoting; a narrow runner rug down the middle of every hallway, in
        /// the dimension's colour; candle sconces, gilt-framed portraits, red velvet drapes and
        /// the odd coffin along the walls; stone columns where halls meet. Outside: the castle's
        /// estate (see <see cref="AddVampiricOutskirts"/>) and bats circling overhead (see <see cref="AddBats"/>).
        /// </summary>
        public static void BuildVampiric(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness, Material flame)
        {
            BuildWalls(parent, maze, skin.vampWall, skin.vampFloor, wallHeight, wallThickness, skin.pit, PanelPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("CastleHalls").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;
            var ball = ClayKit.Ball;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.vampGrounds);
            FarGround(decor, maze, skin.vampGrounds);
            BuildRugs(decor, maze, skin.vampRug);

            // Stone columns where three or more walls meet, with a square base and capital.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                int degree = 0;
                if (vx > 0 && HEdge(maze, vx - 1, vy)) degree++;
                if (vx < n && HEdge(maze, vx, vy)) degree++;
                if (vy > 0 && VEdge(maze, vx, vy - 1)) degree++;
                if (vy < n && VEdge(maze, vx, vy)) degree++;
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2;
                if (degree < 3 && !corner) continue;
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                Prop("Column", decor, PrimitiveType.Cylinder, p + Vector3.up * (h / 2f + 0.05f), Quaternion.identity, new Vector3(0.48f, h / 2f + 0.05f, 0.48f), skin.vampWall);
                Prop("ColumnBase", decor, PrimitiveType.Cube, p + Vector3.up * 0.12f, Quaternion.identity, new Vector3(0.62f, 0.24f, 0.62f), skin.vampWall);
                Prop("ColumnCap", decor, PrimitiveType.Cube, p + Vector3.up * (h + 0.12f), Quaternion.Euler(0f, 45f, 0f), new Vector3(0.6f, 0.2f, 0.6f), skin.vampWall);
            }

            // Every wall face: wainscoting and a dark cornice; then a sconce, portrait, drapes or coffin.
            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 6661);
                    var outN = normal * side;
                    var foot = center + outN * (t / 2f) + Vector3.down * (h / 2f);
                    Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                    // A face looking out of the castle is its outer wall, not a hall.
                    if (FacesOutside(maze, foot, outN, c))
                    {
                        VampExterior(decor, maze, center, foot, outN, along, alongX, key, skin, flame, c, h, t, ball);
                        continue;
                    }
                    Prop("Wainscot", decor, PrimitiveType.Cube, foot + outN * 0.02f + Vector3.up * 0.5f, Quaternion.identity, Long(c * 0.94f, 1.0f, 0.04f), skin.vampWood);
                    Prop("Rail", decor, PrimitiveType.Cube, foot + outN * 0.045f + Vector3.up * 1.0f, Quaternion.identity, Long(c * 0.94f, 0.06f, 0.05f), skin.vampWood);
                    Prop("Cornice", decor, PrimitiveType.Cube, foot + outN * 0.04f + Vector3.up * (h - 0.06f), Quaternion.identity, Long(c * 0.94f, 0.12f, 0.08f), skin.vampWood);

                    float a = (Rand01(key, 1) - 0.5f) * 1.0f;
                    var spot = foot + along * a;
                    switch (key % 7)
                    {
                        case 0:
                        case 1: // a candle sconce: an iron bracket, a dish, a candle and its flame
                        {
                            var b = spot + Vector3.up * 1.75f;
                            Prop("SconceArm", decor, PrimitiveType.Cube, b + outN * 0.12f, Quaternion.identity, Long(0.04f, 0.04f, 0.24f), skin.vampIron);
                            Prop("SconceDish", decor, PrimitiveType.Cylinder, b + outN * 0.24f + Vector3.up * 0.03f, Quaternion.identity, new Vector3(0.14f, 0.015f, 0.14f), skin.vampIron);
                            Prop("Candle", decor, PrimitiveType.Cylinder, b + outN * 0.24f + Vector3.up * 0.15f, Quaternion.identity, new Vector3(0.06f, 0.11f, 0.06f), skin.vampWax);
                            Prop("Flame", decor, ball, b + outN * 0.24f + Vector3.up * 0.32f, Quaternion.identity, new Vector3(0.08f, 0.15f, 0.08f), flame, false);                            break;
                        }
                        case 2: // a portrait in a heavy gilt frame
                        {
                            var b = spot + Vector3.up * 1.85f + outN * 0.03f;
                            Prop("Frame", decor, PrimitiveType.Cube, b, Quaternion.identity, Long(0.8f, 1.0f, 0.05f), skin.vampGilt);
                            Prop("Painting", decor, PrimitiveType.Cube, b + outN * 0.02f, Quaternion.identity, Long(0.64f, 0.84f, 0.03f), skin.vampCanvas);
                            break;
                        }
                        case 3: // red velvet drapes, tied back
                            foreach (float s in new[] { -0.45f, 0.45f })
                                Prop("Drape", decor, PrimitiveType.Cube, spot + along * s + outN * 0.06f + Vector3.up * (h * 0.5f), Quaternion.identity, Long(0.36f, h - 0.15f, 0.08f), skin.vampVelvet);
                            Prop("DrapeRod", decor, PrimitiveType.Cylinder, spot + outN * 0.1f + Vector3.up * (h - 0.12f), Quaternion.AngleAxis(90f, alongX ? Vector3.forward : Vector3.right),
                                new Vector3(0.04f, 0.6f, 0.04f), skin.vampGilt);
                            break;
                        case 4: // a coffin standing on its end against the wall, lid ajar
                        {
                            var b = spot + outN * 0.2f;
                            Prop("Coffin", decor, PrimitiveType.Cube, b + Vector3.up * 0.95f, Quaternion.identity, Long(0.62f, 1.9f, 0.32f), skin.vampWood);
                            Prop("CoffinShoulders", decor, PrimitiveType.Cube, b + Vector3.up * 1.4f, Quaternion.identity, Long(0.72f, 0.5f, 0.3f), skin.vampWood);
                            Prop("CoffinLining", decor, PrimitiveType.Cube, b + outN * 0.15f + Vector3.up * 1.0f, Quaternion.identity, Long(0.46f, 1.6f, 0.04f), skin.vampVelvet);
                            Prop("CoffinCross", decor, PrimitiveType.Cube, b + outN * 0.18f + Vector3.up * 1.35f, Quaternion.identity, Long(0.05f, 0.3f, 0.02f), skin.vampGilt);
                            Prop("CoffinCross", decor, PrimitiveType.Cube, b + outN * 0.18f + Vector3.up * 1.42f, Quaternion.identity, Long(0.18f, 0.05f, 0.02f), skin.vampGilt);
                            break;
                        }
                        default: break;
                    }
                }
                index++;
            }

            // (The courtyard, the curtain wall and everything beyond it are shared by every dimension: AddVampiricOutskirts, MazeGeometryCarpathia.cs.)
        }

        /// <summary>
        /// The castle's outer wall on one stretch: big weathered, mossy blocks over a stepped plinth,
        /// a string course, and at the top a parapet on corbels with battlements. Most stretches carry
        /// something: a pointed lancet window behind an iron grille (some glow with candlelight), a
        /// cross-shaped arrow slit, a hanging banner in the dimension's colour, a burning torch in an
        /// iron bracket, or a gargoyle leering out under the parapet. Dead vines creep up some stretches.
        /// </summary>
        static void VampExterior(Transform parent, MazeLayout maze, Vector3 center, Vector3 foot, Vector3 outN, Vector3 along, bool alongX,
            int key, Skin skin, Material flame, float c, float h, float t, Mesh ball)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            const float face = 0.08f;                    // how far the outer stones stand off the wall
            var (start, end) = FacingSpan(maze, center, outN, alongX, c, t, face, 0.24f);
            float len = end - start;
            var mid = foot + along * ((start + end) / 2f);

            // The outer stones (flat, so cached and shared; 4 m texture repeats divide 24 m).
            var stoneStyle = new ClayKit.BoxStyle { round = 0.015f, wobble = 0f, freq = 1f, spacing = 1.5f, uvTile = new Vector2(4f, 4f), topV = -1f };
            ClayPiece("OuterStones", parent, mid + outN * (face / 2f) + Vector3.up * (h / 2f), Long(len, h, face), stoneStyle, skin.vampOuter, true);

            // A stepped plinth and a string course (kept a little short of the ends, so corners stay clean).
            float inset = Mathf.Max(0f, len - 0.1f);
            Prop("Plinth", parent, PrimitiveType.Cube, mid + outN * (face + 0.09f) + Vector3.up * 0.2f, Quaternion.identity, Long(inset, 0.4f, 0.18f), skin.vampWall);
            Prop("PlinthStep", parent, PrimitiveType.Cube, mid + outN * (face + 0.05f) + Vector3.up * 0.55f, Quaternion.identity, Long(inset, 0.3f, 0.1f), skin.vampWall);
            Prop("StringCourse", parent, PrimitiveType.Cube, mid + outN * (face + 0.04f) + Vector3.up * (h * 0.62f), Quaternion.identity, Long(inset, 0.09f, 0.08f), skin.vampWall);

            // The parapet on corbels (machicolations), crowned with battlements above the wall top.
            Prop("Parapet", parent, PrimitiveType.Cube, mid + outN * (face + 0.1f) + Vector3.up * (h - 0.16f), Quaternion.identity, Long(len, 0.32f, 0.2f), skin.vampWall);
            int corbels = Mathf.Max(2, Mathf.RoundToInt(len / 0.5f));
            for (int k = 0; k < corbels; k++)
            {
                var cp = mid + along * ((k + 0.5f) / corbels * len - len / 2f) + outN * (face + 0.09f) + Vector3.up * (h - 0.45f);
                Prop("Corbel", parent, PrimitiveType.Cube, cp, Quaternion.identity, Long(0.12f, 0.26f, 0.18f), skin.vampWall);
            }
            int slots = Mathf.Max(3, Mathf.RoundToInt(len / 0.45f) | 1);   // odd, so a merlon stands at each end
            for (int k = 0; k < slots; k += 2)
            {
                var mp = mid + along * ((k + 0.5f) / slots * len - len / 2f) + outN * ((face + 0.2f) / 2f - 0.04f) + Vector3.up * (h + 0.2f);
                Prop("Merlon", parent, PrimitiveType.Cube, mp, Quaternion.identity, Long(len / slots, 0.4f, face + 0.24f), skin.vampWall);
            }

            int kind = key % 7;
            float shift = ((key / 7) % 3 - 1) * 0.3f * Mathf.Clamp01((len - 1.6f) / 1f);
            var w = mid + along * shift + outN * face;   // the outer stone face
            switch (kind)
            {
                case 0:
                case 1: // a pointed lancet window behind an iron grille
                {
                    const float ww = 0.5f, wh = 1.1f, wy = 1.45f;
                    bool lit = (key / 49) % 3 != 0;
                    Prop("LancetGlass", parent, PrimitiveType.Cube, w + outN * 0.005f + Vector3.up * wy, Quaternion.identity, Long(ww, wh, 0.02f), lit ? flame : skin.vampBat, false);
                    // The point of the arch: the glass carried up as a diamond, under two leaning stones.
                    Prop("LancetGlass", parent, PrimitiveType.Cube, w + outN * 0.004f + Vector3.up * (wy + wh / 2f), Quaternion.AngleAxis(45f, outN) * (alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f)),
                        new Vector3(ww * 0.7071f, ww * 0.7071f, 0.02f), lit ? flame : skin.vampBat, false);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Prop("LancetJamb", parent, PrimitiveType.Cube, w + along * (s * (ww / 2f + 0.07f)) + outN * 0.04f + Vector3.up * wy, Quaternion.identity, Long(0.14f, wh, 0.1f), skin.vampWall);
                        // Each stone rises from its outer end to the point over the middle.
                        var d = (along * -s + Vector3.up).normalized;
                        var lean = Quaternion.LookRotation(outN, Vector3.Cross(outN, d));
                        Prop("LancetArch", parent, PrimitiveType.Cube, w + along * (s * (ww / 4f + 0.05f)) + outN * 0.04f + Vector3.up * (wy + wh / 2f + ww / 4f + 0.05f), lean,
                            new Vector3(ww * 0.75f, 0.14f, 0.1f), skin.vampWall);
                    }
                    Prop("LancetSill", parent, PrimitiveType.Cube, w + outN * 0.06f + Vector3.up * (wy - wh / 2f - 0.05f), Quaternion.identity, Long(ww + 0.36f, 0.1f, 0.16f), skin.vampWall);
                    foreach (float s in new[] { -1f / 6f, 1f / 6f })
                        Prop("Grille", parent, PrimitiveType.Cube, w + along * (s * ww) + outN * 0.03f + Vector3.up * (wy + 0.1f), Quaternion.identity, Long(0.03f, wh + 0.2f, 0.03f), skin.vampIron);
                    foreach (float y in new[] { -0.25f, 0.2f })
                        Prop("Grille", parent, PrimitiveType.Cube, w + outN * 0.035f + Vector3.up * (wy + y), Quaternion.identity, Long(ww, 0.03f, 0.03f), skin.vampIron);
                    break;
                }
                case 2: // a cross-shaped arrow slit in a dressed-stone surround
                {
                    const float sy = 1.6f;
                    Prop("SlitSurround", parent, PrimitiveType.Cube, w + outN * 0.02f + Vector3.up * sy, Quaternion.identity, Long(0.3f, 1.3f, 0.04f), skin.vampWall);
                    Prop("SlitSurround", parent, PrimitiveType.Cube, w + outN * 0.02f + Vector3.up * (sy + 0.15f), Quaternion.identity, Long(0.62f, 0.3f, 0.04f), skin.vampWall);
                    Prop("Slit", parent, PrimitiveType.Cube, w + outN * 0.045f + Vector3.up * sy, Quaternion.identity, Long(0.08f, 1.1f, 0.01f), skin.vampBat, false);
                    Prop("Slit", parent, PrimitiveType.Cube, w + outN * 0.045f + Vector3.up * (sy + 0.15f), Quaternion.identity, Long(0.42f, 0.08f, 0.01f), skin.vampBat, false);
                    break;
                }
                case 3: // a long banner in the dimension's colour, hung from an iron rod, with a gilt emblem
                {
                    float top = h - 0.72f, bh = Mathf.Min(1.5f, top - 0.95f);
                    var b = w + outN * 0.04f;
                    Prop("BannerRod", parent, PrimitiveType.Cube, b + outN * 0.02f + Vector3.up * top, Quaternion.identity, Long(0.86f, 0.04f, 0.04f), skin.vampIron);
                    foreach (float s in new[] { -1f, 1f })
                        Prop("BannerFinial", parent, ball, b + along * (s * 0.45f) + outN * 0.02f + Vector3.up * top, Quaternion.identity, Vector3.one * 0.08f, skin.vampGilt);
                    Prop("Banner", parent, PrimitiveType.Cube, b + Vector3.up * (top - bh / 2f), Quaternion.identity, Long(0.7f, bh, 0.02f), skin.vampRug, false);
                    // A swallowtail: the cloth's end cut to a point (a diamond half tucked behind the cloth).
                    Prop("BannerTail", parent, PrimitiveType.Cube, b - outN * 0.006f + Vector3.up * (top - bh), Quaternion.AngleAxis(45f, outN) * (alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f)),
                        new Vector3(0.495f, 0.495f, 0.02f), skin.vampRug, false);
                    Prop("BannerEmblem", parent, PrimitiveType.Cube, b + outN * 0.015f + Vector3.up * (top - bh * 0.45f), Quaternion.identity, Long(0.08f, 0.42f, 0.01f), skin.vampGilt, false);
                    Prop("BannerEmblem", parent, PrimitiveType.Cube, b + outN * 0.015f + Vector3.up * (top - bh * 0.4f), Quaternion.identity, Long(0.3f, 0.08f, 0.01f), skin.vampGilt, false);
                    break;
                }
                case 4: // a torch burning in an iron bracket
                {
                    var b = w + Vector3.up * 1.85f;
                    Prop("TorchPlate", parent, PrimitiveType.Cube, b + outN * 0.015f, Quaternion.identity, Long(0.14f, 0.3f, 0.03f), skin.vampIron);
                    Prop("TorchArm", parent, PrimitiveType.Cube, b + outN * 0.12f, Quaternion.identity, Long(0.04f, 0.04f, 0.22f), skin.vampIron);
                    var tilt = Quaternion.FromToRotation(Vector3.up, (Vector3.up + outN * 0.35f).normalized);
                    var torch = b + outN * 0.24f + Vector3.up * 0.1f;
                    Prop("Torch", parent, PrimitiveType.Cylinder, torch, tilt, new Vector3(0.07f, 0.24f, 0.07f), skin.vampWood);
                    Prop("TorchCup", parent, PrimitiveType.Cylinder, torch + tilt * Vector3.up * 0.2f, tilt, new Vector3(0.12f, 0.06f, 0.12f), skin.vampIron);
                    Prop("TorchFlame", parent, ball, torch + tilt * Vector3.up * 0.38f, Quaternion.identity, new Vector3(0.16f, 0.3f, 0.16f), flame, false);
                    break;
                }
                case 5: // a gargoyle crouched on a corbel under the parapet, eyes aglow
                {
                    var g = w + Vector3.up * (h - 0.78f);
                    Prop("GargoyleCorbel", parent, PrimitiveType.Cube, g + outN * 0.12f + Vector3.down * 0.12f, Quaternion.identity, Long(0.34f, 0.16f, 0.26f), skin.vampWall);
                    Prop("GargoyleBody", parent, ball, g + outN * 0.2f + Vector3.up * 0.06f, Quaternion.identity, Long(0.32f, 0.3f, 0.36f), skin.vampWall);
                    Prop("GargoyleHead", parent, ball, g + outN * 0.4f + Vector3.up * 0.12f, Quaternion.identity, Vector3.one * 0.22f, skin.vampWall);
                    Prop("GargoyleSnout", parent, PrimitiveType.Cube, g + outN * 0.52f + Vector3.up * 0.08f, Quaternion.identity, Long(0.1f, 0.08f, 0.12f), skin.vampWall);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Prop("GargoyleHorn", parent, Cone, g + outN * 0.37f + along * (s * 0.07f) + Vector3.up * 0.27f, Quaternion.AngleAxis(s * 20f, outN), new Vector3(0.035f, 0.08f, 0.035f), skin.vampWall);
                        Prop("GargoyleEye", parent, ball, g + outN * 0.5f + along * (s * 0.05f) + Vector3.up * 0.15f, Quaternion.identity, Vector3.one * 0.035f, flame, false);
                        var dw = (along * s + outN * 0.6f).normalized;   // swept forward a little
                        var wing = Quaternion.LookRotation(Vector3.Cross(dw, Vector3.up), Vector3.up);
                        Prop("GargoyleWing", parent, PrimitiveType.Cube, g + outN * 0.16f + along * (s * 0.2f) + Vector3.up * 0.14f, wing, new Vector3(0.22f, 0.28f, 0.03f), skin.vampWall);
                    }
                    break;
                }
                default: break; // bare stone
            }

            // Dead vines creeping up some stretches.
            if ((key / 343) % 3 == 0)
            {
                var vp = mid + along * ((((key / 1029) % 2 == 0) ? -1f : 1f) * (len / 2f - 0.3f)) + outN * (face + 0.03f);
                Limb(parent, vp, Vector3.up, 0.38f, 0.028f, 6, 9f, outN * (((key / 11) % 2 == 0) ? 1f : -1f), new System.Random(key), 1, skin.vampWood, ball);
            }
        }

        /// <summary>
        /// Runner rugs: a narrow rug down the middle of every hallway (from each cell's centre to
        /// each open side, so they join up through corners and junctions); none over holes.
        /// </summary>
        static void BuildRugs(Transform parent, MazeLayout maze, Material rug)
        {
            float c = maze.cellSize, half = maze.HalfExtent, width = c * 0.22f, y = 0.012f; // a thin runner
            var dirs = new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West };
            for (int cy = 0; cy < maze.size; cy++)
            for (int cx = 0; cx < maze.size; cx++)
            {
                var cell = new Vector2Int(cx, cy);
                if (!maze.IsActive(cell) || maze.IsHole(cell)) continue;
                var centre = new Vector3(cx * c - half + c / 2f, y, cy * c - half + c / 2f);
                bool any = false;
                foreach (var d in dirs)
                {
                    var next = cell + d.Step();
                    if (maze.HasWall(cell, d) || !maze.InBounds(next) || !maze.IsActive(next) || maze.IsHole(next)) continue;
                    any = true;
                    var step = new Vector3(d.Step().x, 0f, d.Step().y);
                    bool alongX = step.x != 0f;
                    // Half a cell long, from the centre to the edge (its neighbour's half meets it there).
                    // Turned (not stretched) for north-south halls, so the rug's border always runs
                    // along its length; and a hair higher, so crossing rugs never flicker.
                    Prop("Rug", parent, PrimitiveType.Cube, centre + step * (c / 4f) + (alongX ? Vector3.zero : Vector3.up * 0.003f),
                        alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f), new Vector3(c / 2f, 0.02f, width), rug, false);
                }
                if (!any) // a dead end on its own: a small square rug
                    Prop("Rug", parent, PrimitiveType.Cube, centre, Quaternion.identity, new Vector3(width, 0.02f, width), rug, false);
            }
        }

        /// <summary>A few bats flitting in wide circles high above the castle (they move, so they stay out of the combined maze).</summary>
        public static void AddBats(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            var holder = new GameObject("Bats").transform;
            holder.SetParent(parent, false);
            var rng = new System.Random(maze.size * 13 + 1);
            for (int k = 0; k < 6; k++)
            {
                // Each bat is one sculpted, jointed model (see Creatures.BuildBat), a little different in size.
                var bat = new GameObject("Bat").transform;
                bat.SetParent(holder, false);
                bat.localScale = Vector3.one * (0.9f + (float)rng.NextDouble() * 0.5f);
                var fly = bat.gameObject.AddComponent<BatFlyer>();
                fly.radius = maze.HalfExtent * (0.6f + (float)rng.NextDouble() * 0.9f);
                fly.height = 10f + (float)rng.NextDouble() * 6f;
                fly.speed = 0.25f + (float)rng.NextDouble() * 0.2f;
                fly.phase = (float)rng.NextDouble() * Mathf.PI * 2f;
                fly.direction = k % 2 == 0 ? 1f : -1f;
                fly.beats = 2.7f + (float)rng.NextDouble() * 0.9f;
                Creatures.BuildBat(bat, skin.vampBat, skin.vampBatWing, skin.vampBatEye, layer);
            }
        }

        /// <summary>A simple part with its own renderer, for things that move (a searchlight's lamp and beam): never part of the combined maze.</summary>
        static GameObject MovingPart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, int layer)
        {
            var go = new GameObject(type.ToString());
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = PrimitiveMesh(type);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // ---------------- Hydro Race (a powerboat race course) ----------------

        /// <summary>
        /// Hydro Race: the maze as a powerboat race course laid out on open water on a sunny day.
        /// The floor is rippling water. The walls are race-course gear, a different kind along each
        /// stretch: floating lane ropes strung with buoys (alternating the dimension's colour and
        /// white), floating booms in the dimension's colour with white reflector bands and marker
        /// posts, wooden jetties on piles with tyre fenders, and floating sponsor banners. Tall
        /// inflatable race pylons in the dimension's colour stand where walls meet, a ring of foam
        /// round each. Outside: regatta day on the lake (see <see cref="AddHydroOutskirts"/>).
        /// (The wall pieces are only colliders.)
        /// </summary>
        public static void BuildHydro(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.hydroMark, skin.hydroWater, wallHeight, wallThickness, skin.pit, ColliderPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("HydroCourse").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;
            var ball = ClayKit.Ball;

            // The lake round the course: the same water as the course itself, mapped by world position
            // the same way, so the two line up and drift together as one surface (no square seam).
            WorldUVSlab("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.hydroWater, 3f);
            FarGround(decor, maze, skin.hydroWater, 3f);

            // Race pylons where walls meet or end: an inflatable column with a white band and a pointed top.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                if (!IsPier(maze, vx, vy)) continue;
                int key = Hash(vx * 557 + vy * 241 + 13);
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                float tall = 1.0f + Rand01(key, 1) * 0.4f;
                Prop("PylonCollar", decor, ball, p + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0.62f, 0.22f, 0.62f), skin.hydroMark);   // float collar
                Prop("Pylon", decor, PrimitiveType.Cylinder, p + Vector3.up * (tall / 2f), Quaternion.identity, new Vector3(0.44f, tall / 2f, 0.44f), skin.hydroMark);
                Prop("PylonBand", decor, PrimitiveType.Cylinder, p + Vector3.up * (tall * 0.7f), Quaternion.identity, new Vector3(0.455f, 0.07f, 0.455f), skin.hydroWhite);
                Prop("PylonTop", decor, Cone, p + Vector3.up * tall, Quaternion.identity, new Vector3(0.22f, 0.45f, 0.22f), skin.hydroMark);
                Prop("Foam", decor, Torus, p + Vector3.up * 0.015f, Quaternion.identity, new Vector3(0.5f, 0.15f, 0.5f), skin.hydroFoam, false);
            }

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var foot = center + Vector3.down * (h / 2f);
                var along = alongX ? Vector3.right : Vector3.forward;
                var normal = alongX ? Vector3.forward : Vector3.right;
                int key = Hash(index + 15013);
                switch (key % 6)
                {
                    case 0:
                    case 1:
                    case 2: LaneRope(decor, foot, along, c, key, skin, ball); break;
                    case 3: FloatingBoom(decor, foot, along, normal, c, key, skin); break;
                    case 4: Jetty(decor, foot, along, normal, alongX, c, key, skin); break;
                    default: BannerFloat(decor, foot, along, normal, alongX, c, skin); break;
                }
                index++;
            }

            // (The lake round the course and the far shore are shared by every dimension: AddHydroOutskirts, MazeGeometryRegatta.cs.)
        }

        /// <summary>A lane rope: a line of round floats on a rope, alternating the dimension's colour and white.</summary>
        static void LaneRope(Transform parent, Vector3 foot, Vector3 along, float c, int key, Skin skin, Mesh ball)
        {
            Prop("Rope", parent, PrimitiveType.Cylinder, foot + Vector3.up * 0.06f, Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.03f, c / 2f, 0.03f), skin.hydroRope, false);
            const int floats = 11;
            for (int k = 0; k < floats; k++)
            {
                var p = foot + along * ((k - (floats - 1) / 2f) * (c / floats)) + Vector3.up * (0.05f + 0.015f * Mathf.Sin(k * 1.7f + key));
                Prop("LaneFloat", parent, ball, p, Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.22f, 0.13f, 0.22f), k % 2 == 0 ? skin.hydroMark : skin.hydroWhite);
            }
        }

        /// <summary>A floating boom: two long tubes in the dimension's colour, banded with white reflectors, and marker posts.</summary>
        static void FloatingBoom(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, float c, int key, Skin skin)
        {
            var lie = Quaternion.FromToRotation(Vector3.up, along);
            for (int k = -1; k <= 1; k += 2)
            {
                var mid = foot + along * (k * c / 4f) + Vector3.up * 0.1f + normal * ((Rand01(key, 3 + k) - 0.5f) * 0.06f);
                Prop("Boom", parent, PrimitiveType.Capsule, mid, lie, new Vector3(0.26f, c / 4f, 0.26f), skin.hydroMark);
                foreach (float s in new[] { -0.4f, 0f, 0.4f })
                    Prop("BoomBand", parent, PrimitiveType.Cylinder, mid + along * (s * c / 4f), lie, new Vector3(0.275f, 0.04f, 0.275f), skin.hydroWhite, false);
            }
            foreach (float s in new[] { -0.5f, 0f, 0.5f })
            {
                var p = foot + along * (s * c * 0.9f);
                Prop("MarkerPost", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.45f, Quaternion.identity, new Vector3(0.05f, 0.4f, 0.05f), skin.hydroWhite);
                Prop("MarkerTop", parent, PrimitiveType.Cube, p + Vector3.up * 0.9f, Quaternion.LookRotation(normal), new Vector3(0.2f, 0.2f, 0.02f), skin.hydroMark, false);
            }
        }

        /// <summary>A wooden jetty on piles, with old tyres hung along both sides as fenders and a cleat.</summary>
        static void Jetty(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, int key, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            Prop("JettyDeck", parent, PrimitiveType.Cube, foot + Vector3.up * 0.32f, Quaternion.identity, Long(c, 0.1f, 0.7f), skin.hydroWood);
            for (int k = -1; k <= 1; k++)
            foreach (float s in new[] { -1f, 1f })
                Prop("Pile", parent, PrimitiveType.Cylinder, foot + along * (k * c * 0.45f) + normal * (s * 0.32f) + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0.14f, 0.32f, 0.14f), skin.hydroWood);
            foreach (float s in new[] { -1f, 1f })
            for (int k = -1; k <= 1; k += 2)
                Prop("Fender", parent, Torus, foot + along * (k * c * 0.22f) + normal * (s * 0.4f) + Vector3.up * 0.2f, Quaternion.FromToRotation(Vector3.up, normal), // (hung flat against the side)
                    new Vector3(0.18f, 0.6f, 0.18f), skin.hydroRubber);
            Prop("Cleat", parent, PrimitiveType.Cube, foot + along * (c * 0.1f) + Vector3.up * 0.4f, Quaternion.LookRotation(along), new Vector3(0.06f, 0.06f, 0.24f), skin.hydroRope);
        }

        /// <summary>A sponsor banner standing on two white floats: the dimension's colour with a white stripe.</summary>
        static void BannerFloat(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var lie = Quaternion.FromToRotation(Vector3.up, along);
            foreach (float s in new[] { -1f, 1f })
                Prop("BannerFloat", parent, PrimitiveType.Capsule, foot + normal * (s * 0.2f) + Vector3.up * 0.08f, lie, new Vector3(0.2f, c * 0.45f, 0.2f), skin.hydroWhite);
            Prop("Banner", parent, PrimitiveType.Cube, foot + Vector3.up * 0.5f, Quaternion.identity, Long(c * 0.88f, 0.55f, 0.05f), skin.hydroMark);
            Prop("BannerStripe", parent, PrimitiveType.Cube, foot + Vector3.up * 0.5f, Quaternion.identity, Long(c * 0.8f, 0.1f, 0.06f), skin.hydroWhite, false);
            Prop("BannerFrame", parent, PrimitiveType.Cube, foot + Vector3.up * 0.79f, Quaternion.identity, Long(c * 0.9f, 0.04f, 0.07f), skin.hydroRope);
        }

        // ---------------- Battlefield (a muddy tank battlefield) ----------------

        /// <summary>
        /// Battlefield: the maze as a churned-up tank battlefield under an overcast sky. The walls
        /// are makeshift barriers, a different kind along each stretch: sandbag walls and concrete
        /// jersey barriers (with a warning stripe in the dimension's colour) topped with razor wire,
        /// rusty corrugated sheets nailed to posts, log palisades, and steel anti-tank hedgehogs with
        /// a barbed-wire fence. Wooden posts stand where barriers meet, some flying a flag in the
        /// dimension's colour. The floor is rutted mud with puddles and shell craters; oil drums,
        /// ammo crates and tyre stacks lie about. Outside: the front line (see <see cref="AddBattleOutskirts"/>).
        /// (The wall pieces are only colliders.)
        /// </summary>
        public static void BuildBattlefield(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.battleSandbag, skin.battleMud, wallHeight, wallThickness, skin.pit, ColliderPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("Battlefield").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;
            var ball = ClayKit.Ball;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.battleGrounds);
            FarGround(decor, maze, skin.battleGrounds);

            // Wooden posts wherever barriers meet or end; now and then one flies a flag.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                if (!IsPier(maze, vx, vy)) continue;
                int key = Hash(vx * 613 + vy * 389 + 77);
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                bool flag = key % 2 == 0;
                float tall = flag ? 2.8f : 1.5f + Rand01(key, 1) * 0.5f;
                Prop("Post", decor, PrimitiveType.Cylinder, p + Vector3.up * (tall / 2f), Quaternion.Euler((Rand01(key, 2) - 0.5f) * 6f, 0f, (Rand01(key, 3) - 0.5f) * 6f),
                    new Vector3(0.16f, tall / 2f, 0.16f), skin.battleWood);
                if (flag)
                {
                    // The flag hangs off the post on one side, rippled into two panels.
                    var turn = Quaternion.Euler(0f, Rand01(key, 4) * 360f, 0f);
                    Prop("Flag", decor, PrimitiveType.Cube, p + turn * new Vector3(0.24f, 0f, 0f) + Vector3.up * (tall - 0.28f), turn * Quaternion.Euler(0f, 12f, -3f),
                        new Vector3(0.42f, 0.46f, 0.02f), skin.battleFlag, false);
                    Prop("Flag", decor, PrimitiveType.Cube, p + turn * new Vector3(0.62f, 0f, 0.06f) + Vector3.up * (tall - 0.3f), turn * Quaternion.Euler(0f, -14f, -5f),
                        new Vector3(0.38f, 0.44f, 0.02f), skin.battleFlag, false);
                }
            }

            // Each wall: one kind of makeshift barrier. Then something lying against each face now and then.
            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var foot = center + Vector3.down * (h / 2f);
                var along = alongX ? Vector3.right : Vector3.forward;
                var normal = alongX ? Vector3.forward : Vector3.right;
                int key = Hash(index + 12011);
                switch (key % 6)
                {
                    case 0:
                    case 1: Sandbags(decor, foot, along, normal, c, key, skin); break;
                    case 2: JerseyBarriers(decor, foot, along, normal, alongX, c, skin); break;
                    case 3: SheetBarrier(decor, foot, along, normal, alongX, c, key, skin); break;
                    case 4: Palisade(decor, foot, along, c, key, skin); break;
                    default: HedgehogFence(decor, foot, along, normal, alongX, c, key, skin); break;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    int k2 = Hash(index * 2 + (side > 0 ? 1 : 0) + 12511);
                    var outN = normal * side;
                    var spot = foot + outN * (t / 2f + 0.3f) + along * ((Rand01(k2, 1) - 0.5f) * 1.3f);
                    switch (k2 % 9)
                    {
                        case 0: // oil drums, one tipped over
                            Prop("Drum", decor, PrimitiveType.Cylinder, spot + Vector3.up * 0.42f, Quaternion.identity, new Vector3(0.5f, 0.42f, 0.5f), skin.battleDrum);
                            Prop("Drum", decor, PrimitiveType.Cylinder, spot + along * 0.6f + outN * 0.1f + Vector3.up * 0.25f, Quaternion.LookRotation(outN) * Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 30f, 0f),
                                new Vector3(0.5f, 0.42f, 0.5f), skin.battleDrum);
                            break;
                        case 1: // ammo crates, stacked
                            Prop("Crate", decor, PrimitiveType.Cube, spot + Vector3.up * 0.2f, Quaternion.Euler(0f, Rand01(k2, 2) * 20f, 0f), new Vector3(0.8f, 0.4f, 0.45f), skin.battleCrate);
                            Prop("Crate", decor, PrimitiveType.Cube, spot + Vector3.up * 0.6f + along * 0.05f, Quaternion.Euler(0f, Rand01(k2, 3) * 30f - 15f, 0f), new Vector3(0.8f, 0.4f, 0.45f), skin.battleCrate);
                            break;
                        case 2: // a stack of old tyres
                            for (int k = 0; k < 3; k++)
                                Prop("Tyre", decor, Torus, spot + Vector3.up * (0.12f + k * 0.2f), Quaternion.Euler(0f, k * 20f, 0f), new Vector3(0.36f, 0.85f, 0.36f), skin.battleRubber);
                            break;
                        default: break;
                    }
                }
                index++;
            }

            // The mud: puddles and shell craters in some cells (none over holes).
            for (int cy = 0; cy < n; cy++)
            for (int cx = 0; cx < n; cx++)
            {
                var cell = new Vector2Int(cx, cy);
                int key = Hash(cx * 1009 + cy * 197 + 3);
                if (!maze.IsActive(cell) || maze.IsHole(cell) || key % 4 != 0) continue;
                var centre = maze.CellCenter(cell) + new Vector3((Rand01(key, 1) - 0.5f) * c * 0.4f, 0f, (Rand01(key, 2) - 0.5f) * c * 0.4f);
                float r = 0.35f + Rand01(key, 3) * 0.35f;
                if (key % 8 == 0)
                {
                    // A shell crater: a dark scorched pit with a rim of thrown-up mud.
                    Prop("Crater", decor, PrimitiveType.Cylinder, centre + Vector3.up * 0.012f, Quaternion.identity, new Vector3(r * 2f, 0.005f, r * 2f), skin.battleWreck, false);
                    for (int k = 0; k < 7; k++)
                    {
                        float a = k / 7f * Mathf.PI * 2f + Rand01(key, 10 + k);
                        Prop("CraterRim", decor, ball, centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f),
                            new Vector3(r * 0.9f, 0.14f, r * 0.5f), skin.battleMud, false);
                    }
                }
                else
                    Prop("Puddle", decor, PrimitiveType.Cylinder, centre + Vector3.up * 0.012f, Quaternion.Euler(0f, Rand01(key, 4) * 180f, 0f), new Vector3(r * 2.4f, 0.005f, r * 1.6f), skin.battleWater, false);
            }

            // (The front line round the maze is shared by every dimension: AddBattleOutskirts, MazeGeometryFrontLine.cs.)
        }

        /// <summary>A wall of sandbags (rows offset like brickwork) with a coil of razor wire along the top.</summary>
        static void Sandbags(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, float c, int key, Skin skin)
        {
            const int rows = 5;
            const float bagH = 0.26f, bagL = 0.6f;
            var lie = Quaternion.LookRotation(normal) * Quaternion.Euler(0f, 0f, 90f); // capsule lying along the wall
            for (int r = 0; r < rows; r++)
            {
                // Rows alternate five and four bags, so each bag sits over the join below it.
                int count = Mathf.Max(1, Mathf.FloorToInt(c / bagL) - (r % 2));
                for (int b = 0; b < count; b++)
                {
                    float x = (b - (count - 1) / 2f) * bagL;
                    var pos = foot + along * x + Vector3.up * (bagH * 0.5f + r * bagH * 0.88f) + normal * ((Rand01(key, r * 10 + b) - 0.5f) * 0.05f);
                    // (After lying the capsule down: x is its height, y its length, z its depth.)
                    Prop("Sandbag", parent, PrimitiveType.Capsule, pos, lie * Quaternion.Euler(0f, (Rand01(key, 100 + r * 10 + b) - 0.5f) * 8f, 0f),
                        new Vector3(bagH, bagL / 2f, bagH * 1.6f), skin.battleSandbag);
                }
            }
            // A band of marker paint sprayed across both faces of the wall.
            var tape = Quaternion.LookRotation(along);
            foreach (float s in new[] { -1f, 1f })
                // (Set into the bags' rounded faces, so it shows on the bags like spray paint rather than standing proud.)
                Prop("SandbagPaint", parent, PrimitiveType.Cube, foot + normal * (s * 0.19f) + Vector3.up * (bagH * 2.4f), tape,
                    new Vector3(0.03f, 0.12f, c * 0.9f), skin.battlePaint, false);
            RazorCoil(parent, foot + Vector3.up * (rows * bagH * 0.88f + 0.3f), along, c, skin);
        }

        /// <summary>Two concrete jersey barriers end to end, each with a warning stripe, razor wire along the top.</summary>
        static void JerseyBarriers(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            for (int k = -1; k <= 1; k += 2)
            {
                var b = foot + along * (k * c / 4f);
                Prop("JerseyBase", parent, PrimitiveType.Cube, b + Vector3.up * 0.14f, Quaternion.identity, Long(c / 2f - 0.06f, 0.28f, 0.62f), skin.battleConcrete);
                Prop("JerseyTop", parent, PrimitiveType.Cube, b + Vector3.up * 0.6f, Quaternion.identity, Long(c / 2f - 0.06f, 0.66f, 0.3f), skin.battleConcrete);
                Prop("JerseyStripe", parent, PrimitiveType.Cube, b + Vector3.up * 0.78f, Quaternion.identity, Long(c / 2f - 0.1f, 0.12f, 0.31f), skin.battlePaint, false);
            }
            RazorCoil(parent, foot + Vector3.up * 1.18f, along, c, skin);
        }

        /// <summary>Rusty corrugated sheets nailed to wooden posts, a little crooked.</summary>
        static void SheetBarrier(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, int key, Skin skin)
        {
            var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f); // (turned, not stretched, so the ridges run the right way)
            for (int k = -1; k <= 1; k++)
                Prop("SheetPost", parent, PrimitiveType.Cylinder, foot + along * (k * c * 0.45f) + normal * 0.12f + Vector3.up * 1.05f, Quaternion.identity, new Vector3(0.14f, 1.05f, 0.14f), skin.battleWood);
            for (int k = -1; k <= 1; k += 2)
            {
                float lean = (Rand01(key, 5 + k) - 0.5f) * 8f, tall = 1.8f + Rand01(key, 7 + k) * 0.3f;
                var sheetRot = turn * Quaternion.Euler(0f, 0f, lean);
                var sheetPos = foot + along * (k * c * 0.24f) + Vector3.up * (tall / 2f + 0.05f) + normal * (k * 0.03f);
                Prop("Sheet", parent, PrimitiveType.Cube, sheetPos, sheetRot, new Vector3(c * 0.52f, tall, 0.05f), skin.battleSheet);
                // A sprayed-on stripe across both faces, in the dimension's colour.
                Prop("SheetPaint", parent, PrimitiveType.Cube, sheetPos + sheetRot * new Vector3(0f, -0.1f, 0f), sheetRot, new Vector3(c * 0.5f, 0.2f, 0.065f), skin.battlePaint, false);
            }
        }

        /// <summary>A palisade of rough upright logs of uneven height, with a brace along them.</summary>
        static void Palisade(Transform parent, Vector3 foot, Vector3 along, float c, int key, Skin skin)
        {
            int logs = 9;
            for (int k = 0; k < logs; k++)
            {
                float tall = 1.7f + Rand01(key, 20 + k) * 0.6f;
                var logRot = Quaternion.Euler((Rand01(key, 40 + k) - 0.5f) * 5f, 0f, (Rand01(key, 50 + k) - 0.5f) * 5f);
                var logPos = foot + along * (-c / 2f + (k + 0.5f) * c / logs) + Vector3.up * (tall / 2f);
                Prop("Log", parent, PrimitiveType.Cylinder, logPos, logRot, new Vector3(0.3f, tall / 2f, 0.3f), skin.battleWood);
                // A painted band round every log, in the dimension's colour.
                Prop("LogPaint", parent, PrimitiveType.Cylinder, logPos + logRot * new Vector3(0f, 1.25f - tall / 2f, 0f), logRot, new Vector3(0.315f, 0.09f, 0.315f), skin.battlePaint, false);
            }
            Prop("Brace", parent, PrimitiveType.Cylinder, foot + Vector3.up * 1.1f, Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.12f, c / 2f, 0.12f), skin.battleWood);
        }

        /// <summary>Steel anti-tank hedgehogs along a barbed-wire fence on pickets.</summary>
        static void HedgehogFence(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, int key, Skin skin)
        {
            for (int k = -1; k <= 1; k++)
                Prop("Picket", parent, PrimitiveType.Cylinder, foot + along * (k * c * 0.48f) + Vector3.up * 0.8f, Quaternion.identity, new Vector3(0.1f, 0.8f, 0.1f), skin.battleWood);
            foreach (float y in new[] { 0.5f, 0.95f, 1.4f })
                Prop("BarbedWire", parent, BarbedWireMesh(c), foot + Vector3.up * y, Quaternion.LookRotation(along), Vector3.one, skin.battleWire, false);
            // Hedgehogs: three steel beams crossed at the middle, standing on their ends.
            for (int k = -1; k <= 1; k += 2)
            {
                var mid = foot + along * (k * c * 0.25f) + Vector3.up * 0.55f;
                var spin = Quaternion.Euler(0f, Rand01(key, 60 + k) * 90f, 0f);
                // (Painted in the dimension's colour, chipped dark at the middle where the beams are welded.)
                Prop("Hedgehog", parent, PrimitiveType.Cube, mid, spin * Quaternion.Euler(45f, 0f, 0f), new Vector3(0.12f, 1.5f, 0.12f), skin.battlePaint);
                Prop("Hedgehog", parent, PrimitiveType.Cube, mid, spin * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.12f, 1.5f, 0.12f), skin.battlePaint);
                Prop("Hedgehog", parent, PrimitiveType.Cube, mid, spin * Quaternion.Euler(45f, 0f, 90f), new Vector3(0.12f, 1.5f, 0.12f), skin.battlePaint);
                Prop("HedgehogWeld", parent, ClayKit.Ball, mid, spin, Vector3.one * 0.26f, skin.battleSteel);
            }
        }

        /// <summary>A coil of razor wire running along the top of a barrier: one continuous coiled wire set with blades.</summary>
        static void RazorCoil(Transform parent, Vector3 centre, Vector3 along, float c, Skin skin) =>
            Prop("RazorWire", parent, RazorWireMesh(c, 0.28f), centre, Quaternion.LookRotation(along), Vector3.one, skin.battleWire, false);

        // Razor-wire and barbed-wire meshes, built once per length and shared.
        static readonly Dictionary<int, Mesh> s_razor = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Mesh> s_barbed = new Dictionary<int, Mesh>();

        /// <summary>
        /// Concertina razor wire along local Z, centred on the origin: one thin wire wound in a helix
        /// (loops a little irregular, as the coil gets squashed in places), with a small double-edged
        /// blade every few centimetres.
        /// </summary>
        static Mesh RazorWireMesh(float length, float radius)
        {
            int key = Mathf.RoundToInt(length * 100f) * 1000 + Mathf.RoundToInt(radius * 100f);
            if (s_razor.TryGetValue(key, out var cached) && cached != null) return cached;
            const float pitch = 0.13f, wire = 0.009f;
            const int perTurn = 10;
            int turns = Mathf.Max(2, Mathf.RoundToInt(length / pitch));
            int points = turns * perTurn + 1;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();

            Vector3 At(int i)
            {
                float u = i / (float)(points - 1), a = i / (float)perTurn * Mathf.PI * 2f;
                float r = radius * (1f + 0.1f * Mathf.Sin(a * 0.37f + 1.3f) + 0.06f * Mathf.Sin(a * 2.3f));
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.92f, -length / 2f + u * length);
            }

            // The wire: a three-sided tube along the helix.
            for (int i = 0; i < points; i++)
            {
                var p = At(i);
                var tangent = (At(Mathf.Min(points - 1, i + 1)) - At(Mathf.Max(0, i - 1))).normalized;
                var radial = new Vector3(p.x, p.y, 0f).normalized;
                var bin = Vector3.Cross(tangent, radial).normalized;
                for (int s = 0; s < 3; s++)
                {
                    float b = s / 3f * Mathf.PI * 2f;
                    var nrm = radial * Mathf.Cos(b) + bin * Mathf.Sin(b);
                    verts.Add(p + nrm * wire);
                    normals.Add(nrm);
                }
                if (i == 0) continue;
                int a0 = (i - 1) * 3, b0 = i * 3;
                for (int s = 0; s < 3; s++)
                {
                    int s1 = (s + 1) % 3;
                    tris.Add(a0 + s); tris.Add(b0 + s); tris.Add(a0 + s1);
                    tris.Add(a0 + s1); tris.Add(b0 + s); tris.Add(b0 + s1);
                }
            }
            // Blades: a small diamond on every other point, standing out across the wire, both faces showing.
            for (int i = 1; i < points - 1; i += 2)
            {
                var p = At(i);
                var tangent = (At(i + 1) - At(i - 1)).normalized;
                var radial = new Vector3(p.x, p.y, 0f).normalized;
                var side = Vector3.Cross(tangent, radial).normalized;
                var spread = (radial * 0.6f + side * (i % 4 == 1 ? 0.8f : -0.8f)).normalized;
                var face = Vector3.Cross(tangent, spread).normalized;
                int b = verts.Count;
                verts.Add(p + tangent * 0.03f); verts.Add(p + spread * 0.018f); verts.Add(p - tangent * 0.03f); verts.Add(p - spread * 0.018f);
                for (int k = 0; k < 4; k++) normals.Add(face);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }

            var mesh = new Mesh { name = "RazorWire" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            s_razor[key] = mesh;
            return mesh;
        }

        /// <summary>A strand of barbed wire along local Z: two thin wires twisted round each other, with a four-point barb every 15 cm.</summary>
        static Mesh BarbedWireMesh(float length)
        {
            int key = Mathf.RoundToInt(length * 100f);
            if (s_barbed.TryGetValue(key, out var cached) && cached != null) return cached;
            const float wire = 0.006f, twist = 0.012f;
            int steps = Mathf.Max(8, Mathf.RoundToInt(length / 0.03f));
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            for (int strand = 0; strand < 2; strand++)
            {
                int start = verts.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float u = i / (float)steps, a = u * length / 0.08f * Mathf.PI * 2f + strand * Mathf.PI;
                    var p = new Vector3(Mathf.Cos(a) * twist, Mathf.Sin(a) * twist, -length / 2f + u * length);
                    for (int s = 0; s < 3; s++)
                    {
                        float b = s / 3f * Mathf.PI * 2f;
                        var nrm = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f);
                        verts.Add(p + nrm * wire);
                        normals.Add(nrm);
                    }
                    if (i == 0) continue;
                    int a0 = start + (i - 1) * 3, b0 = start + i * 3;
                    for (int s = 0; s < 3; s++)
                    {
                        int s1 = (s + 1) % 3;
                        tris.Add(a0 + s); tris.Add(b0 + s); tris.Add(a0 + s1);
                        tris.Add(a0 + s1); tris.Add(b0 + s); tris.Add(b0 + s1);
                    }
                }
            }
            // Barbs: two short crossed spikes at each knot.
            for (float z = -length / 2f + 0.075f; z < length / 2f; z += 0.15f)
            {
                foreach (var d in new[] { new Vector3(1f, 1f, 0.3f).normalized, new Vector3(-1f, 1f, -0.3f).normalized })
                {
                    var c = new Vector3(0f, 0f, z);
                    var side = Vector3.Cross(d, Vector3.forward).normalized * 0.004f;
                    int b = verts.Count;
                    verts.Add(c - d * 0.035f - side); verts.Add(c - d * 0.035f + side); verts.Add(c + d * 0.035f + side); verts.Add(c + d * 0.035f - side);
                    var n = Vector3.Cross(d, side).normalized;
                    for (int k = 0; k < 4; k++) normals.Add(n);
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
                }
            }
            var mesh = new Mesh { name = "BarbedWire" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            s_barbed[key] = mesh;
            return mesh;
        }

        // ---------------- Other Worldly (an alien planet) ----------------

        /// <summary>
        /// Other Worldly: the maze as the surface of an alien planet at dusk. Walls are lumpy
        /// violet rock (leaning toward the dimension's colour); the floor is dusky alien soil. All
        /// the vegetation takes the dimension's colour and glows: bulb stalks, tube-coral clusters,
        /// curling tendrils, crystal shards and clusters of egg pods along the walls, and tall
        /// umbrella trees where walls meet. Outside: rock and crystal spires, more giant trees,
        /// drifting spores, and a huge ringed planet with two moons in a violet sky.
        /// </summary>
        public static void BuildAlien(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.alienRock, skin.alienSoil, wallHeight, wallThickness, skin.pit, RockPieces(), ClayFloorTile);

            var decor = new GameObject("AlienDecor").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;
            var ball = ClayKit.Ball;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.alienGrounds);
            FarGround(decor, maze, skin.alienGrounds);

            // Umbrella trees where three or more walls meet (and at the outer corners), towering over the rock.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                int degree = 0;
                if (vx > 0 && HEdge(maze, vx - 1, vy)) degree++;
                if (vx < n && HEdge(maze, vx, vy)) degree++;
                if (vy > 0 && VEdge(maze, vx, vy - 1)) degree++;
                if (vy < n && VEdge(maze, vx, vy)) degree++;
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2;
                if (degree < 3 && !corner) continue;
                int key = Hash(vx * 811 + vy * 293 + 41);
                UmbrellaTree(decor, new Vector3(vx * c - half, 0f, vy * c - half), h + 0.6f + Rand01(key, 1) * 0.9f, key, skin, ball, true, 0.55f);
            }

            // Glowing moss: little patches in the dimension's colour scattered over the floor (none over holes).
            for (int cy = 0; cy < n; cy++)
            for (int cx = 0; cx < n; cx++)
            {
                var cell = new Vector2Int(cx, cy);
                int key = Hash(cx * 977 + cy * 131 + 5);
                if (!maze.IsActive(cell) || maze.IsHole(cell) || key % 5 > 1) continue;
                var centre = maze.CellCenter(cell);
                int patches = 1 + key % 3;
                for (int m = 0; m < patches; m++)
                {
                    float s = 0.18f + Rand01(key, 300 + m) * 0.22f;
                    var p = centre + new Vector3((Rand01(key, 310 + m) - 0.5f) * c * 0.7f, 0.012f + m * 0.002f, (Rand01(key, 320 + m) - 0.5f) * c * 0.7f);
                    Prop("GlowMoss", decor, PrimitiveType.Cylinder, p, Quaternion.Euler(0f, Rand01(key, 330 + m) * 180f, 0f), new Vector3(s, 0.006f, s * 0.75f), skin.alienCrystal, false);
                }
            }

            // Along each wall face: one patch of alien plants (or nothing now and then).
            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 9203);
                    var outN = normal * side;
                    var foot = center + outN * (t / 2f) + Vector3.down * (h / 2f);
                    var spot = foot + along * ((Rand01(key, 2) - 0.5f) * 1.4f);
                    switch (key % 8)
                    {
                        case 0:
                        case 1: BulbStalks(decor, spot, outN, key, skin, ball); break;
                        case 2: TubeCoral(decor, spot + outN * 0.3f, key, skin, ball); break;
                        case 3: Tendrils(decor, spot + outN * 0.22f, outN, key, skin, ball); break;
                        case 4: Crystals(decor, spot + outN * 0.2f, outN, key, skin); break;
                        case 5: EggPods(decor, spot, outN, along, key, skin, ball); break;
                        case 6: BulbStalks(decor, spot, outN, key, skin, ball); Crystals(decor, spot + outN * 0.2f + along * 0.5f, outN, key + 3, skin); break;
                        default: break;
                    }
                }
                index++;
            }

            // (The wilds beyond the maze are added separately: see AddAlienOutskirts.)
        }

        /// <summary>A tall alien tree: a smooth trunk topped by a wide, glowing-spotted umbrella cap.</summary>
        static void UmbrellaTree(Transform parent, Vector3 basePos, float height, int key, Skin skin, Mesh ball, bool shadows, float capScale = 1f)
        {
            float r = 0.16f + Rand01(key, 3) * 0.08f;
            // The trunk leans a little, then the cap sits square on top of it.
            var lean = Quaternion.Euler((Rand01(key, 4) - 0.5f) * 10f, 0f, (Rand01(key, 5) - 0.5f) * 10f);
            var top = basePos + lean * Vector3.up * height;
            Prop("AlienTrunk", parent, PrimitiveType.Capsule, (basePos + top) / 2f, lean, new Vector3(r * 2f, height / 2f, r * 2f), skin.alienStalk, shadows);
            Prop("AlienTrunkFoot", parent, ball, basePos + Vector3.up * 0.1f, Quaternion.identity, new Vector3(r * 4f, 0.4f, r * 4f), skin.alienStalk, shadows);
            float capR = (0.9f + Rand01(key, 6) * 0.6f) * capScale;
            Prop("AlienCap", parent, ball, top, Quaternion.Euler(0f, key % 360, 0f), new Vector3(capR * 2f, capR * 0.55f, capR * 2f), skin.alienPlant, shadows);
            // Glowing spots round the cap's rim, and a glowing bead hanging from its middle.
            int spots = 5 + key % 3;
            for (int s = 0; s < spots; s++)
            {
                float a = (s / (float)spots + Rand01(key, 30 + s) * 0.1f) * Mathf.PI * 2f;
                Prop("CapGlow", parent, ball, top + new Vector3(Mathf.Cos(a) * capR * 0.82f, -0.05f, Mathf.Sin(a) * capR * 0.82f), Quaternion.identity, Vector3.one * 0.14f * Mathf.Max(0.7f, capScale), skin.alienGlow, false);
            }
            Prop("CapBead", parent, ball, top + Vector3.down * 0.35f * capScale, Quaternion.identity, new Vector3(0.18f, 0.24f, 0.18f) * Mathf.Max(0.7f, capScale), skin.alienGlow, false);
        }

        /// <summary>Two to four slender stalks, each bending a little and holding up a glowing bulb.</summary>
        static void BulbStalks(Transform parent, Vector3 foot, Vector3 outN, int key, Skin skin, Mesh ball)
        {
            int count = 2 + key % 3;
            for (int m = 0; m < count; m++)
            {
                var b = foot + outN * (0.18f + Rand01(key, 10 + m) * 0.3f) + Quaternion.Euler(0f, 90f, 0f) * outN * ((Rand01(key, 20 + m) - 0.5f) * 0.6f);
                float tall = 0.45f + Rand01(key, 30 + m) * 0.9f;
                var tilt = Quaternion.Euler((Rand01(key, 40 + m) - 0.5f) * 24f, 0f, (Rand01(key, 50 + m) - 0.5f) * 24f);
                var tip = b + tilt * Vector3.up * tall;
                Prop("BulbStalk", parent, PrimitiveType.Cylinder, (b + tip) / 2f, tilt, new Vector3(0.04f, tall / 2f, 0.04f), skin.alienPlant);
                float bulb = 0.12f + Rand01(key, 60 + m) * 0.1f;
                Prop("Bulb", parent, ball, tip + Vector3.up * bulb * 0.4f, tilt, new Vector3(bulb, bulb * 1.35f, bulb), skin.alienGlow, false);
            }
        }

        /// <summary>A cluster of hollow tubes, like coral, each with a glowing ring at its mouth.</summary>
        static void TubeCoral(Transform parent, Vector3 basePos, int key, Skin skin, Mesh ball)
        {
            int count = 3 + key % 4;
            for (int m = 0; m < count; m++)
            {
                float a = m * 2.4f + Rand01(key, 70 + m);
                var b = basePos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (m == 0 ? 0f : 0.12f + 0.06f * m);
                float tall = 0.35f + Rand01(key, 80 + m) * 0.75f, r = 0.07f + Rand01(key, 90 + m) * 0.05f;
                Prop("Tube", parent, PrimitiveType.Cylinder, b + Vector3.up * (tall / 2f), Quaternion.identity, new Vector3(r * 2f, tall / 2f, r * 2f), skin.alienPlant);
                Prop("TubeMouth", parent, PrimitiveType.Cylinder, b + Vector3.up * tall, Quaternion.identity, new Vector3(r * 2.3f, 0.02f, r * 2.3f), skin.alienGlow, false);
            }
        }

        /// <summary>A few curling tendrils (fern-like fronds rolling up at the tip), each tipped with a glow.</summary>
        static void Tendrils(Transform parent, Vector3 basePos, Vector3 outN, int key, Skin skin, Mesh ball)
        {
            int count = 2 + key % 2;
            for (int m = 0; m < count; m++)
            {
                var dir = (Quaternion.Euler(0f, (m - (count - 1) / 2f) * 45f, 0f) * outN * 0.35f + Vector3.up).normalized;
                var axis = Vector3.Cross(Vector3.up, outN).normalized * (m % 2 == 0 ? 1f : -1f);
                var p = basePos + Quaternion.Euler(0f, 90f, 0f) * outN * ((m - (count - 1) / 2f) * 0.22f);
                float len = 0.22f + Rand01(key, 100 + m) * 0.08f, r = 0.04f;
                for (int i = 0; i < 5; i++)
                {
                    var q = p + dir * len;
                    Prop("Tendril", parent, PrimitiveType.Cylinder, (p + q) / 2f, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(r * 2f, len / 2f, r * 2f), skin.alienPlant);
                    dir = (Quaternion.AngleAxis(26f + i * 14f, axis) * dir).normalized;
                    r *= 0.85f; len *= 0.85f;
                    p = q;
                }
                Prop("TendrilTip", parent, ball, p, Quaternion.identity, Vector3.one * 0.09f, skin.alienGlow, false);
            }
        }

        /// <summary>Tall glowing crystal shards growing out of the ground at angles.</summary>
        static void Crystals(Transform parent, Vector3 basePos, Vector3 outN, int key, Skin skin)
        {
            int count = 2 + key % 3;
            for (int m = 0; m < count; m++)
            {
                float tall = 0.4f + Rand01(key, 110 + m) * 0.8f, w = 0.1f + Rand01(key, 120 + m) * 0.08f;
                var tilt = Quaternion.Euler((Rand01(key, 130 + m) - 0.5f) * 40f, Rand01(key, 140 + m) * 90f, (Rand01(key, 150 + m) - 0.5f) * 40f);
                var b = basePos + Quaternion.Euler(0f, 90f, 0f) * outN * ((m - (count - 1) / 2f) * 0.16f);
                Prop("Crystal", parent, PrimitiveType.Cube, b + tilt * Vector3.up * (tall / 2f), tilt, new Vector3(w, tall, w), skin.alienCrystal, false);
                // A pointed tip: a smaller cube turned 45 degrees on the end.
                Prop("CrystalTip", parent, PrimitiveType.Cube, b + tilt * Vector3.up * tall, tilt * Quaternion.Euler(45f, 0f, 45f), Vector3.one * w * 0.7f, skin.alienCrystal, false);
            }
        }

        /// <summary>A clutch of glowing egg pods half sunk in the soil at the foot of a wall.</summary>
        static void EggPods(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin, Mesh ball)
        {
            int count = 3 + key % 4;
            for (int m = 0; m < count; m++)
            {
                float s = 0.14f + Rand01(key, 160 + m) * 0.12f;
                var b = foot + along * ((Rand01(key, 170 + m) - 0.5f) * 0.9f) + outN * (s * 0.6f + 0.06f + Rand01(key, 180 + m) * 0.2f);
                Prop("EggPod", parent, ball, b + Vector3.up * s * 0.45f, Quaternion.Euler((Rand01(key, 190 + m) - 0.5f) * 30f, 0f, (Rand01(key, 195 + m) - 0.5f) * 30f),
                    new Vector3(s, s * 1.4f, s), m % 3 == 0 ? skin.alienGlow : skin.alienPlant, false);
            }
        }

        // ---------------- Prison Break ----------------

        /// <summary>
        /// Prison Break: the maze as a cell block at night. Walls are painted cinder block with a
        /// dark two-tone band along the bottom; the floor is steel diamond plate with a painted
        /// stripe along the foot of every wall in the dimension's colour. Barred cell doors (also
        /// in the dimension's colour, a dark cell behind them), steel bunks, toilet-and-sink units,
        /// high barred windows, caged lamps and scratched tally marks line the corridors; concrete
        /// columns stand where walls meet. Outside: a concrete yard inside a high perimeter wall
        /// topped with razor wire, with a guard tower at each corner (their searchlights sweep the
        /// maze; they move, so they're added separately, see <see cref="AddSearchlights"/>).
        /// </summary>
        public static void BuildPrison(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.prisonWall, skin.prisonFloor, wallHeight, wallThickness, skin.pit, PanelPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("CellBlock").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;

            Decor("Grounds", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.prisonYard);
            FarGround(decor, maze, skin.prisonSea, 3f);   // (out past the yard, the bay carries on)

            // Concrete columns where three or more walls meet (and at the outer corners).
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                int degree = 0;
                if (vx > 0 && HEdge(maze, vx - 1, vy)) degree++;
                if (vx < n && HEdge(maze, vx, vy)) degree++;
                if (vy > 0 && VEdge(maze, vx, vy - 1)) degree++;
                if (vy < n && VEdge(maze, vx, vy)) degree++;
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2;
                if (degree < 3 && !corner) continue;
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                Prop("Column", decor, PrimitiveType.Cube, p + Vector3.up * (h / 2f + 0.06f), Quaternion.identity, new Vector3(0.52f, h + 0.12f, 0.52f), skin.prisonConcrete);
            }

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
                var mid = center + Vector3.down * (h / 2f);

                // A concrete cap along the top of the wall.
                Prop("WallCap", decor, PrimitiveType.Cube, mid + Vector3.up * (h + 0.04f), Quaternion.identity, Long(c, 0.08f, t + 0.08f), skin.prisonConcrete);

                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 8117);
                    var outN = normal * side;
                    var foot = mid + outN * (t / 2f);

                    // A face looking out of the cell block is the building's outside wall.
                    if (FacesOutside(maze, foot, outN, c))
                    {
                        PrisonExterior(decor, maze, center, foot, outN, along, alongX, key, skin, c, h, t);
                        continue;
                    }

                    // Two-tone paint: a dark band along the bottom of the wall, with a thin line on top.
                    Prop("PaintBand", decor, PrimitiveType.Cube, foot + outN * 0.01f + Vector3.up * 0.55f, Quaternion.identity, Long(c * 0.96f, 1.1f, 0.02f), skin.prisonPaint, false);
                    Prop("PaintLine", decor, PrimitiveType.Cube, foot + outN * 0.015f + Vector3.up * 1.13f, Quaternion.identity, Long(c * 0.96f, 0.05f, 0.025f), skin.prisonStripe, false);

                    // The painted stripe on the floor along the wall (none over a hole). Stripes from walls
                    // that meet overlap at corners: the north-south ones sit a few millimetres higher, so
                    // one is always cleanly on top (no flicker).
                    var beside = maze.WorldToMap(foot + outN * (c * 0.4f));
                    var cell = new Vector2Int(Mathf.FloorToInt(beside.x), Mathf.FloorToInt(beside.y));
                    if (maze.IsActive(cell) && !maze.IsHole(cell))
                        Prop("FloorStripe", decor, PrimitiveType.Cube, foot + outN * 0.22f + Vector3.up * (alongX ? 0.006f : 0.010f), turn,
                            new Vector3(c - t * 0.5f, 0.008f, 0.12f), skin.prisonStripe, false);

                    float a = (Rand01(key, 1) - 0.5f) * 0.8f;
                    var spot = foot + along * a;
                    switch (key % 9)
                    {
                        case 0:
                        case 1: CellDoor(decor, spot, outN, along, alongX, skin); break;
                        case 2: Bunk(decor, spot, outN, along, alongX, skin); break;
                        case 3: ToiletSink(decor, spot, outN, along, alongX, skin); break;
                        case 4: // a small high window with bars
                        {
                            var b = spot + Vector3.up * 2.3f;
                            Prop("WindowHole", decor, PrimitiveType.Cube, b + outN * 0.012f, Quaternion.identity, Long(0.8f, 0.45f, 0.02f), skin.prisonGlass, false);
                            Prop("WindowSill", decor, PrimitiveType.Cube, b + outN * 0.05f + Vector3.down * 0.25f, Quaternion.identity, Long(0.9f, 0.05f, 0.1f), skin.prisonConcrete);
                            for (int k = -1; k <= 1; k++)
                                Prop("WindowBar", decor, PrimitiveType.Cylinder, b + along * (k * 0.22f) + outN * 0.05f, Quaternion.identity, new Vector3(0.035f, 0.24f, 0.035f), skin.prisonSteel);
                            break;
                        }
                        case 5: // a caged wall lamp
                        {
                            var b = spot + Vector3.up * 2.45f;
                            Prop("LampMount", decor, PrimitiveType.Cube, b + outN * 0.04f, Quaternion.identity, Long(0.5f, 0.16f, 0.06f), skin.prisonSteel);
                            Prop("Lamp", decor, PrimitiveType.Cube, b + outN * 0.1f, Quaternion.identity, Long(0.42f, 0.1f, 0.08f), skin.prisonLamp, false);
                            for (int k = -1; k <= 1; k++)
                                Prop("LampCage", decor, PrimitiveType.Cube, b + along * (k * 0.2f) + outN * 0.13f, Quaternion.identity, Long(0.015f, 0.16f, 0.015f), skin.prisonSteel, false);
                            Prop("LampCage", decor, PrimitiveType.Cube, b + outN * 0.155f, Quaternion.identity, Long(0.46f, 0.015f, 0.015f), skin.prisonSteel, false);
                            break;
                        }
                        case 6: // tally marks scratched into the paint: bundles of five
                        {
                            int groups = 2 + key / 9 % 3;
                            for (int g = 0; g < groups; g++)
                            {
                                var b = spot + along * ((g - (groups - 1) / 2f) * 0.3f) + Vector3.up * 0.75f + outN * 0.023f;
                                for (int k = 0; k < 4; k++)
                                    Prop("Tally", decor, PrimitiveType.Cube, b + along * ((k - 1.5f) * 0.045f), Quaternion.identity, Long(0.012f, 0.2f, 0.005f), skin.prisonDark, false);
                                Prop("Tally", decor, PrimitiveType.Cube, b, Quaternion.AngleAxis(alongX ? 60f : -60f, normal), Long(0.012f, 0.24f, 0.005f), skin.prisonDark, false);
                            }
                            break;
                        }
                        default: break;
                    }
                }
                index++;
            }

            BuildPrisonYard(decor, maze, skin);
        }

        /// <summary>
        /// The cell block's outside wall on one stretch: precast concrete panels over a dark plinth,
        /// a coil of razor wire on brackets along the top. Most stretches carry something: tall slit
        /// windows with a bar down each, a floodlight, a steel security door (frame in the dimension's
        /// colour) with a keypad and a step, a security camera, a drainpipe and vent, or a warning sign.
        /// </summary>
        static void PrisonExterior(Transform parent, MazeLayout maze, Vector3 center, Vector3 foot, Vector3 outN, Vector3 along, bool alongX,
            int key, Skin skin, float c, float h, float t)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            const float face = 0.07f;                    // how far the panels stand off the block
            var (start, end) = FacingSpan(maze, center, outN, alongX, c, t, face, 0.26f);
            float len = end - start;
            var mid = foot + along * ((start + end) / 2f);
            float inset = Mathf.Max(0f, len - 0.1f);

            // Precast panels (flat, so cached and shared; 3 m texture repeats divide 24 m).
            var panelStyle = new ClayKit.BoxStyle { round = 0.01f, wobble = 0f, freq = 1f, spacing = 1.5f, uvTile = new Vector2(3f, 3f), topV = -1f };
            ClayPiece("OuterPanels", parent, mid + outN * (face / 2f) + Vector3.up * (h / 2f), Long(len, h, face), panelStyle, skin.prisonOuter, true);
            Prop("Plinth", parent, PrimitiveType.Cube, mid + outN * (face + 0.03f) + Vector3.up * 0.3f, Quaternion.identity, Long(inset, 0.6f, 0.06f), skin.prisonPaint);

            // Razor wire along the top, on angled brackets leaning out over the yard.
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 1.1f));
            var lean = Quaternion.FromToRotation(Vector3.up, (Vector3.up + outN * 0.5f).normalized);
            for (int k = 0; k < posts; k++)
            {
                var pp = mid + along * ((k + 0.5f) / posts * len - len / 2f) + outN * 0.04f + Vector3.up * (h + 0.08f);
                Prop("WireBracket", parent, PrimitiveType.Cube, pp + lean * Vector3.up * 0.22f, lean, new Vector3(0.04f, 0.44f, 0.04f), skin.prisonSteel);
            }
            Prop("RazorWire", parent, RazorWireMesh(len, 0.2f), mid + outN * 0.2f + Vector3.up * (h + 0.36f), Quaternion.LookRotation(along), Vector3.one, skin.prisonWire, false);

            var w = mid + along * (((key / 7) % 3 - 1) * 0.3f * Mathf.Clamp01((len - 1.6f) / 1f)) + outN * face;   // the panel face
            switch (key % 7)
            {
                case 0:
                case 1: // tall slit windows, a bar down each
                {
                    int count = 2 + (key / 49) % 2;
                    for (int k = 0; k < count; k++)
                    {
                        var b = w + along * ((k - (count - 1) / 2f) * 0.55f) + Vector3.up * 1.9f;
                        Prop("SlitFrame", parent, PrimitiveType.Cube, b + outN * 0.02f, Quaternion.identity, Long(0.34f, 1.3f, 0.04f), skin.prisonConcrete);
                        Prop("SlitGlass", parent, PrimitiveType.Cube, b + outN * 0.045f, Quaternion.identity, Long(0.18f, 1.1f, 0.01f), skin.prisonGlass, false);
                        Prop("SlitBar", parent, PrimitiveType.Cylinder, b + outN * 0.06f, Quaternion.identity, new Vector3(0.03f, 0.55f, 0.03f), skin.prisonSteel);
                        Prop("SlitSill", parent, PrimitiveType.Cube, b + outN * 0.05f + Vector3.down * 0.68f, Quaternion.identity, Long(0.42f, 0.06f, 0.1f), skin.prisonConcrete);
                    }
                    break;
                }
                case 2: // a floodlight, lighting the foot of the wall
                {
                    var b = w + Vector3.up * (h - 0.45f);
                    Prop("FloodArm", parent, PrimitiveType.Cube, b + outN * 0.14f, Quaternion.identity, Long(0.08f, 0.08f, 0.28f), skin.prisonSteel);
                    Prop("FloodHousing", parent, PrimitiveType.Cube, b + outN * 0.32f + Vector3.down * 0.04f, Quaternion.identity, Long(0.5f, 0.16f, 0.3f), skin.prisonSteel);
                    Prop("FloodLamp", parent, PrimitiveType.Cube, b + outN * 0.32f + Vector3.down * 0.125f, Quaternion.identity, Long(0.42f, 0.02f, 0.24f), skin.prisonLamp, false);
                    break;
                }
                case 3: // a steel security door, a keypad beside it and a concrete step
                {
                    const float dw = 0.95f, dh = 2.2f;
                    Prop("DoorLeaf", parent, PrimitiveType.Cube, w + outN * 0.02f + Vector3.up * (dh / 2f), Quaternion.identity, Long(dw, dh, 0.04f), skin.prisonSteel);
                    foreach (float s in new[] { -1f, 1f })
                        Prop("DoorFrame", parent, PrimitiveType.Cube, w + along * (s * (dw / 2f + 0.05f)) + outN * 0.035f + Vector3.up * (dh / 2f), Quaternion.identity, Long(0.1f, dh, 0.07f), skin.prisonBars);
                    Prop("DoorFrame", parent, PrimitiveType.Cube, w + outN * 0.035f + Vector3.up * (dh + 0.05f), Quaternion.identity, Long(dw + 0.2f, 0.1f, 0.07f), skin.prisonBars);
                    Prop("DoorWindow", parent, PrimitiveType.Cube, w + outN * 0.045f + Vector3.up * 1.6f, Quaternion.identity, Long(0.22f, 0.34f, 0.01f), skin.prisonGlass, false);
                    Prop("DoorPlate", parent, PrimitiveType.Cube, w + outN * 0.045f + Vector3.up * 0.3f, Quaternion.identity, Long(dw - 0.1f, 0.4f, 0.01f), skin.prisonConcrete, false);
                    Prop("DoorHandle", parent, PrimitiveType.Cube, w + along * (dw / 2f - 0.14f) + outN * 0.06f + Vector3.up * 1.05f, Quaternion.identity, Long(0.04f, 0.2f, 0.04f), skin.prisonDark);
                    var kp = w + along * (dw / 2f + 0.32f) + Vector3.up * 1.3f;
                    Prop("Keypad", parent, PrimitiveType.Cube, kp + outN * 0.03f, Quaternion.identity, Long(0.14f, 0.2f, 0.05f), skin.prisonDark);
                    Prop("KeypadLight", parent, PrimitiveType.Cube, kp + outN * 0.056f + Vector3.up * 0.07f, Quaternion.identity, Long(0.08f, 0.025f, 0.005f), skin.prisonLamp, false);
                    Prop("DoorStep", parent, PrimitiveType.Cube, w + outN * 0.25f + Vector3.up * 0.07f, Quaternion.identity, Long(dw + 0.5f, 0.14f, 0.45f), skin.prisonConcrete);
                    Prop("DoorLamp", parent, PrimitiveType.Cube, w + outN * 0.06f + Vector3.up * (dh + 0.3f), Quaternion.identity, Long(0.3f, 0.12f, 0.1f), skin.prisonLamp, false);
                    break;
                }
                case 4: // a security camera on a bracket, peering down along the wall
                {
                    var b = w + Vector3.up * (h - 0.4f);
                    Prop("CamMount", parent, PrimitiveType.Cube, b + outN * 0.02f, Quaternion.identity, Long(0.14f, 0.18f, 0.04f), skin.prisonSteel);
                    Prop("CamArm", parent, PrimitiveType.Cube, b + outN * 0.16f, Quaternion.identity, Long(0.05f, 0.05f, 0.26f), skin.prisonSteel);
                    var look = (outN + along * (((key / 49) % 2 == 0) ? 0.8f : -0.8f) + Vector3.down * 0.6f).normalized;
                    var rot = Quaternion.LookRotation(look);
                    var cam = b + outN * 0.3f + Vector3.down * 0.06f;
                    Prop("Camera", parent, PrimitiveType.Cube, cam, rot, new Vector3(0.14f, 0.14f, 0.34f), skin.prisonSteel);
                    Prop("CamHood", parent, PrimitiveType.Cube, cam + rot * new Vector3(0f, 0.085f, 0.03f), rot, new Vector3(0.18f, 0.02f, 0.4f), skin.prisonDark);
                    Prop("CamLens", parent, PrimitiveType.Cylinder, cam + rot * Vector3.forward * 0.17f, rot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.09f, 0.01f, 0.09f), skin.prisonDark, false);
                    Prop("CamLight", parent, ClayKit.Ball, cam + rot * new Vector3(0.05f, 0.04f, 0.17f), Quaternion.identity, Vector3.one * 0.025f, skin.prisonStripe, false);
                    break;
                }
                case 5: // a drainpipe down the wall and a vent grille beside it
                {
                    float px = (((key / 49) % 2 == 0) ? -1f : 1f) * Mathf.Max(0f, len / 2f - 0.35f);
                    var p = mid + along * px + outN * (face + 0.09f);
                    Prop("Drainpipe", parent, PrimitiveType.Cylinder, p + Vector3.up * (h / 2f - 0.05f), Quaternion.identity, new Vector3(0.11f, h / 2f - 0.05f, 0.11f), skin.prisonSteel);
                    Prop("PipeHead", parent, PrimitiveType.Cube, p + Vector3.up * (h - 0.15f), Quaternion.identity, Long(0.22f, 0.2f, 0.2f), skin.prisonSteel);
                    for (int k = 1; k <= 2; k++)
                        Prop("PipeClip", parent, PrimitiveType.Cube, p - outN * 0.04f + Vector3.up * (h * k / 3f), Quaternion.identity, Long(0.15f, 0.04f, 0.1f), skin.prisonDark);
                    var v = mid + along * (-px * 0.35f) + outN * face + Vector3.up * 0.95f;
                    Prop("Vent", parent, PrimitiveType.Cube, v + outN * 0.02f, Quaternion.identity, Long(0.6f, 0.42f, 0.04f), skin.prisonSteel);
                    for (int k = 0; k < 5; k++)
                        Prop("VentSlat", parent, PrimitiveType.Cube, v + outN * 0.045f + Vector3.up * ((k - 2f) * 0.07f), Quaternion.identity, Long(0.52f, 0.025f, 0.01f), skin.prisonDark, false);
                    break;
                }
                case 6: // a warning sign in the dimension's colour, bordered in black
                {
                    var b = w + Vector3.up * 1.7f;
                    Prop("SignBack", parent, PrimitiveType.Cube, b + outN * 0.01f, Quaternion.identity, Long(0.7f, 0.46f, 0.02f), skin.prisonDark);
                    Prop("Sign", parent, PrimitiveType.Cube, b + outN * 0.022f, Quaternion.identity, Long(0.62f, 0.38f, 0.01f), skin.prisonStripe, false);
                    for (int k = 0; k < 3; k++)   // three lines of "lettering"
                        Prop("SignText", parent, PrimitiveType.Cube, b + outN * 0.028f + Vector3.up * (0.09f - k * 0.09f), Quaternion.identity, Long(k == 0 ? 0.44f : 0.34f, 0.04f, 0.005f), skin.prisonDark, false);
                    break;
                }
            }
        }

        /// <summary>A barred cell door (bars and frame in the dimension's colour) over a dark cell, with a steel lock box.</summary>
        static void CellDoor(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            const float w = 1.2f, dh = 2.3f;
            // The dark cell seen through the bars.
            Prop("Cell", parent, PrimitiveType.Cube, foot + outN * 0.012f + Vector3.up * (dh / 2f), Quaternion.identity, Long(w, dh, 0.02f), skin.prisonDark, false);
            var face = foot + outN * 0.1f;
            // Frame: two uprights, a header and a sill.
            foreach (float s in new[] { -1f, 1f })
                Prop("DoorPost", parent, PrimitiveType.Cube, face + along * (s * (w / 2f + 0.04f)) + Vector3.up * (dh / 2f), Quaternion.identity, Long(0.08f, dh, 0.12f), skin.prisonBars);
            Prop("DoorHeader", parent, PrimitiveType.Cube, face + Vector3.up * (dh + 0.05f), Quaternion.identity, Long(w + 0.16f, 0.1f, 0.12f), skin.prisonBars);
            // Bars, with flat cross-bands low, in the middle and high.
            const int bars = 7;
            for (int k = 0; k < bars; k++)
                Prop("Bar", parent, PrimitiveType.Cylinder, face + along * ((k - (bars - 1) / 2f) * (w / bars)) + Vector3.up * (dh / 2f), Quaternion.identity,
                    new Vector3(0.045f, dh / 2f, 0.045f), skin.prisonBars);
            foreach (float y in new[] { 0.12f, 1.05f, dh - 0.12f })
                Prop("DoorBand", parent, PrimitiveType.Cube, face + Vector3.up * y, Quaternion.identity, Long(w, 0.06f, 0.06f), skin.prisonBars);
            Prop("Lock", parent, PrimitiveType.Cube, face + along * (w / 2f - 0.12f) + Vector3.up * 1.05f + outN * 0.02f, Quaternion.identity, Long(0.16f, 0.24f, 0.1f), skin.prisonSteel);
        }

        /// <summary>A two-tier steel bunk against the wall, with thin mattresses.</summary>
        static void Bunk(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            const float len = 1.9f, depth = 0.75f;
            var mid = foot + outN * (depth / 2f + 0.02f);
            foreach (float s in new[] { -1f, 1f })
            foreach (float d in new[] { -1f, 1f })
                Prop("BunkPost", parent, PrimitiveType.Cube, mid + along * (s * len / 2f) + outN * (d * depth / 2f) + Vector3.up * 0.8f, Quaternion.identity, new Vector3(0.05f, 1.6f, 0.05f), skin.prisonSteel);
            foreach (float y in new[] { 0.42f, 1.32f })
            {
                Prop("BunkFrame", parent, PrimitiveType.Cube, mid + Vector3.up * y, Quaternion.identity, Long(len, 0.05f, depth), skin.prisonSteel);
                Prop("Mattress", parent, PrimitiveType.Cube, mid + Vector3.up * (y + 0.08f), Quaternion.identity, Long(len - 0.08f, 0.11f, depth - 0.06f), skin.prisonMattress);
            }
        }

        /// <summary>A steel toilet-and-sink unit against the wall, with a polished steel mirror above.</summary>
        static void ToiletSink(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            Prop("ToiletBase", parent, PrimitiveType.Cylinder, foot + outN * 0.32f + Vector3.up * 0.2f, Quaternion.identity, new Vector3(0.36f, 0.2f, 0.42f), skin.prisonSteel);
            Prop("ToiletBowl", parent, PrimitiveType.Cylinder, foot + outN * 0.34f + Vector3.up * 0.405f, Quaternion.identity, new Vector3(0.3f, 0.01f, 0.36f), skin.prisonDark, false);
            Prop("Cistern", parent, PrimitiveType.Cube, foot + outN * 0.09f + Vector3.up * 0.55f, Quaternion.identity, Long(0.5f, 0.6f, 0.16f), skin.prisonSteel);
            Prop("Sink", parent, PrimitiveType.Cube, foot + outN * 0.17f + Vector3.up * 0.9f, Quaternion.identity, Long(0.5f, 0.1f, 0.3f), skin.prisonSteel);
            Prop("Mirror", parent, PrimitiveType.Cube, foot + outN * 0.015f + Vector3.up * 1.55f, Quaternion.identity, Long(0.4f, 0.5f, 0.02f), skin.prisonSteel);
        }

        /// <summary>The yard: a high concrete perimeter wall topped with razor wire, and a guard tower at each corner.</summary>
        static void BuildPrisonYard(Transform parent, MazeLayout maze, Skin skin)
        {
            float half = maze.HalfExtent, ring = PerimeterRing(maze);
            const float wallH = 6f, wallT = 0.8f;
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward;
                var side = rot * Vector3.right;
                float length = ring * 2f;
                Prop("PerimeterWall", parent, PrimitiveType.Cube, outward * ring + Vector3.up * (wallH / 2f - 0.2f), rot, new Vector3(length + wallT, wallH, wallT), skin.prisonConcrete, false);
                // Razor wire: one continuous bladed coil along the whole top of the wall.
                Prop("RazorWire", parent, RazorWireMesh(length, 0.42f), outward * ring + Vector3.up * (wallH + 0.4f), Quaternion.LookRotation(side), Vector3.one, skin.prisonWire, false);
            }
            for (int s = 0; s < 4; s++)
            {
                var basePos = TowerPosition(maze, s);
                // Four legs, a cabin with dark windows all round, a flat roof and the searchlight housing.
                foreach (var (dx, dz) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
                    Prop("TowerLeg", parent, PrimitiveType.Cube, basePos + new Vector3(dx * 1.4f, 4.5f, dz * 1.4f), Quaternion.identity, new Vector3(0.35f, 9f, 0.35f), skin.prisonConcrete, false);
                Prop("TowerCabin", parent, PrimitiveType.Cube, basePos + Vector3.up * 10.2f, Quaternion.identity, new Vector3(3.6f, 2.4f, 3.6f), skin.prisonConcrete, false);
                Prop("TowerWindows", parent, PrimitiveType.Cube, basePos + Vector3.up * 10.5f, Quaternion.identity, new Vector3(3.64f, 1.0f, 3.64f), skin.prisonGlass, false);
                Prop("TowerRoof", parent, PrimitiveType.Cube, basePos + Vector3.up * 11.55f, Quaternion.identity, new Vector3(4.4f, 0.3f, 4.4f), skin.prisonSteel, false);
                Prop("TowerFloor", parent, PrimitiveType.Cube, basePos + Vector3.up * 9f, Quaternion.identity, new Vector3(4.4f, 0.25f, 4.4f), skin.prisonConcrete, false);
            }
            BuildPrisonYardProps(parent, maze, skin);
        }

        /// <summary>
        /// What fills the exercise yard between the cell block and the perimeter wall (more of it
        /// round a bigger maze): a basketball court and a parked prison bus when there's room,
        /// picnic tables, pull-up bars and yard lamps.
        /// </summary>
        static void BuildPrisonYardProps(Transform parent, MazeLayout maze, Skin skin)
        {
            var rng = new System.Random(1962);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, ring = PerimeterRing(maze);
            float inner = half + 3f, outer = ring - 1.2f;
            var space = new Spacing();
            for (int s = 0; s < 4; s++) space.Add(TowerPosition(maze, s), 3.5f); // the guard towers' legs

            // A walking track painted round the cell block: two lines in the dimension's colour.
            foreach (float d in new[] { half + 1.8f, half + 3.0f })
                for (int s = 0; s < 4; s++)
                {
                    var rot = Quaternion.Euler(0f, s * 90f, 0f);
                    Prop("TrackLine", parent, PrimitiveType.Cube, rot * Vector3.forward * d + Vector3.up * 0.02f, rot, new Vector3(d * 2f + 0.15f, 0.03f, 0.15f), skin.prisonStripe, false);
                }

            // Fenced exercise pens: steel posts and rails round a square of yard, a gate gap at the front.
            int pens = CountForYard(inner + 1f, outer, 0.06f, 1, 12);
            for (int k = 0; k < pens; k++)
            {
                float size = 5f + R() * 2f;
                if (!space.InYard(rng, inner + 1f, outer, size * 0.72f, out var p, gap: 1f)) continue;
                var rot = Quaternion.Euler(0f, R() < 0.5f ? 0f : 90f, 0f);
                for (int side = 0; side < 4; side++)
                {
                    var srot = rot * Quaternion.Euler(0f, side * 90f, 0f);
                    var mid = p + srot * new Vector3(0f, 0f, size / 2f);
                    float len = side == 0 ? size * 0.6f : size;           // the front side leaves a gate gap
                    var off = side == 0 ? srot * new Vector3(size * 0.2f, 0f, 0f) : Vector3.zero;
                    foreach (float y in new[] { 0.3f, 1.4f, 2.5f })
                        Prop("PenRail", parent, PrimitiveType.Cube, mid + off + Vector3.up * y, srot, new Vector3(len, 0.09f, 0.09f), skin.prisonStripe, false);
                    if (side == 0) // the gate's own post, where the front rails stop
                        Prop("PenPost", parent, PrimitiveType.Cylinder, mid + srot * new Vector3(-size * 0.1f, 1.3f, 0f), Quaternion.identity, new Vector3(0.14f, 1.3f, 0.14f), skin.prisonStripe, false);
                    Prop("PenPost", parent, PrimitiveType.Cylinder, p + srot * new Vector3(size / 2f, 1.3f, size / 2f), Quaternion.identity, new Vector3(0.14f, 1.3f, 0.14f), skin.prisonStripe, false);
                }
            }

            // A basketball court: a dark slab with painted lines and a hoop at each end.
            if (space.InYard(rng, inner, outer, 7.6f, out var court, gap: 1f))
            {
                var rot = Quaternion.Euler(0f, Mathf.Abs(court.x) > Mathf.Abs(court.z) ? 0f : 90f, 0f); // lengthways along the wall
                Prop("Court", parent, PrimitiveType.Cube, court + Vector3.up * 0.02f, rot, new Vector3(8f, 0.04f, 14f), skin.prisonDark, false);
                foreach (var (size, off) in new[] { (new Vector3(8f, 0.05f, 0.12f), new Vector3(0f, 0f, 7f)), (new Vector3(8f, 0.05f, 0.12f), new Vector3(0f, 0f, -7f)),
                                                    (new Vector3(0.12f, 0.05f, 14f), new Vector3(4f, 0f, 0f)), (new Vector3(0.12f, 0.05f, 14f), new Vector3(-4f, 0f, 0f)),
                                                    (new Vector3(8f, 0.05f, 0.12f), Vector3.zero) })
                    Prop("CourtLine", parent, PrimitiveType.Cube, court + rot * off + Vector3.up * 0.03f, rot, size, skin.prisonStripe, false);
                foreach (float e in new[] { -1f, 1f })
                {
                    var hoop = court + rot * new Vector3(0f, 0f, e * 6.6f);
                    var face = rot * Quaternion.Euler(0f, e > 0f ? 180f : 0f, 0f);
                    Prop("HoopPole", parent, PrimitiveType.Cylinder, hoop + rot * new Vector3(0f, 0f, e * 0.6f) + Vector3.up * 1.6f, Quaternion.identity, new Vector3(0.15f, 1.6f, 0.15f), skin.prisonSteel, false);
                    Prop("Backboard", parent, PrimitiveType.Cube, hoop + Vector3.up * 3.3f, face, new Vector3(1.6f, 1.0f, 0.06f), skin.prisonPaint, false);
                    Prop("Rim", parent, Torus, hoop + face * new Vector3(0f, 0f, 0.35f) + Vector3.up * 3.0f, Quaternion.identity, new Vector3(0.25f, 0.3f, 0.25f), skin.prisonStripe, false);
                }
            }

            // A prison bus parked by the wall: a long body, barred windows, dark wheels.
            // (Its footprint is taken as a 4 m circle: it's parked lengthways along the yard, which is narrow.)
            if (maze.size >= 13 && space.InYard(rng, inner + 1.5f, outer, 4f, out var bus, gap: 1.5f))
            {
                var rot = Quaternion.Euler(0f, Mathf.Abs(bus.x) > Mathf.Abs(bus.z) ? 0f : 90f, 0f);
                Prop("BusBody", parent, PrimitiveType.Cube, bus + Vector3.up * 1.7f, rot, new Vector3(2.5f, 2.6f, 11f), skin.prisonPaint, false);
                Prop("BusStripe", parent, PrimitiveType.Cube, bus + Vector3.up * 1.3f, rot, new Vector3(2.55f, 0.3f, 11.05f), skin.prisonStripe, false);
                foreach (float s in new[] { -1f, 1f })
                {
                    Prop("BusWindows", parent, PrimitiveType.Cube, bus + rot * new Vector3(s * 1.26f, 2.25f, 0.3f), rot, new Vector3(0.02f, 0.7f, 9f), skin.prisonGlass, false);
                    for (int b = 0; b < 12; b++)
                        Prop("BusBar", parent, PrimitiveType.Cube, bus + rot * new Vector3(s * 1.28f, 2.25f, -4.1f + b * 0.75f), rot, new Vector3(0.03f, 0.75f, 0.05f), skin.prisonSteel, false);
                    foreach (float z in new[] { -3.6f, 3.4f })
                        Prop("BusWheel", parent, PrimitiveType.Cylinder, bus + rot * new Vector3(s * 1.2f, 0.5f, z), rot * Quaternion.Euler(0f, 0f, 90f), new Vector3(1f, 0.18f, 1f), skin.prisonDark, false);
                }
                Prop("BusWindscreen", parent, PrimitiveType.Cube, bus + rot * new Vector3(0f, 2.3f, 5.51f), rot, new Vector3(2.2f, 0.9f, 0.02f), skin.prisonGlass, false);
            }

            // Picnic tables: a steel top with a bench each side.
            int tables = CountForYard(inner, outer, 0.14f, 4);
            for (int k = 0; k < tables; k++)
            {
                if (!space.InYard(rng, inner, outer, 1.3f, out var p, gap: 0.8f)) continue;
                var rot = Quaternion.Euler(0f, R() < 0.5f ? 0f : 90f, 0f);
                Prop("TableTop", parent, PrimitiveType.Cube, p + Vector3.up * 0.75f, rot, new Vector3(0.8f, 0.06f, 1.9f), skin.prisonPaint, false);
                Prop("TableLeg", parent, PrimitiveType.Cube, p + Vector3.up * 0.37f, rot, new Vector3(0.1f, 0.74f, 1.4f), skin.prisonSteel, false);
                foreach (float s in new[] { -1f, 1f })
                    Prop("TableBench", parent, PrimitiveType.Cube, p + rot * new Vector3(s * 0.75f, 0.45f, 0f), rot, new Vector3(0.3f, 0.05f, 1.9f), skin.prisonSteel, false);
            }

            // Pull-up bars: two posts and a bar.
            int bars = CountForYard(inner, outer, 0.035f, 3);
            for (int k = 0; k < bars; k++)
            {
                if (!space.InYard(rng, inner, outer, 1.1f, out var p, gap: 0.8f)) continue;
                var rot = Quaternion.Euler(0f, R() * 180f, 0f);
                foreach (float s in new[] { -1f, 1f })
                    Prop("BarPost", parent, PrimitiveType.Cylinder, p + rot * new Vector3(s * 0.9f, 1.2f, 0f), Quaternion.identity, new Vector3(0.12f, 1.2f, 0.12f), skin.prisonStripe, false);
                Prop("PullBar", parent, PrimitiveType.Cylinder, p + Vector3.up * 2.35f, rot * Quaternion.Euler(0f, 0f, 90f), new Vector3(0.08f, 0.95f, 0.08f), skin.prisonStripe, false);
            }

            // Yard lamps: a tall pole and a caged lamp.
            int lamps = CountForYard(inner, outer, 0.05f, 4);
            for (int k = 0; k < lamps; k++)
            {
                if (!space.InYard(rng, inner - 1f, outer, 0.3f, out var p, gap: 3f)) continue;
                Prop("YardLampPole", parent, PrimitiveType.Cylinder, p + Vector3.up * 2.5f, Quaternion.identity, new Vector3(0.14f, 2.5f, 0.14f), skin.prisonSteel, false);
                Prop("YardLamp", parent, PrimitiveType.Cube, p + Vector3.up * 5.1f, Quaternion.identity, new Vector3(0.5f, 0.25f, 0.5f), skin.prisonLamp, false);
            }
        }

        /// <summary>Distance from the centre to the perimeter wall.</summary>
        static float PerimeterRing(MazeLayout maze) => maze.HalfExtent * 1.45f + 7f;

        /// <summary>Where guard tower s (0-3) stands: on the corners of the perimeter wall.</summary>
        static Vector3 TowerPosition(MazeLayout maze, int s)
        {
            float r = PerimeterRing(maze);
            var dir = Quaternion.Euler(0f, 45f + s * 90f, 0f) * Vector3.forward;
            return new Vector3(Mathf.Sign(dir.x) * r, 0f, Mathf.Sign(dir.z) * r);
        }

        /// <summary>
        /// A searchlight on each guard tower, its beam sweeping slowly back and forth across the
        /// maze with a bright spot where it lands. (They move, so they stay out of the combined maze.)
        /// </summary>
        public static void AddSearchlights(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            var holder = new GameObject("Searchlights").transform;
            holder.SetParent(parent, false);
            for (int s = 0; s < 4; s++)
            {
                var lamp = TowerPosition(maze, s) + Vector3.up * 12.1f;
                var root = new GameObject("Searchlight").transform;
                root.SetParent(holder, false);
                root.gameObject.layer = layer;
                var head = MovingPart(root, PrimitiveType.Cylinder, lamp, new Vector3(0.7f, 0.35f, 0.7f), skin.prisonSteel, layer).transform;
                var beam = MovingPart(root, PrimitiveType.Cube, Vector3.zero, Vector3.one, skin.prisonBeam, layer);
                beam.GetComponent<MeshFilter>().sharedMesh = Cone;
                var spot = MovingPart(root, PrimitiveType.Cylinder, Vector3.zero, Vector3.one, skin.prisonBeam, layer).transform;
                var sweep = root.gameObject.AddComponent<SearchlightSweep>();
                sweep.head = head;
                sweep.beam = beam.transform;
                sweep.spot = spot;
                sweep.lamp = lamp;
                sweep.reach = maze.HalfExtent * 0.85f;
                sweep.phase = s * 1.7f;
                sweep.speed = 0.22f + 0.04f * s;
            }
        }

        // A torus (a ring of radius 1 around the Y axis, tube radius 0.12), built once and shared: razor-wire coils.
        static Mesh s_torus;
        internal static Mesh Torus
        {
            get
            {
                if (s_torus != null) return s_torus;
                const int ringSegs = 14, tubeSegs = 5;
                const float tube = 0.12f;
                var verts = new List<Vector3>();
                var normals = new List<Vector3>();
                var tris = new List<int>();
                for (int i = 0; i <= ringSegs; i++)
                {
                    float a = i / (float)ringSegs * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    for (int j = 0; j <= tubeSegs; j++)
                    {
                        float b = j / (float)tubeSegs * Mathf.PI * 2f;
                        var nrm = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                        verts.Add(dir + nrm * tube);
                        normals.Add(nrm);
                    }
                }
                for (int i = 0; i < ringSegs; i++)
                for (int j = 0; j < tubeSegs; j++)
                {
                    int a0 = i * (tubeSegs + 1) + j, a1 = a0 + 1, b0 = a0 + tubeSegs + 1, b1 = b0 + 1;
                    tris.Add(a0); tris.Add(a1); tris.Add(b0);
                    tris.Add(a1); tris.Add(b1); tris.Add(b0);
                }
                s_torus = new Mesh { name = "RazorCoil" };
                s_torus.SetVertices(verts);
                s_torus.SetNormals(normals);
                s_torus.SetTriangles(tris, 0);
                s_torus.RecalculateBounds();
                return s_torus;
            }
        }

        // ---------------- Space Station ----------------

        /// <summary>
        /// Space Station: the maze as the corridors of an advanced station. Walls are white hull
        /// panels with seams; light strips in the dimension's colour run along every wall (high up
        /// and at the floor); consoles with glowing screens, conduits and vents line the corridors;
        /// lit pillars stand where walls meet; the floor is metal grating. The maze sits on an open
        /// deck rimmed with light, floating in space: stars all round, a planet below, and the
        /// station's outer modules and solar arrays drifting nearby.
        /// </summary>
        public static void BuildSpace(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.spaceWall, skin.spaceFloor, wallHeight, wallThickness, skin.pit, PanelPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("StationDecor").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;

            // The deck the maze stands on, edged with light, and space beyond it.
            float deck = half * 2f + 16f;
            skin.spaceDeck.SetTextureScale("_BaseMap", new Vector2(deck / 3f, deck / 3f));
            Decor("Deck", decor, new Vector3(0f, -0.15f, 0f), new Vector3(deck, 0.2f, deck), skin.spaceDeck);
            for (int s = 0; s < 4; s++)
            {
                var dir = Quaternion.Euler(0f, s * 90f, 0f) * Vector3.forward;
                var across = Quaternion.Euler(0f, s * 90f + 90f, 0f) * Vector3.forward;
                var pos = dir * (deck / 2f) + Vector3.up * 0.02f;
                bool alongX = Mathf.Abs(across.x) > 0.5f;
                Prop("DeckEdgeLight", decor, PrimitiveType.Cube, pos, Quaternion.identity,
                    alongX ? new Vector3(deck, 0.12f, 0.25f) : new Vector3(0.25f, 0.12f, deck), skin.spaceStrip, false);
            }

            // Pillars where three or more walls meet: a dark column with a glowing ring near the top.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                int degree = 0;
                if (vx > 0 && HEdge(maze, vx - 1, vy)) degree++;
                if (vx < n && HEdge(maze, vx, vy)) degree++;
                if (vy > 0 && VEdge(maze, vx, vy - 1)) degree++;
                if (vy < n && VEdge(maze, vx, vy)) degree++;
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2;
                if (degree < 3 && !corner) continue;
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                Prop("Pillar", decor, PrimitiveType.Cylinder, p + Vector3.up * (h * 0.55f), Quaternion.identity, new Vector3(0.5f, h * 0.55f, 0.5f), skin.spaceTrim);
                Prop("PillarLight", decor, PrimitiveType.Cylinder, p + Vector3.up * (h * 0.82f), Quaternion.identity, new Vector3(0.54f, 0.06f, 0.54f), skin.spaceStrip, false);
                Prop("PillarLight", decor, PrimitiveType.Cylinder, p + Vector3.up * 0.1f, Quaternion.identity, new Vector3(0.54f, 0.04f, 0.54f), skin.spaceStrip, false);
            }

            // Every wall face: a light strip up high and one at the floor; then a console, conduits,
            // a vent or a hatch now and then.
            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                var rot = Quaternion.LookRotation(normal);
                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 3301);
                    var outN = normal * side;
                    var foot = center + outN * (t / 2f) + Vector3.down * (h / 2f);
                    Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                    // A face looking out of the station (off the maze, or into a shape's cut-out) is its outer hull.
                    if (FacesOutside(maze, foot, outN, c))
                    {
                        SpaceExterior(decor, maze, center, foot, outN, along, alongX, key, skin, c, h, t);
                        continue;
                    }
                    Prop("WallLight", decor, PrimitiveType.Cube, foot + outN * 0.02f + Vector3.up * (h * 0.82f), Quaternion.identity, Long(c * 0.9f, 0.07f, 0.04f), skin.spaceStrip, false);
                    Prop("FloorLight", decor, PrimitiveType.Cube, foot + outN * 0.02f + Vector3.up * 0.07f, Quaternion.identity, Long(c * 0.9f, 0.04f, 0.04f), skin.spaceStrip, false);

                    float a = (Rand01(key, 1) - 0.5f) * 1.1f;
                    switch (key % 8)
                    {
                        case 0:
                        case 1: // a console: a slanted desk with a glowing screen above it
                        {
                            var b = foot + along * a + outN * 0.18f;
                            Prop("Console", decor, PrimitiveType.Cube, b + Vector3.up * 0.45f, Quaternion.identity, Long(0.9f, 0.9f, 0.36f), skin.spaceTrim);
                            Prop("ConsoleTop", decor, PrimitiveType.Cube, b + Vector3.up * 0.92f + outN * 0.02f, Quaternion.AngleAxis(side * 20f, along) , Long(0.86f, 0.04f, 0.34f), skin.spacePipe);
                            Prop("Screen", decor, PrimitiveType.Cube, foot + along * a + outN * 0.025f + Vector3.up * 1.55f, Quaternion.identity, Long(0.8f, 0.5f, 0.02f), skin.spaceScreen, false);
                            break;
                        }
                        case 2: // conduits running along the wall, with brackets
                            for (int k = 0; k < 2; k++)
                                Prop("Conduit", decor, PrimitiveType.Cylinder, foot + outN * 0.09f + Vector3.up * (1.0f + k * 0.18f), Quaternion.AngleAxis(90f, alongX ? Vector3.forward : Vector3.right),
                                    new Vector3(0.1f - k * 0.03f, c * 0.45f, 0.1f - k * 0.03f), skin.spacePipe);
                            for (int k = -1; k <= 1; k += 2)
                                Prop("Bracket", decor, PrimitiveType.Cube, foot + along * (k * c * 0.3f) + outN * 0.06f + Vector3.up * 1.09f, Quaternion.identity, Long(0.05f, 0.42f, 0.12f), skin.spaceTrim);
                            break;
                        case 3: // a vent grille
                            for (int k = 0; k < 4; k++)
                                Prop("Vent", decor, PrimitiveType.Cube, foot + along * a + outN * 0.015f + Vector3.up * (0.35f + k * 0.09f), Quaternion.identity, Long(0.7f, 0.04f, 0.03f), skin.spaceTrim);
                            break;
                        case 4: // a sealed hatch with a status light
                            Prop("Hatch", decor, PrimitiveType.Cube, foot + along * a + outN * 0.015f + Vector3.up * 1.0f, Quaternion.identity, Long(0.9f, 1.9f, 0.03f), skin.spaceTrim);
                            Prop("HatchLight", decor, PrimitiveType.Cube, foot + along * (a + 0.32f) + outN * 0.035f + Vector3.up * 1.2f, Quaternion.identity, Long(0.08f, 0.16f, 0.02f), skin.spaceStrip, false);
                            break;
                        default: break;
                    }
                }
                index++;
            }

            BuildSpaceOutside(decor, maze, skin);
        }

        /// <summary>
        /// The station's outer hull on one stretch: gunmetal armour plates over the white corridor
        /// panels, a heavy rib along the top and another across the middle, a yellow-and-black hazard
        /// band along the foot, and a navigation light in the dimension's colour at the top. Most
        /// stretches carry outside equipment: a row of lit portholes, a run of pipes with valve wheels,
        /// a thruster cluster, an antenna mast with a dish and a beacon, or a docking hatch.
        /// </summary>
        static void SpaceExterior(Transform parent, MazeLayout maze, Vector3 center, Vector3 foot, Vector3 outN, Vector3 along, bool alongX,
            int key, Skin skin, float c, float h, float t)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f); // (textured strips turned, not stretched)
            const float face = 0.08f;                    // how far the armour stands off the panels
            var (start, end) = FacingSpan(maze, center, outN, alongX, c, t, face, 0.26f);
            float len = end - start;
            var mid = foot + along * ((start + end) / 2f);
            float inset = Mathf.Max(0f, len - 0.1f);

            // Armour plates (flat, so cached and shared; 3 m texture repeats divide 24 m).
            var plate = new ClayKit.BoxStyle { round = 0.02f, wobble = 0f, freq = 1f, spacing = 1.5f, uvTile = new Vector2(3f, 3f), topV = -1f };
            ClayPiece("HullArmor", parent, mid + outN * (face / 2f) + Vector3.up * (h / 2f), Long(len, h, face), plate, skin.spaceArmor, true);

            // Ribs: a heavy one along the top, a lighter one across the middle; the hazard band along the foot.
            Prop("HullRibTop", parent, PrimitiveType.Cube, mid + outN * (face + 0.07f) + Vector3.up * (h - 0.12f), Quaternion.identity, Long(inset, 0.22f, 0.14f), skin.spaceTrim);
            // The middle rib stops short either side of a porthole or a docking hatch (it never runs across one).
            int kind = key % 7;
            float shift = ((key / 7) % 3 - 1) * 0.25f * Mathf.Clamp01((len - 1.6f) / 1f);
            int portholes = 2 + (key / 49) % 2;
            var gaps = new List<(float a0, float a1)>();
            if (kind <= 1)
                for (int k = 0; k < portholes; k++)
                {
                    float at = shift + (k - (portholes - 1) / 2f) * 0.75f;
                    gaps.Add((at - 0.32f, at + 0.32f));
                }
            else if (kind == 5) gaps.Add((shift - 0.82f, shift + 0.82f));
            float from = -inset / 2f;
            foreach (var (g0, g1) in gaps)
            {
                if (g0 - from > 0.05f)
                    Prop("HullRibMid", parent, PrimitiveType.Cube, mid + along * ((from + g0) / 2f) + outN * (face + 0.04f) + Vector3.up * (h * 0.55f), Quaternion.identity, Long(g0 - from, 0.1f, 0.08f), skin.spaceTrim);
                from = Mathf.Max(from, g1);
            }
            if (inset / 2f - from > 0.05f)
                Prop("HullRibMid", parent, PrimitiveType.Cube, mid + along * ((from + inset / 2f) / 2f) + outN * (face + 0.04f) + Vector3.up * (h * 0.55f), Quaternion.identity, Long(inset / 2f - from, 0.1f, 0.08f), skin.spaceTrim);
            Prop("HazardBand", parent, PrimitiveType.Cube, mid + outN * (face + 0.015f) + Vector3.up * 0.22f, turn, new Vector3(inset, 0.26f, 0.03f), skin.spaceHazard, false);

            // A navigation light near the top, in the dimension's colour.
            var nav = mid + along * ((((key / 7) % 2 == 0) ? -1f : 1f) * (len / 2f - 0.3f)) + outN * (face + 0.1f) + Vector3.up * (h - 0.4f);
            Prop("NavLightMount", parent, PrimitiveType.Cube, nav - outN * 0.04f, Quaternion.identity, Long(0.16f, 0.16f, 0.08f), skin.spaceTrim);
            Prop("NavLight", parent, PrimitiveType.Sphere, nav + outN * 0.02f, Quaternion.identity, Vector3.one * 0.12f, skin.spaceStrip, false);

            var w = mid + along * shift + outN * face;                                 // the armour's face
            var outward = Quaternion.FromToRotation(Vector3.up, outN);                 // (cylinders pointing out of the hull)
            switch (kind)
            {
                case 0:
                case 1: // a row of lit portholes, each in a heavy rim
                {
                    for (int k = 0; k < portholes; k++)
                    {
                        var p = w + along * ((k - (portholes - 1) / 2f) * 0.75f) + Vector3.up * 1.55f;
                        Prop("PortholeRim", parent, PrimitiveType.Cylinder, p + outN * 0.03f, outward, new Vector3(0.5f, 0.03f, 0.5f), skin.spaceTrim);
                        Prop("Porthole", parent, PrimitiveType.Cylinder, p + outN * 0.045f, outward, new Vector3(0.36f, 0.02f, 0.36f), skin.spaceWindow, false);
                    }
                    break;
                }
                case 2: // a run of pipes along the hull, on brackets, with a valve wheel
                {
                    for (int k = 0; k < 2; k++)
                        Prop("HullPipe", parent, PrimitiveType.Cylinder, mid + outN * (face + 0.12f + k * 0.02f) + Vector3.up * (0.75f + k * 0.2f), Quaternion.AngleAxis(90f, alongX ? Vector3.forward : Vector3.right),
                            new Vector3(0.12f - k * 0.03f, inset / 2f, 0.12f - k * 0.03f), skin.spacePipe);
                    foreach (float s in new[] { -0.35f, 0.35f })
                        Prop("PipeBracket", parent, PrimitiveType.Cube, mid + along * (s * inset) + outN * (face + 0.06f) + Vector3.up * 0.84f, Quaternion.identity, Long(0.06f, 0.42f, 0.14f), skin.spaceTrim);
                    var v = w + outN * 0.22f + Vector3.up * 0.75f;
                    Prop("ValveStem", parent, PrimitiveType.Cylinder, v, outward, new Vector3(0.04f, 0.06f, 0.04f), skin.spaceTrim);
                    Prop("ValveWheel", parent, Torus, v + outN * 0.07f, outward, Vector3.one * 0.16f, skin.spaceHazard);
                    break;
                }
                case 3: // a thruster cluster: a block with four nozzles flaring out from the hull
                {
                    var b = w + outN * 0.14f + Vector3.up * (h * 0.72f);
                    Prop("ThrusterBlock", parent, PrimitiveType.Cube, b, Quaternion.identity, Long(0.36f, 0.36f, 0.24f), skin.spaceTrim);
                    foreach (var d in new[] { outN, Vector3.up, -Vector3.up, along, -along })
                    {
                        if (d == -outN) continue;
                        var tip = b + d * 0.18f;
                        // (A cone's point at its own top: turned so the bell opens away from the block.)
                        Prop("Nozzle", parent, Cone, tip + d * 0.16f, Quaternion.FromToRotation(Vector3.up, -d), new Vector3(0.1f, 0.16f, 0.1f), skin.spacePipe);
                    }
                    break;
                }
                case 4: // an antenna mast rising above the hull, a dish and a blinking beacon
                {
                    var p = w + outN * 0.12f;
                    Prop("MastBase", parent, PrimitiveType.Cube, p + Vector3.up * (h - 0.6f), Quaternion.identity, Long(0.2f, 0.4f, 0.2f), skin.spaceTrim);
                    Prop("Mast", parent, PrimitiveType.Cylinder, p + Vector3.up * (h + 0.3f), Quaternion.identity, new Vector3(0.06f, 0.9f, 0.06f), skin.spacePipe);
                    Prop("Dish", parent, Cone, p + outN * 0.05f + Vector3.up * (h + 0.55f), Quaternion.FromToRotation(Vector3.up, (outN + Vector3.up).normalized), new Vector3(0.38f, 0.12f, 0.38f), skin.spacePipe);
                    Prop("Beacon", parent, PrimitiveType.Sphere, p + Vector3.up * (h + 1.25f), Quaternion.identity, Vector3.one * 0.13f, skin.spaceStrip, false);
                    break;
                }
                case 5: // a docking hatch: a heavy round door in a ring of hazard stripes, an airlock light above
                {
                    var p = w + Vector3.up * 1.15f;
                    Prop("DockRing", parent, PrimitiveType.Cylinder, p + outN * 0.03f, outward, new Vector3(1.5f, 0.03f, 1.5f), skin.spaceHazard);
                    Prop("DockDoor", parent, PrimitiveType.Cylinder, p + outN * 0.06f, outward, new Vector3(1.15f, 0.03f, 1.15f), skin.spaceTrim);
                    Prop("AirlockLight", parent, PrimitiveType.Cube, p + outN * 0.05f + Vector3.up * 0.95f, Quaternion.identity, Long(0.3f, 0.1f, 0.05f), skin.spaceStrip, false);
                    break;
                }
                default: break; // bare armour
            }
        }

        /// <summary>Stars all round, a planet below and a moon. (The station's arms and everything adrift round it: AddSpaceOutskirts, MazeGeometryOrbit.cs.)</summary>
        static void BuildSpaceOutside(Transform parent, MazeLayout maze, Skin skin)
        {
            // Stars: a huge sphere seen from inside (self-lit), centred on the maze.
            Prop("Starfield", parent, PrimitiveType.Sphere, Vector3.zero, Quaternion.Euler(20f, 30f, 0f), Vector3.one * 1200f, skin.spaceStars, false);
            // A planet, low on one side, and a small moon.
            Prop("Planet", parent, PrimitiveType.Sphere, new Vector3(-260f, -150f, 330f), Quaternion.Euler(20f, 0f, 15f), Vector3.one * 300f, skin.spacePlanet, false);
            Prop("Moon", parent, PrimitiveType.Sphere, new Vector3(230f, 70f, 380f), Quaternion.identity, Vector3.one * 26f, skin.spaceTrim, false);
        }

        /// <summary>
        /// A big flat slab whose texture is laid out by world position, exactly like the maze's floor
        /// pieces (<see cref="PanelPieces"/>), so a texture runs on from the floor without a seam.
        /// A coarse grid, as it's flat. No collider.
        /// </summary>
        static void WorldUVSlab(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, float tile)
        {
            var style = new ClayKit.BoxStyle
            {
                round = 0.03f, wobble = 0f, freq = 1f, spacing = Mathf.Max(1.5f, size.x / 12f),
                uvTile = new Vector2(tile, tile), topV = -1f,
            };
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var mesh = ClayKit.Box(size, pos, style);
            s_meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Hull panels: crisp, flat slabs with softened edges (UVs from world position, so the seams line up).</summary>
        static PieceMaker PanelPieces()
        {
            return (name, parent, pos, size, mat, shadows) =>
            {
                if (name.StartsWith("Pit")) { Box(name, parent, pos, size, mat, shadows); return; }
                var style = new ClayKit.BoxStyle
                {
                    round = 0.03f, wobble = 0f, freq = 1f, spacing = 1.5f, // flat panels: a coarse grid is enough
                    uvTile = new Vector2(3f, 3f), topV = -1f,
                };
                ClayPiece(name, parent, pos, size, style, mat, shadows); // (colliders: see RecordWallBoxes)
            };
        }

        // A cone (base radius 1 at y = 0, point at y = 1), built once and shared.
        static Mesh s_cone;
        internal static Mesh Cone
        {
            get
            {
                if (s_cone != null) return s_cone;
                const int segs = 14;
                var verts = new List<Vector3>();
                var normals = new List<Vector3>();
                var uvs = new List<Vector2>();
                var tris = new List<int>();
                float slope = 1f / Mathf.Sqrt(2f);
                for (int i = 0; i < segs; i++)
                {
                    float a0 = i / (float)segs * Mathf.PI * 2f, a1 = (i + 1) / (float)segs * Mathf.PI * 2f, am = (a0 + a1) / 2f;
                    var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    var dm = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am));
                    int b = verts.Count;
                    verts.Add(d0); verts.Add(Vector3.up); verts.Add(d1);
                    normals.Add((d0 + Vector3.up).normalized * 1f); normals.Add((dm * slope + Vector3.up * slope).normalized); normals.Add((d1 + Vector3.up).normalized);
                    uvs.Add(new Vector2(i / (float)segs, 0f)); uvs.Add(new Vector2((i + 0.5f) / segs, 1f)); uvs.Add(new Vector2((i + 1f) / segs, 0f));
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    // Underside.
                    int u = verts.Count;
                    verts.Add(Vector3.zero); verts.Add(d0); verts.Add(d1);
                    normals.Add(Vector3.down); normals.Add(Vector3.down); normals.Add(Vector3.down);
                    uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                    tris.Add(u); tris.Add(u + 1); tris.Add(u + 2);
                }
                s_cone = new Mesh { name = "FirCone" };
                s_cone.SetVertices(verts);
                s_cone.SetNormals(normals);
                s_cone.SetUVs(0, uvs);
                s_cone.SetTriangles(tris, 0);
                s_cone.RecalculateBounds();
                return s_cone;
            }
        }

        // ---------------- Decoration batching ----------------
        // A skin has thousands of small decorations (flowers, cacti, light strips...). Making each
        // one its own GameObject and then static-batching them took seconds when switching skins.
        // While a batch is open, decorations are instead added straight into one combined mesh per
        // material (and shadow setting): a handful of objects instead of thousands.

        sealed class DecorBatch
        {
            public readonly Dictionary<(Material, bool), List<CombineInstance>> parts = new Dictionary<(Material, bool), List<CombineInstance>>();
            /// <summary>Keeps overlapping boxes' faces off each other's planes, so they never flicker.</summary>
            public readonly FaceApart faces = new FaceApart(16384);

            /// <summary>A box or cylinder's placing, nudged where one of its faces would share another's plane.</summary>
            public Matrix4x4 Apart(Mesh mesh, Matrix4x4 m)
            {
                bool cube = mesh == PrimitiveMesh(PrimitiveType.Cube);
                if (!cube && mesh != PrimitiveMesh(PrimitiveType.Cylinder) && mesh != LabCyl) return m;
                var h0 = cube ? Vector3.one * 0.5f : new Vector3(0.5f, 1f, 0.5f);
                return Apart(m, h0, !cube);
            }

            public Matrix4x4 Apart(Matrix4x4 m, Vector3 h0, bool capsOnly)
            {
                Vector3 c = Vector3.zero, h = h0;
                faces.Place(m, ref c, ref h, capsOnly);
                return h.Equals(h0) && c.Equals(Vector3.zero) ? m : m * Matrix4x4.TRS(c, Quaternion.identity, new Vector3(h.x / h0.x, h.y / h0.y, h.z / h0.z));
            }
        }

        /// <summary>
        /// A clay slab (wall, pier, floor): while a batch is open it's a cached shape (see
        /// ClayKit.ShapeFor) combined with the rest; otherwise it's its own object as before.
        /// </summary>
        static void ClayPiece(string name, Transform parent, Vector3 pos, Vector3 size, ClayKit.BoxStyle style, Material mat, bool shadows)
        {
            if (s_batch != null && mat != null)
            {
                var shape = ClayKit.ShapeFor(size, pos, style);
                var key = (mat, shadows);
                if (!s_batch.parts.TryGetValue(key, out var list)) s_batch.parts[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = shape.mesh, transform = s_batch.Apart(parent.localToWorldMatrix * Matrix4x4.Translate(pos), size / 2f, false) });
                return;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var mesh = ClayKit.Box(size, pos, style);
            s_meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        // ---------------- Wall colliders ----------------
        // The camera's wall check is the only thing that needs colliders, and they depend only on the
        // maze, not the skin. BuildWalls records each wall and pier box here (when asked), and the
        // world keeps one object of box colliders per dimension, rebuilt only when the maze changes.

        static List<(Vector3 centre, Vector3 size)> s_wallBoxes;

        /// <summary>Start recording wall and pier boxes (see <see cref="TakeWallBoxes"/>).</summary>
        public static void RecordWallBoxes() => s_wallBoxes = new List<(Vector3, Vector3)>();

        /// <summary>The boxes recorded since <see cref="RecordWallBoxes"/> (local to the maze holder), and stop recording.</summary>
        public static List<(Vector3 centre, Vector3 size)> TakeWallBoxes()
        {
            var l = s_wallBoxes;
            s_wallBoxes = null;
            return l;
        }

        /// <summary>The meshes made since the last call (the caller frees them when it rebuilds that dimension).</summary>
        public static List<Mesh> TakeGeneratedMeshes()
        {
            var l = new List<Mesh>(s_meshes);
            s_meshes.Clear();
            return l;
        }

        static DecorBatch s_batch;
        static readonly Dictionary<PrimitiveType, Mesh> s_primitives = new Dictionary<PrimitiveType, Mesh>();

        /// <summary>From now on, decorations are collected for combining (see <see cref="EndDecorBatch"/>).</summary>
        public static void BeginDecorBatch() => s_batch = new DecorBatch();

        /// <summary>
        /// Decorations are combined into one mesh per material, but a big group is split into square
        /// map tiles this wide (by where each piece stands). One mesh spanning the whole map can't be
        /// culled: the camera draws all of it, and every shadow cascade draws all of it again. Tiles
        /// off screen, or beyond the shadows' reach, are skipped.
        /// </summary>
        const float DecorTile = 48f;   // (48 m: nearly all the saving of smaller tiles, and no slower to switch skins than one mesh: measured 2026-11-18)
        /// <summary>Groups smaller than this (vertices) stay one mesh: splitting them saves little and costs objects.</summary>
        const int DecorTileMinVerts = 12000;

        /// <summary>Build the collected decorations as combined meshes (one per material, split into map tiles when big) under <paramref name="parent"/>, and stop collecting.</summary>
        public static void EndDecorBatch(Transform parent)
        {
            var batch = s_batch;
            s_batch = null;
            if (batch == null) return;
            var toLocal = parent.worldToLocalMatrix;

            // Clay walls, piers and floors joined the batch as cached shapes: work out any new ones
            // (in parallel) before combining.
            ClayKit.BuildQueuedShapes();
            var tiles = new Dictionary<Vector2Int, List<CombineInstance>>();
            foreach (var kv in batch.parts)
            {
                var (mat, shadows) = kv.Key;
                var list = kv.Value;
                long verts = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var ci = list[i];
                    ci.transform = toLocal * ci.transform;
                    list[i] = ci;
                    if (ci.mesh != null) verts += ci.mesh.vertexCount;
                }
                if (verts < DecorTileMinVerts || list.Count < 8)
                {
                    AddDecorMesh(parent, mat, shadows, list, "");
                    continue;
                }
                // Big: one mesh per map tile, by where each piece stands.
                tiles.Clear();
                foreach (var ci in list)
                {
                    Vector3 at = ci.transform.GetColumn(3);
                    var key = new Vector2Int(Mathf.FloorToInt(at.x / DecorTile), Mathf.FloorToInt(at.z / DecorTile));
                    if (!tiles.TryGetValue(key, out var inTile)) tiles[key] = inTile = new List<CombineInstance>();
                    inTile.Add(ci);
                }
                foreach (var t in tiles) AddDecorMesh(parent, mat, shadows, t.Value, $" {t.Key.x},{t.Key.y}");
            }
        }

        static void AddDecorMesh(Transform parent, Material mat, bool shadows, List<CombineInstance> list, string tile)
        {
            var mesh = new Mesh { name = $"Decor_{mat.name}{tile}", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(list.ToArray(), true, true);
            mesh.RecalculateBounds();
            s_meshes.Add(mesh);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        /// <summary>While a batch is open, add this piece to it (true) instead of making an object.</summary>
        static bool TryBatch(Mesh mesh, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool shadows)
        {
            if (s_batch == null || mesh == null || mat == null) return false;
            if (ClayKit.IsPending(mesh)) return false; // (its shape isn't built yet: it stays its own object)
            var key = (mat, shadows);
            if (!s_batch.parts.TryGetValue(key, out var list)) s_batch.parts[key] = list = new List<CombineInstance>();
            var m = parent.localToWorldMatrix * Matrix4x4.TRS(pos, rot, scale);
            list.Add(new CombineInstance { mesh = mesh, transform = s_batch.Apart(mesh, m) });
            s_pieces?.Add(new PieceRecord { mesh = mesh, material = mat, world = m });
            return true;
        }

        /// <summary>A decoration piece as it was placed (Prop Hunt reads these to make disguises).</summary>
        public struct PieceRecord { public Mesh mesh; public Material material; public Matrix4x4 world; }

        static List<PieceRecord> s_pieces;

        /// <summary>From now on, note every batched decoration piece (see <see cref="TakeRecordedPieces"/>).</summary>
        public static void StartRecordingPieces() => s_pieces = new List<PieceRecord>();

        /// <summary>The pieces noted since <see cref="StartRecordingPieces"/>, and stop noting.</summary>
        public static List<PieceRecord> TakeRecordedPieces()
        {
            var l = s_pieces ?? new List<PieceRecord>();
            s_pieces = null;
            return l;
        }

        /// <summary>
        /// Meshes for primitive decorations, fetched once: Unity's own cube and sphere, and lighter
        /// versions of the cylinder and capsule (same size and UV layout; Unity's capsule alone has
        /// 550 vertices, far more than a cactus or a stem needs).
        /// </summary>
        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            if (s_primitives.TryGetValue(type, out var m) && m != null) return m;
            if (type == PrimitiveType.Cylinder) m = LowCylinder(12);
            else if (type == PrimitiveType.Capsule) m = LowCapsule(12, 3);
            else
            {
                var go = GameObject.CreatePrimitive(type);
                m = go.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
            }
            s_primitives[type] = m;
            return m;
        }

        /// <summary>A cylinder like Unity's (diameter 1, height 2, centred), with fewer sides; U round the side, V up it.</summary>
        static Mesh LowCylinder(int sides)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * 0.5f + Vector3.down); n.Add(d); uv.Add(new Vector2(s / (float)sides, 0f));
                v.Add(d * 0.5f + Vector3.up); n.Add(d); uv.Add(new Vector2(s / (float)sides, 1f));
            }
            for (int s = 0; s < sides; s++)
            {
                int a = s * 2;
                t.Add(a); t.Add(a + 1); t.Add(a + 2);
                t.Add(a + 2); t.Add(a + 1); t.Add(a + 3);
            }
            foreach (float y in new[] { -1f, 1f })
            {
                int centre = v.Count;
                v.Add(new Vector3(0f, y, 0f)); n.Add(new Vector3(0f, y, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * 0.5f, y, Mathf.Sin(a) * 0.5f)); n.Add(new Vector3(0f, y, 0f));
                    uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int s = 0; s < sides; s++)
                {
                    if (y > 0f) { t.Add(centre); t.Add(centre + s + 2); t.Add(centre + s + 1); }
                    else { t.Add(centre); t.Add(centre + s + 1); t.Add(centre + s + 2); }
                }
            }
            var m = new Mesh { name = "LowCylinder" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A capsule like Unity's (diameter 1, height 2, centred), with fewer vertices; U round it, V up it.</summary>
        static Mesh LowCapsule(int sides, int capRings)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            // Rings from the bottom pole to the top pole: a hemisphere, the straight middle, a hemisphere.
            var rings = new List<(float y, float r, float ny)>();
            for (int k = 0; k <= capRings; k++)
            {
                float phi = -Mathf.PI / 2f + k / (float)capRings * Mathf.PI / 2f;
                rings.Add((-0.5f + Mathf.Sin(phi) * 0.5f, Mathf.Cos(phi) * 0.5f, Mathf.Sin(phi)));
            }
            for (int k = 0; k <= capRings; k++)
            {
                float phi = k / (float)capRings * Mathf.PI / 2f;
                rings.Add((0.5f + Mathf.Sin(phi) * 0.5f, Mathf.Cos(phi) * 0.5f, Mathf.Sin(phi)));
            }
            for (int ri = 0; ri < rings.Count; ri++)
            {
                var (y, r, ny) = rings[ri];
                float nr = Mathf.Sqrt(Mathf.Max(0f, 1f - ny * ny));
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                    v.Add(new Vector3(cx * r, y, cz * r));
                    n.Add(new Vector3(cx * nr, ny, cz * nr));
                    uv.Add(new Vector2(s / (float)sides, (y + 1f) / 2f));
                }
            }
            int row = sides + 1;
            for (int ri = 0; ri < rings.Count - 1; ri++)
            for (int s = 0; s < sides; s++)
            {
                int a = ri * row + s, b = a + row;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
            var m = new Mesh { name = "LowCapsule" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        // A low-detail ball for tiny decorations (flowers, spots, fireflies): at their size the
        // full clay ball's 187 vertices are invisible detail, and thousands of them slowed skin changes.
        static Mesh s_smallBall;
        static Mesh SmallBall
        {
            get
            {
                if (s_smallBall != null) return s_smallBall;
                const int seg = 7, rings = 4;
                var verts = new List<Vector3>();
                var normals = new List<Vector3>();
                var uvs = new List<Vector2>();
                var tris = new List<int>();
                for (int r = 0; r <= rings; r++)
                {
                    float v = (float)r / rings, phi = v * Mathf.PI;
                    for (int s = 0; s <= seg; s++)
                    {
                        float u = (float)s / seg, th = u * Mathf.PI * 2f;
                        var n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), -Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                        verts.Add(n * 0.5f); normals.Add(n); uvs.Add(new Vector2(u, v));
                    }
                }
                for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = r * (seg + 1) + s, b = a + seg + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
                s_smallBall = new Mesh { name = "SmallBall" };
                s_smallBall.SetVertices(verts);
                s_smallBall.SetNormals(normals);
                s_smallBall.SetUVs(0, uvs);
                s_smallBall.SetTriangles(tris, 0);
                s_smallBall.RecalculateBounds();
                return s_smallBall;
            }
        }

        static GameObject Prop(string name, Transform parent, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool shadows = true)
        {
            // Tiny balls use the low-detail ball.
            if (mesh == ClayKit.Ball && Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)) < 0.3f) mesh = SmallBall;
            if (TryBatch(mesh, parent, pos, rot, scale, mat, shadows)) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static GameObject Prop(string name, Transform parent, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool shadows = true)
        {
            if (s_batch != null && TryBatch(PrimitiveMesh(type), parent, pos, rot, scale, mat, shadows)) return null;
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            RemoveCollider(go);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static int Hash(int x)
        {
            unchecked
            {
                uint v = (uint)x * 2654435761u;
                v ^= v >> 15;
                v *= 2246822519u;
                v ^= v >> 13;
                return (int)(v & 0x7fffffff);
            }
        }

        /// <param name="floorTile">
        /// For textured floors whose pattern is laid out in the world (the clay skins): metres per
        /// texture repeat. Leave null for floors textured once across the whole floor (plain, castle, city).
        /// </param>
        static void BuildWalls(Transform parent, MazeLayout maze, Material wall, Material floor, float h, float t, Material pit,
            PieceMaker make = null, Vector2? floorTile = null, System.Func<int, int, float> gapAt = null)
        {
            if (make == null) make = Box;
            float extent = maze.size * maze.cellSize + 2f * t;
            float c = maze.cellSize;

            if (!maze.HasHoles && !maze.IsShaped) make("Floor", parent, new Vector3(0, -t / 2f, 0), new Vector3(extent, t, extent), floor, true);
            else BuildFloorWithHoles(parent, maze, floor, pit, t, floorTile);

            var walls = new GameObject("Walls").transform;
            walls.SetParent(parent, false);

            // Walls never overlap (overlapping boxes share faces and flicker, "z-fighting"):
            // a square pier stands at every corner, junction and wall end, and each straight run
            // of wall between two piers is one continuous piece that stops flush at the piers.
            int n = maze.size;
            float half = maze.HalfExtent;
            float midY = h / 2f;

            // Every piece goes through Piece: drawn by the skin's maker, and its plain box recorded for the colliders.
            void Piece(string name, Vector3 pos, Vector3 size)
            {
                s_wallBoxes?.Add((pos, size));
                make(name, walls, pos, size, wall, true);
            }

            // Where something stands in the wall at a junction (a fir, a saguaro: see gapAt, which gives how much room it
            // needs round that grid corner), the walls are drawn stopping short of it and the pier there is left out,
            // so nothing cuts into it. The colliders are unchanged: the wall is as solid as ever.
            float Gap(int vx, int vy) => gapAt != null ? Mathf.Max(t / 2f, gapAt(vx, vy)) : t / 2f;
            void Run(string name, Vector3 pos, Vector3 size, Vector3 drawPos, Vector3 drawSize)
            {
                s_wallBoxes?.Add((pos, size));
                if (Mathf.Max(drawSize.x, drawSize.z) > 0.3f) make(name, walls, drawPos, drawSize, wall, true);
            }

            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
                if (IsPier(maze, vx, vy))
                {
                    var pos = new Vector3(vx * c - half, midY, vy * c - half);
                    if (gapAt != null && gapAt(vx, vy) > 0f) s_wallBoxes?.Add((pos, new Vector3(t, h, t)));
                    else Piece($"Pier_{vx}_{vy}", pos, new Vector3(t, h, t));
                }

            // Runs along X (between vertices (x,vy) and (x+1,vy)).
            for (int vy = 0; vy <= n; vy++)
            {
                int x = 0;
                while (x < n)
                {
                    if (!HEdge(maze, x, vy)) { x++; continue; }
                    int start = x;
                    while (x + 1 < n && HEdge(maze, x + 1, vy) && !IsPier(maze, x + 1, vy)) x++;
                    float x0 = start * c - half + t / 2f, x1 = (x + 1) * c - half - t / 2f;
                    float d0 = start * c - half + Gap(start, vy), d1 = (x + 1) * c - half - Gap(x + 1, vy);
                    Run($"Wall_H_{vy}_{start}", new Vector3((x0 + x1) / 2f, midY, vy * c - half), new Vector3(x1 - x0, h, t),
                        new Vector3((d0 + d1) / 2f, midY, vy * c - half), new Vector3(d1 - d0, h, t));
                    x++;
                }
            }

            // Runs along Z (between vertices (vx,y) and (vx,y+1)).
            for (int vx = 0; vx <= n; vx++)
            {
                int y = 0;
                while (y < n)
                {
                    if (!VEdge(maze, vx, y)) { y++; continue; }
                    int start = y;
                    while (y + 1 < n && VEdge(maze, vx, y + 1) && !IsPier(maze, vx, y + 1)) y++;
                    float z0 = start * c - half + t / 2f, z1 = (y + 1) * c - half - t / 2f;
                    float d0 = start * c - half + Gap(vx, start), d1 = (y + 1) * c - half - Gap(vx, y + 1);
                    Run($"Wall_V_{vx}_{start}", new Vector3(vx * c - half, midY, (z0 + z1) / 2f), new Vector3(t, h, z1 - z0),
                        new Vector3(vx * c - half, midY, (d0 + d1) / 2f), new Vector3(t, h, d1 - d0));
                    y++;
                }
            }
        }

        /// <summary>
        /// A pier stands at a grid vertex where walls meet at an angle, branch, or end — anywhere
        /// except the middle of a straight wall (exactly two walls in line) or open floor.
        /// </summary>
        /// <summary>Does a tree (or a cactus) stand at this grid corner? Where three or more walls meet, and at the corners of the maze.</summary>
        static bool StandsAtJunction(MazeLayout m, int vx, int vy)
        {
            int n = m.size;
            int degree = (vx > 0 && HEdge(m, vx - 1, vy) ? 1 : 0) + (vx < n && HEdge(m, vx, vy) ? 1 : 0) + (vy > 0 && VEdge(m, vx, vy - 1) ? 1 : 0) + (vy < n && VEdge(m, vx, vy) ? 1 : 0);
            return degree >= 3 || ((vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2);
        }

        static bool IsPier(MazeLayout m, int vx, int vy)
        {
            int n = m.size;
            bool left = vx > 0 && HEdge(m, vx - 1, vy);
            bool right = vx < n && HEdge(m, vx, vy);
            bool down = vy > 0 && VEdge(m, vx, vy - 1);
            bool up = vy < n && VEdge(m, vx, vy);
            int degree = (left ? 1 : 0) + (right ? 1 : 0) + (down ? 1 : 0) + (up ? 1 : 0);
            if (degree == 0) return false;
            bool straight = (left && right && !up && !down) || (up && down && !left && !right);
            return !straight;
        }

        /// <summary>
        /// A floor with holes in it (Master) or a shaped outline, plus a dark pit sunk into each hole
        /// so it reads as a drop. The outer rim (under the boundary walls) stays solid.
        ///
        /// It is ONE seamless, flat mesh for every skin: the walkable area is worked out as strips
        /// along each row, but the strips are merged into a single surface with continuous texture
        /// coordinates. (Separate pieces showed thin dark seams: rounded or lumpy clay edges left
        /// grooves between them, and per-piece texture coordinates restarted patterns and drew the
        /// watercolour ink outline at every join.) Don't route floor pieces through a PieceMaker.
        /// </summary>
        static void BuildFloorWithHoles(Transform parent, MazeLayout maze, Material floor, Material pit, float t, Vector2? floorTile)
        {
            var root = new GameObject("Floor").transform;
            root.SetParent(parent, false);
            float c = maze.cellSize, half = maze.HalfExtent;
            int n = maze.size;
            var rects = new List<Rect>(); // floor strips in x/z (metres)

            // Edge widening under a wall: the full wall thickness at the grid edge (as before),
            // half of it next to cells outside a shape (the wall is centred on that edge).
            float Pad(Vector2Int neighbour) => maze.InBounds(neighbour) ? (maze.IsActive(neighbour) ? 0f : t / 2f) : t;

            for (int y = 0; y < n; y++)
            {
                int x = 0;
                while (x < n)
                {
                    var cell = new Vector2Int(x, y);
                    if (!maze.IsActive(cell)) { x++; continue; } // outside the shape: no floor, the grounds show
                    if (maze.IsHole(cell))
                    {
                        var centre = maze.CellCenter(cell);
                        if (pit != null)
                            // Top sits just above the grounds plane (which runs under the whole maze).
                            Box($"Pit_{x}_{y}", root, centre + new Vector3(0f, -0.03f - 0.6f, 0f), new Vector3(c, 1.2f, c), pit, castShadows: false);
                        x++;
                        continue;
                    }

                    // A strip runs while the cells are floor and their north/south neighbours stay the
                    // same kind, so each strip can be widened evenly under the walls along it.
                    int start = x;
                    float padS = Pad(new Vector2Int(x, y - 1)), padN = Pad(new Vector2Int(x, y + 1));
                    while (x < n)
                    {
                        var cc = new Vector2Int(x, y);
                        if (!maze.IsActive(cc) || maze.IsHole(cc)) break;
                        if (Pad(new Vector2Int(x, y - 1)) != padS || Pad(new Vector2Int(x, y + 1)) != padN) break;
                        x++;
                    }
                    float x0 = start * c - half - Pad(new Vector2Int(start - 1, y));
                    float x1 = x * c - half + Pad(new Vector2Int(x, y));
                    float z0 = y * c - half - padS;
                    float z1 = (y + 1) * c - half + padN;
                    rects.Add(Rect.MinMaxRect(x0, z0, x1, z1));
                }
            }

            var mesh = FloorMesh(rects, t, half + t, floorTile);
            s_meshes.Add(mesh);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = floor;
            r.shadowCastingMode = ShadowCastingMode.On;
            root.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>
        /// One mesh for a set of floor strips: a flat top at y = 0 and sides down to -t. Texture
        /// coordinates run continuously across all strips: in metres / floorTile (world-laid
        /// textures), or 0..1 across the whole floor like the one-piece floor slab (so a skin looks
        /// the same with or without holes). Sides are mapped 0..1 each (the pit edges).
        /// </summary>
        static Mesh FloorMesh(List<Rect> rects, float t, float halfExtent, Vector2? floorTile)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float span = halfExtent * 2f;
            Vector2 TopUv(float x, float z) => floorTile.HasValue
                ? new Vector2(x / floorTile.Value.x, z / floorTile.Value.y)
                : new Vector2((x + halfExtent) / span, (z + halfExtent) / span);

            void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(cc); verts.Add(d);
                for (int k = 0; k < 4; k++) norms.Add(normal);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                // a-b-c-d go clockwise seen from the front (Unity's front faces).
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            foreach (var rc in rects)
            {
                float x0 = rc.xMin, x1 = rc.xMax, z0 = rc.yMin, z1 = rc.yMax;
                // Top (seen from above: clockwise is x0z0 -> x0z1 -> x1z1 -> x1z0).
                Quad(new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0), Vector3.up,
                    TopUv(x0, z0), TopUv(x0, z1), TopUv(x1, z1), TopUv(x1, z0));
                // Sides (only seen at holes and shape edges; inside joins they face each other, hidden).
                Vector2 u00 = new Vector2(0f, 0f), u01 = new Vector2(0f, 1f), u11 = new Vector2(1f, 1f), u10 = new Vector2(1f, 0f);
                Quad(new Vector3(x0, -t, z0), new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, -t, z0), Vector3.back, u00, u01, u11, u10);
                Quad(new Vector3(x1, -t, z1), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1), new Vector3(x0, -t, z1), Vector3.forward, u00, u01, u11, u10);
                Quad(new Vector3(x0, -t, z1), new Vector3(x0, 0f, z1), new Vector3(x0, 0f, z0), new Vector3(x0, -t, z0), Vector3.left, u00, u01, u11, u10);
                Quad(new Vector3(x1, -t, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), new Vector3(x1, -t, z1), Vector3.right, u00, u01, u11, u10);
            }

            var mesh = new Mesh { name = "Floor" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Every wall segment of the maze: its centre (at half wall height) and orientation.</summary>
        static IEnumerable<(Vector3 center, bool alongX)> WallSegments(MazeLayout maze, float h)
        {
            float c = maze.cellSize;
            for (int y = 0; y < maze.size; y++)
            for (int x = 0; x < maze.size; x++)
            {
                var cell = new Vector2Int(x, y);
                var mid = maze.CellCenter(cell) + new Vector3(0f, h / 2f, 0f);
                if (maze.HasWall(cell, Cardinal.North)) yield return (mid + new Vector3(0, 0, c / 2f), true);
                if (maze.HasWall(cell, Cardinal.East)) yield return (mid + new Vector3(c / 2f, 0, 0), false);
                if (y == 0 && maze.HasWall(cell, Cardinal.South)) yield return (mid + new Vector3(0, 0, -c / 2f), true);
                if (x == 0 && maze.HasWall(cell, Cardinal.West)) yield return (mid + new Vector3(-c / 2f, 0, 0), false);
            }
        }

        /// <summary>Wall along X from grid vertex (x,y) to (x+1,y) (outer edges and shape outlines included).</summary>
        static bool HEdge(MazeLayout m, int x, int y) => m.HasWall(new Vector2Int(x, y - 1), Cardinal.North);

        /// <summary>Wall along Z from grid vertex (x,y) to (x,y+1) (outer edges and shape outlines included).</summary>
        static bool VEdge(MazeLayout m, int x, int y) => m.HasWall(new Vector2Int(x - 1, y), Cardinal.East);

        static void Box(string name, Transform parent, Vector3 position, Vector3 size, Material mat, bool castShadows = true)
        {
            // (Combined with the rest while a batch is open; wall colliders are kept separately, see RecordWallBoxes.)
            if (s_batch != null && TryBatch(PrimitiveMesh(PrimitiveType.Cube), parent, position, Quaternion.identity, size, mat, castShadows)) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        static void Decor(string name, Transform parent, Vector3 position, Vector3 size, Material mat, float yaw = 0f)
        {
            if (s_batch != null && TryBatch(PrimitiveMesh(PrimitiveType.Cube), parent, position, Quaternion.Euler(0f, yaw, 0f), size, mat, true)) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            RemoveCollider(go); // decoration only
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void RemoveCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }
    }
}
