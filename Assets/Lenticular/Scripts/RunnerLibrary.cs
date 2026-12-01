using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The runner (player character) looks. Each is built under an "Avatar" object, so it can be
    /// swapped at any time, and faces +Z (forward). Nearly all are sculpted as ONE skinned mesh
    /// (see <see cref="Sculpt"/>): a body in a single surface, limbs that bend at their joints,
    /// clothes laid on the skin, and rigid parts bound to a joint; the mesh is made once and
    /// shared, so a rebuild only makes the joints. (The Wisp is a glowing orb and the Ghost a
    /// clay sheet shaped every frame, so those two keep their own parts.) The models are in the
    /// RunnerLibrary.Figures*.cs and RunnerLibrary.Vehicles.cs files; shared anatomy (heads,
    /// arms, shoes, joints) is in RunnerLibrary.Body.cs.
    /// </summary>
    public static partial class RunnerLibrary
    {
        /// <summary>
        /// The zombie (Infected, in the Multiplayer Arcade): not a skin you can pick, so it isn't in
        /// <see cref="Names"/> (skins pair with maze skin packs by index). Sent over the network as this number.
        /// </summary>
        public const int ZombieIndex = 200;

        /// <summary>A runner number that's safe to build (a skin, or the zombie).</summary>
        public static int Clean(int index) => index == ZombieIndex ? ZombieIndex : Mathf.Clamp(index, 0, Names.Length - 1);

        public static readonly string[] Names = { Loc.Mark("Classic"), Loc.Mark("Knight"), Loc.Mark("Wisp"), Loc.Mark("Suit"), Loc.Mark("Ghost"), Loc.Mark("Fairy"), Loc.Mark("Cowboy"), Loc.Mark("Astronaut"), Loc.Mark("Vampire"), Loc.Mark("Race Car"), Loc.Mark("Inmate"), Loc.Mark("Alien"), Loc.Mark("Tank"), Loc.Mark("Race Boat"), Loc.Mark("Gladiator"), Loc.Mark("Excavator"), Loc.Mark("Footballer"), Loc.Mark("Minotaur"), Loc.Mark("Dragon Dance"), Loc.Mark("Catrina") };

        /// <summary>
        /// Free what a figure made for itself alone and Unity won't free with it: its materials (those of parts switched off
        /// too, and of foam, spray and smoke it never got to leave), its cloth and its ghost's robe. (Not left to the parts'
        /// own OnDestroy: an opponent's figure that was never shown never woke, and Unity doesn't call it then.)
        /// </summary>
        public static void ReleaseOwned(Transform figure)
        {
            if (figure == null || !Application.isPlaying) return;
            foreach (var r in figure.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null) Object.Destroy(m);
            foreach (var b in figure.GetComponentsInChildren<BoatAnimator>(true)) { Object.Destroy(b.foamMaterial); Object.Destroy(b.sprayMaterial); }
            foreach (var c in figure.GetComponentsInChildren<RaceCarAnimator>(true)) Object.Destroy(c.smokeMaterial);
            foreach (var c in figure.GetComponentsInChildren<CapeCloth>(true)) c.ReleaseMesh();
            foreach (var f in figure.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && f.sharedMesh.name == "GhostRobe") Object.Destroy(f.sharedMesh);
        }

        /// <summary>Replace whatever avatar the parent has with the chosen look.</summary>
        public static GameObject Build(int index, Transform parent, int layer, Shader lit, Shader watercolor, Shader aura = null)
        {
            var old = parent.Find("Avatar");
            if (old != null)
            {
                old.name = "Avatar (old)";
                ReleaseOwned(old);
                if (Application.isPlaying) Object.Destroy(old.gameObject);
                else Object.DestroyImmediate(old.gameObject);
            }

            var avatar = new GameObject("Avatar");
            avatar.transform.SetParent(parent, false);

            if (index == ZombieIndex) BuildZombie(avatar.transform, lit);
            else switch (Mathf.Clamp(index, 0, Names.Length - 1))
            {
                case 1: BuildKnight(avatar.transform, watercolor != null ? watercolor : lit); break;
                case 2: BuildWisp(avatar.transform, lit, aura); break;
                case 3: BuildSuit(avatar.transform, lit); break;
                case 4: BuildGhost(avatar.transform, lit); break;
                case 5: BuildFairy(avatar.transform, lit); break;
                case 6: BuildCowboy(avatar.transform, lit); break;
                case 7: BuildAstronaut(avatar.transform, lit); break;
                case 8: BuildVampire(avatar.transform, lit); break;
                case 9: BuildRaceCar(avatar.transform, lit); break;
                case 10: BuildInmate(avatar.transform, lit); break;
                case 11: BuildAlien(avatar.transform, lit); break;
                case 12: BuildTank(avatar.transform, lit); break;
                case 13: BuildRaceBoat(avatar.transform, lit); break;
                case 14: BuildGladiator(avatar.transform, lit); break;
                case 15: BuildExcavator(avatar.transform, lit); break;
                case 16: BuildFootballer(avatar.transform, lit); break;
                case 17: BuildMinotaur(avatar.transform, lit); break;
                case 18: BuildDragonDance(avatar.transform, lit); break;
                case 19: BuildCatrina(avatar.transform, lit); break;
                default: BuildClassic(avatar.transform, lit); break;
            }

            SetLayer(avatar, layer);
            return avatar;
        }

        // ---------------- Knight ----------------

        static Color C(float r, float g, float b) => new Color(r, g, b);

        static Material Paint(Shader shader, Color a, Color b, Color accent, Color shadow, Color ink)
        {
            var m = new Material(shader);
            m.SetColor("_ColorA", a);
            m.SetColor("_ColorB", b);
            m.SetColor("_AccentColor", accent);
            m.SetColor("_ShadowColor", shadow);
            m.SetColor("_InkColor", ink);
            m.SetFloat("_Pattern", 0f);
            m.SetFloat("_WashScale", 6.5f);   // the figure is small, so a finer wash
            m.SetFloat("_InkWidth", 3f);      // bold outlines, like the castle's ink
            m.SetFloat("_PaperBleed", 0.2f);
            m.SetFloat("_ObjectSpace", 2f);   // paint stays where it sat in the rest pose, so it moves with each limb
            m.SetFloat("_RimInk", 0.85f);     // a drawn outline round the rounded forms
            return m;
        }

        // ---------------- Wisp ----------------

        /// <summary>
        /// A glowing orb that floats and bobs, with an orbiting spark, two soft aura shells and a
        /// light of its own. <see cref="WispGlow"/> colours it from the palette and makes it pulse.
        /// </summary>
        static void BuildWisp(Transform root, Shader lit, Shader aura)
        {
            var glow = Lit(lit, Color.white, 0.9f, emission: Color.white * 2f);
            var spark = Lit(lit, new Color(1f, 0.97f, 0.85f), 0.9f, emission: new Color(1f, 0.95f, 0.8f) * 3f);

            var core = new GameObject("Core").transform;
            core.SetParent(root, false);
            core.localPosition = new Vector3(0f, 1.2f, 0f);
            var coreBall = Part(PrimitiveType.Sphere, core, Vector3.zero, Vector3.one * 0.7f, glow, castShadows: false);
            Part(PrimitiveType.Sphere, core, new Vector3(0f, 0.05f, 0.28f), Vector3.one * 0.16f, spark, castShadows: false); // "face" glint
            var orbit = new GameObject("Orbit").transform;
            orbit.SetParent(core, false);
            Part(PrimitiveType.Sphere, orbit, new Vector3(0.75f, 0f, 0f), Vector3.one * 0.14f, spark, castShadows: false);

            // Aura: a bright inner halo and a wide, faint outer haze (additive glow shells).
            GameObject inner = null, outer = null;
            if (aura != null)
            {
                inner = Part(PrimitiveType.Sphere, core, Vector3.zero, Vector3.one * 1.3f, AuraMaterial(aura, 1.6f), castShadows: false);
                outer = Part(PrimitiveType.Sphere, core, Vector3.zero, Vector3.one * 2.6f, AuraMaterial(aura, 3.2f), castShadows: false);
            }

            // A real light, so the wisp tints the walls and floor around it.
            var lightGo = new GameObject("Glow Light");
            lightGo.transform.SetParent(core, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.range = 5f;
            light.intensity = 2f;

            core.gameObject.AddComponent<WispMotion>().orbit = orbit;
            var pulse = core.gameObject.AddComponent<WispGlow>();
            pulse.core = coreBall.GetComponent<Renderer>();
            pulse.innerAura = inner != null ? inner.GetComponent<Renderer>() : null;
            pulse.outerAura = outer != null ? outer.GetComponent<Renderer>() : null;
            pulse.glowLight = light;
        }

        static Material AuraMaterial(Shader aura, float falloff)
        {
            var m = new Material(aura);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Intensity", 0.8f);
            m.SetFloat("_Falloff", falloff);
            return m;
        }

        // ---------------- Ghost (Haunted House theme) ----------------

        /// <summary>
        /// A tall, slim phantom in claymation robes, modelled in Blender (Tools/Blender/ghost_study.py;
        /// Resources/Runners/Ghost.bytes from ghost_export.py): pale, cold grey-blue clay, lumpy and thumbprinted, with a
        /// faint glow; a deep cowl whose cloth drapes over a void (it comes forward and down over the top, gathers in long
        /// folds round the opening and rolls softly in, into darkness); a mantle falling from the hood over the shoulders,
        /// to the waist in front and in long points at the sides; the robe below in long folds to a ragged hem that pools
        /// just over the ground. <see cref="GhostAnimator"/> moves it at stop-motion speed; round its base, faint teal-green
        /// fog rises smoothly (<see cref="GhostFog"/>), and it carries a cool light.
        /// </summary>
        static void BuildGhost(Transform root, Shader lit)
        {
            var robeMat = ClayKit.Clay(lit, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.70f, 0.74f, 0.79f), 0.30f, new Vector2(1.7f, 1.7f));   // (finer thumbprints than the old sheet's)
            robeMat.EnableKeyword("_EMISSION");
            robeMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            robeMat.SetColor("_EmissionColor", new Color(0.10f, 0.12f, 0.18f));
            var insideMat = ClayKit.Clay(lit, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.19f, 0.20f, 0.235f), 0.2f);
            var voidMat = Lit(lit, new Color(0.012f, 0.012f, 0.016f), 0f);

            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            var robeGo = new GameObject("Robe");
            robeGo.transform.SetParent(body, false);
            var robe = robeGo.AddComponent<MeshFilter>();
            var robeRenderer = robeGo.AddComponent<MeshRenderer>();
            var model = RunnerModel.Load("Ghost");
            if (model != null)
            {
                var mesh = Object.Instantiate(model.mesh);   // (its own copy: GhostAnimator reshapes it)
                mesh.name = "GhostRobe";
                robe.sharedMesh = mesh;
                var mats = new Material[model.materials.Length];
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = model.materials[i] == "void" ? voidMat : model.materials[i] == "robe inside" ? insideMat : robeMat;
                robeRenderer.sharedMaterials = mats;
            }
            else Debug.LogWarning("Ghost: Resources/Runners/Ghost.bytes is missing.");

            // A cool glow, low down in its fog, so it lights the dusky rooms round it (without glaring on its hood).
            // (On the root, not the body: the body moves in stop-motion steps, and a light that jumped with it would make
            // the walls and floor round it jump too, 12 times a second.)
            var lightGo = new GameObject("Ghost Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.535f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.62f, 0.90f, 0.84f);
            light.intensity = 1.1f;
            light.range = 3.6f;
            light.shadows = LightShadows.None;

            GhostFog.Make(root);

            var anim = root.gameObject.AddComponent<GhostAnimator>();
            anim.body = body;
            anim.robe = robe;
            anim.Init();
        }

        /// <summary>See-through white water (the wake's foam and the rooster tail's spray); alpha is set per piece.</summary>
        static Material SprayMaterial(Shader lit, string name)
        {
            var m = SmokeMaterial(lit);
            m.name = name;
            m.SetColor("_BaseColor", new Color(0.92f, 0.96f, 1f, 0.6f));
            m.SetFloat("_Smoothness", 0.6f);
            return m;
        }

        /// <summary>Woodland camouflage: blotches of olive, brown and black-green.</summary>
        static Texture2D s_camo, s_tread; // (built once and shared: the avatar is rebuilt often)

        static Texture2D CamoTexture()
        {
            if (s_camo != null) return s_camo;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "Camo", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float a = Mathf.PerlinNoise(x * 0.09f, y * 0.09f), b = Mathf.PerlinNoise(x * 0.11f + 30f, y * 0.11f + 7f);
                Color c = new Color(0.36f, 0.4f, 0.24f);                        // olive
                if (a > 0.62f) c = new Color(0.32f, 0.25f, 0.16f);              // brown
                if (b > 0.66f) c = new Color(0.14f, 0.16f, 0.11f);              // black-green
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return s_camo = tex;
        }

        /// <summary>
        /// Tread links, one per repeat: a dark gap, a bright worn cleat across the link, the plate
        /// with a centre guide horn, and rows of pin bosses at the edges. Mud caked in the gaps.
        /// </summary>
        static Texture2D TreadTexture()
        {
            if (s_tread != null) return s_tread;
            const int w = 32, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Tread", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c;
                if (x < 4) c = new Color(0.09f, 0.075f, 0.06f);                                   // the gap between links (mud)
                else if (x < 9) c = new Color(0.5f, 0.5f, 0.48f);                                 // worn cleat, polished by the ground
                else c = new Color(0.22f, 0.22f, 0.21f);                                          // the link plate
                if (x >= 9 && Mathf.Abs(y - h / 2) < 3) c = new Color(0.36f, 0.36f, 0.35f);     // centre guide horn
                if (x >= 12 && x < 16 && (y < 4 || y >= h - 4)) c = new Color(0.4f, 0.4f, 0.39f); // pin bosses at the edges
                if (y < 1 || y >= h - 1) c *= 0.6f;                                               // shadowed edge
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return s_tread = tex;
        }

        // ---- The Minotaur's war axe (Tools/Blender/minotaur_study.py, build_axe), as flat front faces for the walls ----
        // The same blades as the axe in his fist: dark iron crescents widening to a tall edge, bright steel along it, an
        // etched band inside. Blades along X, the haft along Z, the face toward +Y; the origin at the middle of the
        // blades (where the haft passes through the socket). Front faces only (seen from the corridor), so every wall
        // that carries one stays quick to build.

        /// <summary>A point on one blade's face: t from the socket (0) to the cutting edge (1), w across it (-1 bottom, 1 top).</summary>
        static Vector3 WarAxeBlade(float t, float w, float side)
        {
            float half = 0.070f + 0.170f * Mathf.Pow(t, 1.5f);
            float x = 0.045f + 0.300f * t + 0.035f * t * (1f - w * w) - 0.040f * t * Mathf.Pow(Mathf.Abs(w), 3f);
            float z = w * half + 0.030f * t * w * Mathf.Abs(w);
            float thick = (0.016f * (1f - t) + 0.0025f) * (1f - 0.3f * Mathf.Abs(w));   // (thick by the socket, thin at the edge)
            return new Vector3(side * x, thick, z);
        }

        static Mesh s_warAxeBlades, s_warAxeEdge, s_warAxeEtch;

        /// <summary>Both blades' faces (dark iron), a little proud by the socket and thinning to the edge, as the real one does.</summary>
        internal static Mesh WarAxeBlades
        {
            get
            {
                if (s_warAxeBlades != null) return s_warAxeBlades;
                var verts = new System.Collections.Generic.List<Vector3>();
                var tris = new System.Collections.Generic.List<int>();
                const int nt = 12, nw = 10;
                foreach (float side in new[] { -1f, 1f })
                {
                    int b = verts.Count;
                    for (int i = 0; i <= nt; i++)
                    for (int j = 0; j <= nw; j++) verts.Add(WarAxeBlade(i / (float)nt, j / (float)nw * 2f - 1f, side));
                    for (int i = 0; i < nt; i++)
                    for (int j = 0; j < nw; j++)
                    {
                        int a = b + i * (nw + 1) + j, c = a + nw + 1;
                        FrontTri(verts, tris, a, c, c + 1);
                        FrontTri(verts, tris, a, c + 1, a + 1);
                    }
                }
                s_warAxeBlades = FrontMesh("WarAxeBlades", verts, tris);
                s_warAxeBlades.RecalculateNormals();   // (the face swells by the socket: let the light show it)
                return s_warAxeBlades;
            }
        }

        /// <summary>The bright steel along each cutting edge.</summary>
        internal static Mesh WarAxeEdge
        {
            get
            {
                if (s_warAxeEdge != null) return s_warAxeEdge;
                var verts = new System.Collections.Generic.List<Vector3>();
                var tris = new System.Collections.Generic.List<int>();
                const int nw = 12;
                foreach (float side in new[] { -1f, 1f })
                {
                    int b = verts.Count;
                    for (int j = 0; j <= nw; j++)
                    {
                        float w = j / (float)nw * 2f - 1f;
                        var outer = WarAxeBlade(1f, w, side); var inner = WarAxeBlade(0.9f, w, side);
                        outer.y += 0.003f; inner.y = outer.y;
                        verts.Add(outer); verts.Add(Vector3.Lerp(outer, inner, 0.45f));
                    }
                    for (int j = 0; j < nw; j++)
                    {
                        int o0 = b + 2 * j;
                        FrontTri(verts, tris, o0, o0 + 2, o0 + 3);
                        FrontTri(verts, tris, o0, o0 + 3, o0 + 1);
                    }
                }
                return s_warAxeEdge = FrontMesh("WarAxeEdge", verts, tris);
            }
        }

        /// <summary>The etching: a bright inlaid band on each blade, following the curve of its edge.</summary>
        internal static Mesh WarAxeEtch
        {
            get
            {
                if (s_warAxeEtch != null) return s_warAxeEtch;
                var verts = new System.Collections.Generic.List<Vector3>();
                var tris = new System.Collections.Generic.List<int>();
                const int n = 24;
                foreach (float side in new[] { -1f, 1f })
                {
                    int b0 = verts.Count;
                    for (int k = 0; k <= n; k++)
                    {
                        float a = Mathf.Lerp(-1.3f, 1.3f, k / (float)n);
                        float x = 0.06f + 0.24f * (0.5f + 0.5f * Mathf.Cos(a)), z = 0.13f * Mathf.Sin(a);
                        // (Across the band: toward the curve's middle, in the blade's plane.)
                        var across = new Vector2(Mathf.Cos(a) * 0.12f, Mathf.Sin(a) * 0.13f).normalized * 0.007f;
                        float y = 0.0145f * (1f - 0.5f * (0.5f + 0.5f * Mathf.Cos(a))) + 0.003f;
                        verts.Add(new Vector3(side * (x + across.x), y, z + across.y));
                        verts.Add(new Vector3(side * (x - across.x), y, z - across.y));
                    }
                    for (int k = 0; k < n; k++)
                    {
                        int o0 = b0 + 2 * k;
                        FrontTri(verts, tris, o0, o0 + 2, o0 + 3);
                        FrontTri(verts, tris, o0, o0 + 3, o0 + 1);
                    }
                }
                return s_warAxeEtch = FrontMesh("WarAxeEtch", verts, tris);
            }
        }

        /// <summary>Add a triangle wound to face +Y.</summary>
        static void FrontTri(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<int> tris, int a, int b, int c)
        {
            if (Vector3.Cross(v[b] - v[a], v[c] - v[a]).y < 0f) { int t = b; b = c; c = t; }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        static Mesh FrontMesh(string name, System.Collections.Generic.List<Vector3> verts, System.Collections.Generic.List<int> tris)
        {
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            var normals = new Vector3[verts.Count];
            var uvs = new Vector2[verts.Count];
            for (int i = 0; i < normals.Length; i++) { normals[i] = Vector3.up; uvs[i] = new Vector2(verts[i].x + 0.5f, verts[i].z + 0.5f); }
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Soft see-through grey for tyre smoke (each puff fades its own alpha).</summary>
        static Material SmokeMaterial(Shader lit)
        {
            var m = new Material(lit) { name = "TyreSmoke" };
            m.SetColor("_BaseColor", new Color(0.88f, 0.88f, 0.9f, 0.5f));
            m.SetFloat("_Smoothness", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return m;
        }

        static GameObject MeshPart(Mesh mesh, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool castShadows = true)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ---------------- Helpers ----------------

        static Material Lit(Shader lit, Color color, float smoothness, Color? emission = null)
        {
            var m = new Material(lit);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat,
            Quaternion? rotation = null, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!castShadows)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayer(child.gameObject, layer);
        }
    }
}
