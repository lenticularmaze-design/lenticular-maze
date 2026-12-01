using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The Haunted House's porches (user's design, 2026-11-26): where each of the four gravel paths
    // meets the house, a little dark wooden covered porch (a deck with a step, two posts and side
    // rails under a low gable roof) before a panelled front door, and an iron lantern by the door
    // whose light flickers every now and again and spills over the porch. Like the Castle's gates,
    // each stands on a flat stretch of outer wall (GateSpot): on a shaped maze with a hollow in the
    // middle of a side (a heart's cleft, an hourglass's waist) it moves along to where the house
    // either side doesn't come further out, so it never runs into the house.
    // The porch is part of the graveyard's shared scenery; each dimension has its own lantern glass
    // and light (they flicker together, so a shift never jumps).
    public static partial class MazeGeometry
    {
        // A porch, in its own frame: x along the wall (to the right looking out), y up, z out from the
        // wall's outer face (the door sits on the siding, which stands 0.1-0.135 m off the face).
        const float PorchHalf = 1.2f, PorchDepth = 2.05f, PorchDeck = 0.29f, PorchEave = 2.3f, PorchRidge = 2.6f;
        public const float PorchFront = 2.75f;   // the foot of the step: where the path starts
        static readonly Vector3 PorchLamp = new Vector3(0.82f, 1.84f, 0.36f);   // the lantern's glass

        static MazeLayout s_porchMaze;
        static readonly List<(Vector3 at, Vector3 dir, Vector3 perp)> s_porchSpots = new List<(Vector3, Vector3, Vector3)>();

        /// <summary>The four porches (north, east, south, west): the door's foot on the wall's outer face, out, and along (right looking out).</summary>
        static List<(Vector3 at, Vector3 dir, Vector3 perp)> PorchSpots(MazeLayout maze)
        {
            if (s_porchMaze != maze)
            {
                s_porchSpots.Clear();
                for (int side = 0; side < 4; side++)
                {
                    var dir = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                    var perp = Vector3.Cross(Vector3.up, dir);
                    var (gate, along) = GateSpot(maze, side);
                    s_porchSpots.Add((dir * gate + perp * along, dir, perp));
                }
                s_porchMaze = maze;
            }
            return s_porchSpots;
        }

        /// <summary>Is this stretch of outside wall (its face's foot, looking out along outN) where a porch's door is? (Then it has no window.)</summary>
        static bool IsPorchStretch(MazeLayout maze, Vector3 foot, Vector3 outN)
        {
            foreach (var (at, dir, perp) in PorchSpots(maze))
                if (Vector3.Dot(outN, dir) > 0.9f && Mathf.Abs(Vector3.Dot(foot - at, dir)) < 0.05f && Mathf.Abs(Vector3.Dot(foot - at, perp)) < 0.1f) return true;
            return false;
        }

        /// <summary>A porch before the door at "at", the house behind it (its frame: x along perp, z out along dir).</summary>
        static void HauntedPorch(Transform parent, Vector3 at, Vector3 dir, Vector3 perp, Skin skin)
        {
            var rot = Quaternion.LookRotation(dir);   // (its right is perp)
            Vector3 P(float x, float y, float z) => at + perp * x + Vector3.up * y + dir * z;
            void Box(string name, float x, float y, float z, float sx, float sy, float sz, Material m, Quaternion? turn = null, bool shadows = true) =>
                Prop(name, parent, PrimitiveType.Cube, P(x, y, z), rot * (turn ?? Quaternion.identity), new Vector3(sx, sy, sz), m, shadows);
            Material wood = skin.hauntShutter, dark = skin.hauntBark, iron = skin.hauntIron;
            float back = 0.2f, deckZ = back + PorchDepth / 2f;

            // The deck: a frame, boards across it with a finger's gap between, and a step down at the front.
            Box("PorchFrame", 0f, 0.12f, deckZ, PorchHalf * 2f + 0.1f, 0.24f, PorchDepth, dark);
            int boards = 8;
            float boardW = PorchDepth / boards;
            for (int b = 0; b < boards; b++)
                Box("PorchBoard", 0f, PorchDeck - 0.025f, back + (b + 0.5f) * boardW, PorchHalf * 2f + 0.16f, 0.05f, boardW - 0.025f, wood, null, false);
            Box("PorchStep", 0f, 0.07f, back + PorchDepth + 0.3f, 1.5f, 0.14f, 0.6f, wood);

            // Two posts at the front corners, a rail and balusters down each side, beams under the roof.
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (PorchHalf - 0.06f), postZ = back + PorchDepth - 0.08f;
                Box("PorchPost", x, (PorchDeck + PorchEave) / 2f, postZ, 0.13f, PorchEave - PorchDeck, 0.13f, wood);
                Box("PorchPostCap", x, PorchEave - 0.05f, postZ, 0.19f, 0.08f, 0.19f, dark, null, false);
                Box("PorchRail", x, 0.95f, back + PorchDepth / 2f, 0.07f, 0.07f, PorchDepth - 0.1f, wood, null, false);
                for (int k = 1; k <= 4; k++)
                    Box("PorchBaluster", x, (PorchDeck + 0.95f) / 2f, back + k * (PorchDepth - 0.08f) / 5f, 0.045f, 0.95f - PorchDeck, 0.045f, dark, null, false);
                Box("PorchBeam", x, PorchEave + 0.06f, back + PorchDepth / 2f, 0.1f, 0.12f, PorchDepth, dark, null, false);
            }
            Box("PorchBeam", 0f, PorchEave + 0.06f, back + PorchDepth - 0.08f, PorchHalf * 2f + 0.1f, 0.12f, 0.12f, dark, null, false);

            // The roof: a real gable, two boarded slopes meeting at a ridge that runs out from the wall,
            // a little overhang all round, and a boarded gable end over the front.
            float span = PorchHalf + 0.22f, rise = PorchRidge - PorchEave, slope = Mathf.Sqrt(span * span + rise * rise);
            float pitch = Mathf.Atan2(rise, span) * Mathf.Rad2Deg, roofLen = PorchDepth + 0.35f, roofZ = back + roofLen / 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                var tilt = Quaternion.Euler(0f, 0f, -s * pitch);
                var mid = new Vector3(s * span / 2f, (PorchEave + PorchRidge) / 2f + 0.07f, roofZ);
                Box("PorchRoof", mid.x, mid.y, mid.z, slope + 0.04f, 0.06f, roofLen, dark, tilt);
                // Shingle courses along the slope.
                for (int c = 1; c <= 3; c++)
                {
                    float f = c / 4f;
                    Box("PorchShingles", s * span * f, PorchRidge - rise * f + 0.115f, roofZ, 0.03f, 0.02f, roofLen, wood, tilt, false);
                }
            }
            Box("PorchRidge", 0f, PorchRidge + 0.12f, roofZ, 0.1f, 0.08f, roofLen + 0.02f, wood, null, false);
            var gable = new List<Vector3> { P(-PorchHalf, PorchEave + 0.12f, back + PorchDepth - 0.02f), P(PorchHalf, PorchEave + 0.12f, back + PorchDepth - 0.02f), P(0f, PorchRidge + 0.03f, back + PorchDepth - 0.02f) };
            PorchPanel(parent, gable, dir, 0.04f, wood);

            // The front door on the siding: dark boards in a frame, four raised panels, an iron knob and a knocker.
            float doorZ = 0.16f, doorH = 2.0f, doorY = PorchDeck + doorH / 2f;
            Box("FrontDoor", 0f, doorY, doorZ, 1.0f, doorH, 0.06f, dark);
            foreach (float s in new[] { -1f, 1f })
            {
                Box("DoorJamb", s * 0.56f, doorY + 0.04f, doorZ + 0.02f, 0.12f, doorH + 0.08f, 0.09f, wood);
                foreach (float y in new[] { PorchDeck + 0.55f, PorchDeck + 1.45f })
                    Box("DoorPanel", s * 0.22f, y, doorZ + 0.04f, 0.34f, 0.72f, 0.03f, wood, null, false);
            }
            Box("DoorHead", 0f, PorchDeck + doorH + 0.1f, doorZ + 0.03f, 1.36f, 0.14f, 0.1f, wood);
            Prop("DoorKnob", parent, ClayKit.Ball, P(0.36f, PorchDeck + 1.0f, doorZ + 0.06f), Quaternion.identity, Vector3.one * 0.08f, iron, false);
            Box("DoorKnocker", 0f, PorchDeck + 1.45f, doorZ + 0.06f, 0.14f, 0.18f, 0.025f, iron, null, false);

            // The lantern's iron: a bracket from the wall, a cap and a base, four corner bars (its glass is each dimension's own).
            var l = PorchLamp;
            Box("LampBracket", l.x, l.y + 0.2f, (0.14f + l.z) / 2f, 0.05f, 0.05f, l.z - 0.14f, iron, null, false);
            Box("LampCap", l.x, l.y + 0.17f, l.z, 0.24f, 0.06f, 0.24f, iron, null, false);
            Box("LampCapTop", l.x, l.y + 0.23f, l.z, 0.12f, 0.06f, 0.12f, iron, null, false);
            Box("LampBase", l.x, l.y - 0.16f, l.z, 0.22f, 0.05f, 0.22f, iron, null, false);
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                Box("LampBar", l.x + sx * 0.09f, l.y, l.z + sz * 0.09f, 0.025f, 0.3f, 0.025f, iron, null, false);
        }

        /// <summary>A flat panel through three or more points (in order), "thick" deep along "normal": the gable end's boards.</summary>
        static void PorchPanel(Transform parent, List<Vector3> pts, Vector3 normal, float thick, Material mat)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>(); var norms = new List<Vector3>();
            int n = pts.Count;
            foreach (float s in new[] { 1f, -1f })
            {
                int baseI = verts.Count;
                for (int i = 0; i < n; i++)
                {
                    verts.Add(pts[i] + normal * (s * thick / 2f));
                    norms.Add(normal * s);
                    uvs.Add(new Vector2(Vector3.Dot(pts[i], Vector3.Cross(Vector3.up, normal)) * 0.5f, pts[i].y * 0.5f));
                }
                for (int i = 1; i + 1 < n; i++)
                {
                    int a = baseI, b = baseI + i, c = baseI + i + 1;
                    // (Each face wound to face its own way.)
                    if (Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), normal * s) > 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
                    else { tris.Add(a); tris.Add(c); tris.Add(b); }
                }
            }
            var mesh = new Mesh { name = "PorchGable" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            s_countryTemp.Add(mesh);
            Prop("PorchGable", parent, mesh, Vector3.zero, Quaternion.identity, Vector3.one, mat, false);
        }

        /// <summary>This dimension's porch lanterns: the glowing glass and the light it throws over the porch, flickering now and then.</summary>
        static void AddPorchLights(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            var lights = new GameObject("PorchLights") { layer = layer }.transform;
            lights.SetParent(parent, false);
            int k = 0;
            foreach (var (at, dir, perp) in PorchSpots(maze))
            {
                var glassAt = at + perp * PorchLamp.x + Vector3.up * PorchLamp.y + dir * PorchLamp.z;
                var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(glass.GetComponent<Collider>());
                glass.name = "PorchLampGlass";
                glass.layer = layer;
                glass.transform.SetParent(lights, false);
                glass.transform.SetPositionAndRotation(glassAt, Quaternion.LookRotation(dir));
                glass.transform.localScale = new Vector3(0.15f, 0.27f, 0.15f);
                var r = glass.GetComponent<Renderer>();
                r.sharedMaterial = skin.hauntFlame;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var lightGo = new GameObject("PorchLight") { layer = layer };
                lightGo.transform.SetParent(lights, false);
                // (Under the roof over the deck, towards the lantern's side, so it falls across the boards, the door and the step.)
                lightGo.transform.position = at + perp * 0.45f + Vector3.up * 1.75f + dir * 1.0f;
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 6f;
                light.intensity = PorchFlicker.Bright;
                light.color = new Color(1f, 0.66f, 0.32f);
                light.shadows = LightShadows.None;
                light.cullingMask = 1 << layer;   // (this dimension's own porch)
                var f = lightGo.AddComponent<PorchFlicker>();
                f.lamp = light; f.glass = r; f.seed = k++;
            }
        }
    }

    /// <summary>
    /// A porch lantern: a steady, warm glow with a faint candle waver, and every now and again (every
    /// 5-13 s, its own times) it stutters: a second or so of quick dips and blinks before it steadies.
    /// The times come from the clock and the lantern's number, so its copies in every dimension
    /// flicker together.
    /// </summary>
    public class PorchFlicker : MonoBehaviour
    {
        public const float Bright = 3.2f;
        static readonly Color Flame = new Color(1f, 0.55f, 0.18f);
        public Light lamp;
        public Renderer glass;
        public int seed;
        MaterialPropertyBlock _block;
        int _step = -1;

        static float Hash(int a, int b) { unchecked { uint h = (uint)(a * 73856093 ^ b * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xFFFFFF) / 16777216f; } }

        void Update()
        {
            int step = Mathf.FloorToInt(Time.time * 15f);   // (stop-motion steps, like the house's candles)
            if (step == _step || lamp == null) return;
            _step = step;
            float t = step / 15f;
            float f = 0.92f + 0.08f * Mathf.PerlinNoise(t * 1.7f, seed * 3.1f);   // the waver
            // The stutters: in each 9 s stretch, one burst at a time of its own (some stretches pass without one).
            int cycle = Mathf.FloorToInt((t + seed * 2.3f) / 9f);
            float into = (t + seed * 2.3f) - cycle * 9f;
            float burstAt = 0.5f + Hash(cycle, seed) * 7f, burstLen = 0.5f + Hash(cycle, seed + 101) * 0.9f;
            if (Hash(cycle, seed + 202) < 0.8f && into >= burstAt && into < burstAt + burstLen)
            {
                float n = Hash(step, seed + 303);
                f = n < 0.35f ? 0.08f : n < 0.6f ? 0.45f : 1f;   // blinks out, dips, comes back
            }
            lamp.intensity = Bright * f;
            if (glass != null)
            {
                if (_block == null) _block = new MaterialPropertyBlock();
                glass.GetPropertyBlock(_block);
                _block.SetColor("_EmissionColor", Flame * (0.4f + 2.2f * f));
                glass.SetPropertyBlock(_block);
            }
        }
    }
}
