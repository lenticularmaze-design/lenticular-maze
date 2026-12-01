using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The faint, teal-green, phantasmal fog round the Ghost runner's base. Not clay and not stop-motion: the GhostFog
    /// shader (Resources/GhostFog.shader) moves every puff smoothly, every frame. Each rising puff is born round the
    /// ghost's hem and stays where it was born, in the world: it rises, swirls, swells and fades there while the ghost
    /// moves on, so the fog it leaves behind lies along the way it went, and never swings round when it turns. This
    /// keeps each puff's birthplace and age (one array for every ghost, through a property block); the few pools on
    /// the ground under its hem follow it, a little behind.
    /// </summary>
    public class GhostFog : MonoBehaviour
    {
        [Tooltip("How much faster every puff lives, for each metre a second the ghost is moving: its wake is a few metres, not a corridor, and the fog it leaves where it stood clears soon, to rise again round it.")]
        public float quicken = 0.4f;
        [Tooltip("How closely the pools on the ground follow the ghost (higher: closer).")]
        public float poolFollow = 6f;

        public const int Rising = 28;   // (as many as GhostFog.shader's arrays hold)
        const int Pools = 5;

        MeshRenderer _renderer;
        Material _mat;
        MaterialPropertyBlock _block;
        readonly Vector4[] _born = new Vector4[Rising];    // xyz: the ghost's base when it was born (world); w: how far through its life, 0..1
        readonly Vector4[] _start = new Vector4[Rising];   // xyz: where it starts, from there (world)
        readonly float[] _age = new float[Rising], _life = new float[Rising];
        Vector3 _last, _velocity, _pool;
        bool _started;

        static Mesh s_puffs;           // (the same for every ghost: built once)
        static Vector3[] s_spot;       // each rising puff's start round the hem (the ghost's own frame)
        static float[] s_life, s_phase;

        /// <summary>Make the fog round a ghost's base (under parent, which doesn't bob or lean).</summary>
        public static GhostFog Make(Transform parent)
        {
            var shader = Shader.Find("Lenticular/GhostFog");
            if (shader == null) { Debug.LogWarning("Ghost: no fog shader (Resources/GhostFog.shader)."); return null; }
            var go = new GameObject("Ghost Fog");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Puffs();
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.localBounds = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(18f, 4f, 18f));   // (its wake reaches well behind it)
            var fog = go.AddComponent<GhostFog>();
            fog._renderer = r;
            fog._mat = new Material(shader) { name = "GhostFog" };
            fog._mat.SetColor("_Color", new Color(0.36f, 0.84f, 0.72f, 0.55f));
            fog._mat.SetFloat("_Strength", 1f);
            fog._mat.SetFloat("_Glow", 0.35f);
            r.sharedMaterial = fog._mat;
            fog.Restart();
            return fog;
        }

        /// <summary>The puffs: rising ones round the hem, each with its own life, size and swirl; and a few pools lying on
        /// the ground under it. (Each corner carries what the shader needs: see GhostFog.shader.)</summary>
        static Mesh Puffs()
        {
            if (s_puffs != null) return s_puffs;
            var rng = new System.Random(1913);
            float R() => (float)rng.NextDouble();
            var pos = new System.Collections.Generic.List<Vector3>();
            var corner = new System.Collections.Generic.List<Vector2>();
            var puff = new System.Collections.Generic.List<Vector4>();
            var more = new System.Collections.Generic.List<Vector4>();
            var index = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            void Add(Vector3 at, Vector4 p, Vector4 m, int k)
            {
                int i = pos.Count;
                for (int c = 0; c < 4; c++)
                {
                    pos.Add(at); puff.Add(p); more.Add(m); index.Add(new Vector2(k, 0f));
                    corner.Add(new Vector2(c == 0 || c == 3 ? -1f : 1f, c < 2 ? -1f : 1f));
                }
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }
            s_spot = new Vector3[Rising]; s_life = new float[Rising]; s_phase = new float[Rising];
            for (int k = 0; k < Rising; k++)   // rising, from round the hem
            {
                float a = R() * Mathf.PI * 2f, r = 0.16f + 0.26f * R();
                var at = new Vector3(Mathf.Cos(a) * r, 0.02f + 0.06f * R(), Mathf.Sin(a) * r);
                var p = new Vector4(R(), 1f / (3.2f + 1.4f * R()), 0.55f + 0.30f * R(), 0.15f + 0.09f * R());
                Add(at, p, new Vector4(0f, (R() < 0.5f ? -1f : 1f) * (0.4f + 0.5f * R()), 0.10f + 0.08f * R(), R()), k);
                s_spot[k] = at; s_phase[k] = p.x; s_life[k] = 1f / p.y;
            }
            for (int k = 0; k < Pools; k++)    // pools on the ground
            {
                float a = R() * Mathf.PI * 2f, r = 0.15f * R();
                Add(new Vector3(Mathf.Cos(a) * r, 0.012f + 0.004f * k, Mathf.Sin(a) * r),
                    new Vector4(R(), 0.10f + 0.10f * R(), 0f, 0.38f + 0.17f * R()),
                    new Vector4(1f, (R() < 0.5f ? -1f : 1f) * (0.05f + 0.07f * R()), 0f, R()), 0);
            }
            var mesh = new Mesh { name = "GhostFogPuffs", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(pos);
            mesh.SetUVs(0, corner);
            mesh.SetUVs(1, puff);
            mesh.SetUVs(2, more);
            mesh.SetUVs(3, index);
            mesh.SetTriangles(tris, 0, false);
            mesh.bounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(3.5f, 2.2f, 3.5f));
            return s_puffs = mesh;
        }

        /// <summary>Every puff where the ghost is now, each part way through its life as it was at the start.</summary>
        void Restart()
        {
            _last = _pool = transform.position;
            _velocity = Vector3.zero;
            for (int k = 0; k < Rising; k++)
            {
                _life[k] = s_life[k];
                _age[k] = s_phase[k] * _life[k];
                Born(k);
            }
            _started = true;
            Upload();
        }

        /// <summary>Puff k starts again, round the hem where the ghost is now.</summary>
        void Born(int k)
        {
            var t = transform;
            var at = t.position;
            var from = t.rotation * (s_spot[k] * t.lossyScale.y);
            _born[k] = new Vector4(at.x, at.y, at.z, Mathf.Clamp01(_age[k] / _life[k]));
            _start[k] = new Vector4(from.x, from.y, from.z, 0f);
        }

        void LateUpdate()
        {
            if (_mat == null) return;
            if (!_started) { Restart(); return; }
            var p = transform.position;
            float dt = Time.deltaTime;
            if ((p - _last).sqrMagnitude > 4f)
            {
                // A jump (a new maze, a respawn): take the fog along, as it was.
                var d = p - _last;
                for (int k = 0; k < Rising; k++) _born[k] += new Vector4(d.x, d.y, d.z, 0f);
                _pool += d;
                _last = p;
            }
            if (dt > 0f) _velocity = Vector3.Lerp(_velocity, (p - _last) / dt, 1f - Mathf.Exp(-dt * 6f));
            _last = p;
            // Every puff lives faster while the ghost moves (by its smoothed speed, so it eases in and out).
            float aging = dt * (1f + quicken * new Vector2(_velocity.x, _velocity.z).magnitude);

            for (int k = 0; k < Rising; k++)
            {
                _age[k] += aging;
                if (_age[k] >= _life[k])
                {
                    _age[k] = Mathf.Repeat(_age[k] - _life[k], 0.1f);
                    Born(k);
                }
                _born[k].w = _age[k] / _life[k];
            }
            _pool = Vector3.Lerp(_pool, p, 1f - Mathf.Exp(-dt * poolFollow));
            Upload();
        }

        void Upload()
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.SetVectorArray("_PuffBorn", _born);
            _block.SetVectorArray("_PuffStart", _start);
            _block.SetVector("_Pool", new Vector4(_pool.x, _pool.y, _pool.z, transform.lossyScale.y));
            _renderer.SetPropertyBlock(_block);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
