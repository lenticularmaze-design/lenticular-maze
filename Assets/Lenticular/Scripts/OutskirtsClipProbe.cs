#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// EDITOR ONLY, for checking the rule that nothing in the outskirts passes through anything else
    /// (user's rule, 2026-11-26). Put on any object in Play mode with <see cref="Begin"/>: it gives every
    /// moving thing in the shown dimension's outskirts (boats, animals, vehicles, fliers: anything
    /// carried by a mover component) a box the shape of its body, gives the still scenery real
    /// collision shapes for the while, and every frame lists what each mover's box touches: the
    /// scenery or another mover. <see cref="Report"/> says which pairs touched and for how many frames.
    /// Flat things (ground, water, roads, rugs) don't count: movers sit on them.
    /// </summary>
    public class OutskirtsClipProbe : MonoBehaviour
    {
        sealed class Mover { public Transform t; public Vector3 centre, half; public BoxCollider box; public List<Vector3> cells = new List<Vector3>(); public float cell; }

        readonly List<Mover> _movers = new List<Mover>();
        readonly List<Collider> _added = new List<Collider>();
        readonly Dictionary<string, int> _hits = new Dictionary<string, int>();
        readonly HashSet<Collider> _ownedBy = new HashSet<Collider>();
        readonly Collider[] _buffer = new Collider[32];
        int _frames;
        int _layer;

        static readonly System.Type[] MoverTypes =
        {
            typeof(PathLoop), typeof(OrbitDrift), typeof(BatFlyer), typeof(DrifterFloat), typeof(AlebrijeMover), typeof(HorseGrazer),
            typeof(PandaWalker), typeof(TumbleweedRoller), typeof(RaceBoatDriver), typeof(TrafficDriver),
        };

        public static OutskirtsClipProbe Begin(Transform universeRoot, int layer)
        {
            var go = new GameObject("OutskirtsClipProbe");
            var p = go.AddComponent<OutskirtsClipProbe>();
            p.Setup(universeRoot, layer);
            return p;
        }

        bool IsMover(Transform t, out Component which)
        {
            which = null;
            foreach (var type in MoverTypes)
            {
                var c = t.GetComponent(type);
                if (c == null) continue;
                // (Something that only turns in place, like a crane's jib or a Ferris wheel, isn't going anywhere.)
                if (c is OrbitDrift o && o.radius < 0.5f) continue;
                which = c; return true;
            }
            return false;
        }

        void Setup(Transform root, int layer)
        {
            _layer = layer;
            var moverRoots = new HashSet<Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (IsMover(t, out _)) moverRoots.Add(t);
            // A box for each mover: its renderers' local bounds, a little inside them, lifted off the ground.
            foreach (var t in moverRoots)
            {
                bool any = false; var b = new Bounds();
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    if (r is ParticleSystemRenderer || r.GetComponentInParent<WakeTrail>() != null && r.transform != t && r.name.EndsWith("Wake")) continue;
                    Bounds lb = r is SkinnedMeshRenderer s ? s.localBounds : r is MeshRenderer && r.GetComponent<MeshFilter>()?.sharedMesh != null ? r.GetComponent<MeshFilter>().sharedMesh.bounds : r.bounds;
                    // (Into the mover's own space.)
                    var m = t.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        var pt = m.MultiplyPoint3x4(corner);
                        if (!any) { b = new Bounds(pt, Vector3.zero); any = true; } else b.Encapsulate(pt);
                    }
                }
                if (!any) continue;
                var half = b.extents * 0.9f;
                var centre = b.center;
                // (Its feet or keel rest on the ground or the water: start the box a little above its bottom.)
                float lift = Mathf.Min(0.25f / Mathf.Max(0.01f, t.lossyScale.y), half.y * 0.5f);
                centre.y += lift / 2f; half.y -= lift / 2f;
                var box = t.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true; box.center = centre; box.size = half * 2f;
                _added.Add(box);
                var mover = new Mover { t = t, centre = centre, half = half, box = box };
                // Its actual shape, as little cubes (about 0.7 m in the world) wherever its surface is: the vertices,
                // the middles of its triangles and of their edges. (So a tow rope is a line of cubes, not a big box of air.)
                float scale = Mathf.Max(0.01f, t.lossyScale.x);
                mover.cell = 0.35f / scale;   // (about 0.35 m in the world: surfaces closer than about 0.3 m count as touching)
                var cells = new HashSet<Vector3Int>();
                var baked = new Mesh();
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    Mesh mesh = null;
                    if (r is SkinnedMeshRenderer s) { s.BakeMesh(baked, true); mesh = baked; }
                    else if (r is MeshRenderer) mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh == null || !mesh.isReadable) continue;
                    var m = t.worldToLocalMatrix * (r is SkinnedMeshRenderer ? Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one) : r.transform.localToWorldMatrix);
                    var v = mesh.vertices; var tris = mesh.triangles;
                    void Mark(Vector3 p) { var q = m.MultiplyPoint3x4(p); if (q.y < b.min.y + lift) return; cells.Add(Vector3Int.FloorToInt(q / mover.cell)); }
                    foreach (var p in v) Mark(p);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        Vector3 a = v[tris[i]], bb = v[tris[i + 1]], c = v[tris[i + 2]];
                        Mark((a + bb + c) / 3f); Mark((a + bb) / 2f); Mark((bb + c) / 2f); Mark((a + c) / 2f);
                    }
                }
                Destroy(baked);
                foreach (var c in cells) mover.cells.Add((new Vector3(c.x, c.y, c.z) + Vector3.one * 0.5f) * mover.cell);
                _movers.Add(mover);
                foreach (var c in t.GetComponentsInChildren<Collider>()) _ownedBy.Add(c);
            }
            // The still scenery: real shapes for the while (flat things don't count).
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                var t = mf.transform;
                bool underMover = false;
                for (var u = t; u != null && u != root; u = u.parent) if (moverRoots.Contains(u)) { underMover = true; break; }
                if (underMover || t.name.EndsWith("Wake") || t.GetComponentInParent<SearchlightSweep>() != null) continue;   // (wakes and searchlight beams are water and light, not solid)
                var rend = mf.GetComponent<MeshRenderer>();
                if (rend == null || !rend.enabled || SceneryHeights.IsLight(rend)) continue;   // (glow and air: motes, sparks, smoke)
                if (rend.bounds.size.y < 0.35f) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                _added.Add(mc);
            }
            Physics.SyncTransforms();
        }

        void LateUpdate()
        {
            if (_movers.Count == 0) return;
            Physics.SyncTransforms();
            _frames++;
            foreach (var m in _movers)
            {
                if (m.t == null || !m.t.gameObject.activeInHierarchy) continue;
                // Each cube of its shape: what does it touch? (Another mover counts only where the other's own cubes are: see Touches.)
                float s = Mathf.Abs(m.t.lossyScale.x);
                var cubeHalf = Vector3.one * (m.cell * s * 0.45f);
                _frameHits.Clear();
                foreach (var local in m.cells)
                {
                    int n = Physics.OverlapBoxNonAlloc(m.t.TransformPoint(local), cubeHalf, _buffer, m.t.rotation, ~0, QueryTriggerInteraction.Collide);
                    for (int i = 0; i < n; i++)
                    {
                        var c = _buffer[i];
                        if (c == m.box || c.transform.IsChildOf(m.t)) continue;
                        var otherMover = c is BoxCollider bc ? _movers.Find(x => x.box == bc) : null;
                        if (otherMover != null && !Touches(otherMover, m.t.TransformPoint(local), m.cell * s)) continue;
                        if (_frameHits.Add(c.transform)) _part[c.transform] = local;
                    }
                }
                foreach (var other in _frameHits)
                {
                    string a = Name(m.t), b = Name(other);
                    // (Each pair of movers once: counted from the one listed first.)
                    if (_movers.Exists(x => x.t == other) && string.CompareOrdinal(a, b) > 0) continue;
                    string key = a + "  <->  " + b;
                    _hits.TryGetValue(key, out int k);
                    _hits[key] = k + 1;
                    if (k == 0) { _where[key] = m.t.position; _which[key] = _part.TryGetValue(other, out var lp) ? lp : Vector3.zero; }
                }
            }
        }

        readonly HashSet<Transform> _frameHits = new HashSet<Transform>();
        readonly Dictionary<string, Vector3> _where = new Dictionary<string, Vector3>(), _which = new Dictionary<string, Vector3>();
        readonly Dictionary<Transform, Vector3> _part = new Dictionary<Transform, Vector3>();

        /// <summary>Is any of this mover's own cubes within reach of a point (a cube of the given size round it)?</summary>
        static bool Touches(Mover o, Vector3 world, float size)
        {
            float so = Mathf.Abs(o.t.lossyScale.x), reach = (size + o.cell * so) * 0.45f;
            var local = o.t.InverseTransformPoint(world);
            foreach (var c in o.cells)
            {
                var d = (c - local) * so;
                if (Mathf.Abs(d.x) < reach && Mathf.Abs(d.y) < reach && Mathf.Abs(d.z) < reach) return true;
            }
            return false;
        }

        static string Name(Transform t) => t.parent != null ? $"{t.parent.name}/{t.name}#{t.GetSiblingIndex()}" : t.name;

        /// <summary>What touched what, and for how many of the frames watched.</summary>
        public string Report()
        {
            var sb = new StringBuilder($"{_movers.Count} movers watched for {_frames} frames: ");
            if (_hits.Count == 0) { sb.Append("nothing touched."); return sb.ToString(); }
            var list = new List<KeyValuePair<string, int>>(_hits);
            list.Sort((x, y) => y.Value.CompareTo(x.Value));
            sb.Append($"{_hits.Count} pairs touched:\n");
            foreach (var kv in list)
            {
                var w = _where.TryGetValue(kv.Key, out var p) ? p : Vector3.zero;
                var part = _which.TryGetValue(kv.Key, out var q) ? q : Vector3.zero;
                sb.Append($"  {kv.Key}: {kv.Value} frames (first at {w.x:0}, {w.z:0}; {new Vector2(w.x, w.z).magnitude:0} m out; the first one's part touching: across {part.x:0.0}, up {part.y:0.0}, along {part.z:0.0})\n");
            }
            return sb.ToString();
        }

        void OnDestroy()
        {
            foreach (var c in _added) if (c != null) Destroy(c);
        }
    }
}
#endif
