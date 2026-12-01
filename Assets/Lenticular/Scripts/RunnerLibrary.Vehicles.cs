using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The sculpted vehicles and the Classic. Each is one mesh (see Sculpt): bodywork swept into
    // smooth, tapered shells with rounded edges, and every moving part (a wheel, a turret, an
    // arm) bound to its own joint.
    public static partial class RunnerLibrary
    {
        // ---------------- Classic ----------------

        /// <summary>A smooth white capsule with a dark visor set into the curve of its face.</summary>
        static void BuildClassic(Transform root, Shader lit)
        {
            var body = Lit(lit, new Color(0.92f, 0.92f, 0.95f), 0.3f);
            var visor = Lit(lit, new Color(0.08f, 0.08f, 0.12f), 0.6f);
            var sk = Sculpt.Begin(root, "Classic");
            const float R = 0.4f, H = 1.8f;
            const int n = 8;
            float y0 = R - R * Mathf.Cos(Mathf.PI * 0.5f / n), span = H - 2f * y0;
            var keys = new List<Key>();
            for (int i = 1; i <= n; i++) { float a = i / (float)n * Mathf.PI * 0.5f; keys.Add(K((R - R * Mathf.Cos(a) - y0) / span, R * Mathf.Sin(a))); }
            for (int i = n; i >= 1; i--) { float a = i / (float)n * Mathf.PI * 0.5f; keys.Add(K((H - R + R * Mathf.Cos(a) - y0) / span, R * Mathf.Sin(a))); }
            var shell = sk.Sweep(body, new[] { V(0f, y0, 0f), V(0f, H - y0, 0f) }, keys.ToArray(), 28, Cap.Round, Cap.Round, 0.06f, true, default, Vector3.right, Vector3.forward, y0, y0);
            sk.Panel(shell, visor, 0.012f, new[] { Rw((1.37f - y0) / span, -40f, 40f), Rw((1.45f - y0) / span, -41f, 41f), Rw((1.53f - y0) / span, -38f, 38f) });
            sk.Finish();
        }

        // ---------------- Shared: wheels and tracks ----------------

        /// <summary>
        /// A wheel on the current joint, turning about "axis" through the joint: a tyre with rounded
        /// shoulders round a hub that stands a little proud of both faces, with bolts (so the turning shows).
        /// </summary>
        static void Wheel(Sculpt sk, Material tyre, Material hub, Material bolt, float radius, float width, float hubRadius, Vector3 axis, int bolts = 5, Material band = null)
        {
            Vector3 a = -axis * (width * 0.5f), b = axis * (width * 0.5f);
            float sh = Mathf.Min(radius * 0.2f, width * 0.3f), su = sh / width;
            sk.Sweep(tyre, new[] { a, b }, new[] { K(0f, radius - sh), K(su, radius), K(1f - su, radius), K(1f, radius - sh) }, 20, Cap.Flat, Cap.Flat, 0.02f);
            sk.Cyl(hub, a - axis * 0.006f, b + axis * 0.006f, hubRadius, -1f, 16, 0.006f);
            var p1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var p2 = Vector3.Cross(axis, p1);
            foreach (float s in new[] { -1f, 1f })
            {
                var face = axis * (s * (width * 0.5f + 0.006f));
                for (int k = 0; k < bolts; k++)
                {
                    float an = k / (float)bolts * Mathf.PI * 2f;
                    sk.Ball(bolt, face + (p1 * Mathf.Cos(an) + p2 * Mathf.Sin(an)) * (hubRadius * 0.58f), Vector3.one * (hubRadius * 0.3f), null, 1f, 6, 4);
                }
                sk.Ball(bolt, face, Vector3.one * (hubRadius * 0.42f), null, 1f, 8, 4);
                if (band != null) sk.Torus(band, axis * (s * (width * 0.5f - 0.001f)), (radius - sh) * 0.9f, 0.005f, Quaternion.FromToRotation(Vector3.up, axis), 24, 4);
            }
        }

        /// <summary>
        /// A track on the current joint: one endless belt of links running round the wheels (along
        /// the top to the back, down round the back, forward along the ground and up round the
        /// front), at x, between "low" and "top", its straight runs "run" long. The belt's texture
        /// runs with its travel, so scrolling that one material turns the whole loop.
        /// </summary>
        static void Track(Sculpt sk, Material belt, Material inner, float x, float width, float low, float top, float run, out float perimeter)
        {
            float r = (top - low) * 0.5f, cy = (low + top) * 0.5f;
            const float thick = 0.022f;
            float per = 2f * run + 2f * Mathf.PI * r;
            perimeter = per;
            Vector3 Loop(float s, float rad, float px)
            {
                float d = Mathf.Repeat(s, 1f) * per;
                if (d < run) return V(px, cy + rad, run * 0.5f - d);
                d -= run;
                if (d < Mathf.PI * r) { float a = d / r; return V(px, cy + Mathf.Cos(a) * rad, -run * 0.5f - Mathf.Sin(a) * rad); }
                d -= Mathf.PI * r;
                if (d < run) return V(px, cy - rad, -run * 0.5f + d);
                d -= run;
                float b = d / r;
                return V(px, cy - Mathf.Cos(b) * rad, run * 0.5f + Mathf.Sin(b) * rad);
            }
            float x0 = x - width * 0.5f, x1 = x + width * 0.5f;
            sk.Grid(belt, 48, 1, (s, t) => Loop(s, r, Mathf.Lerp(x0, x1, t)), true, false, true);            // the links, outside
            sk.Grid(inner, 48, 1, (s, t) => Loop(s, r - thick, Mathf.Lerp(x0, x1, t)), true);                // the belt's inside
            sk.Grid(inner, 48, 1, (s, t) => Loop(s, Mathf.Lerp(r - thick, r, t), x0), true, false, true);    // and its two edges
            sk.Grid(inner, 48, 1, (s, t) => Loop(s, Mathf.Lerp(r - thick, r, t), x1), true);
        }

        static Material TreadBelt(Shader lit, float links)
        {
            var m = Lit(lit, Color.white, 0.45f);
            m.SetTexture("_BaseMap", TreadTexture());
            m.SetTextureScale("_BaseMap", new Vector2(links, 1f));
            m.SetFloat("_Metallic", 0.55f);
            return m;
        }

        // ---------------- Race Car (Raceway theme) ----------------

        /// <summary>
        /// A Formula 1 style car: a long tapering nose with a wide front wing, a slim tub with
        /// sculpted sidepods, the driver's helmet in the cockpit under the halo, an airbox and
        /// engine cover sweeping back under a shark fin to a tall rear wing, and four fat slick
        /// tyres on wishbones. Red with white stripes over carbon black.
        /// <see cref="RaceCarAnimator"/> rolls the wheels, drifts it through turns (pivoting on the
        /// front axle) and lights up the rear tyres in burnouts with smoke.
        /// </summary>
        static void BuildRaceCar(Transform root, Shader lit)
        {
            var red = Lit(lit, new Color(0.82f, 0.04f, 0.06f), 0.75f);
            var white = Lit(lit, new Color(0.94f, 0.94f, 0.95f), 0.7f);
            var carbon = Lit(lit, new Color(0.06f, 0.06f, 0.07f), 0.55f);
            var tyre = Lit(lit, new Color(0.05f, 0.05f, 0.05f), 0.25f);
            var rim = Lit(lit, new Color(0.62f, 0.64f, 0.68f), 0.85f);
            rim.SetFloat("_Metallic", 0.9f);
            var helmet = Lit(lit, new Color(1f, 0.82f, 0.1f), 0.85f);
            var visor = Lit(lit, new Color(0.05f, 0.05f, 0.08f), 0.95f);
            var halo = Lit(lit, new Color(0.15f, 0.15f, 0.17f), 0.7f);
            var lamp = Lit(lit, new Color(1f, 0.1f, 0.08f), 0.6f, new Color(1.2f, 0.08f, 0.05f));

            const float frontAxle = 0.8f, rearAxle = -0.75f;
            // The chassis pivots on the front axle (so the rear swings out in a drift).
            var chassis = Joint("Chassis", root, V(0f, 0f, frontAxle));
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z - frontAxle); // car-space position in chassis space
            var sk = Sculpt.Begin(root, "RaceCar");
            sk.On(chassis);

            // The floor: a flat carbon tray, waisted toward the nose.
            sk.Sweep(carbon, new[] { P(0f, 0.115f, -1.1f), P(0f, 0.115f, 0.95f) }, new[]
            {
                E(0f, 0.37f, 0.02f, null, 0f, 0f, 6f), E(0.2f, 0.41f, 0.02f, null, 0f, 0f, 6f), E(0.72f, 0.39f, 0.02f, null, 0f, 0f, 6f), E(1f, 0.14f, 0.02f, null, 0f, 0f, 6f),
            }, 16, Cap.Flat, Cap.Flat, 0.2f, true, default, Vector3.right, Vector3.up);
            // The tub and nose: one shell from behind the cockpit to the tip, tapering and dropping to the front wing.
            var tub = sk.Sweep(red, new[] { P(0f, 0.32f, -0.45f), P(0f, 0.32f, 1.44f) }, new[]
            {
                E(0f, 0.19f, 0.14f, null, 0f, 0f, 3.2f), E(0.28f, 0.22f, 0.156f, null, 0f, 0f, 3.2f), E(0.52f, 0.17f, 0.125f, null, 0f, -0.012f, 3f),
                E(0.8f, 0.1f, 0.075f, null, 0f, -0.055f, 2.8f), E(1f, 0.058f, 0.036f, null, 0f, -0.105f, 2.6f),
            }, 18, Cap.Round, Cap.Round, 0.07f, true, default, Vector3.right, Vector3.up, 0.04f, 0.05f);
            sk.Panel(tub, white, 0.003f, new[] { Rw(0.5f, -13f, 13f), Rw(0.99f, -17f, 17f) });                    // nose stripe
            sk.Panel(tub, carbon, 0.003f, new[] { Rw(0.2f, -24f, 24f), Rw(0.26f, -34f, 34f), Rw(0.4f, -34f, 34f), Rw(0.47f, -18f, 18f) }); // the cockpit opening

            // Sidepods (a dark intake at the front, narrowing to the rear), and the engine cover:
            // an airbox over the driver's head sweeping down to the tail, under a shark fin.
            foreach (float side in new[] { -1f, 1f })
            {
                sk.Sweep(red, new[] { P(side * 0.37f, 0.27f, 0.3f), P(side * 0.31f, 0.26f, -0.82f) }, new[]
                {
                    E(0f, 0.11f, 0.1f, carbon, 0f, 0f, 3.6f), E(0.03f, 0.126f, 0.116f, red, 0f, 0f, 3.6f), E(0.4f, 0.13f, 0.12f, null, 0f, 0f, 3.4f),
                    E(0.8f, 0.095f, 0.09f, null, 0f, -0.01f, 3f), E(1f, 0.045f, 0.05f, null, 0f, -0.02f, 2.6f),
                }, 14, Cap.Flat, Cap.Round, 0.08f, true, default, Vector3.right, Vector3.up, 0f, 0.04f);
                sk.Box(carbon, P(side * 0.2f, 0.615f, 0.39f), V(0.014f, 0.03f, 0.07f), 0.004f, Rot(0f, side * 20f, 0f), 1);    // mirror stalk
                sk.Box(carbon, P(side * 0.245f, 0.632f, 0.385f), V(0.09f, 0.045f, 0.03f), 0.012f, null, 2);        // mirror
            }
            var cover = sk.Sweep(red, new[] { P(0f, 0.5f, 0f), P(0f, 0.36f, -1.02f) }, new[]
            {
                E(0f, 0.082f, 0.105f, carbon, 0f, 0.1f, 3f), E(0.035f, 0.094f, 0.118f, red, 0f, 0.1f, 3f), E(0.3f, 0.165f, 0.17f, null, 0f, 0.02f, 3f),
                E(0.7f, 0.13f, 0.12f, null, 0f, 0f, 2.8f), E(1f, 0.045f, 0.05f, null, 0f, 0f, 2.6f),
            }, 16, Cap.Flat, Cap.Round, 0.07f, true, default, Vector3.right, Vector3.up, 0f, 0.04f);
            sk.Panel(cover, white, 0.003f, new[] { Rw(0.1f, -14f, 14f), Rw(0.95f, -20f, 20f) });
            sk.Slab(red, new[] { new Vector2(0.28f, 0.6f), new Vector2(0.92f, 0.44f), new Vector2(0.92f, 0.72f), new Vector2(0.5f, 0.72f) }, 0.008f, P(0f, 0f, 0f), Rot(0f, 90f, 0f));   // shark fin
            sk.Box(lamp, P(0f, 0.3f, -1.07f), V(0.06f, 0.09f, 0.03f), 0.01f, null, 1);                            // rain light

            // The driver's helmet in the cockpit, under the halo.
            sk.Ball(helmet, P(0f, 0.56f, 0.17f), V(0.21f, 0.22f, 0.24f), null, 1f, 16, 10);
            sk.Ball(visor, P(0f, 0.568f, 0.2f), V(0.2f, 0.085f, 0.205f), null, 0.85f, 14, 6);
            sk.Box(carbon, P(0f, 0.53f, -0.02f), V(0.26f, 0.13f, 0.16f), 0.04f, null, 2);                         // headrest
            sk.Sweep(halo, Sculpt.Curve(5, P(-0.165f, 0.56f, 0.02f), P(-0.175f, 0.655f, 0.2f), P(-0.11f, 0.68f, 0.4f), P(0f, 0.68f, 0.475f), P(0.11f, 0.68f, 0.4f), P(0.175f, 0.655f, 0.2f), P(0.165f, 0.56f, 0.02f)),
                new[] { K(0f, 0.02f), K(1f, 0.02f) }, 8, Cap.Round, Cap.Round, 0.03f);
            sk.Cyl(halo, P(0f, 0.68f, 0.475f), P(0f, 0.47f, 0.53f), 0.019f, -1f, 8);                               // its front pillar

            // Front wing with endplates; rear wing on a pylon, with endplates and a flap.
            sk.Box(carbon, P(0f, 0.1f, 1.39f), V(1.14f, 0.026f, 0.27f), 0.01f, null, 2);
            sk.Box(white, P(0f, 0.146f, 1.31f), V(1.02f, 0.02f, 0.13f), 0.008f, Rot(-13f, 0f, 0f), 2);
            foreach (float side in new[] { -1f, 1f })
            {
                sk.Box(red, P(side * 0.565f, 0.16f, 1.37f), V(0.022f, 0.15f, 0.32f), 0.009f, null, 2);
                sk.Box(carbon, P(side * 0.06f, 0.15f, 1.37f), V(0.016f, 0.1f, 0.1f), 0.005f, null, 1);            // the wing's pylons under the nose
                sk.Box(white, P(side * 0.445f, 0.72f, -0.95f), V(0.022f, 0.4f, 0.38f), 0.01f, null, 2);            // rear endplates
            }
            sk.Box(carbon, P(0f, 0.6f, -0.92f), V(0.045f, 0.36f, 0.1f), 0.012f, null, 2);                         // pylon
            sk.Box(carbon, P(0f, 0.8f, -0.95f), V(0.88f, 0.03f, 0.25f), 0.012f, Rot(-5f, 0f, 0f), 2);              // main plane
            sk.Box(red, P(0f, 0.878f, -1.0f), V(0.88f, 0.022f, 0.14f), 0.009f, Rot(-26f, 0f, 0f), 2);              // flap

            // Wishbones out to the wheels.
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -0.07f, 0.07f })
                {
                    sk.Cyl(carbon, P(side * 0.14f, 0.33f, frontAxle + z), P(side * 0.48f, 0.29f, frontAxle), 0.011f, -1f, 6);
                    sk.Cyl(carbon, P(side * 0.14f, 0.2f, frontAxle + z), P(side * 0.48f, 0.19f, frontAxle), 0.011f, -1f, 6);
                    sk.Cyl(carbon, P(side * 0.12f, 0.36f, rearAxle + z * 1.6f), P(side * 0.44f, 0.32f, rearAxle), 0.012f, -1f, 6);
                    sk.Cyl(carbon, P(side * 0.12f, 0.2f, rearAxle + z * 1.6f), P(side * 0.44f, 0.2f, rearAxle), 0.012f, -1f, 6);
                }
            }

            // Wheels: a pivot per wheel (rolls about X); the front pair also steer.
            const float rf = 0.24f, rr = 0.27f;
            Transform MakeWheel(string name, Transform parent, Vector3 pos, float radius, float width)
            {
                var spin = Joint(name, parent, pos);
                sk.On(spin);
                Wheel(sk, tyre, rim, carbon, radius, width, radius * 0.58f, Vector3.right, 5, helmet);
                return spin;
            }
            var steerL = Joint("SteerL", chassis, P(-0.56f, rf, frontAxle));
            var steerR = Joint("SteerR", chassis, P(0.56f, rf, frontAxle));
            var wheelFL = MakeWheel("WheelFL", steerL, Vector3.zero, rf, 0.2f);
            var wheelFR = MakeWheel("WheelFR", steerR, Vector3.zero, rf, 0.2f);
            var wheelRL = MakeWheel("WheelRL", chassis, P(-0.55f, rr, rearAxle), rr, 0.26f);
            var wheelRR = MakeWheel("WheelRR", chassis, P(0.55f, rr, rearAxle), rr, 0.26f);
            sk.Finish();

            var anim = root.gameObject.AddComponent<RaceCarAnimator>();
            anim.chassis = chassis;
            anim.wheelFL = wheelFL; anim.wheelFR = wheelFR; anim.wheelRL = wheelRL; anim.wheelRR = wheelRR;
            anim.steerL = steerL; anim.steerR = steerR;
            anim.frontRadius = rf; anim.rearRadius = rr;
            anim.rearLeftTyre = P(-0.55f, 0.05f, rearAxle - 0.1f);
            anim.rearRightTyre = P(0.55f, 0.05f, rearAxle - 0.1f);
            anim.smokeMaterial = SmokeMaterial(lit);
        }

        // ---------------- Tank (Battlefield theme) ----------------

        /// <summary>
        /// A small main battle tank in olive camouflage: a hull with a sloped front plate, fenders
        /// over two endless tracks, five road wheels a side plus drive sprockets and idlers, an
        /// engine grille, and a rounded turret with a gun mantlet, a commander's cupola, smoke
        /// launchers, a whip antenna and a long gun with a fume extractor and muzzle brake. Kept
        /// small (the gun reaches about 0.8 m from the centre, the walls are 1.35 m away) so the
        /// gun never touches a wall, whichever way it points. <see cref="TankAnimator"/> runs the
        /// treads, pivots, hull rocking and the turret's sweeps.
        /// </summary>
        static void BuildTank(Transform root, Shader lit)
        {
            var camo = Lit(lit, Color.white, 0.25f);
            camo.SetTexture("_BaseMap", CamoTexture());
            var olive = Lit(lit, new Color(0.33f, 0.37f, 0.22f), 0.25f);
            var dark = Lit(lit, new Color(0.12f, 0.13f, 0.1f), 0.3f);
            var steel = Lit(lit, new Color(0.3f, 0.3f, 0.29f), 0.5f);
            var rubber = Lit(lit, new Color(0.08f, 0.08f, 0.08f), 0.2f);
            var lamp = Lit(lit, new Color(0.95f, 0.92f, 0.8f), 0.8f, new Color(0.6f, 0.58f, 0.5f));

            // The hull pivots about a point low in the middle (so it squats, nods and rocks).
            var hull = Joint("Hull", root, V(0f, 0.05f, 0f));
            const float trackX = 0.36f, trackLen = 1.1f, trackW = 0.17f, endR = 0.11f, runLen = trackLen - 2f * endR, low = 0.025f, top = 0.245f;
            float perimeter = 2f * runLen + 2f * Mathf.PI * endR, perMetre = 11f / runLen;
            var beltL = TreadBelt(lit, Mathf.Round(perimeter * perMetre));
            var beltR = TreadBelt(lit, Mathf.Round(perimeter * perMetre));
            var sk = Sculpt.Begin(root, "Tank");
            var cloth = new Vector2(3f, 2.2f);

            // Tracks: an endless belt of steel links a side, round five rubber-tyred road wheels,
            // the drive sprocket at the back and the idler at the front; a fender over each.
            var wheelsL = new Transform[7];
            var wheelsR = new Transform[7];
            foreach (float side in new[] { -1f, 1f })
            {
                bool left = side < 0;
                float x = side * trackX;
                var wheels = left ? wheelsL : wheelsR;
                sk.On(hull);
                Track(sk, left ? beltL : beltR, steel, x, trackW, low, top, runLen, out _);
                sk.Box(camo, V(x, 0.272f, 0f), V(0.215f, 0.028f, trackLen + 0.1f), 0.01f, null, 2, 2.2f);
                sk.Box(camo, V(x, 0.246f, 0.63f), V(0.215f, 0.026f, 0.11f), 0.01f, Rot(34f, 0f, 0f), 2, 2.2f);
                sk.Box(camo, V(x, 0.246f, -0.63f), V(0.215f, 0.026f, 0.11f), 0.01f, Rot(-34f, 0f, 0f), 2, 2.2f);
                for (int k = 0; k < 7; k++)
                {
                    bool road = k < 5;
                    // (Each wheel's joint lies on its side: its Y axis is the axle, as the animator turns it.)
                    var w = Joint((left ? "WheelL" : "WheelR") + k, hull,
                        road ? V(x + side * 0.012f, 0.129f, -0.34f + k * 0.17f) : V(x, (low + top) * 0.5f, k == 5 ? -runLen * 0.5f : runLen * 0.5f), Rot(0f, 0f, 90f));
                    sk.On(w);
                    if (road) Wheel(sk, rubber, steel, dark, 0.08f, 0.125f, 0.047f, Vector3.up, 5);
                    else
                    {
                        Wheel(sk, steel, dark, steel, 0.082f, 0.1f, 0.04f, Vector3.up, 6);
                        if (k == 5) // the sprocket's teeth
                            for (int t = 0; t < 10; t++)
                                sk.Box(steel, Quaternion.Euler(0f, t * 36f, 0f) * V(0f, 0f, 0.083f), V(0.026f, 0.11f, 0.02f), 0.004f, Quaternion.Euler(0f, t * 36f, 0f), 1);
                    }
                    wheels[k] = w;
                }
            }

            // Hull: one shell with a sloping glacis at the front, an engine deck with a grille at the back.
            sk.On(hull);
            sk.Box(dark, V(0f, 0.15f, -0.02f), V(0.5f, 0.13f, 0.98f), 0.02f, null, 2);                            // the belly, between the tracks
            sk.Sweep(camo, new[] { V(0f, 0.305f, -0.5f), V(0f, 0.305f, 0.62f) }, new[]
            {
                E(0f, 0.262f, 0.08f, null, 0f, 0f, 6f), E(0.05f, 0.272f, 0.1f, null, 0f, 0f, 6f), E(0.68f, 0.272f, 0.1f, null, 0f, 0f, 6f),
                E(0.84f, 0.268f, 0.08f, null, 0f, -0.018f, 6f), E(1f, 0.25f, 0.03f, null, 0f, -0.064f, 5f),
            }, 20, Cap.Flat, Cap.Flat, 0.08f, true, cloth, Vector3.right, Vector3.up);
            for (int k = 0; k < 5; k++)
                sk.Box(dark, V(0f, 0.408f, -0.26f - k * 0.045f), V(0.34f, 0.012f, 0.024f), 0.004f, null, 1);       // grille slats
            foreach (float x in new[] { -0.2f, 0.2f })
            {
                sk.Cyl(olive, V(x, 0.3f, 0.47f), V(x, 0.335f, 0.53f), 0.032f, -1f, 10, 0.006f);                   // headlights
                sk.Ball(lamp, V(x, 0.337f, 0.533f), V(0.052f, 0.052f, 0.02f), Rot(-30f, 0f, 0f), 1f, 8, 4);
                sk.Torus(steel, V(x * 0.6f, 0.225f, 0.635f), 0.024f, 0.006f, Rot(90f, 0f, 0f), 10, 4);              // tow eyes
            }
            sk.Box(olive, V(-0.15f, 0.428f, -0.12f), V(0.13f, 0.045f, 0.3f), 0.012f, null, 2);                    // stowage box
            sk.Cyl(dark, V(0.2f, 0.37f, -0.48f), V(0.2f, 0.37f, -0.55f), 0.028f, -1f, 10, 0.005f);                 // exhaust
            sk.Cyl(olive, V(-0.13f, 0.36f, 0.33f), V(-0.13f, 0.375f, 0.34f), 0.06f, -1f, 12, 0.006f);              // the driver's hatch

            // Turret: rounded and low, set a little back; it traverses on the hull.
            var turret = Joint("Turret", hull, V(0f, 0.4f, -0.04f));
            sk.On(turret);
            sk.Cyl(dark, V(0f, 0f, 0f), V(0f, 0.045f, 0f), 0.205f, -1f, 20, 0.006f);                               // turret ring
            sk.Sweep(camo, new[] { V(0f, 0.105f, -0.3f), V(0f, 0.105f, 0.25f) }, new[]
            {
                E(0f, 0.13f, 0.045f, null, 0f, 0f, 3f), E(0.18f, 0.186f, 0.07f, null, 0f, 0f, 2.8f), E(0.5f, 0.216f, 0.092f, null, 0f, 0.004f, 2.6f),
                E(0.82f, 0.17f, 0.084f, null, 0f, 0f, 2.6f), E(1f, 0.1f, 0.06f, null, 0f, 0f, 3f),
            }, 20, Cap.Flat, Cap.Flat, 0.05f, true, cloth, Vector3.right, Vector3.up);
            sk.Ball(olive, V(0f, 0.1f, 0.25f), V(0.2f, 0.13f, 0.11f), null, 0.62f, 12, 8);                         // gun mantlet
            sk.Cyl(olive, V(0.09f, 0.165f, -0.07f), V(0.09f, 0.225f, -0.07f), 0.066f, -1f, 14, 0.01f);             // commander's cupola
            sk.Cyl(dark, V(0.09f, 0.225f, -0.07f), V(0.09f, 0.236f, -0.07f), 0.052f, -1f, 14, 0.004f);             // hatch
            sk.Cyl(dark, V(-0.15f, 0.15f, -0.2f), V(-0.15f, 0.19f, -0.2f), 0.012f, -1f, 6);
            sk.Cyl(dark, V(-0.15f, 0.19f, -0.2f), V(-0.15f, 0.46f, -0.2f), 0.004f, 0.0025f, 6);                    // whip antenna
            foreach (float s in new[] { -1f, 1f })                                                                  // smoke launchers
                for (int k = 0; k < 3; k++)
                {
                    var at = V(s * (0.2f - k * 0.012f), 0.11f, 0.1f - k * 0.055f);
                    sk.Cyl(dark, at, at + V(s * 0.03f, 0.03f, 0.045f), 0.017f, -1f, 8, 0.003f);
                }
            // The gun: elevates on its trunnion in the mantlet. Its tip is about 0.8 m from the tank's centre.
            var gun = Joint("Gun", turret, V(0f, 0.1f, 0.22f));
            sk.On(gun);
            sk.Sweep(olive, new[] { V(0f, 0f, 0f), V(0f, 0f, 0.54f) }, new[]
            {
                K(0f, 0.034f), K(0.07f, 0.027f), K(0.36f, 0.026f), K(0.36f, 0.037f), K(0.52f, 0.037f),   // fume extractor
                K(0.52f, 0.025f), K(0.9f, 0.024f), K(0.9f, 0.036f, dark), K(1f, 0.036f),                // muzzle brake
            }, 12, Cap.Flat, Cap.Flat, 0.2f, false);
            sk.Finish();

            var anim = root.gameObject.AddComponent<TankAnimator>();
            anim.hull = hull; anim.turret = turret; anim.gun = gun;
            anim.wheelsL = wheelsL; anim.wheelsR = wheelsR;
            anim.topL = beltL; anim.topR = beltR; // (one belt a side now: scrolling it turns the whole loop)
            anim.runLength = runLen;
            anim.trackWidth = trackX * 2f;
            anim.wheelRadius = 0.08f;
        }

        // ---------------- Race Boat (Hydro Race theme) ----------------

        /// <summary>
        /// A twin-hull racing powerboat (a catamaran, like the big offshore and F1 boats): two slim
        /// hulls rising to pointed bows, joined by a flat deck, a closed cockpit canopy, a red
        /// engine pod at the back with the outboard leg dropping into the water, and a rear wing
        /// on twin fins. White, red and black racing livery with a number board.
        /// <see cref="BoatAnimator"/> drifts it through turns and pours the wake and the rooster
        /// tail of spray.
        /// </summary>
        static void BuildRaceBoat(Transform root, Shader lit)
        {
            var white = Lit(lit, new Color(0.96f, 0.96f, 0.97f), 0.8f);
            var red = Lit(lit, new Color(0.86f, 0.1f, 0.1f), 0.75f);
            var black = Lit(lit, new Color(0.06f, 0.06f, 0.07f), 0.6f);
            var canopy = Lit(lit, new Color(0.05f, 0.08f, 0.12f), 0.95f);
            var metal = Lit(lit, new Color(0.62f, 0.62f, 0.65f), 0.85f);
            metal.SetFloat("_Metallic", 0.85f);
            var number = Lit(lit, new Color(0.98f, 0.82f, 0.1f), 0.6f);

            // The chassis pivots near the bow, so in a drift the stern swings out.
            const float pivotZ = 0.35f;
            var chassis = Joint("Chassis", root, V(0f, 0f, pivotZ));
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z - pivotZ);
            var sk = Sculpt.Begin(root, "RaceBoat");
            sk.On(chassis);

            // Two slim hulls: a square transom, a long body, rising to a sharp bow; black below the
            // waterline, a red stripe along the top.
            foreach (float side in new[] { -1f, 1f })
            {
                var hullS = sk.Sweep(white, new[] { P(side * 0.3f, 0.085f, -0.66f), P(side * 0.3f, 0.085f, 0.74f) }, new[]
                {
                    E(0f, 0.08f, 0.072f, null, 0f, 0f, 2.6f), E(0.1f, 0.09f, 0.082f, null, 0f, 0f, 2.6f), E(0.6f, 0.088f, 0.08f, null, 0f, 0f, 2.4f),
                    E(0.85f, 0.058f, 0.06f, null, 0f, 0.016f, 2.2f), E(1f, 0.012f, 0.02f, null, 0f, 0.05f, 2f),
                }, 14, Cap.Flat, Cap.Round, 0.08f, true, default, Vector3.right, Vector3.up, 0f, 0.03f);
                sk.Panel(hullS, black, 0.002f, new[] { Rw(0f, 118f, 242f), Rw(0.97f, 118f, 242f) }, false);
                sk.Panel(hullS, red, 0.003f, new[] { Rw(0.04f, -17f, 17f), Rw(0.9f, -11f, 11f) });
            }
            // The deck joining them (a tunnel underneath for the air), narrowing to a nose fairing; the number board.
            var deck = sk.Sweep(white, new[] { P(0f, 0.152f, -0.6f), P(0f, 0.152f, 0.62f) }, new[]
            {
                E(0f, 0.3f, 0.028f, null, 0f, 0f, 5f), E(0.7f, 0.3f, 0.028f, null, 0f, 0f, 5f), E(0.9f, 0.26f, 0.024f, null, 0f, -0.006f, 4f), E(1f, 0.2f, 0.014f, null, 0f, -0.02f, 3f),
            }, 16, Cap.Flat, Cap.Round, 0.1f, true, default, Vector3.right, Vector3.up, 0f, 0.02f);
            sk.Panel(deck, number, 0.003f, new[] { Rw(0.76f, -42f, 42f), Rw(0.87f, -42f, 42f) });
            sk.Panel(deck, black, 0.005f, new[] { Rw(0.78f, -9f, 9f), Rw(0.85f, -9f, 9f) }, false);               // the number

            // Closed cockpit canopy in its red surround, set forward.
            sk.Sweep(red, new[] { P(0f, 0.186f, -0.12f), P(0f, 0.186f, 0.36f) }, new[]
            {
                E(0f, 0.08f, 0.02f, null, 0f, 0f, 3f), E(0.3f, 0.13f, 0.026f, null, 0f, 0f, 3f), E(0.75f, 0.12f, 0.024f, null, 0f, 0f, 3f), E(1f, 0.05f, 0.016f, null, 0f, 0f, 3f),
            }, 14, Cap.Round, Cap.Round, 0.08f, true, default, Vector3.right, Vector3.up, 0.03f, 0.04f);
            sk.Sweep(canopy, new[] { P(0f, 0.2f, -0.06f), P(0f, 0.2f, 0.32f) }, new[]
            {
                E(0f, 0.05f, 0.03f, null, 0f, 0.01f), E(0.3f, 0.1f, 0.074f, null, 0f, 0.03f), E(0.7f, 0.092f, 0.06f, null, 0f, 0.022f), E(1f, 0.04f, 0.02f, null, 0f, 0.004f),
            }, 14, Cap.Round, Cap.Round, 0.05f, true, default, Vector3.right, Vector3.up, 0.03f, 0.04f);

            // Engine pod at the back, with intakes and exhausts, and the outboard leg down to the propeller.
            sk.Sweep(red, new[] { P(0f, 0.27f, -0.3f), P(0f, 0.27f, -0.66f) }, new[]
            {
                E(0f, 0.06f, 0.05f), E(0.3f, 0.112f, 0.1f), E(0.8f, 0.112f, 0.1f), E(1f, 0.085f, 0.078f),
            }, 14, Cap.Round, Cap.Round, 0.05f, true, default, Vector3.right, Vector3.up, 0.04f, 0.03f);
            foreach (float side in new[] { -1f, 1f })
            {
                sk.Ball(black, P(side * 0.085f, 0.3f, -0.36f), V(0.05f, 0.07f, 0.12f), null, 0.7f, 10, 6);          // intakes, low on its flanks
                sk.Cyl(metal, P(side * 0.07f, 0.28f, -0.66f), P(side * 0.07f, 0.3f, -0.74f), 0.02f, -1f, 8, 0.003f);   // exhausts
                // Rear wing fins.
                sk.Slab(red, new[] { new Vector2(0.4f, 0.17f), new Vector2(0.66f, 0.17f), new Vector2(0.7f, 0.43f), new Vector2(0.56f, 0.43f) }, 0.009f, P(side * 0.22f, 0f, 0f), Rot(0f, 90f, 0f));
            }
            sk.Sweep(black, new[] { P(0f, 0.2f, -0.68f), P(0f, -0.01f, -0.72f) }, new[] { E(0f, 0.022f, 0.05f), E(1f, 0.018f, 0.04f) }, 10, Cap.Flat, Cap.Round, 0.1f, true, default, Vector3.right, Vector3.forward);
            sk.Sweep(metal, new[] { P(0f, 0f, -0.64f), P(0f, 0f, -0.8f) }, new[] { K(0f, 0.012f), K(0.3f, 0.03f), K(0.8f, 0.028f), K(1f, 0.012f) }, 10, Cap.Round, Cap.Round, 0.03f);
            for (int k = 0; k < 3; k++)                                                                              // propeller
                sk.Ball(metal, P(0f, 0f, -0.79f) + Quaternion.Euler(0f, 0f, k * 120f) * V(0f, 0.04f, 0f), V(0.045f, 0.07f, 0.012f), Quaternion.Euler(0f, 0f, k * 120f) * Rot(0f, 28f, 0f), 1f, 8, 4);
            sk.Sweep(black, new[] { P(-0.27f, 0.41f, -0.58f), P(0.27f, 0.41f, -0.58f) }, new[] { E(0f, 0.08f, 0.012f), E(1f, 0.08f, 0.012f) }, 10, Cap.Flat, Cap.Flat, 0.2f, true, default, Vector3.forward, Vector3.up); // the wing
            sk.Finish();

            var anim = root.gameObject.AddComponent<BoatAnimator>();
            anim.chassis = chassis;
            anim.stern = P(0f, 0f, -0.6f);
            anim.propeller = P(0f, 0.04f, -0.72f);
            anim.foamMaterial = SprayMaterial(lit, "BoatWake");
            anim.sprayMaterial = SprayMaterial(lit, "BoatSpray");
        }

        // ---------------- Excavator (Construction Site theme) ----------------

        /// <summary>
        /// A compact tracked excavator in construction yellow. The undercarriage: two endless
        /// steel tracks round rollers, idlers and sprockets, a centre frame and a curved dozer
        /// blade at the front. On top, on a slewing ring, the house: a deck, a rounded
        /// counterweight at the back, an engine cover with grille and exhaust, the operator's cab
        /// (black frame, tinted glass, an amber beacon on the roof) and the digging arm: a curved
        /// boom, a stick and a toothed bucket, with chrome hydraulic rams. Small enough that the
        /// bucket never reaches a wall. <see cref="ExcavatorAnimator"/> swings the house into a
        /// turn first, the tracks following after; it also works the arm and flashes the beacon.
        /// </summary>
        static void BuildExcavator(Transform root, Shader lit)
        {
            var yellow = Lit(lit, new Color(0.96f, 0.72f, 0.06f), 0.45f);
            var black = Lit(lit, new Color(0.08f, 0.08f, 0.08f), 0.35f);
            var steel = Lit(lit, new Color(0.32f, 0.32f, 0.31f), 0.5f);
            var chrome = Lit(lit, new Color(0.85f, 0.86f, 0.88f), 0.9f);
            chrome.SetFloat("_Metallic", 0.9f);
            var glass = Lit(lit, new Color(0.12f, 0.2f, 0.26f), 0.95f);
            var beacon = Lit(lit, new Color(1f, 0.55f, 0.05f), 0.6f, new Color(1f, 0.5f, 0.05f));
            var lamp = Lit(lit, new Color(0.95f, 0.92f, 0.8f), 0.8f, new Color(0.5f, 0.48f, 0.4f));

            const float trackX = 0.33f, trackLen = 1.0f, trackW = 0.17f, endR = 0.1f, low = 0.025f, top = 0.225f;
            float runLen = trackLen - 2f * endR;
            float perimeter = 2f * runLen + 2f * Mathf.PI * endR, perMetre = 10f / runLen;
            var beltL = TreadBelt(lit, Mathf.Round(perimeter * perMetre));
            var beltR = TreadBelt(lit, Mathf.Round(perimeter * perMetre));
            var sk = Sculpt.Begin(root, "Excavator");

            // ---- Undercarriage (turns on its own, lagging the house) ----
            var under = Joint("Undercarriage", root, Vector3.zero);
            var wheelsL = new Transform[6];
            var wheelsR = new Transform[6];
            foreach (float side in new[] { -1f, 1f })
            {
                bool left = side < 0;
                float x = side * trackX;
                var wheels = left ? wheelsL : wheelsR;
                sk.On(under);
                Track(sk, left ? beltL : beltR, steel, x, trackW, low, top, runLen, out _);
                sk.Box(yellow, V(x, 0.152f, 0f), V(0.12f, 0.07f, runLen - 0.04f), 0.014f, null, 2);                // the track frame
                for (int k = 0; k < 6; k++)
                {
                    bool roller = k < 4;
                    var w = Joint((left ? "WheelL" : "WheelR") + k, under,
                        roller ? V(x, 0.103f, -0.27f + k * 0.18f) : V(x, (low + top) * 0.5f, k == 4 ? -runLen * 0.5f : runLen * 0.5f), Rot(0f, 0f, 90f));
                    sk.On(w);
                    if (roller) Wheel(sk, steel, black, steel, 0.055f, 0.13f, 0.03f, Vector3.up, 4);
                    else
                    {
                        Wheel(sk, steel, black, steel, 0.074f, 0.1f, 0.036f, Vector3.up, 6);
                        if (k == 4)
                            for (int t = 0; t < 9; t++)
                                sk.Box(steel, Quaternion.Euler(0f, t * 40f, 0f) * V(0f, 0f, 0.075f), V(0.024f, 0.11f, 0.018f), 0.004f, Quaternion.Euler(0f, t * 40f, 0f), 1);
                    }
                    wheels[k] = w;
                }
            }
            sk.On(under);
            sk.Box(black, V(0f, 0.15f, 0f), V(0.5f, 0.12f, 0.62f), 0.02f, null, 2);                               // centre frame
            sk.Cyl(steel, V(0f, 0.2f, 0f), V(0f, 0.268f, 0f), 0.205f, -1f, 22, 0.008f);                             // slewing ring
            // Dozer blade at the front (curved, to roll the earth), on two push arms.
            sk.Grid(yellow, 8, 6, (s, t) =>
            {
                float a = Mathf.Lerp(-52f, 52f, t) * Mathf.Deg2Rad;
                return V(Mathf.Lerp(-0.41f, 0.41f, s), 0.118f + 0.1f * Mathf.Sin(a) / Mathf.Sin(52f * Mathf.Deg2Rad), 0.645f - 0.045f * Mathf.Cos(a));
            }, false, true);
            sk.Box(yellow, V(0f, 0.214f, 0.612f), V(0.84f, 0.02f, 0.03f), 0.006f, null, 1);                        // its top rail
            sk.Box(steel, V(0f, 0.022f, 0.622f), V(0.84f, 0.028f, 0.022f), 0.005f, null, 1);                       // cutting edge
            foreach (float x in new[] { -0.2f, 0.2f })
            {
                sk.Box(black, V(x, 0.12f, 0.47f), V(0.05f, 0.05f, 0.22f), 0.012f, null, 2);
                sk.Box(yellow, V(x * 1.5f, 0.118f, 0.572f), V(0.03f, 0.17f, 0.04f), 0.008f, null, 1);               // ribs on the back of the blade
            }

            // ---- House (the upper structure, on the slewing ring) ----
            var house = Joint("House", root, V(0f, 0.26f, 0f));
            sk.On(house);
            sk.Box(yellow, V(0f, 0.05f, -0.02f), V(0.66f, 0.1f, 0.74f), 0.022f, null, 2);                          // deck
            sk.Box(yellow, V(0f, 0.178f, -0.3f), V(0.66f, 0.25f, 0.3f), 0.09f, null, 4);                           // counterweight, heavily rounded
            sk.Box(black, V(0f, 0.178f, -0.452f), V(0.3f, 0.07f, 0.012f), 0.005f, null, 1);                        // a plate on its back
            sk.Box(yellow, V(0.15f, 0.2f, -0.06f), V(0.34f, 0.2f, 0.3f), 0.026f, null, 2);                         // engine cover
            for (int k = 0; k < 4; k++)
                sk.Box(black, V(0.322f, 0.2f, -0.15f + k * 0.06f), V(0.012f, 0.13f, 0.028f), 0.004f, null, 1);      // grille
            sk.Cyl(black, V(0.24f, 0.29f, -0.14f), V(0.24f, 0.42f, -0.14f), 0.022f, -1f, 10, 0.004f);               // exhaust stack
            sk.Cyl(steel, V(0.24f, 0.42f, -0.14f), V(0.24f, 0.44f, -0.125f), 0.026f, -1f, 10, 0.004f);
            // The cab: black frame, tinted glass all round, a yellow roof with an amber beacon and a work lamp.
            var cab = V(-0.15f, 0.31f, 0.12f);
            sk.Box(black, cab, V(0.3f, 0.42f, 0.38f), 0.028f, null, 2);
            sk.Box(glass, cab + V(0f, 0.035f, 0.186f), V(0.23f, 0.3f, 0.016f), 0.007f, null, 1);
            sk.Box(glass, cab + V(0f, 0.06f, -0.186f), V(0.2f, 0.2f, 0.016f), 0.007f, null, 1);
            foreach (float s in new[] { -1f, 1f })
                sk.Box(glass, cab + V(s * 0.146f, 0.035f, 0f), V(0.016f, 0.3f, 0.3f), 0.007f, null, 1);
            sk.Box(yellow, cab + V(0f, 0.222f, 0f), V(0.335f, 0.036f, 0.415f), 0.015f, null, 2);
            var beaconPart = beacon;
            sk.Cyl(black, cab + V(0.08f, 0.238f, -0.1f), cab + V(0.08f, 0.25f, -0.1f), 0.036f, -1f, 12, 0.004f);
            sk.Cyl(beaconPart, cab + V(0.08f, 0.25f, -0.1f), cab + V(0.08f, 0.285f, -0.1f), 0.03f, -1f, 12, 0.012f, Cap.Flat, Cap.Round);
            sk.Box(black, cab + V(-0.08f, 0.258f, 0.185f), V(0.07f, 0.045f, 0.05f), 0.01f, null, 1);
            sk.Box(lamp, cab + V(-0.08f, 0.258f, 0.213f), V(0.052f, 0.03f, 0.01f), 0.004f, null, 1);

            // ---- The arm: boom -> stick -> bucket, pivoting at the front of the house, beside the cab ----
            // (Big and chunky, but folded up tight: the boom rises steeply, the stick hangs almost
            // straight down in front of the cab and the bucket curls back under it, so the whole arm
            // stays close to the machine and never reaches a wall.)
            var boom = Joint("Boom", house, V(0.1f, 0.17f, 0.18f));
            sk.On(boom);
            var boomS = sk.Sweep(yellow, Sculpt.Curve(5, V(0f, 0f, -0.03f), V(0f, 0.006f, 0.3f), V(0f, -0.05f, 0.5f), V(0f, -0.12f, 0.64f)), new[]
            {
                E(0f, 0.066f, 0.076f, null, 0f, 0f, 5f), E(0.5f, 0.064f, 0.072f, null, 0f, 0f, 5f), E(1f, 0.056f, 0.058f, null, 0f, 0f, 5f),
            }, 14, Cap.Flat, Cap.Flat, 0.05f, true, default, Vector3.right, Vector3.up);
            sk.Panel(boomS, black, 0.003f, new[] { Rw(0.18f, -34f, 34f), Rw(0.78f, -34f, 34f) });                  // a dark top plate along it
            sk.Cyl(black, V(-0.085f, 0f, 0f), V(0.085f, 0f, 0f), 0.05f, -1f, 12, 0.006f);                           // its pivot pin
            sk.Cyl(black, V(0f, -0.2f, -0.08f), V(0f, -0.135f, 0.1f), 0.04f, -1f, 10, 0.006f);                      // boom ram: barrel
            sk.Cyl(chrome, V(0f, -0.135f, 0.1f), V(0f, -0.07f, 0.3f), 0.022f, -1f, 8);                              // and rod
            var stick = Joint("Stick", boom, V(0f, -0.12f, 0.62f));
            sk.On(stick);
            sk.Cyl(black, V(-0.08f, 0f, 0f), V(0.08f, 0f, 0f), 0.058f, -1f, 12, 0.006f);                            // the knuckle pin
            sk.Sweep(yellow, new[] { V(0f, 0f, -0.02f), V(0f, 0f, 0.43f) }, new[] { E(0f, 0.052f, 0.066f, null, 0f, 0f, 5f), E(1f, 0.045f, 0.05f, null, 0f, 0f, 5f) },
                14, Cap.Flat, Cap.Flat, 0.1f, true, default, Vector3.right, Vector3.up);
            sk.Cyl(black, V(0f, 0.088f, 0.01f), V(0f, 0.088f, 0.18f), 0.03f, -1f, 10, 0.005f);                      // stick ram
            sk.Cyl(chrome, V(0f, 0.088f, 0.18f), V(0f, 0.062f, 0.35f), 0.017f, -1f, 8);
            var bucket = Joint("Bucket", stick, V(0f, 0f, 0.41f));
            sk.On(bucket);
            sk.Cyl(black, V(-0.075f, 0f, 0f), V(0.075f, 0f, 0f), 0.046f, -1f, 12, 0.005f);                          // pin
            // The bucket: a curved shell between two side plates, a steel cutting lip and teeth.
            Vector2 Scoop(float t) // (z, y) down the bucket's back and round to the lip
            {
                var lipFrom = new Vector2(0.085f + 0.11f * Mathf.Cos(320f * Mathf.Deg2Rad), -0.075f + 0.11f * Mathf.Sin(320f * Mathf.Deg2Rad));
                if (t > 0.8f) return Vector2.Lerp(lipFrom, new Vector2(0.285f, -0.15f), (t - 0.8f) / 0.2f);
                float a = Mathf.Lerp(100f, 320f, t / 0.8f) * Mathf.Deg2Rad;
                return new Vector2(0.085f + 0.11f * Mathf.Cos(a), -0.075f + 0.11f * Mathf.Sin(a));
            }
            sk.Grid(black, 2, 14, (s, t) => { var p = Scoop(t); return V(Mathf.Lerp(-0.17f, 0.17f, s), p.y, p.x); }, false, true);
            var plate = new Vector2[13];
            for (int k = 0; k < 13; k++) plate[k] = Scoop(k / 12f);
            foreach (float s in new[] { -1f, 1f })
                sk.Slab(black, plate, 0.008f, V(s * 0.17f, 0f, 0f), Rot(0f, -90f, 0f), new Vector2(0.11f, -0.07f));
            sk.Box(steel, V(0f, -0.148f, 0.275f), V(0.35f, 0.022f, 0.05f), 0.006f, Rot(4f, 0f, 0f), 1);             // cutting lip
            for (int k = -2; k <= 2; k++)
                sk.Sweep(steel, new[] { V(k * 0.075f, -0.15f, 0.285f), V(k * 0.075f, -0.158f, 0.365f) }, new[] { E(0f, 0.018f, 0.014f, null, 0f, 0f, 4f), E(1f, 0.005f, 0.003f, null, 0f, 0f, 4f) },
                    8, Cap.Flat, Cap.Flat, 0.1f, false, default, Vector3.right, Vector3.up);                         // teeth
            sk.Finish();

            var anim = root.gameObject.AddComponent<ExcavatorAnimator>();
            anim.undercarriage = under; anim.house = house;
            anim.boom = boom; anim.stick = stick; anim.bucket = bucket;
            anim.wheelsL = wheelsL; anim.wheelsR = wheelsR;
            anim.topL = beltL; anim.topR = beltR; // (one belt a side: scrolling it turns the whole loop)
            anim.runLength = runLen;
            anim.trackWidth = trackX * 2f;
            anim.wheelRadius = 0.055f;
            anim.beacon = beacon;
            anim.Pose(0f, 0f, 0f);
        }
    }
}
