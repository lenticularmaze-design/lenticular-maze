using UnityEngine;

namespace Lenticular
{
    // Shorthand and shared anatomy for the sculpted runners (see Sculpt): joints, cross-section
    // keys, heads, hands and shoes. Everything faces +Z; the figure's right is +X.
    public static partial class RunnerLibrary
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Quaternion Rot(float x, float y, float z) => Quaternion.Euler(x, y, z);

        /// <summary>A round cross-section of radius r at u.</summary>
        static Key K(float u, float r, Material m = null) => new Key(u, r, r, m);
        /// <summary>An oval cross-section at u: rx half-wide, rz half-deep; ox/oz shift its centre; n squares it off (2 = oval).</summary>
        static Key E(float u, float rx, float rz, Material m = null, float ox = 0f, float oz = 0f, float n = 2f) => new Key(u, rx, rz, m, ox, oz, n);
        static Jt At(Transform b, float x = 0f, float y = 0f, float z = 0f) => new Jt(b, new Vector3(x, y, z));
        static Row Rw(float u, float a, float b) => new Row(u, a, b);

        static Transform Joint(string name, Transform parent, Vector3 pos, Quaternion? rot = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            if (rot.HasValue) t.localRotation = rot.Value;
            return t;
        }

        /// <summary>
        /// A head on the current joint: one smooth form from chin to crown, centred at c. jaw and
        /// chin set how wide the lower face is (a heavy jaw is near 0.9, a narrow chin near 0.25);
        /// thrust pushes the lower face forward.
        /// </summary>
        static Surface Skull(Sculpt sk, Material skin, Vector3 c, Vector3 size, float jaw = 0.76f, float chin = 0.4f, float thrust = 0.1f, int segs = 16)
        {
            float w = size.x * 0.5f, d = size.z * 0.5f, h = size.y;
            return sk.Sweep(skin, new[] { c - Vector3.up * (h * 0.43f), c + Vector3.up * (h * 0.465f) }, new[]
            {
                E(0f, w * chin, d * chin * 1.1f, null, 0f, d * thrust * 2.4f),
                E(0.17f, w * jaw, d * 0.8f, null, 0f, d * thrust * 1.3f),
                E(0.42f, w * 0.97f, d * 0.97f, null, 0f, d * thrust * 0.5f),
                E(0.64f, w, d, null, 0f, 0f),
                E(0.84f, w * 0.88f, d * 0.92f, null, 0f, -d * 0.04f),
                E(0.95f, w * 0.62f, d * 0.67f, null, 0f, -d * 0.05f),
                E(1f, w * 0.3f, d * 0.33f, null, 0f, -d * 0.06f),
            }, segs, Cap.Round, Cap.Round, 0.022f, true, default, Vector3.right, Vector3.forward, h * 0.07f, h * 0.035f);
        }

        /// <summary>
        /// An arm as one piece of skin from the shoulder to the fingertips. "sleeve" shapes it from
        /// the shoulder (u = 0) through the elbow (1) to the wrist (2); the hand carries on from
        /// there (an open hand held flat to the body, or a fist).
        /// </summary>
        static Surface Arm(Sculpt sk, Transform shoulder, Transform elbow, Transform hand, Key[] sleeve, Material handMat,
            float handLen = 0.115f, float handWide = 0.044f, float handThick = 0.02f, bool fist = false, int segs = 12, Vector2 uv = default)
        {
            var keys = new Key[sleeve.Length + 4];
            sleeve.CopyTo(keys, 0);
            int k = sleeve.Length;
            float w = handWide, t = handThick;
            if (fist)
            {
                keys[k] = E(2.22f, w * 0.9f, w * 0.95f, handMat);
                keys[k + 1] = E(2.55f, w, w * 1.08f);
                keys[k + 2] = E(2.85f, w * 0.92f, w);
                keys[k + 3] = E(3f, w * 0.7f, w * 0.78f);
            }
            else
            {
                keys[k] = E(2.2f, t * 0.95f, w * 0.78f, handMat);
                keys[k + 1] = E(2.48f, t, w);
                keys[k + 2] = E(2.8f, t * 0.8f, w * 0.86f);
                keys[k + 3] = E(3f, t * 0.6f, w * 0.62f);
            }
            var surf = sk.Chain(new[] { At(shoulder), At(elbow), At(hand), At(hand, 0f, -handLen, 0f) }, keys, segs, Cap.Round, Cap.Round, 0.045f, 0.035f, null, uv,
                capLenB: fist ? w * 0.5f : t * 0.9f);
            // The thumb, lying along the front edge of the hand.
            sk.On(hand);
            if (fist) sk.Ball(handMat, V(0f, -handLen * 0.45f, w * 0.95f), V(w * 0.75f, handLen * 0.55f, w * 0.7f), Rot(12f, 0f, 0f), 1f, 10, 6);
            else sk.Ball(handMat, V(0f, -handLen * 0.4f, w * 0.92f), V(t * 1.25f, handLen * 0.5f, t * 1.5f), Rot(-22f, 0f, 0f), 1f, 10, 6);
            return surf;
        }

        /// <summary>
        /// A shoe on the current joint, pointing +Z: "heel" is the back of the heel at ground level.
        /// One smooth upper (tallest at the ankle, low at the toe) on a thin sole.
        /// </summary>
        static Surface Shoe(Sculpt sk, Material upper, Material sole, Vector3 heel, float length, float width, float height, float toe = 0.52f, float soleThick = 0.014f, float heelBlock = 0.016f)
        {
            float w = width * 0.5f, h = height * 0.5f;
            float capA = 0.014f, capB = w * 0.6f;
            var a = heel + V(0f, soleThick, capA);
            var b = heel + V(0f, soleThick, length - capB);
            var surf = sk.Sweep(upper, new[] { a, b }, new[]
            {
                E(0f, w * 0.78f, h * 0.86f, null, 0f, h * 0.86f, 2.7f),
                E(0.2f, w * 0.96f, h, null, 0f, h, 2.7f),
                E(0.48f, w, h * 0.8f, null, 0f, h * 0.8f, 2.7f),
                E(0.8f, w * 0.95f, h * toe, null, 0f, h * toe, 2.6f),
                E(1f, w * 0.72f, h * toe * 0.82f, null, 0f, h * toe * 0.82f, 2.4f),
            }, 12, Cap.Round, Cap.Round, 0.03f, true, default, Vector3.right, Vector3.up, capA, capB);
            // The sole: a touch wider than the upper, flat to the ground.
            float s = soleThick * 0.5f;
            sk.Sweep(sole, new[] { heel + V(0f, s, capA), heel + V(0f, s, length - capB) }, new[]
            {
                E(0f, w * 0.8f + 0.003f, s, null, 0f, 0f, 3.2f),
                E(0.2f, w * 0.98f + 0.003f, s, null, 0f, 0f, 3.2f),
                E(0.48f, w + 0.004f, s, null, 0f, 0f, 3.2f),
                E(0.8f, w * 0.96f + 0.004f, s, null, 0f, 0f, 3.2f),
                E(1f, w * 0.74f + 0.003f, s, null, 0f, 0f, 3.2f),
            }, 12, Cap.Round, Cap.Round, 0.04f, true, default, Vector3.right, Vector3.up, capA + 0.002f, capB + 0.003f);
            if (heelBlock > 0f) // the heel: a block under the back of the sole
                sk.Box(sole, heel + V(0f, (soleThick + heelBlock * 0.4f) * 0.5f, length * 0.15f), V(width * 0.9f, soleThick + heelBlock * 0.4f, length * 0.27f), 0.005f);
            return surf;
        }

        /// <summary>A pair of simple eyes with brows on the current joint (the head).</summary>
        static void Eyes(Sculpt sk, Material eye, Material brow, float y, float z, float apart, Vector3 size, float browTilt = 8f, float browLift = 0.028f, float browWide = 0.046f)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                sk.Ball(eye, V(s * apart, y, z), size, null, 1f, 10, 6);
                if (brow != null)
                    sk.Box(brow, V(s * apart, y + browLift, z + 0.003f), V(browWide, 0.011f, 0.014f), 0.004f, Rot(0f, s * 12f, s * browTilt), 1);
            }
        }

        /// <summary>A band right round a limb or body, from u0 to u1 (a belt, a cuff, a strap, a stripe).</summary>
        static void Band(Sculpt sk, Surface surf, Material mat, float u0, float u1, float lift = 0.005f)
            => sk.Panel(surf, mat, lift, new[] { Rw(u0, -180f, 180f), Rw(u1, -180f, 180f) });

        /// <summary>A patch on a limb or body: centred at (u, deg), "wide" degrees across and "tall" in u.</summary>
        static void Patch(Sculpt sk, Surface surf, Material mat, float u, float deg, float wide, float tall, float lift = 0.004f)
            => sk.Panel(surf, mat, lift, new[] { Rw(u - tall * 0.5f, deg - wide * 0.5f, deg + wide * 0.5f), Rw(u + tall * 0.5f, deg - wide * 0.5f, deg + wide * 0.5f) });

        /// <summary>
        /// The seat of a pair of trousers (or shorts): below the hips the cloth belongs to the legs,
        /// each side moving with its thigh, so the seat and the legs stride as one garment.
        /// </summary>
        static Skirt Seat(Rig g, float from = 0.5f, float to = 0.12f) => new Skirt(g.hipL, g.hipR, from, to, 1f);

        /// <summary>The joints every two-legged figure shares (named as the animators and the old models had them).</summary>
        struct Rig
        {
            public Transform hips, torso, head, shoulderL, shoulderR, elbowL, elbowR, handL, handR, hipL, hipR, kneeL, kneeR;
        }

        /// <summary>
        /// Make a figure's joints: hips at hipsY; the torso joint torsoUp above them; the head joint
        /// headUp above that; shoulders (±shoulderX, shoulderUp) from the torso joint, with upper
        /// arm and forearm lengths; hip joints (±hipX, -hipDown) from the hips, with the thigh's length.
        /// </summary>
        static Rig MakeRig(Transform root, float hipsY, float torsoUp, float headUp, float shoulderX, float shoulderUp, float upperArm, float foreArm,
            float hipX, float hipDown, float thigh, float headZ = 0f)
        {
            var r = new Rig();
            r.hips = Joint("Hips", root, V(0f, hipsY, 0f));
            r.torso = Joint("Torso", r.hips, V(0f, torsoUp, 0f));
            r.head = Joint("Head", r.torso, V(0f, headUp, headZ));
            r.shoulderL = Joint("ShoulderL", r.torso, V(-shoulderX, shoulderUp, 0f));
            r.shoulderR = Joint("ShoulderR", r.torso, V(shoulderX, shoulderUp, 0f));
            r.elbowL = Joint("ElbowL", r.shoulderL, V(0f, -upperArm, 0f));
            r.elbowR = Joint("ElbowR", r.shoulderR, V(0f, -upperArm, 0f));
            r.handL = Joint("HandL", r.elbowL, V(0f, -foreArm, 0f));
            r.handR = Joint("HandR", r.elbowR, V(0f, -foreArm, 0f));
            r.hipL = Joint("HipL", r.hips, V(-hipX, -hipDown, 0f));
            r.hipR = Joint("HipR", r.hips, V(hipX, -hipDown, 0f));
            r.kneeL = Joint("KneeL", r.hipL, V(0f, -thigh, 0f));
            r.kneeR = Joint("KneeR", r.hipR, V(0f, -thigh, 0f));
            return r;
        }
    }
}
