using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A boat's wake (user's request, 2026-11-26): a ribbon of foam laid on the water along the path the
    /// boat has actually taken over the last few seconds, so it curves round the turns and swings out
    /// as the boat weaves. It starts at the stern as wide as the hull and spreads into a V as it ages,
    /// fading away (Wake.shader draws the foam). Racing boats leave long, strong wakes; boats that are
    /// just cruising, small gentle ones. The ribbon lives beside the boat (not on it), on its layer.
    /// </summary>
    public class WakeTrail : MonoBehaviour
    {
        /// <summary>Half the width at the stern, how much wider each side gets by the end, how many seconds of path it covers, how strong.</summary>
        public float width = 1f, spread = 2.5f, seconds = 3f, strength = 1f;
        /// <summary>How far behind the boat's middle its stern is, and the water's height.</summary>
        public float stern = 3f, waterY = 0.03f;

        const float Step = 0.08f;   // a point laid down this often (seconds)
        static Material s_mat;

        Vector3[] _pts;
        float[] _times;
        int _head, _count;
        float _lastAt = -1f;
        Mesh _mesh;
        Transform _ribbon;
        Vector3[] _verts; Vector2[] _uvs; Vector2[] _strength; int[] _tris;

        void Start()
        {
            if (s_mat == null)
            {
                var shader = Shader.Find("Lenticular/Wake");
                if (shader == null) { enabled = false; return; }
                s_mat = new Material(shader) { name = "Wake" };
            }
            int n = Mathf.CeilToInt(seconds / Step) + 3;
            _pts = new Vector3[n]; _times = new float[n];
            var go = new GameObject(name + "Wake") { layer = gameObject.layer };
            _ribbon = go.transform;
            _ribbon.SetParent(transform.parent, false);
            _mesh = new Mesh { name = "Wake" };
            _mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = s_mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _verts = new Vector3[(n + 1) * 2]; _uvs = new Vector2[_verts.Length]; _strength = new Vector2[_verts.Length];
            _tris = new int[n * 6];
        }

        bool _primed;

        /// <summary>Starts with a straight wake already behind it, as if it had been going a while (once the boat is in its place).</summary>
        void Prime()
        {
            _primed = true;
            int n = _pts.Length;
            float now = Time.time;
            var back = -(transform.localRotation * Vector3.forward);
            for (int k = n - 1; k >= 0; k--) Add(SternNow() + back * (k * Step * 4f), now - k * Step);
            _lastAt = now;
        }

        Vector3 SternNow()
        {
            var p = transform.localPosition - transform.localRotation * Vector3.forward * stern;
            p.y = waterY;
            return p;
        }

        void Add(Vector3 p, float t)
        {
            _head = (_head + 1) % _pts.Length;
            _pts[_head] = p; _times[_head] = t;
            _count = Mathf.Min(_count + 1, _pts.Length);
        }

        void OnDestroy()
        {
            if (_ribbon != null) Destroy(_ribbon.gameObject);
            if (_mesh != null) Destroy(_mesh);
        }

        void LateUpdate()
        {
            if (_mesh == null) return;
            if (!_primed) Prime();   // (LateUpdate: after the boat's own Update has put it where it is)
            float now = Time.time;
            if (now - _lastAt >= Step) { Add(SternNow(), now); _lastAt = now; }
            if (SceneryHeights.Asleep(gameObject)) return;   // (out of sight: its path is kept up, the ribbon isn't drawn)
            // The ribbon: from the stern now, back through the points laid down, as far as "seconds" ago.
            int used = 0;
            Vector3 prev = SternNow();
            int v = 0;
            for (int k = -1; k < _count; k++)
            {
                Vector3 p; float t;
                if (k < 0) { p = prev; t = now; }
                else { int idx = (_head - k + _pts.Length) % _pts.Length; p = _pts[idx]; t = _times[idx]; }
                float age = Mathf.Clamp01((now - t) / seconds);
                // Its direction there (toward the newer point), and across it.
                Vector3 along;
                if (k < 0) along = transform.localRotation * Vector3.forward;
                else { along = prev - p; along.y = 0f; if (along.sqrMagnitude < 1e-6f) along = transform.localRotation * Vector3.forward; }
                along.Normalize();
                var across = Vector3.Cross(Vector3.up, along);
                float half = width + spread * Mathf.Sqrt(age);
                _verts[v] = p - across * half; _verts[v + 1] = p + across * half;
                _uvs[v] = new Vector2(-1f, age); _uvs[v + 1] = new Vector2(1f, age);
                _strength[v] = _strength[v + 1] = new Vector2(strength, 0f);
                v += 2; used++;
                prev = p;
                if (age >= 1f) break;
            }
            int segs = used - 1, ti = 0;
            for (int s = 0; s < segs; s++)
            {
                int a = s * 2;
                _tris[ti++] = a; _tris[ti++] = a + 2; _tris[ti++] = a + 1;
                _tris[ti++] = a + 1; _tris[ti++] = a + 2; _tris[ti++] = a + 3;
            }
            for (; ti < _tris.Length; ti++) _tris[ti] = 0;
            _mesh.Clear();
            _mesh.SetVertices(_verts, 0, used * 2);
            _mesh.SetUVs(0, _uvs, 0, used * 2);
            _mesh.SetUVs(1, _strength, 0, used * 2);
            _mesh.SetTriangles(_tris, 0, segs * 6, 0, false);
            _mesh.RecalculateBounds();
        }
    }
}
