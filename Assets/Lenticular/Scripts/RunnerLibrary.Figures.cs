using UnityEngine;

namespace Lenticular
{
    // The sculpted figures. Each is one skinned mesh (see Sculpt): the body is a single surface
    // from the seat to the neck, the limbs bend at their joints, and clothes are laid on the skin.
    public static partial class RunnerLibrary
    {
        static void Wire(KnightAnimator a, Rig g)
        {
            a.hips = g.hips; a.torso = g.torso; a.head = g.head;
            a.shoulderL = g.shoulderL; a.shoulderR = g.shoulderR; a.elbowL = g.elbowL; a.elbowR = g.elbowR;
            a.hipL = g.hipL; a.hipR = g.hipR; a.kneeL = g.kneeL; a.kneeR = g.kneeR;
        }

        // ---------------- Suit (Neon City theme) ----------------

        /// <summary>
        /// A man in a sharp black suit: a lean face of his own (high cheekbones, a straight nose, dark brown eyes), dark
        /// brows, a neat moustache and goatee over a shadow of stubble, thick dark hair swept straight back; a white
        /// shirt and a red silk tie; a black jacket worn open, with notch lapels, a breast pocket, two buttons and a red
        /// lining; black trousers with a crease, a black belt, polished black shoes; black leather gloves; a black
        /// briefcase with brass catches in his left hand. Same joints as the Knight, animated by
        /// <see cref="KnightAnimator"/> tuned for a natural walk (relaxed elbows, fuller arm swing).
        ///
        /// The model is modelled in Blender (Tools/Blender/suit_study.py, exported by suit_export.py into
        /// Resources/Runners: Suit.bytes and SuitFace.png) standing easy, already weighted to these joints; it is bound
        /// to them as they stand in that pose. The jacket's skirt below the waist is real cloth (<see cref="CapeCloth"/>,
        /// simulated), black outside and red inside, so it swings open as he walks; the study builds it in the shape
        /// this cloth hangs in (its JACKET_SKIRT numbers are the ones set here).
        /// </summary>
        static void BuildSuit(Transform root, Shader lit)
        {
            var g = MakeRig(root, 0.98f, 0.08f, 0.55f, 0.25f, 0.47f, 0.3f, 0.33f, 0.1f, 0.1f, 0.44f);
            SuitJacketSkirt(Joint("Jacket", g.torso, V(0f, 0.04f, 0f)), g, lit);   // (at his waist, where the jacket's body ends)

            var rig = root.gameObject.AddComponent<KnightAnimator>();
            Wire(rig, g);
            rig.restElbowL = -12f;   // relaxed arms at the sides
            rig.restElbowR = -12f;
            rig.armSwing = 2.2f;     // natural, fuller arm swing
            rig.walkLean = 3f;
            rig.Pose(0f, 0f, 0f);    // (the pose the model was made in)

            RunnerModel.Wear(root, "Suit", key => SuitMaterial(lit, key));
        }

        /// <summary>The jacket's skirt, from the waist to just below the seat: wrapped round from his back to the open
        /// fronts (wrap 150: the fronts part 30 degrees either side of the middle), the front edges turned out a little.</summary>
        static void SuitJacketSkirt(Transform at, Rig g, Shader lit)
        {
            var cloth = new GameObject("JacketCloth");
            cloth.transform.SetParent(at, false);
            cloth.AddComponent<MeshFilter>();
            cloth.AddComponent<MeshRenderer>().sharedMaterials = new[] { SuitMaterial(lit, "suit"), SuitMaterial(lit, "lining") };
            var sheet = cloth.AddComponent<CapeCloth>();
            sheet.length = 0.30f;
            sheet.wrap = 150f;
            sheet.topHalfWidth = 0.196f; sheet.hemHalfWidth = 0.226f;
            sheet.topDepth = 0.130f; sheet.hemDepth = 0.166f;
            sheet.bodyCentre = 0f;
            sheet.columns = 30; sheet.rows = 9;
            sheet.folds = 5f; sheet.foldDepth = 0.006f;
            sheet.gather = 1f; sheet.droop = 0f; sheet.edgeFlare = 0.055f;
            sheet.simulate = true;
            // (wool, short: it keeps its cut better than a cape, swings with each stride and opens to show the lining)
            sheet.holdTop = 16f; sheet.holdHem = 1.5f;
            sheet.iterations = 8;   // (firmer threads: it folds rather than crumpling, where the lining would fleck through)
            sheet.reach = 0.16f;    // (and it never flies up like a cape when he turns a corner at full speed)
            sheet.thickness = 0.012f;
            // (what it can't pass through: his seat and his thighs. Not his arms: sweeping along its sides they crumpled
            // it, and they swing clear of it anyway)
            var body = new System.Collections.Generic.List<CapeCloth.Capsule>
            {
                new CapeCloth.Capsule(g.hips, V(0f, -0.10f, 0f), g.hips, V(0f, 0.10f, 0f), 0.095f),
            };
            foreach (bool left in new[] { true, false })
            {
                Transform hip = left ? g.hipL : g.hipR, knee = left ? g.kneeL : g.kneeR;
                body.Add(new CapeCloth.Capsule(hip, V(0f, 0.04f, 0f), knee, Vector3.zero, 0.088f));
            }
            sheet.colliders = body.ToArray();
            sheet.Build();
        }

        static Material SuitMaterial(Shader lit, string key)
        {
            Material Metal(Color c, float smoothness)
            {
                var m = Lit(lit, c, smoothness);
                m.SetFloat("_Metallic", 0.85f);
                return m;
            }
            switch (key)
            {
                case "face":
                {
                    var m = Lit(lit, Color.white, 0.4f);
                    m.SetTexture("_BaseMap", RunnerModel.Texture("SuitFace"));
                    return m;
                }
                case "skin": return Lit(lit, new Color(0.80f, 0.61f, 0.50f), 0.4f);
                case "eyelid": return Lit(lit, new Color(0.74f, 0.55f, 0.45f), 0.35f);
                case "ear": return Lit(lit, new Color(0.77f, 0.57f, 0.47f), 0.4f);
                case "ear bowl": return Lit(lit, new Color(0.58f, 0.39f, 0.32f), 0.35f);
                case "hair": return Lit(lit, new Color(0.085f, 0.065f, 0.055f), 0.25f);
                case "hair light": return Lit(lit, new Color(0.15f, 0.11f, 0.09f), 0.25f);
                case "hair grey": return Lit(lit, new Color(0.28f, 0.26f, 0.25f), 0.3f);
                case "lash": return Lit(lit, new Color(0.04f, 0.03f, 0.03f), 0.3f);
                case "eye white": return Lit(lit, new Color(0.86f, 0.83f, 0.80f), 0.55f);
                case "iris pale": return Lit(lit, new Color(0.46f, 0.31f, 0.17f), 0.6f);
                case "iris brown": return Lit(lit, new Color(0.23f, 0.13f, 0.07f), 0.6f);
                case "iris rim": return Lit(lit, new Color(0.05f, 0.035f, 0.03f), 0.6f);
                case "pupil": return Lit(lit, new Color(0.008f, 0.006f, 0.008f), 0.6f);
                case "glint": return Lit(lit, Color.white, 0.9f, new Color(0.6f, 0.6f, 0.6f));
                case "nail": return Lit(lit, new Color(0.80f, 0.62f, 0.52f), 0.65f);
                case "suit": return Lit(lit, new Color(0.045f, 0.045f, 0.052f), 0.3f);         // black wool
                case "suit edge": return Lit(lit, new Color(0.030f, 0.030f, 0.036f), 0.35f);
                case "lining": return Lit(lit, new Color(0.48f, 0.035f, 0.055f), 0.6f);        // red satin
                case "shirt": return Lit(lit, new Color(0.90f, 0.90f, 0.91f), 0.35f);
                case "button": return Lit(lit, new Color(0.86f, 0.85f, 0.83f), 0.7f);
                case "jacket button": return Lit(lit, new Color(0.02f, 0.02f, 0.02f), 0.75f);
                case "tie": return Lit(lit, new Color(0.68f, 0.05f, 0.07f), 0.62f);            // red silk
                case "tie knot": return Lit(lit, new Color(0.56f, 0.04f, 0.06f), 0.58f);
                case "belt": return Lit(lit, new Color(0.025f, 0.025f, 0.025f), 0.65f);
                case "glove": return Lit(lit, new Color(0.035f, 0.032f, 0.032f), 0.62f);       // black leather
                case "shoe": return Lit(lit, new Color(0.025f, 0.024f, 0.024f), 0.85f);        // polished
                case "sole": return Lit(lit, new Color(0.05f, 0.04f, 0.035f), 0.3f);
                case "case": return Lit(lit, new Color(0.035f, 0.034f, 0.036f), 0.6f);         // black leather briefcase
                case "case edge": return Lit(lit, new Color(0.02f, 0.02f, 0.022f), 0.55f);
                case "silver": return Metal(new Color(0.80f, 0.80f, 0.82f), 0.8f);
                case "brass": return Metal(new Color(0.86f, 0.66f, 0.30f), 0.75f);
                default:
                    Debug.LogWarning($"Suit: no colour for '{key}'.");
                    return Lit(lit, Color.magenta, 0.3f);
            }
        }

        // ---------------- Vampire (Vampiric theme) ----------------

        /// <summary>
        /// The Vampire, modelled in Blender (Tools/Blender/vampire_study.py; Resources/Runners/Vampire.bytes from
        /// vampire_export.py): our own vampire (no one's likeness) with a realistic face: long, gaunt and pale, deep-set dark
        /// red eyes under a heavy brow, sharp cheekbones over hollow cheeks, a narrow hooked nose, thin dark lips over the
        /// tips of two fangs, ears with a slight point; black hair slicked back from a sharp widow's peak; a high white
        /// collar and cravat with the gold medallion on its red ribbon; a black waistcoat with a scalloped hem, black
        /// sleeves, trousers and shoes; long pale bony hands, the fingers spread and curled like claws; a tall stiff
        /// collar standing up round the back of his head, red inside, flaring to points beside his face and folding down
        /// in front into red revers. His long black cape, lined in red, covers his shoulders and arms and hangs to his
        /// ankles in a hem cut in long points: real cloth (<see cref="CapeCloth"/>, simulated from the study's rest shape,
        /// VampireCape.bytes), streaming out behind as he runs, swinging round corners and settling when he stops.
        /// Animated by <see cref="KnightAnimator"/>.
        /// </summary>
        static void BuildVampire(Transform root, Shader lit)
        {
            var g = MakeRig(root, 0.98f, 0.08f, 0.55f, 0.25f, 0.47f, 0.3f, 0.33f, 0.1f, 0.1f, 0.44f);
            var cape = Joint("Cape", g.torso, V(0f, 0.55f, -0.15f));
            var rig = root.gameObject.AddComponent<KnightAnimator>();
            Wire(rig, g);
            rig.restElbowL = -20f;
            rig.restElbowR = -20f;
            rig.armSwing = 1.0f;  // arms stay close, under the cape
            rig.walkLean = 7f;    // a predatory forward lean as he strides
            rig.Pose(0f, 0f, 0f); // (the pose the model was made in)

            RunnerModel.Wear(root, "Vampire", key => VampireMaterial(lit, key));
            VampireCape(root, cape, g, lit);
        }

        /// <summary>His cape: one sheet of cloth pinned round his neck and over his shoulders (its top row), falling over
        /// his arms and down his back to his ankles. Its rest shape comes from the study (VampireCape.bytes, root space as
        /// he is built); it can't pass through his body, arms, hands or legs.</summary>
        static void VampireCape(Transform root, Transform at, Rig g, Shader lit)
        {
            var asset = Resources.Load<TextAsset>("Runners/VampireCape");
            if (asset == null) { Debug.LogWarning("Vampire: no cape (Resources/Runners/VampireCape)."); return; }
            Vector3 Local(Transform j, Vector3 rootPoint) => j.InverseTransformPoint(root.TransformPoint(rootPoint));
            var colliders = new System.Collections.Generic.List<CapeCloth.Capsule>
            {
                // (his body, front to back narrower than side to side: two capsules side by side; his chest and back)
                new CapeCloth.Capsule(g.torso, V(-0.07f, -0.06f, 0f), g.torso, V(-0.07f, 0.42f, 0f), 0.115f),
                new CapeCloth.Capsule(g.torso, V(0.07f, -0.06f, 0f), g.torso, V(0.07f, 0.42f, 0f), 0.115f),
                new CapeCloth.Capsule(g.hips, V(-0.06f, -0.12f, 0f), g.hips, V(0.06f, -0.12f, 0f), 0.11f),
            };
            foreach (bool left in new[] { true, false })
            {
                Transform hip = left ? g.hipL : g.hipR, knee = left ? g.kneeL : g.kneeR;
                Transform shoulder = left ? g.shoulderL : g.shoulderR, elbow = left ? g.elbowL : g.elbowR, hand = left ? g.handL : g.handR;
                colliders.Add(new CapeCloth.Capsule(shoulder, V(0f, 0.02f, 0f), elbow, Vector3.zero, 0.068f));   // (the shoulder and upper arm)
                colliders.Add(new CapeCloth.Capsule(elbow, Vector3.zero, hand, Vector3.zero, 0.055f));
                colliders.Add(new CapeCloth.Capsule(hand, Vector3.zero, hand, V(0f, -0.12f, 0.02f), 0.05f));     // (the hand)
                colliders.Add(new CapeCloth.Capsule(hip, Vector3.zero, knee, Vector3.zero, 0.095f));
                colliders.Add(new CapeCloth.Capsule(knee, Vector3.zero, knee, V(0f, -0.40f, 0.03f), 0.07f));
            }
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(asset.bytes)))
            {
                if (System.Text.Encoding.ASCII.GetString(r.ReadBytes(4)) != "FSK1") { Debug.LogWarning("Vampire: the cape file isn't one."); return; }
                r.ReadInt32();   // (one sheet)
                string key = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                int leaves = r.ReadInt32(), cols = r.ReadInt32(), rows = r.ReadInt32();
                int across = leaves * (cols + 1);
                var pts = new Vector3[across * (rows + 1)];
                for (int k = 0; k < pts.Length; k++)
                    pts[k] = Local(at, new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                var cloth = new GameObject("CapeCloth");
                cloth.transform.SetParent(at, false);
                cloth.AddComponent<MeshFilter>();
                cloth.AddComponent<MeshRenderer>().sharedMaterials = new[] { VampireMaterial(lit, key), VampireMaterial(lit, key + " lining") };
                var sheet = cloth.AddComponent<CapeCloth>();
                sheet.restShape = pts;
                sheet.leafColumns = cols;
                sheet.columns = across - 1;
                sheet.rows = rows;
                sheet.simulate = true;
                sheet.holdTop = 14f; sheet.holdHem = 0.35f;   // (firm over his shoulders; the long hem free to stream and swing)
                sheet.iterations = 5;
                sheet.thickness = 0.014f;
                sheet.colliders = colliders.ToArray();
                sheet.Build();
            }
        }

        static Material VampireMaterial(Shader lit, string key)
        {
            Material Metal(Color c, float smoothness, float metallic)
            {
                var m = Lit(lit, c, smoothness);
                m.SetFloat("_Metallic", metallic);
                return m;
            }
            switch (key)
            {
                case "face":
                {
                    var m = Lit(lit, Color.white, 0.5f);
                    m.SetTexture("_BaseMap", RunnerModel.Texture("VampireFace"));
                    return m;
                }
                case "skin": return Lit(lit, new Color(0.85f, 0.81f, 0.79f), 0.52f);
                case "ear": return Lit(lit, new Color(0.81f, 0.75f, 0.74f), 0.5f);
                case "ear bowl": return Lit(lit, new Color(0.62f, 0.52f, 0.53f), 0.45f);
                case "eyelid": return Lit(lit, new Color(0.76f, 0.70f, 0.70f), 0.45f);
                case "hair": return Lit(lit, new Color(0.030f, 0.027f, 0.030f), 0.36f);
                case "lash": return Lit(lit, new Color(0.03f, 0.025f, 0.03f), 0.4f);
                case "eye white": return Lit(lit, new Color(0.86f, 0.81f, 0.79f), 0.55f);
                case "iris pale": return Lit(lit, new Color(0.66f, 0.16f, 0.10f), 0.6f, new Color(0.45f, 0.05f, 0.03f));   // (a faint red glow)
                case "iris red": return Lit(lit, new Color(0.32f, 0.045f, 0.045f), 0.6f, new Color(0.22f, 0.02f, 0.02f));
                case "iris rim": return Lit(lit, new Color(0.06f, 0.015f, 0.02f), 0.6f);
                case "pupil": return Lit(lit, new Color(0.008f, 0.004f, 0.006f), 0.6f);
                case "glint": return Lit(lit, Color.white, 0.8f, new Color(1.2f, 1.2f, 1.2f));
                case "fang": return Lit(lit, new Color(0.93f, 0.91f, 0.86f), 0.7f);
                case "nail": return Lit(lit, new Color(0.36f, 0.31f, 0.33f), 0.7f);
                case "suit": return Lit(lit, new Color(0.040f, 0.040f, 0.046f), 0.38f);
                case "suit edge": return Lit(lit, new Color(0.026f, 0.026f, 0.030f), 0.5f);
                case "shirt": return Lit(lit, new Color(0.91f, 0.90f, 0.88f), 0.5f);
                case "button": return Lit(lit, new Color(0.02f, 0.02f, 0.02f), 0.75f);
                case "ribbon": return Lit(lit, new Color(0.55f, 0.04f, 0.07f), 0.65f);
                case "gold": return Metal(new Color(0.90f, 0.70f, 0.25f), 0.75f, 0.95f);
                case "jewel": return Lit(lit, new Color(0.75f, 0.04f, 0.05f), 0.85f, new Color(0.6f, 0.02f, 0.02f));
                case "shoe": return Lit(lit, new Color(0.025f, 0.024f, 0.024f), 0.82f);
                case "sole": return Lit(lit, new Color(0.05f, 0.04f, 0.035f), 0.3f);
                case "collar": return Lit(lit, new Color(0.034f, 0.032f, 0.038f), 0.45f);
                case "collar lining": return Lit(lit, new Color(0.50f, 0.030f, 0.060f), 0.7f);
                case "cape": return Lit(lit, new Color(0.034f, 0.032f, 0.038f), 0.4f);
                case "cape lining": return Lit(lit, new Color(0.50f, 0.030f, 0.060f), 0.7f);
            }
            Debug.LogWarning($"Vampire: no material for '{key}'.");
            return Lit(lit, new Color(0.3f, 0.3f, 0.3f), 0.4f);
        }

        // ---------------- Cowboy (Wild West theme) ----------------

        /// <summary>
        /// A rough, true-to-form cowboy: a real man's face, sun-weathered and narrowed against the sun (steel-blue
        /// eyes under heavy lids, a heavy brow, a strong nose, a square jaw and a broad chin), stubble, lines at the
        /// eyes and brow, an old scar through his right eyebrow, a thick handlebar moustache, ears; short hair under a
        /// brown cattleman hat (a creased, pinched crown, a wide brim curled up at the sides, a band with a silver steer
        /// concho); a mustard bandana knotted at his throat; the red flannel shirt with a collar, snaps and cuffs; a
        /// worn leather vest with lapels and silver buttons fitted over the shoulders; a tooled belt with a silver
        /// buckle and a gun belt slung low with brass cartridges; jeans under suede chaps with a laced, fringed seam;
        /// pointed boots with stacked heels and spurs; big rough hands; the revolver tied down on his right thigh.
        /// Same joints as the Suit, animated by <see cref="KnightAnimator"/>; standing still he takes a wide, crouched
        /// stance, arms out and his right hand hovering over the holster, ready to draw.
        ///
        /// The model is modelled in Blender (Tools/Blender/cowboy_study.py, exported by cowboy_export.py into
        /// Resources/Runners: Cowboy.bytes and its pictures) in that stance, already weighted to these joints; it is
        /// bound to them as they stand in it.
        /// </summary>
        static void BuildCowboy(Transform root, Shader lit)
        {
            var g = MakeRig(root, 0.98f, 0.08f, 0.55f, 0.25f, 0.47f, 0.3f, 0.31f, 0.11f, 0.1f, 0.44f);
            Joint("Hat", g.head, V(0f, 0.318f, 0f), Rot(-6f, 0f, 0f));   // (the hat rides on his head)

            var rig = root.gameObject.AddComponent<KnightAnimator>();
            Wire(rig, g);
            rig.restElbowL = -28f;   // arms bent, hands hovering by the hips
            rig.restElbowR = -32f;
            rig.armSwing = 2f;
            rig.walkLean = 4f;
            // Standing: a wide, crouched gunslinger's stance, ready to draw.
            rig.restLegSpread = 13f;
            rig.restCrouch = 16f;
            rig.restArmSpread = 14f;
            rig.restArmForward = 8f;
            rig.Pose(0f, 0f, 0f);   // (the stance the model was made in)

            RunnerModel.Wear(root, "Cowboy", key => CowboyMaterial(lit, key));
        }

        static Material CowboyMaterial(Shader lit, string key)
        {
            Material Textured(string picture, float smoothness)
            {
                var m = Lit(lit, Color.white, smoothness);
                m.SetTexture("_BaseMap", RunnerModel.Texture(picture));
                return m;
            }
            Material Metal(Color c, float smoothness)
            {
                var m = Lit(lit, c, smoothness);
                m.SetFloat("_Metallic", 0.8f);
                return m;
            }
            switch (key)
            {
                case "face": return Textured("CowboyFace", 0.45f);
                case "flannel": return Textured("CowboyFlannel", 0.15f);
                case "vest": return Textured("CowboyVest", 0.25f);
                case "chaps": return Textured("CowboyChaps", 0.15f);
                case "denim": return Textured("CowboyDenim", 0.15f);
                case "hat felt": return Textured("CowboyFelt", 0.1f);
                case "skin": return Lit(lit, new Color(0.76f, 0.54f, 0.41f), 0.45f);
                case "eyelid": return Lit(lit, new Color(0.70f, 0.49f, 0.38f), 0.4f);
                case "ear": return Lit(lit, new Color(0.72f, 0.48f, 0.36f), 0.45f);
                case "nail": return Lit(lit, new Color(0.80f, 0.62f, 0.52f), 0.65f);
                case "hair": return Lit(lit, new Color(0.19f, 0.13f, 0.09f), 0.4f);
                case "hair light": return Lit(lit, new Color(0.31f, 0.22f, 0.15f), 0.4f);
                case "hair grey": return Lit(lit, new Color(0.42f, 0.38f, 0.34f), 0.4f);
                case "lash": return Lit(lit, new Color(0.06f, 0.04f, 0.03f), 0.4f);
                case "eye white": return Lit(lit, new Color(0.84f, 0.80f, 0.76f), 0.55f);
                case "iris pale": return Lit(lit, new Color(0.52f, 0.62f, 0.68f), 0.6f);
                case "iris blue": return Lit(lit, new Color(0.25f, 0.35f, 0.46f), 0.6f);
                case "iris rim": return Lit(lit, new Color(0.06f, 0.07f, 0.09f), 0.6f);
                case "pupil": return Lit(lit, new Color(0.008f, 0.006f, 0.008f), 0.6f);
                case "glint": return Lit(lit, Color.white, 0.9f, new Color(0.6f, 0.6f, 0.6f));
                case "vest edge": return Lit(lit, new Color(0.18f, 0.11f, 0.065f), 0.35f);
                case "fringe": return Lit(lit, new Color(0.36f, 0.25f, 0.17f), 0.15f);
                case "hat band": return Lit(lit, new Color(0.11f, 0.07f, 0.045f), 0.45f);
                case "bandana": return Lit(lit, new Color(0.74f, 0.48f, 0.13f), 0.2f);
                case "bandana fold": return Lit(lit, new Color(0.58f, 0.36f, 0.09f), 0.2f);
                case "belt": return Lit(lit, new Color(0.24f, 0.14f, 0.08f), 0.45f);
                case "gun belt": return Lit(lit, new Color(0.33f, 0.20f, 0.11f), 0.4f);
                case "boot": return Lit(lit, new Color(0.27f, 0.16f, 0.10f), 0.55f);
                case "boot stitching": return Lit(lit, new Color(0.17f, 0.10f, 0.06f), 0.5f);
                case "sole": return Lit(lit, new Color(0.10f, 0.07f, 0.05f), 0.3f);
                case "snap": return Lit(lit, new Color(0.92f, 0.90f, 0.84f), 0.7f);
                case "grip": return Lit(lit, new Color(0.42f, 0.27f, 0.14f), 0.6f);
                case "turquoise": return Lit(lit, new Color(0.18f, 0.62f, 0.62f), 0.7f);
                case "silver": return Metal(new Color(0.80f, 0.80f, 0.82f), 0.8f);
                case "brass": return Metal(new Color(0.86f, 0.66f, 0.30f), 0.75f);
                case "gun steel": return Metal(new Color(0.32f, 0.33f, 0.36f), 0.7f);
                default:
                    Debug.LogWarning($"Cowboy: no colour for '{key}'.");
                    return Lit(lit, Color.magenta, 0.3f);
            }
        }


        // ---------------- Zombie (Infected) ----------------

        /// <summary>
        /// A classic movie zombie: grey-green skin, sunken glowing eyes, a slack jaw; a torn shirt
        /// hanging out at the waist, blood down the front; ragged trousers, one leg torn off at the
        /// shin, one shoe missing. <see cref="ZombieAnimator"/> holds his arms straight out in
        /// front and has him lurch along at a fast, stiff-legged walk.
        /// </summary>
        static void BuildZombie(Transform root, Shader lit)
        {
            var skin = Lit(lit, new Color(0.56f, 0.66f, 0.47f), 0.15f);
            var skinDark = Lit(lit, new Color(0.40f, 0.49f, 0.35f), 0.1f);
            var shirt = Lit(lit, new Color(0.62f, 0.58f, 0.5f), 0.1f);
            var shirtDark = Lit(lit, new Color(0.42f, 0.38f, 0.32f), 0.1f);
            var trousers = Lit(lit, new Color(0.24f, 0.27f, 0.36f), 0.1f);
            var blood = Lit(lit, new Color(0.38f, 0.04f, 0.05f), 0.4f);
            var hair = Lit(lit, new Color(0.12f, 0.1f, 0.08f), 0.1f);
            var socket = Lit(lit, new Color(0.08f, 0.09f, 0.06f), 0.2f);
            var eye = Lit(lit, new Color(0.95f, 0.92f, 0.62f), 0.5f, new Color(0.55f, 0.5f, 0.15f));
            var shoe = Lit(lit, new Color(0.18f, 0.13f, 0.1f), 0.2f);
            var teeth = Lit(lit, new Color(0.86f, 0.82f, 0.62f), 0.3f);

            var g = MakeRig(root, 0.95f, 0.08f, 0.58f, 0.27f, 0.47f, 0.31f, 0.29f, 0.11f, 0.08f, 0.43f, 0.02f);
            var sk = Sculpt.Begin(root, "Zombie");

            // Body: thin and slumped (the back rounded, the chest sunk) in a torn shirt left untucked.
            var body = sk.Chain(new[] { At(g.hips, 0f, -0.14f, 0f), At(g.torso), At(g.torso, 0f, 0.52f, 0f) }, new[]
            {
                E(0f, 0.2f, 0.106f, trousers, 0f, 0f, 2.4f),
                E(0.3f, 0.2f, 0.108f, null, 0f, 0f, 2.4f),
                E(0.72f, 0.163f, 0.1f, null, 0f, 0f, 2.4f),
                E(0.72f, 0.18f, 0.115f, shirt, 0f, 0f, 2.5f),     // the ragged hem
                E(1f, 0.17f, 0.108f, null, 0f, 0f, 2.5f),
                E(1.5f, 0.19f, 0.116f, null, 0f, -0.006f, 2.5f),
                E(1.78f, 0.222f, 0.116f, null, 0f, -0.014f, 2.6f),
                E(1.9f, 0.25f, 0.11f, null, 0f, -0.018f, 2.8f),
                E(1.965f, 0.225f, 0.1f, null, 0f, -0.016f, 2.8f),
                E(2f, 0.09f, 0.08f, null, 0f, -0.006f, 2.4f),
            }, 20, Cap.Round, Cap.Round, 0.07f, 0.035f, Seat(g), capLenA: 0.05f, capLenB: 0.02f);
            // Ragged tails hanging below the hem; blood down the front; a tear showing skin.
            sk.Panel(body, shirtDark, 0.004f, new[] { Rw(0.46f, 26f, 30f), Rw(0.58f, 14f, 40f), Rw(0.75f, 6f, 48f) });
            sk.Panel(body, shirtDark, 0.004f, new[] { Rw(0.52f, -52f, -48f), Rw(0.75f, -72f, -30f) });
            sk.Panel(body, shirtDark, 0.004f, new[] { Rw(0.5f, 168f, 174f), Rw(0.75f, 140f, 200f) });
            sk.Panel(body, blood, 0.002f, new[] { Rw(1.36f, 14f, 20f), Rw(1.46f, 8f, 30f), Rw(1.62f, 6f, 34f), Rw(1.72f, 12f, 28f), Rw(1.76f, 18f, 22f) }, false);
            sk.Panel(body, blood, 0.002f, new[] { Rw(1.12f, -34f, -30f), Rw(1.18f, -40f, -22f), Rw(1.28f, -38f, -24f), Rw(1.32f, -33f, -29f) }, false);
            sk.Panel(body, skinDark, 0.002f, new[] { Rw(1.7f, -24f, -20f), Rw(1.76f, -34f, -10f), Rw(1.82f, -30f, -16f), Rw(1.85f, -26f, -22f) }, false);

            // Neck and head: gaunt, the jaw hanging slack; sunken glowing eyes; patchy hair.
            sk.Chain(new[] { At(g.torso, 0f, 0.5f, 0f), At(g.head), At(g.head, 0f, 0.12f, 0f) }, new[] { E(0f, 0.05f, 0.05f, skin), E(2f, 0.045f, 0.045f) },
                12, Cap.None, Cap.None, 0.03f);
            sk.On(g.head);
            Skull(sk, skin, V(0f, 0.2f, 0.01f), V(0.208f, 0.265f, 0.225f), 0.7f, 0.36f);
            sk.Ball(skinDark, V(0f, 0.075f, 0.046f), V(0.126f, 0.08f, 0.13f), Rot(12f, 0f, 0f));                 // slack jaw
            sk.Box(teeth, V(0f, 0.117f, 0.1f), V(0.082f, 0.026f, 0.022f), 0.006f, null, 1);
            sk.Ball(socket, V(0f, 0.1f, 0.085f), V(0.078f, 0.03f, 0.05f), null, 1f, 10, 6);                      // the dark of the mouth
            sk.Ball(hair, V(-0.04f, 0.292f, -0.02f), V(0.17f, 0.12f, 0.19f));
            sk.Ball(hair, V(0.06f, 0.3f, -0.05f), V(0.12f, 0.09f, 0.14f));
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Ball(socket, V(s * 0.047f, 0.222f, 0.092f), V(0.064f, 0.054f, 0.03f), null, 1f, 10, 6);
                sk.Ball(eye, V(s * 0.047f, 0.222f, 0.104f), V(0.026f, 0.026f, 0.016f), null, 1f, 10, 6);
                sk.Ball(skin, V(s * 0.103f, 0.2f, 0f), V(0.028f, 0.056f, 0.036f), null, 1f, 10, 6);
            }
            sk.Ball(skin, V(0f, 0.178f, 0.112f), V(0.03f, 0.05f, 0.036f), null, 1f, 10, 6);
            sk.Ball(blood, V(0.055f, 0.128f, 0.092f), V(0.04f, 0.055f, 0.022f), null, 1f, 10, 6);                // at the mouth

            foreach (bool left in new[] { true, false })
            {
                // Arms: thin and bare from torn sleeves, reaching forward (ZombieAnimator holds them out).
                var arm = Arm(sk, left ? g.shoulderL : g.shoulderR, left ? g.elbowL : g.elbowR, left ? g.handL : g.handR, new[]
                {
                    K(0f, 0.054f, shirt), K(0.18f, 0.063f), K(0.36f, 0.064f),
                    K(0.36f, 0.046f, skin), K(1f, 0.04f), K(1.4f, 0.043f), K(2f, 0.03f),
                }, skinDark, 0.125f, 0.046f, 0.02f);
                if (!left) // blood on one forearm
                    sk.Panel(arm, blood, 0.002f, new[] { Rw(1.2f, -10f, 0f), Rw(1.3f, -30f, 20f), Rw(1.5f, -24f, 26f), Rw(1.6f, -6f, 8f) }, false);

                // Legs: ragged trousers, the left one torn off at the shin; one shoe and one bare foot.
                var knee = left ? g.kneeL : g.kneeR;
                var keys = left
                    ? new[] { K(0f, 0.08f, trousers), K(0.25f, 0.084f), K(1f, 0.063f), K(1.28f, 0.06f), K(1.28f, 0.045f, skin), K(1.5f, 0.05f), K(2f, 0.034f) }
                    : new[] { K(0f, 0.08f, trousers), K(0.25f, 0.084f), K(1f, 0.063f), K(1.4f, 0.058f), K(1.86f, 0.054f), K(1.86f, 0.036f, shoe), K(2f, 0.036f) };
                sk.Chain(new[] { At(left ? g.hipL : g.hipR), At(knee), At(knee, 0f, -0.39f, 0f) }, keys, 12, Cap.Round, Cap.None, 0.05f);
                sk.On(knee);
                if (left) Shoe(sk, skinDark, skinDark, V(0f, -0.44f, -0.08f), 0.25f, 0.1f, 0.06f, 0.6f, 0.004f, 0f);
                else Shoe(sk, shoe, shoe, V(0f, -0.44f, -0.085f), 0.275f, 0.105f, 0.08f, 0.55f);
            }
            sk.Finish();

            var rig = root.gameObject.AddComponent<ZombieAnimator>();
            rig.hips = g.hips; rig.torso = g.torso; rig.head = g.head;
            rig.shoulderL = g.shoulderL; rig.shoulderR = g.shoulderR;
            rig.elbowL = g.elbowL; rig.elbowR = g.elbowR;
            rig.hipL = g.hipL; rig.hipR = g.hipR;
            rig.kneeL = g.kneeL; rig.kneeR = g.kneeR;
            rig.Pose(0f, 0f, 0f);
        }
    }
}
