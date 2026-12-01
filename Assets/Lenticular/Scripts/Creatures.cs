using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The creatures that live on the maze skins' outskirts, sculpted like the runners (see
    /// <see cref="Sculpt"/>): each is one skinned mesh over a few joints, so it bends where it
    /// moves and reads as one animal, not a handful of balls and sticks. The Vampiric castle's
    /// bats (<see cref="BatFlyer"/>), the Great Wall's pandas (<see cref="PandaWalker"/>) and the
    /// alebrijes of the land of the dead (<see cref="AlebrijeMover"/>). Everything faces +Z; the
    /// creature's right is +X.
    /// </summary>
    public static class Creatures
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Quaternion Rot(float x, float y, float z) => Quaternion.Euler(x, y, z);
        static Key K(float u, float r, Material m = null) => new Key(u, r, r, m);
        static Key E(float u, float rx, float rz, Material m = null, float ox = 0f, float oz = 0f, float n = 2f) => new Key(u, rx, rz, m, ox, oz, n);
        static Jt At(Transform b, float x = 0f, float y = 0f, float z = 0f) => new Jt(b, new Vector3(x, y, z));

        static Transform Joint(string name, Transform parent, Vector3 pos, Quaternion? rot = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            if (rot.HasValue) t.localRotation = rot.Value;
            return t;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }

        // ---------------- Bat (Vampiric) ----------------

        /// <summary>
        /// A bat, about a metre and a half across the wings: a furry body, a head with tall pointed
        /// ears, a little snout and glowing red eyes, and proper bat wings: an arm, a wrist and
        /// three long fingers with skin stretched between them, scalloped along the back edge. Each
        /// wing bends at the wrist, so it can fold on the way up. Flown by <see cref="BatFlyer"/>.
        /// </summary>
        public static void BuildBat(Transform root, Material fur, Material skin, Material eye, int layer)
        {
            var body = Joint("Body", root, Vector3.zero);
            var head = Joint("Head", body, V(0f, 0.03f, 0.15f));
            var earL = Joint("EarL", head, V(-0.042f, 0.045f, 0.0f));
            var earR = Joint("EarR", head, V(0.042f, 0.045f, 0.0f));
            const float arm = 0.34f; // shoulder to wrist
            var wingL = Joint("WingL", body, V(-0.05f, 0.02f, 0.03f));
            var wingR = Joint("WingR", body, V(0.05f, 0.02f, 0.03f));
            var tipL = Joint("WingTipL", wingL, V(-arm, 0f, 0.03f));
            var tipR = Joint("WingTipR", wingR, V(arm, 0f, 0.03f));

            var sk = Sculpt.Begin(root, "Bat");
            sk.On(body);
            sk.Sweep(fur, new[] { V(0f, 0f, -0.17f), V(0f, 0f, 0.13f) }, new[]
            {
                E(0f, 0.022f, 0.022f), E(0.25f, 0.06f, 0.056f), E(0.6f, 0.076f, 0.072f), E(0.86f, 0.064f, 0.06f), E(1f, 0.042f, 0.042f),
            }, 10, Cap.Round, Cap.Round, 0.03f, true, default, Vector3.right, Vector3.up);
            foreach (float s in new[] { -1f, 1f })
                sk.Ball(fur, V(s * 0.026f, -0.035f, -0.15f), V(0.026f, 0.03f, 0.05f), null, 1f, 6, 4);   // feet, tucked back
            // The skin between the legs.
            sk.Grid(skin, 3, 3, (s, t) => V(Mathf.Lerp(-0.055f, 0.055f, s) * (1f - 0.7f * t), -0.004f, -0.1f - 0.13f * t), false, true);

            sk.On(head);
            sk.Ball(fur, V(0f, 0f, 0.02f), V(0.112f, 0.1f, 0.12f), null, 1f, 10, 7);
            sk.Ball(fur, V(0f, -0.016f, 0.074f), V(0.052f, 0.042f, 0.052f), null, 1f, 8, 5);                 // snout
            sk.Ball(skin, V(0f, -0.01f, 0.1f), Vector3.one * 0.018f, null, 1f, 6, 4);                        // nose
            foreach (float s in new[] { -1f, 1f })
                sk.Ball(eye, V(s * 0.03f, 0.012f, 0.064f), Vector3.one * 0.024f, null, 1f, 6, 4);
            foreach (float s in new[] { -1f, 1f })
            {
                sk.On(s < 0f ? earL : earR);
                sk.Sweep(fur, new[] { V(0f, -0.01f, 0f), V(s * 0.034f, 0.115f, -0.012f) }, new[]
                {
                    E(0f, 0.03f, 0.016f), E(0.45f, 0.028f, 0.012f), E(1f, 0.004f, 0.003f),
                }, 8, Cap.Flat, Cap.Round, 0.03f, true, default, Vector3.right, Vector3.forward);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                // The arm, and the skin from the body out to the wrist (its back edge one long scallop).
                sk.On(s < 0f ? wingL : wingR);
                sk.Cyl(fur, V(0f, 0f, 0f), V(s * arm, 0f, 0.03f), 0.012f, 0.009f, 6);
                sk.Grid(skin, 7, 4, (u, t) =>
                {
                    float lead = 0.03f * u, chord = Mathf.Lerp(0.23f, 0.3f, u) - 0.05f * Mathf.Sin(u * Mathf.PI);
                    return V(s * arm * u, 0.012f * Mathf.Sin(t * Mathf.PI) * (1f - 0.4f * u), lead - chord * t);
                }, false, true);
                // The hand: three fingers fanning from the wrist, skin between them scalloped along the back.
                sk.On(s < 0f ? tipL : tipR);
                float Reach(float u) => Mathf.Lerp(0.3f, 0.38f, u);
                Vector3 Finger(float u, float r) { float a = u * 95f * Mathf.Deg2Rad; return V(s * Mathf.Sin(a) * r, 0f, -Mathf.Cos(a) * r); }
                for (int f = 1; f <= 3; f++)
                    sk.Cyl(fur, Vector3.zero, Finger(f / 3f, Reach(f / 3f)), 0.008f, 0.0035f, 5);
                sk.Grid(skin, 12, 4, (u, t) =>
                {
                    float r = Reach(u) - 0.05f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f));
                    var p = Finger(u, r * t);
                    p.y = 0.012f * Mathf.Sin(t * Mathf.PI);
                    return p;
                }, false, true);
            }
            sk.Finish("Bat", false);
            SetLayer(root, layer);

            var fly = root.gameObject.GetComponent<BatFlyer>();
            if (fly == null) fly = root.gameObject.AddComponent<BatFlyer>();
            fly.body = body; fly.head = head; fly.earL = earL; fly.earR = earR;
            fly.wingL = wingL; fly.wingR = wingR; fly.tipL = tipL; fly.tipR = tipR;
        }

        // ---------------- Horse (Castle), and the Wisp Woods' spirit deer ----------------

        /// <summary>
        /// A horse, about 1.55 m at the withers: a deep barrel, a long neck in two joints (so it
        /// curves down to graze), a long head with ears, eyes and a forelock, a mane along the crest,
        /// slender legs that bend at the knee and hock over dark hooves, and a long tail in two
        /// joints. kind 1 makes it a stag (slimmer, antlers, a short tail, bigger ears) and kind 2 a
        /// doe: the Wisp Woods' spirit deer are the same animal in glowing paint. kind 3 is a unicorn, and
        /// kind 4 a bull (the Labyrinth's: deep and heavy on short legs, a hump, long horns in "horn"). coat = its body;
        /// dark = mane, tail, hooves and eyes (a deer's antlers and eyes). Moved by
        /// <see cref="HorseGrazer"/>, which grazes, looks about and wanders.
        /// </summary>
        public static HorseGrazer BuildHorse(Transform root, Material coat, Material dark, int layer, int kind = 0, bool shadows = true, Material horn = null)
        {
            bool deer = kind == 1 || kind == 2, stag = kind == 1, unicorn = kind == 3, bull = kind == 4;
            float girth = deer ? 0.8f : bull ? 1.3f : 1f;
            // (A bull stands lower on shorter, heavier legs, its neck short and carried level, its head hanging.)
            float bone = bull ? 1.45f : 1f, shin = bull ? 0.08f : 0f;
            var body = Joint("Body", root, V(0f, 1.18f - 2f * shin, 0f));
            var chest = Joint("Chest", body, V(0f, 0.04f, 0.5f));
            var neck = Joint("Neck", chest, bull ? V(0f, 0.06f, 0.24f) : V(0f, 0.1f, 0.2f));
            var neckMid = Joint("NeckMid", neck, bull ? V(0f, 0.11f, 0.343f) : V(0f, 0.328f, 0.278f));
            var head = Joint("Head", neckMid, bull ? V(0f, 0.045f, 0.317f) : V(0f, 0.328f, 0.278f));
            var earL = Joint("EarL", head, bull ? V(-0.15f, -0.02f, -0.04f) : V(-0.075f, 0.075f, -0.03f));
            var earR = Joint("EarR", head, bull ? V(0.15f, -0.02f, -0.04f) : V(0.075f, 0.075f, -0.03f));
            var tail = new Transform[2];
            tail[0] = Joint("Tail0", body, V(0f, bull ? 0.3f : 0.2f, bull ? -0.88f : -0.84f));
            tail[1] = Joint("Tail1", tail[0], V(0f, -0.3f, -0.1f));
            var hips = new Transform[4];
            var knees = new Transform[4];
            for (int l = 0; l < 4; l++)
            {
                bool front = l < 2;
                float x = (l % 2 == 0 ? -1f : 1f) * 0.17f * girth;
                hips[l] = front ? Joint("Shoulder", chest, V(x, -0.2f, 0.08f)) : Joint("Hip", body, V(x, -0.14f, -0.62f));
                knees[l] = Joint("Knee", hips[l], front ? V(0f, -0.5f + shin, 0f) : V(0f, -0.5f + shin, -0.07f));
            }

            var sk = Sculpt.Begin(root, deer ? (stag ? "Stag" : "Doe") : unicorn ? "Unicorn" : bull ? "Bull" : "Horse");

            // Rump to chest in one piece (a bull's deep and heavy, with a hump over the shoulders).
            if (bull)
                sk.Chain(new[] { At(body, 0f, 0.1f, -0.9f), At(body, 0f, 0.02f, -0.1f), At(chest, 0f, 0.02f, 0.02f), At(chest, 0f, 0f, 0.4f) }, new[]
                {
                    E(0f, 0.2f, 0.2f, coat), E(0.3f, 0.34f, 0.37f), E(1f, 0.38f, 0.41f), E(2f, 0.37f, 0.45f, null, 0f, 0.05f),
                    E(2.6f, 0.3f, 0.4f, null, 0f, 0.04f), E(3f, 0.19f, 0.27f),
                }, 14, Cap.Round, Cap.Round, 0.2f, 0.05f, null, default, Vector3.right, Vector3.up);
            else sk.Chain(new[] { At(body, 0f, 0.07f, -0.88f), At(body, 0f, 0.02f, -0.1f), At(chest, 0f, 0.02f, 0.02f), At(chest, 0f, 0f, 0.36f) }, new[]
            {
                E(0f, 0.15f * girth, 0.17f, coat), E(0.3f, 0.26f * girth, 0.3f), E(1f, 0.29f * girth, 0.32f), E(2f, 0.27f * girth, 0.33f),
                E(2.6f, 0.22f * girth, 0.3f), E(3f, 0.13f * girth, 0.2f),
            }, 14, Cap.Round, Cap.Round, 0.2f, 0.05f, null, default, Vector3.right, Vector3.up);

            // Neck (deep where it leaves the chest, fine at the throat), head and muzzle in one piece (a bull's short and thick, the head broad).
            if (bull)
                sk.Chain(new[] { At(chest, 0f, -0.02f, 0.1f), At(neck), At(neckMid), At(head), At(head, 0f, -0.39f, 0.28f) }, new[]
                {
                    E(0f, 0.25f, 0.35f, coat), E(0.7f, 0.22f, 0.31f), E(1.5f, 0.2f, 0.27f), E(2f, 0.18f, 0.24f), E(2.85f, 0.16f, 0.2f),
                    E(3.08f, 0.165f, 0.18f), E(3.4f, 0.15f, 0.16f), E(3.75f, 0.12f, 0.125f), E(4f, 0.105f, 0.1f),
                }, 12, Cap.None, Cap.Round, 0.12f, 0.04f, null, default, Vector3.right, Vector3.up);
            else sk.Chain(new[] { At(chest, 0f, 0f, 0.12f), At(neck), At(neckMid), At(head), At(head, 0f, -0.435f, 0.413f) }, new[]
            {
                E(0f, 0.17f * girth, 0.27f, coat), E(0.7f, 0.14f * girth, 0.24f), E(1.5f, 0.13f * girth, 0.23f), E(2f, 0.115f * girth, 0.2f), E(2.85f, 0.095f, 0.145f),
                E(3.08f, 0.1f, 0.13f), E(3.4f, 0.09f, 0.12f), E(3.75f, 0.065f, 0.085f), E(4f, 0.058f, 0.068f),
            }, 12, Cap.None, Cap.Round, 0.12f, 0.04f, null, default, Vector3.right, Vector3.up);

            sk.On(head);
            foreach (float s in new[] { -1f, 1f })
                sk.Ball(dark, bull ? V(s * 0.15f, -0.06f, 0.1f) : V(s * 0.09f, -0.035f, 0.07f), Vector3.one * (bull ? 0.055f : 0.046f), null, 1f, 6, 4);   // eyes
            foreach (float s in new[] { -1f, 1f })
            {
                sk.On(s < 0f ? earL : earR);
                sk.Sweep(coat, new[] { V(0f, -0.02f, 0f), bull ? V(s * 0.17f, 0.02f, -0.03f) : V(s * 0.025f, deer ? 0.21f : 0.15f, -0.02f) }, new[]
                {
                    E(0f, deer ? 0.045f : 0.034f, 0.02f), E(0.5f, deer ? 0.05f : 0.038f, 0.017f), E(1f, 0.006f, 0.005f),
                }, 6, Cap.Flat, Cap.Round, 0.05f, true, default, Vector3.right, Vector3.forward);
            }
            if (bull)
            {
                // A bull's horns: long, sweeping out, forward and up to fine points.
                sk.On(head);
                foreach (float s in new[] { -1f, 1f })
                    sk.Sweep(horn ?? dark, Sculpt.Curve(3, V(s * 0.1f, 0.05f, -0.02f), V(s * 0.3f, 0.08f, 0f), V(s * 0.42f, 0.24f, 0.08f), V(s * 0.37f, 0.45f, 0.2f)),
                        new[] { K(0f, 0.045f), K(0.5f, 0.034f), K(1f, 0.006f) }, 6, Cap.Flat, Cap.Round, 0.06f, true);
            }
            else if (!deer)
            {
                // The mane: a ridge of dark hair along the crest of the neck, and a forelock between the ears.
                var crest = V(0f, 0.65f, -0.76f);
                sk.On(neck);
                sk.Sweep(dark, new[] { V(0f, 0.02f, 0.01f), V(0f, 0.328f, 0.278f) }, new[] { E(0f, 0.03f, 0.05f, null, 0f, 0.2f), E(1f, 0.028f, 0.05f, null, 0f, 0.165f) },
                    6, Cap.Round, Cap.Flat, 0.2f, true, default, Vector3.right, crest);
                sk.On(neckMid);
                sk.Sweep(dark, new[] { V(0f, 0f, 0f), V(0f, 0.3f, 0.25f) }, new[] { E(0f, 0.028f, 0.05f, null, 0f, 0.165f), E(1f, 0.022f, 0.04f, null, 0f, 0.115f) },
                    6, Cap.Flat, Cap.Round, 0.2f, true, default, Vector3.right, crest);
                sk.On(head);
                sk.Ball(dark, V(0f, 0.075f, 0.07f), V(0.075f, 0.08f, 0.17f), Rot(28f, 0f, 0f), 1f, 6, 4);
                // A unicorn's horn: long, straight and fine, from the forehead.
                if (unicorn) sk.Cyl(dark, V(0f, 0.02f, 0.1f), V(0f, 0.4f, 0.36f), 0.032f, 0.004f, 8);
            }
            else if (stag)
            {
                // Antlers: a beam sweeping up and back, then forward, with three tines.
                sk.On(head);
                foreach (float s in new[] { -1f, 1f })
                {
                    var beam = Sculpt.Curve(3, V(s * 0.06f, 0.08f, -0.03f), V(s * 0.17f, 0.3f, -0.13f), V(s * 0.26f, 0.53f, -0.07f), V(s * 0.21f, 0.72f, 0.09f));
                    sk.Sweep(dark, beam, new[] { K(0f, 0.024f), K(1f, 0.007f) }, 6, Cap.Flat, Cap.Round, 0.06f, true);
                    sk.Cyl(dark, V(s * 0.1f, 0.18f, -0.08f), V(s * 0.1f, 0.3f, 0.1f), 0.014f, 0.004f, 5);
                    sk.Cyl(dark, V(s * 0.21f, 0.4f, -0.11f), V(s * 0.34f, 0.52f, -0.17f), 0.013f, 0.004f, 5);
                    sk.Cyl(dark, V(s * 0.25f, 0.56f, -0.04f), V(s * 0.33f, 0.69f, -0.09f), 0.012f, 0.004f, 5);
                }
            }

            // Legs: forearm and cannon in one, bending at the knee (the hind leg at the hock); a hoof.
            for (int l = 0; l < 4; l++)
            {
                bool front = l < 2;
                float top = (front ? 0.105f : 0.15f) * girth;
                var foot = front ? V(0f, -0.47f + shin, 0f) : V(0f, -0.49f + shin, 0.07f);
                sk.Chain(new[] { At(hips[l], 0f, front ? 0.16f : 0.14f, front ? 0f : 0.04f), At(knees[l]), At(knees[l], foot.x, foot.y, foot.z) }, new[]
                {
                    K(0f, top, coat), K(0.45f, top * 0.8f), K(0.9f, 0.062f * bone), K(1f, 0.064f * bone), K(1.12f, 0.056f * bone), K(1.8f, 0.044f * bone), K(1.93f, 0.05f * bone), K(2f, 0.054f * bone),
                }, 8, Cap.Round, Cap.Flat, 0.05f, 0.04f, null);
                sk.On(knees[l]);
                sk.Cyl(dark, foot + V(0f, 0.006f, 0.008f), foot + V(0f, -0.05f, 0.018f), 0.052f * bone, 0.064f * bone, 8);
            }

            // The tail: a horse's long one, hanging from the dock; a deer's short flag.
            if (deer)
            {
                sk.On(tail[0]);
                sk.Ball(coat, V(0f, -0.04f, -0.02f), V(0.09f, 0.17f, 0.07f), null, 1f, 6, 4);
            }
            else if (bull)
                // (A bull's: a thin rope of a tail with a dark tuft at its end.)
                sk.Chain(new[] { At(body, 0f, 0.3f, -0.84f), At(tail[0]), At(tail[1]), At(tail[1], 0f, -0.5f, -0.04f) }, new[]
                {
                    K(0f, 0.035f, coat), K(1f, 0.028f), K(2f, 0.022f), K(2.45f, 0.022f), K(2.55f, 0.055f, dark), K(2.85f, 0.05f), K(3f, 0.015f),
                }, 6, Cap.None, Cap.Round, 0.06f, 0.05f, null);
            else
                sk.Chain(new[] { At(body, 0f, 0.2f, -0.8f), At(tail[0]), At(tail[1]), At(tail[1], 0f, -0.5f, -0.04f) }, new[]
                {
                    K(0f, 0.04f, dark), K(1f, 0.055f), K(2f, 0.08f), K(2.6f, 0.07f), K(3f, 0.02f),
                }, 8, Cap.None, Cap.Round, 0.06f, 0.05f, null);

            sk.Finish(deer ? "Deer" : "Horse", shadows);
            SetLayer(root, layer);

            var graze = root.gameObject.GetComponent<HorseGrazer>();
            if (graze == null) graze = root.gameObject.AddComponent<HorseGrazer>();
            graze.body = body; graze.chest = chest; graze.neck = neck; graze.neckMid = neckMid; graze.head = head;
            graze.earL = earL; graze.earR = earR; graze.tail = tail; graze.hips = hips; graze.knees = knees;
            if (bull) { graze.grazeNeck = 70f; graze.grazeMid = 14f; graze.grazeHead = -54f; graze.stride = 1f; graze.walkSpeed = 0.6f; }
            return graze;
        }

        // ---------------- Drifter (Other Worldly) ----------------

        /// <summary>
        /// A drifter: a floating creature like a jellyfish, two metres across. A domed bell with a
        /// rolled rim, glowing spots round it and a glowing heart inside; six tentacles in two
        /// joints each trail beneath, their tips aglow. Floated by <see cref="DrifterFloat"/>.
        /// </summary>
        public static DrifterFloat BuildDrifter(Transform root, Material bellMat, Material glow, int layer)
        {
            const int count = 6;
            var bell = Joint("Bell", root, Vector3.zero);
            var tentacles = new Transform[count * 2];
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                tentacles[i * 2] = Joint("Tentacle", root, V(Mathf.Cos(a) * 0.5f, -0.14f, Mathf.Sin(a) * 0.5f));
                tentacles[i * 2 + 1] = Joint("TentacleTip", tentacles[i * 2], V(0f, -0.95f, 0f));
            }

            var sk = Sculpt.Begin(root, "Drifter");
            sk.On(bell);
            sk.Ball(bellMat, V(0f, 0f, 0f), V(2f, 1.5f, 2f), null, 1f, 14, 7, -6f, 90f);          // the dome
            sk.Ball(bellMat, V(0f, -0.04f, 0f), V(1.92f, 0.5f, 1.92f), null, 1f, 14, 4, -90f, 0f); // its underside
            sk.Torus(bellMat, V(0f, -0.07f, 0f), 0.95f, 0.1f, null, 16, 6);                         // the rolled rim
            for (int k = 0; k < 8; k++)
            {
                float a = k / 8f * Mathf.PI * 2f;
                sk.Ball(glow, V(Mathf.Cos(a) * 0.98f, -0.02f, Mathf.Sin(a) * 0.98f), Vector3.one * 0.2f, null, 1f, 6, 4);
            }
            sk.Ball(glow, V(0f, -0.2f, 0f), V(0.8f, 0.34f, 0.8f), null, 1f, 8, 5);                 // the heart, showing below
            for (int i = 0; i < count; i++)
            {
                var t0 = tentacles[i * 2]; var t1 = tentacles[i * 2 + 1];
                sk.Chain(new[] { At(t0, 0f, 0.1f, 0f), At(t1), At(t1, 0f, -0.9f, 0f) }, new[]
                {
                    K(0f, 0.085f, bellMat), K(1f, 0.05f), K(1.6f, 0.032f), K(1.6f, 0.034f, glow), K(2f, 0.014f),
                }, 6, Cap.Round, Cap.Round, 0.2f, 0.08f, null);
            }
            sk.Finish("Drifter", false);
            SetLayer(root, layer);

            var drift = root.gameObject.GetComponent<DrifterFloat>();
            if (drift == null) drift = root.gameObject.AddComponent<DrifterFloat>();
            drift.bell = bell;
            drift.tentacles = tentacles;
            return drift;
        }

        // ---------------- Ghost (Haunted House) ----------------

        /// <summary>
        /// A graveyard ghost, about a metre and a half tall: a sheet with a round head, two stubby
        /// arms held out in front, hollow dark eyes and a long open mouth, and a hem in six tatters
        /// that trail and sway. It is built on the drifter's joints, so <see cref="DrifterFloat"/>
        /// floats it: the sheet swells and stretches as it bobs along, and the tatters stream behind.
        /// </summary>
        public static DrifterFloat BuildGhost(Transform root, Material sheet, Material dark, int layer)
        {
            const int count = 6;
            var body = Joint("Bell", root, Vector3.zero);
            var tatters = new Transform[count * 2];
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                tatters[i * 2] = Joint("Tatter", root, V(Mathf.Cos(a) * 0.4f, -0.5f, Mathf.Sin(a) * 0.4f));
                tatters[i * 2 + 1] = Joint("TatterTip", tatters[i * 2], V(0f, -0.42f, 0f));
            }

            var sk = Sculpt.Begin(root, "Ghost");
            sk.On(body);
            // The sheet: wide at the hem, drawn in under the arms, a round head on top.
            sk.Sweep(sheet, new[] { V(0f, -0.62f, 0f), V(0f, 0.1f, 0.02f), V(0f, 0.6f, 0.03f), V(0f, 0.9f, 0.01f) }, new[]
            {
                K(0f, 0.56f), K(0.3f, 0.45f), K(0.5f, 0.4f), K(0.62f, 0.385f), K(0.8f, 0.41f), K(0.93f, 0.37f), K(1f, 0.27f),
            }, 12, Cap.None, Cap.Round, 0.3f, true);
            foreach (float s in new[] { -1f, 1f })
            {
                // An arm under the sheet, reaching forward, the hand drooping.
                sk.Sweep(sheet, new[] { V(s * 0.3f, 0.3f, 0.06f), V(s * 0.56f, 0.4f, 0.34f), V(s * 0.6f, 0.22f, 0.62f) }, new[] { K(0f, 0.15f), K(0.7f, 0.11f), K(1f, 0.07f) },
                    7, Cap.Round, Cap.Round, 0.2f, true);
                sk.Ball(dark, V(s * 0.15f, 0.8f, 0.345f), V(0.14f, 0.2f, 0.1f), Rot(-8f, s * 16f, s * -8f), 1f, 8, 5);   // an eye
            }
            sk.Ball(dark, V(0f, 0.55f, 0.385f), V(0.14f, 0.2f, 0.1f), Rot(-4f, 0f, 0f), 1f, 8, 5);                      // the mouth, an "o"
            for (int i = 0; i < count; i++)
            {
                var t0 = tatters[i * 2]; var t1 = tatters[i * 2 + 1];
                sk.Chain(new[] { At(t0, 0f, 0.14f, 0f), At(t1), At(t1, 0f, -0.46f, 0f) }, new[]
                {
                    K(0f, 0.19f, sheet), K(1f, 0.12f), K(1.6f, 0.06f), K(2f, 0.015f),
                }, 7, Cap.Round, Cap.Round, 0.2f, 0.08f, null);
            }
            sk.Finish("Ghost", false);
            SetLayer(root, layer);

            var drift = root.gameObject.GetComponent<DrifterFloat>();
            if (drift == null) drift = root.gameObject.AddComponent<DrifterFloat>();
            drift.bell = body;
            drift.tentacles = tatters;
            return drift;
        }

        // ---------------- Astronaut (Space Station) ----------------

        /// <summary>
        /// An astronaut on a spacewalk, two metres tall in the suit: a bulky white suit with a life
        /// support pack, a round helmet with a gold visor, thick arms held out from the body and
        /// knees a little bent, as people float; a coloured band on each arm and leg. One still
        /// shape (it is turned and carried about by <see cref="OrbitDrift"/>).
        /// </summary>
        public static void BuildAstronaut(Transform root, Material suit, Material visor, Material pack, Material band, int layer)
        {
            var sk = Sculpt.Begin(root, "Spacewalker");   // (not "Astronaut": that is the runner's)
            sk.Sweep(suit, new[] { V(0f, 0.86f, 0f), V(0f, 1.2f, 0.01f), V(0f, 1.52f, 0f) }, new[] { E(0f, 0.25f, 0.2f), E(0.5f, 0.3f, 0.22f), E(1f, 0.26f, 0.2f) },
                10, Cap.Round, Cap.Round, 0.2f, true);                                                                    // body
            sk.Box(pack, V(0f, 1.26f, -0.27f), V(0.5f, 0.66f, 0.22f), 0.05f);                                             // life support
            sk.Box(pack, V(0f, 1.2f, 0.23f), V(0.26f, 0.2f, 0.08f), 0.02f);                                               // chest controls
            sk.Ball(suit, V(0f, 1.78f, 0.02f), V(0.5f, 0.5f, 0.5f), null, 1f, 12, 8);                                     // helmet
            sk.Ball(visor, V(0f, 1.79f, 0.1f), V(0.4f, 0.36f, 0.38f), null, 1f, 12, 8);                                   // visor
            sk.Torus(pack, V(0f, 1.56f, 0.01f), 0.2f, 0.045f, null, 12, 5);                                               // neck ring
            foreach (float s in new[] { -1f, 1f })
            {
                // Arm: out from the shoulder, forearm forward; a glove.
                var arm = new[] { V(s * 0.28f, 1.46f, 0f), V(s * 0.58f, 1.3f, 0.06f), V(s * 0.7f, 1.08f, 0.34f) };
                sk.Sweep(suit, arm, new[] { K(0f, 0.12f), K(0.5f, 0.105f), K(1f, 0.095f) }, 8, Cap.Round, Cap.Round, 0.2f, true);
                sk.Torus(band, V(s * 0.5f, 1.35f, 0.04f), 0.115f, 0.022f, Rot(0f, 0f, s * 62f), 10, 4);
                sk.Ball(pack, arm[2] + V(0f, -0.06f, 0.07f), V(0.2f, 0.2f, 0.24f), null, 1f, 8, 5);
                // Leg: thigh forward, shin back; a boot.
                var leg = new[] { V(s * 0.14f, 0.92f, 0f), V(s * 0.18f, 0.52f, 0.2f), V(s * 0.2f, 0.12f, -0.02f) };
                sk.Sweep(suit, leg, new[] { K(0f, 0.15f), K(0.5f, 0.125f), K(1f, 0.11f) }, 8, Cap.Round, Cap.Round, 0.2f, true);
                sk.Torus(band, V(s * 0.19f, 0.36f, 0.12f), 0.13f, 0.022f, Rot(28f, 0f, 0f), 10, 4);
                sk.Ball(pack, leg[2] + V(0f, -0.05f, 0.09f), V(0.24f, 0.2f, 0.36f), null, 1f, 8, 5);
            }
            sk.Finish("Astronaut", false);
            SetLayer(root, layer);
        }

        // ---------------- Giant panda (Great Wall) ----------------

        /// <summary>
        /// A giant panda, about a metre and a half long: one round white body with the black band
        /// over the shoulders, a big round head with the black ears and drooping eye patches, four
        /// stout black legs that bend at the knee, and a little white tail. The body joint is at the
        /// hips, so the panda can rock back and sit on its haunches. Moved by <see cref="PandaWalker"/>.
        /// </summary>
        public static PandaWalker BuildPanda(Transform root, Material white, Material black, int layer)
        {
            const float thigh = 0.25f, shin = 0.2f;
            var body = Joint("Body", root, V(0f, 0.56f, -0.28f));
            var spineF = Joint("SpineF", body, V(0f, 0.02f, 0.46f));
            var neck = Joint("Neck", spineF, V(0f, 0.05f, 0.22f));
            var head = Joint("Head", neck, V(0f, 0f, 0.19f));
            var earL = Joint("EarL", head, V(-0.175f, 0.185f, -0.04f));
            var earR = Joint("EarR", head, V(0.175f, 0.185f, -0.04f));
            var tail = Joint("Tail", body, V(0f, 0.19f, -0.45f));
            var hips = new Transform[4];
            var knees = new Transform[4];
            for (int l = 0; l < 4; l++)
            {
                bool front = l < 2;
                float x = (l % 2 == 0 ? -1f : 1f) * 0.2f;
                hips[l] = Joint(front ? "Shoulder" : "Hip", front ? spineF : body, V(x, front ? -0.08f : -0.06f, front ? 0.02f : -0.12f));
                knees[l] = Joint("Knee", hips[l], V(0f, -thigh, 0f));
            }

            var sk = Sculpt.Begin(root, "Panda");

            // Rump to chest in one piece: white, with the black band over the shoulders.
            sk.Chain(new[] { At(body, 0f, 0.02f, -0.28f), At(body, 0f, 0.06f, 0.2f), At(spineF, 0f, 0.03f, 0f), At(spineF, 0f, 0.02f, 0.24f) }, new[]
            {
                E(0f, 0.25f, 0.25f, white), E(0.3f, 0.33f, 0.32f), E(1f, 0.38f, 0.37f), E(1.5f, 0.375f, 0.36f),
                E(1.5f, 0.38f, 0.365f, black), E(2f, 0.365f, 0.35f), E(2.6f, 0.32f, 0.31f),
                E(2.6f, 0.315f, 0.305f, white), E(3f, 0.22f, 0.23f),
            }, 14, Cap.Round, Cap.Round, 0.22f, 0.05f, null, new Vector2(1f, 1f), Vector3.right, Vector3.up);

            // A thick neck into a big round head with wide cheeks, and a short muzzle.
            sk.Chain(new[] { At(spineF, 0f, 0.04f, 0.1f), At(neck), At(head), At(head, 0f, -0.05f, 0.19f) }, new[]
            {
                E(0f, 0.27f, 0.28f, white), E(0.6f, 0.225f, 0.23f), E(1f, 0.215f, 0.215f), E(1.45f, 0.26f, 0.245f),
                E(2f, 0.3f, 0.27f), E(2.3f, 0.275f, 0.25f), E(2.55f, 0.19f, 0.175f), E(2.75f, 0.13f, 0.11f), E(3f, 0.095f, 0.085f),
            }, 14, Cap.None, Cap.Round, 0.08f, 0.04f, null, new Vector2(1f, 1f), Vector3.right, Vector3.up);
            sk.On(head);
            sk.Ball(black, V(0f, -0.02f, 0.262f), V(0.105f, 0.07f, 0.06f), null, 1f, 8, 5);                                       // nose
            foreach (float s in new[] { -1f, 1f })
            {
                // The eye patches lie on the slope of the face, drooping outward; a glint of an eye in each.
                sk.Ball(black, V(s * 0.135f, 0.064f, 0.1f), V(0.12f, 0.16f, 0.09f), Rot(0f, s * 52f, 0f) * Rot(0f, 0f, s * 24f), 1f, 8, 6);
                sk.Ball(white, V(s * 0.1665f, 0.07f, 0.125f), Vector3.one * 0.028f, null, 1f, 6, 4);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                sk.On(s < 0f ? earL : earR);
                sk.Ball(black, V(s * 0.03f, 0.075f, 0f), V(0.17f, 0.16f, 0.085f), null, 1f, 8, 6);
            }

            // Legs: stout, black, bending at the knee; a broad paw.
            for (int l = 0; l < 4; l++)
            {
                sk.Chain(new[] { At(hips[l], 0f, 0.1f, 0f), At(knees[l]), At(knees[l], 0f, -shin, 0f) }, new[]
                {
                    K(0f, 0.16f, black), K(0.5f, 0.15f), K(1f, 0.125f), K(1.6f, 0.11f), K(2f, 0.115f),
                }, 9, Cap.Round, Cap.Round, 0.07f, 0.05f, null, new Vector2(1f, 1f));
                sk.On(knees[l]);
                sk.Ball(black, V(0f, -shin + 0.015f, 0.035f), V(0.25f, 0.13f, 0.29f), null, 1f, 8, 5);
            }

            sk.On(tail);
            sk.Ball(white, V(0f, 0f, 0f), V(0.13f, 0.12f, 0.12f), null, 1f, 8, 5);
            sk.Finish("Panda", true);
            SetLayer(root, layer);

            var walk = root.gameObject.GetComponent<PandaWalker>();
            if (walk == null) walk = root.gameObject.AddComponent<PandaWalker>();
            walk.body = body; walk.spineF = spineF; walk.neck = neck; walk.head = head;
            walk.earL = earL; walk.earR = earR; walk.tail = tail; walk.hips = hips; walk.knees = knees;
            return walk;
        }

        // ---------------- Alebrijes (Día de los Muertos) ----------------

        /// <summary>
        /// An alebrije: a spirit animal painted in bright patterns, part one creature and part
        /// another. Six kinds: on the ground a horned jaguar, an antlered spirit dog and a
        /// long-eared rabbit with a unicorn's spike; in the air the same three on great feathered
        /// wings. Each is one flowing body (spine, neck, head and snout in a piece), legs that bend
        /// at the knee, a tail in four joints, and ears, horns and wings in a second and third
        /// pattern so no two parts match. Moved by <see cref="AlebrijeMover"/>.
        /// size = how big it is (1 = about 1.3 m long); it is put on the root, so the whole figure
        /// scales as one.
        /// </summary>
        public static void BuildAlebrije(Transform root, int kind, bool flying, float size, Material a, Material b, Material c, Material eye, int layer)
        {
            int animal = kind % 3;                 // 0 jaguar, 1 dog, 2 rabbit
            bool rabbit = animal == 2, dog = animal == 1;
            float legLen = rabbit ? 0.27f : 0.33f, girth = rabbit ? 1.12f : dog ? 0.86f : 1f;
            float stand = 0.08f + legLen * 2f;     // how high the body is carried

            // The whole figure is built life-size and the root carries its size, so every part grows together.
            // (Never scale a joint instead: a sculpted limb's thickness doesn't follow its joint's scale, which once
            // left the eyes, horns and wings hanging in the air beside a body too thin for them.)
            root.localScale = Vector3.one * size;
            var body = Joint("Body", root, V(0f, stand, 0f));
            var spineR = Joint("SpineR", body, V(0f, 0f, -0.04f));
            var spineF = Joint("SpineF", body, V(0f, 0f, 0.04f));
            var neck = Joint("Neck", spineF, V(0f, rabbit ? 0.12f : 0.17f, 0.4f));
            var head = Joint("Head", neck, V(0f, rabbit ? 0.16f : 0.22f, rabbit ? 0.1f : 0.16f));
            var tail = new Transform[4];
            tail[0] = Joint("Tail0", spineR, V(0f, 0.04f, -0.5f));
            float link = rabbit ? 0.05f : dog ? 0.15f : 0.2f;
            for (int k = 1; k < 4; k++) tail[k] = Joint($"Tail{k}", tail[k - 1], V(0f, 0.03f, -link));
            var hips = new Transform[4];
            var knees = new Transform[4];
            for (int l = 0; l < 4; l++)
            {
                bool front = l < 2;
                float x = (l % 2 == 0 ? -1f : 1f) * 0.11f * girth;   // (under the body: the top of each leg is inside it)
                hips[l] = Joint(front ? "Shoulder" : "Hip", front ? spineF : spineR, V(x, -0.08f, front ? 0.36f : -0.38f));
                knees[l] = Joint("Knee", hips[l], V(0f, -legLen, 0f));
            }
            // Ears root just inside the top of the head (the jaguar's ahead of its horns).
            float earZ = rabbit || dog ? -0.03f : 0.02f;
            var earL = Joint("EarL", head, V(-0.09f, 0.06f, earZ));
            var earR = Joint("EarR", head, V(0.09f, 0.06f, earZ));
            Transform wingL = null, wingR = null, tipL = null, tipR = null;
            const float span = 0.9f;
            if (flying)
            {
                // The wings root in the back, just under its surface, either side of the spine.
                wingL = Joint("WingL", spineF, V(-0.06f, 0.17f, 0.2f));
                wingR = Joint("WingR", spineF, V(0.06f, 0.17f, 0.2f));
                tipL = Joint("WingTipL", wingL, V(-span, 0f, 0f));
                tipR = Joint("WingTipR", wingR, V(span, 0f, 0f));
            }

            var sk = Sculpt.Begin(root, "Alebrije" + (flying ? "Fly" : "Run") + animal);

            // Rump to chest in one piece, bending in the middle (the gallop arches and stretches it).
            sk.Chain(new[] { At(spineR, 0f, 0.01f, -0.52f), At(spineF, 0f, 0f, -0.04f), At(spineF, 0f, 0.03f, 0.5f) }, new[]
            {
                E(0f, 0.07f * girth, 0.08f, a), E(0.4f, 0.16f * girth, 0.185f), E(1f, 0.145f * girth, 0.16f),
                E(1.6f, 0.17f * girth, 0.205f), E(2f, 0.1f * girth, 0.12f),
            }, 14, Cap.Round, Cap.Round, 0.15f, 0.04f, null, new Vector2(1f, 1.25f), Vector3.right, Vector3.up);

            // Neck, head and snout in one piece.
            float snout = rabbit ? 0.2f : dog ? 0.36f : 0.3f;
            var face = sk.Chain(new[] { At(spineF, 0f, 0.1f, 0.36f), At(neck), At(head), At(head, 0f, -0.04f, snout) }, new[]
            {
                E(0f, 0.11f * girth, 0.12f, a), E(0.7f, 0.085f, 0.09f), E(1.3f, 0.08f, 0.085f), E(1.8f, 0.097f, 0.1f),
                E(2.05f, 0.123f, 0.114f), E(2.35f, rabbit ? 0.12f : 0.115f, 0.105f), E(2.7f, dog ? 0.06f : 0.072f, 0.06f), E(3f, 0.04f, 0.036f),
            }, 12, Cap.None, Cap.Round, 0.06f, 0.03f, null, new Vector2(1f, 1.7f), Vector3.right, Vector3.up);
            sk.On(head);
            sk.Ball(c, V(0f, -0.035f, snout + 0.012f), V(0.062f, 0.046f, 0.05f), null, 1f, 8, 5);                 // nose
            // Glowing eyes set into the sides of the head: each sits on the head's own surface (wherever that is) and
            // moves with it, half sunk in, a pupil on top.
            float eyeAt = 2f + 0.09f / snout;
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Stud(face, eye, eyeAt, s * 62f, V(0.085f, 0.085f, 0.075f), -0.008f);
                sk.Stud(face, c, eyeAt, s * 62f, V(0.04f, 0.04f, 0.03f), 0.03f);
            }

            // Ears: a jaguar's round ones, a dog's tall pointed ones, a rabbit's long ones.
            foreach (float s in new[] { -1f, 1f })
            {
                sk.On(s < 0f ? earL : earR);
                float earLen = rabbit ? 0.52f : dog ? 0.3f : 0.15f, earWide = rabbit ? 0.037f : dog ? 0.042f : 0.05f;
                sk.Sweep(b, new[] { V(0f, -0.03f, 0f), V(s * 0.04f, earLen * 0.55f, -0.02f), V(s * (rabbit ? 0.05f : 0.09f), earLen, -0.05f) }, new[]
                {
                    E(0f, earWide * 0.8f, 0.018f), E(0.45f, earWide, 0.013f), E(0.85f, earWide * (rabbit ? 0.8f : 0.5f), 0.01f), E(1f, 0.006f, 0.004f),
                }, 8, Cap.Flat, Cap.Round, 0.04f, true, new Vector2(1f, 2.7f), Vector3.right, Vector3.forward);
            }
            // Horns, each rooted inside the top of the head: a ram's curling horns on the jaguar, antlers on the dog,
            // a unicorn's spike on the rabbit.
            sk.On(head);
            if (rabbit)
                sk.Sweep(c, new[] { V(0f, 0.08f, 0.08f), V(0f, 0.42f, 0.17f) }, new[] { K(0f, 0.024f), K(1f, 0.003f) },
                    8, Cap.Flat, Cap.Round, 0.05f, true, new Vector2(1f, 4.2f), Vector3.right, Vector3.forward);
            else
                foreach (float s in new[] { -1f, 1f })
                {
                    if (dog)
                    {
                        // Antlers: a main beam with three tines.
                        var beam = new[] { V(s * 0.05f, 0.085f, 0.02f), V(s * 0.13f, 0.3f, -0.02f), V(s * 0.19f, 0.5f, 0.02f) };
                        sk.Sweep(c, beam, new[] { K(0f, 0.018f), K(1f, 0.005f) }, 6, Cap.Flat, Cap.Round, 0.06f, true, new Vector2(1f, 4.2f), Vector3.right, Vector3.forward);
                        sk.Cyl(c, V(s * 0.09f, 0.2f, 0f), V(s * 0.11f, 0.3f, 0.14f), 0.011f, 0.003f, 5);
                        sk.Cyl(c, V(s * 0.14f, 0.34f, -0.01f), V(s * 0.26f, 0.44f, -0.04f), 0.01f, 0.003f, 5);
                        sk.Cyl(c, V(s * 0.16f, 0.41f, 0f), V(s * 0.16f, 0.52f, 0.12f), 0.009f, 0.0025f, 5);
                    }
                    else
                    {
                        // A ram's horn: out, back, down and round to the front.
                        var curl = Sculpt.Curve(4, V(s * 0.055f, 0.09f, -0.02f), V(s * 0.14f, 0.18f, -0.09f), V(s * 0.21f, 0.12f, -0.17f),
                            V(s * 0.235f, -0.02f, -0.13f), V(s * 0.22f, -0.09f, 0f), V(s * 0.21f, -0.03f, 0.07f));
                        sk.Sweep(c, curl, new[] { K(0f, 0.031f), K(0.5f, 0.024f), K(1f, 0.005f) }, 8, Cap.Flat, Cap.Round, 0.05f, true, new Vector2(1f, 4.2f));
                    }
                }

            // Legs: thigh and shin in one, bending at the knee; a broad paw.
            for (int l = 0; l < 4; l++)
            {
                bool front = l < 2;
                float thigh = (front ? 0.072f : rabbit ? 0.1f : 0.09f) * girth;
                sk.Chain(new[] { At(hips[l], 0f, 0.06f, 0f), At(knees[l]), At(knees[l], 0f, -legLen + 0.02f, 0f) }, new[]
                {
                    K(0f, thigh, b), K(0.6f, thigh * 0.85f), K(1f, 0.053f), K(1.6f, 0.041f), K(2f, 0.044f),
                }, 9, Cap.Round, Cap.Round, 0.05f, 0.04f, null, new Vector2(1f, 2f));
                sk.On(knees[l]);
                sk.Ball(c, V(0f, -legLen + 0.04f, 0.03f), V(0.13f, 0.085f, rabbit && !front ? 0.28f : 0.2f), null, 1f, 8, 5);
            }

            // The tail, rooted in the rump: a jaguar's long one with a plume at the end, a dog's curling up, a rabbit's pom.
            if (rabbit)
            {
                sk.On(tail[1]);
                sk.Ball(c, V(0f, 0.02f, -0.02f), Vector3.one * 0.2f, null, 1f, 10, 7);
            }
            else
            {
                sk.Chain(new[] { At(spineR, 0f, 0.03f, -0.44f), At(tail[0]), At(tail[1]), At(tail[2]), At(tail[3]), At(tail[3], 0f, 0.03f, -link) }, new[]
                {
                    K(0f, 0.05f, b), K(1f, 0.043f), K(3f, 0.034f), K(4.4f, 0.028f), K(5f, 0.02f),
                }, 8, Cap.None, Cap.Round, 0.05f, 0.04f, null, new Vector2(1f, 2.7f));
                sk.On(tail[3]);
                sk.Ball(c, V(0f, 0.04f, -link - 0.06f), dog ? V(0.11f, 0.11f, 0.17f) : V(0.16f, 0.18f, 0.3f), null, 1f, 10, 7);   // the plume
            }

            // Great feathered wings: an arm to the wrist, then a hand that fans out; feather tips scallop the back edge.
            if (flying)
                foreach (float s in new[] { -1f, 1f })
                {
                    sk.On(s < 0f ? wingL : wingR);
                    sk.Cyl(c, V(0f, 0f, 0.02f), V(s * span, 0f, 0.02f), 0.03f, 0.021f, 7, 0f, Cap.Round, Cap.Round);
                    sk.Grid(b, 10, 5, (u, t) =>
                    {
                        float chord = Mathf.Lerp(0.5f, 0.66f, u) + 0.05f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 5f)) * t;
                        return V(s * span * u, 0.05f * Mathf.Sin(t * Mathf.PI) * (1f - 0.3f * u) - 0.03f * t, 0.04f - chord * t);
                    }, false, true);
                    sk.On(s < 0f ? tipL : tipR);
                    float Reach(float u) => Mathf.Lerp(0.66f, 0.95f, Mathf.Sin(u * Mathf.PI * 0.5f));
                    sk.Cyl(c, V(0f, 0f, 0.02f), V(s * 0.9f, 0f, 0.0f), 0.021f, 0.007f, 6, 0f, Cap.Round, Cap.Round);
                    sk.Grid(b, 14, 5, (u, t) =>
                    {
                        float ang = u * 92f * Mathf.Deg2Rad;
                        float r = (Reach(u) + 0.07f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 7f))) * t;   // seven long feathers
                        return V(s * Mathf.Sin(ang) * r, 0.05f * Mathf.Sin(t * Mathf.PI) * (1f - u * 0.5f) - 0.03f * t * (1f - u), 0.02f - Mathf.Cos(ang) * r);
                    }, false, true);
                }
            sk.Finish("Alebrije", false);
            SetLayer(root, layer);

            var mover = root.gameObject.GetComponent<AlebrijeMover>();
            if (mover == null) mover = root.gameObject.AddComponent<AlebrijeMover>();
            mover.flying = flying;
            mover.hops = rabbit;
            mover.size = size;
            mover.body = body; mover.spineF = spineF; mover.spineR = spineR; mover.neck = neck; mover.head = head;
            mover.tail = tail; mover.hips = hips; mover.knees = knees; mover.earL = earL; mover.earR = earR;
            mover.wingL = wingL; mover.wingR = wingR; mover.tipL = tipL; mover.tipR = tipR;
            mover.stride = (rabbit ? 1.5f : 2.3f) * size;
            mover.tailLift = rabbit ? 0f : dog ? 34f : 14f;
        }
    }
}
