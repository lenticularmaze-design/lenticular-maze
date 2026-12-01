using UnityEngine;

namespace Lenticular
{
    // More sculpted figures: the big, muscular ones and the footballer.
    public static partial class RunnerLibrary
    {
        // ---------------- Inmate (Prison Break theme) ----------------

        /// <summary>
        /// The Inmate (the convict), modelled in Blender (Tools/Blender/inmate_study.py; Resources/Runners/Inmate.bytes from
        /// inmate_export.py): our own man (no one's likeness) with a realistic face: broad and square, a heavy brow over
        /// deep-set grey-green eyes, a broad nose once broken, a hard mouth, a wide jaw and a square chin under heavy dark
        /// stubble; a buzz cut faded at the sides; a thick, muscular neck. A big strongman's build (broad shoulders, a
        /// deep chest, massive arms) in a bright orange jumpsuit that is one piece: its legs and its short sleeves (rolled
        /// into cuffs over his biceps) grow out of its body; a shirt collar worn open, zipped from his breastbone to his
        /// crotch, his number printed white on his left chest; black canvas slip-ons. Black-and-grey tattoos of our own
        /// on his arms (a rose, a spider web on the elbow, a clock with no hands, stars and barbed wire on his left;
        /// barbed wire, stars, a skull, a nautical star and a chain on his right) and his neck (a rose, a nautical star
        /// and small stars). <see cref="InmateAnimator"/> makes him run and keep glancing back over his shoulder.
        /// </summary>
        static void BuildInmate(Transform root, Shader lit)
        {
            var g = MakeRig(root, 0.98f, 0.08f, 0.6f, 0.36f, 0.47f, 0.31f, 0.3f, 0.11f, 0.1f, 0.44f);
            var rig = root.gameObject.AddComponent<InmateAnimator>();
            rig.hips = g.hips; rig.torso = g.torso; rig.head = g.head;
            rig.shoulderL = g.shoulderL; rig.shoulderR = g.shoulderR;
            rig.elbowL = g.elbowL; rig.elbowR = g.elbowR;
            rig.hipL = g.hipL; rig.hipR = g.hipR;
            rig.kneeL = g.kneeL; rig.kneeR = g.kneeR;
            rig.Pose(0f, 0f, 0f);   // (the pose the model was made in)
            RunnerModel.Wear(root, "Inmate", key => InmateMaterial(lit, key));
        }

        static Material InmateMaterial(Shader lit, string key)
        {
            Material Painted(string texture, float smoothness)
            {
                var m = Lit(lit, Color.white, smoothness);
                m.SetTexture("_BaseMap", RunnerModel.Texture(texture));
                return m;
            }
            switch (key)
            {
                case "face": return Painted("InmateFace", 0.45f);
                case "arms": return Painted("InmateArms", 0.45f);
                case "buzz": return Painted("InmateBuzz", 0.2f);
                case "number": return Painted("InmateNumber", 0.22f);
                case "skin": return Lit(lit, new Color(0.80f, 0.60f, 0.48f), 0.45f);
                case "ear": return Lit(lit, new Color(0.80f, 0.58f, 0.47f), 0.5f);
                case "eyelid": return Lit(lit, new Color(0.74f, 0.55f, 0.46f), 0.45f);
                case "brow": return Lit(lit, new Color(0.15f, 0.11f, 0.085f), 0.2f);
                case "lash": return Lit(lit, new Color(0.06f, 0.045f, 0.04f), 0.4f);
                case "eye white": return Lit(lit, new Color(0.86f, 0.82f, 0.78f), 0.55f);
                case "iris pale": return Lit(lit, new Color(0.52f, 0.58f, 0.58f), 0.6f);
                case "iris": return Lit(lit, new Color(0.30f, 0.37f, 0.38f), 0.6f);
                case "iris rim": return Lit(lit, new Color(0.08f, 0.10f, 0.11f), 0.6f);
                case "pupil": return Lit(lit, new Color(0.01f, 0.01f, 0.012f), 0.6f);
                case "glint": return Lit(lit, Color.white, 0.8f, new Color(1.2f, 1.2f, 1.2f));
                case "nail": return Lit(lit, new Color(0.80f, 0.64f, 0.58f), 0.65f);
                case "suit": return Lit(lit, new Color(0.96f, 0.40f, 0.08f), 0.22f);
                case "suit seam": return Lit(lit, new Color(0.80f, 0.31f, 0.05f), 0.2f);
                case "zip":
                {
                    var m = Lit(lit, new Color(0.62f, 0.60f, 0.56f), 0.7f);
                    m.SetFloat("_Metallic", 0.85f);
                    return m;
                }
                case "shoe": return Lit(lit, new Color(0.045f, 0.045f, 0.05f), 0.22f);
                case "sole": return Lit(lit, new Color(0.07f, 0.07f, 0.07f), 0.4f);
            }
            Debug.LogWarning($"Inmate: no material for '{key}'.");
            return Lit(lit, new Color(0.5f, 0.5f, 0.5f), 0.4f);
        }

        // ---------------- Gladiator (Colosseum theme) ----------------

        /// <summary>
        /// A gladiator, modelled in Blender (Tools/Blender/gladiator_study.py; Resources/Runners/Gladiator.bytes and its
        /// pictures from gladiator_export.py) to the owner's reference: an athletic man, lean enough that every muscle
        /// shows, his flesh one surface, so his hands grow out of his wrists and close round what they hold: a gladius in
        /// his right fist (a hammer grip, the round pommel below his little finger, the guard over his thumb), and in his
        /// left, palm down, the handle across the hole behind his scutum's boss. A steel helmet rising to a pointed crest
        /// over his brow, studded with iron spikes, its mask over the brow and nose with long cheek guards beside his mouth;
        /// a short dark beard; a blue-black shoulder guard framed in gold on his left shoulder (a gold key pattern along its
        /// foot, a wreath, a crescent on top), held on by a leather harness: a strap riveted to its front runs across his
        /// chest through a buckle to a loop round his right shoulder and armpit, and one riveted to its back runs across his
        /// back to a ring on the same loop; grey quilted padding bound with leather straps down his left arm; a cloth wrap
        /// on his right forearm; a wide leather belt with a gold lion medallion over a cream loincloth; tall olive-brown
        /// boots with padded cuffs and stamped shin panels. His red cloth, hung from the belt round his hips and open in
        /// front (a key pattern by its hem), is real cloth (<see cref="CapeCloth"/>, simulated), so it swings as he runs.
        ///
        /// On a rig with an athletic man's proportions (narrower shoulders and longer shins than the old gladiator's), plus
        /// ankle joints FootL/FootR so the long boots stay flat; the model is made in the pose
        /// <see cref="GladiatorAnimator"/> builds him in (Pose(0, 0, 0): the ready stance, the shield held low at his left
        /// side, the sword forward), already weighted to these joints, and is bound to them as they stand.
        /// </summary>
        static void BuildGladiator(Transform root, Shader lit)
        {
            var g = MakeRig(root, 1.00f, 0.07f, 0.58f, 0.205f, 0.45f, 0.30f, 0.27f, 0.095f, 0.08f, 0.40f);
            var rig = root.gameObject.AddComponent<GladiatorAnimator>();
            rig.hips = g.hips; rig.torso = g.torso; rig.head = g.head;
            rig.shoulderL = g.shoulderL; rig.shoulderR = g.shoulderR;
            rig.elbowL = g.elbowL; rig.elbowR = g.elbowR;
            rig.hipL = g.hipL; rig.hipR = g.hipR;
            rig.kneeL = g.kneeL; rig.kneeR = g.kneeR;
            rig.footL = Joint("FootL", g.kneeL, V(0f, -0.44f, 0f));
            rig.footR = Joint("FootR", g.kneeR, V(0f, -0.44f, 0f));
            rig.Pose(0f, 0f, 0f);   // (the pose the model was made in)
            RunnerModel.Wear(root, "Gladiator", key => GladiatorMaterial(lit, key));
            GladiatorCloth(root, g, lit);
        }

        /// <summary>His red cloth: a sheet pinned under the belt round his hips from the front of his left hip round the
        /// back to the front of his right, hanging to above his knees (rest shape from the study, root space as he is
        /// built: GladiatorCloth.bytes).</summary>
        static void GladiatorCloth(Transform root, Rig g, Shader lit)
        {
            var asset = Resources.Load<TextAsset>("Runners/GladiatorCloth");
            if (asset == null) { Debug.LogWarning("Gladiator: no red cloth (Resources/Runners/GladiatorCloth)."); return; }
            Vector3 Local(Transform j, Vector3 rootPoint) => j.InverseTransformPoint(root.TransformPoint(rootPoint));
            // (what it can't pass through: his hips and seat, and his thighs)
            var colliders = new[]
            {
                new CapeCloth.Capsule(g.hips, Local(g.hips, V(-0.07f, 0.92f, -0.01f)), g.hips, Local(g.hips, V(0.07f, 0.92f, -0.01f)), 0.115f),
                new CapeCloth.Capsule(g.hipL, Vector3.zero, g.kneeL, Vector3.zero, 0.092f),
                new CapeCloth.Capsule(g.hipR, Vector3.zero, g.kneeR, Vector3.zero, 0.092f),
            };
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(asset.bytes)))
            {
                if (System.Text.Encoding.ASCII.GetString(r.ReadBytes(4)) != "FSK1") { Debug.LogWarning("Gladiator: the cloth file isn't one."); return; }
                r.ReadInt32();   // (one sheet)
                string key = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                int leaves = r.ReadInt32(), cols = r.ReadInt32(), rows = r.ReadInt32();
                int across = leaves * (cols + 1);
                var pts = new Vector3[across * (rows + 1)];
                for (int k = 0; k < pts.Length; k++)
                    pts[k] = Local(g.hips, new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                var go = new GameObject("Red cloth");
                go.transform.SetParent(g.hips, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { GladiatorMaterial(lit, key), GladiatorMaterial(lit, key + " back") };
                var sheet = go.AddComponent<CapeCloth>();
                sheet.restShape = pts;
                sheet.columns = across - 1;
                sheet.rows = rows;
                sheet.simulate = true;
                sheet.holdTop = 16f; sheet.holdHem = 1.3f;
                sheet.iterations = 6;     // (it folds rather than crumpling)
                sheet.reach = 0.18f;      // (it swings with his stride, but never flies up over his belt)
                sheet.thickness = 0.008f;
                sheet.colliders = colliders;
                sheet.Build();
            }
        }

        static Material GladiatorMaterial(Shader lit, string key)
        {
            Material Textured(string picture, float smoothness, float metallic = 0f)
            {
                var m = Lit(lit, Color.white, smoothness);
                m.SetTexture("_BaseMap", RunnerModel.Texture(picture));
                if (metallic > 0f) m.SetFloat("_Metallic", metallic);
                return m;
            }
            Material Metal(Color c, float smoothness, float metallic)
            {
                var m = Lit(lit, c, smoothness);
                m.SetFloat("_Metallic", metallic);
                return m;
            }
            switch (key)
            {
                case "skin": return Textured("GladiatorSkin", 0.42f);
                case "hair": return Lit(lit, new Color(0.20f, 0.14f, 0.10f), 0.15f);            // the beard
                case "eye white": return Lit(lit, new Color(0.84f, 0.80f, 0.74f), 0.6f);
                case "iris": return Lit(lit, new Color(0.30f, 0.19f, 0.10f), 0.7f);
                case "pupil": return Lit(lit, new Color(0.02f, 0.015f, 0.012f), 0.7f);
                case "steel": return Metal(new Color(0.60f, 0.59f, 0.56f), 0.62f, 0.85f);      // helmet, buckle, rivets, rings
                case "iron": return Metal(new Color(0.27f, 0.25f, 0.23f), 0.5f, 0.8f);         // spikes, brackets
                case "gold": return Metal(new Color(0.88f, 0.67f, 0.31f), 0.72f, 0.9f);
                case "bronze": return Metal(new Color(0.74f, 0.50f, 0.26f), 0.66f, 0.88f);
                case "blade": return Metal(new Color(0.82f, 0.83f, 0.84f), 0.8f, 0.95f);
                case "enamel": return Textured("GladiatorKey", 0.68f, 0.5f);                    // the shoulder guard's face
                case "strap leather": return Lit(lit, new Color(0.40f, 0.27f, 0.18f), 0.38f);
                case "belt leather": return Lit(lit, new Color(0.42f, 0.38f, 0.33f), 0.32f);
                case "red leather": return Lit(lit, new Color(0.52f, 0.31f, 0.25f), 0.34f);   // the arm padding's straps
                case "grip leather": return Lit(lit, new Color(0.26f, 0.16f, 0.10f), 0.35f);
                case "hole": return Lit(lit, new Color(0.08f, 0.05f, 0.03f), 0.1f);
                case "padding": return Lit(lit, new Color(0.57f, 0.55f, 0.53f), 0.08f);
                case "wrap grey": return Lit(lit, new Color(0.53f, 0.54f, 0.55f), 0.1f);
                case "wrap tan": return Lit(lit, new Color(0.58f, 0.50f, 0.37f), 0.1f);
                case "linen": return Lit(lit, new Color(0.80f, 0.75f, 0.61f), 0.12f);
                case "boot": return Lit(lit, new Color(0.36f, 0.32f, 0.22f), 0.3f);
                case "boot panel": return Textured("GladiatorBoot", 0.38f);
                case "cuff": return Lit(lit, new Color(0.46f, 0.33f, 0.28f), 0.12f);
                case "shield red": return Lit(lit, new Color(0.62f, 0.09f, 0.07f), 0.5f);
                case "shield back": return Lit(lit, new Color(0.44f, 0.30f, 0.18f), 0.3f);
                case "wood": return Lit(lit, new Color(0.45f, 0.32f, 0.20f), 0.3f);
                case "red cloth":
                {
                    var m = Textured("GladiatorHem", 0.2f);
                    m.SetTextureScale("_BaseMap", new Vector2(1.4f, 1f));   // (the key pattern square round the sheet)
                    return m;
                }
                case "red cloth back": return Lit(lit, new Color(0.38f, 0.05f, 0.06f), 0.15f);
            }
            Debug.LogWarning($"Gladiator: no material for '{key}'.");
            return Lit(lit, new Color(0.5f, 0.4f, 0.35f), 0.4f);
        }

        // ---------------- Minotaur (The Labyrinth theme) ----------------

        /// <summary>
        /// The Minotaur, modelled in Blender (Tools/Blender/minotaur_study.py; Resources/Runners/Minotaur.bytes from
        /// minotaur_export.py): a bull's head roaring on a huge man's body. Deep-set burning amber eyes under a heavy
        /// brow, a broad muzzle and dark nose with a brass ring through it, the jaw dropped on fangs and tongue, ears out
        /// to the sides, great ridged ivory-gold horns, a curly forelock; a dark shaggy mane over his neck, shoulders and
        /// back; tanned hide cracked and slashed with old scars; leather straps crossed on his chest and back at iron
        /// rings, carried over his shoulders (over the spiked iron pauldron on his left, holding it down); a wide studded
        /// belt with a great bronze medallion; shaggy pelts round his hips over two long red loincloths (simulated
        /// cloth); leather bracers with fur cuffs; furred legs wound with leather, long tufts over cloven hooves; a long
        /// tufted tail; a double-bitted war axe in his right fist. His tail is a chain of joints and his mane and pelts
        /// hang from joints of their own, all swinging a moment behind him (<see cref="SwayJoints"/>).
        /// <see cref="MinotaurAnimator"/> makes him charge head-down, horns first, and when he stops, snort and paw
        /// the ground.
        /// </summary>
        static void BuildMinotaur(Transform root, Shader lit)
        {
            // The same skeleton as ever (the Minotaur arcade mode drives it), in the pose the model was made in.
            var g = MakeRig(root, 1f, 0.08f, 0.7f, 0.44f, 0.55f, 0.34f, 0.33f, 0.15f, 0.1f, 0.44f, 0.03f);
            var tail = Joint("Tail", g.hips, V(0f, -0.02f, -0.2f), Rot(-150f, 0f, 0f));   // (hanging down and back)
            Joint("Labrys", g.handR, V(0f, -0.07f, 0f), Quaternion.AngleAxis(30f, Vector3.up) * Quaternion.AngleAxis(30f, Vector3.forward));
            var rig = root.gameObject.AddComponent<MinotaurAnimator>();
            rig.hips = g.hips; rig.torso = g.torso; rig.head = g.head; rig.tail = tail;
            rig.shoulderL = g.shoulderL; rig.shoulderR = g.shoulderR;
            rig.elbowL = g.elbowL; rig.elbowR = g.elbowR;
            rig.hipL = g.hipL; rig.hipR = g.hipR;
            rig.kneeL = g.kneeL; rig.kneeR = g.kneeR;
            rig.Pose(0f, 0f, 0f);
            g.hips.localPosition = V(0f, 0.95f, 0f);   // (the pose the model was made in: it stands a little higher)

            // The joints the model adds, where it has them (root space, as posed; minotaur_export.py prints them).
            Transform J(string name, Transform parent, Vector3 at) => Joint(name, parent, parent.InverseTransformPoint(root.TransformPoint(at)));
            rig.earL = J("EarL", g.head, V(-0.1789f, 2.0070f, 0.1512f));
            rig.earR = J("EarR", g.head, V(0.1789f, 2.0070f, 0.1512f));
            // His tail: three more joints down it (in the tail's own space), swinging on from the animator's swish.
            var tail1 = Joint("Tail1", tail, V(0.02f, 0.18f, 0.03f));
            var tail2 = Joint("Tail2", tail1, V(-0.05f, 0.22f, -0.01f));
            var tail3 = Joint("Tail3", tail2, V(-0.01f, 0.20f, -0.06f));
            // His fur: the mane hangs from three joints round his neck, the pelts from one on each thigh (so they ride
            // the leg as it swings, like a kilt); every lock bends toward its joint more and more toward its tip.
            var maneL = J("ManeL", g.torso, V(-0.1243f, 1.7429f, 0.1176f));
            var maneR = J("ManeR", g.torso, V(0.1232f, 1.7470f, 0.1216f));
            var maneB = J("ManeB", g.torso, V(-0.0008f, 1.9434f, 0.0671f));
            var peltL = J("PeltL", g.hipL, V(-0.2421f, 0.9365f, -0.0242f));
            var peltR = J("PeltR", g.hipR, V(0.2416f, 0.9364f, -0.0237f));

            RunnerModel.Wear(root, "Minotaur", key => MinotaurMaterial(lit, key));

            Vector3 Tip(Transform j, Vector3 at) => j.InverseTransformPoint(root.TransformPoint(at));
            var tailSway = root.gameObject.AddComponent<SwayJoints>();
            tailSway.joints = new[] { tail1, tail2, tail3 };
            tailSway.tips = new[] { V(-0.05f, 0.22f, -0.01f), V(-0.01f, 0.20f, -0.06f), V(0.04f, 0.30f, -0.07f) };
            tailSway.frequency = 1.7f; tailSway.damping = 0.22f; tailSway.maxLag = 0.14f;
            var maneSway = root.gameObject.AddComponent<SwayJoints>();
            maneSway.joints = new[] { maneL, maneR, maneB };
            maneSway.tips = new[]
            {
                Tip(maneL, V(-0.3499f, 1.5438f, 0.0522f)), Tip(maneR, V(0.3521f, 1.5486f, 0.0564f)), Tip(maneB, V(-0.0029f, 1.7180f, -0.1049f)),
            };
            maneSway.frequency = 2.2f; maneSway.damping = 0.28f; maneSway.maxLag = 0.07f;
            var peltSway = root.gameObject.AddComponent<SwayJoints>();
            peltSway.joints = new[] { peltL, peltR };
            peltSway.tips = new[] { Tip(peltL, V(-0.3030f, 0.6425f, -0.0647f)), Tip(peltR, V(0.2942f, 0.6522f, -0.0703f)) };
            peltSway.frequency = 2.6f; peltSway.damping = 0.3f; peltSway.maxLag = 0.06f;

            MinotaurCloth(root, g, tail, tail1, tail2, lit);
        }

        /// <summary>His two red loincloths, front and back: each a sheet of cloth pinned along his belt, hanging free to
        /// the knee (in front) and the thigh (behind). Rest shapes from the study (MinotaurCloth.bytes, root space as he
        /// is built).</summary>
        static void MinotaurCloth(Transform root, Rig g, Transform tail, Transform tail1, Transform tail2, Shader lit)
        {
            var asset = Resources.Load<TextAsset>("Runners/MinotaurCloth");
            if (asset == null) { Debug.LogWarning("Minotaur: no loincloths (Resources/Runners/MinotaurCloth)."); return; }
            Vector3 Local(Transform j, Vector3 rootPoint) => j.InverseTransformPoint(root.TransformPoint(rootPoint));
            // (what they can't pass through: his hips and seat, his thighs and shins, and his tail)
            var colliders = new[]
            {
                new CapeCloth.Capsule(g.hips, Local(g.hips, V(-0.09f, 0.86f, 0f)), g.hips, Local(g.hips, V(0.09f, 0.86f, 0f)), 0.145f),
                new CapeCloth.Capsule(g.hipL, Vector3.zero, g.kneeL, Vector3.zero, 0.125f),
                new CapeCloth.Capsule(g.hipR, Vector3.zero, g.kneeR, Vector3.zero, 0.125f),
                new CapeCloth.Capsule(g.kneeL, Vector3.zero, g.kneeL, V(0f, -0.34f, 0f), 0.10f),
                new CapeCloth.Capsule(g.kneeR, Vector3.zero, g.kneeR, V(0f, -0.34f, 0f), 0.10f),
                new CapeCloth.Capsule(tail, Vector3.zero, tail1, Vector3.zero, 0.04f),
                new CapeCloth.Capsule(tail1, Vector3.zero, tail2, Vector3.zero, 0.035f),
            };
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(asset.bytes)))
            {
                if (System.Text.Encoding.ASCII.GetString(r.ReadBytes(4)) != "FSK1") { Debug.LogWarning("Minotaur: the loincloth file isn't one."); return; }
                int sheets = r.ReadInt32();
                for (int s = 0; s < sheets; s++)
                {
                    string key = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                    int leaves = r.ReadInt32(), cols = r.ReadInt32(), rows = r.ReadInt32();
                    int across = leaves * (cols + 1);
                    var pts = new Vector3[across * (rows + 1)];
                    for (int k = 0; k < pts.Length; k++)
                        pts[k] = Local(g.hips, new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                    var go = new GameObject(s == 0 ? "Loincloth" : "Loincloth back");
                    go.transform.SetParent(g.hips, false);
                    go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().sharedMaterials = new[] { MinotaurMaterial(lit, key), MinotaurMaterial(lit, key + " back") };
                    var sheet = go.AddComponent<CapeCloth>();
                    sheet.restShape = pts;
                    sheet.leafColumns = cols;
                    sheet.columns = across - 1;
                    sheet.rows = rows;
                    sheet.simulate = true;
                    sheet.holdTop = 18f; sheet.holdHem = 1.4f;
                    sheet.iterations = 4;   // (two small sheets: four passes hold them)
                    sheet.reach = 0.16f;      // (it swings and streams, but never flies up over his belt)
                    sheet.thickness = 0.006f;
                    sheet.colliders = colliders;
                    sheet.Build();
                }
            }
        }

        static Material MinotaurMaterial(Shader lit, string key)
        {
            Material Textured(string picture, float smoothness)
            {
                var m = Lit(lit, Color.white, smoothness);
                m.SetTexture("_BaseMap", RunnerModel.Texture(picture));
                return m;
            }
            Material Metal(Color c, float smoothness, float metallic)
            {
                var m = Lit(lit, c, smoothness);
                m.SetFloat("_Metallic", metallic);
                return m;
            }
            switch (key)
            {
                case "hide": return Textured("MinotaurHide", 0.42f);
                case "fur strands": return Textured("MinotaurFur", 0.18f);
                case "mane strands": return Textured("MinotaurMane", 0.15f);
                case "tail strands": return Textured("MinotaurTail", 0.15f);
                case "muzzle": return Lit(lit, new Color(0.50f, 0.36f, 0.26f), 0.4f);
                case "nose": return Lit(lit, new Color(0.08f, 0.06f, 0.06f), 0.78f);
                case "nostril": return Lit(lit, new Color(0.03f, 0.02f, 0.02f), 0.4f);
                case "mouth": return Lit(lit, new Color(0.30f, 0.06f, 0.06f), 0.6f);
                case "tongue": return Lit(lit, new Color(0.62f, 0.22f, 0.24f), 0.65f);
                case "teeth": return Lit(lit, new Color(0.86f, 0.80f, 0.66f), 0.65f);
                case "eye white": return Lit(lit, new Color(0.86f, 0.78f, 0.68f), 0.78f);
                case "iris": return Lit(lit, new Color(0.95f, 0.45f, 0.08f), 0.72f, new Color(1.3f, 0.5f, 0.07f));   // (burning)
                case "eye": return Lit(lit, new Color(0.06f, 0.03f, 0.02f), 0.85f);
                case "lid": return Lit(lit, new Color(0.28f, 0.17f, 0.10f), 0.3f);
                case "ear inside": return Lit(lit, new Color(0.52f, 0.34f, 0.28f), 0.4f);
                case "horn": return Lit(lit, new Color(0.85f, 0.72f, 0.46f), 0.62f);
                case "horn base": return Lit(lit, new Color(0.58f, 0.45f, 0.28f), 0.55f);
                case "horn tip": return Lit(lit, new Color(0.95f, 0.90f, 0.78f), 0.68f);
                case "hoof": return Lit(lit, new Color(0.10f, 0.08f, 0.07f), 0.7f);
                case "claw": return Lit(lit, new Color(0.20f, 0.16f, 0.12f), 0.7f);
                case "leather": return Lit(lit, new Color(0.32f, 0.19f, 0.11f), 0.42f);
                case "leather dark": return Lit(lit, new Color(0.18f, 0.11f, 0.07f), 0.38f);
                case "wood": return Lit(lit, new Color(0.30f, 0.19f, 0.11f), 0.4f);
                case "cloth": return Lit(lit, new Color(0.56f, 0.11f, 0.08f), 0.22f);
                case "cloth back": return Lit(lit, new Color(0.40f, 0.08f, 0.06f), 0.18f);
                case "iron": return Metal(new Color(0.32f, 0.30f, 0.28f), 0.6f, 0.85f);
                case "steel": return Metal(new Color(0.62f, 0.61f, 0.58f), 0.74f, 0.9f);
                case "bronze": return Metal(new Color(0.70f, 0.47f, 0.22f), 0.68f, 0.85f);
                case "brass": return Metal(new Color(0.86f, 0.66f, 0.30f), 0.72f, 0.9f);
            }
            Debug.LogWarning($"Minotaur: no material for '{key}'.");
            return Lit(lit, new Color(0.5f, 0.4f, 0.35f), 0.4f);
        }

        // ---------------- Footballer (The Pitch theme, cel-shaded) ----------------

        /// <summary>
        /// The footballer: an athletic woman modelled in Blender (Tools/Blender/footballer_study.py, from the owner's
        /// reference sheet), cel-shaded with ink outlines to match The Pitch: dark brown hair pulled back into a high
        /// ponytail in light curls, a purple V-neck jersey with white trim and a white 26, white shorts with a purple 26,
        /// tall white socks, black boots with studs. Her ponytail rides a chain of joints (Pony1 at the tie to Pony4) that
        /// swing behind her as she runs and turns (<see cref="SwayJoints"/>, kept behind her head and back). A classic
        /// ball of black pentagons and white hexagons rolls at her feet; <see cref="FootballerAnimator"/> dribbles it as
        /// she runs and juggles it (feet, knees, head) when she stands still.
        /// </summary>
        static void BuildFootballer(Transform root, Shader lit)
        {
            var g = MakeRig(root, 0.95f, 0.07f, 0.51f, 0.150f, 0.385f, 0.295f, 0.245f, 0.085f, 0.07f, 0.40f);
            var footL = Joint("FootL", g.kneeL, V(0f, -0.40f, 0f));
            var footR = Joint("FootR", g.kneeR, V(0f, -0.40f, 0f));
            // The ponytail's joints, down it from the tie (their places in the pose she is built in, from the export).
            var ponyAt = new[] { V(0f, 1.6959f, -0.0334f), V(-0.0014f, 1.6426f, -0.1311f), V(-0.0021f, 1.4948f, -0.1327f),
                                 V(0f, 1.3717f, -0.1259f), V(0f, 1.2980f, -0.1190f) };
            var pony = new Transform[4];
            for (int i = 0; i < 4; i++)
                pony[i] = Joint("Pony" + (i + 1), i == 0 ? g.head : pony[i - 1], i == 0 ? ponyAt[0] - V(0f, 1.53f, 0f) : ponyAt[i] - ponyAt[i - 1]);

            var rig = root.gameObject.AddComponent<FootballerAnimator>();
            rig.hips = g.hips; rig.torso = g.torso; rig.head = g.head;
            rig.shoulderL = g.shoulderL; rig.shoulderR = g.shoulderR;
            rig.elbowL = g.elbowL; rig.elbowR = g.elbowR;
            rig.hipL = g.hipL; rig.hipR = g.hipR;
            rig.kneeL = g.kneeL; rig.kneeR = g.kneeR;
            rig.footL = footL; rig.footR = footR;
            rig.Bind();   // (the pose the model was made in)
            RunnerModel.Wear(root, "Footballer", key => FootballerMaterial(lit, key));

            var sway = pony[0].gameObject.AddComponent<SwayJoints>();
            sway.joints = pony;
            sway.tips = new[] { ponyAt[1] - ponyAt[0], ponyAt[2] - ponyAt[1], ponyAt[3] - ponyAt[2], ponyAt[4] - ponyAt[3] };
            sway.frequency = 1.7f;     // (soft: hair, not a tail)
            sway.damping = 0.25f;
            sway.maxLag = 0.12f;
            sway.keepBehind = new[] { g.head, g.torso, g.torso, g.torso };   // (never swung into her head at the top or her back lower down)
            sway.behind = 0.105f;

            // The ball (its own object under the runner, moved by the animator).
            var ball = Joint("Ball", root, V(0.07f, FootballerAnimator.BallRadius, 0.36f));
            var ballModel = RunnerModel.Load("FootballerBall");
            if (ballModel != null)
            {
                ball.gameObject.AddComponent<MeshFilter>().sharedMesh = ballModel.mesh;
                var mats = new Material[ballModel.materials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = FootballerMaterial(lit, ballModel.materials[i]);
                var mr = ball.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                // No shadow from the ball: each time it dropped to the foot, its shadow made Unity drop the far shadows
                // (boards, mannequins) for that frame, so they flickered with every touch.
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else Debug.LogWarning("Footballer: no ball (Resources/Runners/FootballerBall).");
            rig.ball = ball;
        }

        static Material FootballerMaterial(Shader lit, string key)
        {
            Material T(Color c, float spec = 0.3f, bool outline = true) => PitchArt.Toon("Footballer " + key, c, lit, outline, spec, 0.3f);
            Material Tex(string picture, float spec, bool outline = true)
            {
                var m = T(Color.white, spec, outline);
                m.SetTexture("_BaseMap", RunnerModel.Texture(picture));
                return m;
            }
            switch (key)
            {
                case "skin": return Tex("FootballerSkin", 0.15f);
                case "hair": return Tex("FootballerHair", 0f);   // (no shine: on her dark crown the hard highlight read as a bald patch)
                case "pony": return Tex("FootballerStrands", 0.15f, false);
                case "pony core": { var m = Tex("FootballerStrands", 0.2f, false); m.SetColor("_BaseColor", new Color(0.62f, 0.6f, 0.6f)); return m; }
                case "hair tie": return T(new Color(0.05f, 0.05f, 0.055f), 0.4f, false);
                case "eye white": return T(new Color(0.88f, 0.85f, 0.81f), 0.5f, false);
                case "iris": return T(new Color(0.36f, 0.22f, 0.12f), 0.6f, false);
                case "pupil": return T(new Color(0.02f, 0.015f, 0.012f), 0.6f, false);
                case "glint": return T(Color.white, 0.2f, false);
                case "lash": { var m = T(new Color(0.04f, 0.03f, 0.025f), 0.1f, false); m.SetFloat("_Cull", 0f); return m; }
                case "jersey": return Tex("FootballerJersey", 0.3f);
                case "trim": return T(new Color(0.95f, 0.95f, 0.96f), 0.25f);
                case "shorts": return Tex("FootballerShorts", 0.25f);
                case "sock": return T(new Color(0.95f, 0.95f, 0.96f), 0.2f);
                case "boot": return T(new Color(0.07f, 0.07f, 0.08f), 0.6f);
                case "sole": return T(new Color(0.15f, 0.15f, 0.16f), 0.3f);
                case "stud": return T(new Color(0.24f, 0.24f, 0.25f), 0.4f, false);
                case "lace": return T(new Color(0.10f, 0.10f, 0.11f), 0.2f, false);
                case "ball white": return T(new Color(0.96f, 0.96f, 0.95f), 0.4f);
                case "ball black": return T(new Color(0.06f, 0.06f, 0.065f), 0.4f);
                case "ball seam": return T(new Color(0.32f, 0.32f, 0.33f), 0.2f, false);
                default: Debug.LogWarning("Footballer: no material for '" + key + "'."); return T(Color.magenta);
            }
        }
    }
}
