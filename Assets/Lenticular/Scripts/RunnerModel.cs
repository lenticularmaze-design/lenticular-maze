using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A runner modelled in Blender rather than built in code (the Catrina, the cowboy, the knight): its mesh, already weighted to
    /// the runner's joints, read from Resources/Runners/&lt;name&gt;.bytes (written by Tools/Blender/&lt;name&gt;_export.py),
    /// and its pictures from the same folder. Each model is read once and shared by every runner wearing it;
    /// <see cref="RunnerLibrary"/> binds it to the joints.
    /// </summary>
    public sealed class RunnerModel
    {
        public Mesh mesh;
        public string[] bones;      // the joints, by name, in the order the weights use
        public string[] materials;  // what each submesh is (a key the runner's builder turns into a material)

        static readonly Dictionary<string, RunnerModel> s_models = new Dictionary<string, RunnerModel>();
        static readonly Dictionary<string, Texture2D> s_textures = new Dictionary<string, Texture2D>();

        // (Play mode can start without reloading scripts: never carry models over from the last run.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_models.Clear(); s_textures.Clear(); }

        /// <summary>Forget every model and picture read so far (they're read again on next use: after a re-export).</summary>
        public static void ClearCache() => ResetStatics();

        /// <summary>A picture from Resources/Runners (CatrinaFace, CowboyFlannel...).</summary>
        public static Texture2D Texture(string name)
        {
            if (s_textures.TryGetValue(name, out var tex) && tex != null) return tex;
            tex = Resources.Load<Texture2D>("Runners/" + name);
            if (tex == null) Debug.LogWarning($"Runner model: Resources/Runners/{name}.png is missing.");
            return s_textures[name] = tex;
        }

        public static RunnerModel Load(string name)
        {
            if (s_models.TryGetValue(name, out var cached) && cached != null && cached.mesh != null) return cached;
            var asset = Resources.Load<TextAsset>("Runners/" + name);
            if (asset == null) return null;
            using var r = new BinaryReader(new MemoryStream(asset.bytes));
            if (new string(r.ReadChars(4)) != "CTR1") { Debug.LogWarning($"Runner model: {name}.bytes isn't a runner model."); return null; }
            string Text() => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
            var model = new RunnerModel();
            model.bones = new string[r.ReadInt32()];
            for (int i = 0; i < model.bones.Length; i++) model.bones[i] = Text();
            model.materials = new string[r.ReadInt32()];
            for (int i = 0; i < model.materials.Length; i++) model.materials[i] = Text();
            int n = r.ReadInt32();
            var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n]; var bw = new BoneWeight[n];
            for (int i = 0; i < n; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) nm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++)
            {
                int a = r.ReadByte(), b = r.ReadByte();
                float w = r.ReadSingle();
                var weight = new BoneWeight();
                if (a == b || w <= 0.001f) { weight.boneIndex0 = a; weight.weight0 = 1f; }
                else if (w >= 0.999f) { weight.boneIndex0 = b; weight.weight0 = 1f; }
                else if (w > 0.5f) { weight.boneIndex0 = b; weight.weight0 = w; weight.boneIndex1 = a; weight.weight1 = 1f - w; }
                else { weight.boneIndex0 = a; weight.weight0 = 1f - w; weight.boneIndex1 = b; weight.weight1 = w; }
                bw[i] = weight;
            }
            var mesh = new Mesh { name = name };
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v; mesh.normals = nm; mesh.uv = uv; mesh.boneWeights = bw;
            // Where each point stands in the pose it was made in: the watercolour paints a figure there, so the paint
            // stays put on a moving limb (the knight). (Lit runners ignore it.)
            mesh.SetUVs(1, v);
            mesh.subMeshCount = model.materials.Length;
            for (int s = 0; s < model.materials.Length; s++)
            {
                var tri = new int[r.ReadInt32()];
                for (int i = 0; i < tri.Length; i++) tri[i] = r.ReadInt32();
                mesh.SetTriangles(tri, s, false);
            }
            mesh.RecalculateBounds();
            // Room for the figure to move in (a skirt swung, arms out, a stride) without being culled.
            var bounds = mesh.bounds;
            bounds.Expand(new Vector3(1.6f, 1.8f, 1.6f));
            mesh.bounds = bounds;
            model.mesh = mesh;
            Resources.UnloadAsset(asset);
            return s_models[name] = model;
        }

        /// <summary>
        /// Dress a runner in this model: bind it to the joints under root as they stand now (the pose the model was
        /// made in), with a material for each of its parts.
        /// </summary>
        public static SkinnedMeshRenderer Wear(Transform root, string name, System.Func<string, Material> material)
        {
            var data = Load(name);
            if (data == null) { Debug.LogWarning($"Runner model: Resources/Runners/{name}.bytes is missing."); return null; }
            var byName = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>()) byName[t.name] = t;
            var bones = new Transform[data.bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (!byName.TryGetValue(data.bones[i], out bones[i])) { Debug.LogWarning($"Runner model {name}: no joint '{data.bones[i]}'."); return null; }
            if (data.mesh.bindposes.Length == 0)
            {
                var binds = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++) binds[i] = bones[i].worldToLocalMatrix * root.localToWorldMatrix;
                data.mesh.bindposes = binds;
            }
            var mats = new Material[data.materials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = material(data.materials[i]);

            var go = new GameObject("Body");
            go.transform.SetParent(root, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = data.mesh;
            r.bones = bones;
            r.rootBone = root;
            r.sharedMaterials = mats;
            r.localBounds = data.mesh.bounds;
            r.updateWhenOffscreen = false;
            r.skinnedMotionVectors = false;
            return r;
        }
    }
}
