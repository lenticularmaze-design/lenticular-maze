using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // More sculpted figures: the Knight (watercolour), the Astronaut, the Alien, the Fairy, the
    // Catrina and the Dragon Dance.
    public static partial class RunnerLibrary
    {
        // ---------------- Knight ----------------

        /// <summary>
        /// A knight in full plate (modelled in Blender: Tools/Blender/knight_study.py, read through
        /// <see cref="RunnerModel"/>): an armet with a pointed visor, air slots and a comb, a red horsehair crest; a
        /// gorget with a red scarf draped round it and across his chest; layered pauldrons; a ridged breastplate with a
        /// plackart, a belt and gold buckle; faulds over a red tabard skirt bordered and embroidered in gold (each half
        /// rides its own leg); couters and poleyns with fan wings, plate gauntlets, laminated sabatons; a long sword in
        /// his right fist and a red heater shield with a silver border and fleur on his left forearm; and a red cape
        /// with a ragged hem that is real cloth (<see cref="CapeCloth"/>). Painted with the watercolour shader: the paint
        /// is fixed to the armour (it doesn't slide as he moves), each plate's edges are inked (the model's UV0), and
        /// rounded forms carry a drawn outline. Animated by <see cref="KnightAnimator"/>.
        /// </summary>
        static void BuildKnight(Transform root, Shader shader)
        {
            var g = KnightRig(root);
            // What he carries rides joints of its own: the sword in his right fist, the shield on his left forearm.
            Joint("Sword", g.handR, V(0f, -0.05f, 0f), Rot(-50f, 0f, 0f));
            Joint("Shield", g.elbowL, V(-0.02f, -0.36f, 0f));
            KnightCape(Joint("Cape", g.torso, V(0f, 0.498f, -0.16f)), g, shader);
            var rig = root.gameObject.AddComponent<KnightAnimator>();
            Wire(rig, g);
            // (The cape isn't swung as a whole: the cloth itself hangs and moves.)
            rig.Pose(0f, 0f, 0f); // stand in the pose the model was made in, then put it on
            RunnerModel.Wear(root, "Knight", key => KnightMaterial(shader, key));
        }

        /// <summary>The knight model's paints, by the names its parts were given in Blender.</summary>
        static Material KnightMaterial(Shader shader, string key)
        {
            var ink = C(0.10f, 0.09f, 0.16f);
            var violet = C(0.30f, 0.22f, 0.46f);
            var redShadow = C(0.26f, 0.12f, 0.36f);
            var redInk = C(0.16f, 0.05f, 0.09f);
            switch (key)
            {
                case "dark steel": return Paint(shader, C(0.52f, 0.54f, 0.62f), C(0.24f, 0.26f, 0.34f), C(0.70f, 0.72f, 0.80f), violet, ink);
                case "mail": return Paint(shader, C(0.42f, 0.44f, 0.52f), C(0.20f, 0.21f, 0.28f), C(0.60f, 0.62f, 0.70f), violet, ink);
                case "tabard": return Paint(shader, C(0.80f, 0.20f, 0.24f), C(0.46f, 0.07f, 0.15f), C(0.96f, 0.62f, 0.30f), redShadow, redInk);
                case "shield": return Paint(shader, C(0.80f, 0.18f, 0.22f), C(0.44f, 0.05f, 0.12f), C(0.92f, 0.50f, 0.30f), redShadow, redInk);
                case "gold": return Paint(shader, C(0.98f, 0.82f, 0.36f), C(0.78f, 0.52f, 0.14f), C(1f, 0.95f, 0.72f), C(0.45f, 0.28f, 0.40f), C(0.22f, 0.12f, 0.05f));
                case "leather": return Paint(shader, C(0.58f, 0.38f, 0.22f), C(0.32f, 0.18f, 0.10f), C(0.72f, 0.52f, 0.30f), violet, C(0.14f, 0.08f, 0.04f));
                case "blade": return Paint(shader, C(0.94f, 0.96f, 1.00f), C(0.62f, 0.68f, 0.80f), C(1f, 1f, 1f), violet, ink);
                case "silver": return Paint(shader, C(0.92f, 0.93f, 0.97f), C(0.60f, 0.64f, 0.76f), C(1f, 1f, 1f), violet, ink);
                case "plume": return Paint(shader, C(0.94f, 0.22f, 0.22f), C(0.62f, 0.06f, 0.12f), C(1f, 0.6f, 0.4f), C(0.30f, 0.10f, 0.30f), C(0.18f, 0.04f, 0.06f));
                case "visor": return Paint(shader, C(0.14f, 0.14f, 0.20f), C(0.05f, 0.05f, 0.09f), C(0.25f, 0.25f, 0.35f), violet, ink);
                default: return Paint(shader, C(0.82f, 0.84f, 0.90f), C(0.46f, 0.50f, 0.62f), C(0.90f, 0.86f, 0.66f), violet, ink);   // steel
            }
        }

        /// <summary>The paints a knight's armour is made of: the runner's steel, or the castle gate guards' gold.</summary>
        public struct KnightPaint
        {
            /// <summary>plate = the armour; joints = cops, gauntlets and sabatons; trim = the stripe, hem and brow band.</summary>
            public Material plate, joints, tabard, trim, leather, plume, visor;
        }

        /// <summary>The knight's joints (the runner and the gate guards are the same figure).</summary>
        static Rig KnightRig(Transform root) => MakeRig(root, 0.95f, 0.1f, 0.6f, 0.31f, 0.46f, 0.32f, 0.3f, 0.12f, 0.08f, 0.42f);

        /// <summary>
        /// The castle gate guards' armoured figure (the knight runner wore it until 2026-11-24, when he became
        /// the Blender model): the tabard over a breastplate, the great helm with its plume, plate arms with
        /// pauldrons, cops and gauntlets, plate legs and sabatons (see <see cref="BuildGateGuard"/>).
        /// </summary>
        static void KnightArmour(Sculpt sk, Rig g, KnightPaint p)
        {
            Material steel = p.plate, darkSteel = p.joints, tabard = p.tabard, gold = p.trim, leather = p.leather, plume = p.plume, visorMat = p.visor;

            // Body: the tabard, from its skirt (whose sides ride with the thighs) up over the
            // breastplate to a steel collar and shoulders; a gold stripe and hem; a leather belt.
            var body = sk.Chain(new[] { At(g.hips, 0f, -0.3f, 0f), At(g.torso), At(g.torso, 0f, 0.56f, 0f) }, new[]
            {
                E(0f, 0.238f, 0.162f, tabard, 0f, 0f, 3f),
                E(0.4f, 0.23f, 0.156f, null, 0f, 0f, 3f),
                E(0.72f, 0.216f, 0.148f, null, 0f, 0f, 3f),
                E(1f, 0.21f, 0.145f, null, 0f, 0f, 3f),               // waist
                E(1.4f, 0.24f, 0.156f, null, 0f, 0.004f, 3f),         // chest
                E(1.7f, 0.262f, 0.15f, null, 0f, 0f, 3.2f),
                E(1.76f, 0.27f, 0.148f, steel, 0f, 0f, 3.2f),         // the steel collar
                E(1.84f, 0.288f, 0.14f, null, 0f, 0f, 3.4f),          // shoulders
                E(1.94f, 0.25f, 0.126f, null, 0f, 0f, 3f),
                E(2f, 0.13f, 0.115f, null, 0f, 0f, 2.4f),
            }, 22, Cap.Flat, Cap.Round, 0.08f, 0.035f, new Skirt(g.hipL, g.hipR, 0.68f, 0.42f, 1f), capLenB: 0.025f);
            sk.Panel(body, gold, 0.005f, new[] { Rw(0.06f, -5.5f, 5.5f), Rw(1.74f, -5f, 5f) });
            Band(sk, body, gold, 0f, 0.06f, 0.005f);
            Band(sk, body, leather, 0.9f, 1.03f, 0.009f);
            sk.Stud(body, gold, 0.965f, 0f, V(0.085f, 0.062f, 0.02f), 0.012f, 0.6f);

            // Neck and the great helm: visor slit, nose guard, breathing holes, a gold brow band, a tall plume.
            sk.Chain(new[] { At(g.torso, 0f, 0.53f, 0f), At(g.head), At(g.head, 0f, 0.1f, 0f) }, new[] { E(0f, 0.11f, 0.105f, darkSteel), E(2f, 0.1f, 0.1f) },
                12, Cap.None, Cap.None, 0.03f);
            sk.On(g.head);
            var helm = sk.Sweep(steel, new[] { V(0f, 0.045f, 0f), V(0f, 0.385f, 0f) }, new[]
            {
                E(0f, 0.166f, 0.176f, null, 0f, 0f, 2.6f), E(0.5f, 0.172f, 0.182f, null, 0f, 0f, 2.6f), E(0.8f, 0.164f, 0.172f, null, 0f, 0f, 2.6f), E(1f, 0.1f, 0.106f, null, 0f, 0f, 2.4f),
            }, 20, Cap.Flat, Cap.Round, 0.03f, true, default, Vector3.right, Vector3.forward, 0f, 0.05f);
            sk.Panel(helm, visorMat, 0.004f, new[] { Rw(0.41f, -64f, 64f), Rw(0.52f, -64f, 64f) });
            sk.Panel(helm, darkSteel, 0.009f, new[] { Rw(0.16f, -5f, 5f), Rw(0.66f, -5f, 5f) });                   // nose guard, proud of the slit
            Band(sk, helm, gold, 0.6f, 0.67f, 0.005f);
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                    sk.Stud(helm, visorMat, 0.2f + (k % 2) * 0.07f, s * (22f + k * 11f), V(0.02f, 0.02f, 0.008f), 0.002f);
            sk.Slab(plume, new[]
            {
                new Vector2(-0.13f, 0.365f), new Vector2(-0.14f, 0.5f), new Vector2(-0.06f, 0.61f), new Vector2(0.08f, 0.63f),
                new Vector2(0.21f, 0.55f), new Vector2(0.26f, 0.41f), new Vector2(0.22f, 0.3f), new Vector2(0.1f, 0.39f),
            }, 0.026f, Vector3.zero, Rot(0f, 90f, 0f), new Vector2(0.04f, 0.46f));

            foreach (bool left in new[] { true, false })
            {
                float s = left ? -1f : 1f;
                var shoulder = left ? g.shoulderL : g.shoulderR;
                // Arms: plate, an elbow cop, a gauntlet; a round pauldron over the shoulder.
                Arm(sk, shoulder, left ? g.elbowL : g.elbowR, left ? g.handL : g.handR, new[]
                {
                    K(0f, 0.07f, steel), K(0.2f, 0.08f), K(0.84f, 0.07f),
                    K(0.84f, 0.078f, darkSteel), K(1f, 0.084f), K(1.16f, 0.078f),
                    K(1.16f, 0.066f, steel), K(1.5f, 0.069f), K(1.78f, 0.062f),
                    K(1.78f, 0.073f, darkSteel), K(2f, 0.066f),
                }, darkSteel, 0.105f, 0.062f, 0.032f, true);
                sk.On(shoulder);
                sk.Ball(steel, V(s * 0.02f, 0.012f, 0f), V(0.275f, 0.215f, 0.295f), null, 1f, 16, 8, -25f, 90f);
                sk.Ball(darkSteel, V(s * 0.03f, -0.045f, 0f), V(0.25f, 0.13f, 0.27f), null, 1f, 14, 6);
                // Legs: plate, a knee cop, sabatons.
                var knee = left ? g.kneeL : g.kneeR;
                sk.Chain(new[] { At(left ? g.hipL : g.hipR), At(knee), At(knee, 0f, -0.38f, 0f) }, new[]
                {
                    K(0f, 0.096f, steel), K(0.3f, 0.093f), K(0.88f, 0.076f),
                    K(0.88f, 0.084f, darkSteel), K(1f, 0.09f), K(1.12f, 0.084f),
                    K(1.12f, 0.071f, steel), K(1.4f, 0.077f), K(1.88f, 0.06f), K(2f, 0.058f),
                }, 12, Cap.Round, Cap.None, 0.055f);
                sk.On(knee);
                Shoe(sk, darkSteel, darkSteel, V(0f, -0.45f, -0.1f), 0.3f, 0.13f, 0.1f, 0.55f, 0.016f, 0f);
            }
        }

        /// <summary>
        /// The knight's cape: red, lined darker, hung from under the scarf and down his back to below the knee with a
        /// ragged hem. Real cloth (CapeCloth, simulated): it hangs down his back, streams out behind as he runs, swings
        /// out round corners and settles when he stops, kept off his body, skirt, legs, arms and pauldrons. Its shape is
        /// the study's (Tools/Blender/knight_study.py, CAPE).
        /// </summary>
        static void KnightCape(Transform cape, Rig g, Shader shader)
        {
            // (The cloth's own paint: no outline drawn where it turns edge-on, which a rippling sheet does all over; its edges are inked.)
            var capeOut = Paint(shader, C(0.80f, 0.20f, 0.24f), C(0.46f, 0.07f, 0.15f), C(0.96f, 0.62f, 0.30f), C(0.26f, 0.12f, 0.36f), C(0.16f, 0.05f, 0.09f));
            var capeIn = Paint(shader, C(0.52f, 0.10f, 0.20f), C(0.28f, 0.04f, 0.12f), C(0.78f, 0.36f, 0.28f), C(0.22f, 0.10f, 0.30f), C(0.14f, 0.04f, 0.08f));
            capeOut.SetFloat("_RimInk", 0f);
            capeIn.SetFloat("_RimInk", 0f);
            var cloth = new GameObject("CapeCloth");
            cloth.transform.SetParent(cape, false);
            cloth.AddComponent<MeshFilter>();
            cloth.AddComponent<MeshRenderer>().sharedMaterials = new[] { capeOut, capeIn };
            var sheet = cloth.AddComponent<CapeCloth>();
            sheet.length = 1.28f;
            sheet.wrap = 50f;                                   // across his back and a little round the sides
            sheet.topHalfWidth = 0.20f; sheet.hemHalfWidth = 0.62f;
            sheet.topDepth = 0.15f; sheet.hemDepth = 0.30f;
            sheet.bodyCentre = 0.13f;
            sheet.columns = 28; sheet.rows = 18;
            sheet.folds = 9f; sheet.foldDepth = 0.022f;
            sheet.dags = 7; sheet.dagDepth = 0.075f;           // the hem cut into points
            sheet.simulate = true;
            // (what it can't pass through: his body, the skirt, thighs, shins, upper arms and pauldrons)
            var body = new List<CapeCloth.Capsule>
            {
                new CapeCloth.Capsule(g.torso, V(0f, -0.05f, 0f), g.torso, V(0f, 0.42f, 0f), 0.15f),
                new CapeCloth.Capsule(g.hips, V(0f, -0.40f, 0f), g.hips, V(0f, 0.02f, 0f), 0.21f),
            };
            foreach (bool left in new[] { true, false })
            {
                Transform hip = left ? g.hipL : g.hipR, knee = left ? g.kneeL : g.kneeR;
                Transform shoulder = left ? g.shoulderL : g.shoulderR, elbow = left ? g.elbowL : g.elbowR;
                body.Add(new CapeCloth.Capsule(hip, Vector3.zero, knee, Vector3.zero, 0.11f));
                body.Add(new CapeCloth.Capsule(hip, V(0f, -0.05f, -0.07f), hip, V(0f, -0.38f, -0.10f), 0.16f));   // (that half of the skirt, which rides the thigh)
                body.Add(new CapeCloth.Capsule(knee, Vector3.zero, knee, V(0f, -0.40f, -0.02f), 0.08f));
                body.Add(new CapeCloth.Capsule(shoulder, Vector3.zero, elbow, Vector3.zero, 0.09f));
                body.Add(new CapeCloth.Capsule(shoulder, V(0f, 0.03f, 0f), shoulder, V(0f, 0.03f, 0f), 0.15f));
            }
            sheet.colliders = body.ToArray();
            sheet.Build();
        }

        // ---------------- Castle gate guard ----------------

        // The guard's stance (degrees): the halberd arm reaches forward and a little out, bent at the elbow so the
        // fist closes round the upright haft at chest height; the other arm hangs easy; feet a little apart.
        static float s_guardArmForward = 38f, s_guardArmOut = 13f, s_guardElbow = 72f;
        static float s_guardFreeArmOut = 7f, s_guardFreeElbow = 16f, s_guardFeetApart = 3.5f;

        /// <summary>
        /// A castle gate guard: the knight runner's old armour (in whatever paints are given: gold),
        /// standing to attention with a halberd grounded beside him and a cape down his back. The
        /// halberd is in his right hand, or his left when mirrored, so a pair can flank a door with
        /// their halberds on the outside. Made to be frozen into scenery (he has no animator): see
        /// MazeGeometry's castle gates.
        /// </summary>
        public static void BuildGateGuard(Transform root, KnightPaint p, Material haft, Material iron, Material steel, bool mirrored)
        {
            var g = KnightRig(root);
            var cape = Joint("Cape", g.torso, V(0f, 0.56f, -0.175f));
            var halberd = Joint("Halberd", root, Vector3.zero);
            var sk = Sculpt.Begin(root, "CastleGuard");
            KnightArmour(sk, g, p);

            // The cape: hung from a clasp bar across the shoulders, falling to mid-calf in soft folds that deepen toward the hem.
            sk.On(cape);
            sk.Box(p.trim, V(0f, -0.015f, 0.012f), V(0.4f, 0.06f, 0.05f), 0.012f, null, 2);
            sk.Grid(p.tabard, 10, 12, (s, t) =>
            {
                float x = (s - 0.5f) * Mathf.Lerp(0.37f, 0.56f, t);
                float fold = Mathf.Sin(s * Mathf.PI * 4f) * 0.022f * t;
                float wrap = (2f * s - 1f) * (2f * s - 1f) * 0.05f;          // the edges come forward round the shoulders a little
                return V(x, -1.05f * t, -(0.015f + 0.11f * t) + fold + wrap * (1f - 0.5f * t));
            }, false, true);

            sk.On(halberd);
            Halberd(sk, haft, iron, steel);
            sk.Finish("CastleGuard", true);

            // His stance.
            float side = mirrored ? -1f : 1f;
            var holdShoulder = mirrored ? g.shoulderL : g.shoulderR; var holdElbow = mirrored ? g.elbowL : g.elbowR; var holdHand = mirrored ? g.handL : g.handR;
            var freeShoulder = mirrored ? g.shoulderR : g.shoulderL; var freeElbow = mirrored ? g.elbowR : g.elbowL;
            holdShoulder.localRotation = Rot(-s_guardArmForward, 0f, side * s_guardArmOut);
            holdElbow.localRotation = Rot(-s_guardElbow, 0f, 0f);
            freeShoulder.localRotation = Rot(3f, 0f, -side * s_guardFreeArmOut);
            freeElbow.localRotation = Rot(-s_guardFreeElbow, 0f, 0f);
            g.hipL.localRotation = Rot(0f, 0f, -s_guardFeetApart);
            g.hipR.localRotation = Rot(0f, 0f, s_guardFeetApart);
            // The halberd stands upright through his fist, its butt on the ground, the axe blade turned outward.
            var grip = root.InverseTransformPoint(holdHand.TransformPoint(V(0f, -0.055f, 0f)));
            halberd.localPosition = V(grip.x, 0f, grip.z);
            halberd.localRotation = Rot(0f, side * 90f, 0f);
        }

        /// <summary>
        /// A halberd on the current joint, standing along +Y from its butt at the origin (about
        /// 2.6 m to the tip of the spike), the axe blade toward +Z: an ash haft with an iron shoe,
        /// langets riveted down from the head, a socket with collars, a broad axe blade with a curved
        /// edge, a down-curved beak behind it and a long four-sided spike on top.
        /// </summary>
        static void Halberd(Sculpt sk, Material haft, Material iron, Material steel)
        {
            // The haft, a touch stouter toward the head, and the iron shoe on its butt.
            sk.Sweep(haft, new[] { V(0f, 0.1f, 0f), V(0f, 1.9f, 0f) }, new[] { K(0f, 0.02f), K(1f, 0.0215f) }, 8, Cap.Flat, Cap.Flat, 0.5f, false);
            sk.Sweep(iron, new[] { V(0f, 0f, 0f), V(0f, 0.13f, 0f) }, new[] { K(0f, 0.007f), K(0.45f, 0.021f), K(1f, 0.0225f) }, 8, Cap.Round, Cap.Flat, 0.04f, false);
            // Langets: two iron straps down the haft from the head, each riveted.
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Box(iron, V(s * 0.0225f, 1.7f, 0f), V(0.006f, 0.44f, 0.018f), 0.002f, null, 1);
                for (int k = 0; k < 3; k++) sk.Ball(iron, V(s * 0.0265f, 1.55f + k * 0.14f, 0f), V(0.011f, 0.013f, 0.013f), null, 1f, 6, 4);
            }
            // The socket, with a collar at each end.
            sk.Sweep(steel, new[] { V(0f, 1.88f, 0f), V(0f, 2.1f, 0f) }, new[]
            {
                K(0f, 0.024f), K(0.08f, 0.031f), K(0.18f, 0.031f), K(0.24f, 0.024f), K(0.78f, 0.022f), K(0.84f, 0.029f), K(0.94f, 0.029f), K(1f, 0.02f),
            }, 10, Cap.Flat, Cap.Flat, 0.012f, true);
            // The spike: long and four-sided.
            sk.Sweep(steel, new[] { V(0f, 2.08f, 0f), V(0f, 2.6f, 0f) }, new[]
            {
                E(0f, 0.017f, 0.017f, null, 0f, 0f, 1f), E(0.14f, 0.024f, 0.024f, null, 0f, 0f, 1f), E(1f, 0.002f, 0.002f, null, 0f, 0f, 1f),
            }, 4, Cap.Flat, Cap.Round, 0.08f, false);
            // The axe blade (its curved edge 44 cm long) and the beak behind it: flat steel, each cut to its outline.
            // (Each outline is across the haft (x) and up (y); the plate is turned so x runs along the joint's Z.)
            var turn = Rot(0f, -90f, 0f);
            sk.Slab(steel, new[]
            {
                new Vector2(0.016f, 1.93f), new Vector2(0.016f, 2.07f), new Vector2(0.07f, 2.1f), new Vector2(0.14f, 2.16f), new Vector2(0.2f, 2.23f),
                new Vector2(0.234f, 2.13f), new Vector2(0.246f, 2.01f), new Vector2(0.232f, 1.89f), new Vector2(0.19f, 1.79f), new Vector2(0.13f, 1.87f), new Vector2(0.07f, 1.91f),
            }, 0.005f, Vector3.zero, turn, new Vector2(0.14f, 2.01f));
            sk.Slab(steel, new[]
            {
                new Vector2(-0.016f, 2.07f), new Vector2(-0.016f, 1.95f), new Vector2(-0.08f, 1.955f), new Vector2(-0.16f, 1.885f),
                new Vector2(-0.215f, 1.82f), new Vector2(-0.15f, 1.975f), new Vector2(-0.08f, 2.04f),
            }, 0.005f, Vector3.zero, turn, new Vector2(-0.1f, 1.965f));
        }

        // ---------------- Astronaut (Space Station theme) ----------------

        /// <summary>
        /// An astronaut in a white EVA suit: a round helmet with a big dark visor bulging from its
        /// frame, a cover band over the top, ear modules and two lamps; rounded shoulders the arms
        /// hang from; a life-support pack on his back (a lower unit, a labelled panel, an antenna)
        /// with straps over the shoulders and hoses round to a chest control unit of lights,
        /// knobs, switches and a little screen; a harness (a belt, two straps down to a loop round
        /// each thigh, a tether reel); orange mission stripes, arm patches, ribbed elbows and
        /// knees, stitched bands, metal wrist rings, dark gloves with fingers, a wrist display,
        /// knee pads, thigh pockets, shin straps and shaped moon boots.
        /// <see cref="AstronautAnimator"/> gives him a slow-motion moon bounce.
        /// (Designed first as a study in Blender from a reference sheet, then rebuilt here on the runner's own joints.)
        /// </summary>
        static void BuildAstronaut(Transform root, Shader lit)
        {
            var suit = Lit(lit, new Color(0.93f, 0.93f, 0.95f), 0.35f);
            var suit2 = Lit(lit, new Color(0.8f, 0.81f, 0.84f), 0.38f);      // pack panels, pockets, the chest unit: a shade off the suit's white
            var joint = Lit(lit, new Color(0.55f, 0.57f, 0.61f), 0.4f);
            var metal = Lit(lit, new Color(0.66f, 0.68f, 0.72f), 0.78f);
            metal.SetFloat("_Metallic", 0.85f);
            var strap = Lit(lit, new Color(0.11f, 0.12f, 0.14f), 0.3f);
            var glove = Lit(lit, new Color(0.18f, 0.19f, 0.22f), 0.35f);
            var sole = Lit(lit, new Color(0.3f, 0.31f, 0.34f), 0.3f);
            var stripe = Lit(lit, new Color(0.95f, 0.45f, 0.10f), 0.4f);
            var blue = Lit(lit, new Color(0.15f, 0.30f, 0.70f), 0.5f);
            var yellow = Lit(lit, new Color(0.95f, 0.75f, 0.12f), 0.45f);
            var visor = Lit(lit, new Color(0.02f, 0.022f, 0.03f), 0.96f);    // a dark mirror: it shows the sky as glints, not as colour
            var panel = Lit(lit, new Color(0.14f, 0.15f, 0.18f), 0.6f);
            var red = Lit(lit, new Color(1f, 0.15f, 0.12f), 0.6f, emission: new Color(1f, 0.15f, 0.1f) * 2f);
            var green = Lit(lit, new Color(0.2f, 1f, 0.35f), 0.6f, emission: new Color(0.2f, 1f, 0.35f) * 2f);
            var cyan = Lit(lit, new Color(0.3f, 0.85f, 1f), 0.6f, emission: new Color(0.3f, 0.85f, 1f) * 2f);
            var lamp = Lit(lit, new Color(1f, 0.97f, 0.9f), 0.6f, emission: new Color(1f, 0.95f, 0.85f) * 1.2f);

            // Everything hangs from "Rig", which the animator lifts for each bounce. (Hips 0.95 up; the legs turn at 0.9 and
            // bend at 0.52; shoulders 0.32 out at 1.55; the helmet's centre at 1.875: 2.09 m to its top.)
            var rig = Joint("Rig", root, Vector3.zero);
            var g = MakeRig(rig, 0.95f, 0.1f, 0.6f, 0.32f, 0.5f, 0.3f, 0.33f, 0.125f, 0.05f, 0.38f);
            var sk = Sculpt.Begin(root, "Astronaut");

            // Body: the seat (which strides with the legs), the waist, and the hard upper torso, broad and deep at the chest.
            var body = sk.Chain(new[] { At(g.hips, 0f, -0.2f, 0f), At(g.torso), At(g.torso, 0f, 0.56f, 0f) }, new[]
            {
                E(0f, 0.25f, 0.168f, suit, 0f, 0f, 2.3f),
                E(0.3f, 0.256f, 0.172f, null, 0f, 0f, 2.4f),
                E(0.67f, 0.255f, 0.172f, null, 0f, 0f, 2.4f),
                E(0.93f, 0.25f, 0.172f, null, 0f, 0f, 2.4f),
                E(1.09f, 0.244f, 0.17f, null, 0f, 0f, 2.4f),
                E(1.27f, 0.262f, 0.185f, null, 0f, 0f, 2.5f),
                E(1.5f, 0.285f, 0.2f, null, 0f, 0.004f, 2.7f),
                E(1.75f, 0.29f, 0.198f, null, 0f, 0f, 2.8f),
                E(1.9f, 0.272f, 0.186f, null, 0f, 0f, 2.7f),
                E(1.97f, 0.22f, 0.165f, null, 0f, 0f, 2.4f),
                E(2f, 0.165f, 0.145f, null, 0f, 0f, 2.3f),
            }, 24, Cap.Round, Cap.Round, 0.08f, 0.035f, Seat(g, 0.72f, 0.4f), capLenA: 0.06f, capLenB: 0.02f);
            Band(sk, body, joint, 1.045f, 1.134f, 0.012f);                                                         // the belt
            Patch(sk, body, blue, 1.8f, 14f, 17f, 0.09f, 0.003f);                                                  // the mission patch on the chest
            // The harness: a strap each side from under the chest unit, down over the belt, to the top of the thigh.
            foreach (float s in new[] { -1f, 1f })
                sk.Panel(body, strap, 0.009f, new[]
                {
                    Rw(1.335f, s * 9.5f, s * 18.5f), Rw(1.09f, s * 15f, s * 24f), Rw(0.67f, s * 23.5f, s * 32.5f), Rw(0.43f, s * 29f, s * 38.5f), Rw(0.3f, s * 34f, s * 44f), Rw(0.2f, s * 37f, s * 47f),
                });

            sk.On(g.torso);
            // The chest control unit: status lights, a little screen, three knobs, a row of switches, a label strip.
            sk.Box(suit2, V(0f, 0.28f, 0.235f), V(0.31f, 0.2f, 0.1f), 0.018f, null, 2);
            sk.Box(panel, V(0f, 0.28f, 0.286f), V(0.275f, 0.165f, 0.012f), 0.006f, null, 1);
            sk.Box(red, V(0.095f, 0.335f, 0.294f), V(0.03f, 0.03f, 0.012f), 0.006f, null, 1);
            sk.Box(green, V(0.05f, 0.335f, 0.294f), V(0.03f, 0.03f, 0.012f), 0.006f, null, 1);
            sk.Box(cyan, V(0.005f, 0.335f, 0.294f), V(0.03f, 0.03f, 0.012f), 0.006f, null, 1);
            sk.Box(blue, V(-0.075f, 0.33f, 0.294f), V(0.085f, 0.05f, 0.01f), 0.004f, null, 1);
            sk.Box(cyan, V(-0.075f, 0.335f, 0.3f), V(0.065f, 0.012f, 0.006f), 0.002f, null, 1);
            sk.Cyl(stripe, V(0.095f, 0.275f, 0.29f), V(0.095f, 0.275f, 0.314f), 0.02f, 0.017f, 10);
            sk.Cyl(yellow, V(0.045f, 0.275f, 0.29f), V(0.045f, 0.275f, 0.314f), 0.016f, 0.0136f, 10);
            sk.Cyl(joint, V(-0.005f, 0.275f, 0.29f), V(-0.005f, 0.275f, 0.314f), 0.02f, 0.017f, 10);
            for (int i = 0; i < 4; i++)
                sk.Box(metal, V(-0.04f - i * 0.026f, 0.27f, 0.3f), V(0.012f, 0.03f, 0.022f), 0.003f, Rot(i % 2 == 0 ? 25f : -25f, 0f, 0f), 1);
            sk.Box(stripe, V(0f, 0.222f, 0.294f), V(0.24f, 0.02f, 0.008f), 0.003f, null, 1);
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Cyl(metal, V(s * 0.15f, 0.25f, 0.24f), V(s * 0.19f, 0.25f, 0.24f), 0.028f, 0.024f, 10, 0.004f);  // where a hose comes in
                // A hose from the pack round to the chest unit, and its collar on the pack.
                sk.Sweep(joint, Sculpt.Curve(5, V(s * 0.2f, 0.12f, -0.2f), V(s * 0.275f, 0.14f, -0.11f), V(s * 0.292f, 0.175f, 0.03f), V(s * 0.255f, 0.218f, 0.165f), V(s * 0.165f, 0.25f, 0.245f)),
                    new[] { K(0f, 0.018f), K(1f, 0.018f) }, 8, Cap.Round, Cap.Round, 0.03f);
                sk.Cyl(metal, V(s * 0.2f, 0.12f, -0.2f), V(s * 0.235f, 0.125f, -0.165f), 0.026f, 0.026f, 10);
                // A strap over the shoulder, chest to pack.
                sk.Sweep(joint, Sculpt.Curve(4, V(s * 0.165f, 0.37f, 0.19f), V(s * 0.165f, 0.45f, 0.19f), V(s * 0.165f, 0.525f, 0.172f), V(s * 0.165f, 0.585f, 0.105f),
                        V(s * 0.165f, 0.609f, 0f), V(s * 0.165f, 0.588f, -0.1f), V(s * 0.165f, 0.545f, -0.19f)),
                    new[] { E(0f, 0.0275f, 0.008f, null, 0f, 0f, 4f), E(1f, 0.0275f, 0.008f, null, 0f, 0f, 4f) }, 8, Cap.Flat, Cap.Flat, 0.04f, true, default, Vector3.right);
                // The swell of the shoulder toward the neck (the shoulder itself turns with the arm: see below).
                sk.Ball(suit, V(s * 0.225f, 0.525f, 0f), V(0.24f, 0.17f, 0.236f), null, 1f, 14, 8);
                sk.Box(metal, V(s * 0.118f, -0.03f, torsoFront(0.118f, 1.02f) + 0.008f), V(0.045f, 0.03f, 0.014f), 0.004f, null, 1);   // a buckle on each harness strap
            }
            sk.Box(metal, V(0f, 0.05f, 0.196f), V(0.075f, 0.05f, 0.02f), 0.006f, null, 1);                         // the belt's buckle
            sk.Cyl(stripe, V(0.2f, 0.05f, 0.144f), V(0.2f, 0.05f, 0.178f), 0.042f, 0.042f, 14, 0.004f);            // the tether reel on the belt
            sk.Torus(metal, V(0.2f, -0.005f, 0.184f), 0.024f, 0.006f, Rot(0f, 0f, 90f), 14, 5);                    // ...and its hook
            // The life-support pack: its lower unit, the labelled panel on its back, a vent, side rails, the antenna.
            sk.Box(suit, V(0f, 0.31f, -0.292f), V(0.5f, 0.66f, 0.21f), 0.04f, null, 3);
            sk.Box(suit2, V(0f, -0.095f, -0.262f), V(0.43f, 0.17f, 0.25f), 0.03f, null, 2);
            sk.Box(joint, V(0f, 0.35f, -0.4f), V(0.36f, 0.42f, 0.016f), 0.008f, null, 1);
            sk.Box(panel, V(0f, 0.35f, -0.409f), V(0.3f, 0.36f, 0.012f), 0.006f, null, 1);
            sk.Box(suit2, V(0.075f, 0.45f, -0.417f), V(0.11f, 0.09f, 0.008f), 0.003f, null, 1);
            sk.Box(cyan, V(-0.07f, 0.46f, -0.417f), V(0.1f, 0.07f, 0.008f), 0.003f, null, 1);
            sk.Box(stripe, V(-0.07f, 0.38f, -0.417f), V(0.1f, 0.05f, 0.008f), 0.003f, null, 1);
            sk.Box(suit2, V(0.075f, 0.31f, -0.417f), V(0.11f, 0.14f, 0.008f), 0.003f, null, 1);
            sk.Box(suit2, V(-0.07f, 0.28f, -0.417f), V(0.1f, 0.1f, 0.008f), 0.003f, null, 1);
            sk.Box(yellow, V(0f, 0.205f, -0.417f), V(0.25f, 0.035f, 0.008f), 0.003f, null, 1);
            sk.Box(joint, V(0f, 0.645f, -0.292f), V(0.3f, 0.02f, 0.12f), 0.006f, null, 1);
            foreach (float s in new[] { -1f, 1f })
                sk.Box(joint, V(s * 0.255f, 0.33f, -0.292f), V(0.02f, 0.5f, 0.15f), 0.006f, null, 1);
            sk.Cyl(joint, V(-0.16f, 0.64f, -0.292f), V(-0.16f, 0.69f, -0.292f), 0.035f, 0.03f, 10, 0.006f);        // antenna mount
            sk.Cyl(metal, V(-0.16f, 0.69f, -0.292f), V(-0.16f, 0.92f, -0.292f), 0.007f, 0.005f, 6);
            sk.Ball(red, V(-0.16f, 0.925f, -0.292f), Vector3.one * 0.04f, null, 1f, 8, 6);
            sk.Cyl(metal, V(0f, 0.572f, 0f), V(0f, 0.65f, 0f), 0.182f, 0.17f, 20, 0.012f);                         // neck ring

            // Head: the helmet's shell, the dark visor bulging from its frame (it looks a little down), the cover band over
            // the top, an ear module each side, and a lamp above each.
            sk.On(g.head);
            var helmet = V(0f, 0.225f, 0f);
            var look = V(0f, -0.1564f, 0.9877f);
            sk.Ball(suit, helmet, Vector3.one * 0.43f, null, 1f, 22, 14);
            sk.Ball(visor, helmet + look * 0.075f, Vector3.one * 0.37f, null, 1f, 22, 14);
            sk.Torus(suit2, helmet + look * 0.1175f, 0.181f, 0.013f, Quaternion.FromToRotation(Vector3.up, look), 28, 7);
            sk.Sweep(suit2, Sculpt.Curve(4, helmet + V(0f, 0.193f, 0.103f), helmet + V(0f, 0.218f, 0.019f), helmet + V(0f, 0.209f, -0.064f), helmet + V(0f, 0.168f, -0.141f), helmet + V(0f, 0.103f, -0.193f)),
                new[] { E(0f, 0.085f, 0.012f, null, 0f, 0f, 3f), E(1f, 0.085f, 0.012f, null, 0f, 0f, 3f) },
                10, Cap.Round, Cap.Round, 0.03f, true, default, Vector3.right, Vector3.up);
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Cyl(joint, helmet + V(s * 0.185f, 0.01f, 0f), helmet + V(s * 0.25f, 0.01f, 0f), 0.066f, 0.058f, 14, 0.008f);
                sk.Cyl(panel, helmet + V(s * 0.25f, 0.01f, 0f), helmet + V(s * 0.257f, 0.01f, 0f), 0.04f, 0.036f, 12);
                var at = helmet + V(s * 0.2f, 0.125f, 0.02f);
                var aim = V(s * 0.16f, -0.08f, 1f).normalized;
                sk.Cyl(joint, at, at + aim * 0.1f, 0.026f, 0.031f, 12);
                sk.Cyl(lamp, at + aim * 0.1f, at + aim * 0.106f, 0.023f, 0.021f, 12);
                sk.Box(joint, at + V(s * -0.012f, -0.03f, -0.02f), V(0.03f, 0.05f, 0.06f), 0.008f, null, 1);
            }

            foreach (bool left in new[] { true, false })
            {
                float s = left ? -1f : 1f;
                // Arms. The shoulder: a rounded mass over the joint that runs into the top of the torso and caps the arm
                // (it turns with the arm). Then the bearing ring, a patch, the orange stripe, a ribbed elbow, stitched bands,
                // a metal wrist ring and a dark glove.
                var shoulder = left ? g.shoulderL : g.shoulderR; var elbow = left ? g.elbowL : g.elbowR; var hand = left ? g.handL : g.handR;
                sk.On(shoulder);
                sk.Ball(suit, V(s * 0.004f, -0.012f, 0f), V(0.264f, 0.256f, 0.256f), null, 1f, 18, 12);
                var arm = Arm(sk, shoulder, elbow, hand, new[]
                {
                    K(0f, 0.09f, suit), K(0.3f, 0.1f), K(0.335f, 0.1f),
                    K(0.335f, 0.108f, joint), K(0.42f, 0.108f),
                    K(0.42f, 0.097f, suit), K(0.83f, 0.09f),
                    K(0.86f, 0.08f, joint), K(0.907f, 0.091f), K(0.954f, 0.08f), K(1.001f, 0.091f), K(1.048f, 0.08f), K(1.095f, 0.091f), K(1.142f, 0.08f), K(1.18f, 0.08f),
                    K(1.18f, 0.087f, suit), K(1.36f, 0.085f),
                    K(1.36f, 0.0865f, joint), K(1.372f, 0.0865f), K(1.372f, 0.0848f, suit), K(1.5f, 0.083f),
                    K(1.5f, 0.0845f, joint), K(1.512f, 0.0845f), K(1.512f, 0.0828f, suit), K(1.64f, 0.0805f),
                    K(1.64f, 0.082f, joint), K(1.652f, 0.082f), K(1.652f, 0.0803f, suit), K(1.8f, 0.077f),
                    K(1.8f, 0.086f, metal), K(1.9f, 0.086f),
                    K(1.9f, 0.075f, glove), K(2f, 0.072f),
                }, glove, 0.1f, 0.056f, 0.026f, false, 14);
                Band(sk, arm, stripe, 0.66f, 0.76f, 0.004f);
                if (left)
                {
                    // A mission flash on the left arm: stripes and a field (no nation's flag).
                    Patch(sk, arm, suit2, 0.54f, -90f, 64f, 0.235f, 0.003f);
                    for (int k = 0; k < 3; k++) Patch(sk, arm, stripe, 0.47f + k * 0.07f, -90f, 60f, 0.038f, 0.0045f);
                    Patch(sk, arm, blue, 0.485f, -70f, 24f, 0.11f, 0.006f);
                    // A wrist display on the left forearm.
                    sk.On(elbow);
                    sk.Box(panel, V(0f, -0.2f, 0.087f), V(0.07f, 0.085f, 0.014f), 0.006f, null, 1);
                    sk.Box(cyan, V(0f, -0.194f, 0.096f), V(0.05f, 0.05f, 0.006f), 0.003f, null, 1);
                }
                else
                {
                    // A round emblem on the right arm.
                    sk.Stud(arm, blue, 0.54f, 90f, V(0.072f, 0.072f, 0.012f));
                    sk.Stud(arm, yellow, 0.54f, 90f, V(0.048f, 0.048f, 0.016f));
                    sk.Stud(arm, suit, 0.54f, 90f, V(0.026f, 0.026f, 0.02f));
                }
                // Fingers, a little curled toward the body.
                sk.On(hand);
                for (int f = 0; f < 4; f++)
                {
                    float z = -0.04f + f * 0.0265f, len = f == 1 || f == 2 ? 0.07f : 0.058f;
                    sk.Sweep(glove, new[] { V(0f, -0.075f, z), V(s * -0.004f, -0.105f, z), V(s * -0.022f, -0.105f - len, z) },
                        new[] { K(0f, 0.0165f), K(0.5f, 0.0165f), K(1f, 0.012f) }, 6, Cap.Round, Cap.Round, 0.03f);
                }

                // Legs: stitched bands, the harness's loop round the thigh, a ribbed knee, a shin strap, a boot cuff.
                var hip = left ? g.hipL : g.hipR; var knee = left ? g.kneeL : g.kneeR;
                var leg = sk.Chain(new[] { At(hip), At(knee), At(knee, 0f, -0.36f, 0f) }, new[]
                {
                    K(0f, 0.118f, suit), K(0.12f, 0.128f), K(0.3f, 0.127f), K(0.4f, 0.123f),
                    K(0.4f, 0.1245f, joint), K(0.412f, 0.1245f), K(0.412f, 0.1227f, suit), K(0.5f, 0.119f),
                    K(0.5f, 0.1205f, joint), K(0.512f, 0.1205f), K(0.512f, 0.1185f, suit), K(0.66f, 0.113f),
                    K(0.66f, 0.1145f, joint), K(0.672f, 0.1145f), K(0.672f, 0.1125f, suit), K(0.8f, 0.108f),
                    K(0.85f, 0.099f, joint), K(0.9f, 0.109f), K(0.95f, 0.099f), K(1f, 0.113f), K(1.05f, 0.099f), K(1.1f, 0.109f), K(1.15f, 0.099f), K(1.18f, 0.099f),
                    K(1.18f, 0.106f, suit), K(1.42f, 0.103f),
                    K(1.42f, 0.1045f, joint), K(1.432f, 0.1045f), K(1.432f, 0.1025f, suit), K(1.56f, 0.1005f),
                    K(1.56f, 0.102f, joint), K(1.572f, 0.102f), K(1.572f, 0.1002f, suit), K(1.76f, 0.097f),
                    K(1.76f, 0.106f, joint), K(1.86f, 0.106f),
                    K(1.86f, 0.099f, suit), K(2f, 0.099f),
                }, 16, Cap.Round, Cap.None, 0.06f);
                Band(sk, leg, strap, 0.24f, 0.33f, 0.008f);
                Band(sk, leg, strap, 1.265f, 1.34f, 0.006f);
                // A pocket on the outside of the thigh: its flap and stud.
                sk.On(hip);
                sk.Box(suit2, V(s * 0.124f, -0.22f, 0f), V(0.03f, 0.15f, 0.13f), 0.01f, null, 1);
                sk.Box(suit, V(s * 0.126f, -0.162f, 0f), V(0.034f, 0.045f, 0.136f), 0.008f, null, 1);
                sk.Cyl(metal, V(s * 0.14f, -0.175f, 0f), V(s * 0.148f, -0.175f, 0f), 0.011f, 0.009f, 8);
                // The knee pad: a round cap in a grey rim, a boss in its middle.
                sk.On(knee);
                sk.Ball(suit, V(0f, 0.005f, 0.108f), V(0.148f, 0.156f, 0.06f), null, 1f, 14, 8);
                sk.Torus(joint, V(0f, 0.005f, 0.102f), 0.07f, 0.009f, Rot(90f, 0f, 0f), 20, 6);
                sk.Cyl(joint, V(0f, 0.005f, 0.132f), V(0f, 0.005f, 0.142f), 0.03f, 0.026f, 12);
                // The moon boot: a tall rounded upper on a thick sole, a strap over the instep with its clasp, a toe bumper,
                // a heel counter.
                var boot = Shoe(sk, suit, sole, V(0f, -0.52f, -0.135f), 0.4f, 0.212f, 0.2f, 0.62f, 0.05f, 0f);
                Band(sk, boot, joint, 0.36f, 0.47f, 0.007f);
                sk.Box(metal, V(0f, -0.52f + 0.216f, 0.02f), V(0.05f, 0.014f, 0.045f), 0.004f, null, 1);
                sk.Ball(sole, V(0f, -0.52f + 0.062f, 0.215f), V(0.2f, 0.07f, 0.12f), null, 0.75f, 10, 6);
                sk.Box(joint, V(0f, -0.52f + 0.1f, -0.118f), V(0.17f, 0.1f, 0.05f), 0.02f, null, 2);
            }
            sk.Finish();

            var anim = root.gameObject.AddComponent<AstronautAnimator>();
            anim.rig = rig; anim.hips = g.hips; anim.torso = g.torso; anim.head = g.head;
            anim.shoulderL = g.shoulderL; anim.shoulderR = g.shoulderR; anim.elbowL = g.elbowL; anim.elbowR = g.elbowR;
            anim.hipL = g.hipL; anim.hipR = g.hipR; anim.kneeL = g.kneeL; anim.kneeR = g.kneeR;
            anim.Pose(0f, 0f, 0f);

            // How far forward the torso's surface is at x, at a height (from the body's cross-sections above): for laying
            // a buckle on it. (Local to the torso joint: z forward.)
            float torsoFront(float x, float y)
            {
                float rx = Mathf.Lerp(0.25f, 0.244f, Mathf.InverseLerp(0.95f, 1.1f, y)), rz = 0.172f, n = 2.4f;
                return rz * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x) / rx, n)), 1f / n);
            }
        }

        // ---------------- Alien (Other Worldly theme) ----------------

        /// <summary>
        /// The classic grey alien, modelled in Blender (Tools/Blender/alien_study.py; Resources/Runners/Alien.bytes and
        /// AlienSkin.png from alien_export.py) to the owner's reference: a big head shaped like an upside-down egg, tapering
        /// to a small pointed chin; huge glossy black almond eyes tilted up at the outer corners and wrapping round the
        /// head, with white glints, under a heavy brow that comes down toward the middle; two frown lines, a small nose, a
        /// small downturned mouth; a thin neck with two tendons; narrow sloping shoulders, a lean chest, a slim waist; long
        /// thin arms with knobbly elbows; long hands with three long fingers and a thumb; long thin legs with knobbly knees;
        /// big flat feet fanning out into four broad toes. All his skin is one surface (the hands grow out of the wrists,
        /// the toes out of the feet), pale, stippled grey-green.
        ///
        /// On a rig with the reference's proportions at the game's height (the head and shoulders higher than the old
        /// alien's, the torso longer); the model is made in the pose <see cref="AlienAnimator"/> builds him in
        /// (Pose(0, 0, 0)), already weighted to these joints, and is bound to them as they stand.
        /// </summary>
        static void BuildAlien(Transform root, Shader lit)
        {
            var g = MakeRig(root, 0.80f, 0.04f, 0.54f, 0.145f, 0.405f, 0.32f, 0.21f, 0.07f, 0.04f, 0.394f);
            var rig = root.gameObject.AddComponent<AlienAnimator>();
            rig.hips = g.hips; rig.torso = g.torso; rig.head = g.head;
            rig.shoulderL = g.shoulderL; rig.shoulderR = g.shoulderR;
            rig.elbowL = g.elbowL; rig.elbowR = g.elbowR;
            rig.hipL = g.hipL; rig.hipR = g.hipR;
            rig.kneeL = g.kneeL; rig.kneeR = g.kneeR;
            // Ankles (the usual rig has none): his long flat feet are kept level as he walks, or a bent knee tips the toes
            // through the floor.
            rig.footL = Joint("FootL", g.kneeL, V(0f, -0.245f, 0f));
            rig.footR = Joint("FootR", g.kneeR, V(0f, -0.245f, 0f));
            rig.Pose(0f, 0f, 0f);   // (the pose the model was made in)
            RunnerModel.Wear(root, "Alien", key => AlienMaterial(lit, key));
        }

        static Material AlienMaterial(Shader lit, string key)
        {
            switch (key)
            {
                case "skin":
                {
                    var m = Lit(lit, Color.white, 0.42f);
                    m.SetTexture("_BaseMap", RunnerModel.Texture("AlienSkin"));
                    return m;
                }
                case "eye": return Lit(lit, new Color(0.012f, 0.012f, 0.016f), 0.95f);
                case "glint": return Lit(lit, Color.white, 0.8f, new Color(1.2f, 1.2f, 1.2f));
                default: return Lit(lit, new Color(0.60f, 0.67f, 0.63f), 0.42f);
            }
        }

        // ---------------- Fairy (Enchanted Forest theme) ----------------

        /// <summary>
        /// A woodland fairy, a little over a metre tall, hovering above the ground: a young woman with fair, freckled
        /// skin, bright blue eyes, full rose lips and long pointed elf's ears; short, full copper-red hair in waves, a
        /// curl over her brow, the ends rolled; two thin antennae. A fitted leaf-green leotard bodice with a dark high
        /// collar, a star-shaped opening at her chest and a V down her back, turquoise leaves sewn round them and over
        /// her shoulders; brown leather straps crossed over her waist; bronze ornaments at her shoulders and hips; long
        /// pale green sleeves with leather bracers; her right leg bare, her left in a pale green stocking to the thigh;
        /// pointed black heels with straps wound round her ankles. Her skirt is two layers of big leaves hanging from her
        /// hips, open in front: real cloth (<see cref="CapeCloth"/>, simulated), each leaf swinging on its own. Four
        /// see-through wings veined in pink, the long lower pair with dark tails spotted in turquoise, flutter on hinges
        /// at her shoulder blades. <see cref="FairyAnimator"/> makes her hover, bob, beat her wings and lean into flight.
        ///
        /// The model is modelled in Blender (Tools/Blender/fairy_study.py, exported by fairy_export.py into
        /// Resources/Runners: Fairy.bytes, FairySkirt.bytes and their pictures) in the pose she is built in, already
        /// weighted to these joints (her wings wholly to their hinges); it is bound to them as they stand at Pose(0).
        /// </summary>
        static void BuildFairy(Transform root, Shader lit)
        {
            // Her joints, where the model has them (root space; fairy_export.py prints them).
            Vector3 bodyAt = V(0f, 0.7707f, 0f);
            var body = Joint("Body", root, bodyAt);
            Transform J(string name, Transform parent, Vector3 parentAt, Vector3 at) => Joint(name, parent, at - parentAt);
            var head = J("Head", body, bodyAt, V(0f, 1.1396f, -0.0025f));
            Vector3 shL = V(-0.1066f, 1.0850f, -0.0037f), elL = V(-0.1401f, 0.9077f, -0.0136f), haL = V(-0.1624f, 0.7564f, 0f);
            Vector3 hiL = V(-0.0546f, 0.7583f, -0.0025f), knL = V(-0.0484f, 0.4917f, 0.0062f);
            Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);
            var shoulderL = J("ShoulderL", body, bodyAt, shL);
            var elbowL = J("ElbowL", shoulderL, shL, elL);
            J("HandL", elbowL, elL, haL);
            var shoulderR = J("ShoulderR", body, bodyAt, Mirror(shL));
            var elbowR = J("ElbowR", shoulderR, Mirror(shL), Mirror(elL));
            J("HandR", elbowR, Mirror(elL), Mirror(haL));
            var hipL = J("HipL", body, bodyAt, hiL);
            var kneeL = J("KneeL", hipL, hiL, knL);
            var hipR = J("HipR", body, bodyAt, Mirror(hiL));
            var kneeR = J("KneeR", hipR, Mirror(hiL), Mirror(knL));
            var upperL = J("WingUpperL", body, bodyAt, V(-0.0248f, 1.0249f, -0.0657f));
            var upperR = J("WingUpperR", body, bodyAt, V(0.0248f, 1.0249f, -0.0657f));
            var lowerL = J("WingLowerL", body, bodyAt, V(-0.0211f, 0.9772f, -0.0632f));
            var lowerR = J("WingLowerR", body, bodyAt, V(0.0211f, 0.9772f, -0.0632f));
            var skirt = J("Skirt", body, bodyAt, V(0f, 0.8017f, 0f));

            var anim = root.gameObject.AddComponent<FairyAnimator>();
            anim.body = body; anim.head = head;
            anim.armL = shoulderL; anim.armR = shoulderR; anim.elbowL = elbowL; anim.elbowR = elbowR;
            anim.legL = hipL; anim.legR = hipR; anim.kneeL = kneeL; anim.kneeR = kneeR;
            anim.upperL = upperL; anim.upperR = upperR; anim.lowerL = lowerL; anim.lowerR = lowerR;
            anim.hoverBase = bodyAt.y;
            anim.Pose(0f);   // (the pose the model was made in)

            RunnerModel.Wear(root, "Fairy", key => FairyMaterial(lit, key));
            FairySkirt(root, skirt, body, hipL, kneeL, hipR, kneeR, lit);

            // A soft warm glow low beneath her, so she lights the ground and the leaves around her (close in front of her
            // it washed her face out; close behind, her back).
            var lightGo = new GameObject("Fairy Light");
            lightGo.transform.SetParent(body, false);
            lightGo.transform.localPosition = V(0f, -0.62f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.86f, 0.6f);
            light.intensity = 0.8f;
            light.range = 2.6f;
            light.shadows = LightShadows.None;
        }

        /// <summary>Her skirt of leaves: each layer as two sheets of cloth (every other leaf; one sheet's leaves lie a little
        /// over the other's), pinned round her hips, each leaf cut apart from its neighbours so it swings on its own. Their
        /// rest shapes come from the study (FairySkirt.bytes, root space as she is built).</summary>
        static void FairySkirt(Transform root, Transform at, Transform body, Transform hipL, Transform kneeL, Transform hipR, Transform kneeR, Shader lit)
        {
            var asset = Resources.Load<TextAsset>("Runners/FairySkirt");
            if (asset == null) { Debug.LogWarning("Fairy: no skirt (Resources/Runners/FairySkirt)."); return; }
            Vector3 Local(Transform j, Vector3 rootPoint) => j.InverseTransformPoint(root.TransformPoint(rootPoint));
            // (what it can't pass through: her hips and seat, and her thighs)
            var colliders = new[]
            {
                new CapeCloth.Capsule(body, Local(body, V(0f, 0.725f, -0.004f)), body, Local(body, V(0f, 0.795f, -0.004f)), 0.056f),
                new CapeCloth.Capsule(body, Local(body, V(-0.040f, 0.752f, -0.040f)), body, Local(body, V(0.040f, 0.752f, -0.040f)), 0.040f),
                new CapeCloth.Capsule(hipL, Local(hipL, V(-0.0546f, 0.770f, -0.002f)), kneeL, Vector3.zero, 0.046f),
                new CapeCloth.Capsule(hipR, Local(hipR, V(0.0546f, 0.770f, -0.002f)), kneeR, Vector3.zero, 0.046f),
            };
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(asset.bytes)))
            {
                if (System.Text.Encoding.ASCII.GetString(r.ReadBytes(4)) != "FSK1") { Debug.LogWarning("Fairy: the skirt file isn't one."); return; }
                int sheets = r.ReadInt32();
                for (int s = 0; s < sheets; s++)
                {
                    string key = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                    int leaves = r.ReadInt32(), cols = r.ReadInt32(), rows = r.ReadInt32();
                    int across = leaves * (cols + 1);
                    var pts = new Vector3[across * (rows + 1)];
                    for (int k = 0; k < pts.Length; k++)
                        pts[k] = Local(at, new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                    var go = new GameObject("SkirtLeaves");
                    go.transform.SetParent(at, false);
                    go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().sharedMaterials = new[] { FairyMaterial(lit, key), FairyMaterial(lit, key + " back") };
                    var sheet = go.AddComponent<CapeCloth>();
                    sheet.restShape = pts;
                    sheet.leafColumns = cols;
                    sheet.columns = across - 1;
                    sheet.rows = rows;
                    sheet.simulate = true;
                    sheet.holdTop = 18f; sheet.holdHem = 1.6f;
                    sheet.iterations = 4;   // (small leaves: few passes hold them; nineteen of them cost)
                    sheet.reach = 0.11f;     // (the leaves swing and flutter, but never fly up round her)
                    sheet.thickness = 0.004f;
                    sheet.colliders = colliders;
                    sheet.Build();
                }
            }
        }

        static Material FairyMaterial(Shader lit, string key)
        {
            Material Textured(string picture, Color tint, float smoothness)
            {
                var m = Lit(lit, tint, smoothness);
                m.SetTexture("_BaseMap", RunnerModel.Texture(picture));
                return m;
            }
            Material Metal(Color c, float smoothness)
            {
                var m = Lit(lit, c, smoothness);
                m.SetFloat("_Metallic", 0.85f);
                return m;
            }
            switch (key)
            {
                case "face": return Textured("FairyFace", Color.white, 0.45f);
                case "hair strands": return Textured("FairyHair", Color.white, 0.3f);
                case "skirt leaf": return Textured("FairySkirtLeaf", Color.white, 0.3f);
                case "skirt leaf back": return Textured("FairySkirtLeaf", new Color(0.72f, 0.78f, 0.72f), 0.25f);
                case "skirt leaf over": return Textured("FairySkirtLeafOver", Color.white, 0.3f);
                case "skirt leaf over back": return Textured("FairySkirtLeafOver", new Color(0.72f, 0.78f, 0.72f), 0.25f);
                case "wing upper": return FairyWingMaterial(lit, "FairyWingUpper");
                case "wing lower": return FairyWingMaterial(lit, "FairyWingLower");
                case "skin": return Lit(lit, new Color(0.95f, 0.79f, 0.69f), 0.45f);
                case "eyelid": return Lit(lit, new Color(0.92f, 0.72f, 0.64f), 0.4f);
                case "ear": return Lit(lit, new Color(0.94f, 0.76f, 0.66f), 0.45f);
                case "hair": return Lit(lit, new Color(0.60f, 0.21f, 0.08f), 0.3f);
                case "hair deep": return Lit(lit, new Color(0.38f, 0.12f, 0.05f), 0.3f);
                case "brow": return Lit(lit, new Color(0.36f, 0.14f, 0.07f), 0.3f);
                case "lash": return Lit(lit, new Color(0.05f, 0.03f, 0.02f), 0.4f);
                case "eye white": return Lit(lit, new Color(0.95f, 0.94f, 0.92f), 0.55f);
                case "iris pale": return Lit(lit, new Color(0.56f, 0.82f, 0.97f), 0.6f);
                case "iris blue": return Lit(lit, new Color(0.14f, 0.40f, 0.72f), 0.6f);
                case "iris rim": return Lit(lit, new Color(0.03f, 0.07f, 0.15f), 0.6f);
                case "pupil": return Lit(lit, new Color(0.008f, 0.006f, 0.010f), 0.6f);
                case "glint": return Lit(lit, Color.white, 0.9f, new Color(0.6f, 0.6f, 0.6f));
                case "nail": return Lit(lit, new Color(0.90f, 0.64f, 0.62f), 0.7f);
                case "stud": return Lit(lit, new Color(0.06f, 0.05f, 0.05f), 0.8f);
                case "antenna": return Lit(lit, new Color(0.40f, 0.12f, 0.11f), 0.55f);
                case "bodice": return Lit(lit, new Color(0.20f, 0.42f, 0.20f), 0.4f);
                case "sleeve": return Lit(lit, new Color(0.52f, 0.68f, 0.34f), 0.35f);
                case "stocking": return Lit(lit, new Color(0.50f, 0.67f, 0.33f), 0.6f);
                case "stocking top": return Lit(lit, new Color(0.30f, 0.50f, 0.24f), 0.5f);
                case "collar": return Lit(lit, new Color(0.10f, 0.09f, 0.06f), 0.3f);
                case "leather": return Lit(lit, new Color(0.29f, 0.16f, 0.09f), 0.45f);
                case "leaf": return Lit(lit, new Color(0.06f, 0.52f, 0.50f), 0.5f);
                case "leaf light": return Lit(lit, new Color(0.30f, 0.76f, 0.68f), 0.5f);
                case "leaf dark": return Lit(lit, new Color(0.08f, 0.10f, 0.08f), 0.55f);
                case "shoe": return Lit(lit, new Color(0.07f, 0.06f, 0.06f), 0.8f);
                case "bronze": return Metal(new Color(0.70f, 0.47f, 0.22f), 0.7f);
                default:
                    Debug.LogWarning($"Fairy: no colour for '{key}'.");
                    return Lit(lit, Color.magenta, 0.3f);
            }
        }

        /// <summary>See-through wings painted in Blender (pale mint, veined in pink; the lower pair's dark tails spotted in
        /// turquoise), drawn from both sides, glowing faintly, casting no shadow.</summary>
        static Material FairyWingMaterial(Shader lit, string picture)
        {
            var tex = RunnerModel.Texture(picture);
            var m = new Material(lit) { name = picture };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.85f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", new Color(0.30f, 0.32f, 0.32f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f); // both sides
            m.doubleSidedGI = true;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            return m;
        }

        // ---------------- Catrina (Día de los Muertos theme) ----------------

        /// <summary>
        /// A Catrina dressed for Día de los Muertos: a beautiful woman (a sculpted face, almond eyes with
        /// lashes and amber irises, full lips) wearing traditional calavera paint (dark sockets ringed with
        /// marigold petals, the black heart on the nose, a stitched smile, a flower on her forehead with dotted
        /// arches over the brows, flowers on her cheeks, a heart on her chin); long wavy dark hair down her back
        /// and over her shoulders; a crown of marigolds and roses. Her dress: a full purple skirt in three
        /// gathered tiers that fall in folds, rippling lavender ruffles, a magenta sash and band, a lace hem, an
        /// off-the-shoulder lace collar and puffed lace sleeves; gold bangles, earrings and a pendant.
        /// <see cref="CatrinaAnimator"/> makes her glide as if floating, and dance the skirt from side to side
        /// (folklórico) when she stops; the skirt hangs from her waist like cloth, swinging and twisting after her.
        ///
        /// The model is modelled in Blender (Tools/Blender/catrina_study.py, exported by catrina_export.py into
        /// Resources/Runners: Catrina.bytes, CatrinaFace.png, CatrinaLace.png) in the pose she is built in here,
        /// already weighted to these joints; it is bound to them as they stand in that pose.
        /// </summary>
        static void BuildCatrina(Transform root, Shader lit)
        {
            var hips = Joint("Hips", root, V(0f, 1f, 0f));
            var skirt = Joint("Skirt", hips, V(0f, 0.04f, 0f));
            // (The skirt hangs in three lengths, each from the one above, so it can swing and twist like cloth.)
            var skirt1 = Joint("Skirt1", skirt, V(0f, -0.22f, 0f));
            var skirt2 = Joint("Skirt2", skirt1, V(0f, -0.42f, 0f));
            var torso = Joint("Torso", hips, V(0f, 0.08f, 0f));
            var head = Joint("Head", torso, V(0f, 0.56f, 0f));
            var hairChain = new Transform[5];
            var link = Joint("Hair0", head, V(0f, 0.1f, -0.08f));
            hairChain[0] = link;
            for (int k = 1; k < 5; k++) { link = Joint($"Hair{k}", link, V(0f, -0.14f, -0.005f)); hairChain[k] = link; }
            Transform Arm(string side, float x, out Transform elbow, out Transform hand)
            {
                var shoulder = Joint($"Shoulder{side}", torso, V(x, 0.42f, 0f));
                elbow = Joint($"Elbow{side}", shoulder, V(0f, -0.27f, 0f));
                hand = Joint($"Hand{side}", elbow, V(0f, -0.25f, 0f));
                return shoulder;
            }
            var shoulderL = Arm("L", -0.19f, out var elbowL, out var handL);
            var shoulderR = Arm("R", 0.19f, out var elbowR, out var handR);

            var rig = root.gameObject.AddComponent<CatrinaAnimator>();
            rig.hips = hips; rig.torso = torso; rig.head = head; rig.skirt = skirt; rig.hair = hairChain;
            rig.skirtRings = new[] { skirt1, skirt2 };
            rig.shoulderL = shoulderL; rig.shoulderR = shoulderR; rig.elbowL = elbowL; rig.elbowR = elbowR;
            // The pose the model was made in: the first moment of her dance, her hair hanging at rest.
            rig.Pose(0f, 0f, 0f);
            foreach (var h in hairChain) h.localRotation = Quaternion.Euler(3f, 0f, 0f);

            // Her colours (the game's, as before) and the painted face and lace.
            RunnerModel.Wear(root, "Catrina", key => CatrinaMaterial(lit, key));
        }

        static Material CatrinaMaterial(Shader lit, string key)
        {
            switch (key)
            {
                case "dress": return Lit(lit, new Color(0.46f, 0.16f, 0.62f), 0.35f);
                case "dress lining": return Lit(lit, new Color(0.2f, 0.06f, 0.28f), 0.2f);
                case "ruffle": return Lit(lit, new Color(0.7f, 0.48f, 0.88f), 0.3f);
                case "magenta": return Lit(lit, new Color(0.86f, 0.18f, 0.56f), 0.45f);
                case "lace": return Lit(lit, new Color(0.97f, 0.96f, 0.94f), 0.2f);
                case "lace eyelets":
                {
                    var m = Lit(lit, new Color(0.97f, 0.96f, 0.94f), 0.2f);
                    m.SetTexture("_BaseMap", RunnerModel.Texture("CatrinaLace"));
                    m.SetColor("_BaseColor", Color.white);
                    m.SetFloat("_AlphaClip", 1f);
                    m.SetFloat("_Cutoff", 0.5f);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    return m;
                }
                case "face paint":
                {
                    var m = Lit(lit, Color.white, 0.58f);
                    m.SetTexture("_BaseMap", RunnerModel.Texture("CatrinaFace"));
                    return m;
                }
                case "skin": return Lit(lit, new Color(0.8f, 0.58f, 0.44f), 0.45f);
                case "hair": return Lit(lit, new Color(0.11f, 0.06f, 0.05f), 0.42f);
                case "hair light": return Lit(lit, new Color(0.15f, 0.085f, 0.065f), 0.45f);
                case "leaf": return Lit(lit, new Color(0.2f, 0.5f, 0.24f), 0.3f);
                case "gold":
                {
                    var m = Lit(lit, new Color(0.96f, 0.76f, 0.3f), 0.75f);
                    m.SetFloat("_Metallic", 0.9f);
                    return m;
                }
                case "petal": return Lit(lit, new Color(1f, 0.52f, 0.08f), 0.3f, new Color(0.35f, 0.14f, 0f));
                case "petal deep": return Lit(lit, new Color(0.93f, 0.36f, 0.04f), 0.3f, new Color(0.3f, 0.09f, 0f));
                case "petal gold": return Lit(lit, new Color(1f, 0.68f, 0.14f), 0.3f, new Color(0.36f, 0.2f, 0f));
                case "rose": return Lit(lit, new Color(0.86f, 0.18f, 0.56f), 0.35f, new Color(0.25f, 0.03f, 0.14f));
                case "rose deep": return Lit(lit, new Color(0.68f, 0.1f, 0.42f), 0.35f, new Color(0.18f, 0.02f, 0.1f));
                case "eyelid": return Lit(lit, new Color(0.05f, 0.03f, 0.07f), 0.3f);
                case "lash": return Lit(lit, new Color(0.015f, 0.012f, 0.018f), 0.4f);
                case "eye white": return Lit(lit, new Color(0.96f, 0.95f, 0.93f), 0.6f);
                case "iris amber": return Lit(lit, new Color(0.66f, 0.38f, 0.1f), 0.6f);
                case "iris brown": return Lit(lit, new Color(0.32f, 0.16f, 0.06f), 0.6f);
                case "iris rim": return Lit(lit, new Color(0.07f, 0.035f, 0.025f), 0.6f);
                case "pupil": return Lit(lit, new Color(0.008f, 0.006f, 0.008f), 0.6f);
                case "glint": return Lit(lit, Color.white, 0.9f, new Color(0.6f, 0.6f, 0.6f));
                case "nail": return Lit(lit, new Color(0.86f, 0.18f, 0.56f), 0.8f);
                default:
                    Debug.LogWarning($"Catrina: no colour for '{key}'.");
                    return Lit(lit, Color.magenta, 0.3f);
            }
        }


        // ---------------- Dragon Dance (Great Wall theme) ----------------

        /// <summary>
        /// A dragon-dance costume carried by two dancers (short enough to fit a cell without
        /// reaching a wall). A big red-and-gold dragon head (huge eyes, gold antler horns, long
        /// whiskers, a white beard, a green mane and a jaw that snaps), a long body of red cloth
        /// in one flowing piece with gold scales and bands, gold spine fins and a golden fringe,
        /// and a fanned tail. Under it, only the dancers' legs show: black trousers and
        /// red-and-gold slippers. <see cref="DragonDanceAnimator"/> weaves it as they run and
        /// makes the head bob, tilt and turn while they stand.
        /// </summary>
        static void BuildDragonDance(Transform root, Shader lit)
        {
            var red = Lit(lit, new Color(0.82f, 0.1f, 0.08f), 0.4f);
            var gold = Lit(lit, new Color(0.98f, 0.74f, 0.18f), 0.65f);
            gold.SetFloat("_Metallic", 0.6f);
            var fringe = Lit(lit, new Color(1f, 0.82f, 0.3f), 0.2f);
            var white = Lit(lit, new Color(0.97f, 0.96f, 0.92f), 0.3f);
            var green = Lit(lit, new Color(0.12f, 0.58f, 0.32f), 0.3f);
            var black = Lit(lit, new Color(0.05f, 0.05f, 0.06f), 0.4f);
            var pink = Lit(lit, new Color(0.9f, 0.36f, 0.42f), 0.4f);
            var trousers = Lit(lit, new Color(0.08f, 0.08f, 0.1f), 0.2f);
            var slipper = Lit(lit, new Color(0.78f, 0.1f, 0.08f), 0.3f);

            var rig = root.gameObject.AddComponent<DragonDanceAnimator>();
            var sk = Sculpt.Begin(root, "DragonDance");

            // The dancers: legs only (the costume hides the rest).
            float[] dancerZ = { 0.28f, -0.5f };
            rig.dancers = new Transform[2];
            rig.hipL = new Transform[2]; rig.hipR = new Transform[2]; rig.kneeL = new Transform[2]; rig.kneeR = new Transform[2];
            for (int d = 0; d < 2; d++)
            {
                var dancer = Joint($"Dancer{d}", root, V(0f, 0f, dancerZ[d]));
                var hips = Joint("Hips", dancer, V(0f, 0.9f, 0f));
                sk.On(hips);
                sk.Sweep(trousers, new[] { V(0f, -0.13f, 0f), V(0f, 0.08f, 0f) }, new[] { E(0f, 0.1f, 0.085f, null, 0f, 0f, 2.4f), E(0.45f, 0.176f, 0.118f, null, 0f, 0f, 2.4f), E(1f, 0.165f, 0.112f, null, 0f, 0f, 2.4f) },
                    16, Cap.Round, Cap.Round, 0.04f, true, default, Vector3.right, Vector3.forward, 0.035f, 0.03f);
                for (int s = 0; s < 2; s++)
                {
                    var hip = Joint(s == 0 ? "HipL" : "HipR", hips, V(s == 0 ? -0.1f : 0.1f, -0.04f, 0f));
                    var knee = Joint(s == 0 ? "KneeL" : "KneeR", hip, V(0f, -0.42f, 0f));
                    sk.Chain(new[] { At(hip), At(knee), At(knee, 0f, -0.38f, 0f) }, new[]
                    {
                        K(0f, 0.086f, trousers), K(0.3f, 0.083f), K(1f, 0.066f), K(1.4f, 0.064f), K(1.8f, 0.056f),
                        K(1.8f, 0.061f, gold), K(1.9f, 0.061f),                    // ankle band
                        K(1.9f, 0.04f, trousers), K(2f, 0.04f),
                    }, 12, Cap.Round, Cap.None, 0.05f);
                    sk.On(knee);
                    Shoe(sk, slipper, gold, V(0f, -0.44f, -0.075f), 0.25f, 0.1f, 0.07f, 0.6f, 0.014f, 0f);
                    if (s == 0) { rig.hipL[d] = hip; rig.kneeL[d] = knee; } else { rig.hipR[d] = hip; rig.kneeR[d] = knee; }
                }
                rig.dancers[d] = dancer;
            }

            // The body: one flowing length of red cloth carried on three hoops and the tail, so it
            // bends smoothly through the weave; gold and green bands, gold scales down its flanks,
            // a gold fin on each hoop, and the golden fringe hanging down both sides.
            float[] segZ = { 0.18f, -0.14f, -0.46f };
            rig.segments = new Transform[segZ.Length];
            rig.segmentZ = segZ;
            for (int k = 0; k < segZ.Length; k++) rig.segments[k] = Joint($"Segment{k}", root, V(0f, 1.12f, segZ[k]));
            var tail = Joint("Tail", root, V(0f, 1.12f, -0.74f));
            rig.tail = tail;
            var cloth = sk.Chain(new[] { At(rig.segments[0], 0f, 0f, 0.2f), At(rig.segments[1], 0f, 0f, 0.16f), At(rig.segments[2], 0f, 0f, 0.16f), At(tail, 0f, 0f, 0.14f), At(tail, 0f, 0f, -0.2f) }, new[]
            {
                E(0f, 0.29f, 0.27f, red, 0f, 0f, 2.3f), E(1f, 0.312f, 0.282f, null, 0f, 0f, 2.3f), E(2f, 0.31f, 0.28f, null, 0f, 0f, 2.3f),
                E(3f, 0.27f, 0.24f, null, 0f, 0f, 2.2f), E(3.5f, 0.2f, 0.18f), E(4f, 0.1f, 0.09f),
            }, 22, Cap.Round, Cap.Round, 0.15f, 0.04f, null, default, Vector3.right, Vector3.up, 0.1f, 0.06f);
            for (int k = 0; k < 3; k++)
                Band(sk, cloth, k % 2 == 0 ? green : gold, 0.46f + k, 0.54f + k, 0.006f);
            for (int k = 0; k < 7; k++)
            {
                float u = 0.2f + k * 0.5f;
                foreach (float s in new[] { -1f, 1f })
                {
                    if (k % 2 == 1 || k > 5) sk.Stud(cloth, gold, u, s * 58f, V(0.17f, 0.115f, 0.03f), 0.003f);   // flank scales
                    else sk.Stud(cloth, gold, u, s * 30f, V(0.13f, 0.09f, 0.026f), 0.003f);
                }
            }
            for (int k = 0; k < 15; k++) // the fringe: hanging strips with gaps between
                foreach (float s in new[] { -1f, 1f })
                    sk.Stud(cloth, fringe, 0.1f + k * 0.225f, s * 90f, V(0.062f, k % 2 == 0 ? 0.32f : 0.27f, 0.012f), 0.004f, 0.5f, 0f, V(0f, k % 2 == 0 ? -0.15f : -0.125f, 0f));
            var fin = new[] { new Vector2(-0.1f, 0f), new Vector2(0.09f, 0f), new Vector2(0.15f, 0.17f) };
            for (int k = 0; k < segZ.Length; k++)
            {
                sk.On(rig.segments[k]);
                sk.Slab(gold, fin, 0.012f, V(0f, 0.262f, 0f), Rot(0f, 90f, 0f));                                   // spine fin
            }
            // The tail: a fan of gold and green fins.
            sk.On(tail);
            for (int k = -2; k <= 2; k++)
                sk.Ball(k % 2 == 0 ? gold : green, V(k * 0.06f, 0.04f, -0.3f), V(0.06f, 0.022f, 0.34f), Rot(-22f, k * 18f, 0f), 1f, 10, 6);

            // The head (its pivot at the back of the skull, held up by the front dancer).
            var head = Joint("DragonHead", root, V(0f, 1.3f, 0.42f));
            sk.On(head);
            sk.Ball(red, V(0f, 0.05f, 0.18f), V(0.56f, 0.46f, 0.56f), null, 1f, 20, 12);                           // skull
            sk.Ball(red, V(0f, 0.005f, 0.47f), V(0.43f, 0.27f, 0.46f), Rot(-6f, 0f, 0f), 0.62f, 18, 10);           // snout
            sk.Ball(gold, V(0f, 0.105f, 0.665f), V(0.3f, 0.14f, 0.14f), null, 1f, 14, 8);                          // nose
            sk.Ball(gold, V(0f, 0.3f, 0.3f), V(0.1f, 0.1f, 0.06f), null, 1f, 10, 6);                               // the forehead jewel
            for (int k = -2; k <= 2; k++)
                sk.Cyl(white, V(k * 0.075f, -0.1f, 0.62f), V(k * 0.075f, -0.175f, 0.63f), 0.024f, 0.003f, 8);     // upper teeth
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Ball(black, V(s * 0.07f, 0.1f, 0.73f), V(0.06f, 0.04f, 0.03f), null, 1f, 8, 6);                 // nostrils
                sk.Ball(white, V(s * 0.17f, 0.22f, 0.36f), V(0.19f, 0.19f, 0.17f), null, 1f, 14, 8);                // big eyes
                sk.Ball(black, V(s * 0.178f, 0.215f, 0.435f), V(0.08f, 0.09f, 0.035f), null, 1f, 10, 6);            // pupils
                sk.Ball(red, V(s * 0.17f, 0.232f, 0.355f), V(0.205f, 0.2f, 0.185f), Rot(-28f, 0f, 0f), 1f, 14, 6, 25f, 90f); // eyelids
                sk.Sweep(green, Sculpt.Curve(4, V(s * 0.07f, 0.32f, 0.4f), V(s * 0.17f, 0.36f, 0.38f), V(s * 0.27f, 0.33f, 0.33f)),
                    new[] { K(0f, 0.025f), K(0.5f, 0.042f), K(1f, 0.02f) }, 8, Cap.Round, Cap.Round, 0.03f);        // brows
                // Antler horns sweeping up and back, with a branch.
                sk.Sweep(gold, Sculpt.Curve(4, V(s * 0.13f, 0.26f, 0.1f), V(s * 0.16f, 0.42f, 0.03f), V(s * 0.2f, 0.56f, -0.1f)),
                    new[] { K(0f, 0.04f), K(0.6f, 0.03f), K(1f, 0.008f) }, 8, Cap.Round, Cap.Round, 0.04f);
                sk.Sweep(gold, Sculpt.Curve(3, V(s * 0.165f, 0.43f, 0.02f), V(s * 0.21f, 0.5f, 0.1f), V(s * 0.24f, 0.58f, 0.13f)),
                    new[] { K(0f, 0.026f), K(1f, 0.006f) }, 8, Cap.Round, Cap.Round, 0.04f);
                // Long whiskers trailing from the snout.
                sk.Sweep(gold, Sculpt.Curve(5, V(s * 0.2f, 0.03f, 0.6f), V(s * 0.36f, 0.06f, 0.56f), V(s * 0.5f, 0.0f, 0.4f), V(s * 0.56f, -0.1f, 0.22f)),
                    new[] { K(0f, 0.018f), K(0.6f, 0.011f), K(1f, 0.004f) }, 6, Cap.Round, Cap.Round, 0.05f);
                sk.Ball(white, V(s * 0.28f, -0.02f, 0.28f), V(0.14f, 0.21f, 0.21f), null, 1f, 12, 6);              // cheek tufts
            }
            // The mane: green and gold tufts round the back of the head.
            for (int k = 0; k < 7; k++)
            {
                float a = (k - 3) * 0.42f;
                sk.Ball(k % 2 == 0 ? green : fringe, V(Mathf.Sin(a) * 0.29f, 0.1f + Mathf.Cos(a) * 0.2f, -0.07f), V(0.19f, 0.21f, 0.2f), Rot(-20f, 0f, -a * Mathf.Rad2Deg), 0.9f, 12, 6);
            }
            // The jaw (hinged so it can snap), with teeth, a pink tongue and a white beard.
            var jaw = Joint("Jaw", head, V(0f, -0.14f, 0.26f));
            sk.On(jaw);
            sk.Ball(red, V(0f, -0.035f, 0.2f), V(0.37f, 0.1f, 0.44f), null, 0.62f, 16, 8);
            sk.Ball(pink, V(0f, 0.012f, 0.2f), V(0.24f, 0.04f, 0.3f), null, 0.8f, 12, 6);
            for (int k = -2; k <= 2; k++)
                sk.Cyl(white, V(k * 0.075f, 0f, 0.385f), V(k * 0.075f, 0.07f, 0.39f), 0.022f, 0.003f, 8);
            for (int k = -1; k <= 1; k++)
                sk.Ball(white, V(k * 0.1f, -0.15f, 0.25f - Mathf.Abs(k) * 0.05f), V(0.15f, 0.24f, 0.13f), Rot(8f, 0f, k * 8f), 1f, 10, 6); // beard
            sk.Finish();
            rig.head = head; rig.jaw = jaw;
            rig.Pose(0f, 0f, 0f);
        }
    }
}
