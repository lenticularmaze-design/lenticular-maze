using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    // ---------------- A modern stadium crowd (The Pitch, Raceway) ----------------
    public static partial class MazeGeometry
    {
        /// <summary>Where one fan stands: feet position and which way they face (their +Z toward the action).</summary>
        struct Seat
        {
            public Vector3 pos;
            public Quaternion rot;
        }

        /// <summary>
        /// A crowd made once and shared by every dimension: the fans gathered into groups (sectors
        /// round the stadium, three interleaved sets in each), each group one mesh. Every fan moves
        /// on their own (the crowd shader does it: see MazeGeometryFans.cs and <see cref="CrowdCheer"/>);
        /// their clothes, skin and hair come from a swatch texture, and their team shirts, caps,
        /// scarves and flags take the dimension's colour.
        /// </summary>
        sealed class FanCrowd
        {
            public Mesh[] groups;
            public Vector3[] pivots;
            public float[] angles;
        }

        const int FanSectors = 24, FanSets = 3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetModernCrowd() => s_stadiums.Clear();

        /// <summary>
        /// The modern crowd's swatch texture: a 4x4 grid of colours the fans point at.
        /// 0-7 shirts, 8-10 skin tones, 11-12 hair, 13 a flag pole, 14 jeans, 15 dark trousers.
        /// </summary>
        public static Texture2D ModernCrowdSwatches()
        {
            Color[] c =
            {
                new Color(0.95f, 0.95f, 0.95f), new Color(0.12f, 0.12f, 0.14f), new Color(0.82f, 0.16f, 0.14f), new Color(0.16f, 0.32f, 0.78f),
                new Color(0.98f, 0.82f, 0.18f), new Color(0.18f, 0.6f, 0.3f), new Color(0.55f, 0.56f, 0.6f), new Color(0.96f, 0.5f, 0.12f),
                new Color(0.96f, 0.8f, 0.66f), new Color(0.76f, 0.54f, 0.38f), new Color(0.42f, 0.27f, 0.18f), new Color(0.1f, 0.08f, 0.07f),
                new Color(0.62f, 0.44f, 0.24f), new Color(0.3f, 0.3f, 0.32f), new Color(0.24f, 0.34f, 0.56f), new Color(0.16f, 0.16f, 0.18f),
            };
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "ModernCrowdSwatches", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(c);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Build a crowd from seats: at most maxFans of them (spread evenly if there are more), a
        /// share in team shirts (teamShare) and some waving flags (flagShare), all in the dimension's
        /// colour. Every fan gets their own look (build, hair or a cap, shirt, trousers) and their
        /// own way of cheering. Grouped by angle round the centre, so groups out of sight aren't drawn.
        /// </summary>
        static FanCrowd BuildModernCrowd(List<Seat> seats, int maxFans, float teamShare, float flagShare, int seed)
        {
            int groupCount = FanSectors * FanSets;
            float keep = seats.Count > maxFans ? maxFans / (float)seats.Count : 1f;

            var fans = new List<FanSpec>();
            var sum = new Vector3[groupCount];
            var count = new int[groupCount];
            for (int i = 0; i < seats.Count; i++)
            {
                int key = Hash(i * 7919 + seed);
                if (Rand01(key, 9) >= keep) continue;
                var s = seats[i];
                float angle = Mathf.Atan2(s.pos.z, s.pos.x);                        // -pi..pi round the stadium
                int sector = Mathf.Clamp((int)((angle + Mathf.PI) / (Mathf.PI * 2f) * FanSectors), 0, FanSectors - 1);
                int g = sector * FanSets + key % FanSets;
                bool flag = Rand01(key, 6) < flagShare;
                bool team = Rand01(key, 7) < teamShare;
                // How they cheer: a flag, a scarf held high (team fans), or calm, clapping, a fist, both arms up.
                float how = Rand01(key, 11);
                int cheer = flag ? CheerFlag : team && how < 0.22f ? CheerScarf : how < 0.42f ? CheerCalm : how < 0.62f ? CheerClap : how < 0.8f ? CheerFist : CheerArmsUp;
                int shirt = team ? -1 : key / 7 % 8;
                fans.Add(new FanSpec
                {
                    group = g,
                    shape = key / 5 % 3 + (Rand01(key, 12) < 0.4f ? 3 : 0),
                    cheer = cheer,
                    pos = s.pos,
                    rot = s.rot * Quaternion.Euler(0f, (Rand01(key, 4) - 0.5f) * 36f, 0f),
                    scale = 0.94f + Rand01(key, 5) * 0.16f,
                    phase = Rand01(key, 14),
                    variety = Rand01(key, 15),
                    flag = flag,
                    scarf = cheer == CheerScarf,
                    shirt = shirt,
                    sleeve = shirt,
                    skin = 8 + key / 11 % 3,
                    hair = 11 + key / 13 % 2,
                    legs = 14 + key / 3 % 2,
                    extra = flag ? 13 : shirt, // the flag's pole; otherwise the colour of their cap, if they wear one
                });
                sum[g] += s.pos;
                count[g]++;
            }

            var crowd = new FanCrowd { pivots = new Vector3[groupCount], angles = new float[groupCount] };
            for (int g = 0; g < groupCount; g++)
            {
                crowd.pivots[g] = count[g] > 0 ? sum[g] / count[g] : Vector3.zero;
                crowd.angles[g] = ((g / FanSets) + 0.5f) / FanSectors * Mathf.PI * 2f - Mathf.PI;
            }
            crowd.groups = BuildFanGroups(fans, crowd.pivots, false);
            return crowd;
        }

        /// <summary>Put a crowd into a dimension, cheering, its team colours the dimension's own.</summary>
        static void PlaceCrowd(Transform parent, FanCrowd crowd, Material clothes, Material teamColour, int layer)
            => PlaceFanGroups(parent, crowd.groups, crowd.pivots, clothes, teamColour, layer);

        // ---------------- Shared stadiums (built once per maze size, used by every dimension) ----------------

        /// <summary>A stadium's stands (combined meshes, one per material) and its crowd, kept between rebuilds.</summary>
        sealed class StadiumCache
        {
            public float half;
            public FanCrowd crowd;
            public List<(Mesh mesh, Material mat, bool shadows)> stands;
            public Skin standsSkin;                                // the dimension the stands were built with (to swap its colours)
            public readonly List<Mesh> owned = new List<Mesh>();
        }

        static readonly Dictionary<string, StadiumCache> s_stadiums = new Dictionary<string, StadiumCache>();

        /// <summary>
        /// The cached stadium of this kind for a maze of this size, building it if needed: the stands
        /// through buildStands (combined through a batch of their own) and the crowd from seats.
        /// </summary>
        static StadiumCache Stadium(string kind, Transform parent, MazeLayout maze, Skin skin,
            System.Action<Transform> buildStands, System.Func<FanCrowd> buildCrowd)
        {
            if (s_stadiums.TryGetValue(kind, out var cache) && cache != null && Mathf.Approximately(cache.half, maze.HalfExtent) && cache.standsSkin != null)
                return cache;
            if (cache != null)
                foreach (var m in cache.owned) if (m != null) Object.Destroy(m);
            cache = new StadiumCache { half = maze.HalfExtent, standsSkin = skin, stands = new List<(Mesh, Material, bool)>() };
            if (buildStands != null)
            {
                var outer = s_batch;
                s_batch = new DecorBatch();
                var temp = new GameObject("StandsBuild").transform;
                temp.SetParent(parent, false);
                buildStands(temp);
                EndDecorBatch(temp);
                s_batch = outer;
                foreach (Transform child in temp)
                {
                    var r = child.GetComponent<MeshRenderer>();
                    if (r == null) continue;
                    var mesh = child.GetComponent<MeshFilter>().sharedMesh;
                    s_meshes.Remove(mesh); // (kept by the cache instead of freed with the maze)
                    cache.owned.Add(mesh);
                    cache.stands.Add((mesh, r.sharedMaterial, r.shadowCastingMode != ShadowCastingMode.Off));
                }
                Object.Destroy(temp.gameObject);
            }
            cache.crowd = buildCrowd();
            foreach (var m in cache.crowd.groups) cache.owned.Add(m);
            s_stadiums[kind] = cache;
            return cache;
        }

        /// <summary>Put a cached stadium's stands into a dimension, swapping the colours that belong to a dimension.</summary>
        static void PlaceStands(Transform parent, StadiumCache cache, int layer, System.Func<Material, Material> recolour)
        {
            var stands = new GameObject("Stands") { layer = layer };
            stands.transform.SetParent(parent, false);
            foreach (var (mesh, mat, shadows) in cache.stands)
            {
                var go = new GameObject(mesh.name) { layer = layer };
                go.transform.SetParent(stands.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = recolour(mat);
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        // ---------------- Raceway: fans in the grandstands ----------------

        /// <summary>
        /// Raceway: the fans in the four grandstands (see BuildGrandstands), cheering and waving flags
        /// in the dimension's colour; made once per maze size and shared by every dimension.
        /// </summary>
        public static void AddRaceCrowd(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            var cache = Stadium("race", parent, maze, skin, null, () =>
            {
                float half = maze.HalfExtent, inner = half * 1.45f + 7f, length = half * 2f + 10f;
                var seats = new List<Seat>();
                for (int s = 0; s < 4; s++)
                {
                    var rot = Quaternion.Euler(0f, s * 90f, 0f);
                    var outward = rot * Vector3.forward;
                    var side = rot * Vector3.right;
                    var face = Quaternion.LookRotation(-outward);
                    for (int k = 0; k < RaceTiers; k++)
                    {
                        float d = inner + k * RaceTierDepth + RaceTierDepth * 0.42f;
                        float y = (k + 1) * RaceTierRise + 0.3f;
                        int m = Mathf.FloorToInt((length - 1f) / 0.62f);
                        for (int f = 0; f < m; f++)
                            seats.Add(new Seat { pos = outward * d + side * ((f + 0.5f) / m - 0.5f) * (length - 1f) + Vector3.up * y, rot = face });
                    }
                }
                return BuildModernCrowd(seats, 5200, 0.22f, 0.06f, 4441);
            });
            PlaceCrowd(parent, cache.crowd, skin.raceCrowd, skin.raceBarrier, layer);
        }
    }
}
